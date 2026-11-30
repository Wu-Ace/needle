using System;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class CritterPopulation : MonoBehaviour
	{
		private const uint CritterSeedSalt = 3356982802u;

		[SerializeField]
		private GameObject critterPrefab;

		[SerializeField]
		[Min(0f)]
		private int critterCount = 6;

		[SerializeField]
		private GameObject scorpionPrefab;

		[SerializeField]
		[Min(0f)]
		private int scorpionCount = 2;

		[Tooltip("Band from map centre critters are released into, in metres.")]
		[SerializeField]
		[Min(0f)]
		private float minimumRadius = 18f;

		[SerializeField]
		[Min(1f)]
		private float maximumRadius = 70f;

		[Tooltip("Clear of the van so the lobby area stays uncluttered.")]
		[SerializeField]
		[Min(0f)]
		private float vanKeepOut = 14f;

		private bool released;

		private uint releasedForContentSeed;

		private ProceduralCampaignLevel cachedLevel;

		public void Configure(GameObject prefab, int count, GameObject scorpion, int scorpions)
		{
			critterPrefab = prefab;
			critterCount = Mathf.Max(0, count);
			scorpionPrefab = scorpion;
			scorpionCount = Mathf.Max(0, scorpions);
		}

		private void Update()
		{
			if (cachedLevel == null)
			{
				cachedLevel = ProceduralCampaignLevel.FindForScene(this);
			}
			if (released && cachedLevel != null && releasedForContentSeed != cachedLevel.ActiveRecipe.ContentSeed)
			{
				released = false;
			}
			if (released)
			{
				return;
			}
			bool num = critterPrefab != null && critterCount > 0;
			bool flag = scorpionPrefab != null && scorpionCount > 0;
			if (!num && !flag)
			{
				released = true;
				return;
			}
			ProceduralCampaignLevel proceduralCampaignLevel = cachedLevel;
			if (proceduralCampaignLevel == null)
			{
				return;
			}
			Terrain activeTerrain = Terrain.activeTerrain;
			if (activeTerrain == null || !TerrainSandService.TryGetTerrainHeight(base.transform.position, out var _))
			{
				return;
			}
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton != null) || singleton.IsListening)
			{
				if (singleton == null || !singleton.IsServer)
				{
					released = true;
					return;
				}
				ReleaseServer(proceduralCampaignLevel.ActiveRecipe.ContentSeed, activeTerrain);
				released = true;
				releasedForContentSeed = proceduralCampaignLevel.ActiveRecipe.ContentSeed;
			}
		}

		private void ReleaseServer(uint contentSeed, Terrain terrain)
		{
			System.Random random = new System.Random((int)contentSeed ^ -937984494);
			Vector3 size = terrain.terrainData.size;
			Vector3 centre = terrain.transform.position + new Vector3(size.x * 0.5f, 0f, size.z * 0.5f);
			ReleaseKindServer(random, centre, critterPrefab, critterCount, ConfigureBeetle);
			if (!HaystackDirector.ChillHasNoHarmfulCreatures)
			{
				ReleaseKindServer(random, centre, scorpionPrefab, scorpionCount, ConfigureScorpion);
			}
		}

		private static void ConfigureBeetle(GameObject instance, Vector3 spot, int seed)
		{
			CritterAgent component = instance.GetComponent<CritterAgent>();
			if (component != null)
			{
				component.ConfigureServer(spot, seed);
			}
		}

		private static void ConfigureScorpion(GameObject instance, Vector3 spot, int seed)
		{
			ScorpionAgent component = instance.GetComponent<ScorpionAgent>();
			if (component != null)
			{
				component.ConfigureServer(spot, seed);
			}
		}

		private void ReleaseKindServer(System.Random random, Vector3 centre, GameObject prefab, int count, Action<GameObject, Vector3, int> configure)
		{
			if (prefab == null || count <= 0)
			{
				return;
			}
			Vector3 position = base.transform.position;
			int num = 0;
			for (int i = 0; i < count * 8; i++)
			{
				if (num >= count)
				{
					break;
				}
				float f = (float)random.NextDouble() * MathF.PI * 2f;
				float num2 = Mathf.Lerp(minimumRadius, maximumRadius, (float)random.NextDouble());
				Vector3 spot = centre + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * num2;
				Vector3 vector = spot - position;
				vector.y = 0f;
				if (!(vector.sqrMagnitude < vanKeepOut * vanKeepOut) && TerrainSandService.TryGetTerrainHeight(spot, out var height))
				{
					spot.y = height;
					int critterSeed = random.Next();
					float y = (float)random.NextDouble() * 360f;
					if (!(RuntimeNetworkSpawner.SpawnServer(prefab, spot, Quaternion.Euler(0f, y, 0f), (GameObject instance) =>
					{
						configure(instance, spot, critterSeed);
					}) == null))
					{
						num++;
					}
				}
			}
		}
	}
}
