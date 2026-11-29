using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class PigWalkMotion
	{
		internal const float Stance = 0.64f;

		internal static float Phase(float cycle, int leg)
		{
			return Mathf.Repeat(cycle + leg switch
			{
				2 => 0.75f, 
				1 => 0.5f, 
				0 => 0f, 
				_ => 0.25f, 
			}, 1f);
		}

		internal static float Stride(float speed)
		{
			return Mathf.Lerp(0.62f, 0.82f, Mathf.InverseLerp(0.8f, 2.4f, speed));
		}

		internal static void SolveLeg(Vector3 hip, Vector3 restKnee, Vector3 restFoot, Vector3 target, float bendSign, out Vector3 knee, out Vector3 foot)
		{
			float num = Vector3.Distance(hip, restKnee);
			float num2 = Vector3.Distance(restKnee, restFoot);
			Vector3 vector = target - hip;
			float num3 = Mathf.Clamp(vector.magnitude, Mathf.Abs(num - num2) + 0.0001f, num + num2 - 0.0001f);
			Vector3 vector2 = ((vector.sqrMagnitude > 1E-06f) ? vector.normalized : Vector3.down);
			float num4 = (num * num - num2 * num2 + num3 * num3) / (2f * num3);
			Vector3 vector3 = Vector3.ProjectOnPlane(Vector3.forward * bendSign, vector2).normalized;
			if (vector3.sqrMagnitude < 0.1f)
			{
				vector3 = Vector3.up;
			}
			knee = hip + vector2 * num4 + vector3 * Mathf.Sqrt(Mathf.Max(0f, num * num - num4 * num4));
			foot = hip + vector2 * num3;
		}
	}
}
