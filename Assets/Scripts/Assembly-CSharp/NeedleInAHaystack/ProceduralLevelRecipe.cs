using UnityEngine;

namespace NeedleInAHaystack
{
	public readonly struct ProceduralLevelRecipe
	{
		public uint ContentSeed { get; }

		public ProceduralBiomeId Biome { get; }

		public Vector2 TowerPosition { get; }

		public Vector2 VanPosition { get; }

		public float VanYaw { get; }

		public bool HasWind { get; }

		public Vector2 WindDirection { get; }

		public float WindAcceleration { get; }

		public ProceduralLevelRecipe(uint contentSeed, ProceduralBiomeId biome, Vector2 towerPosition, Vector2 vanPosition, float vanYaw, bool hasWind, Vector2 windDirection, float windAcceleration)
		{
			ContentSeed = contentSeed;
			Biome = biome;
			TowerPosition = towerPosition;
			VanPosition = vanPosition;
			VanYaw = vanYaw;
			HasWind = hasWind;
			WindDirection = windDirection;
			WindAcceleration = windAcceleration;
		}
	}
}
