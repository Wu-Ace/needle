using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NeedleInAHaystack.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class RoyaleVictoryOverlay : MonoBehaviour
	{
		private const float FadeSeconds = 0.65f;

		private const float DimAlpha = 0.62f;

		private const float MusicVolume = 0.7f;

		private Image blackout;

		private TMP_Text title;

		private TMP_Text subtitle;

		private TMP_Text wins;

		private const float WinsRereadSeconds = 5f;

		private const int WinsRows = 5;

		private float winsReadAt = -1f;

		private bool winsReread;

		private string shownWins;

		private SteamLeaderboardService board;

		private float nextWinsAt;

		private CanvasGroup group;

		private AudioSource music;

		private float shown;

		private ushort shownMatch = ushort.MaxValue;

		private string shownTitle;

		private string shownSubtitle;

		private SteamLeaderboardService Board
		{
			get
			{
				if (!(board != null))
				{
					return board = SteamLeaderboardService.FindOrCreate();
				}
				return board;
			}
		}

		internal static RoyaleVictoryOverlay Create()
		{
			GameObject gameObject = new GameObject("Needle Royale victory", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
			Object.DontDestroyOnLoad(gameObject);
			Canvas component = gameObject.GetComponent<Canvas>();
			component.renderMode = RenderMode.ScreenSpaceOverlay;
			component.sortingOrder = 32000;
			CanvasScaler component2 = gameObject.GetComponent<CanvasScaler>();
			component2.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			component2.referenceResolution = new Vector2(1920f, 1080f);
			component2.matchWidthOrHeight = 0.5f;
			RoyaleVictoryOverlay royaleVictoryOverlay = gameObject.AddComponent<RoyaleVictoryOverlay>();
			royaleVictoryOverlay.Build((RectTransform)gameObject.transform);
			return royaleVictoryOverlay;
		}

		private void Build(RectTransform root)
		{
			group = root.gameObject.AddComponent<CanvasGroup>();
			group.alpha = 0f;
			group.blocksRaycasts = false;
			group.interactable = false;
			blackout = new GameObject("Dim", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
			blackout.rectTransform.SetParent(root, worldPositionStays: false);
			blackout.rectTransform.anchorMin = Vector2.zero;
			blackout.rectTransform.anchorMax = Vector2.one;
			RectTransform rectTransform = blackout.rectTransform;
			Vector2 offsetMin = (blackout.rectTransform.offsetMax = Vector2.zero);
			rectTransform.offsetMin = offsetMin;
			blackout.color = new Color(0f, 0f, 0f, 0.62f);
			blackout.raycastTarget = false;
			ProductionCanvasView productionCanvasView = Object.FindFirstObjectByType<ProductionCanvasView>(FindObjectsInactive.Include);
			TMP_FontAsset font = ((productionCanvasView != null) ? productionCanvasView.MainMenuFont : TMP_Settings.defaultFontAsset);
			title = Label(root, "Winner", font, 58f, new Vector2(0.08f, 0.44f), new Vector2(0.92f, 0.68f));
			title.fontStyle = FontStyles.Bold;
			title.color = RoyaleHud.Winner;
			subtitle = Label(root, "Next match", font, 32f, new Vector2(0.08f, 0.34f), new Vector2(0.92f, 0.44f));
			wins = Label(root, "Most wins", font, 26f, new Vector2(0.3f, 0.1f), new Vector2(0.7f, 0.32f));
			wins.alignment = TextAlignmentOptions.Top;
			wins.enableAutoSizing = false;
			wins.gameObject.SetActive(value: false);
			music = root.gameObject.AddComponent<AudioSource>();
			music.playOnAwake = false;
			music.loop = false;
			music.spatialBlend = 0f;
			music.ignoreListenerPause = true;
		}

		private static TMP_Text Label(Transform parent, string name, TMP_FontAsset font, float size, Vector2 min, Vector2 max)
		{
			RectTransform obj = (RectTransform)new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).transform;
			obj.SetParent(parent, worldPositionStays: false);
			obj.anchorMin = min;
			obj.anchorMax = max;
			Vector2 offsetMin = (obj.offsetMax = Vector2.zero);
			obj.offsetMin = offsetMin;
			TextMeshProUGUI component = obj.GetComponent<TextMeshProUGUI>();
			if (font != null)
			{
				component.font = font;
			}
			component.fontSize = size;
			component.enableAutoSizing = true;
			component.fontSizeMin = size * 0.55f;
			component.fontSizeMax = size;
			component.alignment = TextAlignmentOptions.Center;
			component.raycastTarget = false;
			GameLocalization.KeepOriginal(component);
			HudOutline.Text(component);
			return component;
		}

		internal void Present(RoyaleMatchState match, ulong localClient, double now)
		{
			bool flag = match.PhaseValue == RoyalePhase.Victory;
			shown = Mathf.MoveTowards(shown, flag ? 1f : 0f, Time.unscaledDeltaTime / 0.65f);
			group.alpha = Mathf.SmoothStep(0f, 1f, shown);
			if (music != null && music.isPlaying)
			{
				music.volume = 0.7f * group.alpha;
			}
			if (!flag)
			{
				if (shown <= 0f && music != null && music.isPlaying)
				{
					music.Stop();
				}
				return;
			}
			if (shownMatch != match.Match)
			{
				shownMatch = match.Match;
				music.clip = global::RecoveryAudio.Resolve(Resources.Load<AudioClip>("Audio/Music/Mud and Mayhem2"));
				if (music.clip != null)
				{
					music.time = 0f;
					music.Play();
				}
				winsReadAt = Time.unscaledTime;
				winsReread = false;
				Board?.RefreshRoyaleWinsBoard();
			}
			if (!winsReread && winsReadAt >= 0f && Time.unscaledTime - winsReadAt >= 5f)
			{
				winsReread = true;
				Board?.RefreshRoyaleWinsBoard();
			}
			ShowWins();
			string text = match.WinnerName.ToString();
			string text2 = ((match.Winner == localClient) ? GameLocalization.Text("You win Needle Royale!") : GameLocalization.Format("{0} wins Needle Royale!", GameLocalization.PlayerText(string.IsNullOrWhiteSpace(text) ? "?" : text)));
			string text3 = GameLocalization.Format("Next match in {0}", RoyaleRules.Clock(match.PhaseEndsAt - now));
			if (text2 != shownTitle)
			{
				shownTitle = text2;
				title.text = text2;
			}
			if (text3 != shownSubtitle)
			{
				shownSubtitle = text3;
				subtitle.text = text3;
			}
		}

		private void ShowWins()
		{
			if (Time.unscaledTime < nextWinsAt)
			{
				return;
			}
			nextWinsAt = Time.unscaledTime + 0.5f;
			SteamLeaderboardService steamLeaderboardService = Board;
			IReadOnlyList<SteamLeaderboardService.Entry> readOnlyList = ((steamLeaderboardService != null) ? steamLeaderboardService.RoyaleWinsEntries : null);
			StringBuilder stringBuilder = new StringBuilder();
			int num = 0;
			if (readOnlyList != null)
			{
				foreach (SteamLeaderboardService.Entry item in readOnlyList)
				{
					if (item.Score > 0)
					{
						if (num == 0)
						{
							stringBuilder.Append("<b>").Append(GameLocalization.Text("Most wins")).Append("</b>");
						}
						string text = PhysicalCompletionLeaderboard.RowName(item.PlayerName);
						stringBuilder.Append('\n').Append((item.Rank > 0) ? item.Rank : (num + 1)).Append(". ")
							.Append(GameLocalization.PlayerText(string.IsNullOrEmpty(text) ? "?" : text))
							.Append("   ")
							.Append(item.Score.ToString("N0", CultureInfo.CurrentCulture));
						if (++num >= 5)
						{
							break;
						}
					}
				}
			}
			string text2 = stringBuilder.ToString();
			if (!(text2 == shownWins))
			{
				shownWins = text2;
				wins.text = text2;
				wins.gameObject.SetActive(num > 0);
			}
		}
	}
}
