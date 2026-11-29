using System;
using System.Collections.Generic;
using System.Globalization;
using Steamworks;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class RoyaleServerBrowser
	{
		private sealed class Heard
		{
			internal float At;

			internal int Missed;
		}

		private sealed class Ping
		{
			internal HServerQuery Query = HServerQuery.Invalid;

			internal ISteamMatchmakingPingResponse Response;
		}

		internal const float ListIntervalSeconds = 15f;

		internal const float PingIntervalSeconds = 5f;

		internal const float AutoRefreshSeconds = 30f;

		internal const int MissedRefreshesBeforeRemoval = 2;

		internal const float UnseenSecondsBeforeRemoval = 60f;

		internal const float RefreshTimeoutSeconds = 12f;

		private static readonly List<RoyaleServerListing> servers;

		private static readonly Dictionary<ulong, Heard> heard;

		private static readonly HashSet<ulong> answered;

		private static readonly Dictionary<ulong, (int Refresh, float SentAt)> pinging;

		private static int refresh;

		private static bool listPending;

		private static bool listRefused;

		private static float searchedAt;

		private static float listStartedAt;

		private static float pingedAt;

		private static float refreshStartedAt;

		private static uint searchedAppId;

		private static int listAnswers;

		private static int pingAnswers;

		private static int pingsSent;

		private static int gone;

		private static string listOutcome;

		internal static Func<uint, bool> StartListQuery;

		internal static Action CancelListQuery;

		internal static Func<uint, ushort, ushort, bool> StartPing;

		private static HServerListRequest request;

		private static ISteamMatchmakingServerListResponse response;

		private static readonly Dictionary<ulong, Ping> pings;

		internal static IReadOnlyList<RoyaleServerListing> Servers => servers;

		internal static bool IsRefreshing { get; private set; }

		internal static float Now => Time.realtimeSinceStartup;

		internal static event Action Changed;

		static RoyaleServerBrowser()
		{
			servers = new List<RoyaleServerListing>();
			heard = new Dictionary<ulong, Heard>();
			answered = new HashSet<ulong>();
			pinging = new Dictionary<ulong, (int, float)>();
			searchedAt = float.NegativeInfinity;
			listStartedAt = float.NegativeInfinity;
			pingedAt = float.NegativeInfinity;
			listOutcome = string.Empty;
			request = HServerListRequest.Invalid;
			pings = new Dictionary<ulong, Ping>();
			UseSteam();
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			ReleaseSteamQueries();
			servers.Clear();
			heard.Clear();
			answered.Clear();
			pinging.Clear();
			IsRefreshing = false;
			listPending = false;
			searchedAt = (listStartedAt = (pingedAt = float.NegativeInfinity));
			gone = 0;
			Changed = null;
			refresh++;
			UseSteam();
		}

		internal static void UseSteam()
		{
			StartListQuery = SteamListQuery;
			CancelListQuery = ReleaseList;
			StartPing = SteamPing;
		}

		internal static int Compare(RoyaleServerListing a, RoyaleServerListing b)
		{
			if (a.IsOfficial != b.IsOfficial)
			{
				if (!a.IsOfficial)
				{
					return 1;
				}
				return -1;
			}
			int num = RoyaleMatchmaking.Compare(a.Candidate, b.Candidate);
			if (num != 0)
			{
				return num;
			}
			num = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
			if (num == 0)
			{
				return a.SteamId.CompareTo(b.SteamId);
			}
			return num;
		}

		internal static void Upsert(RoyaleServerListing server)
		{
			if (Put(server))
			{
				Changed?.Invoke();
			}
		}

		private static bool Put(RoyaleServerListing server)
		{
			if (server == null || server.SteamId == 0L)
			{
				return false;
			}
			int num = servers.FindIndex((RoyaleServerListing listed) => listed.SteamId == server.SteamId);
			if (num >= 0 && servers[num].SameAs(server))
			{
				return false;
			}
			if (num >= 0)
			{
				servers[num] = server;
			}
			else
			{
				servers.Add(server);
			}
			servers.Sort(Compare);
			return true;
		}

		internal static void Clear()
		{
			refresh++;
			ReleaseSteamQueries();
			IsRefreshing = false;
			listPending = false;
			searchedAt = (listStartedAt = (pingedAt = float.NegativeInfinity));
			gone = 0;
			heard.Clear();
			answered.Clear();
			pinging.Clear();
			if (servers.Count != 0)
			{
				servers.Clear();
				Changed?.Invoke();
			}
		}

		internal static bool Refresh(uint appId)
		{
			return Search(appId, Now);
		}

		internal static bool AutoRefreshDue(float now)
		{
			return now - searchedAt >= 30f;
		}

		internal static void Tick(float now)
		{
			if (IsRefreshing && now - refreshStartedAt >= 12f)
			{
				TimeOut(now);
			}
		}

		internal static bool Search(uint appId, float now)
		{
			searchedAt = now;
			searchedAppId = appId;
			Tick(now);
			int num = RemoveGone(now);
			gone += num;
			bool flag = num > 0;
			int num2;
			if (!IsRefreshing)
			{
				num2 = ((now - listStartedAt >= 15f) ? 1 : 0);
				if (num2 != 0)
				{
					refresh++;
					IsRefreshing = true;
					refreshStartedAt = (listStartedAt = now);
					answered.Clear();
					listAnswers = (pingAnswers = (pingsSent = 0));
					listPending = StartListQuery(appId);
					listRefused = !listPending;
					listOutcome = (listPending ? string.Empty : "refused by Steam");
					flag = true;
				}
			}
			else
			{
				num2 = 0;
			}
			bool flag2 = now - pingedAt >= 5f && PingOfficials(now);
			if (num2 != 0)
			{
				TryFinish(now);
			}
			if (flag)
			{
				Changed?.Invoke();
			}
			return (byte)((uint)num2 | (flag2 ? 1u : 0u)) != 0;
		}

		private static bool PingOfficials(float now)
		{
			pingedAt = now;
			bool result = false;
			foreach (var item4 in RoyaleOfficialServers.QueryEndpoints())
			{
				uint item = item4.Address;
				ushort item2 = item4.GamePort;
				ushort item3 = item4.QueryPort;
				ulong key = Endpoint(item, item3);
				if (pinging.TryGetValue(key, out (int, float) value) && now - value.Item2 < 12f)
				{
					continue;
				}
				pinging.Remove(key);
				if (StartPing(item, item2, item3))
				{
					pinging[key] = (IsRefreshing ? refresh : 0, now);
					if (IsRefreshing)
					{
						pingsSent++;
					}
					result = true;
				}
			}
			return result;
		}

		private static ulong Endpoint(uint address, ushort queryPort)
		{
			return ((ulong)address << 16) | queryPort;
		}

		internal static void ListAnswered(RoyaleServerListing server, float now)
		{
			if (listPending && server != null)
			{
				listAnswers++;
				Hear(server, now);
			}
		}

		internal static void ListFinished(float now)
		{
			if (listPending)
			{
				listPending = false;
				listOutcome = "complete";
				TryFinish(now);
			}
		}

		internal static void PingEnded(uint address, ushort queryPort, RoyaleServerListing server, float now)
		{
			ulong key = Endpoint(address, queryPort);
			bool flag = pinging.TryGetValue(key, out (int, float) value) && IsRefreshing && value.Item1 == refresh;
			pinging.Remove(key);
			if (server != null)
			{
				if (flag)
				{
					pingAnswers++;
				}
				Hear(server, now);
			}
			if (flag)
			{
				TryFinish(now);
			}
		}

		internal static void Rejected(ulong steamId, uint address, ushort queryPort)
		{
			if (Forget((RoyaleServerListing listed) => (steamId != 0L && listed.SteamId == steamId) || SameEndpoint(listed, address, queryPort)) > 0)
			{
				Changed?.Invoke();
			}
		}

		internal static bool Joinable(uint answerAppId, uint appId, bool password, string tags)
		{
			if (!password && answerAppId == appId)
			{
				return RoyaleMatchmaking.HasAllTags(tags, RoyaleServerSteam.CompatibilityTags);
			}
			return false;
		}

		private static bool SameEndpoint(RoyaleServerListing listed, uint address, ushort queryPort)
		{
			if (address != 0 && queryPort != 0 && listed.Address == address)
			{
				return listed.QueryPort == queryPort;
			}
			return false;
		}

		private static void Hear(RoyaleServerListing server, float now)
		{
			if (server != null && server.SteamId != 0L)
			{
				int num = Forget((RoyaleServerListing listed) => listed.SteamId != server.SteamId && SameEndpoint(listed, server.Address, server.QueryPort));
				if (IsRefreshing)
				{
					answered.Add(server.SteamId);
				}
				if (!RoyaleServerBrowser.heard.TryGetValue(server.SteamId, out var value))
				{
					value = (RoyaleServerBrowser.heard[server.SteamId] = new Heard());
				}
				value.At = now;
				value.Missed = 0;
				if (Put(server) || num > 0)
				{
					Changed?.Invoke();
				}
			}
		}

		private static int Forget(Predicate<RoyaleServerListing> match)
		{
			int num = 0;
			for (int num2 = servers.Count - 1; num2 >= 0; num2--)
			{
				if (match(servers[num2]))
				{
					heard.Remove(servers[num2].SteamId);
					servers.RemoveAt(num2);
					num++;
				}
			}
			return num;
		}

		private static int RemoveGone(float now)
		{
			return Forget((RoyaleServerListing server) => heard.TryGetValue(server.SteamId, out var value) && value.Missed >= 2 && now - value.At >= 60f);
		}

		private static void TryFinish(float now)
		{
			if (!IsRefreshing || listPending)
			{
				return;
			}
			foreach (var value in pinging.Values)
			{
				if (value.Refresh == refresh)
				{
					return;
				}
			}
			Finish(now);
		}

		private static void TimeOut(float now)
		{
			if (listPending)
			{
				listPending = false;
				listOutcome = "timed out";
				CancelListQuery();
			}
			Finish(now);
		}

		private static void Finish(float now)
		{
			IsRefreshing = false;
			bool flag = !listRefused || pingsSent > 0;
			int num = 0;
			foreach (RoyaleServerListing server in servers)
			{
				if (!answered.Contains(server.SteamId))
				{
					if (!heard.TryGetValue(server.SteamId, out var value))
					{
						Dictionary<ulong, Heard> dictionary = heard;
						ulong steamId = server.SteamId;
						Heard obj = new Heard
						{
							At = now
						};
						value = obj;
						dictionary[steamId] = obj;
					}
					if (flag)
					{
						value.Missed++;
					}
				}
			}
			gone += RemoveGone(now);
			foreach (RoyaleServerListing server2 in servers)
			{
				if (!answered.Contains(server2.SteamId))
				{
					num++;
				}
			}
			Debug.Log("[RoyaleServerBrowser] Refresh done in " + (now - refreshStartedAt).ToString("0.0", CultureInfo.InvariantCulture) + $" s: list {listOutcome}, answered {listAnswers}; official pings answered {pingAnswers}/{pingsSent}; " + $"kept {num} through a missed refresh; {gone} gone; {servers.Count} Needle Royale server(s) listed.");
			gone = 0;
			Changed?.Invoke();
		}

		private static bool SteamListQuery(uint appId)
		{
			ReleaseList();
			int generation = refresh;
			response = new ISteamMatchmakingServerListResponse((HServerListRequest list, int index) =>
			{
				ListResponded(generation, appId, list, index);
			}, (HServerListRequest list, int index) =>
			{
			}, (HServerListRequest list, EMatchMakingServerResponse result) =>
			{
				if (generation == refresh)
				{
					ListFinished(Now);
				}
			});
			MatchMakingKeyValuePair_t[] array = new MatchMakingKeyValuePair_t[3]
			{
				new MatchMakingKeyValuePair_t
				{
					m_szKey = "gamedir",
					m_szValue = "needleinahaystack"
				},
				new MatchMakingKeyValuePair_t
				{
					m_szKey = "gametagsand",
					m_szValue = RoyaleServerSteam.CompatibilityTags
				},
				new MatchMakingKeyValuePair_t
				{
					m_szKey = "dedicated",
					m_szValue = "1"
				}
			};
			try
			{
				request = SteamMatchmakingServers.RequestInternetServerList(new AppId_t(appId), array, (uint)array.Length, response);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[RoyaleServerBrowser] Server list request failed: " + ex.Message);
				request = HServerListRequest.Invalid;
			}
			return request != HServerListRequest.Invalid;
		}

		private static void ListResponded(int generation, uint appId, HServerListRequest list, int index)
		{
			if (generation != refresh)
			{
				return;
			}
			gameserveritem_t serverDetails;
			try
			{
				serverDetails = SteamMatchmakingServers.GetServerDetails(list, index);
			}
			catch (Exception)
			{
				return;
			}
			if (serverDetails != null && serverDetails.m_bHadSuccessfulResponse && serverDetails.m_steamID.m_SteamID != 0L)
			{
				ushort queryPort = serverDetails.m_NetAdr.GetQueryPort();
				if (!Joinable(serverDetails.m_nAppID, appId, serverDetails.m_bPassword, serverDetails.GetGameTags()))
				{
					Rejected(serverDetails.m_steamID.m_SteamID, serverDetails.m_NetAdr.GetIP(), queryPort);
				}
				else
				{
					ListAnswered(new RoyaleServerListing(serverDetails.m_steamID.m_SteamID, serverDetails.GetServerName(), serverDetails.m_nPing, serverDetails.m_nPlayers, serverDetails.m_nMaxPlayers, serverDetails.m_NetAdr.GetIP(), serverDetails.m_NetAdr.GetConnectionPort(), queryPort, RoyaleServerSteam.ModeOfTags(serverDetails.GetGameTags())), Now);
				}
			}
		}

		private static bool SteamPing(uint address, ushort gamePort, ushort queryPort)
		{
			ulong key = Endpoint(address, queryPort);
			CancelPing(key);
			uint appId = searchedAppId;
			Ping ping = new Ping();
			ping.Response = new ISteamMatchmakingPingResponse((gameserveritem_t details) =>
			{
				PingResponded(key, ping, appId, address, gamePort, queryPort, details);
			}, () =>
			{
				PingNotAnswered(key, ping, address, queryPort);
			});
			pings[key] = ping;
			try
			{
				ping.Query = SteamMatchmakingServers.PingServer(address, queryPort, ping.Response);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[RoyaleServerBrowser] Direct server query failed: " + ex.Message);
				ping.Query = HServerQuery.Invalid;
			}
			if (ping.Query != HServerQuery.Invalid)
			{
				return true;
			}
			pings.Remove(key);
			return false;
		}

		private static bool EndSteamPing(ulong key, Ping ping)
		{
			if (!pings.TryGetValue(key, out var value) || value != ping)
			{
				return false;
			}
			pings.Remove(key);
			return true;
		}

		private static void PingResponded(ulong key, Ping ping, uint appId, uint address, ushort gamePort, ushort queryPort, gameserveritem_t details)
		{
			if (!EndSteamPing(key, ping))
			{
				return;
			}
			RoyaleServerListing server = null;
			if (details != null && details.m_steamID.m_SteamID != 0L)
			{
				if (Joinable(details.m_nAppID, appId, details.m_bPassword, details.GetGameTags()))
				{
					ushort num = details.m_NetAdr.GetConnectionPort();
					if (num == 0 || num == queryPort)
					{
						num = gamePort;
					}
					server = new RoyaleServerListing(details.m_steamID.m_SteamID, details.GetServerName(), details.m_nPing, details.m_nPlayers, details.m_nMaxPlayers, address, num, queryPort, RoyaleServerSteam.ModeOfTags(details.GetGameTags()));
				}
				else
				{
					Rejected(details.m_steamID.m_SteamID, address, queryPort);
				}
			}
			PingEnded(address, queryPort, server, Now);
		}

		private static void PingNotAnswered(ulong key, Ping ping, uint address, ushort queryPort)
		{
			if (EndSteamPing(key, ping))
			{
				PingEnded(address, queryPort, null, Now);
			}
		}

		private static void CancelPing(ulong key)
		{
			if (!pings.TryGetValue(key, out var value))
			{
				return;
			}
			pings.Remove(key);
			try
			{
				SteamMatchmakingServers.CancelServerQuery(value.Query);
			}
			catch (Exception)
			{
			}
		}

		private static void ReleaseList()
		{
			if (!(request == HServerListRequest.Invalid))
			{
				try
				{
					SteamMatchmakingServers.CancelQuery(request);
					SteamMatchmakingServers.ReleaseRequest(request);
				}
				catch (Exception)
				{
				}
				request = HServerListRequest.Invalid;
			}
		}

		private static void ReleaseSteamQueries()
		{
			ReleaseList();
			foreach (ulong item in new List<ulong>(pings.Keys))
			{
				CancelPing(item);
			}
		}
	}
}
