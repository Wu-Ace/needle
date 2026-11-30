namespace NeedleInAHaystack.Gameplay
{
	internal static class HorseTamingPolicy
	{
		internal static bool CanTame(bool fullGame, bool tamed, HayTool equipped)
		{
			if (fullGame && !tamed)
			{
				return equipped == HayTool.Carrot;
			}
			return false;
		}

		internal static bool CanMount(bool tamed, ulong riderClientId, bool candidateAlreadyRiding)
		{
			if (tamed && riderClientId == ulong.MaxValue)
			{
				return !candidateAlreadyRiding;
			}
			return false;
		}

		internal static bool MayRoam(bool tamed, bool ridden)
		{
			if (!tamed)
			{
				return !ridden;
			}
			return false;
		}
	}
}
