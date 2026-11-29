using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class SnakePursuitRules
	{
		public static float ResolveApproachSpeed(float speed, float distance, float stoppingDistance, float deltaTime)
		{
			if (deltaTime <= 0f)
			{
				return 0f;
			}
			return Mathf.Min(Mathf.Max(0f, speed), Mathf.Max(0f, distance - stoppingDistance) / deltaTime);
		}

		public static Quaternion ResolveTurnRotation(Quaternion currentRotation, Vector3 desiredHeading, float maximumDegreesDelta)
		{
			desiredHeading.y = 0f;
			if (desiredHeading.sqrMagnitude < 0.0001f)
			{
				return currentRotation;
			}
			Quaternion to = Quaternion.LookRotation(desiredHeading.normalized, Vector3.up);
			return Quaternion.RotateTowards(currentRotation, to, Mathf.Max(0f, maximumDegreesDelta));
		}

		public static Vector3 ResolveHorizontalForward(Quaternion rotation)
		{
			Vector3 vector = rotation * Vector3.forward;
			vector.y = 0f;
			if (!(vector.sqrMagnitude > 0.0001f))
			{
				return Vector3.forward;
			}
			return vector.normalized;
		}

		public static float ResolveForwardSpeedScale(Vector3 facing, Vector3 desiredHeading)
		{
			facing.y = 0f;
			desiredHeading.y = 0f;
			if (facing.sqrMagnitude < 0.0001f || desiredHeading.sqrMagnitude < 0.0001f)
			{
				return 0f;
			}
			float num = Vector3.Dot(facing.normalized, desiredHeading.normalized);
			if (num < -0.05f)
			{
				return 0f;
			}
			return Mathf.Lerp(0.34f, 1f, Mathf.Clamp01(num));
		}

		public static bool ShouldSwitchTarget(float currentDistance, float candidateDistance, float requiredAdvantage, bool targetLockActive)
		{
			if (targetLockActive)
			{
				return false;
			}
			return Mathf.Max(0f, candidateDistance) + Mathf.Max(0f, requiredAdvantage) < Mathf.Max(0f, currentDistance);
		}

		public static Vector3 ResolveCommittedDetour(Vector3 desiredHeading, float side, float detourDegrees)
		{
			desiredHeading.y = 0f;
			if (desiredHeading.sqrMagnitude < 0.0001f)
			{
				return Vector3.forward;
			}
			float num = ((side < 0f) ? (-1f) : 1f);
			float y = Mathf.Clamp(detourDegrees, 15f, 85f) * num;
			return (Quaternion.Euler(0f, y, 0f) * desiredHeading.normalized).normalized;
		}

		public static Vector3 RetainRouteHeading(Vector3 previousHeading, Vector3 candidateHeading, float maximumDegreesDelta)
		{
			previousHeading.y = 0f;
			candidateHeading.y = 0f;
			if (candidateHeading.sqrMagnitude < 0.0001f)
			{
				return Vector3.zero;
			}
			candidateHeading.Normalize();
			if (previousHeading.sqrMagnitude < 0.0001f)
			{
				return candidateHeading;
			}
			return Vector3.RotateTowards(previousHeading.normalized, candidateHeading, MathF.PI / 180f * Mathf.Max(0f, maximumDegreesDelta), 0f).normalized;
		}

		public static bool IsInsideForwardBiteArc(Vector3 snakePosition, Vector3 snakeForward, Vector3 targetPosition, float range, float minimumForwardDot)
		{
			Vector3 vector = targetPosition - snakePosition;
			vector.y = 0f;
			float num = Mathf.Max(0f, range) * Mathf.Max(0f, range);
			if (vector.sqrMagnitude > num)
			{
				return false;
			}
			if (vector.sqrMagnitude < 0.0001f)
			{
				return true;
			}
			snakeForward.y = 0f;
			if (snakeForward.sqrMagnitude < 0.0001f)
			{
				return false;
			}
			return Vector3.Dot(snakeForward.normalized, vector.normalized) >= Mathf.Clamp(minimumForwardDot, 0f, 1f);
		}

		public static Vector3 ResolveBiteOrigin(Vector3 snakePosition, Vector3 snakeForward, float forwardOffset)
		{
			snakeForward.y = 0f;
			if (snakeForward.sqrMagnitude < 0.0001f)
			{
				return snakePosition;
			}
			return snakePosition + snakeForward.normalized * Mathf.Max(0f, forwardOffset);
		}
	}
}
