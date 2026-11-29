using System;
using System.Collections.Generic;
using System.Text;
using Steamworks;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class RoyaleServerSteam
	{
		private sealed class Peer
		{
			internal ulong ClientId;

			internal ulong SteamId;

			internal bool Verified;

			internal float StartedAt;

			internal NetworkManager.ConnectionApprovalRequest Request;

			internal NetworkManager.ConnectionApprovalResponse Response;

			internal Action<NetworkManager.ConnectionApprovalRequest, NetworkManager.ConnectionApprovalResponse> Approve;
		}

		internal const string GameDirectory = "needleinahaystack";

		internal const string RoyaleTag = "royale";

		internal const string EndlessTag = "endless";

		internal const ushort DefaultGamePort = 27015;

		internal const ushort DefaultQueryPort = 27016;

		private const float AuthenticationTimeoutSeconds = 20f;

		private static readonly Dictionary<ulong, Peer> peers = new Dictionary<ulong, Peer>();

		private static readonly List<ulong> expired = new List<ulong>();

		private static NetworkManager manager;

		private static Callback<SteamServersConnected_t> connected;

		private static Callback<SteamServerConnectFailure_t> connectFailure;

		private static Callback<SteamServersDisconnected_t> disconnected;

		private static Callback<ValidateAuthTicketResponse_t> validation;

		private static bool advertised;

		internal static string CompatibilityTags => "v" + Application.version + ",p49";

		internal static string ModeTag
		{
			get
			{
				if (RoyaleSession.ServerMode != DedicatedServerMode.Endless)
				{
					return "royale";
				}
				return "endless";
			}
		}

		internal static bool IsActive { get; private set; }

		internal static bool IsLoggedOn
		{
			get
			{
				try
				{
					return IsActive && SteamGameServer.BLoggedOn();
				}
				catch (Exception)
				{
					return false;
				}
			}
		}

		internal static ulong ServerSteamId
		{
			get
			{
				try
				{
					return IsActive ? SteamGameServer.GetSteamID().m_SteamID : 0;
				}
				catch (Exception)
				{
					return 0uL;
				}
			}
		}

		internal static DedicatedServerMode ModeOfTags(string tags)
		{
			string[] array = (tags ?? string.Empty).Split(',');
			for (int i = 0; i < array.Length; i++)
			{
				if (string.Equals(array[i].Trim(), "endless", StringComparison.OrdinalIgnoreCase))
				{
					return DedicatedServerMode.Endless;
				}
			}
			return DedicatedServerMode.Royale;
		}

		internal static string SteamVersionString(string version)
		{
			List<string> list = new List<string>();
			string[] array = (version ?? string.Empty).Split('.');
			foreach (string text in array)
			{
				int j;
				for (j = 0; j < text.Length && char.IsDigit(text[j]); j++)
				{
				}
				list.Add((j == 0) ? "0" : text.Substring(0, j));
				if (list.Count == 4 || j < text.Length)
				{
					break;
				}
			}
			while (list.Count < 4)
			{
				list.Add("0");
			}
			return string.Join(".", list);
		}

		internal static string CleanServerName(string name)
		{
			StringBuilder stringBuilder = new StringBuilder();
			string text = name ?? string.Empty;
			foreach (char c in text)
			{
				if (!char.IsControl(c))
				{
					stringBuilder.Append(c);
				}
			}
			string text2 = stringBuilder.ToString().Trim();
			if (text2.Length == 0)
			{
				text2 = "Needle Royale";
			}
			if (text2.Length <= 63)
			{
				return text2;
			}
			return text2.Substring(0, 63);
		}

		internal static bool Initialize(ushort gamePort, ushort queryPort, string serverName, string region, out string error)
		{
			error = string.Empty;
			if (IsActive)
			{
				return true;
			}
			string text = SteamVersionString(Application.version);
			try
			{
				ESteamAPIInitResult eSteamAPIInitResult = GameServer.InitEx(0u, gamePort, queryPort, EServerMode.eServerModeAuthentication, text, out var OutSteamErrMsg);
				if (eSteamAPIInitResult != ESteamAPIInitResult.k_ESteamAPIInitResult_OK)
				{
					error = $"{eSteamAPIInitResult}: {OutSteamErrMsg}";
					return false;
				}
			}
			catch (Exception ex)
			{
				error = ex.GetType().Name + ": " + ex.Message;
				return false;
			}
			IsActive = true;
			connected = Callback<SteamServersConnected_t>.CreateGameServer((SteamServersConnected_t _) =>
			{
				Debug.Log($"[RoyaleServer] Logged on to Steam as game server {ServerSteamId}.");
			});
			connectFailure = Callback<SteamServerConnectFailure_t>.CreateGameServer((SteamServerConnectFailure_t failure) =>
			{
				Debug.LogWarning($"[RoyaleServer] Steam logon failed: {failure.m_eResult} (retrying: {failure.m_bStillRetrying}).");
			});
			disconnected = Callback<SteamServersDisconnected_t>.CreateGameServer((SteamServersDisconnected_t lost) =>
			{
				Debug.LogWarning($"[RoyaleServer] Lost the connection to Steam: {lost.m_eResult}. Steam reconnects by itself.");
			});
			validation = Callback<ValidateAuthTicketResponse_t>.CreateGameServer(HandleValidation);
			SteamGameServer.SetModDir("needleinahaystack");
			SteamGameServer.SetProduct("needleinahaystack");
			SteamGameServer.SetGameDescription("Needle in a Haystack");
			SteamGameServer.SetDedicatedServer(bDedicated: true);
			SteamGameServer.SetMaxPlayerCount(RoyaleSession.PlayerLimit);
			SteamGameServer.SetBotPlayerCount(0);
			SteamGameServer.SetPasswordProtected(bPasswordProtected: false);
			SteamGameServer.SetServerName(CleanServerName(serverName));
			SteamGameServer.SetMapName(RoyaleSession.IsEndlessServer ? "Endless" : "Needle Royale");
			string text2 = CompatibilityTags + "," + ModeTag + (string.IsNullOrWhiteSpace(region) ? string.Empty : ("," + region.Trim().ToLowerInvariant()));
			SteamGameServer.SetGameTags(text2);
			if (!string.IsNullOrWhiteSpace(region))
			{
				SteamGameServer.SetRegion(region.Trim());
			}
			SteamGameServer.SetAdvertiseServerActive(bActive: false);
			SteamGameServer.LogOnAnonymous();
			SteamGameServerNetworkingUtils.InitRelayNetworkAccess();
			SteamGameServerNetworkingSockets.InitAuthentication();
			Debug.Log($"[RoyaleServer] Steam game server started: version {text}, game port {gamePort}, " + $"query port {queryPort}, tags '{text2}'.");
			return true;
		}

		internal static void RunCallbacks()
		{
			if (IsActive)
			{
				GameServer.RunCallbacks();
				ExpireStalledAuthentications();
			}
		}

		internal static void SetMaxPlayers(int maximum)
		{
			if (IsActive)
			{
				SteamGameServer.SetMaxPlayerCount(maximum);
			}
		}

		internal static void SetAdvertised(bool on)
		{
			if (IsActive && advertised != on)
			{
				advertised = on;
				SteamGameServer.SetAdvertiseServerActive(on);
				Debug.Log("[RoyaleServer] Server browser listing " + (on ? "on" : "off") + ".");
			}
		}

		internal static void UpdatePlayerName(ulong steamId, string name)
		{
			if (!IsActive || steamId == 0L)
			{
				return;
			}
			try
			{
				SteamGameServer.BUpdateUserData(new CSteamID(steamId), name ?? string.Empty, 0u);
			}
			catch (Exception)
			{
			}
		}

		internal static void Shutdown()
		{
			if (!IsActive)
			{
				return;
			}
			try
			{
				foreach (Peer value in peers.Values)
				{
					SteamGameServer.EndAuthSession(new CSteamID(value.SteamId));
				}
				peers.Clear();
				SteamGameServer.SetAdvertiseServerActive(bActive: false);
				SteamGameServer.LogOff();
			}
			catch (Exception)
			{
			}
			connected?.Dispose();
			connectFailure?.Dispose();
			disconnected?.Dispose();
			validation?.Dispose();
			GameServer.Shutdown();
			IsActive = false;
		}

		internal static bool TryAuthenticate(NetworkManager networkManager, NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response, ulong socketSteamId, Action<NetworkManager.ConnectionApprovalRequest, NetworkManager.ConnectionApprovalResponse> approve)
		{
			if (!IsActive)
			{
				return false;
			}
			Hook(networkManager);
			ulong clientNetworkId = request.ClientNetworkId;
			if (!SteamRelayAuthentication.TryDecodePayload(request.Payload, out var steamId, out var ticket))
			{
				Refuse(response, socketSteamId, clientNetworkId, "no Steam ticket", "Steam player authentication is missing or invalid.");
				return true;
			}
			if (socketSteamId == 0L || socketSteamId != steamId)
			{
				Refuse(response, socketSteamId, clientNetworkId, $"ticket names {steamId} on a connection of {socketSteamId}", "Steam player authentication is missing or invalid.");
				return true;
			}
			if (RoyaleServerGuard.IsBanned(steamId))
			{
				Refuse(response, steamId, clientNetworkId, "banned", "You are banned from this Needle Royale server.");
				return true;
			}
			foreach (Peer value in peers.Values)
			{
				if (value.SteamId == steamId)
				{
					Refuse(response, steamId, clientNetworkId, "already connected", "This Steam player is already connected.");
					return true;
				}
			}
			EBeginAuthSessionResult eBeginAuthSessionResult = SteamGameServer.BeginAuthSession(ticket, ticket.Length, new CSteamID(steamId));
			if (eBeginAuthSessionResult != EBeginAuthSessionResult.k_EBeginAuthSessionResultOK)
			{
				Refuse(response, steamId, clientNetworkId, "ticket refused: " + eBeginAuthSessionResult, "Steam rejected the player's authentication ticket: " + eBeginAuthSessionResult);
				return true;
			}
			response.Pending = true;
			peers[clientNetworkId] = new Peer
			{
				ClientId = clientNetworkId,
				SteamId = steamId,
				StartedAt = Time.unscaledTime,
				Request = request,
				Response = response,
				Approve = approve
			};
			return true;
		}

		private static void Hook(NetworkManager networkManager)
		{
			if (!(manager == networkManager) && !(networkManager == null))
			{
				if (manager != null)
				{
					manager.OnClientDisconnectCallback -= HandleClientDisconnected;
				}
				manager = networkManager;
				manager.OnClientDisconnectCallback += HandleClientDisconnected;
			}
		}

		private static void Refuse(NetworkManager.ConnectionApprovalResponse response, ulong steamId, ulong clientId, string logReason, string playerReason)
		{
			RoyaleServerGuard.LogReject(steamId, clientId, logReason);
			GameNetworkSession.RejectRoyaleConnection(response, playerReason);
		}

		private static void HandleValidation(ValidateAuthTicketResponse_t result)
		{
			Peer peer = null;
			foreach (Peer value in peers.Values)
			{
				if (value.SteamId == result.m_SteamID.m_SteamID)
				{
					peer = value;
					break;
				}
			}
			if (peer == null)
			{
				return;
			}
			if (result.m_eAuthSessionResponse != EAuthSessionResponse.k_EAuthSessionResponseOK)
			{
				RoyaleServerGuard.LogReject(peer.SteamId, peer.ClientId, "Steam authentication: " + result.m_eAuthSessionResponse);
				if (peer.Response != null)
				{
					GameNetworkSession.RejectRoyaleConnection(peer.Response, "Steam could not verify this player.");
				}
				else if (manager != null && manager.IsServer && manager.ConnectedClients.ContainsKey(peer.ClientId))
				{
					manager.DisconnectClient(peer.ClientId, "Steam player authentication expired.");
				}
				RemovePeer(peer.ClientId);
			}
			else if (!peer.Verified)
			{
				peer.Verified = true;
				peer.Approve(peer.Request, peer.Response);
				peer.Response.Pending = false;
				bool approved = peer.Response.Approved;
				if (!approved)
				{
					Debug.Log($"[RoyaleJoin] steam {peer.SteamId} verified but not admitted: {peer.Response.Reason}");
				}
				peer.Response = null;
				peer.Request = default;
				peer.Approve = null;
				if (!approved)
				{
					RemovePeer(peer.ClientId);
				}
			}
		}

		private static void ExpireStalledAuthentications()
		{
			if (peers.Count == 0)
			{
				return;
			}
			expired.Clear();
			float unscaledTime = Time.unscaledTime;
			foreach (Peer value in peers.Values)
			{
				if (!value.Verified && value.Response != null && unscaledTime - value.StartedAt > 20f)
				{
					expired.Add(value.ClientId);
				}
			}
			foreach (ulong item in expired)
			{
				Peer peer = peers[item];
				RoyaleServerGuard.LogReject(peer.SteamId, item, "Steam never answered its ticket check");
				GameNetworkSession.RejectRoyaleConnection(peer.Response, "Steam could not verify this player in time.");
				peer.Response = null;
				RemovePeer(item);
			}
		}

		private static void HandleClientDisconnected(ulong clientId)
		{
			RemovePeer(clientId);
		}

		private static void RemovePeer(ulong clientId)
		{
			if (!peers.Remove(clientId, out var value))
			{
				return;
			}
			if (value.Response != null)
			{
				GameNetworkSession.RejectRoyaleConnection(value.Response, "Connection closed during Steam authentication.");
			}
			try
			{
				if (IsActive)
				{
					SteamGameServer.EndAuthSession(new CSteamID(value.SteamId));
				}
			}
			catch (Exception)
			{
			}
		}
	}
}
