namespace NeedleInAHaystack.Gameplay
{
	public static class BalloonMovementPolicy
	{
		public const float HeldGravityScale = 0.3f;

		public static float GravityScale(HayTool tool)
		{
			if (tool != HayTool.Balloon || !FullGameToolPolicy.Allows(tool))
			{
				return 1f;
			}
			return 0.3f;
		}
	}
}
