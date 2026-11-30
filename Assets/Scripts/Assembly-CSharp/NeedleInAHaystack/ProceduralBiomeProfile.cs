using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class ProceduralBiomeProfile
	{
		[SerializeField]
		private ProceduralBiomeId biome;

		[SerializeField]
		private string displayName;

		[SerializeField]
		private bool greenBiome;

		[SerializeField]
		[Min(100f)]
		private int natureInstanceCount = 600;

		[SerializeField]
		private TerrainLayer[] terrainLayers = Array.Empty<TerrainLayer>();

		[FormerlySerializedAs("naturePrefabs")]
		[SerializeField]
		private GameObject[] naturePrefabs = Array.Empty<GameObject>();

		[Tooltip("Terrain detail meshes used to cover the biome floor. These are separate from trees and rocks.")]
		[SerializeField]
		private GameObject[] grassPrefabs = Array.Empty<GameObject>();

		[SerializeField]
		[Range(0f, 1f)]
		private float grassCoverage = 0.96f;

		[SerializeField]
		[Range(0f, 1f)]
		private float grassDensity = 0.88f;

		[SerializeField]
		private AudioClip ambientClip;

		[SerializeField]
		private Color skyColor = new Color(0.25f, 0.58f, 0.96f, 1f);

		[SerializeField]
		private Color horizonColor = new Color(0.55f, 0.76f, 0.96f, 1f);

		[SerializeField]
		private Color groundColor = new Color(0.12f, 0.22f, 0.3f, 1f);

		[SerializeField]
		private Color fogColor = new Color(0.53f, 0.73f, 0.91f, 1f);

		public ProceduralBiomeId Biome => biome;

		public string DisplayName
		{
			get
			{
				if (!string.IsNullOrWhiteSpace(displayName))
				{
					return displayName;
				}
				return biome.ToString();
			}
		}

		public bool GreenBiome => greenBiome;

		public int NatureInstanceCount => Mathf.Max(100, natureInstanceCount);

		public TerrainLayer[] TerrainLayers => terrainLayers ?? Array.Empty<TerrainLayer>();

		public GameObject[] NaturePrefabs => naturePrefabs ?? Array.Empty<GameObject>();

		public GameObject[] GrassPrefabs => grassPrefabs ?? Array.Empty<GameObject>();

		public float GrassCoverage => Mathf.Clamp01(grassCoverage);

		public float GrassDensity => Mathf.Clamp01(grassDensity);

		public AudioClip AmbientClip => ambientClip;

		public Color SkyColor => skyColor;

		public Color HorizonColor => horizonColor;

		public Color GroundColor => groundColor;

		public Color FogColor => fogColor;

		public void Configure(ProceduralBiomeId configuredBiome, string configuredDisplayName, bool configuredGreenBiome, int configuredNatureInstanceCount, TerrainLayer[] configuredTerrainLayers, GameObject[] configuredNaturePrefabs, GameObject[] configuredGrassPrefabs, float configuredGrassCoverage, float configuredGrassDensity, AudioClip configuredAmbientClip, Color configuredSkyColor, Color configuredHorizonColor, Color configuredGroundColor, Color configuredFogColor)
		{
			biome = configuredBiome;
			displayName = configuredDisplayName?.Trim() ?? string.Empty;
			greenBiome = configuredGreenBiome;
			natureInstanceCount = Mathf.Max(100, configuredNatureInstanceCount);
			terrainLayers = configuredTerrainLayers ?? Array.Empty<TerrainLayer>();
			naturePrefabs = configuredNaturePrefabs ?? Array.Empty<GameObject>();
			grassPrefabs = configuredGrassPrefabs ?? Array.Empty<GameObject>();
			grassCoverage = Mathf.Clamp01(configuredGrassCoverage);
			grassDensity = Mathf.Clamp01(configuredGrassDensity);
			ambientClip = configuredAmbientClip;
			skyColor = configuredSkyColor;
			horizonColor = configuredHorizonColor;
			groundColor = configuredGroundColor;
			fogColor = configuredFogColor;
		}
	}
}
