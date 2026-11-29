using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class VanHayLeaderboardDisplay : MonoBehaviour
	{
		private struct PlayerRow
		{
			public ulong ClientId;

			public string Name;

			public int Collected;
		}

		private sealed class RowView
		{
			public RectTransform Root;

			public Image Background;

			public TMP_Text Label;

			public TMP_Text Direction;

			public ulong ClientId;

			public string Name;

			public int Collected;

			public int Rank = -1;

			public bool IsLocal;

			public bool Bound;

			public float MotionElapsed;

			public float MotionFromY;

			public float MotionToY;

			public int RankDirection;

			public bool IsAnimating => RankDirection != 0;
		}

		private const float RefreshInterval = 0.18f;

		private const float RankSettleDuration = 0.34f;

		private const float RowStep = 64f;

		private const int MaximumVisiblePlayers = 6;

		private static readonly Color NormalRowColor = new Color(0.93f, 0.96f, 0.91f, 1f);

		private static readonly Color LocalRowColor = new Color(1f, 0.9f, 0.58f, 1f);

		private static readonly Color RankUpTint = new Color(1f, 0.79f, 0.22f, 1f);

		private static readonly Color RankDownTint = new Color(0.58f, 0.82f, 0.92f, 1f);

		private static readonly Color LocalHighlight = new Color(1f, 0.69f, 0.12f, 0.12f);

		private static readonly Comparison<PlayerRow> SortRows = CompareRows;

		private readonly List<PlayerRow> rows = new List<PlayerRow>(6);

		private readonly StringBuilder textBuilder = new StringBuilder(128);

		private readonly RowView[] rowViews = new RowView[6];

		private readonly bool[] rowUsed = new bool[6];

		private HaystackDirector director;

		private TMP_FontAsset headingFont;

		private TMP_FontAsset bodyFont;

		private TMP_Text waitingLabel;

		private Transform visualRoot;

		private RectTransform rowStack;

		private float refreshAt;

		public void Configure(HaystackDirector source, Transform screen)
		{
			director = source;
			EnsureVisual(screen);
			RefreshRows();
		}

		private void Update()
		{
			AnimateRankChanges(Time.unscaledDeltaTime);
			if (!(director == null) && !(Time.unscaledTime < refreshAt))
			{
				refreshAt = Time.unscaledTime + 0.18f;
				RefreshRows();
			}
		}

		private void EnsureVisual(Transform screen)
		{
			if (visualRoot != null || screen == null)
			{
				return;
			}
			headingFont = Resources.Load<TMP_FontAsset>("Main Display SDF") ?? TMP_Settings.defaultFontAsset;
			bodyFont = headingFont;
			Transform transform = ((screen.parent != null) ? screen.parent : base.transform);
			visualRoot = transform.Find("Hay Collection Leaderboard");
			if (visualRoot != null)
			{
				TMP_Text tMP_Text = visualRoot.Find("Crew Rows")?.GetComponent<TMP_Text>();
				if (tMP_Text != null)
				{
					tMP_Text.gameObject.SetActive(value: false);
				}
				EnsureRowStack();
				return;
			}
			GameObject gameObject = new GameObject("Hay Collection Leaderboard", typeof(RectTransform), typeof(Canvas));
			visualRoot = gameObject.transform;
			visualRoot.SetParent(transform, worldPositionStays: false);
			float num = Mathf.Abs(screen.localScale.z) * 0.5f + 0.008f;
			visualRoot.localPosition = screen.localPosition - Vector3.forward * num;
			visualRoot.localRotation = screen.localRotation;
			visualRoot.localScale = Vector3.one * 0.001f;
			Canvas component = gameObject.GetComponent<Canvas>();
			component.renderMode = RenderMode.WorldSpace;
			component.sortingOrder = 24;
			component.GetComponent<RectTransform>().sizeDelta = new Vector2(1100f, 650f);
			GameObject obj = new GameObject("Screen Background", typeof(RectTransform));
			obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
			Image image = obj.AddComponent<Image>();
			image.color = new Color(0.025f, 0.055f, 0.045f, 0.985f);
			image.raycastTarget = false;
			Stretch(image.rectTransform, 0f);
			TMP_Text tMP_Text2 = CreateText(gameObject.transform, "Title", "HAY COLLECTED", 64f, FontStyles.Bold, TextAlignmentOptions.Center);
			RectTransform rectTransform = tMP_Text2.rectTransform;
			rectTransform.anchorMin = new Vector2(0.06f, 0.76f);
			rectTransform.anchorMax = new Vector2(0.94f, 0.96f);
			rectTransform.offsetMin = Vector2.zero;
			rectTransform.offsetMax = Vector2.zero;
			tMP_Text2.color = new Color(1f, 0.79f, 0.22f, 1f);
			if (headingFont != null)
			{
				tMP_Text2.font = headingFont;
			}
			EnsureRowStack();
		}

		private void EnsureRowStack()
		{
			if (!(visualRoot == null) && !(rowStack != null))
			{
				Transform transform = visualRoot.Find("Crew Row Stack");
				if (transform != null)
				{
					rowStack = transform as RectTransform;
				}
				if (rowStack == null)
				{
					GameObject gameObject = new GameObject("Crew Row Stack", typeof(RectTransform));
					rowStack = gameObject.GetComponent<RectTransform>();
					rowStack.SetParent(visualRoot, worldPositionStays: false);
					rowStack.anchorMin = new Vector2(0.075f, 0.055f);
					rowStack.anchorMax = new Vector2(0.925f, 0.73f);
					rowStack.offsetMin = Vector2.zero;
					rowStack.offsetMax = Vector2.zero;
				}
				waitingLabel = CreateText(rowStack, "Waiting For Crew", "WAITING FOR CREW", 43f, FontStyles.Bold, TextAlignmentOptions.TopLeft);
				Stretch(waitingLabel.rectTransform, 0f);
				waitingLabel.color = NormalRowColor;
				if (headingFont != null)
				{
					waitingLabel.font = headingFont;
				}
				for (int i = 0; i < 6; i++)
				{
					rowViews[i] = CreateRow(i);
				}
			}
		}

		private RowView CreateRow(int index)
		{
			GameObject gameObject = new GameObject($"Crew Row {index + 1}", typeof(RectTransform));
			RectTransform component = gameObject.GetComponent<RectTransform>();
			component.SetParent(rowStack, worldPositionStays: false);
			component.anchorMin = new Vector2(0f, 1f);
			component.anchorMax = new Vector2(1f, 1f);
			component.pivot = new Vector2(0.5f, 1f);
			component.anchoredPosition = new Vector2(0f, RankY(index));
			component.sizeDelta = new Vector2(0f, 58f);
			GameObject obj = new GameObject("Local Highlight", typeof(RectTransform));
			obj.transform.SetParent(component, worldPositionStays: false);
			Image image = obj.AddComponent<Image>();
			image.raycastTarget = false;
			image.color = Color.clear;
			Stretch(image.rectTransform, 1f);
			TMP_Text tMP_Text = CreateText(component, "Player And Hay", string.Empty, 36f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
			tMP_Text.rectTransform.anchorMin = new Vector2(0.025f, 0f);
			tMP_Text.rectTransform.anchorMax = new Vector2(0.91f, 1f);
			tMP_Text.rectTransform.offsetMin = Vector2.zero;
			tMP_Text.rectTransform.offsetMax = Vector2.zero;
			tMP_Text.color = NormalRowColor;
			if (bodyFont != null)
			{
				tMP_Text.font = bodyFont;
			}
			TMP_Text tMP_Text2 = CreateText(component, "Rank Direction", "↑", 24f, FontStyles.Bold, TextAlignmentOptions.Center);
			tMP_Text2.rectTransform.anchorMin = new Vector2(0.92f, 0f);
			tMP_Text2.rectTransform.anchorMax = Vector2.one;
			tMP_Text2.rectTransform.offsetMin = Vector2.zero;
			tMP_Text2.rectTransform.offsetMax = Vector2.zero;
			if (headingFont != null)
			{
				tMP_Text2.font = headingFont;
			}
			tMP_Text2.gameObject.SetActive(value: false);
			gameObject.SetActive(value: false);
			return new RowView
			{
				Root = component,
				Background = image,
				Label = tMP_Text,
				Direction = tMP_Text2
			};
		}

		private void RefreshRows()
		{
			if (rowStack == null || director == null)
			{
				return;
			}
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.IsListening)
			{
				SetWaiting(visible: true);
				HideAllRows();
				return;
			}
			rows.Clear();
			foreach (ulong connectedClientsId in singleton.ConnectedClientsIds)
			{
				string text = null;
				if (singleton.ConnectedClients.TryGetValue(connectedClientsId, out var value) && value.PlayerObject != null && value.PlayerObject.TryGetComponent<NetworkPlayerNameTag>(out var component))
				{
					text = component.DisplayName;
				}
				rows.Add(new PlayerRow
				{
					ClientId = connectedClientsId,
					Name = text,
					Collected = director.GetCollectedHayPieces(connectedClientsId)
				});
			}
			rows.Sort(SortRows);
			int num = Mathf.Min(rows.Count, 6);
			SetWaiting(num == 0);
			Array.Clear(rowUsed, 0, rowUsed.Length);
			ulong localClientId = singleton.LocalClientId;
			for (int i = 0; i < num; i++)
			{
				PlayerRow player = rows[i];
				int num2 = FindOrClaimRow(player.ClientId);
				rowUsed[num2] = true;
				UpdateRow(rowViews[num2], player, i, player.ClientId == localClientId);
			}
			for (int j = 0; j < 6; j++)
			{
				if (!rowUsed[j])
				{
					ReleaseRow(rowViews[j]);
				}
			}
		}

		private int FindOrClaimRow(ulong clientId)
		{
			for (int i = 0; i < 6; i++)
			{
				if (rowViews[i].Bound && rowViews[i].ClientId == clientId)
				{
					return i;
				}
			}
			for (int j = 0; j < 6; j++)
			{
				if (!rowViews[j].Bound)
				{
					return j;
				}
			}
			return 5;
		}

		private void UpdateRow(RowView view, PlayerRow player, int rank, bool isLocal)
		{
			bool num = !view.Bound || view.ClientId != player.ClientId;
			int rank2 = view.Rank;
			if (num)
			{
				view.Bound = true;
				view.ClientId = player.ClientId;
				view.Root.anchoredPosition = new Vector2(0f, RankY(rank));
				view.MotionFromY = (view.MotionToY = RankY(rank));
				view.RankDirection = 0;
				view.Direction.gameObject.SetActive(value: false);
			}
			else if (rank2 != rank)
			{
				BeginRankMotion(view, rank2, rank);
			}
			bool num2 = num || view.Rank != rank || view.Collected != player.Collected || !string.Equals(view.Name, player.Name, StringComparison.Ordinal) || view.IsLocal != isLocal;
			view.Rank = rank;
			view.Collected = player.Collected;
			view.Name = player.Name;
			view.IsLocal = isLocal;
			if (num2)
			{
				SetRowText(view);
			}
			Color color = (isLocal ? LocalHighlight : Color.clear);
			if (view.Background.color != color)
			{
				view.Background.color = color;
			}
			if (!view.IsAnimating)
			{
				Color color2 = (isLocal ? LocalRowColor : NormalRowColor);
				if (view.Label.color != color2)
				{
					view.Label.color = color2;
				}
			}
			if (!view.Root.gameObject.activeSelf)
			{
				view.Root.gameObject.SetActive(value: true);
			}
		}

		private void SetRowText(RowView view)
		{
			textBuilder.Clear();
			textBuilder.Append(view.Rank + 1).Append(".  ").Append(ShortenName(view.Name).ToUpperInvariant())
				.Append("    <color=#FFD24A>");
			textBuilder.Append(EconomyDisplay.Hay(view.Collected));
			textBuilder.Append(" HAY</color>");
			if (view.IsLocal)
			{
				textBuilder.Append("  <size=65%>YOU</size>");
			}
			string text = textBuilder.ToString();
			if (!string.Equals(view.Label.text, text, StringComparison.Ordinal))
			{
				view.Label.text = text;
			}
		}

		private static void BeginRankMotion(RowView view, int previousRank, int newRank)
		{
			view.MotionElapsed = 0f;
			view.MotionFromY = view.Root.anchoredPosition.y;
			view.MotionToY = RankY(newRank);
			view.RankDirection = ((previousRank > newRank) ? 1 : (-1));
			view.Direction.text = ((view.RankDirection > 0) ? "↑" : "↓");
			view.Direction.color = ((view.RankDirection > 0) ? RankUpTint : RankDownTint);
			if (!view.Direction.gameObject.activeSelf)
			{
				view.Direction.gameObject.SetActive(value: true);
			}
		}

		private void AnimateRankChanges(float deltaTime)
		{
			if (rowStack == null || deltaTime <= 0f)
			{
				return;
			}
			for (int i = 0; i < 6; i++)
			{
				RowView rowView = rowViews[i];
				if (rowView != null && rowView.Bound && rowView.IsAnimating)
				{
					rowView.MotionElapsed += deltaTime;
					float num = Mathf.Clamp01(rowView.MotionElapsed / 0.34f);
					float t = EaseOutCubic(num);
					Vector2 anchoredPosition = rowView.Root.anchoredPosition;
					anchoredPosition.y = Mathf.LerpUnclamped(rowView.MotionFromY, rowView.MotionToY, t);
					rowView.Root.anchoredPosition = anchoredPosition;
					Color color = (rowView.IsLocal ? LocalRowColor : NormalRowColor);
					Color a = ((rowView.RankDirection > 0) ? RankUpTint : RankDownTint);
					rowView.Label.color = Color.Lerp(a, color, t);
					rowView.Direction.alpha = 1f - num;
					if (!(num < 1f))
					{
						rowView.RankDirection = 0;
						rowView.Root.anchoredPosition = new Vector2(anchoredPosition.x, rowView.MotionToY);
						rowView.Label.color = color;
						rowView.Direction.gameObject.SetActive(value: false);
					}
				}
			}
		}

		private void ReleaseRow(RowView view)
		{
			if (view != null && view.Bound)
			{
				view.Bound = false;
				view.Name = null;
				view.Rank = -1;
				view.RankDirection = 0;
				view.Direction.gameObject.SetActive(value: false);
				if (view.Root.gameObject.activeSelf)
				{
					view.Root.gameObject.SetActive(value: false);
				}
			}
		}

		private void HideAllRows()
		{
			for (int i = 0; i < 6; i++)
			{
				ReleaseRow(rowViews[i]);
			}
		}

		private void SetWaiting(bool visible)
		{
			if (waitingLabel != null && waitingLabel.gameObject.activeSelf != visible)
			{
				waitingLabel.gameObject.SetActive(visible);
			}
		}

		private static int CompareRows(PlayerRow left, PlayerRow right)
		{
			int num = right.Collected.CompareTo(left.Collected);
			if (num == 0)
			{
				return left.ClientId.CompareTo(right.ClientId);
			}
			return num;
		}

		private static float RankY(int rank)
		{
			return (float)(-rank) * 64f;
		}

		private static float EaseOutCubic(float progress)
		{
			float num = 1f - Mathf.Clamp01(progress);
			return 1f - num * num * num;
		}

		private static TMP_Text CreateText(Transform parent, string objectName, string value, float fontSize, FontStyles style, TextAlignmentOptions alignment)
		{
			GameObject obj = new GameObject(objectName, typeof(RectTransform));
			obj.transform.SetParent(parent, worldPositionStays: false);
			TextMeshProUGUI textMeshProUGUI = obj.AddComponent<TextMeshProUGUI>();
			textMeshProUGUI.text = value;
			textMeshProUGUI.fontSize = fontSize;
			textMeshProUGUI.fontStyle = style;
			textMeshProUGUI.alignment = alignment;
			textMeshProUGUI.textWrappingMode = TextWrappingModes.NoWrap;
			textMeshProUGUI.overflowMode = TextOverflowModes.Ellipsis;
			textMeshProUGUI.raycastTarget = false;
			if (TMP_Settings.defaultFontAsset != null)
			{
				textMeshProUGUI.font = TMP_Settings.defaultFontAsset;
			}
			return textMeshProUGUI;
		}

		private static void Stretch(RectTransform rect, float inset)
		{
			rect.anchorMin = Vector2.zero;
			rect.anchorMax = Vector2.one;
			rect.offsetMin = new Vector2(inset, inset);
			rect.offsetMax = new Vector2(0f - inset, 0f - inset);
		}

		private static string ShortenName(string value)
		{
			if (string.IsNullOrWhiteSpace(value))
			{
				return "CREW";
			}
			value = value.Trim();
			if (value.Length > 18)
			{
				return value.Substring(0, 18);
			}
			return value;
		}

		private static TMP_FontAsset ResolveGameFont(string preferredName, TMP_FontAsset fallback)
		{
			TMP_FontAsset[] array = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
			foreach (TMP_FontAsset tMP_FontAsset in array)
			{
				if (tMP_FontAsset != null && tMP_FontAsset.name.StartsWith(preferredName, StringComparison.OrdinalIgnoreCase))
				{
					return tMP_FontAsset;
				}
			}
			return fallback;
		}
	}
}
