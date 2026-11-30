using System;
using Unity.Netcode;

namespace NeedleInAHaystack.Gameplay
{
	public struct RoyaleUpgradeEntry : INetworkSerializable, IEquatable<RoyaleUpgradeEntry>
	{
		public ulong ClientId;

		public byte Glove;

		public byte Grip;

		public byte Backpack;

		public byte Pig;

		public byte Hopper;

		public byte Movement;

		public byte Jump;

		public byte Hotbar;

		public StatUpgradeState Stats;

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref ClientId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Glove);
			serializer.SerializeValue(ref Grip);
			serializer.SerializeValue(ref Backpack);
			serializer.SerializeValue(ref Pig);
			serializer.SerializeValue(ref Hopper);
			serializer.SerializeValue(ref Movement);
			serializer.SerializeValue(ref Jump);
			serializer.SerializeValue(ref Hotbar);
			Stats.NetworkSerialize(serializer);
		}

		public bool Equals(RoyaleUpgradeEntry other)
		{
			if (ClientId == other.ClientId && Glove == other.Glove && Grip == other.Grip && Backpack == other.Backpack && Pig == other.Pig && Hopper == other.Hopper && Movement == other.Movement && Jump == other.Jump && Hotbar == other.Hotbar)
			{
				return Stats.Equals(other.Stats);
			}
			return false;
		}

		public override bool Equals(object obj)
		{
			if (obj is RoyaleUpgradeEntry other)
			{
				return Equals(other);
			}
			return false;
		}

		public override int GetHashCode()
		{
			return HashCode.Combine(ClientId, Glove, Backpack, Movement, Jump, Hotbar, Stats);
		}
	}
}
