using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(Rigidbody))]
	public sealed class PigNpcItem : HandheldItem, IThrownImpactReceiver, IThrownDamageReceiver, ILivingExplosionReceiver, IAnimalToolTarget, IWindForceReceiver
	{
		private static readonly Dictionary<ulong, PigNpcItem> SpawnedByNetworkId = new Dictionary<ulong, PigNpcItem>();

		private const int MaximumGroundHits = 12;

		private const int MaximumFoodRouteHits = 20;

		private const int MaximumFoodRouteOverlaps = 16;

		private const float MinimumFoodApproachStep = 0.28f;

		private const float ScentDecisionMinimumSeconds = 4.5f;

		private const float ScentDecisionMaximumSeconds = 8f;

		[Header("Pig references")]
		[SerializeField]
		private Transform proceduralVisual;

		[Header("Walking")]
		[SerializeField]
		[Min(0.2f)]
		private float hopDistance = 1.25f;

		[SerializeField]
		[Min(0.2f)]
		private float hopDuration = 0.68f;

		[SerializeField]
		[Min(0f)]
		private float minimumPauseSeconds = 0.22f;

		[SerializeField]
		[Min(0f)]
		private float maximumPauseSeconds = 0.72f;

		[SerializeField]
		[Min(30f)]
		private float turnDegreesPerSecond = 420f;

		[SerializeField]
		[Min(0f)]
		private float groundClearance = 0.34f;

		[Header("Terrain navigation")]
		[SerializeField]
		[Range(0.1f, 0.99f)]
		private float minimumNavigationNormalY = 0.72f;

		[SerializeField]
		[Min(0.5f)]
		private float navigationGroundProbeHeight = 4f;

		[SerializeField]
		[Range(1f, 6f)]
		private int navigationAlternateHeadingPairs = 4;

		[SerializeField]
		[Range(5f, 90f)]
		private float navigationAlternateAngleDegrees = 35f;

		[SerializeField]
		[Min(0.02f)]
		private float navigationBlockedRetrySeconds = 0.16f;

		[Tooltip("How much outward bias is added when a pig follows the tangent of a wall or prop.")]
		[SerializeField]
		[Range(0.05f, 0.45f)]
		private float navigationSurfaceOutwardBias = 0.18f;

		[Tooltip("Small inward tolerance for contacts already touching the pig; zero is strict.")]
		[SerializeField]
		[Range(0f, 0.35f)]
		private float navigationOverlapInwardTolerance = 0.06f;

		[Tooltip("Consecutive blocked time before choosing a committed deterministic escape.")]
		[SerializeField]
		[Min(0.2f)]
		private float navigationStallSeconds = 0.85f;

		[SerializeField]
		[Min(0.2f)]
		private float navigationUnstuckCommitSeconds = 1.35f;

		[Header("Roaming and food")]
		[SerializeField]
		[Min(2f)]
		private float homeRadius = 32f;

		[SerializeField]
		[Min(2f)]
		private float foodSearchRadius = 26f;

		[SerializeField]
		[Min(0.1f)]
		private float eatDistance = 0.82f;

		[SerializeField]
		[Min(1f)]
		private int satietyCapacity = 50;

		[SerializeField]
		[Min(1f)]
		private float satiatedSeconds = 95f;

		[SerializeField]
		[Range(0f, 1f)]
		private float domeVisitChance = 0.3f;

		[SerializeField]
		[Min(1f)]
		private float domeDepartureMargin = 15f;

		[SerializeField]
		[Min(0.05f)]
		private float foodScanInterval = 0.55f;

		[SerializeField]
		[Min(0.05f)]
		private float eatCooldown = 0.75f;

		[SerializeField]
		[Min(0.5f)]
		private float satiatedPathFoodRadius = 3.2f;

		[SerializeField]
		[Min(0.2f)]
		private float satiatedPathHalfWidth = 1.25f;

		[SerializeField]
		[Min(1f)]
		private int maximumMealsPerVisit = 2;

		[SerializeField]
		[Min(1f)]
		private float maximumForagingSeconds = 32f;

		[SerializeField]
		[Min(0f)]
		private float minimumForagingCooldown = 45f;

		[SerializeField]
		[Min(0f)]
		private float maximumForagingCooldown = 85f;

		[SerializeField]
		[Min(1f)]
		private float minimumThrowDeterrenceSeconds = 24f;

		[SerializeField]
		[Min(1f)]
		private float maximumThrowDeterrenceSeconds = 38f;

		[Header("Grazing")]
		[SerializeField]
		[Min(2f)]
		private float minimumGrazingInterval = 12f;

		[SerializeField]
		[Min(2f)]
		private float maximumGrazingInterval = 22f;

		[SerializeField]
		[Min(1f)]
		private float minimumGrazingDuration = 3.5f;

		[SerializeField]
		[Min(1f)]
		private float maximumGrazingDuration = 5.5f;

		[Header("Charged throw")]
		[SerializeField]
		[Min(0.1f)]
		private float fullChargeSeconds = 1.05f;

		[Tooltip("Minimum base launch impulse before the pig-only multiplier.")]
		[SerializeField]
		[Min(0f)]
		private float minimumThrowImpulse = 6f;

		[Tooltip("Maximum base launch impulse at full charge before the pig-only multiplier.")]
		[SerializeField]
		[Min(0.1f)]
		private float maximumThrowImpulse = 17.5f;

		[Tooltip("Pig-only throw multiplier. This is intentionally separate from ordinary items.")]
		[SerializeField]
		[Min(1f)]
		private float throwImpulseScale = 10f;

		[SerializeField]
		[Min(0f)]
		private float throwerCollisionGraceSeconds = 0.22f;

		[Header("Slope recovery")]
		[SerializeField]
		[Min(0.1f)]
		private float slopeSlideAcceleration = 6.5f;

		[SerializeField]
		[Min(0.1f)]
		private float slopeSlideTargetSpeed = 4.25f;

		[Header("Campfire cooking")]
		[SerializeField]
		[Min(1f)]
		private float secondsToFullyCook = 8f;

		[Header("Health")]
		[SerializeField]
		[Min(0f)]
		private float minimumDamageImpactSpeed = 1.25f;

		[SerializeField]
		[Min(0.25f)]
		private float deathPresentationSeconds = 4.4f;

		[SerializeField]
		[Min(0.1f)]
		private float deathFadeSeconds = 0.9f;

		[SerializeField]
		[Min(0f)]
		private float deathSideFallTorque = 3.25f;

		[SerializeField]
		[Min(0f)]
		private float deathLinearDamping = 0.72f;

		[SerializeField]
		[Min(0f)]
		private float deathAngularDamping = 3.4f;

		[SerializeField]
		[Min(0.25f)]
		private float damageFleeSeconds = 5.5f;

		[SerializeField]
		[Min(1f)]
		private float damageFleeDistanceMultiplier = 1.5f;

		[SerializeField]
		[Min(1f)]
		private float damageFleeSpeedMultiplier = 1.8f;

		[SerializeField]
		[Min(0.05f)]
		private float damageFlashSeconds = 0.28f;

		private readonly NetworkVariable<int> networkSatiety = new NetworkVariable<int>(0);

		private readonly NetworkVariable<double> networkHopStartedAt = new NetworkVariable<double>(-1.0);

		private readonly NetworkVariable<float> networkHopDuration = new NetworkVariable<float>(0.68f);

		private readonly NetworkVariable<double> networkGrazingStartedAt = new NetworkVariable<double>(-1.0);

		private readonly NetworkVariable<float> networkGrazingDuration = new NetworkVariable<float>(0f);

		private readonly NetworkVariable<bool> networkInventoryStowed = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<bool> networkShredderIntake = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<uint> networkLandingSequence = new NetworkVariable<uint>(0u);

		private readonly NetworkVariable<float> networkCooked01 = new NetworkVariable<float>(0f);

		private readonly NetworkVariable<byte> networkHealth = new NetworkVariable<byte>(20);

		private readonly NetworkVariable<bool> networkDead = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<double> networkDeathStartedAt = new NetworkVariable<double>(-1.0);

		private readonly RaycastHit[] groundHits = new RaycastHit[12];

		private readonly RaycastHit[] foodRouteHits = new RaycastHit[20];

		private readonly Collider[] foodRouteOverlaps = new Collider[16];

		private readonly List<(Collider item, Collider holder)> ignoredThrowCollisions = new List<(Collider, Collider)>(12);

		private readonly Dictionary<int, uint> acceptedThrowSequenceBySource = new Dictionary<int, uint>(24);

		private Vector3 preparedHome;

		private int preparedSeed;

		private bool preparedMayVisitDome = true;

		private bool preparedFromSave;

		private Vector3 homePosition;

		private WildlifePlayArea roamingPlayArea;

		private System.Random serverRandom;

		private Vector3 serverGoal;

		private Vector3 serverHopStart;

		private Vector3 serverHopEnd;

		private Quaternion serverHopStartRotation;

		private Quaternion serverHopEndRotation;

		private double serverHopStartedAt = -1.0;

		private float serverCurrentHopDuration = 0.68f;

		private float serverPauseUntil;

		private float nextFoodScanAt;

		private float nextEatAt;

		private bool serverGrazingWhileWalking;

		private float nextGrazingAt;

		private PigGrazingRig grazingRig;

		private float satiatedAt = float.NegativeInfinity;

		private float foragingEndsAt;

		private float nextForagingVisitAt;

		private float nextScentDecisionAt;

		private float nextStaleHayDecisionAt;

		private float foragingDeterredUntil = float.NegativeInfinity;

		private float restoreThrowCollisionsAt;

		private float serverThrownAt = float.NegativeInfinity;

		private float nextThrownImpactAt;

		private float nextThrownBodyImpactAt;

		private bool serverThrownBodyImpactArmed;

		private float ownerChargeStartedAt = -1f;

		private double serverChargeStartedAt = -1.0;

		private HayPiecePickup foodTarget;

		private CarrotFindItem carrotTarget;

		private float nextCarrotScan;

		private float nextCarrotFoodScan;

		private float carrotLureIgnoredUntil = float.NegativeInfinity;

		internal const float BlockedLureCooldownSeconds = 10f;

		internal const float LureNoProgressSeconds = 4f;

		private CarrotFindItem lureProgressTarget;

		private float lureBestDistance = float.PositiveInfinity;

		private float lureProgressSince;

		private float nextNearbyFoodScanAt;

		private Transform proceduralVisualCached;

		private Vector3 visualRestPosition;

		private Quaternion visualRestRotation;

		private Vector3 visualRestScale;

		private bool serverPrimed;

		private bool prepared;

		private bool mayVisitDome;

		private bool isForagingVisit;

		private bool isStaleHayCleanupVisit;

		private bool approachingScentZone;

		private int mealsThisVisit;

		private Collider[] inventoryStowedColliders = Array.Empty<Collider>();

		private bool[] inventoryStowedColliderStates = Array.Empty<bool>();

		private bool inventoryVisualWasActive = true;

		private bool inventoryStowedPresentationApplied;

		private uint localLandingSequence;

		private bool serverDynamicLandingSignaled;

		private Vector3 serverPreviousHopHeading;

		private Vector3 serverPreviousHopStart;

		private bool serverHasPreviousHopStart;

		private float serverBacktrackDiversionSign = 1f;

		private float serverTerrainDiversionSign = 1f;

		private float serverBlockedSince = float.NegativeInfinity;

		private float serverGoalBlockedSince = float.NegativeInfinity;

		private HayPiecePickup unreachableFood;

		private float unreachableFoodUntil;

		private float serverUnstuckUntil = float.NegativeInfinity;

		private Vector3 serverUnstuckHeading;

		private int serverStallRedirectSequence;

		private bool serverFleeingTornado;

		private bool serverHurryingToHeldCarrot;

		internal const float HeldCarrotStrideMultiplier = 1.3f;

		internal const float HeldCarrotSpeedMultiplier = 1.9f;

		private float serverFleeBiasDegrees;

		private bool serverFleeingFromDamage;

		private float serverDamageFleeUntil = float.NegativeInfinity;

		private Vector3 serverDamageSourceWorld;

		private float serverDamageFleeBiasDegrees;

		private float serverCooked01;

		private float nextCookReplicationAt;

		private float nextGruntAt;

		private float nextDamageGruntAt;

		private Renderer[] cookRenderers = Array.Empty<Renderer>();

		private Color[] cookBaseColors = Array.Empty<Color>();

		private MaterialPropertyBlock cookPropertyBlock;

		private float appliedCooked01 = float.NegativeInfinity;

		private float damageFlashStartedAt = float.NegativeInfinity;

		private float appliedDamageFlash = float.NegativeInfinity;

		private readonly List<WildlifeDeathPresentation.FadingMaterial> deathFadingMaterials = new List<WildlifeDeathPresentation.FadingMaterial>(8);

		private float buriedInHaySince = -1f;

		private ulong lastHandlerClientIdServer = ulong.MaxValue;

		private float lastHandlerReleasedAt = float.NegativeInfinity;

		private const float ThrowerReturnWindowSeconds = 20f;

		private readonly Collider[] escapeHits = new Collider[24];

		private static readonly Vector3[] EscapeDirections = new Vector3[8]
		{
			Vector3.forward,
			Vector3.back,
			Vector3.left,
			Vector3.right,
			new Vector3(0.7071f, 0f, 0.7071f),
			new Vector3(-0.7071f, 0f, 0.7071f),
			new Vector3(0.7071f, 0f, -0.7071f),
			new Vector3(-0.7071f, 0f, -0.7071f)
		};

		private float windDrivenUntil;

		internal bool IsThrownProjectileServer
		{
			get
			{
				if (!base.IsHeld && !InventoryStowed && !IsDead)
				{
					return Time.unscaledTime - serverThrownAt <= 2.5f;
				}
				return false;
			}
		}

		public override bool UsesChargedThrowInput => true;

		public override bool IsAvailableAsHandheld
		{
			get
			{
				if (!InventoryStowed)
				{
					return !IsDead;
				}
				return false;
			}
		}

		public bool InventoryStowed => networkInventoryStowed.Value;

		public bool IsBeingShredded => networkShredderIntake.Value;

		internal ulong LastThrowerClientIdServer { get; private set; } = ulong.MaxValue;

		internal float HotbarFullChargeSeconds => Mathf.Max(0.1f, fullChargeSeconds);

		public float Hunger01 => 1f - Mathf.Clamp01((float)networkSatiety.Value / (float)Mathf.Max(1, satietyCapacity));

		public bool IsSatiated => networkSatiety.Value >= Mathf.Max(1, satietyCapacity);

		public float Cooked01 => Mathf.Clamp01(networkCooked01.Value);

		public byte Health => networkHealth.Value;

		public bool IsDead => networkDead.Value;

		bool ILivingExplosionReceiver.IsAliveForExplosion => !IsDead;

		private static bool PlayerHayOffLimits
		{
			get
			{
				if (HaystackDirector.ActiveServerDirector != null)
				{
					return HaystackDirector.ActiveServerDirector.PigsIgnorePlayerHayServer;
				}
				return false;
			}
		}

		bool IAnimalToolTarget.CanReceiveToolStrike
		{
			get
			{
				if (!IsDead && !base.IsHeld && !InventoryStowed)
				{
					return !IsBeingShredded;
				}
				return false;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetSpawnedPigs()
		{
			SpawnedByNetworkId.Clear();
		}

		protected override bool ShouldEnableColliderForMode(Collider collider, HandheldItemMode mode)
		{
			if (!networkInventoryStowed.Value)
			{
				return base.ShouldEnableColliderForMode(collider, mode);
			}
			return false;
		}

        private bool configuredChestPig;
        internal bool IsChestCarryPig => configuredChestPig || (IsSpawned && chestHayEaten.Value >= 0);
        private readonly NetworkVariable<int> chestHayEaten = new NetworkVariable<int>(-1);
        private int savedChestHay;
        private TextMesh hayLabel;
        private int displayedHay = -1;
        private string displayedLanguage;

        private void UpdateChestHayLabel()
        {
            var camera = Camera.main;
            bool visible = IsSpawned && chestHayEaten.Value >= 0 && !InventoryStowed && !IsDead && !IsBeingShredded && camera;
            if (!visible)
            {
                if (hayLabel) hayLabel.gameObject.SetActive(false);
                return;
            }
            if (!hayLabel)
            {
                hayLabel = new GameObject("Chest pig hay counter").AddComponent<TextMesh>();
                hayLabel.transform.SetParent(transform, false);
                hayLabel.anchor = TextAnchor.MiddleCenter;
                hayLabel.alignment = TextAlignment.Center;
                hayLabel.fontSize = 64;
                hayLabel.characterSize = .055f;
            }
            hayLabel.gameObject.SetActive(true);
            hayLabel.transform.SetPositionAndRotation(transform.position + Vector3.up * .95f, camera.transform.rotation);
            string language = GameLocalization.CurrentCode;
            if (displayedHay == chestHayEaten.Value && displayedLanguage == language) return;
            displayedHay = chestHayEaten.Value;
            displayedLanguage = language;
            hayLabel.font = HaystackDirector.FarmFont(language);
            hayLabel.GetComponent<MeshRenderer>().sharedMaterial = hayLabel.font.material;
            hayLabel.text = GameLocalizationSupplement.ForDisplay(
                GameLocalization.Format("Hay eaten: {0:N0}", displayedHay), language);
        }

        private const float ChestCarryReach = HaystackDirector.FindInteractionRange;
        private float nextChestMeal;
        private float shoulderLiftStarted;

        internal static PigNpcItem FindNearbyChestCarryPig(Vector3 position)
        {
            PigNpcItem nearest = null;
            float bestDistance = ChestCarryReach * ChestCarryReach;
            foreach (var pig in SpawnedByNetworkId.Values)
            {
                if (!pig || !pig.IsChestCarryPig || !pig.IsWorldPickup || pig.IsDead || pig.IsHeld) continue;
                float distance = (pig.transform.position - position).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                nearest = pig;
            }
            return nearest;
        }

        internal void ConfigureChestCarryPigServer(Vector3 home, int seed, int hayEaten = 0)
        {
            ConfigureBeforeSpawnServer(home, seed, visitsDome: false);
            configuredChestPig = true;
            savedChestHay = hayEaten;
        }

        private Pose ChestShoulderPose(HandheldItemController holder)
        {
            var root = holder.transform;
            float lift = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - shoulderLiftStarted) / .32f);
            Vector3 shoulder = Vector3.Lerp(new Vector3(.23f, .92f, .5f), new Vector3(.37f, 1.48f, .04f), lift);
            return new Pose(root.TransformPoint(shoulder), root.rotation * Quaternion.Euler(0f, 180f, -8f));
        }

        protected override bool TryGetFilmedObserverPose(HandheldItemController holder, out Pose pose)
        {
            if (IsChestCarryPig && holder != null)
            {
                pose = ChestShoulderPose(holder);
                return true;
            }
            return base.TryGetFilmedObserverPose(holder, out pose);
        }

		public void ConfigureBeforeSpawnServer(Vector3 home, int seed, bool visitsDome)
		{
			if (base.IsSpawned)
			{
				throw new InvalidOperationException("Pig population must configure a pig before spawning it.");
			}
			preparedHome = home;
			preparedSeed = seed;
			preparedMayVisitDome = visitsDome;
			prepared = true;
		}

		internal void ConfigureRestoredBeforeSpawnServer(Vector3 home, int seed, bool visitsDome, bool chestCarryPig, int hayEaten)
		{
			ConfigureBeforeSpawnServer(home, seed, visitsDome && !chestCarryPig);
			configuredChestPig = chestCarryPig;
            savedChestHay = hayEaten;
			preparedFromSave = true;
		}

		internal NeedlePigSaveData CaptureSaveServer()
		{
			Vector3 position = base.transform.position;
			bool flag = IsFinite(position);
			Vector3 vector = (serverPrimed ? homePosition : position);
			float y = base.transform.eulerAngles.y;
			return new NeedlePigSaveData
			{
				position = (flag ? position : Vector3.zero),
				yaw = (float.IsFinite(y) ? y : 0f),
				home = (IsFinite(vector) ? vector : (flag ? position : Vector3.zero)),
				visitsDome = (!serverPrimed || mayVisitDome),
				chestCarryPig = IsChestCarryPig,
                hayEaten = Mathf.Max(0, chestHayEaten.Value),
				respawn = (!flag || IsDead || IsBeingShredded || InventoryStowed)
			};
		}

		protected override void Awake()
		{
			base.Awake();
			HayHeldPresentationProfile hayHeldPresentationProfile = HayHeldPresentationProfiles.ForTool(HayTool.Pig);
			ConfigureHeldPresentationRuntime(base.VisualRoot, HandSide.Right, configuredOccupiesBothHands: false, hayHeldPresentationProfile.OwnerPosition, hayHeldPresentationProfile.OwnerEuler, hayHeldPresentationProfile.OwnerRightGripLocalPosition, hayHeldPresentationProfile.OwnerLeftGripLocalPosition, new Vector3(0f, 0.05f, 0f), hayHeldPresentationProfile.OwnerScale, hayHeldPresentationProfile.ObserverScale, default, configuredHeldVisualScaleIsWorldSpace: false, hayHeldPresentationProfile.OwnerItemOffsetPosition, hayHeldPresentationProfile.OwnerItemOffsetEuler, hayHeldPresentationProfile.ObserverItemOffsetPosition, hayHeldPresentationProfile.ObserverItemOffsetEuler, hayHeldPresentationProfile.OwnerItemOffsetScale, hayHeldPresentationProfile.ObserverItemOffsetScale);
			ConfigureObserverHeldPoseRuntime(hayHeldPresentationProfile.ObserverPosition, hayHeldPresentationProfile.ObserverEuler, hayHeldPresentationProfile.ObserverItemOffsetPosition, hayHeldPresentationProfile.ObserverItemOffsetEuler, hayHeldPresentationProfile.ObserverItemOffsetScale);
			ConfigureObserverHeldGripsRuntime(hayHeldPresentationProfile.ObserverRightGripLocalPosition, hayHeldPresentationProfile.ObserverLeftGripLocalPosition);
			if (proceduralVisual == null && base.VisualRoot != null && base.VisualRoot.childCount > 0)
			{
				proceduralVisual = base.VisualRoot.GetChild(0);
			}
			proceduralVisualCached = proceduralVisual;
			if (proceduralVisualCached != null)
			{
				visualRestPosition = proceduralVisualCached.localPosition;
				visualRestRotation = proceduralVisualCached.localRotation;
				visualRestScale = proceduralVisualCached.localScale;
			}
			grazingRig = PigGrazingRig.Create(proceduralVisualCached);
			CacheCookRenderers();
		}

		public override Quaternion GetHeldWristOffset(HandSide hand)
		{
			HayHeldPresentationProfile hayHeldPresentationProfile = HayHeldPresentationProfiles.ForTool(HayTool.Pig);
			return Quaternion.Euler((hand == HandSide.Left) ? hayHeldPresentationProfile.LeftWristEuler : hayHeldPresentationProfile.RightWristEuler);
		}

		public override Quaternion GetHeldWristOffset(HandSide hand, bool firstPerson)
		{
			HayHeldPresentationProfile hayHeldPresentationProfile = HayHeldPresentationProfiles.ForTool(HayTool.Pig);
			return Quaternion.Euler((!firstPerson) ? ((hand == HandSide.Left) ? hayHeldPresentationProfile.ObserverLeftWristEuler : hayHeldPresentationProfile.ObserverRightWristEuler) : ((hand == HandSide.Left) ? hayHeldPresentationProfile.OwnerLeftWristEuler : hayHeldPresentationProfile.OwnerRightWristEuler));
		}

		public override bool HeldWristUsesItemLocalOrientation(bool firstPerson)
		{
			HayHeldPresentationProfile hayHeldPresentationProfile = HayHeldPresentationProfiles.ForTool(HayTool.Pig);
			if (!firstPerson)
			{
				return hayHeldPresentationProfile.ObserverWristsUseItemLocalOrientation;
			}
			return hayHeldPresentationProfile.OwnerWristsUseItemLocalOrientation;
		}

		void ILivingExplosionReceiver.ReceiveExplosionServer(Vector3 origin)
		{
			TryApplyExplosionDamageServer(origin);
		}

		public override void OnNetworkSpawn()
		{
			LivingExplosionDamage.Register(this);
			base.OnNetworkSpawn();
			if (base.NetworkObjectId != 0L)
			{
				SpawnedByNetworkId[base.NetworkObjectId] = this;
			}
			NetworkVariable<bool> networkVariable = networkInventoryStowed;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleInventoryStowedChanged));
			NetworkVariable<byte> networkVariable2 = networkHealth;
			networkVariable2.OnValueChanged = (NetworkVariable<byte>.OnValueChangedDelegate)Delegate.Combine(networkVariable2.OnValueChanged, new NetworkVariable<byte>.OnValueChangedDelegate(HandleHealthChanged));
			NetworkVariable<bool> networkVariable3 = networkDead;
			networkVariable3.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable3.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleDeadChanged));
			localLandingSequence = networkLandingSequence.Value;
			ApplyInventoryStowedPresentation(networkInventoryStowed.Value);
			if (IsDead)
			{
				ConfigureCorpsePhysics();
			}
			if (base.IsServer)
			{
				chestHayEaten.Value = IsChestCarryPig ? Mathf.Max(0, savedChestHay) : -1;
                serverCooked01 = Mathf.Clamp01(networkCooked01.Value);
				homePosition = (prepared ? preparedHome : base.transform.position);
				roamingPlayArea = WildlifePlayArea.Capture(homePosition, 70f);
				mayVisitDome = !prepared || preparedMayVisitDome;
				int seed = (prepared ? preparedSeed : ((int)base.NetworkObjectId * 486187739));
				serverRandom = new System.Random(seed);
				serverBacktrackDiversionSign = ((serverRandom.NextDouble() < 0.5) ? (-1f) : 1f);
				serverTerrainDiversionSign = ((serverRandom.NextDouble() < 0.5) ? (-1f) : 1f);
				serverFleeingTornado = false;
				serverFleeingFromDamage = false;
				serverDamageFleeUntil = float.NegativeInfinity;
				serverHasPreviousHopStart = false;
				serverBlockedSince = float.NegativeInfinity;
				serverUnstuckUntil = float.NegativeInfinity;
				serverUnstuckHeading = Vector3.zero;
				serverStallRedirectSequence = 0;
				networkSatiety.Value = 0;
				networkHealth.Value = 20;
				networkDeathStartedAt.Value = -1.0;
				networkDead.Value = false;
				acceptedThrowSequenceBySource.Clear();
				isForagingVisit = false;
				isStaleHayCleanupVisit = false;
				approachingScentZone = false;
				mealsThisVisit = 0;
				nextForagingVisitAt = Time.unscaledTime + 4f + (float)serverRandom.NextDouble() * 8f;
				nextScentDecisionAt = nextForagingVisitAt;
				nextStaleHayDecisionAt = Time.unscaledTime + 0.8f;
				foragingDeterredUntil = float.NegativeInfinity;
				nextGruntAt = Time.unscaledTime + 5f + (float)serverRandom.NextDouble() * 8f;
				networkGrazingStartedAt.Value = -1.0;
				ScheduleNextGrazingServer(0f);
				Vector3 vector = base.transform.position;
				if (preparedFromSave)
				{
					bool hasGround = TerrainSandService.TryGetTerrainHeight(vector, out var height);
					vector = PigSavePolicy.KeepAboveGround(vector, hasGround, height, groundClearance);
				}
				PrepareForRoamingServer(vector, !preparedFromSave);
				ChooseRoamingGoalServer();
				serverPauseUntil = Time.unscaledTime + 0.35f + (float)serverRandom.NextDouble() * 0.45f;
				serverPrimed = true;
			}
		}

		public override void OnNetworkDespawn()
		{
			LivingExplosionDamage.Unregister(this);
			if (base.NetworkObjectId != 0L && SpawnedByNetworkId.TryGetValue(base.NetworkObjectId, out var value) && value == this)
			{
				SpawnedByNetworkId.Remove(base.NetworkObjectId);
			}
			NetworkVariable<bool> networkVariable = networkInventoryStowed;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleInventoryStowedChanged));
			NetworkVariable<byte> networkVariable2 = networkHealth;
			networkVariable2.OnValueChanged = (NetworkVariable<byte>.OnValueChangedDelegate)Delegate.Remove(networkVariable2.OnValueChanged, new NetworkVariable<byte>.OnValueChangedDelegate(HandleHealthChanged));
			NetworkVariable<bool> networkVariable3 = networkDead;
			networkVariable3.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable3.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleDeadChanged));
			BuriedFindPolishPresentation.SetWorldCarryThrowCharge(this, charging: false, HotbarFullChargeSeconds);
			ownerChargeStartedAt = -1f;
			RestoreIgnoredThrowCollisions();
			base.OnNetworkDespawn();
		}

		public override void OnDestroy()
		{
			WildlifeDeathPresentation.ReleaseFadingMaterials(deathFadingMaterials);
			base.OnDestroy();
		}

		protected override void OnDisable()
		{
			BuriedFindPolishPresentation.SetWorldCarryThrowCharge(this, charging: false, HotbarFullChargeSeconds);
			ownerChargeStartedAt = -1f;
			base.OnDisable();
		}

		public override string GetContextPromptOwner(HandheldItemController holder)
		{
			if (!base.IsHeld)
			{
				return string.Empty;
			}
			return "HOLD RIGHT CLICK  Throw    G  Drop";
		}

		public static bool TryFeedAimedOwner(PhysicsPlayerController player, HandheldItemController holder)
		{
			if (player == null || !player.IsOwner || !CanFeedAimedOwner(holder))
			{
				return false;
			}
			PigNpcItem pigNpcItem = (PigNpcItem)holder.HoveredPickupItem;
			HayPiecePickup hayPiecePickup = ResolveHeldFood(holder);
			if (hayPiecePickup == null)
			{
				HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
				if (activeLocalDirector == null || !HoldsCarrotOwner(holder))
				{
					return false;
				}
				pigNpcItem.PlayPigEatLocal();
				activeLocalDirector.RequestFeedCarrotToPigOwner(pigNpcItem);
				FirstTimeShopTutorial.NotePigFed();
				return true;
			}
			uint num = hayPiecePickup.AnticipateConsumptionOwner(holder);
			if (num != 0)
			{
				pigNpcItem.PlayPigEatLocal();
			}
			FirstTimeShopTutorial.NotePigFed();
			pigNpcItem.RequestFeedServerRpc(new NetworkObjectReference(holder.NetworkObject), new NetworkObjectReference(hayPiecePickup.NetworkObject), num);
			return true;
		}

		internal bool TryFeedFromToolOwner(PhysicsPlayerController player)
		{
			if (player == null || !player.IsOwner || !base.IsWorldPickup || base.IsHeld || IsDead || IsBeingShredded || !player.TryGetComponent<HandheldItemController>(out var component))
			{
				return false;
			}
			PlayPigEatLocal();
			FirstTimeShopTutorial.NotePigFed();
			RequestFeedFromToolServerRpc(new NetworkObjectReference(component.NetworkObject));
			return true;
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestFeedFromToolServerRpc(NetworkObjectReference holderReference, RpcParams rpcParams = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(2839668474u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in holderReference, default(FastBufferWriter.ForNetworkSerializable));
				__endSendRpc(ref bufferWriter, 2839668474u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			ulong senderClientId = rpcParams.Receive.SenderClientId;
			if (base.IsServer && base.IsSpawned && base.IsWorldPickup && !base.IsHeld && !InventoryStowed && !IsBeingShredded && holderReference.TryGet(out var networkObject) && !(networkObject == null) && networkObject.OwnerClientId == senderClientId && !(Vector3.Distance(networkObject.transform.position, base.transform.position) > 4f))
			{
				HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
				if (!(activeServerDirector == null) && activeServerDirector.TryFeedPigFromToolServer(this, senderClientId))
				{
					networkSatiety.Value = Mathf.Max(1, satietyCapacity);
					NeedleRunFunStats.RecordPigFed(senderClientId, base.transform.position + Vector3.up * 0.4f);
					satiatedAt = Time.unscaledTime;
					PlayPigEatRpc(senderClientId);
					FinishForagingVisitServer(leaveDome: true);
					BeginGrazingServer(2.2f, keepWalking: true);
				}
			}
		}

		internal static bool CanFeedAimedOwner(HandheldItemController holder)
		{
			if (holder != null && holder.IsOwner && holder.HoveredPickupItem is PigNpcItem { IsWorldPickup: not false, IsHeld: false, InventoryStowed: false, IsBeingShredded: false, IsDead: false } && SearchPileModes.ActiveMode == SearchPileMode.NeedleInHay)
			{
				if (!(ResolveHeldFood(holder) != null))
				{
					return HoldsCarrotOwner(holder);
				}
				return true;
			}
			return false;
		}

		private static bool HoldsCarrotOwner(HandheldItemController holder)
		{
			if (FullGameFeatures.Enabled && holder != null && HaystackDirector.ActiveLocalDirector != null)
			{
				return HaystackDirector.ActiveLocalDirector.GetEquippedTool(holder.OwnerClientId) == HayTool.Carrot;
			}
			return false;
		}

		private static HayPiecePickup ResolveHeldFood(HandheldItemController holder)
		{
			HayPiecePickup hayPiecePickup = holder.GetHeldItem(HandSide.Right) as HayPiecePickup;
			if (hayPiecePickup != null && hayPiecePickup.IsHeld && !hayPiecePickup.IsNeedle)
			{
				return hayPiecePickup;
			}
			HayPiecePickup hayPiecePickup2 = holder.GetHeldItem(HandSide.Left) as HayPiecePickup;
			if (!(hayPiecePickup2 != null) || !hayPiecePickup2.IsHeld || hayPiecePickup2.IsNeedle)
			{
				return null;
			}
			return hayPiecePickup2;
		}

		public override bool TryPrimaryUseOwner(HandheldItemController holder)
		{
			return false;
		}

		public override Pose GetHeldPose(HandheldItemController holder, bool authoritativeServerPose)
		{
            if (IsChestCarryPig && authoritativeServerPose && holder != null) return ChestShoulderPose(holder);
			Pose heldPose = base.GetHeldPose(holder, authoritativeServerPose);
			float num = PigHopMotion.Smooth01(authoritativeServerPose ? ResolveServerCharge01() : ResolveOwnerCharge01()) * 0.16f;
			heldPose.position -= heldPose.rotation * Vector3.forward * num;
			return heldPose;
		}

		public override void BeginChargedThrowOwner(HandheldItemController holder)
		{
			if (base.IsHeld && !(holder == null) && holder.IsOwner)
			{
				ownerChargeStartedAt = Time.unscaledTime;
				BuriedFindPolishPresentation.SetWorldCarryThrowCharge(this, charging: true, HotbarFullChargeSeconds);
				BeginChargeServerRpc();
			}
		}

		public override void ReleaseChargedThrowOwner(HandheldItemController holder)
		{
			if (base.IsHeld && !(holder == null) && holder.IsOwner)
			{
				ownerChargeStartedAt = -1f;
				BuriedFindPolishPresentation.SetWorldCarryThrowCharge(this, charging: false, HotbarFullChargeSeconds);
				Vector3 requestedDirection = (holder.TryGetViewPose(authoritativeServerPose: false, out var pose) ? (pose.rotation * Vector3.forward) : base.transform.forward);
				ReleaseChargeServerRpc(requestedDirection);
			}
		}

		public override void CancelChargedThrowPresentationOwner(HandheldItemController holder)
		{
			if (!(holder == null) && holder.IsOwner)
			{
				ownerChargeStartedAt = -1f;
				BuriedFindPolishPresentation.SetWorldCarryThrowCharge(this, charging: false, HotbarFullChargeSeconds);
			}
		}

		public override void CancelChargedThrowForEquipmentChangeOwner(HandheldItemController holder)
		{
			bool num = ownerChargeStartedAt >= 0f;
			CancelChargedThrowPresentationOwner(holder);
			if (num && base.IsSpawned && base.IsHeld)
			{
				CancelChargeServerRpc();
			}
		}

		protected override bool CanPickupServer(HandheldItemController holder, HandSide hand, out string rejection)
		{
			if (holder == null || !PigCarryPolicy.CanPickupWithHeldItems(holder.HasAnyHeldItem))
			{
				rejection = "Both hands must be free to pick up this pig";
				return false;
			}
			return base.CanPickupServer(holder, hand, out rejection);
		}

		protected override void OnPickedUpServer(HandheldItemController holder, HandSide hand)
		{
            shoulderLiftStarted = Time.unscaledTime;
			CancelGrazingServer();
			serverHopStartedAt = -1.0;
			networkHopStartedAt.Value = -1.0;
			serverDynamicLandingSignaled = false;
			serverChargeStartedAt = -1.0;
			foodTarget = null;
			isForagingVisit = false;
			isStaleHayCleanupVisit = false;
			approachingScentZone = false;
			mealsThisVisit = 0;
			serverThrownBodyImpactArmed = false;
			if (base.Body != null)
			{
				base.Body.constraints = (RigidbodyConstraints)80;
			}
			base.OnPickedUpServer(holder, hand);
		}

		protected override void OnReleasedServer(HandheldItemController holder, bool forced)
		{
			serverChargeStartedAt = -1.0;
			if (holder != null && holder.IsOwner)
			{
				BuriedFindPolishPresentation.SetWorldCarryThrowCharge(this, charging: false, HotbarFullChargeSeconds);
			}
			ownerChargeStartedAt = -1f;
			if (base.IsServer && holder != null)
			{
				lastHandlerClientIdServer = holder.OwnerClientId;
				lastHandlerReleasedAt = Time.unscaledTime;
			}
			base.OnReleasedServer(holder, forced);
			BeginDynamicRecoveryServer();
		}

		internal void BeginCannonFlightServer()
		{
			if (base.IsServer && !(base.Body == null))
			{
				BeginDynamicRecoveryServer();
				base.Body.maxLinearVelocity = Mathf.Max(base.Body.maxLinearVelocity, 120f);
				serverThrownAt = Time.unscaledTime;
				serverThrownBodyImpactArmed = true;
				ApplyThrowDeterrenceServer();
			}
		}

		protected override void OnServerFixedUpdate()
		{
			if (base.IsSpawned && HaystackDirector.IsLoadedCannonPayload(base.NetworkObjectId))
			{
				return;
			}
			base.OnServerFixedUpdate();
			if (base.IsServer && (base.IsHeld || InventoryStowed || IsBeingShredded || IsDead || (base.Body != null && !base.Body.isKinematic)))
			{
				CancelGrazingServer();
			}
			if (!base.IsServer || !serverPrimed || base.Body == null || InventoryStowed || IsBeingShredded)
			{
				return;
			}
			if (IsDead)
			{
				if (ResolveDeathElapsedSeconds() >= Mathf.Max(0.25f, deathPresentationSeconds))
				{
					HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
					if (activeServerDirector != null)
					{
						PigPopulationRuntime.RespawnAfterShreddingServer(this, activeServerDirector);
					}
				}
				return;
			}
			RestoreIgnoredThrowCollisionsWhenDue();
			UpdateCampfireCookingServer();
			UpdateVocalizationServer();
			if (base.IsHeld)
			{
				return;
			}
			if (CampfireBurnZone.TryGetPigSlide(base.Body.position, out var direction))
			{
				float num = Vector3.Dot(base.Body.linearVelocity, direction);
				if (num < 3f)
				{
					((IWindForceReceiver)this).ApplyWindServer(direction * Mathf.Min(3f - num, 8f * Time.fixedDeltaTime));
				}
				return;
			}
			UpdateSatietyServer();
            if (IsChestCarryPig)
            {
                if (!base.Body.isKinematic) { RecoverDynamicBodyServer(); return; }
                if (serverHopStartedAt >= 0.0) { AdvanceHopServer(); return; }
                if (Time.time >= nextChestMeal && TryGetGroundSupportServer(out _) &&
                    Mathf.Abs(base.Body.linearVelocity.y) < .65f)
                {
                    nextChestMeal = Time.time + HaystackDirector.NormalHandGrabInterval;
                    var director = HaystackDirector.ActiveServerDirector;
                    if (director && director.TryFeedChestPigServer(transform.position, transform.forward, out var biteDirection, out int eaten))
                    {
                        chestHayEaten.Value += eaten;
                        base.Body.rotation = Quaternion.LookRotation(biteDirection, Vector3.up);
                        BeginGrazingServer(2.2f, keepWalking: true);
                        PlayPigEatRpc();
                    }
                    else if (director && director.ClearingFarm && !director.IsVictory && !director.IsPileResetting && director.PileCount > 0)
                    {
                        Vector3 nearest = director.PileCenter(0);
                        for (int i = 1; i < director.PileCount; i++)
                        {
                            Vector3 candidate = director.PileCenter(i);
                            if ((candidate - base.Body.position).sqrMagnitude < (nearest - base.Body.position).sqrMagnitude)
                                nearest = candidate;
                        }
                        Vector3 towardHay = Vector3.ProjectOnPlane(nearest - base.Body.position, Vector3.up);
                        if (towardHay.sqrMagnitude > .09f)
                            BeginHopServer(ResolvePigTravelHeadingServer(towardHay.normalized, hopDistance), Mathf.Min(towardHay.magnitude, hopDistance));
                    }
                }
                return;
            }
            TryEatNearbyHayServer();
			if (!base.Body.isKinematic)
			{
				RecoverDynamicBodyServer();
				return;
			}
			if (serverHopStartedAt >= 0.0)
			{
				AdvanceHopServer();
				return;
			}
			if (!TryGetGroundSupportServer(out var support))
			{
				BeginDynamicRecoveryServer();
				return;
			}
			if (PigSlopeMotion.ShouldSlide(support.normal))
			{
				BeginDynamicRecoveryServer();
				ApplySteepSlopeSlideServer(support.normal);
				return;
			}
			bool flag = serverFleeingFromDamage;
			if (TryResolveDamageFleeHeadingServer(out var heading))
			{
				CancelGrazingServer();
				if (serverPauseUntil - Time.unscaledTime > 0.08f)
				{
					serverPauseUntil = Time.unscaledTime + 0.04f;
				}
				if (!(Time.unscaledTime < serverPauseUntil))
				{
					Vector3 vector = CritterSteering.SteerAroundObstacles(base.Body, heading, Mathf.Max(0.7f, hopDistance * damageFleeDistanceMultiplier), 0.28f);
					if (Vector3.Dot(vector, heading) < 0.2f)
					{
						vector = Vector3.Slerp(heading, vector, 0.35f).normalized;
					}
					BeginHopServer(vector);
				}
				return;
			}
			if (flag)
			{
				ResumeWanderingAfterDamageServer();
			}
			bool flag2 = serverFleeingTornado;
			if (TryResolveTornadoFleeHeadingServer(out var heading2))
			{
				CancelGrazingServer();
				if (serverPauseUntil - Time.unscaledTime > 0.08f)
				{
					serverPauseUntil = Time.unscaledTime + 0.04f;
				}
				if (!(Time.unscaledTime < serverPauseUntil))
				{
					Vector3 vector2 = CritterSteering.SteerAroundObstacles(base.Body, heading2, Mathf.Max(0.7f, hopDistance * 1.36f), 0.28f);
					if (Vector3.Dot(vector2, heading2) < 0.2f)
					{
						vector2 = Vector3.Slerp(heading2, vector2, 0.35f).normalized;
					}
					BeginHopServer(vector2);
				}
				return;
			}
			if (flag2)
			{
				ResumeWanderingAfterTornadoServer();
			}
			if (TickCarrotLureServer())
			{
				return;
			}
			double time = base.NetworkManager.ServerTime.Time;
			if (!serverGrazingWhileWalking && networkGrazingStartedAt.Value >= 0.0 && time < networkGrazingStartedAt.Value + (double)networkGrazingDuration.Value)
			{
				return;
			}
			if (!isForagingVisit && foodTarget == null && Time.unscaledTime >= nextGrazingAt && TryGetGroundSupportServer(out var _))
			{
				BeginGrazingServer(Mathf.Lerp(minimumGrazingDuration, Mathf.Max(minimumGrazingDuration, maximumGrazingDuration), (float)serverRandom.NextDouble()));
				return;
			}
			if (!isForagingVisit && mayVisitDome && Time.unscaledTime >= nextStaleHayDecisionAt && Time.unscaledTime >= foragingDeterredUntil)
			{
				TryBeginStaleHayCleanupVisitServer();
			}
			if (!isForagingVisit && mayVisitDome && !IsSatiated && Time.unscaledTime >= nextScentDecisionAt && Time.unscaledTime >= nextForagingVisitAt && Time.unscaledTime >= foragingDeterredUntil)
			{
				TryBeginForagingVisitServer();
			}
			TryEatCurrentTargetServer();
			if (Time.unscaledTime < serverPauseUntil)
			{
				return;
			}
			if (isForagingVisit && Time.unscaledTime >= foragingEndsAt)
			{
				FinishForagingVisitServer(leaveDome: true);
			}
			RefreshFoodTargetServer();
			Vector3 vector3 = Vector3.ProjectOnPlane(((foodTarget != null) ? foodTarget.transform.position : serverGoal) - base.Body.position, Vector3.up);
			bool num2 = foodTarget != null && ResolveFoodDistanceSquared(foodTarget, base.Body.position) <= eatDistance * eatDistance;
			float num3 = 0.6f;
			if (num2 || (foodTarget == null && vector3.sqrMagnitude <= num3 * num3))
			{
				if (foodTarget != null)
				{
					TryEatCurrentTargetServer();
				}
				else if (isForagingVisit && approachingScentZone)
				{
					approachingScentZone = false;
					nextFoodScanAt = 0f;
					RefreshFoodTargetServer();
				}
				else
				{
					serverPauseUntil = Time.unscaledTime + Mathf.Lerp(minimumPauseSeconds, maximumPauseSeconds, (float)serverRandom.NextDouble());
					ChooseRoamingGoalServer();
				}
			}
			else
			{
				Vector3 normalized = vector3.normalized;
				float num4 = ((foodTarget != null) ? Mathf.Clamp(vector3.magnitude - eatDistance * 0.52f, 0.28f, hopDistance) : hopDistance);
				Vector3 heading3 = ResolvePigTravelHeadingServer(normalized, num4);
				BeginHopServer(heading3, num4);
			}
		}

		private bool TickCarrotLureServer()
		{
			if (Time.unscaledTime < carrotLureIgnoredUntil)
			{
				return false;
			}
			if (!CarrotFindItem.TryFindLure(base.Body.position, ref carrotTarget, ref nextCarrotScan, out var point, out var carried))
			{
				return false;
			}
			Vector3 vector = point;
			float magnitude = Vector3.ProjectOnPlane(vector - base.Body.position, Vector3.up).magnitude;
			float unscaledTime = Time.unscaledTime;
			if (lureProgressTarget != carrotTarget || magnitude < 2.5f || magnitude < lureBestDistance - 0.5f)
			{
				lureProgressTarget = carrotTarget;
				lureBestDistance = magnitude;
				lureProgressSince = unscaledTime;
			}
			else if (unscaledTime - lureProgressSince > 4f)
			{
				carrotTarget = null;
				lureProgressTarget = null;
				lureBestDistance = float.PositiveInfinity;
				carrotLureIgnoredUntil = unscaledTime + 10f;
				ChooseWanderingGoalServer();
				return false;
			}
			if (!carried)
			{
				carrotTarget.AnimalArrivedServer(base.Body.position, eatsHay: false);
				if (Time.unscaledTime >= nextCarrotFoodScan)
				{
					nextCarrotFoodScan = Time.unscaledTime + 0.5f;
					foodTarget = null;
					float num = 36f;
					foreach (HayPiecePickup item in PigHayTargetIndex.GetSnapshot())
					{
						if (IsEligibleFood(item) && !((item.transform.position - vector).sqrMagnitude > 36f))
						{
							float sqrMagnitude = (item.transform.position - base.Body.position).sqrMagnitude;
							if (!(sqrMagnitude >= num))
							{
								foodTarget = item;
								num = sqrMagnitude;
							}
						}
					}
				}
				if (IsEligibleFood(foodTarget))
				{
					point = foodTarget.transform.position;
					TryEatCurrentTargetServer();
				}
			}
			else
			{
				foodTarget = null;
			}
			Vector3 vector2 = Vector3.ProjectOnPlane(point - base.Body.position, Vector3.up);
			if (vector2.sqrMagnitude < (carried ? 2.25f : 0.65f))
			{
				if (!carried)
				{
					BeginGrazingServer(2f, keepWalking: true);
				}
				return true;
			}
			serverGrazingWhileWalking = true;
			serverPauseUntil = Time.unscaledTime;
			float num2 = Mathf.Min((carried && FullGameFeatures.Enabled) ? (hopDistance * 1.3f) : hopDistance, vector2.magnitude - 0.45f);
			serverHurryingToHeldCarrot = carried && FullGameFeatures.Enabled;
			try
			{
				BeginHopServer(ResolvePigTravelHeadingServer(vector2.normalized, num2), num2);
			}
			finally
			{
				serverHurryingToHeldCarrot = false;
			}
			return true;
		}

		private void ScheduleNextGrazingServer(float duration)
		{
			nextGrazingAt = Time.unscaledTime + duration + Mathf.Lerp(minimumGrazingInterval, Mathf.Max(minimumGrazingInterval, maximumGrazingInterval), (float)serverRandom.NextDouble());
		}

		private void BeginGrazingServer(float duration, bool keepWalking = false)
		{
			if (PigGrazingMotion.IsPlaying(networkGrazingStartedAt.Value, networkGrazingDuration.Value, base.NetworkManager.ServerTime.Time))
			{
				if (keepWalking)
				{
					serverGrazingWhileWalking = true;
					serverPauseUntil = Time.unscaledTime;
				}
			}
			else
			{
				serverGrazingWhileWalking = keepWalking;
				serverGoalBlockedSince = float.NegativeInfinity;
				networkGrazingDuration.Value = Mathf.Max(1f, duration);
				networkGrazingStartedAt.Value = base.NetworkManager.ServerTime.Time;
				serverPauseUntil = (keepWalking ? Time.unscaledTime : Mathf.Max(serverPauseUntil, Time.unscaledTime + networkGrazingDuration.Value));
				ScheduleNextGrazingServer(networkGrazingDuration.Value);
			}
		}

		private void CancelGrazingServer()
		{
			serverGrazingWhileWalking = false;
			if (!(networkGrazingStartedAt.Value < 0.0))
			{
				networkGrazingStartedAt.Value = -1.0;
				if (serverRandom != null)
				{
					ScheduleNextGrazingServer(0f);
				}
			}
		}

		private void UpdateVocalizationServer()
		{
			if (base.IsServer && serverRandom != null && !(Time.unscaledTime < nextGruntAt))
			{
				nextGruntAt = Time.unscaledTime + 8f + (float)serverRandom.NextDouble() * 10f;
				PlayPigGruntRpc();
			}
		}

		[Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Unreliable)]
		private void PlayPigGruntRpc()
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
					Delivery = RpcDelivery.Unreliable
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(573818856u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
				__endSendRpc(ref bufferWriter, 573818856u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.PigGrunt, base.transform, 1f, 0.58f);
			}
		}

		[Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Unreliable)]
		private void PlayPigEatRpc(ulong predictingClient = ulong.MaxValue)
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
					Delivery = RpcDelivery.Unreliable
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(3166227206u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
				BytePacker.WriteValueBitPacked(bufferWriter, predictingClient);
				__endSendRpc(ref bufferWriter, 3166227206u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (!(base.NetworkManager != null) || base.NetworkManager.LocalClientId != predictingClient)
				{
					PlayPigEatLocal();
				}
			}
		}

		private void PlayPigEatLocal()
		{
			GameplayEventSfx.PlayAttached(GameplaySfxEvent.HayBalePickup, base.transform, 1.08f, 0.34f);
			GameplayEventSfx.PlayAttached(GameplaySfxEvent.PigGrunt, base.transform, 1.2f, 0.26f);
		}

		protected override void UpdateItemPresentation()
		{
			base.UpdateItemPresentation();
            UpdateChestHayLabel();
			float elapsed = ((networkGrazingStartedAt.Value >= 0.0 && base.NetworkManager != null) ? ((float)(base.NetworkManager.ServerTime.Time - networkGrazingStartedAt.Value)) : (-1f));
			bool flag = !base.IsHeld && !InventoryStowed && !IsDead && !IsBeingShredded;
			grazingRig?.SetPitch(flag ? PigGrazingMotion.HeadPitch(elapsed, networkGrazingDuration.Value) : 0f);
			if (!flag)
			{
				grazingRig?.UpdateWalk(moving: false, reset: true, Time.deltaTime);
			}
			if (ownerChargeStartedAt >= 0f)
			{
				if (base.IsHeld && TryResolveHolder(out var holder) && holder.IsOwner)
				{
					BuriedFindPolishPresentation.SetWorldCarryThrowCharge(this, charging: true, HotbarFullChargeSeconds);
				}
				else
				{
					BuriedFindPolishPresentation.SetWorldCarryThrowCharge(this, charging: false, HotbarFullChargeSeconds);
					ownerChargeStartedAt = -1f;
				}
			}
			uint value = networkLandingSequence.Value;
			if (value != localLandingSequence)
			{
				localLandingSequence = value;
				GameplayVfxRouter.Play(GameplayVfxEvent.PigLandingWave, base.transform.position - Vector3.up * Mathf.Max(0.05f, groundClearance - 0.035f), Vector3.up);
			}
			if (InventoryStowed || proceduralVisualCached == null)
			{
				return;
			}
			if (IsDead)
			{
				UpdateDeathPresentation();
				return;
			}
			ApplyCookPresentation();
			if (base.IsHeld)
			{
				proceduralVisualCached.localPosition = visualRestPosition;
				proceduralVisualCached.localRotation = visualRestRotation;
				proceduralVisualCached.localScale = visualRestScale;
			}
			else
			{
				proceduralVisualCached.localPosition = visualRestPosition;
				proceduralVisualCached.localRotation = visualRestRotation;
				proceduralVisualCached.localScale = visualRestScale;
				bool moving = networkHopStartedAt.Value >= 0.0 && base.NetworkManager != null && base.NetworkManager.ServerTime.Time < networkHopStartedAt.Value + (double)networkHopDuration.Value + 0.1;
				grazingRig?.UpdateWalk(moving, reset: false, Time.deltaTime);
			}
		}

		private void UpdateDeathPresentation()
		{
			WildlifeDeathPresentation.PrepareFadingMaterials(cookRenderers, deathFadingMaterials);
			float num = WildlifeDeathPresentation.ResolveFade01(ResolveDeathElapsedSeconds(), deathPresentationSeconds, deathFadeSeconds);
			WildlifeDeathPresentation.ApplyTintAndFade(deathFadingMaterials, new Color(0.96f, 0.018f, 0.012f, 1f), 0.94f, num);
			float num2 = Mathf.SmoothStep(0f, 1f, num);
			proceduralVisualCached.localPosition = visualRestPosition + Vector3.down * 0.1f * num2;
			proceduralVisualCached.localRotation = visualRestRotation;
			proceduralVisualCached.localScale = Vector3.Scale(visualRestScale, new Vector3(Mathf.Lerp(1f, 0.74f, num2), Mathf.Lerp(1f, 0.62f, num2), Mathf.Lerp(1f, 0.8f, num2)));
		}

		private float ResolveDeathElapsedSeconds()
		{
			if (!IsDead || networkDeathStartedAt.Value < 0.0)
			{
				return 0f;
			}
			double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
			return Mathf.Max(0f, (float)(num - networkDeathStartedAt.Value));
		}

		private void BeginHopServer(Vector3 heading, float requestedDistance = -1f)
		{
			if (!base.IsServer || !base.IsSpawned || base.NetworkObject == null || !base.NetworkObject.IsSpawned || base.NetworkManager == null || base.Body == null)
			{
				return;
			}
			if (heading.sqrMagnitude < 0.01f)
			{
				RecoverBlockedRoamingGoalServer();
				return;
			}
			heading = Vector3.ProjectOnPlane(heading, Vector3.up).normalized;
			float unscaledTime = Time.unscaledTime;
			if (unscaledTime < serverUnstuckUntil && serverUnstuckHeading.sqrMagnitude > 0.001f)
			{
				heading = serverUnstuckHeading;
			}
			bool flag = serverFleeingTornado;
			bool flag2 = serverFleeingFromDamage && Time.unscaledTime < serverDamageFleeUntil;
			float max = (serverHurryingToHeldCarrot ? (hopDistance * 1.3f) : hopDistance);
			float distance = ((requestedDistance > 0f) ? Mathf.Clamp(requestedDistance, 0.28f, max) : hopDistance) * (flag ? 1.36f : (flag2 ? Mathf.Max(1f, damageFleeDistanceMultiplier) : 1f));
			Vector3 vector = heading;
			if (!TryResolveWalkingStepServer(heading, distance, out heading, out var end) && (!TryBeginStallRedirectServer(vector, out var redirectHeading) || !TryResolveWalkingStepServer(redirectHeading, distance, out heading, out end)))
			{
				RecoverBlockedRoamingGoalServer();
				serverPauseUntil = unscaledTime + navigationBlockedRetrySeconds;
				return;
			}
			serverBlockedSince = float.NegativeInfinity;
			serverGoalBlockedSince = float.NegativeInfinity;
			if (Vector3.Dot(vector, heading) < 0.98f)
			{
				serverBacktrackDiversionSign *= -1f;
			}
			serverPreviousHopStart = base.Body.position;
			serverHasPreviousHopStart = true;
			serverPreviousHopHeading = heading;
			serverHopStart = base.Body.position;
			serverCurrentHopDuration = Mathf.Max(0.2f, Vector3.ProjectOnPlane(end - base.Body.position, Vector3.up).magnitude / Mathf.Max(0.2f, hopDistance / Mathf.Max(0.2f, hopDuration) * 0.55f) * (flag ? 0.6f : (flag2 ? (1f / Mathf.Max(1f, damageFleeSpeedMultiplier)) : (serverHurryingToHeldCarrot ? 0.5263158f : 1f))));
			serverHopEnd = end;
			serverHopStartRotation = base.Body.rotation;
			serverHopEndRotation = Quaternion.LookRotation(heading, Vector3.up);
			serverHopStartedAt = base.NetworkManager.ServerTime.Time;
			networkHopStartedAt.Value = serverHopStartedAt;
			networkHopDuration.Value = serverCurrentHopDuration;
		}

		private bool TryResolveWalkingStepServer(Vector3 requestedHeading, float distance, out Vector3 heading, out Vector3 end)
		{
			for (int i = 0; i < 3; i++)
			{
				if (TryResolveNavigableHopServer(requestedHeading, Mathf.Max(0.28f, distance / (float)(1 << i)), out heading, out end))
				{
					return true;
				}
			}
			heading = Vector3.zero;
			end = base.Body.position;
			return false;
		}

		private void RecoverBlockedRoamingGoalServer()
		{
			float unscaledTime = Time.unscaledTime;
			if (!float.IsFinite(serverGoalBlockedSince))
			{
				serverGoalBlockedSince = unscaledTime;
			}
			if (!(unscaledTime - serverGoalBlockedSince < 3f))
			{
				unreachableFood = foodTarget;
				unreachableFoodUntil = unscaledTime + 15f;
				carrotTarget = null;
				carrotLureIgnoredUntil = unscaledTime + 10f;
				if (isForagingVisit)
				{
					FinishForagingVisitServer(leaveDome: true);
				}
				else
				{
					foodTarget = null;
					ChooseWanderingGoalServer();
				}
				serverGoalBlockedSince = unscaledTime;
				serverUnstuckUntil = float.NegativeInfinity;
				serverUnstuckHeading = Vector3.zero;
			}
		}

		private bool TryBeginStallRedirectServer(Vector3 requestedHeading, out Vector3 redirectHeading)
		{
			redirectHeading = Vector3.zero;
			float unscaledTime = Time.unscaledTime;
			if (!float.IsFinite(serverBlockedSince))
			{
				serverBlockedSince = unscaledTime;
				return false;
			}
			if (unscaledTime - serverBlockedSince < Mathf.Max(0.2f, navigationStallSeconds))
			{
				return false;
			}
			serverUnstuckHeading = PigNpcNavigationPolicy.ResolveStallRedirectHeading(requestedHeading, serverStallRedirectSequence++, serverTerrainDiversionSign);
			serverUnstuckUntil = unscaledTime + Mathf.Max(0.2f, navigationUnstuckCommitSeconds);
			serverBlockedSince = unscaledTime;
			redirectHeading = serverUnstuckHeading;
			return redirectHeading.sqrMagnitude > 0.001f;
		}

		private bool TryResolveNavigableHopServer(Vector3 requestedHeading, float distance, out Vector3 resolvedHeading, out Vector3 resolvedEnd)
		{
			resolvedHeading = Vector3.zero;
			resolvedEnd = base.Body.position;
			int num = 1 + Mathf.Clamp(navigationAlternateHeadingPairs, 1, 6) * 2;
			for (int i = 0; i < num; i++)
			{
				Vector3 requestedHeading2 = PigNpcNavigationPolicy.ResolveAlternateHeading(requestedHeading, i, navigationAlternateAngleDegrees, serverTerrainDiversionSign);
				requestedHeading2 = PigNpcNavigationPolicy.ResolveNonBacktrackingHeading(base.Body.position, requestedHeading2, serverPreviousHopStart, serverHasPreviousHopStart, distance, serverBacktrackDiversionSign);
				if (requestedHeading2.sqrMagnitude < 0.001f)
				{
					continue;
				}
				if (TryResolveHopCandidateServer(requestedHeading2, distance, out var end, out var blockingNormal))
				{
					resolvedHeading = requestedHeading2;
					resolvedEnd = end;
					return true;
				}
				if (i == 0 && !(blockingNormal.sqrMagnitude < 0.001f))
				{
					Vector3 requestedHeading3 = PigNpcNavigationPolicy.ResolveSurfaceSlideHeading(requestedHeading2, blockingNormal, serverTerrainDiversionSign, navigationSurfaceOutwardBias);
					requestedHeading3 = PigNpcNavigationPolicy.ResolveNonBacktrackingHeading(base.Body.position, requestedHeading3, serverPreviousHopStart, serverHasPreviousHopStart, distance, serverBacktrackDiversionSign);
					if (TryResolveHopCandidateServer(requestedHeading3, distance, out end, out var _))
					{
						resolvedHeading = requestedHeading3;
						resolvedEnd = end;
						return true;
					}
				}
			}
			return false;
		}

		private bool TryResolveHopCandidateServer(Vector3 heading, float distance, out Vector3 end, out Vector3 blockingNormal)
		{
			end = base.Body.position;
			blockingNormal = Vector3.zero;
			Vector3 candidate = base.Body.position + heading * (distance * 0.5f);
			Vector3 vector = base.Body.position + heading * distance;
			if (roamingPlayArea != null && roamingPlayArea.HasFence && !roamingPlayArea.Contains(vector, 2f))
			{
				Vector3 normalized = Vector3.ProjectOnPlane(roamingPlayArea.Center - base.Body.position, Vector3.up).normalized;
				if (roamingPlayArea.Contains(base.Body.position, 2f) || Vector3.Dot(heading, normalized) <= 0.1f)
				{
					blockingNormal = normalized;
					return false;
				}
			}
			if (!TrySampleNavigationTerrainServer(candidate, out var grounded, out var supportNormal) || !TrySampleNavigationTerrainServer(vector, out end, out var supportNormal2) || !PigNpcNavigationPolicy.IsTerrainRouteNavigable(base.Body.position, grounded, end, supportNormal, supportNormal2, minimumNavigationNormalY))
			{
				return false;
			}
			return !TryGetHardObstacleOnFoodRouteServer(heading, distance, out blockingNormal);
		}

		private bool TrySampleNavigationTerrainServer(Vector3 candidate, out Vector3 grounded, out Vector3 supportNormal)
		{
			grounded = candidate;
			supportNormal = Vector3.zero;
			float num = Mathf.Min(0.65f, Mathf.Max(0.5f, navigationGroundProbeHeight));
			int num2 = Physics.RaycastNonAlloc(new Vector3(candidate.x, base.Body.position.y + num, candidate.z), Vector3.down, groundHits, num + Mathf.Max(0.5f, groundClearance + 0.45f), -1, QueryTriggerInteraction.Ignore);
			float num3 = float.PositiveInfinity;
			for (int i = 0; i < num2; i++)
			{
				RaycastHit raycastHit = groundHits[i];
				if (IsStableWalkingSupport(raycastHit.collider) && !raycastHit.collider.transform.IsChildOf(base.transform) && !(raycastHit.normal.y <= 0.05f) && !(raycastHit.distance >= num3))
				{
					num3 = raycastHit.distance;
					grounded = raycastHit.point + Vector3.up * groundClearance;
					supportNormal = raycastHit.normal;
				}
			}
			return num3 < float.PositiveInfinity;
		}

		private Vector3 ResolvePigTravelHeadingServer(Vector3 desired, float stepDistance)
		{
			Vector3 result = CritterSteering.SteerAroundObstacles(base.Body, desired, Mathf.Max(0.7f, stepDistance), 0.28f);
			if (foodTarget == null || desired.sqrMagnitude < 0.001f)
			{
				return result;
			}
			float steeredAlignment = ((result.sqrMagnitude > 0.001f) ? Vector3.Dot(result.normalized, desired.normalized) : (-1f));
			if (!PigForagingPolicy.PreferDirectFoodApproach(!HasHardObstacleOnFoodRouteServer(desired, Mathf.Max(0.28f, stepDistance)), steeredAlignment))
			{
				return result;
			}
			return desired.normalized;
		}

		private bool HasHardObstacleOnFoodRouteServer(Vector3 direction, float distance)
		{
			Vector3 blockingNormal;
			return TryGetHardObstacleOnFoodRouteServer(direction, distance, out blockingNormal);
		}

		private bool TryGetHardObstacleOnFoodRouteServer(Vector3 direction, float distance, out Vector3 blockingNormal)
		{
			blockingNormal = Vector3.zero;
			if (base.Body == null || direction.sqrMagnitude < 0.001f)
			{
				return false;
			}
			direction = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
			GetNavigationCapsule(out var pointA, out var pointB, out var radius);
			Vector3 probeOrigin = (pointA + pointB) * 0.5f;
			int num = Physics.OverlapCapsuleNonAlloc(pointA, pointB, radius, foodRouteOverlaps, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
			bool flag = false;
			float num2 = float.PositiveInfinity;
			int num3 = int.MaxValue;
			for (int i = 0; i < num; i++)
			{
				Collider collider = foodRouteOverlaps[i];
				if (!IsHardForagingObstacle(collider, Vector3.zero))
				{
					continue;
				}
				if (!TryResolveOverlapOutwardNormal(collider, probeOrigin, out var outwardNormal))
				{
					int instanceID = collider.GetInstanceID();
					if (!flag || num3 > instanceID)
					{
						flag = true;
						num2 = -1f;
						num3 = instanceID;
						blockingNormal = -direction;
					}
				}
				else if (!PigNpcNavigationPolicy.IsOverlapEgressHeading(direction, outwardNormal, navigationOverlapInwardTolerance))
				{
					Vector3 vector = Vector3.ProjectOnPlane(outwardNormal, Vector3.up);
					float num4 = ((vector.sqrMagnitude > 0.001f) ? Vector3.Dot(direction, vector.normalized) : 0f);
					int instanceID2 = collider.GetInstanceID();
					if ((!flag || !(num4 > num2 + 0.0001f)) && (!flag || !(Mathf.Abs(num4 - num2) <= 0.0001f) || instanceID2 < num3))
					{
						flag = true;
						num2 = num4;
						num3 = instanceID2;
						blockingNormal = outwardNormal;
					}
				}
			}
			if (flag)
			{
				return true;
			}
			int num5 = Physics.CapsuleCastNonAlloc(pointA, pointB, radius, direction, foodRouteHits, Mathf.Max(radius, distance), CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
			bool flag2 = false;
			float num6 = float.PositiveInfinity;
			int num7 = int.MaxValue;
			for (int j = 0; j < num5; j++)
			{
				RaycastHit raycastHit = foodRouteHits[j];
				if (IsHardForagingObstacle(raycastHit.collider, raycastHit.normal) && (!(raycastHit.distance <= 0.01f) || !TryResolveOverlapOutwardNormal(raycastHit.collider, probeOrigin, out var outwardNormal2) || !PigNpcNavigationPolicy.IsOverlapEgressHeading(direction, outwardNormal2, navigationOverlapInwardTolerance)))
				{
					int instanceID3 = raycastHit.collider.GetInstanceID();
					if ((!flag2 || !(raycastHit.distance > num6 + 0.0001f)) && (!flag2 || !(Mathf.Abs(raycastHit.distance - num6) <= 0.0001f) || instanceID3 < num7))
					{
						flag2 = true;
						num6 = raycastHit.distance;
						num7 = instanceID3;
						blockingNormal = raycastHit.normal;
					}
				}
			}
			return flag2;
		}

		private bool TryResolveOverlapOutwardNormal(Collider obstacle, Vector3 probeOrigin, out Vector3 outwardNormal)
		{
			outwardNormal = Vector3.zero;
			if (obstacle == null)
			{
				return false;
			}
			Collider collider = base.PickupCollider;
			if (collider != null && collider != obstacle && collider.enabled && Physics.ComputePenetration(collider, collider.transform.position, collider.transform.rotation, obstacle, obstacle.transform.position, obstacle.transform.rotation, out var direction, out var distance) && distance > 0.0001f)
			{
				outwardNormal = direction.normalized;
				return true;
			}
			bool flag = obstacle is BoxCollider || obstacle is SphereCollider || obstacle is CapsuleCollider || (obstacle is MeshCollider meshCollider && meshCollider.convex);
			Vector3 vector = (flag ? obstacle.ClosestPoint(probeOrigin) : obstacle.bounds.ClosestPoint(probeOrigin));
			Vector3 vector2 = probeOrigin - vector;
			if (vector2.sqrMagnitude > 1E-06f)
			{
				outwardNormal = vector2.normalized;
				return true;
			}
			if (!flag)
			{
				Vector3 vector3 = Vector3.ProjectOnPlane(probeOrigin - obstacle.bounds.center, Vector3.up);
				if (vector3.sqrMagnitude > 1E-06f)
				{
					outwardNormal = vector3.normalized;
					return true;
				}
			}
			Collider collider2 = base.PickupCollider;
			if (collider2 == null || collider2 == obstacle || !collider2.enabled || !Physics.ComputePenetration(collider2, collider2.transform.position, collider2.transform.rotation, obstacle, obstacle.transform.position, obstacle.transform.rotation, out var direction2, out var distance2) || distance2 <= 0.0001f)
			{
				return false;
			}
			outwardNormal = direction2.normalized;
			return true;
		}

		private bool IsHardForagingObstacle(Collider collider, Vector3 surfaceNormal)
		{
			if (collider == null || collider.isTrigger || collider.transform.IsChildOf(base.transform) || collider is TerrainCollider)
			{
				return false;
			}
			if (collider.GetComponentInParent<PhysicsPlayerController>() != null || collider.GetComponentInParent<PigNpcItem>() != null)
			{
				return true;
			}
			if (collider.GetComponentInParent<HayExcavationCollider>() != null)
			{
				return true;
			}
			HayPiecePickup componentInParent = collider.GetComponentInParent<HayPiecePickup>();
			if (componentInParent != null && IsEligibleFood(componentInParent))
			{
				return false;
			}
			if (!(collider.attachedRigidbody != null) && !(surfaceNormal == Vector3.zero))
			{
				return surfaceNormal.y <= 0.55f;
			}
			return true;
		}

		private void AdvanceHopServer()
		{
			float num = Mathf.Clamp01((float)(base.NetworkManager.ServerTime.Time - serverHopStartedAt) / Mathf.Max(0.2f, serverCurrentHopDuration));
			Vector3 vector = Vector3.LerpUnclamped(serverHopStart, serverHopEnd, num);
			if (!TrySampleNavigationTerrainServer(vector, out var grounded, out var supportNormal))
			{
				BeginDynamicRecoveryServer();
				return;
			}
			if (PigSlopeMotion.ShouldSlide(supportNormal))
			{
				BeginDynamicRecoveryServer();
				ApplySteepSlopeSlideServer(supportNormal);
				return;
			}
			vector.y = grounded.y;
			Vector3 vector2 = Vector3.ProjectOnPlane(vector - base.Body.position, Vector3.up);
			if (vector2.sqrMagnitude > 1E-06f && TryGetHardObstacleOnFoodRouteServer(vector2.normalized, vector2.magnitude, out var _))
			{
				serverHopStartedAt = -1.0;
				networkHopStartedAt.Value = -1.0;
				serverPauseUntil = Time.unscaledTime + 0.1f;
				return;
			}
			float t = PigNpcNavigationPolicy.ResolveSmoothTurn01((float)(base.NetworkManager.ServerTime.Time - serverHopStartedAt), serverCurrentHopDuration, Quaternion.Angle(serverHopStartRotation, serverHopEndRotation), turnDegreesPerSecond);
			Quaternion rotation = Quaternion.Slerp(serverHopStartRotation, serverHopEndRotation, t);
			base.Body.MovePosition(vector);
			base.Body.MoveRotation(rotation);
			if (!(num < 1f))
			{
				base.Body.position = vector;
				base.Body.rotation = serverHopEndRotation;
				serverHopStartedAt = -1.0;
				networkHopStartedAt.Value = -1.0;
				serverPauseUntil = Time.unscaledTime;
				TryEatCurrentTargetServer();
			}
		}

		private bool TryResolveTornadoFleeHeadingServer(out Vector3 heading)
		{
			heading = Vector3.zero;
			TornadoAgent activeServerTornado = TornadoAgent.ActiveServerTornado;
			if (activeServerTornado == null || !activeServerTornado.isActiveAndEnabled || !activeServerTornado.IsSpawned)
			{
				serverFleeingTornado = false;
				return false;
			}
			if (!PigNpcNavigationPolicy.ShouldFleeTornado(Vector3.ProjectOnPlane(base.Body.position - activeServerTornado.transform.position, Vector3.up).magnitude, activeServerTornado.InfluenceRadius, serverFleeingTornado))
			{
				serverFleeingTornado = false;
				return false;
			}
			if (!serverFleeingTornado)
			{
				serverFleeingTornado = true;
				serverFleeBiasDegrees = Mathf.Lerp(-18f, 18f, (float)serverRandom.NextDouble());
			}
			heading = PigNpcNavigationPolicy.ResolveFleeHeading(base.Body.position, activeServerTornado.transform.position, (serverPreviousHopHeading.sqrMagnitude > 0.001f) ? serverPreviousHopHeading : (base.Body.rotation * Vector3.forward), serverFleeBiasDegrees);
			return true;
		}

		private bool TryResolveDamageFleeHeadingServer(out Vector3 heading)
		{
			heading = Vector3.zero;
			if (!serverFleeingFromDamage || Time.unscaledTime >= serverDamageFleeUntil)
			{
				serverFleeingFromDamage = false;
				return false;
			}
			heading = PigNpcNavigationPolicy.ResolveFleeHeading(base.Body.position, serverDamageSourceWorld, (serverPreviousHopHeading.sqrMagnitude > 0.001f) ? serverPreviousHopHeading : (base.Body.rotation * Vector3.forward), serverDamageFleeBiasDegrees);
			return true;
		}

		private void BeginDamageFleeServer(Vector3 damageSourceWorld)
		{
			if (base.IsServer && !IsDead)
			{
				serverDamageSourceWorld = damageSourceWorld;
				serverDamageFleeUntil = Time.unscaledTime + Mathf.Max(0.25f, damageFleeSeconds);
				serverFleeingFromDamage = true;
				serverDamageFleeBiasDegrees = ((serverRandom != null) ? Mathf.Lerp(-12f, 12f, (float)serverRandom.NextDouble()) : 0f);
				foodTarget = null;
				if (isForagingVisit)
				{
					FinishForagingVisitServer(leaveDome: false);
				}
				serverPauseUntil = Mathf.Min(serverPauseUntil, Time.unscaledTime + 0.04f);
			}
		}

		private void ResumeWanderingAfterDamageServer()
		{
			serverHasPreviousHopStart = false;
			serverPreviousHopHeading = Vector3.zero;
			foodTarget = null;
			ChooseWanderingGoalServer();
			serverPauseUntil = Time.unscaledTime + Mathf.Lerp(minimumPauseSeconds, maximumPauseSeconds, (float)serverRandom.NextDouble());
		}

		private void ResumeWanderingAfterTornadoServer()
		{
			serverHasPreviousHopStart = false;
			serverPreviousHopHeading = Vector3.zero;
			foodTarget = null;
			if (isForagingVisit)
			{
				FinishForagingVisitServer(leaveDome: false);
			}
			else
			{
				ChooseWanderingGoalServer();
			}
			serverPauseUntil = Time.unscaledTime + Mathf.Lerp(minimumPauseSeconds, maximumPauseSeconds, (float)serverRandom.NextDouble());
		}

		private void RefreshFoodTargetServer()
		{
			if (IsSatiated && !isForagingVisit)
			{
				RefreshSatiatedPathFoodTargetServer();
			}
			else if ((IsSatiated && !isStaleHayCleanupVisit) || !isForagingVisit)
			{
				foodTarget = null;
			}
			else if ((!(foodTarget != null) || !IsEligibleFood(foodTarget) || !(ResolveFoodDistanceSquared(foodTarget, base.Body.position) <= foodSearchRadius * foodSearchRadius)) && !(Time.unscaledTime < nextFoodScanAt))
			{
				nextFoodScanAt = Time.unscaledTime + foodScanInterval;
				if (isStaleHayCleanupVisit ? TryFindNearestStaleLooseHayServer(base.Body.position, foodSearchRadius, out var nearest) : TryFindNearestEligibleFoodServer(base.Body.position, foodSearchRadius, out nearest))
				{
					foodTarget = nearest;
					approachingScentZone = false;
				}
				else if (!approachingScentZone || !(Vector3.ProjectOnPlane(serverGoal - base.Body.position, Vector3.up).sqrMagnitude > 1f))
				{
					approachingScentZone = false;
					FinishForagingVisitServer(leaveDome: false);
				}
			}
		}

		private void RefreshSatiatedPathFoodTargetServer()
		{
			if (base.Body == null)
			{
				foodTarget = null;
				return;
			}
			Vector3 route = Vector3.ProjectOnPlane(serverGoal - base.Body.position, Vector3.up);
			if (route.sqrMagnitude < 0.04f)
			{
				foodTarget = null;
				return;
			}
			route.Normalize();
			if (foodTarget != null && IsEligibleFood(foodTarget) && IsFoodInsideSatiatedPath(foodTarget, route))
			{
				return;
			}
			foodTarget = null;
			if (Time.unscaledTime < nextFoodScanAt)
			{
				return;
			}
			nextFoodScanAt = Time.unscaledTime + foodScanInterval;
			float num = satiatedPathFoodRadius * satiatedPathFoodRadius;
			IReadOnlyList<HayPiecePickup> snapshot = PigHayTargetIndex.GetSnapshot();
			for (int i = 0; i < snapshot.Count; i++)
			{
				HayPiecePickup candidate = snapshot[i];
				if (IsEligibleFood(candidate) && IsFoodInsideSatiatedPath(candidate, route))
				{
					float num2 = ResolveFoodDistanceSquared(candidate, base.Body.position);
					if (!(num2 >= num))
					{
						num = num2;
						foodTarget = candidate;
					}
				}
			}
		}

		private bool IsFoodInsideSatiatedPath(HayPiecePickup candidate, Vector3 route)
		{
			if (candidate == null || base.Body == null)
			{
				return false;
			}
			Vector3 vector = Vector3.ProjectOnPlane(candidate.transform.position - base.Body.position, Vector3.up);
			if (vector.sqrMagnitude > satiatedPathFoodRadius * satiatedPathFoodRadius)
			{
				return false;
			}
			float num = Vector3.Dot(vector, route);
			if (num < -0.15f)
			{
				return false;
			}
			return (vector - route * Mathf.Max(0f, num)).sqrMagnitude <= satiatedPathHalfWidth * satiatedPathHalfWidth;
		}

		private bool TryFindNearestEligibleFoodServer(Vector3 origin, float radius, out HayPiecePickup nearest)
		{
			nearest = null;
			float num = radius * radius;
			IReadOnlyList<HayPiecePickup> snapshot = PigHayTargetIndex.GetSnapshot();
			for (int i = 0; i < snapshot.Count; i++)
			{
				HayPiecePickup hayPiecePickup = snapshot[i];
				if (IsEligibleFood(hayPiecePickup))
				{
					float num2 = ResolveFoodDistanceSquared(hayPiecePickup, origin);
					if (!(num2 >= num))
					{
						num = num2;
						nearest = hayPiecePickup;
					}
				}
			}
			return nearest != null;
		}

		private bool TryFindLooseHayScentServer(Vector3 origin, out HayPiecePickup nearest, out int looseHayUnits)
		{
			nearest = null;
			looseHayUnits = 0;
			float num = float.PositiveInfinity;
			IReadOnlyList<HayPiecePickup> snapshot = PigHayTargetIndex.GetSnapshot();
			for (int i = 0; i < snapshot.Count; i++)
			{
				HayPiecePickup hayPiecePickup = snapshot[i];
				if (IsEligibleFood(hayPiecePickup))
				{
					looseHayUnits = Mathf.Min(1024, looseHayUnits + Mathf.Clamp(hayPiecePickup.BundlePieceCount, 1, 64));
					float num2 = ResolveFoodDistanceSquared(hayPiecePickup, origin);
					if (!(num2 >= num))
					{
						num = num2;
						nearest = hayPiecePickup;
					}
				}
			}
			return nearest != null;
		}

		private bool TryFindNearestStaleLooseHayServer(Vector3 origin, float radius, out HayPiecePickup nearest)
		{
			nearest = null;
			float num = radius * radius;
			IReadOnlyList<HayPiecePickup> snapshot = PigHayTargetIndex.GetSnapshot();
			for (int i = 0; i < snapshot.Count; i++)
			{
				HayPiecePickup hayPiecePickup = snapshot[i];
				if (IsEligibleFood(hayPiecePickup) && hayPiecePickup.HasBeenLooseCommonHayForServer(120f))
				{
					float num2 = ResolveFoodDistanceSquared(hayPiecePickup, origin);
					if (!(num2 >= num))
					{
						num = num2;
						nearest = hayPiecePickup;
					}
				}
			}
			return nearest != null;
		}

		private bool TryFindStaleLooseHayScentServer(out HayPiecePickup nearest)
		{
			nearest = null;
			float num = float.PositiveInfinity;
			IReadOnlyList<HayPiecePickup> snapshot = PigHayTargetIndex.GetSnapshot();
			for (int i = 0; i < snapshot.Count; i++)
			{
				HayPiecePickup hayPiecePickup = snapshot[i];
				if (IsEligibleFood(hayPiecePickup) && hayPiecePickup.HasBeenLooseCommonHayForServer(120f))
				{
					float num2 = ResolveFoodDistanceSquared(hayPiecePickup, base.Body.position);
					if (!(num2 >= num))
					{
						num = num2;
						nearest = hayPiecePickup;
					}
				}
			}
			return nearest != null;
		}

		private bool IsClosestAvailablePigToStaleHay(HayPiecePickup staleHay)
		{
			if (staleHay == null || base.Body == null)
			{
				return false;
			}
			float num = ResolveFoodDistanceSquared(staleHay, base.Body.position);
			ulong networkObjectId = base.NetworkObjectId;
			foreach (KeyValuePair<ulong, PigNpcItem> item in SpawnedByNetworkId)
			{
				PigNpcItem value = item.Value;
				if (!(value == null) && !(value == this) && value.IsSpawned && value.IsServer && !value.IsDead && !value.IsHeld && !value.InventoryStowed && !value.IsBeingShredded && value.mayVisitDome && !(value.Body == null) && !(Time.unscaledTime < value.foragingDeterredUntil) && !(value.gameObject.scene.handle != base.gameObject.scene.handle))
				{
					float num2 = ResolveFoodDistanceSquared(staleHay, value.Body.position);
					if (num2 < num - 0.001f || (Mathf.Abs(num2 - num) <= 0.001f && item.Key < networkObjectId))
					{
						return false;
					}
				}
			}
			return true;
		}

		private bool TryBeginStaleHayCleanupVisitServer()
		{
			float unscaledTime = Time.unscaledTime;
			nextStaleHayDecisionAt = unscaledTime + 0.8f;
			if (PlayerHayOffLimits)
			{
				return false;
			}
			if (!mayVisitDome || base.Body == null || unscaledTime < foragingDeterredUntil || !TryFindStaleLooseHayScentServer(out var nearest) || !IsClosestAvailablePigToStaleHay(nearest) || HaystackDirector.ActiveServerDirector == null)
			{
				return false;
			}
			isForagingVisit = true;
			isStaleHayCleanupVisit = true;
			approachingScentZone = true;
			mealsThisVisit = 0;
			foragingEndsAt = unscaledTime + maximumForagingSeconds;
			foodTarget = null;
			nextFoodScanAt = 0f;
			if (ResolveFoodDistanceSquared(nearest, base.Body.position) <= foodSearchRadius * foodSearchRadius)
			{
				foodTarget = nearest;
				approachingScentZone = false;
			}
			else
			{
				serverGoal = ResolveGroundedPosition(nearest.transform.position);
			}
			serverPauseUntil = Mathf.Min(serverPauseUntil, unscaledTime + 0.04f);
			return true;
		}

		private bool IsEligibleFood(HayPiecePickup candidate)
		{
			if (IsEdibleWorldHay(candidate) && !candidate.IsRare)
			{
				if (!(candidate != unreachableFood))
				{
					return Time.unscaledTime >= unreachableFoodUntil;
				}
				return true;
			}
			return false;
		}

		private bool IsEdibleWorldHay(HayPiecePickup candidate)
		{
			if (SearchPileModes.ActiveMode == SearchPileMode.NeedleInHay && ((object)candidate == null || candidate.SourceDirector?.IsNeedleStack != true) && candidate != null && candidate.IsSpawned && candidate.IsWorldPickup && !candidate.IsHeld && !candidate.IsNeedle && !candidate.IsRare && !candidate.IsSecuredAsCargo && !candidate.IsCarriedByBird)
			{
				return candidate.gameObject.scene == base.gameObject.scene;
			}
			return false;
		}

		private bool TryEatNearbyHayServer()
		{
			float unscaledTime = Time.unscaledTime;
			if (unscaledTime < nextEatAt || unscaledTime < nextNearbyFoodScanAt)
			{
				return false;
			}
			nextNearbyFoodScanAt = unscaledTime + 0.12f;
			HayPiecePickup hayPiecePickup = null;
			float num = eatDistance * eatDistance;
			IReadOnlyList<HayPiecePickup> snapshot = PigHayTargetIndex.GetSnapshot();
			for (int i = 0; i < snapshot.Count; i++)
			{
				HayPiecePickup hayPiecePickup2 = snapshot[i];
				if (IsEdibleWorldHay(hayPiecePickup2))
				{
					float num2 = ResolveFoodDistanceSquared(hayPiecePickup2, base.Body.position);
					if (!(num2 > num))
					{
						num = num2;
						hayPiecePickup = hayPiecePickup2;
					}
				}
			}
			if (hayPiecePickup != null)
			{
				return TryEatFoodServer(hayPiecePickup);
			}
			return false;
		}

		private static float ResolveFoodDistanceSquared(HayPiecePickup candidate, Vector3 origin)
		{
			if (candidate == null)
			{
				return float.PositiveInfinity;
			}
			Collider collider = candidate.GetComponent<Collider>();
			if (collider == null)
			{
				collider = candidate.GetComponentInChildren<Collider>(includeInactive: true);
			}
			return (((collider != null) ? collider.bounds.ClosestPoint(origin) : candidate.transform.position) - origin).sqrMagnitude;
		}

		private void TryEatCurrentTargetServer()
		{
			if (!serverFleeingTornado && !serverFleeingFromDamage && IsEligibleFood(foodTarget))
			{
				TryEatFoodServer(foodTarget);
			}
		}

		private bool TryEatFoodServer(HayPiecePickup consumedTarget)
		{
			if (Time.unscaledTime < nextEatAt || !IsEdibleWorldHay(consumedTarget) || ResolveFoodDistanceSquared(consumedTarget, base.Body.position) > eatDistance * eatDistance)
			{
				return false;
			}
			HaystackDirector sourceDirector = consumedTarget.SourceDirector;
			foodTarget = null;
			nextEatAt = Time.unscaledTime + eatCooldown;
			if (sourceDirector == null || !sourceDirector.TryConsumeWorldHayForPigServer(this, consumedTarget, out var units))
			{
				nextEatAt = Time.unscaledTime;
				nextFoodScanAt = 0f;
				return false;
			}
			PlayPigEatRpc(ulong.MaxValue);
			BeginGrazingServer(2.2f, keepWalking: true);
			networkSatiety.Value = Mathf.Clamp(networkSatiety.Value + Mathf.Max(1, units), 0, Mathf.Max(1, satietyCapacity));
			mealsThisVisit++;
			if (IsSatiated)
			{
				satiatedAt = Time.unscaledTime;
			}
			if (IsSatiated || mealsThisVisit >= Mathf.Max(1, maximumMealsPerVisit))
			{
				FinishForagingVisitServer(leaveDome: true);
			}
			return true;
		}

		private void UpdateSatietyServer()
		{
			if (IsSatiated && !(Time.unscaledTime - satiatedAt < satiatedSeconds))
			{
				networkSatiety.Value = 0;
				satiatedAt = float.NegativeInfinity;
				ChooseRoamingGoalServer();
			}
		}

		private bool TryBeginForagingVisitServer()
		{
			float unscaledTime = Time.unscaledTime;
			if (PlayerHayOffLimits)
			{
				return false;
			}
			if (!PigForagingPolicy.CanBeginVisit(mayVisitDome, IsSatiated, unscaledTime, nextForagingVisitAt, foragingDeterredUntil))
			{
				return false;
			}
			nextScentDecisionAt = unscaledTime + Mathf.Lerp(4.5f, 8f, (float)serverRandom.NextDouble());
			bool flag = TryFindLooseHayScentServer(base.Body.position, out var nearest, out var looseHayUnits);
			float num = PigForagingPolicy.ResolveVisitChance(domeVisitChance, looseHayUnits);
			if (serverRandom.NextDouble() >= (double)num)
			{
				return false;
			}
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			if (activeServerDirector == null)
			{
				return false;
			}
			isForagingVisit = true;
			isStaleHayCleanupVisit = false;
			approachingScentZone = true;
			mealsThisVisit = 0;
			foragingEndsAt = unscaledTime + maximumForagingSeconds;
			foodTarget = null;
			if (flag && nearest != null)
			{
				if (ResolveFoodDistanceSquared(nearest, base.Body.position) <= foodSearchRadius * foodSearchRadius)
				{
					foodTarget = nearest;
					approachingScentZone = false;
				}
				else
				{
					serverGoal = ResolveGroundedPosition(nearest.transform.position);
				}
				return true;
			}
			float f = (float)serverRandom.NextDouble() * MathF.PI * 2f;
			Vector3 vector = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f));
			serverGoal = ResolveGroundedPosition(activeServerDirector.DomeCenterWorld + vector * Mathf.Max(2f, activeServerDirector.DomeRadius + 1.8f));
			return true;
		}

		private void ChooseRoamingGoalServer()
		{
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			if (IsSatiated && activeServerDirector != null)
			{
				float num = activeServerDirector.DomeRadius + domeDepartureMargin;
				if (Vector3.ProjectOnPlane(base.Body.position - activeServerDirector.DomeCenterWorld, Vector3.up).sqrMagnitude < num * num)
				{
					ChooseDepartureGoalServer(activeServerDirector);
				}
				else
				{
					ChooseWanderingGoalServer();
				}
			}
			else if (!(activeServerDirector != null) || !TryBeginForagingVisitServer())
			{
				ChooseWanderingGoalServer();
			}
		}

		private void ChooseWanderingGoalServer()
		{
			float f = (float)serverRandom.NextDouble() * MathF.PI * 2f;
			Vector3 vector = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f));
			float num = Mathf.Lerp(Mathf.Min(3f, homeRadius), homeRadius, (float)serverRandom.NextDouble());
			Vector3 vector2 = homePosition + vector * num;
			if (roamingPlayArea != null && roamingPlayArea.HasFence)
			{
				vector2 = roamingPlayArea.Clamp(vector2, 5f);
			}
			serverGoal = ResolveGroundedPosition(vector2);
		}

		private void FinishForagingVisitServer(bool leaveDome)
		{
			isForagingVisit = false;
			isStaleHayCleanupVisit = false;
			approachingScentZone = false;
			foodTarget = null;
			mealsThisVisit = 0;
			float a = Mathf.Min(minimumForagingCooldown, maximumForagingCooldown);
			float b = Mathf.Max(minimumForagingCooldown, maximumForagingCooldown);
			TryFindLooseHayScentServer(base.Body.position, out var _, out var looseHayUnits);
			float num = PigForagingPolicy.ResolveCooldownScale(looseHayUnits);
			nextForagingVisitAt = Time.unscaledTime + Mathf.Lerp(a, b, (float)serverRandom.NextDouble()) * num;
			nextScentDecisionAt = nextForagingVisitAt;
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			if (leaveDome && activeServerDirector != null)
			{
				ChooseDepartureGoalServer(activeServerDirector);
			}
			else
			{
				ChooseWanderingGoalServer();
			}
		}

		private void ApplyThrowDeterrenceServer()
		{
			if (base.IsServer && serverRandom != null)
			{
				float a = Mathf.Min(minimumThrowDeterrenceSeconds, maximumThrowDeterrenceSeconds);
				float b = Mathf.Max(minimumThrowDeterrenceSeconds, maximumThrowDeterrenceSeconds);
				foragingDeterredUntil = Mathf.Max(foragingDeterredUntil, Time.unscaledTime + Mathf.Lerp(a, b, (float)serverRandom.NextDouble()));
				nextForagingVisitAt = Mathf.Max(nextForagingVisitAt, foragingDeterredUntil);
				nextScentDecisionAt = nextForagingVisitAt;
				isForagingVisit = false;
				isStaleHayCleanupVisit = false;
				approachingScentZone = false;
				foodTarget = null;
				mealsThisVisit = 0;
			}
		}

		private void ChooseDepartureGoalServer(HaystackDirector director)
		{
			Vector3 vector = Vector3.ProjectOnPlane(base.Body.position - director.DomeCenterWorld, Vector3.up);
			if (vector.sqrMagnitude < 0.01f)
			{
				float f = (float)serverRandom.NextDouble() * MathF.PI * 2f;
				vector = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f));
			}
			serverGoal = ResolveGroundedPosition(director.DomeCenterWorld + vector.normalized * (director.DomeRadius + domeDepartureMargin));
		}

		private Vector3 ResolveGroundedPosition(Vector3 candidate)
		{
			if (TerrainSandService.TryGetTerrainHeight(candidate, out var height))
			{
				candidate.y = height + groundClearance;
			}
			else
			{
				candidate.y = ((base.Body != null) ? base.Body.position.y : base.transform.position.y);
			}
			return candidate;
		}

		internal void RecoverLostPigServer(Vector3 position)
		{
			if (base.IsServer && base.IsSpawned && !base.IsHeld && !InventoryStowed && !IsBeingShredded && !IsDead && !(base.Body == null))
			{
				buriedInHaySince = -1f;
				CancelGrazingServer();
				foodTarget = null;
				serverHopStartedAt = -1.0;
				networkHopStartedAt.Value = -1.0;
				serverChargeStartedAt = -1.0;
				isForagingVisit = false;
				approachingScentZone = false;
				homePosition = position;
				base.Body.detectCollisions = true;
				Quaternion rotation = Quaternion.Euler(0f, base.Body.rotation.eulerAngles.y, 0f);
				base.Body.rotation = rotation;
				base.transform.rotation = rotation;
				PrepareForRoamingServer(position, groundToTerrain: false);
				serverGoal = position;
				serverPauseUntil = Time.unscaledTime + 0.5f;
				NetworkPoseSnap.SnapIfPresent(base.gameObject);
			}
		}

		internal bool TryReturnToThrowerServer(HaystackDirector director)
		{
			if (!base.IsServer || base.Body == null || director == null || lastHandlerClientIdServer == ulong.MaxValue || Time.unscaledTime - lastHandlerReleasedAt > 20f)
			{
				return false;
			}
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.ConnectedClients.TryGetValue(lastHandlerClientIdServer, out var value) || value.PlayerObject == null)
			{
				return false;
			}
			PhysicsPlayerController component = value.PlayerObject.GetComponent<PhysicsPlayerController>();
			if (component == null)
			{
				return false;
			}
			Vector3 vector = component.transform.position + Vector3.up * 0.6f;
			for (float num = 1.2f; num <= 4f; num += 0.7f)
			{
				for (int i = 0; i < 8; i++)
				{
					Vector3 candidate = vector + Quaternion.AngleAxis((float)i * 45f, Vector3.up) * component.transform.forward * num;
					candidate = ResolveGroundedPosition(candidate);
					if (!director.IsPigBuriedInSolidHay(candidate))
					{
						RecoverLostPigServer(candidate);
						return true;
					}
				}
			}
			return false;
		}

		internal bool NeedsBuriedHayRecoveryServer(HaystackDirector director)
		{
			if (base.IsHeld || InventoryStowed || IsBeingShredded || IsDead || !(base.Body != null) || !(director != null) || !director.IsPigBuriedInSolidHay(base.Body.worldCenterOfMass))
			{
				buriedInHaySince = -1f;
				return false;
			}
			if (buriedInHaySince < 0f)
			{
				buriedInHaySince = Time.unscaledTime;
			}
			return Time.unscaledTime - buriedInHaySince >= 1.5f;
		}

		internal bool TryExtractFromHayServer(HaystackDirector director)
		{
			if (!base.IsServer || base.Body == null || director == null)
			{
				return false;
			}
			Vector3 position = base.Body.position;
			if (director.TryGetPhysicsHayTopAbove(position, out var top) && !director.IsPigBuriedInSolidHay(top))
			{
				RecoverLostPigServer(top);
				return true;
			}
			for (float num = 1f; num <= 12f; num++)
			{
				Vector3 vector = position + Vector3.up * num;
				if (!director.IsPigBuriedInSolidHay(vector))
				{
					RecoverLostPigServer(vector);
					return true;
				}
			}
			for (float num2 = 2f; num2 <= 10f; num2 += 2f)
			{
				for (int i = 0; i < 8; i++)
				{
					Vector3 vector2 = position + Vector3.up * 1.5f + Quaternion.AngleAxis((float)i * 45f, Vector3.up) * Vector3.forward * num2;
					if (!director.IsPigBuriedInSolidHay(vector2))
					{
						RecoverLostPigServer(vector2);
						return true;
					}
				}
			}
			return false;
		}

		private void PrepareForRoamingServer(Vector3 position, bool groundToTerrain = true)
		{
			if (!(base.Body == null))
			{
				serverGoalBlockedSince = float.NegativeInfinity;
				serverThrownBodyImpactArmed = false;
				serverBlockedSince = float.NegativeInfinity;
				serverUnstuckUntil = float.NegativeInfinity;
				serverUnstuckHeading = Vector3.zero;
				serverStallRedirectSequence = 0;
				if (!base.Body.isKinematic)
				{
					base.Body.linearVelocity = Vector3.zero;
					base.Body.angularVelocity = Vector3.zero;
				}
				base.Body.constraints = (RigidbodyConstraints)80;
				base.Body.useGravity = false;
				if (base.Body.collisionDetectionMode != CollisionDetectionMode.Discrete)
				{
					base.Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
				}
				base.Body.isKinematic = true;
				position = EscapeWorldGeometryServer(position);
				if (groundToTerrain)
				{
					position = ResolveGroundedPosition(position);
				}
				base.transform.position = position;
				base.Body.position = position;
			}
		}

		private Vector3 EscapeWorldGeometryServer(Vector3 position)
		{
			if (base.Body == null)
			{
				return position;
			}
			Collider[] componentsInChildren = GetComponentsInChildren<Collider>();
			float num = 0.35f;
			Collider[] array = componentsInChildren;
			foreach (Collider collider in array)
			{
				if (collider != null && !collider.isTrigger && collider.enabled)
				{
					num = Mathf.Max(num, Mathf.Max(collider.bounds.extents.x, collider.bounds.extents.z));
				}
			}
			Vector3 vector = position - base.Body.position;
			for (int j = 0; j < 4; j++)
			{
				bool flag = false;
				array = componentsInChildren;
				foreach (Collider collider2 in array)
				{
					if (collider2 == null || collider2.isTrigger || !collider2.enabled)
					{
						continue;
					}
					Vector3 positionA = collider2.transform.position + vector;
					Bounds bounds = collider2.bounds;
					bounds.center += vector;
					int num2 = Physics.OverlapBoxNonAlloc(bounds.center, bounds.extents, escapeHits, Quaternion.identity, -1, QueryTriggerInteraction.Ignore);
					for (int k = 0; k < num2; k++)
					{
						Collider collider3 = escapeHits[k];
						if (IsWorld(collider3) && Physics.ComputePenetration(collider2, positionA, collider2.transform.rotation, collider3, collider3.transform.position, collider3.transform.rotation, out var direction, out var distance))
						{
							Vector3 vector2 = Vector3.ProjectOnPlane(direction, Vector3.up);
							if (!(vector2.sqrMagnitude < 0.0001f))
							{
								vector2.Normalize();
								float a = Mathf.Max(0.02f, distance / Mathf.Max(0.2f, Vector3.Dot(vector2, direction)));
								vector += vector2 * (Mathf.Min(a, 2f) + 0.02f);
								flag = true;
							}
						}
					}
				}
				if (!flag)
				{
					break;
				}
			}
			position = base.Body.position + vector;
			bool queriesHitBackfaces = Physics.queriesHitBackfaces;
			Physics.queriesHitBackfaces = true;
			try
			{
				Vector3 origin = position + Vector3.up * Mathf.Max(0.25f, groundClearance + 0.2f);
				float num3 = float.PositiveInfinity;
				Vector3 vector3 = position;
				int num4 = 0;
				Vector3[] escapeDirections = EscapeDirections;
				foreach (Vector3 vector4 in escapeDirections)
				{
					if (Physics.Raycast(origin, vector4, out var hitInfo, 8f, -1, QueryTriggerInteraction.Ignore) && IsWorld(hitInfo.collider) && !(Vector3.Dot(hitInfo.normal, vector4) <= 0f))
					{
						num4++;
						if (hitInfo.distance < num3)
						{
							num3 = hitInfo.distance;
							vector3 = position + vector4 * (hitInfo.distance + num + 0.15f);
						}
					}
				}
				if (num4 >= EscapeDirections.Length / 2 && float.IsFinite(num3))
				{
					position = vector3;
				}
			}
			finally
			{
				Physics.queriesHitBackfaces = queriesHitBackfaces;
			}
			return position;
			bool IsWorld(Collider other)
			{
				if (other != null && !other.isTrigger && other.enabled && !(other is TerrainCollider) && !other.transform.IsChildOf(base.transform) && (other.attachedRigidbody == null || other.attachedRigidbody.isKinematic))
				{
					return other.GetComponentInParent<PhysicsPlayerController>() == null;
				}
				return false;
			}
		}

		private void BeginDynamicRecoveryServer()
		{
			if (!(base.Body == null) && !IsBeingShredded)
			{
				CancelGrazingServer();
				serverHopStartedAt = -1.0;
				networkHopStartedAt.Value = -1.0;
				base.Body.constraints = (RigidbodyConstraints)80;
				base.Body.useGravity = true;
				base.Body.isKinematic = false;
				base.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
				base.Body.maxDepenetrationVelocity = 2f;
				Quaternion rotation = Quaternion.Euler(0f, base.Body.rotation.eulerAngles.y, 0f);
				base.transform.rotation = rotation;
				base.Body.rotation = rotation;
				base.Body.WakeUp();
				serverDynamicLandingSignaled = false;
				serverPauseUntil = Time.unscaledTime + 0.3f;
			}
		}

		private void RecoverDynamicBodyServer()
		{
			if (Time.fixedTime < windDrivenUntil || base.Body == null || !TryGetGroundSupportServer(out var support))
			{
				return;
			}
			if (!serverDynamicLandingSignaled)
			{
				serverDynamicLandingSignaled = true;
				networkLandingSequence.Value++;
			}
			if (PigSlopeMotion.ShouldSlide(support.normal))
			{
				ApplySteepSlopeSlideServer(support.normal);
				return;
			}
			Vector3 linearVelocity = base.Body.linearVelocity;
			if (!(Mathf.Abs(linearVelocity.y) > 1.25f) && !(Vector3.ProjectOnPlane(linearVelocity, Vector3.up).sqrMagnitude > 2.25f))
			{
				Quaternion quaternion = Quaternion.Euler(0f, base.Body.rotation.eulerAngles.y, 0f);
				base.Body.MoveRotation(Quaternion.RotateTowards(base.Body.rotation, quaternion, turnDegreesPerSecond * Time.fixedDeltaTime));
				base.Body.angularVelocity = Vector3.zero;
				base.Body.linearVelocity = Vector3.ProjectOnPlane(linearVelocity, Vector3.up) * 0.45f;
				if (!(Quaternion.Angle(base.Body.rotation, quaternion) > 3f))
				{
					base.transform.rotation = quaternion;
					base.Body.rotation = quaternion;
					Vector3 position = base.Body.position;
					Vector3 vector = position - support.point;
					position.y = support.point.y - (vector.x * support.normal.x + vector.z * support.normal.z) / support.normal.y + groundClearance;
					PrepareForRoamingServer(position, groundToTerrain: false);
					ChooseRoamingGoalServer();
				}
			}
		}

		private void ApplySteepSlopeSlideServer(Vector3 supportNormal)
		{
			Vector3 vector = PigSlopeMotion.ResolveDownhill(supportNormal);
			if (!(vector.sqrMagnitude < 0.001f))
			{
				float num = Vector3.Dot(base.Body.linearVelocity, vector);
				if (num > slopeSlideTargetSpeed)
				{
					base.Body.linearVelocity -= vector * (num - slopeSlideTargetSpeed);
				}
				Vector3 vector2 = vector;
				if (TryGetHardObstacleOnFoodRouteServer(vector, Mathf.Max(0.5f, groundClearance + 0.2f), out var blockingNormal))
				{
					vector2 = PigNpcNavigationPolicy.ResolveSurfaceSlideHeading(vector, blockingNormal, serverTerrainDiversionSign, navigationSurfaceOutwardBias);
				}
				float num2 = Vector3.Dot(base.Body.linearVelocity, vector2);
				float num3 = Mathf.Max(0f, slopeSlideTargetSpeed - num2);
				if (num3 > 0f)
				{
					float num4 = Mathf.Clamp01(num3 / Mathf.Max(0.1f, slopeSlideTargetSpeed));
					base.Body.AddForce(vector2 * slopeSlideAcceleration * num4, ForceMode.Acceleration);
				}
				Vector3 vector3 = Vector3.ProjectOnPlane(vector2, Vector3.up);
				if (vector3.sqrMagnitude > 0.001f)
				{
					Quaternion to = Quaternion.LookRotation(vector3.normalized, Vector3.up);
					base.Body.MoveRotation(Quaternion.RotateTowards(base.Body.rotation, to, turnDegreesPerSecond * Time.fixedDeltaTime));
				}
				base.Body.angularVelocity = Vector3.zero;
			}
		}

		private bool TryGetGroundSupportServer(out RaycastHit support)
		{
			support = default;
			int num = Physics.RaycastNonAlloc(base.Body.position + Vector3.up * 0.08f, Vector3.down, groundHits, Mathf.Max(0.5f, groundClearance + 0.28f), -1, QueryTriggerInteraction.Ignore);
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = groundHits[i];
				Collider collider = raycastHit.collider;
				if (IsStableWalkingSupport(collider) && !collider.transform.IsChildOf(base.transform) && !(raycastHit.normal.y <= 0.05f) && !(raycastHit.distance >= num2))
				{
					num2 = raycastHit.distance;
					support = raycastHit;
				}
			}
			if (support.collider != null)
			{
				return true;
			}
			return TryGetCapsuleGroundSupportServer(out support);
		}

		private bool TryGetCapsuleGroundSupportServer(out RaycastHit support)
		{
			support = default;
			if (!(base.PickupCollider is CapsuleCollider { enabled: not false } capsuleCollider))
			{
				return false;
			}
			Transform obj = capsuleCollider.transform;
			Vector3 lossyScale = obj.lossyScale;
			lossyScale = new Vector3(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z));
			int direction = capsuleCollider.direction;
			Vector3 direction2 = direction switch
			{
				1 => Vector3.up, 
				0 => Vector3.right, 
				_ => Vector3.forward, 
			};
			float num = capsuleCollider.radius * Mathf.Max(lossyScale[(direction + 1) % 3], lossyScale[(direction + 2) % 3]);
			float num2 = Mathf.Max(0f, capsuleCollider.height * lossyScale[direction] * 0.5f - num);
			Vector3 vector = obj.TransformPoint(capsuleCollider.center) + Vector3.up * 0.12f;
			Vector3 vector2 = obj.TransformDirection(direction2).normalized * num2;
			int num3 = Physics.CapsuleCastNonAlloc(vector - vector2, vector + vector2, num, Vector3.down, groundHits, 0.24f, -1, QueryTriggerInteraction.Ignore);
			float num4 = float.PositiveInfinity;
			for (int i = 0; i < num3; i++)
			{
				RaycastHit raycastHit = groundHits[i];
				if (IsStableWalkingSupport(raycastHit.collider) && !raycastHit.collider.transform.IsChildOf(base.transform) && !(raycastHit.normal.y <= 0.05f) && !(raycastHit.distance >= num4))
				{
					support = raycastHit;
					num4 = raycastHit.distance;
				}
			}
			return support.collider != null;
		}

		internal static bool IsStableWalkingSupport(Collider collider)
		{
			if (collider == null || collider.isTrigger || collider.GetComponentInParent<PhysicsPlayerController>() != null)
			{
				return false;
			}
			if (collider.GetComponentInParent<HayWheelbarrowVehicle>() != null || (collider.attachedRigidbody != null && !collider.attachedRigidbody.isKinematic))
			{
				return false;
			}
			HayInventoryWorldItem componentInParent = collider.GetComponentInParent<HayInventoryWorldItem>();
			if (componentInParent != null)
			{
				if (componentInParent.ToolActive)
				{
					return !componentInParent.IsHeld;
				}
				return false;
			}
			if (collider.GetComponentInParent<HandheldItem>() == null)
			{
				return collider.GetComponentInParent<HayPiecePickup>() == null;
			}
			return false;
		}

		private void GetNavigationCapsule(out Vector3 pointA, out Vector3 pointB, out float radius)
		{
			if (base.PickupCollider is CapsuleCollider capsuleCollider)
			{
				Transform obj = capsuleCollider.transform;
				Vector3 lossyScale = obj.lossyScale;
				lossyScale = new Vector3(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z));
				int direction = capsuleCollider.direction;
				Vector3 direction2 = direction switch
				{
					1 => Vector3.up, 
					0 => Vector3.right, 
					_ => Vector3.forward, 
				};
				radius = capsuleCollider.radius * Mathf.Max(lossyScale[(direction + 1) % 3], lossyScale[(direction + 2) % 3]);
				float num = Mathf.Max(0f, capsuleCollider.height * lossyScale[direction] * 0.5f - radius);
				Vector3 vector = obj.TransformPoint(capsuleCollider.center);
				Vector3 vector2 = obj.TransformDirection(direction2).normalized * num;
				pointA = vector - vector2;
				pointB = vector + vector2;
				radius *= 0.98f;
			}
			else
			{
				pointA = (pointB = base.Body.worldCenterOfMass);
				radius = 0.4f;
			}
		}

		internal static PigNpcItem FindSpawnedByNetworkObjectId(ulong networkObjectId)
		{
			if (networkObjectId == 0L)
			{
				return null;
			}
			if (!SpawnedByNetworkId.TryGetValue(networkObjectId, out var value) || !(value != null) || !value.IsSpawned)
			{
				return null;
			}
			return value;
		}

		internal const int PopulationLimit = 8;

		internal static bool IsPopulationFull
		{
			get
			{
				int count = 0;
				foreach (PigNpcItem pig in SpawnedByNetworkId.Values)
				{
					if (pig != null && pig.IsSpawned && ++count >= PopulationLimit)
					{
						return true;
					}
				}
				return false;
			}
		}

		internal static void CopySpawnedPigs(List<PigNpcItem> destination)
		{
			if (destination == null)
			{
				return;
			}
			destination.Clear();
			foreach (KeyValuePair<ulong, PigNpcItem> item in SpawnedByNetworkId)
			{
				PigNpcItem value = item.Value;
				if (value != null && value.IsSpawned)
				{
					destination.Add(value);
				}
			}
		}

		internal bool TryStowInHotbarServer()
		{
			return PigCarryPolicy.CanStowInHotbar;
		}

		internal bool TryRestoreFromHotbarServer(Pose worldPose)
		{
			if (!base.IsServer || !base.IsSpawned || !InventoryStowed || IsBeingShredded || !IsFinite(worldPose.position) || !IsFinite(worldPose.rotation))
			{
				return false;
			}
			base.transform.SetPositionAndRotation(worldPose.position, worldPose.rotation);
			if (base.Body != null)
			{
				base.Body.position = worldPose.position;
				base.Body.rotation = worldPose.rotation;
			}
			SnapNetworkTransformServer(worldPose.position, worldPose.rotation);
			networkInventoryStowed.Value = false;
			ApplyInventoryStowedPresentation(stowed: false);
			BeginDynamicRecoveryServer();
			if (base.Body != null)
			{
				base.Body.linearVelocity = Vector3.zero;
				base.Body.angularVelocity = Vector3.zero;
			}
			return true;
		}

		private void UpdateCampfireCookingServer()
		{
			if (base.IsServer)
			{
				float heat = 0f;
				bool flag = base.IsHeld && CampfireBurnZone.TryGetHeldCookingHeat(base.transform.position, out heat);
				if (flag && serverCooked01 < 1f)
				{
					serverCooked01 = Mathf.Clamp01(serverCooked01 + Time.fixedDeltaTime * heat / Mathf.Max(1f, secondsToFullyCook));
				}
				if (!((Time.unscaledTime < nextCookReplicationAt) & flag) && !(Mathf.Abs(networkCooked01.Value - serverCooked01) < 0.005f))
				{
					nextCookReplicationAt = Time.unscaledTime + 0.08f;
					networkCooked01.Value = serverCooked01;
				}
			}
		}

		private void CacheCookRenderers()
		{
			Transform transform = ((base.VisualRoot != null) ? base.VisualRoot : base.transform);
			cookRenderers = transform.GetComponentsInChildren<Renderer>(includeInactive: true);
			cookBaseColors = new Color[cookRenderers.Length];
			for (int i = 0; i < cookRenderers.Length; i++)
			{
				Material material = ((cookRenderers[i] != null) ? cookRenderers[i].sharedMaterial : null);
				if (material != null && material.HasProperty("_BaseColor"))
				{
					cookBaseColors[i] = material.GetColor("_BaseColor");
				}
				else if (material != null && material.HasProperty("_Color"))
				{
					cookBaseColors[i] = material.GetColor("_Color");
				}
				else
				{
					cookBaseColors[i] = Color.white;
				}
			}
			if (cookPropertyBlock == null)
			{
				cookPropertyBlock = new MaterialPropertyBlock();
			}
		}

		private void ApplyCookPresentation()
		{
			float num = Mathf.Clamp01(networkCooked01.Value);
			float num2 = ResolveDamageFlash01();
			if (Mathf.Abs(num - appliedCooked01) < 0.002f && Mathf.Abs(num2 - appliedDamageFlash) < 0.01f)
			{
				return;
			}
			if (cookRenderers == null || cookRenderers.Length == 0)
			{
				CacheCookRenderers();
			}
			appliedCooked01 = num;
			appliedDamageFlash = num2;
			for (int i = 0; i < cookRenderers.Length; i++)
			{
				Renderer renderer = cookRenderers[i];
				if (!(renderer == null))
				{
					Color a = ((i < cookBaseColors.Length) ? cookBaseColors[i] : Color.white);
					Color a2 = Color.Lerp(b: new Color(0.012f, 0.009f, 0.007f, a.a), a: a, t: num);
					a2 = Color.Lerp(b: new Color(1f, 0.025f, 0.018f, a2.a), a: a2, t: num2 * 0.9f);
					renderer.GetPropertyBlock(cookPropertyBlock);
					cookPropertyBlock.SetColor("_BaseColor", a2);
					cookPropertyBlock.SetColor("_Color", a2);
					renderer.SetPropertyBlock(cookPropertyBlock);
					cookPropertyBlock.Clear();
				}
			}
		}

		private float ResolveDamageFlash01()
		{
			float num = Time.unscaledTime - damageFlashStartedAt;
			float num2 = Mathf.Max(0.05f, damageFlashSeconds);
			if (num < 0f || num >= num2)
			{
				return 0f;
			}
			float t = Mathf.Clamp01(num / num2);
			return 1f - Mathf.SmoothStep(0f, 1f, t);
		}

		internal bool TryThrowFromHotbarServer(HandheldItemController previousHolder, Pose releasePose, Vector3 requestedDirection, float charge01)
		{
			if (!base.IsServer || previousHolder == null || base.Body == null || !InventoryStowed || requestedDirection.sqrMagnitude < 0.01f || !TryRestoreFromHotbarServer(releasePose))
			{
				return false;
			}
			float num = Mathf.Clamp01(charge01);
			float t = num * num * (3f - 2f * num);
			float num2 = Mathf.Lerp(minimumThrowImpulse, maximumThrowImpulse, t) * Mathf.Max(1f, throwImpulseScale);
			Vector3 vector = ResolveThrowDirection(requestedDirection, base.transform.forward);
			Collider[] componentsInChildren = previousHolder.GetComponentsInChildren<Collider>(includeInactive: true);
			Collider[] componentsInChildren2 = GetComponentsInChildren<Collider>(includeInactive: true);
			IgnoreHolderCollisions(componentsInChildren2, componentsInChildren);
			base.Body.linearVelocity = Vector3.zero;
			base.Body.angularVelocity = Vector3.zero;
			base.Body.maxLinearVelocity = Mathf.Max(base.Body.maxLinearVelocity, 120f);
			base.Body.AddForce(vector * num2, ForceMode.Impulse);
			base.Body.AddTorque(Vector3.up * Mathf.Lerp(0.35f, 1.2f, num), ForceMode.Impulse);
			serverThrownAt = Time.unscaledTime;
			serverThrownBodyImpactArmed = true;
			ApplyThrowDeterrenceServer();
			ThrowReleaseFeedbackRpc(num);
			LastThrowerClientIdServer = previousHolder.OwnerClientId;
			NeedleRunFunStats.RecordThrow(LastThrowerClientIdServer, base.transform.position);
			return true;
		}

		private void OnCollisionEnter(Collision collision)
		{
			if (!base.IsServer || base.Body == null || InventoryStowed || IsBeingShredded || collision == null || (!IsDead && TryApplyThrownCollisionDamageServer(collision) && IsDead))
			{
				return;
			}
			float unscaledTime = Time.unscaledTime;
			if (serverThrownBodyImpactArmed && unscaledTime >= nextThrownBodyImpactAt)
			{
				float num = RagdollImpactAudio.ResolveStrongestNormalSpeed(collision, out var contactPoint);
				if (RagdollImpactAudio.IsMeaningfulHardImpact(num, collision.impulse.magnitude, 3.8f, 2.8f))
				{
					nextThrownBodyImpactAt = unscaledTime + 0.46f;
					float strength = Mathf.InverseLerp(3.8f, 11.5f, num);
					PlayThrownBodyImpactRpc(contactPoint, strength);
				}
			}
			if (!(unscaledTime - serverThrownAt > 2.5f) && !(unscaledTime < nextThrownImpactAt) && ThrownImpactKnockback.TryApply(collision, base.Body, 1.2f))
			{
				nextThrownImpactAt = unscaledTime + 0.14f;
			}
		}

		private bool TryApplyThrownCollisionDamageServer(Collision collision)
		{
			if (collision.collider == null)
			{
				return false;
			}
			Vector3 point = ((collision.contactCount > 0) ? collision.GetContact(0).point : collision.collider.bounds.center);
			MonoBehaviour[] componentsInParent = collision.collider.GetComponentsInParent<MonoBehaviour>(includeInactive: true);
			for (int i = 0; i < componentsInParent.Length; i++)
			{
				if (componentsInParent[i] is IThrownDamageSource thrownDamageSource && thrownDamageSource.TryCreateThrownDamageHitServer(collision.relativeVelocity.magnitude, point, out var hit))
				{
					return TryApplyThrownDamageServer(in hit);
				}
			}
			return false;
		}

		void IWindForceReceiver.ApplyWindServer(Vector3 velocityChange)
		{
			if (base.IsSpawned && base.IsServer && !IsDead && !base.IsHeld && !InventoryStowed && !IsBeingShredded && !(base.Body == null))
			{
				if (base.Body.isKinematic)
				{
					BeginDynamicRecoveryServer();
				}
				windDrivenUntil = Time.fixedTime + 0.3f;
				base.Body.AddForce(velocityChange, ForceMode.VelocityChange);
				base.Body.WakeUp();
			}
		}

		bool IAnimalToolTarget.ReceiveToolStrikeServer(HayTool tool, Vector3 point, Vector3 direction, Vector3 origin)
		{
			if (!((IAnimalToolTarget)this).CanReceiveToolStrike || !AnimalToolCombat.IsWeapon(tool) || !TryApplySnakeBiteDamageServer(AnimalToolCombat.Damage(tool), origin))
			{
				return false;
			}
			if (!IsDead)
			{
				BeginDynamicRecoveryServer();
			}
			if (base.Body != null && !base.Body.isKinematic)
			{
				base.Body.AddForce(AnimalToolCombat.Impulse(tool, direction), ForceMode.VelocityChange);
				base.Body.WakeUp();
			}
			return true;
		}

		public bool TryApplyThrownDamageServer(in ThrownDamageHit hit)
		{
			if (!base.IsSpawned || !base.IsServer || IsDead || base.IsHeld || InventoryStowed || IsBeingShredded || !hit.IsValid || hit.RelativeSpeed < minimumDamageImpactSpeed)
			{
				return false;
			}
			int instanceID = hit.Source.GetInstanceID();
			if (acceptedThrowSequenceBySource.TryGetValue(instanceID, out var value) && value == hit.ThrowSequence)
			{
				return false;
			}
			acceptedThrowSequenceBySource[instanceID] = hit.ThrowSequence;
			byte b = PigDamageRules.Apply(networkHealth.Value, hit.Kind);
			if (b == networkHealth.Value)
			{
				return false;
			}
			networkHealth.Value = b;
			PlayWildlifeDamageVfxRpc(hit.Point, b == 0);
			BeginDamageFleeServer(hit.Origin);
			if (b > 0)
			{
				if (Time.unscaledTime >= nextDamageGruntAt)
				{
					nextDamageGruntAt = Time.unscaledTime + 0.35f;
					PlayPigDamageGruntRpc();
				}
				return true;
			}
			EnterDeadStateServer(hit.Point);
			return true;
		}

		internal bool TryApplySnakeBiteDamageServer(int damage, Vector3 biteOrigin)
		{
			if (!base.IsSpawned || !base.IsServer || IsDead || InventoryStowed || IsBeingShredded || damage <= 0)
			{
				return false;
			}
			byte b = (byte)Mathf.Max(0, networkHealth.Value - damage);
			if (b == networkHealth.Value)
			{
				return false;
			}
			networkHealth.Value = b;
			Vector3 impactPoint = base.transform.position + Vector3.up * 0.18f;
			PlayWildlifeDamageVfxRpc(impactPoint, b == 0);
			BeginDamageFleeServer(biteOrigin);
			if (b > 0)
			{
				if (Time.unscaledTime >= nextDamageGruntAt)
				{
					nextDamageGruntAt = Time.unscaledTime + 0.35f;
					PlayPigDamageGruntRpc();
				}
				return true;
			}
			EnterDeadStateServer(biteOrigin);
			return true;
		}

		internal bool TryApplyExplosionDamageServer(Vector3 blastCenter)
		{
			if (!base.IsSpawned || !base.IsServer || IsDead)
			{
				return false;
			}
			networkHealth.Value = 0;
			PlayWildlifeDamageVfxRpc(base.transform.position + Vector3.up * 0.18f, lethal: true);
			EnterDeadStateServer(blastCenter);
			return true;
		}

		private void EnterDeadStateServer(Vector3 impactOrigin)
		{
			if (networkDead.Value)
			{
				return;
			}
			if (base.IsHeld)
			{
				ForceDropServer(restoreSpawnPose: false);
			}
			networkDeathStartedAt.Value = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
			networkDead.Value = true;
			serverHopStartedAt = -1.0;
			networkHopStartedAt.Value = -1.0;
			foodTarget = null;
			isForagingVisit = false;
			if (!(base.Body == null))
			{
				base.Body.isKinematic = false;
				base.Body.useGravity = true;
				base.Body.linearVelocity = Vector3.zero;
				base.Body.constraints = RigidbodyConstraints.None;
				Vector3 vector = base.transform.position - impactOrigin;
				vector.y = Mathf.Max(0.18f, vector.y);
				if (vector.sqrMagnitude < 0.001f)
				{
					vector = Vector3.up;
				}
				Vector3 lhs = Vector3.ProjectOnPlane(vector, Vector3.up);
				float num = ((!(lhs.sqrMagnitude > 0.001f)) ? (((base.NetworkObjectId & 1) == 0L) ? 1f : (-1f)) : ((Vector3.Dot(lhs, base.transform.right) >= 0f) ? 1f : (-1f)));
				base.Body.linearDamping = Mathf.Max(base.Body.linearDamping, deathLinearDamping);
				base.Body.angularDamping = Mathf.Max(base.Body.angularDamping, deathAngularDamping);
				base.Body.AddForce(vector.normalized * 1.1f + Vector3.up * 0.65f, ForceMode.VelocityChange);
				base.Body.AddTorque(base.transform.forward * (num * Mathf.Max(0f, deathSideFallTorque)), ForceMode.VelocityChange);
			}
		}

		private void ConfigureCorpsePhysics()
		{
			if (IsBeingShredded)
			{
				return;
			}
			Collider[] componentsInChildren = GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider collider in componentsInChildren)
			{
				if (!collider.isTrigger)
				{
					collider.enabled = true;
				}
			}
			if (!(base.Body == null))
			{
				base.Body.detectCollisions = true;
				base.Body.useGravity = true;
				base.Body.maxDepenetrationVelocity = 2f;
			}
		}

		private void HandleHealthChanged(byte previous, byte current)
		{
			if (current < previous)
			{
				damageFlashStartedAt = Time.unscaledTime;
				appliedDamageFlash = float.NegativeInfinity;
				ApplyCookPresentation();
			}
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server, Delivery = RpcDelivery.Unreliable)]
		private void PlayWildlifeDamageVfxRpc(Vector3 impactPoint, bool lethal)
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
					InvokePermission = RpcInvokePermission.Server,
					Delivery = RpcDelivery.Unreliable
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(2925143668u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in impactPoint);
				bufferWriter.WriteValueSafe(in lethal, default(FastBufferWriter.ForPrimitives));
				__endSendRpc(ref bufferWriter, 2925143668u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				GameplayVfxRouter.PlayWildlifeDamage(base.transform, impactPoint, lethal);
			}
		}

		[Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Unreliable)]
		private void PlayPigDamageGruntRpc()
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
					Delivery = RpcDelivery.Unreliable
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(2449469209u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
				__endSendRpc(ref bufferWriter, 2449469209u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.PigGrunt, base.transform, UnityEngine.Random.Range(0.88f, 1.02f), 0.92f);
			}
		}

		private void HandleDeadChanged(bool previous, bool current)
		{
			if (current)
			{
				ConfigureCorpsePhysics();
			}
			if (!previous && current)
			{
				GameplayVfxRouter.Play(GameplayVfxEvent.PigDeathBurst, base.transform.position + Vector3.up * 0.25f, Vector3.up);
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.PigDeath, base.transform);
			}
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server, Delivery = RpcDelivery.Unreliable)]
		private void PlayThrownBodyImpactRpc(Vector3 contactPoint, float strength)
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
					InvokePermission = RpcInvokePermission.Server,
					Delivery = RpcDelivery.Unreliable
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(4225469576u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in contactPoint);
				bufferWriter.WriteValueSafe(in strength, default(FastBufferWriter.ForPrimitives));
				__endSendRpc(ref bufferWriter, 4225469576u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				strength = Mathf.Clamp01(strength);
				GameplayEventSfx.PlayWorld(GameplaySfxEvent.BodyImpact, contactPoint, Mathf.Lerp(0.88f, 0.98f, strength), Mathf.Lerp(0.9f, 1.1f, strength));
			}
		}

		void IThrownImpactReceiver.ApplyThrownImpactServer(Vector3 velocityChange, Vector3 contactPoint)
		{
			if (base.IsServer && !(base.Body == null) && !base.IsHeld && !InventoryStowed && !IsBeingShredded)
			{
				if (base.Body.isKinematic)
				{
					BeginDynamicRecoveryServer();
				}
				base.Body.AddForce(velocityChange, ForceMode.VelocityChange);
				serverPauseUntil = Time.unscaledTime + 0.45f;
			}
		}

		internal bool BeginShredderIntakeServer()
		{
			if (!base.IsServer || !base.IsSpawned || base.NetworkObject == null || !base.NetworkObject.IsSpawned || InventoryStowed || base.IsHeld || IsBeingShredded || base.Body == null)
			{
				return false;
			}
			serverHopStartedAt = -1.0;
			networkHopStartedAt.Value = -1.0;
			serverChargeStartedAt = -1.0;
			foodTarget = null;
			isForagingVisit = false;
			approachingScentZone = false;
			mealsThisVisit = 0;
			if (!base.Body.isKinematic)
			{
				base.Body.linearVelocity = Vector3.zero;
				base.Body.angularVelocity = Vector3.zero;
			}
			base.Body.useGravity = false;
			base.Body.isKinematic = true;
			base.Body.detectCollisions = false;
			networkShredderIntake.Value = true;
			return true;
		}

		internal void CompleteShredderDeathServer()
		{
			if (base.IsServer && IsBeingShredded && !networkDead.Value)
			{
				networkHealth.Value = 0;
				networkDeathStartedAt.Value = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
				networkDead.Value = true;
			}
		}

		internal void MoveThroughShredderServer(Vector3 worldPosition, Quaternion worldRotation)
		{
			if (base.IsServer && IsBeingShredded && !(base.Body == null))
			{
				base.transform.SetPositionAndRotation(worldPosition, worldRotation);
				base.Body.position = worldPosition;
				base.Body.rotation = worldRotation;
			}
		}

		private void HandleInventoryStowedChanged(bool _, bool stowed)
		{
			ApplyInventoryStowedPresentation(stowed);
		}

		private void ApplyInventoryStowedPresentation(bool stowed)
		{
			if (stowed)
			{
				if (inventoryStowedPresentationApplied)
				{
					return;
				}
				inventoryStowedColliders = GetComponentsInChildren<Collider>(includeInactive: true);
				inventoryStowedColliderStates = new bool[inventoryStowedColliders.Length];
				for (int i = 0; i < inventoryStowedColliders.Length; i++)
				{
					Collider collider = inventoryStowedColliders[i];
					if (!(collider == null))
					{
						inventoryStowedColliderStates[i] = collider.enabled;
						collider.enabled = false;
					}
				}
				if (base.VisualRoot != null)
				{
					inventoryVisualWasActive = base.VisualRoot.gameObject.activeSelf;
					base.VisualRoot.gameObject.SetActive(value: false);
				}
				inventoryStowedPresentationApplied = true;
				return;
			}
			if (inventoryStowedPresentationApplied)
			{
				for (int j = 0; j < inventoryStowedColliders.Length; j++)
				{
					Collider collider2 = inventoryStowedColliders[j];
					if (collider2 != null)
					{
						collider2.enabled = inventoryStowedColliderStates[j];
					}
				}
				if (base.VisualRoot != null)
				{
					base.VisualRoot.gameObject.SetActive(inventoryVisualWasActive);
				}
				inventoryStowedColliders = Array.Empty<Collider>();
				inventoryStowedColliderStates = Array.Empty<bool>();
				inventoryStowedPresentationApplied = false;
			}
			ReassertCurrentPresentation();
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void BeginChargeServerRpc(RpcParams rpcParams = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(2254057408u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 2254057408u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsHeld && base.HolderClientId == rpcParams.Receive.SenderClientId)
				{
					serverChargeStartedAt = base.NetworkManager.ServerTime.Time;
				}
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void CancelChargeServerRpc(RpcParams rpcParams = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(2092422717u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 2092422717u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsHeld && base.HolderClientId == rpcParams.Receive.SenderClientId)
				{
					serverChargeStartedAt = -1.0;
				}
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestFeedServerRpc(NetworkObjectReference holderReference, NetworkObjectReference foodReference, uint sequence, RpcParams rpcParams = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(3675087638u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in holderReference, default(FastBufferWriter.ForNetworkSerializable));
				bufferWriter.WriteValueSafe(in foodReference, default(FastBufferWriter.ForNetworkSerializable));
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				__endSendRpc(ref bufferWriter, 3675087638u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			bool accepted = false;
			ulong senderClientId = rpcParams.Receive.SenderClientId;
			try
			{
				if (base.IsServer && base.IsSpawned && base.IsWorldPickup && !base.IsHeld && !InventoryStowed && !IsBeingShredded && holderReference.TryGet(out var networkObject) && !(networkObject == null) && networkObject.IsSpawned && networkObject.OwnerClientId == rpcParams.Receive.SenderClientId && networkObject.TryGetComponent<HandheldItemController>(out var component) && component.ValidateWorldItemInteractServer(this, 4f))
				{
					HayPiecePickup hayPiecePickup = ((foodReference.TryGet(out var networkObject2) && networkObject2 != null) ? networkObject2.GetComponent<HayPiecePickup>() : null);
					HaystackDirector haystackDirector = ((hayPiecePickup != null) ? hayPiecePickup.SourceDirector : null);
					if (!(hayPiecePickup == null) && !(haystackDirector == null) && haystackDirector.TryConsumeHeldHayForPigServer(this, hayPiecePickup, rpcParams.Receive.SenderClientId, out var _))
					{
						networkSatiety.Value = Mathf.Max(1, satietyCapacity);
						NeedleRunFunStats.RecordPigFed(rpcParams.Receive.SenderClientId, base.transform.position + Vector3.up * 0.4f);
						haystackDirector.RecordContractPigFedServer(base.NetworkObjectId);
						satiatedAt = Time.unscaledTime;
						PlayPigEatRpc((sequence != 0) ? senderClientId : ulong.MaxValue);
						FinishForagingVisitServer(leaveDome: true);
						BeginGrazingServer(2.2f, keepWalking: true);
						accepted = true;
					}
				}
			}
			finally
			{
				ResolveFeedOwnerRpc(foodReference, sequence, accepted, base.RpcTarget.Single(senderClientId, RpcTargetUse.Temp));
			}
		}

		[Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
		private void ResolveFeedOwnerRpc(NetworkObjectReference food, uint sequence, bool accepted, RpcParams target = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(3168690738u, target, attributeParams, SendTo.SpecifiedInParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in food, default(FastBufferWriter.ForNetworkSerializable));
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				bufferWriter.WriteValueSafe(in accepted, default(FastBufferWriter.ForPrimitives));
				__endSendRpc(ref bufferWriter, 3168690738u, target, attributeParams, SendTo.SpecifiedInParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (!base.IsServer && food.TryGet(out var networkObject) && !(networkObject == null))
				{
					networkObject.GetComponent<HandheldItem>()?.ResolveConsumptionOwner(sequence, accepted);
				}
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void ReleaseChargeServerRpc(Vector3 requestedDirection, RpcParams rpcParams = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(688045398u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in requestedDirection);
				__endSendRpc(ref bufferWriter, 688045398u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (!base.IsHeld || base.HolderClientId != rpcParams.Receive.SenderClientId || !TryResolveHolder(out var holder))
			{
				return;
			}
			PhysicsPlayerController component = holder.GetComponent<PhysicsPlayerController>();
			Vector3 fallback = ((component != null) ? (component.ServerViewRotation * Vector3.forward) : base.transform.forward);
			Vector3 vector = ResolveThrowDirection(requestedDirection, fallback);
			double num = ((serverChargeStartedAt < 0.0) ? base.NetworkManager.ServerTime.Time : serverChargeStartedAt);
			float num2 = Mathf.Clamp01((float)(base.NetworkManager.ServerTime.Time - num) / Mathf.Max(0.1f, fullChargeSeconds));
			serverChargeStartedAt = -1.0;
			float t = num2 * num2 * (3f - 2f * num2);
			float num3 = Mathf.Lerp(minimumThrowImpulse, maximumThrowImpulse, t) * Mathf.Max(1f, throwImpulseScale);
			Collider[] componentsInChildren = holder.GetComponentsInChildren<Collider>(includeInactive: true);
			Collider[] componentsInChildren2 = GetComponentsInChildren<Collider>(includeInactive: true);
			if (!TryResolveHeldThrowPosition(holder, out var position, out var canThrow) || !TryVoluntaryDropServer(holder, base.HoldingHand, out var _))
			{
				return;
			}
			SetServerPose(position, base.transform.rotation, dynamic: false);
			IgnoreHolderCollisions(componentsInChildren2, componentsInChildren);
			if (!canThrow)
			{
				if (base.Body != null)
				{
					base.Body.linearVelocity = Vector3.zero;
					base.Body.angularVelocity = Vector3.zero;
				}
				BeginDynamicRecoveryServer();
				return;
			}
			LastThrowerClientIdServer = rpcParams.Receive.SenderClientId;
			NeedleRunFunStats.RecordThrow(LastThrowerClientIdServer, base.transform.position);
			BeginDynamicRecoveryServer();
			base.Body.maxLinearVelocity = Mathf.Max(base.Body.maxLinearVelocity, 120f);
			base.Body.linearVelocity = Vector3.zero;
			base.Body.angularVelocity = Vector3.zero;
			base.Body.AddForce(vector * num3, ForceMode.Impulse);
			base.Body.AddTorque(Vector3.up * Mathf.Lerp(0.35f, 1.2f, num2), ForceMode.Impulse);
			serverThrownAt = Time.unscaledTime;
			serverThrownBodyImpactArmed = true;
			ApplyThrowDeterrenceServer();
			ThrowReleaseFeedbackRpc(num2);
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
		private void ThrowReleaseFeedbackRpc(float charge01)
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
				FastBufferWriter bufferWriter = __beginSendRpc(3462356578u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in charge01, default(FastBufferWriter.ForPrimitives));
				__endSendRpc(ref bufferWriter, 3462356578u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ChargedThrowAudioPresentation.PlayReleaseWhoosh(base.transform, 0.88f, Mathf.Lerp(0.5f, 0.9f, Mathf.Clamp01(charge01)));
			}
		}

		internal static Vector3 ResolveThrowDirection(Vector3 requested, Vector3 fallback)
		{
			if (!IsFinite(requested) || !(requested.sqrMagnitude > 0.01f))
			{
				return fallback.normalized;
			}
			return requested.normalized;
		}

		private void IgnoreHolderCollisions(Collider[] pigColliders, Collider[] holderColliders)
		{
			RestoreIgnoredThrowCollisions();
			for (int i = 0; i < pigColliders.Length; i++)
			{
				for (int j = 0; j < holderColliders.Length; j++)
				{
					Collider collider = pigColliders[i];
					Collider collider2 = holderColliders[j];
					if (!(collider == null) && !(collider2 == null) && !collider.isTrigger && !collider2.isTrigger)
					{
						Physics.IgnoreCollision(collider, collider2, ignore: true);
						ignoredThrowCollisions.Add((collider, collider2));
					}
				}
			}
			restoreThrowCollisionsAt = Time.unscaledTime + throwerCollisionGraceSeconds;
		}

		private void RestoreIgnoredThrowCollisionsWhenDue()
		{
			if (ignoredThrowCollisions.Count != 0 && !(Time.unscaledTime < restoreThrowCollisionsAt))
			{
				RestoreIgnoredThrowCollisions();
			}
		}

		private void RestoreIgnoredThrowCollisions()
		{
			for (int i = 0; i < ignoredThrowCollisions.Count; i++)
			{
				(Collider, Collider) tuple = ignoredThrowCollisions[i];
				if (tuple.Item1 != null && tuple.Item2 != null)
				{
					Physics.IgnoreCollision(tuple.Item1, tuple.Item2, ignore: false);
				}
			}
			ignoredThrowCollisions.Clear();
		}

		private float ResolveOwnerCharge01()
		{
			if (!(ownerChargeStartedAt < 0f))
			{
				return Mathf.Clamp01((Time.unscaledTime - ownerChargeStartedAt) / Mathf.Max(0.1f, fullChargeSeconds));
			}
			return 0f;
		}

		private float ResolveServerCharge01()
		{
			if (base.IsServer && !(serverChargeStartedAt < 0.0) && !(base.NetworkManager == null))
			{
				return Mathf.Clamp01((float)(base.NetworkManager.ServerTime.Time - serverChargeStartedAt) / Mathf.Max(0.1f, fullChargeSeconds));
			}
			return 0f;
		}

		private static bool IsFinite(Vector3 value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y))
			{
				return float.IsFinite(value.z);
			}
			return false;
		}

		private static bool IsFinite(Quaternion value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z) && float.IsFinite(value.w))
			{
				return value.x * value.x + value.y * value.y + value.z * value.z + value.w * value.w > 0.01f;
			}
			return false;
		}

		bool IThrownDamageReceiver.TryApplyThrownDamageServer(in ThrownDamageHit hit)
		{
			return TryApplyThrownDamageServer(in hit);
		}

		protected override void __initializeVariables()
		{
			if (networkSatiety == null)
			{
				throw new Exception("PigNpcItem.networkSatiety cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkSatiety.Initialize(this);
			__nameNetworkVariable(networkSatiety, "networkSatiety");
			NetworkVariableFields.Add(networkSatiety);
			if (networkHopStartedAt == null)
			{
				throw new Exception("PigNpcItem.networkHopStartedAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkHopStartedAt.Initialize(this);
			__nameNetworkVariable(networkHopStartedAt, "networkHopStartedAt");
			NetworkVariableFields.Add(networkHopStartedAt);
			if (networkHopDuration == null)
			{
				throw new Exception("PigNpcItem.networkHopDuration cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkHopDuration.Initialize(this);
			__nameNetworkVariable(networkHopDuration, "networkHopDuration");
			NetworkVariableFields.Add(networkHopDuration);
			if (networkGrazingStartedAt == null)
			{
				throw new Exception("PigNpcItem.networkGrazingStartedAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkGrazingStartedAt.Initialize(this);
			__nameNetworkVariable(networkGrazingStartedAt, "networkGrazingStartedAt");
			NetworkVariableFields.Add(networkGrazingStartedAt);
			if (networkGrazingDuration == null)
			{
				throw new Exception("PigNpcItem.networkGrazingDuration cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkGrazingDuration.Initialize(this);
			__nameNetworkVariable(networkGrazingDuration, "networkGrazingDuration");
			NetworkVariableFields.Add(networkGrazingDuration);
            chestHayEaten.Initialize(this);
            __nameNetworkVariable(chestHayEaten, nameof(chestHayEaten));
            NetworkVariableFields.Add(chestHayEaten);
			if (networkInventoryStowed == null)
			{
				throw new Exception("PigNpcItem.networkInventoryStowed cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkInventoryStowed.Initialize(this);
			__nameNetworkVariable(networkInventoryStowed, "networkInventoryStowed");
			NetworkVariableFields.Add(networkInventoryStowed);
			if (networkShredderIntake == null)
			{
				throw new Exception("PigNpcItem.networkShredderIntake cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkShredderIntake.Initialize(this);
			__nameNetworkVariable(networkShredderIntake, "networkShredderIntake");
			NetworkVariableFields.Add(networkShredderIntake);
			if (networkLandingSequence == null)
			{
				throw new Exception("PigNpcItem.networkLandingSequence cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkLandingSequence.Initialize(this);
			__nameNetworkVariable(networkLandingSequence, "networkLandingSequence");
			NetworkVariableFields.Add(networkLandingSequence);
			if (networkCooked01 == null)
			{
				throw new Exception("PigNpcItem.networkCooked01 cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkCooked01.Initialize(this);
			__nameNetworkVariable(networkCooked01, "networkCooked01");
			NetworkVariableFields.Add(networkCooked01);
			if (networkHealth == null)
			{
				throw new Exception("PigNpcItem.networkHealth cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkHealth.Initialize(this);
			__nameNetworkVariable(networkHealth, "networkHealth");
			NetworkVariableFields.Add(networkHealth);
			if (networkDead == null)
			{
				throw new Exception("PigNpcItem.networkDead cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkDead.Initialize(this);
			__nameNetworkVariable(networkDead, "networkDead");
			NetworkVariableFields.Add(networkDead);
			if (networkDeathStartedAt == null)
			{
				throw new Exception("PigNpcItem.networkDeathStartedAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkDeathStartedAt.Initialize(this);
			__nameNetworkVariable(networkDeathStartedAt, "networkDeathStartedAt");
			NetworkVariableFields.Add(networkDeathStartedAt);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(2839668474u, __rpc_handler_2839668474, "RequestFeedFromToolServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(573818856u, __rpc_handler_573818856, "PlayPigGruntRpc", RpcInvokePermission.Everyone);
			__registerRpc(3166227206u, __rpc_handler_3166227206, "PlayPigEatRpc", RpcInvokePermission.Everyone);
			__registerRpc(2925143668u, __rpc_handler_2925143668, "PlayWildlifeDamageVfxRpc", RpcInvokePermission.Server);
			__registerRpc(2449469209u, __rpc_handler_2449469209, "PlayPigDamageGruntRpc", RpcInvokePermission.Everyone);
			__registerRpc(4225469576u, __rpc_handler_4225469576, "PlayThrownBodyImpactRpc", RpcInvokePermission.Server);
			__registerRpc(2254057408u, __rpc_handler_2254057408, "BeginChargeServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(2092422717u, __rpc_handler_2092422717, "CancelChargeServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(3675087638u, __rpc_handler_3675087638, "RequestFeedServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(3168690738u, __rpc_handler_3168690738, "ResolveFeedOwnerRpc", RpcInvokePermission.Server);
			__registerRpc(688045398u, __rpc_handler_688045398, "ReleaseChargeServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(3462356578u, __rpc_handler_3462356578, "ThrowReleaseFeedbackRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_2839668474(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				RpcParams ext = rpcParams.Ext;
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PigNpcItem)target).RequestFeedFromToolServerRpc(value, ext);
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_573818856(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PigNpcItem)target).PlayPigGruntRpc();
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3166227206(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ByteUnpacker.ReadValueBitPacked(reader, out ulong value);
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PigNpcItem)target).PlayPigEatRpc(value);
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2925143668(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PigNpcItem)target).PlayWildlifeDamageVfxRpc(value, value2);
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2449469209(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PigNpcItem)target).PlayPigDamageGruntRpc();
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_4225469576(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out float value2, default(FastBufferWriter.ForPrimitives));
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PigNpcItem)target).PlayThrownBodyImpactRpc(value, value2);
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2254057408(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				RpcParams ext = rpcParams.Ext;
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PigNpcItem)target).BeginChargeServerRpc(ext);
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2092422717(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				RpcParams ext = rpcParams.Ext;
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PigNpcItem)target).CancelChargeServerRpc(ext);
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3675087638(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				reader.ReadValueSafe(out NetworkObjectReference value2, default(FastBufferWriter.ForNetworkSerializable));
				ByteUnpacker.ReadValueBitPacked(reader, out uint value3);
				RpcParams ext = rpcParams.Ext;
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PigNpcItem)target).RequestFeedServerRpc(value, value2, value3, ext);
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3168690738(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				ByteUnpacker.ReadValueBitPacked(reader, out uint value2);
				reader.ReadValueSafe(out bool value3, default(FastBufferWriter.ForPrimitives));
				RpcParams ext = rpcParams.Ext;
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PigNpcItem)target).ResolveFeedOwnerRpc(value, value2, value3, ext);
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_688045398(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				RpcParams ext = rpcParams.Ext;
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PigNpcItem)target).ReleaseChargeServerRpc(value, ext);
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3462356578(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out float value, default(FastBufferWriter.ForPrimitives));
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PigNpcItem)target).ThrowReleaseFeedbackRpc(value);
				((PigNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "PigNpcItem";
		}
	}
}
