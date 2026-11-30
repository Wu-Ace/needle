using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class HaySaleMergePolicy
	{
		public const float WindowSeconds = 0.58f;

		public const float MaximumDistance = 1.6f;

		public static bool CanMerge(Vector3 existingPosition, float existingLastAddedAt, Vector3 incomingPosition, float now)
		{
			if (now - existingLastAddedAt > 0.58f)
			{
				return false;
			}
			return (incomingPosition - existingPosition).sqrMagnitude <= 2.5600002f;
		}
	}
}
