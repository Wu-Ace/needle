namespace NeedleInAHaystack.Gameplay
{
	public sealed class HotbarSelectionPrediction
	{
		private uint sequence;

		private bool initialized;

		private byte selected;

		public bool Pending { get; private set; }

		public uint Select(HayPlayerToolState authoritative, int slot, bool releasingCarry)
		{
			HayPlayerToolState hayPlayerToolState = Project(authoritative);
			if (!initialized || (int)(authoritative.SelectionSequence - sequence) > 0)
			{
				sequence = authoritative.SelectionSequence;
			}
			initialized = true;
			sequence++;
			if (sequence == 0)
			{
				sequence = 1u;
			}
			selected = ((!releasingCarry && hayPlayerToolState.SelectedSlot == slot) ? byte.MaxValue : ((byte)slot));
			Pending = true;
			return sequence;
		}

		public HayPlayerToolState Project(HayPlayerToolState authoritative)
		{
			if (!Pending)
			{
				return authoritative;
			}
			if ((int)(authoritative.SelectionSequence - sequence) >= 0)
			{
				Pending = false;
				return authoritative;
			}
			authoritative.SelectedSlot = selected;
			authoritative.ActiveSlotMask = 0;
			authoritative.UnloadingSlotMask = 0;
			return authoritative;
		}

		public void Reset()
		{
			Pending = false;
		}

		public void ResetSession()
		{
			Pending = false;
			initialized = false;
			sequence = 0u;
		}
	}
}
