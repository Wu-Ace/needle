using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(Rigidbody))]
	public sealed class HayPiecePickup : HandheldItem
	{
		private BirdAgent birdCarrier;

		private readonly NetworkVariable<bool> compostVisible = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<byte> hayProduct = new NetworkVariable<byte>(0);

		private Transform compostVisualRoot;

		private GameObject compostBale;

		private int compostBaleKind;

		private Renderer[] compostOriginalRenderers;

		private DogNpcItem dogCarrier;

		private readonly NetworkList<Vector4> networkFallenChunkShape = new NetworkList<Vector4>();

		private readonly List<Vector4> preparedFallenChunkShape = new List<Vector4>();

		private readonly NetworkVariable<int> networkFallenChunkFullCount = new NetworkVariable<int>(0);

		private int preparedFallenChunkFullCount;

		private Transform fallenChunkCollisionRoot;

		private GameObject fallenChunkVisual;

		private int fallenChunkBuiltFor = -1;

		private readonly List<Collider> fallenChunkColliders = new List<Collider>();

		internal const int MaximumFallenChunkBoxes = 64;

		private readonly NetworkVariable<bool> packageVisible = new NetworkVariable<bool>(value: false);

		private Transform packageVisualRoot;

		private GameObject packageBox;

		private Renderer[] packageOriginalRenderers;

		private static readonly HashSet<HayPiecePickup> SpawnedPickups = new HashSet<HayPiecePickup>();

		private const string VisualName = "Hay Piece Visual";

		private const string HandfulVisualName = "Hay Handful Visual";

		private const string ChunkVisualName = "Hay Chunk Visual";

		private const string BaleVisualName = "Hay Bale Visual";

		private const string BaleImportedVisualName = "Hay Bale Imported Model";

		private const string BaleBindingPrefix = "Hay Bale Binding";

		private const string BaleResourcePath = "NeedleInAHaystack/HayBale/hay_bale";

		private static readonly Vector3 ObserverHeldPosePivot = new Vector3(0f, 1.42f, 0f);

		public static readonly Vector3 LooseHayHeldModelScale = new Vector3(0.010825f, 0.0125f, 0.24f);

		private readonly NetworkVariable<int> logicalStrandIndex = new NetworkVariable<int>(-1);

		private readonly NetworkVariable<uint> packedColor = new NetworkVariable<uint>(4291973656u);

		private readonly NetworkVariable<bool> isNeedle = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<HayRarity> hayRarity = new NetworkVariable<HayRarity>(HayRarity.Common);

		private readonly NetworkVariable<ushort> bundledPieceCount = new NetworkVariable<ushort>(1);

		private readonly NetworkVariable<float> toolCubeEdge = new NetworkVariable<float>(0f);

		private float preparedToolCubeEdge;

		private readonly NetworkVariable<bool> toolHandful = new NetworkVariable<bool>(value: false);

		private bool preparedToolHandful;

		private readonly NetworkVariable<double> looseCleanupEndsAt = new NetworkVariable<double>(0.0);

		private readonly NetworkVariable<bool> balePhysicsStaged = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<int> sourcePileSlot = new NetworkVariable<int>(-1);

		private int preparedSourcePile = -1;

		private Rigidbody pickupBody;

		private MeshFilter visualFilter;

		private MeshRenderer visualRenderer;

		private int preparedLogicalStrandIndex = -1;

		private uint preparedPackedColor = 4291973656u;

		private bool preparedIsNeedle;

		private bool appliedNeedleHayDisguise;

		private HayRarity preparedHayRarity;

		private ushort preparedBundledPieceCount = 1;

		private readonly List<int> bundledLogicalStrandIndices = new List<int>(32);

		private readonly HashSet<uint> scannedPresses = new HashSet<uint>();

		private readonly List<Collider> securedCargoColliders = new List<Collider>(8);

		private readonly List<bool> securedCargoTriggerStates = new List<bool>(8);

		private bool securedAsCargo;

		private bool detectorHeld;

		private readonly NetworkVariable<ulong> networkWheelbarrowCarrier = new NetworkVariable<ulong>(ulong.MaxValue);

		private readonly NetworkVariable<Vector3> networkCargoOffset = new NetworkVariable<Vector3>();

		private readonly NetworkVariable<Quaternion> networkCargoRotation = new NetworkVariable<Quaternion>(Quaternion.identity);

		private bool usesRendererCompensation;

		private GameObject baleVisual;

		private Transform baleImportedVisual;

		private GameObject handfulVisual;

		private GameObject chunkVisual;

		private GameObject conveyorHiddenHayVisual;

		private bool bundleCollisionConfigured;

		private MaterialPropertyBlock appearanceBlock;

		private float lastSupportingContactAt = float.NegativeInfinity;

		private float lastDomeSlideContactAt = float.NegativeInfinity;

		private Vector3 domeSlideNormal;

		private float settleCandidateStartedAt = float.NegativeInfinity;

		private float minimalPhysicsSettledAt = float.NegativeInfinity;

		private bool minimalPhysicsSettled;

		private bool toolUnloadLandingEffectPending;

		private bool worldDropLandingEffectPending;

		private Vector3 landingContactPoint;

		private Vector3 landingContactNormal;

		private float landingImpactSpeed;

		private float previousRareReveal;

		private bool rareRevealCuePlayed;

		private int rareRevealIdentity = int.MinValue;

		private static readonly HashSet<int> chimedRareStrands = new HashSet<int>();

		private static int chimedRareStrandsRun = int.MinValue;

		private double looseWorldSinceServer = double.PositiveInfinity;

		private bool looseCleanupFadeApplied;

		private Vector3 looseCleanupFadeStartScale = Vector3.one;

		private readonly List<Collider> stagedBaleColliders = new List<Collider>(8);

		private readonly List<bool> stagedBaleTriggerStates = new List<bool>(8);

		private Vector3 stagedBaleMoveStart;

		private Vector3 stagedBaleMoveTarget;

		private Quaternion stagedBaleRotationStart = Quaternion.identity;

		private Quaternion stagedBaleRotationTarget = Quaternion.identity;

		private float stagedBaleMoveStartedAt = float.NegativeInfinity;

		private bool stagedBaleHasClearTarget;

		private int stagedBaleClearConfirmations;

		private Vector3 looseHayWorldRootScale = LooseHayHeldModelScale;

		internal bool RodeConveyorServer;

		internal bool FromPitchforkServer;

		internal bool FromWheelbarrowServer;

		internal double ToolDropGraceUntilServer;

		private const float SettleLinearSpeed = 0.14f;

		private const float SettleAngularSpeed = 0.55f;

		private const float SettleDelaySeconds = 0.12f;

		private const float SupportingContactGraceSeconds = 0.16f;

		internal const float LooseCleanupFadeSeconds = 0.8f;

		internal const float BundleMinimumMass = 24f;

		internal const float BundleMaximumMass = 36f;

		internal const float BundleMassPerPiece = 0.12f;

		internal const float BundleLinearDamping = 0.65f;

		internal const float BundleAngularDamping = 3.25f;

		internal const float BundleMaximumAngularSpeed = 7f;

		internal const float BundleMaximumDepenetrationSpeed = 2f;

		internal const float LoosePieceMaximumDepenetrationSpeed = 3f;

		internal const float BundleSleepThreshold = 0.012f;

		internal const int BundleSolverIterations = 12;

		internal const int BundleSolverVelocityIterations = 6;

		private static readonly Vector3 BundleCenterOfMass = new Vector3(0f, -0.08f, 0f);

		private static Material baleStylizedMaterial;

		private const float LoosePieceMass = 0.055f;

		private const float LoosePieceLinearDamping = 0.08f;

		private const float LoosePieceAngularDamping = 0.12f;

		internal const float StagedBaleMoveSeconds = 0.3f;

		internal const int StagedBaleRequiredClearConfirmations = 2;

		public const int HandfulMinimumPieceCount = 2;

		public const int ChunkMinimumPieceCount = 10000;

		public const int BaleMinimumPieceCount = 30000;

		internal static readonly Vector3 ChunkColliderSize = new Vector3(0.625f, 0.625f, 0.625f);

		private GameObject duckVisualRoot;

		private bool visualPendingFirstScale;

		private int duckVisualCount = -1;

		private SearchPileMode visualPileMode;

		private bool visualIsGoal;

		private readonly NetworkVariable<bool> awaitingFirstLanding = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<bool> shredderIntake = new NetworkVariable<bool>(value: false);

		private bool attachingDirectlyFromDome;

		private ulong recentReleaseClient = ulong.MaxValue;

		private float recentReleaseUntil = float.NegativeInfinity;

		internal const float MergeRestLinearSpeed = 0.25f;

		internal const float MergeRestAngularSpeed = 1.2f;

		private float mergeRestSince = float.NegativeInfinity;

		private float mergeRestSampledAt = float.NegativeInfinity;

		private static readonly HashSet<int> BundleUniqueScratch = new HashSet<int>();

		internal const float MinimumToolCubeEdge = 0.12f;

		internal const float FallRecoveryWorldY = -20f;

		private HayStrandHeap wheelbarrowHeap;

		private readonly RaycastHit[] cleanupSupportHits = new RaycastHit[16];

		private static readonly List<Renderer> RareGlowRendererScratch = new List<Renderer>(32);

		private Renderer[] rareGlowClassifiedRenderers = Array.Empty<Renderer>();

		private Transform[] rareGlowClassifiedParents = Array.Empty<Transform>();

		private bool[] rareGlowExcluded = Array.Empty<bool>();

		internal const int HandfulMaximumStraws = 240;

		private const string HandfulStrawsName = "Hay handful straws";

		private static readonly Mesh[] handfulMeshes = new Mesh[241];

		private static readonly Mesh[] needleHandfulMeshes = new Mesh[241];

		internal BirdAgent RecoverableBird
		{
			get
			{
				if (!IsCarriedByBird)
				{
					return null;
				}
				return birdCarrier;
			}
		}

		internal bool IsCarriedByBird
		{
			get
			{
				if (birdCarrier != null)
				{
					return !birdCarrier.IsDead;
				}
				return false;
			}
		}

		public bool IsComposted => compostVisible.Value;

		public bool IsHayPaste => hayProduct.Value == 1;

		public bool IsHeavyHay => hayProduct.Value == 2;

		public bool IsFinishedProduct
		{
			get
			{
				if (!IsPackaged && !IsComposted)
				{
					return hayProduct.Value != 0;
				}
				return true;
			}
		}

		private int ProductModelKind
		{
			get
			{
				if (base.IsSpawned)
				{
					if (!compostVisible.Value)
					{
						if (hayProduct.Value != 0)
						{
							return 1 + hayProduct.Value;
						}
						return 0;
					}
					return 1;
				}
				return 0;
			}
		}

		internal bool IsCarriedByDog
		{
			get
			{
				if (dogCarrier != null)
				{
					return dogCarrier.IsSpawned;
				}
				return false;
			}
		}

		public bool IsFallenChunk => (base.IsSpawned ? networkFallenChunkShape.Count : preparedFallenChunkShape.Count) >= 2;

		internal int FallenChunkFullCount => Mathf.Max(BundlePieceCount, base.IsSpawned ? networkFallenChunkFullCount.Value : preparedFallenChunkFullCount);

		private List<Vector4> FallenChunkShape => CopyFallenChunkShape();

		internal bool IsConveyorCargo => ConveyorCargoStabilizer.IsConveyorCargo(base.Body);

		public bool IsPackaged => packageVisible.Value;

		public override bool UsesHoldToCarryInput => false;

		private const uint MachineHayThrowRpcId = 2936157207u;
		private const float MachineHayChargeSeconds = 0.8f;
		private readonly NetworkVariable<bool> machineHay = new NetworkVariable<bool>(false);
		private float chargeStarted = -1f;
		private float shoulderLiftStarted = float.NegativeInfinity;

		internal bool IsThrowableHayBundle => (IsHayBale || IsHayChunk) && !IsNeedle && !IsFallenChunk && !IsFinishedProduct;

		public override bool UsesChargedThrowInput => machineHay.Value ? !IsPackaged && !IsComposted : IsThrowableHayBundle;

		internal void MarkMachineHayServer()
		{
			machineHay.Value = true;
		}

		public override void BeginChargedThrowOwner(HandheldItemController holder)
		{
			if (!holder.IsOwner || !IsHeldBy(holder.OwnerClientId, HoldingHand))
			{
				return;
			}
			chargeStarted = Time.unscaledTime;
			BuriedFindPolishPresentation.SetWorldCarryThrowCharge(this, true, MachineHayChargeSeconds);
		}

		public override void ReleaseChargedThrowOwner(HandheldItemController holder)
		{
			if (!holder.IsOwner || chargeStarted < 0f)
			{
				return;
			}
			float charge = Mathf.Clamp01((Time.unscaledTime - chargeStarted) / MachineHayChargeSeconds);
			CancelChargedThrowPresentationOwner(holder);
			if (IsHeldBy(holder.OwnerClientId, HoldingHand))
			{
				ThrowMachineHayServerRpc(charge);
			}
		}

		public override void CancelChargedThrowPresentationOwner(HandheldItemController holder)
		{
			if (chargeStarted >= 0f)
			{
				chargeStarted = -1f;
				BuriedFindPolishPresentation.SetWorldCarryThrowCharge(this, false, MachineHayChargeSeconds);
			}
		}

		[ServerRpc(RequireOwnership = false)]
		private void ThrowMachineHayServerRpc(float charge, ServerRpcParams rpcParams = default)
		{
			if (NetworkManager == null || !NetworkManager.IsListening)
			{
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				var writer = __beginSendServerRpc(MachineHayThrowRpcId, rpcParams, RpcDelivery.Reliable);
				writer.WriteValueSafe(charge);
				__endSendServerRpc(ref writer, MachineHayThrowRpcId, rpcParams, RpcDelivery.Reliable);
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (!IsServer || !UsesChargedThrowInput || float.IsNaN(charge) || float.IsInfinity(charge) ||
				!IsHeldBy(rpcParams.Receive.SenderClientId, HoldingHand) || !TryResolveHolder(out var holder) ||
				!holder.TryGetViewPose(authoritativeServerPose: true, out var view) ||
				!TryResolveHeldThrowPosition(holder, out var position, out var canThrow) ||
				!TryVoluntaryDropServer(holder, HoldingHand, out _))
			{
				return;
			}
			SetServerPose(position, transform.rotation, dynamic: true);
			if (canThrow)
			{
				float speed = Mathf.SmoothStep(4f, 14f, Mathf.Clamp01(charge));
				WakeForToolServer(view.rotation * Vector3.forward * speed, Vector3.zero);
			}
		}

		private static void HandleMachineHayThrowRpc(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			if (target.NetworkManager == null || !target.NetworkManager.IsListening)
			{
				return;
			}
			reader.ReadValueSafe(out float charge);
			var pickup = (HayPiecePickup)target;
			pickup.__rpc_exec_stage = __RpcExecStage.Execute;
			pickup.ThrowMachineHayServerRpc(charge, rpcParams.Server);
			pickup.__rpc_exec_stage = __RpcExecStage.Send;
		}

		public static Mesh LooseHayHeldMesh => HayStrandVisualResources.UnitStraw;

		public bool IsToolHandful
		{
			get
			{
				if (base.IsSpawned ? toolHandful.Value : preparedToolHandful)
				{
					return BundlePieceCount > 1;
				}
				return false;
			}
		}

		internal HaystackDirector SourceDirector
		{
			get
			{
				if (sourcePileSlot.Value < 0)
				{
					if (!base.IsServer)
					{
						return HaystackDirector.ActiveLocalDirector;
					}
					return HaystackDirector.ActiveServerDirector;
				}
				return CompetitiveRace.Active?.ForSlot(sourcePileSlot.Value);
			}
		}

		private bool NeedleHayDisguise => false;

		internal int ContentVersionServer { get; private set; }

		internal bool IsSecuredInWheelbarrow => networkWheelbarrowCarrier.Value != ulong.MaxValue;

		internal Transform PressVisual
		{
			get
			{
				if (!IsHayBale || !(baleVisual != null))
				{
					if (!IsHayChunk || !(chunkVisual != null))
					{
						if (!IsHandful || !(handfulVisual != null))
						{
							return null;
						}
						return handfulVisual.transform;
					}
					return chunkVisual.transform;
				}
				return baleVisual.transform;
			}
		}

		internal ulong LastHandlerClientIdServer { get; private set; } = ulong.MaxValue;

		public int LogicalStrandIndex => logicalStrandIndex.Value;

		public bool IsNeedle
		{
			get
			{
				if (!base.IsSpawned)
				{
					return preparedIsNeedle;
				}
				return isNeedle.Value;
			}
		}

		internal bool UsesNeedleInventory
		{
			get
			{
				if (IsNeedle)
				{
					return !IsMeshPiece;
				}
				return false;
			}
		}

		public HayRarity Rarity
		{
			get
			{
				if (!base.IsSpawned)
				{
					return preparedHayRarity;
				}
				return hayRarity.Value;
			}
		}

		public bool IsRare
		{
			get
			{
				if (!IsNeedle)
				{
					return Rarity != HayRarity.Common;
				}
				return false;
			}
		}

		public int BundlePieceCount => Mathf.Max(1, base.IsSpawned ? bundledPieceCount.Value : preparedBundledPieceCount);

		internal float ToolCubeEdge
		{
			get
			{
				if (!base.IsSpawned)
				{
					return preparedToolCubeEdge;
				}
				return toolCubeEdge.Value;
			}
		}

		public HayRepresentationTier RepresentationTier
		{
			get
			{
				if (!IsToolHandful || IsMeshPiece || IsNeedle)
				{
					if (!(ToolCubeEdge > 0f) || IsMeshPiece || IsNeedle)
					{
						return ResolveRepresentationTier(BundlePieceCount);
					}
					return HayRepresentationTier.Chunk;
				}
				return HayRepresentationTier.Handful;
			}
		}

		public bool IsBundle => BundlePieceCount > 1;

		public bool IsHayBale => RepresentationTier == HayRepresentationTier.Bale;

		public bool IsHayChunk => RepresentationTier == HayRepresentationTier.Chunk;

		private bool UsesSingleHayPose
		{
			get
			{
				if (!IsLooseHayPiece && !IsHayChunk)
				{
					return IsHandful;
				}
				return true;
			}
		}

		private HayHeldPresentationProfile SingleHayProfile
		{
			get
			{
				if (!IsHayChunk)
				{
					if (!IsHandful)
					{
						return HayHeldPresentationProfiles.LooseHay;
					}
					return HayHeldPresentationProfiles.HayCluster;
				}
				return HayHeldPresentationProfiles.HayCube;
			}
		}

		public bool IsHandful => RepresentationTier == HayRepresentationTier.Handful;

		private bool IsMeshPiece => SearchPileModes.IsMeshLevel;

		private bool IsLooseHayPiece
		{
			get
			{
				if (!IsMeshPiece && !IsNeedle && !IsBundle)
				{
					return ToolCubeEdge <= 0f;
				}
				return false;
			}
		}

		internal bool UsesRendererCompensation => usesRendererCompensation;

		internal bool IsMinimalPhysicsSettled => minimalPhysicsSettled;

		private bool IsPlainHayBale => IsHayBale && !IsNeedle && !IsPackaged && !IsComposted;

		public override bool IsAvailableAsHandheld
		{
			get
			{
				if ((!IsPlainHayBale || UsesChargedThrowInput) && !shredderIntake.Value)
				{
					return !IsSecuredInWheelbarrow;
				}
				return false;
			}
		}

		internal bool CanTargetForHandPickup
		{
			get
			{
				if (IsAvailableAsHandheld && !awaitingFirstLanding.Value)
				{
					return !IsCarriedByBird;
				}
				return false;
			}
		}

		internal bool IsSecuredAsCargo => securedAsCargo;

		internal bool IsBalePhysicsStaged
		{
			get
			{
				if (balePhysicsStaged.Value)
				{
					return IsHayBale;
				}
				return false;
			}
		}

		internal bool HasStagedBaleClearTarget => stagedBaleHasClearTarget;

		internal bool HasFinishedStagedBaleMove
		{
			get
			{
				if (stagedBaleHasClearTarget)
				{
					return Time.time - stagedBaleMoveStartedAt >= 0.3f;
				}
				return false;
			}
		}

		internal double LooseWorldSinceServer => looseWorldSinceServer;

		internal bool IsLooseCleanupRunning => looseCleanupEndsAt.Value > 0.0;

		internal bool IsLooseCleanupCompleteServer
		{
			get
			{
				if (base.IsServer && IsLooseCleanupRunning)
				{
					return ServerTimeNow >= looseCleanupEndsAt.Value;
				}
				return false;
			}
		}

		internal bool CanExpireAsLooseCommonHayServer
		{
			get
			{
				if (base.IsServer && base.IsWorldPickup && !base.IsHeld && !IsNeedle && !IsRare && !IsBundle && ToolCubeEdge <= 0f)
				{
					return !securedAsCargo;
				}
				return false;
			}
		}

		internal bool CanExpireAsGroundHayServer
		{
			get
			{
				if (base.IsServer && base.IsWorldPickup && !base.IsHeld && !IsNeedle && !IsCarriedByBird && !securedAsCargo && !IsFallenChunk && (minimalPhysicsSettled || (base.Body != null && base.Body.IsSleeping())))
				{
					return !ConveyorCargoStabilizer.IsConveyorCargo(base.Body);
				}
				return false;
			}
		}

		public override string DisplayName
		{
			get
			{
				if (!IsPackaged)
				{
					if (!IsComposted)
					{
						if (!IsHeavyHay)
						{
							if (!IsHayPaste)
							{
								if (!NeedleHayDisguise)
								{
									if (IsNeedle)
									{
										HaystackDirector sourceDirector = SourceDirector;
										if ((object)sourceDirector != null && sourceDirector.NeedlesShowKinds)
										{
											return NeedleTypeCatalog.Name(SourceDirector.NeedleType(LogicalStrandIndex));
										}
									}
									if (!IsToolHandful || IsMeshPiece || IsNeedle)
									{
										if (!IsFallenChunk)
										{
											if (!(ToolCubeEdge > 0f) || IsMeshPiece || IsNeedle)
											{
												return FormatDisplayName(Rarity, BundlePieceCount, IsNeedle);
											}
											return EconomyDisplay.HayText("Hay cube ({0} hay)", BundlePieceCount);
										}
										return EconomyDisplay.HayText("Hay chunk ({0} hay)", BundlePieceCount);
									}
									return EconomyDisplay.HayText("Hay handful ({0} hay)", BundlePieceCount);
								}
								return FormatDisplayName(HayRarity.Common, 1, needle: false);
							}
							return GameLocalization.Text("Hay paste");
						}
						return GameLocalization.Text("Heavy hay");
					}
					return GameLocalization.Text("Compost bale");
				}
				return GameLocalization.Text("Hay package");
			}
		}

		private HayHeldPresentationProfile DuckHeldProfile => HayHeldPresentationProfiles.ForSearchPiece(visualPileMode, IsNeedle);

		internal bool IsWheelbarrowHeapCargo
		{
			get
			{
				if (IsHayChunk && !IsNeedle && !IsRare)
				{
					return !IsMeshPiece;
				}
				return false;
			}
		}

		internal float WheelbarrowHeapBaseDepth => ((ToolCubeEdge > 0f) ? ToolCubeEdge : ChunkColliderSize.x) * 0.5f;

		private double ServerTimeNow
		{
			get
			{
				if (!(base.NetworkManager != null) || !base.IsSpawned)
				{
					return Time.unscaledTimeAsDouble;
				}
				return base.NetworkManager.ServerTime.Time;
			}
		}

		protected override bool HeldPoseMirroredForLeftHand
		{
			get
			{
				if (!IsMeshPiece && !IsNeedle)
				{
					HayPrimaryHandPoseVariant pose;
					if (UsesSingleHayPose && (base.IsHeld ? base.HoldingHand : base.PickupHand) == HandSide.Left)
					{
						return !TryGetAuthoredLooseHayLeftPrimaryPose(SingleHayProfile, out pose);
					}
					return false;
				}
				return base.HeldPoseMirroredForLeftHand;
			}
		}

		internal void SetBirdCarrierPresentation(BirdAgent carrier)
		{
			birdCarrier = carrier;
		}

		internal void BeginBirdCarryServer(BirdAgent carrier)
		{
			if (base.IsServer && !(carrier == null))
			{
				if (base.IsHeld)
				{
					StowHeldWithoutPhysicsServer();
				}
				birdCarrier = carrier;
				awaitingFirstLanding.Value = false;
				worldDropLandingEffectPending = false;
				SecureAsWheelbarrowCargoServer(carrier.CargoPosition, carrier.CargoRotation);
			}
		}

		internal void FollowBirdServer(BirdAgent carrier)
		{
			if (base.IsServer && !(birdCarrier != carrier) && !(carrier == null))
			{
				pickupBody.position = carrier.CargoPosition;
				pickupBody.rotation = carrier.CargoRotation;
				base.transform.SetPositionAndRotation(carrier.CargoPosition, carrier.CargoRotation);
			}
		}

		internal void ReleaseFromBirdServer(Vector3 velocity)
		{
			birdCarrier = null;
			if (base.IsServer)
			{
				ReleaseFromMagnetServer(velocity);
				awaitingFirstLanding.Value = false;
				SourceDirector?.NotifyPromotedHayPoseChangedServer(base.transform.position);
			}
		}

		internal void ReturnFromBirdServer(Vector3 position)
		{
			if (base.IsServer)
			{
				pickupBody.position = position;
				base.transform.position = position;
				ReleaseFromBirdServer(Vector3.zero);
			}
		}

		private void HandleCompostChanged(bool previous, bool current)
		{
			UpdateCompostVisual();
		}

		private void HandleHayProductChanged(byte previous, byte current)
		{
			UpdateCompostVisual();
		}

		internal void RefreshCompostEntitlementServer()
		{
			if (!base.IsSpawned || !base.IsServer)
			{
				return;
			}
			HaystackDirector sourceDirector = SourceDirector;
			bool flag = false;
			bool flag2 = sourceDirector != null && !IsNeedle;
			bool flag3 = flag2;
			bool flag4 = flag2;
			if (flag2)
			{
				foreach (int bundledLogicalStrandIndex in bundledLogicalStrandIndices)
				{
					if (!sourceDirector.IsNeedleLogicalForPackaging(bundledLogicalStrandIndex))
					{
						flag = true;
						flag2 &= sourceDirector.IsCompostedHay(bundledLogicalStrandIndex);
						flag3 &= sourceDirector.IsHayPasteId(bundledLogicalStrandIndex);
						flag4 &= sourceDirector.IsHeavyHayId(bundledLogicalStrandIndex);
						if (!flag2 && !flag3 && !flag4)
						{
							break;
						}
					}
				}
			}
			compostVisible.Value = flag & flag2;
			hayProduct.Value = (byte)(flag ? (flag4 ? 2 : (flag3 ? 1 : 0)) : 0);
		}

		private void UpdateCompostVisual()
		{
			int productModelKind = ProductModelKind;
			if (compostBale == null && compostOriginalRenderers == null && productModelKind == 0)
			{
				return;
			}
			Transform transform = ((!IsHayBale) ? ((!IsHayChunk) ? null : chunkVisual?.transform) : baleVisual?.transform);
			bool flag = productModelKind != 0 && transform != null;
			Renderer[] array;
			if (compostVisualRoot != transform || (((compostBale != null) & flag) && compostBaleKind != productModelKind))
			{
				if (compostOriginalRenderers != null)
				{
					array = compostOriginalRenderers;
					foreach (Renderer renderer in array)
					{
						if (renderer != null)
						{
							renderer.forceRenderingOff = false;
						}
					}
				}
				if (compostBale != null)
				{
					UnityEngine.Object.Destroy(compostBale);
				}
				compostBale = null;
				compostOriginalRenderers = null;
				compostVisualRoot = transform;
			}
			if (flag && compostBale == null)
			{
				compostOriginalRenderers = transform.GetComponentsInChildren<Renderer>(includeInactive: true);
				Bounds bounds = default;
				bool flag2 = false;
				MeshFilter[] componentsInChildren = transform.GetComponentsInChildren<MeshFilter>(includeInactive: true);
				foreach (MeshFilter meshFilter in componentsInChildren)
				{
					if (meshFilter.sharedMesh == null)
					{
						continue;
					}
					Matrix4x4 matrix4x = transform.worldToLocalMatrix * meshFilter.transform.localToWorldMatrix;
					Bounds bounds2 = meshFilter.sharedMesh.bounds;
					for (int j = 0; j < 8; j++)
					{
						Vector3 vector = matrix4x.MultiplyPoint3x4(bounds2.center + Vector3.Scale(bounds2.extents, new Vector3(((j & 1) != 0) ? 1 : (-1), ((j & 2) != 0) ? 1 : (-1), ((j & 4) != 0) ? 1 : (-1))));
						if (!flag2)
						{
							flag2 = true;
							bounds = new Bounds(vector, Vector3.zero);
						}
						else
						{
							bounds.Encapsulate(vector);
						}
					}
				}
				compostBale = ((productModelKind == 1) ? CompostVisuals.CreateBale() : HayProductVisuals.Create(productModelKind - 1));
				NeedleStackLook.TintProduct(compostBale, productModelKind);
				compostBaleKind = productModelKind;
				compostBale.transform.SetParent(transform, worldPositionStays: false);
				Vector3 vector2 = (flag2 ? bounds.size : Vector3.one);
				float num = ((productModelKind == 3) ? 0.55f : 1f);
				compostBale.transform.localPosition = bounds.center - Vector3.up * (vector2.y * (1f - num) * 0.5f);
				compostBale.transform.localScale = new Vector3(vector2.x, vector2.y * num, vector2.z);
			}
			if (compostBale != null)
			{
				compostBale.SetActive(flag);
			}
			if (compostOriginalRenderers == null)
			{
				return;
			}
			array = compostOriginalRenderers;
			foreach (Renderer renderer2 in array)
			{
				if (renderer2 != null && (compostBale == null || !renderer2.transform.IsChildOf(compostBale.transform)))
				{
					renderer2.forceRenderingOff = flag;
				}
			}
		}

		internal void BeginDogCarryServer(DogNpcItem carrier, Vector3 position, Quaternion rotation)
		{
			if (base.IsServer && !(carrier == null))
			{
				dogCarrier = carrier;
				awaitingFirstLanding.Value = false;
				worldDropLandingEffectPending = false;
				SecureAsWheelbarrowCargoServer(position, rotation);
			}
		}

		internal void FollowDogServer(DogNpcItem carrier, Vector3 position, Quaternion rotation)
		{
			if (base.IsServer && !(dogCarrier != carrier) && !(carrier == null) && !(pickupBody == null))
			{
				pickupBody.position = position;
				pickupBody.rotation = rotation;
				base.transform.SetPositionAndRotation(position, rotation);
			}
		}

		internal void ReleaseFromDogServer(Vector3 velocity)
		{
			dogCarrier = null;
			if (base.IsServer)
			{
				ReleaseFromMagnetServer(velocity);
				SourceDirector?.NotifyPromotedHayPoseChangedServer(base.transform.position);
			}
		}

		internal void AbandonDogCarryServer()
		{
			dogCarrier = null;
			if (base.IsServer)
			{
				ClearSecuredCargoStateServer();
			}
		}

		internal void PrepareFallenChunkShape(IReadOnlyList<Vector4> shape, int fullCount = 0)
		{
			preparedFallenChunkFullCount = fullCount;
			preparedFallenChunkShape.Clear();
			if (shape != null)
			{
				for (int i = 0; i + 1 < shape.Count && i < 128; i += 2)
				{
					preparedFallenChunkShape.Add(shape[i]);
					preparedFallenChunkShape.Add(shape[i + 1]);
				}
				if (base.IsSpawned && base.IsServer)
				{
					PublishFallenChunkShapeServer();
				}
			}
		}

		private void PublishFallenChunkShapeServer()
		{
			if (!base.IsServer)
			{
				return;
			}
			if (networkFallenChunkShape.Count > 0)
			{
				networkFallenChunkShape.Clear();
			}
			foreach (Vector4 item in preparedFallenChunkShape)
			{
				networkFallenChunkShape.Add(item);
			}
			networkFallenChunkFullCount.Value = ((preparedFallenChunkShape.Count >= 2) ? Mathf.Max(BundlePieceCount, preparedFallenChunkFullCount) : 0);
		}

		internal List<Vector4> CopyFallenChunkShape()
		{
			List<Vector4> list = new List<Vector4>();
			if (base.IsSpawned)
			{
				foreach (Vector4 item in networkFallenChunkShape)
				{
					list.Add(item);
				}
			}
			else
			{
				list.AddRange(preparedFallenChunkShape);
			}
			return list;
		}

		private void HandleFallenChunkShapeChanged(NetworkListEvent<Vector4> change)
		{
			if (!IsInvoking("RefreshFallenChunkAppearance"))
			{
				Invoke("RefreshFallenChunkAppearance", 0f);
			}
		}

		private void RefreshFallenChunkAppearance()
		{
			if (base.IsSpawned)
			{
				ApplyAppearance();
			}
		}

		internal void ClearFallenChunkShapeServer()
		{
			if (base.IsServer)
			{
				preparedFallenChunkShape.Clear();
				preparedFallenChunkFullCount = 0;
				if (networkFallenChunkShape.Count > 0)
				{
					networkFallenChunkShape.Clear();
				}
			}
		}

		private void TearDownFallenChunkPresentation()
		{
			if (fallenChunkVisual != null)
			{
				UnityEngine.Object.Destroy(fallenChunkVisual);
			}
			fallenChunkVisual = null;
			if (fallenChunkColliders.Count > 0 && fallenChunkColliders[0] != null)
			{
				UnityEngine.Object.Destroy(fallenChunkColliders[0].transform.parent.gameObject);
			}
			fallenChunkColliders.Clear();
			fallenChunkCollisionRoot = null;
			fallenChunkBuiltFor = -1;
		}

		private void ApplyFallenChunkPresentation()
		{
			TryGetComponent<BoxCollider>(out var component);
			if (!IsFallenChunk || base.IsHeld)
			{
				if (fallenChunkBuiltFor != -1 || !(fallenChunkVisual == null))
				{
					TearDownFallenChunkPresentation();
					if (component != null)
					{
						component.enabled = true;
					}
					if (chunkVisual != null)
					{
						chunkVisual.SetActive(value: true);
					}
				}
				return;
			}
			List<Vector4> fallenChunkShape = FallenChunkShape;
			int num = fallenChunkShape.Count;
			foreach (Vector4 item in fallenChunkShape)
			{
				num = num * 31 + item.GetHashCode();
			}
			if (num == -1)
			{
				num = 0;
			}
			if (chunkVisual != null)
			{
				chunkVisual.SetActive(value: false);
			}
			if (fallenChunkBuiltFor != num || fallenChunkVisual == null)
			{
				TearDownFallenChunkPresentation();
				fallenChunkBuiltFor = num;
				fallenChunkVisual = HayFallenChunkVisual.Build(base.transform, fallenChunkShape, LogicalStrandIndex, out var hulls);
				GameObject gameObject = new GameObject("Fallen chunk collision");
				gameObject.layer = base.gameObject.layer;
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				fallenChunkCollisionRoot = gameObject.transform;
				Mesh[] array = hulls;
				foreach (Mesh sharedMesh in array)
				{
					GameObject obj = new GameObject("Lump", typeof(MeshCollider));
					obj.layer = base.gameObject.layer;
					obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
					MeshCollider component2 = obj.GetComponent<MeshCollider>();
					component2.convex = true;
					component2.sharedMesh = sharedMesh;
					if (component != null)
					{
						component2.sharedMaterial = component.sharedMaterial;
					}
					fallenChunkColliders.Add(component2);
				}
			}
			float f = Mathf.Clamp01((float)BundlePieceCount / (float)Mathf.Max(1, FallenChunkFullCount));
			Vector3 vector = Vector3.one * Mathf.Clamp(Mathf.Pow(f, 1f / 3f), 0.3f, 1f);
			if (fallenChunkVisual != null)
			{
				fallenChunkVisual.transform.localScale = vector;
			}
			if (fallenChunkCollisionRoot != null && fallenChunkCollisionRoot.localScale != vector)
			{
				fallenChunkCollisionRoot.localScale = vector;
			}
			if (component != null)
			{
				component.enabled = fallenChunkColliders.Count == 0;
			}
			if (pickupBody != null)
			{
				pickupBody.mass = Mathf.Clamp((float)BundlePieceCount * 0.055f * 0.2f, 1.8f, 30f);
				pickupBody.ResetCenterOfMass();
				pickupBody.ResetInertiaTensor();
			}
		}

		private static bool IsPackageRenderer(Renderer renderer)
		{
			if (renderer != null && renderer.transform.parent != null)
			{
				return renderer.transform.parent.name == "Packaged hay box";
			}
			return false;
		}

		private void HandlePackageChanged(bool previous, bool current)
		{
			UpdatePackageVisual();
		}

		internal void RefreshPackageEntitlementServer()
		{
			if (!base.IsSpawned || !base.IsServer)
			{
				return;
			}
			HaystackDirector sourceDirector = SourceDirector;
			bool flag = false;
			bool flag2 = sourceDirector != null && !IsNeedle;
			if (flag2)
			{
				foreach (int bundledLogicalStrandIndex in bundledLogicalStrandIndices)
				{
					if (!sourceDirector.IsNeedleLogicalForPackaging(bundledLogicalStrandIndex))
					{
						flag = true;
						if (!sourceDirector.IsPackagedHay(bundledLogicalStrandIndex))
						{
							flag2 = false;
							break;
						}
					}
				}
			}
			packageVisible.Value = flag & flag2;
		}

		private void UpdatePackageVisual()
		{
			if (packageBox == null && packageOriginalRenderers == null && (!base.IsSpawned || !packageVisible.Value))
			{
				return;
			}
			Transform transform = ((!IsHayBale) ? ((!IsHayChunk) ? null : chunkVisual?.transform) : baleVisual?.transform);
			bool flag = base.IsSpawned && packageVisible.Value && transform != null;
			Renderer[] array;
			if (packageVisualRoot != transform)
			{
				if (packageOriginalRenderers != null)
				{
					array = packageOriginalRenderers;
					foreach (Renderer renderer in array)
					{
						if (renderer != null)
						{
							renderer.forceRenderingOff = false;
						}
					}
				}
				if (packageBox != null)
				{
					UnityEngine.Object.Destroy(packageBox);
				}
				packageBox = null;
				packageOriginalRenderers = null;
				packageVisualRoot = transform;
			}
			if (flag && packageBox == null)
			{
				packageOriginalRenderers = transform.GetComponentsInChildren<Renderer>(includeInactive: true);
				Bounds bounds = default;
				bool flag2 = false;
				MeshFilter[] componentsInChildren = transform.GetComponentsInChildren<MeshFilter>(includeInactive: true);
				foreach (MeshFilter meshFilter in componentsInChildren)
				{
					if (meshFilter.sharedMesh == null)
					{
						continue;
					}
					Matrix4x4 matrix4x = transform.worldToLocalMatrix * meshFilter.transform.localToWorldMatrix;
					Bounds bounds2 = meshFilter.sharedMesh.bounds;
					for (int j = 0; j < 8; j++)
					{
						Vector3 vector = matrix4x.MultiplyPoint3x4(bounds2.center + Vector3.Scale(bounds2.extents, new Vector3(((j & 1) != 0) ? 1 : (-1), ((j & 2) != 0) ? 1 : (-1), ((j & 4) != 0) ? 1 : (-1))));
						if (!flag2)
						{
							flag2 = true;
							bounds = new Bounds(vector, Vector3.zero);
						}
						else
						{
							bounds.Encapsulate(vector);
						}
					}
				}
				packageBox = HayPackagerVisual.CreateBox();
				packageBox.transform.SetParent(transform, worldPositionStays: false);
				packageBox.transform.localPosition = bounds.center;
				packageBox.transform.localScale = (flag2 ? bounds.size : Vector3.one);
			}
			if (packageBox != null)
			{
				packageBox.SetActive(flag);
			}
			if (packageOriginalRenderers == null)
			{
				return;
			}
			array = packageOriginalRenderers;
			foreach (Renderer renderer2 in array)
			{
				if (renderer2 != null)
				{
					renderer2.forceRenderingOff = flag;
				}
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetSpawnedPickups()
		{
			SpawnedPickups.Clear();
		}

		internal static void CopySpawnedPickups(List<HayPiecePickup> destination)
		{
			destination.Clear();
			foreach (HayPiecePickup spawnedPickup in SpawnedPickups)
			{
				if (spawnedPickup != null && spawnedPickup.IsSpawned && spawnedPickup.gameObject.activeInHierarchy)
				{
					destination.Add(spawnedPickup);
				}
			}
		}

		private void PrepareSource(HaystackDirector source)
		{
			preparedSourcePile = ((source != null) ? source.CompetitiveSlot : (-1));
			if (base.IsSpawned)
			{
				sourcePileSlot.Value = preparedSourcePile;
			}
		}

		internal void TransferCompetitiveCargo(HaystackDirector destination, List<int> ids)
		{
			if (base.IsServer && base.IsSpawned && !IsNeedle && ids != null && ids.Count != 0)
			{
				PrepareSource(destination);
				logicalStrandIndex.Value = ids[0];
				preparedLogicalStrandIndex = ids[0];
				ContentsChangedServer();
				bundledLogicalStrandIndices.Clear();
				bundledLogicalStrandIndices.AddRange(ids);
				RefreshPackageEntitlementServer();
				RefreshCompostEntitlementServer();
				usesRendererCompensation = false;
			}
		}

		internal bool BeginPressScan(uint pressId)
		{
			if (!IsFallenChunk)
			{
				return scannedPresses.Add(pressId);
			}
			return false;
		}

		internal bool WasPressScanned(uint pressId)
		{
			return scannedPresses.Contains(pressId);
		}

		private void ContentsChangedServer()
		{
			scannedPresses.Clear();
			ContentVersionServer++;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetChimedRareStrands()
		{
			chimedRareStrands.Clear();
			chimedRareStrandsRun = int.MinValue;
		}

		internal static bool FirstRareChime(int identity, int run)
		{
			if (run != chimedRareStrandsRun)
			{
				chimedRareStrands.Clear();
				chimedRareStrandsRun = run;
			}
			return chimedRareStrands.Add(identity);
		}

		internal void MarkLandedServer()
		{
			if (base.IsServer && base.IsSpawned && awaitingFirstLanding.Value)
			{
				awaitingFirstLanding.Value = false;
			}
		}

		internal void SetLastHandlerServer(ulong clientId)
		{
			if (base.IsServer)
			{
				LastHandlerClientIdServer = clientId;
			}
		}

		internal static bool InitialLandingBlocksHandPickup(bool awaitingLanding, bool needle, bool minimallySettled, bool bodySleeping)
		{
			if (awaitingLanding && !needle && !minimallySettled)
			{
				return !bodySleeping;
			}
			return false;
		}

		internal void NoteHandRelease(ulong clientId)
		{
			recentReleaseClient = clientId;
			recentReleaseUntil = Time.unscaledTime + 1.25f;
		}

		internal bool IsRegrabBlockedFor(ulong clientId)
		{
			if (!IsNeedle && clientId == recentReleaseClient)
			{
				return Time.unscaledTime < recentReleaseUntil;
			}
			return false;
		}

		internal bool HasBeenGroundHayForServer(float seconds)
		{
			if (CanExpireAsGroundHayServer && double.IsFinite(looseWorldSinceServer))
			{
				return ServerTimeNow - looseWorldSinceServer >= (double)Mathf.Max(0f, seconds);
			}
			return false;
		}

		internal bool HasBeenLooseCommonHayForServer(float seconds)
		{
			if (CanExpireAsLooseCommonHayServer && double.IsFinite(looseWorldSinceServer))
			{
				return ServerTimeNow - looseWorldSinceServer >= (double)Mathf.Max(0f, seconds);
			}
			return false;
		}

		internal bool HasBeenMinimalPhysicsSettledFor(float seconds)
		{
			if (minimalPhysicsSettled && float.IsFinite(minimalPhysicsSettledAt))
			{
				return Time.time - minimalPhysicsSettledAt >= Mathf.Max(0f, seconds);
			}
			return false;
		}

		internal bool SampleRestForMergeServer(float now, float requiredSeconds, float maximumSampleGap)
		{
			Rigidbody rigidbody = pickupBody;
			bool restingNow = base.IsServer && rigidbody != null && !rigidbody.isKinematic && !base.IsHeld && !securedAsCargo && (rigidbody.IsSleeping() || IsMergeRestVelocity(rigidbody.linearVelocity, rigidbody.angularVelocity));
			mergeRestSince = AdvanceMergeRestWindow(mergeRestSince, mergeRestSampledAt, now, restingNow, maximumSampleGap);
			mergeRestSampledAt = now;
			if (float.IsFinite(mergeRestSince))
			{
				return now - mergeRestSince >= Mathf.Max(0f, requiredSeconds);
			}
			return false;
		}

		internal static bool IsMergeRestVelocity(Vector3 linearVelocity, Vector3 angularVelocity)
		{
			if (linearVelocity.sqrMagnitude <= 0.0625f)
			{
				return angularVelocity.sqrMagnitude <= 1.44f;
			}
			return false;
		}

		internal static float AdvanceMergeRestWindow(float restSince, float lastSampleAt, float now, bool restingNow, float maximumSampleGap)
		{
			if (!restingNow || !float.IsFinite(now))
			{
				return float.NegativeInfinity;
			}
			if (!float.IsFinite(restSince) || !float.IsFinite(lastSampleAt) || now < lastSampleAt || now - lastSampleAt > Mathf.Max(0f, maximumSampleGap))
			{
				return now;
			}
			return restSince;
		}

		internal static string FormatDisplayName(HayRarity rarity, int bundlePieceCount, bool needle)
		{
			string text = rarity switch
			{
				HayRarity.Gold => "Gold ", 
				HayRarity.Lapis => "Lapis ", 
				HayRarity.Diamond => "Diamond ", 
				_ => string.Empty, 
			};
			if (SearchPileModes.IsMeshLevel)
			{
				if (!needle)
				{
					return text + ((bundlePieceCount > 1) ? $"{bundlePieceCount} {SearchPileModes.Pieces(SearchPileModes.ActiveMode)}" : SearchPileModes.PieceDisplayName(SearchPileModes.ActiveMode));
				}
				return SearchPileModes.ObjectiveDisplayName(SearchPileModes.ActiveMode);
			}
			if (needle)
			{
				if (!NeedleStackLook.ObjectiveIsHay)
				{
					return "Needle";
				}
				return "Hay piece";
			}
			int num = Mathf.Max(1, bundlePieceCount);
			if (NeedleStackLook.Active && ResolveRepresentationTier(num) == HayRepresentationTier.Piece)
			{
				return rarity switch
				{
					HayRarity.Gold => "Gold-plated needle", 
					HayRarity.Lapis => "Lapis needle", 
					HayRarity.Diamond => "Diamond-tipped needle", 
					_ => "Needle", 
				};
			}
			return ResolveRepresentationTier(num) switch
			{
				HayRepresentationTier.Bale => GameLocalization.Text(text) + EconomyDisplay.HayText("Hay bale ({0} hay)", num), 
				HayRepresentationTier.Chunk => GameLocalization.Text(text) + EconomyDisplay.HayText("Hay chunk ({0} hay)", num), 
				HayRepresentationTier.Handful => GameLocalization.Text(text) + EconomyDisplay.HayText("Hay handful ({0} hay)", num), 
				_ => text + "Hay Piece", 
			};
		}

		public static HayRepresentationTier ResolveRepresentationTier(int pieceCount)
		{
			int num = Mathf.Max(1, pieceCount);
			if (num >= 30000)
			{
				return HayRepresentationTier.Bale;
			}
			if (num >= 10000)
			{
				return HayRepresentationTier.Chunk;
			}
			if (num >= 2)
			{
				return HayRepresentationTier.Handful;
			}
			return HayRepresentationTier.Piece;
		}

		public static Vector3 ResolveBundleHalfExtents(HayRepresentationTier tier)
		{
			return tier switch
			{
				HayRepresentationTier.Bale => new Vector3(0.625f, 0.36f, 0.41f), 
				HayRepresentationTier.Chunk => ChunkColliderSize * 0.5f, 
				HayRepresentationTier.Handful => new Vector3(0.14f, 0.08f, 0.21f), 
				_ => Vector3.one * 0.5f, 
			};
		}

		protected override void Awake()
		{
			base.Awake();
			pickupBody = GetComponent<Rigidbody>();
			EnsureVisual();
			HayHeldPresentationProfile looseHay = HayHeldPresentationProfiles.LooseHay;
			ConfigureHeldPresentationRuntime((visualRenderer != null) ? visualRenderer.transform : null, HandSide.Right, configuredOccupiesBothHands: false, looseHay.OwnerPosition, looseHay.OwnerEuler, looseHay.OwnerRightGripLocalPosition, looseHay.OwnerLeftGripLocalPosition, Vector3.zero, looseHay.OwnerScale, looseHay.ObserverScale, LooseHayHeldModelScale, configuredHeldVisualScaleIsWorldSpace: true, looseHay.OwnerItemOffsetPosition, looseHay.OwnerItemOffsetEuler, looseHay.ObserverItemOffsetPosition, looseHay.ObserverItemOffsetEuler, looseHay.OwnerItemOffsetScale, looseHay.ObserverItemOffsetScale);
			ConfigureObserverHeldGripsRuntime(looseHay.ObserverRightGripLocalPosition, looseHay.ObserverLeftGripLocalPosition);
		}

		public override void OnNetworkSpawn()
		{
			if (GetComponent<HayGrassClearing>() == null)
			{
				base.gameObject.AddComponent<HayGrassClearing>();
			}
			base.OnNetworkSpawn();
			ArmUnscaledStrawGuard();
			SpawnedPickups.Add(this);
			NetworkVariable<int> networkVariable = logicalStrandIndex;
			networkVariable.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleIdentityChanged));
			NetworkVariable<uint> networkVariable2 = packedColor;
			networkVariable2.OnValueChanged = (NetworkVariable<uint>.OnValueChangedDelegate)Delegate.Combine(networkVariable2.OnValueChanged, new NetworkVariable<uint>.OnValueChangedDelegate(HandleColorChanged));
			NetworkVariable<bool> networkVariable3 = isNeedle;
			networkVariable3.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable3.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleNeedleChanged));
			NetworkVariable<HayRarity> networkVariable4 = hayRarity;
			networkVariable4.OnValueChanged = (NetworkVariable<HayRarity>.OnValueChangedDelegate)Delegate.Combine(networkVariable4.OnValueChanged, new NetworkVariable<HayRarity>.OnValueChangedDelegate(HandleRarityChanged));
			NetworkVariable<ushort> networkVariable5 = bundledPieceCount;
			networkVariable5.OnValueChanged = (NetworkVariable<ushort>.OnValueChangedDelegate)Delegate.Combine(networkVariable5.OnValueChanged, new NetworkVariable<ushort>.OnValueChangedDelegate(HandleBundleCountChanged));
			NetworkVariable<float> networkVariable6 = toolCubeEdge;
			networkVariable6.OnValueChanged = (NetworkVariable<float>.OnValueChangedDelegate)Delegate.Combine(networkVariable6.OnValueChanged, new NetworkVariable<float>.OnValueChangedDelegate(HandleToolCubeChanged));
			NetworkVariable<bool> networkVariable7 = toolHandful;
			networkVariable7.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable7.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleToolHandfulChanged));
			NetworkVariable<bool> networkVariable8 = packageVisible;
			networkVariable8.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable8.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandlePackageChanged));
			NetworkVariable<bool> networkVariable9 = compostVisible;
			networkVariable9.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable9.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleCompostChanged));
			NetworkVariable<byte> networkVariable10 = hayProduct;
			networkVariable10.OnValueChanged = (NetworkVariable<byte>.OnValueChangedDelegate)Delegate.Combine(networkVariable10.OnValueChanged, new NetworkVariable<byte>.OnValueChangedDelegate(HandleHayProductChanged));
			NetworkVariable<bool> networkVariable11 = balePhysicsStaged;
			networkVariable11.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable11.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleBalePhysicsStagedChanged));
			NetworkVariable<ulong> networkVariable12 = networkWheelbarrowCarrier;
			networkVariable12.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Combine(networkVariable12.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(HandleWheelbarrowCarrierChanged));
			networkFallenChunkShape.OnListChanged += HandleFallenChunkShapeChanged;
			if (base.IsServer)
			{
				PublishFallenChunkShapeServer();
				sourcePileSlot.Value = preparedSourcePile;
				logicalStrandIndex.Value = preparedLogicalStrandIndex;
				packedColor.Value = preparedPackedColor;
				isNeedle.Value = preparedIsNeedle;
				hayRarity.Value = ((!preparedIsNeedle) ? preparedHayRarity : HayRarity.Common);
				bundledPieceCount.Value = preparedBundledPieceCount;
				toolCubeEdge.Value = preparedToolCubeEdge;
				toolHandful.Value = preparedToolHandful;
				awaitingFirstLanding.Value = !preparedIsNeedle && !IsMeshPiece;
				shredderIntake.Value = false;
				looseCleanupEndsAt.Value = 0.0;
				looseWorldSinceServer = ((!preparedIsNeedle && preparedBundledPieceCount <= 1) ? ServerTimeNow : double.PositiveInfinity);
			}
			ApplyAppearance();
			ApplyStagedBaleCollisionState(balePhysicsStaged.Value);
			HandleWheelbarrowCarrierChanged(ulong.MaxValue, networkWheelbarrowCarrier.Value);
		}

		public override void OnNetworkDespawn()
		{
			SetConveyorHiddenHayVisual(null);
			CancelChargedThrowPresentationOwner(null);
			if (base.IsServer)
			{
				ClearSecuredCargoStateServer();
			}
			SpawnedPickups.Remove(this);
			NetworkVariable<int> networkVariable = logicalStrandIndex;
			networkVariable.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleIdentityChanged));
			NetworkVariable<uint> networkVariable2 = packedColor;
			networkVariable2.OnValueChanged = (NetworkVariable<uint>.OnValueChangedDelegate)Delegate.Remove(networkVariable2.OnValueChanged, new NetworkVariable<uint>.OnValueChangedDelegate(HandleColorChanged));
			NetworkVariable<bool> networkVariable3 = isNeedle;
			networkVariable3.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable3.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleNeedleChanged));
			NetworkVariable<HayRarity> networkVariable4 = hayRarity;
			networkVariable4.OnValueChanged = (NetworkVariable<HayRarity>.OnValueChangedDelegate)Delegate.Remove(networkVariable4.OnValueChanged, new NetworkVariable<HayRarity>.OnValueChangedDelegate(HandleRarityChanged));
			NetworkVariable<ushort> networkVariable5 = bundledPieceCount;
			networkVariable5.OnValueChanged = (NetworkVariable<ushort>.OnValueChangedDelegate)Delegate.Remove(networkVariable5.OnValueChanged, new NetworkVariable<ushort>.OnValueChangedDelegate(HandleBundleCountChanged));
			NetworkVariable<float> networkVariable6 = toolCubeEdge;
			networkVariable6.OnValueChanged = (NetworkVariable<float>.OnValueChangedDelegate)Delegate.Remove(networkVariable6.OnValueChanged, new NetworkVariable<float>.OnValueChangedDelegate(HandleToolCubeChanged));
			NetworkVariable<bool> networkVariable7 = toolHandful;
			networkVariable7.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable7.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleToolHandfulChanged));
			NetworkVariable<bool> networkVariable8 = packageVisible;
			networkVariable8.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable8.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandlePackageChanged));
			NetworkVariable<bool> networkVariable9 = compostVisible;
			networkVariable9.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable9.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleCompostChanged));
			NetworkVariable<byte> networkVariable10 = hayProduct;
			networkVariable10.OnValueChanged = (NetworkVariable<byte>.OnValueChangedDelegate)Delegate.Remove(networkVariable10.OnValueChanged, new NetworkVariable<byte>.OnValueChangedDelegate(HandleHayProductChanged));
			NetworkVariable<bool> networkVariable11 = balePhysicsStaged;
			networkVariable11.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable11.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleBalePhysicsStagedChanged));
			NetworkVariable<ulong> networkVariable12 = networkWheelbarrowCarrier;
			networkVariable12.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Remove(networkVariable12.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(HandleWheelbarrowCarrierChanged));
			networkFallenChunkShape.OnListChanged -= HandleFallenChunkShapeChanged;
			TearDownFallenChunkPresentation();
			if (TryGetComponent<BoxCollider>(out var component))
			{
				component.enabled = true;
			}
			SetCargoCollisionPresentation(secured: false);
			RestoreStagedBaleColliderStates();
			toolUnloadLandingEffectPending = false;
			base.OnNetworkDespawn();
		}

		public void PrepareServer(HayStrandPose strand, bool needle = false, bool rendererCompensated = true, HayRarity rarity = HayRarity.Common, HaystackDirector source = null)
		{
			PrepareSource(source);
			if (!(NetworkManager.Singleton == null) && NetworkManager.Singleton.IsServer)
			{
				preparedLogicalStrandIndex = strand.LogicalIndex;
				preparedIsNeedle = needle;
				preparedHayRarity = ((!needle) ? rarity : HayRarity.Common);
				preparedPackedColor = PackColor(strand.Color);
				preparedBundledPieceCount = 1;
				preparedToolCubeEdge = 0f;
				preparedToolHandful = false;
				preparedFallenChunkShape.Clear();
				LastHandlerClientIdServer = ulong.MaxValue;
				RodeConveyorServer = (FromPitchforkServer = (FromWheelbarrowServer = false));
				ToolDropGraceUntilServer = 0.0;
				looseWorldSinceServer = (needle ? double.PositiveInfinity : ServerTimeNow);
				usesRendererCompensation = rendererCompensated;
				ContentsChangedServer();
				bundledLogicalStrandIndices.Clear();
				bundledLogicalStrandIndices.Add(strand.LogicalIndex);
				toolUnloadLandingEffectPending = false;
				if (base.IsSpawned)
				{
					logicalStrandIndex.Value = preparedLogicalStrandIndex;
					packedColor.Value = preparedPackedColor;
					isNeedle.Value = preparedIsNeedle;
					hayRarity.Value = preparedHayRarity;
					bundledPieceCount.Value = 1;
					toolCubeEdge.Value = 0f;
					toolHandful.Value = false;
					awaitingFirstLanding.Value = !preparedIsNeedle && !IsMeshPiece;
				}
				Vector3 localScale = (needle ? HayStrandVisualResources.NeedleDecoyWorldScale : new Vector3(strand.Width * 2f, strand.Width * 2f, strand.Length));
				if (IsMeshPiece)
				{
					localScale = Vector3.one;
				}
				if (!needle)
				{
					looseHayWorldRootScale = localScale;
				}
				base.transform.SetPositionAndRotation(strand.Midpoint, strand.Rotation);
				base.transform.localScale = localScale;
				if (pickupBody == null)
				{
					pickupBody = GetComponent<Rigidbody>();
				}
				if (pickupBody != null)
				{
					pickupBody.detectCollisions = true;
					pickupBody.isKinematic = false;
					pickupBody.useGravity = true;
					pickupBody.position = strand.Midpoint;
					pickupBody.rotation = strand.Rotation;
					pickupBody.linearVelocity = Vector3.zero;
					pickupBody.angularVelocity = Vector3.zero;
					pickupBody.WakeUp();
				}
				minimalPhysicsSettled = false;
				minimalPhysicsSettledAt = float.NegativeInfinity;
				settleCandidateStartedAt = float.NegativeInfinity;
				lastSupportingContactAt = float.NegativeInfinity;
				mergeRestSince = float.NegativeInfinity;
				NetworkPoseSnap.SnapIfPresent(base.gameObject);
				RecaptureResetPoseAtCurrentWorldPose();
				ApplyAppearance();
			}
		}

		internal void PrepareBundleServer(HayStrandPose representative, IReadOnlyList<int> logicalIndices, Vector3 worldPosition, Quaternion worldRotation, HayRarity rarity, bool rendererCompensated, float cubeEdge = 0f, HaystackDirector source = null, bool looseHandful = false)
		{
			PrepareSource(source);
			if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer || logicalIndices == null || logicalIndices.Count < ((cubeEdge > 0f) ? 1 : 2))
			{
				return;
			}
			preparedLogicalStrandIndex = representative.LogicalIndex;
			preparedHayRarity = (((int)rarity >= 0 && (int)rarity <= 3) ? rarity : HayRarity.Common);
			preparedPackedColor = PackColor(representative.Color);
			preparedIsNeedle = false;
			preparedToolCubeEdge = NormalizeToolCubeEdge(cubeEdge);
			preparedToolHandful = looseHandful;
			toolUnloadLandingEffectPending = false;
			usesRendererCompensation = rendererCompensated;
			ContentsChangedServer();
			bundledLogicalStrandIndices.Clear();
			HashSet<int> bundleUniqueScratch = BundleUniqueScratch;
			bundleUniqueScratch.Clear();
			for (int i = 0; i < logicalIndices.Count; i++)
			{
				int num = logicalIndices[i];
				if (num >= 0 && bundleUniqueScratch.Add(num))
				{
					bundledLogicalStrandIndices.Add(num);
				}
			}
			if (bundleUniqueScratch.Add(representative.LogicalIndex))
			{
				bundledLogicalStrandIndices.Insert(0, representative.LogicalIndex);
			}
			preparedBundledPieceCount = (ushort)Mathf.Clamp(bundledLogicalStrandIndices.Count, 1, 65535);
			LastHandlerClientIdServer = ulong.MaxValue;
			RodeConveyorServer = (FromPitchforkServer = (FromWheelbarrowServer = false));
			ToolDropGraceUntilServer = 0.0;
			looseWorldSinceServer = double.PositiveInfinity;
			if (base.IsSpawned)
			{
				looseCleanupEndsAt.Value = 0.0;
			}
			if (base.IsSpawned)
			{
				logicalStrandIndex.Value = preparedLogicalStrandIndex;
				packedColor.Value = preparedPackedColor;
				isNeedle.Value = false;
				hayRarity.Value = preparedHayRarity;
				bundledPieceCount.Value = preparedBundledPieceCount;
				toolCubeEdge.Value = preparedToolCubeEdge;
				toolHandful.Value = preparedToolHandful;
			}
			base.transform.localScale = Vector3.one;
			base.transform.SetPositionAndRotation(worldPosition, worldRotation);
			ConfigureGroupedPhysics();
			minimalPhysicsSettled = false;
			minimalPhysicsSettledAt = float.NegativeInfinity;
			settleCandidateStartedAt = float.NegativeInfinity;
			lastSupportingContactAt = float.NegativeInfinity;
			mergeRestSince = float.NegativeInfinity;
			NetworkPoseSnap.SnapIfPresent(base.gameObject);
			RecaptureResetPoseAtCurrentWorldPose();
			ApplyAppearance();
		}

		internal bool ContainsLogicalStrandServer(int logical)
		{
			if (bundledLogicalStrandIndices.Count <= 0)
			{
				return LogicalStrandIndex == logical;
			}
			return bundledLogicalStrandIndices.Contains(logical);
		}

		internal bool ContainsMatchingLogicalStrandServer(Predicate<int> matches)
		{
			if (bundledLogicalStrandIndices.Count <= 0)
			{
				if (LogicalStrandIndex >= 0)
				{
					return matches(LogicalStrandIndex);
				}
				return false;
			}
			return bundledLogicalStrandIndices.Exists(matches);
		}

		internal void CopyLogicalStrandIndicesServer(List<int> destination)
		{
			if (destination != null)
			{
				destination.Clear();
				if (bundledLogicalStrandIndices.Count > 0)
				{
					destination.AddRange(bundledLogicalStrandIndices);
				}
				else if (LogicalStrandIndex >= 0)
				{
					destination.Add(LogicalStrandIndex);
				}
			}
		}

		internal bool ResizeToolCubeServer(float edge)
		{
			float num = NormalizeToolCubeEdge(edge);
			if (!base.IsServer || !base.IsSpawned || !IsHayChunk || num <= 0f)
			{
				return false;
			}
			preparedToolCubeEdge = num;
			toolCubeEdge.Value = num;
			ConfigureChunkPhysics();
			ApplyAppearance();
			return true;
		}

		internal static float NormalizeToolCubeEdge(float edge)
		{
			if (!float.IsFinite(edge) || !(edge > 0f))
			{
				return 0f;
			}
			return Mathf.Clamp(edge, 0.12f, 0.7f);
		}

		internal int AppendLogicalStrandsServer(IReadOnlyList<int> logicalIds, int maximumCount)
		{
			if (!base.IsServer || logicalIds == null || !IsHandful || IsNeedle || IsPackaged || ToolCubeEdge > 0f)
			{
				return 0;
			}
			if (bundledLogicalStrandIndices.Count == 0 && LogicalStrandIndex >= 0)
			{
				bundledLogicalStrandIndices.Add(LogicalStrandIndex);
			}
			int num = Mathf.Clamp(maximumCount, 1, 65535);
			int num2 = 0;
			for (int i = 0; i < logicalIds.Count; i++)
			{
				if (bundledLogicalStrandIndices.Count >= num)
				{
					break;
				}
				int num3 = logicalIds[i];
				if (num3 >= 0 && !bundledLogicalStrandIndices.Contains(num3) && (!(SourceDirector != null) || !SourceDirector.IsNeedleLogical(num3)))
				{
					bundledLogicalStrandIndices.Add(num3);
					num2++;
				}
			}
			if (num2 == 0)
			{
				return 0;
			}
			ContentsChangedServer();
			preparedBundledPieceCount = (ushort)bundledLogicalStrandIndices.Count;
			bundledPieceCount.Value = preparedBundledPieceCount;
			ApplyAppearance();
			return num2;
		}

		internal int TakeLogicalStrandsServer(List<int> destination, int maximumCount)
		{
			destination?.Clear();
			if (!base.IsServer || destination == null || maximumCount <= 0 || (!IsHandful && !IsHayChunk) || base.IsHeld || IsNeedle || IsPackaged || IsSecuredAsCargo || IsCarriedByBird)
			{
				return 0;
			}
			if (bundledLogicalStrandIndices.Count == 0 && LogicalStrandIndex >= 0)
			{
				bundledLogicalStrandIndices.Add(LogicalStrandIndex);
			}
			int num = Mathf.Min(maximumCount, bundledLogicalStrandIndices.Count - (IsHayChunk ? 1 : 2));
			if (num <= 0)
			{
				return 0;
			}
			int index = bundledLogicalStrandIndices.Count - num;
			destination.AddRange(bundledLogicalStrandIndices.GetRange(index, num));
			bundledLogicalStrandIndices.RemoveRange(index, num);
			ContentsChangedServer();
			preparedBundledPieceCount = (ushort)bundledLogicalStrandIndices.Count;
			bundledPieceCount.Value = preparedBundledPieceCount;
			ApplyAppearance();
			return num;
		}

		internal int ReturnTakenLogicalStrandsServer(IReadOnlyList<int> logicalIds)
		{
			if (!base.IsServer || logicalIds == null || logicalIds.Count == 0)
			{
				return 0;
			}
			if (bundledLogicalStrandIndices.Count == 0 && LogicalStrandIndex >= 0)
			{
				bundledLogicalStrandIndices.Add(LogicalStrandIndex);
			}
			int num = 0;
			foreach (int logicalId in logicalIds)
			{
				if (logicalId >= 0 && !bundledLogicalStrandIndices.Contains(logicalId))
				{
					bundledLogicalStrandIndices.Add(logicalId);
					num++;
				}
			}
			if (num == 0)
			{
				return 0;
			}
			ContentsChangedServer();
			preparedBundledPieceCount = (ushort)bundledLogicalStrandIndices.Count;
			bundledPieceCount.Value = preparedBundledPieceCount;
			ApplyAppearance();
			return num;
		}

		internal int ExtractLogicalStrandsServer(Predicate<int> match, List<int> extracted)
		{
			extracted?.Clear();
			if (!base.IsServer || extracted == null || match == null || IsNeedle || IsPackaged || bundledLogicalStrandIndices.Count < 2)
			{
				return 0;
			}
			int num = bundledLogicalStrandIndices.Count - 1;
			while (num >= 0 && bundledLogicalStrandIndices.Count - extracted.Count > 1)
			{
				if (match(bundledLogicalStrandIndices[num]))
				{
					extracted.Add(bundledLogicalStrandIndices[num]);
				}
				num--;
			}
			if (extracted.Count == 0)
			{
				return 0;
			}
			HashSet<int> hashSet = new HashSet<int>(extracted);
			bundledLogicalStrandIndices.RemoveAll(hashSet.Contains);
			ContentsChangedServer();
			preparedLogicalStrandIndex = bundledLogicalStrandIndices[0];
			logicalStrandIndex.Value = preparedLogicalStrandIndex;
			preparedBundledPieceCount = (ushort)bundledLogicalStrandIndices.Count;
			bundledPieceCount.Value = preparedBundledPieceCount;
			ApplyAppearance();
			return extracted.Count;
		}

		internal void ApplySingleStrandServer(HayStrandPose remaining)
		{
			if (base.IsServer && BundlePieceCount == 1)
			{
				preparedToolHandful = false;
				toolHandful.Value = false;
				preparedPackedColor = PackColor(remaining.Color);
				packedColor.Value = preparedPackedColor;
				looseHayWorldRootScale = new Vector3(remaining.Width * 2f, remaining.Width * 2f, remaining.Length);
				if (!IsMeshPiece && ToolCubeEdge <= 0f && !base.IsHeld)
				{
					base.transform.localScale = looseHayWorldRootScale;
				}
				ApplyAppearance();
			}
		}

		internal void RemovePaidLogicalStrandServer(int paidLogical, HayStrandPose remaining)
		{
			if (base.IsServer && bundledLogicalStrandIndices.Count >= 2 && bundledLogicalStrandIndices.Remove(paidLogical))
			{
				ContentsChangedServer();
				preparedLogicalStrandIndex = bundledLogicalStrandIndices[0];
				preparedBundledPieceCount = (ushort)bundledLogicalStrandIndices.Count;
				preparedPackedColor = PackColor(remaining.Color);
				looseHayWorldRootScale = new Vector3(remaining.Width * 2f, remaining.Width * 2f, remaining.Length);
				logicalStrandIndex.Value = preparedLogicalStrandIndex;
				packedColor.Value = preparedPackedColor;
				bundledPieceCount.Value = preparedBundledPieceCount;
				if (preparedBundledPieceCount == 1)
				{
					preparedToolHandful = false;
					toolHandful.Value = false;
				}
				if (preparedBundledPieceCount == 1 && !IsMeshPiece && ToolCubeEdge <= 0f)
				{
					base.transform.localScale = looseHayWorldRootScale;
				}
				ApplyAppearance();
			}
		}

		public override bool TryPrimaryUseOwner(HandheldItemController holder)
		{
			return false;
		}

		internal bool TryPickupWithHandServer(HandheldItemController holder, HandSide hand, out string rejection)
		{
			ConfigurePickupHandRuntime(hand);
			return TryPickupServer(holder, hand, out rejection);
		}

		internal bool TryPickupDirectlyFromDomeServer(HandheldItemController holder, HandSide hand, out string rejection)
		{
			attachingDirectlyFromDome = true;
			try
			{
				return TryPickupWithHandServer(holder, hand, out rejection);
			}
			finally
			{
				attachingDirectlyFromDome = false;
			}
		}

		protected override bool CanPickupServer(HandheldItemController holder, HandSide hand, out string rejection)
		{
			rejection = string.Empty;
			if (holder != null)
			{
				HaystackDirector sourceDirector = SourceDirector;
				if ((object)sourceDirector != null && sourceDirector.IsCompetitive && IsNeedle && !SourceDirector.AcceptsCompetitivePlayer(holder.OwnerClientId))
				{
					return false;
				}
			}
			if (UsesNeedleInventory)
			{
				return false;
			}
			if ((IsPlainHayBale && !UsesChargedThrowInput) || IsFallenChunk)
			{
				return false;
			}
			if (IsCarriedByBird)
			{
				return false;
			}
			if (!attachingDirectlyFromDome && holder != null && IsRegrabBlockedFor(holder.OwnerClientId))
			{
				return false;
			}
			if (!attachingDirectlyFromDome && InitialLandingBlocksHandPickup(awaitingFirstLanding.Value, IsNeedle, minimalPhysicsSettled, pickupBody != null && pickupBody.IsSleeping()))
			{
				return false;
			}
			if (awaitingFirstLanding.Value)
			{
				awaitingFirstLanding.Value = false;
			}
			return base.CanPickupServer(holder, hand, out rejection);
		}

		protected override void OnReleasedServer(HandheldItemController holder, bool forced)
		{
			if (!forced && base.IsHeld && holder != null)
			{
				SourceDirector?.PlayDuckReleaseSfxServer(this);
			}
			if (IsHayBale)
			{
				base.transform.localScale = Vector3.one;
				NetworkPoseSnap.SnapIfPresent(base.gameObject);
			}
			else if (IsLooseHayPiece)
			{
				RestoreLooseHayWorldRootScale();
			}
			worldDropLandingEffectPending = true;
			base.OnReleasedServer(holder, forced);
			if (holder != null && IsHandful && !IsToolHandful && ToolCubeEdge <= 0f)
			{
				SourceDirector?.SeparateRareFromDroppedHandfulServer(this);
			}
			if (IsLooseHayPiece)
			{
				looseCleanupEndsAt.Value = 0.0;
				looseWorldSinceServer = ServerTimeNow;
			}
			ConfigurePickupHandRuntime(HandSide.Right);
			WakeForToolServer(Vector3.zero, Vector3.zero);
			SourceDirector?.NotifyPromotedHayPoseChangedServer(base.transform.position);
		}

		protected override void OnPickedUpServer(HandheldItemController holder, HandSide hand)
		{
			shoulderLiftStarted = Time.unscaledTime;
			if (holder != null && CompetitiveRace.Active != null)
			{
				CompetitiveRace.Active.ForClient(holder.OwnerClientId)?.AdoptCompetitiveHay(this);
			}
			awaitingFirstLanding.Value = false;
			worldDropLandingEffectPending = false;
			ClearFallenChunkShapeServer();
			CancelStagedBalePhysicsServer(keepKinematic: true);
			PauseLooseCleanupServer();
			ClearSecuredCargoStateServer();
			base.OnPickedUpServer(holder, hand);
			if (holder != null)
			{
				LastHandlerClientIdServer = holder.OwnerClientId;
				if (IsRare)
				{
					NeedleRunFunStats.RecordRareFound(holder.OwnerClientId, LogicalStrandIndex, Rarity);
				}
			}
			if (IsLooseHayPiece)
			{
				CacheLooseHayWorldRootScale();
				base.transform.localScale = Vector3.one;
				NetworkPoseSnap.SnapIfPresent(base.gameObject);
			}
			if (IsNeedle && holder != null)
			{
				SourceDirector?.NotifyNeedlePossessedServer(holder.OwnerClientId);
			}
		}

		protected override void OnServerFixedUpdate()
		{
			base.OnServerFixedUpdate();
			if (detectorHeld && (base.IsHeld || SourceDirector == null || !SourceDirector.IsDetectorCaught(base.NetworkObjectId)))
			{
				detectorHeld = false;
			}
			if (base.IsServer && !base.IsHeld && pickupBody != null && pickupBody.position.y < -20f)
			{
				RecoverBelowWorldServer();
			}
			if (base.IsServer && !base.IsHeld && !(pickupBody == null) && !securedAsCargo && !detectorHeld && !shredderIntake.Value && !ConveyorRider.IsRiding(pickupBody))
			{
				if (IsBalePhysicsStaged)
				{
					TickStagedBaleMoveServer();
				}
				else
				{
					TickWorldRestingPhysics(Time.time, Time.fixedDeltaTime);
				}
			}
		}

		internal void TickWorldRestingPhysics(float now, float deltaTime)
		{
			if (minimalPhysicsSettled || IsHayBale)
			{
				if (pickupBody.isKinematic)
				{
					pickupBody.detectCollisions = true;
					pickupBody.useGravity = true;
					pickupBody.isKinematic = false;
					pickupBody.WakeUp();
				}
			}
			else if (pickupBody.isKinematic)
			{
				return;
			}
			bool flag = now - lastDomeSlideContactAt <= deltaTime * 1.5f && now - lastSupportingContactAt > deltaTime * 1.5f && !IsHayBale && !IsNeedle;
			if (flag)
			{
				AccelerateDownDome(pickupBody, domeSlideNormal, deltaTime);
			}
			bool num = pickupBody.IsSleeping() || now - lastSupportingContactAt <= 0.16f;
			bool flag2 = pickupBody.linearVelocity.sqrMagnitude <= 0.0196f && pickupBody.angularVelocity.sqrMagnitude <= 0.3025f;
			if ((!num || !flag2) | flag)
			{
				settleCandidateStartedAt = float.NegativeInfinity;
				minimalPhysicsSettled = false;
				minimalPhysicsSettledAt = float.NegativeInfinity;
				return;
			}
			if (awaitingFirstLanding.Value)
			{
				awaitingFirstLanding.Value = false;
			}
			if (minimalPhysicsSettled)
			{
				return;
			}
			if (!float.IsFinite(settleCandidateStartedAt))
			{
				settleCandidateStartedAt = now;
			}
			else if (!(now - settleCandidateStartedAt < 0.12f))
			{
				TryPlayToolUnloadLandingEffectServer();
				if (IsHayBale)
				{
					minimalPhysicsSettled = true;
					minimalPhysicsSettledAt = now;
					settleCandidateStartedAt = float.NegativeInfinity;
					return;
				}
				pickupBody.linearVelocity = Vector3.zero;
				pickupBody.angularVelocity = Vector3.zero;
				pickupBody.useGravity = true;
				pickupBody.Sleep();
				minimalPhysicsSettled = true;
				minimalPhysicsSettledAt = now;
				settleCandidateStartedAt = float.NegativeInfinity;
				SourceDirector?.NotifyPromotedHayPoseChangedServer(base.transform.position);
			}
		}

		private void OnCollisionStay(Collision collision)
		{
			RecordLandingContactServer(collision);
		}

		private void OnCollisionEnter(Collision collision)
		{
			RecordLandingContactServer(collision);
		}

		private void RecordLandingContactServer(Collision collision)
		{
			if (!base.IsServer || base.IsHeld || collision == null)
			{
				return;
			}
			if (FullGameFeatures.Enabled && collision.collider != null)
			{
				SourceDirector?.QueueTouchingHayMergeServer(this, collision.collider.GetComponentInParent<HayPiecePickup>());
			}
			bool flag = collision.collider.GetComponentInParent<HayExcavationCollider>() != null;
			for (int i = 0; i < collision.contactCount; i++)
			{
				ContactPoint contact = collision.GetContact(i);
				if (flag && contact.normal.y >= -0.05f && contact.normal.y < 0.85f)
				{
					lastDomeSlideContactAt = Time.time;
					domeSlideNormal = contact.normal;
				}
				else if (!(contact.normal.y <= 0.65f))
				{
					awaitingFirstLanding.Value = false;
					lastSupportingContactAt = Time.time;
					landingContactPoint = contact.point;
					landingContactNormal = contact.normal;
					landingImpactSpeed = Mathf.Max(landingImpactSpeed, Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal)));
				}
			}
		}

		internal static void AccelerateDownDome(Rigidbody body, Vector3 normal, float deltaTime)
		{
			if (body == null || body.isKinematic || deltaTime <= 0f)
			{
				return;
			}
			Vector3 vector = Vector3.ProjectOnPlane(Vector3.down, normal);
			if (!(vector.sqrMagnitude < 0.01f))
			{
				vector.Normalize();
				float num = Vector3.Dot(body.linearVelocity, vector);
				float num2 = Mathf.Clamp(6f - num, 0f, 36f * deltaTime);
				if (num2 > 0f)
				{
					body.AddForce(vector * num2, ForceMode.VelocityChange);
				}
			}
		}

		internal void PrepareToolUnloadLandingEffectServer()
		{
			if (base.IsServer)
			{
				toolUnloadLandingEffectPending = true;
				worldDropLandingEffectPending = false;
			}
		}

		private void TryPlayToolUnloadLandingEffectServer()
		{
			if (base.IsSpawned && base.IsServer && (toolUnloadLandingEffectPending || worldDropLandingEffectPending) && !(landingContactNormal.sqrMagnitude < 0.5f))
			{
				toolUnloadLandingEffectPending = false;
				worldDropLandingEffectPending = false;
				PlayToolUnloadLandingEffectRpc(landingContactPoint, landingContactNormal, Mathf.Clamp01(0.28f + landingImpactSpeed * 0.12f));
			}
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
		private void PlayToolUnloadLandingEffectRpc(Vector3 point, Vector3 normal, float strength01)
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
				FastBufferWriter bufferWriter = __beginSendRpc(1101375437u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in point);
				bufferWriter.WriteValueSafe(in normal);
				bufferWriter.WriteValueSafe(in strength01, default(FastBufferWriter.ForPrimitives));
				__endSendRpc(ref bufferWriter, 1101375437u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				GameplayVfxRouter.Play(GameplayVfxEvent.ContactPuff, point + normal * 0.025f, normal, strength01);
			}
		}

		internal void WakeForToolServer(Vector3 linearVelocity, Vector3 angularVelocity)
		{
			if (base.IsServer && !(pickupBody == null))
			{
				landingContactNormal = Vector3.zero;
				landingImpactSpeed = 0f;
				CancelStagedBalePhysicsServer(keepKinematic: true);
				minimalPhysicsSettled = false;
				minimalPhysicsSettledAt = float.NegativeInfinity;
				settleCandidateStartedAt = float.NegativeInfinity;
				lastSupportingContactAt = float.NegativeInfinity;
				pickupBody.detectCollisions = true;
				pickupBody.isKinematic = false;
				pickupBody.useGravity = true;
				pickupBody.linearVelocity = linearVelocity;
				pickupBody.angularVelocity = angularVelocity;
				pickupBody.WakeUp();
			}
		}

		internal void FollowMagnetServer(Vector3 worldPoint, Quaternion worldRotation)
		{
			if (base.IsServer && !(pickupBody == null))
			{
				PauseLooseCleanupServer();
				minimalPhysicsSettled = false;
				minimalPhysicsSettledAt = float.NegativeInfinity;
				settleCandidateStartedAt = float.NegativeInfinity;
				pickupBody.linearVelocity = Vector3.zero;
				pickupBody.angularVelocity = Vector3.zero;
				pickupBody.useGravity = false;
				pickupBody.detectCollisions = false;
				pickupBody.isKinematic = true;
				pickupBody.position = worldPoint;
				pickupBody.rotation = worldRotation;
				base.transform.SetPositionAndRotation(worldPoint, worldRotation);
				NetworkPoseSnap.SnapIfPresent(base.gameObject);
			}
		}

		private void RecoverBelowWorldServer()
		{
			Vector3 position = pickupBody.position;
			Vector3 vector = ((SourceDirector != null) ? SourceDirector.DomeCenterWorld : Vector3.zero);
			bool flag = false;
			RaycastHit[] array = Physics.RaycastAll(new Vector3(position.x, 500f, position.z), Vector3.down, 1000f, -1, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < array.Length; i++)
			{
				RaycastHit raycastHit = array[i];
				if (raycastHit.collider is TerrainCollider && (!flag || raycastHit.point.y > vector.y))
				{
					vector = raycastHit.point;
					flag = true;
				}
			}
			if (!flag && SourceDirector != null)
			{
				Vector3 vector2 = Vector3.ProjectOnPlane(position - vector, Vector3.up);
				if (vector2.sqrMagnitude < 0.01f)
				{
					vector2 = Vector3.forward;
				}
				vector += vector2.normalized * (SourceDirector.DomeRadius + 1.5f);
				array = Physics.RaycastAll(vector + Vector3.up * 500f, Vector3.down, 1000f, -1, QueryTriggerInteraction.Ignore);
				for (int i = 0; i < array.Length; i++)
				{
					RaycastHit raycastHit2 = array[i];
					if (raycastHit2.collider is TerrainCollider)
					{
						vector = raycastHit2.point;
						break;
					}
				}
			}
			vector += Vector3.up * 0.6f;
			if (!pickupBody.isKinematic)
			{
				pickupBody.linearVelocity = Vector3.zero;
				pickupBody.angularVelocity = Vector3.zero;
			}
			pickupBody.position = vector;
			base.transform.position = vector;
			minimalPhysicsSettled = false;
			NetworkPoseSnap.SnapIfPresent(base.gameObject);
		}

		internal void HoldForDetectorServer(Vector3 worldPoint, Quaternion worldRotation)
		{
			if (base.IsServer && !(pickupBody == null))
			{
				detectorHeld = true;
				awaitingFirstLanding.Value = false;
				CancelStagedBalePhysicsServer(keepKinematic: true);
				PauseLooseCleanupServer();
				minimalPhysicsSettled = false;
				minimalPhysicsSettledAt = float.NegativeInfinity;
				settleCandidateStartedAt = float.NegativeInfinity;
				if (!pickupBody.isKinematic)
				{
					pickupBody.linearVelocity = Vector3.zero;
					pickupBody.angularVelocity = Vector3.zero;
				}
				pickupBody.useGravity = false;
				pickupBody.isKinematic = true;
				pickupBody.position = worldPoint;
				pickupBody.rotation = worldRotation;
				base.transform.SetPositionAndRotation(worldPoint, worldRotation);
			}
		}

		internal void ReleaseFromMagnetServer(Vector3 releaseVelocity)
		{
			if (base.IsServer && !(pickupBody == null))
			{
				detectorHeld = false;
				ClearSecuredCargoStateServer();
				pickupBody.detectCollisions = true;
				WakeForToolServer(releaseVelocity, Vector3.zero);
				RestartLooseCleanupLifetimeServer();
			}
		}

		internal void SecureAsWheelbarrowCargoServer(Vector3 worldPoint, Quaternion worldRotation, HayWheelbarrowVehicle carrier = null)
		{
			if (!base.IsServer || pickupBody == null)
			{
				return;
			}
			ulong num = ((carrier != null) ? carrier.NetworkObjectId : ulong.MaxValue);
			bool flag = !securedAsCargo || networkWheelbarrowCarrier.Value != num;
			if (carrier != null)
			{
				Vector3 vector = carrier.transform.InverseTransformPoint(worldPoint);
				Quaternion quaternion = Quaternion.Inverse(carrier.transform.rotation) * worldRotation;
				if (flag || Vector3.Distance(networkCargoOffset.Value, vector) > 0.03f)
				{
					networkCargoOffset.Value = vector;
				}
				if (flag || Quaternion.Angle(networkCargoRotation.Value, quaternion) > 1f)
				{
					networkCargoRotation.Value = quaternion;
				}
			}
			if (networkWheelbarrowCarrier.Value != num)
			{
				networkWheelbarrowCarrier.Value = num;
			}
			CancelStagedBalePhysicsServer(keepKinematic: true);
			PauseLooseCleanupServer();
			SetCargoCollisionPresentation(secured: true);
			minimalPhysicsSettled = false;
			minimalPhysicsSettledAt = float.NegativeInfinity;
			settleCandidateStartedAt = float.NegativeInfinity;
			if (!pickupBody.isKinematic)
			{
				pickupBody.linearVelocity = Vector3.zero;
				pickupBody.angularVelocity = Vector3.zero;
			}
			pickupBody.useGravity = false;
			pickupBody.isKinematic = true;
			pickupBody.detectCollisions = true;
			pickupBody.position = worldPoint;
			pickupBody.rotation = worldRotation;
			base.transform.SetPositionAndRotation(worldPoint, worldRotation);
			if (flag)
			{
				NetworkPoseSnap.SnapIfPresent(base.gameObject);
			}
		}

		private void HandleWheelbarrowCarrierChanged(ulong previous, ulong current)
		{
			SetCargoCollisionPresentation(current != ulong.MaxValue);
			ApplyAppearance();
			if (!base.IsServer && current != ulong.MaxValue)
			{
				WheelbarrowCargoFollower obj = GetComponent<WheelbarrowCargoFollower>() ?? base.gameObject.AddComponent<WheelbarrowCargoFollower>();
				obj.Pickup = this;
				obj.enabled = true;
			}
		}

		internal bool FollowWheelbarrowCargoLocal()
		{
			if (!base.IsSpawned || base.IsServer || !IsSecuredInWheelbarrow)
			{
				return false;
			}
			if (base.NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(networkWheelbarrowCarrier.Value, out var value))
			{
				base.transform.SetPositionAndRotation(value.transform.TransformPoint(networkCargoOffset.Value), value.transform.rotation * networkCargoRotation.Value);
			}
			return true;
		}

		private void SetCargoCollisionPresentation(bool secured)
		{
			if (secured && !securedAsCargo)
			{
				securedCargoColliders.Clear();
				securedCargoTriggerStates.Clear();
				Collider[] componentsInChildren = GetComponentsInChildren<Collider>(includeInactive: true);
				foreach (Collider collider in componentsInChildren)
				{
					if (!(collider == null) && collider.enabled)
					{
						securedCargoColliders.Add(collider);
						securedCargoTriggerStates.Add(collider.isTrigger);
						collider.isTrigger = true;
					}
				}
				securedAsCargo = true;
			}
			else
			{
				if (secured || !securedAsCargo)
				{
					return;
				}
				int num = Mathf.Min(securedCargoColliders.Count, securedCargoTriggerStates.Count);
				for (int j = 0; j < num; j++)
				{
					if (securedCargoColliders[j] != null)
					{
						securedCargoColliders[j].isTrigger = securedCargoTriggerStates[j];
					}
				}
				securedCargoColliders.Clear();
				securedCargoTriggerStates.Clear();
				securedAsCargo = false;
			}
		}

		private void ClearSecuredCargoStateServer()
		{
			networkWheelbarrowCarrier.Value = ulong.MaxValue;
			SetCargoCollisionPresentation(secured: false);
		}

		internal void BeginShredderIntakeServer()
		{
			if (base.IsServer)
			{
				shredderIntake.Value = true;
				CancelStagedBalePhysicsServer(keepKinematic: true);
				PauseLooseCleanupServer();
				if (pickupBody == null)
				{
					pickupBody = GetComponent<Rigidbody>();
				}
				if (pickupBody != null)
				{
					pickupBody.linearVelocity = Vector3.zero;
					pickupBody.angularVelocity = Vector3.zero;
					pickupBody.useGravity = false;
					pickupBody.detectCollisions = false;
					pickupBody.isKinematic = true;
				}
				Collider[] componentsInChildren = GetComponentsInChildren<Collider>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].enabled = false;
				}
			}
		}

		internal void MoveThroughShredderServer(Vector3 worldPoint, Quaternion worldRotation)
		{
			if (base.IsServer)
			{
				if (pickupBody == null)
				{
					pickupBody = GetComponent<Rigidbody>();
				}
				if (pickupBody != null)
				{
					pickupBody.position = worldPoint;
					pickupBody.rotation = worldRotation;
				}
				base.transform.SetPositionAndRotation(worldPoint, worldRotation);
			}
		}

		protected override void AdjustWorldDropPoseServer(HandheldItemController holder)
		{
			if (holder != null)
			{
				PhysicsPlayerController component = holder.GetComponent<PhysicsPlayerController>();
				if (component != null && component.Body != null)
				{
					Vector3 vector = Vector3.ProjectOnPlane(component.ServerViewRotation * Vector3.forward, Vector3.up);
					if (vector.sqrMagnitude < 0.001f)
					{
						vector = component.transform.forward;
					}
					vector.Normalize();
					SetServerPose(component.Body.position + vector * 0.92f + Vector3.up * 1.05f, base.transform.rotation, dynamic: false);
				}
			}
			base.AdjustWorldDropPoseServer(holder);
		}

		public override string GetContextPromptOwner(HandheldItemController holder)
		{
			if (!base.IsHeld)
			{
				return string.Empty;
			}
			string text = ((base.HoldingHand == HandSide.Right) ? "RIGHT CLICK" : "LEFT CLICK");
			if (SourceDirector != null && SourceDirector.TryGetHandTopUpPromptOwner(this, holder, out var action))
			{
				if (!(action == "Collect"))
				{
					return text + "  " + action;
				}
				return "HOLD " + text + "  " + action;
			}
			return text + "  Drop";
		}

		private void HandleIdentityChanged(int _, int __)
		{
			ResetRareRevealCue();
			ApplyAppearance();
		}

		private void HandleColorChanged(uint _, uint __)
		{
			ApplyAppearance();
		}

		private void HandleNeedleChanged(bool _, bool __)
		{
			ApplyAppearance();
		}

		private void HandleRarityChanged(HayRarity _, HayRarity __)
		{
			ResetRareRevealCue();
			ApplyAppearance();
		}

		private void HandleBundleCountChanged(ushort _, ushort __)
		{
			ApplyAppearance();
		}

		private void HandleToolCubeChanged(float _, float __)
		{
			ApplyAppearance();
		}

		private void HandleToolHandfulChanged(bool _, bool __)
		{
			ApplyAppearance();
		}

		private void HandleBalePhysicsStagedChanged(bool _, bool staged)
		{
			ApplyStagedBaleCollisionState(staged);
		}

		internal void BeginStagedBalePhysicsServer(Vector3 targetPosition, Quaternion targetRotation, bool hasClearTarget)
		{
			if (base.IsServer && IsHayBale)
			{
				stagedBaleMoveStart = base.transform.position;
				stagedBaleRotationStart = base.transform.rotation;
				stagedBaleMoveTarget = targetPosition;
				stagedBaleRotationTarget = targetRotation;
				stagedBaleMoveStartedAt = Time.time;
				stagedBaleHasClearTarget = hasClearTarget;
				stagedBaleClearConfirmations = 0;
				balePhysicsStaged.Value = true;
				ApplyStagedBaleCollisionState(staged: true);
				if (pickupBody == null)
				{
					pickupBody = GetComponent<Rigidbody>();
				}
				if (!(pickupBody == null))
				{
					pickupBody.linearVelocity = Vector3.zero;
					pickupBody.angularVelocity = Vector3.zero;
					pickupBody.useGravity = false;
					pickupBody.detectCollisions = true;
					pickupBody.isKinematic = true;
				}
			}
		}

		internal void SetStagedBaleClearTargetServer(Vector3 targetPosition, Quaternion targetRotation)
		{
			if (base.IsServer && IsBalePhysicsStaged)
			{
				stagedBaleMoveStart = base.transform.position;
				stagedBaleRotationStart = base.transform.rotation;
				stagedBaleMoveTarget = targetPosition;
				stagedBaleRotationTarget = targetRotation;
				stagedBaleMoveStartedAt = Time.time;
				stagedBaleHasClearTarget = true;
				stagedBaleClearConfirmations = 0;
			}
		}

		internal void ConfirmStagedBaleClearServer(bool remainsClear)
		{
			if (!base.IsServer || !IsBalePhysicsStaged)
			{
				return;
			}
			if (!remainsClear || !HasFinishedStagedBaleMove)
			{
				stagedBaleClearConfirmations = 0;
				return;
			}
			stagedBaleClearConfirmations++;
			if (stagedBaleClearConfirmations >= 2)
			{
				CancelStagedBalePhysicsServer(keepKinematic: false);
			}
		}

		private void TickStagedBaleMoveServer()
		{
			if (!base.IsServer || !IsBalePhysicsStaged || pickupBody == null)
			{
				return;
			}
			pickupBody.linearVelocity = Vector3.zero;
			pickupBody.angularVelocity = Vector3.zero;
			pickupBody.useGravity = false;
			if (!pickupBody.isKinematic)
			{
				pickupBody.isKinematic = true;
			}
			if (stagedBaleHasClearTarget)
			{
				float num = Mathf.Max(0f, Time.time - stagedBaleMoveStartedAt);
				float num2 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(num / 0.3f));
				Vector3 position = Vector3.LerpUnclamped(stagedBaleMoveStart, stagedBaleMoveTarget, num2);
				Quaternion rotation = Quaternion.SlerpUnclamped(stagedBaleRotationStart, stagedBaleRotationTarget, num2);
				pickupBody.MovePosition(position);
				pickupBody.MoveRotation(rotation);
				base.transform.SetPositionAndRotation(position, rotation);
				if (!(num2 < 1f))
				{
					pickupBody.position = stagedBaleMoveTarget;
					pickupBody.rotation = stagedBaleRotationTarget;
					base.transform.SetPositionAndRotation(stagedBaleMoveTarget, stagedBaleRotationTarget);
				}
			}
		}

		private void CancelStagedBalePhysicsServer(bool keepKinematic)
		{
			if (!base.IsServer || !balePhysicsStaged.Value)
			{
				return;
			}
			balePhysicsStaged.Value = false;
			stagedBaleHasClearTarget = false;
			stagedBaleClearConfirmations = 0;
			ApplyStagedBaleCollisionState(staged: false);
			if (pickupBody == null)
			{
				pickupBody = GetComponent<Rigidbody>();
			}
			if (!(pickupBody == null))
			{
				pickupBody.linearVelocity = Vector3.zero;
				pickupBody.angularVelocity = Vector3.zero;
				pickupBody.detectCollisions = true;
				pickupBody.isKinematic = keepKinematic;
				pickupBody.useGravity = !keepKinematic;
				if (!keepKinematic)
				{
					pickupBody.WakeUp();
				}
			}
		}

		private void ApplyStagedBaleCollisionState(bool staged)
		{
			if (!staged)
			{
				RestoreStagedBaleColliderStates();
			}
			else
			{
				if (stagedBaleColliders.Count > 0)
				{
					return;
				}
				Collider[] componentsInChildren = GetComponentsInChildren<Collider>(includeInactive: true);
				foreach (Collider collider in componentsInChildren)
				{
					if (!(collider == null) && collider.enabled)
					{
						stagedBaleColliders.Add(collider);
						stagedBaleTriggerStates.Add(collider.isTrigger);
						collider.isTrigger = true;
					}
				}
			}
		}

		private void RestoreStagedBaleColliderStates()
		{
			int num = Mathf.Min(stagedBaleColliders.Count, stagedBaleTriggerStates.Count);
			for (int i = 0; i < num; i++)
			{
				Collider collider = stagedBaleColliders[i];
				if (collider != null)
				{
					collider.isTrigger = stagedBaleTriggerStates[i];
				}
			}
			stagedBaleColliders.Clear();
			stagedBaleTriggerStates.Clear();
		}

		private void ApplyDuckAppearance()
		{
			if (visualRenderer != null)
			{
				visualRenderer.gameObject.SetActive(value: false);
			}
			if (baleVisual != null)
			{
				baleVisual.SetActive(value: false);
			}
			if (chunkVisual != null)
			{
				chunkVisual.SetActive(value: false);
			}
			if (handfulVisual != null)
			{
				handfulVisual.SetActive(value: false);
			}
			base.transform.localScale = Vector3.one;
			int logical = (base.IsSpawned ? LogicalStrandIndex : preparedLogicalStrandIndex);
			SearchPileMode activeMode = SearchPileModes.ActiveMode;
			float num = SearchPileModes.PieceLength(activeMode, IsNeedle, 0.5f);
			if (SourceDirector != null && SourceDirector.TryGetPilePiecePose(logical, out var pose))
			{
				num = pose.Length;
			}
			int num2 = Mathf.Clamp(BundlePieceCount, 1, 8);
			if (duckVisualRoot == null || duckVisualCount != num2 || visualPileMode != activeMode || visualIsGoal != IsNeedle)
			{
				if (duckVisualRoot != null)
				{
					UnityEngine.Object.Destroy(duckVisualRoot);
				}
				duckVisualRoot = new GameObject("Search piece cargo");
				duckVisualRoot.transform.SetParent(base.transform, worldPositionStays: false);
				duckVisualCount = num2;
				visualPileMode = activeMode;
				visualIsGoal = IsNeedle;
				for (int i = 0; i < num2; i++)
				{
					GameObject gameObject = SearchPileVisuals.CreateModel(activeMode, IsNeedle);
					if (!(gameObject == null))
					{
						gameObject.transform.SetParent(duckVisualRoot.transform, worldPositionStays: false);
						float num3 = ((num2 == 1) ? num : Mathf.Min(num, 0.36f));
						gameObject.transform.localScale = Vector3.one * num3;
						gameObject.transform.localPosition = ((num2 == 1) ? (Vector3.back * num * 0.5f) : new Vector3(((float)(i & 1) - 0.5f) * 0.29f, (float)(i / 4) * 0.22f, ((float)(i / 2 % 2) - 0.5f) * 0.3f - num3 * 0.5f));
					}
				}
			}
			duckVisualRoot.SetActive(value: true);
			duckVisualRoot.transform.localScale = Vector3.one;
			if (num2 == 1 && duckVisualRoot.transform.childCount > 0)
			{
				Transform child = duckVisualRoot.transform.GetChild(0);
				child.localScale = Vector3.one * num;
				child.localPosition = Vector3.back * num * 0.5f;
			}
			MeshRenderer[] componentsInChildren = duckVisualRoot.GetComponentsInChildren<MeshRenderer>();
			foreach (MeshRenderer obj in componentsInChildren)
			{
				obj.shadowCastingMode = ShadowCastingMode.On;
				obj.receiveShadows = true;
				if (appearanceBlock == null)
				{
					appearanceBlock = new MaterialPropertyBlock();
				}
				appearanceBlock.Clear();
				appearanceBlock.SetFloat("_Goose", IsNeedle ? 1 : 0);
				appearanceBlock.SetFloat("_Rarity", (int)((!IsNeedle) ? Rarity : HayRarity.Common));
				obj.SetPropertyBlock(appearanceBlock);
			}
			ConfigureSinglePiecePhysics();
			if (TryGetComponent<BoxCollider>(out var component))
			{
				Bounds bounds = SearchPileVisuals.MeshFor(activeMode, IsNeedle).bounds;
				component.center = ((num2 == 1) ? ((bounds.center - Vector3.forward * 0.5f) * num) : new Vector3(0f, 0.16f, 0f));
				component.size = ((num2 == 1) ? Vector3.Max(bounds.size * num, Vector3.one * 0.025f) : new Vector3(0.65f, 0.56f, 0.68f));
			}
			if (pickupBody != null)
			{
				pickupBody.mass = Mathf.Clamp((float)BundlePieceCount * 0.08f, 0.08f, 8f);
				pickupBody.ResetCenterOfMass();
				pickupBody.ResetInertiaTensor();
			}
			RefreshDuckHeldPresentationRuntime();
		}

		private void RefreshDuckHeldPresentationRuntime()
		{
			if (!(duckVisualRoot == null))
			{
				HayHeldPresentationProfile duckHeldProfile = DuckHeldProfile;
				ConfigureHeldPresentationRuntime(duckVisualRoot.transform, HandSide.Right, duckHeldProfile.UsesLeftGrip, duckHeldProfile.OwnerPosition, duckHeldProfile.OwnerEuler, duckHeldProfile.OwnerRightGripLocalPosition, duckHeldProfile.OwnerLeftGripLocalPosition, Vector3.zero, duckHeldProfile.OwnerScale, duckHeldProfile.ObserverScale, Vector3.one, configuredHeldVisualScaleIsWorldSpace: false, duckHeldProfile.OwnerItemOffsetPosition, duckHeldProfile.OwnerItemOffsetEuler, duckHeldProfile.ObserverItemOffsetPosition, duckHeldProfile.ObserverItemOffsetEuler, duckHeldProfile.OwnerItemOffsetScale, duckHeldProfile.ObserverItemOffsetScale);
				ConfigureObserverHeldGripsRuntime(duckHeldProfile.ObserverRightGripLocalPosition, duckHeldProfile.ObserverLeftGripLocalPosition);
				ConfigureObserverHeldPoseRuntime(duckHeldProfile.ObserverPosition, duckHeldProfile.ObserverEuler, duckHeldProfile.ObserverItemOffsetPosition, duckHeldProfile.ObserverItemOffsetEuler, duckHeldProfile.ObserverItemOffsetScale);
			}
		}

		private void RefreshNeedleHeldPresentationRuntime()
		{
			if (!(visualRenderer == null))
			{
				HayHeldPresentationProfile hayHeldPresentationProfile = HayHeldPresentationProfiles.ForTool(HayTool.Needle);
				ConfigureHeldPresentationRuntime(visualRenderer.transform, HandSide.Right, hayHeldPresentationProfile.UsesLeftGrip, hayHeldPresentationProfile.OwnerPosition, hayHeldPresentationProfile.OwnerEuler, hayHeldPresentationProfile.OwnerRightGripLocalPosition, hayHeldPresentationProfile.OwnerLeftGripLocalPosition, Vector3.zero, hayHeldPresentationProfile.OwnerScale, hayHeldPresentationProfile.ObserverScale, HayStrandVisualResources.NeedleDecoyWorldScale, configuredHeldVisualScaleIsWorldSpace: true, hayHeldPresentationProfile.OwnerItemOffsetPosition, hayHeldPresentationProfile.OwnerItemOffsetEuler, hayHeldPresentationProfile.ObserverItemOffsetPosition, hayHeldPresentationProfile.ObserverItemOffsetEuler, hayHeldPresentationProfile.OwnerItemOffsetScale, hayHeldPresentationProfile.ObserverItemOffsetScale);
				ConfigureObserverHeldGripsRuntime(hayHeldPresentationProfile.ObserverRightGripLocalPosition, hayHeldPresentationProfile.ObserverLeftGripLocalPosition);
				ConfigureObserverHeldPoseRuntime(hayHeldPresentationProfile.ObserverPosition, hayHeldPresentationProfile.ObserverEuler, hayHeldPresentationProfile.ObserverItemOffsetPosition, hayHeldPresentationProfile.ObserverItemOffsetEuler, hayHeldPresentationProfile.ObserverItemOffsetScale);
			}
		}

		private void EnsureVisual()
		{
			Transform transform = base.transform.Find("Hay Piece Visual");
			if (transform != null)
			{
				visualFilter = transform.GetComponent<MeshFilter>();
				visualRenderer = transform.GetComponent<MeshRenderer>();
				ArmUnscaledStrawGuard();
				return;
			}
			GameObject gameObject = new GameObject("Hay Piece Visual");
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			visualFilter = gameObject.AddComponent<MeshFilter>();
			visualFilter.sharedMesh = HayStrandVisualResources.UnitStraw;
			visualRenderer = gameObject.AddComponent<MeshRenderer>();
			visualRenderer.sharedMaterial = HayStrandVisualResources.HayMaterial;
			visualRenderer.shadowCastingMode = ShadowCastingMode.On;
			visualRenderer.receiveShadows = true;
			ArmUnscaledStrawGuard();
			ApplyAppearance();
		}

		private void ArmUnscaledStrawGuard()
		{
			visualPendingFirstScale = true;
			if (visualRenderer != null)
			{
				visualRenderer.gameObject.SetActive(value: false);
			}
		}

		private void RevealVisualOnceScaled()
		{
			if (visualRenderer == null)
			{
				return;
			}
			bool flag = visualFilter != null && visualFilter.sharedMesh == HayStrandVisualResources.UnitStraw;
			if (flag)
			{
				Vector3 lossyScale = visualRenderer.transform.lossyScale;
				flag = Mathf.Max(Mathf.Abs(lossyScale.x), Mathf.Max(Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z))) >= 0.45f;
			}
			if (flag)
			{
				if (visualRenderer.gameObject.activeSelf)
				{
					visualRenderer.gameObject.SetActive(value: false);
				}
				visualPendingFirstScale = true;
			}
			else if (visualPendingFirstScale)
			{
				visualPendingFirstScale = false;
				ApplyAppearance();
			}
		}

		private void ApplyAppearance()
		{
			ApplyAppearanceCore();
			RefreshWheelbarrowHeap();
		}

		private void RefreshWheelbarrowHeap()
		{
			if (!base.IsSpawned || !IsSecuredInWheelbarrow || !IsWheelbarrowHeapCargo)
			{
				if (wheelbarrowHeap != null)
				{
					wheelbarrowHeap.gameObject.SetActive(value: false);
				}
				return;
			}
			if (wheelbarrowHeap == null)
			{
				wheelbarrowHeap = HayStrandHeap.Create(base.transform, 0.33f, 0.4f, 0.28f, 5711, HayStrandHeap.Fit.Basin);
				wheelbarrowHeap.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
			}
			wheelbarrowHeap.transform.localPosition = new Vector3(0f, 0f - WheelbarrowHeapBaseDepth, 0f);
			wheelbarrowHeap.gameObject.SetActive(value: true);
			int num = ((SourceDirector != null) ? SourceDirector.ToolCapacity(HayTool.Wheelbarrow) : 0);
			wheelbarrowHeap.SetFill((num > 0) ? ((float)BundlePieceCount / (float)num) : 1f);
			if (chunkVisual != null)
			{
				chunkVisual.SetActive(value: false);
			}
		}

		private void ApplyAppearanceCore()
		{
			RefreshPackageEntitlementServer();
			RefreshCompostEntitlementServer();
			if (IsNeedle)
			{
				LooseNeedleSparkle.Ensure(base.gameObject);
			}
			appliedNeedleHayDisguise = NeedleHayDisguise;
			if (IsMeshPiece)
			{
				ApplyDuckAppearance();
				return;
			}
			if (duckVisualRoot != null)
			{
				duckVisualRoot.SetActive(value: false);
			}
			if (visualRenderer == null)
			{
				return;
			}
			if (visualFilter == null)
			{
				visualFilter = visualRenderer.GetComponent<MeshFilter>();
			}
			bool flag = IsNeedle && !appliedNeedleHayDisguise && NeedleStackLook.ObjectiveIsHay;
			if (visualFilter != null)
			{
				visualFilter.sharedMesh = (flag ? NeedleStackLook.HayPieceMesh : ((IsNeedle && !appliedNeedleHayDisguise) ? HayStrandVisualResources.NeedlePlaceholder : HayStrandVisualResources.UnitStraw));
			}
			if (!looseCleanupFadeApplied && visualRenderer.sharedMaterial != HayStrandVisualResources.HayMaterial)
			{
				visualRenderer.sharedMaterial = HayStrandVisualResources.HayMaterial;
			}
			bool isHayBale = IsHayBale;
			bool isHayChunk = IsHayChunk;
			if (!isHayChunk && fallenChunkVisual != null)
			{
				TearDownFallenChunkPresentation();
				if (TryGetComponent<BoxCollider>(out var component))
				{
					component.enabled = true;
				}
			}
			bool isHandful = IsHandful;
			visualRenderer.gameObject.SetActive(!visualPendingFirstScale && !isHayBale && !isHayChunk && !isHandful);
			if (isHayBale)
			{
				base.transform.localScale = Vector3.one;
				EnsureBaleVisual();
				if (baleVisual != null)
				{
					baleVisual.SetActive(value: true);
					NormalizeBaleModel(baleVisual.transform);
					RemoveLegacyBaleBindingGeometry();
					ApplyBaleMaterial();
				}
				if (handfulVisual != null)
				{
					handfulVisual.SetActive(value: false);
				}
				if (chunkVisual != null)
				{
					chunkVisual.SetActive(value: false);
				}
				if (!bundleCollisionConfigured && baleVisual != null)
				{
					bundleCollisionConfigured = AccurateNeedleItemColliders.Rebuild(base.gameObject, base.PickupCollider, baleVisual.transform) > 0;
				}
				ConfigureBundlePhysics();
				HayHeldPresentationProfile hayBale = HayHeldPresentationProfiles.HayBale;
				ConfigureHeldPresentationRuntime((baleVisual != null) ? baleVisual.transform : visualRenderer.transform, HandSide.Right, configuredOccupiesBothHands: true, hayBale.OwnerPosition, hayBale.OwnerEuler, hayBale.OwnerRightGripLocalPosition, hayBale.OwnerLeftGripLocalPosition, Vector3.zero, hayBale.OwnerScale, hayBale.ObserverScale, default, configuredHeldVisualScaleIsWorldSpace: false, hayBale.OwnerItemOffsetPosition, hayBale.OwnerItemOffsetEuler, hayBale.ObserverItemOffsetPosition, hayBale.ObserverItemOffsetEuler, hayBale.OwnerItemOffsetScale, hayBale.ObserverItemOffsetScale);
				ConfigureObserverHeldGripsRuntime(hayBale.ObserverRightGripLocalPosition, hayBale.ObserverLeftGripLocalPosition);
				return;
			}
			if (baleVisual != null)
			{
				baleVisual.SetActive(value: false);
			}
			if (isHayChunk)
			{
				base.transform.localScale = Vector3.one;
				EnsureChunkVisual();
				if (chunkVisual != null)
				{
					chunkVisual.SetActive(value: true);
					chunkVisual.transform.localScale = Vector3.one * ((ToolCubeEdge > 0f) ? (ToolCubeEdge / ChunkColliderSize.x) : 1f);
					ApplyGroupedHayMaterial(chunkVisual);
				}
				if (handfulVisual != null)
				{
					handfulVisual.SetActive(value: false);
				}
				if (bundleCollisionConfigured || base.transform.Find("Accurate Needle Item Collision") != null)
				{
					AccurateNeedleItemColliders.Clear(base.gameObject, base.PickupCollider);
					bundleCollisionConfigured = false;
				}
				ConfigureChunkPhysics();
				ApplyFallenChunkPresentation();
				HayHeldPresentationProfile hayCube = HayHeldPresentationProfiles.HayCube;
				ConfigureHeldPresentationRuntime((chunkVisual != null) ? chunkVisual.transform : visualRenderer.transform, HandSide.Right, configuredOccupiesBothHands: false, hayCube.OwnerPosition, hayCube.OwnerEuler, hayCube.OwnerRightGripLocalPosition, hayCube.OwnerLeftGripLocalPosition, Vector3.zero, hayCube.OwnerScale, hayCube.ObserverScale, default, configuredHeldVisualScaleIsWorldSpace: false, hayCube.OwnerItemOffsetPosition, hayCube.OwnerItemOffsetEuler, hayCube.ObserverItemOffsetPosition, hayCube.ObserverItemOffsetEuler, hayCube.OwnerItemOffsetScale, hayCube.ObserverItemOffsetScale);
				ConfigureObserverHeldGripsRuntime(hayCube.ObserverRightGripLocalPosition, hayCube.ObserverLeftGripLocalPosition);
				return;
			}
			if (chunkVisual != null)
			{
				chunkVisual.SetActive(value: false);
			}
			if (isHandful)
			{
				EnsureHandfulVisual();
				if (handfulVisual != null)
				{
					handfulVisual.SetActive(value: true);
					ShowHandfulStraws(handfulVisual, HandfulVisibleStraws(BundlePieceCount));
					ApplyGroupedHayMaterial(handfulVisual);
				}
				if (bundleCollisionConfigured || base.transform.Find("Accurate Needle Item Collision") != null)
				{
					AccurateNeedleItemColliders.Clear(base.gameObject, base.PickupCollider);
					bundleCollisionConfigured = false;
				}
				ConfigureHandfulPhysics();
				HayHeldPresentationProfile hayCluster = HayHeldPresentationProfiles.HayCluster;
				ConfigureHeldPresentationRuntime((handfulVisual != null) ? handfulVisual.transform : visualRenderer.transform, HandSide.Right, configuredOccupiesBothHands: false, hayCluster.OwnerPosition, hayCluster.OwnerEuler, hayCluster.OwnerRightGripLocalPosition, hayCluster.OwnerLeftGripLocalPosition, Vector3.zero, hayCluster.OwnerScale, hayCluster.ObserverScale, default, configuredHeldVisualScaleIsWorldSpace: false, hayCluster.OwnerItemOffsetPosition, hayCluster.OwnerItemOffsetEuler, hayCluster.ObserverItemOffsetPosition, hayCluster.ObserverItemOffsetEuler, hayCluster.OwnerItemOffsetScale, hayCluster.ObserverItemOffsetScale);
				ConfigureObserverHeldGripsRuntime(hayCluster.ObserverRightGripLocalPosition, hayCluster.ObserverLeftGripLocalPosition);
				return;
			}
			if (handfulVisual != null)
			{
				handfulVisual.SetActive(value: false);
			}
			if (chunkVisual != null)
			{
				chunkVisual.SetActive(value: false);
			}
			if (bundleCollisionConfigured || base.transform.Find("Accurate Needle Item Collision") != null)
			{
				AccurateNeedleItemColliders.Clear(base.gameObject, base.PickupCollider);
				bundleCollisionConfigured = false;
			}
			ConfigureSinglePiecePhysics();
			if (IsNeedle)
			{
				RefreshNeedleHeldPresentationRuntime();
			}
			else
			{
				HayHeldPresentationProfile looseHay = HayHeldPresentationProfiles.LooseHay;
				ConfigureHeldPresentationRuntime(visualRenderer.transform, HandSide.Right, configuredOccupiesBothHands: false, looseHay.OwnerPosition, looseHay.OwnerEuler, looseHay.OwnerRightGripLocalPosition, looseHay.OwnerLeftGripLocalPosition, Vector3.zero, looseHay.OwnerScale, looseHay.ObserverScale, IsNeedle ? Vector3.one : ResolveLooseHayHeldWorldScale(), !IsNeedle, looseHay.OwnerItemOffsetPosition, looseHay.OwnerItemOffsetEuler, looseHay.ObserverItemOffsetPosition, looseHay.ObserverItemOffsetEuler, looseHay.OwnerItemOffsetScale, looseHay.ObserverItemOffsetScale);
				ConfigureObserverHeldGripsRuntime(looseHay.ObserverRightGripLocalPosition, looseHay.ObserverLeftGripLocalPosition);
			}
			Color color = UnpackColor(packedColor.Value);
			int num;
			if (IsNeedle && !appliedNeedleHayDisguise && !flag)
			{
				HaystackDirector sourceDirector = SourceDirector;
				num = (((object)sourceDirector == null || !sourceDirector.IsImpossible) ? 1 : 0);
			}
			else
			{
				num = 0;
			}
			bool flag2 = (byte)num != 0;
			bool flag3 = !IsNeedle && NeedleStackLook.Active;
			if (IsNeedle)
			{
				HaystackDirector sourceDirector2 = SourceDirector;
				if ((object)sourceDirector2 != null && sourceDirector2.IsImpossible)
				{
					color = new Color(0.88f, 0.5f, 0.08f, 1f);
				}
			}
			if (flag3)
			{
				color = Color.Lerp(color, NeedleStackLook.SteelTip, 0.45f);
			}
			Color value = (flag ? NeedleStackLook.HayGold : (flag2 ? HayNeedleExtractionMarker.ExposedNeedleColor(NeedleTypeCatalog.Type(SourceDirector?.NeedlePresentation(LogicalStrandIndex) ?? 0)) : (IsRare ? Color.Lerp(color, HayRarityResolver.GetColor(Rarity), ResolveRareReveal01()) : color)));
			float num2 = (IsRare ? ResolveRareReveal01() : 0f);
			if (appearanceBlock == null)
			{
				appearanceBlock = new MaterialPropertyBlock();
			}
			visualRenderer.GetPropertyBlock(appearanceBlock);
			appearanceBlock.SetColor("_BaseColor", value);
			appearanceBlock.SetColor("_Color", value);
			appearanceBlock.SetFloat("_Metallic", flag2 ? 0.85f : (flag3 ? Mathf.Max(0.2f, 0.42f * num2) : (0.42f * num2)));
			appearanceBlock.SetFloat("_Smoothness", flag2 ? 0.78f : (flag3 ? Mathf.Max(0.25f, 0.82f * num2) : (0.82f * num2)));
			appearanceBlock.SetColor("_EmissionColor", IsRare ? (HayRarityResolver.GetColor(Rarity) * (1.35f * num2)) : (flag ? (NeedleStackLook.HayGold * 0.18f) : Color.black));
			visualRenderer.SetPropertyBlock(appearanceBlock);
			if (IsNeedle)
			{
				HaystackDirector sourceDirector3 = SourceDirector;
				if ((object)sourceDirector3 != null && sourceDirector3.NeedlesShowKinds)
				{
					NeedleRarityVisual.Track(this);
				}
			}
		}

		private void SetConveyorHiddenHayVisual(GameObject visual)
		{
			if (conveyorHiddenHayVisual != visual)
			{
				if (conveyorHiddenHayVisual != null &&
					((conveyorHiddenHayVisual == chunkVisual && IsHayChunk && !IsFallenChunk) ||
					(conveyorHiddenHayVisual == handfulVisual && IsHandful)))
				{
					conveyorHiddenHayVisual.SetActive(true);
				}
				conveyorHiddenHayVisual = visual;
			}

			if (visual != null && visual.activeSelf)
			{
				visual.SetActive(false);
			}
		}

		protected override void UpdateItemPresentation()
		{
			if (chargeStarted >= 0f && !IsHeld)
			{
				CancelChargedThrowPresentationOwner(null);
			}
			UpdatePackageVisual();
			UpdateCompostVisual();
			if (appliedNeedleHayDisguise != NeedleHayDisguise)
			{
				ApplyAppearance();
			}
			if (IsMeshPiece)
			{
				if (duckVisualRoot == null)
				{
					ApplyDuckAppearance();
				}
				if (base.IsHeld)
				{
					RefreshDuckHeldPresentationRuntime();
				}
				base.UpdateItemPresentation();
				if (duckVisualRoot != null && IsLooseCleanupRunning)
				{
					duckVisualRoot.transform.localScale *= Mathf.Max(0f, 1f - Time.deltaTime * 3f);
				}
				return;
			}
			if (base.IsHeld && IsNeedle)
			{
				RefreshNeedleHeldPresentationRuntime();
			}
			HayHeldPresentationProfile hayHeldPresentationProfile = default;
			if (base.IsHeld && UsesSingleHayPose)
			{
				hayHeldPresentationProfile = SingleHayProfile;
				RefreshLooseHayHeldPresentationRuntime(hayHeldPresentationProfile);
			}
			base.UpdateItemPresentation();
			RevealVisualOnceScaled();
			GameObject beltHayVisual = null;
			if (!IsHeld && !IsNeedle && !IsRare && !IsFinishedProduct &&
				(base.IsServer ? ConveyorRider.IsRiding(base.Body) : ConveyorRideReplicaActive))
			{
				beltHayVisual = IsHayChunk && !IsFallenChunk ? chunkVisual : IsHandful ? handfulVisual : null;
			}
			SetConveyorHiddenHayVisual(beltHayVisual);
			UpdateRareHayGlow();
			if (UpdateLooseCleanupFadePresentation())
			{
				return;
			}
			if (!base.IsHeld && IsLooseHayPiece)
			{
				CacheLooseHayWorldRootScale();
			}
			if (!base.IsHeld || base.VisualRoot == null)
			{
				return;
			}
			if (IsHayBale)
			{
				HayHeldPresentationProfile hayBale = HayHeldPresentationProfiles.HayBale;
				RefreshHeldVisualScaleRuntime(hayBale.OwnerScale, hayBale.ObserverScale, Vector3.one, configuredHeldVisualScaleIsWorldSpace: false, hayBale.OwnerItemOffsetPosition, hayBale.OwnerItemOffsetEuler, hayBale.ObserverItemOffsetPosition, hayBale.ObserverItemOffsetEuler, hayBale.OwnerItemOffsetScale, hayBale.ObserverItemOffsetScale);
				if (!IsThrowableHayBundle && TryResolveHolder(out var holder) && !holder.IsOwner)
				{
					Pose pose = HandheldItem.ApplyModelOnlyOffset(GetObserverPose(holder, hayBale, mirrorLooseHayHand: false), hayBale.ObserverItemOffsetPosition, hayBale.ObserverItemOffsetEuler, hayBale.ObserverScale);
					base.VisualRoot.SetPositionAndRotation(pose.position, pose.rotation);
				}
			}
			else if (UsesSingleHayPose)
			{
				HayHeldPresentationProfile profile = hayHeldPresentationProfile;
				if (TryResolveHolder(out var holder2) && !holder2.IsOwner)
				{
					Pose looseHayObserverPose = GetLooseHayObserverPose(holder2, profile);
					bool flag = TryGetAuthoredLooseHayLeftPrimaryPose(profile, out var pose2);
					Pose pose3 = HandheldItem.ApplyModelOnlyOffset(looseHayObserverPose, flag ? pose2.ObserverItemOffsetPosition : profile.ObserverItemOffsetPosition, flag ? pose2.ObserverItemOffsetEuler : profile.ObserverItemOffsetEuler, flag ? pose2.ObserverScale : profile.ObserverScale);
					base.VisualRoot.SetPositionAndRotation(pose3.position, pose3.rotation);
				}
			}
		}

		internal bool IsRestingOnMachineServer()
		{
			if (!base.IsServer || base.PickupCollider == null)
			{
				return false;
			}
			Bounds bounds = base.PickupCollider.bounds;
			for (int i = -1; i <= 1; i++)
			{
				for (int j = -1; j <= 1; j++)
				{
					int num = Physics.RaycastNonAlloc(new Vector3(bounds.center.x + bounds.extents.x * (float)j * 0.8f, bounds.min.y + 0.08f, bounds.center.z + bounds.extents.z * (float)i * 0.8f), Vector3.down, cleanupSupportHits, 0.2f, -1, QueryTriggerInteraction.Ignore);
					if (num == cleanupSupportHits.Length)
					{
						return true;
					}
					for (int k = 0; k < num; k++)
					{
						HayInventoryWorldItem componentInParent = cleanupSupportHits[k].collider.GetComponentInParent<HayInventoryWorldItem>();
						if (componentInParent != null && componentInParent.ToolActive && (componentInParent.Tool == HayTool.Conveyor || componentInParent.Tool == HayTool.ConveyorTJunction || componentInParent.Tool == HayTool.Joiner || FactoryCatalog.IsMachine(componentInParent.Tool)))
						{
							return true;
						}
					}
				}
			}
			return false;
		}

		internal void EnsureLooseCleanupLifetimeStartedServer()
		{
			if (CanExpireAsGroundHayServer && !double.IsFinite(looseWorldSinceServer))
			{
				looseWorldSinceServer = ServerTimeNow;
			}
		}

		internal void RestartLooseCleanupLifetimeServer()
		{
			if (base.IsServer)
			{
				looseCleanupEndsAt.Value = 0.0;
				looseWorldSinceServer = (CanExpireAsGroundHayServer ? ServerTimeNow : double.PositiveInfinity);
			}
		}

		internal void PauseLooseCleanupServer()
		{
			if (base.IsServer)
			{
				looseCleanupEndsAt.Value = 0.0;
				looseWorldSinceServer = double.PositiveInfinity;
			}
		}

		internal bool BeginLooseCleanupServer()
		{
			if (!CanExpireAsGroundHayServer || IsLooseCleanupRunning)
			{
				return false;
			}
			looseCleanupEndsAt.Value = ServerTimeNow + 0.800000011920929;
			return true;
		}

		private bool UpdateLooseCleanupFadePresentation()
		{
			double value = looseCleanupEndsAt.Value;
			if (value <= 0.0 || IsNeedle || IsBundle)
			{
				if (!looseCleanupFadeApplied)
				{
					return false;
				}
				looseCleanupFadeApplied = false;
				if (visualRenderer != null)
				{
					visualRenderer.sharedMaterial = HayStrandVisualResources.HayMaterial;
					visualRenderer.transform.localScale = looseCleanupFadeStartScale;
				}
				ApplyAppearance();
				return false;
			}
			if (visualRenderer == null)
			{
				return true;
			}
			if (!looseCleanupFadeApplied)
			{
				looseCleanupFadeApplied = true;
				looseCleanupFadeStartScale = visualRenderer.transform.localScale;
				visualRenderer.sharedMaterial = HayStrandVisualResources.HayFadeMaterial;
			}
			double num = value - 0.800000011920929;
			float t = Mathf.Clamp01((float)((ServerTimeNow - num) / 0.800000011920929));
			Color value2 = UnpackColor(packedColor.Value);
			value2.a *= 1f - Mathf.SmoothStep(0f, 1f, t);
			if (appearanceBlock == null)
			{
				appearanceBlock = new MaterialPropertyBlock();
			}
			visualRenderer.GetPropertyBlock(appearanceBlock);
			appearanceBlock.SetColor("_BaseColor", value2);
			appearanceBlock.SetColor("_Color", value2);
			visualRenderer.SetPropertyBlock(appearanceBlock);
			visualRenderer.transform.localScale = Vector3.Lerp(looseCleanupFadeStartScale, looseCleanupFadeStartScale * 0.72f, t);
			return true;
		}

		private void RefreshLooseHayHeldPresentationRuntime(HayHeldPresentationProfile profile)
		{
			bool flag = TryGetAuthoredLooseHayLeftPrimaryPose(profile, out var pose);
			RefreshHeldVisualScaleRuntime(flag ? pose.OwnerScale : profile.OwnerScale, flag ? pose.ObserverScale : profile.ObserverScale, IsLooseHayPiece ? ResolveLooseHayHeldWorldScale() : Vector3.one, IsLooseHayPiece, flag ? pose.OwnerItemOffsetPosition : profile.OwnerItemOffsetPosition, flag ? pose.OwnerItemOffsetEuler : profile.OwnerItemOffsetEuler, flag ? pose.ObserverItemOffsetPosition : profile.ObserverItemOffsetPosition, flag ? pose.ObserverItemOffsetEuler : profile.ObserverItemOffsetEuler, flag ? pose.OwnerItemOffsetScale : profile.OwnerItemOffsetScale, flag ? pose.ObserverItemOffsetScale : profile.ObserverItemOffsetScale);
		}

		private void UpdateRareHayGlow()
		{
			if (!IsRare)
			{
				previousRareReveal = 0f;
				rareRevealCuePlayed = false;
				return;
			}
			float num = ResolveRareReveal01();
			int num2 = (LogicalStrandIndex * 397) ^ (int)Rarity;
			if (num2 != rareRevealIdentity)
			{
				rareRevealIdentity = num2;
				previousRareReveal = 0f;
				rareRevealCuePlayed = false;
			}
			if (!rareRevealCuePlayed && previousRareReveal < 0.52f && num >= 0.52f)
			{
				rareRevealCuePlayed = true;
				HaystackDirector sourceDirector = SourceDirector;
				int run = ((sourceDirector != null) ? (sourceDirector.GetInstanceID() * 31 + sourceDirector.FreePlayResetCount) : 0);
				if (FirstRareChime(num2, run))
				{
					GameplayEventSfx.PlayAttached(GameplaySfxEvent.RareReveal, base.transform, RareHayRevealFeedbackPolicy.ResolvePitch(Rarity), 0.62f);
					GameplayVfxRouter.Play(GameplayVfxEvent.DiscoveryBurst, (visualRenderer != null) ? visualRenderer.bounds.center : base.transform.position, Vector3.up, 0.34f);
				}
			}
			previousRareReveal = num;
			Color common = UnpackColor(packedColor.Value);
			Color color = HayRarityResolver.GetColor(Rarity);
			float pulse = 1.15f + Mathf.Sin(Time.unscaledTime * 3.2f + (float)LogicalStrandIndex * 0.17f) * 0.22f;
			if (visualRenderer != null && visualRenderer.gameObject.activeInHierarchy)
			{
				ApplyRareReveal(visualRenderer, common, color, num, pulse);
			}
			GameObject gameObject = (IsHayBale ? baleVisual : (IsHayChunk ? chunkVisual : (IsHandful ? handfulVisual : null)));
			if (gameObject == null || !gameObject.activeInHierarchy)
			{
				return;
			}
			List<Renderer> rareGlowRendererScratch = RareGlowRendererScratch;
			gameObject.GetComponentsInChildren(includeInactive: true, rareGlowRendererScratch);
			for (int i = 0; i < rareGlowRendererScratch.Count; i++)
			{
				Renderer renderer = rareGlowRendererScratch[i];
				if (!(renderer == null) && !IsExcludedFromRareGlow(i, renderer))
				{
					ApplyRareReveal(renderer, common, color, num, pulse);
				}
			}
			rareGlowRendererScratch.Clear();
		}

		private bool IsExcludedFromRareGlow(int index, Renderer renderer)
		{
			if (index >= rareGlowClassifiedRenderers.Length)
			{
				int newSize = Mathf.Max(index + 1, rareGlowClassifiedRenderers.Length * 2, 8);
				Array.Resize(ref rareGlowClassifiedRenderers, newSize);
				Array.Resize(ref rareGlowClassifiedParents, newSize);
				Array.Resize(ref rareGlowExcluded, newSize);
			}
			Transform parent = renderer.transform.parent;
			if ((object)rareGlowClassifiedRenderers[index] == renderer && (object)rareGlowClassifiedParents[index] == parent)
			{
				return rareGlowExcluded[index];
			}
			bool flag = IsBaleBindingRenderer(renderer) || IsPackageRenderer(renderer);
			rareGlowClassifiedRenderers[index] = renderer;
			rareGlowClassifiedParents[index] = parent;
			rareGlowExcluded[index] = flag;
			return flag;
		}

		private void ResetRareRevealCue()
		{
			previousRareReveal = 0f;
			rareRevealCuePlayed = false;
			rareRevealIdentity = int.MinValue;
		}

		private float ResolveRareReveal01()
		{
			if (!Application.isPlaying)
			{
				return 1f;
			}
			Camera main = Camera.main;
			if (main == null)
			{
				return 0f;
			}
			Vector3 b = ((visualRenderer != null) ? visualRenderer.bounds.center : base.transform.position);
			return RareHayRevealFeedbackPolicy.Reveal01(Vector3.Distance(main.transform.position, b));
		}

		private void ApplyRareReveal(Renderer renderer, Color common, Color rare, float reveal, float pulse)
		{
			if (appearanceBlock == null)
			{
				appearanceBlock = new MaterialPropertyBlock();
			}
			renderer.GetPropertyBlock(appearanceBlock);
			Color value = Color.Lerp(common, rare, reveal);
			appearanceBlock.SetColor("_BaseColor", value);
			appearanceBlock.SetColor("_Color", value);
			appearanceBlock.SetFloat("_Metallic", 0.42f * reveal);
			appearanceBlock.SetFloat("_Smoothness", 0.82f * reveal);
			appearanceBlock.SetColor("_EmissionColor", rare * (pulse * reveal));
			renderer.SetPropertyBlock(appearanceBlock);
		}

		private Vector3 ResolveLooseHayHeldWorldScale()
		{
			if (!base.IsServer && SourceDirector != null && SourceDirector.TryGetPilePiecePose(LogicalStrandIndex, out var pose))
			{
				looseHayWorldRootScale = new Vector3(pose.Width * 2f, pose.Width * 2f, pose.Length);
			}
			float z = Mathf.Max(0.01f, Mathf.Abs(looseHayWorldRootScale.z));
			return new Vector3(LooseHayHeldModelScale.x, LooseHayHeldModelScale.y, z);
		}

		private void CacheLooseHayWorldRootScale()
		{
			Vector3 localScale = base.transform.localScale;
			if (Mathf.Abs(localScale.x - localScale.y) > 1E-06f || Mathf.Abs(localScale.z - 1f) > 1E-06f || localScale.x < 0.25f)
			{
				looseHayWorldRootScale = new Vector3(Mathf.Max(0.001f, Mathf.Abs(localScale.x)), Mathf.Max(0.001f, Mathf.Abs(localScale.y)), Mathf.Max(0.01f, Mathf.Abs(localScale.z)));
			}
		}

		private void RestoreLooseHayWorldRootScale()
		{
			Vector3 looseHayHeldModelScale = looseHayWorldRootScale;
			if (looseHayHeldModelScale.x <= 0.0001f || looseHayHeldModelScale.y <= 0.0001f || looseHayHeldModelScale.z <= 0.0001f)
			{
				looseHayHeldModelScale = LooseHayHeldModelScale;
			}
			base.transform.localScale = looseHayHeldModelScale;
			NetworkPoseSnap.SnapIfPresent(base.gameObject);
		}

		public override Vector3 GetHeldGripWorldPoint(HandheldItemController holder, HandSide hand, bool authoritativeServerPose)
		{
			if (IsMeshPiece || IsNeedle)
			{
				return base.GetHeldGripWorldPoint(holder, hand, authoritativeServerPose);
			}
			if (UsesSingleHayPose)
			{
				HayHeldPresentationProfile singleHayProfile = SingleHayProfile;
				Pose heldPose = GetHeldPose(holder, authoritativeServerPose);
				bool flag = TryGetAuthoredLooseHayLeftPrimaryPose(singleHayProfile, out var pose);
				Vector3 vector = (flag ? pose.OwnerPrimaryGripLocalPosition : singleHayProfile.OwnerRightGripLocalPosition);
				if (!flag && hand == HandSide.Left)
				{
					vector.x = 0f - vector.x;
				}
				return heldPose.position + heldPose.rotation * (vector * (flag ? pose.OwnerScale : singleHayProfile.OwnerScale));
			}
			if (!IsHayBale)
			{
				return base.GetHeldGripWorldPoint(holder, hand, authoritativeServerPose);
			}
			Pose heldPose2 = GetHeldPose(holder, authoritativeServerPose);
			HayHeldPresentationProfile hayBale = HayHeldPresentationProfiles.HayBale;
			Vector3 vector2 = ((hand == HandSide.Left) ? hayBale.OwnerLeftGripLocalPosition : hayBale.OwnerRightGripLocalPosition);
			return heldPose2.position + heldPose2.rotation * (vector2 * hayBale.OwnerScale);
		}

		public override Vector3 GetReplicatedGripWorldPoint(HandSide hand)
		{
			if (IsMeshPiece || IsNeedle || IsThrowableHayBundle)
			{
				return base.GetReplicatedGripWorldPoint(hand);
			}
			if (UsesSingleHayPose && TryResolveHolder(out var holder))
			{
				HayHeldPresentationProfile singleHayProfile = SingleHayProfile;
				Pose looseHayObserverPose = GetLooseHayObserverPose(holder, singleHayProfile);
				bool flag = TryGetAuthoredLooseHayLeftPrimaryPose(singleHayProfile, out var pose);
				Vector3 vector = (flag ? pose.ObserverPrimaryGripLocalPosition : singleHayProfile.ObserverRightGripLocalPosition);
				if (!flag && hand == HandSide.Left)
				{
					vector.x = 0f - vector.x;
				}
				return looseHayObserverPose.position + looseHayObserverPose.rotation * (vector * (flag ? pose.ObserverScale : singleHayProfile.ObserverScale));
			}
			if (!IsHayBale)
			{
				return base.GetReplicatedGripWorldPoint(hand);
			}
			HayHeldPresentationProfile hayBale = HayHeldPresentationProfiles.HayBale;
			Vector3 vector2 = ((hand == HandSide.Left) ? hayBale.LeftGripLocalPosition : hayBale.RightGripLocalPosition);
			if (TryResolveHolder(out var holder2))
			{
				Pose observerPose = GetObserverPose(holder2, hayBale, mirrorLooseHayHand: false);
				return observerPose.position + observerPose.rotation * (vector2 * hayBale.ObserverScale);
			}
			return base.transform.position + base.transform.rotation * (vector2 * hayBale.ObserverScale);
		}

		public override bool TryGetHeldPresentationFrame(HandheldItemController holder, bool firstPerson, out Quaternion frame)
		{
			if (IsMeshPiece || IsNeedle || IsThrowableHayBundle)
			{
				return base.TryGetHeldPresentationFrame(holder, firstPerson, out frame);
			}
			if (!firstPerson && holder != null)
			{
				HayHeldPresentationProfile profile = (IsHayBale ? HayHeldPresentationProfiles.HayBale : SingleHayProfile);
				frame = (UsesSingleHayPose ? GetLooseHayObserverPose(holder, profile).rotation : (IsHayBale ? GetObserverPose(holder, profile, mirrorLooseHayHand: false).rotation : base.transform.rotation));
				if (float.IsFinite(frame.x) && float.IsFinite(frame.y) && float.IsFinite(frame.z))
				{
					return float.IsFinite(frame.w);
				}
				return false;
			}
			return base.TryGetHeldPresentationFrame(holder, firstPerson, out frame);
		}

		public override bool TryGetHeldGripWorldNormal(HandheldItemController holder, HandSide hand, out Vector3 normal)
		{
			if (IsMeshPiece || IsNeedle)
			{
				return base.TryGetHeldGripWorldNormal(holder, hand, out normal);
			}
			if (!IsHayBale)
			{
				return base.TryGetHeldGripWorldNormal(holder, hand, out normal);
			}
			if (holder == null)
			{
				normal = Vector3.zero;
				return false;
			}
			normal = GetHeldPose(holder, authoritativeServerPose: false).rotation * ((hand == HandSide.Left) ? Vector3.left : Vector3.right);
			return true;
		}

		public override Quaternion GetHeldWristOffset(HandSide hand)
		{
			return GetHeldWristOffset(hand, firstPerson: false);
		}

		private Quaternion GetLooseHayWristOffset(HandSide hand, bool firstPerson, HayHeldPresentationProfile profile)
		{
			if (hand == HandSide.Left && TryGetAuthoredLooseHayLeftPrimaryPose(profile, out var pose))
			{
				return Quaternion.Euler(firstPerson ? pose.OwnerPrimaryWristEuler : pose.ObserverPrimaryWristEuler);
			}
			Quaternion quaternion = Quaternion.Euler(firstPerson ? profile.OwnerRightWristEuler : profile.ObserverRightWristEuler);
			bool flag = (firstPerson ? profile.OwnerWristsUseItemLocalOrientation : profile.ObserverWristsUseItemLocalOrientation);
			if (!((hand == HandSide.Left) & flag))
			{
				return quaternion;
			}
			return HayHeldPresentationMath.MirrorRotationAcrossLocalX(quaternion);
		}

		private static Quaternion GetBaleWristOffset(HandSide hand, bool firstPerson, HayHeldPresentationProfile profile)
		{
			return Quaternion.Euler((hand != HandSide.Left) ? (firstPerson ? profile.OwnerRightWristEuler : profile.ObserverRightWristEuler) : (firstPerson ? profile.OwnerLeftWristEuler : profile.ObserverLeftWristEuler));
		}

		public override Quaternion GetHeldWristOffset(HandSide hand, bool firstPerson)
		{
			if (IsMeshPiece)
			{
				HayHeldPresentationProfile duckHeldProfile = DuckHeldProfile;
				if (!duckHeldProfile.UsesLeftGrip)
				{
					return GetLooseHayWristOffset(hand, firstPerson, duckHeldProfile);
				}
				return GetBaleWristOffset(hand, firstPerson, duckHeldProfile);
			}
			HayHeldPresentationProfile profile = (IsHayBale ? HayHeldPresentationProfiles.HayBale : (IsNeedle ? HayHeldPresentationProfiles.ForTool(HayTool.Needle) : SingleHayProfile));
			if (!IsHayBale)
			{
				return GetLooseHayWristOffset(hand, firstPerson, profile);
			}
			return GetBaleWristOffset(hand, firstPerson, profile);
		}

		public override bool HeldWristUsesItemLocalOrientation(bool firstPerson)
		{
			if (IsMeshPiece)
			{
				if (!firstPerson)
				{
					return DuckHeldProfile.ObserverWristsUseItemLocalOrientation;
				}
				return DuckHeldProfile.OwnerWristsUseItemLocalOrientation;
			}
			HayHeldPresentationProfile profile = (IsHayBale ? HayHeldPresentationProfiles.HayBale : (IsNeedle ? HayHeldPresentationProfiles.ForTool(HayTool.Needle) : SingleHayProfile));
			if (!IsHayBale && TryGetAuthoredLooseHayLeftPrimaryPose(profile, out var pose))
			{
				if (!firstPerson)
				{
					return pose.ObserverWristUsesItemLocalOrientation;
				}
				return pose.OwnerWristUsesItemLocalOrientation;
			}
			if (!firstPerson)
			{
				return profile.ObserverWristsUseItemLocalOrientation;
			}
			return profile.OwnerWristsUseItemLocalOrientation;
		}

		public override Pose GetHeldPose(HandheldItemController holder, bool authoritativeServerPose)
		{
			if (IsThrowableHayBundle && holder != null && authoritativeServerPose)
			{
				return HayBundleShoulderPose(holder);
			}
			if (IsMeshPiece || IsNeedle)
			{
				return base.GetHeldPose(holder, authoritativeServerPose);
			}
			if (UsesSingleHayPose)
			{
				HayHeldPresentationProfile singleHayProfile = SingleHayProfile;
				if (HayHeldPresentationProfiles.MirrorThirdPersonPoseInFirstPerson)
				{
					return GetLooseHayObserverPose(holder, singleHayProfile);
				}
				if (holder == null || !holder.TryGetViewPose(authoritativeServerPose, out var pose))
				{
					return new Pose(base.transform.position, base.transform.rotation);
				}
				bool num = TryGetAuthoredLooseHayLeftPrimaryPose(singleHayProfile, out var pose2);
				Vector3 position = (num ? pose2.OwnerPosition : singleHayProfile.OwnerPosition);
				Quaternion rotation = Quaternion.Euler(num ? pose2.OwnerEuler : singleHayProfile.OwnerEuler);
				if (!num)
				{
					MirrorLooseHayPoseForLeftHand(ref position, ref rotation);
				}
				return new Pose(pose.position + pose.rotation * position, pose.rotation * rotation);
			}
			if (!IsHayBale)
			{
				return base.GetHeldPose(holder, authoritativeServerPose);
			}
			HayHeldPresentationProfile hayBale = HayHeldPresentationProfiles.HayBale;
			if (HayHeldPresentationProfiles.MirrorThirdPersonPoseInFirstPerson)
			{
				return GetObserverPose(holder, hayBale, mirrorLooseHayHand: false);
			}
			if (holder == null || !holder.TryGetViewPose(authoritativeServerPose, out var pose3))
			{
				return new Pose(base.transform.position, base.transform.rotation);
			}
			Quaternion rotation2 = pose3.rotation * Quaternion.Euler(hayBale.OwnerEuler);
			return new Pose(pose3.position + pose3.rotation * hayBale.OwnerPosition, rotation2);
		}

		private Pose GetLooseHayObserverPose(HandheldItemController holder, HayHeldPresentationProfile profile)
		{
			bool flag = TryGetAuthoredLooseHayLeftPrimaryPose(profile, out var _);
			return GetObserverPose(holder, profile, !flag, flag);
		}

		private Pose GetObserverPose(HandheldItemController holder, HayHeldPresentationProfile profile, bool mirrorLooseHayHand, bool useLooseHayLeftPrimaryPose = false)
		{
			if (holder == null)
			{
				return new Pose(base.transform.position, base.transform.rotation);
			}
			HayPrimaryHandPoseVariant leftPrimaryPose = profile.LeftPrimaryPose;
			bool flag = useLooseHayLeftPrimaryPose && leftPrimaryPose.Enabled;
			Vector3 position = (flag ? leftPrimaryPose.ObserverPosition : profile.ObserverPosition);
			Quaternion rotation = Quaternion.Euler(flag ? leftPrimaryPose.ObserverEuler : profile.ObserverEuler);
			if (mirrorLooseHayHand)
			{
				MirrorLooseHayPoseForLeftHand(ref position, ref rotation);
			}
			PhysicsPlayerController component = holder.GetComponent<PhysicsPlayerController>();
			if (component != null)
			{
				position.y -= component.VisualCrouch01 * 0.58f;
				HayHeldPresentationMath.ApplyLookPitch(ObserverHeldPosePivot, component.ReplicatedViewPitch, ref position, ref rotation);
				if (flag)
				{
					Vector3 vector = position + rotation * (leftPrimaryPose.ObserverPrimaryGripLocalPosition * leftPrimaryPose.ObserverScale);
					if (vector.z < 0.22f)
					{
						position.z += 0.22f - vector.z;
					}
				}
				else
				{
					HayHeldPresentationMath.KeepObserverGripsInFront(profile, profile.ObserverScale, ref position, rotation);
				}
			}
			return new Pose(holder.transform.TransformPoint(position), holder.transform.rotation * rotation);
		}

		private Pose HayBundleShoulderPose(HandheldItemController holder)
		{
			Vector3 offset = IsHayBale ? new Vector3(.16f, .18f, 0f) : new Vector3(.09f, .1f, 0f);
			return RightShoulderCarryPose(holder, shoulderLiftStarted, offset, 270f);
		}

		protected override bool TryGetFilmedObserverPose(HandheldItemController holder, out Pose pose)
		{
			if (IsThrowableHayBundle && holder != null)
			{
				pose = HayBundleShoulderPose(holder);
				return true;
			}
			if (IsMeshPiece || IsNeedle)
			{
				return base.TryGetFilmedObserverPose(holder, out pose);
			}
			HayHeldPresentationProfile profile = (IsHayBale ? HayHeldPresentationProfiles.HayBale : (IsNeedle ? HayHeldPresentationProfiles.ForTool(HayTool.Needle) : SingleHayProfile));
			pose = (UsesSingleHayPose ? GetLooseHayObserverPose(holder, profile) : GetObserverPose(holder, profile, mirrorLooseHayHand: false));
			return holder != null;
		}

		private void MirrorLooseHayPoseForLeftHand(ref Vector3 position, ref Quaternion rotation)
		{
			if ((base.IsHeld ? base.HoldingHand : base.PickupHand) == HandSide.Left)
			{
				HayHeldPresentationMath.MirrorPoseAcrossLocalX(ref position, ref rotation);
			}
		}

		private bool TryGetAuthoredLooseHayLeftPrimaryPose(HayHeldPresentationProfile profile, out HayPrimaryHandPoseVariant pose)
		{
			pose = profile.LeftPrimaryPose;
			if ((base.IsHeld ? base.HoldingHand : base.PickupHand) == HandSide.Left)
			{
				return pose.Enabled;
			}
			return false;
		}

		private void EnsureBaleVisual()
		{
			if (baleVisual != null)
			{
				ResolveBaleImportedVisual();
				return;
			}
			Transform transform = base.transform.Find("Hay Bale Visual");
			if (transform != null)
			{
				Transform transform2 = transform.Find("Hay Bale Imported Model");
				if (transform2 != null)
				{
					baleVisual = transform.gameObject;
					baleImportedVisual = transform2;
					return;
				}
				transform.name = "Hay Bale Imported Model";
				GameObject gameObject = new GameObject("Hay Bale Visual");
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				transform.SetParent(gameObject.transform, worldPositionStays: false);
				baleVisual = gameObject;
				baleImportedVisual = transform;
				NormalizeBaleModel(baleVisual.transform);
				return;
			}
			baleVisual = new GameObject("Hay Bale Visual");
			baleVisual.transform.SetParent(base.transform, worldPositionStays: false);
			GameObject gameObject2 = global::RecoveryArt.LoadModel("NeedleInAHaystack/HayBale/hay_bale");
			if (gameObject2 != null)
			{
				GameObject gameObject3 = UnityEngine.Object.Instantiate(gameObject2, baleVisual.transform, worldPositionStays: false);
				gameObject3.name = "Hay Bale Imported Model";
				baleImportedVisual = gameObject3.transform;
				Collider[] componentsInChildren = gameObject3.GetComponentsInChildren<Collider>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].enabled = false;
				}
				Rigidbody[] componentsInChildren2 = gameObject3.GetComponentsInChildren<Rigidbody>(includeInactive: true);
				foreach (Rigidbody obj in componentsInChildren2)
				{
					obj.isKinematic = true;
					obj.detectCollisions = false;
				}
				NormalizeBaleModel(baleVisual.transform);
				RemoveLegacyBaleBindingGeometry();
				ApplyBaleMaterial();
			}
			else
			{
				GameObject gameObject4 = GameObject.CreatePrimitive(PrimitiveType.Cube);
				gameObject4.name = "Hay Bale Imported Model";
				gameObject4.transform.SetParent(baleVisual.transform, worldPositionStays: false);
				gameObject4.transform.localScale = new Vector3(1.25f, 0.72f, 0.82f);
				baleImportedVisual = gameObject4.transform;
				Collider component = gameObject4.GetComponent<Collider>();
				if (component != null)
				{
					component.enabled = false;
				}
				gameObject4.GetComponent<Renderer>().sharedMaterial = HayStrandVisualResources.HayMaterial;
				RemoveLegacyBaleBindingGeometry();
			}
		}

		private Transform ResolveBaleImportedVisual()
		{
			if (baleImportedVisual != null)
			{
				return baleImportedVisual;
			}
			if (baleVisual == null)
			{
				return null;
			}
			baleImportedVisual = baleVisual.transform.Find("Hay Bale Imported Model");
			return baleImportedVisual;
		}

		private void EnsureHandfulVisual()
		{
			if (!(handfulVisual != null))
			{
				Transform transform = base.transform.Find("Hay Handful Visual");
				if (transform != null)
				{
					handfulVisual = transform.gameObject;
				}
				else
				{
					handfulVisual = CreateHandfulVisual(base.transform, 240);
				}
			}
		}

		internal static int HandfulVisibleStraws(int count)
		{
			if (count <= 10)
			{
				return Mathf.Clamp(count, 1, 10);
			}
			return Mathf.Clamp(10 + Mathf.RoundToInt((Mathf.Sqrt(count) - Mathf.Sqrt(10f)) * 1.6f), 10, 240);
		}

		public static GameObject CreateHandfulVisual(Transform parent)
		{
			return CreateHandfulVisual(parent, 10);
		}

		public static GameObject CreateHandfulVisual(Transform parent, int straws)
		{
			GameObject gameObject = new GameObject("Hay Handful Visual");
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			GameObject obj = new GameObject("Hay handful straws");
			obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
			obj.AddComponent<MeshFilter>().sharedMesh = HandfulMesh(straws);
			MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
			meshRenderer.sharedMaterial = HayStrandVisualResources.HayMaterial;
			meshRenderer.shadowCastingMode = ShadowCastingMode.On;
			meshRenderer.receiveShadows = true;
			return gameObject;
		}

		internal static void ShowHandfulStraws(GameObject handfulVisual, int straws)
		{
			Transform transform = ((handfulVisual != null) ? handfulVisual.transform.Find("Hay handful straws") : null);
			if (!(transform == null) && transform.TryGetComponent<MeshFilter>(out var component))
			{
				Mesh mesh = HandfulMesh(straws);
				if (component.sharedMesh != mesh)
				{
					component.sharedMesh = mesh;
				}
			}
		}

		internal static Mesh HandfulMesh(int straws)
		{
			straws = Mathf.Clamp(straws, 1, 240);
			Mesh[] array = (NeedleStackLook.Active ? needleHandfulMeshes : handfulMeshes);
			if (array[straws] != null)
			{
				return array[straws];
			}
			Mesh unitStraw = HayStrandVisualResources.UnitStraw;
			CombineInstance[] array2 = new CombineInstance[straws];
			for (int i = 0; i < straws; i++)
			{
				HandfulStrawPose(i, out var position, out var rotation, out var scale);
				array2[i] = new CombineInstance
				{
					mesh = unitStraw,
					transform = Matrix4x4.TRS(position, rotation, scale)
				};
			}
			Mesh mesh = new Mesh
			{
				name = "Hay handful " + straws,
				hideFlags = HideFlags.DontSave
			};
			mesh.CombineMeshes(array2, mergeSubMeshes: true, useMatrices: true);
			mesh.RecalculateBounds();
			return array[straws] = mesh;
		}

		private static void HandfulStrawPose(int index, out Vector3 position, out Quaternion rotation, out Vector3 scale)
		{
			if (index < 10)
			{
				float num = (float)index - 4.5f;
				position = new Vector3(num * 0.018f, Mathf.Abs(num) * -0.004f, (float)(index % 3 - 1) * 0.01f);
				rotation = Quaternion.Euler(num * 2.2f, num * 3.5f, num * 5.5f);
			}
			else
			{
				int num2 = index - 10;
				float num3 = (float)num2 * 137.5f * (MathF.PI / 180f);
				float num4 = 0.03f + 0.011f * Mathf.Sqrt(num2 + 1);
				position = new Vector3(Mathf.Cos(num3) * num4 * 1.35f, Mathf.Sin(num3) * num4 * 0.75f - 0.006f, (float)(num2 * 7 % 5 - 2) * 0.008f);
				rotation = Quaternion.Euler(Mathf.Sin(num3 * 1.7f) * 9f, Mathf.Cos(num3) * 11f, Mathf.Sin(num3) * 14f);
			}
			scale = new Vector3(0.026f, 0.026f, (index < 10) ? 0.38f : (0.34f + (float)(index % 4) * 0.02f));
		}

		private void EnsureChunkVisual()
		{
			if (!(chunkVisual != null))
			{
				Transform transform = base.transform.Find("Hay Chunk Visual");
				if (transform != null)
				{
					chunkVisual = transform.gameObject;
				}
				else
				{
					chunkVisual = CreateChunkVisual(base.transform);
				}
			}
		}

		public static GameObject CreateChunkVisual(Transform parent)
		{
			GameObject gameObject = new GameObject("Hay Chunk Visual");
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			Transform transform = new GameObject("Cube Bale Shape").transform;
			transform.SetParent(gameObject.transform, worldPositionStays: false);
			GameObject gameObject2 = global::RecoveryArt.LoadModel("NeedleInAHaystack/HayBale/hay_bale");
			GameObject gameObject3 = ((gameObject2 != null) ? UnityEngine.Object.Instantiate(gameObject2, transform, worldPositionStays: false) : GameObject.CreatePrimitive(PrimitiveType.Cube));
			gameObject3.name = "Hay Bale Imported Model";
			gameObject3.transform.SetParent(transform, worldPositionStays: false);
			gameObject3.transform.localPosition = Vector3.zero;
			gameObject3.transform.localRotation = Quaternion.identity;
			gameObject3.transform.localScale = Vector3.one;
			Collider[] componentsInChildren = gameObject3.GetComponentsInChildren<Collider>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].enabled = false;
			}
			Rigidbody[] componentsInChildren2 = gameObject3.GetComponentsInChildren<Rigidbody>(includeInactive: true);
			foreach (Rigidbody obj in componentsInChildren2)
			{
				obj.isKinematic = true;
				obj.detectCollisions = false;
			}
			Renderer[] componentsInChildren3 = gameObject3.GetComponentsInChildren<Renderer>(includeInactive: true);
			Bounds bounds = CalculateBoundsInSpace(transform, componentsInChildren3);
			if (bounds.size.y > Mathf.Max(bounds.size.x, bounds.size.z))
			{
				gameObject3.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
				bounds = CalculateBoundsInSpace(transform, componentsInChildren3);
			}
			gameObject3.transform.localPosition -= bounds.center;
			transform.localScale = new Vector3(ChunkColliderSize.x / Mathf.Max(0.0001f, bounds.size.x), ChunkColliderSize.y / Mathf.Max(0.0001f, bounds.size.y), ChunkColliderSize.z / Mathf.Max(0.0001f, bounds.size.z));
			Renderer[] array = componentsInChildren3;
			foreach (Renderer obj2 in array)
			{
				obj2.sharedMaterial = GetStylizedBaleMaterial(obj2.sharedMaterial);
			}
			return gameObject;
		}

		private void ApplyBaleMaterial()
		{
			Renderer[] componentsInChildren = baleVisual.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (!(renderer == null) && !IsBaleBindingRenderer(renderer) && !IsPackageRenderer(renderer))
				{
					renderer.sharedMaterial = GetStylizedBaleMaterial(renderer.sharedMaterial);
				}
			}
			ApplyGroupedHayMaterial(baleVisual);
		}

		private static Material GetStylizedBaleMaterial(Material source)
		{
			Material stylizedHayBaleMaterial = GetStylizedHayBaleMaterial(source);
			if (!NeedleStackLook.Active)
			{
				return stylizedHayBaleMaterial;
			}
			return NeedleStackLook.Bundle(stylizedHayBaleMaterial);
		}

		private static Material GetStylizedHayBaleMaterial(Material source)
		{
			if (baleStylizedMaterial != null)
			{
				return baleStylizedMaterial;
			}
			Texture texture = FindBaseTexture(source, out var propertyName);
			Material strawHayMaterial = HayStrandVisualResources.StrawHayMaterial;
			if (texture == null || strawHayMaterial == null)
			{
				if (!(strawHayMaterial != null))
				{
					return source;
				}
				return strawHayMaterial;
			}
			baleStylizedMaterial = new Material(strawHayMaterial)
			{
				name = "Runtime Stylized Hay Bale UV Material",
				hideFlags = HideFlags.HideAndDontSave,
				enableInstancing = true
			};
			if (baleStylizedMaterial.HasProperty("_BaseMap"))
			{
				baleStylizedMaterial.SetTexture("_BaseMap", texture);
				if (!string.IsNullOrEmpty(propertyName) && source != null && source.HasProperty(propertyName))
				{
					baleStylizedMaterial.SetTextureScale("_BaseMap", source.GetTextureScale(propertyName));
					baleStylizedMaterial.SetTextureOffset("_BaseMap", source.GetTextureOffset(propertyName));
				}
			}
			Color value = new Color(1.28f, 1.14f, 0.88f, 1f);
			if (baleStylizedMaterial.HasProperty("_BaseColor"))
			{
				baleStylizedMaterial.SetColor("_BaseColor", value);
			}
			if (baleStylizedMaterial.HasProperty("_Color"))
			{
				baleStylizedMaterial.SetColor("_Color", value);
			}
			if (baleStylizedMaterial.HasProperty("_Smoothness"))
			{
				baleStylizedMaterial.SetFloat("_Smoothness", 0.12f);
			}
			if (baleStylizedMaterial.HasProperty("_SpecularStrength"))
			{
				baleStylizedMaterial.SetFloat("_SpecularStrength", 0.28f);
			}
			return baleStylizedMaterial;
		}

		private static Texture FindBaseTexture(Material source, out string propertyName)
		{
			propertyName = null;
			if (source == null)
			{
				return null;
			}
			string[] array = new string[3] { "baseColorTexture", "_BaseMap", "_MainTex" };
			foreach (string text in array)
			{
				if (source.HasProperty(text))
				{
					Texture texture = source.GetTexture(text);
					if (!(texture == null))
					{
						propertyName = text;
						return texture;
					}
				}
			}
			return source.mainTexture;
		}

		private void ApplyGroupedHayMaterial(GameObject groupedVisual)
		{
			if (groupedVisual == null)
			{
				return;
			}
			Renderer[] componentsInChildren = groupedVisual.GetComponentsInChildren<Renderer>(includeInactive: true);
			if (Rarity == HayRarity.Common)
			{
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					if (componentsInChildren[i] != null && !IsBaleBindingRenderer(componentsInChildren[i]) && !IsPackageRenderer(componentsInChildren[i]))
					{
						componentsInChildren[i].SetPropertyBlock(null);
					}
				}
				return;
			}
			Color common = UnpackColor(packedColor.Value);
			Color color = HayRarityResolver.GetColor(Rarity);
			float reveal = ResolveRareReveal01();
			foreach (Renderer renderer in componentsInChildren)
			{
				if (!(renderer == null) && !IsBaleBindingRenderer(renderer) && !IsPackageRenderer(renderer))
				{
					ApplyRareReveal(renderer, common, color, reveal, 1.35f);
				}
			}
		}

		private void NormalizeBaleModel(Transform poseContainer)
		{
			Transform transform = ResolveBaleImportedVisual();
			if (poseContainer == null || transform == null)
			{
				return;
			}
			transform.localPosition = Vector3.zero;
			transform.localRotation = Quaternion.identity;
			transform.localScale = Vector3.one;
			Renderer[] componentsInChildren = transform.GetComponentsInChildren<Renderer>(includeInactive: true);
			if (componentsInChildren.Length != 0)
			{
				Bounds bounds = CalculateBoundsInSpace(poseContainer, componentsInChildren);
				if (bounds.size.y > Mathf.Max(bounds.size.x, bounds.size.z))
				{
					transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
					bounds = CalculateBoundsInSpace(poseContainer, componentsInChildren);
				}
				float num = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
				if (num > 0.0001f)
				{
					transform.localScale = Vector3.one * (1.25f / num);
				}
				bounds = CalculateBoundsInSpace(poseContainer, componentsInChildren);
				transform.localPosition -= bounds.center;
			}
		}

		private void RemoveLegacyBaleBindingGeometry()
		{
			if (baleVisual == null)
			{
				return;
			}
			LineRenderer[] componentsInChildren = baleVisual.GetComponentsInChildren<LineRenderer>(includeInactive: true);
			foreach (LineRenderer lineRenderer in componentsInChildren)
			{
				if (IsBaleBindingRenderer(lineRenderer))
				{
					GameObject gameObject = lineRenderer.gameObject;
					gameObject.SetActive(value: false);
					if (Application.isPlaying)
					{
						UnityEngine.Object.Destroy(gameObject);
					}
					else
					{
						UnityEngine.Object.DestroyImmediate(gameObject);
					}
				}
			}
		}

		private static bool IsBaleBindingRenderer(Renderer renderer)
		{
			if (renderer != null)
			{
				return renderer.transform.name.StartsWith("Hay Bale Binding", StringComparison.Ordinal);
			}
			return false;
		}

		private static Bounds CalculateBoundsInSpace(Transform space, Renderer[] renderers)
		{
			Bounds result = default;
			bool flag = false;
			foreach (Renderer renderer in renderers)
			{
				if (renderer == null || IsBaleBindingRenderer(renderer) || IsPackageRenderer(renderer))
				{
					continue;
				}
				Bounds localBounds = renderer.localBounds;
				Vector3 min = localBounds.min;
				Vector3 max = localBounds.max;
				for (int j = 0; j < 8; j++)
				{
					Vector3 position = new Vector3(((j & 1) == 0) ? min.x : max.x, ((j & 2) == 0) ? min.y : max.y, ((j & 4) == 0) ? min.z : max.z);
					Vector3 vector = space.InverseTransformPoint(renderer.transform.TransformPoint(position));
					if (!flag)
					{
						result = new Bounds(vector, Vector3.zero);
						flag = true;
					}
					else
					{
						result.Encapsulate(vector);
					}
				}
			}
			return result;
		}

		private void ConfigureBundlePhysics()
		{
			if (TryGetComponent<BoxCollider>(out var component))
			{
				component.center = Vector3.zero;
				component.size = new Vector3(1.25f, 0.72f, 0.82f);
			}
			if (pickupBody == null)
			{
				pickupBody = GetComponent<Rigidbody>();
			}
			if (!(pickupBody != null))
			{
				return;
			}
			pickupBody.mass = ResolveBundleMass(BundlePieceCount);
			pickupBody.linearDamping = 0.65f;
			pickupBody.angularDamping = 3.25f;
			pickupBody.maxAngularVelocity = 7f;
			pickupBody.maxDepenetrationVelocity = 2f;
			pickupBody.sleepThreshold = 0.012f;
			pickupBody.solverIterations = Mathf.Max(Physics.defaultSolverIterations, 12);
			pickupBody.solverVelocityIterations = Mathf.Max(Physics.defaultSolverVelocityIterations, 6);
			pickupBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
			NetworkManager singleton = NetworkManager.Singleton;
			pickupBody.interpolation = ((singleton == null || singleton.IsServer) ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None);
			pickupBody.ResetCenterOfMass();
			pickupBody.centerOfMass = BundleCenterOfMass;
			pickupBody.ResetInertiaTensor();
			if (singleton != null && singleton.IsServer && !base.IsHeld && !IsBalePhysicsStaged)
			{
				bool isKinematic = pickupBody.isKinematic;
				pickupBody.detectCollisions = true;
				pickupBody.useGravity = true;
				pickupBody.isKinematic = false;
				if (isKinematic)
				{
					pickupBody.WakeUp();
				}
			}
		}

		private void ConfigureGroupedPhysics()
		{
			if (IsHayBale)
			{
				ConfigureBundlePhysics();
			}
			else if (IsHayChunk)
			{
				ConfigureChunkPhysics();
			}
			else
			{
				ConfigureHandfulPhysics();
			}
		}

		private void ConfigureChunkPhysics()
		{
			if (TryGetComponent<BoxCollider>(out var component))
			{
				component.center = Vector3.zero;
				component.size = ((ToolCubeEdge > 0f) ? (Vector3.one * ToolCubeEdge) : ChunkColliderSize);
			}
			if (pickupBody == null)
			{
				pickupBody = GetComponent<Rigidbody>();
			}
			if (!(pickupBody == null))
			{
				pickupBody.mass = Mathf.Clamp((float)BundlePieceCount * 0.055f, 0.55f, 1.8f);
				pickupBody.linearDamping = 0.22f;
				pickupBody.angularDamping = 0.55f;
				pickupBody.maxAngularVelocity = 7f;
				pickupBody.maxDepenetrationVelocity = 2f;
				pickupBody.sleepThreshold = 0.007f;
				pickupBody.solverIterations = Physics.defaultSolverIterations;
				pickupBody.solverVelocityIterations = Physics.defaultSolverVelocityIterations;
				pickupBody.interpolation = RigidbodyInterpolation.None;
				pickupBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
				pickupBody.ResetCenterOfMass();
				pickupBody.ResetInertiaTensor();
			}
		}

		private void ConfigureHandfulPhysics()
		{
			if (TryGetComponent<BoxCollider>(out var component))
			{
				component.center = Vector3.zero;
				component.size = new Vector3(0.28f, 0.16f, 0.42f);
			}
			if (pickupBody == null)
			{
				pickupBody = GetComponent<Rigidbody>();
			}
			if (!(pickupBody == null))
			{
				pickupBody.mass = Mathf.Clamp((float)BundlePieceCount * 0.055f, 0.12f, 1.8f);
				pickupBody.linearDamping = 0.14f;
				pickupBody.angularDamping = 0.28f;
				pickupBody.maxAngularVelocity = 7f;
				pickupBody.maxDepenetrationVelocity = 2f;
				pickupBody.sleepThreshold = 0.007f;
				pickupBody.solverIterations = Physics.defaultSolverIterations;
				pickupBody.solverVelocityIterations = Physics.defaultSolverVelocityIterations;
				pickupBody.interpolation = RigidbodyInterpolation.None;
				pickupBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
				pickupBody.ResetCenterOfMass();
				pickupBody.ResetInertiaTensor();
			}
		}

		internal static float ResolveBundleMass(int pieceCount)
		{
			return Mathf.Clamp((float)Mathf.Max(1, pieceCount) * 0.12f, 24f, 36f);
		}

		private void ConfigureSinglePiecePhysics()
		{
			if (TryGetComponent<BoxCollider>(out var component))
			{
				component.center = Vector3.zero;
				component.size = Vector3.one;
			}
			if (pickupBody == null)
			{
				pickupBody = GetComponent<Rigidbody>();
			}
			if (pickupBody != null)
			{
				pickupBody.mass = 0.055f;
				pickupBody.linearDamping = 0.08f;
				pickupBody.angularDamping = 0.12f;
				pickupBody.maxAngularVelocity = 7f;
				pickupBody.maxDepenetrationVelocity = 3f;
				pickupBody.sleepThreshold = 0.005f;
				pickupBody.solverIterations = Physics.defaultSolverIterations;
				pickupBody.solverVelocityIterations = Physics.defaultSolverVelocityIterations;
				pickupBody.interpolation = RigidbodyInterpolation.None;
				pickupBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
				pickupBody.ResetCenterOfMass();
				pickupBody.ResetInertiaTensor();
			}
		}

		private static uint PackColor(Color color)
		{
			Color32 color2 = color;
			return (uint)(color2.r | (color2.g << 8) | (color2.b << 16) | (color2.a << 24));
		}

		private static Color UnpackColor(uint value)
		{
			return new Color32((byte)(value & 0xFF), (byte)((value >> 8) & 0xFF), (byte)((value >> 16) & 0xFF), (byte)((value >> 24) & 0xFF));
		}

		protected override void __initializeVariables()
		{
			if (compostVisible == null)
			{
				throw new Exception("HayPiecePickup.compostVisible cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			machineHay.Initialize(this);
			__nameNetworkVariable(machineHay, nameof(machineHay));
			NetworkVariableFields.Add(machineHay);
			compostVisible.Initialize(this);
			__nameNetworkVariable(compostVisible, "compostVisible");
			NetworkVariableFields.Add(compostVisible);
			if (hayProduct == null)
			{
				throw new Exception("HayPiecePickup.hayProduct cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			hayProduct.Initialize(this);
			__nameNetworkVariable(hayProduct, "hayProduct");
			NetworkVariableFields.Add(hayProduct);
			if (networkFallenChunkShape == null)
			{
				throw new Exception("HayPiecePickup.networkFallenChunkShape cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkFallenChunkShape.Initialize(this);
			__nameNetworkVariable(networkFallenChunkShape, "networkFallenChunkShape");
			NetworkVariableFields.Add(networkFallenChunkShape);
			if (networkFallenChunkFullCount == null)
			{
				throw new Exception("HayPiecePickup.networkFallenChunkFullCount cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkFallenChunkFullCount.Initialize(this);
			__nameNetworkVariable(networkFallenChunkFullCount, "networkFallenChunkFullCount");
			NetworkVariableFields.Add(networkFallenChunkFullCount);
			if (packageVisible == null)
			{
				throw new Exception("HayPiecePickup.packageVisible cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			packageVisible.Initialize(this);
			__nameNetworkVariable(packageVisible, "packageVisible");
			NetworkVariableFields.Add(packageVisible);
			if (logicalStrandIndex == null)
			{
				throw new Exception("HayPiecePickup.logicalStrandIndex cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			logicalStrandIndex.Initialize(this);
			__nameNetworkVariable(logicalStrandIndex, "logicalStrandIndex");
			NetworkVariableFields.Add(logicalStrandIndex);
			if (packedColor == null)
			{
				throw new Exception("HayPiecePickup.packedColor cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			packedColor.Initialize(this);
			__nameNetworkVariable(packedColor, "packedColor");
			NetworkVariableFields.Add(packedColor);
			if (isNeedle == null)
			{
				throw new Exception("HayPiecePickup.isNeedle cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			isNeedle.Initialize(this);
			__nameNetworkVariable(isNeedle, "isNeedle");
			NetworkVariableFields.Add(isNeedle);
			if (hayRarity == null)
			{
				throw new Exception("HayPiecePickup.hayRarity cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			hayRarity.Initialize(this);
			__nameNetworkVariable(hayRarity, "hayRarity");
			NetworkVariableFields.Add(hayRarity);
			if (bundledPieceCount == null)
			{
				throw new Exception("HayPiecePickup.bundledPieceCount cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			bundledPieceCount.Initialize(this);
			__nameNetworkVariable(bundledPieceCount, "bundledPieceCount");
			NetworkVariableFields.Add(bundledPieceCount);
			if (toolCubeEdge == null)
			{
				throw new Exception("HayPiecePickup.toolCubeEdge cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			toolCubeEdge.Initialize(this);
			__nameNetworkVariable(toolCubeEdge, "toolCubeEdge");
			NetworkVariableFields.Add(toolCubeEdge);
			if (toolHandful == null)
			{
				throw new Exception("HayPiecePickup.toolHandful cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			toolHandful.Initialize(this);
			__nameNetworkVariable(toolHandful, "toolHandful");
			NetworkVariableFields.Add(toolHandful);
			if (looseCleanupEndsAt == null)
			{
				throw new Exception("HayPiecePickup.looseCleanupEndsAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			looseCleanupEndsAt.Initialize(this);
			__nameNetworkVariable(looseCleanupEndsAt, "looseCleanupEndsAt");
			NetworkVariableFields.Add(looseCleanupEndsAt);
			if (balePhysicsStaged == null)
			{
				throw new Exception("HayPiecePickup.balePhysicsStaged cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			balePhysicsStaged.Initialize(this);
			__nameNetworkVariable(balePhysicsStaged, "balePhysicsStaged");
			NetworkVariableFields.Add(balePhysicsStaged);
			if (sourcePileSlot == null)
			{
				throw new Exception("HayPiecePickup.sourcePileSlot cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			sourcePileSlot.Initialize(this);
			__nameNetworkVariable(sourcePileSlot, "sourcePileSlot");
			NetworkVariableFields.Add(sourcePileSlot);
			if (networkWheelbarrowCarrier == null)
			{
				throw new Exception("HayPiecePickup.networkWheelbarrowCarrier cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkWheelbarrowCarrier.Initialize(this);
			__nameNetworkVariable(networkWheelbarrowCarrier, "networkWheelbarrowCarrier");
			NetworkVariableFields.Add(networkWheelbarrowCarrier);
			if (networkCargoOffset == null)
			{
				throw new Exception("HayPiecePickup.networkCargoOffset cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkCargoOffset.Initialize(this);
			__nameNetworkVariable(networkCargoOffset, "networkCargoOffset");
			NetworkVariableFields.Add(networkCargoOffset);
			if (networkCargoRotation == null)
			{
				throw new Exception("HayPiecePickup.networkCargoRotation cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkCargoRotation.Initialize(this);
			__nameNetworkVariable(networkCargoRotation, "networkCargoRotation");
			NetworkVariableFields.Add(networkCargoRotation);
			if (awaitingFirstLanding == null)
			{
				throw new Exception("HayPiecePickup.awaitingFirstLanding cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			awaitingFirstLanding.Initialize(this);
			__nameNetworkVariable(awaitingFirstLanding, "awaitingFirstLanding");
			NetworkVariableFields.Add(awaitingFirstLanding);
			if (shredderIntake == null)
			{
				throw new Exception("HayPiecePickup.shredderIntake cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			shredderIntake.Initialize(this);
			__nameNetworkVariable(shredderIntake, "shredderIntake");
			NetworkVariableFields.Add(shredderIntake);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(MachineHayThrowRpcId, HandleMachineHayThrowRpc, nameof(ThrowMachineHayServerRpc), RpcInvokePermission.Everyone);
			__registerRpc(1101375437u, __rpc_handler_1101375437, "PlayToolUnloadLandingEffectRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_1101375437(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out Vector3 value2);
				reader.ReadValueSafe(out float value3, default(FastBufferWriter.ForPrimitives));
				((HayPiecePickup)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((HayPiecePickup)target).PlayToolUnloadLandingEffectRpc(value, value2, value3);
				((HayPiecePickup)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "HayPiecePickup";
		}
	}
}
