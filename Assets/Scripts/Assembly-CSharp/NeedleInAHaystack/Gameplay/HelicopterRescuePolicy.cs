using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class HelicopterRescuePolicy
	{
		internal const int MaximumRiders = 6;

		internal const float RiderSpacing = 2.35f;

		internal const float BoardingGripHeight = 2.6f;

		internal const float FadeSeconds = 1f;

		internal const float CreditsBlackHoldSeconds = 2.5f;

		internal const float FirstHoldDelay = 20f;

		internal static float CreditsBlackHold(HelicopterRescueSettings settings)
		{
			if (!(settings != null) || !settings.FinaleExplosion)
			{
				return 2.5f;
			}
			return Mathf.Max(2.5f, RescueFinaleBlast.BlackAge(settings) + settings.FinaleMusicTailSeconds - settings.DepartureSeconds);
		}

		internal static bool ShowsObjective(HelicopterRescuePhase phase, double phaseAge)
		{
			return phase == HelicopterRescuePhase.Boarding;
		}

		internal static bool CanDepart(int playableCount, int boardedCount, bool boardedNeedle)
		{
			return (playableCount > 0 && playableCount == boardedCount) & boardedNeedle;
		}

		internal static bool PausesWorld(HelicopterRescuePhase phase)
		{
			return phase != HelicopterRescuePhase.None;
		}

		internal static HelicopterRescuePhase ResumePhase(int saved)
		{
			if (saved > 0)
			{
				if (saved != 1)
				{
					return HelicopterRescuePhase.Approaching;
				}
				return HelicopterRescuePhase.Radio;
			}
			return HelicopterRescuePhase.None;
		}
	}
}
