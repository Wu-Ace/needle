namespace NeedleInAHaystack.Gameplay
{
	public static class MachineLimitPolicy
	{
		public const int PerType = 50;

		public const string LimitReached = "Limit reached";

		public static bool IsLimited(HayTool tool)
		{
			return AutomationBalance.IsHarvester(tool);
		}
	}
}
