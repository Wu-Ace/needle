using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public struct DuckLakeFloat : INetworkSerializable, IEquatable<DuckLakeFloat>
	{
		public uint Id;

		public Vector3 Position;

		public float Size;

		public float Yaw;

		public byte Rarity;

		public double ExpiresAt;

		public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
		{
			s.SerializeValue(ref Id, default(FastBufferWriter.ForPrimitives));
			s.SerializeValue(ref Position);
			s.SerializeValue(ref Size, default(FastBufferWriter.ForPrimitives));
			s.SerializeValue(ref Yaw, default(FastBufferWriter.ForPrimitives));
			s.SerializeValue(ref Rarity);
			s.SerializeValue(ref ExpiresAt, default(FastBufferWriter.ForPrimitives));
		}

		public bool Equals(DuckLakeFloat other)
		{
			if (Id == other.Id && Position == other.Position && Size == other.Size && Yaw == other.Yaw && Rarity == other.Rarity)
			{
				return ExpiresAt == other.ExpiresAt;
			}
			return false;
		}
	}
}
