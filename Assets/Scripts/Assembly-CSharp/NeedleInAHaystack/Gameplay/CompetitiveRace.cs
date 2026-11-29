using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject))]
	public sealed class CompetitiveRace : NetworkBehaviour
	{
		[SerializeField]
		private HaystackDirector[] piles = Array.Empty<HaystackDirector>();

		private readonly NetworkVariable<bool> started = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<int> winner = new NetworkVariable<int>(-1);

		private readonly NetworkVariable<double> startedAt = new NetworkVariable<double>(0.0);

		private readonly NetworkVariable<double> finishedElapsed = new NetworkVariable<double>(0.0);

		private readonly NetworkVariable<int> participantMask = new NetworkVariable<int>(0);

		private readonly NetworkVariable<int> readyMask = new NetworkVariable<int>(0);

		private CompetitiveRunSaveData state;

		private bool collectingCheckpoint;

		private bool checkpointQueued;

		private float nextRosterRefresh;

		private bool reportedLocalRaceResult;

		public static CompetitiveRace Active { get; private set; }

		public int ParticipantCount => CountBits(participantMask.Value);

		public int ReadyCount => CountBits(readyMask.Value & participantMask.Value);

		public bool LocalReady
		{
			get
			{
				HaystackDirector haystackDirector = ForClient(base.NetworkManager.LocalClientId);
				if ((object)haystackDirector != null)
				{
					return (readyMask.Value & (1 << haystackDirector.CompetitiveSlot)) != 0;
				}
				return false;
			}
		}

		public IReadOnlyList<HaystackDirector> Piles => piles;

		public bool Started => started.Value;

		public int WinnerSlot => winner.Value;

		public double Elapsed
		{
			get
			{
				if (winner.Value < 0)
				{
					if (!started.Value)
					{
						return 0.0;
					}
					return Math.Max(0.0, base.NetworkManager.ServerTime.Time - startedAt.Value);
				}
				return finishedElapsed.Value;
			}
		}

		internal CompetitiveRunSaveData State => state;

		private static int CountBits(int mask)
		{
			int num = 0;
			for (int i = 0; i < 6; i++)
			{
				if ((mask & (1 << i)) != 0)
				{
					num++;
				}
			}
			return num;
		}

		internal void ToggleReadyServer(ulong client)
		{
			if (base.IsServer && !Started && WinnerSlot < 0)
			{
				RefreshRadialLayout();
				HaystackDirector haystackDirector = ForClient(client);
				if (!(haystackDirector == null) && (participantMask.Value & (1 << haystackDirector.CompetitiveSlot)) != 0)
				{
					readyMask.Value ^= 1 << haystackDirector.CompetitiveSlot;
					TryStartReadyRace();
				}
			}
		}

		private void TryStartReadyRace()
		{
			if (base.IsServer && !Started && WinnerSlot < 0 && CompetitiveRules.EveryoneReady(participantMask.Value, readyMask.Value))
			{
				CampaignVanHub.Active?.TryOpenCompetitiveReadyServer();
			}
		}

		private void Awake()
		{
			Active = this;
		}

		public override void OnNetworkSpawn()
		{
			Active = this;
			if (base.IsClient)
			{
				StartCoroutine(RequestSavedEnding());
			}
			if (!base.IsServer)
			{
				return;
			}
			EnsureState();
			winner.Value = state.winnerSlot;
			startedAt.Value = base.NetworkManager.ServerTime.Time - state.elapsedSeconds;
			finishedElapsed.Value = state.elapsedSeconds;
			base.NetworkManager.OnClientConnectedCallback += BindClient;
			base.NetworkManager.OnClientDisconnectCallback += UnbindClient;
			foreach (ulong connectedClientsId in base.NetworkManager.ConnectedClientsIds)
			{
				BindClient(connectedClientsId);
			}
			RefreshRadialLayout();
		}

		public override void OnNetworkDespawn()
		{
			if (base.NetworkManager != null)
			{
				base.NetworkManager.OnClientConnectedCallback -= BindClient;
				base.NetworkManager.OnClientDisconnectCallback -= UnbindClient;
			}
			if (Active == this)
			{
				Active = null;
			}
			base.OnNetworkDespawn();
		}

		public override void OnDestroy()
		{
			if (Active == this)
			{
				Active = null;
			}
			base.OnDestroy();
		}

		private IEnumerator RequestSavedEnding()
		{
			yield return null;
			if (base.IsSpawned && WinnerSlot >= 0)
			{
				RequestSavedEndingServerRpc();
			}
		}

		[ServerRpc(RequireOwnership = false)]
		private void RequestSavedEndingServerRpc(ServerRpcParams request = default(ServerRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendServerRpc(3256727331u, request, RpcDelivery.Reliable);
				__endSendServerRpc(ref bufferWriter, 3256727331u, request, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsServer && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			EnsureState();
			if (state.winnerSlot >= 0)
			{
				CompetitiveRacerSaveData competitiveRacerSaveData = Racer(state.winnerSlot);
				if (competitiveRacerSaveData != null)
				{
					string payload = (string.IsNullOrEmpty(state.recapPayload) ? SessionRecapPayload.Encode(new SessionRecapCard[1]
					{
						new SessionRecapCard(SessionRecapMomentKind.NeedleFound, competitiveRacerSaveData.displayName + " won the needle race!")
					}) : state.recapPayload);
					SavedEndingClientRpc(competitiveRacerSaveData.displayName, payload, new ClientRpcParams
					{
						Send = new ClientRpcSendParams
						{
							TargetClientIds = new ulong[1] { request.Receive.SenderClientId }
						}
					});
				}
			}
		}

		[ClientRpc]
		private void SavedEndingClientRpc(string displayName, string payload, ClientRpcParams target = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(2150714571u, target, RpcDelivery.Reliable);
				bool value = displayName != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(displayName);
				}
				bool value2 = payload != null;
				bufferWriter.WriteValueSafe(in value2, default(FastBufferWriter.ForPrimitives));
				if (value2)
				{
					bufferWriter.WriteValueSafe(payload);
				}
				__endSendClientRpc(ref bufferWriter, 2150714571u, target, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				NeedleVictoryCinematic.Show(displayName, payload);
			}
		}

		private void Update()
		{
			if (!base.IsServer || Time.unscaledTime < nextRosterRefresh)
			{
				return;
			}
			nextRosterRefresh = Time.unscaledTime + 1f;
			foreach (ulong connectedClientsId in base.NetworkManager.ConnectedClientsIds)
			{
				BindClient(connectedClientsId);
			}
			RefreshRadialLayout();
		}

		internal void EnsureState()
		{
			if (state == null)
			{
				state = CampaignProgressService.Instance?.GetCompetitiveSnapshot() ?? new CompetitiveRunSaveData
				{
					playerSlots = (CampaignProgressService.Instance?.ActiveNeedleTargetPlayerCount ?? 2),
					radialLayout = true
				};
			}
		}

		private void RefreshRadialLayout()
		{
			if (!base.IsServer)
			{
				return;
			}
			EnsureState();
			int num = 0;
			foreach (ulong client in base.NetworkManager.ConnectedClientsIds)
			{
				if (GameNetworkSession.IsPlayableClient(base.NetworkManager, client))
				{
					CompetitiveRacerSaveData competitiveRacerSaveData = state.racers.Find((CompetitiveRacerSaveData r) => r.playerId == NeedlePlayerIdentity.Resolve(base.NetworkManager, client));
					if (competitiveRacerSaveData != null)
					{
						num |= 1 << competitiveRacerSaveData.slot;
					}
				}
			}
			if (!Started && participantMask.Value != num)
			{
				participantMask.Value = num;
				readyMask.Value = 0;
			}
			if (!state.radialLayout)
			{
				return;
			}
			if (state.radialRadius <= 0f)
			{
				HaystackDirector[] array = piles.Where((HaystackDirector p) => p != null).ToArray();
				if (array.Length == 0)
				{
					return;
				}
				state.radialCenter = array.Aggregate(Vector3.zero, (Vector3 sum, HaystackDirector p) => sum + p.transform.position) / array.Length;
				Vector3 vector = array[0].transform.position - state.radialCenter;
				state.radialRadius = Vector3.ProjectOnPlane(vector, Vector3.up).magnitude;
				state.radialStartAngle = Mathf.Atan2(vector.z, vector.x) * 57.29578f;
			}
			if (!state.started)
			{
				int num2 = 0;
				foreach (ulong connectedClientsId in base.NetworkManager.ConnectedClientsIds)
				{
					if (GameNetworkSession.IsPlayableClient(base.NetworkManager, connectedClientsId))
					{
						string identity = NeedlePlayerIdentity.Resolve(base.NetworkManager, connectedClientsId);
						CompetitiveRacerSaveData competitiveRacerSaveData2 = state.racers.Find((CompetitiveRacerSaveData r) => r.playerId == identity);
						if (competitiveRacerSaveData2 != null)
						{
							num2 |= 1 << competitiveRacerSaveData2.slot;
						}
					}
				}
				state.radialMask = num2;
			}
			HaystackDirector[] array2 = piles;
			foreach (HaystackDirector haystackDirector in array2)
			{
				if (!(haystackDirector == null) && haystackDirector.IsSpawned)
				{
					bool included = (state.radialMask & (1 << haystackDirector.CompetitiveSlot)) != 0;
					haystackDirector.SetCompetitivePlacement(CompetitiveRules.RadialPosition(state.radialCenter, state.radialRadius, state.radialStartAngle, state.radialMask, haystackDirector.CompetitiveSlot), included);
				}
			}
		}

		internal CompetitiveRacerSaveData Racer(int slot)
		{
			EnsureState();
			return state.racers.Find((CompetitiveRacerSaveData r) => r.slot == slot);
		}

		internal bool Includes(int slot)
		{
			EnsureState();
			if (slot >= 0)
			{
				return slot < state.playerSlots;
			}
			return false;
		}

		internal void RecordItemTaken(int slot)
		{
			CompetitiveRacerSaveData competitiveRacerSaveData = Racer(slot);
			if (competitiveRacerSaveData != null && competitiveRacerSaveData.itemsTaken < int.MaxValue)
			{
				competitiveRacerSaveData.itemsTaken++;
			}
		}

		internal void RecordEarnings(int slot, int amount)
		{
			CompetitiveRacerSaveData competitiveRacerSaveData = Racer(slot);
			if (competitiveRacerSaveData != null)
			{
				competitiveRacerSaveData.earnedMoney = Math.Min(long.MaxValue - amount, competitiveRacerSaveData.earnedMoney) + amount;
			}
		}

		internal void RecordKnockdown(ulong client)
		{
			HaystackDirector haystackDirector = ForClient(client);
			CompetitiveRacerSaveData competitiveRacerSaveData = ((haystackDirector != null) ? Racer(haystackDirector.CompetitiveSlot) : null);
			if (competitiveRacerSaveData != null && competitiveRacerSaveData.knockdowns < int.MaxValue)
			{
				competitiveRacerSaveData.knockdowns++;
			}
		}

		internal bool CanAdmit(ulong client)
		{
			EnsureState();
			if (state.radialLayout && state.started)
			{
				CompetitiveRacerSaveData competitiveRacerSaveData = state.racers.Find((CompetitiveRacerSaveData r) => r.playerId == NeedlePlayerIdentity.Resolve(base.NetworkManager, client));
				if (competitiveRacerSaveData == null || (state.radialMask & (1 << competitiveRacerSaveData.slot)) == 0)
				{
					return false;
				}
			}
			return CompetitiveRules.CanJoin(state.started, state.winnerSlot >= 0, NeedlePlayerIdentity.Resolve(base.NetworkManager, client), state.racers, state.playerSlots);
		}

		internal void BindClient(ulong client)
		{
			if (base.NetworkManager == null || !base.NetworkManager.IsServer || !GameNetworkSession.IsPlayableClient(base.NetworkManager, client))
			{
				return;
			}
			EnsureState();
			string identity = NeedlePlayerIdentity.Resolve(base.NetworkManager, client);
			CompetitiveRacerSaveData competitiveRacerSaveData = state.racers.Find((CompetitiveRacerSaveData r) => r.playerId == identity);
			if (competitiveRacerSaveData == null)
			{
				if (!CanAdmit(client))
				{
					return;
				}
				int slot;
				for (slot = 0; state.racers.Exists((CompetitiveRacerSaveData r) => r.slot == slot); slot++)
				{
				}
				competitiveRacerSaveData = new CompetitiveRacerSaveData
				{
					slot = slot,
					playerId = identity
				};
				state.racers.Add(competitiveRacerSaveData);
			}
			if (base.NetworkManager.ConnectedClients.TryGetValue(client, out var value) && value.PlayerObject != null && value.PlayerObject.TryGetComponent<NetworkPlayerNameTag>(out var component))
			{
				competitiveRacerSaveData.displayName = component.DisplayName;
			}
			HaystackDirector[] array = piles;
			foreach (HaystackDirector haystackDirector in array)
			{
				if (haystackDirector != null && haystackDirector.IsSpawned && haystackDirector.CompetitiveSlot == competitiveRacerSaveData.slot)
				{
					haystackDirector.BindCompetitiveOwner(client, competitiveRacerSaveData.displayName);
				}
			}
		}

		private void UnbindClient(ulong client)
		{
			HaystackDirector[] array = piles;
			foreach (HaystackDirector haystackDirector in array)
			{
				if (haystackDirector != null && haystackDirector.IsSpawned && haystackDirector.CompetitiveOwner == client)
				{
					haystackDirector.BindCompetitiveOwner(ulong.MaxValue, haystackDirector.CompetitiveName);
				}
			}
		}

		internal void BindPile(HaystackDirector pile)
		{
			EnsureState();
			foreach (ulong connectedClientsId in base.NetworkManager.ConnectedClientsIds)
			{
				BindClient(connectedClientsId);
			}
			RefreshRadialLayout();
		}

		public HaystackDirector ForClient(ulong client)
		{
			HaystackDirector[] array = piles;
			foreach (HaystackDirector haystackDirector in array)
			{
				if (haystackDirector != null && haystackDirector.IsSpawned && haystackDirector.CompetitiveOwner == client)
				{
					return haystackDirector;
				}
			}
			return null;
		}

		public HaystackDirector ForSlot(int slot)
		{
			HaystackDirector[] array = piles;
			foreach (HaystackDirector haystackDirector in array)
			{
				if (haystackDirector != null && haystackDirector.CompetitiveSlot == slot)
				{
					return haystackDirector;
				}
			}
			return null;
		}

		internal void BeginServer()
		{
			if (!base.IsServer || Started || WinnerSlot >= 0 || ParticipantCount < 2 || ReadyCount != ParticipantCount)
			{
				return;
			}
			foreach (ulong connectedClientsId in base.NetworkManager.ConnectedClientsIds)
			{
				BindClient(connectedClientsId);
			}
			RefreshRadialLayout();
			if (!CompetitiveRules.EveryoneReady(participantMask.Value, readyMask.Value))
			{
				return;
			}
			state.started = true;
			startedAt.Value = base.NetworkManager.ServerTime.Time - state.elapsedSeconds;
			started.Value = true;
			HaystackDirector[] array = piles;
			foreach (HaystackDirector haystackDirector in array)
			{
				if (haystackDirector != null && haystackDirector.IsSpawned)
				{
					haystackDirector.SaveCompetitiveCheckpoint();
				}
			}
		}

		internal bool SavePile(int slot, NeedleRunSaveData snapshot, bool immediate)
		{
			if (!base.IsServer || snapshot == null)
			{
				return false;
			}
			EnsureState();
			CompetitiveRacerSaveData competitiveRacerSaveData = Racer(slot);
			if (competitiveRacerSaveData == null)
			{
				return true;
			}
			competitiveRacerSaveData.pile = snapshot;
			state.elapsedSeconds = (Started ? Elapsed : state.elapsedSeconds);
			state.winnerSlot = WinnerSlot;
			if (collectingCheckpoint)
			{
				return true;
			}
			if (immediate)
			{
				return CommitCheckpoint(immediate: true);
			}
			if (!checkpointQueued)
			{
				checkpointQueued = true;
				StartCoroutine(CommitCompleteCheckpoint());
			}
			return true;
		}

		private IEnumerator CommitCompleteCheckpoint()
		{
			yield return null;
			if (base.IsServer)
			{
				CommitCheckpoint(immediate: false);
			}
			checkpointQueued = false;
		}

		private bool CommitCheckpoint(bool immediate)
		{
			collectingCheckpoint = true;
			try
			{
				HaystackDirector[] array = piles;
				foreach (HaystackDirector haystackDirector in array)
				{
					if (haystackDirector != null && haystackDirector.IsSpawned)
					{
						haystackDirector.SaveCompetitiveCheckpoint();
					}
				}
				CampaignProgressService instance = CampaignProgressService.Instance;
				if (instance != null && instance.SelectedSlotHasRun && !instance.TrySaveCompetitiveRun(state, immediate))
				{
					Debug.LogError("Competitive checkpoint could not be saved: " + instance.LastPersistenceError, this);
					return false;
				}
				return true;
			}
			finally
			{
				collectingCheckpoint = false;
			}
		}

		internal void FinishServer(HaystackDirector winningPile)
		{
			if (!base.IsServer || !Started || WinnerSlot >= 0 || winningPile == null || winningPile.CompetitiveOwner == ulong.MaxValue)
			{
				return;
			}
			finishedElapsed.Value = Elapsed;
			winner.Value = winningPile.CompetitiveSlot;
			state.winnerSlot = WinnerSlot;
			state.elapsedSeconds = finishedElapsed.Value;
			List<NeedleRunFunStats.PlayerSnapshot> list = new List<NeedleRunFunStats.PlayerSnapshot>();
			HaystackDirector[] array = piles;
			foreach (HaystackDirector haystackDirector in array)
			{
				if (!(haystackDirector == null) && haystackDirector.IsSpawned && Racer(haystackDirector.CompetitiveSlot) != null)
				{
					haystackDirector.FinishCompetitiveState(finishedElapsed.Value);
					list.Add(new NeedleRunFunStats.PlayerSnapshot(haystackDirector.CompetitiveOwner, haystackDirector.CompetitiveName, (int)Math.Min(2147483647L, haystackDirector.SessionHayCollected)));
				}
			}
			List<SessionRecapCard> list2 = new List<SessionRecapCard>
			{
				new SessionRecapCard(SessionRecapMomentKind.NeedleFound, winningPile.CompetitiveName + " won the needle race!", winningPile.CompetitiveOwner),
				new SessionRecapCard(SessionRecapMomentKind.FinalCrew, $"The race lasted {TimeSpan.FromSeconds(finishedElapsed.Value):hh\\:mm\\:ss}.")
			};
			int num = 0;
			foreach (NeedleRunFunStats.PlayerSnapshot item in (from p in list
				orderby p.HayCollected descending, p.ClientId
				select p).Take(2))
			{
				list2.Add(new SessionRecapCard(SessionRecapMomentKind.Hay, $"#{++num} for hay: {item.DisplayName}, with {EconomyDisplay.Hay(item.HayCollected)} pieces.", item.ClientId));
			}
			CompetitiveRacerSaveData competitiveRacerSaveData = state.racers.OrderByDescending((CompetitiveRacerSaveData r) => r.earnedMoney).FirstOrDefault();
			if (competitiveRacerSaveData != null && competitiveRacerSaveData.earnedMoney > 0)
			{
				list2.Add(new SessionRecapCard(SessionRecapMomentKind.Sales, $"{competitiveRacerSaveData.displayName} earned {EconomyDisplay.Money(competitiveRacerSaveData.earnedMoney)}. The biggest wallet in the race.", (ulong)(((long?)ForSlot(competitiveRacerSaveData.slot)?.CompetitiveOwner) ?? (-1L))));
			}
			CompetitiveRacerSaveData competitiveRacerSaveData2 = state.racers.OrderByDescending((CompetitiveRacerSaveData r) => r.itemsTaken).FirstOrDefault();
			if (competitiveRacerSaveData2 != null && competitiveRacerSaveData2.itemsTaken > 0)
			{
				list2.Add(new SessionRecapCard(SessionRecapMomentKind.Gameplay, $"{competitiveRacerSaveData2.displayName} borrowed {competitiveRacerSaveData2.itemsTaken:N0} items. Without asking.", (ulong)(((long?)ForSlot(competitiveRacerSaveData2.slot)?.CompetitiveOwner) ?? (-1L))));
			}
			CompetitiveRacerSaveData competitiveRacerSaveData3 = state.racers.OrderByDescending((CompetitiveRacerSaveData r) => r.knockdowns).FirstOrDefault();
			if (competitiveRacerSaveData3 != null && competitiveRacerSaveData3.knockdowns > 0)
			{
				list2.Add(new SessionRecapCard(SessionRecapMomentKind.BowlingKnockout, $"{competitiveRacerSaveData3.displayName} was knocked down {competitiveRacerSaveData3.knockdowns:N0} times. Still racing.", (ulong)(((long?)ForSlot(competitiveRacerSaveData3.slot)?.CompetitiveOwner) ?? (-1L))));
			}
			list2.AddRange((from card in NeedleRunFunStats.BuildRecapCards(list, finishedElapsed.Value, 0L)
				where card.Moment != SessionRecapMomentKind.NeedleFound
				select card).Take(8));
			state.recapPayload = SessionRecapPayload.Encode(list2.Take(8).ToArray());
			BeginCompetitiveRecapRpc(winningPile.CompetitiveName, state.recapPayload, WinnerSlot, finishedElapsed.Value);
			array = piles;
			foreach (HaystackDirector haystackDirector2 in array)
			{
				if (haystackDirector2 != null && haystackDirector2.IsSpawned)
				{
					haystackDirector2.SaveCompetitiveCheckpoint();
				}
			}
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
		private void BeginCompetitiveRecapRpc(string displayName, string payload, int winningSlot, double elapsed)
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
				FastBufferWriter bufferWriter = __beginSendRpc(127523766u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				bool value = displayName != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(displayName);
				}
				bool value2 = payload != null;
				bufferWriter.WriteValueSafe(in value2, default(FastBufferWriter.ForPrimitives));
				if (value2)
				{
					bufferWriter.WriteValueSafe(payload);
				}
				BytePacker.WriteValueBitPacked(bufferWriter, winningSlot);
				bufferWriter.WriteValueSafe(in elapsed, default(FastBufferWriter.ForPrimitives));
				__endSendRpc(ref bufferWriter, 127523766u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				HaystackDirector haystackDirector = HaystackDirector.ForClient(base.NetworkManager.LocalClientId, server: true);
				if (!reportedLocalRaceResult && haystackDirector != null && haystackDirector.CompetitiveSlot == winningSlot)
				{
					reportedLocalRaceResult = true;
					SteamLeaderboardService.FindOrCreate()?.RecordModeMetric(haystackDirector, LeaderboardMetric.NeedleTime, elapsed, ownClock: true);
				}
				NeedleVictoryCinematic.Show(displayName, payload);
			}
		}

		protected override void __initializeVariables()
		{
			if (started == null)
			{
				throw new Exception("CompetitiveRace.started cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			started.Initialize(this);
			__nameNetworkVariable(started, "started");
			NetworkVariableFields.Add(started);
			if (winner == null)
			{
				throw new Exception("CompetitiveRace.winner cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			winner.Initialize(this);
			__nameNetworkVariable(winner, "winner");
			NetworkVariableFields.Add(winner);
			if (startedAt == null)
			{
				throw new Exception("CompetitiveRace.startedAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			startedAt.Initialize(this);
			__nameNetworkVariable(startedAt, "startedAt");
			NetworkVariableFields.Add(startedAt);
			if (finishedElapsed == null)
			{
				throw new Exception("CompetitiveRace.finishedElapsed cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			finishedElapsed.Initialize(this);
			__nameNetworkVariable(finishedElapsed, "finishedElapsed");
			NetworkVariableFields.Add(finishedElapsed);
			if (participantMask == null)
			{
				throw new Exception("CompetitiveRace.participantMask cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			participantMask.Initialize(this);
			__nameNetworkVariable(participantMask, "participantMask");
			NetworkVariableFields.Add(participantMask);
			if (readyMask == null)
			{
				throw new Exception("CompetitiveRace.readyMask cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			readyMask.Initialize(this);
			__nameNetworkVariable(readyMask, "readyMask");
			NetworkVariableFields.Add(readyMask);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(3256727331u, __rpc_handler_3256727331, "RequestSavedEndingServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(2150714571u, __rpc_handler_2150714571, "SavedEndingClientRpc", RpcInvokePermission.Server);
			__registerRpc(127523766u, __rpc_handler_127523766, "BeginCompetitiveRecapRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_3256727331(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ServerRpcParams server = rpcParams.Server;
				((CompetitiveRace)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CompetitiveRace)target).RequestSavedEndingServerRpc(server);
				((CompetitiveRace)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2150714571(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out bool value, default(FastBufferWriter.ForPrimitives));
				string s = null;
				if (value)
				{
					reader.ReadValueSafe(out s, false);
				}
				reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
				string s2 = null;
				if (value2)
				{
					reader.ReadValueSafe(out s2, false);
				}
				ClientRpcParams client = rpcParams.Client;
				((CompetitiveRace)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CompetitiveRace)target).SavedEndingClientRpc(s, s2, client);
				((CompetitiveRace)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_127523766(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out bool value, default(FastBufferWriter.ForPrimitives));
				string s = null;
				if (value)
				{
					reader.ReadValueSafe(out s, false);
				}
				reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
				string s2 = null;
				if (value2)
				{
					reader.ReadValueSafe(out s2, false);
				}
				ByteUnpacker.ReadValueBitPacked(reader, out int value3);
				reader.ReadValueSafe(out double value4, default(FastBufferWriter.ForPrimitives));
				((CompetitiveRace)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CompetitiveRace)target).BeginCompetitiveRecapRpc(s, s2, value3, value4);
				((CompetitiveRace)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "CompetitiveRace";
		}
	}
}
