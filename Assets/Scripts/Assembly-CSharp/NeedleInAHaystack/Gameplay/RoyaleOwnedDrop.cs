using System;
using Unity.Netcode;

namespace NeedleInAHaystack.Gameplay
{
	public struct RoyaleOwnedDrop : INetworkSerializable, IEquatable<RoyaleOwnedDrop>
	{
		public uint DropId;

		public ulong Owner;

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref DropId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Owner, default(FastBufferWriter.ForPrimitives));
		}

		public bool Equals(RoyaleOwnedDrop other)
		{
			if (DropId == other.DropId)
			{
				return Owner == other.Owner;
			}
			return false;
		}

		public override bool Equals(object obj)
		{
			if (obj is RoyaleOwnedDrop other)
			{
				return Equals(other);
			}
			return false;
		}

		public override int GetHashCode()
		{
			return HashCode.Combine(DropId, Owner);
		}
	}
}
