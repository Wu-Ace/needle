using System;
using Unity.Netcode;

namespace NeedleInAHaystack.Gameplay
{
	public struct PaintStrokeMessage : INetworkSerializable
	{
		public byte R;

		public byte G;

		public byte B;

		public byte Radius;

		public bool Eraser;

		public byte[] Points;

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref R);
			serializer.SerializeValue(ref G);
			serializer.SerializeValue(ref B);
			serializer.SerializeValue(ref Radius);
			serializer.SerializeValue(ref Eraser, default(FastBufferWriter.ForPrimitives));
			if (serializer.IsWriter && Points == null)
			{
				Points = Array.Empty<byte>();
			}
			serializer.SerializeValue(ref Points, default(FastBufferWriter.ForPrimitives));
		}
	}
}
