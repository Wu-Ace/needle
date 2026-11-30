using UnityEngine;

namespace NeedleInAHaystack
{
	public static class CritterSurfaceLocomotion
	{
		private const float SurfaceProbeDistance = 0.55f;

		private const float WallProbeDistance = 0.3f;

		private const float StickSpeed = 1.4f;

		private const float UprightRecoveryDegreesPerSecond = 420f;

		public static void RecoverFreedBodyServer(Rigidbody body)
		{
			if (!(body == null))
			{
				if (body.isKinematic)
				{
					body.isKinematic = false;
				}
				if (body.IsSleeping())
				{
					body.WakeUp();
				}
				if (Vector3.Dot(body.transform.up, Vector3.up) < 0.96f)
				{
					Quaternion to = Quaternion.Euler(0f, body.rotation.eulerAngles.y, 0f);
					body.MoveRotation(Quaternion.RotateTowards(body.rotation, to, 420f * Time.fixedDeltaTime));
					Vector3 angularVelocity = body.angularVelocity;
					angularVelocity.x = 0f;
					angularVelocity.z = 0f;
					body.angularVelocity = angularVelocity;
				}
			}
		}

		public static void DriveAlongSurfaceServer(Rigidbody body, Vector3 heading, float speed)
		{
			if (body == null)
			{
				return;
			}
			if (TryProbeSupport(body, out var support))
			{
				body.useGravity = false;
				Vector3 vector = Vector3.ProjectOnPlane(heading, support.normal);
				float num = 1f - Mathf.Clamp01(support.normal.y);
				if (num > 0.4f && heading.sqrMagnitude > 0.0001f)
				{
					vector += Vector3.ProjectOnPlane(Vector3.up, support.normal) * num;
				}
				vector = ((vector.sqrMagnitude > 0.0001f) ? (vector.normalized * speed) : Vector3.zero);
				body.linearVelocity = vector - support.normal * 1.4f;
			}
			else
			{
				body.useGravity = true;
				Vector3 linearVelocity = body.linearVelocity;
				Vector3 vector2 = heading * speed;
				body.linearVelocity = new Vector3(vector2.x, linearVelocity.y, vector2.z);
			}
		}

		public static void DriveAlongGroundServer(Rigidbody body, Vector3 heading, float speed)
		{
			if (!(body == null))
			{
				if (TryProbeGroundSupport(body, out var support))
				{
					body.useGravity = false;
					Vector3 vector = Vector3.ProjectOnPlane(heading, support.normal);
					vector = ((vector.sqrMagnitude > 0.0001f) ? (vector.normalized * speed) : Vector3.zero);
					body.linearVelocity = vector - support.normal * 1.4f;
				}
				else
				{
					body.useGravity = true;
					Vector3 linearVelocity = body.linearVelocity;
					Vector3 vector2 = heading * speed;
					body.linearVelocity = new Vector3(vector2.x, linearVelocity.y, vector2.z);
				}
			}
		}

		public static void RestoreGravity(Rigidbody body)
		{
			if (body != null && !body.useGravity)
			{
				body.useGravity = true;
			}
		}

		public static bool IsFalling(Rigidbody body)
		{
			if (body != null && body.useGravity)
			{
				return Mathf.Abs(body.linearVelocity.y) > 2.5f;
			}
			return false;
		}

		private static bool TryProbeSupport(Rigidbody body, out RaycastHit support)
		{
			if (TryProbeGroundSupport(body, out support))
			{
				return true;
			}
			int layerMask = CrewRagdoll.ExcludeFrom(-1);
			if (Physics.Raycast(body.worldCenterOfMass + Vector3.up * 0.05f, body.transform.forward, out support, 0.3f, layerMask, QueryTriggerInteraction.Ignore) && IsForeign(support, body) && support.rigidbody == null && support.normal.y > -0.1f)
			{
				return true;
			}
			support = default;
			return false;
		}

		private static bool TryProbeGroundSupport(Rigidbody body, out RaycastHit support)
		{
			int layerMask = CrewRagdoll.ExcludeFrom(-1);
			if (Physics.Raycast(body.worldCenterOfMass + Vector3.up * 0.05f, Vector3.down, out support, 0.55f, layerMask, QueryTriggerInteraction.Ignore) && IsForeign(support, body) && support.rigidbody == null)
			{
				return true;
			}
			support = default;
			return false;
		}

		private static bool IsSnakeHaySupport(Rigidbody body, Collider support)
		{
			if (body.TryGetComponent<SnakeAgent>(out var component) && component.SourceDirector != null)
			{
				return component.SourceDirector.IsSnakeHaySupport(support);
			}
			return false;
		}

		private static bool IsForeign(RaycastHit hit, Rigidbody body)
		{
			if (hit.collider != null && hit.rigidbody != body)
			{
				return !hit.collider.transform.IsChildOf(body.transform);
			}
			return false;
		}
	}
}
