using System;
using Unity.Netcode;

namespace NeedleInAHaystack.Gameplay
{
	public struct LootLockerSlotState : INetworkSerializable, IEquatable<LootLockerSlotState>
	{
		public uint DropId;

		public byte Slot;

		public byte Tool;

		public byte Variant;

		public byte Count;

		public byte Pending;

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref DropId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot);
			serializer.SerializeValue(ref Tool);
			serializer.SerializeValue(ref Variant);
			serializer.SerializeValue(ref Count);
			serializer.SerializeValue(ref Pending);
		}

		public bool Equals(LootLockerSlotState other)
		{
			if (DropId == other.DropId && Slot == other.Slot && Tool == other.Tool && Variant == other.Variant && Count == other.Count)
			{
				return Pending == other.Pending;
			}
			return false;
		}
	}
}
