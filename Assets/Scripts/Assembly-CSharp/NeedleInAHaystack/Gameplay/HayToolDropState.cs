using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public struct HayToolDropState : INetworkSerializable, IEquatable<HayToolDropState>
	{
		public uint DropId;

		public HayTool Tool;

		public Vector3 Position;

		public Quaternion Rotation;

		public ushort StoredHay;

		public bool Active;

		public bool ShelfParked;

		public uint SkinStyle;

		public byte MachineState;

		public float ConveyorLength;

		public Vector3 PlatformSize;

		public Vector3 ConveyorStartTangent;

		public Vector3 ConveyorEndTangent;

		public byte ExpandedNeedleType;

		public HayToolDropState(uint dropId, HayTool tool, Vector3 position, Quaternion rotation, ushort storedHay = 0, bool active = false, bool shelfParked = false, uint skinStyle = 0u, byte machineState = 0, float conveyorLength = 0f, Vector3 conveyorStartTangent = default(Vector3), Vector3 conveyorEndTangent = default(Vector3), Vector3 platformSize = default(Vector3))
		{
			PlatformSize = tool switch
			{
				HayTool.BeltLift => BeltLiftSpan.Normalize(platformSize), 
				HayTool.Bridge => BridgeSpan.Normalize(platformSize), 
				HayTool.Platform => PlatformDimensions.Normalize(platformSize), 
				HayTool.Ladder => LadderSpan.Normalize(platformSize), 
				_ => Vector3.zero, 
			};
			ConveyorStartTangent = conveyorStartTangent;
			ConveyorEndTangent = conveyorEndTangent;
			ConveyorLength = ((tool == HayTool.Conveyor) ? ConveyorLengthPolicy.Normalize(conveyorLength) : ((tool == HayTool.FlexiblePipe && float.IsFinite(conveyorLength)) ? Mathf.Clamp(conveyorLength, 0f, 10f) : 0f));
			DropId = dropId;
			Tool = tool;
			Position = position;
			Rotation = rotation;
			StoredHay = storedHay;
			Active = active;
			ShelfParked = shelfParked;
			SkinStyle = (SkinCatalog.IsValidStyle(skinStyle) ? skinStyle : 0u);
			MachineState = MachineUpgradeBalance.Normalize(tool, machineState);
			ExpandedNeedleType = 0;
		}

		public HayToolDropState WithExpandedNeedleType(byte expandedNeedleType)
		{
			HayToolDropState result = this;
			result.ExpandedNeedleType = (byte)((Tool == HayTool.Needle) ? expandedNeedleType : 0);
			return result;
		}

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref DropId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Tool, default(FastBufferWriter.ForEnums));
			serializer.SerializeValue(ref Position);
			serializer.SerializeValue(ref Rotation);
			serializer.SerializeValue(ref StoredHay, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Active, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref ShelfParked, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref SkinStyle, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref MachineState);
			serializer.SerializeValue(ref ConveyorLength, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref PlatformSize);
			serializer.SerializeValue(ref ConveyorStartTangent);
			serializer.SerializeValue(ref ConveyorEndTangent);
			serializer.SerializeValue(ref ExpandedNeedleType);
		}

		public bool Equals(HayToolDropState other)
		{
			if (DropId == other.DropId && Tool == other.Tool && PlatformSize.Equals(other.PlatformSize) && Position.Equals(other.Position) && Rotation.Equals(other.Rotation) && StoredHay == other.StoredHay && Active == other.Active && ShelfParked == other.ShelfParked && SkinStyle == other.SkinStyle && MachineState == other.MachineState && ConveyorLength.Equals(other.ConveyorLength) && ConveyorStartTangent.Equals(other.ConveyorStartTangent) && ConveyorEndTangent.Equals(other.ConveyorEndTangent))
			{
				return ExpandedNeedleType == other.ExpandedNeedleType;
			}
			return false;
		}

		public override bool Equals(object obj)
		{
			if (obj is HayToolDropState other)
			{
				return Equals(other);
			}
			return false;
		}

		public override int GetHashCode()
		{
			return (int)(((((((((((((((((((((((((DropId * 397) ^ (uint)Tool) * 397) ^ (uint)Position.GetHashCode()) * 397) ^ (uint)Rotation.GetHashCode()) * 397) ^ StoredHay) * 397) ^ (uint)Active.GetHashCode()) * 397) ^ (uint)SkinStyle.GetHashCode()) * 397) ^ MachineState) * 397) ^ (uint)ConveyorLength.GetHashCode()) * 397) ^ (uint)PlatformSize.GetHashCode()) * 397) ^ (uint)ConveyorStartTangent.GetHashCode()) * 397) ^ (uint)ConveyorEndTangent.GetHashCode()) * 397) ^ ExpandedNeedleType) * 397) ^ ShelfParked.GetHashCode();
		}
	}
}
