using Unity.Profiling;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class ConveyorCargoStabilizer : MonoBehaviour
	{
		private Rigidbody body;

		private HayInventoryWorldItem processingOwner;

		private RigidbodyConstraints addedConstraints;

		private float sleepThresholdBeforeSupport;

		private float lastSupportTime;

		private float unsupportedUntil;

		private const float UnsupportedRetrySeconds = 0.5f;

		private bool supported;

		private HayInventoryWorldItem belt;

		private readonly ConveyorFlowMemory flow = new ConveyorFlowMemory();

		private readonly RaycastHit[] supportHits = new RaycastHit[64];

		private readonly RaycastHit[] queueHits = new RaycastHit[16];

		private Collider cargoCollider;

		private const float MaximumStackHeight = 3.5f;

		private const float BundleAlignmentDegreesPerSecond = 300f;

		private const float MaximumLateralCenteringSpeed = 1.5f;

		private const float RecoveryHalfWidth = 1.05f;

		private const float RecoveryVerticalBand = 1.35f;

		private const float RecoveryCentringStrength = 3f;

		private const float MaximumRecoverySpeed = 1.2f;

		private static readonly ProfilerMarker SupportOnBeltMarker = new ProfilerMarker("Needle.Conveyor.SupportOnBelt");

		private static readonly ProfilerMarker StayChecksMarker = new ProfilerMarker("Needle.Conveyor.StayChecks");

		public bool IsSupported
		{
			get
			{
				if (!base.enabled || !supported || !(belt != null))
				{
					return ConveyorRider.IsRiding(body);
				}
				return true;
			}
		}

		internal bool IsSupportingCargo
		{
			get
			{
				if ((!supported || !(Time.fixedTime - lastSupportTime < 0.25f)) && (!(processingOwner != null) || !processingOwner.IsSpawned || !processingOwner.ToolActive))
				{
					return ConveyorRider.IsRiding(body);
				}
				return true;
			}
		}

		internal static bool PauseForProcessing(Rigidbody cargo, HayInventoryWorldItem owner, bool gather = true)
		{
			if (cargo == null)
			{
				return false;
			}
			if (ConveyorRider.IsRiding(cargo))
			{
				HayInventoryWorldItem hayInventoryWorldItem = ConveyorRider.ProcessingOwner(cargo);
				if (hayInventoryWorldItem != null && hayInventoryWorldItem != owner && hayInventoryWorldItem.IsSpawned && hayInventoryWorldItem.ToolActive)
				{
					return false;
				}
				return ConveyorRider.Pause(cargo, owner, gather);
			}
			ConveyorCargoStabilizer conveyorCargoStabilizer = cargo.GetComponent<ConveyorCargoStabilizer>();
			if (conveyorCargoStabilizer == null)
			{
				conveyorCargoStabilizer = cargo.gameObject.AddComponent<ConveyorCargoStabilizer>();
			}
			if (conveyorCargoStabilizer.processingOwner != null && conveyorCargoStabilizer.processingOwner != owner && conveyorCargoStabilizer.processingOwner.IsSpawned && conveyorCargoStabilizer.processingOwner.ToolActive)
			{
				return false;
			}
			conveyorCargoStabilizer.processingOwner = owner;
			cargo.linearVelocity = Vector3.Project(cargo.linearVelocity, Vector3.up);
			return true;
		}

		internal static HayInventoryWorldItem HeldBy(Rigidbody cargo)
		{
			if (cargo == null)
			{
				return null;
			}
			HayInventoryWorldItem hayInventoryWorldItem = ConveyorRider.ProcessingOwner(cargo);
			if (hayInventoryWorldItem != null)
			{
				return hayInventoryWorldItem;
			}
			if (!cargo.TryGetComponent<ConveyorCargoStabilizer>(out var component))
			{
				return null;
			}
			return component.processingOwner;
		}

		internal static void ResumeAfterProcessing(Rigidbody cargo)
		{
			ConveyorRider.Resume(cargo);
			if (cargo != null && cargo.TryGetComponent<ConveyorCargoStabilizer>(out var component))
			{
				component.processingOwner = null;
			}
		}

		private static bool IsFreeHay(Rigidbody candidate)
		{
			if (candidate != null && candidate.TryGetComponent<HayPiecePickup>(out var component) && !component.IsHeld && !component.IsSecuredAsCargo && !component.IsBalePhysicsStaged)
			{
				return component.IsWorldPickup;
			}
			return false;
		}

		private void OnCollisionStay(Collision collision)
		{
			using (StayChecksMarker.Auto())
			{
				if (supported && !(belt == null) && belt.IsServer && IsFreeHay(body) && IsFreeHay(collision.rigidbody))
				{
					SupportOnBeltFromContact(collision.rigidbody, belt);
				}
			}
		}

		public static void Support(Rigidbody cargo)
		{
			SupportCargo(cargo, null, fromContact: true);
		}

		public static void SupportOnBelt(Rigidbody cargo, HayInventoryWorldItem conveyor)
		{
			SupportCargo(cargo, conveyor, fromContact: false);
		}

		internal static void SupportOnBeltFromContact(Rigidbody cargo, HayInventoryWorldItem conveyor)
		{
			SupportCargo(cargo, conveyor, fromContact: true);
		}

		internal static bool IsConveyorCargo(Rigidbody cargo)
		{
			if (!ConveyorRider.IsRiding(cargo))
			{
				if (cargo != null && cargo.TryGetComponent<ConveyorCargoStabilizer>(out var component))
				{
					return component.IsSupportingCargo;
				}
				return false;
			}
			return true;
		}

		private static void SupportCargo(Rigidbody cargo, HayInventoryWorldItem conveyor, bool fromContact)
		{
			using (SupportOnBeltMarker.Auto())
			{
				if (cargo == null || cargo.isKinematic || cargo.GetComponentInParent<PhysicsPlayerController>() != null || (fromContact ? ConveyorRider.TryAttachFromContact(cargo, conveyor) : ConveyorRider.TryAttach(cargo, conveyor)))
				{
					return;
				}
				cargo.TryGetComponent<HayWheelbarrowVehicle>(out var component);
				if (component != null && component.IsBeingPushed)
				{
					if (cargo.TryGetComponent<ConveyorCargoStabilizer>(out var component2))
					{
						component2.enabled = false;
					}
					return;
				}
				HandheldItem componentInParent = cargo.GetComponentInParent<HandheldItem>();
				if (componentInParent != null && componentInParent.IsHeld)
				{
					return;
				}
				cargo.TryGetComponent<ConveyorCargoStabilizer>(out var component3);
				if (!(component3 != null) || !(Time.fixedTime < component3.unsupportedUntil))
				{
					if (component3 == null)
					{
						component3 = cargo.gameObject.AddComponent<ConveyorCargoStabilizer>();
					}
					component3.body = cargo;
					if (conveyor != null)
					{
						component3.belt = conveyor;
					}
					if (component3.cargoCollider == null)
					{
						component3.cargoCollider = cargo.GetComponentInChildren<Collider>();
					}
					if (!component3.supported)
					{
						component3.addedConstraints = ((!(component != null)) ? (RigidbodyConstraints.FreezeRotation & ~cargo.constraints) : RigidbodyConstraints.None);
						cargo.constraints |= component3.addedConstraints;
						component3.sleepThresholdBeforeSupport = cargo.sleepThreshold;
						component3.supported = true;
					}
					cargo.sleepThreshold = 0f;
					if (component == null)
					{
						cargo.angularVelocity = Vector3.zero;
					}
					component3.lastSupportTime = Time.fixedTime;
					component3.enabled = true;
				}
			}
		}

		private void FixedUpdate()
		{
			if (TryGetComponent<HayWheelbarrowVehicle>(out var component) && component.IsBeingPushed)
			{
				Release();
				base.enabled = false;
				return;
			}
			HandheldItem componentInParent = GetComponentInParent<HandheldItem>();
			if (body != null && !body.isKinematic && belt != null && belt.IsServer && (componentInParent == null || !componentInParent.IsHeld) && TryDriveSupportedCargo())
			{
				lastSupportTime = Time.fixedTime;
			}
			if (body == null || body.isKinematic || (componentInParent != null && componentInParent.IsHeld) || Time.fixedTime - lastSupportTime > Time.fixedDeltaTime * 1.5f)
			{
				if (body != null && !body.isKinematic)
				{
					unsupportedUntil = Time.fixedTime + 0.5f;
				}
				Release();
				base.enabled = false;
			}
		}

		private bool TryDriveSupportedCargo()
		{
			float depth = ((cargoCollider != null) ? Mathf.Max(0.15f, body.worldCenterOfMass.y - cargoCollider.bounds.min.y + 0.15f) : 0.75f);
			Collider collider = FindSupportingDeck(body.worldCenterOfMass, depth);
			if (collider == null && cargoCollider != null)
			{
				Bounds bounds = cargoCollider.bounds;
				for (int i = -1; i <= 1; i++)
				{
					if (!(collider == null))
					{
						break;
					}
					for (int j = -1; j <= 1; j++)
					{
						if (!(collider == null))
						{
							break;
						}
						if (j != 0 || i != 0)
						{
							Vector3 position = body.worldCenterOfMass + new Vector3(bounds.extents.x * (float)j * 0.8f, 0f, bounds.extents.z * (float)i * 0.8f);
							position = cargoCollider.ClosestPoint(position);
							collider = FindSupportingDeck(position, depth);
						}
					}
				}
			}
			HayInventoryWorldItem hayInventoryWorldItem = ((collider != null) ? collider.GetComponentInParent<HayInventoryWorldItem>() : null);
			if (hayInventoryWorldItem == null || !hayInventoryWorldItem.HasPower)
			{
				return TryRecoverOntoBelt();
			}
			belt = hayInventoryWorldItem;
			if (!ConveyorRider.CarriesCargo(belt))
			{
				body.linearVelocity = Vector3.Project(body.linearVelocity, belt.transform.up);
				return true;
			}
			ConveyorFlow.Sample(belt, collider, body, body.worldCenterOfMass, flow, out var direction, out var up, out var correction, out var hold);
			if (hold)
			{
				Vector3 vector = Vector3.ProjectOnPlane(body.linearVelocity, up);
				body.linearVelocity += Vector3.MoveTowards(vector, Vector3.zero, 0.55f) - vector;
				return true;
			}
			if (processingOwner != null && processingOwner == belt && processingOwner.IsSpawned && processingOwner.ToolActive)
			{
				body.linearVelocity = Vector3.Project(body.linearVelocity, up);
				return true;
			}
			Vector3 vector2 = Vector3.ProjectOnPlane(body.linearVelocity, up);
			float num = ConveyorFlow.Speed(belt);
			if (IsFreeHay(body) && cargoCollider is BoxCollider boxCollider)
			{
				Vector3 halfExtents = Vector3.Scale(boxCollider.size * 0.49f, boxCollider.transform.lossyScale);
				int num2 = Physics.BoxCastNonAlloc(boxCollider.transform.TransformPoint(boxCollider.center), halfExtents, direction.normalized, queueHits, boxCollider.transform.rotation, 0.18f, -1, QueryTriggerInteraction.Ignore);
				for (int k = 0; k < num2; k++)
				{
					Rigidbody rigidbody = queueHits[k].rigidbody;
					if (!(rigidbody == body) && IsFreeHay(rigidbody) && IsDownstreamQueueBlocker(body.worldCenterOfMass, rigidbody.worldCenterOfMass, direction))
					{
						num = Mathf.Min(num, Mathf.Max(0f, Vector3.Dot(rigidbody.linearVelocity, direction.normalized)) + Mathf.Max(0f, queueHits[k].distance - 0.02f) * 5f);
					}
				}
			}
			Vector3 target = direction.normalized * num + correction;
			if (body.TryGetComponent<HayPiecePickup>(out var component) && component.IsBundle)
			{
				Vector3 direction2 = (component.IsHayBale ? Vector3.Cross(direction, up) : direction);
				Quaternion quaternion = BundleTransportRotation(body.rotation, direction2, up, 300f * Time.fixedDeltaTime);
				if (Quaternion.Angle(body.rotation, quaternion) > 0.01f)
				{
					body.MoveRotation(quaternion);
				}
			}
			body.WakeUp();
			body.linearVelocity += Vector3.MoveTowards(vector2, target, 0.55f) - vector2;
			return true;
		}

		internal static bool IsDownstreamQueueBlocker(Vector3 cargo, Vector3 other, Vector3 direction)
		{
			return Vector3.Dot(other - cargo, direction.normalized) > 0.025f;
		}

		internal static Quaternion BundleTransportRotation(Quaternion current, Vector3 direction, Vector3 up, float maximumDegrees)
		{
			Vector3 normalized = Vector3.ProjectOnPlane(direction, up).normalized;
			if (normalized.sqrMagnitude < 0.01f || up.sqrMagnitude < 0.01f)
			{
				return current;
			}
			return Quaternion.RotateTowards(current, Quaternion.LookRotation(normalized, up.normalized), Mathf.Max(0f, maximumDegrees));
		}

		private bool TryRecoverOntoBelt()
		{
			if (belt == null || !belt.HasPower || body == null)
			{
				return false;
			}
			Transform transform = belt.transform;
			Vector3 vector = transform.InverseTransformPoint(body.worldCenterOfMass);
			if (Mathf.Abs(vector.x) > 1.05f || Mathf.Abs(vector.z) > 3.5f || Mathf.Abs(vector.y) > 1.35f)
			{
				return false;
			}
			Vector3 up = transform.up;
			if (!ConveyorRider.CarriesCargo(belt))
			{
				body.linearVelocity = Vector3.Project(body.linearVelocity, up);
				return true;
			}
			Vector3 normalized = Vector3.ProjectOnPlane(transform.forward, up).normalized;
			if (normalized.sqrMagnitude < 0.01f)
			{
				return false;
			}
			float num = Mathf.Min(1.2f, 2.45f * ConveyorFlow.SpeedMultiplier(belt));
			Vector3 target = normalized * num + Vector3.ClampMagnitude(-transform.right * vector.x * 3f, 1.5f);
			Vector3 vector2 = Vector3.ProjectOnPlane(body.linearVelocity, up);
			body.WakeUp();
			body.linearVelocity += Vector3.MoveTowards(vector2, target, 0.55f) - vector2;
			return true;
		}

		private Collider FindSupportingDeck(Vector3 point, float depth)
		{
			bool flag = IsFreeHay(body);
			float num = depth + 0.05f + (flag ? 3.5f : 0f);
			int num2 = Physics.RaycastNonAlloc(point + Vector3.up * 0.05f, Vector3.down, supportHits, num, -1, QueryTriggerInteraction.Ignore);
			if (((num2 == supportHits.Length) & flag) && num > depth + 0.05f)
			{
				num2 = Physics.RaycastNonAlloc(point + Vector3.up * 0.05f, Vector3.down, supportHits, depth + 0.05f, -1, QueryTriggerInteraction.Ignore);
			}
			if (num2 == supportHits.Length)
			{
				return null;
			}
			float num3 = float.PositiveInfinity;
			float num4 = float.PositiveInfinity;
			Collider collider = null;
			for (int i = 0; i < num2; i++)
			{
				RaycastHit raycastHit = supportHits[i];
				if (!(raycastHit.collider == null) && !(raycastHit.collider.attachedRigidbody == body) && !(raycastHit.distance >= num3))
				{
					if (flag && IsFreeHay(raycastHit.collider.attachedRigidbody))
					{
						num4 = Mathf.Min(num4, raycastHit.distance);
						continue;
					}
					num3 = raycastHit.distance;
					collider = raycastHit.collider;
				}
			}
			HayInventoryWorldItem hayInventoryWorldItem = ((collider != null) ? collider.GetComponentInParent<HayInventoryWorldItem>() : null);
			if (num3 > depth + 0.05f && num4 > depth + 0.05f)
			{
				return null;
			}
			if (hayInventoryWorldItem != null)
			{
				HayTool tool = hayInventoryWorldItem.Tool;
				if ((tool == HayTool.Conveyor || tool == HayTool.ConveyorTJunction || tool == HayTool.Joiner || FactoryCatalog.IsMachine(hayInventoryWorldItem.Tool)) && hayInventoryWorldItem.ToolActive)
				{
					return collider;
				}
			}
			return null;
		}

		private void OnDisable()
		{
			Release();
		}

		private void OnDestroy()
		{
			Release();
		}

		private void Release()
		{
			processingOwner = null;
			if (supported && body != null)
			{
				body.constraints &= ~addedConstraints;
				body.sleepThreshold = sleepThresholdBeforeSupport;
			}
			supported = false;
			belt = null;
			flow.Clear();
			addedConstraints = RigidbodyConstraints.None;
		}
	}
}
