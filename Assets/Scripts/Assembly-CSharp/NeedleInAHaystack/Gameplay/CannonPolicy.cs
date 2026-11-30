using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class CannonPolicy
	{
		public const float LaunchSpeed = 70f;

		public const float PlayerLaunchSpeed = 50f;

		public const float ReloadSeconds = 2f;

		public const float PayloadRadius = 0.26f;

		public const float CarveRadius = 1.1f;

		public const float ImpactCarveRadius = 1.8f;

		public const float CannonballDentRadius = 1.6f;

		public const float PayloadDentRadius = 1.1f;

		public const float MinimumDentSpeed = 6f;

		public const int DentPieces = 20000;

		public const float MuzzleDistance = 2.15f;

		public const float LaunchClearanceDistance = 2.3500001f;

		public const int ShotWearSteps = 5;

		public static float DentRadius(float baseRadius, float speed)
		{
			return baseRadius * Mathf.Clamp(0.7f + speed / 60f, 0.8f, 1.4f);
		}

		public static byte NormalizePitch(int value)
		{
			return (byte)Mathf.Clamp(value, 0, 11);
		}

		public static byte NormalizeState(int value)
		{
			return (byte)Mathf.Clamp(value, 0, 251);
		}

		public static int Health(byte state)
		{
			return Mathf.Max(0, 100 - state / 12 * 5);
		}

		public static int UsesLeft(byte state)
		{
			return (Health(state) + 25 - 1) / 25;
		}

		public static byte WithPitch(byte state, int pitch)
		{
			return (byte)(state / 12 * 12 + NormalizePitch(pitch));
		}

		public static byte AfterShot(byte state, int damageSteps)
		{
			return (byte)(Mathf.Min(20, state / 12 + Mathf.Clamp(damageSteps, 4, 6)) * 12 + state % 12);
		}

		public static float Pitch(byte value)
		{
			return 10f + (float)(value % 12) * 5f;
		}

		public static Vector3 Direction(Transform cannon, byte pitch)
		{
			return cannon.rotation * Quaternion.Euler(0f - Pitch(pitch), 0f, 0f) * Vector3.forward;
		}

		public static Vector3 Pivot(Transform cannon)
		{
			return cannon.TransformPoint(new Vector3(0f, 1.24f, -0.09f));
		}

		public static Vector3 Muzzle(Transform cannon, byte pitch)
		{
			return Pivot(cannon) + Direction(cannon, pitch) * 2.15f;
		}

		public static bool IsPayload(HayTool tool)
		{
			if (tool != HayTool.Cannonball)
			{
				return tool == HayTool.BowlingBall;
			}
			return true;
		}
	}
}
