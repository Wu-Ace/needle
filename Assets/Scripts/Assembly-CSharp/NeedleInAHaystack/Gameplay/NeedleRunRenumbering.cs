using System;
using System.Collections.Generic;

namespace NeedleInAHaystack.Gameplay
{
	public static class NeedleRunRenumbering
	{
		public sealed class Result
		{
			public readonly Dictionary<int, int> Moved = new Dictionary<int, int>();

			public int Outstanding;
		}

		public static HashSet<int> OutsideIds(NeedleRunSaveData run)
		{
			HashSet<int> ids = new HashSet<int>();
			foreach (NeedlePlayerInventorySaveData item in run.playerInventories ?? new List<NeedlePlayerInventorySaveData>())
			{
				if (item != null)
				{
					Add(item.slot0StoredHay);
					Add(item.slot1StoredHay);
					Add(item.slot2StoredHay);
					Add(item.slot3StoredHay);
					Add(item.slot4StoredHay);
					Add(item.slot5StoredHay);
					Add(item.slot6StoredHay);
				}
			}
			foreach (NeedleToolDropSaveData item2 in run.toolDrops ?? new List<NeedleToolDropSaveData>())
			{
				if (item2 != null)
				{
					Add(item2.storedHay);
				}
			}
			foreach (NeedlePromotedHaySaveData item3 in run.promotedHay ?? new List<NeedlePromotedHaySaveData>())
			{
				if (item3 != null)
				{
					One(item3.logicalStrandIndex);
					Add(item3.bundledLogicalStrandIndices);
				}
			}
			foreach (NeedleBuriedFindSaveData item4 in run.buriedFinds ?? new List<NeedleBuriedFindSaveData>())
			{
				if (item4 != null && item4.lifecycle != 0 && item4.lifecycle != 4)
				{
					One(item4.logicalStrandIndex);
				}
			}
			Add(run.packagedHayIds);
			Add(run.compostedHayIds);
			Add(run.compactedHayIds);
			Add(run.compactionLegacyHayIds);
			Add(run.pasteHayIds);
			Add(run.heavyHayIds);
			foreach (CompactionPressHistory item5 in run.compactionPressHistory ?? new List<CompactionPressHistory>())
			{
				if (item5 != null)
				{
					Add(item5.hayIds);
				}
			}
			Add(run.freePlayRetiredNeedles);
			Add(run.leaderboardNeedlesFound);
			Add(run.campaignExtraNeedles);
			foreach (NeedleCollectionEntry item6 in run.needleCollection ?? new List<NeedleCollectionEntry>())
			{
				One(item6.logicalIndex);
			}
			One(run.needleLogicalIndex);
			if (run.gambleSpinActive)
			{
				One(run.gambleSpinSourceLogicalIndex);
			}
			return ids;
			void Add(IEnumerable<int> values)
			{
				if (values != null)
				{
					foreach (int value in values)
					{
						if (value >= 0)
						{
							ids.Add(value);
						}
					}
				}
			}
			void One(int id)
			{
				if (id >= 0)
				{
					ids.Add(id);
				}
			}
		}

		public static Result Renumber(NeedleRunSaveData run, int newTotal, int cellCount)
		{
			if (run == null)
			{
				throw new ArgumentNullException("run");
			}
			if (newTotal <= 0 || cellCount <= 0)
			{
				throw new InvalidOperationException("The new haystack has no hay.");
			}
			Result result = new Result();
			HashSet<int> hashSet = OutsideIds(run);
			result.Outstanding = hashSet.Count;
			if (hashSet.Count > newTotal)
			{
				throw new InvalidOperationException("The new haystack is too small for the hay outside it.");
			}
			HashSet<int> hashSet2 = new HashSet<int>();
			foreach (int item in hashSet)
			{
				if (item < newTotal)
				{
					hashSet2.Add(item);
				}
			}
			int[] array = run.rarePieceLogicalIndices ?? Array.Empty<int>();
			foreach (int num in array)
			{
				if (num >= 0 && num < newTotal)
				{
					hashSet2.Add(num);
				}
			}
			List<int> list = new List<int>();
			foreach (int item2 in hashSet)
			{
				if (item2 >= newTotal)
				{
					list.Add(item2);
				}
			}
			list.Sort();
			Dictionary<int, int> dictionary = new Dictionary<int, int>();
			int num2 = 0;
			foreach (int item3 in list)
			{
				int num3 = item3 % cellCount;
				int num4 = -1;
				for (int j = 0; j < 2; j++)
				{
					if (num4 >= 0)
					{
						break;
					}
					int num5 = 0;
					while (num4 < 0 && num5++ < cellCount)
					{
						int num6 = ((j == 0) ? num3 : num2);
						if (num6 < newTotal)
						{
							if (!dictionary.TryGetValue(num6, out var value))
							{
								value = TopOrdinal(num6);
							}
							while (value >= 0 && hashSet2.Contains(value * cellCount + num6))
							{
								value--;
							}
							dictionary[num6] = value;
							if (value >= 0)
							{
								num4 = value * cellCount + num6;
								break;
							}
						}
						if (j == 0)
						{
							break;
						}
						num2 = (num2 + 1) % cellCount;
					}
				}
				if (num4 < 0)
				{
					throw new InvalidOperationException("No free hay number in the new haystack.");
				}
				hashSet2.Add(num4);
				dictionary[num4 % cellCount] = num4 / cellCount - 1;
				result.Moved[item3] = num4;
			}
			if (result.Moved.Count > 0)
			{
				Apply(run, result.Moved);
			}
			return result;
			int TopOrdinal(int column)
			{
				return (newTotal - 1 - column) / cellCount;
			}
		}

		private static void Apply(NeedleRunSaveData run, Dictionary<int, int> moved)
		{
			foreach (NeedlePlayerInventorySaveData item in run.playerInventories ?? new List<NeedlePlayerInventorySaveData>())
			{
				if (item != null)
				{
					MapList(item.slot0StoredHay);
					MapList(item.slot1StoredHay);
					MapList(item.slot2StoredHay);
					MapList(item.slot3StoredHay);
					MapList(item.slot4StoredHay);
					MapList(item.slot5StoredHay);
					MapList(item.slot6StoredHay);
				}
			}
			foreach (NeedleToolDropSaveData item2 in run.toolDrops ?? new List<NeedleToolDropSaveData>())
			{
				if (item2 != null)
				{
					MapList(item2.storedHay);
				}
			}
			foreach (NeedlePromotedHaySaveData item3 in run.promotedHay ?? new List<NeedlePromotedHaySaveData>())
			{
				if (item3 != null)
				{
					item3.logicalStrandIndex = Map(item3.logicalStrandIndex);
					MapList(item3.bundledLogicalStrandIndices);
				}
			}
			foreach (NeedleBuriedFindSaveData item4 in run.buriedFinds ?? new List<NeedleBuriedFindSaveData>())
			{
				if (item4 != null && item4.lifecycle != 0 && item4.lifecycle != 4)
				{
					item4.logicalStrandIndex = Map(item4.logicalStrandIndex);
				}
			}
			MapList(run.packagedHayIds);
			MapList(run.compostedHayIds);
			MapList(run.compactedHayIds);
			MapList(run.compactionLegacyHayIds);
			MapList(run.pasteHayIds);
			MapList(run.heavyHayIds);
			foreach (CompactionPressHistory item5 in run.compactionPressHistory ?? new List<CompactionPressHistory>())
			{
				if (item5 != null)
				{
					MapList(item5.hayIds);
				}
			}
			MapList(run.freePlayRetiredNeedles);
			MapList(run.leaderboardNeedlesFound);
			MapList(run.campaignExtraNeedles);
			if (run.needleCollection != null)
			{
				for (int i = 0; i < run.needleCollection.Count; i++)
				{
					NeedleCollectionEntry value = run.needleCollection[i];
					value.logicalIndex = Map(value.logicalIndex);
					run.needleCollection[i] = value;
				}
			}
			run.needleLogicalIndex = Map(run.needleLogicalIndex);
			if (run.gambleSpinActive)
			{
				run.gambleSpinSourceLogicalIndex = Map(run.gambleSpinSourceLogicalIndex);
			}
			if (run.rarePieceLogicalIndices != null)
			{
				for (int j = 0; j < run.rarePieceLogicalIndices.Length; j++)
				{
					run.rarePieceLogicalIndices[j] = Map(run.rarePieceLogicalIndices[j]);
				}
			}
			int Map(int id)
			{
				if (id < 0 || !moved.TryGetValue(id, out var value2))
				{
					return id;
				}
				return value2;
			}
			void MapList(List<int> list)
			{
				if (list != null)
				{
					for (int k = 0; k < list.Count; k++)
					{
						list[k] = Map(list[k]);
					}
				}
			}
		}
	}
}
