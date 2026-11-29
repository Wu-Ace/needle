using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class BirdTheftPolicy
	{
		internal const int FlockSize = 3;

		internal const float ExposureGrace = 5f;

		internal const float GuaranteedAttemptSeconds = 45f;

		internal const float MaximumNeedleCarrySeconds = 90f;

		internal const float NeedleDropDelaySeconds = 4f;

		internal const float SwoopSeconds = 1.35f;

		internal const float NeedleCargoFlightSpeed = 3.5f;

		internal const float PlayerTheftChance = 0.1f;

		internal const float NightRoostAmount = 0.6f;

		internal static bool AttemptsPlayerTheft(double roll)
		{
			return roll < 0.10000000149011612;
		}

		internal static bool TickExposure(ref float seconds, ref bool due, ref bool goesAhead, bool exposed, float elapsed, bool objective, System.Random random)
		{
			float num = seconds;
			seconds = (exposed ? (seconds + elapsed) : Mathf.Max(0f, seconds - elapsed * 8f));
			if (num <= 0f && seconds > 0f)
			{
				goesAhead = AttemptsPlayerTheft(random.NextDouble());
			}
			if (!exposed)
			{
				due = false;
			}
			else if (!due && random.NextDouble() < (double)IntervalChance(num, seconds, objective))
			{
				if (goesAhead)
				{
					due = true;
				}
				else
				{
					seconds = 0f;
				}
			}
			if (exposed & goesAhead)
			{
				return seconds >= 5f;
			}
			return false;
		}

		internal static bool RoostsAtNight(float nightAmount)
		{
			return nightAmount >= 0.6f;
		}

		internal static float CargoFlightSpeed(float secondsSinceTheft, bool carriesNeedle = false)
		{
			if (!carriesNeedle)
			{
				return Mathf.Lerp(16f, 5f, Mathf.SmoothStep(0f, 1f, (secondsSinceTheft - 0.75f) / 2.25f));
			}
			return 3.5f;
		}

		internal static bool HasTimedReturn(bool objective, SearchPileMode mode)
		{
			if (objective)
			{
				return mode == SearchPileMode.NeedleInHay;
			}
			return false;
		}

		internal static bool IsValuable(bool objective, HayRarity rarity)
		{
			if (!objective)
			{
				return rarity != HayRarity.Common;
			}
			return true;
		}

		internal static float CumulativeHazard(float exposedSeconds)
		{
			float num = Mathf.Max(0f, exposedSeconds - 5f) / 9f;
			return num * num;
		}

		internal static float IntervalChance(float previousExposure, float exposure, bool objective)
		{
			if (exposure <= previousExposure)
			{
				return 0f;
			}
			if (exposure >= 45f)
			{
				return 1f;
			}
			return 1f - Mathf.Exp(0f - Mathf.Max(0f, CumulativeHazard(exposure) - CumulativeHazard(previousExposure)));
		}

		internal static Vector3 SwoopPoint(Vector3 start, Vector3 departure, Vector3 target, float t)
		{
			t = Mathf.Clamp01(t);
			Vector3 normalized = Vector3.ProjectOnPlane(target - start, Vector3.up).normalized;
			Vector3 vector = start + departure.normalized * 4f;
			Vector3 vector2 = target - normalized * 3f + Vector3.up * 3.5f;
			float num = 1f - t;
			return num * num * num * start + 3f * num * num * t * vector + 3f * num * t * t * vector2 + t * t * t * target;
		}
	}
}
