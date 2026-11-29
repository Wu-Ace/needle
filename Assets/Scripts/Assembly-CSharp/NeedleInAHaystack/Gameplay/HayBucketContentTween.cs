using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class HayBucketContentTween : MonoBehaviour
	{
		private readonly float[] startedAt = new float[48];

		private readonly bool[] settling = new bool[48];

		private int visibleCount;

		public void RefreshVisible(int nextVisible, bool animateIncrease)
		{
			nextVisible = Mathf.Clamp(nextVisible, 0, base.transform.childCount);
			animateIncrease &= !GameplayPresentationSettings.ReducedMotion;
			int num = visibleCount;
			visibleCount = nextVisible;
			for (int i = 0; i < base.transform.childCount; i++)
			{
				Transform child = base.transform.GetChild(i);
				bool flag = i < nextVisible;
				child.gameObject.SetActive(flag);
				settling[i] = (flag & animateIncrease) && i >= num;
				if (flag)
				{
					HayBucketSlotPose target = HayBucketSlotLayout.Resolve(i);
					if (settling[i])
					{
						startedAt[i] = Time.unscaledTime;
						child.localPosition = HayBucketSlotLayout.ResolveRimStart(i);
						child.localRotation = target.Rotation * Quaternion.Euler(-22f, 0f, 0f);
						child.localScale = target.Scale * 0.72f;
					}
					else
					{
						ApplyTarget(child, target);
					}
				}
			}
		}

		private void Update()
		{
			int num = Mathf.Min(visibleCount, base.transform.childCount);
			for (int i = 0; i < num; i++)
			{
				if (!settling[i])
				{
					continue;
				}
				Transform child = base.transform.GetChild(i);
				HayBucketSlotPose target = HayBucketSlotLayout.Resolve(i);
				if (GameplayPresentationSettings.ReducedMotion)
				{
					settling[i] = false;
					ApplyTarget(child, target);
					continue;
				}
				float num2 = HayBucketSlotLayout.Settle01(Time.unscaledTime - startedAt[i]);
				child.localPosition = Vector3.LerpUnclamped(HayBucketSlotLayout.ResolveRimStart(i), target.Position, num2);
				child.localRotation = Quaternion.SlerpUnclamped(target.Rotation * Quaternion.Euler(-22f, 0f, 0f), target.Rotation, num2);
				child.localScale = Vector3.LerpUnclamped(target.Scale * 0.72f, target.Scale, num2);
				if (!(num2 < 1f))
				{
					settling[i] = false;
					ApplyTarget(child, target);
				}
			}
		}

		private static void ApplyTarget(Transform straw, HayBucketSlotPose target)
		{
			straw.localPosition = target.Position;
			straw.localRotation = target.Rotation;
			straw.localScale = target.Scale;
		}
	}
}
