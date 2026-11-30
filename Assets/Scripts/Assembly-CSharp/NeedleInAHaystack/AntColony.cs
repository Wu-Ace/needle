using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class AntColony : MonoBehaviour
	{
		private const uint AntSeedSalt = 2759590151u;

		private const float MinimumDistanceFromCentre = 22f;

		private const float MaximumDistanceFromCentre = 52f;

		private const float VanKeepOut = 18f;

		private const float TowerKeepOut = 12f;

		private const float CampfireKeepOut = 10f;

		[Header("Wiring")]
		[SerializeField]
		private Transform vanRoot;

		[SerializeField]
		private Transform towerRoot;

		[SerializeField]
		private GameObject antPrefab;

		[Header("Temper")]
		[Tooltip("Players inside this ring provoke the colony.")]
		[SerializeField]
		[Min(0.5f)]
		private float provokeRadius = 2.6f;

		[SerializeField]
		[Min(1f)]
		private int waveSize = 14;

		[Tooltip("How long the swarm stays out before calming, in seconds.")]
		[SerializeField]
		[Min(10f)]
		private float activeSeconds = 80f;

		[Tooltip("Rest after a swarm calms before the colony can be provoked again.")]
		[SerializeField]
		[Min(10f)]
		private float cooldownSeconds = 150f;

		private readonly List<AntAgent> activeAnts = new List<AntAgent>();

		private bool placed;

		private uint placedForContentSeed;

		private ProceduralCampaignLevel cachedLevel;

		private bool serverArmed;

		private System.Random serverRandom;

		private double swarmEndsAt;

		private double provokableAt;

		private bool swarmOut;

		public void Configure(Transform van, Transform tower, GameObject prefab)
		{
			vanRoot = van;
			towerRoot = tower;
			antPrefab = prefab;
		}

		private void Update()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (cachedLevel == null)
			{
				cachedLevel = ProceduralCampaignLevel.FindForScene(this);
			}
			if (placed && cachedLevel != null && placedForContentSeed != cachedLevel.ActiveRecipe.ContentSeed)
			{
				placed = false;
				serverArmed = false;
				swarmOut = false;
				swarmEndsAt = 0.0;
				provokableAt = 0.0;
				activeAnts.Clear();
			}
			if (!placed)
			{
				TryPlace();
			}
			else
			{
				if (singleton == null || !singleton.IsListening || !singleton.IsServer)
				{
					return;
				}
				if (!serverArmed)
				{
					serverArmed = true;
					ProceduralCampaignLevel proceduralCampaignLevel = cachedLevel ?? ProceduralCampaignLevel.FindForScene(this);
					uint num = ((!(proceduralCampaignLevel != null)) ? 1u : proceduralCampaignLevel.ActiveRecipe.ContentSeed);
					serverRandom = new System.Random((int)((num ^ 0xA47C0107u) + 17));
				}
				PruneDeadAnts();
				if (swarmOut)
				{
					if (singleton.ServerTime.Time >= swarmEndsAt)
					{
						CalmSwarmServer(singleton);
					}
				}
				else if (!(singleton.ServerTime.Time < provokableAt) && IsProvokedByProximityServer(singleton))
				{
					ProvokeServer();
				}
			}
		}

		public static bool TryComputeNestSpot(uint contentSeed, Vector3 vanPosition, Quaternion vanRotation, Vector3 towerPosition, Terrain terrain, int avoidSandLayerIndex, out Vector3 spot)
		{
			return TryComputeNestSpot(contentSeed, vanPosition, vanRotation, towerPosition, terrain, avoidSandLayerIndex, out spot, preferActivityArea: false);
		}

		public static bool TryComputeNestSpot(uint contentSeed, Vector3 vanPosition, Quaternion vanRotation, Vector3 towerPosition, Terrain terrain, int avoidSandLayerIndex, out Vector3 spot, bool preferActivityArea)
		{
			spot = Vector3.zero;
			if (terrain == null || terrain.terrainData == null)
			{
				return false;
			}
			System.Random random = new System.Random((int)contentSeed ^ -1535377145);
			Vector3 size = terrain.terrainData.size;
			Vector3 vector = terrain.transform.position + new Vector3(size.x * 0.5f, 0f, size.z * 0.5f);
			bool flag = CampfireAreaPlacer.TryComputeSpot(contentSeed, vanPosition, vanRotation, terrain, out var spot2, out var _);
			int num = (preferActivityArea ? 64 : 40);
			for (int i = 0; i < num; i++)
			{
				float f = (float)random.NextDouble() * MathF.PI * 2f;
				float num2 = (preferActivityArea ? Mathf.Lerp(18f, 31f, (float)random.NextDouble()) : Mathf.Lerp(22f, 52f, (float)random.NextDouble()));
				Vector3 vector2 = (flag ? Vector3.Lerp(vanPosition, spot2, 0.45f) : vanPosition);
				if (TryAcceptNestSpot((preferActivityArea ? vector2 : vector) + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * num2, vanPosition, towerPosition, flag, spot2, terrain, avoidSandLayerIndex, avoidPaintedSand: true, out spot))
				{
					return true;
				}
			}
			for (int j = 0; j < 2; j++)
			{
				for (int k = 0; k < 160; k++)
				{
					float f2 = ((float)k + 0.5f) / 160f;
					float num3 = Mathf.Lerp(20f, 78f, Mathf.Sqrt(f2));
					float f3 = (float)k * 2.3999631f + (float)(contentSeed & 0xFFFF) / 65535f * MathF.PI * 2f;
					if (TryAcceptNestSpot(vector + new Vector3(Mathf.Cos(f3), 0f, Mathf.Sin(f3)) * num3, vanPosition, towerPosition, flag, spot2, terrain, avoidSandLayerIndex, j == 0, out spot))
					{
						return true;
					}
				}
			}
			return false;
		}

		private static bool TryAcceptNestSpot(Vector3 candidate, Vector3 vanPosition, Vector3 towerPosition, bool hasCampfire, Vector3 campfireSpot, Terrain terrain, int avoidSandLayerIndex, bool avoidPaintedSand, out Vector3 spot)
		{
			spot = Vector3.zero;
			if (IsWithin(candidate, vanPosition, 18f) || IsWithin(candidate, towerPosition, 12f) || (hasCampfire && IsWithin(candidate, campfireSpot, 10f)) || !TerrainSandService.TryGetTerrainHeight(candidate, out var height) || (avoidPaintedSand && IsNearPaintedSand(terrain, candidate, avoidSandLayerIndex)))
			{
				return false;
			}
			spot = new Vector3(candidate.x, height, candidate.z);
			return true;
		}

		private static bool IsNearPaintedSand(Terrain terrain, Vector3 point, int sandLayerIndex)
		{
			if (sandLayerIndex < 0)
			{
				return false;
			}
			if (IsOnPaintedSand(terrain, point, sandLayerIndex))
			{
				return true;
			}
			for (int i = 0; i < 4; i++)
			{
				float f = (float)i * MathF.PI * 0.5f;
				Vector3 vector = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * 2.2f;
				if (IsOnPaintedSand(terrain, point + vector, sandLayerIndex))
				{
					return true;
				}
			}
			return false;
		}

		private static bool IsOnPaintedSand(Terrain terrain, Vector3 point, int sandLayerIndex)
		{
			TerrainData terrainData = terrain.terrainData;
			int alphamapLayers = terrainData.alphamapLayers;
			if (sandLayerIndex >= alphamapLayers)
			{
				return false;
			}
			Vector3 vector = point - terrain.transform.position;
			int x = Mathf.Clamp(Mathf.RoundToInt(vector.x / terrainData.size.x * (float)(terrainData.alphamapWidth - 1)), 0, terrainData.alphamapWidth - 1);
			int y = Mathf.Clamp(Mathf.RoundToInt(vector.z / terrainData.size.z * (float)(terrainData.alphamapHeight - 1)), 0, terrainData.alphamapHeight - 1);
			return terrainData.GetAlphamaps(x, y, 1, 1)[0, 0, sandLayerIndex] > 0.3f;
		}

		private void TryPlace()
		{
			ProceduralCampaignLevel proceduralCampaignLevel = cachedLevel ?? ProceduralCampaignLevel.FindForScene(this);
			if (proceduralCampaignLevel == null || vanRoot == null || !TerrainSandService.TryGetTerrainHeight(vanRoot.position, out var _))
			{
				return;
			}
			Terrain activeTerrain = Terrain.activeTerrain;
			if (activeTerrain == null)
			{
				return;
			}
			uint contentSeed = proceduralCampaignLevel.ActiveRecipe.ContentSeed;
			if (proceduralCampaignLevel.UsesAuthoredSceneLayout)
			{
				placed = true;
				placedForContentSeed = contentSeed;
				return;
			}
			if (proceduralCampaignLevel.TryGetAntNestSpot(out var spot))
			{
				base.transform.position = spot;
				placed = true;
				placedForContentSeed = contentSeed;
				return;
			}
			Vector3 towerPosition = ((towerRoot != null) ? towerRoot.position : base.transform.position);
			if (TryComputeNestSpot(contentSeed, vanRoot.position, vanRoot.rotation, towerPosition, activeTerrain, -1, out var spot2, proceduralCampaignLevel.ZeroBasedLevelIndex == 0))
			{
				base.transform.position = spot2;
				placed = true;
				placedForContentSeed = contentSeed;
				return;
			}
			if (TerrainSandService.TryGetTerrainHeight(base.transform.position, out var height2))
			{
				base.transform.position = new Vector3(base.transform.position.x, height2, base.transform.position.z);
			}
			placed = true;
			placedForContentSeed = contentSeed;
		}

		private static bool IsWithin(Vector3 candidate, Vector3 target, float radius)
		{
			Vector3 vector = candidate - target;
			vector.y = 0f;
			return vector.sqrMagnitude < radius * radius;
		}

		private bool IsProvokedByProximityServer(NetworkManager manager)
		{
			foreach (NetworkClient connectedClients in manager.ConnectedClientsList)
			{
				NetworkObject networkObject = connectedClients?.PlayerObject;
				if (!(networkObject == null))
				{
					Vector3 vector = networkObject.transform.position - base.transform.position;
					vector.y = 0f;
					if (vector.sqrMagnitude < provokeRadius * provokeRadius)
					{
						return true;
					}
				}
			}
			return false;
		}

		public void NotifyAntSquashedServer(Vector3 _)
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton == null) && singleton.IsListening && singleton.IsServer)
			{
				if (swarmOut)
				{
					swarmEndsAt = Math.Max(swarmEndsAt, singleton.ServerTime.Time + 12.0);
				}
				else if (singleton.ServerTime.Time >= provokableAt)
				{
					ProvokeServer();
				}
			}
		}

		private void ProvokeServer()
		{
			if (HaystackDirector.ChillHasNoHarmfulCreatures)
			{
				return;
			}
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || antPrefab == null)
			{
				return;
			}
			int num = 0;
			for (int i = 0; i < waveSize * 3; i++)
			{
				if (num >= waveSize)
				{
					break;
				}
				float f = (float)serverRandom.NextDouble() * MathF.PI * 2f;
				float num2 = 0.3f + (float)serverRandom.NextDouble() * 0.8f;
				Vector3 vector = base.transform.position + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * num2;
				if (TerrainSandService.TryGetTerrainHeight(vector, out var height))
				{
					vector.y = height;
				}
				Vector3 home = base.transform.position;
				int antSeed = serverRandom.Next();
				NetworkObject networkObject = RuntimeNetworkSpawner.SpawnServer(antPrefab, vector, Quaternion.Euler(0f, (float)serverRandom.NextDouble() * 360f, 0f), (GameObject instance) =>
				{
					AntAgent component2 = instance.GetComponent<AntAgent>();
					if (component2 != null)
					{
						component2.ConfigureServer(this, home, antSeed);
					}
				});
				if (!(networkObject == null))
				{
					AntAgent component = networkObject.GetComponent<AntAgent>();
					if (component != null)
					{
						activeAnts.Add(component);
					}
					num++;
				}
			}
			if (num != 0)
			{
				swarmOut = true;
				swarmEndsAt = singleton.ServerTime.Time + (double)activeSeconds;
			}
		}

		private void CalmSwarmServer(NetworkManager manager)
		{
			swarmOut = false;
			provokableAt = manager.ServerTime.Time + (double)cooldownSeconds;
			for (int i = 0; i < activeAnts.Count; i++)
			{
				if (activeAnts[i] != null)
				{
					activeAnts[i].RecallServer();
				}
			}
			activeAnts.Clear();
		}

		private void PruneDeadAnts()
		{
			for (int num = activeAnts.Count - 1; num >= 0; num--)
			{
				if (activeAnts[num] == null)
				{
					activeAnts.RemoveAt(num);
				}
			}
			if (swarmOut && activeAnts.Count == 0)
			{
				NetworkManager singleton = NetworkManager.Singleton;
				if (singleton != null)
				{
					CalmSwarmServer(singleton);
				}
			}
		}
	}
}
