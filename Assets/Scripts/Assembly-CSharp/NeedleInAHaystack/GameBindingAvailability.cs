namespace NeedleInAHaystack
{
	public static class GameBindingAvailability
	{
		public static bool IsCurrent(GameBindingAction action)
		{
			if (action != GameBindingAction.RotateHeldObject && action != GameBindingAction.ReachIn && action != GameBindingAction.ReachOut)
			{
				return action != GameBindingAction.Reset;
			}
			return false;
		}
	}
}
