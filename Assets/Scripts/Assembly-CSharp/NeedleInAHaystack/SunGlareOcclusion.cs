using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[ExecuteAlways]
	[DisallowMultipleComponent]
	[DefaultExecutionOrder(20001)]
	public sealed class SunGlareOcclusion : MonoBehaviour
	{
		private struct CameraVisibilityState
		{
			public int cameraId;

			public int lastRenderedFrame;

			public float lastSampleTime;

			public float visibility;

			public bool initialized;
		}

		private const int CameraStateCapacity = 8;

		private const float MinimumProbeDistance = 250f;

		private const float ProbeOriginPadding = 0.03f;

		private const float OcclusionFadeSeconds = 0.08f;

		private const float RevealFadeSeconds = 0.16f;

		private readonly CameraVisibilityState[] cameraStates = new CameraVisibilityState[8];

		private LensFlareComponentSRP flare;

		private float unoccludedIntensity;

		private bool renderingCamera;

		public static SunGlareOcclusion Ensure(LensFlareComponentSRP configuredFlare, float configuredUnoccludedIntensity)
		{
			if (configuredFlare == null)
			{
				return null;
			}
			SunGlareOcclusion sunGlareOcclusion = configuredFlare.GetComponent<SunGlareOcclusion>();
			if (sunGlareOcclusion == null)
			{
				sunGlareOcclusion = configuredFlare.gameObject.AddComponent<SunGlareOcclusion>();
			}
			sunGlareOcclusion.Configure(configuredFlare, configuredUnoccludedIntensity);
			return sunGlareOcclusion;
		}

		public void Configure(LensFlareComponentSRP configuredFlare, float configuredUnoccludedIntensity)
		{
			flare = configuredFlare;
			unoccludedIntensity = Mathf.Max(0f, configuredUnoccludedIntensity);
			flare.useOcclusion = true;
			flare.allowOffScreen = false;
			if (!renderingCamera)
			{
				flare.intensity = unoccludedIntensity;
			}
		}

		private void OnEnable()
		{
			RenderPipelineManager.beginCameraRendering += HandleBeginCameraRendering;
			RenderPipelineManager.endCameraRendering += HandleEndCameraRendering;
		}

		private void OnDisable()
		{
			RenderPipelineManager.beginCameraRendering -= HandleBeginCameraRendering;
			RenderPipelineManager.endCameraRendering -= HandleEndCameraRendering;
			renderingCamera = false;
			if (flare != null)
			{
				flare.intensity = unoccludedIntensity;
			}
		}

		private void HandleBeginCameraRendering(ScriptableRenderContext context, Camera renderingCameraSource)
		{
			if (!(flare == null) && !(renderingCameraSource == null) && renderingCameraSource.isActiveAndEnabled)
			{
				CameraType cameraType = renderingCameraSource.cameraType;
				if (cameraType == CameraType.Game || cameraType == CameraType.SceneView)
				{
					float num = ResolveSmoothedVisibility(renderingCameraSource);
					renderingCamera = true;
					flare.intensity = unoccludedIntensity * num;
				}
			}
		}

		private void HandleEndCameraRendering(ScriptableRenderContext context, Camera renderingCameraSource)
		{
			if (renderingCamera && !(flare == null))
			{
				renderingCamera = false;
				flare.intensity = unoccludedIntensity;
			}
		}

		private float ResolveSmoothedVisibility(Camera camera)
		{
			int num = ResolveCameraStateSlot(camera.GetInstanceID());
			CameraVisibilityState cameraVisibilityState = cameraStates[num];
			bool flag = IsSunBlocked(camera, -base.transform.forward, -5);
			float realtimeSinceStartup = Time.realtimeSinceStartup;
			if (!cameraVisibilityState.initialized)
			{
				cameraVisibilityState.visibility = (flag ? 0f : 1f);
				cameraVisibilityState.initialized = true;
			}
			else if (cameraVisibilityState.lastRenderedFrame != Time.frameCount)
			{
				float num2 = Mathf.Clamp(realtimeSinceStartup - cameraVisibilityState.lastSampleTime, 0f, 0.1f);
				float num3 = (flag ? 0.08f : 0.16f);
				cameraVisibilityState.visibility = Mathf.MoveTowards(cameraVisibilityState.visibility, flag ? 0f : 1f, num2 / num3);
			}
			cameraVisibilityState.cameraId = camera.GetInstanceID();
			cameraVisibilityState.lastRenderedFrame = Time.frameCount;
			cameraVisibilityState.lastSampleTime = realtimeSinceStartup;
			cameraStates[num] = cameraVisibilityState;
			return cameraVisibilityState.visibility;
		}

		private int ResolveCameraStateSlot(int cameraId)
		{
			int num = 0;
			int num2 = int.MaxValue;
			for (int i = 0; i < cameraStates.Length; i++)
			{
				CameraVisibilityState cameraVisibilityState = cameraStates[i];
				if (cameraVisibilityState.initialized && cameraVisibilityState.cameraId == cameraId)
				{
					return i;
				}
				if (!cameraVisibilityState.initialized)
				{
					return i;
				}
				if (cameraVisibilityState.lastRenderedFrame < num2)
				{
					num2 = cameraVisibilityState.lastRenderedFrame;
					num = i;
				}
			}
			cameraStates[num] = default;
			return num;
		}

		public static bool IsSunBlocked(Camera camera, Vector3 sunDirection, int layerMask)
		{
			if (camera == null || sunDirection.sqrMagnitude < 0.0001f)
			{
				return false;
			}
			Vector3 normalized = sunDirection.normalized;
			float num = Mathf.Max(0.03f, camera.nearClipPlane + 0.03f);
			Vector3 vector = camera.transform.position + normalized * num;
			float num2 = Mathf.Max(250f, camera.farClipPlane);
			if (Physics.Raycast(vector, normalized, num2, layerMask, QueryTriggerInteraction.Ignore))
			{
				return true;
			}
			return Physics.Raycast(vector + normalized * num2, -normalized, num2, layerMask, QueryTriggerInteraction.Ignore);
		}
	}
}
