using System;

namespace NeedleInAHaystack.Gameplay
{
	public static class FactoryProgression
	{
		public const int MaskWidth = 64;

		public const int HighMaskWidth = 128;

		public static ulong Bit(HayTool tool)
		{
			if ((int)tool >= 64)
			{
				return 0uL;
			}
			return (ulong)(1L << (int)tool);
		}

		public static ulong HighBit(HayTool tool)
		{
			if ((int)tool < 64 || (int)tool >= 128)
			{
				return 0uL;
			}
			return (ulong)(1L << (int)(tool - 64));
		}

		public static ulong Requirements(HayTool tool)
		{
			switch (tool)
			{
			case HayTool.Conveyor:
				return Bit(HayTool.Shredder) | Bit(HayTool.Generator);
			case HayTool.Splitter:
				return Bit(HayTool.Conveyor);
			case HayTool.Hopper:
			case HayTool.ConveyorTJunction:
			case HayTool.Joiner:
				return Bit(HayTool.Clutcher);
			case HayTool.HayPackager:
				return Bit(HayTool.BalePress);
			case HayTool.StorageSilo:
				return Bit(HayTool.Hopper);
			case HayTool.BeltLift:
				return Bit(HayTool.Platform);
			case HayTool.ConveyorDetector:
			case HayTool.Sorter:
			case HayTool.BalePress:
				return Bit(HayTool.Conveyor) | Bit(HayTool.PowerPole);
			case HayTool.FilterConveyor:
				return Bit(HayTool.Sorter);
			case HayTool.RobotArm:
			case HayTool.Clutcher:
				return Bit(HayTool.Conveyor) | Bit(HayTool.PowerPole);
			case HayTool.Drone:
				return Bit(HayTool.RobotArm);
			case HayTool.RobotVacuum:
				return Bit(HayTool.Clutcher);
			case HayTool.Ladder:
			case HayTool.Floor:
			case HayTool.Bridge:
				return Bit(HayTool.Platform);
			case HayTool.WaterPump:
			case HayTool.Composter:
			case HayTool.HorizontalPipe:
			case HayTool.VerticalPipe:
			case HayTool.PipeJunction:
			case HayTool.FlexiblePipe:
				return Bit(HayTool.BalePress);
			case HayTool.HayMixer:
			case HayTool.HayMolder:
				return Bit(HayTool.BalePress);
			case HayTool.LootLocker:
				return Bit(HayTool.Shredder);
			case HayTool.OilPump:
			case HayTool.Sprinkler:
				return Bit(HayTool.Drone);
			case HayTool.IndustrialLight:
				return Bit(HayTool.Generator);
			case HayTool.Crane:
				return Bit(HayTool.Clutcher);
			default:
				return 0uL;
			}
		}

		public static bool Unlocked(HayTool tool, ulong purchased)
		{
			return (purchased & Requirements(tool)) == Requirements(tool);
		}

		public static HayTool UpgradeRequirement(int category)
		{
			return StatUpgradeCatalog.Owner(category);
		}

		public static ulong WithOwned(ulong purchased, HayTool tool)
		{
			if (Array.IndexOf(FactoryCatalog.Items, tool) < 0)
			{
				return purchased;
			}
			return purchased | Bit(tool);
		}

		public static ulong WithOwnedHigh(ulong purchased, HayTool tool)
		{
			if (Array.IndexOf(FactoryCatalog.Items, tool) < 0)
			{
				return purchased;
			}
			return purchased | HighBit(tool);
		}

		public static int Tier(HayTool tool)
		{
			ulong num = Requirements(tool);
			int num2 = 0;
			HayTool[] items = FactoryCatalog.Items;
			foreach (HayTool tool2 in items)
			{
				if ((num & Bit(tool2)) != 0L)
				{
					num2 = Math.Max(num2, 1 + Tier(tool2));
				}
			}
			return num2;
		}
	}
}
