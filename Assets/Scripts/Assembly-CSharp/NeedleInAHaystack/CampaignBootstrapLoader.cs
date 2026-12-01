using System;
using System.Collections;
using System.Globalization;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-8000)]
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkManager), typeof(CampaignSessionDirector))]
	public sealed class CampaignBootstrapLoader : MonoBehaviour
	{
		[SerializeField]
		private NetworkManager networkManager;

		[SerializeField]
		private CampaignSessionDirector sessionDirector;

		private string preloadSceneName;

		private void Reset()
		{
			networkManager = GetComponent<NetworkManager>();
			sessionDirector = GetComponent<CampaignSessionDirector>();
		}

		private void Awake()
		{
			if (networkManager == null)
			{
				networkManager = GetComponent<NetworkManager>();
			}
			if (sessionDirector == null)
			{
				sessionDirector = GetComponent<CampaignSessionDirector>();
			}
			preloadSceneName = SceneManager.GetActiveScene().name;
			Application.backgroundLoadingPriority = ThreadPriority.Normal;
			ShaderWarmupGate.BeginBarrier();
		}

		private IEnumerator Start()
		{
			yield return null;
			if (RoyaleSession.IsDedicatedServer)
			{
				yield break;
			}
			yield return ShaderWarmupGate.WarmUpRequiredShaders();
			if (!ShaderWarmupGate.IsReady)
			{
				Debug.LogError("[CampaignBootstrapLoader] Lobby load cancelled because startup shader preparation failed: " + ShaderWarmupGate.FailureReason, this);
				yield break;
			}
			yield return null;
			bool flag = TryReadSmokeLevelIndex(out var levelIndex);
			if (HasArgument("-ctr-smoke-indoor"))
			{
				Debug.LogError("[CampaignBootstrapLoader] -ctr-smoke-indoor is archived and unsupported for release validation; use -ctr-smoke-level <index>.", this);
				Application.Quit(3);
			}
			else
			{
				if (sessionDirector == null || sessionDirector.IsLobbyScene || SceneManager.GetActiveScene().name != preloadSceneName)
				{
					yield break;
				}
				if (networkManager != null && networkManager.IsListening)
				{
					if (networkManager.IsServer && (sessionDirector.TryReturnToLobby() & flag))
					{
						StartCoroutine(LoadSmokeDestinationWhenLobbyReady(levelIndex));
					}
				}
				else
				{
					yield return LoadInitialLobbyAsync(sessionDirector.LobbySceneName);
				}
			}
		}

		private IEnumerator LoadInitialLobbyAsync(string sceneName)
		{
#if UNITY_EDITOR
			if (!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode || Application.exitCancellationToken.IsCancellationRequested)
			{
				yield break;
			}
#endif
			AsyncOperation load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
			if (load == null)
			{
				Debug.LogError("[CampaignBootstrapLoader] Could not begin asynchronous Lobby load for scene '" + sceneName + "'.", this);
				yield break;
			}
			load.allowSceneActivation = false;
			while (load.progress < 0.9f)
			{
				yield return null;
			}
			yield return null;
			load.allowSceneActivation = true;
			while (!load.isDone)
			{
				yield return null;
			}
		}

		private IEnumerator LoadSmokeDestinationWhenLobbyReady(int levelIndex)
		{
			float deadline = Time.realtimeSinceStartup + 15f;
			while (Time.realtimeSinceStartup < deadline && (sessionDirector == null || !sessionDirector.IsLobbyScene || !sessionDirector.CanHostStart))
			{
				yield return null;
			}
			yield return new WaitForSecondsRealtime(3f);
			if (!(sessionDirector != null) || !sessionDirector.TryStartUnlockedLevel(levelIndex))
			{
				string arg = ((sessionDirector != null) ? sessionDirector.LastTransitionError : "campaign session director is unavailable");
				Debug.LogError("[CampaignBootstrapLoader] Smoke state: activeScene=" + SceneManager.GetActiveScene().name + ", " + $"isLobby={sessionDirector != null && sessionDirector.IsLobbyScene}, " + $"canHostTransition={sessionDirector != null && sessionDirector.CanHostTransition}, " + $"isListening={networkManager != null && networkManager.IsListening}, " + $"isHost={networkManager != null && networkManager.IsHost}, " + $"sceneManager={networkManager != null && networkManager.SceneManager != null}, " + $"campaignLevels={(sessionDirector?.Campaign?.LevelCount).GetValueOrDefault()}, " + $"progressService={CampaignProgressService.Instance != null}.", this);
				Debug.LogError(string.Format("[{0}] Smoke level {1} load failed: {2}", "CampaignBootstrapLoader", levelIndex + 1, arg), this);
			}
			else
			{
				Debug.Log(string.Format("[{0}] Smoke level {1} load started.", "CampaignBootstrapLoader", levelIndex + 1), this);
			}
		}

		public static bool TryValidateSmokeDestination(NetworkManager manager, CampaignSessionDirector director, out string reason)
		{
			string[] commandLineArgs = Environment.GetCommandLineArgs();
			bool flag = HasArgument(commandLineArgs, "-ctr-smoke-level");
			bool flag2 = HasArgument(commandLineArgs, "-ctr-smoke-indoor");
			bool flag3 = TryReadSmokeLevelIndex(commandLineArgs, out var levelIndex);
			if (flag && !flag3)
			{
				return FailSmokeValidation("-ctr-smoke-level is present but does not contain a non-negative integer.", out reason);
			}
			if (flag2)
			{
				return FailSmokeValidation("-ctr-smoke-indoor is archived and unsupported; use -ctr-smoke-level <index>.", out reason);
			}
			if (flag3 & flag2)
			{
				return FailSmokeValidation("multiple smoke destinations were requested.", out reason);
			}
			if (manager == null || !manager.IsListening || !manager.IsHost)
			{
				return FailSmokeValidation("the host NetworkManager is not listening.", out reason);
			}
			if (director == null || !director.isActiveAndEnabled)
			{
				return FailSmokeValidation("the CampaignSessionDirector is unavailable.", out reason);
			}
			if (CampaignSessionDirector.Instance != director || director.Campaign == null || manager.SceneManager == null || !manager.NetworkConfig.EnableSceneManagement)
			{
				return FailSmokeValidation("the active campaign director or NGO scene manager is not configured.", out reason);
			}
			if (director.IsTransitionInProgress || director.IsVanTransitionMasked || !director.IsCurrentSceneReadyForVan)
			{
				return FailSmokeValidation("the campaign scene transition has not fully settled.", out reason);
			}
			NetworkObject networkObject = manager.LocalClient?.PlayerObject;
			if (networkObject == null || !networkObject.IsSpawned || !networkObject.gameObject.activeInHierarchy || networkObject.OwnerClientId != 0L)
			{
				return FailSmokeValidation("the host PlayerObject is not spawned.", out reason);
			}
			Scene activeScene = SceneManager.GetActiveScene();
			if (!flag3 && !flag2)
			{
				if (!director.IsLobbyScene || !string.Equals(activeScene.name, director.LobbySceneName, StringComparison.OrdinalIgnoreCase))
				{
					return FailSmokeValidation("expected Lobby '" + director.LobbySceneName + "', but active scene is '" + activeScene.name + "'.", out reason);
				}
				reason = string.Empty;
				return true;
			}
			CampaignDefinition campaign = director.Campaign;
			if (campaign == null || !campaign.TryGetLevel(levelIndex, out var level))
			{
				return FailSmokeValidation($"campaign level index {levelIndex} is not defined.", out reason);
			}
			if (!string.Equals(activeScene.name, level.SceneName, StringComparison.OrdinalIgnoreCase) || director.CurrentLevelIndex != levelIndex)
			{
				return FailSmokeValidation($"expected campaign level {levelIndex + 1} scene '{level.SceneName}', " + $"but active scene is '{activeScene.name}' and director index is {director.CurrentLevelIndex}.", out reason);
			}
			CampaignVanHub[] array = UnityEngine.Object.FindObjectsByType<CampaignVanHub>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			CampaignVanHub campaignVanHub = null;
			int num = 0;
			foreach (CampaignVanHub campaignVanHub2 in array)
			{
				if (!(campaignVanHub2 == null) && !(campaignVanHub2.gameObject.scene.handle != activeScene.handle) && campaignVanHub2.IsSpawned && campaignVanHub2.isActiveAndEnabled)
				{
					campaignVanHub = campaignVanHub2;
					num++;
				}
			}
			if (num != 1)
			{
				return FailSmokeValidation($"expected exactly one spawned CampaignVanHub, found {num}.", out reason);
			}
			if (campaignVanHub.Phase != VanDeparturePhase.ParkedLocked && campaignVanHub.Phase != VanDeparturePhase.ParkedClosed)
			{
				return FailSmokeValidation($"campaign van is in transitional phase {campaignVanHub.Phase}; expected a settled parked phase.", out reason);
			}
			if (!HasValidSmokeTerrain(activeScene, out var reason2))
			{
				return FailSmokeValidation(reason2, out reason);
			}
			int num2 = CountSpawnedInScene(UnityEngine.Object.FindObjectsByType<NetworkLevelCoordinator>(FindObjectsInactive.Include, FindObjectsSortMode.None), activeScene);
			if (num2 != 1)
			{
				return FailSmokeValidation($"expected exactly one spawned NetworkLevelCoordinator, found {num2}.", out reason);
			}
			NetworkLevelTimer[] array2 = UnityEngine.Object.FindObjectsByType<NetworkLevelTimer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			NetworkLevelTimer networkLevelTimer = null;
			int num3 = 0;
			foreach (NetworkLevelTimer networkLevelTimer2 in array2)
			{
				if (!(networkLevelTimer2 == null) && !(networkLevelTimer2.gameObject.scene.handle != activeScene.handle) && networkLevelTimer2.IsSpawned && networkLevelTimer2.isActiveAndEnabled)
				{
					networkLevelTimer = networkLevelTimer2;
					num3++;
				}
			}
			if (num3 != 1)
			{
				return FailSmokeValidation($"expected exactly one spawned NetworkLevelTimer, found {num3}.", out reason);
			}
			if (!HasHealthySmokeArrival(campaignVanHub.Phase, networkLevelTimer.Phase))
			{
				return FailSmokeValidation($"level timer {networkLevelTimer.Phase} does not match parked van phase {campaignVanHub.Phase}.", out reason);
			}
			reason = string.Empty;
			return true;
		}

		internal static bool HasHealthySmokeArrival(VanDeparturePhase van, LevelTimerPhase timer)
		{
			if (van != VanDeparturePhase.ParkedClosed || timer != LevelTimerPhase.Waiting)
			{
				if (van == VanDeparturePhase.ParkedLocked)
				{
					return timer == LevelTimerPhase.Running;
				}
				return false;
			}
			return true;
		}

		private static bool HasValidSmokeTerrain(Scene activeScene, out string reason)
		{
			Terrain[] array = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			foreach (Terrain terrain in array)
			{
				if (!(terrain == null) && !(terrain.gameObject.scene.handle != activeScene.handle) && terrain.isActiveAndEnabled && !(terrain.terrainData == null))
				{
					TerrainCollider component = terrain.GetComponent<TerrainCollider>();
					HandheldPlacementSurface component2 = terrain.GetComponent<HandheldPlacementSurface>();
					if (component != null && component.enabled && component.gameObject.activeInHierarchy && component.terrainData == terrain.terrainData && component2 != null && component2.isActiveAndEnabled && component2.AcceptsFloorAnchors)
					{
						reason = string.Empty;
						return true;
					}
				}
			}
			reason = "the active level has no enabled Terrain with TerrainData, an enabled TerrainCollider, and HandheldPlacementSurface.";
			return false;
		}

		private static int CountSpawnedInScene<T>(T[] behaviours, Scene activeScene) where T : NetworkBehaviour
		{
			int num = 0;
			foreach (T val in behaviours)
			{
				if (val != null && val.gameObject.scene.handle == activeScene.handle && val.IsSpawned && val.isActiveAndEnabled)
				{
					num++;
				}
			}
			return num;
		}

		private static bool FailSmokeValidation(string message, out string reason)
		{
			reason = message ?? "unknown smoke validation failure";
			return false;
		}

		private static bool HasArgument(string expected)
		{
			return HasArgument(Environment.GetCommandLineArgs(), expected);
		}

		private static bool HasArgument(string[] arguments, string expected)
		{
			for (int i = 0; i < arguments.Length; i++)
			{
				if (string.Equals(arguments[i], expected, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
			return false;
		}

		private static bool TryReadSmokeLevelIndex(out int levelIndex)
		{
			return TryReadSmokeLevelIndex(Environment.GetCommandLineArgs(), out levelIndex);
		}

		private static bool TryReadSmokeLevelIndex(string[] arguments, out int levelIndex)
		{
			for (int i = 0; i < arguments.Length - 1; i++)
			{
				if (string.Equals(arguments[i], "-ctr-smoke-level", StringComparison.OrdinalIgnoreCase) && int.TryParse(arguments[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out levelIndex) && levelIndex >= 0)
				{
					return true;
				}
			}
			levelIndex = -1;
			return false;
		}
	}
}
