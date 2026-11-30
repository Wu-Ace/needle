using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(MeshCollider))]
	internal sealed class RainPuddleSlipTrigger : MonoBehaviour
	{
		public const float SlipSeconds = 3.25f;

		private MeshCollider trigger;

		private bool armed;

		private void Awake()
		{
			trigger = GetComponent<MeshCollider>();
			if (trigger != null)
			{
				trigger.enabled = false;
			}
		}

		public void Configure(MeshCollider configuredTrigger)
		{
			trigger = ((configuredTrigger != null) ? configuredTrigger : GetComponent<MeshCollider>());
			if (trigger != null)
			{
				trigger.isTrigger = true;
				trigger.enabled = armed;
			}
		}

		public void SetArmed(bool value)
		{
			armed = value;
			if (trigger == null)
			{
				trigger = GetComponent<MeshCollider>();
			}
			if (trigger != null)
			{
				trigger.enabled = value;
			}
		}

		private void OnTriggerEnter(Collider other)
		{
			TrySlip(other);
		}

		private void OnTriggerStay(Collider other)
		{
			TrySlip(other);
		}

		private void TrySlip(Collider other)
		{
			if (!armed || other == null)
			{
				return;
			}
			PhysicsPlayerController componentInParent = other.GetComponentInParent<PhysicsPlayerController>();
			if (componentInParent == null || !ContactMatchesMainBody(other, componentInParent.Body))
			{
				return;
			}
			PlayerVitals component = componentInParent.GetComponent<PlayerVitals>();
			if (!(component == null) && component.IsSpawned && component.IsServer && !component.IsDowned && componentInParent.IsGrounded)
			{
				Vector3 serverObservedVelocity = componentInParent.ServerObservedVelocity;
				serverObservedVelocity.y = 0f;
				if (!(serverObservedVelocity.sqrMagnitude < 0.16f))
				{
					Vector3 inheritedImpulse = serverObservedVelocity.normalized * 1.45f + Vector3.up * 0.3f;
					component.TrySlipServer(3.25f, inheritedImpulse);
				}
			}
		}

		internal static bool ContactMatchesMainBody(Collider candidate, Rigidbody expectedBody)
		{
			if (candidate != null && expectedBody != null)
			{
				return candidate.attachedRigidbody == expectedBody;
			}
			return false;
		}
	}
}
