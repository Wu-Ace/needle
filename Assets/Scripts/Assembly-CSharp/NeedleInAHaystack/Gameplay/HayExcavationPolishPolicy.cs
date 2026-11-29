using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class HayExcavationPolishPolicy
	{
		public const float EdgeFadeDurationSeconds = 0.11f;

		public static float ResolveEdgeScale(float elapsedSeconds)
		{
			float num = Mathf.Clamp01(elapsedSeconds / 0.11f);
			num = num * num * (3f - 2f * num);
			return Mathf.Lerp(1f, 0.12f, num);
		}

		public static float ResolveEdgeOpacity(float elapsedSeconds)
		{
			float num = Mathf.Clamp01(elapsedSeconds / 0.11f);
			return 1f - num * num;
		}

		public static float ResolveVacuumCollectionRate01(int collectedUnits, int requestedUnits)
		{
			if (collectedUnits <= 0)
			{
				return 0f;
			}
			return Mathf.Clamp01((float)collectedUnits / (float)Mathf.Max(1, requestedUnits));
		}
	}
}
