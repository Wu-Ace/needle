using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class HayGloveUpgradeBalance
	{
		public const int MaxLevel = 5;

		private static readonly int[] PiecesPerGrab = new int[6] { 1, 5, 10, 18, 28, 40 };

		private static readonly int[] UpgradePrices = new int[5] { 20, 200, 700, 2000, 5000 };

		private static readonly float[] PatchRadii = new float[6] { 0.03f, 0.16f, 0.22f, 0.29f, 0.36f, 0.44f };

		private static readonly Color32[] TierColors = new Color32[5]
		{
			new Color32(232, 125, 34, byte.MaxValue),
			new Color32(211, 101, 28, byte.MaxValue),
			new Color32(181, 83, 29, byte.MaxValue),
			new Color32(147, 72, 32, byte.MaxValue),
			new Color32(111, 55, 30, byte.MaxValue)
		};

		private static readonly int[] HandCapacity = new int[6] { 1, 30, 60, 110, 170, 240 };

		public static int NormalizeLevel(int level)
		{
			return Mathf.Clamp(level, 0, 5);
		}

		public static int GetPiecesPerGrab(int level)
		{
			if (level > 0)
			{
				return Mathf.Max(1, Mathf.RoundToInt((float)PiecesPerGrab[NormalizeLevel(level)] * FullGameEconomy.ToolEfficiency()));
			}
			return PiecesPerGrab[0];
		}

		public static int GetHandCapacity(int level)
		{
			if (level > 0)
			{
				return Mathf.Max(GetPiecesPerGrab(level), Mathf.RoundToInt((float)HandCapacity[NormalizeLevel(level)] * FullGameEconomy.ToolEfficiency()));
			}
			return 1;
		}

		public static float GetPatchRadius(int level)
		{
			return PatchRadii[NormalizeLevel(level)];
		}

		public static bool TryGetOwnedTierColor(int level, out Color32 color)
		{
			level = NormalizeLevel(level);
			if (level <= 0)
			{
				color = default;
				return false;
			}
			color = TierColors[level - 1];
			return true;
		}

		public static Color32 GetStorePreviewColor(int currentLevel)
		{
			int num = Mathf.Clamp(NormalizeLevel(currentLevel) + 1, 1, 5);
			return TierColors[num - 1];
		}

		public static bool TryGetNextPrice(int currentLevel, out int price)
		{
			currentLevel = NormalizeLevel(currentLevel);
			if (currentLevel >= 5)
			{
				price = 0;
				return false;
			}
			price = WorkTimeEconomy.RoundPurchasePrice(UpgradePrices[currentLevel]);
			return true;
		}

		public static bool TryGetNextPrice(int currentLevel, int targetPlayerCount, out int price)
		{
			if (!TryGetNextPrice(currentLevel, out price))
			{
				return false;
			}
			if (FullGameEconomy.Active)
			{
				price = FullGameEconomy.GlovePrice(NormalizeLevel(currentLevel), FullGameEconomy.CrewFactor);
				return true;
			}
			if (NormalizeLevel(currentLevel) == 0)
			{
				int num = NeedleHaystackPlayerScale.Normalize(targetPlayerCount);
				price = WorkTimeEconomy.RoundPurchasePrice((num == 1) ? 20 : ((num == 2) ? 30 : ((num <= 4) ? 50 : 70)));
			}
			else
			{
				price = NeedleHaystackPlayerScale.ScaleCrewUpgradePrice(UpgradePrices[NormalizeLevel(currentLevel)], targetPlayerCount);
			}
			return true;
		}
	}
}
