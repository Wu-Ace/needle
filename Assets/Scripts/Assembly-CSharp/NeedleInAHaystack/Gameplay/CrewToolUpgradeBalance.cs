using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class CrewToolUpgradeBalance
	{
		public const int MaxLevel = 5;

		public static readonly HayTool[] Tools = new HayTool[10]
		{
			HayTool.Shovel,
			HayTool.Pitchfork,
			HayTool.Vacuum,
			HayTool.Magnet,
			HayTool.MetalDetector,
			HayTool.Bucket,
			HayTool.Wheelbarrow,
			HayTool.Generator,
			HayTool.Shredder,
			HayTool.BalePress
		};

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

		public static bool PurchasesEnabled => false;

		public static bool Supports(HayTool tool)
		{
			return Array.IndexOf(Tools, tool) >= 0;
		}

		public static HayTool TerminalTool(int category)
		{
			return category switch
			{
				4 => HayTool.Shovel, 
				5 => HayTool.Pitchfork, 
				6 => HayTool.Vacuum, 
				7 => HayTool.Bucket, 
				8 => HayTool.Wheelbarrow, 
				12 => HayTool.Generator, 
				13 => HayTool.Shredder, 
				15 => HayTool.BalePress, 
				_ => HayTool.None, 
			};
		}

		public static int Capacity(HayTool tool, int level)
		{
			int num = ((tool == HayTool.Bucket) ? 3000 : HaystackBalance.GetTool(tool).UnitsPerAction);
			float num2 = Mathf.Clamp(level, 0, 5) switch
			{
				0 => 0.25f, 
				1 => 0.4f, 
				2 => 0.6f, 
				3 => 0.85f, 
				4 => 2.5f, 
				_ => 3f, 
			};
			if (FullGameEconomy.Active)
			{
				switch (tool)
				{
				case HayTool.Vacuum:
					return Mathf.Min(65535, Mathf.RoundToInt((float)FullGameEconomy.VacuumCanister(level) * FullGameEconomy.HandToolCarryOver(HayTool.Vacuum)));
				case HayTool.Wheelbarrow:
				case HayTool.Bucket:
					if (level >= 4)
					{
						num2 = FullGameEconomy.UpperToolCapacity(level);
					}
					break;
				}
				if (tool == HayTool.Shovel || tool == HayTool.Pitchfork)
				{
					num2 = FullGameEconomy.HandToolCapacity(level) * FullGameEconomy.ToolEfficiency() * (float)FullGameEconomy.HandToolFactoryMultiplier() * FullGameEconomy.HandToolCarryOver(tool);
				}
			}
			if (tool == HayTool.Magnet || tool == HayTool.MetalDetector)
			{
				num2 = Mathf.Clamp(level, 0, 5) switch
				{
					0 => 1f, 
					1 => 1.35f, 
					2 => 1.7f, 
					3 => 2.1f, 
					4 => 2.5f, 
					_ => 3f, 
				};
			}
			return Mathf.Clamp(Mathf.RoundToInt((float)num * num2), 0, 65535);
		}

		public static uint Normalize(uint state)
		{
			uint num = 0u;
			for (int i = 0; i < Tools.Length; i++)
			{
				num |= Math.Min((state >> i * 3) & 7, 5u) << i * 3;
			}
			return num;
		}

		public static int Level(uint state, HayTool tool)
		{
			int num = Array.IndexOf(Tools, tool);
			if (num >= 0)
			{
				return (int)Math.Min((state >> num * 3) & 7, 5u);
			}
			return 0;
		}

		public static uint WithLevel(uint state, HayTool tool, int level)
		{
			int num = Array.IndexOf(Tools, tool);
			if (num < 0)
			{
				return Normalize(state);
			}
			int num2 = num * 3;
			return Normalize((state & (uint)(~(7 << num2))) | (uint)(Math.Clamp(level, 0, 5) << num2));
		}

		public static int Price(HayTool tool, int level, int players)
		{
			int num = (NeedleMapPolicy.FullGameOptions ? 5 : (tool switch
			{
				HayTool.BalePress => 0, 
				HayTool.Shredder => 2, 
				_ => 3, 
			}));
			if (!Supports(tool) || level >= num)
			{
				return 0;
			}
			int num2 = Math.Clamp(level, 0, 4);
			if (FullGameEconomy.Active && FullGameEconomy.TryGetToolUpgradeTable(tool, level, out var smallCredits, out var sizeScaled))
			{
				return FullGameEconomy.Price(smallCredits, players, FullGameEconomy.SharedCrewMultiplier(FullGameEconomy.CrewFactor), sizeScaled);
			}
			return NeedleHaystackPlayerScale.ScaleCrewUpgradePrice(tool switch
			{
				HayTool.Shredder => num2 switch
				{
					0 => 1000, 
					1 => 2000, 
					2 => 6000, 
					3 => 15000, 
					_ => 35000, 
				}, 
				HayTool.BalePress => num2 switch
				{
					0 => 2000, 
					1 => 5000, 
					2 => 12000, 
					3 => 25000, 
					_ => 50000, 
				}, 
				HayTool.Shovel => num2 switch
				{
					0 => 800, 
					1 => 2000, 
					2 => 4000, 
					3 => 14000, 
					_ => 22000, 
				}, 
				HayTool.Pitchfork => num2 switch
				{
					0 => 4000, 
					1 => 8000, 
					2 => 16000, 
					3 => 120000, 
					_ => 200000, 
				}, 
				HayTool.Vacuum => num2 switch
				{
					0 => 20000, 
					1 => 40000, 
					2 => 75000, 
					3 => 700000, 
					_ => 1000000, 
				}, 
				HayTool.Magnet => num2 switch
				{
					0 => 40000, 
					1 => 100000, 
					2 => 200000, 
					3 => 350000, 
					_ => 550000, 
				}, 
				HayTool.MetalDetector => num2 switch
				{
					0 => 60000, 
					1 => 150000, 
					2 => 300000, 
					3 => 500000, 
					_ => 800000, 
				}, 
				HayTool.Generator => num2 switch
				{
					0 => 2000, 
					1 => 6000, 
					2 => 15000, 
					3 => 30000, 
					_ => 60000, 
				}, 
				HayTool.Bucket => num2 switch
				{
					0 => 300, 
					1 => 1200, 
					2 => 4000, 
					3 => 40000, 
					_ => 80000, 
				}, 
				_ => num2 switch
				{
					0 => 1500, 
					1 => 6000, 
					2 => 12000, 
					3 => 120000, 
					_ => 240000, 
				}, 
			} * 2, players);
		}

		public static float Speed(int level)
		{
			return 1f + 0.12f * (float)Mathf.Clamp(level, 0, 5);
		}

		public static float DigSpeed(int level)
		{
			return 1f + 0.2f * (float)Mathf.Clamp(level, 0, StatUpgradeCatalog.Maximum(26));
		}

		public static int BatteryDrain(int level)
		{
			return 4 - Mathf.Clamp(level, 0, StatUpgradeCatalog.Maximum(33));
		}

		public static float Footprint(int level)
		{
			return Mathf.Pow((float)Capacity(HayTool.Shovel, level) / (float)Capacity(HayTool.Shovel, 0), 1f / 3f);
		}

		public static float VacuumRate(int level)
		{
			if (FullGameEconomy.Active)
			{
				return FullGameEconomy.VacuumRate(level) * FullGameEconomy.ToolEfficiency() * FullGameEconomy.HandToolCarryOver(HayTool.Vacuum);
			}
			return Mathf.Clamp(level, 0, 5) switch
			{
				0 => 0.15f, 
				1 => 0.26f, 
				2 => 0.41f, 
				3 => 0.64f, 
				4 => 1.05f, 
				_ => 1.125f, 
			} * AutomationProgressionBalance.VacuumMultiplier(FullGameFeatures.Enabled) * AutomationProgressionBalance.VacuumTierMultiplier(level, FullGameFeatures.Enabled);
		}

		public static float VacuumRadiusScale(int level)
		{
			if (!FullGameEconomy.Active)
			{
				return AutomationProgressionBalance.VacuumTierMultiplier(level, FullGameFeatures.Enabled);
			}
			return FullGameEconomy.VacuumRadius(level);
		}

		public static float Range(int level)
		{
			return 1f + 0.09f * (float)Mathf.Clamp(level, 0, 5);
		}

		public static float BucketWeight(int level)
		{
			return 1f - 0.06f * (float)Mathf.Clamp(level, 0, 5);
		}

		public static float WheelbarrowWeight(int level)
		{
			return 0.2f - 0.018f * (float)Mathf.Clamp(level, 0, 5);
		}

		public static int DetectorDrain(int level)
		{
			switch (Mathf.Clamp(level, 0, 5))
			{
			case 0:
			case 1:
				return 4;
			case 2:
				return 3;
			case 3:
			case 4:
				return 2;
			default:
				return 1;
			}
		}

		public static float BucketScoop(int level)
		{
			return 1f + 0.12f * (float)Mathf.Clamp(level, 0, 5);
		}

		public static float CargoWeight(SearchPileMode mode, HayTool tool, int count, int level)
		{
			return BackpackUpgradeBalance.ContentsWeight(mode, count) * ((tool == HayTool.Bucket) ? BucketWeight(level) : 1f);
		}

		public static string Effect(HayTool tool, int level)
		{
			switch (tool)
			{
			case HayTool.Pitchfork:
			case HayTool.Shovel:
				return GameLocalization.Format("Work speed: {0:0.##}x · Scoop size: {1:0.##}x", Speed(level), Footprint(level));
			case HayTool.Vacuum:
				return GameLocalization.Format("Collection speed: {0:0.##}x", VacuumRate(level));
			case HayTool.Magnet:
				return GameLocalization.Format("Pull strength and range: {0:0.##}x", Range(level));
			case HayTool.MetalDetector:
				return GameLocalization.Format("Range: {0:0.##}x · Battery life: {1:0.##}x", Range(level), 4f / (float)DetectorDrain(level));
			case HayTool.Bucket:
				return GameLocalization.Format("Scoop range: {0:0.##}x · Carry weight: {1:0}%", BucketScoop(level), BucketWeight(level) * 100f);
			default:
				return GameLocalization.Format("Scoop range: {0:0.##}x · Pushing effort: {1:0}%", BucketScoop(level), WheelbarrowWeight(level) / 0.2f * 100f);
			}
		}
	}
}
