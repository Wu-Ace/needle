using System;

namespace NeedleInAHaystack.Gameplay
{
	public static class WorkTimeEconomy
	{
		public const int OpeningCreditsPerMinute = 30;

		public const int HandsCreditsPerMinute = 120;

		public const int ShovelCreditsPerMinute = 850;

		public const int PitchforkCreditsPerMinute = 3200;

		public const int VacuumCreditsPerMinute = 7500;

		public static int RoundPurchasePrice(double credits)
		{
			if (credits <= 0.0)
			{
				return 0;
			}
			int num = ((credits < 1000.0) ? 100 : ((credits < 5000.0) ? 500 : ((credits < 50000.0) ? 1000 : ((credits < 100000.0) ? 5000 : 10000))));
			double val = Math.Max(100.0, Math.Round(credits / (double)num, MidpointRounding.AwayFromZero) * (double)num);
			return (int)Math.Min((long)(int.MaxValue / num) * (long)num, val);
		}

		public static int RoundToWholeDollars(double credits)
		{
			if (!(credits > 0.0))
			{
				return 0;
			}
			double val = Math.Max(100.0, Math.Round(credits / 100.0, MidpointRounding.AwayFromZero) * 100.0);
			return (int)Math.Min(2147483600.0, val);
		}

		public static int Budget(int creditsPerMinute, double minutes)
		{
			return Math.Max(10, (int)Math.Round((double)creditsPerMinute * minutes / 10.0, MidpointRounding.AwayFromZero) * 10);
		}

		public static int ToolPrice(HayTool tool, int fallback)
		{
			int num = BaseToolPrice(tool, fallback);
			int existing = ((tool == HayTool.Vacuum) ? RoundPurchasePrice((double)num * 1.25) : num);
			return AutomationProgressionBalance.PurchasePrice(tool, existing, FullGameFeatures.Enabled);
		}

		private static int BaseToolPrice(HayTool tool, int fallback)
		{
			return tool switch
			{
				HayTool.Bucket => Budget(30, 2.0), 
				HayTool.Shredder => Budget(120, 1.5), 
				HayTool.Shovel => Budget(120, 6.0), 
				HayTool.Ladder => Budget(120, 2.0), 
				HayTool.Platform => Budget(850, 0.75), 
				HayTool.Floor => Budget(850, 0.4), 
				HayTool.Bridge => Budget(850, 0.5), 
				HayTool.Conveyor => Budget(850, 1.5), 
				HayTool.Wheelbarrow => Budget(850, 2.5), 
				HayTool.Blower => Budget(850, 3.0), 
				HayTool.Dynamite => Budget(850, 1.25), 
				HayTool.Pitchfork => Budget(850, 7.0), 
				HayTool.Splitter => Budget(850, 2.0), 
				HayTool.Hopper => Budget(850, 3.5), 
				HayTool.Sorter => Budget(850, 4.5), 
				HayTool.ConveyorDetector => Budget(3200, 2.0), 
				HayTool.HayPackager => Budget(3200, 5.0), 
				HayTool.BalePress => Budget(3200, 2.5), 
				HayTool.MetalDetector => Budget(3200, 3.0), 
				HayTool.Bomb => Budget(7500, 16.0), 
				HayTool.Magnet => Budget(3200, 4.5), 
				HayTool.RobotArm => Budget(7500, 20.0), 
				HayTool.Vacuum => Budget(3200, 11.0), 
				HayTool.Drone => Budget(7500, 20.0), 
				HayTool.StorageSilo => Budget(3200, 3.5), 
				HayTool.BeltLift => Budget(3200, 2.0), 
				HayTool.RobotVacuum => Budget(3200, 7.5), 
				HayTool.AutomationSwitch => Budget(120, 2.0), 
				HayTool.ConveyorTJunction => Budget(850, 2.0), 
				HayTool.Joiner => Budget(850, 2.0), 
				_ => fallback, 
			};
		}
	}
}
