using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class ElevatedConveyorPlacement
	{
		internal static bool IsElevated(Vector3 first, float terrainHeight)
		{
			return first.y - terrainHeight - 0.44f > 0.75f;
		}

		internal static Vector3 LevelEndpoint(Ray ray, float height)
		{
			float distance = (new Plane(Vector3.up, new Vector3(0f, height, 0f)).Raycast(ray, out var enter) ? Mathf.Min(enter, 15f) : 15f);
			Vector3 point = ray.GetPoint(distance);
			point.y = height;
			return point;
		}
	}
}
