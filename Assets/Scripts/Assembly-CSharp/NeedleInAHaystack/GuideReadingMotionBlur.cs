using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NeedleInAHaystack
{
	internal static class GuideReadingMotionBlur
	{
		private static Camera activeCamera;

		private static MotionBlur activeBlur;

		private static float savedIntensity;

		private static readonly Action<ScriptableRenderContext, Camera> OnEndCameraHandler = OnEndCamera;

		internal static void Apply(Camera camera, MotionBlur blur, bool readingGuide)
		{
			Restore();
			if (readingGuide && !(camera == null) && !(blur == null) && blur.IsActive())
			{
				activeCamera = camera;
				activeBlur = blur;
				savedIntensity = blur.intensity.value;
				blur.intensity.value = 0f;
				RenderPipelineManager.endCameraRendering += OnEndCameraHandler;
			}
		}

		private static void OnEndCamera(ScriptableRenderContext context, Camera camera)
		{
			if (camera == activeCamera)
			{
				Restore();
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		internal static void Restore()
		{
			RenderPipelineManager.endCameraRendering -= OnEndCameraHandler;
			if (activeBlur != null)
			{
				activeBlur.intensity.value = savedIntensity;
			}
			activeCamera = null;
			activeBlur = null;
		}
	}
}
