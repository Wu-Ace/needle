using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class HopperStorageUpgrade
	{
		public const int MaxLevel = 3;

		public static int Capacity(int level)
		{
			return 30000 + 10000 * Mathf.Clamp(level, 0, 3);
		}

		public static int Price(int level, int players)
		{
			if (level >= 3)
			{
				return 0;
			}
			return NeedleHaystackPlayerScale.ScaleCrewUpgradePrice(level switch
			{
				0 => 4000, 
				1 => 10000, 
				_ => 25000, 
			} * 2, players);
		}
	}
}
