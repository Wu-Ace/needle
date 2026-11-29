using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class WorldItemBoundsGuard
	{
		internal const float UnderTerrainTolerance = 0.35f;

		internal const float SunkCentreTolerance = 0.05f;

		internal const float FenceInset = 1.2f;

		internal const float SurfaceClearance = 0.3f;

		private static WildlifePlayArea area;

		private static HaystackDirector areaDirector;

		private static float areaCapturedAt = float.NegativeInfinity;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			area = null;
			areaDirector = null;
			areaCapturedAt = float.NegativeInfinity;
		}

		internal static bool TryResolveRecovery(Vector3 position, float halfHeight, out Vector3 recovery, bool sunkCentre = false)
		{
			recovery = position;
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			if (activeServerDirector == null || !float.IsFinite(position.x) || !float.IsFinite(position.y) || !float.IsFinite(position.z))
			{
				return false;
			}
			if (area == null || areaDirector != activeServerDirector || Time.unscaledTime - areaCapturedAt > 10f)
			{
				area = WildlifePlayArea.Capture(activeServerDirector.DomeCenterWorld, Mathf.Max(100f, activeServerDirector.DomeRadius + 30f));
				areaDirector = activeServerDirector;
				areaCapturedAt = Time.unscaledTime;
			}
			bool flag = area.HasFence && !area.Contains(position, 0f);
			Vector3 vector = (flag ? area.NearestInside(position, 1.2f) : position);
			if (!TerrainSandService.TryGetTerrainHeight(vector, out var height))
			{
				return false;
			}
			bool flag2 = (sunkCentre ? (position.y < height - 0.05f) : (position.y + halfHeight < height - 0.35f));
			if (!flag && !flag2)
			{
				return false;
			}
			vector.y = Mathf.Max(flag ? position.y : float.NegativeInfinity, height + halfHeight + 0.3f);
			if (flag && vector.y > height + 4f)
			{
				vector.y = height + halfHeight + 0.3f;
			}
			recovery = vector;
			return true;
		}
	}
}
