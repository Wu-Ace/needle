using UnityEngine;

namespace NeedleInAHaystack
{
	public static class VanUnderbodyCollisionBlocker
	{
		public const string BlockerName = "Van Underbody Collision Blocker";

		private const string CargoFloorName = "Cargo Floor";

		private const float BottomLocalY = -0.15f;

		private const float HorizontalOverlap = 0.08f;

		private const float FloorOverlap = 0.02f;

		private const float MinimumHeight = 0.1f;

		public static BoxCollider Ensure(Transform vanRoot)
		{
			if (vanRoot == null)
			{
				return null;
			}
			BoxCollider boxCollider = FindCargoFloor(vanRoot);
			if (boxCollider == null)
			{
				return null;
			}
			Bounds bounds = BoundsInLocalSpace(boxCollider, vanRoot);
			float num = Mathf.Max(bounds.min.y + 0.02f, -0.050000004f);
			Transform transform = vanRoot.Find("Van Underbody Collision Blocker");
			if (transform == null)
			{
				transform = new GameObject("Van Underbody Collision Blocker").transform;
				transform.SetParent(vanRoot, worldPositionStays: false);
			}
			transform.gameObject.layer = vanRoot.gameObject.layer;
			transform.localPosition = Vector3.zero;
			transform.localRotation = Quaternion.identity;
			transform.localScale = Vector3.one;
			BoxCollider boxCollider2 = transform.GetComponent<BoxCollider>();
			if (boxCollider2 == null)
			{
				boxCollider2 = transform.gameObject.AddComponent<BoxCollider>();
			}
			boxCollider2.enabled = true;
			boxCollider2.isTrigger = false;
			boxCollider2.center = new Vector3(bounds.center.x, (-0.15f + num) * 0.5f, bounds.center.z);
			boxCollider2.size = new Vector3(bounds.size.x + 0.16f, num - -0.15f, bounds.size.z + 0.16f);
			return boxCollider2;
		}

		private static BoxCollider FindCargoFloor(Transform vanRoot)
		{
			BoxCollider[] componentsInChildren = vanRoot.GetComponentsInChildren<BoxCollider>(includeInactive: true);
			foreach (BoxCollider boxCollider in componentsInChildren)
			{
				if (boxCollider != null && boxCollider.name == "Cargo Floor" && !boxCollider.isTrigger)
				{
					return boxCollider;
				}
			}
			return null;
		}

		private static Bounds BoundsInLocalSpace(BoxCollider collider, Transform localSpace)
		{
			Vector3 a = collider.size * 0.5f;
			Vector3 vector = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
			Vector3 vector2 = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
			for (int i = -1; i <= 1; i += 2)
			{
				for (int j = -1; j <= 1; j += 2)
				{
					for (int k = -1; k <= 1; k += 2)
					{
						Vector3 position = collider.center + Vector3.Scale(a, new Vector3(i, j, k));
						Vector3 rhs = localSpace.InverseTransformPoint(collider.transform.TransformPoint(position));
						vector = Vector3.Min(vector, rhs);
						vector2 = Vector3.Max(vector2, rhs);
					}
				}
			}
			Bounds result = default;
			result.SetMinMax(vector, vector2);
			return result;
		}
	}
}
