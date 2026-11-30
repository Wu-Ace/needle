using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class RoyalePoseRelay
	{
		private sealed class ServerPlayer
		{
			public PhysicsPlayerController Player;

			public RoyalePoseSample Latest;

			public int Sequence;

			public int Slot;

			public readonly Dictionary<ulong, int> SentSequence = new Dictionary<ulong, int>();
		}

		internal const string MessageName = "NeedleRoyalePose";

		internal static readonly float[] TierDistances = new float[3] { 20f, 45f, 90f };

		internal static readonly int[] TierIntervals = new int[4] { 1, 2, 4, 8 };

		private const int EntriesPerMessage = 32;

		private static readonly Dictionary<ulong, ServerPlayer> ServerPlayers = new Dictionary<ulong, ServerPlayer>();

		private static readonly List<ServerPlayer> Due = new List<ServerPlayer>(64);

		private static NetworkManager serverManager;

		private static NetworkManager clientManager;

		private static CustomMessagingManager clientMessaging;

		private static int nextSlot;

		private static int lastServerTick = -1;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			ServerPlayers.Clear();
			Due.Clear();
			serverManager = (clientManager = null);
			clientMessaging = null;
			nextSlot = 0;
			lastServerTick = -1;
		}

		internal static int TierInterval(float distance)
		{
			for (int i = 0; i < TierDistances.Length; i++)
			{
				if (distance < TierDistances[i])
				{
					return TierIntervals[i];
				}
			}
			return TierIntervals[TierIntervals.Length - 1];
		}

		internal static bool IsDue(int tick, int slot, int interval)
		{
			if (interval > 1)
			{
				return ((tick + slot) % interval + interval) % interval == 0;
			}
			return true;
		}

		internal static void RegisterServer(PhysicsPlayerController player)
		{
			NetworkManager networkManager = player.NetworkManager;
			if (networkManager == null || !networkManager.IsServer)
			{
				return;
			}
			if (serverManager != networkManager)
			{
				if (serverManager != null && serverManager.NetworkTickSystem != null)
				{
					serverManager.NetworkTickSystem.Tick -= ServerTick;
				}
				ServerPlayers.Clear();
				serverManager = networkManager;
				lastServerTick = -1;
				networkManager.NetworkTickSystem.Tick += ServerTick;
			}
			ServerPlayers[player.NetworkObjectId] = new ServerPlayer
			{
				Player = player,
				Slot = nextSlot++
			};
		}

		internal static void UnregisterServer(PhysicsPlayerController player)
		{
			ServerPlayers.Remove(player.NetworkObjectId);
			if (ServerPlayers.Count == 0 && serverManager != null)
			{
				if (serverManager.NetworkTickSystem != null)
				{
					serverManager.NetworkTickSystem.Tick -= ServerTick;
				}
				serverManager = null;
			}
		}

		internal static void SubmitServer(PhysicsPlayerController player, in RoyalePoseSample sample)
		{
			if (ServerPlayers.TryGetValue(player.NetworkObjectId, out var value))
			{
				value.Latest = sample;
				value.Sequence++;
			}
		}

		private static void ServerTick()
		{
			NetworkManager networkManager = serverManager;
			if (networkManager == null || !networkManager.IsListening || !networkManager.IsServer || networkManager.CustomMessagingManager == null)
			{
				return;
			}
			int tick = networkManager.ServerTime.Tick;
			if (tick == lastServerTick)
			{
				return;
			}
			lastServerTick = tick;
			double time = networkManager.ServerTime.Time;
			IReadOnlyList<ulong> connectedClientsIds = networkManager.ConnectedClientsIds;
			for (int i = 0; i < connectedClientsIds.Count; i++)
			{
				ulong num = connectedClientsIds[i];
				if (num == 0L)
				{
					continue;
				}
				bool flag = RoyaleNetworkDiet.TryGetListenerPosition(networkManager, num, out var position);
				Due.Clear();
				foreach (ServerPlayer value2 in ServerPlayers.Values)
				{
					if (value2.Sequence != 0 && !(value2.Player == null) && value2.Player.IsSpawned && value2.Player.OwnerClientId != num && (!value2.SentSequence.TryGetValue(num, out var value) || value != value2.Sequence))
					{
						float distance = (flag ? Vector3.Distance(position, value2.Latest.Position) : 0f);
						if (IsDue(tick, value2.Slot, TierInterval(distance)))
						{
							value2.SentSequence[num] = value2.Sequence;
							Due.Add(value2);
						}
					}
				}
				for (int j = 0; j < Due.Count; j += 32)
				{
					SendBatch(networkManager, num, time, j, Math.Min(Due.Count, j + 32));
				}
			}
		}

		private static void SendBatch(NetworkManager manager, ulong clientId, double now, int start, int end)
		{
			using FastBufferWriter fastBufferWriter = new FastBufferWriter(16 + (end - start) * 32, Allocator.Temp);
			fastBufferWriter.WriteValueSafe(in now, default(FastBufferWriter.ForPrimitives));
			fastBufferWriter.WriteValueSafe<byte>((byte)(end - start), default(FastBufferWriter.ForPrimitives));
			for (int i = start; i < end; i++)
			{
				ServerPlayer serverPlayer = Due[i];
				RoyalePoseSample latest = serverPlayer.Latest;
				BytePacker.WriteValueBitPacked(fastBufferWriter, serverPlayer.Player.NetworkObjectId);
				fastBufferWriter.WriteValueSafe<short>((short)Mathf.Clamp((float)((now - latest.Time) * 1000.0), -32768f, 32767f), default(FastBufferWriter.ForPrimitives));
				fastBufferWriter.WriteValueSafe(in latest.Position);
				fastBufferWriter.WriteValueSafe<ushort>(EncodeYaw(latest.Yaw), default(FastBufferWriter.ForPrimitives));
				fastBufferWriter.WriteValueSafe<short>(EncodePitch(latest.Pitch), default(FastBufferWriter.ForPrimitives));
				fastBufferWriter.WriteValueSafe(in latest.Teleports, default(FastBufferWriter.ForPrimitives));
			}
			manager.CustomMessagingManager.SendNamedMessage("NeedleRoyalePose", clientId, fastBufferWriter, NetworkDelivery.Unreliable);
		}

		internal static ushort EncodeYaw(float yaw)
		{
			return (ushort)Mathf.RoundToInt(Mathf.Repeat(yaw, 360f) * 182.04445f);
		}

		internal static float DecodeYaw(ushort yaw)
		{
			return (float)(int)yaw * (45f / 8192f);
		}

		internal static short EncodePitch(float pitch)
		{
			return (short)Mathf.Clamp(Mathf.RoundToInt(pitch * 100f), -32768, 32767);
		}

		internal static float DecodePitch(short pitch)
		{
			return (float)pitch * 0.01f;
		}

		internal static void RegisterClient(NetworkManager manager)
		{
			if (!(manager == null) && !manager.IsServer && manager.CustomMessagingManager != null && (!(clientManager == manager) || clientMessaging != manager.CustomMessagingManager))
			{
				clientManager = manager;
				clientMessaging = manager.CustomMessagingManager;
				clientMessaging.RegisterNamedMessageHandler("NeedleRoyalePose", HandleClientMessage);
			}
		}

		private static void HandleClientMessage(ulong senderClientId, FastBufferReader reader)
		{
			NetworkManager networkManager = clientManager;
			if (senderClientId != 0L || networkManager == null || !networkManager.IsListening)
			{
				return;
			}
			double time = networkManager.ServerTime.Time;
			reader.ReadValueSafe(out double value, default(FastBufferWriter.ForPrimitives));
			reader.ReadValueSafe(out byte value2, default(FastBufferWriter.ForPrimitives));
			for (int i = 0; i < value2; i++)
			{
				ByteUnpacker.ReadValueBitPacked(reader, out ulong value3);
				reader.ReadValueSafe(out short value4, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out Vector3 value5);
				reader.ReadValueSafe(out ushort value6, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out short value7, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out byte value8, default(FastBufferWriter.ForPrimitives));
				if (networkManager.SpawnManager.SpawnedObjects.TryGetValue(value3, out var value9) && !(value9 == null) && value9.TryGetComponent<PhysicsPlayerController>(out var component))
				{
					PhysicsPlayerController physicsPlayerController = component;
					RoyalePoseSample sample = new RoyalePoseSample
					{
						Time = value - (double)value4 * 0.001,
						Position = value5,
						Yaw = DecodeYaw(value6),
						Pitch = DecodePitch(value7),
						Teleports = value8
					};
					physicsPlayerController.ReceiveRoyalePose(in sample, time);
				}
			}
		}
	}
}
