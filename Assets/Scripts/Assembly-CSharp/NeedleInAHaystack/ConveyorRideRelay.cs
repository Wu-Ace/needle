using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class ConveyorRideRelay
	{
		private struct PendingEntry
		{
			public HandheldItem Item;

			public ulong NetworkObjectId;

			public ConveyorRideState State;
		}

		internal const string MessageName = "NIH.ConveyorRide.v2";

		internal const double TimeResolution = 8192.0;

		private const double ClockOnlyInterval = 0.05;

		private const int ChunkBytes = 1000;

		private const int MaximumEntryBytes = 60;

		private const byte MovingFlag = 1;

		private const byte TurningFlag = 2;

		private const byte SpinningFlag = 4;

		private const byte PathFlag = 8;

		internal static bool Disabled;

		internal static int SentMessages;

		internal static int SentEntries;

		internal static int SentBytes;

		internal static int SkippedEntries;

		internal static int ReceivedEntries;

		internal static int AcceptedEntries;

		private static readonly List<PendingEntry> Pending = new List<PendingEntry>();

		private static readonly List<ulong> Targets = new List<ulong>();

		private static NetworkManager serverManager;

		private static int lastFlushTick = int.MinValue;

		private static double lastClockSent = double.NegativeInfinity;

		private static CustomMessagingManager registeredMessaging;

		private static NetworkManager clientManager;

		internal static double ClientConfirmedTime { get; private set; } = double.NegativeInfinity;

		internal static bool ClientHasClock => !double.IsNegativeInfinity(ClientConfirmedTime);

		internal static void Quantize(ref ConveyorRideState state)
		{
			if (state.Path.IsSet)
			{
				state.Time = AlphaBeltRideMath.QuantizeTime(state.Time, AlphaBeltRideMath.TickRate);
				state.Path.Start = AlphaBeltRideMath.QuantizeStart(state.Path.Start);
				state.Path.Speed = AlphaBeltRideMath.QuantizeSpeed(state.Path.Speed);
			}
			else
			{
				state.Time = QuantizeTime(state.Time);
			}
			if (state.Riding)
			{
				state.Velocity = new Vector3(Half(state.Velocity.x), Half(state.Velocity.y), Half(state.Velocity.z));
				state.TurnRate = Half(state.TurnRate);
				state.SpinRate = Half(state.SpinRate);
			}
		}

		internal static double QuantizeTime(double time)
		{
			if (!double.IsFinite(time))
			{
				return time;
			}
			return Math.Round(time * 8192.0) / 8192.0;
		}

		private static float Half(float value)
		{
			if (!float.IsFinite(value))
			{
				return 0f;
			}
			return Mathf.HalfToFloat(Mathf.FloatToHalf(value));
		}

		internal static bool TryQueueServer(HandheldItem item, in ConveyorRideState state)
		{
			if (Disabled || item == null || !state.Riding)
			{
				return false;
			}
			NetworkManager networkManager = item.NetworkManager;
			if (networkManager == null || !networkManager.IsServer || !networkManager.IsListening || networkManager.CustomMessagingManager == null)
			{
				return false;
			}
			if (serverManager != networkManager)
			{
				serverManager = networkManager;
				Pending.Clear();
				lastFlushTick = int.MinValue;
				lastClockSent = double.NegativeInfinity;
			}
			Pending.Add(new PendingEntry
			{
				Item = item,
				NetworkObjectId = item.NetworkObjectId,
				State = state
			});
			return true;
		}

		internal static void FlushServer(NetworkManager manager, double clock, bool ridersActive)
		{
			if (manager == null || !manager.IsServer || !manager.IsListening || manager.CustomMessagingManager == null)
			{
				Pending.Clear();
				return;
			}
			if (serverManager != manager)
			{
				serverManager = manager;
				Pending.Clear();
				lastFlushTick = int.MinValue;
				lastClockSent = double.NegativeInfinity;
			}
			int tick = manager.ServerTime.Tick;
			if (tick == lastFlushTick)
			{
				return;
			}
			lastFlushTick = tick;
			Targets.Clear();
			IReadOnlyList<ulong> connectedClientsIds = manager.ConnectedClientsIds;
			for (int i = 0; i < connectedClientsIds.Count; i++)
			{
				if (connectedClientsIds[i] != 0L)
				{
					Targets.Add(connectedClientsIds[i]);
				}
			}
			if (Targets.Count == 0)
			{
				Pending.Clear();
				return;
			}
			clock = QuantizeTime(clock);
			bool flag = ridersActive && (clock - lastClockSent >= 0.05 || clock < lastClockSent);
			if (Pending.Count == 0 && !flag)
			{
				return;
			}
			AlphaBeltRideMath.UseTickRate(manager.NetworkConfig.TickRate);
			long baseTicks = (long)Math.Round(clock * 8192.0);
			int j = 0;
			do
			{
				using FastBufferWriter fastBufferWriter = new FastBufferWriter(1092, Allocator.Temp);
				fastBufferWriter.WriteValueSafe(in clock, default(FastBufferWriter.ForPrimitives));
				int position = fastBufferWriter.Position;
				fastBufferWriter.WriteValueSafe<ushort>((ushort)0, default(FastBufferWriter.ForPrimitives));
				ushort value = 0;
				for (; j < Pending.Count; j++)
				{
					if (fastBufferWriter.Position >= 1000)
					{
						break;
					}
					PendingEntry pendingEntry = Pending[j];
					if (pendingEntry.Item == null || !pendingEntry.Item.IsSpawned || pendingEntry.Item.NetworkObjectId != pendingEntry.NetworkObjectId || pendingEntry.Item.ConveyorRideVariablePending || !pendingEntry.Item.PublishedConveyorRide.Riding)
					{
						SkippedEntries++;
						continue;
					}
					WriteEntry(fastBufferWriter, pendingEntry.NetworkObjectId, in pendingEntry.State, baseTicks);
					value++;
				}
				if (value == 0 && !flag)
				{
					break;
				}
				int position2 = fastBufferWriter.Position;
				fastBufferWriter.Seek(position);
				fastBufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				fastBufferWriter.Seek(position2);
				manager.CustomMessagingManager.SendNamedMessage("NIH.ConveyorRide.v2", Targets, fastBufferWriter);
				SentMessages++;
				SentEntries += value;
				SentBytes += fastBufferWriter.Length;
				lastClockSent = clock;
				flag = false;
				continue;
			}
			while (j < Pending.Count);
			Pending.Clear();
		}

		internal static void WriteEntry(FastBufferWriter writer, ulong networkObjectId, in ConveyorRideState state, long baseTicks)
		{
			bool num = state.Velocity != Vector3.zero;
			bool isSet = state.Path.IsSet;
			byte value = (byte)((num ? 1 : 0) | ((state.TurnRate != 0f) ? 2 : 0) | ((state.SpinRate != 0f) ? 4 : 0) | (isSet ? 8 : 0));
			long num2 = (long)Math.Round(state.Time * 8192.0);
			Quaternion quaternion = state.Rotation;
			if (quaternion.x == 0f && quaternion.y == 0f && quaternion.z == 0f && quaternion.w == 0f)
			{
				quaternion = Quaternion.identity;
			}
			BytePacker.WriteValueBitPacked(writer, networkObjectId);
			writer.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
			if (isSet)
			{
				AlphaBeltPaths.WriteTime(writer, state.Time, baseTicks);
			}
			else
			{
				BytePacker.WriteValueBitPacked(writer, (int)Math.Clamp(num2 - baseTicks, -2147483648L, 2147483647L));
			}
			writer.WriteValueSafe(in state.Position);
			writer.WriteValueSafe<uint>(QuaternionCompressor.CompressQuaternion(ref quaternion), default(FastBufferWriter.ForPrimitives));
			if (num)
			{
				writer.WriteValueSafe<ushort>(Mathf.FloatToHalf(state.Velocity.x), default(FastBufferWriter.ForPrimitives));
				writer.WriteValueSafe<ushort>(Mathf.FloatToHalf(state.Velocity.y), default(FastBufferWriter.ForPrimitives));
				writer.WriteValueSafe<ushort>(Mathf.FloatToHalf(state.Velocity.z), default(FastBufferWriter.ForPrimitives));
			}
			if (isSet)
			{
				AlphaBeltPaths.WritePath(writer, in state.Path);
			}
			if ((value & 2) != 0)
			{
				writer.WriteValueSafe<ushort>(Mathf.FloatToHalf(state.TurnRate), default(FastBufferWriter.ForPrimitives));
			}
			if ((value & 4) != 0)
			{
				writer.WriteValueSafe<ushort>(Mathf.FloatToHalf(state.SpinRate), default(FastBufferWriter.ForPrimitives));
			}
		}

		internal static void ReadEntry(FastBufferReader reader, long baseTicks, out ulong networkObjectId, out ConveyorRideState state)
		{
			ByteUnpacker.ReadValueBitPacked(reader, out networkObjectId);
			reader.ReadValueSafe(out byte value, default(FastBufferWriter.ForPrimitives));
			bool num = (value & 8) != 0;
			double time;
			if (num)
			{
				time = AlphaBeltPaths.ReadTime(reader, baseTicks);
			}
			else
			{
				ByteUnpacker.ReadValueBitPacked(reader, out int value2);
				time = (double)(baseTicks + value2) / 8192.0;
			}
			reader.ReadValueSafe(out Vector3 value3);
			reader.ReadValueSafe(out uint value4, default(FastBufferWriter.ForPrimitives));
			Quaternion quaternion = Quaternion.identity;
			QuaternionCompressor.DecompressQuaternion(ref quaternion, value4);
			Vector3 velocity = Vector3.zero;
			if ((value & 1) != 0)
			{
				reader.ReadValueSafe(out ushort value5, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out ushort value6, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out ushort value7, default(FastBufferWriter.ForPrimitives));
				velocity = new Vector3(Mathf.HalfToFloat(value5), Mathf.HalfToFloat(value6), Mathf.HalfToFloat(value7));
			}
			AlphaRidePath path = (num ? AlphaBeltPaths.ReadPath(reader) : default(AlphaRidePath));
			float turnRate = 0f;
			float spinRate = 0f;
			if ((value & 2) != 0)
			{
				reader.ReadValueSafe(out ushort value8, default(FastBufferWriter.ForPrimitives));
				turnRate = Mathf.HalfToFloat(value8);
			}
			if ((value & 4) != 0)
			{
				reader.ReadValueSafe(out ushort value9, default(FastBufferWriter.ForPrimitives));
				spinRate = Mathf.HalfToFloat(value9);
			}
			state = new ConveyorRideState
			{
				Riding = true,
				Time = time,
				Position = value3,
				Velocity = velocity,
				Rotation = quaternion,
				TurnRate = turnRate,
				SpinRate = spinRate,
				Path = path
			};
		}

		internal static void EnsureClientHandler(NetworkManager manager)
		{
			if (!(manager == null) && !manager.IsServer && manager.CustomMessagingManager != null && registeredMessaging != manager.CustomMessagingManager)
			{
				registeredMessaging = manager.CustomMessagingManager;
				clientManager = manager;
				ClientConfirmedTime = double.NegativeInfinity;
				registeredMessaging.RegisterNamedMessageHandler("NIH.ConveyorRide.v2", HandleBatch);
			}
		}

		private static void HandleBatch(ulong senderClientId, FastBufferReader reader)
		{
			NetworkManager networkManager = clientManager;
			if (networkManager == null || networkManager.IsServer || senderClientId != 0L)
			{
				return;
			}
			reader.ReadValueSafe(out double value, default(FastBufferWriter.ForPrimitives));
			reader.ReadValueSafe(out ushort value2, default(FastBufferWriter.ForPrimitives));
			AlphaBeltRideMath.UseTickRate(networkManager.NetworkConfig.TickRate);
			long baseTicks = (long)Math.Round(value * 8192.0);
			Dictionary<ulong, NetworkObject> dictionary = networkManager.SpawnManager?.SpawnedObjects;
			for (int i = 0; i < value2; i++)
			{
				ReadEntry(reader, baseTicks, out var networkObjectId, out var state);
				ReceivedEntries++;
				if (dictionary != null && dictionary.TryGetValue(networkObjectId, out var value3) && !(value3 == null) && value3.TryGetComponent<HandheldItem>(out var component) && component.ReceiveConveyorRideClient(in state))
				{
					AcceptedEntries++;
				}
			}
			if (value > ClientConfirmedTime)
			{
				ClientConfirmedTime = value;
			}
		}
	}
}
