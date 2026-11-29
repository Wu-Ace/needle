using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace NeedleInAHaystack
{
	public sealed class UnityRelaySession : IRelaySession
	{
		internal const string ConnectionType = "dtls";

		internal const string FallbackConnectionType = "wss";

		internal const int MinimumPacketQueueSize = 1024;

		private static Task servicesReady;

		private readonly GameNetworkSession owner;

		private readonly SteamLobbySessionAdapter lobby;

		private SteamRelayAuthentication authentication;

		private bool stopHooked;

		public bool HasSession { get; private set; }

		public bool IsHost { get; private set; }

		public string SessionCode { get; private set; } = string.Empty;

		public int MaxPlayers { get; private set; }

		public int PlayerCount
		{
			get
			{
				if (HasSession)
				{
					if (!owner.NetworkManager.IsServer)
					{
						if (!(lobby != null) || !lobby.HasLobby)
						{
							if (!owner.NetworkManager.IsConnectedClient)
							{
								return 0;
							}
							return 2;
						}
						return lobby.MemberCount;
					}
					return owner.NetworkManager.ConnectedClientsIds.Count;
				}
				return 0;
			}
		}

		public event Action Changed;

		public UnityRelaySession(GameNetworkSession owner)
		{
			if (!(owner != null))
			{
				throw new ArgumentNullException("owner");
			}
			this.owner = owner;
			lobby = owner.GetComponent<SteamLobbySessionAdapter>();
		}

		public async Task HostAsync(int maxPlayers, string sessionName)
		{
			if (maxPlayers < 1 || maxPlayers > 6)
			{
				throw new ArgumentOutOfRangeException("maxPlayers");
			}
			EnsureInactive();
			CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(owner.destroyCancellationToken);
			try
			{
				deadline.CancelAfter(TimeSpan.FromSeconds(60.0));
				try
				{
					await Within(EnsureServicesAsync(), deadline.Token);
					string code = null;
					await ConnectWithFallbackAsync(async (string protocol) =>
					{
						Allocation allocation = await Within(RelayService.Instance.CreateAllocationAsync(AllocationConnections(maxPlayers)), deadline.Token);
						code = await Within(RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId), deadline.Token);
						UnityTransport transport = PrepareTransport(allocation.ToRelayServerData(protocol));
						if (!owner.NetworkManager.StartHost())
						{
							throw new InvalidOperationException("Could not start the Relay host.");
						}
						await WaitForConnectionAsync(transport, host: true, protocol, deadline.Token);
					}, StopAfterFailureAsync, deadline.Token);
					MaxPlayers = maxPlayers;
					IsHost = true;
					SessionCode = code;
					HasSession = true;
					Debug.Log("[Unity Relay] Host bound successfully.");
					Changed?.Invoke();
				}
				catch
				{
					await StopAfterFailureAsync();
					throw;
				}
			}
			finally
			{
				if (deadline != null)
				{
					((IDisposable)deadline).Dispose();
				}
			}
		}

		public async Task JoinByCodeAsync(string sessionCode)
		{
			string code = NormalizeJoinCode(sessionCode);
			EnsureInactive();
			CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(owner.destroyCancellationToken);
			try
			{
				deadline.CancelAfter(TimeSpan.FromSeconds(60.0));
				byte[] intent = owner.NetworkManager.NetworkConfig.ConnectionData;
				try
				{
					await Within(EnsureServicesAsync(), deadline.Token);
					await ConnectWithFallbackAsync(async (string protocol) =>
					{
						JoinAllocation allocation = await Within(RelayService.Instance.JoinAllocationAsync(code), deadline.Token);
						UnityTransport transport = PrepareTransport(allocation.ToRelayServerData(protocol));
						NetworkConfig networkConfig = owner.NetworkManager.NetworkConfig;
						networkConfig.ConnectionData = await Within(authentication.CreateClientPayloadAsync(intent), deadline.Token);
						if (!owner.NetworkManager.StartClient())
						{
							throw new InvalidOperationException("Could not start the Relay client.");
						}
						await WaitForConnectionAsync(transport, host: false, protocol, deadline.Token);
					}, StopAfterFailureAsync, deadline.Token);
					MaxPlayers = owner.MaxPlayers;
					IsHost = false;
					SessionCode = code;
					HasSession = true;
					Debug.Log("[Unity Relay] Gameplay client connected.");
					Changed?.Invoke();
				}
				catch
				{
					await StopAfterFailureAsync();
					throw;
				}
			}
			finally
			{
				if (deadline != null)
				{
					((IDisposable)deadline).Dispose();
				}
			}
		}

		internal static int AllocationConnections(int maxPlayers)
		{
			return 8;
		}

		internal static async Task ConnectWithFallbackAsync(Func<string, Task> connect, Func<Task> cleanup, CancellationToken token)
		{
			token.ThrowIfCancellationRequested();
			try
			{
				await connect("dtls");
			}
			catch (TimeoutException) when (!token.IsCancellationRequested)
			{
				await cleanup();
				token.ThrowIfCancellationRequested();
				Debug.Log("[Unity Relay] UDP connection unavailable; retrying using secure WebSockets (WSS).");
				await connect("wss");
			}
			token.ThrowIfCancellationRequested();
		}

		internal static string NormalizeJoinCode(string value)
		{
			string text = value?.Trim().ToUpperInvariant() ?? string.Empty;
			if (text.Length != 6)
			{
				throw new ArgumentException("The online crew code must contain six letters or numbers.");
			}
			string text2 = text;
			foreach (char c in text2)
			{
				if ((c < 'A' || c > 'Z') && (c < '0' || c > '9'))
				{
					throw new ArgumentException("The online crew code contains an invalid character.");
				}
			}
			return text;
		}

		private static Task EnsureServicesAsync()
		{
			if (servicesReady == null || servicesReady.IsCompleted)
			{
				servicesReady = InitializeServicesAsync();
			}
			return servicesReady;
		}

		private static async Task InitializeServicesAsync()
		{
			if (UnityServices.State != ServicesInitializationState.Initialized)
			{
				await UnityServices.InitializeAsync();
			}
			if (!AuthenticationService.Instance.IsSignedIn)
			{
				await AuthenticationService.Instance.SignInAnonymouslyAsync();
			}
		}

		private UnityTransport PrepareTransport(RelayServerData serverData)
		{
			NetworkManager networkManager = owner.NetworkManager;
			UnityTransport component = networkManager.GetComponent<UnityTransport>();
			if (component == null)
			{
				throw new InvalidOperationException("The network bootstrap needs UnityTransport for Relay.");
			}
			component.UseWebSockets = serverData.IsWebSocket != 0;
			component.UseEncryption = true;
			component.MaxPacketQueueSize = Math.Max(1024, component.MaxPacketQueueSize);
			component.SetRelayServerData(serverData);
			networkManager.NetworkConfig.NetworkTransport = component;
			networkManager.NetworkConfig.ClientConnectionBufferTimeout = Math.Max(30, networkManager.NetworkConfig.ClientConnectionBufferTimeout);
			authentication = new SteamRelayAuthentication(networkManager);
			if (!stopHooked)
			{
				networkManager.OnServerStopped += HandleStopped;
				networkManager.OnClientStopped += HandleStopped;
				stopHooked = true;
			}
			return component;
		}

		private async Task WaitForConnectionAsync(UnityTransport transport, bool host, string protocol, CancellationToken token)
		{
			RelayConnectionWait wait = new RelayConnectionWait(Time.realtimeSinceStartupAsDouble, protocol == "dtls");
			while (true)
			{
				token.ThrowIfCancellationRequested();
				NetworkManager networkManager = owner.NetworkManager;
				if (networkManager == null || !networkManager.IsListening || networkManager.ShutdownInProgress)
				{
					if (!string.IsNullOrWhiteSpace(networkManager?.DisconnectReason))
					{
						throw new InvalidOperationException(networkManager.DisconnectReason);
					}
					throw new TimeoutException("The Relay connection closed before the crew was ready.");
				}
				NetworkDriver networkDriver = transport.GetNetworkDriver();
				RelayConnectionStatus num = (networkDriver.IsCreated ? networkDriver.GetRelayConnectionStatus() : RelayConnectionStatus.NotEstablished);
				if (num == RelayConnectionStatus.AllocationInvalid)
				{
					throw new InvalidOperationException("The Relay allocation expired. Please try hosting or joining again.");
				}
				wait.ObservePeer(connected: !host && transport.ServerClientId != 0, now: Time.realtimeSinceStartupAsDouble);
				if (num == RelayConnectionStatus.Established && (host || networkManager.IsConnectedClient))
				{
					Debug.Log("[Unity Relay] Connection established using " + protocol.ToUpperInvariant() + ".");
					return;
				}
				if (wait.Expired(Time.realtimeSinceStartupAsDouble))
				{
					break;
				}
				await Task.Delay(25, token);
			}
			throw new TimeoutException("Could not reach the online crew over Unity Relay. Please try again.");
		}

		internal bool TryGetPlatformUserId(ulong clientId, out ulong platformId, bool includeDisconnected = false)
		{
			platformId = 0uL;
			if (authentication != null)
			{
				return authentication.TryGetPlatformUserId(clientId, out platformId, includeDisconnected);
			}
			return false;
		}

		internal bool TryAuthenticate(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response, Action<NetworkManager.ConnectionApprovalRequest, NetworkManager.ConnectionApprovalResponse> approve)
		{
			if (authentication != null)
			{
				return authentication.TryAuthenticate(request, response, approve);
			}
			return false;
		}

		public Task LeaveAsync()
		{
			if (owner.NetworkManager != null && owner.NetworkManager.IsListening && !owner.NetworkManager.ShutdownInProgress)
			{
				owner.NetworkManager.Shutdown();
			}
			Clear();
			return Task.CompletedTask;
		}

		private async Task StopAfterFailureAsync()
		{
			await LeaveAsync();
			while (owner != null && owner.NetworkManager != null && (owner.NetworkManager.IsListening || owner.NetworkManager.ShutdownInProgress))
			{
				await Task.Yield();
			}
		}

		private void HandleStopped(bool _)
		{
			Clear();
		}

		private void Clear()
		{
			authentication?.Dispose();
			authentication = null;
			if (stopHooked && owner != null && owner.NetworkManager != null)
			{
				owner.NetworkManager.OnServerStopped -= HandleStopped;
				owner.NetworkManager.OnClientStopped -= HandleStopped;
			}
			stopHooked = false;
			HasSession = false;
			IsHost = false;
			MaxPlayers = 0;
			SessionCode = string.Empty;
			Changed?.Invoke();
		}

		private void EnsureInactive()
		{
			if (HasSession || owner.NetworkManager.IsListening || owner.NetworkManager.ShutdownInProgress)
			{
				throw new InvalidOperationException("Leave the current crew before starting another session.");
			}
		}

		private static async Task Within(Task task, CancellationToken token)
		{
			if (await Task.WhenAny(task, Task.Delay(-1, token)) != task)
			{
				task.ContinueWith((Task t) =>
				{
					_ = t.Exception;
				}, TaskContinuationOptions.OnlyOnFaulted);
				token.ThrowIfCancellationRequested();
			}
			await task;
			token.ThrowIfCancellationRequested();
		}

		private static async Task<T> Within<T>(Task<T> task, CancellationToken token)
		{
			await Within((Task)task, token);
			return await task;
		}
	}
}
