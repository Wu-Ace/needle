using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class PigSlopeMotion
	{
		internal const float MinimumWalkableNormalY = 0.72f;

		internal static bool ShouldSlide(Vector3 supportNormal)
		{
			if (supportNormal.sqrMagnitude > 0.001f)
			{
				return supportNormal.normalized.y < 0.72f;
			}
			return false;
		}

		internal static Vector3 ResolveDownhill(Vector3 supportNormal)
		{
			if (supportNormal.sqrMagnitude < 0.001f)
			{
				return Vector3.zero;
			}
			Vector3 vector = Vector3.ProjectOnPlane(Vector3.down, supportNormal.normalized);
			if (!(vector.sqrMagnitude > 0.001f))
			{
				return Vector3.zero;
			}
			return vector.normalized;
		}
	}
}
