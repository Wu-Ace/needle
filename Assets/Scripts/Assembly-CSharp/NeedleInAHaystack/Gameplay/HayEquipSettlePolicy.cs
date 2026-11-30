using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class HayEquipSettlePolicy
	{
		public const float DurationSeconds = 0.12f;

		public const float InitialScale = 0.9f;

		public static float ResolveScale(float elapsedSeconds, bool reducedMotion)
		{
			if (reducedMotion)
			{
				return 1f;
			}
			float num = Mathf.Clamp01(elapsedSeconds / 0.12f);
			num = num * num * (3f - 2f * num);
			return Mathf.Lerp(0.9f, 1f, num);
		}
	}
}
