namespace NeedleInAHaystack.Gameplay
{
	public sealed class OwnerInventoryReleasePrediction
	{
		private int slot = -1;

		private HayTool tool = HayTool.None;

		private float startedAt;

		private bool singleBlueprint;

		private int initialCount;

		public bool Pending => slot >= 0;

		public bool Begin(HayPlayerToolState authority, float now)
		{
			return BeginInternal(authority, now, consumeBlueprint: false);
		}

		public bool BeginPlacement(HayPlayerToolState authority, float now)
		{
			return BeginInternal(authority, now, consumeBlueprint: true);
		}

		private bool BeginInternal(HayPlayerToolState authority, float now, bool consumeBlueprint)
		{
			int num = ((authority.SelectedSlot < 7) ? authority.SelectedSlot : (-1));
			HayTool hayTool = ((num >= 0) ? authority.GetSlot(num) : HayTool.None);
			if (num < 0 || hayTool == HayTool.None || hayTool == HayTool.Hands)
			{
				return false;
			}
			singleBlueprint = consumeBlueprint;
			initialCount = authority.GetBlueprintCount(num);
			slot = num;
			tool = hayTool;
			startedAt = now;
			return true;
		}

		public HayPlayerToolState Project(HayPlayerToolState authority, float now)
		{
			if (!Pending)
			{
				return authority;
			}
			if (authority.GetSlot(slot) != tool || (singleBlueprint && authority.GetBlueprintCount(slot) != initialCount) || now - startedAt > 5f)
			{
				Clear();
				return authority;
			}
			if (singleBlueprint)
			{
				authority.ConsumeBlueprint(slot);
			}
			else
			{
				authority.SetSlot(slot, HayTool.None);
			}
			if (authority.SelectedSlot == slot && authority.GetSlot(slot) == HayTool.None)
			{
				authority.SelectedSlot = byte.MaxValue;
			}
			return authority;
		}

		public void Clear()
		{
			slot = -1;
			tool = HayTool.None;
			startedAt = 0f;
		}
	}
}
