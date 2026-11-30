using UnityEngine;

namespace NeedleInAHaystack
{
	public static class IndoorStageObjectiveInteraction
	{
		public static bool TryHandleAimedObjectiveOwner(PhysicsPlayerController player, TwoHandGrabController hands)
		{
			if (player == null || hands == null || !player.IsOwner || !hands.IsOwner || player.gameObject != hands.gameObject || !player.AcceptGameplayInput)
			{
				return false;
			}
			MonoBehaviour[] array = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i] is IIndoorStageInteractable indoorStageInteractable && indoorStageInteractable.TryHandleInteractOwner(player, hands))
				{
					return true;
				}
			}
			return false;
		}
	}
}
