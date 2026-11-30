using System;
using System.Collections.Generic;
using Unity.Netcode;

namespace NeedleInAHaystack
{
	public struct PackedIntRuns : INetworkSerializable
	{
		public const int MaximumCount = 131072;

		public int[] Values;

		public PackedIntRuns(int[] values)
		{
			Values = values;
		}

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			if (serializer.IsWriter)
			{
				FastBufferWriter fastBufferWriter = serializer.GetFastBufferWriter();
				int[] values = Values;
				int num = ((values != null) ? values.Length : 0);
				BytePacker.WriteValueBitPacked(fastBufferWriter, num);
				if (num > 0)
				{
					IntRunCodec.Write(fastBufferWriter, Values, 0, num);
				}
				return;
			}
			FastBufferReader fastBufferReader = serializer.GetFastBufferReader();
			ByteUnpacker.ReadValueBitPacked(fastBufferReader, out int value);
			if (value < 0 || value > 131072)
			{
				throw new InvalidOperationException("Invalid packed identity count.");
			}
			List<int> list = new List<int>(value);
			if (value > 0)
			{
				IntRunCodec.Read(fastBufferReader, value, list);
			}
			Values = list.ToArray();
		}
	}
}
