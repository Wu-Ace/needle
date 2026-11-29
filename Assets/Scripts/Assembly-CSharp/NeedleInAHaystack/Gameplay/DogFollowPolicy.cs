namespace NeedleInAHaystack.Gameplay
{
	internal static class DogFollowPolicy
	{
		internal const ulong Nobody = ulong.MaxValue;

		internal const float BehindDistance = 2.2f;

		internal const float StayDistance = 3.4f;

		internal const float MakeWayDistance = 1.3f;

		internal const float RunDistance = 9f;

		internal static ulong Toggle(ulong following, ulong presser)
		{
			if (following != presser)
			{
				return presser;
			}
			return ulong.MaxValue;
		}

		internal static bool MayToggle(bool tamed, bool presserPlaying)
		{
			return tamed & presserPlaying;
		}

		internal static bool KeepsFollowing(bool connected, bool downedOrDead, bool spectator)
		{
			if (connected && !downedOrDead)
			{
				return !spectator;
			}
			return false;
		}
	}
}
