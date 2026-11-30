using System;
using Unity.Netcode;

namespace NeedleInAHaystack.Gameplay
{
	public struct CraneOperatorState : INetworkSerializable, IEquatable<CraneOperatorState>
	{
		public uint DropId;

		public ulong ClientId;

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref DropId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref ClientId, default(FastBufferWriter.ForPrimitives));
		}

		public bool Equals(CraneOperatorState other)
		{
			if (DropId == other.DropId)
			{
				return ClientId == other.ClientId;
			}
			return false;
		}

		public override bool Equals(object obj)
		{
			if (obj is CraneOperatorState other)
			{
				return Equals(other);
			}
			return false;
		}

		public override int GetHashCode()
		{
			return (int)(DropId * 397) ^ ClientId.GetHashCode();
		}
	}
}
