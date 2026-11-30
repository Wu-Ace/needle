using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[Serializable]
	public struct HayRarityTuning
	{
		private const int LegacyGoldOneIn = 5000;

		private const int LegacyDiamondOneIn = 100000;

		public const int DefaultGoldOneIn = 20000;

		public const int DefaultLapisOneIn = 25000;

		public const int DefaultDiamondOneIn = 500000;

		public const int DefaultGoldSaleValue = 25;

		public const int DefaultLapisSaleValue = 100;

		public const int DefaultDiamondSaleValue = 500;

		[Min(2f)]
		public int goldOneIn;

		[Min(2f)]
		public int lapisOneIn;

		[Min(2f)]
		public int diamondOneIn;

		[Min(2f)]
		public int goldSaleValue;

		[Min(2f)]
		public int lapisSaleValue;

		[Min(2f)]
		public int diamondSaleValue;

		public static HayRarityTuning Default => new HayRarityTuning
		{
			goldOneIn = 20000,
			lapisOneIn = 25000,
			diamondOneIn = 500000,
			goldSaleValue = 25,
			lapisSaleValue = 100,
			diamondSaleValue = 500
		};

		public HayRarityTuning Validated()
		{
			HayRarityTuning result = this;
			if (result.goldOneIn == 5000 && result.lapisOneIn == 25000 && result.diamondOneIn == 100000)
			{
				result.goldOneIn = 20000;
				result.diamondOneIn = 500000;
			}
			result.goldOneIn = ((result.goldOneIn >= 2) ? result.goldOneIn : 20000);
			result.lapisOneIn = ((result.lapisOneIn >= result.goldOneIn) ? result.lapisOneIn : Math.Max(25000, result.goldOneIn));
			result.diamondOneIn = ((result.diamondOneIn >= result.lapisOneIn) ? result.diamondOneIn : Math.Max(500000, result.lapisOneIn));
			result.goldSaleValue = ((result.goldSaleValue >= 2) ? result.goldSaleValue : 25);
			result.lapisSaleValue = ((result.lapisSaleValue > result.goldSaleValue) ? result.lapisSaleValue : Math.Max(100, result.goldSaleValue + 1));
			result.diamondSaleValue = ((result.diamondSaleValue > result.lapisSaleValue) ? result.diamondSaleValue : Math.Max(500, result.lapisSaleValue + 1));
			return result;
		}
	}
}
