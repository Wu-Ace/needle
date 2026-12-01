using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class SurfaceRockPopulation
	{
		public const int RockCount = 15;

		private const uint RockIdPrefix = 3221225472u;

		internal static bool IsSurfaceRockId(uint findId) => (findId & 0xF0000000u) == RockIdPrefix;

		private const int CandidateAttemptsPerRock = 96;

		private const float GrassClearance = 0.65f;

		public static void EnsureForRunServer(HaystackDirector director)
		{
			if (!CanSpawn(director))
			{
				return;
			}
			int num = CountLiveRocks(director);
			if (num >= RockCount || director.SurfaceRockPlacement != null)
			{
				return;
			}
			BuriedFindRuntimeCoordinator.RequestReconciliationServer(director);
			Schedule(director);
		}

		public static void ResetForRunServer(HaystackDirector director)
		{
			if (!CanSpawn(director))
			{
				return;
			}
			Schedule(director);
		}

		private static void Schedule(HaystackDirector director)
		{
			Cancel(director);
			director.SurfaceRockPlacement = director.StartCoroutine(SpawnMissingServer(director));
		}

		internal static void Cancel(HaystackDirector director)
		{
			if (director.SurfaceRockPlacement != null)
				director.StopCoroutine(director.SurfaceRockPlacement);
			director.SurfaceRockPlacement = null;
		}

		private static IEnumerator SpawnMissingServer(HaystackDirector director)
		{
			yield return null;
			ResolveFence(director, out var center, out var radius);
			Vector3 domeCenterWorld = director.DomeCenterWorld;
			float num = Mathf.Max(director.DomeRadius + 3f, 5.5f);
			float num2 = radius + Vector2.Distance(new Vector2(center.x, center.z), new Vector2(domeCenterWorld.x, domeCenterWorld.z));
			Terrain[] activeTerrains = Terrain.activeTerrains;
			List<Vector3> list = new List<Vector3>(15);
			HashSet<uint> hashSet = new HashSet<uint>();
			double sliceStart = Time.realtimeSinceStartupAsDouble;
			for (int i = 0; i < director.BuriedFindCount; i++)
			{
				if (director.TryGetBuriedFindSnapshot(i, out var snapshot) && snapshot != null && snapshot.type == 8)
				{
					hashSet.Add(snapshot.findId);
					BuriedFindItem buriedFindItem = BuriedFindItem.FindSpawnedById(snapshot.findId);
					if (!(buriedFindItem == null) && buriedFindItem.IsSpawned && buriedFindItem.gameObject.activeInHierarchy)
					{
						list.Add(buriedFindItem.transform.position);

					}
				}
			}
			if (activeTerrains.Length == 0 || num2 <= num)
			{
				director.SurfaceRockPlacement = null;
			yield break;
			}
			for (int j = 0; j < RockCount; j++)
			{
				uint num4 = ResolveFindId(director.LayoutSeed, j);
				if (hashSet.Contains(num4))
				{
					continue;
				}
				bool flag = false;
				for (int k = 0; k < CandidateAttemptsPerRock; k++)
				{
					if (Time.realtimeSinceStartupAsDouble - sliceStart >= 0.003)
					{
						yield return null;
						sliceStart = Time.realtimeSinceStartupAsDouble;
					}
					uint num5 = Mix((uint)(director.LayoutSeed ^ ((j + 1) * -1640531527) ^ ((k + 1) * -2048144789)));
					float f = (float)(num5 & 0xFFFF) / 65535f * MathF.PI * 2f;
					float t = (float)((num5 >> 16) & 0xFFFF) / 65535f;
					float num6 = ((j % 3 != 2) ? Mathf.Min(num2, num + 16f) : num2);
					if (num6 <= num)
					{
						continue;
					}
					float num7 = Mathf.Sqrt(Mathf.Lerp(num * num, num6 * num6, t));
					Vector3 vector = domeCenterWorld + new Vector3(Mathf.Cos(f) * num7, 0f, Mathf.Sin(f) * num7);
					if (!IsOutsidePileInsideFence(vector, domeCenterWorld, director.DomeRadius, center, radius) || !director.OutsideHayFootprints(vector, 3f) || !TerrainSandService.TryGetTerrainHeight(vector, activeTerrains, out var height))
					{
						continue;
					}
					vector.y = height + 0.18f;
					if (IsSeparated(vector, list, 1.35f) && HasWalkableGround(vector) && IsGrassyGround(vector, activeTerrains))
					{
						float y = (float)((Mix(num5 ^ 0x524F434B) >> 8) & 0xFFFF) / 65535f * 360f;
						Pose pose = new Pose(vector, Quaternion.Euler(0f, y, 0f));
						if (!(BuriedFindRuntimeCoordinator.SpawnSurfaceRockServer(director, num4, pose, out var _) == null))
						{
							list.Add(vector);
							hashSet.Add(num4);

							flag = true;
							break;
						}
					}
				}
				if (!flag)
				{
					Debug.LogWarning($"Surface rock {j + 1}/{15} had no safe placement.");
				}
			}
			director.SurfaceRockPlacement = null;
			yield break;
		}

		private static int CountLiveRocks(HaystackDirector director)
		{
			int num = 0;
			for (int i = 0; i < director.BuriedFindCount; i++)
			{
				if (director.TryGetBuriedFindSnapshot(i, out var snapshot) && snapshot != null && snapshot.type == 8 && snapshot.lifecycle != 4)
				{
					BuriedFindItem buriedFindItem = BuriedFindItem.FindSpawnedById(snapshot.findId);
					if (buriedFindItem != null && buriedFindItem.IsSpawned && buriedFindItem.gameObject.activeInHierarchy)
					{
						num++;
					}
				}
			}
			return num;
		}

		private static bool HasWalkableGround(Vector3 position)
		{
			if (Physics.Raycast(position + Vector3.up * 1.2f, Vector3.down, out var hitInfo, 2.4f, -1, QueryTriggerInteraction.Ignore))
			{
				return Vector3.Dot(hitInfo.normal, Vector3.up) >= 0.72f;
			}
			return false;
		}

		internal static bool IsOutsidePileInsideFence(Vector3 position, Vector3 domeCenter, float domeRadius, Vector3 fenceCenter, float fenceRadius)
		{
			Vector2 a = new Vector2(position.x, position.z);
			if (Vector2.Distance(a, new Vector2(domeCenter.x, domeCenter.z)) >= domeRadius + 3f)
			{
				return Vector2.Distance(a, new Vector2(fenceCenter.x, fenceCenter.z)) <= fenceRadius - 3.5f;
			}
			return false;
		}

		internal static bool IsGrassyGround(Vector3 position, Terrain[] terrains)
		{
			foreach (Terrain terrain in terrains)
			{
				if (terrain == null || !terrain.isActiveAndEnabled || terrain.terrainData == null)
				{
					continue;
				}
				TerrainData terrainData = terrain.terrainData;
				Vector3 vector = position - terrain.transform.position;
				Vector3 size = terrainData.size;
				if (vector.x < 0.65f || vector.z < 0.65f || vector.x > size.x - 0.65f || vector.z > size.z - 0.65f)
				{
					continue;
				}
				if (terrainData.GetSteepness(vector.x / size.x, vector.z / size.z) >= 22f)
				{
					return false;
				}
				TerrainLayer[] terrainLayers = terrainData.terrainLayers;
				if (terrainLayers.Length == 0)
				{
					return false;
				}
				int alphamapWidth = terrainData.alphamapWidth;
				int alphamapHeight = terrainData.alphamapHeight;
				int num = Mathf.Clamp(Mathf.FloorToInt((vector.x - 0.65f) / size.x * (float)(alphamapWidth - 1)), 0, alphamapWidth - 1);
				int num2 = Mathf.Clamp(Mathf.FloorToInt((vector.z - 0.65f) / size.z * (float)(alphamapHeight - 1)), 0, alphamapHeight - 1);
				int num3 = Mathf.Clamp(Mathf.CeilToInt((vector.x + 0.65f) / size.x * (float)(alphamapWidth - 1)), 0, alphamapWidth - 1);
				int num4 = Mathf.Clamp(Mathf.CeilToInt((vector.z + 0.65f) / size.z * (float)(alphamapHeight - 1)), 0, alphamapHeight - 1);
				float[,,] alphamaps = terrainData.GetAlphamaps(num, num2, num3 - num + 1, num4 - num2 + 1);
				bool[] array = new bool[terrainLayers.Length];
				bool[] array2 = new bool[terrainLayers.Length];
				for (int j = 0; j < terrainLayers.Length; j++)
				{
					if (!(terrainLayers[j] == null))
					{
						string name = terrainLayers[j].name;
						array[j] = name.StartsWith("TerrainLayer_00", StringComparison.Ordinal) || name.StartsWith("TerrainLayer_03", StringComparison.Ordinal) || name.IndexOf("grass", StringComparison.OrdinalIgnoreCase) >= 0;
						array2[j] = name.StartsWith("TerrainLayer_02", StringComparison.Ordinal) || name.StartsWith("TerrainLayer_04", StringComparison.Ordinal) || name.IndexOf("path", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("cliff", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("rock", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("sand", StringComparison.OrdinalIgnoreCase) >= 0 || name.StartsWith("Worn Soil Edge", StringComparison.Ordinal);
					}
				}
				for (int k = 0; k < alphamaps.GetLength(0); k++)
				{
					for (int l = 0; l < alphamaps.GetLength(1); l++)
					{
						float num5 = 0f;
						float num6 = 0f;
						for (int m = 0; m < terrainLayers.Length; m++)
						{
							if (array[m])
							{
								num5 += alphamaps[k, l, m];
							}
							if (array2[m])
							{
								num6 += alphamaps[k, l, m];
							}
						}
						if (num5 < 0.5f || num6 > 0.02f)
						{
							return false;
						}
					}
				}
				return true;
			}
			return false;
		}

		private static bool IsSeparated(Vector3 candidate, IReadOnlyList<Vector3> accepted, float distance)
		{
			float num = distance * distance;
			for (int i = 0; i < accepted.Count; i++)
			{
				if ((candidate - accepted[i]).sqrMagnitude < num)
				{
					return false;
				}
			}
			return true;
		}

		private static void ResolveFence(HaystackDirector director, out Vector3 center, out float radius)
		{
			center = director.DomeCenterWorld;
			radius = Mathf.Max(18f, director.DomeRadius + 12f);
			GameObject gameObject = GameObject.Find("Play Area Fence");
			if (gameObject == null)
			{
				return;
			}
			center = gameObject.transform.position;
			Collider[] componentsInChildren = gameObject.GetComponentsInChildren<Collider>(includeInactive: true);
			float num = float.PositiveInfinity;
			foreach (Collider collider in componentsInChildren)
			{
				if (!(collider == null) && collider.enabled)
				{
					Vector3 vector = collider.ClosestPoint(center);
					float num2 = Vector2.Distance(new Vector2(center.x, center.z), new Vector2(vector.x, vector.z));
					if (num2 > 2f)
					{
						num = Mathf.Min(num, num2);
					}
				}
			}
			if (float.IsFinite(num))
			{
				radius = num;
			}
		}

		private static uint ResolveFindId(int layoutSeed, int ordinal)
		{
			uint num = Mix((uint)(layoutSeed ^ 0x524F434B)) & 0xFFFFF00;
			return RockIdPrefix | num | (uint)(Mathf.Clamp(ordinal, 0, 254) + 1);
		}

		private static uint Mix(uint value)
		{
			value ^= value >> 16;
			value *= 2146121005;
			value ^= value >> 15;
			value *= 2221713035u;
			value ^= value >> 16;
			return value;
		}

		private static bool CanSpawn(HaystackDirector director)
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (director != null && director.IsSpawned && director.IsServer && singleton != null && singleton.IsListening)
			{
				return singleton.IsServer;
			}
			return false;
		}
	}
}
