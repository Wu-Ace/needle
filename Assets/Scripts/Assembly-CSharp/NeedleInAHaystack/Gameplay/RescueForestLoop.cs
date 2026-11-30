using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class RescueForestLoop : IDisposable
	{
		private readonly Transform root;

		private readonly List<Transform> tiles = new List<Transform>();

		private readonly float size;

		private readonly int extent;

		public int TileCount => tiles.Count;

		public RescueForestLoop(Transform parent, HelicopterRescueSettings settings)
		{
			if (settings.ForestTerrain == null)
			{
				return;
			}
			root = new GameObject("Looping rescue forest").transform;
			root.SetParent(parent, worldPositionStays: false);
			size = settings.ForestTerrain.size.x;
			extent = (settings.FinaleExplosion ? 3 : 2);
			for (int i = -extent; i <= extent; i++)
			{
				for (int j = -extent; j <= extent; j++)
				{
					GameObject gameObject = new GameObject($"Forest {j}, {i}");
					gameObject.transform.SetParent(root, worldPositionStays: false);
					Terrain terrain = gameObject.AddComponent<Terrain>();
					terrain.terrainData = settings.ForestTerrain;
					terrain.materialTemplate = settings.ForestMaterial;
					terrain.drawInstanced = true;
					terrain.heightmapPixelError = 8f;
					terrain.basemapDistance = 200f;
					terrain.treeDistance = 300f;
					terrain.treeBillboardDistance = 80f;
					terrain.treeCrossFadeLength = 25f;
					terrain.treeMaximumFullLODCount = 32;
					terrain.detailObjectDistance = 0f;
					terrain.drawTreesAndFoliage = true;
					terrain.allowAutoConnect = false;
					terrain.shadowCastingMode = ShadowCastingMode.Off;
					tiles.Add(gameObject.transform);
				}
			}
			Sample(settings, 0f);
		}

		public static float Offset(float time, float speed, float tileSize)
		{
			if (!(tileSize > 0f))
			{
				return 0f;
			}
			return (float)(((double)time * (double)speed % (double)tileSize + (double)tileSize) % (double)tileSize);
		}

		public void Sample(HelicopterRescueSettings settings, float age)
		{
			if (!(root == null))
			{
				root.localPosition = Vector3.up * settings.ForestHeight;
				float f = settings.ForestDirection * (MathF.PI / 180f);
				float num = Offset(age, settings.ForestSpeed * Mathf.Sin(f), size);
				float num2 = Offset(age, settings.ForestSpeed * Mathf.Cos(f), size);
				int num3 = extent * 2 + 1;
				for (int i = 0; i < tiles.Count; i++)
				{
					tiles[i].localPosition = new Vector3((float)(i % num3 - extent) * size - size * 0.5f - num, 0f, (float)(i / num3 - extent) * size - size * 0.5f - num2);
				}
			}
		}

		public void Dispose()
		{
			if (!(root == null))
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(root.gameObject);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(root.gameObject);
				}
				tiles.Clear();
			}
		}
	}
}
