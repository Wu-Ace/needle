using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class HayDomeOcclusion : IDisposable
	{
		private Material material;

		private Material sourceMaterial;

		private ComputeShader reducer;

		private readonly CommandBuffer commands = new CommandBuffer
		{
			name = "Hay current-frame occlusion depth"
		};

		private static int floatDepthSupport = -1;

		internal RenderTexture Depth { get; private set; }

		internal GraphicsBuffer Pyramid { get; private set; }

		internal Vector4[] Mips { get; } = new Vector4[16];

		internal int MipCount { get; private set; }

		internal Vector2Int Viewport { get; private set; }

		private static bool SupportsFloatDepth
		{
			get
			{
				if (floatDepthSupport < 0)
				{
					floatDepthSupport = (SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RFloat) ? 1 : 0);
				}
				return floatDepthSupport == 1;
			}
		}

		internal static Vector2Int GetScaledViewport(Camera camera)
		{
			UniversalRenderPipelineAsset universalRenderPipelineAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
			float num = ((universalRenderPipelineAsset != null && camera.cameraType == CameraType.Game && Mathf.Abs(universalRenderPipelineAsset.renderScale - 1f) >= 0.05f) ? universalRenderPipelineAsset.renderScale : 1f);
			return new Vector2Int(Mathf.Max(1, (int)((float)camera.pixelWidth * num)), Mathf.Max(1, (int)((float)camera.pixelHeight * num)));
		}

		internal static bool TryGetViewport(Camera camera, out Vector2Int size)
		{
			size = default;
			UniversalRenderPipelineAsset universalRenderPipelineAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
			if (universalRenderPipelineAsset == null || camera.stereoEnabled || camera.allowDynamicResolution || universalRenderPipelineAsset.upscalingFilter >= UpscalingFilterSelection.STP || (camera.allowMSAA && ((camera.targetTexture != null) ? camera.targetTexture.antiAliasing : universalRenderPipelineAsset.msaaSampleCount) > 1))
			{
				return false;
			}
			if (camera.TryGetComponent<UniversalAdditionalCameraData>(out var component) && (component.antialiasing == AntialiasingMode.TemporalAntiAliasing || component.renderType == CameraRenderType.Overlay))
			{
				return false;
			}
			size = GetScaledViewport(camera);
			if (size.x <= 4096 && size.y <= 4096)
			{
				return SupportsFloatDepth;
			}
			return false;
		}

		internal void Build(Camera camera, Vector2Int viewport, Material source, MaterialPropertyBlock properties, GraphicsBuffer indices, int indexCount, int sourceCount, bool quadLod, int stride = 4)
		{
			EnsureResources(viewport, source);
			Viewport = viewport;
			Matrix4x4 worldToCameraMatrix = camera.worldToCameraMatrix;
			Matrix4x4 gPUProjectionMatrix = GL.GetGPUProjectionMatrix(camera.projectionMatrix, renderIntoTexture: true);
			properties.SetVector("_HayDepthCameraPosition", camera.transform.position);
			properties.SetVector("_HayDepthScreenParams", new Vector4(viewport.x, viewport.y, 1f + 1f / (float)viewport.x, 1f + 1f / (float)viewport.y));
			properties.SetMatrix("_HayDepthProjection", gPUProjectionMatrix);
			properties.SetMatrix("_HayDepthViewProjection", gPUProjectionMatrix * worldToCameraMatrix);
			properties.SetMatrix("_HayDepthWorldToView", worldToCameraMatrix);
			properties.SetInt("_HayOccluderStride", stride);
			properties.SetFloat("_HayTriangleMode", (quadLod || indexCount == 6) ? 0f : 1f);
			commands.Clear();
			commands.SetRenderTarget(Depth);
			commands.ClearRenderTarget(clearDepth: true, clearColor: true, new Color(camera.farClipPlane, 0f, 0f, 1f));
			commands.SetViewport(new Rect(0f, 0f, viewport.x, viewport.y));
			commands.DrawProcedural(indices, Matrix4x4.identity, material, 0, MeshTopology.Triangles, quadLod ? 6 : indexCount, (sourceCount + stride - 1) / stride, properties);
			int kernelIndex = reducer.FindKernel("ReduceDepth");
			commands.SetComputeTextureParam(reducer, kernelIndex, "_HayDepthSource", Depth);
			commands.SetComputeBufferParam(reducer, kernelIndex, "_HayDepthPyramid", Pyramid);
			for (int i = 1; i < MipCount; i++)
			{
				Vector4 val = Mips[i - 1];
				val.w = ((i == 1) ? 1f : 0f);
				commands.SetComputeVectorParam(reducer, "_HaySourceMip", val);
				commands.SetComputeVectorParam(reducer, "_HayDestinationMip", Mips[i]);
				commands.DispatchCompute(reducer, kernelIndex, ((int)Mips[i].x + 7) / 8, ((int)Mips[i].y + 7) / 8, 1);
			}
			commands.SetRenderTarget((camera.targetTexture != null) ? new RenderTargetIdentifier(camera.targetTexture) : new RenderTargetIdentifier(BuiltinRenderTextureType.CameraTarget));
			commands.SetViewport(camera.pixelRect);
			Graphics.ExecuteCommandBuffer(commands);
		}

		private void EnsureResources(Vector2Int viewport, Material source)
		{
			if (material == null || sourceMaterial != source)
			{
				Release(material);
				sourceMaterial = source;
				material = new Material(source)
				{
					name = "Hay actual-ribbon occluders",
					hideFlags = HideFlags.HideAndDontSave
				};
				material.EnableKeyword("_HAY_CACHED_STRANDS");
				material.DisableKeyword("_HAY_FILTERED_STRANDS");
				material.EnableKeyword("_HAY_DEPTH_ONLY");
			}
			if (reducer == null)
			{
				reducer = UnityEngine.Object.Instantiate(Resources.Load<ComputeShader>("HayDepthPyramid"));
			}
			int num = Mathf.NextPowerOfTwo(viewport.x);
			int num2 = Mathf.NextPowerOfTwo(viewport.y);
			if (!(Depth != null) || Depth.width != num || Depth.height != num2)
			{
				ReleaseDepth();
				Depth = new RenderTexture(num, num2, 32, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear)
				{
					name = "Hay real-strand depth",
					hideFlags = HideFlags.HideAndDontSave,
					filterMode = FilterMode.Point,
					antiAliasing = 1
				};
				if (!Depth.Create())
				{
					throw new InvalidOperationException("Could not create hay occlusion depth target.");
				}
				Mips[0] = new Vector4(num, num2, 0f, 0f);
				MipCount = 1;
				int num3 = 0;
				while (num > 1 || num2 > 1)
				{
					num = Mathf.Max(1, num / 2);
					num2 = Mathf.Max(1, num2 / 2);
					Mips[MipCount++] = new Vector4(num, num2, num3, 0f);
					num3 += num * num2;
				}
				Pyramid = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Mathf.Max(1, num3), 4);
			}
		}

		private void ReleaseDepth()
		{
			if (Depth != null)
			{
				Depth.Release();
				Release(Depth);
				Depth = null;
			}
			Pyramid?.Dispose();
			Pyramid = null;
		}

		public void Dispose()
		{
			ReleaseDepth();
			Release(material);
			Release(reducer);
			commands.Dispose();
		}

		private static void Release(UnityEngine.Object value)
		{
			if (!(value == null))
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(value);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(value);
				}
			}
		}
	}
}
