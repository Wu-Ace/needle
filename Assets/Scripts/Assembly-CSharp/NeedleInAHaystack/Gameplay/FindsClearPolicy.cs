using System;

namespace NeedleInAHaystack.Gameplay
{
	public static class FindsClearPolicy
	{
		public static readonly HayTool[] Kinds = new HayTool[23]
		{
			HayTool.Nail,
			HayTool.Plunger,
			HayTool.BowlingBall,
			HayTool.Basketball,
			HayTool.BeeNest,
			HayTool.GardenGnome,
			HayTool.WrappedPackage,
			HayTool.PigPlush,
			HayTool.MrTidy,
			HayTool.Carrot,
			HayTool.UnlabeledPills,
			HayTool.Dice,
			HayTool.Bomb,
			HayTool.Dynamite,
			HayTool.Megaphone,
			HayTool.Balloon,
			HayTool.AirstrikeRemote,
			HayTool.Fan,
			HayTool.Bazooka,
			HayTool.Laser,
			HayTool.Cannon,
			HayTool.Cannonball,
			HayTool.SoulOrb
		};

		public static bool IsKind(HayTool tool)
		{
			if (Array.IndexOf(Kinds, tool) >= 0)
			{
				return (int)tool < 128;
			}
			return false;
		}

		public static bool Keeps(ulong low, ulong high, HayTool tool)
		{
			if ((int)tool >= 64)
			{
				if ((int)tool < 128)
				{
					return ((high >> (int)(tool - 64)) & 1) != 0;
				}
				return false;
			}
			return ((low >> (int)tool) & 1) != 0;
		}

		public static void Set(ref ulong low, ref ulong high, HayTool tool, bool keep)
		{
			if (IsKind(tool))
			{
				if ((int)tool < 64)
				{
					low = (keep ? (low | (ulong)(1L << (int)tool)) : (low & (ulong)(~(1L << (int)tool))));
				}
				else
				{
					high = (keep ? (high | (ulong)(1L << (int)(tool - 64))) : (high & (ulong)(~(1L << (int)(tool - 64)))));
				}
			}
		}

		public static void Normalize(ref ulong low, ref ulong high)
		{
			ulong low2 = 0uL;
			ulong high2 = 0uL;
			HayTool[] kinds = Kinds;
			foreach (HayTool tool in kinds)
			{
				if (Keeps(low, high, tool))
				{
					Set(ref low2, ref high2, tool, keep: true);
				}
			}
			low = low2;
			high = high2;
		}
	}
}
