using UnityEngine;

namespace NeedleInAHaystack
{
	public static class AlphaPriority
	{
		public const float ReferenceDistance = 20f;

		public const float MinimumDistanceFactor = 0.02f;

		public const float SpeedReference = 5f;

		public const float MaximumSpeed = 20f;

		public const float MinimumImportance = 0.05f;

		public const float MaximumImportance = 100f;

		public const int NewcomerAgeTicks = 30;

		public const int OverdueTicks = 150;

		public const float OverdueBase = 1000000f;

		public static float DistanceFactor(float distance, bool known)
		{
			if (!known || !(distance > 0f))
			{
				return 1f;
			}
			float num = distance / 20f;
			return Mathf.Max(0.02f, 1f / (1f + num * num));
		}

		public static float SpeedFactor(float speed)
		{
			return 1f + ((speed > 0f) ? Mathf.Min(speed, 20f) : 0f) / 5f;
		}

		public static float Compute(float importance, float distance, bool distanceKnown, float speed, int ageTicks)
		{
			int num = Mathf.Max(0, ageTicks);
			if (num >= 150)
			{
				return 1000000f + (float)Mathf.Min(num, 1000000);
			}
			return Mathf.Clamp(float.IsNaN(importance) ? 1f : importance, 0.05f, 100f) * DistanceFactor(distance, distanceKnown) * SpeedFactor(speed) * (1f + (float)num);
		}
	}
}
