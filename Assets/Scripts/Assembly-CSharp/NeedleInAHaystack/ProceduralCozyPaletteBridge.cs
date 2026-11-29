using System;
using System.Collections.Generic;
using DistantLands.Cozy;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[ExecuteAlways]
	[DefaultExecutionOrder(20000)]
	[DisallowMultipleComponent]
	internal sealed class ProceduralCozyPaletteBridge : MonoBehaviour
	{
		private CozyWeather weather;

		private ProceduralBiomeProfile biome;

		private ProceduralCampaignLevel level;

		private Vector2 heroDirection;

		private NetworkLevelTimer levelTimer;

		private LensFlareComponentSRP sunFlare;

		private float authoredFlareIntensity = -1f;

		private float nextTimerSearchTime;

		private readonly List<Material> dressingMaterials = new List<Material>();

		private float dressingSearchDeadline;

		private float appliedDressingNight = -1f;

		private Renderer hiddenCloudRenderer;

		private float shownDayClouds = -1f;

		private bool originalCloudForcedOff;

		private WeatherStormPresentation stormPresentation;

		private float nextStormSearchAt;

		public void Configure(CozyWeather configuredWeather, ProceduralBiomeProfile configuredBiome, uint contentSeed)
		{
			weather = configuredWeather;
			biome = configuredBiome;
			level = GetComponentInParent<ProceduralCampaignLevel>();
			if (level == null)
			{
				level = ProceduralCampaignLevel.FindForScene(this);
			}
			heroDirection = ProceduralCampaignLevel.GetHeroLandformDirection(contentSeed);
			if (weather != null)
			{
				weather.SetStyle(CozyWeather.FogStyle.off);
			}
			dressingMaterials.Clear();
			appliedDressingNight = -1f;
			dressingSearchDeadline = Time.realtimeSinceStartup + 30f;
			ApplyPalette();
		}

		private void LateUpdate()
		{
			ApplyPalette();
		}

		private float ResolveNightAmount()
		{
			_ = NeedleGameMode.ProjectEnabled;
			if (ProceduralCampaignLevel.NightDebugOverride >= 0f)
			{
				return Mathf.Clamp01(ProceduralCampaignLevel.NightDebugOverride);
			}
			if (!Application.isPlaying)
			{
				return 0f;
			}
			if (levelTimer == null && Time.unscaledTime >= nextTimerSearchTime)
			{
				nextTimerSearchTime = Time.unscaledTime + 2f;
				levelTimer = UnityEngine.Object.FindFirstObjectByType<NetworkLevelTimer>();
			}
			HaystackDirector haystackDirector = (NeedleGameMode.ProjectEnabled ? HaystackDirector.ActiveLocalDirector : null);
			if (haystackDirector != null && haystackDirector.IsSpawned)
			{
				return haystackDirector.DailyNightAmount;
			}
			if (!(levelTimer != null))
			{
				return 0f;
			}
			return RunClock.NightAmount(levelTimer.ElapsedSeconds);
		}

		private void ApplyPalette()
		{
			if (weather == null || biome == null)
			{
				return;
			}
			float num = (ProceduralCampaignLevel.CurrentNightAmount = ResolveNightAmount());
			float num3 = ProceduralCampaignLevel.DayCloudAmount(num);
			shownDayClouds = ((shownDayClouds < 0f) ? num3 : Mathf.MoveTowards(shownDayClouds, num3, Time.unscaledDeltaTime / 8f));
			float num4 = shownDayClouds;
			ApplyNightCloudVisibility(weather.cloudMesh, num, num4);
			float num5 = Mathf.Sin(num * MathF.PI);
			OutdoorWindField.GlobalNightStrength = num;
			Color a = Color.Lerp(biome.SkyColor, new Color(0.16f, 0.52f, 0.94f), 0.42f);
			Color a2 = Color.Lerp(biome.HorizonColor, new Color(0.88f, 0.83f, 0.72f), 0.24f);
			a = Color.Lerp(a, new Color(0.02f, 0.028f, 0.065f), num);
			a2 = Color.Lerp(a2, new Color(0.048f, 0.055f, 0.095f), num);
			a2 = Color.Lerp(a2, new Color(0.98f, 0.55f, 0.28f), num5 * 0.45f);
			Color a3 = Color.Lerp(biome.FogColor, a2, 0.36f);
			a3 = Color.Lerp(a3, new Color(0.035f, 0.045f, 0.08f), num);
			weather.handleSceneLighting = true;
			weather.skyZenithColor = a;
			weather.skyHorizonColor = a2;
			Color a4 = Color.Lerp(new Color(1f, 0.79f, 0.61f), new Color(0.6f, 0.68f, 0.9f), num);
			a4 = Color.Lerp(a4, new Color(1f, 0.5f, 0.28f), num5 * 0.5f);
			Color a5 = Color.Lerp(new Color(1f, 0.88f, 0.68f), new Color(0.82f, 0.86f, 0.98f), num);
			weather.sunlightColor = a4;
			weather.sunColor = Color.Lerp(a5, new Color(1f, 0.62f, 0.34f), num5 * 0.55f);
			weather.ambientLightZenithColor = Color.Lerp(Color.Lerp(a, new Color(0.46f, 0.7f, 1f), 0.52f * (1f - num * 0.75f)), ProceduralCampaignLevel.NightAmbientSky, num);
			weather.ambientLightHorizonColor = Color.Lerp(Color.Lerp(a2, new Color(0.7f, 0.82f, 0.98f), 0.45f * (1f - num * 0.75f)), ProceduralCampaignLevel.NightAmbientHorizon, num);
			weather.ambientLightMultiplier = Mathf.Lerp(0.84f, 0.6f, num);
			weather.cloudColor = Color.Lerp(new Color(0.78f, 0.85f, 0.91f), new Color(0.15f, 0.16f, 0.22f), num);
			Color a6 = Color.Lerp(new Color(1f, 0.94f, 0.82f), new Color(0.5f, 0.55f, 0.68f), num);
			weather.cloudHighlightColor = Color.Lerp(a6, new Color(1f, 0.6f, 0.32f), num5 * 0.5f);
			weather.highAltitudeCloudColor = Color.Lerp(new Color(0.94f, 0.96f, 1f), new Color(0.2f, 0.22f, 0.3f), num);
			weather.fogColor1 = Color.Lerp(a3, a, 0.08f);
			weather.fogColor2 = Color.Lerp(a3, a2, 0.22f);
			weather.fogColor3 = Color.Lerp(a3, a2, 0.42f);
			weather.fogColor4 = Color.Lerp(a3, a2, 0.62f);
			weather.fogColor5 = Color.Lerp(a3, Color.white, 0.28f);
			weather.fogStart1 = 78f;
			weather.fogStart2 = 130f;
			weather.fogStart3 = 200f;
			weather.fogStart4 = 270f;
			weather.fogDensityMultiplier = 0f;
			weather.fogVariationAmount = 0.1f;
			weather.fogVariationScale = 18f;
			weather.fogVariationDistance = 130f;
			weather.heightFogIntensity = 0.12f;
			weather.heightFogDistance = 180f;
			weather.heightFogTransition = 42f;
			weather.heightFogColor = a3;
			weather.sunSize = Mathf.Lerp(1.65f, 0f, Mathf.Clamp01(num * 1.45f));
			weather.sunFalloff = 25f;
			Color a7 = Color.Lerp(new Color(1.08f, 0.72f, 0.42f, 1f), new Color(0.4f, 0.46f, 0.66f, 1f), num);
			a7 = Color.Lerp(a7, new Color(1.25f, 0.55f, 0.28f, 1f), num5 * 0.5f);
			weather.lightScatteringColor = Color.Lerp(a7, Color.black, num);
			weather.lightScatteringPosition = 0.18f;
			weather.lightScatteringHeight = 0.22f;
			weather.cumulus = 0.075f * num4;
			weather.altocumulus = 0f;
			weather.cirrus = 0f;
			weather.cirrostratus = 0f;
			weather.chemtrails = 0f;
			weather.nimbus = 0f;
			weather.cloudMainScale = 155f;
			weather.cloudDetailScale = 2f;
			weather.cloudDetailAmount = 0.06f;
			weather.cloudCohesion = 2.4f;
			weather.cloudSunHighlightFalloff = 28f;
			weather.cloudThickness = 1.55f;
			weather.shadowDistance = 0.12f;
			weather.spherize = 0.48f;
			Color a8 = Color.Lerp(new Color(0.96f, 0.97f, 0.94f, 1f), new Color(0.13f, 0.15f, 0.23f, 1f), num);
			weather.cloudTextureColor = Color.Lerp(a8, new Color(0.98f, 0.62f, 0.38f, 1f), num5 * 0.35f);
			if (num4 < 1f)
			{
				Color a9 = Color.Lerp(a2, a, 0.5f);
				weather.cloudColor = Color.Lerp(a9, weather.cloudColor, num4);
				weather.cloudHighlightColor = Color.Lerp(a9, weather.cloudHighlightColor, num4);
				weather.highAltitudeCloudColor = Color.Lerp(a9, weather.highAltitudeCloudColor, num4);
				Color cloudTextureColor = Color.Lerp(a9, weather.cloudTextureColor, num4);
				cloudTextureColor.a = 1f;
				weather.cloudTextureColor = cloudTextureColor;
			}
			float num6 = Mathf.Clamp01((num - 0.45f) / 0.4f);
			weather.starColor = new Color(0.82f, 0.88f, 1f, num6);
			weather.galaxyIntensity = num6 * 0.38f;
			weather.galaxy1Color = new Color(0.3f, 0.38f, 0.62f, num6 * 0.45f);
			weather.galaxy2Color = new Color(0.46f, 0.32f, 0.58f, num6 * 0.35f);
			weather.galaxy3Color = new Color(0.22f, 0.3f, 0.52f, num6 * 0.3f);
			if (weather.sunLight != null)
			{
				weather.sunLight.intensity = Mathf.Lerp(1.86f, 0.46f, num);
				weather.sunLight.shadows = LightShadows.Soft;
				weather.sunLight.shadowStrength = Mathf.Lerp(0.58f, 0.44f, num);
				if (sunFlare == null)
				{
					sunFlare = weather.sunLight.GetComponent<LensFlareComponentSRP>();
				}
				if (sunFlare != null)
				{
					if (authoredFlareIntensity < 0f)
					{
						authoredFlareIntensity = sunFlare.intensity;
					}
					float configuredUnoccludedIntensity = authoredFlareIntensity * Mathf.Clamp01(1f - num * 1.6f);
					SunGlareOcclusion.Ensure(sunFlare, configuredUnoccludedIntensity);
				}
			}
			weather.UpdateShaderVariables();
			if (weather.sunTransform != null)
			{
				float t = Mathf.Clamp01(num / 0.55f);
				float t2 = Mathf.Clamp01((num - 0.55f) / 0.45f);
				float y = Mathf.Lerp(Mathf.Lerp(-0.72f, -0.16f, t), -0.52f, t2);
				Vector3 vector = new Vector3(0f - heroDirection.x, y, 0f - heroDirection.y);
				weather.sunTransform.rotation = Quaternion.LookRotation(vector.normalized, Vector3.up);
				Shader.SetGlobalVector("CZY_SunDirection", -weather.sunTransform.forward);
			}
			if (weather.sunLight != null)
			{
				weather.sunLight.enabled = true;
				RenderSettings.sun = weather.sunLight;
			}
			RenderSettings.fogColor = Color.Lerp(biome.FogColor, ProceduralCampaignLevel.NightFogColor, num);
			TintDressing(num);
		}

		private void TintDressing(float night)
		{
			if (Mathf.Abs(night - appliedDressingNight) < 0.003f)
			{
				return;
			}
			if (dressingMaterials.Count == 0)
			{
				if (!Application.isPlaying || level == null || Time.realtimeSinceStartup > dressingSearchDeadline)
				{
					return;
				}
				CollectDressingMaterials(level.WorldEdgeRoot);
				Transform transform = level.transform.Find("Horizon Mountains");
				if (transform == null)
				{
					transform = level.transform.Find("Baked Procedural World (Generated)/Horizon Mountains");
				}
				CollectDressingMaterials(transform);
				if (dressingMaterials.Count == 0)
				{
					return;
				}
			}
			appliedDressingNight = night;
			Color color = Color.Lerp(Color.white, new Color(0.19f, 0.25f, 0.43f), night);
			for (int i = 0; i < dressingMaterials.Count; i++)
			{
				if (dressingMaterials[i] != null)
				{
					dressingMaterials[i].color = color;
				}
			}
		}

		private void CollectDressingMaterials(Transform root)
		{
			if (root == null)
			{
				return;
			}
			Renderer[] componentsInChildren = root.GetComponentsInChildren<Renderer>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				Material sharedMaterial = componentsInChildren[i].sharedMaterial;
				if (sharedMaterial != null && !dressingMaterials.Contains(sharedMaterial))
				{
					dressingMaterials.Add(sharedMaterial);
				}
			}
		}

		private void ApplyNightCloudVisibility(Renderer cloudRenderer, float night, float dayClouds)
		{
			bool flag = night >= 0.85f || (dayClouds <= 0.001f && !StormCloudsShowing());
			if (hiddenCloudRenderer != null && (hiddenCloudRenderer != cloudRenderer || !flag))
			{
				RestoreNightCloudVisibility();
			}
			if (flag && !(cloudRenderer == null))
			{
				if (hiddenCloudRenderer == null)
				{
					hiddenCloudRenderer = cloudRenderer;
					originalCloudForcedOff = cloudRenderer.forceRenderingOff;
				}
				cloudRenderer.forceRenderingOff = true;
			}
		}

		private bool StormCloudsShowing()
		{
			if (stormPresentation == null && Time.realtimeSinceStartup >= nextStormSearchAt)
			{
				nextStormSearchAt = Time.realtimeSinceStartup + 1f;
				stormPresentation = UnityEngine.Object.FindFirstObjectByType<WeatherStormPresentation>();
			}
			if (stormPresentation != null)
			{
				return stormPresentation.CurrentAmount > 0.001f;
			}
			return false;
		}

		private void RestoreNightCloudVisibility()
		{
			if (hiddenCloudRenderer != null)
			{
				hiddenCloudRenderer.forceRenderingOff = originalCloudForcedOff;
			}
			hiddenCloudRenderer = null;
		}

		private void OnDisable()
		{
			RestoreNightCloudVisibility();
		}
	}
}
