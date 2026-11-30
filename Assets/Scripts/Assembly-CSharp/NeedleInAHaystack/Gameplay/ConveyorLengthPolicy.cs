using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class ConveyorLengthPolicy
	{
		public const float Minimum = 1f;

		public const float Maximum = 11.6f;

		public static float Normalize(float value)
		{
			if (float.IsFinite(value) && !(value <= 0f))
			{
				return Mathf.Clamp(value, 1f, 11.6f);
			}
			return 5.8f;
		}

		public static bool TryPose(Vector3 start, Vector3 end, out Pose pose, out float length)
		{
			Vector3 vector = end - start;
			length = vector.magnitude;
			pose = default;
			if (!float.IsFinite(length) || length < 0.999f || length > 11.601001f || Vector3.Angle(vector, Vector3.up) < 30f || Vector3.Angle(vector, Vector3.down) < 30f)
			{
				return false;
			}
			Quaternion quaternion = Quaternion.LookRotation(vector, Vector3.up);
			pose = new Pose((start + end) * 0.5f - quaternion * Vector3.up * 0.44f, quaternion);
			return true;
		}
	}
}
