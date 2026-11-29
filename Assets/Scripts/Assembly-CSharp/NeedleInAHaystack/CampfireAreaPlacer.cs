using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class CampfireAreaPlacer : MonoBehaviour
	{
		[SerializeField]
		private Transform vanRoot;

		[SerializeField]
		private Rigidbody[] furnitureBodies = new Rigidbody[0];

		[SerializeField]
		private Transform[] furnitureAnchors = new Transform[0];

		private bool areaPlaced;

		private bool furniturePlaced;

		private uint placedForContentSeed;

		private ProceduralCampaignLevel cachedLevel;

		public void Configure(Transform van, Rigidbody[] bodies, Transform[] anchors)
		{
			vanRoot = van;
			furnitureBodies = bodies ?? new Rigidbody[0];
			furnitureAnchors = anchors ?? new Transform[0];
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
				areaPlaced = true;
				furniturePlaced = true;
				placedForContentSeed = proceduralCampaignLevel.ActiveRecipe.ContentSeed;
				return;
			}
			if (areaPlaced && placedForContentSeed != proceduralCampaignLevel.ActiveRecipe.ContentSeed)
			{
				areaPlaced = false;
				furniturePlaced = false;
			}
			if ((areaPlaced && furniturePlaced) || !TerrainSandService.TryGetTerrainHeight(vanRoot.position, out var _))
			{
				return;
			}
			if (!areaPlaced)
			{
				PlaceArea(proceduralCampaignLevel.ActiveRecipe.ContentSeed);
				placedForContentSeed = proceduralCampaignLevel.ActiveRecipe.ContentSeed;
				areaPlaced = true;
			}
			if (furniturePlaced)
			{
				return;
			}
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton != null) || singleton.IsListening)
			{
				if (singleton == null || singleton.IsServer)
				{
					PlaceFurnitureServer();
				}
				furniturePlaced = true;
			}
		}

		public static bool TryComputeSpot(uint contentSeed, Vector3 vanPosition, Quaternion vanRotation, Terrain terrain, out Vector3 spot, out float yaw)
		{
			spot = default;
			yaw = 0f;
			if (terrain == null)
			{
				return false;
			}
			System.Random random = new System.Random((int)(contentSeed ^ 0xC0FF33D));
			Vector3 vector = vanPosition + vanRotation * new Vector3(18f, 0f, 0f);
			for (int i = 0; i < 10; i++)
			{
				float y = 215f + (float)random.NextDouble() * 130f;
				float num = 9.5f + (float)random.NextDouble() * 3.5f;
				float num2 = (float)(random.NextDouble() * 360.0);
				Vector3 vector2 = vanRotation * (Quaternion.Euler(0f, y, 0f) * Vector3.forward);
				Vector3 vector3 = vanPosition + vector2 * num;
				vector3.y = terrain.SampleHeight(vector3) + terrain.transform.position.y;
				Vector3 vector4 = vector3 - vector;
				vector4.y = 0f;
				if (!(vector4.sqrMagnitude < 81f))
				{
					float num3 = vector3.y;
					float num4 = vector3.y;
					for (int j = 0; j < 4; j++)
					{
						Vector3 vector5 = Quaternion.Euler(0f, (float)j * 90f, 0f) * new Vector3(2.4f, 0f, 0f);
						float b = terrain.SampleHeight(vector3 + vector5) + terrain.transform.position.y;
						num3 = Mathf.Min(num3, b);
						num4 = Mathf.Max(num4, b);
					}
					if (!(num4 - num3 > 1.1f))
					{
						spot = vector3;
						yaw = num2;
						return true;
					}
				}
			}
			return false;
		}

		private void PlaceArea(uint contentSeed)
		{
			float height;
			if (TryComputeSpot(contentSeed, vanRoot.position, vanRoot.rotation, Terrain.activeTerrain, out var spot, out var yaw))
			{
				base.transform.SetPositionAndRotation(spot, Quaternion.Euler(0f, yaw, 0f));
			}
			else if (TerrainSandService.TryGetTerrainHeight(base.transform.position, out height))
			{
				base.transform.position = new Vector3(base.transform.position.x, height, base.transform.position.z);
			}
		}

		private void PlaceFurnitureServer()
		{
			PlaceFurnitureAtAnchors(updateRuntimeResetPose: true);
			Physics.SyncTransforms();
		}

		private void PlaceFurnitureAtAnchors(bool updateRuntimeResetPose)
		{
			int num = Mathf.Min(furnitureBodies.Length, furnitureAnchors.Length);
			for (int i = 0; i < num; i++)
			{
				Rigidbody rigidbody = furnitureBodies[i];
				Transform transform = furnitureAnchors[i];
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
