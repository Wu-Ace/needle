using System;
using System.Collections;
using NeedleInAHaystack.Gameplay;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-10000)]
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkManager))]
	public sealed class CampaignSessionDirector : MonoBehaviour
	{
		private const string CampaignRunSummaryMessage = "ctr.campaign-run-summary.v1";

		private const string CrewSceneExitFadeMessage = "ctr.crew-scene-exit-fade.v1";

		[SerializeField]
		private NetworkManager networkManager;

		[SerializeField]
		private CampaignDefinition campaign;

		[SerializeField]
		private CampaignProgressService progressService;

		[SerializeField]
		private string lobbySceneName = "Lobby";

		[SerializeField]
		private string indoorStaircaseSceneName = "IndoorStaircase";

		[Tooltip("Archived editor prototype used only when designers open it directly.")]
		[SerializeField]
		private string outdoorWorldSceneName = "OutdoorWorld";

		[SerializeField]
		private bool persistAcrossScenes = true;

		private bool transitionInProgress;

		private ThreadPriority? previousLoadingPriority;

		private bool offlineLobbyRecoveryScheduled;

		private bool failedLoadRecoveryScheduled;

		private int requestedCampaignLevelIndex = -1;

		private string requestedSceneName = string.Empty;

		private string bootstrapSceneName = string.Empty;

		private NetworkSceneManager hookedNetworkSceneManager;

		private bool summaryHandlerRegistered;

		private bool observedManagedSceneLoad;

		private bool networkSceneReadinessPending;

		private string allPeersReadySceneName = string.Empty;

		private static int activeSceneHandle = int.MinValue;

		private static string activeSceneName = string.Empty;

		public static CampaignSessionDirector Instance { get; private set; }

		public CampaignDefinition Campaign => campaign;

		public string LobbySceneName => lobbySceneName;

		private static string ActiveSceneName
		{
			get
			{
				Scene activeScene = SceneManager.GetActiveScene();
				if (activeScene.handle != activeSceneHandle)
				{
					activeSceneHandle = activeScene.handle;
					activeSceneName = activeScene.name ?? string.Empty;
				}
				return activeSceneName;
			}
		}

		public string IndoorStaircaseSceneName => indoorStaircaseSceneName;

		public bool IsLobbyScene => string.Equals(ActiveSceneName, lobbySceneName, StringComparison.OrdinalIgnoreCase);

		public bool IsIndoorStaircaseScene => string.Equals(ActiveSceneName, indoorStaircaseSceneName, StringComparison.OrdinalIgnoreCase);

		public bool IsOutdoorWorldScene => string.Equals(ActiveSceneName, outdoorWorldSceneName, StringComparison.OrdinalIgnoreCase);

		public bool IsGameplayScene
		{
			get
			{
				if (!IsOutdoorWorldScene && !IsIndoorStaircaseScene)
				{
					return CurrentLevelIndex >= 0;
				}
				return true;
			}
		}

		public bool IsTransitionInProgress => transitionInProgress;

		public bool IsVanTransitionMasked { get; private set; }

		public bool IsCurrentSceneReadyForVan
		{
			get
			{
				if (networkManager == null || !networkManager.IsListening || networkManager.SceneManager == null || !networkManager.NetworkConfig.EnableSceneManagement)
				{
					return true;
				}
				if (!observedManagedSceneLoad)
				{
					return !transitionInProgress;
				}
				if (!networkSceneReadinessPending)
				{
					return string.Equals(allPeersReadySceneName, ActiveSceneName, StringComparison.OrdinalIgnoreCase);
				}
				return false;
			}
		}

		public bool HasAuthoritativeRunSummary { get; private set; }

		public int AuthoritativeSlotIndex { get; private set; } = -1;

		public int AuthoritativeLevelIndex { get; private set; } = -1;

		public int AuthoritativeMoney { get; private set; }

		public int AuthoritativeCompletedLevelCount { get; private set; }

		public int AuthoritativeRunSeed { get; private set; }

		public int AuthoritativeGenerationVersion { get; private set; } = 1;

		public bool CanHostStart
		{
			get
			{
				if (IsLobbyScene && campaign != null && progressService != null)
				{
					return CanHostTransition;
				}
				return false;
			}
		}

		public bool CanHostTransition
		{
			get
			{
				if (!transitionInProgress && networkManager != null && networkManager.IsListening && networkManager.IsServer && networkManager.SceneManager != null)
				{
					return networkManager.NetworkConfig.EnableSceneManagement;
				}
				return false;
			}
		}

		public int CurrentLevelIndex
		{
			get
			{
				if (!(campaign != null))
				{
					return -1;
				}
				return FindCampaignSceneIndex(ActiveSceneName);
			}
		}

		public string LastTransitionError { get; private set; } = string.Empty;

		public event Action Changed;

		public event Action<string> TransitionStarted;

		public event Action<string> TransitionFailed;

		public event Action<int, string> CampaignLevelLoadStarted;

		public event Action<int, string> CampaignLevelLoadCompleted;

		public event Action<int, string> CampaignLevelLoadFailed;

		public event Action<bool> VanTransitionMaskChanged;

		public event Action CrewSceneExitFadeRequested;

		public event Action<string> AllPeersSceneReady;

		private int FindCampaignSceneIndex(string sceneName)
		{
			if (!(sceneName == "Competitive Mode"))
			{
				if (!(campaign != null))
				{
					return -1;
				}
				return campaign.FindLevelIndexBySceneName(sceneName);
			}
			return 0;
		}

		private void Reset()
		{
			networkManager = GetComponent<NetworkManager>();
		}

		private void Awake()
		{
			if (Instance != null && Instance != this)
			{
				base.gameObject.SetActive(value: false);
				UnityEngine.Object.Destroy(base.gameObject);
				return;
			}
			Instance = this;
			bootstrapSceneName = base.gameObject.scene.name;
			if (networkManager == null)
			{
				networkManager = GetComponent<NetworkManager>();
			}
			if (string.IsNullOrWhiteSpace(lobbySceneName))
			{
				lobbySceneName = "Lobby";
			}
			else
			{
				lobbySceneName = lobbySceneName.Trim();
			}
			if (string.IsNullOrWhiteSpace(indoorStaircaseSceneName))
			{
				indoorStaircaseSceneName = "IndoorStaircase";
			}
			else
			{
				indoorStaircaseSceneName = indoorStaircaseSceneName.Trim();
			}
			outdoorWorldSceneName = (string.IsNullOrWhiteSpace(outdoorWorldSceneName) ? "OutdoorWorld" : outdoorWorldSceneName.Trim());
			ResolveProgressService();
			if (string.Equals(lobbySceneName, bootstrapSceneName, StringComparison.OrdinalIgnoreCase))
			{
				LastTransitionError = "Lobby must be a separate scene from the persistent Bootstrap preload.";
				Debug.LogError("[CampaignSessionDirector] " + LastTransitionError, this);
			}
			if (persistAcrossScenes)
			{
				UnityEngine.Object.DontDestroyOnLoad(base.gameObject);
			}
		}

		private void OnEnable()
		{
			SceneManager.activeSceneChanged += HandleActiveSceneChanged;
			if (networkManager != null)
			{
				networkManager.OnServerStarted += HandleNetworkStarted;
				networkManager.OnClientStarted += HandleNetworkStarted;
				networkManager.OnClientConnectedCallback += HandleClientConnected;
				networkManager.OnClientStopped += HandleNetworkStopped;
				networkManager.OnServerStopped += HandleNetworkStopped;
			}
			HookNetworkSceneEvents();
			RegisterRunSummaryHandler();
			if (progressService != null)
			{
				progressService.ProgressChanged += HandleLocalProgressChanged;
			}
		}

		private void RestoreLoadingPriority()
		{
			if (previousLoadingPriority.HasValue)
			{
				Application.backgroundLoadingPriority = previousLoadingPriority.Value;
				previousLoadingPriority = null;
			}
		}

		private void OnDisable()
		{
			RestoreLoadingPriority();
			SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
			if (networkManager != null)
			{
				networkManager.OnServerStarted -= HandleNetworkStarted;
				networkManager.OnClientStarted -= HandleNetworkStarted;
				networkManager.OnClientConnectedCallback -= HandleClientConnected;
				networkManager.OnClientStopped -= HandleNetworkStopped;
				networkManager.OnServerStopped -= HandleNetworkStopped;
			}
			UnhookNetworkSceneEvents();
			UnregisterRunSummaryHandler();
			if (progressService != null)
			{
				progressService.ProgressChanged -= HandleLocalProgressChanged;
			}
		}

		private void OnDestroy()
		{
			if (Instance == this)
			{
				Instance = null;
			}
		}

		public bool TryStartUnlockedLevel(int levelIndex)
		{
			DemoReleasePolicy.ClearThankYou();
			if (!CanHostStart)
			{
				return SetFailure("Only the listening host can start a campaign level from the lobby.");
			}
			ResolveProgressService();
			if (progressService == null || !progressService.IsLevelUnlocked(levelIndex))
			{
				return SetFailure("That campaign level is locked for the host.");
			}
			return TryLoadCampaignLevel(levelIndex);
		}

		public bool TryStartNewCampaign(int slotIndex)
		{
			if (!CanHostStart)
			{
				return SetFailure("Only the listening host can start a new campaign from Lobby.");
			}
			ResolveProgressService();
			if (progressService != null && progressService.StartNewRun(slotIndex))
			{
				return TryStartUnlockedLevel(0);
			}
			return false;
		}

		public bool TryResumeCampaign(int slotIndex)
		{
			if (!CanHostStart)
			{
				return SetFailure("Only the listening host can resume a campaign from Lobby.");
			}
			ResolveProgressService();
			if (progressService == null || !progressService.ResumeSlot(slotIndex))
			{
				return SetFailure("Select a non-empty host campaign slot before resuming.");
			}
			return TryStartUnlockedLevel(progressService.ResumeLevelIndex);
		}

		public bool TryReloadFarmAsHost()
		{
			if (!CanHostTransition)
			{
				return SetFailure("Only the listening host can reload the farm.");
			}
			ResolveProgressService();
			if (progressService == null || !progressService.SelectedSlotHasRun)
			{
				return SetFailure("Select or create a host campaign slot before starting.");
			}
			return TryLoadCampaignLevel(progressService.ResumeLevelIndex);
		}

		public bool TryStartSelectedCampaign()
		{
			ResolveProgressService();
			if (progressService == null || !progressService.SelectedSlotHasRun)
			{
				return SetFailure("Select or create a host campaign slot before starting.");
			}
			return TryStartUnlockedLevel(progressService.ResumeLevelIndex);
		}

		public void BeginVanTransitionMask()
		{
			SetVanTransitionMask(active: true);
		}

		public void NotifyVanArrivalReady()
		{
			SetVanTransitionMask(active: false);
		}

		public void CancelVanTransitionMask()
		{
			SetVanTransitionMask(active: false);
		}

		public bool TryStartIndoorStaircase()
		{
			if (!CanHostStart)
			{
				return SetFailure("Only the listening host can start the Grand Staircase from the lobby.");
			}
			return TryLoadScene(indoorStaircaseSceneName);
		}

		public bool TryLoadCompletedNextLevel(int completedLevelIndex)
		{
			if (!CanHostTransition)
			{
				return SetFailure("Only the listening host can continue the campaign.");
			}
			int levelIndex = completedLevelIndex + 1;
			if (CurrentLevelIndex != completedLevelIndex)
			{
				return SetFailure("The active scene does not match the completed campaign level.");
			}
			return TryLoadCampaignLevel(levelIndex);
		}

		public bool TryLoadDeveloperCampaignLevel(int levelIndex)
		{
			return SetFailure("Developer map switching is disabled in release builds.");
		}

		public bool TryReturnToLobby()
		{
			if (!CanHostTransition)
			{
				return SetFailure("Only the listening host can return the session to the lobby.");
			}
			if (IsLobbyScene)
			{
				LastTransitionError = string.Empty;
				return true;
			}
			return TryLoadScene(lobbySceneName);
		}

		private bool TryLoadCampaignLevel(int levelIndex)
		{
			if (campaign == null || !campaign.TryGetLevel(levelIndex, out var level))
			{
				return SetFailure("Campaign level metadata is missing.");
			}
			if (string.IsNullOrWhiteSpace(level.SceneName))
			{
				return SetFailure("Campaign level '" + level.LevelId + "' has no scene name.");
			}
			if (levelIndex > 0 && !Application.CanStreamedLevelBeLoaded(level.SceneName) && campaign.TryGetLevel(0, out var level2))
			{
				levelIndex = 0;
				level = level2;
			}
			ResolveProgressService();
			if (progressService != null && progressService.SelectedSlotHasRun && !progressService.TryBeginLevelTransition(levelIndex))
			{
				return SetCampaignLevelFailure(levelIndex, level.SceneName, progressService.LastPersistenceError);
			}
			CampaignProgressService campaignProgressService = progressService;
			return TryLoadScene(((object)campaignProgressService != null && campaignProgressService.SelectedIsCompetitive && CompetitiveReleasePolicy.Available) ? "Competitive Mode" : level.SceneName, levelIndex);
		}

		private bool TryLoadScene(string sceneName, int campaignLevelIndex = -1)
		{
			if (!CanHostTransition)
			{
				return SetFailure("A campaign scene transition is already in progress or unavailable.");
			}
			MarkNetworkScenePending(sceneName);
			SceneEventProgressStatus sceneEventProgressStatus = networkManager.SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
			if (sceneEventProgressStatus != SceneEventProgressStatus.Started)
			{
				networkSceneReadinessPending = false;
				allPeersReadySceneName = SceneManager.GetActiveScene().name;
				if (campaignLevelIndex >= 0)
				{
					ResolveProgressService();
					progressService?.TryClearPendingTransition();
				}
				CancelVanTransitionMask();
				if (campaignLevelIndex < 0)
				{
					return SetFailure($"Could not load '{sceneName}': {sceneEventProgressStatus}.");
				}
				return SetCampaignLevelFailure(campaignLevelIndex, sceneName, $"Could not load '{sceneName}': {sceneEventProgressStatus}.");
			}
			transitionInProgress = true;
			if (campaignLevelIndex >= 0 && IsLobbyScene)
			{
				previousLoadingPriority = Application.backgroundLoadingPriority;
				Application.backgroundLoadingPriority = ThreadPriority.High;
			}
			requestedCampaignLevelIndex = campaignLevelIndex;
			requestedSceneName = sceneName;
			LastTransitionError = string.Empty;
			TransitionStarted?.Invoke(sceneName);
			if (campaignLevelIndex >= 0)
			{
				CampaignLevelLoadStarted?.Invoke(campaignLevelIndex, sceneName);
			}
			Changed?.Invoke();
			return true;
		}

		private bool SetFailure(string message)
		{
			LastTransitionError = message;
			TransitionFailed?.Invoke(message);
			Changed?.Invoke();
			return false;
		}

		private bool SetCampaignLevelFailure(int levelIndex, string sceneName, string message)
		{
			CampaignLevelLoadFailed?.Invoke(levelIndex, sceneName);
			return SetFailure(message);
		}

		private void HandleActiveSceneChanged(Scene _, Scene __)
		{
			RestoreLoadingPriority();
			if (IsLobbyScene)
			{
				DemoReleasePolicy.ClearThankYou();
			}
			if (networkManager == null || !networkManager.IsListening)
			{
				transitionInProgress = false;
			}
			if (IsLobbyScene)
			{
				CancelVanTransitionMask();
				ResolveProgressService();
				progressService?.ClearDeveloperPreview();
			}
			LastTransitionError = string.Empty;
			ResolveProgressService();
			StartCoroutine(ApplySceneStateNextFrame());
			Changed?.Invoke();
		}

		private void HandleNetworkStarted()
		{
			HookNetworkSceneEvents();
			RegisterRunSummaryHandler();
			PublishRunSummaryToAll();
			StartCoroutine(ApplySceneStateNextFrame());
		}

		private void HandleClientConnected(ulong clientId)
		{
			PublishRunSummaryToClient(clientId);
			StartCoroutine(ApplySceneStateNextFrame());
		}

		private void HandleNetworkStopped(bool _)
		{
			RestoreLoadingPriority();
			FilmCameraController.EndSessionView();
			ResolveProgressService();
			progressService?.ClearDeveloperPreview();
			UnregisterRunSummaryHandler();
			HasAuthoritativeRunSummary = false;
			AuthoritativeSlotIndex = -1;
			AuthoritativeLevelIndex = -1;
			AuthoritativeMoney = 0;
			AuthoritativeCompletedLevelCount = 0;
			AuthoritativeRunSeed = 0;
			AuthoritativeGenerationVersion = 1;
			observedManagedSceneLoad = false;
			networkSceneReadinessPending = false;
			allPeersReadySceneName = string.Empty;
			CancelVanTransitionMask();
			Changed?.Invoke();
			if (!offlineLobbyRecoveryScheduled)
			{
				offlineLobbyRecoveryScheduled = true;
				StartCoroutine(ReturnToLobbyWhenFullyOffline());
			}
		}

		internal void ReturnOfflineToMenu()
		{
			if (!(networkManager != null) || !networkManager.IsListening)
			{
				HandleNetworkStopped(_: false);
			}
		}

		private IEnumerator ReturnToLobbyWhenFullyOffline()
		{
			float coverStartedAt = Time.unscaledTime;
			yield return null;
			while (networkManager != null && (networkManager.IsListening || networkManager.ShutdownInProgress))
			{
				yield return null;
			}
			for (int settleFrame = 0; settleFrame < 4; settleFrame++)
			{
				yield return null;
			}
			while (Time.unscaledTime - coverStartedAt < 0.32f)
			{
				yield return null;
			}
			offlineLobbyRecoveryScheduled = false;
			bool flag = IsGameplayScene;
			for (int i = 0; i < SceneManager.sceneCount; i++)
			{
				flag |= NeedleGameMode.IsGameplayScene(SceneManager.GetSceneAt(i));
			}
			if (flag)
			{
				transitionInProgress = true;
				if (SceneManager.LoadSceneAsync(lobbySceneName, LoadSceneMode.Single) == null)
				{
					transitionInProgress = false;
					SetFailure("Could not return offline player to Lobby scene '" + lobbySceneName + "'.");
				}
			}
		}

		private void HookNetworkSceneEvents()
		{
			NetworkSceneManager networkSceneManager = ((networkManager != null) ? networkManager.SceneManager : null);
			if (networkSceneManager != null && networkSceneManager != hookedNetworkSceneManager)
			{
				UnhookNetworkSceneEvents();
				hookedNetworkSceneManager = networkSceneManager;
				hookedNetworkSceneManager.OnSceneEvent += HandleNetworkSceneEvent;
			}
		}

		private void UnhookNetworkSceneEvents()
		{
			if (hookedNetworkSceneManager != null)
			{
				hookedNetworkSceneManager.OnSceneEvent -= HandleNetworkSceneEvent;
				hookedNetworkSceneManager = null;
			}
		}

		private void HandleNetworkSceneEvent(SceneEvent sceneEvent)
		{
			RuntimeNetworkSpawner.HandleSceneEventServer(networkManager, sceneEvent);
			if (sceneEvent.SceneEventType == SceneEventType.Load)
			{
				MarkNetworkScenePending(sceneEvent.SceneName);
				if (networkManager != null && !networkManager.IsServer)
				{
					transitionInProgress = true;
				}
				StartCoroutine(ApplySceneStateNextFrame());
				Changed?.Invoke();
			}
			else if (sceneEvent.SceneEventType == SceneEventType.Synchronize && networkManager != null && !networkManager.IsServer)
			{
				transitionInProgress = true;
				StartCoroutine(ApplySceneStateNextFrame());
				Changed?.Invoke();
			}
			else if (sceneEvent.SceneEventType == SceneEventType.SynchronizeComplete && networkManager != null && !networkManager.IsServer)
			{
				transitionInProgress = false;
				MarkAllPeersSceneReady(SceneManager.GetActiveScene().name);
				CancelVanTransitionMask();
				StartCoroutine(ApplySceneStateNextFrame());
				Changed?.Invoke();
			}
			else if (sceneEvent.SceneEventType == SceneEventType.LoadEventCompleted)
			{
				transitionInProgress = false;
				Debug.Log("[CampaignSessionDirector] Network scene load completed: " + sceneEvent.SceneName, this);
				if (sceneEvent.ClientsThatTimedOut != null && sceneEvent.ClientsThatTimedOut.Count > 0 && RoyaleSession.IsDedicatedServer && networkManager != null && networkManager.IsServer)
				{
					foreach (ulong item in sceneEvent.ClientsThatTimedOut)
					{
						Debug.LogWarning(string.Format("[{0}] Client {1} did not finish loading ", "CampaignSessionDirector", item) + "'" + sceneEvent.SceneName + "'; disconnecting it.", this);
						if (networkManager.ConnectedClients.ContainsKey(item))
						{
							networkManager.DisconnectClient(item, "Loading the match timed out. Please join again.");
						}
					}
				}
				else if (sceneEvent.ClientsThatTimedOut != null && sceneEvent.ClientsThatTimedOut.Count > 0)
				{
					string text = (string.IsNullOrWhiteSpace(sceneEvent.SceneName) ? requestedSceneName : sceneEvent.SceneName);
					int num = ((requestedCampaignLevelIndex >= 0) ? requestedCampaignLevelIndex : ((campaign != null) ? FindCampaignSceneIndex(text) : (-1)));
					ResolveProgressService();
					if (networkManager != null && networkManager.IsServer)
					{
						progressService?.TryClearPendingTransition();
					}
					CancelVanTransitionMask();
					string text2 = "Scene synchronization for '" + text + "' timed out for " + $"{sceneEvent.ClientsThatTimedOut.Count} crew member(s). Returning to Lobby.";
					if (num >= 0)
					{
						SetCampaignLevelFailure(num, text, text2);
					}
					else
					{
						SetFailure(text2);
					}
					requestedCampaignLevelIndex = -1;
					requestedSceneName = string.Empty;
					if (networkManager != null && networkManager.IsServer && !failedLoadRecoveryScheduled)
					{
						failedLoadRecoveryScheduled = true;
						StartCoroutine(ReturnNetworkSessionToLobbyAfterFailedLoad());
					}
					StartCoroutine(ApplySceneStateNextFrame());
					return;
				}
				MarkAllPeersSceneReady(sceneEvent.SceneName);
				if (networkManager != null && networkManager.IsServer)
				{
					ResetPlayersToSceneSpawnsServer();
					int num2 = ((campaign != null) ? FindCampaignSceneIndex(sceneEvent.SceneName) : (-1));
					if (num2 >= 0)
					{
						if (UnityEngine.Object.FindFirstObjectByType<CampaignVanHub>() == null)
						{
							RestartLevelTimersServer();
						}
						ResolveProgressService();
						progressService?.TryCommitLevelTransition(num2);
						CampaignLevelLoadCompleted?.Invoke(num2, sceneEvent.SceneName);
					}
					else if (string.Equals(sceneEvent.SceneName, lobbySceneName, StringComparison.OrdinalIgnoreCase))
					{
						ResolveProgressService();
						progressService?.TryClearPendingTransition();
					}
				}
				if (string.Equals(sceneEvent.SceneName, lobbySceneName, StringComparison.OrdinalIgnoreCase))
				{
					CancelVanTransitionMask();
				}
				requestedCampaignLevelIndex = -1;
				requestedSceneName = string.Empty;
				StartCoroutine(ApplySceneStateNextFrame());
				Changed?.Invoke();
			}
			else if (sceneEvent.SceneEventType == SceneEventType.LoadComplete && networkManager != null && sceneEvent.ClientId == networkManager.LocalClientId)
			{
				if (networkManager.IsServer)
				{
					ResetPlayersToSceneSpawnsServer();
				}
				StartCoroutine(ApplySceneStateNextFrame());
			}
			else if (sceneEvent.SceneEventType == SceneEventType.SynchronizeComplete && networkManager != null && sceneEvent.ClientId == networkManager.LocalClientId)
			{
				transitionInProgress = false;
				StartCoroutine(ApplySceneStateNextFrame());
				Changed?.Invoke();
			}
		}

		private void ResetPlayersToSceneSpawnsServer()
		{
			TwoHandGrabController[] array = UnityEngine.Object.FindObjectsByType<TwoHandGrabController>(FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				array[i].ForceReleaseAllServer();
			}
			PhysicsPlayerController[] array2 = UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None);
			for (int j = 0; j < array2.Length; j++)
			{
				array2[j].ResetToSpawnServer();
			}
		}

		private IEnumerator ReturnNetworkSessionToLobbyAfterFailedLoad()
		{
			yield return null;
			failedLoadRecoveryScheduled = false;
			if (!(networkManager == null) && networkManager.IsListening && networkManager.IsServer && networkManager.SceneManager != null && !IsLobbyScene)
			{
				SceneEventProgressStatus sceneEventProgressStatus = networkManager.SceneManager.LoadScene(lobbySceneName, LoadSceneMode.Single);
				if (sceneEventProgressStatus == SceneEventProgressStatus.Started)
				{
					transitionInProgress = true;
					requestedCampaignLevelIndex = -1;
					requestedSceneName = lobbySceneName;
					TransitionStarted?.Invoke(lobbySceneName);
					Changed?.Invoke();
				}
				else
				{
					transitionInProgress = false;
					SetFailure($"Could not recover the crew to Lobby after a scene timeout: {sceneEventProgressStatus}.");
				}
			}
		}

		public void RestartCurrentLevelTimersAfterVanOpenedServer()
		{
			if (!(networkManager == null) && networkManager.IsServer)
			{
				CompetitiveRace.Active?.BeginServer();
				RestartLevelTimersServer();
			}
		}

		private static void RestartLevelTimersServer()
		{
			NetworkLevelTimer[] array = UnityEngine.Object.FindObjectsByType<NetworkLevelTimer>(FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				array[i].RestartRunServer();
			}
		}

		private IEnumerator ApplySceneStateNextFrame()
		{
			yield return null;
			bool isLobbyScene = IsLobbyScene;
			PhysicsPlayerController[] array = UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i].IsOwner)
				{
					array[i].SetMenuInputMode(isLobbyScene, isLobbyScene);
					array[i].SetTransitionInputMode(transitionInProgress || IsVanTransitionMasked);
				}
			}
			if (isLobbyScene)
			{
				Cursor.lockState = CursorLockMode.None;
				Cursor.visible = true;
			}
		}

		private void SetVanTransitionMask(bool active)
		{
			if (IsVanTransitionMasked != active)
			{
				IsVanTransitionMasked = active;
				StartCoroutine(ApplySceneStateNextFrame());
				VanTransitionMaskChanged?.Invoke(active);
				Changed?.Invoke();
			}
		}

		private void MarkNetworkScenePending(string sceneName)
		{
			observedManagedSceneLoad = true;
			networkSceneReadinessPending = true;
			allPeersReadySceneName = string.Empty;
		}

		private void MarkAllPeersSceneReady(string sceneName)
		{
			observedManagedSceneLoad = true;
			networkSceneReadinessPending = false;
			allPeersReadySceneName = sceneName?.Trim() ?? string.Empty;
			AllPeersSceneReady?.Invoke(allPeersReadySceneName);
			Changed?.Invoke();
		}

		private void ResolveProgressService()
		{
			if (progressService == null)
			{
				progressService = CampaignProgressService.Instance;
			}
		}

		private void HandleLocalProgressChanged()
		{
			PublishRunSummaryToAll();
		}

		private void RegisterRunSummaryHandler()
		{
			if (!summaryHandlerRegistered && networkManager?.CustomMessagingManager != null)
			{
				networkManager.CustomMessagingManager.RegisterNamedMessageHandler("ctr.campaign-run-summary.v1", HandleRunSummaryMessage);
				networkManager.CustomMessagingManager.RegisterNamedMessageHandler("ctr.crew-scene-exit-fade.v1", HandleCrewSceneExitFadeMessage);
				summaryHandlerRegistered = true;
			}
		}

		private void UnregisterRunSummaryHandler()
		{
			if (summaryHandlerRegistered)
			{
				networkManager?.CustomMessagingManager?.UnregisterNamedMessageHandler("ctr.campaign-run-summary.v1");
				networkManager?.CustomMessagingManager?.UnregisterNamedMessageHandler("ctr.crew-scene-exit-fade.v1");
				summaryHandlerRegistered = false;
			}
		}

		public void BroadcastCrewSceneExitFadeServer()
		{
			if (networkManager == null || !networkManager.IsListening || !networkManager.IsServer || networkManager.CustomMessagingManager == null)
			{
				return;
			}
			foreach (ulong connectedClientsId in networkManager.ConnectedClientsIds)
			{
				if (connectedClientsId != 0L)
				{
					using FastBufferWriter messageStream = new FastBufferWriter(1, Allocator.Temp);
					messageStream.WriteValueSafe<byte>((byte)1, default(FastBufferWriter.ForPrimitives));
					networkManager.CustomMessagingManager.SendNamedMessage("ctr.crew-scene-exit-fade.v1", connectedClientsId, messageStream);
				}
			}
		}

		private void HandleCrewSceneExitFadeMessage(ulong senderClientId, FastBufferReader reader)
		{
			if (senderClientId == 0L && !(networkManager == null) && !networkManager.IsServer)
			{
				CrewSceneExitFadeRequested?.Invoke();
			}
		}

		private void PublishRunSummaryToAll()
		{
			if (networkManager == null || !networkManager.IsListening || !networkManager.IsServer)
			{
				return;
			}
			UpdateAuthoritativeSummaryFromHostSlot();
			if (networkManager.ConnectedClientsIds.Count == 0)
			{
				return;
			}
			using FastBufferWriter messageStream = CreateRunSummaryWriter();
			networkManager.CustomMessagingManager.SendNamedMessageToAll("ctr.campaign-run-summary.v1", messageStream);
		}

		private void PublishRunSummaryToClient(ulong clientId)
		{
			if (networkManager == null || !networkManager.IsListening || !networkManager.IsServer || clientId == 0L)
			{
				return;
			}
			UpdateAuthoritativeSummaryFromHostSlot();
			using FastBufferWriter messageStream = CreateRunSummaryWriter();
			networkManager.CustomMessagingManager.SendNamedMessage("ctr.campaign-run-summary.v1", clientId, messageStream);
		}

		public void RebroadcastRunSummaryServer()
		{
			if (networkManager == null || !networkManager.IsServer || !networkManager.IsListening)
			{
				return;
			}
			UpdateAuthoritativeSummaryFromHostSlot();
			foreach (ulong connectedClientsId in networkManager.ConnectedClientsIds)
			{
				if (connectedClientsId != 0L)
				{
					using FastBufferWriter messageStream = CreateRunSummaryWriter();
					networkManager.CustomMessagingManager.SendNamedMessage("ctr.campaign-run-summary.v1", connectedClientsId, messageStream);
				}
			}
			Changed?.Invoke();
		}

		private FastBufferWriter CreateRunSummaryWriter()
		{
			FastBufferWriter result = new FastBufferWriter(64, Allocator.Temp);
			result.WriteValueSafe<int>(HasAuthoritativeRunSummary ? 1 : 0, default(FastBufferWriter.ForPrimitives));
			result.WriteValueSafe<int>(AuthoritativeSlotIndex, default(FastBufferWriter.ForPrimitives));
			result.WriteValueSafe<int>(AuthoritativeLevelIndex, default(FastBufferWriter.ForPrimitives));
			result.WriteValueSafe<int>(AuthoritativeMoney, default(FastBufferWriter.ForPrimitives));
			result.WriteValueSafe<int>(AuthoritativeCompletedLevelCount, default(FastBufferWriter.ForPrimitives));
			result.WriteValueSafe<int>(AuthoritativeRunSeed, default(FastBufferWriter.ForPrimitives));
			result.WriteValueSafe<int>(AuthoritativeGenerationVersion, default(FastBufferWriter.ForPrimitives));
			return result;
		}

		private void HandleRunSummaryMessage(ulong senderClientId, FastBufferReader reader)
		{
			if (senderClientId == 0L)
			{
				reader.ReadValueSafe(out int value, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out int value2, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out int value3, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out int value4, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out int value5, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out int value6, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out int value7, default(FastBufferWriter.ForPrimitives));
				HasAuthoritativeRunSummary = value != 0;
				AuthoritativeSlotIndex = (HasAuthoritativeRunSummary ? Mathf.Clamp(value2, 0, 3) : (-1));
				AuthoritativeLevelIndex = (HasAuthoritativeRunSummary ? Mathf.Max(0, value3) : (-1));
				AuthoritativeMoney = Mathf.Max(0, value4);
				AuthoritativeCompletedLevelCount = Mathf.Max(0, value5);
				AuthoritativeRunSeed = value6;
				AuthoritativeGenerationVersion = Mathf.Max(1, value7);
				Changed?.Invoke();
			}
		}

		private void UpdateAuthoritativeSummaryFromHostSlot()
		{
			ResolveProgressService();
			HasAuthoritativeRunSummary = progressService != null && progressService.SelectedSlotHasRun;
			if (!HasAuthoritativeRunSummary)
			{
				AuthoritativeSlotIndex = -1;
				AuthoritativeLevelIndex = -1;
				AuthoritativeMoney = 0;
				AuthoritativeCompletedLevelCount = 0;
				AuthoritativeRunSeed = 0;
				AuthoritativeGenerationVersion = 1;
			}
			else
			{
				AuthoritativeSlotIndex = progressService.SelectedSlotIndex;
				AuthoritativeLevelIndex = (progressService.IsDeveloperPreviewActive ? progressService.CurrentLevelIndex : progressService.ResumeLevelIndex);
				AuthoritativeMoney = progressService.Money;
				CampaignSlotSummary slotSummary = progressService.GetSlotSummary(progressService.SelectedSlotIndex);
				AuthoritativeCompletedLevelCount = slotSummary.CompletedLevelCount;
				AuthoritativeRunSeed = slotSummary.RunSeed;
				AuthoritativeGenerationVersion = slotSummary.GenerationVersion;
			}
		}
	}
}
