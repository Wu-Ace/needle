using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class HayToolLoadSettler : MonoBehaviour
	{
		public const float SettleDurationSeconds = 0.12f;

		private Vector3 targetPosition;

		private Quaternion targetRotation = Quaternion.identity;

		private Vector3 targetScale = Vector3.one;

		private float startedAt;

		private bool loaded;

		private bool settling;

		private bool restOnTool;

		public void Configure(Vector3 position, Quaternion rotation, Vector3 scale, bool restOnTool = false)
		{
			this.restOnTool = restOnTool;
			targetPosition = position;
			targetRotation = rotation;
			targetScale = scale;
			if (!settling)
			{
				ApplyTarget();
			}
		}

		public void SetLoaded(bool value)
		{
			if (value == loaded)
			{
				if (!value && base.gameObject.activeSelf)
				{
					base.gameObject.SetActive(value: false);
				}
				return;
			}
			loaded = value;
			if (!value)
			{
				settling = false;
				base.gameObject.SetActive(value: false);
				return;
			}
			base.gameObject.SetActive(value: true);
			if (GameplayPresentationSettings.ReducedMotion)
			{
				settling = false;
				ApplyTarget();
			}
			else
			{
				startedAt = Time.unscaledTime;
				settling = true;
				Apply(0f);
			}
		}

		public static float ResolveSettle01(float elapsedSeconds)
		{
			return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsedSeconds / 0.12f));
		}

		private void Update()
		{
			if (!loaded)
			{
				return;
			}
			if (GameplayPresentationSettings.ReducedMotion)
			{
				settling = false;
				ApplyTarget();
				return;
			}
			if (settling)
			{
				float num = ResolveSettle01(Time.unscaledTime - startedAt);
				Apply(num);
				if (num < 1f)
				{
					return;
				}
				settling = false;
			}
			if (restOnTool || SearchPileModes.IsMeshLevel)
			{
				ApplyTarget();
			}
			else
			{
				ApplyLevitation();
			}
		}

		private void Apply(float progress)
		{
			base.transform.localPosition = Vector3.LerpUnclamped(targetPosition + new Vector3(0f, 0.055f, -0.045f), targetPosition, progress);
			base.transform.localRotation = Quaternion.SlerpUnclamped(targetRotation * Quaternion.Euler(-7f, 0f, 0f), targetRotation, progress);
			base.transform.localScale = Vector3.LerpUnclamped(Vector3.Scale(targetScale, new Vector3(0.88f, 0.88f, 0.88f)), targetScale, progress);
		}

		private void ApplyTarget()
		{
			base.transform.localPosition = targetPosition;
			base.transform.localRotation = targetRotation;
			base.transform.localScale = targetScale;
		}

		private void ApplyLevitation()
		{
			float num = Mathf.Sin(Time.unscaledTime * 2.35f);
			float num2 = 1f + Mathf.Sin(Time.unscaledTime * 1.72f + 0.65f) * 0.018f;
			base.transform.localPosition = targetPosition + Vector3.up * (0.018f + num * 0.016f);
			base.transform.localRotation = targetRotation * Quaternion.Euler(0f, num * 1.7f, num * 0.8f);
			base.transform.localScale = targetScale * num2;
		}
	}
}
