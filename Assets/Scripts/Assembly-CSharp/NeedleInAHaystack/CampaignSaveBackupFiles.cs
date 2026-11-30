using System;
using System.IO;
using System.Security;
using System.Security.Cryptography;

namespace NeedleInAHaystack
{
	internal static class CampaignSaveBackupFiles
	{
		private const int BufferBytes = 81920;

		internal const long MaximumSourceBytes = 1073741824L;

		internal static string CopyVerified(string sourcePath, string destinationPath)
		{
			string directoryName = Path.GetDirectoryName(destinationPath);
			if (!string.IsNullOrEmpty(directoryName))
			{
				Directory.CreateDirectory(directoryName);
			}
			byte[] array;
			using (FileStream fileStream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.SequentialScan))
			{
				long length = fileStream.Length;
				if (length > 1073741824)
				{
					throw new IOException($"{Path.GetFileName(sourcePath)} is too large to back up ({length / 1048576} MB).");
				}
				array = new byte[length];
				int i;
				int num;
				for (i = 0; i < array.Length; i += num)
				{
					if ((num = fileStream.Read(array, i, array.Length - i)) <= 0)
					{
						break;
					}
				}
				if (i != length || fileStream.Length != length)
				{
					throw new IOException(Path.GetFileName(sourcePath) + " changed size while it was read.");
				}
			}
			CampaignSaveJsonShape campaignSaveJsonShape = new CampaignSaveJsonShape();
			campaignSaveJsonShape.Append(array, 0, array.Length);
			if (!campaignSaveJsonShape.IsCompleteSave)
			{
				throw new InvalidDataException(Path.GetFileName(sourcePath) + " is not a complete save file; it was not backed up.");
			}
			EnsureFreeSpace(directoryName, array.Length);
			byte[] array2;
			using (SHA256 sHA = SHA256.Create())
			{
				array2 = sHA.ComputeHash(array);
			}
			string text = destinationPath + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".partial";
			try
			{
				using (FileStream fileStream2 = new FileStream(text, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096))
				{
					fileStream2.Write(array, 0, array.Length);
					fileStream2.Flush(flushToDisk: true);
				}
				byte[] array3 = new byte[81920];
				long length2;
				byte[] hash;
				using (FileStream fileStream3 = new FileStream(text, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan))
				{
					using SHA256 sHA2 = SHA256.Create();
					length2 = fileStream3.Length;
					int inputCount;
					while ((inputCount = fileStream3.Read(array3, 0, array3.Length)) > 0)
					{
						sHA2.TransformBlock(array3, 0, inputCount, null, 0);
					}
					sHA2.TransformFinalBlock(array3, 0, 0);
					hash = sHA2.Hash;
				}
				if (length2 != array.Length || !Same(hash, array2))
				{
					throw new IOException("The backup copy read back from disk does not match the save; it was discarded.");
				}
				File.Move(text, destinationPath);
				return Hex(array2);
			}
			catch
			{
				DeleteQuietly(text);
				throw;
			}
		}

		internal static long RequiredFreeBytes(long saveBytes)
		{
			return Math.Max(0L, saveBytes) * 4 + 268435456;
		}

		private static void EnsureFreeSpace(string directory, long saveBytes)
		{
			long availableFreeSpace;
			try
			{
				string pathRoot = Path.GetPathRoot(Path.GetFullPath(directory));
				if (string.IsNullOrEmpty(pathRoot))
				{
					return;
				}
				availableFreeSpace = new DriveInfo(pathRoot).AvailableFreeSpace;
			}
			catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException || ex is NotSupportedException || ex is SecurityException)
			{
				return;
			}
			long num = RequiredFreeBytes(saveBytes);
			if (availableFreeSpace < num)
			{
				throw new IOException($"Only {availableFreeSpace / 1048576} MB of disk space is free; a backup is skipped below " + $"{num / 1048576} MB so the save itself keeps room.");
			}
		}

		internal static void DeleteQuietly(string path)
		{
			try
			{
				File.Delete(path);
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
			{
			}
		}

		private static bool Same(byte[] a, byte[] b)
		{
			if (a == null || b == null || a.Length != b.Length)
			{
				return false;
			}
			for (int i = 0; i < a.Length; i++)
			{
				if (a[i] != b[i])
				{
					return false;
				}
			}
			return true;
		}

		private static string Hex(byte[] bytes)
		{
			return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
		}
	}
}
