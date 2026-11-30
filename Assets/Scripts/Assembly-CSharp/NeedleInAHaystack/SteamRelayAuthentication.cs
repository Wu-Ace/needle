using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Steamworks;
using Unity.Netcode;

namespace NeedleInAHaystack
{
	internal sealed class SteamRelayAuthentication : IDisposable
	{
		private sealed class Peer
		{
			internal ulong SteamId;

			internal bool Verified;

			internal NetworkManager.ConnectionApprovalRequest Request;

			internal NetworkManager.ConnectionApprovalResponse Response;

			internal Action<NetworkManager.ConnectionApprovalRequest, NetworkManager.ConnectionApprovalResponse> Approve;
		}

		private readonly NetworkManager manager;

		private readonly Dictionary<ulong, Peer> peers = new Dictionary<ulong, Peer>();

		private readonly Dictionary<ulong, ulong> verifiedHistory = new Dictionary<ulong, ulong>();

		private Callback<ValidateAuthTicketResponse_t> validation;

		private Callback<GetAuthSessionTicketResponse_t> ticketReady;

		private HAuthTicket ticket = HAuthTicket.Invalid;

		private TaskCompletionSource<bool> ticketCompletion;

		private bool disposed;

		internal static bool IsRequired => true;

		internal SteamRelayAuthentication(NetworkManager manager)
		{
			this.manager = manager;
			if (IsRequired)
			{
				validation = Callback<ValidateAuthTicketResponse_t>.Create(HandleValidation);
				ticketReady = Callback<GetAuthSessionTicketResponse_t>.Create(HandleTicketReady);
				manager.OnClientDisconnectCallback += RemovePeer;
			}
		}

		internal async Task<byte[]> CreateClientPayloadAsync(byte[] intent)
		{
			if (!IsRequired)
			{
				return intent;
			}
			byte[] buffer = new byte[4096];
			SteamNetworkingIdentity pSteamNetworkingIdentity = default;
			ticketCompletion = new TaskCompletionSource<bool>();
			ticket = SteamUser.GetAuthSessionTicket(buffer, buffer.Length, out var length, ref pSteamNetworkingIdentity);
			if (ticket == HAuthTicket.Invalid || length == 0 || length > buffer.Length)
			{
				throw new InvalidOperationException("Steam could not create a player authentication ticket.");
			}
			await ticketCompletion.Task;
			byte[] array = new byte[length];
			Buffer.BlockCopy(buffer, 0, array, 0, array.Length);
			return EncodePayload(intent, SteamUser.GetSteamID().m_SteamID, array);
		}

		internal bool TryGetPlatformUserId(ulong clientId, out ulong platformId, bool includeDisconnected = false)
		{
			platformId = 0uL;
			if (!IsRequired || disposed)
			{
				return false;
			}
			if (manager.IsServer && clientId == 0L)
			{
				platformId = SteamUser.GetSteamID().m_SteamID;
				return platformId != 0;
			}
			if (peers.TryGetValue(clientId, out var value) && value.Verified)
			{
				platformId = value.SteamId;
				return true;
			}
			if (includeDisconnected)
			{
				return verifiedHistory.TryGetValue(clientId, out platformId);
			}
			return false;
		}

		internal bool TryAuthenticate(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response, Action<NetworkManager.ConnectionApprovalRequest, NetworkManager.ConnectionApprovalResponse> approve)
		{
			if (!IsRequired || request.ClientNetworkId == 0L)
			{
				return false;
			}
			if (!TryDecodePayload(request.Payload, out var steamId, out var array))
			{
				Reject(response, "Steam player authentication is missing or invalid.");
				return true;
			}
			if (peers.ContainsKey(request.ClientNetworkId) || steamId == SteamUser.GetSteamID().m_SteamID)
			{
				Reject(response, "This Steam player is already connected.");
				return true;
			}
			foreach (Peer value in peers.Values)
			{
				if (value.SteamId == steamId)
				{
					Reject(response, "This Steam player is already connected.");
					return true;
				}
			}
			EBeginAuthSessionResult eBeginAuthSessionResult = SteamUser.BeginAuthSession(array, array.Length, new CSteamID(steamId));
			if (eBeginAuthSessionResult != EBeginAuthSessionResult.k_EBeginAuthSessionResultOK)
			{
				Reject(response, "Steam rejected the player's authentication ticket: " + eBeginAuthSessionResult);
				return true;
			}
			response.Pending = true;
			peers.Add(request.ClientNetworkId, new Peer
			{
				SteamId = steamId,
				Request = request,
				Response = response,
				Approve = approve
			});
			return true;
		}

		internal static byte[] EncodePayload(byte[] intent, ulong steamId, byte[] ticket)
		{
			if (!ValidIntent(intent) || intent.Length != 4 || steamId == 0L || ticket == null || ticket.Length == 0 || ticket.Length > 4096)
			{
				throw new ArgumentException("Invalid authenticated connection payload.");
			}
			using MemoryStream memoryStream = new MemoryStream();
			using BinaryWriter binaryWriter = new BinaryWriter(memoryStream);
			binaryWriter.Write(intent);
			binaryWriter.Write(steamId);
			binaryWriter.Write((ushort)ticket.Length);
			binaryWriter.Write(ticket);
			return memoryStream.ToArray();
		}

		internal static bool TryDecodePayload(byte[] payload, out ulong steamId, out byte[] ticket)
		{
			steamId = 0uL;
			ticket = null;
			if (!ValidIntent(payload) || payload.Length < 15 || payload.Length > 4110)
			{
				return false;
			}
			using BinaryReader binaryReader = new BinaryReader(new MemoryStream(payload, writable: false));
			binaryReader.ReadBytes(4);
			ulong num = binaryReader.ReadUInt64();
			int num2 = binaryReader.ReadUInt16();
			if (num == 0L || num2 == 0 || num2 > 4096 || payload.Length != 14 + num2)
			{
				return false;
			}
			steamId = num;
			ticket = binaryReader.ReadBytes(num2);
			return true;
		}

		private static bool ValidIntent(byte[] payload)
		{
			if (payload != null && payload.Length >= 4 && payload[0] == 78 && payload[1] == 72 && payload[2] == 1)
			{
				return payload[3] <= 1;
			}
			return false;
		}

		private void HandleTicketReady(GetAuthSessionTicketResponse_t response)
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
		}

		private void HandleValidation(ValidateAuthTicketResponse_t result)
		{
			ulong num = 0uL;
			Peer peer = null;
			foreach (KeyValuePair<ulong, Peer> peer2 in peers)
			{
				if (peer2.Value.SteamId == result.m_SteamID.m_SteamID)
				{
					num = peer2.Key;
					peer = peer2.Value;
					break;
				}
			}
			if (peer == null)
			{
				return;
			}
			if (result.m_eAuthSessionResponse != EAuthSessionResponse.k_EAuthSessionResponseOK)
			{
				if (peer.Response != null)
				{
					Reject(peer.Response, "Steam could not verify this player.");
				}
				else if (manager.IsServer)
				{
					manager.DisconnectClient(num, "Steam player authentication expired.");
				}
				RemovePeer(num);
			}
			else if (!peer.Verified)
			{
				peer.Verified = true;
				peer.Approve(peer.Request, peer.Response);
				peer.Response.Pending = false;
				bool approved = peer.Response.Approved;
				if (approved)
				{
					verifiedHistory[num] = peer.SteamId;
				}
				peer.Response = null;
				peer.Request = default;
				peer.Approve = null;
				if (!approved)
				{
					RemovePeer(num);
				}
			}
		}

		private static void Reject(NetworkManager.ConnectionApprovalResponse response, string reason)
		{
			response.Approved = false;
			response.CreatePlayerObject = false;
			response.Reason = reason;
			response.Pending = false;
		}

		private void RemovePeer(ulong clientId)
		{
			if (peers.TryGetValue(clientId, out var value))
			{
				peers.Remove(clientId);
				if (value.Response != null)
				{
					Reject(value.Response, "Connection closed during Steam authentication.");
				}
				if (CallbackDispatcher.IsInitialized)
				{
					SteamUser.EndAuthSession(new CSteamID(value.SteamId));
				}
			}
		}

		public void Dispose()
		{
			if (disposed)
			{
				return;
			}
			disposed = true;
			if (!IsRequired)
			{
				return;
			}
			manager.OnClientDisconnectCallback -= RemovePeer;
			foreach (ulong item in new List<ulong>(peers.Keys))
			{
				RemovePeer(item);
			}
			verifiedHistory.Clear();
			ticketCompletion?.TrySetCanceled();
			if (ticket != HAuthTicket.Invalid && CallbackDispatcher.IsInitialized)
			{
				SteamUser.CancelAuthTicket(ticket);
			}
			ticket = HAuthTicket.Invalid;
			validation?.Dispose();
			ticketReady?.Dispose();
		}
	}
}
