using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class HorseRidePolicy
	{
		internal const ulong NoRider = ulong.MaxValue;

		internal const float RoamSpeed = 1.45f;

		internal const float TrotSpeed = 3.4f;

		internal const float WalkSpeed = 4.2f;

		internal const float GallopSpeed = 9.5f;

		internal const float ReverseSpeed = 1.6f;

		internal const float FleeSpeed = 6.5f;

		internal const float Acceleration = 6.5f;

		internal const float Braking = 11f;

		internal const float WalkTurnDegreesPerSecond = 160f;

		internal const float GallopTurnDegreesPerSecond = 95f;

		internal const float InputTimeoutSeconds = 0.45f;

		internal const float SeatConfirmSeconds = 15f;

		internal const float AimRange = 3.6f;

		internal const float MountRange = 4.4f;

		internal const float FeedRange = 4.4f;

		internal const float RiderHipHeight = 0.92f;

		internal static bool TryResolveDesiredHeading(Vector2 move, float viewYaw, float currentYaw, out float targetYaw, out float throttle)
		{
			targetYaw = currentYaw;
			throttle = 0f;
			if (!float.IsFinite(move.x) || !float.IsFinite(move.y) || !float.IsFinite(viewYaw) || !float.IsFinite(currentYaw))
			{
				return false;
			}
			move = Vector2.ClampMagnitude(move, 1f);
			if (move.sqrMagnitude < 0.0025f)
			{
				return false;
			}
			if (move.y < -0.2f)
			{
				targetYaw = Mathf.Repeat(currentYaw + move.x * 35f, 360f);
				throttle = Mathf.Max(-1f, move.y);
				return true;
			}
			float num = Mathf.Atan2(move.x, Mathf.Max(0f, move.y)) * 57.29578f;
			targetYaw = Mathf.Repeat(viewYaw + num, 360f);
			throttle = Mathf.Clamp01(move.magnitude);
			return true;
		}

		internal static float ResolveTargetSpeed(float throttle, bool gallop)
		{
			if (!(throttle < 0f))
			{
				return Mathf.Clamp01(throttle) * (gallop ? 9.5f : 4.2f);
			}
			return throttle * 1.6f;
		}

		internal static float ResolveAlignmentScale(float headingErrorDegrees)
		{
			return Mathf.Clamp01(0.25f + 0.75f * Mathf.Cos(Mathf.Min(180f, Mathf.Abs(headingErrorDegrees)) * (MathF.PI / 180f)));
		}

		internal static float ResolveTurnRate(float speed)
		{
			return Mathf.Lerp(160f, 95f, Mathf.InverseLerp(4.2f, 9.5f, Mathf.Abs(speed)));
		}

		internal static float ApproachSpeed(float current, float target, float deltaTime)
		{
			bool flag = Mathf.Abs(target) > Mathf.Abs(current) && (current == 0f || Mathf.Sign(target) == Mathf.Sign(current));
			return Mathf.MoveTowards(current, target, (flag ? 6.5f : 11f) * Mathf.Max(0f, deltaTime));
		}

		internal static bool IsNewerSequence(uint incoming, uint previous)
		{
			return (int)(incoming - previous) > 0;
		}
	}
}
