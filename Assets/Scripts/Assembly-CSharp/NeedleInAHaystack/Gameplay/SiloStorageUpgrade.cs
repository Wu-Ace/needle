using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class SiloStorageUpgrade
	{
		public const int MaxLevel = 6;

		public const int Category = 19;

		public static readonly int[] ReleaseOptions = new int[5] { 1500, 5000, 15000, 30000, 0 };

		public static int Capacity(int level)
		{
			return 60000 + 30000 * Mathf.Clamp(level, 0, 6);
		}

		public static int Price(int level, int players)
		{
			if (level < 6)
			{
				return StatUpgradeCatalog.Price(19, level);
			}
			return 0;
		}

		public static bool IsReleaseOption(int amount)
		{
			return Array.IndexOf(ReleaseOptions, amount) >= 0;
		}

		public static bool IsReleaseRequest(int amount)
		{
			if (amount >= 0)
			{
				return amount <= Capacity(6);
			}
			return false;
		}

		public static int ReleaseAmount(int requested, int stored)
		{
			return Mathf.Max(0, (requested <= 0) ? stored : Mathf.Min(requested, stored));
		}
	}
}
