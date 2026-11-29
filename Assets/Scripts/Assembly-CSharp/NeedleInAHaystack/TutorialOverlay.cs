using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	internal sealed class TutorialOverlay : MonoBehaviour
	{
		private sealed class Callout
		{
			public RectTransform Ring;

			public RectTransform Badge;

			public Image RingImage;

			public TMP_Text BadgeText;

			public CanvasGroup Group;
		}

		private const float CardWidth = 600f;

		private const float SideCardWidth = 380f;

		private const float CardTop = 70f;

		private const float CardPadding = 24f;

		private const float GameplayCardScale = 0.65f;

		private static readonly Vector2 GameplayCardCorner = new Vector2(18f, -138f);

		private const float BadgeSize = 34f;

		private static readonly Color TitleWhite = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue);

		private static readonly Color BodyText = new Color32(232, 236, 240, byte.MaxValue);

		private static readonly Color StepMuted = new Color32(170, 184, 198, byte.MaxValue);

		private static readonly Color HighlightGold = new Color32(byte.MaxValue, 214, 110, byte.MaxValue);

		private static TutorialOverlay instance;

		private RectTransform root;

		private RectTransform card;

		private CanvasGroup cardGroup;

		private TMP_Text stepLabel;

		private TMP_Text titleLabel;

		private TMP_Text bodyLabel;

		private TMP_Text notesLabel;

		private TMP_Text footerLabel;

		private readonly List<Callout> callouts = new List<Callout>();

		private readonly List<string> notes = new List<string>();

		private int calloutsUsed;

		private Sprite panelSprite;

		private Sprite outlineSprite;

		private Material panelMaterial;

		private Color panelColor;

		private TMP_Text titleStyle;

		private TMP_Text bodyStyle;

		private string shownTitle;

		private string shownBody;

		private string shownNotes = string.Empty;

		private float cardVisible;

		private float cardTarget;

		private float stepChangedAt = -10f;

		private bool besideMenu;

		internal static TutorialOverlay Ensure(ProductionCanvasView style)
		{
			if (instance != null)
			{
				return instance;
			}
			if (style == null || !style.TryGetTutorialStyle(out var panel, out var outline, out var material, out var color, out var title, out var body))
			{
				return null;
			}
			GameObject gameObject = new GameObject("Tutorial overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
			UnityEngine.Object.DontDestroyOnLoad(gameObject);
			Canvas component = gameObject.GetComponent<Canvas>();
			component.renderMode = RenderMode.ScreenSpaceOverlay;
			component.sortingOrder = 1850;
			CanvasScaler component2 = gameObject.GetComponent<CanvasScaler>();
			CanvasScaler component3 = style.Canvas.GetComponent<CanvasScaler>();
			component2.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			component2.referenceResolution = component3.referenceResolution;
			component2.screenMatchMode = component3.screenMatchMode;
			component2.matchWidthOrHeight = component3.matchWidthOrHeight;
			instance = gameObject.AddComponent<TutorialOverlay>();
			instance.panelSprite = panel;
			instance.outlineSprite = outline;
			instance.panelMaterial = material;
			instance.panelColor = color;
			instance.titleStyle = title;
			instance.bodyStyle = body;
			instance.root = (RectTransform)gameObject.transform;
			instance.BuildCard();
			return instance;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatic()
		{
			instance = null;
		}

		internal static void HideAll()
		{
			if (!(instance == null))
			{
				instance.cardTarget = 0f;
				instance.BeginHighlights();
				instance.EndHighlights();
			}
		}

		internal void ShowStep(string step, string title, string body, bool menuOpen = false)
		{
			if (RoyaleSession.IsActive)
			{
				HideStep();
				return;
			}
			cardTarget = 1f;
			if (besideMenu != menuOpen)
			{
				besideMenu = menuOpen;
				LayoutCard();
			}
			if (!(shownTitle == title) || !(shownBody == body) || !(stepLabel.text == step))
			{
				bool num = shownTitle != title || shownBody != body;
				shownTitle = title;
				shownBody = body;
				stepLabel.text = step;
				titleLabel.text = title;
				bodyLabel.text = body;
				if (num)
				{
					stepChangedAt = Time.unscaledTime;
					GameplayEventSfx.PlayUiHover();
				}
				LayoutCard();
			}
		}

		internal void HideStep()
		{
			cardTarget = 0f;
		}

		internal void BeginHighlights()
		{
			calloutsUsed = 0;
			notes.Clear();
		}

		internal void Note(string text)
		{
			if (!string.IsNullOrEmpty(text))
			{
				notes.Add(text);
			}
		}

		internal void SetFooter(string text)
		{
			if (text == null)
			{
				text = string.Empty;
			}
			if (!(footerLabel.text == text))
			{
				footerLabel.text = text;
				LayoutCard();
			}
		}

		internal void Highlight(RectTransform target, string text, bool primary)
		{
			if (target == null || !target.gameObject.activeInHierarchy)
			{
				return;
			}
			if (calloutsUsed == callouts.Count)
			{
				callouts.Add(BuildCallout());
			}
			Callout callout = callouts[calloutsUsed++];
			Vector3[] array = new Vector3[4];
			target.GetWorldCorners(array);
			Canvas componentInParent = target.GetComponentInParent<Canvas>();
			Camera cam = ((componentInParent != null && componentInParent.renderMode != RenderMode.ScreenSpaceOverlay) ? componentInParent.worldCamera : null);
			Vector2 vector = Vector2.positiveInfinity;
			Vector2 vector2 = Vector2.negativeInfinity;
			Vector3[] array2 = array;
			foreach (Vector3 worldPoint in array2)
			{
				Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(cam, worldPoint);
				RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screenPoint, null, out var localPoint);
				vector = Vector2.Min(vector, localPoint);
				vector2 = Vector2.Max(vector2, localPoint);
			}
			float num = (primary ? (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.2f)) : 0f);
			float num2 = 6f + num * 3f;
			callout.Ring.anchoredPosition = (vector + vector2) * 0.5f;
			callout.Ring.sizeDelta = vector2 - vector + Vector2.one * num2 * 2f;
			callout.RingImage.color = (primary ? Color.Lerp(new Color(1f, 0.83f, 0.38f, 0.8f), new Color(1f, 0.93f, 0.66f, 1f), num) : new Color(1f, 0.9f, 0.6f, 0.75f));
			bool flag = !string.IsNullOrEmpty(text);
			callout.Badge.gameObject.SetActive(flag);
			if (flag)
			{
				notes.Add(text);
				string text2 = notes.Count.ToString();
				if (callout.BadgeText.text != text2)
				{
					callout.BadgeText.text = text2;
				}
				callout.Badge.anchoredPosition = new Vector2(vector.x - num2, vector2.y + num2);
			}
			callout.Group.alpha = Mathf.MoveTowards(callout.Group.alpha, 1f, Time.unscaledDeltaTime * 5f);
		}

		internal void EndHighlights()
		{
			for (int i = calloutsUsed; i < callouts.Count; i++)
			{
				callouts[i].Group.alpha = 0f;
			}
			string text = BuildNotes();
			if (!(text == shownNotes))
			{
				shownNotes = text;
				notesLabel.text = text;
				LayoutCard();
			}
		}

		private string BuildNotes()
		{
			if (notes.Count == 0)
			{
				return string.Empty;
			}
			StringBuilder stringBuilder = new StringBuilder();
			for (int i = 0; i < notes.Count; i++)
			{
				if (i > 0)
				{
					stringBuilder.Append('\n');
				}
				stringBuilder.Append("<color=#FFD66E><b>").Append(i + 1).Append("</b></color>  ")
					.Append(notes[i]);
			}
			return stringBuilder.ToString();
		}

		private void Update()
		{
			cardVisible = Mathf.MoveTowards(cardVisible, cardTarget, Time.unscaledDeltaTime * 4f);
			float num = Mathf.SmoothStep(0f, 1f, cardVisible);
			cardGroup.alpha = num;
			float num2 = Mathf.Clamp01(1f - (Time.unscaledTime - stepChangedAt) / 0.35f);
			float y = (1f - num) * 24f - Mathf.Sin(num2 * MathF.PI) * 6f;
			card.anchoredPosition = (besideMenu ? new Vector2(40f, y) : (GameplayCardCorner + new Vector2(0f, y)));
			card.localScale = Vector3.one * ((besideMenu ? 1f : 0.65f) * (1f + Mathf.Sin(num2 * MathF.PI) * 0.025f));
		}

		private void BuildCard()
		{
			card = Panel(root, "Tutorial card", new Vector2(600f, 150f));
			RectTransform rectTransform = card;
			Vector2 anchorMin = (card.anchorMax = new Vector2(0f, 1f));
			rectTransform.anchorMin = anchorMin;
			card.pivot = new Vector2(0f, 1f);
			cardGroup = card.gameObject.AddComponent<CanvasGroup>();
			cardGroup.alpha = 0f;
			cardGroup.blocksRaycasts = false;
			cardGroup.interactable = false;
			stepLabel = Text(card, "Step", bodyStyle, 18f, StepMuted);
			titleLabel = Text(card, "Title", titleStyle, 32f, TitleWhite);
			bodyLabel = Text(card, "Body", bodyStyle, 22f, BodyText);
			notesLabel = Text(card, "Highlighted controls", bodyStyle, 21f, BodyText);
			notesLabel.richText = true;
			footerLabel = Text(card, "Skip hint", bodyStyle, 26f, TitleWhite);
			footerLabel.richText = true;
			footerLabel.alignment = TextAlignmentOptions.TopLeft;
			footerLabel.text = string.Empty;
			TMP_Text tMP_Text = stepLabel;
			TMP_Text tMP_Text2 = titleLabel;
			TMP_Text tMP_Text3 = bodyLabel;
			TextAlignmentOptions textAlignmentOptions = (notesLabel.alignment = TextAlignmentOptions.TopLeft);
			TextAlignmentOptions textAlignmentOptions3 = (tMP_Text3.alignment = textAlignmentOptions);
			TextAlignmentOptions alignment = (tMP_Text2.alignment = textAlignmentOptions3);
			tMP_Text.alignment = alignment;
			TMP_Text tMP_Text4 = bodyLabel;
			float lineSpacing = (notesLabel.lineSpacing = -4f);
			tMP_Text4.lineSpacing = lineSpacing;
		}

		private void LayoutCard()
		{
			float num = (besideMenu ? 380f : 600f);
			RectTransform rectTransform = card;
			Vector2 anchorMin = (card.anchorMax = (besideMenu ? new Vector2(0f, 0.5f) : new Vector2(0f, 1f)));
			rectTransform.anchorMin = anchorMin;
			card.pivot = (besideMenu ? new Vector2(0f, 0.5f) : new Vector2(0f, 1f));
			float width = num - 48f;
			float y = -20f;
			Place(stepLabel, ref y, Mathf.Max(22f, stepLabel.GetPreferredValues(stepLabel.text, width, 0f).y), width);
			y -= 2f;
			Place(titleLabel, ref y, Mathf.Max(36f, titleLabel.GetPreferredValues(titleLabel.text, width, 0f).y), width);
			y -= 6f;
			Place(bodyLabel, ref y, Mathf.Max(28f, bodyLabel.GetPreferredValues(bodyLabel.text, width, 0f).y), width);
			bool flag = !string.IsNullOrEmpty(notesLabel.text);
			notesLabel.gameObject.SetActive(flag);
			if (flag)
			{
				y -= 12f;
				Place(notesLabel, ref y, notesLabel.GetPreferredValues(notesLabel.text, width, 0f).y, width);
			}
			bool flag2 = !string.IsNullOrEmpty(footerLabel.text);
			footerLabel.gameObject.SetActive(flag2);
			if (flag2)
			{
				y -= 10f;
				Place(footerLabel, ref y, Mathf.Max(22f, footerLabel.GetPreferredValues(footerLabel.text, width, 0f).y), width);
			}
			card.sizeDelta = new Vector2(num, 0f - y + 24f - 4f);
		}

		private static void Place(TMP_Text label, ref float y, float height, float width)
		{
			RectTransform rectTransform = label.rectTransform;
			Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0f, 1f));
			rectTransform.anchorMin = anchorMin;
			rectTransform.pivot = new Vector2(0f, 1f);
			rectTransform.anchoredPosition = new Vector2(24f, y);
			rectTransform.sizeDelta = new Vector2(width, height);
			y -= height;
		}

		private Callout BuildCallout()
		{
			Callout callout = new Callout();
			GameObject gameObject = new GameObject("Tutorial highlight", typeof(RectTransform), typeof(CanvasGroup));
			RectTransform rectTransform = (RectTransform)gameObject.transform;
			rectTransform.SetParent(root, worldPositionStays: false);
			rectTransform.anchorMin = Vector2.zero;
			rectTransform.anchorMax = Vector2.one;
			Vector2 offsetMin = (rectTransform.offsetMax = Vector2.zero);
			rectTransform.offsetMin = offsetMin;
			callout.Group = gameObject.GetComponent<CanvasGroup>();
			callout.Group.alpha = 0f;
			callout.Group.blocksRaycasts = false;
			callout.Group.interactable = false;
			callout.Ring = (RectTransform)new GameObject("Ring", typeof(RectTransform), typeof(Image)).transform;
			callout.Ring.SetParent(rectTransform, worldPositionStays: false);
			callout.RingImage = callout.Ring.GetComponent<Image>();
			callout.RingImage.sprite = outlineSprite;
			callout.RingImage.type = Image.Type.Sliced;
			callout.RingImage.raycastTarget = false;
			callout.Badge = Panel(rectTransform, "Badge", new Vector2(34f, 34f));
			callout.Badge.GetChild(0).GetComponent<Image>().color = HighlightGold;
			callout.BadgeText = Text(callout.Badge, "Number", titleStyle, 22f, HighlightGold);
			RectTransform rectTransform2 = callout.BadgeText.rectTransform;
			rectTransform2.anchorMin = Vector2.zero;
			rectTransform2.anchorMax = Vector2.one;
			offsetMin = (rectTransform2.offsetMax = Vector2.zero);
			rectTransform2.offsetMin = offsetMin;
			return callout;
		}

		private RectTransform Panel(Transform parent, string name, Vector2 size)
		{
			RectTransform rectTransform = (RectTransform)new GameObject(name, typeof(RectTransform), typeof(Image)).transform;
			rectTransform.SetParent(parent, worldPositionStays: false);
			Vector2 vector = (rectTransform.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (rectTransform.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			rectTransform.sizeDelta = size;
			Image component = rectTransform.GetComponent<Image>();
			component.sprite = panelSprite;
			component.type = Image.Type.Sliced;
			component.material = panelMaterial;
			component.color = panelColor;
			component.raycastTarget = false;
			RectTransform obj = (RectTransform)new GameObject("Border", typeof(RectTransform), typeof(Image)).transform;
			obj.SetParent(rectTransform, worldPositionStays: false);
			obj.anchorMin = Vector2.zero;
			obj.anchorMax = Vector2.one;
			anchorMin = (obj.offsetMax = Vector2.zero);
			obj.offsetMin = anchorMin;
			Image component2 = obj.GetComponent<Image>();
			component2.sprite = outlineSprite;
			component2.type = Image.Type.Sliced;
			component2.raycastTarget = false;
			component2.color = new Color(1f, 1f, 1f, 0.85f);
			return rectTransform;
		}

		private static TMP_Text Text(Transform parent, string name, TMP_Text style, float size, Color color)
		{
			RectTransform obj = (RectTransform)new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).transform;
			obj.SetParent(parent, worldPositionStays: false);
			TextMeshProUGUI component = obj.GetComponent<TextMeshProUGUI>();
			component.font = style.font;
			component.fontSharedMaterial = style.fontSharedMaterial;
			component.fontSize = size;
			component.color = color;
			component.alignment = TextAlignmentOptions.Center;
			component.textWrappingMode = TextWrappingModes.Normal;
			component.raycastTarget = false;
			component.richText = false;
			GameLocalization.KeepOriginal(component);
			return component;
		}
	}
}
