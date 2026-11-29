using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class TornadoHayCapturePolicy
	{
		internal const float FadeBeginsAfterSeconds = 1.55f;

		internal const float ConsumeAfterSeconds = 3.6f;

		internal const double EscapeGraceSeconds = 0.35;

		private const float EnterRadiusFraction = 0.54f;

		private const float ContinueRadiusFraction = 0.66f;

		private const float EnterMinimumHeight = 0.9f;

		private const float ContinueMinimumHeight = 0.42f;

		private const float EnterMinimumSpeed = 1.45f;

		private const float ContinueMinimumSpeed = 0.68f;

		internal static bool IsGenuinelyCaptured(float planarDistance, float influenceRadius, float heightAboveBase, float speed, bool eligible, bool sheltered, bool alreadyTracked)
		{
			if ((!eligible | sheltered) || !float.IsFinite(planarDistance) || !float.IsFinite(influenceRadius) || !float.IsFinite(heightAboveBase) || !float.IsFinite(speed) || influenceRadius <= 0f)
			{
				return false;
			}
			float num = (alreadyTracked ? 0.66f : 0.54f);
			float num2 = (alreadyTracked ? 0.42f : 0.9f);
			float num3 = (alreadyTracked ? 0.68f : 1.45f);
			if (planarDistance <= influenceRadius * num && heightAboveBase >= num2)
			{
				return speed >= num3;
			}
			return false;
		}

		internal static bool ShouldBeginFade(double captureAge)
		{
			if (double.IsFinite(captureAge))
			{
				return captureAge >= 1.5499999523162842;
			}
			return false;
		}

		internal static bool ShouldConsume(double captureAge)
		{
			if (double.IsFinite(captureAge))
			{
				return captureAge >= 3.5999999046325684;
			}
			return false;
		}

		internal static bool ShouldClear(double secondsSinceConfirmed)
		{
			if (double.IsFinite(secondsSinceConfirmed))
			{
				return secondsSinceConfirmed > 0.35;
			}
			return true;
		}

		internal static float ResolveFadeProgress(double serverNow, double fadeAt, double consumeAt)
		{
			if (!double.IsFinite(serverNow) || !double.IsFinite(fadeAt) || !double.IsFinite(consumeAt) || consumeAt <= fadeAt)
			{
				return 0f;
			}
			return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((float)((serverNow - fadeAt) / (consumeAt - fadeAt))));
		}
	}
}
