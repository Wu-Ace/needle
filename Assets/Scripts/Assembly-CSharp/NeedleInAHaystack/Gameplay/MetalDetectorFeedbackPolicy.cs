using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class MetalDetectorFeedbackPolicy
	{
		public const float SignalTimeoutSeconds = 0.3f;

		public const float IdleSearchIntervalSeconds = 1.35f;

		public const float IdleSearchPitch = 0.72f;

		public const float IdleSearchVolume = 0.18f;

		public static float ResolveInterval(float distance01, MetalDetectorSignalKind kind)
		{
			distance01 = Mathf.Clamp01(distance01);
			if (kind != MetalDetectorSignalKind.Needle)
			{
				return Mathf.Lerp(0.14f, 0.96f, distance01);
			}
			return Mathf.Lerp(0.095f, 0.68f, distance01);
		}

		public static float ResolvePitch(float distance01, MetalDetectorSignalKind kind)
		{
			distance01 = Mathf.Clamp01(distance01);
			float num = Mathf.Lerp(1.62f, 0.78f, distance01);
			if (kind != MetalDetectorSignalKind.Needle)
			{
				return num;
			}
			return num + 0.16f;
		}

		public static float ResolveVolume(float distance01, MetalDetectorSignalKind kind)
		{
			distance01 = Mathf.Clamp01(distance01);
			float num = Mathf.Lerp(0.96f, 0.34f, distance01);
			if (kind != MetalDetectorSignalKind.Needle)
			{
				return num;
			}
			return Mathf.Min(1f, num + 0.06f);
		}
	}
}
