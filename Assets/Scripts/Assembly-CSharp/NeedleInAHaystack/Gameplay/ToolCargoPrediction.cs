using System;
using System.Collections.Generic;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class ToolCargoPrediction
	{
		private struct Action
		{
			internal uint Sequence;

			internal int Slot;

			internal int Amount;

			internal int Capacity;

			internal HayTool Tool;

			internal bool Unload;

			internal bool Control;

			internal bool Active;

			internal bool Unloading;
		}

		private readonly List<Action> pending = new List<Action>(8);

		private uint sequence;

		private bool initialized;

		public int PendingCount => pending.Count;

		public uint Begin(HayPlayerToolState authoritative, int slot, HayTool tool, int amount, int capacity, bool unload)
		{
			Reconcile(authoritative.CargoSequence);
			if (pending.Count >= 8 || slot < 0 || slot >= 7 || authoritative.GetSlot(slot) != tool)
			{
				return 0u;
			}
			if (!initialized || (int)(authoritative.CargoSequence - sequence) > 0)
			{
				sequence = authoritative.CargoSequence;
			}
			initialized = true;
			sequence++;
			if (sequence == 0)
			{
				sequence = 1u;
			}
			pending.Add(new Action
			{
				Sequence = sequence,
				Slot = slot,
				Tool = tool,
				Amount = Math.Max(0, amount),
				Capacity = Math.Max(0, capacity),
				Unload = unload
			});
			return sequence;
		}

		public uint BeginControl(HayPlayerToolState authoritative, int slot, HayTool tool, bool active, bool unloading)
		{
			uint num = Begin(authoritative, slot, tool, 0, int.MaxValue, unload: false);
			if (num == 0)
			{
				return 0u;
			}
			Action value = pending[pending.Count - 1];
			value.Control = true;
			value.Active = active;
			value.Unloading = unloading;
			pending[pending.Count - 1] = value;
			return num;
		}

		public void Reconcile(uint acknowledged)
		{
			for (int num = pending.Count - 1; num >= 0; num--)
			{
				if ((int)(acknowledged - pending[num].Sequence) >= 0)
				{
					pending.RemoveAt(num);
				}
			}
		}

		public HayPlayerToolState Project(HayPlayerToolState authoritative)
		{
			Reconcile(authoritative.CargoSequence);
			foreach (Action item in pending)
			{
				if (authoritative.GetSlot(item.Slot) != item.Tool)
				{
					continue;
				}
				if (item.Control)
				{
					if (authoritative.SelectedSlot == item.Slot)
					{
						authoritative.SetSlotActive(item.Slot, item.Active);
						authoritative.SetSlotUnloading(item.Slot, item.Unloading);
					}
				}
				else
				{
					int count = ((!item.Unload) ? Math.Min(item.Capacity, authoritative.GetStoredHay(item.Slot) + item.Amount) : 0);
					authoritative.SetStoredHay(item.Slot, count);
				}
			}
			return authoritative;
		}

		public void CancelPending()
		{
			pending.Clear();
		}

		public void Reset()
		{
			pending.Clear();
			sequence = 0u;
			initialized = false;
		}
	}
}
