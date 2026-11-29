using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class HaySalePopupViewPolicy
	{
		public const float MaximumPull = 4f;

		public const float MaximumPullFraction = 0.6f;

		public const float MinimumDrawnDistance = 1f;

		public static Vector3 Resolve(Vector3 popup, Vector3 viewer, out float scale)
		{
			scale = 1f;
			Vector3 vector = popup - viewer;
			float magnitude = vector.magnitude;
			if (!float.IsFinite(magnitude) || magnitude <= 1f)
			{
				return popup;
			}
			float num = Mathf.Min(Mathf.Min(4f, magnitude * 0.6f), magnitude - 1f);
			if (num <= 0f)
			{
				return popup;
			}
			scale = (magnitude - num) / magnitude;
			return viewer + vector * scale;
		}
	}
}
