using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class HorseHaystackPolicy
	{
		internal enum Rest : byte
		{
			Stand = 0,
			Stroll = 1,
			WanderOff = 2
		}

		internal const float MouthReach = 2.2f;

		internal const float BiteRadius = 0.42f;

		internal const float BiteDepth = 0.45f;

		internal const int BitePieces = 12;

		internal const float BiteIntervalSeconds = 4.2f;

		internal const float ChewSeconds = 2.8f;

		internal const float LooseHayReach = 1.1f;

		internal const float BesideMargin = 3f;

		internal const int MinimumBoutBites = 2;

		internal const int MaximumBoutBites = 4;

		internal const float MinimumRestSeconds = 7f;

		internal const float MaximumRestSeconds = 16f;

		internal const float WanderOffChance = 0.3f;

		internal const float StrollChance = 0.4f;

		internal const float MinimumWanderOffSeconds = 35f;

		internal const float MaximumWanderOffSeconds = 70f;

		internal const float MinimumStrollDistance = 2.5f;

		internal const float MaximumStrollDistance = 5.5f;

		internal const float ReachPatienceSeconds = 3f;

		internal const float RecheckSeconds = 8f;

		internal const float MaximumAimYawDegrees = 35f;

		internal static bool IsBesidePile(float planarDistanceToCenter, float pileRadius)
		{
			if (float.IsFinite(planarDistanceToCenter) && float.IsFinite(pileRadius) && pileRadius > 0f)
			{
				return planarDistanceToCenter <= pileRadius + 3f;
			}
			return false;
		}

		internal static int ResolveBoutBites(double sample)
		{
			return 2 + Mathf.Min(2, Mathf.FloorToInt(Sample01(sample) * 3f));
		}

		internal static float ResolveRestSeconds(double sample)
		{
			return Mathf.Lerp(7f, 16f, Sample01(sample));
		}

		internal static float ResolveWanderOffSeconds(double sample)
		{
			return Mathf.Lerp(35f, 70f, Sample01(sample));
		}

		internal static float ResolveStrollDistance(double sample)
		{
			return Mathf.Lerp(2.5f, 5.5f, Sample01(sample));
		}

		internal static float ResolveAimYaw(double sample)
		{
			return Mathf.Lerp(-35f, 35f, Sample01(sample));
		}

		internal static Rest ResolveRest(bool mayRoam, double sample)
		{
			if (!mayRoam)
			{
				return Rest.Stand;
			}
			float num = Sample01(sample);
			if (num < 0.3f)
			{
				return Rest.WanderOff;
			}
			if (!(num < 0.70000005f))
			{
				return Rest.Stand;
			}
			return Rest.Stroll;
		}

		internal static bool ShouldAbandonBout(float now, float lastReachableAt)
		{
			if (float.IsFinite(lastReachableAt))
			{
				return now - lastReachableAt > 3f;
			}
			return true;
		}

		private static float Sample01(double sample)
		{
			if (!double.IsFinite(sample))
			{
				return 0f;
			}
			return Mathf.Clamp01((float)sample);
		}
	}
}
