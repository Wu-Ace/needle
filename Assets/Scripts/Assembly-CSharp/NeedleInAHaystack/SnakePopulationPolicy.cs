using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class SnakePopulationPolicy
	{
		public const int MinimumSnakeCount = 2;

		public const int MaximumSnakeCount = 12;

		public const float MinimumNormalizedHeight = 0.18f;

		public const float MaximumNormalizedHeight = 0.55f;

		public const float MinimumNormalizedRadius = 0.65f;

		public const float MaximumNormalizedRadius = 0.87f;

		public const int MaximumCandidateAttemptsPerSnake = 4096;

		private const uint PopulationSalt = 1397637451u;

		public static int ResolveSnakeCount(int targetPlayers)
		{
			return Mathf.Max(2, Mathf.Min(6, NeedleHaystackPlayerScale.Normalize(targetPlayers)));
		}

		public static bool IsSafeNormalizedLocation(float normalizedHeight, float normalizedRadius)
		{
			if (!float.IsFinite(normalizedHeight) || !float.IsFinite(normalizedRadius))
			{
				return false;
			}
			if (normalizedHeight < 0.18f || normalizedHeight > 0.55f || normalizedRadius < 0.65f || normalizedRadius > 0.87f)
			{
				return false;
			}
			if (!(normalizedHeight < 0.6f))
			{
				return normalizedRadius < 0.72f;
			}
			return true;
		}

		public static bool IsSeparated(Vector3 left, Vector3 right, float minimumDistance)
		{
			minimumDistance = Mathf.Max(0f, minimumDistance);
			return (left - right).sqrMagnitude + 1E-05f >= minimumDistance * minimumDistance;
		}

		public static int ResolveCandidateLogicalIndex(int layoutSeed, int probeOrdinal, int totalHayPieces)
		{
			int num = Mathf.Max(1, totalHayPieces);
			return (int)(Mix((uint)(layoutSeed ^ 0x534E414B ^ ((Mathf.Max(0, probeOrdinal) + 1) * -1640531527))) % (uint)num);
		}

		public static int ResolveSnakeSeed(int layoutSeed, int logicalIndex, int snakeOrdinal)
		{
			return (int)Mix((uint)(layoutSeed ^ logicalIndex ^ 0x534E414B ^ ((Mathf.Max(0, snakeOrdinal) + 1) * -2048144789)));
		}

		private static uint Mix(uint value)
		{
			value ^= value >> 16;
			value *= 2146121005;
			value ^= value >> 15;
			value *= 2221713035u;
			value ^= value >> 16;
			return value;
		}
	}
}
