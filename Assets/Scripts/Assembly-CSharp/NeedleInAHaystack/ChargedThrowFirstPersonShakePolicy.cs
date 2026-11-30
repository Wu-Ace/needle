using UnityEngine;

namespace NeedleInAHaystack
{
	public static class ChargedThrowFirstPersonShakePolicy
	{
		private const float MaximumPositionAmplitude = 0.0075f;

		private const float MaximumRotationAmplitude = 1.35f;

		public static float ResolveStrength(float charge01)
		{
			float num = Mathf.Clamp01(charge01);
			return num * num * (3f - 2f * num);
		}

		public static Vector3 ResolvePositionOffset(float unscaledTime, float charge01)
		{
			float num = ResolveStrength(charge01);
			if (num <= 0f)
			{
				return Vector3.zero;
			}
			return new Vector3(Mathf.Sin(unscaledTime * 43.7f + 0.4f) * 0.72f + Mathf.Sin(unscaledTime * 67.1f + 2.1f) * 0.28f, Mathf.Sin(unscaledTime * 51.3f + 1.3f) * 0.68f + Mathf.Sin(unscaledTime * 79.9f + 0.2f) * 0.22f, Mathf.Sin(unscaledTime * 38.9f + 2.8f) * 0.42f) * (0.0075f * num);
		}

		public static Vector3 ResolveRotationOffset(float unscaledTime, float charge01)
		{
			float num = ResolveStrength(charge01);
			if (num <= 0f)
			{
				return Vector3.zero;
			}
			return new Vector3(Mathf.Sin(unscaledTime * 58.1f + 1.7f) * 0.46f, Mathf.Sin(unscaledTime * 46.3f + 0.6f) * 0.62f, Mathf.Sin(unscaledTime * 71.9f + 2.4f) * 0.78f) * (1.35f * num);
		}
	}
}
