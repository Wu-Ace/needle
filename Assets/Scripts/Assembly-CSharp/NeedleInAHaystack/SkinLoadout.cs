using System;
using Unity.Netcode;

namespace NeedleInAHaystack
{
	[Serializable]
	public struct SkinLoadout : INetworkSerializable, IEquatable<SkinLoadout>
	{
		public uint Jumpsuit;

		public uint Gloves;

		public uint Boots;

		public uint Strap;

		public uint Hair;

		public uint Pitchfork;

		public uint Shovel;

		public uint Vacuum;

		public uint Bucket;

		public uint Wheelbarrow;

		public uint MetalDetector;

		public uint Magnet;

		public uint Get(SkinTarget target)
		{
			return target switch
			{
				SkinTarget.Jumpsuit => Jumpsuit, 
				SkinTarget.Gloves => Gloves, 
				SkinTarget.Boots => Boots, 
				SkinTarget.Strap => Strap, 
				SkinTarget.Hair => Hair, 
				SkinTarget.Pitchfork => Pitchfork, 
				SkinTarget.Shovel => Shovel, 
				SkinTarget.Vacuum => Vacuum, 
				SkinTarget.Bucket => Bucket, 
				SkinTarget.Wheelbarrow => Wheelbarrow, 
				SkinTarget.MetalDetector => MetalDetector, 
				SkinTarget.Magnet => Magnet, 
				_ => 0u, 
			};
		}

		public void Set(SkinTarget target, uint value)
		{
			if (!SkinCatalog.IsValidStyle(value))
			{
				value = 0u;
			}
			switch (target)
			{
			case SkinTarget.Jumpsuit:
				Jumpsuit = value;
				break;
			case SkinTarget.Gloves:
				Gloves = value;
				break;
			case SkinTarget.Boots:
				Boots = value;
				break;
			case SkinTarget.Strap:
				Strap = value;
				break;
			case SkinTarget.Hair:
				Hair = value;
				break;
			case SkinTarget.Pitchfork:
				Pitchfork = value;
				break;
			case SkinTarget.Shovel:
				Shovel = value;
				break;
			case SkinTarget.Vacuum:
				Vacuum = value;
				break;
			case SkinTarget.Bucket:
				Bucket = value;
				break;
			case SkinTarget.Wheelbarrow:
				Wheelbarrow = value;
				break;
			case SkinTarget.MetalDetector:
				MetalDetector = value;
				break;
			case SkinTarget.Magnet:
				Magnet = value;
				break;
			}
		}

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref Jumpsuit, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Gloves, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Boots, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Strap, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Hair, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Pitchfork, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Shovel, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Vacuum, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Bucket, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Wheelbarrow, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref MetalDetector, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Magnet, default(FastBufferWriter.ForPrimitives));
		}

		public bool Equals(SkinLoadout other)
		{
			for (int i = 0; i < 12; i++)
			{
				if (Get((SkinTarget)i) != other.Get((SkinTarget)i))
				{
					return false;
				}
			}
			return true;
		}

		public override bool Equals(object obj)
		{
			if (obj is SkinLoadout other)
			{
				return Equals(other);
			}
			return false;
		}

		public override int GetHashCode()
		{
			int num = 0;
			for (int i = 0; i < 12; i++)
			{
				num = (num * 397) ^ (int)Get((SkinTarget)i);
			}
			return num;
		}
	}
}
