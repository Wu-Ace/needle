using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class BushSnakePopulation
	{
		public const int MaximumCount = 4;

		public const float WakeDistance = 5f;

		public const float MinimumSeparation = 16f;

		public static List<SnakeSpawnPoint> GenerateLayout(HaystackDirector director)
		{
			List<Vector3> list = new List<Vector3>();
			if (director == null)
			{
				return new List<SnakeSpawnPoint>();
			}
			Transform transform = null;
			GameObject[] rootGameObjects = director.gameObject.scene.GetRootGameObjects();
			for (int i = 0; i < rootGameObjects.Length; i++)
			{
				Transform[] componentsInChildren = rootGameObjects[i].GetComponentsInChildren<Transform>(includeInactive: true);
				foreach (Transform transform2 in componentsInChildren)
				{
					if (transform2.name == "Play Area Fence")
					{
						transform = transform2;
						break;
					}
				}
			}
			if (transform == null)
			{
				return new List<SnakeSpawnPoint>();
			}
			float num = float.PositiveInfinity;
			Collider[] componentsInChildren2 = transform.GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider collider in componentsInChildren2)
			{
				if (collider.name.Contains("Fence Safety Wall"))
				{
					Vector3 vector = collider.bounds.center - transform.position;
					vector.y = 0f;
					if (vector.magnitude > 1f)
					{
						num = Mathf.Min(num, vector.magnitude);
					}
				}
			}
			if (!float.IsFinite(num))
			{
				return new List<SnakeSpawnPoint>();
			}
			Terrain[] activeTerrains = Terrain.activeTerrains;
			ProceduralNatureRenderer[] array = UnityEngine.Object.FindObjectsByType<ProceduralNatureRenderer>(FindObjectsSortMode.None);
			foreach (ProceduralNatureRenderer proceduralNatureRenderer in array)
			{
				if (proceduralNatureRenderer.RepresentsGrass || proceduralNatureRenderer.gameObject.scene != director.gameObject.scene)
				{
					continue;
				}
				IReadOnlyList<GameObject> currentPrefabs = proceduralNatureRenderer.CurrentPrefabs;
				foreach (ProceduralNaturePlacement currentPlacement in proceduralNatureRenderer.CurrentPlacements)
				{
					int prefabIndex = currentPlacement.PrefabIndex;
					if (prefabIndex < 0 || prefabIndex >= currentPrefabs.Count || currentPrefabs[prefabIndex] == null || currentPrefabs[prefabIndex].name.IndexOf("Bush", StringComparison.OrdinalIgnoreCase) < 0)
					{
						continue;
					}
					Vector3 position = currentPlacement.Position;
					if (!IsInsideOuterBand(position, transform.position, num))
					{
						continue;
					}
					Terrain[] array2 = activeTerrains;
					foreach (Terrain terrain in array2)
					{
						if (terrain.gameObject.scene != director.gameObject.scene || terrain.terrainData == null)
						{
							continue;
						}
						Vector3 vector2 = position - terrain.transform.position;
						Vector3 size = terrain.terrainData.size;
						if (vector2.x < 0f || vector2.z < 0f || vector2.x > size.x || vector2.z > size.z)
						{
							continue;
						}
						if (!(terrain.terrainData.GetSteepness(vector2.x / size.x, vector2.z / size.z) > 32f))
						{
							position.y = terrain.SampleHeight(position) + terrain.transform.position.y + 0.12f;
							if (Mathf.Abs(currentPlacement.Position.y - position.y) < 1f)
							{
								list.Add(position);
							}
						}
						break;
					}
				}
			}
			return SelectBushes(list, director.LayoutSeed);
		}

		public static bool IsInsideOuterBand(Vector3 point, Vector3 center, float radius)
		{
			if (!float.IsFinite(radius) || radius < 12f)
			{
				return false;
			}
			Vector3 vector = point - center;
			vector.y = 0f;
			float magnitude = vector.magnitude;
			if (magnitude >= radius * 0.64f)
			{
				return magnitude <= radius - 4f;
			}
			return false;
		}

		public static List<SnakeSpawnPoint> SelectBushes(IReadOnlyList<Vector3> bushes, int seed)
		{
			List<SnakeSpawnPoint> list = new List<SnakeSpawnPoint>(4);
			System.Random random = new System.Random(seed ^ 0x42555348);
			int num = random.Next(2, 5);
			List<Vector3> list2 = new List<Vector3>(bushes);
			list2.Sort((Vector3 a, Vector3 b) => (a.x == b.x) ? a.z.CompareTo(b.z) : a.x.CompareTo(b.x));
			for (int num2 = list2.Count - 1; num2 > 0; num2--)
			{
				int num3 = random.Next(num2 + 1);
				List<Vector3> list3 = list2;
				int index = num2;
				List<Vector3> list4 = list2;
				int index2 = num3;
				Vector3 vector = list2[num3];
				Vector3 vector2 = list2[num2];
				Vector3 vector3 = (list3[index] = vector);
				vector3 = (list4[index2] = vector2);
			}
			foreach (Vector3 item in list2)
			{
				if (random.NextDouble() > 0.25)
				{
					continue;
				}
				bool flag = true;
				foreach (SnakeSpawnPoint item2 in list)
				{
					Vector3 vector6 = item - item2.Pose.position;
					vector6.y = 0f;
					if (vector6.sqrMagnitude < 256f)
					{
						flag = false;
						break;
					}
				}
				if (flag)
				{
					list.Add(new SnakeSpawnPoint(-1, -1, new Pose(item, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f)), random.Next()));
					if (list.Count >= num)
					{
						break;
					}
				}
			}
			return list;
		}
	}
}
