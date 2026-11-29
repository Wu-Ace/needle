using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class FullGameEconomy
	{
		public enum ShopCrewClass
		{
			None = 0,
			Tool = 1,
			Machine = 2
		}

		public const double WindowSeconds = 1800.0;

		public const double HandToolBonusPerMachine = 0.02;

		public const double HandToolBonusMaximum = 1.0;

		private static readonly HayTool[] Harvesters = new HayTool[5]
		{
			HayTool.Clutcher,
			HayTool.RobotArm,
			HayTool.Drone,
			HayTool.RobotVacuum,
			HayTool.Crane
		};

		public static Func<HayTool, int> OwnedCount;

		public static Func<bool> IsFreePlay;

		public const double ExtraHandToolCopyShare = 0.4;

		public static Func<HayTool, int> CrewUpgradeLevel;

		public static Func<int> GloveLevel;

		public static Func<int> BackpackLevel;

		public const float PitchforkLoadPerShovelLevel = 0.06f;

		public const float VacuumPerPitchforkLevel = 0.05f;

		public const float GripPerBackpackLevel = 0.05f;

		public const float GripPerGloveLevel = 0.04f;

		public const int GripFirstGloveLevel = 3;

		public const int MachineGateCount = 1;

		public const double QuotaEarningsShare = 0.1;

		public const int GnomeFavourPercentPerDay = 3;

		public const int GnomeFavourMaximumDays = 10;

		public const int PitchforkBaseCapacity = 4375;

		public const float DroneSpeedMultiplier = 2f;

		public const int RareTierMachineCount = 5;

		public static bool Active => FullGameFeatures.Enabled;

		public static float CrewFactor { get; private set; } = 1f;

		public static bool FreePlay => IsFreePlay?.Invoke() ?? false;

		internal static void SetCrewFactor(float value)
		{
			CrewFactor = Quantize(value);
		}

		internal static float Quantize(float value)
		{
			return Mathf.Clamp(Mathf.Round((float.IsFinite(value) ? value : 1f) * 10f) / 10f, 1f, 6f);
		}

		public static double SharedCrewMultiplier(float crew)
		{
			return Math.Max(1f, crew) * ToolEfficiency(crew);
		}

		public static double ToolCrewMultiplier(float crew)
		{
			return Math.Pow(Math.Max(1f, crew), 0.6);
		}

		public static double MachineCrewMultiplier(float crew)
		{
			return Math.Pow(Math.Max(1f, crew), 0.8);
		}

		public static float ToolEfficiency(float crew)
		{
			return 1f / (1f + 0.15f * (Math.Max(1f, crew) - 1f));
		}

		public static float ToolEfficiency()
		{
			if (!Active)
			{
				return 1f;
			}
			return ToolEfficiency(CrewFactor);
		}

		public static double SizeMultiplier(int size)
		{
			return 1.0;
		}

		public static int Price(double smallCredits, int size, double crew, bool sizeScaled = true)
		{
			return WorkTimeEconomy.RoundPurchasePrice(smallCredits * (sizeScaled ? SizeMultiplier(size) : 1.0) * crew);
		}

		public static ShopCrewClass CrewClass(HayTool tool)
		{
			switch (tool)
			{
			case HayTool.Drone:
			case HayTool.RobotArm:
			case HayTool.RobotVacuum:
			case HayTool.Clutcher:
			case HayTool.Crane:
				return ShopCrewClass.Machine;
			case HayTool.Pitchfork:
			case HayTool.Blower:
			case HayTool.Wheelbarrow:
			case HayTool.MetalDetector:
			case HayTool.Shovel:
			case HayTool.Vacuum:
			case HayTool.Bucket:
			case HayTool.Magnet:
			case HayTool.Bomb:
			case HayTool.Dynamite:
			case HayTool.BalePress:
			case HayTool.Bazooka:
			case HayTool.Cannon:
			case HayTool.Cannonball:
			case HayTool.Fan:
			case HayTool.Laser:
			case HayTool.Jetpack:
			case HayTool.HayPackager:
				return ShopCrewClass.Tool;
			default:
				return ShopCrewClass.None;
			}
		}

		public static double CrewMultiplier(HayTool tool, float crew)
		{
			return CrewClass(tool) switch
			{
				ShopCrewClass.Machine => MachineCrewMultiplier(crew), 
				ShopCrewClass.Tool => ToolCrewMultiplier(crew), 
				_ => 1.0, 
			};
		}

		public static bool TryGetShopTablePrice(HayTool tool, out double smallCredits, out bool sizeScaled)
		{
			sizeScaled = true;
			smallCredits = tool switch
			{
				HayTool.Shovel => 500, 
				HayTool.Pitchfork => 30000, 
				HayTool.Dynamite => 120000, 
				HayTool.Phone => 3000, 
				HayTool.Bomb => 300000, 
				HayTool.Vacuum => 200000, 
				HayTool.Laser => 800000, 
				HayTool.BalePress => 272000, 
				HayTool.HayPackager => 656000, 
				HayTool.Clutcher => 75000, 
				HayTool.RobotArm => 180000, 
				HayTool.RobotVacuum => 550000, 
				HayTool.Drone => 700000, 
				HayTool.Crane => 300000, 
				_ => 0, 
			};
			if (tool == HayTool.Shovel || tool == HayTool.Pitchfork || tool == HayTool.Phone)
			{
				sizeScaled = false;
			}
			return smallCredits > 0.0;
		}

		public static double HandToolFactoryMultiplier()
		{
			if (OwnedCount == null)
			{
				return 1.0;
			}
			int num = 0;
			HayTool[] harvesters = Harvesters;
			foreach (HayTool arg in harvesters)
			{
				num += Math.Max(0, OwnedCount(arg));
			}
			return 1.0 + Math.Min(1.0, 0.02 * (double)num);
		}

		public static double EscalationRate(HayTool tool, bool freePlay)
		{
			if (AutomationBalance.IsHarvester(tool))
			{
				if (!freePlay)
				{
					if (tool != HayTool.Drone)
					{
						return 1.2;
					}
					return 1.22;
				}
				return 1.04;
			}
			return 1.0;
		}

		public static double Escalation(HayTool tool, int owned, bool freePlay)
		{
			return Math.Pow(EscalationRate(tool, freePlay), Math.Clamp(owned, 0, 500));
		}

		public static double RecycleEscalation(HayTool tool, int owned, bool freePlay)
		{
			if (AutomationBalance.IsHarvester(tool))
			{
				return Math.Pow(freePlay ? 1.04 : ((tool == HayTool.Drone) ? 1.08 : 1.07), Math.Clamp(owned, 0, 500));
			}
			return 1.0;
		}

		public static int Owned(HayTool tool)
		{
			if (!AutomationBalance.IsHarvester(tool) || OwnedCount == null)
			{
				return 0;
			}
			return Math.Max(0, OwnedCount(tool));
		}

		public static bool HasCopyDiscount(HayTool tool)
		{
			if (tool != HayTool.Shovel && tool != HayTool.Pitchfork)
			{
				return tool == HayTool.Vacuum;
			}
			return true;
		}

		public static int CopiesForPrice(HayTool tool)
		{
			if ((!AutomationBalance.IsHarvester(tool) && !HasCopyDiscount(tool)) || OwnedCount == null)
			{
				return 0;
			}
			return Math.Max(0, OwnedCount(tool));
		}

		public static double CopyFactor(HayTool tool, int owned)
		{
			if (!HasCopyDiscount(tool) || owned <= 0)
			{
				return 1.0;
			}
			return 0.4;
		}

		private static int LevelOf(HayTool tool)
		{
			if (CrewUpgradeLevel == null)
			{
				return 0;
			}
			return Math.Clamp(CrewUpgradeLevel(tool), 0, 5);
		}

		public static float GripBonus(int gloveLevel, int backpackLevel)
		{
			return 0.05f * (float)Math.Clamp(backpackLevel, 0, 5) + 0.04f * (float)Math.Max(0, Math.Min(gloveLevel, 5) - 2);
		}

		public static float GripBonus()
		{
			return GripBonus(GloveLevel?.Invoke() ?? 0, BackpackLevel?.Invoke() ?? 0);
		}

		public static float HandToolCarryOver(HayTool tool)
		{
			if (!Active)
			{
				return 1f;
			}
			return 1f + tool switch
			{
				HayTool.Pitchfork => 0.06f * (float)LevelOf(HayTool.Shovel) + GripBonus(), 
				HayTool.Shovel => GripBonus(), 
				HayTool.Vacuum => 0.05f * (float)LevelOf(HayTool.Pitchfork), 
				_ => 0f, 
			};
		}

		public static bool TryGetToolUpgradeTable(HayTool tool, int level, out double smallCredits, out bool sizeScaled)
		{
			int num = Math.Clamp(level, 0, 4);
			sizeScaled = true;
			smallCredits = 0.0;
			switch (tool)
			{
			case HayTool.Shovel:
				smallCredits = num switch
				{
					0 => 1500, 
					1 => 3500, 
					2 => 6000, 
					3 => 10000, 
					_ => 15000, 
				};
				sizeScaled = false;
				break;
			case HayTool.Bucket:
				smallCredits = num switch
				{
					0 => 600, 
					1 => 2500, 
					2 => 8000, 
					3 => 200000, 
					_ => 400000, 
				};
				sizeScaled = num >= 3;
				break;
			case HayTool.Wheelbarrow:
				smallCredits = num switch
				{
					0 => 3000, 
					1 => 12000, 
					2 => 24000, 
					3 => 300000, 
					_ => 600000, 
				};
				sizeScaled = num >= 3;
				break;
			case HayTool.Pitchfork:
				smallCredits = 1.6 * (double)(num switch
				{
					0 => 28000, 
					1 => 45000, 
					2 => 65000, 
					3 => 100000, 
					_ => 150000, 
				});
				sizeScaled = false;
				break;
			case HayTool.Vacuum:
				smallCredits = 1.6 * (double)(num switch
				{
					0 => 100000, 
					1 => 140000, 
					2 => 200000, 
					3 => 280000, 
					_ => 400000, 
				});
				sizeScaled = false;
				break;
			case HayTool.Shredder:
				smallCredits = ShredderPayoutPrice(num);
				break;
			}
			return smallCredits > 0.0;
		}

		public static double ShredderPayoutPrice(int tier)
		{
			return 1.6 * (double)(Math.Clamp(tier, 0, 4) switch
			{
				0 => 28000, 
				1 => 85000, 
				2 => 210000, 
				3 => 480000, 
				_ => 1040000, 
			});
		}

		public static double MachineUpgradePrice(HayTool tool, int currentLevel)
		{
			int num = Math.Clamp(currentLevel, 1, 4) - 1;
			return 2.4000000000000004 * (double)(tool switch
			{
				HayTool.Clutcher => num switch
				{
					0 => 350000, 
					1 => 860000, 
					2 => 2070000, 
					_ => 5180000, 
				}, 
				HayTool.RobotArm => num switch
				{
					0 => 360000, 
					1 => 960000, 
					2 => 2400000, 
					_ => 5400000, 
				}, 
				HayTool.RobotVacuum => num switch
				{
					0 => 550000, 
					1 => 1300000, 
					2 => 3300000, 
					_ => 7700000, 
				}, 
				_ => num switch
				{
					0 => 650000, 
					1 => 1600000, 
					2 => 3600000, 
					_ => 8000000, 
				}, 
			});
		}

		public static int GlovePrice(int level, float crew)
		{
			int[] array = new int[5] { 20, 200, 1000, 6000, 20000 };
			int num = Math.Clamp(level, 0, array.Length - 1);
			return WorkTimeEconomy.RoundPurchasePrice((double)array[num] * SharedCrewMultiplier(crew));
		}

		public static double MovementPrice(int level)
		{
			return Math.Clamp(level, 0, 4) switch
			{
				0 => 1000, 
				1 => 4000, 
				2 => 15000, 
				3 => 40000, 
				_ => 100000, 
			};
		}

		public static bool TryGetToolGate(HayTool tool, out HayTool requiredUpgrade, out int requiredLevel)
		{
			(requiredUpgrade, requiredLevel) = tool switch
			{
				HayTool.Pitchfork => (HayTool.Shovel, 2), 
				HayTool.Vacuum => (HayTool.Pitchfork, 2), 
				_ => (HayTool.None, 0), 
			};
			if (Active)
			{
				return requiredUpgrade != HayTool.None;
			}
			return false;
		}

		public static HayTool MachineCountGate(HayTool tool)
		{
			return tool switch
			{
				HayTool.Drone => HayTool.RobotArm, 
				HayTool.RobotVacuum => HayTool.Clutcher, 
				_ => HayTool.None, 
			};
		}

		public static int GnomeFavourPercent(int paidStreak)
		{
			return 3 * Math.Clamp(paidStreak, 0, 10);
		}

		public static int QuotaTarget(int day, float crew, long previousDayEarnings)
		{
			long val = (long)Math.Round((double)((day <= 1) ? 600 : ((day == 2) ? 1200 : 2400)) * (double)Math.Max(1f, crew), MidpointRounding.AwayFromZero);
			long val2 = (long)Math.Round((double)Math.Max(0L, previousDayEarnings) * 0.1, MidpointRounding.AwayFromZero);
			return WorkTimeEconomy.RoundToWholeDollars(Math.Clamp(Math.Max(val, val2), 1L, 1000000L));
		}

		public static float UpperToolCapacity(int level)
		{
			if (level < 5)
			{
				return 1.1f;
			}
			return 1.4f;
		}

		public static int VacuumCanister(int level)
		{
			return Math.Clamp(level, 0, 5) switch
			{
				0 => 12000, 
				1 => 13600, 
				2 => 15200, 
				3 => 16800, 
				4 => 18400, 
				_ => 20000, 
			};
		}

		public static float VacuumRate(int level)
		{
			return Math.Clamp(level, 0, 5) switch
			{
				0 => 0.1f, 
				1 => 0.115f, 
				2 => 0.13f, 
				3 => 0.145f, 
				4 => 0.16f, 
				_ => 0.175f, 
			};
		}

		public static float VacuumRadius(int level)
		{
			return 0.78f + 0.03f * (float)Math.Clamp(level, 0, 5);
		}

		public static float HandToolCapacity(int level)
		{
			return Math.Clamp(level, 0, 5) switch
			{
				0 => 0.25f, 
				1 => 0.31f, 
				2 => 0.39f, 
				3 => 0.49f, 
				4 => 0.61f, 
				_ => 0.76f, 
			};
		}

		public static int MachineCapacityMultiplier(HayTool tool)
		{
			return tool switch
			{
				HayTool.Clutcher => 2, 
				HayTool.RobotArm => 3, 
				HayTool.Drone => 4, 
				HayTool.RobotVacuum => 4, 
				_ => 1, 
			};
		}

		public static int RobotArmBaseCapacity(int level)
		{
			return Math.Clamp(level, 1, 8) switch
			{
				1 => 1400, 
				2 => 1650, 
				3 => 1900, 
				4 => 2200, 
				5 => 2500, 
				6 => 2850, 
				7 => 3250, 
				_ => 3700, 
			};
		}

		public static int ClawCashSmallDollars(ClawPrizeRarity rarity)
		{
			return rarity switch
			{
				ClawPrizeRarity.Rare => 60, 
				ClawPrizeRarity.Legendary => 160, 
				ClawPrizeRarity.Exclusive => 400, 
				_ => 20, 
			};
		}

		public static int ClawCashPrizeCredits(ClawPrizeRarity rarity, int size, float crew)
		{
			double value = (double)ClawCashSmallDollars(rarity) * SizeMultiplier(size) * ToolCrewMultiplier(crew);
			return (int)Math.Max(100.0, Math.Round(value, MidpointRounding.AwayFromZero) * 100.0);
		}
	}
}
