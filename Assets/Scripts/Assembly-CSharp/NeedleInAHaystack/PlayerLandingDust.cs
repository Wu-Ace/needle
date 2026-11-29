using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(PhysicsPlayerController))]
	public sealed class PlayerLandingDust : MonoBehaviour
	{
		[Header("References")]
		[SerializeField]
		private PhysicsPlayerController player;

		[Header("Response")]
		[Tooltip("Landings slower than this raise no dust; small hops stay clean.")]
		[SerializeField]
		[Min(0f)]
		private float minimumFallSpeed = 2.6f;

		private Vector3 previousPosition;

		private float estimatedVerticalSpeed;

		private float fallSpeed;

		private bool wasGrounded;

		private bool primed;

		private ProceduralCrewLocomotion locomotion;

		private CapsuleCollider playerCapsule;

		private void Reset()
		{
			player = GetComponent<PhysicsPlayerController>();
		}

		private void Awake()
		{
			if (player == null)
			{
				player = GetComponent<PhysicsPlayerController>();
			}
			locomotion = GetComponent<ProceduralCrewLocomotion>();
			playerCapsule = GetComponent<CapsuleCollider>();
		}

		private void Update()
		{
			if (player == null)
			{
				return;
			}
			if (locomotion != null && locomotion.isActiveAndEnabled)
			{
				primed = false;
				return;
			}
			Vector3 position = player.transform.position;
			float deltaTime = Time.deltaTime;
			if (!primed || (position - previousPosition).sqrMagnitude > 9f)
			{
				primed = true;
				previousPosition = position;
				estimatedVerticalSpeed = 0f;
				fallSpeed = 0f;
				wasGrounded = player.IsGrounded;
				return;
			}
			if (deltaTime > 0.0001f)
			{
				float b = (position.y - previousPosition.y) / deltaTime;
				estimatedVerticalSpeed = Mathf.Lerp(estimatedVerticalSpeed, b, 0.5f);
			}
			previousPosition = position;
			bool isGrounded = player.IsGrounded;
			if (!isGrounded)
			{
				float num = ((player.IsOwner && player.Body != null && !player.Body.isKinematic) ? player.Body.linearVelocity.y : estimatedVerticalSpeed);
				fallSpeed = Mathf.Max(fallSpeed, 0f - num);
			}
			else if (!wasGrounded)
			{
				if (fallSpeed >= minimumFallSpeed)
				{
					FootstepDust.Emit((playerCapsule != null && playerCapsule.enabled) ? new Vector3(playerCapsule.bounds.center.x, playerCapsule.bounds.min.y + 0.025f, playerCapsule.bounds.center.z) : (position + Vector3.up * 0.025f), Vector3.up, FootstepDust.ClassifySurface(player.GroundedOn), player.IsCrouched, landing: true);
				}
				fallSpeed = 0f;
			}
			wasGrounded = isGrounded;
		}
	}
}
