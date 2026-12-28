using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class NeedleRunSaveData
	{
		public string endingStatsJson = string.Empty;

		public FreePlayContractProgress contracts;

		public int factoryProgressionVersion;

		public ulong factoryPurchasedMask;

		public ulong factoryPurchasedMaskHigh;

		public bool rareValueProgressionInitialized;

		public ulong rareValuePurchasedMask;

		public List<int> packagedHayIds = new List<int>();

		public int packagingQuarterRemainder;

		public List<int> compostedHayIds = new List<int>();

		public double compostBonusRemainder;

		public List<int> pasteHayIds = new List<int>();

		public double pasteBonusRemainder;

		public List<int> heavyHayIds = new List<int>();

		public double heavyBonusRemainder;

		public List<int> compactedHayIds = new List<int>();

		public int compactionQuarterRemainder;

		public int compactionHistoryVersion;

		public List<int> compactionLegacyHayIds;

		public List<CompactionPressHistory> compactionPressHistory;

		public double compactionBonusRemainder;

		public uint needlePerkLevels;

		public ulong needlePerkLevelsHigh;

		public int diceStakePercent;

		public ulong findsClearKeptLow;

		public ulong findsClearKeptHigh;

		public int needlePerkSaleRemainder;

		public int needlePerkRareAdded;

		public bool mrTidyPerk;

		public int mrTidySaleRemainder;

		public Vector3[] pileCenters;

		public int rescuePhase;

		public bool rescueCallPending;

		public double rescueCallRemaining;

		public bool freePlay;

		public int droneUpgradeLevel = 1;

		public bool shredderEverPlaced;

		public int robotArmUpgradeLevel = 1;

		public int robotVacuumUpgradeLevel = 1;

		public int clutcherUpgradeLevel = 1;

		public int freePlayResetCount;

		public bool leaderboardTainted;

		public bool freePlayNeedleCollected;

		public List<int> freePlayRetiredNeedles = new List<int>();

		public bool needleCollectionInitialized;

		public List<NeedleCollectionEntry> needleCollection = new List<NeedleCollectionEntry>();

		public List<int> leaderboardNeedlesFound = new List<int>();

		public int legacyNeedlesDeposited;

		public int[] additionalNeedlesDepositedByRarity;

		public int[] additionalNeedlesDepositedByType;

		public int[] expandedNeedlesDepositedByType;

		public List<int> campaignExtraNeedles = new List<int>();

		public int pileKind;

		public string physicsPile;

        public long bulkGiftHay;

		public int[] physicsIdCursor;

		public int farmTaskStage;
        public double slingCharge; public bool slingUsed;
        public long farmHayCleared, clearingPoints, equipmentDrawCredits;
        public bool wheelRuleSaved;
        public long wheelRuleRevision, wheelReadyUtcMs;
        public string[] wheelGiftSenders;
        public long waitingLikeChests;
        public bool hasBuriedChestLayout;
        public bool variedChestDepths;
        public bool chestOriginsSaved;
        public int naturalChestCount;
        public bool visibleChestsInitialized;
        public int visibleChestsPending;
        public int initialOrdinaryChestsPlaced;
        public bool thirtyChestLayout,cornerChestPending,timedDigChests;
        public int buriedChestLikeProgress;
        [System.Serializable] public struct ChestSpot { public bool fromLikes,tiltedCorner,uncovered,timedDig,awaitingDig; public UnityEngine.Vector3 position; public int result; }
        public ChestSpot[] buriedChestSpots;
        public bool farmNeedleChestLayout;
        public int farmChestNeedlesFound;
        public int[] farmChestNeedleTypes;
        [Serializable]
        public sealed class FixedFarmPartSave
        {
            public HayTool tool;
            public Vector3 position;
            public Quaternion rotation;
            public float length;
        }

        public uint[] fixedFarmAutomationIds;
        public FixedFarmPartSave[] fixedFarmAutomationPlan;
        public bool fixedFarmPreviewUnlocked;
        public bool fixedFarmPreviewExpansionUnlocked;
        public long fixedFarmAutomationCleared;
        public bool fixedFarmAutomationExpanded;
        public int fixedFarmExpansionCount;
        public ChestSpot[] farmNeedleChestSpots;
        public int[] queuedDrawPrizes;
        public int[] remainingDrawPrizes;
        public int clearingUnlockedTier;
        public int equipmentLikeRemainder, clearingSlotPlusOne, clearingGrantPlusOne;
        public int farmLessonInputs;
		public List<int> farmBucketHay;

		public int milestoneVersion;

		public int milestoneMask;

		public int milestoneProgress;

		public const int CurrentSchemaVersion = 10;

		public const int MaximumSavedToolDrops = 3000;

		public const int MaximumSavedBuriedFinds = 400;

		public const int DeliveredFindHeadroom = 48;

		public int schemaVersion = 10;

		public int normalizedFromSchemaVersion;

		public bool initialized;

		public bool tutorialIssued;

		public int layoutSeed;

		public int hayDistributionVersion;

		public int pileScaleVersion;

		public int angularCells;

		public int elevationCells;

		public float radius;

		public float height;

		public int totalHayPieces;

		public int competitiveCargoVersion;

		public string compressedCellRemaining = string.Empty;

		public string compressedCellSurfaceCutoff = string.Empty;

		public string compressedCellVerticalOccupancy = string.Empty;

		public int[] rarePieceLogicalIndices = Array.Empty<int>();

		public int needleCell = -1;

		public int needleSpawnAtRemovedPermille;

		public bool campaignNeedleKinds;

		public int needleExposeAtRemaining;

		public bool needleVisuallyRevealed;

		public int needleLogicalIndex = -1;

		public bool needleIsReusableTool;

		public int phase;

		public int crewCash;

		public long crewCashWide;

		public int looseHay;

		public int processedHay;

		public long sessionHayCollected = -1L;

		public int purchasedToolMask = 1;

		public int gloveUpgradeLevel;

		public int backpackUpgradeLevel;

		public int hotbarUpgradeLevel;

		public int pigValueUpgradeLevel;

		public int hopperUpgradeLevel;

		public int siloUpgradeLevel;

		public int[] machineUpgradeLevels;

		public int movementUpgradeLevel;

		public int jumpUpgradeLevel;

		public uint crewToolUpgrades;

		public DailyQuotaSaveData dailyQuota;

		public float[] crewFactorMinutes;

		public double crewFactorPartialPlayerSeconds;

		public double crewFactorPartialSeconds;

		public TributeGnomeState tributeGnome;

		public List<ClawMachineSaveData> clawMachines;

		public double elapsedSeconds;

		public double hayClearStartedAtElapsed;

		public bool hayClearRecorded;

		public uint nextToolDropId = 1u;

		public bool wheelbarrowSpawned;

		public float wheelbarrowPositionX;

		public float wheelbarrowPositionY;

		public float wheelbarrowPositionZ;

		public float wheelbarrowRotationX;

		public float wheelbarrowRotationY;

		public float wheelbarrowRotationZ;

		public float wheelbarrowRotationW = 1f;

		public uint gambleSpinSequence;

		public bool gambleSpinActive;

		public bool gambleSpinPayoutCredited;

		public float gambleSpinRemainingSeconds;

		public float gambleSpinStartRotationDegrees;

		public float gambleSpinTargetRotationDegrees;

		public int gambleSpinSourceLogicalIndex = -1;

		public int gambleSpinSourceRarity;

		public int gambleSpinOutcomeIndex;

		public int gambleSpinMultiplier;

		public int gambleSpinBaseValue;

		public int gambleSpinPayout;

		public List<NeedlePlayerInventorySaveData> playerInventories = new List<NeedlePlayerInventorySaveData>();

		public List<NeedleToolDropSaveData> toolDrops = new List<NeedleToolDropSaveData>();

		public List<NeedlePromotedHaySaveData> promotedHay = new List<NeedlePromotedHaySaveData>();

		public List<NeedleBuriedFindSaveData> buriedFinds = new List<NeedleBuriedFindSaveData>();

		public List<NeedlePigSaveData> pigs = new List<NeedlePigSaveData>();

		public List<NeedleHorseSaveData> horses = new List<NeedleHorseSaveData>();

		public List<NeedleDogSaveData> dogs = new List<NeedleDogSaveData>();

		public List<NeedleLootLockerItemSaveData> lootLockerItems = new List<NeedleLootLockerItemSaveData>();

		public long endlessHayDug;

		public int endlessNeedleBatch;

		public int endlessBatchPlanted;

		public int endlessNeedleGeneration = -1;

		public long endlessHayRegrown;

		public long endlessBoostedHayCollected;

		public List<NeedleBlueprintShelfSaveData> blueprintShelfItems = new List<NeedleBlueprintShelfSaveData>();

		public List<int> hiddenLogicalStrandIndices = new List<int>();

		public string hiddenLogicalStrandPacked;

		public int hiddenLogicalStrandPackedCount;

		public int logicalIdSpace;

		// Immutable pairs (first logical ID, length). The normal writer emits the existing v1 bitset.
        public int[] reserveRuns;
        public int reserveRunStride;
        internal void ExpandReserveRuns()
        {
            if (reserveRuns == null || reserveRuns.Length == 0) return;
            if (reserveRunStride <= 0 || (reserveRuns.Length & 1) != 0)
                throw new System.IO.InvalidDataException("Invalid reserve runs.");
            long total = 0;
            for (int i=0; i<reserveRuns.Length; i+=2)
            {
                int first=reserveRuns[i], length=reserveRuns[i+1];
                total += length;
                if (first < totalHayPieces || length <= 0 || total > logicalIdSpace ||
                    first + (long)(length-1)*reserveRunStride >= logicalIdSpace)
                    throw new System.IO.InvalidDataException("Invalid reserve range.");
            }
            var ids = new List<int>((int)total);
            for(int i=0; i<reserveRuns.Length; i+=2)
                for(int n=0; n<reserveRuns[i+1]; n++) ids.Add(reserveRuns[i]+n*reserveRunStride);
            endlessReserveIds=ids;
            reserveRuns=null;
        }

        public List<int> endlessReserveIds = new List<int>();

		public string endlessReservePacked;

		public int endlessReservePackedCount;

		public List<int> laserCutTrees = new List<int>();

		public List<NeedlePaintingSaveData> paintings = new List<NeedlePaintingSaveData>();

		internal NeedleRunSaveData ShallowCopy()
		{
			return (NeedleRunSaveData)MemberwiseClone();
		}

		internal NeedleRunSaveData CloneManaged()
		{
			NeedleRunSaveData needleRunSaveData = (NeedleRunSaveData)MemberwiseClone();
			needleRunSaveData.contracts = contracts?.Clone();
			needleRunSaveData.packagedHayIds = new List<int>(packagedHayIds ?? new List<int>());
			needleRunSaveData.compostedHayIds = new List<int>(compostedHayIds ?? new List<int>());
			needleRunSaveData.pasteHayIds = new List<int>(pasteHayIds ?? new List<int>());
			needleRunSaveData.heavyHayIds = new List<int>(heavyHayIds ?? new List<int>());
			needleRunSaveData.compactedHayIds = new List<int>(compactedHayIds ?? new List<int>());
			needleRunSaveData.compactionLegacyHayIds = ((compactionLegacyHayIds == null) ? null : new List<int>(compactionLegacyHayIds));
			needleRunSaveData.compactionPressHistory = ((compactionPressHistory == null) ? null : new List<CompactionPressHistory>());
			if (compactionPressHistory != null)
			{
				foreach (CompactionPressHistory item in compactionPressHistory)
				{
					needleRunSaveData.compactionPressHistory.Add(item?.Clone());
				}
			}
			needleRunSaveData.pileCenters = ((pileCenters == null) ? null : ((Vector3[])pileCenters.Clone()));
			needleRunSaveData.crewFactorMinutes = ((crewFactorMinutes == null) ? null : ((float[])crewFactorMinutes.Clone()));
			needleRunSaveData.freePlayRetiredNeedles = new List<int>(freePlayRetiredNeedles ?? new List<int>());
			needleRunSaveData.needleCollection = new List<NeedleCollectionEntry>(needleCollection ?? new List<NeedleCollectionEntry>());
			needleRunSaveData.leaderboardNeedlesFound = new List<int>(leaderboardNeedlesFound ?? new List<int>());
			needleRunSaveData.campaignExtraNeedles = new List<int>(campaignExtraNeedles ?? new List<int>());
			needleRunSaveData.additionalNeedlesDepositedByRarity = ((additionalNeedlesDepositedByRarity != null) ? ((int[])additionalNeedlesDepositedByRarity.Clone()) : null);
			needleRunSaveData.additionalNeedlesDepositedByType = ((additionalNeedlesDepositedByType != null) ? ((int[])additionalNeedlesDepositedByType.Clone()) : null);
			needleRunSaveData.expandedNeedlesDepositedByType = ((expandedNeedlesDepositedByType != null) ? ((int[])expandedNeedlesDepositedByType.Clone()) : null);
			needleRunSaveData.dailyQuota = dailyQuota?.CloneManaged();
			needleRunSaveData.clawMachines = new List<ClawMachineSaveData>(clawMachines?.Count ?? 0);
			if (clawMachines != null)
			{
				foreach (ClawMachineSaveData clawMachine in clawMachines)
				{
					needleRunSaveData.clawMachines.Add(clawMachine?.CloneManaged());
				}
			}
			needleRunSaveData.rarePieceLogicalIndices = (int[])(rarePieceLogicalIndices?.Clone() ?? Array.Empty<int>());
			needleRunSaveData.playerInventories = new List<NeedlePlayerInventorySaveData>(playerInventories?.Count ?? 0);
			if (playerInventories != null)
			{
				for (int i = 0; i < playerInventories.Count; i++)
				{
					needleRunSaveData.playerInventories.Add(playerInventories[i]?.CloneManaged());
				}
			}
			needleRunSaveData.farmBucketHay = farmBucketHay == null ? null : new List<int>(farmBucketHay);
			needleRunSaveData.toolDrops = new List<NeedleToolDropSaveData>(toolDrops?.Count ?? 0);
			if (toolDrops != null)
			{
				for (int j = 0; j < toolDrops.Count; j++)
				{
					needleRunSaveData.toolDrops.Add(toolDrops[j]?.CloneManaged());
				}
			}
			needleRunSaveData.promotedHay = new List<NeedlePromotedHaySaveData>(promotedHay?.Count ?? 0);
			if (promotedHay != null)
			{
				for (int k = 0; k < promotedHay.Count; k++)
				{
					needleRunSaveData.promotedHay.Add(promotedHay[k]?.CloneManaged());
				}
			}
			needleRunSaveData.buriedFinds = new List<NeedleBuriedFindSaveData>(buriedFinds?.Count ?? 0);
			if (buriedFinds != null)
			{
				for (int l = 0; l < buriedFinds.Count; l++)
				{
					needleRunSaveData.buriedFinds.Add(buriedFinds[l]?.CloneManaged());
				}
			}
			needleRunSaveData.pigs = new List<NeedlePigSaveData>(pigs?.Count ?? 0);
			if (pigs != null)
			{
				foreach (NeedlePigSaveData pig in pigs)
				{
					needleRunSaveData.pigs.Add(pig?.CloneManaged());
				}
			}
			needleRunSaveData.horses = new List<NeedleHorseSaveData>(horses?.Count ?? 0);
			if (horses != null)
			{
				foreach (NeedleHorseSaveData horse in horses)
				{
					needleRunSaveData.horses.Add(horse?.CloneManaged());
				}
			}
			needleRunSaveData.dogs = new List<NeedleDogSaveData>(dogs?.Count ?? 0);
			if (dogs != null)
			{
				foreach (NeedleDogSaveData dog in dogs)
				{
					needleRunSaveData.dogs.Add(dog?.CloneManaged());
				}
			}
			needleRunSaveData.lootLockerItems = new List<NeedleLootLockerItemSaveData>(lootLockerItems?.Count ?? 0);
			if (lootLockerItems != null)
			{
				foreach (NeedleLootLockerItemSaveData lootLockerItem in lootLockerItems)
				{
					needleRunSaveData.lootLockerItems.Add(lootLockerItem?.CloneManaged());
				}
			}
			needleRunSaveData.blueprintShelfItems = new List<NeedleBlueprintShelfSaveData>(blueprintShelfItems?.Count ?? 0);
			if (blueprintShelfItems != null)
			{
				foreach (NeedleBlueprintShelfSaveData blueprintShelfItem in blueprintShelfItems)
				{
					needleRunSaveData.blueprintShelfItems.Add(blueprintShelfItem?.CloneManaged());
				}
			}
			needleRunSaveData.hiddenLogicalStrandIndices = ((hiddenLogicalStrandIndices != null) ? new List<int>(hiddenLogicalStrandIndices) : new List<int>());
			needleRunSaveData.endlessReserveIds = ((endlessReserveIds != null) ? new List<int>(endlessReserveIds) : new List<int>());
			needleRunSaveData.physicsIdCursor = ((physicsIdCursor != null) ? ((int[])physicsIdCursor.Clone()) : null);
			needleRunSaveData.machineUpgradeLevels = ((machineUpgradeLevels != null) ? ((int[])machineUpgradeLevels.Clone()) : null);
			needleRunSaveData.laserCutTrees = new List<int>(laserCutTrees ?? new List<int>());
			needleRunSaveData.paintings = new List<NeedlePaintingSaveData>(paintings?.Count ?? 0);
			if (paintings != null)
			{
				foreach (NeedlePaintingSaveData painting in paintings)
				{
					needleRunSaveData.paintings.Add(painting?.CloneManaged());
				}
			}
			return needleRunSaveData;
		}
	}
}
