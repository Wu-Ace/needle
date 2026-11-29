namespace NeedleInAHaystack
{
	public enum VanDeparturePhase : byte
	{
		ParkedLocked = 0,
		ReadyToDepart = 1,
		ClosingDoors = 2,
		LoadingNextJob = 3,
		ArrivedClosed = 4,
		OpeningDoors = 5,
		ParkedClosed = 6
	}
}
