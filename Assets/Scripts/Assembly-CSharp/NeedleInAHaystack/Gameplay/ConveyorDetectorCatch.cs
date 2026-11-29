using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public struct ConveyorDetectorCatch : INetworkSerializable, IEquatable<ConveyorDetectorCatch>
	{
		public ulong ObjectId;

		public uint Gate;

		public Vector3 Position;

		public Quaternion Rotation;

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref ObjectId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Gate, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Position);
			serializer.SerializeValue(ref Rotation);
		}

		public bool Equals(ConveyorDetectorCatch other)
		{
			if (ObjectId == other.ObjectId && Gate == other.Gate && Position == other.Position)
			{
				return Rotation == other.Rotation;
			}
			return false;
		}
	}
}
