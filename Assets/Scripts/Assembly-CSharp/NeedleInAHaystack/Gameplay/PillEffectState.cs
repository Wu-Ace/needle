using System;
using Unity.Netcode;

namespace NeedleInAHaystack.Gameplay
{
	public struct PillEffectState : INetworkSerializable, IEquatable<PillEffectState>
	{
		public ulong Client;

		public double Starts;

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref Client, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Starts, default(FastBufferWriter.ForPrimitives));
		}

		public bool Equals(PillEffectState other)
		{
			if (Client == other.Client)
			{
				return Starts == other.Starts;
			}
			return false;
		}
	}
}
