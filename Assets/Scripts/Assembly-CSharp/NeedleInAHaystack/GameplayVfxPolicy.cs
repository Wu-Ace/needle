using UnityEngine;

namespace NeedleInAHaystack
{
	public static class GameplayVfxPolicy
	{
		public const int GlobalActiveCap = 24;

		public static bool IsPresentationSuppressed(GameplayVfxEvent eventType)
		{
			return eventType == GameplayVfxEvent.PickupChaff;
		}

		public static float ResolveQualityScale(GameplayVfxQuality quality, int unityQualityLevel)
		{
			switch (quality)
			{
			case GameplayVfxQuality.Disabled:
				return 0f;
			case GameplayVfxQuality.Low:
				return 0.5f;
			case GameplayVfxQuality.Medium:
				return 0.75f;
			case GameplayVfxQuality.High:
				return 1f;
			default:
				if (unityQualityLevel <= 0)
				{
					return 0.5f;
				}
				if (unityQualityLevel <= 2)
				{
					return 0.75f;
				}
				return 1f;
			}
		}

		public static int ResolveParticleCount(int authoredCount, GameplayVfxQuality quality, int unityQualityLevel, bool reducedParticles)
		{
			float num = ResolveQualityScale(quality, unityQualityLevel);
			if (reducedParticles)
			{
				num *= 0.5f;
			}
			if (!(num <= 0f))
			{
				return Mathf.Max(1, Mathf.RoundToInt((float)authoredCount * num));
			}
			return 0;
		}

		public static int ResolveActiveCap(int authoredCap, GameplayVfxQuality quality, int unityQualityLevel, bool reducedParticles)
		{
			float num = ResolveQualityScale(quality, unityQualityLevel);
			if (reducedParticles)
			{
				num *= 0.65f;
			}
			if (!(num <= 0f))
			{
				return Mathf.Max(1, Mathf.CeilToInt((float)authoredCap * num));
			}
			return 0;
		}

		public static bool CanActivate(int activeForEffect, int effectCap, int activeGlobal, int globalCap)
		{
			if (effectCap > 0 && globalCap > 0 && activeForEffect < effectCap)
			{
				return activeGlobal < globalCap;
			}
			return false;
		}

		public static float ResolveNearestDistanceSquared(Vector3 point, Vector3[] viewerPositions)
		{
			if (viewerPositions == null || viewerPositions.Length == 0)
			{
				return float.PositiveInfinity;
			}
			float num = float.PositiveInfinity;
			for (int i = 0; i < viewerPositions.Length; i++)
			{
				num = Mathf.Min(num, (point - viewerPositions[i]).sqrMagnitude);
			}
			return num;
		}
	}
}
