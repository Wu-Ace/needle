using System;
using System.IO;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class LegacyProductDataMigration
	{
		private const string LegacyCompanyName = "Overstacked";

		private static readonly string[] LegacyProductNames = new string[3] { "Needle in a Haystack", "Needle in a Haystack", "Overstacked" };

		public static void ImportFileIfNeeded(string fileName)
		{
			if (global::RecoveryIsolation.Enabled) return;
			string fileName2 = Path.GetFileName(fileName);
			if (string.IsNullOrWhiteSpace(fileName2))
			{
				return;
			}
			string text = Path.Combine(global::RecoveryIsolation.PersistentDataPath, fileName2);
			if (File.Exists(text))
			{
				return;
			}
			try
			{
				DirectoryInfo directoryInfo = Directory.GetParent(global::RecoveryIsolation.PersistentDataPath)?.Parent;
				if (directoryInfo == null)
				{
					return;
				}
				string[] legacyProductNames = LegacyProductNames;
				foreach (string path in legacyProductNames)
				{
					string text2 = Path.Combine(directoryInfo.FullName, "Overstacked", path);
					if (!PathsEqual(text2, global::RecoveryIsolation.PersistentDataPath))
					{
						string text3 = Path.Combine(text2, fileName2);
						if (File.Exists(text3))
						{
							Directory.CreateDirectory(global::RecoveryIsolation.PersistentDataPath);
							CopyCandidateIfMissing(text3, text);
							CopyCandidateIfMissing(text3 + ".bak", text + ".bak");
							CopyCandidateIfMissing(text3 + ".tmp", text + ".tmp");
							Debug.Log("[Save Migration] Imported '" + fileName2 + "' from the previous product path.");
							break;
						}
					}
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
			{
				Debug.LogWarning("[Save Migration] Could not import '" + fileName2 + "': " + ex.Message);
			}
		}

		private static void CopyCandidateIfMissing(string source, string destination)
		{
			if (File.Exists(source) && !File.Exists(destination))
			{
				File.Copy(source, destination, overwrite: false);
			}
		}

		private static bool PathsEqual(string left, string right)
		{
			return string.Equals(Path.GetFullPath(left).TrimEnd(Path.DirectorySeparatorChar), Path.GetFullPath(right).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);
		}
	}
}
