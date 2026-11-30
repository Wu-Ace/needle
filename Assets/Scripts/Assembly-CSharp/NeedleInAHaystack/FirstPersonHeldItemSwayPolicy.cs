using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class FirstPersonHeldItemSwayPolicy
	{
		public static float ResolveStepPulse(float gaitPhase)
		{
			return 0.5f - 0.5f * Mathf.Cos(gaitPhase * 2f);
		}

		public static float ResolveVerticalLagTarget(bool grounded, float verticalSpeed)
		{
			if (!grounded)
			{
				return Mathf.Clamp((0f - verticalSpeed) * 0.01f, -0.02f, 0.035f);
			}
			return 0f;
		}

		public static float SmoothVerticalLag(float current, float target, float deltaTime)
		{
			return Mathf.Lerp(current, target, 1f - Mathf.Exp(-12f * Mathf.Max(0f, deltaTime)));
		}

		public static void ApplyHeldMotion(Transform root, HayTool tool, Vector3 position, Quaternion rotation, float deltaTime)
		{
			if (tool == HayTool.Tutorial)
			{
				position = Vector3.zero;
				rotation = Quaternion.identity;
			}
			root.SetLocalPositionAndRotation(position, rotation);
		}
	}
}
