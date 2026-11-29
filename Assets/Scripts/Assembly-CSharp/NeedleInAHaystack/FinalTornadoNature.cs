using System.Collections.Generic;
using System.Linq;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack
{
	internal sealed class FinalTornadoNature
	{
		private sealed class Ground
		{
			public Terrain Terrain;

			public TerrainData Original;

			public TerrainData Runtime;

			public TreeInstance[] Trees;

			public TreeInstance[] Current;

			public int CollisionFree = -1;

			public bool Pending;

			public TreePrototype[] Prototypes;
		}

		private readonly Ground[] grounds;

		private readonly ProceduralNatureRenderer[] renderers;

		private readonly ProceduralNatureColliderCuller[] cullers;

		private readonly AuthoredTerrainFoliageBridge[] bridges;

		private readonly HashSet<ulong> removed = new HashSet<ulong>();

		private readonly List<Vector3> removedPositions = new List<Vector3>();

		private int terrainCursor;

		private int treeCursor;

		internal FinalTornadoNature(Scene scene)
		{
			GameObject[] rootGameObjects = scene.GetRootGameObjects();
			grounds = (from t in rootGameObjects.SelectMany((GameObject root) => root.GetComponentsInChildren<Terrain>())
				where t.terrainData != null
				orderby Path(t.transform)
				select new Ground
				{
					Terrain = t,
					Original = t.terrainData,
					Trees = t.terrainData.treeInstances,
					Prototypes = t.terrainData.treePrototypes
				}).ToArray();
			renderers = (from r in rootGameObjects.SelectMany((GameObject root) => root.GetComponentsInChildren<ProceduralNatureRenderer>())
				where !r.RepresentsGrass
				select r).ToArray();
			cullers = rootGameObjects.SelectMany((GameObject root) => root.GetComponentsInChildren<ProceduralNatureColliderCuller>()).ToArray();
			bridges = rootGameObjects.SelectMany((GameObject root) => root.GetComponentsInChildren<AuthoredTerrainFoliageBridge>()).ToArray();
		}

		private static string Path(Transform transform)
		{
			string text = transform.name;
			Transform parent = transform.parent;
			while (parent != null)
			{
				text = parent.name + "/" + text;
				parent = parent.parent;
			}
			return text;
		}

		internal bool TryChoose(Vector3 funnel, float radius, out int terrainIndex, out int treeIndex)
		{
			terrainIndex = (treeIndex = -1);
			if (grounds.Length == 0 || removed.Count >= 160)
			{
				return false;
			}
			for (int i = 0; i < 1024; i++)
			{
				Ground ground = grounds[terrainCursor];
				if (treeCursor >= ground.Trees.Length)
				{
					treeCursor = 0;
					terrainCursor = (terrainCursor + 1) % grounds.Length;
					continue;
				}
				int num = treeCursor++;
				if (TryRead(terrainCursor, num, out var prefab, out var pose, out var scale) && IsTree(prefab.name))
				{
					scale = Vector3.ProjectOnPlane(pose.position - funnel, Vector3.up);
					if (!(scale.sqrMagnitude > radius * radius))
					{
						terrainIndex = terrainCursor;
						treeIndex = num;
						return true;
					}
				}
			}
			return false;
		}

		internal static bool IsTree(string name)
		{
			string text = name.ToLowerInvariant();
			if (!text.Contains("tree") && !text.Contains("pine") && !text.Contains("fir") && !text.Contains("spruce") && !text.Contains("birch"))
			{
				return text.Contains("oak");
			}
			return true;
		}

		internal void ClearVolume(Bounds volume)
		{
			for (int i = 0; i < grounds.Length; i++)
			{
				for (int j = 0; j < grounds[i].Trees.Length; j++)
				{
					if (!TryRead(i, j, out var prefab, out var pose, out var scale) || !IsTree(prefab.name))
					{
						continue;
					}
					Vector3 scale2 = pose.position - volume.center;
					if (scale2.sqrMagnitude > 2025f)
					{
						continue;
					}
					Matrix4x4 matrix4x = Matrix4x4.TRS(pose.position, pose.rotation, scale);
					Renderer[] componentsInChildren = prefab.GetComponentsInChildren<Renderer>(includeInactive: true);
					foreach (Renderer renderer in componentsInChildren)
					{
						if (BirdFlightSpace.TransformBounds(renderer.localBounds, matrix4x * prefab.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix).Intersects(volume))
						{
							RemoveTree(i, j, out var _, out var _, out scale2, apply: false);
							break;
						}
					}
				}
			}
			Ground[] array = grounds;
			for (int k = 0; k < array.Length; k++)
			{
				ApplyPending(array[k]);
			}
		}

		private static void ApplyPending(Ground ground)
		{
			if (ground.Pending && !(ground.Runtime == null))
			{
				TerrainTreeRemoval.Apply(ground.Terrain, ground.Runtime, ground.Current, ground.CollisionFree);
				ground.Pending = false;
			}
		}

		private bool TryRead(int terrainIndex, int treeIndex, out GameObject prefab, out Pose pose, out Vector3 scale)
		{
			prefab = null;
			pose = default;
			scale = Vector3.one;
			if ((uint)terrainIndex >= (uint)grounds.Length)
			{
				return false;
			}
			Ground ground = grounds[terrainIndex];
			if (ground.Terrain == null || ground.Original == null || (uint)treeIndex >= (uint)ground.Trees.Length || removed.Contains(((ulong)(uint)terrainIndex << 32) | (uint)treeIndex))
			{
				return false;
			}
			TreeInstance treeInstance = ground.Trees[treeIndex];
			if ((uint)treeInstance.prototypeIndex >= (uint)ground.Prototypes.Length || treeInstance.heightScale <= 0f || treeInstance.widthScale <= 0f)
			{
				return false;
			}
			prefab = ground.Prototypes[treeInstance.prototypeIndex].prefab;
			if (prefab == null)
			{
				return false;
			}
			pose = new Pose(ground.Terrain.transform.TransformPoint(Vector3.Scale(treeInstance.position, ground.Original.size)), ground.Terrain.transform.rotation * Quaternion.AngleAxis(treeInstance.rotation * 57.29578f, Vector3.up));
			scale = new Vector3(treeInstance.widthScale, treeInstance.heightScale, treeInstance.widthScale);
			return true;
		}

		internal bool Remove(int terrainIndex, int treeIndex, out GameObject prefab, out Pose pose, out Vector3 scale)
		{
			return RemoveTree(terrainIndex, treeIndex, out prefab, out pose, out scale, apply: true);
		}

		private bool RemoveTree(int terrainIndex, int treeIndex, out GameObject prefab, out Pose pose, out Vector3 scale, bool apply)
		{
			if (!TryRead(terrainIndex, treeIndex, out prefab, out pose, out scale))
			{
				return false;
			}
			Ground ground = grounds[terrainIndex];
			if (ground.Runtime == null)
			{
				ground.Runtime = Object.Instantiate(ground.Original);
				ground.Runtime.name = ground.Original.name + " (final storm runtime)";
				ground.Runtime.hideFlags = HideFlags.DontSave;
				ground.Terrain.terrainData = ground.Runtime;
				if (ground.Terrain.TryGetComponent<TerrainCollider>(out var component))
				{
					component.terrainData = ground.Runtime;
				}
				ground.Current = ground.Runtime.treeInstances;
				ground.CollisionFree = TerrainTreeRemoval.CollisionFreePrototype(ground.Runtime.treePrototypes);
			}
			ground.Current[treeIndex] = TerrainTreeRemoval.Removed(ground.Trees[treeIndex], ground.CollisionFree);
			if (apply)
			{
				TerrainTreeRemoval.Apply(ground.Terrain, ground.Runtime, ground.Current, ground.CollisionFree, treeIndex);
			}
			else
			{
				ground.Pending = true;
			}
			removed.Add(((ulong)(uint)terrainIndex << 32) | (uint)treeIndex);
			removedPositions.Add(pose.position);
			Matrix4x4 placement = Matrix4x4.TRS(pose.position, pose.rotation, scale);
			ProceduralNatureRenderer[] array = renderers;
			foreach (ProceduralNatureRenderer proceduralNatureRenderer in array)
			{
				if (proceduralNatureRenderer != null)
				{
					proceduralNatureRenderer.RemoveRuntimeTree(prefab, placement);
				}
			}
			ProceduralNatureColliderCuller[] array2 = cullers;
			foreach (ProceduralNatureColliderCuller proceduralNatureColliderCuller in array2)
			{
				if (proceduralNatureColliderCuller != null)
				{
					proceduralNatureColliderCuller.SetStormTreeRemoved(pose.position, removed: true);
				}
			}
			return true;
		}

		internal void Restore()
		{
			bool flag = false;
			Ground[] array = grounds;
			foreach (Ground ground in array)
			{
				if (ground.Runtime == null)
				{
					continue;
				}
				flag = true;
				if (ground.Terrain != null && ground.Terrain.terrainData == ground.Runtime)
				{
					ground.Terrain.terrainData = ground.Original;
					if (ground.Terrain.TryGetComponent<TerrainCollider>(out var component))
					{
						component.terrainData = ground.Original;
					}
				}
				if (Application.isPlaying)
				{
					Object.Destroy(ground.Runtime);
				}
				else
				{
					Object.DestroyImmediate(ground.Runtime);
				}
				ground.Runtime = null;
				ground.Current = null;
				ground.CollisionFree = -1;
				ground.Pending = false;
			}
			foreach (Vector3 removedPosition in removedPositions)
			{
				ProceduralNatureColliderCuller[] array2 = cullers;
				foreach (ProceduralNatureColliderCuller proceduralNatureColliderCuller in array2)
				{
					if (proceduralNatureColliderCuller != null)
					{
						proceduralNatureColliderCuller.SetStormTreeRemoved(removedPosition, removed: false);
					}
				}
			}
			removed.Clear();
			removedPositions.Clear();
			if (!flag)
			{
				return;
			}
			AuthoredTerrainFoliageBridge[] array3 = bridges;
			foreach (AuthoredTerrainFoliageBridge authoredTerrainFoliageBridge in array3)
			{
				if (authoredTerrainFoliageBridge != null)
				{
					authoredTerrainFoliageBridge.RebuildRuntimeTrees();
				}
			}
		}
	}
}
