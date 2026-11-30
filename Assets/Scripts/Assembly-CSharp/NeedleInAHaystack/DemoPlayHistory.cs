using System;
using System.IO;
using Steamworks;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class DemoPlayHistory
	{
		private static int cached = -1;

		internal static bool HasPlayedDemo
		{
			get
			{
				if (cached < 0)
				{
					cached = (Detect() ? 1 : 0);
				}
				return cached == 1;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetCache()
		{
			cached = -1;
		}

		private static bool Detect()
		{
			string text = null;
			SteamLobbySessionAdapter steamLobbySessionAdapter = UnityEngine.Object.FindFirstObjectByType<SteamLobbySessionAdapter>();
			if (steamLobbySessionAdapter != null && steamLobbySessionAdapter.IsAvailable)
			{
				text = SteamUser.GetSteamID().m_SteamID.ToString();
			}
			if (string.IsNullOrEmpty(text))
			{
				return false;
			}
			return PlayedIn(Path.Combine(global::RecoveryIsolation.PersistentDataPath, "Profiles", "steam_" + 5158470u + "_" + text));
		}

		internal static bool PlayedIn(string profile)
		{
			try
			{
				if (!Directory.Exists(profile))
				{
					return false;
				}
				string path = Path.Combine(profile, "hay-harvest.json");
				if (File.Exists(path))
				{
					HayHarvestProgress hayHarvestProgress = JsonUtility.FromJson<HayHarvestProgress>(File.ReadAllText(path));
					if (hayHarvestProgress != null && hayHarvestProgress.Total > 0)
					{
						return true;
					}
				}
				string path2 = Path.Combine(profile, "campaign-save-slots.json");
				return File.Exists(path2) && File.ReadAllText(path2).Contains("\"occupied\":true");
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
			{
				return false;
			}
		}
	}
}
