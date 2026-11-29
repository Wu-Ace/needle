using System;
using System.Collections;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-1000)]
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject))]
	public sealed class OutdoorWorldDirector : NetworkBehaviour
	{
		internal struct WorldState : INetworkSerializable, IEquatable<WorldState>
		{
			public int ActiveZoneIndex;

			public bool CampaignComplete;

			public double CampaignStartedAt;

			public double RunStartedAt;

			public double CompletionSeconds;

			public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
			{
				serializer.SerializeValue(ref ActiveZoneIndex, default(FastBufferWriter.ForPrimitives));
				serializer.SerializeValue(ref CampaignComplete, default(FastBufferWriter.ForPrimitives));
				serializer.SerializeValue(ref CampaignStartedAt, default(FastBufferWriter.ForPrimitives));
				serializer.SerializeValue(ref RunStartedAt, default(FastBufferWriter.ForPrimitives));
				serializer.SerializeValue(ref CompletionSeconds, default(FastBufferWriter.ForPrimitives));
			}

			public bool Equals(WorldState other)
			{
				if (ActiveZoneIndex == other.ActiveZoneIndex && CampaignComplete == other.CampaignComplete && CampaignStartedAt.Equals(other.CampaignStartedAt) && RunStartedAt.Equals(other.RunStartedAt))
				{
					return CompletionSeconds.Equals(other.CompletionSeconds);
				}
				return false;
			}
		}

		[SerializeField]
		private OutdoorTowerZone[] zones = Array.Empty<OutdoorTowerZone>();

		[SerializeField]
		private NavigationMapItem navigationMap;

		[SerializeField]
		private CampaignDefinition campaign;

		private readonly NetworkVariable<WorldState> replicatedState = new NetworkVariable<WorldState>(new WorldState
		{
			ActiveZoneIndex = 0
		});

		private uint completionSequence;

		private uint lastProcessedCompletionSequence;

		private bool rosterResetQueued;

		public static OutdoorWorldDirector Instance { get; private set; }

		public int ActiveZoneIndex => Mathf.Clamp(replicatedState.Value.ActiveZoneIndex, 0, Math.Max(0, zones.Length - 1));

		public int ZoneCount
		{
			get
			{
				OutdoorTowerZone[] array = zones;
				if (array == null)
				{
					return 0;
				}
				return array.Length;
			}
		}

		public bool IsCampaignComplete => replicatedState.Value.CampaignComplete;

		public bool IsCampaignInitialized => replicatedState.Value.CampaignStartedAt > 0.0;

		public double LastCompletionSeconds => replicatedState.Value.CompletionSeconds;

		public bool CanHostReset
		{
			get
			{
				if (base.IsSpawned && base.IsHost)
				{
					return !IsCampaignComplete;
				}
				return false;
			}
		}

		public string CurrentTowerName
		{
			get
			{
				if (zones == null || ActiveZoneIndex >= zones.Length || !(zones[ActiveZoneIndex] != null))
				{
					return "Tower Site";
				}
				return zones[ActiveZoneIndex].DisplayName;
			}
		}

		public double ElapsedSeconds
		{
			get
			{
				WorldState value = replicatedState.Value;
				if (value.CampaignComplete)
				{
					return Math.Max(0.0, value.CompletionSeconds);
				}
				if (!base.IsSpawned || base.NetworkManager == null || value.CampaignStartedAt <= 0.0)
				{
					return 0.0;
				}
				return Math.Max(0.0, base.NetworkManager.ServerTime.Time - value.CampaignStartedAt);
			}
		}

		public event Action Changed;

		private void Awake()
		{
			if (Instance != null && Instance != this)
			{
				UnityEngine.Object.Destroy(base.gameObject);
				return;
			}
			Instance = this;
			NormalizeZones();
			ApplyWorldPresentation(replicatedState.Value);
		}

		public override void OnDestroy()
		{
			if (Instance == this)
			{
				Instance = null;
			}
			base.OnDestroy();
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			NetworkVariable<WorldState> networkVariable = replicatedState;
			networkVariable.OnValueChanged = (NetworkVariable<WorldState>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<WorldState>.OnValueChangedDelegate(HandleStateChanged));
			ApplyWorldPresentation(replicatedState.Value);
			if (base.IsServer)
			{
				SubscribeServerEvents();
				base.NetworkManager.OnClientConnectedCallback += HandleRosterChanged;
				base.NetworkManager.OnClientDisconnectCallback += HandleRosterChanged;
				StartCoroutine(InitializeServerNextFrame());
			}
			Changed?.Invoke();
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<WorldState> networkVariable = replicatedState;
			networkVariable.OnValueChanged = (NetworkVariable<WorldState>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<WorldState>.OnValueChangedDelegate(HandleStateChanged));
			if (base.IsServer)
			{
				UnsubscribeServerEvents();
				if (base.NetworkManager != null)
				{
					base.NetworkManager.OnClientConnectedCallback -= HandleRosterChanged;
					base.NetworkManager.OnClientDisconnectCallback -= HandleRosterChanged;
				}
			}
			base.OnNetworkDespawn();
		}

		public void Configure(OutdoorTowerZone[] orderedZones, NavigationMapItem map, CampaignDefinition definition)
		{
			zones = orderedZones ?? Array.Empty<OutdoorTowerZone>();
			navigationMap = map;
			campaign = definition;
			NormalizeZones();
		}

		public bool TryGetNavigationTarget(out Vector3 target)
		{
			if (!IsCampaignComplete && zones != null && ActiveZoneIndex >= 0 && ActiveZoneIndex < zones.Length && zones[ActiveZoneIndex] != null)
			{
				target = zones[ActiveZoneIndex].NavigationPosition;
				return true;
			}
			target = default;
			return false;
		}

		public bool TryResetActiveTowerAsHost()
		{
			if (!CanHostReset)
			{
				return false;
			}
			ResetActiveTowerServer(resetPlayers: true);
			return true;
		}

		public bool TryRestartCampaignAsHost()
		{
			if (!base.IsSpawned || !base.IsHost)
			{
				return false;
			}
			StartCoroutine(RestartCampaignServerNextFrame());
			return true;
		}

		private IEnumerator InitializeServerNextFrame()
		{
			yield return null;
			RestartCampaignServer();
		}

		private IEnumerator RestartCampaignServerNextFrame()
		{
			yield return null;
			RestartCampaignServer();
		}

		private void RestartCampaignServer()
		{
			if (!base.IsServer || base.NetworkManager == null || zones.Length == 0)
			{
				return;
			}
			int partySize = ConnectedPartySize();
			ReleaseAllPlayersServer(restoreHandhelds: true);
			if (navigationMap != null)
			{
				navigationMap.LockAndResetServer();
			}
			for (int i = 0; i < zones.Length; i++)
			{
				if (zones[i] != null)
				{
					zones[i].PrepareFutureServer(partySize, resetContent: true);
				}
			}
			zones[0].PrepareActiveServer(partySize);
			replicatedState.Value = new WorldState
			{
				ActiveZoneIndex = 0,
				CampaignComplete = false,
				CampaignStartedAt = base.NetworkManager.ServerTime.Time,
				RunStartedAt = base.NetworkManager.ServerTime.Time,
				CompletionSeconds = 0.0
			};
			ResetPlayersToCurrentSpawnsServer();
			ApplyWorldPresentation(replicatedState.Value);
			Changed?.Invoke();
		}

		private void HandleTowerCompleted(OutdoorTowerZone completedZone)
		{
			if (!base.IsServer || replicatedState.Value.CampaignComplete || completedZone == null)
			{
				return;
			}
			int activeZoneIndex = ActiveZoneIndex;
			if (activeZoneIndex < 0 || activeZoneIndex >= zones.Length || zones[activeZoneIndex] != completedZone)
			{
				return;
			}
			double time = base.NetworkManager.ServerTime.Time;
			double seconds = Math.Max(0.0, time - replicatedState.Value.RunStartedAt);
			completionSequence++;
			PublishTowerCompletionRpc(activeZoneIndex, seconds, completionSequence);
			zones[activeZoneIndex].CompleteServer();
			if (activeZoneIndex + 1 >= zones.Length)
			{
				WorldState value = replicatedState.Value;
				value.CampaignComplete = true;
				value.CompletionSeconds = Math.Max(0.0, time - value.CampaignStartedAt);
				replicatedState.Value = value;
			}
			else
			{
				int num = activeZoneIndex + 1;
				if (navigationMap != null && !navigationMap.IsUnlocked)
				{
					navigationMap.UnlockAtServer(zones[activeZoneIndex].MapRewardPose);
				}
				zones[num].PrepareActiveServer(ConnectedPartySize());
				WorldState value2 = replicatedState.Value;
				value2.ActiveZoneIndex = num;
				value2.RunStartedAt = time;
				value2.CompletionSeconds = 0.0;
				replicatedState.Value = value2;
			}
			ApplyWorldPresentation(replicatedState.Value);
			Changed?.Invoke();
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
		private void PublishTowerCompletionRpc(int levelIndex, double seconds, uint sequence)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Server
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(617083494u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				BytePacker.WriteValueBitPacked(bufferWriter, levelIndex);
				bufferWriter.WriteValueSafe(in seconds, default(FastBufferWriter.ForPrimitives));
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				__endSendRpc(ref bufferWriter, 617083494u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (sequence != 0 && (int)(sequence - lastProcessedCompletionSequence) > 0 && levelIndex >= 0 && double.IsFinite(seconds) && !(seconds < 0.0))
				{
					lastProcessedCompletionSequence = sequence;
					CampaignProgressService.Instance?.TryRecordCompletion(levelIndex, seconds, out var _);
				}
			}
		}

		private void HandleRosterChanged(ulong _)
		{
			if (base.IsServer && !rosterResetQueued && !IsCampaignComplete)
			{
				rosterResetQueued = true;
				StartCoroutine(ResetAfterRosterChange());
			}
		}

		private IEnumerator ResetAfterRosterChange()
		{
			yield return null;
			rosterResetQueued = false;
			if (base.IsServer && !IsCampaignComplete)
			{
				ResetActiveTowerServer(resetPlayers: true);
			}
		}

		private void ResetActiveTowerServer(bool resetPlayers)
		{
			if (base.IsServer && zones.Length != 0)
			{
				ReleaseAllPlayersServer(restoreHandhelds: false);
				zones[ActiveZoneIndex]?.PrepareActiveServer(ConnectedPartySize());
				WorldState value = replicatedState.Value;
				value.RunStartedAt = base.NetworkManager.ServerTime.Time;
				value.CompletionSeconds = 0.0;
				replicatedState.Value = value;
				if (resetPlayers)
				{
					ResetPlayersToCurrentSpawnsServer();
				}
				Changed?.Invoke();
			}
		}

		private void SubscribeServerEvents()
		{
			for (int i = 0; i < zones.Length; i++)
			{
				if (!(zones[i] == null))
				{
					zones[i].Completed -= HandleTowerCompleted;
					zones[i].Completed += HandleTowerCompleted;
				}
			}
		}

		private void UnsubscribeServerEvents()
		{
			for (int i = 0; i < zones.Length; i++)
			{
				if (zones[i] != null)
				{
					zones[i].Completed -= HandleTowerCompleted;
				}
			}
		}

		private void HandleStateChanged(WorldState _, WorldState current)
		{
			ApplyWorldPresentation(current);
			Changed?.Invoke();
		}

		private void ApplyWorldPresentation(WorldState state)
		{
			for (int i = 0; i < zones.Length; i++)
			{
				if (!(zones[i] == null))
				{
					OutdoorTowerZoneState state2 = ((i < state.ActiveZoneIndex || (state.CampaignComplete && i == state.ActiveZoneIndex)) ? OutdoorTowerZoneState.Completed : ((i == state.ActiveZoneIndex) ? OutdoorTowerZoneState.Active : OutdoorTowerZoneState.Future));
					zones[i].ApplyReplicatedState(state2);
				}
			}
		}

		private void NormalizeZones()
		{
			if (zones == null)
			{
				zones = Array.Empty<OutdoorTowerZone>();
			}
			Array.Sort(zones, (OutdoorTowerZone left, OutdoorTowerZone right) => (left?.ZoneIndex ?? int.MaxValue).CompareTo(right?.ZoneIndex ?? int.MaxValue));
		}

		private int ConnectedPartySize()
		{
			if (!(base.NetworkManager != null))
			{
				return 1;
			}
			return Mathf.Clamp(GameNetworkSession.CountPlayableClients(base.NetworkManager), 1, 6);
		}

		private static void ReleaseAllPlayersServer(bool restoreHandhelds)
		{
			TwoHandGrabController[] array = UnityEngine.Object.FindObjectsByType<TwoHandGrabController>(FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				array[i].ForceReleaseAllServer(emitSfx: false, restoreHandhelds);
			}
		}

		private static void ResetPlayersToCurrentSpawnsServer()
		{
			PhysicsPlayerController[] array = UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				array[i].ResetToSpawnServer();
			}
		}

		protected override void __initializeVariables()
		{
			if (replicatedState == null)
			{
				throw new Exception("OutdoorWorldDirector.replicatedState cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			replicatedState.Initialize(this);
			__nameNetworkVariable(replicatedState, "replicatedState");
			NetworkVariableFields.Add(replicatedState);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(617083494u, __rpc_handler_617083494, "PublishTowerCompletionRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_617083494(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ByteUnpacker.ReadValueBitPacked(reader, out int value);
				reader.ReadValueSafe(out double value2, default(FastBufferWriter.ForPrimitives));
				ByteUnpacker.ReadValueBitPacked(reader, out uint value3);
				((OutdoorWorldDirector)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((OutdoorWorldDirector)target).PublishTowerCompletionRpc(value, value2, value3);
				((OutdoorWorldDirector)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "OutdoorWorldDirector";
		}
	}
}

