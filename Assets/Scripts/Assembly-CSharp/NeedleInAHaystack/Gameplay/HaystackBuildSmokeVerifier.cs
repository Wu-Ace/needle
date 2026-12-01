using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class HaystackBuildSmokeVerifier : MonoBehaviour
	{
		internal const string MenuSkySwitch = "-needleMenuSkySmokeTest";

		internal const string CommandLineSwitch = "-needleFarmSmokeTest";

		internal const string SuccessToken = "NEEDLE_FARM_SMOKE_OK";

		internal const string SteamCommandLineSwitch = "-needleSteamStartupSmokeTest";

		internal const string SteamExpectedAppIdArgument = "-needleExpectedSteamAppId";

		internal const string SteamIdentityOnlySwitch = "-needleSteamIdentityOnly";

		internal const string OnlineSessionSmokeSwitch = "-needleOnlineSessionSmokeTest";

		internal const string SteamSuccessToken = "NEEDLE_STEAM_STARTUP_OK";

		private const float LoadTimeoutSeconds = 120f;

		private const float SteamInitializationTimeoutSeconds = 30f;

		private static bool started;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void StartWhenRequested()
		{
			if (!started && (HasCommandLineSwitch("-needleFarmSmokeTest") || HasCommandLineSwitch("-needleSteamStartupSmokeTest") || HasCommandLineSwitch("-needleMenuSkySmokeTest")))
			{
				started = true;
				GameObject obj = new GameObject("Needle Build Smoke Verifier")
				{
					hideFlags = HideFlags.HideAndDontSave
				};
				UnityEngine.Object.DontDestroyOnLoad(obj);
				obj.AddComponent<HaystackBuildSmokeVerifier>();
			}
		}

		private void Start()
		{
			StartCoroutine(HasCommandLineSwitch("-needleMenuSkySmokeTest") ? VerifyMenuSky() : (HasCommandLineSwitch("-needleSteamStartupSmokeTest") ? VerifySteamStartup() : VerifyFarmScene()));
		}

		private IEnumerator VerifyMenuSky()
		{
			float deadline = Time.realtimeSinceStartup + 120f;
			while (SceneManager.GetActiveScene().name != "Lobby")
			{
				if (Time.realtimeSinceStartup > deadline)
				{
					Fail("Menu did not load.");
					yield break;
				}
				yield return null;
			}
			yield return new WaitForSecondsRealtime(2f);
			Material sky = RenderSettings.skybox;
			if (sky == null || sky.shader == null || !sky.shader.isSupported)
			{
				Fail("Menu sky material is unavailable.");
				yield break;
			}
			yield return new WaitForEndOfFrame();
			string path = Path.Combine(Path.GetTempPath(), "Needle-menu-sky-smoke.png");
			ScreenCapture.CaptureScreenshot(path);
			yield return new WaitForEndOfFrame();
			yield return new WaitForSecondsRealtime(0.5f);
			Debug.Log("NEEDLE_MENU_SKY_OK " + path);
			Application.Quit(0);
		}

		private IEnumerator VerifySteamStartup()
		{
			if (!TryReadUIntArgument("-needleExpectedSteamAppId", out var expectedAppId) || !SteamLobbySessionAdapter.IsSupportedSteamBuildAppId(expectedAppId))
			{
				Fail("Steam startup smoke test is missing a valid official expected App ID.");
				yield break;
			}
			float deadline = Time.realtimeSinceStartup + 30f;
			if (expectedAppId == 5158470)
			{
				Fail("The packaged ending does not match the Steam edition.");
				yield break;
			}
			SteamLobbySessionAdapter adapter = null;
			if (expectedAppId == 5158470 && !BuildVersionLabel.FormatVersion(Application.version).EndsWith(" " + GameLocalization.Text("DEMO")))
			{
				Fail("The demo version label must identify the demo edition.");
				yield break;
			}
			if (expectedAppId == 5158470 && (NeedleMapPolicy.FullGameOptions || CompetitiveReleasePolicy.Available))
			{
				Fail("The demo must not expose full-game modes.");
				yield break;
			}
			if (expectedAppId == 5158470)
			{
				HayTool[] array = new HayTool[10]
				{
					HayTool.RobotVacuum,
					HayTool.Bazooka,
					HayTool.Cannon,
					HayTool.Cannonball,
					HayTool.Megaphone,
					HayTool.Fan,
					HayTool.Laser,
					HayTool.Balloon,
					HayTool.Jetpack,
					HayTool.AirstrikeRemote
				};
				for (int i = 0; i < array.Length; i++)
				{
					HayTool tool = array[i];
					if (FullGameToolPolicy.Allows(tool))
					{
						Fail("The demo must not enable full-game tool: " + tool);
						yield break;
					}
				}
			}
			bool onlineSessions = HasCommandLineSwitch("-needleOnlineSessionSmokeTest");
			bool identityOnly = HasCommandLineSwitch("-needleSteamIdentityOnly") && !onlineSessions;
			while (Time.realtimeSinceStartup < deadline)
			{
				if ((object)adapter == null)
				{
					adapter = UnityEngine.Object.FindFirstObjectByType<SteamLobbySessionAdapter>(FindObjectsInactive.Include);
				}
				if (adapter != null && adapter.SteamAppId != expectedAppId)
				{
					Fail($"Built Bootstrap expects Steam App ID {adapter.SteamAppId}, not {expectedAppId}.");
					yield break;
				}
				if (adapter != null && expectedAppId == 5195130)
				{
					Fail("The Steam Playtest must expose only Needle in a Haystack.");
					yield break;
				}
				if ((adapter != null) & identityOnly)
				{
					Debug.Log("[HaystackBuildSmokeVerifier] NEEDLE_STEAM_STARTUP_OK " + $"APP_ID={expectedAppId} IDENTITY_ONLY=1");
					Application.Quit(0);
					yield break;
				}
				if (adapter != null && (adapter.IsAvailable || adapter.InitializeSteam()))
				{
					if (onlineSessions)
					{
						yield return VerifyOnlineSessions();
						yield break;
					}
					Debug.Log("[HaystackBuildSmokeVerifier] NEEDLE_STEAM_STARTUP_OK " + $"APP_ID={expectedAppId}");
					Application.Quit(0);
					yield break;
				}
				yield return null;
			}
			string arg = ((adapter != null) ? adapter.StatusMessage : "Steam adapter not found");
			Fail($"Steam App ID {expectedAppId} did not initialize: {arg}");
		}

		private IEnumerator VerifyOnlineSessions()
		{
			CampaignProgressService progress = CampaignProgressService.Instance;
			GameNetworkSession session = UnityEngine.Object.FindFirstObjectByType<GameNetworkSession>();
			if (progress == null || session == null || !progress.StartTransientSmokeRun())
			{
				Fail("Online verification could not create its in-memory campaign.");
				yield break;
			}
			for (int pass = 0; pass < 3; pass++)
			{
				if (pass > 0 && !progress.ResumeSlot(0))
				{
					Fail("Online verification could not resume its in-memory save.");
					yield break;
				}
				session.MaxPlayers = ((pass == 2) ? 1 : 2);
				if (pass == 2)
				{
					session.StartLocalHost();
				}
				Task host = ((pass == 2) ? Task.CompletedTask : session.HostRelayAsync());
				float deadline = Time.realtimeSinceStartup + 75f;
				while (!host.IsCompleted && Time.realtimeSinceStartup < deadline)
				{
					yield return null;
				}
				if (!host.IsCompleted || host.IsFaulted || !session.IsHost || !string.IsNullOrEmpty(session.LastError))
				{
					Fail("Online host verification failed: " + session.LastError);
					yield break;
				}
				CampaignSessionDirector campaign = CampaignSessionDirector.Instance;
				bool startedLevel = false;
				deadline = Time.realtimeSinceStartup + 20f;
				while (Time.realtimeSinceStartup < deadline)
				{
					bool flag;
					startedLevel = (flag = campaign != null && campaign.TryStartSelectedCampaign());
					if (flag)
					{
						break;
					}
					yield return null;
				}
				if (!startedLevel)
				{
					Fail("Online host did not start the selected campaign.");
					yield break;
				}
				deadline = Time.realtimeSinceStartup + 120f;
				while (Time.realtimeSinceStartup < deadline && (HaystackDirector.ActiveServerDirector == null || !HaystackDirector.ActiveServerDirector.IsSpawned))
				{
					yield return null;
				}
				if (HaystackDirector.ActiveServerDirector == null || !HaystackDirector.ActiveServerDirector.IsSpawned)
				{
					Fail("Online farm did not spawn.");
					yield break;
				}
				bool admin = DeveloperAccessPolicy.IsAuthorizedNetworkClient(session.NetworkManager, 0uL);
				if (admin != DeveloperAccessPolicy.IsLocalDeveloper || DeveloperAccessPolicy.IsAuthorizedNetworkClient(session.NetworkManager, 9876uL))
				{
					Fail("Online host admin authorization did not match its Steam identity.");
					yield break;
				}
				if (admin)
				{
					CampaignVanHub van = CampaignVanHub.Active;
					string feedback = null;
					Action<string> received = (string text) =>
					{
						feedback = text;
					};
					if (van == null)
					{
						Fail("Admin verification could not find the van.");
						yield break;
					}
					van.AdminCommandCompleted += received;
					bool requested = van.RequestAdminCommand(AdminCommand.HealCrew);
					deadline = Time.realtimeSinceStartup + 5f;
					while (requested && feedback == null && Time.realtimeSinceStartup < deadline)
					{
						yield return null;
					}
					van.AdminCommandCompleted -= received;
					if (!requested || feedback != "Crew healed.")
					{
						Fail("Authenticated admin command failed: " + feedback);
						yield break;
					}
				}
				Debug.Log("[Online verification] " + pass switch
				{
					1 => "LOAD", 
					0 => "CREATE", 
					_ => "SOLO", 
				} + " reached the farm; WSS=" + session.UnityTransport.UseWebSockets + "; ADMIN=" + admin);
				Task stop = session.ShutdownAsync();
				deadline = Time.realtimeSinceStartup + 20f;
				while (!stop.IsCompleted && Time.realtimeSinceStartup < deadline)
				{
					yield return null;
				}
				if (!stop.IsCompleted || stop.IsFaulted || session.IsListening)
				{
					Fail("Online session did not stop cleanly.");
					yield break;
				}
				yield return SceneManager.LoadSceneAsync("Lobby");
				yield return null;
			}
			Debug.Log("NEEDLE_ONLINE_SESSION_OK CREATE=1 LOAD=1 SOLO=1 TRANSIENT_SAVE=1");
			TryReadUIntArgument("-needleExpectedSteamAppId", out var value);
			Debug.Log(string.Format("{0} APP_ID={1} GAMEPLAY_VERIFIED=1", "NEEDLE_STEAM_STARTUP_OK", value));
			Application.Quit(0);
		}

		private IEnumerator VerifyFarmScene()
		{
			yield return null;
			yield return new WaitForEndOfFrame();
			AsyncOperation load = SceneManager.LoadSceneAsync("NeedleInAHaystack", LoadSceneMode.Single);
			if (load == null)
			{
				Fail("Game scene is absent from the built scene table.");
				yield break;
			}
			float deadline = Time.realtimeSinceStartup + 120f;
			while (!load.isDone)
			{
				if (Time.realtimeSinceStartup >= deadline)
				{
					Fail("Game scene did not finish loading before the smoke-test timeout.");
					yield break;
				}
				yield return null;
			}
			yield return null;
			yield return null;
			HaystackDirector haystackDirector = UnityEngine.Object.FindFirstObjectByType<HaystackDirector>(FindObjectsInactive.Exclude);
			if (haystackDirector == null)
			{
				Fail("Game scene loaded without its HaystackDirector.");
				yield break;
			}
			yield return new WaitForEndOfFrame();
			Material sky = RenderSettings.skybox;
			var art = UnityEngine.Object.FindFirstObjectByType<RecoveryArt>();
			bool winter = art != null && art.IsActiveWinterSky(sky);
			bool supported = sky != null && sky.shader != null && sky.shader.isSupported;
			bool valid = supported && (winter
				? sky.HasProperty("_SkySaturation") && Mathf.Approximately(sky.GetFloat("_SkySaturation"), 1.38f)
				: sky.shader.name == "Needle/Independent Farm Sky" && sky.HasProperty("_MainTex") && sky.GetTexture("_MainTex") != null);
			if (!valid)
			{
				Fail($"Invalid active farm sky. Material={sky?.name}, shader={sky?.shader?.name}, winter={winter}.");
				yield break;
			}
			Debug.Log($"[Farm sky] Material={sky.name}, shader={sky.shader.name}, winter={winter}");
			string[] args = Environment.GetCommandLineArgs();
			int capture = Array.IndexOf(args, "-needleFarmScreenshot");
			if (capture >= 0 && capture + 1 < args.Length)
			{
				Texture2D frame = ScreenCapture.CaptureScreenshotAsTexture();
				File.WriteAllBytes(args[capture + 1], frame.EncodeToPNG());
				Destroy(frame);
			}
			if (!AuthoredMapBuildSnapshot.WriteWhenRequested(haystackDirector.gameObject.scene))
			{
				Fail("Could not capture the built map for comparison with its authoring snapshot.");
				yield break;
			}
			Debug.Log("[HaystackBuildSmokeVerifier] NEEDLE_FARM_SMOKE_OK");
			Application.Quit(0);
		}

		private static bool HasCommandLineSwitch(string expected)
		{
			string[] commandLineArgs = Environment.GetCommandLineArgs();
			for (int i = 0; i < commandLineArgs.Length; i++)
			{
				if (string.Equals(commandLineArgs[i], expected, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
			return false;
		}

		private static bool TryReadUIntArgument(string name, out uint value)
		{
			string[] commandLineArgs = Environment.GetCommandLineArgs();
			for (int i = 0; i < commandLineArgs.Length - 1; i++)
			{
				if (string.Equals(commandLineArgs[i], name, StringComparison.OrdinalIgnoreCase) && uint.TryParse(commandLineArgs[i + 1], out value))
				{
					return true;
				}
			}
			value = 0u;
			return false;
		}

		private static void Fail(string reason)
		{
			Debug.LogError("[HaystackBuildSmokeVerifier] NEEDLE_FARM_SMOKE_FAILED: " + reason);
			Application.Quit(17);
		}
	}
}

