using System;
using Unity.Netcode;

namespace NeedleInAHaystack
{
	internal struct TornadoUprootedTree : INetworkSerializable, IEquatable<TornadoUprootedTree>
	{
		public int Terrain;

		public int Tree;

		public double At;

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref Terrain, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Tree, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref At, default(FastBufferWriter.ForPrimitives));
		}

		public bool Equals(TornadoUprootedTree other)
		{
			if (Terrain == other.Terrain && Tree == other.Tree)
			{
				return At.Equals(other.At);
			}
			return false;
		}
	}
}
