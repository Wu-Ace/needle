namespace NeedleInAHaystack
{
	internal static class AdminGhostPolicy
	{
		internal static bool CanEnable(bool flying, bool flightAllowed)
		{
			return flying & flightAllowed;
		}

		internal static bool Survives(bool ghost, bool flying)
		{
			return ghost & flying;
		}
	}
}
