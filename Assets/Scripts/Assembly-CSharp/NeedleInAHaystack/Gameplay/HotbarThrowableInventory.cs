namespace NeedleInAHaystack.Gameplay
{
	public static class HotbarThrowableInventory
	{
		public static bool IsThrowableTool(HayTool tool)
		{
			if (tool != HayTool.Balloon)
			{
				if (!BuriedFindInventory.IsFindTool(tool))
				{
					return tool == HayTool.Pig;
				}
				return true;
			}
			return false;
		}
	}
}
