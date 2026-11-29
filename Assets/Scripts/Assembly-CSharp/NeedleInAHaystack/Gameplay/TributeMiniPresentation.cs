using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class TributeMiniPresentation : MonoBehaviour
	{
		private BuriedFindItem item;

		private Transform visual;

		private Vector3 originalScale;

		private float began;

		private bool appearing;

		internal static void Begin(BuriedFindItem item, bool appearing)
		{
			if (!(item == null) && !(item.VisualRoot == null))
			{
				TributeMiniPresentation tributeMiniPresentation = item.GetComponent<TributeMiniPresentation>();
				if (tributeMiniPresentation == null)
				{
					tributeMiniPresentation = item.gameObject.AddComponent<TributeMiniPresentation>();
				}
				tributeMiniPresentation.item = item;
				tributeMiniPresentation.visual = item.VisualRoot;
				tributeMiniPresentation.originalScale = item.VisualRoot.localScale;
				tributeMiniPresentation.began = Time.unscaledTime;
				tributeMiniPresentation.appearing = appearing;
				GameplayVfxRouter.Play(GameplayVfxEvent.DiscoveryBurst, item.transform.position, Vector3.up, 0.65f);
			}
		}

		private void LateUpdate()
		{
			if (item == null || visual == null)
			{
				Object.Destroy(this);
				return;
			}
			if (item.IsHeld || item.InventoryStowed)
			{
				visual.localScale = originalScale;
				Object.Destroy(this);
				return;
			}
			float num = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - began) / 0.75f);
			visual.localScale = originalScale * Mathf.Max(0.001f, appearing ? num : (1f - num));
			if (appearing && num >= 1f)
			{
				Object.Destroy(this);
			}
		}
	}
}
