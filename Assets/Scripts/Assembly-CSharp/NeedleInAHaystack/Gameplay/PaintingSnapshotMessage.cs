using System;
using Unity.Netcode;

namespace NeedleInAHaystack.Gameplay
{
	public struct PaintingSnapshotMessage : INetworkSerializable
	{
		public byte[] Palette;

		public byte[] Pixels;

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			if (serializer.IsWriter)
			{
				if (Palette == null)
				{
					Palette = Array.Empty<byte>();
				}
				if (Pixels == null)
				{
					Pixels = Array.Empty<byte>();
				}
			}
			serializer.SerializeValue(ref Palette, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Pixels, default(FastBufferWriter.ForPrimitives));
		}
	}
}
