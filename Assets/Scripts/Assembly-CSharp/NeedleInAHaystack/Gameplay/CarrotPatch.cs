using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class CarrotPatch
	{
		internal const uint FirstId = 2969567232u;

		internal const int Count = 12;

		internal const int NearHaystackAttempts = 72;

		internal const float NearHaystackMinimumGap = 10f;

		internal const float NearHaystackMaximumGap = 18f;

		internal static bool IsPatchId(uint id)
		{
			if (id >= 2969567232u)
			{
				return id < 2969567244u;
			}
			return false;
		}

		internal static bool TryResolveOutdoorFindPose(HaystackDirector director, uint id, out Pose pose)
		{
			pose = default;
			Terrain[] activeTerrains = Terrain.activeTerrains;
			WildlifePlayArea wildlifePlayArea = WildlifePlayArea.Capture(director.DomeCenterWorld, 70f);
			System.Random random = new System.Random((int)(director.LayoutSeed ^ id));
			for (int i = 0; i < 128; i++)
			{
				Vector3 vector = NearHaystack(director, (float)random.NextDouble() * MathF.PI * 2f, (float)random.NextDouble());
				if (!director.OutsideHayFootprints(vector, 10f) || (wildlifePlayArea.HasFence && !wildlifePlayArea.Contains(vector, 3f)) || !SurfaceRockPopulation.IsGrassyGround(vector, activeTerrains) || !TerrainSandService.TryGetTerrainHeight(vector, out var height))
				{
					continue;
				}
				vector.y = height;
				if (!Physics.Raycast(vector + Vector3.up * 2f, Vector3.down, out var hitInfo, 3f, -1, QueryTriggerInteraction.Ignore) || !(hitInfo.collider is TerrainCollider) || hitInfo.normal.y < 0.94f)
				{
					continue;
				}
				bool flag = true;
				Collider[] array = Physics.OverlapSphere(vector + Vector3.up * 0.4f, 0.35f, -1, QueryTriggerInteraction.Ignore);
				for (int j = 0; j < array.Length; j++)
				{
					if (!(array[j] is TerrainCollider))
					{
						flag = false;
						break;
					}
				}
				if (flag)
				{
					pose = new Pose(vector + Vector3.up * 0.1f, Quaternion.identity);
					return true;
				}
			}
			return false;
		}

		internal static void EnsureServer(HaystackDirector director)
		{
			if (director == null || !director.IsServer || !director.IsSpawned || director.IsBonusSearchLevel)
			{
				return;
			}
			HashSet<uint> hashSet = new HashSet<uint>();
			Dictionary<uint, NeedleBuriedFindSaveData> dictionary = new Dictionary<uint, NeedleBuriedFindSaveData>();
			bool flag = false;
			for (int i = 0; i < director.BuriedFindCount; i++)
			{
				if (director.TryGetBuriedFindSnapshot(i, out var snapshot) && snapshot != null && IsPatchId(snapshot.findId))
				{
					hashSet.Add(snapshot.findId);
					if (snapshot.lifecycle == 2 && snapshot.variantStage == 0)
					{
						dictionary[snapshot.findId] = snapshot;
						flag |= !director.OutsideHayFootprints(new Vector3(snapshot.positionX, snapshot.positionY, snapshot.positionZ), 10f);
					}
				}
			}
			if (hashSet.Count > 0 && !flag)
			{
				return;
			}
			WildlifePlayArea wildlifePlayArea = WildlifePlayArea.Capture(director.DomeCenterWorld, 70f);
			if (!wildlifePlayArea.HasFence)
			{
				return;
			}
			System.Random random = new System.Random(director.LayoutSeed ^ 0x43415252);
			Terrain[] activeTerrains = Terrain.activeTerrains;
			List<Vector3> list = new List<Vector3>();
			Terrain[] array = activeTerrains;
			foreach (Terrain terrain in array)
			{
				if (!(terrain == null) && !(terrain.terrainData == null))
				{
					TerrainData terrainData = terrain.terrainData;
					TreeInstance[] treeInstances = terrainData.treeInstances;
					for (int k = 0; k < treeInstances.Length; k++)
					{
						TreeInstance treeInstance = treeInstances[k];
						list.Add(terrain.transform.position + Vector3.Scale(treeInstance.position, terrainData.size));
					}
				}
			}
			Vector3[] array2 = new Vector3[12];
			int num = (FullGameFeatures.Enabled ? 72 : 0);
			for (int l = 0; l < num + 96; l++)
			{
				float angle = (float)random.NextDouble() * MathF.PI * 2f;
				float num2 = (float)random.NextDouble();
				Vector3 vector = ((l < num) ? NearHaystack(director, angle, num2) : wildlifePlayArea.PointNearBoundary(angle, Mathf.Lerp(5f, 10f, num2)));
				bool flag2 = true;
				for (int m = 0; m < 12; m++)
				{
					Vector3 vector2 = vector + Offset(m);
					if (!director.OutsideHayFootprints(vector2, 10f) || !wildlifePlayArea.Contains(vector2, 3f) || !SurfaceRockPopulation.IsGrassyGround(vector2, activeTerrains) || !TerrainSandService.TryGetTerrainHeight(vector2, out var height))
					{
						flag2 = false;
						break;
					}
					vector2.y = height;
					if (!Physics.Raycast(vector2 + Vector3.up * 2f, Vector3.down, out var hitInfo, 3f, -1, QueryTriggerInteraction.Ignore) || !(hitInfo.collider is TerrainCollider) || hitInfo.normal.y < 0.94f || !ClearOfTrees(vector2, list))
					{
						flag2 = false;
						break;
					}
					Collider[] array3 = Physics.OverlapBox(vector2 + Vector3.up * 0.75f, new Vector3(0.4f, 0.65f, 0.4f), Quaternion.identity, -1, QueryTriggerInteraction.Ignore);
					for (int j = 0; j < array3.Length; j++)
					{
						if (!(array3[j] is TerrainCollider))
						{
							flag2 = false;
							break;
						}
					}
					if (!flag2)
					{
						break;
					}
					array2[m] = vector2;
				}
				if (!flag2)
				{
					continue;
				}
				for (int n = 0; n < 12; n++)
				{
					uint num3 = (uint)(-1325400064 + n);
					Pose pose = new Pose(array2[n], Quaternion.identity);
					if (hashSet.Count == 0)
					{
						BuriedFindRuntimeCoordinator.SpawnPatchCarrotServer(director, num3, pose);
					}
					else
					{
						if (!dictionary.ContainsKey(num3))
						{
							continue;
						}
						director.TryUpdateBuriedFindStateServer(num3, BuriedFindLifecycle.World, pose.position, pose.rotation, 0, 0uL);
						CarrotFindItem[] array4 = UnityEngine.Object.FindObjectsByType<CarrotFindItem>(FindObjectsSortMode.None);
						foreach (CarrotFindItem carrotFindItem in array4)
						{
							if (carrotFindItem.FindId == num3 && carrotFindItem.SourceDirector == director)
							{
								carrotFindItem.RelocatePlantServer(pose);
							}
						}
					}
				}
				return;
			}
			Debug.LogWarning("Carrot patch found no clear grassy planting area.");
		}

		internal static Vector3 NearHaystack(HaystackDirector director, float angle, float spread01)
		{
			float num = director.DomeRadius + Mathf.Lerp(10f, 18f, spread01);
			return director.DomeCenterWorld + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * num;
		}

		private static Vector3 Offset(int ordinal)
		{
			return new Vector3(((float)(ordinal % 4) - 1.5f) * 0.9f, 0f, (float)(ordinal / 4 - 1) * 0.9f);
		}

		private static bool ClearOfTrees(Vector3 point, List<Vector3> trees)
		{
			foreach (Vector3 tree in trees)
			{
				if (Vector3.ProjectOnPlane(tree - point, Vector3.up).sqrMagnitude < 16f)
				{
					return false;
				}
			}
			return true;
		}
	}
}
