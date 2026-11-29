using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class PigGrazingMotion
	{
		internal const float MaximumHeadPitch = 43f;

		internal static bool IsPlaying(double startedAt, float duration, double now)
		{
			if (startedAt >= 0.0 && now >= startedAt)
			{
				return now < startedAt + (double)duration;
			}
			return false;
		}

		internal static float HeadPitch(float elapsed, float duration)
		{
			if (elapsed <= 0f || elapsed >= duration || duration <= 0f)
			{
				return 0f;
			}
			float num = PigHopMotion.Smooth01(elapsed / 0.55f);
			float num2 = PigHopMotion.Smooth01((duration - elapsed) / 0.45f);
			float num3 = Mathf.Sin(Mathf.Max(0f, elapsed - 0.55f) * MathF.PI * 5f);
			return num * num2 * (40f + num3 * 3f);
		}

		internal static float HeadWeight(Vector3 point, Bounds bounds)
		{
			float value = Mathf.InverseLerp(bounds.min.z, bounds.max.z, point.z);
			float value2 = Mathf.InverseLerp(bounds.min.y, bounds.max.y, point.y);
			return PigHopMotion.Smooth01(Mathf.InverseLerp(0.62f, 0.78f, value)) * PigHopMotion.Smooth01(Mathf.InverseLerp(0.3f, 0.51f, value2));
		}
	}
}
