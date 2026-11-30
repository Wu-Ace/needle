using UnityEngine;

namespace NeedleInAHaystack
{
	public readonly struct HayDomeFoliageFootprint
	{
		private const float SafetyMarginRatio = 0.08f;

		public Vector3 Center { get; }

		public float Radius { get; }

		public float EffectiveRadius { get; }

		public bool IsValid { get; }

		private float EffectiveRadiusSquared { get; }

		private HayDomeFoliageFootprint(Vector3 center, float radius)
		{
			Center = center;
			Radius = radius;
			EffectiveRadius = radius * 1.08f;
			EffectiveRadiusSquared = EffectiveRadius * EffectiveRadius;
			IsValid = true;
		}

		public static HayDomeFoliageFootprint Create(Vector3 center, float radius)
		{
			if (!IsFinite(center.x) || !IsFinite(center.y) || !IsFinite(center.z) || !IsFinite(radius) || radius <= 0f)
			{
				return default;
			}
			return new HayDomeFoliageFootprint(center, radius);
		}

		public bool Contains(Vector3 worldPosition)
		{
			if (!IsValid)
			{
				return false;
			}
			float num = worldPosition.x - Center.x;
			float num2 = worldPosition.z - Center.z;
			return num * num + num2 * num2 <= EffectiveRadiusSquared;
		}

		public bool ApproximatelyEquals(HayDomeFoliageFootprint other)
		{
			if (IsValid != other.IsValid)
			{
				return false;
			}
			if (!IsValid)
			{
				return true;
			}
			float num = Mathf.Max(Radius, other.Radius) * 0.001f;
			float num2 = Center.x - other.Center.x;
			float num3 = Center.z - other.Center.z;
			if (num2 * num2 + num3 * num3 <= num * num)
			{
				return Mathf.Abs(Radius - other.Radius) <= num;
			}
			return false;
		}

		private static bool IsFinite(float value)
		{
			if (!float.IsNaN(value))
			{
				return !float.IsInfinity(value);
			}
			return false;
		}
	}
}
