using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace NeedleInAHaystack
{
	public sealed class JsonCampaignSaveStore : ICampaignSaveStore
	{
		private static readonly Encoding Utf8WithoutBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

		public string FilePath { get; }

		private string BackupPath => FilePath + ".bak";

		private string TemporaryPath => FilePath + ".tmp";

		public JsonCampaignSaveStore(string filePath)
		{
			if (string.IsNullOrWhiteSpace(filePath))
			{
				throw new ArgumentException("Save path is empty.", "filePath");
			}
			FilePath = Path.GetFullPath(filePath);
		}

		public CampaignSaveData Load()
		{
			return LoadNewestValidCandidate();
		}

		public void Save(CampaignSaveData data)
		{
			if (data == null)
			{
				throw new ArgumentNullException("data");
			}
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
			DeleteIfPresent(FilePath);
			DeleteIfPresent(BackupPath);
			DeleteIfPresent(TemporaryPath);
		}

		private CampaignSaveData Read(string path)
		{
			string json = File.ReadAllText(path, Utf8WithoutBom);
			CampaignSaveData campaignSaveData;
			try
			{
				campaignSaveData = JsonUtility.FromJson<CampaignSaveData>(json);
				HiddenStrandPacking.AfterRead(campaignSaveData);
			}
			catch (ArgumentException innerException)
			{
				throw new InvalidDataException("Campaign save '" + path + "' contains invalid JSON.", innerException);
			}
			if (campaignSaveData == null)
			{
				throw new InvalidDataException("Campaign save '" + path + "' did not contain valid data.");
			}
			return campaignSaveData;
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
				ReadNewestOtherRevision();
				return;
			}
			CampaignSaveData campaignSaveData;
			try
			{
				campaignSaveData = Read(TemporaryPath);
			}
			catch (InvalidDataException)
			{
				LoadNewestValidCandidate();
				DeleteIfPresent(TemporaryPath);
				return;
			}
			long num = Math.Max(0L, campaignSaveData.transactionRevision);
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
						CampaignSaveData campaignSaveData = Read(text);
						num = Math.Max(num, Math.Max(0L, campaignSaveData.transactionRevision));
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

		private CampaignSaveData LoadNewestValidCandidate()
		{
			string[] array = new string[3] { TemporaryPath, FilePath, BackupPath };
			CampaignSaveData campaignSaveData = null;
			long num = long.MinValue;
			bool flag = false;
			List<Exception> list = new List<Exception>();
			foreach (string text in array)
			{
				if (!IsRegularFilePresent(text))
				{
					continue;
				}
				try
				{
					CampaignSaveData campaignSaveData2 = Read(text);
					flag = true;
					long num2 = Math.Max(0L, campaignSaveData2.transactionRevision);
					if (campaignSaveData == null || num2 > num)
					{
						campaignSaveData = campaignSaveData2;
						num = num2;
					}
				}
				catch (FileNotFoundException)
				{
				}
				catch (DirectoryNotFoundException)
				{
				}
				catch (InvalidDataException item)
				{
					flag = true;
					list.Add(item);
				}
				catch (Exception ex3) when (IsIndeterminateReadFailure(ex3))
				{
					throw new InvalidDataException("Campaign save candidate '" + text + "' is temporarily unreadable; refusing an older fallback.", ex3);
				}
			}
			if (campaignSaveData != null)
			{
				return campaignSaveData;
			}
			if (!flag)
			{
				return null;
			}
			throw new InvalidDataException("No valid campaign save could be recovered from the primary, temporary, or backup file.", (list.Count > 0) ? list[list.Count - 1] : null);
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
	}
}
