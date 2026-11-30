using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Reflection;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Profiling;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	internal sealed class RoyaleServerHost : MonoBehaviour
	{
		private const float StatusSeconds = 60f;

		private const float LobbyTimeoutSeconds = 180f;

		private const float WorldTimeoutSeconds = 600f;

		private GameNetworkSession session;

		private CampaignSessionDirector director;

		private CampaignProgressService progress;

		private NetworkManager manager;

		private bool steam;

		private bool serving;

		private bool exiting;

		private bool loading;

		private float nextStatusAt;

		private int statusFrames;

		private float statusWorstFrame;

		private float statusStartedAt;

		private float restartAfterHours;

		private float worldMinutes;

		private float nextWorldAt = float.PositiveInfinity;

		private static readonly FieldInfo RunInitializedField = typeof(HaystackDirector).GetField("runInitializationComplete", BindingFlags.Instance | BindingFlags.NonPublic);

		internal const string WipeFileName = "wipe";

		internal static RoyaleServerHost Instance { get; private set; }

		private void Awake()
		{
			if (Instance != null && Instance != this)
			{
				UnityEngine.Object.Destroy(base.gameObject);
			}
			else
			{
				Instance = this;
			}
		}

		private void OnDestroy()
		{
			RoyaleMatchSettings.Applied -= HandleMatchSettingsApplied;
			if (Instance == this)
			{
				Instance = null;
			}
		}

		private void HandleMatchSettingsApplied(RoyaleMatchSettings previous, RoyaleMatchSettings next)
		{
			if (session != null)
			{
				session.RefreshRoyalePlayerLimit();
			}
			RoyaleServerSteam.SetMaxPlayers(RoyaleSession.PlayerLimit);
			if (previous != null && previous.MaxPlayers != next.MaxPlayers)
			{
				Debug.Log($"[RoyaleServer] Player cap now {RoyaleSession.PlayerLimit} (was {Mathf.Clamp(previous.MaxPlayers, 2, 50)}).");
			}
		}

		private IEnumerator Start()
		{
			steam = true;
			ushort port = (ushort)RoyaleServer.IntArgument("-ctr-port", steam ? 27015 : 7777, 1, 65535);
			ushort queryPort = (ushort)RoyaleServer.IntArgument("-ctr-query-port", 27016, 1, 65535);
			restartAfterHours = Mathf.Max(0f, RoyaleServer.FloatArgument("-ctr-server-restart-hours", 0f));
			worldMinutes = Mathf.Max(0f, RoyaleServer.FloatArgument("-ctr-server-world-minutes", 0f));
			RoyaleServerGuard.Configure();
			RoyaleMatchSettings.Applied -= HandleMatchSettingsApplied;
			RoyaleMatchSettings.Applied += HandleMatchSettingsApplied;
			RoyaleMatchSettings.Reload("server start");
			while ((progress = CampaignProgressService.Instance) == null || (session = UnityEngine.Object.FindFirstObjectByType<GameNetworkSession>()) == null || (director = CampaignSessionDirector.Instance) == null)
			{
				yield return null;
			}
			manager = session.NetworkManager;
			if (RoyaleSession.IsEndlessServer)
			{
				bool flag = TakeWipeRequest();
				if (!progress.StartOrResumeServerEndlessRun(RoyaleServerName.Configure(), flag, out var resumed))
				{
					Fatal(3, "could not open the Endless farm: " + progress.LastPersistenceError);
					yield break;
				}
				Debug.Log("[RoyaleServer] Endless farm " + (resumed ? "resumed from" : (flag ? "started over (wipe) in" : "started in")) + " " + CampaignProgressService.ServerSavePath + ".");
			}
			else if (!progress.StartTransientRoyaleRun(NewSeed()))
			{
				Fatal(3, "could not create the match run: " + progress.LastPersistenceError);
				yield break;
			}
			if (steam && !RoyaleServerSteam.Initialize(port, queryPort, RoyaleServerName.Configure(), RoyaleServer.Argument("-ctr-region"), out var error))
			{
				Fatal(3, "Steam game server init failed (" + error + "). Is steam_appid.txt beside the server, and on Linux steamclient.so in ~/.steam/sdk64?");
				yield break;
			}
			float logonStarted = Time.unscaledTime;
			while (steam && !RoyaleServerSteam.IsLoggedOn && Time.unscaledTime - logonStarted < 30f)
			{
				yield return null;
			}
			if (steam && !RoyaleServerSteam.IsLoggedOn)
			{
				Debug.LogWarning("[RoyaleServer] Not logged on to Steam after 30 s; serving anyway, Steam keeps trying.");
			}
			if (!session.StartDedicatedServer(port, RoyaleServer.Argument("-ctr-listen-address"), steam))
			{
				Fatal(3, "could not start the server: " + session.LastError);
				yield break;
			}
			serving = true;
			manager.OnServerStopped += HandleServerStopped;
			statusStartedAt = Time.unscaledTime;
			nextStatusAt = Time.unscaledTime + 60f;
			Debug.Log("[RoyaleServer] Serving on " + (steam ? $"Steam (game port {port}, query port {queryPort})" : $"UDP {port}") + ", " + $"up to {RoyaleSession.PlayerLimit} players, {RoyaleServer.FrameRate} fps.");
			yield return LoadWorld(boot: true);
		}

		private static bool TakeWipeRequest()
		{
			string serverSavePath = CampaignProgressService.ServerSavePath;
			string directoryName = Path.GetDirectoryName(serverSavePath);
			string path = Path.Combine(directoryName ?? string.Empty, "wipe");
			if (!File.Exists(path))
			{
				return false;
			}
			try
			{
				if (File.Exists(serverSavePath))
				{
					string text = Path.Combine(directoryName, "archive");
					Directory.CreateDirectory(text);
					string text2 = Path.Combine(text, "server-farm-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".json");
					File.Copy(serverSavePath, text2, overwrite: false);
					Debug.Log("[RoyaleServer] Wipe requested: the old farm is kept as " + text2 + ".");
				}
				File.Delete(path);
				return true;
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				Debug.LogError("[RoyaleServer] Wipe requested but the old farm could not be archived (" + ex.Message + "); keeping it.");
				return false;
			}
		}

		internal bool RequestNewWorld(string reason)
		{
			if (RoyaleSession.IsEndlessServer)
			{
				return false;
			}
			if (!serving || loading || exiting || director == null || !director.CanHostTransition)
			{
				return false;
			}
			Debug.Log("[RoyaleServer] New match world requested: " + reason);
			StartCoroutine(LoadWorld(boot: false));
			return true;
		}

		private IEnumerator LoadWorld(bool boot)
		{
			loading = true;
			RoyaleServer.IsWorldReady = false;
			RoyaleServerSteam.SetAdvertised(on: false);
			float started = Time.unscaledTime;
			if (boot)
			{
				while (!director.IsLobbyScene)
				{
					if (!director.IsTransitionInProgress && !director.TryReturnToLobby())
					{
						Debug.LogWarning("[RoyaleServer] Lobby load refused: " + director.LastTransitionError);
					}
					if (Time.unscaledTime - started > 180f)
					{
						Fatal(4, "the Lobby never loaded");
						yield break;
					}
					yield return new WaitForSecondsRealtime(1f);
				}
				while (!director.CanHostStart)
				{
					if (Time.unscaledTime - started > 180f)
					{
						Fatal(4, "the Lobby never became ready");
						yield break;
					}
					yield return null;
				}
				while (!director.TryStartSelectedCampaign())
				{
					Debug.LogWarning("[RoyaleServer] Farm load refused: " + director.LastTransitionError);
					if (Time.unscaledTime - started > 180f)
					{
						Fatal(4, "the farm load never started");
						yield break;
					}
					yield return new WaitForSecondsRealtime(2f);
				}
			}
			else
			{
				HaystackDirector.CheckpointBeforeSessionShutdownServer();
				if (!progress.StartTransientRoyaleRun(NewSeed()) || !director.TryReloadFarmAsHost())
				{
					Debug.LogWarning("[RoyaleServer] New match world refused: " + (string.IsNullOrEmpty(director.LastTransitionError) ? progress.LastPersistenceError : director.LastTransitionError));
					loading = false;
					yield break;
				}
			}
			bool opened = false;
			float settledSince = -1f;
			CampaignVanHub active;
			while (true)
			{
				if (exiting)
				{
					yield break;
				}
				float unscaledTime = Time.unscaledTime;
				if (unscaledTime - started > 600f)
				{
					Fatal(4, "the match world never finished loading");
					yield break;
				}
				HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
				active = CampaignVanHub.Active;
				bool num = director.IsGameplayScene && !director.IsTransitionInProgress && director.IsCurrentSceneReadyForVan;
				bool flag = activeServerDirector != null && activeServerDirector.IsSpawned && (RunInitializedField == null || (bool)RunInitializedField.GetValue(activeServerDirector));
				if (!num || !flag)
				{
					settledSince = -1f;
				}
				else if (active == null || !active.IsSpawned)
				{
					if (settledSince < 0f)
					{
						settledSince = unscaledTime;
					}
					if (unscaledTime - settledSince > 10f)
					{
						break;
					}
				}
				else if (active.Phase == VanDeparturePhase.ParkedClosed)
				{
					opened |= active.TryOpenDoorsForDedicatedServer();
				}
				else if (active.Phase == VanDeparturePhase.OpeningDoors)
				{
					opened = true;
				}
				else if (active.Phase == VanDeparturePhase.ParkedLocked || active.Phase == VanDeparturePhase.ReadyToDepart)
				{
					if (opened)
					{
						break;
					}
					if (settledSince < 0f)
					{
						settledSince = unscaledTime;
					}
					if (unscaledTime - settledSince > 15f)
					{
						break;
					}
				}
				else
				{
					settledSince = -1f;
				}
				yield return new WaitForSecondsRealtime(0.25f);
			}
			RoyaleServer.WorldGeneration++;
			RoyaleServer.IsWorldReady = true;
			loading = false;
			nextWorldAt = ((worldMinutes > 0f && !RoyaleSession.IsEndlessServer) ? (Time.unscaledTime + worldMinutes * 60f) : float.PositiveInfinity);
			HaystackDirector activeServerDirector2 = HaystackDirector.ActiveServerDirector;
			Debug.Log($"[RoyaleServer] Match world #{RoyaleServer.WorldGeneration} ready in {Time.unscaledTime - started:0.0} s: " + ((activeServerDirector2 != null) ? ($"heap {activeServerDirector2.UsesPhysicsPile}, hay {activeServerDirector2.RemainingPileHay:N0}/{activeServerDirector2.TotalHayPieces:N0}, " + string.Format("radius {0:0.0} m, free play {1}, van {2}", activeServerDirector2.DomeRadius, activeServerDirector2.IsFreePlay, (active != null) ? active.Phase.ToString() : "none")) : "no haystack director"));
			RoyaleServerSteam.SetAdvertised(on: true);
			try
			{
				RoyaleServer.RaiseWorldReady();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception, this);
			}
			if (boot && RoyaleServer.HasArgument("-ctr-server-smoke"))
			{
				Debug.Log("[RoyaleServer] ROYALE_SERVER_SMOKE_OK");
				Exit(0);
			}
		}

		private void Update()
		{
			RoyaleServerSteam.RunCallbacks();
			if (serving && !exiting)
			{
				RoyaleServerGuard.Tick();
				RoyaleServerName.Tick(Time.unscaledTime);
				if (Application.targetFrameRate != RoyaleServer.FrameRate || QualitySettings.vSyncCount != 0)
				{
					RoyaleServer.ApplyFrameRate();
				}
				float unscaledDeltaTime = Time.unscaledDeltaTime;
				statusFrames++;
				if (unscaledDeltaTime > statusWorstFrame)
				{
					statusWorstFrame = unscaledDeltaTime;
				}
				float unscaledTime = Time.unscaledTime;
				if (unscaledTime >= nextStatusAt)
				{
					LogStatus(unscaledTime);
				}
				if (!loading && RoyaleServer.IsWorldReady && unscaledTime >= nextWorldAt)
				{
					RequestNewWorld($"-ctr-server-world-minutes {worldMinutes:0.#}");
				}
				if (restartAfterHours > 0f && unscaledTime / 3600f >= restartAfterHours && ConnectedPlayers() == 0 && !loading)
				{
					Debug.Log($"[RoyaleServer] Up {restartAfterHours:0.#} h and empty: exiting for a fresh restart.");
					Exit(0);
				}
			}
		}

		private void LogStatus(float now)
		{
			float num = Mathf.Max(0.001f, now - (nextStatusAt - 60f));
			long num2 = ResidentBytes();
			TimeSpan timeSpan = TimeSpan.FromSeconds(now - statusStartedAt);
			Debug.Log($"[RoyaleServer] Status: up {(int)timeSpan.TotalHours}h{timeSpan.Minutes:00}m, players {ConnectedPlayers()}/{RoyaleSession.PlayerLimit}, " + $"{(float)statusFrames / num:0.0} fps (worst frame {statusWorstFrame * 1000f:0} ms), " + $"memory {(double)num2 / 1048576.0:0} MB (managed {(double)GC.GetTotalMemory(forceFullCollection: false) / 1048576.0:0} MB), " + string.Format("world #{0} {1}", RoyaleServer.WorldGeneration, RoyaleServer.IsWorldReady ? "ready" : "loading") + (steam ? (", Steam " + (RoyaleServerSteam.IsLoggedOn ? ("logged on as " + RoyaleServerSteam.ServerSteamId) : "not logged on")) : string.Empty) + "; traffic " + RoyaleServerGuard.DescribeTrafficAndReset());
			statusFrames = 0;
			statusWorstFrame = 0f;
			nextStatusAt = now + 60f;
		}

		private static long ResidentBytes()
		{
			try
			{
				if (File.Exists("/proc/self/statm"))
				{
					string[] array = File.ReadAllText("/proc/self/statm").Split(' ');
					if (array.Length > 1 && long.TryParse(array[1], out var result))
					{
						return result * 4096;
					}
				}
			}
			catch (Exception)
			{
			}
			return Profiler.GetTotalReservedMemoryLong();
		}

		private int ConnectedPlayers()
		{
			if (!(manager != null) || !manager.IsListening)
			{
				return 0;
			}
			return GameNetworkSession.CountPlayableClients(manager);
		}

		private void HandleServerStopped(bool _)
		{
			if (!exiting)
			{
				Fatal(2, "the network session stopped (" + session?.LastError + ")");
			}
		}

		private static int NewSeed()
		{
			return (int)(DateTime.UtcNow.Ticks ^ 0x524F5941);
		}

		private void Fatal(int code, string reason)
		{
			Debug.LogError($"[RoyaleServer] Fatal: {reason}. Exiting with code {code}.");
			Exit(code);
		}

		private void Exit(int code)
		{
			if (!exiting)
			{
				exiting = true;
				serving = false;
				RoyaleServer.IsWorldReady = false;
				if (manager != null)
				{
					manager.OnServerStopped -= HandleServerStopped;
				}
				RoyaleServerSteam.Shutdown();
				Application.Quit(code);
			}
		}

		private void OnApplicationQuit()
		{
			exiting = true;
			RoyaleServerSteam.Shutdown();
		}
	}
}
