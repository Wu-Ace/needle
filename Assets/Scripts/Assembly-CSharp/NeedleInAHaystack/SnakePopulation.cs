using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack
{
	public static class SnakePopulation
	{
		public const string ResourcePath = "Wildlife/Snake";

		private static bool warnedMissingPrefab;

		public static int EnsureForRunServer(HaystackDirector director)
		{
			if (director != null && director.IsServer && director.IsChill)
			{
				DespawnForRunServer(director);
				return 0;
			}
			if (!CanOwnPopulation(director))
			{
				return 0;
			}
			int num = SnakePopulationPolicy.ResolveSnakeCount(director.TargetPlayerCount);
			if (director.IsImpossible)
			{
				num *= 2;
			}
			int num2 = CountLiveForDirector(director);
			if (num2 > 0)
			{
				return num2;
			}
			return SpawnForRunServer(director, num);
		}

		public static int ResetForRunServer(HaystackDirector director)
		{
			if (!CanOwnPopulation(director))
			{
				return 0;
			}
			DespawnForRunServer(director);
			return SpawnForRunServer(director, SnakePopulationPolicy.ResolveSnakeCount(director.TargetPlayerCount) * ((!director.IsImpossible) ? 1 : 2));
		}

		public static void DespawnForRunServer(HaystackDirector director)
		{
			if (director == null)
			{
				return;
			}
			SnakeAgent[] array = Object.FindObjectsByType<SnakeAgent>(FindObjectsSortMode.None);
			foreach (SnakeAgent snakeAgent in array)
			{
				if (!(snakeAgent == null) && !(snakeAgent.SourceDirector != director))
				{
					NetworkObject networkObject = snakeAgent.NetworkObject;
					if (networkObject != null && networkObject.IsSpawned)
					{
						RuntimeNetworkSpawner.DespawnServer(networkObject);
					}
					else
					{
						Object.Destroy(snakeAgent.gameObject);
					}
				}
			}
		}

		public static List<SnakeSpawnPoint> GenerateLayout(HaystackDirector director, int desiredCount)
		{
			List<SnakeSpawnPoint> list = new List<SnakeSpawnPoint>(Mathf.Clamp(desiredCount, 0, SnakePopulationPolicy.MaximumSnakeCount));
			if (director == null || desiredCount <= 0 || director.TotalHayPieces <= 0 || director.CellCount <= 0 || director.DomeRadius <= 0f || director.DomeHeight <= 0f)
			{
				return list;
			}
			int num = Mathf.Clamp(desiredCount, 0, SnakePopulationPolicy.MaximumSnakeCount);
			HashSet<int> hashSet = new HashSet<int> { director.NeedleCellIndex };
			List<Vector3> list2 = new List<Vector3>(director.BuriedFindCount + 1);
			if (director.TryGetBuriedFindAnchorPose(director.NeedleLogicalIndex, out var pose))
			{
				list2.Add(pose.position);
			}
			for (int i = 0; i < director.BuriedFindCount; i++)
			{
				if (director.TryGetBuriedFindSnapshot(i, out var snapshot) && snapshot != null && snapshot.logicalStrandIndex >= 0 && director.TryGetBuriedFindAnchorPose(snapshot.logicalStrandIndex, out var pose2))
				{
					hashSet.Add(director.ResolveCellIndex(pose2.position));
					list2.Add(pose2.position);
				}
			}
			Vector3 domeCenterWorld = director.DomeCenterWorld;
			float minimumDistance = Mathf.Clamp(director.DomeRadius * 0.24f, 2.4f, 4.5f);
			float minimumDistance2 = Mathf.Clamp(director.DomeRadius * 0.12f, 1.25f, 2.2f);
			int num2 = num * 4096;
			for (int j = 0; j < num2; j++)
			{
				if (list.Count >= num)
				{
					break;
				}
				int num3 = SnakePopulationPolicy.ResolveCandidateLogicalIndex(director.LayoutSeed, j, director.TotalHayPieces);
				if (!director.IsGroundedHayStrand(num3) || !director.TryGetBuriedFindAnchorPose(num3, out var pose3))
				{
					continue;
				}
				int num4 = director.ResolveCellIndex(pose3.position);
				if (num4 >= 0 && num4 < director.CellCount && !hashSet.Contains(num4))
				{
					Vector3 vector = pose3.position - domeCenterWorld;
					float normalizedHeight = vector.y / director.DomeHeight;
					vector.y = 0f;
					float normalizedRadius = vector.magnitude / director.DomeRadius;
					if (SnakePopulationPolicy.IsSafeNormalizedLocation(normalizedHeight, normalizedRadius) && IsSeparatedFromDiscoveries(pose3.position, list2, minimumDistance2) && IsSeparatedFromSnakes(pose3.position, list, minimumDistance))
					{
						int count = list.Count;
						list.Add(new SnakeSpawnPoint(num3, num4, pose3, SnakePopulationPolicy.ResolveSnakeSeed(director.LayoutSeed, num3, count)));
						hashSet.Add(num4);
					}
				}
			}
			return list;
		}

		private static int SpawnForRunServer(HaystackDirector director, int expected)
		{
			GameObject gameObject = global::RecoveryArt.LoadModel("Wildlife/Snake");
			if (gameObject == null || gameObject.GetComponent<SnakeAgent>() == null || gameObject.GetComponent<NetworkObject>() == null)
			{
				if (!warnedMissingPrefab)
				{
					warnedMissingPrefab = true;
					Debug.LogWarning("Snake population skipped: run Tools/Needle in a Haystack/Build Snake NPC to author and register Resources/Wildlife/Snake.prefab.");
				}
				return 0;
			}
			List<SnakeSpawnPoint> list = GenerateLayout(director, expected);
			List<SnakeSpawnPoint> list2 = BushSnakePopulation.GenerateLayout(director);
			expected += list2.Count;
			list.AddRange(list2);
			int num = 0;
			for (int i = 0; i < list.Count; i++)
			{
				SnakeSpawnPoint point = list[i];
				SnakeAgent configuredAgent = null;
				if (RuntimeNetworkSpawner.SpawnServer(gameObject, point.Pose.position, point.Pose.rotation, (GameObject actor) =>
				{
					Scene scene = director.gameObject.scene;
					if (scene.IsValid() && scene.isLoaded && actor.scene.handle != scene.handle)
					{
						SceneManager.MoveGameObjectToScene(actor, scene);
					}
					configuredAgent = actor.GetComponent<SnakeAgent>();
					if (point.LogicalStrandIndex < 0)
					{
						configuredAgent?.ConfigureBushServer(director, point.Pose.position, point.Seed);
					}
					else
					{
						configuredAgent?.ConfigureBuriedServer(director, point.LogicalStrandIndex, point.Seed);
					}
				}) != null && configuredAgent != null)
				{
					num++;
				}
			}
			if (num < expected)
			{
				Debug.LogWarning($"Snake population placed {num}/{expected} safe anchors for layout " + $"seed {director.LayoutSeed}.");
			}
			return num;
		}

		private static int CountLiveForDirector(HaystackDirector director)
		{
			int num = 0;
			SnakeAgent[] array = Object.FindObjectsByType<SnakeAgent>(FindObjectsSortMode.None);
			foreach (SnakeAgent snakeAgent in array)
			{
				if (snakeAgent != null && snakeAgent.SourceDirector == director && snakeAgent.NetworkObject != null && snakeAgent.NetworkObject.IsSpawned)
				{
					num++;
				}
			}
			return num;
		}

		private static bool IsSeparatedFromDiscoveries(Vector3 candidate, IReadOnlyList<Vector3> discoveries, float minimumDistance)
		{
			for (int i = 0; i < discoveries.Count; i++)
			{
				if (!SnakePopulationPolicy.IsSeparated(candidate, discoveries[i], minimumDistance))
				{
					return false;
				}
			}
			return true;
		}

		private static bool IsSeparatedFromSnakes(Vector3 candidate, IReadOnlyList<SnakeSpawnPoint> snakes, float minimumDistance)
		{
			for (int i = 0; i < snakes.Count; i++)
			{
				if (!SnakePopulationPolicy.IsSeparated(candidate, snakes[i].Pose.position, minimumDistance))
				{
					return false;
				}
			}
			return true;
		}

		private static bool CanOwnPopulation(HaystackDirector director)
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (director != null && director.IsSpawned && director.IsServer && !director.IsFreePlay && !director.IsChill && singleton != null && singleton.IsListening)
			{
				return singleton.IsServer;
			}
			return false;
		}
	}
}
