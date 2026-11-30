using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(Rigidbody), typeof(GrabbableBody))]
	public sealed class HayWheelbarrowVehicle : NetworkBehaviour
	{
		private readonly List<Bounds> unloadedCargoBounds = new List<Bounds>(24);

		private const float HayPassThroughRadius = 3f;

		private const float HayPassThroughInterval = 0.2f;

		private static readonly Collider[] HayPassThroughHits = new Collider[128];

		private readonly HashSet<int> hayIgnoredColliders = new HashSet<int>();

		private readonly List<Collider> barrowSolidColliders = new List<Collider>();

		private float nextHayPassThroughAt;

		internal const float WedgedLagMetres = 0.45f;

		internal const float WedgedSeconds = 0.35f;

		private const float MachineContactMemorySeconds = 0.2f;

		private readonly List<(Collider own, Collider machine)> unwedgedPairs = new List<(Collider, Collider)>();

		private readonly List<Collider> ownCollidersScratch = new List<Collider>();

		private HayInventoryWorldItem lastMachineContact;

		private HayInventoryWorldItem unwedgedMachine;

		private float lastMachineContactAt = float.NegativeInfinity;

		private float wedgedSince = float.PositiveInfinity;

		internal const int LooseColumns = 3;

		internal const int LooseRows = 4;

		internal const float LooseSpacingX = 0.2f;

		internal const float LooseSpacingZ = 0.2f;

		internal const float LooseLayerHeight = 0.12f;

		internal const float BaleLayerHeight = 0.46f;

		public const int LeftGripIndex = 0;

		public const int RightGripIndex = 1;

		public const int PushGripCount = 2;

		public const float GroundClearance = 0.02f;

		internal static readonly Vector3 TrayBasinFloorCenter = new Vector3(0f, 0.565f, -0.2f);

		internal const float TrayFloorPitchDegrees = -7f;

		internal const float TrayHeapHalfWidth = 0.33f;

		internal const float TrayHeapHalfLength = 0.4f;

		internal const float TrayHeapHeight = 0.28f;

		internal const RigidbodyConstraints UprightConstraints = (RigidbodyConstraints)80;

		private const float UprightToleranceDegrees = 0.1f;

		private const float UprightRightingDegreesPerSecond = 240f;

		private bool uprightPrimed;

		[Header("Push rig")]
		[SerializeField]
		private Transform leftHandleGrip;

		[SerializeField]
		private Transform rightHandleGrip;

		[SerializeField]
		private WheelCollider frontWheelCollider;

		[SerializeField]
		private Transform frontWheelVisualPivot;

		[Header("Push feel")]
		[SerializeField]
		[Min(0.25f)]
		private float pushReach = 0.35f;

		[SerializeField]
		private float pushHeightFromEye = -0.66f;

		[SerializeField]
		[Min(0.05f)]
		private float pushHandleHalfWidth = 0.4f;

		[SerializeField]
		[Range(0f, 1f)]
		private float handWeightSupportFraction = 0.86f;

		[Header("Follow controller")]
		[SerializeField]
		[Min(0f)]
		private float followPositionGain = 14f;

		[SerializeField]
		[Min(0f)]
		private float followVerticalGain = 8f;

		[SerializeField]
		[Min(0.1f)]
		private float maximumFollowCorrectionSpeed = 5.5f;

		[SerializeField]
		[Min(0f)]
		private float followAcceleration = 34f;

		[SerializeField]
		[Min(0f)]
		private float followRotationGain = 9f;

		[SerializeField]
		[Min(0f)]
		private float followAngularAcceleration = 28f;

		[SerializeField]
		[Min(0.1f)]
		private float maximumFollowAngularSpeed = 5.5f;

		[Header("Stability")]
		[SerializeField]
		[Min(10f)]
		private float minimumBodyMass = 108f;

		[Header("Movement feedback")]
		[SerializeField]
		[Min(0f)]
		private float rollSoundStartSpeed = 0.1f;

		[SerializeField]
		[Min(0.1f)]
		private float rollSoundFullSpeed = 3.2f;

		[SerializeField]
		[Min(0.25f)]
		private float emptyCreakTravel = 2.4f;

		[SerializeField]
		[Min(0.25f)]
		private float loadedCreakTravel = 1.55f;

		[SerializeField]
		[Range(0f, 0.05f)]
		private float cargoSettleAmplitude = 0.014f;

		[SerializeField]
		[Min(0.05f)]
		private float cargoSettleSoundCooldown = 0.18f;

		private readonly List<HayPiecePickup> securedCargo = new List<HayPiecePickup>(24);

		internal readonly NetworkVariable<int> CompetitiveSourceSlot = new NetworkVariable<int>(-1);

		private readonly NetworkVariable<int> networkCargoCount = new NetworkVariable<int>(0);

		private Rigidbody body;

		private BoxCollider interactionEnvelope;

		private Quaternion wheelVisualRestRotation;

		private Vector3 previousVisualPosition;

		private float visualWheelRoll;

		private bool visualWheelPrimed;

		private PhysicsPlayerController activePusher;

		private float creakTravelAccumulator;

		private double nextCargoSettleSoundAt;

		private double autoScoopResumeAt;

		private readonly NetworkVariable<uint> networkSkinStyle = new NetworkVariable<uint>(0u);

		internal IReadOnlyList<HayPiecePickup> SecuredCargoServer => securedCargo;

		internal bool IsBeingPushed => activePusher != null;

		internal ulong PusherClientId
		{
			get
			{
				if (!(activePusher != null))
				{
					return ulong.MaxValue;
				}
				return activePusher.OwnerClientId;
			}
		}

		internal bool CanAutoScoop
		{
			get
			{
				if (base.IsSpawned && base.IsServer && Time.unscaledTimeAsDouble >= autoScoopResumeAt)
				{
					return Vector3.Dot(base.transform.up, Vector3.up) > 0.65f;
				}
				return false;
			}
		}

		public Transform LeftHandleGrip => leftHandleGrip;

		public Transform RightHandleGrip => rightHandleGrip;

		public WheelCollider FrontWheelCollider => frontWheelCollider;

		public Transform FrontWheelVisualPivot => frontWheelVisualPivot;

		public float HandWeightSupportFraction => handWeightSupportFraction;

		public bool HasCompletePushRig
		{
			get
			{
				if (leftHandleGrip != null && rightHandleGrip != null && frontWheelCollider != null)
				{
					return frontWheelVisualPivot != null;
				}
				return false;
			}
		}

		public int SecuredCargoCount
		{
			get
			{
				if (!base.IsServer)
				{
					return networkCargoCount.Value;
				}
				return securedCargo.Count;
			}
		}

		internal int CargoUnits
		{
			get
			{
				int num = 0;
				foreach (HayPiecePickup item in securedCargo)
				{
					if (item != null)
					{
						num += item.BundlePieceCount;
					}
				}
				return num;
			}
		}

		public uint SkinStyle => networkSkinStyle.Value;

		internal void EmptyWhilePushingServer(PhysicsPlayerController player)
		{
			if (!base.IsServer || player == null || player != activePusher || player.IsCollapsed)
			{
				return;
			}
			RefreshSecuredCargoServer();
			if (securedCargo.Count == 0)
			{
				return;
			}
			unloadedCargoBounds.Clear();
			autoScoopResumeAt = Time.unscaledTimeAsDouble + 2.0;
			int num = 0;
			for (int num2 = securedCargo.Count - 1; num2 >= 0; num2--)
			{
				HayPiecePickup hayPiecePickup = securedCargo[num2];
				if (TryFindUnloadPosition(hayPiecePickup, out var position, out var occupied))
				{
					unloadedCargoBounds.Add(occupied);
					hayPiecePickup.FollowMagnetServer(position, hayPiecePickup.transform.rotation);
					hayPiecePickup.ReleaseFromMagnetServer(-base.transform.forward * 1.4f + Vector3.up * 0.2f);
					securedCargo.RemoveAt(num2);
					num++;
				}
			}
			networkCargoCount.Value = securedCargo.Count;
			if (num > 0)
			{
				PlayWheelbarrowEventClientRpc(GameplaySfxEvent.WheelbarrowTipRelease);
			}
		}

		private bool TryFindUnloadPosition(HayPiecePickup pickup, out Vector3 position, out Bounds occupied)
		{
			Bounds bounds = new Bounds(pickup.transform.position, Vector3.one * 0.25f);
			Collider[] componentsInChildren = pickup.GetComponentsInChildren<Collider>();
			foreach (Collider collider in componentsInChildren)
			{
				if (collider.enabled)
				{
					bounds.Encapsulate(collider.bounds);
				}
			}
			Vector3 vector = Vector3.Max(bounds.extents, Vector3.one * 0.15f) + Vector3.one * 0.06f;
			Vector3 vector2 = bounds.center - pickup.transform.position;
			Vector3 normalized = Vector3.ProjectOnPlane(-base.transform.forward, Vector3.up).normalized;
			Vector3 vector3 = Vector3.Cross(Vector3.up, normalized);
			float num = Mathf.Max(vector.x, vector.z) * 2f + 0.12f;
			for (int j = 0; j < 5; j++)
			{
				for (int k = 0; k < 3; k++)
				{
					for (int l = 0; l < 3; l++)
					{
						float num2 = l switch
						{
							1 => -1, 
							0 => 0, 
							_ => 1, 
						};
						Vector3 vector4 = base.transform.position + normalized * (1.8f + vector.z + (float)k * num) + vector3 * (num2 * num) + Vector3.up * (0.9f + vector.y + (float)j * (vector.y * 2f + 0.12f));
						occupied = new Bounds(vector4, vector * 2f);
						bool flag = false;
						foreach (Bounds unloadedCargoBound in unloadedCargoBounds)
						{
							if (unloadedCargoBound.Intersects(occupied))
							{
								flag = true;
								break;
							}
						}
						if (!flag && !Physics.CheckBox(vector4, vector, Quaternion.identity, -1, QueryTriggerInteraction.Ignore))
						{
							position = vector4 - vector2;
							return true;
						}
					}
				}
			}
			position = default;
			occupied = default;
			return false;
		}

		private void TickHayPassThrough()
		{
			if (Time.time < nextHayPassThroughAt)
			{
				return;
			}
			nextHayPassThroughAt = Time.time + 0.2f;
			if (barrowSolidColliders.Count == 0)
			{
				Collider[] componentsInChildren = GetComponentsInChildren<Collider>(includeInactive: true);
				foreach (Collider collider in componentsInChildren)
				{
					if (collider != null && !collider.isTrigger)
					{
						barrowSolidColliders.Add(collider);
					}
				}
			}
			if (barrowSolidColliders.Count == 0)
			{
				return;
			}
			if (hayIgnoredColliders.Count > 4096)
			{
				hayIgnoredColliders.Clear();
			}
			int num = Physics.OverlapSphereNonAlloc(base.transform.position, 3f, HayPassThroughHits, -1, QueryTriggerInteraction.Ignore);
			for (int j = 0; j < num; j++)
			{
				Collider collider2 = HayPassThroughHits[j];
				HayPassThroughHits[j] = null;
				if (collider2 == null || collider2.isTrigger || !hayIgnoredColliders.Add(collider2.GetInstanceID()))
				{
					continue;
				}
				Rigidbody attachedRigidbody = collider2.attachedRigidbody;
				if (attachedRigidbody == null || !attachedRigidbody.TryGetComponent<HayPiecePickup>(out var component) || component.IsNeedle)
				{
					hayIgnoredColliders.Remove(collider2.GetInstanceID());
					continue;
				}
				foreach (Collider barrowSolidCollider in barrowSolidColliders)
				{
					if (barrowSolidCollider != null)
					{
						Physics.IgnoreCollision(collider2, barrowSolidCollider, ignore: true);
					}
				}
			}
		}

		internal void RefreshCargoServer()
		{
			RefreshSecuredCargoServer();
		}

		internal static bool IsWedged(float lagMetres, float contactAge, float wedgedFor)
		{
			if (lagMetres > 0.45f && contactAge <= 0.2f)
			{
				return wedgedFor >= 0.35f;
			}
			return false;
		}

		private void OnCollisionStay(Collision collision)
		{
			if (base.IsServer && !(activePusher == null) && !(collision.collider == null))
			{
				HayInventoryWorldItem componentInParent = collision.collider.GetComponentInParent<HayInventoryWorldItem>();
				if (!(componentInParent == null) && componentInParent.ToolActive && componentInParent.IsSpawned)
				{
					lastMachineContact = componentInParent;
					lastMachineContactAt = Time.time;
				}
			}
		}

		private void TickMachineUnwedgeServer(Vector3 steeringError)
		{
			float magnitude = Vector3.ProjectOnPlane(steeringError, Vector3.up).magnitude;
			float num = Time.time - lastMachineContactAt;
			if (magnitude <= 0.45f || num > 0.2f || lastMachineContact == null)
			{
				wedgedSince = float.PositiveInfinity;
				return;
			}
			if (float.IsPositiveInfinity(wedgedSince))
			{
				wedgedSince = Time.time;
			}
			if (!IsWedged(magnitude, num, Time.time - wedgedSince) || lastMachineContact == unwedgedMachine)
			{
				return;
			}
			RestoreMachineCollisionsServer();
			unwedgedMachine = lastMachineContact;
			GetComponentsInChildren(includeInactive: false, ownCollidersScratch);
			Collider[] componentsInChildren = unwedgedMachine.GetComponentsInChildren<Collider>(includeInactive: false);
			foreach (Collider collider in componentsInChildren)
			{
				if (collider == null || collider.isTrigger)
				{
					continue;
				}
				foreach (Collider item in ownCollidersScratch)
				{
					if (!(item == null) && !item.isTrigger && !(item is WheelCollider) && !Physics.GetIgnoreCollision(item, collider))
					{
						Physics.IgnoreCollision(item, collider, ignore: true);
						unwedgedPairs.Add((item, collider));
					}
				}
			}
			ownCollidersScratch.Clear();
			wedgedSince = float.PositiveInfinity;
		}

		private void TickMachineCollisionRestoreServer()
		{
			if (unwedgedPairs.Count == 0)
			{
				return;
			}
			if (unwedgedMachine == null || !unwedgedMachine.IsSpawned)
			{
				RestoreMachineCollisionsServer();
				return;
			}
			foreach (var unwedgedPair in unwedgedPairs)
			{
				if (!(unwedgedPair.own == null) && !(unwedgedPair.machine == null))
				{
					Bounds bounds = unwedgedPair.own.bounds;
					bounds.Expand(0.06f);
					if (bounds.Intersects(unwedgedPair.machine.bounds))
					{
						return;
					}
				}
			}
			RestoreMachineCollisionsServer();
		}

		private void RestoreMachineCollisionsServer()
		{
			foreach (var unwedgedPair in unwedgedPairs)
			{
				if (unwedgedPair.own != null && unwedgedPair.machine != null)
				{
					Physics.IgnoreCollision(unwedgedPair.own, unwedgedPair.machine, ignore: false);
				}
			}
			unwedgedPairs.Clear();
			unwedgedMachine = null;
		}

		internal static Vector3 UniformCargoLocalPosition(bool bale, int baleIndex, int looseIndex, int baleCount)
		{
			if (bale)
			{
				return new Vector3(0f, 0.76f + (float)baleIndex * 0.46f, -0.02f);
			}
			int num = 12;
			int num2 = looseIndex / num;
			int num3 = looseIndex % num;
			int num4 = num3 / 3;
			int num5 = num3 % 3;
			float num6 = ((baleCount > 0) ? (0.76f + (float)baleCount * 0.46f - 0.2f) : 0.7f);
			return new Vector3(((float)num5 - 1f) * 0.2f, num6 + (float)num2 * 0.12f, (1.5f - (float)num4) * 0.2f + TrayBasinFloorCenter.z);
		}

		private void PositionCargoUniformlyServer(HayPiecePickup pickup, int baleIndex, int looseIndex)
		{
			int num = 0;
			foreach (HayPiecePickup item in securedCargo)
			{
				if (item != null && item.IsHayBale)
				{
					num++;
				}
			}
			Vector3 position = UniformCargoLocalPosition(pickup.IsHayBale, baleIndex, looseIndex, num);
			Quaternion quaternion = (pickup.IsHayBale ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity);
			pickup.SecureAsWheelbarrowCargoServer(base.transform.TransformPoint(position), base.transform.rotation * quaternion, this);
		}

		internal static Pose TrayHeapCargoLocalPose(float baseDepth)
		{
			Quaternion quaternion = Quaternion.Euler(-7f, 0f, 0f);
			return new Pose(TrayBasinFloorCenter + quaternion * Vector3.up * Mathf.Max(0f, baseDepth), quaternion);
		}

		internal float GetPushedContentsWeightServer(PhysicsPlayerController player, SearchPileMode mode)
		{
			if (!base.IsServer || activePusher != player)
			{
				return 0f;
			}
			int num = 0;
			foreach (HayPiecePickup item in securedCargo)
			{
				if (item != null && !item.IsNeedle)
				{
					num += item.BundlePieceCount;
				}
			}
			return BackpackUpgradeBalance.ContentsWeight(mode, num) * CrewToolUpgradeBalance.WheelbarrowWeight(HaystackDirector.ForWorldComponent(this, server: true)?.ToolUpgradeLevelFor(HayTool.Wheelbarrow, player.OwnerClientId) ?? 0);
		}

		private bool CanFitCargo(HayPiecePickup pickup)
		{
			HaystackDirector haystackDirector = HaystackDirector.ForWorldComponent(this, server: true);
			int num = ((haystackDirector != null && haystackDirector.gameObject.scene == base.gameObject.scene) ? haystackDirector.ToolCapacity(HayTool.Wheelbarrow) : CrewToolUpgradeBalance.Capacity(HayTool.Wheelbarrow, 0));
			if (pickup == null)
			{
				return false;
			}
			if (pickup.IsHayBale && CargoUnits == 0)
			{
				return true;
			}
			return (long)CargoUnits + (long)pickup.BundlePieceCount <= num;
		}

		private void Awake()
		{
			body = GetComponent<Rigidbody>();
			interactionEnvelope = GetComponent<BoxCollider>();
			ResolveAuthoredReferences();
			CaptureWheelVisualRestPose();
			pushReach = Mathf.Clamp(pushReach, 0.25f, 0.35f);
			handWeightSupportFraction = Mathf.Max(handWeightSupportFraction, 0.86f);
			minimumBodyMass = Mathf.Max(minimumBodyMass, 108f);
		}

		private void Start()
		{
			if (interactionEnvelope != null)
			{
				AccurateNeedleItemColliders.Clear(base.gameObject, interactionEnvelope, restoreSolidEnvelope: false);
				interactionEnvelope.isTrigger = true;
			}
			ConfigureWheelContact();
			if (body != null)
			{
				body.constraints |= (RigidbodyConstraints)80;
				body.mass = Mathf.Max(body.mass, minimumBodyMass);
				body.ResetCenterOfMass();
				Vector3 centerOfMass = body.centerOfMass;
				centerOfMass.y = Mathf.Min(centerOfMass.y, 0.18f);
				body.centerOfMass = centerOfMass;
				body.linearDamping = Mathf.Max(body.linearDamping, 0.18f);
				body.angularDamping = Mathf.Clamp(body.angularDamping, 1.4f, 2f);
				body.maxAngularVelocity = Mathf.Min(body.maxAngularVelocity, 8f);
				body.maxDepenetrationVelocity = Mathf.Min(body.maxDepenetrationVelocity, 4f);
				body.solverIterations = Mathf.Max(body.solverIterations, 10);
				body.solverVelocityIterations = Mathf.Max(body.solverVelocityIterations, 4);
				body.interpolation = RigidbodyInterpolation.Interpolate;
				body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
			}
		}

		private void FixedUpdate()
		{
			TickHayPassThrough();
			if (base.IsServer)
			{
				KeepUprightServer();
				RefreshSecuredCargoServer();
				TickMachineCollisionRestoreServer();
			}
		}

		internal static Quaternion UprightRotation(Quaternion rotation)
		{
			Vector3 vector = Vector3.ProjectOnPlane(Quaternion.FromToRotation(rotation * Vector3.up, Vector3.up) * rotation * Vector3.forward, Vector3.up);
			if (!(vector.sqrMagnitude > 1E-08f))
			{
				return Quaternion.identity;
			}
			return Quaternion.LookRotation(vector.normalized, Vector3.up);
		}

		private void KeepUprightServer()
		{
			if (body == null)
			{
				return;
			}
			if ((body.constraints & (RigidbodyConstraints)0x50) != (RigidbodyConstraints)80)
			{
				body.constraints |= (RigidbodyConstraints)80;
			}
			if (body.isKinematic)
			{
				return;
			}
			Vector3 angularVelocity = body.angularVelocity;
			Quaternion rotation = body.rotation;
			bool flag = !uprightPrimed;
			uprightPrimed = true;
			if (Vector3.Angle(rotation * Vector3.up, Vector3.up) > 0.1f)
			{
				Quaternion quaternion = UprightRotation(rotation);
				Quaternion rotation2 = (flag ? quaternion : Quaternion.RotateTowards(rotation, quaternion, 240f * Time.fixedDeltaTime));
				body.rotation = rotation2;
				if (flag)
				{
					base.transform.rotation = rotation2;
				}
			}
			if (angularVelocity.x != 0f || angularVelocity.z != 0f || body.angularVelocity.x != 0f || body.angularVelocity.z != 0f)
			{
				body.angularVelocity = new Vector3(0f, angularVelocity.y, 0f);
			}
		}

		private void LateUpdate()
		{
			PresentOwnerPushLocally();
			if (frontWheelVisualPivot == null || frontWheelCollider == null)
			{
				return;
			}
			if (!visualWheelPrimed)
			{
				previousVisualPosition = base.transform.position;
				visualWheelPrimed = true;
				return;
			}
			Vector3 lhs = base.transform.position - previousVisualPosition;
			previousVisualPosition = base.transform.position;
			if (lhs.sqrMagnitude > 2.25f)
			{
				return;
			}
			float num = Mathf.Max(0.05f, frontWheelCollider.radius);
			float num2 = Vector3.Dot(lhs, -base.transform.forward);
			visualWheelRoll += num2 / num * 57.29578f;
			frontWheelVisualPivot.localRotation = wheelVisualRestRotation * Quaternion.AngleAxis(visualWheelRoll, Vector3.right);
			float num3 = Mathf.Abs(num2) / Mathf.Max(0.0001f, Time.deltaTime);
			float num4 = Mathf.InverseLerp(rollSoundStartSpeed, Mathf.Max(rollSoundStartSpeed + 0.01f, rollSoundFullSpeed), num3);
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.WheelbarrowRoll, frontWheelVisualPivot, num4 > 0f, num4);
			if (num3 > rollSoundStartSpeed)
			{
				creakTravelAccumulator += Mathf.Abs(num2);
				bool flag = SecuredCargoCount > 0;
				float num5 = (flag ? loadedCreakTravel : emptyCreakTravel);
				if (creakTravelAccumulator >= num5)
				{
					creakTravelAccumulator %= Mathf.Max(0.25f, num5);
					GameplayEventSfx.PlayAttached(flag ? GameplaySfxEvent.WheelbarrowCreakLoaded : GameplaySfxEvent.WheelbarrowCreak, frontWheelVisualPivot);
				}
			}
		}

		private void PresentOwnerPushLocally()
		{
			if (base.IsServer || !base.IsSpawned || base.NetworkManager.LocalClient?.PlayerObject == null || leftHandleGrip == null || rightHandleGrip == null)
			{
				return;
			}
			NetworkObject playerObject = base.NetworkManager.LocalClient.PlayerObject;
			TwoHandGrabController component = playerObject.GetComponent<TwoHandGrabController>();
			if (component == null || !component.IsPushingWheelbarrowOwner || !component.IsHoldingGrabbableOwner(GetComponent<GrabbableBody>()))
			{
				return;
			}
			PhysicsPlayerController component2 = playerObject.GetComponent<PhysicsPlayerController>();
			if (!(component2?.ViewCamera == null))
			{
				Vector3 vector = Vector3.ProjectOnPlane(component2.ViewCamera.transform.forward, Vector3.up).normalized;
				if (vector.sqrMagnitude < 0.01f)
				{
					vector = component2.transform.forward;
				}
				Quaternion quaternion = Quaternion.LookRotation(-vector, Vector3.up);
				Vector3 a = base.transform.InverseTransformPoint((leftHandleGrip.position + rightHandleGrip.position) * 0.5f);
				Vector3 position = component2.ViewCamera.transform.position + vector * pushReach + Vector3.up * pushHeightFromEye - quaternion * Vector3.Scale(a, base.transform.lossyScale);
				base.transform.SetPositionAndRotation(position, quaternion);
			}
		}

		private void OnDisable()
		{
			if (frontWheelVisualPivot != null)
			{
				GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.WheelbarrowRoll, frontWheelVisualPivot, playing: false);
			}
		}

		public int GripIndexForHand(HandSide hand)
		{
			if (hand != HandSide.Left)
			{
				return 1;
			}
			return 0;
		}

		public bool TryGetGripWorld(int index, out Vector3 worldPoint, out Vector3 worldNormal)
		{
			Transform transform = index switch
			{
				0 => leftHandleGrip, 
				1 => rightHandleGrip, 
				_ => null, 
			};
			if (transform == null)
			{
				worldPoint = Vector3.zero;
				worldNormal = Vector3.forward;
				return false;
			}
			worldPoint = transform.position;
			worldNormal = transform.forward;
			return true;
		}

		public Vector3 GetDesiredHandleWorld(PhysicsPlayerController player, HandSide hand)
		{
			if (player == null)
			{
				return base.transform.position;
			}
			Vector3 vector = Vector3.ProjectOnPlane(player.ServerViewRotation * Vector3.forward, Vector3.up);
			if (vector.sqrMagnitude < 0.0001f)
			{
				vector = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up);
			}
			if (vector.sqrMagnitude < 0.0001f)
			{
				vector = Vector3.forward;
			}
			vector.Normalize();
			Vector3 normalized = Vector3.Cross(Vector3.up, vector).normalized;
			float num = ((hand == HandSide.Left) ? (-1f) : 1f);
			return player.ServerEyePosition + vector * pushReach + Vector3.up * pushHeightFromEye + normalized * (num * pushHandleHalfWidth);
		}

		public void BeginPushServer(PhysicsPlayerController player)
		{
			if (base.IsServer && player != null)
			{
				CrewSuitColor component = player.GetComponent<CrewSuitColor>();
				SetSkinServer((component != null) ? component.CurrentAppearance.Skins.Wheelbarrow : 0u);
			}
			if (base.IsServer && !(player == null))
			{
				activePusher = player;
				if (TryGetComponent<ConveyorCargoStabilizer>(out var component2))
				{
					component2.enabled = false;
				}
				if (body != null)
				{
					body.WakeUp();
					body.angularVelocity = Vector3.ClampMagnitude(body.angularVelocity, 1.5f);
				}
			}
		}

		public void EndPushServer(PhysicsPlayerController player)
		{
			if (base.IsServer && (!(activePusher != null) || !(player != activePusher)))
			{
				activePusher = null;
			}
		}

		internal Vector3 PushInteractionPoint(Vector3 origin)
		{
			if (!(interactionEnvelope != null))
			{
				return base.transform.position;
			}
			return interactionEnvelope.ClosestPoint(origin);
		}

		internal static Vector3 PushRootPosition(Vector3 desiredHandles, Vector3 localHandles, Quaternion rotation)
		{
			return desiredHandles - rotation * localHandles;
		}

		public void ApplyStablePushServer(PhysicsPlayerController player)
		{
			if (base.IsServer && !(player == null) && !(player.Body == null) && !(body == null) && !body.isKinematic && !(leftHandleGrip == null) && !(rightHandleGrip == null))
			{
				if (activePusher != player)
				{
					activePusher = player;
				}
				Vector3 desiredHandles = (GetDesiredHandleWorld(player, HandSide.Left) + GetDesiredHandleWorld(player, HandSide.Right)) * 0.5f;
				Vector3 vector = Vector3.ProjectOnPlane(player.ServerViewRotation * Vector3.forward, Vector3.up);
				if (vector.sqrMagnitude < 0.0001f)
				{
					vector = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up);
				}
				if (vector.sqrMagnitude < 0.0001f)
				{
					vector = Vector3.forward;
				}
				vector.Normalize();
				Quaternion quaternion = Quaternion.LookRotation(-vector, Vector3.up);
				Vector3 vector2 = (leftHandleGrip.position + rightHandleGrip.position) * 0.5f;
				Vector3 localHandles = Quaternion.Inverse(body.rotation) * (vector2 - body.position);
				Vector3 steeringError = PushRootPosition(desiredHandles, localHandles, quaternion) - body.position;
				TickMachineUnwedgeServer(steeringError);
				Vector3 vector3 = new Vector3(steeringError.x * followPositionGain, steeringError.y * followVerticalGain, steeringError.z * followPositionGain);
				vector3 = Vector3.ClampMagnitude(vector3, maximumFollowCorrectionSpeed);
				Vector3 target = CalculatePushVelocity(player.ServerObservedVelocity, vector3, body.linearVelocity, player.IsGrounded);
				body.linearVelocity = Vector3.MoveTowards(body.linearVelocity, target, followAcceleration * Time.fixedDeltaTime);
				(quaternion * Quaternion.Inverse(body.rotation)).ToAngleAxis(out var angle, out var axis);
				if (angle > 180f)
				{
					angle -= 360f;
				}
				Vector3 vector4 = ((axis.sqrMagnitude > 0.0001f) ? (axis.normalized * (angle * (MathF.PI / 180f) * followRotationGain)) : Vector3.zero);
				vector4 = Vector3.ClampMagnitude(Vector3.Project(vector4, Vector3.up), maximumFollowAngularSpeed);
				body.angularVelocity = Vector3.MoveTowards(body.angularVelocity, vector4, followAngularAcceleration * Time.fixedDeltaTime);
				if (player.IsGrounded)
				{
					body.AddForce(-Physics.gravity * handWeightSupportFraction, ForceMode.Acceleration);
				}
			}
		}

		internal static Vector3 CalculatePushVelocity(Vector3 playerVelocity, Vector3 correction, Vector3 cartVelocity, bool playerGrounded)
		{
			Vector3 result = Vector3.ProjectOnPlane(playerVelocity, Vector3.up) + correction;
			if (!playerGrounded)
			{
				result.y = Mathf.Min(0f, cartVelocity.y);
			}
			return result;
		}

		public bool TrySecureCargoServer(HayPiecePickup pickup, ulong sender, out string rejection)
		{
			rejection = string.Empty;
			if (!base.IsServer || pickup == null || pickup.IsNeedle || !pickup.IsHeld || pickup.HolderClientId != sender)
			{
				rejection = "Hold hay to load the wheelbarrow";
				return false;
			}
			if (securedCargo.Contains(pickup))
			{
				return true;
			}
			if (!CanFitCargo(pickup))
			{
				rejection = "The wheelbarrow is full";
				return false;
			}
			pickup.StowHeldWithoutPhysicsServer();
			return SecureLooseCargoServer(pickup);
		}

		internal bool SecureLooseCargoServer(HayPiecePickup pickup)
		{
			if (!base.IsServer || pickup == null || pickup.IsHeld || pickup.IsNeedle || pickup.IsCarriedByBird || pickup.IsSecuredAsCargo || !CanFitCargo(pickup))
			{
				return false;
			}
			securedCargo.Add(pickup);
			networkCargoCount.Value = securedCargo.Count;
			PositionCargoServer(pickup, securedCargo.Count - 1);
			double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.timeAsDouble);
			if (num >= nextCargoSettleSoundAt)
			{
				nextCargoSettleSoundAt = num + (double)cargoSettleSoundCooldown;
				PlayWheelbarrowEventClientRpc(GameplaySfxEvent.WheelbarrowCargoSettle);
			}
			return true;
		}

		public void ConfigureAuthoredRig(Transform leftGrip, Transform rightGrip, WheelCollider wheel, Transform wheelVisual)
		{
			leftHandleGrip = leftGrip;
			rightHandleGrip = rightGrip;
			frontWheelCollider = wheel;
			frontWheelVisualPivot = wheelVisual;
			CaptureWheelVisualRestPose();
		}

		private void ResolveAuthoredReferences()
		{
			if ((object)leftHandleGrip == null)
			{
				leftHandleGrip = base.transform.Find("Left Handle Grip");
			}
			if ((object)rightHandleGrip == null)
			{
				rightHandleGrip = base.transform.Find("Right Handle Grip");
			}
			Transform transform = base.transform.Find("Wheelbarrow Physics");
			if (frontWheelCollider == null && transform != null)
			{
				frontWheelCollider = transform.GetComponentInChildren<WheelCollider>(includeInactive: true);
			}
			if (frontWheelVisualPivot == null)
			{
				Transform transform2 = base.transform.Find("Stylized Wheelbarrow Model");
				frontWheelVisualPivot = ((transform2 != null) ? transform2.Find("Front Wheel Visual Pivot") : null);
			}
		}

		private void CaptureWheelVisualRestPose()
		{
			if (!(frontWheelVisualPivot == null))
			{
				wheelVisualRestRotation = frontWheelVisualPivot.localRotation;
				visualWheelRoll = 0f;
				visualWheelPrimed = false;
			}
		}

		private void ConfigureWheelContact()
		{
			if (!(frontWheelCollider == null))
			{
				frontWheelCollider.mass = 12f;
				frontWheelCollider.suspensionDistance = 0.055f;
				frontWheelCollider.forceAppPointDistance = 0.08f;
				JointSpring suspensionSpring = frontWheelCollider.suspensionSpring;
				suspensionSpring.spring = 24000f;
				suspensionSpring.damper = 3600f;
				suspensionSpring.targetPosition = 0.5f;
				frontWheelCollider.suspensionSpring = suspensionSpring;
				WheelFrictionCurve forwardFriction = frontWheelCollider.forwardFriction;
				forwardFriction.extremumSlip = 0.32f;
				forwardFriction.extremumValue = 1f;
				forwardFriction.asymptoteSlip = 0.72f;
				forwardFriction.asymptoteValue = 0.58f;
				forwardFriction.stiffness = 1.15f;
				frontWheelCollider.forwardFriction = forwardFriction;
				WheelFrictionCurve sidewaysFriction = frontWheelCollider.sidewaysFriction;
				sidewaysFriction.extremumSlip = 0.22f;
				sidewaysFriction.extremumValue = 1f;
				sidewaysFriction.asymptoteSlip = 0.55f;
				sidewaysFriction.asymptoteValue = 0.72f;
				sidewaysFriction.stiffness = 1.35f;
				frontWheelCollider.sidewaysFriction = sidewaysFriction;
			}
		}

		private void RefreshSecuredCargoServer()
		{
			for (int num = securedCargo.Count - 1; num >= 0; num--)
			{
				HayPiecePickup hayPiecePickup = securedCargo[num];
				if (hayPiecePickup == null || !hayPiecePickup.IsSpawned || hayPiecePickup.IsHeld || !hayPiecePickup.IsSecuredAsCargo)
				{
					securedCargo.RemoveAt(num);
				}
				else
				{
					PositionCargoServer(hayPiecePickup, num);
				}
			}
			if (networkCargoCount.Value != securedCargo.Count)
			{
				networkCargoCount.Value = securedCargo.Count;
			}
		}

		private void PositionCargoServer(HayPiecePickup pickup, int index)
		{
			if (pickup == null)
			{
				return;
			}
			if (pickup.IsWheelbarrowHeapCargo)
			{
				Pose pose = TrayHeapCargoLocalPose(pickup.WheelbarrowHeapBaseDepth);
				pickup.SecureAsWheelbarrowCargoServer(base.transform.TransformPoint(pose.position), base.transform.rotation * pose.rotation, this);
				return;
			}
			int num = 0;
			int num2 = 0;
			for (int i = 0; i < index; i++)
			{
				HayPiecePickup hayPiecePickup = securedCargo[i];
				if (hayPiecePickup != null && hayPiecePickup.IsHayBale)
				{
					num++;
				}
				else
				{
					num2++;
				}
			}
			if (FullGameFeatures.Enabled)
			{
				PositionCargoUniformlyServer(pickup, num, num2);
				return;
			}
			int num3 = num2 / 3;
			int num4 = num2 % 3;
			float x = (pickup.IsHayBale ? 0f : ((float)(num4 - 1) * 0.22f));
			float z = (pickup.IsHayBale ? (-0.02f) : (0.13f - (float)(num3 % 4) * 0.22f));
			float num5 = num3 / 4;
			float y = (pickup.IsHayBale ? (0.76f + (float)num * 0.46f) : (0.7f + num5 * 0.12f));
			Vector3 position = new Vector3(x, y, z);
			if (body != null && cargoSettleAmplitude > 0f)
			{
				float num6 = Mathf.Clamp01(body.linearVelocity.magnitude * 0.22f + body.angularVelocity.magnitude * 0.12f);
				float num7 = Time.fixedTime * 4.2f + (float)index * 1.73f;
				position += new Vector3(Mathf.Sin(num7), Mathf.Abs(Mathf.Sin(num7 * 0.73f)) * 0.35f, Mathf.Cos(num7 * 0.83f)) * (cargoSettleAmplitude * num6);
			}
			Quaternion quaternion = (pickup.IsHayBale ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.Euler(8f + (float)(index % 3) * 5f, (float)index * 37f, 88f));
			pickup.SecureAsWheelbarrowCargoServer(base.transform.TransformPoint(position), base.transform.rotation * quaternion, this);
		}

		[ClientRpc]
		private void PlayWheelbarrowEventClientRpc(GameplaySfxEvent eventType)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(2187621758u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in eventType, default(FastBufferWriter.ForEnums));
				__endSendClientRpc(ref bufferWriter, 2187621758u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				GameplayEventSfx.PlayAttached(eventType, base.transform);
			}
		}

		public override void OnNetworkDespawn()
		{
			EndSkinPresentation();
			if (frontWheelVisualPivot != null)
			{
				GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.WheelbarrowRoll, frontWheelVisualPivot, playing: false);
			}
			activePusher = null;
			uprightPrimed = false;
			securedCargo.Clear();
			if (base.IsServer)
			{
				RestoreMachineCollisionsServer();
			}
			base.OnNetworkDespawn();
		}

		internal void SetSkinServer(uint style)
		{
			if (base.IsServer && SkinCatalog.IsValidStyle(style))
			{
				networkSkinStyle.Value = style;
			}
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			AlphaUnreliableDeltas.Apply(this);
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
			global::RecoveryFarmTools.Apply(transform.Find("Stylized Wheelbarrow Model"),HayTool.Wheelbarrow);
            SkinPresentation.Attach(base.gameObject, SkinTarget.Wheelbarrow).Apply(current);
		}

		protected override void __initializeVariables()
		{
			if (CompetitiveSourceSlot == null)
			{
				throw new Exception("HayWheelbarrowVehicle.CompetitiveSourceSlot cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			CompetitiveSourceSlot.Initialize(this);
			__nameNetworkVariable(CompetitiveSourceSlot, "CompetitiveSourceSlot");
			NetworkVariableFields.Add(CompetitiveSourceSlot);
			if (networkCargoCount == null)
			{
				throw new Exception("HayWheelbarrowVehicle.networkCargoCount cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkCargoCount.Initialize(this);
			__nameNetworkVariable(networkCargoCount, "networkCargoCount");
			NetworkVariableFields.Add(networkCargoCount);
			if (networkSkinStyle == null)
			{
				throw new Exception("HayWheelbarrowVehicle.networkSkinStyle cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkSkinStyle.Initialize(this);
			__nameNetworkVariable(networkSkinStyle, "networkSkinStyle");
			NetworkVariableFields.Add(networkSkinStyle);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(2187621758u, __rpc_handler_2187621758, "PlayWheelbarrowEventClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_2187621758(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out GameplaySfxEvent value, default(FastBufferWriter.ForEnums));
				((HayWheelbarrowVehicle)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((HayWheelbarrowVehicle)target).PlayWheelbarrowEventClientRpc(value);
				((HayWheelbarrowVehicle)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "HayWheelbarrowVehicle";
		}
	}
}
