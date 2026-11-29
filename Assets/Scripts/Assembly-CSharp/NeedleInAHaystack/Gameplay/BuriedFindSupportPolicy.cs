using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class BuriedFindSupportPolicy
	{
		public const int ConsecutiveUnsupportedChecksToRelease = 2;

		public static int ResolveRequiredOccupiedSamples(int sampleCount)
		{
			if (sampleCount > 0)
			{
				return 1;
			}
			return 0;
		}

		public static bool HasEnoughSupport(int occupiedSamples, int sampleCount)
		{
			if (sampleCount > 0)
			{
				return Mathf.Clamp(occupiedSamples, 0, sampleCount) >= ResolveRequiredOccupiedSamples(sampleCount);
			}
			return false;
		}

		public static bool ShouldRelease(int occupiedSamples, int sampleCount, int consecutiveUnsupportedChecks)
		{
			if (!HasEnoughSupport(occupiedSamples, sampleCount))
			{
				return consecutiveUnsupportedChecks >= 2;
			}
			return false;
		}

		public static bool IsOccupiedSample(Vector3 worldPoint, Vector3 domeBaseCenter, float radius, float height, float collisionCertifiedRemaining01, ushort collisionCertifiedOccupancyMask)
		{
			return IsOccupiedSampleForDistribution(worldPoint, domeBaseCenter, radius, height, collisionCertifiedRemaining01, collisionCertifiedOccupancyMask);
		}

		public static bool IsOccupiedSampleForDistribution(Vector3 worldPoint, Vector3 domeBaseCenter, float radius, float height, float collisionCertifiedRemaining01, ushort collisionCertifiedOccupancyMask, int distributionVersion = 0)
		{
			Vector3 fromBaseCenter = worldPoint - domeBaseCenter;
			if (fromBaseCenter.y < 0f || collisionCertifiedOccupancyMask == 0 || HayDomeRenderer.EvaluateDomeNormalizedDistance(fromBaseCenter, radius, height) > 1f)
			{
				return false;
			}
			float num = Mathf.Max(Mathf.Abs(radius), 0.001f);
			float num2 = Mathf.Max(Mathf.Abs(height), 0.001f);
			float num3 = Mathf.Clamp01(new Vector2(fromBaseCenter.x, fromBaseCenter.z).magnitude / num);
			float num4 = num2 * Mathf.Sqrt(Mathf.Clamp01(1f - num3 * num3));
			if (num4 <= 0.0001f)
			{
				return false;
			}
			float num5 = Mathf.Clamp01(fromBaseCenter.y / num4);
			float num6 = HayExcavationCollider.EvaluateCollisionHeight01(collisionCertifiedRemaining01, (distributionVersion == 1) ? 1f : 0.72f);
			if (num5 >= num6)
			{
				return false;
			}
			int num7 = HayDomeRenderer.ResolveVerticalOccupancySlice(num5);
			return (HayDomeRenderer.SettledMask(collisionCertifiedOccupancyMask) & (1 << num7)) != 0;
		}
	}
}
