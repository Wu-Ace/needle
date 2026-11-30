using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class StatUpgradeSave
	{
		public const int LegacySlots = 6;

		public const int LegacyMachineMaximum = 3;

		public const int LayoutIndex = 16;

		public const int Layout = 1;

		public const int LevelBase = 17;

		public const int EchoBase = 113;

		public const int Length = 129;

		public const int OldHarvesterMaximum = 5;

		public const int OldToolMaximum = 5;

		public const int OldSiloMaximum = 3;

		internal const int Drone = 0;

		internal const int Arm = 1;

		internal const int RobotVacuum = 2;

		internal const int Clutcher = 3;

		internal const int Shovel = 4;

		internal const int Pitchfork = 5;

		internal const int Vacuum = 6;

		internal const int Bucket = 7;

		internal const int Wheelbarrow = 8;

		internal const int Detector = 9;

		internal const int Generator = 10;

		internal const int GroupCount = 11;

		internal static readonly int[][] GroupLines = new int[11][]
		{
			new int[3] { 2, 38, 39 },
			new int[3] { 3, 36, 37 },
			new int[3] { 14, 40, 41 },
			new int[3] { 17, 34, 35 },
			new int[2] { 4, 26 },
			new int[2] { 5, 27 },
			new int[2] { 6, 28 },
			new int[2] { 7, 29 },
			new int[2] { 8, 30 },
			new int[2] { 32, 33 },
			new int[2] { 12, 44 }
		};

		private static readonly HayTool[] GroupTool = new HayTool[11]
		{
			HayTool.Drone,
			HayTool.RobotArm,
			HayTool.RobotVacuum,
			HayTool.Clutcher,
			HayTool.Shovel,
			HayTool.Pitchfork,
			HayTool.Vacuum,
			HayTool.Bucket,
			HayTool.Wheelbarrow,
			HayTool.MetalDetector,
			HayTool.Generator
		};

		private static readonly int[] BatteryFromOld = new int[6] { 0, 0, 1, 2, 2, 3 };

		private static readonly int[] SingleLines = new int[9] { 13, 15, 31, 19, 21, 22, 23, 24, 25 };

		private static bool IsHarvesterGroup(int group)
		{
			return group <= 3;
		}

		public static bool InTail(int category)
		{
			if (StatUpgradeCatalog.InState(category))
			{
				return category != 20;
			}
			return false;
		}

		public static int[] Read(NeedleRunSaveData run)
		{
			int[] array = new int[59];
			if (run == null)
			{
				return array;
			}
			int[] machineUpgradeLevels = run.machineUpgradeLevels;
			array[20] = Clamp(20, Entry(machineUpgradeLevels, 0), "slot 0");
			int num = Entry(machineUpgradeLevels, 16);
			if (num > 1)
			{
				Debug.Log($"[StatUpgrades] Save layout {num} is newer than {1}; reading the lines this build knows.");
			}
			int[] array2;
			if (num <= 0)
			{
				for (int i = 0; i < 11; i++)
				{
					int old = OldField(run, i);
					array2 = GroupLines[i];
					foreach (int num2 in array2)
					{
						array[num2] = Clamp(num2, FromOld(i, num2, old), "migration");
					}
				}
				array2 = SingleLines;
				foreach (int num3 in array2)
				{
					array[num3] = Clamp(num3, OldSingle(run, num3), "migration");
				}
				return array;
			}
			for (int k = 0; k < 59; k++)
			{
				if (InTail(k))
				{
					array[k] = Clamp(k, Entry(machineUpgradeLevels, 17 + k), "tail");
				}
			}
			for (int l = 0; l < 11; l++)
			{
				int num4 = OldField(run, l);
				bool flag = machineUpgradeLevels != null && machineUpgradeLevels.Length > 113 + l;
				bool flag2 = true;
				array2 = GroupLines[l];
				foreach (int num5 in array2)
				{
					flag2 &= machineUpgradeLevels != null && machineUpgradeLevels.Length > 17 + num5;
				}
				if (!(flag ? (num4 <= machineUpgradeLevels[113 + l]) : flag2))
				{
					if (flag)
					{
						Debug.Log($"[StatUpgrades] An older build sold a {GroupTool[l]} upgrade (level {num4}); its lines rise to match.");
					}
					array2 = GroupLines[l];
					foreach (int num6 in array2)
					{
						array[num6] = Math.Max(array[num6], Clamp(num6, FromOld(l, num6, num4), "older build"));
					}
				}
			}
			array2 = SingleLines;
			foreach (int num7 in array2)
			{
				array[num7] = Math.Max(array[num7], Clamp(num7, OldSingle(run, num7), "old field"));
			}
			return array;
		}

		public static void Write(NeedleRunSaveData run, int[] levels, int[] retained)
		{
			if (run == null)
			{
				return;
			}
			int[] array = new int[Math.Max(129, (retained != null) ? retained.Length : 0)];
			if (retained != null)
			{
				for (int i = 0; i < retained.Length; i++)
				{
					array[i] = Math.Max(0, retained[i]);
				}
			}
			array[0] = Math.Min(Level(20), 3);
			for (int j = 1; j < 6; j++)
			{
				array[j] = Math.Min(Level(20 + j), 3);
			}
			array[16] = 1;
			for (int k = 0; k < 59; k++)
			{
				if (InTail(k))
				{
					array[17 + k] = Level(k);
				}
			}
			uint state = 0u;
			for (int l = 0; l < 11; l++)
			{
				int num = (array[113 + l] = Mirror(l, levels));
				switch (l)
				{
				case 0:
					run.droneUpgradeLevel = num;
					break;
				case 1:
					run.robotArmUpgradeLevel = num;
					break;
				case 2:
					run.robotVacuumUpgradeLevel = num;
					break;
				case 3:
					run.clutcherUpgradeLevel = num;
					break;
				default:
					state = CrewToolUpgradeBalance.WithLevel(state, GroupTool[l], num);
					break;
				}
			}
			state = CrewToolUpgradeBalance.WithLevel(state, HayTool.Magnet, Math.Min(Level(31), 5));
			state = CrewToolUpgradeBalance.WithLevel(state, HayTool.Shredder, Math.Min(Level(13), 5));
			state = CrewToolUpgradeBalance.WithLevel(state, HayTool.BalePress, Math.Min(Level(15), 5));
			run.crewToolUpgrades = state;
			run.siloUpgradeLevel = Math.Min(Level(19), 3);
			run.machineUpgradeLevels = array;
			int Level(int category)
			{
				if (levels == null || category >= levels.Length)
				{
					return 0;
				}
				return StatUpgradeCatalog.ClampLevel(category, levels[category]);
			}
		}

		internal static int OldField(NeedleRunSaveData run, int group)
		{
			return group switch
			{
				0 => Math.Clamp(run.droneUpgradeLevel, 1, 5), 
				1 => Math.Clamp(run.robotArmUpgradeLevel, 1, 5), 
				2 => Math.Clamp(run.robotVacuumUpgradeLevel, 1, 5), 
				3 => Math.Clamp(run.clutcherUpgradeLevel, 1, 5), 
				_ => CrewToolUpgradeBalance.Level(run.crewToolUpgrades, GroupTool[group]), 
			};
		}

		private static int OldSingle(NeedleRunSaveData run, int category)
		{
			return category switch
			{
				13 => CrewToolUpgradeBalance.Level(run.crewToolUpgrades, HayTool.Shredder), 
				15 => CrewToolUpgradeBalance.Level(run.crewToolUpgrades, HayTool.BalePress), 
				31 => CrewToolUpgradeBalance.Level(run.crewToolUpgrades, HayTool.Magnet), 
				19 => Math.Clamp(run.siloUpgradeLevel, 0, 3), 
				_ => Math.Clamp(Entry(run.machineUpgradeLevels, category - 20), 0, 3), 
			};
		}

		internal static int FromOld(int group, int category, int old)
		{
			if (IsHarvesterGroup(group))
			{
				return Math.Max(0, old - 1);
			}
			old = Math.Clamp(old, 0, 5);
			switch (category)
			{
			case 26:
			case 27:
				return Math.Min(old, StatUpgradeCatalog.Maximum(category));
			case 33:
				return BatteryFromOld[old];
			default:
				return old;
			}
		}

		internal static int Mirror(int group, int[] levels)
		{
			int num = 0;
			int[] array = GroupLines[group];
			foreach (int num2 in array)
			{
				num = Math.Max(num, (num2 == 33) ? OldFromBattery(Level(num2)) : Level(num2));
			}
			if (!IsHarvesterGroup(group))
			{
				return Math.Min(5, num);
			}
			return Math.Min(5, 1 + num);
			int Level(int category)
			{
				if (levels == null || category >= levels.Length)
				{
					return 0;
				}
				return StatUpgradeCatalog.ClampLevel(category, levels[category]);
			}
		}

		private static int OldFromBattery(int battery)
		{
			for (int i = 0; i < BatteryFromOld.Length; i++)
			{
				if (BatteryFromOld[i] >= battery)
				{
					return i;
				}
			}
			return 5;
		}

		private static int Entry(int[] saved, int index)
		{
			if (saved == null || index < 0 || index >= saved.Length)
			{
				return 0;
			}
			return saved[index];
		}

		private static int Clamp(int category, int value, string source)
		{
			int num = StatUpgradeCatalog.ClampLevel(category, value);
			if (num != value)
			{
				Debug.Log($"[StatUpgrades] {StatUpgradeCatalog.Name(category)} level {value} from the {source} clamped to {num}.");
			}
			return num;
		}
	}
}
