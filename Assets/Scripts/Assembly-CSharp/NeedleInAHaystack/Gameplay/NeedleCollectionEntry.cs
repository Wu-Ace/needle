using System;
using Unity.Netcode;

namespace NeedleInAHaystack.Gameplay
{
	[Serializable]
	public struct NeedleCollectionEntry : INetworkSerializable, IEquatable<NeedleCollectionEntry>
	{
		public int logicalIndex;

		public int generation;

		public byte rarity;

		public byte needleType;

		public bool deposited;

		public byte expandedNeedleType;

		public byte Type
		{
			get
			{
				if (!NeedleTypeCatalog.IsExpandedType(expandedNeedleType))
				{
					return needleType;
				}
				return expandedNeedleType;
			}
		}

		public NeedleCollectionEntry WithType(int type)
		{
			NeedleCollectionEntry result = this;
			bool flag = NeedleTypeCatalog.IsExpandedType(type);
			result.needleType = (byte)((!flag) ? ((byte)Math.Clamp(type, 0, 255)) : 0);
			result.expandedNeedleType = (byte)(flag ? ((byte)type) : 0);
			return result;
		}

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref logicalIndex, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref generation, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref rarity);
			serializer.SerializeValue(ref deposited, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref needleType);
			serializer.SerializeValue(ref expandedNeedleType);
		}

		public bool Equals(NeedleCollectionEntry other)
		{
			if (logicalIndex == other.logicalIndex && generation == other.generation && rarity == other.rarity && deposited == other.deposited && needleType == other.needleType)
			{
				return expandedNeedleType == other.expandedNeedleType;
			}
			return false;
		}
	}
}
