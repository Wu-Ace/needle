using System.Globalization;
using System.IO;
using System.Text;
using Steamworks;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class SteamCampaignCloudStoreFactory
	{
		public static ICampaignSaveSlotsStore Create(string localPath)
		{
			SteamLobbySessionAdapter steamLobbySessionAdapter = Object.FindFirstObjectByType<SteamLobbySessionAdapter>();
			if (!Application.isEditor && !Application.isBatchMode && steamLobbySessionAdapter != null && SteamLobbySessionAdapter.IsSupportedSteamBuildAppId(steamLobbySessionAdapter.SteamAppId) && (steamLobbySessionAdapter.IsAvailable || steamLobbySessionAdapter.InitializeSteam()))
			{
				ulong steamID = SteamUser.GetSteamID().m_SteamID;
				if (steamID != 0L)
				{
					string text = Path.Combine(global::RecoveryIsolation.PersistentDataPath, "Profiles", $"steam_{steamLobbySessionAdapter.SteamAppId}_{steamID}", Path.GetFileName(localPath));
					if (steamLobbySessionAdapter.SteamAppId != 5085740)
					{
						ImportLegacyProfile(localPath, text, steamID.ToString(CultureInfo.InvariantCulture));
					}
					return new CampaignCloudSaveStore(text, new SteamCampaignCloudStorage(steamLobbySessionAdapter, steamID), keepBackups: true);
				}
			}
			return new JsonCampaignSaveSlotsStore(localPath, keepBackups: true);
		}

		internal static void ImportLegacyProfile(string original, string profile, string account)
		{
			JsonCampaignSaveSlotsStore jsonCampaignSaveSlotsStore = new JsonCampaignSaveSlotsStore(profile);
			if (jsonCampaignSaveSlotsStore.Load() != null)
			{
				return;
			}
			string path = original + ".steam-owner";
			if (!File.Exists(path) || !(File.ReadAllText(path).Trim() != account))
			{
				CampaignSaveSlotsData campaignSaveSlotsData = new JsonCampaignSaveSlotsStore(original).Load();
				if (campaignSaveSlotsData != null)
				{
					CampaignCloudSaveStore.Validate(campaignSaveSlotsData);
					CampaignCloudSaveStore.WriteAtomic(path, Encoding.UTF8.GetBytes(account));
					jsonCampaignSaveSlotsStore.Save(campaignSaveSlotsData);
				}
			}
		}
	}
}
