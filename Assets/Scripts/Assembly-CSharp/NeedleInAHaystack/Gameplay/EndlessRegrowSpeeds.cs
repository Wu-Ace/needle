using System;

namespace NeedleInAHaystack.Gameplay
{
	public static class EndlessRegrowSpeeds
	{
		public static readonly EndlessRegrowSpeed[] Order = new EndlessRegrowSpeed[5]
		{
			EndlessRegrowSpeed.Off,
			EndlessRegrowSpeed.Slow,
			EndlessRegrowSpeed.Normal,
			EndlessRegrowSpeed.Fast,
			EndlessRegrowSpeed.VeryFast
		};

		public static EndlessRegrowSpeed Normalize(int saved)
		{
			if (saved < 0 || saved > 4)
			{
				return EndlessRegrowSpeed.Normal;
			}
			return (EndlessRegrowSpeed)saved;
		}

		public static EndlessRegrowSpeed Step(EndlessRegrowSpeed speed, int direction)
		{
			int num = Array.IndexOf(Order, Normalize((int)speed));
			return Order[Math.Clamp(num + Math.Sign(direction), 0, Order.Length - 1)];
		}

		public static string Label(EndlessRegrowSpeed speed)
		{
			return Normalize((int)speed) switch
			{
				EndlessRegrowSpeed.Off => "Off", 
				EndlessRegrowSpeed.Slow => "Slow", 
				EndlessRegrowSpeed.Fast => "Fast", 
				EndlessRegrowSpeed.VeryFast => "Very fast", 
				_ => "Standard", 
			};
		}

		public static double Multiplier(EndlessRegrowSpeed speed)
		{
			return Normalize((int)speed) switch
			{
				EndlessRegrowSpeed.Off => 0.0, 
				EndlessRegrowSpeed.Slow => 0.5, 
				EndlessRegrowSpeed.Fast => 2.0, 
				EndlessRegrowSpeed.VeryFast => 4.0, 
				_ => 1.0, 
			};
		}

		public static bool CountsForLeaderboards(EndlessRegrowSpeed speed)
		{
			return Multiplier(speed) <= 1.0;
		}

		public static double PassSeconds(EndlessRegrowSpeed speed)
		{
			return 0.5 / Math.Max(1.0, Multiplier(speed));
		}

		public static int PassAmount(EndlessRegrowSpeed speed, int normalAmount)
		{
			double num = Math.Min(1.0, Multiplier(speed));
			if (normalAmount <= 0 || num <= 0.0)
			{
				return 0;
			}
			return Math.Max(1, (int)Math.Round((double)normalAmount * num));
		}
	}
}
