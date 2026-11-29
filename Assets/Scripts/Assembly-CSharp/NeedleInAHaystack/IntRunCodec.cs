using System;
using System.Collections.Generic;
using Unity.Netcode;

namespace NeedleInAHaystack
{
	public static class IntRunCodec
	{
		public static int RunLength(IReadOnlyList<int> values, int first, int end, out long stride)
		{
			stride = 0L;
			if (first + 1 >= end)
			{
				return 1;
			}
			stride = (long)values[first + 1] - (long)values[first];
			int i;
			for (i = first + 1; i + 1 < end && (long)values[i + 1] - (long)values[i] == stride; i++)
			{
			}
			return i - first + 1;
		}

		public static void WriteRun(FastBufferWriter writer, ref long previous, int start, long stride, int length)
		{
			BytePacker.WriteValueBitPacked(writer, start - previous);
			BytePacker.WriteValueBitPacked(writer, stride);
			BytePacker.WriteValueBitPacked(writer, length);
			previous = start + stride * (length - 1);
		}

		public static void ReadRun(FastBufferReader reader, ref long previous, int remaining, out long start, out long stride, out int length)
		{
			ByteUnpacker.ReadValueBitPacked(reader, out long value);
			ByteUnpacker.ReadValueBitPacked(reader, out stride);
			ByteUnpacker.ReadValueBitPacked(reader, out length);
			if (length < 1 || length > remaining)
			{
				throw new InvalidOperationException("Invalid identity run length.");
			}
			start = previous + value;
			long num = start + stride * (length - 1);
			if (start < int.MinValue || start > int.MaxValue || num < int.MinValue || num > int.MaxValue)
			{
				throw new InvalidOperationException("Invalid identity run.");
			}
			previous = num;
		}

		public static void Write(FastBufferWriter writer, IReadOnlyList<int> values, int first, int count)
		{
			long previous = 0L;
			int num = first + count;
			int num2;
			for (int i = first; i < num; i += num2)
			{
				num2 = RunLength(values, i, num, out var stride);
				WriteRun(writer, ref previous, values[i], stride, num2);
			}
		}

		public static void Read(FastBufferReader reader, int count, List<int> destination)
		{
			long previous = 0L;
			int length;
			for (int i = 0; i < count; i += length)
			{
				ReadRun(reader, ref previous, count - i, out var start, out var stride, out length);
				for (int j = 0; j < length; j++)
				{
					destination.Add((int)(start + stride * j));
				}
			}
		}
	}
}
