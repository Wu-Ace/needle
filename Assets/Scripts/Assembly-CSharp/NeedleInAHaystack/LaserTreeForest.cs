using System;
using System.Collections.Generic;
using System.Linq;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack
{
	internal sealed class LaserTreeForest : IDisposable
	{
		internal readonly struct Tree
		{
			public readonly int Terrain;

			public readonly int Index;

			public readonly int Key;

			public readonly GameObject Prefab;

			public readonly Vector3 Position;

			public readonly Vector3 Scale;

			public readonly Quaternion Rotation;

			public readonly float Radius;

			public readonly float Height;

			public readonly float TrunkTop;

			public readonly Vector3 TrunkCenter;

			public readonly float TrunkRadius;

			public readonly float TrunkHeight;

			public readonly float CanopyRadius;

			public readonly float CanopyBottom;

			public readonly TreeInstance Original;

			public readonly Vector2[] ProfileCenter;

			public readonly float[] ProfileRadius;

			public Matrix4x4 Placement => Matrix4x4.TRS(Position, Rotation, Scale);

			public Tree(int terrain, int index, int key, GameObject prefab, Vector3 position, Quaternion rotation, Vector3 scale, float radius, float height, float trunkTop, TreeInstance original)
				: this(terrain, index, key, prefab, position, rotation, scale, radius, height, trunkTop, original, position, radius, trunkTop, 0f, height)
			{
			}

			public Tree(int terrain, int index, int key, GameObject prefab, Vector3 position, Quaternion rotation, Vector3 scale, float radius, float height, float trunkTop, TreeInstance original, Vector3 trunkCenter, float trunkRadius, float trunkHeight, float canopyRadius, float canopyBottom, Vector2[] profileCenter = null, float[] profileRadius = null)
			{
				Terrain = terrain;
				Index = index;
				Key = key;
				Prefab = prefab;
				Position = position;
				Rotation = rotation;
				Scale = scale;
				Radius = radius;
				Height = height;
				TrunkTop = trunkTop;
				Original = original;
				TrunkCenter = trunkCenter;
				TrunkRadius = trunkRadius;
				TrunkHeight = trunkHeight;
				CanopyRadius = canopyRadius;
				CanopyBottom = canopyBottom;
				bool flag = profileCenter != null && profileRadius != null && profileCenter.Length != 0 && profileCenter.Length == profileRadius.Length;
				ProfileCenter = (flag ? profileCenter : null);
				ProfileRadius = (flag ? profileRadius : null);
				if (flag)
				{
					TrunkCenter = TrunkCenterAt(0f);
					TrunkRadius = TrunkRadiusAt(0f);
				}
			}

			public float TrunkRadiusAt(float height)
			{
				if (ProfileRadius == null)
				{
					return TrunkRadius * Mathf.Lerp(1f, 0.35f, Mathf.Clamp01(height / Mathf.Max(0.5f, TrunkHeight)));
				}
				return Sample(ProfileRadius, height / Mathf.Max(0.01f, Scale.y)) * Scale.x;
			}

			public Vector3 TrunkCenterAt(float height)
			{
				if (ProfileCenter == null)
				{
					return TrunkCenter + Vector3.up * height;
				}
				float num = height / Mathf.Max(0.01f, Scale.y) / 0.1f;
				int num2 = Mathf.Clamp(Mathf.FloorToInt(num), 0, ProfileCenter.Length - 1);
				int num3 = Mathf.Min(num2 + 1, ProfileCenter.Length - 1);
				Vector2 vector = Vector2.Lerp(ProfileCenter[num2], ProfileCenter[num3], Mathf.Clamp01(num - (float)num2));
				return Position + Rotation * new Vector3(vector.x * Scale.x, 0f, vector.y * Scale.z) + Vector3.up * height;
			}

			private static float Sample(float[] values, float prefabHeight)
			{
				float num = prefabHeight / 0.1f;
				int num2 = Mathf.Clamp(Mathf.FloorToInt(num), 0, values.Length - 1);
				int num3 = Mathf.Min(num2 + 1, values.Length - 1);
				return Mathf.Lerp(values[num2], values[num3], Mathf.Clamp01(num - (float)num2));
			}
		}

		private sealed class Shape
		{
			public bool IsTree;

			public float Radius;

			public float TrunkTop;

			public float Height;

			public Vector3 TrunkOffset;

			public float TrunkRadius;

			public float TrunkHeight;

			public float CanopyRadius;

			public float CanopyBottom;

			public Vector2[] ProfileCenter;

			public float[] ProfileRadius;
		}

		internal const float CellSize = 8f;

		internal const float ProfileStep = 0.1f;

		private const float ProfileHeight = 4f;

		private const float BushRadius = 1.1f;

		private readonly Terrain[] terrains;

		private readonly TerrainData[] synced;

		private readonly List<int>[] cutByTerrain;

		private readonly List<Tree> trees = new List<Tree>();

		private readonly Dictionary<int, int> firstByKey = new Dictionary<int, int>();

		private readonly List<int> nextWithKey = new List<int>();

		private readonly Dictionary<long, List<int>> cells = new Dictionary<long, List<int>>();

		private readonly HashSet<int> cut = new HashSet<int>();

		private readonly List<Vector3> foliage = new List<Vector3>();

		private readonly Dictionary<TerrainData, TerrainData> cloneSources = new Dictionary<TerrainData, TerrainData>();

		private readonly ProceduralNatureRenderer[] renderers;

		private readonly ProceduralNatureColliderCuller[] cullers;

		private readonly AuthoredTerrainFoliageBridge[] bridges;

		private readonly ProceduralCampaignLevel[] levels;

		private readonly List<GameObject> removedPrefabs = new List<GameObject>();

		private readonly List<Matrix4x4> removedPlacements = new List<Matrix4x4>();

		internal int TreeCount => trees.Count;

		internal ProceduralNatureRenderer AnyRenderer
		{
			get
			{
				if (renderers.Length == 0)
				{
					return null;
				}
				return renderers[0];
			}
		}

		internal LaserTreeForest(Scene scene)
		{
			GameObject[] source = (scene.IsValid() ? scene.GetRootGameObjects() : Array.Empty<GameObject>());
			terrains = (from terrain2 in source.SelectMany((GameObject root) => root.GetComponentsInChildren<Terrain>(includeInactive: true))
				where terrain2 != null && terrain2.terrainData != null
				select terrain2).OrderBy((Terrain terrain2) => Path(terrain2.transform), StringComparer.Ordinal).ToArray();
			synced = new TerrainData[terrains.Length];
			cutByTerrain = new List<int>[terrains.Length];
			renderers = (from renderer in source.SelectMany((GameObject root) => root.GetComponentsInChildren<ProceduralNatureRenderer>(includeInactive: true))
				where renderer != null && !renderer.RepresentsGrass
				select renderer).ToArray();
			cullers = source.SelectMany((GameObject root) => root.GetComponentsInChildren<ProceduralNatureColliderCuller>(includeInactive: true)).ToArray();
			bridges = source.SelectMany((GameObject root) => root.GetComponentsInChildren<AuthoredTerrainFoliageBridge>(includeInactive: true)).ToArray();
			levels = source.SelectMany((GameObject root) => root.GetComponentsInChildren<ProceduralCampaignLevel>(includeInactive: true)).ToArray();
			Dictionary<GameObject, Shape> dictionary = new Dictionary<GameObject, Shape>();
			for (int num = 0; num < terrains.Length; num++)
			{
				cutByTerrain[num] = new List<int>();
				Terrain terrain = terrains[num];
				TerrainData terrainData = terrain.terrainData;
				synced[num] = terrainData;
				TreePrototype[] array = terrainData.treePrototypes ?? Array.Empty<TreePrototype>();
				TreeInstance[] array2 = terrainData.treeInstances ?? Array.Empty<TreeInstance>();
				Vector3 size = terrainData.size;
				for (int num2 = 0; num2 < array2.Length; num2++)
				{
					TreeInstance original = array2[num2];
					if (original.heightScale <= 0f || original.widthScale <= 0f || (uint)original.prototypeIndex >= (uint)array.Length)
					{
						continue;
					}
					GameObject gameObject = array[original.prototypeIndex]?.prefab;
					if (!(gameObject == null) && !FoliageContentPolicy.IsDisallowed(gameObject))
					{
						if (!dictionary.TryGetValue(gameObject, out var value))
						{
							dictionary.Add(gameObject, value = Measure(gameObject));
						}
						if (!value.IsTree)
						{
							foliage.Add(terrain.transform.TransformPoint(Vector3.Scale(original.position, size)));
							continue;
						}
						Vector3 position = Vector3.Scale(original.position, size);
						Vector3 vector = terrain.transform.TransformPoint(position);
						Quaternion quaternion = terrain.transform.rotation * Quaternion.AngleAxis(original.rotation * 57.29578f, Vector3.up);
						Vector3 scale = new Vector3(original.widthScale, original.heightScale, original.widthScale);
						float num3 = Mathf.Max(1f, value.Height * original.heightScale);
						float num4 = Mathf.Clamp(value.Radius * original.widthScale, 0.12f, 0.9f);
						float num5 = Mathf.Clamp(value.TrunkTop * original.heightScale, 0.55f, Mathf.Max(0.55f, num3 * 0.6f));
						Vector3 trunkCenter = vector + quaternion * new Vector3(value.TrunkOffset.x * original.widthScale, 0f, value.TrunkOffset.z * original.widthScale);
						float trunkRadius = ((value.TrunkRadius > 0f) ? Mathf.Clamp(value.TrunkRadius * original.widthScale, 0.1f, 1.2f) : num4);
						float trunkHeight = ((value.TrunkHeight > 0f) ? Mathf.Clamp(value.TrunkHeight * original.heightScale, num5, num3) : num5);
						float canopyRadius = value.CanopyRadius * original.widthScale;
						float canopyBottom = Mathf.Clamp(value.CanopyBottom * original.heightScale, 0f, num3);
						Add(new Tree(num, num2, LaserTreeCutPolicy.Key(vector), gameObject, vector, quaternion, scale, num4, num3, num5, original, trunkCenter, trunkRadius, trunkHeight, canopyRadius, canopyBottom, value.ProfileCenter, value.ProfileRadius));
					}
				}
			}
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

		private static Shape Measure(GameObject prefab)
		{
			Shape shape = new Shape
			{
				IsTree = FinalTornadoNature.IsTree(prefab.name)
			};
			if (!shape.IsTree)
			{
				return shape;
			}
			Matrix4x4 worldToLocalMatrix = prefab.transform.worldToLocalMatrix;
			float num = 0f;
			float num2 = 0f;
			MeshFilter[] componentsInChildren = prefab.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			foreach (MeshFilter meshFilter in componentsInChildren)
			{
				if (!(meshFilter == null) && !(meshFilter.sharedMesh == null))
				{
					Matrix4x4 matrix4x = worldToLocalMatrix * meshFilter.transform.localToWorldMatrix;
					Bounds bounds = meshFilter.sharedMesh.bounds;
					Vector3 min = bounds.min;
					Vector3 max = bounds.max;
					Vector3 lhs = Vector3.positiveInfinity;
					Vector3 lhs2 = Vector3.negativeInfinity;
					for (int j = 0; j < 8; j++)
					{
						Vector3 rhs = matrix4x.MultiplyPoint3x4(new Vector3(((j & 1) == 0) ? min.x : max.x, ((j & 2) == 0) ? min.y : max.y, ((j & 4) == 0) ? min.z : max.z));
						lhs = Vector3.Min(lhs, rhs);
						lhs2 = Vector3.Max(lhs2, rhs);
					}
					num = Mathf.Max(num, lhs2.y);
					num2 = Mathf.Max(num2, Mathf.Max(lhs2.x - lhs.x, lhs2.z - lhs.z));
				}
			}
			shape.Height = num;
			MeasureTrunkAndCrown(prefab, worldToLocalMatrix, shape);
			MeasureTrunkProfile(prefab, worldToLocalMatrix, shape);
			CapsuleCollider componentInChildren = prefab.GetComponentInChildren<CapsuleCollider>(includeInactive: true);
			if (componentInChildren != null && componentInChildren.direction == 1)
			{
				Matrix4x4 matrix4x2 = worldToLocalMatrix * componentInChildren.transform.localToWorldMatrix;
				Vector3 vector = matrix4x2.MultiplyPoint3x4(componentInChildren.center);
				float num3 = Mathf.Max(((Vector3)matrix4x2.GetColumn(0)).magnitude, ((Vector3)matrix4x2.GetColumn(2)).magnitude);
				shape.Radius = componentInChildren.radius * num3;
				shape.TrunkTop = vector.y + componentInChildren.height * 0.5f * ((Vector3)matrix4x2.GetColumn(1)).magnitude;
			}
			else
			{
				shape.Radius = Mathf.Clamp(num2 * 0.045f, 0.14f, 0.55f);
				shape.TrunkTop = num * 0.3f;
			}
			return shape;
		}

		private static void MeasureTrunkAndCrown(GameObject prefab, Matrix4x4 toPrefab, Shape shape)
		{
			float num = float.PositiveInfinity;
			MeshFilter[] componentsInChildren = prefab.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			foreach (MeshFilter meshFilter in componentsInChildren)
			{
				Mesh mesh = ((meshFilter != null) ? meshFilter.sharedMesh : null);
				MeshRenderer meshRenderer = ((meshFilter != null) ? meshFilter.GetComponent<MeshRenderer>() : null);
				if (mesh == null || meshRenderer == null || mesh.subMeshCount < 2)
				{
					continue;
				}
				Matrix4x4 matrix4x = toPrefab * meshFilter.transform.localToWorldMatrix;
				Material[] sharedMaterials = meshRenderer.sharedMaterials;
				for (int j = 0; j < mesh.subMeshCount && j < sharedMaterials.Length; j++)
				{
					Bounds bounds = mesh.GetSubMesh(j).bounds;
					Vector3 min = bounds.min;
					Vector3 max = bounds.max;
					Vector3 vector = Vector3.positiveInfinity;
					Vector3 vector2 = Vector3.negativeInfinity;
					for (int k = 0; k < 8; k++)
					{
						Vector3 rhs = matrix4x.MultiplyPoint3x4(new Vector3(((k & 1) == 0) ? min.x : max.x, ((k & 2) == 0) ? min.y : max.y, ((k & 4) == 0) ? min.z : max.z));
						vector = Vector3.Min(vector, rhs);
						vector2 = Vector3.Max(vector2, rhs);
					}
					Vector3 vector3 = vector2 - vector;
					if (LaserTreeCutView.IsWoody(sharedMaterials[j]))
					{
						float num2 = vector3.x * vector3.z;
						if (!(num2 >= num))
						{
							num = num2;
							shape.TrunkOffset = new Vector3((vector.x + vector2.x) * 0.5f, 0f, (vector.z + vector2.z) * 0.5f);
							shape.TrunkRadius = Mathf.Min(vector3.x, vector3.z) * 0.5f;
							shape.TrunkHeight = vector2.y;
						}
					}
					else if (Mathf.Min(vector3.x, vector3.z) * 0.5f > shape.CanopyRadius)
					{
						shape.CanopyRadius = Mathf.Min(vector3.x, vector3.z) * 0.5f;
						shape.CanopyBottom = Mathf.Max(0f, vector.y);
					}
				}
			}
		}

		private static void MeasureTrunkProfile(GameObject prefab, Matrix4x4 toPrefab, Shape shape)
		{
			MeshFilter meshFilter = null;
			int submesh = -1;
			int num = 0;
			MeshFilter[] componentsInChildren = prefab.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			foreach (MeshFilter meshFilter2 in componentsInChildren)
			{
				Mesh mesh = ((meshFilter2 != null) ? meshFilter2.sharedMesh : null);
				MeshRenderer meshRenderer = ((meshFilter2 != null) ? meshFilter2.GetComponent<MeshRenderer>() : null);
				if (mesh == null || meshRenderer == null || !mesh.isReadable || mesh.subMeshCount < 2)
				{
					continue;
				}
				Material[] sharedMaterials = meshRenderer.sharedMaterials;
				for (int j = 0; j < mesh.subMeshCount && j < sharedMaterials.Length; j++)
				{
					if (LaserTreeCutView.IsWoody(sharedMaterials[j]))
					{
						int indexCount = (int)mesh.GetIndexCount(j);
						if (indexCount > num)
						{
							meshFilter = meshFilter2;
							submesh = j;
							num = indexCount;
						}
					}
				}
			}
			if (!(meshFilter == null))
			{
				Matrix4x4 matrix4x = toPrefab * meshFilter.transform.localToWorldMatrix;
				Vector3[] vertices = meshFilter.sharedMesh.vertices;
				for (int k = 0; k < vertices.Length; k++)
				{
					vertices[k] = matrix4x.MultiplyPoint3x4(vertices[k]);
				}
				int[] triangles = meshFilter.sharedMesh.GetTriangles(submesh);
				if (TryMeasureProfile(vertices, triangles, out var centers, out var radii))
				{
					shape.ProfileCenter = centers;
					shape.ProfileRadius = radii;
				}
			}
		}

		internal static bool TryMeasureProfile(Vector3[] vertices, int[] triangles, out Vector2[] centers, out float[] radii)
		{
			int num = Mathf.CeilToInt(40f) + 1;
			centers = new Vector2[num];
			radii = new float[num];
			bool[] array = new bool[num];
			List<Vector2> list = new List<Vector2>(64);
			List<float> list2 = new List<float>(64);
			Vector2 vector = default;
			float num2 = 0f;
			bool flag = false;
			int num3 = 0;
			for (int i = 0; i < num; i++)
			{
				float height = Mathf.Max(0.05f, (float)i * 0.1f) + 0.0007f;
				list.Clear();
				for (int j = 0; j + 2 < triangles.Length; j += 3)
				{
					Vector3 vector2 = vertices[triangles[j]];
					Vector3 vector3 = vertices[triangles[j + 1]];
					Vector3 vector4 = vertices[triangles[j + 2]];
					AddCrossing(vector2, vector3, height, list);
					AddCrossing(vector3, vector4, height, list);
					AddCrossing(vector4, vector2, height, list);
				}
				if (flag)
				{
					float reach = num2 * 1.8f + 0.08f;
					Vector2 near = vector;
					list.RemoveAll((Vector2 point) => (point - near).sqrMagnitude > reach * reach);
				}
				if (list.Count < 3)
				{
					if (flag && ++num3 >= 5)
					{
						break;
					}
					continue;
				}
				num3 = 0;
				Vector2 vector5 = (flag ? Centroid(list) : Median(list));
				float num4 = 0f;
				for (int num5 = 0; num5 < 2; num5++)
				{
					list2.Clear();
					foreach (Vector2 item in list)
					{
						list2.Add((item - vector5).magnitude);
					}
					list2.Sort();
					float limit = list2[list2.Count / 2] * 1.5f + 0.01f;
					Vector2 around = vector5;
					List<Vector2> list3 = list.FindAll((Vector2 point) => (point - around).magnitude <= limit);
					if (list3.Count >= 3)
					{
						list.Clear();
						list.AddRange(list3);
					}
					vector5 = Centroid(list);
					num4 = 0f;
					foreach (Vector2 item2 in list)
					{
						num4 += (item2 - vector5).magnitude;
					}
					num4 /= (float)list.Count;
				}
				if (!flag || (!(num4 * 1.05f < num2 * 0.6f) && !(num4 * 1.05f > num2 * 1.6f)))
				{
					centers[i] = vector5;
					radii[i] = num4 * 1.05f;
					array[i] = true;
					vector = vector5;
					num2 = radii[i];
					flag = true;
				}
			}
			if (!flag)
			{
				return false;
			}
			int num6 = Array.IndexOf(array, value: true);
			int num7 = num6;
			for (int num8 = 0; num8 < num; num8++)
			{
				if (array[num8])
				{
					num7 = num8;
					continue;
				}
				int num9 = ((num8 < num6) ? num6 : num7);
				centers[num8] = centers[num9];
				radii[num8] = radii[num9];
			}
			return true;
		}

		private static void AddCrossing(Vector3 a, Vector3 b, float height, List<Vector2> points)
		{
			if (!((a.y - height) * (b.y - height) >= 0f))
			{
				float t = (height - a.y) / (b.y - a.y);
				points.Add(new Vector2(Mathf.Lerp(a.x, b.x, t), Mathf.Lerp(a.z, b.z, t)));
			}
		}

		private static Vector2 Centroid(List<Vector2> points)
		{
			Vector2 zero = Vector2.zero;
			foreach (Vector2 point in points)
			{
				zero += point;
			}
			return zero / Mathf.Max(1, points.Count);
		}

		private static Vector2 Median(List<Vector2> points)
		{
			List<float> list = new List<float>(points.Count);
			List<float> list2 = new List<float>(points.Count);
			foreach (Vector2 point in points)
			{
				list.Add(point.x);
				list2.Add(point.y);
			}
			list.Sort();
			list2.Sort();
			return new Vector2(list[list.Count / 2], list2[list2.Count / 2]);
		}

		private void Add(Tree tree)
		{
			int count = trees.Count;
			trees.Add(tree);
			nextWithKey.Add(-1);
			if (firstByKey.TryGetValue(tree.Key, out var value))
			{
				while (nextWithKey[value] >= 0)
				{
					value = nextWithKey[value];
				}
				nextWithKey[value] = count;
			}
			else
			{
				firstByKey.Add(tree.Key, count);
			}
			float num = Mathf.Max(tree.Radius, Mathf.Max(tree.TrunkRadius, tree.CanopyRadius)) + 0.5f + 0.5f;
			float x = tree.TrunkCenter.x;
			float z = tree.TrunkCenter.z;
			int num2 = Mathf.FloorToInt((Mathf.Min(x, tree.Position.x) - num) / 8f);
			int num3 = Mathf.FloorToInt((Mathf.Max(x, tree.Position.x) + num) / 8f);
			int num4 = Mathf.FloorToInt((Mathf.Min(z, tree.Position.z) - num) / 8f);
			int num5 = Mathf.FloorToInt((Mathf.Max(z, tree.Position.z) + num) / 8f);
			for (int i = num2; i <= num3; i++)
			{
				for (int j = num4; j <= num5; j++)
				{
					long key = CellKey(i, j);
					if (!cells.TryGetValue(key, out var value2))
					{
						cells.Add(key, value2 = new List<int>(4));
					}
					value2.Add(count);
				}
			}
		}

		private static long CellKey(int x, int z)
		{
			return ((long)x << 32) ^ (uint)z;
		}

		internal bool IsCut(int key)
		{
			return cut.Contains(key);
		}

		internal bool AnyTreeWithin(Vector3 point, float radius)
		{
			float num = radius + 1.1f;
			foreach (Vector3 item in foliage)
			{
				if ((item.x - point.x) * (item.x - point.x) + (item.z - point.z) * (item.z - point.z) <= num * num)
				{
					return true;
				}
			}
			if (trees.Count == 0)
			{
				return false;
			}
			int num2 = Mathf.FloorToInt((point.x - radius) / 8f);
			int num3 = Mathf.FloorToInt((point.x + radius) / 8f);
			int num4 = Mathf.FloorToInt((point.z - radius) / 8f);
			int num5 = Mathf.FloorToInt((point.z + radius) / 8f);
			for (int i = num2; i <= num3; i++)
			{
				for (int j = num4; j <= num5; j++)
				{
					if (!cells.TryGetValue(CellKey(i, j), out var value))
					{
						continue;
					}
					foreach (int item2 in value)
					{
						Vector3 position = trees[item2].Position;
						float num6 = radius + trees[item2].Radius;
						if ((position.x - point.x) * (position.x - point.x) + (position.z - point.z) * (position.z - point.z) <= num6 * num6)
						{
							return true;
						}
					}
				}
			}
			return false;
		}

		internal void StandingTreesIn(Bounds area, List<Tree> into)
		{
			into.Clear();
			if (trees.Count == 0)
			{
				return;
			}
			int num = Mathf.FloorToInt(area.min.x / 8f);
			int num2 = Mathf.FloorToInt(area.max.x / 8f);
			int num3 = Mathf.FloorToInt(area.min.z / 8f);
			int num4 = Mathf.FloorToInt(area.max.z / 8f);
			for (int i = num; i <= num2; i++)
			{
				for (int j = num3; j <= num4; j++)
				{
					if (!cells.TryGetValue(CellKey(i, j), out var value))
					{
						continue;
					}
					foreach (int item2 in value)
					{
						Tree item = trees[item2];
						if (cut.Contains(item.Key))
						{
							continue;
						}
						float num5 = Mathf.Max(item.Radius, item.TrunkRadius);
						Vector3 trunkCenter = item.TrunkCenter;
						if (trunkCenter.x < area.min.x - num5 || trunkCenter.x > area.max.x + num5 || trunkCenter.z < area.min.z - num5 || trunkCenter.z > area.max.z + num5)
						{
							continue;
						}
						bool flag = false;
						foreach (Tree item3 in into)
						{
							if (item3.Key == item.Key)
							{
								flag = true;
								break;
							}
						}
						if (!flag)
						{
							into.Add(item);
						}
					}
				}
			}
		}

		internal bool HasCutOutside(HashSet<int> keys)
		{
			foreach (int item in cut)
			{
				if (!keys.Contains(item))
				{
					return true;
				}
			}
			return false;
		}

		internal bool TryFindTrunkHit(Ray ray, float maxDistance, out Tree hitTree, out float distance, out float height)
		{
			hitTree = default;
			distance = float.PositiveInfinity;
			height = 0f;
			Vector3 direction = ray.direction;
			if (trees.Count == 0 || direction.sqrMagnitude < 1E-08f || maxDistance <= 0f)
			{
				return false;
			}
			direction.Normalize();
			ray = new Ray(ray.origin, direction);
			float x = ray.origin.x;
			float z = ray.origin.z;
			float x2 = direction.x;
			float z2 = direction.z;
			int num = Mathf.FloorToInt(x / 8f);
			int num2 = Mathf.FloorToInt(z / 8f);
			int num3 = ((x2 > 1E-06f) ? 1 : ((x2 < -1E-06f) ? (-1) : 0));
			int num4 = ((z2 > 1E-06f) ? 1 : ((z2 < -1E-06f) ? (-1) : 0));
			float num5 = ((num3 != 0) ? (((float)(num + ((num3 > 0) ? 1 : 0)) * 8f - x) / x2) : float.PositiveInfinity);
			float num6 = ((num4 != 0) ? (((float)(num2 + ((num4 > 0) ? 1 : 0)) * 8f - z) / z2) : float.PositiveInfinity);
			float num7 = ((num3 != 0) ? (8f / Mathf.Abs(x2)) : float.PositiveInfinity);
			float num8 = ((num4 != 0) ? (8f / Mathf.Abs(z2)) : float.PositiveInfinity);
			int num9 = -1;
			for (int i = 0; i < 256; i++)
			{
				if (cells.TryGetValue(CellKey(num, num2), out var value))
				{
					foreach (int item in value)
					{
						Tree tree = trees[item];
						if (!cut.Contains(tree.Key) && LaserTreeCutPolicy.TryIntersectTree(ray, maxDistance, tree.TrunkCenter, Mathf.Max(tree.Radius, tree.TrunkRadius), tree.TrunkTop, tree.CanopyRadius, tree.CanopyBottom, tree.Height, out var distance2, out var height2) && !(distance2 >= distance))
						{
							num9 = item;
							distance = distance2;
							height = height2;
						}
					}
				}
				float num10 = Mathf.Min(num5, num6);
				if ((num9 >= 0 && distance <= num10) || num10 > maxDistance)
				{
					break;
				}
				if (num5 < num6)
				{
					num += num3;
					num5 += num7;
				}
				else
				{
					num2 += num4;
					num6 += num8;
				}
			}
			if (num9 < 0)
			{
				distance = 0f;
				return false;
			}
			hitTree = trees[num9];
			return true;
		}

		internal bool Cut(int key, out Tree first, out ProceduralNatureRenderer drawnBy)
		{
			first = default;
			drawnBy = null;
			if (!firstByKey.TryGetValue(key, out var value) || !cut.Add(key))
			{
				return false;
			}
			first = trees[value];
			removedPrefabs.Clear();
			removedPlacements.Clear();
			bool[] array = new bool[terrains.Length];
			for (int num = value; num >= 0; num = nextWithKey[num])
			{
				Tree tree = trees[num];
				cutByTerrain[tree.Terrain].Add(num);
				array[tree.Terrain] = true;
				RemoveCollider(tree, removed: true);
				removedPrefabs.Add(tree.Prefab);
				removedPlacements.Add(tree.Placement);
			}
			for (int i = 0; i < terrains.Length; i++)
			{
				if (array[i])
				{
					ZeroCutTrees(i, Writable(i));
				}
			}
			drawnBy = RemoveFromRenderers();
			return true;
		}

		internal void CutMany(IReadOnlyList<int> keys)
		{
			if (keys == null || keys.Count == 0)
			{
				return;
			}
			removedPrefabs.Clear();
			removedPlacements.Clear();
			bool[] array = new bool[terrains.Length];
			foreach (int key in keys)
			{
				if (firstByKey.TryGetValue(key, out var value) && cut.Add(key))
				{
					for (int num = value; num >= 0; num = nextWithKey[num])
					{
						Tree tree = trees[num];
						cutByTerrain[tree.Terrain].Add(num);
						array[tree.Terrain] = true;
						RemoveCollider(tree, removed: true);
						removedPrefabs.Add(tree.Prefab);
						removedPlacements.Add(tree.Placement);
					}
				}
			}
			for (int i = 0; i < terrains.Length; i++)
			{
				if (array[i])
				{
					ZeroCutTrees(i, Writable(i));
				}
			}
			if (removedPlacements.Count > 0)
			{
				RemoveFromRenderers();
			}
		}

		internal void RestoreAll()
		{
			if (cut.Count == 0)
			{
				return;
			}
			for (int i = 0; i < terrains.Length; i++)
			{
				List<int> list = cutByTerrain[i];
				if (list.Count == 0)
				{
					continue;
				}
				Terrain terrain = terrains[i];
				TerrainData terrainData = ((terrain != null) ? terrain.terrainData : null);
				if (terrainData != null && IsRuntimeOwned(terrainData))
				{
					TreeInstance[] treeInstances = terrainData.treeInstances;
					foreach (int item in list)
					{
						if (trees[item].Index < treeInstances.Length)
						{
							treeInstances[trees[item].Index] = trees[item].Original;
						}
					}
					TerrainTreeRemoval.Apply(terrain, terrainData, treeInstances, -1);
				}
				foreach (int item2 in list)
				{
					RemoveCollider(trees[item2], removed: false);
				}
				list.Clear();
			}
			cut.Clear();
			AuthoredTerrainFoliageBridge[] array = bridges;
			foreach (AuthoredTerrainFoliageBridge authoredTerrainFoliageBridge in array)
			{
				if (authoredTerrainFoliageBridge != null)
				{
					authoredTerrainFoliageBridge.RebuildRuntimeTrees();
				}
			}
		}

		internal void Sync()
		{
			if (cut.Count == 0)
			{
				return;
			}
			for (int i = 0; i < terrains.Length; i++)
			{
				Terrain terrain = terrains[i];
				if (terrain == null || terrain.terrainData == synced[i])
				{
					continue;
				}
				synced[i] = terrain.terrainData;
				List<int> list = cutByTerrain[i];
				if (list.Count == 0 || synced[i] == null)
				{
					continue;
				}
				bool flag = false;
				foreach (int item in list)
				{
					if (trees[item].Index < synced[i].treeInstanceCount && synced[i].GetTreeInstance(trees[item].Index).heightScale > 0f)
					{
						flag = true;
						break;
					}
				}
				if (!flag)
				{
					continue;
				}
				ZeroCutTrees(i, Writable(i));
				removedPrefabs.Clear();
				removedPlacements.Clear();
				foreach (int item2 in list)
				{
					removedPrefabs.Add(trees[item2].Prefab);
					removedPlacements.Add(trees[item2].Placement);
				}
				RemoveFromRenderers();
			}
		}

		internal bool DrawsOwnTrees(int terrainIndex)
		{
			if ((uint)terrainIndex < (uint)terrains.Length && terrains[terrainIndex] != null)
			{
				return terrains[terrainIndex].drawTreesAndFoliage;
			}
			return false;
		}

		internal float GroundHeight(Vector3 point, float fallback)
		{
			Terrain[] array = terrains;
			foreach (Terrain terrain in array)
			{
				if (!(terrain == null) && !(terrain.terrainData == null))
				{
					Vector3 position = terrain.transform.position;
					Vector3 size = terrain.terrainData.size;
					if (!(point.x < position.x) && !(point.z < position.z) && !(point.x > position.x + size.x) && !(point.z > position.z + size.z))
					{
						return terrain.SampleHeight(point) + position.y;
					}
				}
			}
			return fallback;
		}

		private void ZeroCutTrees(int terrainIndex, TerrainData data)
		{
			if (data == null)
			{
				return;
			}
			TreeInstance[] treeInstances = data.treeInstances;
			int collisionFreePrototype = TerrainTreeRemoval.CollisionFreePrototype(data.treePrototypes);
			foreach (int item in cutByTerrain[terrainIndex])
			{
				if (trees[item].Index < treeInstances.Length)
				{
					treeInstances[trees[item].Index] = TerrainTreeRemoval.Removed(treeInstances[trees[item].Index], collisionFreePrototype);
				}
			}
			TerrainTreeRemoval.Apply(terrains[terrainIndex], data, treeInstances, collisionFreePrototype);
		}

		private void RemoveCollider(Tree tree, bool removed)
		{
			ProceduralNatureColliderCuller[] array = cullers;
			foreach (ProceduralNatureColliderCuller proceduralNatureColliderCuller in array)
			{
				if (proceduralNatureColliderCuller != null)
				{
					proceduralNatureColliderCuller.SetStormTreeRemoved(tree.Position, removed);
				}
			}
		}

		private ProceduralNatureRenderer RemoveFromRenderers()
		{
			ProceduralNatureRenderer proceduralNatureRenderer = null;
			ProceduralNatureRenderer[] array = renderers;
			foreach (ProceduralNatureRenderer proceduralNatureRenderer2 in array)
			{
				if (proceduralNatureRenderer2 != null && proceduralNatureRenderer2.RemoveRuntimeTrees(removedPrefabs, removedPlacements) > 0 && proceduralNatureRenderer == null)
				{
					proceduralNatureRenderer = proceduralNatureRenderer2;
				}
			}
			return proceduralNatureRenderer;
		}

		private TerrainData Writable(int terrainIndex)
		{
			Terrain terrain = terrains[terrainIndex];
			TerrainData terrainData = ((terrain != null) ? terrain.terrainData : null);
			if (terrainData == null)
			{
				return null;
			}
			if (!IsRuntimeOwned(terrainData))
			{
				TerrainData terrainData2 = UnityEngine.Object.Instantiate(terrainData);
				terrainData2.name = terrainData.name + " (laser-cut trees)";
				terrainData2.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
				cloneSources[terrainData2] = terrainData;
				terrain.terrainData = terrainData2;
				if (terrain.TryGetComponent<TerrainCollider>(out var component))
				{
					component.terrainData = terrainData2;
				}
				terrainData = terrainData2;
			}
			synced[terrainIndex] = terrainData;
			return terrainData;
		}

		private bool IsRuntimeOwned(TerrainData data)
		{
			if (cloneSources.ContainsKey(data) || (data.hideFlags & HideFlags.DontSaveInEditor) != HideFlags.None)
			{
				return true;
			}
			ProceduralCampaignLevel[] array = levels;
			foreach (ProceduralCampaignLevel proceduralCampaignLevel in array)
			{
				if (proceduralCampaignLevel != null && proceduralCampaignLevel.OwnsRuntimeTerrainData(data))
				{
					return true;
				}
			}
			return false;
		}

		public void Dispose()
		{
			Terrain[] array = terrains;
			foreach (Terrain terrain in array)
			{
				TerrainData terrainData = ((terrain != null) ? terrain.terrainData : null);
				if (!(terrainData == null) && cloneSources.TryGetValue(terrainData, out var value) && !(value == null))
				{
					terrain.terrainData = value;
					if (terrain.TryGetComponent<TerrainCollider>(out var component) && component.terrainData == terrainData)
					{
						component.terrainData = value;
					}
					cloneSources.Remove(terrainData);
					if (Application.isPlaying)
					{
						UnityEngine.Object.Destroy(terrainData);
					}
					else
					{
						UnityEngine.Object.DestroyImmediate(terrainData);
					}
				}
			}
			cloneSources.Clear();
		}
	}
}
