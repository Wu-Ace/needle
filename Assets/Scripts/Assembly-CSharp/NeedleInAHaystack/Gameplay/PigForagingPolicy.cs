using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class PigForagingPolicy
	{
		internal const int FullScentUnits = 32;

		internal const float MaximumVisitChance = 0.72f;

		internal const float MinimumCooldownScale = 0.62f;

		internal const float StaleLooseHayAttractionSeconds = 120f;

		internal static float ResolveScent01(int looseHayUnits)
		{
			return Mathf.Clamp01((float)Mathf.Max(0, looseHayUnits) / 32f);
		}

		internal static float ResolveVisitChance(float baseChance, int looseHayUnits)
		{
			float num = Mathf.Clamp01(baseChance);
			if (looseHayUnits <= 0)
			{
				return num;
			}
			float b = Mathf.Max(num, 0.72f);
			return Mathf.Lerp(num, b, PigHopMotion.Smooth01(ResolveScent01(looseHayUnits)));
		}

		internal static float ResolveCooldownScale(int looseHayUnits)
		{
			return Mathf.Lerp(1f, 0.62f, PigHopMotion.Smooth01(ResolveScent01(looseHayUnits)));
		}

		internal static bool CanBeginVisit(bool mayVisit, bool satiated, float now, float nextVisitAt, float deterredUntil)
		{
			if (mayVisit && !satiated && float.IsFinite(now) && now >= nextVisitAt)
			{
				return now >= deterredUntil;
			}
			return false;
		}

		internal static bool IsStaleLooseHay(double now, double looseSince)
		{
			if (double.IsFinite(now) && double.IsFinite(looseSince))
			{
				return now - looseSince >= 120.0;
			}
			return false;
		}

		internal static bool PreferDirectFoodApproach(bool directRouteHasOnlyPassableHay, float steeredAlignment)
		{
			if (directRouteHasOnlyPassableHay)
			{
				return steeredAlignment < 0.985f;
			}
			return false;
		}
	}
}
