using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class PlayerFeedbackBox : MonoBehaviour
	{
		private static readonly RaycastHit[] Hits = new RaycastHit[32];

		private void Awake()
		{
			GameUiTypography.Apply(base.transform);
		}

		public static bool TryGetAimed(PhysicsPlayerController player, out PlayerFeedbackBox box)
		{
			box = null;
			if (player == null || !player.IsOwner || !player.AcceptGameplayInput || player.ViewCamera == null)
			{
				return false;
			}
			Transform transform = player.ViewCamera.transform;
			int num = Physics.RaycastNonAlloc(transform.position, transform.forward, Hits, 3.5f, -1, QueryTriggerInteraction.Ignore);
			if (num == Hits.Length)
			{
				return false;
			}
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = Hits[i];
				if (!(raycastHit.collider == null) && !raycastHit.collider.transform.IsChildOf(player.transform) && !(raycastHit.distance >= num2))
				{
					num2 = raycastHit.distance;
					box = raycastHit.collider.GetComponentInParent<PlayerFeedbackBox>();
				}
			}
			if (box != null)
			{
				return box.isActiveAndEnabled;
			}
			return false;
		}

		public static bool TryInteract(PhysicsPlayerController player)
		{
			if (!TryGetAimed(player, out var box))
			{
				return false;
			}
			PlayerFeedbackForm playerFeedbackForm = box.GetComponent<PlayerFeedbackForm>();
			if (playerFeedbackForm == null)
			{
				playerFeedbackForm = box.gameObject.AddComponent<PlayerFeedbackForm>();
			}
			playerFeedbackForm.Open(player);
			return true;
		}
	}
}
