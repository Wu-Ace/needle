using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	[CreateAssetMenu(fileName = "ProceduralCampaignSettings", menuName = "Needle in a Haystack/Procedural Campaign Settings")]
	public sealed class ProceduralCampaignSettings : ScriptableObject
	{
		public const float DefaultNatureDrawDistance = 175f;

		public const float DefaultGrassDrawDistance = 125f;

		[Header("Site Layout")]
		[SerializeField]
		[Range(0f, 36f)]
		private float towerPositionRadius = 20f;

		[SerializeField]
		[Range(18f, 120f)]
		private float vanDistanceMin = 22f;

		[SerializeField]
		[Range(20f, 180f)]
		private float vanDistanceMax = 40f;

		[Header("Tower Clearing")]
		[SerializeField]
		[Range(6f, 30f)]
		private float towerTerrainFlattenRadius = 14f;

		[SerializeField]
		[Range(1f, 16f)]
		private float towerTerrainFeather = 6f;

		[SerializeField]
		[Range(6f, 36f)]
		private float towerNatureClearingRadius = 16f;

		[SerializeField]
		[Range(2f, 24f)]
		private float towerGrassClearingRadius = 7f;

		[Header("Van And Delivery Clearing")]
		[SerializeField]
		[Range(12f, 48f)]
		private float vanTerrainFlattenRadius = 37f;

		[SerializeField]
		[Range(1f, 16f)]
		private float vanTerrainFeather = 7f;

		[SerializeField]
		[Range(12f, 52f)]
		private float vanNatureClearingRadius = 40f;

		[SerializeField]
		[Range(2f, 24f)]
		private float vanGrassClearingRadius = 8f;

		[Header("Terrain Shape")]
		[SerializeField]
		[Range(0.002f, 0.05f)]
		private float broadNoiseFrequency = 0.013f;

		[SerializeField]
		[Range(0f, 12f)]
		private float broadNoiseAmplitude = 5.2f;

		[SerializeField]
		[Range(0.01f, 0.12f)]
		private float detailNoiseFrequency = 0.041f;

		[SerializeField]
		[Range(0f, 5f)]
		private float detailNoiseAmplitude = 1.25f;

		[SerializeField]
		[Range(0f, 24f)]
		private float boundaryHeight = 14f;

		[SerializeField]
		[Range(8f, 48f)]
		private float boundaryWidth = 28f;

		[Header("Foliage Distance Culling")]
		[Tooltip("Maximum camera distance for trees, bushes, rocks and other solid nature. Applied to both Unity Terrain trees and GPU-instanced nature batches.")]
		[SerializeField]
		[Range(80f, 260f)]
		private float natureDrawDistance = 175f;

		[Tooltip("Maximum camera distance for grass and small Terrain details. Applied to both Unity Terrain details and GPU-instanced grass batches.")]
		[SerializeField]
		[Range(40f, 180f)]
		private float grassDrawDistance = 125f;

		[Header("Grass Rendering")]
		[SerializeField]
		[Range(128f, 1024f)]
		private int grassDetailResolution = 512;

		[SerializeField]
		[Range(0.1f, 2f)]
		private float grassGlobalDensity = 1f;

		[Header("Stylized Outdoor Rendering")]
		[SerializeField]
		private Color sunlightColor = new Color(1f, 0.79f, 0.61f, 1f);

		[SerializeField]
		[Range(0.5f, 2f)]
		private float sunlightIntensity = 1.86f;

		[SerializeField]
		[Range(0f, 1f)]
		private float sunlightShadowStrength = 0.58f;

		[SerializeField]
		[Range(0.25f, 1.5f)]
		private float ambientIntensity = 0.84f;

		[SerializeField]
		[Range(0f, 1f)]
		private float reflectionIntensity = 0.38f;

		[SerializeField]
		[Range(0f, 120f)]
		private float fogStartDistance = 78f;

		[SerializeField]
		[Range(80f, 320f)]
		private float fogEndDistance = 270f;

		[SerializeField]
		[Range(0.002f, 0.08f)]
		private float natureClusterFrequency = 0.018f;

		[SerializeField]
		[Range(0f, 1f)]
		private float natureClusterThreshold = 0.38f;

		[SerializeField]
		[Range(0f, 2f)]
		private float boundaryDensityBoost = 0.72f;

		[SerializeField]
		[Range(0.5f, 5f)]
		private float terrainTextureScaleMultiplier = 1.35f;

		[Header("Biome Assets And Probabilities")]
		[Tooltip("One profile per biome. Drag the exact terrain layers, large nature prefabs, grass prefabs and ambience clips here.")]
		[SerializeField]
		private ProceduralBiomeProfile[] biomeProfiles = Array.Empty<ProceduralBiomeProfile>();

		[Tooltip("Rows correspond to levels 1-8. Each row stores Meadow through Alpine weights in enum order.")]
		[SerializeField]
		private ProceduralBiomeLevelWeights[] levelBiomeWeights = Array.Empty<ProceduralBiomeLevelWeights>();

		[Header("Weather Ambience")]
		[Tooltip("Looped rain bed. The hurricane event layers this underneath its own storm recording.")]
		[SerializeField]
		private AudioClip rainAmbience;

		[Tooltip("Looped hurricane/tornado recording. It always plays together with the rain bed during the combined event.")]
		[SerializeField]
		private AudioClip hurricaneAmbience;

		public float TowerPositionRadius => towerPositionRadius;

		public float VanDistanceMin => Mathf.Min(vanDistanceMin, vanDistanceMax);

		public float VanDistanceMax => Mathf.Max(vanDistanceMin, vanDistanceMax);

		public float TowerTerrainFlattenRadius => towerTerrainFlattenRadius;

		public float TowerTerrainFeather => towerTerrainFeather;

		public float TowerNatureClearingRadius => towerNatureClearingRadius;

		public float TowerGrassClearingRadius => towerGrassClearingRadius;

		public float VanTerrainFlattenRadius => vanTerrainFlattenRadius;

		public float VanTerrainFeather => vanTerrainFeather;

		public float VanNatureClearingRadius => vanNatureClearingRadius;

		public float VanGrassClearingRadius => vanGrassClearingRadius;

		public float BroadNoiseFrequency => broadNoiseFrequency;

		public float BroadNoiseAmplitude => broadNoiseAmplitude;

		public float DetailNoiseFrequency => detailNoiseFrequency;

		public float DetailNoiseAmplitude => detailNoiseAmplitude;

		public float BoundaryHeight => boundaryHeight;

		public float BoundaryWidth => boundaryWidth;

		public int GrassDetailResolution => Mathf.Clamp(Mathf.RoundToInt((float)grassDetailResolution / 16f) * 16, 128, 1024);

		public float NatureDrawDistance
		{
			get
			{
				if (!(natureDrawDistance > 0f))
				{
					return 175f;
				}
				return Mathf.Clamp(natureDrawDistance, 80f, 260f);
			}
		}

		public float GrassDrawDistance
		{
			get
			{
				if (!(grassDrawDistance > 0f))
				{
					return 125f;
				}
				return Mathf.Clamp(grassDrawDistance, 40f, 180f);
			}
		}

		public float GrassGlobalDensity => grassGlobalDensity;

		public Color SunlightColor => sunlightColor;

		public float SunlightIntensity => sunlightIntensity;

		public float SunlightShadowStrength => sunlightShadowStrength;

		public float AmbientIntensity => ambientIntensity;

		public float ReflectionIntensity => reflectionIntensity;

		public float FogStartDistance => Mathf.Min(fogStartDistance, fogEndDistance - 1f);

		public float FogEndDistance => Mathf.Max(fogStartDistance + 1f, fogEndDistance);

		public float NatureClusterFrequency => natureClusterFrequency;

		public float NatureClusterThreshold => natureClusterThreshold;

		public float BoundaryDensityBoost => boundaryDensityBoost;

		public float TerrainTextureScaleMultiplier => terrainTextureScaleMultiplier;

		public ProceduralBiomeProfile[] BiomeProfiles => biomeProfiles ?? Array.Empty<ProceduralBiomeProfile>();

		public AudioClip RainAmbience => rainAmbience;

		public AudioClip HurricaneAmbience => hurricaneAmbience;

		public ProceduralBiomeId SelectBiome(int zeroBasedLevelIndex, uint roll)
		{
			int num = Mathf.Clamp(zeroBasedLevelIndex, 0, 7);
			if (levelBiomeWeights == null || num >= levelBiomeWeights.Length || levelBiomeWeights[num] == null)
			{
				return ProceduralCampaignLevel.SelectBiome(num, roll);
			}
			int num2 = 0;
			for (int i = 0; i < 8; i++)
			{
				num2 += levelBiomeWeights[num].GetWeight((ProceduralBiomeId)i);
			}
			if (num2 <= 0)
			{
				return ProceduralCampaignLevel.SelectBiome(num, roll);
			}
			int num3 = (int)(roll % (uint)num2);
			for (int j = 0; j < 8; j++)
			{
				int weight = levelBiomeWeights[num].GetWeight((ProceduralBiomeId)j);
				if (num3 < weight)
				{
					return (ProceduralBiomeId)j;
				}
				num3 -= weight;
			}
			return ProceduralBiomeId.Meadow;
		}

		public void ConfigureDefaults(ProceduralBiomeProfile[] configuredProfiles)
		{
			biomeProfiles = configuredProfiles ?? Array.Empty<ProceduralBiomeProfile>();
			int[][] array = new int[8][]
			{
				new int[8] { 48, 25, 0, 22, 5, 0, 0, 0 },
				new int[8] { 32, 25, 5, 25, 10, 0, 3, 0 },
				new int[8] { 22, 18, 20, 20, 12, 0, 5, 3 },
				new int[8] { 18, 15, 15, 23, 12, 5, 7, 5 },
				new int[8] { 14, 12, 16, 18, 18, 7, 8, 7 },
				new int[8] { 10, 10, 14, 14, 14, 18, 10, 10 },
				new int[8] { 8, 8, 12, 12, 12, 14, 20, 14 },
				new int[8] { 7, 7, 10, 10, 10, 16, 22, 18 }
			};
			levelBiomeWeights = new ProceduralBiomeLevelWeights[array.Length];
			for (int i = 0; i < array.Length; i++)
			{
				levelBiomeWeights[i] = new ProceduralBiomeLevelWeights();
				levelBiomeWeights[i].Configure(array[i]);
			}
		}

		public void ReplaceBiomeProfiles(params ProceduralBiomeProfile[] replacements)
		{
			if (replacements == null || replacements.Length == 0)
			{
				return;
			}
			ProceduralBiomeProfile[] array = biomeProfiles;
			ProceduralBiomeProfile[] array2 = new ProceduralBiomeProfile[(array != null) ? array.Length : 0];
			Array.Copy(biomeProfiles ?? Array.Empty<ProceduralBiomeProfile>(), array2, array2.Length);
			foreach (ProceduralBiomeProfile proceduralBiomeProfile in replacements)
			{
				if (proceduralBiomeProfile == null)
				{
					continue;
				}
				for (int j = 0; j < array2.Length; j++)
				{
					if (array2[j] != null && array2[j].Biome == proceduralBiomeProfile.Biome)
					{
						array2[j] = proceduralBiomeProfile;
						break;
					}
				}
			}
			biomeProfiles = array2;
		}
	}
}
