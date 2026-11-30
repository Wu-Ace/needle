using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DefaultExecutionOrder(185)]
	internal sealed class BuriedFindRevealPresentation : MonoBehaviour
	{
		private const float SettleSeconds = 0.24f;

		private Transform visualRoot;

		private Vector3 authoredScale;

		private float startedAt;

		public static void Play(BuriedFindItem item)
		{
			if (!(item == null) && !(item.VisualRoot == null))
			{
				BuriedFindRevealPresentation buriedFindRevealPresentation = item.GetComponent<BuriedFindRevealPresentation>();
				if (buriedFindRevealPresentation == null)
				{
					buriedFindRevealPresentation = item.gameObject.AddComponent<BuriedFindRevealPresentation>();
				}
				buriedFindRevealPresentation.Begin(item.VisualRoot);
			}
		}

		private void Begin(Transform targetVisualRoot)
		{
			visualRoot = targetVisualRoot;
			authoredScale = visualRoot.localScale;
			startedAt = Time.unscaledTime;
			bool reducedMotion = GameplayPresentationSettings.ReducedMotion;
			visualRoot.localScale = (reducedMotion ? authoredScale : (authoredScale * 0.85f));
			GameplayVfxRouter.Play(GameplayVfxEvent.PickupChaff, base.transform.position + Vector3.up * 0.08f, Vector3.up, 0.72f);
			GameplayVfxRouter.Play(GameplayVfxEvent.DiscoveryBurst, base.transform.position + Vector3.up * 0.12f, Vector3.up, 0.5f);
			GameplayEventSfx.PlayAttached(GameplaySfxEvent.BuriedFindReveal, base.transform, 1f, 0.82f);
			base.enabled = !reducedMotion;
		}

		private void LateUpdate()
		{
			if (visualRoot == null)
			{
				base.enabled = false;
				return;
			}
			if (GameplayPresentationSettings.ReducedMotion)
			{
				visualRoot.localScale = authoredScale;
				base.enabled = false;
				return;
			}
			float num = (Time.unscaledTime - startedAt) / 0.24f;
			visualRoot.localScale = authoredScale * BuriedBeePolishPolicy.ResolveRevealScale(num);
			if (!(num < 1f))
			{
				visualRoot.localScale = authoredScale;
				base.enabled = false;
			}
		}
	}
}
