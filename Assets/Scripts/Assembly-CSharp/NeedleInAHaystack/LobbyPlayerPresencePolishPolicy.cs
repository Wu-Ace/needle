using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class LobbyPlayerPresencePolishPolicy
	{
		public const int MaximumTrackedPlayers = 6;

		public const int MaximumVisualTransformsPerPlayer = 24;

		public const float JoinSettleDurationSeconds = 0.18f;

		public const float JoinStartScale = 0.94f;

		public const float JoinPeakScale = 1.012f;

		public const float JoinCueIntensity = 0.22f;

		public const float DepartureCueIntensity = 0.12f;

		public static float ResolveJoinScale(float elapsedSeconds, bool reducedMotion)
		{
			if (reducedMotion)
			{
				return 1f;
			}
			float num = Mathf.Clamp01(elapsedSeconds / 0.18f);
			if (num <= 0.72f)
			{
				float num2 = Mathf.Clamp01(num / 0.72f);
				num2 = 1f - Mathf.Pow(1f - num2, 3f);
				return Mathf.LerpUnclamped(0.94f, 1.012f, num2);
			}
			float num3 = Mathf.Clamp01((num - 0.72f) / 0.28f);
			num3 = num3 * num3 * (3f - 2f * num3);
			return Mathf.LerpUnclamped(1.012f, 1f, num3);
		}

		public static bool IsSafeVisualTransform(Transform physicsRoot, Renderer renderer)
		{
			if (physicsRoot == null || renderer == null)
			{
				return false;
			}
			Transform transform = renderer.transform;
			if (transform == null || transform == physicsRoot || !transform.IsChildOf(physicsRoot))
			{
				return false;
			}
			if (transform.GetComponent<Collider>() != null || transform.GetComponent<Rigidbody>() != null || transform.GetComponent<Animator>() != null || transform.GetComponent<PhysicsPlayerController>() != null)
			{
				return false;
			}
			Transform transform2 = transform;
			while (transform2 != null && transform2 != physicsRoot)
			{
				string name = transform2.name;
				if (name.IndexOf("First Person", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Viewmodel", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return false;
				}
				transform2 = transform2.parent;
			}
			if (renderer is SkinnedMeshRenderer skinnedMeshRenderer)
			{
				if (skinnedMeshRenderer.rootBone == transform)
				{
					return false;
				}
				Transform[] bones = skinnedMeshRenderer.bones;
				for (int i = 0; i < bones.Length; i++)
				{
					if (bones[i] == transform)
					{
						return false;
					}
				}
			}
			return true;
		}
	}
}
