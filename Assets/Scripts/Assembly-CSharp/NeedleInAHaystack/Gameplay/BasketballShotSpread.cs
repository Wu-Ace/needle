using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class BasketballShotSpread
	{
		public const float BaseAngleDegrees = 0.9f;

		public const float BaseSpeedFraction = 0.012f;

		public const float DistanceGrowthStart = 6f;

		public const float DistanceGrowthEnd = 24f;

		public const float DistanceGrowth = 0.3f;

		public const float ChargeRangeMin = 5f;

		public const float ChargeRangeMax = 28f;

		public const float ChargeTolerance = 0.3f;

		public const float OverchargeSpan = 0.5f;

		public const float OverchargePenalty = 1f;

		public const float MovingSpeedForFullPenalty = 6f;

		public const float MovingPenalty = 0.6f;

		public const float MaximumSigmas = 2.5f;

		public static float IdealCharge(float aimDistance)
		{
			return Mathf.InverseLerp(5f, 28f, aimDistance);
		}

		public static float Scale(float aimDistance, float charge, float holderSpeed)
		{
			float num = Mathf.Max(0f, Mathf.Clamp01(charge) - IdealCharge(aimDistance) - 0.3f);
			float num2 = 1f + 1f * Mathf.Clamp01(num / 0.5f);
			float num3 = 1f + 0.6f * Mathf.Clamp01(Mathf.Max(0f, holderSpeed) / 6f);
			float num4 = 1f + 0.3f * Mathf.InverseLerp(6f, 24f, aimDistance);
			return num2 * num3 * num4;
		}

		public static Vector3 Apply(Vector3 velocity, float aimDistance, float charge, float holderSpeed, uint seed)
		{
			if (velocity.sqrMagnitude < 1E-06f)
			{
				return velocity;
			}
			float num = Scale(aimDistance, charge, holderSpeed);
			float angle = Gaussian(seed, 0u) * 0.9f * num;
			float angle2 = Gaussian(seed, 1u) * 0.9f * num;
			float num2 = 1f + Gaussian(seed, 2u) * 0.012f * num;
			Vector3 rhs = Vector3.ProjectOnPlane(velocity, Vector3.up);
			Vector3 axis = ((rhs.sqrMagnitude > 1E-06f) ? Vector3.Cross(Vector3.up, rhs).normalized : Vector3.right);
			return Quaternion.AngleAxis(angle, Vector3.up) * (Quaternion.AngleAxis(angle2, axis) * velocity) * num2;
		}

		public static uint Seed(uint objectId, uint sequence, uint tick)
		{
			return Hash(Hash(objectId) ^ Hash(sequence * 2654435769u) ^ tick);
		}

		public static float Gaussian(uint seed, uint index)
		{
			float f = Mathf.Max(1E-06f, Uniform(seed, index * 2));
			float num = Uniform(seed, index * 2 + 1);
			return Mathf.Clamp(Mathf.Sqrt(-2f * Mathf.Log(f)) * Mathf.Cos(MathF.PI * 2f * num), -2.5f, 2.5f);
		}

		private static float Uniform(uint seed, uint index)
		{
			return (float)(Hash(seed + index * 1663821227) >> 8) * 5.9604645E-08f;
		}

		private static uint Hash(uint x)
		{
			x ^= x >> 16;
			x *= 2146121005;
			x ^= x >> 15;
			x *= 2221713035u;
			x ^= x >> 16;
			return x;
		}
	}
}
