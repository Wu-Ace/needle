using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class CampaignSaveData
	{
		public const int CurrentFormatVersion = 5;

		public int formatVersion = 5;

		public long transactionRevision;

		public bool occupied;

		public bool completed;

		public bool startsInFreePlay;

		public bool competitiveMode;

		public CompetitiveRunSaveData competitive;

		public bool delayCampaignNeedle;

		public bool hasFirstClearRecord;

		public double firstClearSeconds;

		public int firstClearRunSeed;

		public string campaignId = string.Empty;

		public int highestUnlockedLevelIndex;

		public int currentLevelIndex;

		public int pendingDestinationLevelIndex = -1;

		public int money;

		public int runSeed;
        public int skyPalette;
		public int streamerAvatar;

		public int generationVersion = 1;

		public string lastPlayedUtc = string.Empty;

		public string sessionName = string.Empty;

		public double playtimeSeconds;

		public int sessionVisibility;

		public const int SinglePlayerVisibility = 3;

		public const int MaximumSessionVisibility = 3;

		public double runClockSeconds;

		public double weatherTimelineStartSeconds;

		public int needleDifficulty;

		public int needleMap;

		public bool impossibleMode;

		public bool chillMode;

		public bool physicsHaystack;

		public bool dayNightCycleOff;

		public bool streamerMode;

		public bool streamerModeUsed;

		public bool endlessHaystack;

		public int endlessRegrowSpeed;

		public string lastPlayedVersion;

		public int searchPileMode;

		public int needleTargetPlayerCount = 4;

		public NeedleRunSaveData needleRun = new NeedleRunSaveData();

		public List<CampaignLevelSaveData> levels = new List<CampaignLevelSaveData>();

		public List<CampaignPurchasedStockSaveData> purchasedStock = new List<CampaignPurchasedStockSaveData>();

		public List<string> appliedRewardKeys = new List<string>();

		internal CampaignSaveData ShallowCopy()
		{
			return (CampaignSaveData)MemberwiseClone();
		}

		internal CampaignSaveData CloneManaged()
		{
			return Clone(shareRunLists: false);
		}

		internal CampaignSaveData CloneSharingRunLists()
		{
			return Clone(shareRunLists: true);
		}

		private CampaignSaveData Clone(bool shareRunLists)
		{
			CampaignSaveData campaignSaveData = (CampaignSaveData)MemberwiseClone();
			campaignSaveData.competitive = competitive?.CloneManaged();
			campaignSaveData.needleRun = ((!shareRunLists) ? needleRun?.CloneManaged() : needleRun?.ShallowCopy()) ?? new NeedleRunSaveData();
			campaignSaveData.levels = new List<CampaignLevelSaveData>(levels?.Count ?? 0);
			if (levels != null)
			{
				for (int i = 0; i < levels.Count; i++)
				{
					campaignSaveData.levels.Add(levels[i]?.CloneManaged());
				}
			}
			campaignSaveData.purchasedStock = new List<CampaignPurchasedStockSaveData>(purchasedStock?.Count ?? 0);
			if (purchasedStock != null)
			{
				for (int j = 0; j < purchasedStock.Count; j++)
				{
					campaignSaveData.purchasedStock.Add(purchasedStock[j]?.CloneManaged());
				}
			}
			campaignSaveData.appliedRewardKeys = ((appliedRewardKeys != null) ? new List<string>(appliedRewardKeys) : new List<string>());
			return campaignSaveData;
		}
	}
}

