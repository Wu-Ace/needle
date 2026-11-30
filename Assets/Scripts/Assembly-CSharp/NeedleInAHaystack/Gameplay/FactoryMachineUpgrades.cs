using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class FactoryMachineUpgrades
	{
		public const int FirstCategory = 20;

		public const int LootLocker = 20;

		public const int Composter = 21;

		public const int HayMixer = 22;

		public const int HayMolder = 23;

		public const int OilPump = 24;

		public const int Sprinkler = 25;

		public const int Count = 6;

		public const int LastCategory = 25;

		public const int SavedSlotMaximum = 3;

		public const int MaximumSlots = 16;

		public const int LootSlotStep = 50;

		public const int ValueStepPercent = 10;

		public const int BoostStepPercent = 5;

		public const float RadiusStep = 2f;

		private static readonly HayTool[] Machines = new HayTool[6]
		{
			HayTool.LootLocker,
			HayTool.Composter,
			HayTool.HayMixer,
			HayTool.HayMolder,
			HayTool.OilPump,
			HayTool.Sprinkler
		};

		public static bool Contains(int category)
		{
			if (category >= 20)
			{
				return category <= 25;
			}
			return false;
		}

		public static int Slot(int category)
		{
			return category - 20;
		}

		public static HayTool Machine(int category)
		{
			if (!Contains(category))
			{
				return HayTool.None;
			}
			return Machines[Slot(category)];
		}

		public static int CategoryOf(HayTool machine)
		{
			int num = Array.IndexOf(Machines, machine);
			if (num >= 0)
			{
				return 20 + num;
			}
			return -1;
		}

		public static int MaxLevel(int category)
		{
			if (!Contains(category))
			{
				return 0;
			}
			return StatUpgradeCatalog.Maximum(category);
		}

		private static int ClampLevel(int category, int level)
		{
			return Mathf.Clamp(level, 0, MaxLevel(category));
		}

		public static int Price(int category, int level, int players)
		{
			if (Contains(category) && level >= 0 && level < MaxLevel(category))
			{
				return StatUpgradeCatalog.Price(category, level);
			}
			return 0;
		}

		public static int LootSlotCapacity(int level)
		{
			return 100 + 50 * ClampLevel(20, level);
		}

		public static int CompostBonusPercent(int composter)
		{
			return 50 + 10 * ClampLevel(21, composter);
		}

		public static int PasteBonusPercent(int mixer)
		{
			return 50 + 10 * ClampLevel(22, mixer);
		}

		public static int HeavyBonusPercent(int mixer, int molder)
		{
			return 125 + 10 * (ClampLevel(22, mixer) + ClampLevel(23, molder));
		}

		public static double SaleMultiplier(int bonusPercent)
		{
			return 1.0 + (double)Math.Max(0, bonusPercent) / 100.0;
		}

		public static int SprinklerBoostPercent(int oilPump)
		{
			return 25 + 5 * ClampLevel(24, oilPump);
		}

		public static float SprinklerBoost(int oilPump)
		{
			return 1f + (float)SprinklerBoostPercent(oilPump) / 100f;
		}

		public static float SprinklerRadius(int sprinkler)
		{
			return 11f + 2f * (float)ClampLevel(25, sprinkler);
		}

		public static int[] NormalizeSaved(int[] saved)
		{
			int[] array = new int[Math.Max(6, (saved != null) ? saved.Length : 0)];
			for (int i = 0; i < array.Length; i++)
			{
				int num = ((saved != null && i < saved.Length) ? saved[i] : 0);
				array[i] = ((i < 6) ? Mathf.Clamp(num, 0, 3) : Math.Max(0, num));
			}
			return array;
		}
	}
}
