using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DefaultExecutionOrder(1400)]
	internal sealed class MagnetAttachmentFollower : MonoBehaviour
	{
		internal HaystackDirector Director;

		private Rigidbody body;

		private NetworkObject actor;

		private HandheldItem item;

		private void Awake()
		{
			body = GetComponent<Rigidbody>();
			actor = GetComponent<NetworkObject>();
			item = GetComponent<HandheldItem>();
		}

		private void LateUpdate()
		{
			Follow();
		}

		private void FixedUpdate()
		{
			if (actor != null && actor.IsSpawned && actor.IsOwnedByServer)
			{
				Follow();
			}
		}

		private void Follow()
		{
			if (Director == null || actor == null || !actor.IsSpawned || (item != null && item.IsHeld) || !Director.TryMagnetAttachmentPose(actor.NetworkObjectId, out var pose))
			{
				return;
			}
			base.transform.SetPositionAndRotation(pose.position, pose.rotation);
			if (body != null)
			{
				body.position = pose.position;
				body.rotation = pose.rotation;
				if (!body.isKinematic)
				{
					body.linearVelocity = Vector3.zero;
					body.angularVelocity = Vector3.zero;
				}
			}
		}
	}
}
