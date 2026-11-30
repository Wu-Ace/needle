using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class ThrownImpactKnockback
	{
		internal const float MinimumImpactSpeed = 2.65f;

		internal static bool TryApply(Collision collision, Rigidbody source, float multiplier)
		{
			if (collision == null || source == null)
			{
				return false;
			}
			float num = Mathf.Max(source.linearVelocity.magnitude, collision.relativeVelocity.magnitude);
			if (num < 2.65f)
			{
				return false;
			}
			Vector3 vector = Vector3.ProjectOnPlane((source.linearVelocity.sqrMagnitude > 0.04f) ? source.linearVelocity.normalized : ((collision.relativeVelocity.sqrMagnitude > 0.04f) ? collision.relativeVelocity.normalized : source.transform.forward), Vector3.up);
			if (vector.sqrMagnitude < 0.01f)
			{
				vector = source.transform.forward;
			}
			vector.Normalize();
			float t = Mathf.InverseLerp(2.65f, 16f, num);
			float num2 = Mathf.Clamp(Mathf.Lerp(1.15f, 5.4f, t) * Mathf.Max(0.1f, multiplier), 0f, 7.5f);
			Vector3 vector2 = vector * num2 + Vector3.up * Mathf.Lerp(0.12f, 0.72f, t);
			Vector3 vector3 = ((collision.contactCount > 0) ? collision.GetContact(0).point : ((collision.collider != null) ? collision.collider.bounds.center : source.worldCenterOfMass));
			PhysicsPlayerController physicsPlayerController = ((collision.collider != null) ? collision.collider.GetComponentInParent<PhysicsPlayerController>() : null);
			if (physicsPlayerController != null)
			{
				physicsPlayerController.ServerCommandImpulse(vector2);
				return true;
			}
			IThrownImpactReceiver thrownImpactReceiver = ((collision.collider != null) ? collision.collider.GetComponentInParent<IThrownImpactReceiver>() : null);
			if (thrownImpactReceiver != null)
			{
				thrownImpactReceiver.ApplyThrownImpactServer(vector2, vector3);
				return true;
			}
			Rigidbody rigidbody = collision.rigidbody;
			if (rigidbody == null || rigidbody == source || rigidbody.isKinematic)
			{
				return false;
			}
			float num3 = Mathf.Clamp(source.mass / Mathf.Max(0.1f, rigidbody.mass), 0.35f, 1.65f);
			rigidbody.AddForceAtPosition(vector2 * num3, vector3, ForceMode.VelocityChange);
			return true;
		}
	}
}
