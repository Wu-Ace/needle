using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public struct HelicopterRescueState : INetworkSerializable, IEquatable<HelicopterRescueState>
	{
		public HelicopterRescuePhase Phase;

		public double StartedAt;

		public Vector3 Ground;

		public float Yaw;

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref Phase, default(FastBufferWriter.ForEnums));
			serializer.SerializeValue(ref StartedAt, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Ground);
			serializer.SerializeValue(ref Yaw, default(FastBufferWriter.ForPrimitives));
		}

		public bool Equals(HelicopterRescueState other)
		{
			if (Phase == other.Phase && StartedAt == other.StartedAt && Ground == other.Ground)
			{
				return Yaw == other.Yaw;
			}
			return false;
		}
	}
}
