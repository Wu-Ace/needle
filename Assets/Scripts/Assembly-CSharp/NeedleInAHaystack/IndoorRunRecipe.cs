using System;
using Unity.Netcode;

namespace NeedleInAHaystack
{
	[Serializable]
	public struct IndoorRunRecipe : INetworkSerializable, IEquatable<IndoorRunRecipe>
	{
		public const ushort CurrentGenerationVersion = 1;

		public const int RequiredStageCount = 8;

		public ushort GenerationVersion;

		public uint Seed;

		public byte PartySize;

		public IndoorStageRecipe Stage0;

		public IndoorStageRecipe Stage1;

		public IndoorStageRecipe Stage2;

		public IndoorStageRecipe Stage3;

		public IndoorStageRecipe Stage4;

		public IndoorStageRecipe Stage5;

		public IndoorStageRecipe Stage6;

		public IndoorStageRecipe Stage7;

		public bool IsInitialized => GenerationVersion == 1;

		public IndoorStageRecipe GetStage(int index)
		{
			return index switch
			{
				0 => Stage0, 
				1 => Stage1, 
				2 => Stage2, 
				3 => Stage3, 
				4 => Stage4, 
				5 => Stage5, 
				6 => Stage6, 
				7 => Stage7, 
				_ => throw new ArgumentOutOfRangeException("index"), 
			};
		}

		public void SetStage(int index, IndoorStageRecipe stage)
		{
			switch (index)
			{
			case 0:
				Stage0 = stage;
				break;
			case 1:
				Stage1 = stage;
				break;
			case 2:
				Stage2 = stage;
				break;
			case 3:
				Stage3 = stage;
				break;
			case 4:
				Stage4 = stage;
				break;
			case 5:
				Stage5 = stage;
				break;
			case 6:
				Stage6 = stage;
				break;
			case 7:
				Stage7 = stage;
				break;
			default:
				throw new ArgumentOutOfRangeException("index");
			}
		}

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref GenerationVersion, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Seed, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref PartySize);
			serializer.SerializeValue(ref Stage0, default(FastBufferWriter.ForNetworkSerializable));
			serializer.SerializeValue(ref Stage1, default(FastBufferWriter.ForNetworkSerializable));
			serializer.SerializeValue(ref Stage2, default(FastBufferWriter.ForNetworkSerializable));
			serializer.SerializeValue(ref Stage3, default(FastBufferWriter.ForNetworkSerializable));
			serializer.SerializeValue(ref Stage4, default(FastBufferWriter.ForNetworkSerializable));
			serializer.SerializeValue(ref Stage5, default(FastBufferWriter.ForNetworkSerializable));
			serializer.SerializeValue(ref Stage6, default(FastBufferWriter.ForNetworkSerializable));
			serializer.SerializeValue(ref Stage7, default(FastBufferWriter.ForNetworkSerializable));
		}

		public bool Equals(IndoorRunRecipe other)
		{
			if (GenerationVersion == other.GenerationVersion && Seed == other.Seed && PartySize == other.PartySize && Stage0.Equals(other.Stage0) && Stage1.Equals(other.Stage1) && Stage2.Equals(other.Stage2) && Stage3.Equals(other.Stage3) && Stage4.Equals(other.Stage4) && Stage5.Equals(other.Stage5) && Stage6.Equals(other.Stage6))
			{
				return Stage7.Equals(other.Stage7);
			}
			return false;
		}

		public override bool Equals(object obj)
		{
			if (obj is IndoorRunRecipe other)
			{
				return Equals(other);
			}
			return false;
		}

		public override int GetHashCode()
		{
			int generationVersion = GenerationVersion;
			generationVersion = (generationVersion * 397) ^ (int)Seed;
			generationVersion = (generationVersion * 397) ^ PartySize;
			for (int i = 0; i < 8; i++)
			{
				generationVersion = (generationVersion * 397) ^ GetStage(i).GetHashCode();
			}
			return generationVersion;
		}
	}
}
