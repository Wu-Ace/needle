using UnityEngine;

namespace NeedleInAHaystack
{
	public static class SceneTransitionFade
	{
		public const float FadeSpeed = 3.4f;

		public const float FadeToBlackSeconds = 0.32f;

		public const float HoldTimeoutSeconds = 15f;

		private const float RenderMarginSeconds = 0.025f;

		public static float Step(float alpha, float target, float deltaTime)
		{
			return Mathf.MoveTowards(Mathf.Clamp01(alpha), Mathf.Clamp01(target), Mathf.Max(0f, deltaTime) * 3.4f);
		}

		public static float SecondsUntilOpaque(float currentAlpha)
		{
			float num = 1f - Mathf.Clamp01(currentAlpha);
			if (!(num <= 0.001f))
			{
				return num / 3.4f + 0.025f;
			}
			return 0f;
		}

		public static bool HasHoldExpired(float heldSince, float now)
		{
			if (heldSince >= 0f)
			{
				return now - heldSince >= 15f;
			}
			return false;
		}
	}
}
