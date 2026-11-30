using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class PigHopMotion
	{
		internal const float AnticipationEnd = 0.18f;

		internal const float FlightEnd = 0.72f;

		internal const float LandingEnd = 0.86f;

		internal static float Smooth01(float value)
		{
			value = Mathf.Clamp01(value);
			return value * value * (3f - 2f * value);
		}

		internal static float ResolveArc01(float normalizedTime)
		{
			if (normalizedTime <= 0.18f || normalizedTime >= 0.72f)
			{
				return 0f;
			}
			return Mathf.Sin(Mathf.InverseLerp(0.18f, 0.72f, normalizedTime) * MathF.PI);
		}

		internal static void EvaluateVisual(float normalizedTime, out Vector3 localOffset, out Quaternion localRotation, out Vector3 localScale)
		{
			normalizedTime = Mathf.Clamp01(normalizedTime);
			localOffset = Vector3.zero;
			localRotation = Quaternion.identity;
			localScale = Vector3.one;
			if (normalizedTime < 0.18f)
			{
				float t = Smooth01(normalizedTime / 0.18f);
				localOffset.y = Mathf.Lerp(0f, -0.035f, t);
				localRotation = Quaternion.Euler(Mathf.Lerp(0f, 7f, t), 0f, 0f);
				localScale = new Vector3(Mathf.Lerp(1f, 1.13f, t), Mathf.Lerp(1f, 0.82f, t), Mathf.Lerp(1f, 1.1f, t));
			}
			else if (normalizedTime < 0.72f)
			{
				float num = Mathf.InverseLerp(0.18f, 0.72f, normalizedTime);
				float num2 = Mathf.Sin(Mathf.Clamp01(1f - num) * MathF.PI * 0.72f);
				localRotation = Quaternion.Euler(Mathf.Sin(num * MathF.PI) * -9f, 0f, 0f);
				localScale = new Vector3(1f - num2 * 0.055f, 1f + num2 * 0.12f, 1f - num2 * 0.035f);
			}
			else if (normalizedTime < 0.86f)
			{
				float num3 = Mathf.Sin(Mathf.InverseLerp(0.72f, 0.86f, normalizedTime) * MathF.PI);
				localOffset.y = -0.03f * num3;
				localRotation = Quaternion.Euler(-6f * num3, 0f, 0f);
				localScale = new Vector3(1f + 0.14f * num3, 1f - 0.2f * num3, 1f + 0.11f * num3);
			}
			else
			{
				float num4 = Smooth01(Mathf.InverseLerp(0.86f, 1f, normalizedTime));
				float num5 = 1f - num4;
				localOffset.y = -0.012f * num5;
				localRotation = Quaternion.Euler(-2f * num5, 0f, 0f);
				localScale = new Vector3(1f + 0.04f * num5, 1f - 0.06f * num5, 1f + 0.03f * num5);
			}
		}
	}
}
