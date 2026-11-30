using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace NeedleInAHaystack
{
	public sealed class AchievementProgress
	{
		private readonly Dictionary<string, AchievementRecord> records = new Dictionary<string, AchievementRecord>(StringComparer.Ordinal);

		public string AccountId { get; }

		public bool Dirty { get; private set; }

		public bool ReadOnly { get; private set; }

		public int Count => records.Count;

		public string[] Pending => (from r in records.Values
			where r.pendingUpload
			select r.apiName).ToArray();

		public bool Has(string apiName)
		{
			if (apiName != null)
			{
				return records.ContainsKey(apiName);
			}
			return false;
		}

		public long UnlockedAt(string apiName)
		{
			if (!records.TryGetValue(apiName, out var value))
			{
				return 0L;
			}
			return value.unlockedAt;
		}

		public AchievementProgress(string accountId)
		{
			AccountId = accountId ?? throw new ArgumentNullException("accountId");
		}

		internal void ProtectUnreadableData()
		{
			ReadOnly = true;
		}

		public bool Unlock(string apiName, long unixSeconds, bool upload = true)
		{
			if (ReadOnly || !NeedleAchievementCatalog.TryGet(apiName, out var _) || Has(apiName))
			{
				return false;
			}
			records.Add(apiName, new AchievementRecord
			{
				apiName = apiName,
				unlockedAt = Math.Max(1L, unixSeconds),
				pendingUpload = upload
			});
			Dirty = true;
			return true;
		}

		public void ConfirmUploaded(IEnumerable<string> apiNames)
		{
			foreach (string apiName in apiNames)
			{
				if (records.TryGetValue(apiName, out var value) && value.pendingUpload)
				{
					value.pendingUpload = false;
					Dirty = true;
				}
			}
		}

		public void ImportSteamUnlock(string apiName, long unixSeconds)
		{
			Unlock(apiName, unixSeconds, upload: false);
		}

		public string ToJson()
		{
			return JsonUtility.ToJson(new AchievementProgressSave
			{
				accountId = AccountId,
				achievements = records.Values.OrderBy((AchievementRecord r) => r.apiName, StringComparer.Ordinal).ToArray()
			}, prettyPrint: true);
		}

		public bool TryLoadJson(string json, out string error)
		{
			error = null;
			try
			{
				AchievementProgressSave achievementProgressSave = JsonUtility.FromJson<AchievementProgressSave>(json);
				if (achievementProgressSave == null || achievementProgressSave.accountId != AccountId)
				{
					throw new InvalidDataException("Achievement account does not match.");
				}
				if (achievementProgressSave.version != 1)
				{
					ReadOnly = true;
					throw new InvalidDataException("Unsupported achievement save version; original file retained.");
				}
				Dictionary<string, AchievementRecord> dictionary = new Dictionary<string, AchievementRecord>(StringComparer.Ordinal);
				AchievementRecord[] array = achievementProgressSave.achievements ?? Array.Empty<AchievementRecord>();
				foreach (AchievementRecord achievementRecord in array)
				{
					if (achievementRecord == null || string.IsNullOrEmpty(achievementRecord.apiName) || !achievementRecord.apiName.StartsWith("ACH_", StringComparison.Ordinal) || achievementRecord.apiName.Length > 96 || achievementRecord.unlockedAt <= 0)
					{
						throw new InvalidDataException("Invalid achievement record.");
					}
					if (dictionary.TryGetValue(achievementRecord.apiName, out var value))
					{
						value.unlockedAt = Math.Min(value.unlockedAt, achievementRecord.unlockedAt);
						value.pendingUpload |= achievementRecord.pendingUpload;
					}
					else
					{
						dictionary.Add(achievementRecord.apiName, achievementRecord);
					}
				}
				records.Clear();
				foreach (KeyValuePair<string, AchievementRecord> item in dictionary)
				{
					records.Add(item.Key, item.Value);
				}
				Dirty = false;
				return true;
			}
			catch (Exception ex) when (ex is ArgumentException || ex is InvalidDataException)
			{
				error = ex.Message;
				return false;
			}
		}

		public bool TrySave(string path, out string error)
		{
			error = null;
			if (ReadOnly)
			{
				error = "Newer achievement data is read-only.";
				return false;
			}
			try
			{
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				string text = path + ".tmp";
				byte[] bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(ToJson());
				using (FileStream fileStream = new FileStream(text, FileMode.Create, FileAccess.Write, FileShare.None))
				{
					fileStream.Write(bytes, 0, bytes.Length);
					fileStream.Flush(flushToDisk: true);
				}
				if (File.Exists(path))
				{
					File.Replace(text, path, path + ".bak");
				}
				else
				{
					File.Move(text, path);
				}
				Dirty = false;
				return true;
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				error = ex.Message;
				return false;
			}
		}
	}
}
