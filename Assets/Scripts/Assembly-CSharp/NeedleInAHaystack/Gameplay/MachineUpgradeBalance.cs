using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class MachineUpgradeBalance
	{
		public const int MaxLevel = 6;

		public static int PurchasableMaxLevel
		{
			get
			{
				if (!NeedleMapPolicy.FullGameOptions)
				{
					return 3;
				}
				return 6;
			}
		}

		public static bool Supports(HayTool tool)
		{
			if (tool != HayTool.Conveyor)
			{
				return tool == HayTool.Shredder;
			}
			return true;
		}

		public static int Level(byte state)
		{
			if ((state & 0x80) == 0)
			{
				return Mathf.Clamp(state & 3, 1, 3);
			}
			return Mathf.Clamp(4 + (state & 3), 4, 6);
		}

		public static int Remainder(byte state)
		{
			return Mathf.Clamp(((state & 0x80) != 0) ? ((state >> 2) & 0xF) : (state >> 2), 0, 9);
		}

		public static byte State(int level, int remainder = 0)
		{
			level = Mathf.Clamp(level, 1, 6);
			return (byte)(((level > 3) ? (0x80 | (level - 4)) : level) | (Mathf.Clamp(remainder, 0, 9) << 2));
		}

		public static byte Normalize(HayTool tool, int state)
		{
			switch (tool)
			{
			default:
				if (!Supports(tool))
				{
					return 0;
				}
				return State(Level((byte)Mathf.Clamp(state, 0, 255)), Remainder((byte)Mathf.Clamp(state, 0, 255)));
			case HayTool.Needle:
				return (byte)Mathf.Clamp(state, 0, 255);
			case HayTool.BeltLift:
				return BeltLiftDirection.Normalize(state);
			case HayTool.PowerPole:
				return FactoryPowerPolicy.NormalizeLinkMode(state);
			case HayTool.AutomationSwitch:
				return (byte)Mathf.Clamp(state, 0, 1);
			case HayTool.Fan:
				return PortableFanBattery.Normalize(state);
			case HayTool.Cannon:
				return CannonPolicy.NormalizeState(state);
			case HayTool.Laser:
				return LaserPolicy.Normalize(state);
			case HayTool.Jetpack:
				return JetpackPolicy.Normalize(state);
			case HayTool.Bazooka:
				return (byte)Mathf.Clamp(state, 0, 3);
			case HayTool.FilterConveyor:
				return (byte)Mathf.Clamp(state, 0, 2);
			}
		}

		public static float SpeedMultiplier(int level)
		{
			return 1f + 0.35f * (float)(Mathf.Clamp(level, 1, 6) - 1);
		}

		public static int PayoutTenths(int level)
		{
			return 11 + Mathf.Clamp(level, 1, 6);
		}

		public static float PayoutMultiplier(int level)
		{
			return (float)PayoutTenths(level) / 10f;
		}

		public static int UpgradePrice(HayTool tool, int level, int players)
		{
			if (!Supports(tool) || level >= PurchasableMaxLevel)
			{
				return 0;
			}
			if (FullGameEconomy.Active && tool == HayTool.Shredder)
			{
				return FullGameEconomy.Price(FullGameEconomy.ShredderPayoutPrice(level - 1), players, FullGameEconomy.SharedCrewMultiplier(FullGameEconomy.CrewFactor));
			}
			int num = ((tool != HayTool.Conveyor) ? ((level <= 1) ? 750 : 1500) : ((level <= 1) ? 3000 : 6000));
			if (level > 2)
			{
				num *= 1 << level - 2;
			}
			return NeedleHaystackPlayerScale.ScaleShopPrice(num * 2, players);
		}

		public static long Pay(long baseCredits, ref byte state)
		{
			long num = Math.Clamp(baseCredits, 0L, 2147483647L) * PayoutTenths(Level(state)) + Remainder(state);
			state = State(Level(state), (int)(num % 10));
			return num / 10;
		}

		public static int CrewPayoutTenths(int payoutLevel)
		{
			return 12 + Mathf.Clamp(payoutLevel, 0, StatUpgradeCatalog.Maximum(13));
		}

		public static long PayAtLeast(long baseCredits, int payoutLevel, ref byte state)
		{
			int num = Mathf.Max(PayoutTenths(Level(state)), CrewPayoutTenths(payoutLevel));
			long num2 = Math.Clamp(baseCredits, 0L, 2147483647L) * num + Remainder(state);
			state = State(Level(state), (int)(num2 % 10));
			return num2 / 10;
		}
	}
}
