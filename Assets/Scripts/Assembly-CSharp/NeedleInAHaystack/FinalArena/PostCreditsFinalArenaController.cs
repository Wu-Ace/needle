using System;
using System.Collections;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.FinalArena
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject))]
	public sealed class PostCreditsFinalArenaController : NetworkBehaviour
	{
		private sealed class StockSlot
		{
			public string ResourcePath { get; }

			public BuriedFindType ItemType { get; }

			public bool IsSnake { get; }

			public Pose SpawnPose { get; }

			public NetworkObject Active { get; set; }

			public float NextRespawnAt { get; set; }

			public StockSlot(string resourcePath, BuriedFindType itemType, Pose spawnPose)
			{
				ResourcePath = resourcePath;
				ItemType = itemType;
				SpawnPose = spawnPose;
			}

			public StockSlot(string resourcePath, Pose spawnPose)
			{
				ResourcePath = resourcePath;
				ItemType = BuriedFindType.BeeNest;
				SpawnPose = spawnPose;
				IsSnake = true;
			}
		}

		public const string MainMenuSceneName = "Lobby";

		private const float PillarRadius = 17f;

		private const float PillarTopY = 36f;

		private const float PlayerSpawnRadius = 15f;

		private const float PlayerSpawnY = 37.15f;

		private const float EliminationY = 20f;

		private const float StockPollSeconds = 0.75f;

		private const float StockRespawnSeconds = 2.5f;

		private const float RevealSeconds = 1.35f;

		[SerializeField]
		private PostCreditsFinalArenaNeedle needle;

		[SerializeField]
		private PostCreditsFinalArenaOverlay overlay;

		private readonly NetworkVariable<ulong> networkWinnerClientId = new NetworkVariable<ulong>(ulong.MaxValue);

		private readonly NetworkVariable<bool> networkRevealStarted = new NetworkVariable<bool>(value: false);

		private readonly List<StockSlot> stock = new List<StockSlot>(24);

		private readonly List<ulong> standingClientIds = new List<ulong>(6);

		private bool cinematicStarted;

		private bool localRevealStarted;

		private bool gameplayLive;

		private bool arenaConcluded;

		private float nextStockPollAt;

		private float presentationDeadline;

		private uint nextFindId = 4194304001u;

		private string closingCreditsPayload = string.Empty;

		private float closingCreditsDurationSeconds = 12f;

		private static PostCreditsFinalArenaController active;

		public bool GameplayLive
		{
			get
			{
				if (gameplayLive)
				{
					return !arenaConcluded;
				}
				return false;
			}
		}

		public ulong WinnerClientId => networkWinnerClientId.Value;

		public static bool IsHazardDamageBlocked
		{
			get
			{
				if (active != null)
				{
					return !active.GameplayLive;
				}
				return false;
			}
		}

		public void Configure(PostCreditsFinalArenaNeedle configuredNeedle, PostCreditsFinalArenaOverlay configuredOverlay)
		{
			needle = configuredNeedle;
			overlay = configuredOverlay;
		}

		private void Awake()
		{
			active = this;
			NeedleVictoryCinematic.ForceHide();
			if (needle == null)
			{
				needle = UnityEngine.Object.FindFirstObjectByType<PostCreditsFinalArenaNeedle>();
			}
			if (overlay == null)
			{
				overlay = GetComponent<PostCreditsFinalArenaOverlay>();
			}
			ApplyDarkReadableEnvironment();
			overlay?.ShowImmediateBlack();
		}

		public override void OnNetworkSpawn()
		{
			NetworkVariable<bool> networkVariable = networkRevealStarted;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleRevealStartedChanged));
			if (base.IsServer)
			{
				presentationDeadline = Time.realtimeSinceStartup + 90f;
				networkWinnerClientId.Value = ulong.MaxValue;
				networkRevealStarted.Value = false;
				PostCreditsFinalArenaFlow.NotifyArenaControllerSpawned(this);
				StartCoroutine(BeginDirectSceneFallbackServer());
			}
			StartCoroutine(ApplyCameraBackgrounds());
			if (networkRevealStarted.Value)
			{
				BeginArenaRevealLocallyOnce();
			}
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<bool> networkVariable = networkRevealStarted;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleRevealStartedChanged));
			base.OnNetworkDespawn();
		}

		public override void OnDestroy()
		{
			if (active == this)
			{
				active = null;
			}
			base.OnDestroy();
		}

		public bool BeginStagedCinematicServer(PostCreditsFinalArenaStaging staging)
		{
			if (!base.IsSpawned || !base.IsServer)
			{
				return false;
			}
			if (cinematicStarted)
			{
				return true;
			}
			cinematicStarted = true;
			StartCoroutine(InitializeAndPresentServer(staging));
			return true;
		}

		public void AbortStagedArenaServer()
		{
			if (base.IsServer && !arenaConcluded)
			{
				arenaConcluded = true;
				gameplayLive = false;
				AbortArenaRpc();
			}
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
		private void AbortArenaRpc()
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
				FastBufferWriter bufferWriter = __beginSendRpc(97705439u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 97705439u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				EndingArrivalGuard.Cancel();
				arenaConcluded = true;
				gameplayLive = false;
				SetLocalPlayerInputLocked(locked: true);
				PostCreditsFinalArenaExitDriver.Begin(0f);
			}
		}

		private IEnumerator BeginDirectSceneFallbackServer()
		{
			yield return new WaitForSecondsRealtime(2f);
			if (base.IsServer && !cinematicStarted && !PostCreditsFinalArenaFlow.HasStagedTransition)
			{
				BeginStagedCinematicServer(new PostCreditsFinalArenaStaging(base.NetworkManager.LocalClientId, "THE FINDER", "NEEDLE IN A HAYSTACK\n\nFINAL PLAYTEST ARENA", 4f));
			}
		}

		private IEnumerator InitializeAndPresentServer(PostCreditsFinalArenaStaging staging)
		{
			gameplayLive = false;
			arenaConcluded = false;
			closingCreditsPayload = staging.CreditsPayload;
			closingCreditsDurationSeconds = staging.CreditsDurationSeconds;
			bool flag = false;
			try
			{
				ResetAndPlacePlayersServer();
				needle?.ResetToPedestalServer();
				BuildStockSlotsServer();
				RefreshStockServer(immediate: true);
				flag = true;
			}
			catch (Exception exception)
			{
				Debug.LogException(exception, this);
				ShowRecoveryCreditsServer(staging);
			}
			if (flag)
			{
				yield return null;
				networkRevealStarted.Value = true;
				BeginArenaRevealRpc();
			}
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
		private void BeginArenaRevealRpc()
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
				FastBufferWriter bufferWriter = __beginSendRpc(2892890242u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 2892890242u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				BeginArenaRevealLocallyOnce();
			}
		}

		private void HandleRevealStartedChanged(bool _, bool started)
		{
			if (started)
			{
				BeginArenaRevealLocallyOnce();
			}
		}

		private void BeginArenaRevealLocallyOnce()
		{
			if (!localRevealStarted && !arenaConcluded)
			{
				localRevealStarted = true;
				SetLocalPlayerInputLocked(locked: true);
				StartCoroutine(PlayArenaRevealLocally());
			}
		}

		private IEnumerator PlayArenaRevealLocally()
		{
			if (overlay != null)
			{
				yield return overlay.PlayArenaReveal(1.35f);
			}
			else
			{
				yield return new WaitForSecondsRealtime(1.35f);
			}
			if (!arenaConcluded)
			{
				EndingArrivalGuard.Cancel();
				SetLocalPlayerInputLocked(locked: false);
				if (base.IsServer)
				{
					gameplayLive = true;
					nextStockPollAt = Time.unscaledTime + 0.75f;
				}
			}
		}

		private void Update()
		{
			if (base.IsSpawned && base.IsServer && !gameplayLive && !arenaConcluded && presentationDeadline > 0f && Time.realtimeSinceStartup >= presentationDeadline)
			{
				presentationDeadline = 0f;
				Debug.LogWarning("Final arena presentation timed out; recovering the session recap.", this);
				PostCreditsFinalArenaFlow.RecoverStalledPresentationServer(this);
			}
			if (base.IsServer && gameplayLive && !arenaConcluded)
			{
				EliminateFallenPlayersServer();
				if (Time.unscaledTime >= nextStockPollAt)
				{
					nextStockPollAt = Time.unscaledTime + 0.75f;
					RefreshStockServer(immediate: false);
				}
				TryConcludeArenaServer();
			}
		}

		internal void RecoverInitializationServer()
		{
			ShowRecoveryCreditsServer(new PostCreditsFinalArenaStaging(ulong.MaxValue, string.Empty, closingCreditsPayload, closingCreditsDurationSeconds));
		}

		internal void ShowRecoveryCreditsServer(PostCreditsFinalArenaStaging staging)
		{
			if (base.IsSpawned && base.IsServer && !arenaConcluded)
			{
				arenaConcluded = true;
				gameplayLive = false;
				ConcludeArenaRpc(ulong.MaxValue, string.Empty, staging.CreditsPayload, staging.CreditsDurationSeconds);
			}
		}

		private void TryConcludeArenaServer()
		{
			if (!(needle == null) && TryCollectStandingClientsServer(standingClientIds, out var competitorCount))
			{
				ulong winnerClientId;
				if (PostCreditsFinalArenaRules.ShouldConcludeWithoutWinner(competitorCount, standingClientIds.Count))
				{
					ConcludeArenaWithoutWinnerServer();
				}
				else if (PostCreditsFinalArenaRules.TryResolveWinner(needle.HolderClientId, standingClientIds.ToArray(), out winnerClientId))
				{
					arenaConcluded = true;
					gameplayLive = false;
					networkWinnerClientId.Value = winnerClientId;
					string winnerDisplayName = ResolvePlayerDisplayName(winnerClientId);
					ConcludeArenaRpc(winnerClientId, winnerDisplayName, closingCreditsPayload, closingCreditsDurationSeconds);
				}
			}
		}

		private void ConcludeArenaWithoutWinnerServer()
		{
			if (base.IsServer && !arenaConcluded)
			{
				arenaConcluded = true;
				gameplayLive = false;
				networkWinnerClientId.Value = ulong.MaxValue;
				ConcludeArenaRpc(ulong.MaxValue, string.Empty, closingCreditsPayload, closingCreditsDurationSeconds);
			}
		}

		internal bool CanClientClaimNeedleServer(ulong clientId)
		{
			if (!base.IsServer || !GameplayLive || !TryCollectStandingClientsServer(standingClientIds, out var competitorCount) || competitorCount < 2 || standingClientIds.Count != 1)
			{
				return false;
			}
			return standingClientIds[0] == clientId;
		}

		private bool TryCollectStandingClientsServer(List<ulong> destination, out int competitorCount)
		{
			destination.Clear();
			competitorCount = 0;
			IReadOnlyList<ulong> connectedClientsIds = base.NetworkManager.ConnectedClientsIds;
			for (int i = 0; i < connectedClientsIds.Count; i++)
			{
				ulong num = connectedClientsIds[i];
				if (!base.NetworkManager.ConnectedClients.TryGetValue(num, out var value) || value.PlayerObject == null)
				{
					return false;
				}
				PhysicsPlayerController component = value.PlayerObject.GetComponent<PhysicsPlayerController>();
				PlayerVitals component2 = value.PlayerObject.GetComponent<PlayerVitals>();
				if (component == null || component2 == null)
				{
					return false;
				}
				if (!component.IsDeveloperSpectator)
				{
					competitorCount++;
					if (!component2.IsDead && !component2.IsDowned)
					{
						destination.Add(num);
					}
				}
			}
			return true;
		}

		private void EliminateFallenPlayersServer()
		{
			foreach (NetworkClient value in base.NetworkManager.ConnectedClients.Values)
			{
				NetworkObject playerObject = value.PlayerObject;
				if (!(playerObject == null) && !(playerObject.transform.position.y >= 20f))
				{
					PhysicsPlayerController component = playerObject.GetComponent<PhysicsPlayerController>();
					if (!(component != null) || !component.IsDeveloperSpectator)
					{
						playerObject.GetComponent<PlayerVitals>()?.KillInstantlyServer();
					}
				}
			}
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
		private void ConcludeArenaRpc(ulong winnerClientId, string winnerDisplayName, string creditsPayload, float creditsDurationSeconds)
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
				FastBufferWriter bufferWriter = __beginSendRpc(2982580548u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				BytePacker.WriteValueBitPacked(bufferWriter, winnerClientId);
				bool value = winnerDisplayName != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(winnerDisplayName);
				}
				bool value2 = creditsPayload != null;
				bufferWriter.WriteValueSafe(in value2, default(FastBufferWriter.ForPrimitives));
				if (value2)
				{
					bufferWriter.WriteValueSafe(creditsPayload);
				}
				bufferWriter.WriteValueSafe(in creditsDurationSeconds, default(FastBufferWriter.ForPrimitives));
				__endSendRpc(ref bufferWriter, 2982580548u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				EndingArrivalGuard.Cancel();
				arenaConcluded = true;
				gameplayLive = false;
				SetLocalPlayerInputLocked(locked: true);
				SessionRecapCapture.RequestMoment((winnerClientId == ulong.MaxValue) ? SessionRecapMomentKind.FinalCrew : SessionRecapMomentKind.ArenaWinner, base.transform.position, winnerClientId, ulong.MaxValue, 100);
				StartCoroutine(PlayEndingLocally(winnerDisplayName, creditsPayload, creditsDurationSeconds));
			}
		}

		private IEnumerator PlayEndingLocally(string winnerDisplayName, string creditsPayload, float creditsDurationSeconds)
		{
			if (overlay != null)
			{
				yield return overlay.PlayClosingCredits(winnerDisplayName, creditsPayload, creditsDurationSeconds);
			}
			else
			{
				yield return NeedleVictoryCinematic.PlayClosingRecap(winnerDisplayName, creditsPayload);
			}
			PostCreditsFinalArenaExitDriver.Begin((base.NetworkManager != null && base.NetworkManager.IsHost) ? 1f : 0f);
		}

		private void ResetAndPlacePlayersServer()
		{
			foreach (NetworkClient value in base.NetworkManager.ConnectedClients.Values)
			{
				NetworkObject playerObject = value.PlayerObject;
				if (!(playerObject == null))
				{
					PhysicsPlayerController component = playerObject.GetComponent<PhysicsPlayerController>();
					PlayerVitals component2 = playerObject.GetComponent<PlayerVitals>();
					if (!(component == null) && !component.IsDeveloperSpectator)
					{
						Pose pose = ResolvePlayerSpawnPose(PlayerSpawnPoint.ResolveSpawnSlot(value.ClientId, base.NetworkManager.ConnectedClientsIds, 6));
						component2?.ResetServer();
						component2?.NotifyTeleportedServer();
						component.ServerCommandTeleport(pose.position, pose.rotation.eulerAngles.y);
					}
				}
			}
		}

		private static Pose ResolvePlayerSpawnPose(int spawnSlot)
		{
			float y = Mathf.Repeat(spawnSlot, 6f) * 60f;
			Vector3 vector = Quaternion.Euler(0f, y, 0f) * Vector3.forward;
			return new Pose(vector * 15f + Vector3.up * 37.15f, Quaternion.LookRotation(-vector, Vector3.up));
		}

		private void BuildStockSlotsServer()
		{
			if (stock.Count <= 0)
			{
				AddItemSlots("BuriedFinds/BowlingBall", BuriedFindType.BowlingBall, 3);
				AddItemSlots("BuriedFinds/Rock", BuriedFindType.Rock, 6);
				AddItemSlots("BuriedFinds/Dynamite", BuriedFindType.Dynamite, 3);
				AddItemSlots("BuriedFinds/Bomb", BuriedFindType.Bomb, 2);
				AddItemSlots("BuriedFinds/BeeNest", BuriedFindType.BeeNest, 1);
				AddItemSlots("BuriedFinds/GardenGnome", BuriedFindType.GardenGnome, 2);
				AddItemSlots("BuriedFinds/Plunger", BuriedFindType.Plunger, 3);
				AddItemSlots("BuriedFinds/WrappedPackage", BuriedFindType.WrappedPackage, 2);
				AddItemSlots("BuriedFinds/Nail", BuriedFindType.Nail, 2);
				AddSnakeSlots("Wildlife/Snake", 1);
			}
		}

		private void AddItemSlots(string resourcePath, BuriedFindType type, int count)
		{
			for (int i = 0; i < count; i++)
			{
				stock.Add(new StockSlot(resourcePath, type, ResolveStockPose(stock.Count)));
			}
		}

		private void AddSnakeSlots(string resourcePath, int count)
		{
			for (int i = 0; i < count; i++)
			{
				stock.Add(new StockSlot(resourcePath, ResolveStockPose(stock.Count)));
			}
		}

		private static Pose ResolveStockPose(int ordinal)
		{
			float num = (float)ordinal * 137.50777f;
			float num2 = 6.5f + (float)(ordinal % 4) * 2.15f;
			return new Pose(Quaternion.Euler(0f, num, 0f) * Vector3.forward * num2 + Vector3.up * 37.1f, Quaternion.Euler(0f, num + 90f, 0f));
		}

		private void RefreshStockServer(bool immediate)
		{
			for (int i = 0; i < stock.Count; i++)
			{
				StockSlot stockSlot = stock[i];
				if (!(stockSlot.Active != null) || !IsStockObjectReusable(stockSlot))
				{
					if (stockSlot.Active != null)
					{
						RuntimeNetworkSpawner.DespawnServer(stockSlot.Active);
						stockSlot.Active = null;
						stockSlot.NextRespawnAt = Time.unscaledTime + 2.5f;
					}
					if (immediate || !(Time.unscaledTime < stockSlot.NextRespawnAt))
					{
						SpawnStockSlotServer(stockSlot, i);
					}
				}
			}
		}

		private void ResetStockServer()
		{
			for (int i = 0; i < stock.Count; i++)
			{
				StockSlot stockSlot = stock[i];
				if (stockSlot.Active != null)
				{
					RuntimeNetworkSpawner.DespawnServer(stockSlot.Active);
				}
				stockSlot.Active = null;
				stockSlot.NextRespawnAt = 0f;
			}
			RefreshStockServer(immediate: true);
		}

		private static bool IsStockObjectReusable(StockSlot slot)
		{
			if (slot.Active == null || !slot.Active.IsSpawned || slot.Active.transform.position.y < 20f)
			{
				return false;
			}
			if (slot.IsSnake)
			{
				SnakeAgent component = slot.Active.GetComponent<SnakeAgent>();
				if (component != null)
				{
					return !component.IsDead;
				}
				return false;
			}
			BuriedFindItem component2 = slot.Active.GetComponent<BuriedFindItem>();
			if (component2 != null)
			{
				return PostCreditsFinalArenaRules.IsFindStockReusable(slot.ItemType, component2.InventoryStowed, component2.VariantStage);
			}
			return false;
		}

		private void SpawnStockSlotServer(StockSlot slot, int ordinal)
		{
			if (!gameplayLive && (slot.IsSnake || slot.ItemType == BuriedFindType.BeeNest))
			{
				slot.NextRespawnAt = 0f;
				return;
			}
			GameObject gameObject = global::RecoveryArt.LoadModel(slot.ResourcePath);
			if (gameObject == null)
			{
				Debug.LogError("[PostCreditsFinalArenaController] Missing Resources/" + slot.ResourcePath + ".");
				slot.NextRespawnAt = Time.unscaledTime + 10f;
				return;
			}
			if (slot.IsSnake)
			{
				int seed = 16807 + ordinal * 7919;
				slot.Active = RuntimeNetworkSpawner.SpawnServer(base.NetworkManager, gameObject, slot.SpawnPose.position, slot.SpawnPose.rotation, (GameObject actor) =>
				{
					actor.GetComponent<SnakeAgent>()?.ConfigureActiveServer(slot.SpawnPose.position, seed);
				});
			}
			else
			{
				uint findId = nextFindId++;
				slot.Active = RuntimeNetworkSpawner.SpawnServer(base.NetworkManager, gameObject, slot.SpawnPose.position, slot.SpawnPose.rotation, (GameObject actor) =>
				{
					actor.GetComponent<BuriedFindItem>()?.ConfigureBeforeSpawnServer(null, findId, slot.ItemType);
				});
			}
			slot.NextRespawnAt = Time.unscaledTime + 2.5f;
		}

		private string ResolvePlayerDisplayName(ulong clientId)
		{
			if (base.NetworkManager.ConnectedClients.TryGetValue(clientId, out var value) && value.PlayerObject != null)
			{
				NetworkPlayerNameTag componentInChildren = value.PlayerObject.GetComponentInChildren<NetworkPlayerNameTag>(includeInactive: true);
				if (componentInChildren != null && !string.IsNullOrWhiteSpace(componentInChildren.DisplayName))
				{
					return componentInChildren.DisplayName;
				}
			}
			return $"PLAYER {clientId + 1}";
		}

		private static void SetLocalPlayerInputLocked(bool locked)
		{
			PhysicsPlayerController[] array = UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				if (!(array[i] == null) && array[i].IsOwner)
				{
					array[i].SetTransitionInputMode(locked);
					if (!locked)
					{
						array[i].SetMenuInputMode(active: false, suppressOwnerView: false);
					}
				}
			}
		}

		private static void ApplyDarkReadableEnvironment()
		{
			RenderSettings.skybox = null;
			RenderSettings.ambientMode = AmbientMode.Trilight;
			RenderSettings.ambientSkyColor = new Color(0.075f, 0.095f, 0.16f);
			RenderSettings.ambientEquatorColor = new Color(0.055f, 0.065f, 0.095f);
			RenderSettings.ambientGroundColor = new Color(0.018f, 0.021f, 0.032f);
			RenderSettings.ambientIntensity = 1.05f;
			RenderSettings.fog = true;
			RenderSettings.fogMode = FogMode.ExponentialSquared;
			RenderSettings.fogColor = new Color(0.012f, 0.016f, 0.03f);
			RenderSettings.fogDensity = 0.0045f;
			RenderSettings.reflectionIntensity = 0.45f;
		}

		private static IEnumerator ApplyCameraBackgrounds()
		{
			for (int frame = 0; frame < 4; frame++)
			{
				Camera[] array = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
				foreach (Camera camera in array)
				{
					if (!(camera == null))
					{
						camera.clearFlags = CameraClearFlags.Color;
						camera.backgroundColor = new Color(0.008f, 0.012f, 0.025f);
					}
				}
				yield return null;
			}
		}

		protected override void __initializeVariables()
		{
			if (networkWinnerClientId == null)
			{
				throw new Exception("PostCreditsFinalArenaController.networkWinnerClientId cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkWinnerClientId.Initialize(this);
			__nameNetworkVariable(networkWinnerClientId, "networkWinnerClientId");
			NetworkVariableFields.Add(networkWinnerClientId);
			if (networkRevealStarted == null)
			{
				throw new Exception("PostCreditsFinalArenaController.networkRevealStarted cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkRevealStarted.Initialize(this);
			__nameNetworkVariable(networkRevealStarted, "networkRevealStarted");
			NetworkVariableFields.Add(networkRevealStarted);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(97705439u, __rpc_handler_97705439, "AbortArenaRpc", RpcInvokePermission.Server);
			__registerRpc(2892890242u, __rpc_handler_2892890242, "BeginArenaRevealRpc", RpcInvokePermission.Server);
			__registerRpc(2982580548u, __rpc_handler_2982580548, "ConcludeArenaRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_97705439(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((PostCreditsFinalArenaController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PostCreditsFinalArenaController)target).AbortArenaRpc();
				((PostCreditsFinalArenaController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2892890242(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((PostCreditsFinalArenaController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PostCreditsFinalArenaController)target).BeginArenaRevealRpc();
				((PostCreditsFinalArenaController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2982580548(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ByteUnpacker.ReadValueBitPacked(reader, out ulong value);
				reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
				string s = null;
				if (value2)
				{
					reader.ReadValueSafe(out s, false);
				}
				reader.ReadValueSafe(out bool value3, default(FastBufferWriter.ForPrimitives));
				string s2 = null;
				if (value3)
				{
					reader.ReadValueSafe(out s2, false);
				}
				reader.ReadValueSafe(out float value4, default(FastBufferWriter.ForPrimitives));
				((PostCreditsFinalArenaController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PostCreditsFinalArenaController)target).ConcludeArenaRpc(value, s, s2, value4);
				((PostCreditsFinalArenaController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "PostCreditsFinalArenaController";
		}
	}
}
