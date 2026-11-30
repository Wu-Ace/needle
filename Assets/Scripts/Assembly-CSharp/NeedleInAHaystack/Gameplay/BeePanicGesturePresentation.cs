using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DefaultExecutionOrder(190)]
	internal sealed class BeePanicGesturePresentation : MonoBehaviour
	{
		private Transform head;

		private CrewRagdoll ragdoll;

		private float panicUntil;

		private float hitUntil;

		private float hitStartedAt;

		public static BeePanicGesturePresentation Ensure(ProceduralCrewLocomotion crew)
		{
			if (crew == null)
			{
				return null;
			}
			BeePanicGesturePresentation beePanicGesturePresentation = crew.GetComponent<BeePanicGesturePresentation>();
			if (beePanicGesturePresentation == null)
			{
				beePanicGesturePresentation = crew.gameObject.AddComponent<BeePanicGesturePresentation>();
			}
			return beePanicGesturePresentation;
		}

		public void RefreshPanic(float durationSeconds)
		{
			panicUntil = Mathf.Max(panicUntil, Time.unscaledTime + Mathf.Max(0f, durationSeconds));
		}

		public void TriggerHit()
		{
			hitStartedAt = Time.unscaledTime;
			hitUntil = Mathf.Max(hitUntil, hitStartedAt + 0.22f);
			RefreshPanic(0.42f);
		}

		private void Awake()
		{
			Animator componentInChildren = GetComponentInChildren<Animator>(includeInactive: true);
			if (componentInChildren != null && componentInChildren.isHuman)
			{
				head = componentInChildren.GetBoneTransform(HumanBodyBones.Head);
			}
			ragdoll = GetComponent<CrewRagdoll>();
		}

		private void LateUpdate()
		{
			if (head == null || (ragdoll != null && ragdoll.IsRagdolling))
			{
				return;
			}
			float unscaledTime = Time.unscaledTime;
			bool flag = unscaledTime < panicUntil;
			bool flag2 = unscaledTime < hitUntil;
			if (flag || flag2)
			{
				float num = unscaledTime * 14.5f + (float)base.transform.GetInstanceID() * 0.017f;
				float angle = (flag ? (Mathf.Sin(num) * 14f) : 0f);
				float num2 = (flag ? (Mathf.Sin(num * 0.63f + 1.4f) * 8f) : 0f);
				float num3 = (flag ? (Mathf.Sin(num * 0.41f) * 5f) : 0f);
				if (flag2)
				{
					float num4 = Mathf.Sin(Mathf.Clamp01((unscaledTime - hitStartedAt) / 0.22f) * MathF.PI);
					num3 -= 12f * num4;
					num2 += 10f * num4;
				}
				head.rotation = Quaternion.AngleAxis(angle, base.transform.up) * Quaternion.AngleAxis(num3, base.transform.right) * Quaternion.AngleAxis(num2, base.transform.forward) * head.rotation;
			}
		}
	}
}
