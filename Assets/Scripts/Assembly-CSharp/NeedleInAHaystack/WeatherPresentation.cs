using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class WeatherPresentation : MonoBehaviour
	{
		private VefectsWindPresentation vefectsWind;

		private WeatherPuddlePresentation puddles;

		private WeatherStormPresentation storm;

		private VanAnemometer anemometer;

		private WorldAtmospherePolish atmospherePolish;

		private float latchedStormGrade;
        private float farmWeatherTime;
        private int lastWeatherFrame = -1;
        private int lastThunder = -1;
        private static float WeatherEnvelope(float time,float start,float end)
        {
            return Mathf.SmoothStep(0,1,Mathf.Clamp01((time-start)/3)) *
                Mathf.SmoothStep(0,1,Mathf.Clamp01((end-time)/3));
        }

		private float stormGradeReleaseEligibleAt;

		private TornadoAgent recoveryTornado;

		private CozyWeatherHazardBridge cozyBridge;

		public void ResetAfterCrewRecovery()
		{
			recoveryTornado = TornadoAgent.ActiveTornado;
			ResetForFreshRun();
		}

		private void Awake()
		{
			vefectsWind = GetComponent<VefectsWindPresentation>();
			if (vefectsWind == null)
			{
				vefectsWind = base.gameObject.AddComponent<VefectsWindPresentation>();
			}
			puddles = GetComponent<WeatherPuddlePresentation>();
			if (puddles == null)
			{
				puddles = base.gameObject.AddComponent<WeatherPuddlePresentation>();
			}
			storm = GetComponent<WeatherStormPresentation>();
			if (storm == null)
			{
				storm = base.gameObject.AddComponent<WeatherStormPresentation>();
			}
			atmospherePolish = GetComponent<WorldAtmospherePolish>();
			if (atmospherePolish == null)
			{
				atmospherePolish = base.gameObject.AddComponent<WorldAtmospherePolish>();
			}
			cozyBridge = GetComponent<CozyWeatherHazardBridge>();
			if (cozyBridge == null)
			{
				cozyBridge = base.gameObject.AddComponent<CozyWeatherHazardBridge>();
			}
		}

		public void Apply(WeatherHazardDirector source)
		{
			if (!(source == null))
			{
				TornadoAgent tornadoAgent = TornadoAgent.ActiveTornado;
				if (tornadoAgent != null && tornadoAgent == recoveryTornado)
				{
					tornadoAgent = null;
				}
				float activeTornadoStrength = ((tornadoAgent != null && tornadoAgent.isActiveAndEnabled) ? tornadoAgent.PresentationStrength01 : 0f);
				anemometer?.SetWind(source.CurrentWindStrength, source.WindDirection, activeTornadoStrength);
				atmospherePolish?.Apply(source);
				vefectsWind?.Apply(source, (atmospherePolish != null) ? atmospherePolish.AmbientWeatherMix : 1f);
				float rain = source.CurrentRainStrength;
                float cloud = 0;
                float lightning = 0;
                var farm = Gameplay.HaystackDirector.ActiveLocalDirector;
                if (farm && farm.ClearingFarm)
                {
                    if (lastWeatherFrame != Time.frameCount) farmWeatherTime += Time.deltaTime;
                    lastWeatherFrame = Time.frameCount;
                    float phase = Mathf.Repeat(farmWeatherTime, 115);
                    float drizzle = WeatherEnvelope(phase,22,46);
                    float thunderstorm = WeatherEnvelope(phase,61,86);
                    cloud = Mathf.Max(.48f*WeatherEnvelope(phase,35,70),.87f*thunderstorm);
                    rain = Mathf.Max(rain,.20f*drizzle,.86f*thunderstorm);
                    float beat = Mathf.Repeat(phase-64f,8.5f);
                    if (thunderstorm > .65f && beat < .65f)
                        lightning = .85f*(1f-Mathf.SmoothStep(0f,1f,beat/.65f));
                    int strike = Mathf.FloorToInt(farmWeatherTime / 115)*20 + Mathf.FloorToInt((phase-64f)/8.5f);
                    if(thunderstorm > .65f && beat >= .7f && beat < 1.8f && lastThunder != strike)
                    {
                        lastThunder = strike;
                        var view=Camera.main;
                        if(view) RecoveryGiftSound.Play("weather-thunder",view.transform.position,volume:.45f);
                    }
                }
                puddles?.SetRainStrength(rain);
				float warningGrade = (source.CombinedStormWarningActive ? (source.CombinedStormWarningProgress01 * 0.48f) : 0f);
				float activeGrade = (source.CombinedStormActive ? Mathf.Lerp(0.48f, 1f, source.CurrentRainStrength) : 0f);
				bool flag = tornadoAgent != null && tornadoAgent.isActiveAndEnabled;
				if ((source.CombinedStormWarningActive || source.CombinedStormActive) | flag)
				{
					stormGradeReleaseEligibleAt = Time.unscaledTime + 0.75f;
				}
				latchedStormGrade = ResolveOrderedStormGrade(latchedStormGrade, source.CombinedStormWarningActive, warningGrade, source.CombinedStormActive, activeGrade, flag || Time.unscaledTime < stormGradeReleaseEligibleAt);
				storm?.SetWeatherStrength(Mathf.Max(cloud, rain, latchedStormGrade), source.CurrentWindStrength);
                if(storm) storm.Lightning = lightning;
				cozyBridge?.Apply(source,rain);
			}
		}

		internal static float ResolveOrderedStormGrade(float previousGrade, bool warningActive, float warningGrade, bool stormActive, float activeGrade, bool tornadoPresent)
		{
			float num = Mathf.Clamp01(previousGrade);
			if (warningActive | stormActive)
			{
				return Mathf.Max(num, Mathf.Clamp01(Mathf.Max(warningGrade, activeGrade)));
			}
			if (!tornadoPresent)
			{
				return 0f;
			}
			return num;
		}

		public void ResetForFreshRun()
		{
			vefectsWind?.ResetImmediately();
			puddles?.ResetImmediately();
			storm?.ResetImmediately();
			anemometer?.ResetImmediately();
			atmospherePolish?.ResetImmediately();
			latchedStormGrade = 0f;
			stormGradeReleaseEligibleAt = 0f;
			cozyBridge?.ResetImmediately();
		}
	}
}
