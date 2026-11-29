using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class HayShredderGateMotionPolicy
	{
		public const float AttackSeconds = 0.09f;

		public const float ReleaseSeconds = 0.18f;

		public static HayShredderGatePose Resolve(float elapsed, float holdRemaining)
		{
			float num = ((elapsed < 0.09f) ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.09f)) : ((!(holdRemaining > 0f)) ? (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0f - holdRemaining) / 0.18f))) : 1f));
			return new HayShredderGatePose(num, num * 0.045f);
		}
	}
}
