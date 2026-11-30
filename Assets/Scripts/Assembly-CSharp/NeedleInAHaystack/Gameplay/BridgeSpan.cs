using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class BridgeSpan
	{
		public const float Width = 2f;

		public const float MinRun = 0.5f;

		public const float MaxRun = 12f;

		public const float MaxRise = 6f;

		public const float MaxSlopeDegrees = 30f;

		public const float DeckThickness = 0.12f;

		public static readonly Vector3 Default = new Vector3(2f, 0f, 4f);

		public static bool Allows(float run, float rise)
		{
			if (run >= 0.49f && run <= 12.01f && rise <= 6.01f)
			{
				return rise <= run * Mathf.Tan(MathF.PI / 6f) + 0.01f;
			}
			return false;
		}

		public static Vector3 Normalize(Vector3 size)
		{
			if (size == Vector3.zero || !float.IsFinite(size.y) || !float.IsFinite(size.z))
			{
				return Default;
			}
			float num = Mathf.Clamp(size.z, 0.5f, 12f);
			float y = Mathf.Clamp(size.y, 0f, Mathf.Min(6f, num * Mathf.Tan(MathF.PI / 6f)));
			return new Vector3(2f, y, num);
		}

		public static float Length(Vector3 size)
		{
			return Mathf.Sqrt(size.y * size.y + size.z * size.z);
		}

		public static float PitchDegrees(Vector3 size)
		{
			return Mathf.Atan2(size.y, size.z) * 57.29578f;
		}

		public static Quaternion SpanRotation(Vector3 size)
		{
			return Quaternion.Euler(0f - PitchDegrees(size), 0f, 0f);
		}

		public static Vector3 LocalEnd(Vector3 size, bool high)
		{
			return new Vector3(0f, (high ? 0.5f : (-0.5f)) * size.y, (high ? 0.5f : (-0.5f)) * size.z);
		}
	}
}
