using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class JoinerRouting : MonoBehaviour
	{
		internal const float CommittedDepth = -1f;

		internal const float StrandedOwnerSeconds = 1.5f;

		private Rigidbody owner;

		private Collider ownerCollider;

		private float ownerSeenAt;

		private int nextSide = -1;

		private int ownerSide;

		private int trainLength;

		private float lastLeftWait = float.NegativeInfinity;

		private float lastRightWait = float.NegativeInfinity;

		internal const float MergeClearDepth = -0.3f;

		internal const float MovingSpeed = 0.2f;

		internal const int MaximumTrainLength = 3;

		public int PreferredSide => nextSide;

		private bool MayFollowOwner(int side, Vector3 local, float otherWait, float now)
		{
			if (owner == null || side != ownerSide || owner.linearVelocity.sqrMagnitude <= 0.040000003f)
			{
				return false;
			}
			if (now - otherWait < 0.15f && trainLength >= 3)
			{
				return false;
			}
			OwnerExtent(out var center, out var _, out var _);
			return center.z > local.z;
		}

		private bool OwnerPastMerge()
		{
			if (owner == null)
			{
				return false;
			}
			OwnerExtent(out var center, out var along, out var _);
			if (center.z - along > -0.3f)
			{
				return owner.linearVelocity.sqrMagnitude > 0.040000003f;
			}
			return false;
		}

		private void OwnerExtent(out Vector3 center, out float along, out float lateral)
		{
			if (ownerCollider == null)
			{
				ownerCollider = owner.GetComponentInChildren<Collider>();
			}
			center = base.transform.InverseTransformPoint((ownerCollider != null) ? ownerCollider.bounds.center : owner.worldCenterOfMass);
			Vector3 vector = ((ownerCollider != null) ? ownerCollider.bounds.extents : Vector3.zero);
			along = Mathf.Abs(base.transform.InverseTransformVector(Vector3.right).z) * vector.x + Mathf.Abs(base.transform.InverseTransformVector(Vector3.up).z) * vector.y + Mathf.Abs(base.transform.InverseTransformVector(Vector3.forward).z) * vector.z;
			lateral = Mathf.Abs(base.transform.InverseTransformVector(Vector3.right).x) * vector.x + Mathf.Abs(base.transform.InverseTransformVector(Vector3.up).x) * vector.y + Mathf.Abs(base.transform.InverseTransformVector(Vector3.forward).x) * vector.z;
		}

		private bool OwnerCleared(float now)
		{
			if (owner == null || !owner.gameObject.activeInHierarchy || ConveyorRider.IsInert(owner) || (owner.TryGetComponent<HayPiecePickup>(out var component) && component.IsHeld))
			{
				return true;
			}
			if (now - ownerSeenAt > 1.5f && !ConveyorRider.IsRiding(owner))
			{
				return true;
			}
			OwnerExtent(out var center, out var along, out var lateral);
			if (!(center.z - along > 1.55f) && !(center.z + along < -2.55f))
			{
				return Mathf.Abs(center.x) - lateral > 2.75f;
			}
			return true;
		}

		public bool MayAdvance(Rigidbody cargo, int side, Vector3 local)
		{
			return MayAdvance(cargo, side, local, Time.fixedTime);
		}

		internal bool MayAdvance(Rigidbody cargo, int side, Vector3 local, float now)
		{
			if (cargo == null)
			{
				return false;
			}
			if (OwnerCleared(now) || (owner != cargo && OwnerPastMerge()))
			{
				owner = null;
				ownerCollider = null;
			}
			if (owner == cargo)
			{
				ownerSeenAt = now;
				return true;
			}
			if (owner != null && side == ownerSide)
			{
				OwnerExtent(out var center, out var _, out var _);
				if (local.z > center.z)
				{
					return true;
				}
			}
			if (local.z < -1.35f)
			{
				return true;
			}
			if (ConveyorRider.IsLoneStrandCargo(cargo))
			{
				return true;
			}
			if (local.z > -1f)
			{
				return true;
			}
			if (side < 0)
			{
				lastLeftWait = now;
			}
			else
			{
				lastRightWait = now;
			}
			float num = ((side < 0) ? lastRightWait : lastLeftWait);
			if (MayFollowOwner(side, local, num, now))
			{
				owner = cargo;
				ownerSeenAt = now;
				ownerCollider = cargo.GetComponentInChildren<Collider>();
				trainLength++;
				return true;
			}
			if (owner != null)
			{
				return false;
			}
			if (side != nextSide && now - num < 0.15f)
			{
				return false;
			}
			owner = cargo;
			ownerSeenAt = now;
			ownerCollider = cargo.GetComponentInChildren<Collider>();
			ownerSide = side;
			trainLength = 1;
			nextSide = -side;
			return true;
		}
	}
}
