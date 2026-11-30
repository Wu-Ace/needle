using System;
using UnityEngine;

namespace NeedleInAHaystack.Alpha
{
	internal sealed class CargoPacket
	{
		internal byte[] Data;

		internal int Length;

		internal int Position;

		internal int Remaining => Length - Position;

		internal CargoPacket()
			: this(1024)
		{
		}

		internal CargoPacket(int capacity)
		{
			Data = new byte[Math.Max(16, capacity)];
		}

		internal void Reset()
		{
			Length = 0;
			Position = 0;
		}

		internal void EnsureCapacity(int bytes)
		{
			if (bytes > Data.Length)
			{
				Array.Resize(ref Data, Math.Max(bytes, Data.Length * 2));
			}
		}

		internal void Load(int length)
		{
			Length = Mathf.Clamp(length, 0, Data.Length);
			Position = 0;
		}

		internal bool CanRead(int bytes)
		{
			if (bytes >= 0)
			{
				return Position + bytes <= Length;
			}
			return false;
		}

		private void Reserve(int bytes)
		{
			EnsureCapacity(Length + bytes);
		}

		internal void WriteByte(byte value)
		{
			Reserve(1);
			Data[Length++] = value;
		}

		internal void WriteUInt16(ushort value)
		{
			Reserve(2);
			Data[Length++] = (byte)value;
			Data[Length++] = (byte)(value >> 8);
		}

		internal void WriteInt16(short value)
		{
			WriteUInt16((ushort)value);
		}

		internal void WriteUInt32(uint value)
		{
			Reserve(4);
			Data[Length++] = (byte)value;
			Data[Length++] = (byte)(value >> 8);
			Data[Length++] = (byte)(value >> 16);
			Data[Length++] = (byte)(value >> 24);
		}

		internal void WriteSingle(float value)
		{
			WriteUInt32((uint)BitConverter.SingleToInt32Bits(value));
		}

		internal void WriteDouble(double value)
		{
			ulong num = (ulong)BitConverter.DoubleToInt64Bits(value);
			WriteUInt32((uint)num);
			WriteUInt32((uint)(num >> 32));
		}

		internal void WriteVarUInt(ulong value)
		{
			while (value >= 128)
			{
				WriteByte((byte)(value | 0x80));
				value >>= 7;
			}
			WriteByte((byte)value);
		}

		internal void PatchUInt16(int offset, ushort value)
		{
			Data[offset] = (byte)value;
			Data[offset + 1] = (byte)(value >> 8);
		}

		private void Need(int bytes)
		{
			if (!CanRead(bytes))
			{
				throw new FormatException("Cargo stream message ended early.");
			}
		}

		internal byte ReadByte()
		{
			Need(1);
			return Data[Position++];
		}

		internal ushort ReadUInt16()
		{
			Need(2);
			int num = Data[Position] | (Data[Position + 1] << 8);
			Position += 2;
			return (ushort)num;
		}

		internal short ReadInt16()
		{
			return (short)ReadUInt16();
		}

		internal uint ReadUInt32()
		{
			Need(4);
			int result = Data[Position] | (Data[Position + 1] << 8) | (Data[Position + 2] << 16) | (Data[Position + 3] << 24);
			Position += 4;
			return (uint)result;
		}

		internal float ReadSingle()
		{
			return BitConverter.Int32BitsToSingle((int)ReadUInt32());
		}

		internal double ReadDouble()
		{
			long num = ReadUInt32();
			ulong num2 = ReadUInt32();
			return BitConverter.Int64BitsToDouble(num | (long)(num2 << 32));
		}

		internal ulong ReadVarUInt()
		{
			ulong num = 0uL;
			for (int i = 0; i < 64; i += 7)
			{
				byte b = ReadByte();
				num |= (ulong)((long)(b & 0x7F) << i);
				if ((b & 0x80) == 0)
				{
					return num;
				}
			}
			throw new FormatException("Malformed variable-length integer in a cargo stream message.");
		}

		internal static int VarUIntSize(ulong value)
		{
			int num = 1;
			while (value >= 128)
			{
				value >>= 7;
				num++;
			}
			return num;
		}
	}
}
