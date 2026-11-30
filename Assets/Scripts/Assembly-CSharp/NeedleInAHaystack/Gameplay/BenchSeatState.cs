using System;
using Unity.Netcode;

namespace NeedleInAHaystack.Gameplay
{
	public struct BenchSeatState : INetworkSerializable, IEquatable<BenchSeatState>
	{
		public uint DropId;

		public byte Slot;

		public ulong ClientId;

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref DropId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot);
			serializer.SerializeValue(ref ClientId, default(FastBufferWriter.ForPrimitives));
		}

		public bool Equals(BenchSeatState other)
		{
			if (DropId == other.DropId && Slot == other.Slot)
			{
				return ClientId == other.ClientId;
			}
			return false;
		}
	}
}
