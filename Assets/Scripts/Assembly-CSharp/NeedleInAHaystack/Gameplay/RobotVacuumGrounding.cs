using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class RobotVacuumGrounding
	{
		private static readonly RaycastHit[] Hits = new RaycastHit[32];

		internal static bool TryResolve(Vector3 requested, Transform machineRoot, out Vector3 grounded)
		{
			grounded = requested;
			int num = Physics.RaycastNonAlloc(requested + Vector3.up * 0.35f, Vector3.down, Hits, 0.8f, -1, QueryTriggerInteraction.Ignore);
			if (num == Hits.Length)
			{
				return false;
			}
			float num2 = float.PositiveInfinity;
			RaycastHit raycastHit = default;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit2 = Hits[i];
				if (!(raycastHit2.collider == null) && !(raycastHit2.distance >= num2) && !(raycastHit2.normal.y < 0.88f) && (!(machineRoot != null) || !raycastHit2.transform.IsChildOf(machineRoot)) && IsDriveSurface(raycastHit2.collider))
				{
					num2 = raycastHit2.distance;
					raycastHit = raycastHit2;
				}
			}
			if (num2 == float.PositiveInfinity)
			{
				return false;
			}
			grounded = raycastHit.point + raycastHit.normal * 0.02f;
			return true;
		}

		internal static bool IsDriveSurface(Collider collider)
		{
			if (collider == null || collider.isTrigger)
			{
				return false;
			}
			if (collider is TerrainCollider)
			{
				return true;
			}
			HayInventoryWorldItem componentInParent = collider.GetComponentInParent<HayInventoryWorldItem>();
			if (componentInParent != null && componentInParent.ToolActive)
			{
				return DeckStructures.IsWalkDeck(componentInParent.Tool);
			}
			return false;
		}

		internal static bool HasContinuousSupport(Vector3 from, Vector3 to, Transform machineRoot)
		{
			int num = Mathf.CeilToInt(Vector3.Distance(from, to) / 0.25f);
			if (num > 128)
			{
				return false;
			}
			Vector3 vector = from;
			for (int i = 1; i <= num; i++)
			{
				Vector3 requested = Vector3.Lerp(from, to, (float)i / (float)num);
				requested.y = vector.y;
				if (!TryResolve(requested, machineRoot, out var grounded) || Mathf.Abs(grounded.y - vector.y) > 0.16f)
				{
					return false;
				}
				vector = grounded;
			}
			return Mathf.Abs(vector.y - to.y) <= 0.16f;
		}
	}
}
