using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class PhysicalCompletionLeaderboard : MonoBehaviour
	{
		public const float RefreshInterval = 60f;

		private const int RowCount = 10;

		private HaystackDirector director;

		private SteamLeaderboardService service;

		[SerializeField]
		private TMP_Text title;

		[SerializeField]
		private TMP_Text category;

		[SerializeField]
		private TMP_Text status;

		[SerializeField]
		private TMP_Text ownRank;

		[SerializeField]
		private TMP_Text[] names = new TMP_Text[10];

		[SerializeField]
		private TMP_Text[] times = new TMP_Text[10];

		private LeaderboardGameMode mode;

		private int crew;

		private bool multi;

		private bool legacy;

		private bool royale;

		private float nextQuery;

		private float nextDisplay;

		private readonly List<SteamLeaderboardService.Entry> visibleEntries = new List<SteamLeaderboardService.Entry>();

		private LeaderboardGameMode BoardMode
		{
			get
			{
				LeaderboardGameMode leaderboardGameMode = mode;
				if (leaderboardGameMode != LeaderboardGameMode.Campaign && leaderboardGameMode != LeaderboardGameMode.FreePlay)
				{
					return mode;
				}
				if (!legacy)
				{
					return LeaderboardGameMode.Campaign;
				}
				return LeaderboardGameMode.Legacy;
			}
		}

		internal static Color LocalRowColor => ProductionCanvasView.RevampLocal;

		public static PhysicalCompletionLeaderboard Create(HaystackDirector director, Transform van)
		{
			PhysicalCompletionLeaderboard[] array = UnityEngine.Object.FindObjectsByType<PhysicalCompletionLeaderboard>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			foreach (PhysicalCompletionLeaderboard physicalCompletionLeaderboard in array)
			{
				if (physicalCompletionLeaderboard.gameObject.scene == director.gameObject.scene)
				{
					physicalCompletionLeaderboard.director = director;
					physicalCompletionLeaderboard.RefreshRowLayout();
					physicalCompletionLeaderboard.gameObject.SetActive(value: true);
					physicalCompletionLeaderboard.nextQuery = 0f;
					return physicalCompletionLeaderboard;
				}
			}
			GameObject obj = new GameObject("Completion Leaderboard");
			obj.transform.SetParent(director.transform, worldPositionStays: false);
			Vector3 vector = van.TransformPoint(-6.3f, 0f, 1.5f);
			if (HaystackDirector.TrySampleRescueTerrain(vector, out var ground, requireFlat: false))
			{
				vector = ground;
			}
			Vector3 vector2 = Vector3.ProjectOnPlane(director.DomeCenterWorld - vector, Vector3.up);
			obj.transform.SetPositionAndRotation(vector, (vector2.sqrMagnitude > 0.001f) ? Quaternion.LookRotation(-vector2) : van.rotation);
			PhysicalCompletionLeaderboard physicalCompletionLeaderboard2 = obj.AddComponent<PhysicalCompletionLeaderboard>();
			physicalCompletionLeaderboard2.director = director;
			NeedleCollectionBoard.BuildFrame(obj.transform);
			physicalCompletionLeaderboard2.title = physicalCompletionLeaderboard2.Label("Title", 0f, 2f, 2.02f, 0.11f);
			physicalCompletionLeaderboard2.category = physicalCompletionLeaderboard2.Label("Mode and crew", 0f, 1.83f, 2.02f, 0.065f);
			physicalCompletionLeaderboard2.status = physicalCompletionLeaderboard2.Label("Status", 0f, 1.35f, 1.94f, 0.072f);
			physicalCompletionLeaderboard2.status.rectTransform.sizeDelta = new Vector2(1.94f, 0.58f);
			physicalCompletionLeaderboard2.RefreshRowLayout();
			physicalCompletionLeaderboard2.Render();
			return physicalCompletionLeaderboard2;
		}

		public void RefreshRowLayout()
		{
			if (ownRank == null)
			{
				ownRank = Label("Your rank", 0f, 0.985f, 1.94f, 0.052f);
			}
			Array.Resize(ref names, 10);
			Array.Resize(ref times, 10);
			for (int i = 0; i < 10; i++)
			{
				float y = 1.72f - (float)i * 0.07f;
				if (names[i] == null)
				{
					names[i] = Label("Player " + i, -0.31f, y, 1.34f, 0.052f);
				}
				if (times[i] == null)
				{
					times[i] = Label("Time " + i, 0.72f, y, 0.51f, 0.052f);
				}
				ConfigureRow(names[i], -0.31f, y, 1.34f, TextAlignmentOptions.Left);
				ConfigureRow(times[i], 0.72f, y, 0.51f, TextAlignmentOptions.Right);
			}
			if (Application.isPlaying && CampBoardModel.Attach(base.transform, "leaderboard_board") != null)
			{
				CampBoardModel.HideFrame(base.transform);
			}
			Render();
		}

		private static void ConfigureRow(TMP_Text label, float x, float y, float width, TextAlignmentOptions alignment)
		{
			label.rectTransform.localPosition = new Vector3(x, y, -0.076f);
			label.rectTransform.sizeDelta = new Vector2(width, 0.075f);
			float fontSize = (label.fontSizeMax = 0.52f);
			label.fontSize = fontSize;
			label.fontSizeMin = 0.44f;
			label.enableAutoSizing = true;
			label.alignment = alignment;
			label.richText = false;
			label.textWrappingMode = TextWrappingModes.NoWrap;
			label.overflowMode = TextOverflowModes.Ellipsis;
		}

		private TMP_Text Label(string name, float x, float y, float width, float font)
		{
			return NeedleCollectionBoard.CreateLabel(base.transform, name, new Vector3(x, y, -0.076f), new Vector2(width, 0.13f), font);
		}

		private void Update()
		{
			if (director == null || !director.IsSpawned || Time.unscaledTime < nextDisplay)
			{
				return;
			}
			nextDisplay = Time.unscaledTime + 1f;
			if (royale != RoyaleSession.IsActive)
			{
				royale = RoyaleSession.IsActive;
				nextQuery = 0f;
			}
			LeaderboardGameMode leaderboardGameMode = (director.IsNeedleStack ? LeaderboardGameMode.NeedleStack : (director.IsCompetitive ? LeaderboardGameMode.Competitive : (director.IsImpossible ? LeaderboardGameMode.Impossible : (director.IsEndless ? LeaderboardGameMode.Endless : (director.IsFreePlay ? LeaderboardGameMode.FreePlay : ((!director.UsesPhysicsPile) ? LeaderboardGameMode.Legacy : LeaderboardGameMode.Campaign))))));
			legacy = !director.UsesPhysicsPile;
			int num = NeedleHaystackPlayerScale.NormalizeSelectableSize(director.TargetPlayerCount);
			if (mode != leaderboardGameMode || crew != num || multi != director.HasMultipleHaystacks)
			{
				mode = leaderboardGameMode;
				crew = num;
				multi = director.HasMultipleHaystacks;
				nextQuery = 0f;
			}
			if (service == null)
			{
				service = SteamLeaderboardService.FindOrCreate();
				if (service != null)
				{
					service.Changed += Render;
					nextQuery = 0f;
				}
			}
			if (service != null && Time.unscaledTime >= nextQuery)
			{
				nextQuery = Time.unscaledTime + 60f;
				if (royale)
				{
					service.RefreshRoyaleWinsBoard();
				}
				else
				{
					service.RefreshWorldHayBoard(BoardMode, crew, multi);
				}
			}
			Render();
		}

		private void Render()
		{
			if (title == null)
			{
				return;
			}
			if (royale)
			{
				RenderRoyaleWins();
				return;
			}
			bool flag = mode == LeaderboardGameMode.NeedleStack;
			title.text = GameLocalization.Text(flag ? "Most needles collected" : "Most hay collected");
			string text = ((mode == LeaderboardGameMode.FreePlay) ? "Free Play" : ((mode == LeaderboardGameMode.Impossible) ? "Impossible Mode" : mode.ToString()));
			LeaderboardGameMode leaderboardGameMode = (flag ? mode : ModeLeaderboardPolicy.ModeOf(mode == LeaderboardGameMode.Competitive, mode == LeaderboardGameMode.Impossible, multi, legacy, mode == LeaderboardGameMode.Endless));
			string text2 = GameLocalization.Text(((leaderboardGameMode == LeaderboardGameMode.MultiHaystacks) | flag) ? ModeLeaderboardPolicy.Title(leaderboardGameMode) : text);
			if (leaderboardGameMode == LeaderboardGameMode.Legacy && mode != LeaderboardGameMode.Legacy)
			{
				text2 = GameLocalization.Text(ModeLeaderboardPolicy.Title(leaderboardGameMode)) + "  •  " + text2;
			}
			category.text = (ModeLeaderboardPolicy.SplitsBySize(leaderboardGameMode, LeaderboardMetric.Hay) ? (text2 + "  •  " + GameLocalization.Text(NeedleHaystackPlayerScale.DisplayName(crew))) : text2);
			List<SteamLeaderboardService.Entry> entries = VisibleEntries((service != null) ? service.WorldHayBoardEntries(BoardMode, crew, multi) : null);
			int rank = ((service != null) ? service.WorldHayBoardRank(BoardMode, crew, multi) : 0);
			string message = ((service != null) ? service.WorldHayBoardStatus(BoardMode, crew, multi) : "Steam leaderboard is waiting for Steam");
			if (flag)
			{
				ShowBoardRows(entries, rank, message, "No needle collection totals have been posted yet.");
			}
			else
			{
				ShowRows(entries, rank, message);
			}
		}

		private void RenderRoyaleWins()
		{
			title.text = GameLocalization.Text("Most wins");
			category.text = GameLocalization.Text(ModeLeaderboardPolicy.Title(LeaderboardGameMode.Royale));
			List<SteamLeaderboardService.Entry> entries = VisibleEntries((service != null) ? service.RoyaleWinsEntries : null);
			int rank = ((service != null) ? service.RoyaleWinsRank : 0);
			string message = ((service != null) ? service.RoyaleWinsStatus : "Steam leaderboard is waiting for Steam");
			ShowBoardRows(entries, rank, message, "No wins yet.");
		}

		internal void ShowRows(IReadOnlyList<SteamLeaderboardService.Entry> entries, int rank, string message)
		{
			ShowBoardRows(entries, rank, message, "No hay collection totals have been posted yet.");
		}

		internal void ShowBoardRows(IReadOnlyList<SteamLeaderboardService.Entry> entries, int rank, string message, string empty)
		{
			int num = entries?.Count ?? 0;
			for (int i = 0; i < num; i++)
			{
				if (entries[i].IsLocal && entries[i].Rank > 0)
				{
					rank = entries[i].Rank;
					break;
				}
			}
			if (ownRank != null)
			{
				ownRank.text = GameLocalization.Format("Your rank: {0}", (rank > 0) ? ("#" + rank.ToString("N0")) : ((rank < 0) ? GameLocalization.Text("Not ranked") : "—"));
			}
			status.gameObject.SetActive(num == 0);
			if (num == 0)
			{
				status.text = GameLocalization.Text((message == "Ready") ? empty : message);
			}
			for (int j = 0; j < 10; j++)
			{
				bool flag = j < num;
				names[j].gameObject.SetActive(flag);
				times[j].gameObject.SetActive(flag);
				if (flag)
				{
					SteamLeaderboardService.Entry entry = entries[j];
					int num2 = ((entry.Rank > 0) ? entry.Rank : (j + 1));
					names[j].text = num2.ToString("N0") + ". " + RowName(entry.PlayerName);
					times[j].text = entry.Score.ToString("N0");
					TMP_Text obj = names[j];
					Color color = (times[j].color = (entry.IsLocal ? LocalRowColor : Color.white));
					obj.color = color;
				}
			}
		}

		internal static string RowName(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return string.Empty;
			}
			StringBuilder stringBuilder = new StringBuilder(name.Length);
			foreach (char c in name)
			{
				stringBuilder.Append((char.IsControl(c) || c == '\u2028' || c == '\u2029') ? ' ' : c);
			}
			return stringBuilder.ToString().Trim();
		}

		private List<SteamLeaderboardService.Entry> VisibleEntries(IReadOnlyList<SteamLeaderboardService.Entry> entries)
		{
			visibleEntries.Clear();
			if (entries != null)
			{
				foreach (SteamLeaderboardService.Entry entry in entries)
				{
					if (IsPlausibleHayTotal(entry.Score))
					{
						visibleEntries.Add(entry);
					}
				}
			}
			return visibleEntries;
		}

		internal static bool IsPlausibleHayTotal(long total)
		{
			return total > 0;
		}

		private void OnDestroy()
		{
			if (service != null)
			{
				service.Changed -= Render;
			}
		}
	}
}
