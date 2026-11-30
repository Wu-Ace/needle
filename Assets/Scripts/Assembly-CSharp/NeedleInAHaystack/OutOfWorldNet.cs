using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class OutOfWorldNet
	{
		internal const float FloorY = -20f;

		private const float SweepInterval = 0.5f;

		private static readonly List<StormPhysicsBody> Scratch = new List<StormPhysicsBody>(256);

		private static readonly RaycastHit[] Hits = new RaycastHit[32];

		private static float nextSweep;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			nextSweep = 0f;
			Scratch.Clear();
		}

		internal static void SweepServer(Vector3 fallbackCenter)
		{
			if (Time.time < nextSweep)
			{
				return;
			}
			nextSweep = Time.time + 0.5f;
			StormPhysicsRegistry.CopyActiveBodyMetadata(Scratch);
			foreach (StormPhysicsBody item in Scratch)
			{
				Rigidbody body = item.Body;
				if (!(body == null) && !body.isKinematic && !(item.Player != null) && !(item.Ragdoll != null) && !(item.Hay != null))
				{
					Vector3 position = body.position;
					if ((!IsFinite(position) || !(position.y >= -20f)) && (!(item.Item != null) || !item.Item.IsHeld) && (!(item.Grabbable != null) || !item.Grabbable.HasAnyReservation))
					{
						Recover(item, position, fallbackCenter);
					}
				}
			}
			Scratch.Clear();
		}

		private static void Recover(StormPhysicsBody entry, Vector3 fell, Vector3 fallbackCenter)
		{
			Rigidbody body = entry.Body;
			Vector3 point = ((entry.Grabbable != null && entry.Grabbable.TryGetResetPosition(out var position)) ? position : (IsFinite(fell) ? fell : fallbackCenter));
			float num = 0.25f;
			Collider[] componentsInChildren = body.GetComponentsInChildren<Collider>();
			bool flag = false;
			Bounds bounds = default;
			Collider[] array = componentsInChildren;
			foreach (Collider collider in array)
			{
				if (!collider.isTrigger && collider.enabled)
				{
					if (!flag)
					{
						bounds = collider.bounds;
						flag = true;
					}
					else
					{
						bounds.Encapsulate(collider.bounds);
					}
				}
			}
			if (flag && IsFinite(bounds.extents))
			{
				num = Mathf.Clamp(bounds.extents.y, 0.05f, 5f);
			}
			if (!TryTopSurface(point, body, out var surface) && !TryTopSurface(fallbackCenter, body, out surface))
			{
				surface = fallbackCenter;
			}
			Vector3 position2 = surface + Vector3.up * (num + 0.15f);
			Quaternion rotation = Quaternion.Euler(0f, IsFinite(body.rotation.eulerAngles) ? body.rotation.eulerAngles.y : 0f, 0f);
			body.linearVelocity = Vector3.zero;
			body.angularVelocity = Vector3.zero;
			body.position = position2;
			body.rotation = rotation;
			body.transform.SetPositionAndRotation(position2, rotation);
			NetworkPoseSnap.SnapIfPresent(body.gameObject);
		}

		private static bool TryTopSurface(Vector3 point, Rigidbody self, out Vector3 surface)
		{
			surface = default;
			if (!IsFinite(point))
			{
				return false;
			}
			int num = Physics.RaycastNonAlloc(new Vector3(point.x, 500f, point.z), Vector3.down, Hits, 1000f, -1, QueryTriggerInteraction.Ignore);
			bool flag = false;
			for (int i = 0; i < num; i++)
			{
				if (!(Hits[i].rigidbody == self) && !(Hits[i].point.y < -20f) && (!flag || Hits[i].point.y > surface.y))
				{
					surface = Hits[i].point;
					flag = true;
				}
			}
			return flag;
		}

		private static bool IsFinite(Vector3 value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y))
			{
				return float.IsFinite(value.z);
			}
			return false;
		}
	}
}
