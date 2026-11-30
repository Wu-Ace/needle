using System;
using System.IO;
using System.IO.Compression;

namespace NeedleInAHaystack.Gameplay
{
	public static class NeedleHayCellCodec
	{
		private const uint Magic = 826497352u;

		private const int MaximumCells = 16384;

		public static string Encode(ushort[] cells)
		{
			if (cells == null)
			{
				throw new ArgumentNullException("cells");
			}
			if (cells.Length == 0 || cells.Length > 16384)
			{
				throw new ArgumentOutOfRangeException("cells");
			}
			using MemoryStream memoryStream = new MemoryStream();
			using (DeflateStream output = new DeflateStream(memoryStream, CompressionLevel.Optimal, leaveOpen: true))
			{
				using BinaryWriter binaryWriter = new BinaryWriter(output);
				binaryWriter.Write(826497352u);
				binaryWriter.Write(cells.Length);
				for (int i = 0; i < cells.Length; i++)
				{
					binaryWriter.Write(cells[i]);
				}
			}
			return Convert.ToBase64String(memoryStream.ToArray());
		}

		public static bool TryDecode(string encoded, int expectedCellCount, out ushort[] cells)
		{
			cells = Array.Empty<ushort>();
			if (string.IsNullOrWhiteSpace(encoded) || expectedCellCount <= 0 || expectedCellCount > 16384 || encoded.Length > 1000000)
			{
				return false;
			}
			try
			{
				using MemoryStream stream = new MemoryStream(Convert.FromBase64String(encoded), writable: false);
				using DeflateStream deflateStream = new DeflateStream(stream, CompressionMode.Decompress, leaveOpen: false);
				using BinaryReader binaryReader = new BinaryReader(deflateStream);
				if (binaryReader.ReadUInt32() != 826497352 || binaryReader.ReadInt32() != expectedCellCount)
				{
					return false;
				}
				ushort[] array = new ushort[expectedCellCount];
				for (int i = 0; i < array.Length; i++)
				{
					array[i] = binaryReader.ReadUInt16();
				}
				if (deflateStream.ReadByte() != -1)
				{
					return false;
				}
				cells = array;
				return true;
			}
			catch (Exception ex) when (ex is FormatException || ex is IOException || ex is InvalidDataException || ex is EndOfStreamException)
			{
				return false;
			}
		}
	}
}
