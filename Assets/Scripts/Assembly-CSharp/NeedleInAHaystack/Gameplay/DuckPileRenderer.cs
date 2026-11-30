using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class DuckPileRenderer : IDisposable
	{
		private struct Pose
		{
			public Vector4 rootAndScale;

			public Vector4 rotation;

			public uint cell;

			public uint ordinal;

			public uint capacity;

			public uint slice;
		}

		private sealed class View : IDisposable
		{
			public Camera camera;

			public int frame;

			public GraphicsBuffer visible;

			public GraphicsBuffer scratch;

			public GraphicsBuffer arguments;

			public GraphicsBuffer lods;

			public readonly MaterialPropertyBlock[] blocks = new MaterialPropertyBlock[3]
			{
				new MaterialPropertyBlock(),
				new MaterialPropertyBlock(),
				new MaterialPropertyBlock()
			};

			public void Dispose()
			{
				visible?.Dispose();
				scratch?.Dispose();
				arguments?.Dispose();
				lods?.Dispose();
			}
		}

		private readonly Dictionary<int, View> views = new Dictionary<int, View>();

		private readonly List<int> stale = new List<int>();

		private readonly Plane[] planes = new Plane[6];

		private readonly Vector4[] vectors = new Vector4[6];

		private GraphicsBuffer poses;

		private GraphicsBuffer remaining;

		private GraphicsBuffer occupancy;

		private GraphicsBuffer hidden;

		private ComputeShader compute;

		private Material material;

		private Mesh[] meshes;

		private int reset;

		private int cull;

		private int count;

		private HayDomeLayout layout;

		private SearchPileMode mode;

		private Bounds modelBounds;

		private uint uploadedStateVersion = uint.MaxValue;

		private readonly MaterialPropertyBlock goalProperties = new MaterialPropertyBlock();

		public void Render(Camera camera, HayDomeRenderer owner, float[] remainingData, uint[] occupancyData, uint[] hiddenData)
		{
			if (compute == null)
			{
				Initialize(owner);
			}
			if (compute == null)
			{
				return;
			}
			if (uploadedStateVersion != owner.MeshPileStateVersion)
			{
				remaining.SetData(remainingData);
				occupancy.SetData(occupancyData);
				hidden.SetData(hiddenData);
				uploadedStateVersion = owner.MeshPileStateVersion;
			}
			int instanceID = camera.GetInstanceID();
			if (!views.TryGetValue(instanceID, out var value))
			{
				value = new View
				{
					camera = camera,
					visible = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count * 3, 4),
					lods = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count, 4),
					scratch = new GraphicsBuffer(GraphicsBuffer.Target.CopySource | GraphicsBuffer.Target.Raw, 15, 4),
					arguments = new GraphicsBuffer(GraphicsBuffer.Target.CopyDestination | GraphicsBuffer.Target.IndirectArguments, 3, 20)
				};
				value.lods.SetData(new uint[count]);
				GraphicsBuffer.IndirectDrawIndexedArgs[] array = new GraphicsBuffer.IndirectDrawIndexedArgs[3];
				for (int i = 0; i < 3; i++)
				{
					array[i] = new GraphicsBuffer.IndirectDrawIndexedArgs
					{
						indexCountPerInstance = meshes[i].GetIndexCount(0)
					};
					value.blocks[i].SetBuffer("_DuckPoses", poses);
					value.blocks[i].SetBuffer("_DuckVisible", value.visible);
					value.blocks[i].SetInt("_DuckVisibleOffset", count * i);
					value.blocks[i].SetFloat("_NeedleRibbon", (mode == SearchPileMode.HayInNeedles && i == 2) ? 1f : 0f);
				}
				value.scratch.SetData(array);
				views.Add(instanceID, value);
			}
			value.frame = Time.frameCount;
			stale.Clear();
			foreach (KeyValuePair<int, View> view in views)
			{
				if (view.Value.camera == null || Time.frameCount - view.Value.frame > 120)
				{
					stale.Add(view.Key);
				}
			}
			foreach (int item in stale)
			{
				views[item].Dispose();
				views.Remove(item);
			}
			GeometryUtility.CalculateFrustumPlanes(camera, planes);
			for (int j = 0; j < 6; j++)
			{
				vectors[j] = new Vector4(planes[j].normal.x, planes[j].normal.y, planes[j].normal.z, planes[j].distance);
			}
			compute.SetInt("_Count", count);
			compute.SetVectorArray("_Planes", vectors);
			compute.SetVector("_Camera", camera.transform.position);
			compute.SetVector("_CloseLodDistanceSquared", (mode == SearchPileMode.GooseInDucks) ? new Vector4(49f, 36f, 0f, 0f) : ((mode == SearchPileMode.HayInNeedles) ? new Vector4(6.25f, 4f, 0f, 0f) : new Vector4(20.25f, 12.25f, 0f, 0f)));
			compute.SetVector("_MidLodDistanceSquared", (mode == SearchPileMode.HayInNeedles) ? new Vector4(49f, 36f, 0f, 0f) : new Vector4(272.25f, 182.25f, 0f, 0f));
			compute.SetVector("_ModelCenter", modelBounds.center);
			compute.SetFloat("_ModelRadius", modelBounds.extents.magnitude);
			compute.SetInt("_SeparateGoal", (mode == SearchPileMode.GooseInDucks) ? (-1) : owner.NeedleLogicalIndex);
			compute.SetBuffer(reset, "_Args", value.scratch);
			compute.Dispatch(reset, 1, 1, 1);
			compute.SetBuffer(cull, "_Args", value.scratch);
			compute.SetBuffer(cull, "_Poses", poses);
			compute.SetBuffer(cull, "_Remaining", remaining);
			compute.SetBuffer(cull, "_Occupancy", occupancy);
			compute.SetBuffer(cull, "_Hidden", hidden);
			compute.SetBuffer(cull, "_Visible", value.visible);
			compute.SetBuffer(cull, "_Lods", value.lods);
			compute.Dispatch(cull, (count + 127) / 128, 1, 1);
			Graphics.CopyBuffer(value.scratch, value.arguments);
			Bounds worldBounds = new Bounds(layout.center + Vector3.up * layout.height * 0.5f, new Vector3(layout.radius * 2f + 3f, layout.height + 3f, layout.radius * 2f + 3f));
			for (int k = 0; k < 3; k++)
			{
				value.blocks[k].SetInt("_DuckGooseIndex", owner.NeedleLogicalIndex);
				owner.BindFiniteRarity(value.blocks[k]);
				RenderParams renderParams = new RenderParams(material);
				renderParams.camera = camera;
				renderParams.worldBounds = worldBounds;
				renderParams.matProps = value.blocks[k];
				renderParams.layer = owner.gameObject.layer;
				renderParams.shadowCastingMode = ShadowCastingMode.Off;
				renderParams.receiveShadows = false;
				RenderParams rparams = renderParams;
				Graphics.RenderMeshIndirect(in rparams, meshes[k], value.arguments, 1, k);
			}
			if (mode != SearchPileMode.GooseInDucks && owner.NeedleLogicalIndex >= 0 && owner.IsStrandVisible(owner.NeedleLogicalIndex) && owner.TryGetStrandPose(owner.NeedleLogicalIndex, out var pose))
			{
				RenderParams renderParams = new RenderParams(SearchPileVisuals.MaterialFor(mode, goal: true));
				renderParams.camera = camera;
				renderParams.worldBounds = worldBounds;
				renderParams.layer = owner.gameObject.layer;
				renderParams.matProps = goalProperties;
				renderParams.shadowCastingMode = ShadowCastingMode.Off;
				renderParams.receiveShadows = false;
				RenderParams rparams2 = renderParams;
				Graphics.RenderMesh(in rparams2, SearchPileVisuals.MeshFor(mode, goal: true), 0, Matrix4x4.TRS(pose.Root, pose.Rotation, Vector3.one * pose.Length));
			}
		}

		private void Initialize(HayDomeRenderer owner)
		{
			mode = owner.PileMode;
			Material material = SearchPileVisuals.MaterialFor(mode, goal: false);
			if (!(material == null))
			{
				layout = owner.Layout;
				count = owner.StrandCount;
				meshes = new Mesh[3]
				{
					SearchPileVisuals.MeshFor(mode, goal: false),
					SearchPileVisuals.MeshFor(mode, goal: false, 1),
					SearchPileVisuals.MeshFor(mode, goal: false, 2)
				};
				modelBounds = meshes[0].bounds;
				for (int i = 1; i < meshes.Length; i++)
				{
					modelBounds.Encapsulate(meshes[i].bounds);
				}
				this.material = new Material(material)
				{
					hideFlags = HideFlags.HideAndDontSave
				};
				this.material.EnableKeyword("_DUCK_PILE_INSTANCED");
				compute = UnityEngine.Object.Instantiate(Resources.Load<ComputeShader>("DuckPileVisibility"));
				reset = compute.FindKernel("Reset");
				cull = compute.FindKernel("Cull");
				Pose[] array = new Pose[count];
				for (int j = 0; j < count; j++)
				{
					owner.TryGetStrandPose(j, out var pose);
					owner.TryGetNormalizedDepthHeight(j, out var normalizedHeight);
					Quaternion rotation = pose.Rotation;
					array[j] = new Pose
					{
						rootAndScale = new Vector4(pose.Root.x, pose.Root.y, pose.Root.z, pose.Length),
						rotation = new Vector4(rotation.x, rotation.y, rotation.z, rotation.w),
						cell = (uint)pose.CellIndex,
						ordinal = (uint)(j / owner.CellCount),
						capacity = (uint)HayDomeRenderer.GetCellStrandCapacity(pose.CellIndex, owner.CellCount, count),
						slice = (uint)HayDomeRenderer.ResolveVerticalOccupancySlice(normalizedHeight)
					};
				}
				poses = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count, Marshal.SizeOf<Pose>());
				poses.SetData(array);
				remaining = new GraphicsBuffer(GraphicsBuffer.Target.Structured, owner.CellCount, 4);
				occupancy = new GraphicsBuffer(GraphicsBuffer.Target.Structured, owner.CellCount, 4);
				hidden = new GraphicsBuffer(GraphicsBuffer.Target.Structured, (count + 31) / 32, 4);
			}
		}

		public void Dispose()
		{
			foreach (View value in views.Values)
			{
				value.Dispose();
			}
			views.Clear();
			poses?.Dispose();
			remaining?.Dispose();
			occupancy?.Dispose();
			hidden?.Dispose();
			if (Application.isPlaying)
			{
				UnityEngine.Object.Destroy(material);
				UnityEngine.Object.Destroy(compute);
			}
			else
			{
				UnityEngine.Object.DestroyImmediate(material);
				UnityEngine.Object.DestroyImmediate(compute);
			}
		}
	}
}
