using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace NeedleInAHaystack
{
	public static class CampaignSaveBackupPolicy
	{
		public readonly struct Entry
		{
			public string Name { get; }

			public DateTime Utc { get; }

			public long Bytes { get; }

			public Entry(string name, DateTime utc, long bytes)
			{
				Name = name;
				Utc = utc;
				Bytes = bytes;
			}
		}

		public const string FolderName = "Backups";

		public const string StampFormat = "yyyyMMdd-HHmmss";

		public const string PartialSuffix = ".partial";

		public const int RecentCount = 10;

		public const int DailyDays = 7;

		public const long MaximumTotalBytes = 524288000L;

		public const double PeriodicSeconds = 1800.0;

		public const double RetrySeconds = 300.0;

		public const string RestoredNotice = "Your save file could not be read, so it was restored from the backup of {0}. The damaged file was kept.";

		public static string FolderFor(string saveFilePath)
		{
			return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(saveFilePath)) ?? string.Empty, "Backups");
		}

		public static string FileName(string saveFileName, DateTime utc)
		{
			string fileName = Path.GetFileName(saveFileName ?? string.Empty);
			return Path.GetFileNameWithoutExtension(fileName) + "-" + utc.ToUniversalTime().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + Path.GetExtension(fileName);
		}

		public static bool TryParse(string backupFileName, string saveFileName, out DateTime utc)
		{
			utc = default;
			string fileName = Path.GetFileName(saveFileName ?? string.Empty);
			string text = Path.GetFileNameWithoutExtension(fileName) + "-";
			string extension = Path.GetExtension(fileName);
			if (backupFileName == null || text.Length < 2 || backupFileName.Length != text.Length + "yyyyMMdd-HHmmss".Length + extension.Length || !backupFileName.StartsWith(text, StringComparison.OrdinalIgnoreCase) || !backupFileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
			return DateTime.TryParseExact(backupFileName.Substring(text.Length, "yyyyMMdd-HHmmss".Length), "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out utc);
		}

		public static List<string> SelectForRemoval(IReadOnlyList<Entry> entries, DateTime nowUtc, string keepName = null, long maximumTotalBytes = 524288000L)
		{
			List<string> list = new List<string>();
			if (entries == null || entries.Count == 0)
			{
				return list;
			}
			List<Entry> list2 = new List<Entry>(entries);
			list2.Sort((Entry a, Entry b) => (!(a.Utc != b.Utc)) ? string.CompareOrdinal(b.Name, a.Name) : b.Utc.CompareTo(a.Utc));
			bool[] array = new bool[list2.Count];
			for (int num = 0; num < list2.Count && num < 10; num++)
			{
				array[num] = true;
			}
			DateTime date = nowUtc.ToUniversalTime().Date;
			DateTime dateTime = date.AddDays(-6.0);
			HashSet<DateTime> hashSet = new HashSet<DateTime>();
			for (int num2 = 0; num2 < list2.Count; num2++)
			{
				DateTime date2 = list2[num2].Utc.Date;
				if (date2 >= dateTime && date2 <= date && hashSet.Add(date2))
				{
					array[num2] = true;
				}
			}
			int num3 = -1;
			if (!string.IsNullOrEmpty(keepName))
			{
				for (int num4 = 0; num4 < list2.Count; num4++)
				{
					if (string.Equals(list2[num4].Name, keepName, StringComparison.OrdinalIgnoreCase))
					{
						array[num4] = true;
						num3 = num4;
					}
				}
			}
			long num5 = 0L;
			for (int num6 = 0; num6 < list2.Count; num6++)
			{
				if (array[num6])
				{
					num5 += Math.Max(0L, list2[num6].Bytes);
				}
			}
			int num7 = list2.Count - 1;
			while (num7 > 0 && num5 > maximumTotalBytes)
			{
				if (array[num7] && num7 != num3)
				{
					array[num7] = false;
					num5 -= Math.Max(0L, list2[num7].Bytes);
				}
				num7--;
			}
			for (int num8 = 0; num8 < list2.Count; num8++)
			{
				if (!array[num8])
				{
					list.Add(list2[num8].Name);
				}
			}
			return list;
		}
	}
}
