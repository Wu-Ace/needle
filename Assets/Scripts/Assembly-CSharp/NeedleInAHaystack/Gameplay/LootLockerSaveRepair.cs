using System.Collections.Generic;

namespace NeedleInAHaystack.Gameplay
{
	public static class LootLockerSaveRepair
	{
		public static void Normalize(NeedleRunSaveData run)
		{
			if (run == null)
			{
				return;
			}
			if (run.lootLockerItems == null)
			{
				run.lootLockerItems = new List<NeedleLootLockerItemSaveData>();
			}
			HashSet<uint> hashSet = new HashSet<uint>();
			if (run.buriedFinds != null)
			{
				foreach (NeedleBuriedFindSaveData buriedFind in run.buriedFinds)
				{
					if (buriedFind != null && buriedFind.findId != 0 && buriedFind.lifecycle == 6)
					{
						hashSet.Add(buriedFind.findId);
					}
				}
			}
			HashSet<uint> hashSet2 = new HashSet<uint>();
			HashSet<uint> hashSet3 = new HashSet<uint>();
			if (run.toolDrops != null)
			{
				foreach (NeedleToolDropSaveData toolDrop in run.toolDrops)
				{
					if (toolDrop != null && toolDrop.dropId != 0)
					{
						hashSet3.Add(toolDrop.dropId);
					}
				}
			}
			HashSet<uint> hashSet4 = new HashSet<uint>();
			for (int i = 0; i < run.lootLockerItems.Count; i++)
			{
				NeedleLootLockerItemSaveData needleLootLockerItemSaveData = run.lootLockerItems[i];
				bool flag = needleLootLockerItemSaveData != null && needleLootLockerItemSaveData.lockerDropId != 0 && needleLootLockerItemSaveData.slot >= 0 && needleLootLockerItemSaveData.slot < 24;
				if ((!flag || needleLootLockerItemSaveData.findId == 0 || needleLootLockerItemSaveData.dropId != 0 || !hashSet.Contains(needleLootLockerItemSaveData.findId) || !hashSet2.Add(needleLootLockerItemSaveData.findId)) && (!flag || needleLootLockerItemSaveData.findId != 0 || needleLootLockerItemSaveData.dropId == 0 || needleLootLockerItemSaveData.dropId == needleLootLockerItemSaveData.lockerDropId || !hashSet3.Contains(needleLootLockerItemSaveData.dropId) || !hashSet4.Add(needleLootLockerItemSaveData.dropId)))
				{
					run.lootLockerItems.RemoveAt(i--);
				}
			}
		}
	}
}
