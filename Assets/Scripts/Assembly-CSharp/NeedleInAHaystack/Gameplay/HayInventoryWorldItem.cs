using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(Rigidbody))]
	public sealed class HayInventoryWorldItem : HandheldItem
	{
		private readonly NetworkVariable<byte> networkCargoFilterExcluded = new NetworkVariable<byte>(0);

		private readonly NetworkVariable<bool> networkStorageIntakeBlocked = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<AutomationFlightState> networkAutomation = new NetworkVariable<AutomationFlightState>();

		private readonly NetworkVariable<byte> networkAutomationCargoAppearance = new NetworkVariable<byte>(0);

		private readonly NetworkVariable<Vector3> networkAutomationCargoScale = new NetworkVariable<Vector3>(new Vector3(0.025f, 0.025f, 0.32f));

		internal const double AutomationRenderDelaySeconds = 0.15;

		private AutomationFlightState lastSeenAutomation;

		private AutomationFlightState previousAutomation;

		private bool automationSeen;

		private bool hasPreviousAutomation;

		private bool automationVariantBuilt;

		private bool automationVariantPlaced;

		private HayTool automationVariantTool;

		private float preparedConveyorLength = 5.8f;

		private Vector3 preparedConveyorStart;

		private Vector3 preparedConveyorEnd;

		private readonly NetworkVariable<Vector3> networkConveyorStart = new NetworkVariable<Vector3>();

		private readonly NetworkVariable<Vector3> networkConveyorEnd = new NetworkVariable<Vector3>();

		private readonly NetworkVariable<float> networkConveyorLength = new NetworkVariable<float>(5.8f);

		private int flexiblePipeSignature;

		public static readonly int[] HopperBatchOptions = new int[9] { 25, 50, 100, 250, 500, 750, 1500, 3000, 6000 };

		public static readonly int[] HopperIntervalOptions = new int[6] { 0, 1, 5, 10, 30, 60 };

		private readonly NetworkVariable<int> networkHopperBatch = new NetworkVariable<int>(750);

		private readonly NetworkVariable<int> networkHopperInterval = new NetworkVariable<int>(0);

		private readonly NetworkVariable<int> networkSiloRelease = new NetworkVariable<int>(0);

		private float nextNeedleFloorCheck;

		private readonly NetworkVariable<ulong> networkCanvasIdentity = new NetworkVariable<ulong>(0uL);

		private Vector3 preparedPlatformSize;

		private readonly NetworkVariable<Vector3> networkPlatformSize = new NetworkVariable<Vector3>();

		private readonly NetworkVariable<bool> networkPowered = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<int> networkGeneratorSeconds = new NetworkVariable<int>(0);

		private readonly NetworkVariable<int> networkGeneratorConsumers = new NetworkVariable<int>(0);

		private readonly NetworkVariable<int> networkGeneratorHayNeeded = new NetworkVariable<int>(200);

		private readonly NetworkVariable<bool> networkGeneratorBroken = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<uint> networkPowerParent = new NetworkVariable<uint>(0u);

		private int switchAllowedFrame = -1;

		private bool switchAllowed;

		internal const byte WaterDry = 0;

		internal const byte WaterNoLake = 1;

		internal const byte WaterNoPower = 2;

		internal const byte WaterFlowing = 3;

		internal const byte OilFlowing = 4;

		internal const byte OilNoPatch = 5;

		internal const byte FluidMixed = 6;

		private readonly NetworkVariable<byte> networkWaterState = new NetworkVariable<byte>(0);

		private static readonly List<HayInventoryWorldItem> ActiveInstancesInternal = new List<HayInventoryWorldItem>(64);

		public const string VariantPrefix = "Tool Variant ";

		private readonly NetworkVariable<byte> networkTool = new NetworkVariable<byte>(1);

		private readonly NetworkVariable<uint> networkDropId = new NetworkVariable<uint>(0u);

		private readonly NetworkVariable<int> networkStoredHay = new NetworkVariable<int>(0);

		private readonly NetworkVariable<bool> networkActive = new NetworkVariable<bool>(value: false);

		private HayTool preparedTool = HayTool.Pitchfork;

		private uint preparedDropId;

		private ushort preparedStoredHay;

		private bool preparedActive;

		private byte preparedMachineState;

		private readonly NetworkVariable<byte> networkMachineState = new NetworkVariable<byte>(0);

		private byte preparedExpandedNeedleType;

		private readonly NetworkVariable<byte> networkExpandedNeedleType = new NetworkVariable<byte>(0);

		private HayTool collisionTool = HayTool.None;

		private bool conveyorVariantInitialized;

		private bool conveyorVariantActive;

		private bool shredderVariantInitialized;

		private bool shredderVariantActive;

		private readonly int[] conveyorSeamCargoIds = new int[16];

		private readonly float[] conveyorSeamCargoCueAt = new float[16];

		private int nextConveyorSeamCargoSlot;

		private const string ConveyorSeamCollisionRoot = "Conveyor Seam Colliders";

		private const string ConveyorCornerRoot = "Generated Curved Conveyor Connectors";

		private const float ConveyorCornerRefreshSeconds = 0.35f;

		private const float ConveyorCornerEndpointTolerance = 0.44f;

		private float nextConveyorCornerRefreshAt;

		private int conveyorCornerSignature = int.MinValue;

		private const string PropTextureMaterialRoot = "NeedleInAHaystack/Materials/PropTexturePass/";

		private static readonly Material[] StrongGripTierMaterials = new Material[5];

		private static Material strongGripBandMaterial;

		private static Material strongGripMarkMaterial;

		private readonly NetworkVariable<byte> networkBlueprintCount = new NetworkVariable<byte>(1);

		private int conveyorLayoutSeen = int.MinValue;

		private static int placedLayoutHash;

		private static int placedLayoutFrame = -1;

		private MaterialPropertyBlock conveyorUpgradeBlock;

		private bool needleKindPending;

		private GrassFootprintOccluder placedGrassFootprint;

		private static readonly List<Collider> placedFootprintColliders = new List<Collider>();

		internal const float DroppedPhoneScale = 1.9f;

		private readonly NetworkVariable<uint> networkSkinStyle = new NetworkVariable<uint>(0u);

		public byte CargoFilterExcluded => networkCargoFilterExcluded.Value;

		public bool StorageIntakeBlocked => networkStorageIntakeBlocked.Value;

		public AutomationFlightState Automation => networkAutomation.Value;

		public byte AutomationCargoAppearance => networkAutomationCargoAppearance.Value;

		public Vector3 AutomationCargoScale => networkAutomationCargoScale.Value;

		public Vector3 ConveyorStartTangent => networkConveyorStart.Value;

		public Vector3 ConveyorEndTangent => networkConveyorEnd.Value;

		public bool HasFlexibleConveyor => ConveyorStartTangent.sqrMagnitude > 0.01f;

		public bool HasBuiltFlexibleConveyor
		{
			get
			{
				if (HasFlexibleConveyor && ToolActive && conveyorCornerSignature != int.MinValue)
				{
					return base.transform.Find("Generated Curved Conveyor Connectors") != null;
				}
				return false;
			}
		}

		public float ConveyorLength => ConveyorLengthPolicy.Normalize(networkConveyorLength.Value);

		internal Vector3 CraneRestPose
		{
			get
			{
				if (!base.IsSpawned)
				{
					return preparedConveyorStart;
				}
				return networkConveyorStart.Value;
			}
		}

		internal Vector3 CraneSettings
		{
			get
			{
				if (!base.IsSpawned)
				{
					return preparedConveyorEnd;
				}
				return networkConveyorEnd.Value;
			}
		}

		internal bool CraneAutomatic
		{
			get
			{
				if (Tool == HayTool.Crane)
				{
					return CranePolicy.DecodeAutomatic(CraneSettings);
				}
				return false;
			}
		}

		internal uint CraneMarkerLink
		{
			get
			{
				if (!CranePolicy.IsMarker(Tool))
				{
					return 0u;
				}
				return CranePolicy.DecodeLink(CraneSettings);
			}
		}

		public float FlexiblePipeLength => networkConveyorLength.Value;

		internal bool HasFlexiblePipeSpan
		{
			get
			{
				if (Tool == HayTool.FlexiblePipe && ConveyorStartTangent.sqrMagnitude > 0.01f && float.IsFinite(FlexiblePipeLength))
				{
					return FlexiblePipeLength >= 0.15f;
				}
				return false;
			}
		}

		internal WaterNetwork.Socket[] FlexiblePipeSockets => FlexiblePipeCurve.Sockets(FlexiblePipeLength, ConveyorStartTangent, ConveyorEndTangent);

		public int HopperBatch => networkHopperBatch.Value;

		public int HopperInterval => networkHopperInterval.Value;

		public int SiloPendingRelease => networkSiloRelease.Value;

		public ulong CanvasIdentity
		{
			get
			{
				if (!base.IsSpawned)
				{
					return 0uL;
				}
				return networkCanvasIdentity.Value;
			}
		}

		public Vector3 PlatformSize => NormalizeStructureSize(Tool, base.IsSpawned ? networkPlatformSize.Value : preparedPlatformSize);

		public float BeltLiftRise
		{
			get
			{
				if (Tool != HayTool.BeltLift)
				{
					return 2f;
				}
				return PlatformSize.y;
			}
		}

		public int GeneratorSeconds => networkGeneratorSeconds.Value;

		public int GeneratorConsumers => networkGeneratorConsumers.Value;

		public int GeneratorHayNeeded => networkGeneratorHayNeeded.Value;

		public bool GeneratorBroken => networkGeneratorBroken.Value;

		public bool HasPower
		{
			get
			{
				if (FactoryPowerPolicy.RequiresPower(Tool) && !networkPowered.Value)
				{
					return false;
				}
				if (!Application.isPlaying)
				{
					return AutomationSwitchPolicy.Allows(this, ActiveInstancesInternal);
				}
				int frameCount = Time.frameCount;
				if (switchAllowedFrame != frameCount)
				{
					switchAllowedFrame = frameCount;
					switchAllowed = AutomationSwitchPolicy.Allows(this, ActiveInstancesInternal);
				}
				return switchAllowed;
			}
		}

		public bool PowerNodeActive => networkPowered.Value;

		public uint PowerParent => networkPowerParent.Value;

		public byte WaterState => networkWaterState.Value;

		public bool HasWater => networkWaterState.Value == 3;

		public bool HasOil => networkWaterState.Value == 4;

		public byte MachineState
		{
			get
			{
				if (!base.IsSpawned)
				{
					return preparedMachineState;
				}
				return networkMachineState.Value;
			}
		}

		public byte ExpandedNeedleType
		{
			get
			{
				if (!base.IsSpawned)
				{
					return preparedExpandedNeedleType;
				}
				return networkExpandedNeedleType.Value;
			}
		}

		public int NeedlePresentation => NeedleTypeCatalog.Presentation(MachineState, ExpandedNeedleType);

		public int UpgradeLevel
		{
			get
			{
				if (Tool != HayTool.FilterConveyor)
				{
					return MachineUpgradeBalance.Level(MachineState);
				}
				return 1;
			}
		}

		public HayTool Tool
		{
			get
			{
				HayTool hayTool = (base.IsSpawned ? ((HayTool)networkTool.Value) : preparedTool);
				if (!HaystackBalance.IsValidTool(hayTool))
				{
					return HayTool.Pitchfork;
				}
				return hayTool;
			}
		}

		internal ulong PressIdentity { get; private set; }

		public uint DropId
		{
			get
			{
				if (!base.IsSpawned)
				{
					return preparedDropId;
				}
				return networkDropId.Value;
			}
		}

		public int BlueprintCount => Mathf.Clamp(networkBlueprintCount.Value, 1, 20);

		public int StoredHay
		{
			get
			{
				if (!base.IsSpawned)
				{
					return preparedStoredHay;
				}
				return networkStoredHay.Value;
			}
		}

		public bool ToolActive
		{
			get
			{
				if (!base.IsSpawned)
				{
					return preparedActive;
				}
				return networkActive.Value;
			}
		}

		public override bool IsAvailableAsHandheld
		{
			get
			{
				if (Automation.Phase != 5)
				{
					return HaystackDirector.ActiveLocalDirector?.AllowsTool(Tool) ?? true;
				}
				return false;
			}
		}

		internal static IReadOnlyList<HayInventoryWorldItem> ActiveInstances => ActiveInstancesInternal;

		public override string DisplayName
		{
			get
			{
				if (Tool == HayTool.Needle)
				{
					HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
					if ((object)activeLocalDirector != null && activeLocalDirector.IsFreePlay)
					{
						return NeedleCollectionPolicy.Name(NeedlePresentation);
					}
				}
				if (!ToolActive)
				{
					return HayToolNames.DisplayName(Tool);
				}
				if (Tool != HayTool.Conveyor)
				{
					if (Tool != HayTool.Shredder)
					{
						if (!AutomationBalance.IsBlueprint(Tool))
						{
							return HayToolNames.DisplayName(Tool);
						}
						return AutomationBalance.Name(Tool);
					}
					return "Hay Shredder";
				}
				return "Conveyor Belt";
			}
		}

		public uint SkinStyle => networkSkinStyle.Value;

		internal void SetCargoFilterServer(byte excluded)
		{
			if (base.IsServer && base.IsSpawned && AutomationCargoFilter.IsConfigurable(Tool))
			{
				networkCargoFilterExcluded.Value = AutomationCargoFilter.Normalize(excluded);
			}
		}

		internal void SetStorageIntakeBlockedServer(bool blocked)
		{
			if (base.IsServer && base.IsSpawned)
			{
				networkStorageIntakeBlocked.Value = blocked;
			}
		}

		public AutomationFlightState PresentedAutomation(out double renderTime)
		{
			double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : 0.0);
			AutomationFlightState value = networkAutomation.Value;
			if (base.IsServer || !base.IsSpawned)
			{
				renderTime = num;
				return value;
			}
			if (!automationSeen)
			{
				lastSeenAutomation = value;
				automationSeen = true;
			}
			else if (!value.Equals(lastSeenAutomation))
			{
				previousAutomation = lastSeenAutomation;
				hasPreviousAutomation = true;
				lastSeenAutomation = value;
			}
			renderTime = num - 0.15;
			if (!hasPreviousAutomation || !(value.Started > renderTime))
			{
				return value;
			}
			return previousAutomation;
		}

		public void SetAutomationServer(AutomationFlightState state)
		{
			if (base.IsSpawned && base.IsServer)
			{
				if (AlphaNetworking.On && !networkAutomation.IsDirty() && AlphaAutomationRoutes.IsRedundantRestart(Tool, networkAutomation.Value, in state))
				{
					networkAutomation.Value = state;
					networkAutomation.ResetDirty();
					AlphaAutomationRoutes.SuppressedRestarts++;
				}
				else
				{
					networkAutomation.Value = state;
				}
			}
		}

		public void SetAutomationCargoServer(int count, byte appearance = 0, Vector3 scale = default(Vector3))
		{
			if (base.IsSpawned && base.IsServer)
			{
				networkStoredHay.Value = Mathf.Max(0, count);
				networkAutomationCargoAppearance.Value = appearance;
				networkAutomationCargoScale.Value = scale;
			}
		}

		private void EnsureAutomationVariant()
		{
			if (automationVariantBuilt && automationVariantPlaced == ToolActive && automationVariantTool == Tool)
			{
				return;
			}
			Transform transform = base.transform.Find("Tool Variant " + Tool);
			if (transform != null)
			{
				transform.gameObject.SetActive(value: false);
				transform.name = "Retired automation";
				RetireAutomationVisual(transform.gameObject);
			}
			GameObject gameObject = global::RecoveryArt.LoadModel(AutomationBalance.Resource(Tool));
			GameObject gameObject2 = ((ToolActive && Tool == HayTool.Joiner) ? AutomationExpansionVisuals.CreateJoiner() : ((ToolActive && Tool == HayTool.FilterConveyor) ? FilterConveyorPolicy.CreateVisual() : ((ToolActive && Tool == HayTool.ConveyorTJunction) ? ConveyorBeltVisualFactory.CreateTJunctionVisual() : ((ToolActive && Tool == HayTool.FlexiblePipe) ? new GameObject("Flexible pipe") : ((ToolActive && gameObject != null) ? UnityEngine.Object.Instantiate(gameObject) : ((ToolActive && AutomationExpansionVisuals.Supports(Tool)) ? AutomationExpansionVisuals.Create(Tool) : ConveyorBeltVisualFactory.CreateFoldedBlueprintVisual()))))));
			gameObject2.name = "Tool Variant " + Tool;
			gameObject2.transform.SetParent(base.transform, worldPositionStays: false);
			if (ToolActive)
			{
				AutomationBalance.ScalePlacedModel(Tool, gameObject2.transform);
			}
			if (ToolActive && Tool == HayTool.Platform)
			{
				gameObject2.AddComponent<PlatformDimensions>().Apply(PlatformSize);
			}
			if (ToolActive && Tool == HayTool.Bridge)
			{
				BridgeGeometry component = gameObject2.GetComponent<BridgeGeometry>();
				if (component != null)
				{
					component.Apply(PlatformSize);
				}
			}
			if (ToolActive && Tool == HayTool.Ladder)
			{
				gameObject2.transform.localScale = LadderSpan.VisualScale(PlatformSize);
				LadderSpanGeometry ladderSpanGeometry = gameObject2.GetComponent<LadderSpanGeometry>();
				if (ladderSpanGeometry == null)
				{
					ladderSpanGeometry = gameObject2.AddComponent<LadderSpanGeometry>();
				}
				ladderSpanGeometry.Configure(PlatformSize, preview: false);
			}
			if (ToolActive)
			{
				MachineRemakes.Dress(Tool, gameObject2, placed: true);
			}
			if (ToolActive && Tool == HayTool.BeltLift)
			{
				BeltLiftGeometry.Ensure(gameObject2, solid: true).Apply(BeltLiftRise);
			}
			if (ToolActive && Tool == HayTool.BeltLift)
			{
				BeltLiftDirection.PresentBelt(gameObject2, BeltLiftDirection.IsDown(this));
			}
			if (ToolActive && (FactoryPowerPolicy.RequiresPower(Tool) || FactoryPowerPolicy.IsNode(Tool)))
			{
				gameObject2.AddComponent<PowerMachinePresentation>().Configure(this);
			}
			automationVariantBuilt = true;
			automationVariantPlaced = ToolActive;
			automationVariantTool = Tool;
			if (ToolActive && AutomationBalance.IsHarvester(Tool) && Tool != HayTool.RobotVacuum && Tool != HayTool.Clutcher && Tool != HayTool.Crane)
			{
				gameObject2.AddComponent<AutomationMachinePresentation>().Configure(this);
			}
			if (ToolActive && Tool == HayTool.Clutcher)
			{
				gameObject2.AddComponent<ClutcherPresentation>().Configure(this);
			}
			if (ToolActive && Tool == HayTool.RobotVacuum)
			{
				gameObject2.AddComponent<RobotVacuumPresentation>().Configure(this);
			}
			if (ToolActive && FactoryCatalog.IsMachine(Tool))
			{
				gameObject2.AddComponent<FactoryMachinePresentation>().Configure(this);
			}
			if (ToolActive && Tool == HayTool.Ladder)
			{
				gameObject2.AddComponent<BlueprintLadder>().Configure(this);
			}
			if (ToolActive && Tool == HayTool.Cannon)
			{
				gameObject2.AddComponent<CannonPresentation>().Configure(this);
			}
			if (ToolActive && Tool == HayTool.AutomationSwitch)
			{
				gameObject2.AddComponent<AutomationSwitchPresentation>().Configure(this);
			}
			if (ToolActive && Tool == HayTool.ConveyorDetector && GetComponent<ConveyorDetectorSignal>() == null)
			{
				base.gameObject.AddComponent<ConveyorDetectorSignal>();
			}
			ConveyorDetectorHayPassThrough conveyorDetectorHayPassThrough = GetComponent<ConveyorDetectorHayPassThrough>();
			if (ToolActive && Tool == HayTool.ConveyorDetector)
			{
				if (conveyorDetectorHayPassThrough == null)
				{
					conveyorDetectorHayPassThrough = base.gameObject.AddComponent<ConveyorDetectorHayPassThrough>();
				}
				conveyorDetectorHayPassThrough.Configure(this, gameObject2);
			}
			else if (conveyorDetectorHayPassThrough != null)
			{
				conveyorDetectorHayPassThrough.enabled = false;
			}
		}

		internal void RebuildAutomationVisual()
		{
			if (Tool == HayTool.Shredder)
			{
				shredderVariantInitialized = false;
				EnsureShredderVariant(ToolActive);
				ConfigureShredderPhysics(ToolActive);
			}
			else
			{
				automationVariantBuilt = false;
				EnsureAutomationVariant();
				ConfigureAutomationPhysics();
			}
		}

		private void ConfigureAutomationPhysics()
		{
			Transform transform = base.transform.Find("Accurate Needle Item Collision");
			if (transform != null)
			{
				transform.gameObject.SetActive(value: false);
				RetireAutomationVisual(transform.gameObject);
			}
			if (base.PickupCollider is BoxCollider boxCollider)
			{
				boxCollider.center = (ToolActive ? new Vector3(0f, 0.15f, 0f) : ConveyorBeltVisualFactory.FoldedBlueprintColliderCenter);
				boxCollider.size = (ToolActive ? new Vector3(1.1f, 0.3f, 1.1f) : ConveyorBeltVisualFactory.FoldedBlueprintColliderSize);
				if (ToolActive && Tool == HayTool.RobotArm)
				{
					boxCollider.center *= 1.75f;
					boxCollider.size *= 1.75f;
				}
				if (ToolActive && Tool == HayTool.Cannon)
				{
					boxCollider.center = new Vector3(0f, 0.45f, 0f);
					boxCollider.size = new Vector3(1.5f, 0.9f, 1.8f);
				}
				boxCollider.isTrigger = ToolActive && Tool == HayTool.Drone;
				boxCollider.enabled = !base.IsSpawned || !ToolActive || (Tool != HayTool.Clutcher && Tool != HayTool.Cannon && Tool != HayTool.RobotArm && Tool != HayTool.RobotVacuum && Tool != HayTool.ConveyorDetector && Tool != HayTool.Ladder && !FactoryCatalog.IsFactoryItem(Tool) && !CranePolicy.IsCranePart(Tool));
			}
			if (base.Body != null && (!base.IsSpawned || base.IsServer))
			{
				if (ToolActive && !base.Body.isKinematic)
				{
					base.Body.linearVelocity = Vector3.zero;
					base.Body.angularVelocity = Vector3.zero;
				}
				base.Body.isKinematic = ToolActive;
				base.Body.useGravity = !ToolActive;
				base.Body.mass = (ToolActive ? 65f : 1.4f);
			}
			Transform transform2 = base.transform.Find("Tool Variant " + Tool);
			MachineRemakeView machineRemakeView = ((transform2 != null) ? transform2.GetComponent<MachineRemakeView>() : null);
			if (!(transform2 != null))
			{
				return;
			}
			MeshCollider[] componentsInChildren = transform2.GetComponentsInChildren<MeshCollider>(includeInactive: true);
			foreach (MeshCollider meshCollider in componentsInChildren)
			{
				if (!meshCollider.convex && (machineRemakeView == null || !machineRemakeView.IsRetired(meshCollider)))
				{
					meshCollider.enabled = ToolActive && base.IsSpawned && (Tool != HayTool.Ladder || !LadderSpan.IsDynamic(PlatformSize));
					HayTool tool = Tool;
					if (tool == HayTool.Splitter || tool == HayTool.Joiner)
					{
						meshCollider.sharedMaterial = ConveyorContinuousDeck.DeckMaterial;
					}
				}
			}
		}

		private static void RetireAutomationVisual(GameObject value)
		{
			if (Application.isPlaying)
			{
				UnityEngine.Object.Destroy(value);
			}
			else
			{
				UnityEngine.Object.DestroyImmediate(value);
			}
		}

		public Vector3 ConveyorSurface(float t)
		{
			if (!HasFlexibleConveyor)
			{
				return base.transform.TransformPoint(0f, 0.44f, Mathf.Lerp(-2.9f, 2.9f, t));
			}
			return base.transform.position + base.transform.rotation * FlexibleConveyorCurve.Point(ConveyorLength, ConveyorStartTangent, ConveyorEndTangent, t);
		}

		public Vector3 ConveyorTangent(float t)
		{
			if (!HasFlexibleConveyor)
			{
				return base.transform.forward;
			}
			return base.transform.rotation * FlexibleConveyorCurve.Tangent(ConveyorLength, ConveyorStartTangent, ConveyorEndTangent, t);
		}

		internal float NearestConveyorSurfaceParameter(Vector3 point)
		{
			float result = 0f;
			float num = float.PositiveInfinity;
			Vector3 vector = ConveyorSurface(0f);
			for (int i = 1; i <= 32; i++)
			{
				Vector3 vector2 = ConveyorSurface((float)i / 32f);
				Vector3 vector3 = vector2 - vector;
				float num2 = ((vector3.sqrMagnitude > 1E-06f) ? Mathf.Clamp01(Vector3.Dot(point - vector, vector3) / vector3.sqrMagnitude) : 0f);
				float sqrMagnitude = (point - (vector + vector3 * num2)).sqrMagnitude;
				if (sqrMagnitude < num)
				{
					num = sqrMagnitude;
					result = ((float)(i - 1) + num2) / 32f;
				}
				vector = vector2;
			}
			return result;
		}

		internal void PrepareConveyorLength(float length, Vector3 start = default(Vector3), Vector3 end = default(Vector3))
		{
			preparedConveyorLength = ConveyorLengthPolicy.Normalize(length);
			preparedConveyorStart = start;
			preparedConveyorEnd = end;
			if (base.IsSpawned && base.IsServer)
			{
				ApplyPreparedConveyorState();
			}
		}

		private void ApplyPreparedConveyorState()
		{
			networkConveyorLength.Value = preparedConveyorLength;
			networkConveyorStart.Value = preparedConveyorStart;
			networkConveyorEnd.Value = preparedConveyorEnd;
		}

		private void ConveyorTangentChanged(Vector3 before, Vector3 after)
		{
			ApplyConveyorLength();
		}

		private void ApplyConveyorLength(float previous = 0f, float current = 0f)
		{
			if (Tool == HayTool.Conveyor)
			{
				base.transform.localScale = (ToolActive ? new Vector3(1f, 1f, ConveyorLength / 5.8f) : Vector3.one);
				conveyorCornerSignature = int.MinValue;
				if (base.IsSpawned && HasFlexibleConveyor)
				{
					RefreshGeneratedConveyorCorners();
				}
				RefreshNearbyConveyorConnections();
			}
		}

		internal void PrepareCraneState(Vector3 rest, Vector3 settings)
		{
			preparedConveyorStart = (CranePolicy.IsFinite(rest) ? rest : Vector3.zero);
			preparedConveyorEnd = (CranePolicy.IsFinite(settings) ? settings : Vector3.zero);
			if (base.IsSpawned && base.IsServer)
			{
				networkConveyorStart.Value = preparedConveyorStart;
				networkConveyorEnd.Value = preparedConveyorEnd;
			}
		}

		internal void SetCraneRestPoseServer(Vector3 pose)
		{
			if (base.IsServer && base.IsSpawned && CranePolicy.IsFinite(pose) && !((networkConveyorStart.Value - pose).sqrMagnitude < 0.0001f))
			{
				networkConveyorStart.Value = pose;
			}
		}

		internal void SetCraneSettingsServer(Vector3 settings)
		{
			if (base.IsServer && base.IsSpawned && CranePolicy.IsFinite(settings) && !(networkConveyorEnd.Value == settings))
			{
				networkConveyorEnd.Value = settings;
			}
		}

		internal void PrepareFlexiblePipe(float length, Vector3 start, Vector3 end)
		{
			preparedConveyorLength = length;
			preparedConveyorStart = start;
			preparedConveyorEnd = end;
			if (base.IsSpawned && base.IsServer)
			{
				ApplyPreparedConveyorState();
			}
		}

		private void RefreshFlexiblePipeHose()
		{
			bool flag = ToolActive && !base.IsHeld && HasFlexiblePipeSpan;
			int num = (flag ? ((FlexiblePipeLength.GetHashCode() * 31 + ConveyorStartTangent.GetHashCode() * 17 + ConveyorEndTangent.GetHashCode()) | 1) : 0);
			Transform transform = base.transform.Find("Flexible pipe hose");
			if (num != flexiblePipeSignature || transform != null != flag)
			{
				flexiblePipeSignature = num;
				if (transform != null)
				{
					transform.name = "Retired hose";
					transform.gameObject.SetActive(value: false);
					UnityEngine.Object.Destroy(transform.gameObject);
				}
				if (flag)
				{
					FlexiblePipeCurve.Build(base.transform, FlexiblePipeLength, ConveyorStartTangent, ConveyorEndTangent, ghost: false, valid: true);
				}
			}
		}

		internal void SetSiloReleaseServer(int amount)
		{
			if (base.IsServer && base.IsSpawned && Tool == HayTool.StorageSilo)
			{
				networkSiloRelease.Value = Mathf.Max(0, amount);
			}
		}

		internal void SetHopperSettingsServer(int batch, int interval)
		{
			if (base.IsServer && base.IsSpawned && Tool == HayTool.Hopper)
			{
				networkHopperBatch.Value = ((Array.IndexOf(HopperBatchOptions, batch) >= 0) ? batch : 750);
				networkHopperInterval.Value = ((Array.IndexOf(HopperIntervalOptions, interval) >= 0) ? interval : 0);
			}
		}

		private int RebuildNeedleCollision(Transform visual)
		{
			MeshFilter componentInChildren = visual.GetComponentInChildren<MeshFilter>();
			if (componentInChildren == null || componentInChildren.sharedMesh == null)
			{
				return 0;
			}
			AccurateNeedleItemColliders.Clear(base.gameObject, base.PickupCollider, restoreSolidEnvelope: false);
			GameObject gameObject = new GameObject("Accurate Needle Item Collision");
			gameObject.layer = base.gameObject.layer;
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			Bounds bounds = componentInChildren.sharedMesh.bounds;
			Matrix4x4 matrix4x = base.transform.worldToLocalMatrix * componentInChildren.transform.localToWorldMatrix;
			Bounds bounds2 = new Bounds(matrix4x.MultiplyPoint3x4(bounds.center), Vector3.zero);
			for (int i = 0; i < 8; i++)
			{
				bounds2.Encapsulate(matrix4x.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents, new Vector3(((i & 1) != 0) ? 1 : (-1), ((i & 2) != 0) ? 1 : (-1), ((i & 4) != 0) ? 1 : (-1)))));
			}
			BoxCollider boxCollider = gameObject.AddComponent<BoxCollider>();
			boxCollider.center = bounds2.center;
			boxCollider.size = Vector3.Max(bounds2.size, Vector3.one * 0.025f);
			boxCollider.sharedMaterial = base.PickupCollider.sharedMaterial;
			base.PickupCollider.isTrigger = true;
			if (base.PickupCollider is BoxCollider boxCollider2)
			{
				boxCollider2.center = bounds2.center;
				boxCollider2.size = Vector3.Max(bounds2.size + Vector3.one * 0.12f, Vector3.one * 0.2f);
			}
			if (base.Body != null)
			{
				base.Body.ResetCenterOfMass();
				base.Body.ResetInertiaTensor();
			}
			return 1;
		}

		protected override void OnServerFixedUpdate()
		{
			base.OnServerFixedUpdate();
			if (Tool == HayTool.Needle && !base.IsHeld && !(base.Body == null) && !base.Body.isKinematic && !(Time.unscaledTime < nextNeedleFloorCheck))
			{
				nextNeedleFloorCheck = Time.unscaledTime + 0.25f;
				Vector3 position = base.Body.position;
				if (HaystackDirector.TrySampleRescueTerrain(position, out var ground, requireFlat: false) && !(position.y >= ground.y - 0.08f))
				{
					base.Body.linearVelocity = Vector3.zero;
					base.Body.angularVelocity = Vector3.zero;
					base.Body.position = ground + Vector3.up * 0.2f;
					base.Body.rotation = Quaternion.Euler(0f, base.transform.eulerAngles.y, 0f);
					base.transform.SetPositionAndRotation(base.Body.position, base.Body.rotation);
					NetworkPoseSnap.SnapIfPresent(base.gameObject);
				}
			}
		}

		internal void SetCanvasIdentityServer(ulong identity)
		{
			if (!base.IsSpawned || base.IsServer)
			{
				PressIdentity = identity;
				if (base.IsSpawned && networkCanvasIdentity.Value != identity)
				{
					networkCanvasIdentity.Value = identity;
				}
			}
		}

		internal void PreparePlatformSize(Vector3 size, bool ladder = false)
		{
			preparedPlatformSize = (ladder ? LadderSpan.Normalize(size) : PlatformDimensions.Normalize(size));
		}

		internal void PrepareBridgeSize(Vector3 size)
		{
			preparedPlatformSize = BridgeSpan.Normalize(size);
		}

		internal void PrepareBeltLiftRise(Vector3 size)
		{
			preparedPlatformSize = BeltLiftSpan.Normalize(size);
		}

		internal Vector3 FactoryPort(int index)
		{
			if (Tool != HayTool.BeltLift)
			{
				return FactoryCatalog.Port(Tool, index);
			}
			return BeltLiftSpan.Port(index, BeltLiftRise);
		}

		private static Vector3 NormalizeStructureSize(HayTool tool, Vector3 size)
		{
			return tool switch
			{
				HayTool.Ladder => LadderSpan.Normalize(size), 
				HayTool.Bridge => BridgeSpan.Normalize(size), 
				HayTool.BeltLift => BeltLiftSpan.Normalize(size), 
				_ => PlatformDimensions.Normalize(size), 
			};
		}

		private void PlatformSizeChanged(Vector3 before, Vector3 after)
		{
			if (Tool == HayTool.BeltLift)
			{
				Transform transform = base.transform.Find("Tool Variant " + HayTool.BeltLift);
				if (ToolActive && transform != null)
				{
					BeltLiftGeometry.Ensure(transform.gameObject, solid: true).Apply(BeltLiftRise);
				}
				if (ToolActive && transform != null)
				{
					BeltLiftDirection.PresentBelt(transform.gameObject, BeltLiftDirection.IsDown(this));
				}
				return;
			}
			if (Tool == HayTool.Bridge)
			{
				Transform transform2 = base.transform.Find("Tool Variant " + HayTool.Bridge);
				if (ToolActive && transform2 != null)
				{
					transform2.GetComponent<BridgeGeometry>()?.Apply(PlatformSize);
				}
				return;
			}
			Transform transform3 = base.transform.Find("Tool Variant " + HayTool.Platform);
			if (Tool == HayTool.Platform && ToolActive && !(transform3 == null))
			{
				PlatformDimensions platformDimensions = transform3.GetComponent<PlatformDimensions>();
				if (platformDimensions == null)
				{
					platformDimensions = transform3.gameObject.AddComponent<PlatformDimensions>();
				}
				platformDimensions.Apply(PlatformSize);
			}
		}

		internal void SetGeneratorConsumersServer(int count)
		{
			if (base.IsServer && base.IsSpawned)
			{
				networkGeneratorConsumers.Value = count;
			}
		}

		internal void SetGeneratorHayNeededServer(int amount)
		{
			if (base.IsServer && base.IsSpawned)
			{
				networkGeneratorHayNeeded.Value = amount;
			}
		}

		internal void SetGeneratorSecondsServer(int seconds)
		{
			if (base.IsServer && base.IsSpawned)
			{
				networkGeneratorSeconds.Value = seconds;
			}
		}

		internal void SetGeneratorBrokenServer(bool value)
		{
			if (base.IsServer && base.IsSpawned)
			{
				networkGeneratorBroken.Value = value;
			}
		}

		internal void SetPowerServer(bool powered, uint parent = 0u)
		{
			if (base.IsServer && base.IsSpawned)
			{
				networkPowered.Value = powered;
				networkPowerParent.Value = parent;
			}
		}

		internal void SetWaterStateServer(byte state)
		{
			if (base.IsServer && base.IsSpawned && networkWaterState.Value != state)
			{
				networkWaterState.Value = state;
			}
		}

		public void SetExpandedNeedleTypeServer(byte type)
		{
			if (!base.IsSpawned || base.IsServer)
			{
				preparedExpandedNeedleType = (byte)((Tool == HayTool.Needle) ? type : 0);
				if (base.IsSpawned)
				{
					networkExpandedNeedleType.Value = preparedExpandedNeedleType;
				}
			}
		}

		public void SetMachineStateServer(byte state)
		{
			if (!base.IsSpawned || base.IsServer)
			{
				preparedMachineState = MachineUpgradeBalance.Normalize(Tool, state);
				if (base.IsSpawned)
				{
					networkMachineState.Value = preparedMachineState;
				}
			}
		}

		internal void SetPressIdentity(ulong identity)
		{
			PressIdentity = ((identity != 0L) ? identity : BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0));
			if (PressIdentity == 0L)
			{
				PressIdentity = 1uL;
			}
		}

		internal void SetBlueprintCountServer(int count)
		{
			if (base.IsServer)
			{
				networkBlueprintCount.Value = (byte)Mathf.Clamp(count, 1, 20);
			}
		}

		protected override void Awake()
		{
			base.Awake();
			base.transform.localScale = Vector3.one;
			ApplyVariant();
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			base.transform.localScale = Vector3.one;
			if (TryGetComponent<NetworkTransform>(out var component) && !component.SwitchTransformSpaceWhenParented)
			{
				component.UseUnreliableDeltas = true;
			}
			if (!ActiveInstancesInternal.Contains(this))
			{
				ActiveInstancesInternal.Add(this);
			}
			if (base.IsServer)
			{
				ApplyPreparedConveyorState();
				networkPlatformSize.Value = preparedPlatformSize;
				networkTool.Value = (byte)preparedTool;
				networkDropId.Value = preparedDropId;
				networkStoredHay.Value = preparedStoredHay;
				networkMachineState.Value = preparedMachineState;
				networkExpandedNeedleType.Value = preparedExpandedNeedleType;
				networkActive.Value = preparedActive && (preparedTool == HayTool.Vacuum || HaystackBalance.IsConstructableTool(preparedTool));
			}
			NetworkVariable<byte> networkVariable = networkTool;
			networkVariable.OnValueChanged = (NetworkVariable<byte>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<byte>.OnValueChangedDelegate(HandleToolChanged));
			NetworkVariable<bool> networkVariable2 = networkActive;
			networkVariable2.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable2.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleActiveChanged));
			NetworkVariable<byte> networkVariable3 = networkMachineState;
			networkVariable3.OnValueChanged = (NetworkVariable<byte>.OnValueChangedDelegate)Delegate.Combine(networkVariable3.OnValueChanged, new NetworkVariable<byte>.OnValueChangedDelegate(HandleMachineStateChanged));
			NetworkVariable<byte> networkVariable4 = networkExpandedNeedleType;
			networkVariable4.OnValueChanged = (NetworkVariable<byte>.OnValueChangedDelegate)Delegate.Combine(networkVariable4.OnValueChanged, new NetworkVariable<byte>.OnValueChangedDelegate(HandleExpandedNeedleTypeChanged));
			NetworkVariable<float> networkVariable5 = networkConveyorLength;
			networkVariable5.OnValueChanged = (NetworkVariable<float>.OnValueChangedDelegate)Delegate.Combine(networkVariable5.OnValueChanged, new NetworkVariable<float>.OnValueChangedDelegate(ApplyConveyorLength));
			NetworkVariable<Vector3> networkVariable6 = networkPlatformSize;
			networkVariable6.OnValueChanged = (NetworkVariable<Vector3>.OnValueChangedDelegate)Delegate.Combine(networkVariable6.OnValueChanged, new NetworkVariable<Vector3>.OnValueChangedDelegate(PlatformSizeChanged));
			NetworkVariable<Vector3> networkVariable7 = networkConveyorStart;
			networkVariable7.OnValueChanged = (NetworkVariable<Vector3>.OnValueChangedDelegate)Delegate.Combine(networkVariable7.OnValueChanged, new NetworkVariable<Vector3>.OnValueChangedDelegate(ConveyorTangentChanged));
			NetworkVariable<Vector3> networkVariable8 = networkConveyorEnd;
			networkVariable8.OnValueChanged = (NetworkVariable<Vector3>.OnValueChangedDelegate)Delegate.Combine(networkVariable8.OnValueChanged, new NetworkVariable<Vector3>.OnValueChangedDelegate(ConveyorTangentChanged));
			ApplyVariant();
			ApplyConveyorLength();
			PlatformSizeChanged(Vector3.zero, networkPlatformSize.Value);
			if (base.IsServer)
			{
				HaystackDirector.ForWorldTool(DropId, server: true)?.RegisterWorldToolServer(this);
			}
			BeginSkinPresentation();
			RefreshNearbyConveyorConnections();
			PlacementBuildIn.OnSpawned(this);
		}

		public override void OnNetworkDespawn()
		{
			if (base.IsServer && Tool == HayTool.Cannon)
			{
				HaystackDirector.ForWorldTool(DropId, server: true)?.ReleaseCannonServer(this, fire: false);
			}
			if (base.IsServer && Tool == HayTool.Bench)
			{
				HaystackDirector.StandEveryoneFromBenchServer(this);
			}
			EndSkinPresentation();
			NetworkVariable<float> networkVariable = networkConveyorLength;
			networkVariable.OnValueChanged = (NetworkVariable<float>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<float>.OnValueChangedDelegate(ApplyConveyorLength));
			NetworkVariable<Vector3> networkVariable2 = networkPlatformSize;
			networkVariable2.OnValueChanged = (NetworkVariable<Vector3>.OnValueChangedDelegate)Delegate.Remove(networkVariable2.OnValueChanged, new NetworkVariable<Vector3>.OnValueChangedDelegate(PlatformSizeChanged));
			NetworkVariable<Vector3> networkVariable3 = networkConveyorStart;
			networkVariable3.OnValueChanged = (NetworkVariable<Vector3>.OnValueChangedDelegate)Delegate.Remove(networkVariable3.OnValueChanged, new NetworkVariable<Vector3>.OnValueChangedDelegate(ConveyorTangentChanged));
			NetworkVariable<Vector3> networkVariable4 = networkConveyorEnd;
			networkVariable4.OnValueChanged = (NetworkVariable<Vector3>.OnValueChangedDelegate)Delegate.Remove(networkVariable4.OnValueChanged, new NetworkVariable<Vector3>.OnValueChangedDelegate(ConveyorTangentChanged));
			ActiveInstancesInternal.Remove(this);
			DestroyGeneratedConveyorCorners();
			RefreshNearbyConveyorConnections();
			NetworkVariable<byte> networkVariable5 = networkTool;
			networkVariable5.OnValueChanged = (NetworkVariable<byte>.OnValueChangedDelegate)Delegate.Remove(networkVariable5.OnValueChanged, new NetworkVariable<byte>.OnValueChangedDelegate(HandleToolChanged));
			NetworkVariable<bool> networkVariable6 = networkActive;
			networkVariable6.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable6.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleActiveChanged));
			NetworkVariable<byte> networkVariable7 = networkMachineState;
			networkVariable7.OnValueChanged = (NetworkVariable<byte>.OnValueChangedDelegate)Delegate.Remove(networkVariable7.OnValueChanged, new NetworkVariable<byte>.OnValueChangedDelegate(HandleMachineStateChanged));
			NetworkVariable<byte> networkVariable8 = networkExpandedNeedleType;
			networkVariable8.OnValueChanged = (NetworkVariable<byte>.OnValueChangedDelegate)Delegate.Remove(networkVariable8.OnValueChanged, new NetworkVariable<byte>.OnValueChangedDelegate(HandleExpandedNeedleTypeChanged));
			if (base.IsServer)
			{
				HaystackDirector.ForWorldTool(DropId, server: true)?.UnregisterWorldToolServer(this);
			}
			base.OnNetworkDespawn();
		}

		public override void OnDestroy()
		{
			ActiveInstancesInternal.Remove(this);
			DestroyGeneratedConveyorCorners();
			base.OnDestroy();
		}

		private void LateUpdate()
		{
			if (!Application.isPlaying || !base.IsSpawned)
			{
				return;
			}
			if (needleKindPending)
			{
				ApplyNeedleKindVisual();
			}
			if (Tool == HayTool.FlexiblePipe)
			{
				RefreshFlexiblePipeHose();
			}
			else if (Tool == HayTool.Conveyor && ToolActive && !(Time.unscaledTime < nextConveyorCornerRefreshAt))
			{
				nextConveyorCornerRefreshAt = Time.unscaledTime + 0.35f;
				int num = PlacedStructureLayoutHash();
				if (num != conveyorLayoutSeen || conveyorCornerSignature == int.MinValue)
				{
					conveyorLayoutSeen = num;
					RefreshGeneratedConveyorCorners();
				}
			}
		}

		private static int PlacedStructureLayoutHash()
		{
			if (Time.frameCount == placedLayoutFrame)
			{
				return placedLayoutHash;
			}
			placedLayoutFrame = Time.frameCount;
			int num = 17;
			int num2 = 0;
			for (int i = 0; i < ActiveInstancesInternal.Count; i++)
			{
				HayInventoryWorldItem hayInventoryWorldItem = ActiveInstancesInternal[i];
				if (hayInventoryWorldItem == null || !hayInventoryWorldItem.IsSpawned || !hayInventoryWorldItem.ToolActive)
				{
					continue;
				}
				HayTool tool = hayInventoryWorldItem.Tool;
				if (tool != HayTool.Drone && tool != HayTool.RobotVacuum)
				{
					Transform transform = hayInventoryWorldItem.transform;
					num = num * 31 + hayInventoryWorldItem.GetInstanceID();
					num = num * 31 + transform.position.GetHashCode();
					num = num * 31 + transform.rotation.GetHashCode();
					if (hayInventoryWorldItem.Tool == HayTool.Conveyor)
					{
						num = num * 31 + hayInventoryWorldItem.ConveyorLength.GetHashCode();
						num = num * 31 + hayInventoryWorldItem.ConveyorStartTangent.GetHashCode();
						num = num * 31 + hayInventoryWorldItem.ConveyorEndTangent.GetHashCode();
					}
					num2++;
				}
			}
			placedLayoutHash = num * 31 + num2;
			return placedLayoutHash;
		}

		public void PrepareServer(HayTool tool, uint dropId, ushort storedHay = 0, bool active = false)
		{
			PrepareWithMachineStateServer(tool, dropId, storedHay, active, 0);
		}

		public void PrepareWithMachineStateServer(HayTool tool, uint dropId, ushort storedHay, bool active, byte machineState)
		{
			PrepareWithNeedleKindServer(tool, dropId, storedHay, active, machineState, 0);
		}

		public void PrepareWithNeedleKindServer(HayTool tool, uint dropId, ushort storedHay, bool active, byte machineState, byte expandedNeedleType)
		{
			if (!HaystackBalance.IsValidTool(tool) || tool == HayTool.Hands || tool == HayTool.Wheelbarrow || tool == HayTool.Bucket)
			{
				tool = HayTool.Pitchfork;
			}
			preparedTool = tool;
			preparedDropId = dropId;
			preparedMachineState = MachineUpgradeBalance.Normalize(tool, machineState);
			preparedExpandedNeedleType = (byte)((tool == HayTool.Needle) ? expandedNeedleType : 0);
			preparedStoredHay = storedHay;
			preparedActive = active && (tool == HayTool.Vacuum || HaystackBalance.IsConstructableTool(tool));
			if (base.IsSpawned)
			{
				networkTool.Value = (byte)preparedTool;
				networkDropId.Value = preparedDropId;
				networkStoredHay.Value = preparedStoredHay;
				networkMachineState.Value = preparedMachineState;
				networkExpandedNeedleType.Value = preparedExpandedNeedleType;
				networkActive.Value = preparedActive;
			}
			ApplyVariant();
		}

		public override bool TryPrimaryUseOwner(HandheldItemController holder)
		{
			return false;
		}

		protected override bool CanPickupServer(HandheldItemController holder, HandSide hand, out string rejection)
		{
			rejection = "This item belongs in the hotbar";
			return false;
		}

		private void HandleExpandedNeedleTypeChanged(byte previous, byte current)
		{
			ApplyNeedleKindVisual();
		}

		private void ApplyNeedleKindVisual()
		{
			needleKindPending = false;
			if (Tool != HayTool.Needle)
			{
				return;
			}
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (activeLocalDirector == null || !activeLocalDirector.IsSpawned)
			{
				needleKindPending = true;
			}
			else if (activeLocalDirector.IsFreePlay)
			{
				Transform transform = base.transform.Find("Tool Variant " + HayTool.Needle);
				if (transform != null)
				{
					NeedleRarityVisual.Set(transform.gameObject, NeedlePresentation);
				}
			}
		}

		private void HandleMachineStateChanged(byte previous, byte current)
		{
			ApplyNeedleKindVisual();
			if (MachineUpgradeBalance.Level(previous) != MachineUpgradeBalance.Level(current))
			{
				ApplyConveyorUpgradePresentation();
			}
			if (Tool == HayTool.BeltLift && ToolActive)
			{
				Transform transform = base.transform.Find("Tool Variant " + HayTool.BeltLift);
				if ((object)transform != null)
				{
					BeltLiftDirection.PresentBelt(transform.gameObject, BeltLiftDirection.IsDown(this));
				}
			}
		}

		internal void ApplyConveyorUpgradePresentation()
		{
			if (Tool != HayTool.Conveyor || !ToolActive)
			{
				return;
			}
			if (conveyorUpgradeBlock == null)
			{
				conveyorUpgradeBlock = new MaterialPropertyBlock();
			}
			Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>();
			foreach (Renderer renderer in componentsInChildren)
			{
				if (!(renderer.sharedMaterial == null) && renderer.sharedMaterial.HasProperty("_ScrollSpeed"))
				{
					renderer.GetPropertyBlock(conveyorUpgradeBlock);
					conveyorUpgradeBlock.SetFloat("_ScrollSpeed", 1.45f * ConveyorFlow.SpeedMultiplier(this));
					renderer.SetPropertyBlock(conveyorUpgradeBlock);
				}
			}
		}

		private void HandleToolChanged(byte previous, byte current)
		{
			ApplyVariant();
		}

		private void HandleActiveChanged(bool previous, bool current)
		{
			ApplyVariant();
			RefreshNearbyConveyorConnections();
		}

		private void RefreshNearbyConveyorConnections()
		{
			if (Tool != HayTool.Conveyor && Tool != HayTool.ConveyorTJunction && Tool != HayTool.Joiner && Tool != HayTool.Shredder && !FactoryCatalog.IsMachine(Tool))
			{
				return;
			}
			foreach (HayInventoryWorldItem item in ActiveInstancesInternal)
			{
				if (!(item == null) && item.Tool == HayTool.Conveyor && item.ToolActive && !(Vector3.Distance(item.transform.position, base.transform.position) > 11.6f))
				{
					item.conveyorCornerSignature = int.MinValue;
					item.RefreshGeneratedConveyorCorners();
				}
			}
		}

		internal static bool TryGetPlayerBeltVelocity(Collider support, Vector3 position, out Vector3 velocity)
		{
			velocity = Vector3.zero;
			HayInventoryWorldItem hayInventoryWorldItem = ((support != null) ? support.GetComponentInParent<HayInventoryWorldItem>() : null);
			if (hayInventoryWorldItem == null || hayInventoryWorldItem.Tool != HayTool.Conveyor || !hayInventoryWorldItem.ToolActive)
			{
				return false;
			}
			Vector3 direction = hayInventoryWorldItem.transform.forward;
			Vector3 up = hayInventoryWorldItem.transform.up;
			ConveyorCornerFlowSegment component = support.GetComponent<ConveyorCornerFlowSegment>();
			if (component != null)
			{
				component.SamplePath(position, out direction, out up);
			}
			velocity = direction.normalized * (2.45f * ConveyorFlow.SpeedMultiplier(hayInventoryWorldItem));
			return true;
		}

		private void RefreshPlacedGrassFootprint()
		{
			bool flag = HaystackBalance.IsConstructedWorldObject(Tool, ToolActive);
			if (flag && placedGrassFootprint == null && !TryGetComponent<GrassFootprintOccluder>(out placedGrassFootprint))
			{
				placedGrassFootprint = base.gameObject.AddComponent<GrassFootprintOccluder>();
			}
			if (!(placedGrassFootprint == null))
			{
				if (flag)
				{
					MeasurePlacedGrassFootprint();
					CancelInvoke("MeasurePlacedGrassFootprint");
					Invoke("MeasurePlacedGrassFootprint", 0.5f);
				}
				if (placedGrassFootprint.enabled != flag)
				{
					placedGrassFootprint.enabled = flag;
				}
			}
		}

		private void MeasurePlacedGrassFootprint()
		{
			if (placedGrassFootprint == null || !HaystackBalance.IsConstructedWorldObject(Tool, ToolActive))
			{
				return;
			}
			HayTool tool = Tool;
			if (tool == HayTool.Drone || tool == HayTool.RobotVacuum || tool == HayTool.RobotArm || tool == HayTool.Clutcher)
			{
				Vector3 size = AutomationBalance.PlacementSize(Tool);
				placedGrassFootprint.SetCustomLocalBounds(new Bounds(Vector3.up * (size.y * 0.5f), size));
				return;
			}
			Rigidbody component = GetComponent<Rigidbody>();
			Matrix4x4 worldToLocalMatrix = base.transform.worldToLocalMatrix;
			bool flag = false;
			Bounds customLocalBounds = default;
			GetComponentsInChildren(includeInactive: false, placedFootprintColliders);
			foreach (Collider placedFootprintCollider in placedFootprintColliders)
			{
				if (placedFootprintCollider == null || !placedFootprintCollider.enabled || placedFootprintCollider.isTrigger || placedFootprintCollider.attachedRigidbody != component)
				{
					continue;
				}
				Bounds bounds;
				Matrix4x4 matrix4x;
				if (placedFootprintCollider is BoxCollider boxCollider)
				{
					bounds = new Bounds(boxCollider.center, boxCollider.size);
					matrix4x = worldToLocalMatrix * placedFootprintCollider.transform.localToWorldMatrix;
				}
				else if (placedFootprintCollider is MeshCollider { sharedMesh: { } sharedMesh })
				{
					bounds = sharedMesh.bounds;
					matrix4x = worldToLocalMatrix * placedFootprintCollider.transform.localToWorldMatrix;
				}
				else
				{
					bounds = placedFootprintCollider.bounds;
					matrix4x = worldToLocalMatrix;
				}
				for (int i = 0; i < 8; i++)
				{
					Vector3 vector = matrix4x.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents, new Vector3(((i & 1) == 0) ? (-1f) : 1f, ((i & 2) == 0) ? (-1f) : 1f, ((i & 4) == 0) ? (-1f) : 1f)));
					if (!flag)
					{
						customLocalBounds = new Bounds(vector, Vector3.zero);
						flag = true;
					}
					else
					{
						customLocalBounds.Encapsulate(vector);
					}
				}
			}
			placedFootprintColliders.Clear();
			if (flag && customLocalBounds.size.x > 0.02f && customLocalBounds.size.z > 0.02f)
			{
				placedGrassFootprint.SetCustomLocalBounds(customLocalBounds);
			}
		}

		private void ApplyVariant()
		{
			RefreshPlacedGrassFootprint();
			if (Tool == HayTool.Needle)
			{
				LooseNeedleSparkle.Ensure(base.gameObject);
			}
			HayTool tool = Tool;
			if (tool == HayTool.Jetpack && base.transform.Find("Tool Variant " + tool) == null)
			{
				GameObject gameObject = JetpackPresentation.CreateVisual();
				if (gameObject != null)
				{
					gameObject.name = "Tool Variant " + tool;
					gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				}
			}
			if (tool == HayTool.Laser && base.transform.Find("Tool Variant " + tool) == null)
			{
				GameObject gameObject2 = LaserPresentation.CreateVisual();
				if (gameObject2 != null)
				{
					gameObject2.name = "Tool Variant " + tool;
					gameObject2.transform.SetParent(base.transform, worldPositionStays: false);
				}
			}
			if (tool == HayTool.Laser && GetComponent<LaserWorldCooling>() == null)
			{
				base.gameObject.AddComponent<LaserWorldCooling>();
			}
			if (tool == HayTool.Fan && base.transform.Find("Tool Variant " + tool) == null)
			{
				GameObject gameObject3 = PortableFanPresentation.CreateVisual();
				if (gameObject3 != null)
				{
					gameObject3.name = "Tool Variant " + tool;
					gameObject3.transform.SetParent(base.transform, worldPositionStays: false);
				}
			}
			if (tool == HayTool.Fan)
			{
				PortableFanWorld portableFanWorld = GetComponent<PortableFanWorld>();
				if (portableFanWorld == null)
				{
					portableFanWorld = base.gameObject.AddComponent<PortableFanWorld>();
				}
				portableFanWorld.Configure(this);
			}
			if (tool == HayTool.Phone && base.transform.Find("Tool Variant " + tool) == null)
			{
				GameObject gameObject4 = CreatePhoneVisual();
				if (gameObject4 != null)
				{
					gameObject4.name = "Tool Variant " + tool;
					gameObject4.transform.SetParent(base.transform, worldPositionStays: false);
					gameObject4.transform.localScale *= 1.9f;
				}
			}
			if (tool == HayTool.PaintingCanvas && base.transform.Find("Tool Variant " + tool) == null)
			{
				GameObject obj = PaintingVisuals.CreateCanvas();
				obj.name = "Tool Variant " + tool;
				obj.transform.SetParent(base.transform, worldPositionStays: false);
				obj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
			}
			if (tool == HayTool.Cannonball && base.transform.Find("Tool Variant " + tool) == null)
			{
				GameObject gameObject5 = global::RecoveryArt.LoadModel("FullGameTools/Cannonball Visual");
				if (gameObject5 != null)
				{
					UnityEngine.Object.Instantiate(gameObject5, base.transform).name = "Tool Variant " + tool;
				}
			}
			if (tool == HayTool.Bazooka && base.transform.Find("Tool Variant " + tool) == null)
			{
				GameObject gameObject6 = FullGameToolPolicy.CreateBazookaVisual();
				if (gameObject6 != null)
				{
					gameObject6.name = "Tool Variant " + tool;
					gameObject6.transform.SetParent(base.transform, worldPositionStays: false);
				}
			}
			if (AutomationBalance.IsBlueprint(tool))
			{
				EnsureAutomationVariant();
			}
			if (tool == HayTool.Conveyor)
			{
				EnsureConveyorVariant(ToolActive);
			}
			else if (tool == HayTool.Shredder)
			{
				EnsureShredderVariant(ToolActive);
			}
			else if (tool == HayTool.Needle)
			{
				EnsureNeedleVariant();
			}
			else if (tool == HayTool.StrongGrip)
			{
				EnsureStrongGripVariant();
			}
			else if (tool == HayTool.WalkieTalkie && base.transform.Find("Tool Variant " + HayTool.WalkieTalkie) == null)
			{
				GameObject obj2 = CreateWalkieTalkieVisual();
				obj2.name = "Tool Variant " + HayTool.WalkieTalkie;
				obj2.transform.SetParent(base.transform, worldPositionStays: false);
			}
			else if (tool == HayTool.Tutorial && base.transform.Find("Tool Variant " + HayTool.Tutorial) == null)
			{
				GameObject obj3 = TutorialPaperVisual.Create();
				obj3.name = "Tool Variant " + HayTool.Tutorial;
				obj3.transform.SetParent(base.transform, worldPositionStays: false);
			}
			Transform transform = null;
			for (int i = 0; i < base.transform.childCount; i++)
			{
				Transform child = base.transform.GetChild(i);
				if (child.name.StartsWith("Tool Variant ", StringComparison.Ordinal))
				{
					bool flag = child.name == "Tool Variant " + tool;
					child.gameObject.SetActive(flag);
					if (flag)
					{
						transform = child;
					}
				}
			}
			if (tool == HayTool.MetalDetector && transform != null)
			{
				ApplyTexturedMetalDetectorMaterials(transform);
			}
			NormalizeToolPresentation(transform, tool);
			if (tool == HayTool.Cannonball && transform != null)
			{
				transform.localScale = Vector3.one * 2f;
			}
			if (tool == HayTool.Needle && transform != null)
			{
				ApplyNeedleKindVisual();
			}
			if (AutomationBalance.IsBlueprint(tool))
			{
				ConfigureAutomationPhysics();
			}
			else if (tool == HayTool.Conveyor || tool == HayTool.Shredder)
			{
				Transform transform2 = base.transform.Find("Accurate Needle Item Collision");
				if (transform2 != null)
				{
					transform2.gameObject.SetActive(value: false);
					if (Application.isPlaying)
					{
						UnityEngine.Object.Destroy(transform2.gameObject);
					}
					else
					{
						UnityEngine.Object.DestroyImmediate(transform2.gameObject);
					}
				}
				if (tool == HayTool.Conveyor)
				{
					if (!ToolActive)
					{
						DestroyGeneratedConveyorCorners();
					}
					ConfigureConveyorPhysics(ToolActive);
					EnsureConveyorSeamColliders(ToolActive);
					conveyorCornerSignature = int.MinValue;
					if (base.IsSpawned && ToolActive)
					{
						ApplyConveyorLength();
					}
				}
				else
				{
					ConfigureShredderPhysics(ToolActive);
					EnsureConveyorSeamColliders(placed: false);
					DestroyGeneratedConveyorCorners();
				}
				ConveyorAmbientPresentation conveyorAmbientPresentation = GetComponent<ConveyorAmbientPresentation>();
				if (tool == HayTool.Conveyor)
				{
					if (conveyorAmbientPresentation == null)
					{
						conveyorAmbientPresentation = base.gameObject.AddComponent<ConveyorAmbientPresentation>();
					}
					conveyorAmbientPresentation.SetActive(ToolActive);
				}
				else if (conveyorAmbientPresentation != null)
				{
					conveyorAmbientPresentation.SetActive(value: false);
				}
				collisionTool = tool;
			}
			else
			{
				ConveyorAmbientPresentation component = GetComponent<ConveyorAmbientPresentation>();
				if (component != null)
				{
					component.SetActive(value: false);
				}
				if (transform != null && (collisionTool != tool || base.transform.Find("Accurate Needle Item Collision") == null))
				{
					int num = ((tool == HayTool.Needle) ? RebuildNeedleCollision(transform) : AccurateNeedleItemColliders.Rebuild(base.gameObject, base.PickupCollider, transform));
					collisionTool = ((num > 0) ? tool : HayTool.None);
				}
			}
			if (tool == HayTool.Cannonball)
			{
				Collider[] componentsInChildren = GetComponentsInChildren<Collider>();
				for (int j = 0; j < componentsInChildren.Length; j++)
				{
					componentsInChildren[j].enabled = false;
				}
				SphereCollider sphereCollider = GetComponent<SphereCollider>();
				if (sphereCollider == null)
				{
					sphereCollider = base.gameObject.AddComponent<SphereCollider>();
				}
				sphereCollider.radius = 0.26f;
				sphereCollider.center = Vector3.zero;
				sphereCollider.enabled = true;
				if (base.Body != null && (!base.IsSpawned || base.IsServer))
				{
					base.Body.mass = 8f;
					base.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
				}
			}
			MachineUpgradeControl.Ensure(this);
		}

		private static void ApplyTexturedMetalDetectorMaterials(Transform detectorRoot)
		{
			if (detectorRoot == null)
			{
				return;
			}
			Renderer[] componentsInChildren = detectorRoot.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				Material[] sharedMaterials = renderer.sharedMaterials;
				if (sharedMaterials != null && sharedMaterials.Length != 0)
				{
					bool flag = false;
					Material[] array = new Material[sharedMaterials.Length];
					for (int j = 0; j < sharedMaterials.Length; j++)
					{
						Material material = sharedMaterials[j];
						array[j] = ResolveTexturedMetalDetectorMaterial(material);
						flag |= array[j] != material;
					}
					if (flag)
					{
						renderer.sharedMaterials = array;
					}
				}
			}
		}

		private static Material ResolveTexturedMetalDetectorMaterial(Material source)
		{
			if (source == null)
			{
				return null;
			}
			string text = source.name.ToLowerInvariant();
			string text2 = (text.Contains("screen") ? "MetalDetectorScreenTextured" : ((text.Contains("soft steel") || text.Contains("soft_steel") || (text.Contains("metal") && !text.Contains("detector"))) ? "MetalDetectorSoftSteelTextured" : (text.Contains("accent") ? "MetalDetectorAccentTextured" : ((text.Contains("charcoal") || text.Contains("dark") || text.Contains("rubber")) ? "MetalDetectorCharcoalTextured" : ((text.Contains("mustard") || text.Contains("body")) ? "MetalDetectorMustardTextured" : string.Empty)))));
			Material material;
			if (!string.IsNullOrEmpty(text2))
			{
				material = global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/PropTexturePass/" + text2);
				if ((object)material == null)
				{
					return source;
				}
			}
			else
			{
				material = source;
			}
			return material;
		}

		public GameObject CreatePresentationClone(HayTool tool)
		{
			switch (tool)
			{
			case HayTool.Jetpack:
				return JetpackPresentation.CreateVisual();
			case HayTool.Laser:
				return LaserPresentation.CreateVisual();
			case HayTool.Fan:
				return PortableFanPresentation.CreateVisual();
			case HayTool.Bazooka:
				return FullGameToolPolicy.CreateBazookaVisual();
			case HayTool.Cannonball:
			{
				GameObject gameObject = global::RecoveryArt.LoadModel("FullGameTools/Cannonball Visual");
				if (!(gameObject != null))
				{
					return null;
				}
				return UnityEngine.Object.Instantiate(gameObject);
			}
			case HayTool.Phone:
				return CreatePhoneVisual();
			case HayTool.PaintingCanvas:
				return PaintingVisuals.CreateCanvas();
			default:
				if (AutomationBalance.IsBlueprint(tool))
				{
					return ConveyorBeltVisualFactory.CreateEquippedBlueprintVisual();
				}
				switch (tool)
				{
				case HayTool.WalkieTalkie:
					return CreateWalkieTalkieVisual();
				case HayTool.Tutorial:
					return TutorialPaperVisual.Create();
				case HayTool.Conveyor:
					return ConveyorBeltVisualFactory.CreateEquippedBlueprintVisual();
				case HayTool.Shredder:
					return ShredderPlacementVisualFactory.CreateEquippedBlueprintVisual();
				case HayTool.Needle:
					return CreateNeedleModelVisual();
				case HayTool.StrongGrip:
					return CreateStrongGripModelVisual();
				default:
				{
					Transform transform = base.transform.Find("Tool Variant " + tool);
					if (transform == null)
					{
						return null;
					}
					GameObject obj = UnityEngine.Object.Instantiate(transform.gameObject);
					obj.name = HayToolNames.DisplayName(tool) + " Model Presentation";
					obj.SetActive(value: true);
					NormalizeToolPresentation(obj.transform, tool);
					return obj;
				}
				}
			}
		}

		private static GameObject CreatePhoneVisual()
		{
			if (!FullGameToolPolicy.Allows(HayTool.Phone))
			{
				return null;
			}
			GameObject gameObject = global::RecoveryArt.LoadModel("FullGameTools/Phone Visual");
			if (!(gameObject != null))
			{
				return null;
			}
			return UnityEngine.Object.Instantiate(gameObject);
		}

		private static GameObject CreateWalkieTalkieVisual()
		{
			GameObject gameObject = global::RecoveryArt.LoadModel("Rescue/Walkie-talkie");
			if (!(gameObject != null))
			{
				return new GameObject("Walkie-talkie");
			}
			return UnityEngine.Object.Instantiate(gameObject);
		}

		private static void NormalizeToolPresentation(Transform root, HayTool tool)
		{
			global::RecoveryFarmTools.Apply(root,tool);
            if (root && tool == HayTool.Vacuum)
            {
                global::RecoveryFarmVacuum.Apply(root);
            }
            if (!(root == null) && tool == HayTool.Shovel)
			{
				Transform transform = FindDescendant(root, "Cylinder_1");
				if (!(transform == null))
				{
					transform.localScale = new Vector3(0.3f, transform.localScale.y, 0.3f);
				}
			}
		}

		private static Transform FindDescendant(Transform root, string targetName)
		{
			if (root == null)
			{
				return null;
			}
			if (root.name == targetName)
			{
				return root;
			}
			for (int i = 0; i < root.childCount; i++)
			{
				Transform transform = FindDescendant(root.GetChild(i), targetName);
				if (transform != null)
				{
					return transform;
				}
			}
			return null;
		}

		public static GameObject CreateNeedleModelVisual()
		{
			return CreateObjectiveModelVisual(goose: false);
		}

		public static GameObject CreateSearchObjectiveModelVisual(SearchPileMode mode)
		{
			if (!SearchPileModes.UsesMeshPile(mode))
			{
				return CreateObjectiveModelVisual(goose: false);
			}
			GameObject gameObject = SearchPileVisuals.CreatePickupVisual(mode, goal: true);
			if (gameObject != null)
			{
				gameObject.name = "Tool Variant " + HayTool.Needle;
			}
			return gameObject;
		}

		public static GameObject CreateObjectiveModelVisual(bool goose)
		{
			if (goose)
			{
				GameObject gameObject = DuckPileAssets.CreatePickupVisual(goose: true);
				if (gameObject != null)
				{
					gameObject.name = "Tool Variant " + HayTool.Needle;
				}
				return gameObject;
			}
			GameObject gameObject2 = new GameObject("Tool Variant " + HayTool.Needle);
			GameObject obj = new GameObject("Needle Model");
			obj.transform.SetParent(gameObject2.transform, worldPositionStays: false);
			obj.transform.localPosition = Vector3.zero;
			obj.transform.localRotation = Quaternion.identity;
			obj.transform.localScale = HayStrandVisualResources.NeedleDecoyWorldScale;
			bool objectiveIsHay = NeedleStackLook.ObjectiveIsHay;
			obj.AddComponent<MeshFilter>().sharedMesh = (objectiveIsHay ? NeedleStackLook.HayPieceMesh : HayStrandVisualResources.NeedlePlaceholder);
			MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
			meshRenderer.sharedMaterial = (objectiveIsHay ? NeedleStackLook.HayPiece : HayStrandVisualResources.NeedleMaterial);
			meshRenderer.shadowCastingMode = ShadowCastingMode.On;
			meshRenderer.receiveShadows = true;
			return gameObject2;
		}

		private void EnsureNeedleVariant()
		{
			Transform transform = base.transform.Find("Tool Variant " + HayTool.Needle);
			if (transform != null)
			{
				if (transform.Find("Needle Model") != null)
				{
					return;
				}
				transform.name = "Retired objective presentation";
				transform.gameObject.SetActive(value: false);
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(transform.gameObject);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(transform.gameObject);
				}
			}
			GameObject obj = CreateNeedleModelVisual();
			obj.transform.SetParent(base.transform, worldPositionStays: false);
			obj.transform.localPosition = Vector3.zero;
			obj.transform.localRotation = Quaternion.identity;
			obj.transform.localScale = Vector3.one;
		}

		public static GameObject CreateStrongGripModelVisual(int tier = 1)
		{
			int tier2 = Mathf.Clamp(tier, 1, 5);
			GameObject gameObject = new GameObject("Tool Variant " + HayTool.StrongGrip);
			Material material = ResolveStrongGripTierMaterial(tier2);
			AddStrongGripPart(gameObject.transform, "Strong Grip Cube Body", new Vector3(0.46f, 0.46f, 0.46f), Vector3.zero, material);
			AddStrongGripPart(gameObject.transform, "Strong Grip Dark Wrap", new Vector3(0.475f, 0.14f, 0.475f), Vector3.zero, ResolveStrongGripBandMaterial());
			AddStrongGripPart(gameObject.transform, "Strong Grip Palm Mark", new Vector3(0.18f, 0.16f, 0.018f), new Vector3(0f, -0.015f, -0.239f), ResolveStrongGripMarkMaterial());
			for (int i = -1; i <= 1; i++)
			{
				AddStrongGripPart(gameObject.transform, $"Strong Grip Finger Mark {i + 2}", new Vector3(0.04f, 0.13f, 0.018f), new Vector3((float)i * 0.058f, 0.125f, -0.239f), ResolveStrongGripMarkMaterial());
			}
			return gameObject;
		}

		private void EnsureStrongGripVariant()
		{
			if (!(base.transform.Find("Tool Variant " + HayTool.StrongGrip) != null))
			{
				GameObject obj = CreateStrongGripModelVisual((StoredHay <= 0) ? 1 : StoredHay);
				obj.transform.SetParent(base.transform, worldPositionStays: false);
				obj.transform.localPosition = Vector3.zero;
				obj.transform.localRotation = Quaternion.identity;
				obj.transform.localScale = Vector3.one;
			}
		}

		private static void AddStrongGripPart(Transform parent, string name, Vector3 scale, Vector3 position, Material material)
		{
			GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
			obj.name = name;
			obj.transform.SetParent(parent, worldPositionStays: false);
			obj.transform.localPosition = position;
			obj.transform.localRotation = Quaternion.identity;
			obj.transform.localScale = scale;
			if (obj.TryGetComponent<Collider>(out var component))
			{
				component.enabled = false;
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(component);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(component);
				}
			}
			if (obj.TryGetComponent<Renderer>(out var component2))
			{
				component2.sharedMaterial = material;
				component2.shadowCastingMode = ShadowCastingMode.On;
				component2.receiveShadows = true;
			}
		}

		private static Material ResolveStrongGripTierMaterial(int tier)
		{
			int num = Mathf.Clamp(tier, 1, 5) - 1;
			if (StrongGripTierMaterials[num] != null)
			{
				return StrongGripTierMaterials[num];
			}
			Color color = HayGloveUpgradeBalance.GetStorePreviewColor(num);
			return StrongGripTierMaterials[num] = CreateStrongGripMaterial($"Strong Grip Tier {num + 1}", color);
		}

		private static Material ResolveStrongGripBandMaterial()
		{
			if (!(strongGripBandMaterial != null))
			{
				return strongGripBandMaterial = CreateStrongGripMaterial("Strong Grip Dark Wrap", new Color(0.24f, 0.105f, 0.035f, 1f));
			}
			return strongGripBandMaterial;
		}

		private static Material ResolveStrongGripMarkMaterial()
		{
			if (!(strongGripMarkMaterial != null))
			{
				return strongGripMarkMaterial = CreateStrongGripMaterial("Strong Grip Palm Mark", new Color(1f, 0.79f, 0.42f, 1f));
			}
			return strongGripMarkMaterial;
		}

		private static Material CreateStrongGripMaterial(string name, Color color)
		{
			Material material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"))
			{
				name = name,
				color = color,
				hideFlags = HideFlags.HideAndDontSave
			};
			if (material.HasProperty("_BaseColor"))
			{
				material.SetColor("_BaseColor", color);
			}
			if (material.HasProperty("_Metallic"))
			{
				material.SetFloat("_Metallic", 0f);
			}
			if (material.HasProperty("_Smoothness"))
			{
				material.SetFloat("_Smoothness", 0.055f);
			}
			return material;
		}

		private void EnsureConveyorVariant(bool placed)
		{
			Transform transform = base.transform.Find("Tool Variant " + HayTool.Conveyor);
			if (transform == null)
			{
				transform = new GameObject("Tool Variant " + HayTool.Conveyor).transform;
				transform.SetParent(base.transform, worldPositionStays: false);
				conveyorVariantInitialized = false;
			}
			if (conveyorVariantInitialized && conveyorVariantActive == placed)
			{
				return;
			}
			for (int num = transform.childCount - 1; num >= 0; num--)
			{
				GameObject obj = transform.GetChild(num).gameObject;
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(obj);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(obj);
				}
			}
			GameObject gameObject = (placed ? ConveyorBeltVisualFactory.CreateBeltVisual() : ConveyorBeltVisualFactory.CreateFoldedBlueprintVisual());
			gameObject.transform.SetParent(transform, worldPositionStays: false);
			if (placed && Application.isPlaying)
			{
				gameObject.AddComponent<StaticPartRenderMerge>();
			}
			conveyorVariantInitialized = true;
			conveyorVariantActive = placed;
		}

		private void EnsureShredderVariant(bool placed)
		{
			Transform transform = base.transform.Find("Tool Variant " + HayTool.Shredder);
			if (transform == null)
			{
				transform = new GameObject("Tool Variant " + HayTool.Shredder).transform;
				transform.SetParent(base.transform, worldPositionStays: false);
				shredderVariantInitialized = false;
			}
			if (shredderVariantInitialized && shredderVariantActive == placed)
			{
				return;
			}
			for (int num = transform.childCount - 1; num >= 0; num--)
			{
				GameObject obj = transform.GetChild(num).gameObject;
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(obj);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(obj);
				}
			}
			GameObject gameObject = (placed ? ShredderPlacementVisualFactory.CreateMachineVisual() : ShredderPlacementVisualFactory.CreateFoldedBlueprintVisual());
			gameObject.transform.SetParent(transform, worldPositionStays: false);
			if (placed)
			{
				gameObject.AddComponent<PowerMachinePresentation>().Configure(this);
			}
			shredderVariantInitialized = true;
			shredderVariantActive = placed;
		}

		private void ConfigureConveyorPhysics(bool placed)
		{
			if (base.PickupCollider is BoxCollider boxCollider)
			{
				boxCollider.center = (placed ? ConveyorBeltVisualFactory.ColliderCenter : ConveyorBeltVisualFactory.FoldedBlueprintColliderCenter);
				boxCollider.size = (placed ? ConveyorBeltVisualFactory.ColliderSize : ConveyorBeltVisualFactory.FoldedBlueprintColliderSize);
				boxCollider.isTrigger = false;
				boxCollider.enabled = true;
			}
			if (base.Body == null)
			{
				return;
			}
			base.Body.mass = (placed ? 90f : 1.4f);
			base.Body.linearDamping = (placed ? 8f : 0.25f);
			base.Body.angularDamping = (placed ? 8f : 0.35f);
			base.Body.interpolation = RigidbodyInterpolation.Interpolate;
			base.Body.collisionDetectionMode = ((!placed) ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.Discrete);
			if (!base.IsSpawned || base.IsServer)
			{
				if (placed && !base.Body.isKinematic)
				{
					base.Body.linearVelocity = Vector3.zero;
					base.Body.angularVelocity = Vector3.zero;
				}
				base.Body.isKinematic = placed;
				base.Body.useGravity = !placed;
			}
		}

		private void ConfigureShredderPhysics(bool placed)
		{
			if (base.PickupCollider is BoxCollider boxCollider)
			{
				boxCollider.center = ShredderPlacementVisualFactory.BlueprintColliderCenter;
				boxCollider.size = ShredderPlacementVisualFactory.BlueprintColliderSize;
				boxCollider.isTrigger = false;
				boxCollider.enabled = !placed;
			}
			if (base.Body == null)
			{
				return;
			}
			base.Body.mass = (placed ? 650f : 1.4f);
			base.Body.linearDamping = (placed ? 10f : 0.25f);
			base.Body.angularDamping = (placed ? 10f : 0.35f);
			base.Body.interpolation = RigidbodyInterpolation.Interpolate;
			base.Body.collisionDetectionMode = ((!placed) ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.Discrete);
			if (!base.IsSpawned || base.IsServer)
			{
				if (placed && !base.Body.isKinematic)
				{
					base.Body.linearVelocity = Vector3.zero;
					base.Body.angularVelocity = Vector3.zero;
				}
				base.Body.isKinematic = placed;
				base.Body.useGravity = !placed;
			}
			SetShredderDetailedCollisionEnabled(placed && base.IsSpawned);
		}

		private void SetShredderDetailedCollisionEnabled(bool enabled)
		{
			Transform transform = base.transform.Find("Tool Variant " + HayTool.Shredder);
			if (transform == null)
			{
				return;
			}
			MeshCollider[] componentsInChildren = transform.GetComponentsInChildren<MeshCollider>(includeInactive: true);
			MachineRemakeView componentInChildren = transform.GetComponentInChildren<MachineRemakeView>(includeInactive: true);
			foreach (MeshCollider meshCollider in componentsInChildren)
			{
				if (meshCollider != null && !meshCollider.convex && (componentInChildren == null || !componentInChildren.IsRetired(meshCollider)))
				{
					meshCollider.enabled = enabled;
				}
			}
		}

		private void EnsureConveyorSeamColliders(bool placed)
		{
			Transform transform = base.transform.Find("Conveyor Seam Colliders");
			if (!placed)
			{
				if (!(transform == null))
				{
					transform.gameObject.SetActive(value: false);
					if (Application.isPlaying)
					{
						UnityEngine.Object.Destroy(transform.gameObject);
					}
					else
					{
						UnityEngine.Object.DestroyImmediate(transform.gameObject);
					}
				}
			}
			else if (transform != null)
			{
				transform.gameObject.SetActive(value: false);
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(transform.gameObject);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(transform.gameObject);
				}
			}
		}

		private void RefreshGeneratedConveyorCorners()
		{
			if (!ToolActive)
			{
				if (base.transform.Find("Generated Curved Conveyor Connectors") != null)
				{
					DestroyGeneratedConveyorCorners();
					ApplyVariant();
				}
				conveyorCornerSignature = int.MinValue;
				return;
			}
			int num = (HasFlexibleConveyor ? (ConveyorLength.GetHashCode() * 31 + ConveyorStartTangent.GetHashCode() * 17 + ConveyorEndTangent.GetHashCode() * 7 + base.transform.InverseTransformDirection(Vector3.up).GetHashCode() + ElevatedConveyorSupports.SurfaceSignature(base.transform)) : (ConveyorCurvedConnectorFactory.CalculateOwnedConnectionSignature(this) * 31 + ConveyorContinuousDeck.Signature(this)));
			if (num == conveyorCornerSignature)
			{
				return;
			}
			conveyorCornerSignature = num;
			DestroyGeneratedConveyorCorners();
			if (HasFlexibleConveyor)
			{
				Transform transform = new GameObject("Generated Curved Conveyor Connectors").transform;
				transform.SetParent(base.transform, worldPositionStays: false);
				transform.localScale = Vector3.one;
				FlexibleConveyorCurve.Build(base.transform, ConveyorLength, ConveyorStartTangent, ConveyorEndTangent, ghost: false, valid: true).transform.SetParent(transform, worldPositionStays: true);
				foreach (Transform item in base.transform)
				{
					if (item.name.StartsWith("Tool Variant "))
					{
						item.gameObject.SetActive(value: false);
					}
				}
				BoxCollider component = GetComponent<BoxCollider>();
				if (component != null)
				{
					component.enabled = false;
				}
				ApplyConveyorUpgradePresentation();
			}
			else
			{
				ConveyorCurvedConnectorFactory.BuildOwnedConnections(this, "Generated Curved Conveyor Connectors");
				Transform transform3 = base.transform.Find("Generated Curved Conveyor Connectors");
				if (transform3 == null)
				{
					transform3 = new GameObject("Generated Curved Conveyor Connectors").transform;
					transform3.SetParent(base.transform, worldPositionStays: false);
				}
				ConveyorContinuousDeck.BuildJoinedEnds(this, transform3);
				ApplyConveyorUpgradePresentation();
			}
		}

		private void DestroyGeneratedConveyorCorners()
		{
			Transform transform = base.transform.Find("Generated Curved Conveyor Connectors");
			if (!(transform == null))
			{
				transform.name = "Generated Curved Conveyor Connectors Retired";
				transform.gameObject.SetActive(value: false);
				ConveyorCurvedConnectorFactory.DestroyGeneratedRoot(transform.gameObject);
			}
		}

		private void OnCollisionEnter(Collision collision)
		{
			OnCollisionStay(collision);
		}

		private void ProcessPackagingContact(Rigidbody cargo)
		{
			if (Tool == HayTool.HayPackager && !(cargo == null))
			{
				HayPiecePickup component = cargo.GetComponent<HayPiecePickup>();
				if (component != null)
				{
					component.SourceDirector?.PackageCargoOnContactServer(this, component);
				}
			}
		}

		private void OnCollisionStay(Collision collision)
		{
			if (base.IsServer)
			{
				if (!FactoryCatalog.IsMachine(Tool))
				{
					HayTool tool = Tool;
					if (tool != HayTool.ConveyorTJunction && tool != HayTool.Joiner)
					{
						goto IL_00af;
					}
				}
				if (ToolActive && HasPower && collision?.rigidbody != null)
				{
					for (int i = 0; i < collision.contactCount; i++)
					{
						if (Mathf.Abs(Vector3.Dot(collision.GetContact(i).normal, base.transform.up)) > 0.7f)
						{
							ConveyorCargoStabilizer.SupportOnBeltFromContact(collision.rigidbody, this);
							ProcessPackagingContact(collision.rigidbody);
							break;
						}
					}
					return;
				}
			}
			goto IL_00af;
			IL_00af:
			if (!base.IsServer || Tool != HayTool.Conveyor || !ToolActive || collision == null || collision.rigidbody == null || collision.rigidbody == base.Body || collision.rigidbody.isKinematic)
			{
				return;
			}
			Rigidbody rigidbody = collision.rigidbody;
			ConveyorCornerFlowSegment conveyorCornerFlowSegment = FindCornerFlowSegment(collision);
			Vector3 direction = base.transform.forward;
			Vector3 up = base.transform.up;
			if (conveyorCornerFlowSegment != null)
			{
				conveyorCornerFlowSegment.SamplePath(rigidbody.worldCenterOfMass, out direction, out up);
			}
			if (conveyorCornerFlowSegment != null && !HasSupportingCornerContact(collision, up))
			{
				return;
			}
			Vector3 vector = base.transform.InverseTransformPoint(rigidbody.worldCenterOfMass);
			if (!(conveyorCornerFlowSegment == null) || HasSupportingConveyorContact(collision))
			{
				if (conveyorCornerFlowSegment != null)
				{
					StabilizeCornerCargo(rigidbody, up);
				}
				else
				{
					StabilizeSupportedConveyorCargo(collision, rigidbody);
				}
				if (!(conveyorCornerFlowSegment != null))
				{
					_ = base.transform.forward.normalized;
				}
				ConveyorCargoStabilizer.SupportOnBeltFromContact(rigidbody, this);
				if (2.9f - Mathf.Abs(vector.z) <= 0.3f && HasConnectedConveyor((vector.z >= 0f) ? 1 : (-1)) && TryGateConveyorSeamCue(rigidbody.GetInstanceID()))
				{
					Vector3 position = base.transform.TransformPoint(new Vector3(0f, ConveyorBeltVisualFactory.ColliderCenter.y + 0.12f, Mathf.Sign(vector.z) * 2.9f));
					PlayConveyorSeamCueClientRpc(position);
				}
			}
		}

		private static ConveyorCornerFlowSegment FindCornerFlowSegment(Collision collision)
		{
			for (int i = 0; i < collision.contactCount; i++)
			{
				Collider thisCollider = collision.GetContact(i).thisCollider;
				if (!(thisCollider == null))
				{
					ConveyorCornerFlowSegment component = thisCollider.GetComponent<ConveyorCornerFlowSegment>();
					if (component != null)
					{
						return component;
					}
				}
			}
			return null;
		}

		private static bool HasSupportingCornerContact(Collision collision, Vector3 beltUp)
		{
			if (collision == null || collision.contactCount <= 0 || beltUp.sqrMagnitude < 1E-06f)
			{
				return false;
			}
			beltUp.Normalize();
			for (int i = 0; i < collision.contactCount; i++)
			{
				ContactPoint contact = collision.GetContact(i);
				if (!(contact.thisCollider == null) && !(contact.thisCollider.GetComponent<ConveyorCornerFlowSegment>() == null) && Mathf.Abs(Vector3.Dot(contact.normal, beltUp)) >= 0.58f)
				{
					return true;
				}
			}
			return false;
		}

		private static void StabilizeCornerCargo(Rigidbody cargo, Vector3 beltUp)
		{
			ConveyorCargoStabilizer.Support(cargo);
		}

		private void StabilizeSupportedConveyorCargo(Collision collision, Rigidbody cargo)
		{
			if (HasSupportingConveyorContact(collision))
			{
				ConveyorCargoStabilizer.Support(cargo);
			}
		}

		private bool HasSupportingConveyorContact(Collision collision)
		{
			if (collision == null || collision.contactCount <= 0)
			{
				return false;
			}
			float num = ConveyorBeltVisualFactory.ColliderCenter.y + ConveyorBeltVisualFactory.ColliderSize.y * 0.5f - 0.14f;
			float num2 = ConveyorBeltVisualFactory.ColliderSize.x * 0.5f + 0.08f;
			float num3 = ConveyorBeltVisualFactory.ColliderSize.z * 0.5f + 0.08f;
			Vector3 normalized = base.transform.up.normalized;
			for (int i = 0; i < collision.contactCount; i++)
			{
				ContactPoint contact = collision.GetContact(i);
				Vector3 vector = base.transform.InverseTransformPoint(contact.point);
				if (!(vector.y < num) && !(Mathf.Abs(vector.x) > num2) && !(Mathf.Abs(vector.z) > num3) && !(Mathf.Abs(Vector3.Dot(contact.normal, normalized)) < 0.58f))
				{
					return true;
				}
			}
			return false;
		}

		private bool HasConnectedConveyor(int endpointSign)
		{
			Vector3 vector = base.transform.TransformPoint(new Vector3(0f, 0f, (float)endpointSign * 2.9f));
			for (int i = 0; i < ActiveInstancesInternal.Count; i++)
			{
				HayInventoryWorldItem hayInventoryWorldItem = ActiveInstancesInternal[i];
				if (!(hayInventoryWorldItem == null) && !(hayInventoryWorldItem == this) && hayInventoryWorldItem.Tool == HayTool.Conveyor && hayInventoryWorldItem.ToolActive)
				{
					Vector3 vector2 = hayInventoryWorldItem.transform.TransformPoint(Vector3.forward * 2.9f);
					Vector3 vector3 = hayInventoryWorldItem.transform.TransformPoint(Vector3.back * 2.9f);
					if ((vector2 - vector).sqrMagnitude <= 0.17639999f || (vector3 - vector).sqrMagnitude <= 0.17639999f)
					{
						return true;
					}
				}
			}
			return false;
		}

		private bool TryGateConveyorSeamCue(int cargoId)
		{
			float unscaledTime = Time.unscaledTime;
			for (int i = 0; i < conveyorSeamCargoIds.Length; i++)
			{
				if (conveyorSeamCargoIds[i] == cargoId)
				{
					if (unscaledTime - conveyorSeamCargoCueAt[i] < 0.42f)
					{
						return false;
					}
					conveyorSeamCargoCueAt[i] = unscaledTime;
					return true;
				}
			}
			int num = nextConveyorSeamCargoSlot++ % conveyorSeamCargoIds.Length;
			conveyorSeamCargoIds[num] = cargoId;
			conveyorSeamCargoCueAt[num] = unscaledTime;
			return true;
		}

		[ClientRpc]
		private void PlayConveyorSeamCueClientRpc(Vector3 position)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(4289138779u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in position);
				__endSendClientRpc(ref bufferWriter, 4289138779u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				GameplayEventSfx.PlayWorld(GameplaySfxEvent.ConveyorSnap, position, 0.78f, 0.22f);
			}
		}

		internal void SetSkinServer(uint style)
		{
			if (base.IsServer && SkinCatalog.IsValidStyle(style))
			{
				networkSkinStyle.Value = style;
			}
		}

		private void BeginSkinPresentation()
		{
			NetworkVariable<uint> networkVariable = networkSkinStyle;
			networkVariable.OnValueChanged = (NetworkVariable<uint>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<uint>.OnValueChangedDelegate(ApplyWorldSkin));
			ApplyWorldSkin(0u, SkinStyle);
		}

		private void EndSkinPresentation()
		{
			NetworkVariable<uint> networkVariable = networkSkinStyle;
			networkVariable.OnValueChanged = (NetworkVariable<uint>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<uint>.OnValueChangedDelegate(ApplyWorldSkin));
		}

		private void ApplyWorldSkin(uint previous, uint current)
		{
			if (SkinCatalog.TryGetTarget(Tool, out var target))
			{
				Transform transform = base.transform.Find("Tool Variant " + Tool);
				if (transform != null)
				{
					SkinPresentation.Attach(transform.gameObject, target).Apply(current);
				}
			}
		}

		protected override void __initializeVariables()
		{
			if (networkCargoFilterExcluded == null)
			{
				throw new Exception("HayInventoryWorldItem.networkCargoFilterExcluded cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkCargoFilterExcluded.Initialize(this);
			__nameNetworkVariable(networkCargoFilterExcluded, "networkCargoFilterExcluded");
			NetworkVariableFields.Add(networkCargoFilterExcluded);
			if (networkStorageIntakeBlocked == null)
			{
				throw new Exception("HayInventoryWorldItem.networkStorageIntakeBlocked cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkStorageIntakeBlocked.Initialize(this);
			__nameNetworkVariable(networkStorageIntakeBlocked, "networkStorageIntakeBlocked");
			NetworkVariableFields.Add(networkStorageIntakeBlocked);
			if (networkAutomation == null)
			{
				throw new Exception("HayInventoryWorldItem.networkAutomation cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkAutomation.Initialize(this);
			__nameNetworkVariable(networkAutomation, "networkAutomation");
			NetworkVariableFields.Add(networkAutomation);
			if (networkAutomationCargoAppearance == null)
			{
				throw new Exception("HayInventoryWorldItem.networkAutomationCargoAppearance cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkAutomationCargoAppearance.Initialize(this);
			__nameNetworkVariable(networkAutomationCargoAppearance, "networkAutomationCargoAppearance");
			NetworkVariableFields.Add(networkAutomationCargoAppearance);
			if (networkAutomationCargoScale == null)
			{
				throw new Exception("HayInventoryWorldItem.networkAutomationCargoScale cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkAutomationCargoScale.Initialize(this);
			__nameNetworkVariable(networkAutomationCargoScale, "networkAutomationCargoScale");
			NetworkVariableFields.Add(networkAutomationCargoScale);
			if (networkConveyorStart == null)
			{
				throw new Exception("HayInventoryWorldItem.networkConveyorStart cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkConveyorStart.Initialize(this);
			__nameNetworkVariable(networkConveyorStart, "networkConveyorStart");
			NetworkVariableFields.Add(networkConveyorStart);
			if (networkConveyorEnd == null)
			{
				throw new Exception("HayInventoryWorldItem.networkConveyorEnd cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkConveyorEnd.Initialize(this);
			__nameNetworkVariable(networkConveyorEnd, "networkConveyorEnd");
			NetworkVariableFields.Add(networkConveyorEnd);
			if (networkConveyorLength == null)
			{
				throw new Exception("HayInventoryWorldItem.networkConveyorLength cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkConveyorLength.Initialize(this);
			__nameNetworkVariable(networkConveyorLength, "networkConveyorLength");
			NetworkVariableFields.Add(networkConveyorLength);
			if (networkHopperBatch == null)
			{
				throw new Exception("HayInventoryWorldItem.networkHopperBatch cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkHopperBatch.Initialize(this);
			__nameNetworkVariable(networkHopperBatch, "networkHopperBatch");
			NetworkVariableFields.Add(networkHopperBatch);
			if (networkHopperInterval == null)
			{
				throw new Exception("HayInventoryWorldItem.networkHopperInterval cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkHopperInterval.Initialize(this);
			__nameNetworkVariable(networkHopperInterval, "networkHopperInterval");
			NetworkVariableFields.Add(networkHopperInterval);
			if (networkSiloRelease == null)
			{
				throw new Exception("HayInventoryWorldItem.networkSiloRelease cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkSiloRelease.Initialize(this);
			__nameNetworkVariable(networkSiloRelease, "networkSiloRelease");
			NetworkVariableFields.Add(networkSiloRelease);
			if (networkCanvasIdentity == null)
			{
				throw new Exception("HayInventoryWorldItem.networkCanvasIdentity cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkCanvasIdentity.Initialize(this);
			__nameNetworkVariable(networkCanvasIdentity, "networkCanvasIdentity");
			NetworkVariableFields.Add(networkCanvasIdentity);
			if (networkPlatformSize == null)
			{
				throw new Exception("HayInventoryWorldItem.networkPlatformSize cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkPlatformSize.Initialize(this);
			__nameNetworkVariable(networkPlatformSize, "networkPlatformSize");
			NetworkVariableFields.Add(networkPlatformSize);
			if (networkPowered == null)
			{
				throw new Exception("HayInventoryWorldItem.networkPowered cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkPowered.Initialize(this);
			__nameNetworkVariable(networkPowered, "networkPowered");
			NetworkVariableFields.Add(networkPowered);
			if (networkGeneratorSeconds == null)
			{
				throw new Exception("HayInventoryWorldItem.networkGeneratorSeconds cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkGeneratorSeconds.Initialize(this);
			__nameNetworkVariable(networkGeneratorSeconds, "networkGeneratorSeconds");
			NetworkVariableFields.Add(networkGeneratorSeconds);
			if (networkGeneratorConsumers == null)
			{
				throw new Exception("HayInventoryWorldItem.networkGeneratorConsumers cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkGeneratorConsumers.Initialize(this);
			__nameNetworkVariable(networkGeneratorConsumers, "networkGeneratorConsumers");
			NetworkVariableFields.Add(networkGeneratorConsumers);
			if (networkGeneratorHayNeeded == null)
			{
				throw new Exception("HayInventoryWorldItem.networkGeneratorHayNeeded cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkGeneratorHayNeeded.Initialize(this);
			__nameNetworkVariable(networkGeneratorHayNeeded, "networkGeneratorHayNeeded");
			NetworkVariableFields.Add(networkGeneratorHayNeeded);
			if (networkGeneratorBroken == null)
			{
				throw new Exception("HayInventoryWorldItem.networkGeneratorBroken cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkGeneratorBroken.Initialize(this);
			__nameNetworkVariable(networkGeneratorBroken, "networkGeneratorBroken");
			NetworkVariableFields.Add(networkGeneratorBroken);
			if (networkPowerParent == null)
			{
				throw new Exception("HayInventoryWorldItem.networkPowerParent cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkPowerParent.Initialize(this);
			__nameNetworkVariable(networkPowerParent, "networkPowerParent");
			NetworkVariableFields.Add(networkPowerParent);
			if (networkWaterState == null)
			{
				throw new Exception("HayInventoryWorldItem.networkWaterState cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkWaterState.Initialize(this);
			__nameNetworkVariable(networkWaterState, "networkWaterState");
			NetworkVariableFields.Add(networkWaterState);
			if (networkTool == null)
			{
				throw new Exception("HayInventoryWorldItem.networkTool cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkTool.Initialize(this);
			__nameNetworkVariable(networkTool, "networkTool");
			NetworkVariableFields.Add(networkTool);
			if (networkDropId == null)
			{
				throw new Exception("HayInventoryWorldItem.networkDropId cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkDropId.Initialize(this);
			__nameNetworkVariable(networkDropId, "networkDropId");
			NetworkVariableFields.Add(networkDropId);
			if (networkStoredHay == null)
			{
				throw new Exception("HayInventoryWorldItem.networkStoredHay cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkStoredHay.Initialize(this);
			__nameNetworkVariable(networkStoredHay, "networkStoredHay");
			NetworkVariableFields.Add(networkStoredHay);
			if (networkActive == null)
			{
				throw new Exception("HayInventoryWorldItem.networkActive cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkActive.Initialize(this);
			__nameNetworkVariable(networkActive, "networkActive");
			NetworkVariableFields.Add(networkActive);
			if (networkMachineState == null)
			{
				throw new Exception("HayInventoryWorldItem.networkMachineState cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkMachineState.Initialize(this);
			__nameNetworkVariable(networkMachineState, "networkMachineState");
			NetworkVariableFields.Add(networkMachineState);
			if (networkExpandedNeedleType == null)
			{
				throw new Exception("HayInventoryWorldItem.networkExpandedNeedleType cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkExpandedNeedleType.Initialize(this);
			__nameNetworkVariable(networkExpandedNeedleType, "networkExpandedNeedleType");
			NetworkVariableFields.Add(networkExpandedNeedleType);
			if (networkBlueprintCount == null)
			{
				throw new Exception("HayInventoryWorldItem.networkBlueprintCount cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkBlueprintCount.Initialize(this);
			__nameNetworkVariable(networkBlueprintCount, "networkBlueprintCount");
			NetworkVariableFields.Add(networkBlueprintCount);
			if (networkSkinStyle == null)
			{
				throw new Exception("HayInventoryWorldItem.networkSkinStyle cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkSkinStyle.Initialize(this);
			__nameNetworkVariable(networkSkinStyle, "networkSkinStyle");
			NetworkVariableFields.Add(networkSkinStyle);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(4289138779u, __rpc_handler_4289138779, "PlayConveyorSeamCueClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_4289138779(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				((HayInventoryWorldItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((HayInventoryWorldItem)target).PlayConveyorSeamCueClientRpc(value);
				((HayInventoryWorldItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "HayInventoryWorldItem";
		}
	}
}
