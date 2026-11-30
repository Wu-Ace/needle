using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(Collider))]
	public sealed class HandheldPlacementSurface : MonoBehaviour
	{
		[SerializeField]
		private bool acceptsFloorAnchors = true;

		[SerializeField]
		[Range(0f, 1f)]
		private float minimumUpwardNormal = 0.72f;

		public bool AcceptsFloorAnchors => acceptsFloorAnchors;

		public float MinimumUpwardNormal => minimumUpwardNormal;

		public bool AcceptsFloorHit(Vector3 normal)
		{
			if (acceptsFloorAnchors && IsFinite(normal) && normal.sqrMagnitude > 0.0001f)
			{
				return Vector3.Dot(normal.normalized, Vector3.up) >= minimumUpwardNormal;
			}
			return false;
		}

		private void OnValidate()
		{
			minimumUpwardNormal = Mathf.Clamp01(minimumUpwardNormal);
		}

		public static bool TryGetFloorSurface(Collider collider, out HandheldPlacementSurface surface)
		{
			surface = ((collider != null) ? collider.GetComponentInParent<HandheldPlacementSurface>() : null);
			if (surface != null)
			{
				return surface.acceptsFloorAnchors;
			}
			return false;
		}

		public static bool AcceptsFloorHit(Collider collider, Vector3 normal)
		{
			if (collider == null)
			{
				return false;
			}
			HayInventoryWorldItem componentInParent = collider.GetComponentInParent<HayInventoryWorldItem>();
			if (componentInParent != null && (componentInParent.Tool == HayTool.Ladder || DeckStructures.IsWalkDeck(componentInParent.Tool)))
			{
				if (componentInParent.ToolActive && !componentInParent.IsHeld && IsFinite(normal) && normal.sqrMagnitude > 0.0001f)
				{
					return Vector3.Dot(normal.normalized, Vector3.up) >= 0.72f;
				}
				return false;
			}
			HandheldPlacementSurface componentInParent2 = collider.GetComponentInParent<HandheldPlacementSurface>();
			if (componentInParent2 != null)
			{
				return componentInParent2.AcceptsFloorHit(normal);
			}
			if (collider is TerrainCollider && IsFinite(normal) && normal.sqrMagnitude > 0.0001f)
			{
				return Vector3.Dot(normal.normalized, Vector3.up) >= 0.72f;
			}
			return false;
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
