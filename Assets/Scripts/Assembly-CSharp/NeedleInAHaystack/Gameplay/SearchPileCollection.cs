namespace NeedleInAHaystack.Gameplay
{
	public static class SearchPileCollection
	{
		public static float VacuumCollectionRateMultiplier(SearchPileMode mode)
		{
			if (mode != SearchPileMode.NeedleInHay)
			{
				return 1f;
			}
			return 0.5f;
		}

		public static int Capacity(SearchPileMode mode, HayTool tool, int hayCapacity)
		{
			switch (mode)
			{
			case SearchPileMode.GooseInDucks:
				switch (tool)
				{
				case HayTool.Vacuum:
					return 80;
				case HayTool.Pitchfork:
					return 3;
				case HayTool.Shovel:
					return 5;
				case HayTool.Wheelbarrow:
					return 150;
				}
				break;
			case SearchPileMode.HayInNeedles:
				switch (tool)
				{
				case HayTool.Vacuum:
					return 3000;
				case HayTool.Pitchfork:
					return 500;
				case HayTool.Shovel:
					return 200;
				}
				break;
			case SearchPileMode.SugarInSalt:
				if (tool != HayTool.Vacuum)
				{
					break;
				}
				return 20000;
			}
			return hayCapacity;
		}

		public static GameplaySfxEvent HandlingSound(SearchPileMode mode, bool toolContact = false, bool bale = false, bool scoop = false)
		{
			return mode switch
			{
				SearchPileMode.GooseInDucks => GameplaySfxEvent.DuckHandling, 
				SearchPileMode.HayInNeedles => GameplaySfxEvent.SmallMetalItemDrop, 
				SearchPileMode.SugarInSalt => GameplaySfxEvent.ItemPickup, 
				_ => scoop ? GameplaySfxEvent.ToolHayScoop : (bale ? GameplaySfxEvent.HayBalePickup : GameplaySfxEvent.HayPickup), 
			};
		}
	}
}
