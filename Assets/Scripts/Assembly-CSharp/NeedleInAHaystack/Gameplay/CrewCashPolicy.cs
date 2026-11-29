using System;

namespace NeedleInAHaystack.Gameplay
{
	public static class CrewCashPolicy
	{
		public const long Limit = 1000000000000000000L;

		public static int Room(long cash, long credits)
		{
			return (int)Math.Clamp(Math.Min(credits, 1000000000000000000L - Math.Clamp(cash, 0L, 1000000000000000000L)), 0L, 2147483647L);
		}

		public static long Clamp(long cash)
		{
			return Math.Clamp(cash, 0L, 1000000000000000000L);
		}

		public static long Read(NeedleRunSaveData run)
		{
			if (run == null)
			{
				return 0L;
			}
			long num = Clamp(run.crewCashWide);
			if (num <= 0 || Narrow(num) != run.crewCash)
			{
				return Math.Max(0, run.crewCash);
			}
			return num;
		}

		public static void Write(NeedleRunSaveData run, long cash)
		{
			if (run != null)
			{
				cash = Clamp(cash);
				run.crewCashWide = cash;
				run.crewCash = Narrow(cash);
			}
		}

		public static int Narrow(long cash)
		{
			return (int)Math.Clamp(cash, 0L, 2147483647L);
		}
	}
}
