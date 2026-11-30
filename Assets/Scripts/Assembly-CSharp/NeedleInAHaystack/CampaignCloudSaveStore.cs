using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal sealed class CampaignCloudSaveStore : ICampaignSaveSlotsStore, ICampaignSaveSlotsPreservation, ICampaignSaveBackupSource
	{
		[Serializable]
		private sealed class SyncReceipt
		{
			public int version = 1;

			public string cloudHash;

			public string localHash;
		}

		private sealed class Upload
		{
			public long generation;

			public string hash;

			public byte[] bytes;
		}

		internal const int MaximumCloudBytes = 100663296;

		internal const int MaximumJsonBytes = 268435456;

		internal const double GameplayUploadSeconds = 300.0;

		private readonly JsonCampaignSaveSlotsStore local;

		private readonly ICampaignCloudStorage cloud;

		private readonly object gate = new object();

		private readonly string receiptPath;

		private SyncReceipt receipt;

		private CampaignSaveSlotsData conflictRemote;

		private Task<Upload> preparing;

		private Task<bool> writing;

		private Upload uploading;

		private long generation;

		private long acknowledgedGeneration = -1L;

		private bool reconciled;

		private bool protectedCloud;

		private bool restoredBeforeReconcile;

		private double nextAttempt;

		private double nextUploadAt;

		public string LastIssue { get; private set; }

		public bool HasConflict => conflictRemote != null;

		public string LocalPath => local.FilePath;

		internal JsonCampaignSaveSlotsStore LocalCheckpoints => local;

		public string BackupFolder => local.BackupFolder;

		public CampaignCloudSaveStore(string path, ICampaignCloudStorage storage)
			: this(path, storage, keepBackups: false)
		{
		}

		public CampaignCloudSaveStore(string path, ICampaignCloudStorage storage, bool keepBackups)
		{
			local = new JsonCampaignSaveSlotsStore(path, keepBackups);
			cloud = storage ?? throw new ArgumentNullException("storage");
			receiptPath = path + ".cloud-receipt.json";
			if (!File.Exists(receiptPath))
			{
				return;
			}
			try
			{
				receipt = JsonUtility.FromJson<SyncReceipt>(File.ReadAllText(receiptPath));
				if (receipt == null || receipt.version != 1)
				{
					Protect("Unsupported Cloud sync receipt.");
				}
			}
			catch (Exception ex) when (Recoverable(ex))
			{
				Protect(ex.Message);
			}
		}

		public CampaignSaveSlotsData Load()
		{
			lock (gate)
			{
				CampaignSaveSlotsData restored;
				try
				{
					restored = local.Load();
				}
				catch (InvalidDataException unreadable)
				{
					if (!TryRestoreFromCloud(unreadable, out restored))
					{
						throw;
					}
				}
				if (!reconciled && local.RestoredBackupPath != null)
				{
					restoredBeforeReconcile = true;
				}
				Validate(restored);
				if (!reconciled && !protectedCloud && cloud.Available)
				{
					try
					{
						restored = Reconcile(restored);
					}
					catch (Exception ex) when (Recoverable(ex))
					{
						if (ex is InvalidDataException)
						{
							Protect(ex.Message);
						}
						else
						{
							string text = "Cloud read will retry: " + ex.Message;
							if (text != LastIssue)
							{
								Debug.LogWarning("[CampaignCloudSaveStore] " + text);
							}
							LastIssue = text;
						}
					}
				}
				return restored;
			}
		}

		public void Save(CampaignSaveSlotsData data)
		{
			lock (gate)
			{
				Validate(data);
				local.Save(data);
				generation++;
			}
		}

		private bool TryRestoreFromCloud(InvalidDataException unreadable, out CampaignSaveSlotsData restored)
		{
			restored = null;
			if (protectedCloud || !cloud.Available)
			{
				return false;
			}
			CampaignSaveSlotsData campaignSaveSlotsData;
			try
			{
				byte[] array = cloud.Read();
				if (array == null)
				{
					return false;
				}
				campaignSaveSlotsData = Decode(array);
				Validate(campaignSaveSlotsData);
			}
			catch (Exception ex) when (Recoverable(ex) || ex is InvalidDataException)
			{
				Debug.LogWarning("[CampaignCloudSaveStore] The local save could not be read and the Steam Cloud copy could not be used either: " + ex.Message);
				return false;
			}
			if (campaignSaveSlotsData == null)
			{
				return false;
			}
			string text;
			try
			{
				text = local.SetAsideUnreadable("unreadable");
				local.Save(campaignSaveSlotsData);
				restored = local.Load();
			}
			catch (Exception ex2) when (Recoverable(ex2) || ex2 is InvalidDataException)
			{
				Debug.LogWarning("[CampaignCloudSaveStore] Restoring the Steam Cloud copy failed: " + ex2.Message);
				restored = null;
				return false;
			}
			RecordReceipt(Hash(campaignSaveSlotsData), Hash(restored));
			acknowledgedGeneration = generation;
			reconciled = true;
			LastIssue = "The local save could not be read; restored the Steam Cloud copy.";
			Debug.LogWarning("[CampaignCloudSaveStore] No copy of the local save could be read (" + unreadable.Message + "); restored the Steam Cloud copy. The unreadable files were kept" + ((text != null) ? (" (" + Path.GetFileName(text) + ").") : "."));
			return true;
		}

		public string PreserveCopy(string reason)
		{
			lock (gate)
			{
				return local.PreserveCopy(reason);
			}
		}

		public bool TryGetRestoredBackup(out string path, out DateTime utc)
		{
			return local.TryGetRestoredBackup(out path, out utc);
		}

		public string BackupBeforeRewrite(string reason)
		{
			lock (gate)
			{
				return local.BackupBeforeRewrite(reason);
			}
		}

		public void Delete()
		{
			Save(new CampaignSaveSlotsData());
		}

		private CampaignSaveSlotsData Reconcile(CampaignSaveSlotsData data)
		{
			byte[] array = cloud.Read();
			if (array == null)
			{
				reconciled = true;
				return data;
			}
			CampaignSaveSlotsData campaignSaveSlotsData = Decode(array);
			string text = Hash(campaignSaveSlotsData);
			string text2 = Hash(data);
			if (text == text2 || (receipt != null && text == receipt.cloudHash && text2 == receipt.localHash))
			{
				RecordReceipt(text, text2);
				acknowledgedGeneration = generation;
				Debug.Log("[CampaignCloudSaveStore] Steam Cloud save matches this PC.");
			}
			else if (data == null || (receipt != null && text2 == receipt.localHash))
			{
				Preserve(data);
				local.BackupBeforeRewrite("Steam Cloud adoption");
				local.Save(campaignSaveSlotsData);
				data = campaignSaveSlotsData;
				RecordReceipt(text, Hash(data));
				acknowledgedGeneration = generation;
				Debug.Log("[CampaignCloudSaveStore] Adopted the newer Steam Cloud save; this PC's copy is kept in CloudRecovery.");
			}
			else if (receipt == null || text != receipt.cloudHash || restoredBeforeReconcile)
			{
				conflictRemote = campaignSaveSlotsData;
				LastIssue = "Cloud and local saves have diverged; both copies are retained.";
				Debug.LogWarning("[CampaignCloudSaveStore] " + LastIssue);
			}
			reconciled = true;
			restoredBeforeReconcile = false;
			return data;
		}

		public bool ResolveConflict(bool useCloud)
		{
			lock (gate)
			{
				if (conflictRemote == null || preparing != null || writing != null)
				{
					return false;
				}
				CampaignSaveSlotsData data = local.Load();
				Validate(data);
				Preserve(data);
				Preserve(conflictRemote);
				if (useCloud)
				{
					local.BackupBeforeRewrite("Steam Cloud choice");
					local.Save(conflictRemote);
				}
				RecordReceipt(Hash(conflictRemote), Hash(local.Load()));
				conflictRemote = null;
				generation++;
				acknowledgedGeneration = -1L;
				nextAttempt = 0.0;
				LastIssue = null;
				return true;
			}
		}

		public string LastPlayed(bool remote)
		{
			lock (gate)
			{
				CampaignSaveSlotsData campaignSaveSlotsData = (remote ? conflictRemote : local.Load());
				DateTime dateTime = DateTime.MinValue;
				if (campaignSaveSlotsData?.slots != null)
				{
					foreach (CampaignSaveData slot in campaignSaveSlotsData.slots)
					{
						if (slot != null && slot.occupied && DateTime.TryParse(slot.lastPlayedUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var result) && result > dateTime)
						{
							dateTime = result;
						}
					}
				}
				return (dateTime == DateTime.MinValue) ? "—" : dateTime.ToLocalTime().ToString("g");
			}
		}

		public bool Tick(double now)
		{
			if (protectedCloud || HasConflict || !cloud.Available)
			{
				return false;
			}
			try
			{
				if (writing != null)
				{
					if (!writing.IsCompleted)
					{
						return false;
					}
					bool result = writing.GetAwaiter().GetResult();
					writing = null;
					if (result)
					{
						lock (gate)
						{
							RecordReceipt(uploading.hash, uploading.hash);
							acknowledgedGeneration = uploading.generation;
						}
						LastIssue = null;
					}
					else
					{
						LastIssue = "Steam Cloud write will retry; local save is safe.";
					}
					uploading = null;
					nextAttempt = now + (double)(result ? 10 : 30);
				}
				if (preparing != null)
				{
					if (!preparing.IsCompleted)
					{
						return false;
					}
					uploading = preparing.GetAwaiter().GetResult();
					preparing = null;
					if (uploading != null)
					{
						writing = cloud.WriteAsync(uploading.bytes);
					}
					return false;
				}
				if (now < nextAttempt)
				{
					return false;
				}
				nextAttempt = now + 10.0;
				if (!reconciled)
				{
					return true;
				}
				if (generation != acknowledgedGeneration && now >= nextUploadAt)
				{
					nextUploadAt = now + 300.0;
					preparing = Task.Run((Func<Upload>)PrepareUpload);
				}
			}
			catch (Exception ex) when (Recoverable(ex))
			{
				preparing = null;
				writing = null;
				uploading = null;
				LastIssue = "Steam Cloud sync will retry: " + ex.Message;
				nextAttempt = now + 30.0;
			}
			return false;
		}

		public void FlushOnShutdown()
		{
			if (!reconciled || protectedCloud || HasConflict || !cloud.Available)
			{
				return;
			}
			try
			{
				if (writing != null && !writing.IsCompleted)
				{
					return;
				}
				Upload upload = PrepareUpload();
				if (upload != null && cloud.WriteOnShutdown(upload.bytes))
				{
					lock (gate)
					{
						RecordReceipt(upload.hash, upload.hash);
					}
					acknowledgedGeneration = upload.generation;
				}
			}
			catch (Exception ex) when (Recoverable(ex))
			{
				LastIssue = "Local save retained: " + ex.Message;
			}
		}

		private Upload PrepareUpload()
		{
			lock (gate)
			{
				CampaignSaveSlotsData campaignSaveSlotsData = local.Load();
				if (campaignSaveSlotsData == null)
				{
					return null;
				}
				Validate(campaignSaveSlotsData);
				byte[] json = SerializedJson(campaignSaveSlotsData);
				return new Upload
				{
					generation = generation,
					hash = HashOf(json),
					bytes = Compress(json)
				};
			}
		}

		private void RecordReceipt(string remoteHash, string localHash)
		{
			SyncReceipt obj = new SyncReceipt
			{
				cloudHash = remoteHash,
				localHash = localHash
			};
			WriteAtomic(receiptPath, Encoding.UTF8.GetBytes(JsonUtility.ToJson(obj)));
			receipt = obj;
		}

		private void Preserve(CampaignSaveSlotsData data)
		{
			if (data != null)
			{
				string path = Path.Combine(Path.GetDirectoryName(local.FilePath), "CloudRecovery", Hash(data) + ".json");
				if (!File.Exists(path))
				{
					WriteAtomic(path, Encoding.UTF8.GetBytes(JsonUtility.ToJson(HiddenStrandPacking.ForWrite(data))));
				}
			}
		}

		private void Protect(string message)
		{
			protectedCloud = true;
			LastIssue = "Cloud data preserved: " + message;
			Debug.LogWarning("[CampaignCloudSaveStore] " + LastIssue);
		}

		internal static bool Recoverable(Exception e)
		{
			if (!(e is IOException) && !(e is UnauthorizedAccessException) && !(e is ArgumentException) && !(e is InvalidOperationException))
			{
				return e is ExternalException;
			}
			return true;
		}

		internal static void Validate(CampaignSaveSlotsData data)
		{
			if (data == null)
			{
				return;
			}
			if (data.formatVersion < 1 || data.formatVersion > 5 || data.slots == null || data.slots.Count > 50)
			{
				throw new InvalidDataException("Unsupported campaign save format; original retained.");
			}
			foreach (CampaignSaveData slot in data.slots)
			{
				if (slot != null && (slot.formatVersion < 1 || slot.formatVersion > 5 || (slot.needleRun != null && slot.needleRun.schemaVersion > 10)))
				{
					throw new InvalidDataException("Unsupported campaign slot format; original retained.");
				}
			}
		}

		internal static byte[] Encode(CampaignSaveSlotsData data)
		{
			Validate(data);
			return Compress(SerializedJson(data));
		}

		private static byte[] SerializedJson(CampaignSaveSlotsData data)
		{
			return Encoding.UTF8.GetBytes(JsonUtility.ToJson(HiddenStrandPacking.ForWrite(data)));
		}

		private static string HashOf(byte[] json)
		{
			using SHA256 sHA = SHA256.Create();
			return BitConverter.ToString(sHA.ComputeHash(json)).Replace("-", "").ToLowerInvariant();
		}

		private static byte[] Compress(byte[] json)
		{
			if (json.Length > 268435456)
			{
				throw new InvalidDataException("Save exceeds Cloud payload limit.");
			}
			using MemoryStream memoryStream = new MemoryStream();
			using (GZipStream gZipStream = new GZipStream(memoryStream, System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true))
			{
				gZipStream.Write(json, 0, json.Length);
			}
			if (memoryStream.Length > 100663296)
			{
				throw new InvalidDataException("Compressed save exceeds Steam Cloud limit.");
			}
			return memoryStream.ToArray();
		}

		internal static CampaignSaveSlotsData Decode(byte[] bytes)
		{
			if (bytes == null || bytes.Length == 0 || bytes.Length > 100663296)
			{
				throw new InvalidDataException("Invalid Cloud save length.");
			}
			using MemoryStream stream = new MemoryStream(bytes);
			using GZipStream gZipStream = new GZipStream(stream, CompressionMode.Decompress);
			using MemoryStream memoryStream = new MemoryStream();
			byte[] array = new byte[8192];
			int num;
			while ((num = gZipStream.Read(array, 0, array.Length)) > 0)
			{
				if (memoryStream.Length + num > 268435456)
				{
					throw new InvalidDataException("Cloud save expands beyond its limit.");
				}
				memoryStream.Write(array, 0, num);
			}
			string text = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(memoryStream.ToArray());
			if (!text.Contains("\"slots\"") || !text.Contains("\"formatVersion\""))
			{
				throw new InvalidDataException("Cloud file is not a campaign save.");
			}
			CampaignSaveSlotsData campaignSaveSlotsData = new CampaignSaveSlotsData
			{
				formatVersion = 0,
				slots = null
			};
			JsonUtility.FromJsonOverwrite(text, campaignSaveSlotsData);
			HiddenStrandPacking.AfterRead(campaignSaveSlotsData);
			Validate(campaignSaveSlotsData);
			return campaignSaveSlotsData;
		}

		internal static string Hash(CampaignSaveSlotsData data)
		{
			if (data != null)
			{
				return HashOf(SerializedJson(data));
			}
			return null;
		}

		internal static void WriteAtomic(string path, byte[] bytes)
		{
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			string text = path + ".tmp";
			using (FileStream fileStream = new FileStream(text, FileMode.Create, FileAccess.Write, FileShare.None))
			{
				fileStream.Write(bytes, 0, bytes.Length);
				fileStream.Flush(flushToDisk: true);
			}
			if (File.Exists(path))
			{
				File.Replace(text, path, path + ".bak", ignoreMetadataErrors: true);
			}
			else
			{
				File.Move(text, path);
			}
		}
	}
}
