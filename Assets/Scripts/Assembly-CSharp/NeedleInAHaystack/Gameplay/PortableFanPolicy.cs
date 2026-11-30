using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class PortableFanPolicy
	{
		public const float Range = 4f;

		public const float TickSeconds = 0.08f;

		public static float Strength(Vector3 offset, Vector3 direction)
		{
			float num = Vector3.Dot(offset, direction);
			if (!float.IsFinite(num) || num < 0f || num >= 4f)
			{
				return 0f;
			}
			float num2 = 0.3f + num * 0.24f;
			float magnitude = (offset - direction * num).magnitude;
			return Mathf.Clamp01(1f - num / 4f) * Mathf.Clamp01(1f - magnitude / num2);
		}

		public static float VelocityChange(float strength, float forwardSpeed)
		{
			if (!float.IsFinite(forwardSpeed))
			{
				return 0f;
			}
			return Mathf.Min(Mathf.Max(0f, 56f - forwardSpeed), 3600f * Mathf.Clamp01(strength) * 0.08f);
		}
	}
}
