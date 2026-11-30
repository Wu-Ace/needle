using System;
using Unity.Netcode;

namespace NeedleInAHaystack.Gameplay
{
	public struct HayGambleSpinState : INetworkSerializable, IEquatable<HayGambleSpinState>
	{
		public uint Sequence;

		public bool Active;

		public bool PayoutCredited;

		public double StartedAt;

		public float Duration;

		public float StartRotationDegrees;

		public float TargetRotationDegrees;

		public int SourceLogicalStrandIndex;

		public HayRarity SourceRarity;

		public byte OutcomeIndex;

		public int Multiplier;

		public int BaseValue;

		public int Payout;

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref Sequence, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Active, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref PayoutCredited, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref StartedAt, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Duration, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref StartRotationDegrees, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref TargetRotationDegrees, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref SourceLogicalStrandIndex, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref SourceRarity, default(FastBufferWriter.ForEnums));
			serializer.SerializeValue(ref OutcomeIndex);
			serializer.SerializeValue(ref Multiplier, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref BaseValue, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Payout, default(FastBufferWriter.ForPrimitives));
		}

		public bool Equals(HayGambleSpinState other)
		{
			if (Sequence == other.Sequence && Active == other.Active && PayoutCredited == other.PayoutCredited && StartedAt.Equals(other.StartedAt) && Duration.Equals(other.Duration) && StartRotationDegrees.Equals(other.StartRotationDegrees) && TargetRotationDegrees.Equals(other.TargetRotationDegrees) && SourceLogicalStrandIndex == other.SourceLogicalStrandIndex && SourceRarity == other.SourceRarity && OutcomeIndex == other.OutcomeIndex && Multiplier == other.Multiplier && BaseValue == other.BaseValue)
			{
				return Payout == other.Payout;
			}
			return false;
		}

		public override bool Equals(object obj)
		{
			if (obj is HayGambleSpinState other)
			{
				return Equals(other);
			}
			return false;
		}

		public override int GetHashCode()
		{
			return (int)(((((((((((((((((((((((Sequence * 397) ^ (uint)Active.GetHashCode()) * 397) ^ (uint)PayoutCredited.GetHashCode()) * 397) ^ (uint)StartedAt.GetHashCode()) * 397) ^ (uint)Duration.GetHashCode()) * 397) ^ (uint)StartRotationDegrees.GetHashCode()) * 397) ^ (uint)TargetRotationDegrees.GetHashCode()) * 397) ^ (uint)SourceLogicalStrandIndex) * 397) ^ (uint)SourceRarity) * 397) ^ OutcomeIndex) * 397) ^ (uint)Multiplier) * 397) ^ (uint)BaseValue) * 397) ^ Payout;
		}
	}
}
