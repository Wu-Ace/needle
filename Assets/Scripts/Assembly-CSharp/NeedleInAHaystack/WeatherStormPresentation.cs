using UnityEngine;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(30000)]
	[DisallowMultipleComponent]
	internal sealed class WeatherStormPresentation : MonoBehaviour
	{
		private const float StormRiseSeconds = 1.92f;

		private const float StormClearSeconds = 2.94f;

		private float targetAmount;

		private float currentAmount;

		public float CurrentAmount => 0f;

		public void SetWeatherStrength(float rain, float wind)
		{
			targetAmount = ResolveStormGradeTarget(rain, wind);
		}

		internal static float ResolveStormGradeTarget(float rain, float wind)
		{
			return Mathf.Clamp01(rain);
		}

		internal static float AdvanceStormAmount(float current, float target, float deltaTime, float riseSeconds, float clearSeconds)
		{
			current = Mathf.Clamp01(current);
			target = Mathf.Clamp01(target);
			if (!float.IsFinite(deltaTime) || deltaTime <= 0f)
			{
				return current;
			}
			float num = ((target > current) ? Mathf.Max(0.01f, riseSeconds) : Mathf.Max(0.01f, clearSeconds));
			return Mathf.MoveTowards(current, target, deltaTime / num);
		}

		public void ResetImmediately()
		{
			targetAmount = 0f;
			currentAmount = 0f;
		}

		private void LateUpdate()
		{
			currentAmount = AdvanceStormAmount(currentAmount, targetAmount, Time.unscaledDeltaTime, StormRiseSeconds, StormClearSeconds);
		}

		private void OnDisable()
		{
			targetAmount = 0f;
			currentAmount = 0f;
		}

	}
}
