using System;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class CampaignLevelSaveData
	{
		public string levelId = string.Empty;

		public bool completed;

		public double bestCompletionSeconds;

		public int completionCount;

		public int lastPreservedPropValue;

		public int lastMaximumPropValue;

		internal CampaignLevelSaveData CloneManaged()
		{
			return (CampaignLevelSaveData)MemberwiseClone();
		}
	}
}
