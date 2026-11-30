using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	internal sealed class StreamerKeysPanel : MonoBehaviour
	{
		private const float CardWidth = 560f;

		private const float CardPadding = 24f;

		private const float CardScale = 0.8f;

		private static readonly Vector2 CardCorner = new Vector2(18f, 0f);

		private static readonly Color TitleWhite = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue);

		private static readonly Color BodyText = new Color32(232, 236, 240, byte.MaxValue);

		private static readonly Color KeyGold = new Color32(byte.MaxValue, 214, 110, byte.MaxValue);

		private static readonly Color ReceivedGreen = new Color32(140, 245, 154, byte.MaxValue);

		private const float ReceivedFlashSeconds = 1.2f;

		private static StreamerKeysPanel instance;

		private static bool open;

		private static readonly float[] receivedAt = new float[35];

		private RectTransform card;

		private CanvasGroup cardGroup;

		private TMP_Text titleLabel;

		private TMP_Text bodyLabel;

		private TMP_Text footerLabel;

		private Sprite panelSprite;

		private Sprite outlineSprite;

		private Material panelMaterial;

		private Color panelColor;

		private TMP_Text titleStyle;

		private TMP_Text bodyStyle;

		private string shownBody;

		private string shownFooter;

		private string shownTitle;

		private float visible;

		private float target;

		private float nextRefresh;

		internal static bool IsOpen => open;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatic()
		{
			instance = null;
			open = false;
			for (int i = 0; i < receivedAt.Length; i++)
			{
				receivedAt[i] = -100f;
			}
		}

		internal static void Toggle()
		{
			open = !open;
		}

		internal static void NoteReceived(int key)
		{
			if (key >= 0 && key < receivedAt.Length)
			{
				receivedAt[key] = Time.unscaledTime;
				if (instance != null)
				{
					instance.nextRefresh = 0f;
				}
			}
		}

		private static bool Lit(int key)
		{
			return Time.unscaledTime - receivedAt[key] < 1.2f;
		}

		internal static void Hide()
		{
			open = false;
			if (instance != null)
			{
				instance.target = 0f;
			}
		}

		internal static void Present(ProductionCanvasView style, LocalStreamerKeyBindings keys, bool allowed, Func<string, string> keyName)
		{
			if ((open || !(instance == null)) && (!(instance == null) || !((instance = Create(style)) == null)))
			{
				instance.target = ((open & allowed) ? 1f : 0f);
				if (open)
				{
					instance.Show(keys ?? LocalStreamerKeyBindings.CreateDefaults(), keyName);
				}
			}
		}

		private static StreamerKeysPanel Create(ProductionCanvasView style)
		{
			if (style == null || !style.TryGetTutorialStyle(out var panel, out var outline, out var material, out var color, out var title, out var body))
			{
				return null;
			}
			GameObject gameObject = new GameObject("Streamer keys panel", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
			UnityEngine.Object.DontDestroyOnLoad(gameObject);
			Canvas component = gameObject.GetComponent<Canvas>();
			component.renderMode = RenderMode.ScreenSpaceOverlay;
			component.sortingOrder = 1790;
			CanvasScaler component2 = gameObject.GetComponent<CanvasScaler>();
			CanvasScaler component3 = style.Canvas.GetComponent<CanvasScaler>();
			component2.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			component2.referenceResolution = component3.referenceResolution;
			component2.screenMatchMode = component3.screenMatchMode;
			component2.matchWidthOrHeight = component3.matchWidthOrHeight;
			StreamerKeysPanel streamerKeysPanel = gameObject.AddComponent<StreamerKeysPanel>();
			streamerKeysPanel.panelSprite = panel;
			streamerKeysPanel.outlineSprite = outline;
			streamerKeysPanel.panelMaterial = material;
			streamerKeysPanel.panelColor = color;
			streamerKeysPanel.titleStyle = title;
			streamerKeysPanel.bodyStyle = body;
			streamerKeysPanel.BuildCard((RectTransform)gameObject.transform);
			return streamerKeysPanel;
		}

		private void Show(LocalStreamerKeyBindings keys, Func<string, string> keyName)
		{
			if (shownBody != null && Time.unscaledTime < nextRefresh)
			{
				return;
			}
			bool flag = false;
			for (int i = 0; i < 35; i++)
			{
				flag |= i != 24 && Lit(i);
			}
			nextRefresh = Time.unscaledTime + (flag ? 0.1f : 0.5f);
			string text = GameLocalization.Text("Interactive Streamer Mode");
			StringBuilder stringBuilder = new StringBuilder();
			float noUpgradesSeconds = LocalStreamerEffectSettings.Host.noUpgradesSeconds;
			for (int j = 0; j < 35; j++)
			{
				if (j == 24 || string.IsNullOrWhiteSpace(keys.Get(j)))
				{
					continue;
				}
				string value;
				if (j < 24)
				{
					value = StreamerEffects.LocalizedName((StreamerEffect)j, noUpgradesSeconds);
				}
				else
				{
					LocalStreamerExtraEvent localStreamerExtraEvent = keys.ExtraEvent(j);
					if (localStreamerExtraEvent == null || !localStreamerExtraEvent.InUse)
					{
						continue;
					}
					value = ExtraEventLine(localStreamerExtraEvent, noUpgradesSeconds);
				}
				if (stringBuilder.Length > 0)
				{
					stringBuilder.Append('\n');
				}
				string text2 = (Lit(j) ? ColorUtility.ToHtmlStringRGB(ReceivedGreen) : null);
				stringBuilder.Append("<color=#").Append(text2 ?? "FFD66E").Append("><b>")
					.Append(keyName(keys.Get(j)))
					.Append("</b></color>   ");
				if (text2 != null)
				{
					stringBuilder.Append("<color=#").Append(text2).Append('>');
				}
				stringBuilder.Append(value);
				if (text2 != null)
				{
					stringBuilder.Append("</color>");
				}
			}
			string text3 = stringBuilder.ToString();
			string text4 = GameLocalization.Format("Press {0} to hide the streamer keys.", keyName(keys.Get(24)));
			if (!(text3 == shownBody) || !(text4 == shownFooter) || !(text == shownTitle))
			{
				shownBody = text3;
				shownFooter = text4;
				shownTitle = text;
				titleLabel.text = text;
				bodyLabel.text = text3;
				footerLabel.text = text4;
				LayoutCard();
			}
		}

		internal static string ExtraEventLine(LocalStreamerExtraEvent extra, float lockSeconds)
		{
			StreamerEffect streamerEffect = (StreamerEffect)extra.effect;
			string text = StreamerEffects.LocalizedName(streamerEffect, (streamerEffect == StreamerEffect.NoUpgrades) ? ((float)extra.amount) : lockSeconds);
			if (!LocalStreamerEffectSettings.HasAmount(streamerEffect) || streamerEffect == StreamerEffect.NoUpgrades)
			{
				return text;
			}
			return GameLocalization.Format("{0} ({1})", text, ExtraAmountText(streamerEffect, extra.amount));
		}

		internal static string ExtraAmountText(StreamerEffect effect, int amount)
		{
			switch (effect)
			{
			case StreamerEffect.AddHay:
			case StreamerEffect.RemoveHay:
				return (amount <= 0) ? GameLocalization.Text("Auto") : amount.ToString("N0", GameLocalization.Culture);
			case StreamerEffect.AddMoney:
			case StreamerEffect.RemoveMoney:
				return (amount <= 0) ? GameLocalization.Text("Auto") : ("$" + amount.ToString("N0", GameLocalization.Culture));
			case StreamerEffect.SaveHaystack:
				return "x" + Mathf.Max(1, amount).ToString(GameLocalization.Culture);
			default:
				return GameLocalization.Format("{0} seconds", amount);
			}
		}

		private void Update()
		{
			visible = Mathf.MoveTowards(visible, target, Time.unscaledDeltaTime * 4f);
			float num = Mathf.SmoothStep(0f, 1f, visible);
			cardGroup.alpha = num;
			card.anchoredPosition = CardCorner + new Vector2((0f - (1f - num)) * 24f, 0f);
		}

		private void BuildCard(RectTransform root)
		{
			card = (RectTransform)new GameObject("Streamer keys card", typeof(RectTransform), typeof(Image)).transform;
			card.SetParent(root, worldPositionStays: false);
			RectTransform rectTransform = card;
			Vector2 anchorMin = (card.anchorMax = new Vector2(0f, 0.5f));
			rectTransform.anchorMin = anchorMin;
			card.pivot = new Vector2(0f, 0.5f);
			card.localScale = Vector3.one * 0.8f;
			Image component = card.GetComponent<Image>();
			component.sprite = panelSprite;
			component.type = Image.Type.Sliced;
			component.material = panelMaterial;
			component.color = panelColor;
			component.raycastTarget = false;
			RectTransform obj = (RectTransform)new GameObject("Border", typeof(RectTransform), typeof(Image)).transform;
			obj.SetParent(card, worldPositionStays: false);
			obj.anchorMin = Vector2.zero;
			obj.anchorMax = Vector2.one;
			anchorMin = (obj.offsetMax = Vector2.zero);
			obj.offsetMin = anchorMin;
			Image component2 = obj.GetComponent<Image>();
			component2.sprite = outlineSprite;
			component2.type = Image.Type.Sliced;
			component2.raycastTarget = false;
			component2.color = new Color(1f, 1f, 1f, 0.85f);
			cardGroup = card.gameObject.AddComponent<CanvasGroup>();
			cardGroup.alpha = 0f;
			cardGroup.blocksRaycasts = false;
			cardGroup.interactable = false;
			titleLabel = Text(card, "Title", titleStyle, 32f, TitleWhite);
			bodyLabel = Text(card, "Keys", bodyStyle, 22f, BodyText);
			bodyLabel.richText = true;
			bodyLabel.lineSpacing = 4f;
			footerLabel = Text(card, "Hide hint", bodyStyle, 20f, KeyGold);
		}

		private void LayoutCard()
		{
			float width = 512f;
			float y = -20f;
			Place(titleLabel, ref y, Mathf.Max(36f, titleLabel.GetPreferredValues(titleLabel.text, width, 0f).y), width);
			y -= 10f;
			Place(bodyLabel, ref y, bodyLabel.GetPreferredValues(bodyLabel.text, width, 0f).y, width);
			y -= 12f;
			Place(footerLabel, ref y, Mathf.Max(24f, footerLabel.GetPreferredValues(footerLabel.text, width, 0f).y), width);
			card.sizeDelta = new Vector2(560f, 0f - y + 24f - 4f);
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

		private static TMP_Text Text(Transform parent, string name, TMP_Text style, float size, Color color)
		{
			RectTransform obj = (RectTransform)new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).transform;
			obj.SetParent(parent, worldPositionStays: false);
			TextMeshProUGUI component = obj.GetComponent<TextMeshProUGUI>();
			component.font = style.font;
			component.fontSharedMaterial = style.fontSharedMaterial;
			component.fontSize = size;
			component.color = color;
			component.alignment = TextAlignmentOptions.TopLeft;
			component.textWrappingMode = TextWrappingModes.Normal;
			component.raycastTarget = false;
			component.richText = false;
			GameLocalization.KeepOriginal(component);
			return component;
		}

		private void OnDestroy()
		{
			if (instance == this)
			{
				instance = null;
			}
		}
	}
}
