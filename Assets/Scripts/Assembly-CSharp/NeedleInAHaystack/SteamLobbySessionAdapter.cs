using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Steamworks;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class SteamLobbySessionAdapter : MonoBehaviour, IPlatformLobby
	{
		internal const string PileKey = "ctr_pile";

		internal const string NeedleStackPile = "needles";

		private static readonly HashSet<ulong> needleStackLobbies = new HashSet<ulong>();

		private const string InspectionGameValue = "needle_playtest_inspection_v1";

		private const string PrimaryLobbyKey = "ctr_primary";

		private const string InspectionOwnerKey = "ctr_owner";

		private const string InspectionOwnerNameKey = "ctr_owner_name";

		private const string CrewCapacityKey = "ctr_crew_capacity";

		private const string CrewCountKey = "ctr_crew_count";

		private const string InspectionRequestKey = "ctr_inspect_request";

		private const string InspectionAckPrefix = "ctr_inspect_ack_";

		private const string InspectionHeartbeatKey = "ctr_alive";

		private const string InspectionVisibilityKey = "ctr_visibility";

		private const float InspectionJoinTimeout = 20f;

		private ulong hostedInspectionLobby;

		private ulong inspectionCreateForLobby;

		private ulong requestedInspectionLobby;

		private ulong requestedPrimaryLobby;

		private ulong requestedInspectionOwner;

		private string inspectionNonce;

		private float nextInspectionTick;

		private float nextInspectionCreate;

		private float inspectionJoinDeadline;

		private float nextPrimaryJoinAttempt;

		private bool inspectionPrimaryJoinPending;

		private long nextInspectionHeartbeat;

		private CallResult<LobbyCreated_t> inspectionCreated;

		private CallResult<LobbyEnter_t> inspectionEntered;

		public const uint ProductionSteamAppId = 5085740u;

		public const uint PlaytestSteamAppId = 5195130u;

		public const uint DemoSteamAppId = 5158470u;

		public const uint DevTestingSteamAppId = 480u;

		private const string GameKey = "ctr_game";

		public const string GameValue = "needle_in_a_haystack";

		public const string CurrentProtocolVersion = "49";

		public const ushort CurrentWireProtocolVersion = 46;

		private const string ProtocolKey = "ctr_protocol";

		private const string ProtocolValue = "49";

		private const string TransportKey = "ctr_transport";

		private const string RelayTransport = "relay";

		private const string SteamTransport = "steam";

		private const string RelayCodeKey = "ctr_relay_code";

		private const string HostSteamIdKey = "ctr_host_steamid";

		private const string BuildKey = "ctr_build";

		private const string BuildGuidKey = "ctr_build_guid";

		private const string LobbyNameKey = "ctr_lobby_name";

		private const string MapKey = "ctr_map";

		private const string CheckpointKey = "ctr_checkpoint";

		private const string StartedAtKey = "ctr_started_at";

		private const string PingLocationKey = "ctr_ping_loc";

		private const int MaximumBrowserResults = 50;

		private const string BrowserOrderKey = "ctr_browser_order";

		private const string BrowserIdKey = "ctr_browser_id";

		private readonly SteamLobbyPageCursor browserCursor = new SteamLobbyPageCursor();

		private const float PublicLobbyRequestTimeoutSeconds = 12f;

		private const int MaximumExcludedBrowserLobbies = 250;

		private float publicLobbyRequestStartedAt;

		private int excludedBrowserLobbies;

		private bool listStatus;

		private bool nextStatusIsList;

		private const float SteamInitializationRetrySeconds = 0.75f;

		private const int MaximumAutomaticInitializationAttempts = 20;

		[Header("Session")]
		[SerializeField]
		private GameNetworkSession networkSession;

		[SerializeField]
		private PlatformLobbyVisibility visibility = PlatformLobbyVisibility.Public;

		[SerializeField]
		[Range(1f, 6f)]
		private int lobbyCapacity = 6;

		[Header("Steam configuration")]
		[Tooltip("Valve-assigned numeric Steam App ID. Legacy generated scenes with zero use the production ID.")]
		[SerializeField]
		private uint steamAppId = 5085740u;

		[SerializeField]
		private bool initializeOnAwake = true;

		[SerializeField]
		private bool restartThroughSteamInPlayer = true;

		[SerializeField]
		private bool autoJoinInvites = true;

		[Header("Direct-IP advertising (QA Only)")]
		[Tooltip("Reachable LAN/public address stored in Steam lobby metadata for direct hosts. Prefer Relay for internet invites.")]
		[SerializeField]
		private string advertisedDirectAddress = string.Empty;

		[Tooltip("Player-typed session name shown in lobby browsers; empty falls back to '<persona>'s Crew'.")]
		[SerializeField]
		private string advertisedLobbyName = string.Empty;

		[Header("Runtime status")]
		[SerializeField]
		private string statusMessage = "Steam integration not configured";

		[SerializeField]
		private ulong currentLobbyId;

		private readonly List<SteamLobbyBrowserEntry> publicLobbies = new List<SteamLobbyBrowserEntry>();

		private readonly List<SteamLobbyBrowserEntry> friendLobbies = new List<SteamLobbyBrowserEntry>();

		private readonly HashSet<ulong> requestedFriendLobbyIds = new HashSet<ulong>();

		private bool isRefreshingPublicLobbies;

		private string publishedMapName = string.Empty;

		private int publishedCheckpoint = -1;

		private long sessionStartedAtUnix;

		private bool observedListeningGameplaySession;

		private bool gameplayLobbyTransitionInProgress;

		private float nextOwnershipAuditAt;

		private float nextPingLocationPublishAt;

		private bool pingLocationPublished;

		private bool steamInitialized;

		private bool ownsSteamApi;

		private bool restartCheckComplete;

		private float nextSteamInitializationAttemptAt;

		private int automaticInitializationAttempts;

		private bool joiningLobby;

		private bool isCreatingLobby;

		private CallResult<LobbyCreated_t> lobbyCreatedResult;

		private CallResult<LobbyEnter_t> lobbyEnterResult;

		private CallResult<LobbyMatchList_t> lobbyMatchListResult;

		private Callback<GameLobbyJoinRequested_t> lobbyJoinRequested;

		private Callback<LobbyChatUpdate_t> lobbyChatUpdated;

		private Callback<LobbyDataUpdate_t> lobbyDataUpdated;

		private bool explicitConnectionFailure;

		public bool IncludeFullLobbies { get; set; }

		public int PublicLobbyDistance { get; set; } = 2;

		private ELobbyDistanceFilter PublicLobbyDistanceFilter => PublicLobbyDistance switch
		{
			0 => ELobbyDistanceFilter.k_ELobbyDistanceFilterDefault, 
			1 => ELobbyDistanceFilter.k_ELobbyDistanceFilterFar, 
			_ => ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide, 
		};

		public static bool PlaytestInspectionEnabled => true;

		public static bool CanInspectPlaytestSessions
		{
			get
			{
				if (PlaytestInspectionEnabled)
				{
					return DeveloperAccessPolicy.IsLocalDeveloper;
				}
				return false;
			}
		}

		internal ulong HostedInspectionLobbyId => hostedInspectionLobby;

		public bool HasMorePublicLobbies { get; private set; }

		public bool StatusIsListResult => listStatus;

		public static string PublicListSearchingStatus
		{
			get
			{
				if (!CanInspectPlaytestSessions)
				{
					return "Searching for public crews...";
				}
				return "Searching all sessions...";
			}
		}

		internal SteamRelayRecovery NetworkingRecovery { get; private set; }

		public bool IsOfflineMode
		{
			get
			{
				try
				{
					return steamInitialized && !SteamUser.BLoggedOn();
				}
				catch (Exception)
				{
					return false;
				}
			}
		}

		public bool IsAvailable => steamInitialized;

		public bool HasLobby => currentLobbyId != 0;

		public ulong LobbyId => currentLobbyId;

		public string StatusMessage => statusMessage;

		public bool HasConnectionError
		{
			get
			{
				// Steam is deliberately disabled in the isolated local preview.
				// Its initialization/lobby state is not a gameplay connection failure.
				if (LocalLaunchRequested) return false;
				if (!explicitConnectionFailure)
				{
					return IsConnectionErrorStatus(statusMessage);
				}
				return true;
			}
		}

		public uint SteamAppId
		{
			get
			{
				if (steamAppId != 0)
				{
					return steamAppId;
				}
				return 5085740u;
			}
		}

		public PlatformLobbyVisibility Visibility => visibility;

		public bool AutoJoinInvites => autoJoinInvites;

		public bool RestartThroughSteamInPlayer => restartThroughSteamInPlayer;

		public bool IsRefreshingPublicLobbies => isRefreshingPublicLobbies;

		public bool IsCreatingLobby => isCreatingLobby;

		public IReadOnlyList<SteamLobbyBrowserEntry> PublicLobbies => publicLobbies;

		public IReadOnlyList<SteamLobbyBrowserEntry> FriendLobbies => friendLobbies;

		public int AdvertisedCapacity => GetEffectiveLobbyCapacity();

		public int MemberCount
		{
			get
			{
				if (!steamInitialized || currentLobbyId == 0L)
				{
					return 0;
				}
				return ReadCrewCount(new CSteamID(currentLobbyId), ReadCrewCapacity(new CSteamID(currentLobbyId)));
			}
		}

		public static bool LocalLaunchRequested => global::RecoveryIsolation.Enabled || HasLocalLaunchArgument(Environment.GetCommandLineArgs());

		public event Action Changed;

		public static bool IsNeedleStackLobby(ulong lobbyId)
		{
			return needleStackLobbies.Contains(lobbyId);
		}

		public void PublishNeedleStack(bool needleStack)
		{
			if (steamInitialized && HasLobby && !(networkSession == null) && networkSession.IsHost)
			{
				CSteamID steamIDLobby = new CSteamID(currentLobbyId);
				string text = (needleStack ? "needles" : string.Empty);
				if (SteamMatchmaking.GetLobbyData(steamIDLobby, "ctr_pile") != text)
				{
					SteamMatchmaking.SetLobbyData(steamIDLobby, "ctr_pile", text);
				}
			}
		}

		private bool ListsInBrowser(SteamLobbyBrowserEntry entry)
		{
			if (entry != null)
			{
				if (!CanInspectPlaytestSessions && !IncludeFullLobbies)
				{
					return entry.MemberCount < entry.MemberLimit;
				}
				return true;
			}
			return false;
		}

		public void PublishGameMode(string mode, bool interactiveStreamer)
		{
			if (steamInitialized && HasLobby && !(networkSession == null) && networkSession.IsHost && !string.IsNullOrEmpty(mode))
			{
				CSteamID steamIDLobby = new CSteamID(currentLobbyId);
				if (SteamMatchmaking.GetLobbyData(steamIDLobby, "ctr_mode") != mode)
				{
					SteamMatchmaking.SetLobbyData(steamIDLobby, "ctr_mode", mode);
				}
				string text = (interactiveStreamer ? "1" : "0");
				if (SteamMatchmaking.GetLobbyData(steamIDLobby, "ctr_streamer") != text)
				{
					SteamMatchmaking.SetLobbyData(steamIDLobby, "ctr_streamer", text);
				}
			}
		}

		private static SteamLobbyBrowserEntry WithJoinFilterData(CSteamID lobby, SteamLobbyBrowserEntry entry)
		{
			if (entry == null)
			{
				return null;
			}
			entry.GameMode = SteamMatchmaking.GetLobbyData(lobby, "ctr_mode");
			entry.InteractiveStreamer = SteamMatchmaking.GetLobbyData(lobby, "ctr_streamer") == "1";
			if (SteamMatchmaking.GetLobbyData(lobby, "ctr_pile") == "needles")
			{
				needleStackLobbies.Add(entry.LobbyId);
			}
			else
			{
				needleStackLobbies.Remove(entry.LobbyId);
			}
			return entry;
		}

		internal static int InspectionMemberCapacity(int crewCapacity, bool enabled)
		{
			return Mathf.Clamp(crewCapacity, 1, 6) + (enabled ? DeveloperAccessPolicy.AuthorizedSteamIdCount : 0);
		}

		private static int GetSteamMemberCapacity(int crewCapacity)
		{
			return InspectionMemberCapacity(crewCapacity, PlaytestInspectionEnabled);
		}

		private static bool IsInspectionLobby(CSteamID lobby)
		{
			return SteamMatchmaking.GetLobbyData(lobby, "ctr_game") == "needle_playtest_inspection_v1";
		}

		private static int ReadCrewCapacity(CSteamID lobby)
		{
			if (!PlaytestInspectionEnabled || !int.TryParse(SteamMatchmaking.GetLobbyData(lobby, "ctr_crew_capacity"), out var result))
			{
				return Mathf.Clamp(SteamMatchmaking.GetLobbyMemberLimit(lobby), 1, 6);
			}
			return Mathf.Clamp(result, 1, 6);
		}

		private static int ReadCrewCount(CSteamID lobby, int capacity)
		{
			if (!PlaytestInspectionEnabled || !int.TryParse(SteamMatchmaking.GetLobbyData(lobby, "ctr_crew_count"), out var result))
			{
				return Mathf.Clamp(SteamMatchmaking.GetNumLobbyMembers(lobby), 0, capacity);
			}
			return Mathf.Clamp(result, 0, capacity);
		}

		private void PublishCrewCounts(CSteamID lobby)
		{
			SteamMatchmaking.SetLobbyData(lobby, "ctr_crew_capacity", GetEffectiveLobbyCapacity().ToString(CultureInfo.InvariantCulture));
			SteamMatchmaking.SetLobbyData(lobby, "ctr_crew_count", networkSession.ConnectedPlayerCount.ToString(CultureInfo.InvariantCulture));
		}

		private void TickPlaytestInspection()
		{
			if (!PlaytestInspectionEnabled || !steamInitialized || Time.unscaledTime < nextInspectionTick)
			{
				return;
			}
			nextInspectionTick = Time.unscaledTime + 0.5f;
			TickInspectionJoin();
			if (!HasLobby || networkSession == null || !networkSession.IsHost || !networkSession.IsListening)
			{
				return;
			}
			PublishCrewCounts(new CSteamID(currentLobbyId));
			if (hostedInspectionLobby == 0L)
			{
				if (inspectionCreateForLobby == 0L && !(Time.unscaledTime < nextInspectionCreate))
				{
					nextInspectionCreate = Time.unscaledTime + 10f;
					if (inspectionCreated == null)
					{
						inspectionCreated = CallResult<LobbyCreated_t>.Create(HandleInspectionCreated);
					}
					SteamAPICall_t steamAPICall_t = SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeInvisible, 250);
					if (!(steamAPICall_t == SteamAPICall_t.Invalid))
					{
						inspectionCreateForLobby = currentLobbyId;
						inspectionCreated.Set(steamAPICall_t);
					}
				}
				return;
			}
			CSteamID cSteamID = new CSteamID(hostedInspectionLobby);
			if (SteamMatchmaking.GetLobbyOwner(cSteamID) != SteamUser.GetSteamID())
			{
				SteamMatchmaking.LeaveLobby(cSteamID);
				hostedInspectionLobby = 0uL;
				return;
			}
			PublishCrewCounts(cSteamID);
			long num = SteamUtils.GetServerRealTime();
			if (num >= nextInspectionHeartbeat)
			{
				nextInspectionHeartbeat = num + 10;
				SteamMatchmaking.SetLobbyData(cSteamID, "ctr_alive", num.ToString(CultureInfo.InvariantCulture));
			}
			SteamMatchmaking.SetLobbyData(cSteamID, "ctr_map", publishedMapName);
			SteamMatchmaking.SetLobbyData(cSteamID, "ctr_checkpoint", publishedCheckpoint.ToString(CultureInfo.InvariantCulture));
			int num2 = (int)visibility;
			SteamMatchmaking.SetLobbyData(cSteamID, "ctr_visibility", num2.ToString(CultureInfo.InvariantCulture));
			CopyLobbyDataToDirectory(cSteamID, "ctr_mode");
			CopyLobbyDataToDirectory(cSteamID, "ctr_pile");
			int numLobbyMembers = SteamMatchmaking.GetNumLobbyMembers(cSteamID);
			for (int i = 0; i < numLobbyMembers; i++)
			{
				CSteamID lobbyMemberByIndex = SteamMatchmaking.GetLobbyMemberByIndex(cSteamID, i);
				if (lobbyMemberByIndex == SteamUser.GetSteamID() || !DeveloperAccessPolicy.IsAuthorizedSteamId(lobbyMemberByIndex.m_SteamID))
				{
					continue;
				}
				string lobbyMemberData = SteamMatchmaking.GetLobbyMemberData(cSteamID, lobbyMemberByIndex, "ctr_inspect_request");
				if (Guid.TryParseExact(lobbyMemberData, "N", out var _))
				{
					string pchKey = "ctr_inspect_ack_" + lobbyMemberByIndex.m_SteamID;
					if (!(SteamMatchmaking.GetLobbyData(cSteamID, pchKey) == lobbyMemberData) && SteamMatchmaking.InviteUserToLobby(new CSteamID(currentLobbyId), lobbyMemberByIndex))
					{
						SteamMatchmaking.SetLobbyData(cSteamID, pchKey, lobbyMemberData);
					}
				}
			}
		}

		private void CopyLobbyDataToDirectory(CSteamID directory, string key)
		{
			string lobbyData = SteamMatchmaking.GetLobbyData(new CSteamID(currentLobbyId), key);
			if (SteamMatchmaking.GetLobbyData(directory, key) != lobbyData)
			{
				SteamMatchmaking.SetLobbyData(directory, key, lobbyData);
			}
		}

		private void HandleInspectionCreated(LobbyCreated_t result, bool ioFailure)
		{
			ulong num = inspectionCreateForLobby;
			inspectionCreateForLobby = 0uL;
			if (ioFailure || result.m_eResult != EResult.k_EResultOK || result.m_ulSteamIDLobby == 0L)
			{
				return;
			}
			CSteamID cSteamID = new CSteamID(result.m_ulSteamIDLobby);
			SteamMatchmaking.SetLobbyJoinable(cSteamID, bLobbyJoinable: false);
			if (num != currentLobbyId || !HasLobby || networkSession == null || !networkSession.IsHost)
			{
				SteamMatchmaking.LeaveLobby(cSteamID);
				return;
			}
			bool num2 = SteamMatchmaking.SetLobbyData(cSteamID, "ctr_game", "needle_playtest_inspection_v1") && SteamMatchmaking.SetLobbyData(cSteamID, "ctr_browser_order", SteamLobbyPageCursor.Key(cSteamID.m_SteamID).ToString(CultureInfo.InvariantCulture)) && SteamMatchmaking.SetLobbyData(cSteamID, "ctr_browser_id", cSteamID.m_SteamID.ToString(CultureInfo.InvariantCulture)) && SteamMatchmaking.SetLobbyData(cSteamID, "ctr_protocol", "49") && SteamMatchmaking.SetLobbyData(cSteamID, "ctr_build", Application.version) && SteamMatchmaking.SetLobbyData(cSteamID, "ctr_build_guid", GetLocalCompatibilityBuildId()) && SteamMatchmaking.SetLobbyData(cSteamID, "ctr_primary", num.ToString(CultureInfo.InvariantCulture)) && SteamMatchmaking.SetLobbyData(cSteamID, "ctr_owner", SteamUser.GetSteamID().m_SteamID.ToString(CultureInfo.InvariantCulture)) && SteamMatchmaking.SetLobbyData(cSteamID, "ctr_owner_name", SteamFriends.GetPersonaName()) && SteamMatchmaking.SetLobbyData(cSteamID, "ctr_alive", SteamUtils.GetServerRealTime().ToString(CultureInfo.InvariantCulture)) && SteamMatchmaking.SetLobbyData(cSteamID, "ctr_started_at", sessionStartedAtUnix.ToString(CultureInfo.InvariantCulture));
			CSteamID steamIDLobby = cSteamID;
			int num3 = (int)visibility;
			SteamMatchmaking.SetLobbyData(steamIDLobby, "ctr_visibility", num3.ToString(CultureInfo.InvariantCulture));
			PublishCrewCounts(cSteamID);
			TryPublishPingLocation(cSteamID);
			if (!num2 || !SteamMatchmaking.SetLobbyJoinable(cSteamID, bLobbyJoinable: true))
			{
				SteamMatchmaking.LeaveLobby(cSteamID);
			}
			else
			{
				hostedInspectionLobby = cSteamID.m_SteamID;
			}
		}

		private static SteamLobbyBrowserEntry BuildInspectionEntry(CSteamID directory)
		{
			if (!CanInspectPlaytestSessions || !IsInspectionLobby(directory) || !ulong.TryParse(SteamMatchmaking.GetLobbyData(directory, "ctr_primary"), out var result) || result == 0L || !ulong.TryParse(SteamMatchmaking.GetLobbyData(directory, "ctr_owner"), out var result2) || result2 == 0L || result2 == SteamUser.GetSteamID().m_SteamID)
			{
				return null;
			}
			if (!long.TryParse(SteamMatchmaking.GetLobbyData(directory, "ctr_alive"), out var result3) || SteamUtils.GetServerRealTime() - result3 > 60)
			{
				return null;
			}
			int num = ReadCrewCapacity(directory);
			string lobbyData = SteamMatchmaking.GetLobbyData(directory, "ctr_owner_name");
			long.TryParse(SteamMatchmaking.GetLobbyData(directory, "ctr_started_at"), out var result4);
			int checkpoint = (int.TryParse(SteamMatchmaking.GetLobbyData(directory, "ctr_checkpoint"), out var result5) ? result5 : (-1));
			int result6;
			return WithJoinFilterData(directory, new SteamLobbyBrowserEntry(directory.m_SteamID, lobbyData + "'s Lobby", lobbyData, ReadCrewCount(directory, num), num, SteamMatchmaking.GetLobbyData(directory, "ctr_build"), SteamMatchmaking.GetLobbyData(directory, "ctr_map"), checkpoint, result4, EstimatePingMs(SteamMatchmaking.GetLobbyData(directory, "ctr_ping_loc")))
			{
				IsCompatible = IsCompatibleLobbyMetadata("needle_in_a_haystack", SteamMatchmaking.GetLobbyData(directory, "ctr_protocol"), SteamMatchmaking.GetLobbyData(directory, "ctr_build"), Application.version, SteamMatchmaking.GetLobbyData(directory, "ctr_build_guid"), GetLocalCompatibilityBuildId()),
				Visibility = ((int.TryParse(SteamMatchmaking.GetLobbyData(directory, "ctr_visibility"), out result6) && result6 >= 0 && result6 <= 2) ? result6 : (-1))
			});
		}

		private bool BeginInspectionJoin(ulong directoryId)
		{
			if (!CanInspectPlaytestSessions)
			{
				return false;
			}
			FinishInspectionJoin();
			requestedInspectionLobby = directoryId;
			inspectionNonce = Guid.NewGuid().ToString("N");
			inspectionJoinDeadline = Time.unscaledTime + 20f;
			joiningLobby = true;
			if (inspectionEntered == null)
			{
				inspectionEntered = CallResult<LobbyEnter_t>.Create(HandleInspectionEntered);
			}
			inspectionEntered.Set(SteamMatchmaking.JoinLobby(new CSteamID(directoryId)));
			SetStatus("Requesting admin spectator access...");
			return true;
		}

		private void HandleInspectionEntered(LobbyEnter_t result, bool ioFailure)
		{
			CSteamID cSteamID = new CSteamID(result.m_ulSteamIDLobby);
			bool flag = !ioFailure && result.m_EChatRoomEnterResponse == 1;
			if (requestedInspectionLobby != cSteamID.m_SteamID || !CanInspectPlaytestSessions)
			{
				if (flag)
				{
					SteamMatchmaking.LeaveLobby(cSteamID);
				}
			}
			else if (!flag || BuildInspectionEntry(cSteamID) == null || !ulong.TryParse(SteamMatchmaking.GetLobbyData(cSteamID, "ctr_primary"), out requestedPrimaryLobby) || !ulong.TryParse(SteamMatchmaking.GetLobbyData(cSteamID, "ctr_owner"), out requestedInspectionOwner) || SteamMatchmaking.GetLobbyOwner(cSteamID).m_SteamID != requestedInspectionOwner)
			{
				FailJoinedLobby("Could not join the session. Refresh the list and try again.");
			}
			else
			{
				SteamMatchmaking.SetLobbyMemberData(cSteamID, "ctr_inspect_request", inspectionNonce);
			}
		}

		private void TickInspectionJoin()
		{
			if (requestedInspectionLobby != 0L)
			{
				CSteamID steamIDLobby = new CSteamID(requestedInspectionLobby);
				if (Time.unscaledTime >= inspectionJoinDeadline || !CanInspectPlaytestSessions || (requestedPrimaryLobby != 0L && SteamMatchmaking.GetLobbyOwner(steamIDLobby).m_SteamID != requestedInspectionOwner))
				{
					FailJoinedLobby("Could not join the session. Refresh the list and try again.");
				}
				else if (requestedPrimaryLobby != 0L && !inspectionPrimaryJoinPending && !(Time.unscaledTime < nextPrimaryJoinAttempt) && !(SteamMatchmaking.GetLobbyData(steamIDLobby, "ctr_inspect_ack_" + SteamUser.GetSteamID().m_SteamID) != inspectionNonce))
				{
					inspectionPrimaryJoinPending = true;
					nextPrimaryJoinAttempt = Time.unscaledTime + 1f;
					lobbyEnterResult.Set(SteamMatchmaking.JoinLobby(new CSteamID(requestedPrimaryLobby)));
				}
			}
		}

		private void FinishInspectionJoin()
		{
			if (requestedInspectionLobby != 0L && steamInitialized)
			{
				SteamMatchmaking.LeaveLobby(new CSteamID(requestedInspectionLobby));
			}
			requestedInspectionLobby = 0uL;
			requestedPrimaryLobby = 0uL;
			requestedInspectionOwner = 0uL;
			inspectionNonce = null;
			inspectionPrimaryJoinPending = false;
		}

		private void LeaveInspectionLobbies()
		{
			FinishInspectionJoin();
			if (hostedInspectionLobby != 0L && steamInitialized)
			{
				CSteamID steamIDLobby = new CSteamID(hostedInspectionLobby);
				SteamMatchmaking.SetLobbyJoinable(steamIDLobby, bLobbyJoinable: false);
				SteamMatchmaking.LeaveLobby(steamIDLobby);
			}
			hostedInspectionLobby = 0uL;
		}

		public static bool IsOfficialSteamAppId(uint appId)
		{
			if (appId != 5085740 && appId != 5195130)
			{
				return appId == 5158470;
			}
			return true;
		}

		public static bool IsSupportedSteamBuildAppId(uint appId)
		{
			if (!IsOfficialSteamAppId(appId))
			{
				return appId == 5158470;
			}
			return true;
		}

		public static string FriendListStatus(int count)
		{
			if (count != 0)
			{
				return string.Format("Found {0} friend crew{1}", count, (count == 1) ? string.Empty : "s");
			}
			return "No friends are hosting a joinable crew";
		}

		public static string PublicListStatus(int count)
		{
			if (!CanInspectPlaytestSessions)
			{
				if (count != 0)
				{
					return string.Format("Found {0} public crew{1}", count, (count == 1) ? string.Empty : "s");
				}
				return "No compatible public crews found";
			}
			return GameLocalization.Format("Found {0} sessions", count);
		}

		public static string GetLocalPersonaNameOrEmpty()
		{
			try
			{
				return SteamAPI.IsSteamRunning() ? SteamFriends.GetPersonaName() : string.Empty;
			}
			catch (Exception)
			{
				return string.Empty;
			}
		}

		private void Reset()
		{
			networkSession = UnityEngine.Object.FindFirstObjectByType<GameNetworkSession>();
		}

		private void Awake()
		{
			ResolveSession();
			if (initializeOnAwake)
			{
				automaticInitializationAttempts = 1;
				InitializeSteam();
				nextSteamInitializationAttemptAt = Time.unscaledTime + 0.75f;
			}
		}

		private void OnEnable()
		{
			ResolveSession();
			if (networkSession != null)
			{
				networkSession.StatusChanged += HandleGameplaySessionStatusChanged;
				observedListeningGameplaySession = networkSession.IsListening;
			}
		}

		private void OnDisable()
		{
			if (networkSession != null)
			{
				networkSession.StatusChanged -= HandleGameplaySessionStatusChanged;
			}
		}

		private void Start()
		{
			if (!SteamDisabledForCurrentProcess() && steamInitialized && autoJoinInvites && TryReadLaunchLobbyId(out var lobbyId))
			{
				JoinLobby(lobbyId);
			}
		}

		private void Update()
		{
			if (SteamDisabledForCurrentProcess())
			{
				return;
			}
			if (initializeOnAwake && !steamInitialized && automaticInitializationAttempts < 20 && Time.unscaledTime >= nextSteamInitializationAttemptAt)
			{
				automaticInitializationAttempts++;
				InitializeSteam();
				nextSteamInitializationAttemptAt = Time.unscaledTime + 0.75f;
			}
			if (steamInitialized)
			{
				SteamAPI.RunCallbacks();
				TickPublicLobbyRequestTimeout();
				TickPlaytestInspection();
				NetworkingRecovery?.Tick();
				if (HasLobby && Time.unscaledTime >= nextOwnershipAuditAt)
				{
					nextOwnershipAuditAt = Time.unscaledTime + 0.5f;
					AuditUnexpectedLobbyOwnership();
				}
				if (HasLobby && networkSession != null && networkSession.IsHost && Time.unscaledTime >= nextPingLocationPublishAt)
				{
					pingLocationPublished = TryPublishPingLocation(new CSteamID(currentLobbyId));
					nextPingLocationPublishAt = Time.unscaledTime + (pingLocationPublished ? 30f : 1f);
				}
			}
		}

		private void OnDestroy()
		{
			NetworkingRecovery?.Dispose();
			NetworkingRecovery = null;
			isCreatingLobby = false;
			lobbyCreatedResult?.Cancel();
			LeaveLobby(publishStatus: false);
			lobbyCreatedResult?.Dispose();
			lobbyEnterResult?.Dispose();
			lobbyMatchListResult?.Dispose();
			lobbyJoinRequested?.Dispose();
			lobbyChatUpdated?.Dispose();
			lobbyDataUpdated?.Dispose();
			inspectionCreated?.Dispose();
			inspectionEntered?.Dispose();
			if (ownsSteamApi)
			{
				SteamAPI.Shutdown();
			}
			steamInitialized = false;
			ownsSteamApi = false;
		}

		private void OnValidate()
		{
			lobbyCapacity = Mathf.Clamp(lobbyCapacity, 1, 6);
		}

		public bool InitializeSteam()
		{
			if (SteamDisabledForCurrentProcess())
			{
				SetStatus(Application.isBatchMode ? "Steam disabled for batch-mode automation" : "Steam disabled by -ctr-no-steam");
				return false;
			}
			if (steamInitialized)
			{
				return true;
			}
			try
			{
				if (!restartCheckComplete && ShouldRestartThroughSteamForBuild(restartThroughSteamInPlayer, Application.isEditor, Debug.isDebugBuild) && SteamAPI.RestartAppIfNecessary(new AppId_t(SteamAppId)))
				{
					restartCheckComplete = true;
					SetStatus("Restarting through Steam...");
					Application.Quit();
					return false;
				}
				restartCheckComplete = true;
				ESteamAPIInitResult eSteamAPIInitResult = SteamAPI.InitEx(out var OutSteamErrMsg);
				if (eSteamAPIInitResult != ESteamAPIInitResult.k_ESteamAPIInitResult_OK)
				{
					string text = $"App ID {SteamAppId}; {eSteamAPIInitResult}; " + $"Steam running={SteamAPI.IsSteamRunning()}; {OutSteamErrMsg}";
					SetStatus(GameLocalization.Format("Steam initialization failed: {0}", text));
					return false;
				}
				ownsSteamApi = true;
				uint appId = SteamUtils.GetAppID().m_AppId;
				if (appId != SteamAppId)
				{
					SteamAPI.Shutdown();
					ownsSteamApi = false;
					SetStatus($"Steam is running App ID {appId}, but this build expects {SteamAppId}");
					return false;
				}
				steamInitialized = true;
				ResolveSession();
				if (networkSession != null)
				{
					NetworkingRecovery = new SteamRelayRecovery(() => Time.realtimeSinceStartupAsDouble, (string message) =>
					{
						Debug.Log(message);
					});
					SteamNetworkingUtils.InitRelayNetworkAccess();
					ESteamNetworkingAvailability eSteamNetworkingAvailability = SteamNetworkingSockets.InitAuthentication();
					ESteamNetworkingAvailability relayNetworkStatus = SteamNetworkingUtils.GetRelayNetworkStatus(out var pDetails);
					Debug.Log($"[Steam] Networking warmup: auth={eSteamNetworkingAvailability}; relay={relayNetworkStatus}; " + $"config={pDetails.m_eAvailNetworkConfig}; " + $"anyRelay={pDetails.m_eAvailAnyRelay}; debug='{pDetails.m_debugMsg}'.", this);
				}
				lobbyCreatedResult = CallResult<LobbyCreated_t>.Create(HandleLobbyCreated);
				lobbyEnterResult = CallResult<LobbyEnter_t>.Create(HandleLobbyEntered);
				lobbyMatchListResult = CallResult<LobbyMatchList_t>.Create(HandleLobbyMatchList);
				lobbyJoinRequested = Callback<GameLobbyJoinRequested_t>.Create(HandleLobbyJoinRequested);
				lobbyChatUpdated = Callback<LobbyChatUpdate_t>.Create(HandleLobbyChatUpdated);
				lobbyDataUpdated = Callback<LobbyDataUpdate_t>.Create(HandleLobbyDataUpdated);
				SetStatus("Steam ready as " + SteamFriends.GetPersonaName());
				return true;
			}
			catch (Exception ex)
			{
				NetworkingRecovery?.Dispose();
				NetworkingRecovery = null;
				if (ownsSteamApi)
				{
					SteamAPI.Shutdown();
				}
				steamInitialized = false;
				ownsSteamApi = false;
				SetStatus("Steam initialization failed: " + ex.Message);
				return false;
			}
		}

		public bool CreateForCurrentSession()
		{
			return CreateForCurrentSession(visibility);
		}

		public bool CreatePublicForCurrentSession()
		{
			return CreateForCurrentSession(PlatformLobbyVisibility.Public);
		}

		public bool CreateForCurrentSession(string lobbyName, PlatformLobbyVisibility requestedVisibility)
		{
			advertisedLobbyName = lobbyName?.Trim() ?? string.Empty;
			return CreateForCurrentSession(requestedVisibility);
		}

		private bool CreateForCurrentSession(PlatformLobbyVisibility requestedVisibility)
		{
			if (!steamInitialized && !InitializeSteam())
			{
				return false;
			}
			if (isCreatingLobby)
			{
				SetStatus("Steam lobby creation is already in progress");
				return false;
			}
			ResolveSession();
			if (networkSession == null || !networkSession.IsHost)
			{
				SetStatus("Start a Steam crew before creating its lobby");
				return false;
			}
			if (networkSession.IsRelaySession && string.IsNullOrWhiteSpace(networkSession.ActiveSessionCode))
			{
				SetStatus("Wait for the online session to finish starting before creating the Steam lobby");
				return false;
			}
			if (HasLobby)
			{
				LeaveLobby();
			}
			joiningLobby = false;
			isCreatingLobby = true;
			int steamMemberCapacity = GetSteamMemberCapacity(GetEffectiveLobbyCapacity());
			visibility = requestedVisibility;
			SteamAPICall_t steamAPICall_t = SteamMatchmaking.CreateLobby(ToSteamVisibility(requestedVisibility), steamMemberCapacity);
			if (steamAPICall_t == SteamAPICall_t.Invalid)
			{
				isCreatingLobby = false;
				SetStatus("Steam rejected the lobby creation request");
				return false;
			}
			lobbyCreatedResult.Set(steamAPICall_t);
			SetStatus("Creating Steam lobby...");
			return true;
		}

		public bool RefreshPublicLobbies()
		{
			if (isRefreshingPublicLobbies)
			{
				return false;
			}
			publicLobbies.Clear();
			browserCursor.Reset();
			excludedBrowserLobbies = 0;
			HasMorePublicLobbies = true;
			return LoadMorePublicLobbies();
		}

		public bool LoadMorePublicLobbies()
		{
			if (!steamInitialized && !InitializeSteam())
			{
				return false;
			}
			if (isRefreshingPublicLobbies || !HasMorePublicLobbies)
			{
				return false;
			}
			if (excludedBrowserLobbies >= 250)
			{
				HasMorePublicLobbies = false;
				return false;
			}
			isRefreshingPublicLobbies = true;
			publicLobbyRequestStartedAt = Time.unscaledTime;
			SteamMatchmaking.AddRequestLobbyListStringFilter("ctr_game", CanInspectPlaytestSessions ? "needle_playtest_inspection_v1" : "needle_in_a_haystack", ELobbyComparison.k_ELobbyComparisonEqual);
			if (!CanInspectPlaytestSessions)
			{
				SteamMatchmaking.AddRequestLobbyListStringFilter("ctr_protocol", "49", ELobbyComparison.k_ELobbyComparisonEqual);
				SteamMatchmaking.AddRequestLobbyListStringFilter("ctr_build", Application.version, ELobbyComparison.k_ELobbyComparisonEqual);
				SteamMatchmaking.AddRequestLobbyListStringFilter("ctr_build_guid", GetLocalCompatibilityBuildId(), ELobbyComparison.k_ELobbyComparisonEqual);
			}
			if (!IncludeFullLobbies)
			{
				SteamMatchmaking.AddRequestLobbyListFilterSlotsAvailable(1);
			}
			SteamMatchmaking.AddRequestLobbyListDistanceFilter(CanInspectPlaytestSessions ? ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide : PublicLobbyDistanceFilter);
			string text = (CanInspectPlaytestSessions ? "ctr_primary" : "ctr_browser_id");
			excludedBrowserLobbies = 0;
			foreach (ulong item in browserCursor.Seen)
			{
				string lobbyData = SteamMatchmaking.GetLobbyData(new CSteamID(item), text);
				if (!string.IsNullOrEmpty(lobbyData))
				{
					SteamMatchmaking.AddRequestLobbyListStringFilter(text, lobbyData, ELobbyComparison.k_ELobbyComparisonNotEqual);
					excludedBrowserLobbies++;
				}
			}
			SteamMatchmaking.AddRequestLobbyListResultCountFilter(50);
			lobbyMatchListResult.Set(SteamMatchmaking.RequestLobbyList());
			SetListStatus(CanInspectPlaytestSessions ? "Searching all sessions..." : "Searching for public crews...");
			return true;
		}

		public bool RefreshFriendLobbies()
		{
			if (!steamInitialized && !InitializeSteam())
			{
				return false;
			}
			friendLobbies.Clear();
			requestedFriendLobbyIds.Clear();
			int friendCount = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
			for (int i = 0; i < friendCount; i++)
			{
				if (SteamFriends.GetFriendGamePlayed(SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate), out var pFriendGameInfo) && pFriendGameInfo.m_gameID.AppID().m_AppId == SteamAppId && pFriendGameInfo.m_steamIDLobby.m_SteamID != 0L && pFriendGameInfo.m_steamIDLobby.m_SteamID != currentLobbyId && requestedFriendLobbyIds.Add(pFriendGameInfo.m_steamIDLobby.m_SteamID))
				{
					SteamMatchmaking.RequestLobbyData(pFriendGameInfo.m_steamIDLobby);
					SteamLobbyBrowserEntry steamLobbyBrowserEntry = BuildBrowserEntry(pFriendGameInfo.m_steamIDLobby);
					if (ListsInBrowser(steamLobbyBrowserEntry))
					{
						friendLobbies.Add(steamLobbyBrowserEntry);
					}
				}
			}
			SetListStatus(FriendListStatus(friendLobbies.Count));
			return true;
		}

		public void PublishGameplayProgress(string mapName, int checkpoint)
		{
			if (steamInitialized && HasLobby && !(networkSession == null) && networkSession.IsHost)
			{
				mapName = mapName ?? string.Empty;
				if (!string.Equals(publishedMapName, mapName, StringComparison.Ordinal) || publishedCheckpoint != checkpoint)
				{
					publishedMapName = mapName;
					publishedCheckpoint = checkpoint;
					CSteamID steamIDLobby = new CSteamID(currentLobbyId);
					SteamMatchmaking.SetLobbyData(steamIDLobby, "ctr_map", mapName);
					SteamMatchmaking.SetLobbyData(steamIDLobby, "ctr_checkpoint", checkpoint.ToString(CultureInfo.InvariantCulture));
				}
			}
		}

		public bool JoinLobby(ulong lobbyId)
		{
			if (joiningLobby || lobbyId == 0L || (!steamInitialized && !InitializeSteam()))
			{
				return false;
			}
			if (IsRedundantJoinRequest(lobbyId, currentLobbyId, networkSession != null && networkSession.IsListening, gameplayLobbyTransitionInProgress))
			{
				Debug.Log($"[Steam] Ignored a join request for lobby {lobbyId}: already in that crew.", this);
				return true;
			}
			if (HasLobby && currentLobbyId != lobbyId)
			{
				LeaveLobby();
			}
			if (IsInspectionLobby(new CSteamID(lobbyId)))
			{
				return BeginInspectionJoin(lobbyId);
			}
			CSteamID lobby = new CSteamID(lobbyId);
			if (CanInspectPlaytestSessions && ReadCrewCount(lobby, ReadCrewCapacity(lobby)) >= ReadCrewCapacity(lobby))
			{
				DeveloperAccessPolicy.JoinAsSpectator = true;
			}
			joiningLobby = true;
			SteamAPICall_t hAPICall = SteamMatchmaking.JoinLobby(new CSteamID(lobbyId));
			lobbyEnterResult.Set(hAPICall);
			SetStatus($"Joining Steam lobby {lobbyId}...");
			return true;
		}

		public bool ShowInviteOverlay()
		{
			if (!steamInitialized || !HasLobby)
			{
				SetStatus("Create or join a Steam lobby before opening invites");
				return false;
			}
			SteamFriends.ActivateGameOverlayInviteDialog(new CSteamID(currentLobbyId));
			return true;
		}

		public bool InviteUser(ulong platformUserId)
		{
			if (!steamInitialized || !HasLobby || platformUserId == 0L)
			{
				return false;
			}
			return SteamMatchmaking.InviteUserToLobby(new CSteamID(currentLobbyId), new CSteamID(platformUserId));
		}

		public void LeaveLobby()
		{
			LeaveLobby(publishStatus: true);
		}

		private void LeaveLobby(bool publishStatus)
		{
			LeaveInspectionLobbies();
			isCreatingLobby = false;
			joiningLobby = false;
			lobbyCreatedResult?.Cancel();
			lobbyEnterResult?.Cancel();
			if (steamInitialized && HasLobby)
			{
				CSteamID steamIDLobby = new CSteamID(currentLobbyId);
				if (SteamMatchmaking.GetLobbyOwner(steamIDLobby) == SteamUser.GetSteamID())
				{
					SteamMatchmaking.SetLobbyJoinable(steamIDLobby, bLobbyJoinable: false);
				}
				SteamMatchmaking.LeaveLobby(steamIDLobby);
				SteamFriends.ClearRichPresence();
			}
			currentLobbyId = 0uL;
			if (publishStatus)
			{
				SetStatus(LocalLaunchRequested ? "Local session ready" : (IsAvailable ? "Steam ready" : "Steam integration not configured"));
			}
		}

		private void HandleLobbyCreated(LobbyCreated_t result, bool ioFailure)
		{
			isCreatingLobby = false;
			if (ioFailure || result.m_eResult != EResult.k_EResultOK || result.m_ulSteamIDLobby == 0L)
			{
				SetStatus(ioFailure ? "Steam lobby creation failed due to an I/O error" : $"Steam lobby creation failed: {result.m_eResult}");
				return;
			}
			currentLobbyId = result.m_ulSteamIDLobby;
			if (!PublishCurrentSessionMetadata(new CSteamID(currentLobbyId)))
			{
				string message = statusMessage;
				LeaveLobbyPreservingStatus(message);
			}
			else
			{
				SetStatus($"Steam lobby {currentLobbyId} ready ({MemberCount}/{GetEffectiveLobbyCapacity()})");
				TickPlaytestInspection();
			}
		}

		private void HandleLobbyMatchList(LobbyMatchList_t result, bool ioFailure)
		{
			isRefreshingPublicLobbies = false;
			if (ioFailure)
			{
				SetStatus("Public lobby search failed due to a Steam I/O error");
				return;
			}
			int nLobbiesMatching = (int)result.m_nLobbiesMatching;
			int num = 0;
			for (int i = 0; i < nLobbiesMatching; i++)
			{
				CSteamID lobbyByIndex = SteamMatchmaking.GetLobbyByIndex(i);
				if (!browserCursor.Observe(lobbyByIndex.m_SteamID))
				{
					continue;
				}
				num++;
				if (lobbyByIndex.m_SteamID != 0L && lobbyByIndex.m_SteamID != currentLobbyId)
				{
					SteamLobbyBrowserEntry steamLobbyBrowserEntry = BuildBrowserEntry(lobbyByIndex);
					if (ListsInBrowser(steamLobbyBrowserEntry))
					{
						publicLobbies.Add(steamLobbyBrowserEntry);
					}
				}
			}
			HasMorePublicLobbies = nLobbiesMatching >= 50 && num > 0;
			SetListStatus(PublicListStatus(publicLobbies.Count));
		}

		private void SetListStatus(string message)
		{
			nextStatusIsList = true;
			SetStatus(message);
		}

		private void TickPublicLobbyRequestTimeout()
		{
			if (isRefreshingPublicLobbies && !(Time.unscaledTime - publicLobbyRequestStartedAt < 12f))
			{
				lobbyMatchListResult?.Cancel();
				isRefreshingPublicLobbies = false;
				HasMorePublicLobbies = false;
				Debug.LogWarning("[Steam] The public lobby list request timed out.", this);
				SetListStatus(PublicListStatus(publicLobbies.Count));
				RaiseChanged();
			}
		}

		private void HandleLobbyDataUpdated(LobbyDataUpdate_t update)
		{
			if (update.m_bSuccess == 0 || update.m_ulSteamIDLobby == 0L)
			{
				return;
			}
			ulong lobbyId = update.m_ulSteamIDLobby;
			RefreshBrowserListEntry(publicLobbies, lobbyId);
			RefreshBrowserListEntry(friendLobbies, lobbyId);
			if (requestedFriendLobbyIds.Contains(lobbyId) && lobbyId != currentLobbyId && !friendLobbies.Exists((SteamLobbyBrowserEntry entry) => entry.LobbyId == lobbyId))
			{
				SteamLobbyBrowserEntry steamLobbyBrowserEntry = BuildBrowserEntry(new CSteamID(lobbyId));
				if (ListsInBrowser(steamLobbyBrowserEntry))
				{
					friendLobbies.Add(steamLobbyBrowserEntry);
					RaiseChanged();
				}
			}
			if (update.m_ulSteamIDLobby == currentLobbyId)
			{
				AuditUnexpectedLobbyOwnership();
			}
		}

		private void RefreshBrowserListEntry(List<SteamLobbyBrowserEntry> list, ulong lobbyId)
		{
			for (int i = 0; i < list.Count; i++)
			{
				if (list[i].LobbyId == lobbyId)
				{
					SteamLobbyBrowserEntry steamLobbyBrowserEntry = BuildBrowserEntry(new CSteamID(lobbyId));
					if (!ListsInBrowser(steamLobbyBrowserEntry))
					{
						list.RemoveAt(i);
					}
					else
					{
						list[i] = steamLobbyBrowserEntry;
					}
					RaiseChanged();
					break;
				}
			}
		}

		private void HandleLobbyChatUpdated(LobbyChatUpdate_t _)
		{
			AuditUnexpectedLobbyOwnership();
			RaiseChanged();
		}

		private void HandleLobbyEntered(LobbyEnter_t result, bool ioFailure)
		{
			EChatRoomEnterResponse eChatRoomEnterResponse = (EChatRoomEnterResponse)result.m_EChatRoomEnterResponse;
			if (ioFailure || eChatRoomEnterResponse != EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
			{
				if (requestedPrimaryLobby != 0L && Time.unscaledTime < inspectionJoinDeadline)
				{
					inspectionPrimaryJoinPending = false;
					return;
				}
				joiningLobby = false;
				FinishInspectionJoin();
				SetStatus(ioFailure ? "Steam lobby join failed due to an I/O error" : $"Steam lobby join failed: {eChatRoomEnterResponse}");
				return;
			}
			if (requestedPrimaryLobby != 0L && (result.m_ulSteamIDLobby != requestedPrimaryLobby || SteamMatchmaking.GetLobbyOwner(new CSteamID(result.m_ulSteamIDLobby)).m_SteamID != requestedInspectionOwner))
			{
				SteamMatchmaking.LeaveLobby(new CSteamID(result.m_ulSteamIDLobby));
				FailJoinedLobby("Could not join the session. Refresh the list and try again.");
				return;
			}
			currentLobbyId = result.m_ulSteamIDLobby;
			FinishInspectionJoin();
			bool flag = joiningLobby;
			joiningLobby = false;
			AuditUnexpectedLobbyOwnership();
			if (!HasLobby)
			{
				return;
			}
			if (!flag && networkSession != null && networkSession.IsHost)
			{
				if (PublishCurrentSessionMetadata(new CSteamID(currentLobbyId)))
				{
					SetStatus($"Steam lobby {currentLobbyId} ready ({MemberCount}/{GetEffectiveLobbyCapacity()})");
				}
			}
			else
			{
				ConnectGameplayFromLobbyAsync(new CSteamID(currentLobbyId));
			}
		}

		private void HandleLobbyJoinRequested(GameLobbyJoinRequested_t request)
		{
			if (autoJoinInvites)
			{
				JoinLobby(request.m_steamIDLobby.m_SteamID);
			}
			else
			{
				SetStatus($"Steam lobby invite received: {request.m_steamIDLobby.m_SteamID}");
			}
		}

		private async Task ConnectGameplayFromLobbyAsync(CSteamID lobby)
		{
			gameplayLobbyTransitionInProgress = true;
			try
			{
				await ConnectGameplayFromLobbyCoreAsync(lobby);
			}
			catch (Exception ex)
			{
				FailJoinedLobby("Could not connect from Steam lobby: " + ex.Message);
			}
			finally
			{
				gameplayLobbyTransitionInProgress = false;
			}
		}

		private async Task ConnectGameplayFromLobbyCoreAsync(CSteamID lobby)
		{
			string lobbyData = SteamMatchmaking.GetLobbyData(lobby, "ctr_game");
			string lobbyData2 = SteamMatchmaking.GetLobbyData(lobby, "ctr_protocol");
			string lobbyData3 = SteamMatchmaking.GetLobbyData(lobby, "ctr_build");
			if (!IsCompatibleLobbyMetadata(advertisedBuildGuid: SteamMatchmaking.GetLobbyData(lobby, "ctr_build_guid"), game: lobbyData, protocol: lobbyData2, advertisedBuild: lobbyData3, localBuild: Application.version, localBuildGuid: GetLocalCompatibilityBuildId()))
			{
				string text = (string.IsNullOrWhiteSpace(lobbyData3) ? "unknown" : lobbyData3);
				FailJoinedLobby("Your friend's game is a different Steam build (" + text + "). Both players must fully close the game and update it in Steam before joining.");
				return;
			}
			ResolveSession();
			if (networkSession == null)
			{
				FailJoinedLobby("No GameNetworkSession is available to join gameplay");
				return;
			}
			if (networkSession.IsBusy)
			{
				FailJoinedLobby("Wait for the current network operation, then accept the invite again");
				return;
			}
			if (networkSession.CanStop)
			{
				await networkSession.ShutdownAsync();
			}
			else if (networkSession.IsListening)
			{
				FailJoinedLobby("Could not leave the current gameplay session");
				return;
			}
			string lobbyData4 = SteamMatchmaking.GetLobbyData(lobby, "ctr_transport");
			if (string.Equals(lobbyData4, "steam", StringComparison.Ordinal))
			{
				string lobbyData5 = SteamMatchmaking.GetLobbyData(lobby, "ctr_host_steamid");
				if (!GameNetworkSession.IsSteamSessionCode(lobbyData5))
				{
					FailJoinedLobby("Steam lobby has an unsupported gameplay transport");
					return;
				}
				await networkSession.JoinRelayByCodeAsync(lobbyData5);
				if (!networkSession.IsListening || networkSession.NetworkManager == null || !networkSession.NetworkManager.IsConnectedClient)
				{
					FailJoinedLobby(networkSession.LastError);
				}
				else
				{
					SetStatus($"Joined gameplay through Steam lobby {currentLobbyId}");
				}
			}
			else
			{
				string.Equals(lobbyData4, "relay", StringComparison.Ordinal);
				FailJoinedLobby(GameLocalization.Text("This crew uses an older network version. Both players must update the game."));
			}
		}

		private bool PublishCurrentSessionMetadata(CSteamID lobby)
		{
			ResolveSession();
			if (networkSession == null || !networkSession.IsHost)
			{
				return false;
			}
			bool flag = networkSession.IsRelaySession && networkSession.IsSteamNetworkingSession;
			if (!flag)
			{
				SetStatus(GameLocalization.Text("Waiting for Steam networking..."));
				return false;
			}
			string pchValue = "steam";
			string pchValue2 = SteamFriends.GetPersonaName() + "'s Lobby";
			sessionStartedAtUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
			bool flag2 = SteamMatchmaking.SetLobbyData(lobby, "ctr_game", "needle_in_a_haystack") && SteamMatchmaking.SetLobbyData(lobby, "ctr_protocol", "49") && SteamMatchmaking.SetLobbyData(lobby, "ctr_build", Application.version) && SteamMatchmaking.SetLobbyData(lobby, "ctr_build_guid", GetLocalCompatibilityBuildId()) && SteamMatchmaking.SetLobbyData(lobby, "ctr_lobby_name", pchValue2) && SteamMatchmaking.SetLobbyData(lobby, "ctr_transport", pchValue) && SteamMatchmaking.SetLobbyData(lobby, "ctr_browser_order", SteamLobbyPageCursor.Key(lobby.m_SteamID).ToString(CultureInfo.InvariantCulture)) && SteamMatchmaking.SetLobbyData(lobby, "ctr_browser_id", lobby.m_SteamID.ToString(CultureInfo.InvariantCulture)) && SteamMatchmaking.SetLobbyData(lobby, "ctr_started_at", sessionStartedAtUnix.ToString(CultureInfo.InvariantCulture)) && SteamMatchmaking.SetLobbyMemberLimit(lobby, GetSteamMemberCapacity(GetEffectiveLobbyCapacity())) && SteamMatchmaking.SetLobbyType(lobby, ToSteamVisibility(visibility));
			publishedMapName = string.Empty;
			publishedCheckpoint = -1;
			pingLocationPublished = TryPublishPingLocation(lobby);
			nextPingLocationPublishAt = Time.unscaledTime + (pingLocationPublished ? 30f : 1f);
			if (flag)
			{
				flag2 &= SteamMatchmaking.SetLobbyData(lobby, "ctr_host_steamid", networkSession.ActiveSessionCode);
				SteamMatchmaking.DeleteLobbyData(lobby, "ctr_relay_code");
			}
			if (!(flag2 & SteamMatchmaking.SetLobbyJoinable(lobby, flag2)))
			{
				SteamMatchmaking.SetLobbyJoinable(lobby, bLobbyJoinable: false);
				SetStatus("Steam lobby was created, but its connection metadata could not be published");
				return false;
			}
			SteamFriends.SetRichPresence("connect", $"+connect_lobby {currentLobbyId}");
			SteamFriends.SetRichPresence("status", "Searching for the needle");
			RaiseChanged();
			if (PlaytestInspectionEnabled)
			{
				PublishCrewCounts(lobby);
			}
			return true;
		}

		private static SteamLobbyBrowserEntry BuildBrowserEntry(CSteamID lobby)
		{
			if (IsInspectionLobby(lobby))
			{
				return BuildInspectionEntry(lobby);
			}
			if (!IsCompatibleLobbyMetadata(SteamMatchmaking.GetLobbyData(lobby, "ctr_game"), SteamMatchmaking.GetLobbyData(lobby, "ctr_protocol"), SteamMatchmaking.GetLobbyData(lobby, "ctr_build"), Application.version, SteamMatchmaking.GetLobbyData(lobby, "ctr_build_guid"), GetLocalCompatibilityBuildId()))
			{
				return null;
			}
			int num = ReadCrewCapacity(lobby);
			int memberCount = ReadCrewCount(lobby, num);
			CSteamID lobbyOwner = SteamMatchmaking.GetLobbyOwner(lobby);
			string text = ((lobbyOwner.m_SteamID == 0L) ? "Unknown crew" : SteamFriends.GetFriendPersonaName(lobbyOwner));
			string text2 = SteamMatchmaking.GetLobbyData(lobby, "ctr_lobby_name");
			if (string.IsNullOrWhiteSpace(text2))
			{
				text2 = (string.IsNullOrWhiteSpace(text) ? $"Crew {lobby.m_SteamID}" : (text + "'s Crew"));
			}
			long.TryParse(SteamMatchmaking.GetLobbyData(lobby, "ctr_started_at"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result);
			int.TryParse(SteamMatchmaking.GetLobbyData(lobby, "ctr_checkpoint"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result2);
			if (string.IsNullOrEmpty(SteamMatchmaking.GetLobbyData(lobby, "ctr_checkpoint")))
			{
				result2 = -1;
			}
			return WithJoinFilterData(lobby, new SteamLobbyBrowserEntry(lobby.m_SteamID, text2, text, memberCount, num, SteamMatchmaking.GetLobbyData(lobby, "ctr_build"), SteamMatchmaking.GetLobbyData(lobby, "ctr_map"), result2, result, EstimatePingMs(SteamMatchmaking.GetLobbyData(lobby, "ctr_ping_loc"))));
		}

		private static bool TryPublishPingLocation(CSteamID lobby)
		{
			try
			{
				if (SteamNetworkingUtils.GetLocalPingLocation(out var result) < 0f)
				{
					return false;
				}
				SteamNetworkingUtils.ConvertPingLocationToString(ref result, out var pszBuf, 512);
				if (!string.IsNullOrWhiteSpace(pszBuf))
				{
					return SteamMatchmaking.SetLobbyData(lobby, "ctr_ping_loc", pszBuf);
				}
			}
			catch (Exception)
			{
			}
			return false;
		}

		private static int EstimatePingMs(string serializedPingLocation)
		{
			if (string.IsNullOrWhiteSpace(serializedPingLocation))
			{
				return -1;
			}
			try
			{
				if (!SteamNetworkingUtils.ParsePingLocationString(serializedPingLocation, out var result))
				{
					return -1;
				}
				int num = SteamNetworkingUtils.EstimatePingTimeFromLocalHost(ref result);
				return (num >= 0) ? num : (-1);
			}
			catch (Exception)
			{
				return -1;
			}
		}

		private void AuditUnexpectedLobbyOwnership()
		{
			if (steamInitialized && HasLobby)
			{
				CSteamID steamIDLobby = new CSteamID(currentLobbyId);
				bool num = SteamMatchmaking.GetLobbyOwner(steamIDLobby) == SteamUser.GetSteamID();
				bool flag = networkSession != null && networkSession.IsHost && networkSession.IsListening;
				if (!(!num | flag))
				{
					SteamMatchmaking.SetLobbyJoinable(steamIDLobby, bLobbyJoinable: false);
					LeaveLobbyPreservingStatus("Steam lobby closed because its gameplay host left");
				}
			}
		}

		private void FailJoinedLobby(string failure)
		{
			LeaveLobby(publishStatus: false);
			SetStatus(string.IsNullOrWhiteSpace(failure) ? "Could not connect to gameplay from the Steam lobby" : failure, connectionFailure: true);
		}

		private static ELobbyType ToSteamVisibility(PlatformLobbyVisibility lobbyVisibility)
		{
			return lobbyVisibility switch
			{
				PlatformLobbyVisibility.Public => ELobbyType.k_ELobbyTypePublic, 
				PlatformLobbyVisibility.Private => ELobbyType.k_ELobbyTypePrivate, 
				_ => ELobbyType.k_ELobbyTypeFriendsOnly, 
			};
		}

		internal static bool IsRedundantJoinRequest(ulong requestedLobbyId, ulong currentLobbyId, bool gameplayListening, bool gameplayTransitionInProgress)
		{
			if (requestedLobbyId != 0L && requestedLobbyId == currentLobbyId)
			{
				return gameplayListening | gameplayTransitionInProgress;
			}
			return false;
		}

		public static bool IsCompatibleLobbyMetadata(string game, string protocol, string advertisedBuild, string localBuild, string advertisedBuildGuid, string localBuildGuid)
		{
			if (string.Equals(game, "needle_in_a_haystack", StringComparison.Ordinal) && string.Equals(protocol, "49", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(localBuild) && string.Equals(advertisedBuild, localBuild, StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(localBuildGuid))
			{
				return string.Equals(advertisedBuildGuid, localBuildGuid, StringComparison.Ordinal);
			}
			return false;
		}

		private static string GetLocalCompatibilityBuildId()
		{
			if (!string.IsNullOrWhiteSpace(Application.buildGUID))
			{
				return Application.buildGUID;
			}
			return "editor-" + Application.version;
		}

		private void ResolveSession()
		{
			if (networkSession == null)
			{
				networkSession = UnityEngine.Object.FindFirstObjectByType<GameNetworkSession>();
			}
		}

		private int GetEffectiveLobbyCapacity()
		{
			return Mathf.Clamp((networkSession != null) ? networkSession.SessionCapacity : lobbyCapacity, 1, 6);
		}

		private void HandleGameplaySessionStatusChanged()
		{
			if (networkSession == null)
			{
				return;
			}
			if (networkSession.IsListening)
			{
				observedListeningGameplaySession = true;
				if (HasLobby && networkSession.IsHost)
				{
					CSteamID steamIDLobby = new CSteamID(currentLobbyId);
					int steamMemberCapacity = GetSteamMemberCapacity(GetEffectiveLobbyCapacity());
					if (SteamMatchmaking.GetLobbyMemberLimit(steamIDLobby) != steamMemberCapacity)
					{
						SteamMatchmaking.SetLobbyMemberLimit(steamIDLobby, steamMemberCapacity);
					}
				}
			}
			else if (observedListeningGameplaySession && !networkSession.IsListening)
			{
				observedListeningGameplaySession = false;
				if (HasLobby && !gameplayLobbyTransitionInProgress)
				{
					string message = (string.IsNullOrWhiteSpace(networkSession.LastError) ? "Left Steam lobby because the gameplay session ended" : networkSession.LastError);
					LeaveLobbyPreservingStatus(message);
				}
			}
		}

		private void LeaveLobbyPreservingStatus(string message)
		{
			LeaveLobby(publishStatus: false);
			SetStatus(message);
		}

		private void SetStatus(string message, bool connectionFailure = false)
		{
			bool flag = nextStatusIsList;
			nextStatusIsList = false;
			string text = message ?? string.Empty;
			if (string.Equals(statusMessage, text, StringComparison.Ordinal) && explicitConnectionFailure == connectionFailure)
			{
				listStatus = flag;
				return;
			}
			explicitConnectionFailure = connectionFailure;
			statusMessage = text;
			listStatus = flag;
			if (HasConnectionError)
			{
				Debug.LogWarning("[Steam] " + text, this);
			}
			else
			{
				Debug.Log("[Steam] " + text, this);
			}
			RaiseChanged();
		}

		public static bool IsConnectionErrorStatus(string message)
		{
			if (string.IsNullOrWhiteSpace(message))
			{
				return false;
			}
			string text = message.Trim();
			if (text.IndexOf("failed", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("failure", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("error", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("unavailable", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("expects", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("could not", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("did not start", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("rejected", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("only accepts", StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf("not compiled", StringComparison.OrdinalIgnoreCase) < 0)
			{
				return text.IndexOf("not configured", StringComparison.OrdinalIgnoreCase) >= 0;
			}
			return true;
		}

		private void RaiseChanged()
		{
			Changed?.Invoke();
		}

		private static bool TryReadLaunchLobbyId(out ulong lobbyId)
		{
			string[] commandLineArgs = Environment.GetCommandLineArgs();
			for (int i = 0; i < commandLineArgs.Length - 1; i++)
			{
				if (string.Equals(commandLineArgs[i], "+connect_lobby", StringComparison.OrdinalIgnoreCase) && ulong.TryParse(commandLineArgs[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out lobbyId))
				{
					return lobbyId != 0;
				}
			}
			lobbyId = 0uL;
			return false;
		}

		internal static bool HasLocalLaunchArgument(string[] arguments)
		{
			if (arguments == null)
			{
				return false;
			}
			for (int i = 0; i < arguments.Length; i++)
			{
				if (string.Equals(arguments[i], "-ctr-no-steam", StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
			return false;
		}

		private static bool SteamDisabledForCurrentProcess()
		{
			if (global::RecoveryIsolation.Enabled) return true;
			if (RoyaleSession.IsDedicatedServer)
			{
				return true;
			}
			if (Application.isBatchMode)
			{
				return true;
			}
			return LocalLaunchRequested;
		}

		private static bool ShouldRestartThroughSteamForBuild(bool restartConfigured, bool isEditor, bool isDevelopmentBuild)
		{
			if (restartConfigured && !isEditor)
			{
				return !isDevelopmentBuild;
			}
			return false;
		}
	}
}


