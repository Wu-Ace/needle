using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack.FinalArena
{
	[DisallowMultipleComponent]
	public sealed class PostCreditsFinalArenaOverlay : MonoBehaviour
	{
		private CanvasGroup group;

		private void Awake()
		{
			EnsureView();
			ShowImmediateBlack();
		}

		public void ShowImmediateBlack()
		{
			EnsureView();
			group.alpha = 1f;
			group.blocksRaycasts = true;
			group.interactable = false;
		}

		public IEnumerator PlayArenaReveal(float revealSeconds)
		{
			ShowImmediateBlack();
			float fadeDuration = Mathf.Max(0.1f, revealSeconds);
			float startedAt = Time.unscaledTime;
			while (Time.unscaledTime - startedAt < fadeDuration)
			{
				group.alpha = 1f - Mathf.Clamp01((Time.unscaledTime - startedAt) / fadeDuration);
				yield return null;
			}
			group.alpha = 0f;
			group.blocksRaycasts = false;
		}

		public IEnumerator PlayClosingCredits(string winnerDisplayName, string creditsPayload, float creditsDurationSeconds)
		{
			EnsureView();
			group.alpha = 0f;
			group.blocksRaycasts = false;
			yield return NeedleVictoryCinematic.PlayClosingRecap(winnerDisplayName, creditsPayload);
		}

		private void EnsureView()
		{
			if (!(group != null))
			{
				GameObject gameObject = new GameObject("Final Arena Screen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				Canvas component = gameObject.GetComponent<Canvas>();
				component.renderMode = RenderMode.ScreenSpaceOverlay;
				component.sortingOrder = 32000;
				CanvasScaler component2 = gameObject.GetComponent<CanvasScaler>();
				component2.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
				component2.referenceResolution = new Vector2(1920f, 1080f);
				component2.matchWidthOrHeight = 0.5f;
				group = gameObject.GetComponent<CanvasGroup>();
				GameObject obj = new GameObject("Black Cover", typeof(RectTransform), typeof(Image));
				obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
				RectTransform obj2 = (RectTransform)obj.transform;
				obj2.anchorMin = Vector2.zero;
				obj2.anchorMax = Vector2.one;
				obj2.offsetMin = Vector2.zero;
				obj2.offsetMax = Vector2.zero;
				obj.GetComponent<Image>().color = Color.black;
			}
		}
	}
}
