namespace NeedleInAHaystack
{
	public enum RoyaleEventKind : byte
	{
		MatchStarting = 1,
		MatchStarted = 2,
		NeedleUncovered = 3,
		NeedleTaken = 4,
		Knockout = 5,
		SupplyPlane = 6,
		SupplyCrate = 7,
		NeedleDropped = 8,
		Respawned = 9
	}
}
