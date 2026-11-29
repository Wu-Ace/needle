using System;
using System.Collections.Generic;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class InventoryPickupPrediction
	{
		private sealed class Pickup
		{
			internal uint Sequence;

			internal uint FindId;

			internal int Slot;

			internal int Stored;

			internal int Variant;

			internal byte MachineState;

			internal byte ExpandedNeedleType;

			internal int BatteryCharge;

			internal HayTool Tool;

			internal HayTool ReplacedTool;

			internal bool IsSwap;

			internal bool IsStack;

			internal int Quantity = 1;

			internal int TargetCount;

			internal float Started;
		}

		private readonly List<Pickup> pending = new List<Pickup>();

		public int PendingCount => pending.Count;

		public bool Begin(HayPlayerToolState authority, uint sequence, HayTool tool, int stored, uint findId, int variant, int unlockedSlots, float now)
		{
			return BeginWithQuantity(authority, sequence, tool, stored, findId, variant, unlockedSlots, now, 1, 0, 0uL);
		}

		public bool BeginWithQuantity(HayPlayerToolState authority, uint sequence, HayTool tool, int stored, uint findId, int variant, int unlockedSlots, float now, int quantity = 1, byte machineState = 0, ulong pressIdentity = 0uL)
		{
			HayPlayerToolState hayPlayerToolState = Project(authority, now);
			int num = ((stored == 0) ? hayPlayerToolState.FindBlueprintStack(tool, quantity, unlockedSlots, machineState, pressIdentity) : (-1));
			if (num >= 0)
			{
				pending.Add(new Pickup
				{
					Sequence = sequence,
					Slot = num,
					Tool = tool,
					Quantity = quantity,
					TargetCount = hayPlayerToolState.GetBlueprintCount(num) + quantity,
					IsStack = true,
					MachineState = machineState,
					Started = now
				});
				return true;
			}
			for (int i = 0; i < unlockedSlots && i < 7; i++)
			{
				if (hayPlayerToolState.GetSlot(i) == HayTool.None)
				{
					pending.Add(new Pickup
					{
						Sequence = sequence,
						Slot = i,
						Tool = tool,
						Stored = stored,
						FindId = findId,
						Variant = variant,
						Started = now,
						Quantity = quantity
					});
					return true;
				}
			}
			return false;
		}

		public bool BeginSwap(HayPlayerToolState authority, uint sequence, HayTool tool, int stored, uint findId, int variant, int unlockedSlots, float now)
		{
			if (pending.Count != 0)
			{
				return false;
			}
			for (int i = 0; i < unlockedSlots; i++)
			{
				if (authority.GetSlot(i) == HayTool.None)
				{
					return false;
				}
			}
			int selectedSlot = authority.SelectedSlot;
			if (selectedSlot >= unlockedSlots || !HaystackBalance.IsValidTool(authority.GetSlot(selectedSlot)) || authority.GetSlot(selectedSlot) == HayTool.Hands)
			{
				return false;
			}
			pending.Add(new Pickup
			{
				Sequence = sequence,
				Slot = selectedSlot,
				Tool = tool,
				Stored = stored,
				FindId = findId,
				Variant = variant,
				Started = now,
				IsSwap = true,
				ReplacedTool = authority.GetSlot(selectedSlot)
			});
			return true;
		}

		public HayPlayerToolState Project(HayPlayerToolState authority, float now)
		{
			HayPlayerToolState hayPlayerToolState = authority;
			for (int i = 0; i < pending.Count; i++)
			{
				Pickup pickup = pending[i];
				if (pickup.IsStack)
				{
					if (now - pickup.Started > 5f || (hayPlayerToolState.GetSlot(pickup.Slot) != pickup.Tool && hayPlayerToolState.GetSlot(pickup.Slot) != HayTool.None) || (hayPlayerToolState.GetSlot(pickup.Slot) == pickup.Tool && hayPlayerToolState.GetBlueprintCount(pickup.Slot) >= pickup.TargetCount))
					{
						pending.RemoveAt(i--);
						continue;
					}
					if (authority.GetSlot(pickup.Slot) == HayTool.None)
					{
						authority.SetSlot(pickup.Slot, pickup.Tool);
						if (authority.SelectedSlot == pickup.Slot)
						{
							authority.SelectedSlot = byte.MaxValue;
						}
					}
					authority.SetBlueprintCount(pickup.Slot, pickup.TargetCount);
					continue;
				}
				if (now - pickup.Started > 5f || (pickup.IsSwap ? (authority.GetSlot(pickup.Slot) != pickup.ReplacedTool) : (authority.GetSlot(pickup.Slot) != HayTool.None)))
				{
					pending.RemoveAt(i--);
					continue;
				}
				authority.SetSlot(pickup.Slot, pickup.Tool);
				authority.SetBlueprintCount(pickup.Slot, pickup.Quantity);
				authority.SetStoredHay(pickup.Slot, pickup.Stored);
				authority.SetBuriedFindIdentity(pickup.Slot, pickup.FindId, pickup.Variant);
				authority.SetMachineState(pickup.Slot, pickup.MachineState);
				authority.SetExpandedNeedleType(pickup.Slot, pickup.ExpandedNeedleType);
				authority.SetBatteryCharge(pickup.Slot, pickup.BatteryCharge);
				authority.SetSlotActive(pickup.Slot, active: false);
				authority.SetSlotUnloading(pickup.Slot, unloading: false);
				if (authority.SelectedSlot == pickup.Slot)
				{
					authority.SelectedSlot = byte.MaxValue;
				}
			}
			return authority;
		}

		public void Reject(uint sequence)
		{
			int num = pending.FindIndex((Pickup p) => p.Sequence == sequence);
			if (num < 0)
			{
				return;
			}
			Pickup pickup = pending[num];
			for (int num2 = num + 1; num2 < pending.Count; num2++)
			{
				if (pending[num2].IsStack && pending[num2].Slot == pickup.Slot)
				{
					pending[num2].TargetCount = Math.Max(1, pending[num2].TargetCount - pickup.Quantity);
				}
			}
			pending.RemoveAt(num);
		}

		public void SetMetadata(uint sequence, byte machineState, int batteryCharge)
		{
			SetMetadataWithQuantity(sequence, machineState, batteryCharge, 1, 0);
		}

		public void SetMetadataWithQuantity(uint sequence, byte machineState, int batteryCharge, int quantity, byte expandedNeedleType = 0)
		{
			foreach (Pickup item in pending)
			{
				if (item.Sequence == sequence)
				{
					item.Quantity = quantity;
					item.MachineState = machineState;
					item.ExpandedNeedleType = expandedNeedleType;
					item.BatteryCharge = Math.Max(0, batteryCharge);
					break;
				}
			}
		}

		public void Clear()
		{
			pending.Clear();
		}
	}
}
