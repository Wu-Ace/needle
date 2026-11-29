using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public struct HayPlayerToolState : INetworkSerializable, IEquatable<HayPlayerToolState>
	{
		public const int SlotCount = 7;

		public const byte NoSelection = byte.MaxValue;

		public ulong BlueprintCounts;

		public const int BlueprintStackLimit = 20;

		public ulong Slot0PressIdentity;

		public ulong Slot1PressIdentity;

		public ulong Slot2PressIdentity;

		public ulong Slot3PressIdentity;

		public ulong Slot4PressIdentity;

		public ulong Slot5PressIdentity;

		public ulong Slot6PressIdentity;

		public ulong ClientId;

		public HayTool Slot0;

		public HayTool Slot1;

		public HayTool Slot2;

		public HayTool Slot3;

		public HayTool Slot4;

		public HayTool Slot5;

		public HayTool Slot6;

		public byte SelectedSlot;

		public uint SelectionSequence;

		public uint CargoSequence;

		public ushort Slot0StoredHay;

		public ushort Slot1StoredHay;

		public ushort Slot2StoredHay;

		public ushort Slot3StoredHay;

		public ushort Slot4StoredHay;

		public ushort Slot5StoredHay;

		public ushort Slot6StoredHay;

		public ushort Slot0BatteryCharge;

		public byte Slot0MachineState;

		public ushort Slot1BatteryCharge;

		public byte Slot1MachineState;

		public ushort Slot2BatteryCharge;

		public ushort Slot3BatteryCharge;

		public ushort Slot4BatteryCharge;

		public ushort Slot5BatteryCharge;

		public ushort Slot6BatteryCharge;

		public byte Slot2MachineState;

		public byte Slot3MachineState;

		public byte Slot4MachineState;

		public byte Slot5MachineState;

		public byte Slot6MachineState;

		public byte ActiveSlotMask;

		public byte UnloadingSlotMask;

		public byte UseSequence;

		public int CollectedHay;

		public uint Slot0FindId;

		public uint Slot1FindId;

		public uint Slot2FindId;

		public uint Slot3FindId;

		public uint Slot4FindId;

		public uint Slot5FindId;

		public uint Slot6FindId;

		public byte Slot0FindVariantStage;

		public byte Slot1FindVariantStage;

		public byte Slot2FindVariantStage;

		public byte Slot3FindVariantStage;

		public byte Slot4FindVariantStage;

		public byte Slot5FindVariantStage;

		public byte Slot6FindVariantStage;

		public ulong Slot0PigNetworkObjectId;

		public ulong Slot1PigNetworkObjectId;

		public ulong Slot2PigNetworkObjectId;

		public ulong Slot3PigNetworkObjectId;

		public ulong Slot4PigNetworkObjectId;

		public ulong Slot5PigNetworkObjectId;

		public ulong Slot6PigNetworkObjectId;

		public ulong ExpandedNeedleTypes;

		public HayTool EquippedTool
		{
			get
			{
				HayTool hayTool = ((SelectedSlot < 7) ? GetSlot(SelectedSlot) : HayTool.None);
				if (hayTool != HayTool.None)
				{
					return hayTool;
				}
				return HayTool.Hands;
			}
		}

		public static bool IsStackableBlueprint(HayTool tool)
		{
			if (AutomationBalance.IsBlueprint(tool) || tool == HayTool.Conveyor || tool == HayTool.Shredder)
			{
				return tool != HayTool.Easel;
			}
			return false;
		}

		public HayPlayerToolState(ulong clientId, HayTool equippedTool)
		{
			BlueprintCounts = 0uL;
			Slot0PressIdentity = 0uL;
			Slot1PressIdentity = 0uL;
			Slot2PressIdentity = 0uL;
			Slot3PressIdentity = 0uL;
			Slot4PressIdentity = 0uL;
			Slot5PressIdentity = 0uL;
			Slot6PressIdentity = 0uL;
			ClientId = clientId;
			Slot0 = HayTool.None;
			Slot1 = HayTool.None;
			Slot2 = HayTool.None;
			Slot3 = HayTool.None;
			Slot4 = HayTool.None;
			Slot5 = HayTool.None;
			Slot6 = HayTool.None;
			SelectedSlot = byte.MaxValue;
			SelectionSequence = 0u;
			CargoSequence = 0u;
			Slot0StoredHay = 0;
			Slot1StoredHay = 0;
			Slot2StoredHay = 0;
			Slot3StoredHay = 0;
			Slot4StoredHay = 0;
			Slot5StoredHay = 0;
			Slot6StoredHay = 0;
			Slot0BatteryCharge = 0;
			Slot0MachineState = 0;
			Slot1BatteryCharge = 0;
			Slot1MachineState = 0;
			Slot2BatteryCharge = 0;
			Slot3BatteryCharge = 0;
			Slot4BatteryCharge = 0;
			Slot5BatteryCharge = 0;
			Slot6BatteryCharge = 0;
			Slot2MachineState = 0;
			Slot3MachineState = 0;
			Slot4MachineState = 0;
			Slot5MachineState = 0;
			Slot6MachineState = 0;
			ActiveSlotMask = 0;
			UnloadingSlotMask = 0;
			UseSequence = 0;
			CollectedHay = 0;
			Slot0FindId = 0u;
			Slot1FindId = 0u;
			Slot2FindId = 0u;
			Slot3FindId = 0u;
			Slot4FindId = 0u;
			Slot5FindId = 0u;
			Slot6FindId = 0u;
			Slot0FindVariantStage = 0;
			Slot1FindVariantStage = 0;
			Slot2FindVariantStage = 0;
			Slot3FindVariantStage = 0;
			Slot4FindVariantStage = 0;
			Slot5FindVariantStage = 0;
			Slot6FindVariantStage = 0;
			Slot0PigNetworkObjectId = 0uL;
			Slot1PigNetworkObjectId = 0uL;
			Slot2PigNetworkObjectId = 0uL;
			Slot3PigNetworkObjectId = 0uL;
			Slot4PigNetworkObjectId = 0uL;
			Slot5PigNetworkObjectId = 0uL;
			Slot6PigNetworkObjectId = 0uL;
			ExpandedNeedleTypes = 0uL;
			if (equippedTool != HayTool.Hands && equippedTool != HayTool.None)
			{
				Slot0 = equippedTool;
				SelectedSlot = 0;
			}
		}

		public HayTool GetSlot(int slot)
		{
			return slot switch
			{
				0 => Slot0, 
				1 => Slot1, 
				2 => Slot2, 
				3 => Slot3, 
				4 => Slot4, 
				5 => Slot5, 
				6 => Slot6, 
				_ => HayTool.None, 
			};
		}

		public void SetSlot(int slot, HayTool tool)
		{
			if (GetSlot(slot) != tool || tool == HayTool.None)
			{
				SetBlueprintCount(slot, 1);
			}
			if (tool != HayTool.BalePress || GetSlot(slot) != tool)
			{
				SetPressIdentity(slot, 0uL);
			}
			if (GetSlot(slot) != tool)
			{
				SetMachineState(slot, 0);
			}
			switch (slot)
			{
			case 0:
				Slot0 = tool;
				break;
			case 1:
				Slot1 = tool;
				break;
			case 2:
				Slot2 = tool;
				break;
			case 3:
				Slot3 = tool;
				break;
			case 4:
				Slot4 = tool;
				break;
			case 5:
				Slot5 = tool;
				break;
			case 6:
				Slot6 = tool;
				break;
			}
			if (!BuriedFindInventory.IsFindTool(tool))
			{
				ClearBuriedFindIdentity(slot);
			}
			if (tool != HayTool.Pig)
			{
				ClearPigIdentity(slot);
			}
		}

		public int GetBlueprintCount(int slot)
		{
			if (slot < 0 || slot >= 7 || !IsStackableBlueprint(GetSlot(slot)))
			{
				return 1;
			}
			return Mathf.Clamp((int)((BlueprintCounts >> slot * 5) & 0x1F) + 1, 1, 20);
		}

		public void SetBlueprintCount(int slot, int count)
		{
			if (slot >= 0 && slot < 7)
			{
				int num = slot * 5;
				BlueprintCounts = (BlueprintCounts & (ulong)(~(31L << num))) | (ulong)((long)(Mathf.Clamp(count, 1, 20) - 1) << num);
			}
		}

		public void ConsumeBlueprint(int slot)
		{
			int blueprintCount = GetBlueprintCount(slot);
			if (blueprintCount <= 1)
			{
				SetSlot(slot, HayTool.None);
				return;
			}
			SetBlueprintCount(slot, blueprintCount - 1);
			SetPressIdentity(slot, 0uL);
		}

		public int FindBlueprintStack(HayTool tool, int amount, int unlockedSlots, byte machineState = 0, ulong pressIdentity = 0uL)
		{
			if (!FullGameFeatures.Enabled || !IsStackableBlueprint(tool) || pressIdentity != 0L)
			{
				return -1;
			}
			for (int i = 0; i < Mathf.Min(unlockedSlots, 7); i++)
			{
				if (GetSlot(i) != tool || GetStoredHay(i) != 0 || GetPressIdentity(i) != 0L)
				{
					continue;
				}
				bool num;
				if (!MachineUpgradeBalance.Supports(tool))
				{
					if (tool == HayTool.PowerPole || tool == HayTool.BeltLift)
					{
						goto IL_0070;
					}
					num = GetMachineState(i) == machineState;
				}
				else
				{
					num = MachineUpgradeBalance.Normalize(tool, GetMachineState(i)) == MachineUpgradeBalance.Normalize(tool, machineState);
				}
				if (!num)
				{
					continue;
				}
				goto IL_0070;
				IL_0070:
				if (GetBlueprintCount(i) + amount <= 20)
				{
					return i;
				}
			}
			return -1;
		}

		public ulong GetPressIdentity(int slot)
		{
			return slot switch
			{
				0 => Slot0PressIdentity, 
				1 => Slot1PressIdentity, 
				2 => Slot2PressIdentity, 
				3 => Slot3PressIdentity, 
				4 => Slot4PressIdentity, 
				5 => Slot5PressIdentity, 
				6 => Slot6PressIdentity, 
				_ => 0uL, 
			};
		}

		public void SetPressIdentity(int slot, ulong identity)
		{
			switch (slot)
			{
			case 0:
				Slot0PressIdentity = identity;
				break;
			case 1:
				Slot1PressIdentity = identity;
				break;
			case 2:
				Slot2PressIdentity = identity;
				break;
			case 3:
				Slot3PressIdentity = identity;
				break;
			case 4:
				Slot4PressIdentity = identity;
				break;
			case 5:
				Slot5PressIdentity = identity;
				break;
			case 6:
				Slot6PressIdentity = identity;
				break;
			}
		}

		public uint GetBuriedFindId(int slot)
		{
			return slot switch
			{
				0 => Slot0FindId, 
				1 => Slot1FindId, 
				2 => Slot2FindId, 
				3 => Slot3FindId, 
				4 => Slot4FindId, 
				5 => Slot5FindId, 
				6 => Slot6FindId, 
				_ => 0u, 
			};
		}

		public int GetBuriedFindVariantStage(int slot)
		{
			return slot switch
			{
				0 => Slot0FindVariantStage, 
				1 => Slot1FindVariantStage, 
				2 => Slot2FindVariantStage, 
				3 => Slot3FindVariantStage, 
				4 => Slot4FindVariantStage, 
				5 => Slot5FindVariantStage, 
				6 => Slot6FindVariantStage, 
				_ => 0, 
			};
		}

		public void SetBuriedFindIdentity(int slot, uint findId, int variantStage)
		{
			byte b = (byte)Mathf.Clamp(variantStage, 0, 255);
			switch (slot)
			{
			case 0:
				Slot0FindId = findId;
				Slot0FindVariantStage = b;
				break;
			case 1:
				Slot1FindId = findId;
				Slot1FindVariantStage = b;
				break;
			case 2:
				Slot2FindId = findId;
				Slot2FindVariantStage = b;
				break;
			case 3:
				Slot3FindId = findId;
				Slot3FindVariantStage = b;
				break;
			case 4:
				Slot4FindId = findId;
				Slot4FindVariantStage = b;
				break;
			case 5:
				Slot5FindId = findId;
				Slot5FindVariantStage = b;
				break;
			case 6:
				Slot6FindId = findId;
				Slot6FindVariantStage = b;
				break;
			}
		}

		public void ClearBuriedFindIdentity(int slot)
		{
			SetBuriedFindIdentity(slot, 0u, 0);
		}

		public ulong GetPigNetworkObjectId(int slot)
		{
			return slot switch
			{
				0 => Slot0PigNetworkObjectId, 
				1 => Slot1PigNetworkObjectId, 
				2 => Slot2PigNetworkObjectId, 
				3 => Slot3PigNetworkObjectId, 
				4 => Slot4PigNetworkObjectId, 
				5 => Slot5PigNetworkObjectId, 
				6 => Slot6PigNetworkObjectId, 
				_ => 0uL, 
			};
		}

		public void SetPigIdentity(int slot, ulong networkObjectId)
		{
			switch (slot)
			{
			case 0:
				Slot0PigNetworkObjectId = networkObjectId;
				break;
			case 1:
				Slot1PigNetworkObjectId = networkObjectId;
				break;
			case 2:
				Slot2PigNetworkObjectId = networkObjectId;
				break;
			case 3:
				Slot3PigNetworkObjectId = networkObjectId;
				break;
			case 4:
				Slot4PigNetworkObjectId = networkObjectId;
				break;
			case 5:
				Slot5PigNetworkObjectId = networkObjectId;
				break;
			case 6:
				Slot6PigNetworkObjectId = networkObjectId;
				break;
			}
		}

		public void ClearPigIdentity(int slot)
		{
			SetPigIdentity(slot, 0uL);
		}

		public ushort GetStoredHay(int slot)
		{
			return slot switch
			{
				0 => Slot0StoredHay, 
				1 => Slot1StoredHay, 
				2 => Slot2StoredHay, 
				3 => Slot3StoredHay, 
				4 => Slot4StoredHay, 
				5 => Slot5StoredHay, 
				6 => Slot6StoredHay, 
				_ => 0, 
			};
		}

		public void SetStoredHay(int slot, int count)
		{
			ushort num = (ushort)Mathf.Clamp(count, 0, 65535);
			switch (slot)
			{
			case 0:
				Slot0StoredHay = num;
				break;
			case 1:
				Slot1StoredHay = num;
				break;
			case 2:
				Slot2StoredHay = num;
				break;
			case 3:
				Slot3StoredHay = num;
				break;
			case 4:
				Slot4StoredHay = num;
				break;
			case 5:
				Slot5StoredHay = num;
				break;
			case 6:
				Slot6StoredHay = num;
				break;
			}
		}

		public byte GetMachineState(int slot)
		{
			return slot switch
			{
				0 => Slot0MachineState, 
				1 => Slot1MachineState, 
				2 => Slot2MachineState, 
				3 => Slot3MachineState, 
				4 => Slot4MachineState, 
				5 => Slot5MachineState, 
				6 => Slot6MachineState, 
				_ => 0, 
			};
		}

		public void SetMachineState(int slot, byte state)
		{
			switch (slot)
			{
			case 0:
				Slot0MachineState = state;
				break;
			case 1:
				Slot1MachineState = state;
				break;
			case 2:
				Slot2MachineState = state;
				break;
			case 3:
				Slot3MachineState = state;
				break;
			case 4:
				Slot4MachineState = state;
				break;
			case 5:
				Slot5MachineState = state;
				break;
			case 6:
				Slot6MachineState = state;
				break;
			}
			SetExpandedNeedleType(slot, 0);
		}

		public byte GetExpandedNeedleType(int slot)
		{
			if (slot < 0 || slot >= 7)
			{
				return 0;
			}
			return (byte)(ExpandedNeedleTypes >> slot * 8);
		}

		public void SetExpandedNeedleType(int slot, byte type)
		{
			if (slot >= 0 && slot < 7)
			{
				int num = slot * 8;
				ExpandedNeedleTypes = (ExpandedNeedleTypes & (ulong)(~(255L << num))) | ((ulong)type << num);
			}
		}

		public int GetNeedlePresentation(int slot)
		{
			return NeedleTypeCatalog.Presentation(GetMachineState(slot), GetExpandedNeedleType(slot));
		}

		public void SetNeedlePresentation(int slot, int presentation)
		{
			SetMachineState(slot, NeedleTypeCatalog.Legacy(presentation));
			SetExpandedNeedleType(slot, NeedleTypeCatalog.Expanded(presentation));
		}

		public ushort GetBatteryCharge(int slot)
		{
			return slot switch
			{
				0 => Slot0BatteryCharge, 
				1 => Slot1BatteryCharge, 
				2 => Slot2BatteryCharge, 
				3 => Slot3BatteryCharge, 
				4 => Slot4BatteryCharge, 
				5 => Slot5BatteryCharge, 
				6 => Slot6BatteryCharge, 
				_ => 0, 
			};
		}

		public void SetBatteryCharge(int slot, int charge)
		{
			ushort num = (ushort)Mathf.Clamp(charge, 0, 10000);
			switch (slot)
			{
			case 0:
				Slot0BatteryCharge = num;
				break;
			case 1:
				Slot1BatteryCharge = num;
				break;
			case 2:
				Slot2BatteryCharge = num;
				break;
			case 3:
				Slot3BatteryCharge = num;
				break;
			case 4:
				Slot4BatteryCharge = num;
				break;
			case 5:
				Slot5BatteryCharge = num;
				break;
			case 6:
				Slot6BatteryCharge = num;
				break;
			}
		}

		public bool IsSlotActive(int slot)
		{
			if (slot >= 0 && slot < 7)
			{
				return (ActiveSlotMask & (1 << slot)) != 0;
			}
			return false;
		}

		public void SetSlotActive(int slot, bool active)
		{
			if (slot >= 0 && slot < 7)
			{
				if (active)
				{
					ActiveSlotMask = (byte)(ActiveSlotMask | (1 << slot));
				}
				else
				{
					ActiveSlotMask = (byte)(ActiveSlotMask & ~(1 << slot));
				}
			}
		}

		public bool IsSlotUnloading(int slot)
		{
			if (slot >= 0 && slot < 7)
			{
				return (UnloadingSlotMask & (1 << slot)) != 0;
			}
			return false;
		}

		public void SetSlotUnloading(int slot, bool unloading)
		{
			if (slot >= 0 && slot < 7)
			{
				if (unloading)
				{
					UnloadingSlotMask = (byte)(UnloadingSlotMask | (1 << slot));
				}
				else
				{
					UnloadingSlotMask = (byte)(UnloadingSlotMask & ~(1 << slot));
				}
			}
		}

		public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
		{
			serializer.SerializeValue(ref BlueprintCounts, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot0PressIdentity, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot1PressIdentity, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot2PressIdentity, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot3PressIdentity, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot4PressIdentity, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot5PressIdentity, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot6PressIdentity, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref ClientId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot0, default(FastBufferWriter.ForEnums));
			serializer.SerializeValue(ref Slot1, default(FastBufferWriter.ForEnums));
			serializer.SerializeValue(ref Slot2, default(FastBufferWriter.ForEnums));
			serializer.SerializeValue(ref Slot3, default(FastBufferWriter.ForEnums));
			serializer.SerializeValue(ref Slot4, default(FastBufferWriter.ForEnums));
			serializer.SerializeValue(ref Slot5, default(FastBufferWriter.ForEnums));
			serializer.SerializeValue(ref Slot6, default(FastBufferWriter.ForEnums));
			serializer.SerializeValue(ref SelectedSlot);
			serializer.SerializeValue(ref SelectionSequence, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref CargoSequence, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot0StoredHay, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot1StoredHay, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot2StoredHay, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot3StoredHay, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot4StoredHay, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot5StoredHay, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot6StoredHay, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot0BatteryCharge, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot0MachineState);
			serializer.SerializeValue(ref Slot1BatteryCharge, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot1MachineState);
			serializer.SerializeValue(ref Slot2BatteryCharge, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot3BatteryCharge, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot4BatteryCharge, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot5BatteryCharge, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot6BatteryCharge, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot2MachineState);
			serializer.SerializeValue(ref Slot3MachineState);
			serializer.SerializeValue(ref Slot4MachineState);
			serializer.SerializeValue(ref Slot5MachineState);
			serializer.SerializeValue(ref Slot6MachineState);
			serializer.SerializeValue(ref ActiveSlotMask);
			serializer.SerializeValue(ref UnloadingSlotMask);
			serializer.SerializeValue(ref UseSequence);
			serializer.SerializeValue(ref CollectedHay, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot0FindId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot1FindId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot2FindId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot3FindId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot4FindId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot5FindId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot6FindId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot0FindVariantStage);
			serializer.SerializeValue(ref Slot1FindVariantStage);
			serializer.SerializeValue(ref Slot2FindVariantStage);
			serializer.SerializeValue(ref Slot3FindVariantStage);
			serializer.SerializeValue(ref Slot4FindVariantStage);
			serializer.SerializeValue(ref Slot5FindVariantStage);
			serializer.SerializeValue(ref Slot6FindVariantStage);
			serializer.SerializeValue(ref Slot0PigNetworkObjectId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot1PigNetworkObjectId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot2PigNetworkObjectId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot3PigNetworkObjectId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot4PigNetworkObjectId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot5PigNetworkObjectId, default(FastBufferWriter.ForPrimitives));
			serializer.SerializeValue(ref Slot6PigNetworkObjectId, default(FastBufferWriter.ForPrimitives));
			byte value = 0;
			if (serializer.IsWriter)
			{
				for (int i = 0; i < 7; i++)
				{
					if (GetExpandedNeedleType(i) != 0)
					{
						value |= (byte)(1 << i);
					}
				}
			}
			serializer.SerializeValue(ref value);
			if (serializer.IsReader)
			{
				ExpandedNeedleTypes = 0uL;
			}
			for (int j = 0; j < 7; j++)
			{
				if ((value & (1 << j)) != 0)
				{
					byte value2 = GetExpandedNeedleType(j);
					serializer.SerializeValue(ref value2);
					if (serializer.IsReader)
					{
						SetExpandedNeedleType(j, value2);
					}
				}
			}
		}

		public bool Equals(HayPlayerToolState other)
		{
			if (BlueprintCounts == other.BlueprintCounts && Slot0PressIdentity == other.Slot0PressIdentity && Slot1PressIdentity == other.Slot1PressIdentity && Slot2PressIdentity == other.Slot2PressIdentity && Slot3PressIdentity == other.Slot3PressIdentity && Slot4PressIdentity == other.Slot4PressIdentity && Slot5PressIdentity == other.Slot5PressIdentity && Slot6PressIdentity == other.Slot6PressIdentity && ClientId == other.ClientId && Slot0 == other.Slot0 && Slot1 == other.Slot1 && Slot2 == other.Slot2 && Slot3 == other.Slot3 && Slot4 == other.Slot4 && Slot5 == other.Slot5 && Slot6 == other.Slot6 && SelectedSlot == other.SelectedSlot && SelectionSequence == other.SelectionSequence && CargoSequence == other.CargoSequence && Slot0StoredHay == other.Slot0StoredHay && Slot1StoredHay == other.Slot1StoredHay && Slot2StoredHay == other.Slot2StoredHay && Slot3StoredHay == other.Slot3StoredHay && Slot4StoredHay == other.Slot4StoredHay && Slot5StoredHay == other.Slot5StoredHay && Slot6StoredHay == other.Slot6StoredHay && Slot0BatteryCharge == other.Slot0BatteryCharge && Slot0MachineState == other.Slot0MachineState && Slot1BatteryCharge == other.Slot1BatteryCharge && Slot1MachineState == other.Slot1MachineState && Slot2BatteryCharge == other.Slot2BatteryCharge && Slot3BatteryCharge == other.Slot3BatteryCharge && Slot4BatteryCharge == other.Slot4BatteryCharge && Slot5BatteryCharge == other.Slot5BatteryCharge && Slot6BatteryCharge == other.Slot6BatteryCharge && Slot2MachineState == other.Slot2MachineState && Slot3MachineState == other.Slot3MachineState && Slot4MachineState == other.Slot4MachineState && Slot5MachineState == other.Slot5MachineState && Slot6MachineState == other.Slot6MachineState && ActiveSlotMask == other.ActiveSlotMask && UnloadingSlotMask == other.UnloadingSlotMask && UseSequence == other.UseSequence && CollectedHay == other.CollectedHay && Slot0FindId == other.Slot0FindId && Slot1FindId == other.Slot1FindId && Slot2FindId == other.Slot2FindId && Slot3FindId == other.Slot3FindId && Slot4FindId == other.Slot4FindId && Slot5FindId == other.Slot5FindId && Slot6FindId == other.Slot6FindId && Slot0FindVariantStage == other.Slot0FindVariantStage && Slot1FindVariantStage == other.Slot1FindVariantStage && Slot2FindVariantStage == other.Slot2FindVariantStage && Slot3FindVariantStage == other.Slot3FindVariantStage && Slot4FindVariantStage == other.Slot4FindVariantStage && Slot5FindVariantStage == other.Slot5FindVariantStage && Slot6FindVariantStage == other.Slot6FindVariantStage && Slot0PigNetworkObjectId == other.Slot0PigNetworkObjectId && Slot1PigNetworkObjectId == other.Slot1PigNetworkObjectId && Slot2PigNetworkObjectId == other.Slot2PigNetworkObjectId && Slot3PigNetworkObjectId == other.Slot3PigNetworkObjectId && Slot4PigNetworkObjectId == other.Slot4PigNetworkObjectId && Slot5PigNetworkObjectId == other.Slot5PigNetworkObjectId && Slot6PigNetworkObjectId == other.Slot6PigNetworkObjectId)
			{
				return ExpandedNeedleTypes == other.ExpandedNeedleTypes;
			}
			return false;
		}

		public override bool Equals(object obj)
		{
			if (obj is HayPlayerToolState other)
			{
				return Equals(other);
			}
			return false;
		}

		public override int GetHashCode()
		{
			return (int)(((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((uint)((ClientId.GetHashCode() ^ BlueprintCounts.GetHashCode()) * 397) ^ (uint)Slot0) * 397) ^ (uint)Slot1) * 397) ^ (uint)Slot2) * 397) ^ (uint)Slot3) * 397) ^ (uint)Slot4) * 397) ^ (uint)Slot5) * 397) ^ (uint)Slot6) * 397) ^ SelectedSlot) * 397) ^ SelectionSequence) * 397) ^ CargoSequence) * 397) ^ Slot0StoredHay) * 397) ^ Slot1StoredHay) * 397) ^ Slot2StoredHay) * 397) ^ Slot3StoredHay) * 397) ^ Slot4StoredHay) * 397) ^ Slot5StoredHay) * 397) ^ Slot6StoredHay) * 397) ^ Slot0BatteryCharge) * 397) ^ Slot0MachineState) * 397) ^ Slot1BatteryCharge) * 397) ^ Slot1MachineState) * 397) ^ Slot2BatteryCharge) * 397) ^ Slot3BatteryCharge) * 397) ^ Slot4BatteryCharge) * 397) ^ Slot5BatteryCharge) * 397) ^ Slot6BatteryCharge) * 397) ^ Slot2MachineState) * 397) ^ Slot3MachineState) * 397) ^ Slot4MachineState) * 397) ^ Slot5MachineState) * 397) ^ Slot6MachineState) * 397) ^ ActiveSlotMask) * 397) ^ UnloadingSlotMask) * 397) ^ UseSequence) * 397) ^ (uint)CollectedHay) * 397) ^ Slot0FindId) * 397) ^ Slot1FindId) * 397) ^ Slot2FindId) * 397) ^ Slot3FindId) * 397) ^ Slot4FindId) * 397) ^ Slot5FindId) * 397) ^ Slot6FindId) * 397) ^ Slot0FindVariantStage) * 397) ^ Slot1FindVariantStage) * 397) ^ Slot2FindVariantStage) * 397) ^ Slot3FindVariantStage) * 397) ^ Slot4FindVariantStage) * 397) ^ Slot5FindVariantStage) * 397) ^ Slot6FindVariantStage) * 397) ^ (uint)Slot0PigNetworkObjectId.GetHashCode()) * 397) ^ (uint)Slot1PigNetworkObjectId.GetHashCode()) * 397) ^ (uint)Slot2PigNetworkObjectId.GetHashCode()) * 397) ^ (uint)Slot3PigNetworkObjectId.GetHashCode()) * 397) ^ (uint)Slot4PigNetworkObjectId.GetHashCode()) * 397) ^ (uint)Slot5PigNetworkObjectId.GetHashCode()) * 397) ^ (uint)Slot6PigNetworkObjectId.GetHashCode()) * 397) ^ ExpandedNeedleTypes.GetHashCode();
		}
	}
}
