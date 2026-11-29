using System;
using Unity.Netcode;

namespace NeedleInAHaystack
{
	[Serializable]
	public struct IndoorStageRecipe : INetworkSerializable, IEquatable<IndoorStageRecipe>
	{
		public byte StageIndex;

		public IndoorStageObjectiveKind ObjectiveKind;

		public IndoorStageModifierKind ModifierKind;

		public IndoorSupplySide SupplySide;

		public int ContentSeed;

		public uint SelectedPropMask;

		public uint ScaleWitnessMask;

		public uint SeesawWitnessMask;

		public byte RequiredPropCount;

		public ushort TargetHeightCentimeters;

		public short TargetXCentimeters;

		public ushort MinimumHeightCentimeters;

		public int ScaleTargetTenths;

		public int SeesawRequiredTorqueTenths;

		public bool HasModifier(IndoorStageModifierKind modifier)
		{
			return ModifierKind == modifier;
		}

		public bool IsPropSelected(int catalogIndex)
		{
			if (catalogIndex >= 0 && catalogIndex < 32)
			{
				return (SelectedPropMask & (uint)(1 << catalogIndex)) != 0;
			}
			return false;
		}

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref StageIndex);
			serializer.SerializeValue(ref ObjectiveKind, default(FastBufferWriter.ForEnums));
			serializer.SerializeValue(ref ModifierKind, default(FastBufferWriter.ForEnums));
			serializer.SerializeValue(ref SupplySide, default(FastBufferWriter.ForEnums));
			serializer.SerializeValue(ref ContentSeed, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref SelectedPropMask, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref ScaleWitnessMask, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref SeesawWitnessMask, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref RequiredPropCount);
			serializer.SerializeValue(ref TargetHeightCentimeters, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref TargetXCentimeters, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref MinimumHeightCentimeters, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref ScaleTargetTenths, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref SeesawRequiredTorqueTenths, default(FastBufferWriter.ForPrimitives));
		}

		public bool Equals(IndoorStageRecipe other)
		{
			if (StageIndex == other.StageIndex && ObjectiveKind == other.ObjectiveKind && ModifierKind == other.ModifierKind && SupplySide == other.SupplySide && ContentSeed == other.ContentSeed && SelectedPropMask == other.SelectedPropMask && ScaleWitnessMask == other.ScaleWitnessMask && SeesawWitnessMask == other.SeesawWitnessMask && RequiredPropCount == other.RequiredPropCount && TargetHeightCentimeters == other.TargetHeightCentimeters && TargetXCentimeters == other.TargetXCentimeters && MinimumHeightCentimeters == other.MinimumHeightCentimeters && ScaleTargetTenths == other.ScaleTargetTenths)
			{
				return SeesawRequiredTorqueTenths == other.SeesawRequiredTorqueTenths;
			}
			return false;
		}

		public override bool Equals(object obj)
		{
			if (obj is IndoorStageRecipe other)
			{
				return Equals(other);
			}
			return false;
		}

		public override int GetHashCode()
		{
			return (int)(((((((((((((((((((((((((uint)(StageIndex * 397) ^ (uint)ObjectiveKind) * 397) ^ (uint)ModifierKind) * 397) ^ (uint)SupplySide) * 397) ^ (uint)ContentSeed) * 397) ^ SelectedPropMask) * 397) ^ ScaleWitnessMask) * 397) ^ SeesawWitnessMask) * 397) ^ RequiredPropCount) * 397) ^ TargetHeightCentimeters) * 397) ^ (uint)TargetXCentimeters) * 397) ^ MinimumHeightCentimeters) * 397) ^ (uint)ScaleTargetTenths) * 397) ^ SeesawRequiredTorqueTenths;
		}
	}
}
