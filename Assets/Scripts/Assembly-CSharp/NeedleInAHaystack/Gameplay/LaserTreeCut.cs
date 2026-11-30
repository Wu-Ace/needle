using System;
using Unity.Netcode;

namespace NeedleInAHaystack.Gameplay
{
	internal struct LaserTreeCut : INetworkSerializable, IEquatable<LaserTreeCut>
	{
		public int Tree;

		public double At;

		public float Height;

		public float FallYaw;

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref Tree, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref At, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Height, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref FallYaw, default(FastBufferWriter.ForPrimitives));
		}

		public bool Equals(LaserTreeCut other)
		{
			if (Tree == other.Tree && At.Equals(other.At) && Height.Equals(other.Height))
			{
				return FallYaw.Equals(other.FallYaw);
			}
			return false;
		}

		public override bool Equals(object obj)
		{
			if (obj is LaserTreeCut other)
			{
				return Equals(other);
			}
			return false;
		}

		public override int GetHashCode()
		{
			return Tree;
		}
	}
}
