using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(30000)]
	[DisallowMultipleComponent]
	internal sealed class WeatherStormPresentation : MonoBehaviour
	{
		private const float StormRiseSeconds = 1.92f;

		private const float StormClearSeconds = 2.94f;

		private Volume runtimeVolume;

		private VolumeProfile runtimeProfile;

		private float targetAmount;

		private float currentAmount;

		private Light stormSun;
		private float clearSunIntensity;
		private bool stormApplied;
        internal float Lightning;
		public float CurrentAmount => Mathf.Max(currentAmount, CampaignVanHub.PileResetOvercast);

		private void Awake()
		{
			BuildRuntimeVolume();
		}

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
			if (runtimeVolume != null)
			{
				runtimeVolume.weight = 0f;
			}
			RestoreLighting();
		}

		private void LateUpdate()
		{
			BuildRuntimeVolume();
			currentAmount = AdvanceStormAmount(currentAmount, targetAmount, Time.unscaledDeltaTime, StormRiseSeconds, StormClearSeconds);
			float visibleStorm = RecoveryWinterPalette.Enabled ? currentAmount : CurrentAmount;
			if (runtimeVolume != null)
			{
				runtimeVolume.weight = visibleStorm;
			}
			ApplyStormLighting(visibleStorm);
		}

		private void OnDisable()
		{
			targetAmount = 0f;
			currentAmount = 0f;
			if (runtimeVolume != null)
			{
				runtimeVolume.weight = 0f;
			}
			RestoreLighting();
		}

		private void OnDestroy()
		{
			RestoreLighting();
			if (runtimeProfile != null)
			{
				Object.Destroy(runtimeProfile);
			}
		}

		private void BuildRuntimeVolume()
		{
			if (!(runtimeVolume != null) || !(runtimeProfile != null))
			{
				runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
				runtimeProfile.name = "Runtime Weather Storm Grade";
				ColorAdjustments colorAdjustments = runtimeProfile.Add<ColorAdjustments>(overrides: true);
				colorAdjustments.postExposure.Override(-0.32f);
				colorAdjustments.contrast.Override(5f);
				colorAdjustments.saturation.Override(-3f);
				colorAdjustments.colorFilter.Override(new Color(0.9f, 0.94f, 1f, 1f));
				Vignette vignette = runtimeProfile.Add<Vignette>(overrides: true);
				vignette.color.Override(new Color(0.06f, 0.09f, 0.13f, 1f));
				vignette.intensity.Override(0.12f);
				vignette.smoothness.Override(0.68f);
				runtimeVolume = base.gameObject.AddComponent<Volume>();
				runtimeVolume.isGlobal = true;
				runtimeVolume.priority = 900f;
				runtimeVolume.weight = 0f;
				runtimeVolume.sharedProfile = runtimeProfile;
			}
		}

		private void ApplyStormLighting(float amount)
		{
			if (amount <= 0f)
			{
				RestoreLighting();
				return;
			}
			if (!stormApplied)
			{
				stormSun = RenderSettings.sun;
				clearSunIntensity = stormSun != null ? stormSun.intensity : 0f;
				stormApplied = true;
			}
			if (stormSun != null)
				stormSun.intensity = clearSunIntensity * (Mathf.Lerp(1f, 0.45f, amount) + Lightning);
			IndependentFarmSky.SetStorm(Mathf.Max(.001f,amount-Lightning));
		}

		private void RestoreLighting()
		{
			if (!stormApplied)
				return;
			if (stormSun != null)
				stormSun.intensity = clearSunIntensity;
			IndependentFarmSky.SetStorm(0f);
			stormApplied = false;
			stormSun = null;
		}
	}
}
