using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class HayDomeVisibilityFilter : IDisposable
	{
		private struct VisibilityState : IEquatable<VisibilityState>
		{
			public Matrix4x4 View;

			public Matrix4x4 Projection;

			public Vector3 Position;

			public HayDomeLayout Layout;

			public Vector4 StrandSize;

			public Vector4 Density;

			public Vector4 BoundsAndNear;

			public Vector2Int Viewport;

			public float Comfort;

			public float QuadStart;

			public float QuadEnd;

			public int Count;

			public int Samples;

			public int FirstAngular;

			public int IndexCount;

			public int RareStride;

			public uint Version;

			public bool QuadLod;

			public bool Occlusion;

			public bool SupportedViewport;

			public bool LowDetail;

			public GraphicsBuffer Cache;

			public GraphicsBuffer Remaining;

			public GraphicsBuffer Occupancy;

			public GraphicsBuffer Hidden;

			public GraphicsBuffer Rare;

			public GraphicsBuffer Indices;

			public bool Equals(VisibilityState other)
			{
				if (View.Equals(other.View) && Projection.Equals(other.Projection) && Position.Equals(other.Position) && Layout.center.Equals(other.Layout.center) && Layout.radius.Equals(other.Layout.radius) && Layout.height.Equals(other.Layout.height) && Layout.cellGrid.Equals(other.Layout.cellGrid) && Layout.strandCount == other.Layout.strandCount && Layout.seed == other.Layout.seed && StrandSize.Equals(other.StrandSize) && Density.Equals(other.Density) && BoundsAndNear.Equals(other.BoundsAndNear) && Viewport.Equals(other.Viewport) && Comfort.Equals(other.Comfort) && QuadStart.Equals(other.QuadStart) && QuadEnd.Equals(other.QuadEnd) && Count == other.Count && Samples == other.Samples && FirstAngular == other.FirstAngular && IndexCount == other.IndexCount && RareStride == other.RareStride && Version == other.Version && QuadLod == other.QuadLod && Occlusion == other.Occlusion && SupportedViewport == other.SupportedViewport && LowDetail == other.LowDetail && Cache == other.Cache && Remaining == other.Remaining && Occupancy == other.Occupancy && Hidden == other.Hidden && Rare == other.Rare)
				{
					return Indices == other.Indices;
				}
				return false;
			}
		}

		private sealed class CameraBuffers : IDisposable
		{
			public Camera Camera;

			public GraphicsBuffer Visible;

			public GraphicsBuffer Arguments;

			public GraphicsBuffer ArgumentScratch;

			public int IndexCount;

			public bool QuadLod;

			public HayDomeOcclusion Occlusion;

			public int LastFrame;

			public int LastProbeFrame = -1000;

			public float LastProbeTime = -1000f;

			public float VisibleFraction = 1f;

			public float CandidateFraction = 1f;

			public float OcclusionSurvival;

			public bool ReadbackPending;

			public Vector3 ProbePosition;

			public Quaternion ProbeRotation;

			public bool HasVisibilityState;

			public VisibilityState VisibilityState;

			public void Dispose()
			{
				Visible?.Dispose();
				Arguments?.Dispose();
				ArgumentScratch?.Dispose();
				Occlusion?.Dispose();
			}
		}

		private readonly Vector4[] pileOffsets = new Vector4[8];

		private static readonly ProfilerMarker VisibilitySubmitMarker = new ProfilerMarker("Needle.Hay.VisibilitySubmit");

		private readonly Dictionary<int, CameraBuffers> cameras = new Dictionary<int, CameraBuffers>();

		private readonly List<int> staleCameras = new List<int>();

		private readonly Plane[] planes = new Plane[6];

		private readonly Vector4[] planeVectors = new Vector4[6];

		private readonly GraphicsBuffer.IndirectDrawIndexedArgs[] initialArguments = new GraphicsBuffer.IndirectDrawIndexedArgs[3];

		private static readonly int InstanceCountOffset = ResolveInstanceCountOffset();

		private static readonly int VisibleId = Shader.PropertyToID("_HayVisibleStrands");

		private ComputeShader compute;

		private Material material;

		private Material sourceMaterial;

		private int resetKernel;

		private int cullKernel;

		private int boundsKernel;

		private GraphicsBuffer clusterBounds;

		private GraphicsBuffer boundsSource;

		private GraphicsBuffer emptyPyramid;

		internal uint? StateVersion { get; set; }

		internal int VisibilityBuildCount { get; private set; }

		public void Render(Camera camera, RenderParams renderParams, GraphicsBuffer indexBuffer, int indexCount, int sampleCount, int firstAngular, HayDomeLayout layout, GraphicsBuffer cached, GraphicsBuffer remaining, GraphicsBuffer occupancy, GraphicsBuffer hidden, GraphicsBuffer rareOverrides, int rareStride, float maximumLength, float maximumWidth, float minimumPixelWidth, bool useOcclusion = false, bool quadLod = false, float quadStart = 4f, float quadEnd = 8f)
		{
			using (VisibilitySubmitMarker.Auto())
			{
				if (compute == null)
				{
					ComputeShader computeShader = Resources.Load<ComputeShader>("HayDomeVisibility");
					if (computeShader == null)
					{
						throw new InvalidOperationException("HayDomeVisibility compute shader is unavailable.");
					}
					compute = UnityEngine.Object.Instantiate(computeShader);
					compute.EnableKeyword("_HAY_CLUSTER_BOUNDS");
					resetKernel = compute.FindKernel("ResetCount");
					cullKernel = compute.FindKernel("CullStrands");
					boundsKernel = compute.FindKernel("BuildClusterBounds");
					emptyPyramid = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, 4);
					emptyPyramid.SetData(new float[1] { float.MaxValue });
				}
				if (material == null || sourceMaterial != renderParams.material)
				{
					Release(material);
					sourceMaterial = renderParams.material;
					material = new Material(sourceMaterial)
					{
						name = "Hay dome (filtered draw)",
						hideFlags = HideFlags.HideAndDontSave
					};
					material.EnableKeyword("_HAY_CACHED_STRANDS");
					material.EnableKeyword("_HAY_FILTERED_STRANDS");
				}
				if (sourceMaterial.IsKeywordEnabled("_HAY_LOW_DETAIL"))
				{
					material.EnableKeyword("_HAY_LOW_DETAIL");
					compute.EnableKeyword("_HAY_LOW_DETAIL_COMPACTION");
				}
				else
				{
					material.DisableKeyword("_HAY_LOW_DETAIL");
					compute.DisableKeyword("_HAY_LOW_DETAIL_COMPACTION");
				}
				int count = sampleCount * layout.cellGrid.x * layout.cellGrid.y;
				if (boundsSource != cached || clusterBounds == null)
				{
					clusterBounds?.Dispose();
					clusterBounds = new GraphicsBuffer(GraphicsBuffer.Target.Structured, (count + 127) / 128, 32);
					compute.SetInt("_HayCount", count);
					compute.SetBuffer(boundsKernel, "_HayCachedStrands", cached);
					compute.SetBuffer(boundsKernel, "_HayClusterBounds", clusterBounds);
					compute.Dispatch(boundsKernel, (count + 127) / 128, 1, 1);
					boundsSource = cached;
				}
				quadLod &= layout.CombinedBounds().SqrDistance(camera.transform.position) < quadEnd * quadEnd;
				int instanceID = camera.GetInstanceID();
				if (!cameras.TryGetValue(instanceID, out var buffers) || buffers.Visible.count != count)
				{
					buffers?.Dispose();
					buffers = new CameraBuffers
					{
						Camera = camera,
						Visible = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count, 4),
						Arguments = new GraphicsBuffer(GraphicsBuffer.Target.CopyDestination | GraphicsBuffer.Target.IndirectArguments, 3, 20),
						ArgumentScratch = new GraphicsBuffer(GraphicsBuffer.Target.CopySource | GraphicsBuffer.Target.Raw, 15, 4)
					};
					cameras[instanceID] = buffers;
				}
				if (buffers.IndexCount != indexCount || buffers.QuadLod != quadLod)
				{
					initialArguments[0] = new GraphicsBuffer.IndirectDrawIndexedArgs
					{
						indexCountPerInstance = (quadLod ? 6u : ((uint)indexCount))
					};
					initialArguments[1] = new GraphicsBuffer.IndirectDrawIndexedArgs
					{
						indexCountPerInstance = 3u
					};
					buffers.ArgumentScratch.SetData(initialArguments);
					buffers.IndexCount = indexCount;
					buffers.QuadLod = quadLod;
				}
				buffers.LastFrame = Time.frameCount;
				staleCameras.Clear();
				foreach (KeyValuePair<int, CameraBuffers> camera2 in cameras)
				{
					if (camera2.Value.Camera == null || Time.frameCount - camera2.Value.LastFrame > 120)
					{
						staleCameras.Add(camera2.Key);
					}
				}
				foreach (int staleCamera in staleCameras)
				{
					cameras[staleCamera].Dispose();
					cameras.Remove(staleCamera);
				}
				bool flag = HayDomeOcclusion.TryGetViewport(camera, out var size);
				MaterialPropertyBlock matProps = renderParams.matProps;
				bool flag2 = StateVersion.HasValue & flag;
				VisibilityState visibilityState = new VisibilityState
				{
					View = camera.worldToCameraMatrix,
					Projection = camera.projectionMatrix,
					Position = camera.transform.position,
					Layout = layout,
					StrandSize = matProps.GetVector("_HayStrandSize"),
					Density = matProps.GetVector("_HayDensityStyle"),
					BoundsAndNear = new Vector4(maximumLength, maximumWidth, minimumPixelWidth, camera.nearClipPlane),
					Viewport = HayDomeOcclusion.GetScaledViewport(camera),
					Comfort = matProps.GetFloat("_HayInteriorComfort"),
					QuadStart = quadStart,
					QuadEnd = quadEnd,
					Count = count,
					Samples = sampleCount,
					FirstAngular = firstAngular,
					IndexCount = indexCount,
					RareStride = rareStride,
					Version = StateVersion.GetValueOrDefault(),
					QuadLod = quadLod,
					Occlusion = useOcclusion,
					SupportedViewport = flag,
					LowDetail = sourceMaterial.IsKeywordEnabled("_HAY_LOW_DETAIL"),
					Cache = cached,
					Remaining = remaining,
					Occupancy = occupancy,
					Hidden = hidden,
					Rare = rareOverrides,
					Indices = indexBuffer
				};
				if (flag2 && buffers.HasVisibilityState && buffers.VisibilityState.Equals(visibilityState))
				{
					SubmitFilteredDraw(camera, renderParams, indexBuffer, buffers, quadLod, indexCount, quadStart, quadEnd);
					return;
				}
				buffers.HasVisibilityState = false;
				bool flag3 = (camera.transform.position - buffers.ProbePosition).sqrMagnitude > 4f || Quaternion.Angle(camera.transform.rotation, buffers.ProbeRotation) > 15f;
				bool flag4 = !buffers.ReadbackPending && Time.unscaledTime - buffers.LastProbeTime >= 0.5f && (flag3 || Time.frameCount - buffers.LastProbeFrame >= 30);
				bool flag5 = useOcclusion && ShouldBuildOcclusion(buffers.CandidateFraction, buffers.OcclusionSurvival, flag4);
				if (!quadLod && !flag5 && buffers.CandidateFraction > 0.72f && !flag4)
				{
					renderParams.camera = camera;
					Graphics.RenderPrimitivesIndexed(in renderParams, MeshTopology.Triangles, indexBuffer, indexCount, 0, count);
					return;
				}
				GeometryUtility.CalculateFrustumPlanes(camera, planes);
				for (int i = 0; i < planes.Length; i++)
				{
					planeVectors[i] = new Vector4(planes[i].normal.x, planes[i].normal.y, planes[i].normal.z, planes[i].distance);
				}
				compute.SetInt("_HayCount", count);
				VisibilityBuildCount++;
				compute.SetInt("_HaySamples", sampleCount);
				compute.SetInt("_HayFirstAngular", firstAngular);
				compute.SetInt("_HayLogicalCount", layout.strandCount);
				compute.SetInt("_HayInstanceCountOffset", InstanceCountOffset);
				compute.SetInt("_HayFarInstanceCountOffset", InstanceCountOffset + 20);
				compute.SetInt("_HayCandidateCountOffset", InstanceCountOffset + 40);
				compute.SetInt("_HayRecordCandidates", flag4 ? 1 : 0);
				compute.SetInt("_HayLodEnabled", quadLod ? 1 : 0);
				compute.SetFloat("_HayQuadEnd", quadEnd);
				compute.SetInt("_HaySettleEnabled", HayDomeRenderer.ColumnSettling ? 1 : 0);
				compute.SetVector("_HayGrid", new Vector4(layout.cellGrid.x, layout.cellGrid.y, 0f, layout.cellGrid.x * layout.cellGrid.y));
				compute.SetVector("_HayCenter", layout.center);
				compute.SetInt("_HayPileCount", layout.PileCount);
				for (int j = 0; j < pileOffsets.Length; j++)
				{
					pileOffsets[j] = ((layout.HasMultiplePiles && j < layout.PileCount) ? ((Vector4)(layout.pileCenters[j] - layout.center)) : Vector4.zero);
				}
				compute.SetVectorArray("_HayPileOffsets", pileOffsets);
				compute.SetVector("_HayCamera", camera.transform.position);
				compute.SetVectorArray("_HayFrustum", planeVectors);
				float z = 2f * Mathf.Max(0.4f, minimumPixelWidth) / Mathf.Max(Mathf.Abs(camera.projectionMatrix.m11) * (float)HayDomeOcclusion.GetScaledViewport(camera).y, 1f);
				compute.SetVector("_HayBounds", new Vector4(maximumLength, maximumWidth, z, 0.02f));
				Vector4 vector = matProps.GetVector("_HayStrandSize");
				Vector4 vector2 = matProps.GetVector("_HayDensityStyle");
				compute.SetVector("_HayOcclusionStrandSize", (vector.y > 0f) ? new Vector4(vector.x, vector.y, vector.z * 1.28f, Mathf.Max(1f, vector2.y)) : new Vector4(maximumLength, maximumLength, maximumWidth, 1f));
				matProps.SetVector("_HayQuadTipRange", new Vector4(quadStart, quadEnd, quadLod ? 1f : 0f, 0f));
				matProps.SetInt("_HayVisibleCapacity", count);
				bool occlusionReady = flag5 & flag;
				if (occlusionReady)
				{
					CameraBuffers cameraBuffers = buffers;
					if (cameraBuffers.Occlusion == null)
					{
						cameraBuffers.Occlusion = new HayDomeOcclusion();
					}
					buffers.Occlusion.Build(camera, size, sourceMaterial, matProps, indexBuffer, indexCount, count, quadLod);
					compute.SetVector("_HayDepthViewport", new Vector4(size.x, size.y, camera.nearClipPlane, SystemInfo.graphicsUVStartsAtTop ? 1f : 0f));
					compute.SetMatrix("_HayWorldToView", camera.worldToCameraMatrix);
					compute.SetMatrix("_HayGpuProjection", GL.GetGPUProjectionMatrix(camera.projectionMatrix, renderIntoTexture: true));
					compute.SetVectorArray("_HayDepthMips", buffers.Occlusion.Mips);
					compute.SetInt("_HayDepthMipCount", buffers.Occlusion.MipCount);
				}
				compute.SetInt("_HayOcclusionEnabled", occlusionReady ? 1 : 0);
				compute.SetTexture(cullKernel, "_HayOcclusionDepth", occlusionReady ? ((Texture)buffers.Occlusion.Depth) : ((Texture)Texture2D.whiteTexture));
				compute.SetBuffer(cullKernel, "_HayDepthPyramid", occlusionReady ? buffers.Occlusion.Pyramid : emptyPyramid);
				compute.SetBuffer(resetKernel, "_HayDrawArgs", buffers.ArgumentScratch);
				compute.Dispatch(resetKernel, 1, 1, 1);
				compute.SetBuffer(cullKernel, "_HayDrawArgs", buffers.ArgumentScratch);
				compute.SetBuffer(cullKernel, VisibleId, buffers.Visible);
				compute.SetBuffer(cullKernel, "_HayCachedStrands", cached);
				compute.SetInt("_HayClusterBoundsEnabled", (!layout.HasMultiplePiles) ? 1 : 0);
				compute.SetBuffer(cullKernel, "_HayClusterBounds", clusterBounds);
				compute.SetBuffer(cullKernel, "_HayCellRemaining", remaining);
				compute.SetBuffer(cullKernel, "_HayCellVerticalOccupancy", occupancy);
				compute.SetBuffer(cullKernel, "_HayHiddenStrands", hidden);
				compute.SetBuffer(cullKernel, "_HayRareSampleOverrides", rareOverrides);
				compute.SetInt("_HayRareSampleStride", rareStride);
				compute.Dispatch(cullKernel, (count + 127) / 128, 1, 1);
				Graphics.CopyBuffer(buffers.ArgumentScratch, buffers.Arguments);
				if (flag4 && SystemInfo.supportsAsyncGPUReadback)
				{
					buffers.LastProbeFrame = Time.frameCount;
					buffers.LastProbeTime = Time.unscaledTime;
					buffers.ProbePosition = camera.transform.position;
					buffers.ProbeRotation = camera.transform.rotation;
					buffers.ReadbackPending = true;
					AsyncGPUReadback.Request(buffers.Arguments, (AsyncGPUReadbackRequest request) =>
					{
						buffers.ReadbackPending = false;
						if (!request.hasError)
						{
							NativeArray<GraphicsBuffer.IndirectDrawIndexedArgs> data = request.GetData<GraphicsBuffer.IndirectDrawIndexedArgs>();
							uint num = data[0].instanceCount + (quadLod ? data[1].instanceCount : 0);
							buffers.VisibleFraction = (float)num / (float)count;
							buffers.CandidateFraction = (float)data[2].instanceCount / (float)count;
							buffers.OcclusionSurvival = (occlusionReady ? ((float)num / Mathf.Max(1f, data[2].instanceCount)) : 1f);
						}
					});
				}
				SubmitFilteredDraw(camera, renderParams, indexBuffer, buffers, quadLod, indexCount, quadStart, quadEnd);
				buffers.VisibilityState = visibilityState;
				buffers.HasVisibilityState = flag2;
			}
		}

		private void SubmitFilteredDraw(Camera camera, RenderParams renderParams, GraphicsBuffer indexBuffer, CameraBuffers buffers, bool quadLod, int indexCount, float quadStart, float quadEnd)
		{
			renderParams.material = material;
			renderParams.camera = camera;
			MaterialPropertyBlock matProps = renderParams.matProps;
			matProps.SetBuffer(VisibleId, buffers.Visible);
			matProps.SetVector("_HayQuadTipRange", new Vector4(quadStart, quadEnd, quadLod ? 1f : 0f, 0f));
			matProps.SetInt("_HayVisibleCapacity", buffers.Visible.count);
			matProps.SetInt("_HayVisibleReverse", 0);
			matProps.SetFloat("_HayTriangleMode", (quadLod || indexCount == 6) ? 0f : 1f);
			Graphics.RenderPrimitivesIndexedIndirect(in renderParams, MeshTopology.Triangles, indexBuffer, buffers.Arguments);
			if (quadLod)
			{
				matProps.SetInt("_HayVisibleReverse", 1);
				matProps.SetFloat("_HayTriangleMode", 1f);
				Graphics.RenderPrimitivesIndexedIndirect(in renderParams, MeshTopology.Triangles, indexBuffer, buffers.Arguments, 1, 1);
			}
			matProps.SetInt("_HayVisibleReverse", 0);
			matProps.SetFloat("_HayTriangleMode", (indexCount == 6) ? 0f : 1f);
			matProps.SetVector("_HayQuadTipRange", Vector4.zero);
		}

		public void Dispose()
		{
			foreach (CameraBuffers value in cameras.Values)
			{
				value.Dispose();
			}
			cameras.Clear();
			Release(material);
			Release(compute);
			emptyPyramid?.Dispose();
			emptyPyramid = null;
			clusterBounds?.Dispose();
			clusterBounds = null;
			boundsSource = null;
			material = null;
			compute = null;
		}

		internal static bool ShouldBuildOcclusion(float candidateFraction, float survival, bool probeDue)
		{
			if (candidateFraction > 0.35f)
			{
				if (!probeDue)
				{
					return survival < 0.55f;
				}
				return true;
			}
			return false;
		}

		private static int ResolveInstanceCountOffset()
		{
			IntPtr intPtr = Marshal.AllocHGlobal(20);
			try
			{
				Marshal.StructureToPtr(new GraphicsBuffer.IndirectDrawIndexedArgs
				{
					instanceCount = 1u
				}, intPtr, fDeleteOld: false);
				for (int i = 0; i < 20; i += 4)
				{
					if (Marshal.ReadInt32(intPtr, i) == 1)
					{
						return i;
					}
				}
				throw new InvalidOperationException("Could not resolve the indirect instance-count layout.");
			}
			finally
			{
				Marshal.FreeHGlobal(intPtr);
			}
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
