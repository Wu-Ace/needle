namespace NeedleInAHaystack.Gameplay
{
	internal static class DogTamingPolicy
	{
		internal const float AimRange = 3.6f;

		internal const float FeedRange = 3.4f;

		internal const float LureRange = 16f;

		internal const float ApproachDistance = 1.6f;

		internal const float WaryRange = 6.5f;

		internal const float CalmRange = 10f;

		internal static bool CanTame(bool fullGame, bool tamed, HayTool equipped)
		{
			if (fullGame && !tamed)
			{
				return equipped == HayTool.Bone;
			}
			return false;
		}

		internal static bool ShouldBackOff(float nearestPlayerDistance, bool lured, bool backingOff)
		{
			if (!lured && float.IsFinite(nearestPlayerDistance))
			{
				return nearestPlayerDistance < (backingOff ? 10f : 6.5f);
			}
			return false;
		}
	}
}
