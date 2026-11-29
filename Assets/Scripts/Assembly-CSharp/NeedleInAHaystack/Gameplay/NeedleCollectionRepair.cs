using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class NeedleCollectionRepair
	{
		public struct Summary
		{
			public int OutsidePile;

			public int UnknownGeneration;

			public int Duplicates;

			public int DepositsMoved;

			public int PackedRarity;

			public int Total => OutsidePile + UnknownGeneration + Duplicates + PackedRarity;

			public override string ToString()
			{
				return $"outside pile {OutsidePile}, unknown generation {UnknownGeneration}, duplicates {Duplicates}, packed rarity {PackedRarity}, " + $"deposits kept in totals {DepositsMoved}";
			}
		}

		private const byte HighestRarity = 3;

		public static bool NeedsRepair(NeedleRunSaveData run)
		{
			if (run == null)
			{
				return false;
			}
			if (HasInvalidTotals(run))
			{
				return true;
			}
			if (run.needleCollection == null || run.needleCollection.Count == 0 || HasNewerMetadata(run))
			{
				return false;
			}
			int num = Mathf.Max(0, run.freePlayResetCount);
			HashSet<int> hashSet = new HashSet<int>();
			foreach (NeedleCollectionEntry item in run.needleCollection)
			{
				if (item.logicalIndex < 0 || item.logicalIndex >= run.totalHayPieces || item.rarity > 3 || item.generation < -1 || item.generation > num || !hashSet.Add(item.logicalIndex))
				{
					return true;
				}
			}
			return false;
		}

		public static Summary Repair(NeedleRunSaveData run)
		{
			Summary summary = default;
			if (!NeedsRepair(run))
			{
				return summary;
			}
			RepairTotals(run);
			if (run.needleCollection == null || run.needleCollection.Count == 0 || HasNewerMetadata(run))
			{
				return summary;
			}
			int num = Mathf.Max(0, run.freePlayResetCount);
			List<NeedleCollectionEntry> list = new List<NeedleCollectionEntry>(run.needleCollection.Count);
			Dictionary<int, int> dictionary = new Dictionary<int, int>();
			foreach (NeedleCollectionEntry item in run.needleCollection)
			{
				NeedleCollectionEntry current = item;
				if (current.rarity > 3)
				{
					summary.PackedRarity++;
					current.rarity = NeedleTypeCatalog.Rarity(current.rarity);
				}
				if (current.logicalIndex < 0 || current.logicalIndex >= run.totalHayPieces)
				{
					summary.OutsidePile++;
					if (current.deposited)
					{
						AddDepositedTotal(run, current.Type, ref summary);
					}
					continue;
				}
				if (current.generation < -1 || current.generation > num)
				{
					summary.UnknownGeneration++;
					if (!current.deposited)
					{
						continue;
					}
					current.generation = Mathf.Clamp(current.generation, -1, num);
				}
				if (dictionary.TryGetValue(current.logicalIndex, out var value))
				{
					summary.Duplicates++;
					NeedleCollectionEntry needleCollectionEntry = list[value];
					if (current.deposited && !needleCollectionEntry.deposited)
					{
						needleCollectionEntry.deposited = true;
						needleCollectionEntry = needleCollectionEntry.WithType(current.Type);
						needleCollectionEntry.rarity = current.rarity;
						list[value] = needleCollectionEntry;
					}
					else if (current.deposited)
					{
						AddDepositedTotal(run, current.Type, ref summary);
					}
				}
				else
				{
					dictionary.Add(current.logicalIndex, list.Count);
					list.Add(current);
				}
			}
			run.needleCollection = list;
			return summary;
		}

		internal static bool HasInvalidTotals(NeedleRunSaveData run)
		{
			if (run.legacyNeedlesDeposited < 0)
			{
				return true;
			}
			int[] additionalNeedlesDepositedByRarity = run.additionalNeedlesDepositedByRarity;
			if (additionalNeedlesDepositedByRarity != null)
			{
				if (additionalNeedlesDepositedByRarity.Length != 0 && additionalNeedlesDepositedByRarity.Length != 4)
				{
					return true;
				}
				int[] array = additionalNeedlesDepositedByRarity;
				for (int i = 0; i < array.Length; i++)
				{
					if (array[i] < 0)
					{
						return true;
					}
				}
			}
			int[] additionalNeedlesDepositedByType = run.additionalNeedlesDepositedByType;
			if (additionalNeedlesDepositedByType != null && additionalNeedlesDepositedByType.Length <= 47)
			{
				int[] array = additionalNeedlesDepositedByType;
				for (int i = 0; i < array.Length; i++)
				{
					if (array[i] < 0)
					{
						return true;
					}
				}
			}
			int[] expandedNeedlesDepositedByType = run.expandedNeedlesDepositedByType;
			if (expandedNeedlesDepositedByType != null && expandedNeedlesDepositedByType.Length <= NeedleCollectionPolicy.ExpandedTypeCount)
			{
				int[] array = expandedNeedlesDepositedByType;
				for (int i = 0; i < array.Length; i++)
				{
					if (array[i] < 0)
					{
						return true;
					}
				}
			}
			return false;
		}

		private static void RepairTotals(NeedleRunSaveData run)
		{
			run.legacyNeedlesDeposited = Mathf.Max(0, run.legacyNeedlesDeposited);
			int[] additionalNeedlesDepositedByRarity = run.additionalNeedlesDepositedByRarity;
			if (additionalNeedlesDepositedByRarity != null && additionalNeedlesDepositedByRarity.Length != 0)
			{
				int[] array = new int[4];
				for (int i = 0; i < 4 && i < additionalNeedlesDepositedByRarity.Length; i++)
				{
					array[i] = Mathf.Max(0, additionalNeedlesDepositedByRarity[i]);
				}
				run.additionalNeedlesDepositedByRarity = array;
			}
			int[] additionalNeedlesDepositedByType = run.additionalNeedlesDepositedByType;
			if (additionalNeedlesDepositedByType != null && additionalNeedlesDepositedByType.Length <= 47)
			{
				for (int j = 0; j < additionalNeedlesDepositedByType.Length; j++)
				{
					additionalNeedlesDepositedByType[j] = Mathf.Max(0, additionalNeedlesDepositedByType[j]);
				}
			}
			int[] expandedNeedlesDepositedByType = run.expandedNeedlesDepositedByType;
			if (expandedNeedlesDepositedByType != null && expandedNeedlesDepositedByType.Length <= NeedleCollectionPolicy.ExpandedTypeCount)
			{
				for (int k = 0; k < expandedNeedlesDepositedByType.Length; k++)
				{
					expandedNeedlesDepositedByType[k] = Mathf.Max(0, expandedNeedlesDepositedByType[k]);
				}
			}
		}

		private static bool HasNewerMetadata(NeedleRunSaveData run)
		{
			foreach (NeedleCollectionEntry item in run.needleCollection)
			{
				if (item.needleType >= NeedleTypeCatalog.Count || item.expandedNeedleType >= NeedleTypeCatalog.Count)
				{
					return true;
				}
			}
			return false;
		}

		private static void AddDepositedTotal(NeedleRunSaveData run, byte needleType, ref Summary summary)
		{
			if (NeedleCollectionPolicy.AddAdditionalDeposit(run, needleType))
			{
				summary.DepositsMoved++;
			}
		}
	}
}
