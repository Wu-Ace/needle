using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace NeedleInAHaystack
{
	public sealed class CampaignSaveBackups
	{
		private static readonly TimeSpan WriteWaitLimit = TimeSpan.FromSeconds(30.0);

		private static readonly TimeSpan StalePartialAge = TimeSpan.FromHours(1.0);

		private readonly object gate = new object();

		private readonly object copyGate = new object();

		private readonly Func<DateTime> utcNow;

		private readonly Func<double> clockSeconds;

		private readonly string saveFileName;

		private Task running;

		private Task sessionStart;

		private bool sessionStartDone;

		private bool writesStarted;

		private double nextPeriodicAt;

		private long commits;

		private long backedUpCommit = -1L;

		private string lastIssue;

		public string SaveFilePath { get; }

		public string Folder { get; }

		public string LastBackupPath { get; private set; }

		public CampaignSaveBackups(string saveFilePath)
			: this(saveFilePath, null, null)
		{
		}

		internal CampaignSaveBackups(string saveFilePath, Func<DateTime> utcNow, Func<double> clockSeconds)
		{
			if (string.IsNullOrWhiteSpace(saveFilePath))
			{
				throw new ArgumentException("Save path is empty.", "saveFilePath");
			}
			SaveFilePath = Path.GetFullPath(saveFilePath);
			saveFileName = Path.GetFileName(SaveFilePath);
			Folder = CampaignSaveBackupPolicy.FolderFor(SaveFilePath);
			this.utcNow = utcNow ?? ((Func<DateTime>)(() => DateTime.UtcNow));
			if (clockSeconds == null)
			{
				Stopwatch watch = Stopwatch.StartNew();
				clockSeconds = () => watch.Elapsed.TotalSeconds;
			}
			this.clockSeconds = clockSeconds;
			nextPeriodicAt = this.clockSeconds() + 1800.0;
		}

		internal void BeginSessionBackup(string loadedPath)
		{
			if (string.IsNullOrEmpty(loadedPath))
			{
				return;
			}
			lock (gate)
			{
				if (!sessionStartDone && !writesStarted)
				{
					sessionStartDone = true;
					running = (sessionStart = Task.Run(() => {
						// Entering the farm commits menu state and rotates .bak before the world
						// can validate the pile. Keep that previous checkpoint available too.
						string previous = SaveFilePath + ".bak";
						if (string.Equals(loadedPath, SaveFilePath, StringComparison.OrdinalIgnoreCase) && File.Exists(previous))
						{
							var archived = NewestFirst();
							if (archived.Count == 0 || File.GetLastWriteTimeUtc(previous) > File.GetLastWriteTimeUtc(archived[0]))
								TakeBackup(previous, "previous checkpoint", -1L);
						}
						TakeBackup(loadedPath, "session start", 0L);
					}));
				}
			}
		}

		internal void BeforeWrite()
		{
			Task pending;
			lock (gate)
			{
				writesStarted = true;
				pending = sessionStart;
				sessionStart = null;
			}
			Wait(pending);
		}

		internal void AfterCommit()
		{
			lock (gate)
			{
				commits++;
				double num = clockSeconds();
				if (!(num < nextPeriodicAt) && (running == null || running.IsCompleted))
				{
					nextPeriodicAt = num + 1800.0;
					long commit = commits;
					running = Task.Run(() => TakeBackup(SaveFilePath, "periodic", commit));
				}
			}
		}

		internal string BackupNow(string reason)
		{
			Task pending;
			lock (gate)
			{
				pending = running;
			}
			Wait(pending);
			lock (copyGate)
			{
				lock (gate)
				{
					if (backedUpCommit == commits && LastBackupPath != null && File.Exists(LastBackupPath))
					{
						return LastBackupPath;
					}
				}
				return TakeBackup(SaveFilePath, reason, commits);
			}
		}

		internal List<string> NewestFirst()
		{
			List<(DateTime, string)> list = new List<(DateTime, string)>();
			string[] array = ListFolder();
			foreach (string text in array)
			{
				if (CampaignSaveBackupPolicy.TryParse(Path.GetFileName(text), saveFileName, out var utc))
				{
					list.Add((utc, text));
				}
			}
			list.Sort(((DateTime Utc, string Path) a, (DateTime Utc, string Path) b) => (!(a.Utc != b.Utc)) ? string.CompareOrdinal(b.Path, a.Path) : b.Utc.CompareTo(a.Utc));
			List<string> list2 = new List<string>(list.Count);
			foreach (var item in list)
			{
				list2.Add(item.Item2);
			}
			return list2;
		}

		internal bool TryGetTime(string backupPath, out DateTime utc)
		{
			return CampaignSaveBackupPolicy.TryParse(Path.GetFileName(backupPath ?? string.Empty), saveFileName, out utc);
		}

		internal bool WaitForIdle(int milliseconds)
		{
			Task task;
			lock (gate)
			{
				task = running;
			}
			try
			{
				return task?.Wait(milliseconds) ?? true;
			}
			catch (AggregateException)
			{
				return true;
			}
		}

		private static void Wait(Task pending)
		{
			if (pending == null || pending.IsCompleted)
			{
				return;
			}
			try
			{
				pending.Wait(WriteWaitLimit);
			}
			catch (AggregateException)
			{
			}
		}

		private string TakeBackup(string sourcePath, string reason, long commit)
		{
			lock (copyGate)
			{
				try
				{
					if (!File.Exists(sourcePath))
					{
						return null;
					}
					string text = FreeName();
					string text2 = CampaignSaveBackupFiles.CopyVerified(sourcePath, text);
					lock (gate)
					{
						backedUpCommit = Math.Max(backedUpCommit, commit);
						LastBackupPath = text;
						nextPeriodicAt = clockSeconds() + 1800.0;
						lastIssue = null;
					}
					long length = new FileInfo(text).Length;
					UnityEngine.Debug.Log("[CampaignSaveBackups] " + reason + ": kept " + Path.GetFileName(text) + " " + $"({length:N0} bytes, SHA-256 {text2.Substring(0, 16)}) in {Folder}");
					ApplyRetention(Path.GetFileName(text));
					return text;
				}
				catch (Exception ex)
				{
					string text3 = "[CampaignSaveBackups] " + reason + " backup of " + Path.GetFileName(sourcePath) + " was not made: " + ex.Message;
					bool flag;
					lock (gate)
					{
						nextPeriodicAt = clockSeconds() + 300.0;
						flag = text3 == lastIssue;
						lastIssue = text3;
					}
					if (!flag)
					{
						UnityEngine.Debug.LogWarning(text3);
					}
					return null;
				}
			}
		}

		private string FreeName()
		{
			DateTime dateTime = utcNow();
			for (int i = 0; i < 60; i++)
			{
				string text = Path.Combine(Folder, CampaignSaveBackupPolicy.FileName(saveFileName, dateTime.AddSeconds(i)));
				if (!File.Exists(text))
				{
					return text;
				}
			}
			throw new IOException("No free backup name is left for this minute.");
		}

		private void ApplyRetention(string keepName)
		{
			List<CampaignSaveBackupPolicy.Entry> list = new List<CampaignSaveBackupPolicy.Entry>();
			string[] array = ListFolder();
			foreach (string text in array)
			{
				string fileName = Path.GetFileName(text);
				if (CampaignSaveBackupPolicy.TryParse(fileName, saveFileName, out var utc))
				{
					long length;
					try
					{
						length = new FileInfo(text).Length;
					}
					catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
					{
						continue;
					}
					list.Add(new CampaignSaveBackupPolicy.Entry(fileName, utc, length));
				}
				else if (IsStalePartial(text))
				{
					CampaignSaveBackupFiles.DeleteQuietly(text);
				}
			}
			foreach (string item in CampaignSaveBackupPolicy.SelectForRemoval(list, utcNow(), keepName, 524288000L))
			{
				try
				{
					File.Delete(Path.Combine(Folder, item));
				}
				catch (Exception ex2) when (ex2 is IOException || ex2 is UnauthorizedAccessException)
				{
					UnityEngine.Debug.LogWarning("[CampaignSaveBackups] Old backup " + item + " could not be removed: " + ex2.Message);
				}
			}
		}

		private bool IsStalePartial(string path)
		{
			string fileName = Path.GetFileName(path);
			if (!fileName.EndsWith(".partial", StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
			string text = fileName.Substring(0, fileName.Length - ".partial".Length);
			int num = text.LastIndexOf('.');
			if (num <= 0 || text.Length - num - 1 != 8 || !CampaignSaveBackupPolicy.TryParse(text.Substring(0, num), saveFileName, out var _))
			{
				return false;
			}
			try
			{
				return utcNow() - File.GetLastWriteTimeUtc(path) > StalePartialAge;
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				return false;
			}
		}

		private string[] ListFolder()
		{
			try
			{
				return Directory.Exists(Folder) ? Directory.GetFiles(Folder) : Array.Empty<string>();
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				UnityEngine.Debug.LogWarning("[CampaignSaveBackups] " + Folder + " could not be listed: " + ex.Message);
				return Array.Empty<string>();
			}
		}
	}
}
