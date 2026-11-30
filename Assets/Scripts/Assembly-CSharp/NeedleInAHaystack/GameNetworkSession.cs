using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkManager))]
	public sealed class GameNetworkSession : MonoBehaviour
	{
		internal const int DirectConnectionPayloadLength = 12;

		private static ulong localDirectClientToken;

		private readonly CrewKickBlockList _crewKickBlocks = new CrewKickBlockList();

		private readonly Dictionary<ulong, string> _crewIdentityKeys = new Dictionary<ulong, string>();

		private readonly HashSet<ulong> _crewKicksInFlight = new HashSet<ulong>();

		public const ushort DefaultDedicatedPort = 7777;

		private const int MinimumPlayers = 1;

		private const int MaximumPlayers = 6;

		internal const uint NetworkTickRate = 30u;

		private const byte ConnectionPayloadMagic0 = 78;

		private const byte ConnectionPayloadMagic1 = 72;

		private const byte ConnectionPayloadVersion = 1;

		private const byte PlayerConnectionRole = 0;

		private const byte SpectatorConnectionRole = 1;

		[Header("Network Components")]
		[SerializeField]
		private NetworkManager networkManager;

		[SerializeField]
		private UnityTransport unityTransport;

		[SerializeField]
		private bool persistAcrossScenes = true;

		[Header("Session")]
		[SerializeField]
		[Range(1f, 6f)]
		private int maxPlayers = 6;

		[SerializeField]
		private string sessionName = "Needle in a Haystack";

		[Header("Direct IP (QA Only)")]
		[SerializeField]
		private string directAddress = "127.0.0.1";

		[SerializeField]
		private int directPort = 7777;

		[SerializeField]
		private string hostListenAddress = "0.0.0.0";

		[Header("Relay")]
		[SerializeField]
		private string relayJoinCode = string.Empty;

		[Header("Runtime Status")]
		[SerializeField]
		private NetworkConnectionMode connectionMode;

		[SerializeField]
		private string statusMessage = "Offline";

		[SerializeField]
		private string lastError = string.Empty;

		[SerializeField]
		private bool isBusy;

		private IRelaySession _relaySession;

		private SteamNetworkingRelaySession steamRelaySession;

		private Action<NetworkManager.ConnectionApprovalRequest, NetworkManager.ConnectionApprovalResponse> _approvalHandler;

		private bool _ownsApprovalHandler;

		private bool _approvalWasEnabled;

		private bool _eventsHooked;

		private bool _relayEventsHooked;

		private bool _isStopping;

		private bool shutdownRequested;

		private readonly HashSet<ulong> _approvedPlayerClientIds = new HashSet<ulong>();

		private readonly HashSet<ulong> _approvedSpectatorClientIds = new HashSet<ulong>();

		private bool _localJoinAsSpectator;

		private bool relayStartupInProgress;

		private ulong? connectedLocalClientId;

		internal static ulong LocalDirectClientToken
		{
			get
			{
				while (localDirectClientToken == 0L)
				{
					localDirectClientToken = BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0);
				}
				return localDirectClientToken;
			}
		}

		public int RemovedCrewIdentityCount => _crewKickBlocks.Count;

		public NetworkManager NetworkManager => networkManager;

		public UnityTransport UnityTransport => unityTransport;

		public NetworkConnectionMode ConnectionMode => connectionMode;

		public string StatusMessage => statusMessage;

		public string LastError => lastError;

		public bool IsBusy => isBusy;

		public bool IsListening
		{
			get
			{
				if (networkManager != null)
				{
					return networkManager.IsListening;
				}
				return false;
			}
		}

		public bool IsHost
		{
			get
			{
				if (networkManager != null)
				{
					return networkManager.IsHost;
				}
				return false;
			}
		}

		public bool IsServer
		{
			get
			{
				if (networkManager != null)
				{
					return networkManager.IsServer;
				}
				return false;
			}
		}

		public bool IsClient
		{
			get
			{
				if (networkManager != null)
				{
					return networkManager.IsClient;
				}
				return false;
			}
		}

		public bool IsConnectedClient
		{
			get
			{
				if (networkManager != null)
				{
					return networkManager.IsConnectedClient;
				}
				return false;
			}
		}

		public bool IsLocalSpectatorClient
		{
			get
			{
				if (IsConnectedClient && !IsHost)
				{
					return _localJoinAsSpectator;
				}
				return false;
			}
		}

		public bool IsRelaySession
		{
			get
			{
				if (connectionMode != NetworkConnectionMode.RelayHost)
				{
					return connectionMode == NetworkConnectionMode.RelayClient;
				}
				return true;
			}
		}

		public bool IsSteamNetworkingSession => _relaySession is SteamNetworkingRelaySession;

		public bool CanStart
		{
			get
			{
				if (!isBusy && !_isStopping && !shutdownRequested && !IsListening)
				{
					if (_relaySession != null)
					{
						return !_relaySession.HasSession;
					}
					return true;
				}
				return false;
			}
		}

		public bool CanStop
		{
			get
			{
				if (!_isStopping)
				{
					if (!IsListening)
					{
						if (_relaySession != null)
						{
							return _relaySession.HasSession;
						}
						return false;
					}
					return true;
				}
				return false;
			}
		}

		public int SessionCapacity
		{
			get
			{
				if (!IsServer)
				{
					if (_relaySession == null || !_relaySession.HasSession)
					{
						return maxPlayers;
					}
					return Mathf.Clamp(_relaySession.MaxPlayers, 1, RoyaleSession.PlayerLimit);
				}
				return maxPlayers;
			}
		}

		public int ConnectedPlayerCount
		{
			get
			{
				if (networkManager != null && networkManager.IsListening && networkManager.IsServer)
				{
					return Mathf.Clamp(CountPlayableClients(networkManager), 0, maxPlayers);
				}
				if (_relaySession != null && _relaySession.HasSession)
				{
					return Mathf.Clamp(_relaySession.PlayerCount - ((!IsSteamNetworkingSession && IsLocalSpectatorClient) ? 1 : 0), 0, SessionCapacity);
				}
				if (networkManager == null || !networkManager.IsListening)
				{
					return 0;
				}
				if (!networkManager.IsConnectedClient)
				{
					return 0;
				}
				return 1;
			}
		}

		public int MaxPlayers
		{
			get
			{
				return maxPlayers;
			}
			set
			{
				if (connectionMode != NetworkConnectionMode.DedicatedServer)
				{
					maxPlayers = Mathf.Clamp(value, 1, 6);
					RaiseStatusChanged();
				}
			}
		}

		public string RelayJoinCode
		{
			get
			{
				return relayJoinCode;
			}
			set
			{
				relayJoinCode = value?.Trim().ToUpperInvariant() ?? string.Empty;
			}
		}

		public string ActiveSessionCode => _relaySession?.SessionCode ?? string.Empty;

		private static int ApprovalPlayerLimit => RoyaleSession.PlayerLimit;

		public event Action StatusChanged;

		public bool TryKickFromCrew(ulong clientId, out string failure)
		{
			failure = string.Empty;
			NetworkManager networkManager = this.networkManager;
			bool flag = networkManager != null && networkManager.IsServer;
			bool flag2 = networkManager != null && networkManager.IsListening;
			bool flag3 = (flag & flag2) && networkManager.ConnectedClients.ContainsKey(clientId);
			bool targetListedInRoster = flag3 && IsListedCrewMember(networkManager, clientId);
			if (!CrewKickPolicy.CanKick(flag, flag2, clientId, 0uL, flag3, targetListedInRoster))
			{
				failure = ((!flag || !flag2) ? "Only the host can remove crew members." : ((clientId == 0L) ? "The host cannot remove itself." : "That crew member is no longer connected."));
				return false;
			}
			if (!_crewKicksInFlight.Add(clientId))
			{
				return true;
			}
			string text = ResolveCrewIdentityKey(clientId);
			if (string.IsNullOrEmpty(text))
			{
				Debug.LogWarning(string.Format("[{0}] Removed client {1}, but its identity is ", "GameNetworkSession", clientId) + "unknown, so it cannot be blocked from rejoining.", this);
			}
			_crewKickBlocks.Block(text);
			PrepareRemovedByHostClose(clientId);
			networkManager.DisconnectClient(clientId, "The host removed you from this crew. You can't rejoin this session.");
			Debug.Log(string.Format("[{0}] The host removed client {1} from the crew.", "GameNetworkSession", clientId), this);
			return true;
		}

		internal static bool IsListedCrewMember(NetworkManager manager, ulong clientId)
		{
			if (manager == null || !manager.ConnectedClients.TryGetValue(clientId, out var value))
			{
				return false;
			}
			NetworkObject networkObject = value?.PlayerObject;
			if (networkObject == null || !networkObject.TryGetComponent<PhysicsPlayerController>(out var component))
			{
				return false;
			}
			return CrewKickPolicy.IsListedInCrewRoster(networkObject.IsSpawned && component.IsSpawned, component.IsDeveloperSpectator, component.IsAdminInvisible);
		}

		private void ApplyCrewKickApproval(NetworkManager.ConnectionApprovalRequest request, bool isServerPlayer, ref bool approved, ref bool createPlayerObject, ref string reason)
		{
			if (!isServerPlayer)
			{
				string text = ResolveConnectionIdentityKey(request.ClientNetworkId, request.Payload);
				if (_crewKickBlocks.IsBlocked(text))
				{
					approved = false;
					createPlayerObject = false;
					reason = "The host removed you from this crew. You can't rejoin this session.";
					PrepareRemovedByHostClose(request.ClientNetworkId);
					Debug.Log(string.Format("[{0}] Rejected client {1}: ", "GameNetworkSession", request.ClientNetworkId) + "the host removed this player from the session.", this);
				}
				else if (approved && !string.IsNullOrEmpty(text))
				{
					_crewIdentityKeys[request.ClientNetworkId] = text;
				}
			}
		}

		private string ResolveConnectionIdentityKey(ulong clientId, byte[] payload)
		{
			if (TryGetPlatformUserId(clientId, out var platformUserId) && platformUserId != 0L)
			{
				return CrewKickPolicy.SteamIdentityKey(platformUserId);
			}
			if (!TryReadDirectClientToken(payload, out var clientToken))
			{
				return null;
			}
			return CrewKickPolicy.DirectIdentityKey(clientToken);
		}

		private string ResolveCrewIdentityKey(ulong clientId)
		{
			if (TryGetPlatformUserId(clientId, out var platformUserId) && platformUserId != 0L)
			{
				return CrewKickPolicy.SteamIdentityKey(platformUserId);
			}
			if (!_crewIdentityKeys.TryGetValue(clientId, out var value))
			{
				return null;
			}
			return value;
		}

		private void PrepareRemovedByHostClose(ulong clientId)
		{
			if (networkManager?.NetworkConfig?.NetworkTransport is SteamNetworkingTransport steamNetworkingTransport)
			{
				ulong transportIdFromClientId = networkManager.GetTransportIdFromClientId(clientId);
				if (transportIdFromClientId != ulong.MaxValue)
				{
					steamNetworkingTransport.SetNextCloseReason(transportIdFromClientId, 1100, "Removed from the crew by the host");
				}
			}
		}

		private void ForgetCrewIdentity(ulong clientId)
		{
			_crewIdentityKeys.Remove(clientId);
			_crewKicksInFlight.Remove(clientId);
		}

		private void ResetCrewKickSession()
		{
			_crewKickBlocks.Clear();
			_crewIdentityKeys.Clear();
			_crewKicksInFlight.Clear();
		}

		private void ApplyDirectClientIdentity()
		{
			if (networkManager?.NetworkConfig != null)
			{
				networkManager.NetworkConfig.ConnectionData = BuildDirectConnectionPayload(_localJoinAsSpectator, LocalDirectClientToken);
			}
		}

		internal static byte[] BuildDirectConnectionPayload(bool spectator, ulong clientToken)
		{
			byte[] array = BuildConnectionPayload(spectator);
			byte[] array2 = new byte[12];
			Buffer.BlockCopy(array, 0, array2, 0, array.Length);
			for (int i = 0; i < 8; i++)
			{
				array2[array.Length + i] = (byte)(clientToken >> 8 * i);
			}
			return array2;
		}

		internal static bool TryReadDirectClientToken(byte[] payload, out ulong clientToken)
		{
			clientToken = 0uL;
			if (payload == null || payload.Length != 12 || payload[0] != 78 || payload[1] != 72 || payload[2] != 1 || (payload[3] != 0 && payload[3] != 1))
			{
				return false;
			}
			for (int i = 0; i < 8; i++)
			{
				clientToken |= (ulong)payload[4 + i] << 8 * i;
			}
			return clientToken != 0;
		}

		private string ResolveLocalDisconnectReason()
		{
			string transportDetail = null;
			int steamEndReason = 0;
			if (networkManager?.NetworkConfig?.NetworkTransport is SteamNetworkingTransport steamNetworkingTransport)
			{
				transportDetail = steamNetworkingTransport.LastDisconnectDetail;
				steamEndReason = steamNetworkingTransport.LastDisconnectReasonCode;
			}
			return CrewKickPolicy.ResolveClientDisconnectMessage(steamEndReason, transportDetail, (networkManager != null) ? networkManager.DisconnectReason : null);
		}

		private string ResolveStoppedSessionReason()
		{
			string serverReason = ((networkManager != null) ? networkManager.DisconnectReason : null);
			int steamEndReason = 0;
			if (networkManager?.NetworkConfig?.NetworkTransport is SteamNetworkingTransport steamNetworkingTransport)
			{
				steamEndReason = steamNetworkingTransport.LastDisconnectReasonCode;
			}
			return CrewKickPolicy.ResolveClientDisconnectMessage(steamEndReason, null, serverReason);
		}

		internal bool StartDedicatedServer(ushort port, string listenAddress, bool steamGameServer)
		{
			if (!RoyaleSession.IsDedicatedServer)
			{
				SetFailure("Only a dedicated server process can start a dedicated server.");
				return false;
			}
			if (!HasHostCampaignSlot())
			{
				SetFailure("The dedicated server has no match run to serve.");
				return false;
			}
			if (!TryPrepareForStart(requireNetworkManagerSingleton: false))
			{
				return false;
			}
			PrepareLocalConnectionIntent(joiningAsClient: false);
			maxPlayers = RoyaleSession.PlayerLimit;
			directPort = port;
			SteamNetworkingRelaySession.ConfigureApprovalTimeout(networkManager.NetworkConfig);
			if (steamGameServer)
			{
				SteamNetworkingTransport component = networkManager.GetComponent<SteamNetworkingTransport>();
				if (component == null)
				{
					SetFailure("The dedicated server has no SteamNetworkingTransport.");
					return false;
				}
				component.UseGameServerApi = true;
				networkManager.NetworkConfig.NetworkTransport = component;
			}
			else
			{
				string listenAddress2 = (string.IsNullOrWhiteSpace(listenAddress) ? "0.0.0.0" : listenAddress.Trim());
				unityTransport.SetConnectionData("127.0.0.1", port, listenAddress2);
			}
			connectionMode = NetworkConnectionMode.DedicatedServer;
			if (!networkManager.StartServer())
			{
				connectionMode = NetworkConnectionMode.Offline;
				SetFailure(steamGameServer ? "NGO could not start the Steam dedicated server." : $"Could not listen on UDP port {port}. Another server may already be using it.");
				return false;
			}
			RoyaleServerGuard.AttachServer(this);
			SetStatus(steamGameServer ? "Dedicated server listening for Steam players" : $"Dedicated server listening on UDP port {port}");
			return true;
		}

		internal async Task<bool> JoinRoyaleServerAsync(ulong serverSteamId)
		{
			if (serverSteamId == 0L)
			{
				SetFailure("The Needle Royale server has no Steam identity.");
				return false;
			}
			if (!TryPrepareForStart(requireNetworkManagerSingleton: true))
			{
				return false;
			}
			PrepareLocalConnectionIntent(joiningAsClient: true);
			isBusy = true;
			relayStartupInProgress = true;
			connectionMode = NetworkConnectionMode.RelayClient;
			SetStatus("Joining a Needle Royale server...");
			try
			{
				NetworkConfig networkConfig = networkManager.NetworkConfig;
				networkConfig.ConnectionData = await RoyaleMatchmaking.CreateAuthenticatedPayloadAsync(networkManager.NetworkConfig.ConnectionData);
				relayJoinCode = serverSteamId.ToString(CultureInfo.InvariantCulture);
				await _relaySession.JoinByCodeAsync(relayJoinCode);
				relayJoinCode = _relaySession.SessionCode;
				SetStatus(BuildActiveStatus());
				return true;
			}
			catch (Exception ex)
			{
				connectionMode = NetworkConnectionMode.Offline;
				SetFailure("Online join failed: " + ex.Message);
				return false;
			}
			finally
			{
				relayStartupInProgress = false;
				isBusy = false;
				RaiseStatusChanged();
			}
		}

		private bool TryAuthenticateRoyaleServerPlayer(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
		{
			if (connectionMode != NetworkConnectionMode.DedicatedServer || request.ClientNetworkId == 0L)
			{
				return false;
			}
			TryGetPlatformUserId(request.ClientNetworkId, out var platformUserId);
			if (platformUserId != 0L && RoyaleServerGuard.IsBanned(platformUserId))
			{
				RoyaleServerGuard.LogReject(platformUserId, request.ClientNetworkId, "banned");
				RejectRoyaleConnection(response, "You are banned from this Needle Royale server.");
				return true;
			}
			if (request.Payload != null && request.Payload.Length > 8192)
			{
				RoyaleServerGuard.LogReject(platformUserId, request.ClientNetworkId, $"connection payload of {request.Payload.Length} bytes");
				RejectRoyaleConnection(response, "Invalid connection request.");
				return true;
			}
			return RoyaleServerSteam.TryAuthenticate(networkManager, request, response, platformUserId, ApproveAuthenticatedConnection);
		}

		internal void RefreshRoyalePlayerLimit()
		{
			if (connectionMode == NetworkConnectionMode.DedicatedServer && maxPlayers != RoyaleSession.PlayerLimit)
			{
				maxPlayers = RoyaleSession.PlayerLimit;
				RaiseStatusChanged();
			}
		}

		private void ApplyRoyaleAdminCapacity(ulong clientId, bool isServerPlayer, bool spectatorRequested, int playerCount, ref bool approved, ref bool createPlayerObject, ref bool reservePlayerSlot, ref string reason)
		{
			if (RoyaleAdminMayExceedCap(approved, isServerPlayer, spectatorRequested, RoyaleSession.IsServerSession, playerCount, DeveloperAccessPolicy.IsAuthorizedNetworkClient(networkManager, clientId)))
			{
				approved = true;
				reservePlayerSlot = true;
				createPlayerObject = networkManager != null && networkManager.NetworkConfig.PlayerPrefab != null;
				reason = string.Empty;
				Debug.Log($"[Royale] An admin joins past the player cap ({playerCount}/{RoyaleSession.PlayerLimit}).");
			}
		}

		internal static bool RoyaleAdminMayExceedCap(bool approved, bool isServerPlayer, bool spectatorRequested, bool royale, int playerCount, bool admin)
		{
			if ((!approved && !isServerPlayer && !spectatorRequested) & royale & admin)
			{
				return playerCount < 53;
			}
			return false;
		}

		internal static void RejectRoyaleConnection(NetworkManager.ConnectionApprovalResponse response, string reason)
		{
			response.Approved = false;
			response.CreatePlayerObject = false;
			response.PlayerPrefabHash = null;
			response.Position = null;
			response.Rotation = null;
			response.Reason = reason ?? string.Empty;
			response.Pending = false;
		}

		internal void KickFromRoyaleServer(ulong clientId, string reason)
		{
			if (!(networkManager == null) && networkManager.IsServer && networkManager.IsListening && clientId != 0L && networkManager.ConnectedClients.ContainsKey(clientId))
			{
				networkManager.DisconnectClient(clientId, reason);
			}
		}

		public static int CountPlayableClients(NetworkManager manager)
		{
			if (manager == null || !manager.IsListening)
			{
				return 0;
			}
			int num = 0;
			foreach (NetworkClient connectedClients in manager.ConnectedClientsList)
			{
				if (connectedClients?.PlayerObject != null && connectedClients.PlayerObject.IsSpawned)
				{
					num++;
				}
			}
			return num;
		}

		public static bool IsPlayableClient(NetworkManager manager, ulong clientId)
		{
			if (manager != null && manager.IsListening && manager.ConnectedClients.TryGetValue(clientId, out var value) && value?.PlayerObject != null)
			{
				return value.PlayerObject.IsSpawned;
			}
			return false;
		}

		internal static bool CanSpawnSpectatorPlayer(bool authorized, bool connected, bool approvedSpectator, bool alreadyHasPlayer, int occupiedPlayerSlots)
		{
			if ((authorized & connected & approvedSpectator) && !alreadyHasPlayer && occupiedPlayerSlots >= 0)
			{
				return occupiedPlayerSlots < RoyaleSession.PlayerLimit;
			}
			return false;
		}

		internal bool TrySpawnSpectatorPlayerServer(ulong clientId)
		{
			if (networkManager == null || !networkManager.IsServer || !networkManager.IsListening)
			{
				return false;
			}
			bool connected = networkManager.ConnectedClients.TryGetValue(clientId, out var value);
			if (!CanSpawnSpectatorPlayer(DeveloperAccessPolicy.IsAuthorizedNetworkClient(networkManager, clientId), connected, _approvedSpectatorClientIds.Contains(clientId), value?.PlayerObject != null, Mathf.Max(CountPlayableClients(networkManager), _approvedPlayerClientIds.Count)) || networkManager.NetworkConfig.PlayerPrefab == null || !PlayerSpawnPoint.TryGetPose(clientId, out var pose))
			{
				return false;
			}
			_approvedPlayerClientIds.Add(clientId);
			GameObject gameObject = null;
			try
			{
				gameObject = UnityEngine.Object.Instantiate(networkManager.NetworkConfig.PlayerPrefab, pose.position, pose.rotation);
				gameObject.GetComponent<NetworkObject>().SpawnAsPlayerObject(clientId);
				HaystackDirector.ActiveServerDirector?.HandleClientConnected(clientId);
				_approvedSpectatorClientIds.Remove(clientId);
				RaiseStatusChanged();
				return true;
			}
			catch (Exception exception)
			{
				_approvedPlayerClientIds.Remove(clientId);
				if (gameObject != null)
				{
					NetworkObject component = gameObject.GetComponent<NetworkObject>();
					if (component != null && component.IsSpawned)
					{
						component.Despawn();
					}
					else
					{
						UnityEngine.Object.Destroy(gameObject);
					}
				}
				Debug.LogException(exception, this);
				return false;
			}
		}

		private void HandleGameplayPlayerSpawned(PhysicsPlayerController player)
		{
			if (!(player == null) && player.IsOwner && _localJoinAsSpectator)
			{
				_localJoinAsSpectator = false;
				DeveloperAccessPolicy.JoinAsSpectator = false;
				FilmCameraController.FinishNetworkSpectatorView();
				RaiseStatusChanged();
			}
		}

		public bool TryGetPlatformUserId(ulong clientId, out ulong platformUserId, bool includeDisconnected = false)
		{
			platformUserId = 0uL;
			if (networkManager?.NetworkConfig?.NetworkTransport is SteamNetworkingTransport steamNetworkingTransport)
			{
				ulong num = ((clientId == 0L) ? steamNetworkingTransport.ServerClientId : networkManager.GetTransportIdFromClientId(clientId));
				if (num != ulong.MaxValue)
				{
					return steamNetworkingTransport.TryGetPlatformUserId(num, out platformUserId);
				}
				return false;
			}
			if (_relaySession is UnityRelaySession unityRelaySession)
			{
				return unityRelaySession.TryGetPlatformUserId(clientId, out platformUserId, includeDisconnected);
			}
			return false;
		}

		private void Reset()
		{
			ResolveReferences();
		}

		private void Awake()
		{
			ResolveReferences();
			steamRelaySession = new SteamNetworkingRelaySession(this);
			_relaySession = steamRelaySession;
			Application.runInBackground = true;
			if (persistAcrossScenes && Application.isPlaying)
			{
				UnityEngine.Object.DontDestroyOnLoad(base.gameObject);
			}
		}

		private void Start()
		{
		}

		private void OnEnable()
		{
			ResolveReferences();
			HookNetworkEvents();
			HookRelayEvents();
			PhysicsPlayerController.Spawned += HandleGameplayPlayerSpawned;
			InstallPlayerLimitApproval();
		}

		private void OnDisable()
		{
			UnhookNetworkEvents();
			UnhookRelayEvents();
			PhysicsPlayerController.Spawned -= HandleGameplayPlayerSpawned;
			RemovePlayerLimitApproval();
		}

		private void OnValidate()
		{
			maxPlayers = Mathf.Clamp(maxPlayers, 1, 6);
			relayJoinCode = relayJoinCode?.Trim().ToUpperInvariant() ?? string.Empty;
		}

		public bool StartLocalHost()
		{

			return StartUnityTransportHost("127.0.0.1", "Single-player session ready");
		}

		private bool StartUnityTransportHost(string listenAddress, string successStatus)
		{
			if (!HasHostCampaignSlot())
			{
				SetFailure("Select or create a campaign save slot before hosting a crew.");
				return false;
			}
			if (!TryPrepareForStart(requireNetworkManagerSingleton: false))
			{
				return false;
			}
			PrepareLocalConnectionIntent(joiningAsClient: false);
			connectionMode = NetworkConnectionMode.DirectHost;

			unityTransport.SetConnectionData("127.0.0.1", 0, string.IsNullOrWhiteSpace(listenAddress) ? "127.0.0.1" : listenAddress);
			if (!networkManager.StartHost())
			{
				connectionMode = NetworkConnectionMode.Offline;
				SetFailure("Could not start the local single-player session.");
				return false;
			}
			SetStatus(successStatus);
			return true;
		}

		public void BeginRelayHost()
		{
			HostRelayAsync();
		}

		public void BeginRelayJoin()
		{
			JoinRelayByCodeAsync(relayJoinCode);
		}

		public void BeginShutdown()
		{
			ShutdownAsync();
		}

		private void Update()
		{
			if (shutdownRequested && !isBusy && !_isStopping)
			{
				shutdownRequested = false;
				BeginShutdown();
			}
		}

		public async Task HostRelayAsync()
		{
			if (global::RecoveryIsolation.Enabled) { StartLocalHost(); return; }
			if (!HasHostCampaignSlot())
			{
				SetFailure("Select or create a campaign save slot before hosting a crew.");
			}
			else
			{
				if (!TryPrepareForStart(requireNetworkManagerSingleton: true))
				{
					return;
				}
				PrepareLocalConnectionIntent(joiningAsClient: false);
				isBusy = true;
				relayStartupInProgress = true;
				connectionMode = NetworkConnectionMode.RelayHost;
				SetStatus("Starting the online crew session...");
				try
				{
					await _relaySession.HostAsync(maxPlayers, sessionName);
					relayJoinCode = _relaySession.SessionCode;
					SetStatus(BuildActiveStatus());
				}
				catch (Exception ex)
				{
					connectionMode = NetworkConnectionMode.Offline;
					SetFailure("Online host failed: " + ex.Message);
				}
				finally
				{
					relayStartupInProgress = false;
					isBusy = false;
					RaiseStatusChanged();
				}
			}
		}

		public Task JoinRelayAsync()
		{
			return JoinRelayByCodeAsync(relayJoinCode);
		}

		public async Task JoinRelayByCodeAsync(string sessionCode)
		{
			if (!TryPrepareForStart(requireNetworkManagerSingleton: true))
			{
				return;
			}
			if (!IsSteamSessionCode(sessionCode))
			{
				SetFailure(GameLocalization.Text("This crew uses an older network version. Both players must update the game."));
				return;
			}
			PrepareLocalConnectionIntent(joiningAsClient: true);
			relayJoinCode = sessionCode?.Trim().ToUpperInvariant() ?? string.Empty;
			isBusy = true;
			relayStartupInProgress = true;
			connectionMode = NetworkConnectionMode.RelayClient;
			SetStatus("Joining the online crew session...");
			try
			{
				await _relaySession.JoinByCodeAsync(relayJoinCode);
				relayJoinCode = _relaySession.SessionCode;
				SetStatus(BuildActiveStatus());
			}
			catch (Exception ex)
			{
				connectionMode = NetworkConnectionMode.Offline;
				SetFailure("Online join failed: " + ex.Message);
			}
			finally
			{
				relayStartupInProgress = false;
				isBusy = false;
				RaiseStatusChanged();
			}
		}

		public async Task ShutdownAsync()
		{
			if (_isStopping)
			{
				return;
			}
			NeedleVictoryCinematic.EndNetworkSession(preserveCompletedArena: true);
			if (isBusy)
			{
				shutdownRequested = true;
				if (relayStartupInProgress && networkManager != null && networkManager.IsListening && !networkManager.IsServer)
				{
					networkManager.Shutdown();
				}
				return;
			}
			shutdownRequested = false;
			if (!IsListening && (_relaySession == null || !_relaySession.HasSession))
			{
				connectionMode = NetworkConnectionMode.Offline;
				SetStatus("Offline");
				UnityEngine.Object.FindFirstObjectByType<CampaignSessionDirector>()?.ReturnOfflineToMenu();
				return;
			}
			isBusy = true;
			_isStopping = true;
			SetStatus("Leaving session...");
			try
			{
				if (networkManager != null && networkManager.IsServer)
				{
					HaystackDirector.CheckpointBeforeSessionShutdownServer();
					CampaignProgressService.Instance?.FlushActiveRunState();
				}
				if (_relaySession != null && _relaySession.HasSession)
				{
					await _relaySession.LeaveAsync();
				}
				else if (networkManager != null && networkManager.IsListening)
				{
					networkManager.Shutdown();
				}
				while (networkManager != null && (networkManager.IsListening || networkManager.ShutdownInProgress))
				{
					await Task.Yield();
				}
				connectionMode = NetworkConnectionMode.Offline;
				SetStatus("Offline");
			}
			catch (Exception ex)
			{
				SetFailure("Could not leave the session cleanly: " + ex.Message);
			}
			finally
			{
				_isStopping = false;
				isBusy = false;
				RaiseStatusChanged();
			}
		}

#if UNITY_EDITOR
		private static void RemoveDuplicateEditorMessageRegistrations()
		{
			const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static |
				System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
			Type provider = typeof(NetworkManager).Assembly.GetType("Unity.Netcode.ILPPMessageProvider");
			var registrations = provider?.GetField("__network_message_types", flags)?.GetValue(null) as System.Collections.IList;
			if (registrations == null) return;

			var expected = provider.GetMethod("GetMessageTypesMap", flags)?.Invoke(null, null) as System.Collections.IDictionary;
			if (expected == null || registrations.Count <= expected.Count) return;

			var messageType = registrations[0].GetType().GetField("MessageType",
				System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
			var unique = new Dictionary<Type, object>(expected.Count);
			var duplicates = new List<int>();
			for (int i = 0; i < registrations.Count; i++)
			{
				object entry = registrations[i];
				if (entry == null || !(messageType?.GetValue(entry) is Type type) || !expected.Contains(type)) return;
				if (unique.TryGetValue(type, out object existing))
				{
					if (!existing.Equals(entry)) return;
					duplicates.Add(i);
				}
				else unique.Add(type, entry);
			}
			if (unique.Count != expected.Count) return;

			// The vendored Netcode registration callback can run again in the same editor domain.
			for (int i = duplicates.Count - 1; i >= 0; i--) registrations.RemoveAt(duplicates[i]);
			Debug.Log($"[GameNetworkSession] Removed {duplicates.Count} duplicate editor Netcode registrations.");
		}
#endif

		private bool TryPrepareForStart(bool requireNetworkManagerSingleton)
		{
			if (isBusy || _isStopping || shutdownRequested)
			{
				SetFailure("A session operation is already in progress.");
				return false;
			}
#if UNITY_EDITOR
			RemoveDuplicateEditorMessageRegistrations();
#endif
			ResolveReferences();
			if (networkManager == null || (!requireNetworkManagerSingleton && unityTransport == null))
			{
				SetFailure(requireNetworkManagerSingleton ? "GameNetworkSession needs a NetworkManager component." : "Local hosting needs NetworkManager and UnityTransport components.");
				return false;
			}
			if (requireNetworkManagerSingleton && IsSteamNetworkingSession && networkManager.GetComponent<SteamNetworkingTransport>() == null)
			{
				SetFailure("Steam networking needs a SteamNetworkingTransport component.");
				return false;
			}
			if (networkManager.IsListening || networkManager.ShutdownInProgress)
			{
				SetFailure("Leave the current network session before starting another one.");
				return false;
			}
			if (_relaySession != null && _relaySession.HasSession)
			{
				SetFailure("Leave the current Steam session before starting another one.");
				return false;
			}
			if (requireNetworkManagerSingleton && NetworkManager.Singleton != networkManager)
			{
				SetFailure("Steam networking requires this NetworkManager to be the active NGO singleton.");
				return false;
			}
			if (!requireNetworkManagerSingleton)
			{
				unityTransport.MaxPacketQueueSize = Math.Max(2048, unityTransport.MaxPacketQueueSize);
				unityTransport.UseWebSockets = false;
				unityTransport.UseEncryption = false;
				networkManager.NetworkConfig.NetworkTransport = unityTransport;
			}
			networkManager.NetworkConfig.ProtocolVersion = 46;
			networkManager.NetworkConfig.TickRate = 30u;
			_approvedPlayerClientIds.Clear();
			_approvedSpectatorClientIds.Clear();
			ResetCrewKickSession();
			InstallPlayerLimitApproval();
			return true;
		}

		private void PrepareLocalConnectionIntent(bool joiningAsClient)
		{
			_localJoinAsSpectator = joiningAsClient && DeveloperAccessPolicy.IsLocalDeveloper && DeveloperAccessPolicy.JoinAsSpectator;
			if (joiningAsClient && DeveloperAccessPolicy.IsLocalDeveloper)
			{
				DeveloperAccessPolicy.JoinAsSpectator = false;
			}
			if (networkManager?.NetworkConfig != null)
			{
				networkManager.NetworkConfig.ConnectionData = BuildConnectionPayload(_localJoinAsSpectator);
			}
		}

		private void ClearLocalConnectionIntent()
		{
			_localJoinAsSpectator = false;
			if (networkManager?.NetworkConfig != null && !networkManager.IsListening)
			{
				networkManager.NetworkConfig.ConnectionData = BuildConnectionPayload(spectator: false);
			}
		}

		internal static byte[] BuildConnectionPayload(bool spectator)
		{
			byte[] obj = new byte[4] { 78, 72, 1, 0 };
			obj[3] = (byte)(spectator ? 1 : 0);
			return obj;
		}

		internal static bool ConnectionPayloadRequestsSpectator(byte[] payload)
		{
			if (payload != null && payload.Length >= 4 && (payload.Length == 4 || payload.Length == 12 || SteamRelayAuthentication.TryDecodePayload(payload, out var _, out var _)) && payload[0] == 78 && payload[1] == 72 && payload[2] == 1)
			{
				return payload[3] == 1;
			}
			return false;
		}

		private void ResolveReferences()
		{
			if (networkManager == null)
			{
				networkManager = GetComponent<NetworkManager>();
			}
			if (unityTransport == null)
			{
				unityTransport = GetComponent<UnityTransport>();
			}
		}

		private void HookNetworkEvents()
		{
			if (!_eventsHooked && !(networkManager == null))
			{
				networkManager.OnServerStarted += HandleServerStarted;
				networkManager.OnClientConnectedCallback += HandleClientConnected;
				networkManager.OnClientDisconnectCallback += HandleClientDisconnected;
				networkManager.OnServerStopped += HandleNetworkStopped;
				networkManager.OnClientStopped += HandleNetworkStopped;
				networkManager.OnTransportFailure += HandleTransportFailure;
				_eventsHooked = true;
			}
		}

		private void UnhookNetworkEvents()
		{
			if (_eventsHooked && !(networkManager == null))
			{
				networkManager.OnServerStarted -= HandleServerStarted;
				networkManager.OnClientConnectedCallback -= HandleClientConnected;
				networkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
				networkManager.OnServerStopped -= HandleNetworkStopped;
				networkManager.OnClientStopped -= HandleNetworkStopped;
				networkManager.OnTransportFailure -= HandleTransportFailure;
				_eventsHooked = false;
			}
		}

		internal static bool IsSteamSessionCode(string code)
		{
			string text = code?.Trim();
			if (text != null && text.Length == 17 && ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var result) && result >> 56 == 1)
			{
				return ((result >> 52) & 0xF) == 1;
			}
			return false;
		}

		private void HookRelayEvents()
		{
			if (!_relayEventsHooked && _relaySession != null)
			{
				_relaySession.Changed += HandleRelaySessionChanged;
				_relayEventsHooked = true;
			}
		}

		private void UnhookRelayEvents()
		{
			if (_relayEventsHooked && _relaySession != null)
			{
				_relaySession.Changed -= HandleRelaySessionChanged;
				_relayEventsHooked = false;
			}
		}

		private void InstallPlayerLimitApproval()
		{
			if (!(networkManager == null) && !_ownsApprovalHandler && !networkManager.IsListening && networkManager.ConnectionApprovalCallback == null)
			{
				_approvalHandler = ApproveConnection;
				_approvalWasEnabled = networkManager.NetworkConfig.ConnectionApproval;
				networkManager.NetworkConfig.ConnectionApproval = true;
				networkManager.ConnectionApprovalCallback = _approvalHandler;
				_ownsApprovalHandler = true;
			}
		}

		private void RemovePlayerLimitApproval()
		{
			if (!_ownsApprovalHandler || networkManager == null || networkManager.IsListening)
			{
				return;
			}
			if (networkManager.ConnectionApprovalCallback == _approvalHandler)
			{
				networkManager.ConnectionApprovalCallback = null;
				if (!networkManager.IsListening)
				{
					networkManager.NetworkConfig.ConnectionApproval = _approvalWasEnabled;
				}
			}
			_approvalHandler = null;
			_ownsApprovalHandler = false;
		}

		private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
		{
			if ((!(_relaySession is UnityRelaySession unityRelaySession) || !unityRelaySession.TryAuthenticate(request, response, ApproveAuthenticatedConnection)) && !TryAuthenticateRoyaleServerPlayer(request, response))
			{
				ApproveAuthenticatedConnection(request, response);
			}
		}

		private void ApproveAuthenticatedConnection(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
		{
			bool flag = request.ClientNetworkId == 0;
			bool flag2 = !flag && ConnectionPayloadRequestsSpectator(request.Payload);
			bool spectatorAuthorized = !flag2 || DeveloperAccessPolicy.IsAuthorizedNetworkClient(networkManager, request.ClientNetworkId);
			bool isAlreadyApprovedPlayer = _approvedPlayerClientIds.Contains(request.ClientNetworkId);
			bool isAlreadyApprovedSpectator = _approvedSpectatorClientIds.Contains(request.ClientNetworkId);
			int num = CountPlayableClients(networkManager);
			int num2 = Mathf.Max(num, _approvedPlayerClientIds.Count);
			bool approved = EvaluateConnectionApproval(flag, flag2, spectatorAuthorized, isAlreadyApprovedPlayer, isAlreadyApprovedSpectator, num, num2, maxPlayers, networkManager != null && networkManager.NetworkConfig.PlayerPrefab != null, out var createPlayerObject, out var reservePlayerSlot, out var reason);
			ApplyRoyaleAdminCapacity(request.ClientNetworkId, flag, flag2, Mathf.Max(num, num2), ref approved, ref createPlayerObject, ref reservePlayerSlot, ref reason);
			if (approved && !flag2 && CompetitiveRace.Active != null && !CompetitiveRace.Active.CanAdmit(request.ClientNetworkId))
			{
				approved = false;
				createPlayerObject = false;
				reason = "This race has already started.";
			}
			ApplyCrewKickApproval(request, flag, ref approved, ref createPlayerObject, ref reason);
			if (approved)
			{
				if (reservePlayerSlot)
				{
					_approvedPlayerClientIds.Add(request.ClientNetworkId);
				}
				else
				{
					_approvedSpectatorClientIds.Add(request.ClientNetworkId);
				}
			}
			response.Approved = approved;
			response.CreatePlayerObject = createPlayerObject;
			response.PlayerPrefabHash = null;
			response.Position = null;
			response.Rotation = null;
			if ((approved & createPlayerObject) && PlayerSpawnPoint.TryGetPose(request.ClientNetworkId, out var pose))
			{
				response.Position = pose.position;
				response.Rotation = pose.rotation;
			}
			response.Pending = false;
			response.Reason = reason;
		}

		internal static bool EvaluateConnectionApproval(bool isServerPlayer, bool spectatorRequested, bool spectatorAuthorized, bool isAlreadyApprovedPlayer, bool isAlreadyApprovedSpectator, int currentPlayerCount, int reservedPlayerCount, int maxPlayerCount, bool hasPlayerPrefab, out bool createPlayerObject, out bool reservePlayerSlot, out string reason)
		{
			bool flag = !isServerPlayer && (isAlreadyApprovedSpectator || (spectatorRequested && !isAlreadyApprovedPlayer));
			bool flag2 = flag && !isAlreadyApprovedSpectator && !spectatorAuthorized;
			bool flag3 = isAlreadyApprovedPlayer | isAlreadyApprovedSpectator;
			bool flag4 = Mathf.Max(currentPlayerCount, reservedPlayerCount) < Mathf.Clamp(maxPlayerCount, 1, ApprovalPlayerLimit);
			bool flag5 = !flag2 && (isServerPlayer | flag3 | flag | flag4);
			reservePlayerSlot = flag5 && !flag;
			createPlayerObject = reservePlayerSlot & hasPlayerPrefab;
			reason = (flag5 ? string.Empty : (flag2 ? "Spectator access is restricted to an authorized administrator." : $"Session is full ({Mathf.Clamp(maxPlayerCount, 1, ApprovalPlayerLimit)} players)."));
			return flag5;
		}

		private void HandleServerStarted()
		{
			NeedleRunFunStats.Reset();
			SessionRecapCapture.BeginRun();
			if (!_isStopping)
			{
				SetStatus(BuildActiveStatus());
			}
		}

		private void HandleClientConnected(ulong clientId)
		{
			if (networkManager != null && clientId == networkManager.LocalClientId)
			{
				NeedleVictoryCinematic.BeginNetworkSession();
			}
			if (networkManager != null && !networkManager.IsServer && clientId == networkManager.LocalClientId)
			{
				connectedLocalClientId = clientId;
			}
			if (networkManager != null && !networkManager.IsServer && clientId == networkManager.LocalClientId)
			{
				SessionRecapCapture.BeginRun();
			}
			if (!_isStopping)
			{
				SetStatus(BuildActiveStatus());
			}
		}

		private void HandleClientDisconnected(ulong clientId)
		{
			_approvedPlayerClientIds.Remove(clientId);
			_approvedSpectatorClientIds.Remove(clientId);
			ForgetCrewIdentity(clientId);
			if (_isStopping || relayStartupInProgress)
			{
				RaiseStatusChanged();
			}
			else if (networkManager != null && (clientId == networkManager.LocalClientId || clientId == connectedLocalClientId) && !networkManager.IsServer)
			{
				string reason = ResolveLocalDisconnectReason();
				ForceClientOfflineAfterHostLoss(reason);
			}
			else
			{
				SetStatus(BuildActiveStatus());
			}
		}

		private void ForceClientOfflineAfterHostLoss(string reason)
		{
			if (!_isStopping)
			{
				NeedleVictoryCinematic.EndNetworkSession();
				_isStopping = true;
				isBusy = true;
				connectionMode = NetworkConnectionMode.Offline;
				_approvedPlayerClientIds.Clear();
				_approvedSpectatorClientIds.Clear();
				SetFailure(string.IsNullOrWhiteSpace(reason) ? "Disconnected from host." : reason);
				FinishUnexpectedHostLossAsync(reason);
			}
		}

		private async Task FinishUnexpectedHostLossAsync(string reason)
		{
			_ = 1;
			try
			{
				while (networkManager != null && (networkManager.IsListening || networkManager.ShutdownInProgress))
				{
					await Task.Yield();
				}
				if (_relaySession != null && _relaySession.HasSession)
				{
					await _relaySession.LeaveAsync();
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[GameNetworkSession] Host-loss cleanup: " + ex.Message, this);
			}
			finally
			{
				_approvedPlayerClientIds.Clear();
				_approvedSpectatorClientIds.Clear();
				connectionMode = NetworkConnectionMode.Offline;
				_isStopping = false;
				isBusy = false;
				ClearLocalConnectionIntent();
				SetFailure(string.IsNullOrWhiteSpace(reason) ? "Disconnected from host." : reason);
			}
		}

		private void HandleNetworkStopped(bool _)
		{
			if (connectedLocalClientId.HasValue && !_isStopping && !relayStartupInProgress)
			{
				ForceClientOfflineAfterHostLoss(ResolveStoppedSessionReason());
			}
			connectedLocalClientId = null;
			_approvedPlayerClientIds.Clear();
			_approvedSpectatorClientIds.Clear();
			if (relayStartupInProgress)
			{
				RaiseStatusChanged();
				return;
			}
			connectionMode = NetworkConnectionMode.Offline;
			ClearLocalConnectionIntent();
			if (_isStopping)
			{
				RaiseStatusChanged();
			}
			else
			{
				SetStatus("Offline");
			}
		}

		private void HandleTransportFailure()
		{
			if (!_isStopping && !relayStartupInProgress)
			{
				SetFailure("The network transport stopped unexpectedly.");
			}
		}

		private void HandleRelaySessionChanged()
		{
			if (!_isStopping)
			{
				if (relayStartupInProgress)
				{
					IRelaySession relaySession = _relaySession;
					if (relaySession == null || !relaySession.HasSession)
					{
						goto IL_0024;
					}
				}
				if (_relaySession == null || !_relaySession.HasSession)
				{
					if (IsRelaySession)
					{
						connectionMode = NetworkConnectionMode.Offline;
						SetStatus("Offline");
					}
					else
					{
						RaiseStatusChanged();
					}
				}
				else
				{
					SetStatus(BuildActiveStatus());
				}
				return;
			}
			goto IL_0024;
			IL_0024:
			RaiseStatusChanged();
		}

		private string BuildActiveStatus()
		{
			switch (connectionMode)
			{
			case NetworkConnectionMode.DirectHost:
				if (maxPlayers > 1)
				{
					return $"Direct host on port {directPort} ({ConnectedPlayerCount}/{maxPlayers})";
				}
				return "Single-player session ready";
			case NetworkConnectionMode.RelayHost:
				if (!string.IsNullOrEmpty(ActiveSessionCode))
				{
					return $"Steam crew ready ({ConnectedPlayerCount}/{SessionCapacity})";
				}
				return $"Starting Steam crew ({ConnectedPlayerCount}/{SessionCapacity})";
			case NetworkConnectionMode.RelayClient:
				return $"Steam crew connected ({ConnectedPlayerCount}/{SessionCapacity})";
			case NetworkConnectionMode.DedicatedServer:
				return $"Dedicated server ({ConnectedPlayerCount}/{maxPlayers})";
			default:
				return "Offline";
			}
		}

		private void SetStatus(string message)
		{
			statusMessage = message;
			lastError = string.Empty;
			Debug.Log("[GameNetworkSession] " + message, this);
			RaiseStatusChanged();
		}

		public async void EndSessionWithError(string message)
		{
			await ShutdownAsync();
			SetFailure(message);
		}

		private void SetFailure(string message)
		{
			statusMessage = message;
			lastError = message;
			Debug.LogWarning("[GameNetworkSession] " + message, this);
			RaiseStatusChanged();
		}

		private void RaiseStatusChanged()
		{
			StatusChanged?.Invoke();
		}

		private static bool HasHostCampaignSlot()
		{
			CampaignProgressService instance = CampaignProgressService.Instance;
			if (instance != null && instance.HasSelectedSlot)
			{
				return instance.SelectedSlotHasRun;
			}
			return false;
		}
	}
}

