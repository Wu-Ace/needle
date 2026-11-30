using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class ButtonPressMotion : MonoBehaviour
	{
		private const float Travel = 0.035f;

		private const float In = 0.06f;

		private const float Hold = 0.1f;

		private const float Out = 0.18f;

		private Transform cap;

		private Vector3 rest;

		private Vector3 travel;

		private float pressedAt = -10f;

		internal static void Play(Component control)
		{
			if (!(control == null))
			{
				if (!control.TryGetComponent<ButtonPressMotion>(out var component))
				{
					component = control.gameObject.AddComponent<ButtonPressMotion>();
				}
				component.Press();
			}
		}

		private void Press()
		{
			if (Time.unscaledTime - pressedAt < 0.34f)
			{
				return;
			}
			if (cap == null)
			{
				Transform[] componentsInChildren = GetComponentsInChildren<Transform>(includeInactive: true);
				foreach (Transform transform in componentsInChildren)
				{
					if (transform.name == "1" && transform.parent != null && transform.parent.name == "Cylinder")
					{
						cap = transform;
						break;
					}
				}
				if (cap == null)
				{
					return;
				}
				rest = cap.localPosition;
				travel = cap.parent.InverseTransformVector(-base.transform.forward * 0.035f);
			}
			pressedAt = Time.unscaledTime;
			GameplayEventSfx.PlayWorld(GameplaySfxEvent.ClawButtonPress, cap.position);
			base.enabled = true;
		}

		private void Update()
		{
			if (cap == null)
			{
				base.enabled = false;
				return;
			}
			float num = Time.unscaledTime - pressedAt;
			float num2 = ((num < 0.06f) ? (num / 0.06f) : ((num < 0.16f) ? 1f : (1f - Mathf.SmoothStep(0f, 1f, (num - 0.06f - 0.1f) / 0.18f))));
			if (num >= 0.34f)
			{
				cap.localPosition = rest;
				base.enabled = false;
			}
			else
			{
				cap.localPosition = rest + travel * num2;
			}
		}
	}
}
