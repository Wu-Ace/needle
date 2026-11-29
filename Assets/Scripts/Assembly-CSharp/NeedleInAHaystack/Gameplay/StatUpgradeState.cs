using System;
using Unity.Netcode;

namespace NeedleInAHaystack.Gameplay
{
	public struct StatUpgradeState : INetworkSerializable, IEquatable<StatUpgradeState>
	{
		public const int Slots = 128;

		public const int BitsPerSlot = 4;

		public const int MaximumStoredLevel = 15;

		private const int SlotsPerWord = 16;

		public ulong Word0;

		public ulong Word1;

		public ulong Word2;

		public ulong Word3;

		public ulong Word4;

		public ulong Word5;

		public ulong Word6;

		public ulong Word7;

		public int Level(int category)
		{
			if (category < 0 || category >= 128)
			{
				return 0;
			}
			return (int)((Word(category / 16) >> category % 16 * 4) & 0xF);
		}

		public StatUpgradeState WithLevel(int category, int level)
		{
			if (category < 0 || category >= 128)
			{
				return this;
			}
			int num = category % 16 * 4;
			int index = category / 16;
			ulong num2 = (ulong)Math.Clamp(level, 0, 15);
			StatUpgradeState result = this;
			result.SetWord(index, (Word(index) & (ulong)(~(15L << num))) | (num2 << num));
			return result;
		}

		public static StatUpgradeState From(int[] levels)
		{
			StatUpgradeState result = default;
			if (levels == null)
			{
				return result;
			}
			for (int i = 0; i < levels.Length && i < 128; i++)
			{
				result = result.WithLevel(i, levels[i]);
			}
			return result;
		}

		public int[] ToLevels(int count)
		{
			int[] array = new int[Math.Clamp(count, 0, 128)];
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = Level(i);
			}
			return array;
		}

		private ulong Word(int index)
		{
			return index switch
			{
				0 => Word0, 
				1 => Word1, 
				2 => Word2, 
				3 => Word3, 
				4 => Word4, 
				5 => Word5, 
				6 => Word6, 
				_ => Word7, 
			};
		}

		private void SetWord(int index, ulong value)
		{
			switch (index)
			{
			case 0:
				Word0 = value;
				break;
			case 1:
				Word1 = value;
				break;
			case 2:
				Word2 = value;
				break;
			case 3:
				Word3 = value;
				break;
			case 4:
				Word4 = value;
				break;
			case 5:
				Word5 = value;
				break;
			case 6:
				Word6 = value;
				break;
			default:
				Word7 = value;
				break;
			}
		}

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref Word0, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Word1, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Word2, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Word3, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Word4, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Word5, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Word6, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Word7, default(FastBufferWriter.ForPrimitives));
		}

		public bool Equals(StatUpgradeState other)
		{
			if (Word0 == other.Word0 && Word1 == other.Word1 && Word2 == other.Word2 && Word3 == other.Word3 && Word4 == other.Word4 && Word5 == other.Word5 && Word6 == other.Word6)
			{
				return Word7 == other.Word7;
			}
			return false;
		}

		public override bool Equals(object obj)
		{
			if (obj is StatUpgradeState other)
			{
				return Equals(other);
			}
			return false;
		}

		public override int GetHashCode()
		{
			return HashCode.Combine(Word0, Word1, Word2, Word3, HashCode.Combine(Word4, Word5, Word6, Word7));
		}
	}
}
