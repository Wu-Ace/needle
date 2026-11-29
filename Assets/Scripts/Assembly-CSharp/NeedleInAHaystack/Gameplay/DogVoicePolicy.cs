using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class DogVoicePolicy
	{
		internal const float FarmGapSeconds = 6f;

		internal const float NoticeAfterSeconds = 3f;

		internal const float FirstWhineSeconds = 10f;

		internal const float RunSecondsBeforePant = 3f;

		internal const float RunSpeed = 4.2f;

		internal const float PantCooldownSeconds = 40f;

		internal const double DeliveryBarkChance = 0.3;

		internal const double DeliveryPantChance = 0.4;

		internal static bool MayVoice(float now, float dogReadyAt, float farmReadyAt)
		{
			if (float.IsFinite(now) && now >= dogReadyAt)
			{
				return now >= farmReadyAt;
			}
			return false;
		}

		internal static float NextWhineDelay(double sample)
		{
			return Mathf.Lerp(30f, 55f, DogPopulationPolicy.Sample01(sample));
		}

		internal static bool IsWaiting(bool tamed, DogActivity activity, float speed)
		{
			if (speed < 0.25f)
			{
				if (!tamed)
				{
					return activity == DogActivity.Curious;
				}
				return activity == DogActivity.WaitForLocker;
			}
			return false;
		}

		internal static int DeliveryVoice(double roll)
		{
			if (!(roll < 0.3))
			{
				if (!(roll < 0.7))
				{
					return 0;
				}
				return 2;
			}
			return 1;
		}
	}
}
