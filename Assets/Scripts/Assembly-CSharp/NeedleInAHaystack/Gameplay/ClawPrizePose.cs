using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public struct ClawPrizePose : INetworkSerializable, IEquatable<ClawPrizePose>
	{
		public Vector3 position;

		public Quaternion rotation;

		public bool collected;

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref position);
			serializer.SerializeValue(ref rotation);
			serializer.SerializeValue(ref collected, default(FastBufferWriter.ForPrimitives));
		}

		public bool Equals(ClawPrizePose other)
		{
			if (position == other.position && rotation == other.rotation)
			{
				return collected == other.collected;
			}
			return false;
		}
	}
}
