using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class HorseTramplePolicy
	{
		internal const float MinimumSpeed = 6f;

		internal const float PlayerCooldownSeconds = 8f;

		internal const float MinimumReach = 0.3f;

		internal const float ReachSeconds = 0.05f;

		internal const float BackClearance = 0.25f;

		internal const float SpeedSmoothingSeconds = 0.12f;

		internal const float TeleportDistance = 3f;

		internal const float LaunchAlongMinimum = 4.5f;

		internal const float LaunchAlongMaximum = 7f;

		internal const float LaunchUpMinimum = 1.4f;

		internal const float LaunchUpMaximum = 2.2f;

		internal const float LaunchAside = 0.35f;

		internal const float MaximumLaunchSpeed = 10f;

		internal const float NoticeSeconds = 6f;

		internal static bool IsFastEnough(float forwardSpeed)
		{
			if (float.IsFinite(forwardSpeed))
			{
				return forwardSpeed >= 6f;
			}
			return false;
		}

		internal static bool IsCoolingDown(float now, float lastTrampledAt)
		{
			if (float.IsFinite(lastTrampledAt))
			{
				return now - lastTrampledAt < 8f;
			}
			return false;
		}

		internal static bool MayTrample(float forwardSpeed, bool isRider, bool isDown, bool isUnavailable, float now, float lastTrampledAt)
		{
			if (IsFastEnough(forwardSpeed) && !isRider && !isDown && !isUnavailable)
			{
				return !IsCoolingDown(now, lastTrampledAt);
			}
			return false;
		}

		internal static float ResolveReach(float speed)
		{
			return 0.3f + Mathf.Max(0f, float.IsFinite(speed) ? speed : 0f) * 0.05f;
		}

		internal static bool IsInPath(Vector3 axis, float radius, float bottom, float top, Vector3 boxCenter, Vector3 boxHalfExtents, float front, float reach)
		{
			if (!float.IsFinite(axis.x) || !float.IsFinite(axis.z) || !float.IsFinite(radius) || !float.IsFinite(bottom) || !float.IsFinite(top) || radius < 0f)
			{
				return false;
			}
			front = Mathf.Max(boxCenter.z + boxHalfExtents.z, float.IsFinite(front) ? front : float.NegativeInfinity);
			float num = front + Mathf.Max(0f, float.IsFinite(reach) ? reach : 0f);
			float num2 = Mathf.Max(0f, Mathf.Abs(axis.x - boxCenter.x) - boxHalfExtents.x);
			float num3 = ((axis.z < boxCenter.z) ? (boxCenter.z - axis.z) : ((axis.z > num) ? (axis.z - num) : 0f));
			if (num2 * num2 + num3 * num3 > radius * radius)
			{
				return false;
			}
			float num4 = boxCenter.y - boxHalfExtents.y;
			float num5 = boxCenter.y + boxHalfExtents.y - 0.25f;
			if (top > num4)
			{
				return bottom < num5;
			}
			return false;
		}

		internal static Vector3 SmoothVelocity(Vector3 previous, Vector3 displacement, float deltaTime)
		{
			if (!float.IsFinite(previous.x) || !float.IsFinite(previous.z))
			{
				previous = Vector3.zero;
			}
			if (!(deltaTime > 0f) || !float.IsFinite(displacement.x) || !float.IsFinite(displacement.z))
			{
				return previous;
			}
			Vector3 vector = new Vector3(displacement.x, 0f, displacement.z);
			if (vector.sqrMagnitude > 9f)
			{
				return Vector3.zero;
			}
			float t = 1f - Mathf.Exp((0f - deltaTime) / 0.12f);
			return Vector3.Lerp(new Vector3(previous.x, 0f, previous.z), vector / deltaTime, t);
		}

		internal static Vector3 ResolveKnockback(Vector3 travel, float lateralOffset, float speed)
		{
			travel = Vector3.ProjectOnPlane(travel, Vector3.up);
			travel = ((travel.sqrMagnitude > 0.0001f) ? travel.normalized : Vector3.forward);
			Vector3 vector = Vector3.Cross(Vector3.up, travel) * ((lateralOffset < 0f) ? (-1f) : 1f);
			float t = Mathf.InverseLerp(6f, 9.5f, float.IsFinite(speed) ? speed : 0f);
			float num = Mathf.Lerp(4.5f, 7f, t);
			return Vector3.ClampMagnitude(travel * num + vector * (num * 0.35f) + Vector3.up * Mathf.Lerp(1.4f, 2.2f, t), 10f);
		}
	}
}
