using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class BeltLiftSpan
	{
		public const float DefaultRise = 2f;

		public const float MinRise = 2f;

		public const float MaxRise = 10f;

		public const float OutletZ = 1.5f;

		public const float HalfWidth = 1f;

		public const float GridOffset = 0.025f;

		public const float Step = 0.5f;

		public const float DegreesPerMetre = 12f;

		public const float MagnetRange = 0.26f;

		public static Vector3 Normalize(Vector3 size)
		{
			float y = size.y;
			if (!float.IsFinite(y) || y <= 0f)
			{
				return new Vector3(0f, 2f, 0f);
			}
			return new Vector3(0f, Mathf.Round(Mathf.Clamp(y, 2f, 10f) * 1000f) / 1000f, 0f);
		}

		public static Vector3 Encode(float rise)
		{
			return Normalize(new Vector3(0f, rise, 0f));
		}

		public static bool Allows(float rise)
		{
			if (float.IsFinite(rise) && rise >= 1.97f)
			{
				return rise <= 10f;
			}
			return false;
		}

		public static Vector3 Port(int index, float rise)
		{
			if (index != 0)
			{
				return new Vector3(0f, Encode(rise).y, 1.5f);
			}
			return new Vector3(0f, 0f, -1.5f);
		}

		public static float FromAim(float anchoredRise, float anchorPitch, float currentPitch)
		{
			return Encode(Mathf.Round((anchoredRise + (currentPitch - anchorPitch) / 12f - 0.025f) / 0.5f) * 0.5f + 0.025f).y;
		}

		public static float PlacementHeight(float rise)
		{
			return Encode(rise).y + 0.5f;
		}
	}
}
