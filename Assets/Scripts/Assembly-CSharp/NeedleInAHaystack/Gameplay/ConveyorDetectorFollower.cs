using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DefaultExecutionOrder(1450)]
	internal sealed class ConveyorDetectorFollower : MonoBehaviour
	{
		public HaystackDirector Director;

		private NetworkObject actor;

		private HandheldItem item;

		private void Awake()
		{
			actor = GetComponent<NetworkObject>();
			item = GetComponent<HandheldItem>();
		}

		private void LateUpdate()
		{
			if (!(actor == null) && actor.IsSpawned && !(Director == null) && Director.IsSpawned && (!(item != null) || !item.IsHeld) && Director.TryDetectorCatchPose(actor.NetworkObjectId, out var pose))
			{
				base.transform.SetPositionAndRotation(pose.position, pose.rotation);
			}
		}
	}
}
