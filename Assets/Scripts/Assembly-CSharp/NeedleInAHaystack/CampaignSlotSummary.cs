using System;
using NeedleInAHaystack.Gameplay;

namespace NeedleInAHaystack
{
	public readonly struct CampaignSlotSummary
	{
		public SearchPileMode PileMode { get; }

		public int SlotIndex { get; }

		public bool Occupied { get; }

		public bool Completed { get; }

		public bool CanContinueCompleted { get; }

		public int FirstClearRunSeed { get; }

		public bool CanResume
		{
			get
			{
				if (Occupied)
				{
					if (Completed)
					{
						return CanContinueCompleted;
					}
					return true;
				}
				return false;
			}
		}

		public int CurrentLevelIndex { get; }

		public int HighestUnlockedLevelIndex { get; }

		public int CompletedLevelCount { get; }

		public int Money { get; }

		public int PurchasedStockCount { get; }

		public int RunSeed { get; }

		public int GenerationVersion { get; }

		public string LastPlayedUtc { get; }

		public string SessionName { get; }

		public double PlaytimeSeconds { get; }

		public int SessionVisibility { get; }

		public int NeedleDifficulty { get; }

		public NeedleMap Map { get; }

		public bool ImpossibleMode { get; }

		public bool ChillMode { get; }

		public bool PhysicsHaystack { get; }

		public bool Competitive { get; }

		public bool FreePlay { get; }

		public int NeedleTargetPlayerCount { get; }

		public bool NewerVersionOnly { get; }

		public bool NewerVersionContent { get; }

		public CampaignSlotSummary(int slotIndex, bool occupied, int currentLevelIndex, int highestUnlockedLevelIndex, int completedLevelCount, int money, int purchasedStockCount, int runSeed, int generationVersion, string lastPlayedUtc, string sessionName = "", double playtimeSeconds = 0.0, int sessionVisibility = 0, int needleDifficulty = 0, int needleTargetPlayerCount = 4, bool completed = false, int searchPileMode = 0, bool canContinueCompleted = false, int? firstClearRunSeed = null, int needleMap = 0, bool impossibleMode = false, bool competitive = false, bool freePlay = false, bool chillMode = false, bool physicsHaystack = false, bool newerVersionOnly = false, bool newerVersionContent = false)
		{
			NewerVersionOnly = occupied & newerVersionOnly;
			NewerVersionContent = occupied & newerVersionContent;
			PileMode = SearchPileModes.Normalize(searchPileMode);
			PhysicsHaystack = physicsHaystack;
			Map = (NeedleMap)needleMap;
			ImpossibleMode = impossibleMode;
			ChillMode = chillMode;
			Competitive = competitive;
			FreePlay = freePlay;
			SlotIndex = slotIndex;
			Occupied = occupied;
			Completed = occupied & completed;
			CanContinueCompleted = canContinueCompleted;
			FirstClearRunSeed = firstClearRunSeed ?? runSeed;
			CurrentLevelIndex = currentLevelIndex;
			HighestUnlockedLevelIndex = highestUnlockedLevelIndex;
			CompletedLevelCount = completedLevelCount;
			Money = money;
			PurchasedStockCount = purchasedStockCount;
			RunSeed = runSeed;
			GenerationVersion = generationVersion;
			LastPlayedUtc = lastPlayedUtc ?? string.Empty;
			SessionName = sessionName ?? string.Empty;
			PlaytimeSeconds = playtimeSeconds;
			SessionVisibility = sessionVisibility;
			NeedleDifficulty = Math.Clamp(needleDifficulty, 0, 3);
			NeedleTargetPlayerCount = NeedleHaystackPlayerScale.NormalizeSaved(needleTargetPlayerCount);
		}
	}
}
