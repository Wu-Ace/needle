using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DefaultExecutionOrder(900)]
	[DisallowMultipleComponent]
	internal sealed class HayBucketDepositDip : MonoBehaviour
	{
		public const string PivotName = "Bucket Deposit Dip Pivot";

		public const float DurationSeconds = 0.18f;

		private Transform pivot;

		private float startedAt;

		private bool active;

		public static Transform ResolvePivot(Transform bucketVisual)
		{
			if (bucketVisual == null)
			{
				return null;
			}
			Transform transform = bucketVisual.Find("Bucket Deposit Dip Pivot");
			if (transform != null)
			{
				return transform;
			}
			transform = new GameObject("Bucket Deposit Dip Pivot")
			{
				hideFlags = HideFlags.DontSave,
				layer = bucketVisual.gameObject.layer
			}.transform;
			transform.SetParent(bucketVisual, worldPositionStays: false);
			return transform;
		}

		public static HayBucketDepositDip Ensure(Transform bucketVisual)
		{
			if (bucketVisual == null)
			{
				return null;
			}
			HayBucketDepositDip hayBucketDepositDip = bucketVisual.GetComponent<HayBucketDepositDip>();
			if (hayBucketDepositDip == null)
			{
				hayBucketDepositDip = bucketVisual.gameObject.AddComponent<HayBucketDepositDip>();
			}
			hayBucketDepositDip.pivot = ResolvePivot(bucketVisual);
			return hayBucketDepositDip;
		}

		public void Play()
		{
			if (pivot == null)
			{
				pivot = ResolvePivot(base.transform);
			}
			if (!(pivot == null))
			{
				if (GameplayPresentationSettings.ReducedMotion)
				{
					ResetPivot();
					active = false;
				}
				else
				{
					startedAt = Time.unscaledTime;
					active = true;
				}
			}
		}

		public static float ResolveDip(float elapsedSeconds)
		{
			float num = Mathf.Clamp01(elapsedSeconds / 0.18f);
			return Mathf.Sin(num * MathF.PI) * (1f - num * 0.22f);
		}

		private void LateUpdate()
		{
			if (!active || pivot == null)
			{
				return;
			}
			if (GameplayPresentationSettings.ReducedMotion)
			{
				ResetPivot();
				active = false;
				return;
			}
			float num = Time.unscaledTime - startedAt;
			float num2 = ResolveDip(num);
			pivot.localPosition = Vector3.down * (0.022f * num2);
			pivot.localScale = new Vector3(1f + 0.008f * num2, 1f - 0.012f * num2, 1f + 0.008f * num2);
			if (!(num < 0.18f))
			{
				ResetPivot();
				active = false;
			}
		}

		private void ResetPivot()
		{
			if (!(pivot == null))
			{
				pivot.localPosition = Vector3.zero;
				pivot.localScale = Vector3.one;
			}
		}
	}
}
