using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(NetworkTransform), typeof(GrabbableBody))]
	public sealed class NetworkPoseSnap : NetworkBehaviour
	{
		private NetworkTransform networkTransform;

		private GrabbableBody grabbable;

		private void Awake()
		{
			networkTransform = GetComponent<NetworkTransform>();
			grabbable = GetComponent<GrabbableBody>();
		}

		private void OnEnable()
		{
			if (grabbable == null)
			{
				grabbable = GetComponent<GrabbableBody>();
			}
			if (grabbable != null)
			{
				grabbable.ResetPerformed += SnapCurrentPose;
			}
		}

		private void OnDisable()
		{
			if (grabbable != null)
			{
				grabbable.ResetPerformed -= SnapCurrentPose;
			}
		}

		public void SnapCurrentPose()
		{
			if (base.IsSpawned && base.IsServer)
			{
				if (networkTransform == null)
				{
					networkTransform = GetComponent<NetworkTransform>();
				}
				networkTransform.Teleport(base.transform.position, base.transform.rotation, base.transform.localScale);
			}
		}

		public static void SnapIfPresent(GameObject target)
		{
			if (target != null && target.TryGetComponent<NetworkPoseSnap>(out var component))
			{
				component.SnapCurrentPose();
			}
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "NetworkPoseSnap";
		}
	}
}
