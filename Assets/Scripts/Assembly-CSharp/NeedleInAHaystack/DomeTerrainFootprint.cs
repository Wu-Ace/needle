using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	public sealed class DomeTerrainFootprint : IDisposable
	{
		private sealed class Patch
		{
			public Terrain terrain;

			public TerrainData data;

			public TerrainData original;

			public int x;

			public int z;

			public float[,,] paint;

			public int detailX;

			public int detailZ;

			public readonly List<int[,]> details = new List<int[,]>();
		}

		private readonly List<Patch> patches = new List<Patch>();

		private TerrainData lastMain;

		private Vector3 lastCenter;

		private float lastRadius = -1f;

		private float nextCheck;

		public const float InnerEdge = 0.6f;

		public const float PathOuter = 0.8f;

		public const float WornPeak = 0.3f;

		public const float OuterEdge = 2.2f;

		public const float Wobble = 0.5f;

		public const float Margin = 3f;

		public void Tick(Terrain main, TerrainData runtimeData, Vector3 center, float radius)
		{
			if (Time.unscaledTime < nextCheck)
			{
				return;
			}
			nextCheck = Time.unscaledTime + 0.5f;
			if (main == null || runtimeData == null || radius <= 0f || (runtimeData == lastMain && (center - lastCenter).sqrMagnitude < 0.0001f && Mathf.Abs(radius - lastRadius) < 0.001f))
			{
				return;
			}
			Dispose();
			lastMain = runtimeData;
			lastCenter = center;
			lastRadius = radius;
			Terrain[] activeTerrains = Terrain.activeTerrains;
			foreach (Terrain terrain in activeTerrains)
			{
				if (terrain.gameObject.scene != main.gameObject.scene || terrain.terrainData == null)
				{
					continue;
				}
				TerrainData terrainData = terrain.terrainData;
				Vector3 position = terrain.transform.position;
				Vector3 size = terrainData.size;
				float num = radius + 3f;
				if (center.x + num < position.x || center.x - num > position.x + size.x || center.z + num < position.z || center.z - num > position.z + size.z)
				{
					continue;
				}
				int num2 = FindPathLayer(terrainData);
				if (num2 < 0)
				{
					continue;
				}
				int edgeLayer = FindLayer(terrainData, "Worn Soil Edge");
				bool flag = terrain == main && terrainData == runtimeData;
				Patch patch = new Patch
				{
					terrain = terrain,
					original = (flag ? null : terrainData),
					data = (flag ? terrainData : UnityEngine.Object.Instantiate(terrainData))
				};
				if (!flag)
				{
					patch.data.name = terrainData.name + " (runtime dome footprint)";
					patch.data.hideFlags = HideFlags.DontSave;
					terrain.terrainData = patch.data;
					if (terrain.TryGetComponent<TerrainCollider>(out var component))
					{
						component.terrainData = patch.data;
					}
				}
				Paint(patch, position, center, radius, num2, edgeLayer);
				patches.Add(patch);
			}
		}

		public static int FindPathLayer(TerrainData data)
		{
			return FindLayer(data, "Packed Path Detail");
		}

		private static int FindLayer(TerrainData data, string prefix)
		{
			TerrainLayer[] terrainLayers = data.terrainLayers;
			for (int i = 0; i < terrainLayers.Length; i++)
			{
				if (terrainLayers[i] != null && terrainLayers[i].name.StartsWith(prefix, StringComparison.Ordinal))
				{
					return i;
				}
			}
			return -1;
		}

		public static float EdgeDistance(Vector2 point, Vector2 center)
		{
			return Vector2.Distance(point, center) + (Mathf.PerlinNoise(point.x * 0.18f + 17.3f, point.y * 0.18f + 5.1f) - 0.5f) * 2f * 0.5f;
		}

		public static void Blend(float distance, float radius, out float path, out float worn)
		{
			path = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius - 0.6f, radius + 0.8f, distance));
			float num = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius - 0.6f, radius + 0.3f, distance));
			float num2 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius + 0.3f, radius + 2.2f, distance));
			worn = 0.6f * num * num2 * (1f - path);
		}

		public static float GrassKept(float distance, float radius)
		{
			return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius - 0.4f, radius + 2.2f - 0.6f, distance));
		}

		private static void Paint(Patch patch, Vector3 origin, Vector3 center, float radius, int pathLayer, int edgeLayer)
		{
			TerrainData data = patch.data;
			Vector3 size = data.size;
			int alphamapWidth = data.alphamapWidth;
			int alphamapHeight = data.alphamapHeight;
			Vector2 center2 = new Vector2(center.x, center.z);
			Region(origin, size, center, radius + 3f, alphamapWidth, alphamapHeight, out var x, out var z, out var width, out var height);
			patch.x = x;
			patch.z = z;
			patch.paint = data.GetAlphamaps(x, z, width, height);
			float[,,] array = (float[,,])patch.paint.Clone();
			for (int i = 0; i < height; i++)
			{
				for (int j = 0; j < width; j++)
				{
					Blend(EdgeDistance(new Vector2(origin.x + (float)(x + j) * size.x / (float)(alphamapWidth - 1), origin.z + (float)(z + i) * size.z / (float)(alphamapHeight - 1)), center2), radius, out var path, out var worn);
					if (edgeLayer < 0)
					{
						worn = 0f;
					}
					float num = Mathf.Max(0f, 1f - path - worn);
					for (int k = 0; k < array.GetLength(2); k++)
					{
						array[i, j, k] = array[i, j, k] * num + ((k == pathLayer) ? path : 0f) + ((k == edgeLayer) ? worn : 0f);
					}
				}
			}
			data.SetAlphamaps(x, z, array);
			if (data.detailWidth <= 0 || data.detailHeight <= 0)
			{
				return;
			}
			Region(origin, size, center, radius + 3f, data.detailWidth, data.detailHeight, out x, out z, out width, out height);
			patch.detailX = x;
			patch.detailZ = z;
			for (int l = 0; l < data.detailPrototypes.Length; l++)
			{
				int[,] detailLayer = data.GetDetailLayer(x, z, width, height, l);
				patch.details.Add(detailLayer);
				int[,] array2 = (int[,])detailLayer.Clone();
				for (int m = 0; m < height; m++)
				{
					for (int n = 0; n < width; n++)
					{
						float num2 = GrassKept(EdgeDistance(new Vector2(origin.x + (float)(x + n) * size.x / (float)(data.detailWidth - 1), origin.z + (float)(z + m) * size.z / (float)(data.detailHeight - 1)), center2), radius);
						float num3 = ((float)((n * 7 + m * 13) % 16) + 0.5f) / 16f;
						array2[m, n] = Mathf.FloorToInt((float)array2[m, n] * num2 + num3 * ((num2 < 1f) ? 1f : 0f));
						if (num2 <= 0f)
						{
							array2[m, n] = 0;
						}
					}
				}
				data.SetDetailLayer(x, z, l, array2);
			}
		}

		private static void Region(Vector3 origin, Vector3 size, Vector3 center, float radius, int w, int h, out int x, out int z, out int width, out int height)
		{
			x = Mathf.Clamp(Mathf.FloorToInt((center.x - radius - origin.x) / size.x * (float)(w - 1)), 0, w - 1);
			z = Mathf.Clamp(Mathf.FloorToInt((center.z - radius - origin.z) / size.z * (float)(h - 1)), 0, h - 1);
			int num = Mathf.Clamp(Mathf.CeilToInt((center.x + radius - origin.x) / size.x * (float)(w - 1)), 0, w - 1);
			int num2 = Mathf.Clamp(Mathf.CeilToInt((center.z + radius - origin.z) / size.z * (float)(h - 1)), 0, h - 1);
			width = num - x + 1;
			height = num2 - z + 1;
		}

		public void Dispose()
		{
			foreach (Patch patch in patches)
			{
				if (patch.data == null)
				{
					continue;
				}
				if (patch.original != null)
				{
					if (patch.terrain != null && patch.terrain.terrainData == patch.data)
					{
						patch.terrain.terrainData = patch.original;
						if (patch.terrain.TryGetComponent<TerrainCollider>(out var component))
						{
							component.terrainData = patch.original;
						}
					}
					if (Application.isPlaying)
					{
						UnityEngine.Object.Destroy(patch.data);
					}
					else
					{
						UnityEngine.Object.DestroyImmediate(patch.data);
					}
				}
				else if (patch.paint != null)
				{
					patch.data.SetAlphamaps(patch.x, patch.z, patch.paint);
					for (int i = 0; i < patch.details.Count; i++)
					{
						patch.data.SetDetailLayer(patch.detailX, patch.detailZ, i, patch.details[i]);
					}
				}
			}
			patches.Clear();
			lastMain = null;
			lastRadius = -1f;
		}
	}
}
