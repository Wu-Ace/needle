using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class PlayerMobilityUpgradeBalance
	{
		public const int Maximum = 5;

		public static int PurchasableMaximum
		{
			get
			{
				if (!NeedleMapPolicy.FullGameOptions)
				{
					return 3;
				}
				return 5;
			}
		}

		public static float Movement(int level)
		{
			return 1f + 0.1f * (float)Mathf.Clamp(level, 0, 5);
		}

		public static float JumpHeight(int level)
		{
			return 1f + 0.15f * (float)Mathf.Clamp(level, 0, 5);
		}

		public static float JumpVelocity(int level)
		{
			return Mathf.Sqrt(JumpHeight(level));
		}

		public static int Price(bool jump, int level, int players)
		{
			if (level < 0 || level >= PurchasableMaximum)
			{
				return 0;
			}
			if (FullGameEconomy.Active && !jump)
			{
				return FullGameEconomy.Price(FullGameEconomy.MovementPrice(level), players, FullGameEconomy.SharedCrewMultiplier(FullGameEconomy.CrewFactor), sizeScaled: false);
			}
			int basePrice = ((!jump) ? (level switch
			{
				0 => 500, 
				1 => 2000, 
				2 => 6000, 
				3 => 15000, 
				_ => 35000, 
			}) : (level switch
			{
				0 => 300, 
				1 => 1200, 
				2 => 4000, 
				3 => 10000, 
				_ => 24000, 
			}));
			return NeedleHaystackPlayerScale.ScaleCrewUpgradePrice(basePrice, players);
		}
	}
}
