using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class DogGaitMotion
	{
		internal const float TrotEnterSpeed = 2.1f;

		internal const float TrotExitSpeed = 1.7f;

		internal const float RunEnterSpeed = 4.4f;

		internal const float RunExitSpeed = 3.9f;

		internal const float WalkSwing = 22f;

		internal const float TrotSwing = 30f;

		internal const float RunSwing = 42f;

		internal const float Fold = 48f;

		internal const float SitPitch = 54f;

		internal const float SitLean = 18f;

		internal const float SitThigh = 29f;

		internal const float SitKnee = 129f;

		internal const float SitHock = 135f;

		internal const float SitHeadPitch = 42f;

		internal const float SitTailPitch = 3f;

		internal const float SitLegLead = 0.6f;

		internal const float GrabHeadPitch = 58f;

		internal const float GrabBodyPitch = 9f;

		internal const float RestWagDegrees = 10f;

		internal const float RestWagHz = 1.1f;

		internal const float HappyWagDegrees = 34f;

		internal const float HappyWagHz = 6.5f;

		internal const float CarryWagDegrees = 16f;

		internal const float CarryWagHz = 3.2f;

		internal const float WaryTailPitch = -38f;

		internal const float RaisedTailPitch = 12f;

		internal const float BreathSeconds = 1.9f;

		internal const float BreathHeight = 0.004f;

		internal static DogGait ResolveGait(DogGait previous, float speed)
		{
			if (!((previous == DogGait.Walk) ? (speed > 2.1f) : (speed > 1.7f)))
			{
				return DogGait.Walk;
			}
			if (!((previous == DogGait.Run) ? (speed > 3.9f) : (speed > 4.4f)))
			{
				return DogGait.Trot;
			}
			return DogGait.Run;
		}

		internal static float Phase(float cycle, int leg, DogGait gait)
		{
			return Mathf.Repeat(cycle + gait switch
			{
				DogGait.Run => (leg >= 2) ? ((leg == 2) ? 0.5f : 0.56f) : ((leg == 0) ? 0f : 0.06f), 
				DogGait.Trot => (leg == 0 || leg == 3) ? 0f : 0.5f, 
				_ => leg switch
				{
					2 => 0.75f, 
					1 => 0.5f, 
					0 => 0f, 
					_ => 0.25f, 
				}, 
			}, 1f);
		}

		internal static float Stride(float speed, DogGait gait)
		{
			return gait switch
			{
				DogGait.Run => Mathf.Lerp(1.1f, 1.45f, Mathf.InverseLerp(4.4f, 6f, speed)), 
				DogGait.Trot => Mathf.Lerp(0.75f, 1.05f, Mathf.InverseLerp(2.1f, 4.4f, speed)), 
				_ => Mathf.Lerp(0.45f, 0.7f, Mathf.InverseLerp(0.3f, 2.1f, speed)), 
			};
		}

		internal static float Swing(DogGait gait)
		{
			return gait switch
			{
				DogGait.Run => 42f, 
				DogGait.Trot => 30f, 
				_ => 22f, 
			};
		}

		internal static float Bounce(DogGait gait)
		{
			return gait switch
			{
				DogGait.Run => 0.045f, 
				DogGait.Trot => 0.022f, 
				_ => 0.008f, 
			};
		}

		internal static float Wag(float time, bool happy, bool carrying, bool wary)
		{
			if (!wary)
			{
				if (!happy)
				{
					if (!carrying)
					{
						return Mathf.Sin(time * MathF.PI * 2f * 1.1f) * 10f;
					}
					return Mathf.Sin(time * MathF.PI * 2f * 3.2f) * 16f;
				}
				return Mathf.Sin(time * MathF.PI * 2f * 6.5f) * 34f;
			}
			return 0f;
		}

		internal static float Grab01(float elapsed)
		{
			if (!(elapsed < 0f))
			{
				if (!(elapsed < 0.45f))
				{
					if (!(elapsed < 0.8f))
					{
						return 0f;
					}
					return Smooth01((0.8f - elapsed) / 0.35f);
				}
				return Smooth01(elapsed / 0.45f);
			}
			return 0f;
		}

		internal static float SitBody(float sit01)
		{
			return Smooth01(sit01);
		}

		internal static float SitLegs(float sit01)
		{
			return Smooth01(sit01 / 0.6f);
		}

		internal static float Smooth01(float value)
		{
			value = Mathf.Clamp01(value);
			return value * value * (3f - 2f * value);
		}
	}
}
