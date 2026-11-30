using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class DogPopulationPolicy
	{
		internal const int MaximumTamedDogs = 3;

		internal const int MaximumWildDogs = 1;

		internal const float MinimumFirstWildSeconds = 45f;

		internal const float MaximumFirstWildSeconds = 90f;

		internal const float MinimumReturnSeconds = 90f;

		internal const float MaximumReturnSeconds = 180f;

		internal const float MinimumStaySeconds = 300f;

		internal const float MaximumStaySeconds = 480f;

		internal const float LureGraceSeconds = 45f;

		internal const float DomeClearance = 12f;

		internal const float NearBandMinimum = 20f;

		internal const float NearBandMaximum = 40f;

		internal const float NearRingStep = 20f;

		internal const float CrewEyeHeight = 1.7f;

		internal const float SeenAbove = 0.25f;

		internal const int MaximumNearRings = 8;

		internal const int NearRingAttempts = 16;

		internal const float PlayerClearance = 18f;

		internal const float SpawnClearHalfWidth = 0.8f;

		internal const float SpawnLevelRise = 0.6f;

		internal const float SpawnOpenSky = 12f;

		internal const float FenceInsetMinimum = 4f;

		internal const float FenceInsetMaximum = 12f;

		internal const float WildRoamRadius = 8f;

		internal const float MinimumLeaveSeconds = 60f;

		internal const float LeaveWalkAllowance = 1.6f;

		internal const float MaximumLeaveSeconds = 180f;

		internal static bool MayRelease(bool fullGame, bool competitive, bool royale, bool impossible, bool bonusLevel, bool hasFence)
		{
			return (fullGame && !competitive && !royale && !impossible && !bonusLevel) & hasFence;
		}

		internal static bool ShouldSpawnWild(int wild, int tamed, float now, float dueAt)
		{
			if (wild < 1 && tamed < 3 && float.IsFinite(dueAt))
			{
				return now >= dueAt;
			}
			return false;
		}

		internal static float FirstWildDelay(double sample)
		{
			return Mathf.Lerp(45f, 90f, Sample01(sample));
		}

		internal static float ReturnDelay(double sample)
		{
			return Mathf.Lerp(90f, 180f, Sample01(sample));
		}

		internal static float StaySeconds(double sample)
		{
			return Mathf.Lerp(300f, 480f, Sample01(sample));
		}

		internal static int NearRings(float domeRadius, float farthestWallDistance)
		{
			if (!float.IsFinite(domeRadius) || !float.IsFinite(farthestWallDistance))
			{
				return 1;
			}
			return Mathf.Clamp(Mathf.CeilToInt((farthestWallDistance - (Mathf.Max(0f, domeRadius) + 20f)) / 20f), 1, 8);
		}

		internal static float NearRingDistance(float domeRadius, int ring, double sample)
		{
			float num = Mathf.Max(0f, float.IsFinite(domeRadius) ? domeRadius : 0f) + 20f + (float)Mathf.Max(0, ring) * 20f;
			return Mathf.Lerp(num, num + 20f, Sample01(sample));
		}

		internal static bool IsClearOfPlayers(float nearestPlayerDistance)
		{
			return nearestPlayerDistance >= 18f;
		}

		internal static bool IsLevel(float lowest, float highest)
		{
			if (float.IsFinite(lowest) && float.IsFinite(highest))
			{
				return highest - lowest <= 0.6f;
			}
			return false;
		}

		internal static float LeaveSeconds(float distance, float speed)
		{
			if (!float.IsFinite(distance) || !float.IsFinite(speed) || speed <= 0.1f)
			{
				return 60f;
			}
			return Mathf.Clamp(Mathf.Max(0f, distance) / speed * 1.6f, 60f, 180f);
		}

		internal static bool KeepsOnRelease(bool tamed, bool sameFarm)
		{
			return tamed & sameFarm;
		}

		internal static bool ShouldLeave(float now, float leaveAt, float lastLuredAt)
		{
			if (now >= leaveAt)
			{
				return now - lastLuredAt >= 45f;
			}
			return false;
		}

		internal static float Sample01(double sample)
		{
			if (!double.IsFinite(sample))
			{
				return 0f;
			}
			return Mathf.Clamp01((float)sample);
		}
	}
}
