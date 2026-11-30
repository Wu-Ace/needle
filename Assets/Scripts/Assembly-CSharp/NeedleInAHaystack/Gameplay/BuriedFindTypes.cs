using System;

namespace NeedleInAHaystack.Gameplay
{
	public static class BuriedFindTypes
	{
		private static readonly bool[] Known = BuildKnown();

		internal static bool ExcludedFromPile(int type)
		{
			return type is (int)BuriedFindType.WrappedPackage or (int)BuriedFindType.GardenGnome
				or (int)BuriedFindType.BowlingBall or (int)BuriedFindType.Plunger or (int)BuriedFindType.Nail
				or (int)BuriedFindType.Balloon or (int)BuriedFindType.Dice
				or (int)BuriedFindType.BeeNest or (int)BuriedFindType.UnlabeledPills
				or (int)BuriedFindType.AirstrikeRemote or (int)BuriedFindType.Megaphone
				or (int)BuriedFindType.Cannonball;
		}

		public static bool IsKnown(int type)
		{
			if ((uint)type < (uint)Known.Length)
			{
				return Known[type];
			}
			return false;
		}

		private static bool[] BuildKnown()
		{
			bool[] array = new bool[256];
			foreach (BuriedFindType value in Enum.GetValues(typeof(BuriedFindType)))
			{
				array[(uint)value] = true;
			}
			return array;
		}
	}
}
