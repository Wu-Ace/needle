using TMPro;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(TMP_Text))]
	public sealed class LoadingDotsAnimator : MonoBehaviour
	{
		[SerializeField]
		[Min(0.05f)]
		private float stepSeconds = 0.45f;

		private TMP_Text label;

		private CanvasGroup screenGroup;

		private int shownDots = -1;

		private void Awake()
		{
			label = GetComponent<TMP_Text>();
			screenGroup = GetComponentInParent<CanvasGroup>(includeInactive: true);

			RectTransform rect = label.rectTransform;
			rect.anchorMin = new Vector2(0f, 0.5f);
			rect.anchorMax = new Vector2(1f, 0.5f);
			rect.pivot = new Vector2(0.5f, 0.5f);
			rect.anchoredPosition = Vector2.zero;
			rect.sizeDelta = new Vector2(-32f, 96f);
			label.alignment = TextAlignmentOptions.Center;
			label.fontSize = 56f;
		}

		private void Update()
		{
			if (!(label == null) && (!(screenGroup != null) || !(screenGroup.alpha <= 0.01f)))
			{
				int num = 1 + (int)(Time.unscaledTime / stepSeconds) % 3;
				if (num != shownDots)
				{
					shownDots = num;
					UiTitleCase.Apply(label, GameLocalization.Text("Loading") + new string('.', num));
				}
			}
		}
	}
}
