using System;
using System.Collections.Generic;
using System.Linq;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-19900)]
	[DisallowMultipleComponent]
	public sealed class AuthoredTerrainFoliageBridge : MonoBehaviour
	{
		private readonly struct TerrainFoliageState
		{
			public bool DrawTreesAndFoliage { get; }

			public float TreeDistance { get; }

			public float DetailDistance { get; }

			public TerrainFoliageState(Terrain source)
			{
				DrawTreesAndFoliage = source.drawTreesAndFoliage;
				TreeDistance = source.treeDistance;
				DetailDistance = source.detailObjectDistance;
			}
		}

		[SerializeField]
		private Terrain terrain;

		[SerializeField]
		private ProceduralNatureRenderer natureRenderer;

		[SerializeField]
		private ProceduralNatureRenderer grassRenderer;

		[SerializeField]
		[Min(1f)]
		private int maximumDetailInstancesPerCell = 16;

		private const float HayDomeDiscoveryRetrySeconds = 0.5f;

		private readonly Dictionary<Terrain, TerrainFoliageState> originalTerrainStates = new Dictionary<Terrain, TerrainFoliageState>();

		private HayDomeRenderer activeHayDome;

		private HayDomeFoliageFootprint activeHayFootprint;

		private float nextHayDomeDiscoveryAt;

		public Terrain Terrain => terrain;

		public ProceduralNatureRenderer NatureRenderer => natureRenderer;

		public ProceduralNatureRenderer GrassRenderer => grassRenderer;

		public void Configure(Terrain configuredTerrain, ProceduralNatureRenderer configuredNatureRenderer, ProceduralNatureRenderer configuredGrassRenderer)
		{
			terrain = configuredTerrain;
			natureRenderer = configuredNatureRenderer;
			grassRenderer = configuredGrassRenderer;
		}

		private void Awake()
		{
			if (Application.isPlaying)
			{
				RefreshActiveHayFootprint();
				RebuildRuntimePresentation();
			}
		}

		private void Update()
		{
			if (Application.isPlaying && RefreshActiveHayFootprint())
			{
				RebuildRuntimePresentation();
			}
		}

		private void OnDestroy()
		{
			foreach (KeyValuePair<Terrain, TerrainFoliageState> originalTerrainState in originalTerrainStates)
			{
				if (!(originalTerrainState.Key == null))
				{
					originalTerrainState.Key.drawTreesAndFoliage = originalTerrainState.Value.DrawTreesAndFoliage;
					originalTerrainState.Key.treeDistance = originalTerrainState.Value.TreeDistance;
					originalTerrainState.Key.detailObjectDistance = originalTerrainState.Value.DetailDistance;
				}
			}
			originalTerrainStates.Clear();
		}

		public void RebuildRuntimePresentation()
		{
			RebuildPresentation(editorPreview: false);
		}

		internal void RebuildRuntimeTrees()
		{
			if (!(natureRenderer == null) && !(terrain == null) && !(terrain.terrainData == null))
			{
				ProceduralCampaignLevel component = GetComponent<ProceduralCampaignLevel>();
				BuildTreePresentation(FindAuthoringTerrains(), (component != null) ? component.ActiveBiome : null, editorPreview: false);
			}
		}

		private void RebuildPresentation(bool editorPreview)
		{
			if (terrain == null || terrain.terrainData == null)
			{
				UseBuiltInTerrainFoliage();
				return;
			}
			Terrain[] array = FindAuthoringTerrains();
			if (array.Length == 0)
			{
				UseBuiltInTerrainFoliage();
				return;
			}
			ConfigureDistanceCulling(array);
			if (!SystemInfo.supportsInstancing || natureRenderer == null || grassRenderer == null || array.Any((Terrain value) => ContainsTextureOnlyDetail(value.terrainData) &&
                !(RecoveryArt.Ready && RecoveryWinter.Applies(value.gameObject.scene))))
			{
				UseBuiltInTerrainFoliage();
				return;
			}
			for (int num = 0; num < array.Length; num++)
			{
				array[num].drawTreesAndFoliage = false;
			}
			ProceduralCampaignLevel component = GetComponent<ProceduralCampaignLevel>();
			ProceduralBiomeProfile biome = ((component != null) ? component.ActiveBiome : null);
			BuildTreePresentation(array, biome, editorPreview);
			BuildDetailPresentation(array, biome, editorPreview);
		}

		private void UseBuiltInTerrainFoliage()
		{
			Terrain[] array = FindAuthoringTerrains();
			for (int i = 0; i < array.Length; i++)
			{
				array[i].drawTreesAndFoliage = true;
			}
			if (natureRenderer != null)
			{
				natureRenderer.enabled = false;
			}
			if (grassRenderer != null)
			{
				grassRenderer.enabled = false;
			}
		}

		private void BuildTreePresentation(IReadOnlyList<Terrain> authoringTerrains, ProceduralBiomeProfile biome, bool editorPreview)
		{
			List<GameObject> list = new List<GameObject>();
			List<ProceduralNaturePlacement> list2 = new List<ProceduralNaturePlacement>();
			_ = this.terrain.terrainData.size;
			_ = this.terrain.terrainData.size;
			for (int i = 0; i < authoringTerrains.Count; i++)
			{
				Terrain terrain = authoringTerrains[i];
				TerrainData terrainData = terrain.terrainData;
				TreePrototype[] array = terrainData.treePrototypes ?? Array.Empty<TreePrototype>();
				TreeInstance[] array2 = terrainData.treeInstances ?? Array.Empty<TreeInstance>();
				int[] array3 = new int[array.Length];
				Array.Fill(array3, -1);
				for (int j = 0; j < array.Length; j++)
				{
					GameObject gameObject = array[j]?.prefab;
					if (!(gameObject == null) && !FoliageContentPolicy.IsDisallowed(gameObject))
					{
						int num = list.IndexOf(gameObject);
						if (num < 0)
						{
							num = list.Count;
							list.Add(gameObject);
						}
						array3[j] = num;
					}
				}
				Vector3 size = terrainData.size;
				for (int k = 0; k < array2.Length; k++)
				{
					TreeInstance treeInstance = array2[k];
					if (treeInstance.heightScale <= 0f || treeInstance.widthScale <= 0f || treeInstance.prototypeIndex < 0 || treeInstance.prototypeIndex >= array3.Length)
					{
						continue;
					}
					int num2 = array3[treeInstance.prototypeIndex];
					if (num2 >= 0)
					{
						Vector3 position = Vector3.Scale(treeInstance.position, size);
						Vector3 vector = terrain.transform.TransformPoint(position);
						if (!activeHayFootprint.Contains(vector))
						{
							Quaternion rotation = terrain.transform.rotation * Quaternion.AngleAxis(treeInstance.rotation * 57.29578f, Vector3.up);
							list2.Add(new ProceduralNaturePlacement(num2, vector, rotation, new Vector3(treeInstance.widthScale, treeInstance.heightScale, treeInstance.widthScale)));
						}
					}
				}
			}
			natureRenderer.enabled = false;
			natureRenderer.ConfigureRuntimePlacementsPreservingPalette(list, list2, biome, grass: false);
			natureRenderer.enabled = list.Count > 0 && list2.Count > 0;
		}

		private void BuildDetailPresentation(IReadOnlyList<Terrain> authoringTerrains, ProceduralBiomeProfile biome, bool editorPreview)
		{
			List<GameObject> list = new List<GameObject>();
			List<ProceduralNaturePlacement> list2 = new List<ProceduralNaturePlacement>();
			_ = this.terrain.terrainData.size;
			_ = this.terrain.terrainData.size;
			for (int i = 0; i < authoringTerrains.Count; i++)
			{
				Terrain terrain = authoringTerrains[i];
				TerrainData terrainData = terrain.terrainData;
				DetailPrototype[] array = terrainData.detailPrototypes ?? Array.Empty<DetailPrototype>();
				bool winter = RecoveryArt.Ready && RecoveryWinter.Applies(terrain.gameObject.scene);
				Vector3 size = terrainData.size;
				int detailWidth = terrainData.detailWidth;
				int detailHeight = terrainData.detailHeight;
				for (int j = 0; j < array.Length; j++)
				{
					DetailPrototype detailPrototype = array[j];
					if (detailPrototype == null || detailPrototype.prototype == null)
					{
						continue;
					}
					int num = list.IndexOf(detailPrototype.prototype);
					if (num < 0)
					{
						num = list.Count;
						list.Add(detailPrototype.prototype);
					}
					int[,] detailLayer = terrainData.GetDetailLayer(0, 0, detailWidth, detailHeight, j);
					for (int k = 0; k < detailHeight; k++)
					{
						for (int l = 0; l < detailWidth; l++)
						{
							int num2 = Mathf.Min(detailLayer[k, l], maximumDetailInstancesPerCell);
							for (int m = 0; m < num2; m++)
							{
								uint state = Mix((uint)(((j + 1) * -1640531527) ^ ((l + 1) * -2048144789) ^ ((k + 1) * -1028477387) ^ ((m + 1) * 668265263) ^ ((i + 1) * 374761393)));
								if (winter && (state & 15u) != 0u) continue;
								float num3 = ((float)l + Next01(ref state)) / Mathf.Max(1f, detailWidth);
								float num4 = ((float)k + Next01(ref state)) / Mathf.Max(1f, detailHeight);
								float interpolatedHeight = terrainData.GetInterpolatedHeight(num3, num4);
								Vector3 vector = terrain.transform.TransformPoint(new Vector3(num3 * size.x, interpolatedHeight, num4 * size.z));
								if (!activeHayFootprint.Contains(vector))
								{
									Vector3 normalized = terrain.transform.TransformDirection(terrainData.GetInterpolatedNormal(num3, num4)).normalized;
									float angle = Next01(ref state) * 360f;
									Quaternion rotation = Quaternion.FromToRotation(Vector3.up, normalized) * Quaternion.AngleAxis(angle, Vector3.up);
									float num5 = Mathf.Lerp(detailPrototype.minWidth, detailPrototype.maxWidth, Next01(ref state));
									float y = Mathf.Lerp(detailPrototype.minHeight, detailPrototype.maxHeight, Next01(ref state));
									list2.Add(new ProceduralNaturePlacement(num, vector, rotation, new Vector3(num5, winter ? y * .33f : y, num5)));
								}
							}
						}
					}
				}
			}
			grassRenderer.enabled = false;
			grassRenderer.ConfigureRuntimePlacementsPreservingPalette(list, list2, biome, grass: true);
			grassRenderer.enabled = gameObject.scene.name != "NeedleInAHaystack" && list.Count > 0 && list2.Count > 0;
		}

		private Terrain[] FindAuthoringTerrains()
		{
			if (terrain == null || terrain.terrainData == null)
			{
				return Array.Empty<Terrain>();
			}
			return (from value in base.gameObject.scene.GetRootGameObjects().SelectMany((GameObject root) => root.GetComponentsInChildren<Terrain>(includeInactive: true))
				where value != null && value.terrainData != null && value.gameObject.scene == base.gameObject.scene && value.groupingID == terrain.groupingID
				select value).OrderBy((Terrain value) => value.name, StringComparer.Ordinal).ToArray();
		}

		private void ConfigureDistanceCulling(IReadOnlyList<Terrain> authoringTerrains)
		{
			ProceduralCampaignLevel component = GetComponent<ProceduralCampaignLevel>();
			float num = ((component != null) ? component.NatureDrawDistance : 175f);
			float num2 = ((component != null) ? component.GrassDrawDistance : 125f);
			if (natureRenderer != null)
			{
				natureRenderer.ConfigureMaximumDrawDistance(num);
			}
			if (grassRenderer != null)
			{
				grassRenderer.ConfigureMaximumDrawDistance(num2);
			}
			if (!Application.isPlaying)
			{
				return;
			}
			for (int i = 0; i < authoringTerrains.Count; i++)
			{
				Terrain terrain = authoringTerrains[i];
				if (!(terrain == null))
				{
					if (!originalTerrainStates.ContainsKey(terrain))
					{
						originalTerrainStates.Add(terrain, new TerrainFoliageState(terrain));
					}
					if (component != null)
					{
						component.ConfigureTerrainFoliageDrawDistances(terrain);
						continue;
					}
					terrain.treeDistance = num;
					terrain.detailObjectDistance = num2;
				}
			}
		}

		private static bool ContainsTextureOnlyDetail(TerrainData data)
		{
			DetailPrototype[] array = data.detailPrototypes ?? Array.Empty<DetailPrototype>();
			foreach (DetailPrototype detailPrototype in array)
			{
				if (detailPrototype != null && detailPrototype.prototype == null && detailPrototype.prototypeTexture != null)
				{
					return true;
				}
			}
			return false;
		}

		private bool RefreshActiveHayFootprint()
		{
			if (activeHayDome == null || !activeHayDome.isActiveAndEnabled || !activeHayDome.ClearsTerrainFoliage)
			{
				activeHayDome = null;
				if (Time.unscaledTime >= nextHayDomeDiscoveryAt)
				{
					nextHayDomeDiscoveryAt = Time.unscaledTime + 0.5f;
					HayDomeRenderer[] array = UnityEngine.Object.FindObjectsByType<HayDomeRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
					foreach (HayDomeRenderer hayDomeRenderer in array)
					{
						if (hayDomeRenderer != null && hayDomeRenderer.ClearsTerrainFoliage && hayDomeRenderer.gameObject.scene == base.gameObject.scene)
						{
							activeHayDome = hayDomeRenderer;
							break;
						}
					}
				}
			}
			HayDomeFoliageFootprint other = ((activeHayDome != null && activeHayDome.isActiveAndEnabled) ? HayDomeFoliageFootprint.Create(activeHayDome.Layout.center, activeHayDome.Layout.radius) : default(HayDomeFoliageFootprint));
			if (activeHayFootprint.ApproximatelyEquals(other))
			{
				return false;
			}
			activeHayFootprint = other;
			return true;
		}

		private static uint Mix(uint value)
		{
			value ^= value >> 16;
			value *= 2146121005;
			value ^= value >> 15;
			value *= 2221713035u;
			return value ^ (value >> 16);
		}

		private static float Next01(ref uint state)
		{
			state = Mix(state + 2654435769u);
			return (float)(state & 0xFFFFFF) / 16777216f;
		}
	}
}
