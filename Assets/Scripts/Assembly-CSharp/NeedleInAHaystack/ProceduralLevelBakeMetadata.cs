using UnityEngine;

namespace NeedleInAHaystack
{
	[AddComponentMenu("")]
	[DisallowMultipleComponent]
	public sealed class ProceduralLevelBakeMetadata : MonoBehaviour
	{
		[SerializeField]
		private int seed;

		[SerializeField]
		private ProceduralBiomeId biome;

		[SerializeField]
		private ProceduralCampaignSettings settings;

		[SerializeField]
		[HideInInspector]
		private string ownedAssetFolder;

		[SerializeField]
		[HideInInspector]
		private Transform bakedWorldRoot;

		[SerializeField]
		[HideInInspector]
		private Transform manualPlacementRoot;

		public int Seed => seed;

		public ProceduralBiomeId Biome => biome;

		public ProceduralCampaignSettings Settings => settings;

		public string OwnedAssetFolder => ownedAssetFolder ?? string.Empty;

		public Transform BakedWorldRoot => bakedWorldRoot;

		public Transform ManualPlacementRoot => manualPlacementRoot;

		public void Configure(int configuredSeed, ProceduralBiomeId configuredBiome, ProceduralCampaignSettings configuredSettings, string configuredOwnedAssetFolder, Transform configuredBakedWorldRoot, Transform configuredManualPlacementRoot)
		{
			seed = configuredSeed;
			biome = configuredBiome;
			settings = configuredSettings;
			ownedAssetFolder = configuredOwnedAssetFolder ?? string.Empty;
			bakedWorldRoot = configuredBakedWorldRoot;
			manualPlacementRoot = configuredManualPlacementRoot;
		}
	}
}
