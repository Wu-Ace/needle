using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class SupplyShedPlacer : MonoBehaviour
	{
		private const uint ShedSeedSalt = 1559080973u;

		private const float MinimumDistanceFromCentre = 45f;

		private const float MaximumDistanceFromCentre = 80f;

		private const float VanKeepOut = 22f;

		private const float TowerKeepOut = 18f;

		private const float CampfireKeepOut = 12f;

		private const float DropZoneKeepOut = 14f;

		private const float FootprintRadius = 3.2f;

		private const float MaximumFootprintDrop = 0.85f;

		[SerializeField]
		private Transform vanRoot;

		[SerializeField]
		private Transform towerRoot;

		[Tooltip("Which shed this is; folded into the seed so several sheds land apart.")]
		[SerializeField]
		[Min(0f)]
		private int shedIndex;

		[SerializeField]
		[Min(1f)]
		private int shedCount = 1;

		[SerializeField]
		private Rigidbody[] lootBodies = new Rigidbody[0];

		[SerializeField]
		private Transform[] lootAnchors = new Transform[0];

		private bool shedPlaced;

		private bool lootPlaced;

		private uint placedForContentSeed;

		private ProceduralCampaignLevel cachedLevel;

		public int ShedIndex => shedIndex;

		public int ShedCount => shedCount;

		public void Configure(Transform van, Transform tower, int index, int count, Rigidbody[] bodies, Transform[] anchors)
		{
			vanRoot = van;
			towerRoot = tower;
			shedIndex = Mathf.Max(0, index);
			shedCount = Mathf.Max(1, count);
			lootBodies = bodies ?? new Rigidbody[0];
			lootAnchors = anchors ?? new Transform[0];
		}

		private void Update()
		{
			if (cachedLevel == null)
			{
				cachedLevel = ProceduralCampaignLevel.FindForScene(this);
			}
			ProceduralCampaignLevel proceduralCampaignLevel = cachedLevel;
			if (proceduralCampaignLevel == null || vanRoot == null)
			{
				return;
			}
			if (proceduralCampaignLevel.UsesAuthoredSceneLayout)
			{
				shedPlaced = true;
				lootPlaced = true;
				placedForContentSeed = proceduralCampaignLevel.ActiveRecipe.ContentSeed;
				return;
			}
			if (shedPlaced && placedForContentSeed != proceduralCampaignLevel.ActiveRecipe.ContentSeed)
			{
				shedPlaced = false;
				lootPlaced = false;
			}
			if ((shedPlaced && lootPlaced) || !TerrainSandService.TryGetTerrainHeight(vanRoot.position, out var _))
			{
				return;
			}
			if (!shedPlaced)
			{
				PlaceShed(proceduralCampaignLevel.ActiveRecipe.ContentSeed);
				placedForContentSeed = proceduralCampaignLevel.ActiveRecipe.ContentSeed;
				shedPlaced = true;
			}
			if (lootPlaced)
			{
				return;
			}
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton != null) || singleton.IsListening)
			{
				if (singleton == null || singleton.IsServer)
				{
					PlaceLootServer();
				}
				lootPlaced = true;
			}
		}

		public static bool TryComputeSpot(uint contentSeed, int shedIndex, int shedCount, Vector3 vanPosition, Quaternion vanRotation, Vector3 towerPosition, Terrain terrain, out Vector3 spot, out float yaw)
		{
			spot = default;
			yaw = 0f;
			if (terrain == null)
			{
				return false;
			}
			int num = Mathf.Max(0, shedIndex);
			int num2 = Mathf.Max(1, shedCount);
			System.Random random = new System.Random((int)(contentSeed ^ 0x5CEDB00D) + num * 7919);
			Vector3 size = terrain.terrainData.size;
			Vector3 vector = terrain.transform.position + new Vector3(size.x * 0.5f, 0f, size.z * 0.5f);
			Vector3 target = vanPosition + vanRotation * new Vector3(18f, 0f, 0f);
			bool flag = CampfireAreaPlacer.TryComputeSpot(contentSeed, vanPosition, vanRotation, terrain, out var spot2, out var _);
			float num3 = 360f / (float)num2;
			float num4 = (float)num * num3;
			for (int i = 0; i < 24; i++)
			{
				float y = num4 + num3 * (0.15f + (float)random.NextDouble() * 0.7f);
				float num5 = 45f + (float)random.NextDouble() * 35f;
				float num6 = (float)(random.NextDouble() * 360.0);
				Vector3 vector2 = Quaternion.Euler(0f, y, 0f) * Vector3.forward;
				Vector3 vector3 = vector + vector2 * num5;
				if (!IsInsideTerrain(vector3, terrain, size))
				{
					continue;
				}
				vector3.y = terrain.SampleHeight(vector3) + terrain.transform.position.y;
				if (!IsWithin(vector3, vanPosition, 22f) && !IsWithin(vector3, towerPosition, 18f) && !IsWithin(vector3, target, 14f) && (!flag || !IsWithin(vector3, spot2, 12f)))
				{
					float num7 = vector3.y;
					float num8 = vector3.y;
					for (int j = 0; j < 4; j++)
					{
						Vector3 vector4 = Quaternion.Euler(0f, (float)j * 90f, 0f) * new Vector3(3.2f, 0f, 0f);
						float b = terrain.SampleHeight(vector3 + vector4) + terrain.transform.position.y;
						num7 = Mathf.Min(num7, b);
						num8 = Mathf.Max(num8, b);
					}
					if (!(num8 - num7 > 0.85f))
					{
						spot = vector3;
						yaw = num6;
						return true;
					}
				}
			}
			return false;
		}

		private static bool IsWithin(Vector3 candidate, Vector3 target, float radius)
		{
			Vector3 vector = candidate - target;
			vector.y = 0f;
			return vector.sqrMagnitude < radius * radius;
		}

		private static bool IsInsideTerrain(Vector3 candidate, Terrain terrain, Vector3 terrainSize)
		{
			Vector3 vector = candidate - terrain.transform.position;
			if (vector.x > 12f && vector.z > 12f && vector.x < terrainSize.x - 12f)
			{
				return vector.z < terrainSize.z - 12f;
			}
			return false;
		}

		private void PlaceShed(uint contentSeed)
		{
			Vector3 towerPosition = ((towerRoot != null) ? towerRoot.position : vanRoot.position);
			float height;
			if (TryComputeSpot(contentSeed, shedIndex, shedCount, vanRoot.position, vanRoot.rotation, towerPosition, Terrain.activeTerrain, out var spot, out var yaw))
			{
				base.transform.SetPositionAndRotation(spot, Quaternion.Euler(0f, yaw, 0f));
			}
			else if (TerrainSandService.TryGetTerrainHeight(base.transform.position, out height))
			{
				base.transform.position = new Vector3(base.transform.position.x, height, base.transform.position.z);
			}
		}

		private void PlaceLootServer()
		{
			PlaceLootAtAnchors(updateRuntimeResetPose: true);
			Physics.SyncTransforms();
		}

		private void PlaceLootAtAnchors(bool updateRuntimeResetPose)
		{
			int num = Mathf.Min(lootBodies.Length, lootAnchors.Length);
			for (int i = 0; i < num; i++)
			{
				Rigidbody rigidbody = lootBodies[i];
				Transform transform = lootAnchors[i];
				if (!(rigidbody == null) && !(transform == null))
				{
					Vector3 position = (rigidbody.position = transform.position + Vector3.up * 0.05f);
					rigidbody.rotation = transform.rotation;
					rigidbody.linearVelocity = Vector3.zero;
					rigidbody.angularVelocity = Vector3.zero;
					GrabbableBody component = rigidbody.GetComponent<GrabbableBody>();
					if (updateRuntimeResetPose && component != null)
					{
						component.SetResetPose(position, transform.rotation);
					}
				}
			}
		}
	}
}
