using System;
using System.Collections;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-900)]
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject))]
	public sealed class CampaignVanHub : NetworkBehaviour, IIndoorStageInteractable
	{
		private readonly NetworkVariable<float> networkAdminExplosionMultiplier = new NetworkVariable<float>(1f);

		private const int MaximumProducts = 63;

		private const int NoPendingLevel = -1;

		private const float RepeatedFailureBroadcastInterval = 4f;

		private const float PlaneFlybySeconds = 18f;

		public const float OutdoorDeliveryZoneCenterOffset = 18f;

		public const float OutdoorDeliveryZoneHalfExtent = 15f;

		public const float OutdoorDeliveryNatureMargin = 6f;

		public const float OutdoorDeliveryLandingInset = 2.5f;

		public const float OutdoorDeliveryReleaseInset = 4f;

		public const int OutdoorDeliverySlotCapacity = 25;

		private const int OutdoorDeliveryGridColumns = 5;

		private const float OutdoorDeliverySlotPitch = 6f;

		private const float PlaneFirstDropNormalized = 0.28f;

		private const float PlaneLastDropNormalized = 0.72f;

		private const float PlaneBatchSpawnSpacing = 4f;

		private const int MaximumCartQuantityPerProduct = 99;

		private const float OrderConfirmedVolume = 0.85f;

		private const float CartAddVolume = 0.55f;

		private const float CartAddRepeatInterval = 0.1f;

		private const float PlaneEngineVolume = 0.7f;

		private const float PlaneEngineFadeSeconds = 2.5f;

		private const float PlaneEngineMinimumDistance = 30f;

		private const float PlaneEngineMaximumDistance = 700f;

		private const float InitialSupplyDelayAfterDoorsSeconds = 2.75f;

		private const string NeedleToolProductPrefix = "needle_tool_";

		private static readonly HayTool[] NeedleShopTools = new HayTool[7]
		{
			HayTool.Pitchfork,
			HayTool.Shovel,
			HayTool.Blower,
			HayTool.Vacuum,
			HayTool.Wheelbarrow,
			HayTool.MetalDetector,
			HayTool.Magnet
		};

		private static readonly Vector3 PlaneRearCargoDoorLocalOffset = new Vector3(0f, -1.35f, -3.75f);

		private static readonly Vector3 RequiredModuleVanLocalPosition = new Vector3(-1.28f, 1.52f, 0.72f);

		private static readonly Vector3 RequiredMissionCargoLocalSpacing = new Vector3(0f, 0f, -1.05f);

		private static readonly Vector3[] NeedleToolVanLocalPositions = new Vector3[6]
		{
			new Vector3(-1.02f, 1.72f, 0.25f),
			new Vector3(1.02f, 1.72f, 0.25f),
			new Vector3(-1.02f, 1.72f, -0.65f),
			new Vector3(1.02f, 1.72f, -0.65f),
			new Vector3(-1.02f, 1.72f, -1.55f),
			new Vector3(1.02f, 1.72f, -1.55f)
		};

		private VanInventoryShelf cachedInventoryShelf;

		[Header("Campaign state")]
		[SerializeField]
		private CampaignLevelRuntime levelRuntime;

		[SerializeField]
		private NetworkLevelTimer levelTimer;

		[SerializeField]
		private NetworkLevelCoordinator levelCoordinator;

		[SerializeField]
		[Min(0f)]
		private int completionReward = 250;

		[Tooltip("Physical payout bags; the plane drops one per connected player and every dropped bag must ride home in the van.")]
		[SerializeField]
		private RepairRewardBag[] rewardBags = Array.Empty<RepairRewardBag>();

		[Tooltip("Arrival tops the shared bank up to this builder-certified minimum kit budget once per job.")]
		[SerializeField]
		[Min(0f)]
		private int minimumJobBudget = 400;

		[Header("Console")]
		[SerializeField]
		private Collider consoleCollider;

		[SerializeField]
		private Transform consolePoint;

		[Tooltip("The physical door lever beside the computer; the crew opens and closes the run with it.")]
		[SerializeField]
		private Transform doorLever;

		[Tooltip("Authored trigger covering the safe rear-cabin boarding area.")]
		[SerializeField]
		private BoxCollider boardingVolume;

		[SerializeField]
		[Min(0.5f)]
		private float maximumInteractionDistance = 6f;

		[SerializeField]
		private LayerMask interactionLayers = -1;

		[Header("Rear doors")]
		[SerializeField]
		private Transform leftDoorPivot;

		[SerializeField]
		private Transform rightDoorPivot;

		[SerializeField]
		private float closedLeftYaw;

		[SerializeField]
		private float openLeftYaw = -105f;

		[SerializeField]
		private float closedRightYaw;

		[SerializeField]
		private float openRightYaw = 105f;

		[SerializeField]
		[Min(0.05f)]
		private float doorAnimationSeconds = 0.8f;

		[Tooltip("Travel waits with the doors fully closed before the scene handoff begins.")]
		[SerializeField]
		[Min(0f)]
		private float closedDoorTravelPauseSeconds = 2.25f;

		[SerializeField]
		[Min(2f)]
		private float transitionTimeoutSeconds = 45f;

		[Header("Interior and shop")]
		[SerializeField]
		private VanInteriorSpawnMarker[] interiorSpawns = Array.Empty<VanInteriorSpawnMarker>();

		[SerializeField]
		private VanSupplySpawnMarker[] supplySpawns = Array.Empty<VanSupplySpawnMarker>();

		[SerializeField]
		private Transform outdoorDeliveryOrigin;

		[SerializeField]
		private Transform planeVisual;

		[SerializeField]
		private Transform planeFlybyStart;

		[SerializeField]
		private Transform planeFlybyEnd;

		[SerializeField]
		private CampaignVanStockItem[] stock = Array.Empty<CampaignVanStockItem>();

		[SerializeField]
		private CampaignVanShopProduct[] products = Array.Empty<CampaignVanShopProduct>();

		private CampaignVanShopProduct[] cachedNeedleCatalog;

		private int cachedNeedleCatalogPlayerCount = -1;

		[SerializeField]
		[Min(1f)]
		private float minimumOrderDelaySeconds = 10f;

		[SerializeField]
		[Min(1f)]
		private float maximumOrderDelaySeconds = 15f;

		[Header("Order audio")]
		[Tooltip("Supplies the van console one-shots. The hub stays silent when it is missing.")]
		[SerializeField]
		private GameplaySfxLibrary sfxLibrary;

		[Tooltip("Looping engine bed that follows the supply plane across its flyby.")]
		[SerializeField]
		private AudioClip planeEngineLoopClip;

		private readonly NetworkVariable<VanDeparturePhase> networkPhase = new NetworkVariable<VanDeparturePhase>(VanDeparturePhase.ParkedLocked);

		private readonly NetworkVariable<int> networkCrewBank = new NetworkVariable<int>(0);

		private readonly NetworkVariable<ulong> networkPurchasedMask = new NetworkVariable<ulong>(0uL);

		private readonly NetworkVariable<ulong> networkPersistentOwnedProductMask = new NetworkVariable<ulong>(0uL);

		private readonly NetworkVariable<int> networkPendingLevel = new NetworkVariable<int>(-1);

		private readonly NetworkVariable<double> networkPhaseStartedAt = new NetworkVariable<double>(0.0);

		private readonly NetworkVariable<int> networkPlayersAboard = new NetworkVariable<int>(0);

		private readonly NetworkVariable<int> networkConnectedPlayers = new NetworkVariable<int>(1);

		private readonly NetworkVariable<VanOrderPhase> networkOrderPhase = new NetworkVariable<VanOrderPhase>(VanOrderPhase.Idle);

		private readonly NetworkVariable<double> networkOrderReadyAt = new NetworkVariable<double>(0.0);

		private readonly NetworkVariable<int> networkOrderItemCount = new NetworkVariable<int>(0);

		private readonly NetworkVariable<int> networkOrderTotal = new NetworkVariable<int>(0);

		private readonly NetworkVariable<bool> networkOrderHasAirdrop = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<double> networkRoundSupplyFlybyAt = new NetworkVariable<double>(0.0);

		private readonly NetworkVariable<bool> networkRoundSupplyDelivered = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<double> networkRewardFlybyAt = new NetworkVariable<double>(0.0);

		private readonly NetworkVariable<uint> networkOrderSerial = new NetworkVariable<uint>(0u);

		private readonly NetworkList<int> networkCartQuantities = new NetworkList<int>();

		private readonly NetworkList<int> networkOwnedQuantities = new NetworkList<int>();

		private readonly RaycastHit[] lineOfSightHits = new RaycastHit[20];

		private ICampaignRunStateService runState;

		private CampaignSessionDirector sessionDirector;

		private NeedleTerrainLevelIntegration needleLevelIntegration;

		private HaystackDirector needleSearchDirector;

		private PhysicsPlayerController localConsolePlayer;

		private PhysicsPlayerController localTravelPlayer;

		private bool hasAppliedLocalTravelLock;

		private bool appliedLocalTravelLock;

		private uint localRequestSequence;

		private readonly Dictionary<ulong, uint> lastServerRequestSequence = new Dictionary<ulong, uint>();

		private bool serverRewardAttempted;

		private bool serverLoadRequested;

		private bool serverTimerStartedForArrival;

		private float nextBoardingAuditTime;

		private float nextPersistenceRetryTime;

		private string lastLocalFailure = string.Empty;

		private string lastServerBroadcastFailure = string.Empty;

		private float nextIdenticalFailureBroadcastTime;

		private bool serverDeliveryRoutineRunning;

		private Coroutine serverDeliveryRoutine;

		private bool serverRoundSupplyRoutineRunning;

		private Coroutine serverRoundSupplyRoutine;

		private bool serverDeveloperDeparture;

		private int[] serverPendingOrderQuantities = Array.Empty<int>();

		private AudioSource consoleAudioSource;

		private AudioSource planeEngineSource;

		private float planeEngineLevel;

		private float nextCartAddSoundTime;

		private bool orderAudioArmed;

		private bool serverPlaneWeatherPaused;

		private double serverPlaneWeatherPauseStartedAt;

		private float nextWipeCheckTime;

		private bool serverWipeSequenceRunning;

		private bool serverNeedlePartyRespawnCommitRunning;

		private readonly NetworkVariable<double> networkRunFailedAt = new NetworkVariable<double>(0.0);

		private readonly NetworkVariable<bool> networkNeedlePartyWipePending = new NetworkVariable<bool>(value: false);

		public const float WipeCollapseGraceSeconds = 2f;

		public const float RunFailedSummaryHoldSeconds = 9f;

		private bool lastWorldSwapSucceeded;

		private bool serverDevResetRunning;
        internal static bool ResettingGiftWorld => Active && Active.serverDevResetRunning;

		private RecoveryPileResetCue pileResetCue;
		private float returnDoorOpening;
		private float returnDoorCloseAt;

		private CraneBlueprintItem craneBlueprint;

		private const float ConsoleSessionRange = 40f;

		private readonly List<PhysicsPlayerController> travelPlayerCandidates = new List<PhysicsPlayerController>(6);

		private const int SupplyRackPackingLayers = 6;

		private const int SupplyRackPackingColumns = 9;

		private const float SupplyRackPackingColumnSpacing = 0.22f;

		private const float SupplyRackPackingLayerSpacing = 0.14f;

		private const float RewardDropNormalized = 0.5f;

		private const float RewardDropSpacingNormalized = 0.06f;

		private int serverRewardBagCount;

		private Vector3 flybyCurveControl1;

		private Vector3 flybyCurveControl2;

		private bool hasFlybyCurve;

		private bool supplyNoticeVisible;

		public static CampaignVanHub Active { get; private set; }

		internal static float PileResetOvercast => Active && Active.pileResetCue ? Active.pileResetCue.Overcast : 0f;

		public VanDeparturePhase Phase => networkPhase.Value;

		public long CrewBank
		{
			get
			{
				if (!IsNeedleSearchMode || !(needleSearchDirector != null))
				{
					return networkCrewBank.Value;
				}
				return needleSearchDirector.CrewCash;
			}
		}

		public bool IsNeedleSearchMode
		{
			get
			{
				if (needleLevelIntegration != null)
				{
					return needleSearchDirector != null;
				}
				return false;
			}
		}

		public int PendingLevelIndex => networkPendingLevel.Value;

		public int PlayersAboard => networkPlayersAboard.Value;

		public int ConnectedPlayers => networkConnectedPlayers.Value;

		public bool IsEveryoneAboard
		{
			get
			{
				if (ConnectedPlayers > 0)
				{
					return PlayersAboard == ConnectedPlayers;
				}
				return false;
			}
		}

		public bool IsConsoleOpenLocal => localConsolePlayer != null;

		public bool IsTransitionMaskActive
		{
			get
			{
				VanDeparturePhase phase = Phase;
				return phase == VanDeparturePhase.ClosingDoors || phase == VanDeparturePhase.LoadingNextJob || phase == VanDeparturePhase.ArrivedClosed || phase == VanDeparturePhase.OpeningDoors;
			}
		}

		private bool IsActualVanTravelActive
		{
			get
			{
				VanDeparturePhase phase = Phase;
				return phase == VanDeparturePhase.ClosingDoors || phase == VanDeparturePhase.LoadingNextJob;
			}
		}

		public bool IsReadyToDepart => Phase == VanDeparturePhase.ReadyToDepart;

		public bool IsCrewLobbyClosed => Phase == VanDeparturePhase.ParkedClosed;

		public bool IsFinalJob
		{
			get
			{
				if (levelRuntime != null && levelRuntime.Campaign != null)
				{
					return levelRuntime.LevelIndex >= levelRuntime.Campaign.LevelCount - 1;
				}
				return false;
			}
		}

		public string LastLocalFailure => lastLocalFailure;

		public IReadOnlyList<CampaignVanShopProduct> Products => products;

		public int CompletionReward => completionReward;

		public int MaximumRoundPropValue => CalculateRoundPropValue(useStartingValue: true);

		public int RemainingRoundPropValue => CalculateRoundPropValue(useStartingValue: false);

		public int CompletionPayout
		{
			get
			{
				if (runState != null && levelRuntime != null && runState.TryGetRecordedCompletionValue(levelRuntime.LevelIndex, out var preservedPropValue, out var maximumPropValue) && maximumPropValue > 0)
				{
					return Mathf.Max(0, preservedPropValue);
				}
				return RemainingRoundPropValue;
			}
		}

		public int MinimumJobBudget => minimumJobBudget;

		public VanOrderPhase OrderPhase => networkOrderPhase.Value;

		public bool HasPendingOrder => OrderPhase != VanOrderPhase.Idle;

		public bool IsRoundSupplyPending
		{
			get
			{
				if (!IsNeedleSearchMode)
				{
					if (networkRoundSupplyDelivered.Value)
					{
						return networkRoundSupplyFlybyAt.Value > 0.0;
					}
					return true;
				}
				return false;
			}
		}

		public bool IsRoundSupplyFlybyActive
		{
			get
			{
				if (!IsNeedleSearchMode && !IsSupplyPlaneWeatherBlocked && networkRoundSupplyFlybyAt.Value > 0.0)
				{
					return GetServerTime() <= networkRoundSupplyFlybyAt.Value + 18.0;
				}
				return false;
			}
		}

		public bool OrderHasAirdrop => networkOrderHasAirdrop.Value;

		public Vector3? OutdoorDeliveryOriginWorld
		{
			get
			{
				if (!(outdoorDeliveryOrigin != null))
				{
					return null;
				}
				return outdoorDeliveryOrigin.position;
			}
		}

		public int OrderItemCount => Mathf.Max(0, networkOrderItemCount.Value);

		public int OrderTotal => Mathf.Max(0, networkOrderTotal.Value);

		public int CartItemCount => CalculateCartItemCount();

		public int CartTotal => CalculateCartTotal();

		public double OrderSecondsRemaining
		{
			get
			{
				if (OrderPhase != VanOrderPhase.AwaitingFlyby)
				{
					return 0.0;
				}
				return Math.Max(0.0, networkOrderReadyAt.Value - GetServerTime());
			}
		}

		public bool IsDeveloperPreviewActive => runState?.IsDeveloperPreviewActive ?? false;

		public bool CanLocalEditCart
		{
			get
			{
				if (IsConsoleOpenLocal)
				{
					return !IsTransitionMaskActive;
				}
				return false;
			}
		}

		public bool CanLocalSubmitOrder
		{
			get
			{
				if (IsConsoleOpenLocal && ((!HasPendingOrder && !IsRoundSupplyPending) || !CartRequestsPlaneDelivery()) && CartItemCount > 0)
				{
					if (!IsDeveloperPreviewActive)
					{
						return CartTotal <= CrewBank;
					}
					return true;
				}
				return false;
			}
		}

		public bool CanLocalPullLeverOpen => Phase == VanDeparturePhase.ParkedClosed;

		public bool CanLocalPullLeverClose
		{
			get
			{
				if (!HasPendingOrder && !IsRoundSupplyPending)
				{
					if (Phase != VanDeparturePhase.ReadyToDepart)
					{
						if (IsDeveloperPreviewActive && IsDevelopmentMapSwitchEnabled)
						{
							return !IsTransitionMaskActive;
						}
						return false;
					}
					return true;
				}
				return false;
			}
		}

		public double SecondsSinceRunFailure
		{
			get
			{
				if (!(networkRunFailedAt.Value > 0.0))
				{
					return double.MaxValue;
				}
				return GetServerTime() - networkRunFailedAt.Value;
			}
		}

		public bool IsNeedlePartyWipePending => networkNeedlePartyWipePending.Value;

		public Transform ConsoleOutlineRoot
		{
			get
			{
				if (consoleCollider == null)
				{
					return null;
				}
				VanFixtureOutlineTarget componentInParent = consoleCollider.GetComponentInParent<VanFixtureOutlineTarget>();
				if (!(componentInParent != null))
				{
					return consoleCollider.transform;
				}
				return componentInParent.transform;
			}
		}

		internal bool HasRewardFlybyRouteServer
		{
			get
			{
				if (planeFlybyStart != null && planeFlybyEnd != null)
				{
					return planeVisual != null;
				}
				return false;
			}
		}

		internal int ActiveRewardBagCountServer
		{
			get
			{
				if (!base.IsServer)
				{
					return 0;
				}
				if (networkRewardFlybyAt.Value > 0.0 && serverRewardBagCount > 0)
				{
					return serverRewardBagCount;
				}
				return Mathf.Clamp((!(base.NetworkManager != null) || !base.NetworkManager.IsListening) ? 1 : GameNetworkSession.CountPlayableClients(base.NetworkManager), 1, Mathf.Max(1, rewardBags.Length));
			}
		}

		private bool IsSupplyPlaneWeatherBlocked
		{
			get
			{
				WeatherHazardDirector active = WeatherHazardDirector.Active;
				if (!(active != null) || (!active.CombinedStormWarningActive && !active.CombinedStormActive))
				{
					return TornadoAgent.ActiveTornado != null;
				}
				return true;
			}
		}

		private static bool IsDevelopmentMapSwitchEnabled => false;

		public event Action<string> AdminCommandCompleted;

		public event Action Changed;

		public event Action ConsoleOpened;

		public event Action ConsoleClosed;

		public event Action<string> LocalRequestFailed;

		private void InitializeAdminCommands()
		{
			NetworkVariable<float> networkVariable = networkAdminExplosionMultiplier;
			networkVariable.OnValueChanged = (NetworkVariable<float>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<float>.OnValueChangedDelegate(ApplyAdminExplosionMultiplier));
			if (base.IsServer)
			{
				networkAdminExplosionMultiplier.Value = ExplosiveFindItemBase.AdminExplosionSizeMultiplier;
			}
			ApplyAdminExplosionMultiplier(1f, networkAdminExplosionMultiplier.Value);
		}

		private void ApplyAdminExplosionMultiplier(float previous, float current)
		{
			ExplosiveFindItemBase.AdminExplosionSizeMultiplier = current;
		}

		public bool RequestAdminCommand(AdminCommand command, int argument = 0, float value = 0f, float secondary = 0f)
		{
			if (!base.IsSpawned || !DeveloperAccessPolicy.AreDeveloperSettingsAvailable || !AdminCommandRules.IsValid(command, argument, value, secondary))
			{
				return false;
			}
			ExecuteAdminCommandServerRpc(command, argument, value, secondary);
			return true;
		}

		[ServerRpc(RequireOwnership = false)]
		private void ExecuteAdminCommandServerRpc(AdminCommand command, int argument, float value, float secondary, ServerRpcParams rpc = default(ServerRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendServerRpc(1261902554u, rpc, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in command, default(FastBufferWriter.ForEnums));
				BytePacker.WriteValueBitPacked(bufferWriter, argument);
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in secondary, default(FastBufferWriter.ForPrimitives));
				__endSendServerRpc(ref bufferWriter, 1261902554u, rpc, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ulong senderClientId = rpc.Receive.SenderClientId;
				string feedback = ExecuteAdminCommandServer(senderClientId, command, argument, value, secondary);
				AdminCommandResultClientRpc(feedback, Target(senderClientId));
			}
		}

		private string ExecuteAdminCommandServer(ulong sender, AdminCommand command, int argument, float value, float secondary)
		{
			if (!base.IsServer || !DeveloperAccessPolicy.IsAuthorizedNetworkClient(base.NetworkManager, sender))
			{
				return "Admin access denied.";
			}
			if (!AdminCommandRules.IsValid(command, argument, value, secondary))
			{
				return "Invalid admin command.";
			}
			if (DemoReleasePolicy.IsThankYouVisible)
			{
				return "The demo has ended.";
			}
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			if (command != AdminCommand.SetInvisible && command != AdminCommand.SetVisibleTo)
			{
				activeServerDirector?.MarkLeaderboardTaintedServer("admin_" + command);
			}
			WeatherHazardDirector active = WeatherHazardDirector.Active;
			bool flag;
			switch (command)
			{
			case AdminCommand.SpawnAsPlayer:
				flag = base.NetworkManager.GetComponent<GameNetworkSession>()?.TrySpawnSpectatorPlayerServer(sender) ?? false;
				break;
			case AdminCommand.SetInvisible:
			case AdminCommand.SetFlight:
			{
				if (!base.NetworkManager.ConnectedClients.TryGetValue(sender, out var value6) || value6.PlayerObject == null)
				{
					return "The command is unavailable right now.";
				}
				PhysicsPlayerController component3 = value6.PlayerObject.GetComponent<PhysicsPlayerController>();
				flag = component3 != null && component3.SetAdminPlayerControlServer(command == AdminCommand.SetFlight, argument == 1);
				break;
			}
			case AdminCommand.SetGhost:
			{
				if (!base.NetworkManager.ConnectedClients.TryGetValue(sender, out var value2) || value2.PlayerObject == null)
				{
					return "The command is unavailable right now.";
				}
				PhysicsPlayerController component = value2.PlayerObject.GetComponent<PhysicsPlayerController>();
				if (component == null)
				{
					return "The command is unavailable right now.";
				}
				if (argument == 1 && !component.IsAdminFlying)
				{
					return "Ghost mode only works while flying. Turn on Fly first.";
				}
				flag = component.SetAdminGhostServer(argument == 1);
				break;
			}
			case AdminCommand.SetVisibleTo:
			{
				if (!base.NetworkManager.ConnectedClients.TryGetValue(sender, out var value5) || value5.PlayerObject == null)
				{
					return "The command is unavailable right now.";
				}
				PhysicsPlayerController component2 = value5.PlayerObject.GetComponent<PhysicsPlayerController>();
				flag = component2 != null && component2.SetAdminVisibilityServer(argument != -2, (ulong)((argument < 0) ? (-1) : argument));
				break;
			}
			case AdminCommand.GiveCash:
				if (!DevAddFundsServer(argument))
				{
					return "Crew cash is available after the run loads.";
				}
				return $"Gave the crew ${EconomyDisplay.Money(argument)}.";
			case AdminCommand.HealCrew:
			{
				PlayerVitals[] array = UnityEngine.Object.FindObjectsByType<PlayerVitals>(FindObjectsSortMode.None);
				foreach (PlayerVitals playerVitals in array)
				{
					if (playerVitals.IsSpawned)
					{
						if (playerVitals.IsDowned)
						{
							playerVitals.ReviveServer(playerVitals.EffectiveMaxHealth);
						}
						else
						{
							playerVitals.HealServer(playerVitals.EffectiveMaxHealth);
						}
					}
				}
				return "Crew healed.";
			}
			case AdminCommand.ResetLevel:
			case AdminCommand.SwitchBiome:
				flag = TryStartLevelReset(command == AdminCommand.SwitchBiome, showGiftWarning: false);
				break;
			case AdminCommand.Weather:
				flag = active != null && active.SetDebugWeatherScenarioServer((WeatherHazardDirector.DebugWeatherScenario)argument, value);
				break;
			case AdminCommand.WindPower:
				flag = active != null && active.SetWindDebugOverrideServer(WeatherHazardDirector.DebugWindMode.ForcedOn, value);
				break;
			case AdminCommand.Clock:
			{
				NetworkLevelTimer networkLevelTimer = UnityEngine.Object.FindFirstObjectByType<NetworkLevelTimer>();
				flag = networkLevelTimer != null && networkLevelTimer.SetSharedClockTuningServer(value, secondary);
				break;
			}
			case AdminCommand.SpawnHay:
			case AdminCommand.SpawnBuriedFind:
			case AdminCommand.SpawnClawPrize:
			{
				if (activeServerDirector == null)
				{
					return "Start a run to use admin controls.";
				}
				if (!base.NetworkManager.ConnectedClients.TryGetValue(sender, out var value4) || value4.PlayerObject == null)
				{
					return "Enter player mode to spawn items.";
				}
				string failure4;
				if (command switch
				{
					AdminCommand.SpawnHay => activeServerDirector.DevSpawnHayPieceServer((HayRarity)argument, sender, out failure4) ? 1 : 0, 
					AdminCommand.SpawnClawPrize => ((argument < 4) ? activeServerDirector.DevSpawnClawPrizeServer((ClawPrizeRarity)argument, sender, out failure4) : activeServerDirector.DevSpawnClawCashPrizeServer((ClawPrizeRarity)(argument - 4), sender, out failure4)) ? 1 : 0, 
					_ => activeServerDirector.DevSpawnBuriedFindServer((BuriedFindType)argument, sender, out failure4) ? 1 : 0, 
				} == 0)
				{
					return failure4;
				}
				return "Spawned in front of you.";
			}
			case AdminCommand.SpawnNeedle:
			{
				if (activeServerDirector == null)
				{
					return "Start a run to use admin controls.";
				}
				if (!activeServerDirector.DevSpawnNeedleServer(sender, out var failure2))
				{
					return failure2;
				}
				return "Admin command applied.";
			}
			case AdminCommand.SpawnObject:
			{
				if (activeServerDirector == null)
				{
					return "Start a run to use admin controls.";
				}
				if (!base.NetworkManager.ConnectedClients.TryGetValue(sender, out var value3) || value3.PlayerObject == null)
				{
					return "Enter player mode to spawn items.";
				}
				if (!activeServerDirector.DevSpawnObjectServer(argument, sender, out var failure3))
				{
					return failure3;
				}
				return "Spawned " + AdminSpawnCatalog.Label(argument) + " in front of you.";
			}
			case AdminCommand.SpawnNeedleKind:
			{
				if (activeServerDirector == null)
				{
					return "Start a run to use admin controls.";
				}
				if (!base.NetworkManager.ConnectedClients.TryGetValue(sender, out var value7) || value7.PlayerObject == null)
				{
					return "Enter player mode to spawn items.";
				}
				if (!activeServerDirector.DevSpawnNeedleKindServer(argument, sender, out var failure5))
				{
					return failure5;
				}
				return "Spawned a " + AdminNeedleBoardPolicy.NeedleLabel(argument) + " in front of you.";
			}
			case AdminCommand.NeedleBoard:
			{
				if (activeServerDirector == null)
				{
					return "Start a run to use admin controls.";
				}
				activeServerDirector.DevNeedleBoardServer(argument, out var feedback2);
				return feedback2;
			}
			case AdminCommand.MaxCraneLines:
			{
				if (activeServerDirector == null)
				{
					return "Start a run to use admin controls.";
				}
				activeServerDirector.DevMaxCraneLinesServer(out var feedback);
				return feedback;
			}
			case AdminCommand.UnlockAll:
				if (activeServerDirector == null)
				{
					return "Start a run to use admin controls.";
				}
				activeServerDirector.SetDevUnlockAllServer(argument == 1);
				if (argument != 1)
				{
					return "Shop unlocks follow progress again.";
				}
				return "Every shop item and upgrade is unlocked.";
			case AdminCommand.RestartTutorial:
			{
				if (activeServerDirector == null)
				{
					return "Start a run to use admin controls.";
				}
				if (!activeServerDirector.DevRestartTutorialServer(sender, out var failure))
				{
					return failure;
				}
				return "Tutorial restarted. The guide paper is in your hotbar.";
			}
			case AdminCommand.ExplosionSize:
				networkAdminExplosionMultiplier.Value = value;
				ApplyAdminExplosionMultiplier(value, value);
				flag = true;
				break;
			default:
				return "Invalid admin command.";
			}
			if (!flag)
			{
				return "The command is unavailable right now.";
			}
			return "Admin command applied.";
		}

		[ClientRpc]
		private void AdminCommandResultClientRpc(string feedback, ClientRpcParams targets = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(3919449322u, targets, RpcDelivery.Reliable);
				bool value = feedback != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(feedback);
				}
				__endSendClientRpc(ref bufferWriter, 3919449322u, targets, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				AdminCommandCompleted?.Invoke(feedback);
			}
		}

		internal bool TryOpenDoorsForDedicatedServer()
		{
			if (!RoyaleSession.IsDedicatedServer || !CanOpenDoorsFromLeverServer())
			{
				return false;
			}
			StartCoroutine(OpenDoorsFromLeverServer());
			return true;
		}

		public bool DevAddFundsServer(int amount)
		{
			if (!base.IsServer || amount <= 0)
			{
				return false;
			}
			ResolveNeedleSearchReferences();
			if (needleSearchDirector != null)
			{
				return needleSearchDirector.DevAddCrewCashServer(amount);
			}
			if (runState != null)
			{
				if (!runState.TryCreditMoney(amount))
				{
					return false;
				}
				networkCrewBank.Value = Mathf.Max(0, runState.Money);
				return true;
			}
			networkCrewBank.Value = (int)Math.Min(2147483647L, (long)Mathf.Max(0, networkCrewBank.Value) + (long)amount);
			return true;
		}

		private void Reset()
		{
			levelRuntime = GetComponentInParent<CampaignLevelRuntime>();
			levelTimer = GetComponentInParent<NetworkLevelTimer>();
			levelCoordinator = GetComponentInParent<NetworkLevelCoordinator>();
		}

		private void Awake()
		{
			if (gameObject.name != "Farm arrival services") VanUnderbodyCollisionBlocker.Ensure(base.transform);
			Normalize();
			ResolveReferences();
			ApplyDoorPose(0f);
		}

		private void OnValidate()
		{
			maximumInteractionDistance = Mathf.Max(0.5f, maximumInteractionDistance);
			doorAnimationSeconds = Mathf.Max(0.05f, doorAnimationSeconds);
			transitionTimeoutSeconds = Mathf.Max(2f, transitionTimeoutSeconds);
			completionReward = Mathf.Max(0, completionReward);
			minimumJobBudget = Mathf.Max(0, minimumJobBudget);
			minimumOrderDelaySeconds = Mathf.Max(1f, minimumOrderDelaySeconds);
			maximumOrderDelaySeconds = Mathf.Max(minimumOrderDelaySeconds, maximumOrderDelaySeconds);
			Normalize();
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			InitializeAdminCommands();
			Active = this;
			NetworkVariable<VanDeparturePhase> networkVariable = networkPhase;
			networkVariable.OnValueChanged = (NetworkVariable<VanDeparturePhase>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<VanDeparturePhase>.OnValueChangedDelegate(HandlePhaseChanged));
			NetworkVariable<int> networkVariable2 = networkCrewBank;
			networkVariable2.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Combine(networkVariable2.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleBankChanged));
			NetworkVariable<ulong> networkVariable3 = networkPurchasedMask;
			networkVariable3.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Combine(networkVariable3.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(HandlePurchasedMaskChanged));
			NetworkVariable<ulong> networkVariable4 = networkPersistentOwnedProductMask;
			networkVariable4.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Combine(networkVariable4.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(HandlePurchasedMaskChanged));
			NetworkVariable<int> networkVariable5 = networkPendingLevel;
			networkVariable5.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Combine(networkVariable5.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandlePendingLevelChanged));
			NetworkVariable<double> networkVariable6 = networkPhaseStartedAt;
			networkVariable6.OnValueChanged = (NetworkVariable<double>.OnValueChangedDelegate)Delegate.Combine(networkVariable6.OnValueChanged, new NetworkVariable<double>.OnValueChangedDelegate(HandlePhaseTimeChanged));
			NetworkVariable<int> networkVariable7 = networkPlayersAboard;
			networkVariable7.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Combine(networkVariable7.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleBoardingCountChanged));
			NetworkVariable<int> networkVariable8 = networkConnectedPlayers;
			networkVariable8.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Combine(networkVariable8.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleBoardingCountChanged));
			NetworkVariable<VanOrderPhase> networkVariable9 = networkOrderPhase;
			networkVariable9.OnValueChanged = (NetworkVariable<VanOrderPhase>.OnValueChangedDelegate)Delegate.Combine(networkVariable9.OnValueChanged, new NetworkVariable<VanOrderPhase>.OnValueChangedDelegate(HandleOrderPhaseChanged));
			NetworkVariable<double> networkVariable10 = networkOrderReadyAt;
			networkVariable10.OnValueChanged = (NetworkVariable<double>.OnValueChangedDelegate)Delegate.Combine(networkVariable10.OnValueChanged, new NetworkVariable<double>.OnValueChangedDelegate(HandleOrderTimeChanged));
			NetworkVariable<int> networkVariable11 = networkOrderItemCount;
			networkVariable11.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Combine(networkVariable11.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleOrderSummaryChanged));
			NetworkVariable<int> networkVariable12 = networkOrderTotal;
			networkVariable12.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Combine(networkVariable12.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleOrderSummaryChanged));
			NetworkVariable<bool> networkVariable13 = networkOrderHasAirdrop;
			networkVariable13.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable13.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleOrderAirdropChanged));
			NetworkVariable<bool> networkVariable14 = networkNeedlePartyWipePending;
			networkVariable14.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable14.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleNeedlePartyWipePendingChanged));
			networkCartQuantities.OnListChanged += HandleCartChanged;
			networkOwnedQuantities.OnListChanged += HandleOwnedChanged;
			ResolveReferences();
			if (needleSearchDirector != null)
			{
				needleSearchDirector.StateChanged += HandleNeedleSearchStateChanged;
			}
			if (base.IsServer && base.NetworkManager != null)
			{
				base.NetworkManager.OnClientDisconnectCallback += HandleClientDisconnectedServer;
			}
			if (base.IsServer)
			{
				networkPurchasedMask.Value = 0uL;
				networkPendingLevel.Value = -1;
				networkOrderPhase.Value = VanOrderPhase.Idle;
				networkOrderReadyAt.Value = 0.0;
				networkOrderItemCount.Value = 0;
				networkOrderTotal.Value = 0;
				networkOrderHasAirdrop.Value = false;
				networkNeedlePartyWipePending.Value = false;
				serverNeedlePartyRespawnCommitRunning = false;
				networkRoundSupplyFlybyAt.Value = 0.0;
				networkRoundSupplyDelivered.Value = IsNeedleSearchMode;
				networkRewardFlybyAt.Value = 0.0;
				networkCartQuantities.Clear();
				networkOwnedQuantities.Clear();
				for (int i = 0; i < products.Length; i++)
				{
					networkCartQuantities.Add(0);
					networkOwnedQuantities.Add((runState != null) ? Mathf.Max(0, runState.GetPersistentStockCount(GetPurchaseKey(products[i]))) : 0);
				}
				networkCrewBank.Value = ((runState != null) ? Mathf.Max(0, runState.Money) : 0);
				SetPhaseServer(VanDeparturePhase.ArrivedClosed);
				if (levelTimer != null)
				{
					levelTimer.Changed += HandleAuthoritativeLevelChanged;
				}
				if (levelCoordinator != null)
				{
					levelCoordinator.Changed += HandleAuthoritativeLevelChanged;
				}
				if (runState != null)
				{
					runState.ProgressChanged += HandleRunStateChanged;
				}
				StartCoroutine(FinishArrivalServer());
			}
			ApplyPresentation();
			ApplyOrderPresentation();
			ApplyLocalTravelInputLock();
			orderAudioArmed = true;
			Changed?.Invoke();
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<float> networkVariable = networkAdminExplosionMultiplier;
			networkVariable.OnValueChanged = (NetworkVariable<float>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<float>.OnValueChangedDelegate(ApplyAdminExplosionMultiplier));
			orderAudioArmed = false;
			StopPlaneEngineImmediate();
			serverRoundSupplyRoutine = null;
			serverRoundSupplyRoutineRunning = false;
			if (base.IsServer && base.NetworkManager != null)
			{
				base.NetworkManager.OnClientDisconnectCallback -= HandleClientDisconnectedServer;
			}
			CloseLocalConsole();
			NetworkVariable<VanDeparturePhase> networkVariable2 = networkPhase;
			networkVariable2.OnValueChanged = (NetworkVariable<VanDeparturePhase>.OnValueChangedDelegate)Delegate.Remove(networkVariable2.OnValueChanged, new NetworkVariable<VanDeparturePhase>.OnValueChangedDelegate(HandlePhaseChanged));
			NetworkVariable<int> networkVariable3 = networkCrewBank;
			networkVariable3.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Remove(networkVariable3.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleBankChanged));
			NetworkVariable<ulong> networkVariable4 = networkPurchasedMask;
			networkVariable4.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Remove(networkVariable4.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(HandlePurchasedMaskChanged));
			NetworkVariable<ulong> networkVariable5 = networkPersistentOwnedProductMask;
			networkVariable5.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Remove(networkVariable5.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(HandlePurchasedMaskChanged));
			NetworkVariable<int> networkVariable6 = networkPendingLevel;
			networkVariable6.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Remove(networkVariable6.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandlePendingLevelChanged));
			NetworkVariable<double> networkVariable7 = networkPhaseStartedAt;
			networkVariable7.OnValueChanged = (NetworkVariable<double>.OnValueChangedDelegate)Delegate.Remove(networkVariable7.OnValueChanged, new NetworkVariable<double>.OnValueChangedDelegate(HandlePhaseTimeChanged));
			NetworkVariable<int> networkVariable8 = networkPlayersAboard;
			networkVariable8.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Remove(networkVariable8.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleBoardingCountChanged));
			NetworkVariable<int> networkVariable9 = networkConnectedPlayers;
			networkVariable9.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Remove(networkVariable9.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleBoardingCountChanged));
			NetworkVariable<VanOrderPhase> networkVariable10 = networkOrderPhase;
			networkVariable10.OnValueChanged = (NetworkVariable<VanOrderPhase>.OnValueChangedDelegate)Delegate.Remove(networkVariable10.OnValueChanged, new NetworkVariable<VanOrderPhase>.OnValueChangedDelegate(HandleOrderPhaseChanged));
			NetworkVariable<double> networkVariable11 = networkOrderReadyAt;
			networkVariable11.OnValueChanged = (NetworkVariable<double>.OnValueChangedDelegate)Delegate.Remove(networkVariable11.OnValueChanged, new NetworkVariable<double>.OnValueChangedDelegate(HandleOrderTimeChanged));
			NetworkVariable<int> networkVariable12 = networkOrderItemCount;
			networkVariable12.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Remove(networkVariable12.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleOrderSummaryChanged));
			NetworkVariable<int> networkVariable13 = networkOrderTotal;
			networkVariable13.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Remove(networkVariable13.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleOrderSummaryChanged));
			NetworkVariable<bool> networkVariable14 = networkOrderHasAirdrop;
			networkVariable14.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable14.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleOrderAirdropChanged));
			NetworkVariable<bool> networkVariable15 = networkNeedlePartyWipePending;
			networkVariable15.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable15.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleNeedlePartyWipePendingChanged));
			networkCartQuantities.OnListChanged -= HandleCartChanged;
			networkOwnedQuantities.OnListChanged -= HandleOwnedChanged;
			if (needleSearchDirector != null)
			{
				needleSearchDirector.StateChanged -= HandleNeedleSearchStateChanged;
			}
			if (base.IsServer)
			{
				if (levelTimer != null)
				{
					levelTimer.Changed -= HandleAuthoritativeLevelChanged;
				}
				if (levelCoordinator != null)
				{
					levelCoordinator.Changed -= HandleAuthoritativeLevelChanged;
				}
				if (runState != null)
				{
					runState.ProgressChanged -= HandleRunStateChanged;
				}
			}
			if (Active == this)
			{
				Active = null;
			}
			base.OnNetworkDespawn();
		}

		private void HandleClientDisconnectedServer(ulong clientId)
		{
			lastServerRequestSequence.Remove(clientId);
		}

		private void Update()
		{
			if (base.IsServer)
			{
				UpdatePlaneWeatherPauseServer();
			}
			if (returnDoorOpening > 0f && Time.unscaledTime >= returnDoorCloseAt)
				returnDoorOpening = Mathf.MoveTowards(returnDoorOpening, 0f, Time.unscaledDeltaTime * 2.5f);
			ApplyPresentation();
			ApplyOrderPresentation();
			ApplyLocalTravelInputLock();
			if (IsConsoleOpenLocal && (IsActualVanTravelActive || localConsolePlayer == null || !localConsolePlayer.IsOwner))
			{
				CloseLocalConsole();
			}
			if (base.IsServer && Phase == VanDeparturePhase.LoadingNextJob && base.NetworkManager != null && base.NetworkManager.ServerTime.Time - networkPhaseStartedAt.Value > (double)transitionTimeoutSeconds)
			{
				RollbackDepartureServer("The next job did not synchronize in time.");
			}
			if (base.IsServer && Time.unscaledTime >= nextBoardingAuditTime)
			{
				nextBoardingAuditTime = Time.unscaledTime + 0.15f;
				RefreshBoardingCountsServer();
			}
			if (base.IsServer && OrderPhase == VanOrderPhase.AwaitingFlyby && !IsSupplyPlaneWeatherBlocked && GetServerTime() >= networkOrderReadyAt.Value && !serverDeliveryRoutineRunning)
			{
				serverDeliveryRoutine = StartCoroutine(DeliverCurrentOrderServer());
			}
			if (base.IsServer && Phase == VanDeparturePhase.ParkedLocked && IsAuthoritativelyComplete() && Time.unscaledTime >= nextPersistenceRetryTime)
			{
				nextPersistenceRetryTime = Time.unscaledTime + 1f;
				if (TryPrepareCompletedJobServer())
				{
					SetPhaseServer(VanDeparturePhase.ReadyToDepart);
				}
			}
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			if (base.IsServer && IsNeedleSearchMode && activeServerDirector != null && !activeServerDirector.IsImpossible && !activeServerDirector.RescueActive && CompetitiveRace.Active == null && Time.unscaledTime >= nextWipeCheckTime)
			{
				nextWipeCheckTime = Time.unscaledTime + 0.75f;
				activeServerDirector.UpdateCrewWipeServer(IsEveryPlayerDownedServer());
			}
			if (!base.IsServer || serverWipeSequenceRunning)
			{
				return;
			}
			HaystackDirector activeServerDirector2 = HaystackDirector.ActiveServerDirector;
			if ((object)activeServerDirector2 != null && activeServerDirector2.RescueActive)
			{
				return;
			}
			HaystackDirector activeServerDirector3 = HaystackDirector.ActiveServerDirector;
			if (((object)activeServerDirector3 != null && activeServerDirector3.IsFreePlay) || !(CompetitiveRace.Active == null))
			{
				return;
			}
			if (IsNeedleSearchMode)
			{
				HaystackDirector activeServerDirector4 = HaystackDirector.ActiveServerDirector;
				if ((object)activeServerDirector4 == null || !activeServerDirector4.IsImpossible)
				{
					return;
				}
			}
			if ((Phase != VanDeparturePhase.ParkedLocked && Phase != VanDeparturePhase.ReadyToDepart && (!IsNeedleSearchMode || !(HaystackDirector.ActiveServerDirector != null) || !HaystackDirector.ActiveServerDirector.DailyQuota.IsFinalStorm)) || !(Time.unscaledTime >= nextWipeCheckTime))
			{
				return;
			}
			nextWipeCheckTime = Time.unscaledTime + 0.75f;
			if (IsEveryPlayerDownedServer())
			{
				if (IsNeedleSearchMode)
				{
					BeginNeedlePartyWipePendingServer();
				}
				else
				{
					StartCoroutine(RunFailedSequenceServer());
				}
			}
		}

		private bool IsEveryPlayerDownedServer()
		{
			PlayerVitals[] array = UnityEngine.Object.FindObjectsByType<PlayerVitals>(FindObjectsSortMode.None);
			int num = 0;
			bool flag = false;
			bool flag2 = true;
			foreach (PlayerVitals playerVitals in array)
			{
				if (!(playerVitals == null) && playerVitals.IsSpawned)
				{
					PhysicsPlayerController component = playerVitals.GetComponent<PhysicsPlayerController>();
					if (!(component != null) || !component.IsDeveloperSpectator)
					{
						num++;
						bool eliminated = !playerVitals.AwaitingGiftBlastRevive && (playerVitals.IsDowned || playerVitals.IsDead);
                        flag |= eliminated;
                        flag2 &= eliminated;
					}
				}
			}
			if (num > 0)
			{
				HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
				if ((object)activeServerDirector == null || !activeServerDirector.IsImpossible)
				{
					return flag2;
				}
				return flag;
			}
			return false;
		}

		private void BeginNeedlePartyWipePendingServer()
		{
			if (!base.IsServer || !IsNeedleSearchMode || serverWipeSequenceRunning)
			{
				return;
			}
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			if (((object)activeServerDirector == null || !activeServerDirector.IsFreePlay) && !(CompetitiveRace.Active != null) && !networkNeedlePartyWipePending.Value)
			{
				serverWipeSequenceRunning = true;
				serverNeedlePartyRespawnCommitRunning = false;
				networkNeedlePartyWipePending.Value = true;
				CloseConsoleClientRpc();
				HaystackDirector activeServerDirector2 = HaystackDirector.ActiveServerDirector;
				if ((object)activeServerDirector2 != null && activeServerDirector2.IsImpossible)
				{
					serverNeedlePartyRespawnCommitRunning = true;
					StartCoroutine(NeedlePartyRespawnSequenceServer());
				}
				else if (HaystackDirector.ActiveServerDirector != null && HaystackDirector.ActiveServerDirector.DailyQuota.IsFinalStorm)
				{
					StartCoroutine(CommitFinalTornadoResetServer());
				}
			}
		}

		public void CancelWipeForRescueServer()
		{
			if (base.IsServer)
			{
				HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
				if ((object)activeServerDirector != null && activeServerDirector.RescueActive)
				{
					networkNeedlePartyWipePending.Value = false;
					serverWipeSequenceRunning = false;
					serverNeedlePartyRespawnCommitRunning = false;
				}
			}
		}

		private IEnumerator CommitFinalTornadoResetServer()
		{
			yield return new WaitForSecondsRealtime(4f);
			if (base.IsServer && IsNeedlePartyWipePending && !serverNeedlePartyRespawnCommitRunning)
			{
				serverNeedlePartyRespawnCommitRunning = true;
				yield return NeedlePartyRespawnSequenceServer();
			}
		}

		public bool TryRequestNeedlePartyRespawnOwner()
		{
			if (!base.IsSpawned || !IsNeedlePartyWipePending)
			{
				return false;
			}
			RequestNeedlePartyRespawnServerRpc();
			return true;
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestNeedlePartyRespawnServerRpc(RpcParams rpcParams = default(RpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcParams rpcParams2 = rpcParams;
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Everyone
				};
				FastBufferWriter bufferWriter = __beginSendRpc(930827108u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 930827108u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ulong senderClientId = rpcParams.Receive.SenderClientId;
				bool requesterValid = ValidateNeedlePartyRespawnRequesterServer(senderClientId);
				if (CanAcceptNeedlePartyRespawnRequest(IsNeedleSearchMode, networkNeedlePartyWipePending.Value, serverNeedlePartyRespawnCommitRunning, requesterValid))
				{
					serverNeedlePartyRespawnCommitRunning = true;
					StartCoroutine(NeedlePartyRespawnSequenceServer());
				}
			}
		}

		internal static bool CanAcceptNeedlePartyRespawnRequest(bool needleSearchMode, bool pending, bool alreadyAccepted, bool requesterValid)
		{
			return ((needleSearchMode & pending) && !alreadyAccepted) & requesterValid;
		}

		private bool ValidateNeedlePartyRespawnRequesterServer(ulong sender)
		{
			if (!base.IsServer || base.NetworkManager == null || !base.NetworkManager.ConnectedClients.TryGetValue(sender, out var value) || value.PlayerObject == null || !value.PlayerObject.IsSpawned || value.PlayerObject.OwnerClientId != sender || !value.PlayerObject.TryGetComponent<PhysicsPlayerController>(out var component) || !value.PlayerObject.TryGetComponent<PlayerVitals>(out var component2) || !component2.IsSpawned || !component.enabled || component.IsDeveloperSpectator)
			{
				return false;
			}
			return component.gameObject.scene.handle == base.gameObject.scene.handle;
		}

		public bool FailRunFromMissionCargoServer()
		{
			if (!base.IsServer)
			{
				return false;
			}
			if (serverWipeSequenceRunning)
			{
				return true;
			}
			if (serverDevResetRunning || (Phase != VanDeparturePhase.ParkedClosed && Phase != VanDeparturePhase.OpeningDoors && Phase != VanDeparturePhase.ParkedLocked && Phase != VanDeparturePhase.ReadyToDepart))
			{
				return false;
			}
			StartCoroutine(RunFailedSequenceServer());
			return true;
		}

		public bool FailRunFromSoldNeedleServer(string sellerName, int lineIndex)
		{
			if (!base.IsServer)
			{
				return false;
			}
			if (serverWipeSequenceRunning)
			{
				return true;
			}
			if (serverDevResetRunning)
			{
				return false;
			}
			StartCoroutine(NeedleSoldSequenceServer(string.IsNullOrWhiteSpace(sellerName) ? "Someone" : sellerName.Trim(), (byte)Mathf.Clamp(lineIndex, 0, 3)));
			return true;
		}

		public bool FailRunFromPoppedGooseServer(string playerName)
		{
			if (!base.IsServer)
			{
				return false;
			}
			if (serverWipeSequenceRunning)
			{
				return true;
			}
			if (serverDevResetRunning)
			{
				return false;
			}
			StartCoroutine(NeedleSoldSequenceServer(playerName, 0, poppedGoose: true));
			return true;
		}

		private IEnumerator NeedleSoldSequenceServer(string sellerName, byte lineIndex, bool poppedGoose = false)
		{
			serverWipeSequenceRunning = true;
			LockPlayersForTransitionClientRpc(locked: true);
			if (poppedGoose)
			{
				ShowGoosePoppedCinematicClientRpc(sellerName);
			}
			else
			{
				ShowNeedleSoldCinematicClientRpc(sellerName, lineIndex);
			}
			yield return new WaitForSecondsRealtime(6f);
			if (!base.IsServer)
			{
				serverWipeSequenceRunning = false;
				yield break;
			}
			PlayerVitals[] array = UnityEngine.Object.FindObjectsByType<PlayerVitals>(FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				array[i]?.ResetServer();
			}
			CancelPendingOrderServer();
			CancelAutomaticRoundSupplyServer();
			HaystackDirector.ActiveServerDirector?.ResetAfterNeedleSoldServer();
			if (levelTimer != null)
			{
				levelTimer.RestartRunServer();
			}
			ResetPlayersIntoVanServer();
			SetPhaseServer(VanDeparturePhase.ParkedClosed);
			yield return new WaitForSecondsRealtime(2.05f);
			LockPlayersForTransitionClientRpc(locked: false);
			FinishNeedleSoldCinematicClientRpc();
			serverWipeSequenceRunning = false;
		}

		[ClientRpc]
		private void ShowNeedleSoldCinematicClientRpc(string sellerName, byte lineIndex)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				ClientRpcParams clientRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendClientRpc(3869382753u, clientRpcParams, RpcDelivery.Reliable);
				bool value = sellerName != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(sellerName);
				}
				bufferWriter.WriteValueSafe(in lineIndex, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 3869382753u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				NeedleLossCinematic.Show(sellerName, lineIndex);
			}
		}

		[ClientRpc]
		private void ShowGoosePoppedCinematicClientRpc(string playerName)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				ClientRpcParams clientRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendClientRpc(33496506u, clientRpcParams, RpcDelivery.Reliable);
				bool value = playerName != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(playerName);
				}
				__endSendClientRpc(ref bufferWriter, 33496506u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				NeedleLossCinematic.ShowPoppedGoose(playerName);
			}
		}

		[ClientRpc]
		private void FinishNeedleSoldCinematicClientRpc()
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				ClientRpcParams clientRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendClientRpc(2485291211u, clientRpcParams, RpcDelivery.Reliable);
				__endSendClientRpc(ref bufferWriter, 2485291211u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				NeedleLossCinematic.ForceHide();
			}
		}

		private IEnumerator RunFailedSequenceServer()
		{
			serverWipeSequenceRunning = true;
			LockPlayersForTransitionClientRpc(locked: true);
			yield return new WaitForSecondsRealtime(2f);
			networkRunFailedAt.Value = GetServerTime();
			yield return new WaitForSecondsRealtime(9f);
			if (!base.IsServer)
			{
				serverWipeSequenceRunning = false;
				yield break;
			}
			PlayerVitals[] array = UnityEngine.Object.FindObjectsByType<PlayerVitals>(FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				array[i]?.ResetServer();
			}
			CancelPendingOrderServer();
			CancelAutomaticRoundSupplyServer();
			yield return SwapWorldInPlaceServer(Guid.NewGuid().GetHashCode(), hardResetRun: true);
			LockPlayersForTransitionClientRpc(locked: false);
			networkRunFailedAt.Value = 0.0;
			serverWipeSequenceRunning = false;
		}

		private IEnumerator NeedlePartyRespawnSequenceServer()
		{
			if (!base.IsServer || !networkNeedlePartyWipePending.Value)
			{
				serverNeedlePartyRespawnCommitRunning = false;
				serverWipeSequenceRunning = false;
				yield break;
			}
			LockPlayersForTransitionClientRpc(locked: true);
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			if (activeServerDirector != null && activeServerDirector.IsImpossible)
			{
				CancelPendingOrderServer();
				CancelAutomaticRoundSupplyServer();
				yield return SwapWorldInPlaceServer(Guid.NewGuid().GetHashCode(), hardResetRun: true, preserveCrewProgress: false);
				if (!lastWorldSwapSucceeded)
				{
					LockPlayersForTransitionClientRpc(locked: false);
					serverNeedlePartyRespawnCommitRunning = false;
					serverWipeSequenceRunning = false;
					yield break;
				}
				PlayerVitals[] array = UnityEngine.Object.FindObjectsByType<PlayerVitals>(FindObjectsSortMode.None);
				for (int i = 0; i < array.Length; i++)
				{
					array[i]?.ResetServer();
				}
				networkNeedlePartyWipePending.Value = false;
				LockPlayersForTransitionClientRpc(locked: false);
				serverNeedlePartyRespawnCommitRunning = false;
				serverWipeSequenceRunning = false;
			}
			else if (activeServerDirector == null || !activeServerDirector.RecoverCrewWithoutResettingWorldServer())
			{
				LockPlayersForTransitionClientRpc(locked: false);
				serverNeedlePartyRespawnCommitRunning = false;
				serverWipeSequenceRunning = false;
			}
			else
			{
				networkCrewBank.Value = 0;
				PlayerVitals[] array2 = UnityEngine.Object.FindObjectsByType<PlayerVitals>(FindObjectsSortMode.None);
				for (int j = 0; j < array2.Length; j++)
				{
					array2[j]?.ResetServer();
				}
				ResetPlayersIntoVanServer();
				SetPhaseServer(VanDeparturePhase.ParkedClosed);
				networkNeedlePartyWipePending.Value = false;
				LockPlayersForTransitionClientRpc(locked: false);
				serverNeedlePartyRespawnCommitRunning = false;
				serverWipeSequenceRunning = false;
			}
		}

		private IEnumerator SwapWorldInPlaceServer(int freshSeed)
		{
			yield return SwapWorldInPlaceServer(freshSeed, hardResetRun: false);
		}

		private IEnumerator SwapWorldInPlaceServer(int freshSeed, bool hardResetRun)
		{
			yield return SwapWorldInPlaceServer(freshSeed, hardResetRun, preserveCrewProgress: false);
		}

		private IEnumerator SwapWorldInPlaceServer(int freshSeed, bool hardResetRun, bool preserveCrewProgress, RecoveryPileResetCue returnCue = null)
		{
			lastWorldSwapSucceeded = false;
			HaystackDirector haystackDirector = (preserveCrewProgress ? HaystackDirector.ActiveServerDirector : null);
			if (haystackDirector != null)
			{
				if (!haystackDirector.PrepareCrewRecoveryServer())
				{
					throw new InvalidOperationException("Unable to checkpoint crew recovery; world teardown cancelled.");
				}
				if (CampaignProgressService.Instance != null)
				{
					freshSeed = CampaignProgressService.Instance.ActiveRunSeed;
				}
			}
			double sessionElapsed = ((HaystackDirector.ActiveServerDirector != null) ? ((double)HaystackDirector.ActiveServerDirector.ElapsedSeconds) : ((levelTimer != null) ? levelTimer.ElapsedSeconds : 0.0));
			double resetStarted = Time.unscaledTimeAsDouble;
			bool flag = runState != null && ((!hardResetRun) ? runState.TryRerollRunSeedAfterWipe(freshSeed, sessionElapsed) : (preserveCrewProgress ? runState.TryRecoverRunAfterCrewWipe(freshSeed, sessionElapsed) : runState.TryHardResetRunAfterCrewWipe(freshSeed, sessionElapsed)));
			if (haystackDirector != null && !flag)
			{
				throw new InvalidOperationException("Unable to save crew recovery; world teardown cancelled.");
			}
			if (hardResetRun && !flag)
			{
				yield break;
			}
            // The host keeps players locked across these stages. Allow a rendered frame
            // between the save/seed change, level teardown and pile reconstruction.
            bool stageReset = hardResetRun && serverDevResetRunning;
            if (stageReset) yield return null;
			if (flag)
			{
				if (levelTimer != null)
				{
					levelTimer.RestartRunServer();
				}
				CampaignSessionDirector instance = CampaignSessionDirector.Instance;
				if (instance != null)
				{
					instance.RebroadcastRunSummaryServer();
				}
				ProceduralCampaignLevel level = ProceduralCampaignLevel.FindForScene(this);
				float regenDeadline = Time.realtimeSinceStartup + 6f;
				while (level != null && !level.IsGeneratedForRunSeed(freshSeed) && Time.realtimeSinceStartup < regenDeadline)
				{
					yield return null;
				}
			}
			if (hardResetRun)
			{
				RadioCarryPlaybackHost.ResetForRunServer();
				ClearCartServer();
				networkPurchasedMask.Value = 0uL;
				networkPersistentOwnedProductMask.Value = 0uL;
				RefreshOwnedQuantitiesServer();
				networkCrewBank.Value = 0;
			}
			UnityEngine.Object.FindFirstObjectByType<GameLevelManager>()?.ResetLevelAfterCommit(stageReset && flag && !preserveCrewProgress);
            if (stageReset) yield return null;
			if (hardResetRun)
			{
				if (preserveCrewProgress)
				{
					HaystackDirector.ActiveServerDirector?.ResetAfterCrewWipeServer();
				}
				else
				{
					var director = HaystackDirector.ActiveServerDirector;
                    if (director)
                    {
                        var reset = director.ResetWorldFromAdminServer(stageReset);
                        while (reset.MoveNext()) yield return reset.Current;
                    }
				}
			}
            if (stageReset) yield return null;
			ReseatOwnedStockAfterWipeServer();
			if (hardResetRun)
			{
				networkPurchasedMask.Value = 0uL;
				networkPersistentOwnedProductMask.Value = 0uL;
				RefreshOwnedQuantitiesServer();
				networkCrewBank.Value = 0;
			}
			if (levelTimer != null)
			{
				levelTimer.RestartRunServer();
			}
			double num = sessionElapsed + (Time.unscaledTimeAsDouble - resetStarted);
			levelTimer?.RestoreRunningElapsedServer(num);
			HaystackDirector.ActiveServerDirector?.RestoreSessionClockAfterWipeServer(num);
			if (returnCue)
			{
				yield return returnCue.HoldRefilledPile();
				yield return FlyCrewIntoVanServer(returnCue);
			}
			else
			{
				ResetPlayersIntoVanServer();
			}
			SetPhaseServer(VanDeparturePhase.ParkedClosed);
			lastWorldSwapSucceeded = true;
		}

		public bool DevResetLevelServer(bool forceDifferentBiome)
		{
			// Entry point used by the gift plugin, including its busy-state retries.
			return TryStartLevelReset(forceDifferentBiome, showGiftWarning: !forceDifferentBiome);
		}

		internal bool TryStartGiftPileReset(RecoveryViewerGifts viewers, RecoveryViewerGifts.Sender sender)
		{
			return TryStartLevelReset(false, true, viewers, sender);
		}

		private bool TryStartLevelReset(bool forceDifferentBiome, bool showGiftWarning,
			RecoveryViewerGifts viewers = null, RecoveryViewerGifts.Sender sender = null)
		{
			if (!base.IsServer || serverWipeSequenceRunning || serverDevResetRunning)
			{
				return false;
			}
			if (IsTransitionMaskActive)
			{
				return false;
			}
			LiveHitchAnalytics.Mark(forceDifferentBiome ? "biome_switch" : "pile_reset", sender != null ? "viewer" : "host");
			StartCoroutine(DevResetLevelSequenceServer(forceDifferentBiome, showGiftWarning, viewers, sender));
			return true;
		}

		private IEnumerator DevResetLevelSequenceServer(bool forceDifferentBiome, bool showGiftWarning,
			RecoveryViewerGifts viewers, RecoveryViewerGifts.Sender sender)
		{
			serverDevResetRunning = true;
			if (showGiftWarning && IsClient)
			{
				if (!pileResetCue)
				{
					pileResetCue = RecoveryPileResetCue.Create(transform);
				}
				if (viewers && sender != null) viewers.FetchPortrait(sender.Avatar);
				pileResetCue.BeginRefill(viewers, sender);
				if (!IsSpawned || !IsServer)
				{
					if (pileResetCue) Destroy(pileResetCue.gameObject);
					serverDevResetRunning = false;
					yield break;
				}
				if (IsTransitionMaskActive || serverWipeSequenceRunning)
				{
					pileResetCue.Finish(false);
					serverDevResetRunning = false;
					yield break;
				}
			}
			LockPlayersForTransitionClientRpc(locked: true);
			CancelPendingOrderServer();
			CancelAutomaticRoundSupplyServer();
			int resetSeed = showGiftWarning && CampaignProgressService.Instance != null
				? CampaignProgressService.Instance.ActiveRunSeed
				: PickFreshSeedServer(forceDifferentBiome);
			yield return SwapWorldInPlaceServer(resetSeed, hardResetRun: true, preserveCrewProgress: false,
				returnCue: showGiftWarning ? pileResetCue : null);

			if (showGiftWarning && pileResetCue)
			{
				while (lastWorldSwapSucceeded && returnDoorOpening > 0f && IsSpawned)
					yield return null;
				pileResetCue.Finish(lastWorldSwapSucceeded);
			}
			LockPlayersForTransitionClientRpc(locked: false);
			serverDevResetRunning = false;
		}

		private IEnumerator FlyCrewIntoVanServer(RecoveryPileResetCue cue)
		{
			foreach (var player in UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None))
			{
				if (!player.IsOwner)
				{
					player.ResetToSpawnServer();
					continue;
				}
				if (!player.TryPrepareSpawnReturnServer(out var landing)) continue;
				bool alreadyAboard = IsPointAboardServer(player.Body.worldCenterOfMass);
				bool enterDoor = !alreadyAboard && leftDoorPivot && rightDoorPivot && IsPointAboardServer(landing.position + Vector3.up);
				Vector3 approach = landing.position;
				if (enterDoor)
				{
					Vector3 doorway = (leftDoorPivot.position + rightDoorPivot.position) * .5f;
					approach = doorway - leftDoorPivot.parent.forward * 4.5f;
					approach.y = landing.position.y;
				}

				cue.ShowFlight();
				yield return player.FlyToSpawnOwnerServer(landing, approach, enterDoor, alreadyAboard, progress =>
				{
					cue.TrackFlight(player, approach, progress);
					cue.ShowFlightProgress(progress);
					if (enterDoor)
					{
						returnDoorOpening = Mathf.SmoothStep(0f, 1f, progress * 3f);
						returnDoorCloseAt = Time.unscaledTime + 1.2f;
					}
				}, focusPoint: HaystackDirector.ActiveLocalDirector != null
                    ? HaystackDirector.ActiveLocalDirector.DomeCenterWorld + Vector3.up * (HaystackDirector.ActiveLocalDirector.DomeHeight * .48f)
                    : (Vector3?)null);
				cue.EndCamera();
			}
		}

		private int PickFreshSeedServer(bool forceDifferentBiome)
		{
			int hashCode = Guid.NewGuid().GetHashCode();
			if (!forceDifferentBiome)
			{
				return hashCode;
			}
			ProceduralCampaignLevel proceduralCampaignLevel = ProceduralCampaignLevel.FindForScene(this);
			if (proceduralCampaignLevel == null)
			{
				return hashCode;
			}
			ProceduralBiomeId biome = proceduralCampaignLevel.ActiveRecipe.Biome;
			for (int i = 0; i < 32; i++)
			{
				if (proceduralCampaignLevel.PredictBiomeForRunSeed(hashCode) != biome)
				{
					return hashCode;
				}
				hashCode = Guid.NewGuid().GetHashCode();
			}
			return hashCode;
		}

		private void CancelPendingOrderServer()
		{
			if (base.IsServer)
			{
				if (serverDeliveryRoutine != null)
				{
					StopCoroutine(serverDeliveryRoutine);
					serverDeliveryRoutine = null;
				}
				serverDeliveryRoutineRunning = false;
				serverPendingOrderQuantities = Array.Empty<int>();
				networkOrderItemCount.Value = 0;
				networkOrderTotal.Value = 0;
				networkOrderHasAirdrop.Value = false;
				networkOrderReadyAt.Value = 0.0;
				networkOrderPhase.Value = VanOrderPhase.Idle;
			}
		}

		private void ReseatOwnedStockAfterWipeServer()
		{
			if (!base.IsServer)
			{
				return;
			}
			CancelAutomaticRoundSupplyServer();
			bool flag = UsesAuthoredRoundPropPlacement();
			ulong num = 0uL;
			int num2 = 0;
			int num3 = 0;
			int num4 = Mathf.Min(stock.Length, 63);
			for (int i = 0; i < num4; i++)
			{
				CampaignVanStockItem campaignVanStockItem = stock[i];
				if (campaignVanStockItem == null)
				{
					continue;
				}
				if (campaignVanStockItem.IsAutomaticRoundProp || campaignVanStockItem.IsRequiredObjective)
				{
					if (campaignVanStockItem.IsMaterialized)
					{
						campaignVanStockItem.ResetStockServer();
					}
					if (campaignVanStockItem.IsRequiredObjective)
					{
						campaignVanStockItem.MaterializeServer(GetRequiredMissionCargoVanPose(num2++));
					}
					else if (flag)
					{
						int ordinal = num3++;
						if (!campaignVanStockItem.MaterializeAtAuthoredPoseServer() && !campaignVanStockItem.MaterializeServer(GetAutomaticSupplyPose(campaignVanStockItem, ordinal)))
						{
							Debug.LogError("Could not reset authored round prop '" + campaignVanStockItem.ProductId + "'.", campaignVanStockItem);
						}
					}
				}
				else
				{
					if (!campaignVanStockItem.IsMaterialized)
					{
						continue;
					}
					bool num5 = (networkPurchasedMask.Value & (ulong)(1L << i)) != 0;
					campaignVanStockItem.ResetStockServer();
					if (!num5)
					{
						continue;
					}
					Pose pose;
					if (campaignVanStockItem.IsInstalledUpgrade && campaignVanStockItem.InstalledPose != null)
					{
						if (!(FindCraneBlueprintServer() != null) && campaignVanStockItem.MaterializeServer(GroundedInstalledPose(campaignVanStockItem, campaignVanStockItem.InstalledPose)))
						{
							num |= (ulong)(1L << i);
						}
					}
					else if (campaignVanStockItem.HandheldItem != null && TryResolveFreeSupplySpawnPose(i, out pose) && campaignVanStockItem.MaterializeServer(pose))
					{
						num |= (ulong)(1L << i);
					}
				}
			}
			networkPurchasedMask.Value = num;
			networkRoundSupplyDelivered.Value = IsNeedleSearchMode | flag;
			FindCraneBlueprintServer()?.ReparkServer();
		}

		private CraneBlueprintItem FindCraneBlueprintServer()
		{
			if (craneBlueprint == null)
			{
				craneBlueprint = UnityEngine.Object.FindFirstObjectByType<CraneBlueprintItem>(FindObjectsInactive.Include);
			}
			return craneBlueprint;
		}

		private bool TryIssueCraneBlueprintServer()
		{
			CraneBlueprintItem craneBlueprintItem = FindCraneBlueprintServer();
			if (craneBlueprintItem == null)
			{
				return false;
			}
			if (craneBlueprintItem.IsIssuedServer)
			{
				BroadcastFailureThrottledServer("The crane blueprint is already out - place it before ordering again.");
				return true;
			}
			Pose pose = ((interiorSpawns.Length != 0 && interiorSpawns[0] != null) ? new Pose(interiorSpawns[0].transform.position + Vector3.up * 0.35f, interiorSpawns[0].transform.rotation) : new Pose(base.transform.position + Vector3.up * 1.2f, base.transform.rotation));
			craneBlueprintItem.IssueServer(pose);
			return true;
		}

		public void NotifyCranePlacementChangedServer(CampaignVanStockItem item, bool placed)
		{
			if (!base.IsServer || item == null)
			{
				return;
			}
			int num = Mathf.Min(stock.Length, 63);
			for (int i = 0; i < num; i++)
			{
				if (!(stock[i] != item))
				{
					if (placed)
					{
						networkPurchasedMask.Value |= (ulong)(1L << i);
					}
					else
					{
						networkPurchasedMask.Value &= (ulong)(~(1L << i));
					}
					break;
				}
			}
		}

		public void NotifyStockConsumedServer(CampaignVanStockItem item)
		{
			if (base.IsServer && !(item == null))
			{
				NotifyCranePlacementChangedServer(item, placed: false);
				item.ResetStockServer();
			}
		}

		public void Configure(CampaignLevelRuntime configuredRuntime, NetworkLevelTimer configuredTimer, NetworkLevelCoordinator configuredCoordinator, Collider configuredConsoleCollider, Transform configuredConsolePoint, BoxCollider configuredBoardingVolume, Transform configuredLeftDoorPivot, Transform configuredRightDoorPivot, VanInteriorSpawnMarker[] configuredInteriorSpawns, VanSupplySpawnMarker[] configuredSupplySpawns, Transform configuredOutdoorDeliveryOrigin, Transform configuredPlaneVisual, Transform configuredPlaneFlybyStart, Transform configuredPlaneFlybyEnd, CampaignVanStockItem[] configuredStock, CampaignVanShopProduct[] configuredProducts, float configuredClosedLeftYaw = 0f, float configuredOpenLeftYaw = -105f, float configuredClosedRightYaw = 0f, float configuredOpenRightYaw = 105f, int configuredCompletionReward = 250, int configuredMinimumJobBudget = 400)
		{
			levelRuntime = configuredRuntime;
			levelTimer = configuredTimer;
			levelCoordinator = configuredCoordinator;
			consoleCollider = configuredConsoleCollider;
			consolePoint = ((configuredConsolePoint != null) ? configuredConsolePoint : configuredConsoleCollider?.transform);
			boardingVolume = configuredBoardingVolume;
			leftDoorPivot = configuredLeftDoorPivot;
			rightDoorPivot = configuredRightDoorPivot;
			interiorSpawns = configuredInteriorSpawns ?? Array.Empty<VanInteriorSpawnMarker>();
			supplySpawns = configuredSupplySpawns ?? Array.Empty<VanSupplySpawnMarker>();
			outdoorDeliveryOrigin = configuredOutdoorDeliveryOrigin;
			planeVisual = configuredPlaneVisual;
			planeFlybyStart = configuredPlaneFlybyStart;
			planeFlybyEnd = configuredPlaneFlybyEnd;
			stock = configuredStock ?? Array.Empty<CampaignVanStockItem>();
			products = configuredProducts ?? Array.Empty<CampaignVanShopProduct>();
			closedLeftYaw = configuredClosedLeftYaw;
			openLeftYaw = configuredOpenLeftYaw;
			closedRightYaw = configuredClosedRightYaw;
			openRightYaw = configuredOpenRightYaw;
			completionReward = Mathf.Max(0, configuredCompletionReward);
			minimumJobBudget = Mathf.Max(0, configuredMinimumJobBudget);
			Normalize();
			if (!TryCalculateCertifiedJobBudget(out var _, out var validationError))
			{
				Debug.LogError("[CampaignVanHub] Invalid van shop configuration: " + validationError, this);
			}
		}

		public void ConfigureOrderAudio(GameplaySfxLibrary configuredLibrary, AudioClip configuredPlaneEngineLoop)
		{
			sfxLibrary = configuredLibrary;
			planeEngineLoopClip = configuredPlaneEngineLoop;
			if (planeEngineSource != null)
			{
				planeEngineSource.clip = global::RecoveryAudio.Resolve(planeEngineLoopClip);
			}
		}

		public static Vector3 GetDefaultInteriorSpawnLocalPosition(int slot)
		{
			int num = Mathf.Clamp(slot, 0, 3);
			return new Vector3((num % 2 == 0) ? (-0.7f) : 0.7f, 1.51f, (num / 2 == 0) ? (-1.25f) : 0.35f);
		}

		public static Vector3 GetDefaultSupplySpawnLocalPosition(int slot)
		{
			return Mathf.Clamp(slot, 0, 8) switch
			{
				0 => new Vector3(-1.18f, 2.87f, 2.18f), 
				1 => new Vector3(1.18f, 2.87f, 2.18f), 
				2 => new Vector3(-0.95f, 4.22f, 0f), 
				3 => new Vector3(1.18f, 2.87f, -2.25f), 
				4 => new Vector3(-1.18f, 2.87f, -2.25f), 
				5 => new Vector3(1.18f, 3.47f, 0.95f), 
				6 => new Vector3(-1.18f, 3.47f, 0.95f), 
				7 => new Vector3(0.95f, 4.22f, 0f), 
				_ => new Vector3(1.18f, 3.47f, -0.95f), 
			};
		}

		public static bool CalculateFullStockBudget(IReadOnlyList<string> stockProductIds, IReadOnlyList<CampaignVanShopProduct> catalog, out int budget, out string validationError)
		{
			budget = 0;
			validationError = string.Empty;
			if (stockProductIds == null || catalog == null)
			{
				validationError = "Stock IDs and the product catalog are required.";
				return false;
			}
			Dictionary<string, int> dictionary = new Dictionary<string, int>(StringComparer.Ordinal);
			for (int i = 0; i < catalog.Count; i++)
			{
				CampaignVanShopProduct campaignVanShopProduct = catalog[i];
				string text = campaignVanShopProduct.ProductId?.Trim() ?? string.Empty;
				if (text.Length == 0)
				{
					validationError = $"Product metadata at index {i} has no stable ID.";
					return false;
				}
				if (!dictionary.TryAdd(text, campaignVanShopProduct.Price))
				{
					validationError = "Product metadata contains duplicate ID '" + text + "'.";
					return false;
				}
			}
			for (int j = 0; j < stockProductIds.Count; j++)
			{
				string text2 = stockProductIds[j]?.Trim() ?? string.Empty;
				if (text2.Length == 0 || !dictionary.TryGetValue(text2, out var value))
				{
					validationError = ((text2.Length == 0) ? $"Stock item {j} has no stable product ID." : $"Stock item {j} references missing product metadata '{text2}'.");
					budget = 0;
					return false;
				}
				budget = ((budget > int.MaxValue - value) ? int.MaxValue : (budget + value));
			}
			return true;
		}

		public static bool CalculateRemainingStockBudget(IReadOnlyList<string> stockProductIds, IReadOnlyList<CampaignVanShopProduct> catalog, IReadOnlyDictionary<string, int> purchasedCounts, int configuredFloor, out int budget, out string validationError)
		{
			budget = 0;
			if (!CalculateFullStockBudget(stockProductIds, catalog, out var _, out validationError))
			{
				return false;
			}
			Dictionary<string, int> dictionary = new Dictionary<string, int>(StringComparer.Ordinal);
			for (int i = 0; i < catalog.Count; i++)
			{
				dictionary.Add(catalog[i].ProductId.Trim(), catalog[i].Price);
			}
			Dictionary<string, int> dictionary2 = new Dictionary<string, int>(StringComparer.Ordinal);
			for (int j = 0; j < stockProductIds.Count; j++)
			{
				string key = stockProductIds[j].Trim();
				dictionary2.TryGetValue(key, out var value);
				dictionary2[key] = ((value == int.MaxValue) ? int.MaxValue : (value + 1));
			}
			int num = 0;
			int num2 = 0;
			foreach (KeyValuePair<string, int> item in dictionary2)
			{
				int num3 = 0;
				if (purchasedCounts != null && purchasedCounts.TryGetValue(item.Key, out var value2))
				{
					num3 = Mathf.Clamp(value2, 0, item.Value);
				}
				int unitPrice = dictionary[item.Key];
				num = SaturatingAddCost(num, item.Value - num3, unitPrice);
				num2 = SaturatingAddCost(num2, num3, unitPrice);
			}
			int val = Math.Max(0, Math.Max(0, configuredFloor) - num2);
			budget = Math.Max(val, num);
			return true;
		}

		public bool TryHandleInteractOwner(PhysicsPlayerController player, TwoHandGrabController hands)
		{
			ResolveNeedleSearchReferences();
			if (IsNeedleSearchMode)
			{
				return false;
			}
			if (!base.IsSpawned || !base.IsClient || player == null || hands == null || !player.IsOwner || !hands.IsOwner || player.gameObject != hands.gameObject || !player.AcceptGameplayInput || !IsOwnerAimingAtConsole(player))
			{
				return false;
			}
			OpenLocalConsole(player);
			return true;
		}

		public static bool TryHandleAimedConsoleOwner(PhysicsPlayerController player, TwoHandGrabController hands)
		{
			CampaignVanHub active = Active;
			if (active != null)
			{
				return active.TryHandleInteractOwner(player, hands);
			}
			return false;
		}

		public static bool IsAimingAtConsoleOwner(PhysicsPlayerController player)
		{
			CampaignVanHub active = Active;
			if (active != null && !active.IsNeedleSearchMode && active.IsSpawned && player != null && player.IsOwner && player.AcceptGameplayInput)
			{
				return active.IsOwnerAimingAtConsole(player);
			}
			return false;
		}

		public void CloseLocalConsole()
		{
			if (!(localConsolePlayer == null))
			{
				PhysicsPlayerController physicsPlayerController = localConsolePlayer;
				localConsolePlayer = null;
				if (physicsPlayerController != null && physicsPlayerController.IsOwner)
				{
					physicsPlayerController.SetMenuInputMode(active: false);
				}
				ConsoleClosed?.Invoke();
				Changed?.Invoke();
			}
		}

		public bool TryRequestPurchaseOwner(string productId)
		{
			return TryRequestCartDeltaOwner(productId, 1);
		}

		public int GetCartQuantity(int productIndex)
		{
			if (productIndex < 0 || productIndex >= networkCartQuantities.Count)
			{
				return 0;
			}
			return Mathf.Max(0, networkCartQuantities[productIndex]);
		}

		public bool TryRequestCartDeltaOwner(string productId, int delta)
		{
			if (!CanLocalEditCart || delta == 0 || string.IsNullOrWhiteSpace(productId) || !TryFindProduct(productId, out var _, out var productIndex))
			{
				return false;
			}
			RequestCartDeltaServerRpc(productIndex, Mathf.Clamp(delta, -99, 99), ++localRequestSequence);
			return true;
		}

		public bool TryRequestClearCartOwner()
		{
			if (!CanLocalEditCart || CartItemCount == 0)
			{
				return false;
			}
			RequestClearCartServerRpc(++localRequestSequence);
			return true;
		}

		public bool TryRequestSubmitOrderOwner()
		{
			if (!CanLocalSubmitOrder)
			{
				return false;
			}
			RequestSubmitOrderServerRpc(++localRequestSequence);
			return true;
		}

		internal bool TryGetMarketExit(out Vector3 doorway,out Vector3 outward)
        {
            doorway=transform.position;outward=transform.forward;
            if(!leftDoorPivot||!rightDoorPivot||!leftDoorPivot.parent)return false;
            doorway=(leftDoorPivot.position+rightDoorPivot.position)*.5f;
            outward=Vector3.ProjectOnPlane(-leftDoorPivot.parent.forward,Vector3.up).normalized;
            return outward.sqrMagnitude>.9f;
        }

        public void ConfigureDoorLever(Transform configuredLever)
		{
			doorLever = configuredLever;
		}

		public bool TryRequestLeverOpenOwner()
		{
			if (!base.IsSpawned || !CanLocalPullLeverOpen)
			{
				return false;
			}
			RequestLeverOpenServerRpc(++localRequestSequence);
			return true;
		}

		public bool TryRequestLeverCloseOwner()
		{
			if (!base.IsSpawned || !CanLocalPullLeverClose)
			{
				return false;
			}
			RequestLeverCloseServerRpc(++localRequestSequence);
			return true;
		}

		public CampaignVanProductView GetProductView(int index)
		{
			if (index < 0 || index >= products.Length)
			{
				return default;
			}
			CampaignVanShopProduct product = products[index];
			if (IsNeedleSearchMode && TryGetNeedleTool(product.ProductId, out var tool))
			{
				bool flag = needleSearchDirector.IsToolPurchased(tool);
				int cartQuantity = GetCartQuantity(index);
				int num = ResolveNeedleToolPrice(tool);
				return new CampaignVanProductView(product.ProductId, product.DisplayName, product.Description, product.ImageKey, product.DeliveryMode, product.SizeClass, num, (!flag) ? 1 : 0, 0, cartQuantity, persistentUnlock: false, flag, CrewBank >= num);
			}
			int num2 = CountAvailableStock(product.ProductId);
			int ownedUnclaimedCount = GetOwnedUnclaimedCount(product);
			int available = num2;
			bool alreadyOwned = product.PersistentUnlock && index < 63 && (networkPersistentOwnedProductMask.Value & (ulong)(1L << index)) != 0;
			return new CampaignVanProductView(product.ProductId, product.DisplayName, product.Description, product.ImageKey, product.DeliveryMode, product.SizeClass, product.Price, available, ownedUnclaimedCount, GetCartQuantity(index), product.PersistentUnlock, alreadyOwned, ownedUnclaimedCount > 0 || CrewBank >= product.Price);
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestCartDeltaServerRpc(int productIndex, int delta, uint sequence, RpcParams rpcParams = default(RpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcParams rpcParams2 = rpcParams;
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Everyone
				};
				FastBufferWriter bufferWriter = __beginSendRpc(1599516370u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				BytePacker.WriteValueBitPacked(bufferWriter, productIndex);
				BytePacker.WriteValueBitPacked(bufferWriter, delta);
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				__endSendRpc(ref bufferWriter, 1599516370u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			ulong senderClientId = rpcParams.Receive.SenderClientId;
			if (!AcceptRequestSequence(senderClientId, sequence) || !ValidateConsoleRequestServer(senderClientId, requireHost: false, out var _))
			{
				RejectRequestClientRpc("The van computer refused the request - return to the van.", Target(senderClientId));
				return;
			}
			if (IsTransitionMaskActive || productIndex < 0 || productIndex >= products.Length || delta == 0)
			{
				RejectRequestClientRpc("The cart cannot be changed right now.", Target(senderClientId));
				return;
			}
			EnsureCartSizeServer();
			CampaignVanShopProduct product = products[productIndex];
			int num = CountAvailableStock(product.ProductId);
			int ownedUnclaimedCount = GetOwnedUnclaimedCount(product);
			if (product.PersistentUnlock && runState != null && runState.GetPersistentStockCount(GetPurchaseKey(product)) > 0)
			{
				num = Mathf.Min(num, ownedUnclaimedCount);
			}
			int value = Mathf.Clamp(networkCartQuantities[productIndex] + delta, 0, Mathf.Min(99, num));
			networkCartQuantities[productIndex] = value;
			Changed?.Invoke();
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestClearCartServerRpc(uint sequence, RpcParams rpcParams = default(RpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcParams rpcParams2 = rpcParams;
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Everyone
				};
				FastBufferWriter bufferWriter = __beginSendRpc(2969078117u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				__endSendRpc(ref bufferWriter, 2969078117u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ulong senderClientId = rpcParams.Receive.SenderClientId;
				if (AcceptRequestSequence(senderClientId, sequence) && ValidateConsoleRequestServer(senderClientId, requireHost: false, out var _) && !IsTransitionMaskActive)
				{
					ClearCartServer();
				}
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestSubmitOrderServerRpc(uint sequence, RpcParams rpcParams = default(RpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcParams rpcParams2 = rpcParams;
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Everyone
				};
				FastBufferWriter bufferWriter = __beginSendRpc(3179312369u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				__endSendRpc(ref bufferWriter, 3179312369u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ulong senderClientId = rpcParams.Receive.SenderClientId;
				string failure;
				if (!AcceptRequestSequence(senderClientId, sequence) || !ValidateConsoleRequestServer(senderClientId, requireHost: false, out var _))
				{
					RejectRequestClientRpc("The van computer refused the request - return to the van.", Target(senderClientId));
				}
				else if (!(IsNeedleSearchMode ? TrySubmitNeedleToolCartServer(senderClientId, out failure) : TrySubmitCartServer(out failure)))
				{
					RejectRequestClientRpc(failure, Target(senderClientId));
				}
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestLeverOpenServerRpc(uint sequence, RpcParams rpcParams = default(RpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcParams rpcParams2 = rpcParams;
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Everyone
				};
				FastBufferWriter bufferWriter = __beginSendRpc(4115928774u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				__endSendRpc(ref bufferWriter, 4115928774u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			ulong senderClientId = rpcParams.Receive.SenderClientId;
			if (AcceptRequestSequence(senderClientId, sequence) && ValidateLeverRequestServer(senderClientId, out var _) && CanOpenDoorsFromLeverServer())
			{
				if (CompetitiveRace.Active != null)
				{
					CompetitiveRace.Active.ToggleReadyServer(senderClientId);
				}
				else
				{
					StartCoroutine(OpenDoorsFromLeverServer());
				}
			}
		}

		internal void TryOpenCompetitiveReadyServer()
		{
			CompetitiveRace active = CompetitiveRace.Active;
			if (base.IsServer && CanOpenDoorsFromLeverServer() && !(active == null) && active.ParticipantCount >= 2 && active.ReadyCount == active.ParticipantCount)
			{
				active.BeginServer();
				if (active.Started)
				{
					StartCoroutine(OpenDoorsFromLeverServer());
				}
			}
		}

		private IEnumerator OpenDoorsFromLeverServer()
		{
			SetPhaseServer(VanDeparturePhase.OpeningDoors);
			yield return new WaitForSecondsRealtime(doorAnimationSeconds);
			if (base.IsServer && Phase == VanDeparturePhase.OpeningDoors)
			{
				SetPhaseServer(IsAuthoritativelyComplete() ? VanDeparturePhase.ReadyToDepart : VanDeparturePhase.ParkedLocked);
				StartJobTimerAfterArrivalServer();
				if (IsNeedleSearchMode || UsesAuthoredRoundPropPlacement())
				{
					networkRoundSupplyDelivered.Value = true;
				}
				else if (!networkRoundSupplyDelivered.Value && !serverRoundSupplyRoutineRunning)
				{
					serverRoundSupplyRoutine = StartCoroutine(DeliverAutomaticRoundStockServer());
				}
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestLeverCloseServerRpc(uint sequence, RpcParams rpcParams = default(RpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcParams rpcParams2 = rpcParams;
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Everyone
				};
				FastBufferWriter bufferWriter = __beginSendRpc(3212393336u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				__endSendRpc(ref bufferWriter, 3212393336u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			ulong senderClientId = rpcParams.Receive.SenderClientId;
			if (!AcceptRequestSequence(senderClientId, sequence) || !ValidateLeverRequestServer(senderClientId, out var _))
			{
				RejectRequestClientRpc("Stand at the van lever to work it.", Target(senderClientId));
			}
			else
			{
				if (IsTransitionMaskActive)
				{
					return;
				}
				if (HasPendingOrder || IsRoundSupplyPending)
				{
					RejectRequestClientRpc("Wait for the supply delivery before closing up.", Target(senderClientId));
					return;
				}
				if (levelRuntime == null || sessionDirector == null)
				{
					RejectRequestClientRpc("The van cannot travel right now.", Target(senderClientId));
					return;
				}
				if (!RefreshBoardingCountsServer() || !IsEveryoneAboard)
				{
					RejectRequestClientRpc($"Waiting for the whole crew: {PlayersAboard}/{ConnectedPlayers} aboard.", Target(senderClientId));
					return;
				}
				if (IsDeveloperPreviewActive)
				{
					HandleDeveloperLeverCloseServer(senderClientId);
					return;
				}
				if (!IsAuthoritativelyComplete() || Phase != VanDeparturePhase.ReadyToDepart)
				{
					RejectRequestClientRpc(IsNeedleSearchMode ? "Dig out the needle before closing the doors." : "Finish the tower job before closing the doors.", Target(senderClientId));
					return;
				}
				for (int i = 0; i < rewardBags.Length; i++)
				{
					if (rewardBags[i] != null && rewardBags[i].IsPayoutInboundServer)
					{
						RejectRequestClientRpc("The payout is still inbound - wait for the airdrop.", Target(senderClientId));
						return;
					}
				}
				for (int j = 0; j < rewardBags.Length; j++)
				{
					if (rewardBags[j] != null && !rewardBags[j].TryBankAboardServer(this))
					{
						RejectRequestClientRpc("Load every money bag into the van to bank the reward.", Target(senderClientId));
						return;
					}
				}
				if (!EnsureCompletionPersistedServer())
				{
					RejectRequestClientRpc("The completed job could not be saved. Check storage and try departing again.", Target(senderClientId));
					return;
				}
				if (!AwardCompletionOnceServer())
				{
					RejectRequestClientRpc("The completion reward could not be saved. Check storage and try departing again.", Target(senderClientId));
					return;
				}
				int num = levelRuntime.LevelIndex + 1;
				if (levelRuntime.Campaign == null || num >= levelRuntime.Campaign.LevelCount)
				{
					BroadcastFailureClientRpc("CAMPAIGN COMPLETE - EVERY TOWER IS BACK ONLINE!");
					return;
				}
				networkPendingLevel.Value = num;
				serverLoadRequested = false;
				SetPhaseServer(VanDeparturePhase.ClosingDoors);
				CloseConsoleClientRpc();
				LockPlayersForTransitionClientRpc(locked: true);
				StartCoroutine(CloseThenLoadServer());
			}
		}

		private void HandleDeveloperLeverCloseServer(ulong sender)
		{
			if (!IsDevelopmentMapSwitchEnabled || levelRuntime == null || levelRuntime.Campaign == null)
			{
				RejectRequestClientRpc("Developer map switching is unavailable.", Target(sender));
				return;
			}
			serverDeveloperDeparture = true;
			networkPendingLevel.Value = (levelRuntime.LevelIndex + 1) % levelRuntime.Campaign.LevelCount;
			serverLoadRequested = false;
			SetPhaseServer(VanDeparturePhase.ClosingDoors);
			CloseConsoleClientRpc();
			LockPlayersForTransitionClientRpc(locked: true);
			StartCoroutine(CloseThenLoadServer());
		}

		private bool ValidateLeverRequestServer(ulong sender, out PhysicsPlayerController player)
		{
			player = null;
			if (!base.IsServer || base.NetworkManager == null || !base.NetworkManager.ConnectedClients.TryGetValue(sender, out var value) || value.PlayerObject == null || !value.PlayerObject.IsSpawned || value.PlayerObject.OwnerClientId != sender || !value.PlayerObject.TryGetComponent<PhysicsPlayerController>(out player) || !player.enabled)
			{
				return false;
			}
			Vector3 vector = ((doorLever != null) ? doorLever.position : ((consolePoint != null) ? consolePoint.position : base.transform.position));
			Vector3 serverEyePosition = player.ServerEyePosition;
			if (IsFinite(serverEyePosition) && IsFinite(vector))
			{
				return Vector3.Distance(serverEyePosition, vector) <= 6f;
			}
			return false;
		}

		private IEnumerator CloseThenLoadServer()
		{
			yield return new WaitForSecondsRealtime(doorAnimationSeconds);
			if (!base.IsServer || Phase != VanDeparturePhase.ClosingDoors)
			{
				yield break;
			}
			yield return new WaitForSecondsRealtime(closedDoorTravelPauseSeconds);
			if (base.IsServer && Phase == VanDeparturePhase.ClosingDoors)
			{
				BeginPersistentTransitionMaskClientRpc();
				SetPhaseServer(VanDeparturePhase.LoadingNextJob);
				serverLoadRequested = sessionDirector != null && levelRuntime != null && (serverDeveloperDeparture ? sessionDirector.TryLoadDeveloperCampaignLevel(networkPendingLevel.Value) : sessionDirector.TryLoadCompletedNextLevel(levelRuntime.LevelIndex));
				if (!serverLoadRequested)
				{
					RollbackDepartureServer(sessionDirector?.LastTransitionError ?? "The next job could not start.");
				}
			}
		}

		private IEnumerator CloseThenFinishDemoServer()
		{
			yield return new WaitForSecondsRealtime(doorAnimationSeconds);
			if (!base.IsServer || Phase != VanDeparturePhase.ClosingDoors)
			{
				yield break;
			}
			yield return new WaitForSecondsRealtime(closedDoorTravelPauseSeconds);
			if (!base.IsServer || Phase != VanDeparturePhase.ClosingDoors)
			{
				yield break;
			}
			ShowDemoCompletionClientRpc();
			yield return new WaitForSecondsRealtime(9f);
			if (base.IsServer && Phase == VanDeparturePhase.ClosingDoors)
			{
				SetPhaseServer(VanDeparturePhase.LoadingNextJob);
				BeginPersistentTransitionMaskClientRpc();
				serverLoadRequested = sessionDirector != null && sessionDirector.TryReturnToLobby();
				if (!serverLoadRequested)
				{
					RollbackDepartureServer(sessionDirector?.LastTransitionError ?? "The demo could not return to the lobby.");
				}
			}
		}

		[ClientRpc]
		private void ShowDemoCompletionClientRpc()
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				ClientRpcParams clientRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendClientRpc(2607331648u, clientRpcParams, RpcDelivery.Reliable);
				__endSendClientRpc(ref bufferWriter, 2607331648u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				DemoReleasePolicy.ShowThankYou();
				Changed?.Invoke();
			}
		}

		private IEnumerator FinishArrivalServer()
		{
			yield return null;
			if (!base.IsServer)
			{
				yield break;
			}
			networkRewardFlybyAt.Value = 0.0;
			while (base.IsServer && !IsArrivalGloballyReady())
			{
				yield return null;
			}
			if (!base.IsServer)
			{
				yield break;
			}
			while (base.IsServer && !EnsureLoadedLevelCommittedServer())
			{
				BroadcastFailureThrottledServer("The new job could not be committed to your save. Check storage; arrival will retry automatically.");
				yield return new WaitForSecondsRealtime(1f);
			}
			if (base.IsServer)
			{
				while (base.IsServer && !EnsureJobBudgetServer())
				{
					BroadcastFailureThrottledServer("The crew budget could not be saved. Check storage; arrival will retry automatically.");
					yield return new WaitForSecondsRealtime(1f);
				}
				if (base.IsServer)
				{
					PrepareAutomaticRoundStockServer();
					HydratePurchasedStockServer();
					networkPersistentOwnedProductMask.Value = BuildPersistentOwnedProductMaskServer();
					TryRestoreRecordedCompletionServer();
					ResetPlayersIntoVanServer();
					SetPhaseServer(VanDeparturePhase.ParkedClosed);
					NotifyArrivalReadyClientRpc();
					LockPlayersForTransitionClientRpc(locked: false);
				}
			}
		}

		private void RollbackDepartureServer(string message)
		{
			if (base.IsServer && (Phase == VanDeparturePhase.ClosingDoors || Phase == VanDeparturePhase.LoadingNextJob))
			{
				StopAllCoroutines();
				serverLoadRequested = false;
				serverDeveloperDeparture = false;
				networkPendingLevel.Value = -1;
				SetPhaseServer(VanDeparturePhase.OpeningDoors);
				CancelPersistentTransitionMaskClientRpc();
				if (!string.IsNullOrWhiteSpace(message))
				{
					BroadcastFailureClientRpc(message);
				}
				StartCoroutine(FinishRollbackOpenServer());
			}
		}

		private IEnumerator FinishRollbackOpenServer()
		{
			yield return new WaitForSecondsRealtime(doorAnimationSeconds);
			if (base.IsServer && Phase == VanDeparturePhase.OpeningDoors)
			{
				SetPhaseServer(IsAuthoritativelyComplete() ? VanDeparturePhase.ReadyToDepart : VanDeparturePhase.ParkedLocked);
				LockPlayersForTransitionClientRpc(locked: false);
			}
		}

		private void HandleAuthoritativeLevelChanged()
		{
			if (!base.IsServer)
			{
				return;
			}
			ReassertStockPresentation();
			if (IsAuthoritativelyComplete())
			{
				if (Phase != VanDeparturePhase.ParkedClosed)
				{
					if (TryPrepareCompletedJobServer() && !IsTransitionMaskActive)
					{
						SetPhaseServer(VanDeparturePhase.ReadyToDepart);
					}
					else if (!IsTransitionMaskActive)
					{
						SetPhaseServer(VanDeparturePhase.ParkedLocked);
					}
				}
			}
			else if (Phase == VanDeparturePhase.ReadyToDepart)
			{
				serverRewardAttempted = false;
				SetPhaseServer(VanDeparturePhase.ParkedLocked);
			}
		}

		private bool AwardCompletionOnceServer()
		{
			if (serverRewardAttempted)
			{
				return true;
			}
			if (runState == null || levelRuntime == null || levelRuntime.Campaign == null || (!runState.IsDeveloperPreviewActive && !runState.IsLevelCompleted(levelRuntime.LevelIndex)))
			{
				return false;
			}
			if (runState.IsDeveloperPreviewActive)
			{
				serverRewardAttempted = true;
				networkCrewBank.Value = Mathf.Max(0, runState.Money);
				return true;
			}
			int num = completionReward;
			if (runState.TryGetRecordedCompletionValue(levelRuntime.LevelIndex, out var preservedPropValue, out var maximumPropValue) && maximumPropValue > 0)
			{
				num = Mathf.Max(0, preservedPropValue);
			}
			if (num <= 0)
			{
				serverRewardAttempted = true;
				return true;
			}
			string arg = (levelRuntime.Campaign.TryGetLevel(levelRuntime.LevelIndex, out var level) ? level.LevelId : $"level-{levelRuntime.LevelIndex + 1:00}");
			string rewardKey = $"{levelRuntime.Campaign.CampaignId}:{arg}:run-{runState.ActiveGenerationVersion}";
			bool flag = true;
			for (int i = 0; i < rewardBags.Length; i++)
			{
				if (rewardBags[i] != null && rewardBags[i].IsWaitingInWorld)
				{
					flag = false;
					break;
				}
			}
			bool result = (serverRewardAttempted = runState.HasAppliedReward(rewardKey) || (flag && runState.TryAwardCompletionMoney(rewardKey, num)) || runState.HasAppliedReward(rewardKey));
			networkCrewBank.Value = Mathf.Max(0, runState.Money);
			return result;
		}

		private bool TryPrepareCompletedJobServer()
		{
			if (EnsureCompletionPersistedServer())
			{
				return AwardCompletionOnceServer();
			}
			return false;
		}

		private bool EnsureLoadedLevelCommittedServer()
		{
			if (!base.IsServer || runState == null || levelRuntime == null || !runState.HasSelectedSlot)
			{
				return false;
			}
			if (runState.CurrentLevelIndex == levelRuntime.LevelIndex)
			{
				return true;
			}
			if (runState.ResumeLevelIndex == levelRuntime.LevelIndex && runState.TryCommitLevelTransition(levelRuntime.LevelIndex))
			{
				return runState.CurrentLevelIndex == levelRuntime.LevelIndex;
			}
			return false;
		}

		private bool EnsureCompletionPersistedServer()
		{
			if (!base.IsServer || runState == null || levelRuntime == null || !IsAuthoritativelyComplete())
			{
				return false;
			}
			if (runState.IsDeveloperPreviewActive)
			{
				return true;
			}
			if (!runState.IsLevelCompleted(levelRuntime.LevelIndex))
			{
				if (levelRuntime.TryPersistAuthoritativeCompletionServer())
				{
					return runState.IsLevelCompleted(levelRuntime.LevelIndex);
				}
				return false;
			}
			return true;
		}

		public bool EnsureJobBudgetServer()
		{
			if (!base.IsServer || runState == null || !runState.HasSelectedSlot || levelRuntime == null || levelRuntime.Campaign == null)
			{
				return false;
			}
			if (runState.IsDeveloperPreviewActive)
			{
				networkCrewBank.Value = Mathf.Max(0, runState.Money);
				return true;
			}
			if (!TryCalculateCertifiedJobBudget(out var certifiedBudget, out var validationError))
			{
				Debug.LogError("[CampaignVanHub] Cannot certify this job's shop budget: " + validationError, this);
				return false;
			}
			string text = (levelRuntime.Campaign.TryGetLevel(levelRuntime.LevelIndex, out var level) ? level.LevelId : $"level-{levelRuntime.LevelIndex + 1:00}");
			string rewardKey = $"job-grant:{levelRuntime.Campaign.CampaignId}:{text}:run-{runState.ActiveGenerationVersion}:stock-budget-{certifiedBudget}";
			int amount = Math.Max(0, certifiedBudget - runState.Money);
			bool result = runState.HasAppliedReward(rewardKey) || runState.TryAwardMoneyOnce(rewardKey, amount) || runState.HasAppliedReward(rewardKey);
			networkCrewBank.Value = Mathf.Max(0, runState.Money);
			return result;
		}

		private bool TryCalculateCertifiedJobBudget(out int certifiedBudget, out string validationError)
		{
			certifiedBudget = 0;
			validationError = string.Empty;
			if (products.Length > 63)
			{
				validationError = $"At most {63} product records can be networked.";
				return false;
			}
			List<string> list = new List<string>(Mathf.Min(stock.Length, 63));
			for (int i = 0; i < stock.Length; i++)
			{
				if (!(stock[i] == null))
				{
					if (i >= 63)
					{
						validationError = $"Stock item {i} exceeds the {63}-item replicated limit.";
						return false;
					}
					if (stock[i].IsShopEquipment && stock[i].CountsTowardCertifiedBudget)
					{
						list.Add(stock[i].ProductId);
					}
				}
			}
			Dictionary<string, int> dictionary = new Dictionary<string, int>(StringComparer.Ordinal);
			if (runState != null)
			{
				for (int j = 0; j < products.Length; j++)
				{
					CampaignVanShopProduct product = products[j];
					dictionary[product.ProductId] = Math.Max(0, runState.GetPersistentStockCount(GetPurchaseKey(product)));
				}
			}
			return CalculateRemainingStockBudget(list, products, dictionary, minimumJobBudget, out certifiedBudget, out validationError);
		}

		private bool TryRestoreRecordedCompletionServer()
		{
			if (!base.IsServer || runState == null || !runState.HasSelectedSlot || levelRuntime == null || runState.IsDeveloperPreviewActive || levelTimer == null || levelCoordinator == null || !levelTimer.IsSpawned || !levelCoordinator.IsSpawned || runState.CurrentLevelIndex != levelRuntime.LevelIndex || !runState.IsLevelCompleted(levelRuntime.LevelIndex) || !runState.TryGetRecordedCompletionSeconds(levelRuntime.LevelIndex, out var seconds))
			{
				return false;
			}
			if (!levelTimer.RestoreCompletedRunServer(seconds))
			{
				return false;
			}
			if (!levelCoordinator.RestoreCompletedLevelServer())
			{
				Debug.LogError("[CampaignVanHub] Timer completion restored, but objective completion could not be restored.", this);
				return false;
			}
			AwardCompletionOnceServer();
			return true;
		}

		private bool ValidateConsoleRequestServer(ulong sender, bool requireHost, out PhysicsPlayerController player)
		{
			player = null;
			if (!base.IsServer || base.NetworkManager == null || consoleCollider == null || (requireHost && sender != 0L) || !base.NetworkManager.ConnectedClients.TryGetValue(sender, out var value) || value.PlayerObject == null || !value.PlayerObject.IsSpawned || value.PlayerObject.OwnerClientId != sender || !value.PlayerObject.TryGetComponent<PhysicsPlayerController>(out player) || !player.enabled)
			{
				return false;
			}
			Vector3 serverEyePosition = player.ServerEyePosition;
			Vector3 vector = ((consolePoint != null) ? consolePoint.position : consoleCollider.bounds.center);
			Vector3 b = consoleCollider.ClosestPoint(serverEyePosition);
			float magnitude = (vector - serverEyePosition).magnitude;
			if (!IsFinite(serverEyePosition) || !IsFinite(vector) || !float.IsFinite(magnitude) || magnitude < 0.05f)
			{
				return false;
			}
			float num = Vector3.Distance(serverEyePosition, b);
			if (num > 40f)
			{
				Debug.Log($"[CampaignVanHub] Console request rejected: eye {num:0.00}m from " + $"console, session limit {40f:0.00}m.", this);
				return false;
			}
			return true;
		}

		public bool RefreshBoardingCountsServer()
		{
			if (!base.IsServer || !base.IsSpawned || base.NetworkObject == null || !base.NetworkObject.IsSpawned || base.NetworkManager == null || boardingVolume == null)
			{
				return false;
			}
			int num = GameNetworkSession.CountPlayableClients(base.NetworkManager);
			int num2 = 0;
			foreach (KeyValuePair<ulong, NetworkClient> connectedClient in base.NetworkManager.ConnectedClients)
			{
				NetworkClient value = connectedClient.Value;
				if (!(value?.PlayerObject == null) && value.PlayerObject.IsSpawned && value.PlayerObject.OwnerClientId == connectedClient.Key && value.PlayerObject.TryGetComponent<PhysicsPlayerController>(out var component) && !(component.Body == null) && ContainsWorldPoint(boardingVolume, component.Body.worldCenterOfMass))
				{
					num2++;
				}
			}
			networkConnectedPlayers.Value = Mathf.Clamp(num, 0, 4);
			networkPlayersAboard.Value = Mathf.Clamp(num2, 0, networkConnectedPlayers.Value);
			return num > 0;
		}

		public bool IsPointAboardServer(Vector3 worldPoint)
		{
			if (base.IsServer && boardingVolume != null)
			{
				return ContainsWorldPoint(boardingVolume, worldPoint);
			}
			return false;
		}

		public static bool ContainsWorldPoint(BoxCollider box, Vector3 worldPoint)
		{
			if (box == null || !IsFinite(worldPoint))
			{
				return false;
			}
			Vector3 vector = box.transform.InverseTransformPoint(worldPoint) - box.center;
			Vector3 vector2 = box.size * 0.5f;
			if (Mathf.Abs(vector.x) <= vector2.x && Mathf.Abs(vector.y) <= vector2.y)
			{
				return Mathf.Abs(vector.z) <= vector2.z;
			}
			return false;
		}

		private bool IsOwnerAimingAtConsole(PhysicsPlayerController player)
		{
			Camera camera = ((player != null) ? player.ViewCamera : null);
			if (camera == null || consoleCollider == null)
			{
				return false;
			}
			return HasClearConsoleRay(camera.transform.position, camera.transform.forward, maximumInteractionDistance, player.transform);
		}

		private bool IsOwnerInConsoleRangeAndView(PhysicsPlayerController player)
		{
			Camera camera = ((player != null) ? player.ViewCamera : null);
			if (camera == null || consoleCollider == null)
			{
				return false;
			}
			return Vector3.Distance(camera.transform.position, consoleCollider.ClosestPoint(camera.transform.position)) <= maximumInteractionDistance + 0.35f;
		}

		private bool HasClearConsoleRay(Vector3 origin, Vector3 direction, float distance, Transform requester)
		{
			int num = Physics.RaycastNonAlloc(origin, direction, lineOfSightHits, distance, interactionLayers, QueryTriggerInteraction.Collide);
			float num2 = float.PositiveInfinity;
			Collider collider = null;
			for (int i = 0; i < num; i++)
			{
				Collider collider2 = lineOfSightHits[i].collider;
				if (!(collider2 == null) && (!(requester != null) || (!(collider2.transform == requester) && !collider2.transform.IsChildOf(requester))) && !(lineOfSightHits[i].distance >= num2))
				{
					num2 = lineOfSightHits[i].distance;
					collider = collider2;
				}
			}
			if (collider != null)
			{
				if (!(collider == consoleCollider))
				{
					return collider.transform.IsChildOf(consoleCollider.transform);
				}
				return true;
			}
			return false;
		}

		private void OpenLocalConsole(PhysicsPlayerController player)
		{
			if (!(localConsolePlayer == player))
			{
				CloseLocalConsole();
				localConsolePlayer = player;
				player.SetMenuInputMode(active: true);
				ConsoleOpened?.Invoke();
				Changed?.Invoke();
			}
		}

		private void ResetPlayersIntoVanServer()
		{
			if (base.IsServer)
			{
				PhysicsPlayerController[] array = UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None);
				for (int i = 0; i < array.Length; i++)
				{
					array[i].ResetToSpawnServer();
				}
			}
		}

		public bool StartJobTimerAfterArrivalServer()
		{
			if (!base.IsServer || serverTimerStartedForArrival || Phase != VanDeparturePhase.ParkedLocked || levelTimer == null)
			{
				return false;
			}
			serverTimerStartedForArrival = levelTimer.RestartRunServer();
			if (serverTimerStartedForArrival)
			{
				TryRestoreRunningClockServer();
				CompetitiveRace.Active?.BeginServer();
			}
			return serverTimerStartedForArrival;
		}

		private bool TryRestoreRunningClockServer()
		{
			if (!base.IsServer || runState == null || !runState.HasSelectedSlot || levelRuntime == null || runState.IsDeveloperPreviewActive || levelTimer == null || !levelTimer.IsSpawned || runState.CurrentLevelIndex != levelRuntime.LevelIndex || runState.IsLevelCompleted(levelRuntime.LevelIndex))
			{
				return false;
			}
			double selectedRunClockSeconds = runState.SelectedRunClockSeconds;
			if (selectedRunClockSeconds <= 0.5)
			{
				return false;
			}
			return levelTimer.RestoreRunningElapsedServer(selectedRunClockSeconds);
		}

		private void SetPhaseServer(VanDeparturePhase phase)
		{
			if (base.IsServer)
			{
				networkPhase.Value = phase;
				networkPhaseStartedAt.Value = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
				ApplyPresentation();
				Changed?.Invoke();
			}
		}

		private void ApplyPresentation()
		{
			float num;
			switch (Phase)
			{
			case VanDeparturePhase.ClosingDoors:
				num = 1f - Mathf.Clamp01((float)(GetPhaseElapsed() / (double)doorAnimationSeconds));
				break;
			case VanDeparturePhase.LoadingNextJob:
			case VanDeparturePhase.ArrivedClosed:
			case VanDeparturePhase.ParkedClosed:
				num = 0f;
				break;
			case VanDeparturePhase.OpeningDoors:
				num = Mathf.Clamp01((float)(GetPhaseElapsed() / (double)doorAnimationSeconds));
				break;
			default:
				num = 1f;
				break;
			}
			float openAmount = Mathf.Max(num, returnDoorOpening);
			ApplyDoorPose(openAmount);
		}

		private void ApplyLocalTravelInputLock()
		{
			VanDeparturePhase phase = Phase;
			bool flag = phase == VanDeparturePhase.ClosingDoors || phase == VanDeparturePhase.LoadingNextJob || phase == VanDeparturePhase.ArrivedClosed || (sessionDirector != null && sessionDirector.IsTransitionInProgress);
			if (localTravelPlayer == null)
			{
				PhysicsPlayerController.CopySpawnedPlayers(travelPlayerCandidates);
				for (int i = 0; i < travelPlayerCandidates.Count; i++)
				{
					if (travelPlayerCandidates[i].IsOwner)
					{
						localTravelPlayer = travelPlayerCandidates[i];
						hasAppliedLocalTravelLock = false;
						break;
					}
				}
			}
			if (localTravelPlayer != null && (!hasAppliedLocalTravelLock || appliedLocalTravelLock != flag))
			{
				localTravelPlayer.SetTransitionInputMode(flag);
				hasAppliedLocalTravelLock = true;
				appliedLocalTravelLock = flag;
			}
		}

		private void ApplyDoorPose(float openAmount)
		{
			if (leftDoorPivot != null)
			{
				Vector3 localEulerAngles = leftDoorPivot.localEulerAngles;
				float num = Mathf.LerpAngle(closedLeftYaw, openLeftYaw, openAmount);
				if (Mathf.Abs(Mathf.DeltaAngle(localEulerAngles.y, num)) > 0.0001f)
				{
					localEulerAngles.y = num;
					leftDoorPivot.localEulerAngles = localEulerAngles;
				}
			}
			if (rightDoorPivot != null)
			{
				Vector3 localEulerAngles2 = rightDoorPivot.localEulerAngles;
				float num2 = Mathf.LerpAngle(closedRightYaw, openRightYaw, openAmount);
				if (Mathf.Abs(Mathf.DeltaAngle(localEulerAngles2.y, num2)) > 0.0001f)
				{
					localEulerAngles2.y = num2;
					rightDoorPivot.localEulerAngles = localEulerAngles2;
				}
			}
		}

		private double GetPhaseElapsed()
		{
			if (base.NetworkManager != null && base.IsSpawned)
			{
				return Math.Max(0.0, base.NetworkManager.ServerTime.Time - networkPhaseStartedAt.Value);
			}
			return 0.0;
		}

		private bool IsAuthoritativelyComplete()
		{
			if (IsNeedleSearchMode)
			{
				if (needleSearchDirector != null)
				{
					return needleSearchDirector.IsVictory;
				}
				return false;
			}
			if (!(levelCoordinator != null) || !levelCoordinator.IsComplete)
			{
				if (levelTimer != null)
				{
					return levelTimer.IsCompleted;
				}
				return false;
			}
			return true;
		}

		private bool CanOpenDoorsFromLeverServer()
		{
			if (base.IsServer)
			{
				return Phase == VanDeparturePhase.ParkedClosed;
			}
			return false;
		}

		private bool IsArrivalGloballyReady()
		{
			if (base.NetworkManager == null || !base.NetworkManager.IsListening || base.NetworkManager.SceneManager == null || !base.NetworkManager.NetworkConfig.EnableSceneManagement)
			{
				return true;
			}
			if ((object)sessionDirector == null)
			{
				sessionDirector = CampaignSessionDirector.Instance;
			}
			if (sessionDirector != null)
			{
				return sessionDirector.IsCurrentSceneReadyForVan;
			}
			return false;
		}

		private bool AcceptRequestSequence(ulong sender, uint sequence)
		{
			lastServerRequestSequence.TryGetValue(sender, out var value);
			if (sequence == 0 || (int)(sequence - value) <= 0)
			{
				return false;
			}
			lastServerRequestSequence[sender] = sequence;
			return true;
		}

		private bool TryFindProduct(string productId, out CampaignVanShopProduct product, out int productIndex)
		{
			for (int i = 0; i < products.Length; i++)
			{
				if (string.Equals(products[i].ProductId, productId, StringComparison.Ordinal))
				{
					product = products[i];
					productIndex = i;
					return true;
				}
			}
			product = default;
			productIndex = -1;
			return false;
		}

		private string GetLevelScopedPurchaseKey(string productId)
		{
			string text = ((levelRuntime != null && levelRuntime.Campaign != null) ? levelRuntime.Campaign.CampaignId : "campaign");
			int num = ((levelRuntime != null) ? levelRuntime.LevelIndex : 0);
			string text2 = ((levelRuntime != null && levelRuntime.Campaign != null && levelRuntime.Campaign.TryGetLevel(num, out var level)) ? level.LevelId : $"level-{num + 1:00}");
			int num2 = ((runState != null) ? runState.ActiveGenerationVersion : 0);
			return $"job-stock:{text}:{text2}:run-{num2}:{productId}";
		}

		private string GetPurchaseKey(CampaignVanShopProduct product)
		{
			if (!product.PersistentUnlock)
			{
				return GetLevelScopedPurchaseKey(product.ProductId);
			}
			return "van-upgrade:" + product.ProductId;
		}

		private void HydratePurchasedStockServer()
		{
			if (!base.IsServer || runState == null)
			{
				return;
			}
			int num = 0;
			for (int i = 0; i < products.Length; i++)
			{
				CampaignVanShopProduct product = products[i];
				int persistentStockCount = runState.GetPersistentStockCount(GetPurchaseKey(product));
				for (int j = 0; j < persistentStockCount; j++)
				{
					int num2 = FindRandomAvailableStockIndexServer(product.ProductId);
					if (num2 < 0)
					{
						break;
					}
					if (stock[num2].IsInstalledUpgrade)
					{
						if (!TryIssueCraneBlueprintServer())
						{
							Transform installedPose = stock[num2].InstalledPose;
							if (installedPose != null && stock[num2].MaterializeServer(GroundedInstalledPose(stock[num2], installedPose)))
							{
								networkPurchasedMask.Value |= (ulong)(1L << num2);
							}
						}
						continue;
					}
					Pose pose;
					if (IsAirdropStock(stock[num2], product))
					{
						pose = GetOutdoorDeliveryPose(stock[num2], num++, airborne: false);
					}
					else if (!TryResolveFreeSupplySpawnPose(num2, out pose))
					{
						break;
					}
					if (stock[num2].MaterializeServer(pose))
					{
						networkPurchasedMask.Value |= (ulong)(1L << num2);
					}
				}
			}
			RefreshOwnedQuantitiesServer();
		}

		private void PrepareAutomaticRoundStockServer()
		{
			if (!base.IsServer)
			{
				return;
			}
			CancelAutomaticRoundSupplyServer();
			bool flag = UsesAuthoredRoundPropPlacement();
			int num = 0;
			int num2 = 0;
			int num3 = Mathf.Min(stock.Length, 63);
			for (int i = 0; i < num3; i++)
			{
				CampaignVanStockItem campaignVanStockItem = stock[i];
				if (campaignVanStockItem == null || (!campaignVanStockItem.IsAutomaticRoundProp && !campaignVanStockItem.IsRequiredObjective))
				{
					continue;
				}
				if (campaignVanStockItem.IsMaterialized)
				{
					campaignVanStockItem.ResetStockServer();
				}
				if (campaignVanStockItem.IsRequiredObjective)
				{
					campaignVanStockItem.MaterializeServer(GetRequiredMissionCargoVanPose(num++));
				}
				else if (flag && campaignVanStockItem.IsAutomaticRoundProp)
				{
					int ordinal = num2++;
					if (!campaignVanStockItem.MaterializeAtAuthoredPoseServer() && !campaignVanStockItem.MaterializeServer(GetAutomaticSupplyPose(campaignVanStockItem, ordinal)))
					{
						Debug.LogError("Could not restore authored round prop '" + campaignVanStockItem.ProductId + "'.", campaignVanStockItem);
					}
				}
			}
			networkRoundSupplyDelivered.Value = IsNeedleSearchMode | flag;
		}

		private bool UsesAuthoredRoundPropPlacement()
		{
			ProceduralCampaignLevel proceduralCampaignLevel = ProceduralCampaignLevel.FindForScene(this);
			if (proceduralCampaignLevel != null)
			{
				return proceduralCampaignLevel.UsesAuthoredSceneLayout;
			}
			return false;
		}

		private Pose GetRequiredModuleVanPose()
		{
			return GetRequiredMissionCargoVanPose(0);
		}

		public Pose GetRequiredMissionCargoVanPose(int objectiveOrdinal)
		{
			int num = Mathf.Max(0, objectiveOrdinal);
			Vector3 position = RequiredModuleVanLocalPosition + RequiredMissionCargoLocalSpacing * num;
			return new Pose(base.transform.TransformPoint(position), base.transform.rotation);
		}

		public Pose GetNeedleToolVanPose(int toolOrdinal)
		{
			return GetNeedleToolVanPose(HayTool.None, toolOrdinal);
		}

		public Pose GetNeedleToolVanPose(HayTool tool, int toolOrdinal)
		{
			if (cachedInventoryShelf == null)
			{
				cachedInventoryShelf = GetComponentInChildren<VanInventoryShelf>(includeInactive: true);
			}
			if (cachedInventoryShelf != null && cachedInventoryShelf.TryGetItemPose(tool, toolOrdinal, out var pose))
			{
				return pose;
			}
			int num = ((toolOrdinal == int.MinValue) ? int.MaxValue : Mathf.Abs(toolOrdinal));
			int num2 = num % NeedleToolVanLocalPositions.Length;
			int num3 = num / NeedleToolVanLocalPositions.Length;
			Vector3 position = NeedleToolVanLocalPositions[num2] + Vector3.up * ((float)num3 * 0.62f);
			return new Pose(base.transform.TransformPoint(position), base.transform.rotation);
		}

		public Pose GetNeedleVehicleParkingPose(int vehicleOrdinal)
		{
			int num = Mathf.Max(0, vehicleOrdinal);
			int num2 = num % 3;
			int num3 = num / 3;
			Vector3 position = new Vector3((float)(num2 - 1) * 1.8f, 0f, -5.45f - (float)num3 * 2.2f);
			Vector3 vector = base.transform.TransformPoint(position);
			float num4 = base.transform.position.y;
			bool flag = false;
			Terrain[] activeTerrains = Terrain.activeTerrains;
			foreach (Terrain terrain in activeTerrains)
			{
				if (!(terrain == null) && !(terrain.terrainData == null) && terrain.enabled)
				{
					Vector3 position2 = terrain.transform.position;
					Vector3 size = terrain.terrainData.size;
					if (!(vector.x < position2.x) && !(vector.z < position2.z) && !(vector.x > position2.x + size.x) && !(vector.z > position2.z + size.z))
					{
						num4 = position2.y + terrain.SampleHeight(vector);
						flag = true;
						break;
					}
				}
			}
			if (!flag)
			{
				RaycastHit[] array = Physics.RaycastAll(vector + Vector3.up * 8f, Vector3.down, 20f, -1, QueryTriggerInteraction.Ignore);
				Array.Sort(array, (RaycastHit left, RaycastHit right) => left.distance.CompareTo(right.distance));
				for (int num5 = 0; num5 < array.Length; num5++)
				{
					Collider collider = array[num5].collider;
					if (!(collider == null) && !(collider.transform == base.transform) && !collider.transform.IsChildOf(base.transform))
					{
						Rigidbody attachedRigidbody = collider.attachedRigidbody;
						if (!(attachedRigidbody != null) || attachedRigidbody.isKinematic)
						{
							num4 = array[num5].point.y;
							flag = true;
							break;
						}
					}
				}
			}
			vector.y = num4 + 0.02f;
			return new Pose(vector, base.transform.rotation);
		}

		private Pose GetAutomaticSupplyPose(CampaignVanStockItem item, int ordinal)
		{
			return GetOutdoorDeliveryPose(item, ordinal, airborne: false);
		}

		private IEnumerator DeliverAutomaticRoundStockServer()
		{
			if (IsNeedleSearchMode)
			{
				if (base.IsServer)
				{
					networkRoundSupplyDelivered.Value = true;
				}
			}
			else
			{
				if (!base.IsServer || serverRoundSupplyRoutineRunning || networkRoundSupplyDelivered.Value)
				{
					yield break;
				}
				serverRoundSupplyRoutineRunning = true;
				yield return new WaitForSecondsRealtime(2.75f);
				if (base.IsServer)
				{
					VanDeparturePhase phase = Phase;
					if (phase != VanDeparturePhase.ParkedClosed && phase != VanDeparturePhase.ClosingDoors && phase != VanDeparturePhase.LoadingNextJob && phase != VanDeparturePhase.ArrivedClosed)
					{
						while (base.IsServer && IsSupplyPlaneWeatherBlocked)
						{
							yield return null;
						}
						if (!base.IsServer)
						{
							yield break;
						}
						while (base.IsServer && (OrderPhase == VanOrderPhase.Delivering || (networkRewardFlybyAt.Value > 0.0 && GetServerTime() <= networkRewardFlybyAt.Value + 18.0)))
						{
							yield return null;
						}
						if (!base.IsServer)
						{
							yield break;
						}
						List<int> supplyIndices = new List<int>();
						int num = Mathf.Min(stock.Length, 63);
						for (int i = 0; i < num; i++)
						{
							CampaignVanStockItem campaignVanStockItem = stock[i];
							if (campaignVanStockItem != null && !campaignVanStockItem.IsMaterialized && campaignVanStockItem.IsAutomaticRoundProp)
							{
								supplyIndices.Add(i);
							}
						}
						if (supplyIndices.Count == 0)
						{
							networkRoundSupplyDelivered.Value = true;
							serverRoundSupplyRoutineRunning = false;
							serverRoundSupplyRoutine = null;
							yield break;
						}
						networkRoundSupplyFlybyAt.Value = GetServerTime();
						List<Pose> landingPoses = new List<Pose>(supplyIndices.Count);
						List<double> releaseAt = new List<double>(supplyIndices.Count);
						for (int j = 0; j < supplyIndices.Count; j++)
						{
							Pose automaticSupplyPose = GetAutomaticSupplyPose(stock[supplyIndices[j]], j);
							landingPoses.Add(automaticSupplyPose);
							float num2 = FindClosestFlybyTimeNormalized(automaticSupplyPose.position);
							releaseAt.Add(networkRoundSupplyFlybyAt.Value + (double)(num2 * 18f));
						}
						List<int> dropOrder = new List<int>(supplyIndices.Count);
						for (int k = 0; k < supplyIndices.Count; k++)
						{
							dropOrder.Add(k);
						}
						dropOrder.Sort((int left, int right) => releaseAt[left].CompareTo(releaseAt[right]));
						int totalBatches = CountPlaneBatches(dropOrder.Count);
						GetCertifiedPlaneReleaseWindow(out var firstReleaseNormalized, out var lastReleaseNormalized);
						int batchIndex = 0;
						int order = 0;
						while (base.IsServer && order < dropOrder.Count)
						{
							int batchCount = SelectPlaneBatchSize(dropOrder.Count - order);
							float flyby01 = EvaluateBatchReleaseNormalized(batchIndex, totalBatches, firstReleaseNormalized, lastReleaseNormalized);
							while (base.IsServer && (IsSupplyPlaneWeatherBlocked || GetServerTime() < networkRoundSupplyFlybyAt.Value + (double)(flyby01 * 18f)))
							{
								yield return null;
							}
							if (!base.IsServer)
							{
								yield break;
							}
							for (int num3 = 0; num3 < batchCount; num3++)
							{
								int index = dropOrder[order + num3];
								CampaignVanStockItem campaignVanStockItem2 = stock[supplyIndices[index]];
								Pose pose = landingPoses[index];
								Pose planeRearDropPose = GetPlaneRearDropPose(flyby01, pose, num3, batchCount);
								if (campaignVanStockItem2 != null && campaignVanStockItem2.MaterializeServer(planeRearDropPose, pose))
								{
									campaignVanStockItem2.ApplyDeliveryVelocityServer(GetPlanePayloadExitVelocity(flyby01, num3, batchCount));
								}
							}
							order += batchCount;
							batchIndex++;
						}
						while (base.IsServer && (IsSupplyPlaneWeatherBlocked || GetServerTime() < networkRoundSupplyFlybyAt.Value + 18.0))
						{
							yield return null;
						}
						if (base.IsServer)
						{
							networkRoundSupplyFlybyAt.Value = 0.0;
							networkRoundSupplyDelivered.Value = true;
							serverRoundSupplyRoutineRunning = false;
							serverRoundSupplyRoutine = null;
							Changed?.Invoke();
						}
						yield break;
					}
				}
				serverRoundSupplyRoutineRunning = false;
				serverRoundSupplyRoutine = null;
			}
		}

		private void CancelAutomaticRoundSupplyServer()
		{
			if (base.IsServer)
			{
				if (serverRoundSupplyRoutine != null)
				{
					StopCoroutine(serverRoundSupplyRoutine);
					serverRoundSupplyRoutine = null;
				}
				serverRoundSupplyRoutineRunning = false;
				networkRoundSupplyFlybyAt.Value = 0.0;
			}
		}

		private int CalculateRoundPropValue(bool useStartingValue)
		{
			int num = 0;
			int num2 = Mathf.Min(stock.Length, 63);
			for (int i = 0; i < num2; i++)
			{
				CampaignVanStockItem campaignVanStockItem = stock[i];
				if (!(campaignVanStockItem == null) && campaignVanStockItem.IsAutomaticRoundProp && campaignVanStockItem.IsMaterialized)
				{
					num += (useStartingValue ? campaignVanStockItem.StartingRoundValue : campaignVanStockItem.RemainingRoundValue);
				}
			}
			return Mathf.Max(0, num);
		}

		private int GetOwnedUnclaimedCount(CampaignVanShopProduct product)
		{
			int num = 0;
			if (TryFindProduct(product.ProductId, out var _, out var productIndex) && productIndex >= 0 && productIndex < networkOwnedQuantities.Count)
			{
				num = Mathf.Max(0, networkOwnedQuantities[productIndex]);
			}
			else if (runState != null)
			{
				num = Math.Max(0, runState.GetPersistentStockCount(GetPurchaseKey(product)));
			}
			int num2 = CountMaterializedStock(product.ProductId);
			return Math.Max(0, num - num2);
		}

		private int CountMaterializedStock(string productId)
		{
			int num = 0;
			int num2 = Mathf.Min(stock.Length, 63);
			for (int i = 0; i < num2; i++)
			{
				if (stock[i] != null && stock[i].IsMaterialized && (networkPurchasedMask.Value & (ulong)(1L << i)) != 0L && string.Equals(stock[i].ProductId, productId, StringComparison.Ordinal))
				{
					num++;
				}
			}
			return num;
		}

		private ulong BuildPersistentOwnedProductMaskServer()
		{
			if (!base.IsServer || runState == null)
			{
				return 0uL;
			}
			ulong num = 0uL;
			int num2 = Mathf.Min(products.Length, 63);
			for (int i = 0; i < num2; i++)
			{
				CampaignVanShopProduct product = products[i];
				int num3 = ((i < networkOwnedQuantities.Count) ? Mathf.Max(0, networkOwnedQuantities[i]) : runState.GetPersistentStockCount(GetPurchaseKey(product)));
				if (product.PersistentUnlock && num3 > 0)
				{
					num |= (ulong)(1L << i);
				}
			}
			return num;
		}

		private void ReassertStockPresentation()
		{
			for (int i = 0; i < stock.Length; i++)
			{
				stock[i]?.ReassertReplicatedState();
			}
		}

		private int FindAvailableStockIndex(string productId)
		{
			return FindAvailableStockIndex(productId, null);
		}

		private int FindAvailableStockIndex(string productId, ISet<int> excluded)
		{
			int num = Mathf.Min(stock.Length, 63);
			for (int i = 0; i < num; i++)
			{
				if (stock[i] != null && !stock[i].IsMaterialized && (excluded == null || !excluded.Contains(i)) && (networkPurchasedMask.Value & (ulong)(1L << i)) == 0L && string.Equals(stock[i].ProductId, productId, StringComparison.Ordinal))
				{
					return i;
				}
			}
			return -1;
		}

		private int FindRandomAvailableStockIndexServer(string productId, ISet<int> excluded = null)
		{
			int num = Mathf.Min(stock.Length, 63);
			int result = -1;
			int num2 = 0;
			for (int i = 0; i < num; i++)
			{
				if (!(stock[i] == null) && !stock[i].IsMaterialized && (excluded == null || !excluded.Contains(i)) && (networkPurchasedMask.Value & (ulong)(1L << i)) == 0L && string.Equals(stock[i].ProductId, productId, StringComparison.Ordinal))
				{
					num2++;
					if (UnityEngine.Random.Range(0, num2) == 0)
					{
						result = i;
					}
				}
			}
			return result;
		}

		private int CountAvailableStock(string productId)
		{
			if (IsNeedleSearchMode && TryGetNeedleTool(productId, out var tool))
			{
				if (!needleSearchDirector.IsToolPurchased(tool))
				{
					return 1;
				}
				return 0;
			}
			int num = 0;
			int num2 = Mathf.Min(stock.Length, 63);
			for (int i = 0; i < num2; i++)
			{
				if (stock[i] != null && !stock[i].IsMaterialized && (networkPurchasedMask.Value & (ulong)(1L << i)) == 0L && string.Equals(stock[i].ProductId, productId, StringComparison.Ordinal))
				{
					num++;
				}
			}
			return num;
		}

		private bool TryResolveFreeSupplySpawnPose(int stockIndex, out Pose pose)
		{
			pose = default;
			if (supplySpawns.Length == 0 || stockIndex < 0 || stockIndex >= stock.Length || stock[stockIndex] == null)
			{
				return false;
			}
			int num = 0;
			int preferredSupplyMarkerIndex = stock[stockIndex].PreferredSupplyMarkerIndex;
			if (preferredSupplyMarkerIndex >= 0)
			{
				VanSupplySpawnMarker marker = FindSupplySpawn(preferredSupplyMarkerIndex);
				if (TryResolvePackedSupplyPose(stockIndex, marker, out pose))
				{
					return true;
				}
			}
			else
			{
				for (int i = 0; i < stockIndex; i++)
				{
					if (stock[i] != null && stock[i].IsMaterialized && stock[i].HandheldItem != null)
					{
						num++;
					}
				}
			}
			for (int j = 0; j < supplySpawns.Length; j++)
			{
				int num2 = (num + j) % supplySpawns.Length;
				if (preferredSupplyMarkerIndex < 0 || num2 != preferredSupplyMarkerIndex)
				{
					VanSupplySpawnMarker vanSupplySpawnMarker = FindSupplySpawn(num2);
					if ((object)vanSupplySpawnMarker == null)
					{
						vanSupplySpawnMarker = supplySpawns[num2];
					}
					if (TryResolvePackedSupplyPose(stockIndex, vanSupplySpawnMarker, out pose))
					{
						return true;
					}
				}
			}
			return false;
		}

		private bool TryResolvePackedSupplyPose(int stockIndex, VanSupplySpawnMarker marker, out Pose pose)
		{
			pose = default;
			if (marker == null || stockIndex < 0 || stockIndex >= stock.Length || stock[stockIndex] == null)
			{
				return false;
			}
			float centerwardSign = ((marker.transform.localPosition.z > 0.1f) ? (-1f) : ((marker.transform.localPosition.z < -0.1f) ? 1f : 1f));
			int num = 54;
			for (int i = 0; i < num; i++)
			{
				Vector3 supplyRackPackingOffset = GetSupplyRackPackingOffset(i, centerwardSign);
				Pose pose2 = new Pose(marker.transform.position + marker.transform.rotation * supplyRackPackingOffset, marker.transform.rotation);
				if (stock[stockIndex].CanMaterializeAt(pose2))
				{
					pose = pose2;
					return true;
				}
			}
			return false;
		}

		public static Vector3 GetSupplyRackPackingOffset(int ordinal, float centerwardSign)
		{
			int num = Mathf.Max(0, ordinal);
			int num2 = num / 9;
			int num3 = num % 9;
			int num4 = (num3 + 1) / 2;
			float num5 = ((num3 == 0) ? 0f : ((num3 % 2 == 1) ? Mathf.Sign(centerwardSign) : (0f - Mathf.Sign(centerwardSign))));
			return new Vector3(0f, (float)num2 * 0.14f, (float)num4 * 0.22f * num5);
		}

		private VanSupplySpawnMarker FindSupplySpawn(int markerIndex)
		{
			for (int i = 0; i < supplySpawns.Length; i++)
			{
				if (supplySpawns[i] != null && supplySpawns[i].Index == markerIndex)
				{
					return supplySpawns[i];
				}
			}
			return null;
		}

		private bool TrySubmitCartServer(out string failure)
		{
			failure = string.Empty;
			if (!base.IsServer || IsTransitionMaskActive || runState == null || !runState.HasSelectedSlot)
			{
				failure = "The van computer cannot place an order right now.";
				return false;
			}
			if (runState.IsDeveloperPreviewActive)
			{
				EnsureCartSizeServer();
				int[] array = new int[products.Length];
				int[] array2 = new int[products.Length];
				int num = 0;
				int num2 = 0;
				for (int i = 0; i < products.Length; i++)
				{
					int num3 = Mathf.Clamp(networkCartQuantities[i], 0, 99);
					if (num3 != 0)
					{
						int num4 = CountAvailableStock(products[i].ProductId);
						if (num3 > num4)
						{
							failure = $"Only {num4} {products[i].DisplayName} item(s) are available.";
							return false;
						}
						if (IsPlaneDeliveredProduct(i))
						{
							array[i] = num3;
							num = SaturatingAddCost(num, num3, 1);
						}
						else
						{
							array2[i] = num3;
							num2 = SaturatingAddCost(num2, num3, 1);
						}
					}
				}
				if (num + num2 <= 0)
				{
					failure = "Add something to the cart before ordering.";
					return false;
				}
				if (num > 0 && (HasPendingOrder || IsRoundSupplyPending))
				{
					failure = "The supply plane is already busy. Order plane supplies again after this delivery.";
					return false;
				}
				MaterializeInstantOrderServer(array2);
				if (num > 0)
				{
					serverPendingOrderQuantities = array;
					networkOrderItemCount.Value = num;
					networkOrderTotal.Value = 0;
					networkOrderSerial.Value++;
					networkOrderHasAirdrop.Value = PreviewOrderHasAirdrop(array);
					float num5 = Mathf.Lerp(minimumOrderDelaySeconds, maximumOrderDelaySeconds, (float)(networkOrderSerial.Value & 0xFFFF) / 65535f);
					networkOrderReadyAt.Value = GetServerTime() + (double)num5;
					networkOrderPhase.Value = VanOrderPhase.AwaitingFlyby;
				}
				ClearCartServer();
				Changed?.Invoke();
				return true;
			}
			EnsureCartSizeServer();
			List<CampaignStockPurchase> list = new List<CampaignStockPurchase>();
			int[] array3 = new int[products.Length];
			int[] array4 = new int[products.Length];
			int num6 = 0;
			int num7 = 0;
			long num8 = 0L;
			long num9 = 0L;
			for (int j = 0; j < products.Length; j++)
			{
				int num10 = Mathf.Clamp(networkCartQuantities[j], 0, 99);
				if (num10 != 0)
				{
					CampaignVanShopProduct product = products[j];
					int num11 = CountAvailableStock(product.ProductId);
					if (num10 > num11)
					{
						failure = $"Only {num11} {product.DisplayName} item(s) are available.";
						return false;
					}
					int ownedUnclaimedCount = GetOwnedUnclaimedCount(product);
					int num12 = Mathf.Max(0, num10 - ownedUnclaimedCount);
					if (product.PersistentUnlock && num12 > 0 && runState.GetPersistentStockCount(GetPurchaseKey(product)) > 0)
					{
						failure = product.DisplayName + " is already owned.";
						return false;
					}
					if (IsPlaneDeliveredProduct(j))
					{
						array3[j] = num10;
						num6 = SaturatingAddCost(num6, num10, 1);
						num9 += (long)num12 * (long)product.Price;
					}
					else
					{
						array4[j] = num10;
						num7 = SaturatingAddCost(num7, num10, 1);
					}
					num8 += (long)num12 * (long)product.Price;
					if (num8 > int.MaxValue || num8 > runState.Money)
					{
						failure = "The crew bank cannot afford this cart.";
						return false;
					}
					if (num12 > 0)
					{
						list.Add(new CampaignStockPurchase(GetPurchaseKey(product), num12, product.Price));
					}
				}
			}
			if (num6 + num7 <= 0)
			{
				failure = "Add something to the cart before ordering.";
				return false;
			}
			if (num6 > 0 && (HasPendingOrder || IsRoundSupplyPending))
			{
				failure = "The supply plane is already busy. Equipment still delivers instantly.";
				return false;
			}
			if (list.Count > 0 && !runState.TryPurchasePersistentStockBatch(list))
			{
				failure = "The order could not be saved, so no money was taken.";
				return false;
			}
			RefreshOwnedQuantitiesServer();
			networkPersistentOwnedProductMask.Value = BuildPersistentOwnedProductMaskServer();
			networkCrewBank.Value = Mathf.Max(0, runState.Money);
			MaterializeInstantOrderServer(array4);
			if (num6 > 0)
			{
				serverPendingOrderQuantities = array3;
				networkOrderItemCount.Value = num6;
				networkOrderTotal.Value = (int)num9;
				networkOrderSerial.Value++;
				bool flag = false;
				for (int k = 0; k < array3.Length; k++)
				{
					if (flag)
					{
						break;
					}
					if (array3[k] > 0)
					{
						int num13 = FindAvailableStockIndex(products[k].ProductId);
						flag = num13 >= 0 && IsAirdropStock(stock[num13], products[k]);
					}
				}
				networkOrderHasAirdrop.Value = flag;
				float t = (float)((networkOrderSerial.Value ^ (uint)(runState.ActiveGenerationVersion * 486187739) ^ (uint)((levelRuntime != null) ? levelRuntime.LevelIndex : 0)) & 0xFFFF) / 65535f;
				float num14 = Mathf.Lerp(minimumOrderDelaySeconds, maximumOrderDelaySeconds, t);
				networkOrderReadyAt.Value = GetServerTime() + (double)num14;
				networkOrderPhase.Value = VanOrderPhase.AwaitingFlyby;
			}
			ClearCartServer();
			Changed?.Invoke();
			return true;
		}

		private bool TrySubmitNeedleToolCartServer(ulong clientId, out string failure)
		{
			failure = string.Empty;
			if (!base.IsServer || IsTransitionMaskActive || needleSearchDirector == null)
			{
				failure = "The van computer cannot place an order right now.";
				return false;
			}
			EnsureCartSizeServer();
			ushort num = 0;
			for (int i = 0; i < products.Length && i < networkCartQuantities.Count; i++)
			{
				if (Mathf.Clamp(networkCartQuantities[i], 0, 1) != 0)
				{
					if (!TryGetNeedleTool(products[i].ProductId, out var tool))
					{
						failure = "That cart contains an unavailable item.";
						return false;
					}
					num |= HaystackDirector.PurchaseMaskBit(tool);
				}
			}
			if (num == 0)
			{
				failure = "Add something to the cart before ordering.";
				return false;
			}
			if (!needleSearchDirector.TryPurchaseToolMaskServer(clientId, num, out failure))
			{
				return false;
			}
			ClearCartServer();
			Changed?.Invoke();
			return true;
		}

		private bool IsPlaneDeliveredProduct(int productIndex)
		{
			if (productIndex < 0 || productIndex >= products.Length)
			{
				return false;
			}
			int num = FindAvailableStockIndex(products[productIndex].ProductId);
			if (num >= 0)
			{
				return IsAirdropStock(stock[num], products[productIndex]);
			}
			return false;
		}

		public bool CartRequestsPlaneDelivery()
		{
			int num = Mathf.Min(products.Length, networkCartQuantities.Count);
			for (int i = 0; i < num; i++)
			{
				if (networkCartQuantities[i] > 0 && IsPlaneDeliveredProduct(i))
				{
					return true;
				}
			}
			return false;
		}

		private void MaterializeInstantOrderServer(int[] quantities)
		{
			if (!base.IsServer || quantities == null)
			{
				return;
			}
			int num = 0;
			int num2 = Mathf.Min(products.Length, quantities.Length);
			for (int i = 0; i < num2; i++)
			{
				for (int j = 0; j < quantities[i]; j++)
				{
					int num3 = FindRandomAvailableStockIndexServer(products[i].ProductId);
					if (num3 < 0)
					{
						continue;
					}
					Pose pose;
					if (stock[num3].IsInstalledUpgrade)
					{
						if (!TryIssueCraneBlueprintServer())
						{
							Transform installedPose = stock[num3].InstalledPose;
							if (installedPose != null && stock[num3].MaterializeServer(GroundedInstalledPose(stock[num3], installedPose)))
							{
								networkPurchasedMask.Value |= (ulong)(1L << num3);
							}
						}
					}
					else if (!TryResolveFreeSupplySpawnPose(num3, out pose))
					{
						num++;
					}
					else if (stock[num3].MaterializeServer(pose))
					{
						networkPurchasedMask.Value |= (ulong)(1L << num3);
					}
					else
					{
						num++;
					}
				}
			}
			if (num > 0)
			{
				BroadcastFailureThrottledServer($"{num} hand item(s) could not be staged because oversized cargo blocks the complete rack area. Move that cargo and order them again for no charge.");
			}
		}

		private bool PreviewOrderHasAirdrop(IReadOnlyList<int> pending)
		{
			for (int i = 0; i < pending.Count; i++)
			{
				if (pending[i] > 0)
				{
					int num = FindAvailableStockIndex(products[i].ProductId);
					if (num >= 0 && IsAirdropStock(stock[num], products[i]))
					{
						return true;
					}
				}
			}
			return false;
		}

		private IEnumerator DeliverCurrentOrderServer()
		{
			if (!base.IsServer || serverDeliveryRoutineRunning || OrderPhase != VanOrderPhase.AwaitingFlyby)
			{
				yield break;
			}
			while (base.IsServer && IsSupplyPlaneWeatherBlocked)
			{
				yield return null;
			}
			if (!base.IsServer || OrderPhase != VanOrderPhase.AwaitingFlyby)
			{
				yield break;
			}
			serverDeliveryRoutineRunning = true;
			networkOrderPhase.Value = VanOrderPhase.Delivering;
			networkOrderReadyAt.Value = GetServerTime();
			List<int> airdropIndices = new List<int>();
			HashSet<int> hashSet = new HashSet<int>();
			int num = CountMaterializedOutdoorStock();
			int unclaimedInteriorCount = 0;
			for (int i = 0; i < products.Length; i++)
			{
				int num2 = ((i < serverPendingOrderQuantities.Length) ? serverPendingOrderQuantities[i] : 0);
				CampaignVanShopProduct product = products[i];
				for (int j = 0; j < num2; j++)
				{
					int num3 = FindRandomAvailableStockIndexServer(product.ProductId, hashSet);
					if (num3 < 0)
					{
						continue;
					}
					Pose pose;
					if (stock[num3].IsInstalledUpgrade)
					{
						if (!TryIssueCraneBlueprintServer())
						{
							Transform installedPose = stock[num3].InstalledPose;
							if (installedPose != null && stock[num3].MaterializeServer(GroundedInstalledPose(stock[num3], installedPose)))
							{
								networkPurchasedMask.Value |= (ulong)(1L << num3);
							}
						}
					}
					else if (IsAirdropStock(stock[num3], product))
					{
						airdropIndices.Add(num3);
						hashSet.Add(num3);
					}
					else if (!TryResolveFreeSupplySpawnPose(num3, out pose))
					{
						unclaimedInteriorCount++;
					}
					else if (stock[num3].MaterializeServer(pose))
					{
						networkPurchasedMask.Value |= (ulong)(1L << num3);
					}
					else
					{
						unclaimedInteriorCount++;
					}
				}
			}
			float preDrop = ((airdropIndices.Count > 0) ? 5.04f : 0.15f);
			List<Pose> airdropPoses = new List<Pose>(airdropIndices.Count);
			List<double> releaseAt = new List<double>(airdropIndices.Count);
			for (int k = 0; k < airdropIndices.Count; k++)
			{
				Pose outdoorDeliveryPose = GetOutdoorDeliveryPose(stock[airdropIndices[k]], num++, airborne: false);
				airdropPoses.Add(outdoorDeliveryPose);
				float num4 = FindClosestFlybyTimeNormalized(outdoorDeliveryPose.position);
				releaseAt.Add(networkOrderReadyAt.Value + (double)(num4 * 18f));
			}
			List<int> dropOrder = new List<int>(airdropIndices.Count);
			for (int l = 0; l < airdropIndices.Count; l++)
			{
				dropOrder.Add(l);
			}
			dropOrder.Sort((int left, int right) => releaseAt[left].CompareTo(releaseAt[right]));
			int totalBatches = CountPlaneBatches(dropOrder.Count);
			GetCertifiedPlaneReleaseWindow(out var firstReleaseNormalized, out var lastReleaseNormalized);
			int batchIndex = 0;
			int order = 0;
			while (base.IsServer && order < dropOrder.Count)
			{
				int batchCount = SelectPlaneBatchSize(dropOrder.Count - order);
				float flyby01 = EvaluateBatchReleaseNormalized(batchIndex, totalBatches, firstReleaseNormalized, lastReleaseNormalized);
				while (base.IsServer && (IsSupplyPlaneWeatherBlocked || GetServerTime() < networkOrderReadyAt.Value + (double)(flyby01 * 18f)))
				{
					yield return null;
				}
				if (!base.IsServer)
				{
					yield break;
				}
				for (int num5 = 0; num5 < batchCount; num5++)
				{
					int index = dropOrder[order + num5];
					int num6 = airdropIndices[index];
					Pose pose2 = airdropPoses[index];
					Pose planeRearDropPose = GetPlaneRearDropPose(flyby01, pose2, num5, batchCount);
					if (num6 >= 0 && num6 < stock.Length && stock[num6] != null && stock[num6].MaterializeServer(planeRearDropPose, pose2))
					{
						stock[num6].ApplyDeliveryVelocityServer(GetPlanePayloadExitVelocity(flyby01, num5, batchCount));
						networkPurchasedMask.Value |= (ulong)(1L << num6);
					}
				}
				order += batchCount;
				batchIndex++;
			}
			double deliveryDuration = ((airdropIndices.Count > 0) ? 18f : preDrop);
			while (base.IsServer && (IsSupplyPlaneWeatherBlocked || GetServerTime() < networkOrderReadyAt.Value + deliveryDuration))
			{
				yield return null;
			}
			if (base.IsServer)
			{
				serverPendingOrderQuantities = Array.Empty<int>();
				networkOrderItemCount.Value = 0;
				networkOrderTotal.Value = 0;
				networkOrderHasAirdrop.Value = false;
				networkOrderReadyAt.Value = 0.0;
				networkOrderPhase.Value = VanOrderPhase.Idle;
				serverDeliveryRoutineRunning = false;
				if (unclaimedInteriorCount > 0)
				{
					BroadcastFailureThrottledServer($"{unclaimedInteriorCount} hand item(s) could not be staged because oversized cargo blocks the complete rack area. Move that cargo and order them again for no charge.");
				}
				Changed?.Invoke();
			}
		}

		private void EnsureCartSizeServer()
		{
			if (base.IsServer)
			{
				while (networkCartQuantities.Count < products.Length)
				{
					networkCartQuantities.Add(0);
				}
				while (networkCartQuantities.Count > products.Length)
				{
					networkCartQuantities.RemoveAt(networkCartQuantities.Count - 1);
				}
			}
		}

		private void RefreshOwnedQuantitiesServer()
		{
			if (base.IsServer)
			{
				while (networkOwnedQuantities.Count < products.Length)
				{
					networkOwnedQuantities.Add(0);
				}
				while (networkOwnedQuantities.Count > products.Length)
				{
					networkOwnedQuantities.RemoveAt(networkOwnedQuantities.Count - 1);
				}
				for (int i = 0; i < products.Length; i++)
				{
					networkOwnedQuantities[i] = ((runState != null) ? Mathf.Max(0, runState.GetPersistentStockCount(GetPurchaseKey(products[i]))) : 0);
				}
			}
		}

		private void ClearCartServer()
		{
			if (!base.IsServer)
			{
				return;
			}
			EnsureCartSizeServer();
			for (int i = 0; i < networkCartQuantities.Count; i++)
			{
				if (networkCartQuantities[i] != 0)
				{
					networkCartQuantities[i] = 0;
				}
			}
			Changed?.Invoke();
		}

		private int CalculateCartItemCount()
		{
			int num = 0;
			for (int i = 0; i < networkCartQuantities.Count; i++)
			{
				num = SaturatingAddCost(num, Mathf.Max(0, networkCartQuantities[i]), 1);
			}
			return num;
		}

		private int CalculateCartTotal()
		{
			int num = 0;
			int num2 = Mathf.Min(products.Length, networkCartQuantities.Count);
			for (int i = 0; i < num2; i++)
			{
				CampaignVanShopProduct campaignVanShopProduct = products[i];
				int unitPrice = ((IsNeedleSearchMode && TryGetNeedleTool(campaignVanShopProduct.ProductId, out var tool)) ? ResolveNeedleToolPrice(tool) : campaignVanShopProduct.Price);
				num = SaturatingAddCost(num, Mathf.Max(0, networkCartQuantities[i] - GetOwnedUnclaimedCount(products[i])), unitPrice);
			}
			return num;
		}

		private static Pose GroundedInstalledPose(CampaignVanStockItem item, Transform installed)
		{
			Pose result = new Pose(installed.position, installed.rotation);
			RaycastHit[] array = Physics.RaycastAll(result.position + Vector3.up * 160f, Vector3.down, 480f, -1, QueryTriggerInteraction.Ignore);
			bool flag = false;
			RaycastHit raycastHit = default;
			for (int i = 0; i < array.Length; i++)
			{
				Collider collider = array[i].collider;
				if (!(collider == null) && !(item == null) && !collider.transform.IsChildOf(item.transform) && !(collider.GetComponentInParent<PhysicsPlayerController>() != null))
				{
					if (collider is TerrainCollider)
					{
						raycastHit = array[i];
						flag = true;
						break;
					}
					if (!flag || array[i].point.y > raycastHit.point.y)
					{
						raycastHit = array[i];
						flag = true;
					}
				}
			}
			if (!flag)
			{
				return result;
			}
			return new Pose(new Vector3(result.position.x, raycastHit.point.y, result.position.z), result.rotation);
		}

		private bool IsAirdropStock(CampaignVanStockItem item, CampaignVanShopProduct product)
		{
			if (item == null)
			{
				return false;
			}
			if (item.IsInstalledUpgrade)
			{
				return false;
			}
			if (item.HandheldItem != null)
			{
				return false;
			}
			if (item.GrabbableBody != null)
			{
				return true;
			}
			return product.DeliveryMode == VanProductDeliveryMode.Airdrop;
		}

		private Pose GetOutdoorDeliveryPose(CampaignVanStockItem item, int ordinal, bool airborne)
		{
			Transform transform = ((outdoorDeliveryOrigin != null) ? outdoorDeliveryOrigin : base.transform);
			if (ordinal >= 25)
			{
				Debug.LogError("Outdoor delivery capacity exceeded by '" + (item?.ProductId ?? "unknown") + "'. " + $"The certified clearing supports {25} simultaneous slots.", this);
			}
			Vector3 outdoorDeliveryLocalSlot = GetOutdoorDeliveryLocalSlot(ordinal, airborne);
			Vector3 point = ((outdoorDeliveryOrigin != null) ? outdoorDeliveryOrigin.TransformPoint(outdoorDeliveryLocalSlot) : base.transform.TransformPoint(outdoorDeliveryLocalSlot + Vector3.right * 18f));
			return new Pose(FindClearVerticalDropPoint(ClampToPlayfieldInterior(PushClearOfLandingObstructions(point))), transform.rotation);
		}

		public static Vector3 GetOutdoorDeliveryLocalSlot(int ordinal, bool airborne)
		{
			int num = Mathf.Clamp(ordinal, 0, 24);
			int num2 = num % 5;
			int num3 = num / 5;
			float num4 = 2f;
			return new Vector3(((float)num2 - num4) * 6f, airborne ? (8f + (float)(num % 3) * 0.35f) : 0.08f, ((float)num3 - num4) * 6f);
		}

		private Vector3 FindClearVerticalDropPoint(Vector3 point)
		{
			if (TryResolveCertifiedVerticalDropPoint(point, out var grounded))
			{
				return grounded;
			}
			for (int i = 1; i <= 10; i++)
			{
				float num = (float)i * 3f;
				for (int j = 0; j < 16; j++)
				{
					float f = ((float)j + (float)i * 0.5f) * (MathF.PI / 8f);
					Vector3 point2 = ClampToPlayfieldInterior(point + new Vector3(Mathf.Cos(f) * num, 0f, Mathf.Sin(f) * num));
					if (TryResolveCertifiedVerticalDropPoint(point2, out grounded))
					{
						return grounded;
					}
				}
			}
			Vector3 vector = ((outdoorDeliveryOrigin != null) ? outdoorDeliveryOrigin.position : (base.transform.position + base.transform.right * 18f));
			for (int k = 0; k <= 10; k++)
			{
				float num2 = (float)k * 2.5f;
				for (int l = 0; l < 16; l++)
				{
					float f2 = (float)l * (MathF.PI / 8f);
					Vector3 point3 = ClampToPlayfieldInterior(vector + new Vector3(Mathf.Cos(f2) * num2, 0f, Mathf.Sin(f2) * num2));
					if (TryResolveCertifiedVerticalDropPoint(point3, out grounded))
					{
						return grounded;
					}
				}
			}
			Debug.LogError("No tree-free vertical supply-drop lane was found beside the van.", this);
			return new Vector3(vector.x, SampleTerrainHeightAt(vector), vector.z);
		}

		private bool TryResolveCertifiedVerticalDropPoint(Vector3 point, out Vector3 grounded)
		{
			grounded = point;
			if (IsInsideOutdoorDeliveryZone(point, 2.5f))
			{
				return TryResolveClearVerticalDropPoint(point, out grounded);
			}
			return false;
		}

		private bool IsInsideOutdoorDeliveryZone(Vector3 worldPoint, float inset)
		{
			Vector3 vector = ((outdoorDeliveryOrigin != null) ? outdoorDeliveryOrigin.InverseTransformPoint(worldPoint) : (base.transform.InverseTransformPoint(worldPoint) - Vector3.right * 18f));
			float num = Mathf.Max(0f, 15f - Mathf.Max(0f, inset));
			if (Mathf.Abs(vector.x) <= num)
			{
				return Mathf.Abs(vector.z) <= num;
			}
			return false;
		}

		private static bool TryResolveClearVerticalDropPoint(Vector3 point, out Vector3 grounded)
		{
			grounded = point;
			if (!Physics.SphereCast(new Vector3(point.x, point.y + 60f, point.z), 1.75f, Vector3.down, out var hitInfo, 120f, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore))
			{
				return false;
			}
			if (!(hitInfo.collider is TerrainCollider))
			{
				return false;
			}
			grounded = new Vector3(point.x, hitInfo.point.y, point.z);
			return true;
		}

		private static float SampleTerrainHeightAt(Vector3 point)
		{
			RaycastHit[] array = Physics.RaycastAll(new Vector3(point.x, point.y + 80f, point.z), Vector3.down, 180f, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i].collider is TerrainCollider)
				{
					return array[i].point.y;
				}
			}
			return point.y;
		}

		private Pose GetPlaneRearDropPose(float normalizedFlyby, Pose landingPose, int batchSlot = 0, int batchCount = 1)
		{
			if (planeFlybyStart == null || planeFlybyEnd == null)
			{
				return new Pose(landingPose.position + Vector3.up * 20f, landingPose.rotation);
			}
			Quaternion quaternion = EvaluateFlybyRotation(normalizedFlyby);
			Vector3 position = EvaluateFlybyPoint(normalizedFlyby) + quaternion * PlaneRearCargoDoorLocalOffset;
			float num = (float)batchSlot - (float)(Mathf.Max(1, batchCount) - 1) * 0.5f;
			position += quaternion * Vector3.right * (num * 4f);
			position.y = Mathf.Max(landingPose.position.y + 8f, position.y);
			return new Pose(position, quaternion);
		}

		private Vector3 GetPlanePayloadExitVelocity(float normalizedFlyby, int batchSlot = 0, int batchCount = 1)
		{
			return Vector3.down * 1.8f;
		}

		private static int SelectPlaneBatchSize(int remaining)
		{
			if (remaining <= 0)
			{
				return 0;
			}
			if (remaining <= 3)
			{
				return remaining;
			}
			if (remaining != 4)
			{
				return 3;
			}
			return 2;
		}

		private static int CountPlaneBatches(int itemCount)
		{
			int num = 0;
			int num2 = Mathf.Max(0, itemCount);
			while (num2 > 0)
			{
				num2 -= SelectPlaneBatchSize(num2);
				num++;
			}
			return num;
		}

		private static float EvaluateBatchReleaseNormalized(int batchIndex, int batchCount, float firstReleaseNormalized, float lastReleaseNormalized)
		{
			if (batchCount <= 1)
			{
				return (firstReleaseNormalized + lastReleaseNormalized) * 0.5f;
			}
			return Mathf.Lerp(firstReleaseNormalized, lastReleaseNormalized, Mathf.Clamp01((float)batchIndex / (float)(batchCount - 1)));
		}

		private void GetCertifiedPlaneReleaseWindow(out float firstReleaseNormalized, out float lastReleaseNormalized)
		{
			bool flag = false;
			bool flag2 = false;
			float num = 0.5f;
			float num2 = 0.5f;
			firstReleaseNormalized = 0.5f;
			lastReleaseNormalized = 0.5f;
			for (int i = 0; i <= 128; i++)
			{
				float num3 = Mathf.Lerp(0.28f, 0.72f, (float)i / 128f);
				Quaternion quaternion = EvaluateFlybyRotation(num3);
				Vector3 vector = EvaluateFlybyPoint(num3) + quaternion * PlaneRearCargoDoorLocalOffset;
				bool flag3 = IsInsideOutdoorDeliveryZone(vector, 4f);
				int num4 = -1;
				while (flag3 && num4 <= 1)
				{
					Vector3 worldPoint = vector + quaternion * Vector3.right * ((float)num4 * 4f);
					flag3 = IsInsideOutdoorDeliveryZone(worldPoint, 2.5f);
					num4++;
				}
				if (flag3)
				{
					if (!flag2)
					{
						flag2 = true;
						num = num3;
					}
					num2 = num3;
				}
				if (flag2 && (!flag3 || i == 128))
				{
					if (num <= 0.5f && num2 >= 0.5f)
					{
						firstReleaseNormalized = num;
						lastReleaseNormalized = num2;
						flag = true;
						break;
					}
					flag2 = false;
				}
			}
			if (!flag)
			{
				Debug.LogError("The supply-plane route never crosses the certified clearing; using its midpoint.", this);
			}
		}

		private static Vector3 ClampToPlayfieldInterior(Vector3 point)
		{
			float num = 88f;
			point.x = Mathf.Clamp(point.x, 0f - num, num);
			point.z = Mathf.Clamp(point.z, 0f - num, num);
			return point;
		}

		private float FindClosestFlybyTimeNormalized(Vector3 landingPoint)
		{
			float result = 0.5f;
			if (planeFlybyStart == null || planeFlybyEnd == null)
			{
				return result;
			}
			float num = float.PositiveInfinity;
			for (int i = 0; i <= 48; i++)
			{
				float num2 = Mathf.Lerp(0.28f, 0.72f, (float)i / 48f);
				Vector3 vector = EvaluateFlybyPoint(num2) - landingPoint;
				vector.y = 0f;
				if (vector.sqrMagnitude < num)
				{
					num = vector.sqrMagnitude;
					result = num2;
				}
			}
			return result;
		}

		private Vector3 PushClearOfLandingObstructions(Vector3 point)
		{
			for (int i = 0; i < 3; i++)
			{
				bool flag = PushOutOfCircle(ref point, base.transform.position, 11f);
				RepairSocket[] array = UnityEngine.Object.FindObjectsByType<RepairSocket>(FindObjectsSortMode.None);
				for (int j = 0; j < array.Length; j++)
				{
					if (array[j] != null)
					{
						flag |= PushOutOfCircle(ref point, array[j].transform.position, 8f);
					}
				}
				VehicleCrane[] array2 = UnityEngine.Object.FindObjectsByType<VehicleCrane>(FindObjectsSortMode.None);
				for (int k = 0; k < array2.Length; k++)
				{
					if (array2[k] != null)
					{
						flag |= PushOutOfCircle(ref point, array2[k].transform.position, 7f);
					}
				}
				if (!flag)
				{
					break;
				}
			}
			return point;
		}

		private static bool PushOutOfCircle(ref Vector3 point, Vector3 center, float radius)
		{
			Vector3 vector = point - center;
			vector.y = 0f;
			float magnitude = vector.magnitude;
			if (!float.IsFinite(magnitude) || magnitude >= radius)
			{
				return false;
			}
			Vector3 vector2 = ((magnitude > 0.01f) ? (vector / magnitude) : Vector3.right);
			point += vector2 * (radius - magnitude);
			return true;
		}

		internal bool IsRewardBagActiveServer(int bagIndex)
		{
			if (base.IsServer && bagIndex >= 0)
			{
				return bagIndex < ActiveRewardBagCountServer;
			}
			return false;
		}

		internal bool TryBeginRewardFlybyServer()
		{
			if (!base.IsServer || !HasRewardFlybyRouteServer)
			{
				return false;
			}
			if (networkRewardFlybyAt.Value > 0.0)
			{
				return true;
			}
			if (IsSupplyPlaneWeatherBlocked || OrderPhase == VanOrderPhase.Delivering || IsRoundSupplyPending)
			{
				return false;
			}
			serverRewardBagCount = ActiveRewardBagCountServer;
			networkRewardFlybyAt.Value = GetServerTime();
			return true;
		}

		private float RewardDropNormalizedFor(int bagIndex)
		{
			int num = Mathf.Max(1, serverRewardBagCount);
			float num2 = (float)bagIndex - (float)(num - 1) * 0.5f;
			return Mathf.Clamp(0.5f + num2 * 0.06f, 0.2f, 0.8f);
		}

		internal bool TryGetRewardAirdropServer(int bagIndex, out Pose dropPose, out Pose landingPose)
		{
			dropPose = default;
			landingPose = default;
			if (!base.IsServer || IsSupplyPlaneWeatherBlocked || networkRewardFlybyAt.Value <= 0.0 || !HasRewardFlybyRouteServer)
			{
				return false;
			}
			float num = RewardDropNormalizedFor(bagIndex);
			double num2 = networkRewardFlybyAt.Value + (double)(18f * num);
			if (GetServerTime() < num2)
			{
				return false;
			}
			Pose planeRearDropPose = GetPlaneRearDropPose(num, new Pose((outdoorDeliveryOrigin != null) ? outdoorDeliveryOrigin.position : base.transform.position, Quaternion.identity));
			Vector3 vector = ((outdoorDeliveryOrigin != null) ? outdoorDeliveryOrigin.position : base.transform.position);
			float f = (float)bagIndex * MathF.PI * 2f / (float)Mathf.Max(1, serverRewardBagCount);
			Vector3 vector2 = ((serverRewardBagCount > 1) ? (new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * 3.5f) : Vector3.zero);
			Vector3 position = FindClearVerticalDropPoint(ClampToPlayfieldInterior(PushClearOfLandingObstructions(new Vector3(vector.x + vector2.x, base.transform.position.y, vector.z + vector2.z))));
			dropPose = planeRearDropPose;
			landingPose = new Pose(position, Quaternion.identity);
			return true;
		}

		private static float SampleGroundHeightAt(Vector3 point)
		{
			if (!Physics.Raycast(new Vector3(point.x, point.y + 60f, point.z), Vector3.down, out var hitInfo, 140f, -1, QueryTriggerInteraction.Ignore))
			{
				return point.y;
			}
			return hitInfo.point.y;
		}

		private int CountMaterializedVanStock()
		{
			int num = 0;
			for (int i = 0; i < stock.Length; i++)
			{
				if (stock[i] != null && stock[i].IsMaterialized && stock[i].HandheldItem != null)
				{
					num++;
				}
			}
			return num;
		}

		private int CountMaterializedOutdoorStock()
		{
			int num = 0;
			for (int i = 0; i < stock.Length; i++)
			{
				if (stock[i] != null && stock[i].IsMaterialized && stock[i].HandheldItem == null && stock[i].GrabbableBody != null)
				{
					num++;
				}
			}
			return num;
		}

		public void ConfigureProceduralFlightPath(uint contentSeed, float mapFootprintSize)
		{
			if (!(outdoorDeliveryOrigin == null) && !(planeFlybyStart == null) && !(planeFlybyEnd == null))
			{
				float f = (float)((contentSeed ^ 0x9A713E5Du) & 0xFFFF) / 65535f * MathF.PI * 2f;
				Vector3 normalized = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)).normalized;
				Vector3 position = outdoorDeliveryOrigin.position;
				float half = Mathf.Max(20f, mapFootprintSize * 0.5f);
				float a = DistanceToSquareBoundary(position, -normalized, half);
				float b = DistanceToSquareBoundary(position, normalized, half);
				float num = Mathf.Max(a, b) + 24f;
				Vector3 vector = Vector3.up * 30f;
				Quaternion rotation = Quaternion.LookRotation(normalized, Vector3.up);
				planeFlybyStart.SetPositionAndRotation(position - normalized * num + vector, rotation);
				planeFlybyEnd.SetPositionAndRotation(position + normalized * num + vector, rotation);
				Vector3 normalized2 = Vector3.Cross(normalized, Vector3.up).normalized;
				float num2 = Mathf.Lerp(26f, 46f, (float)((contentSeed >> 8) & 0xFF) / 255f) * (((contentSeed & 1) == 0) ? 1f : (-1f));
				flybyCurveControl1 = Vector3.Lerp(planeFlybyStart.position, planeFlybyEnd.position, 1f / 3f) + normalized2 * num2;
				flybyCurveControl2 = Vector3.Lerp(planeFlybyStart.position, planeFlybyEnd.position, 2f / 3f) - normalized2 * num2;
				hasFlybyCurve = true;
				if (planeVisual != null)
				{
					planeVisual.SetPositionAndRotation(planeFlybyStart.position, EvaluateFlybyRotation(0f));
				}
			}
		}

		internal Vector3 EvaluateFlybyPoint(float t)
		{
			if (planeFlybyStart == null || planeFlybyEnd == null)
			{
				return base.transform.position;
			}
			t = Mathf.Clamp01(t);
			Vector3 position = planeFlybyStart.position;
			Vector3 position2 = planeFlybyEnd.position;
			if (!hasFlybyCurve)
			{
				return Vector3.Lerp(position, position2, t);
			}
			float num = 1f - t;
			return num * num * num * position + 3f * num * num * t * flybyCurveControl1 + 3f * num * t * t * flybyCurveControl2 + t * t * t * position2;
		}

		internal Quaternion EvaluateFlybyRotation(float t)
		{
			if (planeFlybyStart == null || planeFlybyEnd == null)
			{
				return Quaternion.identity;
			}
			if (!hasFlybyCurve)
			{
				return Quaternion.Slerp(planeFlybyStart.rotation, planeFlybyEnd.rotation, Mathf.Clamp01(t));
			}
			Vector3 vector = EvaluateFlybyPoint(t + 0.02f) - EvaluateFlybyPoint(t - 0.02f);
			if (vector.sqrMagnitude < 0.0001f)
			{
				return planeFlybyStart.rotation;
			}
			Vector3 vector2 = EvaluateFlybyPoint(t + 0.08f + 0.02f) - EvaluateFlybyPoint(t + 0.08f - 0.02f);
			float z = Mathf.Clamp(Vector3.SignedAngle(Vector3.ProjectOnPlane(vector, Vector3.up), Vector3.ProjectOnPlane(vector2, Vector3.up), Vector3.up) * -3.2f, -30f, 30f);
			return Quaternion.LookRotation(vector.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, z);
		}

		private static float DistanceToSquareBoundary(Vector3 origin, Vector3 direction, float half)
		{
			float num = float.PositiveInfinity;
			if (direction.x > 0.0001f)
			{
				num = Mathf.Min(num, (half - origin.x) / direction.x);
			}
			else if (direction.x < -0.0001f)
			{
				num = Mathf.Min(num, (0f - half - origin.x) / direction.x);
			}
			if (direction.z > 0.0001f)
			{
				num = Mathf.Min(num, (half - origin.z) / direction.z);
			}
			else if (direction.z < -0.0001f)
			{
				num = Mathf.Min(num, (0f - half - origin.z) / direction.z);
			}
			if (!float.IsFinite(num) || !(num > 0f))
			{
				return half;
			}
			return num;
		}

		private void UpdatePlaneWeatherPauseServer()
		{
			if (!base.IsServer)
			{
				return;
			}
			bool flag = (OrderPhase != VanOrderPhase.Idle && networkOrderHasAirdrop.Value) || networkRoundSupplyFlybyAt.Value > 0.0 || networkRewardFlybyAt.Value > 0.0;
			bool num = IsSupplyPlaneWeatherBlocked & flag;
			double serverTime = GetServerTime();
			if (num)
			{
				if (!serverPlaneWeatherPaused)
				{
					serverPlaneWeatherPaused = true;
					serverPlaneWeatherPauseStartedAt = serverTime;
				}
			}
			else
			{
				if (!serverPlaneWeatherPaused)
				{
					return;
				}
				double num2 = Math.Max(0.0, serverTime - serverPlaneWeatherPauseStartedAt);
				serverPlaneWeatherPaused = false;
				serverPlaneWeatherPauseStartedAt = 0.0;
				if (!(num2 <= 0.0))
				{
					if (OrderPhase != VanOrderPhase.Idle && networkOrderReadyAt.Value > 0.0)
					{
						networkOrderReadyAt.Value += num2;
					}
					if (networkRoundSupplyFlybyAt.Value > 0.0)
					{
						networkRoundSupplyFlybyAt.Value += num2;
					}
					if (networkRewardFlybyAt.Value > 0.0)
					{
						networkRewardFlybyAt.Value += num2;
					}
				}
			}
		}

		private void ApplyOrderPresentation()
		{
			if (planeVisual == null)
			{
				UpdatePlaneEngineAudio(flying: false, 0f, Vector3.zero);
				return;
			}
			double serverTime = GetServerTime();
			bool flag = OrderPhase == VanOrderPhase.Delivering && networkOrderHasAirdrop.Value;
			bool flag2 = networkRoundSupplyFlybyAt.Value > 0.0 && serverTime >= networkRoundSupplyFlybyAt.Value && serverTime <= networkRoundSupplyFlybyAt.Value + 18.0;
			bool flag3 = networkRewardFlybyAt.Value > 0.0 && serverTime >= networkRewardFlybyAt.Value && serverTime <= networkRewardFlybyAt.Value + 18.0;
			bool flag4 = !IsSupplyPlaneWeatherBlocked && (flag | flag2 | flag3) && planeFlybyStart != null && planeFlybyEnd != null;
			if (flag4 && !supplyNoticeVisible)
			{
				UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>()?.ShowGameplayNotice(GameLocalization.Text("Incoming supply drop"), MinimalUiIcons.Get("MoneySign"));
			}
			supplyNoticeVisible = flag4;
			if (planeVisual.gameObject.activeSelf != flag4)
			{
				planeVisual.gameObject.SetActive(flag4);
			}
			if (!flag4)
			{
				PlaneSmokeTrail.SetEmitting(planeVisual, active: false);
				UpdatePlaneEngineAudio(flying: false, 0f, Vector3.zero);
				return;
			}
			float num = (flag ? Mathf.Clamp01((float)((serverTime - networkOrderReadyAt.Value) / 18.0)) : (flag2 ? Mathf.Clamp01((float)((serverTime - networkRoundSupplyFlybyAt.Value) / 18.0)) : Mathf.Clamp01((float)((serverTime - networkRewardFlybyAt.Value) / 18.0))));
			Vector3 position = EvaluateFlybyPoint(num);
			planeVisual.SetPositionAndRotation(position, EvaluateFlybyRotation(num));
			PlaneSmokeTrail.SetEmitting(planeVisual, active: true);
			UpdatePlaneEngineAudio(flying: true, num, position);
		}

		private void UpdatePlaneEngineAudio(bool flying, float normalizedFlyby, Vector3 position)
		{
			float num = 0f;
			if (flying)
			{
				float num2 = Mathf.Clamp(5f / 36f, 0.01f, 0.5f);
				num = Mathf.Clamp01(normalizedFlyby / num2) * Mathf.Clamp01((1f - normalizedFlyby) / num2);
			}
			if (num <= 0f && planeEngineLevel <= 0f)
			{
				return;
			}
			AudioSource audioSource = EnsurePlaneEngineSource();
			if (audioSource == null)
			{
				return;
			}
			if (flying)
			{
				audioSource.transform.position = position;
			}
			planeEngineLevel = Mathf.MoveTowards(planeEngineLevel, num, Time.unscaledDeltaTime / 2.5f);
			if (planeEngineLevel <= 0f)
			{
				audioSource.volume = 0f;
				if (audioSource.isPlaying)
				{
					audioSource.Stop();
				}
			}
			else
			{
				if (!audioSource.isPlaying)
				{
					audioSource.Play();
				}
				GameplaySfxPlayback.ApplyLoopVolume(audioSource, 0.7f * planeEngineLevel);
			}
		}

		private AudioSource EnsurePlaneEngineSource()
		{
			if (planeEngineSource != null)
			{
				return planeEngineSource;
			}
			if (planeEngineLoopClip == null || planeVisual == null)
			{
				return null;
			}
			Transform parent = ((planeVisual.parent != null) ? planeVisual.parent : base.transform);
			GameObject gameObject = new GameObject("Supply Plane Engine Audio");
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			planeEngineSource = gameObject.AddComponent<AudioSource>();
			GameplaySfxPlayback.ConfigureSpatialLoopSource(planeEngineSource, 30f, 700f);
			planeEngineSource.clip = global::RecoveryAudio.Resolve(planeEngineLoopClip);
			planeEngineSource.volume = 0f;
			return planeEngineSource;
		}

		private void StopPlaneEngineImmediate()
		{
			planeEngineLevel = 0f;
			if (!(planeEngineSource == null))
			{
				planeEngineSource.volume = 0f;
				if (planeEngineSource.isPlaying)
				{
					planeEngineSource.Stop();
				}
			}
		}

		private void PlayLocalOneShot(AudioClip clip, float authoredVolume)
		{
			if (!(clip == null))
			{
				if (consoleAudioSource == null)
				{
					consoleAudioSource = base.gameObject.AddComponent<AudioSource>();
					consoleAudioSource.playOnAwake = false;
					consoleAudioSource.loop = false;
					consoleAudioSource.spatialBlend = 0f;
					consoleAudioSource.dopplerLevel = 0f;
				}
				GameplaySfxPlayback.PlayOneShot(consoleAudioSource, clip, authoredVolume);
			}
		}

		private double GetServerTime()
		{
			if (!(base.NetworkManager != null) || !base.IsSpawned)
			{
				return Time.unscaledTimeAsDouble;
			}
			return base.NetworkManager.ServerTime.Time;
		}

		private void ResolveReferences()
		{
			if (levelRuntime == null)
			{
				levelRuntime = UnityEngine.Object.FindFirstObjectByType<CampaignLevelRuntime>();
			}
			if (levelTimer == null)
			{
				levelTimer = UnityEngine.Object.FindFirstObjectByType<NetworkLevelTimer>();
			}
			if (levelCoordinator == null)
			{
				levelCoordinator = UnityEngine.Object.FindFirstObjectByType<NetworkLevelCoordinator>();
			}
			sessionDirector = CampaignSessionDirector.Instance;
			runState = CampaignProgressService.Instance;
			ResolveNeedleSearchReferences();
			ConfigureNeedleCatalogIfPresent();
			if (IsNeedleSearchMode)
			{
				EnsureNeedleLeaderboardDisplay();
				stock = Array.Empty<CampaignVanStockItem>();
				rewardBags = Array.Empty<RepairRewardBag>();
				completionReward = 0;
				minimumJobBudget = 0;
			}
			else
			{
				DiscoverAuthoredRoundProps();
			}
		}

		private void ResolveNeedleSearchReferences()
		{
			if (needleLevelIntegration == null)
			{
				NeedleTerrainLevelIntegration[] array = UnityEngine.Object.FindObjectsByType<NeedleTerrainLevelIntegration>(FindObjectsInactive.Include, FindObjectsSortMode.None);
				for (int i = 0; i < array.Length; i++)
				{
					if (array[i] != null && array[i].gameObject.scene.handle == base.gameObject.scene.handle)
					{
						needleLevelIntegration = array[i];
						break;
					}
				}
			}
			if (!(needleSearchDirector == null))
			{
				return;
			}
			HaystackDirector[] array2 = UnityEngine.Object.FindObjectsByType<HaystackDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			for (int j = 0; j < array2.Length; j++)
			{
				if (array2[j] != null && array2[j].gameObject.scene.handle == base.gameObject.scene.handle)
				{
					needleSearchDirector = array2[j];
					break;
				}
			}
		}

		private void EnsureNeedleLeaderboardDisplay()
		{
			Transform transform = FindDescendantByName(base.transform, "Computer Screen");
			if (!(transform == null))
			{
				(GetComponent<VanHayLeaderboardDisplay>() ?? base.gameObject.AddComponent<VanHayLeaderboardDisplay>()).Configure(needleSearchDirector, transform);
			}
		}

		private static Transform FindDescendantByName(Transform root, string targetName)
		{
			if (root == null)
			{
				return null;
			}
			if (string.Equals(root.name, targetName, StringComparison.Ordinal))
			{
				return root;
			}
			for (int i = 0; i < root.childCount; i++)
			{
				Transform transform = FindDescendantByName(root.GetChild(i), targetName);
				if (transform != null)
				{
					return transform;
				}
			}
			return null;
		}

		private void ConfigureNeedleCatalogIfPresent()
		{
			if (!IsNeedleSearchMode)
			{
				return;
			}
			int num = ((needleSearchDirector != null) ? needleSearchDirector.TargetPlayerCount : 4);
			if (cachedNeedleCatalog == null || products != cachedNeedleCatalog || cachedNeedleCatalogPlayerCount != num)
			{
				products = new CampaignVanShopProduct[NeedleShopTools.Length];
				for (int i = 0; i < NeedleShopTools.Length; i++)
				{
					HayTool hayTool = NeedleShopTools[i];
					products[i] = new CampaignVanShopProduct(NeedleProductId(hayTool), NeedleDisplayName(hayTool), NeedleDescription(hayTool), "placeholder", ResolveNeedleToolPrice(hayTool), isPersistentUnlock: false, VanProductDeliveryMode.VanInterior, (hayTool == HayTool.Wheelbarrow) ? VanProductSizeClass.Medium : VanProductSizeClass.Small);
				}
				cachedNeedleCatalog = products;
				cachedNeedleCatalogPlayerCount = num;
			}
		}

		private int ResolveNeedleToolPrice(HayTool tool)
		{
			int targetPlayerCount = ((needleSearchDirector != null) ? needleSearchDirector.TargetPlayerCount : 4);
			return HaystackBalance.GetToolPrice(tool, targetPlayerCount);
		}

		private static string NeedleProductId(HayTool tool)
		{
			return "needle_tool_" + tool.ToString().ToLowerInvariant();
		}

		private static bool TryGetNeedleTool(string productId, out HayTool tool)
		{
			for (int i = 0; i < NeedleShopTools.Length; i++)
			{
				HayTool hayTool = NeedleShopTools[i];
				if (string.Equals(productId, NeedleProductId(hayTool), StringComparison.OrdinalIgnoreCase))
				{
					tool = hayTool;
					return true;
				}
			}
			tool = HayTool.None;
			return false;
		}

		private static string NeedleDisplayName(HayTool tool)
		{
			if (tool == HayTool.Blower)
			{
				return "Leaf Blower";
			}
			return HayToolNames.DisplayName(tool);
		}

		private static string NeedleDescription(HayTool tool)
		{
			return tool switch
			{
				HayTool.Pitchfork => "Scoop a broad clump, carry it on the fork, then drop it where you need it.", 
				HayTool.Shovel => "Carry a smaller, precise scoop of hay through tight tunnels.", 
				HayTool.Blower => "Collect a wide patch of loosened hay for controlled unloading.", 
				HayTool.Vacuum => "Toggle suction to fill its canister, then unload every stored piece.", 
				HayTool.Wheelbarrow => "A physical vehicle you can drag, tip and load with loose hay.", 
				HayTool.MetalDetector => "Detects the needle and rare hay hidden inside the pile.", 
				HayTool.Magnet => "Pulls metal objects from a distance in the direction you aim.", 
				_ => string.Empty, 
			};
		}

		private void DiscoverAuthoredRoundProps()
		{
			if (!UsesAuthoredRoundPropPlacement())
			{
				return;
			}
			List<CampaignVanStockItem> list = new List<CampaignVanStockItem>(stock ?? Array.Empty<CampaignVanStockItem>());
			HashSet<CampaignVanStockItem> hashSet = new HashSet<CampaignVanStockItem>(list);
			CampaignVanStockItem[] array = UnityEngine.Object.FindObjectsByType<CampaignVanStockItem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			Array.Sort(array, (CampaignVanStockItem left, CampaignVanStockItem right) => string.Compare((left != null) ? left.ProductId : string.Empty, (right != null) ? right.ProductId : string.Empty, StringComparison.OrdinalIgnoreCase));
			foreach (CampaignVanStockItem campaignVanStockItem in array)
			{
				if (!(campaignVanStockItem == null) && campaignVanStockItem.IsAutomaticRoundProp && !(campaignVanStockItem.gameObject.scene.handle != base.gameObject.scene.handle) && hashSet.Add(campaignVanStockItem))
				{
					list.Add(campaignVanStockItem);
				}
			}
			if (list.Count > 63)
			{
				Debug.LogError($"Authored level '{base.gameObject.scene.name}' has {list.Count} stock actors; " + $"the current network roster supports {63}. Reduce the prop count or split the roster.", this);
			}
			stock = list.ToArray();
		}

		private void Normalize()
		{
			if (interiorSpawns == null)
			{
				interiorSpawns = Array.Empty<VanInteriorSpawnMarker>();
			}
			if (supplySpawns == null)
			{
				supplySpawns = Array.Empty<VanSupplySpawnMarker>();
			}
			if (stock == null)
			{
				stock = Array.Empty<CampaignVanStockItem>();
			}
			if (products == null)
			{
				products = Array.Empty<CampaignVanShopProduct>();
			}
			Array.Sort(interiorSpawns, (VanInteriorSpawnMarker left, VanInteriorSpawnMarker right) => (left?.Index ?? int.MaxValue).CompareTo(right?.Index ?? int.MaxValue));
			Array.Sort(supplySpawns, (VanSupplySpawnMarker left, VanSupplySpawnMarker right) => (left?.Index ?? int.MaxValue).CompareTo(right?.Index ?? int.MaxValue));
		}

		private void HandlePhaseChanged(VanDeparturePhase _, VanDeparturePhase __)
		{
			if (IsActualVanTravelActive)
			{
				CloseLocalConsole();
			}
			ApplyPresentation();
			Changed?.Invoke();
		}

		private void HandleBankChanged(int _, int __)
		{
			Changed?.Invoke();
		}

		private void HandlePurchasedMaskChanged(ulong _, ulong __)
		{
			Changed?.Invoke();
		}

		internal void NotifyRoundValueChanged()
		{
			Changed?.Invoke();
		}

		private void HandlePendingLevelChanged(int _, int __)
		{
			Changed?.Invoke();
		}

		private void HandlePhaseTimeChanged(double _, double __)
		{
			ApplyPresentation();
		}

		private void HandleBoardingCountChanged(int _, int __)
		{
			Changed?.Invoke();
		}

		private void HandleOrderPhaseChanged(VanOrderPhase previous, VanOrderPhase current)
		{
			if (orderAudioArmed && sfxLibrary != null && previous == VanOrderPhase.Idle && current == VanOrderPhase.AwaitingFlyby)
			{
				PlayLocalOneShot(sfxLibrary.GetVanOrderConfirmed(), 0.85f);
			}
			Changed?.Invoke();
		}

		private void HandleOrderTimeChanged(double _, double __)
		{
			Changed?.Invoke();
		}

		private void HandleOrderSummaryChanged(int _, int __)
		{
			Changed?.Invoke();
		}

		private void HandleOrderAirdropChanged(bool _, bool __)
		{
			Changed?.Invoke();
		}

		private void HandleNeedlePartyWipePendingChanged(bool _, bool __)
		{
			Changed?.Invoke();
		}

		private void HandleCartChanged(NetworkListEvent<int> change)
		{
			if (orderAudioArmed && IsConsoleOpenLocal && sfxLibrary != null && (uint)change.Type == 4u && change.Value > change.PreviousValue && Time.unscaledTime >= nextCartAddSoundTime)
			{
				nextCartAddSoundTime = Time.unscaledTime + 0.1f;
				PlayLocalOneShot(sfxLibrary.GetVanCartAdd(), 0.55f);
			}
			Changed?.Invoke();
		}

		private void HandleOwnedChanged(NetworkListEvent<int> _)
		{
			Changed?.Invoke();
		}

		private void HandleRunStateChanged()
		{
			if (base.IsServer && runState != null)
			{
				networkCrewBank.Value = Mathf.Max(0, runState.Money);
			}
			Changed?.Invoke();
		}

		private void HandleNeedleSearchStateChanged()
		{
			ConfigureNeedleCatalogIfPresent();
			Changed?.Invoke();
		}

		[ClientRpc]
		private void CloseConsoleClientRpc()
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				ClientRpcParams clientRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendClientRpc(1809813653u, clientRpcParams, RpcDelivery.Reliable);
				__endSendClientRpc(ref bufferWriter, 1809813653u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				CloseLocalConsole();
			}
		}

		[ClientRpc]
		private void BeginPersistentTransitionMaskClientRpc()
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				ClientRpcParams clientRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendClientRpc(1269915975u, clientRpcParams, RpcDelivery.Reliable);
				__endSendClientRpc(ref bufferWriter, 1269915975u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				lastLocalFailure = string.Empty;
				CampaignSessionDirector.Instance?.BeginVanTransitionMask();
			}
		}

		[ClientRpc]
		private void CancelPersistentTransitionMaskClientRpc()
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				ClientRpcParams clientRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendClientRpc(2479856666u, clientRpcParams, RpcDelivery.Reliable);
				__endSendClientRpc(ref bufferWriter, 2479856666u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				CampaignSessionDirector.Instance?.CancelVanTransitionMask();
			}
		}

		[ClientRpc]
		private void NotifyArrivalReadyClientRpc()
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				ClientRpcParams clientRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendClientRpc(3864557179u, clientRpcParams, RpcDelivery.Reliable);
				__endSendClientRpc(ref bufferWriter, 3864557179u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				CampaignSessionDirector.Instance?.NotifyVanArrivalReady();
			}
		}

		[ClientRpc]
		private void LockPlayersForTransitionClientRpc(bool locked)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				ClientRpcParams clientRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendClientRpc(1305822850u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in locked, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 1305822850u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsClient && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			PhysicsPlayerController[] array = UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i].IsOwner)
				{
					array[i].SetTransitionInputMode(locked);
				}
			}
		}

		[ClientRpc]
		private void RejectRequestClientRpc(string message, ClientRpcParams clientRpcParams = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(2250646615u, clientRpcParams, RpcDelivery.Reliable);
				bool value = message != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(message);
				}
				__endSendClientRpc(ref bufferWriter, 2250646615u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				PublishLocalFailure(message);
			}
		}

		[ClientRpc]
		private void BroadcastFailureClientRpc(string message)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				ClientRpcParams clientRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendClientRpc(2866969232u, clientRpcParams, RpcDelivery.Reliable);
				bool value = message != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(message);
				}
				__endSendClientRpc(ref bufferWriter, 2866969232u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				PublishLocalFailure(message);
			}
		}

		private void BroadcastFailureThrottledServer(string message)
		{
			if (base.IsServer)
			{
				message = (string.IsNullOrWhiteSpace(message) ? "The van transition could not continue." : message.Trim());
				if (!string.Equals(lastServerBroadcastFailure, message, StringComparison.Ordinal) || !(Time.unscaledTime < nextIdenticalFailureBroadcastTime))
				{
					lastServerBroadcastFailure = message;
					nextIdenticalFailureBroadcastTime = Time.unscaledTime + 4f;
					BroadcastFailureClientRpc(message);
				}
			}
		}

		private void PublishLocalFailure(string message)
		{
			message = (string.IsNullOrWhiteSpace(message) ? "The van transition could not continue." : message.Trim());
			lastLocalFailure = message;
			LocalRequestFailed?.Invoke(message);
			Changed?.Invoke();
		}

		private static ClientRpcParams Target(ulong clientId)
		{
			return new ClientRpcParams
			{
				Send = new ClientRpcSendParams
				{
					TargetClientIds = new ulong[1] { clientId }
				}
			};
		}

		private static bool IsFinite(Vector3 value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y))
			{
				return float.IsFinite(value.z);
			}
			return false;
		}

		private static int SaturatingAddCost(int total, int count, int unitPrice)
		{
			if (total >= int.MaxValue || count <= 0 || unitPrice <= 0)
			{
				return Math.Max(0, total);
			}
			long num = (long)count * (long)unitPrice;
			if (num < int.MaxValue - total)
			{
				return total + (int)num;
			}
			return int.MaxValue;
		}

		protected override void __initializeVariables()
		{
			if (networkAdminExplosionMultiplier == null)
			{
				throw new Exception("CampaignVanHub.networkAdminExplosionMultiplier cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkAdminExplosionMultiplier.Initialize(this);
			__nameNetworkVariable(networkAdminExplosionMultiplier, "networkAdminExplosionMultiplier");
			NetworkVariableFields.Add(networkAdminExplosionMultiplier);
			if (networkPhase == null)
			{
				throw new Exception("CampaignVanHub.networkPhase cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkPhase.Initialize(this);
			__nameNetworkVariable(networkPhase, "networkPhase");
			NetworkVariableFields.Add(networkPhase);
			if (networkCrewBank == null)
			{
				throw new Exception("CampaignVanHub.networkCrewBank cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkCrewBank.Initialize(this);
			__nameNetworkVariable(networkCrewBank, "networkCrewBank");
			NetworkVariableFields.Add(networkCrewBank);
			if (networkPurchasedMask == null)
			{
				throw new Exception("CampaignVanHub.networkPurchasedMask cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkPurchasedMask.Initialize(this);
			__nameNetworkVariable(networkPurchasedMask, "networkPurchasedMask");
			NetworkVariableFields.Add(networkPurchasedMask);
			if (networkPersistentOwnedProductMask == null)
			{
				throw new Exception("CampaignVanHub.networkPersistentOwnedProductMask cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkPersistentOwnedProductMask.Initialize(this);
			__nameNetworkVariable(networkPersistentOwnedProductMask, "networkPersistentOwnedProductMask");
			NetworkVariableFields.Add(networkPersistentOwnedProductMask);
			if (networkPendingLevel == null)
			{
				throw new Exception("CampaignVanHub.networkPendingLevel cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkPendingLevel.Initialize(this);
			__nameNetworkVariable(networkPendingLevel, "networkPendingLevel");
			NetworkVariableFields.Add(networkPendingLevel);
			if (networkPhaseStartedAt == null)
			{
				throw new Exception("CampaignVanHub.networkPhaseStartedAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkPhaseStartedAt.Initialize(this);
			__nameNetworkVariable(networkPhaseStartedAt, "networkPhaseStartedAt");
			NetworkVariableFields.Add(networkPhaseStartedAt);
			if (networkPlayersAboard == null)
			{
				throw new Exception("CampaignVanHub.networkPlayersAboard cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkPlayersAboard.Initialize(this);
			__nameNetworkVariable(networkPlayersAboard, "networkPlayersAboard");
			NetworkVariableFields.Add(networkPlayersAboard);
			if (networkConnectedPlayers == null)
			{
				throw new Exception("CampaignVanHub.networkConnectedPlayers cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkConnectedPlayers.Initialize(this);
			__nameNetworkVariable(networkConnectedPlayers, "networkConnectedPlayers");
			NetworkVariableFields.Add(networkConnectedPlayers);
			if (networkOrderPhase == null)
			{
				throw new Exception("CampaignVanHub.networkOrderPhase cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkOrderPhase.Initialize(this);
			__nameNetworkVariable(networkOrderPhase, "networkOrderPhase");
			NetworkVariableFields.Add(networkOrderPhase);
			if (networkOrderReadyAt == null)
			{
				throw new Exception("CampaignVanHub.networkOrderReadyAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkOrderReadyAt.Initialize(this);
			__nameNetworkVariable(networkOrderReadyAt, "networkOrderReadyAt");
			NetworkVariableFields.Add(networkOrderReadyAt);
			if (networkOrderItemCount == null)
			{
				throw new Exception("CampaignVanHub.networkOrderItemCount cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkOrderItemCount.Initialize(this);
			__nameNetworkVariable(networkOrderItemCount, "networkOrderItemCount");
			NetworkVariableFields.Add(networkOrderItemCount);
			if (networkOrderTotal == null)
			{
				throw new Exception("CampaignVanHub.networkOrderTotal cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkOrderTotal.Initialize(this);
			__nameNetworkVariable(networkOrderTotal, "networkOrderTotal");
			NetworkVariableFields.Add(networkOrderTotal);
			if (networkOrderHasAirdrop == null)
			{
				throw new Exception("CampaignVanHub.networkOrderHasAirdrop cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkOrderHasAirdrop.Initialize(this);
			__nameNetworkVariable(networkOrderHasAirdrop, "networkOrderHasAirdrop");
			NetworkVariableFields.Add(networkOrderHasAirdrop);
			if (networkRoundSupplyFlybyAt == null)
			{
				throw new Exception("CampaignVanHub.networkRoundSupplyFlybyAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkRoundSupplyFlybyAt.Initialize(this);
			__nameNetworkVariable(networkRoundSupplyFlybyAt, "networkRoundSupplyFlybyAt");
			NetworkVariableFields.Add(networkRoundSupplyFlybyAt);
			if (networkRoundSupplyDelivered == null)
			{
				throw new Exception("CampaignVanHub.networkRoundSupplyDelivered cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkRoundSupplyDelivered.Initialize(this);
			__nameNetworkVariable(networkRoundSupplyDelivered, "networkRoundSupplyDelivered");
			NetworkVariableFields.Add(networkRoundSupplyDelivered);
			if (networkRewardFlybyAt == null)
			{
				throw new Exception("CampaignVanHub.networkRewardFlybyAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkRewardFlybyAt.Initialize(this);
			__nameNetworkVariable(networkRewardFlybyAt, "networkRewardFlybyAt");
			NetworkVariableFields.Add(networkRewardFlybyAt);
			if (networkOrderSerial == null)
			{
				throw new Exception("CampaignVanHub.networkOrderSerial cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkOrderSerial.Initialize(this);
			__nameNetworkVariable(networkOrderSerial, "networkOrderSerial");
			NetworkVariableFields.Add(networkOrderSerial);
			if (networkCartQuantities == null)
			{
				throw new Exception("CampaignVanHub.networkCartQuantities cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkCartQuantities.Initialize(this);
			__nameNetworkVariable(networkCartQuantities, "networkCartQuantities");
			NetworkVariableFields.Add(networkCartQuantities);
			if (networkOwnedQuantities == null)
			{
				throw new Exception("CampaignVanHub.networkOwnedQuantities cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkOwnedQuantities.Initialize(this);
			__nameNetworkVariable(networkOwnedQuantities, "networkOwnedQuantities");
			NetworkVariableFields.Add(networkOwnedQuantities);
			if (networkRunFailedAt == null)
			{
				throw new Exception("CampaignVanHub.networkRunFailedAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkRunFailedAt.Initialize(this);
			__nameNetworkVariable(networkRunFailedAt, "networkRunFailedAt");
			NetworkVariableFields.Add(networkRunFailedAt);
			if (networkNeedlePartyWipePending == null)
			{
				throw new Exception("CampaignVanHub.networkNeedlePartyWipePending cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkNeedlePartyWipePending.Initialize(this);
			__nameNetworkVariable(networkNeedlePartyWipePending, "networkNeedlePartyWipePending");
			NetworkVariableFields.Add(networkNeedlePartyWipePending);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(1261902554u, __rpc_handler_1261902554, "ExecuteAdminCommandServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(3919449322u, __rpc_handler_3919449322, "AdminCommandResultClientRpc", RpcInvokePermission.Server);
			__registerRpc(930827108u, __rpc_handler_930827108, "RequestNeedlePartyRespawnServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(3869382753u, __rpc_handler_3869382753, "ShowNeedleSoldCinematicClientRpc", RpcInvokePermission.Server);
			__registerRpc(33496506u, __rpc_handler_33496506, "ShowGoosePoppedCinematicClientRpc", RpcInvokePermission.Server);
			__registerRpc(2485291211u, __rpc_handler_2485291211, "FinishNeedleSoldCinematicClientRpc", RpcInvokePermission.Server);
			__registerRpc(1599516370u, __rpc_handler_1599516370, "RequestCartDeltaServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(2969078117u, __rpc_handler_2969078117, "RequestClearCartServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(3179312369u, __rpc_handler_3179312369, "RequestSubmitOrderServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(4115928774u, __rpc_handler_4115928774, "RequestLeverOpenServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(3212393336u, __rpc_handler_3212393336, "RequestLeverCloseServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(2607331648u, __rpc_handler_2607331648, "ShowDemoCompletionClientRpc", RpcInvokePermission.Server);
			__registerRpc(1809813653u, __rpc_handler_1809813653, "CloseConsoleClientRpc", RpcInvokePermission.Server);
			__registerRpc(1269915975u, __rpc_handler_1269915975, "BeginPersistentTransitionMaskClientRpc", RpcInvokePermission.Server);
			__registerRpc(2479856666u, __rpc_handler_2479856666, "CancelPersistentTransitionMaskClientRpc", RpcInvokePermission.Server);
			__registerRpc(3864557179u, __rpc_handler_3864557179, "NotifyArrivalReadyClientRpc", RpcInvokePermission.Server);
			__registerRpc(1305822850u, __rpc_handler_1305822850, "LockPlayersForTransitionClientRpc", RpcInvokePermission.Server);
			__registerRpc(2250646615u, __rpc_handler_2250646615, "RejectRequestClientRpc", RpcInvokePermission.Server);
			__registerRpc(2866969232u, __rpc_handler_2866969232, "BroadcastFailureClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_1261902554(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out AdminCommand value, default(FastBufferWriter.ForEnums));
				ByteUnpacker.ReadValueBitPacked(reader, out int value2);
				reader.ReadValueSafe(out float value3, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out float value4, default(FastBufferWriter.ForPrimitives));
				ServerRpcParams server = rpcParams.Server;
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CampaignVanHub)target).ExecuteAdminCommandServerRpc(value, value2, value3, value4, server);
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3919449322(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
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
				ClientRpcParams client = rpcParams.Client;
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CampaignVanHub)target).AdminCommandResultClientRpc(s, client);
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_930827108(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				RpcParams ext = rpcParams.Ext;
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CampaignVanHub)target).RequestNeedlePartyRespawnServerRpc(ext);
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3869382753(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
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
				reader.ReadValueSafe(out byte value2, default(FastBufferWriter.ForPrimitives));
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CampaignVanHub)target).ShowNeedleSoldCinematicClientRpc(s, value2);
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_33496506(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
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
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CampaignVanHub)target).ShowGoosePoppedCinematicClientRpc(s);
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2485291211(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CampaignVanHub)target).FinishNeedleSoldCinematicClientRpc();
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1599516370(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ByteUnpacker.ReadValueBitPacked(reader, out int value);
				ByteUnpacker.ReadValueBitPacked(reader, out int value2);
				ByteUnpacker.ReadValueBitPacked(reader, out uint value3);
				RpcParams ext = rpcParams.Ext;
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CampaignVanHub)target).RequestCartDeltaServerRpc(value, value2, value3, ext);
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2969078117(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ByteUnpacker.ReadValueBitPacked(reader, out uint value);
				RpcParams ext = rpcParams.Ext;
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CampaignVanHub)target).RequestClearCartServerRpc(value, ext);
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3179312369(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ByteUnpacker.ReadValueBitPacked(reader, out uint value);
				RpcParams ext = rpcParams.Ext;
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CampaignVanHub)target).RequestSubmitOrderServerRpc(value, ext);
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_4115928774(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ByteUnpacker.ReadValueBitPacked(reader, out uint value);
				RpcParams ext = rpcParams.Ext;
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CampaignVanHub)target).RequestLeverOpenServerRpc(value, ext);
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3212393336(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ByteUnpacker.ReadValueBitPacked(reader, out uint value);
				RpcParams ext = rpcParams.Ext;
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CampaignVanHub)target).RequestLeverCloseServerRpc(value, ext);
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2607331648(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CampaignVanHub)target).ShowDemoCompletionClientRpc();
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1809813653(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CampaignVanHub)target).CloseConsoleClientRpc();
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1269915975(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CampaignVanHub)target).BeginPersistentTransitionMaskClientRpc();
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2479856666(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CampaignVanHub)target).CancelPersistentTransitionMaskClientRpc();
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3864557179(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CampaignVanHub)target).NotifyArrivalReadyClientRpc();
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1305822850(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out bool value, default(FastBufferWriter.ForPrimitives));
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CampaignVanHub)target).LockPlayersForTransitionClientRpc(value);
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2250646615(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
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
				ClientRpcParams client = rpcParams.Client;
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CampaignVanHub)target).RejectRequestClientRpc(s, client);
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2866969232(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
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
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CampaignVanHub)target).BroadcastFailureClientRpc(s);
				((CampaignVanHub)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "CampaignVanHub";
		}
	}
}
