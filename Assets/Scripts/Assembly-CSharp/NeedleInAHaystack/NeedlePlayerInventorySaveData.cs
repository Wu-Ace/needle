using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class NeedlePlayerInventorySaveData
	{
		public bool hasRecoveryAnchor;

		public Vector3 recoveryAnchorPosition;

		public Quaternion recoveryAnchorRotation;

		public uint blueprintCounts;

		public ulong slot0PressIdentity;

		public ulong slot1PressIdentity;

		public ulong slot2PressIdentity;

		public ulong slot3PressIdentity;

		public ulong slot4PressIdentity;

		public string playerId = string.Empty;

		public int slot0 = 255;

		public int slot1 = 255;

		public int slot2 = 255;

		public int slot3 = 255;

		public int slot4 = 255;

		public int selectedSlot = 255;

		public List<int> slot0StoredHay = new List<int>();

		public List<int> slot1StoredHay = new List<int>();

		public List<int> slot2StoredHay = new List<int>();

		public List<int> slot3StoredHay = new List<int>();

		public List<int> slot4StoredHay = new List<int>();

		public int slot0BatteryCharge;

		public byte slot0MachineState;

		public int slot1BatteryCharge;

		public byte slot1MachineState;

		public int slot2BatteryCharge;

		public int slot3BatteryCharge;

		public int slot4BatteryCharge;

		public byte slot2MachineState;

		public byte slot3MachineState;

		public byte slot4MachineState;

		public bool batteryStateInitialized;

		public int activeSlotMask;

		public int slot5 = 255;

		public int slot6 = 255;

		public List<int> slot5StoredHay = new List<int>();

		public List<int> slot6StoredHay = new List<int>();

		public int slot5BatteryCharge;

		public int slot6BatteryCharge;

		public byte slot5MachineState;

		public byte slot6MachineState;

		public ulong slot5PressIdentity;

		public ulong slot6PressIdentity;

		public uint blueprintCountsHigh;

		public int hayPiecesCollected;

		public int pendingAutomationHarvest;

		public bool receivedStartingNeedle;

		internal ulong AllBlueprintCounts => (blueprintCounts & 0x1FFFFFF) | ((ulong)blueprintCountsHigh << 25);

		internal int SlotTool(int slot)
		{
			return slot switch
			{
				0 => slot0, 
				1 => slot1, 
				2 => slot2, 
				3 => slot3, 
				4 => slot4, 
				5 => slot5, 
				6 => slot6, 
				_ => 255, 
			};
		}

		internal List<int> SlotStoredHay(int slot)
		{
			return slot switch
			{
				0 => slot0StoredHay, 
				1 => slot1StoredHay, 
				2 => slot2StoredHay, 
				3 => slot3StoredHay, 
				4 => slot4StoredHay, 
				5 => slot5StoredHay, 
				6 => slot6StoredHay, 
				_ => null, 
			};
		}

		internal int SlotBatteryCharge(int slot)
		{
			return slot switch
			{
				0 => slot0BatteryCharge, 
				1 => slot1BatteryCharge, 
				2 => slot2BatteryCharge, 
				3 => slot3BatteryCharge, 
				4 => slot4BatteryCharge, 
				5 => slot5BatteryCharge, 
				6 => slot6BatteryCharge, 
				_ => 0, 
			};
		}

		internal byte SlotMachineState(int slot)
		{
			return slot switch
			{
				0 => slot0MachineState, 
				1 => slot1MachineState, 
				2 => slot2MachineState, 
				3 => slot3MachineState, 
				4 => slot4MachineState, 
				5 => slot5MachineState, 
				6 => slot6MachineState, 
				_ => 0, 
			};
		}

		internal ulong SlotPressIdentity(int slot)
		{
			return slot switch
			{
				0 => slot0PressIdentity, 
				1 => slot1PressIdentity, 
				2 => slot2PressIdentity, 
				3 => slot3PressIdentity, 
				4 => slot4PressIdentity, 
				5 => slot5PressIdentity, 
				6 => slot6PressIdentity, 
				_ => 0uL, 
			};
		}

		internal int SlotBlueprintCount(int slot)
		{
			if (slot >= 0 && slot <= 6)
			{
				return (int)((AllBlueprintCounts >> slot * 5) & 0x1F) + 1;
			}
			return 1;
		}

		internal NeedlePlayerInventorySaveData CloneManaged()
		{
			NeedlePlayerInventorySaveData obj = (NeedlePlayerInventorySaveData)MemberwiseClone();
			obj.selectedSlot = 255;
			obj.activeSlotMask = 0;
			obj.slot0StoredHay = ((slot0StoredHay != null) ? new List<int>(slot0StoredHay) : new List<int>());
			obj.slot1StoredHay = ((slot1StoredHay != null) ? new List<int>(slot1StoredHay) : new List<int>());
			obj.slot2StoredHay = ((slot2StoredHay != null) ? new List<int>(slot2StoredHay) : new List<int>());
			obj.slot3StoredHay = ((slot3StoredHay != null) ? new List<int>(slot3StoredHay) : new List<int>());
			obj.slot4StoredHay = ((slot4StoredHay != null) ? new List<int>(slot4StoredHay) : new List<int>());
			obj.slot5StoredHay = ((slot5StoredHay != null) ? new List<int>(slot5StoredHay) : new List<int>());
			obj.slot6StoredHay = ((slot6StoredHay != null) ? new List<int>(slot6StoredHay) : new List<int>());
			return obj;
		}
	}
}
