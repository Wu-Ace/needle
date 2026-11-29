using System.Collections.Generic;

namespace NeedleInAHaystack.Gameplay
{
	public static class GnomeOfferingPolicy
	{
		public const double StormSeconds = 24.0;

		public const double WarningSeconds = 6.0;

		public static bool IsEligible(NeedleBuriedFindSaveData find)
		{
			if (find != null && find.type == 2 && find.logicalStrandIndex >= 0 && find.tributeDay == 0)
			{
				return find.lifecycle != 4;
			}
			return false;
		}

		public static bool AnyMartinAway(IEnumerable<NeedleBuriedFindSaveData> finds)
		{
			if (finds == null)
			{
				return false;
			}
			foreach (NeedleBuriedFindSaveData find in finds)
			{
				if (IsEligible(find))
				{
					return true;
				}
			}
			return false;
		}

		public static int Reward(long cash, int players)
		{
			switch (NeedleHaystackPlayerScale.Normalize(players))
			{
			case 1:
				return 500;
			case 2:
				return 875;
			case 3:
			case 4:
				return 1750;
			default:
				return 2500;
			}
		}
	}
}
