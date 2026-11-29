using System;
using System.Globalization;
using System.Threading.Tasks;
using Steamworks;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	public sealed class SteamNetworkingRelaySession : IRelaySession
	{
		private const float JoinTimeoutSeconds = 45f;

		internal const float MaximumJoinDownloadSeconds = 300f;

		private readonly GameNetworkSession owner;

		private SteamLobbySessionAdapter adapter;

		private bool hasSession;

		private bool isHost;

		private string sessionCode = string.Empty;

		private int maxPlayers;

		private bool stopHooked;

		public bool HasSession => hasSession;

		public bool IsHost
		{
			get
			{
				if (hasSession)
				{
					return isHost;
				}
				return false;
			}
		}

		public string SessionCode => sessionCode;

		public int MaxPlayers
		{
			get
			{
				if (!hasSession)
				{
					return 0;
				}
				return maxPlayers;
			}
		}

		public int PlayerCount
		{
			get
			{
				if (!hasSession)
				{
					return 0;
				}
				NetworkManager networkManager = owner.NetworkManager;
				if (networkManager != null && networkManager.IsServer)
				{
					return networkManager.ConnectedClientsIds.Count;
				}
				ResolveAdapter();
				if (adapter != null && adapter.HasLobby)
				{
					return adapter.MemberCount;
				}
				if (!(networkManager != null) || !networkManager.IsConnectedClient)
				{
					return 1;
				}
				return 2;
			}
		}

		public event Action Changed;

		internal static bool JoinTimedOut(float now, float joinStarted, float lastProgress, bool approved, int sceneTimeoutSeconds)
		{
			if (now - joinStarted > 300f + (float)Math.Max(1, sceneTimeoutSeconds))
			{
				return true;
			}
			return now - Math.Max(joinStarted, lastProgress) > JoinBudgetSeconds(approved, sceneTimeoutSeconds);
		}

		internal static void ConfigureApprovalTimeout(NetworkConfig config)
		{
			config.ClientConnectionBufferTimeout = Math.Max(config.ClientConnectionBufferTimeout, 305);
		}

		internal static float JoinBudgetSeconds(bool approved, int sceneTimeoutSeconds)
		{
			if (!approved)
			{
				return 45f;
			}
			return 45f + (float)Math.Max(1, sceneTimeoutSeconds);
		}

		public SteamNetworkingRelaySession(GameNetworkSession owner)
		{
			if (!(owner != null))
			{
				throw new ArgumentNullException("owner");
			}
			this.owner = owner;
		}

		public async Task HostAsync(int maxPlayers, string sessionName)
		{
			if (maxPlayers < 1 || maxPlayers > 6)
			{
				throw new ArgumentOutOfRangeException("maxPlayers", "Game sessions support 1-6 players.");
			}
			ThrowIfSessionActive();
			EnsureSteamAvailable();
			await WaitForSteamNetworkingReadyAsync("host");
			SteamNetworkingTransport networkTransport = RequireTransport();
			owner.NetworkManager.NetworkConfig.NetworkTransport = networkTransport;
			ConfigureApprovalTimeout(owner.NetworkManager.NetworkConfig);
			HookStopEvents();
			if (!owner.NetworkManager.StartHost())
			{
				throw new InvalidOperationException("NGO could not start the Steam networking host.");
			}
			this.maxPlayers = maxPlayers;
			isHost = true;
			hasSession = true;
			sessionCode = SteamUser.GetSteamID().m_SteamID.ToString(CultureInfo.InvariantCulture);
			Changed?.Invoke();
		}

		public async Task JoinByCodeAsync(string sessionCode)
		{
			ThrowIfSessionActive();
			string normalized = sessionCode?.Trim() ?? string.Empty;
			if (!ulong.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out var hostSteamId) || hostSteamId == 0L)
			{
				throw new ArgumentException("Enter the host's Steam session code (their SteamID64), or join through the crew browser.", "sessionCode");
			}
			EnsureSteamAvailable();
			await WaitForSteamNetworkingReadyAsync("join");
			SteamNetworkingTransport transport = RequireTransport();
			transport.TargetSteamId = hostSteamId;
			owner.NetworkManager.NetworkConfig.NetworkTransport = transport;
			ConfigureApprovalTimeout(owner.NetworkManager.NetworkConfig);
			HookStopEvents();
			if (!owner.NetworkManager.StartClient())
			{
				throw new InvalidOperationException("NGO could not start the Steam networking client.");
			}
			float joinStarted = Time.realtimeSinceStartup;
			float lastProgress = joinStarted;
			int receivedSoFar = transport.ReceivedPackets;
			while (!owner.NetworkManager.IsConnectedClient)
			{
				if (transport.ReceivedPackets != receivedSoFar)
				{
					receivedSoFar = transport.ReceivedPackets;
					lastProgress = Time.realtimeSinceStartup;
				}
				if (!owner.NetworkManager.IsListening)
				{
					string text = (CrewKickPolicy.IsRemovedByHostDisconnect(transport.LastDisconnectReasonCode, owner.NetworkManager.DisconnectReason) ? "The host removed you from this crew. You can't rejoin this session." : transport.LastDisconnectDetail);
					if (string.IsNullOrWhiteSpace(text))
					{
						text = owner.NetworkManager.DisconnectReason;
					}
					throw new InvalidOperationException(string.IsNullOrWhiteSpace(text) ? "The Steam host could not be reached." : text);
				}
				if (JoinTimedOut(Time.realtimeSinceStartup, joinStarted, lastProgress, owner.NetworkManager.IsApproved, owner.NetworkManager.NetworkConfig.LoadSceneTimeOut))
				{
					owner.NetworkManager.Shutdown();
					throw new TimeoutException("Timed out reaching the host over Steam. They may have closed the crew.");
				}
				await Task.Yield();
			}
			maxPlayers = RoyaleSession.PlayerLimit;
			isHost = false;
			hasSession = true;
			this.sessionCode = normalized;
			Changed?.Invoke();
		}

		public Task LeaveAsync()
		{
			if (!hasSession)
			{
				return Task.CompletedTask;
			}
			ClearSession();
			NetworkManager networkManager = owner.NetworkManager;
			if (networkManager != null && (networkManager.IsListening || networkManager.ShutdownInProgress))
			{
				networkManager.Shutdown();
			}
			return Task.CompletedTask;
		}

		private void HookStopEvents()
		{
			if (!stopHooked && !(owner.NetworkManager == null))
			{
				owner.NetworkManager.OnServerStopped += HandleNetworkStopped;
				owner.NetworkManager.OnClientStopped += HandleNetworkStopped;
				stopHooked = true;
			}
		}

		private void HandleNetworkStopped(bool _)
		{
			if (hasSession)
			{
				ClearSession();
			}
		}

		private void ClearSession()
		{
			hasSession = false;
			isHost = false;
			sessionCode = string.Empty;
			maxPlayers = 0;
			Changed?.Invoke();
		}

		private void ThrowIfSessionActive()
		{
			if (hasSession)
			{
				throw new InvalidOperationException("Leave the current online session before starting another one.");
			}
		}

		private void ResolveAdapter()
		{
			if (adapter == null)
			{
				adapter = UnityEngine.Object.FindFirstObjectByType<SteamLobbySessionAdapter>(FindObjectsInactive.Include);
			}
		}

		private void EnsureSteamAvailable()
		{
			ResolveAdapter();
			if (adapter == null || (!adapter.IsAvailable && !adapter.InitializeSteam()))
			{
				throw new InvalidOperationException("Steam is not available. Start Steam and launch Needle in a Haystack from your Steam Library.");
			}
		}

		private Task WaitForSteamNetworkingReadyAsync(string operation)
		{
			return (adapter?.NetworkingRecovery ?? throw new InvalidOperationException("Steam networking has not initialized.")).WaitUntilReadyAsync(operation, owner.destroyCancellationToken);
		}

		private SteamNetworkingTransport RequireTransport()
		{
			SteamNetworkingTransport obj = ((owner.NetworkManager != null) ? owner.NetworkManager.GetComponent<SteamNetworkingTransport>() : null);
			if (obj == null)
			{
				throw new InvalidOperationException("The network bootstrap has no SteamNetworkingTransport. Regenerate the scene with the asset pass.");
			}
			return obj;
		}
	}
}
