using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public struct MagnetAttachment : INetworkSerializable, IEquatable<MagnetAttachment>
	{
		public ulong ObjectId;

		public ulong ClientId;

		public Vector3 Offset;

		public Quaternion Rotation;

		public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
		{
			s.SerializeValue(ref ObjectId, default(FastBufferWriter.ForPrimitives));
			s.SerializeValue(ref ClientId, default(FastBufferWriter.ForPrimitives));
			s.SerializeValue(ref Offset);
			s.SerializeValue(ref Rotation);
		}

		public bool Equals(MagnetAttachment other)
		{
			if (ObjectId == other.ObjectId && ClientId == other.ClientId && Offset == other.Offset)
			{
				return Rotation == other.Rotation;
			}
			return false;
		}
	}
}
