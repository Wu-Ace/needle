using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class NeedleFreePlayPolicy
	{
		public static bool Enabled => true;

		public static int ResolveSavedHaystackSize(CampaignSaveData slot)
		{
			int num = NeedleHaystackPlayerScale.NormalizeSaved(slot?.needleTargetPlayerCount ?? 0);
			NeedleRunSaveData saved = slot?.needleRun;
			if (saved == null || !saved.initialized || saved.schemaVersion != 10 || slot.competitiveMode ||
			    slot.impossibleMode || slot.searchPileMode != 0 || NewerVersionSave.CannotOpen(slot))
			{
				return num;
			}
			NeedleRunDifficulty difficulty = NeedleRunDifficultyCatalog.Normalize(slot.needleDifficulty);
			if (Matches(num))
			{
				return num;
			}
			int num2 = 0;
			for (int num3 = 1; num3 <= 8; num3++)
			{
				if (NeedleHaystackPlayerScale.NormalizeSelectableSize(num3) == num3 && Matches(num3))
				{
					if (num2 != 0)
					{
						return num;
					}
					num2 = num3;
				}
			}
			if (num2 != 0)
			{
				return num2;
			}
			return num;
			bool Matches(int size)
			{
				byte version = SearchPileModes.ResolvePlayerScaleVersion(SearchPileMode.NeedleInHay, difficulty, size, saved);
				NeedleDifficultyProfile needleDifficultyProfile = SearchPileModes.ScaledProfile(SearchPileMode.NeedleInHay, difficulty, size, version);
				if (saved.totalHayPieces == needleDifficultyProfile.HayPieces && Mathf.Approximately(saved.radius, needleDifficultyProfile.Radius))
				{
					return Mathf.Approximately(saved.height, needleDifficultyProfile.Height);
				}
				return false;
			}
		}

		public static bool CanContinue(CampaignSaveData slot)
		{
			if (Enabled && slot != null && slot.occupied && !slot.impossibleMode && !slot.competitiveMode && slot.completed && (slot.searchPileMode == 0 || NeedleStackRules.IsNeedleStackSlot(slot.searchPileMode, slot.physicsHaystack)))
			{
				return slot.needleRun?.initialized ?? false;
			}
			return false;
		}

		public static void PreserveFirstClear(CampaignSaveData slot, double seconds)
		{
			if (slot != null && !slot.hasFirstClearRecord)
			{
				slot.hasFirstClearRecord = true;
				slot.firstClearSeconds = (double.IsFinite(seconds) ? Math.Max(0.0, seconds) : 0.0);
				slot.firstClearRunSeed = slot.runSeed;
			}
		}

		public static void PreserveAfterRecovery(CampaignSaveData previous, CampaignSaveData recovered)
		{
			if (previous == null || recovered == null)
			{
				return;
			}
			if (!previous.completed && !previous.startsInFreePlay)
			{
				NeedleRunSaveData needleRun = previous.needleRun;
				if (needleRun == null || !needleRun.freePlay)
				{
					return;
				}
			}
			recovered.startsInFreePlay = previous.startsInFreePlay;
			recovered.completed = previous.completed;
			recovered.hasFirstClearRecord = previous.hasFirstClearRecord;
			recovered.firstClearSeconds = previous.firstClearSeconds;
			recovered.firstClearRunSeed = previous.firstClearRunSeed;
			recovered.needleRun.freePlay = true;
			recovered.needleRun.freePlayResetCount = previous.needleRun?.freePlayResetCount ?? 0;
			recovered.needleRun.freePlayNeedleCollected = previous.needleRun?.freePlayNeedleCollected ?? true;
			recovered.needleRun.freePlayRetiredNeedles = new List<int>(previous.needleRun?.freePlayRetiredNeedles ?? new List<int>());
			recovered.needleRun.needleCollectionInitialized = previous.needleRun?.needleCollectionInitialized ?? false;
			recovered.needleRun.legacyNeedlesDeposited = previous.needleRun?.legacyNeedlesDeposited ?? 0;
			NeedleRunSaveData needleRun2 = recovered.needleRun;
			int[] array = previous.needleRun?.additionalNeedlesDepositedByRarity;
			needleRun2.additionalNeedlesDepositedByRarity = ((array != null) ? ((int[])array.Clone()) : null);
			NeedleRunSaveData needleRun3 = recovered.needleRun;
			int[] array2 = previous.needleRun?.additionalNeedlesDepositedByType;
			needleRun3.additionalNeedlesDepositedByType = ((array2 != null) ? ((int[])array2.Clone()) : null);
			NeedleRunSaveData needleRun4 = recovered.needleRun;
			int[] array3 = previous.needleRun?.expandedNeedlesDepositedByType;
			needleRun4.expandedNeedlesDepositedByType = ((array3 != null) ? ((int[])array3.Clone()) : null);
			recovered.needleRun.needleCollection = new List<NeedleCollectionEntry>(previous.needleRun?.needleCollection ?? new List<NeedleCollectionEntry>());
		}
	}
}
