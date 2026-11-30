using UnityEngine;

namespace NeedleInAHaystack
{
	[ExecuteAlways]
	[DisallowMultipleComponent]
	public sealed class CanvasDesignFrame : MonoBehaviour
	{
		[SerializeField]
		private Vector2 designSize = new Vector2(1920f, 1080f);

		private Vector2 lastParentSize;

		private void OnEnable()
		{
			Apply();
		}

		internal void RefreshLayout()
		{
			Apply();
		}

		private void OnRectTransformDimensionsChange()
		{
			Apply();
		}

		private void LateUpdate()
		{
			if (base.transform.parent is RectTransform { rect: var rect } && rect.size != lastParentSize)
			{
				Apply();
			}
		}

		private void Apply()
		{
			RectTransform rectTransform = base.transform as RectTransform;
			RectTransform rectTransform2 = base.transform.parent as RectTransform;
			if (!(rectTransform == null) && !(rectTransform2 == null))
			{
				Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0.5f, 0.5f));
				rectTransform.anchorMin = anchorMin;
				rectTransform.pivot = new Vector2(0.5f, 0.5f);
				rectTransform.sizeDelta = designSize;
				rectTransform.anchoredPosition = Vector2.zero;
				Vector2 vector2 = (lastParentSize = rectTransform2.rect.size);
				float num = Mathf.Min(1f, Mathf.Min(vector2.x / Mathf.Max(1f, designSize.x), vector2.y / Mathf.Max(1f, designSize.y)));
				rectTransform.localScale = new Vector3(num, num, 1f);
			}
		}
	}
}
