using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[Serializable]
	public struct TributeGnomeState : INetworkSerializable, IEquatable<TributeGnomeState>
	{
		public int Day;

		public Vector3 Position;

		public float Yaw;

		public double ChangedAt;

		public byte IssuedMask;

		public bool Gone;

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref Day, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Position);
			serializer.SerializeValue(ref Yaw, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref ChangedAt, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref IssuedMask);
			serializer.SerializeValue(ref Gone, default(FastBufferWriter.ForPrimitives));
		}

		public bool Equals(TributeGnomeState other)
		{
			if (Day == other.Day && Position == other.Position && Yaw == other.Yaw && ChangedAt == other.ChangedAt && IssuedMask == other.IssuedMask)
			{
				return Gone == other.Gone;
			}
			return false;
		}
	}
}
