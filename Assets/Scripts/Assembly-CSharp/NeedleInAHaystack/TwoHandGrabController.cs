using System;
using System.Collections;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(PhysicsPlayerController))]
	public sealed class TwoHandGrabController : NetworkBehaviour
	{
		private enum TargetKind : byte
		{
			None = 0,
			Grabbable = 1,
			Ledge = 2,
			Player = 3
		}

		private enum EdibleInsectKind : byte
		{
			None = 0,
			Ant = 1,
			Beetle = 2,
			Scorpion = 3
		}

		private struct PlayerPointReservation
		{
			public bool Occupied;

			public ulong ClientId;

			public HandSide Hand;
		}

		private sealed class ServerGrip
		{
			public TargetKind Kind;

			public GrabbableBody Grabbable;

			public LedgeAnchor Ledge;

			public TwoHandGrabController PlayerTarget;

			public int PointIndex = -1;

			public bool SuspendedUnderfoot;

			public float PreserveFallingDropUntil = float.NegativeInfinity;

			public float AcquiredAt = float.NegativeInfinity;

			public bool Active => Kind != TargetKind.None;

			public void Clear()
			{
				Kind = TargetKind.None;
				Grabbable = null;
				Ledge = null;
				PlayerTarget = null;
				PointIndex = -1;
				SuspendedUnderfoot = false;
				PreserveFallingDropUntil = float.NegativeInfinity;
				AcquiredAt = float.NegativeInfinity;
			}
		}

		private struct HoverTarget
		{
			public TargetKind Kind;

			public NetworkObject NetworkObject;

			public GrabbableBody Grabbable;

			public LedgeAnchor Ledge;

			public TwoHandGrabController PlayerTarget;

			public int PointIndex;

			public Vector3 WorldPoint;

			public Vector3 WorldNormal;

			public float Score;

			public bool Valid
			{
				get
				{
					if (Kind != TargetKind.None && NetworkObject != null)
					{
						return PointIndex >= 0;
					}
					return false;
				}
			}
		}

		private sealed class RaycastHitDistanceComparer : IComparer<RaycastHit>
		{
			public static readonly RaycastHitDistanceComparer Instance = new RaycastHitDistanceComparer();

			public int Compare(RaycastHit left, RaycastHit right)
			{
				return left.distance.CompareTo(right.distance);
			}
		}

		private struct LocalGrip
		{
			public TargetKind Kind;

			public NetworkObject NetworkObject;

			public GrabbableBody Grabbable;

			public LedgeAnchor Ledge;

			public TwoHandGrabController PlayerTarget;

			public int PointIndex;

			public bool Active
			{
				get
				{
					if (Kind != TargetKind.None)
					{
						return NetworkObject != null;
					}
					return false;
				}
			}

			public Vector3 WorldPoint
			{
				get
				{
					if (Kind == TargetKind.Grabbable && Grabbable != null)
					{
						return Grabbable.GetPointWorld(PointIndex);
					}
					if (Kind == TargetKind.Ledge && Ledge != null)
					{
						return Ledge.GetPointWorld(PointIndex);
					}
					if (Kind == TargetKind.Player && PlayerTarget != null)
					{
						return PlayerTarget.GetPlayerGrabPointWorld(PointIndex);
					}
					return Vector3.zero;
				}
			}

			public Vector3 WorldNormal
			{
				get
				{
					if (Kind == TargetKind.Grabbable && Grabbable != null)
					{
						return Grabbable.GetPointNormalWorld(PointIndex);
					}
					if (Kind == TargetKind.Ledge && Ledge != null)
					{
						return Ledge.GetPointNormalWorld(PointIndex);
					}
					if (Kind == TargetKind.Player && PlayerTarget != null)
					{
						return PlayerTarget.GetPlayerGrabPointNormalWorld(PointIndex);
					}
					return Vector3.zero;
				}
			}

			public void Clear()
			{
				Kind = TargetKind.None;
				NetworkObject = null;
				Grabbable = null;
				Ledge = null;
				PlayerTarget = null;
				PointIndex = -1;
			}
		}

		private const int PlayerGrabPointCount = 12;

		private const ulong NoCarrierClientId = ulong.MaxValue;

		private const int BeetleHeal = 18;

		private const int AntHeal = 8;

		private const int ScorpionPoisonTicks = 5;

		private const int ScorpionPoisonDamagePerTick = 4;

		[Header("Targeting")]
		[SerializeField]
		[Min(0.5f)]
		private float maxGrabDistance = 4.2f;

		[SerializeField]
		[Min(0.5f)]
		private float ledgeGrabDistance = 2.5f;

		[SerializeField]
		[Min(0.01f)]
		private float aimAssistRadius = 0.24f;

		[SerializeField]
		[Min(0.01f)]
		private float pointAimRadius = 0.46f;

		[SerializeField]
		[Min(0.05f)]
		private float occupiedPointFallbackRadius = 1.25f;

		[SerializeField]
		private LayerMask interactionLayers = -1;

		[SerializeField]
		[Min(0.01f)]
		private float pointSurfaceVisibilityTolerance = 0.14f;

		[Header("Grab-point indicators")]
		[Tooltip("Build-safe material asset used by the left-hand surface circle.")]
		[SerializeField]
		private Material leftMarkerMaterialTemplate;

		[Tooltip("Build-safe material asset used by the right-hand surface circle.")]
		[SerializeField]
		private Material rightMarkerMaterialTemplate;

		[SerializeField]
		[Min(0.05f)]
		private float hoverMarkerDiameter = 0.15f;

		[SerializeField]
		[Min(0.05f)]
		private float heldMarkerDiameter = 0.18f;

		[SerializeField]
		[Min(0.001f)]
		private float markerSurfaceLift = 0.012f;

		[Header("Hand targets")]
		[SerializeField]
		[Min(0.25f)]
		private float minimumReach = 0.8f;

		[SerializeField]
		[Min(0.5f)]
		private float maximumReach = 4f;

		[SerializeField]
		[Min(0.1f)]
		private float startingReach = 2.1f;

		[SerializeField]
		[Min(0.01f)]
		private float scrollReachStep = 0.28f;

		[SerializeField]
		[Min(0f)]
		private float handSeparation = 0.34f;

		[Tooltip("Neutral (level-view) hand height above the player's eye line. Looking straight ahead should lift cargo, not leave its handles hanging below the camera.")]
		[SerializeField]
		private float handVerticalOffset = 0.32f;

		[Tooltip("Small upward carry pitch applied to ordinary physics objects while the camera is level. Looking up still reaches the full overhead target, while looking down progressively restores the full low-placement range.")]
		[SerializeField]
		[Range(0f, 45f)]
		private float levelViewObjectLiftPitch = 12f;

		[SerializeField]
		[Range(5f, 120f)]
		private float manipulationPitchLimit = 70f;

		[SerializeField]
		[Range(5f, 180f)]
		private float manipulationYawLimit = 120f;

		[Header("Hotbar")]
		[Tooltip("Minimum time between mouse-wheel slot changes. Prevents one high-resolution wheel notch from skipping across several slots.")]
		[SerializeField]
		[Min(0.05f)]
		private float hotbarScrollCooldownSeconds = 0.16f;

		[Header("Object force solver")]
		[SerializeField]
		[Min(1f)]
		private float positionSpring = 620f;

		[SerializeField]
		[Min(0f)]
		private float positionDamping = 55f;

		[Tooltip("Total force available to one player's ordinary grips. 650 N leaves useful manipulation force after supporting a 42.5 kg prop, while heavier loads still benefit substantially from a second crewmate.")]
		[SerializeField]
		[Min(1f)]
		private float perPlayerForceBudget = 650f;

		[SerializeField]
		[Range(0f, 1f)]
		private float reactionForceFraction = 0.18f;

		[SerializeField]
		[Min(0f)]
		private float deliberateRotationTorque = 32f;

		[Tooltip("Exponential spin bleed on a gripped body. Doubled when both hands hold it; paused while the player deliberately rotates it.")]
		[SerializeField]
		[Min(0f)]
		private float heldSpinDamping = 2.6f;

		[Header("Player carry solver")]
		[SerializeField]
		[Min(1f)]
		private float playerPositionSpring = 760f;

		[SerializeField]
		[Min(0f)]
		private float playerPositionDamping = 68f;

		[SerializeField]
		[Min(1f)]
		private float playerForceBudget = 1400f;

		[SerializeField]
		[Range(0f, 1f)]
		private float playerReactionForceFraction = 0.12f;

		[Header("Ledge force solver")]
		[SerializeField]
		[Min(1f)]
		private float ledgeSpring = 920f;

		[SerializeField]
		[Min(0f)]
		private float ledgeDamping = 95f;

		[SerializeField]
		[Min(1f)]
		private float ledgeForceBudget = 1050f;

		[Header("Networking")]
		[SerializeField]
		[Range(10f, 120f)]
		private float targetSendRate = 60f;

		[SerializeField]
		[Min(0f)]
		private float serverDistanceTolerance = 0.85f;

		[SerializeField]
		[Min(1f)]
		private float maximumTetherStretch = 5.25f;

		private const float GrabRequestMinimumInterval = 0.12f;

		private const float FallingDropMemorySeconds = 0.35f;

		private const float FallingDropVelocityThreshold = -0.35f;

		private const float GripAcquisitionRampSeconds = 0.14f;

		private const float MaximumGripLinearAcceleration = 38f;

		private const float MaximumGripAngularAcceleration = 80f;

		private const float MaximumGripCorrectionDistance = 2.5f;

		private readonly ServerGrip leftServerGrip = new ServerGrip();

		private readonly ServerGrip rightServerGrip = new ServerGrip();

		private readonly float[] nextGrabRequestAllowedAt = new float[2];

		private readonly float[] lastGrabRequestSentAt = new float[2]
		{
			float.NegativeInfinity,
			float.NegativeInfinity
		};

		private readonly PlayerPointReservation[] playerPointReservations = new PlayerPointReservation[12];

		private readonly NetworkVariable<int> replicatedHolderCount = new NetworkVariable<int>(0);

		private readonly NetworkVariable<ulong> replicatedPrimaryCarrier = new NetworkVariable<ulong>(ulong.MaxValue);

		private readonly NetworkVariable<byte> networkPointingMask = new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

		private PhysicsPlayerController player;

		private NetworkPlayerSfx playerSfx;

		private HumanCraneController humanCrane;

		private HandheldItemController handheldItems;

		private PlayerVitals vitals;

		private CrewRagdoll ragdoll;

		private CrewRagdollSync ragdollSync;

		private HoverTarget leftHover;

		private HoverTarget rightHover;

		private readonly RaycastHit[] hoverTargetHits = new RaycastHit[1024];

		private readonly HashSet<int> hoverTargetVisitedIds = new HashSet<int>();

		private int hoverTargetHitCount;

		private Ray hoverTargetRay;

		private LocalGrip leftLocalGrip;

		private LocalGrip rightLocalGrip;

		private GameObject leftMarker;

		private GameObject rightMarker;

		private Material leftMarkerMaterial;

		private Material rightMarkerMaterial;

		private float ownerReach;

		private Vector2 ownerRotationOffset;

		private Vector2 ownerRotationCommand;

		private float serverReach;

		private Vector2 serverRotationOffset;

		private Vector2 serverRotationCommand;

		private float nextTargetSendTime;

		private uint ownerTargetSequence;

		private uint lastServerTargetSequence;

		private float feedbackUntil;

		private string feedback = string.Empty;

		private bool previousLeftGrabPressed;

		private bool previousRightGrabPressed;

		private bool previousLeftHeldItemOccupied;

		private bool previousRightHeldItemOccupied;

		private bool leftRequiresFreshGrabPress;

		private bool rightRequiresFreshGrabPress;

		private bool previousGameplayInput;

		private float nextHotbarScrollAllowedAt;

		
        private float nextLeftHarvestAt;


		private bool leftTopUpHeld;


		private bool hotbarScrollNeedsRelease;

		private static readonly RaycastHit[] UnderfootHits = new RaycastHit[8];

		private const float UnderfootGraceSeconds = 0.75f;

		private Rigidbody lastUnderfootBody;

		private float lastUnderfootBodyAt = float.NegativeInfinity;

		internal const float WheelbarrowGripGraceSeconds = 0.75f;

		private float wheelbarrowGripInvalidSinceLeft = float.NegativeInfinity;

		private float wheelbarrowGripInvalidSinceRight = float.NegativeInfinity;

		private static readonly RaycastHit[] DropGuardHits = new RaycastHit[16];

		private readonly List<(Collider Capsule, GrabbableBody Grabbable)> dropSeparationPairs = new List<(Collider, GrabbableBody)>(2);

		private bool markerRenderHooked;

		private int lastMarkerFrame = -1;

		private float PillPickupScale => HaystackDirector.ActiveLocalDirector?.PillReach(base.OwnerClientId) ?? 1f;

		private float PillActionSpeed => HaystackDirector.ActiveLocalDirector?.PillSpeed(base.OwnerClientId) ?? 1f;

		private float EffectiveGrabDistance => maxGrabDistance * PillPickupScale;

		public bool IsRotationModifierHeld => false;

		public float Reach => ownerReach;

		public string Feedback
		{
			get
			{
				if (!(Time.unscaledTime < feedbackUntil))
				{
					return string.Empty;
				}
				return feedback;
			}
		}

		public string LeftHandStatus => BuildHandStatus(HandSide.Left);

		public string RightHandStatus => BuildHandStatus(HandSide.Right);

		public int HolderCount => replicatedHolderCount.Value;

		public bool IsBeingCarried => replicatedHolderCount.Value > 0;

		public bool IsBeingCarriedServer
		{
			get
			{
				if (base.IsServer)
				{
					return CountDistinctPlayerCarriers() > 0;
				}
				return false;
			}
		}

		public bool HasAnyServerGrip
		{
			get
			{
				if (base.IsServer)
				{
					if (!leftServerGrip.Active)
					{
						return rightServerGrip.Active;
					}
					return true;
				}
				return false;
			}
		}

		public bool IsCarryingPlayerServer
		{
			get
			{
				if (base.IsServer)
				{
					if (leftServerGrip.Kind != TargetKind.Player)
					{
						return rightServerGrip.Kind == TargetKind.Player;
					}
					return true;
				}
				return false;
			}
		}

		public ulong PrimaryCarrierClientId => replicatedPrimaryCarrier.Value;

		public bool HasPrimaryCarrier => replicatedPrimaryCarrier.Value != ulong.MaxValue;

		public bool HasHeldEdibleInsectOwner
		{
			get
			{
				if (base.IsOwner)
				{
					if (!(GetHeldEdibleNetworkObject(leftLocalGrip) != null))
					{
						return GetHeldEdibleNetworkObject(rightLocalGrip) != null;
					}
					return true;
				}
				return false;
			}
		}

		public bool IsPushingWheelbarrowOwner
		{
			get
			{
				if (base.IsOwner && IsPushingWheelbarrowPresentation(HandSide.Left))
				{
					return IsPushingWheelbarrowPresentation(HandSide.Right);
				}
				return false;
			}
		}

		public int PushedWheelbarrowCargoOwner
		{
			get
			{
				if (!IsPushingWheelbarrowOwner)
				{
					return 0;
				}
				return GetLocalGrip(HandSide.Left).Grabbable.GetComponent<HayWheelbarrowVehicle>().CargoUnits;
			}
		}

		public bool HasLocalGrip
		{
			get
			{
				if (!leftLocalGrip.Active)
				{
					return rightLocalGrip.Active;
				}
				return true;
			}
		}

		public bool IsCarriedByServer(ulong clientId)
		{
			if (!base.IsServer)
			{
				return false;
			}
			for (int i = 0; i < playerPointReservations.Length; i++)
			{
				PlayerPointReservation playerPointReservation = playerPointReservations[i];
				if (playerPointReservation.Occupied && playerPointReservation.ClientId == clientId)
				{
					return true;
				}
			}
			return false;
		}

		public Vector3 GetPlayerGrabPointWorld(int index)
		{
			if (index < 0 || index >= 12)
			{
				throw new ArgumentOutOfRangeException("index");
			}
			if (vitals != null && vitals.IsDowned && ragdoll != null && ragdoll.IsRagdolling)
			{
				return ragdoll.GetCarryPointWorld(index);
			}
			Vector3 localCenter;
			float height;
			float radius;
			if (player != null)
			{
				player.GetCarryVolume(out localCenter, out height, out radius);
				radius += 0.045f;
			}
			else
			{
				localCenter = new Vector3(0f, 0.9f, 0f);
				height = 1.8f;
				radius = 0.46f;
			}
			int num = index / 4;
			int num2 = index % 4;
			float num3 = Mathf.Lerp((0f - height) * 0.28f, height * 0.28f, (float)num * 0.5f);
			Vector3 vector = num2 switch
			{
				0 => Vector3.forward, 
				1 => Vector3.right, 
				2 => Vector3.back, 
				_ => Vector3.left, 
			};
			return base.transform.TransformPoint(localCenter + Vector3.up * num3 + vector * radius);
		}

		public Vector3 GetPlayerGrabPointNormalWorld(int index)
		{
			if (index < 0 || index >= 12)
			{
				throw new ArgumentOutOfRangeException("index");
			}
			if (vitals != null && vitals.IsDowned && ragdoll != null && ragdoll.IsRagdolling)
			{
				return ragdoll.GetCarryPointNormalWorld(index);
			}
			Vector3 direction = (index % 4) switch
			{
				0 => Vector3.forward, 
				1 => Vector3.right, 
				2 => Vector3.back, 
				_ => Vector3.left, 
			};
			return base.transform.TransformDirection(direction).normalized;
		}

		public bool TryGetVisualTarget(HandSide hand, out Vector3 worldPoint, out bool holding)
		{
			return TryGetVisualTarget(hand, base.IsOwner, out worldPoint, out holding);
		}

		public bool TryGetVisualTarget(HandSide hand, bool firstPerson, out Vector3 worldPoint, out bool holding)
		{
			if (handheldItems != null && handheldItems.TryGetHandVisualTarget(hand, firstPerson, out worldPoint))
			{
				holding = true;
				return true;
			}
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (activeLocalDirector != null && activeLocalDirector.TryGetEquippedToolHandTarget(base.OwnerClientId, hand, firstPerson, out worldPoint))
			{
				holding = true;
				return true;
			}
			LocalGrip localGrip = GetLocalGrip(hand);
			if (localGrip.Active)
			{
				worldPoint = localGrip.WorldPoint;
				holding = true;
				return true;
			}
			worldPoint = Vector3.zero;
			holding = false;
			return false;
		}

		public bool TryGetOwnerHeldItemContact(HandSide hand, out Vector3 point, out Vector3 normal, out Transform itemTransform)
		{
			point = Vector3.zero;
			normal = Vector3.up;
			itemTransform = null;
			if (!base.IsOwner || handheldItems == null)
			{
				return false;
			}
			return handheldItems.TryGetHandGripContact(hand, out point, out normal, out itemTransform);
		}

		public bool TryGetOwnerGripObject(HandSide hand, out Transform gripObject)
		{
			gripObject = null;
			if (!base.IsOwner)
			{
				return false;
			}
			LocalGrip localGrip = GetLocalGrip(hand);
			if (!localGrip.Active || localGrip.Kind != TargetKind.Grabbable || localGrip.Grabbable == null)
			{
				return false;
			}
			gripObject = localGrip.Grabbable.transform;
			return true;
		}

		internal bool TryGetGripObjectForGround(HandSide hand, out Transform gripObject)
		{
			GrabbableBody grabbableBody = (base.IsServer ? GetServerGrip(hand).Grabbable : GetLocalGrip(hand).Grabbable);
			gripObject = ((grabbableBody != null) ? grabbableBody.transform : null);
			return gripObject != null;
		}

		public bool TryGetOwnerGripContact(HandSide hand, out Vector3 point, out Vector3 normal)
		{
			point = Vector3.zero;
			normal = Vector3.up;
			if (!base.IsOwner)
			{
				return false;
			}
			LocalGrip localGrip = GetLocalGrip(hand);
			if (!localGrip.Active || localGrip.Kind != TargetKind.Grabbable || localGrip.Grabbable == null)
			{
				return false;
			}
			point = localGrip.WorldPoint;
			Collider component = localGrip.Grabbable.GetComponent<Collider>();
			if (component == null)
			{
				return false;
			}
			Vector3 vector = point - component.bounds.center;
			if (vector.sqrMagnitude < 0.0001f)
			{
				vector = Vector3.up;
			}
			vector.Normalize();
			Ray ray = new Ray(point + vector * 0.5f, -vector);
			if (component.Raycast(ray, out var hitInfo, 1f))
			{
				normal = hitInfo.normal;
				point = hitInfo.point;
				return true;
			}
			normal = vector;
			return true;
		}

		public bool TryHandleUseOwner()
		{
			if (!base.IsOwner || player == null || !player.AcceptGameplayInput)
			{
				return false;
			}
			if (humanCrane == null)
			{
				humanCrane = GetComponent<HumanCraneController>();
			}
			if (IsPushingWheelbarrowOwner)
			{
				EmptyPushedWheelbarrowServerRpc();
				return true;
			}
			if (HorseNpcItem.TryDismountOwner(player))
			{
				return true;
			}
			if (vitals != null && vitals.TryReviveAimedPlayerOwner())
			{
				return true;
			}
			if (TryEatHeldInsectOwner())
			{
				return true;
			}
			if (handheldItems == null)
			{
				handheldItems = GetComponent<HandheldItemController>();
			}
			if (PigNpcItem.TryFeedAimedOwner(player, handheldItems))
			{
				return true;
			}
			if (handheldItems && handheldItems.TryPickUpChestPigOwner()) return true;
			if (HorseNpcItem.TryHandleAimedOwner(player))
			{
				return true;
			}
			if (DogNpcItem.TryHandleAimedOwner(player))
			{
				return true;
			}
			if (HaystackDirector.TryHandleAimedInteractionOwner(player, this))
			{
				return true;
			}
			if (humanCrane != null && humanCrane.TryHandleInteractOwner())
			{
				return true;
			}
			if (!HasLocalGrip && (handheldItems == null || !handheldItems.HasAnyHeldItem) && vitals != null && vitals.TryPushAimedPlayerOwner())
			{
				return true;
			}
			if (VanDoorLever.TryHandleAimedLeverOwner(player))
			{
				return true;
			}
			if (VanWardrobeLocker.TryHandleAimedLockerOwner(player))
			{
				return true;
			}
			if (CampaignVanHub.TryHandleAimedConsoleOwner(player, this))
			{
				return true;
			}
			if (ClawMachineStation.TryHandleAimedOwner(player) || VehicleCrane.TryHandleAimedCraneOwner(player))
			{
				return true;
			}
			if (IndoorStageObjectiveInteraction.TryHandleAimedObjectiveOwner(player, this))
			{
				return true;
			}
			if (IndoorStageButton.TryHandleAimedButtonOwner(player, this))
			{
				return true;
			}
			if (handheldItems != null && handheldItems.TryHandleInteractOwner())
			{
				return true;
			}
			return false;
		}

		private bool TryEatHeldInsectOwner()
		{
			NetworkObject heldEdibleNetworkObject = GetHeldEdibleNetworkObject(leftLocalGrip);
			if (heldEdibleNetworkObject == null)
			{
				heldEdibleNetworkObject = GetHeldEdibleNetworkObject(rightLocalGrip);
			}
			if (heldEdibleNetworkObject == null)
			{
				return false;
			}
			RequestEatInsectServerRpc(new NetworkObjectReference(heldEdibleNetworkObject));
			return true;
		}

		private static NetworkObject GetHeldEdibleNetworkObject(LocalGrip grip)
		{
			if (!grip.Active || grip.Kind != TargetKind.Grabbable || grip.NetworkObject == null)
			{
				return null;
			}
			if (ResolveEdibleInsectKind(grip.NetworkObject.gameObject) == EdibleInsectKind.None)
			{
				return null;
			}
			return grip.NetworkObject;
		}

		private static EdibleInsectKind ResolveEdibleInsectKind(GameObject target)
		{
			if (target == null)
			{
				return EdibleInsectKind.None;
			}
			if (target.GetComponent<AntAgent>() != null)
			{
				return EdibleInsectKind.Ant;
			}
			if (target.GetComponent<CritterAgent>() != null)
			{
				return EdibleInsectKind.Beetle;
			}
			if (target.GetComponent<ScorpionAgent>() != null)
			{
				return EdibleInsectKind.Scorpion;
			}
			return EdibleInsectKind.None;
		}

		public bool IsOwnerHandFree(HandSide hand)
		{
			if (base.IsOwner && !GetLocalGrip(hand).Active)
			{
				if (!(handheldItems == null))
				{
					return !handheldItems.IsOwnerHandOccupied(hand);
				}
				return true;
			}
			return false;
		}

		public bool IsOwnerOrdinaryHandFree(HandSide hand)
		{
			if (base.IsOwner)
			{
				return !GetLocalGrip(hand).Active;
			}
			return false;
		}

		public bool IsServerHandFree(HandSide hand)
		{
			if (base.IsServer && !GetServerGrip(hand).Active)
			{
				if (!(handheldItems == null))
				{
					return !handheldItems.IsServerHandOccupied(hand);
				}
				return true;
			}
			return false;
		}

		public bool IsServerOrdinaryHandFree(HandSide hand)
		{
			if (base.IsServer)
			{
				return !GetServerGrip(hand).Active;
			}
			return false;
		}

		public bool IsHoldingGrabbableOwner(GrabbableBody bodyToCheck)
		{
			if (base.IsOwner && bodyToCheck != null)
			{
				if (leftLocalGrip.Kind != TargetKind.Grabbable || !(leftLocalGrip.Grabbable == bodyToCheck))
				{
					if (rightLocalGrip.Kind == TargetKind.Grabbable)
					{
						return rightLocalGrip.Grabbable == bodyToCheck;
					}
					return false;
				}
				return true;
			}
			return false;
		}

		public bool IsPushingWheelbarrowPresentation(HandSide hand)
		{
			LocalGrip localGrip = GetLocalGrip(hand);
			if (localGrip.Kind == TargetKind.Grabbable && localGrip.Grabbable != null)
			{
				return localGrip.Grabbable.GetComponent<HayWheelbarrowVehicle>() != null;
			}
			return false;
		}

		internal void ReleaseWheelbarrowForJumpOwner()
		{
			if (IsPushingWheelbarrowOwner)
			{
				ClearLocalGrip(HandSide.Left);
				ClearLocalGrip(HandSide.Right);
				ReleaseGrabServerRpc(HandSide.Left);
			}
		}

		internal float GetGrippedMaterialWeightServer(SearchPileMode mode, HandheldItem heldLeft, HandheldItem heldRight)
		{
			if (!base.IsServer)
			{
				return 0f;
			}
			HandheldItem handheldItem = ((leftServerGrip.Kind == TargetKind.Grabbable && leftServerGrip.Grabbable != null) ? leftServerGrip.Grabbable.GetComponent<HandheldItem>() : null);
			HandheldItem handheldItem2 = ((rightServerGrip.Kind == TargetKind.Grabbable && rightServerGrip.Grabbable != null) ? rightServerGrip.Grabbable.GetComponent<HandheldItem>() : null);
			float num = ((handheldItem != heldLeft && handheldItem != heldRight) ? PhysicsPlayerController.HeldContentsWeight(handheldItem, mode) : 0f);
			if (handheldItem2 != handheldItem && handheldItem2 != heldLeft && handheldItem2 != heldRight)
			{
				num += PhysicsPlayerController.HeldContentsWeight(handheldItem2, mode);
			}
			return num;
		}

		public bool IsHoldingGrabbableServer(GrabbableBody bodyToCheck)
		{
			if (base.IsServer && bodyToCheck != null)
			{
				if (leftServerGrip.Kind != TargetKind.Grabbable || !(leftServerGrip.Grabbable == bodyToCheck))
				{
					if (rightServerGrip.Kind == TargetKind.Grabbable)
					{
						return rightServerGrip.Grabbable == bodyToCheck;
					}
					return false;
				}
				return true;
			}
			return false;
		}

		public bool IsOwnerPointing(HandSide hand)
		{
			if (!base.IsSpawned || !base.IsOwner || player == null || !player.AcceptGameplayInput)
			{
				return false;
			}
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (activeLocalDirector != null && activeLocalDirector.EquippedItemOccupiesHands(base.OwnerClientId))
			{
				return false;
			}
			if (VehicleCrane.IsPlayerOperating(player))
			{
				return false;
			}
			if (!((hand == HandSide.Left) ? previousLeftGrabPressed : previousRightGrabPressed))
			{
				return false;
			}
			if ((hand == HandSide.Left) ? leftRequiresFreshGrabPress : rightRequiresFreshGrabPress)
			{
				return false;
			}
			if (((hand == HandSide.Left) ? leftLocalGrip : rightLocalGrip).Active)
			{
				return false;
			}
			if (!(handheldItems == null))
			{
				return handheldItems.GetHeldItem(hand) == null;
			}
			return true;
		}

		public bool IsPointingPresentation(HandSide hand)
		{
			if (!base.IsSpawned)
			{
				return false;
			}
			if (base.IsOwner)
			{
				return IsOwnerPointing(hand);
			}
			return (networkPointingMask.Value & ((hand == HandSide.Left) ? 1 : 2)) != 0;
		}

		public bool TryGetHoveredGrabbable(out GrabbableBody hovered)
		{
			hovered = ((leftHover.Valid && leftHover.Kind == TargetKind.Grabbable) ? leftHover.Grabbable : null);
			if (hovered == null && rightHover.Valid && rightHover.Kind == TargetKind.Grabbable)
			{
				hovered = rightHover.Grabbable;
			}
			return hovered != null;
		}

		public bool TryGetHoveredGrabbableName(out string targetName)
		{
			GrabbableBody grabbableBody = ((leftHover.Valid && leftHover.Kind == TargetKind.Grabbable) ? leftHover.Grabbable : null);
			if (grabbableBody == null && rightHover.Valid && rightHover.Kind == TargetKind.Grabbable)
			{
				grabbableBody = rightHover.Grabbable;
			}
			if (grabbableBody == null)
			{
				targetName = string.Empty;
				return false;
			}
			targetName = CleanTargetName(grabbableBody.gameObject.name);
			return !string.IsNullOrWhiteSpace(targetName);
		}

		private static string CleanTargetName(string rawName)
		{
			if (string.IsNullOrWhiteSpace(rawName))
			{
				return string.Empty;
			}
			string text = rawName.Replace("(Clone)", string.Empty).Trim();
			int num = text.IndexOf('(');
			if (num > 0)
			{
				text = text.Substring(0, num).Trim();
			}
			return text;
		}

		public bool TryGetFreeHandGrabbableHover(out NetworkObject targetObject, out int pointIndex, out HandSide freeHand)
		{
			HoverTarget hoverTarget = default;
			bool flag = false;
			freeHand = HandSide.Left;
			if (!leftLocalGrip.Active && leftHover.Valid && leftHover.Kind == TargetKind.Grabbable)
			{
				hoverTarget = leftHover;
				freeHand = HandSide.Left;
				flag = true;
			}
			if (!rightLocalGrip.Active && rightHover.Valid && rightHover.Kind == TargetKind.Grabbable && (!flag || rightHover.Score < hoverTarget.Score))
			{
				hoverTarget = rightHover;
				freeHand = HandSide.Right;
				flag = true;
			}
			if (!flag || hoverTarget.NetworkObject == null || hoverTarget.Grabbable == null)
			{
				targetObject = null;
				pointIndex = -1;
				return false;
			}
			targetObject = hoverTarget.NetworkObject;
			pointIndex = hoverTarget.PointIndex;
			return true;
		}

		public bool TryGetFreeServerHandWhileHolding(GrabbableBody heldBody, out HandSide freeHand)
		{
			freeHand = HandSide.Left;
			if (!base.IsServer || heldBody == null)
			{
				return false;
			}
			bool num = leftServerGrip.Kind == TargetKind.Grabbable && leftServerGrip.Grabbable == heldBody;
			bool flag = rightServerGrip.Kind == TargetKind.Grabbable && rightServerGrip.Grabbable == heldBody;
			if (num && !rightServerGrip.Active)
			{
				freeHand = HandSide.Right;
				return true;
			}
			if (flag && !leftServerGrip.Active)
			{
				freeHand = HandSide.Left;
				return true;
			}
			return false;
		}

		public bool ValidateFreeGrabbableUsePointServer(GrabbableBody target, int pointIndex, float allowedDistance)
		{
			if (!base.IsServer || target == null || pointIndex < 0 || pointIndex >= target.PointCount || !target.IsPointAvailable(pointIndex))
			{
				return false;
			}
			NetworkObject component = target.GetComponent<NetworkObject>();
			if (component != null && component.IsSpawned)
			{
				return ValidateTargetPoint(target.transform, target.GetPointWorld(pointIndex), Mathf.Max(0.5f, allowedDistance), target.GetPointNormalWorld(pointIndex));
			}
			return false;
		}

		public void ForceReleaseGrabbableForAllPlayersServer(GrabbableBody bodyToRelease, bool emitSfx = false)
		{
			if (base.IsServer && !(bodyToRelease == null))
			{
				ReleaseMatchingBodyForAllPlayers(bodyToRelease, emitSfx);
			}
		}

		public void ShowInteractionFeedback(string message, float duration = 2f)
		{
			if (base.IsOwner && !string.IsNullOrWhiteSpace(message))
			{
				ShowFeedback(message, Mathf.Max(0.1f, duration));
			}
		}

		private void Reset()
		{
			player = GetComponent<PhysicsPlayerController>();
			playerSfx = GetComponent<NetworkPlayerSfx>();
			humanCrane = GetComponent<HumanCraneController>();
			handheldItems = GetComponent<HandheldItemController>();
			vitals = GetComponent<PlayerVitals>();
			ragdoll = GetComponent<CrewRagdoll>();
			ragdollSync = GetComponent<CrewRagdollSync>();
		}

		private void Awake()
		{
			player = GetComponent<PhysicsPlayerController>();
			playerSfx = GetComponent<NetworkPlayerSfx>();
			humanCrane = GetComponent<HumanCraneController>();
			handheldItems = GetComponent<HandheldItemController>();
			vitals = GetComponent<PlayerVitals>();
			ragdoll = GetComponent<CrewRagdoll>();
			ragdollSync = GetComponent<CrewRagdollSync>();
			ownerReach = Mathf.Clamp(startingReach, minimumReach, maximumReach);
			serverReach = ownerReach;
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			if (base.IsOwner && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
			{
				CreateMarkers();
			}
		}

		public override void OnNetworkDespawn()
		{
			if (base.IsServer)
			{
				bool restoreSpawnPose = base.NetworkManager != null && base.NetworkManager.IsListening && base.NetworkManager.ConnectedClients.ContainsKey(base.OwnerClientId);
				handheldItems?.ForceReleaseAllServer(restoreSpawnPose);
				ReleaseAllPlayerCarryRelationshipsServer();
			}
			RestorePropPlayerCollisionImmediately(leftLocalGrip.Grabbable);
			RestorePropPlayerCollisionImmediately(rightLocalGrip.Grabbable);
			foreach (var dropSeparationPair in dropSeparationPairs)
			{
				if (dropSeparationPair.Capsule != null && dropSeparationPair.Grabbable != null)
				{
					SetPropPlayerCollisionIgnored(dropSeparationPair.Grabbable, dropSeparationPair.Capsule, ignored: false);
				}
			}
			dropSeparationPairs.Clear();
			DestroyMarkers();
			base.OnNetworkDespawn();
		}

		private void Update()
		{
			if (!base.IsSpawned || !base.IsOwner || player == null || player.ViewCamera == null)
			{
				return;
			}
			Keyboard current = Keyboard.current;
			Mouse current2 = Mouse.current;
			bool flag = player.AcceptGameplayInput && !VehicleCrane.IsPlayerOperating(player) && !RecoveryViewerGiftActor.IsTankDriver(player);
			bool flag2 = IsBoundActionPressed(GameBindingAction.LeftGrab, current2?.leftButton);
			bool flag3 = IsBoundActionPressed(GameBindingAction.RightGrab, current2?.rightButton);
			bool flag4 = WasBoundActionPressed(GameBindingAction.LeftGrab, current2?.leftButton) || (flag2 && !previousLeftGrabPressed);
			bool flag5 = WasBoundActionPressed(GameBindingAction.RightGrab, current2?.rightButton) || (flag3 && !previousRightGrabPressed);
			bool flag6 = WasBoundActionReleased(GameBindingAction.LeftGrab, current2?.leftButton) || (!flag2 && previousLeftGrabPressed);
			bool flag7 = WasBoundActionReleased(GameBindingAction.RightGrab, current2?.rightButton) || (!flag3 && previousRightGrabPressed);
			bool flag8 = handheldItems != null && handheldItems.IsOwnerHandOccupied(HandSide.Left);
			bool flag9 = handheldItems != null && handheldItems.IsOwnerHandOccupied(HandSide.Right);
			if ((previousLeftHeldItemOccupied && !flag8) & flag2)
			{
				leftRequiresFreshGrabPress = true;
			}
			if ((previousRightHeldItemOccupied && !flag9) & flag3)
			{
				rightRequiresFreshGrabPress = true;
			}
			if (!flag2)
			{
				leftRequiresFreshGrabPress = false;
			}
			if (!flag3)
			{
				rightRequiresFreshGrabPress = false;
			}
			if (leftRequiresFreshGrabPress)
			{
				flag4 = false;
			}
			if (rightRequiresFreshGrabPress)
			{
				flag5 = false;
			}
			if (flag && player != null && ((flag4 && !flag8) || (flag5 && !flag9)) && HaystackDirector.TryCannonPitchFromHandsOwner(player, (sbyte)((flag4 && !flag8) ? 1 : (-1))))
			{
				if (flag4)
				{
					leftRequiresFreshGrabPress = true;
				}
				if (flag5)
				{
					rightRequiresFreshGrabPress = true;
				}
				flag4 = (flag5 = false);
			}
			if (flag)
			{
				if (current != null)
				{

					if (!RecoveryGiftPanel.ReservesNumberKeys && current.digit1Key.wasPressedThisFrame)
					{
						TrySelectHotbarSlotOwner(0);
					}
					if (!RecoveryGiftPanel.ReservesNumberKeys && current.digit2Key.wasPressedThisFrame)
					{
						TrySelectHotbarSlotOwner(1);
					}
					if (!RecoveryGiftPanel.ReservesNumberKeys && current.digit3Key.wasPressedThisFrame)
					{
						TrySelectHotbarSlotOwner(2);
					}
					if (!RecoveryGiftPanel.ReservesNumberKeys && current.digit4Key.wasPressedThisFrame)
					{
						TrySelectHotbarSlotOwner(3);
					}
					if (!RecoveryGiftPanel.ReservesNumberKeys && current.digit5Key.wasPressedThisFrame)
					{
						TrySelectHotbarSlotOwner(4);
					}
					if (!RecoveryGiftPanel.ReservesNumberKeys && current.digit6Key.wasPressedThisFrame)
					{
						TrySelectHotbarSlotOwner(5);
					}
					if (!RecoveryGiftPanel.ReservesNumberKeys && current.digit7Key.wasPressedThisFrame)
					{
						TrySelectHotbarSlotOwner(6);
					}
					if (current.gKey.wasPressedThisFrame && (handheldItems == null || !handheldItems.TryDropChargedThrowableOwner()))
					{
						TryDropEquippedHotbarOwner();
					}
				}
				Gamepad current3 = Gamepad.current;
				SteamInputRuntime instance = SteamInputRuntime.Instance;
				int num = 0;
				if (current3 != null)
				{
					if (current3.leftShoulder.wasPressedThisFrame)
					{
						num--;
					}
					if (current3.rightShoulder.wasPressedThisFrame)
					{
						num++;
					}
					if (current3.dpad.left.wasPressedThisFrame)
					{
						TrySelectHotbarSlotOwner(0);
					}
					if (current3.dpad.up.wasPressedThisFrame)
					{
						TrySelectHotbarSlotOwner(1);
					}
					if (current3.dpad.right.wasPressedThisFrame)
					{
						TrySelectHotbarSlotOwner(2);
					}
				}
				if (instance != null)
				{
					if (instance.WasNamedActionPressed("HotbarPrevious"))
					{
						num--;
					}
					if (instance.WasNamedActionPressed("HotbarNext"))
					{
						num++;
					}
				}
				if (num != 0)
				{
					TryCycleHotbarOwner((num > 0) ? 1 : (-1), includeHands: true);
				}
				bool num2 = (current3 != null && current3.buttonNorth.wasPressedThisFrame) || (instance != null && instance.WasNamedActionPressed("DropItem"));
				if ((current != null && current.xKey.wasPressedThisFrame) || (current3 != null && current3.rightStickButton.wasPressedThisFrame))
				{
					HaystackDirector.TryTogglePowerPoleLinkModeOwner(player);
					HaystackDirector.TryToggleBeltLiftDirectionOwner(player);
				}
				if ((current != null && current.bKey.wasPressedThisFrame) || (current3 != null && current3.selectButton.wasPressedThisFrame))
				{
					HaystackDirector.TryTogglePlacementGridOwner(player);
				}
				float num3 = current2?.scroll.ReadValue().y ?? 0f;
				bool num4 = leftLocalGrip.Active || rightLocalGrip.Active;
				if (Mathf.Abs(num3) <= 0.01f)
				{
					hotbarScrollNeedsRelease = false;
				}
				if (!num4 && !hotbarScrollNeedsRelease && Mathf.Abs(num3) > 0.01f && Time.unscaledTime >= nextHotbarScrollAllowedAt)
				{
					TryCycleHotbarOwner((num3 < 0f) ? 1 : (-1));
					nextHotbarScrollAllowedAt = Time.unscaledTime + hotbarScrollCooldownSeconds;
					hotbarScrollNeedsRelease = true;
				}
				bool num5 = WasBoundActionPressed(GameBindingAction.ReachIn, null);
				bool flag10 = WasBoundActionPressed(GameBindingAction.ReachOut, null);
				if ((num5 | flag10) && ((leftLocalGrip.Active || rightLocalGrip.Active) | flag2 | flag3))
				{
					ownerReach = Mathf.Clamp(ownerReach + (flag10 ? scrollReachStep : (0f - scrollReachStep)), minimumReach, maximumReach);
				}
				bool flag11 = leftLocalGrip.Active || rightLocalGrip.Active;
				if (flag11 && IsRotationModifierHeld)
				{
					Vector2 vector = current2?.delta.ReadValue() ?? Vector2.zero;
					Vector2 vector2 = ((LocalPauseSettingsService.Instance != null) ? LocalPauseSettingsService.Instance.ReadGamepadLook() : ((Gamepad.current != null) ? Gamepad.current.rightStick.ReadValue() : Vector2.zero));
					Vector2 vector3 = ((LocalPauseSettingsService.Instance != null) ? LocalPauseSettingsService.Instance.ReadSteamCameraDelta() : Vector2.zero);
					vector += vector3;
					vector += vector2 * (120f * Time.unscaledDeltaTime);
					ownerRotationOffset.x = Mathf.Clamp(ownerRotationOffset.x - vector.y * 0.12f, 0f - manipulationPitchLimit, manipulationPitchLimit);
					ownerRotationOffset.y = Mathf.Clamp(ownerRotationOffset.y + vector.x * 0.12f, 0f - manipulationYawLimit, manipulationYawLimit);
					ownerRotationCommand = Vector2.ClampMagnitude(new Vector2(vector.x, 0f - vector.y) * 0.08f, 1f);
				}
				else
				{
					ownerRotationCommand = Vector2.MoveTowards(ownerRotationCommand, Vector2.zero, Time.unscaledDeltaTime * 10f);
					if (!flag11)
					{
						ownerRotationOffset = Vector2.zero;
					}
				}
				PigNpcItem carriedPig = handheldItems?.GetHeldItem(HandSide.Right) as PigNpcItem
                    ?? handheldItems?.GetHeldItem(HandSide.Left) as PigNpcItem;
                bool courierLeft = flag4 || current2?.leftButton.wasPressedThisFrame == true;
				bool courierRight = flag5 || current2?.rightButton.wasPressedThisFrame == true;
				var swingDirector = HaystackDirector.ActiveLocalDirector;
                if (!carriedPig && courierLeft && swingDirector && swingDirector.FarmTasksActive)
                    swingDirector.ShowManualSwing(swingDirector.GetEquippedTool(player.OwnerClientId));
                if (!carriedPig && (courierLeft || courierRight) && RecoveryHayCourier.TryHit(player, courierLeft ? HandSide.Left : HandSide.Right))
					return;
				handheldItems?.UpdateOwnerTargeting();
				UpdateHoverTargets();
				bool consumeLeft = false;
				bool consumeRight = false;
				HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
				var farmTool = activeLocalDirector ? activeLocalDirector.GetEquippedTool(player.OwnerClientId) : HayTool.Hands;
                bool farmPull = activeLocalDirector && !activeLocalDirector.UsesProgressionModel(player,farmTool) && activeLocalDirector.FarmTasksActive && player.IsServer && (flag2 || (LocalGameSettings.AutoHayClearing && (farmTool is HayTool.Hands or HayTool.Bucket or HayTool.Shovel))) && !flag8 &&
                    !leftLocalGrip.Active && !leftHover.Valid && !handheldItems?.HoveredWorldItem && !handheldItems?.HoveredPickupItem &&
                    farmTool is HayTool.Hands or HayTool.Bucket or HayTool.Shovel or HayTool.Pitchfork &&
                    player.ViewCamera && activeLocalDirector.TryRapidSweepContact(player.ViewCamera.ViewportPointToRay(new Vector3(.5f,.5f)),out _);
                if (carriedPig)
                {
                    if (flag5) carriedPig.BeginChargedThrowOwner(handheldItems);
                    if (flag7) carriedPig.ReleaseChargedThrowOwner(handheldItems);
                    consumeRight = true;
                    consumeLeft = true;
                }
                else if (farmPull)
                {
                    consumeLeft = true;
                    if (Time.unscaledTime >= nextLeftHarvestAt)
                    {
                        nextLeftHarvestAt = Time.unscaledTime + (farmTool switch {
                            HayTool.Hands => HaystackDirector.NormalHandGrabInterval,
                            HayTool.Shovel => HaystackDirector.ShovelStrokeInterval,
                            _ => .22f
                        });
                        var aim = player.ViewCamera.ViewportPointToRay(new Vector3(.5f,.5f));
                        bool pullToLeft=HayPullFeel.NextSide(player.ViewCamera)<0;
                        int paid = activeLocalDirector.RapidSweepHayServer(player.OwnerClientId, aim, player.transform.right*(pullToLeft?-1f:1f), farmTool, out var contact);
                        if (paid > 0)
                        {
                            DigOddity.TryShow(contact, player.ViewCamera, pullToLeft ? -1f : 1f, tool: farmTool);
                            HayPullFeel.Play(player,contact,pullToLeft?HandSide.Left:HandSide.Right);

                            HaySalePopupPool.Show(contact + Vector3.up*.2f, paid);
                            activeLocalDirector.ObserveDirectFarmSale(farmTool);
                        }
                    }
                }
                else if (activeLocalDirector != null && activeLocalDirector.EquippedItemOccupiesHands(player.OwnerClientId))
				{
					handheldItems?.CancelPhysicalChargedThrowPresentationOwner();
					RadioItem radioItem = handheldItems?.HoveredWorldItem as RadioItem;
					bool flag12 = flag4 && radioItem != null && radioItem.AcceptsWorldButtons;
					bool flag13 = flag5 && radioItem != null && radioItem.AcceptsWorldButtons;
					if (flag12)
					{
						radioItem.TryToggleWorldPowerOwner(handheldItems);
					}
					if (flag13)
					{
						radioItem.TryCycleWorldTrackOwner(handheldItems);
					}
					consumeLeft = true;
					consumeRight = true;
					HayTool equippedTool = activeLocalDirector.GetEquippedTool(player.OwnerClientId);
					bool num6 = ContinuousToolInputPolicy.UsesHeldTrigger(equippedTool);
					bool flag14 = HotbarThrowableInventory.IsThrowableTool(equippedTool);
					bool flag15 = equippedTool == HayTool.Bomb || equippedTool == HayTool.Dynamite || equippedTool == HayTool.UnlabeledPills || equippedTool == HayTool.AirstrikeRemote || activeLocalDirector.HasEquippedPrize(player.OwnerClientId);
					bool flag16 = equippedTool == HayTool.Radio;
					if (num6)
					{
						if (flag4 && !flag12)
						{
							HaystackDirector.TrySetEquippedToolUseHeldOwner(player, held: true);
						}
						if (flag6)
						{
							HaystackDirector.TrySetEquippedToolUseHeldOwner(player, held: false);
						}
					}
					else if ((flag4 || ((FullGameFeatures.Enabled & flag2) && Time.unscaledTime >= nextLeftHarvestAt && (equippedTool == HayTool.Shovel || equippedTool == HayTool.Pitchfork || equippedTool == HayTool.Bucket))) && (!flag14 | flag15) && !flag12)
					{
						nextLeftHarvestAt = Time.unscaledTime + (float)activeLocalDirector.ToolInputInterval(equippedTool, player.OwnerClientId);
						HaystackDirector.TryUseEquippedToolPrimaryOwner(player, !flag4);
					}
					if (flag14)
					{
						if (flag5 && !flag13)
						{
							HaystackDirector.TrySetEquippedBuriedThrowChargeOwner(player, charging: true);
						}
						if (flag7)
						{
							HaystackDirector.TrySetEquippedBuriedThrowChargeOwner(player, charging: false);
						}
					}
					else if (flag16)
					{
						if (flag5 && !flag13)
						{
							RadioItem.BeginHeldRadioSecondaryOwner(player);
						}
						if (flag3 && !flag13)
						{
							RadioItem.RefreshHeldRadioSecondaryOwner(player);
						}
						if (flag7)
						{
							RadioItem.ReleaseHeldRadioSecondaryOwner(player);
						}
					}
					else if (flag5 && !flag13)
					{
						HaystackDirector.TryUseEquippedToolSecondaryOwner(player);
					}
					if (flag3 && !flag13 && (flag14 | flag16))
					{
						BuriedFindPolishPresentation.RefreshHotbarThrowCharge();
					}
				}
				else
				{
					if (flag4)
					{
						leftTopUpHeld = HaystackDirector.TryHandleAimedHayTopUpOwner(player, this, HandSide.Left, heldRepeat: false);
					}
					else if ((leftTopUpHeld & flag2) && Time.unscaledTime >= nextLeftHarvestAt)
					{
						HaystackDirector.TryHandleAimedHayTopUpOwner(player, this, HandSide.Left, heldRepeat: true);
					}
					bool flag17 = leftTopUpHeld;
					if (flag17 && (flag4 || Time.unscaledTime >= nextLeftHarvestAt))
					{
						nextLeftHarvestAt = Time.unscaledTime + 0.2f;
					}
					if (flag6)
					{
						leftTopUpHeld = false;
					}
					handheldItems?.ProcessOwnerHandInput(flag4 && !flag17, flag6 && !flag17, flag2 && !flag17, flag5, flag7, flag3, out consumeLeft, out consumeRight);
					consumeLeft |= flag17;
				}
				bool flag19 = (FullGameFeatures.Enabled & flag2) && Time.unscaledTime >= nextLeftHarvestAt;
				if (flag19)
				{
					nextLeftHarvestAt = Time.unscaledTime + 0.2f;
				}
				if (!consumeLeft && (flag4 | flag19) && !leftLocalGrip.Active && HaystackDirector.TryHandleAimedHayPickupOwner(player, this, HandSide.Left))
				{
					consumeLeft = true;
				}
				if (!consumeLeft)
				{
                    if (flag4 && activeLocalDirector && activeLocalDirector.FarmTasksActive && farmTool == HayTool.Hands &&
                        !flag8 && !leftLocalGrip.Active && !leftHover.Valid && !handheldItems?.HoveredWorldItem &&
                        !handheldItems?.HoveredPickupItem)
                        HayPullFeel.PlayEmptyGrab(player);
					HandleHandButton(HandSide.Left, flag4, flag6);
				}
				if (!consumeRight)
				{
					HandleHandButton(HandSide.Right, flag5, flag7);
				}
				bool flag21 = WasBoundActionPressed(GameBindingAction.Configure, current?.fKey) && HaystackDirector.TryHandleAimedConfigurationOwner(player);
				if (num2 && !flag21 && (handheldItems == null || !handheldItems.TryDropChargedThrowableOwner()))
				{
					TryDropEquippedHotbarOwner();
				}
				if (WasBoundActionPressed(GameBindingAction.Interact, current?.eKey) && !TryHandleUseOwner() && (HasLocalGrip || RepairSocket.IsAimingAtSocketOwner(player)))
				{
					RequestRepairServerRpc();
				}
			}
			else
			{
				ownerRotationCommand = Vector2.zero;
				if (previousGameplayInput)
				{
					if (RecoveryMeteorLasso.BlocksInput(player))
						handheldItems?.CancelPhysicalChargedThrowPresentationOwner();
					else
						handheldItems?.ReleaseOwnerItemsForInputLoss();
					if (leftLocalGrip.Active || previousLeftGrabPressed)
					{
						ReleaseGrabServerRpc(HandSide.Left);
					}
					if (rightLocalGrip.Active || previousRightGrabPressed)
					{
						ReleaseGrabServerRpc(HandSide.Right);
					}
				}
			}
			previousLeftGrabPressed = flag2;
			previousRightGrabPressed = flag3;
			previousLeftHeldItemOccupied = flag8;
			previousRightHeldItemOccupied = flag9;
			previousGameplayInput = flag;
			byte b = (byte)((IsOwnerPointing(HandSide.Left) ? 1 : 0) | (IsOwnerPointing(HandSide.Right) ? 2 : 0));
			if (networkPointingMask.Value != b)
			{
				networkPointingMask.Value = b;
			}
			EnsureMarkerRenderHook();
			if (Time.unscaledTime >= nextTargetSendTime)
			{
				nextTargetSendTime = Time.unscaledTime + 1f / targetSendRate;
				SubmitHandTargetsServerRpc(ownerReach, ownerRotationOffset, ownerRotationCommand, ++ownerTargetSequence);
			}
		}

		private bool TrySelectHotbarSlotOwner(int slot)
		{
			if (!HaystackDirector.TrySelectLocalHotbarOwner(player, slot))
			{
				return false;
			}
			CancelThrowableChargeForEquipmentChangeOwner();
			return true;
		}

		private bool TryCycleHotbarOwner(int direction, bool includeHands = false)
		{
			if (!HaystackDirector.TryCycleLocalHotbarOwner(player, direction, includeHands))
			{
				return false;
			}
			CancelThrowableChargeForEquipmentChangeOwner();
			return true;
		}

		private bool TryDropEquippedHotbarOwner()
		{
			if (!HaystackDirector.TryDropEquippedToolOwner(player))
			{
				return false;
			}
			CancelThrowableChargeForEquipmentChangeOwner();
			return true;
		}

		private void CancelThrowableChargeForEquipmentChangeOwner()
		{
			handheldItems?.CancelPhysicalChargedThrowForEquipmentChangeOwner();
			RadioItem.CancelHeldRadioSecondaryForEquipmentChangeOwner(player);
			BuriedFindPolishPresentation.SetHotbarThrowCharge(charging: false, 1f);
		}

		private void FixedUpdate()
		{
			if (base.IsSpawned)
			{
				TickDropSeparationServer();
			}
			if (!base.IsSpawned || !base.IsServer || player == null || player.Body == null)
			{
				return;
			}
			ValidateServerGrip(leftServerGrip, HandSide.Left);
			ValidateServerGrip(rightServerGrip, HandSide.Right);
			if (!player.IsBodyHeldKinematic)
			{
				SuspendGripsUnderfootServer();
				TrackFallingDropEvidence(leftServerGrip);
				TrackFallingDropEvidence(rightServerGrip);
				int num = 0;
				if (leftServerGrip.Kind == TargetKind.Grabbable)
				{
					num++;
				}
				if (rightServerGrip.Kind == TargetKind.Grabbable)
				{
					num++;
				}
				float forceBudget = perPlayerForceBudget / (float)Mathf.Max(1, num);
				int num2 = 0;
				if (leftServerGrip.Kind == TargetKind.Player)
				{
					num2++;
				}
				if (rightServerGrip.Kind == TargetKind.Player)
				{
					num2++;
				}
				float forceBudget2 = playerForceBudget / (float)Mathf.Max(1, num2);
				ApplyObjectGrip(leftServerGrip, HandSide.Left, forceBudget);
				ApplyObjectGrip(rightServerGrip, HandSide.Right, forceBudget);
				ApplyPlayerGrip(leftServerGrip, HandSide.Left, forceBudget2);
				ApplyPlayerGrip(rightServerGrip, HandSide.Right, forceBudget2);
				ApplyLedgeGrip(leftServerGrip, HandSide.Left);
				ApplyLedgeGrip(rightServerGrip, HandSide.Right);
				ApplyDeliberateRotation();
				DampHeldObjectSpinServer();
				serverRotationCommand = Vector2.MoveTowards(serverRotationCommand, Vector2.zero, Time.fixedDeltaTime * 8f);
			}
		}

		private void TrackFallingDropEvidence(ServerGrip grip)
		{
			if (grip.Kind == TargetKind.Grabbable && !(grip.Grabbable == null) && !(grip.Grabbable.Body == null) && grip.Grabbable.Body.linearVelocity.y <= -0.35f)
			{
				grip.PreserveFallingDropUntil = Time.time + 0.35f;
			}
		}

		public static bool ShouldPreserveFallingDropPose(bool playerGrounded, float bodyVerticalVelocity, float serverTime, float preserveFallingDropUntil)
		{
			if (playerGrounded && !(bodyVerticalVelocity < -0.5f))
			{
				return preserveFallingDropUntil >= serverTime;
			}
			return true;
		}

		private void SuspendGripsUnderfootServer()
		{
			bool flag = leftServerGrip.Kind == TargetKind.Grabbable && leftServerGrip.Grabbable != null;
			bool flag2 = rightServerGrip.Kind == TargetKind.Grabbable && rightServerGrip.Grabbable != null;
			if (!flag && !flag2)
			{
				return;
			}
			int num = Physics.SphereCastNonAlloc(player.Body.position + Vector3.up * 0.3f, layerMask: CrewRagdoll.ExcludeFrom(-1), radius: 0.3f, direction: Vector3.down, results: UnderfootHits, maxDistance: 0.8f, queryTriggerInteraction: QueryTriggerInteraction.Ignore);
			Rigidbody rigidbody = null;
			float num2 = float.MaxValue;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = UnderfootHits[i];
				if (!(raycastHit.collider == null) && !(raycastHit.distance >= num2))
				{
					Rigidbody rigidbody2 = raycastHit.rigidbody;
					if (!(rigidbody2 == player.Body) && !raycastHit.collider.transform.IsChildOf(base.transform))
					{
						num2 = raycastHit.distance;
						rigidbody = rigidbody2;
					}
				}
			}
			if (rigidbody != null && ((flag && leftServerGrip.Grabbable.Body == rigidbody) || (flag2 && rightServerGrip.Grabbable != null && rightServerGrip.Grabbable.Body == rigidbody)))
			{
				lastUnderfootBody = rigidbody;
				lastUnderfootBodyAt = Time.time;
			}
			bool flag3 = lastUnderfootBody != null && Time.time - lastUnderfootBodyAt < 0.75f;
			if (flag)
			{
				leftServerGrip.SuspendedUnderfoot = (rigidbody != null && leftServerGrip.Grabbable.Body == rigidbody) || (flag3 && leftServerGrip.Grabbable.Body == lastUnderfootBody);
			}
			if (flag2)
			{
				rightServerGrip.SuspendedUnderfoot = (rigidbody != null && rightServerGrip.Grabbable != null && rightServerGrip.Grabbable.Body == rigidbody) || (flag3 && rightServerGrip.Grabbable != null && rightServerGrip.Grabbable.Body == lastUnderfootBody);
			}
		}

		[ServerRpc]
		private void RequestGrabServerRpc(HandSide hand, NetworkObjectReference targetReference, int pointIndex, byte requestedKindValue)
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
				FastBufferWriter bufferWriter = __beginSendServerRpc(1440421857u, serverRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in hand, default(FastBufferWriter.ForEnums));
				bufferWriter.WriteValueSafe(in targetReference, default(FastBufferWriter.ForNetworkSerializable));
				BytePacker.WriteValueBitPacked(bufferWriter, pointIndex);
				bufferWriter.WriteValueSafe(in requestedKindValue, default(FastBufferWriter.ForPrimitives));
				__endSendServerRpc(ref bufferWriter, 1440421857u, serverRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsServer && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			ServerGrip serverGrip = GetServerGrip(hand);
			NetworkObject networkObject = null;
			TargetKind targetKind = (TargetKind)requestedKindValue;
			if (player == null || player.IsCollapsed)
			{
				SendGrabResult(hand, accepted: false, networkObject, pointIndex, targetKind, "You are down");
				return;
			}
			if (serverGrip.Active || (handheldItems != null && handheldItems.IsServerHandOccupied(hand)) || !targetReference.TryGet(out networkObject))
			{
				SendGrabResult(hand, accepted: false, networkObject, pointIndex, targetKind, "Hand or target unavailable");
				return;
			}
			switch (targetKind)
			{
			case TargetKind.Ledge:
			{
				LedgeAnchor component4 = networkObject.GetComponent<LedgeAnchor>();
				if (component4 == null)
				{
					SendGrabResult(hand, accepted: false, networkObject, pointIndex, targetKind, "Ledge point unavailable");
					break;
				}
				if (!TryUnequipHotbarForWorldCarryServer() || !TryReserveLedgePoint(component4, networkObject.transform, hand, ref pointIndex))
				{
					SendGrabResult(hand, accepted: false, networkObject, pointIndex, targetKind, string.Empty);
					break;
				}
				serverGrip.Kind = TargetKind.Ledge;
				serverGrip.Ledge = component4;
				serverGrip.PointIndex = pointIndex;
				playerSfx?.PlayGrabServer(hand);
				SendGrabResult(hand, accepted: true, networkObject, pointIndex, targetKind, string.Empty);
				break;
			}
			case TargetKind.Player:
			{
				TwoHandGrabController component5 = networkObject.GetComponent<TwoHandGrabController>();
				if (!CanGrabPlayerTarget(component5, out var rejection) || leftServerGrip.Active || rightServerGrip.Active || (handheldItems != null && (handheldItems.IsServerHandOccupied(HandSide.Left) || handheldItems.IsServerHandOccupied(HandSide.Right))))
				{
					SendGrabResult(hand, accepted: false, networkObject, pointIndex, targetKind, string.IsNullOrEmpty(rejection) ? "Both hands must be free to carry a crewmate" : rejection);
					break;
				}
				if (!TryUnequipHotbarForWorldCarryServer())
				{
					SendGrabResult(hand, accepted: false, networkObject, pointIndex, targetKind, string.Empty);
					break;
				}
				if (!TryReserveDownedPlayerPair(component5, pointIndex, out var leftPoint, out var rightPoint))
				{
					SendGrabResult(hand, accepted: false, networkObject, pointIndex, targetKind, "Crewmate grab points are unavailable");
					break;
				}
				ConfigurePlayerGrip(leftServerGrip, component5, leftPoint);
				ConfigurePlayerGrip(rightServerGrip, component5, rightPoint);
				playerSfx?.PlayGrabServer(HandSide.Left);
				playerSfx?.PlayGrabServer(HandSide.Right);
				SendGrabResult(HandSide.Left, accepted: true, networkObject, leftPoint, targetKind, string.Empty);
				SendGrabResult(HandSide.Right, accepted: true, networkObject, rightPoint, targetKind, string.Empty);
				break;
			}
			default:
				SendGrabResult(hand, accepted: false, networkObject, pointIndex, targetKind, "Invalid grab target");
				break;
			case TargetKind.Grabbable:
			{
				GrabbableBody component = networkObject.GetComponent<GrabbableBody>();
				if (component != null)
				{
					ConveyorRider.Detach(component.Body);
				}
				if (component == null || component.Body.isKinematic)
				{
					SendGrabResult(hand, accepted: false, networkObject, pointIndex, targetKind, "Grab point unavailable");
					break;
				}
				HandheldItem component2 = component.GetComponent<HandheldItem>();
				if (component2 != null && component2.IsWorldPickup)
				{
					SendGrabResult(hand, accepted: false, networkObject, pointIndex, targetKind, "Pick up " + component2.DisplayName + " as an item");
					break;
				}
				if (!TryUnequipHotbarForWorldCarryServer())
				{
					SendGrabResult(hand, accepted: false, networkObject, pointIndex, targetKind, string.Empty);
					break;
				}
				HayWheelbarrowVehicle component3 = component.GetComponent<HayWheelbarrowVehicle>();
				if (component3 != null)
				{
					TryBeginWheelbarrowPushServer(hand, component, component3, networkObject, pointIndex);
					break;
				}
				if (!TryReserveGrabbablePoint(component, networkObject.transform, hand, ref pointIndex))
				{
					SendGrabResult(hand, accepted: false, networkObject, pointIndex, targetKind, "Grab point unavailable");
					break;
				}
				serverGrip.Kind = TargetKind.Grabbable;
				serverGrip.Grabbable = component;
				serverGrip.PointIndex = pointIndex;
				serverGrip.AcquiredAt = Time.time;
				BeginPropPlayerCollisionIgnore(component);
				playerSfx?.PlayGrabServer(hand);
				SendGrabResult(hand, accepted: true, networkObject, pointIndex, targetKind, string.Empty);
				break;
			}
			}
		}

		private bool TryUnequipHotbarForWorldCarryServer()
		{
			HaystackDirector haystackDirector = HaystackDirector.ForClient(base.OwnerClientId, server: true);
			if (!(haystackDirector == null))
			{
				return haystackDirector.TryUnequipHotbarForWorldCarryServer(player);
			}
			return true;
		}

		private void TryBeginWheelbarrowPushServer(HandSide requestedHand, GrabbableBody grabbable, HayWheelbarrowVehicle wheelbarrow, NetworkObject targetObject, int requestedPointIndex)
		{
			if (player == null || grabbable == null || wheelbarrow == null || targetObject == null || !wheelbarrow.HasCompletePushRig || requestedPointIndex < 0 || requestedPointIndex >= grabbable.PointCount)
			{
				SendGrabResult(requestedHand, accepted: false, targetObject, requestedPointIndex, TargetKind.Grabbable, "Wheelbarrow handles are unavailable");
				return;
			}
			bool flag = !leftServerGrip.Active && !rightServerGrip.Active && (handheldItems == null || (!handheldItems.IsServerHandOccupied(HandSide.Left) && !handheldItems.IsServerHandOccupied(HandSide.Right)));
			Vector3 point = wheelbarrow.PushInteractionPoint(player.ServerEyePosition);
			bool flag2 = ValidateTargetPoint(grabbable.transform, point, -1f, Vector3.zero);
			if (!flag || !flag2 || player == null || !player.IsGrounded || (humanCrane != null && humanCrane.IsMounted))
			{
				SendGrabResult(requestedHand, accepted: false, targetObject, requestedPointIndex, TargetKind.Grabbable, flag ? "Wheelbarrow handles are unavailable" : "Both hands must be free");
				return;
			}
			int num = 0;
			int num2 = 1;
			if (!grabbable.TryReservePoint(base.OwnerClientId, HandSide.Left, num))
			{
				SendGrabResult(requestedHand, accepted: false, targetObject, requestedPointIndex, TargetKind.Grabbable, "Wheelbarrow is already in use");
				return;
			}
			if (!grabbable.TryReservePoint(base.OwnerClientId, HandSide.Right, num2))
			{
				grabbable.ReleasePoint(base.OwnerClientId, HandSide.Left, num);
				SendGrabResult(requestedHand, accepted: false, targetObject, requestedPointIndex, TargetKind.Grabbable, "Wheelbarrow is already in use");
				return;
			}
			ConfigureGrabbableGrip(leftServerGrip, grabbable, num);
			ConfigureGrabbableGrip(rightServerGrip, grabbable, num2);
			wheelbarrow.BeginPushServer(player);
			BeginPropPlayerCollisionIgnore(grabbable);
			playerSfx?.PlayGrabServer(HandSide.Left);
			SendGrabResult(HandSide.Left, accepted: true, targetObject, num, TargetKind.Grabbable, string.Empty);
			SendGrabResult(HandSide.Right, accepted: true, targetObject, num2, TargetKind.Grabbable, string.Empty);
		}

		internal bool TryAttachPromotedHayPieceServer(HandSide hand, HayPiecePickup pickup)
		{
			if (!base.IsServer || pickup == null || pickup.NetworkObject == null || !pickup.NetworkObject.IsSpawned || player == null || player.IsCollapsed)
			{
				return false;
			}
			string result;
			if (pickup.IsNeedle)
			{
				HaystackDirector haystackDirector = HaystackDirector.ForClient(base.OwnerClientId, server: true);
				if ((object)haystackDirector != null && !haystackDirector.IsBonusSearchLevel)
				{
					return haystackDirector.TryCollectNeedleServer(base.OwnerClientId, pickup, out result, hand);
				}
			}
			if ((object)handheldItems == null)
			{
				handheldItems = GetComponent<HandheldItemController>();
			}
			if (handheldItems == null || !IsServerHandFree(hand) || !pickup.TryPickupDirectlyFromDomeServer(handheldItems, hand, out result))
			{
				return false;
			}
			return true;
		}

		[ServerRpc]
		private void ReleaseGrabServerRpc(HandSide hand)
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
				FastBufferWriter bufferWriter = __beginSendServerRpc(1556743182u, serverRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in hand, default(FastBufferWriter.ForEnums));
				__endSendServerRpc(ref bufferWriter, 1556743182u, serverRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ReleaseServerGrip(hand, notifyOwner: true, emitSfx: true, validateDropObstruction: true);
			}
		}

		[ServerRpc]
		private void RequestEatInsectServerRpc(NetworkObjectReference insectReference)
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
				FastBufferWriter bufferWriter = __beginSendServerRpc(1938812972u, serverRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in insectReference, default(FastBufferWriter.ForNetworkSerializable));
				__endSendServerRpc(ref bufferWriter, 1938812972u, serverRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsServer && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (!insectReference.TryGet(out var networkObject) || networkObject == null || !networkObject.IsSpawned)
			{
				EatInsectResultClientRpc("That insect is gone");
				return;
			}
			GrabbableBody component = networkObject.GetComponent<GrabbableBody>();
			EdibleInsectKind edibleInsectKind = ResolveEdibleInsectKind(networkObject.gameObject);
			if (edibleInsectKind == EdibleInsectKind.None || component == null || !IsHoldingGrabbableServer(component) || vitals == null || vitals.IsDowned || Vector3.Distance(base.transform.position, networkObject.transform.position) > maximumTetherStretch)
			{
				EatInsectResultClientRpc("Hold the insect before eating it");
				return;
			}
			ForceReleaseGrabbableForAllPlayersServer(component);
			networkObject.Despawn();
			switch (edibleInsectKind)
			{
			case EdibleInsectKind.Beetle:
				vitals.HealServer(18);
				break;
			case EdibleInsectKind.Ant:
				vitals.HealServer(8);
				break;
			case EdibleInsectKind.Scorpion:
				StartCoroutine(ApplyScorpionPoisonServer());
				break;
			}
		}

		private IEnumerator ApplyScorpionPoisonServer()
		{
			for (int tick = 0; tick < 5; tick++)
			{
				yield return new WaitForSeconds((tick == 0) ? 0.35f : 0.8f);
				if (!base.IsSpawned || !base.IsServer || vitals == null || vitals.IsDowned)
				{
					break;
				}
				vitals.ApplyDamageServer(4);
			}
		}

		[ClientRpc]
		private void EatInsectResultClientRpc(string message)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(975082892u, clientRpcParams, RpcDelivery.Reliable);
				bool value = message != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(message);
				}
				__endSendClientRpc(ref bufferWriter, 975082892u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsOwner)
				{
					ShowFeedback(message, 2.5f);
				}
			}
		}

		[ServerRpc(Delivery = RpcDelivery.Unreliable)]
		private void SubmitHandTargetsServerRpc(float reach, Vector2 rotationOffset, Vector2 rotationCommand, uint sequence)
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
				FastBufferWriter bufferWriter = __beginSendServerRpc(3296109173u, serverRpcParams, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in reach, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in rotationOffset);
				bufferWriter.WriteValueSafe(in rotationCommand);
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				__endSendServerRpc(ref bufferWriter, 3296109173u, serverRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsServer && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (IsNewerSequence(sequence, lastServerTargetSequence) && IsFinite(reach) && IsFinite(rotationOffset.x) && IsFinite(rotationOffset.y) && IsFinite(rotationCommand.x) && IsFinite(rotationCommand.y))
			{
				lastServerTargetSequence = sequence;
				serverReach = Mathf.Clamp(reach, minimumReach, maximumReach);
				if (!leftServerGrip.Active && !rightServerGrip.Active)
				{
					serverRotationOffset = Vector2.zero;
					serverRotationCommand = Vector2.zero;
				}
				else
				{
					serverRotationOffset = new Vector2(Mathf.Clamp(rotationOffset.x, 0f - manipulationPitchLimit, manipulationPitchLimit), Mathf.Clamp(rotationOffset.y, 0f - manipulationYawLimit, manipulationYawLimit));
					serverRotationCommand = Vector2.ClampMagnitude(rotationCommand, 1f);
				}
			}
		}

		[ServerRpc]
		private void RequestRepairServerRpc()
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
				FastBufferWriter bufferWriter = __beginSendServerRpc(1657085993u, serverRpcParams, RpcDelivery.Reliable);
				__endSendServerRpc(ref bufferWriter, 1657085993u, serverRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsServer && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			GrabbableBody grabbable = leftServerGrip.Grabbable;
			GrabbableBody grabbable2 = rightServerGrip.Grabbable;
			if (grabbable == null && grabbable2 == null)
			{
				RepairResultClientRpc(success: false, "Hold the Tower Module or Replacement Fuse and place it in its glowing socket");
				return;
			}
			RepairSocket[] array = UnityEngine.Object.FindObjectsByType<RepairSocket>(FindObjectsSortMode.None);
			GrabbableBody[] array2 = new GrabbableBody[2] { grabbable, grabbable2 };
			for (int i = 0; i < array2.Length; i++)
			{
				GrabbableBody grabbableBody = array2[i];
				if (grabbableBody == null || (i > 0 && grabbableBody == array2[0]))
				{
					continue;
				}
				for (int j = 0; j < array.Length; j++)
				{
					if (array[j] != null && array[j].TryAccept(grabbableBody))
					{
						NetworkPoseSnap.SnapIfPresent(grabbableBody.gameObject);
						ReleaseMatchingBodyForAllPlayers(grabbableBody);
						MissionCargoIntegrity component = grabbableBody.GetComponent<MissionCargoIntegrity>();
						string message = ((NetworkLevelCoordinator.Instance != null && NetworkLevelCoordinator.Instance.IsComplete) ? "Tower repairs complete!" : ((component != null && component.Kind == MissionCargoKind.ReplacementFuse) ? "Fuse replaced - install the Tower Module at the top." : "Tower Module installed."));
						RepairResultClientRpc(success: true, message);
						return;
					}
				}
			}
			MissionCargoIntegrity missionCargoIntegrity = ((grabbable != null) ? grabbable.GetComponent<MissionCargoIntegrity>() : ((grabbable2 != null) ? grabbable2.GetComponent<MissionCargoIntegrity>() : null));
			string message2 = ((missionCargoIntegrity != null && missionCargoIntegrity.IsBroken) ? ("The " + missionCargoIntegrity.DisplayName + " is broken; the run has failed.") : "Move the held repair part fully into its matching glowing socket first");
			RepairResultClientRpc(success: false, message2);
		}

		[ClientRpc]
		private void GrabResultClientRpc(HandSide hand, bool accepted, NetworkObjectReference targetReference, int pointIndex, byte targetKindValue, string message)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(2499788125u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in hand, default(FastBufferWriter.ForEnums));
				bufferWriter.WriteValueSafe(in accepted, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in targetReference, default(FastBufferWriter.ForNetworkSerializable));
				BytePacker.WriteValueBitPacked(bufferWriter, pointIndex);
				bufferWriter.WriteValueSafe(in targetKindValue, default(FastBufferWriter.ForPrimitives));
				bool value = message != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(message);
				}
				__endSendClientRpc(ref bufferWriter, 2499788125u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsClient && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (!accepted || !targetReference.TryGet(out var networkObject))
			{
				if (base.IsOwner)
				{
					ShowFeedback(string.IsNullOrEmpty(message) ? "Grab rejected by host" : message);
				}
				return;
			}
			TargetKind targetKind = (TargetKind)targetKindValue;
			LocalGrip grip = new LocalGrip
			{
				Kind = targetKind,
				NetworkObject = networkObject,
				Ledge = ((targetKind == TargetKind.Ledge) ? networkObject.GetComponent<LedgeAnchor>() : null),
				Grabbable = ((targetKind == TargetKind.Grabbable) ? networkObject.GetComponent<GrabbableBody>() : null),
				PlayerTarget = ((targetKind == TargetKind.Player) ? networkObject.GetComponent<TwoHandGrabController>() : null),
				PointIndex = pointIndex
			};
			SetLocalGrip(hand, grip);
		}

		[ClientRpc]
		private void GripReleasedClientRpc(HandSide hand)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(1377451002u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in hand, default(FastBufferWriter.ForEnums));
				__endSendClientRpc(ref bufferWriter, 1377451002u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ClearLocalGrip(hand);
			}
		}

		[ClientRpc]
		private void RepairResultClientRpc(bool success, string message)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(1738079641u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in success, default(FastBufferWriter.ForPrimitives));
				bool value = message != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(message);
				}
				__endSendClientRpc(ref bufferWriter, 1738079641u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsOwner)
				{
					ShowFeedback(message, success ? 4f : 2.4f);
				}
			}
		}

		public void ForceReleaseAllServer(bool emitSfx = false, bool restoreHandheldSpawnPose = false)
		{
			if (base.IsServer)
			{
				ReleaseServerGrip(HandSide.Left, notifyOwner: true, emitSfx);
				ReleaseServerGrip(HandSide.Right, notifyOwner: true, emitSfx);
				handheldItems?.ForceReleaseAllServer(restoreHandheldSpawnPose);
			}
		}

		internal bool ReleaseWorldCarryForHotbarSelectionServer()
		{
			if (!base.IsServer)
			{
				return false;
			}
			if ((object)handheldItems == null)
			{
				handheldItems = GetComponent<HandheldItemController>();
			}
			if (!leftServerGrip.Active && !rightServerGrip.Active && (!(handheldItems != null) || !handheldItems.HasAnyHeldItemServer))
			{
				return false;
			}
			ReleaseServerGrip(HandSide.Left, notifyOwner: true, emitSfx: true, validateDropObstruction: true);
			ReleaseServerGrip(HandSide.Right, notifyOwner: true, emitSfx: true, validateDropObstruction: true);
			handheldItems?.ForceReleaseAllServer(restoreSpawnPose: false);
			return true;
		}

		public void ReleaseAllPlayerCarryRelationshipsServer(bool restoreHandheldSpawnPose = false, bool preserveHeldItems = false)
		{
			if (!base.IsServer)
			{
				return;
			}
			if (preserveHeldItems)
			{
				ReleaseServerGrip(HandSide.Left, notifyOwner: true, emitSfx: false);
				ReleaseServerGrip(HandSide.Right, notifyOwner: true, emitSfx: false);
			}
			else
			{
				ForceReleaseAllServer(emitSfx: false, restoreHandheldSpawnPose);
			}
			TwoHandGrabController[] array = UnityEngine.Object.FindObjectsByType<TwoHandGrabController>(FindObjectsSortMode.None);
			foreach (TwoHandGrabController twoHandGrabController in array)
			{
				if (!(twoHandGrabController == null) && twoHandGrabController.IsServer)
				{
					if (twoHandGrabController.leftServerGrip.Kind == TargetKind.Player && twoHandGrabController.leftServerGrip.PlayerTarget == this)
					{
						twoHandGrabController.ReleaseServerGrip(HandSide.Left, notifyOwner: true, emitSfx: false);
					}
					if (twoHandGrabController.rightServerGrip.Kind == TargetKind.Player && twoHandGrabController.rightServerGrip.PlayerTarget == this)
					{
						twoHandGrabController.ReleaseServerGrip(HandSide.Right, notifyOwner: true, emitSfx: false);
					}
				}
			}
			ReleaseAllPlayerPoints();
		}

		private bool TryReservePlayerPoint(ulong clientId, HandSide hand, int pointIndex)
		{
			if (!base.IsServer || pointIndex < 0 || pointIndex >= playerPointReservations.Length)
			{
				return false;
			}
			PlayerPointReservation playerPointReservation = playerPointReservations[pointIndex];
			if (playerPointReservation.Occupied)
			{
				if (playerPointReservation.ClientId == clientId)
				{
					return playerPointReservation.Hand == hand;
				}
				return false;
			}
			for (int i = 0; i < playerPointReservations.Length; i++)
			{
				PlayerPointReservation playerPointReservation2 = playerPointReservations[i];
				if (playerPointReservation2.Occupied && playerPointReservation2.ClientId == clientId && playerPointReservation2.Hand == hand)
				{
					return false;
				}
			}
			playerPointReservations[pointIndex] = new PlayerPointReservation
			{
				Occupied = true,
				ClientId = clientId,
				Hand = hand
			};
			RefreshReplicatedCarrierState();
			return true;
		}

		private bool IsPlayerPointAvailable(int pointIndex)
		{
			if (pointIndex >= 0 && pointIndex < playerPointReservations.Length)
			{
				return !playerPointReservations[pointIndex].Occupied;
			}
			return false;
		}

		private bool IsPlayerPointReservedBy(ulong clientId, HandSide hand, int pointIndex)
		{
			if (pointIndex < 0 || pointIndex >= playerPointReservations.Length)
			{
				return false;
			}
			PlayerPointReservation playerPointReservation = playerPointReservations[pointIndex];
			if (playerPointReservation.Occupied && playerPointReservation.ClientId == clientId)
			{
				return playerPointReservation.Hand == hand;
			}
			return false;
		}

		private void ReleasePlayerPoint(ulong clientId, HandSide hand)
		{
			for (int i = 0; i < playerPointReservations.Length; i++)
			{
				PlayerPointReservation playerPointReservation = playerPointReservations[i];
				if (playerPointReservation.Occupied && playerPointReservation.ClientId == clientId && playerPointReservation.Hand == hand)
				{
					playerPointReservations[i] = default;
					RefreshReplicatedCarrierState();
					break;
				}
			}
		}

		private void ReleaseAllPlayerPoints()
		{
			bool flag = false;
			for (int i = 0; i < playerPointReservations.Length; i++)
			{
				if (playerPointReservations[i].Occupied)
				{
					playerPointReservations[i] = default;
					flag = true;
				}
			}
			if (flag || replicatedHolderCount.Value != 0)
			{
				RefreshReplicatedCarrierState();
			}
		}

		private int CountDistinctPlayerCarriers()
		{
			int num = 0;
			for (int i = 0; i < playerPointReservations.Length; i++)
			{
				PlayerPointReservation playerPointReservation = playerPointReservations[i];
				if (!playerPointReservation.Occupied)
				{
					continue;
				}
				bool flag = false;
				for (int j = 0; j < i; j++)
				{
					PlayerPointReservation playerPointReservation2 = playerPointReservations[j];
					if (playerPointReservation2.Occupied && playerPointReservation2.ClientId == playerPointReservation.ClientId)
					{
						flag = true;
						break;
					}
				}
				if (!flag)
				{
					num++;
				}
			}
			return num;
		}

		private void RefreshReplicatedCarrierState()
		{
			if (!base.IsServer)
			{
				return;
			}
			int value = CountDistinctPlayerCarriers();
			ulong value2 = ulong.MaxValue;
			for (int i = 0; i < playerPointReservations.Length; i++)
			{
				if (playerPointReservations[i].Occupied)
				{
					value2 = playerPointReservations[i].ClientId;
					break;
				}
			}
			replicatedHolderCount.Value = value;
			replicatedPrimaryCarrier.Value = value2;
		}

		private void HandleHandButton(HandSide hand, bool pressed, bool released)
		{
			int num = ((hand != HandSide.Left) ? 1 : 0);
			if (released)
			{
				if (GetLocalGrip(hand).Active || Time.unscaledTime - lastGrabRequestSentAt[num] < 1f)
				{
					ReleaseGrabServerRpc(hand);
				}
			}
			else if (pressed && !GetLocalGrip(hand).Active && !(Time.unscaledTime < nextGrabRequestAllowedAt[num]))
			{
				HoverTarget hoverTarget = ((hand == HandSide.Left) ? leftHover : rightHover);
				if (hoverTarget.Valid)
				{
					nextGrabRequestAllowedAt[num] = Time.unscaledTime + 0.12f / PillActionSpeed;
					lastGrabRequestSentAt[num] = Time.unscaledTime;
					RequestGrabServerRpc(hand, new NetworkObjectReference(hoverTarget.NetworkObject), hoverTarget.PointIndex, (byte)hoverTarget.Kind);
				}
			}
		}

		private void UpdateHoverTargets()
		{
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (activeLocalDirector != null && activeLocalDirector.EquippedItemOccupiesHands(base.OwnerClientId))
			{
				leftHover = default;
				rightHover = default;
				return;
			}
			int num;
			if (handheldItems != null)
			{
				if (!(handheldItems.HoveredPickupItem != null))
				{
					num = ((handheldItems.HoveredWorldItem != null) ? 1 : 0);
					if (num == 0)
					{
						goto IL_0071;
					}
				}
				else
				{
					num = 1;
				}
				goto IL_00a0;
			}
			num = 0;
			goto IL_0071;
			IL_00a1:
			int num2;
			bool flag = (byte)num2 != 0;
			bool flag2 = num == 0 && !rightLocalGrip.Active && (handheldItems == null || !handheldItems.ShouldSuppressOrdinaryHandTargeting(HandSide.Right));
			if (!flag && !flag2)
			{
				leftHover = default;
				rightHover = default;
			}
			else
			{
				RefreshHoverTargetHits();
				leftHover = (flag ? FindHoveredTarget(HandSide.Left) : default(HoverTarget));
				rightHover = (flag2 ? FindHoveredTarget(HandSide.Right) : default(HoverTarget));
			}
			return;
			IL_0071:
			if (leftLocalGrip.Active)
			{
				goto IL_00a0;
			}
			num2 = ((handheldItems == null || !handheldItems.ShouldSuppressOrdinaryHandTargeting(HandSide.Left)) ? 1 : 0);
			goto IL_00a1;
			IL_00a0:
			num2 = 0;
			goto IL_00a1;
		}

		private void RefreshHoverTargetHits()
		{
			Camera viewCamera = player.ViewCamera;
			hoverTargetRay = viewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
			hoverTargetHitCount = Physics.SphereCastNonAlloc(hoverTargetRay, aimAssistRadius * PillPickupScale, hoverTargetHits, EffectiveGrabDistance, interactionLayers, QueryTriggerInteraction.Collide);
			Array.Sort(hoverTargetHits, 0, hoverTargetHitCount, RaycastHitDistanceComparer.Instance);
		}

		private HoverTarget FindHoveredTarget(HandSide hand)
		{
			Ray ray = hoverTargetRay;
			HoverTarget best = new HoverTarget
			{
				PointIndex = -1,
				Score = float.MaxValue
			};
			hoverTargetVisitedIds.Clear();
			for (int i = 0; i < hoverTargetHitCount; i++)
			{
				RaycastHit raycastHit = hoverTargetHits[i];
				Collider collider = raycastHit.collider;
				if (collider == null || collider.transform.IsChildOf(base.transform))
				{
					continue;
				}
				Rigidbody attachedRigidbody = collider.attachedRigidbody;
				if (attachedRigidbody != null && attachedRigidbody.TryGetComponent<HayPiecePickup>(out var _))
				{
					continue;
				}
				GrabbableBody componentInParent = collider.GetComponentInParent<GrabbableBody>();
				if (componentInParent != null)
				{
					int instanceID = componentInParent.GetInstanceID();
					if (hoverTargetVisitedIds.Add(instanceID))
					{
						EvaluateGrabbable(ray, componentInParent, hand, raycastHit.point, raycastHit.distance, ref best);
					}
				}
				LedgeAnchor componentInParent2 = collider.GetComponentInParent<LedgeAnchor>();
				if (componentInParent2 != null)
				{
					int instanceID2 = componentInParent2.GetInstanceID();
					if (hoverTargetVisitedIds.Add(instanceID2))
					{
						EvaluateLedge(ray, componentInParent2, hand, ref best);
					}
				}
				TwoHandGrabController componentInParent3 = collider.GetComponentInParent<TwoHandGrabController>();
				if (componentInParent3 != null && componentInParent3 != this)
				{
					int instanceID3 = componentInParent3.GetInstanceID();
					if (hoverTargetVisitedIds.Add(instanceID3))
					{
						EvaluatePlayer(ray, componentInParent3, hand, raycastHit.point, raycastHit.distance, ref best);
					}
				}
			}
			return best;
		}

		private void EvaluateGrabbable(Ray ray, GrabbableBody grabbable, HandSide hand, Vector3 lookedAtPoint, float objectHitDistance, ref HoverTarget best)
		{
			HandheldItem component = grabbable.GetComponent<HandheldItem>();
			if (component != null && component.IsWorldPickup)
			{
				return;
			}
			NetworkObject component2 = grabbable.GetComponent<NetworkObject>();
			if (component2 == null || !component2.IsSpawned)
			{
				return;
			}
			float num = float.MaxValue;
			int num2 = -1;
			for (int i = 0; i < grabbable.PointCount; i++)
			{
				if (base.IsServer && !grabbable.IsPointAvailable(i) && !IsLocalPoint(i, grabbable, hand))
				{
					continue;
				}
				HayWheelbarrowVehicle component3 = grabbable.GetComponent<HayWheelbarrowVehicle>();
				Vector3 vector = ((component3 != null) ? lookedAtPoint : grabbable.GetPointWorld(i));
				Vector3 pointNormal = ((component3 != null) ? Vector3.zero : grabbable.GetPointNormalWorld(i));
				Vector3 lhs = vector - ray.origin;
				if (!(Vector3.Dot(lhs, ray.direction) <= 0f) && !(lhs.magnitude > EffectiveGrabDistance) && HasLineOfSight(grabbable.transform, vector, pointNormal))
				{
					float sqrMagnitude = (vector - lookedAtPoint).sqrMagnitude;
					if (sqrMagnitude < num)
					{
						num = sqrMagnitude;
						num2 = i;
					}
				}
			}
			if (num2 >= 0)
			{
				float num3 = objectHitDistance + Mathf.Sqrt(num) * 0.08f;
				if (!(num3 >= best.Score))
				{
					best = new HoverTarget
					{
						Kind = TargetKind.Grabbable,
						NetworkObject = component2,
						Grabbable = grabbable,
						PointIndex = num2,
						WorldPoint = grabbable.GetPointWorld(num2),
						WorldNormal = grabbable.GetPointNormalWorld(num2),
						Score = num3
					};
				}
			}
		}

		internal static int FindNearestPointIndex(IReadOnlyList<Vector3> points, Vector3 lookedAtPoint)
		{
			if (points == null || points.Count == 0)
			{
				return -1;
			}
			int result = -1;
			float num = float.MaxValue;
			for (int i = 0; i < points.Count; i++)
			{
				float sqrMagnitude = (points[i] - lookedAtPoint).sqrMagnitude;
				if (!(sqrMagnitude >= num))
				{
					num = sqrMagnitude;
					result = i;
				}
			}
			return result;
		}

		private void EvaluateLedge(Ray ray, LedgeAnchor ledge, HandSide hand, ref HoverTarget best)
		{
			NetworkObject component = ledge.GetComponent<NetworkObject>();
			if (component == null || !component.IsSpawned)
			{
				return;
			}
			for (int i = 0; i < ledge.PointCount; i++)
			{
				if (!base.IsServer || ledge.IsPointAvailable(i) || IsLocalPoint(i, ledge, hand))
				{
					Vector3 pointWorld = ledge.GetPointWorld(i);
					Vector3 pointNormalWorld = ledge.GetPointNormalWorld(i);
					TryChoosePoint(ray, pointWorld, pointNormalWorld, ledge.transform, TargetKind.Ledge, component, null, ledge, i, ref best);
				}
			}
		}

		private void EvaluatePlayer(Ray ray, TwoHandGrabController playerTarget, HandSide hand, Vector3 lookedAtPoint, float objectHitDistance, ref HoverTarget best)
		{
			if (playerTarget == null || !playerTarget.IsSpawned || playerTarget.vitals == null || playerTarget.vitals.IsReviveOnlyBody || !playerTarget.vitals.IsDowned || playerTarget.vitals.IsDead || playerTarget.ragdoll == null || !playerTarget.ragdoll.IsRagdolling)
			{
				return;
			}
			NetworkObject networkObject = playerTarget.NetworkObject;
			float num = float.MaxValue;
			int num2 = -1;
			for (int i = 0; i < 12; i++)
			{
				if (base.IsServer && !playerTarget.IsPlayerPointAvailable(i) && !IsLocalPlayerPoint(i, playerTarget, hand))
				{
					continue;
				}
				Vector3 playerGrabPointWorld = playerTarget.GetPlayerGrabPointWorld(i);
				Vector3 lhs = playerGrabPointWorld - ray.origin;
				if (!(Vector3.Dot(lhs, ray.direction) <= 0f) && !(lhs.magnitude > EffectiveGrabDistance))
				{
					float sqrMagnitude = (playerGrabPointWorld - lookedAtPoint).sqrMagnitude;
					if (!(sqrMagnitude >= num))
					{
						num = sqrMagnitude;
						num2 = i;
					}
				}
			}
			if (num2 >= 0)
			{
				float num3 = objectHitDistance + Mathf.Sqrt(num) * 0.08f;
				if (!(num3 >= best.Score))
				{
					best = new HoverTarget
					{
						Kind = TargetKind.Player,
						NetworkObject = networkObject,
						PlayerTarget = playerTarget,
						PointIndex = num2,
						WorldPoint = playerTarget.GetPlayerGrabPointWorld(num2),
						WorldNormal = playerTarget.GetPlayerGrabPointNormalWorld(num2),
						Score = num3
					};
				}
			}
		}

		private void TryChoosePoint(Ray ray, Vector3 point, Vector3 pointNormal, Transform targetRoot, TargetKind kind, NetworkObject networkObject, GrabbableBody grabbable, LedgeAnchor ledge, int pointIndex, ref HoverTarget best)
		{
			Vector3 vector = point - ray.origin;
			float num = Vector3.Dot(vector, ray.direction);
			float num2 = ((kind == TargetKind.Ledge) ? ledgeGrabDistance : EffectiveGrabDistance);
			if (num <= 0f || vector.magnitude > num2)
			{
				return;
			}
			float magnitude = (vector - ray.direction * num).magnitude;
			if (!(magnitude > pointAimRadius))
			{
				float num3 = magnitude + num * 0.018f;
				if (!(num3 >= best.Score) && HasLineOfSight(targetRoot, point, pointNormal))
				{
					best = new HoverTarget
					{
						Kind = kind,
						NetworkObject = networkObject,
						Grabbable = grabbable,
						Ledge = ledge,
						PointIndex = pointIndex,
						WorldPoint = point,
						WorldNormal = pointNormal,
						Score = num3
					};
				}
			}
		}

		private bool HasLineOfSight(Transform targetRoot, Vector3 point, Vector3 pointNormal)
		{
			return IsGrabPointVisible(player.ViewCamera.transform.position, targetRoot, point, pointNormal, interactionLayers, pointSurfaceVisibilityTolerance);
		}

		private bool ValidateTargetPoint(Transform targetRoot, Vector3 point, float allowedDistance = -1f, Vector3 pointNormal = default(Vector3))
		{
			Vector3 serverEyePosition = player.ServerEyePosition;
			float magnitude = (point - serverEyePosition).magnitude;
			float num = ((allowedDistance > 0f) ? allowedDistance : EffectiveGrabDistance);
			if (magnitude > num + serverDistanceTolerance)
			{
				return false;
			}
			return IsGrabPointVisible(serverEyePosition, targetRoot, point, pointNormal, interactionLayers, pointSurfaceVisibilityTolerance);
		}

		internal static bool IsGrabPointVisible(Vector3 origin, Transform targetRoot, Vector3 point, Vector3 pointNormal, LayerMask layers, float surfaceTolerance)
		{
			if (targetRoot == null || !IsFiniteVector(origin) || !IsFiniteVector(point) || !IsFiniteVector(pointNormal))
			{
				return false;
			}
			Vector3 vector = point - origin;
			float magnitude = vector.magnitude;
			if (magnitude < 0.01f)
			{
				return true;
			}
			if (pointNormal.sqrMagnitude > 0.0001f && Vector3.Dot(pointNormal.normalized, origin - point) <= 0.001f)
			{
				return false;
			}
			if (!Physics.Raycast(origin, vector / magnitude, out var hitInfo, magnitude + 0.02f, layers, QueryTriggerInteraction.Ignore))
			{
				return true;
			}
			if (!(hitInfo.transform == targetRoot) && !hitInfo.transform.IsChildOf(targetRoot))
			{
				return false;
			}
			return magnitude - hitInfo.distance <= Mathf.Max(0.01f, surfaceTolerance);
		}

		private bool TryReserveGrabbablePoint(GrabbableBody grabbable, Transform targetRoot, HandSide hand, ref int pointIndex)
		{
			if (pointIndex < 0 || pointIndex >= grabbable.PointCount)
			{
				return false;
			}
			Vector3 pointWorld = grabbable.GetPointWorld(pointIndex);
			if (ValidateTargetPoint(targetRoot, pointWorld, -1f, grabbable.GetPointNormalWorld(pointIndex)) && grabbable.TryReservePoint(base.OwnerClientId, hand, pointIndex))
			{
				return true;
			}
			float num = float.MaxValue;
			int num2 = -1;
			for (int i = 0; i < grabbable.PointCount; i++)
			{
				if (grabbable.IsPointAvailable(i))
				{
					Vector3 pointWorld2 = grabbable.GetPointWorld(i);
					float sqrMagnitude = (pointWorld2 - pointWorld).sqrMagnitude;
					if (sqrMagnitude < num && ValidateTargetPoint(targetRoot, pointWorld2, -1f, grabbable.GetPointNormalWorld(i)))
					{
						num2 = i;
						num = sqrMagnitude;
					}
				}
			}
			if (num2 < 0 || !grabbable.TryReservePoint(base.OwnerClientId, hand, num2))
			{
				return false;
			}
			pointIndex = num2;
			return true;
		}

		private static void ConfigureGrabbableGrip(ServerGrip grip, GrabbableBody grabbable, int pointIndex)
		{
			grip.Kind = TargetKind.Grabbable;
			grip.Grabbable = grabbable;
			grip.PointIndex = pointIndex;
			grip.AcquiredAt = Time.time;
		}

		private bool TryReserveLedgePoint(LedgeAnchor ledge, Transform targetRoot, HandSide hand, ref int pointIndex)
		{
			if (pointIndex < 0 || pointIndex >= ledge.PointCount)
			{
				return false;
			}
			Vector3 pointWorld = ledge.GetPointWorld(pointIndex);
			if (!ValidateTargetPoint(targetRoot, pointWorld, ledgeGrabDistance, ledge.GetPointNormalWorld(pointIndex)))
			{
				return false;
			}
			if (ledge.TryReservePoint(base.OwnerClientId, hand, pointIndex))
			{
				return true;
			}
			float num = occupiedPointFallbackRadius * occupiedPointFallbackRadius;
			float num2 = float.MaxValue;
			int num3 = -1;
			for (int i = 0; i < ledge.PointCount; i++)
			{
				if (ledge.IsPointAvailable(i))
				{
					Vector3 pointWorld2 = ledge.GetPointWorld(i);
					float sqrMagnitude = (pointWorld2 - pointWorld).sqrMagnitude;
					if (sqrMagnitude <= num && sqrMagnitude < num2 && ValidateTargetPoint(targetRoot, pointWorld2, ledgeGrabDistance, ledge.GetPointNormalWorld(i)))
					{
						num3 = i;
						num2 = sqrMagnitude;
					}
				}
			}
			if (num3 < 0 || !ledge.TryReservePoint(base.OwnerClientId, hand, num3))
			{
				return false;
			}
			pointIndex = num3;
			return true;
		}

		private bool TryReservePlayerPoint(TwoHandGrabController playerTarget, Transform targetRoot, HandSide hand, ref int pointIndex)
		{
			if (pointIndex < 0 || pointIndex >= 12)
			{
				return false;
			}
			Vector3 playerGrabPointWorld = playerTarget.GetPlayerGrabPointWorld(pointIndex);
			if (!ValidateTargetPoint(targetRoot, playerGrabPointWorld, -1f, playerTarget.GetPlayerGrabPointNormalWorld(pointIndex)))
			{
				return false;
			}
			if (playerTarget.TryReservePlayerPoint(base.OwnerClientId, hand, pointIndex))
			{
				return true;
			}
			float num = occupiedPointFallbackRadius * occupiedPointFallbackRadius;
			float num2 = float.MaxValue;
			int num3 = -1;
			for (int i = 0; i < 12; i++)
			{
				if (playerTarget.IsPlayerPointAvailable(i))
				{
					Vector3 playerGrabPointWorld2 = playerTarget.GetPlayerGrabPointWorld(i);
					float sqrMagnitude = (playerGrabPointWorld2 - playerGrabPointWorld).sqrMagnitude;
					if (sqrMagnitude <= num && sqrMagnitude < num2 && ValidateTargetPoint(targetRoot, playerGrabPointWorld2, -1f, playerTarget.GetPlayerGrabPointNormalWorld(i)))
					{
						num3 = i;
						num2 = sqrMagnitude;
					}
				}
			}
			if (num3 < 0 || !playerTarget.TryReservePlayerPoint(base.OwnerClientId, hand, num3))
			{
				return false;
			}
			pointIndex = num3;
			return true;
		}

		private bool TryReserveDownedPlayerPair(TwoHandGrabController playerTarget, int requestedPoint, out int leftPoint, out int rightPoint)
		{
			leftPoint = -1;
			rightPoint = -1;
			if (playerTarget == null || requestedPoint < 0 || requestedPoint >= 12 || !ValidateDownedPlayerTarget(playerTarget))
			{
				return false;
			}
			leftPoint = FindBestPlayerPointForHand(playerTarget, HandSide.Left, -1);
			rightPoint = FindBestPlayerPointForHand(playerTarget, HandSide.Right, leftPoint);
			if (leftPoint < 0 || rightPoint < 0 || !playerTarget.TryReservePlayerPoint(base.OwnerClientId, HandSide.Left, leftPoint))
			{
				leftPoint = -1;
				rightPoint = -1;
				return false;
			}
			if (playerTarget.TryReservePlayerPoint(base.OwnerClientId, HandSide.Right, rightPoint))
			{
				return true;
			}
			playerTarget.ReleasePlayerPoint(base.OwnerClientId, HandSide.Left);
			leftPoint = -1;
			rightPoint = -1;
			return false;
		}

		private int FindBestPlayerPointForHand(TwoHandGrabController playerTarget, HandSide hand, int excludedPoint)
		{
			Vector3 desiredHandWorld = GetDesiredHandWorld(hand);
			int result = -1;
			float num = float.MaxValue;
			for (int i = 0; i < 12; i++)
			{
				if (i != excludedPoint && playerTarget.IsPlayerPointAvailable(i))
				{
					float sqrMagnitude = (playerTarget.GetPlayerGrabPointWorld(i) - desiredHandWorld).sqrMagnitude;
					if (!(sqrMagnitude >= num))
					{
						num = sqrMagnitude;
						result = i;
					}
				}
			}
			return result;
		}

		private bool ValidateDownedPlayerTarget(TwoHandGrabController playerTarget)
		{
			if (playerTarget == null || playerTarget.ragdoll == null)
			{
				return false;
			}
			Transform hipsAnchor = playerTarget.ragdoll.HipsAnchor;
			Vector3 obj = ((hipsAnchor != null) ? hipsAnchor.position : playerTarget.transform.position);
			Vector3 serverEyePosition = player.ServerEyePosition;
			Vector3 vector = obj - serverEyePosition;
			float magnitude = vector.magnitude;
			if (magnitude < 0.05f || magnitude > EffectiveGrabDistance + serverDistanceTolerance)
			{
				return false;
			}
			Vector3 vector2 = vector / magnitude;
			if (Vector3.Dot(player.ServerViewRotation * Vector3.forward, vector2) < 0.45f)
			{
				return false;
			}
			RaycastHit[] array = Physics.RaycastAll(serverEyePosition, vector2, magnitude + 0.2f, interactionLayers, QueryTriggerInteraction.Ignore);
			Array.Sort(array, (RaycastHit left, RaycastHit right) => left.distance.CompareTo(right.distance));
			for (int num = 0; num < array.Length; num++)
			{
				Collider collider = array[num].collider;
				if (!(collider == null) && !(collider.transform == base.transform) && !collider.transform.IsChildOf(base.transform))
				{
					if (!(collider.transform == playerTarget.transform))
					{
						return collider.transform.IsChildOf(playerTarget.transform);
					}
					return true;
				}
			}
			return true;
		}

		private static void ConfigurePlayerGrip(ServerGrip grip, TwoHandGrabController playerTarget, int pointIndex)
		{
			grip.Kind = TargetKind.Player;
			grip.PlayerTarget = playerTarget;
			grip.PointIndex = pointIndex;
		}

		private bool CanGrabPlayerTarget(TwoHandGrabController playerTarget, out string rejection)
		{
			if (playerTarget == null || playerTarget == this || playerTarget.OwnerClientId == base.OwnerClientId)
			{
				rejection = "You cannot pick yourself up";
				return false;
			}
			if (playerTarget.vitals != null && playerTarget.vitals.IsReviveOnlyBody)
			{
				rejection = "Revive this teammate instead of carrying them";
				return false;
			}
			if (!playerTarget.IsSpawned || playerTarget.vitals == null || !playerTarget.vitals.IsDowned || playerTarget.vitals.IsDead || playerTarget.ragdoll == null || !playerTarget.ragdoll.IsRagdolling)
			{
				rejection = "Only downed crewmates can be carried";
				return false;
			}
			if (HasHumanCraneRelationship(this) || HasHumanCraneRelationship(playerTarget))
			{
				rejection = "Mounted crew members cannot be picked up";
				return false;
			}
			if (IsCarriedByServer(playerTarget.OwnerClientId))
			{
				rejection = "You cannot grab a player who is carrying you";
				return false;
			}
			if (WouldCreatePlayerCarryCycle(playerTarget))
			{
				rejection = "That pickup would create a carry chain loop";
				return false;
			}
			rejection = string.Empty;
			return true;
		}

		private static bool HasHumanCraneRelationship(TwoHandGrabController controller)
		{
			if (controller == null)
			{
				return false;
			}
			HumanCraneController humanCraneController = controller.humanCrane;
			if (humanCraneController == null)
			{
				humanCraneController = (controller.humanCrane = controller.GetComponent<HumanCraneController>());
			}
			if (humanCraneController != null)
			{
				if (!humanCraneController.IsMounted)
				{
					return humanCraneController.HasMountedRider;
				}
				return true;
			}
			return false;
		}

		private bool WouldCreatePlayerCarryCycle(TwoHandGrabController target)
		{
			Stack<TwoHandGrabController> stack = new Stack<TwoHandGrabController>();
			HashSet<TwoHandGrabController> hashSet = new HashSet<TwoHandGrabController>();
			stack.Push(target);
			while (stack.Count > 0)
			{
				TwoHandGrabController twoHandGrabController = stack.Pop();
				if (!(twoHandGrabController == null) && hashSet.Add(twoHandGrabController))
				{
					if (twoHandGrabController == this)
					{
						return true;
					}
					twoHandGrabController.PushPlayerTargets(stack);
				}
			}
			return false;
		}

		private void PushPlayerTargets(Stack<TwoHandGrabController> pending)
		{
			if (leftServerGrip.Kind == TargetKind.Player && leftServerGrip.PlayerTarget != null)
			{
				pending.Push(leftServerGrip.PlayerTarget);
			}
			if (rightServerGrip.Kind == TargetKind.Player && rightServerGrip.PlayerTarget != null && rightServerGrip.PlayerTarget != leftServerGrip.PlayerTarget)
			{
				pending.Push(rightServerGrip.PlayerTarget);
			}
		}

		private void ApplyObjectGrip(ServerGrip grip, HandSide hand, float forceBudget)
		{
			if (grip.Kind != TargetKind.Grabbable || grip.Grabbable == null || grip.SuspendedUnderfoot)
			{
				return;
			}
			Rigidbody body = grip.Grabbable.Body;
			ConveyorRider.Detach(body);
			if (body == null || body.isKinematic)
			{
				return;
			}
			grip.Grabbable.StabilizeHeldMotion();
			Vector3 pointWorld = grip.Grabbable.GetPointWorld(grip.PointIndex);
			HayWheelbarrowVehicle component = grip.Grabbable.GetComponent<HayWheelbarrowVehicle>();
			if (component != null)
			{
				if (hand == HandSide.Left)
				{
					component.ApplyStablePushServer(player);
				}
				return;
			}
			Vector3 desiredObjectHandWorld = GetDesiredObjectHandWorld(hand);
			Vector3 linearVelocity = player.Body.linearVelocity;
			Vector3 pointVelocity = body.GetPointVelocity(pointWorld);
			if (!IsFiniteVector(pointWorld) || !IsFiniteVector(desiredObjectHandWorld) || !IsFiniteVector(linearVelocity) || !IsFiniteVector(pointVelocity))
			{
				return;
			}
			int thisPlayerHandsOnBody = CountServerHandsOn(grip.Grabbable);
			int num = Mathf.Max(1, grip.Grabbable.ActiveReservationCount);
			Vector3 vector = -Physics.gravity * (body.mass / (float)num);
			float num2 = CalculateGripAcquisitionScale(grip.AcquiredAt, Time.time);
			Vector3 vector2 = (Vector3.ClampMagnitude(desiredObjectHandWorld - pointWorld, 2.5f) * positionSpring + (linearVelocity - pointVelocity) * positionDamping) * num2 + vector;
			float maxLength = CalculateStableGripForceBudget(body.mass, thisPlayerHandsOnBody, forceBudget);
			float carryForceScale = grip.Grabbable.CarryForceScale;
			vector2 = Vector3.ClampMagnitude(vector2, maxLength) * carryForceScale;
			if (IsFiniteVector(vector2))
			{
				Vector3 lhs = pointWorld - body.worldCenterOfMass;
				Vector3 torque = LimitGripTorque(body, Vector3.Cross(lhs, vector2), thisPlayerHandsOnBody);
				body.AddForce(vector2, ForceMode.Force);
				if (torque.sqrMagnitude > 0f)
				{
					body.AddTorque(torque, ForceMode.Force);
				}
				player.ServerCommandForce(-vector2 * reactionForceFraction);
			}
		}

		private int CountServerHandsOn(GrabbableBody grabbable)
		{
			int num = 0;
			if (leftServerGrip.Kind == TargetKind.Grabbable && leftServerGrip.Grabbable == grabbable)
			{
				num++;
			}
			if (rightServerGrip.Kind == TargetKind.Grabbable && rightServerGrip.Grabbable == grabbable)
			{
				num++;
			}
			return Mathf.Max(1, num);
		}

		private static float CalculateStableGripForceBudget(float bodyMass, int thisPlayerHandsOnBody, float assignedForceBudget)
		{
			if (!IsFinite(bodyMass) || !IsFinite(assignedForceBudget) || bodyMass <= 0f || assignedForceBudget <= 0f)
			{
				return 0f;
			}
			int num = Mathf.Max(1, thisPlayerHandsOnBody);
			float b = Mathf.Max(0.01f, bodyMass) * 38f / (float)num;
			return Mathf.Min(assignedForceBudget, b);
		}

		private static float CalculateGripAcquisitionScale(float acquiredAt, float currentTime)
		{
			if (!IsFinite(acquiredAt) || !IsFinite(currentTime))
			{
				return 0f;
			}
			float num = Mathf.Clamp01(Mathf.Max(0f, currentTime - acquiredAt) / 0.14f);
			return num * num * (3f - 2f * num);
		}

		private static Vector3 LimitGripTorque(Rigidbody targetBody, Vector3 requestedWorldTorque, int thisPlayerHandsOnBody)
		{
			if (targetBody == null || !IsFiniteVector(requestedWorldTorque))
			{
				return Vector3.zero;
			}
			Vector3 inertiaTensor = targetBody.inertiaTensor;
			if (!IsFiniteVector(inertiaTensor) || inertiaTensor.x <= 0f || inertiaTensor.y <= 0f || inertiaTensor.z <= 0f)
			{
				return Vector3.zero;
			}
			Quaternion quaternion = targetBody.rotation * targetBody.inertiaTensorRotation;
			Vector3 vector = Quaternion.Inverse(quaternion) * requestedWorldTorque;
			Vector3 vector2 = new Vector3(vector.x / inertiaTensor.x, vector.y / inertiaTensor.y, vector.z / inertiaTensor.z);
			if (!IsFiniteVector(vector2))
			{
				return Vector3.zero;
			}
			float maxLength = 80f / (float)Mathf.Max(1, thisPlayerHandsOnBody);
			vector2 = Vector3.ClampMagnitude(vector2, maxLength);
			vector = Vector3.Scale(vector2, inertiaTensor);
			Vector3 vector3 = quaternion * vector;
			if (!IsFiniteVector(vector3))
			{
				return Vector3.zero;
			}
			return vector3;
		}

		private void ApplyPlayerGrip(ServerGrip grip, HandSide hand, float forceBudget)
		{
			if (grip.Kind == TargetKind.Player && !(grip.PlayerTarget == null) && !(grip.PlayerTarget.player == null) && !(grip.PlayerTarget.vitals == null) && grip.PlayerTarget.vitals.IsDowned && !grip.PlayerTarget.vitals.IsDead && !(grip.PlayerTarget.ragdoll == null) && !(grip.PlayerTarget.ragdollSync == null))
			{
				Rigidbody hipsBody = grip.PlayerTarget.ragdoll.HipsBody;
				if (!(hipsBody == null) && !hipsBody.isKinematic)
				{
					Vector3 playerGrabPointWorld = grip.PlayerTarget.GetPlayerGrabPointWorld(grip.PointIndex);
					Vector3 desiredHandWorld = GetDesiredHandWorld(hand);
					Vector3 linearVelocity = player.Body.linearVelocity;
					Vector3 pointVelocity = hipsBody.GetPointVelocity(playerGrabPointWorld);
					Vector3 vector = (desiredHandWorld - playerGrabPointWorld) * playerPositionSpring + (linearVelocity - pointVelocity) * playerPositionDamping;
					vector = Vector3.ClampMagnitude(vector, forceBudget);
					grip.PlayerTarget.ragdollSync.ServerCommandCarryTarget(grip.PointIndex, desiredHandWorld, linearVelocity, playerPositionSpring, playerPositionDamping, forceBudget);
					player.ServerCommandForce(-vector * playerReactionForceFraction);
				}
			}
		}

		private void ApplyLedgeGrip(ServerGrip grip, HandSide hand)
		{
			if (grip.Kind == TargetKind.Ledge && !(grip.Ledge == null))
			{
				Vector3 pointWorld = grip.Ledge.GetPointWorld(grip.PointIndex);
				Vector3 desiredHandWorld = GetDesiredHandWorld(hand);
				Vector3 vector = (pointWorld - desiredHandWorld) * ledgeSpring - player.Body.linearVelocity * ledgeDamping;
				vector = Vector3.ClampMagnitude(vector, ledgeForceBudget * 0.5f);
				player.ServerCommandForce(vector);
			}
		}

		private void ApplyDeliberateRotation()
		{
			if (!(serverRotationCommand.sqrMagnitude < 0.0001f) && !IsServerPushingWheelbarrow())
			{
				Quaternion serverViewRotation = player.ServerViewRotation;
				Vector3 vector = (serverViewRotation * Vector3.up * serverRotationCommand.x + serverViewRotation * Vector3.right * serverRotationCommand.y) * deliberateRotationTorque;
				Rigidbody rigidbody = ((leftServerGrip.Grabbable != null && !leftServerGrip.SuspendedUnderfoot) ? leftServerGrip.Grabbable.Body : null);
				Rigidbody rigidbody2 = ((rightServerGrip.Grabbable != null && !rightServerGrip.SuspendedUnderfoot) ? rightServerGrip.Grabbable.Body : null);
				if (rigidbody == null && leftServerGrip.PlayerTarget != null && leftServerGrip.PlayerTarget.player != null)
				{
					rigidbody = leftServerGrip.PlayerTarget.player.Body;
				}
				if (rigidbody2 == null && rightServerGrip.PlayerTarget != null && rightServerGrip.PlayerTarget.player != null)
				{
					rigidbody2 = rightServerGrip.PlayerTarget.player.Body;
				}
				if (rigidbody != null && !rigidbody.isKinematic)
				{
					float num = ((leftServerGrip.Grabbable != null) ? leftServerGrip.Grabbable.CarryForceScale : 1f);
					rigidbody.AddTorque(vector * num, ForceMode.Force);
				}
				if (rigidbody2 != null && rigidbody2 != rigidbody && !rigidbody2.isKinematic)
				{
					float num2 = ((rightServerGrip.Grabbable != null) ? rightServerGrip.Grabbable.CarryForceScale : 1f);
					rigidbody2.AddTorque(vector * num2, ForceMode.Force);
				}
			}
		}

		private void DampHeldObjectSpinServer()
		{
			if (!(heldSpinDamping <= 0f) && !(serverRotationCommand.sqrMagnitude > 0.0001f))
			{
				Rigidbody rigidbody = ((leftServerGrip.Kind == TargetKind.Grabbable && !leftServerGrip.SuspendedUnderfoot && leftServerGrip.Grabbable != null) ? leftServerGrip.Grabbable.Body : null);
				Rigidbody rigidbody2 = ((rightServerGrip.Kind == TargetKind.Grabbable && !rightServerGrip.SuspendedUnderfoot && rightServerGrip.Grabbable != null) ? rightServerGrip.Grabbable.Body : null);
				if (rigidbody != null && rigidbody == rigidbody2)
				{
					float damping = (IsServerPushingWheelbarrow() ? Mathf.Min(heldSpinDamping, 0.7f) : (heldSpinDamping * 2f));
					DampSpin(rigidbody, damping);
				}
				else
				{
					DampSpin(rigidbody, heldSpinDamping);
					DampSpin(rigidbody2, heldSpinDamping);
				}
			}
		}

		[ServerRpc]
		private void EmptyPushedWheelbarrowServerRpc()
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
				FastBufferWriter bufferWriter = __beginSendServerRpc(1920493584u, serverRpcParams, RpcDelivery.Reliable);
				__endSendServerRpc(ref bufferWriter, 1920493584u, serverRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (!(player == null) && !player.IsCollapsed && !player.IsDeveloperSpectator && IsServerPushingWheelbarrow())
				{
					leftServerGrip.Grabbable.GetComponent<HayWheelbarrowVehicle>().EmptyWhilePushingServer(player);
				}
			}
		}

		private bool IsServerPushingWheelbarrow()
		{
			GrabbableBody grabbableBody = ((leftServerGrip.Kind == TargetKind.Grabbable) ? leftServerGrip.Grabbable : null);
			if (grabbableBody != null && rightServerGrip.Kind == TargetKind.Grabbable && rightServerGrip.Grabbable == grabbableBody)
			{
				return grabbableBody.GetComponent<HayWheelbarrowVehicle>() != null;
			}
			return false;
		}

		private static void DampSpin(Rigidbody targetBody, float damping)
		{
			if (!(targetBody == null) && !targetBody.isKinematic)
			{
				Vector3 angularVelocity = targetBody.angularVelocity;
				if (!(angularVelocity.sqrMagnitude < 0.0001f))
				{
					targetBody.angularVelocity = angularVelocity * Mathf.Exp((0f - damping) * Time.fixedDeltaTime);
				}
			}
		}

		private Vector3 GetDesiredHandWorld(HandSide hand)
		{
			float num = ((hand == HandSide.Left) ? (-1f) : 1f);
			Quaternion serverViewRotation = player.ServerViewRotation;
			Quaternion quaternion = Quaternion.Euler(serverRotationOffset.x, serverRotationOffset.y, 0f);
			Vector3 vector = new Vector3(num * handSeparation, handVerticalOffset, serverReach);
			return player.ServerEyePosition + serverViewRotation * (quaternion * vector);
		}

		private Vector3 GetDesiredObjectHandWorld(HandSide hand)
		{
			float num = ((hand == HandSide.Left) ? (-1f) : 1f);
			Quaternion quaternion = BuildObjectCarryViewRotation(player.ServerViewRotation, levelViewObjectLiftPitch, 84f);
			Quaternion quaternion2 = Quaternion.Euler(serverRotationOffset.x, serverRotationOffset.y, 0f);
			Vector3 vector = new Vector3(num * handSeparation, handVerticalOffset, serverReach);
			return player.ServerEyePosition + quaternion * (quaternion2 * vector);
		}

		private static Quaternion BuildObjectCarryViewRotation(Quaternion viewRotation, float levelViewLiftPitch, float maximumViewPitch)
		{
			Vector3 vector = viewRotation * Vector3.forward;
			float x = RemapObjectCarryPitch((0f - Mathf.Asin(Mathf.Clamp(vector.y, -1f, 1f))) * 57.29578f, levelViewLiftPitch, maximumViewPitch);
			Vector3 vector2 = Vector3.ProjectOnPlane(vector, Vector3.up);
			if (vector2.sqrMagnitude < 0.0001f)
			{
				Vector3 vector3 = Vector3.ProjectOnPlane(viewRotation * Vector3.right, Vector3.up);
				vector2 = ((vector3.sqrMagnitude > 0.0001f) ? Vector3.Cross(vector3.normalized, Vector3.up) : Vector3.forward);
			}
			return Quaternion.LookRotation(vector2.normalized, Vector3.up) * Quaternion.Euler(x, 0f, 0f);
		}

		public static float RemapObjectCarryPitch(float viewPitch, float levelViewLiftPitch, float maximumViewPitch)
		{
			float num = Mathf.Clamp(Mathf.Abs(maximumViewPitch), 1f, 89f);
			float num2 = Mathf.Clamp(Mathf.Abs(levelViewLiftPitch), 0f, num);
			float num3 = Mathf.Clamp(viewPitch, 0f - num, num);
			if (num3 <= 0f)
			{
				float t = (0f - num3) / num;
				return Mathf.Lerp(0f - num2, 0f - num, t);
			}
			float t2 = num3 / num;
			return Mathf.SmoothStep(0f - num2, num, t2);
		}

		private void ValidateServerGrip(ServerGrip grip, HandSide hand)
		{
			bool flag = grip.Kind switch
			{
				TargetKind.Grabbable => grip.Grabbable != null && grip.Grabbable.IsReservedBy(base.OwnerClientId, hand, grip.PointIndex) && ValidateActiveTether(grip.Grabbable.transform, grip.Grabbable.GetPointWorld(grip.PointIndex)), 
				TargetKind.Ledge => grip.Ledge != null && grip.Ledge.IsReservedBy(base.OwnerClientId, hand, grip.PointIndex) && ValidateActiveTether(grip.Ledge.transform, grip.Ledge.GetPointWorld(grip.PointIndex)), 
				TargetKind.Player => grip.PlayerTarget != null && grip.PlayerTarget.IsSpawned && grip.PlayerTarget.vitals != null && grip.PlayerTarget.vitals.IsDowned && !grip.PlayerTarget.vitals.IsReviveOnlyBody && !grip.PlayerTarget.vitals.IsDead && grip.PlayerTarget.ragdoll != null && grip.PlayerTarget.ragdoll.IsRagdolling && !HasHumanCraneRelationship(this) && !HasHumanCraneRelationship(grip.PlayerTarget) && grip.PlayerTarget.IsPlayerPointReservedBy(base.OwnerClientId, hand, grip.PointIndex) && !WouldCreatePlayerCarryCycle(grip.PlayerTarget) && ValidateActiveTether(grip.PlayerTarget.transform, grip.PlayerTarget.GetPlayerGrabPointWorld(grip.PointIndex)), 
				_ => true, 
			};
			if (!flag && grip.Kind == TargetKind.Grabbable && grip.Grabbable != null && grip.Grabbable.IsReservedBy(base.OwnerClientId, hand, grip.PointIndex) && grip.Grabbable.TryGetComponent<HayWheelbarrowVehicle>(out var _))
			{
				Vector3 pointWorld = grip.Grabbable.GetPointWorld(grip.PointIndex);
				bool num = player != null && IsFiniteVector(pointWorld) && IsFiniteVector(player.ServerEyePosition) && Vector3.Distance(player.ServerEyePosition, pointWorld) <= maximumTetherStretch;
				ref float reference = ref hand == HandSide.Left ? ref wheelbarrowGripInvalidSinceLeft : ref wheelbarrowGripInvalidSinceRight;
				if (num)
				{
					reference = float.NegativeInfinity;
					return;
				}
				if (float.IsNegativeInfinity(reference))
				{
					reference = Time.time;
				}
				if (Time.time - reference < 0.75f)
				{
					return;
				}
			}
			if (hand == HandSide.Left)
			{
				wheelbarrowGripInvalidSinceLeft = float.NegativeInfinity;
			}
			else
			{
				wheelbarrowGripInvalidSinceRight = float.NegativeInfinity;
			}
			if (!flag)
			{
				ReleaseServerGrip(hand, notifyOwner: true, emitSfx: true);
			}
		}

		private bool ValidateActiveTether(Transform targetRoot, Vector3 point)
		{
			if (targetRoot == null || player == null || !IsFiniteVector(point) || !IsFiniteVector(player.ServerEyePosition))
			{
				return false;
			}
			Vector3 serverEyePosition = player.ServerEyePosition;
			Vector3 vector = point - serverEyePosition;
			float magnitude = vector.magnitude;
			if (!IsFinite(magnitude) || magnitude > maximumTetherStretch)
			{
				return false;
			}
			if (magnitude < 0.01f || !Physics.Raycast(serverEyePosition, vector / magnitude, out var hitInfo, magnitude + 0.1f, interactionLayers, QueryTriggerInteraction.Ignore))
			{
				return true;
			}
			if (!(hitInfo.transform == targetRoot))
			{
				return hitInfo.transform.IsChildOf(targetRoot);
			}
			return true;
		}

		private void ReleaseServerGrip(HandSide hand, bool notifyOwner, bool emitSfx, bool validateDropObstruction = false)
		{
			ServerGrip serverGrip = GetServerGrip(hand);
			GrabbableBody grabbableBody = ((serverGrip.Kind == TargetKind.Grabbable) ? serverGrip.Grabbable : null);
			HayWheelbarrowVehicle hayWheelbarrowVehicle = ((grabbableBody != null) ? grabbableBody.GetComponent<HayWheelbarrowVehicle>() : null);
			bool preserveFallingDropPose = grabbableBody != null && grabbableBody.Body != null && player != null && ShouldPreserveFallingDropPose(player.IsGrounded, grabbableBody.Body.linearVelocity.y, Time.time, serverGrip.PreserveFallingDropUntil);
			TwoHandGrabController twoHandGrabController = ((serverGrip.Kind == TargetKind.Player) ? serverGrip.PlayerTarget : null);
			if (serverGrip.Kind == TargetKind.Grabbable && serverGrip.Grabbable != null)
			{
				serverGrip.Grabbable.ReleasePoint(base.OwnerClientId, hand);
			}
			else if (serverGrip.Kind == TargetKind.Ledge && serverGrip.Ledge != null)
			{
				serverGrip.Ledge.ReleasePoint(base.OwnerClientId, hand);
			}
			else if (serverGrip.Kind == TargetKind.Player && serverGrip.PlayerTarget != null)
			{
				serverGrip.PlayerTarget.ReleasePlayerPoint(base.OwnerClientId, hand);
			}
			bool active = serverGrip.Active;
			serverGrip.Clear();
			if (!leftServerGrip.Active && !rightServerGrip.Active)
			{
				serverRotationOffset = Vector2.zero;
				serverRotationCommand = Vector2.zero;
			}
			if (notifyOwner & active)
			{
				GripReleasedClientRpc(hand);
			}
			if (active & emitSfx)
			{
				playerSfx?.PlayReleaseServer(hand);
			}
			if (twoHandGrabController != null)
			{
				HandSide hand2 = ((hand == HandSide.Left) ? HandSide.Right : HandSide.Left);
				ServerGrip serverGrip2 = GetServerGrip(hand2);
				if (serverGrip2.Kind == TargetKind.Player && serverGrip2.PlayerTarget == twoHandGrabController)
				{
					ReleaseServerGrip(hand2, notifyOwner, emitSfx: false);
				}
			}
			if (hayWheelbarrowVehicle != null)
			{
				HandSide hand3 = ((hand == HandSide.Left) ? HandSide.Right : HandSide.Left);
				ServerGrip serverGrip3 = GetServerGrip(hand3);
				if (serverGrip3.Kind == TargetKind.Grabbable && serverGrip3.Grabbable == grabbableBody)
				{
					ReleaseServerGrip(hand3, notifyOwner, emitSfx: false);
				}
			}
			if ((validateDropObstruction & active) && grabbableBody != null && hayWheelbarrowVehicle == null)
			{
				ValidateGrabbableDropServer(grabbableBody, preserveFallingDropPose);
			}
			if (grabbableBody != null && !IsHoldingGrabbableServer(grabbableBody))
			{
				if (hayWheelbarrowVehicle != null)
				{
					hayWheelbarrowVehicle.EndPushServer(player);
					EndPropPlayerCollisionIgnoreWhenClear(grabbableBody);
				}
				else
				{
					EndPropPlayerCollisionIgnoreWhenClear(grabbableBody);
				}
			}
		}

		private void ValidateGrabbableDropServer(GrabbableBody grabbable, bool preserveFallingDropPose)
		{
			if (grabbable == null || grabbable.Body == null || grabbable.Body.isKinematic || player == null || player.Body == null || IsBodyStillHeldByAnyoneServer(grabbable))
			{
				return;
			}
			Rigidbody body = grabbable.Body;
			if (!player.IsGrounded || body.linearVelocity.y < -0.5f || preserveFallingDropPose)
			{
				return;
			}
			Vector3 serverEyePosition = player.ServerEyePosition;
			Vector3 vector = body.worldCenterOfMass - serverEyePosition;
			float magnitude = vector.magnitude;
			if (magnitude < 0.05f)
			{
				return;
			}
			Vector3 direction = vector / magnitude;
			int num = Physics.SphereCastNonAlloc(serverEyePosition, 0.09f, direction, DropGuardHits, magnitude, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
			bool flag = false;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = DropGuardHits[i];
				if (!(raycastHit.collider == null) && !(raycastHit.collider.attachedRigidbody == body) && !raycastHit.collider.transform.IsChildOf(grabbable.transform) && !raycastHit.collider.transform.IsChildOf(base.transform) && !(raycastHit.distance >= magnitude - 0.2f))
				{
					flag = true;
					break;
				}
			}
			if (flag)
			{
				Bounds bounds = ComputeGrabbableBounds(grabbable);
				float num2 = Mathf.Max(0.1f, body.worldCenterOfMass.y - bounds.min.y);
				Vector3 vector2 = player.Body.position + Vector3.up * (num2 + 0.03f);
				body.position += vector2 - body.worldCenterOfMass;
				body.linearVelocity = Vector3.zero;
				body.angularVelocity = Vector3.zero;
			}
		}

		private bool IsBodyStillHeldByAnyoneServer(GrabbableBody grabbable)
		{
			TwoHandGrabController[] array = UnityEngine.Object.FindObjectsByType<TwoHandGrabController>(FindObjectsSortMode.None);
			foreach (TwoHandGrabController twoHandGrabController in array)
			{
				if (!(twoHandGrabController == null) && (twoHandGrabController.leftServerGrip.Grabbable == grabbable || twoHandGrabController.rightServerGrip.Grabbable == grabbable))
				{
					return true;
				}
			}
			return false;
		}

		private static Bounds ComputeGrabbableBounds(GrabbableBody grabbable)
		{
			Bounds result = new Bounds(grabbable.Body.worldCenterOfMass, Vector3.zero);
			bool flag = false;
			Collider[] componentsInChildren = grabbable.GetComponentsInChildren<Collider>();
			foreach (Collider collider in componentsInChildren)
			{
				if (!(collider == null) && !collider.isTrigger && collider.enabled)
				{
					if (!flag)
					{
						result = collider.bounds;
						flag = true;
					}
					else
					{
						result.Encapsulate(collider.bounds);
					}
				}
			}
			return result;
		}

		private void SetPropPlayerCollisionIgnored(GrabbableBody grabbable, Collider capsule, bool ignored)
		{
			Collider[] componentsInChildren = grabbable.GetComponentsInChildren<Collider>();
			foreach (Collider collider in componentsInChildren)
			{
				if (collider != null && !collider.isTrigger && collider.enabled)
				{
					Physics.IgnoreCollision(collider, capsule, ignored);
				}
			}
		}

		private void BeginPropPlayerCollisionIgnore(GrabbableBody grabbable)
		{
			if (grabbable == null || player == null)
			{
				return;
			}
			CapsuleCollider component = player.GetComponent<CapsuleCollider>();
			if (component == null || !component.enabled)
			{
				return;
			}
			for (int num = dropSeparationPairs.Count - 1; num >= 0; num--)
			{
				var (collider, grabbableBody) = dropSeparationPairs[num];
				if (collider == component && grabbableBody == grabbable)
				{
					dropSeparationPairs.RemoveAt(num);
				}
			}
			SetPropPlayerCollisionIgnored(grabbable, component, ignored: true);
		}

		private void RestorePropPlayerCollisionImmediately(GrabbableBody grabbable)
		{
			if (grabbable == null || player == null)
			{
				return;
			}
			CapsuleCollider component = player.GetComponent<CapsuleCollider>();
			if (component == null)
			{
				return;
			}
			for (int num = dropSeparationPairs.Count - 1; num >= 0; num--)
			{
				if (dropSeparationPairs[num].Capsule == component && dropSeparationPairs[num].Grabbable == grabbable)
				{
					dropSeparationPairs.RemoveAt(num);
				}
			}
			SetPropPlayerCollisionIgnored(grabbable, component, ignored: false);
		}

		private void EndPropPlayerCollisionIgnoreWhenClear(GrabbableBody grabbable)
		{
			if (grabbable == null || player == null)
			{
				return;
			}
			CapsuleCollider component = player.GetComponent<CapsuleCollider>();
			if (component == null)
			{
				return;
			}
			Bounds bounds = component.bounds;
			bounds.Expand(0.12f);
			if (!component.enabled || !ComputeGrabbableBounds(grabbable).Intersects(bounds))
			{
				SetPropPlayerCollisionIgnored(grabbable, component, ignored: false);
				return;
			}
			SetPropPlayerCollisionIgnored(grabbable, component, ignored: true);
			for (int i = 0; i < dropSeparationPairs.Count; i++)
			{
				if (dropSeparationPairs[i].Capsule == component && dropSeparationPairs[i].Grabbable == grabbable)
				{
					return;
				}
			}
			dropSeparationPairs.Add((component, grabbable));
		}

		private void TickDropSeparationServer()
		{
			for (int num = dropSeparationPairs.Count - 1; num >= 0; num--)
			{
				(Collider Capsule, GrabbableBody Grabbable) tuple = dropSeparationPairs[num];
				Collider item = tuple.Capsule;
				GrabbableBody item2 = tuple.Grabbable;
				bool flag = item == null || !item.enabled || item2 == null;
				if (!flag)
				{
					Bounds bounds = item.bounds;
					bounds.Expand(0.12f);
					flag = !ComputeGrabbableBounds(item2).Intersects(bounds);
				}
				if (flag)
				{
					if (item != null && item2 != null)
					{
						SetPropPlayerCollisionIgnored(item2, item, ignored: false);
					}
					dropSeparationPairs.RemoveAt(num);
				}
			}
		}

		private void ReleaseMatchingBodyForAllPlayers(GrabbableBody bodyToRelease, bool emitSfx = false)
		{
			TwoHandGrabController[] array = UnityEngine.Object.FindObjectsByType<TwoHandGrabController>(FindObjectsSortMode.None);
			foreach (TwoHandGrabController twoHandGrabController in array)
			{
				if (!(twoHandGrabController == null) && twoHandGrabController.IsServer)
				{
					if (twoHandGrabController.leftServerGrip.Grabbable == bodyToRelease)
					{
						twoHandGrabController.ReleaseServerGrip(HandSide.Left, notifyOwner: true, emitSfx);
					}
					if (twoHandGrabController.rightServerGrip.Grabbable == bodyToRelease)
					{
						twoHandGrabController.ReleaseServerGrip(HandSide.Right, notifyOwner: true, emitSfx);
					}
				}
			}
		}

		private void SendGrabResult(HandSide hand, bool accepted, NetworkObject target, int pointIndex, TargetKind targetKind, string message)
		{
			NetworkObjectReference targetReference = ((target != null) ? new NetworkObjectReference(target) : default(NetworkObjectReference));
			GrabResultClientRpc(hand, accepted, targetReference, pointIndex, (byte)targetKind, message);
		}

		private ServerGrip GetServerGrip(HandSide hand)
		{
			if (hand != HandSide.Left)
			{
				return rightServerGrip;
			}
			return leftServerGrip;
		}

		private LocalGrip GetLocalGrip(HandSide hand)
		{
			if (hand != HandSide.Left)
			{
				return rightLocalGrip;
			}
			return leftLocalGrip;
		}

		private void SetLocalGrip(HandSide hand, LocalGrip grip)
		{
			if (hand == HandSide.Left)
			{
				leftLocalGrip = grip;
			}
			else
			{
				rightLocalGrip = grip;
			}
			if (grip.Grabbable != null && grip.Grabbable.GetComponent<HayWheelbarrowVehicle>() != null)
			{
				BeginPropPlayerCollisionIgnore(grip.Grabbable);
			}
		}

		private void ClearLocalGrip(HandSide hand)
		{
			LocalGrip localGrip = GetLocalGrip(hand);
			GrabbableBody grabbable = localGrip.Grabbable;
			localGrip.Clear();
			SetLocalGrip(hand, localGrip);
			if (grabbable != null && grabbable.GetComponent<HayWheelbarrowVehicle>() != null && leftLocalGrip.Grabbable != grabbable && rightLocalGrip.Grabbable != grabbable)
			{
				EndPropPlayerCollisionIgnoreWhenClear(grabbable);
			}
			if (!leftLocalGrip.Active && !rightLocalGrip.Active)
			{
				ownerRotationOffset = Vector2.zero;
				ownerRotationCommand = Vector2.zero;
			}
		}

		private bool IsLocalPoint(int index, GrabbableBody bodyToCheck, HandSide hand)
		{
			LocalGrip localGrip = GetLocalGrip(hand);
			if (localGrip.Kind == TargetKind.Grabbable && localGrip.Grabbable == bodyToCheck)
			{
				return localGrip.PointIndex == index;
			}
			return false;
		}

		private bool IsLocalPoint(int index, LedgeAnchor ledgeToCheck, HandSide hand)
		{
			LocalGrip localGrip = GetLocalGrip(hand);
			if (localGrip.Kind == TargetKind.Ledge && localGrip.Ledge == ledgeToCheck)
			{
				return localGrip.PointIndex == index;
			}
			return false;
		}

		private bool IsLocalPlayerPoint(int index, TwoHandGrabController playerToCheck, HandSide hand)
		{
			LocalGrip localGrip = GetLocalGrip(hand);
			if (localGrip.Kind == TargetKind.Player && localGrip.PlayerTarget == playerToCheck)
			{
				return localGrip.PointIndex == index;
			}
			return false;
		}

		private void CreateMarkers()
		{
			leftMarkerMaterial = CreateMarkerMaterial(leftMarkerMaterialTemplate, Color.white);
			rightMarkerMaterial = CreateMarkerMaterial(rightMarkerMaterialTemplate, Color.white);
			if (leftMarkerMaterial == null || rightMarkerMaterial == null)
			{
				if (leftMarkerMaterial != null)
				{
					UnityEngine.Object.Destroy(leftMarkerMaterial);
				}
				if (rightMarkerMaterial != null)
				{
					UnityEngine.Object.Destroy(rightMarkerMaterial);
				}
				leftMarkerMaterial = null;
				rightMarkerMaterial = null;
			}
			else
			{
				leftMarker = CreateMarker("Left Hand Grab Point", leftMarkerMaterial, base.transform);
				rightMarker = CreateMarker("Right Hand Grab Point", rightMarkerMaterial, base.transform);
			}
		}

		private static Material CreateMarkerMaterial(Material template, Color color)
		{
			Material material;
			if (template != null)
			{
				material = new Material(template);
			}
			else
			{
				Shader shader = Shader.Find("Needle in a Haystack/Museum Cel Lit");
				if (shader == null)
				{
					shader = Shader.Find("Universal Render Pipeline/Unlit");
				}
				if (shader == null)
				{
					shader = Shader.Find("Unlit/Color");
				}
				if (shader == null)
				{
					return null;
				}
				material = new Material(shader);
			}
			material.name = "Runtime Grab Point Indicator";
			material.color = color;
			if (material.HasProperty("_BaseColor"))
			{
				material.SetColor("_BaseColor", color);
			}
			if (material.HasProperty("_Color"))
			{
				material.SetColor("_Color", color);
			}
			if (material.HasProperty("_EmissionColor"))
			{
				material.SetColor("_EmissionColor", color * 0.6f);
				material.EnableKeyword("_EMISSION");
			}
			return material;
		}

		private static GameObject CreateMarker(string markerName, Material material, Transform persistentParent)
		{
			GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
			obj.name = markerName;
			obj.transform.SetParent(persistentParent, worldPositionStays: false);
			Collider component = obj.GetComponent<Collider>();
			if (component != null)
			{
				component.enabled = false;
				UnityEngine.Object.Destroy(component);
			}
			Renderer component2 = obj.GetComponent<Renderer>();
			component2.sharedMaterial = material;
			component2.shadowCastingMode = ShadowCastingMode.Off;
			component2.receiveShadows = false;
			obj.SetActive(value: false);
			return obj;
		}

		private void EnsureMarkerRenderHook()
		{
			if (!markerRenderHooked)
			{
				markerRenderHooked = true;
				RenderPipelineManager.beginContextRendering += PlaceMarkersBeforeRender;
			}
		}

		private void ReleaseMarkerRenderHook()
		{
			if (markerRenderHooked)
			{
				markerRenderHooked = false;
				RenderPipelineManager.beginContextRendering -= PlaceMarkersBeforeRender;
			}
		}

		private void PlaceMarkersBeforeRender(ScriptableRenderContext context, List<Camera> cameras)
		{
			if (this == null || !base.isActiveAndEnabled)
			{
				ReleaseMarkerRenderHook();
			}
			else
			{
				UpdateMarkers();
			}
		}

		private void UpdateMarkers()
		{
			if (lastMarkerFrame != Time.frameCount)
			{
				lastMarkerFrame = Time.frameCount;
				GrabbableBody grabbableBody = ((leftLocalGrip.Active || rightLocalGrip.Active) ? null : (leftHover.Valid ? leftHover.Grabbable : (rightHover.Valid ? rightHover.Grabbable : null)));
				if (grabbableBody != null && !grabbableBody.HideGrabMarkers && grabbableBody.TryGetComponent<HayWheelbarrowVehicle>(out var _))
				{
					PlaceHandleMarker(leftMarker, grabbableBody, 0);
					PlaceHandleMarker(rightMarker, grabbableBody, 1);
				}
				else
				{
					UpdateMarker(leftMarker, leftLocalGrip, leftHover);
					UpdateMarker(rightMarker, rightLocalGrip, rightHover);
				}
			}
		}

		private void PlaceHandleMarker(GameObject marker, GrabbableBody body, int pointIndex)
		{
			if (!(marker == null))
			{
				Vector3 pointWorld = body.GetPointWorld(pointIndex);
				Vector3 vector = ((player != null && player.ViewCamera != null) ? (player.ViewCamera.transform.position - pointWorld).normalized : Vector3.up);
				marker.SetActive(value: true);
				marker.transform.SetPositionAndRotation(pointWorld + vector * markerSurfaceLift, Quaternion.FromToRotation(Vector3.up, vector));
				marker.transform.localScale = new Vector3(hoverMarkerDiameter, 0.004f, hoverMarkerDiameter);
			}
		}

		private void UpdateMarker(GameObject marker, LocalGrip grip, HoverTarget hover)
		{
			if (marker == null)
			{
				return;
			}
			bool flag = grip.Active || hover.Valid;
			if (flag)
			{
				GrabbableBody grabbableBody = (grip.Active ? grip.Grabbable : hover.Grabbable);
				if (grabbableBody != null && grabbableBody.HideGrabMarkers)
				{
					flag = false;
				}
			}
			marker.SetActive(flag);
			if (flag)
			{
				Vector3 vector = (grip.Active ? grip.WorldPoint : hover.WorldPoint);
				Vector3 vector2 = (grip.Active ? grip.WorldNormal : hover.WorldNormal);
				if (vector2.sqrMagnitude < 0.0001f)
				{
					vector2 = ((player != null && player.ViewCamera != null) ? (player.ViewCamera.transform.position - vector).normalized : Vector3.up);
				}
				else
				{
					vector2.Normalize();
				}
				float num = (grip.Active ? heldMarkerDiameter : hoverMarkerDiameter);
				marker.transform.SetPositionAndRotation(vector + vector2 * markerSurfaceLift, Quaternion.FromToRotation(Vector3.up, vector2));
				marker.transform.localScale = new Vector3(num, 0.004f, num);
			}
		}

		private void DestroyMarkers()
		{
			ReleaseMarkerRenderHook();
			if (leftMarker != null)
			{
				UnityEngine.Object.Destroy(leftMarker);
			}
			if (rightMarker != null)
			{
				UnityEngine.Object.Destroy(rightMarker);
			}
			if (leftMarkerMaterial != null)
			{
				UnityEngine.Object.Destroy(leftMarkerMaterial);
			}
			if (rightMarkerMaterial != null)
			{
				UnityEngine.Object.Destroy(rightMarkerMaterial);
			}
		}

		private string BuildHandStatus(HandSide hand)
		{
			LocalGrip localGrip = GetLocalGrip(hand);
			if (localGrip.Active)
			{
				return localGrip.Kind switch
				{
					TargetKind.Ledge => $"{hand}: ledge", 
					TargetKind.Player => $"{hand}: crew mate {localGrip.NetworkObject.OwnerClientId}", 
					_ => $"{hand}: {localGrip.NetworkObject.name}", 
				};
			}
			HoverTarget hoverTarget = ((hand == HandSide.Left) ? leftHover : rightHover);
			if (!hoverTarget.Valid)
			{
				return $"{hand}: free";
			}
			return $"{hand}: aim {hoverTarget.NetworkObject.name}";
		}

		private void ShowFeedback(string message, float duration = 2f)
		{
			feedback = message;
			feedbackUntil = Time.unscaledTime + duration;
		}

		private static bool IsBoundActionPressed(GameBindingAction action, ButtonControl fallback)
		{
			LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
			if (!(instance != null))
			{
				return fallback?.isPressed ?? false;
			}
			return instance.IsBindingPressed(action);
		}

		private static bool WasBoundActionPressed(GameBindingAction action, ButtonControl fallback)
		{
			LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
			if (!(instance != null))
			{
				return fallback?.wasPressedThisFrame ?? false;
			}
			return instance.WasBindingPressedThisFrame(action);
		}

		private static bool WasBoundActionReleased(GameBindingAction action, ButtonControl fallback)
		{
			LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
			if (!(instance != null))
			{
				return fallback?.wasReleasedThisFrame ?? false;
			}
			return instance.WasBindingReleasedThisFrame(action);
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

		private static bool IsFiniteVector(Vector3 value)
		{
			if (IsFinite(value.x) && IsFinite(value.y))
			{
				return IsFinite(value.z);
			}
			return false;
		}

		protected override void __initializeVariables()
		{
			if (replicatedHolderCount == null)
			{
				throw new Exception("TwoHandGrabController.replicatedHolderCount cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			replicatedHolderCount.Initialize(this);
			__nameNetworkVariable(replicatedHolderCount, "replicatedHolderCount");
			NetworkVariableFields.Add(replicatedHolderCount);
			if (replicatedPrimaryCarrier == null)
			{
				throw new Exception("TwoHandGrabController.replicatedPrimaryCarrier cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			replicatedPrimaryCarrier.Initialize(this);
			__nameNetworkVariable(replicatedPrimaryCarrier, "replicatedPrimaryCarrier");
			NetworkVariableFields.Add(replicatedPrimaryCarrier);
			if (networkPointingMask == null)
			{
				throw new Exception("TwoHandGrabController.networkPointingMask cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkPointingMask.Initialize(this);
			__nameNetworkVariable(networkPointingMask, "networkPointingMask");
			NetworkVariableFields.Add(networkPointingMask);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(1440421857u, __rpc_handler_1440421857, "RequestGrabServerRpc", RpcInvokePermission.Owner);
			__registerRpc(1556743182u, __rpc_handler_1556743182, "ReleaseGrabServerRpc", RpcInvokePermission.Owner);
			__registerRpc(1938812972u, __rpc_handler_1938812972, "RequestEatInsectServerRpc", RpcInvokePermission.Owner);
			__registerRpc(975082892u, __rpc_handler_975082892, "EatInsectResultClientRpc", RpcInvokePermission.Server);
			__registerRpc(3296109173u, __rpc_handler_3296109173, "SubmitHandTargetsServerRpc", RpcInvokePermission.Owner);
			__registerRpc(1657085993u, __rpc_handler_1657085993, "RequestRepairServerRpc", RpcInvokePermission.Owner);
			__registerRpc(2499788125u, __rpc_handler_2499788125, "GrabResultClientRpc", RpcInvokePermission.Server);
			__registerRpc(1377451002u, __rpc_handler_1377451002, "GripReleasedClientRpc", RpcInvokePermission.Server);
			__registerRpc(1738079641u, __rpc_handler_1738079641, "RepairResultClientRpc", RpcInvokePermission.Server);
			__registerRpc(1920493584u, __rpc_handler_1920493584, "EmptyPushedWheelbarrowServerRpc", RpcInvokePermission.Owner);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_1440421857(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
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
			reader.ReadValueSafe(out HandSide value, default(FastBufferWriter.ForEnums));
			reader.ReadValueSafe(out NetworkObjectReference value2, default(FastBufferWriter.ForNetworkSerializable));
			ByteUnpacker.ReadValueBitPacked(reader, out int value3);
			reader.ReadValueSafe(out byte value4, default(FastBufferWriter.ForPrimitives));
			((TwoHandGrabController)target).__rpc_exec_stage = __RpcExecStage.Execute;
			((TwoHandGrabController)target).RequestGrabServerRpc(value, value2, value3, value4);
			((TwoHandGrabController)target).__rpc_exec_stage = __RpcExecStage.Send;
		}

		private static void __rpc_handler_1556743182(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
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
				reader.ReadValueSafe(out HandSide value, default(FastBufferWriter.ForEnums));
				((TwoHandGrabController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((TwoHandGrabController)target).ReleaseGrabServerRpc(value);
				((TwoHandGrabController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1938812972(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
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
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				((TwoHandGrabController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((TwoHandGrabController)target).RequestEatInsectServerRpc(value);
				((TwoHandGrabController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_975082892(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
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
				((TwoHandGrabController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((TwoHandGrabController)target).EatInsectResultClientRpc(s);
				((TwoHandGrabController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3296109173(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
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
			reader.ReadValueSafe(out float value, default(FastBufferWriter.ForPrimitives));
			reader.ReadValueSafe(out Vector2 value2);
			reader.ReadValueSafe(out Vector2 value3);
			ByteUnpacker.ReadValueBitPacked(reader, out uint value4);
			((TwoHandGrabController)target).__rpc_exec_stage = __RpcExecStage.Execute;
			((TwoHandGrabController)target).SubmitHandTargetsServerRpc(value, value2, value3, value4);
			((TwoHandGrabController)target).__rpc_exec_stage = __RpcExecStage.Send;
		}

		private static void __rpc_handler_1657085993(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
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
				((TwoHandGrabController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((TwoHandGrabController)target).RequestRepairServerRpc();
				((TwoHandGrabController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2499788125(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out HandSide value, default(FastBufferWriter.ForEnums));
				reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out NetworkObjectReference value3, default(FastBufferWriter.ForNetworkSerializable));
				ByteUnpacker.ReadValueBitPacked(reader, out int value4);
				reader.ReadValueSafe(out byte value5, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out bool value6, default(FastBufferWriter.ForPrimitives));
				string s = null;
				if (value6)
				{
					reader.ReadValueSafe(out s, false);
				}
				((TwoHandGrabController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((TwoHandGrabController)target).GrabResultClientRpc(value, value2, value3, value4, value5, s);
				((TwoHandGrabController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1377451002(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out HandSide value, default(FastBufferWriter.ForEnums));
				((TwoHandGrabController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((TwoHandGrabController)target).GripReleasedClientRpc(value);
				((TwoHandGrabController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1738079641(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out bool value, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
				string s = null;
				if (value2)
				{
					reader.ReadValueSafe(out s, false);
				}
				((TwoHandGrabController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((TwoHandGrabController)target).RepairResultClientRpc(value, s);
				((TwoHandGrabController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1920493584(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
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
				((TwoHandGrabController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((TwoHandGrabController)target).EmptyPushedWheelbarrowServerRpc();
				((TwoHandGrabController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "TwoHandGrabController";
		}
	}
}
