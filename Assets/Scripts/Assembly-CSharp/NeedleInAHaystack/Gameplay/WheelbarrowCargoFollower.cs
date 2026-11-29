using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DefaultExecutionOrder(20000)]
	internal sealed class WheelbarrowCargoFollower : MonoBehaviour
	{
		internal HayPiecePickup Pickup;

		private void LateUpdate()
		{
			if (Pickup == null || !Pickup.FollowWheelbarrowCargoLocal())
			{
				base.enabled = false;
			}
		}
	}
}
