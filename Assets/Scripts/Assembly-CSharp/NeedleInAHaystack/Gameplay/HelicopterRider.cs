using System;
using Unity.Netcode;

namespace NeedleInAHaystack.Gameplay
{
	public struct HelicopterRider : INetworkSerializable, IEquatable<HelicopterRider>
	{
		public ulong ClientId;

		public byte Slot;

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref ClientId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot);
		}

		public bool Equals(HelicopterRider other)
		{
			if (ClientId == other.ClientId)
			{
				return Slot == other.Slot;
			}
			return false;
		}
	}
}
