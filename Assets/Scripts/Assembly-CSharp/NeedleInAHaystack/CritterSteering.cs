using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class CritterSteering
	{
		private struct ObstacleProbe
		{
			public bool Blocked;

			public float Clearance;

			public Vector3 AvoidanceNormal;

			public Vector3 ObstacleVelocity;
		}

		private const int MaximumProbeHits = 32;

		private const int MaximumOverlaps = 24;

		private const float DynamicObstacleLookAheadSeconds = 0.18f;

		private static readonly float[] ProbeAnglesDegrees = new float[8] { -32f, 32f, -58f, 58f, -88f, 88f, -132f, 132f };

		private static readonly RaycastHit[] ProbeHits = new RaycastHit[32];

		private static readonly Collider[] Overlaps = new Collider[24];

		public static Vector3 SteerAroundObstacles(Rigidbody body, Vector3 desiredDirection, float probeDistance, float probeRadius)
		{
			return SteerAroundObstacles(body, desiredDirection, probeDistance, probeRadius, 0f, skipConservativeNonConvexOverlaps: false);
		}

		public static Vector3 SteerAroundObstacles(Rigidbody body, Vector3 desiredDirection, float probeDistance, float probeRadius, float committedSide)
		{
			return SteerAroundObstacles(body, desiredDirection, probeDistance, probeRadius, committedSide, skipConservativeNonConvexOverlaps: false);
		}

		public static Vector3 SteerAroundObstacles(Rigidbody body, Vector3 desiredDirection, float probeDistance, float probeRadius, float committedSide, bool skipConservativeNonConvexOverlaps)
		{
			return SteerAroundObstacles(body, desiredDirection, probeDistance, probeRadius, committedSide, skipConservativeNonConvexOverlaps, 180f);
		}

		public static Vector3 SteerAroundObstacles(Rigidbody body, Vector3 desiredDirection, float probeDistance, float probeRadius, float committedSide, bool skipConservativeNonConvexOverlaps, float maximumDeflectionDegrees)
		{
			desiredDirection.y = 0f;
			if (body == null || desiredDirection.sqrMagnitude < 0.0001f)
			{
				return desiredDirection;
			}
			desiredDirection.Normalize();
			maximumDeflectionDegrees = Mathf.Clamp(maximumDeflectionDegrees, 0f, 180f);
			probeDistance = Mathf.Max(probeDistance, probeRadius * 2f);
			probeRadius = Mathf.Max(0.025f, probeRadius);
			Vector3 origin = body.worldCenterOfMass + Vector3.up * Mathf.Max(0.04f, probeRadius);
			ObstacleProbe obstacleProbe = Probe(body, origin, desiredDirection, probeDistance, probeRadius, skipConservativeNonConvexOverlaps);
			if (!obstacleProbe.Blocked)
			{
				return desiredDirection;
			}
			Vector3 rhs = Vector3.Cross(Vector3.up, desiredDirection);
			float f = Vector3.Dot(obstacleProbe.ObstacleVelocity, rhs);
			float num;
			if (!Mathf.Approximately(committedSide, 0f))
			{
				num = Mathf.Sign(committedSide);
			}
			else if (Mathf.Abs(f) > 0.08f)
			{
				num = 0f - Mathf.Sign(f);
			}
			else
			{
				float f2 = Vector3.Dot(obstacleProbe.AvoidanceNormal, rhs);
				num = ((Mathf.Abs(f2) > 0.05f) ? Mathf.Sign(f2) : (((body.GetInstanceID() & 1) == 0) ? (-1f) : 1f));
			}
			Vector3 vector = Vector3.zero;
			float num2 = float.NegativeInfinity;
			float num3 = 0f;
			bool flag = false;
			for (int i = 0; i < ProbeAnglesDegrees.Length; i++)
			{
				float num4 = ProbeAnglesDegrees[i];
				if (Mathf.Abs(num4) > maximumDeflectionDegrees)
				{
					continue;
				}
				Vector3 vector2 = Quaternion.Euler(0f, num4, 0f) * desiredDirection;
				ObstacleProbe obstacleProbe2 = Probe(body, origin, vector2, probeDistance, probeRadius, skipConservativeNonConvexOverlaps);
				bool flag2 = !obstacleProbe2.Blocked;
				if (!flag || flag2)
				{
					if (flag2 && !flag)
					{
						flag = true;
						num2 = float.NegativeInfinity;
					}
					float num5 = Mathf.Clamp01(obstacleProbe2.Clearance / probeDistance);
					float num6 = Vector3.Dot(vector2, desiredDirection);
					float num7 = ((Mathf.Sign(num4) == num) ? 0.12f : 0f);
					float num8 = num6 * 1.25f + num5 * 2f + num7;
					if (!(num8 <= num2))
					{
						num2 = num8;
						num3 = obstacleProbe2.Clearance;
						vector = vector2;
					}
				}
			}
			if (vector.sqrMagnitude > 0.0001f && (flag || num3 > probeRadius * 0.25f))
			{
				return vector.normalized;
			}
			if (maximumDeflectionDegrees < 120f)
			{
				return Vector3.zero;
			}
			return Quaternion.Euler(0f, num * 142f, 0f) * desiredDirection;
		}

		private static ObstacleProbe Probe(Rigidbody self, Vector3 origin, Vector3 direction, float distance, float radius, bool skipConservativeNonConvexOverlaps)
		{
			ObstacleProbe result = new ObstacleProbe
			{
				Clearance = distance,
				AvoidanceNormal = -direction
			};
			int num = Physics.OverlapSphereNonAlloc(origin, radius * 1.06f, Overlaps, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num; i++)
			{
				Collider collider = Overlaps[i];
				if (collider == null || collider is TerrainCollider || (skipConservativeNonConvexOverlaps && collider is MeshCollider { convex: false }))
				{
					continue;
				}
				Vector3 vector = ClosestPointWithoutPhysicsErrors(collider, origin);
				Vector3 vector2 = origin - vector;
				if (!IsObstacle(collider, vector2, self))
				{
					continue;
				}
				Vector3 vector3 = Planar(vector2);
				if (!(vector3.sqrMagnitude > 0.0001f) || !(Vector3.Dot(direction, vector3.normalized) > 0.15f))
				{
					result.Blocked = true;
					result.Clearance = 0f;
					if (vector3.sqrMagnitude > 0.0001f)
					{
						result.AvoidanceNormal = vector3.normalized;
					}
					Rigidbody attachedRigidbody = collider.attachedRigidbody;
					if (attachedRigidbody != null)
					{
						result.ObstacleVelocity = Planar(attachedRigidbody.linearVelocity);
					}
					return result;
				}
			}
			int num2 = Physics.SphereCastNonAlloc(origin, radius, direction, ProbeHits, distance, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
			for (int j = 0; j < num2; j++)
			{
				RaycastHit raycastHit = ProbeHits[j];
				if (!IsObstacle(raycastHit.collider, raycastHit.normal, self))
				{
					continue;
				}
				Rigidbody attachedRigidbody2 = raycastHit.collider.attachedRigidbody;
				Vector3 vector4 = ((attachedRigidbody2 != null) ? Planar(attachedRigidbody2.linearVelocity) : Vector3.zero);
				Vector3 lhs = vector4 - Planar(self.linearVelocity);
				float num3 = Mathf.Max(0f, 0f - Vector3.Dot(lhs, direction));
				float num4 = Mathf.Max(0f, raycastHit.distance - num3 * 0.18f);
				if (!result.Blocked || !(num4 >= result.Clearance))
				{
					result.Blocked = true;
					result.Clearance = num4;
					result.AvoidanceNormal = Planar(raycastHit.normal);
					if (result.AvoidanceNormal.sqrMagnitude < 0.0001f)
					{
						result.AvoidanceNormal = -direction;
					}
					else
					{
						result.AvoidanceNormal.Normalize();
					}
					result.ObstacleVelocity = vector4;
				}
			}
			return result;
		}

		private static Vector3 ClosestPointWithoutPhysicsErrors(Collider collider, Vector3 worldPoint)
		{
			if (collider is BoxCollider || collider is SphereCollider || collider is CapsuleCollider || collider is MeshCollider { convex: not false })
			{
				return collider.ClosestPoint(worldPoint);
			}
			return collider.bounds.ClosestPoint(worldPoint);
		}

		private static bool IsObstacle(Collider collider, Vector3 hitNormal, Rigidbody self)
		{
			if (collider == null || collider.isTrigger)
			{
				return false;
			}
			Rigidbody attachedRigidbody = collider.attachedRigidbody;
			if (attachedRigidbody == self || collider.transform.IsChildOf(self.transform))
			{
				return false;
			}
			if (collider.GetComponentInParent<PhysicsPlayerController>() != null)
			{
				return false;
			}
			if (attachedRigidbody != null && (attachedRigidbody.GetComponent<AntAgent>() != null || attachedRigidbody.GetComponent<CritterAgent>() != null || attachedRigidbody.GetComponent<ScorpionAgent>() != null || attachedRigidbody.GetComponent<SnakeAgent>() != null))
			{
				return false;
			}
			if (!(attachedRigidbody != null) && !(hitNormal == Vector3.zero))
			{
				return hitNormal.y <= 0.55f;
			}
			return true;
		}

		private static Vector3 Planar(Vector3 value)
		{
			value.y = 0f;
			return value;
		}
	}
}
