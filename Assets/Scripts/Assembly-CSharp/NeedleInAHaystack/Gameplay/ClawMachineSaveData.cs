using System;

namespace NeedleInAHaystack.Gameplay
{
	[Serializable]
	public sealed class ClawMachineSaveData
	{
		public string hierarchyPath;

		public int[] collectedPrizeIndices = Array.Empty<int>();

		public int stockGeneration;

		internal ClawMachineSaveData CloneManaged()
		{
			return new ClawMachineSaveData
			{
				hierarchyPath = hierarchyPath,
				collectedPrizeIndices = (int[])(collectedPrizeIndices?.Clone() ?? Array.Empty<int>()),
				stockGeneration = stockGeneration
			};
		}
	}
}
