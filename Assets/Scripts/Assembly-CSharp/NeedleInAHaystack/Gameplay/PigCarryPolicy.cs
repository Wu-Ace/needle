namespace NeedleInAHaystack.Gameplay
{
	internal static class PigCarryPolicy
	{
		internal static bool CanStowInHotbar => false;

		internal static bool CanPickupWithHeldItems(bool holderHasAnyHeldItem)
		{
			return !holderHasAnyHeldItem;
		}
	}
}
