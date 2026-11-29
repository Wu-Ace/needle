using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class HayCapacityPresentationPolicy
	{
		public const int WarmThresholdPercent = 80;

		public const float FullPulseDurationSeconds = 0.24f;

		public static HayCapacityPresentation Evaluate(int stored, int capacity, float unscaledTime, ref HayCapacityPresentationState state)
		{
			int num = Mathf.Max(1, capacity);
			int num2 = Mathf.Clamp(Mathf.RoundToInt((float)Mathf.Max(0, stored) * 100f / (float)num), 0, 100);
			bool flag = num2 >= 100;
			bool flag2 = flag && !state.WasFull;
			if (flag2)
			{
				state.PulseStartedAt = unscaledTime;
			}
			state.WasFull = flag;
			float num3 = unscaledTime - state.PulseStartedAt;
			float num4 = ((flag && num3 >= 0f && num3 < 0.24f) ? Mathf.Clamp01(num3 / 0.24f) : 1f);
			float pulseScale = ((flag && num4 < 1f) ? (1f + Mathf.Sin(num4 * MathF.PI) * 0.14f) : 1f);
			return new HayCapacityPresentation(num2, num2 >= 80, flag2, pulseScale);
		}

		public static string FormatPrompt(HayCapacityPresentation presentation)
		{
			int num = Mathf.RoundToInt(100f * presentation.PulseScale);
			return $"<color=#FFFFFF><size={num}%>{presentation.Percent}% FULL</size></color>";
		}
	}
}
