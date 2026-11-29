using System;
using System.Collections.Generic;

namespace NeedleInAHaystack.Gameplay
{
	public static class NeedleCrewRecovery
	{
		public static bool TryRelocateNeedle(NeedleRunSaveData source, NeedleRunSaveData recovery, int seed, Func<int, bool> isRemainingStrand)
		{
			if (source == null || recovery == null || source.freePlay || source.needleIsReusableTool || isRemainingStrand == null)
			{
				return false;
			}
			int num = source.angularCells * source.elevationCells;
			if (num <= 0 || !NeedleHayCellCodec.TryDecode(source.compressedCellRemaining, num, out var cells) || !NeedleHayCellCodec.TryDecode(source.compressedCellSurfaceCutoff, num, out var cells2))
			{
				return false;
			}
			HashSet<int> hashSet = new HashSet<int>(recovery.hiddenLogicalStrandIndices);
			hashSet.UnionWith(source.rarePieceLogicalIndices ?? Array.Empty<int>());
			hashSet.Add(source.needleLogicalIndex);
			if (source.buriedFinds != null)
			{
				foreach (NeedleBuriedFindSaveData buriedFind in source.buriedFinds)
				{
					if (buriedFind != null)
					{
						hashSet.Add(buriedFind.logicalStrandIndex);
					}
				}
			}
			Random random = new Random(seed);
			int num2 = random.Next(num);
			for (int i = 0; i < num; i++)
			{
				int num3 = (num2 + i) % num;
				if (cells[num3] == 0 || cells2[num3] == 0)
				{
					continue;
				}
				int num4 = random.Next(cells2[num3]);
				for (int j = 0; j < cells2[num3]; j++)
				{
					int num5 = (num4 + j) % cells2[num3];
					int num6 = num3 + num5 * num;
					if (num6 < source.totalHayPieces && !hashSet.Contains(num6) && isRemainingStrand(num6))
					{
						List<int> hiddenLogicalStrandIndices = source.hiddenLogicalStrandIndices;
						if (((hiddenLogicalStrandIndices != null && hiddenLogicalStrandIndices.Contains(source.needleLogicalIndex)) || source.phase == 2) && !recovery.hiddenLogicalStrandIndices.Contains(source.needleLogicalIndex))
						{
							recovery.hiddenLogicalStrandIndices.Add(source.needleLogicalIndex);
						}
						recovery.hiddenLogicalStrandIndices.Sort();
						recovery.needleLogicalIndex = num6;
						recovery.needleCell = num3;
						recovery.needleExposeAtRemaining = (ushort)num5;
						recovery.needleVisuallyRevealed = false;
						recovery.phase = 1;
						return true;
					}
				}
			}
			return false;
		}

		public static NeedleRunSaveData Create(NeedleRunSaveData source)
		{
			if (source == null || !source.initialized)
			{
				return new NeedleRunSaveData();
			}
			NeedleRunSaveData needleRunSaveData = new NeedleRunSaveData
			{
				factoryProgressionVersion = source.factoryProgressionVersion,
				factoryPurchasedMask = source.factoryPurchasedMask,
				factoryPurchasedMaskHigh = source.factoryPurchasedMaskHigh,
				rareValueProgressionInitialized = true,
				rareValuePurchasedMask = RareHayProgressionValue.RestorePurchases(source),
				initialized = true,
				schemaVersion = source.schemaVersion,
				normalizedFromSchemaVersion = source.normalizedFromSchemaVersion,
				layoutSeed = source.layoutSeed,
				hayDistributionVersion = source.hayDistributionVersion,
				pileScaleVersion = source.pileScaleVersion,
				angularCells = source.angularCells,
				elevationCells = source.elevationCells,
				radius = source.radius,
				height = source.height,
				totalHayPieces = source.totalHayPieces,
				compressedCellRemaining = source.compressedCellRemaining,
				compressedCellSurfaceCutoff = source.compressedCellSurfaceCutoff,
				compressedCellVerticalOccupancy = source.compressedCellVerticalOccupancy,
				rarePieceLogicalIndices = (int[])(source.rarePieceLogicalIndices?.Clone() ?? Array.Empty<int>()),
				needleCell = source.needleCell,
				needleExposeAtRemaining = source.needleExposeAtRemaining,
				needleSpawnAtRemovedPermille = source.needleSpawnAtRemovedPermille,
				needleLogicalIndex = source.needleLogicalIndex,
				needleIsReusableTool = source.needleIsReusableTool,
				phase = 1,
				processedHay = source.processedHay,
				gloveUpgradeLevel = source.gloveUpgradeLevel,
				backpackUpgradeLevel = source.backpackUpgradeLevel,
				hotbarUpgradeLevel = source.hotbarUpgradeLevel,
				movementUpgradeLevel = source.movementUpgradeLevel,
				jumpUpgradeLevel = source.jumpUpgradeLevel,
				elapsedSeconds = source.elapsedSeconds,
				sessionHayCollected = source.sessionHayCollected,
				endlessBoostedHayCollected = source.endlessBoostedHayCollected
			};
			HashSet<int> hidden = new HashSet<int>(source.hiddenLogicalStrandIndices ?? new List<int>());
			if (source.playerInventories != null)
			{
				foreach (NeedlePlayerInventorySaveData playerInventory in source.playerInventories)
				{
					if (playerInventory != null)
					{
						Retire(playerInventory.slot0StoredHay);
						Retire(playerInventory.slot1StoredHay);
						Retire(playerInventory.slot2StoredHay);
						Retire(playerInventory.slot3StoredHay);
						Retire(playerInventory.slot4StoredHay);
						Retire(playerInventory.slot5StoredHay);
						Retire(playerInventory.slot6StoredHay);
					}
				}
			}
			if (source.toolDrops != null)
			{
				foreach (NeedleToolDropSaveData toolDrop in source.toolDrops)
				{
					if (toolDrop != null)
					{
						Retire(toolDrop.storedHay);
					}
				}
			}
			if (source.promotedHay != null)
			{
				foreach (NeedlePromotedHaySaveData item in source.promotedHay)
				{
					if (item != null)
					{
						Retire(new int[1] { item.logicalStrandIndex });
						Retire(item.bundledLogicalStrandIndices);
					}
				}
			}
			bool flag = hidden.Remove(source.needleLogicalIndex) || source.phase == 2;
			if (!source.needleIsReusableTool & flag)
			{
				needleRunSaveData.phase = 2;
			}
			needleRunSaveData.hiddenLogicalStrandIndices = new List<int>(hidden);
			needleRunSaveData.hiddenLogicalStrandIndices.Sort();
			needleRunSaveData.laserCutTrees = new List<int>(source.laserCutTrees ?? new List<int>());
			if (source.buriedFinds != null)
			{
				foreach (NeedleBuriedFindSaveData buriedFind in source.buriedFinds)
				{
					if (buriedFind != null && buriedFind.logicalStrandIndex >= 0)
					{
						NeedleBuriedFindSaveData needleBuriedFindSaveData = buriedFind.CloneManaged();
						if (needleBuriedFindSaveData.lifecycle != 0 && needleBuriedFindSaveData.lifecycle != 1)
						{
							needleBuriedFindSaveData.lifecycle = 4;
						}
						needleBuriedFindSaveData.explosiveFuseLit = false;
						needleBuriedFindSaveData.explosiveFuseRemainingSeconds = 0f;
						needleRunSaveData.buriedFinds.Add(needleBuriedFindSaveData);
					}
				}
			}
			return needleRunSaveData;
			void Retire(IEnumerable<int> ids)
			{
				if (ids == null)
				{
					return;
				}
				foreach (int id in ids)
				{
					if (id >= 0 && id < source.totalHayPieces)
					{
						hidden.Add(id);
					}
				}
			}
		}
	}
}
