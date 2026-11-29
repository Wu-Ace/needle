using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class RescueCameraEnvironment : MonoBehaviour
	{
		public readonly struct FogScope : IDisposable
		{
			private static readonly int Intensity = Shader.PropertyToID("CZY_FogIntensity");

			private static readonly int Depth = Shader.PropertyToID("CZY_FogDepthMultiplier");

			private static readonly int Height = Shader.PropertyToID("CZY_HeightFogIntensity");

			private readonly float intensity;

			private readonly float depth;

			private readonly float height;

			private readonly float density;

			private readonly float start;

			private readonly float end;

			private readonly bool fog;

			public FogScope(float multiplier, float hazeDistance = 0f)
			{
				multiplier = Mathf.Clamp01(multiplier);
				intensity = Shader.GetGlobalFloat(Intensity);
				depth = Shader.GetGlobalFloat(Depth);
				height = Shader.GetGlobalFloat(Height);
				fog = RenderSettings.fog;
				density = RenderSettings.fogDensity;
				start = RenderSettings.fogStartDistance;
				end = RenderSettings.fogEndDistance;
				Shader.SetGlobalFloat(Intensity, intensity * multiplier);
				Shader.SetGlobalFloat(Depth, depth * multiplier);
				Shader.SetGlobalFloat(Height, height * multiplier);
				RenderSettings.fog = fog && multiplier > 0f;
				RenderSettings.fogDensity = density * multiplier;
				RenderSettings.fogEndDistance = start + Mathf.Max(0.01f, end - start) / Mathf.Max(0.001f, multiplier);
				if (hazeDistance > start)
				{
					RenderSettings.fogEndDistance = Mathf.Max(RenderSettings.fogEndDistance, start + (hazeDistance - start) / 0.6f);
				}
			}

			public void Dispose()
			{
				Shader.SetGlobalFloat(Intensity, intensity);
				Shader.SetGlobalFloat(Depth, depth);
				Shader.SetGlobalFloat(Height, height);
				RenderSettings.fog = fog;
				RenderSettings.fogDensity = density;
				RenderSettings.fogStartDistance = start;
				RenderSettings.fogEndDistance = end;
			}
		}

		private Camera target;

		private HelicopterRescueSettings settings;

		private FogScope? fogScope;

		public static void CopyCameraLook(Camera source, Camera destination)
		{
			UniversalAdditionalCameraData universalAdditionalCameraData = destination.GetUniversalAdditionalCameraData();
			UniversalAdditionalCameraData universalAdditionalCameraData2 = ((source != null) ? source.GetComponent<UniversalAdditionalCameraData>() : null);
			universalAdditionalCameraData.renderType = CameraRenderType.Base;
			universalAdditionalCameraData.renderPostProcessing = universalAdditionalCameraData2 == null || universalAdditionalCameraData2.renderPostProcessing;
			universalAdditionalCameraData.renderShadows = universalAdditionalCameraData2 == null || universalAdditionalCameraData2.renderShadows;
			universalAdditionalCameraData.antialiasing = ((universalAdditionalCameraData2 != null) ? universalAdditionalCameraData2.antialiasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing);
			universalAdditionalCameraData.antialiasingQuality = ((universalAdditionalCameraData2 != null) ? universalAdditionalCameraData2.antialiasingQuality : AntialiasingQuality.High);
			universalAdditionalCameraData.volumeLayerMask = ((universalAdditionalCameraData2 != null) ? universalAdditionalCameraData2.volumeLayerMask : ((LayerMask)1));
			universalAdditionalCameraData.volumeTrigger = ((universalAdditionalCameraData2 != null && universalAdditionalCameraData2.volumeTrigger != null) ? universalAdditionalCameraData2.volumeTrigger : ((source != null) ? source.transform : destination.transform));
			universalAdditionalCameraData.requiresDepthOption = ((universalAdditionalCameraData2 != null) ? universalAdditionalCameraData2.requiresDepthOption : CameraOverrideOption.UsePipelineSettings);
			universalAdditionalCameraData.requiresColorOption = ((universalAdditionalCameraData2 != null) ? universalAdditionalCameraData2.requiresColorOption : CameraOverrideOption.UsePipelineSettings);
			universalAdditionalCameraData.stopNaN = universalAdditionalCameraData2 != null && universalAdditionalCameraData2.stopNaN;
			universalAdditionalCameraData.dithering = universalAdditionalCameraData2 != null && universalAdditionalCameraData2.dithering;
			universalAdditionalCameraData.allowXRRendering = false;
		}

		public void Initialize(Camera source)
		{
			target = GetComponent<Camera>();
			settings = HelicopterRescueSettings.Load();
			CopyCameraLook(source, target);
		}

		private void OnEnable()
		{
			RenderPipelineManager.beginCameraRendering += BeginCamera;
			RenderPipelineManager.endCameraRendering += EndCamera;
		}

		private void BeginCamera(ScriptableRenderContext context, Camera camera)
		{
			if (!(camera != target))
			{
				RestoreSky();
				fogScope = new FogScope((settings != null) ? settings.DepartureFogMultiplier : 0.4f, RescueFinaleBlast.HazeDistance(settings));
			}
		}

		private void EndCamera(ScriptableRenderContext context, Camera camera)
		{
			if (camera == target)
			{
				RestoreSky();
			}
		}

		private void RestoreSky()
		{
			fogScope?.Dispose();
			fogScope = null;
		}

		private void OnDisable()
		{
			RenderPipelineManager.beginCameraRendering -= BeginCamera;
			RenderPipelineManager.endCameraRendering -= EndCamera;
			RestoreSky();
		}
	}
}

