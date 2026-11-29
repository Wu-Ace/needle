using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class HorseGaitMotion
	{
		internal const float RunEnterSpeed = 3f;

		internal const float RunExitSpeed = 2.4f;

		internal const float GallopEnterSpeed = 6.2f;

		internal const float GallopExitSpeed = 5.4f;

		internal const float GrassHeadPitch = 62f;

		internal const float HaystackHeadPitch = 36f;

		internal const float MaximumHeadPitch = 70f;

		internal const float BreathSeconds = 3.4f;

		internal const float BreathHeight = 0.007f;

		internal const float WeightShiftSeconds = 8.5f;

		internal const float WeightShiftDegrees = 0.9f;

		internal const float HeadSwayYawDegrees = 9f;

		internal const float HeadSwayPitchDegrees = 4f;

		internal const float MinimumStampSeconds = 7f;

		internal const float MaximumStampSeconds = 16f;

		internal const float StampSeconds = 0.5f;

		internal const float StampLift = 0.11f;

		internal const float MinimumSwishSeconds = 3.5f;

		internal const float MaximumSwishSeconds = 9f;

		internal const float SwishSeconds = 1.4f;

		internal const float SwishDegrees = 22f;

		internal static bool ResolveRunning(bool wasRunning, float speed)
		{
			if (!wasRunning)
			{
				return speed > 3f;
			}
			return speed > 2.4f;
		}

		internal static HorseGait ResolveGait(HorseGait previous, float speed)
		{
			if (!ResolveRunning(previous != HorseGait.Walk, speed))
			{
				return HorseGait.Walk;
			}
			if (!((previous == HorseGait.Gallop) ? (speed > 5.4f) : (speed > 6.2f)))
			{
				return HorseGait.Trot;
			}
			return HorseGait.Gallop;
		}

		internal static float Phase(float cycle, int leg, bool running)
		{
			return Phase(cycle, leg, running ? HorseGait.Trot : HorseGait.Walk);
		}

		internal static float Phase(float cycle, int leg, HorseGait gait)
		{
			return Mathf.Repeat(cycle + gait switch
			{
				HorseGait.Gallop => leg switch
				{
					0 => 0.42f, 
					3 => 0.13f, 
					2 => 0f, 
					_ => 0.55f, 
				}, 
				HorseGait.Trot => (leg == 0 || leg == 3) ? 0f : 0.5f, 
				_ => leg switch
				{
					2 => 0.75f, 
					1 => 0.5f, 
					0 => 0f, 
					_ => 0.25f, 
				}, 
			}, 1f);
		}

		internal static float Stance(bool running)
		{
			return Stance(running ? HorseGait.Trot : HorseGait.Walk);
		}

		internal static float Stance(HorseGait gait)
		{
			return gait switch
			{
				HorseGait.Gallop => 0.32f, 
				HorseGait.Trot => 0.45f, 
				_ => 0.64f, 
			};
		}

		internal static float Stride(float speed, bool running)
		{
			return Stride(speed, running ? HorseGait.Trot : HorseGait.Walk);
		}

		internal static float Stride(float speed, HorseGait gait)
		{
			return gait switch
			{
				HorseGait.Gallop => Mathf.Lerp(2.8f, 3.4f, Mathf.InverseLerp(6.2f, 9.5f, speed)), 
				HorseGait.Trot => Mathf.Lerp(2f, 2.8f, Mathf.InverseLerp(3f, 6.2f, speed)), 
				_ => Mathf.Lerp(1.3f, 1.9f, Mathf.InverseLerp(0.6f, 3f, speed)), 
			};
		}

		internal static int BeatsPerCycle(HorseGait gait)
		{
			if (gait != HorseGait.Trot)
			{
				return 4;
			}
			return 2;
		}

		internal static float StepsPerSecond(float speed, HorseGait gait)
		{
			if (!(speed <= 0f))
			{
				return speed / Stride(speed, gait) * (float)BeatsPerCycle(gait);
			}
			return 0f;
		}

		internal static float Lift(float speed)
		{
			return Mathf.Lerp(0.11f, 0.3f, Mathf.InverseLerp(1f, 9.5f, speed));
		}

		internal static float Bounce(HorseGait gait)
		{
			return gait switch
			{
				HorseGait.Gallop => 0.075f, 
				HorseGait.Trot => 0.045f, 
				_ => 0.016f, 
			};
		}

		internal static float HeadPitch(float elapsed, float duration, float depth)
		{
			if (elapsed <= 0f || elapsed >= duration || duration <= 0f)
			{
				return 0f;
			}
			float num = Smooth01(elapsed / 0.7f);
			float num2 = Smooth01((duration - elapsed) / 0.55f);
			float num3 = Mathf.Sin(Mathf.Max(0f, elapsed - 0.7f) * MathF.PI * 3.2f);
			return num * num2 * (Mathf.Clamp(depth, 0f, 70f) + num3 * 2.5f);
		}

		internal static float Breath(float time)
		{
			return Mathf.Sin(time * MathF.PI * 2f / 3.4f) * 0.007f;
		}

		internal static float StampHeight(float elapsed)
		{
			if (!(elapsed <= 0f) && !(elapsed >= 0.5f))
			{
				return Mathf.Sin(elapsed / 0.5f * MathF.PI) * 0.11f;
			}
			return 0f;
		}

		internal static float Swish(float elapsed)
		{
			if (!(elapsed <= 0f) && !(elapsed >= 1.4f))
			{
				return Mathf.Sin(elapsed * MathF.PI * 2f * 2.2f) * 22f * (1f - elapsed / 1.4f);
			}
			return 0f;
		}

		internal static float HeadWeight(Vector3 point, float neckStartZ, float neckEndZ, float chestY, float chestTopY)
		{
			return Smooth01(Mathf.InverseLerp(neckStartZ, neckEndZ, point.z)) * Smooth01(Mathf.InverseLerp(chestY, chestTopY, point.y));
		}

		internal static float TailWeight(Vector3 point, Vector3 root)
		{
			return Smooth01(Mathf.InverseLerp(root.y + 0.02f, root.y - 0.3f, point.y));
		}

		internal static float Smooth01(float value)
		{
			value = Mathf.Clamp01(value);
			return value * value * (3f - 2f * value);
		}
	}
}
