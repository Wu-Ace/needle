using System;
using Unity.Collections;
using Unity.Netcode;

namespace NeedleInAHaystack
{
	public struct RoyalePlayerEntry : INetworkSerializable, IEquatable<RoyalePlayerEntry>
	{
		public ulong ClientId;

		public FixedString64Bytes Name;

		public byte State;

		public ushort Kills;

		public long Money;

		public int Hay;

		public double RespawnAt;

		public RoyalePlayerState StateValue => (RoyalePlayerState)State;

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref ClientId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Name, default(FastBufferWriter.ForFixedStrings));
			serializer.SerializeValue(ref State);
			serializer.SerializeValue(ref Kills, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Money, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Hay, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref RespawnAt, default(FastBufferWriter.ForPrimitives));
		}

		public bool Equals(RoyalePlayerEntry other)
		{
			if (ClientId == other.ClientId && State == other.State && Kills == other.Kills && Money == other.Money && Hay == other.Hay && RespawnAt.Equals(other.RespawnAt))
			{
				return Name.Equals(other.Name);
			}
			return false;
		}

		public override bool Equals(object obj)
		{
			if (obj is RoyalePlayerEntry other)
			{
				return Equals(other);
			}
			return false;
		}

		public override int GetHashCode()
		{
			return HashCode.Combine(ClientId, State, Kills, Money, Hay, RespawnAt);
		}

		public static FixedString64Bytes NameFor(string name)
		{
			FixedString64Bytes fs = default;
			if (string.IsNullOrEmpty(name))
			{
				return fs;
			}
			int num = Math.Min(name.Length, 20);
			if (num < name.Length && char.IsHighSurrogate(name[num - 1]))
			{
				num--;
			}
			while (num > 0 && FixedStringMethods.CopyFromTruncated(ref fs, name.Substring(0, num)) != CopyError.None)
			{
				num--;
			}
			return fs;
		}
	}
}
