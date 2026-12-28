using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace NeedleInAHaystack
{
	[DisallowMultipleRendererFeature(null)]
	public sealed class InteractionOutlineRendererFeature : ScriptableRendererFeature
	{
		private sealed class OutlinePass : ScriptableRenderPass
		{
			private sealed class MaskPassData
			{
				public Material material;

				public Renderer[] renderers;

				public int rendererCount;

				public int shaderPass;
			}

			private sealed class CompositePassData
			{
				public Material material;

				public TextureHandle mask;

				public int shaderPass;
			}

			private static readonly int MaskTextureId = Shader.PropertyToID("_InteractionOutlineMask");

			private static readonly int MaskTexelSizeId = Shader.PropertyToID("_InteractionOutlineMask_TexelSize");

			private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");

			private static readonly int OutlinePixelsId = Shader.PropertyToID("_OutlinePixels");

			private Renderer[] renderers = new Renderer[16];

			private int rendererCount;

			private Material material;

			private Color color;

			private float width;

			private readonly int maskShaderPass;

			private readonly int compositeShaderPass;

			private readonly float referenceHeight;

			private readonly GraphicsFormat maskFormat;

			private readonly bool readsSceneDepth;

			public OutlinePass(Material material, int maskShaderPass = 0, int compositeShaderPass = 1, float referenceHeight = 0f, GraphicsFormat maskFormat = GraphicsFormat.R8_UNorm, bool readsSceneDepth = false)
			{
				this.material = material;
				this.maskShaderPass = maskShaderPass;
				this.compositeShaderPass = compositeShaderPass;
				this.referenceHeight = referenceHeight;
				this.maskFormat = maskFormat;
				this.readsSceneDepth = readsSceneDepth;
			}

			public void Setup(IReadOnlyList<Renderer> selected, Color outlineColor, float outlineWidth)
			{
				rendererCount = 0;
				int num = selected?.Count ?? 0;
				EnsureRendererCapacity(num);
				for (int i = 0; i < num; i++)
				{
					Renderer renderer = selected[i];
					if (renderer != null)
					{
						renderers[rendererCount++] = renderer;
					}
				}
				color = outlineColor;
				width = Mathf.Clamp(outlineWidth, 1f, 8f);
			}

			private void EnsureRendererCapacity(int required)
			{
				if (required > renderers.Length)
				{
					int newSize = Mathf.NextPowerOfTwo(required);
					Array.Resize(ref renderers, newSize);
				}
			}

			public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
			{
				if (material == null || rendererCount == 0)
				{
					return;
				}
				UniversalResourceData universalResourceData = frameData.Get<UniversalResourceData>();
				TextureDesc desc = universalResourceData.activeColorTexture.GetDescriptor(renderGraph);
				desc.name = "_InteractionOutlineMask";
				desc.clearBuffer = true;
				desc.clearColor = Color.clear;
				desc.depthBufferBits = DepthBits.None;
				desc.colorFormat = maskFormat;
				desc.filterMode = FilterMode.Point;
				TextureHandle textureHandle = renderGraph.CreateTexture(in desc);
				MaskPassData passData;
				using (IRasterRenderGraphBuilder rasterRenderGraphBuilder = renderGraph.AddRasterRenderPass<MaskPassData>("Interaction Outline Mask", out passData, "D:\\Unity Projects\\Needle in a Haystack\\Assets\\NeedleInAHaystack\\Runtime\\Interaction\\InteractionOutlineRendererFeature.cs", 137))
				{
					passData.material = material;
					passData.renderers = renderers;
					passData.rendererCount = rendererCount;
					passData.shaderPass = maskShaderPass;
					rasterRenderGraphBuilder.SetRenderAttachment(textureHandle, 0);
					rasterRenderGraphBuilder.AllowPassCulling(value: false);
					rasterRenderGraphBuilder.SetRenderFunc<MaskPassData>(RenderMaskPass);
				}
				material.SetColor(OutlineColorId, color);
				material.SetFloat(OutlinePixelsId, (referenceHeight > 0f) ? Mathf.Clamp(width * (float)desc.height / referenceHeight, 1f, 8f) : width);
				material.SetVector(MaskTexelSizeId, new Vector4(1f / (float)Mathf.Max(1, desc.width), 1f / (float)Mathf.Max(1, desc.height), desc.width, desc.height));
				CompositePassData passData2;
				using IRasterRenderGraphBuilder rasterRenderGraphBuilder2 = renderGraph.AddRasterRenderPass<CompositePassData>("Interaction Outline Composite", out passData2, "D:\\Unity Projects\\Needle in a Haystack\\Assets\\NeedleInAHaystack\\Runtime\\Interaction\\InteractionOutlineRendererFeature.cs", 156);
				passData2.material = material;
				passData2.mask = textureHandle;
				passData2.shaderPass = compositeShaderPass;
				rasterRenderGraphBuilder2.UseTexture(in textureHandle);
				if (readsSceneDepth && universalResourceData.cameraDepthTexture.IsValid())
				{
					rasterRenderGraphBuilder2.UseTexture(universalResourceData.cameraDepthTexture);
				}
				rasterRenderGraphBuilder2.SetRenderAttachment(universalResourceData.activeColorTexture, 0);
				rasterRenderGraphBuilder2.AllowPassCulling(value: false);
				rasterRenderGraphBuilder2.SetRenderFunc((CompositePassData data, RasterGraphContext context) =>
				{
					data.material.SetTexture(MaskTextureId, data.mask);
					Blitter.BlitTexture(context.cmd, data.mask, new Vector4(1f, 1f, 0f, 0f), data.material, data.shaderPass);
				});
			}

			private static void RenderMaskPass(MaskPassData data, RasterGraphContext context)
			{
				for (int i = 0; i < data.rendererCount; i++)
				{
					Renderer renderer = data.renderers[i];
					if (!(renderer == null) && renderer.enabled && !renderer.forceRenderingOff)
					{
						int num = ResolveSubmeshCount(renderer);
						for (int j = 0; j < num; j++)
						{
							context.cmd.DrawRenderer(renderer, data.material, j, data.shaderPass);
						}
					}
				}
			}

			private static int ResolveSubmeshCount(Renderer renderer)
			{
				if (renderer is SkinnedMeshRenderer skinnedMeshRenderer && skinnedMeshRenderer.sharedMesh != null)
				{
					return Mathf.Max(1, skinnedMeshRenderer.sharedMesh.subMeshCount);
				}
				MeshFilter component = renderer.GetComponent<MeshFilter>();
				if (!(component != null) || !(component.sharedMesh != null))
				{
					return 1;
				}
				return Mathf.Max(1, component.sharedMesh.subMeshCount);
			}
		}

		[SerializeField]
		private Material outlineMaterial;

		private OutlinePass pass;

		private OutlinePass crewPass;

		private OutlinePass flaggedPass;

		private Material crewMaterial;

		private Material flaggedMaterial;

		public void Configure(Material material)
		{
			outlineMaterial = material;
			Create();
		}

		public override void Create()
		{
			CoreUtils.Destroy(crewMaterial);
			CoreUtils.Destroy(flaggedMaterial);
			crewMaterial = ((outlineMaterial != null) ? new Material(outlineMaterial)
			{
				hideFlags = HideFlags.HideAndDontSave
			} : null);
			flaggedMaterial = ((outlineMaterial != null) ? new Material(outlineMaterial)
			{
				hideFlags = HideFlags.HideAndDontSave
			} : null);
			flaggedPass = new OutlinePass(flaggedMaterial, 0, 1, 1080f)
			{
				renderPassEvent = RenderPassEvent.AfterRenderingTransparents
			};
			crewPass = new OutlinePass(crewMaterial, 3, 2, 1080f, GraphicsFormat.R16G16_SFloat, readsSceneDepth: true)
			{
				renderPassEvent = RenderPassEvent.AfterRenderingTransparents
			};
			crewPass.ConfigureInput(ScriptableRenderPassInput.Depth);
			pass = new OutlinePass(outlineMaterial)
			{
				renderPassEvent = RenderPassEvent.AfterRenderingTransparents
			};
		}

		public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
		{
			// OutlinePass implements RecordRenderGraph only. The compatibility renderer
			// would invoke the empty Execute fallback and log a stack trace every frame.
			if (GraphicsSettings.TryGetRenderPipelineSettings<RenderGraphSettings>(out var settings) && settings.enableRenderCompatibilityMode)
			{
				return;
			}
			Camera camera = renderingData.cameraData.camera;
			if (!(outlineMaterial == null) && !FilmCameraController.IsActive)
			{
				if (OccludedCrewOutline.TryGet(camera, out var result))
				{
					crewPass.Setup(result, new Color(1f, 1f, 1f, 0.9f), 1.5f);
					renderer.EnqueuePass(crewPass);
				}
				if (flaggedMaterial != null && FlaggedStructureOutline.TryGet(camera, out var result2, out var color))
				{
					flaggedPass.Setup(result2, color, 3f);
					renderer.EnqueuePass(flaggedPass);
				}
				Color color2;
				int width;
				if (HayStrandHoverVisual.TryGetMeshSelection(camera, out var renderers))
				{
					color2 = Color.white;
					width = 2;
				}
				else if (!InteractionOutlineController.TryGetSelection(camera, out renderers, out color2, out width))
				{
					return;
				}
				pass.Setup(renderers, color2, width);
				renderer.EnqueuePass(pass);
			}
		}

		protected override void Dispose(bool disposing)
		{
			CoreUtils.Destroy(crewMaterial);
			CoreUtils.Destroy(flaggedMaterial);
		}
	}
}
