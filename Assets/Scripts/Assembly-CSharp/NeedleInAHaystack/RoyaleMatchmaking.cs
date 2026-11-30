using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Steamworks;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class RoyaleMatchmaking
	{
		internal readonly struct Candidate
		{
			internal ulong SteamId { get; }

			internal string Name { get; }

			internal int Ping { get; }

			internal int Players { get; }

			internal int MaxPlayers { get; }

			internal bool HasRoom
			{
				get
				{
					if (MaxPlayers > 0)
					{
						return Players < MaxPlayers;
					}
					return true;
				}
			}

			internal DedicatedServerMode Mode { get; }

			internal Candidate(ulong steamId, string name, int ping, int players, int maxPlayers)
				: this(steamId, name, ping, players, maxPlayers, DedicatedServerMode.Royale)
			{
			}

			internal Candidate(ulong steamId, string name, int ping, int players, int maxPlayers, DedicatedServerMode mode)
			{
				Mode = mode;
				SteamId = steamId;
				Name = name ?? string.Empty;
				Ping = ping;
				Players = players;
				MaxPlayers = maxPlayers;
			}
		}

		private const float SearchTimeoutSeconds = 12f;

		private const int GoodPingMilliseconds = 120;

		private const int MaximumJoinAttempts = 3;

		private static int attempt;

		private static GameNetworkSession watchedSession;

		private static HServerListRequest listRequest = HServerListRequest.Invalid;

		private static ISteamMatchmakingServerListResponse listResponse;

		private static TaskCompletionSource<bool> listCompletion;

		private static HAuthTicket ticket = HAuthTicket.Invalid;

		private static TaskCompletionSource<bool> ticketCompletion;

		private static Callback<GetAuthSessionTicketResponse_t> ticketReady;

		public static RoyaleMatchmakingState State { get; private set; }

		public static string StatusText { get; private set; } = string.Empty;

		public static event Action Changed;

		internal static int Compare(Candidate a, Candidate b)
		{
			if (a.HasRoom != b.HasRoom)
			{
				if (!a.HasRoom)
				{
					return 1;
				}
				return -1;
			}
			bool flag = a.Ping >= 0 && a.Ping <= 120;
			bool flag2 = b.Ping >= 0 && b.Ping <= 120;
			if (flag != flag2)
			{
				if (!flag)
				{
					return 1;
				}
				return -1;
			}
			if (flag && a.Players != b.Players)
			{
				return b.Players.CompareTo(a.Players);
			}
			int num = ((a.Ping < 0) ? int.MaxValue : a.Ping);
			int num2 = ((b.Ping < 0) ? int.MaxValue : b.Ping);
			if (num == num2)
			{
				return b.Players.CompareTo(a.Players);
			}
			return num.CompareTo(num2);
		}

		internal static bool HasAllTags(string serverTags, string required)
		{
			if (string.IsNullOrEmpty(required))
			{
				return true;
			}
			HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			string[] array = (serverTags ?? string.Empty).Split(',');
			foreach (string text in array)
			{
				hashSet.Add(text.Trim());
			}
			array = required.Split(',');
			foreach (string text2 in array)
			{
				if (text2.Trim().Length > 0 && !hashSet.Contains(text2.Trim()))
				{
					return false;
				}
			}
			return true;
		}

		public static bool BeginQuickJoin()
		{
			if (!TryBegin(out var session, out var appId))
			{
				return false;
			}
			int search = ++attempt;
			Set(RoyaleMatchmakingState.Searching, GameLocalization.Text("Looking for a Needle Royale server..."));
			SearchAndJoinAsync(search, session, appId);
			return true;
		}

		internal static Task<bool> JoinServerAsync(Candidate server)
		{
			if (server.SteamId == 0L || !TryBegin(out var session, out var _))
			{
				return Task.FromResult(result: false);
			}
			return JoinChosenAsync(++attempt, session, server);
		}

		private static bool TryBegin(out GameNetworkSession session, out uint appId)
		{
			appId = 0u;
			session = null;
			if (State == RoyaleMatchmakingState.Searching || State == RoyaleMatchmakingState.Connecting)
			{
				return false;
			}
			session = UnityEngine.Object.FindFirstObjectByType<GameNetworkSession>();
			if (session == null || !session.CanStart)
			{
				Set(RoyaleMatchmakingState.Failed, GameLocalization.Text("Leave your current game before joining Needle Royale."));
				return false;
			}
			SteamLobbySessionAdapter steamLobbySessionAdapter = UnityEngine.Object.FindFirstObjectByType<SteamLobbySessionAdapter>(FindObjectsInactive.Include);
			if (steamLobbySessionAdapter == null || (!steamLobbySessionAdapter.IsAvailable && !steamLobbySessionAdapter.InitializeSteam()) || steamLobbySessionAdapter.IsOfflineMode)
			{
				Set(RoyaleMatchmakingState.Failed, GameLocalization.Text("Steam isn't available. Make sure Steam is running and you're signed in."));
				return false;
			}
			appId = steamLobbySessionAdapter.SteamAppId;
			return true;
		}

		public static void Cancel()
		{
			attempt++;
			ReleaseServerList();
			RoyaleMatchmakingState state = State;
			if (state == RoyaleMatchmakingState.Connecting || state == RoyaleMatchmakingState.Joined)
			{
				UnityEngine.Object.FindFirstObjectByType<GameNetworkSession>()?.BeginShutdown();
			}
			EndRoyaleSession();
			Set(RoyaleMatchmakingState.Idle, string.Empty);
		}

		private static void Set(RoyaleMatchmakingState state, string status)
		{
			State = state;
			StatusText = status ?? string.Empty;
			Changed?.Invoke();
		}

		private static void EndRoyaleSession()
		{
			if (watchedSession != null)
			{
				watchedSession.StatusChanged -= HandleSessionStatusChanged;
			}
			watchedSession = null;
			CancelTicket();
			if (!RoyaleSession.IsDedicatedServer)
			{
				RoyaleSession.SetActive(active: false);
				RoyaleSession.SetServerSession(joined: false);
			}
		}

		private static void HandleSessionStatusChanged()
		{
			if (!(watchedSession == null) && !watchedSession.IsListening && !watchedSession.IsBusy)
			{
				bool num = State == RoyaleMatchmakingState.Joined;
				EndRoyaleSession();
				if (num)
				{
					Set(RoyaleMatchmakingState.Idle, string.Empty);
				}
			}
		}

		private static async Task SearchAndJoinAsync(int search, GameNetworkSession session, uint appId)
		{
			List<Candidate> list;
			bool flag;
			try
			{
				(list, flag) = await FindServersAsync(appId);
			}
			catch (Exception ex)
			{
				if (search == attempt)
				{
					Debug.LogWarning("[RoyaleMatchmaking] Server list failed: " + ex.Message);
					Set(RoyaleMatchmakingState.Failed, GameLocalization.Text("Couldn't get the Needle Royale server list from Steam. Please try again."));
				}
				return;
			}
			if (search == attempt)
			{
				if (list.Count == 0)
				{
					Set(RoyaleMatchmakingState.Failed, GameLocalization.Text(flag ? "Every Needle Royale server is full right now. Please try again soon." : "No Needle Royale servers are online right now. Please try again soon."));
				}
				else
				{
					await JoinFirstAsync(search, session, list);
				}
			}
		}

		private static async Task<bool> JoinChosenAsync(int join, GameNetworkSession session, Candidate server)
		{
			await JoinFirstAsync(join, session, new List<Candidate> { server });
			return join == attempt && State == RoyaleMatchmakingState.Joined;
		}

		private static async Task JoinFirstAsync(int search, GameNetworkSession session, List<Candidate> found)
		{
			string lastError = string.Empty;
			for (int index = 0; index < found.Count && index < 3; index++)
			{
				Candidate server = found[index];
				bool flag = server.Mode == DedicatedServerMode.Royale;
				Set(RoyaleMatchmakingState.Connecting, GameLocalization.Text(flag ? "Joining a Needle Royale server..." : "Joining the online crew session..."));
				Debug.Log($"[RoyaleMatchmaking] Joining '{server.Name}' ({server.SteamId}): ping {server.Ping} ms, " + $"{server.Players}/{server.MaxPlayers} players.");
				RoyaleSession.SetServerSession(joined: true);
				RoyaleSession.SetActive(flag);
				bool flag2 = await session.JoinRoyaleServerAsync(server.SteamId);
				if (search != attempt)
				{
					if (flag2)
					{
						session.BeginShutdown();
					}
					return;
				}
				if (flag2)
				{
					watchedSession = session;
					session.StatusChanged += HandleSessionStatusChanged;
					Set(RoyaleMatchmakingState.Joined, GameLocalization.Text("Connected. Loading the haystack..."));
					return;
				}
				lastError = session.LastError;
				EndRoyaleSession();
				Debug.LogWarning($"[RoyaleMatchmaking] Join of {server.SteamId} failed: {lastError}");
				switch (ConnectionErrorText.Classify(lastError))
				{
				default:
					while (session.IsBusy || session.IsListening || !session.CanStart)
					{
						await Task.Yield();
						if (search != attempt)
						{
							return;
						}
					}
					continue;
				case "Your game version doesn't match the host's. Both players need the latest update.":
				case "You were removed from the crew.":
				case "Steam isn't available. Make sure Steam is running and you're signed in.":
					break;
				}
				break;
			}
			Set(RoyaleMatchmakingState.Failed, ConnectionErrorText.Friendly(lastError));
		}

		private static async Task<(List<Candidate>, bool)> FindServersAsync(uint appId)
		{
			ReleaseServerList();
			listCompletion = new TaskCompletionSource<bool>();
			listResponse = new ISteamMatchmakingServerListResponse((HServerListRequest request, int index) =>
			{
			}, (HServerListRequest request, int index) =>
			{
			}, (HServerListRequest request, EMatchMakingServerResponse response) =>
			{
				listCompletion?.TrySetResult(result: true);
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
			listRequest = SteamMatchmakingServers.RequestInternetServerList(new AppId_t(appId), array, (uint)array.Length, listResponse);
			Task task = await Task.WhenAny(listCompletion.Task, Task.Delay(TimeSpan.FromSeconds(12.0)));
			if (listRequest == HServerListRequest.Invalid)
			{
				throw new InvalidOperationException("Steam refused the server list request.");
			}
			List<Candidate> list = new List<Candidate>();
			bool item = false;
			int serverCount = SteamMatchmakingServers.GetServerCount(listRequest);
			for (int num = 0; num < serverCount; num++)
			{
				gameserveritem_t serverDetails = SteamMatchmakingServers.GetServerDetails(listRequest, num);
				if (serverDetails != null && serverDetails.m_bHadSuccessfulResponse && !serverDetails.m_bPassword && serverDetails.m_nAppID == appId && serverDetails.m_steamID.m_SteamID != 0L && HasAllTags(serverDetails.GetGameTags(), RoyaleServerSteam.CompatibilityTags) && RoyaleServerSteam.ModeOfTags(serverDetails.GetGameTags()) == DedicatedServerMode.Royale)
				{
					item = true;
					Candidate item2 = new Candidate(serverDetails.m_steamID.m_SteamID, serverDetails.GetServerName(), serverDetails.m_nPing, serverDetails.m_nPlayers, serverDetails.m_nMaxPlayers);
					if (item2.HasRoom || DeveloperAccessPolicy.IsLocalDeveloper)
					{
						list.Add(item2);
					}
				}
			}
			Debug.Log("[RoyaleMatchmaking] Server list " + ((task == listCompletion.Task) ? "complete" : "timed out") + ": " + $"{serverCount} listed, {list.Count} compatible with room.");
			ReleaseServerList();
			list.Sort(Compare);
			return (list, item);
		}

		private static void ReleaseServerList()
		{
			if (listRequest != HServerListRequest.Invalid)
			{
				try
				{
					SteamMatchmakingServers.CancelQuery(listRequest);
					SteamMatchmakingServers.ReleaseRequest(listRequest);
				}
				catch (Exception)
				{
				}
			}
			listRequest = HServerListRequest.Invalid;
			listCompletion?.TrySetResult(result: false);
			listCompletion = null;
		}

		internal static async Task<byte[]> CreateAuthenticatedPayloadAsync(byte[] intent)
		{
			CancelTicket();
			if (ticketReady == null)
			{
				ticketReady = Callback<GetAuthSessionTicketResponse_t>.Create((GetAuthSessionTicketResponse_t response) =>
				{
					if (!(response.m_hAuthTicket != ticket))
					{
						if (response.m_eResult == EResult.k_EResultOK)
						{
							ticketCompletion?.TrySetResult(result: true);
						}
						else
						{
							ticketCompletion?.TrySetException(new InvalidOperationException("Steam authentication failed: " + response.m_eResult));
						}
					}
				});
			}
			byte[] buffer = new byte[2048];
			SteamNetworkingIdentity pSteamNetworkingIdentity = default;
			ticketCompletion = new TaskCompletionSource<bool>();
			ticket = SteamUser.GetAuthSessionTicket(buffer, buffer.Length, out var length, ref pSteamNetworkingIdentity);
			if (ticket == HAuthTicket.Invalid || length == 0 || length > buffer.Length)
			{
				throw new InvalidOperationException("Steam could not create a player authentication ticket.");
			}
			if (await Task.WhenAny(ticketCompletion.Task, Task.Delay(TimeSpan.FromSeconds(10.0))) != ticketCompletion.Task)
			{
				throw new TimeoutException("Steam did not confirm the player authentication ticket in time.");
			}
			await ticketCompletion.Task;
			byte[] array = new byte[length];
			Buffer.BlockCopy(buffer, 0, array, 0, array.Length);
			return SteamRelayAuthentication.EncodePayload(intent, SteamUser.GetSteamID().m_SteamID, array);
		}

		private static void CancelTicket()
		{
			if (ticket != HAuthTicket.Invalid)
			{
				try
				{
					SteamUser.CancelAuthTicket(ticket);
				}
				catch (Exception)
				{
				}
			}
			ticket = HAuthTicket.Invalid;
			ticketCompletion?.TrySetCanceled();
			ticketCompletion = null;
		}
	}
}
