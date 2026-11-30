using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class YConveyorPath
	{
		public static Vector3 Point(int side, float t)
		{
			t = Mathf.Clamp01(t);
			float num = 1f - t;
			return new Vector3((float)side * 1.75f * (3f * num * t * t + t * t * t), 0.44f, 2.1f * num * num * t + 4.05f * num * t * t + 2.05f * t * t * t);
		}

		public static Vector3 Tangent(int side, float t)
		{
			t = Mathf.Clamp01(t);
			float num = 1f - t;
			return new Vector3((float)side * 10.5f * num * t, 0f, 2.1f * num * num + 3.9f * num * t + 2.1f * t * t).normalized;
		}

		public static void Sample(Vector3 local, int side, out Vector3 direction, out Vector3 offset)
		{
			Vector3 vector = new Vector3(0f, 0.44f, Mathf.Clamp(local.z, -1.5f, 0f));
			float num = (local - vector).sqrMagnitude;
			direction = Vector3.forward;
			Vector3 vector2 = Point(side, 0f);
			for (int i = 1; i <= 24; i++)
			{
				Vector3 vector3 = Point(side, (float)i / 24f);
				Vector3 vector4 = vector3 - vector2;
				Vector3 vector5 = vector2 + vector4 * Mathf.Clamp01(Vector3.Dot(local - vector2, vector4) / vector4.sqrMagnitude);
				float sqrMagnitude = (vector5 - local).sqrMagnitude;
				if (sqrMagnitude < num)
				{
					num = sqrMagnitude;
					vector = vector5;
					direction = vector4.normalized;
				}
				vector2 = vector3;
			}
			Vector3 vector6 = Vector3.Cross(Vector3.up, direction);
			offset = vector6 * Vector3.Dot(vector - local, vector6);
		}
	}
}
