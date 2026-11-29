using System;
using Steamworks;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class DeveloperAccessPolicy
	{
		private const string JoinAsSpectatorPreferenceKey = "needle-developer-join-as-spectator";

		private static readonly ulong[] AuthorizedSteamIds = new ulong[3] { 76561198238274774uL, 76561199101937069uL, 76561199648408676uL };

		public static bool IsLocalDeveloper
		{
			get
			{
				try
				{
					return SteamAPI.IsSteamRunning() && IsAuthorizedSteamId(SteamUser.GetSteamID().m_SteamID);
				}
				catch (Exception)
				{
					return false;
				}
			}
		}

		public static bool AreDeveloperSettingsAvailable => !RecoveryIsolation.PlayerRelease && IsLocalDeveloper;

		public static bool JoinAsSpectator
		{
			get
			{
				if (IsLocalDeveloper)
				{
					return global::RecoveryPrefs.GetInt("needle-developer-join-as-spectator", 0) == 1;
				}
				return false;
			}
			set
			{
				if (IsLocalDeveloper)
				{
					global::RecoveryPrefs.SetInt("needle-developer-join-as-spectator", value ? 1 : 0);
					global::RecoveryPrefs.Save();
				}
			}
		}

		internal static int AuthorizedSteamIdCount => AuthorizedSteamIds.Length;

		public static bool IsAuthorizedSteamId(ulong steamId)
		{
			if (steamId == 0L)
			{
				return false;
			}
			for (int i = 0; i < AuthorizedSteamIds.Length; i++)
			{
				if (AuthorizedSteamIds[i] == steamId)
				{
					return true;
				}
			}
			return false;
		}

		internal static ulong GetAuthorizedSteamId(int index)
		{
			if ((uint)index >= (uint)AuthorizedSteamIds.Length)
			{
				return 0uL;
			}
			return AuthorizedSteamIds[index];
		}

		public static bool IsAuthorizedNetworkClient(NetworkManager manager, ulong clientId)
		{
			if (manager == null || !manager.IsServer)
			{
				return false;
			}
			if (manager.IsHost && clientId == 0L)
			{
				return IsLocalDeveloper;
			}
			if (manager.TryGetComponent<GameNetworkSession>(out var component) && component.TryGetPlatformUserId(clientId, out var platformUserId))
			{
				return IsAuthorizedSteamId(platformUserId);
			}
			return false;
		}
	}
}

