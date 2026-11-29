using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class RoyaleServerGuard
	{
		private sealed class Visitor
		{
			internal ulong SteamId;

			internal float JoinedAt;

			internal string Name = string.Empty;
		}

		internal const string BannedReason = "You are banned from this Needle Royale server.";

		internal const string AbuseReason = "Removed from the Needle Royale server: too much network traffic.";

		internal const int MaximumConnectionPayloadBytes = 8192;

		private const float BanListReloadSeconds = 60f;

		private const float NameLogDelaySeconds = 8f;

		private static GameNetworkSession session;

		private static NetworkManager manager;

		private static UnityTransport observedTransport;

		private static readonly Dictionary<ulong, Visitor> visitors = new Dictionary<ulong, Visitor>();

		private static readonly HashSet<ulong> banned = new HashSet<ulong>();

		private static readonly List<ulong> scratch = new List<ulong>();

		private static string banListPath = string.Empty;

		private static DateTime banListWrittenUtc;

		private static float nextBanListCheck;

		internal static readonly RoyaleTrafficGuard Traffic = new RoyaleTrafficGuard();

		internal static void Configure()
		{
			banListPath = RoyaleServer.Argument("-ctr-banlist") ?? string.Empty;
			if (!string.IsNullOrWhiteSpace(banListPath))
			{
				banListPath = Path.GetFullPath(banListPath.Trim());
			}
			Traffic.MaxBytesPerSecond = RoyaleServer.IntArgument("-ctr-guard-kbps", 96, 8, 100000) * 1024;
			Traffic.MaxMessagesPerSecond = RoyaleServer.IntArgument("-ctr-guard-msgs", 600, 30, 100000);
			Traffic.MaxMessageBytes = RoyaleServer.IntArgument("-ctr-guard-max-message-kb", 256, 16, 65536) * 1024;
			Traffic.KickAfterAbusiveSeconds = RoyaleServer.IntArgument("-ctr-guard-kick-seconds", 5, 1, 10);
			ReloadBanList(force: true);
			Debug.Log("[RoyaleServer] Guard: ban list '" + ((banListPath.Length == 0) ? "(none)" : banListPath) + "' " + $"({banned.Count} banned); per client at most {Traffic.MaxBytesPerSecond / 1024} KB/s and " + $"{Traffic.MaxMessagesPerSecond} messages/s, messages up to {Traffic.MaxMessageBytes / 1024} KB, " + $"removed after {Traffic.KickAfterAbusiveSeconds} abusive seconds in ten.");
		}

		internal static void AttachServer(GameNetworkSession owner)
		{
			Detach();
			session = owner;
			manager = ((owner != null) ? owner.NetworkManager : null);
			if (!(manager == null))
			{
				manager.OnClientConnectedCallback += HandleConnected;
				manager.OnClientDisconnectCallback += HandleDisconnected;
				manager.OnServerStopped += HandleStopped;
				if (manager.NetworkConfig.NetworkTransport is UnityTransport unityTransport)
				{
					observedTransport = unityTransport;
					observedTransport.OnTransportEvent += ObserveUnityTransport;
				}
			}
		}

		private static void Detach()
		{
			if (manager != null)
			{
				manager.OnClientConnectedCallback -= HandleConnected;
				manager.OnClientDisconnectCallback -= HandleDisconnected;
				manager.OnServerStopped -= HandleStopped;
			}
			if (observedTransport != null)
			{
				observedTransport.OnTransportEvent -= ObserveUnityTransport;
			}
			observedTransport = null;
			manager = null;
			session = null;
			visitors.Clear();
			Traffic.Clear();
		}

		private static void HandleStopped(bool _)
		{
			Detach();
		}

		internal static bool IsBanned(ulong steamId)
		{
			if (steamId != 0L)
			{
				return banned.Contains(steamId);
			}
			return false;
		}

		internal static void LogReject(ulong steamId, ulong clientId, string reason)
		{
			Debug.LogWarning($"[RoyaleCheat] {steamId.ToString(CultureInfo.InvariantCulture)} {reason} (client {clientId})");
		}

		internal static ulong SteamIdOf(ulong clientId)
		{
			if (!visitors.TryGetValue(clientId, out var value))
			{
				return 0uL;
			}
			return value.SteamId;
		}

		internal static void Tick()
		{
			float unscaledTime = Time.unscaledTime;
			if (unscaledTime >= nextBanListCheck)
			{
				nextBanListCheck = unscaledTime + 60f;
				if (ReloadBanList(force: false))
				{
					KickBannedVisitors();
				}
			}
			if (manager == null || !manager.IsListening)
			{
				return;
			}
			foreach (KeyValuePair<ulong, Visitor> visitor in visitors)
			{
				Visitor value = visitor.Value;
				if (value.Name.Length <= 0 && !(unscaledTime - value.JoinedAt < 8f) && manager.ConnectedClients.TryGetValue(visitor.Key, out var value2) && !(value2?.PlayerObject == null) && value2.PlayerObject.TryGetComponent<NetworkPlayerNameTag>(out var component))
				{
					value.Name = Clean(component.DisplayName);
					Debug.Log($"[RoyaleJoin] client {visitor.Key} steam {value.SteamId} name \"{value.Name}\"");
					RoyaleServerSteam.UpdatePlayerName(value.SteamId, value.Name);
				}
			}
		}

		private static void HandleConnected(ulong clientId)
		{
			if (clientId != 0L)
			{
				ulong platformUserId = 0uL;
				session?.TryGetPlatformUserId(clientId, out platformUserId);
				visitors[clientId] = new Visitor
				{
					SteamId = platformUserId,
					JoinedAt = Time.unscaledTime
				};
				Debug.Log($"[RoyaleJoin] client {clientId} steam {platformUserId} joined ({PlayerCount()} connected)");
			}
		}

		private static void HandleDisconnected(ulong clientId)
		{
			if (clientId != 0L)
			{
				ulong num = ((manager != null) ? manager.GetTransportIdFromClientId(clientId) : ulong.MaxValue);
				if (num != ulong.MaxValue)
				{
					Traffic.Forget(num);
				}
				if (!visitors.Remove(clientId, out var value))
				{
					value = new Visitor
					{
						JoinedAt = Time.unscaledTime
					};
				}
				Debug.Log($"[RoyaleLeave] client {clientId} steam {value.SteamId} name \"{value.Name}\" left after " + $"{Time.unscaledTime - value.JoinedAt:0} s ({PlayerCount()} connected)");
			}
		}

		private static int PlayerCount()
		{
			if (!(manager != null) || !manager.IsListening)
			{
				return 0;
			}
			return manager.ConnectedClientsIds.Count;
		}

		private static string Clean(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return string.Empty;
			}
			StringBuilder stringBuilder = new StringBuilder(name.Length);
			foreach (char c in name)
			{
				stringBuilder.Append((char.IsControl(c) || c == '"') ? ' ' : c);
			}
			return stringBuilder.ToString().Trim();
		}

		internal static RoyaleTrafficGuard.Verdict AdmitTransportMessage(ulong transportId, ulong steamId, int bytes, int messageBytes)
		{
			RoyaleTrafficGuard.Verdict num = Traffic.Observe(transportId, bytes, Time.realtimeSinceStartupAsDouble, messageBytes);
			ReportVerdict(num, transportId, steamId, messageBytes);
			return num;
		}

		private static void ObserveUnityTransport(NetworkEvent type, ulong transportId, ArraySegment<byte> payload, float _)
		{
			switch (type)
			{
			case NetworkEvent.Disconnect:
				Traffic.Forget(transportId);
				break;
			case NetworkEvent.Data:
				if (!(manager == null))
				{
					RoyaleTrafficGuard.Verdict num = Traffic.Observe(transportId, payload.Count, Time.realtimeSinceStartupAsDouble);
					ulong clientIdFromTransportId = manager.GetClientIdFromTransportId(transportId);
					ReportVerdict(num, transportId, SteamIdOf(clientIdFromTransportId), payload.Count);
					if (num == RoyaleTrafficGuard.Verdict.Kick && clientIdFromTransportId != ulong.MaxValue)
					{
						session?.KickFromRoyaleServer(clientIdFromTransportId, "Removed from the Needle Royale server: too much network traffic.");
					}
				}
				break;
			}
		}

		private static void ReportVerdict(RoyaleTrafficGuard.Verdict verdict, ulong transportId, ulong steamId, int bytes)
		{
			switch (verdict)
			{
			case RoyaleTrafficGuard.Verdict.Admit:
				return;
			case RoyaleTrafficGuard.Verdict.Kick:
				LogReject(steamId, transportId, (bytes > Traffic.MaxMessageBytes) ? $"sent a {bytes / 1024} KB message (limit {Traffic.MaxMessageBytes / 1024} KB): removed" : $"over the traffic caps for {Traffic.KickAfterAbusiveSeconds} of the last ten seconds: removed");
				Traffic.Forget(transportId);
				return;
			}
			if (Traffic.ShouldLogDrop(transportId, Time.realtimeSinceStartupAsDouble))
			{
				LogReject(steamId, transportId, "over the traffic caps (" + Traffic.Describe(transportId) + "): dropping its messages");
			}
		}

		private static bool ReloadBanList(bool force)
		{
			if (banListPath.Length == 0)
			{
				return false;
			}
			try
			{
				if (!File.Exists(banListPath))
				{
					if (banned.Count == 0 && !force)
					{
						return false;
					}
					banned.Clear();
					banListWrittenUtc = default;
					Debug.LogWarning("[RoyaleServer] Ban list '" + banListPath + "' not found; nobody is banned.");
					return true;
				}
				DateTime lastWriteTimeUtc = File.GetLastWriteTimeUtc(banListPath);
				if (!force && lastWriteTimeUtc == banListWrittenUtc)
				{
					return false;
				}
				banListWrittenUtc = lastWriteTimeUtc;
				banned.Clear();
				int num = 0;
				string[] array = File.ReadAllLines(banListPath);
				foreach (string text in array)
				{
					num++;
					string text2 = text;
					int num2 = text2.IndexOf('#');
					if (num2 >= 0)
					{
						text2 = text2.Substring(0, num2);
					}
					text2 = text2.Trim();
					if (text2.Length != 0)
					{
						int num3 = text2.IndexOfAny(new char[4] { ' ', '\t', ',', ';' });
						if (num3 > 0)
						{
							text2 = text2.Substring(0, num3);
						}
						if (ulong.TryParse(text2, NumberStyles.None, CultureInfo.InvariantCulture, out var result) && result != 0L)
						{
							banned.Add(result);
						}
						else
						{
							Debug.LogWarning($"[RoyaleServer] Ban list line {num} is not a SteamID64: '{text.Trim()}'.");
						}
					}
				}
				Debug.Log($"[RoyaleServer] Ban list loaded: {banned.Count} SteamID(s).");
				return true;
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[RoyaleServer] Could not read the ban list '" + banListPath + "': " + ex.Message);
				return false;
			}
		}

		private static void KickBannedVisitors()
		{
			if (manager == null || !manager.IsListening || session == null)
			{
				return;
			}
			scratch.Clear();
			foreach (KeyValuePair<ulong, Visitor> visitor in visitors)
			{
				if (IsBanned(visitor.Value.SteamId))
				{
					scratch.Add(visitor.Key);
				}
			}
			foreach (ulong item in scratch)
			{
				LogReject(visitors[item].SteamId, item, "banned while connected: removed");
				session.KickFromRoyaleServer(item, "You are banned from this Needle Royale server.");
			}
		}

		internal static string DescribeTrafficAndReset()
		{
			return Traffic.DescribeAndResetReport();
		}
	}
}
