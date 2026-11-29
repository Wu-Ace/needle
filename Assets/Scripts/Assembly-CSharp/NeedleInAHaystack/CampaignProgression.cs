using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class CampaignProgression
	{
		private const string NeedleCampaignId = "needle-in-a-haystack";

		[ThreadStatic]
		private static BitArray hiddenSeenBits;

		internal const int EndlessIdSpaceMultiplier = 4;

		public static CampaignSaveData CreateFresh(string campaignId, IReadOnlyList<string> orderedLevelIds)
		{
			CampaignSaveData obj = new CampaignSaveData
			{
				occupied = true,
				campaignId = (campaignId?.Trim() ?? string.Empty),
				highestUnlockedLevelIndex = ((orderedLevelIds == null || orderedLevelIds.Count <= 0) ? (-1) : 0)
			};
			Normalize(obj, obj.campaignId, orderedLevelIds);
			return obj;
		}

		public static CampaignSaveData CreateTransientSmokeRun(string campaignId, IReadOnlyList<string> orderedLevelIds, int requestedLevelIndex)
		{
			int num = orderedLevelIds?.Count ?? 0;
			if (requestedLevelIndex < 0 || requestedLevelIndex >= num)
			{
				throw new ArgumentOutOfRangeException("requestedLevelIndex", requestedLevelIndex, $"Smoke campaign level must be between 0 and {Math.Max(0, num - 1)}.");
			}
			CampaignSaveData campaignSaveData = CreateFresh(campaignId, orderedLevelIds);
			campaignSaveData.highestUnlockedLevelIndex = requestedLevelIndex;
			Normalize(campaignSaveData, campaignSaveData.campaignId, orderedLevelIds);
			return campaignSaveData;
		}

		public static void Normalize(CampaignSaveData data, string campaignId, IReadOnlyList<string> orderedLevelIds)
		{
			if (data == null)
			{
				throw new ArgumentNullException("data");
			}
			data.formatVersion = 5;
			data.transactionRevision = Math.Max(0L, data.transactionRevision);
			data.campaignId = campaignId?.Trim() ?? string.Empty;
			data.sessionName = (data.sessionName ?? string.Empty).Trim();
			if (data.sessionName.Length > 32)
			{
				data.sessionName = data.sessionName.Substring(0, 32);
			}
			data.playtimeSeconds = Math.Max(0.0, data.playtimeSeconds);
			data.sessionVisibility = Math.Clamp(data.sessionVisibility, 0, 3);
			data.runClockSeconds = (IsFiniteNonNegative(data.runClockSeconds) ? data.runClockSeconds : 0.0);
			data.weatherTimelineStartSeconds = (IsFiniteNonNegative(data.weatherTimelineStartSeconds) ? data.weatherTimelineStartSeconds : 0.0);
			data.needleDifficulty = Math.Clamp(data.needleDifficulty, 0, 3);
			data.needleTargetPlayerCount = NeedleHaystackPlayerScale.NormalizeSaved(data.needleTargetPlayerCount);
			CampaignSaveData campaignSaveData = data;
			if (campaignSaveData.needleRun == null)
			{
				campaignSaveData.needleRun = new NeedleRunSaveData();
			}
			data.searchPileMode = (int)SearchPileModes.Normalize(data.searchPileMode);
			NormalizeNeedleRun(data.needleRun);
			data.needleTargetPlayerCount = NeedleFreePlayPolicy.ResolveSavedHaystackSize(data);
			if (data.competitiveMode)
			{
				if (data.competitive == null)
				{
					throw new InvalidDataException("Missing competitive save state.");
				}
				if (!data.competitive.IsValid(out var failure))
				{
					throw new InvalidDataException(failure);
				}
				foreach (CompetitiveRacerSaveData racer in data.competitive.racers)
				{
					if (racer.pile != null)
					{
						NormalizeNeedleRun(racer.pile);
					}
				}
			}
			campaignSaveData = data;
			if (campaignSaveData.levels == null)
			{
				campaignSaveData.levels = new List<CampaignLevelSaveData>();
			}
			campaignSaveData = data;
			if (campaignSaveData.purchasedStock == null)
			{
				campaignSaveData.purchasedStock = new List<CampaignPurchasedStockSaveData>();
			}
			campaignSaveData = data;
			if (campaignSaveData.appliedRewardKeys == null)
			{
				campaignSaveData.appliedRewardKeys = new List<string>();
			}
			Dictionary<string, CampaignLevelSaveData> dictionary = new Dictionary<string, CampaignLevelSaveData>(StringComparer.Ordinal);
			for (int i = 0; i < data.levels.Count; i++)
			{
				CampaignLevelSaveData campaignLevelSaveData = data.levels[i];
				if (campaignLevelSaveData != null && !string.IsNullOrWhiteSpace(campaignLevelSaveData.levelId))
				{
					campaignLevelSaveData.levelId = campaignLevelSaveData.levelId.Trim();
					campaignLevelSaveData.completionCount = Math.Max(0, campaignLevelSaveData.completionCount);
					campaignLevelSaveData.lastMaximumPropValue = Math.Max(0, campaignLevelSaveData.lastMaximumPropValue);
					campaignLevelSaveData.lastPreservedPropValue = Math.Clamp(campaignLevelSaveData.lastPreservedPropValue, 0, campaignLevelSaveData.lastMaximumPropValue);
					if (!IsFiniteNonNegative(campaignLevelSaveData.bestCompletionSeconds))
					{
						campaignLevelSaveData.bestCompletionSeconds = 0.0;
					}
					if (!dictionary.ContainsKey(campaignLevelSaveData.levelId))
					{
						dictionary.Add(campaignLevelSaveData.levelId, campaignLevelSaveData);
					}
				}
			}
			data.levels.Clear();
			if (orderedLevelIds != null)
			{
				for (int j = 0; j < orderedLevelIds.Count; j++)
				{
					string text = orderedLevelIds[j]?.Trim() ?? string.Empty;
					if (string.IsNullOrEmpty(text))
					{
						text = $"level-{j + 1:00}";
					}
					if (!dictionary.TryGetValue(text, out var value))
					{
						value = new CampaignLevelSaveData
						{
							levelId = text
						};
					}
					data.levels.Add(value);
				}
			}
			int num = data.levels.Count - 1;
			data.highestUnlockedLevelIndex = ((num < 0) ? (-1) : Math.Max(0, Math.Min(data.highestUnlockedLevelIndex, num)));
			data.currentLevelIndex = ((data.highestUnlockedLevelIndex < 0) ? (-1) : Math.Max(0, Math.Min(data.currentLevelIndex, data.highestUnlockedLevelIndex)));
			data.pendingDestinationLevelIndex = ((data.pendingDestinationLevelIndex >= 0 && data.pendingDestinationLevelIndex <= data.highestUnlockedLevelIndex) ? data.pendingDestinationLevelIndex : (-1));
			if (data.completed)
			{
				data.pendingDestinationLevelIndex = -1;
			}
			data.money = Math.Max(0, data.money);
			data.generationVersion = Math.Max(1, data.generationVersion);
			data.lastPlayedUtc = NormalizeUtcTimestamp(data.lastPlayedUtc);
			NormalizePurchasedStock(data.purchasedStock);
			NormalizeRewardKeys(data.appliedRewardKeys);
		}

		public static CampaignSaveSlotsData CreateEmptySlots(string campaignId, IReadOnlyList<string> orderedLevelIds)
		{
			CampaignSaveSlotsData campaignSaveSlotsData = new CampaignSaveSlotsData();
			NormalizeSlots(campaignSaveSlotsData, campaignId, orderedLevelIds);
			return campaignSaveSlotsData;
		}

		public static void NormalizeSlots(CampaignSaveSlotsData data, string campaignId, IReadOnlyList<string> orderedLevelIds)
		{
			if (data == null)
			{
				throw new ArgumentNullException("data");
			}
			string text = campaignId?.Trim() ?? string.Empty;
			data.formatVersion = 5;
			data.transactionRevision = Math.Max(0L, data.transactionRevision);
			if (data.slots == null)
			{
				data.slots = new List<CampaignSaveData>();
			}
			if (data.slots.Count > 50)
			{
				data.slots.RemoveRange(50, data.slots.Count - 50);
			}
			while (data.slots.Count < 50)
			{
				data.slots.Add(CreateEmptySlot(text));
			}
			for (int i = 0; i < data.slots.Count; i++)
			{
				CampaignSaveData campaignSaveData = data.slots[i];
				if (campaignSaveData != null && campaignSaveData.occupied)
				{
					RepairNeedleCollections(campaignSaveData);
				}
				if (campaignSaveData != null && campaignSaveData.occupied && !HasValidNeedleCollection(campaignSaveData))
				{
					continue;
				}
				if (campaignSaveData != null && NewerVersionSave.RepairRoundedDownColossal(campaignSaveData))
				{
					Debug.LogWarning($"[NeedleSave] Save {i + 1}: its haystack size is Colossal again " + "(an older version had rounded it down to Massive).");
				}
				if (campaignSaveData == null || !NewerVersionSave.CannotOpen(campaignSaveData))
				{
					if (campaignSaveData != null && campaignSaveData.occupied && string.Equals(text, "needle-in-a-haystack", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(campaignSaveData.campaignId) && !string.Equals(campaignSaveData.campaignId.Trim(), text, StringComparison.Ordinal))
					{
						campaignSaveData.campaignId = "needle-in-a-haystack";
					}
					if (campaignSaveData == null || (campaignSaveData.occupied && !string.Equals(campaignSaveData.campaignId?.Trim(), text, StringComparison.Ordinal)))
					{
						data.slots[i] = CreateEmptySlot(text);
					}
					else if (!campaignSaveData.occupied)
					{
						ResetEmptySlot(campaignSaveData, text);
					}
					else
					{
						Normalize(campaignSaveData, text, orderedLevelIds);
					}
				}
			}
			data.selectedSlotIndex = ((data.selectedSlotIndex >= 0 && data.selectedSlotIndex < 50) ? data.selectedSlotIndex : (-1));
		}

		private static void RepairNeedleCollections(CampaignSaveData slot)
		{
			NeedleCollectionRepair.Repair(slot.needleRun);
			if (!slot.competitiveMode || slot.competitive?.racers == null)
			{
				return;
			}
			foreach (CompetitiveRacerSaveData racer in slot.competitive.racers)
			{
				if (racer != null)
				{
					NeedleCollectionRepair.Repair(racer.pile);
				}
			}
		}

		public static bool NeedsNeedleCollectionRepair(CampaignSaveSlotsData data)
		{
			if (data?.slots == null)
			{
				return false;
			}
			foreach (CampaignSaveData slot in data.slots)
			{
				if (slot == null)
				{
					continue;
				}
				if (NeedleCollectionRepair.NeedsRepair(slot.needleRun))
				{
					return true;
				}
				if (slot.needleRun != null && NeedleSpawnPolicy.NeedsRepair(slot.needleRun))
				{
					return true;
				}
				if (!slot.competitiveMode || slot.competitive?.racers == null)
				{
					continue;
				}
				foreach (CompetitiveRacerSaveData racer in slot.competitive.racers)
				{
					if (racer != null && (NeedleCollectionRepair.NeedsRepair(racer.pile) || NeedleSpawnPolicy.NeedsRepair(racer.pile)))
					{
						return true;
					}
				}
			}
			return false;
		}

		public static bool HasValidNeedleCollection(CampaignSaveData slot)
		{
			if (slot?.needleRun == null)
			{
				return true;
			}
			try
			{
				NeedleCollectionPolicy.Validate(slot.needleRun);
				return true;
			}
			catch (InvalidDataException ex)
			{
				Debug.LogWarning("[NeedleSave] Slot refused by the needle collection check: " + ex.Message + " entries=" + (slot.needleRun.needleCollection?.Count ?? 0) + " resets=" + slot.needleRun.freePlayResetCount + " total=" + slot.needleRun.totalHayPieces);
				return false;
			}
		}

		public static CampaignSlotSummary GetSlotSummary(CampaignSaveSlotsData data, int slotIndex)
		{
			if (data?.slots == null || slotIndex < 0 || slotIndex >= data.slots.Count)
			{
				throw new ArgumentOutOfRangeException("slotIndex");
			}
			CampaignSaveData campaignSaveData = data.slots[slotIndex];
			int num = 0;
			if (campaignSaveData?.levels != null)
			{
				for (int i = 0; i < campaignSaveData.levels.Count; i++)
				{
					CampaignLevelSaveData campaignLevelSaveData = campaignSaveData.levels[i];
					if (campaignLevelSaveData != null && campaignLevelSaveData.completed)
					{
						num++;
					}
				}
			}
			int num2 = 0;
			if (campaignSaveData?.purchasedStock != null)
			{
				for (int j = 0; j < campaignSaveData.purchasedStock.Count; j++)
				{
					int num3 = Math.Max(0, campaignSaveData.purchasedStock[j]?.count ?? 0);
					num2 = ((num2 > int.MaxValue - num3) ? int.MaxValue : (num2 + num3));
				}
			}
			return new CampaignSlotSummary(slotIndex, campaignSaveData?.occupied ?? false, campaignSaveData?.currentLevelIndex ?? (-1), campaignSaveData?.highestUnlockedLevelIndex ?? (-1), num, Math.Max(0, campaignSaveData?.money ?? 0), num2, campaignSaveData?.runSeed ?? 0, Math.Max(1, campaignSaveData?.generationVersion ?? 1), campaignSaveData?.lastPlayedUtc ?? string.Empty, campaignSaveData?.sessionName ?? string.Empty, Math.Max(0.0, campaignSaveData?.playtimeSeconds ?? 0.0), Math.Clamp(campaignSaveData?.sessionVisibility ?? 0, 0, 3), Math.Clamp(campaignSaveData?.needleDifficulty ?? 0, 0, 3), NeedleHaystackPlayerScale.NormalizeSaved(campaignSaveData?.needleTargetPlayerCount ?? 4), campaignSaveData?.completed ?? false, campaignSaveData?.searchPileMode ?? 0, NeedleFreePlayPolicy.CanContinue(campaignSaveData), (campaignSaveData != null && campaignSaveData.hasFirstClearRecord) ? new int?(campaignSaveData.firstClearRunSeed) : ((int?)null), campaignSaveData?.needleMap ?? 0, campaignSaveData?.impossibleMode ?? false, campaignSaveData?.competitiveMode ?? false, (campaignSaveData != null && campaignSaveData.startsInFreePlay) || (campaignSaveData != null && campaignSaveData.needleRun?.freePlay == true) || NeedleFreePlayPolicy.CanContinue(campaignSaveData), campaignSaveData?.chillMode ?? false, campaignSaveData?.physicsHaystack ?? false, NewerVersionSave.CannotOpen(campaignSaveData), NewerVersionSave.HasNewerContent(campaignSaveData));
		}

		public static bool IsLevelUnlocked(CampaignSaveData data, int levelIndex)
		{
			if (data != null && levelIndex >= 0 && levelIndex < data.levels.Count)
			{
				return levelIndex <= data.highestUnlockedLevelIndex;
			}
			return false;
		}

		public static bool TryGetBestTime(CampaignSaveData data, int levelIndex, out double seconds)
		{
			if (data != null && levelIndex >= 0 && levelIndex < data.levels.Count)
			{
				CampaignLevelSaveData campaignLevelSaveData = data.levels[levelIndex];
				if (campaignLevelSaveData != null && campaignLevelSaveData.completed && IsFiniteNonNegative(campaignLevelSaveData.bestCompletionSeconds))
				{
					seconds = campaignLevelSaveData.bestCompletionSeconds;
					return true;
				}
			}
			seconds = 0.0;
			return false;
		}

		public static CampaignLevelResult RecordCompletion(CampaignSaveData data, string campaignId, IReadOnlyList<string> orderedLevelIds, int levelIndex, double completionSeconds)
		{
			return RecordCompletionInternal(data, campaignId, orderedLevelIds, levelIndex, completionSeconds, 0, 0);
		}

		public static CampaignLevelResult RecordCompletionWithValue(CampaignSaveData data, string campaignId, IReadOnlyList<string> orderedLevelIds, int levelIndex, double completionSeconds, int preservedPropValue, int maximumPropValue)
		{
			maximumPropValue = Math.Max(0, maximumPropValue);
			preservedPropValue = Math.Clamp(preservedPropValue, 0, maximumPropValue);
			return RecordCompletionInternal(data, campaignId, orderedLevelIds, levelIndex, completionSeconds, preservedPropValue, maximumPropValue);
		}

		private static CampaignLevelResult RecordCompletionInternal(CampaignSaveData data, string campaignId, IReadOnlyList<string> orderedLevelIds, int levelIndex, double completionSeconds, int preservedPropValue, int maximumPropValue)
		{
			if (!IsFiniteNonNegative(completionSeconds))
			{
				throw new ArgumentOutOfRangeException("completionSeconds");
			}
			Normalize(data, campaignId, orderedLevelIds);
			if (levelIndex < 0 || levelIndex >= data.levels.Count)
			{
				throw new ArgumentOutOfRangeException("levelIndex");
			}
			CampaignLevelSaveData campaignLevelSaveData = data.levels[levelIndex];
			bool flag = !campaignLevelSaveData.completed;
			double num = (campaignLevelSaveData.completed ? campaignLevelSaveData.bestCompletionSeconds : 0.0);
			bool flag2 = flag || num <= 0.0 || completionSeconds < num;
			int highestUnlockedLevelIndex = data.highestUnlockedLevelIndex;
			campaignLevelSaveData.completed = true;
			campaignLevelSaveData.completionCount = ((campaignLevelSaveData.completionCount == int.MaxValue) ? int.MaxValue : (campaignLevelSaveData.completionCount + 1));
			if (flag2)
			{
				campaignLevelSaveData.bestCompletionSeconds = completionSeconds;
			}
			campaignLevelSaveData.lastMaximumPropValue = maximumPropValue;
			campaignLevelSaveData.lastPreservedPropValue = preservedPropValue;
			if (levelIndex <= data.highestUnlockedLevelIndex && levelIndex + 1 < data.levels.Count)
			{
				data.highestUnlockedLevelIndex = Math.Max(data.highestUnlockedLevelIndex, levelIndex + 1);
			}
			bool unlockedNextLevel = data.highestUnlockedLevelIndex > highestUnlockedLevelIndex;
			return new CampaignLevelResult(levelIndex, campaignLevelSaveData.levelId, completionSeconds, num, campaignLevelSaveData.bestCompletionSeconds, campaignLevelSaveData.completionCount, flag, flag2, unlockedNextLevel, data.highestUnlockedLevelIndex, campaignLevelSaveData.lastPreservedPropValue, campaignLevelSaveData.lastMaximumPropValue);
		}

		private static bool IsFiniteNonNegative(double value)
		{
			if (!double.IsNaN(value) && !double.IsInfinity(value))
			{
				return value >= 0.0;
			}
			return false;
		}

		private static CampaignSaveData CreateEmptySlot(string campaignId)
		{
			CampaignSaveData campaignSaveData = new CampaignSaveData();
			ResetEmptySlot(campaignSaveData, campaignId);
			return campaignSaveData;
		}

		private static void ResetEmptySlot(CampaignSaveData slot, string campaignId)
		{
			slot.formatVersion = 5;
			slot.occupied = false;
			slot.completed = false;
			slot.campaignId = campaignId;
			slot.highestUnlockedLevelIndex = -1;
			slot.currentLevelIndex = -1;
			slot.pendingDestinationLevelIndex = -1;
			slot.money = 0;
			slot.runSeed = 0;
			slot.generationVersion = 1;
			slot.lastPlayedUtc = string.Empty;
			slot.sessionName = string.Empty;
			slot.playtimeSeconds = 0.0;
			slot.sessionVisibility = 0;
			slot.runClockSeconds = 0.0;
			slot.weatherTimelineStartSeconds = 0.0;
			slot.levels = new List<CampaignLevelSaveData>();
			slot.purchasedStock = new List<CampaignPurchasedStockSaveData>();
			slot.appliedRewardKeys = new List<string>();
			slot.needleDifficulty = 0;
			slot.needleMap = 0;
			slot.impossibleMode = false;
			slot.chillMode = false;
			slot.dayNightCycleOff = false;
			slot.streamerMode = false;
			slot.streamerModeUsed = false;
			slot.endlessHaystack = false;
			slot.endlessRegrowSpeed = 0;
			slot.searchPileMode = 0;
			slot.needleTargetPlayerCount = 4;
			slot.needleRun = new NeedleRunSaveData();
		}

		private static BitArray HiddenSeenBits(int count)
		{
			if (hiddenSeenBits == null || hiddenSeenBits.Length < count)
			{
				hiddenSeenBits = new BitArray(Math.Max(count, 1));
			}
			else
			{
				hiddenSeenBits.SetAll(value: false);
			}
			return hiddenSeenBits;
		}

		private static void NormalizeNeedleRun(NeedleRunSaveData run)
		{
			if (run.competitiveCargoVersion < 0 || run.competitiveCargoVersion > 1)
			{
				throw new InvalidDataException("Unsupported competitive cargo version; preserve the original save.");
			}
			if (NeedleSpawnPolicy.Repair(run))
			{
				Debug.LogWarning($"[NeedleSave] Repaired a pending needle that did not add up: now logical={run.needleLogicalIndex} " + $"cell={run.needleCell} phase={run.phase} threshold={run.needleSpawnAtRemovedPermille}");
			}
			NeedleSpawnPolicy.Validate(run);
			NeedleCollectionRepair.Repair(run);
			NeedleCollectionPolicy.Validate(run);
			FreePlayContractPolicy.WithdrawUnknownActive(run.contracts);
			FreePlayContractPolicy.Validate(run.contracts);
			if (run.hayDistributionVersion < 0 || run.hayDistributionVersion > 1)
			{
				throw new InvalidDataException("Unsupported hay distribution version; preserve the original save.");
			}
			if (run.pileScaleVersion < 0 || run.pileScaleVersion > 10)
			{
				throw new InvalidDataException("Unsupported pile scale version; preserve the original save.");
			}
			if (run.normalizedFromSchemaVersion <= 0 || run.normalizedFromSchemaVersion >= 10 || run.schemaVersion < run.normalizedFromSchemaVersion)
			{
				run.normalizedFromSchemaVersion = run.schemaVersion;
			}
			run.schemaVersion = 10;
			run.angularCells = Math.Clamp(run.angularCells, 0, 256);
			run.elevationCells = Math.Clamp(run.elevationCells, 0, 64);
			run.radius = (IsFinitePositive(run.radius) ? Math.Clamp(run.radius, 1f, 100f) : 0f);
			run.height = (IsFinitePositive(run.height) ? Math.Clamp(run.height, 1f, run.pileScaleVersion == 10 ? 500f : 100f) : 0f);
			run.totalHayPieces = Math.Clamp(run.totalHayPieces, 0, run.pileScaleVersion == 10 ? 150000000 : 50000000);
			NeedleRunSaveData needleRunSaveData = run;
			if (needleRunSaveData.compressedCellRemaining == null)
			{
				needleRunSaveData.compressedCellRemaining = string.Empty;
			}
			needleRunSaveData = run;
			if (needleRunSaveData.compressedCellSurfaceCutoff == null)
			{
				needleRunSaveData.compressedCellSurfaceCutoff = string.Empty;
			}
			needleRunSaveData = run;
			if (needleRunSaveData.compressedCellVerticalOccupancy == null)
			{
				needleRunSaveData.compressedCellVerticalOccupancy = string.Empty;
			}
			if (run.compressedCellRemaining.Length > 1000000)
			{
				run.compressedCellRemaining = string.Empty;
			}
			if (run.compressedCellSurfaceCutoff.Length > 1000000)
			{
				run.compressedCellSurfaceCutoff = string.Empty;
			}
			if (run.compressedCellVerticalOccupancy.Length > 1000000)
			{
				run.compressedCellVerticalOccupancy = string.Empty;
			}
			run.needleCell = Math.Max(-1, run.needleCell);
			run.needleExposeAtRemaining = Math.Clamp(run.needleExposeAtRemaining, 0, 65535);
			run.needleLogicalIndex = ((run.needleLogicalIndex >= 0 && run.needleLogicalIndex < Math.Max(0, run.totalHayPieces)) ? run.needleLogicalIndex : (-1));
			run.phase = Math.Clamp(run.phase, 0, 3);
			run.crewCash = Math.Max(0, run.crewCash);
			run.crewCashWide = CrewCashPolicy.Clamp(run.crewCashWide);
			run.looseHay = Math.Max(0, run.looseHay);
			run.processedHay = Math.Max(0, run.processedHay);
			run.purchasedToolMask = Math.Clamp(run.purchasedToolMask, 1, 65535);
			run.backpackUpgradeLevel = Math.Clamp(run.backpackUpgradeLevel, 0, 5);
			run.hotbarUpgradeLevel = Math.Clamp(run.hotbarUpgradeLevel, 0, 4);
			run.pigValueUpgradeLevel = Math.Clamp(run.pigValueUpgradeLevel, 0, 3);
			run.hopperUpgradeLevel = Math.Clamp(run.hopperUpgradeLevel, 0, 3);
			run.siloUpgradeLevel = Math.Clamp(run.siloUpgradeLevel, 0, 3);
			run.machineUpgradeLevels = FactoryMachineUpgrades.NormalizeSaved(run.machineUpgradeLevels);
			run.movementUpgradeLevel = Math.Clamp(run.movementUpgradeLevel, 0, 5);
			run.jumpUpgradeLevel = Math.Clamp(run.jumpUpgradeLevel, 0, 5);
			run.crewToolUpgrades = CrewToolUpgradeBalance.Normalize(run.crewToolUpgrades);
			run.gloveUpgradeLevel = Math.Clamp(run.gloveUpgradeLevel, 0, 5);
			run.droneUpgradeLevel = Math.Clamp(run.droneUpgradeLevel, 1, 5);
			run.robotArmUpgradeLevel = Math.Clamp(run.robotArmUpgradeLevel, 1, 5);
			run.clutcherUpgradeLevel = Math.Clamp(run.clutcherUpgradeLevel, 1, 5);
			run.robotVacuumUpgradeLevel = Math.Clamp(run.robotVacuumUpgradeLevel, 1, 5);
			run.elapsedSeconds = (IsFiniteNonNegative(run.elapsedSeconds) ? run.elapsedSeconds : 0.0);
			run.hayClearStartedAtElapsed = (IsFiniteNonNegative(run.hayClearStartedAtElapsed) ? Math.Min(run.elapsedSeconds, run.hayClearStartedAtElapsed) : 0.0);
			if (run.nextToolDropId == 0)
			{
				run.nextToolDropId = 1u;
			}
			if (!IsFinite(run.wheelbarrowPositionX) || !IsFinite(run.wheelbarrowPositionY) || !IsFinite(run.wheelbarrowPositionZ) || !IsFinite(run.wheelbarrowRotationX) || !IsFinite(run.wheelbarrowRotationY) || !IsFinite(run.wheelbarrowRotationZ) || !IsFinite(run.wheelbarrowRotationW) || !(RotationMagnitudeSquared(run.wheelbarrowRotationX, run.wheelbarrowRotationY, run.wheelbarrowRotationZ, run.wheelbarrowRotationW) > 1E-06f))
			{
				run.wheelbarrowSpawned = false;
			}
			if (run.gambleSpinSequence == 0 || run.gambleSpinSourceLogicalIndex < 0 || run.gambleSpinSourceLogicalIndex >= run.totalHayPieces || run.gambleSpinSourceRarity < 1 || run.gambleSpinSourceRarity > 3 || run.gambleSpinOutcomeIndex < 0 || run.gambleSpinOutcomeIndex >= 5 || run.gambleSpinMultiplier != HayGambleWheelMath.GetMultiplier(run.gambleSpinOutcomeIndex) || run.gambleSpinBaseValue <= 0 || run.gambleSpinPayout != HayGambleWheelMath.CalculatePayout(run.gambleSpinBaseValue, run.gambleSpinMultiplier) || !IsFinite(run.gambleSpinRemainingSeconds) || !IsFinite(run.gambleSpinStartRotationDegrees) || !IsFinite(run.gambleSpinTargetRotationDegrees))
			{
				run.gambleSpinSequence = 0u;
				run.gambleSpinActive = false;
				run.gambleSpinPayoutCredited = false;
				run.gambleSpinRemainingSeconds = 0f;
				run.gambleSpinStartRotationDegrees = 0f;
				run.gambleSpinTargetRotationDegrees = 0f;
				run.gambleSpinSourceLogicalIndex = -1;
				run.gambleSpinSourceRarity = 0;
				run.gambleSpinOutcomeIndex = 0;
				run.gambleSpinMultiplier = 0;
				run.gambleSpinBaseValue = 0;
				run.gambleSpinPayout = 0;
			}
			else
			{
				run.gambleSpinRemainingSeconds = Math.Clamp(run.gambleSpinRemainingSeconds, 0f, 30f);
				if (run.gambleSpinPayoutCredited)
				{
					run.gambleSpinActive = false;
				}
			}
			needleRunSaveData = run;
			if (needleRunSaveData.playerInventories == null)
			{
				needleRunSaveData.playerInventories = new List<NeedlePlayerInventorySaveData>();
			}
			needleRunSaveData = run;
			if (needleRunSaveData.toolDrops == null)
			{
				needleRunSaveData.toolDrops = new List<NeedleToolDropSaveData>();
			}
			needleRunSaveData = run;
			if (needleRunSaveData.promotedHay == null)
			{
				needleRunSaveData.promotedHay = new List<NeedlePromotedHaySaveData>();
			}
			needleRunSaveData = run;
			if (needleRunSaveData.buriedFinds == null)
			{
				needleRunSaveData.buriedFinds = new List<NeedleBuriedFindSaveData>();
			}
			needleRunSaveData = run;
			if (needleRunSaveData.pigs == null)
			{
				needleRunSaveData.pigs = new List<NeedlePigSaveData>();
			}
			needleRunSaveData = run;
			if (needleRunSaveData.horses == null)
			{
				needleRunSaveData.horses = new List<NeedleHorseSaveData>();
			}
			needleRunSaveData = run;
			if (needleRunSaveData.dogs == null)
			{
				needleRunSaveData.dogs = new List<NeedleDogSaveData>();
			}
			DogSavePolicy.Normalize(run.dogs);
			needleRunSaveData = run;
			if (needleRunSaveData.hiddenLogicalStrandIndices == null)
			{
				needleRunSaveData.hiddenLogicalStrandIndices = new List<int>();
			}
			needleRunSaveData = run;
			if (needleRunSaveData.laserCutTrees == null)
			{
				needleRunSaveData.laserCutTrees = new List<int>();
			}
			if (run.playerInventories.Count > 16)
			{
				run.playerInventories.RemoveRange(16, run.playerInventories.Count - 16);
			}
			if (run.toolDrops.Count > 3000)
			{
				run.toolDrops.RemoveRange(3000, run.toolDrops.Count - 3000);
			}
			run.buriedFinds.RemoveAll(HaystackDirector.IsSpentDeliveredExplosive);
			if (run.buriedFinds.Count > 400)
			{
				run.buriedFinds.RemoveRange(400, run.buriedFinds.Count - 400);
			}
			HashSet<uint> hashSet = new HashSet<uint>();
			HashSet<int> hashSet2 = new HashSet<int>();
			for (int num = run.buriedFinds.Count - 1; num >= 0; num--)
			{
				NeedleBuriedFindSaveData needleBuriedFindSaveData = run.buriedFinds[num];
				bool flag = needleBuriedFindSaveData != null && IsFinite(needleBuriedFindSaveData.positionX) && IsFinite(needleBuriedFindSaveData.positionY) && IsFinite(needleBuriedFindSaveData.positionZ) && IsFinite(needleBuriedFindSaveData.rotationX) && IsFinite(needleBuriedFindSaveData.rotationY) && IsFinite(needleBuriedFindSaveData.rotationZ) && IsFinite(needleBuriedFindSaveData.rotationW);
				bool flag2 = needleBuriedFindSaveData != null && needleBuriedFindSaveData.logicalStrandIndex == -1 && needleBuriedFindSaveData.lifecycle != 0;
				if (needleBuriedFindSaveData != null && needleBuriedFindSaveData.findId != 0 && NewerVersionSave.IsFutureFind(needleBuriedFindSaveData))
				{
					if (!hashSet.Add(needleBuriedFindSaveData.findId))
					{
						run.buriedFinds.RemoveAt(num);
					}
				}
				else if (needleBuriedFindSaveData == null || needleBuriedFindSaveData.findId == 0 || !hashSet.Add(needleBuriedFindSaveData.findId) || !BuriedFindTypes.IsKnown(needleBuriedFindSaveData.type) || (!flag2 && needleBuriedFindSaveData.logicalStrandIndex < 0) || needleBuriedFindSaveData.logicalStrandIndex >= Math.Max(0, run.totalHayPieces) || (!flag2 && needleBuriedFindSaveData.logicalStrandIndex == run.needleLogicalIndex) || (!flag2 && !hashSet2.Add(needleBuriedFindSaveData.logicalStrandIndex)) || !flag)
				{
					run.buriedFinds.RemoveAt(num);
				}
				else
				{
					needleBuriedFindSaveData.lifecycle = Math.Clamp(needleBuriedFindSaveData.lifecycle, 0, 6);
					needleBuriedFindSaveData.variantStage = Math.Clamp(needleBuriedFindSaveData.variantStage, 0, BombFindItem.HayAirstrikeVariant);
					bool flag3 = needleBuriedFindSaveData.type == 6 || needleBuriedFindSaveData.type == 7;
					needleBuriedFindSaveData.explosiveFuseLit &= flag3 && float.IsFinite(needleBuriedFindSaveData.explosiveFuseRemainingSeconds) && needleBuriedFindSaveData.lifecycle != 4;
					needleBuriedFindSaveData.explosiveFuseRemainingSeconds = (needleBuriedFindSaveData.explosiveFuseLit ? Math.Clamp(needleBuriedFindSaveData.explosiveFuseRemainingSeconds, 0.01f, 5f) : 0f);
					needleBuriedFindSaveData.airstrikeActive &= needleBuriedFindSaveData.type == 13 && needleBuriedFindSaveData.lifecycle != 4;
					needleBuriedFindSaveData.airstrikeElapsed = (float.IsFinite(needleBuriedFindSaveData.airstrikeElapsed) ? Math.Clamp(needleBuriedFindSaveData.airstrikeElapsed, 0f, 80f) : 0f);
					needleBuriedFindSaveData.airstrikeNextBomb = Math.Clamp(needleBuriedFindSaveData.airstrikeNextBomb, 0, AirstrikePolicy.BombCount);
					needleBuriedFindSaveData.airstrikeRadius = (float.IsFinite(needleBuriedFindSaveData.airstrikeRadius) ? Math.Clamp(needleBuriedFindSaveData.airstrikeRadius, 0f, 100f) : 0f);
					needleBuriedFindSaveData.airstrikeHeight = (float.IsFinite(needleBuriedFindSaveData.airstrikeHeight) ? Math.Clamp(needleBuriedFindSaveData.airstrikeHeight, 0f, 200f) : 0f);
					needleBuriedFindSaveData.attachmentSocket = (needleBuriedFindSaveData.attachmentSocket ?? string.Empty).Trim();
					needleBuriedFindSaveData.attachmentTargetPath = (needleBuriedFindSaveData.attachmentTargetPath ?? string.Empty).Trim();
					if (needleBuriedFindSaveData.attachmentSocket.Length > 96)
					{
						needleBuriedFindSaveData.attachmentSocket = needleBuriedFindSaveData.attachmentSocket.Substring(0, 96);
					}
					if (needleBuriedFindSaveData.attachmentTargetPath.Length > 512)
					{
						needleBuriedFindSaveData.attachmentTargetPath = needleBuriedFindSaveData.attachmentTargetPath.Substring(0, 512);
					}
					if (needleBuriedFindSaveData.lifecycle != 0 && RotationMagnitudeSquared(needleBuriedFindSaveData.rotationX, needleBuriedFindSaveData.rotationY, needleBuriedFindSaveData.rotationZ, needleBuriedFindSaveData.rotationW) <= 1E-06f)
					{
						needleBuriedFindSaveData.rotationX = 0f;
						needleBuriedFindSaveData.rotationY = 0f;
						needleBuriedFindSaveData.rotationZ = 0f;
						needleBuriedFindSaveData.rotationW = 1f;
					}
				}
			}
			LootLockerSaveRepair.Normalize(run);
			PaintingSaveRepair.Normalize(run);
			needleRunSaveData = run;
			if (needleRunSaveData.blueprintShelfItems == null)
			{
				needleRunSaveData.blueprintShelfItems = new List<NeedleBlueprintShelfSaveData>();
			}
			run.blueprintShelfItems.RemoveAll((NeedleBlueprintShelfSaveData entry) => entry == null || entry.count <= 0 || entry.tool < 0 || entry.tool >= 255);
			int hiddenLimit;
			int num2 = (hiddenLimit = IdSpace(run));
			BitArray hiddenSeen = HiddenSeenBits(hiddenLimit);
			HashSet<int> hiddenBeyond = null;
			for (int num3 = run.hiddenLogicalStrandIndices.Count - 1; num3 >= 0; num3--)
			{
				int num4 = run.hiddenLogicalStrandIndices[num3];
				if (num4 < 0 || num4 >= hiddenLimit || !MarkHidden(num4))
				{
					run.hiddenLogicalStrandIndices.RemoveAt(num3);
				}
			}
			for (int num5 = 0; num5 < run.buriedFinds.Count; num5++)
			{
				NeedleBuriedFindSaveData needleBuriedFindSaveData2 = run.buriedFinds[num5];
				if (needleBuriedFindSaveData2.logicalStrandIndex >= 0 && needleBuriedFindSaveData2.lifecycle != 0 && MarkHidden(needleBuriedFindSaveData2.logicalStrandIndex))
				{
					run.hiddenLogicalStrandIndices.Add(needleBuriedFindSaveData2.logicalStrandIndex);
				}
			}
			HashSet<string> hashSet3 = new HashSet<string>(StringComparer.Ordinal);
			HashSet<int> hashSet4 = new HashSet<int>();
			if (run.gambleSpinActive && run.gambleSpinSourceLogicalIndex >= 0)
			{
				hashSet4.Add(run.gambleSpinSourceLogicalIndex);
			}
			for (int num6 = run.playerInventories.Count - 1; num6 >= 0; num6--)
			{
				NeedlePlayerInventorySaveData needlePlayerInventorySaveData = run.playerInventories[num6];
				if (needlePlayerInventorySaveData == null)
				{
					run.playerInventories.RemoveAt(num6);
				}
				else
				{
					needlePlayerInventorySaveData.playerId = (needlePlayerInventorySaveData.playerId ?? string.Empty).Trim();
					if (needlePlayerInventorySaveData.playerId.Length > 96)
					{
						needlePlayerInventorySaveData.playerId = needlePlayerInventorySaveData.playerId.Substring(0, 96);
					}
					if (needlePlayerInventorySaveData.playerId.Length == 0 || !hashSet3.Add(needlePlayerInventorySaveData.playerId))
					{
						run.playerInventories.RemoveAt(num6);
					}
					else
					{
						needlePlayerInventorySaveData.slot0 = NormalizeInventoryTool(needlePlayerInventorySaveData.slot0);
						needlePlayerInventorySaveData.slot1 = NormalizeInventoryTool(needlePlayerInventorySaveData.slot1);
						needlePlayerInventorySaveData.slot2 = NormalizeInventoryTool(needlePlayerInventorySaveData.slot2);
						needlePlayerInventorySaveData.slot3 = NormalizeInventoryTool(needlePlayerInventorySaveData.slot3);
						needlePlayerInventorySaveData.slot4 = NormalizeInventoryTool(needlePlayerInventorySaveData.slot4);
						needlePlayerInventorySaveData.slot5 = NormalizeInventoryTool(needlePlayerInventorySaveData.slot5);
						needlePlayerInventorySaveData.slot6 = NormalizeInventoryTool(needlePlayerInventorySaveData.slot6);
						NeedlePlayerInventorySaveData needlePlayerInventorySaveData2 = needlePlayerInventorySaveData;
						if (needlePlayerInventorySaveData2.slot5StoredHay == null)
						{
							needlePlayerInventorySaveData2.slot5StoredHay = new List<int>();
						}
						needlePlayerInventorySaveData2 = needlePlayerInventorySaveData;
						if (needlePlayerInventorySaveData2.slot6StoredHay == null)
						{
							needlePlayerInventorySaveData2.slot6StoredHay = new List<int>();
						}
						NormalizeStoredHayList(needlePlayerInventorySaveData.slot0StoredHay, num2, StoredCapacityForTool(needlePlayerInventorySaveData.slot0), hashSet4, run.competitiveCargoVersion == 1);
						NormalizeStoredHayList(needlePlayerInventorySaveData.slot1StoredHay, num2, StoredCapacityForTool(needlePlayerInventorySaveData.slot1), hashSet4, run.competitiveCargoVersion == 1);
						NormalizeStoredHayList(needlePlayerInventorySaveData.slot2StoredHay, num2, StoredCapacityForTool(needlePlayerInventorySaveData.slot2), hashSet4, run.competitiveCargoVersion == 1);
						NormalizeStoredHayList(needlePlayerInventorySaveData.slot3StoredHay, num2, StoredCapacityForTool(needlePlayerInventorySaveData.slot3), hashSet4, run.competitiveCargoVersion == 1);
						NormalizeStoredHayList(needlePlayerInventorySaveData.slot4StoredHay, num2, StoredCapacityForTool(needlePlayerInventorySaveData.slot4), hashSet4, run.competitiveCargoVersion == 1);
						NormalizeStoredHayList(needlePlayerInventorySaveData.slot5StoredHay, num2, StoredCapacityForTool(needlePlayerInventorySaveData.slot5), hashSet4, run.competitiveCargoVersion == 1);
						NormalizeStoredHayList(needlePlayerInventorySaveData.slot6StoredHay, num2, StoredCapacityForTool(needlePlayerInventorySaveData.slot6), hashSet4, run.competitiveCargoVersion == 1);
						needlePlayerInventorySaveData.slot0BatteryCharge = (needlePlayerInventorySaveData.batteryStateInitialized ? NormalizeBatteryCharge(needlePlayerInventorySaveData.slot0, needlePlayerInventorySaveData.slot0BatteryCharge) : InitialBatteryCharge(needlePlayerInventorySaveData.slot0));
						needlePlayerInventorySaveData.slot1BatteryCharge = (needlePlayerInventorySaveData.batteryStateInitialized ? NormalizeBatteryCharge(needlePlayerInventorySaveData.slot1, needlePlayerInventorySaveData.slot1BatteryCharge) : InitialBatteryCharge(needlePlayerInventorySaveData.slot1));
						needlePlayerInventorySaveData.slot2BatteryCharge = (needlePlayerInventorySaveData.batteryStateInitialized ? NormalizeBatteryCharge(needlePlayerInventorySaveData.slot2, needlePlayerInventorySaveData.slot2BatteryCharge) : InitialBatteryCharge(needlePlayerInventorySaveData.slot2));
						needlePlayerInventorySaveData.slot3BatteryCharge = (needlePlayerInventorySaveData.batteryStateInitialized ? NormalizeBatteryCharge(needlePlayerInventorySaveData.slot3, needlePlayerInventorySaveData.slot3BatteryCharge) : InitialBatteryCharge(needlePlayerInventorySaveData.slot3));
						needlePlayerInventorySaveData.slot4BatteryCharge = (needlePlayerInventorySaveData.batteryStateInitialized ? NormalizeBatteryCharge(needlePlayerInventorySaveData.slot4, needlePlayerInventorySaveData.slot4BatteryCharge) : InitialBatteryCharge(needlePlayerInventorySaveData.slot4));
						needlePlayerInventorySaveData.slot5BatteryCharge = NormalizeBatteryCharge(needlePlayerInventorySaveData.slot5, needlePlayerInventorySaveData.slot5BatteryCharge);
						needlePlayerInventorySaveData.slot6BatteryCharge = NormalizeBatteryCharge(needlePlayerInventorySaveData.slot6, needlePlayerInventorySaveData.slot6BatteryCharge);
						needlePlayerInventorySaveData.batteryStateInitialized = true;
						if (needlePlayerInventorySaveData.slot6 != 255)
						{
							run.hotbarUpgradeLevel = Math.Max(4, run.hotbarUpgradeLevel);
						}
						else if (needlePlayerInventorySaveData.slot5 != 255)
						{
							run.hotbarUpgradeLevel = Math.Max(3, run.hotbarUpgradeLevel);
						}
						else if (needlePlayerInventorySaveData.slot4 != 255)
						{
							run.hotbarUpgradeLevel = Math.Max(2, run.hotbarUpgradeLevel);
						}
						else if (needlePlayerInventorySaveData.slot3 != 255)
						{
							run.hotbarUpgradeLevel = Math.Max(1, run.hotbarUpgradeLevel);
						}
						needlePlayerInventorySaveData.activeSlotMask = 0;
						needlePlayerInventorySaveData.selectedSlot = 255;
					}
				}
			}
			HashSet<uint> hashSet5 = new HashSet<uint>();
			for (int num7 = run.toolDrops.Count - 1; num7 >= 0; num7--)
			{
				NeedleToolDropSaveData needleToolDropSaveData = run.toolDrops[num7];
				bool flag4 = needleToolDropSaveData != null && IsFinite(needleToolDropSaveData.rotationX) && IsFinite(needleToolDropSaveData.rotationY) && IsFinite(needleToolDropSaveData.rotationZ) && IsFinite(needleToolDropSaveData.rotationW) && RotationMagnitudeSquared(needleToolDropSaveData.rotationX, needleToolDropSaveData.rotationY, needleToolDropSaveData.rotationZ, needleToolDropSaveData.rotationW) > 1E-06f;
				if (needleToolDropSaveData == null || needleToolDropSaveData.dropId == 0 || !hashSet5.Add(needleToolDropSaveData.dropId) || NormalizeInventoryTool(needleToolDropSaveData.tool) == 255 || !IsFinite(needleToolDropSaveData.positionX) || !IsFinite(needleToolDropSaveData.positionY) || !IsFinite(needleToolDropSaveData.positionZ) || !flag4)
				{
					run.toolDrops.RemoveAt(num7);
				}
				else
				{
					needleToolDropSaveData.tool = NormalizeInventoryTool(needleToolDropSaveData.tool);
					NormalizeStoredHayList(needleToolDropSaveData.storedHay, num2, StoredCapacityForTool(needleToolDropSaveData.tool), hashSet4, run.competitiveCargoVersion == 1);
					if (!needleToolDropSaveData.batteryStateInitialized)
					{
						needleToolDropSaveData.batteryCharge = InitialBatteryCharge(needleToolDropSaveData.tool);
						needleToolDropSaveData.batteryStateInitialized = true;
					}
					else
					{
						needleToolDropSaveData.batteryCharge = NormalizeBatteryCharge(needleToolDropSaveData.tool, needleToolDropSaveData.batteryCharge);
					}
				}
			}
			for (int num8 = run.promotedHay.Count - 1; num8 >= 0; num8--)
			{
				NeedlePromotedHaySaveData needlePromotedHaySaveData = run.promotedHay[num8];
				bool flag5 = needlePromotedHaySaveData != null && IsFinite(needlePromotedHaySaveData.rotationX) && IsFinite(needlePromotedHaySaveData.rotationY) && IsFinite(needlePromotedHaySaveData.rotationZ) && IsFinite(needlePromotedHaySaveData.rotationW) && RotationMagnitudeSquared(needlePromotedHaySaveData.rotationX, needlePromotedHaySaveData.rotationY, needlePromotedHaySaveData.rotationZ, needlePromotedHaySaveData.rotationW) > 1E-06f;
				if (needlePromotedHaySaveData == null || needlePromotedHaySaveData.logicalStrandIndex < 0 || !CompetitiveRules.ValidCargo(needlePromotedHaySaveData.logicalStrandIndex, num2, run.competitiveCargoVersion == 1) || !hashSet4.Add(needlePromotedHaySaveData.logicalStrandIndex) || !IsFinite(needlePromotedHaySaveData.positionX) || !IsFinite(needlePromotedHaySaveData.positionY) || !IsFinite(needlePromotedHaySaveData.positionZ) || !flag5)
				{
					run.promotedHay.RemoveAt(num8);
				}
				else
				{
					NeedlePromotedHaySaveData needlePromotedHaySaveData2 = needlePromotedHaySaveData;
					if (needlePromotedHaySaveData2.bundledLogicalStrandIndices == null)
					{
						needlePromotedHaySaveData2.bundledLogicalStrandIndices = new List<int>();
					}
					needlePromotedHaySaveData.toolCubeEdge = ((float.IsFinite(needlePromotedHaySaveData.toolCubeEdge) && needlePromotedHaySaveData.toolCubeEdge > 0f) ? Math.Clamp(needlePromotedHaySaveData.toolCubeEdge, 0.2f, 0.7f) : 0f);
					if (!IsFinite(needlePromotedHaySaveData.vacuumOutputX) || !IsFinite(needlePromotedHaySaveData.vacuumOutputY) || !IsFinite(needlePromotedHaySaveData.vacuumOutputZ))
					{
						needlePromotedHaySaveData.vacuumGroundOutput = false;
						needlePromotedHaySaveData.vacuumOutputX = (needlePromotedHaySaveData.vacuumOutputY = (needlePromotedHaySaveData.vacuumOutputZ = 0f));
					}
					needlePromotedHaySaveData.rendererCompensationMode = Math.Clamp(needlePromotedHaySaveData.rendererCompensationMode, -1, 1);
					HashSet<int> hashSet6 = new HashSet<int> { needlePromotedHaySaveData.logicalStrandIndex };
					for (int num9 = needlePromotedHaySaveData.bundledLogicalStrandIndices.Count - 1; num9 >= 0; num9--)
					{
						int num10 = needlePromotedHaySaveData.bundledLogicalStrandIndices[num9];
						if (!CompetitiveRules.ValidCargo(num10, num2, run.competitiveCargoVersion == 1) || !hashSet6.Add(num10) || !hashSet4.Add(num10))
						{
							needlePromotedHaySaveData.bundledLogicalStrandIndices.RemoveAt(num9);
						}
					}
					if (needlePromotedHaySaveData.bundledLogicalStrandIndices.Count > 0 && !needlePromotedHaySaveData.bundledLogicalStrandIndices.Contains(needlePromotedHaySaveData.logicalStrandIndex))
					{
						needlePromotedHaySaveData.bundledLogicalStrandIndices.Insert(0, needlePromotedHaySaveData.logicalStrandIndex);
					}
				}
			}
			run.logicalIdSpace = ((num2 > run.totalHayPieces) ? num2 : 0);
			needleRunSaveData = run;
			if (needleRunSaveData.endlessReserveIds == null)
			{
				needleRunSaveData.endlessReserveIds = new List<int>();
			}
			HashSet<int> hashSet7 = new HashSet<int>();
			for (int num11 = run.endlessReserveIds.Count - 1; num11 >= 0; num11--)
			{
				int num12 = run.endlessReserveIds[num11];
				if (num12 < run.totalHayPieces || num12 >= num2 || !hashSet7.Add(num12) || hashSet4.Contains(num12) || (num12 < hiddenLimit && hiddenSeen[num12]))
				{
					run.endlessReserveIds.RemoveAt(num11);
				}
			}
			bool MarkHidden(int logical)
			{
				if (logical < hiddenLimit)
				{
					if (hiddenSeen[logical])
					{
						return false;
					}
					hiddenSeen[logical] = true;
					return true;
				}
				return (hiddenBeyond ?? (hiddenBeyond = new HashSet<int>())).Add(logical);
			}
		}

		internal static int IdSpace(NeedleRunSaveData run)
		{
			if (run == null)
			{
				return 0;
			}
			long num = Math.Max(0, run.totalHayPieces);
			return (int)Math.Clamp(Math.Max(num, run.logicalIdSpace), 0L, Math.Min(2147483646L, num * 4));
		}

		internal static bool IsFutureTool(int value)
		{
			if (value >= 0 && value < 255)
			{
				return !Enum.IsDefined(typeof(HayTool), (byte)value);
			}
			return false;
		}

		private static int NormalizeInventoryTool(int value)
		{
			if (IsFutureTool(value))
			{
				return value;
			}
			HayTool hayTool = (HayTool)value;
			if (hayTool == HayTool.Hands || !HaystackBalance.IsValidTool(hayTool))
			{
				return 255;
			}
			return value;
		}

		private static void NormalizeStoredHayList(List<int> stored, int totalHayPieces, int maximum, HashSet<int> ownedHay = null, bool competitive = false)
		{
			if (stored == null)
			{
				return;
			}
			if (stored.Count > maximum)
			{
				stored.RemoveRange(maximum, stored.Count - maximum);
			}
			HashSet<int> hashSet = new HashSet<int>();
			for (int num = stored.Count - 1; num >= 0; num--)
			{
				int num2 = stored[num];
				if (!CompetitiveRules.ValidCargo(num2, totalHayPieces, competitive) || !hashSet.Add(num2) || (ownedHay != null && !ownedHay.Add(num2)))
				{
					stored.RemoveAt(num);
				}
			}
		}

		private static int NormalizeBatteryCharge(int tool, int charge)
		{
			if (IsFutureTool(tool))
			{
				return charge;
			}
			return tool switch
			{
				50 => Math.Clamp(charge, 0, 300), 
				4 => Math.Clamp(charge, 0, 10000), 
				12 => Math.Clamp(charge, 0, 5), 
				_ => 0, 
			};
		}

		private static int InitialBatteryCharge(int tool)
		{
			return tool switch
			{
				4 => 10000, 
				12 => 1, 
				_ => 0, 
			};
		}

		private static int StoredCapacityForTool(int tool)
		{
			switch (tool)
			{
			case 11:
				return 1;
			case 2:
				return 60;
			case 1:
			case 3:
			case 5:
			case 6:
			case 7:
				return 65535;
			case 27:
			case 28:
			case 32:
			case 33:
			case 34:
			case 35:
			case 38:
			case 40:
			case 42:
			case 55:
			case 56:
			case 58:
			case 59:
			case 65:
			case 69:
			case 70:
			case 82:
				return int.MaxValue;
			case 72:
				return int.MaxValue;
			default:
				return IsFutureTool(tool) ? int.MaxValue : 0;
			}
		}

		private static float RotationMagnitudeSquared(float x, float y, float z, float w)
		{
			return x * x + y * y + z * z + w * w;
		}

		private static bool IsFinite(float value)
		{
			if (!float.IsNaN(value))
			{
				return !float.IsInfinity(value);
			}
			return false;
		}

		private static bool IsFinitePositive(float value)
		{
			if (IsFinite(value))
			{
				return value > 0f;
			}
			return false;
		}

		private static void NormalizePurchasedStock(List<CampaignPurchasedStockSaveData> stock)
		{
			Dictionary<string, int> dictionary = new Dictionary<string, int>(StringComparer.Ordinal);
			for (int i = 0; i < stock.Count; i++)
			{
				CampaignPurchasedStockSaveData campaignPurchasedStockSaveData = stock[i];
				string text = campaignPurchasedStockSaveData?.stockId?.Trim() ?? string.Empty;
				int num = Math.Max(0, campaignPurchasedStockSaveData?.count ?? 0);
				if (text.Length != 0 && num != 0)
				{
					if (text.Length > 128)
					{
						text = text.Substring(0, 128);
					}
					dictionary.TryGetValue(text, out var value);
					dictionary[text] = ((value > int.MaxValue - num) ? int.MaxValue : (value + num));
				}
			}
			stock.Clear();
			foreach (KeyValuePair<string, int> item in dictionary)
			{
				stock.Add(new CampaignPurchasedStockSaveData
				{
					stockId = item.Key,
					count = item.Value
				});
			}
		}

		private static string NormalizeUtcTimestamp(string value)
		{
			if (string.IsNullOrWhiteSpace(value) || !DateTimeOffset.TryParse(value.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var result))
			{
				return string.Empty;
			}
			return result.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
		}

		private static void NormalizeRewardKeys(List<string> keys)
		{
			HashSet<string> hashSet = new HashSet<string>(StringComparer.Ordinal);
			for (int i = 0; i < keys.Count; i++)
			{
				string text = keys[i]?.Trim() ?? string.Empty;
				if (text.Length != 0)
				{
					if (text.Length > 192)
					{
						text = text.Substring(0, 192);
					}
					hashSet.Add(text);
				}
			}
			keys.Clear();
			keys.AddRange(hashSet);
		}
	}
}
