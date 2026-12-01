using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace NeedleInAHaystack
{
	public sealed class OwnerViewmodelRendererFeature : ScriptableRendererFeature
	{
		[Serializable]
		public sealed class Settings
		{
			public LayerMask layerMask = -1879048192;

			public RenderPassEvent passEvent = RenderPassEvent.BeforeRenderingPostProcessing;
		}

		private sealed class OwnerViewmodelPass : ScriptableRenderPass
		{
			private sealed class PassData
			{
				public RendererListHandle opaqueRendererList;

				public RendererListHandle transparentRendererList;

				public bool clearWorldDepth;
			}

			private static readonly int OwnerPassId = Shader.PropertyToID("_NeedleOwnerViewmodelPass");

			private static readonly List<ShaderTagId> ShaderTags = new List<ShaderTagId>
			{
				new ShaderTagId("UniversalForward"),
				new ShaderTagId("UniversalForwardOnly"),
				new ShaderTagId("SRPDefaultUnlit")
			};

			private readonly ProfilingSampler sampler = new ProfilingSampler("Owner Viewmodel");

			private FilteringSettings opaqueFilteringSettings;

			private FilteringSettings transparentFilteringSettings;

			private RenderStateBlock renderStateBlock;

			private bool clearWorldDepth;

			public OwnerViewmodelPass()
			{
				opaqueFilteringSettings = new FilteringSettings(RenderQueueRange.opaque);
				transparentFilteringSettings = new FilteringSettings(RenderQueueRange.transparent);
				renderStateBlock = new RenderStateBlock(RenderStateMask.Depth)
				{
					depthState = new DepthState(writeEnabled: true, CompareFunction.LessEqual)
				};
			}

			public void Setup(LayerMask layerMask, bool shouldClearWorldDepth, uint renderingLayers = uint.MaxValue)
			{
				opaqueFilteringSettings.layerMask = layerMask;
				transparentFilteringSettings.layerMask = layerMask;
                opaqueFilteringSettings.renderingLayerMask = renderingLayers;
                transparentFilteringSettings.renderingLayerMask = renderingLayers;
				clearWorldDepth = shouldClearWorldDepth;
			}

			public override void OnCameraSetup(CommandBuffer commandBuffer, ref RenderingData renderingData)
			{
				ConfigureClear(clearWorldDepth ? ClearFlag.Depth : ClearFlag.None, Color.clear);
			}

			public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
			{
				if (!renderingData.cameraData.isPreviewCamera)
				{
					DrawingSettings drawingSettings = CreateDrawingSettings(ShaderTags, ref renderingData, SortingCriteria.CommonOpaque);
					DrawingSettings drawingSettings2 = CreateDrawingSettings(ShaderTags, ref renderingData, SortingCriteria.CommonTransparent);
					CommandBuffer commandBuffer = CommandBufferPool.Get();
					using (new ProfilingScope(commandBuffer, sampler))
					{
						commandBuffer.SetGlobalFloat(OwnerPassId, clearWorldDepth ? 1f : 0f);
						context.ExecuteCommandBuffer(commandBuffer);
						commandBuffer.Clear();
						context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref opaqueFilteringSettings, ref renderStateBlock);
						context.DrawRenderers(renderingData.cullResults, ref drawingSettings2, ref transparentFilteringSettings, ref renderStateBlock);
						commandBuffer.SetGlobalFloat(OwnerPassId, 0f);
					}
					context.ExecuteCommandBuffer(commandBuffer);
					CommandBufferPool.Release(commandBuffer);
				}
			}

			public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
			{
				UniversalCameraData universalCameraData = frameData.Get<UniversalCameraData>();
				if (universalCameraData.isPreviewCamera)
				{
					return;
				}
				UniversalRenderingData universalRenderingData = frameData.Get<UniversalRenderingData>();
				UniversalLightData lightData = frameData.Get<UniversalLightData>();
				UniversalResourceData universalResourceData = frameData.Get<UniversalResourceData>();
				DrawingSettings drawSettings = RenderingUtils.CreateDrawingSettings(ShaderTags, universalRenderingData, universalCameraData, lightData, universalCameraData.defaultOpaqueSortFlags);
				DrawingSettings drawSettings2 = RenderingUtils.CreateDrawingSettings(ShaderTags, universalRenderingData, universalCameraData, lightData, SortingCriteria.CommonTransparent);
				RendererListParams desc = new RendererListParams(universalRenderingData.cullResults, drawSettings, opaqueFilteringSettings);
				RendererListParams desc2 = new RendererListParams(universalRenderingData.cullResults, drawSettings2, transparentFilteringSettings);
				PassData passData;
				using IRasterRenderGraphBuilder rasterRenderGraphBuilder = renderGraph.AddRasterRenderPass<PassData>("Owner Viewmodel", out passData, sampler, "D:\\Unity Projects\\Needle in a Haystack\\Assets\\NeedleInAHaystack\\Runtime\\Rendering\\OwnerViewmodelRendererFeature.cs", 184);
				passData.opaqueRendererList = renderGraph.CreateRendererList(in desc);
				passData.transparentRendererList = renderGraph.CreateRendererList(in desc2);
				passData.clearWorldDepth = clearWorldDepth;
				if (!passData.opaqueRendererList.IsValid() && !passData.transparentRendererList.IsValid())
				{
					return;
				}
				if (passData.opaqueRendererList.IsValid())
				{
					rasterRenderGraphBuilder.UseRendererList(in passData.opaqueRendererList);
				}
				if (passData.transparentRendererList.IsValid())
				{
					rasterRenderGraphBuilder.UseRendererList(in passData.transparentRendererList);
				}
				rasterRenderGraphBuilder.SetRenderAttachment(universalResourceData.activeColorTexture, 0);
				TextureHandle tex = universalResourceData.activeDepthTexture;
				if (clearWorldDepth)
				{
					TextureDesc desc3 = universalResourceData.activeDepthTexture.GetDescriptor(renderGraph);
					desc3.name = "_OwnerViewmodelDepth";
					desc3.clearBuffer = true;
					tex = renderGraph.CreateTexture(in desc3);
				}
				rasterRenderGraphBuilder.SetRenderAttachmentDepth(tex);
				rasterRenderGraphBuilder.AllowPassCulling(value: false);
				rasterRenderGraphBuilder.AllowGlobalStateModification(value: true);
				rasterRenderGraphBuilder.SetRenderFunc((PassData data, RasterGraphContext context) =>
				{
					context.cmd.SetGlobalFloat(OwnerPassId, data.clearWorldDepth ? 1f : 0f);
					if (data.opaqueRendererList.IsValid())
					{
						context.cmd.DrawRendererList(data.opaqueRendererList);
					}
					if (data.transparentRendererList.IsValid())
					{
						context.cmd.DrawRendererList(data.transparentRendererList);
					}
					context.cmd.SetGlobalFloat(OwnerPassId, 0f);
				});
			}
		}

		[SerializeField]
		private Settings settings = new Settings();

        private OwnerViewmodelPass pass;
        private OwnerViewmodelPass sahurPlayerPass;

		public void Configure(LayerMask layerMask, RenderPassEvent passEvent)
		{
			settings.layerMask = layerMask;
			settings.passEvent = passEvent;
			Create();
		}

		public override void Create()
		{
			pass = new OwnerViewmodelPass();
			pass.renderPassEvent = settings.passEvent;
            sahurPlayerPass = new OwnerViewmodelPass();
            sahurPlayerPass.renderPassEvent = settings.passEvent;
		}

		public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
		{
			if (pass == null)
			{
				Create();
			}
			Camera camera = renderingData.cameraData.camera;
			PhysicsPlayerController physicsPlayerController = ((camera != null) ? camera.GetComponentInParent<PhysicsPlayerController>() : null);
			bool readingGuide = physicsPlayerController != null && physicsPlayerController.IsOwner && physicsPlayerController.ViewCamera == camera && (physicsPlayerController.GetComponent<FirstPersonArmsRig>()?.IsReadingGuide ?? false);
			GuideReadingMotionBlur.Apply(camera, VolumeManager.instance.stack.GetComponent<MotionBlur>(), readingGuide);
			bool shouldClearWorldDepth = camera != null && camera.GetComponentInParent<PhysicsPlayerController>() != null;
			pass.Setup(settings.layerMask, shouldClearWorldDepth);
            renderer.EnqueuePass(pass);
            if (physicsPlayerController && physicsPlayerController.IsOwner &&
                physicsPlayerController.ViewCamera == camera &&
                global::SahurStrike.TryGetForegroundPlayer(physicsPlayerController,out var body))
            {
                sahurPlayerPass.Setup(1 << body.gameObject.layer,true,global::SahurStrike.PlayerForegroundBit);
                renderer.EnqueuePass(sahurPlayerPass);
            }
        }
    }
}
