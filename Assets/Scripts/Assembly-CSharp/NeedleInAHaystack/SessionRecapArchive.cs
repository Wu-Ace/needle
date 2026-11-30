using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class SessionRecapArchive
	{
		[Serializable]
		public sealed class Card
		{
			public int moment;

			public string text;

			public bool photo;
		}

		[Serializable]
		public sealed class Record
		{
			public int version = 1;

			public string title;

			public string thanks;

			public string placeholder;

			public string videoPath;

			public Card[] cards;
		}

		private static readonly Dictionary<string, Record> Cache = new Dictionary<string, Record>();

		internal static string VideosFolderOverride;

		public static string Root => Path.Combine(global::RecoveryIsolation.PersistentDataPath, "CompletedRecaps");

		public static string VideosFolder
		{
			get
			{
				if (!string.IsNullOrEmpty(VideosFolderOverride))
				{
					return VideosFolderOverride;
				}
				string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
				return Path.Combine(string.IsNullOrWhiteSpace(folderPath) ? global::RecoveryIsolation.PersistentDataPath : folderPath, "Needle in a Haystack");
			}
		}

		public static string Key(int slotIndex, int runSeed)
		{
			string text = (slotIndex + 1).ToString();
			uint num = (uint)runSeed;
			return "slot_" + text + "_" + num.ToString("x8");
		}

		public static string Key(CampaignSlotSummary slot)
		{
			return Key(slot.SlotIndex, slot.FirstClearRunSeed);
		}

		public static string CurrentHostKey()
		{
			CampaignProgressService instance = CampaignProgressService.Instance;
			if (instance == null || instance.IsTransientSmokeRun || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer || !instance.HasSelectedSlot)
			{
				return null;
			}
			CampaignSlotSummary slotSummary = instance.GetSlotSummary(instance.SelectedSlotIndex);
			if (!slotSummary.Occupied)
			{
				return null;
			}
			return Key(slotSummary);
		}

		public static Record Read(string key)
		{
			if (!ValidKey(key))
			{
				return null;
			}
			if (Cache.TryGetValue(key, out var value))
			{
				return value;
			}
			try
			{
				string text = Path.Combine(Root, key, "recap.json");
				if (!File.Exists(text) || new FileInfo(text).Length > 131072)
				{
					return null;
				}
				Record record = JsonUtility.FromJson<Record>(File.ReadAllText(text));
				if (record == null || record.version != 1 || record.cards == null || record.cards.Length > 8)
				{
					return null;
				}
				Cache[key] = record;
				return record;
			}
			catch (Exception ex)
			{
				UnityEngine.Debug.LogWarning("Could not read a local recap: " + ex.Message);
				return null;
			}
		}

		private static bool ValidKey(string key)
		{
			if (string.IsNullOrEmpty(key) || key.Length > 64)
			{
				return false;
			}
			foreach (char c in key)
			{
				if ((c < 'a' || c > 'z') && (c < 'A' || c > 'Z') && (c < '0' || c > '9') && c != '_')
				{
					return false;
				}
			}
			return true;
		}

		public static void Save(string key, string title, string thanks, string placeholder, List<SessionRecapCard> cards, Texture2D[] photos)
		{
			if (!ValidKey(key) || cards == null || cards.Count > 8 || Read(key) != null)
			{
				return;
			}
			try
			{
				string text = Path.Combine(Root, key);
				Directory.CreateDirectory(text);
				Record record = new Record
				{
					title = title,
					thanks = thanks,
					placeholder = placeholder,
					cards = new Card[cards.Count]
				};
				for (int i = 0; i < cards.Count; i++)
				{
					bool flag = photos != null && i < photos.Length && photos[i] != null;
					record.cards[i] = new Card
					{
						moment = (int)cards[i].Moment,
						text = cards[i].Text,
						photo = flag
					};
					if (flag)
					{
						File.WriteAllBytes(Path.Combine(text, i + ".jpg"), photos[i].EncodeToJPG(90));
					}
				}
				WriteRecord(key, record);
			}
			catch (Exception ex)
			{
				UnityEngine.Debug.LogWarning("Could not retain the completed recap: " + ex.Message);
			}
		}

		private static void WriteRecord(string key, Record record)
		{
			string text = Path.Combine(Root, key, "recap.json");
			string text2 = text + "." + Guid.NewGuid().ToString("N") + ".tmp";
			try
			{
				File.WriteAllText(text2, JsonUtility.ToJson(record));
				if (File.Exists(text))
				{
					File.Replace(text2, text, text + ".bak");
				}
				else
				{
					File.Move(text2, text);
				}
				Cache[key] = record;
			}
			finally
			{
				if (File.Exists(text2))
				{
					File.Delete(text2);
				}
			}
		}

		public static Texture2D[] LoadPhotos(string key, Record record)
		{
			Texture2D[] array = new Texture2D[record.cards.Length];
			if (!ValidKey(key))
			{
				return array;
			}
			for (int i = 0; i < array.Length; i++)
			{
				if (!record.cards[i].photo)
				{
					continue;
				}
				try
				{
					string text = Path.Combine(Root, key, i + ".jpg");
					if (File.Exists(text) && new FileInfo(text).Length <= 8388608)
					{
						Texture2D texture2D = new Texture2D(2, 2, TextureFormat.RGB24, mipChain: false);
						if (texture2D.LoadImage(File.ReadAllBytes(text)))
						{
							array[i] = texture2D;
						}
						else
						{
							UnityEngine.Object.Destroy(texture2D);
						}
					}
				}
				catch (Exception ex)
				{
					UnityEngine.Debug.LogWarning("Could not read a recap photograph: " + ex.Message);
				}
			}
			return array;
		}

		public static bool HasExport(string key)
		{
			string text = Read(key)?.videoPath;
			if (!string.IsNullOrEmpty(text))
			{
				return File.Exists(text);
			}
			return false;
		}

		public static void RecordExport(string key, string videoPath)
		{
			Record record = Read(key);
			if (record == null || !File.Exists(videoPath))
			{
				return;
			}
			try
			{
				record.videoPath = videoPath;
				WriteRecord(key, record);
			}
			catch (Exception ex)
			{
				UnityEngine.Debug.LogWarning("Could not remember the exported recap: " + ex.Message);
			}
		}

		public static void OpenVideoFolder(string key)
		{
			if (HasExport(key))
			{
				RevealVideo(Read(key).videoPath);
				return;
			}
			string videosFolder = VideosFolder;
			Directory.CreateDirectory(videosFolder);
			Application.OpenURL(new Uri(videosFolder + Path.DirectorySeparatorChar).AbsoluteUri);
		}

		public static void RevealVideo(string videoPath)
		{
			if (string.IsNullOrEmpty(videoPath))
			{
				return;
			}
			try
			{
				string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
				string text = Path.Combine(folderPath, "explorer.exe");
				bool flag = File.Exists(Path.Combine(folderPath, "system32", "winemenubuilder.exe"));
				if (File.Exists(videoPath) && File.Exists(text) && !flag && (Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor))
				{
					using (Process.Start(new ProcessStartInfo(text, "/select,\"" + Path.GetFullPath(videoPath) + "\"")
					{
						UseShellExecute = false
					}))
					{
						return;
					}
				}
			}
			catch (Exception ex)
			{
				UnityEngine.Debug.LogWarning("Could not select the exported recap video: " + ex.Message);
			}
			string text2 = Path.GetDirectoryName(videoPath);
			if (string.IsNullOrEmpty(text2))
			{
				text2 = VideosFolder;
			}
			try
			{
				Directory.CreateDirectory(text2);
			}
			catch (Exception ex2)
			{
				UnityEngine.Debug.LogWarning("Could not open the recap video folder: " + ex2.Message);
				return;
			}
			Application.OpenURL(new Uri(text2 + Path.DirectorySeparatorChar).AbsoluteUri);
		}
	}
}
