using System;
using Unity.Netcode;

namespace NeedleInAHaystack
{
	public static class AlphaPacketCodec
	{
		public const byte WireVersion = 1;

		public const int HeaderBytes = 7;

		public static int RecordHeaderBytes(int payloadBytes)
		{
			return 1 + ((payloadBytes <= 63) ? 1 : ((payloadBytes <= 16383) ? 2 : 3));
		}

		public static void WriteHeader(ref FastBufferWriter writer, ushort sequence, int serverTick)
		{
			if (!writer.TryBeginWrite(7))
			{
				throw new OverflowException("No room for the alpha packet header.");
			}
			writer.WriteByte(1);
			writer.WriteValue(in sequence, default(FastBufferWriter.ForPrimitives));
			writer.WriteValue(in serverTick, default(FastBufferWriter.ForPrimitives));
		}

		public static void WriteRecord(ref FastBufferWriter packet, byte sourceId, FastBufferWriter payload)
		{
			int position = payload.Position;
			if (position < 0 || position > 65535)
			{
				throw new OverflowException("Alpha record payload out of range.");
			}
			packet.WriteByteSafe(sourceId);
			BytePacker.WriteValueBitPacked(packet, (ushort)position);
			if (position != 0)
			{
				if (!packet.TryBeginWrite(position))
				{
					throw new OverflowException("No room for the alpha record payload.");
				}
				packet.CopyFrom(payload);
			}
		}

		public static bool TryReadHeader(ref FastBufferReader reader, out ushort sequence, out int serverTick)
		{
			sequence = 0;
			serverTick = 0;
			if (!reader.TryBeginRead(7))
			{
				return false;
			}
			reader.ReadByte(out var value);
			reader.ReadValue(out sequence, default(FastBufferWriter.ForPrimitives));
			reader.ReadValue(out serverTick, default(FastBufferWriter.ForPrimitives));
			return value == 1;
		}

		public static bool TryReadRecord(ref FastBufferReader reader, out byte sourceId, out int payloadBytes)
		{
			sourceId = 0;
			payloadBytes = 0;
			if (reader.Position + 2 > reader.Length)
			{
				return false;
			}
			try
			{
				reader.ReadByteSafe(out sourceId);
				ByteUnpacker.ReadValueBitPacked(reader, out ushort value);
				if (reader.Position + value > reader.Length)
				{
					return false;
				}
				payloadBytes = value;
				return true;
			}
			catch (OverflowException)
			{
				return false;
			}
		}
	}
}
