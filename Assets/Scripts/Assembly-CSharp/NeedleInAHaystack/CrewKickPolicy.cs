using System;
using System.Globalization;

namespace NeedleInAHaystack
{
	public static class CrewKickPolicy
	{
		public const int SteamRemovedByHostEndReason = 1100;

		public const string RemovedByHostMessage = "The host removed you from this crew. You can't rejoin this session.";

		public const string ConfirmKickFormat = "Kick {0} from the crew?";

		internal const string SteamCloseDetail = "Removed from the crew by the host";

		public static bool IsListedInCrewRoster(bool spawned, bool developerSpectator, bool adminInvisible)
		{
			if (spawned && !developerSpectator)
			{
				return !adminInvisible;
			}
			return false;
		}

		public static bool CanShowKickControl(bool localIsHost, ulong targetClientId, ulong serverClientId)
		{
			if (localIsHost)
			{
				return targetClientId != serverClientId;
			}
			return false;
		}

		public static bool CanKick(bool isServer, bool isListening, ulong targetClientId, ulong serverClientId, bool targetConnected, bool targetListedInRoster)
		{
			return ((isServer & isListening) && targetClientId != serverClientId) & targetConnected & targetListedInRoster;
		}

		public static bool IsRemovedByHostDisconnect(int steamEndReason, string serverReason)
		{
			if (steamEndReason != 1100)
			{
				return string.Equals(serverReason?.Trim(), "The host removed you from this crew. You can't rejoin this session.", StringComparison.Ordinal);
			}
			return true;
		}

		public static string ResolveClientDisconnectMessage(int steamEndReason, string transportDetail, string serverReason)
		{
			if (IsRemovedByHostDisconnect(steamEndReason, serverReason))
			{
				return "The host removed you from this crew. You can't rejoin this session.";
			}
			if (!string.IsNullOrWhiteSpace(transportDetail))
			{
				return transportDetail;
			}
			if (!string.IsNullOrWhiteSpace(serverReason))
			{
				return serverReason;
			}
			return "Disconnected from host.";
		}

		public static string SteamIdentityKey(ulong platformUserId)
		{
			if (platformUserId != 0L)
			{
				return "steam:" + platformUserId.ToString(CultureInfo.InvariantCulture);
			}
			return null;
		}

		public static string DirectIdentityKey(ulong clientToken)
		{
			if (clientToken != 0L)
			{
				return "direct:" + clientToken.ToString("x16", CultureInfo.InvariantCulture);
			}
			return null;
		}
	}
}
