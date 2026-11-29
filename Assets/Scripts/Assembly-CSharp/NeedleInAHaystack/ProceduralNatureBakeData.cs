using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	[PreferBinarySerialization]
	public sealed class ProceduralNatureBakeData : ScriptableObject
	{
		[SerializeField]
		private GameObject[] prefabs = Array.Empty<GameObject>();

		[SerializeField]
		private ProceduralNaturePlacement[] placements = Array.Empty<ProceduralNaturePlacement>();

		[SerializeField]
		private Color biomeGroundColor = new Color(0.4f, 0.45f, 0.32f, 1f);

		[SerializeField]
		private bool hasBiomeGroundColor;

		[SerializeField]
		private bool grass;

		public GameObject[] Prefabs => prefabs ?? Array.Empty<GameObject>();

		public ProceduralNaturePlacement[] Placements => placements ?? Array.Empty<ProceduralNaturePlacement>();

		public Color BiomeGroundColor => biomeGroundColor;

		public bool HasBiomeGroundColor => hasBiomeGroundColor;

		public bool Grass => grass;

		public void Configure(GameObject[] configuredPrefabs, ProceduralNaturePlacement[] configuredPlacements, Color configuredBiomeGroundColor, bool configuredHasBiomeGroundColor, bool configuredGrass)
		{
			prefabs = configuredPrefabs ?? Array.Empty<GameObject>();
			placements = configuredPlacements ?? Array.Empty<ProceduralNaturePlacement>();
			biomeGroundColor = configuredBiomeGroundColor;
			hasBiomeGroundColor = configuredHasBiomeGroundColor;
			grass = configuredGrass;
		}
	}
}
