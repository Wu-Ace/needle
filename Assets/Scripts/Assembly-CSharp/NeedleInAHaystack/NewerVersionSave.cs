using System;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class NewerVersionSave
	{
		public const string ContentNotice = "This save was last played on a newer version of the game (the beta). Things this version doesn't have won't appear here, but they stay in your save and come back when you play it on the beta again.";

		public const string CannotOpenNotice = "This save's haystack comes from a newer version of the game (the beta), and this version can't build it. Your save is kept as it is: play it on the beta.";

		public const string CopyFailedNotice = "Could not keep a copy of this save before opening it, so it was not opened. Nothing was changed.";

		private static string currentVersion = string.Empty;

		public const int ColossalSize = 7;

		public static string CurrentVersion
		{
			get
			{
				if (string.IsNullOrEmpty(currentVersion))
				{
					currentVersion = Application.version ?? string.Empty;
				}
				return currentVersion;
			}
		}

		public static bool CannotOpen(CampaignSaveData slot)
		{
			if (slot == null || !slot.occupied)
			{
				return false;
			}
			if (slot.needleTargetPlayerCount > 8)
			{
				return true;
			}
			NeedleRunSaveData needleRun = slot.needleRun;
			if (needleRun != null)
			{
				if (needleRun.pileScaleVersion <= 11 && needleRun.hayDistributionVersion <= 1)
				{
					return needleRun.competitiveCargoVersion > 1;
				}
				return true;
			}
			return false;
		}

		public static bool HasNewerContent(CampaignSaveData slot)
		{
			if (slot == null || !slot.occupied)
			{
				return false;
			}
			if (IsNewer(slot.lastPlayedVersion, CurrentVersion))
			{
				return true;
			}
			NeedleRunSaveData needleRun = slot.needleRun;
			if (needleRun == null)
			{
				return false;
			}
			if (needleRun.toolDrops != null)
			{
				foreach (NeedleToolDropSaveData toolDrop in needleRun.toolDrops)
				{
					if (toolDrop != null && CampaignProgression.IsFutureTool(toolDrop.tool))
					{
						return true;
					}
				}
			}
			if (needleRun.playerInventories != null)
			{
				foreach (NeedlePlayerInventorySaveData playerInventory in needleRun.playerInventories)
				{
					if (playerInventory != null && HoldsFutureTool(playerInventory))
					{
						return true;
					}
				}
			}
			if (needleRun.buriedFinds != null)
			{
				foreach (NeedleBuriedFindSaveData buriedFind in needleRun.buriedFinds)
				{
					if (IsFutureFind(buriedFind))
					{
						return true;
					}
				}
			}
			return false;
		}

		public static bool RepairRoundedDownColossal(CampaignSaveData slot)
		{
			NeedleRunSaveData needleRunSaveData = slot?.needleRun;
			if (slot == null || !slot.occupied || needleRunSaveData == null || !needleRunSaveData.initialized || slot.needleTargetPlayerCount != 6 || needleRunSaveData.pileScaleVersion != 3 || slot.competitiveMode || slot.impossibleMode || slot.searchPileMode != 0)
			{
				return false;
			}
			NeedleDifficultyProfile needleDifficultyProfile = SearchPileModes.ScaledProfile(SearchPileMode.NeedleInHay, NeedleRunDifficultyCatalog.Normalize(slot.needleDifficulty), 6, 3);
			if (!(Math.Abs((double)needleRunSaveData.totalHayPieces - Math.Round((double)needleDifficultyProfile.HayPieces * 1.331)) <= 2.0) || !(Math.Abs(needleRunSaveData.radius - needleDifficultyProfile.Radius * 1.1f) < 0.01f) || !(Math.Abs(needleRunSaveData.height - needleDifficultyProfile.Height * 1.1f) < 0.01f))
			{
				return false;
			}
			slot.needleTargetPlayerCount = 7;
			return true;
		}

		public static bool IsFutureFind(NeedleBuriedFindSaveData find)
		{
			if (find != null)
			{
				if (BuriedFindTypes.IsKnown(find.type))
				{
					return !Enum.IsDefined(typeof(BuriedFindLifecycle), (byte)Math.Clamp(find.lifecycle, 0, 255));
				}
				return true;
			}
			return false;
		}

		private static bool HoldsFutureTool(NeedlePlayerInventorySaveData inventory)
		{
			if (!CampaignProgression.IsFutureTool(inventory.slot0) && !CampaignProgression.IsFutureTool(inventory.slot1) && !CampaignProgression.IsFutureTool(inventory.slot2) && !CampaignProgression.IsFutureTool(inventory.slot3) && !CampaignProgression.IsFutureTool(inventory.slot4) && !CampaignProgression.IsFutureTool(inventory.slot5))
			{
				return CampaignProgression.IsFutureTool(inventory.slot6);
			}
			return true;
		}

		public static bool IsNewer(string version, string than)
		{
			if (!TryParse(version, out var numbers, out var preRelease) || !TryParse(than, out var numbers2, out var preRelease2))
			{
				return false;
			}
			for (int i = 0; i < 3; i++)
			{
				if (numbers[i] != numbers2[i])
				{
					return numbers[i] > numbers2[i];
				}
			}
			if (preRelease.Length == 0 || preRelease2.Length == 0)
			{
				if (preRelease.Length == 0)
				{
					return preRelease2.Length > 0;
				}
				return false;
			}
			string[] array = preRelease.Split('.');
			string[] array2 = preRelease2.Split('.');
			for (int j = 0; j < Math.Min(array.Length, array2.Length); j++)
			{
				bool num = int.TryParse(array[j], out var result);
				bool flag = int.TryParse(array2[j], out var result2);
				int num2 = ((num & flag) ? result.CompareTo(result2) : string.CompareOrdinal(array[j], array2[j]));
				if (num2 != 0)
				{
					return num2 > 0;
				}
			}
			return array.Length > array2.Length;
		}

		private static bool TryParse(string version, out int[] numbers, out string preRelease)
		{
			numbers = new int[3];
			preRelease = string.Empty;
			if (string.IsNullOrWhiteSpace(version))
			{
				return false;
			}
			string text = version.Trim();
			int num = text.IndexOf('-');
			if (num >= 0)
			{
				preRelease = text.Substring(num + 1);
				text = text.Substring(0, num);
			}
			string[] array = text.Split('.');
			if (array.Length == 0 || array.Length > 3)
			{
				return false;
			}
			for (int i = 0; i < array.Length; i++)
			{
				if (!int.TryParse(array[i], out numbers[i]) || numbers[i] < 0)
				{
					return false;
				}
			}
			return true;
		}
	}
}
