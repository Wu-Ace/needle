using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class BackpackUpgradeBalance
	{
		public const int MaxLevel = 5;

		public static int PurchasableMaxLevel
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

		public static float Capacity(int level)
		{
			return Mathf.Clamp(level, 0, 5) switch
			{
				1 => 35f, 
				2 => 55f, 
				3 => 80f, 
				4 => 110f, 
				5 => 150f, 
				_ => 20f, 
			};
		}

		public static bool TryGetNextPrice(int level, int players, out int price)
		{
			int num = ((level < PurchasableMaxLevel) ? NeedleHaystackPlayerScale.ScaleCrewUpgradePrice(Mathf.Clamp(level, 0, 5) switch
			{
				0 => 500, 
				1 => 5000, 
				2 => 20000, 
				3 => 50000, 
				_ => 120000, 
			}, players) : 0);
			price = num;
			return price > 0;
		}

		public static float PieceWeight(SearchPileMode mode)
		{
			return mode switch
			{
				SearchPileMode.GooseInDucks => 0.35f, 
				SearchPileMode.HayInNeedles => 0.01f, 
				SearchPileMode.SugarInSalt => 0.0015f, 
				_ => 0.001f, 
			};
		}

		public static float ContentsWeight(SearchPileMode mode, int count)
		{
			return (float)Mathf.Max(0, count) * PieceWeight(mode);
		}

		public static float MovementMultiplier(float weight, int level)
		{
			return MovementMultiplierAt(weight, Capacity(level));
		}

		public static float MovementMultiplierAt(float weight, float capacity)
		{
			float t = Mathf.Clamp01((Mathf.Max(0f, weight) / Mathf.Max(0.01f, capacity) - 1f) / 2f);
			return Mathf.Lerp(1f, 0.45f, Mathf.SmoothStep(0f, 1f, t));
		}
	}
}
