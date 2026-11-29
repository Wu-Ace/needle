using NeedleInAHaystack.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	public sealed class NeedleLossCinematic : MonoBehaviour
	{
		public const float DurationSeconds = 8f;

		private const float TitleFadeStartSeconds = 0.35f;

		private const float TitleFadeDurationSeconds = 1.1f;

		private const float SubtitleFadeStartSeconds = 1.65f;

		private const float SubtitleFadeDurationSeconds = 1.35f;

		private const float CopyFadeOutStartSeconds = 6.15f;

		private const float CopyFadeOutDurationSeconds = 0.75f;

		private const float BlackoutFadeOutStartSeconds = 7.1f;

		private const float BlackoutFadeOutDurationSeconds = 0.9f;

		private static readonly string[] Lines = new string[4] { "you're supposed to find it not sell it...", "guess they prefer money over sanity...", "back to square 1...", "you needed that..." };

		private static NeedleLossCinematic instance;

		private Image blackout;

		private CanvasGroup titleGroup;

		private CanvasGroup subtitleGroup;

		private TMP_Text title;

		private TMP_Text subtitle;

		private float startedAt = float.NegativeInfinity;

		public static void Show(string playerName, int lineIndex)
		{
			Ensure().Begin(playerName, lineIndex);
		}

		public static void ShowPoppedGoose(string playerName)
		{
			NeedleLossCinematic needleLossCinematic = Ensure();
			needleLossCinematic.Begin(playerName, 0);
			needleLossCinematic.title.text = (string.IsNullOrWhiteSpace(playerName) ? "Someone" : playerName.Trim()) + " popped the goose.";
			needleLossCinematic.subtitle.text = "That was the one you were supposed to keep. Run lost.";
		}

		public static void ForceHide()
		{
			if (!(instance == null))
			{
				instance.startedAt = float.NegativeInfinity;
				instance.gameObject.SetActive(value: false);
				NeedlePolishPresentation.EndNeedleSold();
			}
		}

		private static NeedleLossCinematic Ensure()
		{
			if (instance != null)
			{
				return instance;
			}
			GameObject obj = new GameObject("Needle Sold Loss Cinematic");
			Object.DontDestroyOnLoad(obj);
			instance = obj.AddComponent<NeedleLossCinematic>();
			instance.Build();
			return instance;
		}

		private void Build()
		{
			Canvas canvas = base.gameObject.AddComponent<Canvas>();
			canvas.renderMode = RenderMode.ScreenSpaceOverlay;
			canvas.sortingOrder = 32760;
			CanvasScaler canvasScaler = base.gameObject.AddComponent<CanvasScaler>();
			canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
			canvasScaler.matchWidthOrHeight = 0.5f;
			CanvasGroup canvasGroup = base.gameObject.AddComponent<CanvasGroup>();
			canvasGroup.blocksRaycasts = true;
			canvasGroup.interactable = true;
			GameObject gameObject = new GameObject("Blackout", typeof(RectTransform), typeof(Image));
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			RectTransform obj = (RectTransform)gameObject.transform;
			obj.anchorMin = Vector2.zero;
			obj.anchorMax = Vector2.one;
			obj.offsetMin = Vector2.zero;
			obj.offsetMax = Vector2.zero;
			blackout = gameObject.GetComponent<Image>();
			blackout.color = Color.clear;
			GameObject gameObject2 = new GameObject("Loss Copy", typeof(RectTransform));
			gameObject2.transform.SetParent(base.transform, worldPositionStays: false);
			RectTransform obj2 = (RectTransform)gameObject2.transform;
			obj2.anchorMin = new Vector2(0.12f, 0.3f);
			obj2.anchorMax = new Vector2(0.88f, 0.7f);
			obj2.offsetMin = Vector2.zero;
			obj2.offsetMax = Vector2.zero;
			title = CreateText(gameObject2.transform, "Seller", 58f, FontStyles.Bold);
			titleGroup = title.gameObject.AddComponent<CanvasGroup>();
			RectTransform rectTransform = title.rectTransform;
			rectTransform.anchorMin = new Vector2(0f, 0.48f);
			rectTransform.anchorMax = new Vector2(1f, 0.82f);
			subtitle = CreateText(gameObject2.transform, "Consequence", 31f, FontStyles.Normal);
			subtitleGroup = subtitle.gameObject.AddComponent<CanvasGroup>();
			RectTransform rectTransform2 = subtitle.rectTransform;
			rectTransform2.anchorMin = new Vector2(0f, 0.18f);
			rectTransform2.anchorMax = new Vector2(1f, 0.52f);
			base.gameObject.SetActive(value: false);
		}

		private static TMP_Text CreateText(Transform parent, string name, float size, FontStyles style)
		{
			GameObject obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
			obj.transform.SetParent(parent, worldPositionStays: false);
			RectTransform obj2 = (RectTransform)obj.transform;
			obj2.offsetMin = Vector2.zero;
			obj2.offsetMax = Vector2.zero;
			TextMeshProUGUI component = obj.GetComponent<TextMeshProUGUI>();
			component.alignment = TextAlignmentOptions.Center;
			component.fontSize = size;
			component.fontStyle = style;
			component.color = Color.white;
			component.raycastTarget = false;
			component.enableWordWrapping = true;
			return component;
		}

		private void Begin(string playerName, int lineIndex)
		{
			base.gameObject.SetActive(value: true);
			string text = (string.IsNullOrWhiteSpace(playerName) ? "Someone" : playerName.Trim());
			title.text = text + " sold the needle,";
			subtitle.text = Lines[Mathf.Clamp(lineIndex, 0, Lines.Length - 1)];
			blackout.color = Color.black;
			titleGroup.alpha = 0f;
			subtitleGroup.alpha = 0f;
			startedAt = Time.unscaledTime;
			NeedlePolishPresentation.BeginNeedleSold((Camera.main != null) ? Camera.main.transform.position : Vector3.zero);
		}

		private void Update()
		{
			if (float.IsFinite(startedAt))
			{
				float num = Time.unscaledTime - startedAt;
				float value = ((num < 7.1f) ? 1f : (1f - Smooth01((num - 7.1f) / 0.9f)));
				blackout.color = new Color(0f, 0f, 0f, Mathf.Clamp01(value));
				float num2 = ((num < 6.15f) ? 1f : (1f - Smooth01((num - 6.15f) / 0.75f)));
				float num3 = Smooth01((num - 0.35f) / 1.1f);
				float num4 = Smooth01((num - 1.65f) / 1.35f);
				titleGroup.alpha = Mathf.Clamp01(num3 * num2);
				subtitleGroup.alpha = Mathf.Clamp01(num4 * num2);
				if (!(num < 8f))
				{
					startedAt = float.NegativeInfinity;
					base.gameObject.SetActive(value: false);
					NeedlePolishPresentation.EndNeedleSold();
				}
			}
		}

		private static float Smooth01(float value)
		{
			value = Mathf.Clamp01(value);
			return value * value * (3f - 2f * value);
		}
	}
}
