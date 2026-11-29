using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class PigPopulationSpawnPolicy
	{
		internal static int BonusCount(int original, float sample)
		{
			float num = (float)Mathf.Max(0, original) * 0.2f;
			return Mathf.FloorToInt(num) + ((sample < num - Mathf.Floor(num)) ? 1 : 0);
		}

		internal static void ResolveInsideFenceAnnulus(float playAreaRadius, float fenceClearance, float bandWidth, out float minimumRadius, out float maximumRadius)
		{
			float num = Mathf.Max(12f, playAreaRadius);
			maximumRadius = Mathf.Max(6f, num - Mathf.Max(2f, fenceClearance));
			minimumRadius = Mathf.Max(4f, maximumRadius - Mathf.Max(4f, bandWidth));
		}

		internal static bool IsSpawnPointAllowed(Vector3 point, Vector3 playAreaCenter, float maximumPlayAreaRadius, Vector3 domeCenter, float domeKeepOutRadius)
		{
			Vector3 vector = Vector3.ProjectOnPlane(point - playAreaCenter, Vector3.up);
			Vector3 vector2 = Vector3.ProjectOnPlane(point - domeCenter, Vector3.up);
			float num = Mathf.Max(0f, maximumPlayAreaRadius);
			float num2 = Mathf.Max(0f, domeKeepOutRadius);
			if (vector.sqrMagnitude <= num * num)
			{
				return vector2.sqrMagnitude >= num2 * num2;
			}
			return false;
		}
	}
}
