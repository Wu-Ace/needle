using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace NeedleInAHaystack
{
	public sealed class JsonCampaignSaveSlotsStore : ICampaignSaveSlotsStore, ICampaignSaveSlotsPreservation, ICampaignSaveBackupSource
	{
		private static readonly Encoding Utf8WithoutBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

		private readonly CampaignSaveBackups backups;

		private string loadedPath;

		private bool everyCandidateDamaged;

		private bool damagedCopiesKept;

		public string FilePath { get; }

		private string BackupPath => FilePath + ".bak";

		private string TemporaryPath => FilePath + ".tmp";

		internal CampaignSaveBackups Backups => backups;

		public string BackupFolder => backups?.Folder;

		public string RestoredBackupPath { get; private set; }

		public JsonCampaignSaveSlotsStore(string filePath)
			: this(filePath, keepBackups: false)
		{
		}

		public JsonCampaignSaveSlotsStore(string filePath, bool keepBackups)
		{
			if (string.IsNullOrWhiteSpace(filePath))
			{
				throw new ArgumentException("Save path is empty.", "filePath");
			}
			FilePath = Path.GetFullPath(filePath);
			if (keepBackups)
			{
				backups = new CampaignSaveBackups(FilePath);
			}
		}

		internal JsonCampaignSaveSlotsStore(string filePath, CampaignSaveBackups backups)
			: this(filePath, keepBackups: false)
		{
			this.backups = backups;
		}

		public bool TryGetRestoredBackup(out string path, out DateTime utc)
		{
			path = RestoredBackupPath;
			utc = default;
			if (path != null && backups != null)
			{
				return backups.TryGetTime(path, out utc);
			}
			return false;
		}

		public string BackupBeforeRewrite(string reason)
		{
			if (!damagedCopiesKept)
			{
				return backups?.BackupNow(reason);
			}
			return null;
		}

		public CampaignSaveSlotsData Load()
		{
			CampaignSaveSlotsData campaignSaveSlotsData;
			try
			{
				campaignSaveSlotsData = LoadNewestValidCandidate();
			}
			catch (InvalidDataException failure) when (backups != null && everyCandidateDamaged)
			{
				return RestoreNewestReadableBackup(failure);
			}
			RestoredBackupPath = null;
			if (campaignSaveSlotsData != null)
			{
				backups?.BeginSessionBackup(loadedPath);
			}
			return campaignSaveSlotsData;
		}

		public void Save(CampaignSaveSlotsData data)
		{
			if (data == null)
			{
				throw new ArgumentNullException("data");
			}
			backups?.BeforeWrite();
			Commit(data);
			damagedCopiesKept = false;
			backups?.AfterCommit();
		}

		private void Commit(CampaignSaveSlotsData data)
		{
			string directoryName = Path.GetDirectoryName(FilePath);
			if (!string.IsNullOrEmpty(directoryName))
			{
				Directory.CreateDirectory(directoryName);
			}
			ReconcilePendingCommitBeforeWrite();
			data.transactionRevision = NextRevision(data.transactionRevision);
			string text = JsonUtility.ToJson(HiddenStrandPacking.ForWrite(data), prettyPrint: false);
			WriteDurableTemporary(text);
			try
			{
				if (!IsRegularFilePresent(FilePath))
				{
					File.Move(TemporaryPath, FilePath);
					return;
				}
				try
				{
					File.Replace(TemporaryPath, FilePath, BackupPath, ignoreMetadataErrors: true);
				}
				catch (PlatformNotSupportedException)
				{
					ReplaceFallback();
				}
				catch (IOException)
				{
					ReplaceFallback();
				}
			}
			catch (Exception exception) when (IsRecoverable(exception))
			{
				if (!HasDurableCandidate(text))
				{
					throw;
				}
			}
		}

		public void Delete()
		{
			backups?.BeforeWrite();
			DeleteIfPresent(FilePath);
			DeleteIfPresent(BackupPath);
			DeleteIfPresent(TemporaryPath);
		}

		private CampaignSaveSlotsData RestoreNewestReadableBackup(InvalidDataException failure)
		{
			List<string> list = backups.NewestFirst();
			int num = 0;
			foreach (string item in list)
			{
				string fileName = Path.GetFileName(item);
				string json;
				try
				{
					json = File.ReadAllText(item, Utf8WithoutBom);
				}
				catch (FileNotFoundException)
				{
					continue;
				}
				catch (DirectoryNotFoundException)
				{
					continue;
				}
				catch (Exception ex3) when (IsIndeterminateReadFailure(ex3))
				{
					throw WithBackupFolder(failure, "backup " + fileName + " is temporarily unreadable: " + ex3.Message);
				}
				CampaignSaveSlotsData result;
				try
				{
					result = Parse(json, item);
				}
				catch (Exception exception)
				{
					num++;
					Debug.LogWarning("[CampaignSave] Backup " + fileName + " could not be read either: " + Describe(exception));
					continue;
				}
				if (!damagedCopiesKept)
				{
					string text;
					try
					{
						text = PreserveCopy("before-backup-restore");
					}
					catch (Exception ex4) when (IsRecoverable(ex4))
					{
						throw WithBackupFolder(failure, fileName + " could be restored, but the damaged files could not be copied first: " + ex4.Message);
					}
					damagedCopiesKept = true;
					Debug.LogWarning("[CampaignSave] No copy of " + Path.GetFileName(FilePath) + " could be read; loaded the backup " + item + ". The damaged files are kept unchanged at: " + (text ?? "(none)"));
				}
				RestoredBackupPath = item;
				return result;
			}
			throw WithBackupFolder(failure, (list.Count == 0) ? "there are no backups yet" : $"none of the {num} backups could be read");
		}

		private InvalidDataException WithBackupFolder(InvalidDataException failure, string detail)
		{
			string text = failure.Message + " Save backups: " + backups.Folder + " (" + detail + ").";
			Debug.LogWarning("[CampaignSave] " + text);
			return new InvalidDataException(text, failure);
		}

		public string PreserveCopy(string reason)
		{
			string text = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
			string text2 = null;
			string[] array = new string[3] { FilePath, BackupPath, TemporaryPath };
			foreach (string text3 in array)
			{
				if (IsRegularFilePresent(text3))
				{
					string text4 = text3 + "." + reason + "-" + text + ".keep";
					if (!File.Exists(text4))
					{
						File.Copy(text3, text4, overwrite: false);
					}
					if (text2 == null)
					{
						text2 = text4;
					}
				}
			}
			return text2;
		}

		public string SetAsideUnreadable(string reason)
		{
			string text = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
			string text2 = null;
			string[] array = new string[3] { FilePath, BackupPath, TemporaryPath };
			foreach (string text3 in array)
			{
				if (IsRegularFilePresent(text3))
				{
					try
					{
						Read(text3);
					}
					catch (InvalidDataException)
					{
						goto IL_0068;
					}
				}
				continue;
				IL_0068:
				string text4 = text3 + "." + reason + "-" + text + ".keep";
				int num = 2;
				while (File.Exists(text4))
				{
					text4 = $"{text3}.{reason}-{text}-{num}.keep";
					num++;
				}
				File.Move(text3, text4);
				if (text2 == null)
				{
					text2 = text4;
				}
			}
			return text2;
		}

		private CampaignSaveSlotsData Read(string path)
		{
			return Parse(File.ReadAllText(path, Utf8WithoutBom), path);
		}

		internal NeedleRunSaveData FindFarmCheckpoint(int slotIndex, CampaignSaveData current,
			Func<NeedleRunSaveData, bool> accepts, IReadOnlyList<string> levels)
		{
			var paths = backups?.NewestFirst() ?? new List<string>();
			paths.Insert(0, BackupPath);
			foreach (string path in paths)
			{
				if (!File.Exists(path)) continue;
				try
				{
					var data = Read(path);
					var slot = data.slots != null && slotIndex >= 0 && slotIndex < data.slots.Count ? data.slots[slotIndex] : null;
					if (slot == null || !slot.occupied || slot.needleRun?.initialized != true ||
					    slot.runSeed != current.runSeed || slot.campaignId != current.campaignId ||
					    slot.currentLevelIndex != current.currentLevelIndex || slot.needleMap != current.needleMap ||
					    slot.needleDifficulty != current.needleDifficulty || slot.searchPileMode != current.searchPileMode ||
					    slot.physicsHaystack != current.physicsHaystack || slot.competitiveMode ||
					    slot.needleRun.freePlay != current.needleRun.freePlay || slot.needleRun.schemaVersion != 10 ||
					    NewerVersionSave.CannotOpen(slot))
						continue;
					CampaignProgression.Normalize(slot, current.campaignId, levels);
					if (accepts != null && !accepts(slot.needleRun)) continue;
					// Preserve all original candidates before the repaired slot can be saved.
					PreserveCopy("farm-checkpoint");
					Debug.LogWarning("[NeedleSave] Using verified farm checkpoint " + Path.GetFileName(path));
					return slot.needleRun;
				}
				catch (InvalidDataException) { }
				catch (FormatException) { }
			}
			return null;
		}

		private static CampaignSaveSlotsData Parse(string json, string path)
		{
			CampaignSaveSlotsData campaignSaveSlotsData;
			try
			{
				campaignSaveSlotsData = JsonUtility.FromJson<CampaignSaveSlotsData>(json);
				HiddenStrandPacking.AfterRead(campaignSaveSlotsData);
			}
			catch (ArgumentException innerException)
			{
				throw new InvalidDataException("Campaign save '" + path + "' contains invalid JSON.", innerException);
			}
			if (campaignSaveSlotsData == null)
			{
				throw new InvalidDataException("Campaign save '" + path + "' did not contain valid data.");
			}
			return campaignSaveSlotsData;
		}

		private void ReplaceFallback()
		{
			DeleteIfPresent(BackupPath);
			File.Move(FilePath, BackupPath);
			File.Move(TemporaryPath, FilePath);
		}

		private void ReconcilePendingCommitBeforeWrite()
		{
			if (!IsRegularFilePresent(TemporaryPath))
			{
				ProbeOtherCandidatesReadable();
				return;
			}
			CampaignSaveSlotsData campaignSaveSlotsData;
			try
			{
				campaignSaveSlotsData = Read(TemporaryPath);
			}
			catch (InvalidDataException)
			{
				if (!damagedCopiesKept)
				{
					LoadNewestValidCandidate();
				}
				DeleteIfPresent(TemporaryPath);
				return;
			}
			long num = Math.Max(0L, campaignSaveSlotsData.transactionRevision);
			long num2 = ReadNewestOtherRevision();
			if (num < num2)
			{
				DeleteIfPresent(TemporaryPath);
				return;
			}
			if (!IsRegularFilePresent(FilePath))
			{
				File.Move(TemporaryPath, FilePath);
				return;
			}
			try
			{
				File.Replace(TemporaryPath, FilePath, BackupPath, ignoreMetadataErrors: true);
			}
			catch (PlatformNotSupportedException)
			{
				ReplaceFallback();
			}
			catch (IOException)
			{
				ReplaceFallback();
			}
		}

		private long ReadNewestOtherRevision()
		{
			long num = long.MinValue;
			string[] array = new string[2] { FilePath, BackupPath };
			foreach (string text in array)
			{
				if (IsRegularFilePresent(text))
				{
					try
					{
						CampaignSaveSlotsData campaignSaveSlotsData = Read(text);
						num = Math.Max(num, Math.Max(0L, campaignSaveSlotsData.transactionRevision));
					}
					catch (FileNotFoundException)
					{
					}
					catch (DirectoryNotFoundException)
					{
					}
					catch (InvalidDataException)
					{
					}
					catch (Exception ex4) when (IsIndeterminateReadFailure(ex4))
					{
						throw new InvalidDataException("Campaign save candidate '" + text + "' is temporarily unreadable; refusing to overwrite recovery data.", ex4);
					}
				}
			}
			return num;
		}

		private void ProbeOtherCandidatesReadable()
		{
			byte[] array = null;
			string[] array2 = new string[2] { FilePath, BackupPath };
			foreach (string text in array2)
			{
				if (!IsRegularFilePresent(text))
				{
					continue;
				}
				try
				{
					if (array == null)
					{
						array = new byte[81920];
					}
					using FileStream fileStream = new FileStream(text, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan);
					while (fileStream.Read(array, 0, array.Length) > 0)
					{
					}
				}
				catch (FileNotFoundException)
				{
				}
				catch (DirectoryNotFoundException)
				{
				}
				catch (Exception ex3) when (IsIndeterminateReadFailure(ex3))
				{
					throw new InvalidDataException("Campaign save candidate '" + text + "' is temporarily unreadable; refusing to overwrite recovery data.", ex3);
				}
			}
		}

		private CampaignSaveSlotsData LoadNewestValidCandidate()
		{
			string[] array = new string[3] { TemporaryPath, FilePath, BackupPath };
			CampaignSaveSlotsData campaignSaveSlotsData = null;
			long num = long.MinValue;
			string text = null;
			bool flag = false;
			List<Exception> list = new List<Exception>();
			everyCandidateDamaged = false;
			foreach (string text2 in array)
			{
				if (!IsRegularFilePresent(text2))
				{
					continue;
				}
				try
				{
					CampaignSaveSlotsData campaignSaveSlotsData2 = Read(text2);
					flag = true;
					long num2 = Math.Max(0L, campaignSaveSlotsData2.transactionRevision);
					if (campaignSaveSlotsData == null || num2 > num)
					{
						campaignSaveSlotsData = campaignSaveSlotsData2;
						num = num2;
						text = text2;
					}
				}
				catch (FileNotFoundException)
				{
				}
				catch (DirectoryNotFoundException)
				{
				}
				catch (InvalidDataException ex3)
				{
					flag = true;
					list.Add(ex3);
					Debug.LogWarning("[CampaignSave] " + Path.GetFileName(text2) + " could not be read: " + Describe(ex3));
				}
				catch (Exception ex4) when (IsIndeterminateReadFailure(ex4))
				{
					throw new InvalidDataException("Campaign save candidate '" + text2 + "' is temporarily unreadable; refusing an older fallback.", ex4);
				}
			}
			if (campaignSaveSlotsData != null)
			{
				loadedPath = text;
				return campaignSaveSlotsData;
			}
			if (!flag)
			{
				return null;
			}
			List<string> list2 = new List<string>(list.Count);
			foreach (Exception item in list)
			{
				list2.Add(Describe(item));
			}
			everyCandidateDamaged = true;
			throw new InvalidDataException("No valid campaign slot save could be recovered from the primary, temporary, or backup file. (" + string.Join(" | ", list2) + ")", (list.Count > 0) ? list[list.Count - 1] : null);
		}

		private static string Describe(Exception exception)
		{
			StringBuilder stringBuilder = new StringBuilder(exception.Message);
			for (Exception innerException = exception.InnerException; innerException != null; innerException = innerException.InnerException)
			{
				stringBuilder.Append(" <- ").Append(innerException.GetType().Name).Append(": ")
					.Append(innerException.Message);
			}
			return stringBuilder.ToString();
		}

		private bool HasDurableCandidate(string expectedJson)
		{
			string[] array = new string[3] { TemporaryPath, FilePath, BackupPath };
			foreach (string path in array)
			{
				if (!IsRegularFilePresent(path))
				{
					continue;
				}
				try
				{
					if (string.Equals(File.ReadAllText(path, Utf8WithoutBom), expectedJson, StringComparison.Ordinal))
					{
						return true;
					}
				}
				catch (FileNotFoundException)
				{
				}
				catch (DirectoryNotFoundException)
				{
				}
				catch (Exception exception) when (IsRecoverable(exception))
				{
				}
			}
			return false;
		}

		private void WriteDurableTemporary(string json)
		{
			using FileStream fileStream = new FileStream(TemporaryPath, FileMode.Create, FileAccess.Write, FileShare.None);
			using StreamWriter streamWriter = new StreamWriter(fileStream, Utf8WithoutBom, 4096, leaveOpen: true);
			streamWriter.Write(json);
			streamWriter.Flush();
			fileStream.Flush(flushToDisk: true);
		}

		private static bool IsRecoverable(Exception exception)
		{
			if (!(exception is IOException) && !(exception is UnauthorizedAccessException) && !(exception is ArgumentException))
			{
				return exception is InvalidDataException;
			}
			return true;
		}

		private static bool IsIndeterminateReadFailure(Exception exception)
		{
			if (!(exception is IOException) && !(exception is UnauthorizedAccessException))
			{
				return exception is ArgumentException;
			}
			return true;
		}

		private static long NextRevision(long current)
		{
			current = Math.Max(0L, current);
			if (current != long.MaxValue)
			{
				return current + 1;
			}
			return long.MaxValue;
		}

		private static void DeleteIfPresent(string path)
		{
			try
			{
				File.Delete(path);
			}
			catch (FileNotFoundException)
			{
			}
			catch (DirectoryNotFoundException)
			{
			}
		}

		private static bool IsRegularFilePresent(string path)
		{
			try
			{
				if ((File.GetAttributes(path) & FileAttributes.Directory) != 0)
				{
					return false;
				}
				return true;
			}
			catch (FileNotFoundException)
			{
				return false;
			}
			catch (DirectoryNotFoundException)
			{
				return false;
			}
		}
	}
}
