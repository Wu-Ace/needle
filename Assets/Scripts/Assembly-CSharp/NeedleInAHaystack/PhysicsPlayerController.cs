using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[DefaultExecutionOrder(-500)]
	[RequireComponent(typeof(NetworkObject), typeof(Rigidbody), typeof(CapsuleCollider))]
	public sealed class PhysicsPlayerController : NetworkBehaviour
	{
		private readonly NetworkVariable<bool> networkAdminInvisible = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<bool> networkAdminFlight = new NetworkVariable<bool>(value: false);

		internal const ulong NoViewer = ulong.MaxValue;

		private readonly NetworkVariable<ulong> networkAdminVisibleTo = new NetworkVariable<ulong>(ulong.MaxValue);

		private readonly NetworkVariable<bool> networkAdminGhost = new NetworkVariable<bool>(value: false);

		private bool adminGhostApplied;

		private LayerMask adminGhostPreviousExcludeLayers;

		private int adminGhostPreviousCapsulePriority;

		private readonly Dictionary<Renderer, bool> adminHiddenRenderers = new Dictionary<Renderer, bool>();

		private readonly List<Renderer> adminRendererScan = new List<Renderer>();

		private readonly List<Renderer> adminDetachedRenderers = new List<Renderer>();

		private float nextAdminRendererScan;

		private bool adminFlightApplied;

		private bool adminFlightUsedGravity;

		private readonly NetworkVariable<float> networkCarriedWeight = new NetworkVariable<float>(0f);

		private float nextCarrySampleAt;

		private float carryMovementMultiplier = 1f;

		private HandheldItemController carryItems;

		private bool jetpackJumpWasHeld;

		private double nextJetpackBrakingReport;

		private bool jetpackAirborneEngaged;

		private const float RoyalePoseKeepaliveSeconds = 1f;

		private readonly RoyalePoseBuffer royalePoseBuffer = new RoyalePoseBuffer();

		private bool royalePoseRelay;

		private bool royalePoseApplied;

		private float royalePoseYaw;

		private float royalePosePitch;

		private byte royalePoseTeleports;

		private RoyalePoseSample lastSentRoyalePose;

		private bool hasSentRoyalePose;

		private float lastRoyalePoseSentAt = float.NegativeInfinity;

		private int lastRoyalePoseFrame = -1;

		private NetworkTickSystem royalePoseTickSystem;

		private ulong[] ownerOnlyTarget;

		private bool phoneMenuMovement;

		private bool rescuePoseApplied;

		private bool rescueReturnPending;

		private bool rescuePreviousGravity;

		private bool rescuePreviousCollisions;

		private bool rescuePreviousCapsule;

		private bool rescuePreviousKinematic;

		private int rescueCameraMask;

		private Vector3 rescueCameraPosition;

		private Quaternion rescueCameraRotation;

		private float rescueOrbitYaw;

		private float rescueOrbitPitch;

		private readonly RaycastHit[] rescueCameraHits = new RaycastHit[32];

		private readonly RaycastHit[] respawnGroundHits = new RaycastHit[32];

		internal const int NearbyRecoveryCandidateCount = 64;

		internal const float NearbyRecoverySpacing = 1.2f;

		private const float NearbyRecoveryMaximumDrop = 40f;

		private float impossibleStamina = 1f;

		private float staminaRecoveryDelay;

		private bool staminaExhausted;

		private readonly CrewTextChatRateLimit textChatRate = new CrewTextChatRateLimit();

		private double nextUnstuckAt;

		private static readonly HashSet<PhysicsPlayerController> SpawnedPlayers = new HashSet<PhysicsPlayerController>();

		[Header("References")]
		[SerializeField]
		private Rigidbody body;

		[SerializeField]
		private CapsuleCollider capsule;

		[SerializeField]
		private Transform cameraPivot;

		[SerializeField]
		private Camera viewCamera;

		[SerializeField]
		private AudioListener audioListener;

		[SerializeField]
		private Renderer[] hideForOwner = Array.Empty<Renderer>();

		private bool ownerViewSuppressed;

		private bool ownerBodyRevealedForRagdoll;

		private FirstPersonArmsRig ownerArmsRig;

		private bool ownerRagdollViewmodelLayerWasVisible;

		[Header("Locomotion")]
		[SerializeField]
		[Min(0.1f)]
		private float walkSpeed = 3.6f;

		[SerializeField]
		[Min(0.1f)]
		private float sprintSpeed = 6f;

		[SerializeField]
		[Min(0.1f)]
		private float groundAcceleration = 84f;

		[SerializeField]
		[Min(0.1f)]
		private float groundDeceleration = 120f;

		[SerializeField]
		[Min(0.1f)]
		private float airAcceleration = 30f;

		[SerializeField]
		[Min(0f)]
		private float jumpVelocity = 5.4f;

		[SerializeField]
		[Min(0f)]
		private float jumpBufferSeconds = 0.18f;

		[SerializeField]
		[Min(0f)]
		private float jumpCoyoteSeconds = 0.12f;

		[SerializeField]
		[Min(0f)]
		private float jumpCooldownSeconds = 0.2f;

		[SerializeField]
		[Range(1f, 3f)]
		private float fallGravityMultiplier = 2.2f;

		[SerializeField]
		[Range(0f, 1f)]
		private float airControl = 0.95f;

		[SerializeField]
		[Min(0.01f)]
		private float groundProbeRadius = 0.35f;

		[SerializeField]
		[Min(0.01f)]
		private float groundProbeDistance = 0.2f;

		[SerializeField]
		[Range(0f, 1f)]
		private float minimumGroundNormalDot = 0.58f;

		[SerializeField]
		private LayerMask groundLayers = -1;

		[SerializeField]
		[Min(1f)]
		private float movementInputSharpness = 60f;

		[Header("Crouch")]
		[SerializeField]
		private Key crouchKey = Key.LeftCtrl;

		[SerializeField]
		[Min(0.5f)]
		private float crouchedCapsuleHeight = 1.12f;

		[SerializeField]
		[Min(0.2f)]
		private float crouchedEyeHeight = 1.02f;

		[SerializeField]
		[Min(0.1f)]
		private float crouchTransitionSpeed = 5.6f;

		[SerializeField]
		[Min(1f)]
		private float crouchCameraSharpness = 14f;

		[SerializeField]
		[Range(0.2f, 1f)]
		private float crouchedSpeedMultiplier = 0.58f;

		[Header("Upright force controller")]
		[SerializeField]
		[Min(0f)]
		private float uprightSpring = 70f;

		[SerializeField]
		[Min(0f)]
		private float uprightDamping = 12f;

		[Header("View")]
		[SerializeField]
		[Range(0.01f, 1f)]
		private float mouseSensitivity = 0.085f;

		[SerializeField, Range(45f, 90f)]
        private float maxPitch = 84f; // Preserve the serialized prefab layout.
        private const float MaximumDownPitch = 90f;

        private float MinimumLookPitch => -89.9f;

		[SerializeField]
		[Range(10f, 120f)]
		private float inputSendRate = 60f;

		[SerializeField]
		[Range(0f, 0.15f)]
		private float lookSmoothingTime = 0.025f;

		[Header("Camera Bob")]
		[SerializeField]
		[Range(0.5f, 4f)]
		private float walkBobFrequency = 1.65f;

		[SerializeField]
		[Range(0.5f, 4f)]
		private float sprintBobFrequency = 2.15f;

		[SerializeField]
		[Range(0f, 0.05f)]
		private float walkBobHorizontalAmplitude = 0.009f;

		[SerializeField]
		[Range(0f, 0.08f)]
		private float walkBobVerticalAmplitude = 0.014f;

		[SerializeField]
		[Range(1f, 2f)]
		private float sprintBobAmplitudeMultiplier = 1.25f;

		[SerializeField]
		[Range(0f, 2f)]
		private float walkBobRollDegrees = 0.4f;

		[SerializeField]
		[Min(1f)]
		private float cameraBobSharpness = 14f;

		private readonly RaycastHit[] groundHits = new RaycastHit[12];

		private readonly RaycastHit[] standClearanceHits = new RaycastHit[24];

		private readonly NetworkVariable<bool> networkCrouched = new NetworkVariable<bool>(value: false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

		private readonly NetworkVariable<bool> networkStandBlocked = new NetworkVariable<bool>(value: false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

		private readonly NetworkVariable<bool> networkGrounded = new NetworkVariable<bool>(value: false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

		private readonly NetworkVariable<float> networkYaw = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

		private readonly NetworkVariable<float> networkPitch = new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

		private readonly NetworkVariable<bool> networkExternallyDriven = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<bool> networkCollapsed = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<bool> networkDeveloperSpectator = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<bool> networkBodyKinematic = new NetworkVariable<bool>(value: false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

		private readonly NetworkVariable<Vector2> networkAnimationMove = new NetworkVariable<Vector2>(Vector2.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

		private TwoHandGrabController grabController;

		private HumanCraneController humanCrane;

		private NetworkPlayerSfx playerSfx;

		private Vector2 serverMove;

		private Vector2 serverSmoothedMove;

		private float serverYaw;

		private float serverPitch;

		private bool serverSprint;

		private bool serverCrouch;

		private Vector2 ownerMove;

		private bool ownerSprint;

		private bool ownerCrouchSimulated;

		private Vector3 pendingDrivenForce;

		private Vector3 pendingDrivenVelocity;

		private bool hasPendingDrivenVelocity;

		private Vector3 drivenTargetPosition;

		private Vector3 drivenTargetVelocity;

		private bool hasDrivenTarget;

		private Vector3 ownerWindTargetVelocity;

		private Vector3 ownerWindVelocityBias;

		private float ownerWindCommandExpiresAt = float.NegativeInfinity;

		private Vector3 serverLastSentWindVelocityBias;

		private double serverNextWindDriftCommandAt;

		private bool serverHasSentWindDrift;

		private const float MaximumWindDriftSpeed = 12f;

		private const float WindDriftCommandMaximumTtl = 0.5f;

		private const float WindDriftResponse = 11f;

		private const float WindDriftReleaseResponse = 14f;

		private const double RemoteWindCommandIntervalSeconds = 0.08;

		private const float RemoteWindImmediateChange = 0.18f;

		private readonly Collider[] mirrorPushOverlaps = new Collider[12];

		private Vector3 serverMirrorLastPosition;

		private Vector3 serverMirrorVelocity;

		private bool serverMirrorPushPrimed;

		private int ownerJumpSequence;

		private int consumedJumpSequence;

		private int serverConsumedJumpSequence;

		private float ownerJumpPressedAt = float.NegativeInfinity;

		private float lastGroundedAt = float.NegativeInfinity;

		private float lastJumpAt = float.NegativeInfinity;

		private uint ownerInputSequence;

		private uint lastServerInputSequence;

		private float nextInputSendTime;

		private bool grounded;

		private bool wasGroundedLastStep = true;

		private Vector3 airborneHorizontalVelocity;

		private Vector3 airborneVelocity;

		private float airborneVelocityAt = float.NegativeInfinity;

		private float landingMomentumRestoreUntil = float.NegativeInfinity;

		private const float LandingMomentumRestoreSeconds = 0.25f;

		private bool appliedCollapse;

		private CrewRagdoll ragdoll;

		private bool ragdollActive;

		private bool ragdollSuspendedCapsule;

		private bool tornadoRagdollThirdPersonView;

		private Collider groundedOn;

		private Vector3 previousGroundSupportVelocity;

		private bool menuInputMode;

		private bool filmModeActive;

		private bool filmBackgroundBodyVisible;

		private int[] filmedBodyOriginalLayers;

		private bool transitionInputMode;

		private LocalPauseSettingsService subscribedSettingsService;

		private float runtimeMouseSensitivity;

		private bool runtimeInvertLookY;

		private bool runtimeAutoSprint;

		private float runtimeGamepadLookSensitivity = 1f;

		private bool runtimeInvertGamepadLookY;

		private float ownerTargetYaw;

		private float ownerTargetPitch;

		private float yawSmoothVelocity;

		private float pitchSmoothVelocity;

		private bool ownerWantsCrouch;

		private const float CrouchIntentMinimumInterval = 0.15f;

		private float lastCrouchIntentChangeAt = float.NegativeInfinity;

		private bool ownerStandBlockedVisual;

		private float standingCapsuleHeight;

		private Vector3 standingCapsuleCenter;

		private Vector3 standingCameraLocalPosition;

		private Vector3 restingViewCameraLocalPosition;

		private Vector3 cameraBobOffset;

		private float cameraBobPhase;

		private float cameraBobRoll;

		private Renderer bodyVisual;

		private bool bodyVisualAnimated;

		private Vector3 standingBodyVisualScale;

		private Vector3 standingBodyVisualPosition;

		private float visualCrouchAmount;

		private bool developerSpectatorPresentationApplied;

		private Collider[] developerSpectatorColliders = Array.Empty<Collider>();

		private bool[] developerSpectatorColliderEnabled = Array.Empty<bool>();

		private bool developerSpectatorBodyKinematic;

		private bool developerSpectatorBodyUseGravity;

		private static readonly Collider[] SpawnClearanceOverlaps = new Collider[32];

		private bool cannonRagdollView;

		private const float SelfHeldGroundGraceSeconds = 0.5f;

		private readonly Transform[] recentlyHeldRoots = new Transform[4];

		private readonly float[] recentlyHeldTimes = new float[4];

		public bool IsAdminInvisible
		{
			get
			{
				if (base.IsSpawned)
				{
					return networkAdminInvisible.Value;
				}
				return false;
			}
		}

		public bool IsAdminFlying
		{
			get
			{
				if (base.IsSpawned)
				{
					return networkAdminFlight.Value;
				}
				return false;
			}
		}

		public ulong AdminVisibleTo => networkAdminVisibleTo.Value;

		public bool IsAdminHiddenFromLocalViewer
		{
			get
			{
				if (IsAdminInvisible)
				{
					if (!(base.NetworkManager == null))
					{
						return base.NetworkManager.LocalClientId != networkAdminVisibleTo.Value;
					}
					return true;
				}
				return false;
			}
		}

		public bool CanEnableAdminFlight
		{
			get
			{
				if (base.IsSpawned && !IsDeveloperSpectator && !IsCollapsed && !IsRagdollActive && !IsExternallyDriven && !IsOperatingVehicle && !ClawMachineStation.IsPlayerOperating(this) && (!(grabController != null) || !grabController.IsBeingCarried))
				{
					if (humanCrane != null)
					{
						return !humanCrane.IsMounted;
					}
					return true;
				}
				return false;
			}
		}

		public bool IsAdminGhost
		{
			get
			{
				if (base.IsSpawned)
				{
					return networkAdminGhost.Value;
				}
				return false;
			}
		}

		public bool CanEnableAdminGhost => AdminGhostPolicy.CanEnable(IsAdminFlying, CanEnableAdminFlight);

		public float CarriedWeight => networkCarriedWeight.Value;

		public bool IsOverweight => CarriedWeight > CarryCapacity + 0.05f;

		public float CarryCapacity => BackpackUpgradeBalance.Capacity(HaystackDirector.ActiveLocalDirector?.BackpackUpgradeLevelFor(base.OwnerClientId) ?? 0) * (HaystackDirector.ActiveLocalDirector?.NeedlePerkMultiplier(1) ?? 1f);

		public bool JetpackThrustingOwner { get; private set; }

		internal bool UsesRoyalePoseRelay => royalePoseRelay;

		private ClientRpcParams OwnerOnlyRpcParams
		{
			get
			{
				if (ownerOnlyTarget == null || ownerOnlyTarget[0] != base.OwnerClientId)
				{
					ownerOnlyTarget = new ulong[1] { base.OwnerClientId };
				}
				return new ClientRpcParams
				{
					Send = new ClientRpcSendParams
					{
						TargetClientIds = ownerOnlyTarget
					}
				};
			}
		}

		private float ObservedViewYaw
		{
			get
			{
				if (!royalePoseRelay || !royalePoseApplied)
				{
					return networkYaw.Value;
				}
				return royalePoseYaw;
			}
		}

		private float ObservedViewPitch
		{
			get
			{
				if (!royalePoseRelay || !royalePoseApplied)
				{
					return networkPitch.Value;
				}
				return royalePosePitch;
			}
		}

		private bool AcceptMovementInput
		{
			get
			{
				if (AcceptGameplayInput || (AcceptPhoneMenuMovement && !RecoveryMeteorLasso.BlocksInput(this)))
				{
					return !HaystackDirector.IsSeatedOnBench(this);
				}
				return false;
			}
		}

		private bool AcceptPhoneMenuMovement
		{
			get
			{
				if (phoneMenuMovement && base.IsOwner && menuInputMode && !filmModeActive && !transitionInputMode && !NeedleVictoryCinematic.BlocksGameplay)
				{
					HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
					if ((object)activeLocalDirector == null || !activeLocalDirector.IsPileResetting)
					{
						HaystackDirector activeLocalDirector2 = HaystackDirector.ActiveLocalDirector;
						if (((object)activeLocalDirector2 == null || !activeLocalDirector2.RequiresSaveRecovery) && !IsDeveloperSpectator && !IsCollapsed && !IsOnRescueRope && !ClawMachineStation.IsPlayerOperating(this))
						{
							return !TextEntryFocused();
						}
					}
				}
				return false;
			}
		}

		public bool IsOnRescueRope
		{
			get
			{
				if (base.IsSpawned)
				{
					return HaystackDirector.ActiveLocalDirector?.IsRescueBoarded(base.OwnerClientId) ?? false;
				}
				return false;
			}
		}

		public float SprintStamina => impossibleStamina;

		public bool UsesSprintStamina
		{
			get
			{
				if (base.IsOwner && !IsDeveloperSpectator && !IsAdminFlying)
				{
					return HaystackDirector.ForClient(base.OwnerClientId, server: true)?.IsImpossible ?? false;
				}
				return false;
			}
		}

		public bool CanRequestUnstuck
		{
			get
			{
				if (base.IsSpawned && !IsCollapsed && !IsDeveloperSpectator && !NeedleVictoryCinematic.BlocksGameplay)
				{
					if (!(HaystackDirector.ActiveLocalDirector == null))
					{
						return (int)HaystackDirector.ActiveLocalDirector.Rescue.Phase < 5;
					}
					return true;
				}
				return false;
			}
		}

		private float MobilitySpeedMultiplier => PlayerMobilityUpgradeBalance.Movement(HaystackDirector.ForClient(base.OwnerClientId, base.IsServer)?.MovementUpgradeLevelFor(base.OwnerClientId) ?? 0) * (HaystackDirector.ForClient(base.OwnerClientId, base.IsServer)?.PrizeMoveSpeedMultiplier ?? 1f) * (HaystackDirector.ForClient(base.OwnerClientId, base.IsServer)?.StreamerSpeedMultiplier ?? 1f) * (HaystackDirector.ForClient(base.OwnerClientId, base.IsServer)?.NeedlePerkMovementMultiplier ?? 1f) * SoulOrbPolicy.Movement(HaystackDirector.ForClient(base.OwnerClientId, base.IsServer), this);

		private bool DrivingToy => RecoveryViewerGiftActor.DrivenRover && RecoveryViewerGiftActor.DrivenRover.SeatFor(this);
        internal bool ToyBoost => DrivingToy && ownerSprint && Mathf.Abs(ownerMove.y) > .05f;
        private float EffectiveWalkSpeed => (DrivingToy ? 2.1f : walkSpeed * 2f) * MobilitySpeedMultiplier;

		private float EffectiveSprintSpeed => (DrivingToy ? 12f : sprintSpeed * 2f) * MobilitySpeedMultiplier;

		private float EffectiveJumpVelocity => jumpVelocity * PlayerMobilityUpgradeBalance.JumpVelocity(HaystackDirector.ForClient(base.OwnerClientId, base.IsServer)?.JumpUpgradeLevelFor(base.OwnerClientId) ?? 0) * (HaystackDirector.ForClient(base.OwnerClientId, base.IsServer)?.NeedlePerkJumpVelocityMultiplier ?? 1f) * (HaystackDirector.ForClient(base.OwnerClientId, base.IsServer)?.StreamerJumpMultiplier ?? 1f) * SoulOrbPolicy.Jump(HaystackDirector.ForClient(base.OwnerClientId, base.IsServer), this);

		public Rigidbody Body => body;

		public Camera ViewCamera => viewCamera;

		public Transform CameraPivot => cameraPivot;

		public float OwnerYaw { get; private set; }

		public float OwnerPitch { get; private set; }

		public bool IsGrounded
		{
			get
			{
				if (base.IsSpawned && !base.IsOwner)
				{
					return networkGrounded.Value;
				}
				return grounded;
			}
		}

		
        public Collider GroundedOn => groundedOn;

		public bool IsCrouched => networkCrouched.Value;

		public float VisualCrouch01 => Mathf.Clamp01(visualCrouchAmount);

		public Key CrouchBinding => crouchKey;

		public bool AcceptGameplayInput
		{
			get
			{
				if (AcceptMachineInput && !IsOnRescueRope && !ClawMachineStation.IsPlayerOperating(this))
				{
					return !HaystackDirector.IsOperatingCrane(this);
				}
				return false;
			}
		}

		public bool AcceptMachineInput
		{
			get
			{
				if (base.IsOwner && !menuInputMode && !transitionInputMode && !NeedleVictoryCinematic.BlocksGameplay && !RecoveryMeteorLasso.BlocksInput(this))
				{
					HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
					if ((object)activeLocalDirector == null || !activeLocalDirector.IsPileResetting)
					{
						HaystackDirector activeLocalDirector2 = HaystackDirector.ActiveLocalDirector;
						if (((object)activeLocalDirector2 == null || !activeLocalDirector2.RequiresSaveRecovery) && !IsDeveloperSpectator && !IsCollapsed)
						{
							return Cursor.lockState == CursorLockMode.Locked;
						}
					}
				}
				return false;
			}
		}

		public bool IsDeveloperSpectator
		{
			get
			{
				if (base.IsSpawned)
				{
					return networkDeveloperSpectator.Value;
				}
				return false;
			}
		}

		public bool IsOperatingVehicle => VehicleCrane.IsPlayerOperating(this);

		public Vector3 ServerEyePosition => body.position + Vector3.up * GetServerEyeHeight();

		public Quaternion ServerViewRotation => Quaternion.Euler(serverPitch, serverYaw, 0f);

		public float ReplicatedViewPitch
		{
			get
			{
				if (!base.IsOwner)
				{
					if (!base.IsSpawned)
					{
						return 0f;
					}
					return ObservedViewPitch;
				}
				return OwnerPitch;
			}
		}

		public float ReplicatedViewYaw
		{
			get
			{
				if (!base.IsOwner)
				{
					if (!base.IsSpawned)
					{
						return 0f;
					}
					return ObservedViewYaw;
				}
				return OwnerYaw;
			}
		}

		public bool IsExternallyDriven
		{
			get
			{
				if (base.IsSpawned)
				{
					return networkExternallyDriven.Value;
				}
				return false;
			}
		}

		public Vector2 ReplicatedAnimationMove
		{
			get
			{
				if (!base.IsOwner)
				{
					if (!base.IsSpawned)
					{
						return Vector2.zero;
					}
					return networkAnimationMove.Value;
				}
				return ComputeAnimationMove();
			}
		}

		public bool IsBodyHeldKinematic
		{
			get
			{
				if (!base.IsOwner)
				{
					if (base.IsSpawned)
					{
						return networkBodyKinematic.Value;
					}
					return false;
				}
				if (body != null)
				{
					return body.isKinematic;
				}
				return false;
			}
		}

		public Vector3 ServerObservedVelocity
		{
			get
			{
				if (!base.IsOwner)
				{
					return serverMirrorVelocity;
				}
				if (!(body != null))
				{
					return Vector3.zero;
				}
				return body.linearVelocity;
			}
		}

		private bool OwnerVisualCrouch
		{
			get
			{
				if (!ownerWantsCrouch && !ownerStandBlockedVisual)
				{
					if (base.IsSpawned)
					{
						return networkStandBlocked.Value;
					}
					return false;
				}
				return true;
			}
		}

		public bool IsCollapsed
		{
			get
			{
				if (base.IsSpawned)
				{
					return networkCollapsed.Value;
				}
				return false;
			}
		}

		public bool IsRagdollActive => ragdollActive;
        internal bool TornadoCaptured => tornadoRagdollThirdPersonView;

		public bool UseThirdPersonTornadoRagdollView
		{
			get
			{
				if (ragdollActive)
				{
					return cannonRagdollView;
				}
				return false;
			}
		}

		internal bool FilmBackgroundBodyVisible => filmBackgroundBodyVisible;

		public static event Action<PhysicsPlayerController> Spawned;

		public static event Action<PhysicsPlayerController> Despawned;

		private void InitializeAdminPlayerControls()
		{
			NetworkVariable<bool> networkVariable = networkAdminInvisible;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(AdminInvisibleChanged));
			NetworkVariable<ulong> networkVariable2 = networkAdminVisibleTo;
			networkVariable2.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Combine(networkVariable2.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(AdminViewerChanged));
			NetworkVariable<bool> networkVariable3 = networkAdminFlight;
			networkVariable3.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable3.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(AdminFlightChanged));
			NetworkVariable<bool> networkVariable4 = networkAdminGhost;
			networkVariable4.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable4.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(AdminGhostChanged));
			ApplyAdminVisibility(IsAdminHiddenFromLocalViewer || IsDeveloperSpectator);
			ApplyAdminFlight(IsAdminFlying && !IsDeveloperSpectator);
			ApplyAdminGhost(IsAdminGhost);
		}

		public bool SetAdminPlayerControlServer(bool flight, bool active)
		{
			if (!base.IsServer || !base.IsSpawned || !DeveloperAccessPolicy.IsAuthorizedNetworkClient(base.NetworkManager, base.OwnerClientId))
			{
				return false;
			}
			if (flight)
			{
				if (active && !CanEnableAdminFlight)
				{
					return false;
				}
				networkAdminFlight.Value = active;
			}
			else
			{
				networkAdminInvisible.Value = active;
			}
			return true;
		}

		public bool SetAdminGhostServer(bool active)
		{
			if (!base.IsServer || !base.IsSpawned || !DeveloperAccessPolicy.IsAuthorizedNetworkClient(base.NetworkManager, base.OwnerClientId))
			{
				return false;
			}
			if (!active)
			{
				EndAdminGhostServer(moveClearOfGeometry: true);
				return true;
			}
			if (!AdminGhostPolicy.CanEnable(networkAdminFlight.Value, CanEnableAdminFlight))
			{
				return false;
			}
			networkAdminGhost.Value = true;
			return true;
		}

		private void EndAdminGhostServer(bool moveClearOfGeometry)
		{
			if (base.IsServer && networkAdminGhost.Value)
			{
				if (moveClearOfGeometry)
				{
					MoveClearAfterAdminGhostServer();
				}
				networkAdminGhost.Value = false;
			}
		}

		private void MoveClearAfterAdminGhostServer()
		{
			if (!base.IsServer || body == null)
			{
				return;
			}
			Vector3 position = body.position;
			if (!IsFinite(position.x) || !IsFinite(position.y) || !IsFinite(position.z))
			{
				return;
			}
			HaystackDirector.TryFindActiveForScene(base.gameObject.scene, out var director);
			bool flag = IsInsideHayServer(director, position);
			bool flag2 = TryGetAdminGhostTerrainSurface(position, out var surface) && position.y < surface - 0.1f;
			if (!flag && !flag2 && !IsAdminGhostStandingBlockedServer(position))
			{
				return;
			}
			Vector3 near = ((flag && director != null) ? director.NearestPointOutsideHayFootprints(position, 1f) : position);
			float probeTop = Mathf.Max(position.y, flag2 ? surface : position.y) + 3f;
			if (!TryFindNearbyRecoveryPositionServer(near, probeTop, flag, out var clear))
			{
				if (!TryResolveSafeRespawnPose(out var pose))
				{
					Debug.LogWarning($"[Admin] Player {base.OwnerClientId} left ghost mode inside geometry at {position} and no clear spot was found.");
					return;
				}
				clear = pose.position;
			}
			Debug.Log($"[Admin] Player {base.OwnerClientId} left ghost mode inside geometry at {position}; moved to {clear}.");
			ServerCommandTeleport(clear, ReplicatedViewYaw);
			GetComponent<PlayerVitals>()?.NotifyTeleportedServer();
		}

		private float nextHayEscapeCheck;
        internal void EscapeSolidHayServer(HaystackDirector hay)
        {
            if (!IsServer || !body || networkAdminGhost.Value || IsOnRescueRope || Time.time < nextHayEscapeCheck) return;
            nextHayEscapeCheck = Time.time + .1f;
            Vector3 feet = body.position;
            float surface = hay.GiftHaySurfaceY(feet);
            if (surface < feet.y + .45f || !IsInsideHayServer(hay, feet)) return;
            float radius = capsule ? capsule.radius : .42f;
            Vector3 clear = feet;
            for (int i = 0; i < 8; i++) {
                float angle = i * Mathf.PI / 4f;
                Vector3 edge = feet + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;
                surface = Mathf.Max(surface, hay.GiftHaySurfaceY(edge));
            }
            clear.y = surface + .2f;
            if (IsAdminGhostStandingBlockedServer(clear) &&
                !TryFindNearbyRecoveryPositionServer(clear, clear.y + 2f, false, out clear)) return;
            ServerCommandTeleport(clear, ReplicatedViewYaw);
            ServerCommandImpulse(Vector3.up * 3f);
            nextHayEscapeCheck = Time.time + .35f;
        }

        private bool IsAdminGhostStandingBlockedServer(Vector3 feet)
		{
			float num = ((capsule != null) ? capsule.radius : 0.42f);
			float num2 = Mathf.Max(standingCapsuleHeight, num * 2f + 0.1f);
			int num3 = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * (num + 0.06f), feet + Vector3.up * (num2 - num - 0.02f), num * 0.95f, SpawnClearanceOverlaps, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
			if (num3 == SpawnClearanceOverlaps.Length)
			{
				return true;
			}
			for (int i = 0; i < num3; i++)
			{
				Collider collider = SpawnClearanceOverlaps[i];
				if (!(collider == null) && !collider.transform.IsChildOf(base.transform) && !(collider.gameObject.scene != base.gameObject.scene))
				{
					Rigidbody attachedRigidbody = collider.attachedRigidbody;
					if (!(attachedRigidbody != null) || attachedRigidbody.isKinematic)
					{
						return true;
					}
				}
			}
			return false;
		}

		private bool TryGetAdminGhostTerrainSurface(Vector3 point, out float surface)
		{
			surface = 0f;
			Terrain[] activeTerrains = Terrain.activeTerrains;
			foreach (Terrain terrain in activeTerrains)
			{
				if (!(terrain == null) && !(terrain.terrainData == null) && !(terrain.gameObject.scene != base.gameObject.scene))
				{
					Vector3 position = terrain.transform.position;
					Vector3 size = terrain.terrainData.size;
					if (!(point.x < position.x) && !(point.z < position.z) && !(point.x > position.x + size.x) && !(point.z > position.z + size.z))
					{
						surface = position.y + terrain.SampleHeight(point);
						return true;
					}
				}
			}
			return false;
		}

		public bool SetAdminVisibilityServer(bool invisible, ulong viewer)
		{
			if (!base.IsServer || !base.IsSpawned || !DeveloperAccessPolicy.IsAuthorizedNetworkClient(base.NetworkManager, base.OwnerClientId))
			{
				return false;
			}
			if (invisible && viewer != ulong.MaxValue && (viewer == base.OwnerClientId || !base.NetworkManager.ConnectedClients.ContainsKey(viewer)))
			{
				return false;
			}
			networkAdminVisibleTo.Value = (invisible ? viewer : ulong.MaxValue);
			networkAdminInvisible.Value = invisible;
			return true;
		}

		private void ResetAdminPlayerControlsServer()
		{
			if (base.IsServer)
			{
				EndAdminGhostServer(moveClearOfGeometry: true);
				networkAdminFlight.Value = false;
				networkAdminInvisible.Value = false;
				networkAdminVisibleTo.Value = ulong.MaxValue;
			}
		}

		private void AdminInvisibleChanged(bool previous, bool current)
		{
			ApplyAdminVisibility(IsAdminHiddenFromLocalViewer || IsDeveloperSpectator);
		}

		private void AdminViewerChanged(ulong previous, ulong current)
		{
			ApplyAdminVisibility(IsAdminHiddenFromLocalViewer || IsDeveloperSpectator);
		}

		private void AdminFlightChanged(bool previous, bool current)
		{
			if (base.IsServer && !AdminGhostPolicy.Survives(networkAdminGhost.Value, current))
			{
				EndAdminGhostServer(moveClearOfGeometry: true);
			}
			if (previous != current && base.IsServer)
			{
				GetComponent<PlayerVitals>()?.NotifyTeleportedServer();
			}
			ApplyAdminFlight(current && !IsDeveloperSpectator);
		}

		private void AdminGhostChanged(bool previous, bool current)
		{
			ApplyAdminGhost(current);
		}

		private void ApplyAdminGhost(bool active)
		{
			if (body == null || adminGhostApplied == active)
			{
				return;
			}
			if (active)
			{
				adminGhostPreviousExcludeLayers = body.excludeLayers;
				body.excludeLayers = -1;
				if (capsule != null)
				{
					adminGhostPreviousCapsulePriority = capsule.layerOverridePriority;
					capsule.layerOverridePriority = int.MaxValue;
				}
			}
			else
			{
				body.excludeLayers = adminGhostPreviousExcludeLayers;
				if (capsule != null)
				{
					capsule.layerOverridePriority = adminGhostPreviousCapsulePriority;
				}
			}
			adminGhostApplied = active;
		}

		private void ApplyAdminVisibility(bool hidden)
		{
			if (!hidden)
			{
				if (adminHiddenRenderers.Count == 0)
				{
					return;
				}
				foreach (KeyValuePair<Renderer, bool> adminHiddenRenderer in adminHiddenRenderers)
				{
					if (adminHiddenRenderer.Key != null)
					{
						adminHiddenRenderer.Key.forceRenderingOff = adminHiddenRenderer.Value;
					}
				}
				adminHiddenRenderers.Clear();
				nextAdminRendererScan = 0f;
				return;
			}
			if (Time.unscaledTime >= nextAdminRendererScan)
			{
				nextAdminRendererScan = Time.unscaledTime + 0.1f;
				GetComponentsInChildren(includeInactive: true, adminRendererScan);
				foreach (Renderer item in adminRendererScan)
				{
					if (item != null && !adminHiddenRenderers.ContainsKey(item))
					{
						adminHiddenRenderers.Add(item, item.forceRenderingOff);
					}
				}
			}
			adminDetachedRenderers.Clear();
			foreach (KeyValuePair<Renderer, bool> adminHiddenRenderer2 in adminHiddenRenderers)
			{
				if (adminHiddenRenderer2.Key == null || !adminHiddenRenderer2.Key.transform.IsChildOf(base.transform))
				{
					if (adminHiddenRenderer2.Key != null)
					{
						adminHiddenRenderer2.Key.forceRenderingOff = adminHiddenRenderer2.Value;
					}
					adminDetachedRenderers.Add(adminHiddenRenderer2.Key);
				}
				else
				{
					adminHiddenRenderer2.Key.forceRenderingOff = true;
				}
			}
			foreach (Renderer adminDetachedRenderer in adminDetachedRenderers)
			{
				adminHiddenRenderers.Remove(adminDetachedRenderer);
			}
		}

		private void ApplyAdminFlight(bool active)
		{
			if (base.IsOwner && !(body == null) && adminFlightApplied != active)
			{
				if (active)
				{
					adminFlightUsedGravity = body.useGravity;
					body.useGravity = false;
					ClearLocalWindDrift();
					pendingDrivenForce = Vector3.zero;
					hasPendingDrivenVelocity = (hasDrivenTarget = false);
				}
				else
				{
					body.useGravity = adminFlightUsedGravity;
				}
				if (!body.isKinematic)
				{
					Rigidbody rigidbody = body;
					Vector3 linearVelocity = (body.angularVelocity = Vector3.zero);
					rigidbody.linearVelocity = linearVelocity;
				}
				consumedJumpSequence = ownerJumpSequence;
				ownerJumpPressedAt = float.NegativeInfinity;
				adminFlightApplied = active;
			}
		}

		private bool TickAdminFlight()
		{
			if (!IsAdminFlying)
			{
				if (base.IsServer && base.IsSpawned && networkAdminGhost.Value)
				{
					EndAdminGhostServer(moveClearOfGeometry: true);
				}
				return false;
			}
			if (base.IsServer && !CanEnableAdminFlight)
			{
				networkAdminFlight.Value = false;
				return false;
			}
			if (!base.IsOwner)
			{
				return true;
			}
			if (!CanEnableAdminFlight || body.isKinematic)
			{
				return true;
			}
			bool flag = AcceptGameplayInput && !DevAdminPanel.IsLocalOpen;
			Keyboard current = Keyboard.current;
			float vertical = (flag ? ((IsActionPressed(GameBindingAction.Jump, current?.spaceKey) ? 1f : 0f) - (IsCrouchPressed(current) ? 1f : 0f)) : 0f);
			Vector2 move = (flag ? ownerMove : Vector2.zero);
			Quaternion look = Quaternion.Euler(OwnerPitch, OwnerYaw, 0f);
			body.useGravity = false;
			body.linearVelocity = AdminFlightVelocity(move, vertical, look, flag && ownerSprint);
			body.angularVelocity = Vector3.zero;
			body.MoveRotation(Quaternion.Euler(0f, OwnerYaw, 0f));
			ownerCrouchSimulated = !CanUseCapsuleHeight(standingCapsuleHeight);
			ApplyCrouch();
			grounded = (wasGroundedLastStep = false);
			lastGroundedAt = float.NegativeInfinity;
			serverSmoothedMove = Vector2.zero;
			PublishGroundedState();
			PublishViewState();
			return true;
		}

		internal static Vector3 AdminFlightVelocity(Vector2 move, float vertical, Quaternion look, bool fast)
		{
			return Vector3.ClampMagnitude(look * new Vector3(move.x, 0f, move.y) + Vector3.up * vertical, 1f) * (fast ? 20f : 10f);
		}

		private void DisposeAdminPlayerControls()
		{
			NetworkVariable<bool> networkVariable = networkAdminInvisible;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(AdminInvisibleChanged));
			NetworkVariable<ulong> networkVariable2 = networkAdminVisibleTo;
			networkVariable2.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Remove(networkVariable2.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(AdminViewerChanged));
			NetworkVariable<bool> networkVariable3 = networkAdminFlight;
			networkVariable3.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable3.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(AdminFlightChanged));
			NetworkVariable<bool> networkVariable4 = networkAdminGhost;
			networkVariable4.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable4.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(AdminGhostChanged));
			ApplyAdminFlight(active: false);
			ApplyAdminGhost(active: false);
			ApplyAdminVisibility(hidden: false);
			adminRendererScan.Clear();
		}

		private void TickCarryLoad()
		{
			HaystackDirector haystackDirector = HaystackDirector.ForClient(base.OwnerClientId, base.IsServer);
			if (base.IsServer && Time.unscaledTime >= nextCarrySampleAt)
			{
				nextCarrySampleAt = Time.unscaledTime + 0.1f;
				if (carryItems == null)
				{
					carryItems = GetComponent<HandheldItemController>();
				}
				HandheldItem handheldItem = ((carryItems != null) ? carryItems.GetHeldItem(HandSide.Left) : null);
				HandheldItem handheldItem2 = ((carryItems != null) ? carryItems.GetHeldItem(HandSide.Right) : null);
				SearchPileMode mode = ((haystackDirector != null) ? haystackDirector.PileMode : SearchPileMode.NeedleInHay);
				float num = ((haystackDirector != null) ? haystackDirector.InventoryContentsWeight(base.OwnerClientId) : 0f);
				num += HeldContentsWeight(handheldItem, mode);
				if (handheldItem2 != handheldItem)
				{
					num += HeldContentsWeight(handheldItem2, mode);
				}
				if (grabController != null)
				{
					num += grabController.GetGrippedMaterialWeightServer(mode, handheldItem, handheldItem2);
				}
				if (haystackDirector != null)
				{
					num += haystackDirector.WheelbarrowLoadServer(this);
				}
				if (Mathf.Abs(num - networkCarriedWeight.Value) > 0.0001f)
				{
					networkCarriedWeight.Value = num;
				}
			}
			float target = BackpackUpgradeBalance.MovementMultiplierAt(CarriedWeight, BackpackUpgradeBalance.Capacity(haystackDirector?.BackpackUpgradeLevelFor(base.OwnerClientId) ?? 0) * (haystackDirector?.NeedlePerkMultiplier(1) ?? 1f));
			carryMovementMultiplier = Mathf.MoveTowards(carryMovementMultiplier, target, Time.fixedDeltaTime * 2f);
		}

		internal static float HeldContentsWeight(HandheldItem item, SearchPileMode mode)
		{
			if (item is HayPiecePickup hayPiecePickup)
			{
				if (!hayPiecePickup.IsNeedle)
				{
					return BackpackUpgradeBalance.ContentsWeight(mode, hayPiecePickup.BundlePieceCount);
				}
				if (mode != SearchPileMode.GooseInDucks)
				{
					return 0.01f;
				}
				return 0.6f;
			}
			if (item is HayBucket hayBucket)
			{
				return CrewToolUpgradeBalance.CargoWeight(mode, HayTool.Bucket, hayBucket.ContainedHayPieces, HaystackDirector.ForWorldComponent(hayBucket, server: true)?.ToolUpgradeLevel(HayTool.Bucket) ?? 0);
			}
			if (item is HayInventoryWorldItem { Tool: var tool } hayInventoryWorldItem && (tool == HayTool.Pitchfork || tool == HayTool.Shovel || tool == HayTool.Vacuum))
			{
				return BackpackUpgradeBalance.ContentsWeight(mode, hayInventoryWorldItem.StoredHay);
			}
			return 0f;
		}

		private void TickJetpackOwner(bool suppressed)
		{
			HaystackDirector haystackDirector = HaystackDirector.ForClient(base.OwnerClientId, base.IsServer);
			bool held = IsActionPressed(GameBindingAction.Jump, Keyboard.current?.spaceKey);
			jetpackAirborneEngaged = JetpackPolicy.AirborneTrigger(jetpackAirborneEngaged, held, jetpackJumpWasHeld, grounded, suppressed || !AcceptGameplayInput);
			jetpackJumpWasHeld = held;
			bool flag = !suppressed && AcceptGameplayInput && !grounded && !IsCollapsed && !IsAdminFlying && haystackDirector != null && haystackDirector.TryGetJetpackFuel(base.OwnerClientId, out var fuel, out var _) && fuel > 0 && jetpackAirborneEngaged;
			if (flag != JetpackThrustingOwner)
			{
				JetpackThrustingOwner = flag;
				haystackDirector?.SetJetpackThrustOwner(flag);
			}
			if (flag)
			{
				body.AddForce(Vector3.up * JetpackPolicy.VelocityGain(body.linearVelocity.y, Time.fixedDeltaTime), ForceMode.VelocityChange);
				if (Time.fixedTimeAsDouble >= nextJetpackBrakingReport)
				{
					nextJetpackBrakingReport = Time.fixedTimeAsDouble + 0.1;
					GetComponent<PlayerVitals>()?.ReportJetpackBrakingOwner(body.position.y, body.linearVelocity.y);
				}
			}
		}

		private void ApplyLaserLook(Vector2 input, float deltaTime)
		{
			Vector2 vector = LaserPolicy.RestrictLook(input, deltaTime);
			float num = (OwnerYaw = Mathf.Repeat(OwnerYaw + vector.x, 360f));
			ownerTargetYaw = num;
			num = (OwnerPitch = Mathf.Clamp(OwnerPitch + vector.y, MinimumLookPitch, MaximumDownPitch));
			ownerTargetPitch = num;
			yawSmoothVelocity = (pitchSmoothVelocity = 0f);
		}

		private void ConfigureNetworkDiet()
		{
			if (TryGetComponent<NetworkTransform>(out var component))
			{
				component.SyncRotAngleX = false;
				component.SyncRotAngleY = false;
				component.SyncRotAngleZ = false;
			}
		}

		private void BeginRoyalePoseRelay()
		{
			royalePoseRelay = RoyaleNetworkDiet.Active && RoyaleNetworkDiet.PoseRelayEnabled;
			if (!royalePoseRelay)
			{
				return;
			}
			if (TryGetComponent<NetworkTransform>(out var component))
			{
				component.SyncPositionX = false;
				component.SyncPositionY = false;
				component.SyncPositionZ = false;
				if (!base.IsOwner)
				{
					component.enabled = false;
				}
			}
			royalePoseBuffer.Clear();
			royalePoseApplied = false;
			hasSentRoyalePose = false;
			if (base.IsServer)
			{
				RoyalePoseRelay.RegisterServer(this);
			}
			else
			{
				RoyalePoseRelay.RegisterClient(base.NetworkManager);
			}
			if (base.IsOwner && base.NetworkManager != null && base.NetworkManager.NetworkTickSystem != null)
			{
				royalePoseTickSystem = base.NetworkManager.NetworkTickSystem;
				royalePoseTickSystem.Tick += PublishRoyalePose;
			}
		}

		private void EndRoyalePoseRelay()
		{
			if (royalePoseRelay)
			{
				if (royalePoseTickSystem != null)
				{
					royalePoseTickSystem.Tick -= PublishRoyalePose;
				}
				royalePoseTickSystem = null;
				if (base.IsServer)
				{
					RoyalePoseRelay.UnregisterServer(this);
				}
				if (TryGetComponent<NetworkTransform>(out var component))
				{
					component.SyncPositionX = true;
					component.SyncPositionY = true;
					component.SyncPositionZ = true;
					component.enabled = true;
				}
				royalePoseBuffer.Clear();
				royalePoseRelay = false;
				royalePoseApplied = false;
			}
		}

		private void PublishRoyalePose()
		{
			if (!royalePoseRelay || !base.IsSpawned || !base.IsOwner || Time.frameCount == lastRoyalePoseFrame)
			{
				return;
			}
			lastRoyalePoseFrame = Time.frameCount;
			RoyalePoseSample sample = new RoyalePoseSample
			{
				Time = base.NetworkManager.ServerTime.Time,
				Position = base.transform.position,
				Yaw = OwnerYaw,
				Pitch = OwnerPitch,
				Teleports = royalePoseTeleports
			};
			if (!hasSentRoyalePose || sample.Teleports != lastSentRoyalePose.Teleports || (sample.Position - lastSentRoyalePose.Position).sqrMagnitude > 1.0000001E-06f || Mathf.Abs(Mathf.DeltaAngle(sample.Yaw, lastSentRoyalePose.Yaw)) > 0.05f || Mathf.Abs(sample.Pitch - lastSentRoyalePose.Pitch) > 0.1f || !(Time.unscaledTime - lastRoyalePoseSentAt < 1f))
			{
				hasSentRoyalePose = true;
				lastSentRoyalePose = sample;
				lastRoyalePoseSentAt = Time.unscaledTime;
				if (base.IsServer)
				{
					RoyalePoseRelay.SubmitServer(this, in sample);
				}
				else
				{
					SubmitRoyalePoseRpc(sample.Time, sample.Position, RoyalePoseRelay.EncodeYaw(sample.Yaw), RoyalePoseRelay.EncodePitch(sample.Pitch), sample.Teleports);
				}
			}
		}

		[Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Owner)]
		private void SubmitRoyalePoseRpc(double time, Vector3 position, ushort yaw, short pitch, byte teleports, RpcParams rpcParams = default(RpcParams))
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
					Delivery = RpcDelivery.Unreliable,
					InvokePermission = RpcInvokePermission.Owner
				};
				FastBufferWriter bufferWriter = __beginSendRpc(837730272u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in time, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in position);
				BytePacker.WriteValueBitPacked(bufferWriter, yaw);
				BytePacker.WriteValueBitPacked(bufferWriter, pitch);
				bufferWriter.WriteValueSafe(in teleports, default(FastBufferWriter.ForPrimitives));
				__endSendRpc(ref bufferWriter, 837730272u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (royalePoseRelay && rpcParams.Receive.SenderClientId == base.OwnerClientId && !double.IsNaN(time) && !double.IsInfinity(time) && IsFinite(position.x) && IsFinite(position.y) && IsFinite(position.z))
				{
					RoyalePoseSample sample = new RoyalePoseSample
					{
						Time = time,
						Position = position,
						Yaw = RoyalePoseRelay.DecodeYaw(yaw),
						Pitch = Mathf.Clamp(RoyalePoseRelay.DecodePitch(pitch), MinimumLookPitch, MaximumDownPitch),
						Teleports = teleports
					};
					RoyalePoseRelay.SubmitServer(this, in sample);
					ReceiveRoyalePose(in sample, base.NetworkManager.ServerTime.Time);
				}
			}
		}

		internal void ReceiveRoyalePose(in RoyalePoseSample sample, double arrivedAt)
		{
			if (royalePoseRelay && !base.IsOwner)
			{
				royalePoseBuffer.Add(in sample, arrivedAt);
			}
		}

		private void ApplyRoyalePose()
		{
			if (royalePoseRelay && !base.IsOwner && !(base.NetworkManager == null) && royalePoseBuffer.TrySample(base.NetworkManager.ServerTime.Time, out var position, out var yaw, out var pitch))
			{
				base.transform.position = position;
				royalePoseYaw = yaw;
				royalePosePitch = pitch;
				royalePoseApplied = true;
			}
		}

		private void NoteRoyalePoseTeleport()
		{
			if (royalePoseRelay && base.IsOwner)
			{
				royalePoseTeleports++;
			}
		}

		public void SetPhoneMenuMovementLocal(bool allowed)
		{
			if (base.IsOwner)
			{
				phoneMenuMovement = allowed;
			}
		}

		internal static bool TextEntryFocused()
		{
			if (ControllerTextEntry.IsOpen)
			{
				return true;
			}
			EventSystem current = EventSystem.current;
			GameObject gameObject = ((current != null) ? current.currentSelectedGameObject : null);
			if (gameObject != null && gameObject.TryGetComponent<TMP_InputField>(out var component))
			{
				return component.isFocused;
			}
			return false;
		}

		internal GameObject CreatePortraitDouble()
		{
			List<Renderer> list = new List<Renderer>();
			Renderer[] array = hideForOwner;
			foreach (Renderer renderer in array)
			{
				if (renderer != null)
				{
					list.Add(renderer);
				}
			}
			if (list.Count == 0)
			{
				return null;
			}
			List<Transform> list2 = new List<Transform>();
			Transform[] bones;
			foreach (Renderer item in list)
			{
				list2.Add(item.transform);
				if (!(item is SkinnedMeshRenderer skinnedMeshRenderer))
				{
					continue;
				}
				if (skinnedMeshRenderer.rootBone != null)
				{
					list2.Add(skinnedMeshRenderer.rootBone);
				}
				bones = skinnedMeshRenderer.bones;
				foreach (Transform transform in bones)
				{
					if (transform != null)
					{
						list2.Add(transform);
					}
				}
			}
			Transform parent = list[0].transform;
			while (parent.parent != null && parent.parent != base.transform && !ContainsAll(parent, list2))
			{
				parent = parent.parent;
			}
			if (!ContainsAll(parent, list2))
			{
				return null;
			}
			GameObject gameObject = UnityEngine.Object.Instantiate(parent.gameObject);
			gameObject.name = "Portrait double " + base.OwnerClientId;
			Strip(gameObject);
			ApplyStandingPose(parent, gameObject.transform);
			Renderer[] componentsInChildren = parent.GetComponentsInChildren<Renderer>(includeInactive: true);
			Renderer[] componentsInChildren2 = gameObject.GetComponentsInChildren<Renderer>(includeInactive: true);
			MaterialPropertyBlock materialPropertyBlock = new MaterialPropertyBlock();
			for (int j = 0; j < componentsInChildren.Length && j < componentsInChildren2.Length; j++)
			{
				componentsInChildren[j].GetPropertyBlock(materialPropertyBlock);
				componentsInChildren2[j].SetPropertyBlock(materialPropertyBlock);
				componentsInChildren2[j].enabled = componentsInChildren[j].enabled || list.Contains(componentsInChildren[j]);
				componentsInChildren2[j].shadowCastingMode = ShadowCastingMode.On;
			}
			bones = gameObject.GetComponentsInChildren<Transform>(includeInactive: true);
			for (int i = 0; i < bones.Length; i++)
			{
				bones[i].gameObject.layer = 0;
			}
			gameObject.transform.SetPositionAndRotation(parent.position, parent.rotation);
			gameObject.transform.localScale = parent.lossyScale;
			return gameObject;
		}

		private void ApplyStandingPose(Transform root, Transform copy)
		{
			ProceduralCrewLocomotion componentInChildren = GetComponentInChildren<ProceduralCrewLocomotion>(includeInactive: true);
			if (componentInChildren == null || !componentInChildren.TryGetStandingPose(out var positions, out var rotations))
			{
				return;
			}
			Transform[] poseBones = componentInChildren.PoseBones;
			for (int i = 0; i < poseBones.Length; i++)
			{
				Transform transform = poseBones[i];
				if (!(transform == null) && !(transform == root) && transform.IsChildOf(root))
				{
					string text = transform.name;
					Transform parent = transform.parent;
					while (parent != null && parent != root)
					{
						text = parent.name + "/" + text;
						parent = parent.parent;
					}
					Transform transform2 = copy.Find(text);
					if (!(transform2 == null))
					{
						transform2.localPosition = positions[i];
						transform2.localRotation = rotations[i];
					}
				}
			}
		}

		private static bool ContainsAll(Transform root, List<Transform> parts)
		{
			foreach (Transform part in parts)
			{
				if (!part.IsChildOf(root))
				{
					return false;
				}
			}
			return true;
		}

		private static void Strip(GameObject copy)
		{
			Joint[] componentsInChildren = copy.GetComponentsInChildren<Joint>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				UnityEngine.Object.DestroyImmediate(componentsInChildren[i]);
			}
			Rigidbody[] componentsInChildren2 = copy.GetComponentsInChildren<Rigidbody>(includeInactive: true);
			for (int i = 0; i < componentsInChildren2.Length; i++)
			{
				UnityEngine.Object.DestroyImmediate(componentsInChildren2[i]);
			}
			Collider[] componentsInChildren3 = copy.GetComponentsInChildren<Collider>(includeInactive: true);
			for (int i = 0; i < componentsInChildren3.Length; i++)
			{
				UnityEngine.Object.DestroyImmediate(componentsInChildren3[i]);
			}
			Behaviour[] componentsInChildren4 = copy.GetComponentsInChildren<Behaviour>(includeInactive: true);
			foreach (Behaviour behaviour in componentsInChildren4)
			{
				if (behaviour != null)
				{
					UnityEngine.Object.DestroyImmediate(behaviour);
				}
			}
			AudioSource[] componentsInChildren5 = copy.GetComponentsInChildren<AudioSource>(includeInactive: true);
			for (int i = 0; i < componentsInChildren5.Length; i++)
			{
				UnityEngine.Object.DestroyImmediate(componentsInChildren5[i]);
			}
			ParticleSystem[] componentsInChildren6 = copy.GetComponentsInChildren<ParticleSystem>(includeInactive: true);
			for (int i = 0; i < componentsInChildren6.Length; i++)
			{
				UnityEngine.Object.DestroyImmediate(componentsInChildren6[i].gameObject);
			}
		}

		public void ServerReturnFromRescue(Vector3 position, float yaw)
		{
			if (base.IsServer)
			{
				ServerSetExternallyDriven(driven: false);
				PrepareRescueReturnClientRpc();
				ServerCommandTeleport(position, yaw);
			}
		}

		[ClientRpc]
		private void PrepareRescueReturnClientRpc()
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(236257722u, clientRpcParams, RpcDelivery.Reliable);
				__endSendClientRpc(ref bufferWriter, 236257722u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsClient && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (base.IsOwner && !(body == null))
			{
				rescueReturnPending = true;
				ApplyRescuePoseLocal();
				body.isKinematic = false;
				body.useGravity = true;
				body.detectCollisions = true;
				if (capsule != null)
				{
					capsule.enabled = true;
				}
				Rigidbody rigidbody = body;
				Vector3 linearVelocity = (body.angularVelocity = Vector3.zero);
				rigidbody.linearVelocity = linearVelocity;
				hasDrivenTarget = (hasPendingDrivenVelocity = false);
				pendingDrivenForce = Vector3.zero;
				consumedJumpSequence = ownerJumpSequence;
				ClearLocalWindDrift();
			}
		}

		private void ApplyRescuePoseLocal()
		{
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (rescueReturnPending && activeLocalDirector != null && !activeLocalDirector.IsRescueBoarded(base.OwnerClientId))
			{
				rescueReturnPending = false;
			}
			if (!rescueReturnPending && base.IsSpawned && activeLocalDirector != null && activeLocalDirector.TryRescueRiderPose(base.OwnerClientId, out var pose, out var _))
			{
				if (!rescuePoseApplied)
				{
					rescuePoseApplied = true;
					rescuePreviousGravity = body.useGravity;
					rescuePreviousCollisions = body.detectCollisions;
					rescuePreviousKinematic = body.isKinematic;
					rescuePreviousCapsule = capsule != null && capsule.enabled;
					if (!body.isKinematic)
					{
						body.linearVelocity = Vector3.zero;
						body.angularVelocity = Vector3.zero;
					}
					hasDrivenTarget = false;
					pendingDrivenForce = Vector3.zero;
					hasPendingDrivenVelocity = false;
					if (base.IsOwner && cameraPivot != null && viewCamera != null)
					{
						rescueCameraPosition = cameraPivot.localPosition;
						rescueCameraRotation = cameraPivot.localRotation;
						rescueCameraMask = viewCamera.cullingMask;
						rescueOrbitYaw = activeLocalDirector.Rescue.Yaw - 31.72f;
						rescueOrbitPitch = 19.58f;
						string[] array = new string[3] { "OwnerViewmodel", "OwnerHeldItem", "OwnerFirstPerson" };
						for (int i = 0; i < array.Length; i++)
						{
							int num = LayerMask.NameToLayer(array[i]);
							if (num >= 0)
							{
								viewCamera.cullingMask &= ~(1 << num);
							}
						}
						ApplyOwnerBodyRenderMode();
					}
				}
				body.isKinematic = true;
				body.useGravity = false;
				body.detectCollisions = false;
				if (capsule != null)
				{
					capsule.enabled = false;
				}
				body.position = pose.position;
				body.rotation = pose.rotation;
				base.transform.SetPositionAndRotation(pose.position, pose.rotation);
				if (!base.IsOwner || !(cameraPivot != null) || !(viewCamera != null) || filmModeActive || ownerViewSuppressed)
				{
					return;
				}
				Vector3 vector = pose.position + Vector3.up * 1.2f;
				if (AcceptMachineInput)
				{
					Vector2 vector2 = ReadOwnerRagdollLookDeltaDegrees();
					rescueOrbitYaw = Mathf.Repeat(rescueOrbitYaw + vector2.x, 360f);
					rescueOrbitPitch = Mathf.Clamp(rescueOrbitPitch + vector2.y, -35f, 75f);
				}
				Vector3 vector3 = Quaternion.Euler(rescueOrbitPitch, rescueOrbitYaw, 0f) * Vector3.back;
				float num2 = 6.85f;
				int num3 = Physics.SphereCastNonAlloc(vector, 0.18f, vector3, rescueCameraHits, num2, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
				for (int j = 0; j < num3; j++)
				{
					RaycastHit raycastHit = rescueCameraHits[j];
					if (!(raycastHit.collider == null) && !(raycastHit.collider.GetComponentInParent<PhysicsPlayerController>() != null) && !(raycastHit.collider.GetComponentInParent<HandheldItem>() != null))
					{
						num2 = Mathf.Min(num2, Mathf.Max(0.4f, raycastHit.distance - 0.12f));
					}
				}
				Vector3 vector4 = vector3 * num2;
				cameraPivot.SetPositionAndRotation(vector + vector4, Quaternion.LookRotation(-vector4, Vector3.up));
				viewCamera.transform.localPosition = Vector3.zero;
				viewCamera.transform.localRotation = Quaternion.identity;
			}
			else if (rescuePoseApplied)
			{
				rescuePoseApplied = false;
				if (base.IsOwner && cameraPivot != null && viewCamera != null)
				{
					cameraPivot.localPosition = rescueCameraPosition;
					cameraPivot.localRotation = rescueCameraRotation;
					viewCamera.cullingMask = rescueCameraMask;
					viewCamera.transform.localPosition = restingViewCameraLocalPosition;
					ApplyOwnerBodyRenderMode();
					UpdateOwnerCamera();
				}
				body.rotation = Quaternion.Euler(0f, base.transform.eulerAngles.y, 0f);
				base.transform.rotation = body.rotation;
				body.isKinematic = !base.IsOwner || rescuePreviousKinematic;
				body.useGravity = rescuePreviousGravity;
				body.detectCollisions = rescuePreviousCollisions;
				if (capsule != null)
				{
					capsule.enabled = rescuePreviousCapsule;
				}
				if (!body.isKinematic)
				{
					body.linearVelocity = (rescueReturnPending ? Vector3.zero : (Vector3.up * 2f));
					body.angularVelocity = Vector3.zero;
				}
				GetComponent<PlayerVitals>()?.NotifyTeleportedServer();
			}
		}

		internal WildlifePlayArea CaptureRespawnArea()
		{
			GameObject[] rootGameObjects = base.gameObject.scene.GetRootGameObjects();
			foreach (GameObject gameObject in rootGameObjects)
			{
				Transform transform = ((gameObject.name == "Play Area Fence") ? gameObject.transform : FindRespawnFence(gameObject.transform));
				if (transform != null)
				{
					return WildlifePlayArea.FromWalls(transform.GetComponentsInChildren<BoxCollider>(includeInactive: true), base.transform.position, 0f);
				}
			}
			return WildlifePlayArea.FromWalls(Array.Empty<BoxCollider>(), base.transform.position, 0f);
		}

		private static Transform FindRespawnFence(Transform parent)
		{
			foreach (Transform item in parent)
			{
				if (item.name == "Play Area Fence")
				{
					return item;
				}
				Transform transform2 = FindRespawnFence(item);
				if (transform2 != null)
				{
					return transform2;
				}
			}
			return null;
		}

		private bool TryFindStandingGround(Vector3 near, out Vector3 grounded)
		{
			grounded = near;
			int num = Physics.RaycastNonAlloc(near + Vector3.up * 0.65f, Vector3.down, respawnGroundHits, 2.65f, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
			if (num == respawnGroundHits.Length)
			{
				return false;
			}
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = respawnGroundHits[i];
				if (!(raycastHit.collider == null) && !raycastHit.collider.transform.IsChildOf(base.transform) && !(raycastHit.collider.gameObject.scene != base.gameObject.scene) && !(raycastHit.distance >= num2))
				{
					num2 = raycastHit.distance;
					grounded = raycastHit.point + Vector3.up * 0.03f;
					if (raycastHit.normal.y < 0.65f)
					{
						grounded.y = float.NaN;
					}
				}
			}
			if (float.IsFinite(num2))
			{
				return float.IsFinite(grounded.y);
			}
			return false;
		}

		internal static Vector3 NearbyRecoveryOffset(int index)
		{
			if (index <= 0)
			{
				return Vector3.zero;
			}
			float f = (float)index * 2.399963f;
			float num = Mathf.Sqrt(index) * 1.2f;
			return new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * num;
		}

		internal static int FindFirstNearbyRecoveryCandidate(Vector3 near, Func<Vector3, bool> accept)
		{
			if (accept == null)
			{
				return -1;
			}
			for (int i = 0; i < 64; i++)
			{
				if (accept(near + NearbyRecoveryOffset(i)))
				{
					return i;
				}
			}
			return -1;
		}

		internal bool TryFindNearbyRecoveryPositionServer(Vector3 near, float probeTop, bool avoidHayFootprint, out Vector3 clear)
		{
			clear = near;
			if (!base.IsServer || !float.IsFinite(near.x) || !float.IsFinite(near.y) || !float.IsFinite(near.z) || !float.IsFinite(probeTop))
			{
				return false;
			}
			WildlifePlayArea area = CaptureRespawnArea();
			HaystackDirector.TryFindActiveForScene(base.gameObject.scene, out var hay);
			Vector3 found = near;
			if (FindFirstNearbyRecoveryCandidate(near, (Vector3 candidate) =>
			{
				if (area.HasFence && !area.Contains(candidate, 0.6f))
				{
					return false;
				}
				if (avoidHayFootprint && hay != null && !hay.OutsideHayFootprints(candidate, 0.6f))
				{
					return false;
				}
				if (!TryFindRecoveryGround(candidate, probeTop, out var position))
				{
					return false;
				}
				if (!TryFindClearStandingPositionServer(position, area, out var clear2))
				{
					return false;
				}
				if (DuckLake.IsSubmergedGround(clear2) || IsInsideHayServer(hay, clear2))
				{
					return false;
				}
				if (avoidHayFootprint && hay != null && !hay.OutsideHayFootprints(clear2, 0.3f))
				{
					return false;
				}
				found = clear2;
				return true;
			}) < 0)
			{
				return false;
			}
			clear = found;
			return true;
		}

		internal bool TryFindYeetBoundaryRecoveryServer(Vector3 landing, out Vector3 clear)
		{
			clear = landing;
			var area = CaptureRespawnArea();
			if (!area.HasFence || area.Contains(landing, 0f))
			{
				return false;
			}
			var edge = area.NearestInside(landing, Mathf.Max(1.2f, (capsule != null ? capsule.radius : 0.42f) + 0.65f));
			float probeTop = TerrainSandService.TryGetTerrainHeight(edge, out var terrainHeight)
				? terrainHeight + 4f : landing.y + 3f;
			return TryFindNearbyRecoveryPositionServer(edge, probeTop, avoidHayFootprint: true, out clear);
		}

		internal bool TryFindTornadoLandingRecoveryServer(Vector3 landing, out Vector3 clear)
		{
			var area = CaptureRespawnArea();
			var near = area.HasFence ? area.NearestInside(landing, 2f) : landing;
			bool TryGround(Vector3 candidate, out Vector3 feet)
			{
				float top = TerrainSandService.TryGetTerrainHeight(candidate, out var height)
					? height + 5f : candidate.y + 5f;
				return TryFindNearbyRecoveryPositionServer(candidate, top, true, out feet);
			}
			if (TryGround(near, out clear))
				return true;
			if (!area.HasFence)
				return false;
			var radial = landing - area.Center;
			float angle = Mathf.Atan2(radial.x, radial.z);
			// Look left and right along the inside of the fence when the landing sector is blocked.
			for (int i = 0; i < 24; i++)
			{
				int step = (i + 1) / 2 * (i % 2 == 0 ? -1 : 1);
				if (TryGround(area.PointNearBoundary(angle + step * Mathf.PI / 12f, 4f), out clear))
					return true;
			}
			return false;
		}

		private static bool IsInsideHayServer(HaystackDirector hay, Vector3 feet)
		{
			if (hay != null)
			{
				if (!hay.IsHayDropSpaceOccupied(feet + Vector3.up * 0.3f) && !hay.IsHayDropSpaceOccupied(feet + Vector3.up * 1f))
				{
					return hay.IsHayDropSpaceOccupied(feet + Vector3.up * 1.6f);
				}
				return true;
			}
			return false;
		}

		private bool TryFindRecoveryGround(Vector3 candidate, float probeTop, out Vector3 grounded)
		{
			grounded = candidate;
			int num = Physics.RaycastNonAlloc(new Vector3(candidate.x, probeTop, candidate.z), Vector3.down, respawnGroundHits, 40f, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
			if (num == respawnGroundHits.Length)
			{
				return false;
			}
			float num2 = float.PositiveInfinity;
			RaycastHit raycastHit = default;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit2 = respawnGroundHits[i];
				if (!(raycastHit2.collider == null) && !raycastHit2.collider.transform.IsChildOf(base.transform) && !(raycastHit2.collider.gameObject.scene != base.gameObject.scene) && !(raycastHit2.distance >= num2))
				{
					num2 = raycastHit2.distance;
					raycastHit = raycastHit2;
				}
			}
			if (!float.IsFinite(num2) || raycastHit.normal.y < 0.65f)
			{
				return false;
			}
			grounded = raycastHit.point + Vector3.up * 0.03f;
			return true;
		}

		internal bool TryResolveSafeRespawnPose(out Pose pose)
		{
			HaystackDirector haystackDirector = HaystackDirector.ForClient(base.OwnerClientId, server: true);
			if ((object)haystackDirector != null && haystackDirector.IsRoyaleMatch && haystackDirector.TryRoyaleRespawnPoseServer(base.OwnerClientId, out pose))
			{
				return true;
			}
			WildlifePlayArea wildlifePlayArea = CaptureRespawnArea();
			Quaternion rotation = Quaternion.Euler(0f, ReplicatedViewYaw, 0f);
			Vector3 position = base.transform.position;
			if (PlayerSpawnPoint.TryGetPose(base.OwnerClientId, base.gameObject.scene, out var pose2))
			{
				position = pose2.position;
				rotation = pose2.rotation;
			}
			if (TryFindClearStandingPositionServer(position, wildlifePlayArea, out var clear))
			{
				pose = new Pose(clear, rotation);
				return true;
			}
			PlayerSpawnPoint[] array = UnityEngine.Object.FindObjectsByType<PlayerSpawnPoint>(FindObjectsSortMode.None);
			foreach (PlayerSpawnPoint playerSpawnPoint in array)
			{
				if (playerSpawnPoint.gameObject.scene == base.gameObject.scene && TryFindClearStandingPositionServer(playerSpawnPoint.transform.position, wildlifePlayArea, out clear))
				{
					pose = new Pose(clear, playerSpawnPoint.transform.rotation);
					return true;
				}
			}
			if (wildlifePlayArea.HasFence)
			{
				Vector3 vector = wildlifePlayArea.Clamp((float.IsFinite(position.x) && float.IsFinite(position.z)) ? position : wildlifePlayArea.Center, 3f);
				for (int j = 0; j < 160; j++)
				{
					float f = (float)j * 2.399963f;
					float num = Mathf.Sqrt(j) * 1.8f;
					Vector3 vector2 = vector + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * num;
					if (!wildlifePlayArea.Contains(vector2, 1.2f))
					{
						continue;
					}
					Terrain[] activeTerrains = Terrain.activeTerrains;
					foreach (Terrain terrain in activeTerrains)
					{
						if (terrain.gameObject.scene != base.gameObject.scene || terrain.terrainData == null)
						{
							continue;
						}
						Vector3 vector3 = vector2 - terrain.transform.position;
						Vector3 size = terrain.terrainData.size;
						if (!(vector3.x < 0f) && !(vector3.z < 0f) && !(vector3.x > size.x) && !(vector3.z > size.z))
						{
							vector2.y = terrain.SampleHeight(vector2) + terrain.transform.position.y + 0.05f;
							if (TryFindClearStandingPositionServer(vector2, wildlifePlayArea, out clear))
							{
								pose = new Pose(clear, rotation);
								return true;
							}
						}
					}
				}
			}
			pose = default;
			return false;
		}

		private bool TickImpossibleStamina(bool requested, bool moving, float delta)
		{
			if (!UsesSprintStamina || IsCollapsed)
			{
				impossibleStamina = 1f;
				staminaRecoveryDelay = 0f;
				staminaExhausted = false;
				return requested;
			}
			delta = Mathf.Clamp(delta, 0f, 0.1f);
			if ((requested & moving) && !staminaExhausted && !ownerWantsCrouch)
			{
				impossibleStamina = Mathf.Max(0f, impossibleStamina - delta / 8f);
				staminaRecoveryDelay = 1f;
				if (impossibleStamina <= 0f)
				{
					staminaExhausted = true;
				}
			}
			else
			{
				staminaRecoveryDelay = Mathf.Max(0f, staminaRecoveryDelay - delta);
				if (staminaRecoveryDelay <= 0f)
				{
					impossibleStamina = Mathf.Min(1f, impossibleStamina + delta / 6f);
				}
				if (impossibleStamina >= 0.25f)
				{
					staminaExhausted = false;
				}
			}
			if (requested)
			{
				return !staminaExhausted;
			}
			return false;
		}

		internal void SendTextChatOwner(string text)
		{
			if (base.IsOwner && base.IsSpawned && !IsDeveloperSpectator)
			{
				text = CrewTextChatPolicy.Sanitize(text);
				if (text.Length > 0)
				{
					SubmitTextChatRpc(text);
				}
			}
		}

		[Rpc(SendTo.Server)]
		private void SubmitTextChatRpc(string text, RpcParams rpcParams = default(RpcParams))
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
				RpcAttribute.RpcAttributeParams attributeParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(811004195u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				bool value = text != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(text);
				}
				__endSendRpc(ref bufferWriter, 811004195u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (rpcParams.Receive.SenderClientId == base.OwnerClientId && !IsDeveloperSpectator)
			{
				text = CrewTextChatPolicy.Sanitize(text);
				if (text.Length != 0 && textChatRate.TryAccept(Time.realtimeSinceStartupAsDouble))
				{
					ShowTextChatRpc(text);
				}
			}
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
		private void ShowTextChatRpc(string text)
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
				FastBufferWriter bufferWriter = __beginSendRpc(167327350u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				bool value = text != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(text);
				}
				__endSendRpc(ref bufferWriter, 167327350u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				CrewTextChat active = CrewTextChat.Active;
				if (!(active == null))
				{
					NetworkPlayerNameTag component = GetComponent<NetworkPlayerNameTag>();
					string text2 = ((component != null) ? component.DisplayName : ("PLAYER " + (base.OwnerClientId + 1)));
					CrewSuitColor component2 = GetComponent<CrewSuitColor>();
					Color suit = ((component2 != null) ? ((Color)component2.GetPartColor(CrewAppearancePart.Top)) : Color.white);
					active.Receive(text2, CrewTextChatPolicy.NameColor(suit), text);
				}
			}
		}

		public void RequestUnstuckOwner()
		{
			if (base.IsOwner && CanRequestUnstuck)
			{
				RequestUnstuckRpc();
			}
		}

		[Rpc(SendTo.Server)]
		private void RequestUnstuckRpc()
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcAttribute.RpcAttributeParams attributeParams = default;
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(1359696287u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 1359696287u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (CanRequestUnstuck && !(base.NetworkManager.ServerTime.Time < nextUnstuckAt))
			{
				nextUnstuckAt = base.NetworkManager.ServerTime.Time + 3.0;
				HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
				if (activeLocalDirector != null)
				{
					activeLocalDirector.DetachRescueRiderServer(base.OwnerClientId);
				}
				GetComponent<HandheldItemController>()?.ForceReleaseAllServer(restoreSpawnPose: false);
				ResetToSpawnServer("unstuck_menu");
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetSpawnedPlayers()
		{
			SpawnedPlayers.Clear();
		}

		internal static void CopySpawnedPlayers(List<PhysicsPlayerController> destination)
		{
			destination.Clear();
			foreach (PhysicsPlayerController spawnedPlayer in SpawnedPlayers)
			{
				if (spawnedPlayer != null && spawnedPlayer.IsSpawned && spawnedPlayer.gameObject.activeInHierarchy)
				{
					destination.Add(spawnedPlayer);
				}
			}
		}

		private void Reset()
		{
			body = GetComponent<Rigidbody>();
			capsule = GetComponent<CapsuleCollider>();
			viewCamera = GetComponentInChildren<Camera>(includeInactive: true);
			cameraPivot = ((viewCamera != null) ? viewCamera.transform.parent : null);
			audioListener = GetComponentInChildren<AudioListener>(includeInactive: true);
		}

		private void Awake()
		{
			ResolveReferences();
			grabController = GetComponent<TwoHandGrabController>();
			humanCrane = GetComponent<HumanCraneController>();
			playerSfx = GetComponent<NetworkPlayerSfx>();
			runtimeMouseSensitivity = mouseSensitivity;
			CacheStandingPose();
			ConfigureNetworkDiet();
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			SpawnedPlayers.Add(this);
			ResolveReferences();
			StormPhysicsRegistry.Register(body);
			NetworkVariable<bool> networkVariable = networkDeveloperSpectator;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleDeveloperSpectatorChanged));
			InitializeAdminPlayerControls();
			BeginRoyalePoseRelay();
			bool isOwner = base.IsOwner;
			if (viewCamera != null)
			{
				viewCamera.enabled = isOwner;
			}
			if (audioListener != null)
			{
				audioListener.enabled = isOwner;
			}
			if (isOwner)
			{
				DisableOtherAudioListeners();
			}
			if (isOwner)
			{
				GameplayCameraShake.Install(this);
			}
			for (int i = 0; i < hideForOwner.Length; i++)
			{
				Renderer renderer = hideForOwner[i];
				if (!(renderer == null))
				{
					renderer.enabled = true;
					renderer.shadowCastingMode = ((!isOwner) ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly);
				}
			}
			if (isOwner)
			{
				OwnerYaw = base.transform.eulerAngles.y;
				OwnerPitch = 0f;
				ownerTargetYaw = OwnerYaw;
				ownerTargetPitch = OwnerPitch;
				BindLocalSettings();
				LockCursor();
			}
			if (isOwner)
			{
				body.interpolation = RigidbodyInterpolation.Interpolate;
			}
			if (base.IsServer)
			{
				ResetToSpawnServer();
			}
			ApplyDeveloperSpectatorState(networkDeveloperSpectator.Value);
			if (isOwner && DeveloperAccessPolicy.JoinAsSpectator)
			{
				DeveloperAccessPolicy.JoinAsSpectator = false;
				RequestDeveloperSpectator(active: true);
			}
			Spawned?.Invoke(this);
		}

		public void RequestDeveloperSpectator(bool active)
		{
			if (base.IsSpawned && base.IsOwner && (!active || DeveloperAccessPolicy.IsLocalDeveloper))
			{
				if (base.IsServer)
				{
					TrySetDeveloperSpectatorServer(active, base.OwnerClientId);
				}
				else
				{
					SetDeveloperSpectatorServerRpc(active);
				}
			}
		}

		[ServerRpc]
		private void SetDeveloperSpectatorServerRpc(bool active, ServerRpcParams serverRpcParams = default(ServerRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				if (base.OwnerClientId != networkManager.LocalClientId)
				{
					if (networkManager.LogLevel <= LogLevel.Normal)
					{
						Debug.LogError("Only the owner can invoke a ServerRpc that requires ownership!");
					}
					return;
				}
				FastBufferWriter bufferWriter = __beginSendServerRpc(3693982952u, serverRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in active, default(FastBufferWriter.ForPrimitives));
				__endSendServerRpc(ref bufferWriter, 3693982952u, serverRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				TrySetDeveloperSpectatorServer(active, serverRpcParams.Receive.SenderClientId);
			}
		}

		private void TrySetDeveloperSpectatorServer(bool active, ulong senderClientId)
		{
			if (!base.IsServer || senderClientId != base.OwnerClientId)
			{
				return;
			}
			if (active && !DeveloperAccessPolicy.IsAuthorizedNetworkClient(base.NetworkManager, senderClientId))
			{
				Debug.LogWarning("Rejected unauthorized developer spectator request from client " + $"{senderClientId}.", this);
				return;
			}
			if (active)
			{
				networkAdminFlight.Value = false;
			}
			networkDeveloperSpectator.Value = active;
		}

		private void HandleDeveloperSpectatorChanged(bool _, bool active)
		{
			ApplyDeveloperSpectatorState(active);
		}

		private void ApplyDeveloperSpectatorState(bool active)
		{
			if (developerSpectatorPresentationApplied == active)
			{
				return;
			}
			if (active)
			{
				ApplyAdminFlight(active: false);
				ApplyAdminVisibility(hidden: true);
				developerSpectatorColliders = GetComponentsInChildren<Collider>(includeInactive: true);
				developerSpectatorColliderEnabled = new bool[developerSpectatorColliders.Length];
				for (int i = 0; i < developerSpectatorColliders.Length; i++)
				{
					Collider collider = developerSpectatorColliders[i];
					if (!(collider == null))
					{
						developerSpectatorColliderEnabled[i] = collider.enabled;
						collider.enabled = false;
					}
				}
				if (body != null)
				{
					developerSpectatorBodyKinematic = body.isKinematic;
					developerSpectatorBodyUseGravity = body.useGravity;
					body.linearVelocity = Vector3.zero;
					body.angularVelocity = Vector3.zero;
					body.isKinematic = true;
					body.useGravity = false;
				}
				if (base.IsOwner)
				{
					menuInputMode = true;
					ownerMove = Vector2.zero;
					ownerSprint = false;
					ownerWantsCrouch = false;
				}
			}
			else
			{
				ApplyAdminVisibility(IsAdminHiddenFromLocalViewer);
				for (int j = 0; j < developerSpectatorColliders.Length; j++)
				{
					Collider collider2 = developerSpectatorColliders[j];
					if (collider2 != null && j < developerSpectatorColliderEnabled.Length)
					{
						collider2.enabled = developerSpectatorColliderEnabled[j];
					}
				}
				if (body != null)
				{
					body.isKinematic = developerSpectatorBodyKinematic;
					body.useGravity = developerSpectatorBodyUseGravity;
				}
				if (base.IsOwner && !filmModeActive)
				{
					menuInputMode = false;
				}
			}
			developerSpectatorPresentationApplied = active;
		}

		public void SetCrouchBinding(Key key)
		{
			crouchKey = ((key == Key.None) ? Key.LeftCtrl : key);
		}

		public void GetCarryVolume(out Vector3 localCenter, out float height, out float radius)
		{
			radius = ((capsule != null) ? capsule.radius : 0.42f);
			if (base.IsOwner && capsule != null)
			{
				localCenter = capsule.center;
				height = capsule.height;
				return;
			}
			height = Mathf.Lerp(standingCapsuleHeight, crouchedCapsuleHeight, visualCrouchAmount);
			float num = standingCapsuleCenter.y - standingCapsuleHeight * 0.5f;
			localCenter = standingCapsuleCenter;
			localCenter.y = num + height * 0.5f;
		}

		public bool ResetToSpawnServer(string recoveryReason = null)
		{
			if (!TryPrepareSpawnReturnServer(out var pose, recoveryReason)) return false;
			ServerCommandTeleport(pose.position, serverYaw);
			GetComponent<PlayerVitals>()?.NotifyTeleportedServer();
			return true;
		}

		internal bool TryPrepareSpawnReturnServer(out Pose pose, string recoveryReason = null)
		{
			pose = default;
			if (!base.IsServer || body == null)
			{
				return false;
			}
			if (recoveryReason != null)
			{
				Debug.Log($"[Respawn] Player {base.OwnerClientId} returned to spawn ({recoveryReason}) from {body.position}.");
			}
			ResetAdminPlayerControlsServer();
			if (grabController != null)
			{
				grabController.ReleaseAllPlayerCarryRelationshipsServer(restoreHandheldSpawnPose: true);
			}
			humanCrane?.ForceReleaseAllRelationshipsServer();
			HaystackDirector.StandFromAnyBenchServer(base.OwnerClientId);
			HorseNpcItem.DismountRiderServer(this);
			HaystackDirector.LeaveAnyCraneServer(base.OwnerClientId);
			if (!TryResolveSafeRespawnPose(out pose))
			{
				return false;
			}
			serverYaw = pose.rotation.eulerAngles.y;
			serverPitch = 0f;
			serverMove = Vector2.zero;
			serverSprint = false;
			playerSfx?.ResetFootstepCadenceServer();
			TornadoAgent.ActiveServerTornado?.ProtectRespawnedCrewServer(this, returningToSpawn: true);
			return true;
		}

		internal System.Collections.IEnumerator FlyToSpawnOwnerServer(Pose landing, Vector3 approach, bool enterDoor, bool alreadyAboard, Action<float> onProgress, bool ragdollOnImpact = false, Vector3? focusPoint = null)
		{
			Vector3 start = body.position;
			float distance = Vector3.Distance(start, landing.position);
			float duration = alreadyAboard ? Mathf.Clamp(distance / 3f, .65f, 1.4f) : Mathf.Clamp(1.6f + distance / 36f, 1.8f, 5f);
			float lift = alreadyAboard ? 0f : Mathf.Clamp(distance * .15f, 1.4f, 16f);
			Vector3 inward = Vector3.ProjectOnPlane(landing.position - approach, Vector3.up).normalized;
			Vector3 takeoff = Vector3.Lerp(start, approach, .14f);
			takeoff.y = Mathf.Max(start.y, approach.y) + lift * 2f;
			Vector3 descent = enterDoor ? approach - inward * 7f : Vector3.Lerp(start, landing.position, .8f) + Vector3.up * lift;
			float initialYaw = OwnerYaw, initialPitch = OwnerPitch;
			var interpolation = body.interpolation;
			bool gravity = body.useGravity, collisions = body.detectCollisions, kinematic = body.isKinematic;
			bool capsuleEnabled = capsule && capsule.enabled;
			ragdoll?.ClearExternalField();
			ClearLocalWindDrift();
			hasPendingDrivenVelocity = hasDrivenTarget = false;
			pendingDrivenForce = Vector3.zero;
			var vitals = GetComponent<PlayerVitals>();
			Vector3 launchDirection = Vector3.ProjectOnPlane(approach - start, Vector3.up).normalized;
			bool tumbling = ragdollOnImpact && ragdoll && ragdoll.HasBodies && vitals &&
				vitals.TryResetPileLaunchServer(launchDirection * 6f + Vector3.up * 8f);
			Vector3 previousPoint = start;
			bool spunOnImpact = false;
			bool reachedSpawn = false;
			body.interpolation = RigidbodyInterpolation.None;
			ApplySeatState(true, start, initialYaw);
			try
			{
				float elapsed = 0f;
				while (IsSpawned && body)
				{
					float t = Mathf.Clamp01(elapsed / duration);
					float eased = Mathf.SmoothStep(0f, 1f, t);
					Vector3 point;
					if (alreadyAboard)
						point = Vector3.Lerp(start, landing.position, eased);
					else if (enterDoor && eased > .80f)
						point = ReturnCurve(approach, approach + inward * 1.75f, landing.position - inward, landing.position, (eased - .80f) / .20f);
					else
						point = ReturnCurve(start, takeoff, descent, approach, enterDoor ? eased / .80f : eased);
					float yaw = Mathf.LerpAngle(initialYaw, landing.rotation.eulerAngles.y, eased);
					float pitch = Mathf.Lerp(initialPitch, 0f, eased) + (alreadyAboard ? 0f : 14f * Mathf.Sin(Mathf.PI * eased));
					if (focusPoint.HasValue && !alreadyAboard)
					{
						Vector3 look = focusPoint.Value - (point + Vector3.up * 1.65f);
						if (look.sqrMagnitude > .01f)
						{
							yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
							pitch = -Mathf.Atan2(look.y, new Vector2(look.x, look.z).magnitude) * Mathf.Rad2Deg;
						}
					}
					ApplySeatPose(point, yaw);
					if (tumbling && ragdoll.IsRagdolling)
					{
						Vector3 velocity = (point - previousPoint) / Mathf.Max(.005f, Time.unscaledDeltaTime);
						if (ragdoll.RebaseSimulation(point + Vector3.up * .95f, velocity) && !spunOnImpact)
						{
							// The snout drives the hips forward and tips the torso into a tumble.
							Vector3 spin = Vector3.Cross(launchDirection, Vector3.up) * 9f + Vector3.up * 2f;
							ragdoll.HipsBody.AddTorque(spin, ForceMode.VelocityChange);
							spunOnImpact = true;
						}
					}
					previousPoint = point;
					OwnerPitch = ownerTargetPitch = pitch;
					onProgress(t);
					if (t >= 1f)
					{
						reachedSpawn = true;
						break;
					}
					yield return null;
					// A long world-generation frame must not advance the camera by a whole flight segment.
					elapsed += Mathf.Min(Time.unscaledDeltaTime, .05f);
				}
			}
			finally
			{
				if (body)
				{
					body.isKinematic = kinematic;
					body.detectCollisions = collisions;
					body.useGravity = gravity;
					body.interpolation = interpolation;
					if (capsule) capsule.enabled = capsuleEnabled;
					if (tumbling && vitals && IsSpawned)
					{
						vitals.TryRecoverTemporaryRagdollServer();
						if (reachedSpawn) ApplySeatPose(landing.position, landing.rotation.eulerAngles.y);
					}
					vitals?.NotifyFallConsumedOwner();
				}
			}
		}

		private static Vector3 ReturnCurve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
		{
			float u = 1f - t;
			return (u * u * u) * a + (3f * u * u * t) * b + (3f * u * t * t) * c + (t * t * t) * d;
		}

		internal bool TryFindClearStandingPositionServer(Vector3 position, out Vector3 clear)
		{
			return TryFindClearStandingPositionServer(position, CaptureRespawnArea(), out clear);
		}

		private bool TryFindClearStandingPositionServer(Vector3 position, WildlifePlayArea area, out Vector3 clear)
		{
			clear = position;
			if (!IsFinite(position.x) || !IsFinite(position.y) || !IsFinite(position.z))
			{
				return false;
			}
			float num = ((capsule != null) ? capsule.radius : 0.42f);
			float num2 = Mathf.Max(standingCapsuleHeight, num * 2f + 0.1f);
			int layerMask = CrewRagdoll.ExcludeFrom(-1);
			Vector3[] array = new Vector3[13]
			{
				Vector3.zero,
				new Vector3(0.35f, 0f, 0f),
				new Vector3(-0.35f, 0f, 0f),
				new Vector3(0f, 0f, 0.35f),
				new Vector3(0f, 0f, -0.35f),
				new Vector3(0.7f, 0f, 0f),
				new Vector3(-0.7f, 0f, 0f),
				new Vector3(0f, 0f, 0.7f),
				new Vector3(0f, 0f, -0.7f),
				new Vector3(0.5f, 0f, 0.5f),
				new Vector3(-0.5f, 0f, 0.5f),
				new Vector3(0.5f, 0f, -0.5f),
				new Vector3(-0.5f, 0f, -0.5f)
			};
			foreach (Vector3 vector in array)
			{
				Vector3 vector2 = position + vector;
				if ((area.HasFence && !area.Contains(vector2, num + 0.6f)) || !TryFindStandingGround(vector2, out vector2))
				{
					continue;
				}
				Vector3 point = vector2 + Vector3.up * (num + 0.06f);
				Vector3 point2 = vector2 + Vector3.up * (num2 - num - 0.02f);
				int num3 = Physics.OverlapCapsuleNonAlloc(point, point2, num * 0.95f, SpawnClearanceOverlaps, layerMask, QueryTriggerInteraction.Ignore);
				bool flag = num3 == SpawnClearanceOverlaps.Length;
				for (int j = 0; j < num3; j++)
				{
					Collider collider = SpawnClearanceOverlaps[j];
					if (!(collider == null) && !collider.transform.IsChildOf(base.transform) && !(collider.gameObject.scene != base.gameObject.scene))
					{
						flag = true;
						break;
					}
				}
				if (!flag)
				{
					clear = vector2;
					return true;
				}
			}
			clear = position;
			return false;
		}

		public void ServerCommandTeleport(Vector3 position, float yaw)
		{
			if (base.IsServer)
			{
				if (base.IsOwner)
				{
					ApplyCommandedTeleport(position, yaw);
				}
				else
				{
					CommandTeleportClientRpc(position, yaw, OwnerOnlyRpcParams);
				}
			}
		}

		public void ServerCommandRagdollRecovery(Vector3 position, float yaw)
		{
			if (base.IsServer)
			{
				if (base.IsOwner)
				{
					ApplyCommandedTeleport(position, yaw, preserveActiveRagdollWorldPose: true);
				}
				else
				{
					CommandRagdollRecoveryClientRpc(position, yaw, OwnerOnlyRpcParams);
				}
			}
		}

		public void ServerCommandVelocity(Vector3 velocity)
		{
			if (!base.IsServer || !IsFinite(velocity.x) || !IsFinite(velocity.y) || !IsFinite(velocity.z))
			{
				return;
			}
			if (base.IsOwner)
			{
				if (!body.isKinematic)
				{
					body.linearVelocity = velocity;
				}
			}
			else
			{
				CommandVelocityClientRpc(velocity, OwnerOnlyRpcParams);
			}
		}

		public void ServerCommandForce(Vector3 force)
		{
			if (!base.IsServer || !IsFinite(force.x) || !IsFinite(force.y) || !IsFinite(force.z))
			{
				return;
			}
			if (base.IsOwner)
			{
				if (!body.isKinematic)
				{
					body.AddForce(force, ForceMode.Force);
				}
			}
			else
			{
				CommandForceClientRpc(force, OwnerOnlyRpcParams);
			}
		}

		public void ServerCommandWindDrift(Vector3 velocityBias, float ttlSeconds = 0.22f)
		{
			if (!base.IsServer || !IsFinite(velocityBias.x) || !IsFinite(velocityBias.y) || !IsFinite(velocityBias.z) || !IsFinite(ttlSeconds))
			{
				return;
			}
			velocityBias.y = 0f;
			velocityBias = Vector3.ClampMagnitude(velocityBias, 12f);
			ttlSeconds = Mathf.Clamp(ttlSeconds, 0.05f, 0.5f);
			if (base.IsOwner)
			{
				AcceptWindDriftCommand(velocityBias, ttlSeconds);
				return;
			}
			double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
			if (!serverHasSentWindDrift || (velocityBias - serverLastSentWindVelocityBias).sqrMagnitude >= 0.0324f || !(num < serverNextWindDriftCommandAt))
			{
				serverHasSentWindDrift = true;
				serverLastSentWindVelocityBias = velocityBias;
				serverNextWindDriftCommandAt = num + 0.08;
				CommandWindDriftClientRpc(velocityBias, ttlSeconds, OwnerOnlyRpcParams);
			}
		}

		public void ServerClearWindDrift()
		{
			if (base.IsServer)
			{
				serverHasSentWindDrift = false;
				serverLastSentWindVelocityBias = Vector3.zero;
				serverNextWindDriftCommandAt = 0.0;
				if (base.IsOwner)
				{
					ClearLocalWindDrift();
				}
				else
				{
					ClearWindDriftClientRpc(OwnerOnlyRpcParams);
				}
			}
		}

		public void ServerCommandImpulse(Vector3 impulse)
		{
			if (!base.IsServer || !IsFinite(impulse.x) || !IsFinite(impulse.y) || !IsFinite(impulse.z))
			{
				return;
			}
			if (base.IsOwner)
			{
				if (!body.isKinematic)
				{
					body.AddForce(impulse, ForceMode.VelocityChange);
				}
			}
			else
			{
				CommandImpulseClientRpc(impulse, OwnerOnlyRpcParams);
			}
		}

		public void ServerCommandRagdollLaunch(Vector3 velocityChange, float maximumSpeed = 20f)
		{
			if (base.IsServer && IsFinite(velocityChange.x) && IsFinite(velocityChange.y) && IsFinite(velocityChange.z))
			{
				velocityChange = Vector3.ClampMagnitude(velocityChange, Mathf.Clamp(maximumSpeed, 0f, 50f));
				ragdoll?.QueueExternalLaunch(velocityChange);
				CommandRagdollLaunchClientRpc(velocityChange);
			}
		}

		public void ServerCommandRagdollFieldAcceleration(Vector3 acceleration, float speedCap, float durationSeconds)
		{
			ServerCommandRagdollFieldAcceleration(acceleration, speedCap, durationSeconds, Vector3.zero, 0f);
		}

		public void ServerCommandRagdollFieldAcceleration(Vector3 acceleration, float speedCap, float durationSeconds, Vector3 boundaryCenter, float boundaryRadius)
		{
			if (base.IsServer && IsFinite(acceleration.x) && IsFinite(acceleration.y) && IsFinite(acceleration.z) && IsFinite(speedCap) && IsFinite(durationSeconds) && IsFinite(boundaryCenter.x) && IsFinite(boundaryCenter.y) && IsFinite(boundaryCenter.z) && IsFinite(boundaryRadius))
			{
				acceleration = Vector3.ClampMagnitude(acceleration, 250f);
				speedCap = Mathf.Clamp(speedCap, 1f, 45f);
				durationSeconds = Mathf.Clamp(durationSeconds, 0.05f, 0.5f);
				ragdoll?.SetExternalFieldAcceleration(acceleration, speedCap, durationSeconds, boundaryCenter, boundaryRadius);
				CommandRagdollFieldAccelerationClientRpc(acceleration, speedCap, durationSeconds, boundaryCenter, boundaryRadius);
			}
		}

		public void ServerCommandDrivenPose(Vector3 position, Vector3 velocity)
		{
			if (base.IsServer)
			{
				if (base.IsOwner)
				{
					drivenTargetPosition = position;
					drivenTargetVelocity = velocity;
					hasDrivenTarget = true;
				}
				else
				{
					CommandDrivenPoseClientRpc(position, velocity, OwnerOnlyRpcParams);
				}
			}
		}

		public void ServerSetExternallyDriven(bool driven)
		{
			if (base.IsServer && networkExternallyDriven.Value != driven)
			{
				networkExternallyDriven.Value = driven;
			}
		}

		public void ServerSetCollapsed(bool collapsed)
		{
			if (base.IsServer && networkCollapsed.Value != collapsed)
			{
				if (collapsed)
				{
					ResetAdminPlayerControlsServer();
				}
				networkCollapsed.Value = collapsed;
			}
		}

		private void ApplyCollapseConstraints(bool collapsed)
		{
			if (!(body == null) && (!(ragdoll != null) || !ragdoll.HasBodies))
			{
				body.constraints = ((!collapsed) ? ((RigidbodyConstraints)80) : RigidbodyConstraints.None);
				if (!collapsed)
				{
					body.angularVelocity = Vector3.zero;
					body.MoveRotation(Quaternion.Euler(0f, OwnerYaw, 0f));
				}
			}
		}

		internal bool TryGetRagdollCollisionInterest(out Bounds bounds, out Vector3 velocity)
		{
			bounds = default;
			velocity = Vector3.zero;
			if (ragdoll != null)
			{
				return ragdoll.TryGetCollisionInterest(out bounds, out velocity);
			}
			return false;
		}

		public void ServerCommandCannonRagdollView()
		{
			if (base.IsServer)
			{
				if (base.IsOwner)
				{
					cannonRagdollView = true;
					ApplyOwnerBodyRenderMode();
				}
				CommandCannonRagdollViewClientRpc(OwnerOnlyRpcParams);
			}
		}

		[ClientRpc]
		private void CommandCannonRagdollViewClientRpc(ClientRpcParams clientRpcParams = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(2485324110u, clientRpcParams, RpcDelivery.Reliable);
				__endSendClientRpc(ref bufferWriter, 2485324110u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsOwner)
				{
					cannonRagdollView = true;
					ApplyOwnerBodyRenderMode();
				}
			}
		}

		public void NotifyRagdollActive(bool ragdolling)
		{
			ragdollActive = ragdolling;
			humanCrane?.RefreshRagdollClearance();
			if (!ragdolling)
			{
				cannonRagdollView = false;
                
			}
			if (!ragdolling && tornadoRagdollThirdPersonView)
			{
				tornadoRagdollThirdPersonView = false;
				ApplyOwnerBodyRenderMode();
			}
			if (capsule != null)
			{
				StackContactIsolation.SetPlayerAntiWedge(capsule, active: false);
				if (ragdolling)
				{
					ragdollSuspendedCapsule = capsule.enabled;
					capsule.enabled = false;
				}
				else if (ragdollSuspendedCapsule)
				{
					ragdollSuspendedCapsule = false;
					capsule.enabled = true;
				}
			}
			if (!(body == null) && !body.isKinematic)
			{
				if (ragdolling)
				{
					body.linearVelocity = Vector3.zero;
					body.angularVelocity = Vector3.zero;
					body.constraints = RigidbodyConstraints.FreezeAll;
				}
				else
				{
					body.angularVelocity = Vector3.zero;
					body.constraints = (RigidbodyConstraints)80;
				}
			}
		}

		public void ServerCommandTornadoRagdollView(bool enabled)
		{
			if (base.IsServer)
			{
				if (base.IsOwner)
				{
					ApplyTornadoRagdollView(enabled);
				}
				CommandTornadoRagdollViewClientRpc(enabled, OwnerOnlyRpcParams);
			}
		}

		[ClientRpc]
		private void CommandTornadoRagdollViewClientRpc(bool enabled, ClientRpcParams clientRpcParams = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(926157351u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in enabled, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 926157351u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsOwner)
				{
					ApplyTornadoRagdollView(enabled);
				}
			}
		}

		private void ApplyTornadoRagdollView(bool enabled)
		{
			if (tornadoRagdollThirdPersonView != enabled)
			{
				tornadoRagdollThirdPersonView = enabled;
				ApplyOwnerBodyRenderMode();
			}
		}

		private bool RapidSweepLocksMouseLook =>
            TryGetComponent<RecoveryRapidSweep>(out var sweep) && sweep.Playing ||
            TryGetComponent<RecoveryRapidSweepGorilla>(out var gorilla) && gorilla.Playing;

        internal void FaceAscensionPortrait(Vector3 direction)
        {
            if (direction.sqrMagnitude < .0001f) return;
            OwnerYaw = ownerTargetYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            OwnerPitch = ownerTargetPitch = -Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg;
            yawSmoothVelocity = pitchSmoothVelocity = 0f;
        }

        public Vector2 ReadOwnerRagdollLookDeltaDegrees() => ReadOrbitDelta(false);
        internal Vector2 ReadOrbitDelta(bool allowTransition)
		{
            if (RecoveryStrawAscension.CameraActive || RecoveryMeteorLasso.BlocksInput(this)) return Vector2.zero;
			if (!base.IsOwner || menuInputMode || (transitionInputMode && !allowTransition) || RiftMouth.LocksCameraLook || Cursor.lockState != CursorLockMode.Locked)
			{
				return Vector2.zero;
			}
			Vector2 vector = RapidSweepLocksMouseLook ? Vector2.zero : (Mouse.current?.delta.ReadValue() ?? Vector2.zero);
			Vector2 vector2 = ((subscribedSettingsService != null) ? subscribedSettingsService.ReadGamepadLook() : ((Gamepad.current != null) ? Gamepad.current.rightStick.ReadValue() : Vector2.zero));
			Vector2 vector3 = ((subscribedSettingsService != null) ? subscribedSettingsService.ReadSteamCameraDelta() : Vector2.zero);
			float num = 180f * runtimeGamepadLookSensitivity * Time.unscaledDeltaTime;
			float num2 = runtimeMouseSensitivity * runtimeGamepadLookSensitivity;
			float num3 = (runtimeInvertLookY ? 1f : (-1f));
			float num4 = (runtimeInvertGamepadLookY ? 1f : (-1f));
			return new Vector2(vector.x * runtimeMouseSensitivity + vector3.x * num2 + vector2.x * num, vector.y * runtimeMouseSensitivity * num3 + vector3.y * num2 * num4 + vector2.y * num * num4);
		}

		public void ServerCommandKinematic(bool kinematic)
		{
			if (!base.IsServer)
			{
				return;
			}
			if (base.IsOwner)
			{
				if (body != null)
				{
					body.isKinematic = kinematic;
				}
			}
			else
			{
				CommandKinematicClientRpc(kinematic, OwnerOnlyRpcParams);
			}
		}

		[ClientRpc]
		private void CommandKinematicClientRpc(bool kinematic, ClientRpcParams clientRpcParams = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(3536200176u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in kinematic, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 3536200176u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsOwner && !(body == null))
				{
					body.isKinematic = kinematic;
				}
			}
		}

		public void ServerCommandSeatState(bool seated, Vector3 position, float yaw)
		{
			if (base.IsServer)
			{
				if (base.IsOwner)
				{
					ApplySeatState(seated, position, yaw);
				}
				else
				{
					CommandSeatStateClientRpc(seated, position, yaw, OwnerOnlyRpcParams);
				}
			}
		}

		public void ServerCommandSeatPose(Vector3 position, float yaw)
		{
			if (base.IsServer)
			{
				if (base.IsOwner)
				{
					ApplySeatPose(position, yaw);
				}
				else
				{
					CommandSeatPoseClientRpc(position, yaw, OwnerOnlyRpcParams);
				}
			}
		}

		[ClientRpc]
		private void CommandSeatStateClientRpc(bool seated, Vector3 position, float yaw, ClientRpcParams clientRpcParams = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(2229554145u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in seated, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in position);
				bufferWriter.WriteValueSafe(in yaw, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 2229554145u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsOwner)
				{
					ApplySeatState(seated, position, yaw);
				}
			}
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void CommandSeatPoseClientRpc(Vector3 position, float yaw, ClientRpcParams clientRpcParams = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(1808909869u, clientRpcParams, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in position);
				bufferWriter.WriteValueSafe(in yaw, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 1808909869u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsOwner)
				{
					ApplySeatPose(position, yaw);
				}
			}
		}

		private void ApplySeatState(bool seated, Vector3 position, float yaw)
		{
			if (body == null)
			{
				return;
			}
			if (seated)
			{
				if (!body.isKinematic)
				{
					body.linearVelocity = Vector3.zero;
					body.angularVelocity = Vector3.zero;
				}
				body.useGravity = false;
				body.detectCollisions = false;
				body.isKinematic = true;
				if (capsule != null)
				{
					capsule.enabled = false;
				}
				OwnerYaw = Mathf.Repeat(yaw, 360f);
				OwnerPitch = 0f;
				ownerTargetYaw = OwnerYaw;
				ownerTargetPitch = 0f;
				yawSmoothVelocity = 0f;
				pitchSmoothVelocity = 0f;
				body.rotation = Quaternion.Euler(0f, OwnerYaw, 0f);
				ApplySeatPose(position, yaw);
				UpdateOwnerCamera();
			}
			else
			{
				body.isKinematic = false;
				body.detectCollisions = true;
				body.useGravity = true;
				if (capsule != null)
				{
					capsule.enabled = true;
				}
				ApplyCommandedTeleport(position, yaw);
			}
		}

		internal void OwnerHoldSeatPose(Vector3 position, float yaw)
		{
			if (base.IsOwner && body != null && body.isKinematic)
			{
				ApplySeatPose(position, yaw);
			}
		}

		private void ApplySeatPose(Vector3 position, float yaw)
		{
			if (!(body == null))
			{
				float num = Mathf.DeltaAngle(body.rotation.eulerAngles.y, yaw);
				body.position = position;
				body.rotation = Quaternion.Euler(0f, yaw, 0f);
				if (Mathf.Abs(num) > 0.0001f)
				{
					OwnerYaw = Mathf.Repeat(OwnerYaw + num, 360f);
					ownerTargetYaw = Mathf.Repeat(ownerTargetYaw + num, 360f);
				}
			}
		}

		[ClientRpc]
		private void CommandTeleportClientRpc(Vector3 position, float yaw, ClientRpcParams clientRpcParams = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(3263080122u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in position);
				bufferWriter.WriteValueSafe(in yaw, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 3263080122u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsOwner)
				{
					ApplyCommandedTeleport(position, yaw);
				}
			}
		}

		[ClientRpc]
		private void CommandRagdollRecoveryClientRpc(Vector3 position, float yaw, ClientRpcParams clientRpcParams = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(3434640135u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in position);
				bufferWriter.WriteValueSafe(in yaw, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 3434640135u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsOwner)
				{
					ApplyCommandedTeleport(position, yaw, preserveActiveRagdollWorldPose: true);
				}
			}
		}

		[ClientRpc]
		private void CommandVelocityClientRpc(Vector3 velocity, ClientRpcParams clientRpcParams = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(27103801u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in velocity);
				__endSendClientRpc(ref bufferWriter, 27103801u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsOwner)
				{
					pendingDrivenVelocity = velocity;
					hasPendingDrivenVelocity = true;
				}
			}
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void CommandForceClientRpc(Vector3 force, ClientRpcParams clientRpcParams = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(1427245040u, clientRpcParams, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in force);
				__endSendClientRpc(ref bufferWriter, 1427245040u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsOwner)
				{
					pendingDrivenForce += force;
				}
			}
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void CommandWindDriftClientRpc(Vector3 velocityBias, float ttlSeconds, ClientRpcParams clientRpcParams = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(3838561633u, clientRpcParams, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in velocityBias);
				bufferWriter.WriteValueSafe(in ttlSeconds, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 3838561633u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsOwner)
				{
					AcceptWindDriftCommand(velocityBias, ttlSeconds);
				}
			}
		}

		[ClientRpc]
		private void ClearWindDriftClientRpc(ClientRpcParams clientRpcParams = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(30131882u, clientRpcParams, RpcDelivery.Reliable);
				__endSendClientRpc(ref bufferWriter, 30131882u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsOwner)
				{
					ClearLocalWindDrift();
				}
			}
		}

		private void AcceptWindDriftCommand(Vector3 velocityBias, float ttlSeconds)
		{
			velocityBias.y = 0f;
			ownerWindTargetVelocity = Vector3.ClampMagnitude(velocityBias, 12f);
			ownerWindCommandExpiresAt = Time.unscaledTime + Mathf.Clamp(ttlSeconds, 0.05f, 0.5f);
		}

		private void UpdateWindDriftBias()
		{
			Vector3 vector = ((Time.unscaledTime <= ownerWindCommandExpiresAt) ? ownerWindTargetVelocity : Vector3.zero);
			float num = ((vector.sqrMagnitude > 0.0001f) ? 11f : 14f);
			ownerWindVelocityBias = Vector3.MoveTowards(ownerWindVelocityBias, vector, num * Time.fixedDeltaTime);
			if (vector == Vector3.zero && ownerWindVelocityBias.sqrMagnitude < 0.0001f)
			{
				ownerWindVelocityBias = Vector3.zero;
				ownerWindTargetVelocity = Vector3.zero;
			}
		}

		private void ClearLocalWindDrift()
		{
			ownerWindTargetVelocity = Vector3.zero;
			ownerWindVelocityBias = Vector3.zero;
			ownerWindCommandExpiresAt = float.NegativeInfinity;
		}

		[ClientRpc]
		private void CommandImpulseClientRpc(Vector3 impulse, ClientRpcParams clientRpcParams = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(1364262572u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in impulse);
				__endSendClientRpc(ref bufferWriter, 1364262572u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsOwner && !(body == null) && !body.isKinematic)
				{
					body.AddForce(impulse, ForceMode.VelocityChange);
				}
			}
		}

		[ClientRpc]
		private void CommandRagdollLaunchClientRpc(Vector3 velocityChange)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(2206758168u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in velocityChange);
				__endSendClientRpc(ref bufferWriter, 2206758168u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (!base.IsServer)
				{
					ragdoll?.QueueExternalLaunch(velocityChange);
				}
			}
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void CommandRagdollFieldAccelerationClientRpc(Vector3 acceleration, float speedCap, float durationSeconds, Vector3 boundaryCenter, float boundaryRadius)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(260359526u, clientRpcParams, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in acceleration);
				bufferWriter.WriteValueSafe(in speedCap, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in durationSeconds, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in boundaryCenter);
				bufferWriter.WriteValueSafe(in boundaryRadius, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 260359526u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (!base.IsServer)
				{
					ragdoll?.SetExternalFieldAcceleration(acceleration, speedCap, durationSeconds, boundaryCenter, boundaryRadius);
				}
			}
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void CommandDrivenPoseClientRpc(Vector3 position, Vector3 velocity, ClientRpcParams clientRpcParams = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(4189897486u, clientRpcParams, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in position);
				bufferWriter.WriteValueSafe(in velocity);
				__endSendClientRpc(ref bufferWriter, 4189897486u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsOwner)
				{
					drivenTargetPosition = position;
					drivenTargetVelocity = velocity;
					hasDrivenTarget = true;
				}
			}
		}

		private void ApplyCommandedTeleport(Vector3 position, float yaw)
		{
			ApplyCommandedTeleport(position, yaw, preserveActiveRagdollWorldPose: false);
		}

		private void ApplyCommandedTeleport(Vector3 position, float yaw, bool preserveActiveRagdollWorldPose)
		{
			if (!preserveActiveRagdollWorldPose) ragdoll?.ClearExternalField();
			bool flag = ragdoll != null && ragdoll.BeginRootReanchor();
			yaw = Mathf.Repeat(yaw, 360f);
			body.position = position;
			body.rotation = Quaternion.Euler(0f, yaw, 0f);
			if (!body.isKinematic)
			{
				body.linearVelocity = Vector3.zero;
				body.angularVelocity = Vector3.zero;
			}
			OwnerYaw = yaw;
			OwnerPitch = 0f;
			ownerTargetYaw = yaw;
			ownerTargetPitch = 0f;
			yawSmoothVelocity = 0f;
			pitchSmoothVelocity = 0f;
			ownerWantsCrouch = false;
			ownerCrouchSimulated = false;
			pendingDrivenForce = Vector3.zero;
			hasPendingDrivenVelocity = false;
			hasDrivenTarget = false;
			ClearLocalWindDrift();
			StackContactIsolation.SetPlayerAntiWedge(capsule, active: false);
			RestoreStandingCapsule();
			if (flag & preserveActiveRagdollWorldPose)
			{
				ragdoll.CompleteRootReanchor();
			}
			else if (flag)
			{
				ragdoll.CompleteRootTeleport(position);
			}
			else
			{
				ragdoll?.NotifyTeleported();
			}
			if (networkCrouched.Value)
			{
				networkCrouched.Value = false;
			}
			if (networkStandBlocked.Value)
			{
				networkStandBlocked.Value = false;
			}
			if (networkGrounded.Value)
			{
				networkGrounded.Value = false;
			}
			NetworkTransform component = GetComponent<NetworkTransform>();
			if (component != null && component.IsSpawned)
			{
				component.Teleport(body.position, body.rotation, base.transform.localScale);
			}
			NoteRoyalePoseTeleport();
			UpdateOwnerCamera();
		}

		public void SetMenuInputMode(bool active)
		{
			SetMenuInputMode(active, suppressOwnerView: false);
		}

		public void SetMenuInputMode(bool active, bool suppressOwnerView)
		{
			if (base.IsOwner)
			{
				menuInputMode = active;
				if (!active)
				{
					phoneMenuMovement = false;
				}
				nextInputSendTime = 0f;
				ownerViewSuppressed = suppressOwnerView;
				if (viewCamera != null)
				{
					viewCamera.enabled = !suppressOwnerView;
				}
				if (audioListener != null)
				{
					audioListener.enabled = !suppressOwnerView;
				}
				if (suppressOwnerView)
				{
					EnableSceneAudioListener();
				}
				else
				{
					DisableOtherAudioListeners();
				}
				ApplyOwnerBodyRenderMode();
				if (active)
				{
					ownerWantsCrouch = false;
					Cursor.lockState = CursorLockMode.None;
					Cursor.visible = true;
				}
				else
				{
					LockCursor();
				}
			}
		}

		public void SetFilmModeLocal(bool active)
		{
			if (base.IsOwner && filmModeActive != active)
			{
				filmModeActive = active;
				nextInputSendTime = 0f;
				if (viewCamera != null)
				{
					viewCamera.enabled = !active;
				}
				if (audioListener != null)
				{
					audioListener.enabled = !active;
				}
				ApplyOwnerBodyRenderMode();
				if (active)
				{
					menuInputMode = true;
					ownerWantsCrouch = false;
					Cursor.lockState = CursorLockMode.Locked;
					Cursor.visible = false;
				}
				else if (Cursor.lockState == CursorLockMode.Locked)
				{
					menuInputMode = false;
					LockCursor();
				}
			}
		}

		public void SetFilmCharacterControlLocal(bool characterControl)
		{
			if (base.IsOwner && filmModeActive)
			{
				menuInputMode = !characterControl;
				nextInputSendTime = 0f;
				if (!characterControl)
				{
					ownerWantsCrouch = false;
				}
				Cursor.lockState = CursorLockMode.Locked;
				Cursor.visible = false;
			}
		}

		public void SetOwnerBodyRevealedForRagdoll(bool revealed)
		{
			revealed |= ragdoll && ragdoll.FramePigCharges;
            if (!base.IsOwner || ownerBodyRevealedForRagdoll == revealed)
			{
				return;
			}
			ownerBodyRevealedForRagdoll = revealed;
			ApplyOwnerBodyRenderMode();
			if (ownerArmsRig == null)
			{
				ownerArmsRig = GetComponentInChildren<FirstPersonArmsRig>(includeInactive: true);
			}
			if (ownerArmsRig != null)
			{
				ownerArmsRig.SetViewmodelHidden(revealed);
			}
			int num = LayerMask.NameToLayer("OwnerViewmodel");
			if (viewCamera != null && num >= 0)
			{
				int num2 = 1 << num;
				if (revealed)
				{
					ownerRagdollViewmodelLayerWasVisible = (viewCamera.cullingMask & num2) != 0;
					viewCamera.cullingMask &= ~num2;
				}
				else if (ownerRagdollViewmodelLayerWasVisible)
				{
					ownerRagdollViewmodelLayerWasVisible = false;
					viewCamera.cullingMask |= num2;
				}
			}
		}

		private bool yeetShotBodyVisible;
        private bool broadcastBodyVisible;
        internal void FaceFarmMark(Vector3 target)
        {
            Vector3 direction = target - transform.position - Vector3.up * 1.4f;
            if (direction.sqrMagnitude < .01f) return;
            Vector3 angles = Quaternion.LookRotation(direction).eulerAngles;
            ownerTargetYaw = angles.y;
            ownerTargetPitch = Mathf.Clamp(Mathf.DeltaAngle(0f,angles.x), MinimumLookPitch,MaximumDownPitch);
        }
        private bool broadcastViewInstalled;
        private bool broadcastBodyWasRevealed;

        internal bool CanFrameBroadcast => IsSpawned && IsOwner && !IsDeveloperSpectator &&
            !filmModeActive;

        private int broadcastFeetMask;
        internal void SetBroadcastBodyVisible(bool visible)
        {
            if (visible) broadcastBodyWasRevealed = ownerBodyRevealedForRagdoll;
            if (viewCamera && visible != broadcastBodyVisible)
            {
                if (visible)
                {
                    broadcastFeetMask = viewCamera.cullingMask & LayerMask.GetMask("OwnerFirstPersonFeet");
                    viewCamera.cullingMask &= ~broadcastFeetMask;
                }
                else viewCamera.cullingMask |= broadcastFeetMask;
            }
            broadcastBodyVisible = visible;
            SetOwnerBodyRevealedForRagdoll(visible || broadcastBodyWasRevealed);
            ApplyOwnerBodyRenderMode();
        }

		internal void SetYeetShotBodyVisible(bool visible)
		{
			yeetShotBodyVisible = visible;
			ApplyOwnerBodyRenderMode();
		}

		private void ApplyOwnerBodyRenderMode()
		{
			bool flag = broadcastBodyVisible || yeetShotBodyVisible || (ragdoll && ragdoll.FramePigCharges) || rescuePoseApplied || ownerViewSuppressed || filmModeActive || filmBackgroundBodyVisible || (ownerBodyRevealedForRagdoll && cannonRagdollView);
			for (int i = 0; i < hideForOwner.Length; i++)
			{
				Renderer renderer = hideForOwner[i];
				if (!(renderer == null))
				{
					renderer.shadowCastingMode = (flag ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly);
				}
			}
		}

		public void SetFilmBackgroundBodyVisibleLocal(bool visible)
		{
			if (!base.IsOwner || filmBackgroundBodyVisible == visible)
			{
				return;
			}
			filmBackgroundBodyVisible = visible;
			int num = LayerMask.NameToLayer("OwnerBodyFilmed");
			if (num >= 0)
			{
				if (visible && viewCamera != null)
				{
					viewCamera.cullingMask &= ~(1 << num);
				}
				if (visible && filmedBodyOriginalLayers == null)
				{
					filmedBodyOriginalLayers = new int[hideForOwner.Length];
				}
				for (int i = 0; i < hideForOwner.Length; i++)
				{
					Renderer renderer = hideForOwner[i];
					if (!(renderer == null))
					{
						if (visible)
						{
							filmedBodyOriginalLayers[i] = renderer.gameObject.layer;
							renderer.gameObject.layer = num;
						}
						else if (filmedBodyOriginalLayers != null)
						{
							renderer.gameObject.layer = filmedBodyOriginalLayers[i];
						}
					}
				}
			}
			ApplyOwnerBodyRenderMode();
		}

		public void SetTransitionInputMode(bool active)
		{
			if (base.IsOwner)
			{
				transitionInputMode = active;
				nextInputSendTime = 0f;
				if (active)
				{
					ownerWantsCrouch = false;
					Cursor.lockState = CursorLockMode.Locked;
					Cursor.visible = false;
				}
			}
		}

		public override void OnNetworkDespawn()
		{
			Despawned?.Invoke(this);
			SpawnedPlayers.Remove(this);
			StormPhysicsRegistry.Unregister(body);
			NetworkVariable<bool> networkVariable = networkDeveloperSpectator;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleDeveloperSpectatorChanged));
			if (developerSpectatorPresentationApplied)
			{
				ApplyDeveloperSpectatorState(active: false);
			}
			DisposeAdminPlayerControls();
			ClearLocalWindDrift();
			EndRoyalePoseRelay();
			StackContactIsolation.SetPlayerAntiWedge(capsule, active: false);
			if (base.IsOwner)
			{
				UnbindLocalSettings();
				Cursor.lockState = CursorLockMode.None;
				Cursor.visible = true;
				EnableSceneAudioListener();
			}
			base.OnNetworkDespawn();
		}

		private void DisableOtherAudioListeners()
		{
			AudioListener[] array = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
			foreach (AudioListener audioListener in array)
			{
				if (!(audioListener == null) && !(audioListener == this.audioListener) && audioListener.enabled)
				{
					audioListener.enabled = false;
				}
			}
		}

		private static void EnableSceneAudioListener()
		{
			AudioListener[] array = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
			foreach (AudioListener audioListener in array)
			{
				if (!(audioListener == null) && !(audioListener.GetComponentInParent<PhysicsPlayerController>() != null))
				{
					audioListener.enabled = true;
					break;
				}
			}
		}

		private void Update()
		{
            if (RecoverySling.TickOwner(this)) return;
			if (!base.IsSpawned || !base.IsOwner)
			{
				return;
			}
			if (subscribedSettingsService == null)
			{
				BindLocalSettings();
			}
			Keyboard current = Keyboard.current;
			Mouse current2 = Mouse.current;
			if (IsOnRescueRope && AcceptMachineInput && WasActionPressed(GameBindingAction.Jump, current?.spaceKey))
			{
				HaystackDirector.ActiveLocalDirector?.LeaveRescueRopeOwner();
			}
			else if (AcceptMachineInput && WasActionPressed(GameBindingAction.Jump, current?.spaceKey))
			{
				HaystackDirector.TryFireOccupiedCannonOwner(this);
			}
			if (!menuInputMode && Cursor.lockState != CursorLockMode.Locked && current2 != null && current2.leftButton.wasPressedThisFrame)
			{
				LockCursor();
				return;
			}
			Vector2 vector = ((subscribedSettingsService != null) ? subscribedSettingsService.ReadMovementVector() : ReadFallbackMovement(current));
            var drawDirector = HaystackDirector.ActiveLocalDirector;
            bool runningToWheel = drawDirector && drawDirector.RunningToWheel && !IsCollapsed;
            if (!runningToWheel)wheelDashSpeed=wheelDustDistance=0f;
            if (runningToWheel)
            {
                Vector3 direction = RecoveryMarketFixtures.WheelApproach(transform.position) - transform.position;
                direction.y = 0;
                if (direction.sqrMagnitude > .5f)
                    ownerTargetYaw = Mathf.MoveTowardsAngle(ownerTargetYaw, Quaternion.LookRotation(direction).eulerAngles.y, 300f * Time.deltaTime);
                var local = Quaternion.Euler(0, -OwnerYaw, 0) * direction.normalized;
                vector = direction.sqrMagnitude > .04f ? new Vector2(local.x,local.z) : Vector2.zero;
            }
			bool flag = VehicleCrane.IsPlayerOperating(this) || ClawMachineStation.IsPlayerOperating(this);
			bool flag2 = humanCrane != null && humanCrane.IsMounted;
			if ((flag | flag2) || IsExternallyDriven || (grabController != null && grabController.IsBeingCarried) || HorseNpcItem.IsPlayerRiding(this))
			{
				vector = Vector2.zero;
			}
			ownerMove = (AcceptMovementInput ? vector : Vector2.zero);
            if (RecoveryEngravingMark.CameraBusy) ownerMove = Vector2.zero;
            if (RecoveryViewerGiftActor.DrivenRover)
            {
                ownerTargetYaw = Mathf.Repeat(ownerTargetYaw + ownerMove.x * 92f * Time.deltaTime * (ownerMove.y < 0f ? -1f : 1f), 360f);
                ownerMove = new Vector2(0f, ownerMove.y);
            }
			bool flag3 = false;
			bool flag4 = grabController != null && grabController.IsRotationModifierHeld;
			Vector2 input;
			int num6;
			if (AcceptMachineInput && !flag4 && !IsOnRescueRope && !RiftMouth.LocksCameraLook && !RecoveryEngravingMark.CameraBusy)
			{
				Vector2 vector2 = RapidSweepLocksMouseLook ? Vector2.zero : (current2?.delta.ReadValue() ?? Vector2.zero);
				Vector2 vector3 = ((subscribedSettingsService != null) ? subscribedSettingsService.ReadGamepadLook() : ((Gamepad.current != null) ? Gamepad.current.rightStick.ReadValue() : Vector2.zero));
				Vector2 vector4 = ((subscribedSettingsService != null) ? subscribedSettingsService.ReadSteamCameraDelta() : Vector2.zero);
				float num = 180f * runtimeGamepadLookSensitivity * Time.unscaledDeltaTime;
				float num2 = runtimeMouseSensitivity * runtimeGamepadLookSensitivity;
				float num3 = (runtimeInvertLookY ? 1f : (-1f));
				float num4 = (runtimeInvertGamepadLookY ? 1f : (-1f));
				input = new Vector2(vector2.x * runtimeMouseSensitivity + vector4.x * num2 + vector3.x * num, vector2.y * runtimeMouseSensitivity * num3 + vector4.y * num2 * num4 + vector3.y * num * num4);
#if UNITY_EDITOR
                if(EquipmentFieldTrial.Armed(this))input*=Mathf.Lerp(1f,.70f,EquipmentFieldTrial.AimBlend);
#endif
                if (RecoveryStrawAscension.CameraActive) input = Vector2.zero;
				bool num5;
				if (!(subscribedSettingsService != null))
				{
					if (current2 == null)
					{
						goto IL_0309;
					}
					num5 = current2.leftButton.isPressed;
				}
				else
				{
					num5 = subscribedSettingsService.IsBindingPressed(GameBindingAction.LeftGrab);
				}
				if (!num5 || !AcceptGameplayInput || IsCollapsed || IsExternallyDriven)
				{
					goto IL_0309;
				}
				num6 = ((HaystackDirector.ActiveLocalDirector?.CanFireEquippedLaser(base.OwnerClientId) ?? false) ? 1 : 0);
				goto IL_030a;
			}
			goto IL_0366;
			IL_030a:
			flag3 = (byte)num6 != 0;
			if (flag3)
			{
				ApplyLaserLook(input, Time.unscaledDeltaTime);
			}
			else
			{
                if (RecoveryViewerGiftActor.DrivenRover)
                    RecoveryViewerGiftActor.DrivenRover.RotateDriverView(input);
				else if (!flag)
				{
					if (input.sqrMagnitude > 0f) GetComponent<FarmBroadcastView>()?.ReleaseCourierLook();
					ownerTargetYaw = Mathf.Repeat(ownerTargetYaw + input.x, 360f);
				}
				if (!RecoveryViewerGiftActor.DrivenRover) ownerTargetPitch = Mathf.Clamp(ownerTargetPitch + input.y, MinimumLookPitch, MaximumDownPitch);
			}
			goto IL_0366;
			IL_0366:
			if (!flag3)
			{
				SmoothOwnerLook();
			}
			bool flag5 = ResolveCrouchIntent(false, isGrounded: ProbeGround(), currentlyCrouching: ownerWantsCrouch, currentCapsuleHeight: (capsule != null) ? capsule.height : standingCapsuleHeight, standingHeight: standingCapsuleHeight);
			if (flag5 != ownerWantsCrouch && Time.unscaledTime - lastCrouchIntentChangeAt >= 0.15f)
			{
				ownerWantsCrouch = flag5;
				lastCrouchIntentChangeAt = Time.unscaledTime;
			}
			ownerStandBlockedVisual = !ownerWantsCrouch && !CanUseCapsuleHeight(standingCapsuleHeight);
			UpdateOwnerCameraHeight();
			UpdateOwnerCamera();
			bool sprintKey = IsActionPressed(GameBindingAction.Sprint, current?.leftShiftKey);
            ownerSprint = AcceptMovementInput && !IsOverweight && (DrivingToy || runningToWheel || sprintKey != runtimeAutoSprint);
            if (IsServer && AcceptMovementInput && (ownerMove.sqrMagnitude > .01f || sprintKey))
                HaystackDirector.ActiveServerDirector?.ObserveFarmControls(ownerMove.sqrMagnitude > .01f, sprintKey || (ownerSprint && ownerMove.sqrMagnitude > .01f));
			ownerSprint = TickImpossibleStamina(ownerSprint, vector.sqrMagnitude > 0.01f, Time.deltaTime);
			UpdateOwnerCameraBob(IsAdminFlying ? Vector2.zero : vector, ownerSprint);
			if (AcceptMovementInput && !IsAdminFlying && WasActionPressed(GameBindingAction.Jump, current?.spaceKey))
			{
				ownerJumpSequence++;
				ownerJumpPressedAt = Time.time;
			}
			if (Time.unscaledTime >= nextInputSendTime)
			{
				nextInputSendTime = Time.unscaledTime + 1f / inputSendRate;
				SubmitInputServerRpc(ownerMove, OwnerYaw, OwnerPitch, ownerSprint, ownerWantsCrouch, ownerJumpSequence, ++ownerInputSequence);
			}
			return;
			IL_0309:
			num6 = 0;
			goto IL_030a;
		}

		private void FixedUpdate()
		{
            if (RecoverySling.Controls(this)) return;
			if (!base.IsSpawned || body == null)
			{
				return;
			}
			TickCarryLoad();
			if (TickAdminFlight())
			{
				return;
			}
			if (base.IsServer && !base.IsOwner)
			{
				PushPropsFromRemoteMirrorServer();
				ConsumeRemoteJumpRequestsServer();
				TickRemoteFootstepsServer();
			}
			else
			{
				if (!base.IsOwner)
				{
					return;
				}
				if (networkBodyKinematic.Value != body.isKinematic)
				{
					networkBodyKinematic.Value = body.isKinematic;
				}
				if (body.isKinematic)
				{
					ClearLocalWindDrift();
					grounded = true;
					wasGroundedLastStep = true;
					PublishGroundedState();
					PublishViewState();
					return;
				}
				if (appliedCollapse != networkCollapsed.Value)
				{
					appliedCollapse = networkCollapsed.Value;
					ApplyCollapseConstraints(appliedCollapse);
				}
				if (networkCollapsed.Value)
				{
					ClearLocalWindDrift();
				}
				else
				{
					UpdateWindDriftBias();
				}
				HaystackDirector.ActiveLocalDirector?.RefreshLocalPlayerHaySupport(body.position);
				bool flag = wasGroundedLastStep;
				grounded = ProbeGround();
				if (steepHayUphill.sqrMagnitude > 0f) lastGroundedAt = float.NegativeInfinity;
                else if (grounded)
				{
					lastGroundedAt = Time.time;
				}
				ownerCrouchSimulated = ResolveCrouchIntent(ownerWantsCrouch, ownerCrouchSimulated, grounded, capsule.height, standingCapsuleHeight);
				if (!ownerCrouchSimulated && !CanUseCapsuleHeight(standingCapsuleHeight))
				{
					ownerCrouchSimulated = true;
				}
				ApplyCrouch();
				bool flag2 = IsJumpBlockedByCrouch(networkCrouched.Value, networkStandBlocked.Value, ownerWantsCrouch);
				bool flag3 = grabController != null && grabController.IsBeingCarried;
				bool flag4 = humanCrane != null && humanCrane.IsMounted;
				bool value = networkExternallyDriven.Value;
				bool flag5 = VehicleCrane.IsPlayerOperating(this);
				bool flag6 = flag3 | flag4 | value | flag5;
				if (!flag6 && BlueprintLadder.TickOwner(this, body, AcceptMovementInput ? ownerMove : Vector2.zero, consumedJumpSequence != ownerJumpSequence))
				{
					consumedJumpSequence = ownerJumpSequence;
					grounded = false;
					ApplyUprightController();
					PublishGroundedState();
					PublishViewState();
					return;
				}
				if (!flag6)
				{
					if (grounded && !flag)
					{
						landingMomentumRestoreUntil = Time.time + 0.25f;
						RestoreLandingMomentum();
					}
					else if (grounded && Time.time <= landingMomentumRestoreUntil && ShouldKeepRestoringLandingMomentum())
					{
						RestoreLandingMomentum();
					}
                    var wheelDirector=HaystackDirector.ActiveLocalDirector;
                    if(wheelDirector && wheelDirector.RunningToWheel && AcceptMovementInput && !IsCollapsed && !HorseNpcItem.IsPlayerRiding(this))
                        DashToWheel(wheelDirector);
                    else {
                        wheelDashSpeed=wheelDustDistance=0f;
                        ApplyLocomotion();
                        PredictOwnerPropPush();
                    }
				}
				else
				{
					serverSmoothedMove = Vector2.zero;
					if (flag3)
					{
						consumedJumpSequence = ownerJumpSequence;
					}
				}
				ApplyUprightController();
				ApplyExternalDriveCommands();
				if (!flag3 && consumedJumpSequence != ownerJumpSequence)
				{
					if (flag2)
					{
						consumedJumpSequence = ownerJumpSequence;
					}
					else if (value | flag4 | flag5)
					{
						consumedJumpSequence = ownerJumpSequence;
						if (base.IsServer)
						{
							ConsumeServerDrivenJumpAsHost();
						}
					}
					else if (steepHayUphill.sqrMagnitude > 0f || Time.time - ownerJumpPressedAt > jumpBufferSeconds)
					{
						consumedJumpSequence = ownerJumpSequence;
					}
					else if ((grounded || (Time.time - lastGroundedAt <= jumpCoyoteSeconds && body.linearVelocity.y <= 0.5f)) && Time.time - lastJumpAt >= jumpCooldownSeconds)
					{
						consumedJumpSequence = ownerJumpSequence;
						lastJumpAt = Time.time;
						grabController?.ReleaseWheelbarrowForJumpOwner();
						Vector3 linearVelocity = body.linearVelocity;
						linearVelocity.y = EffectiveJumpVelocity * Mathf.Sqrt(2f); // Double jump height at unchanged gravity.
						body.linearVelocity = linearVelocity;
						grounded = false;
						lastGroundedAt = float.NegativeInfinity;
					}
				}
				TickJetpackOwner(flag6);
				if (!flag6)
				{
					ApplyExtraFallGravity();
				}
				PublishGroundedState();
				PublishViewState();
				playerSfx?.TickServerFootsteps(grounded, ownerMove.sqrMagnitude > 0.01f, ownerCrouchSimulated, ownerSprint, flag6);
				wasGroundedLastStep = grounded;
				if (!grounded)
				{
					airborneVelocity = body.linearVelocity;
					airborneVelocityAt = Time.time;
					airborneHorizontalVelocity = Vector3.ProjectOnPlane(airborneVelocity, Vector3.up);
				}
			}
		}

		public bool TryGetRecentAirborneVelocity(out Vector3 velocity, float maxAgeSeconds = 0.3f)
		{
			velocity = airborneVelocity;
			return Time.time - airborneVelocityAt <= maxAgeSeconds;
		}

		private void PublishViewState()
		{
			if (base.IsSpawned && !(base.NetworkObject == null) && base.NetworkObject.IsSpawned)
			{
				if (!UsesRoyalePoseRelay && Mathf.Abs(Mathf.DeltaAngle(networkYaw.Value, OwnerYaw)) > 0.05f)
				{
					networkYaw.Value = OwnerYaw;
				}
				if (!UsesRoyalePoseRelay && Mathf.Abs(networkPitch.Value - OwnerPitch) > 0.1f)
				{
					networkPitch.Value = OwnerPitch;
				}
				Vector2 vector = ComputeAnimationMove();
				if ((networkAnimationMove.Value - vector).sqrMagnitude > 0.0004f)
				{
					networkAnimationMove.Value = vector;
				}
			}
		}

		private Vector2 ComputeAnimationMove()
		{
			if (IsAdminFlying)
			{
				return Vector2.zero;
			}
			bool flag = IsCrouchedHeight((capsule != null) ? capsule.height : standingCapsuleHeight, standingCapsuleHeight);
			float num = ((ownerSprint && !flag) ? EffectiveSprintSpeed : EffectiveWalkSpeed);
			if (flag)
			{
				num *= crouchedSpeedMultiplier;
			}
			return ownerMove * (num * carryMovementMultiplier / Mathf.Max(0.01f, EffectiveSprintSpeed));
		}

		private void PredictOwnerPropPush()
		{
			if (base.IsServer || capsule == null || ownerMove.sqrMagnitude < 0.01f)
			{
				return;
			}
			float radius = capsule.radius;
			float num = Mathf.Max(capsule.height, radius * 2f);
			Vector3 vector = base.transform.TransformPoint(capsule.center);
			Vector3 vector2 = base.transform.up * Mathf.Max(0f, num * 0.5f - radius);
			int num2 = Physics.OverlapCapsuleNonAlloc(vector - vector2, vector + vector2, radius + 0.06f, mirrorPushOverlaps, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
			Vector3 vector3 = Quaternion.Euler(0f, OwnerYaw, 0f) * new Vector3(ownerMove.x, 0f, ownerMove.y);
			if (vector3.sqrMagnitude < 0.0001f)
			{
				return;
			}
			vector3.Normalize();
			float num3 = (ownerSprint ? EffectiveSprintSpeed : EffectiveWalkSpeed);
			for (int i = 0; i < num2; i++)
			{
				Collider collider = mirrorPushOverlaps[i];
				Rigidbody rigidbody = ((collider != null) ? collider.attachedRigidbody : null);
				HandheldItem handheldItem = ((rigidbody != null) ? rigidbody.GetComponentInParent<HandheldItem>() : null);
				if (!(rigidbody == null) && rigidbody.isKinematic && !(rigidbody == body) && !(handheldItem == null) && handheldItem.IsWorldPickup && !collider.transform.IsChildOf(base.transform) && !Physics.GetIgnoreCollision(capsule, collider) && (!(handheldItem is HayInventoryWorldItem hayInventoryWorldItem) || (!hayInventoryWorldItem.ToolActive && !(collider.GetComponentInParent<AutomationMachinePresentation>() != null))))
				{
					Vector3 vector4 = Vector3.ProjectOnPlane(rigidbody.worldCenterOfMass - vector, Vector3.up);
					if (!(vector4.sqrMagnitude > 0.0001f) || !(Vector3.Dot(vector3, vector4.normalized) < 0.2f))
					{
						float num4 = body.mass / Mathf.Max(0.01f, body.mass + rigidbody.mass);
						rigidbody.position += vector3 * (num3 * Time.fixedDeltaTime * num4);
					}
				}
			}
		}

		private void PushPropsFromRemoteMirrorServer()
		{
			if (capsule == null || !capsule.enabled || body == null)
			{
				return;
			}
			Vector3 position = body.position;
			if (!serverMirrorPushPrimed)
			{
				serverMirrorPushPrimed = true;
				serverMirrorLastPosition = position;
				return;
			}
			float num = Mathf.Max(0.0001f, Time.fixedDeltaTime);
			Vector3 b = (position - serverMirrorLastPosition) / num;
			serverMirrorLastPosition = position;
			serverMirrorVelocity = Vector3.Lerp(serverMirrorVelocity, b, 0.5f);
			Vector3 vector = Vector3.ProjectOnPlane(serverMirrorVelocity, Vector3.up);
			if (!networkExternallyDriven.Value && !networkBodyKinematic.Value)
			{
				Vector3 vector2 = Quaternion.Euler(0f, serverYaw, 0f) * new Vector3(serverMove.x, 0f, serverMove.y) * (serverSprint ? EffectiveSprintSpeed : EffectiveWalkSpeed);
				if (vector2.sqrMagnitude > vector.sqrMagnitude)
				{
					vector = vector2;
				}
			}
			if (vector.sqrMagnitude < 0.09f)
			{
				return;
			}
			float radius = capsule.radius;
			float num2 = Mathf.Max(capsule.height, radius * 2f);
			Vector3 vector3 = base.transform.TransformPoint(capsule.center);
			Vector3 vector4 = base.transform.up * Mathf.Max(0f, num2 * 0.5f - radius);
			int num3 = Physics.OverlapCapsuleNonAlloc(vector3 - vector4, vector3 + vector4, radius + 0.06f, mirrorPushOverlaps, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num3; i++)
			{
				Collider collider = mirrorPushOverlaps[i];
				Rigidbody rigidbody = ((collider != null) ? collider.attachedRigidbody : null);
				if (!(rigidbody == null) && !rigidbody.isKinematic && !(rigidbody == body) && !collider.transform.IsChildOf(base.transform) && !Physics.GetIgnoreCollision(capsule, collider) && !(rigidbody.GetComponent<PhysicsPlayerController>() != null))
				{
					Vector3 vector5 = Vector3.ProjectOnPlane(rigidbody.worldCenterOfMass - vector3, Vector3.up);
					if (vector5.sqrMagnitude < 0.0001f)
					{
						vector5 = vector;
					}
					vector5.Normalize();
					float num4 = Vector3.Dot(vector - Vector3.ProjectOnPlane(rigidbody.linearVelocity, Vector3.up), vector5);
					if (!(num4 <= 0.05f))
					{
						float num5 = body.mass / Mathf.Max(0.01f, body.mass + rigidbody.mass);
						float num6 = Mathf.Min(num4, 6f) * num5 * Mathf.Clamp01(12f * num) * 1f;
						rigidbody.AddForceAtPosition(vector5 * (num6 * rigidbody.mass), collider.ClosestPoint(vector3), ForceMode.Impulse);
					}
				}
			}
		}

		private void ConsumeRemoteJumpRequestsServer()
		{
			if (serverConsumedJumpSequence != ownerJumpSequence)
			{
				if (IsJumpBlockedByCrouch(networkCrouched.Value, networkStandBlocked.Value, serverCrouch))
				{
					serverConsumedJumpSequence = ownerJumpSequence;
				}
				else if (LadderItem.IsPlayerClimbingServer(this) || IndoorStageRope.IsPlayerClimbingServer(this))
				{
					serverConsumedJumpSequence = ownerJumpSequence;
					if (LadderItem.TryJumpOffServer(this, EffectiveJumpVelocity))
					{
						_ = 1;
					}
					else
						IndoorStageRope.TryJumpOffServer(this, EffectiveJumpVelocity);
				}
				else if (humanCrane != null && humanCrane.IsMountedServer)
				{
					serverConsumedJumpSequence = ownerJumpSequence;
					humanCrane.TryJumpDismountServer(EffectiveJumpVelocity);
				}
				else
				{
					serverConsumedJumpSequence = ownerJumpSequence;
				}
			}
		}

		private void ConsumeServerDrivenJumpAsHost()
		{
			if (LadderItem.IsPlayerClimbingServer(this) || IndoorStageRope.IsPlayerClimbingServer(this))
			{
				if (LadderItem.TryJumpOffServer(this, EffectiveJumpVelocity))
				{
					_ = 1;
				}
				else
					IndoorStageRope.TryJumpOffServer(this, EffectiveJumpVelocity);
			}
			else if (humanCrane != null && humanCrane.IsMountedServer)
			{
				humanCrane.TryJumpDismountServer(EffectiveJumpVelocity);
			}
		}

		private void TickRemoteFootstepsServer()
		{
			bool beingCarried = networkExternallyDriven.Value || (grabController != null && grabController.IsBeingCarriedServer) || (humanCrane != null && humanCrane.IsMountedServer) || VehicleCrane.IsPlayerOperating(this);
			playerSfx?.TickServerFootsteps(networkGrounded.Value, serverMove.sqrMagnitude > 0.01f, networkCrouched.Value, serverSprint, beingCarried);
		}

		private void PublishGroundedState()
		{
			if (base.IsSpawned && !(base.NetworkObject == null) && base.NetworkObject.IsSpawned && networkGrounded.Value != grounded)
			{
				networkGrounded.Value = grounded;
			}
		}

		private void LateUpdate()
		{
            if (RecoverySling.Controls(this)) return;
            if (!broadcastViewInstalled && IsSpawned && IsOwner)
            {
                broadcastViewInstalled = true;
                gameObject.AddComponent<FarmBroadcastView>();
            }
			if (base.IsSpawned)
			{
				ApplyAdminVisibility(IsAdminHiddenFromLocalViewer || IsDeveloperSpectator);
			}
			if (base.IsSpawned && base.IsOwner)
			{
				UpdateOwnerCamera();
			}
			if (base.IsSpawned && !base.IsOwner)
			{
				ApplyRoyalePose();
				base.transform.rotation = Quaternion.Euler(0f, ObservedViewYaw, 0f);
			}
			UpdateBodyCrouchVisual();
			ApplyRescuePoseLocal();
		}

		[ServerRpc(Delivery = RpcDelivery.Unreliable)]
		private void SubmitInputServerRpc(Vector2 move, float yaw, float pitch, bool sprint, bool crouch, int jumpSequence, uint sequence)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				if (base.OwnerClientId != networkManager.LocalClientId)
				{
					if (networkManager.LogLevel <= LogLevel.Normal)
					{
						Debug.LogError("Only the owner can invoke a ServerRpc that requires ownership!");
					}
					return;
				}
				ServerRpcParams serverRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendServerRpc(2843855537u, serverRpcParams, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in move);
				bufferWriter.WriteValueSafe(in yaw, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in pitch, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in sprint, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in crouch, default(FastBufferWriter.ForPrimitives));
				BytePacker.WriteValueBitPacked(bufferWriter, jumpSequence);
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				__endSendServerRpc(ref bufferWriter, 2843855537u, serverRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (IsNewerSequence(sequence, lastServerInputSequence) && IsFinite(move.x) && IsFinite(move.y) && IsFinite(yaw) && IsFinite(pitch))
				{
					lastServerInputSequence = sequence;
					serverMove = Vector2.ClampMagnitude(move, 1f);
					serverYaw = Mathf.Repeat(yaw, 360f);
					serverPitch = Mathf.Clamp(pitch, MinimumLookPitch, MaximumDownPitch);
					serverSprint = sprint;
                    if (!IsOwner && (serverMove.sqrMagnitude > .01f || sprint))
                        HaystackDirector.ForClient(OwnerClientId, server: true)?.ObserveFarmControls(serverMove.sqrMagnitude > .01f, sprint);
                    serverCrouch = false;
					ownerJumpSequence = jumpSequence;
				}
			}
		}

		private static bool IsJumpBlockedByCrouch(bool crouched, bool standBlocked, bool crouchRequested)
		{
			return crouched | standBlocked | crouchRequested;
		}

		private static bool ResolveCrouchIntent(bool requested, bool currentlyCrouching, bool isGrounded, float currentCapsuleHeight, float standingHeight)
		{
			if (!requested)
			{
				return false;
			}
			return (currentlyCrouching || (standingHeight > 0f && currentCapsuleHeight < standingHeight - 0.01f)) | isGrounded;
		}

		[ClientRpc]
		private void InitializeSpawnViewClientRpc(float yaw)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(344617500u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in yaw, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 344617500u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsOwner && IsFinite(yaw))
				{
					OwnerYaw = Mathf.Repeat(yaw, 360f);
					OwnerPitch = 0f;
					ownerTargetYaw = OwnerYaw;
					ownerTargetPitch = OwnerPitch;
					UpdateOwnerCamera();
				}
			}
		}

        float wheelDashSpeed, wheelDustDistance;
        Vector3 wheelCorner, wheelEntrance, wheelRoutePosition;
        int wheelLeg;
        internal bool ArrivedAtWheel => wheelDashSpeed > 0f && wheelLeg == 3 &&
            Vector3.ProjectOnPlane(body.position - RecoveryMarketFixtures.DrawStand, Vector3.up).sqrMagnitude <= .5f * .5f;
        ParticleSystem wheelDust;
        float wheelDustHeight, wheelDustFoot;
        void MeasureWheelRunner(Vector3 foot)
        {
            wheelDustHeight=standingCapsuleHeight;
            wheelDustFoot=0f;
            var actor=GetComponentInChildren<NativeMolePlayer>(true);
            var skin=actor?actor.GetComponent<SkinnedMeshRenderer>():null;
            if(!skin || !skin.sharedMesh)return;
            var pose=new Mesh();
            skin.BakeMesh(pose);
            float bottom=float.PositiveInfinity,top=float.NegativeInfinity;
            foreach(var vertex in pose.vertices){
                float y=skin.transform.TransformPoint(vertex).y;
                bottom=Mathf.Min(bottom,y);
                top=Mathf.Max(top,y);
            }
            Destroy(pose);
            if(top>bottom){
                wheelDustHeight=top-bottom;
                wheelDustFoot=bottom-foot.y;
            }
        }
        static Material wheelDustMaterial;
        static Material SoftWheelDust()
        {
            if(wheelDustMaterial)return wheelDustMaterial;
            const int size=96;
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,true);
            texture.wrapMode=TextureWrapMode.Clamp;
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                float u=(x+.5f)/size, v=(y+.5f)/size;
                float coarse=Mathf.PerlinNoise(2.3f+u*4.8f,7.1f+v*4.8f);
                float detail=Mathf.PerlinNoise(u*13.7f,v*13.7f);
                float radial=new Vector2(u-.5f,v-.5f).magnitude*2;
                float density=Mathf.SmoothStep(0,1,Mathf.Clamp01((.82f+.39f*(coarse-.5f)+.14f*(detail-.5f)-radial)*4.4f));
                float shade=.82f+.18f*coarse;
                pixels[y*size+x]=new Color(shade,shade,shade,density*(.50f+.50f*detail));
            }
            texture.SetPixels32(pixels);texture.Apply(true,true);
            wheelDustMaterial=new Material(Shader.Find("Sprites/Default")){mainTexture=texture};
            return wheelDustMaterial;
        }
        bool wheelDustLeft;
        void TrailWheelDust(Vector3 from,Vector3 to)
        {
            if(!wheelDust){
                var dust=new GameObject("Wheel dash dust");dust.transform.SetParent(transform,false);
                wheelDust=dust.AddComponent<ParticleSystem>();
                wheelDust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=wheelDust.main;main.simulationSpace=ParticleSystemSimulationSpace.World;
                main.maxParticles=768; main.startSpeed=0;main.scalingMode=ParticleSystemScalingMode.Shape;
                var emission=wheelDust.emission;emission.enabled=false;
                var shape=wheelDust.shape;shape.enabled=false;
                var render=dust.GetComponent<ParticleSystemRenderer>();
                render.renderMode=ParticleSystemRenderMode.Billboard;
                render.sharedMaterial=SoftWheelDust();
                var sizes=wheelDust.sizeOverLifetime;sizes.enabled=true;
                sizes.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.80f,1,1.17f));
                var fade=wheelDust.colorOverLifetime;fade.enabled=true;
                var opacity=new Gradient();
                opacity.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                    new[]{new GradientAlphaKey(.75f,0),new GradientAlphaKey(1,.17f),new GradientAlphaKey(.77f,.65f),new GradientAlphaKey(0,1)});
                fade.color=opacity;
                wheelDust.Play();
            }
            Vector3 path=to-from;
            float length=path.magnitude;
            if(length<.001f)return;
            Vector3 across=Vector3.Cross(Vector3.up,path).normalized;
            var random=wheelDustRandom;
            // Carry the untravelled distance to the next footfall across physics ticks.
            for(;wheelDustDistance<length;wheelDustDistance+=wheelDustHeight*Mathf.Lerp(.10f,.19f,(float)random.NextDouble())){
                wheelDustLeft=!wheelDustLeft;
                float side=wheelDustLeft?1f:-1f;
                var foot=from+path*(wheelDustDistance/length)+Vector3.up*wheelDustFoot+across*(side*.12f*wheelDustHeight);
                int count=random.Next(3,6);
                for(int i=0;i<count;i++){
                    float sample=(float)random.NextDouble();
                    float life=i==0?Mathf.Lerp(.57f,.79f,sample):Mathf.Lerp(.32f,.68f,sample);
                    float scale=i==0?Mathf.Lerp(.92f,1.14f,sample):Mathf.Lerp(.15f,.68f,(float)random.NextDouble());
                    float loft=i==0?Mathf.Lerp(.88f,1.02f,(float)random.NextDouble()):Mathf.Lerp(.20f,.79f,(float)random.NextDouble());
                    float h=wheelDustHeight;
                    float start=i==0?Mathf.Lerp(.24f,.34f,sample):.055f+.10f*(float)random.NextDouble();
                    var puff=new ParticleSystem.EmitParams();
                    puff.position=foot+h*(Vector3.up*start+across*((float)random.NextDouble()-.5f)*.18f);
                    puff.velocity=h*(Vector3.up*(loft-start-.40f*scale)/(.76f*life)
                        +across*(side*.45f+((float)random.NextDouble()-.5f)*1.35f)-path.normalized*.18f);
                    puff.startSize=h*scale;puff.startLifetime=life;
                    puff.rotation=360f*(float)random.NextDouble();puff.angularVelocity=110f*((float)random.NextDouble()-.5f);
                    puff.startColor=Color.Lerp(new Color(.74f,.65f,.52f,.80f),new Color(.96f,.91f,.79f,.90f),(float)random.NextDouble());
                    wheelDust.Emit(puff,1);
                }
            }
            wheelDustDistance-=length;
        }
        readonly System.Random wheelDustRandom=new System.Random();
        void DashToWheel(HaystackDirector director)
        {
            var shop=RecoveryMarketFixtures.Lever.parent;
            var start=body.position;
            var goal=RecoveryMarketFixtures.DrawStand;
            // Plan in the ground plane, entering between the two front posts.
            var flat=wheelDashSpeed > 0f ? wheelRoutePosition : start;flat.y=goal.y;
            if(wheelDashSpeed<=0){
                MeasureWheelRunner(start);
                var local=shop.InverseTransformPoint(flat);
                wheelEntrance=shop.TransformPoint(new Vector3(0,0,-3.2f));wheelEntrance.y=goal.y;
                wheelCorner=shop.TransformPoint(new Vector3(local.x<0?-4.2f:4.2f,0,-3.2f));wheelCorner.y=goal.y;
                wheelLeg=local.z < -2.7f?1:0;
                float route=(wheelLeg==0?Vector3.Distance(flat,wheelCorner)+Vector3.Distance(wheelCorner,wheelEntrance):Vector3.Distance(flat,wheelEntrance))+Vector3.Distance(wheelEntrance,goal);
                wheelDashSpeed=Mathf.Max(12f,route/1.72f);
            }
            float budget=wheelDashSpeed*Time.fixedDeltaTime;
            while(budget>0 && wheelLeg<3){
                var end=wheelLeg==0?wheelCorner:wheelLeg==1?wheelEntrance:goal;
                float distance=Vector3.Distance(flat,end);
                flat=Vector3.MoveTowards(flat,end,budget);budget-=distance;
                if(budget>=0)wheelLeg++;
            }
            wheelRoutePosition=flat;
            float floor=goal.y;
            TerrainSandService.TryGetTerrainHeight(flat,out floor);
            flat.y=Mathf.Max(floor,director.ClearingSurface(flat))+.12f;
            if(Vector3.ProjectOnPlane(flat-goal,Vector3.up).sqrMagnitude<5f)flat.y=Mathf.Max(flat.y,goal.y+.08f);
            var forward=Vector3.ProjectOnPlane(flat-start,Vector3.up);
            if (wheelLeg == 3)
            {
                forward = Vector3.ProjectOnPlane(RecoveryMarketFixtures.Lever.position - goal, Vector3.up);
                ownerTargetYaw = OwnerYaw = Quaternion.LookRotation(forward).eulerAngles.y;
                yawSmoothVelocity = 0f;
            }
            else if(forward.sqrMagnitude>.001f)ownerTargetYaw=Quaternion.LookRotation(forward).eulerAngles.y;
            body.linearVelocity=Vector3.zero;body.position=flat;
            TrailWheelDust(start,flat);
        }
		private void ApplyLocomotion()
		{
			float t = 1f - Mathf.Exp((0f - movementInputSharpness) * Time.fixedDeltaTime);
			serverSmoothedMove = Vector2.Lerp(serverSmoothedMove, ownerMove, t);
			Vector3 vector = Quaternion.Euler(0f, OwnerYaw, 0f) * new Vector3(serverSmoothedMove.x, 0f, serverSmoothedMove.y);
			bool flag = IsCrouchedHeight(capsule.height, standingCapsuleHeight);
			float num = ((ownerSprint && !flag) ? EffectiveSprintSpeed : EffectiveWalkSpeed);
			if (flag)
			{
				num *= crouchedSpeedMultiplier;
			}
			Vector3 vector2 = vector * (num * carryMovementMultiplier);
			vector2 -= steepHayUphill * Mathf.Max(0f, Vector3.Dot(vector2, steepHayUphill));
            vector2 += ownerWindVelocityBias;
			Vector3 vector3 = Vector3.zero;
			bool flag2 = false;
			if (grounded && groundedOn != null && Time.time - lastJumpAt > 0.15f)
			{
				AutomationMachinePresentation componentInParent = groundedOn.GetComponentInParent<AutomationMachinePresentation>();
				if (componentInParent != null)
				{
					vector3 = componentInParent.RiderVelocity;
					flag2 = true;
				}
			}
			if (flag2 || vector3.sqrMagnitude > 0f || previousGroundSupportVelocity.sqrMagnitude > 0f)
			{
				Vector3 linearVelocity = body.linearVelocity;
				Vector3 vector4 = RebaseGroundSupportVelocity(linearVelocity, previousGroundSupportVelocity, vector3);
				float y = ResolveGroundSupportVerticalVelocity(linearVelocity.y, previousGroundSupportVelocity.y, vector3.y, flag2, Time.time - lastJumpAt <= 0.15f);
				body.linearVelocity = new Vector3(vector4.x, y, vector4.z);
			}
			previousGroundSupportVelocity = vector3;
			vector2 += Vector3.ProjectOnPlane(vector3, Vector3.up);
			if (grounded && HayInventoryWorldItem.TryGetPlayerBeltVelocity(groundedOn, body.position, out var velocity))
			{
				vector2 += Vector3.ProjectOnPlane(velocity, Vector3.up);
			}
			Vector3 vector5 = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
			Vector3 vector6 = vector2 - vector5;
			bool flag3 = vector2.sqrMagnitude < 0.01f || Vector3.Dot(vector2, vector5) <= 0f;
			float num2 = ((!grounded && !DrivingToy) ? ((flag3 ? (groundDeceleration * 0.6f) : airAcceleration) * airControl) : (flag3 ? groundDeceleration : groundAcceleration));
			if (grounded && SlipperySurfaceModifier.TryGetPlayerBrakingMultiplier(groundedOn, out var multiplier))
			{
				num2 *= SlipperySurfaceModifier.ResolveAccelerationMultiplier(multiplier, vector2, vector5);
			}
			Vector3 force = Vector3.ClampMagnitude(vector6 / Time.fixedDeltaTime, num2);
			body.AddForce(force, ForceMode.Acceleration);
		}

		internal static float ResolveGroundSupportVerticalVelocity(float velocity, float previousSupport, float currentSupport, bool riding, bool jumped)
		{
			if (!jumped)
			{
				if (!riding)
				{
					return velocity - previousSupport;
				}
				return currentSupport;
			}
			return velocity;
		}

		internal static Vector3 RebaseGroundSupportVelocity(Vector3 bodyVelocity, Vector3 previousSupportVelocity, Vector3 currentSupportVelocity)
		{
			return Vector3.ProjectOnPlane(bodyVelocity, Vector3.up) - Vector3.ProjectOnPlane(previousSupportVelocity, Vector3.up) + Vector3.ProjectOnPlane(currentSupportVelocity, Vector3.up);
		}

		private void RestoreLandingMomentum()
		{
			Vector3 vector = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
			Vector3 vector2 = airborneHorizontalVelocity;
			float b = Mathf.Max(EffectiveSprintSpeed, vector.magnitude);
			float num = Mathf.Min(vector2.magnitude, b);
			if (!(num <= vector.magnitude + 0.01f))
			{
				Vector3 vector3 = vector2.normalized * num;
				body.linearVelocity = new Vector3(vector3.x, body.linearVelocity.y, vector3.z);
			}
		}

		private bool ShouldKeepRestoringLandingMomentum()
		{
			if (ownerMove.sqrMagnitude <= 0.01f)
			{
				return false;
			}
			return Vector3.Dot(Quaternion.Euler(0f, OwnerYaw, 0f) * new Vector3(ownerMove.x, 0f, ownerMove.y), airborneHorizontalVelocity) > 0f;
		}

		private void ApplyUprightController()
		{
			if (!networkCollapsed.Value)
			{
				Vector3 vector = Vector3.Cross(base.transform.up, Vector3.up);
				Vector3 vector2 = Vector3.ProjectOnPlane(body.angularVelocity, Vector3.up);
				body.AddTorque(vector * uprightSpring - vector2 * uprightDamping, ForceMode.Acceleration);
				Vector3 angularVelocity = body.angularVelocity;
				angularVelocity.y = 0f;
				body.angularVelocity = angularVelocity;
				body.MoveRotation(Quaternion.Euler(0f, OwnerYaw, 0f));
			}
		}

		private void ApplyExternalDriveCommands()
		{
			if (hasPendingDrivenVelocity)
			{
				hasPendingDrivenVelocity = false;
				body.linearVelocity = pendingDrivenVelocity;
			}
			if (pendingDrivenForce.sqrMagnitude > 0f)
			{
				body.AddForce(pendingDrivenForce, ForceMode.Force);
				pendingDrivenForce = Vector3.zero;
			}
			if (hasDrivenTarget)
			{
				hasDrivenTarget = false;
				Vector3 vector = drivenTargetPosition - body.position;
				body.linearVelocity = drivenTargetVelocity + vector * 12f;
			}
		}

		private void NoteHeldBodiesForGroundGrace()
		{
			if (!(grabController == null))
			{
				if (grabController.TryGetGripObjectForGround(HandSide.Left, out var gripObject))
				{
					NoteRecentlyHeld(gripObject);
				}
				if (grabController.TryGetGripObjectForGround(HandSide.Right, out var gripObject2))
				{
					NoteRecentlyHeld(gripObject2);
				}
				if (grabController.TryGetOwnerHeldItemContact(HandSide.Left, out var point, out var normal, out var itemTransform))
				{
					NoteRecentlyHeld(itemTransform);
				}
				if (grabController.TryGetOwnerHeldItemContact(HandSide.Right, out normal, out point, out var itemTransform2))
				{
					NoteRecentlyHeld(itemTransform2);
				}
			}
		}

		private void NoteRecentlyHeld(Transform held)
		{
			if (held == null)
			{
				return;
			}
			Transform root = held.root;
			int num = -1;
			for (int i = 0; i < recentlyHeldRoots.Length; i++)
			{
				if (recentlyHeldRoots[i] == root)
				{
					num = i;
					break;
				}
				if (num < 0 && (recentlyHeldRoots[i] == null || Time.time - recentlyHeldTimes[i] > 0.5f))
				{
					num = i;
				}
			}
			if (num < 0)
			{
				num = 0;
			}
			recentlyHeldRoots[num] = root;
			recentlyHeldTimes[num] = Time.time;
		}

		private bool IsRecentlyHeldGround(Collider candidate)
		{
			Transform transform = ((candidate.attachedRigidbody != null) ? candidate.attachedRigidbody.transform.root : candidate.transform.root);
			for (int i = 0; i < recentlyHeldRoots.Length; i++)
			{
				if (recentlyHeldRoots[i] == transform && Time.time - recentlyHeldTimes[i] <= 0.5f)
				{
					return true;
				}
			}
			return false;
		}

		private static readonly float MaxHayGrade = Mathf.Tan(41f * Mathf.Deg2Rad);
        private Vector3 steepHayUphill;

        private bool ProbeGround()
		{
			steepHayUphill = Vector3.zero;
            NoteHeldBodiesForGroundGrace();
			groundedOn = null;
			Bounds bounds = capsule.bounds;
			var heap = HaystackDirector.ActiveLocalDirector?.PhysicsHay;
            Vector3 foot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            if (!DrivingToy && heap != null && heap.TryCellAt(foot, out _, out _) && heap.HayDepth(foot) > HayHeightfield.RayHayDepth &&
                Mathf.Abs(heap.SurfaceHeight(foot) - foot.y) < .65f)
            {
                const float sample = .3f;
                Vector3 rise = new Vector3(
                    heap.SurfaceHeight(foot + Vector3.right * sample) - heap.SurfaceHeight(foot - Vector3.right * sample), 0f,
                    heap.SurfaceHeight(foot + Vector3.forward * sample) - heap.SurfaceHeight(foot - Vector3.forward * sample));
                if (rise.magnitude >= 2f * sample * MaxHayGrade)
                    steepHayUphill = rise.normalized;
            }
            float num = Mathf.Min(groundProbeRadius, bounds.extents.x * 0.92f, bounds.extents.z * 0.92f);
			int num2 = Physics.SphereCastNonAlloc(new Vector3(bounds.center.x, bounds.min.y + num + 0.06f, bounds.center.z), num, Vector3.down, groundHits, groundProbeDistance, groundLayers, QueryTriggerInteraction.Ignore);
			float num3 = minimumGroundNormalDot;
			float num4 = float.PositiveInfinity;
			for (int i = 0; i < num2; i++)
			{
				RaycastHit raycastHit = groundHits[i];
				Collider collider = raycastHit.collider;
				if (!(collider == null) && !(collider == capsule) && !collider.transform.IsChildOf(base.transform) && !IsRecentlyHeldGround(collider) && !Physics.GetIgnoreCollision(capsule, collider))
				{
					float num5 = Vector3.Dot(raycastHit.normal, Vector3.up);
					if (!(num5 < minimumGroundNormalDot) && !(num5 < num3 - 0.0001f) && (!(Mathf.Abs(num5 - num3) <= 0.0001f) || !(raycastHit.distance >= num4)))
					{
						num3 = num5;
						num4 = raycastHit.distance;
						groundedOn = collider;
					}
				}
			}
			return groundedOn != null;
		}

		private void ApplyCrouch()
		{
			if (ragdollActive || networkCollapsed.Value)
			{
				return;
			}
			float target = (ownerCrouchSimulated ? crouchedCapsuleHeight : standingCapsuleHeight);
			float num = Mathf.MoveTowards(capsule.height, target, crouchTransitionSpeed * Time.fixedDeltaTime);
			bool flag = (!ownerWantsCrouch && ownerCrouchSimulated && !CanUseCapsuleHeight(standingCapsuleHeight)) || (num > capsule.height && !CanUseCapsuleHeight(num));
			StackContactIsolation.SetPlayerAntiWedge(capsule, flag);
			if (networkStandBlocked.Value != flag)
			{
				networkStandBlocked.Value = flag;
			}
			if (flag)
			{
				if (!networkCrouched.Value)
				{
					networkCrouched.Value = true;
				}
				return;
			}
			float num2 = standingCapsuleCenter.y - standingCapsuleHeight * 0.5f;
			capsule.height = num;
			Vector3 center = standingCapsuleCenter;
			center.y = num2 + num * 0.5f;
			capsule.center = center;
			bool flag2 = ownerCrouchSimulated || num < standingCapsuleHeight - 0.01f;
			if (networkCrouched.Value != flag2)
			{
				networkCrouched.Value = flag2;
			}
		}

		private void ApplyExtraFallGravity()
		{
			if (JetpackThrustingOwner)
			{
				return;
			}
			if (!grounded)
			{
				HaystackDirector haystackDirector = HaystackDirector.ForClient(base.OwnerClientId, base.IsServer);
				if ((object)haystackDirector != null && haystackDirector.StreamerMoonJumps)
				{
					body.AddForce(Physics.gravity * -0.65f, ForceMode.Acceleration);
					return;
				}
			}
			if (!grounded && BalloonMovementPolicy.GravityScale(HaystackDirector.ForClient(base.OwnerClientId, base.IsServer)?.GetEquippedTool(base.OwnerClientId) ?? HayTool.Hands) < 1f)
			{
				body.AddForce(Physics.gravity * -0.7f, ForceMode.Acceleration);
			}
			else if (!grounded && !(fallGravityMultiplier <= 1f) && !(body.linearVelocity.y >= 0f))
			{
				body.AddForce(Physics.gravity * (fallGravityMultiplier - 1f), ForceMode.Acceleration);
			}
		}

		private bool CanUseCapsuleHeight(float height)
		{
			if (capsule == null || height <= capsule.height + 0.0001f)
			{
				return true;
			}
			Vector3 lossyScale = base.transform.lossyScale;
			float num = Mathf.Max(0.0001f, Mathf.Abs(lossyScale.y));
			float num2 = capsule.radius * Mathf.Max(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.z));
			float num3 = Mathf.Max(capsule.height * num, num2 * 2f);
			float num4 = Mathf.Max(height * num, num2 * 2f) - num3;
			if (num4 <= 0.0001f)
			{
				return true;
			}
			Vector3 normalized = base.transform.up.normalized;
			Vector3 vector = base.transform.TransformPoint(capsule.center);
			float num5 = Mathf.Max(0f, num3 * 0.5f - num2);
			Vector3 origin = vector + normalized * num5;
			float num6 = Mathf.Max(0.01f, Physics.defaultContactOffset);
			float radius = Mathf.Max(0.01f, num2 - Mathf.Min(num2 * 0.04f, num6));
			float maxDistance = num4 + num6 * 2f;
			int num7 = Physics.SphereCastNonAlloc(origin, radius, normalized, standClearanceHits, maxDistance, groundLayers, QueryTriggerInteraction.Ignore);
			Transform transform = null;
			if (humanCrane != null && humanCrane.TryGetMountedRiderPlayer(out var rider))
			{
				transform = rider.transform;
			}
			for (int i = 0; i < num7; i++)
			{
				Collider collider = standClearanceHits[i].collider;
				if (!(collider == null) && !(collider == capsule) && !collider.transform.IsChildOf(base.transform) && (!(transform != null) || !collider.transform.IsChildOf(transform)))
				{
					return false;
				}
			}
			return true;
		}

		private static bool IsCrouchedHeight(float currentHeight, float standingHeight)
		{
			if (standingHeight > 0f)
			{
				return currentHeight < standingHeight - 0.01f;
			}
			return false;
		}

		private void SmoothOwnerLook()
		{
			if (lookSmoothingTime <= 0.0001f)
			{
				OwnerYaw = ownerTargetYaw;
				OwnerPitch = ownerTargetPitch;
			}
			else
			{
				float deltaTime = Mathf.Max(0.0001f, Time.unscaledDeltaTime);
				OwnerYaw = Mathf.Repeat(Mathf.SmoothDampAngle(OwnerYaw, ownerTargetYaw, ref yawSmoothVelocity, lookSmoothingTime, float.PositiveInfinity, deltaTime), 360f);
				OwnerPitch = Mathf.SmoothDampAngle(OwnerPitch, ownerTargetPitch, ref pitchSmoothVelocity, lookSmoothingTime, float.PositiveInfinity, deltaTime);
			}
		}

		private void UpdateOwnerCamera()
		{
			if (!ownerBodyRevealedForRagdoll && !rescuePoseApplied && !(cameraPivot == null))
			{
				float y = Mathf.DeltaAngle(base.transform.eulerAngles.y, OwnerYaw);
				cameraPivot.localRotation = Quaternion.Euler(OwnerPitch, y, 0f);
			}
		}

		private void UpdateOwnerCameraHeight()
		{
			if (!ownerBodyRevealedForRagdoll && !rescuePoseApplied && !(cameraPivot == null))
			{
				float b = (OwnerVisualCrouch ? crouchedEyeHeight : standingCameraLocalPosition.y);
				float t = 1f - Mathf.Exp((0f - crouchCameraSharpness) * Time.unscaledDeltaTime);
				Vector3 localPosition = cameraPivot.localPosition;
				localPosition.x = standingCameraLocalPosition.x;
				localPosition.y = Mathf.Lerp(localPosition.y, b, t);
				localPosition.z = standingCameraLocalPosition.z;
				cameraPivot.localPosition = localPosition;
			}
		}

		private void UpdateOwnerCameraBob(Vector2 moveInput, bool sprinting)
		{
			if (!ownerBodyRevealedForRagdoll && !rescuePoseApplied && !(viewCamera == null) && !(cameraPivot == null))
			{
				cameraBobPhase = 0f;
				cameraBobOffset = Vector3.zero;
				cameraBobRoll = 0f;
				viewCamera.transform.localPosition = restingViewCameraLocalPosition;
				viewCamera.transform.localRotation = Quaternion.identity;
			}
		}

		private void UpdateBodyCrouchVisual()
		{
			if (!(standingCapsuleHeight <= 0f))
			{
				float b = ((base.IsOwner ? OwnerVisualCrouch : networkCrouched.Value) ? 1f : 0f);
				float t = 1f - Mathf.Exp((0f - crouchCameraSharpness) * Time.unscaledDeltaTime);
				visualCrouchAmount = Mathf.Lerp(visualCrouchAmount, b, t);
				if (base.IsSpawned && !base.IsOwner && capsule != null && standingCapsuleHeight > 0f)
				{
					float num = Mathf.Lerp(standingCapsuleHeight, crouchedCapsuleHeight, visualCrouchAmount);
					float num2 = standingCapsuleCenter.y - standingCapsuleHeight * 0.5f;
					capsule.height = num;
					Vector3 center = standingCapsuleCenter;
					center.y = num2 + num * 0.5f;
					capsule.center = center;
				}
				if (!(bodyVisual == null) && !bodyVisualAnimated)
				{
					float num3 = Mathf.Lerp(standingCapsuleHeight, crouchedCapsuleHeight, visualCrouchAmount);
					Vector3 localScale = standingBodyVisualScale;
					localScale.y *= num3 / standingCapsuleHeight;
					bodyVisual.transform.localScale = localScale;
					Vector3 localPosition = standingBodyVisualPosition;
					localPosition.y = standingBodyVisualPosition.y - standingCapsuleHeight * 0.5f + num3 * 0.5f;
					bodyVisual.transform.localPosition = localPosition;
				}
			}
		}

		private bool IsCrouchPressed(Keyboard keyboard)
		{
			if (subscribedSettingsService != null)
			{
				return subscribedSettingsService.IsBindingPressed(GameBindingAction.Crouch);
			}
			Key key = ((crouchKey == Key.None) ? Key.LeftCtrl : crouchKey);
			if (keyboard != null && keyboard[key] != null)
			{
				return keyboard[key].isPressed;
			}
			return false;
		}

		private static Vector2 ReadFallbackMovement(Keyboard keyboard)
		{
			if (keyboard == null)
			{
				return Vector2.zero;
			}
			Vector2 zero = Vector2.zero;
			if (keyboard.aKey.isPressed)
			{
				zero.x--;
			}
			if (keyboard.dKey.isPressed)
			{
				zero.x++;
			}
			if (keyboard.sKey.isPressed)
			{
				zero.y--;
			}
			if (keyboard.wKey.isPressed)
			{
				zero.y++;
			}
			return Vector2.ClampMagnitude(zero, 1f);
		}

		private bool IsActionPressed(GameBindingAction action, ButtonControl fallback)
		{
			if (!(subscribedSettingsService != null))
			{
				return fallback?.isPressed ?? false;
			}
			return subscribedSettingsService.IsBindingPressed(action);
		}

		internal bool WasInteractOrGrabPressedOwner()
		{
			if (!base.IsOwner || !AcceptGameplayInput)
			{
				return false;
			}
			Keyboard current = Keyboard.current;
			Mouse current2 = Mouse.current;
			if (!WasActionPressed(GameBindingAction.Interact, current?.eKey) && !WasActionPressed(GameBindingAction.LeftGrab, current2?.leftButton))
			{
				return WasActionPressed(GameBindingAction.RightGrab, current2?.rightButton);
			}
			return true;
		}

		private bool WasActionPressed(GameBindingAction action, ButtonControl fallback)
		{
			if (!(subscribedSettingsService != null))
			{
				return fallback?.wasPressedThisFrame ?? false;
			}
			return subscribedSettingsService.WasBindingPressedThisFrame(action);
		}

		private float GetServerEyeHeight()
		{
			if (standingCapsuleHeight <= 0f)
			{
				return Mathf.Max(0.2f, capsule.height * 0.9f);
			}
			float t = Mathf.InverseLerp(standingCapsuleHeight, crouchedCapsuleHeight, capsule.height);
			return Mathf.Lerp(standingCameraLocalPosition.y, crouchedEyeHeight, t);
		}

		private void CacheStandingPose()
		{
			if (capsule != null)
			{
				standingCapsuleHeight = capsule.height;
				standingCapsuleCenter = capsule.center;
				crouchedCapsuleHeight = Mathf.Clamp(crouchedCapsuleHeight, capsule.radius * 2f, standingCapsuleHeight);
			}
			if (cameraPivot != null)
			{
				standingCameraLocalPosition = cameraPivot.localPosition;
				crouchedEyeHeight = Mathf.Min(crouchedEyeHeight, standingCameraLocalPosition.y);
			}
			if (viewCamera != null)
			{
				restingViewCameraLocalPosition = viewCamera.transform.localPosition;
			}
			if (hideForOwner != null && hideForOwner.Length != 0 && hideForOwner[0] != null)
			{
				bodyVisual = hideForOwner[0];
				standingBodyVisualScale = bodyVisual.transform.localScale;
				standingBodyVisualPosition = bodyVisual.transform.localPosition;
				bodyVisualAnimated = bodyVisual.GetComponentInParent<Animator>(includeInactive: true) != null;
			}
		}

		private void RestoreStandingCapsule()
		{
			if (!(capsule == null) && !(standingCapsuleHeight <= 0f))
			{
				capsule.height = standingCapsuleHeight;
				capsule.center = standingCapsuleCenter;
			}
		}

		private void ResolveReferences()
		{
			if (body == null)
			{
				body = GetComponent<Rigidbody>();
			}
			if (capsule == null)
			{
				capsule = GetComponent<CapsuleCollider>();
			}
			if (viewCamera == null)
			{
				viewCamera = GetComponentInChildren<Camera>(includeInactive: true);
			}
			if (cameraPivot == null && viewCamera != null)
			{
				cameraPivot = viewCamera.transform.parent;
			}
			if (audioListener == null)
			{
				audioListener = GetComponentInChildren<AudioListener>(includeInactive: true);
			}
			if (grabController == null)
			{
				grabController = GetComponent<TwoHandGrabController>();
			}
			if (humanCrane == null)
			{
				humanCrane = GetComponent<HumanCraneController>();
			}
			if (playerSfx == null)
			{
				playerSfx = GetComponent<NetworkPlayerSfx>();
			}
			if (ragdoll == null)
			{
				ragdoll = GetComponent<CrewRagdoll>();
			}
		}

		private void BindLocalSettings()
		{
			if (!base.IsOwner)
			{
				return;
			}
			LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
			if (instance == subscribedSettingsService)
			{
				ApplyLocalSettings();
				return;
			}
			UnbindLocalSettings();
			subscribedSettingsService = instance;
			if (subscribedSettingsService != null)
			{
				subscribedSettingsService.SettingsApplied += ApplyLocalSettings;
			}
			ApplyLocalSettings();
		}

		private void UnbindLocalSettings()
		{
			if (!(subscribedSettingsService == null))
			{
				subscribedSettingsService.SettingsApplied -= ApplyLocalSettings;
				subscribedSettingsService = null;
			}
		}

		private void ApplyLocalSettings()
		{
			ApplyLocalSettings(subscribedSettingsService?.EffectiveSettings);
		}

		private void ApplyLocalSettings(LocalGameSettings settings)
		{
			runtimeMouseSensitivity = settings?.mouseSensitivity ?? mouseSensitivity;
			runtimeInvertLookY = settings?.invertLookY ?? false;
			runtimeAutoSprint = settings?.autoSprint ?? false;
			runtimeGamepadLookSensitivity = settings?.gamepadLookSensitivity ?? 1f;
			runtimeInvertGamepadLookY = settings?.invertGamepadLookY ?? false;
			if (viewCamera != null && settings != null)
			{
				viewCamera.fieldOfView = settings.fieldOfView;
				subscribedSettingsService.ApplySettingsToCamera(viewCamera);
			}
		}

		private static void LockCursor()
		{
			Cursor.lockState = CursorLockMode.Locked;
			Cursor.visible = false;
		}

		private static bool IsNewerSequence(uint incoming, uint previous)
		{
			return (int)(incoming - previous) > 0;
		}

		private static bool IsFinite(float value)
		{
			if (!float.IsNaN(value))
			{
				return !float.IsInfinity(value);
			}
			return false;
		}

		protected override void __initializeVariables()
		{
			if (networkAdminInvisible == null)
			{
				throw new Exception("PhysicsPlayerController.networkAdminInvisible cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkAdminInvisible.Initialize(this);
			__nameNetworkVariable(networkAdminInvisible, "networkAdminInvisible");
			NetworkVariableFields.Add(networkAdminInvisible);
			if (networkAdminFlight == null)
			{
				throw new Exception("PhysicsPlayerController.networkAdminFlight cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkAdminFlight.Initialize(this);
			__nameNetworkVariable(networkAdminFlight, "networkAdminFlight");
			NetworkVariableFields.Add(networkAdminFlight);
			if (networkAdminVisibleTo == null)
			{
				throw new Exception("PhysicsPlayerController.networkAdminVisibleTo cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkAdminVisibleTo.Initialize(this);
			__nameNetworkVariable(networkAdminVisibleTo, "networkAdminVisibleTo");
			NetworkVariableFields.Add(networkAdminVisibleTo);
			if (networkAdminGhost == null)
			{
				throw new Exception("PhysicsPlayerController.networkAdminGhost cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkAdminGhost.Initialize(this);
			__nameNetworkVariable(networkAdminGhost, "networkAdminGhost");
			NetworkVariableFields.Add(networkAdminGhost);
			if (networkCarriedWeight == null)
			{
				throw new Exception("PhysicsPlayerController.networkCarriedWeight cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkCarriedWeight.Initialize(this);
			__nameNetworkVariable(networkCarriedWeight, "networkCarriedWeight");
			NetworkVariableFields.Add(networkCarriedWeight);
			if (networkCrouched == null)
			{
				throw new Exception("PhysicsPlayerController.networkCrouched cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkCrouched.Initialize(this);
			__nameNetworkVariable(networkCrouched, "networkCrouched");
			NetworkVariableFields.Add(networkCrouched);
			if (networkStandBlocked == null)
			{
				throw new Exception("PhysicsPlayerController.networkStandBlocked cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkStandBlocked.Initialize(this);
			__nameNetworkVariable(networkStandBlocked, "networkStandBlocked");
			NetworkVariableFields.Add(networkStandBlocked);
			if (networkGrounded == null)
			{
				throw new Exception("PhysicsPlayerController.networkGrounded cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkGrounded.Initialize(this);
			__nameNetworkVariable(networkGrounded, "networkGrounded");
			NetworkVariableFields.Add(networkGrounded);
			if (networkYaw == null)
			{
				throw new Exception("PhysicsPlayerController.networkYaw cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkYaw.Initialize(this);
			__nameNetworkVariable(networkYaw, "networkYaw");
			NetworkVariableFields.Add(networkYaw);
			if (networkPitch == null)
			{
				throw new Exception("PhysicsPlayerController.networkPitch cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkPitch.Initialize(this);
			__nameNetworkVariable(networkPitch, "networkPitch");
			NetworkVariableFields.Add(networkPitch);
			if (networkExternallyDriven == null)
			{
				throw new Exception("PhysicsPlayerController.networkExternallyDriven cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkExternallyDriven.Initialize(this);
			__nameNetworkVariable(networkExternallyDriven, "networkExternallyDriven");
			NetworkVariableFields.Add(networkExternallyDriven);
			if (networkCollapsed == null)
			{
				throw new Exception("PhysicsPlayerController.networkCollapsed cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkCollapsed.Initialize(this);
			__nameNetworkVariable(networkCollapsed, "networkCollapsed");
			NetworkVariableFields.Add(networkCollapsed);
			if (networkDeveloperSpectator == null)
			{
				throw new Exception("PhysicsPlayerController.networkDeveloperSpectator cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkDeveloperSpectator.Initialize(this);
			__nameNetworkVariable(networkDeveloperSpectator, "networkDeveloperSpectator");
			NetworkVariableFields.Add(networkDeveloperSpectator);
			if (networkBodyKinematic == null)
			{
				throw new Exception("PhysicsPlayerController.networkBodyKinematic cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkBodyKinematic.Initialize(this);
			__nameNetworkVariable(networkBodyKinematic, "networkBodyKinematic");
			NetworkVariableFields.Add(networkBodyKinematic);
			if (networkAnimationMove == null)
			{
				throw new Exception("PhysicsPlayerController.networkAnimationMove cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkAnimationMove.Initialize(this);
			__nameNetworkVariable(networkAnimationMove, "networkAnimationMove");
			NetworkVariableFields.Add(networkAnimationMove);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(837730272u, __rpc_handler_837730272, "SubmitRoyalePoseRpc", RpcInvokePermission.Owner);
			__registerRpc(236257722u, __rpc_handler_236257722, "PrepareRescueReturnClientRpc", RpcInvokePermission.Server);
			__registerRpc(811004195u, __rpc_handler_811004195, "SubmitTextChatRpc", RpcInvokePermission.Everyone);
			__registerRpc(167327350u, __rpc_handler_167327350, "ShowTextChatRpc", RpcInvokePermission.Server);
			__registerRpc(1359696287u, __rpc_handler_1359696287, "RequestUnstuckRpc", RpcInvokePermission.Everyone);
			__registerRpc(3693982952u, __rpc_handler_3693982952, "SetDeveloperSpectatorServerRpc", RpcInvokePermission.Owner);
			__registerRpc(2485324110u, __rpc_handler_2485324110, "CommandCannonRagdollViewClientRpc", RpcInvokePermission.Server);
			__registerRpc(926157351u, __rpc_handler_926157351, "CommandTornadoRagdollViewClientRpc", RpcInvokePermission.Server);
			__registerRpc(3536200176u, __rpc_handler_3536200176, "CommandKinematicClientRpc", RpcInvokePermission.Server);
			__registerRpc(2229554145u, __rpc_handler_2229554145, "CommandSeatStateClientRpc", RpcInvokePermission.Server);
			__registerRpc(1808909869u, __rpc_handler_1808909869, "CommandSeatPoseClientRpc", RpcInvokePermission.Server);
			__registerRpc(3263080122u, __rpc_handler_3263080122, "CommandTeleportClientRpc", RpcInvokePermission.Server);
			__registerRpc(3434640135u, __rpc_handler_3434640135, "CommandRagdollRecoveryClientRpc", RpcInvokePermission.Server);
			__registerRpc(27103801u, __rpc_handler_27103801, "CommandVelocityClientRpc", RpcInvokePermission.Server);
			__registerRpc(1427245040u, __rpc_handler_1427245040, "CommandForceClientRpc", RpcInvokePermission.Server);
			__registerRpc(3838561633u, __rpc_handler_3838561633, "CommandWindDriftClientRpc", RpcInvokePermission.Server);
			__registerRpc(30131882u, __rpc_handler_30131882, "ClearWindDriftClientRpc", RpcInvokePermission.Server);
			__registerRpc(1364262572u, __rpc_handler_1364262572, "CommandImpulseClientRpc", RpcInvokePermission.Server);
			__registerRpc(2206758168u, __rpc_handler_2206758168, "CommandRagdollLaunchClientRpc", RpcInvokePermission.Server);
			__registerRpc(260359526u, __rpc_handler_260359526, "CommandRagdollFieldAccelerationClientRpc", RpcInvokePermission.Server);
			__registerRpc(4189897486u, __rpc_handler_4189897486, "CommandDrivenPoseClientRpc", RpcInvokePermission.Server);
			__registerRpc(2843855537u, __rpc_handler_2843855537, "SubmitInputServerRpc", RpcInvokePermission.Owner);
			__registerRpc(344617500u, __rpc_handler_344617500, "InitializeSpawnViewClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_837730272(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out double value, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out Vector3 value2);
				ByteUnpacker.ReadValueBitPacked(reader, out ushort value3);
				ByteUnpacker.ReadValueBitPacked(reader, out short value4);
				reader.ReadValueSafe(out byte value5, default(FastBufferWriter.ForPrimitives));
				RpcParams ext = rpcParams.Ext;
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).SubmitRoyalePoseRpc(value, value2, value3, value4, value5, ext);
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_236257722(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).PrepareRescueReturnClientRpc();
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_811004195(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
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
				RpcParams ext = rpcParams.Ext;
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).SubmitTextChatRpc(s, ext);
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_167327350(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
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
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).ShowTextChatRpc(s);
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1359696287(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).RequestUnstuckRpc();
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3693982952(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				return;
			}
			if (rpcParams.Server.Receive.SenderClientId != target.OwnerClientId)
			{
				if (networkManager.LogLevel <= LogLevel.Normal)
				{
					Debug.LogError("Only the owner can invoke a ServerRpc that requires ownership!");
				}
			}
			else
			{
				reader.ReadValueSafe(out bool value, default(FastBufferWriter.ForPrimitives));
				ServerRpcParams server = rpcParams.Server;
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).SetDeveloperSpectatorServerRpc(value, server);
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2485324110(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ClientRpcParams client = rpcParams.Client;
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).CommandCannonRagdollViewClientRpc(client);
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_926157351(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out bool value, default(FastBufferWriter.ForPrimitives));
				ClientRpcParams client = rpcParams.Client;
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).CommandTornadoRagdollViewClientRpc(value, client);
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3536200176(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out bool value, default(FastBufferWriter.ForPrimitives));
				ClientRpcParams client = rpcParams.Client;
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).CommandKinematicClientRpc(value, client);
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2229554145(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out bool value, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out Vector3 value2);
				reader.ReadValueSafe(out float value3, default(FastBufferWriter.ForPrimitives));
				ClientRpcParams client = rpcParams.Client;
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).CommandSeatStateClientRpc(value, value2, value3, client);
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1808909869(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out float value2, default(FastBufferWriter.ForPrimitives));
				ClientRpcParams client = rpcParams.Client;
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).CommandSeatPoseClientRpc(value, value2, client);
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3263080122(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out float value2, default(FastBufferWriter.ForPrimitives));
				ClientRpcParams client = rpcParams.Client;
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).CommandTeleportClientRpc(value, value2, client);
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3434640135(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out float value2, default(FastBufferWriter.ForPrimitives));
				ClientRpcParams client = rpcParams.Client;
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).CommandRagdollRecoveryClientRpc(value, value2, client);
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_27103801(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				ClientRpcParams client = rpcParams.Client;
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).CommandVelocityClientRpc(value, client);
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1427245040(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				ClientRpcParams client = rpcParams.Client;
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).CommandForceClientRpc(value, client);
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3838561633(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out float value2, default(FastBufferWriter.ForPrimitives));
				ClientRpcParams client = rpcParams.Client;
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).CommandWindDriftClientRpc(value, value2, client);
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_30131882(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ClientRpcParams client = rpcParams.Client;
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).ClearWindDriftClientRpc(client);
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1364262572(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				ClientRpcParams client = rpcParams.Client;
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).CommandImpulseClientRpc(value, client);
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2206758168(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).CommandRagdollLaunchClientRpc(value);
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_260359526(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out float value2, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out float value3, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out Vector3 value4);
				reader.ReadValueSafe(out float value5, default(FastBufferWriter.ForPrimitives));
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).CommandRagdollFieldAccelerationClientRpc(value, value2, value3, value4, value5);
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_4189897486(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out Vector3 value2);
				ClientRpcParams client = rpcParams.Client;
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).CommandDrivenPoseClientRpc(value, value2, client);
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2843855537(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				return;
			}
			if (rpcParams.Server.Receive.SenderClientId != target.OwnerClientId)
			{
				if (networkManager.LogLevel <= LogLevel.Normal)
				{
					Debug.LogError("Only the owner can invoke a ServerRpc that requires ownership!");
				}
				return;
			}
			reader.ReadValueSafe(out Vector2 value);
			reader.ReadValueSafe(out float value2, default(FastBufferWriter.ForPrimitives));
			reader.ReadValueSafe(out float value3, default(FastBufferWriter.ForPrimitives));
			reader.ReadValueSafe(out bool value4, default(FastBufferWriter.ForPrimitives));
			reader.ReadValueSafe(out bool value5, default(FastBufferWriter.ForPrimitives));
			ByteUnpacker.ReadValueBitPacked(reader, out int value6);
			ByteUnpacker.ReadValueBitPacked(reader, out uint value7);
			((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
			((PhysicsPlayerController)target).SubmitInputServerRpc(value, value2, value3, value4, value5, value6, value7);
			((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
		}

		private static void __rpc_handler_344617500(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out float value, default(FastBufferWriter.ForPrimitives));
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PhysicsPlayerController)target).InitializeSpawnViewClientRpc(value);
				((PhysicsPlayerController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "PhysicsPlayerController";
		}
	}
}
