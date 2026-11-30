using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-900)]
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject))]
	public sealed class IndoorStageDirector : NetworkBehaviour
	{
		internal struct ReplicatedState : INetworkSerializable, IEquatable<ReplicatedState>
		{
			public IndoorStagePhase Phase;

			public int ActiveStageIndex;

			public uint RunSequence;

			public double StartedAt;

			public int LastCompletedStageIndex;

			public double LastCompletionSeconds;

			public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
			{
				serializer.SerializeValue(ref Phase, default(FastBufferWriter.ForEnums));
				serializer.SerializeValue(ref ActiveStageIndex, default(FastBufferWriter.ForPrimitives));
				serializer.SerializeValue(ref RunSequence, default(FastBufferWriter.ForPrimitives));
				serializer.SerializeValue(ref StartedAt, default(FastBufferWriter.ForPrimitives));
				serializer.SerializeValue(ref LastCompletedStageIndex, default(FastBufferWriter.ForPrimitives));
				serializer.SerializeValue(ref LastCompletionSeconds, default(FastBufferWriter.ForPrimitives));
			}

			public bool Equals(ReplicatedState other)
			{
				if (Phase == other.Phase && ActiveStageIndex == other.ActiveStageIndex && RunSequence == other.RunSequence && StartedAt.Equals(other.StartedAt) && LastCompletedStageIndex == other.LastCompletedStageIndex)
				{
					return LastCompletionSeconds.Equals(other.LastCompletionSeconds);
				}
				return false;
			}

			public override bool Equals(object obj)
			{
				if (obj is ReplicatedState other)
				{
					return Equals(other);
				}
				return false;
			}

			public override int GetHashCode()
			{
				return (int)(((((((uint)((((int)Phase * 397) ^ ActiveStageIndex) * 397) ^ RunSequence) * 397) ^ (uint)StartedAt.GetHashCode()) * 397) ^ (uint)LastCompletedStageIndex) * 397) ^ LastCompletionSeconds.GetHashCode();
			}
		}

		public const int RequiredStageCount = 8;

		private const int NoQueuedStage = int.MinValue;

		private const int TutorialStageIndex = -1;

		private const int NoCompletedStage = -2;

		private static int queuedInitialStage = int.MinValue;

		[Header("Lifecycle bridge")]
		[Tooltip("Optional empty scene-wide manager. Its LevelReset event lets the existing host reset UI reset only the active landing.")]
		[SerializeField]
		private GameLevelManager lifecycleLevelManager;

		[Header("Continuous staircase")]
		[SerializeField]
		private IndoorStageSection tutorialSection;

		[SerializeField]
		private IndoorStageSection[] stages = Array.Empty<IndoorStageSection>();

		[SerializeField]
		private bool startWithTutorial = true;

		[SerializeField]
		[Range(0f, 7f)]
		private int defaultStartingStage;

		[SerializeField]
		private bool resetPlayersOnStageChange = true;

		private readonly NetworkVariable<ReplicatedState> replicatedState = new NetworkVariable<ReplicatedState>(CreateInitialState());

		private bool serverInitialized;

		private bool serverTransitioning;

		private bool handlingLifecycleReset;

		private int resolvedInitialStage = -1;

		public static IndoorStageDirector Instance { get; private set; }

		public IndoorStagePhase Phase => replicatedState.Value.Phase;

		public int ActiveStageIndex => replicatedState.Value.ActiveStageIndex;

		public int StageCount
		{
			get
			{
				IndoorStageSection[] array = stages;
				if (array == null)
				{
					return 0;
				}
				return array.Length;
			}
		}

		public int LastCompletedStageIndex => replicatedState.Value.LastCompletedStageIndex;

		public double LastCompletionSeconds => replicatedState.Value.LastCompletionSeconds;

		public bool IsTutorialActive => Phase == IndoorStagePhase.Tutorial;

		public bool IsCampaignComplete => Phase == IndoorStagePhase.CampaignComplete;

		public bool CanHostReset
		{
			get
			{
				if (base.IsSpawned && base.IsServer && serverInitialized)
				{
					return !serverTransitioning;
				}
				return false;
			}
		}

		public IndoorStageSection ActiveSection => ResolveActiveSection(replicatedState.Value);

		public double ElapsedSeconds
		{
			get
			{
				ReplicatedState value = replicatedState.Value;
				if (value.Phase != IndoorStagePhase.Running || base.NetworkManager == null || !base.IsSpawned)
				{
					if (value.Phase != IndoorStagePhase.CampaignComplete)
					{
						return 0.0;
					}
					return Math.Max(0.0, value.LastCompletionSeconds);
				}
				return Math.Max(0.0, base.NetworkManager.ServerTime.Time - value.StartedAt);
			}
		}

		public string CurrentStageDisplayName
		{
			get
			{
				IndoorStageSection activeSection = ActiveSection;
				if (!(activeSection != null))
				{
					return string.Empty;
				}
				return activeSection.DisplayName;
			}
		}

		public string CurrentHudPrompt
		{
			get
			{
				if (Phase == IndoorStagePhase.Tutorial)
				{
					return "Follow the tutorial, then press E at BEGIN RUN";
				}
				if (Phase == IndoorStagePhase.Running)
				{
					return string.Empty;
				}
				if (Phase != IndoorStagePhase.CampaignComplete)
				{
					return "Preparing staircase";
				}
				return "INDOOR STAIRCASE COMPLETE";
			}
		}

		public string LastResultText
		{
			get
			{
				if (LastCompletedStageIndex < 0)
				{
					return string.Empty;
				}
				return $"LEVEL {LastCompletedStageIndex + 1}  {FormatSeconds(LastCompletionSeconds)}";
			}
		}

		public event Action Changed;

		public event Action<int, double> ServerStageCompleted;

		public event Action ServerCampaignCompleted;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStaticSelection()
		{
			queuedInitialStage = int.MinValue;
			Instance = null;
		}

		public static void QueueInitialStageForNextScene(int stageIndex)
		{
			queuedInitialStage = Mathf.Clamp(stageIndex, 0, 7);
		}

		public static void QueueTutorialForNextScene()
		{
			queuedInitialStage = -1;
		}

		private void Awake()
		{
			NormalizeStages();
			if (Instance != null && Instance != this)
			{
				Debug.LogError("Only one IndoorStageDirector may exist in the staircase scene.", this);
			}
			Instance = this;
			resolvedInitialStage = ((queuedInitialStage != int.MinValue) ? queuedInitialStage : ((startWithTutorial && tutorialSection != null) ? (-1) : Mathf.Clamp(defaultStartingStage, 0, Mathf.Max(0, StageCount - 1))));
			ApplyInitialPreNetworkPresentation(resolvedInitialStage);
		}

		private void OnValidate()
		{
			NormalizeStages();
			defaultStartingStage = Mathf.Clamp(defaultStartingStage, 0, 7);
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			if (base.IsServer)
			{
				IndoorRunRecipeCoordinator.Instance?.EnsureGeneratedServer();
			}
			NetworkVariable<ReplicatedState> networkVariable = replicatedState;
			networkVariable.OnValueChanged = (NetworkVariable<ReplicatedState>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<ReplicatedState>.OnValueChangedDelegate(HandleReplicatedStateChanged));
			if (lifecycleLevelManager != null)
			{
				lifecycleLevelManager.LevelReset -= HandleLifecycleLevelReset;
				lifecycleLevelManager.LevelReset += HandleLifecycleLevelReset;
			}
			if (base.IsServer)
			{
				if (base.NetworkManager != null)
				{
					base.NetworkManager.OnClientConnectedCallback -= HandleRosterChanged;
					base.NetworkManager.OnClientConnectedCallback += HandleRosterChanged;
					base.NetworkManager.OnClientDisconnectCallback -= HandleRosterChanged;
					base.NetworkManager.OnClientDisconnectCallback += HandleRosterChanged;
				}
				queuedInitialStage = int.MinValue;
				InitializeServer(resolvedInitialStage);
			}
			else
			{
				ApplyReplicatedPresentation(replicatedState.Value);
			}
			Changed?.Invoke();
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<ReplicatedState> networkVariable = replicatedState;
			networkVariable.OnValueChanged = (NetworkVariable<ReplicatedState>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<ReplicatedState>.OnValueChangedDelegate(HandleReplicatedStateChanged));
			if (lifecycleLevelManager != null)
			{
				lifecycleLevelManager.LevelReset -= HandleLifecycleLevelReset;
			}
			if (base.IsServer && base.NetworkManager != null)
			{
				base.NetworkManager.OnClientConnectedCallback -= HandleRosterChanged;
				base.NetworkManager.OnClientDisconnectCallback -= HandleRosterChanged;
			}
			serverInitialized = false;
			serverTransitioning = false;
			base.OnNetworkDespawn();
		}

		public override void OnDestroy()
		{
			if (Instance == this)
			{
				Instance = null;
			}
			base.OnDestroy();
		}

		public void Configure(GameLevelManager configuredLifecycleManager, IndoorStageSection configuredTutorialSection, IndoorStageSection[] configuredStages, bool beginWithTutorial = true, int configuredDefaultStartingStage = 0, bool teleportPlayersOnStageChange = true)
		{
			lifecycleLevelManager = configuredLifecycleManager;
			tutorialSection = configuredTutorialSection;
			stages = configuredStages ?? Array.Empty<IndoorStageSection>();
			startWithTutorial = beginWithTutorial;
			defaultStartingStage = Mathf.Clamp(configuredDefaultStartingStage, 0, 7);
			resetPlayersOnStageChange = teleportPlayersOnStageChange;
			NormalizeStages();
			resolvedInitialStage = ((startWithTutorial && tutorialSection != null) ? (-1) : Mathf.Clamp(defaultStartingStage, 0, Mathf.Max(0, StageCount - 1)));
			if (Application.isPlaying)
			{
				ApplyInitialPreNetworkPresentation(resolvedInitialStage);
			}
		}

		public bool TryResetActiveStageAsHost()
		{
			if (CanHostReset)
			{
				return ResetActiveStageServer();
			}
			return false;
		}

		public bool ResetActiveStageServer(bool resetPlayers = true)
		{
			if (!base.IsServer || !serverInitialized || serverTransitioning)
			{
				return false;
			}
			IndoorStageSection activeSection = ActiveSection;
			if (activeSection == null)
			{
				return false;
			}
			serverTransitioning = true;
			try
			{
				ReleaseAllPlayersServer();
				if (!activeSection.ResetActiveServer(ResolvePartySize()))
				{
					return false;
				}
				ReplicatedState value = replicatedState.Value;
				value.RunSequence++;
				value.StartedAt = ((value.Phase == IndoorStagePhase.Running) ? GetServerTime() : 0.0);
				SetReplicatedState(value);
				if (resetPlayers)
				{
					ResetAllPlayersToSelectedCheckpointServer();
				}
				return true;
			}
			finally
			{
				serverTransitioning = false;
			}
		}

		public bool CompleteTutorialServer()
		{
			if (!base.IsServer || !serverInitialized || serverTransitioning || Phase != IndoorStagePhase.Tutorial || StageCount == 0)
			{
				return false;
			}
			return BeginStageFromCurrentServer(0, -1, 0.0);
		}

		public bool StartAtStageServer(int stageIndex, bool resetPlayers = true)
		{
			if (!base.IsServer || !base.IsSpawned || !HasValidStageConfiguration() || stageIndex < 0 || stageIndex >= StageCount || serverTransitioning)
			{
				return false;
			}
			serverTransitioning = true;
			try
			{
				if (serverInitialized && Phase == IndoorStagePhase.CampaignComplete && stageIndex == 0)
				{
					IndoorRunRecipeCoordinator instance = IndoorRunRecipeCoordinator.Instance;
					if (instance != null && !instance.RegenerateForNewRunServer())
					{
						Debug.LogError("Could not generate a certified recipe for the new indoor run.", this);
						return false;
					}
				}
				ReleaseAllPlayersServer();
				int partySize = ResolvePartySize();
				tutorialSection?.MarkCompletedServer();
				for (int i = 0; i < StageCount; i++)
				{
					IndoorStageSection indoorStageSection = stages[i];
					if (i < stageIndex)
					{
						indoorStageSection.MarkCompletedServer();
					}
					else if (i == stageIndex)
					{
						indoorStageSection.ActivateAndResetServer(partySize, selectCheckpoint: true);
					}
					else
					{
						indoorStageSection.PrepareFutureServer(partySize);
					}
				}
				ReplicatedState value = replicatedState.Value;
				value.Phase = IndoorStagePhase.Running;
				value.ActiveStageIndex = stageIndex;
				value.RunSequence++;
				value.StartedAt = GetServerTime();
				value.LastCompletedStageIndex = -2;
				value.LastCompletionSeconds = 0.0;
				SetReplicatedState(value);
				serverInitialized = true;
				if (resetPlayers)
				{
					ResetAllPlayersToSelectedCheckpointServer();
				}
				return true;
			}
			finally
			{
				serverTransitioning = false;
			}
		}

		public bool TryAdvanceStageServer(int expectedStageIndex, bool requireObjectives = false)
		{
			if (!base.IsServer || !serverInitialized || serverTransitioning)
			{
				return false;
			}
			if (expectedStageIndex == -1)
			{
				return CompleteTutorialServer();
			}
			if (Phase != IndoorStagePhase.Running || expectedStageIndex != ActiveStageIndex || expectedStageIndex < 0 || expectedStageIndex >= StageCount)
			{
				return false;
			}
			IndoorStageSection indoorStageSection = stages[expectedStageIndex];
			if (requireObjectives && (indoorStageSection == null || !indoorStageSection.AreObjectivesSatisfied))
			{
				return false;
			}
			double num = Math.Max(0.0, GetServerTime() - replicatedState.Value.StartedAt);
			if (expectedStageIndex == StageCount - 1)
			{
				serverTransitioning = true;
				try
				{
					ReleaseAllPlayersServer();
					indoorStageSection.MarkCompletedServer(selectCheckpoint: true);
					ReplicatedState value = replicatedState.Value;
					value.Phase = IndoorStagePhase.CampaignComplete;
					value.ActiveStageIndex = expectedStageIndex;
					value.LastCompletedStageIndex = expectedStageIndex;
					value.LastCompletionSeconds = num;
					value.RunSequence++;
					SetReplicatedState(value);
					ServerStageCompleted?.Invoke(expectedStageIndex, num);
					ServerCampaignCompleted?.Invoke();
					return true;
				}
				finally
				{
					serverTransitioning = false;
				}
			}
			return BeginStageFromCurrentServer(expectedStageIndex + 1, expectedStageIndex, num);
		}

		public bool IsStageCurrent(int stageIndex)
		{
			if (stageIndex != -1)
			{
				if (Phase == IndoorStagePhase.Running)
				{
					return ActiveStageIndex == stageIndex;
				}
				return false;
			}
			return Phase == IndoorStagePhase.Tutorial;
		}

		public bool CanCompleteStage(int stageIndex, bool requireObjectives)
		{
			if (!IsStageCurrent(stageIndex))
			{
				return false;
			}
			if (!requireObjectives || stageIndex == -1)
			{
				return true;
			}
			if (stageIndex >= 0 && stageIndex < StageCount && stages[stageIndex] != null)
			{
				return stages[stageIndex].AreObjectivesSatisfied;
			}
			return false;
		}

		private void InitializeServer(int initialStage)
		{
			if (serverInitialized || !HasValidStageConfiguration())
			{
				return;
			}
			if (initialStage >= 0)
			{
				StartAtStageServer(Mathf.Clamp(initialStage, 0, StageCount - 1));
				return;
			}
			serverTransitioning = true;
			try
			{
				ReleaseAllPlayersServer();
				int partySize = ResolvePartySize();
				tutorialSection.ActivateAndResetServer(partySize, selectCheckpoint: true);
				for (int i = 0; i < StageCount; i++)
				{
					stages[i].PrepareFutureServer(partySize);
				}
				ReplicatedState replicatedState = CreateInitialState();
				replicatedState.Phase = IndoorStagePhase.Tutorial;
				replicatedState.ActiveStageIndex = -1;
				replicatedState.RunSequence = 1u;
				SetReplicatedState(replicatedState);
				serverInitialized = true;
				ResetAllPlayersToSelectedCheckpointServer();
			}
			finally
			{
				serverTransitioning = false;
			}
		}

		private bool BeginStageFromCurrentServer(int nextStageIndex, int completedStageIndex, double completionSeconds)
		{
			if (nextStageIndex < 0 || nextStageIndex >= StageCount)
			{
				return false;
			}
			serverTransitioning = true;
			try
			{
				ReleaseAllPlayersServer();
				if (completedStageIndex == -1)
				{
					tutorialSection?.MarkCompletedServer();
				}
				else if (completedStageIndex >= 0 && completedStageIndex < StageCount)
				{
					stages[completedStageIndex]?.MarkCompletedServer();
				}
				stages[nextStageIndex].ActivateAndResetServer(ResolvePartySize(), selectCheckpoint: true);
				ReplicatedState value = replicatedState.Value;
				value.Phase = IndoorStagePhase.Running;
				value.ActiveStageIndex = nextStageIndex;
				value.RunSequence++;
				value.StartedAt = GetServerTime();
				value.LastCompletedStageIndex = completedStageIndex;
				value.LastCompletionSeconds = completionSeconds;
				SetReplicatedState(value);
				if (completedStageIndex >= 0)
				{
					ServerStageCompleted?.Invoke(completedStageIndex, completionSeconds);
				}
				if (resetPlayersOnStageChange)
				{
					ResetAllPlayersToSelectedCheckpointServer();
				}
				return true;
			}
			finally
			{
				serverTransitioning = false;
			}
		}

		private void HandleLifecycleLevelReset()
		{
			if (!base.IsServer || !serverInitialized || serverTransitioning || handlingLifecycleReset)
			{
				return;
			}
			handlingLifecycleReset = true;
			try
			{
				ResetActiveStageServer(resetPlayers: false);
			}
			finally
			{
				handlingLifecycleReset = false;
			}
		}

		private void HandleRosterChanged(ulong _)
		{
			if (base.IsServer && serverInitialized && !serverTransitioning)
			{
				ResetActiveStageServer();
			}
		}

		private void HandleReplicatedStateChanged(ReplicatedState _, ReplicatedState current)
		{
			ApplyReplicatedPresentation(current);
			Changed?.Invoke();
		}

		private void SetReplicatedState(ReplicatedState state)
		{
			if (base.IsServer)
			{
				replicatedState.Value = state;
				ApplyReplicatedPresentation(state);
				Changed?.Invoke();
			}
		}

		private void ApplyInitialPreNetworkPresentation(int initialStage)
		{
			bool flag = initialStage == -1 && tutorialSection != null;
			tutorialSection?.ApplyPreNetworkState(flag ? IndoorStageSectionState.Active : IndoorStageSectionState.Completed, flag);
			for (int i = 0; i < StageCount; i++)
			{
				IndoorStageSection indoorStageSection = stages[i];
				if (!(indoorStageSection == null))
				{
					IndoorStageSectionState state = ((i < initialStage) ? IndoorStageSectionState.Completed : ((i == initialStage) ? IndoorStageSectionState.Active : IndoorStageSectionState.Future));
					indoorStageSection.ApplyPreNetworkState(state, i == initialStage);
				}
			}
		}

		private void ApplyReplicatedPresentation(ReplicatedState state)
		{
			bool flag = state.Phase == IndoorStagePhase.Tutorial;
			tutorialSection?.ApplyReplicatedPresentation(flag ? IndoorStageSectionState.Active : IndoorStageSectionState.Completed, flag);
			for (int i = 0; i < StageCount; i++)
			{
				IndoorStageSection indoorStageSection = stages[i];
				if (!(indoorStageSection == null))
				{
					bool selectCheckpoint = false;
					IndoorStageSectionState state2;
					if (state.Phase == IndoorStagePhase.CampaignComplete)
					{
						state2 = IndoorStageSectionState.Completed;
						selectCheckpoint = i == StageCount - 1;
					}
					else if (state.Phase == IndoorStagePhase.Running)
					{
						state2 = ((i < state.ActiveStageIndex) ? IndoorStageSectionState.Completed : ((i == state.ActiveStageIndex) ? IndoorStageSectionState.Active : IndoorStageSectionState.Future));
						selectCheckpoint = i == state.ActiveStageIndex;
					}
					else
					{
						state2 = IndoorStageSectionState.Future;
					}
					indoorStageSection.ApplyReplicatedPresentation(state2, selectCheckpoint);
				}
			}
		}

		private IndoorStageSection ResolveActiveSection(ReplicatedState state)
		{
			if (state.Phase == IndoorStagePhase.Tutorial)
			{
				return tutorialSection;
			}
			if (state.ActiveStageIndex < 0 || state.ActiveStageIndex >= StageCount)
			{
				return null;
			}
			return stages[state.ActiveStageIndex];
		}

		private bool HasValidStageConfiguration()
		{
			if (tutorialSection == null || StageCount != 8)
			{
				Debug.LogError($"Indoor staircase requires one tutorial and exactly {8} stages.", this);
				return false;
			}
			if (tutorialSection.StageIndex != -1)
			{
				Debug.LogError("Tutorial IndoorStageSection must use stage index -1.", tutorialSection);
				return false;
			}
			for (int i = 0; i < StageCount; i++)
			{
				if (stages[i] == null || stages[i].StageIndex != i)
				{
					Debug.LogError($"Indoor stage array slot {i} must reference a section configured with the same index.", this);
					return false;
				}
			}
			return true;
		}

		private void ReleaseAllPlayersServer()
		{
			TwoHandGrabController[] array = UnityEngine.Object.FindObjectsByType<TwoHandGrabController>(FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i] != null && array[i].IsServer)
				{
					array[i].ForceReleaseAllServer();
				}
			}
		}

		private void ResetAllPlayersToSelectedCheckpointServer()
		{
			if (!base.IsServer)
			{
				return;
			}
			PhysicsPlayerController[] array = UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None);
			foreach (PhysicsPlayerController physicsPlayerController in array)
			{
				if (physicsPlayerController != null && physicsPlayerController.IsServer && physicsPlayerController.IsSpawned)
				{
					physicsPlayerController.ResetToSpawnServer();
				}
			}
		}

		private int ResolvePartySize()
		{
			if (base.NetworkManager != null && base.NetworkManager.IsListening)
			{
				return Mathf.Clamp(GameNetworkSession.CountPlayableClients(base.NetworkManager), 1, 4);
			}
			if (!(lifecycleLevelManager != null))
			{
				return 1;
			}
			return Mathf.Clamp(lifecycleLevelManager.PartySize, 1, 4);
		}

		private double GetServerTime()
		{
			if (!(base.NetworkManager != null))
			{
				return Time.unscaledTimeAsDouble;
			}
			return base.NetworkManager.ServerTime.Time;
		}

		private void NormalizeStages()
		{
			if (stages == null)
			{
				stages = Array.Empty<IndoorStageSection>();
			}
		}

		private static ReplicatedState CreateInitialState()
		{
			return new ReplicatedState
			{
				Phase = IndoorStagePhase.Uninitialized,
				ActiveStageIndex = -1,
				RunSequence = 0u,
				StartedAt = 0.0,
				LastCompletedStageIndex = -2,
				LastCompletionSeconds = 0.0
			};
		}

		private static string FormatSeconds(double seconds)
		{
			TimeSpan timeSpan = TimeSpan.FromSeconds(Math.Max(0.0, seconds));
			return $"{(int)timeSpan.TotalMinutes:00}:{timeSpan.Seconds:00}.{timeSpan.Milliseconds / 10:00}";
		}

		protected override void __initializeVariables()
		{
			if (replicatedState == null)
			{
				throw new Exception("IndoorStageDirector.replicatedState cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			replicatedState.Initialize(this);
			__nameNetworkVariable(replicatedState, "replicatedState");
			NetworkVariableFields.Add(replicatedState);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "IndoorStageDirector";
		}
	}
}
