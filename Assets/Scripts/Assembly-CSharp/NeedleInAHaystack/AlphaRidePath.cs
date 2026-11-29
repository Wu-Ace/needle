using System;
using Unity.Netcode;

namespace NeedleInAHaystack
{
	public struct AlphaRidePath : INetworkSerializable, IEquatable<AlphaRidePath>
	{
		public const byte AlignNone = 0;

		public const byte AlignForward = 1;

		public const byte AlignCross = 2;

		public const byte AlignMask = 3;

		public const byte CenteringFlag = 4;

		public const byte SettlingFlag = 8;

		public const byte KindShift = 4;

		public const byte KindMask = 112;

		public const byte KindNone = 0;

		public const byte KindEnter = 1;

		public const byte KindTransfer = 2;

		public const byte KindStop = 3;

		public const byte KindStart = 4;

		public const byte KindResync = 5;

		public const int KindCount = 6;

		public ulong Deck;

		public byte Segment;

		public byte Shape;

		public byte Flags;

		public float Start;

		public float Speed;

		public bool IsSet => Deck != 0;

		public byte Alignment => (byte)(Flags & 3);

		public bool Centering => (Flags & 4) != 0;

		public bool Settling => (Flags & 8) != 0;

		public int Kind => (Flags & 0x70) >> 4;

		public bool IsTimeDependent
		{
			get
			{
				if (IsSet)
				{
					if (Speed == 0f)
					{
						return Settling;
					}
					return true;
				}
				return false;
			}
		}

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref Deck, default(FastBufferWriter.ForPrimitives));
			if (Deck == 0L)
			{
				if (serializer.IsReader)
				{
					Segment = (Shape = (Flags = 0));
					Start = (Speed = 0f);
				}
			}
			else
			{
				serializer.SerializeValue(ref Segment);
				serializer.SerializeValue(ref Shape);
				serializer.SerializeValue(ref Flags);
				serializer.SerializeValue(ref Start, default(FastBufferWriter.ForPrimitives));
				serializer.SerializeValue(ref Speed, default(FastBufferWriter.ForPrimitives));
			}
		}

		public bool Equals(AlphaRidePath other)
		{
			if (Deck == other.Deck && Segment == other.Segment && Shape == other.Shape && Flags == other.Flags && Start.Equals(other.Start))
			{
				return Speed.Equals(other.Speed);
			}
			return false;
		}
	}
}
