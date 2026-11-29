using System;

namespace NeedleInAHaystack.Gameplay
{
	internal static class HorsePopulationPolicy
	{
		internal const int MinimumHorses = 1;

		internal const int MaximumHorses = 3;

		internal const float ExtraHorseChance = 0.35f;

		internal const float ExtraHorseCheckSeconds = 300f;

		internal static int ResolveCount(double sample)
		{
			return 1;
		}

		internal static int Shortfall(int living)
		{
			return Math.Max(0, 1 - Math.Max(0, living));
		}

		internal static bool ShouldAddHorse(int living, double sample)
		{
			if (living < 3 && double.IsFinite(sample) && sample >= 0.0)
			{
				return sample < 0.3499999940395355;
			}
			return false;
		}

		internal static bool MayRelease(bool fullGame, bool competitive, bool hasFence)
		{
			return (fullGame && !competitive) & hasFence;
		}
	}
}
