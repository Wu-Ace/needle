using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Steamworks;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class SteamNetworkingTransport : NetworkTransport
	{
		private enum LocalRole
		{
			Inactive = 0,
			Server = 1,
			Client = 2
		}

		private struct QueuedEvent
		{
			public NetworkEvent Type;

			public ulong ClientId;

			public byte[] Data;

			public int Length;
		}

		private const int MaxMessagesPerReceive = 64;

		private LocalRole role;

		private bool gameServer;

		private bool callbacksAreGameServer;

		private readonly HashSet<ulong> guardClosed = new HashSet<ulong>();

		private const int GuardEndReason = 1042;

		private HSteamListenSocket listenSocket = HSteamListenSocket.Invalid;

		private HSteamNetPollGroup pollGroup = HSteamNetPollGroup.Invalid;

		private HSteamNetConnection serverConnection = HSteamNetConnection.Invalid;

		private readonly Dictionary<ulong, HSteamNetConnection> connectionsByClientId = new Dictionary<ulong, HSteamNetConnection>();

		private readonly Dictionary<ulong, ulong> platformUserIdsByClientId = new Dictionary<ulong, ulong>();

		private readonly Dictionary<ulong, (int Reason, string Detail)> pendingCloseReasons = new Dictionary<ulong, (int, string)>();

		private readonly Queue<QueuedEvent> pendingEvents = new Queue<QueuedEvent>();

		private readonly IntPtr[] receiveBuffer = new IntPtr[64];

		private byte[] lastPolledData;

		private Callback<SteamNetConnectionStatusChangedCallback_t> connectionStatusChanged;

		private EResult lastSendFailure = EResult.k_EResultOK;

		private NetworkManager sessionManager;

		private float clientStartedAt;

		private int sentPackets;

		private int receivedPackets;

		private readonly Dictionary<ulong, SteamSnapshotStream> snapshotStreams = new Dictionary<ulong, SteamSnapshotStream>();

		private int lastSnapshotPumpFrame = -1;

		private float nextBacklogCheck;

		private readonly Dictionary<ulong, float> backlogLoggedAt = new Dictionary<ulong, float>();

		internal const int ConnectedTimeoutMilliseconds = 45000;

		internal const int InitialTimeoutMilliseconds = 45000;

		internal const int SendRateMinimumBytes = 131072;

		internal const int SendRateMaximumBytes = 4194304;

		internal const int SendBufferBytes = 4194304;

		public ulong TargetSteamId { get; set; }

		public string LastDisconnectDetail { get; private set; } = string.Empty;

		public int LastDisconnectReasonCode { get; private set; }

		public bool UseGameServerApi { get; set; }

		public override ulong ServerClientId => 0uL;

		internal int ReceivedPackets => receivedPackets;

		public override void Initialize(NetworkManager networkManager = null)
		{
			sessionManager = networkManager;
		}

		public override bool StartServer()
		{
			try
			{
				gameServer = UseGameServerApi;
				guardClosed.Clear();
				ResetSessionDiagnostics();
				EnsureCallbacksHooked();
				WarmSteamNetworking("host");
				pollGroup = (gameServer ? SteamGameServerNetworkingSockets.CreatePollGroup() : SteamNetworkingSockets.CreatePollGroup());
				if (pollGroup == HSteamNetPollGroup.Invalid)
				{
					LastDisconnectDetail = "Steam could not create its gameplay receive queue.";
					Debug.LogError("[SteamNetworkingTransport] " + LastDisconnectDetail, this);
					Shutdown();
					return false;
				}
				SteamNetworkingConfigValue_t[] array = CreateRelayOnlyOptions();
				listenSocket = (gameServer ? SteamGameServerNetworkingSockets.CreateListenSocketP2P(0, array.Length, array) : SteamNetworkingSockets.CreateListenSocketP2P(0, array.Length, array));
				if (listenSocket == HSteamListenSocket.Invalid)
				{
					LastDisconnectDetail = "Steam could not open the P2P gameplay listen socket.";
					Debug.LogError("[SteamNetworkingTransport] " + LastDisconnectDetail, this);
					Shutdown();
					return false;
				}
				role = LocalRole.Server;
				Debug.Log("[SteamNetworkingTransport] " + (gameServer ? "Dedicated server" : "Host") + " listening on virtual port 0 " + $"(socket {listenSocket.m_HSteamListenSocket}, poll group {pollGroup.m_HSteamNetPollGroup}).", this);
				return true;
			}
			catch (Exception ex)
			{
				LastDisconnectDetail = "Steam could not start the gameplay host: " + ex.Message;
				Debug.LogError("[SteamNetworkingTransport] " + LastDisconnectDetail, this);
				Shutdown();
				return false;
			}
		}

		public override bool StartClient()
		{
			if (TargetSteamId == 0L)
			{
				Debug.LogError("SteamNetworkingTransport.StartClient needs TargetSteamId set first.", this);
				return false;
			}
			try
			{
				gameServer = false;
				ResetSessionDiagnostics();
				EnsureCallbacksHooked();
				WarmSteamNetworking("client");
				SteamNetworkingIdentity identityRemote = default;
				identityRemote.SetSteamID64(TargetSteamId);
				SteamNetworkingConfigValue_t[] array = CreateRelayOnlyOptions();
				serverConnection = SteamNetworkingSockets.ConnectP2P(ref identityRemote, 0, array.Length, array);
				if (serverConnection == HSteamNetConnection.Invalid)
				{
					LastDisconnectDetail = $"Steam could not begin a P2P connection to {TargetSteamId}.";
					Debug.LogError("[SteamNetworkingTransport] " + LastDisconnectDetail, this);
					return false;
				}
				role = LocalRole.Client;
				clientStartedAt = Time.realtimeSinceStartup;
				sentPackets = (receivedPackets = 0);
				Debug.Log($"[SteamNetworkingTransport] Connecting to SteamID {TargetSteamId} on virtual port 0 " + $"(connection {serverConnection.m_HSteamNetConnection}).", this);
				return true;
			}
			catch (Exception ex)
			{
				LastDisconnectDetail = $"Steam could not connect to {TargetSteamId}: {ex.Message}";
				Debug.LogError("[SteamNetworkingTransport] " + LastDisconnectDetail, this);
				Shutdown();
				return false;
			}
		}

		public override void Send(ulong clientId, ArraySegment<byte> payload, NetworkDelivery networkDelivery)
		{
			if (!TryResolveConnection(clientId, out var connection) || payload.Array == null || payload.Count <= 0)
			{
				return;
			}
			bool flag = networkDelivery != NetworkDelivery.Unreliable && networkDelivery != NetworkDelivery.UnreliableSequenced;
			try
			{
				if (flag)
				{
					Stream(clientId).Enqueue(payload);
					Stream(clientId).Flush((ArraySegment<byte> packet) => SendFrame(connection, packet, reliable: true));
					return;
				}
				byte[] array = ArrayPool<byte>.Shared.Rent(payload.Count + 12);
				try
				{
					SteamSnapshotStream.WriteHeader(array, payload.Count, 0);
					Buffer.BlockCopy(payload.Array, payload.Offset, array, 12, payload.Count);
					SendFrame(connection, new ArraySegment<byte>(array, 0, payload.Count + 12), reliable: false);
				}
				finally
				{
					ArrayPool<byte>.Shared.Return(array);
				}
			}
			catch (Exception ex)
			{
				FailSnapshotTransfer(clientId, ex.Message);
			}
		}

		private SteamSnapshotStream Stream(ulong id)
		{
			if (!snapshotStreams.TryGetValue(id, out var value))
			{
				snapshotStreams.Add(id, value = new SteamSnapshotStream());
			}
			return value;
		}

		private bool SendFrame(HSteamNetConnection connection, ArraySegment<byte> packet, bool reliable)
		{
			GCHandle gCHandle = GCHandle.Alloc(packet.Array, GCHandleType.Pinned);
			try
			{
				int nSendFlags = 1 | (reliable ? 8 : 0);
				IntPtr pData = IntPtr.Add(gCHandle.AddrOfPinnedObject(), packet.Offset);
				EResult eResult = (gameServer ? SteamGameServerNetworkingSockets.SendMessageToConnection(connection, pData, (uint)packet.Count, nSendFlags, out var pOutMessageNumber) : SteamNetworkingSockets.SendMessageToConnection(connection, pData, (uint)packet.Count, nSendFlags, out pOutMessageNumber));
				switch (eResult)
				{
				case EResult.k_EResultOK:
					sentPackets++;
					return true;
				case EResult.k_EResultLimitExceeded:
					return false;
				default:
					if (reliable)
					{
						throw new IOException($"Steam reliable send failed: {eResult} ({packet.Count} bytes).");
					}
					return false;
				}
			}
			finally
			{
				gCHandle.Free();
			}
		}

		private void FailSnapshotTransfer(ulong id, string reason)
		{
			LastDisconnectDetail = reason;
			Debug.LogError($"[SteamNetworkingTransport] Transfer for client {id} failed: {reason}", this);
			if (TryResolveConnection(id, out var connection))
			{
				HandleConnectionClosed(connection);
			}
		}

		private void MeasureReliableBacklog()
		{
			if (role != LocalRole.Server || Time.unscaledTime < nextBacklogCheck)
			{
				return;
			}
			nextBacklogCheck = Time.unscaledTime + 0.25f;
			int num = 0;
			foreach (KeyValuePair<ulong, HSteamNetConnection> item in connectionsByClientId)
			{
				int num2 = (snapshotStreams.TryGetValue(item.Key, out var value) ? value.QueuedBytes : 0);
				SteamNetConnectionRealTimeStatus_t status = default;
				bool flag = false;
				try
				{
					SteamNetConnectionRealTimeLaneStatus_t lanes = default;
					flag = GetRealTimeStatus(item.Value, ref status, ref lanes) == EResult.k_EResultOK;
					if (flag)
					{
						num2 += Math.Max(0, status.m_cbPendingReliable);
					}
				}
				catch (Exception)
				{
				}
				num = Math.Max(num, num2);
				if (flag)
				{
					NetworkBacklog.ReportLink(item.Key, num2, Math.Max(0, status.m_cbPendingUnreliable), (int)Math.Max(0L, Math.Min(2147483647L, status.m_usecQueueTime.m_SteamNetworkingMicroseconds / 1000)), status.m_nPing, status.m_nSendRateBytesPerSecond, status.m_flOutBytesPerSec);
				}
				else
				{
					NetworkBacklog.ReportLink(item.Key, num2, 0, -1, -1, 0, 0f);
				}
				LogBacklog(item.Key, num2, flag ? new SteamNetConnectionRealTimeStatus_t?(status) : ((SteamNetConnectionRealTimeStatus_t?)null));
			}
			NetworkBacklog.LargestReliableBytes = num;
		}

		private void LogBacklog(ulong clientId, int pending, SteamNetConnectionRealTimeStatus_t? status)
		{
			float unscaledTime = Time.unscaledTime;
			bool flag = backlogLoggedAt.TryGetValue(clientId, out var value);
			if (pending < 524288)
			{
				if (flag && pending < 262144)
				{
					backlogLoggedAt.Remove(clientId);
					Debug.Log($"[NetworkBacklog] Player {clientId} caught up ({pending / 1024} KB waiting).");
				}
			}
			else if (!flag || !(unscaledTime - value < 10f))
			{
				backlogLoggedAt[clientId] = unscaledTime;
				string arg = "";
				if (status.HasValue)
				{
					SteamNetConnectionRealTimeStatus_t valueOrDefault = status.GetValueOrDefault();
					float num = ((valueOrDefault.m_nSendRateBytesPerSecond > 0) ? ((float)(pending + Math.Max(0, valueOrDefault.m_cbPendingUnreliable)) / (float)valueOrDefault.m_nSendRateBytesPerSecond) : 0f);
					arg = $", about {num:0.0} s behind; sending {valueOrDefault.m_flOutBytesPerSec / 1024f:0} KB/s of {valueOrDefault.m_nSendRateBytesPerSecond / 1024} KB/s allowed," + $" ping {valueOrDefault.m_nPing} ms, packets arriving {valueOrDefault.m_flConnectionQualityLocal:P0} here / {valueOrDefault.m_flConnectionQualityRemote:P0} there";
				}
				Debug.LogWarning($"[NetworkBacklog] Player {clientId}: {pending / 1024} KB waiting to be sent{arg}.");
			}
		}

		internal string DescribeServerConnection()
		{
			if (role != LocalRole.Client || serverConnection == HSteamNetConnection.Invalid)
			{
				return string.Empty;
			}
			try
			{
				SteamNetConnectionRealTimeStatus_t pStatus = default;
				SteamNetConnectionRealTimeLaneStatus_t pLanes = default;
				if (SteamNetworkingSockets.GetConnectionRealTimeStatus(serverConnection, ref pStatus, 0, ref pLanes) != EResult.k_EResultOK)
				{
					return string.Empty;
				}
				return $"ping {pStatus.m_nPing} ms, packets arriving {pStatus.m_flConnectionQualityLocal:P0} here / {pStatus.m_flConnectionQualityRemote:P0} at the host, " + $"receiving {pStatus.m_flInBytesPerSec / 1024f:0} KB/s";
			}
			catch (Exception)
			{
				return string.Empty;
			}
		}

		private void PumpSnapshotTransfers()
		{
			if (lastSnapshotPumpFrame == Time.frameCount)
			{
				return;
			}
			lastSnapshotPumpFrame = Time.frameCount;
			MeasureReliableBacklog();
			ulong id = 0uL;
			string text = null;
			foreach (KeyValuePair<ulong, SteamSnapshotStream> snapshotStream in snapshotStreams)
			{
				if (!snapshotStream.Value.HasPendingOutgoing || !TryResolveConnection(snapshotStream.Key, out var connection))
				{
					continue;
				}
				try
				{
					snapshotStream.Value.Flush((ArraySegment<byte> packet) => SendFrame(connection, packet, reliable: true));
				}
				catch (Exception ex)
				{
					id = snapshotStream.Key;
					text = ex.Message;
					break;
				}
			}
			if (text != null)
			{
				FailSnapshotTransfer(id, text);
			}
		}

		public override NetworkEvent PollEvent(out ulong clientId, out ArraySegment<byte> payload, out float receiveTime)
		{
			PumpSnapshotTransfers();
			ReleaseLastPolledData();
			if (pendingEvents.Count == 0)
			{
				ReceivePendingMessages();
			}
			if (pendingEvents.Count > 0)
			{
				QueuedEvent queuedEvent = pendingEvents.Dequeue();
				clientId = queuedEvent.ClientId;
				lastPolledData = queuedEvent.Data;
				payload = ((queuedEvent.Data != null) ? new ArraySegment<byte>(queuedEvent.Data, 0, queuedEvent.Length) : default(ArraySegment<byte>));
				receiveTime = Time.realtimeSinceStartup;
				return queuedEvent.Type;
			}
			clientId = 0uL;
			payload = default;
			receiveTime = Time.realtimeSinceStartup;
			return NetworkEvent.Nothing;
		}

		public bool SetNextCloseReason(ulong clientId, int reason, string detail)
		{
			if (role != LocalRole.Server || !connectionsByClientId.ContainsKey(clientId))
			{
				return false;
			}
			pendingCloseReasons[clientId] = (reason, detail ?? string.Empty);
			return true;
		}

		public override void DisconnectRemoteClient(ulong clientId)
		{
			bool flag = pendingCloseReasons.Remove(clientId, out (int, string) value);
			if (role == LocalRole.Server && connectionsByClientId.TryGetValue(clientId, out var value2))
			{
				if (snapshotStreams.Remove(clientId, out var value3))
				{
					value3.Dispose();
				}
				connectionsByClientId.Remove(clientId);
				NetworkBacklog.ForgetLink(clientId);
				if (flag)
				{
					CloseSocketConnection(value2, value.Item1, value.Item2, linger: true);
				}
				else
				{
					CloseSocketConnection(value2, 0, "Host closed the connection", gameServer);
				}
			}
		}

		public override void DisconnectLocalClient()
		{
			if (snapshotStreams.Remove(ServerClientId, out var value))
			{
				value.Dispose();
			}
			if (serverConnection != HSteamNetConnection.Invalid)
			{
				SteamNetworkingSockets.CloseConnection(serverConnection, 0, "Client left", bEnableLinger: false);
				serverConnection = HSteamNetConnection.Invalid;
			}
		}

		public override ulong GetCurrentRtt(ulong clientId)
		{
			if (!TryResolveConnection(clientId, out var connection))
			{
				return 0uL;
			}
			try
			{
				SteamNetConnectionRealTimeStatus_t status = default;
				SteamNetConnectionRealTimeLaneStatus_t lanes = default;
				return (ulong)((GetRealTimeStatus(connection, ref status, ref lanes) == EResult.k_EResultOK && status.m_nPing > 0) ? status.m_nPing : 0);
			}
			catch (Exception)
			{
				return 0uL;
			}
		}

		public bool TryGetPlatformUserId(ulong clientId, out ulong platformUserId)
		{
			platformUserId = 0uL;
			try
			{
				if (clientId == ServerClientId && !gameServer && SteamAPI.IsSteamRunning())
				{
					platformUserId = SteamUser.GetSteamID().m_SteamID;
					return platformUserId != 0;
				}
				if (platformUserIdsByClientId.TryGetValue(clientId, out platformUserId) && platformUserId != 0L)
				{
					return true;
				}
				if (!connectionsByClientId.TryGetValue(clientId, out var value) || !GetSocketConnectionInfo(value, out var info))
				{
					return false;
				}
				platformUserId = info.m_identityRemote.GetSteamID64();
				if (platformUserId != 0L)
				{
					platformUserIdsByClientId[clientId] = platformUserId;
				}
				return platformUserId != 0;
			}
			catch (Exception)
			{
				platformUserId = 0uL;
				return false;
			}
		}

		public override void Shutdown()
		{
			NetworkBacklog.LargestReliableBytes = 0;
			NetworkBacklog.ClearLinks();
			if (role == LocalRole.Client && sessionManager != null && !sessionManager.IsConnectedClient)
			{
				Debug.LogWarning("[SteamNetworkingTransport] Client teardown before gameplay connection: " + $"elapsed={Time.realtimeSinceStartup - clientStartedAt:F2}s; sent={sentPackets}; received={receivedPackets}; " + "NGO='" + sessionManager.DisconnectReason + "'; Steam='" + LastDisconnectDetail + "'.\n" + StackTraceUtility.ExtractStackTrace(), this);
			}
			foreach (HSteamNetConnection value in connectionsByClientId.Values)
			{
				CloseSocketConnection(value, 0, "Session ended", linger: false);
			}
			foreach (SteamSnapshotStream value2 in snapshotStreams.Values)
			{
				value2.Dispose();
			}
			snapshotStreams.Clear();
			lastSnapshotPumpFrame = -1;
			connectionsByClientId.Clear();
			platformUserIdsByClientId.Clear();
			pendingCloseReasons.Clear();
			DisconnectLocalClient();
			if (listenSocket != HSteamListenSocket.Invalid)
			{
				if (gameServer)
				{
					SteamGameServerNetworkingSockets.CloseListenSocket(listenSocket);
				}
				else
				{
					SteamNetworkingSockets.CloseListenSocket(listenSocket);
				}
				listenSocket = HSteamListenSocket.Invalid;
			}
			if (pollGroup != HSteamNetPollGroup.Invalid)
			{
				if (gameServer)
				{
					SteamGameServerNetworkingSockets.DestroyPollGroup(pollGroup);
				}
				else
				{
					SteamNetworkingSockets.DestroyPollGroup(pollGroup);
				}
				pollGroup = HSteamNetPollGroup.Invalid;
			}
			while (pendingEvents.Count > 0)
			{
				byte[] data = pendingEvents.Dequeue().Data;
				if (data != null)
				{
					ArrayPool<byte>.Shared.Return(data);
				}
			}
			ReleaseLastPolledData();
			role = LocalRole.Inactive;
		}

		private void ReleaseLastPolledData()
		{
			if (lastPolledData != null)
			{
				ArrayPool<byte>.Shared.Return(lastPolledData);
				lastPolledData = null;
			}
		}

		private void OnDestroy()
		{
			Shutdown();
			connectionStatusChanged?.Dispose();
			connectionStatusChanged = null;
		}

		private void EnsureCallbacksHooked()
		{
			if (connectionStatusChanged != null && callbacksAreGameServer != gameServer)
			{
				connectionStatusChanged.Dispose();
				connectionStatusChanged = null;
			}
			if (connectionStatusChanged == null)
			{
				connectionStatusChanged = (gameServer ? Callback<SteamNetConnectionStatusChangedCallback_t>.CreateGameServer(HandleConnectionStatusChanged) : Callback<SteamNetConnectionStatusChangedCallback_t>.Create(HandleConnectionStatusChanged));
				callbacksAreGameServer = gameServer;
			}
		}

		private void CloseSocketConnection(HSteamNetConnection connection, int reason, string detail, bool linger)
		{
			if (gameServer)
			{
				SteamGameServerNetworkingSockets.CloseConnection(connection, reason, detail, linger);
			}
			else
			{
				SteamNetworkingSockets.CloseConnection(connection, reason, detail, linger);
			}
		}

		private bool GetSocketConnectionInfo(HSteamNetConnection connection, out SteamNetConnectionInfo_t info)
		{
			if (!gameServer)
			{
				return SteamNetworkingSockets.GetConnectionInfo(connection, out info);
			}
			return SteamGameServerNetworkingSockets.GetConnectionInfo(connection, out info);
		}

		private EResult GetRealTimeStatus(HSteamNetConnection connection, ref SteamNetConnectionRealTimeStatus_t status, ref SteamNetConnectionRealTimeLaneStatus_t lanes)
		{
			if (!gameServer)
			{
				return SteamNetworkingSockets.GetConnectionRealTimeStatus(connection, ref status, 0, ref lanes);
			}
			return SteamGameServerNetworkingSockets.GetConnectionRealTimeStatus(connection, ref status, 0, ref lanes);
		}

		private void HandleConnectionStatusChanged(SteamNetConnectionStatusChangedCallback_t status)
		{
			Debug.Log($"[SteamNetworkingTransport] Connection {status.m_hConn.m_HSteamNetConnection} " + $"{status.m_eOldState} -> {status.m_info.m_eState}; remote=" + $"{status.m_info.m_identityRemote.GetSteamID64()}; listen=" + $"{status.m_info.m_hListenSocket.m_HSteamListenSocket}; end=" + $"{status.m_info.m_eEndReason}; debug='{status.m_info.m_szEndDebug}'.", this);
			switch (status.m_info.m_eState)
			{
			case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connecting:
			{
				if (role != LocalRole.Server || !(status.m_info.m_hListenSocket == listenSocket))
				{
					break;
				}
				ulong steamID2 = status.m_info.m_identityRemote.GetSteamID64();
				if (gameServer && RoyaleServerGuard.IsBanned(steamID2))
				{
					RoyaleServerGuard.LogReject(steamID2, status.m_hConn.m_HSteamNetConnection, "banned (socket refused)");
					CloseSocketConnection(status.m_hConn, 1042, "You are banned from this Needle Royale server.", linger: false);
					break;
				}
				EResult eResult = (gameServer ? SteamGameServerNetworkingSockets.AcceptConnection(status.m_hConn) : SteamNetworkingSockets.AcceptConnection(status.m_hConn));
				if (eResult != EResult.k_EResultOK)
				{
					LastDisconnectDetail = $"Steam could not accept the incoming connection ({eResult}).";
					LastDisconnectReasonCode = 2000;
					SetDisconnectEvent(DisconnectEvents.ProtocolError, LastDisconnectDetail);
					Debug.LogError("[SteamNetworkingTransport] " + LastDisconnectDetail, this);
					CloseSocketConnection(status.m_hConn, LastDisconnectReasonCode, LastDisconnectDetail, linger: false);
				}
				else if (!(gameServer ? SteamGameServerNetworkingSockets.SetConnectionPollGroup(status.m_hConn, pollGroup) : SteamNetworkingSockets.SetConnectionPollGroup(status.m_hConn, pollGroup)))
				{
					LastDisconnectDetail = "Steam accepted the peer but could not attach its receive queue.";
					LastDisconnectReasonCode = 2000;
					SetDisconnectEvent(DisconnectEvents.ProtocolError, LastDisconnectDetail);
					Debug.LogError("[SteamNetworkingTransport] " + LastDisconnectDetail, this);
					CloseSocketConnection(status.m_hConn, LastDisconnectReasonCode, LastDisconnectDetail, linger: false);
				}
				break;
			}
			case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected:
				if (role == LocalRole.Server)
				{
					ulong num = status.m_hConn.m_HSteamNetConnection;
					connectionsByClientId[num] = status.m_hConn;
					platformUserIdsByClientId.Remove(num);
					pendingCloseReasons.Remove(num);
					if (GetSocketConnectionInfo(status.m_hConn, out var info))
					{
						ulong steamID = info.m_identityRemote.GetSteamID64();
						if (steamID != 0L)
						{
							platformUserIdsByClientId[num] = steamID;
						}
					}
					pendingEvents.Enqueue(new QueuedEvent
					{
						Type = NetworkEvent.Connect,
						ClientId = num
					});
				}
				else if (role == LocalRole.Client && status.m_hConn == serverConnection)
				{
					ResetSessionDiagnostics();
					pendingEvents.Enqueue(new QueuedEvent
					{
						Type = NetworkEvent.Connect,
						ClientId = ServerClientId
					});
				}
				break;
			case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer:
			case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally:
				CaptureDisconnect(status);
				HandleConnectionClosed(status.m_hConn);
				break;
			case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_FindingRoute:
				break;
			}
		}

		private void CaptureDisconnect(SteamNetConnectionStatusChangedCallback_t status)
		{
			LastDisconnectReasonCode = status.m_info.m_eEndReason;
			string text = status.m_info.m_szEndDebug?.Trim() ?? string.Empty;
			string arg = ((status.m_info.m_eState == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer) ? "The remote Steam peer closed the connection" : "Steam could not maintain the connection");
			LastDisconnectDetail = (string.IsNullOrWhiteSpace(text) ? $"{arg} (Steam reason {LastDisconnectReasonCode})." : $"{arg} (Steam reason {LastDisconnectReasonCode}: {text}).");
			DisconnectEvents disconnectEvent = MapDisconnectEvent(status.m_info.m_eState, LastDisconnectReasonCode);
			SetDisconnectEvent(disconnectEvent, LastDisconnectDetail);
			Debug.LogWarning("[SteamNetworkingTransport] " + LastDisconnectDetail, this);
		}

		private static DisconnectEvents MapDisconnectEvent(ESteamNetworkingConnectionState state, int reason)
		{
			if (state == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer)
			{
				return DisconnectEvents.ClosedByRemote;
			}
			switch (reason)
			{
			case 3001:
			case 3005:
			case 4002:
			case 4003:
				return DisconnectEvents.AuthenticationFailure;
			case 3002:
			case 3003:
			case 4001:
			case 5003:
				return DisconnectEvents.ProtocolTimeout;
			default:
				return DisconnectEvents.ProtocolError;
			}
		}

		private void ResetSessionDiagnostics()
		{
			LastDisconnectDetail = string.Empty;
			LastDisconnectReasonCode = 0;
			lastSendFailure = EResult.k_EResultOK;
		}

		internal static SteamNetworkingConfigValue_t[] CreateRelayOnlyOptions()
		{
			return new SteamNetworkingConfigValue_t[6]
			{
				new SteamNetworkingConfigValue_t
				{
					m_eValue = ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_P2P_Transport_ICE_Enable,
					m_eDataType = ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_Int32,
					m_val = new SteamNetworkingConfigValue_t.OptionValue
					{
						m_int32 = 0
					}
				},
				new SteamNetworkingConfigValue_t
				{
					m_eValue = ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_TimeoutConnected,
					m_eDataType = ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_Int32,
					m_val = new SteamNetworkingConfigValue_t.OptionValue
					{
						m_int32 = 45000
					}
				},
				new SteamNetworkingConfigValue_t
				{
					m_eValue = ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_TimeoutInitial,
					m_eDataType = ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_Int32,
					m_val = new SteamNetworkingConfigValue_t.OptionValue
					{
						m_int32 = 45000
					}
				},
				new SteamNetworkingConfigValue_t
				{
					m_eValue = ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_SendRateMin,
					m_eDataType = ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_Int32,
					m_val = new SteamNetworkingConfigValue_t.OptionValue
					{
						m_int32 = 131072
					}
				},
				new SteamNetworkingConfigValue_t
				{
					m_eValue = ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_SendRateMax,
					m_eDataType = ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_Int32,
					m_val = new SteamNetworkingConfigValue_t.OptionValue
					{
						m_int32 = 4194304
					}
				},
				new SteamNetworkingConfigValue_t
				{
					m_eValue = ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_SendBufferSize,
					m_eDataType = ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_Int32,
					m_val = new SteamNetworkingConfigValue_t.OptionValue
					{
						m_int32 = 4194304
					}
				}
			};
		}

		private void WarmSteamNetworking(string roleName)
		{
			ESteamNetworkingAvailability eSteamNetworkingAvailability;
			ESteamNetworkingAvailability relayNetworkStatus;
			SteamRelayNetworkStatus_t pDetails;
			if (gameServer)
			{
				SteamGameServerNetworkingUtils.InitRelayNetworkAccess();
				eSteamNetworkingAvailability = SteamGameServerNetworkingSockets.InitAuthentication();
				relayNetworkStatus = SteamGameServerNetworkingUtils.GetRelayNetworkStatus(out pDetails);
			}
			else
			{
				SteamNetworkingUtils.InitRelayNetworkAccess();
				eSteamNetworkingAvailability = SteamNetworkingSockets.InitAuthentication();
				relayNetworkStatus = SteamNetworkingUtils.GetRelayNetworkStatus(out pDetails);
			}
			Debug.Log($"[SteamNetworkingTransport] {roleName} startup: auth={eSteamNetworkingAvailability}; " + $"relay={relayNetworkStatus}; config={pDetails.m_eAvailNetworkConfig}; " + $"anyRelay={pDetails.m_eAvailAnyRelay}; debug='{pDetails.m_debugMsg}'.", this);
		}

		private void HandleConnectionClosed(HSteamNetConnection connection)
		{
			ulong key = ((role == LocalRole.Client) ? ServerClientId : connection.m_HSteamNetConnection);
			if (snapshotStreams.Remove(key, out var value))
			{
				value.Dispose();
			}
			if (role == LocalRole.Client && connection == serverConnection)
			{
				CloseSocketConnection(connection, 0, string.Empty, linger: false);
				serverConnection = HSteamNetConnection.Invalid;
				pendingEvents.Enqueue(new QueuedEvent
				{
					Type = NetworkEvent.Disconnect,
					ClientId = ServerClientId
				});
			}
			else if (role == LocalRole.Server)
			{
				ulong num = connection.m_HSteamNetConnection;
				pendingCloseReasons.Remove(num);
				NetworkBacklog.ForgetLink(num);
				if (gameServer)
				{
					RoyaleServerGuard.Traffic.Forget(num);
				}
				if (connectionsByClientId.Remove(num))
				{
					pendingEvents.Enqueue(new QueuedEvent
					{
						Type = NetworkEvent.Disconnect,
						ClientId = num
					});
				}
				CloseSocketConnection(connection, 0, string.Empty, linger: false);
			}
		}

		private void ReceivePendingMessages()
		{
			int num = 0;
			if (role == LocalRole.Server && pollGroup != HSteamNetPollGroup.Invalid)
			{
				num = (gameServer ? SteamGameServerNetworkingSockets.ReceiveMessagesOnPollGroup(pollGroup, receiveBuffer, receiveBuffer.Length) : SteamNetworkingSockets.ReceiveMessagesOnPollGroup(pollGroup, receiveBuffer, receiveBuffer.Length));
			}
			else if (role == LocalRole.Client && serverConnection != HSteamNetConnection.Invalid)
			{
				num = SteamNetworkingSockets.ReceiveMessagesOnConnection(serverConnection, receiveBuffer, receiveBuffer.Length);
			}
			for (int i = 0; i < num; i++)
			{
				receivedPackets++;
				SteamNetworkingMessage_t steamNetworkingMessage_t = SteamNetworkingMessage_t.FromIntPtr(receiveBuffer[i]);
				byte[] array = null;
				try
				{
					array = ArrayPool<byte>.Shared.Rent(Math.Max(1, steamNetworkingMessage_t.m_cbSize));
					if (steamNetworkingMessage_t.m_cbSize > 0)
					{
						Marshal.Copy(steamNetworkingMessage_t.m_pData, array, 0, steamNetworkingMessage_t.m_cbSize);
					}
					ulong num2 = ((role == LocalRole.Server) ? steamNetworkingMessage_t.m_conn.m_HSteamNetConnection : ServerClientId);
					if (!gameServer || AdmitGuardedMessage(steamNetworkingMessage_t.m_conn, num2, array, steamNetworkingMessage_t.m_cbSize))
					{
						byte[] array2 = Stream(num2).Receive(array, steamNetworkingMessage_t.m_cbSize, out var length);
						if (array2 != null)
						{
							pendingEvents.Enqueue(new QueuedEvent
							{
								Type = NetworkEvent.Data,
								ClientId = num2,
								Data = array2,
								Length = length
							});
						}
					}
				}
				catch (Exception ex)
				{
					ulong id = ((role == LocalRole.Server) ? steamNetworkingMessage_t.m_conn.m_HSteamNetConnection : ServerClientId);
					FailSnapshotTransfer(id, ex.Message);
				}
				finally
				{
					if (array != null)
					{
						ArrayPool<byte>.Shared.Return(array);
					}
					SteamNetworkingMessage_t.Release(receiveBuffer[i]);
				}
			}
			if (num < 0)
			{
				Debug.LogWarning($"[SteamNetworkingTransport] Steam receive failed with code {num}.", this);
			}
		}

		private bool AdmitGuardedMessage(HSteamNetConnection connection, ulong senderId, byte[] data, int count)
		{
			if (guardClosed.Contains(senderId))
			{
				return false;
			}
			platformUserIdsByClientId.TryGetValue(senderId, out var value);
			switch (RoyaleServerGuard.AdmitTransportMessage(senderId, value, count, SteamSnapshotStream.ClaimedLength(data, count)))
			{
			case RoyaleTrafficGuard.Verdict.Admit:
				return true;
			case RoyaleTrafficGuard.Verdict.Drop:
				return !SteamSnapshotStream.IsWholeMessage(data, count);
			default:
				guardClosed.Add(senderId);
				CloseSocketConnection(connection, 1042, "Removed from the Needle Royale server: too much network traffic.", linger: false);
				HandleConnectionClosed(connection);
				return false;
			}
		}

		private bool TryResolveConnection(ulong clientId, out HSteamNetConnection connection)
		{
			if (role == LocalRole.Server)
			{
				return connectionsByClientId.TryGetValue(clientId, out connection);
			}
			connection = serverConnection;
			if (role == LocalRole.Client)
			{
				return connection != HSteamNetConnection.Invalid;
			}
			return false;
		}
	}
}
