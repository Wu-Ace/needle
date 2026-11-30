using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class RoyaleHud : MonoBehaviour
	{
		internal static readonly Color Searching = Color.white;

		internal static readonly Color Down = new Color32(byte.MaxValue, 110, 85, byte.MaxValue);

		internal static readonly Color Winner = new Color32(242, 181, 74, byte.MaxValue);

		internal static readonly Color Money = new Color32(135, 206, 127, byte.MaxValue);

		private static readonly Color Muted = new Color32(201, 206, 211, byte.MaxValue);

		internal const string ScoreboardKey = "TAB";

		private const int ScoreboardRows = 50;

		private const float RowHeight = 30f;

		private const float ColumnWidth = 560f;

		private const float CardPadding = 26f;

		private const float HeaderHeight = 136f;

		private const float ColumnGap = 30f;

		private const float HayX = 228f;

		private const float HayWidth = 112f;

		private const float KillsX = 346f;

		private const float KillsWidth = 96f;

		private const float MoneyX = 448f;

		private const float MoneyWidth = 112f;

		private const float CornerIcon = 40f;

		private const float CornerStep = 50f;

		private const float CornerGap = 12f;

		private const float FlashSeconds = 3.2f;

		internal static bool ScoreboardForced;

		private ProductionCanvasView view;

		private CanvasGroup group;

		private TMP_Text clockText;

		private TMP_Text playersText;

		private GameObject clockLine;

		private TMP_Text headline;

		private TMP_Text countdown;

		private TMP_Text detail;

		private TMP_Text hint;

		private TMP_Text flash;

		private RectTransform card;

		private CanvasGroup cardGroup;

		private TMP_Text cardTitle;

		private TMP_Text cardSubtitle;

		private readonly List<(TMP_Text name, TMP_Text hay, TMP_Text kills, TMP_Text money)> headers = new List<(TMP_Text, TMP_Text, TMP_Text, TMP_Text)>();

		private readonly List<(TMP_Text name, TMP_Text hay, TMP_Text kills, TMP_Text money)> rows = new List<(TMP_Text, TMP_Text, TMP_Text, TMP_Text)>();

		private readonly List<RoyalePlayerEntry> sorted = new List<RoyalePlayerEntry>();

		private float flashStarted = -10f;

		private string shownClock;

		private string shownPlayers;

		private string shownHeadline;

		private string shownCountdown;

		private string shownDetail;

		private string shownHint;

		private float nextScoreboardRefresh;

		internal static RoyaleHud Create()
		{
			ProductionCanvasView productionCanvasView = Object.FindFirstObjectByType<ProductionCanvasView>(FindObjectsInactive.Include);
			GameObject gameObject = new GameObject("Needle Royale HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
			Object.DontDestroyOnLoad(gameObject);
			Canvas component = gameObject.GetComponent<Canvas>();
			component.renderMode = RenderMode.ScreenSpaceOverlay;
			component.sortingOrder = 1780;
			CanvasScaler component2 = gameObject.GetComponent<CanvasScaler>();
			CanvasScaler canvasScaler = ((productionCanvasView != null && productionCanvasView.Canvas != null) ? productionCanvasView.Canvas.GetComponent<CanvasScaler>() : null);
			component2.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			component2.referenceResolution = ((canvasScaler != null) ? canvasScaler.referenceResolution : new Vector2(1920f, 1080f));
			component2.screenMatchMode = ((canvasScaler != null) ? canvasScaler.screenMatchMode : CanvasScaler.ScreenMatchMode.MatchWidthOrHeight);
			component2.matchWidthOrHeight = ((canvasScaler != null) ? canvasScaler.matchWidthOrHeight : 0.5f);
			RoyaleHud royaleHud = gameObject.AddComponent<RoyaleHud>();
			royaleHud.view = productionCanvasView;
			royaleHud.Build((RectTransform)gameObject.transform);
			return royaleHud;
		}

		private void Build(RectTransform root)
		{
			group = root.gameObject.AddComponent<CanvasGroup>();
			group.blocksRaycasts = false;
			group.interactable = false;
			TMP_FontAsset mainFont = GameUiTypography.MainFont;
			clockLine = AddCornerLine(root, "Royale match clock", 0, mainFont, out clockText, out var icon);
			icon.sprite = global::RecoveryArt.LoadSprite("UI/MinimalIcons/SessionTimer");
			AddCornerLine(root, "Royale players", 1, mainFont, out playersText, out var icon2);
			MinimalUiIcons.Set(icon2, "RoyalePlayers");
			icon2.color = Color.white;
			headline = HudLabel(root, "Royale headline", mainFont, 34f, new Vector2(1200f, 46f), Color.white);
			countdown = HudLabel(root, "Royale countdown", mainFont, 56f, new Vector2(400f, 66f), Color.white);
			detail = HudLabel(root, "Royale own line", mainFont, 32f, new Vector2(1200f, 42f), Color.white);
			hint = HudLabel(root, "Royale keys", mainFont, 20f, new Vector2(1300f, 28f), Muted);
			flash = HudLabel(root, "Royale big word", mainFont, 76f, new Vector2(1400f, 116f), Color.white);
			RectTransform rectTransform = flash.rectTransform;
			Vector2 vector = (rectTransform.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (rectTransform.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			rectTransform.anchoredPosition = new Vector2(0f, 150f);
			flash.alpha = 0f;
			BuildScoreboard(root);
		}

		private static GameObject AddCornerLine(RectTransform root, string name, int line, TMP_FontAsset font, out TMP_Text label, out Image icon)
		{
			RectTransform rectTransform = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
			rectTransform.SetParent(root, worldPositionStays: false);
			Vector2 vector = (rectTransform.pivot = new Vector2(0f, 1f));
			Vector2 anchorMin = (rectTransform.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			rectTransform.anchoredPosition = new Vector2(30f, -24f - (float)line * 50f);
			rectTransform.sizeDelta = new Vector2(320f, 44f);
			icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
			RectTransform rectTransform2 = icon.rectTransform;
			rectTransform2.SetParent(rectTransform, worldPositionStays: false);
			vector = (rectTransform2.pivot = new Vector2(0f, 0.5f));
			anchorMin = (rectTransform2.anchorMax = vector);
			rectTransform2.anchorMin = anchorMin;
			rectTransform2.anchoredPosition = Vector2.zero;
			rectTransform2.sizeDelta = new Vector2(40f, 40f);
			icon.preserveAspect = true;
			icon.raycastTarget = false;
			icon.color = Color.white;
			HudOutline.Icon(icon);
			label = HudLabel(rectTransform, "Value", font, 38f, new Vector2(268f, 44f), Color.white);
			RectTransform rectTransform3 = label.rectTransform;
			vector = (rectTransform3.pivot = new Vector2(0f, 0.5f));
			anchorMin = (rectTransform3.anchorMax = vector);
			rectTransform3.anchorMin = anchorMin;
			rectTransform3.anchoredPosition = new Vector2(52f, 0f);
			label.alignment = TextAlignmentOptions.Left;
			return rectTransform.gameObject;
		}

		private static TMP_Text HudLabel(Transform parent, string name, TMP_FontAsset font, float size, Vector2 box, Color colour)
		{
			RectTransform obj = (RectTransform)new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).transform;
			obj.SetParent(parent, worldPositionStays: false);
			Vector2 anchorMin = (obj.anchorMax = new Vector2(0.5f, 1f));
			obj.anchorMin = anchorMin;
			obj.pivot = new Vector2(0.5f, 1f);
			obj.sizeDelta = box;
			TextMeshProUGUI component = obj.GetComponent<TextMeshProUGUI>();
			if (font != null)
			{
				component.font = font;
			}
			component.fontSize = size;
			component.enableAutoSizing = true;
			component.fontSizeMin = size * 0.7f;
			component.fontSizeMax = size;
			component.alignment = TextAlignmentOptions.Center;
			component.textWrappingMode = TextWrappingModes.NoWrap;
			component.raycastTarget = false;
			component.color = colour;
			component.text = string.Empty;
			GameLocalization.KeepOriginal(component);
			HudOutline.Text(component);
			return component;
		}

		private void BuildScoreboard(RectTransform root)
		{
			Sprite panel = null;
			Sprite outline = null;
			Material material = null;
			Color color = new Color(0f, 0f, 0f, 0.7f);
			TMP_Text title = null;
			TMP_Text body = null;
			if (view != null)
			{
				view.TryGetTutorialStyle(out panel, out outline, out material, out color, out title, out body);
			}
			card = (RectTransform)new GameObject("Royale scoreboard", typeof(RectTransform), typeof(Image)).transform;
			card.SetParent(root, worldPositionStays: false);
			RectTransform rectTransform = card;
			RectTransform rectTransform2 = card;
			Vector2 vector = (card.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (rectTransform2.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			Image component = card.GetComponent<Image>();
			component.sprite = panel;
			component.type = ((panel != null) ? Image.Type.Sliced : Image.Type.Simple);
			component.material = material;
			component.color = ((panel != null) ? color : new Color(0f, 0f, 0f, 0.72f));
			component.raycastTarget = false;
			if (outline != null)
			{
				RectTransform obj = (RectTransform)new GameObject("Border", typeof(RectTransform), typeof(Image)).transform;
				obj.SetParent(card, worldPositionStays: false);
				obj.anchorMin = Vector2.zero;
				obj.anchorMax = Vector2.one;
				anchorMin = (obj.offsetMax = Vector2.zero);
				obj.offsetMin = anchorMin;
				Image component2 = obj.GetComponent<Image>();
				component2.sprite = outline;
				component2.type = Image.Type.Sliced;
				component2.raycastTarget = false;
				component2.color = new Color(1f, 1f, 1f, 0.85f);
			}
			cardGroup = card.gameObject.AddComponent<CanvasGroup>();
			cardGroup.alpha = 0f;
			cardGroup.blocksRaycasts = false;
			cardGroup.interactable = false;
			cardTitle = CardLabel(card, "Title", title, 34f, Color.white, TextAlignmentOptions.TopLeft);
			cardSubtitle = CardLabel(card, "Subtitle", body, 22f, Muted, TextAlignmentOptions.TopLeft);
			for (int i = 0; i < 2; i++)
			{
				headers.Add((CardLabel(card, "Player heading " + i, body, 18f, Muted, TextAlignmentOptions.Left), CardLabel(card, "Hay heading " + i, body, 18f, Muted, TextAlignmentOptions.Right), CardLabel(card, "Kills heading " + i, body, 18f, Muted, TextAlignmentOptions.Right), CardLabel(card, "Money heading " + i, body, 18f, Muted, TextAlignmentOptions.Right)));
			}
			foreach (var header in headers)
			{
				TMP_Text[] array = new TMP_Text[4] { header.name, header.hay, header.kills, header.money };
				foreach (TMP_Text obj2 in array)
				{
					obj2.enableAutoSizing = true;
					obj2.fontSizeMin = 11f;
					obj2.fontSizeMax = 18f;
				}
			}
			for (int k = 0; k < 50; k++)
			{
				rows.Add((CardLabel(card, "Player " + k, body, 22f, Color.white, TextAlignmentOptions.Left), CardLabel(card, "Hay " + k, body, 22f, Color.white, TextAlignmentOptions.Right), CardLabel(card, "Knockouts " + k, body, 22f, Color.white, TextAlignmentOptions.Right), CardLabel(card, "Money " + k, body, 22f, Money, TextAlignmentOptions.Right)));
			}
			card.gameObject.SetActive(value: false);
		}

		private static TMP_Text CardLabel(Transform parent, string name, TMP_Text style, float size, Color colour, TextAlignmentOptions alignment)
		{
			RectTransform obj = (RectTransform)new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).transform;
			obj.SetParent(parent, worldPositionStays: false);
			Vector2 vector = (obj.pivot = new Vector2(0f, 1f));
			Vector2 anchorMin = (obj.anchorMax = vector);
			obj.anchorMin = anchorMin;
			TextMeshProUGUI component = obj.GetComponent<TextMeshProUGUI>();
			if (style != null)
			{
				component.font = style.font;
				component.fontSharedMaterial = style.fontSharedMaterial;
			}
			else if (GameUiTypography.MainFont != null)
			{
				component.font = GameUiTypography.MainFont;
			}
			component.fontSize = size;
			component.color = colour;
			component.alignment = alignment;
			component.textWrappingMode = TextWrappingModes.NoWrap;
			component.overflowMode = TextOverflowModes.Ellipsis;
			component.raycastTarget = false;
			component.richText = true;
			GameLocalization.KeepOriginal(component);
			return component;
		}

		internal void Flash(string text, Color colour)
		{
			if (!(flash == null))
			{
				flash.text = text;
				flash.color = colour;
				flashStarted = Time.unscaledTime;
			}
		}

		internal void Present(HaystackDirector director, RoyaleMatchState match, RoyalePlayerState state, RoyalePlayerEntry entry, double now)
		{
			bool flag = view == null || view.TutorialOverlayAllowed;
			group.alpha = (flag ? 1f : 0f);
			view?.SetRoyaleScoreboardHint(flag && match.PhaseValue != RoyalePhase.Victory, "TAB");
			if (!flag)
			{
				ShowScoreboard(shown: false, director, match);
				return;
			}
			NetworkList<RoyalePlayerEntry> royalePlayers = director.RoyalePlayers;
			ulong local = ((director.NetworkManager != null) ? director.NetworkManager.LocalClientId : ulong.MaxValue);
			string text = string.Empty;
			string value = string.Empty;
			string value2 = string.Empty;
			string own = string.Empty;
			string value3 = string.Empty;
			Color headlineColour = Color.white;
			Color ownColour = Searching;
			int num = 0;
			for (int i = 0; i < royalePlayers.Count; i++)
			{
				RoyalePlayerState stateValue = royalePlayers[i].StateValue;
				if (stateValue == RoyalePlayerState.Playing || stateValue == RoyalePlayerState.Winner)
				{
					num++;
				}
			}
			switch (match.PhaseValue)
			{
			case RoyalePhase.Warmup:
				value = GameLocalization.Format("Waiting for players ({0}/{1})", royalePlayers.Count, Mathf.Max(1, match.MinimumPlayers));
				num = royalePlayers.Count;
				break;
			case RoyalePhase.Countdown:
				value = GameLocalization.Text("Needle Royale starts in");
				value2 = RoyaleRules.Clock(match.PhaseEndsAt - now);
				if (!RoyaleRules.IsWatching(state))
				{
					own = GameLocalization.Text("Digging starts when the match begins");
				}
				num = royalePlayers.Count;
				break;
			case RoyalePhase.Playing:
				text = RoyaleRules.Elapsed(now - match.StartedAt);
				NeedleLines(director, match, local, now, out value, out headlineColour, out own, out ownColour);
				break;
			}
			if (RoyaleRules.IsWatching(state) && match.PhaseValue != RoyalePhase.Victory)
			{
				own = GameLocalization.Text("You play in the next match");
				ownColour = Muted;
				value3 = GameLocalization.Text("Fly with WASD, Space and Ctrl. Hold Shift to go faster.");
			}
			bool flag2 = text.Length > 0;
			if (clockLine.activeSelf != flag2)
			{
				clockLine.SetActive(flag2);
			}
			((RectTransform)playersText.transform.parent).anchoredPosition = new Vector2(30f, -24f - (flag2 ? 50f : 0f));
			Set(clockText, ref shownClock, text);
			Set(playersText, ref shownPlayers, num.ToString(GameLocalization.Culture));
			Set(headline, ref shownHeadline, value);
			headline.color = headlineColour;
			Set(countdown, ref shownCountdown, value2);
			Set(detail, ref shownDetail, own);
			detail.color = ownColour;
			Set(hint, ref shownHint, value3);
			float y = -24f;
			y = Stack(headline, y, 50f);
			y = Stack(countdown, y, 70f);
			y = Stack(detail, y, 46f);
			Stack(hint, y, 30f);
			float num2 = Time.unscaledTime - flashStarted;
			flash.alpha = ((num2 < 3.2f) ? (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.7600001f, 3.2f, num2))) : 0f);
			flash.rectTransform.localScale = Vector3.one * ((num2 < 0.18f) ? Mathf.Lerp(0.6f, 1.12f, num2 / 0.18f) : Mathf.Lerp(1.12f, 1f, Mathf.Clamp01((num2 - 0.18f) / 0.25f)));
			Keyboard current = Keyboard.current;
			Gamepad current2 = Gamepad.current;
			bool shown = ScoreboardForced || (current != null && current.tabKey.isPressed) || (current2?.selectButton.isPressed ?? false);
			ShowScoreboard(shown, director, match);
		}

		private static void NeedleLines(HaystackDirector director, RoyaleMatchState match, ulong local, double now, out string headline, out Color headlineColour, out string own, out Color ownColour)
		{
			headline = (own = string.Empty);
			headlineColour = Winner;
			ownColour = Winner;
			float holdSecondsOrDefault = match.HoldSecondsOrDefault;
			RoyaleNeedleState needleStateValue = match.NeedleStateValue;
			if (needleStateValue != RoyaleNeedleState.Loose && needleStateValue == RoyaleNeedleState.Held)
			{
				bool flag = match.NeedleHeldSince > 0.0;
				string text = Mathf.CeilToInt((float)RoyaleRules.HoldLeft(match.NeedleHeldSince, now, holdSecondsOrDefault)).ToString(GameLocalization.Culture);
				if (match.NeedleHolder == local)
				{
					own = (flag ? GameLocalization.Format("Hold the needle: {0}", text) : GameLocalization.Text("Take the needle in hand to win!"));
					return;
				}
				string text2 = NameOf(director, match.NeedleHolder);
				headline = (flag ? GameLocalization.Format("{0} has the needle: {1}", text2, text) : GameLocalization.Format("{0} has the needle!", text2));
			}
		}

		internal static string NameOf(HaystackDirector director, ulong client)
		{
			RoyalePlayerEntry entry;
			return GameLocalization.PlayerText((director.TryGetRoyaleEntry(client, out entry) && entry.Name.Length > 0) ? entry.Name.ToString() : "?");
		}

		private static float Stack(TMP_Text label, float y, float height)
		{
			if (string.IsNullOrEmpty(label.text))
			{
				return y;
			}
			RectTransform rectTransform = label.rectTransform;
			if (!Mathf.Approximately(rectTransform.anchoredPosition.y, y))
			{
				rectTransform.anchoredPosition = new Vector2(0f, y);
			}
			return y - height;
		}

		internal static string Caps(string source)
		{
			return GameLocalization.Text(source).ToUpper(GameLocalization.Culture);
		}

		private static void Set(TMP_Text label, ref string shown, string value)
		{
			if (value == null)
			{
				value = string.Empty;
			}
			if (!(shown == value))
			{
				shown = value;
				label.text = value;
			}
		}

		private void ShowScoreboard(bool shown, HaystackDirector director, RoyaleMatchState match)
		{
			if (card.gameObject.activeSelf != shown)
			{
				card.gameObject.SetActive(shown);
			}
			cardGroup.alpha = (shown ? 1f : 0f);
			if (!shown || Time.unscaledTime < nextScoreboardRefresh)
			{
				return;
			}
			nextScoreboardRefresh = Time.unscaledTime + 0.25f;
			sorted.Clear();
			NetworkList<RoyalePlayerEntry> royalePlayers = director.RoyalePlayers;
			for (int i = 0; i < royalePlayers.Count; i++)
			{
				sorted.Add(royalePlayers[i]);
			}
			sorted.Sort((RoyalePlayerEntry a, RoyalePlayerEntry b) => RoyaleRules.CompareForScoreboard(a.StateValue, a.Money, a.Kills, a.Name.ToString(), b.StateValue, b.Money, b.Kills, b.Name.ToString()));
			int num = ((sorted.Count <= 18) ? 1 : 2);
			int num2 = Mathf.Max(1, Mathf.CeilToInt((float)sorted.Count / (float)num));
			float num3 = 52f + (float)num * 560f + (float)(num - 1) * 30f;
			float y = 136f + (float)num2 * 30f + 26f;
			card.sizeDelta = new Vector2(num3, y);
			Place(cardTitle, new Vector2(26f, -22f), new Vector2(num3 - 52f, 44f));
			Place(cardSubtitle, new Vector2(26f, -66f), new Vector2(num3 - 52f, 30f));
			cardTitle.text = "Needle Royale";
			cardSubtitle.text = ((sorted.Count == 1) ? GameLocalization.Text("1 player") : GameLocalization.Format("{0} players", sorted.Count)) + ((match.PhaseValue == RoyalePhase.Playing) ? ("   " + RoyaleRules.Elapsed(director.RoyaleNow - match.StartedAt)) : string.Empty);
			for (int num4 = 0; num4 < headers.Count; num4++)
			{
				(TMP_Text, TMP_Text, TMP_Text, TMP_Text) row = headers[num4];
				bool flag = num4 < num;
				if (row.Item1.gameObject.activeSelf != flag)
				{
					row.Item1.gameObject.SetActive(flag);
					row.Item2.gameObject.SetActive(flag);
					row.Item3.gameObject.SetActive(flag);
					row.Item4.gameObject.SetActive(flag);
				}
				if (flag)
				{
					float x = 26f + (float)num4 * 590f;
					float y2 = -106f;
					PlaceRow(row, x, y2);
					row.Item1.text = GameLocalization.Text("Player");
					row.Item2.text = GameLocalization.Text("Hay");
					row.Item3.text = GameLocalization.Text("Knockouts");
					row.Item4.text = GameLocalization.Text("Money");
				}
			}
			ulong num5 = ((director.NetworkManager != null) ? director.NetworkManager.LocalClientId : ulong.MaxValue);
			for (int num6 = 0; num6 < rows.Count; num6++)
			{
				(TMP_Text, TMP_Text, TMP_Text, TMP_Text) row2 = rows[num6];
				bool flag2 = num6 < sorted.Count;
				if (row2.Item1.gameObject.activeSelf != flag2)
				{
					row2.Item1.gameObject.SetActive(flag2);
					row2.Item2.gameObject.SetActive(flag2);
					row2.Item3.gameObject.SetActive(flag2);
					row2.Item4.gameObject.SetActive(flag2);
				}
				if (flag2)
				{
					RoyalePlayerEntry royalePlayerEntry = sorted[num6];
					int num7 = num6 / num2;
					int num8 = num6 % num2;
					PlaceRow(row2, 26f + (float)num7 * 590f, -136f - (float)num8 * 30f);
					row2.Item1.text = GameLocalization.PlayerText(royalePlayerEntry.Name.ToString());
					TMP_Text item = row2.Item1;
					item.color = royalePlayerEntry.StateValue switch
					{
						RoyalePlayerState.Winner => Winner, 
						RoyalePlayerState.Down => Down, 
						RoyalePlayerState.Waiting => Muted, 
						_ => (royalePlayerEntry.ClientId == num5) ? ProductionCanvasView.RevampLocal : Color.white, 
					};
					row2.Item2.text = royalePlayerEntry.Hay.ToString("N0", GameLocalization.Culture);
					row2.Item3.text = royalePlayerEntry.Kills.ToString(GameLocalization.Culture);
					row2.Item4.text = "$" + EconomyDisplay.CompactMoney(royalePlayerEntry.Money);
				}
			}
		}

		private static void PlaceRow((TMP_Text name, TMP_Text hay, TMP_Text kills, TMP_Text money) row, float x, float y)
		{
			Place(row.name, new Vector2(x, y), new Vector2(220f, 30f));
			Place(row.hay, new Vector2(x + 228f, y), new Vector2(112f, 30f));
			Place(row.kills, new Vector2(x + 346f, y), new Vector2(96f, 30f));
			Place(row.money, new Vector2(x + 448f, y), new Vector2(112f, 30f));
		}

		private static void Place(TMP_Text label, Vector2 position, Vector2 size)
		{
			label.rectTransform.anchoredPosition = position;
			label.rectTransform.sizeDelta = size;
		}

		private void OnDestroy()
		{
			if (view != null)
			{
				view.HideRoyaleScoreboardHint();
			}
		}
	}
}
