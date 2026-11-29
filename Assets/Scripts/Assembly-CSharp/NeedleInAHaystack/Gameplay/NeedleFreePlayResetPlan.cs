using System;
using System.Collections.Generic;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class NeedleFreePlayResetPlan
	{
		public NeedleRunSaveData Snapshot;

		public ushort[] Cells;

		public ushort[] Cutoffs;

		public ushort[] Occupancy;

		public readonly HashSet<int> Reserved = new HashSet<int>();

		public readonly HashSet<uint> ReburiedInNewPile = new HashSet<uint>();

		public readonly HashSet<uint> ReleasedFromOldPile = new HashSet<uint>();

		public static HashSet<int> OutstandingIds(NeedleRunSaveData source)
		{
			HashSet<int> ids = new HashSet<int>();
			foreach (NeedlePlayerInventorySaveData playerInventory in source.playerInventories)
			{
				if (playerInventory != null)
				{
					Add(playerInventory.slot0StoredHay);
					Add(playerInventory.slot1StoredHay);
					Add(playerInventory.slot2StoredHay);
					Add(playerInventory.slot3StoredHay);
					Add(playerInventory.slot4StoredHay);
					Add(playerInventory.slot5StoredHay);
					Add(playerInventory.slot6StoredHay);
				}
			}
			foreach (NeedleToolDropSaveData toolDrop in source.toolDrops)
			{
				if (toolDrop != null)
				{
					Add(toolDrop.storedHay);
				}
			}
			foreach (NeedlePromotedHaySaveData item in source.promotedHay)
			{
				if (item != null)
				{
					Add(new int[1] { item.logicalStrandIndex });
					Add(item.bundledLogicalStrandIndices);
				}
			}
			foreach (NeedleBuriedFindSaveData buriedFind in source.buriedFinds)
			{
				if (KeepFind(buriedFind) && !ReburiesInNewPile(buriedFind))
				{
					Add(new int[1] { buriedFind.logicalStrandIndex });
				}
			}
			Add(source.freePlayRetiredNeedles);
			if (source.needleCollection != null)
			{
				foreach (NeedleCollectionEntry item2 in source.needleCollection)
				{
					Add(new int[1] { item2.logicalIndex });
				}
			}
			Add(new int[1] { source.needleLogicalIndex });
			if (source.gambleSpinActive)
			{
				Add(new int[1] { source.gambleSpinSourceLogicalIndex });
			}
			return ids;
			void Add(IEnumerable<int> values)
			{
				if (values != null)
				{
					foreach (int value in values)
					{
						if (value >= 0 && value < source.totalHayPieces)
						{
							ids.Add(value);
						}
					}
				}
			}
		}

		private static bool KeepFind(NeedleBuriedFindSaveData find)
		{
			if (find != null && find.lifecycle != 0)
			{
				return find.lifecycle != 4;
			}
			return false;
		}

		internal static bool ReburiesInNewPile(NeedleBuriedFindSaveData find)
		{
			if (find != null && find.lifecycle == 1 && find.tributeDay <= 0 && find.type != 9)
			{
				return !BuriedFindTypes.ExcludedFromPile(find.type);
			}
			return false;
		}

		private static NeedleBuriedFindSaveData Rebury(NeedleBuriedFindSaveData found, NeedleBuriedFindSaveData spot, int logical)
		{
			NeedleBuriedFindSaveData needleBuriedFindSaveData = spot.CloneManaged();
			needleBuriedFindSaveData.findId = found.findId;
			needleBuriedFindSaveData.type = found.type;
			needleBuriedFindSaveData.variantStage = found.variantStage;
			needleBuriedFindSaveData.skinReceipt = found.skinReceipt;
			needleBuriedFindSaveData.tributeDay = found.tributeDay;
			needleBuriedFindSaveData.tributeClaimed = found.tributeClaimed;
			needleBuriedFindSaveData.logicalStrandIndex = logical;
			needleBuriedFindSaveData.lifecycle = 0;
			return needleBuriedFindSaveData;
		}

		public static NeedleFreePlayResetPlan Create(NeedleRunSaveData source, int[] capacities, int seed, int needle, int needleCell, ushort exposeAt, int crew)
		{
			return CreateWithClearance(source, capacities, seed, needle, needleCell, exposeAt, crew, null, null);
		}

		public static NeedleFreePlayResetPlan CreateWithClearance(NeedleRunSaveData source, int[] capacities, int seed, int needle, int needleCell, ushort exposeAt, int crew, ushort[] filledMasks, Func<int, int> resolveSlice, bool needleMustBeGrounded = true)
		{
			if (source == null || !source.initialized || capacities == null || capacities.Length != source.angularCells * source.elevationCells || !NeedleHayCellCodec.TryDecode(source.compressedCellRemaining, capacities.Length, out var _))
			{
				throw new InvalidOperationException("A valid saved excavation is required before a refill.");
			}
			NeedleFreePlayResetPlan plan = new NeedleFreePlayResetPlan
			{
				Snapshot = source.CloneManaged()
			};
			if (filledMasks != null && (filledMasks.Length != capacities.Length || resolveSlice == null))
			{
				throw new InvalidOperationException("Factory clearance requires matching excavation cells.");
			}
			plan.Reserved.UnionWith(OutstandingIds(source));
			HashSet<int> hashSet = new HashSet<int>(source.rarePieceLogicalIndices ?? Array.Empty<int>());
			if (needle < 0 || needle >= source.totalHayPieces || plan.Reserved.Contains(needle) || hashSet.Contains(needle) || !(needleMustBeGrounded ? CanPlace(needle) : CanRegrow(needle)))
			{
				throw new InvalidOperationException("The new needle overlaps an existing item.");
			}
			NeedleRunSaveData snapshot = plan.Snapshot;
			snapshot.packagedHayIds.RemoveAll((int id) => !plan.Reserved.Contains(id));
			NeedleRunSaveData needleRunSaveData = snapshot;
			if (needleRunSaveData.compostedHayIds == null)
			{
				needleRunSaveData.compostedHayIds = new List<int>();
			}
			snapshot.compostedHayIds.RemoveAll((int id) => !plan.Reserved.Contains(id));
			needleRunSaveData = snapshot;
			if (needleRunSaveData.pasteHayIds == null)
			{
				needleRunSaveData.pasteHayIds = new List<int>();
			}
			snapshot.pasteHayIds.RemoveAll((int id) => !plan.Reserved.Contains(id));
			needleRunSaveData = snapshot;
			if (needleRunSaveData.heavyHayIds == null)
			{
				needleRunSaveData.heavyHayIds = new List<int>();
			}
			snapshot.heavyHayIds.RemoveAll((int id) => !plan.Reserved.Contains(id));
			snapshot.compactedHayIds.RemoveAll((int id) => !plan.Reserved.Contains(id));
			NeedleCollectionPolicy.EnsureLegacy(snapshot);
			snapshot.freePlay = true;
			snapshot.freePlayNeedleCollected = false;
			snapshot.freePlayResetCount = checked(Math.Max(0, source.freePlayResetCount) + 1);
			needleRunSaveData = snapshot;
			if (needleRunSaveData.freePlayRetiredNeedles == null)
			{
				needleRunSaveData.freePlayRetiredNeedles = new List<int>();
			}
			if (!snapshot.freePlayRetiredNeedles.Contains(source.needleLogicalIndex))
			{
				snapshot.freePlayRetiredNeedles.Add(source.needleLogicalIndex);
			}
			foreach (NeedleCollectionEntry item in snapshot.needleCollection)
			{
				if (!snapshot.freePlayRetiredNeedles.Contains(item.logicalIndex))
				{
					snapshot.freePlayRetiredNeedles.Add(item.logicalIndex);
				}
			}
			snapshot.needleCell = needleCell;
			snapshot.needleLogicalIndex = needle;
			snapshot.needleExposeAtRemaining = exposeAt;
			snapshot.needleVisuallyRevealed = false;
			snapshot.rescuePhase = 0;
			snapshot.rescueCallPending = false;
			snapshot.rescueCallRemaining = 0.0;
			snapshot.phase = 1;
			snapshot.needleIsReusableTool = true;
			uint num = 0u;
			foreach (NeedleBuriedFindSaveData buriedFind in source.buriedFinds)
			{
				if (buriedFind != null)
				{
					num = Math.Max(num, buriedFind.findId);
				}
			}
			snapshot.buriedFinds.RemoveAll((NeedleBuriedFindSaveData find) => !KeepFind(find));
			List<int> list = new List<int>();
			for (int num2 = 0; num2 < snapshot.buriedFinds.Count; num2++)
			{
				if (ReburiesInNewPile(snapshot.buriedFinds[num2]))
				{
					list.Add(num2);
				}
			}
			int num3 = 0;
			HashSet<int> hashSet2 = new HashSet<int>(plan.Reserved);
			hashSet2.UnionWith(hashSet);
			hashSet2.Add(needle);
			List<NeedleBuriedFindSaveData> list2 = BuriedFindLayout.GenerateWithCoverage(seed, crew, source.angularCells, source.elevationCells, source.totalHayPieces, needle, source.hayDistributionVersion, 1);
			if (SoulOrbPolicy.AppliesToNewHeaps && !snapshot.buriedFinds.Exists((NeedleBuriedFindSaveData find) => find.type == 22 && ReburiesInNewPile(find)))
			{
				BuriedFindLayout.AppendSoulOrb(list2, seed, source.angularCells, source.elevationCells, source.totalHayPieces, needle, source.hayDistributionVersion, hashSet2.Contains);
			}
			foreach (NeedleBuriedFindSaveData item2 in list2)
			{
				bool flag = num3 < list.Count;
				if (!flag && (snapshot.buriedFinds.Count >= 352 || num == uint.MaxValue))
				{
					break;
				}
				int num4 = item2.logicalStrandIndex;
				if (!CanPlace(num4))
				{
					continue;
				}
				int num5 = 0;
				while (hashSet2.Contains(num4) && num5 < 1024)
				{
					num4 = (num4 + 101) % source.totalHayPieces;
					num5++;
				}
				if (CanPlace(num4) && hashSet2.Add(num4))
				{
					if (flag)
					{
						int index = list[num3++];
						NeedleBuriedFindSaveData needleBuriedFindSaveData = snapshot.buriedFinds[index];
						snapshot.buriedFinds[index] = Rebury(needleBuriedFindSaveData, item2, num4);
						plan.ReburiedInNewPile.Add(needleBuriedFindSaveData.findId);
					}
					else
					{
						num = (item2.findId = num + 1);
						item2.logicalStrandIndex = num4;
						snapshot.buriedFinds.Add(item2);
					}
				}
			}
			for (; num3 < list.Count; num3++)
			{
				NeedleBuriedFindSaveData needleBuriedFindSaveData2 = snapshot.buriedFinds[list[num3]];
				needleBuriedFindSaveData2.lifecycle = 2;
				plan.ReleasedFromOldPile.Add(needleBuriedFindSaveData2.findId);
			}
			plan.Cells = new ushort[capacities.Length];
			plan.Cutoffs = new ushort[capacities.Length];
			plan.Occupancy = new ushort[capacities.Length];
			for (int num6 = 0; num6 < capacities.Length; num6++)
			{
				plan.Cells[num6] = (plan.Cutoffs[num6] = checked((ushort)capacities[num6]));
				plan.Occupancy[num6] = ((filledMasks == null) ? ushort.MaxValue : filledMasks[num6]);
				if (plan.Occupancy[num6] == ushort.MaxValue)
				{
					continue;
				}
				int num7 = 0;
				for (int num8 = 0; num8 < capacities[num6]; num8++)
				{
					if (CanRegrow(num6 + num8 * capacities.Length))
					{
						num7++;
					}
				}
				plan.Cells[num6] = (ushort)num7;
			}
			foreach (int item3 in plan.Reserved)
			{
				int num9 = item3 % capacities.Length;
				if (CanRegrow(item3))
				{
					if (plan.Cells[num9] == 0)
					{
						throw new InvalidOperationException("Outstanding hay exceeds its source column capacity.");
					}
					plan.Cells[num9]--;
				}
			}
			snapshot.hiddenLogicalStrandIndices = new List<int>(plan.Reserved);
			snapshot.hiddenLogicalStrandIndices.Sort();
			snapshot.compressedCellRemaining = NeedleHayCellCodec.Encode(plan.Cells);
			snapshot.compressedCellSurfaceCutoff = NeedleHayCellCodec.Encode(plan.Cutoffs);
			snapshot.compressedCellVerticalOccupancy = NeedleHayCellCodec.Encode(plan.Occupancy);
			return plan;
			bool CanPlace(int id)
			{
				if (filledMasks != null)
				{
					return NeedleFactoryClearance.IsGrounded(filledMasks[id % capacities.Length], resolveSlice(id));
				}
				return true;
			}
			bool CanRegrow(int id)
			{
				if (filledMasks != null)
				{
					return (filledMasks[id % capacities.Length] & (1 << resolveSlice(id))) != 0;
				}
				return true;
			}
		}
	}
}
