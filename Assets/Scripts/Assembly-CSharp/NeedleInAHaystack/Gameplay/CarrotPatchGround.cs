using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class CarrotPatchGround : MonoBehaviour
	{
		private sealed class Patch
		{
			public Terrain terrain;

			public TerrainData data;

			public TerrainData original;

			public int x;

			public int z;

			public float[,,] before;
		}

		private readonly List<Patch> patches = new List<Patch>();

		internal static bool Ensure(CarrotFindItem carrot)
		{
			HaystackDirector haystackDirector = carrot.SourceDirector ?? HaystackDirector.ActiveLocalDirector;
			if (!carrot.IsPlanted)
			{
				return true;
			}
			if (haystackDirector == null || haystackDirector.gameObject.scene != carrot.gameObject.scene)
			{
				return false;
			}
			if (haystackDirector.transform.Find("Carrot patch soil") != null)
			{
				return true;
			}
			int num = (int)carrot.FindId - -1325400064;
			Vector3 vector = carrot.transform.position - new Vector3(((float)(num % 4) - 1.5f) * 0.9f, 0f, (float)(num / 4 - 1) * 0.9f);
			GameObject obj = new GameObject("Carrot patch soil");
			obj.transform.SetParent(haystackDirector.transform, worldPositionStays: false);
			obj.transform.position = vector;
			obj.AddComponent<CarrotPatchGround>().Build(vector);
			return true;
		}

		internal static int FindSoilLayer(TerrainData data)
		{
			TerrainLayer[] terrainLayers = data.terrainLayers;
			for (int i = 0; i < terrainLayers.Length; i++)
			{
				if (terrainLayers[i] != null && terrainLayers[i].name.StartsWith("TerrainLayer_02", StringComparison.Ordinal))
				{
					return i;
				}
			}
			return -1;
		}

		internal static float Coverage(Vector2 point, Vector2 center)
		{
			Vector2 vector = point - center;
			float num = Mathf.PerlinNoise(point.x * 0.8f + 17f, point.y * 0.8f + 31f);
			float num2 = Mathf.Max(Mathf.Abs(vector.x) / 2.35f, Mathf.Abs(vector.y) / 1.9f);
			return (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, num2 + (num - 0.5f) * 0.13f))) * Mathf.Lerp(0.68f, 0.94f, num);
		}

		private void Build(Vector3 center)
		{
			Terrain[] activeTerrains = Terrain.activeTerrains;
			foreach (Terrain terrain in activeTerrains)
			{
				if (terrain.gameObject.scene != base.gameObject.scene || terrain.terrainData == null)
				{
					continue;
				}
				TerrainData terrainData = terrain.terrainData;
				Vector3 position = terrain.transform.position;
				Vector3 size = terrainData.size;
				if (center.x + 2.6f < position.x || center.x - 2.6f > position.x + size.x || center.z + 2.2f < position.z || center.z - 2.2f > position.z + size.z)
				{
					continue;
				}
				int num = FindSoilLayer(terrainData);
				if (num < 0)
				{
					continue;
				}
				bool flag = terrainData.name.StartsWith("Runtime_", StringComparison.Ordinal) || (terrainData.hideFlags & HideFlags.DontSave) != 0;
				Patch patch = new Patch
				{
					terrain = terrain,
					original = (flag ? null : terrainData),
					data = (flag ? terrainData : UnityEngine.Object.Instantiate(terrainData))
				};
				if (!flag)
				{
					patch.data.name = terrainData.name + " (runtime carrot soil)";
					patch.data.hideFlags = HideFlags.DontSave;
					terrain.terrainData = patch.data;
					if (terrain.TryGetComponent<TerrainCollider>(out var component))
					{
						component.terrainData = patch.data;
					}
				}
				int alphamapWidth = patch.data.alphamapWidth;
				int alphamapHeight = patch.data.alphamapHeight;
				patch.x = Mathf.Clamp(Mathf.FloorToInt((center.x - 2.6f - position.x) / size.x * (float)(alphamapWidth - 1)), 0, alphamapWidth - 1);
				patch.z = Mathf.Clamp(Mathf.FloorToInt((center.z - 2.2f - position.z) / size.z * (float)(alphamapHeight - 1)), 0, alphamapHeight - 1);
				int num2 = Mathf.Clamp(Mathf.CeilToInt((center.x + 2.6f - position.x) / size.x * (float)(alphamapWidth - 1)), 0, alphamapWidth - 1);
				int num3 = Mathf.Clamp(Mathf.CeilToInt((center.z + 2.2f - position.z) / size.z * (float)(alphamapHeight - 1)), 0, alphamapHeight - 1);
				patch.before = patch.data.GetAlphamaps(patch.x, patch.z, num2 - patch.x + 1, num3 - patch.z + 1);
				float[,,] array = (float[,,])patch.before.Clone();
				for (int j = 0; j < array.GetLength(0); j++)
				{
					for (int k = 0; k < array.GetLength(1); k++)
					{
						float t = Coverage(new Vector2(position.x + (float)(patch.x + k) * size.x / (float)(alphamapWidth - 1), position.z + (float)(patch.z + j) * size.z / (float)(alphamapHeight - 1)), new Vector2(center.x, center.z));
						for (int l = 0; l < array.GetLength(2); l++)
						{
							array[j, k, l] = Mathf.Lerp(array[j, k, l], (l == num) ? 1 : 0, t);
						}
					}
				}
				patch.data.SetAlphamaps(patch.x, patch.z, array);
				patches.Add(patch);
			}
		}

		private void OnDisable()
		{
			foreach (Patch patch in patches)
			{
				if (patch.data == null)
				{
					continue;
				}
				if (patch.original == null)
				{
					patch.data.SetAlphamaps(patch.x, patch.z, patch.before);
					continue;
				}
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
			patches.Clear();
		}
	}
}
