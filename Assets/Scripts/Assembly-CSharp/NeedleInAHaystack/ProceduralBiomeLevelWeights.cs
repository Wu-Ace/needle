using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class ProceduralBiomeLevelWeights
	{
		[SerializeField]
		[Min(0f)]
		private int[] biomeWeights = new int[8];

		public int GetWeight(ProceduralBiomeId biome)
		{
			if (biome < ProceduralBiomeId.Meadow || (int)biome >= biomeWeights.Length)
			{
				return 0;
			}
			return Mathf.Max(0, biomeWeights[(int)biome]);
		}

		public void Configure(params int[] configuredWeights)
		{
			biomeWeights = new int[8];
			for (int i = 0; i < biomeWeights.Length; i++)
			{
				biomeWeights[i] = ((configuredWeights != null && i < configuredWeights.Length) ? Mathf.Max(0, configuredWeights[i]) : 0);
			}
		}
	}
}
