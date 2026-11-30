using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class BuriedFindPolishPolicy
	{
		public static float ResolveCharge01(float elapsedSeconds, float fullChargeSeconds)
		{
			return Mathf.Clamp01(Mathf.Max(0f, elapsedSeconds) / Mathf.Max(0.1f, fullChargeSeconds));
		}

		public static float ResolveChargePullback(float charge01, float maximumDistance)
		{
			float num = Mathf.Clamp01(charge01);
			return Mathf.Max(0f, maximumDistance) * num * num * (3f - 2f * num);
		}

		public static float ResolveBowlingRollIntensity(float angularSpeed, float quietAngularSpeed = 1.1f, float fullAngularSpeed = 14f)
		{
			return Mathf.InverseLerp(Mathf.Max(0f, quietAngularSpeed), Mathf.Max(quietAngularSpeed + 0.01f, fullAngularSpeed), Mathf.Max(0f, angularSpeed));
		}

		public static float ResolveBowlingSurfacePitch(bool softSurface)
		{
			if (!softSurface)
			{
				return 0.74f;
			}
			return 0.62f;
		}

		public static Vector3 ResolvePlungerElasticScale(float normalizedTime, bool removing)
		{
			float num = Mathf.Clamp01(normalizedTime);
			float num2 = Mathf.Sin(num * MathF.PI);
			if (removing)
			{
				return new Vector3(1f - num2 * 0.08f, 1f - num2 * 0.08f, 1f + num2 * 0.26f);
			}
			float num3 = num2 * Mathf.Lerp(0.28f, 0.04f, num);
			return new Vector3(1f + num3 * 0.42f, 1f + num3 * 0.42f, 1f - num3);
		}

		public static float ResolveGnomeSettleScale(float normalizedTime)
		{
			float num = Mathf.Clamp01(normalizedTime);
			if (num < 0.38f)
			{
				return Mathf.Lerp(0.82f, 1.08f, num / 0.38f);
			}
			return Mathf.Lerp(1.08f, 1f, (num - 0.38f) / 0.62f);
		}

		public static bool IsSoftSurface(Collider collider)
		{
			if (!(collider is TerrainCollider))
			{
				if (collider != null)
				{
					return collider.GetComponentInParent<HayExcavationCollider>() != null;
				}
				return false;
			}
			return true;
		}
	}
}
