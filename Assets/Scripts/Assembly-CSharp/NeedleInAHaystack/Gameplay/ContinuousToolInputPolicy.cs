namespace NeedleInAHaystack.Gameplay
{
	public static class ContinuousToolInputPolicy
	{
		public static bool UsesHeldTrigger(HayTool tool)
		{
			if (tool != HayTool.MetalDetector && tool != HayTool.Magnet && tool != HayTool.Blower)
			{
				return tool == HayTool.Laser;
			}
			return true;
		}
	}
}
