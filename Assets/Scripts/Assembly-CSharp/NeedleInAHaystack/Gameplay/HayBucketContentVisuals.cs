using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal static class HayBucketContentVisuals
	{
		internal const string RootName = "Attached Bucket Hay";

		private const int MaximumVisibleStraws = 48;

		internal static void Prewarm(Transform bucketVisual)
		{
			if (!(bucketVisual == null))
			{
				Transform transform = HayBucketDepositDip.ResolvePivot(bucketVisual);
				Transform transform2 = ((transform != null) ? transform.Find("Attached Bucket Hay") : null);
				if (transform2 == null)
				{
					GameObject obj = new GameObject("Attached Bucket Hay")
					{
						hideFlags = HideFlags.DontSave,
						layer = bucketVisual.gameObject.layer
					};
					transform2 = obj.transform;
					transform2.SetParent((transform != null) ? transform : bucketVisual, worldPositionStays: false);
					obj.AddComponent<HayBucketContentTween>();
				}
				while (transform2.childCount < 48)
				{
					int childCount = transform2.childCount;
					GameObject gameObject = new GameObject($"Stored Hay {childCount + 1:00}");
					gameObject.hideFlags = HideFlags.DontSave;
					gameObject.layer = bucketVisual.gameObject.layer;
					gameObject.transform.SetParent(transform2, worldPositionStays: false);
					gameObject.AddComponent<MeshFilter>().sharedMesh = HayStrandVisualResources.UnitStraw;
					MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
					meshRenderer.sharedMaterial = HayStrandVisualResources.HayMaterial;
					meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
					meshRenderer.receiveShadows = true;
					gameObject.SetActive(value: false);
				}
			}
		}

		internal static void Refresh(Transform bucketVisual, int containedPieces, bool animateIncrease = false)
		{
			if (bucketVisual == null)
			{
				return;
			}
			Prewarm(bucketVisual);
			Transform transform = HayBucketDepositDip.ResolvePivot(bucketVisual);
			Transform transform2 = ((transform != null) ? transform.Find("Attached Bucket Hay") : null);
			if (!(transform2 == null))
			{
				int nextVisible = ((containedPieces > 0) ? Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(containedPieces) * 3.2f), 1, 48) : 0);
				HayBucketContentTween hayBucketContentTween = transform2.GetComponent<HayBucketContentTween>();
				if (hayBucketContentTween == null)
				{
					hayBucketContentTween = transform2.gameObject.AddComponent<HayBucketContentTween>();
				}
				hayBucketContentTween.RefreshVisible(nextVisible, animateIncrease);
			}
		}
	}
}
