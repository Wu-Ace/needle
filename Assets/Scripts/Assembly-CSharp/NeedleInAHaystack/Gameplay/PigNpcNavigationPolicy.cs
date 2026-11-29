using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class PigNpcNavigationPolicy
	{
		internal const float FleeEnterRadiusMultiplier = 1.25f;

		internal const float FleeExitRadiusMultiplier = 1.55f;

		private const float MinimumFleeEnterRadius = 18f;

		private const float MinimumFleeSafetyBand = 10f;

		private const float BacktrackDiversionDegrees = 72f;

		internal const float PigStepHeight = 0.3f;

		internal static bool IsTerrainRouteNavigable(Vector3 start, Vector3 midpoint, Vector3 end, Vector3 midpointNormal, Vector3 endNormal, float minimumNormalY)
		{
			float minimumNormalY2 = Mathf.Clamp(minimumNormalY, 0.1f, 0.999f);
			bool flag = Mathf.Abs(midpoint.y - start.y) <= 0.3f;
			bool flag2 = Mathf.Abs(end.y - midpoint.y) <= 0.3f;
			if ((!IsSupportNormalNavigable(midpointNormal, minimumNormalY2) && !flag) || !IsSupportNormalNavigable(endNormal, minimumNormalY2))
			{
				return false;
			}
			if (flag || IsHeightChangeNavigable(start, midpoint, minimumNormalY2))
			{
				if (!flag2)
				{
					return IsHeightChangeNavigable(midpoint, end, minimumNormalY2);
				}
				return true;
			}
			return false;
		}

		internal static bool IsSupportNormalNavigable(Vector3 supportNormal, float minimumNormalY)
		{
			if (!float.IsFinite(supportNormal.x) || !float.IsFinite(supportNormal.y) || !float.IsFinite(supportNormal.z) || supportNormal.sqrMagnitude < 0.001f)
			{
				return false;
			}
			return supportNormal.normalized.y >= Mathf.Clamp(minimumNormalY, 0.1f, 0.999f);
		}

		internal static Vector3 ResolveAlternateHeading(Vector3 requestedHeading, int attemptIndex, float angleStepDegrees, float preferredSign)
		{
			Vector3 vector = Vector3.ProjectOnPlane(requestedHeading, Vector3.up);
			if (vector.sqrMagnitude < 0.001f)
			{
				return Vector3.zero;
			}
			vector.Normalize();
			if (attemptIndex <= 0)
			{
				return vector;
			}
			int num = (attemptIndex + 1) / 2;
			float num2 = ((preferredSign < 0f) ? (-1f) : 1f);
			if ((attemptIndex & 1) == 0)
			{
				num2 *= -1f;
			}
			float y = Mathf.Clamp(angleStepDegrees, 5f, 90f) * (float)num * num2;
			return (Quaternion.Euler(0f, y, 0f) * vector).normalized;
		}

		internal static bool IsOverlapEgressHeading(Vector3 heading, Vector3 outwardNormal, float maximumInwardDot)
		{
			Vector3 vector = Vector3.ProjectOnPlane(heading, Vector3.up);
			if (vector.sqrMagnitude < 0.001f || outwardNormal.sqrMagnitude < 0.001f)
			{
				return false;
			}
			Vector3 vector2 = Vector3.ProjectOnPlane(outwardNormal, Vector3.up);
			if (vector2.sqrMagnitude < 0.001f)
			{
				return true;
			}
			return Vector3.Dot(vector.normalized, vector2.normalized) >= 0f - Mathf.Clamp(maximumInwardDot, 0f, 0.35f);
		}

		internal static Vector3 ResolveSurfaceSlideHeading(Vector3 requestedHeading, Vector3 outwardNormal, float preferredSign, float outwardBias)
		{
			Vector3 vector = Vector3.ProjectOnPlane(requestedHeading, Vector3.up);
			if (vector.sqrMagnitude < 0.001f)
			{
				vector = Vector3.forward;
			}
			vector.Normalize();
			Vector3 vector2 = Vector3.ProjectOnPlane(outwardNormal, Vector3.up);
			if (vector2.sqrMagnitude < 0.001f)
			{
				return vector;
			}
			vector2.Normalize();
			if (Vector3.Dot(vector, vector2) > 0.15f)
			{
				return vector;
			}
			Vector3 vector3 = Vector3.ProjectOnPlane(vector, vector2);
			if (vector3.sqrMagnitude < 0.04f)
			{
				vector3 = Vector3.Cross(Vector3.up, vector2) * ((preferredSign < 0f) ? (-1f) : 1f);
			}
			vector3.Normalize();
			return (vector3 + vector2 * Mathf.Clamp(outwardBias, 0.05f, 0.45f)).normalized;
		}

		internal static Vector3 ResolveStallRedirectHeading(Vector3 requestedHeading, int redirectSequence, float preferredSign)
		{
			Vector3 vector = Vector3.ProjectOnPlane(requestedHeading, Vector3.up);
			if (vector.sqrMagnitude < 0.001f)
			{
				vector = Vector3.forward;
			}
			vector.Normalize();
			float y = (Mathf.Abs(redirectSequence) & 3) switch
			{
				0 => 100f, 
				1 => 138f, 
				2 => -112f, 
				_ => -152f, 
			} * ((preferredSign < 0f) ? (-1f) : 1f);
			return (Quaternion.Euler(0f, y, 0f) * vector).normalized;
		}

		internal static bool ShouldFleeTornado(float planarDistance, float influenceRadius, bool alreadyFleeing)
		{
			if (!float.IsFinite(planarDistance) || !float.IsFinite(influenceRadius) || influenceRadius <= 0f)
			{
				return false;
			}
			float num = Mathf.Max(18f, influenceRadius * 1.25f);
			float num2 = Mathf.Max(num + 10f, influenceRadius * 1.55f);
			return planarDistance <= (alreadyFleeing ? num2 : num);
		}

		internal static Vector3 ResolveFleeHeading(Vector3 pigPosition, Vector3 tornadoPosition, Vector3 fallbackHeading, float biasDegrees)
		{
			Vector3 vector = Vector3.ProjectOnPlane(pigPosition - tornadoPosition, Vector3.up);
			if (vector.sqrMagnitude < 0.001f)
			{
				vector = Vector3.ProjectOnPlane(fallbackHeading, Vector3.up);
			}
			if (vector.sqrMagnitude < 0.001f)
			{
				vector = Vector3.forward;
			}
			return (Quaternion.Euler(0f, biasDegrees, 0f) * vector.normalized).normalized;
		}

		internal static Vector3 ResolveNonBacktrackingHeading(Vector3 currentPosition, Vector3 requestedHeading, Vector3 previousHopStart, bool hasPreviousHopStart, float stepDistance, float diversionSign)
		{
			Vector3 vector = Vector3.ProjectOnPlane(requestedHeading, Vector3.up);
			if (vector.sqrMagnitude < 0.001f)
			{
				return Vector3.zero;
			}
			vector.Normalize();
			if (!hasPreviousHopStart)
			{
				return vector;
			}
			float num = Mathf.Max(0.1f, stepDistance);
			Vector3 vector2 = currentPosition + vector * num;
			float num2 = Mathf.Max(0.3f, num * 0.55f);
			if (Vector3.ProjectOnPlane(vector2 - previousHopStart, Vector3.up).sqrMagnitude > num2 * num2)
			{
				return vector;
			}
			float num3 = ((diversionSign < 0f) ? (-1f) : 1f);
			return (Quaternion.Euler(0f, 72f * num3, 0f) * vector).normalized;
		}

		internal static float ResolveSmoothTurn01(float elapsed, float hopDuration, float turnAngle, float turnDegreesPerSecond)
		{
			float num = Mathf.Max(0.08f, hopDuration);
			float num2 = Mathf.Max(0f, turnAngle) / Mathf.Max(30f, turnDegreesPerSecond);
			if (num2 > 0.001f)
			{
				num = Mathf.Min(num, Mathf.Max(0.08f, num2));
			}
			return PigHopMotion.Smooth01(Mathf.Clamp01(Mathf.Max(0f, elapsed) / num));
		}

		private static bool IsHeightChangeNavigable(Vector3 from, Vector3 to, float minimumNormalY)
		{
			float magnitude = Vector3.ProjectOnPlane(to - from, Vector3.up).magnitude;
			if (magnitude < 0.001f)
			{
				return false;
			}
			float num = Mathf.Sqrt(Mathf.Max(0f, 1f - minimumNormalY * minimumNormalY)) / minimumNormalY;
			return Mathf.Abs(to.y - from.y) <= magnitude * num;
		}
	}
}
