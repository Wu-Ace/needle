using System;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class RoyaleEconomy
	{
		public const double PriceFactor = 0.25;

		public const long StartingMoney = 2500L;

		public static double Factor { get; private set; } = 0.25;

		public static bool Active => RoyaleSession.IsActive;

		public static bool UnlocksEverything => Active;

		internal static void UseFactor(double factor)
		{
			Factor = ((double.IsNaN(factor) || double.IsInfinity(factor) || factor <= 0.0) ? 0.25 : Math.Min(10.0, Math.Max(0.01, factor)));
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetFactor()
		{
			Factor = 0.25;
		}

		public static int Price(int credits)
		{
			if (!Active)
			{
				return credits;
			}
			return (int)Math.Min(2147483647L, Discount(credits));
		}

		public static long Price(long credits)
		{
			if (!Active)
			{
				return credits;
			}
			return Discount(credits);
		}

		public static long Discount(long credits)
		{
			if (credits <= 0)
			{
				return 0L;
			}
			return WorkTimeEconomy.RoundPurchasePrice((double)credits * Factor);
		}
	}
}
