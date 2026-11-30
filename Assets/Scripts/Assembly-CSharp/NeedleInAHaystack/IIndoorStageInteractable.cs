namespace NeedleInAHaystack
{
	public interface IIndoorStageInteractable
	{
		bool TryHandleInteractOwner(PhysicsPlayerController player, TwoHandGrabController hands);
	}
}
