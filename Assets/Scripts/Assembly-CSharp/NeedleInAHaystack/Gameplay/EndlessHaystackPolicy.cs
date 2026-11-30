using System;

namespace NeedleInAHaystack.Gameplay
{
	public static class EndlessHaystackPolicy
	{
		public const double RegrowSeconds = 0.5;

		public const double IdleSeconds = 3.0;

		public const int RegrowFloor = 2000;

		public const int RegrowCeiling = 25000;

		public const int RegrowDivisor = 8;

		public static int RegrowAmount(long totalHayPieces, long missing)
		{
			if (totalHayPieces <= 0 || missing <= 0)
			{
				return 0;
			}
			long val = Math.Clamp((missing + 8 - 1) / 8, 2000L, 25000L);
			return (int)Math.Min(missing, val);
		}

		public static int NeedlesPerHaystack(int layoutSeed, int generation, int batch)
		{
			return NeedleCollectionPolicy.CountForPile(layoutSeed * 31 + generation * 7919 + (batch + 1) * 104729);
		}

		public static long HayPerNeedle(long totalHayPieces, int needles)
		{
			return Math.Max(1L, totalHayPieces / Math.Max(1, needles));
		}
	}
}
