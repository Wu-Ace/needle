using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class GameplayMoneyCountUpPolicy
	{
		internal const float MinimumDuration = 0.2f;

		internal const float MaximumDuration = 0.35f;

		private static readonly string[] CompactSuffixes = new string[6] { "", "K", "M", "B", "T", "Q" };

		internal static string FormatCompact(long amount, IFormatProvider culture)
		{
			decimal num = Math.Max(0L, amount);
			int num2 = 0;
			while (num >= 1000m && num2 < CompactSuffixes.Length - 1)
			{
				num /= 1000m;
				num2++;
			}
			num = Math.Round(num, 1, MidpointRounding.AwayFromZero);
			if (num >= 1000m && num2 < CompactSuffixes.Length - 1)
			{
				num /= 1000m;
				num2++;
			}
			return num.ToString("0.#", culture) + CompactSuffixes[num2];
		}

		internal static long DisplayAmount(float animated, long target, bool isAnimating)
		{
			if (!isAnimating)
			{
				return target;
			}
			return (long)Math.Clamp(Math.Round(animated), 0.0, 1E+18);
		}

		internal static float ResolveDuration(int gain)
		{
			float f = Mathf.InverseLerp(1f, 10000f, Mathf.Max(1, gain));
			return Mathf.Lerp(0.2f, 0.35f, Mathf.Sqrt(f));
		}

		internal static float Evaluate(float from, float target, float elapsed, float duration, float fallback)
		{
			if (from < 0f || target < 0f)
			{
				return fallback;
			}
			float num = Mathf.Clamp01(elapsed / Mathf.Max(0.001f, duration));
			float t = 1f - Mathf.Pow(1f - num, 3f);
			return Mathf.LerpUnclamped(from, target, t);
		}
	}
}
