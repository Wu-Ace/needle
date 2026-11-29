using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using NeedleInAHaystack.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-10000)]
	[DisallowMultipleComponent]
	public sealed partial class ProductionCanvasView : MonoBehaviour
	{
		private sealed class CrewRosterRow
		{
			public RectTransform Root;

			public TMP_Text Name;

			public Button Kick;

			public Image KickIcon;

			public ulong ClientId;

			public string DisplayName = string.Empty;
		}

		public readonly struct LeaderboardCard
		{
			public int Rank { get; }

			public string Name { get; }

			public string Score { get; }

			public bool IsLocal { get; }

			public LeaderboardCard(int rank, string name, string score, bool isLocal)
			{
				Rank = rank;
				Name = name;
				Score = score;
				IsLocal = isLocal;
			}
		}

		private sealed class LeaderboardCardView
		{
			public GameObject Root;

			public Image Border;

			public TMP_Text Rank;

			public TMP_Text Name;

			public TMP_Text Score;
		}

		[Serializable]
		public sealed class NamedButton
		{
			public string id;

			public Button button;

			public TMP_Text label;
		}

		[Serializable]
		public sealed class NamedText
		{
			public string id;

			public TMP_Text text;
		}

		[Serializable]
		public sealed class VanProductCard
		{
			public GameObject root;

			public Image thumbnail;

			public TMP_Text thumbnailPlaceholder;

			public TMP_Text productName;

			public TMP_Text category;

			public TMP_Text description;

			public TMP_Text price;

			public TMP_Text availability;

			public TMP_Text quantity;
		}

		[Serializable]
		public sealed class SettingsRow
		{
			public string id;

			public GameObject root;

			public TMP_Text label;

			public Button control;

			public TMP_Text value;

			public Image divider;

			public Slider slider;

			public TMP_InputField input;

			public Button previous;

			public Button next;
		}

		[Serializable]
		public struct LookPromptRow
		{
			public GameObject root;

			public Image iconA;

			public Image iconB;

			public TMP_Text keyText;

			public TMP_Text labelText;
		}

		private sealed class ScreenTransitionState
		{
			public CanvasGroup Group;

			public RectTransform Rect;

			public Vector2 RestingPosition;

			public Vector2 StartPosition;

			public Vector2 TargetPosition;

			public float StartAlpha;

			public float TargetAlpha;

			public float StartedAt;

			public bool TargetVisible;

			public bool Running;
		}

		private sealed class SettingsDirectionPulse
		{
			public RectTransform ValueRect;

			public Vector2 BasePosition;

			public Vector3 BaseScale;

			public int Direction;

			public float StartedAt;
		}

		private readonly List<TMP_Text> competitiveRows = new List<TMP_Text>();

		private float nextCompetitiveRefresh;

		private bool showingCompetitive;

		private const float ConfirmChoiceWidth = 124f;

		private const float ConfirmChoiceHeight = 50f;

		private const float ConfirmChoiceGap = 8f;

		private const float ConfirmChoiceRowY = 8f;

		private const float ConfirmChoiceMargin = 24f;

		private readonly List<Button> confirmChoices = new List<Button>();

		private Vector2 confirmMessageBasePosition;

		private bool confirmMessagePositionCaptured;

		private Vector2 confirmPanelBaseSize;

		private bool confirmPanelSizeCaptured;

		private Vector2 confirmMessageBaseSize;

		private bool confirmMessageSizeCaptured;

		private float confirmMessageBaseFontSize;

		private bool confirmMessageFontCaptured;

		private const float CrewRatesHeight = 70f;

		private const float CrewRatesGap = 12f;

		private static readonly Vector2 TopRightCorner = new Vector2(-36f, -28f);

		private RectTransform crewRatesRoot;

		private TMP_Text crewRateLine;

		private TMP_Text crewHayLeftLine;

		internal const string CrewRosterObjectName = "Crew Roster";

		internal const string CrewRosterKickIcon = "KickPlayer";

		private const float CrewRosterLeft = 88f;

		private const float CrewRosterTop = -64f;

		private const float CrewRosterWidth = 560f;

		private const float CrewRosterHeadingHeight = 52f;

		private const float CrewRosterHeadingSize = 36f;

		private const float CrewRosterNameSize = 30f;

		private const float CrewRosterRowHeight = 50f;

		private const float CrewRosterRowStep = 56f;

		private const float CrewRosterKickSize = 48f;

		private const float CrewRosterKickIconSize = 32f;

		private const float CrewRosterKickGap = 14f;

		private const float CrewRosterNameMaxWidth = 498f;

		private static readonly string[] PauseActionOrder = new string[] { "pause_resume", "pause_invite", "pause_settings", "pause_journal", "pause_streamer", "pause_reset", "pause_report_bugs", "pause_leave" };

		private RectTransform crewRosterRoot;

		private TMP_Text crewRosterHeading;

		private readonly List<CrewRosterRow> crewRosterRows = new List<CrewRosterRow>(6);

		private readonly List<Button> crewRosterKickButtons = new List<Button>(6);

		private Action<ulong, string> crewRosterKick;

		private bool crewRosterFocusPending;

		private string crewRosterFocusScreen = string.Empty;

		private const float DefaultControlHintScale = 0.875f;

		private LookPromptRow defaultHandsRow;

		private LookPromptRow defaultVoiceRow;

		private CanvasGroup defaultHandsGroup;

		private CanvasGroup defaultVoiceGroup;

		private Image defaultVoiceIcon;

		private Image defaultVoiceFill;

		private LookPromptRow royaleScoreboardRow;

		private CanvasGroup royaleScoreboardGroup;

		private const string DropdownListBorderName = "Dropdown List Border";

		private const string DropdownListGlassName = "Dropdown List Glass";

		private static readonly Color DropdownListBacking = new Color(0.05f, 0.06f, 0.08f, 1f);

		private const float DropdownListPadding = 8f;

		private static readonly Color DropdownScrollTrack = new Color(1f, 1f, 1f, 0.1f);

		private static readonly Color DropdownScrollGrip = new Color(0.9f, 0.85f, 0.78f, 0.85f);

		internal const string EndlessRegrowRowId = "game_endless_regrow";

		private Image fanChargeTrack;

		private Image fanChargeFill;

		private TMP_Text fanChargePercent;

		private int lastFanPercent = -1;

		private Button loadRecapButton;

		private TMP_Text loadRecapLabel;

		private bool hudLayoutCaptured;

		private Vector2 hudAnchorMin;

		private Vector2 hudAnchorMax;

		private Vector2 hudPivot;

		private Vector2 hudSizeDelta;

		private Vector3 hudLocalScale;

		private float appliedHudScale = 1f;

		private Vector2 appliedHudParentSize;

		internal const string JoinFilterFullId = "join_filter_full";

		private const float JoinFilterHeight = 46f;

		private const float JoinFilterGap = 12f;

		private const float JoinFilterListWidth = 320f;

		private const float JoinFilterListHeight = 462f;

		private RectTransform joinFilterRow;

		private TMP_Dropdown joinModeFilter;

		private TMP_Dropdown joinPlayersFilter;

		private TMP_Dropdown joinPingFilter;

		private readonly Dictionary<string, Button> joinFilterSwitches = new Dictionary<string, Button>();

		private Action<int> joinModeChosen;

		private Action<int> joinPlayersChosen;

		private Action<int> joinPingChosen;

		private Action<string> joinFilterToggled;

		private ScrollRect joinSessionsScroll;

		internal static readonly int[] JoinColumns = new int[6] { 40, 400, 600, 690, 860, 960 };

		internal const float JoinColumnGap = 18f;

		private const float JoinCaptionSmallest = 0.75f;

		private const string JoinCellEllipsis = "...";

		private TMP_Text joinRowLabel;

		private string joinHeaderLanguage;

		private string joinHeaderText;

		private readonly List<Button> joinSessionRows = new List<Button>();

		private Action joinLoadMore;

		private TMP_InputField joinSearchField;

		private Action<string> joinSearchChanged;

		private const float JoinSearchLeft = 273f;

		private const float JoinSearchHeight = 46f;

		internal const float JoinRowPitch = 66f;

		private TMP_Text leaderboardSubtitle;

		private TMP_Text leaderboardHeader;

		private int lastLeaderboardCategory;

		private string lastLeaderboardSelection;

		private readonly Dictionary<string, (TextWrappingModes wrapping, float smallest)> leaderboardLabelFit = new Dictionary<string, (TextWrappingModes, float)>();

		private const float LeaderboardTwoLineSize = 14f;

		private const float MenuBorderPassSeconds = 0.35f;

		private float nextMenuBorderPass;

		private static readonly string[][] MenuTabRows = new string[2][]
		{
			new string[2] { "join_tab_friends", "join_tab_public" },
			new string[4] { "leaderboard_time", "leaderboard_hay", "leaderboard_money", "leaderboard_clear" }
		};

		private string menuBorderScreen;

		private bool menuBorderPopup;

		private float menuBorderBurstUntil;

		private const float RevampNavY = 447f;

		private const float RevampNavHeight = 66f;

		private const float RevampTitleX = -707f;

		private const float RevampLeft = -580f;

		private const float RevampRight = 580f;

		private const float RevampToolbarY = 372f;

		private const float RevampTop = 340f;

		private const float RevampBottom = -280f;

		private const float RevampTabGap = 14f;

		private const float RevampTabWidth = 240f;

		private const float RevampTabHeight = 42f;

		private const float RevampTabPanelGap = 25f;

		private const float RevampBoardDrop = 18f;

		private const float ListOutlineBleed = 10f;

		private static readonly Color RevampCardFill = new Color(0f, 0f, 0f, 0.24f);

		private static readonly Color RevampCardBorder = new Color(1f, 1f, 1f, 0.2f);

		private static readonly Color RevampMuted = new Color32(201, 206, 211, byte.MaxValue);

		internal static readonly Color RevampLocal = new Color32(242, 181, 74, byte.MaxValue);

		private static readonly Color[] RevampPodium = new Color[3]
		{
			new Color32(242, 193, 78, byte.MaxValue),
			new Color32(217, 222, 227, byte.MaxValue),
			new Color32(217, 149, 90, byte.MaxValue)
		};

		private bool menuRevampApplied;

		private Sprite revampPanel;

		private Sprite revampOutline;

		private RectTransform leaderboardCards;

		private readonly List<LeaderboardCardView> leaderboardCardViews = new List<LeaderboardCardView>();

		private TMP_Text leaderboardScoreColumn;

		private TMP_Text leaderboardEmptyNote;

		internal const string MenuDesignFrameName = "Design Frame";

		private static readonly string[] LeaderboardTabIds = new string[4] { "leaderboard_time", "leaderboard_hay", "leaderboard_money", "leaderboard_clear" };

		private int leaderboardTabsPlaced;

		private readonly Dictionary<RectTransform, float> joinActionWidths = new Dictionary<RectTransform, float>();

		private const float MenuCenterX = 0f;

		private const float MenuCenterY = 30f;

		private const float ThemeCardWidth = 900f;

		private const float ThemePad = 36f;

		private const float ThemeRowHeight = 60f;

		private const float ThemeArrowSize = 46f;

		private const float ThemeValueWidth = 300f;

		private const float NewGameCardHeight = 674f;

		private static Sprite themeFill;

		private bool newGameThemed;

		private readonly Image[] newGameDividers = new Image[4];

		private static readonly Color NewGameNoteColor = new Color(1f, 1f, 1f, 0.72f);

		internal const string NewGamePileId = "new_game_pile";

		internal const string NewGamePileLabel = "Pile Label";

		internal const string NewGamePileNoteId = "new_game_pile_description";

		internal const string NeedleStackHealthName = "Needle stack health";

		private const string CounterGroupName = "Money and timer counters";

		private const float StackHealthLeft = 18f;

		private const float StackHealthWidth = 334.875f;

		private const float StackHealthHeight = 12f;

		private const float StackHealthCentre = -56f;

		private const float StackHealthOutlineWidth = 2.5f;

		private const float StackHealthFlashPerSecond = 2.4f;

		private static readonly Color StackHealthRed = new Color(0.86f, 0.075f, 0.07f, 1f);

		private static readonly Color StackHealthHit = new Color(1f, 0.52f, 0.42f, 1f);

		private static readonly Color StackHealthTrack = new Color(0.18f, 0.025f, 0.02f, 0.85f);

		private static readonly Color StackHealthOutline = new Color(1f, 1f, 1f, 0.95f);

		private RectTransform stackHealthRoot;

		private Image stackHealthFill;

		private int stackHealthLast = -1;

		private float stackHealthFlash;

		private GameplayNotificationStack notifications;

		internal static readonly Color MenuBackdropColor = new Color(0f, 0f, 0f, 0.45f);

		private const string PauseBackdropName = "Pause Backdrop";

		internal const float PhotosensitivityWarningSeconds = 6f;

		internal const string PhotosensitivityTitleKey = "Photosensitivity warning";

		internal const string PhotosensitivityBodyKey = "A very small percentage of people may experience a seizure when exposed to certain visual images, including flashing lights or patterns that may appear in video games. Even people with no history of seizures or epilepsy may have an undiagnosed condition that can cause these seizures.";

		internal const string PhotosensitivityAdviceKey = "If you or anyone in your family has an epileptic condition, consult a doctor before playing. Stop playing immediately and consult a doctor if you experience dizziness, altered vision, eye or muscle twitches, loss of awareness, disorientation, or any involuntary movement or convulsions.";

		private const float PhotosensitivityWidth = 1100f;

		private RectTransform photosensitivityRoot;

		private TMP_Text photosensitivityTitle;

		private TMP_Text photosensitivityBody;

		private TMP_Text photosensitivityAdvice;

		private static bool mainMenuShownThisLaunch;

		private LoadingDotsAnimator loadingDotsLabel;

		private readonly Dictionary<Transform, (Vector3 original, Vector3 applied)> pillHudScales = new Dictionary<Transform, (Vector3, Vector3)>();

		private RectTransform quotaRoot;

		private TMP_Text quotaHeading;

		private TMP_Text quotaAmount;

		private TMP_Text quotaStatus;

		private int quotaWarningDay;

		private int quotaWarningStage;

		private int quotaNotifiedDay;

		private const float BigGainDuration = 1.9f;

		private TMP_Text bigGainMoneyLabel;

		private TMP_Text bigGainQuotaLabel;

		private Vector2 bigGainMoneyOrigin;

		private Vector2 bigGainQuotaOrigin;

		private float bigGainStartedAt = -1f;

		private float bigMoneyPulseUntil = -1f;

		private ScrollRect saveSlotsScroll;

		private TMP_Text savePlayersLabel;

		private TMP_Text savePlayersValue;

		internal const float SaveSlotPitch = 72f;

		private TMP_Text sessionHayText;

		private RectTransform sessionHayBorder;

		private Image sessionHayIcon;

		private const string SettingsBorderFolder = "UI/SettingsBorders/";

		internal static readonly Color SettingsArtFill = new Color32(21, 21, 21, byte.MaxValue);

		private const float SettingsArtScale = 0.5f;

		private const float SettingsArtFitTolerance = 16f;

		private const float SettingsArtSlicedOutset = 3f;

		private const string SettingsArtOutlineName = "Settings Border Art";

		private const string SettingsArtFillName = "Settings Border Fill";

		private bool settingsBorderArtApplied;

		private const float SettingsTabCaptionSize = 26f;

		private Material settingsGlassMaterial;

		private static Color settingsGlassFill = SettingsArtFill;

		internal const float SettingsGlassControlDarken = 0.3f;

		private static readonly string[] SettingsTabIds = new string[7] { "settings_general", "settings_graphics", "settings_video", "settings_sound", "settings_keybinds", "settings_controls_keyboard", "settings_controls_controller" };

		private GameObject settingsNavigationLast;

		private string settingsNavigationTab;

		private TMP_Text shopTutorialMarker;

		private Image staminaTrack;

		private Image staminaFill;

		private float staminaOpacity;

		internal const float StreamerAlertSeconds = 3.2f;

		private static readonly Color StreamerAlertGood = new Color32(135, 206, 127, byte.MaxValue);

		private static readonly Color StreamerAlertMixed = new Color32(byte.MaxValue, 208, 100, byte.MaxValue);

		private static readonly Color StreamerAlertBad = new Color32(byte.MaxValue, 110, 85, byte.MaxValue);

		private TMP_Text streamerAlert;

		private float streamerAlertStartedAt = -1f;

		private float streamerAlertDuration = 3.2f;

		private StreamerEffect streamerAlertEffect;

		private int streamerAlertCount;

		private long streamerAlertAmount;

		private string streamerAlertViewer;

		private string streamerViewerNext;

		private StreamerEffect streamerViewerNextEffect;

		private float streamerViewerNextUntil = -1f;

		private const float StreamerViewerWaitSeconds = 2f;

		private const string StreamerResetPinKey = "streamer_reset";

		private float streamerResetEndsAt = -1f;

		private int streamerResetShownSecond = -1;

		private int streamerResetSaves;

		private int streamerResetSavesNeeded;

		internal const string StreamerGameSettingId = "game_streamer_mode";

		internal const string StreamerKeysHeadingId = "streamer_keys_heading";

		internal const string StreamerPauseButtonId = "pause_streamer";

		internal const string StreamerCountdownsRowId = "streamer_countdowns";

		internal static readonly (string id, bool heading)[] StreamerSettingRows = new (string, bool)[24]
		{
			("streamer_heading_hay", true),
			("streamer_hay_added", false),
			("streamer_hay_removed", false),
			("streamer_countdowns", false),
			("streamer_reset_delay", false),
			("streamer_saves_needed", false),
			("streamer_heading_money", true),
			("streamer_money_given", false),
			("streamer_money_taken", false),
			("streamer_heading_speed", true),
			("streamer_slow_seconds", false),
			("streamer_slow_speed", false),
			("streamer_fast_seconds", false),
			("streamer_fast_speed", false),
			("streamer_heading_effects", true),
			("streamer_lock_seconds", false),
			("streamer_rain_seconds", false),
			("streamer_heading_chaos", true),
			("streamer_moon_seconds", false),
			("streamer_night_seconds", false),
			("streamer_heading_gifts", true),
			("streamer_press_spacing", false),
			("streamer_queue_limit", false),
			("streamer_alert_seconds", false)
		};

		internal const string StreamerExtraHeadingId = "streamer_heading_extra";

		internal const string StreamerWatermarkResourcePath = "NeedleInAHaystack/UI/StreamerWatermark";

		private const float StreamerWatermarkWidth = 240f;

		private const float StreamerWatermarkBottom = 26f;

		private const float StreamerWatermarkGap = 12f;

		internal const float StreamerWatermarkOpacity = 0.7f;

		private Image streamerWatermark;

		private readonly Dictionary<RectTransform, (Vector2 Base, float Lift)> watermarkLifted = new Dictionary<RectTransform, (Vector2, float)>();

		private readonly Vector3[] watermarkCorners = new Vector3[4];

		internal const string StreamerWebhookHeadingId = "streamer_heading_tikfinity";

		internal const string StreamerWebhookToggleId = "streamer_tikfinity";

		internal const string StreamerWebhookStatusId = "streamer_tikfinity_status";

		internal const string StreamerWebhookPortId = "streamer_tikfinity_port";

		internal const string StreamerWebhookNamesId = "streamer_tikfinity_names";

		internal const string StreamerWebhookNewLinksId = "streamer_tikfinity_new_links";

		internal const int StreamerWebhookHelpLines = 3;

		private const float StreamerWebhookPillGap = 12f;

		private bool streamerWebhookPillsSkinned;

		internal const string StudioLogoResource = "UI/Branding/NoGlyphLogo";

		internal const float StudioTitleFadeInSeconds = 0.6f;

		internal const float StudioTitleHoldSeconds = 1.8f;

		internal const float StudioTitleFadeOutSeconds = 0.6f;

		internal const float StudioTitleSeconds = 3f;

		private Image studioTitleCard;

		internal const float TipLineFontSize = 21f;

		internal const float TipLineSeconds = 14f;

		internal const float TipLineFade = 0.5f;

		internal const float TipLineTop = 18f;

		internal const float TipLineMaximumWidth = 1000f;

		internal const float TipLinePaddingX = 30f;

		internal const float TipLinePaddingY = 12f;

		private static readonly Color TipBoxFill = new Color(0f, 0f, 0f, 0.6f);

		private RectTransform tipBox;

		private CanvasGroup tipGroup;

		private TMP_Text tipLine;

		private Coroutine tipLineRoutine;

		private Image tipIcon;

		internal const float TipLineIconSize = 30f;

		internal const float TipLineIconGap = 10f;

		private TMP_Text vacuumCapacityLabel;

		private Image vacuumCapacityTrack;

		private Image vacuumCapacityFill;

		private float displayedVacuumFill;

		private static readonly Color PillDisabled = new Color(0.025f, 0.032f, 0.044f, 0.28f);

		private static readonly Color TabActive = Color.white;

		private static readonly Color TabActiveText = Color.black;

		private static readonly Color TabInactive = new Color(0.025f, 0.032f, 0.044f, 0.64f);

		private static readonly Color TabInactiveText = Color.white;

		private const string ReferenceBorderOverlayName = "Reference Border Overlay";

		private const float TabHoverBlend = 0.18f;

		private const float TabPressBlend = 0.32f;

		internal const string LibraryLogoResourcePath = "NeedleInAHaystack/UI/LibraryLogo";

		internal const string LibraryLogoObjectName = "Library Logo";

		[SerializeField]
		private Canvas canvas;

		[SerializeField]
		private CanvasGroup mainMenuScreen;

		[SerializeField]
		private CanvasGroup createLobbyScreen;

		[SerializeField]
		private CanvasGroup findLobbyScreen;

		[SerializeField]
		private CanvasGroup leaderboardScreen;

		[SerializeField]
		private CanvasGroup crewLobbyScreen;

		[SerializeField]
		private CanvasGroup gameplayScreen;

		[SerializeField]
		private CanvasGroup vanTerminalScreen;

		[SerializeField]
		private CanvasGroup pauseScreen;

		[SerializeField]
		private CanvasGroup settingsScreen;

		[SerializeField]
		private CanvasGroup resultsScreen;

		[SerializeField]
		private CanvasGroup loadingScreen;

		[SerializeField]
		private CanvasGroup vanTransitionScreen;

		[SerializeField]
		private CanvasGroup confirmDialog;

		[SerializeField]
		private TMP_Text vanTransitionStatusText;

		[SerializeField]
		private TMP_Text titleText;

		[SerializeField]
		private TMP_Text statusText;

		[SerializeField]
		private TMP_Text lobbyListText;

		[SerializeField]
		private TMP_Text timerText;

		[SerializeField]
		private TMP_Text interactionPromptText;

		[SerializeField]
		private TMP_Text resultTitleText;

		[SerializeField]
		private TMP_Text resultBodyText;

		[SerializeField]
		private TMP_Text settingsBodyText;

		[SerializeField]
		private TMP_InputField relayCodeInput;

		[SerializeField]
		private TMP_InputField directAddressInput;

		[SerializeField]
		private TMP_InputField directPortInput;

		[SerializeField]
		private TMP_Dropdown settingsTabDropdown;

		[SerializeField]
		private TMP_Dropdown vanSortDropdown;

		[SerializeField]
		private TMP_Dropdown vanCategoryDropdown;

		[SerializeField]
		private TMP_InputField vanSearchInput;

		[SerializeField]
		private CanvasGroup loadGameScreen;

		[SerializeField]
		private CanvasGroup wardrobeScreen;

		[SerializeField]
		private WardrobeColorPicker wardrobeColorPicker;

		[SerializeField]
		private Image wardrobeColorPreview;

		[SerializeField]
		private WardrobeCharacterPreview wardrobeCharacterPreview;

		[SerializeField]
		private TMP_InputField newGameNameInput;

		[SerializeField]
		private NamedButton[] buttons;

		[SerializeField]
		private NamedText[] namedTexts;

		[SerializeField]
		private VanProductCard[] vanProductCards = Array.Empty<VanProductCard>();

		[SerializeField]
		private GameObject vanAislePicker;

		[SerializeField]
		private SettingsRow[] settingsRows = Array.Empty<SettingsRow>();

		[SerializeField]
		private ScrollRect settingsRowScroll;

		[SerializeField]
		private GameObject lookTagRoot;

		[SerializeField]
		private TMP_Text lookTagText;

		[SerializeField]
		private LookPromptRow[] lookPromptRows = Array.Empty<LookPromptRow>();

		[SerializeField]
		private InputIconLibrary inputIcons;

		[SerializeField]
		private GameplaySfxLibrary uiSfxLibrary;

		private readonly Dictionary<string, NamedButton> buttonLookup = new Dictionary<string, NamedButton>(StringComparer.Ordinal);

		private readonly Dictionary<string, TMP_Text> textLookup = new Dictionary<string, TMP_Text>(StringComparer.Ordinal);

		private readonly Dictionary<string, SettingsRow> settingsRowLookup = new Dictionary<string, SettingsRow>(StringComparer.Ordinal);

		private readonly Dictionary<string, SettingsDirectionPulse> settingsDirectionPulses = new Dictionary<string, SettingsDirectionPulse>(StringComparer.Ordinal);

		private readonly List<string> settingsDirectionPulseKeys = new List<string>(12);

		private readonly Dictionary<RectTransform, bool> wardrobeSwatchSelection = new Dictionary<RectTransform, bool>();

		private readonly Dictionary<RectTransform, float> wardrobeSwatchPulseStartedAt = new Dictionary<RectTransform, float>();

		private readonly Dictionary<RectTransform, Vector3> wardrobeSwatchBaseScale = new Dictionary<RectTransform, Vector3>();

		private string activeSettingsTabId;

		private string activeControlsTabId;

		private RectTransform animatedMoneyRect;

		private Vector2 animatedMoneyBasePosition;

		private Vector3 animatedMoneyBaseScale = Vector3.one;

		private float moneyAnimationStartedAt = -1f;

		private CanvasGroup microphoneActivityGroup;

		private RectTransform microphoneActivityRect;

		private Image microphoneActivityImage;

		private Texture2D microphoneActivityTexture;

		private Sprite microphoneActivitySprite;

		private float microphoneTargetAlpha;

		private float microphoneTargetLevel;

		private bool gameplayHudVisible = true;

		private CanvasGroup saveActivityGroup;

		private RectTransform saveActivityRect;

		private Image saveActivityImage;

		private Texture2D saveActivityTexture;

		private Sprite saveActivitySprite;

		private float saveActivityTargetAlpha;

		private RectTransform confirmDialogPanelRect;

		private ScrollRect leaderboardRowsScroll;

		private Vector3 confirmDialogPanelBaseScale = Vector3.one;

		private bool confirmDialogTargetVisible;

		private float confirmDialogTransitionStartedAt = -1f;

		private float confirmDialogTransitionStartAlpha;

		private readonly Dictionary<CanvasGroup, ScreenTransitionState> screenTransitions = new Dictionary<CanvasGroup, ScreenTransitionState>();

		private string activeScreenName = string.Empty;

		private CanvasGroup pendingFrontEndReveal;

		private string interactionPromptTarget = string.Empty;

		private string interactionPromptFrom = string.Empty;

		private string interactionPromptTo = string.Empty;

		private float interactionPromptStartAlpha;

		private float interactionPromptTransitionStartedAt = -1f;

		private string[] lastLookPromptKeys = Array.Empty<string>();

		private string[] lastLookPromptLabels = Array.Empty<string>();

		private float[] lookPromptPulseStartedAt = Array.Empty<float>();

		private RectTransform deniedUpgradeLabel;

		private Quaternion deniedUpgradeRestRotation;

		private Vector3 deniedUpgradeRestScale;

		private float deniedUpgradeStartedAt = -1f;

		private Vector3[] lookPromptIconABaseScales = Array.Empty<Vector3>();

		private Vector3[] lookPromptIconBBaseScales = Array.Empty<Vector3>();

		private Vector3[] lookPromptKeyTextBaseScales = Array.Empty<Vector3>();

		private const float MoneyAnimationDuration = 0.48f;

		private const float ScreenTransitionDuration = 0.16f;

		private const float ScreenTransitionEnterOffset = 14f;

		private const float ScreenTransitionExitOffset = 9f;

		private const float InteractionPromptTransitionDuration = 0.1f;

		internal const bool HealthBarPresentationEnabled = false;

		private const float LookPromptPulseDuration = 0.16f;

		private const float SettingsDirectionPulseDuration = 0.16f;

		private const float ConfirmDialogTransitionDuration = 0.14f;

		private const float WardrobeSwatchPulseDuration = 0.18f;

		internal const string NeedlePartyWipeTitle = "You are dead";

		internal const string NeedleDownedTitle = "You are downed";

		internal const string NeedleDownedSubtitle = "Get a teammate to revive you";

		private bool needleScreenWasDowned;

		internal const string NeedlePartyWipeSubtitle = "No one is left standing";

		internal const string NeedlePartyWipeAction = "Respawn";

		internal const string NeedlePartyWipeInput = "LMB";

		private CanvasGroup needlePartyWipeGroup;

		private TMP_Text needlePartyWipeTitle;

		private TMP_Text needlePartyWipeSubtitle;

		private LookPromptRow needlePartyWipePromptRow;

		private CanvasGroup needlePartyWipePromptGroup;

		private float needlePartyWipeShownAt = float.NegativeInfinity;

		private bool partyWipeDeathGradeWanted;

		private bool bannerDeathGradeWanted;

		private Volume deathGradeVolume;

		private VolumeProfile deathGradeProfile;

		private string lastDownedBannerTitle = string.Empty;

		private float downedDeathTitleShownAt = float.NegativeInfinity;

		private Image downedVignetteImage;

		private static Sprite deathVignetteSprite;

		private LocalizedLanguageDropdown languageDropdown;

		private const float LanguageListHeight = 420f;

		internal const string GameSettingsButtonName = "Game settings button";

		internal const string LoadGameSettingsButtonName = "Load game settings button";

		internal const float MainMenuOutlineWidth = 2.4f;

		internal const string ChillModeDescription = "Free Play from the start. No ending, no storms, no dangerous creatures. If you get knocked out, you get back up.";

		internal const string EndlessModeDescription = "Free Play from the start. The haystack never runs out: the hay you sell grows back on top.";

		private string newGameSizeHayText = string.Empty;

		internal const string NewGameStreamerId = "new_game_streamer";

		internal const string NewGameStreamerLabel = "Streamer Label";

		[SerializeField]
		private CanvasGroup jobSummaryGroup;

		[SerializeField]
		private TMP_Text jobSummaryTitle;

		[SerializeField]
		private TMP_Text[] jobSummaryRows = Array.Empty<TMP_Text>();

		private Vector2 jobSummaryTitleBase;

		private Vector2[] jobSummaryRowBases = Array.Empty<Vector2>();

		private bool jobSummaryBasesCaptured;

		[SerializeField]
		private CanvasGroup downedBannerGroup;

		[SerializeField]
		private TMP_Text downedBannerTitle;

		[SerializeField]
		private TMP_Text downedBannerSubtitle;

		private string needleDeathNote;

		private float needleDeathNoteUntil;

		[SerializeField]
		private Image downedBleedFill;

		[SerializeField]
		private Image healthBarImage;

		private Material healthBarRuntimeMaterial;

		private float healthBarLastFraction = -1f;

		private float healthBarFlash;

		private static readonly int HealthFillId = Shader.PropertyToID("_FillAmount");

		private static readonly int HealthFlashId = Shader.PropertyToID("_Flash");

		[SerializeField]
		private CanvasGroup nowWatchingGroup;

		[SerializeField]
		private TMP_Text nowWatchingName;

		[SerializeField]
		private TMP_Text nowWatchingSubtitle;

		private Transform hudTimerCanvas;

		private Transform hudPromptCanvas;

		private Transform hudCrosshair;

		private CanvasCircleGraphic structurePickupRing;

		private DroppedItemDots droppedItemDots;

		private bool hudClustersCached;

		private Image jetpackFuelTrack;

		private bool gameplayCrosshairRequested = true;

		private Image jetpackFuelFill;

		private float jetpackFuelOpacity;

		private const float JetpackFuelBottom = 120f;

		private static Sprite roundedBarSprite;

		private TMP_Text settingsHeadingText;

		private readonly Dictionary<string, Image> bindingIcons = new Dictionary<string, Image>();

		private const string OutlineSpriteName = "Reference Rounded White Outline";

		private static Sprite outlineMatchedFill;

		private const float LoadingFadeSpeed = 3.4f;

		private float loadingFadeTarget;

		private static readonly Dictionary<int, bool> authoredTitleLabels = new Dictionary<int, bool>();

		internal static Vector2 TopRightStack { get; private set; } = TopRightCorner;

		internal int CrewRosterVisibleRowCount
		{
			get
			{
				int num = 0;
				foreach (CrewRosterRow crewRosterRow in crewRosterRows)
				{
					if (crewRosterRow.Root != null && crewRosterRow.Root.gameObject.activeSelf)
					{
						num++;
					}
				}
				return num;
			}
		}

		public float AppliedHudScale => appliedHudScale;

		private static Sprite ThemeFill
		{
			get
			{
				if (!(themeFill != null))
				{
					return themeFill = ThemeSprite("Menu Theme Fill", ring: false);
				}
				return themeFill;
			}
		}

		public bool NeedleStackHealthShown
		{
			get
			{
				if (stackHealthRoot != null)
				{
					return stackHealthRoot.gameObject.activeInHierarchy;
				}
				return false;
			}
		}

		public float NeedleStackHealthFill
		{
			get
			{
				if (!(stackHealthFill != null))
				{
					return 0f;
				}
				return stackHealthFill.rectTransform.anchorMax.x;
			}
		}

		internal static bool MainMenuShownThisLaunch => mainMenuShownThisLaunch;

		internal bool PhotosensitivityWarningVisible
		{
			get
			{
				if (photosensitivityRoot != null)
				{
					return photosensitivityRoot.gameObject.activeInHierarchy;
				}
				return false;
			}
		}

		private bool BigMoneyPulseActive => Time.unscaledTime < bigMoneyPulseUntil;

		internal bool SettingsBorderArtReady
		{
			get
			{
				if (!settingsBorderArtApplied)
				{
					EnsureSettingsBorderArt();
				}
				return settingsBorderArtApplied;
			}
		}

		internal bool TutorialOverlayAllowed
		{
			get
			{
				if (gameplayHudVisible)
				{
					return activeScreenName == "gameplay";
				}
				return false;
			}
		}

		private float BottomCentreLift
		{
			get
			{
				if (!(streamerWatermark != null) || !streamerWatermark.gameObject.activeSelf)
				{
					return 0f;
				}
				return 26f + streamerWatermark.rectTransform.sizeDelta.y + 12f - 20f;
			}
		}

		internal bool StudioTitleCardVisible
		{
			get
			{
				if (studioTitleCard != null)
				{
					return studioTitleCard.gameObject.activeInHierarchy;
				}
				return false;
			}
		}

		public bool IsMainMenuScreenVisible
		{
			get
			{
				if (string.Equals(activeScreenName, "main", StringComparison.Ordinal) && mainMenuScreen != null && mainMenuScreen.gameObject.activeInHierarchy && mainMenuScreen.alpha > 0.001f)
				{
					if (!(loadingScreen == null) && loadingScreen.gameObject.activeInHierarchy)
					{
						return loadingScreen.alpha <= 0.001f;
					}
					return true;
				}
				return false;
			}
		}

		public Canvas Canvas => canvas;

		public TMP_Dropdown SettingsTabDropdown => settingsTabDropdown;

		public TMP_Dropdown VanSortDropdown => vanSortDropdown;

		public TMP_Dropdown VanCategoryDropdown => vanCategoryDropdown;

		public TMP_InputField VanSearchInput => vanSearchInput;

		public TMP_InputField NewGameNameInput => newGameNameInput;

		public WardrobeColorPicker WardrobeColorPicker => wardrobeColorPicker;

		public WardrobeCharacterPreview WardrobeCharacterPreview => wardrobeCharacterPreview;

		public TMP_Text SettingsBodyText => settingsBodyText;

		internal TMP_FontAsset MainMenuFont
		{
			get
			{
				if (buttons != null)
				{
					NamedButton[] array = buttons;
					foreach (NamedButton namedButton in array)
					{
						if (namedButton != null && namedButton.id == "create" && namedButton.label != null)
						{
							return namedButton.label.font;
						}
					}
				}
				if (!(titleText != null))
				{
					return null;
				}
				return titleText.font;
			}
		}

		internal CanvasGroup SettingsScreenTemplate => settingsScreen;

		public int VanProductCardCount
		{
			get
			{
				VanProductCard[] array = vanProductCards;
				if (array == null)
				{
					return 0;
				}
				return array.Length;
			}
		}

		public int SettingsRowCount
		{
			get
			{
				SettingsRow[] array = settingsRows;
				if (array == null)
				{
					return 0;
				}
				return array.Length;
			}
		}

		public LocalizedLanguageDropdown LanguageDropdown => languageDropdown;

		public int JobSummaryRowCount => jobSummaryRows.Length;

		internal Transform ClockDial
		{
			get
			{
				if (!(timerText != null))
				{
					return null;
				}
				return timerText.transform.parent.Find("Timer Icon");
			}
		}

		private static Sprite OutlineMatchedFill
		{
			get
			{
				if (outlineMatchedFill != null)
				{
					return outlineMatchedFill;
				}
				Texture2D texture2D = new Texture2D(64, 64, TextureFormat.RGBA32, mipChain: false, linear: true)
				{
					name = "Outline Matched Fill",
					filterMode = FilterMode.Bilinear,
					wrapMode = TextureWrapMode.Clamp,
					hideFlags = HideFlags.DontSave
				};
				Color32[] array = new Color32[4096];
				Vector2 vector = new Vector2(31f, 31f);
				for (int i = 0; i < 64; i++)
				{
					for (int j = 0; j < 64; j++)
					{
						Vector2 vector2 = new Vector2((float)j + 0.5f, (float)i + 0.5f) - new Vector2(32f, 32f);
						Vector2 vector3 = new Vector2(Mathf.Abs(vector2.x), Mathf.Abs(vector2.y)) - (vector - Vector2.one * 11f);
						float num = new Vector2(Mathf.Max(vector3.x, 0f), Mathf.Max(vector3.y, 0f)).magnitude + Mathf.Min(Mathf.Max(vector3.x, vector3.y), 0f) - 11f;
						array[i * 64 + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(0.5f - num / 1.1f)));
					}
				}
				texture2D.SetPixels32(array);
				texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
				outlineMatchedFill = Sprite.Create(texture2D, new Rect(0f, 0f, 64f, 64f), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, new Vector4(16f, 16f, 16f, 16f));
				outlineMatchedFill.name = "Outline Matched Fill";
				outlineMatchedFill.hideFlags = HideFlags.DontSave;
				return outlineMatchedFill;
			}
		}

		public float LoadingCoverAlpha
		{
			get
			{
				if (!(loadingScreen != null) || !loadingScreen.gameObject.activeInHierarchy)
				{
					return 0f;
				}
				return loadingScreen.alpha;
			}
		}

		public void SetCompetitiveStandings(CompetitiveRace race)
		{
			if (race == null || !race.IsSpawned)
			{
				if (!showingCompetitive)
				{
					return;
				}
				showingCompetitive = false;
				foreach (TMP_Text competitiveRow in competitiveRows)
				{
					if (competitiveRow != null)
					{
						competitiveRow.gameObject.SetActive(value: false);
					}
				}
				if (quotaAmount != null)
				{
					quotaAmount.gameObject.SetActive(value: true);
				}
				if (quotaStatus != null)
				{
					quotaStatus.rectTransform.anchoredPosition = new Vector2(0f, -56f);
				}
				return;
			}
			showingCompetitive = true;
			if (Time.unscaledTime < nextCompetitiveRefresh && quotaRoot != null)
			{
				quotaRoot.gameObject.SetActive(gameplayHudVisible);
				return;
			}
			nextCompetitiveRefresh = Time.unscaledTime + 0.2f;
			string status = ((race.WinnerSlot >= 0) ? GameLocalization.Text("Race complete") : (race.Started ? GameLocalization.Text("Find your needle first!") : ((race.ParticipantCount < 2) ? GameLocalization.Text("Waiting for players...") : GameLocalization.Format("{0}/{1} ready", race.ReadyCount, race.ParticipantCount))));
			SetDailyQuota(visible: true, GameLocalization.Text((!race.Started && race.ParticipantCount < 2) ? "Minimum 2 players" : "Competitive"), string.Empty, status, Color.white);
			if (quotaRoot == null)
			{
				return;
			}
			quotaAmount.gameObject.SetActive(value: false);
			quotaStatus.rectTransform.anchoredPosition = new Vector2(0f, -28f);
			HaystackDirector[] array = (from p in race.Piles
				where p != null && p.IsSpawned && p.CompetitiveIncluded && !string.IsNullOrEmpty(p.CompetitiveName)
				orderby p.SessionHayCollected descending, p.CompetitiveSlot
				select p).ToArray();
			while (competitiveRows.Count < array.Length)
			{
				TMP_Text tMP_Text = UnityEngine.Object.Instantiate(quotaAmount, quotaRoot);
				tMP_Text.name = "Competitive standing";
				tMP_Text.richText = false;
				tMP_Text.fontSizeMin = 16f;
				tMP_Text.fontSizeMax = 21f;
				competitiveRows.Add(tMP_Text);
			}
			for (int num = 0; num < competitiveRows.Count; num++)
			{
				TMP_Text tMP_Text2 = competitiveRows[num];
				tMP_Text2.gameObject.SetActive(num < array.Length);
				if (num < array.Length)
				{
					HaystackDirector haystackDirector = array[num];
					tMP_Text2.rectTransform.anchoredPosition = new Vector2(0f, -62 - num * 29);
					tMP_Text2.rectTransform.sizeDelta = new Vector2(390f, 28f);
					tMP_Text2.color = (haystackDirector.CompetitiveLocal ? ((Color)new Color32(byte.MaxValue, 220, 125, byte.MaxValue)) : Color.white);
					tMP_Text2.text = GameLocalization.Format("{0}. {1} — {2:N0} hay", num + 1, haystackDirector.CompetitiveName, EconomyDisplay.Hay(haystackDirector.SessionHayCollected));
					GameUiTypography.Apply(tMP_Text2);
				}
			}
		}

		public void SetConfirmChoices(IReadOnlyList<string> labels, int selected, Action<int> onChoice)
		{
			if (!buttonLookup.TryGetValue("confirm_yes", out var value) || value.button == null || labels == null)
			{
				return;
			}
			Transform parent = value.button.transform.parent;
			while (confirmChoices.Count < labels.Count)
			{
				Button button = UnityEngine.Object.Instantiate(value.button, parent, worldPositionStays: false);
				button.name = "confirm_choice_" + confirmChoices.Count;
				confirmChoices.Add(button);
			}
			RectTransform rectTransform = (RectTransform)parent;
			if (!confirmPanelSizeCaptured)
			{
				confirmPanelBaseSize = rectTransform.sizeDelta;
				confirmPanelSizeCaptured = true;
			}
			float num = (float)labels.Count * 124f + (float)Mathf.Max(0, labels.Count - 1) * 8f;
			float num2 = rectTransform.rect.width - (rectTransform.sizeDelta.x - confirmPanelBaseSize.x);
			float x = Mathf.Max(0f, num + 48f - num2);
			rectTransform.sizeDelta = confirmPanelBaseSize + new Vector2(x, 0f);
			float num3 = 124f;
			for (int i = 0; i < confirmChoices.Count; i++)
			{
				Button button2 = confirmChoices[i];
				bool flag = i < labels.Count;
				button2.gameObject.SetActive(flag);
				if (flag)
				{
					RectTransform obj = (RectTransform)button2.transform;
					obj.sizeDelta = new Vector2(num3, 50f);
					obj.anchoredPosition = new Vector2((0f - num) * 0.5f + num3 * 0.5f + (float)i * (num3 + 8f), 8f);
					TMP_Text componentInChildren = button2.GetComponentInChildren<TMP_Text>(includeInactive: true);
					if (componentInChildren != null)
					{
						SetText(componentInChildren, labels[i]);
						componentInChildren.enableAutoSizing = true;
						componentInChildren.fontSizeMin = 11f;
						componentInChildren.fontSizeMax = 24f;
					}
					SetSelectedFill(button2, componentInChildren, i == selected);
					int choice = i;
					button2.onClick.RemoveAllListeners();
					button2.onClick.AddListener(() =>
					{
						onChoice?.Invoke(choice);
					});
					button2.interactable = true;
				}
			}
			if (textLookup.TryGetValue("confirm_message", out var value2) && value2 != null)
			{
				RectTransform rectTransform2 = value2.rectTransform;
				if (!confirmMessagePositionCaptured)
				{
					confirmMessageBasePosition = rectTransform2.anchoredPosition;
					confirmMessagePositionCaptured = true;
				}
				rectTransform2.anchoredPosition = confirmMessageBasePosition + new Vector2(0f, 28f);
			}
		}

		public void SetConfirmMessageTall(bool tall)
		{
			if (textLookup.TryGetValue("confirm_message", out var value) && !(value == null))
			{
				if (confirmMessageFontCaptured)
				{
					value.enableAutoSizing = false;
					value.fontSize = confirmMessageBaseFontSize;
				}
				RectTransform rectTransform = value.rectTransform;
				if (!confirmMessageSizeCaptured)
				{
					confirmMessageBaseSize = rectTransform.sizeDelta;
					confirmMessageSizeCaptured = true;
				}
				if (!confirmMessagePositionCaptured)
				{
					confirmMessageBasePosition = rectTransform.anchoredPosition;
					confirmMessagePositionCaptured = true;
				}
				rectTransform.sizeDelta = (tall ? (confirmMessageBaseSize + new Vector2(0f, 56f)) : confirmMessageBaseSize);
				rectTransform.anchoredPosition = confirmMessageBasePosition + (tall ? new Vector2(0f, -8f) : Vector2.zero);
			}
		}

		public void FitConfirmMessage()
		{
			if (!textLookup.TryGetValue("confirm_message", out var value) || value == null)
			{
				return;
			}
			if (!confirmMessageFontCaptured)
			{
				confirmMessageBaseFontSize = value.fontSize;
				confirmMessageFontCaptured = true;
			}
			if (!MessageFits(value))
			{
				SetConfirmMessageTall(tall: true);
				if (!MessageFits(value))
				{
					value.fontSizeMax = confirmMessageBaseFontSize;
					value.fontSizeMin = confirmMessageBaseFontSize * 0.6f;
					value.enableAutoSizing = true;
				}
			}
		}

		private static bool MessageFits(TMP_Text message)
		{
			Rect rect = message.rectTransform.rect;
			if (!(rect.width <= 0f))
			{
				return message.GetPreferredValues(message.text, rect.width, 0f).y <= rect.height + 0.5f;
			}
			return true;
		}

		public void ClearConfirmChoices()
		{
			foreach (Button confirmChoice in confirmChoices)
			{
				if (confirmChoice != null)
				{
					confirmChoice.onClick.RemoveAllListeners();
					confirmChoice.gameObject.SetActive(value: false);
				}
			}
			if (confirmMessagePositionCaptured && textLookup.TryGetValue("confirm_message", out var value) && value != null)
			{
				value.rectTransform.anchoredPosition = confirmMessageBasePosition;
			}
			if (confirmPanelSizeCaptured && buttonLookup.TryGetValue("confirm_yes", out var value2) && value2.button != null)
			{
				((RectTransform)value2.button.transform.parent).sizeDelta = confirmPanelBaseSize;
			}
		}

		public void SetCrewRates(bool visible, string rate, string hayLeft)
		{
			if (!visible)
			{
				if (crewRatesRoot != null)
				{
					crewRatesRoot.gameObject.SetActive(value: false);
				}
				PlaceGameplayNotifications();
				return;
			}
			if (crewRatesRoot == null)
			{
				Transform transform = FindDeepChild(base.transform, "Timer Canvas");
				if (transform == null)
				{
					return;
				}
				crewRatesRoot = TopRightRect("Crew rates", transform, new Vector2(412.5f, 70f), TopRightCorner);
				crewRateLine = CrewRatesLabel("Money per minute", 0f);
				crewHayLeftLine = CrewRatesLabel("Hay left", -35f);
			}
			crewRatesRoot.gameObject.SetActive(gameplayHudVisible);
			SetText(crewRateLine, rate);
			SetText(crewHayLeftLine, hayLeft);
			GameUiTypography.Apply(crewRateLine);
			GameUiTypography.Apply(crewHayLeftLine);
			PlaceGameplayNotifications();
		}

		private void PlaceGameplayNotifications()
		{
			bool flag = crewRatesRoot != null && crewRatesRoot.gameObject.activeSelf;
			TopRightStack = TopRightCorner - new Vector2(0f, flag ? 82f : 0f);
			if (!(notifications == null))
			{
				float stackHeight = DebugStatsOverlay.StackHeight;
				((RectTransform)notifications.transform).anchoredPosition = TopRightStack - new Vector2(0f, (stackHeight > 0f) ? (stackHeight + 12f) : 0f);
			}
		}

		private TMP_Text CrewRatesLabel(string name, float y)
		{
			TextMeshProUGUI textMeshProUGUI = TopRightRect(name, crewRatesRoot, new Vector2(540f, 35f), new Vector2(0f, y)).gameObject.AddComponent<TextMeshProUGUI>();
			textMeshProUGUI.font = ((timerText != null) ? timerText.font : GameUiTypography.MainFont);
			textMeshProUGUI.fontSize = 25f;
			textMeshProUGUI.enableAutoSizing = true;
			textMeshProUGUI.fontSizeMin = 18f;
			textMeshProUGUI.fontSizeMax = 25f;
			textMeshProUGUI.alignment = TextAlignmentOptions.Right;
			textMeshProUGUI.textWrappingMode = TextWrappingModes.NoWrap;
			textMeshProUGUI.raycastTarget = false;
			textMeshProUGUI.color = Color.white;
			HudOutline.Text(textMeshProUGUI);
			return textMeshProUGUI;
		}

		private static RectTransform TopRightRect(string name, Transform parent, Vector2 size, Vector2 position)
		{
			RectTransform obj = (RectTransform)new GameObject(name, typeof(RectTransform))
			{
				layer = parent.gameObject.layer
			}.transform;
			obj.SetParent(parent, worldPositionStays: false);
			Vector2 vector = (obj.pivot = Vector2.one);
			Vector2 anchorMin = (obj.anchorMax = vector);
			obj.anchorMin = anchorMin;
			obj.sizeDelta = size;
			obj.anchoredPosition = position;
			return obj;
		}

		public void SetCrewRoster(IReadOnlyList<CrewRosterEntry> entries, Action<ulong, string> kick)
		{
			crewRosterKick = kick;
			int num = entries?.Count ?? 0;
			if (!EnsureCrewRoster(num))
			{
				return;
			}
			if (!crewRosterRoot.gameObject.activeSelf)
			{
				crewRosterRoot.gameObject.SetActive(value: true);
			}
			UiTitleCase.Apply(crewRosterHeading, "Crew");
			crewRosterKickButtons.Clear();
			for (int i = 0; i < crewRosterRows.Count; i++)
			{
				CrewRosterRow crewRosterRow = crewRosterRows[i];
				bool flag = i < num;
				if (crewRosterRow.Root.gameObject.activeSelf != flag)
				{
					crewRosterRow.Root.gameObject.SetActive(flag);
				}
				if (!flag)
				{
					continue;
				}
				CrewRosterEntry crewRosterEntry = entries[i];
				crewRosterRow.ClientId = crewRosterEntry.ClientId;
				crewRosterRow.DisplayName = crewRosterEntry.Name;
				if (!string.Equals(crewRosterRow.Name.text, crewRosterEntry.Name, StringComparison.Ordinal))
				{
					crewRosterRow.Name.text = crewRosterEntry.Name;
				}
				crewRosterRow.Root.anchoredPosition = new Vector2(0f, -52f - (float)i * 56f);
				float num2 = Mathf.Min(498f, Mathf.Ceil(crewRosterRow.Name.GetPreferredValues(crewRosterEntry.Name, 498f, 50f).x));
				crewRosterRow.Name.rectTransform.sizeDelta = new Vector2(Mathf.Max(1f, num2), 50f);
				if (crewRosterRow.Kick != null)
				{
					if (crewRosterRow.Kick.gameObject.activeSelf != crewRosterEntry.Kickable)
					{
						crewRosterRow.Kick.gameObject.SetActive(crewRosterEntry.Kickable);
					}
					crewRosterRow.Kick.interactable = crewRosterEntry.Kickable;
					((RectTransform)crewRosterRow.Kick.transform).anchoredPosition = new Vector2(RenderedNameWidth(crewRosterRow.Name, num2) + 14f + 24f, 0f);
					if (crewRosterEntry.Kickable)
					{
						crewRosterKickButtons.Add(crewRosterRow.Kick);
					}
				}
			}
			LinkCrewRosterNavigation();
		}

		public void HideCrewRoster()
		{
			if (crewRosterRoot != null && crewRosterRoot.gameObject.activeSelf)
			{
				crewRosterRoot.gameObject.SetActive(value: false);
			}
			crewRosterKick = null;
			crewRosterKickButtons.Clear();
			LinkCrewRosterNavigation();
		}

		public void PreferPauseActionFocus(bool gamepad)
		{
			if (!string.Equals(crewRosterFocusScreen, activeScreenName, StringComparison.Ordinal))
			{
				crewRosterFocusScreen = activeScreenName;
				crewRosterFocusPending = activeScreenName == "pause";
			}
			if (!crewRosterFocusPending || !gamepad || pauseScreen == null || !pauseScreen.interactable)
			{
				return;
			}
			EventSystem current = EventSystem.current;
			if (current == null)
			{
				return;
			}
			crewRosterFocusPending = false;
			GameObject currentSelectedGameObject = current.currentSelectedGameObject;
			bool flag = currentSelectedGameObject != null && crewRosterRoot != null && currentSelectedGameObject.transform.IsChildOf(crewRosterRoot);
			if (!(currentSelectedGameObject != null) || !currentSelectedGameObject.activeInHierarchy || flag)
			{
				Button button = FirstVisiblePauseAction();
				if (button != null)
				{
					current.SetSelectedGameObject(button.gameObject);
				}
			}
		}

		private bool EnsureCrewRoster(int rowCount)
		{
			if (pauseScreen == null || !buttonLookup.TryGetValue("pause_resume", out var value) || value?.label == null)
			{
				return false;
			}
			if (crewRosterRoot == null)
			{
				GameObject gameObject = new GameObject("Crew Roster", typeof(RectTransform));
				crewRosterRoot = (RectTransform)gameObject.transform;
				crewRosterRoot.SetParent(pauseScreen.transform, worldPositionStays: false);
				RectTransform rectTransform = crewRosterRoot;
				RectTransform rectTransform2 = crewRosterRoot;
				Vector2 vector = (crewRosterRoot.pivot = new Vector2(0f, 1f));
				Vector2 anchorMin = (rectTransform2.anchorMax = vector);
				rectTransform.anchorMin = anchorMin;
				crewRosterRoot.anchoredPosition = new Vector2(88f, -64f);
				crewRosterRoot.sizeDelta = new Vector2(560f, 388f);
				crewRosterRoot.SetAsLastSibling();
				crewRosterHeading = CloneCrewRosterLabel(value.label, crewRosterRoot, "Crew Roster Heading", 36f, 560f, 52f);
				crewRosterHeading.rectTransform.anchoredPosition = Vector2.zero;
				GameUiTypography.Apply(crewRosterHeading);
			}
			while (crewRosterRows.Count < rowCount)
			{
				CrewRosterRow crewRosterRow = CreateCrewRosterRow(value.label, crewRosterRows.Count);
				if (crewRosterRow == null)
				{
					return crewRosterRows.Count > 0;
				}
				crewRosterRows.Add(crewRosterRow);
			}
			return true;
		}

		private CrewRosterRow CreateCrewRosterRow(TMP_Text labelTemplate, int index)
		{
			RectTransform rectTransform = (RectTransform)new GameObject("Crew Roster Row " + index, typeof(RectTransform)).transform;
			rectTransform.SetParent(crewRosterRoot, worldPositionStays: false);
			Vector2 vector = (rectTransform.pivot = new Vector2(0f, 1f));
			Vector2 anchorMin = (rectTransform.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			rectTransform.sizeDelta = new Vector2(560f, 50f);
			TMP_Text tMP_Text = CloneCrewRosterLabel(labelTemplate, rectTransform, "Crew Member Name", 30f, 498f, 50f);
			tMP_Text.richText = false;
			tMP_Text.overflowMode = TextOverflowModes.Ellipsis;
			GameLocalization.KeepOriginal(tMP_Text);
			CrewRosterRow row = new CrewRosterRow
			{
				Root = rectTransform,
				Name = tMP_Text
			};
			Button button = SettingsButtonTemplate("wardrobe_face_1");
			if (button == null)
			{
				button = SettingsButtonTemplate("settings_apply");
			}
			if (button != null)
			{
				Button button2 = UnityEngine.Object.Instantiate(button, rectTransform, worldPositionStays: false);
				button2.name = "Crew Member Kick";
				ClearClonedControlEvents(button2.gameObject);
				button2.onClick.AddListener(() =>
				{
					if (row.Kick != null && row.Kick.interactable && row.Root.gameObject.activeInHierarchy)
					{
						crewRosterKick?.Invoke(row.ClientId, row.DisplayName);
					}
				});
				RectTransform rectTransform2 = (RectTransform)button2.transform;
				anchorMin = (rectTransform2.anchorMax = new Vector2(0f, 0.5f));
				rectTransform2.anchorMin = anchorMin;
				rectTransform2.pivot = new Vector2(0.5f, 0.5f);
				rectTransform2.sizeDelta = new Vector2(48f, 48f);
				rectTransform2.localScale = Vector3.one;
				TMP_Text componentInChildren = button2.GetComponentInChildren<TMP_Text>(includeInactive: true);
				if (componentInChildren != null)
				{
					componentInChildren.text = string.Empty;
					componentInChildren.raycastTarget = false;
				}
				GameObject obj = new GameObject("Kick icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
				RectTransform obj2 = (RectTransform)obj.transform;
				obj2.SetParent(rectTransform2, worldPositionStays: false);
				vector = (obj2.pivot = new Vector2(0.5f, 0.5f));
				anchorMin = (obj2.anchorMax = vector);
				obj2.anchorMin = anchorMin;
				obj2.anchoredPosition = Vector2.zero;
				obj2.sizeDelta = new Vector2(32f, 32f);
				Image component = obj.GetComponent<Image>();
				MinimalUiIcons.Set(component, "KickPlayer");
				component.color = Color.white;
				SetSelectedFill(button2, componentInChildren, selected: false);
				ProductionUiSfxRelay.Attach(button2.gameObject, isSlider: false);
				button2.gameObject.SetActive(value: false);
				row.Kick = button2;
				row.KickIcon = component;
			}
			GameUiTypography.Apply(rectTransform);
			return row;
		}

		private static TMP_Text CloneCrewRosterLabel(TMP_Text template, RectTransform parent, string objectName, float size, float width, float height)
		{
			TMP_Text tMP_Text = UnityEngine.Object.Instantiate(template, parent, worldPositionStays: false);
			tMP_Text.name = objectName;
			tMP_Text.gameObject.SetActive(value: true);
			RectTransform rectTransform = tMP_Text.rectTransform;
			Vector2 vector = (rectTransform.pivot = new Vector2(0f, 0.5f));
			Vector2 anchorMin = (rectTransform.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			if (objectName.EndsWith(" Heading", StringComparison.Ordinal))
			{
				vector = (rectTransform.pivot = new Vector2(0f, 1f));
				anchorMin = (rectTransform.anchorMax = vector);
				rectTransform.anchorMin = anchorMin;
			}
			rectTransform.anchoredPosition = Vector2.zero;
			rectTransform.sizeDelta = new Vector2(width, height);
			rectTransform.localScale = Vector3.one;
			tMP_Text.enableAutoSizing = false;
			tMP_Text.fontSize = size;
			tMP_Text.alignment = TextAlignmentOptions.MidlineLeft;
			tMP_Text.textWrappingMode = TextWrappingModes.NoWrap;
			tMP_Text.overflowMode = TextOverflowModes.Overflow;
			tMP_Text.margin = Vector4.zero;
			tMP_Text.color = Color.white;
			tMP_Text.raycastTarget = false;
			tMP_Text.text = string.Empty;
			HudOutline.Text(tMP_Text);
			return tMP_Text;
		}

		private static float RenderedNameWidth(TMP_Text label, float layoutWidth)
		{
			if (label == null || !label.isActiveAndEnabled)
			{
				return layoutWidth;
			}
			label.ForceMeshUpdate();
			float x = label.textBounds.max.x;
			if (!float.IsFinite(x) || !(x > 1f))
			{
				return layoutWidth;
			}
			return Mathf.Min(layoutWidth, Mathf.Ceil(x));
		}

		private Button FirstVisiblePauseAction()
		{
			string[] pauseActionOrder = PauseActionOrder;
			foreach (string key in pauseActionOrder)
			{
				if (buttonLookup.TryGetValue(key, out var value) && value?.button != null && value.button.gameObject.activeSelf && value.button.interactable)
				{
					return value.button;
				}
			}
			return null;
		}

		private void LinkCrewRosterNavigation()
		{
			List<Button> list = crewRosterKickButtons;
			Button selectOnRight = FirstVisiblePauseAction();
			for (int i = 0; i < list.Count; i++)
			{
				list[i].navigation = new Navigation
				{
					mode = Navigation.Mode.Explicit,
					selectOnUp = list[(i + list.Count - 1) % list.Count],
					selectOnDown = list[(i + 1) % list.Count],
					selectOnRight = selectOnRight
				};
			}
			Button button = ((list.Count > 0) ? list[0] : null);
			string[] pauseActionOrder = PauseActionOrder;
			foreach (string key in pauseActionOrder)
			{
				if (buttonLookup.TryGetValue(key, out var value) && !(value?.button == null) && value.button.gameObject.activeSelf)
				{
					Navigation navigation = value.button.navigation;
					if (navigation.mode == Navigation.Mode.Explicit && !(navigation.selectOnLeft == button))
					{
						navigation.selectOnLeft = button;
						value.button.navigation = navigation;
					}
				}
			}
		}

		public void SetDefaultControlHints(bool leftFree, bool rightFree, bool pushToTalk, string leftKey, string rightKey, string voiceKey)
		{
			string hintKeys = leftKey + "/" + rightKey;
			if (cleanLastHintKeys != hintKeys) { cleanLastHintKeys = hintKeys; cleanHintsUntil = Time.unscaledTime + 8f; }
			if (lookPromptRows.Length != 0 && !(lookPromptRows[0].root == null))
			{
				if (defaultHandsGroup == null)
				{
					defaultHandsRow = CloneDefaultControlRow("Hands controls", "Hands", 20f, out defaultHandsGroup, out var _);
					defaultVoiceRow = CloneDefaultControlRow("Voice control", "Microphone", -20f, out defaultVoiceGroup, out defaultVoiceIcon);
					defaultVoiceFill = UnityEngine.Object.Instantiate(defaultVoiceIcon, defaultVoiceIcon.transform.parent, worldPositionStays: false);
					defaultVoiceFill.name = "Voice amplitude fill";
					HudOutline.Remove(defaultVoiceFill);
					defaultVoiceFill.type = Image.Type.Filled;
					defaultVoiceFill.fillMethod = Image.FillMethod.Vertical;
					defaultVoiceFill.fillOrigin = 0;
					defaultVoiceFill.fillAmount = 0f;
					defaultVoiceFill.color = new Color(0.45f, 1f, 0.52f);
				}
				bool flag = gameplayHudVisible && activeScreenName == "gameplay";
				FadeDefaultControl(defaultHandsGroup, flag && (leftFree | rightFree) && Time.unscaledTime < cleanHintsUntil);
				FadeDefaultControl(defaultVoiceGroup, false);
				if (leftFree | rightFree)
				{
					ApplyRowKey(defaultHandsRow, (leftFree & rightFree) ? (leftKey + "/" + rightKey) : (leftFree ? leftKey : rightKey));
				}
				if (pushToTalk)
				{
					ApplyRowKey(defaultVoiceRow, voiceKey);
				}
				defaultVoiceFill.fillAmount = Mathf.Lerp(defaultVoiceFill.fillAmount, microphoneTargetLevel, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
				if (flag & pushToTalk)
				{
					microphoneTargetAlpha = 0f;
				}
			}
		}

		public void SetRoyaleScoreboardHint(bool shown, string key)
		{
			if (lookPromptRows.Length != 0 && !(lookPromptRows[0].root == null))
			{
				if (royaleScoreboardGroup == null)
				{
					royaleScoreboardRow = CloneDefaultControlRow("Scoreboard control", "Microphone", -60f, out royaleScoreboardGroup, out var actionIcon);
					MinimalUiIcons.Set(actionIcon, "RoyaleLeaderboard");
					actionIcon.color = Color.white;
				}
				bool flag = shown && gameplayHudVisible && activeScreenName == "gameplay";
				FadeDefaultControl(royaleScoreboardGroup, flag);
				if (flag)
				{
					ApplyRowKey(royaleScoreboardRow, key);
				}
			}
		}

		public void HideRoyaleScoreboardHint()
		{
			if (royaleScoreboardGroup != null)
			{
				royaleScoreboardGroup.alpha = 0f;
			}
		}

		private LookPromptRow CloneDefaultControlRow(string name, string resource, float y, out CanvasGroup group, out Image actionIcon)
		{
			Transform parent = ((gameplayScreen != null) ? gameplayScreen.transform : base.transform);
			GameObject gameObject = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
			RectTransform rectTransform = (RectTransform)gameObject.transform;
			rectTransform.SetParent(parent, worldPositionStays: false);
			Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0f, 0.5f));
			rectTransform.anchorMin = anchorMin;
			rectTransform.pivot = new Vector2(0f, 0.5f);
			rectTransform.anchoredPosition = new Vector2(18f, y * 0.875f);
			rectTransform.sizeDelta = new Vector2(190f, 34f);
			rectTransform.localScale = Vector3.one * 0.875f;
			group = gameObject.GetComponent<CanvasGroup>();
			group.alpha = 0f;
			CanvasGroup obj = group;
			bool interactable = (group.blocksRaycasts = false);
			obj.interactable = interactable;
			LookPromptRow lookPromptRow = lookPromptRows[0];
			GameObject root = UnityEngine.Object.Instantiate(lookPromptRow.root, rectTransform, worldPositionStays: false);
			root.name = "Input glyphs";
			root.SetActive(value: true);
			LookPromptRow result = new LookPromptRow
			{
				root = root,
				iconA = Copy<Image>(lookPromptRow.iconA),
				iconB = Copy<Image>(lookPromptRow.iconB),
				keyText = Copy<TMP_Text>(lookPromptRow.keyText),
				labelText = Copy<TMP_Text>(lookPromptRow.labelText)
			};
			if (result.labelText != null)
			{
				result.labelText.gameObject.SetActive(value: false);
			}
			RectTransform obj2 = (RectTransform)root.transform;
			Vector2 vector2 = (obj2.pivot = new Vector2(0f, 0.5f));
			anchorMin = (obj2.anchorMax = vector2);
			obj2.anchorMin = anchorMin;
			obj2.anchoredPosition = new Vector2(42f, 0f);
			obj2.sizeDelta = new Vector2(145f, 34f);
			obj2.localScale = Vector3.one;
			actionIcon = UnityEngine.Object.Instantiate(lookPromptRow.iconA, rectTransform, worldPositionStays: false);
			actionIcon.name = "Action icon";
			RectTransform rectTransform2 = actionIcon.rectTransform;
			vector2 = (rectTransform2.pivot = new Vector2(0f, 0.5f));
			anchorMin = (rectTransform2.anchorMax = vector2);
			rectTransform2.anchorMin = anchorMin;
			rectTransform2.anchoredPosition = Vector2.zero;
			rectTransform2.sizeDelta = new Vector2(32f, 32f);
			rectTransform2.localScale = Vector3.one;
			actionIcon.sprite = global::RecoveryArt.LoadSprite("UI/HudActions/" + resource);
			actionIcon.color = Color.white;
			actionIcon.preserveAspect = true;
			actionIcon.raycastTarget = false;
			actionIcon.gameObject.SetActive(value: true);
			HudOutline.Icon(actionIcon);
			Graphic[] componentsInChildren = gameObject.GetComponentsInChildren<Graphic>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].raycastTarget = false;
			}
			return result;
			T Copy<T>(T source) where T : Component
			{
				if (!(source == null))
				{
					Transform obj3 = FindDeepChild(root.transform, source.name);
					if ((object)obj3 == null)
					{
						return null;
					}
					return obj3.GetComponent<T>();
				}
				return null;
			}
		}

		private static void FadeDefaultControl(CanvasGroup group, bool visible)
		{
			float num = (visible ? 1 : 0);
			group.alpha = Mathf.Lerp(group.alpha, num, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
			if (Mathf.Abs(group.alpha - num) < 0.005f)
			{
				group.alpha = num;
			}
		}

		private bool StyleSettingsDropdownList(TMP_Dropdown dropdown)
		{
			if (dropdown == null || dropdown.template == null || !dropdown.template.TryGetComponent<Image>(out var component))
			{
				return false;
			}
			RectTransform template = dropdown.template;
			if (template.Find("Dropdown List Border") != null)
			{
				return true;
			}
			if (!SettingsBorderArtReady)
			{
				return false;
			}
			Sprite sprite = LoadSettingsArt("PanelBorder");
			Sprite sprite2 = LoadSettingsArt("PanelBorderFill");
			Sprite sprite3 = LoadSettingsArt("WideFieldBorder");
			Sprite sprite4 = LoadSettingsArt("WideFieldBorderFill");
			if (sprite == null || sprite2 == null || sprite3 == null || sprite4 == null)
			{
				return false;
			}
			Transform transform = template.Find("Reference Border Overlay");
			if ((object)transform != null)
			{
				UnityEngine.Object.DestroyImmediate(transform.gameObject);
			}
			if (component.TryGetComponent<Shadow>(out var component2))
			{
				component2.enabled = false;
			}
			FitSettingsArt(sprite, template.rect.size, out var type, out var outset);
			float num = SettingsArtPixelsPerUnit(sprite);
			component.sprite = sprite2;
			component.type = type;
			component.pixelsPerUnitMultiplier = num;
			component.fillCenter = true;
			component.preserveAspect = false;
			component.color = DropdownListBacking;
			component.material = null;
			SettingsArtOutset.Apply(component, outset);
			Image image = AddSettingsArtImage(template, "Dropdown List Glass", sprite2, type, num, outset, settingsGlassFill, raycast: false, mark: false);
			if (settingsGlassMaterial != null)
			{
				image.material = settingsGlassMaterial;
			}
			image.transform.SetAsFirstSibling();
			AddSettingsArtImage(template, "Dropdown List Border", sprite, type, num, outset, Color.white, raycast: false, mark: false).transform.SetAsLastSibling();
			if (dropdown.itemText != null)
			{
				Toggle componentInParent = dropdown.itemText.GetComponentInParent<Toggle>(includeInactive: true);
				if ((object)componentInParent != null)
				{
					StyleDropdownChoice(dropdown.itemText, componentInParent, sprite3, sprite4, SettingsArtPixelsPerUnit(sprite3));
				}
			}
			if (template.TryGetComponent<ScrollRect>(out var component3))
			{
				Scrollbar verticalScrollbar = component3.verticalScrollbar;
				if ((object)verticalScrollbar != null)
				{
					if (verticalScrollbar.TryGetComponent<Image>(out var component4))
					{
						component4.color = DropdownScrollTrack;
						component4.material = null;
					}
					if (verticalScrollbar.handleRect != null && verticalScrollbar.handleRect.TryGetComponent<Image>(out var component5))
					{
						component5.color = DropdownScrollGrip;
						component5.material = null;
					}
					ColorBlock colors = verticalScrollbar.colors;
					Color color = (colors.selectedColor = Color.white);
					Color normalColor = (colors.highlightedColor = color);
					colors.normalColor = normalColor;
					colors.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
					colors.colorMultiplier = 1f;
					verticalScrollbar.colors = colors;
				}
			}
			return true;
		}

		private static void StyleDropdownChoice(TMP_Text label, Toggle item, Sprite outline, Sprite pill, float ppu)
		{
			RectTransform rectTransform = (RectTransform)item.transform;
			if (rectTransform.parent is RectTransform rectTransform2)
			{
				if (rectTransform2.parent is RectTransform rectTransform3 && rectTransform3.anchorMin == Vector2.zero && rectTransform3.anchorMax == Vector2.one)
				{
					rectTransform3.offsetMin = new Vector2(rectTransform3.offsetMin.x, 0f);
					rectTransform3.offsetMax = new Vector2(rectTransform3.offsetMax.x, 0f);
				}
				float num = ((rectTransform.rect.height > 1f) ? rectTransform.rect.height : 36f);
				rectTransform2.anchorMin = new Vector2(0f, 1f);
				rectTransform2.anchorMax = Vector2.one;
				rectTransform2.pivot = new Vector2(0.5f, 1f);
				rectTransform2.anchoredPosition = Vector2.zero;
				rectTransform2.sizeDelta = new Vector2(0f, num + 16f);
				rectTransform.anchorMin = new Vector2(0f, 0.5f);
				rectTransform.anchorMax = new Vector2(1f, 0.5f);
				rectTransform.pivot = new Vector2(0.5f, 0.5f);
				rectTransform.anchoredPosition = Vector2.zero;
				rectTransform.sizeDelta = new Vector2(-16f, num);
			}
			if (item.targetGraphic is Image image)
			{
				StretchChoiceFill(image, outline, ppu, Color.white);
			}
			ColorBlock colors = item.colors;
			colors.normalColor = new Color(1f, 1f, 1f, 0f);
			colors.highlightedColor = Color.white;
			colors.selectedColor = colors.highlightedColor;
			colors.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
			colors.disabledColor = colors.normalColor;
			colors.colorMultiplier = 1f;
			item.colors = colors;
			if (item.graphic is Image image2)
			{
				StretchChoiceFill(image2, pill, ppu, TabActive);
			}
			RectTransform rectTransform4 = label.rectTransform;
			rectTransform4.anchorMin = Vector2.zero;
			rectTransform4.anchorMax = Vector2.one;
			rectTransform4.offsetMin = new Vector2(18f, 2f);
			rectTransform4.offsetMax = new Vector2(-14f, -2f);
			label.alignment = TextAlignmentOptions.MidlineLeft;
			label.textWrappingMode = TextWrappingModes.NoWrap;
			label.overflowMode = TextOverflowModes.Ellipsis;
			SettingsDropdownChoice.Attach(item, label, TabActiveText, label.color);
		}

		private static void StretchChoiceFill(Image image, Sprite pill, float ppu, Color color)
		{
			RectTransform rectTransform = image.rectTransform;
			rectTransform.anchorMin = Vector2.zero;
			rectTransform.anchorMax = Vector2.one;
			Vector2 offsetMin = (rectTransform.offsetMax = Vector2.zero);
			rectTransform.offsetMin = offsetMin;
			rectTransform.localScale = Vector3.one;
			image.sprite = pill;
			image.type = Image.Type.Sliced;
			image.pixelsPerUnitMultiplier = ppu;
			image.fillCenter = true;
			image.preserveAspect = false;
			image.material = null;
			image.color = color;
		}

		private void EnsureEndlessRegrowSetting()
		{
			if (!Application.isPlaying || SettingsRowTemplate("game_endless_regrow") != null)
			{
				return;
			}
			SettingsRow settingsRow = SettingsRowTemplate("game_day_night");
			if (settingsRow?.root == null)
			{
				return;
			}
			SettingsRow settingsRow2 = CloneSettingsRow("gfx_shadow_resolution", settingsRow.root.transform.parent);
			if (settingsRow2 != null)
			{
				settingsRow2.id = "game_endless_regrow";
				settingsRow2.root.name = "Endless regrowth setting";
				settingsRow2.root.transform.SetSiblingIndex(settingsRow.root.transform.GetSiblingIndex() + 1);
				if (settingsRow2.previous != null)
				{
					settingsRow2.previous.name = "game_endless_regrow_prev";
				}
				if (settingsRow2.next != null)
				{
					settingsRow2.next.name = "game_endless_regrow_next";
				}
				settingsRows = new List<SettingsRow>(settingsRows) { settingsRow2 }.ToArray();
				buttons = new List<NamedButton>(buttons)
				{
					new NamedButton
					{
						id = settingsRow2.id,
						button = settingsRow2.control,
						label = settingsRow2.value
					},
					new NamedButton
					{
						id = settingsRow2.id + "_prev",
						button = settingsRow2.previous
					},
					new NamedButton
					{
						id = settingsRow2.id + "_next",
						button = settingsRow2.next
					}
				}.ToArray();
				GameUiTypography.Apply(settingsRow2.root.transform);
			}
		}

		public void SetFanCharge(bool visible, float fraction)
		{
			if (visible && fanChargeTrack == null && hudCrosshair != null)
			{
				bool active = jetpackFuelTrack != null && jetpackFuelTrack.gameObject.activeSelf;
				if (jetpackFuelTrack == null)
				{
					SetJetpackFuel(visible: true, 1f);
				}
				fanChargeTrack = UnityEngine.Object.Instantiate(jetpackFuelTrack, jetpackFuelTrack.transform.parent);
				fanChargeTrack.name = "Fan battery";
				fanChargeFill = fanChargeTrack.transform.GetChild(0).GetComponent<Image>();
				RectTransform rectTransform = fanChargeTrack.rectTransform;
				Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0.5f, 0f));
				rectTransform.anchorMin = anchorMin;
				rectTransform.anchoredPosition = new Vector2(0f, 120f);
				rectTransform.sizeDelta = new Vector2(160f, 6f);
				fanChargeTrack.color = new Color(1f, 1f, 1f, 0.2f);
				fanChargeFill.color = Color.white;
				jetpackFuelTrack.gameObject.SetActive(active);
				if (textLookup.TryGetValue("hud_money", out var value) && value != null)
				{
					fanChargePercent = UnityEngine.Object.Instantiate(value, rectTransform);
					fanChargePercent.name = "Charge percentage";
					fanChargePercent.raycastTarget = false;
					fanChargePercent.alignment = TextAlignmentOptions.Center;
					fanChargePercent.fontSize = 18f;
					fanChargePercent.enableAutoSizing = false;
					fanChargePercent.color = Color.white;
					RectTransform rectTransform2 = fanChargePercent.rectTransform;
					anchorMin = (fanChargePercent.rectTransform.anchorMax = new Vector2(0.5f, 0.5f));
					rectTransform2.anchorMin = anchorMin;
					fanChargePercent.rectTransform.sizeDelta = new Vector2(100f, 24f);
					fanChargePercent.rectTransform.anchoredPosition = new Vector2(0f, 18f);
					fanChargePercent.gameObject.SetActive(value: true);
				}
			}
			if (!(fanChargeTrack == null))
			{
				fanChargeTrack.gameObject.SetActive(visible && gameplayHudVisible && activeScreenName == "gameplay");
				bool flag = jetpackFuelTrack != null && jetpackFuelTrack.gameObject.activeSelf;
				fanChargeTrack.rectTransform.anchoredPosition = new Vector2(0f, (flag ? 164f : 120f) + BottomCentreLift);
				fanChargeFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
				int num = Mathf.CeilToInt(Mathf.Clamp01(fraction) * 100f);
				if (fanChargePercent != null && num != lastFanPercent)
				{
					lastFanPercent = num;
					fanChargePercent.SetText("{0}%", num);
				}
			}
		}

		public void SetLoadRecapAction(string caption, bool visible, UnityAction action)
		{
			if (((loadRecapButton == null) & visible) && buttonLookup.TryGetValue("load_game", out var value))
			{
				loadRecapButton = UnityEngine.Object.Instantiate(value.button, value.button.transform.parent);
				loadRecapButton.name = "load_original_recap";
				loadRecapLabel = loadRecapButton.GetComponentInChildren<TMP_Text>(includeInactive: true);
				RectTransform rectTransform = (RectTransform)loadRecapButton.transform;
				if (menuRevampApplied)
				{
					LayoutLoadPanel();
				}
				else
				{
					rectTransform.anchoredPosition = new Vector2(390f, -292f);
				}
			}
			if (!(loadRecapButton == null))
			{
				loadRecapButton.gameObject.SetActive(visible);
				loadRecapButton.onClick.RemoveAllListeners();
				loadRecapButton.onClick.AddListener(action);
				SetText(loadRecapLabel, caption);
			}
		}

		public void ApplyHudScale(float scale)
		{
			if (gameplayScreen == null || !(gameplayScreen.transform is RectTransform rectTransform))
			{
				return;
			}
			scale = Mathf.Clamp(scale, 0.6f, 1.5f);
			Vector2 vector = ((rectTransform.parent is RectTransform { rect: var rect }) ? rect.size : Vector2.zero);
			if (!hudLayoutCaptured)
			{
				if (Mathf.Abs(scale - 1f) < 0.001f)
				{
					return;
				}
				hudAnchorMin = rectTransform.anchorMin;
				hudAnchorMax = rectTransform.anchorMax;
				hudPivot = rectTransform.pivot;
				hudSizeDelta = rectTransform.sizeDelta;
				hudLocalScale = rectTransform.localScale;
				hudLayoutCaptured = true;
			}
			else if (Mathf.Abs(scale - appliedHudScale) < 0.001f && vector == appliedHudParentSize)
			{
				return;
			}
			appliedHudScale = scale;
			appliedHudParentSize = vector;
			if (Mathf.Abs(scale - 1f) < 0.001f)
			{
				rectTransform.anchorMin = hudAnchorMin;
				rectTransform.anchorMax = hudAnchorMax;
				rectTransform.pivot = hudPivot;
				rectTransform.sizeDelta = hudSizeDelta;
				rectTransform.localScale = hudLocalScale;
			}
			else
			{
				rectTransform.anchorMin = Vector2.zero;
				rectTransform.anchorMax = Vector2.one;
				rectTransform.pivot = new Vector2(0.5f, 0.5f);
				rectTransform.sizeDelta = vector * (1f / scale - 1f);
				rectTransform.localScale = new Vector3(scale, scale, 1f);
			}
		}

		public bool EnsureJoinFilters(Action<int> modeChosen, Action<int> playersChosen, Action<int> pingChosen, Action<string> toggled)
		{
			joinModeChosen = modeChosen;
			joinPlayersChosen = playersChosen;
			joinPingChosen = pingChosen;
			joinFilterToggled = toggled;
			if (joinFilterRow != null)
			{
				return true;
			}
			if (!Application.isPlaying || findLobbyScreen == null || !(FindDeepChild(findLobbyScreen.transform, "Join Panel") is RectTransform parent))
			{
				return false;
			}
			Button button = SettingsButtonTemplate("settings_graphics");
			SettingsRow pillRow = SettingsRowTemplate("gfx_shadows") ?? SettingsRowTemplate("general_language");
			if (vanSortDropdown == null || button == null)
			{
				return false;
			}
			GameObject gameObject = new GameObject("Join Filters", typeof(RectTransform));
			joinFilterRow = (RectTransform)gameObject.transform;
			joinFilterRow.SetParent(parent, worldPositionStays: false);
			joinFilterRow.localScale = Vector3.one;
			joinModeFilter = CloneJoinFilterDropdown("Join mode filter", pillRow, (int index) =>
			{
				joinModeChosen?.Invoke(index);
			});
			joinPlayersFilter = CloneJoinFilterDropdown("Join players filter", pillRow, (int index) =>
			{
				joinPlayersChosen?.Invoke(index);
			});
			joinPingFilter = CloneJoinFilterDropdown("Join ping filter", pillRow, (int index) =>
			{
				joinPingChosen?.Invoke(index);
			});
			List<NamedButton> list = new List<NamedButton>(buttons);
			Button button2 = UnityEngine.Object.Instantiate(button, joinFilterRow, worldPositionStays: false);
			button2.name = "join_filter_full";
			ClearClonedControlEvents(button2.gameObject);
			TMP_Text componentInChildren = button2.GetComponentInChildren<TMP_Text>(includeInactive: true);
			if (componentInChildren != null)
			{
				RectTransform rectTransform = componentInChildren.rectTransform;
				rectTransform.anchorMin = Vector2.zero;
				rectTransform.anchorMax = Vector2.one;
				rectTransform.offsetMin = new Vector2(10f, 3f);
				rectTransform.offsetMax = new Vector2(-10f, -3f);
				componentInChildren.enableAutoSizing = true;
				componentInChildren.fontSizeMin = 16f;
				componentInChildren.fontSizeMax = 24f;
				componentInChildren.fontSize = 24f;
				componentInChildren.alignment = TextAlignmentOptions.Center;
				componentInChildren.textWrappingMode = TextWrappingModes.NoWrap;
				GameLocalization.KeepOriginal(componentInChildren);
			}
			button2.onClick.AddListener(() =>
			{
				joinFilterToggled?.Invoke("join_filter_full");
			});
			button2.navigation = new Navigation
			{
				mode = Navigation.Mode.Automatic
			};
			button2.interactable = true;
			button2.gameObject.SetActive(value: true);
			ProductionUiSfxRelay.Attach(button2.gameObject, isSlider: false);
			AddRuntimeButton(list, "join_filter_full", button2.transform);
			joinFilterSwitches["join_filter_full"] = button2;
			buttons = list.ToArray();
			RebuildLookup();
			GameUiTypography.Apply(joinFilterRow);
			if (menuRevampApplied)
			{
				LayoutJoinPanel();
			}
			return true;
		}

		private TMP_Dropdown CloneJoinFilterDropdown(string name, SettingsRow pillRow, Action<int> chosen)
		{
			GameObject obj = UnityEngine.Object.Instantiate(vanSortDropdown.gameObject, joinFilterRow, worldPositionStays: false);
			obj.name = name;
			ClearClonedControlEvents(obj);
			TMP_Dropdown component = obj.GetComponent<TMP_Dropdown>();
			component.onValueChanged = new TMP_Dropdown.DropdownEvent();
			component.ClearOptions();
			component.onValueChanged.AddListener((int index) =>
			{
				chosen(index);
			});
			component.navigation = new Navigation
			{
				mode = Navigation.Mode.Automatic
			};
			component.interactable = true;
			Transform pill = ((pillRow?.root != null) ? pillRow.root.transform.Find("Value Pill") : null);
			MatchSettingsChoiceStyle(component, pill, (pillRow?.root != null) ? pillRow.root.GetComponent<Button>() : null);
			if (FindDeepChild(obj.transform, "Arrow") is RectTransform rectTransform)
			{
				Vector2 vector = (rectTransform.pivot = new Vector2(1f, 0.5f));
				Vector2 anchorMin = (rectTransform.anchorMax = vector);
				rectTransform.anchorMin = anchorMin;
				rectTransform.anchoredPosition = new Vector2(-12f, -1f);
			}
			if (component.template != null)
			{
				RectTransform template = component.template;
				Vector2 anchorMin = (template.anchorMax = Vector2.zero);
				template.anchorMin = anchorMin;
				template.pivot = new Vector2(0f, 1f);
				template.anchoredPosition = new Vector2(0f, -6f);
				template.sizeDelta = new Vector2(320f, 462f);
			}
			if (component.itemText != null)
			{
				component.itemText.enableAutoSizing = true;
				component.itemText.fontSizeMax = Mathf.Min((component.itemText.fontSizeMax > 0f) ? component.itemText.fontSizeMax : 24f, 24f);
				component.itemText.fontSizeMin = 14f;
				component.itemText.overflowMode = TextOverflowModes.Ellipsis;
			}
			StyleSettingsDropdownList(component);
			if (component.captionText != null)
			{
				GameLocalization.KeepOriginal(component.captionText);
			}
			if (component.itemText != null)
			{
				GameLocalization.KeepOriginal(component.itemText);
			}
			obj.SetActive(value: true);
			ProductionUiSfxRelay.Attach(obj, isSlider: false);
			return component;
		}

		public void SetJoinFilterOptions(IReadOnlyList<string> modes, IReadOnlyList<string> players, IReadOnlyList<string> pings)
		{
			SetDropdownOptions(joinModeFilter, modes);
			SetDropdownOptions(joinPlayersFilter, players);
			SetDropdownOptions(joinPingFilter, pings);
		}

		private static void SetDropdownOptions(TMP_Dropdown dropdown, IReadOnlyList<string> labels)
		{
			if (dropdown == null || labels == null)
			{
				return;
			}
			List<TMP_Dropdown.OptionData> list = new List<TMP_Dropdown.OptionData>(labels.Count);
			foreach (string label in labels)
			{
				list.Add(new TMP_Dropdown.OptionData(label));
			}
			int value = dropdown.value;
			dropdown.options = list;
			dropdown.SetValueWithoutNotify(Mathf.Clamp(value, 0, Mathf.Max(0, list.Count - 1)));
			dropdown.RefreshShownValue();
		}

		public void SetJoinFilterChoices(int mode, int players, int ping)
		{
			if (joinModeFilter != null && joinModeFilter.value != mode)
			{
				joinModeFilter.SetValueWithoutNotify(mode);
			}
			if (joinPlayersFilter != null && joinPlayersFilter.value != players)
			{
				joinPlayersFilter.SetValueWithoutNotify(players);
			}
			if (joinPingFilter != null && joinPingFilter.value != ping)
			{
				joinPingFilter.SetValueWithoutNotify(ping);
			}
		}

		public void SetJoinFilterSwitch(string id, string label, bool on)
		{
			if (joinFilterSwitches.TryGetValue(id, out var value) && !(value == null))
			{
				TMP_Text componentInChildren = value.GetComponentInChildren<TMP_Text>(includeInactive: true);
				if (componentInChildren != null && componentInChildren.text != label)
				{
					componentInChildren.text = label;
				}
				SetSelectedFill(value, componentInChildren, on);
			}
		}

		private float LayoutJoinFilters(float top, float inner)
		{
			if (joinFilterRow == null)
			{
				return 0f;
			}
			PlaceCentered(joinFilterRow, 0f, top - 30f - 23f, inner, 46f);
			float[] array = new float[4] { 270f, 210f, 280f, 210f };
			float num = -12f;
			float[] array2 = array;
			foreach (float num2 in array2)
			{
				num += num2 + 12f;
			}
			float num3 = Mathf.Min(1f, inner / num);
			float num4 = (0f - inner) * 0.5f;
			RectTransform[] array3 = new RectTransform[4]
			{
				(joinModeFilter != null) ? ((RectTransform)joinModeFilter.transform) : null,
				(joinPlayersFilter != null) ? ((RectTransform)joinPlayersFilter.transform) : null,
				(joinPingFilter != null) ? ((RectTransform)joinPingFilter.transform) : null,
				(joinFilterSwitches.TryGetValue("join_filter_full", out var value) && value != null) ? ((RectTransform)value.transform) : null
			};
			for (int j = 0; j < array3.Length; j++)
			{
				float num5 = array[j] * num3;
				PlaceCentered(array3[j], num4 + num5 * 0.5f, 0f, num5, 46f);
				num4 += num5 + 12f * num3;
			}
			return 58f;
		}

		public void SetJoinSessionHeader()
		{
			if (findLobbyScreen == null)
			{
				return;
			}
			Transform transform = FindDeepChild(findLobbyScreen.transform, "Join Table Header");
			if (transform == null || !transform.TryGetComponent<TMP_Text>(out var component))
			{
				return;
			}
			if (joinHeaderLanguage != GameLocalization.CurrentCode || joinHeaderText == null)
			{
				string[] array = new string[6] { "Name", "Game mode", "Ping", "Haystack size", "Players", "Session length" };
				float width = component.rectTransform.rect.width;
				bool flag = width > (float)JoinColumns[JoinColumns.Length - 1];
				StringBuilder stringBuilder = new StringBuilder();
				for (int i = 0; i < array.Length; i++)
				{
					float room = ((i + 1 < array.Length) ? JoinColumnRoom(i) : (flag ? (width - (float)JoinColumns[i]) : float.MaxValue));
					stringBuilder.Append("<pos=").Append(JoinColumns[i]).Append('>')
						.Append(FitJoinCaption(component, GameLocalization.Text(array[i]).ToUpperInvariant(), room));
				}
				joinHeaderText = stringBuilder.ToString();
				joinHeaderLanguage = (flag ? GameLocalization.CurrentCode : null);
			}
			if (component.text != joinHeaderText)
			{
				component.text = joinHeaderText;
			}
		}

		private static string FitJoinCaption(TMP_Text label, string caption, float room)
		{
			float x = label.GetPreferredValues(caption).x;
			if (x <= room)
			{
				return caption;
			}
			int percent = Mathf.FloorToInt(Mathf.Max(0.75f, room / x) * 100f);
			return FitJoinText(label, caption, room, (string text) => "<size=" + percent + "%>" + text + "</size>");
		}

		internal static float JoinColumnRoom(int column)
		{
			if (column + 1 >= JoinColumns.Length)
			{
				return float.MaxValue;
			}
			return (float)(JoinColumns[column + 1] - JoinColumns[column]) - 18f;
		}

		internal string FitJoinRowText(string text, float room, Func<string, string> cell)
		{
			if (joinRowLabel == null)
			{
				joinRowLabel = SettingsButtonTemplate("join_lobby_0")?.GetComponentInChildren<TMP_Text>(includeInactive: true);
			}
			return FitJoinText(joinRowLabel, text, room, cell);
		}

		internal static string FitJoinText(TMP_Text label, string text, float room, Func<string, string> cell)
		{
			if (text == null)
			{
				text = string.Empty;
			}
			string text2 = cell(text);
			if (label == null || label.GetPreferredValues(text2).x <= room)
			{
				return text2;
			}
			int num = 0;
			int num2 = text.Length - 1;
			while (num < num2)
			{
				int num3 = (num + num2 + 1) / 2;
				if (label.GetPreferredValues(cell(CutJoinText(text, num3))).x <= room)
				{
					num = num3;
				}
				else
				{
					num2 = num3 - 1;
				}
			}
			return cell(CutJoinText(text, num));
		}

		internal static string CutJoinText(string value, int length)
		{
			if (value == null)
			{
				value = string.Empty;
			}
			length = Mathf.Clamp(length, 0, value.Length);
			if (length > 0 && length < value.Length && char.IsHighSurrogate(value[length - 1]))
			{
				length--;
			}
			return value.Substring(0, length).TrimEnd() + "...";
		}

		public void EnsureJoinSearch(Action<string> changed)
		{
			joinSearchChanged = changed;
			if (joinSearchField != null || findLobbyScreen == null)
			{
				return;
			}
			TMP_InputField tMP_InputField = SettingsRowTemplate("gfx_render_scale")?.input;
			Button button = SettingsButtonTemplate("join_tab_friends");
			if (tMP_InputField == null || button == null)
			{
				return;
			}
			joinSearchField = UnityEngine.Object.Instantiate(tMP_InputField, button.transform.parent, worldPositionStays: false);
			joinSearchField.name = "Join search";
			ClearClonedControlEvents(joinSearchField.gameObject);
			PlaceCentered((RectTransform)joinSearchField.transform, 426.5f, 447f, 307f, 46f);
			joinSearchField.transform.localScale = Vector3.one;
			joinSearchField.contentType = TMP_InputField.ContentType.Standard;
			joinSearchField.lineType = TMP_InputField.LineType.SingleLine;
			joinSearchField.characterLimit = 40;
			joinSearchField.SetTextWithoutNotify(string.Empty);
			if (joinSearchField.textViewport != null)
			{
				RectTransform textViewport = joinSearchField.textViewport;
				textViewport.anchorMin = Vector2.zero;
				textViewport.anchorMax = Vector2.one;
				textViewport.offsetMin = new Vector2(52f, 4f);
				textViewport.offsetMax = new Vector2(-16f, -4f);
			}
			if (joinSearchField.textComponent != null)
			{
				RectTransform rectTransform = joinSearchField.textComponent.rectTransform;
				rectTransform.anchorMin = Vector2.zero;
				rectTransform.anchorMax = Vector2.one;
				Vector2 offsetMin = (rectTransform.offsetMax = Vector2.zero);
				rectTransform.offsetMin = offsetMin;
				joinSearchField.textComponent.alignment = TextAlignmentOptions.MidlineLeft;
				joinSearchField.textComponent.enableAutoSizing = false;
				joinSearchField.textComponent.fontSize = 24f;
			}
			Sprite sprite = null;
			Sprite[] array = Resources.LoadAll<Sprite>("UI/MinimalIcons/FilterIcons");
			foreach (Sprite sprite2 in array)
			{
				if (sprite2.name == "Search")
				{
					sprite = sprite2;
				}
			}
			if (sprite != null)
			{
				Image component = new GameObject("Search icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
				component.transform.SetParent(joinSearchField.transform, worldPositionStays: false);
				component.sprite = sprite;
				component.preserveAspect = true;
				component.raycastTarget = false;
				component.color = new Color(1f, 1f, 1f, 0.8f);
				RectTransform rectTransform2 = component.rectTransform;
				Vector2 offsetMin = (rectTransform2.anchorMax = new Vector2(0f, 0.5f));
				rectTransform2.anchorMin = offsetMin;
				rectTransform2.pivot = new Vector2(0.5f, 0.5f);
				rectTransform2.anchoredPosition = new Vector2(28f, 0f);
				rectTransform2.sizeDelta = new Vector2(26f, 26f);
			}
			TMP_Text tMP_Text = SettingsRowTemplate("gfx_shadows")?.label;
			if (tMP_Text != null)
			{
				if (joinSearchField.placeholder != null)
				{
					joinSearchField.placeholder.gameObject.SetActive(value: false);
				}
				TMP_Text tMP_Text2 = UnityEngine.Object.Instantiate(tMP_Text, (joinSearchField.textViewport != null) ? joinSearchField.textViewport : joinSearchField.transform, worldPositionStays: false);
				tMP_Text2.name = "Search placeholder";
				RectTransform rectTransform3 = tMP_Text2.rectTransform;
				rectTransform3.anchorMin = Vector2.zero;
				rectTransform3.anchorMax = Vector2.one;
				Vector2 offsetMin = (rectTransform3.offsetMax = Vector2.zero);
				rectTransform3.offsetMin = offsetMin;
				rectTransform3.localScale = Vector3.one;
				tMP_Text2.alignment = TextAlignmentOptions.MidlineLeft;
				tMP_Text2.enableAutoSizing = false;
				tMP_Text2.fontSize = 24f;
				tMP_Text2.color = new Color(1f, 1f, 1f, 0.45f);
				tMP_Text2.raycastTarget = false;
				GameLocalization.KeepOriginal(tMP_Text2);
				tMP_Text2.text = GameLocalization.Text("Search");
				tMP_Text2.gameObject.SetActive(value: true);
				joinSearchField.placeholder = tMP_Text2;
			}
			joinSearchField.onValueChanged.AddListener((string value) =>
			{
				joinSearchChanged?.Invoke(value);
			});
			joinSearchField.interactable = true;
			joinSearchField.gameObject.SetActive(value: true);
			ProductionUiSfxRelay.Attach(joinSearchField.gameObject, isSlider: false);
		}

		public void ClearJoinSearch()
		{
			if (joinSearchField != null)
			{
				joinSearchField.SetTextWithoutNotify(string.Empty);
			}
		}

		public void ResetJoinSessionScroll()
		{
			if (!(joinSessionsScroll == null))
			{
				joinSessionsScroll.StopMovement();
				joinSessionsScroll.verticalNormalizedPosition = 1f;
			}
		}

		public int EnsureJoinSessionList(int count, Action<int> select, Action loadMore = null)
		{
			joinLoadMore = loadMore;
			Button button = SettingsButtonTemplate("join_lobby_0");
			if (button == null)
			{
				return 0;
			}
			bool flag = joinSessionsScroll == null;
			if (joinSessionsScroll == null)
			{
				GameObject gameObject = new GameObject("Sessions Scroll", typeof(RectTransform), typeof(ScrollRect));
				RectTransform rectTransform = (RectTransform)gameObject.transform;
				rectTransform.SetParent(button.transform.parent, worldPositionStays: false);
				rectTransform.sizeDelta = new Vector2(1320f, 432f);
				rectTransform.anchoredPosition = new Vector2(0f, 66f);
				GameObject obj = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
				RectTransform rectTransform2 = (RectTransform)obj.transform;
				rectTransform2.SetParent(rectTransform, worldPositionStays: false);
				rectTransform2.anchorMin = Vector2.zero;
				rectTransform2.anchorMax = Vector2.one;
				rectTransform2.offsetMin = Vector2.zero;
				rectTransform2.offsetMax = new Vector2(-18f, 0f);
				obj.GetComponent<Image>().color = Color.clear;
				RectTransform rectTransform3 = (RectTransform)new GameObject("Sessions", typeof(RectTransform)).transform;
				rectTransform3.SetParent(rectTransform2, worldPositionStays: false);
				rectTransform3.anchorMin = new Vector2(0f, 1f);
				rectTransform3.anchorMax = Vector2.one;
				rectTransform3.pivot = new Vector2(0.5f, 1f);
				joinSessionsScroll = gameObject.GetComponent<ScrollRect>();
				joinSessionsScroll.viewport = rectTransform2;
				joinSessionsScroll.content = rectTransform3;
				joinSessionsScroll.horizontal = false;
				joinSessionsScroll.movementType = ScrollRect.MovementType.Clamped;
				joinSessionsScroll.scrollSensitivity = 35f;
				joinSessionsScroll.onValueChanged.AddListener((Vector2 position) =>
				{
					RefreshScrollableText(joinSessionsScroll);
					if (position.y <= 0.03f)
					{
						joinLoadMore?.Invoke();
					}
				});
				EnsureVerticalScrollbar(joinSessionsScroll);
				LetListOutlinesBleed(joinSessionsScroll);
				if (menuRevampApplied)
				{
					LayoutJoinPanel();
				}
			}
			int num = Mathf.Max(8, count);
			if (joinSessionRows.Count < num)
			{
				List<NamedButton> list = new List<NamedButton>(buttons);
				for (int num2 = joinSessionRows.Count; num2 < num; num2++)
				{
					string id = "join_lobby_" + num2;
					Button button2 = SettingsButtonTemplate(id);
					if (button2 == null)
					{
						button2 = UnityEngine.Object.Instantiate(button, joinSessionsScroll.content, worldPositionStays: false);
						ClearClonedControlEvents(button2.gameObject);
						button2.name = id;
						AddRuntimeButton(list, id, button2.transform);
					}
					RectTransform obj2 = (RectTransform)button2.transform;
					obj2.SetParent(joinSessionsScroll.content, worldPositionStays: false);
					obj2.anchorMin = new Vector2(0f, 1f);
					obj2.anchorMax = Vector2.one;
					obj2.pivot = new Vector2(0.5f, 1f);
					obj2.sizeDelta = new Vector2(-4f, 48f);
					obj2.anchoredPosition = new Vector2(0f, (float)(-num2) * 66f);
					int index = num2;
					button2.onClick.RemoveAllListeners();
					button2.onClick.AddListener(() =>
					{
						select(index);
					});
					EventTrigger component = button2.GetComponent<EventTrigger>();
					if (component != null)
					{
						EventTrigger.Entry entry = new EventTrigger.Entry
						{
							eventID = EventTriggerType.Scroll
						};
						entry.callback.AddListener((BaseEventData e) =>
						{
							joinSessionsScroll.OnScroll((PointerEventData)e);
						});
						component.triggers.Add(entry);
					}
					joinSessionRows.Add(button2);
				}
				buttons = list.ToArray();
				RebuildLookup();
			}
			Vector2 anchoredPosition = joinSessionsScroll.content.anchoredPosition;
			joinSessionsScroll.content.sizeDelta = new Vector2(0f, Mathf.Max(432f, (float)count * 66f));
			joinSessionsScroll.content.anchoredPosition = anchoredPosition;
			if (flag)
			{
				joinSessionsScroll.verticalNormalizedPosition = 1f;
			}
			RefreshScrollableText(joinSessionsScroll);
			return joinSessionRows.Count;
		}

		private void EnsureLeaderboardTabs()
		{
			if (leaderboardScreen == null || SettingsButtonTemplate("leaderboard_hay") != null)
			{
				return;
			}
			Button template = SettingsButtonTemplate("settings_graphics");
			if (template == null)
			{
				return;
			}
			Transform panel = null;
			TMP_Text[] componentsInChildren = leaderboardScreen.GetComponentsInChildren<TMP_Text>(includeInactive: true);
			foreach (TMP_Text tMP_Text in componentsInChildren)
			{
				if (tMP_Text.name == "Leaderboard Title")
				{
					panel = tMP_Text.transform.parent;
					tMP_Text.gameObject.SetActive(value: false);
				}
				if (tMP_Text.name == "Leaderboard Subtitle")
				{
					leaderboardSubtitle = tMP_Text;
				}
				if (tMP_Text.name == "Leaderboard Header")
				{
					leaderboardHeader = tMP_Text;
				}
			}
			List<NamedButton> all;
			if (!(panel == null))
			{
				if (leaderboardSubtitle != null)
				{
					leaderboardSubtitle.rectTransform.anchoredPosition = new Vector2(0f, 246f);
				}
				all = new List<NamedButton>(buttons);
				for (int j = 0; j < 4; j++)
				{
					Button button = UnityEngine.Object.Instantiate(template, panel, worldPositionStays: false);
					button.name = j switch
					{
						1 => "leaderboard_hay", 
						2 => "leaderboard_money", 
						3 => "leaderboard_clear", 
						_ => "leaderboard_time", 
					};
					ClearClonedControlEvents(button.gameObject);
					RectTransform obj = (RectTransform)button.transform;
					Vector2 vector = (obj.pivot = new Vector2(0.5f, 0.5f));
					Vector2 anchorMin = (obj.anchorMax = vector);
					obj.anchorMin = anchorMin;
					obj.anchoredPosition = new Vector2(((float)j - 1.5f) * 202f, 302f);
					obj.sizeDelta = new Vector2(192f, 48f);
					TMP_Text componentInChildren = button.GetComponentInChildren<TMP_Text>(includeInactive: true);
					componentInChildren.rectTransform.anchorMin = Vector2.zero;
					componentInChildren.rectTransform.anchorMax = Vector2.one;
					componentInChildren.rectTransform.offsetMin = new Vector2(8f, 2f);
					componentInChildren.rectTransform.offsetMax = new Vector2(-8f, -2f);
					componentInChildren.enableAutoSizing = true;
					componentInChildren.fontSizeMin = 16f;
					componentInChildren.fontSizeMax = 28f;
					button.gameObject.SetActive(value: true);
					all.Add(new NamedButton
					{
						id = button.name,
						button = button,
						label = componentInChildren
					});
				}
				Add("leaderboard_mode_prev", -262f, 246f, 44f);
				Add("leaderboard_mode", -140f, 246f, 184f);
				Add("leaderboard_mode_next", -18f, 246f, 44f);
				Add("leaderboard_crew_prev", 110f, 246f, 44f);
				Add("leaderboard_crew", 232f, 246f, 184f);
				Add("leaderboard_crew_next", 354f, 246f, 44f);
				buttons = all.ToArray();
			}
			void Add(string id, float x, float y, float width)
			{
				Button button2 = UnityEngine.Object.Instantiate(template, panel, worldPositionStays: false);
				button2.name = id;
				ClearClonedControlEvents(button2.gameObject);
				RectTransform obj2 = (RectTransform)button2.transform;
				Vector2 vector4 = (obj2.pivot = new Vector2(0.5f, 0.5f));
				Vector2 anchorMin2 = (obj2.anchorMax = vector4);
				obj2.anchorMin = anchorMin2;
				obj2.anchoredPosition = new Vector2(x, y);
				obj2.sizeDelta = new Vector2(width, 44f);
				TMP_Text componentInChildren2 = button2.GetComponentInChildren<TMP_Text>(includeInactive: true);
				componentInChildren2.rectTransform.anchorMin = Vector2.zero;
				componentInChildren2.rectTransform.anchorMax = Vector2.one;
				componentInChildren2.rectTransform.offsetMin = new Vector2(8f, 2f);
				componentInChildren2.rectTransform.offsetMax = new Vector2(-8f, -2f);
				componentInChildren2.enableAutoSizing = true;
				componentInChildren2.fontSizeMin = 14f;
				componentInChildren2.fontSizeMax = 24f;
				button2.gameObject.SetActive(value: true);
				all.Add(new NamedButton
				{
					id = id,
					button = button2,
					label = componentInChildren2
				});
			}
		}

		public void SetLeaderboardMode(SteamLeaderboardService service)
		{
			if (service == null)
			{
				return;
			}
			if (!menuRevampApplied)
			{
				if (leaderboardHeader != null)
				{
					leaderboardHeader.rectTransform.anchoredPosition = new Vector2(0f, 186f);
				}
				if (leaderboardRowsScroll != null)
				{
					RectTransform obj = (RectTransform)leaderboardRowsScroll.transform;
					obj.anchoredPosition = new Vector2(0f, -56f);
					obj.sizeDelta = new Vector2(960f, 456f);
				}
			}
			string text = service.SelectedMode.ToString() + "/" + service.SelectedMetric.ToString() + "/" + service.SelectedHaystackSize;
			if (text != lastLeaderboardSelection && leaderboardRowsScroll != null)
			{
				leaderboardRowsScroll.verticalNormalizedPosition = 1f;
			}
			lastLeaderboardSelection = text;
			_ = service.SelectedMode;
			SetButton("leaderboard_mode_prev", "<");
			SetButton("leaderboard_mode_next", ">");
			SetButton("leaderboard_mode", ModeLeaderboardPolicy.Title(service.SelectedMode));
			SetButton("leaderboard_crew_prev", "<");
			SetButton("leaderboard_crew_next", ">");
			SetButton("leaderboard_crew", ModeLeaderboardPolicy.SizeTitle(service.SelectedHaystackSize));
			string[] array = new string[3] { "leaderboard_crew_prev", "leaderboard_crew", "leaderboard_crew_next" };
			foreach (string id in array)
			{
				SettingsButtonTemplate(id)?.gameObject.SetActive(service.SelectedModeHasSizes);
			}
			bool flag = service.SelectedMode == LeaderboardGameMode.NeedleStack;
			if (flag)
			{
				SetButton("leaderboard_time", "Hay time");
				SetButton("leaderboard_hay", "Needles collected");
				if (service.SelectedMetric == LeaderboardMetric.Hay)
				{
					SetLeaderboardColumns("Needles");
				}
			}
			array = new string[3] { "leaderboard_mode", "leaderboard_time", "leaderboard_hay" };
			foreach (string id2 in array)
			{
				AllowSecondLine(id2, flag);
			}
			SettingsButtonTemplate("leaderboard_time")?.gameObject.SetActive(ModeLeaderboardPolicy.Supports(service.SelectedMode, LeaderboardMetric.NeedleTime) || ModeLeaderboardPolicy.Supports(service.SelectedMode, LeaderboardMetric.Wins));
			SettingsButtonTemplate("leaderboard_hay")?.gameObject.SetActive(ModeLeaderboardPolicy.Supports(service.SelectedMode, LeaderboardMetric.Hay));
			SettingsButtonTemplate("leaderboard_money")?.gameObject.SetActive(ModeLeaderboardPolicy.Supports(service.SelectedMode, LeaderboardMetric.Money));
			SettingsButtonTemplate("leaderboard_clear")?.gameObject.SetActive(ModeLeaderboardPolicy.Supports(service.SelectedMode, LeaderboardMetric.ClearTime));
			LayoutLeaderboardTabs();
			if (leaderboardSubtitle != null)
			{
				leaderboardSubtitle.gameObject.SetActive(value: false);
			}
		}

		private void AllowSecondLine(string id, bool allow)
		{
			TMP_Text tMP_Text = SettingsButtonTemplate(id)?.GetComponentInChildren<TMP_Text>(includeInactive: true);
			if (!(tMP_Text == null))
			{
				if (!leaderboardLabelFit.TryGetValue(id, out (TextWrappingModes, float) value))
				{
					value = (leaderboardLabelFit[id] = (tMP_Text.textWrappingMode, tMP_Text.fontSizeMin));
				}
				TextWrappingModes textWrappingModes = (allow ? TextWrappingModes.Normal : value.Item1);
				float num = (allow ? Mathf.Min(value.Item2, 14f) : value.Item2);
				if (tMP_Text.textWrappingMode != textWrappingModes)
				{
					tMP_Text.textWrappingMode = textWrappingModes;
				}
				if (!Mathf.Approximately(tMP_Text.fontSizeMin, num))
				{
					tMP_Text.fontSizeMin = num;
				}
			}
		}

		public void SetLeaderboardCategory(bool hay, bool money = false, bool clear = false, bool wins = false)
		{
			SetButton("leaderboard_time", wins ? "Wins" : "Needle time");
			SetButton("leaderboard_hay", "Hay collected");
			SetButton("leaderboard_money", "Money earned");
			SetTabActive("leaderboard_money", money);
			SetButton("leaderboard_clear", "Clear time");
			SetTabActive("leaderboard_clear", clear);
			SetTabActive("leaderboard_time", !hay && !money && !clear);
			SetTabActive("leaderboard_hay", hay);
			SetLeaderboardColumns(wins ? "Wins" : (money ? "Money" : (hay ? "Hay" : "Time")));
			int num = (wins ? 4 : (clear ? 3 : (money ? 2 : (hay ? 1 : 0))));
			if (num != lastLeaderboardCategory && leaderboardRowsScroll != null)
			{
				leaderboardRowsScroll.verticalNormalizedPosition = 1f;
			}
			lastLeaderboardCategory = num;
		}

		internal static string MenuBorderArtFor(string name, Vector2 size)
		{
			if (name.EndsWith("_prev"))
			{
				return "ArrowLeftBorder";
			}
			if (name.EndsWith("_next"))
			{
				return "ArrowRightBorder";
			}
			string[][] menuTabRows = MenuTabRows;
			for (int i = 0; i < menuTabRows.Length; i++)
			{
				int num = Array.IndexOf(menuTabRows[i], name);
				if (num >= 0)
				{
					return "TabBorder" + (num % 5 + 1);
				}
			}
			return MenuBorderArtFor(size);
		}

		internal static string MenuBorderArtFor(Vector2 size)
		{
			float num = ((size.y > 0f) ? (size.x / size.y) : 1f);
			if (num >= 5f)
			{
				return "WideFieldBorder";
			}
			if (num <= 1.5f)
			{
				return "ValueBoxBorder";
			}
			return "FooterButtonBorder";
		}

		internal void SkinMenuBorders(Transform root)
		{
			if (!Application.isPlaying || root == null)
			{
				return;
			}
			if (!settingsBorderArtApplied)
			{
				EnsureSettingsBorderArt();
			}
			if (LoadSettingsArt("PanelBorder") == null)
			{
				return;
			}
			Selectable[] componentsInChildren = root.GetComponentsInChildren<Selectable>(includeInactive: false);
			SettingsBorderArt component;
			foreach (Selectable selectable in componentsInChildren)
			{
				if (selectable is Scrollbar || selectable is Slider || selectable is Toggle || !(selectable.targetGraphic is Image image) || image.TryGetComponent<SettingsBorderArt>(out component) || (selectable.transform.Find("Reference Border Overlay") == null && image.transform.Find("Reference Border Overlay") == null))
				{
					continue;
				}
				Vector2 size = image.rectTransform.rect.size;
				if (!(size.x < 4f) && !(size.y < 4f))
				{
					bool num = selectable is Button && selectable.transition == Selectable.Transition.ColorTint && selectable.colors.normalColor == TabActive;
					SkinSettingsGraphic(selectable, image, MenuBorderArtFor(selectable.name, size), null);
					if (num)
					{
						SetTabTint(selectable, active: true);
					}
				}
			}
			Image[] componentsInChildren2 = root.GetComponentsInChildren<Image>(includeInactive: false);
			foreach (Image image2 in componentsInChildren2)
			{
				if (!(image2.GetComponent<Selectable>() != null) && !image2.TryGetComponent<SettingsBorderArt>(out component) && !(image2.GetComponent<Mask>() != null) && !(image2.transform.Find("Reference Border Overlay") == null))
				{
					RectTransform rectTransform = image2.rectTransform;
					if (!(rectTransform.rect.width < 120f) && !(rectTransform.rect.height < 80f))
					{
						SkinSettingsPanel(rectTransform);
					}
				}
			}
		}

		private void UpdateMenuBorders()
		{
			bool flag = confirmDialog != null && confirmDialog.gameObject.activeInHierarchy && confirmDialog.alpha > 0.01f;
			bool flag2 = !string.Equals(menuBorderScreen, activeScreenName, StringComparison.Ordinal) || flag != menuBorderPopup;
			menuBorderScreen = activeScreenName;
			menuBorderPopup = flag;
			if (flag2)
			{
				menuBorderBurstUntil = Time.unscaledTime + 0.5f;
			}
			if (!Application.isPlaying || (!flag2 && Time.unscaledTime >= menuBorderBurstUntil && Time.unscaledTime < nextMenuBorderPass))
			{
				return;
			}
			nextMenuBorderPass = Time.unscaledTime + 0.35f;
			CanvasGroup[] array = new CanvasGroup[8] { createLobbyScreen, findLobbyScreen, leaderboardScreen, loadGameScreen, wardrobeScreen, crewLobbyScreen, resultsScreen, confirmDialog };
			foreach (CanvasGroup canvasGroup in array)
			{
				if (canvasGroup != null && canvasGroup.gameObject.activeInHierarchy && canvasGroup.alpha > 0.01f)
				{
					SkinMenuBorders(canvasGroup.transform);
				}
			}
		}

		private void EnsureMenuRevamp()
		{
			if (Application.isPlaying && !menuRevampApplied && TryGetTutorialStyle(out revampPanel, out revampOutline, out var _, out var _, out var _, out var _) && !(settingsScreen == null) && !(settingsScreen.transform.Find("Design Frame/Settings Title") == null))
			{
				menuRevampApplied = true;
				RevampLeaderboards();
				RevampJoin();
				RevampNewGame();
				RevampLoad();
				FrameMenuPage(leaderboardScreen, "back_from_leaderboards");
				FrameMenuPage(findLobbyScreen, "back_from_find");
				FrameMenuPage(createLobbyScreen, "back_from_create");
				FrameMenuPage(loadGameScreen, "back_from_load");
				FrameMenuPage(wardrobeScreen, "wardrobe_close");
				RebuildLookup();
			}
		}

		private static RectTransform FrameMenuPage(Component screen, string backId)
		{
			if (screen == null || !(screen.transform is RectTransform rectTransform))
			{
				return null;
			}
			Vector2 vector = new Vector2(0.5f, 0.5f);
			RectTransform rectTransform2 = rectTransform.Find("Design Frame") as RectTransform;
			List<RectTransform> list = new List<RectTransform>();
			foreach (Transform item in rectTransform)
			{
				if (item != rectTransform2 && item is RectTransform rectTransform3 && item.name != backId && rectTransform3.anchorMin == vector && rectTransform3.anchorMax == vector)
				{
					list.Add(rectTransform3);
				}
			}
			if (list.Count == 0)
			{
				return rectTransform2;
			}
			if (rectTransform2 == null)
			{
				rectTransform2 = (RectTransform)new GameObject("Design Frame", typeof(RectTransform)).transform;
				rectTransform2.gameObject.layer = rectTransform.gameObject.layer;
				rectTransform2.SetParent(rectTransform, worldPositionStays: false);
				RectTransform rectTransform4 = rectTransform2;
				RectTransform rectTransform5 = rectTransform2;
				Vector2 vector2 = (rectTransform2.pivot = vector);
				Vector2 anchorMin = (rectTransform5.anchorMax = vector2);
				rectTransform4.anchorMin = anchorMin;
				rectTransform2.sizeDelta = new Vector2(1920f, 1080f);
				rectTransform2.anchoredPosition = Vector2.zero;
				rectTransform2.localScale = Vector3.one;
				rectTransform2.SetSiblingIndex(list[0].GetSiblingIndex());
				rectTransform2.gameObject.AddComponent<CanvasDesignFrame>();
			}
			foreach (RectTransform item2 in list)
			{
				item2.SetParent(rectTransform2, worldPositionStays: false);
			}
			return rectTransform2;
		}

		private void AttachTabHints(Component screen, params string[] ids)
		{
			if (screen == null)
			{
				return;
			}
			List<RectTransform> list = new List<RectTransform>();
			foreach (string id in ids)
			{
				Button button = SettingsButtonTemplate(id);
				if ((object)button != null)
				{
					list.Add((RectTransform)button.transform);
				}
			}
			ControllerTabHints.Attach(screen, list.ToArray());
		}

		private TMP_Text AddMenuHeading(Component screen, string text)
		{
			if (screen == null)
			{
				return null;
			}
			TMP_Text component = UnityEngine.Object.Instantiate(settingsScreen.transform.Find("Design Frame/Settings Title").GetComponent<TMP_Text>().gameObject, screen.transform, worldPositionStays: false).GetComponent<TMP_Text>();
			component.name = "Menu Heading";
			RectTransform rectTransform = component.rectTransform;
			Vector2 vector = (rectTransform.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (rectTransform.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			rectTransform.anchoredPosition = new Vector2(-707f, 447f);
			rectTransform.sizeDelta = new Vector2(330f, 66f);
			component.alignment = TextAlignmentOptions.MidlineLeft;
			component.enableAutoSizing = true;
			component.fontSizeMax = component.fontSize;
			component.fontSizeMin = component.fontSize * 0.6f;
			UiTitleCase.Apply(component, text);
			component.gameObject.SetActive(value: true);
			return component;
		}

		private static void PlaceCentered(RectTransform rect, float x, float y, float width, float height)
		{
			if (!(rect == null))
			{
				Vector2 vector = (rect.pivot = new Vector2(0.5f, 0.5f));
				Vector2 anchorMin = (rect.anchorMax = vector);
				rect.anchorMin = anchorMin;
				rect.anchoredPosition = new Vector2(x, y);
				rect.sizeDelta = new Vector2(width, height);
			}
		}

		private static void PlaceSpan(RectTransform rect, float left, float right, float top, float bottom)
		{
			PlaceCentered(rect, (left + right) * 0.5f, (top + bottom) * 0.5f, right - left, top - bottom);
		}

		private static void LetListOutlinesBleed(ScrollRect scroll)
		{
			if (!(scroll == null) && !(scroll.viewport == null) && scroll.viewport.TryGetComponent<RectMask2D>(out var component))
			{
				Vector4 vector = new Vector4(-10f, -10f, -10f, -10f);
				if (component.padding != vector)
				{
					component.padding = vector;
				}
			}
		}

		private void PlaceNavTab(Transform screen, string id, int index, int count)
		{
			Button button = SettingsButtonTemplate(id);
			if (!(button == null))
			{
				Transform parent = button.transform.parent;
				if (parent != screen && (parent == null || parent.parent != screen || parent.name != "Design Frame"))
				{
					button.transform.SetParent(screen, worldPositionStays: true);
				}
				float num = (float)count * 240f + (float)(count - 1) * 14f;
				PlaceCentered((RectTransform)button.transform, (240f - num) * 0.5f + (float)index * 254f, 447f, 240f, 42f);
				TMP_Text componentInChildren = button.GetComponentInChildren<TMP_Text>(includeInactive: true);
				if (!(componentInChildren == null))
				{
					componentInChildren.rectTransform.anchorMin = Vector2.zero;
					componentInChildren.rectTransform.anchorMax = Vector2.one;
					componentInChildren.rectTransform.offsetMin = new Vector2(12f, 2f);
					componentInChildren.rectTransform.offsetMax = new Vector2(-12f, -2f);
					componentInChildren.enableAutoSizing = true;
					componentInChildren.fontSizeMin = 16f;
					componentInChildren.fontSizeMax = 26f;
					componentInChildren.alignment = TextAlignmentOptions.Center;
				}
			}
		}

		private void PlaceToolbar(Transform screen, string id, float x, float width)
		{
			Button button = SettingsButtonTemplate(id);
			if (!(button == null))
			{
				button.transform.SetParent(screen, worldPositionStays: true);
				PlaceCentered((RectTransform)button.transform, x, 372f, width, 52f);
				TMP_Text componentInChildren = button.GetComponentInChildren<TMP_Text>(includeInactive: true);
				if (componentInChildren != null)
				{
					componentInChildren.enableAutoSizing = true;
					componentInChildren.fontSizeMin = 18f;
					componentInChildren.fontSizeMax = ((width <= 52f) ? 34f : 26f);
				}
			}
		}

		private Image AddCard(Transform parent, string name, float x, float y, float width, float height)
		{
			GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
			RectTransform rectTransform = (RectTransform)obj.transform;
			rectTransform.SetParent(parent, worldPositionStays: false);
			rectTransform.SetAsFirstSibling();
			PlaceCentered(rectTransform, x, y, width, height);
			Image component = obj.GetComponent<Image>();
			component.sprite = revampPanel;
			component.type = Image.Type.Sliced;
			component.color = RevampCardFill;
			component.raycastTarget = false;
			GameObject obj2 = new GameObject("Card border", typeof(RectTransform), typeof(Image));
			RectTransform obj3 = (RectTransform)obj2.transform;
			obj3.SetParent(rectTransform, worldPositionStays: false);
			obj3.anchorMin = Vector2.zero;
			obj3.anchorMax = Vector2.one;
			Vector2 offsetMin = (obj3.offsetMax = Vector2.zero);
			obj3.offsetMin = offsetMin;
			Image component2 = obj2.GetComponent<Image>();
			component2.sprite = revampOutline;
			component2.type = Image.Type.Sliced;
			component2.color = RevampCardBorder;
			component2.raycastTarget = false;
			return component2;
		}

		private TMP_Text CloneLabel(TMP_Text source, Transform parent, string name, float fontSize, TextAlignmentOptions alignment)
		{
			TMP_Text component = UnityEngine.Object.Instantiate(source.gameObject, parent, worldPositionStays: false).GetComponent<TMP_Text>();
			component.name = name;
			foreach (Transform item in component.transform)
			{
				UnityEngine.Object.Destroy(item.gameObject);
			}
			component.text = string.Empty;
			component.enableAutoSizing = false;
			component.fontSize = fontSize;
			component.alignment = alignment;
			component.raycastTarget = false;
			component.textWrappingMode = TextWrappingModes.NoWrap;
			component.overflowMode = TextOverflowModes.Ellipsis;
			return component;
		}

		private void RevampLeaderboards()
		{
			if (!(leaderboardScreen == null) && !(leaderboardHeader == null) && !(leaderboardRowsScroll == null))
			{
				Transform screen = leaderboardScreen.transform;
				RectTransform rect = leaderboardHeader.transform.parent as RectTransform;
				AddMenuHeading(leaderboardScreen, "Leaderboards");
				PlaceSpan(rect, -580f, 580f, 322f, -298f);
				for (int i = 0; i < LeaderboardTabIds.Length; i++)
				{
					PlaceNavTab(screen, LeaderboardTabIds[i], i, LeaderboardTabIds.Length);
				}
				leaderboardTabsPlaced = (1 << LeaderboardTabIds.Length) - 1;
				float num = -554f;
				PlaceToolbar(screen, "leaderboard_mode_prev", num, 52f);
				num += 164f;
				PlaceToolbar(screen, "leaderboard_mode", num, 260f);
				num += 164f;
				PlaceToolbar(screen, "leaderboard_mode_next", num, 52f);
				num += 80f;
				PlaceToolbar(screen, "leaderboard_crew_prev", num, 52f);
				num += 144f;
				PlaceToolbar(screen, "leaderboard_crew", num, 220f);
				num += 144f;
				PlaceToolbar(screen, "leaderboard_crew_next", num, 52f);
				PlaceToolbar(screen, "leaderboard_refresh", 460f, 240f);
				float num2 = 620f;
				float num3 = 1160f - 56f;
				float num4 = num2 * 0.5f;
				if (leaderboardSubtitle != null)
				{
					PlaceCentered(leaderboardSubtitle.rectTransform, 0f, num4 - 34f, num3, 36f);
					leaderboardSubtitle.enableAutoSizing = false;
					leaderboardSubtitle.fontSize = 22f;
					leaderboardSubtitle.alignment = TextAlignmentOptions.MidlineLeft;
					leaderboardSubtitle.color = RevampMuted;
					leaderboardSubtitle.gameObject.SetActive(value: true);
				}
				PlaceCentered(leaderboardHeader.rectTransform, 0f, num4 - 76f, num3, 34f);
				leaderboardHeader.text = string.Empty;
				TMP_Text tMP_Text = CloneLabel(leaderboardHeader, leaderboardHeader.transform, "Rank column", 20f, TextAlignmentOptions.Center);
				TMP_Text tMP_Text2 = CloneLabel(leaderboardHeader, leaderboardHeader.transform, "Player column", 20f, TextAlignmentOptions.MidlineLeft);
				leaderboardScoreColumn = CloneLabel(leaderboardHeader, leaderboardHeader.transform, "Score column", 20f, TextAlignmentOptions.MidlineRight);
				TMP_Text[] array = new TMP_Text[3] { tMP_Text, tMP_Text2, leaderboardScoreColumn };
				foreach (TMP_Text obj in array)
				{
					obj.color = RevampMuted;
					obj.rectTransform.anchorMin = new Vector2(0f, 0f);
					obj.rectTransform.anchorMax = new Vector2(0f, 1f);
					obj.rectTransform.pivot = new Vector2(0f, 0.5f);
				}
				SetCaption(tMP_Text, 12f, 110f, "Rank");
				SetCaption(tMP_Text2, 150f, 600f, "Player");
				SetCaption(leaderboardScoreColumn, num3 - 332f, 320f, "Time");
				RectTransform rectTransform = (RectTransform)leaderboardRowsScroll.transform;
				float num5 = num4 - 100f;
				float num6 = 0f - num4 + 64f;
				PlaceCentered(rectTransform, 0f, (num5 + num6) * 0.5f, num3 + 16f, num5 - num6);
				if (textLookup.TryGetValue("leaderboard_rows", out var value) && value != null)
				{
					value.gameObject.SetActive(value: false);
				}
				GameObject gameObject = new GameObject("Leaderboard Cards", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
				leaderboardCards = (RectTransform)gameObject.transform;
				leaderboardCards.SetParent(rectTransform, worldPositionStays: false);
				leaderboardCards.anchorMin = new Vector2(0f, 1f);
				leaderboardCards.anchorMax = new Vector2(1f, 1f);
				leaderboardCards.pivot = new Vector2(0.5f, 1f);
				leaderboardCards.offsetMin = new Vector2(0f, 0f);
				leaderboardCards.offsetMax = new Vector2(-22f, 0f);
				VerticalLayoutGroup component = gameObject.GetComponent<VerticalLayoutGroup>();
				component.spacing = 6f;
				component.padding = new RectOffset(0, 0, 2, 8);
				component.childControlWidth = true;
				component.childControlHeight = false;
				component.childForceExpandWidth = true;
				component.childForceExpandHeight = false;
				gameObject.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
				leaderboardRowsScroll.content = leaderboardCards;
				leaderboardEmptyNote = CloneLabel(leaderboardHeader, rectTransform, "No scores", 24f, TextAlignmentOptions.Center);
				PlaceCentered(leaderboardEmptyNote.rectTransform, 0f, 0f, num3, 60f);
				leaderboardEmptyNote.color = RevampMuted;
				if (textLookup.TryGetValue("leaderboard_status", out var value2) && value2 != null)
				{
					PlaceCentered(value2.rectTransform, 0f, 0f - num4 + 32f, num3, 32f);
					value2.alignment = TextAlignmentOptions.MidlineLeft;
					value2.color = RevampMuted;
					value2.enableAutoSizing = true;
					value2.fontSizeMin = 14f;
					value2.fontSizeMax = 20f;
				}
			}
			static void SetCaption(TMP_Text label, float left, float w, string text)
			{
				label.rectTransform.anchoredPosition = new Vector2(left, 0f);
				label.rectTransform.sizeDelta = new Vector2(w, 0f);
				SetText(label, text);
			}
		}

		public void SetLeaderboardColumns(string scoreCaption)
		{
			if (leaderboardScoreColumn != null)
			{
				SetText(leaderboardScoreColumn, scoreCaption);
			}
			else
			{
				SetText(leaderboardHeader, "<pos=28>RANK<pos=165>PLAYER<pos=790>" + GameLocalization.Text(scoreCaption).ToUpperInvariant());
			}
		}

		private void LayoutLeaderboardTabs()
		{
			if (!menuRevampApplied || leaderboardScreen == null)
			{
				return;
			}
			int num = 0;
			int num2 = 0;
			int num3 = 1;
			string[] leaderboardTabIds = LeaderboardTabIds;
			foreach (string id in leaderboardTabIds)
			{
				if (LeaderboardTabShown(id))
				{
					num++;
					num2 |= num3;
				}
				num3 <<= 1;
			}
			if (num2 == leaderboardTabsPlaced)
			{
				return;
			}
			leaderboardTabsPlaced = num2;
			int num4 = 0;
			leaderboardTabIds = LeaderboardTabIds;
			foreach (string id2 in leaderboardTabIds)
			{
				if (LeaderboardTabShown(id2))
				{
					PlaceNavTab(leaderboardScreen.transform, id2, num4++, num);
				}
			}
			bool LeaderboardTabShown(string key)
			{
				if (buttonLookup.TryGetValue(key, out var value) && value.button != null)
				{
					return value.button.gameObject.activeSelf;
				}
				return false;
			}
		}

		public void SetLeaderboardCards(IReadOnlyList<LeaderboardCard> entries, string emptyMessage)
		{
			if (leaderboardCards == null)
			{
				return;
			}
			int num = entries?.Count ?? 0;
			while (leaderboardCardViews.Count < num)
			{
				leaderboardCardViews.Add(CreateLeaderboardCard());
			}
			for (int i = 0; i < leaderboardCardViews.Count; i++)
			{
				LeaderboardCardView leaderboardCardView = leaderboardCardViews[i];
				bool flag = i < num;
				if (leaderboardCardView.Root.activeSelf != flag)
				{
					leaderboardCardView.Root.SetActive(flag);
				}
				if (flag)
				{
					LeaderboardCard leaderboardCard = entries[i];
					leaderboardCardView.Rank.text = "#" + leaderboardCard.Rank.ToString("N0", CultureInfo.InvariantCulture);
					leaderboardCardView.Rank.color = ((leaderboardCard.Rank >= 1 && leaderboardCard.Rank <= 3) ? RevampPodium[leaderboardCard.Rank - 1] : Color.white);
					leaderboardCardView.Name.text = GameLocalization.PlayerText(leaderboardCard.Name);
					leaderboardCardView.Score.text = leaderboardCard.Score;
					leaderboardCardView.Border.color = (leaderboardCard.IsLocal ? RevampLocal : RevampCardBorder);
					leaderboardCardView.Name.color = (leaderboardCard.IsLocal ? RevampLocal : Color.white);
				}
			}
			if (leaderboardEmptyNote != null)
			{
				leaderboardEmptyNote.gameObject.SetActive(num == 0 && !string.IsNullOrEmpty(emptyMessage));
				if (num == 0)
				{
					SetText(leaderboardEmptyNote, emptyMessage ?? string.Empty);
				}
			}
		}

		private LeaderboardCardView CreateLeaderboardCard()
		{
			GameObject gameObject = new GameObject("Leaderboard card", typeof(RectTransform), typeof(LayoutElement));
			RectTransform rect = (RectTransform)gameObject.transform;
			rect.SetParent(leaderboardCards, worldPositionStays: false);
			gameObject.GetComponent<LayoutElement>().preferredHeight = 56f;
			rect.sizeDelta = new Vector2(0f, 56f);
			Image image = AddCard(rect, "Card", 0f, 0f, 0f, 0f);
			RectTransform obj = (RectTransform)image.transform.parent;
			obj.anchorMin = Vector2.zero;
			obj.anchorMax = Vector2.one;
			Vector2 offsetMin = (obj.offsetMax = Vector2.zero);
			obj.offsetMin = offsetMin;
			float num = 1104f;
			return new LeaderboardCardView
			{
				Root = gameObject,
				Border = image,
				Rank = Column("Rank", 12f, 110f, 26f, TextAlignmentOptions.Center),
				Name = Column("Name", 150f, num - 520f, 26f, TextAlignmentOptions.MidlineLeft),
				Score = Column("Score", num - 360f, 320f, 26f, TextAlignmentOptions.MidlineRight)
			};
			TMP_Text Column(string name, float left, float width, float size, TextAlignmentOptions alignment)
			{
				TMP_Text tMP_Text = CloneLabel(leaderboardHeader, rect, name, size, alignment);
				tMP_Text.rectTransform.anchorMin = new Vector2(0f, 0f);
				tMP_Text.rectTransform.anchorMax = new Vector2(0f, 1f);
				tMP_Text.rectTransform.pivot = new Vector2(0f, 0.5f);
				tMP_Text.rectTransform.anchoredPosition = new Vector2(left, 0f);
				tMP_Text.rectTransform.sizeDelta = new Vector2(width, 0f);
				GameLocalization.KeepOriginal(tMP_Text);
				return tMP_Text;
			}
		}

		private void RevampJoin()
		{
			if (!(findLobbyScreen == null))
			{
				Transform screen = findLobbyScreen.transform;
				AddMenuHeading(findLobbyScreen, "Join game");
				PlaceNavTab(screen, "join_tab_friends", 0, 2);
				PlaceNavTab(screen, "join_tab_public", 1, 2);
				LayoutJoinPanel();
			}
		}

		private void LayoutJoinPanel()
		{
			if (findLobbyScreen == null || !(FindDeepChild(findLobbyScreen.transform, "Join Panel") is RectTransform rectTransform))
			{
				return;
			}
			float num = 401f;
			PlaceSpan(rectTransform, -580f, 580f, num, -280f);
			float num2 = (num - -280f) * 0.5f;
			float num3 = 1120f;
			float num4 = (0f - num3) * 0.5f;
			float num5 = LayoutJoinFilters(num2, num3);
			if (FindDeepChild(rectTransform, "Join Table Header") is RectTransform rect)
			{
				PlaceCentered(rect, 0f, num2 - 54f - num5, num3, 48f);
			}
			float num6 = 0f - num2 + 53f + 23f + 10f + 40f + 8f + 10f;
			float num7 = num2 - 90f - num5 - 10f;
			if (FindDeepChild(rectTransform, "Sessions Scroll") is RectTransform rect2)
			{
				PlaceCentered(rect2, 0f, (num7 + num6) * 0.5f, num3, num7 - num6);
			}
			float y = 0f - num2 + 53f + 23f + 10f + 20f;
			if (FindDeepChild(rectTransform, "Join Status Line") is RectTransform rect3)
			{
				PlaceCentered(rect3, num4 + 310f, y, 620f, 40f);
			}
			if (FindDeepChild(rectTransform, "join_next_page") is RectTransform rect4)
			{
				PlaceCentered(rect4, 0f - num4 - 110f, y, 220f, 44f);
			}
			if (FindDeepChild(rectTransform, "join_previous_page") is RectTransform rect5)
			{
				PlaceCentered(rect5, 0f - num4 - 342f, y, 220f, 44f);
			}
			float num8 = num4;
			float y2 = 0f - num2 + 53f;
			string[] array = new string[7] { "refresh_lobbies", "join_selected", "Relay Code", "join_relay", "Direct Address", "Direct Port", "join_direct" };
			float num9 = 0f;
			int num10 = 0;
			string[] array2 = array;
			foreach (string childName in array2)
			{
				if (FindDeepChild(rectTransform, childName) is RectTransform rectTransform2 && rectTransform2.gameObject.activeSelf)
				{
					num9 += JoinActionWidth(rectTransform2);
					num10++;
				}
			}
			float num11 = 12f;
			float num12 = ((num10 == 0) ? 1f : Mathf.Min(1f, (num3 - num11 * (float)(num10 - 1)) / Mathf.Max(1f, num9)));
			array2 = array;
			foreach (string childName2 in array2)
			{
				if (FindDeepChild(rectTransform, childName2) is RectTransform rectTransform3)
				{
					float num13 = JoinActionWidth(rectTransform3) * num12;
					PlaceCentered(rectTransform3, num8 + num13 * 0.5f, y2, num13, rectTransform3.sizeDelta.y);
					if (rectTransform3.gameObject.activeSelf)
					{
						num8 += num13 + num11;
					}
				}
			}
		}

		private float JoinActionWidth(RectTransform action)
		{
			if (!joinActionWidths.TryGetValue(action, out var value))
			{
				value = (joinActionWidths[action] = action.sizeDelta.x);
			}
			return value;
		}

		private void RevampNewGame()
		{
			if (!(createLobbyScreen == null))
			{
				Transform parent = createLobbyScreen.transform;
				AddMenuHeading(createLobbyScreen, "New game");
				FindDeepChild(parent, "New Game Heading")?.gameObject.SetActive(value: false);
				if (FindDeepChild(parent, "New Game Panel") is RectTransform panel)
				{
					ThemeNewGame(panel);
				}
			}
		}

		private void SyncNewGameCards()
		{
			ThemeNewGameLayout();
			if (createLobbyScreen == null)
			{
				return;
			}
			Transform transform = FindDeepChild(createLobbyScreen.transform, "Size card");
			if ((object)transform != null)
			{
				Transform transform2 = FindDeepChild(createLobbyScreen.transform, "new_game_players");
				bool flag = ((object)transform2 != null && transform2.gameObject.activeSelf) || (FindDeepChild(createLobbyScreen.transform, "new_game_level")?.gameObject.activeSelf ?? false);
				if (transform.gameObject.activeSelf != flag)
				{
					transform.gameObject.SetActive(flag);
				}
			}
		}

		private void RevampLoad()
		{
			if (!(loadGameScreen == null))
			{
				Transform parent = loadGameScreen.transform;
				AddMenuHeading(loadGameScreen, "Load game");
				FindDeepChild(parent, "Save Files Heading")?.gameObject.SetActive(value: false);
				LayoutLoadPanel();
			}
		}

		private void LayoutLoadPanel()
		{
			if (loadGameScreen == null)
			{
				return;
			}
			Transform transform = FindDeepChild(loadGameScreen.transform, "Load Game Panel");
			RectTransform panel = transform as RectTransform;
			if ((object)panel == null)
			{
				return;
			}
			PlaceSpan(panel, -530f, 530f, 340f, -280f);
			float num = 310f;
			if (FindDeepChild(panel, "Save Slots Scroll") is RectTransform rect)
			{
				PlaceCentered(rect, -289f, 0f, 410f, num * 2f - 72f);
			}
			float num2 = num - 36f - 210f;
			if (FindDeepChild(panel, "Session Info Box") is RectTransform rect2)
			{
				PlaceCentered(rect2, 214f, num2, 560f, 420f);
			}
			float num3 = num2 - 210f - 16f - 25f;
			PlaceChild("load_game", 70f, num3, 272f, 50f);
			PlaceChild("delete_game", 358f, num3, 272f, 50f);
			int num4;
			float num5;
			if (FindDeepChild(panel, "load_host_ip") is RectTransform rectTransform)
			{
				num4 = (rectTransform.gameObject.activeSelf ? 1 : 0);
				if (num4 != 0)
				{
					num5 = 132f;
					goto IL_0164;
				}
			}
			else
			{
				num4 = 0;
			}
			num5 = 272f;
			goto IL_0164;
			IL_0164:
			float num6 = num5;
			PlaceChild("Load game settings button", -66f + num6 * 0.5f, num3 - 25f - 12f - 25f, num6, 50f);
			if (num4 != 0)
			{
				PlaceChild("load_host_ip", 206f - num6 * 0.5f, num3 - 25f - 12f - 25f, num6, 50f);
			}
			PlaceChild("load_original_recap", 358f, num3 - 25f - 12f - 25f, 272f, 50f);
			void PlaceChild(string id, float x, float y, float width, float height)
			{
				if (FindDeepChild(panel, id) is RectTransform rect3)
				{
					PlaceCentered(rect3, x, y, width, height);
				}
			}
		}

		private static Sprite ThemeSprite(string name, bool ring)
		{
			Texture2D texture2D = new Texture2D(64, 64, TextureFormat.RGBA32, mipChain: false, linear: true)
			{
				name = name,
				filterMode = FilterMode.Bilinear,
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.DontSave
			};
			Color32[] array = new Color32[4096];
			Vector2 vector = new Vector2(31f, 31f);
			for (int i = 0; i < 64; i++)
			{
				for (int j = 0; j < 64; j++)
				{
					Vector2 vector2 = new Vector2((float)j + 0.5f, (float)i + 0.5f) - new Vector2(32f, 32f);
					Vector2 vector3 = new Vector2(Mathf.Abs(vector2.x), Mathf.Abs(vector2.y)) - (vector - Vector2.one * 14f);
					float num = new Vector2(Mathf.Max(vector3.x, 0f), Mathf.Max(vector3.y, 0f)).magnitude + Mathf.Min(Mathf.Max(vector3.x, vector3.y), 0f) - 14f;
					float num2 = (ring ? (Mathf.Clamp01(0.5f - num / 1.1f) * Mathf.Clamp01(0.5f + (num + 3.2f) / 1.1f)) : Mathf.Clamp01(0.5f - num / 1.1f));
					array[i * 64 + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)Mathf.RoundToInt(num2 * 255f));
				}
			}
			texture2D.SetPixels32(array);
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			Sprite sprite = Sprite.Create(texture2D, new Rect(0f, 0f, 64f, 64f), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, new Vector4(20f, 20f, 20f, 20f));
			sprite.name = name;
			sprite.hideFlags = HideFlags.DontSave;
			return sprite;
		}

		private static void SizeText(TMP_Text text, float size, TextAlignmentOptions alignment, bool wrap = false, float minimum = 0f)
		{
			if (!(text == null))
			{
				Color color = text.color;
				InkText(text, color, size, alignment, wrap, minimum);
			}
		}

		private static void InkText(TMP_Text text, Color color, float size, TextAlignmentOptions alignment, bool wrap = false, float minimum = 0f)
		{
			if (!(text == null))
			{
				text.color = color;
				text.alignment = alignment;
				text.fontStyle &= ~FontStyles.Italic;
				text.enableAutoSizing = minimum > 0f;
				if (minimum > 0f)
				{
					text.fontSizeMax = size;
					text.fontSizeMin = minimum;
				}
				else
				{
					text.fontSize = size;
				}
				text.textWrappingMode = (wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap);
				text.overflowMode = ((!wrap) ? TextOverflowModes.Ellipsis : TextOverflowModes.Truncate);
			}
		}

		private Image MenuDivider(Transform parent, string name)
		{
			Image image = ThemeDivider(parent, name);
			image.color = new Color(1f, 1f, 1f, 0.16f);
			return image;
		}

		private Image ThemeDivider(Transform parent, string name)
		{
			GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
			obj.transform.SetParent(parent, worldPositionStays: false);
			Image component = obj.GetComponent<Image>();
			component.sprite = ThemeFill;
			component.type = Image.Type.Sliced;
			component.pixelsPerUnitMultiplier = 8f;
			component.color = new Color(1f, 1f, 1f, 0.16f);
			component.raycastTarget = false;
			return component;
		}

		private void ThemeNewGame(RectTransform panel)
		{
			Transform parent = createLobbyScreen.transform;
			newGameThemed = true;
			for (int i = 0; i < newGameDividers.Length; i++)
			{
				newGameDividers[i] = MenuDivider(panel, "Card divider " + i);
			}
			string[] array = new string[7] { "new_game_mode", "new_game_pile", "new_game_visibility", "new_game_streamer", "new_game_players", "new_game_level", "new_game_difficulty" };
			foreach (string childName in array)
			{
				SizeText(FindDeepChild(parent, childName)?.GetComponent<TMP_Text>(), 26f, TextAlignmentOptions.Center, wrap: false, 16f);
			}
			array = new string[7] { "Session Mode Label", "Pile Label", "Visibility Label", "Streamer Label", "Players Label", "Search Level Label", "Difficulty Label" };
			foreach (string childName2 in array)
			{
				SizeText(FindDeepChild(parent, childName2)?.GetComponent<TMP_Text>(), 28f, TextAlignmentOptions.MidlineLeft, wrap: true, 16f);
			}
			ThemeNewGameLayout();
		}

		private void ThemeNewGameLayout()
		{
			if (!newGameThemed || createLobbyScreen == null)
			{
				return;
			}
			Transform screen = createLobbyScreen.transform;
			if (!(FindDeepChild(screen, "New Game Panel") is RectTransform rectTransform))
			{
				return;
			}
			float inner = 828f;
			float left = -414f;
			float num = 0f - left;
			float nextX = num - 23f;
			float valueX = nextX - 23f - 10f - 150f;
			float prevX = valueX - 150f - 10f - 23f;
			float y = -30f;
			int divider = 0;
			List<(RectTransform rect, float y)> placed = new List<(RectTransform, float)>();
			Image[] array = newGameDividers;
			foreach (Image image in array)
			{
				if (image != null)
				{
					image.gameObject.SetActive(value: false);
				}
			}
			Row("Session Mode Label", "new_game_mode", "new_game_mode_description");
			Row("Pile Label", "new_game_pile", "new_game_pile_description");
			Row("Visibility Label", "new_game_visibility", null);
			Row("Streamer Label", "new_game_streamer", null);
			Row("Difficulty Label", "new_game_difficulty", null);
			if (!Row("Players Label", "new_game_players", "new_game_players_help"))
			{
				Row("Search Level Label", "new_game_level", null);
			}
			y -= 4f;
			Transform transform = FindDeepChild(screen, "new_game_players_warning");
			if ((object)transform != null && transform.gameObject.activeSelf)
			{
				InkText(transform.GetComponent<TMP_Text>(), NewGameNoteColor, 19f, TextAlignmentOptions.Center, wrap: true, 14f);
				Put(transform, 0f, y, inner, 34f);
				y -= 44f;
			}
			y = Mathf.Min(y, -578f);
			Transform transform2 = FindDeepChild(screen, "new_game_host_ip");
			Transform transform3 = FindDeepChild(screen, "Game settings button");
			bool flag = transform3 != null && transform3.gameObject.activeSelf && transform2 != null && transform2.gameObject.activeSelf;
			float num2 = (flag ? 200f : 250f);
			Put(transform3, left, y, num2, 60f, 0f);
			Put(transform2, flag ? (left + num2 + 19f) : left, y, num2, 60f, 0f);
			Put(FindDeepChild(screen, "new_game_start"), num - 330f, y, 330f, 60f, 0f);
			y -= 96f;
			float num3 = 0f - y;
			Vector2 vector = (rectTransform.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (rectTransform.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			rectTransform.sizeDelta = new Vector2(900f, num3);
			rectTransform.anchoredPosition = new Vector2(0f, 30f);
			foreach (var item3 in placed)
			{
				RectTransform item = item3.rect;
				float item2 = item3.y;
				item.anchoredPosition = new Vector2(item.anchoredPosition.x, num3 * 0.5f + item2);
			}
			string[] array2 = new string[7] { "new_game_mode", "new_game_pile", "new_game_visibility", "new_game_streamer", "new_game_players", "new_game_level", "new_game_difficulty" };
			foreach (string text in array2)
			{
				string[] array3 = new string[2] { "_prev", "_next" };
				foreach (string text2 in array3)
				{
					TMP_Text tMP_Text = FindDeepChild(screen, text + text2)?.GetComponentInChildren<TMP_Text>(includeInactive: true);
					if ((object)tMP_Text != null && tMP_Text.color != Color.white)
					{
						tMP_Text.color = Color.white;
					}
				}
			}
			array2 = new string[3] { "new_game_start", "new_game_host_ip", "Game settings button" };
			foreach (string childName in array2)
			{
				TMP_Text tMP_Text2 = FindDeepChild(screen, childName)?.GetComponentInChildren<TMP_Text>(includeInactive: true);
				if ((object)tMP_Text2 != null)
				{
					tMP_Text2.rectTransform.anchorMin = Vector2.zero;
					tMP_Text2.rectTransform.anchorMax = Vector2.one;
					tMP_Text2.rectTransform.offsetMin = new Vector2(14f, 4f);
					tMP_Text2.rectTransform.offsetMax = new Vector2(-14f, -4f);
					SizeText(tMP_Text2, 28f, TextAlignmentOptions.Center, wrap: false, 18f);
				}
			}
			void Put(Transform node, float x, float top, float width, float height, float pivotX = 0.5f)
			{
				if (node is RectTransform rectTransform2)
				{
					Vector2 anchorMin2 = (rectTransform2.anchorMax = new Vector2(0.5f, 0.5f));
					rectTransform2.anchorMin = anchorMin2;
					rectTransform2.pivot = new Vector2(pivotX, 0.5f);
					rectTransform2.sizeDelta = new Vector2(width, height);
					rectTransform2.anchoredPosition = new Vector2(x, 0f);
					placed.Add((rectTransform2, top - height * 0.5f));
				}
			}
			bool Row(string label, string value, string note)
			{
				Transform transform4 = FindDeepChild(screen, value);
				if (transform4 == null || !transform4.gameObject.activeSelf)
				{
					return false;
				}
				if (divider > 0 && divider <= newGameDividers.Length && newGameDividers[divider - 1] != null)
				{
					Image image2 = newGameDividers[divider - 1];
					image2.gameObject.SetActive(value: true);
					Put(image2.transform, 0f, y - 6f, inner, 2f);
					y -= 14f;
				}
				divider++;
				Put(FindDeepChild(screen, label), left, y, inner - 300f - 92f - 30f, 60f, 0f);
				Put(FindDeepChild(screen, value + "_prev"), prevX, y - 7f, 46f, 46f);
				Put(transform4, valueX, y, 300f, 60f);
				Put(FindDeepChild(screen, value + "_next"), nextX, y - 7f, 46f, 46f);
				y -= 60f;
				if (note != null)
				{
					Transform transform5 = FindDeepChild(screen, note);
					if ((object)transform5 != null && transform5.gameObject.activeSelf)
					{
						InkText(transform5.GetComponent<TMP_Text>(), NewGameNoteColor, 20f, TextAlignmentOptions.Top, wrap: true, 15f);
						Put(transform5, 0f, y - 2f, inner, 50f);
						y -= 54f;
					}
				}
				return true;
			}
		}

		public void SetNewGamePile(bool visible, bool needleStack)
		{
			if (createLobbyScreen == null)
			{
				return;
			}
			bool flag = false;
			string[] array = new string[4] { "Pile Label", "new_game_pile", "new_game_pile_prev", "new_game_pile_next" };
			foreach (string childName in array)
			{
				Transform transform = FindDeepChild(createLobbyScreen.transform, childName);
				if ((object)transform != null && transform.gameObject.activeSelf != visible)
				{
					transform.gameObject.SetActive(visible);
					flag = true;
				}
			}
			SetNamedText("new_game_pile", needleStack ? "Hay in a Needle Stack" : "Needle in a Haystack");
			TMP_Text tMP_Text = EnsureNewGamePileNote();
			if (tMP_Text != null)
			{
				bool flag2 = visible & needleStack;
				if (tMP_Text.gameObject.activeSelf != flag2)
				{
					tMP_Text.gameObject.SetActive(flag2);
					flag = true;
				}
				SetText(tMP_Text, "The heap is made of needles: dig, sell and build with them. They hurt to touch.");
			}
			if (flag)
			{
				SyncNewGameCards();
			}
		}

		private TMP_Text EnsureNewGamePileNote()
		{
			TMP_Text tMP_Text = FindDeepChild(createLobbyScreen.transform, "new_game_pile_description")?.GetComponent<TMP_Text>();
			if (tMP_Text != null)
			{
				return tMP_Text;
			}
			RectTransform rectTransform = FindDeepChild(createLobbyScreen.transform, "new_game_pile") as RectTransform;
			TMP_Text tMP_Text2 = FindDeepChild(createLobbyScreen.transform, "new_game_players_warning")?.GetComponent<TMP_Text>();
			if (rectTransform == null || tMP_Text2 == null)
			{
				return null;
			}
			tMP_Text = UnityEngine.Object.Instantiate(tMP_Text2, rectTransform.parent, worldPositionStays: false);
			tMP_Text.name = "new_game_pile_description";
			tMP_Text.rectTransform.anchorMin = rectTransform.anchorMin;
			tMP_Text.rectTransform.anchorMax = rectTransform.anchorMax;
			tMP_Text.rectTransform.pivot = rectTransform.pivot;
			tMP_Text.rectTransform.sizeDelta = new Vector2(440f, 44f);
			tMP_Text.fontStyle = FontStyles.Normal;
			tMP_Text.alignment = TextAlignmentOptions.Center;
			tMP_Text.enableAutoSizing = true;
			tMP_Text.fontSizeMin = 12f;
			tMP_Text.fontSizeMax = 16f;
			tMP_Text.raycastTarget = false;
			tMP_Text.gameObject.SetActive(value: false);
			return tMP_Text;
		}

		public void SetNeedleStackHealth(bool visible, int health, int maximum)
		{
			bool flag = visible && maximum > 0 && gameplayHudVisible && activeScreenName == "gameplay";
			if (flag && stackHealthRoot == null)
			{
				BuildNeedleStackHealth();
			}
			if (stackHealthRoot == null)
			{
				return;
			}
			if (stackHealthRoot.gameObject.activeSelf != flag)
			{
				stackHealthRoot.gameObject.SetActive(flag);
			}
			if (!flag)
			{
				stackHealthLast = -1;
				stackHealthFlash = 0f;
				return;
			}
			if (stackHealthLast >= 0 && health < stackHealthLast)
			{
				stackHealthFlash = 1f;
			}
			stackHealthLast = health;
			stackHealthFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01((float)health / (float)maximum), 1f);
			stackHealthFill.color = Color.Lerp(StackHealthRed, StackHealthHit, stackHealthFlash * 0.72f);
			stackHealthFlash = Mathf.MoveTowards(stackHealthFlash, 0f, Time.unscaledDeltaTime * 2.4f);
		}

		private void BuildNeedleStackHealth()
		{
			Transform transform = FindDeepChild(base.transform, "Money and timer counters");
			if (!(transform == null))
			{
				Image image = StackHealthCapsule(transform, "Needle stack health", StackHealthOutline, 12f);
				stackHealthRoot = image.rectTransform;
				RectTransform rectTransform = stackHealthRoot;
				Vector2 anchorMin = (stackHealthRoot.anchorMax = new Vector2(0f, 1f));
				rectTransform.anchorMin = anchorMin;
				stackHealthRoot.pivot = new Vector2(0f, 0.5f);
				stackHealthRoot.anchoredPosition = new Vector2(18f, -56f);
				stackHealthRoot.sizeDelta = new Vector2(334.875f, 12f);
				stackHealthRoot.SetAsLastSibling();
				float height = 7f;
				Image image2 = StackHealthCapsule(stackHealthRoot, "Track", StackHealthTrack, height);
				image2.rectTransform.anchorMin = Vector2.zero;
				image2.rectTransform.anchorMax = Vector2.one;
				image2.rectTransform.offsetMin = Vector2.one * 2.5f;
				image2.rectTransform.offsetMax = -Vector2.one * 2.5f;
				stackHealthFill = StackHealthCapsule(image2.rectTransform, "Health", StackHealthRed, height);
				stackHealthFill.rectTransform.anchorMin = Vector2.zero;
				stackHealthFill.rectTransform.anchorMax = Vector2.one;
				RectTransform rectTransform2 = stackHealthFill.rectTransform;
				anchorMin = (stackHealthFill.rectTransform.offsetMax = Vector2.zero);
				rectTransform2.offsetMin = anchorMin;
				stackHealthRoot.gameObject.SetActive(value: false);
			}
		}

		private static Image StackHealthCapsule(Transform parent, string name, Color color, float height)
		{
			GameObject obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			obj.layer = parent.gameObject.layer;
			obj.transform.SetParent(parent, worldPositionStays: false);
			Image component = obj.GetComponent<Image>();
			component.sprite = RoundedBarSprite();
			component.type = Image.Type.Sliced;
			component.pixelsPerUnitMultiplier = 14f / Mathf.Max(1f, height);
			component.color = color;
			component.raycastTarget = false;
			return component;
		}

		public void ShowSkinUnlocked(SkinReward reward)
		{
			if (reward != null)
			{
				ShowGameplayNotice(string.Format(GameLocalization.Text("Unlocked {0}! Find it in your locker."), SkinCatalog.Name(reward.style)), MinimalUiIcons.Get("Unlock"), "skin:" + reward.receipt);
			}
		}

		public void ShowGameplayNotice(string text, Sprite icon, string eventKey = null)
		{
			EnsureGameplayNotifications()?.Show(text, icon, eventKey);
		}

		public void SetPinnedGameplayNotice(string key, string text, Sprite icon)
		{
			if (string.IsNullOrEmpty(text))
			{
				notifications?.SetPinned(key, null, null);
			}
			else
			{
				EnsureGameplayNotifications()?.SetPinned(key, text, icon);
			}
		}

		private GameplayNotificationStack EnsureGameplayNotifications()
		{
			if (gameplayScreen == null)
			{
				return null;
			}
			if (notifications == null)
			{
				notifications = GameplayNotificationStack.Create((RectTransform)gameplayScreen.transform, (interactionPromptText != null) ? interactionPromptText : timerText);
			}
			if (notifications == null)
			{
				return null;
			}
			PlaceGameplayNotifications();
			notifications.gameObject.SetActive(gameplayHudVisible);
			return notifications;
		}

		private void KeepMenusAboveIncapacitation()
		{
			bool flag = activeScreenName == "pause" || activeScreenName == "settings";
			if (needlePartyWipeGroup != null)
			{
				needlePartyWipeGroup.interactable = !flag && !needleScreenWasDowned;
				needlePartyWipeGroup.blocksRaycasts = !flag && !needleScreenWasDowned;
			}
			if (flag)
			{
				CanvasGroup canvasGroup = ((activeScreenName == "pause") ? pauseScreen : settingsScreen);
				if (canvasGroup != null)
				{
					canvasGroup.transform.SetAsLastSibling();
				}
				if (titleText != null && titleText.gameObject.activeInHierarchy)
				{
					titleText.transform.SetAsLastSibling();
				}
			}
		}

		private void EnsurePauseBackdrop()
		{
			if (Application.isPlaying)
			{
				CanvasGroup[] array = new CanvasGroup[9] { pauseScreen, settingsScreen, confirmDialog, wardrobeScreen, crewLobbyScreen, createLobbyScreen, findLobbyScreen, loadGameScreen, leaderboardScreen };
				for (int i = 0; i < array.Length; i++)
				{
					AddMenuBackdrop(array[i]);
				}
			}
		}

		private static void AddMenuBackdrop(Component screen)
		{
			if (!(screen == null) && !(screen.transform.Find("Pause Backdrop") != null))
			{
				GameObject gameObject = new GameObject("Pause Backdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
				gameObject.layer = screen.gameObject.layer;
				gameObject.GetComponent<LayoutElement>().ignoreLayout = true;
				RectTransform obj = (RectTransform)gameObject.transform;
				obj.SetParent(screen.transform, worldPositionStays: false);
				obj.anchorMin = Vector2.zero;
				obj.anchorMax = Vector2.one;
				obj.offsetMin = new Vector2(-4000f, -4000f);
				obj.offsetMax = new Vector2(4000f, 4000f);
				obj.localScale = Vector3.one;
				Image component = gameObject.GetComponent<Image>();
				component.color = MenuBackdropColor;
				component.raycastTarget = false;
				obj.SetAsFirstSibling();
			}
		}

		internal static void StylePauseAction(Button button, TMP_Text label, bool discord)
		{
			if (!(button == null) && !(label == null))
			{
				HudOutline.Text(label);
				label.color = (discord ? ((Color)new Color32(100, 155, byte.MaxValue, byte.MaxValue)) : Color.white);
				button.targetGraphic = label;
				button.transition = Selectable.Transition.ColorTint;
				ColorBlock colors = button.colors;
				Color color = (colors.selectedColor = Color.white);
				Color normalColor = (colors.highlightedColor = color);
				colors.normalColor = normalColor;
				colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
				colors.colorMultiplier = 1f;
				button.colors = colors;
				UiHoverTextGrow component = button.GetComponent<UiHoverTextGrow>();
				if (component != null)
				{
					component.ConfigureLegacyLabelOnly(label);
				}
			}
		}

		public void LayoutPauseActions()
		{
			List<Button> list = new List<Button>();
			string[] pauseActionOrder = PauseActionOrder;
			foreach (string text in pauseActionOrder)
			{
				if (buttonLookup.TryGetValue(text, out var value) && value.button != null && value.button.gameObject.activeSelf)
				{
					StylePauseAction(value.button, value.label, text == "pause_report_bugs");
					list.Add(value.button);
				}
			}
			for (int j = 0; j < list.Count; j++)
			{
				RectTransform obj = (RectTransform)list[j].transform;
				obj.anchoredPosition = new Vector2(obj.anchoredPosition.x, (float)(list.Count - 1) * 31f - (float)j * 62f);
				list[j].navigation = new Navigation
				{
					mode = Navigation.Mode.Explicit,
					selectOnUp = list[(j + list.Count - 1) % list.Count],
					selectOnDown = list[(j + 1) % list.Count]
				};
			}
			LinkCrewRosterNavigation();
		}

		internal bool ShowPhotosensitivityWarning()
		{
			if (loadingScreen == null)
			{
				return false;
			}
			if (photosensitivityRoot == null && !BuildPhotosensitivityWarning())
			{
				return false;
			}
			SetPhotosensitivityText(photosensitivityTitle, PhotosensitivityTitleKey, FontStyles.Bold);
			SetPhotosensitivityText(photosensitivityBody, PhotosensitivityBodyKey, FontStyles.Normal);
			SetPhotosensitivityText(photosensitivityAdvice, PhotosensitivityAdviceKey, FontStyles.Normal);
			photosensitivityRoot.gameObject.SetActive(value: true);
			photosensitivityRoot.SetAsLastSibling();
			return true;
		}

		private static void SetPhotosensitivityText(TMP_Text label, string key, FontStyles style)
		{
			string code = GameLocalization.CurrentCode;
			var catalog = GameLocalization.Catalog;
			var font = catalog?.Font(code) ?? catalog?.ExtendedLatinFont;
			if (font != null)
			{
				GameUiTypography.KeepOwnFont(label);
				label.font = font;
				label.fontSharedMaterial = font.material;
				label.fontStyle = style;
			}

			string translated = GameLocalization.Text(key);
			bool rightToLeft = code == "ar" || code == "he";
			label.textWrappingMode = rightToLeft ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;
			if (!rightToLeft)
			{
				label.text = translated;
				return;
			}

			// Break logical lines first so TMP does not wrap a paragraph in visual order.
			var lines = new List<string>();
			foreach (string paragraph in translated.Split('\n'))
			{
				string line = "";
				foreach (string word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
				{
					string next = line.Length == 0 ? word : line + " " + word;
					string shaped = GameLocalizationSupplement.ForDisplay(next, code);
					if (line.Length > 0 && label.GetPreferredValues(shaped).x > label.rectTransform.rect.width)
					{
						lines.Add(GameLocalizationSupplement.ForDisplay(line, code));
						line = word;
					}
					else
					{
						line = next;
					}
				}
				lines.Add(GameLocalizationSupplement.ForDisplay(line, code));
			}
			label.text = string.Join("\n", lines);
		}

		internal void HidePhotosensitivityWarning()
		{
			if (photosensitivityRoot != null)
			{
				photosensitivityRoot.gameObject.SetActive(value: false);
			}
			HideStudioTitleCard();
		}

		private void ApplyBootLoadingLabel()
		{
			if (loadingDotsLabel == null && loadingScreen != null)
			{
				loadingDotsLabel = loadingScreen.GetComponentInChildren<LoadingDotsAnimator>(includeInactive: true);
			}
			if (loadingDotsLabel != null && loadingDotsLabel.gameObject.activeSelf != mainMenuShownThisLaunch)
			{
				loadingDotsLabel.gameObject.SetActive(mainMenuShownThisLaunch);
			}
		}

		private static void NoteLoadingCoverLifted()
		{
			if (SceneManager.GetActiveScene().name == "Lobby")
			{
				mainMenuShownThisLaunch = true;
			}
		}

		private bool BuildPhotosensitivityWarning()
		{
			TMP_Text tMP_Text = ((!(settingsScreen != null)) ? null : settingsScreen.transform.Find("Design Frame/Settings Title")?.GetComponent<TMP_Text>());
			TMP_Text tMP_Text2 = SettingsRowTemplate("gfx_shadows")?.label;
			if (tMP_Text == null)
			{
				tMP_Text = titleText;
			}
			if (tMP_Text2 == null)
			{
				tMP_Text2 = interactionPromptText;
			}
			if (tMP_Text == null || tMP_Text2 == null)
			{
				return false;
			}
			GameObject gameObject = new GameObject("Photosensitivity Warning", typeof(RectTransform));
			photosensitivityRoot = (RectTransform)gameObject.transform;
			photosensitivityRoot.SetParent(loadingScreen.transform, worldPositionStays: false);
			RectTransform rectTransform = photosensitivityRoot;
			RectTransform rectTransform2 = photosensitivityRoot;
			Vector2 vector = (photosensitivityRoot.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (rectTransform2.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			photosensitivityRoot.anchoredPosition = Vector2.zero;
			photosensitivityRoot.sizeDelta = new Vector2(1100f, 600f);
			photosensitivityRoot.localScale = Vector3.one;
			photosensitivityTitle = AddPhotosensitivityText(tMP_Text, "Title", 44f, 150f);
			photosensitivityBody = AddPhotosensitivityText(tMP_Text2, "Body", 25f, 20f);
			photosensitivityAdvice = AddPhotosensitivityText(tMP_Text2, "Advice", 25f, -130f);
			gameObject.SetActive(value: false);
			return true;
		}

		private TMP_Text AddPhotosensitivityText(TMP_Text source, string name, float size, float y)
		{
			TMP_Text tMP_Text = UnityEngine.Object.Instantiate(source, photosensitivityRoot, worldPositionStays: false);
			tMP_Text.name = name;
			for (int num = tMP_Text.transform.childCount - 1; num >= 0; num--)
			{
				UnityEngine.Object.Destroy(tMP_Text.transform.GetChild(num).gameObject);
			}
			tMP_Text.raycastTarget = false;
			tMP_Text.enableAutoSizing = false;
			tMP_Text.fontSize = size;
			tMP_Text.alignment = TextAlignmentOptions.Center;
			tMP_Text.textWrappingMode = TextWrappingModes.Normal;
			tMP_Text.overflowMode = TextOverflowModes.Overflow;
			tMP_Text.alpha = 1f;
			GameLocalization.KeepOriginal(tMP_Text);
			RectTransform rectTransform = tMP_Text.rectTransform;
			Vector2 vector = (rectTransform.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (rectTransform.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			rectTransform.anchoredPosition = new Vector2(0f, y);
			rectTransform.sizeDelta = new Vector2(1100f, 140f);
			rectTransform.localScale = Vector3.one;
			tMP_Text.gameObject.SetActive(value: true);
			return tMP_Text;
		}

		private void RestorePillsHudPulse()
		{
			foreach (KeyValuePair<Transform, (Vector3, Vector3)> pillHudScale in pillHudScales)
			{
				if (pillHudScale.Key != null && pillHudScale.Key.localScale == pillHudScale.Value.Item2)
				{
					pillHudScale.Key.localScale = pillHudScale.Value.Item1;
				}
			}
			pillHudScales.Clear();
		}

		private void UpdatePillsHudPulse()
		{
			RestorePillsHudPulse();
			float hudPulse = PillsPresentation.HudPulse;
			if (!(hudPulse <= 0f) && !(gameplayScreen == null) && gameplayHudVisible && !(activeScreenName != "gameplay"))
			{
				for (int i = 0; i < gameplayScreen.transform.childCount; i++)
				{
					Transform child = gameplayScreen.transform.GetChild(i);
					Vector3 localScale = child.localScale;
					Vector3 vector = localScale * (1f - hudPulse);
					pillHudScales[child] = (localScale, vector);
					child.localScale = vector;
				}
			}
		}

		private void OnDisable()
		{
			RestorePillsHudPulse();
		}

		public void SetQuotaPaymentNotice(int day, bool due)
		{
			if (due && gameplayHudVisible && !(activeScreenName != "gameplay") && day != quotaNotifiedDay)
			{
				ShowGameplayNotice(GameLocalization.Text("Pay your quota at the gnome."), MinimalUiIcons.Get("MoneySign"), "quota:" + day);
				quotaNotifiedDay = day;
			}
		}

		public void SetDailyQuotaWarning(int day, int stage)
		{
			if (!(quotaRoot == null))
			{
				if (day != quotaWarningDay)
				{
					quotaWarningDay = day;
					quotaWarningStage = 0;
				}
				if (stage > quotaWarningStage && gameplayHudVisible)
				{
					GameplayEventSfx.PlayLocalUiEvent(GameplaySfxEvent.QuotaWarning, 0.85f + (float)stage * 0.06f, (stage >= 3) ? 0.85f : 0.65f);
				}
				quotaWarningStage = Mathf.Max(quotaWarningStage, stage);
				float num = ((stage > 0) ? (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * ((stage >= 3) ? 6f : 3f))) : 0f);
				quotaStatus.color = ((stage >= 3) ? new Color32(byte.MaxValue, 110, 85, byte.MaxValue) : ((stage > 0) ? new Color32(byte.MaxValue, 208, 100, byte.MaxValue) : ((Color32)Color.white)));
				quotaStatus.rectTransform.localScale = Vector3.one * (1f + num * ((stage >= 3) ? 0.12f : 0.06f));
				quotaRoot.localScale = Vector3.one * (1f + num * ((stage >= 4) ? 0.035f : 0f));
			}
		}

		internal bool TryGetQuotaBounds(out Rect bounds)
		{
			bounds = default;
			if (!quotaRoot || !quotaRoot.gameObject.activeInHierarchy)
				return false;

			Canvas canvas = quotaRoot.GetComponentInParent<Canvas>();
			Camera camera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
			Rect rect = quotaRoot.rect;
			Vector2 lower = RectTransformUtility.WorldToScreenPoint(camera, quotaRoot.TransformPoint(rect.min));
			Vector2 upper = RectTransformUtility.WorldToScreenPoint(camera, quotaRoot.TransformPoint(rect.max));
			bounds = Rect.MinMaxRect(lower.x, Screen.height - upper.y, upper.x, Screen.height - lower.y);
			return true;
		}

		public void SetDailyQuota(bool visible, string heading, string amount, string status, Color color)
		{
			if (!visible)
			{
				quotaWarningDay = (quotaWarningStage = 0);
				quotaNotifiedDay = 0;
				if (quotaRoot != null)
				{
					quotaRoot.gameObject.SetActive(value: false);
				}
				return;
			}
			if (quotaRoot == null)
			{
				Transform transform = FindDeepChild(base.transform, "Timer Canvas");
				if (transform == null)
				{
					return;
				}
				quotaRoot = QuotaRect("Daily crew quota", transform, new Vector2(540f, 105f), new Vector2(18f, -18f));
				quotaHeading = QuotaLabel("Day", 0f, 30f);
				quotaAmount = QuotaLabel("Available money", -35f, 30f);
				quotaStatus = QuotaLabel("Until dawn", -70f, 25f);
			}
			quotaRoot.gameObject.SetActive(gameplayHudVisible);
			quotaAmount.color = color;
			SetText(quotaHeading, heading);
			SetText(quotaAmount, amount);
			SetText(quotaStatus, status);
			GameUiTypography.Apply(quotaHeading);
			GameUiTypography.Apply(quotaAmount);
			GameUiTypography.Apply(quotaStatus);
		}

		public void PlayBigMoneyGain(int amount)
		{
            // Balance changes have no floating cash label.
        }

		private TMP_Text GainLabel(TMP_Text existing, string name, TMP_Text like)
		{
			if (existing != null)
			{
				existing.gameObject.SetActive(value: true);
				return existing;
			}
			GameObject obj = new GameObject(name, typeof(RectTransform))
			{
				layer = like.gameObject.layer
			};
			RectTransform obj2 = (RectTransform)obj.transform;
			obj2.SetParent(like.rectTransform.parent, worldPositionStays: false);
			Vector2 anchorMin = (obj2.anchorMax = like.rectTransform.anchorMin);
			obj2.anchorMin = anchorMin;
			obj2.pivot = new Vector2(0f, 0.5f);
			obj2.sizeDelta = new Vector2(320f, 44f);
			TextMeshProUGUI textMeshProUGUI = obj.AddComponent<TextMeshProUGUI>();
			textMeshProUGUI.font = like.font;
			textMeshProUGUI.fontSize = Mathf.Max(30f, like.fontSize * 1.1f);
			textMeshProUGUI.alignment = TextAlignmentOptions.Left;
			textMeshProUGUI.textWrappingMode = TextWrappingModes.NoWrap;
			textMeshProUGUI.raycastTarget = false;
			textMeshProUGUI.richText = false;
			textMeshProUGUI.color = new Color32(135, 206, 127, byte.MaxValue);
			HudOutline.Text(textMeshProUGUI);
			return textMeshProUGUI;
		}

		private void UpdateBigMoneyGain()
		{
			if (bigGainStartedAt < 0f)
			{
				return;
			}
			float num = (Time.unscaledTime - bigGainStartedAt) / 1.9f;
			bool reducedMotion = GameplayPresentationSettings.ReducedMotion;
			float pop;
			float rise;
			float alpha;
			if (num >= 1f || !gameplayHudVisible)
			{
				bigGainStartedAt = -1f;
				if (bigGainMoneyLabel != null)
				{
					bigGainMoneyLabel.gameObject.SetActive(value: false);
				}
				if (bigGainQuotaLabel != null)
				{
					bigGainQuotaLabel.gameObject.SetActive(value: false);
				}
				if (quotaAmount != null)
				{
					quotaAmount.rectTransform.localScale = Vector3.one;
				}
			}
			else
			{
				pop = (reducedMotion ? 1f : ((num < 0.12f) ? Mathf.Lerp(0.4f, 1.35f, num / 0.12f) : Mathf.Lerp(1.35f, 1f, Mathf.SmoothStep(0f, 1f, (num - 0.12f) / 0.2f))));
				rise = (reducedMotion ? 0f : (Mathf.SmoothStep(0f, 1f, num) * 34f));
				alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1f, num));
				Place(bigGainMoneyLabel, bigGainMoneyOrigin);
				Place(bigGainQuotaLabel, bigGainQuotaOrigin);
				if (quotaAmount != null)
				{
					float num2 = num * 1.9f;
					float num3 = ((reducedMotion || num2 > 1.1f) ? 0f : (Mathf.Abs(Mathf.Sin(num2 * MathF.PI * 2.7f)) * Mathf.Exp((0f - num2) * 2.6f)));
					quotaAmount.rectTransform.localScale = Vector3.one * (1f + num3 * 0.32f);
				}
			}
			void Place(TMP_Text label, Vector2 origin)
			{
				if (!(label == null) && label.gameObject.activeSelf)
				{
					label.rectTransform.anchoredPosition = origin + Vector2.up * rise;
					label.rectTransform.localScale = Vector3.one * pop;
					label.alpha = alpha;
				}
			}
		}

		private TMP_Text QuotaLabel(string name, float y, float fontSize)
		{
			TextMeshProUGUI textMeshProUGUI = QuotaRect(name, quotaRoot, new Vector2(540f, 35f), new Vector2(0f, y)).gameObject.AddComponent<TextMeshProUGUI>();
			textMeshProUGUI.font = ((timerText != null) ? timerText.font : GameUiTypography.MainFont);
			textMeshProUGUI.fontSize = fontSize;
			textMeshProUGUI.enableAutoSizing = true;
			textMeshProUGUI.fontSizeMin = fontSize * 0.72f;
			textMeshProUGUI.fontSizeMax = fontSize;
			textMeshProUGUI.alignment = TextAlignmentOptions.Left;
			textMeshProUGUI.textWrappingMode = TextWrappingModes.NoWrap;
			textMeshProUGUI.raycastTarget = false;
			HudOutline.Text(textMeshProUGUI);
			return textMeshProUGUI;
		}

		private static RectTransform QuotaRect(string name, Transform parent, Vector2 size, Vector2 position)
		{
			RectTransform obj = (RectTransform)new GameObject(name, typeof(RectTransform))
			{
				layer = parent.gameObject.layer
			}.transform;
			obj.SetParent(parent, worldPositionStays: false);
			Vector2 vector = (obj.pivot = new Vector2(0f, 1f));
			Vector2 anchorMin = (obj.anchorMax = vector);
			obj.anchorMin = anchorMin;
			obj.sizeDelta = size;
			obj.anchoredPosition = position;
			return obj;
		}

		public void EnsureSaveSlotList()
		{
			if (saveSlotsScroll != null || loadGameScreen == null)
			{
				return;
			}
			Transform transform = FindDeepChild(loadGameScreen.transform, "load_slot_0");
			if (transform == null)
			{
				return;
			}
			Transform parent = transform.parent;
			GameObject gameObject = new GameObject("Save Slots Scroll", typeof(RectTransform), typeof(ScrollRect));
			RectTransform rectTransform = (RectTransform)gameObject.transform;
			rectTransform.SetParent(parent, worldPositionStays: false);
			Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0.5f, 0.5f));
			rectTransform.anchorMin = anchorMin;
			rectTransform.sizeDelta = new Vector2(420f, 460f);
			rectTransform.anchoredPosition = new Vector2(-360f, 5f);
			GameObject obj = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
			RectTransform rectTransform2 = (RectTransform)obj.transform;
			rectTransform2.SetParent(rectTransform, worldPositionStays: false);
			rectTransform2.anchorMin = Vector2.zero;
			rectTransform2.anchorMax = Vector2.one;
			rectTransform2.offsetMin = Vector2.zero;
			rectTransform2.offsetMax = new Vector2(-18f, 0f);
			obj.GetComponent<Image>().color = Color.clear;
			RectTransform rectTransform3 = (RectTransform)new GameObject("Save Slots", typeof(RectTransform)).transform;
			rectTransform3.SetParent(rectTransform2, worldPositionStays: false);
			rectTransform3.anchorMin = new Vector2(0f, 1f);
			rectTransform3.anchorMax = Vector2.one;
			rectTransform3.pivot = new Vector2(0.5f, 1f);
			rectTransform3.sizeDelta = new Vector2(0f, 3600f);
			List<NamedButton> list = new List<NamedButton>(buttons);
			saveSlotsScroll = gameObject.GetComponent<ScrollRect>();
			saveSlotsScroll.viewport = rectTransform2;
			saveSlotsScroll.content = rectTransform3;
			saveSlotsScroll.horizontal = false;
			saveSlotsScroll.vertical = true;
			saveSlotsScroll.movementType = ScrollRect.MovementType.Clamped;
			saveSlotsScroll.scrollSensitivity = 35f;
			saveSlotsScroll.onValueChanged.AddListener((Vector2 _) =>
			{
				RefreshScrollableText(saveSlotsScroll);
			});
			for (int num = 0; num < 50; num++)
			{
				string text = "load_slot_" + num;
				Transform transform2 = FindDeepChild(loadGameScreen.transform, text);
				if (transform2 == null)
				{
					transform2 = UnityEngine.Object.Instantiate(transform, rectTransform3, worldPositionStays: false);
					transform2.name = text;
					AddRuntimeButton(list, text, transform2);
				}
				transform2.SetParent(rectTransform3, worldPositionStays: false);
				RectTransform obj2 = (RectTransform)transform2;
				obj2.anchorMin = new Vector2(0f, 1f);
				obj2.anchorMax = Vector2.one;
				obj2.pivot = new Vector2(0.5f, 1f);
				obj2.sizeDelta = new Vector2(-8f, 52f);
				obj2.anchoredPosition = new Vector2(0f, (float)(-num) * 72f);
				EventTrigger eventTrigger = transform2.GetComponent<EventTrigger>() ?? transform2.gameObject.AddComponent<EventTrigger>();
				eventTrigger.triggers = new List<EventTrigger.Entry>();
				EventTrigger.Entry entry = new EventTrigger.Entry
				{
					eventID = EventTriggerType.Select
				};
				int index = num;
				entry.callback.AddListener((BaseEventData _) =>
				{
					RevealSaveSlot(index);
				});
				eventTrigger.triggers.Add(entry);
				EventTrigger.Entry entry2 = new EventTrigger.Entry
				{
					eventID = EventTriggerType.Scroll
				};
				entry2.callback.AddListener((BaseEventData e) =>
				{
					saveSlotsScroll.OnScroll((PointerEventData)e);
				});
				eventTrigger.triggers.Add(entry2);
				EventTriggerType[] array = new EventTriggerType[4]
				{
					EventTriggerType.InitializePotentialDrag,
					EventTriggerType.BeginDrag,
					EventTriggerType.Drag,
					EventTriggerType.EndDrag
				};
				foreach (EventTriggerType kind in array)
				{
					EventTrigger.Entry entry3 = new EventTrigger.Entry
					{
						eventID = kind
					};
					entry3.callback.AddListener((BaseEventData e) =>
					{
						PointerEventData eventData = (PointerEventData)e;
						switch (kind)
						{
						case EventTriggerType.InitializePotentialDrag:
							saveSlotsScroll.OnInitializePotentialDrag(eventData);
							break;
						case EventTriggerType.BeginDrag:
							saveSlotsScroll.OnBeginDrag(eventData);
							break;
						case EventTriggerType.Drag:
							saveSlotsScroll.OnDrag(eventData);
							break;
						case EventTriggerType.EndDrag:
							saveSlotsScroll.OnEndDrag(eventData);
							break;
						}
					});
					eventTrigger.triggers.Add(entry3);
				}
			}
			buttons = list.ToArray();
			RebuildLookup();
			EnsureVerticalScrollbar(saveSlotsScroll);
			LetListOutlinesBleed(saveSlotsScroll);
			if (menuRevampApplied)
			{
				LayoutLoadPanel();
			}
			saveSlotsScroll.verticalNormalizedPosition = 1f;
			Transform transform3 = FindDeepChild(loadGameScreen.transform, "load_info_playtime Label");
			Transform transform4 = FindDeepChild(loadGameScreen.transform, "load_info_playtime");
			if (transform3 != null && transform4 != null)
			{
				savePlayersLabel = UnityEngine.Object.Instantiate(transform3, transform3.parent, worldPositionStays: false).GetComponent<TMP_Text>();
				savePlayersValue = UnityEngine.Object.Instantiate(transform4, transform4.parent, worldPositionStays: false).GetComponent<TMP_Text>();
				savePlayersLabel.name = "Save Players Label";
				savePlayersValue.name = "Save Players Value";
				SetRectY(savePlayersLabel.transform, -50f);
				SetRectY(savePlayersValue.transform, -50f);
				SetRectY(FindDeepChild(loadGameScreen.transform, "Load Visibility Label"), -100f);
				string[] array2 = new string[3] { "", "_prev", "_next" };
				foreach (string text2 in array2)
				{
					SetRectY(FindDeepChild(loadGameScreen.transform, "load_game_visibility" + text2), -150f);
				}
				SetSavePlayerDetails(visible: false, 1);
			}
		}

		public void LayoutVisibleSaveSlots(IReadOnlyList<int> order = null)
		{
			if (saveSlotsScroll == null)
			{
				return;
			}
			if (order != null)
			{
				for (int i = 0; i < order.Count; i++)
				{
					FindDeepChild(saveSlotsScroll.content, "load_slot_" + order[i])?.SetSiblingIndex(i);
				}
			}
			int num = 0;
			foreach (RectTransform item in saveSlotsScroll.content)
			{
				if (item.gameObject.activeSelf)
				{
					item.anchoredPosition = new Vector2(0f, (float)(-(num++)) * 72f);
				}
			}
			RectTransform content = saveSlotsScroll.content;
			content.sizeDelta = new Vector2(content.sizeDelta.x, (float)num * 72f);
			float num2 = Mathf.Max(0f, content.rect.height - saveSlotsScroll.viewport.rect.height);
			content.anchoredPosition = new Vector2(0f, Mathf.Clamp(content.anchoredPosition.y, 0f, num2));
			if (num2 <= 0f)
			{
				saveSlotsScroll.StopMovement();
			}
			RefreshScrollableText(saveSlotsScroll);
		}

		private void RevealSaveSlot(int index)
		{
			if (!(saveSlotsScroll == null) && buttonLookup.TryGetValue("load_slot_" + index, out var value) && !(value.button == null) && value.button.gameObject.activeSelf)
			{
				float height = saveSlotsScroll.viewport.rect.height;
				float y = saveSlotsScroll.content.anchoredPosition.y;
				float num = 0f - ((RectTransform)value.button.transform).anchoredPosition.y;
				float num2 = num + 52f;
				float value2 = ((num < y) ? num : ((num2 > y + height) ? (num2 - height) : y));
				saveSlotsScroll.content.anchoredPosition = new Vector2(0f, Mathf.Clamp(value2, 0f, Mathf.Max(0f, saveSlotsScroll.content.rect.height - height)));
			}
		}

		public void SetSavePlayerDetails(bool visible, int players)
		{
			if (!(savePlayersLabel == null) && !(savePlayersValue == null))
			{
				savePlayersLabel.gameObject.SetActive(visible);
				savePlayersValue.gameObject.SetActive(visible);
				if (visible)
				{
					UiTitleCase.Apply(savePlayersLabel, GameLocalization.Text("Haystack size"));
					savePlayersValue.text = NeedleHaystackPlayerScale.DisplayName(players);
				}
			}
		}

		private void EnsureCounterGlass()
		{
			if (!Application.isPlaying || timerText == null)
			{
				return;
			}
			Sprite sprite = global::RecoveryArt.LoadSprite("NeedleInAHaystack/UI/CounterBorderFill");
			Transform parent = timerText.transform.parent;
			if (sprite == null || parent == null)
			{
				return;
			}
			foreach (Transform item in parent)
			{
				if (item.gameObject.activeSelf && item.name.EndsWith(" Border", StringComparison.Ordinal) && item is RectTransform rectTransform && !(parent.Find(item.name + " Glass") != null))
				{
					GameObject obj = new GameObject(item.name + " Glass", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image))
					{
						layer = item.gameObject.layer
					};
					RectTransform obj2 = (RectTransform)obj.transform;
					obj2.SetParent(parent, worldPositionStays: false);
					obj2.anchorMin = rectTransform.anchorMin;
					obj2.anchorMax = rectTransform.anchorMax;
					obj2.pivot = rectTransform.pivot;
					obj2.anchoredPosition = rectTransform.anchoredPosition;
					obj2.sizeDelta = rectTransform.sizeDelta;
					obj2.localScale = rectTransform.localScale;
					obj2.localRotation = rectTransform.localRotation;
					obj2.SetSiblingIndex(rectTransform.GetSiblingIndex());
					Image component = obj.GetComponent<Image>();
					component.sprite = sprite;
					component.preserveAspect = false;
					component.raycastTarget = false;
				}
			}
		}

		private void EnsureSessionHayCounter(Transform parent, TMP_Text money)
		{
			if (money == null)
			{
				return;
			}
			if (sessionHayText == null)
			{
				Transform transform = parent.Find("Session hay collected");
				sessionHayText = ((transform != null) ? transform.GetComponent<TMP_Text>() : null);
				if (sessionHayText == null)
				{
					sessionHayText = UnityEngine.Object.Instantiate(money, parent);
					sessionHayText.name = "Session hay collected";
					sessionHayText.color = Color.white;
					sessionHayText.raycastTarget = false;
					sessionHayText.text = string.Empty;
					sessionHayText.rectTransform.anchoredPosition = money.rectTransform.anchoredPosition + new Vector2(174f, 0f);
				}
			}
			if (sessionHayBorder == null)
			{
				RectTransform rectTransform = parent.Find("Hay Border") as RectTransform;
				if (rectTransform == null && parent.Find("Money Border") is RectTransform rectTransform2)
				{
					rectTransform = UnityEngine.Object.Instantiate(rectTransform2, parent);
					rectTransform.name = "Hay Border";
					rectTransform.anchoredPosition = rectTransform2.anchoredPosition + new Vector2(174f, 0f);
					rectTransform.SetAsFirstSibling();
				}
				sessionHayBorder = rectTransform;
				sessionHayIcon = CounterIcon(parent, "Session hay icon", "UI/MinimalIcons/HayBundle", new Vector2(211f, -101.25f), new Vector2(27f, 27f));
				sessionHayText.rectTransform.anchoredPosition = new Vector2(232f, -101.25f);
				sessionHayText.rectTransform.sizeDelta = new Vector2(112f, 38f);
			}
			parent.Find("Timer Icon")?.gameObject.SetActive(value: false);
			parent.Find("Session timer icon")?.gameObject.SetActive(value: false);
		}

		private static Image CounterIcon(Transform parent, string name, string resource, Vector2 position, Vector2 size)
		{
			Transform transform = parent.Find(name);
			if (transform != null)
			{
				return transform.GetComponent<Image>();
			}
			GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
			obj.transform.SetParent(parent, worldPositionStays: false);
			RectTransform obj2 = (RectTransform)obj.transform;
			Vector2 anchorMin = (obj2.anchorMax = new Vector2(0f, 1f));
			obj2.anchorMin = anchorMin;
			obj2.pivot = new Vector2(0.5f, 0.5f);
			obj2.anchoredPosition = position;
			obj2.sizeDelta = size;
			Image component = obj.GetComponent<Image>();
			component.sprite = global::RecoveryArt.LoadSprite(resource);
			component.preserveAspect = true;
			component.raycastTarget = false;
			return component;
		}

		public void SetSessionHayCollected(bool visible, long amount)
		{
			if (sessionHayText != null)
			{
				sessionHayText.gameObject.SetActive(visible);
				SetText(sessionHayText, EconomyDisplay.Hay(amount).ToString());
			}
			if (sessionHayBorder != null)
			{
				sessionHayBorder.gameObject.SetActive(visible);
			}
			if (sessionHayIcon != null)
			{
				sessionHayIcon.gameObject.SetActive(visible);
			}
		}

		private void EnsureSettingsBorderArt()
		{
			if (!Application.isPlaying || settingsBorderArtApplied || settingsScreen == null)
			{
				return;
			}
			Transform transform = settingsScreen.transform.Find("Design Frame");
			FrameSettingsFooter(transform);
			if (transform == null || LoadSettingsArt("PanelBorder") == null)
			{
				return;
			}
			settingsBorderArtApplied = true;
			if (transform.Find("Settings Panel") is RectTransform rectTransform && rectTransform.TryGetComponent<Image>(out var component))
			{
				settingsGlassMaterial = component.material;
				Color color = Color.Lerp(component.color, Color.black, 0.3f);
				color.a = component.color.a;
				settingsGlassFill = color;
			}
			string[] array = new string[5] { "settings_general", "settings_graphics", "settings_video", "settings_sound", "settings_keybinds" };
			for (int i = 0; i < array.Length; i++)
			{
				SkinSettingsControl(SettingsButtonTemplate(array[i]), "TabBorder" + (i + 1));
			}
			SkinSettingsControl(SettingsButtonTemplate("settings_controls_keyboard"), "TabBorder1");
			SkinSettingsControl(SettingsButtonTemplate("settings_controls_controller"), "TabBorder2");
			string[] array2 = new string[7] { "settings_general", "settings_graphics", "settings_video", "settings_sound", "settings_keybinds", "settings_controls_keyboard", "settings_controls_controller" };
			foreach (string id in array2)
			{
				TMP_Text tMP_Text = SettingsButtonTemplate(id)?.GetComponentInChildren<TMP_Text>(includeInactive: true);
				if ((object)tMP_Text != null)
				{
					tMP_Text.enableAutoSizing = false;
					tMP_Text.fontSize = 26f;
				}
			}
			if (transform.Find("Settings Panel") is RectTransform panel)
			{
				SkinSettingsPanel(panel);
			}
			array2 = new string[4] { "settings_dev", "settings_defaults", "settings_apply", "settings_back" };
			foreach (string id2 in array2)
			{
				SkinSettingsControl(SettingsButtonTemplate(id2), "FooterButtonBorder");
			}
			if (settingsRows != null)
			{
				SettingsRow[] array3 = settingsRows;
				foreach (SettingsRow settingsRow in array3)
				{
					if (settingsRow != null)
					{
						SkinSettingsControl(settingsRow.previous, "ArrowLeftBorder");
						SkinSettingsControl(settingsRow.next, "ArrowRightBorder");
						SkinSettingsControl(settingsRow.input, "ValueBoxBorder");
						if (settingsRow.control != null && settingsRow.control.targetGraphic is Image { name: "Value Pill" } image)
						{
							SkinSettingsGraphic(settingsRow.control, image, "WideFieldBorder", null);
						}
						if (settingsRow.slider != null && settingsRow.slider.targetGraphic is Image fill && settingsRow.slider.handleRect != null)
						{
							SkinSettingsGraphic(settingsRow.slider, fill, "SliderHandleBorder", SliderHandleSize(settingsRow.slider), solidWhite: true);
						}
					}
				}
			}
			if (languageDropdown != null)
			{
				SkinSettingsControl(languageDropdown, "WideFieldBorder");
			}
			StyleSettingsDropdownList(languageDropdown);
		}

		private void FrameSettingsFooter(Transform frame)
		{
			if (frame == null || settingsScreen == null)
			{
				return;
			}
			Transform transform = settingsScreen.transform;
			string[] array = new string[4] { "settings_dev", "settings_defaults", "settings_apply", "settings_status" };
			foreach (string n in array)
			{
				if (transform.Find(n) is RectTransform rectTransform)
				{
					rectTransform.SetParent(frame, worldPositionStays: false);
				}
			}
		}

		internal void SkinBorderArtControl(Selectable control, string art)
		{
			if (SettingsBorderArtReady && control != null && control.targetGraphic is Image fill)
			{
				SkinSettingsGraphic(control, fill, art, null);
			}
		}

		internal bool SkinBorderArtBox(Image box, string art)
		{
			if (!SettingsBorderArtReady || box == null)
			{
				return false;
			}
			if (!box.TryGetComponent<SettingsBorderArt>(out var component))
			{
				SkinSettingsGraphic(null, box, art, null);
			}
			return box.TryGetComponent<SettingsBorderArt>(out component);
		}

		internal void SkinBorderArtSlider(Slider slider)
		{
			if (SettingsBorderArtReady && slider != null && slider.targetGraphic is Image fill && slider.handleRect != null)
			{
				SkinSettingsGraphic(slider, fill, "SliderHandleBorder", SliderHandleSize(slider), solidWhite: true);
			}
		}

		internal void SkinBorderArtPanel(RectTransform panel)
		{
			if (SettingsBorderArtReady && panel != null)
			{
				SkinSettingsPanel(panel);
			}
		}

		private static Sprite LoadSettingsArt(string name)
		{
			return global::RecoveryArt.LoadSprite("UI/SettingsBorders/" + name);
		}

		private void SkinSettingsControl(Selectable control, string art)
		{
			if (control != null && control.targetGraphic is Image fill)
			{
				SkinSettingsGraphic(control, fill, art, null);
			}
		}

		private static Vector2 SliderHandleSize(Slider slider)
		{
			RectTransform handleRect = slider.handleRect;
			float num = ((handleRect.parent is RectTransform { rect: var rect }) ? rect.height : ((RectTransform)slider.transform).rect.height);
			return new Vector2(handleRect.sizeDelta.x, num + handleRect.sizeDelta.y);
		}

		private void SkinSettingsGraphic(Selectable control, Image fill, string art, Vector2? size, bool solidWhite = false)
		{
			if (!(fill == null) && !fill.TryGetComponent<SettingsBorderArt>(out var _))
			{
				Sprite sprite = LoadSettingsArt(art);
				Sprite sprite2 = LoadSettingsArt(art + "Fill");
				if (!(sprite == null) && !(sprite2 == null))
				{
					FitSettingsArt(sprite, size ?? fill.rectTransform.rect.size, out var type, out var outset);
					float pixelsPerUnit = SettingsArtPixelsPerUnit(sprite);
					HideReferenceBorder(fill.transform);
					ColorBlock? colors = ((control != null && control.transition == Selectable.Transition.ColorTint) ? new ColorBlock?(solidWhite ? SettingsSolidArtColors(control.colors) : SettingsArtColors(control.colors, settingsGlassFill)) : ((ColorBlock?)null));
					SettingsBorderArt.Restyle(fill, sprite2, type, pixelsPerUnit, (colors.HasValue | solidWhite) ? Color.white : settingsGlassFill, null, control, colors, solidWhite ? null : settingsGlassMaterial);
					SettingsArtOutset.Apply(fill, outset);
					AddSettingsArtImage(fill.rectTransform, "Settings Border Art", sprite, type, pixelsPerUnit, outset, Color.white, raycast: false).transform.SetAsFirstSibling();
				}
			}
		}

		private void SkinSettingsPanel(RectTransform panel)
		{
			if (panel.TryGetComponent<Image>(out var component) && !component.TryGetComponent<SettingsBorderArt>(out var _))
			{
				Sprite sprite = LoadSettingsArt("PanelBorder");
				Sprite sprite2 = LoadSettingsArt("PanelBorderFill");
				if (!(sprite == null) && !(sprite2 == null))
				{
					FitSettingsArt(sprite, panel.rect.size, out var type, out var outset);
					float pixelsPerUnit = SettingsArtPixelsPerUnit(sprite);
					HideReferenceBorder(panel);
					Image image = AddSettingsArtImage(panel, "Settings Border Fill", sprite2, type, pixelsPerUnit, outset, component.color, component.raycastTarget);
					image.material = component.material;
					image.transform.SetAsFirstSibling();
					SettingsBorderArt.Restyle(component, null, component.type, component.pixelsPerUnitMultiplier, null, false, null, null);
					AddSettingsArtImage(panel, "Settings Border Art", sprite, type, pixelsPerUnit, outset, Color.white, raycast: false).transform.SetAsLastSibling();
				}
			}
		}

		private static void HideReferenceBorder(Transform owner)
		{
			Transform transform = owner.Find("Reference Border Overlay");
			if ((object)transform != null && transform.TryGetComponent<Image>(out var component))
			{
				SettingsBorderArt.Restyle(component, null, component.type, component.pixelsPerUnitMultiplier, null, false, null, null);
			}
		}

		private static void FitSettingsArt(Sprite outline, Vector2 control, out Image.Type type, out Vector4 outset)
		{
			Vector2 vector = outline.rect.size * 0.5f - control;
			bool flag = control.x > 0f && vector.x >= 0f && vector.x <= 16f;
			bool flag2 = control.y > 0f && vector.y >= 0f && vector.y <= 16f;
			type = ((!(flag & flag2)) ? Image.Type.Sliced : Image.Type.Simple);
			float num = (flag ? (vector.x * 0.5f) : 3f);
			float num2 = (flag2 ? (vector.y * 0.5f) : 3f);
			outset = new Vector4(num, num2, num, num2);
		}

		private float SettingsArtPixelsPerUnit(Sprite outline)
		{
			return ((canvas != null) ? canvas.referencePixelsPerUnit : 100f) / (outline.pixelsPerUnit * 0.5f);
		}

		private static ColorBlock SettingsArtColors(ColorBlock from, Color fill)
		{
			ColorBlock result = from;
			result.normalColor = fill;
			result.highlightedColor = Color.Lerp(fill, TabActive, 0.18f);
			result.pressedColor = Color.Lerp(fill, TabActive, 0.32f);
			result.selectedColor = fill;
			result.disabledColor = ((from.disabledColor == from.normalColor) ? fill : new Color(fill.r, fill.g, fill.b, fill.a * 0.45f));
			result.colorMultiplier = 1f;
			return result;
		}

		private static ColorBlock SettingsSolidArtColors(ColorBlock from)
		{
			ColorBlock result = SettingsArtColors(from, Color.white);
			result.highlightedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
			result.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
			return result;
		}

		private static Image AddSettingsArtImage(RectTransform parent, string name, Sprite sprite, Image.Type type, float pixelsPerUnit, Vector4 outset, Color color, bool raycast, bool mark = true)
		{
			GameObject obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image))
			{
				layer = parent.gameObject.layer
			};
			RectTransform obj2 = (RectTransform)obj.transform;
			obj2.SetParent(parent, worldPositionStays: false);
			obj2.anchorMin = Vector2.zero;
			obj2.anchorMax = Vector2.one;
			obj2.pivot = new Vector2(0.5f, 0.5f);
			obj2.offsetMin = new Vector2(0f - outset.x, 0f - outset.y);
			obj2.offsetMax = new Vector2(outset.z, outset.w);
			obj2.localScale = Vector3.one;
			Image component = obj.GetComponent<Image>();
			component.sprite = sprite;
			component.type = type;
			component.pixelsPerUnitMultiplier = pixelsPerUnit;
			component.preserveAspect = false;
			component.fillCenter = true;
			component.color = color;
			component.raycastTarget = raycast;
			if (mark)
			{
				SettingsBorderArt.MarkAdded(component);
			}
			return component;
		}

		private void UpdateSettingsNavigation()
		{
			if (settingsScreen == null || !settingsScreen.gameObject.activeInHierarchy || settingsRows == null)
			{
				settingsNavigationLast = null;
				return;
			}
			EventSystem current = EventSystem.current;
			if (current == null)
			{
				return;
			}
			GameObject currentSelectedGameObject = current.currentSelectedGameObject;
			if (currentSelectedGameObject != settingsNavigationLast)
			{
				if ((Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) && settingsNavigationLast != null && currentSelectedGameObject != null && settingsNavigationTab == activeSettingsTabId && IsSettingsTab(currentSelectedGameObject) && TryGetSettingsRowIndex(settingsNavigationLast, out var index))
				{
					Selectable selectable = PreviousVisibleSettingsRow(index);
					if ((object)selectable != null)
					{
						current.SetSelectedGameObject(selectable.gameObject);
						currentSelectedGameObject = selectable.gameObject;
					}
				}
				settingsNavigationLast = currentSelectedGameObject;
			}
			settingsNavigationTab = activeSettingsTabId;
		}

		private bool IsSettingsTab(GameObject candidate)
		{
			string[] settingsTabIds = SettingsTabIds;
			foreach (string key in settingsTabIds)
			{
				if (buttonLookup.TryGetValue(key, out var value) && value.button != null && value.button.gameObject == candidate)
				{
					return true;
				}
			}
			return false;
		}

		private bool TryGetSettingsRowIndex(GameObject control, out int index)
		{
			index = 0;
			while (index < settingsRows.Length)
			{
				SettingsRow settingsRow = settingsRows[index];
				if (settingsRow?.root != null && settingsRow.root.activeInHierarchy && control.transform.IsChildOf(settingsRow.root.transform))
				{
					return true;
				}
				index++;
			}
			index = -1;
			return false;
		}

		private Selectable PreviousVisibleSettingsRow(int row)
		{
			for (int num = row - 1; num >= 0; num--)
			{
				SettingsRow settingsRow = settingsRows[num];
				if (!(settingsRow?.root == null) && settingsRow.root.activeInHierarchy)
				{
					Selectable[] array = new Selectable[4] { settingsRow.slider, settingsRow.control, settingsRow.input, settingsRow.previous };
					foreach (Selectable selectable in array)
					{
						if (selectable != null && selectable.isActiveAndEnabled && selectable.IsInteractable())
						{
							return selectable;
						}
					}
				}
			}
			return null;
		}

		internal bool TryGetTutorialStyle(out Sprite panel, out Sprite outline, out Material material, out Color color, out TMP_Text title, out TMP_Text body)
		{
			panel = (outline = null);
			material = null;
			color = Color.white;
			title = (body = null);
			if (settingsScreen == null)
			{
				return false;
			}
			Image image = settingsScreen.transform.Find("Design Frame/Settings Panel")?.GetComponent<Image>();
			Image image2 = ((!(image != null)) ? null : image.transform.Find("Reference Border Overlay")?.GetComponent<Image>());
			title = settingsScreen.transform.Find("Design Frame/Settings Title")?.GetComponent<TMP_Text>();
			body = SettingsRowTemplate("gfx_shadows")?.label;
			if (image == null || image2 == null || title == null || body == null)
			{
				return false;
			}
			panel = image.sprite;
			material = image.material;
			color = image.color;
			outline = image2.sprite;
			return true;
		}

		internal void SetShopTutorialMarker(Camera camera, Vector3 target, string label = "Shop")
		{
			if (!(camera != null) || !gameplayHudVisible || !(activeScreenName == "gameplay"))
			{
				if (shopTutorialMarker != null)
				{
					shopTutorialMarker.gameObject.SetActive(value: false);
				}
				return;
			}
			if (shopTutorialMarker == null && interactionPromptText != null)
			{
				shopTutorialMarker = UnityEngine.Object.Instantiate(interactionPromptText, gameplayScreen.transform, worldPositionStays: false);
				shopTutorialMarker.name = "First-time shop marker";
				shopTutorialMarker.raycastTarget = false;
				shopTutorialMarker.rectTransform.sizeDelta = new Vector2(180f, 50f);
				shopTutorialMarker.rectTransform.localScale = Vector3.one;
				shopTutorialMarker.alignment = TextAlignmentOptions.Center;
				GameLocalization.KeepOriginal(shopTutorialMarker);
			}
			if (!(shopTutorialMarker == null))
			{
				Vector3 vector = camera.WorldToViewportPoint(target);
				if (vector.z <= 0f)
				{
					vector.x = 1f - vector.x;
					vector.y = 0.1f;
				}
				RectTransform rectTransform = shopTutorialMarker.rectTransform;
				Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(Mathf.Clamp(vector.x, 0.08f, 0.92f), Mathf.Clamp(vector.y, 0.15f, 0.85f)));
				rectTransform.anchorMin = anchorMin;
				rectTransform.pivot = new Vector2(0.5f, 0.5f);
				rectTransform.anchoredPosition = Vector2.zero;
				shopTutorialMarker.text = GameLocalization.Text(label);
				shopTutorialMarker.gameObject.SetActive(value: true);
			}
		}

		public void SetSprintStamina(float fraction, bool enabled)
		{
			if (enabled && staminaTrack == null)
			{
				Image image = SettingsRowTemplate("gfx_shadows")?.divider;
				if (image == null || interactionPromptText == null)
				{
					return;
				}
				staminaTrack = UnityEngine.Object.Instantiate(image, interactionPromptText.transform.parent, worldPositionStays: false);
				staminaTrack.name = "Sprint stamina";
				RectTransform rectTransform = staminaTrack.rectTransform;
				Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0.5f, 0f));
				rectTransform.anchorMin = anchorMin;
				rectTransform.pivot = new Vector2(0.5f, 0.5f);
				rectTransform.anchoredPosition = new Vector2(0f, 28f);
				rectTransform.sizeDelta = new Vector2(180f, 4f);
				rectTransform.localScale = Vector3.one;
				staminaTrack.raycastTarget = false;
				staminaFill = UnityEngine.Object.Instantiate(image, rectTransform, worldPositionStays: false);
				staminaFill.name = "Stamina fill";
				staminaFill.raycastTarget = false;
				staminaFill.rectTransform.anchorMin = Vector2.zero;
				staminaFill.rectTransform.anchorMax = Vector2.one;
				RectTransform rectTransform2 = staminaFill.rectTransform;
				anchorMin = (staminaFill.rectTransform.offsetMax = Vector2.zero);
				rectTransform2.offsetMin = anchorMin;
				staminaFill.rectTransform.localScale = Vector3.one;
				staminaFill.gameObject.SetActive(value: true);
			}
			if (!(staminaTrack == null))
			{
				staminaTrack.rectTransform.anchoredPosition = new Vector2(0f, 28f + BottomCentreLift);
				staminaOpacity = (enabled ? Mathf.MoveTowards(staminaOpacity, (fraction < 0.999f) ? 1f : 0f, Time.unscaledDeltaTime * 3f) : 0f);
				staminaTrack.gameObject.SetActive(staminaOpacity > 0f);
				staminaTrack.color = new Color(1f, 1f, 1f, staminaOpacity * 0.25f);
				staminaFill.color = new Color(1f, 1f, 1f, staminaOpacity);
				staminaFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
			}
		}

		internal void NoteStreamerViewer(StreamerEffect effect, string viewer, string gift)
		{
			streamerViewerNextEffect = effect;
			streamerViewerNext = (string.IsNullOrEmpty(viewer) ? null : (string.IsNullOrEmpty(gift) ? GameLocalization.Format("Sent by {0}", viewer) : GameLocalization.Format("Sent by {0} ({1})", viewer, gift)));
			streamerViewerNextUntil = ((streamerViewerNext == null) ? (-1f) : (Time.unscaledTime + 2f));
		}

		internal static string StreamerAlertText(StreamerEffect effect, long amount)
		{
			if (effect == StreamerEffect.ResetHaystack && amount < 0)
			{
				return GameLocalization.Format("Chat will reset the haystack in {0} seconds!", (int)Math.Min(-amount, 2147483647L));
			}
			if (effect == StreamerEffect.SaveHaystack && amount > 0)
			{
				return GameLocalization.Format("Chat is saving the haystack! {0} more to stop the reset!", (int)Math.Min(amount, 2147483647L));
			}
			string source = StreamerEffects.Announcement(effect);
			int num = (int)Math.Clamp(amount, 0L, 2147483647L);
			if (effect == StreamerEffect.NoUpgrades && num > 0 && !StreamerEffects.IsMinuteLock(num))
			{
				return GameLocalization.Format("Chat locked upgrades for {0} seconds!", num);
			}
			if (StreamerEffects.AnnouncesAmount(effect))
			{
				if (!StreamerEffects.IsMoney(effect))
				{
					return EconomyDisplay.HayText(source, num);
				}
				return EconomyDisplay.MoneyText(source, num);
			}
			return GameLocalization.Text(source);
		}

		internal void StartStreamerResetCountdown(int seconds)
		{
			streamerResetEndsAt = Time.unscaledTime + (float)Mathf.Max(1, seconds);
			streamerResetShownSecond = -1;
			streamerResetSaves = (streamerResetSavesNeeded = 0);
			UpdateStreamerResetCountdown();
		}

		internal void SetStreamerResetSaves(int saves, int needed)
		{
			streamerResetSaves = Mathf.Max(0, saves);
			streamerResetSavesNeeded = Mathf.Max(0, needed);
			streamerResetShownSecond = -1;
			UpdateStreamerResetCountdown();
		}

		internal void EndStreamerResetCountdown()
		{
			if (!(streamerResetEndsAt < 0f))
			{
				streamerResetEndsAt = -1f;
				streamerResetShownSecond = -1;
				streamerResetSaves = (streamerResetSavesNeeded = 0);
				SetPinnedGameplayNotice("streamer_reset", null, null);
			}
		}

		private void UpdateStreamerResetCountdown()
		{
			if (streamerResetEndsAt < 0f)
			{
				return;
			}
			float num = streamerResetEndsAt - Time.unscaledTime;
			if (num < -5f || HaystackDirector.ActiveLocalDirector == null)
			{
				EndStreamerResetCountdown();
				return;
			}
			int num2 = Mathf.Max(0, Mathf.CeilToInt(num));
			if (num2 != streamerResetShownSecond)
			{
				streamerResetShownSecond = num2;
				SetPinnedGameplayNotice("streamer_reset", (streamerResetSavesNeeded > 1) ? GameLocalization.Format("Haystack reset in {0}s. Saves: {1}/{2}", num2, streamerResetSaves, streamerResetSavesNeeded) : GameLocalization.Format("Haystack reset in {0}s", num2), HaystackDirector.StreamerNoticeIcon(StreamerEffect.ResetHaystack));
			}
		}

		internal static Color StreamerAlertColor(StreamerEffect effect)
		{
			switch (effect)
			{
			case StreamerEffect.RemoveHay:
			case StreamerEffect.SupplyCrate:
			case StreamerEffect.AddMoney:
			case StreamerEffect.SpeedBoost:
			case StreamerEffect.SaveHaystack:
			case StreamerEffect.LuckyHay:
			case StreamerEffect.FirstAid:
				return StreamerAlertGood;
			case StreamerEffect.AddHay:
			case StreamerEffect.NeedleRain:
			case StreamerEffect.PillTrip:
			case StreamerEffect.MoonJump:
				return StreamerAlertMixed;
			default:
				return StreamerAlertBad;
			}
		}

		public bool PlayStreamerAlert(StreamerEffect effect, int amount, float seconds = 3.2f)
		{
			if (gameplayScreen == null || !gameplayHudVisible || activeScreenName != "gameplay")
			{
				return false;
			}
			bool flag = effect == StreamerEffect.ResetHaystack && amount < 0;
			bool flag2 = effect == StreamerEffect.SaveHaystack && amount <= 0;
			bool flag3 = !flag && !flag2 && streamerAlertStartedAt >= 0f && streamerAlertEffect == effect && streamerAlertAmount >= 0 && Time.unscaledTime - streamerAlertStartedAt < streamerAlertDuration;
			streamerAlertDuration = ((float.IsNaN(seconds) || float.IsInfinity(seconds)) ? 3.2f : Mathf.Clamp(seconds, 1f, 10f));
			streamerAlertCount = ((!flag3) ? 1 : (streamerAlertCount + 1));
			streamerAlertAmount = (flag ? amount : ((flag3 && StreamerEffects.SumsAmount(effect)) ? (streamerAlertAmount + Math.Max(0, amount)) : Math.Max(0, amount)));
			streamerAlertEffect = effect;
			if (streamerViewerNext != null && streamerViewerNextEffect == effect && Time.unscaledTime <= streamerViewerNextUntil)
			{
				streamerAlertViewer = streamerViewerNext;
			}
			else if (!flag3)
			{
				streamerAlertViewer = null;
			}
			streamerViewerNext = null;
			streamerViewerNextUntil = -1f;
			TMP_Text tMP_Text = EnsureStreamerAlert();
			string text = StreamerAlertText(effect, streamerAlertAmount);
			if (streamerAlertCount > 1)
			{
				text = text + "  x" + streamerAlertCount;
			}
			tMP_Text.text = ((streamerAlertViewer != null) ? (text + "\n" + streamerAlertViewer) : text);
			tMP_Text.color = StreamerAlertColor(effect);
			GameUiTypography.Apply(tMP_Text);
			tMP_Text.gameObject.SetActive(value: true);
			tMP_Text.rectTransform.SetAsLastSibling();
			streamerAlertStartedAt = Time.unscaledTime;
			UpdateStreamerAlert();
			return true;
		}

		private TMP_Text EnsureStreamerAlert()
		{
			if (streamerAlert != null)
			{
				return streamerAlert;
			}
			GameObject obj = new GameObject("Streamer alert", typeof(RectTransform))
			{
				layer = gameplayScreen.gameObject.layer
			};
			RectTransform obj2 = (RectTransform)obj.transform;
			obj2.SetParent(gameplayScreen.transform, worldPositionStays: false);
			Vector2 anchorMin = (obj2.anchorMax = new Vector2(0.5f, 0.73f));
			obj2.anchorMin = anchorMin;
			obj2.pivot = new Vector2(0.5f, 0.5f);
			obj2.sizeDelta = new Vector2(1320f, 170f);
			TextMeshProUGUI textMeshProUGUI = obj.AddComponent<TextMeshProUGUI>();
			textMeshProUGUI.font = ((timerText != null) ? timerText.font : GameUiTypography.MainFont);
			textMeshProUGUI.fontSize = 64f;
			textMeshProUGUI.enableAutoSizing = true;
			textMeshProUGUI.fontSizeMin = 36f;
			textMeshProUGUI.fontSizeMax = 64f;
			textMeshProUGUI.alignment = TextAlignmentOptions.Center;
			textMeshProUGUI.textWrappingMode = TextWrappingModes.Normal;
			textMeshProUGUI.raycastTarget = false;
			textMeshProUGUI.richText = false;
			GameLocalization.KeepOriginal(textMeshProUGUI);
			HudOutline.Text(textMeshProUGUI);
			obj.SetActive(value: false);
			return streamerAlert = textMeshProUGUI;
		}

		private void UpdateStreamerAlert()
		{
			if (!(streamerAlertStartedAt < 0f) && !(streamerAlert == null))
			{
				float num = Time.unscaledTime - streamerAlertStartedAt;
				float num2 = num / Mathf.Max(0.5f, streamerAlertDuration);
				if (num2 >= 1f || !gameplayHudVisible || activeScreenName != "gameplay")
				{
					streamerAlertStartedAt = -1f;
					streamerAlertCount = 0;
					streamerAlert.gameObject.SetActive(value: false);
					return;
				}
				bool reducedMotion = GameplayPresentationSettings.ReducedMotion;
				float num3 = (reducedMotion ? 1f : ((num < 0.14f) ? Mathf.Lerp(1.9f, 0.92f, num / 0.14f) : Mathf.Lerp(0.92f, 1f, Mathf.SmoothStep(0f, 1f, (num - 0.14f) / 0.18f))));
				float num4 = (reducedMotion ? 0f : (Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 1f, num2)) * 44f));
				float alpha = Mathf.Min(Mathf.Clamp01(num / 0.08f), 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1f, num2)));
				streamerAlert.rectTransform.anchoredPosition = Vector2.up * num4;
				streamerAlert.rectTransform.localScale = Vector3.one * num3;
				streamerAlert.alpha = alpha;
			}
		}

		internal static string StreamerKeyRowId(int key)
		{
			return "streamer_key_" + key;
		}

		private void EnsureStreamerModeSettings()
		{
			if (Application.isPlaying)
			{
				EnsureGeneralToggleSetting("game_streamer_mode", "Streamer mode setting", 0);
				EnsureStreamerKeyRows();
				EnsureStreamerSettingsPage();
			}
		}

		private void EnsureStreamerKeyRows()
		{
			if (SettingsRowTemplate("streamer_keys_heading") != null)
			{
				return;
			}
			SettingsRow settingsRow = SettingsRowTemplate("binding_" + GameBindingAction.Interact);
			if (settingsRow?.root == null)
			{
				return;
			}
			Transform parent = settingsRow.root.transform.parent;
			SettingsRow settingsRow2 = SettingsRowTemplate("steam_input_config");
			int num = ((settingsRow2?.root != null && settingsRow2.root.transform.parent == parent) ? settingsRow2.root.transform.GetSiblingIndex() : parent.childCount);
			List<SettingsRow> list = new List<SettingsRow>(settingsRows);
			List<NamedButton> list2 = new List<NamedButton>(buttons);
			for (int i = -1; i < 25; i++)
			{
				SettingsRow settingsRow3 = CloneSettingsRow(settingsRow.id, parent);
				if (settingsRow3 == null)
				{
					break;
				}
				bool flag = i < 0;
				settingsRow3.id = (flag ? "streamer_keys_heading" : StreamerKeyRowId(i));
				settingsRow3.root.name = (flag ? "Streamer keys heading" : ("Streamer key " + i));
				settingsRow3.root.transform.SetSiblingIndex(num++);
				if (flag && settingsRow3.control != null)
				{
					if (settingsRow3.control.targetGraphic != null && settingsRow3.control.targetGraphic.gameObject != settingsRow3.root)
					{
						settingsRow3.control.targetGraphic.gameObject.SetActive(value: false);
					}
					settingsRow3.control.interactable = false;
					settingsRow3.control.navigation = new Navigation
					{
						mode = Navigation.Mode.None
					};
				}
				list.Add(settingsRow3);
				if (!flag)
				{
					list2.Add(new NamedButton
					{
						id = settingsRow3.id,
						button = settingsRow3.control,
						label = settingsRow3.value
					});
				}
				GameUiTypography.Apply(settingsRow3.root.transform);
			}
			settingsRows = list.ToArray();
			buttons = list2.ToArray();
		}

		internal static string StreamerExtraRowId(int index)
		{
			return "streamer_extra_" + index;
		}

		internal static string StreamerExtraAmountRowId(int index)
		{
			return "streamer_extra_" + index + "_amount";
		}

		internal static string StreamerExtraKeyRowId(int index)
		{
			return "streamer_extra_" + index + "_key";
		}

		private void EnsureStreamerSettingsPage()
		{
			if (!Application.isPlaying)
			{
				return;
			}
			EnsureStreamerPauseButton();
			if (SettingsRowTemplate(StreamerSettingRows[0].id) != null)
			{
				return;
			}
			SettingsRow settingsRow = SettingsRowTemplate("streamer_keys_heading");
			SettingsRow settingsRow2 = SettingsRowTemplate("gfx_render_scale");
			SettingsRow settingsRow3 = SettingsRowTemplate("gfx_shadows");
			if (settingsRow?.root == null || settingsRow2?.root == null || settingsRow3?.root == null)
			{
				return;
			}
			Transform parent = settingsRow.root.transform.parent;
			int siblingIndex = settingsRow.root.transform.GetSiblingIndex();
			List<SettingsRow> list = new List<SettingsRow>(settingsRows);
			List<NamedButton> list2 = new List<NamedButton>(buttons);
			(string, bool)[] streamerSettingRows = StreamerSettingRows;
			for (int i = 0; i < streamerSettingRows.Length; i++)
			{
				(string, bool) tuple = streamerSettingRows[i];
				string item = tuple.Item1;
				bool item2 = tuple.Item2;
				SettingsRow settingsRow4 = ((item == "streamer_countdowns") ? CloneSettingsRow(settingsRow3.id, parent) : CloneSettingsRow(item2 ? "streamer_keys_heading" : settingsRow2.id, parent));
				if (settingsRow4 == null)
				{
					break;
				}
				settingsRow4.id = item;
				settingsRow4.root.name = (item2 ? "Streamer settings heading " : "Streamer setting ") + item;
				settingsRow4.root.transform.SetSiblingIndex(siblingIndex++);
				settingsRow4.root.SetActive(value: false);
				list.Add(settingsRow4);
				if (!item2)
				{
					list2.Add(new NamedButton
					{
						id = settingsRow4.id,
						button = settingsRow4.control,
						label = settingsRow4.value
					});
				}
				GameUiTypography.Apply(settingsRow4.root.transform);
			}
			AddStreamerExtraRows(parent, siblingIndex, list, list2, settingsRow, settingsRow2);
			AddStreamerWebhookRows(list, list2, settingsRow, settingsRow2, settingsRow3);
			settingsRows = list.ToArray();
			buttons = list2.ToArray();
		}

		private void AddStreamerExtraRows(Transform parent, int sibling, List<SettingsRow> rows, List<NamedButton> named, SettingsRow heading, SettingsRow slider)
		{
			SettingsRow settingsRow = SettingsRowTemplate("gfx_quality");
			SettingsRow settingsRow2 = SettingsRowTemplate(StreamerKeyRowId(0));
			if (settingsRow?.root == null || settingsRow2?.root == null || Add(heading, "streamer_heading_extra", "Streamer settings heading extra events") == null)
			{
				return;
			}
			for (int i = 0; i < 10; i++)
			{
				SettingsRow settingsRow3 = Add(settingsRow, StreamerExtraRowId(i), "Streamer extra event " + i);
				SettingsRow settingsRow4 = Add(slider, StreamerExtraAmountRowId(i), "Streamer extra event amount " + i);
				SettingsRow settingsRow5 = Add(settingsRow2, StreamerExtraKeyRowId(i), "Streamer extra event key " + i);
				if (settingsRow3 == null || settingsRow4 == null || settingsRow5 == null)
				{
					break;
				}
				named.Add(new NamedButton
				{
					id = settingsRow3.id,
					button = settingsRow3.control,
					label = settingsRow3.value
				});
				named.Add(new NamedButton
				{
					id = settingsRow3.id + "_prev",
					button = settingsRow3.previous
				});
				named.Add(new NamedButton
				{
					id = settingsRow3.id + "_next",
					button = settingsRow3.next
				});
				named.Add(new NamedButton
				{
					id = settingsRow4.id,
					button = settingsRow4.control,
					label = settingsRow4.value
				});
				named.Add(new NamedButton
				{
					id = settingsRow5.id,
					button = settingsRow5.control,
					label = settingsRow5.value
				});
			}
			SettingsRow Add(SettingsRow template, string id, string name)
			{
				SettingsRow settingsRow6 = CloneSettingsRow(template.id, parent);
				if (settingsRow6 == null)
				{
					return null;
				}
				settingsRow6.id = id;
				settingsRow6.root.name = name;
				settingsRow6.root.transform.SetSiblingIndex(sibling++);
				settingsRow6.root.SetActive(value: false);
				rows.Add(settingsRow6);
				GameUiTypography.Apply(settingsRow6.root.transform);
				return settingsRow6;
			}
		}

		private void EnsureStreamerPauseButton()
		{
			if (!(SettingsButtonTemplate("pause_streamer") != null))
			{
				Button button = SettingsButtonTemplate("pause_settings");
				if (!(button == null))
				{
					Button button2 = UnityEngine.Object.Instantiate(button, button.transform.parent, worldPositionStays: false);
					ClearClonedControlEvents(button2.gameObject);
					button2.name = "pause_streamer";
					button2.transform.SetSiblingIndex(button.transform.GetSiblingIndex() + 1);
					button2.gameObject.SetActive(value: false);
					buttons = new List<NamedButton>(buttons)
					{
						new NamedButton
						{
							id = "pause_streamer",
							button = button2,
							label = button2.GetComponentInChildren<TMP_Text>(includeInactive: true)
						}
					}.ToArray();
				}
			}
		}

		public void SetStreamerWatermark(bool visible)
		{
			ShowStreamerWatermark(visible);
			KeepPromptsAboveStreamerWatermark();
		}

		private void ShowStreamerWatermark(bool visible)
		{
			visible = false; // Wheat branding removed from current UI.
			if (!visible)
			{
				if (streamerWatermark != null && streamerWatermark.gameObject.activeSelf)
				{
					streamerWatermark.gameObject.SetActive(value: false);
				}
			}
			else
			{
				if (gameplayScreen == null)
				{
					return;
				}
				if (streamerWatermark == null)
				{
					Sprite sprite = global::RecoveryArt.LoadSprite("NeedleInAHaystack/UI/StreamerWatermark");
					if (sprite == null)
					{
						return;
					}
					GameObject gameObject = new GameObject("Streamer watermark", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
					gameObject.layer = gameplayScreen.gameObject.layer;
					RectTransform obj = (RectTransform)gameObject.transform;
					obj.SetParent(gameplayScreen.transform, worldPositionStays: false);
					Vector2 anchorMin = (obj.anchorMax = new Vector2(0.5f, 0f));
					obj.anchorMin = anchorMin;
					obj.pivot = new Vector2(0.5f, 0f);
					obj.anchoredPosition = new Vector2(0f, 26f);
					obj.sizeDelta = new Vector2(240f, 240f * sprite.rect.height / sprite.rect.width);
					streamerWatermark = gameObject.GetComponent<Image>();
					streamerWatermark.sprite = sprite;
					streamerWatermark.preserveAspect = true;
					streamerWatermark.raycastTarget = false;
					streamerWatermark.color = new Color(1f, 1f, 1f, 0.7f);
					obj.SetAsFirstSibling();
				}
				if (!streamerWatermark.gameObject.activeSelf)
				{
					streamerWatermark.gameObject.SetActive(value: true);
				}
			}
		}

		private void KeepPromptsAboveStreamerWatermark()
		{
			Vector2 value = KeepAboveStreamerWatermark((interactionPromptText != null) ? interactionPromptText.rectTransform : null, null);
			if (vacuumCapacityLabel != null)
			{
				KeepAboveStreamerWatermark(vacuumCapacityLabel.rectTransform, value);
			}
		}

		private Vector2 KeepAboveStreamerWatermark(RectTransform rect, Vector2? authored)
		{
			if (rect == null)
			{
				return Vector2.zero;
			}
			if (!watermarkLifted.TryGetValue(rect, out (Vector2, float) value))
			{
				value = (watermarkLifted[rect] = (authored ?? rect.anchoredPosition, 0f));
			}
			float num = Mathf.Max(0.0001f, rect.lossyScale.y);
			float num2 = 0f;
			if (streamerWatermark != null && streamerWatermark.gameObject.activeInHierarchy)
			{
				streamerWatermark.rectTransform.GetWorldCorners(watermarkCorners);
				float num3 = watermarkCorners[1].y + 12f * streamerWatermark.rectTransform.lossyScale.y;
				rect.GetWorldCorners(watermarkCorners);
				float num4 = watermarkCorners[0].y - value.Item2 * num;
				num2 = Mathf.Max(0f, (num3 - num4) / num);
			}
			if (Mathf.Abs(num2 - value.Item2) > 0.5f)
			{
				rect.anchoredPosition = value.Item1 + Vector2.up * num2;
				watermarkLifted[rect] = (value.Item1, num2);
			}
			return value.Item1;
		}

		internal static string StreamerWebhookHelpRowId(int line)
		{
			return "streamer_tikfinity_help_" + line;
		}

		internal static string StreamerWebhookLinkRowId(int key)
		{
			return "streamer_tikfinity_link_" + key;
		}

		internal static string StreamerWebhookTestId(int key)
		{
			return StreamerWebhookLinkRowId(key) + "_test";
		}

		internal static IEnumerable<int> StreamerWebhookKeys()
		{
			for (int key = 0; key < 24; key++)
			{
				yield return key;
			}
			for (int key = 25; key < 35; key++)
			{
				yield return key;
			}
		}

		private void AddStreamerWebhookRows(List<SettingsRow> rows, List<NamedButton> named, SettingsRow heading, SettingsRow slider, SettingsRow toggle)
		{
			SettingsRow settingsRow = SettingsRowTemplate("binding_reset");
			SettingsRow settingsRow2 = rows.Find((SettingsRow row) => row != null && row.id == StreamerSettingRows[0].id);
			if (settingsRow?.root == null || settingsRow2?.root == null)
			{
				return;
			}
			Transform parent = settingsRow2.root.transform.parent;
			int sibling = settingsRow2.root.transform.GetSiblingIndex();
			List<SettingsRow> added = new List<SettingsRow>();
			if (Add(heading, "streamer_heading_tikfinity", "Streamer settings heading TikFinity", flag: false) == null)
			{
				return;
			}
			for (int num = 0; num < 3; num++)
			{
				SettingsRow settingsRow3 = Add(heading, StreamerWebhookHelpRowId(num), "Streamer TikFinity how-to " + num, flag: false);
				if (!(settingsRow3?.label == null))
				{
					RectTransform rectTransform = settingsRow3.label.rectTransform;
					rectTransform.offsetMax = new Vector2((rectTransform.offsetMin.x > 0f) ? (0f - rectTransform.offsetMin.x) : 0f, rectTransform.offsetMax.y);
					settingsRow3.label.textWrappingMode = TextWrappingModes.Normal;
					settingsRow3.label.enableAutoSizing = true;
					settingsRow3.label.fontSizeMax = settingsRow3.label.fontSize;
					settingsRow3.label.fontSizeMin = 16f;
				}
			}
			Add(toggle, "streamer_tikfinity", "Streamer setting TikFinity", flag: true);
			SettingsRow settingsRow4 = Add(settingsRow, "streamer_tikfinity_status", "Streamer setting TikFinity status", flag: true);
			if (settingsRow4?.value != null)
			{
				settingsRow4.value.enableAutoSizing = true;
				settingsRow4.value.fontSizeMax = settingsRow4.value.fontSize;
				settingsRow4.value.fontSizeMin = 14f;
			}
			SettingsRow settingsRow5 = Add(slider, "streamer_tikfinity_port", "Streamer setting TikFinity port", flag: true);
			if (settingsRow5 != null)
			{
				if (settingsRow5.slider != null)
				{
					settingsRow5.slider.gameObject.SetActive(value: false);
				}
				if (settingsRow5.input != null)
				{
					settingsRow5.input.contentType = TMP_InputField.ContentType.IntegerNumber;
					settingsRow5.input.characterLimit = 5;
				}
			}
			Add(toggle, "streamer_tikfinity_names", "Streamer setting TikFinity viewer names", flag: true);
			Add(settingsRow, "streamer_tikfinity_new_links", "Streamer setting TikFinity new links", flag: true);
			foreach (int item in StreamerWebhookKeys())
			{
				SettingsRow settingsRow6 = Add(settingsRow, StreamerWebhookLinkRowId(item), "Streamer TikFinity link " + item, flag: true);
				if (settingsRow6 == null)
				{
					break;
				}
				Button button = AddStreamerWebhookTestPill(settingsRow6);
				if (button != null)
				{
					named.Add(new NamedButton
					{
						id = StreamerWebhookTestId(item),
						button = button,
						label = button.GetComponentInChildren<TMP_Text>(includeInactive: true)
					});
				}
			}
			int num2 = rows.IndexOf(settingsRow2);
			rows.InsertRange((num2 < 0) ? rows.Count : num2, added);
			SettingsRow Add(SettingsRow template, string id, string objectName, bool flag)
			{
				SettingsRow settingsRow7 = CloneSettingsRow(template.id, parent);
				if (settingsRow7 == null)
				{
					return null;
				}
				settingsRow7.id = id;
				settingsRow7.root.name = objectName;
				settingsRow7.root.transform.SetSiblingIndex(sibling++);
				settingsRow7.root.SetActive(value: false);
				added.Add(settingsRow7);
				if (flag)
				{
					named.Add(new NamedButton
					{
						id = settingsRow7.id,
						button = settingsRow7.control,
						label = settingsRow7.value
					});
				}
				GameUiTypography.Apply(settingsRow7.root.transform);
				return settingsRow7;
			}
		}

		internal void SkinStreamerWebhookTestPills()
		{
			if (streamerWebhookPillsSkinned || !SettingsBorderArtReady)
			{
				return;
			}
			streamerWebhookPillsSkinned = true;
			foreach (int item in StreamerWebhookKeys())
			{
				Button button = SettingsButtonTemplate(StreamerWebhookTestId(item));
				if ((object)button != null)
				{
					SkinSettingsControl(button, "WideFieldBorder");
				}
			}
		}

		internal void SetStreamerWebhookHelp(int line, string text, bool visible)
		{
			if (TryGetSettingsRow(StreamerWebhookHelpRowId(line), out var row) && !(row.root == null))
			{
				if (row.root.activeSelf != visible)
				{
					row.root.SetActive(visible);
					RefreshRowDividers();
				}
				if (visible && row.label != null && !string.Equals(row.label.text, text, StringComparison.Ordinal))
				{
					row.label.text = text;
				}
			}
		}

		private static Button AddStreamerWebhookTestPill(SettingsRow row)
		{
			Graphic graphic = ((row.control != null) ? row.control.targetGraphic : null);
			if (graphic == null || graphic.gameObject == row.root)
			{
				return null;
			}
			RectTransform rectTransform = graphic.rectTransform;
			float num = (rectTransform.sizeDelta.x - 12f) * 0.5f;
			rectTransform.sizeDelta = new Vector2(num, rectTransform.sizeDelta.y);
			GameObject gameObject = UnityEngine.Object.Instantiate(graphic.gameObject, rectTransform.parent, worldPositionStays: false);
			gameObject.name = "Test Pill";
			ClearClonedControlEvents(gameObject);
			RectTransform obj = (RectTransform)gameObject.transform;
			obj.anchoredPosition = rectTransform.anchoredPosition - new Vector2(num + 12f, 0f);
			obj.SetSiblingIndex(rectTransform.GetSiblingIndex());
			Graphic component = gameObject.GetComponent<Graphic>();
			component.raycastTarget = true;
			Button button = gameObject.GetComponent<Button>();
			if (button == null)
			{
				button = gameObject.AddComponent<Button>();
			}
			button.transition = row.control.transition;
			button.colors = row.control.colors;
			button.targetGraphic = component;
			return button;
		}

		internal bool ShowStudioTitleCard()
		{
			if (loadingScreen == null)
			{
				return false;
			}
			if (studioTitleCard == null)
			{
				Sprite sprite = global::RecoveryArt.LoadSprite("UI/Branding/NoGlyphLogo");
				if (sprite == null)
				{
					return false;
				}
				GameObject gameObject = new GameObject("Studio Title Card", typeof(RectTransform), typeof(Image));
				studioTitleCard = gameObject.GetComponent<Image>();
				RectTransform rectTransform = studioTitleCard.rectTransform;
				rectTransform.SetParent(loadingScreen.transform, worldPositionStays: false);
				rectTransform.anchorMin = Vector2.zero;
				rectTransform.anchorMax = Vector2.one;
				Vector2 offsetMin = (rectTransform.offsetMax = Vector2.zero);
				rectTransform.offsetMin = offsetMin;
				rectTransform.localScale = Vector3.one;
				studioTitleCard.sprite = sprite;
				studioTitleCard.type = Image.Type.Simple;
				studioTitleCard.preserveAspect = true;
				studioTitleCard.raycastTarget = false;
			}
			SetStudioTitleCardAlpha(0f);
			studioTitleCard.gameObject.SetActive(value: true);
			studioTitleCard.rectTransform.SetAsLastSibling();
			return true;
		}

		internal void SetStudioTitleCardAlpha(float alpha)
		{
			if (!(studioTitleCard == null))
			{
				Color white = Color.white;
				white.a = Mathf.Clamp01(alpha);
				if (studioTitleCard.color != white)
				{
					studioTitleCard.color = white;
				}
			}
		}

		internal void HideStudioTitleCard()
		{
			if (studioTitleCard != null)
			{
				studioTitleCard.gameObject.SetActive(value: false);
			}
		}

		internal static float StudioTitleCardAlpha(float elapsed)
		{
			if (elapsed <= 0f)
			{
				return 0f;
			}
			if (elapsed < 0.6f)
			{
				return Mathf.SmoothStep(0f, 1f, elapsed / 0.6f);
			}
			float num = 2.4f;
			if (elapsed < num)
			{
				return 1f;
			}
			return Mathf.SmoothStep(1f, 0f, Mathf.Clamp01((elapsed - num) / 0.6f));
		}

		public void ShowTipLine(string text, Sprite icon = null)
		{
			if (!string.IsNullOrEmpty(text) && !RoyaleSession.IsActive && (!(tipBox == null) || BuildTipBox()))
			{
				tipLine.text = text;
				float num = ((icon != null) ? 40f : 0f);
				float num2 = Mathf.Min(1000f, tipLine.GetPreferredValues(text, float.PositiveInfinity, float.PositiveInfinity).x + 4f);
				float y = tipLine.GetPreferredValues(text, num2, float.PositiveInfinity).y;
				tipLine.rectTransform.sizeDelta = new Vector2(num2, y);
				tipLine.rectTransform.anchoredPosition = new Vector2(num * 0.5f, 0f);
				tipBox.sizeDelta = new Vector2(num2 + num + 60f, Mathf.Max(y, (icon != null) ? 30f : 0f) + 24f);
				if (tipIcon != null)
				{
					tipIcon.gameObject.SetActive(icon != null);
					tipIcon.sprite = icon;
					tipIcon.rectTransform.anchoredPosition = new Vector2((0f - (num2 + num)) * 0.5f + 15f, 0f);
				}
				tipBox.SetAsLastSibling();
				if (tipLineRoutine != null)
				{
					StopCoroutine(tipLineRoutine);
				}
				tipLineRoutine = StartCoroutine(PlayTipLine());
			}
		}

		private bool BuildTipBox()
		{
			if (interactionPromptText == null)
			{
				return false;
			}
			GameObject gameObject = new GameObject("Gameplay tip", typeof(RectTransform), typeof(CanvasGroup));
			tipBox = (RectTransform)gameObject.transform;
			tipBox.SetParent(interactionPromptText.transform.parent, worldPositionStays: false);
			RectTransform rectTransform = tipBox;
			RectTransform rectTransform2 = tipBox;
			Vector2 vector = (tipBox.pivot = new Vector2(0.5f, 1f));
			Vector2 anchorMin = (rectTransform2.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			tipBox.anchoredPosition = new Vector2(0f, -18f);
			tipBox.localScale = Vector3.one;
			tipGroup = gameObject.GetComponent<CanvasGroup>();
			tipGroup.blocksRaycasts = false;
			tipGroup.interactable = false;
			tipGroup.alpha = 0f;
			Sprite sprite = LoadSettingsArt("WideFieldBorder");
			Sprite sprite2 = LoadSettingsArt("WideFieldBorderFill");
			float pixelsPerUnit = ((sprite != null) ? SettingsArtPixelsPerUnit(sprite) : 1f);
			AddTipImage("Tip box fill", sprite2, TipBoxFill, pixelsPerUnit);
			if (sprite != null)
			{
				AddTipImage("Tip box border", sprite, Color.white, pixelsPerUnit);
			}
			tipLine = UnityEngine.Object.Instantiate(interactionPromptText, tipBox, worldPositionStays: false);
			tipLine.name = "Tip text";
			tipLine.raycastTarget = false;
			tipLine.alignment = TextAlignmentOptions.Center;
			tipLine.enableAutoSizing = false;
			tipLine.fontSize = 21f;
			tipLine.textWrappingMode = TextWrappingModes.Normal;
			tipLine.alpha = 1f;
			GameLocalization.KeepOriginal(tipLine);
			RectTransform rectTransform3 = tipLine.rectTransform;
			vector = (rectTransform3.pivot = new Vector2(0.5f, 0.5f));
			anchorMin = (rectTransform3.anchorMax = vector);
			rectTransform3.anchorMin = anchorMin;
			rectTransform3.anchoredPosition = Vector2.zero;
			rectTransform3.localScale = Vector3.one;
			tipLine.gameObject.SetActive(value: true);
			GameObject gameObject2 = new GameObject("Tip icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			tipIcon = gameObject2.GetComponent<Image>();
			RectTransform rectTransform4 = tipIcon.rectTransform;
			rectTransform4.SetParent(tipBox, worldPositionStays: false);
			vector = (rectTransform4.pivot = new Vector2(0.5f, 0.5f));
			anchorMin = (rectTransform4.anchorMax = vector);
			rectTransform4.anchorMin = anchorMin;
			rectTransform4.sizeDelta = new Vector2(30f, 30f);
			rectTransform4.localScale = Vector3.one;
			tipIcon.preserveAspect = true;
			tipIcon.raycastTarget = false;
			HudOutline.Icon(tipIcon);
			gameObject2.SetActive(value: false);
			gameObject.SetActive(value: false);
			return true;
		}

		private void AddTipImage(string name, Sprite sprite, Color color, float pixelsPerUnit)
		{
			GameObject obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			RectTransform obj2 = (RectTransform)obj.transform;
			obj2.SetParent(tipBox, worldPositionStays: false);
			obj2.anchorMin = Vector2.zero;
			obj2.anchorMax = Vector2.one;
			Vector2 offsetMin = (obj2.offsetMax = Vector2.zero);
			obj2.offsetMin = offsetMin;
			obj2.localScale = Vector3.one;
			Image component = obj.GetComponent<Image>();
			component.sprite = sprite;
			component.color = color;
			component.raycastTarget = false;
			if (sprite != null)
			{
				component.type = Image.Type.Sliced;
				component.pixelsPerUnitMultiplier = pixelsPerUnit;
			}
		}

		private IEnumerator PlayTipLine()
		{
			tipBox.gameObject.SetActive(value: true);
			for (float t = 0f; t < 14f; t += Time.unscaledDeltaTime)
			{
				tipGroup.alpha = Mathf.Clamp01(Mathf.Min(t / 0.5f, (14f - t) / 0.5f));
				yield return null;
			}
			tipBox.gameObject.SetActive(value: false);
			tipLineRoutine = null;
		}

		public void SetVacuumCapacity(float fraction, bool visible)
		{
			if (visible && vacuumCapacityLabel == null)
			{
				Image image = SettingsRowTemplate("gfx_shadows")?.divider;
				if (interactionPromptText == null || image == null)
				{
					return;
				}
				vacuumCapacityLabel = UnityEngine.Object.Instantiate(interactionPromptText, interactionPromptText.transform.parent, worldPositionStays: false);
				vacuumCapacityLabel.name = "Vacuum capacity";
				vacuumCapacityLabel.raycastTarget = false;
				vacuumCapacityLabel.alignment = TextAlignmentOptions.Center;
				GameLocalization.KeepOriginal(vacuumCapacityLabel);
				vacuumCapacityTrack = UnityEngine.Object.Instantiate(image, vacuumCapacityLabel.transform, worldPositionStays: false);
				vacuumCapacityTrack.name = "Capacity track";
				RectTransform rectTransform = vacuumCapacityTrack.rectTransform;
				Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0.5f, 0f));
				rectTransform.anchorMin = anchorMin;
				rectTransform.pivot = new Vector2(0.5f, 0.5f);
				rectTransform.localScale = Vector3.one;
				rectTransform.sizeDelta = new Vector2(180f, 4f);
				rectTransform.anchoredPosition = new Vector2(0f, -3f);
				vacuumCapacityTrack.color = new Color(1f, 1f, 1f, 0.25f);
				vacuumCapacityTrack.raycastTarget = false;
				vacuumCapacityTrack.gameObject.SetActive(value: true);
				vacuumCapacityFill = UnityEngine.Object.Instantiate(image, rectTransform, worldPositionStays: false);
				vacuumCapacityFill.name = "Capacity fill";
				vacuumCapacityFill.color = Color.white;
				vacuumCapacityFill.raycastTarget = false;
				RectTransform rectTransform2 = vacuumCapacityFill.rectTransform;
				rectTransform2.anchorMin = Vector2.zero;
				rectTransform2.anchorMax = Vector2.one;
				anchorMin = (rectTransform2.offsetMax = Vector2.zero);
				rectTransform2.offsetMin = anchorMin;
				rectTransform2.localScale = Vector3.one;
				vacuumCapacityFill.gameObject.SetActive(value: true);
			}
			if (!(vacuumCapacityLabel == null))
			{
				if (visible && !vacuumCapacityLabel.gameObject.activeSelf)
				{
					displayedVacuumFill = fraction;
				}
				vacuumCapacityLabel.gameObject.SetActive(visible);
				if (visible)
				{
					displayedVacuumFill = Mathf.MoveTowards(displayedVacuumFill, Mathf.Clamp01(fraction), Time.unscaledDeltaTime * 2f);
					vacuumCapacityLabel.alpha = 1f;
					vacuumCapacityLabel.text = GameLocalization.Format("{0}%", Mathf.RoundToInt(fraction * 100f));
					vacuumCapacityFill.rectTransform.anchorMax = new Vector2(displayedVacuumFill, 1f);
				}
			}
		}

		public void PlayUpgradeDenied()
		{
			ResetUpgradeDenied();
			if (lookPromptRows.Length != 0 && !(lookPromptRows[0].labelText == null) && !GameplayPresentationSettings.ReducedMotion)
			{
				deniedUpgradeLabel = lookPromptRows[0].labelText.rectTransform;
				deniedUpgradeRestRotation = deniedUpgradeLabel.localRotation;
				deniedUpgradeRestScale = deniedUpgradeLabel.localScale;
				deniedUpgradeStartedAt = Time.unscaledTime;
			}
		}

		private void ResetUpgradeDenied()
		{
			if (deniedUpgradeLabel != null)
			{
				deniedUpgradeLabel.localRotation = deniedUpgradeRestRotation;
				deniedUpgradeLabel.localScale = deniedUpgradeRestScale;
			}
			deniedUpgradeLabel = null;
			deniedUpgradeStartedAt = -1f;
		}

		private void UpdateUpgradeDenied()
		{
			if (!(deniedUpgradeStartedAt < 0f))
			{
				float num = Mathf.Clamp01((Time.unscaledTime - deniedUpgradeStartedAt) / 0.28f);
				if (num >= 1f || deniedUpgradeLabel == null || !deniedUpgradeLabel.gameObject.activeInHierarchy || GameplayPresentationSettings.ReducedMotion)
				{
					ResetUpgradeDenied();
					return;
				}
				float num2 = Mathf.Sin(num * MathF.PI);
				deniedUpgradeLabel.localScale = deniedUpgradeRestScale * (1f + num2 * 0.055f);
				deniedUpgradeLabel.localRotation = deniedUpgradeRestRotation * Quaternion.Euler(0f, 0f, Mathf.Sin(num * MathF.PI * 8f) * num2 * 2.5f);
			}
		}

		internal Button SettingsButtonTemplate(string id)
		{
			if (buttons != null)
			{
				NamedButton[] array = buttons;
				foreach (NamedButton namedButton in array)
				{
					if (namedButton != null && namedButton.id == id)
					{
						return namedButton.button;
					}
				}
			}
			return null;
		}

		internal SettingsRow SettingsRowTemplate(string id)
		{
			if (settingsRows != null)
			{
				SettingsRow[] array = settingsRows;
				foreach (SettingsRow settingsRow in array)
				{
					if (settingsRow != null && settingsRow.id == id)
					{
						return settingsRow;
					}
				}
			}
			return null;
		}

		internal SettingsRow CloneSettingsRow(string id, Transform parent)
		{
			SettingsRow original = SettingsRowTemplate(id);
			if (original?.root == null)
			{
				return null;
			}
			GameObject copy = UnityEngine.Object.Instantiate(original.root, parent, worldPositionStays: false);
			ClearClonedControlEvents(copy);
			SettingsRow settingsRow = new SettingsRow
			{
				id = id,
				root = copy,
				label = Remap<TMP_Text>(original.label),
				control = Remap<Button>(original.control),
				value = Remap<TMP_Text>(original.value),
				divider = Remap<Image>(original.divider),
				slider = Remap<Slider>(original.slider),
				input = Remap<TMP_InputField>(original.input),
				previous = Remap<Button>(original.previous),
				next = Remap<Button>(original.next)
			};
			CanvasGroup[] componentsInChildren = copy.GetComponentsInChildren<CanvasGroup>(includeInactive: true);
			foreach (CanvasGroup obj in componentsInChildren)
			{
				obj.alpha = 1f;
				obj.interactable = true;
				obj.blocksRaycasts = true;
			}
			if (settingsRow.label != null)
			{
				settingsRow.label.gameObject.SetActive(value: true);
				settingsRow.label.enabled = true;
				settingsRow.label.canvasRenderer.cull = false;
				settingsRow.label.havePropertiesChanged = true;
				settingsRow.label.SetAllDirty();
				settingsRow.label.RecalculateClipping();
			}
			copy.SetActive(value: true);
			return settingsRow;
			T Remap<T>(T component) where T : Component
			{
				if (component == null)
				{
					return null;
				}
				if (component.transform == original.root.transform)
				{
					return copy.GetComponent<T>();
				}
				string text = component.name;
				Transform parent2 = component.transform.parent;
				while (parent2 != null && parent2 != original.root.transform)
				{
					text = parent2.name + "/" + text;
					parent2 = parent2.parent;
				}
				Transform obj2 = copy.transform.Find(text);
				if ((object)obj2 == null)
				{
					return null;
				}
				return obj2.GetComponent<T>();
			}
		}

		internal static void ClearClonedControlEvents(GameObject root)
		{
			Button[] componentsInChildren = root.GetComponentsInChildren<Button>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].onClick = new Button.ButtonClickedEvent();
			}
			Slider[] componentsInChildren2 = root.GetComponentsInChildren<Slider>(includeInactive: true);
			for (int i = 0; i < componentsInChildren2.Length; i++)
			{
				componentsInChildren2[i].onValueChanged = new Slider.SliderEvent();
			}
			TMP_InputField[] componentsInChildren3 = root.GetComponentsInChildren<TMP_InputField>(includeInactive: true);
			foreach (TMP_InputField obj in componentsInChildren3)
			{
				obj.onValueChanged = new TMP_InputField.OnChangeEvent();
				obj.onEndEdit = new TMP_InputField.SubmitEvent();
			}
		}

		internal static void StyleSettingsChoice(Button button, bool selected)
		{
			SetSelectedFill(button, (button != null) ? button.GetComponentInChildren<TMP_Text>(includeInactive: true) : null, selected);
		}

		private void EnsureGeneralSettings()
		{
			if (!Application.isPlaying || SettingsButtonTemplate("settings_general") != null)
			{
				return;
			}
			Button button = SettingsButtonTemplate("settings_graphics");
			SettingsRow settingsRow = SettingsRowTemplate("video_resolution");
			if (button == null || settingsRow?.root == null)
			{
				return;
			}
			Button button2 = UnityEngine.Object.Instantiate(button, button.transform.parent, worldPositionStays: false);
			button2.name = "General settings tab";
			ClearClonedControlEvents(button2.gameObject);
			List<NamedButton> list = new List<NamedButton>(buttons);
			list.Add(new NamedButton
			{
				id = "settings_general",
				button = button2,
				label = button2.GetComponentInChildren<TMP_Text>(includeInactive: true)
			});
			SettingsRow settingsRow2 = CloneSettingsRow("video_resolution", settingsRow.root.transform.parent);
			settingsRow2.id = "general_language";
			settingsRow2.root.name = "Language setting";
			settingsRow2.root.transform.SetAsFirstSibling();
			if (settingsRow2.previous != null)
			{
				settingsRow2.previous.gameObject.SetActive(value: false);
			}
			if (settingsRow2.next != null)
			{
				settingsRow2.next.gameObject.SetActive(value: false);
			}
			List<SettingsRow> list2 = new List<SettingsRow>(settingsRows) { settingsRow2 };
			settingsRows = list2.ToArray();
			list.Add(new NamedButton
			{
				id = settingsRow2.id,
				button = settingsRow2.control,
				label = settingsRow2.value
			});
			list.Add(new NamedButton
			{
				id = settingsRow2.id + "_prev",
				button = settingsRow2.previous
			});
			list.Add(new NamedButton
			{
				id = settingsRow2.id + "_next",
				button = settingsRow2.next
			});
			buttons = list.ToArray();
			string[] array = new string[5] { "settings_general", "settings_graphics", "settings_video", "settings_sound", "settings_keybinds" };
			RectTransform component = button.GetComponent<RectTransform>();
			RectTransform component2 = SettingsButtonTemplate("settings_keybinds").GetComponent<RectTransform>();
			float num = component.anchoredPosition.x - component.rect.width * component.pivot.x;
			float num2 = (component2.anchoredPosition.x + component2.rect.width * (1f - component2.pivot.x) - num - 72f) / 5f;
			for (int i = 0; i < array.Length; i++)
			{
				RectTransform component3 = SettingsButtonTemplate(array[i]).GetComponent<RectTransform>();
				component3.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, num2);
				component3.anchoredPosition = new Vector2(num + (float)i * (num2 + 18f) + num2 * component3.pivot.x, component3.anchoredPosition.y);
				TMP_Text componentInChildren = component3.GetComponentInChildren<TMP_Text>(includeInactive: true);
				if (componentInChildren != null)
				{
					componentInChildren.enableAutoSizing = true;
					componentInChildren.fontSizeMin = 16f;
				}
			}
			GameUiTypography.Apply(button2.transform);
			GameUiTypography.Apply(settingsRow2.root.transform);
		}

		private void EnsureLanguageDropdown()
		{
			if (!Application.isPlaying || languageDropdown != null)
			{
				return;
			}
			SettingsRow settingsRow = SettingsRowTemplate("general_language");
			TMP_Dropdown tMP_Dropdown = vanSortDropdown;
			if (settingsRow?.root == null || tMP_Dropdown == null)
			{
				return;
			}
			GameObject gameObject = UnityEngine.Object.Instantiate(tMP_Dropdown.gameObject, settingsRow.root.transform, worldPositionStays: false);
			gameObject.name = "Language dropdown";
			ClearClonedControlEvents(gameObject);
			TMP_Dropdown component = gameObject.GetComponent<TMP_Dropdown>();
			RectTransform template = component.template;
			TMP_Text captionText = component.captionText;
			Image captionImage = component.captionImage;
			Graphic placeholder = component.placeholder;
			TMP_Text itemText = component.itemText;
			Image itemImage = component.itemImage;
			Graphic targetGraphic = component.targetGraphic;
			Selectable.Transition transition = component.transition;
			ColorBlock colors = component.colors;
			SpriteState spriteState = component.spriteState;
			Navigation navigation = component.navigation;
			UnityEngine.Object.DestroyImmediate(component);
			languageDropdown = gameObject.AddComponent<LocalizedLanguageDropdown>();
			if (languageDropdown == null)
			{
				Debug.LogError("Could not create the language dropdown; keeping the language selector.");
				UnityEngine.Object.Destroy(gameObject);
				return;
			}
			FieldInfo field = typeof(TMP_Dropdown).GetField("m_Options", BindingFlags.Instance | BindingFlags.NonPublic);
			if (field != null && field.GetValue(languageDropdown) == null)
			{
				field.SetValue(languageDropdown, new TMP_Dropdown.OptionDataList());
			}
			if (template != null)
			{
				template.sizeDelta = new Vector2(template.sizeDelta.x, Mathf.Max(template.sizeDelta.y, 420f));
			}
			languageDropdown.template = template;
			languageDropdown.captionText = captionText;
			languageDropdown.captionImage = captionImage;
			languageDropdown.placeholder = placeholder;
			languageDropdown.itemText = itemText;
			languageDropdown.itemImage = itemImage;
			languageDropdown.targetGraphic = targetGraphic;
			languageDropdown.transition = transition;
			languageDropdown.colors = colors;
			languageDropdown.spriteState = spriteState;
			languageDropdown.navigation = navigation;
			languageDropdown.interactable = true;
			RectTransform rectTransform = (RectTransform)gameObject.transform;
			Transform transform = settingsRow.root.transform.Find("Value Pill");
			float num = 0f;
			float num2 = float.NegativeInfinity;
			float y = 56f;
			foreach (Transform item in settingsRow.root.transform)
			{
				if (!(item == gameObject.transform) && (item == transform || item.name.EndsWith("_prev") || item.name.EndsWith("_next")))
				{
					RectTransform rectTransform2 = (RectTransform)item;
					if (!(rectTransform2.anchorMin.x < 1f) && !(rectTransform2.anchorMax.x < 1f))
					{
						float num3 = rectTransform2.anchoredPosition.x + (1f - rectTransform2.pivot.x) * rectTransform2.sizeDelta.x;
						float b = num3 - rectTransform2.sizeDelta.x;
						num = Mathf.Min(num, b);
						num2 = Mathf.Max(num2, num3);
						y = rectTransform2.sizeDelta.y;
						item.gameObject.SetActive(value: false);
					}
				}
			}
			if (float.IsNegativeInfinity(num2))
			{
				num2 = -18f;
				num = -536f;
			}
			Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(1f, 0.5f));
			rectTransform.anchorMin = anchorMin;
			rectTransform.pivot = new Vector2(1f, 0.5f);
			rectTransform.anchoredPosition = new Vector2(num2, 0f);
			rectTransform.sizeDelta = new Vector2(num2 - num, y);
			rectTransform.localScale = Vector3.one;
			Button component2 = settingsRow.root.GetComponent<Button>();
			MatchSettingsChoiceStyle(languageDropdown, transform, component2);
			if (component2 != null)
			{
				LocalizedLanguageDropdown opened = languageDropdown;
				component2.onClick.AddListener(() =>
				{
					if (opened != null && !opened.IsExpanded)
					{
						opened.Show();
					}
				});
			}
			ProductionUiSfxRelay.Attach(gameObject, isSlider: false);
			GameUiTypography.Apply(gameObject.transform);
		}

		private void MatchSettingsChoiceStyle(TMP_Dropdown dropdown, Transform pill, Selectable rowButton)
		{
			if (dropdown == null || pill == null)
			{
				return;
			}
			if (rowButton != null)
			{
				dropdown.colors = rowButton.colors;
			}
			if (dropdown.targetGraphic is Image image && pill.TryGetComponent<Image>(out var component))
			{
				image.sprite = component.sprite;
				image.type = component.type;
				image.color = component.color;
				image.pixelsPerUnitMultiplier = component.pixelsPerUnitMultiplier;
			}
			CopyOutline(pill, dropdown.transform);
			CopyBorderOverlay(pill, dropdown.transform);
			TMP_Text componentInChildren = pill.GetComponentInChildren<TMP_Text>(includeInactive: true);
			if (componentInChildren != null)
			{
				TMP_Text[] array = new TMP_Text[2] { dropdown.captionText, dropdown.itemText };
				foreach (TMP_Text tMP_Text in array)
				{
					if (!(tMP_Text == null))
					{
						tMP_Text.enableAutoSizing = componentInChildren.enableAutoSizing;
						tMP_Text.fontSizeMin = componentInChildren.fontSizeMin;
						tMP_Text.fontSizeMax = componentInChildren.fontSizeMax;
						tMP_Text.fontSize = componentInChildren.fontSize;
						tMP_Text.fontStyle = componentInChildren.fontStyle;
						tMP_Text.color = componentInChildren.color;
					}
				}
			}
			if (dropdown.captionText != null)
			{
				RectTransform rectTransform = dropdown.captionText.rectTransform;
				rectTransform.anchorMin = Vector2.zero;
				rectTransform.anchorMax = Vector2.one;
				rectTransform.offsetMin = new Vector2(16f, 4f);
				rectTransform.offsetMax = new Vector2(-40f, -4f);
				dropdown.captionText.alignment = TextAlignmentOptions.Center;
			}
			if (!(dropdown.template != null) || !dropdown.template.TryGetComponent<Image>(out var component2))
			{
				return;
			}
			if (pill.TryGetComponent<Image>(out var component3))
			{
				component2.sprite = component3.sprite;
				component2.type = component3.type;
			}
			Color color = ((rowButton != null) ? rowButton.colors.normalColor : new Color(0.03f, 0.026f, 0.022f, 0.42f));
			component2.color = new Color(color.r, color.g, color.b, 0.94f);
			CopyOutline(pill, dropdown.template);
			CopyBorderOverlay(pill, dropdown.template);
			if (!(dropdown.itemText != null))
			{
				return;
			}
			Toggle componentInParent = dropdown.itemText.GetComponentInParent<Toggle>(includeInactive: true);
			if ((object)componentInParent != null)
			{
				if (componentInParent.targetGraphic != null)
				{
					componentInParent.targetGraphic.color = Color.white;
				}
				ColorBlock colors = componentInParent.colors;
				colors.normalColor = new Color(1f, 1f, 1f, 0f);
				colors.highlightedColor = Color.Lerp(TabInactive, TabActive, 0.18f);
				colors.selectedColor = colors.highlightedColor;
				colors.pressedColor = Color.Lerp(TabInactive, TabActive, 0.32f);
				colors.colorMultiplier = 1f;
				componentInParent.colors = colors;
			}
		}

		private static void CopyBorderOverlay(Transform from, Transform to)
		{
			Transform transform = from.Find("Reference Border Overlay");
			if (!(transform == null) && !(to.Find("Reference Border Overlay") != null))
			{
				GameObject obj = UnityEngine.Object.Instantiate(transform.gameObject, to, worldPositionStays: false);
				obj.name = "Reference Border Overlay";
				RectTransform obj2 = (RectTransform)obj.transform;
				obj2.anchorMin = Vector2.zero;
				obj2.anchorMax = Vector2.one;
				obj2.offsetMin = Vector2.zero;
				obj2.offsetMax = Vector2.zero;
				obj.transform.SetAsFirstSibling();
				if (obj.TryGetComponent<Graphic>(out var component))
				{
					component.raycastTarget = false;
				}
			}
		}

		private static void CopyOutline(Transform from, Transform to)
		{
			if (from.TryGetComponent<Outline>(out var component))
			{
				Outline obj = to.GetComponent<Outline>() ?? to.gameObject.AddComponent<Outline>();
				obj.effectColor = component.effectColor;
				obj.effectDistance = component.effectDistance;
				obj.useGraphicAlpha = component.useGraphicAlpha;
			}
		}

		public void SetLanguageOptions(IReadOnlyList<string> codes, string selectedCode, UnityAction<string> onPick)
		{
			EnsureLanguageDropdown();
			if (languageDropdown == null)
			{
				return;
			}
			languageDropdown.SetOptionCodes(codes);
			languageDropdown.ClearOptions();
			List<TMP_Dropdown.OptionData> list = new List<TMP_Dropdown.OptionData>(codes?.Count ?? 0);
			foreach (string item in codes ?? Array.Empty<string>())
			{
				list.Add(new TMP_Dropdown.OptionData(GameLocalization.NativeName(item)));
			}
			languageDropdown.AddOptions(list);
			GameLocalization.KeepOriginal(languageDropdown.captionText);
			int num = ((codes != null) ? new List<string>(codes).IndexOf(selectedCode) : (-1));
			languageDropdown.onValueChanged.RemoveAllListeners();
			if (num >= 0)
			{
				languageDropdown.SetValueWithoutNotify(num);
			}
			languageDropdown.ApplyCaptionFont(selectedCode);
			languageDropdown.onValueChanged.AddListener((int newIndex) =>
			{
				if (codes != null && newIndex >= 0 && newIndex < codes.Count)
				{
					string text = codes[newIndex];
					languageDropdown.ApplyCaptionFont(text);
					onPick?.Invoke(text);
				}
			});
		}

		private void EnsureNametagSetting()
		{
			if (!Application.isPlaying || SettingsRowTemplate("general_hide_nametags") != null)
			{
				return;
			}
			SettingsRow settingsRow = SettingsRowTemplate("general_language");
			if (!(settingsRow?.root == null))
			{
				SettingsRow settingsRow2 = CloneSettingsRow("gfx_shadows", settingsRow.root.transform.parent);
				if (settingsRow2 != null)
				{
					settingsRow2.id = "general_hide_nametags";
					settingsRow2.root.name = "Hide nametags setting";
					settingsRow2.root.transform.SetSiblingIndex(settingsRow.root.transform.GetSiblingIndex() + 1);
					settingsRows = new List<SettingsRow>(settingsRows) { settingsRow2 }.ToArray();
					buttons = new List<NamedButton>(buttons)
					{
						new NamedButton
						{
							id = settingsRow2.id,
							button = settingsRow2.control,
							label = settingsRow2.value
						}
					}.ToArray();
					GameUiTypography.Apply(settingsRow2.root.transform);
				}
			}
		}

		private void EnsureGameSettingsButtons()
		{
			if (Application.isPlaying && !(SettingsButtonTemplate("new_game_settings") != null))
			{
				List<NamedButton> list = new List<NamedButton>(buttons);
				Button button = SettingsButtonTemplate("new_game_start");
				if (button != null)
				{
					Button button2 = UnityEngine.Object.Instantiate(button, button.transform.parent, worldPositionStays: false);
					ClearClonedControlEvents(button2.gameObject);
					button2.name = "Game settings button";
					list.Add(new NamedButton
					{
						id = "new_game_settings",
						button = button2,
						label = button2.GetComponentInChildren<TMP_Text>(includeInactive: true)
					});
				}
				Button button3 = SettingsButtonTemplate("load_game");
				if (button3 != null)
				{
					Button button4 = UnityEngine.Object.Instantiate(button3, button3.transform.parent, worldPositionStays: false);
					ClearClonedControlEvents(button4.gameObject);
					button4.name = "Load game settings button";
					list.Add(new NamedButton
					{
						id = "load_game_settings",
						button = button4,
						label = button4.GetComponentInChildren<TMP_Text>(includeInactive: true)
					});
				}
				buttons = list.ToArray();
				RebuildLookup();
				if (menuRevampApplied)
				{
					LayoutLoadPanel();
				}
			}
		}

		public void RefreshLoadPanelLayout()
		{
			if (menuRevampApplied)
			{
				LayoutLoadPanel();
			}
		}

		private void EnsureLobbyPaging()
		{
			if (!Application.isPlaying || SettingsButtonTemplate("join_next_page") != null)
			{
				return;
			}
			Button button = SettingsButtonTemplate("refresh_lobbies");
			if (!(button == null))
			{
				List<NamedButton> list = new List<NamedButton>(buttons);
				for (int i = 0; i < 2; i++)
				{
					Button button2 = UnityEngine.Object.Instantiate(button, button.transform.parent, worldPositionStays: false);
					ClearClonedControlEvents(button2.gameObject);
					string id = (button2.name = ((i == 0) ? "join_previous_page" : "join_next_page"));
					((RectTransform)button2.transform).anchoredPosition = new Vector2((i == 0) ? 180f : 440f, -216f);
					list.Add(new NamedButton
					{
						id = id,
						button = button2,
						label = button2.GetComponentInChildren<TMP_Text>(includeInactive: true)
					});
					button2.gameObject.SetActive(value: false);
				}
				buttons = list.ToArray();
			}
		}

		private void EnsureScreenShakeSetting()
		{
			EnsureGeneralToggleSetting("general_screen_shake", "Screen shake setting", 2);
			EnsureGeneralToggleSetting("general_player_outlines", "Player outlines setting", 3);
			EnsureGeneralToggleSetting("general_hay_outlines", "Hay outline setting", 4);
			EnsureGeneralToggleSetting("general_gameplay_tips", "Gameplay tips setting", 5);
			EnsureGeneralToggleSetting("game_day_night", "Day night cycle setting", 0);
			EnsureGeneralToggleSetting("general_hud_scale", "HUD scale setting", 6, "gfx_render_scale");
			EnsureGeneralToggleSetting("general_auto_sprint", "Auto sprint setting", 7);
			EnsureGeneralToggleSetting("general_debug_stats", "Debug stats setting", 8);
			EnsureGeneralToggleSetting("wheel_rule","Prize wheel trigger",1);
            EnsureGeneralToggleSetting("wheel_people","Distinct gift senders",2,"gfx_render_scale");
            EnsureGeneralToggleSetting("wheel_likes","Likes needed",3,"gfx_render_scale");
            EnsureGeneralToggleSetting("compact_more", "More settings", 1);
			EnsureGeneralToggleSetting("compact_controls", "Control settings", 2);
			string[] order = { "wheel_rule", "wheel_people", "wheel_likes", "sound_master", "sound_music", "gfx_quality", "general_language", "video_window", "compact_more", "video_resolution", "video_frame_cap", "sound_sfx", "general_hud_scale", "general_hide_nametags", "compact_controls", "general_auto_sprint" };
			for (int index = 0; index < order.Length; index++)
				SettingsRowTemplate(order[index])?.root?.transform.SetSiblingIndex(index);
			EnsureGeneralToggleSetting("general_airstrike_siren", "Airstrike siren setting", 9);
		}

		private void EnsureGeneralToggleSetting(string id, string objectName, int offsetFromLanguage, string template = "gfx_shadows")
		{
			if (!Application.isPlaying || SettingsRowTemplate(id) != null)
			{
				return;
			}
			SettingsRow settingsRow = SettingsRowTemplate("general_language");
			if (!(settingsRow?.root == null))
			{
				SettingsRow settingsRow2 = CloneSettingsRow(template, settingsRow.root.transform.parent);
				if (settingsRow2 != null)
				{
					settingsRow2.id = id;
					settingsRow2.root.name = objectName;
					if (id == "wheel_people" || id == "wheel_likes")
                    {
                        var margin=settingsRow2.label.margin;
                        margin.x += 32f;
                        settingsRow2.label.margin=margin;

                    }
                    if (id == "compact_more")
					{
						foreach (Transform decoration in settingsRow2.root.transform)
							decoration.gameObject.SetActive(false);
						settingsRow2.control.gameObject.SetActive(false);
						Button action = UnityEngine.Object.Instantiate(SettingsButtonTemplate("settings_apply"), settingsRow2.root.transform, false);
						ClearClonedControlEvents(action.gameObject);
						var rect = (RectTransform)action.transform;
						rect.anchorMin = Vector2.zero;
						rect.anchorMax = Vector2.one;
						rect.offsetMin = new Vector2(8f, 5f);
						rect.offsetMax = new Vector2(-8f, -5f);
						settingsRow2.control = action;
						settingsRow2.value = action.GetComponentInChildren<TMP_Text>(true);
						action.gameObject.SetActive(true);
					}
					settingsRow2.root.transform.SetSiblingIndex(settingsRow.root.transform.GetSiblingIndex() + offsetFromLanguage);
					settingsRows = new List<SettingsRow>(settingsRows) { settingsRow2 }.ToArray();
					buttons = new List<NamedButton>(buttons)
					{
						new NamedButton
						{
							id = settingsRow2.id,
							button = settingsRow2.control,
							label = settingsRow2.value
						}
					}.ToArray();
					GameUiTypography.Apply(settingsRow2.root.transform);
				}
			}
		}

		private void Awake()
		{
			EnsureGeneralSettings();
			EnsureLanguageDropdown();
			EnsureNametagSetting();
			EnsureScreenShakeSetting();
			EnsureJournalButton("settings", "main_journal");
			EnsureJournalButton("pause_settings", "pause_journal");
			EnsureStreamerModeSettings();
			EnsureEndlessRegrowSetting();
			EnsureLobbyPaging();
			EnsureLeaderboardTabs();
			if (wardrobeScreen != null)
			{
				WardrobeSkinBrowser.Install(wardrobeScreen.transform);
			}
			GameUiTypography.Apply(base.transform);
			PrimeInitialLoadingState();
			ApplyHealthBarPresentationFlag();
			RebuildLookup();
			EnsureCounterBorders();
			EnsureLeaderboardRowsScroll();
			EnsureMainMenuLibraryLogo();
			AssetCreditsPanel.Install(this, mainMenuScreen);
			EnsureMainMenuButtonTextContrast();
			AttachUiSfxRelays();
			ApplyTitleCapitalization();
			HudOutline.Text((!(settingsScreen != null)) ? null : settingsScreen.transform.Find("Design Frame/Settings Title")?.GetComponent<TMP_Text>());
			EnsureMenuRevamp();
			EnsureSettingsBorderArt();
			EnsureCounterGlass();
			EnsurePauseBackdrop();
			EnsureGameSettingsButtons();
			if (Application.isPlaying)
			{
				CarouselStepper.Install(base.transform);
				AttachTabHints(leaderboardScreen, "leaderboard_time", "leaderboard_hay", "leaderboard_money", "leaderboard_clear");
				AttachTabHints(findLobbyScreen, "join_tab_friends", "join_tab_public");
				AttachTabHints(settingsScreen, "settings_general", "settings_graphics", "settings_video", "settings_sound", "settings_keybinds");
			}
			if (Application.isPlaying)
			{
				ApplyLookPromptOutlines();
			}
			if (interactionPromptText != null)
			{
				interactionPromptTarget = interactionPromptText.text ?? string.Empty;
				interactionPromptFrom = interactionPromptTarget;
				interactionPromptTo = interactionPromptTarget;
			}
			EnsureLookPromptPulseState();
		}

		private void EnsureMainMenuButtonTextContrast()
		{
			if (mainMenuScreen == null)
			{
				return;
			}
			Button[] componentsInChildren = mainMenuScreen.GetComponentsInChildren<Button>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				TMP_Text[] componentsInChildren2 = componentsInChildren[i].GetComponentsInChildren<TMP_Text>(includeInactive: true);
				for (int j = 0; j < componentsInChildren2.Length; j++)
				{
					PlainTextOutline.ApplyWidthInUnits(componentsInChildren2[j], HudOutline.Stroke, 2.4f);
				}
			}
		}

		private void PrimeInitialLoadingState()
		{
			if (Application.isPlaying)
			{
				SetGroup(mainMenuScreen, active: false);
				SetGroup(createLobbyScreen, active: false);
				SetGroup(findLobbyScreen, active: false);
				SetGroup(leaderboardScreen, active: false);
				SetGroup(loadGameScreen, active: false);
				SetGroup(wardrobeScreen, active: false);
				SetGroup(crewLobbyScreen, active: false);
				SetGroup(gameplayScreen, active: false);
				SetGroup(vanTerminalScreen, active: false);
				SetGroup(pauseScreen, active: false);
				SetGroup(settingsScreen, active: false);
				SetGroup(resultsScreen, active: false);
				SetGroup(vanTransitionScreen, active: false);
				SetGroup(confirmDialog, active: false);
				SetElementActive(titleText, active: false);
				SetElementActive(statusText, active: false);
				pendingFrontEndReveal = null;
				activeScreenName = string.Empty;
				ShowLoadingImmediately();
			}
		}

		private void OnValidate()
		{
			RebuildLookup();
		}

		public void EnsureNeedleDifficultyControls()
		{
			RebuildLookup();
			Transform transform = FindDeepChild(base.transform, "load_info_checkpoint Label");
			if (transform != null && transform.TryGetComponent<TMP_Text>(out var component))
			{
				UiTitleCase.Apply(component, "Difficulty");
			}
			if (createLobbyScreen == null)
			{
				return;
			}
			Transform transform2 = FindDeepChild(createLobbyScreen.transform, "Level Postcard");
			if (transform2 != null)
			{
				transform2.gameObject.SetActive(value: false);
			}
			Transform transform3 = FindDeepChild(createLobbyScreen.transform, "Visibility Label");
			Transform transform4 = FindDeepChild(createLobbyScreen.transform, "new_game_visibility_prev");
			Transform transform5 = FindDeepChild(createLobbyScreen.transform, "new_game_visibility");
			Transform transform6 = FindDeepChild(createLobbyScreen.transform, "new_game_visibility_next");
			if (transform3 == null || transform4 == null || transform5 == null || transform6 == null)
			{
				return;
			}
			Transform parent = transform3.parent;
			List<NamedButton> list = ((buttons != null) ? new List<NamedButton>(buttons) : new List<NamedButton>());
			List<NamedText> list2 = ((namedTexts != null) ? new List<NamedText>(namedTexts) : new List<NamedText>());
			if (!buttonLookup.ContainsKey("new_game_difficulty_prev") || !buttonLookup.ContainsKey("new_game_difficulty_next") || !textLookup.ContainsKey("new_game_difficulty"))
			{
				AddRuntimeCarouselRow(parent, transform3, transform4, transform5, transform6, "Difficulty Label", "DIFFICULTY", "new_game_difficulty", "NORMAL", -64f, list, list2);
			}
			if (!buttonLookup.ContainsKey("new_game_players_prev") || !buttonLookup.ContainsKey("new_game_players_next") || !textLookup.ContainsKey("new_game_players"))
			{
				AddRuntimeCarouselRow(parent, transform3, transform4, transform5, transform6, "Players Label", "Haystack size", "new_game_players", "SMALL", -128f, list, list2);
			}
			if (FindDeepChild(createLobbyScreen.transform, "new_game_players_warning") == null)
			{
				Transform obj = UnityEngine.Object.Instantiate(transform5, parent, worldPositionStays: false);
				obj.name = "new_game_players_warning";
				MoveRect(obj, new Vector2(-150f, -180f));
				if (obj is RectTransform rectTransform)
				{
					rectTransform.sizeDelta = new Vector2(720f, 32f);
				}
				TMP_Text component2 = obj.GetComponent<TMP_Text>();
				if (component2 != null)
				{
					component2.text = "Choose the haystack size independently of how many players join.";
					component2.fontSize = 16f;
					component2.fontStyle = FontStyles.Italic;
					component2.alignment = TextAlignmentOptions.Center;
					component2.color = new Color(0.84f, 0.77f, 0.66f, 1f);
					list2.Add(new NamedText
					{
						id = "new_game_players_warning",
						text = component2
					});
				}
			}
			if (!textLookup.ContainsKey("new_game_level"))
			{
				AddRuntimeCarouselRow(parent, transform3, transform4, transform5, transform6, "Search Level Label", "MAP", "new_game_level", "1 - NEEDLE IN A HAYSTACK", -192f, list, list2);
			}
			if (parent is RectTransform rectTransform2)
			{
				rectTransform2.sizeDelta = new Vector2(rectTransform2.sizeDelta.x, 760f);
			}
			SetRectY(FindDeepChild(createLobbyScreen.transform, "new_game_players_warning"), -132f);
			Transform transform7 = FindDeepChild(createLobbyScreen.transform, "new_game_level");
			if (transform7 != null && transform7.TryGetComponent<TMP_Text>(out var component3))
			{
				component3.enableAutoSizing = true;
				component3.fontSizeMax = 28f;
				component3.fontSizeMin = 15f;
			}
			SetRectY(FindDeepChild(createLobbyScreen.transform, "new_game_start"), -220f);
			SetRectY(FindDeepChild(createLobbyScreen.transform, "new_game_host_ip"), -280f);
			if (!textLookup.ContainsKey("new_game_streamer"))
			{
				AddRuntimeCarouselRow(parent, transform3, transform4, transform5, transform6, "Streamer Label", "Interactive Streamer Mode", "new_game_streamer", "OFF", -96f, list, list2);
			}
			if (!textLookup.ContainsKey("new_game_pile"))
			{
				AddRuntimeCarouselRow(parent, transform3, transform4, transform5, transform6, "Pile Label", "Search", "new_game_pile", "Needle in a Haystack", 92f, list, list2);
			}
			bool flag = SearchPileModes.Cycle(SearchPileMode.NeedleInHay, 1) != SearchPileMode.NeedleInHay;
			if (NeedleFreePlayPolicy.Enabled && !textLookup.ContainsKey("new_game_mode"))
			{
				AddRuntimeCarouselRow(parent, transform3, transform4, transform5, transform6, "Session Mode Label", "MODE", "new_game_mode", "Campaign", 64f, list, list2);
			}
			string[] array = new string[4] { "Search Level Label", "new_game_level", "new_game_level_prev", "new_game_level_next" };
			foreach (string childName in array)
			{
				Transform transform8 = FindDeepChild(createLobbyScreen.transform, childName);
				if (transform8 != null)
				{
					transform8.gameObject.SetActive(flag);
				}
			}
			if (newGameNameInput != null)
			{
				newGameNameInput.gameObject.SetActive(value: false);
			}
			Transform transform9 = FindDeepChild(createLobbyScreen.transform, "Lobby Name Label");
			if (transform9 != null)
			{
				transform9.gameObject.SetActive(value: false);
			}
			Transform transform10 = FindDeepChild(createLobbyScreen.transform, "new_game_players_warning");
			if (transform10 is RectTransform rectTransform3)
			{
				rectTransform3.sizeDelta = new Vector2(720f, 64f);
			}
			if (!flag)
			{
				SetRectY(transform10, -170f);
			}
			buttons = list.ToArray();
			namedTexts = list2.ToArray();
			RebuildLookup();
			LayoutNewGameRows();
			if (Application.isPlaying)
			{
				CarouselStepper.Install(createLobbyScreen.transform);
			}
		}

		public void SetNewGameModeDescription(bool competitive, bool freePlay, bool impossible = false, bool locked = false, bool multiHaystacks = false, bool chill = false, bool legacy = false, bool physicsHaystack = false, bool endless = false)
		{
			if (createLobbyScreen == null)
			{
				return;
			}
			RectTransform rectTransform = FindDeepChild(createLobbyScreen.transform, "new_game_mode") as RectTransform;
			TMP_Text tMP_Text = FindDeepChild(createLobbyScreen.transform, "new_game_players_warning")?.GetComponent<TMP_Text>();
			if (!(rectTransform == null) && !(tMP_Text == null))
			{
				string[] array = new string[4] { "Session Mode Label", "new_game_mode", "new_game_mode_prev", "new_game_mode_next" };
				foreach (string childName in array)
				{
					SetRectY(FindDeepChild(createLobbyScreen.transform, childName), 152f);
				}
				TMP_Text tMP_Text2 = FindDeepChild(createLobbyScreen.transform, "new_game_mode_description")?.GetComponent<TMP_Text>();
				if (tMP_Text2 == null)
				{
					tMP_Text2 = UnityEngine.Object.Instantiate(tMP_Text, rectTransform.parent, worldPositionStays: false);
					tMP_Text2.name = "new_game_mode_description";
					tMP_Text2.rectTransform.anchorMin = rectTransform.anchorMin;
					tMP_Text2.rectTransform.anchorMax = rectTransform.anchorMax;
					tMP_Text2.rectTransform.pivot = rectTransform.pivot;
					tMP_Text2.fontStyle = FontStyles.Normal;
					tMP_Text2.alignment = TextAlignmentOptions.Center;
					tMP_Text2.enableAutoSizing = true;
					tMP_Text2.raycastTarget = false;
				}
				tMP_Text2.rectTransform.anchoredPosition = new Vector2(rectTransform.anchoredPosition.x, 104f);
				tMP_Text2.rectTransform.sizeDelta = new Vector2(440f, 44f);
				tMP_Text2.fontSizeMin = 12f;
				tMP_Text2.fontSizeMax = 16f;
				tMP_Text2.gameObject.SetActive(value: true);
				Transform transform = rectTransform.Find("Mode lock");
				if (transform == null)
				{
					GameObject obj = new GameObject("Mode lock", typeof(RectTransform), typeof(UiLockGlyph));
					obj.transform.SetParent(rectTransform, worldPositionStays: false);
					RectTransform obj2 = (RectTransform)obj.transform;
					Vector2 anchorMin = (obj2.anchorMax = new Vector2(0f, 0.5f));
					obj2.anchorMin = anchorMin;
					obj2.anchoredPosition = new Vector2(16f, 0f);
					obj2.sizeDelta = new Vector2(22f, 26f);
					obj.GetComponent<UiLockGlyph>().raycastTarget = false;
					transform = obj.transform;
				}
				transform.gameObject.SetActive(locked);
				SetText(tMP_Text2, locked ? "Beat the campaign to unlock." : (competitive ? "Race to find your own needle before the other players." : (freePlay ? "Build, upgrade and collect needles without quotas." : (impossible ? "Hands only. Regrowing hay, hidden dangers and no second chances." : (multiHaystacks ? "The campaign across eight dense haystacks spread over the field." : (chill ? "Free Play from the start. No ending, no storms, no dangerous creatures. If you get knocked out, you get back up." : (endless ? "Free Play from the start. The haystack never runs out: the hay you sell grows back on top." : (legacy ? "The original haystack of single straws: tunnels keep their shape." : (physicsHaystack ? "Dig out the needle and make it off the farm. Expect crazy stuff along the way." : "Dig out the needle and upgrade your equipment.")))))))));
				ThemeNewGameLayout();
			}
		}

		public void SetNewGamePlayerCountVisible(bool visible)
		{
			if (createLobbyScreen == null)
			{
				return;
			}
			string[] array = new string[4] { "Players Label", "new_game_players", "new_game_players_prev", "new_game_players_next" };
			foreach (string childName in array)
			{
				Transform transform = FindDeepChild(createLobbyScreen.transform, childName);
				if (transform != null)
				{
					transform.gameObject.SetActive(visible);
				}
			}
			TMP_Text tMP_Text = FindDeepChild(createLobbyScreen.transform, "new_game_players_help")?.GetComponent<TMP_Text>();
			RectTransform rectTransform = FindDeepChild(createLobbyScreen.transform, "new_game_players") as RectTransform;
			TMP_Text tMP_Text2 = FindDeepChild(createLobbyScreen.transform, "new_game_players_warning")?.GetComponent<TMP_Text>();
			TMP_Text tMP_Text3 = FindDeepChild(createLobbyScreen.transform, "Players Label")?.GetComponent<TMP_Text>();
			if (tMP_Text3 != null)
			{
				SetText(tMP_Text3, "Haystack size");
			}
			if (tMP_Text == null && tMP_Text2 != null && rectTransform != null)
			{
				tMP_Text = UnityEngine.Object.Instantiate(tMP_Text2, rectTransform.parent, worldPositionStays: false);
				tMP_Text.name = "new_game_players_help";
				tMP_Text.rectTransform.anchorMin = rectTransform.anchorMin;
				tMP_Text.rectTransform.anchorMax = rectTransform.anchorMax;
				tMP_Text.rectTransform.pivot = rectTransform.pivot;
				tMP_Text.rectTransform.anchoredPosition = rectTransform.anchoredPosition + new Vector2(0f, -46f);
				tMP_Text.rectTransform.sizeDelta = new Vector2(500f, 42f);
				tMP_Text.fontStyle = FontStyles.Normal;
				tMP_Text.alignment = TextAlignmentOptions.Center;
				tMP_Text.raycastTarget = false;
			}
			if (tMP_Text != null)
			{
				if (rectTransform != null)
				{
					tMP_Text.rectTransform.anchoredPosition = new Vector2(rectTransform.anchoredPosition.x, -110f);
				}
				tMP_Text.rectTransform.sizeDelta = new Vector2(440f, 42f);
				tMP_Text.enableAutoSizing = true;
				tMP_Text.fontSizeMin = 12f;
				tMP_Text.fontSizeMax = 14f;
				tMP_Text.gameObject.SetActive(visible);
				SetText(tMP_Text, newGameSizeHayText);
			}
			SyncNewGameCards();
		}

		public void SetNewGameSizeHayCount(long pieces)
		{
			string text = GameLocalization.Format("{0} pieces of hay", EconomyDisplay.Hay(pieces));
			if (text == newGameSizeHayText)
			{
				return;
			}
			newGameSizeHayText = text;
			if (createLobbyScreen != null)
			{
				TMP_Text tMP_Text = FindDeepChild(createLobbyScreen.transform, "new_game_players_help")?.GetComponent<TMP_Text>();
				if ((object)tMP_Text != null)
				{
					SetText(tMP_Text, text);
				}
			}
		}

		public void SetNewGameStreamerVisible(bool visible)
		{
			if (createLobbyScreen == null)
			{
				return;
			}
			bool flag = false;
			string[] array = new string[4] { "Streamer Label", "new_game_streamer", "new_game_streamer_prev", "new_game_streamer_next" };
			foreach (string childName in array)
			{
				Transform transform = FindDeepChild(createLobbyScreen.transform, childName);
				if ((object)transform != null && transform.gameObject.activeSelf != visible)
				{
					transform.gameObject.SetActive(visible);
					flag = true;
				}
			}
			if (flag)
			{
				SyncNewGameCards();
			}
		}

		public void SetNewGameDifficultyVisible(bool visible)
		{
			if (createLobbyScreen == null)
			{
				return;
			}
			string[] array = new string[4] { "Difficulty Label", "new_game_difficulty", "new_game_difficulty_prev", "new_game_difficulty_next" };
			foreach (string childName in array)
			{
				Transform transform = FindDeepChild(createLobbyScreen.transform, childName);
				if (transform != null)
				{
					transform.gameObject.SetActive(visible);
				}
			}
		}

		public void SetNewGameMapVisible(bool visible)
		{
			string[] array = new string[4] { "Search Level Label", "new_game_level", "new_game_level_prev", "new_game_level_next" };
			foreach (string childName in array)
			{
				Transform transform = FindDeepChild(createLobbyScreen.transform, childName);
				if (transform != null)
				{
					transform.gameObject.SetActive(visible);
				}
			}
			LayoutNewGameRows();
			SyncNewGameCards();
		}

		private void LayoutNewGameRows()
		{
			if (!(createLobbyScreen == null))
			{
				Row("Session Mode Label", "new_game_mode", 152f);
				Row("Pile Label", "new_game_pile", 80f);
				Row("Visibility Label", "new_game_visibility", 32f);
				Row("Streamer Label", "new_game_streamer", -16f);
				Row("Players Label", "new_game_players", -64f);
				Row("Search Level Label", "new_game_level", -64f);
				SetRectY(FindDeepChild(createLobbyScreen.transform, "new_game_mode_description"), 104f);
				SetRectY(FindDeepChild(createLobbyScreen.transform, "new_game_players_help"), -110f);
				SetRectY(FindDeepChild(createLobbyScreen.transform, "new_game_players_warning"), -170f);
				SetRectY(FindDeepChild(createLobbyScreen.transform, "new_game_start"), -246f);
				SetRectY(FindDeepChild(createLobbyScreen.transform, "new_game_host_ip"), -310f);
				ThemeNewGameLayout();
			}
			void Row(string label, string value, float y)
			{
				string[] array = new string[4]
				{
					label,
					value,
					value + "_prev",
					value + "_next"
				};
				foreach (string childName in array)
				{
					SetRectY(FindDeepChild(createLobbyScreen.transform, childName), y);
				}
			}
		}

		public void EnsureLoadVisibilityControls()
		{
			if (loadGameScreen == null || createLobbyScreen == null)
			{
				return;
			}
			string[] array = new string[3] { "load_info_name", "load_info_map", "load_info_visibility" };
			foreach (string text in array)
			{
				Transform transform = FindDeepChild(loadGameScreen.transform, text);
				Transform transform2 = FindDeepChild(loadGameScreen.transform, text + " Label");
				if (transform != null)
				{
					transform.gameObject.SetActive(value: false);
				}
				if (transform2 != null)
				{
					transform2.gameObject.SetActive(value: false);
				}
			}
			if (FindDeepChild(loadGameScreen.transform, "load_game_visibility") != null)
			{
				return;
			}
			Transform parent = FindDeepChild(loadGameScreen.transform, "load_info_time")?.parent;
			Transform transform3 = FindDeepChild(createLobbyScreen.transform, "new_game_visibility_prev");
			Transform transform4 = FindDeepChild(createLobbyScreen.transform, "new_game_visibility");
			Transform transform5 = FindDeepChild(createLobbyScreen.transform, "new_game_visibility_next");
			Transform transform6 = FindDeepChild(createLobbyScreen.transform, "Visibility Label");
			if (!(parent == null) && !(transform3 == null) && !(transform4 == null) && !(transform5 == null) && !(transform6 == null))
			{
				List<NamedButton> list = new List<NamedButton>(buttons);
				List<NamedText> list2 = new List<NamedText>(namedTexts);
				AddRuntimeCarouselRow(parent, transform6, transform3, transform4, transform5, "Load Visibility Label", "SESSION VISIBILITY", "load_game_visibility", "FRIENDS ONLY", 0f, list, list2);
				string[] array2 = new string[3] { "load_info_time", "load_info_playtime", "load_info_checkpoint" };
				for (int j = 0; j < array2.Length; j++)
				{
					SetRectY(FindDeepChild(parent, array2[j]), 118f - (float)j * 56f);
					SetRectY(FindDeepChild(parent, array2[j] + " Label"), 118f - (float)j * 56f);
				}
				Position("Load Visibility Label", new Vector2(0f, -65f), new Vector2(480f, 34f));
				TMP_Text component = FindDeepChild(parent, "Load Visibility Label").GetComponent<TMP_Text>();
				component.alignment = TextAlignmentOptions.Center;
				component.fontSize = 19f;
				Position("load_game_visibility_prev", new Vector2(-215f, -124f), new Vector2(44f, 42f));
				Position("load_game_visibility", new Vector2(0f, -124f), new Vector2(360f, 42f));
				Position("load_game_visibility_next", new Vector2(215f, -124f), new Vector2(44f, 42f));
				buttons = list.ToArray();
				namedTexts = list2.ToArray();
				RebuildLookup();
			}
			void Position(string name, Vector2 point, Vector2 size)
			{
				if (FindDeepChild(parent, name) is RectTransform rectTransform)
				{
					Vector2 vector = (rectTransform.pivot = new Vector2(0.5f, 0.5f));
					Vector2 anchorMin = (rectTransform.anchorMax = vector);
					rectTransform.anchorMin = anchorMin;
					rectTransform.anchoredPosition = point;
					rectTransform.sizeDelta = size;
				}
			}
		}

		private static void AddRuntimeCarouselRow(Transform parent, Transform labelSource, Transform previousSource, Transform valueSource, Transform nextSource, string labelName, string labelValue, string valueId, string defaultValue, float yOffset, List<NamedButton> buttonList, List<NamedText> textList)
		{
			Transform obj = UnityEngine.Object.Instantiate(labelSource, parent, worldPositionStays: false);
			obj.name = labelName;
			if (obj.TryGetComponent<TMP_Text>(out var component))
			{
				UiTitleCase.Apply(component, labelValue);
			}
			MoveRect(obj, new Vector2(0f, yOffset));
			Transform transform = UnityEngine.Object.Instantiate(previousSource, parent, worldPositionStays: false);
			transform.name = valueId + "_prev";
			MoveRect(transform, new Vector2(0f, yOffset));
			Transform obj2 = UnityEngine.Object.Instantiate(valueSource, parent, worldPositionStays: false);
			obj2.name = valueId;
			MoveRect(obj2, new Vector2(0f, yOffset));
			Transform transform2 = UnityEngine.Object.Instantiate(nextSource, parent, worldPositionStays: false);
			transform2.name = valueId + "_next";
			MoveRect(transform2, new Vector2(0f, yOffset));
			TMP_Text component2 = obj2.GetComponent<TMP_Text>();
			if (component2 != null)
			{
				component2.text = defaultValue;
			}
			AddRuntimeButton(buttonList, transform.name, transform);
			AddRuntimeButton(buttonList, transform2.name, transform2);
			textList.Add(new NamedText
			{
				id = valueId,
				text = component2
			});
		}

		private static void AddRuntimeButton(List<NamedButton> target, string id, Transform root)
		{
			if (!(root == null))
			{
				target.Add(new NamedButton
				{
					id = id,
					button = root.GetComponent<Button>(),
					label = root.GetComponentInChildren<TMP_Text>(includeInactive: true)
				});
			}
		}

		private static void MoveRect(Transform target, Vector2 delta)
		{
			if (target is RectTransform rectTransform)
			{
				rectTransform.anchoredPosition += delta;
			}
		}

		private static void SetRectY(Transform target, float y)
		{
			if (target is RectTransform { anchoredPosition: var anchoredPosition } rectTransform)
			{
				anchoredPosition.y = y;
				rectTransform.anchoredPosition = anchoredPosition;
			}
		}

		public void Configure(Canvas targetCanvas, CanvasGroup mainMenu, CanvasGroup createLobby, CanvasGroup findLobby, CanvasGroup crewLobby, CanvasGroup gameplay, CanvasGroup vanTerminal, CanvasGroup pause, CanvasGroup settings, CanvasGroup results, CanvasGroup loading, CanvasGroup vanTransition, TMP_Text vanTransitionStatus, TMP_Text title, TMP_Text status, TMP_Text lobbyList, TMP_Text timer, TMP_Text prompt, TMP_Text resultTitle, TMP_Text resultBody, TMP_Text settingsBody, TMP_Dropdown settingsTabs, NamedButton[] authoredButtons, NamedText[] authoredTexts)
		{
			canvas = targetCanvas;
			mainMenuScreen = mainMenu;
			createLobbyScreen = createLobby;
			findLobbyScreen = findLobby;
			crewLobbyScreen = crewLobby;
			gameplayScreen = gameplay;
			vanTerminalScreen = vanTerminal;
			pauseScreen = pause;
			settingsScreen = settings;
			resultsScreen = results;
			loadingScreen = loading;
			vanTransitionScreen = vanTransition;
			vanTransitionStatusText = vanTransitionStatus;
			titleText = title;
			statusText = status;
			lobbyListText = lobbyList;
			timerText = timer;
			interactionPromptText = prompt;
			resultTitleText = resultTitle;
			resultBodyText = resultBody;
			settingsBodyText = settingsBody;
			settingsTabDropdown = settingsTabs;
			buttons = authoredButtons ?? Array.Empty<NamedButton>();
			namedTexts = authoredTexts ?? Array.Empty<NamedText>();
			RebuildLookup();
			EnsureMainMenuLibraryLogo();
		}

		internal void EnsureMainMenuLibraryLogo()
		{
			if (!(mainMenuScreen == null))
			{
				Transform transform = mainMenuScreen.transform.Find("Library Logo");
				Image image = ((transform != null) ? transform.GetComponent<Image>() : null);
				if (image == null)
				{
					GameObject obj = new GameObject("Library Logo", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
					obj.transform.SetParent(mainMenuScreen.transform, worldPositionStays: false);
					image = obj.GetComponent<Image>();
				}
				Sprite sprite = (image.sprite = global::RecoveryArt.LoadSprite("NeedleInAHaystack/UI/LibraryLogo"));
				image.color = Color.white;
				image.preserveAspect = true;
				image.raycastTarget = false;
				image.type = Image.Type.Simple;
				image.gameObject.SetActive(sprite != null);
				RectTransform rectTransform = image.rectTransform;
				rectTransform.anchorMin = new Vector2(0.55f, 0.67f);
				rectTransform.anchorMax = new Vector2(0.97f, 0.95f);
				rectTransform.pivot = new Vector2(1f, 1f);
				rectTransform.offsetMin = Vector2.zero;
				rectTransform.offsetMax = Vector2.zero;
				rectTransform.localScale = Vector3.one;
				rectTransform.SetAsFirstSibling();
			}
		}

		public void ConfigureVanShop(VanProductCard[] productCards)
		{
			vanProductCards = productCards ?? Array.Empty<VanProductCard>();
		}

		public void ConfigureConfirmDialog(CanvasGroup dialog)
		{
			confirmDialog = dialog;
			confirmDialogPanelRect = null;
			ResolveConfirmDialogPanel();
		}

		public void ConfigureLeaderboardScreen(CanvasGroup leaderboard)
		{
			leaderboardScreen = leaderboard;
			EnsureLeaderboardRowsScroll();
		}

		public void SetConfirmVisible(bool visible)
		{
			if (confirmDialog == null)
			{
				return;
			}
			ResolveConfirmDialogPanel();
			confirmDialogTargetVisible = visible;
			confirmDialogTransitionStartedAt = Time.unscaledTime;
			confirmDialogTransitionStartAlpha = confirmDialog.alpha;
			if (visible)
			{
				ModalCanvasIsolation.Ensure(confirmDialog.gameObject);
				confirmDialog.gameObject.SetActive(value: true);
				confirmDialog.interactable = true;
				confirmDialog.blocksRaycasts = true;
				if (confirmDialog.alpha <= 0.001f && confirmDialogPanelRect != null)
				{
					confirmDialogPanelRect.localScale = confirmDialogPanelBaseScale * 0.96f;
				}
				confirmDialog.transform.SetAsLastSibling();
			}
			else
			{
				confirmDialog.interactable = false;
				confirmDialog.blocksRaycasts = false;
			}
		}

		private void ResolveConfirmDialogPanel()
		{
			if (!(confirmDialog == null) && !(confirmDialogPanelRect != null))
			{
				confirmDialogPanelRect = confirmDialog.transform.Find("Confirm Panel") as RectTransform;
				if (confirmDialogPanelRect != null)
				{
					confirmDialogPanelBaseScale = confirmDialogPanelRect.localScale;
				}
			}
		}

		public void ConfigureVanCatalogFilters(TMP_Dropdown sort, TMP_Dropdown category, TMP_InputField search)
		{
			vanSortDropdown = sort;
			vanCategoryDropdown = category;
			vanSearchInput = search;
		}

		public void ConfigureVanAislePicker(GameObject picker)
		{
			vanAislePicker = picker;
		}

		public void SetVanAislePickerVisible(bool visible)
		{
			if (!(vanAislePicker == null))
			{
				if (vanAislePicker.activeSelf != visible)
				{
					vanAislePicker.SetActive(visible);
				}
				if (visible)
				{
					vanAislePicker.transform.SetAsLastSibling();
				}
			}
		}

		public void ConfigureSettingsRows(SettingsRow[] rows)
		{
			settingsRows = rows ?? Array.Empty<SettingsRow>();
			RebuildLookup();
		}

		public void ConfigureSettingsScroll(ScrollRect scroll)
		{
			settingsRowScroll = scroll;
		}

		public void RevealMoreSettings(bool expanded)
		{
			if (!TryGetSettingsRow("compact_more", out var row) || !(row.root.transform is RectTransform toggle))
			{
				return;
			}
			ScrollRect scroll = toggle.GetComponentInParent<ScrollRect>();
			if (scroll == null || scroll.content == null)
			{
				return;
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
			Canvas.ForceUpdateCanvases();
			scroll.StopMovement();
			RectTransform viewport = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
			float scrollableHeight = scroll.content.rect.height - viewport.rect.height;
			float offset = scroll.content.rect.yMax - scroll.content.InverseTransformPoint(toggle.TransformPoint(new Vector3(0f, toggle.rect.yMax, 0f))).y;
			scroll.verticalNormalizedPosition = expanded && scrollableHeight > 0f
				? 1f - Mathf.Clamp01(offset / scrollableHeight)
				: 1f;
		}

		public void ConfigureUiAudio(GameplaySfxLibrary library)
		{
			uiSfxLibrary = library;
			if (Application.isPlaying)
			{
				AttachUiSfxRelays();
			}
		}

		public void ConfigureLookPrompt(GameObject tagRoot, TMP_Text tagText, LookPromptRow[] rows, InputIconLibrary icons)
		{
			lookTagRoot = tagRoot;
			lookTagText = tagText;
			lookPromptRows = rows ?? Array.Empty<LookPromptRow>();
			inputIcons = icons;
			lastLookPromptKeys = Array.Empty<string>();
			lastLookPromptLabels = Array.Empty<string>();
			lookPromptPulseStartedAt = Array.Empty<float>();
			EnsureLookPromptPulseState();
			ApplyLookPromptOutlines();
		}

		private void ApplyLookPromptOutlines()
		{
			HudOutline.Text(lookTagText);
			HudOutline.Text(interactionPromptText);
			LookPromptRow[] array = lookPromptRows;
			for (int i = 0; i < array.Length; i++)
			{
				LookPromptRow lookPromptRow = array[i];
				HudOutline.Text(lookPromptRow.labelText);
				HudOutline.Icon(lookPromptRow.iconA);
				HudOutline.Icon(lookPromptRow.iconB);
			}
		}

		public void SetLookPrompt(string tagValue, IReadOnlyList<(string Key, string Label)> rows)
		{
			GameObject root;
			if (rows != null && rows.Count > lookPromptRows.Length && lookPromptRows.Length != 0)
			{
				LookPromptRow lookPromptRow = lookPromptRows[lookPromptRows.Length - 1];
				root = UnityEngine.Object.Instantiate(lookPromptRow.root, lookPromptRow.root.transform.parent, worldPositionStays: false);
				root.name = "Extra input action";
				RectTransform obj = (RectTransform)root.transform;
				RectTransform rectTransform = (RectTransform)lookPromptRow.root.transform;
				float y = ((lookPromptRows.Length > 1) ? (rectTransform.anchoredPosition.y - ((RectTransform)lookPromptRows[lookPromptRows.Length - 2].root.transform).anchoredPosition.y) : (-38f));
				obj.anchoredPosition = rectTransform.anchoredPosition + new Vector2(0f, y);
				Array.Resize(ref lookPromptRows, lookPromptRows.Length + 1);
				lookPromptRows[lookPromptRows.Length - 1] = new LookPromptRow
				{
					root = root,
					iconA = Copy<Image>(lookPromptRow.iconA),
					iconB = Copy<Image>(lookPromptRow.iconB),
					keyText = Copy<TMP_Text>(lookPromptRow.keyText),
					labelText = Copy<TMP_Text>(lookPromptRow.labelText)
				};
			}
			EnsureLookPromptPulseState();
			bool flag = !string.IsNullOrWhiteSpace(tagValue);
			if (lookTagRoot != null && lookTagRoot.activeSelf != flag)
			{
				lookTagRoot.SetActive(flag);
			}
			if (flag)
			{
				SetText(lookTagText, tagValue);
			}
			for (int i = 0; i < lookPromptRows.Length; i++)
			{
				LookPromptRow row = lookPromptRows[i];
				bool flag2 = rows != null && i < rows.Count;
				bool flag3 = row.root != null && row.root.activeSelf;
				if (row.root != null && row.root.activeSelf != flag2)
				{
					row.root.SetActive(flag2);
				}
				if (!flag2)
				{
					lastLookPromptKeys[i] = string.Empty;
					lastLookPromptLabels[i] = string.Empty;
					ResetLookPromptKeycapScale(i);
					lookPromptPulseStartedAt[i] = -1f;
					continue;
				}
				var (text, text2) = rows[i];
				if (text == null)
				{
					text = string.Empty;
				}
				if (text2 == null)
				{
					text2 = string.Empty;
				}
				bool num = !flag3 || !string.Equals(lastLookPromptKeys[i], text, StringComparison.Ordinal) || !string.Equals(lastLookPromptLabels[i], text2, StringComparison.Ordinal);
				float num2 = ApplyRowKey(row, text ?? string.Empty);
				SetText(row.labelText, text2 ?? string.Empty);
				if (row.labelText != null)
				{
					RectTransform rectTransform2 = row.labelText.rectTransform;
					Vector2 offsetMin = rectTransform2.offsetMin;
					float num3 = num2 + 8f;
					if (!Mathf.Approximately(offsetMin.x, num3))
					{
						offsetMin.x = num3;
						rectTransform2.offsetMin = offsetMin;
					}
				}
				lastLookPromptKeys[i] = text;
				lastLookPromptLabels[i] = text2;
				if (num)
				{
					lookPromptPulseStartedAt[i] = Time.unscaledTime;
				}
			}
			T Copy<T>(T original) where T : Component
			{
				if (!(original == null))
				{
					Transform obj2 = FindDeepChild(root.transform, original.name);
					if ((object)obj2 == null)
					{
						return null;
					}
					return obj2.GetComponent<T>();
				}
				return null;
			}
		}

		private float ApplyRowKey(LookPromptRow row, string key)
		{
			string token = key;
			string text = null;
			int num = key.IndexOf('/');
			if (num > 0 && num < key.Length - 1)
			{
				token = key.Substring(0, num).Trim();
				text = key.Substring(num + 1).Trim();
			}
			Sprite sprite = null;
			Sprite sprite2 = null;
			string fallback = text ?? string.Empty;
			bool num2 = TryResolveInputPrompt(token, out sprite, out var fallback2);
			bool flag = text == null || TryResolveInputPrompt(text, out sprite2, out fallback);
			bool flag2 = num2 & flag;
			SetIcon(row.iconA, flag2 ? sprite : null);
			SetIcon(row.iconB, (flag2 && text != null) ? sprite2 : null);
			bool flag3 = !flag2 && key.Length > 0;
			if (row.keyText != null && row.keyText.gameObject.activeSelf != flag3)
			{
				row.keyText.gameObject.SetActive(flag3);
			}
			if (flag3)
			{
				string value = ((text == null) ? fallback2 : (fallback2 + "/" + fallback));
				SetText(row.keyText, value);
				return Mathf.Min((row.keyText != null) ? row.keyText.preferredWidth : 40f, 68f);
			}
			if (!flag2)
			{
				return 0f;
			}
			float num3 = KeyIconWidth(sprite);
			float num4 = ((text != null) ? KeyIconWidth(sprite2) : 0f);
			PositionKeyIcon(row.iconA, 0f, num3);
			if (text != null)
			{
				PositionKeyIcon(row.iconB, num3 + 4f, num4);
			}
			return num3 + ((text != null) ? (num4 + 4f) : 0f);
		}

		private static float KeyIconWidth(Sprite sprite)
		{
			if (!(sprite == null))
			{
				return Mathf.Clamp(30f * sprite.rect.width / Mathf.Max(1f, sprite.rect.height), 30f, 90f);
			}
			return 30f;
		}

		private static void PositionKeyIcon(Image image, float x, float width)
		{
			if (!(image == null))
			{
				RectTransform rectTransform = image.rectTransform;
				rectTransform.pivot = new Vector2(0f, 0.5f);
				rectTransform.anchoredPosition = new Vector2(x, rectTransform.anchoredPosition.y);
				rectTransform.sizeDelta = new Vector2(width, 30f);
			}
		}

		private bool TryResolveInputPrompt(string token, out Sprite sprite, out string fallback)
		{
			sprite = null;
			fallback = token ?? string.Empty;
			if (CleanHudArtwork.TryMouse(token, out sprite)) return true;
			if (string.IsNullOrWhiteSpace(token))
			{
				return false;
			}
			if (SteamInputRuntime.TryResolvePromptToken(token, out sprite, out fallback))
			{
				return sprite != null;
			}
			if (ControllerInputIcons.TryResolve(token, out sprite))
			{
				return true;
			}
			fallback = ControllerInputIcons.Fallback(fallback);
			if (inputIcons != null && inputIcons.TryGet(token, out sprite))
			{
				return true;
			}
			InputIconLibrary inputIconLibrary = Resources.Load<InputIconLibrary>("UI/InputGlyphLibrary");
			if (inputIconLibrary != null)
			{
				return inputIconLibrary.TryGet(token, out sprite);
			}
			return false;
		}

		private static void SetIcon(Image icon, Sprite sprite)
		{
			if (!(icon == null))
			{
				bool flag = sprite != null;
				if (icon.gameObject.activeSelf != flag)
				{
					icon.gameObject.SetActive(flag);
				}
				if (flag && icon.sprite != sprite)
				{
					icon.sprite = sprite;
				}
				icon.preserveAspect = true;
				if (icon.material != null)
				{
					icon.material = null;
				}
			}
		}

		public void ConfigureLoadScreen(CanvasGroup group)
		{
			loadGameScreen = group;
		}

		public void ConfigureWardrobeScreen(CanvasGroup group)
		{
			wardrobeScreen = group;
		}

		public void ConfigureWardrobePreview(WardrobeCharacterPreview preview)
		{
			wardrobeCharacterPreview = preview;
		}

		public void ConfigureWardrobeControls(WardrobeColorPicker colorPicker, Image colorPreview)
		{
			wardrobeColorPicker = colorPicker;
			wardrobeColorPreview = colorPreview;
		}

		public void SetWardrobeColorPreview(Color color)
		{
			color.a = 1f;
			if (wardrobeColorPreview != null && wardrobeColorPreview.color != color)
			{
				wardrobeColorPreview.color = color;
			}
		}

		public void SetWardrobeCustomColorAvailable(bool available)
		{
			if (wardrobeColorPicker != null && wardrobeColorPicker.gameObject.activeSelf != available)
			{
				wardrobeColorPicker.gameObject.SetActive(available);
			}
			if (wardrobeColorPreview != null && wardrobeColorPreview.gameObject.activeSelf != available)
			{
				wardrobeColorPreview.gameObject.SetActive(available);
			}
			SetNamedText("wardrobe_custom_heading", available ? "Color" : "Skin tone");
		}

		public bool CycleWardrobeTab()
		{
			if (wardrobeScreen == null || !wardrobeScreen.TryGetComponent<WardrobeSkinBrowser>(out var component))
			{
				return false;
			}
			component.CycleMode();
			return true;
		}

		public void SetWardrobePreview(CrewSuitColor suit, CrewAppearancePart selectedPart)
		{
			if (!(wardrobeCharacterPreview == null))
			{
				if (wardrobeScreen != null && wardrobeScreen.TryGetComponent<WardrobeSkinBrowser>(out var component) && component.IsBrowsing)
				{
					component.SetPreviewSource(suit);
					return;
				}
				wardrobeCharacterPreview.SetSource(suit);
				wardrobeCharacterPreview.SetSelectedPart(selectedPart);
			}
		}

		public void ClearWardrobePreview()
		{
			wardrobeCharacterPreview?.ClearSource();
		}

		public void SetWardrobeSwatch(int index, Color color, bool selected, bool interactable = true)
		{
			string key = $"wardrobe_palette_{index}";
			if (!buttonLookup.TryGetValue(key, out var value) || value.button == null)
			{
				return;
			}
			color.a = 1f;
			ColorBlock colors = value.button.colors;
			colors.normalColor = color;
			colors.selectedColor = color;
			colors.highlightedColor = Color.Lerp(color, Color.white, 0.18f);
			colors.pressedColor = Color.Lerp(color, Color.black, 0.16f);
			colors.disabledColor = new Color(color.r, color.g, color.b, 0.35f);
			colors.colorMultiplier = 1f;
			value.button.colors = colors;
			value.button.interactable = interactable;
			if (value.label != null)
			{
				SetText(value.label, selected ? "X" : string.Empty);
				Color color2 = ((color.r * 0.299f + color.g * 0.587f + color.b * 0.114f > 0.56f) ? new Color(0.08f, 0.055f, 0.04f, 1f) : Color.white);
				if (value.label.color != color2)
				{
					value.label.color = color2;
				}
			}
			Outline component = value.button.GetComponent<Outline>();
			if (component != null && component.enabled != selected)
			{
				component.enabled = selected;
			}
			RectTransform rectTransform = value.button.transform as RectTransform;
			if (rectTransform != null)
			{
				if (!wardrobeSwatchBaseScale.ContainsKey(rectTransform))
				{
					wardrobeSwatchBaseScale.Add(rectTransform, rectTransform.localScale);
				}
				bool flag = wardrobeSwatchSelection.TryGetValue(rectTransform, out var value2) & value2;
				wardrobeSwatchSelection[rectTransform] = selected;
				if (selected && !flag)
				{
					wardrobeSwatchPulseStartedAt[rectTransform] = Time.unscaledTime;
				}
			}
		}

		public void SetWardrobePartActive(int index, bool active)
		{
			SetWardrobeChoiceActive($"wardrobe_part_{index}", active);
		}

		public void SetWardrobeExpressionActive(int index, bool active)
		{
			SetWardrobeChoiceActive($"wardrobe_face_{index}", active);
		}

		private void SetWardrobeChoiceActive(string id, bool active)
		{
			if (!buttonLookup.TryGetValue(id, out var value) || value.button == null)
			{
				return;
			}
			SetTabTint(value.button, active);
			Color color = (active ? TabActiveText : TabInactiveText);
			if (value.label != null)
			{
				if (!value.label.gameObject.activeSelf)
				{
					value.label.gameObject.SetActive(value: true);
				}
				if (!value.label.enabled)
				{
					value.label.enabled = true;
				}
				value.label.transform.SetAsLastSibling();
				value.label.alpha = 1f;
				value.label.fontStyle = FontStyles.Bold;
				if (id.StartsWith("wardrobe_face_", StringComparison.Ordinal))
				{
					value.label.enableAutoSizing = false;
					value.label.fontSize = 15f;
					value.label.overflowMode = TextOverflowModes.Overflow;
				}
				if (value.label.color != color)
				{
					value.label.color = color;
				}
			}
		}

		public void ConfigureNewGameInput(TMP_InputField input)
		{
			newGameNameInput = input;
		}

		public void ShowOnly(string screen)
		{
			if (screen != "gameplay")
			{
				ResetUpgradeDenied();
			}
			if (screen == "lobby")
			{
				screen = "loading";
			}
			if (screen != "wardrobe" && wardrobeCharacterPreview != null && wardrobeCharacterPreview.HasSource)
			{
				wardrobeCharacterPreview.ClearSource();
			}
			bool num = !string.Equals(activeScreenName, screen, StringComparison.Ordinal);
			bool animate = CanCrossfadeScreens(activeScreenName, screen);
			CanvasGroup canvasGroup = ResolveScreenGroup(screen);
			bool flag = ScreenFamily(screen) == 1 && loadingScreen != null && loadingScreen.gameObject.activeSelf && loadingScreen.alpha > 0.001f;
			pendingFrontEndReveal = (flag ? canvasGroup : null);
			if (num)
			{
				SetScreenGroup(mainMenuScreen, screen == "main" && !flag, animate);
				SetScreenGroup(createLobbyScreen, screen == "create" && !flag, animate);
				SetScreenGroup(findLobbyScreen, screen == "find" && !flag, animate);
				SetScreenGroup(leaderboardScreen, screen == "leaderboards" && !flag, animate);
				SetScreenGroup(loadGameScreen, screen == "load" && !flag, animate);
				SetScreenGroup(wardrobeScreen, screen == "wardrobe" && !flag, animate);
				SetScreenGroup(crewLobbyScreen, visible: false, animate: false);
				SetScreenGroup(gameplayScreen, screen == "gameplay", animate);
				SetScreenGroup(vanTerminalScreen, screen == "van", animate);
				SetScreenGroup(pauseScreen, screen == "pause", animate);
				SetScreenGroup(settingsScreen, screen == "settings", animate);
				SetScreenGroup(resultsScreen, screen == "results", animate);
			}
			SetLoadingGroup(screen == "loading");
			SetElementActive(titleText, !flag && screen != "gameplay" && screen != "results" && screen != "loading" && screen != "settings" && screen != "final_arena");
			TMP_Text component = statusText;
			int active;
			if (!flag)
			{
				switch (screen)
				{
				default:
					active = ((screen == "lobby") ? 1 : 0);
					break;
				case "create":
				case "find":
				case "load":
				case "leaderboards":
					active = 1;
					break;
				}
			}
			else
			{
				active = 0;
			}
			SetElementActive(component, (byte)active != 0);
			activeScreenName = screen ?? string.Empty;
			KeepMenusAboveIncapacitation();
			WorldAnchoredPurchaseLabel.SetGameplayVisibility(gameplayHudVisible && activeScreenName == "gameplay");
		}

		private CanvasGroup ResolveScreenGroup(string screen)
		{
			return screen switch
			{
				"main" => mainMenuScreen, 
				"create" => createLobbyScreen, 
				"find" => findLobbyScreen, 
				"leaderboards" => leaderboardScreen, 
				"load" => loadGameScreen, 
				"wardrobe" => wardrobeScreen, 
				"gameplay" => gameplayScreen, 
				"van" => vanTerminalScreen, 
				"pause" => pauseScreen, 
				"settings" => settingsScreen, 
				"results" => resultsScreen, 
				_ => null, 
			};
		}

		public void SetVanTransitionVisible(bool visible)
		{
			SetGroup(vanTransitionScreen, visible);
			SetElementActive(vanTransitionStatusText, visible && vanTransitionStatusText != null && !string.IsNullOrWhiteSpace(vanTransitionStatusText.text));
			if (visible && vanTransitionScreen != null)
			{
				vanTransitionScreen.transform.SetAsLastSibling();
			}
		}

		public void SetVanTransitionStatus(string value)
		{
			value = value?.Trim() ?? string.Empty;
			SetText(vanTransitionStatusText, value);
			SetElementActive(vanTransitionStatusText, vanTransitionScreen != null && vanTransitionScreen.gameObject.activeInHierarchy && value.Length > 0);
		}

		public void ConfigureJobSummary(CanvasGroup group, TMP_Text title, TMP_Text[] rows)
		{
			jobSummaryGroup = group;
			jobSummaryTitle = title;
			jobSummaryRows = rows ?? Array.Empty<TMP_Text>();
			jobSummaryBasesCaptured = false;
			CaptureJobSummaryBases();
		}

		private void CaptureJobSummaryBases()
		{
			if (jobSummaryBasesCaptured)
			{
				return;
			}
			jobSummaryBasesCaptured = true;
			jobSummaryTitleBase = ((jobSummaryTitle != null) ? jobSummaryTitle.rectTransform.anchoredPosition : Vector2.zero);
			jobSummaryRowBases = new Vector2[jobSummaryRows.Length];
			for (int i = 0; i < jobSummaryRows.Length; i++)
			{
				if (jobSummaryRows[i] != null)
				{
					jobSummaryRowBases[i] = jobSummaryRows[i].rectTransform.anchoredPosition;
				}
			}
		}

		public void SetJobSummaryVisible(float alpha)
		{
			if (!(jobSummaryGroup == null))
			{
				bool flag = alpha > 0.001f;
				if (jobSummaryGroup.gameObject.activeSelf != flag)
				{
					jobSummaryGroup.gameObject.SetActive(flag);
				}
				jobSummaryGroup.alpha = Mathf.Clamp01(alpha);
				if (flag)
				{
					jobSummaryGroup.transform.SetAsLastSibling();
				}
			}
		}

		public void SetJobSummaryTitle(string value, float alpha, float rise)
		{
			CaptureJobSummaryBases();
			UiTitleCase.Apply(jobSummaryTitle, value);
			ApplySummaryElement(jobSummaryTitle, jobSummaryTitleBase, UiTitleCase.Format(value), alpha, rise);
		}

		public void SetJobSummaryRow(int index, string value, float alpha, float rise)
		{
			CaptureJobSummaryBases();
			if (index >= 0 && index < jobSummaryRowBases.Length)
			{
				ApplySummaryElement(jobSummaryRows[index], jobSummaryRowBases[index], value, alpha, rise);
			}
		}

		public void ConfigureDownedBanner(CanvasGroup group, TMP_Text title, TMP_Text subtitle)
		{
			downedBannerGroup = group;
			downedBannerTitle = title;
			downedBannerSubtitle = subtitle;
		}

		public void SetDownedBanner(float alpha, string title, string subtitle)
		{
			if (downedBannerGroup == null)
			{
				return;
			}
			bool flag = alpha > 0.001f;
			bool flag2 = flag && string.Equals(title, "You are dead", StringComparison.OrdinalIgnoreCase);
			if (flag2 && !string.Equals(lastDownedBannerTitle, title, StringComparison.Ordinal))
			{
				downedDeathTitleShownAt = Time.unscaledTime;
				PlayDeathImpactAtListener();
			}
			lastDownedBannerTitle = (flag ? title : string.Empty);
			bannerDeathGradeWanted = flag2;
			UpdateDeathGrade();
			if (downedBannerGroup.gameObject.activeSelf != flag)
			{
				downedBannerGroup.gameObject.SetActive(flag);
			}
			downedBannerGroup.alpha = Mathf.Clamp01(alpha);
			if (flag)
			{
				EnsureDownedVignettePresentation();
				downedBannerGroup.transform.SetAsLastSibling();
				KeepMenusAboveIncapacitation();
				SetText(downedBannerTitle, title);
				SetText(downedBannerSubtitle, subtitle);
				if (flag2 && downedBannerTitle != null)
				{
					downedBannerTitle.rectTransform.localScale = Vector3.one * ResolveDeathTitleScale(Time.unscaledTime - downedDeathTitleShownAt);
				}
				else if (downedBannerTitle != null)
				{
					downedBannerTitle.rectTransform.localScale = Vector3.one;
				}
			}
		}

		public void SetNeedlePartyWipeScreen(bool visible)
		{
			SetNeedleIncapacitatedScreen(visible, downed: false);
		}

		public void SetNeedleDownedScreen(bool visible, bool autoRespawn = false, bool getUpInPlace = false, bool soloDeath = false)
		{
			SetNeedleIncapacitatedScreen(visible, downed: true, autoRespawn, getUpInPlace, soloDeath);
		}

		public void SetNeedleDeathNote(string text, float seconds)
		{
			needleDeathNote = text;
			needleDeathNoteUntil = Time.unscaledTime + seconds;
		}

		private void SetNeedleIncapacitatedScreen(bool visible, bool downed, bool autoRespawn = false, bool getUpInPlace = false, bool soloDeath = false)
		{
			if (!visible)
			{
				partyWipeDeathGradeWanted = false;
				UpdateDeathGrade();
				if (needlePartyWipeGroup != null && needlePartyWipeGroup.gameObject.activeSelf)
				{
					needlePartyWipeGroup.gameObject.SetActive(value: false);
					if (needlePartyWipeTitle != null)
					{
						needlePartyWipeTitle.rectTransform.localScale = Vector3.one;
					}
				}
				needlePartyWipeShownAt = float.NegativeInfinity;
				return;
			}
			EnsureNeedlePartyWipeScreen();
			if (!(needlePartyWipeGroup == null))
			{
				if (!needlePartyWipeGroup.gameObject.activeSelf || needleScreenWasDowned != downed)
				{
					needlePartyWipeGroup.gameObject.SetActive(value: true);
					needleScreenWasDowned = downed;
					needlePartyWipeShownAt = Time.unscaledTime;
					PlayDeathImpactAtListener();
				}
				partyWipeDeathGradeWanted = true;
				UpdateDeathGrade();
				needlePartyWipeGroup.alpha = 1f;
				needlePartyWipeGroup.interactable = !downed;
				needlePartyWipeGroup.blocksRaycasts = !downed;
				needlePartyWipeGroup.transform.SetAsLastSibling();
				KeepMenusAboveIncapacitation();
				SetText(needlePartyWipeTitle, (!downed) ? "You are dead" : (getUpInPlace ? "Knocked out" : (soloDeath ? "You are dead" : "You are downed")));
				bool flag = downed && !string.IsNullOrEmpty(needleDeathNote) && Time.unscaledTime < needleDeathNoteUntil;
				SetText(needlePartyWipeSubtitle, flag ? needleDeathNote : ((!downed) ? "No one is left standing" : ((getUpInPlace | soloDeath) ? string.Empty : (autoRespawn ? "You'll respawn shortly." : "Get a teammate to revive you"))));
				float num = ApplyRowKey(needlePartyWipePromptRow, "LMB");
				SetText(needlePartyWipePromptRow.labelText, "Respawn");
				if (needlePartyWipePromptRow.labelText != null)
				{
					RectTransform rectTransform = needlePartyWipePromptRow.labelText.rectTransform;
					Vector2 offsetMin = rectTransform.offsetMin;
					offsetMin.x = num + 12f;
					rectTransform.offsetMin = offsetMin;
				}
				float num2 = Mathf.Max(0f, Time.unscaledTime - needlePartyWipeShownAt);
				if (needlePartyWipeTitle != null)
				{
					needlePartyWipeTitle.alpha = Mathf.Clamp01(num2 / 0.055f);
					needlePartyWipeTitle.rectTransform.localScale = Vector3.one * ResolveDeathTitleScale(num2);
				}
				if (needlePartyWipeSubtitle != null)
				{
					needlePartyWipeSubtitle.alpha = Mathf.Clamp01((num2 - 0.12f) / 0.16f);
				}
				if (needlePartyWipePromptGroup != null)
				{
					needlePartyWipePromptGroup.alpha = (downed ? 0f : Mathf.Clamp01((num2 - 0.42f) / 0.24f));
				}
			}
		}

		private void EnsureNeedlePartyWipeScreen()
		{
			if (!(needlePartyWipeGroup != null))
			{
				Transform parent = ((canvas != null) ? canvas.transform : base.transform);
				GameObject gameObject = new GameObject("Needle Party Wipe Screen", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
				gameObject.transform.SetParent(parent, worldPositionStays: false);
				RectTransform obj = (RectTransform)gameObject.transform;
				obj.anchorMin = Vector2.zero;
				obj.anchorMax = Vector2.one;
				obj.offsetMin = Vector2.zero;
				obj.offsetMax = Vector2.zero;
				Image component = gameObject.GetComponent<Image>();
				component.sprite = EnsureDeathVignetteSprite();
				component.type = Image.Type.Simple;
				component.color = Color.black;
				component.raycastTarget = true;
				needlePartyWipeGroup = gameObject.GetComponent<CanvasGroup>();
				needlePartyWipeGroup.alpha = 1f;
				needlePartyWipeGroup.interactable = true;
				needlePartyWipeGroup.blocksRaycasts = true;
				needlePartyWipeTitle = CreateNeedlePartyWipeText(gameObject.transform, "You died", "You are dead", 108f, FontStyles.Bold, TextAlignmentOptions.Center);
				RectTransform rectTransform = needlePartyWipeTitle.rectTransform;
				rectTransform.anchorMin = new Vector2(0.12f, 0.44f);
				rectTransform.anchorMax = new Vector2(0.88f, 0.57f);
				rectTransform.offsetMin = Vector2.zero;
				rectTransform.offsetMax = Vector2.zero;
				needlePartyWipeSubtitle = CreateNeedlePartyWipeText(gameObject.transform, "Death Subtitle", "No one is left standing", 40f, FontStyles.Normal, TextAlignmentOptions.Center);
				RectTransform rectTransform2 = needlePartyWipeSubtitle.rectTransform;
				rectTransform2.anchorMin = new Vector2(0.18f, 0.394f);
				rectTransform2.anchorMax = new Vector2(0.82f, 0.45f);
				rectTransform2.offsetMin = Vector2.zero;
				rectTransform2.offsetMax = Vector2.zero;
				GameObject gameObject2 = new GameObject("Respawn Prompt", typeof(RectTransform), typeof(CanvasGroup));
				gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
				RectTransform obj2 = (RectTransform)gameObject2.transform;
				obj2.anchorMin = new Vector2(0.5f, 0.5f);
				obj2.anchorMax = new Vector2(0.5f, 0.5f);
				obj2.pivot = new Vector2(0.5f, 0.5f);
				obj2.anchoredPosition = new Vector2(120f, -243f);
				obj2.sizeDelta = new Vector2(430f, 58f);
				needlePartyWipePromptGroup = gameObject2.GetComponent<CanvasGroup>();
				needlePartyWipePromptGroup.alpha = 0f;
				Image image = CreateNeedlePartyWipeImage(gameObject2.transform, "Input Icon");
				RectTransform rectTransform3 = image.rectTransform;
				rectTransform3.anchorMin = new Vector2(0f, 0.5f);
				rectTransform3.anchorMax = new Vector2(0f, 0.5f);
				rectTransform3.pivot = new Vector2(0f, 0.5f);
				rectTransform3.anchoredPosition = Vector2.zero;
				rectTransform3.sizeDelta = new Vector2(42f, 42f);
				image.preserveAspect = true;
				TMP_Text tMP_Text = CreateNeedlePartyWipeText(gameObject2.transform, "Input Fallback", "LMB", 25f, FontStyles.Bold, TextAlignmentOptions.Center);
				RectTransform rectTransform4 = tMP_Text.rectTransform;
				rectTransform4.anchorMin = new Vector2(0f, 0f);
				rectTransform4.anchorMax = new Vector2(0f, 1f);
				rectTransform4.pivot = new Vector2(0f, 0.5f);
				rectTransform4.anchoredPosition = Vector2.zero;
				rectTransform4.sizeDelta = new Vector2(68f, 0f);
				TMP_Text tMP_Text2 = CreateNeedlePartyWipeText(gameObject2.transform, "Respawn Label", "Respawn", 28f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
				RectTransform rectTransform5 = tMP_Text2.rectTransform;
				rectTransform5.anchorMin = Vector2.zero;
				rectTransform5.anchorMax = Vector2.one;
				rectTransform5.offsetMin = new Vector2(54f, 0f);
				rectTransform5.offsetMax = Vector2.zero;
				needlePartyWipePromptRow = new LookPromptRow
				{
					root = gameObject2,
					iconA = image,
					iconB = null,
					keyText = tMP_Text,
					labelText = tMP_Text2
				};
				gameObject.SetActive(value: false);
			}
		}

		internal static float ResolveDeathTitleScale(float elapsed)
		{
			elapsed = Mathf.Max(0f, elapsed);
			if (elapsed < 0.075f)
			{
				return Mathf.Lerp(0.48f, 1.22f, SmoothStep01(elapsed / 0.075f));
			}
			if (elapsed < 0.22f)
			{
				return Mathf.Lerp(1.22f, 1f, SmoothStep01((elapsed - 0.075f) / 0.145f));
			}
			return 1f;
		}

		private static float SmoothStep01(float value)
		{
			value = Mathf.Clamp01(value);
			return value * value * (3f - 2f * value);
		}

		private void PlayDeathImpactAtListener()
		{
			if (Application.isPlaying)
			{
				Camera main = Camera.main;
				GameplayEventSfx.PlayWorld(GameplaySfxEvent.BodyImpact, (main != null) ? main.transform.position : base.transform.position, UnityEngine.Random.Range(0.88f, 0.98f), 1.35f);
			}
		}

		private void UpdateDeathGrade()
		{
			if (Application.isPlaying)
			{
				bool flag = partyWipeDeathGradeWanted || bannerDeathGradeWanted;
				if (flag && deathGradeVolume == null)
				{
					GameObject gameObject = new GameObject("Local Death Grayscale");
					gameObject.transform.SetParent(base.transform, worldPositionStays: false);
					deathGradeVolume = gameObject.AddComponent<Volume>();
					deathGradeVolume.isGlobal = true;
					deathGradeVolume.priority = 1000f;
					deathGradeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
					deathGradeProfile.name = "Runtime Local Death Grayscale";
					deathGradeProfile.Add<ColorAdjustments>(overrides: true).saturation.Override(-100f);
					deathGradeVolume.profile = deathGradeProfile;
					deathGradeVolume.weight = 0f;
				}
				if (!(deathGradeVolume == null))
				{
					deathGradeVolume.weight = Mathf.MoveTowards(deathGradeVolume.weight, flag ? 1f : 0f, Time.unscaledDeltaTime * (flag ? 5.5f : 4f));
				}
			}
		}

		private void EnsureDownedVignettePresentation()
		{
			if (downedBannerGroup == null)
			{
				return;
			}
			if (downedVignetteImage == null)
			{
				Image[] componentsInChildren = downedBannerGroup.GetComponentsInChildren<Image>(includeInactive: true);
				foreach (Image image in componentsInChildren)
				{
					if (string.Equals(image.name, "Downed Vignette", StringComparison.Ordinal))
					{
						downedVignetteImage = image;
						break;
					}
				}
			}
			if (!(downedVignetteImage == null))
			{
				downedVignetteImage.sprite = EnsureDeathVignetteSprite();
				downedVignetteImage.type = Image.Type.Simple;
				downedVignetteImage.color = Color.black;
			}
		}

		private static Sprite EnsureDeathVignetteSprite()
		{
			if (deathVignetteSprite != null)
			{
				return deathVignetteSprite;
			}
			Texture2D texture2D = new Texture2D(256, 256, TextureFormat.RGBA32, mipChain: false, linear: true)
			{
				name = "Death Edge Vignette",
				filterMode = FilterMode.Bilinear,
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.HideAndDontSave
			};
			Color[] array = new Color[65536];
			for (int i = 0; i < 256; i++)
			{
				float num = Mathf.Abs(((float)i + 0.5f) / 256f * 2f - 1f);
				for (int j = 0; j < 256; j++)
				{
					float num2 = Mathf.Abs(((float)j + 0.5f) / 256f * 2f - 1f);
					float value = Mathf.Sqrt(num2 * num2 + num * num);
					float num3 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 1.08f, value));
					float a = Mathf.Min(0.92f, num3 * 0.92f);
					array[i * 256 + j] = new Color(1f, 1f, 1f, a);
				}
			}
			texture2D.SetPixels(array);
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			deathVignetteSprite = Sprite.Create(texture2D, new Rect(0f, 0f, 256f, 256f), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
			deathVignetteSprite.name = "Death Edge Vignette";
			deathVignetteSprite.hideFlags = HideFlags.HideAndDontSave;
			return deathVignetteSprite;
		}

		private TMP_Text CreateNeedlePartyWipeText(Transform parent, string objectName, string value, float fontSize, FontStyles style, TextAlignmentOptions alignment)
		{
			GameObject obj = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
			obj.transform.SetParent(parent, worldPositionStays: false);
			TMP_Text component = obj.GetComponent<TMP_Text>();
			TMP_FontAsset tMP_FontAsset = ((downedBannerTitle != null) ? downedBannerTitle.font : ((titleText != null) ? titleText.font : null));
			if (tMP_FontAsset != null)
			{
				component.font = tMP_FontAsset;
			}
			component.text = value;
			component.fontSize = fontSize;
			component.fontStyle = style;
			component.alignment = alignment;
			component.color = Color.white;
			component.enableWordWrapping = false;
			component.raycastTarget = false;
			return component;
		}

		private static Image CreateNeedlePartyWipeImage(Transform parent, string objectName)
		{
			GameObject obj = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			obj.transform.SetParent(parent, worldPositionStays: false);
			Image component = obj.GetComponent<Image>();
			component.color = Color.white;
			component.raycastTarget = false;
			return component;
		}

		public void ConfigureDownedBleedBar(Image fill)
		{
			downedBleedFill = fill;
		}

		public void SetDownedBleedBar(float fraction, bool visible)
		{
			if (!(downedBleedFill == null))
			{
				Transform parent = downedBleedFill.transform.parent;
				if (parent != null && parent.gameObject.activeSelf != visible)
				{
					parent.gameObject.SetActive(visible);
				}
				if (visible)
				{
					downedBleedFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
				}
			}
		}

		public void ConfigureHealthBar(Image image)
		{
			healthBarImage = image;
			ApplyHealthBarPresentationFlag();
		}

		private void ApplyHealthBarPresentationFlag()
		{
			if (healthBarImage != null && healthBarImage.gameObject.activeSelf)
			{
				healthBarImage.gameObject.SetActive(value: false);
			}
		}

		public void SetHealthBar(float fraction, bool visible)
		{
			if (healthBarImage == null)
			{
				return;
			}
			if (healthBarImage.gameObject.activeSelf != visible)
			{
				healthBarImage.gameObject.SetActive(visible);
			}
			if (!visible)
			{
				healthBarLastFraction = -1f;
				healthBarFlash = 0f;
				return;
			}
			if (healthBarRuntimeMaterial == null)
			{
				healthBarRuntimeMaterial = new Material(healthBarImage.material);
				healthBarImage.material = healthBarRuntimeMaterial;
			}
			fraction = Mathf.Clamp01(fraction);
			if (healthBarLastFraction >= 0f && fraction < healthBarLastFraction - 0.001f)
			{
				healthBarFlash = 1f;
			}
			healthBarLastFraction = fraction;
			healthBarFlash = Mathf.MoveTowards(healthBarFlash, 0f, Time.unscaledDeltaTime * 2.4f);
			healthBarRuntimeMaterial.SetFloat(HealthFillId, fraction);
			healthBarRuntimeMaterial.SetFloat(HealthFlashId, healthBarFlash);
		}

		private void OnDestroy()
		{
			ReleaseJournalIcons();
			if (healthBarRuntimeMaterial != null)
			{
				UnityEngine.Object.Destroy(healthBarRuntimeMaterial);
			}
			if (microphoneActivitySprite != null)
			{
				UnityEngine.Object.Destroy(microphoneActivitySprite);
			}
			if (microphoneActivityTexture != null)
			{
				UnityEngine.Object.Destroy(microphoneActivityTexture);
			}
			if (saveActivitySprite != null)
			{
				UnityEngine.Object.Destroy(saveActivitySprite);
			}
			if (saveActivityTexture != null)
			{
				UnityEngine.Object.Destroy(saveActivityTexture);
			}
			if (deathGradeProfile != null)
			{
				UnityEngine.Object.Destroy(deathGradeProfile);
			}
		}

		public void ConfigureNowWatching(CanvasGroup group, TMP_Text nameText, TMP_Text subtitleText)
		{
			nowWatchingGroup = group;
			nowWatchingName = nameText;
			GameLocalization.KeepOriginal(nameText);
			nowWatchingSubtitle = subtitleText;
		}

		public void SetNowWatching(float alpha, string targetName, string subtitle)
		{
			if (!(nowWatchingGroup == null))
			{
				bool flag = alpha > 0.001f;
				if (nowWatchingGroup.gameObject.activeSelf != flag)
				{
					nowWatchingGroup.gameObject.SetActive(flag);
				}
				if (flag)
				{
					nowWatchingGroup.alpha = alpha;
					SetText(nowWatchingName, targetName);
					SetText(nowWatchingSubtitle, subtitle);
					bool flag2 = LocalPauseSettingsService.Instance != null && LocalPauseSettingsService.Instance.LastInputWasGamepad;
					SetNowWatchingKeycap("Keycap A", flag2 ? "LB" : "A", flag2);
					SetNowWatchingKeycap("Keycap D", flag2 ? "RB" : "D", flag2);
				}
			}
		}

		private void SetNowWatchingKeycap(string name, string label, bool pad)
		{
			Transform transform = nowWatchingGroup.transform.Find(name);
			if (!(transform == null))
			{
				RectTransform rectTransform = (RectTransform)transform;
				Vector2 vector = new Vector2(pad ? 48f : 36f, 36f);
				if (rectTransform.sizeDelta != vector)
				{
					rectTransform.sizeDelta = vector;
				}
				TMP_Text tMP_Text = transform.Find("Letter")?.GetComponent<TMP_Text>();
				if (!(tMP_Text == null) && !(tMP_Text.text == label))
				{
					GameLocalization.KeepOriginal(tMP_Text);
					tMP_Text.text = label;
					tMP_Text.fontSize = (pad ? 18f : 22f);
				}
			}
		}

		public void SetGameplayHudVisible(bool visible)
		{
			SetGameplayHudVisibility(visible, showCrosshair: true);
		}

		public void SetGameplayHudVisibility(bool visible, bool showCrosshair)
		{
			gameplayHudVisible = visible;
			gameplayCrosshairRequested = showCrosshair;
			if (notifications != null)
			{
				notifications.gameObject.SetActive(visible);
			}
			WorldAnchoredPurchaseLabel.SetGameplayVisibility(visible && activeScreenName == "gameplay");
			if (!hudClustersCached)
			{
				hudClustersCached = true;
				hudTimerCanvas = FindDeepChild(base.transform, "Timer Canvas");
				hudPromptCanvas = FindDeepChild(base.transform, "Prompt Canvas");
				hudCrosshair = FindDeepChild(base.transform, "Crosshair");
			}
			if (!visible)
			{
				GetComponent<ProductionHudFeelPresentation>()?.ResetInteraction();
			}
			if (droppedItemDots == null)
			{
				droppedItemDots = base.gameObject.AddComponent<DroppedItemDots>();
			}
			droppedItemDots.Configure(hudCrosshair, visible && activeScreenName == "gameplay");
			ToggleCluster(hudTimerCanvas, visible);
			ToggleCluster(hudPromptCanvas, visible);
			ToggleCluster(hudCrosshair, visible & showCrosshair);
			if (!visible)
			{
				microphoneTargetAlpha = 0f;
			}
		}

		internal static Sprite RoundedBarSprite()
		{
			if (roundedBarSprite != null)
			{
				return roundedBarSprite;
			}
			Texture2D texture2D = new Texture2D(16, 16, TextureFormat.RGBA32, mipChain: false)
			{
				name = "Rounded HUD bar",
				wrapMode = TextureWrapMode.Clamp,
				filterMode = FilterMode.Bilinear,
				hideFlags = HideFlags.DontSave
			};
			Color32[] array = new Color32[256];
			for (int i = 0; i < 16; i++)
			{
				for (int j = 0; j < 16; j++)
				{
					float num = (float)j + 0.5f - 8f;
					float num2 = (float)i + 0.5f - 8f;
					float num3 = Mathf.Clamp01(8f - Mathf.Sqrt(num * num + num2 * num2) + 0.5f);
					array[i * 16 + j] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)(num3 * 255f));
				}
			}
			texture2D.SetPixels32(array);
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			roundedBarSprite = Sprite.Create(texture2D, new Rect(0f, 0f, 16f, 16f), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, new Vector4(7f, 7f, 7f, 7f));
			roundedBarSprite.name = "Rounded HUD bar";
			return roundedBarSprite;
		}

		private static void MakeRounded(Image bar)
		{
			bar.sprite = RoundedBarSprite();
			bar.type = Image.Type.Sliced;
			bar.pixelsPerUnitMultiplier = 2.5f;
		}

		public void SetJetpackFuel(bool visible, float fraction)
		{
			if (visible && jetpackFuelTrack == null && hudCrosshair != null)
			{
				GameObject gameObject = new GameObject("Jetpack fuel", typeof(RectTransform), typeof(Image));
				gameObject.transform.SetParent(hudCrosshair.parent, worldPositionStays: false);
				jetpackFuelTrack = gameObject.GetComponent<Image>();
				MakeRounded(jetpackFuelTrack);
				jetpackFuelTrack.color = new Color(1f, 1f, 1f, 0.2f);
				jetpackFuelTrack.raycastTarget = false;
				RectTransform rectTransform = jetpackFuelTrack.rectTransform;
				Vector2 anchorMin = (jetpackFuelTrack.rectTransform.anchorMax = new Vector2(0.5f, 0f));
				rectTransform.anchorMin = anchorMin;
				jetpackFuelTrack.rectTransform.sizeDelta = new Vector2(160f, 6f);
				jetpackFuelTrack.rectTransform.anchoredPosition = new Vector2(0f, 120f);
				GameObject gameObject2 = new GameObject("Fuel", typeof(RectTransform), typeof(Image));
				gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
				jetpackFuelFill = gameObject2.GetComponent<Image>();
				MakeRounded(jetpackFuelFill);
				jetpackFuelFill.color = Color.white;
				jetpackFuelFill.raycastTarget = false;
				jetpackFuelFill.rectTransform.anchorMin = Vector2.zero;
				jetpackFuelFill.rectTransform.offsetMin = Vector2.zero;
				jetpackFuelFill.rectTransform.offsetMax = Vector2.zero;
			}
			if (!(jetpackFuelTrack == null))
			{
				jetpackFuelTrack.rectTransform.anchoredPosition = new Vector2(0f, 120f + BottomCentreLift);
				bool flag = visible && gameplayHudVisible && activeScreenName == "gameplay";
				jetpackFuelOpacity = (flag ? Mathf.MoveTowards(jetpackFuelOpacity, (fraction < 0.999f) ? 1f : 0f, Time.unscaledDeltaTime * 3f) : 0f);
				jetpackFuelTrack.gameObject.SetActive(jetpackFuelOpacity > 0f);
				jetpackFuelTrack.color = new Color(1f, 1f, 1f, jetpackFuelOpacity * 0.2f);
				jetpackFuelFill.color = new Color(1f, 1f, 1f, jetpackFuelOpacity);
				jetpackFuelFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
			}
		}

		private void LateUpdate()
		{
			RefreshCleanHud();
			UpdatePillsHudPulse();
			bool flag = gameplayHudVisible && activeScreenName == "gameplay" && hudCrosshair != null;
			float structurePickupProgress = HandheldItemController.StructurePickupProgress;
			if (hudCrosshair != null)
			{
				ToggleCluster(hudCrosshair, flag && gameplayCrosshairRequested && structurePickupProgress <= 0f);
			}
			if (structurePickupProgress > 0f && structurePickupRing == null && hudCrosshair != null)
			{
				GameObject gameObject = new GameObject("Structure pickup progress", typeof(RectTransform));
				gameObject.transform.SetParent(hudCrosshair.parent, worldPositionStays: false);
				RectTransform rectTransform = (RectTransform)gameObject.transform;
				if (hudCrosshair is RectTransform rectTransform2)
				{
					rectTransform.anchorMin = rectTransform2.anchorMin;
					rectTransform.anchorMax = rectTransform2.anchorMax;
					rectTransform.pivot = rectTransform2.pivot;
					rectTransform.anchoredPosition = rectTransform2.anchoredPosition;
				}
				structurePickupRing = gameObject.AddComponent<CanvasCircleGraphic>();
				structurePickupRing.rectTransform.sizeDelta = new Vector2(17f, 17f);
				structurePickupRing.ConfigureRing(0.64f, 48);
				Graphic component = hudCrosshair.GetComponent<Graphic>();
				structurePickupRing.color = ((component != null) ? new Color(component.color.r, component.color.g, component.color.b, 1f) : Color.white);
				structurePickupRing.raycastTarget = false;
			}
			if (structurePickupRing != null)
			{
				structurePickupRing.gameObject.SetActive(flag && structurePickupProgress > 0f);
				structurePickupRing.SetFill(structurePickupProgress);
			}
		}

		private static void ToggleCluster(Transform cluster, bool visible)
		{
			if (cluster != null && cluster.gameObject.activeSelf != visible)
			{
				cluster.gameObject.SetActive(visible);
			}
		}

		private static Transform FindDeepChild(Transform parent, string childName)
		{
			for (int i = 0; i < parent.childCount; i++)
			{
				Transform child = parent.GetChild(i);
				if (child.name == childName)
				{
					return child;
				}
				Transform transform = FindDeepChild(child, childName);
				if (transform != null)
				{
					return transform;
				}
			}
			return null;
		}

		private static void ApplySummaryElement(TMP_Text element, Vector2 basePosition, string value, float alpha, float rise)
		{
			if (!(element == null))
			{
				element.text = value ?? string.Empty;
				Color color = element.color;
				color.a = Mathf.Clamp01(alpha);
				element.color = color;
				element.rectTransform.anchoredPosition = basePosition + new Vector2(0f, 0f - rise);
			}
		}

		public void SetTitle(string value)
		{
			UiTitleCase.Apply(titleText, value);
		}

		public void SetSettingsHeading(string value)
		{
			if (settingsHeadingText == null && settingsScreen != null)
			{
				settingsHeadingText = settingsScreen.transform.Find("Design Frame/Settings Title")?.GetComponent<TMP_Text>();
			}
			if (settingsHeadingText != null)
			{
				// Reserve the space occupied by the first settings tab for every locale.
				if (buttonLookup.TryGetValue("settings_general", out var general) && general.button)
				{
					var title = settingsHeadingText.rectTransform;
					var tab = (RectTransform)general.button.transform;
					var tabLeft = tab.TransformPoint(new Vector3(tab.rect.xMin, tab.rect.center.y));
					float rightEdge = title.InverseTransformPoint(tabLeft).x - 12f;
					var margin = settingsHeadingText.margin;
					margin.z = Mathf.Clamp(title.rect.xMax - rightEdge, 0f, title.rect.width * .8f);
					settingsHeadingText.margin = margin;
					settingsHeadingText.enableAutoSizing = true;
				}
				UiTitleCase.Apply(settingsHeadingText, value);
			}
		}

		public void SetStatus(string value)
		{
			SetText(statusText, value);
		}

		public void SetLobbyList(string value)
		{
			SetText(lobbyListText, value);
		}

		public void SetTimer(string value)
		{
			HideGameplayTimer();
		}

		private void HideGameplayTimer()
		{
			if (timerText == null)
			{
				return;
			}
			if (timerText.gameObject.activeSelf)
			{
				timerText.gameObject.SetActive(value: false);
			}
			Transform parent = timerText.transform.parent;
			if (!(parent == null))
			{
				Transform transform = parent.Find("Timer Icon");
				Transform transform2 = parent.Find("Timer Border");
				if (transform != null && transform.gameObject.activeSelf)
				{
					transform.gameObject.SetActive(value: false);
				}
				if (transform2 != null && transform2.gameObject.activeSelf)
				{
					transform2.gameObject.SetActive(value: false);
				}
			}
		}

		public void EnsureCounterBorders()
		{
			Transform transform = ((timerText != null) ? timerText.transform.parent : null);
			if (transform == null)
			{
				return;
			}
			if (AddCounterBorder(transform, "Timer Border", "CounterBorder", new Vector2(18f, -14f), new Vector2(180.45f, 54.9f)))
			{
				SetCounterTextRect(timerText, new Vector2(54f, -41.45f), new Vector2(128f, 34f), 16f, 24f);
				if (transform.Find("Timer Icon") is RectTransform rectTransform)
				{
					rectTransform.anchoredPosition = new Vector2(36f, -41.45f);
					rectTransform.localScale = Vector3.one * 0.75f;
				}
			}
			if (textLookup.TryGetValue("hud_money", out var value) && value != null && AddCounterBorder(transform, "Money Border", "CounterBorder", new Vector2(18f, -72f), new Vector2(160.875f, 58.5f)))
			{
				SetCounterTextRect(value, new Vector2(34f, -101.25f), new Vector2(128f, 38f), 14f, 28f);
			}
			if (transform.name != "Money and timer counters")
			{
				RectTransform rectTransform2 = (RectTransform)new GameObject("Money and timer counters", typeof(RectTransform))
				{
					layer = transform.gameObject.layer
				}.transform;
				rectTransform2.SetParent(transform, worldPositionStays: false);
				rectTransform2.anchorMin = Vector2.zero;
				rectTransform2.anchorMax = Vector2.one;
				rectTransform2.pivot = new Vector2(0f, 1f);
				Vector2 offsetMin = (rectTransform2.offsetMax = Vector2.zero);
				rectTransform2.offsetMin = offsetMin;
				string[] array = new string[3] { "Money Border", "Timer Border", "Timer Icon" };
				foreach (string n in array)
				{
					Transform transform2 = transform.Find(n);
					if (transform2 != null)
					{
						transform2.SetParent(rectTransform2, worldPositionStays: false);
					}
				}
				timerText.transform.SetParent(rectTransform2, worldPositionStays: false);
				if (value != null)
				{
					value.transform.SetParent(rectTransform2, worldPositionStays: false);
				}
				transform = rectTransform2;
			}
			transform.localScale = Vector3.one * 0.8f;
			if (transform is RectTransform rectTransform3)
			{
				Transform transform3 = FindDeepChild(base.transform, "Timer Canvas");
				if (transform3 != null && rectTransform3.parent != transform3)
				{
					rectTransform3.SetParent(transform3, worldPositionStays: false);
				}
				Vector2 offsetMin = (rectTransform3.anchorMax = new Vector2(0f, 0f));
				rectTransform3.anchorMin = offsetMin;
				rectTransform3.pivot = new Vector2(0f, 1f);
				rectTransform3.sizeDelta = new Vector2(210f, 145f);
				rectTransform3.anchoredPosition = new Vector2(0f, 118f);
			}
			EnsureSessionHayCounter(transform, value);
			HudOutline.Text(timerText);
			HudOutline.Text(sessionHayText);
			PlainTextOutline.ApplyWidthInUnits(value, new Color(0.035f, 0.19f, 0.045f, 1f), 1.6f);
			HideGameplayTimer();
		}

		private static bool AddCounterBorder(Transform parent, string objectName, string resource, Vector2 position, Vector2 size)
		{
			Sprite sprite = global::RecoveryArt.LoadSprite("NeedleInAHaystack/UI/" + resource);
			if (sprite == null)
			{
				return false;
			}
			Transform transform = parent.Find(objectName);
			if (transform != null)
			{
				transform.SetAsFirstSibling();
				if (transform.TryGetComponent<Image>(out var component))
				{
					component.sprite = sprite;
					component.preserveAspect = false;
				}
				return false;
			}
			GameObject obj = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			obj.layer = parent.gameObject.layer;
			obj.transform.SetParent(parent, worldPositionStays: false);
			Image component2 = obj.GetComponent<Image>();
			component2.sprite = sprite;
			component2.color = Color.white;
			component2.type = Image.Type.Simple;
			component2.preserveAspect = false;
			component2.raycastTarget = false;
			RectTransform rectTransform = component2.rectTransform;
			Vector2 vector = (rectTransform.pivot = new Vector2(0f, 1f));
			Vector2 anchorMin = (rectTransform.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			rectTransform.anchoredPosition = position;
			rectTransform.sizeDelta = size;
			rectTransform.SetAsFirstSibling();
			return true;
		}

		private static void SetCounterTextRect(TMP_Text text, Vector2 position, Vector2 size, float minimum, float maximum)
		{
			text.rectTransform.anchoredPosition = position;
			text.rectTransform.sizeDelta = size;
			text.enableAutoSizing = true;
			text.fontSizeMin = minimum;
			text.fontSizeMax = maximum;
		}

		public void SetInteractionPrompt(string value)
		{
			if (value == null)
			{
				value = string.Empty;
			}
			if (interactionPromptText == null)
			{
				return;
			}
			if (!Application.isPlaying || !base.isActiveAndEnabled || (!string.IsNullOrEmpty(interactionPromptTarget) && !string.IsNullOrEmpty(value)))
			{
				interactionPromptTarget = value;
				interactionPromptFrom = value;
				interactionPromptTo = value;
				interactionPromptTransitionStartedAt = -1f;
				SetText(interactionPromptText, value);
				interactionPromptText.alpha = (string.IsNullOrEmpty(value) ? 0f : 1f);
			}
			else if (!string.Equals(interactionPromptTarget, value, StringComparison.Ordinal))
			{
				interactionPromptTarget = value;
				interactionPromptFrom = interactionPromptText.text ?? string.Empty;
				interactionPromptTo = value;
				interactionPromptStartAlpha = interactionPromptText.alpha;
				interactionPromptTransitionStartedAt = Time.unscaledTime;
				if (string.IsNullOrEmpty(interactionPromptFrom) && !string.IsNullOrEmpty(value))
				{
					SetText(interactionPromptText, value);
					interactionPromptText.alpha = 0f;
					interactionPromptStartAlpha = 0f;
				}
			}
		}

		public void SetResult(string title, string body)
		{
			UiTitleCase.Apply(resultTitleText, title);
			SetText(resultBodyText, body);
		}

		public void SetNamedText(string id, string value)
		{
			if (!string.IsNullOrEmpty(id) && textLookup.TryGetValue(id, out var value2))
			{
				if (id == "confirm_message")
				{
					// FitConfirmMessage measures the text immediately, before the next UI language refresh.
					var font = GameUiTypography.MainFont;
					if (font != null && value2.font != font)
						value2.font = font;
				}
				if (id == "general_language" || id == "now_watching_name")
				{
					GameLocalization.KeepOriginal(value2);
				}
				switch (id)
				{
				case "new_game_level":
				case "load_info_map":
				case "van_job":
					UiTitleCase.Apply(value2, value);
					break;
				default:
					SetText(value2, value);
					break;
				}
				if (id == "leaderboard_rows")
				{
					ResizeLeaderboardRows(value2);
				}
			}
		}

		private void EnsureLeaderboardRowsScroll()
		{
			if (!Application.isPlaying || leaderboardRowsScroll != null || !textLookup.TryGetValue("leaderboard_rows", out var value) || value == null)
			{
				return;
			}
			RectTransform rectTransform = value.rectTransform;
			if (rectTransform.parent != null && rectTransform.parent.TryGetComponent<ScrollRect>(out var component))
			{
				leaderboardRowsScroll = component;
				EnsureLeaderboardScrollbar();
				ResizeLeaderboardRows(value);
				return;
			}
			Transform parent = rectTransform.parent;
			if (!(parent == null))
			{
				GameObject gameObject = new GameObject("Leaderboard Top 100 Scroll", typeof(RectTransform), typeof(RectMask2D), typeof(ScrollRect));
				RectTransform component2 = gameObject.GetComponent<RectTransform>();
				component2.SetParent(parent, worldPositionStays: false);
				component2.anchorMin = rectTransform.anchorMin;
				component2.anchorMax = rectTransform.anchorMax;
				component2.pivot = rectTransform.pivot;
				component2.anchoredPosition = rectTransform.anchoredPosition;
				component2.sizeDelta = rectTransform.sizeDelta;
				component2.localRotation = Quaternion.identity;
				component2.localScale = Vector3.one;
				component2.SetSiblingIndex(rectTransform.GetSiblingIndex());
				rectTransform.SetParent(component2, worldPositionStays: false);
				rectTransform.anchorMin = new Vector2(0f, 1f);
				rectTransform.anchorMax = new Vector2(1f, 1f);
				rectTransform.pivot = new Vector2(0.5f, 1f);
				rectTransform.anchoredPosition = Vector2.zero;
				rectTransform.sizeDelta = new Vector2(0f, Mathf.Max(500f, rectTransform.sizeDelta.y));
				leaderboardRowsScroll = gameObject.GetComponent<ScrollRect>();
				leaderboardRowsScroll.content = rectTransform;
				leaderboardRowsScroll.viewport = component2;
				leaderboardRowsScroll.horizontal = false;
				leaderboardRowsScroll.vertical = true;
				leaderboardRowsScroll.movementType = ScrollRect.MovementType.Clamped;
				leaderboardRowsScroll.inertia = true;
				leaderboardRowsScroll.scrollSensitivity = 42f;
				leaderboardRowsScroll.verticalNormalizedPosition = 1f;
				EnsureLeaderboardScrollbar();
				ResizeLeaderboardRows(value);
			}
		}

		private void EnsureLeaderboardScrollbar()
		{
			EnsureVerticalScrollbar(leaderboardRowsScroll);
		}

		private static void EnsureVerticalScrollbar(ScrollRect scroll)
		{
			if (scroll == null)
			{
				return;
			}
			RectTransform viewport = scroll.viewport;
			if (viewport != null)
			{
				Graphic graphic = viewport.GetComponent<Graphic>();
				if (graphic == null)
				{
					graphic = viewport.gameObject.AddComponent<Image>();
					graphic.color = Color.clear;
				}
				graphic.raycastTarget = true;
			}
			if (!(scroll.verticalScrollbar != null))
			{
				GameObject gameObject = new GameObject("Vertical Scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
				RectTransform rectTransform = (RectTransform)gameObject.transform;
				rectTransform.SetParent(scroll.transform, worldPositionStays: false);
				rectTransform.anchorMin = new Vector2(1f, 0f);
				rectTransform.anchorMax = Vector2.one;
				rectTransform.offsetMin = new Vector2(-8f, 0f);
				rectTransform.offsetMax = Vector2.zero;
				gameObject.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.1f);
				GameObject obj = new GameObject("Handle", typeof(RectTransform), typeof(Image));
				RectTransform rectTransform2 = (RectTransform)obj.transform;
				rectTransform2.SetParent(rectTransform, worldPositionStays: false);
				rectTransform2.anchorMin = Vector2.zero;
				rectTransform2.anchorMax = Vector2.one;
				Vector2 offsetMin = (rectTransform2.offsetMax = Vector2.zero);
				rectTransform2.offsetMin = offsetMin;
				Image component = obj.GetComponent<Image>();
				component.color = new Color(0.9f, 0.85f, 0.78f, 0.85f);
				Scrollbar component2 = gameObject.GetComponent<Scrollbar>();
				component2.handleRect = rectTransform2;
				component2.targetGraphic = component;
				component2.direction = Scrollbar.Direction.BottomToTop;
				scroll.verticalScrollbar = component2;
				scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
				scroll.content.sizeDelta = new Vector2(-22f, scroll.content.sizeDelta.y);
			}
		}

		private void ResizeLeaderboardRows(TMP_Text rows)
		{
			if (!(rows == null) && !(leaderboardRowsScroll == null))
			{
				rows.ForceMeshUpdate();
				RectTransform rectTransform = rows.rectTransform;
				RectTransform viewport = leaderboardRowsScroll.viewport;
				float a = ((viewport != null) ? viewport.rect.height : 500f);
				rectTransform.sizeDelta = new Vector2(y: Mathf.Max(a, rows.preferredHeight + 12f), x: rectTransform.sizeDelta.x);
			}
		}

		public void PlaySettingsDirection(string id, int direction)
		{
			if (!string.IsNullOrEmpty(id) && settingsRowLookup.TryGetValue(id, out var value) && !(value?.value == null))
			{
				if (!settingsDirectionPulses.TryGetValue(id, out var value2))
				{
					RectTransform rectTransform = value.value.rectTransform;
					value2 = new SettingsDirectionPulse
					{
						ValueRect = rectTransform,
						BasePosition = rectTransform.anchoredPosition,
						BaseScale = rectTransform.localScale
					};
					settingsDirectionPulses.Add(id, value2);
					settingsDirectionPulseKeys.Add(id);
				}
				value2.Direction = ((direction >= 0) ? 1 : (-1));
				value2.StartedAt = Time.unscaledTime;
			}
		}

		public void PlayMoneyIncreaseAnimation()
		{
			if (textLookup.TryGetValue("hud_money", out var value) && !(value == null) && !BigMoneyPulseActive)
			{
				RectTransform rectTransform = value.rectTransform;
				if (animatedMoneyRect != rectTransform || moneyAnimationStartedAt < 0f)
				{
					animatedMoneyRect = rectTransform;
					animatedMoneyBasePosition = rectTransform.anchoredPosition;
					animatedMoneyBaseScale = rectTransform.localScale;
				}
				moneyAnimationStartedAt = -1f;
				EnsureFeelPresentation().PlayMoneyIncrease(rectTransform);
			}
		}

		public void PlayMoneyDecreaseAnimation()
		{
			if (textLookup.TryGetValue("hud_money", out var value) && !(value == null))
			{
				RectTransform rectTransform = value.rectTransform;
				if (animatedMoneyRect != rectTransform || moneyAnimationStartedAt < 0f)
				{
					animatedMoneyRect = rectTransform;
					animatedMoneyBasePosition = rectTransform.anchoredPosition;
					animatedMoneyBaseScale = rectTransform.localScale;
				}
				moneyAnimationStartedAt = -1f;
				EnsureFeelPresentation().PlayMoneyDecrease(rectTransform);
			}
		}

		public void PlayInteractionConfirmation(bool accepted)
		{
			if (hudCrosshair == null)
			{
				hudCrosshair = FindDeepChild(base.transform, "Crosshair");
			}
			if (hudCrosshair != null)
			{
				EnsureFeelPresentation().PlayInteraction(hudCrosshair, accepted);
			}
		}

		private ProductionHudFeelPresentation EnsureFeelPresentation()
		{
			ProductionHudFeelPresentation productionHudFeelPresentation = GetComponent<ProductionHudFeelPresentation>();
			if (productionHudFeelPresentation == null)
			{
				productionHudFeelPresentation = base.gameObject.AddComponent<ProductionHudFeelPresentation>();
			}
			return productionHudFeelPresentation;
		}

		public void SetMicrophoneActivity(bool detected, float level)
		{
            microphoneTargetAlpha = 0f; microphoneTargetLevel = 0f;
		}

		public void SetSaveActivity(bool active)
		{
			EnsureSaveActivityIcon();
			saveActivityTargetAlpha = ((active && gameplayHudVisible) ? 1f : 0f);
		}

		private void EnsureSaveActivityIcon()
		{
			if (!(saveActivityGroup != null))
			{
				Transform parent = ((gameplayScreen != null) ? gameplayScreen.transform : base.transform);
				GameObject gameObject = new GameObject("Save Activity", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
				gameObject.transform.SetParent(parent, worldPositionStays: false);
				saveActivityRect = (RectTransform)gameObject.transform;
				RectTransform rectTransform = saveActivityRect;
				Vector2 anchorMin = (saveActivityRect.anchorMax = Vector2.one);
				rectTransform.anchorMin = anchorMin;
				saveActivityRect.pivot = Vector2.one;
				saveActivityRect.anchoredPosition = new Vector2(-22f, -22f);
				saveActivityRect.sizeDelta = new Vector2(30f, 30f);
				saveActivityGroup = gameObject.GetComponent<CanvasGroup>();
				saveActivityGroup.alpha = 0f;
				saveActivityGroup.interactable = false;
				saveActivityGroup.blocksRaycasts = false;
				saveActivityImage = gameObject.GetComponent<Image>();
				saveActivityImage.raycastTarget = false;
				saveActivityImage.preserveAspect = true;
				saveActivityTexture = BuildSaveActivityTexture();
				saveActivitySprite = Sprite.Create(saveActivityTexture, new Rect(0f, 0f, saveActivityTexture.width, saveActivityTexture.height), new Vector2(0.5f, 0.5f), 32f);
				saveActivitySprite.name = "Saving Needle And Hay";
				saveActivityImage.sprite = saveActivitySprite;
			}
		}

		private static Texture2D BuildSaveActivityTexture()
		{
			Texture2D obj = new Texture2D(32, 32, TextureFormat.RGBA32, mipChain: false)
			{
				name = "Saving Needle And Hay",
				filterMode = FilterMode.Bilinear,
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.HideAndDontSave
			};
			Color32[] array = new Color32[1024];
			Color32 color = new Color32(232, 151, 48, 240);
			Color32 color2 = new Color32(224, 232, 231, byte.MaxValue);
			DrawIconLine(array, 32, 6, 24, 20, 8, 2, color);
			DrawIconLine(array, 32, 11, 26, 25, 10, 2, color);
			DrawIconLine(array, 32, 4, 18, 18, 5, 1, color);
			DrawIconLine(array, 32, 8, 8, 25, 25, 1, color2);
			obj.SetPixels32(array);
			obj.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			return obj;
		}

		private static void DrawIconLine(Color32[] pixels, int size, int x0, int y0, int x1, int y1, int radius, Color32 color)
		{
			int num = Mathf.Abs(x1 - x0);
			int num2 = ((x0 < x1) ? 1 : (-1));
			int num3 = -Mathf.Abs(y1 - y0);
			int num4 = ((y0 < y1) ? 1 : (-1));
			int num5 = num + num3;
			while (true)
			{
				for (int i = -radius; i <= radius; i++)
				{
					for (int j = -radius; j <= radius; j++)
					{
						int num6 = x0 + j;
						int num7 = y0 + i;
						if (num6 >= 0 && num6 < size && num7 >= 0 && num7 < size)
						{
							pixels[num7 * size + num6] = color;
						}
					}
				}
				if (x0 != x1 || y0 != y1)
				{
					int num8 = num5 * 2;
					if (num8 >= num3)
					{
						num5 += num3;
						x0 += num2;
					}
					if (num8 <= num)
					{
						num5 += num;
						y0 += num4;
					}
					continue;
				}
				break;
			}
		}

		private void EnsureMicrophoneActivityIcon()
		{
			if (!(microphoneActivityGroup != null))
			{
				Transform parent = ((gameplayScreen != null) ? gameplayScreen.transform : base.transform);
				GameObject gameObject = new GameObject("Microphone Activity", typeof(RectTransform), typeof(CanvasGroup));
				gameObject.transform.SetParent(parent, worldPositionStays: false);
				microphoneActivityRect = (RectTransform)gameObject.transform;
				RectTransform rectTransform = microphoneActivityRect;
				Vector2 anchorMin = (microphoneActivityRect.anchorMax = Vector2.zero);
				rectTransform.anchorMin = anchorMin;
				microphoneActivityRect.pivot = Vector2.zero;
				microphoneActivityRect.anchoredPosition = new Vector2(28f, 28f);
				microphoneActivityRect.sizeDelta = new Vector2(38f, 38f);
				microphoneActivityGroup = gameObject.GetComponent<CanvasGroup>();
				microphoneActivityGroup.alpha = 0f;
				microphoneActivityGroup.interactable = false;
				microphoneActivityGroup.blocksRaycasts = false;
				GameObject gameObject2 = new GameObject("Mic Icon", typeof(RectTransform), typeof(Image));
				gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
				RectTransform obj = (RectTransform)gameObject2.transform;
				obj.anchorMin = Vector2.zero;
				obj.anchorMax = Vector2.one;
				anchorMin = (obj.offsetMax = Vector2.zero);
				obj.offsetMin = anchorMin;
				microphoneActivityImage = gameObject2.GetComponent<Image>();
				microphoneActivitySprite = BuildMicrophoneActivitySprite(out microphoneActivityTexture);
				microphoneActivityImage.sprite = microphoneActivitySprite;
				microphoneActivityImage.color = new Color(0.9f, 1f, 0.89f, 1f);
				microphoneActivityImage.preserveAspect = true;
				microphoneActivityImage.raycastTarget = false;
			}
		}

		private static Sprite BuildMicrophoneActivitySprite(out Texture2D texture)
		{
			Color32[] array = new Color32[4096];
			Color32 color = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue);
			for (int i = 0; i < 64; i++)
			{
				for (int j = 0; j < 64; j++)
				{
					float num = (float)j + 0.5f;
					float num2 = (float)i + 0.5f;
					float num3 = Mathf.Clamp(num2, 29f, 43f);
					bool flag = new Vector2(num - 32f, num2 - num3).sqrMagnitude <= 56.25f;
					float num4 = Mathf.Abs(Vector2.Distance(new Vector2(num, num2), new Vector2(32f, 30f)) - 15f);
					bool flag2 = num2 <= 31f && num4 <= 2.2f;
					bool flag3 = (Mathf.Abs(num - 17f) <= 2.2f || Mathf.Abs(num - 47f) <= 2.2f) && num2 >= 29f && num2 <= 39f;
					bool flag4 = Mathf.Abs(num - 32f) <= 2.1f && num2 >= 10f && num2 <= 17f;
					bool flag5 = num2 >= 8f && num2 <= 12f && num >= 23f && num <= 41f;
					array[i * 64 + j] = ((flag | flag2 | flag3 | flag4 | flag5) ? color : default(Color32));
				}
			}
			texture = new Texture2D(64, 64, TextureFormat.RGBA32, mipChain: false)
			{
				name = "Microphone Activity Icon",
				filterMode = FilterMode.Bilinear,
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.HideAndDontSave
			};
			texture.SetPixels32(array);
			texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, 64f, 64f), new Vector2(0.5f, 0.5f), 64f);
			sprite.name = "Microphone Activity Icon";
			sprite.hideFlags = HideFlags.HideAndDontSave;
			return sprite;
		}

		public void SetVanProductCard(int index, Sprite thumbnailSprite, string productName, string category, string description, string price, string availability, int quantity, bool canAdd, bool canRemove, bool visible)
		{
			if (vanProductCards == null || index < 0 || index >= vanProductCards.Length)
			{
				return;
			}
			VanProductCard vanProductCard = vanProductCards[index];
			if (vanProductCard == null || vanProductCard.root == null)
			{
				return;
			}
			if (vanProductCard.root.activeSelf != visible)
			{
				vanProductCard.root.SetActive(visible);
			}
			if (!visible)
			{
				return;
			}
			if (vanProductCard.thumbnail != null)
			{
				if (vanProductCard.thumbnail.sprite != thumbnailSprite)
				{
					vanProductCard.thumbnail.sprite = thumbnailSprite;
				}
				vanProductCard.thumbnail.color = ((thumbnailSprite != null) ? Color.white : new Color(0.075f, 0.11f, 0.14f, 1f));
				vanProductCard.thumbnail.preserveAspect = true;
			}
			SetElementActive(vanProductCard.thumbnailPlaceholder, thumbnailSprite == null);
			UiTitleCase.Apply(vanProductCard.productName, productName);
			UiTitleCase.Apply(vanProductCard.category, category);
			SetText(vanProductCard.description, description);
			SetText(vanProductCard.price, price);
			SetText(vanProductCard.availability, availability);
			SetText(vanProductCard.quantity, Mathf.Max(0, quantity).ToString());
			SetButton($"van_product_{index}", "+", canAdd);
			SetButton($"van_product_remove_{index}", "-", canRemove);
		}

		public void SetVanCatalogVisibleCount(int visibleCount)
		{
			if (vanProductCards == null || vanProductCards.Length == 0)
			{
				return;
			}
			VanProductCard vanProductCard = vanProductCards[0];
			if (vanProductCard == null || vanProductCard.root == null)
			{
				return;
			}
			RectTransform rectTransform = vanProductCard.root.transform.parent as RectTransform;
			if (!(rectTransform == null))
			{
				float num = (float)Mathf.Max(1, Mathf.CeilToInt((float)Mathf.Max(1, visibleCount) / 2f)) * 132f + 12f;
				Vector2 sizeDelta = rectTransform.sizeDelta;
				if (!Mathf.Approximately(sizeDelta.y, num))
				{
					rectTransform.sizeDelta = new Vector2(sizeDelta.x, num);
				}
				ScrollRect componentInParent = rectTransform.GetComponentInParent<ScrollRect>();
				if (componentInParent != null)
				{
					componentInParent.verticalNormalizedPosition = Mathf.Clamp01(componentInParent.verticalNormalizedPosition);
				}
			}
		}

		public void ResetVanCatalogScroll()
		{
			if (vanProductCards == null || vanProductCards.Length == 0)
			{
				return;
			}
			VanProductCard vanProductCard = vanProductCards[0];
			if (vanProductCard != null && !(vanProductCard.root == null))
			{
				RectTransform rectTransform = vanProductCard.root.transform.parent as RectTransform;
				ScrollRect scrollRect = ((rectTransform != null) ? rectTransform.GetComponentInParent<ScrollRect>() : null);
				if (scrollRect != null)
				{
					scrollRect.verticalNormalizedPosition = 1f;
				}
			}
		}

		public void Bind(string id, UnityAction action)
		{
			if (buttonLookup.TryGetValue(id, out var value) && !(value.button == null))
			{
				value.button.onClick.RemoveAllListeners();
				if (action != null)
				{
					value.button.onClick.AddListener(action);
				}
			}
		}

		public void EnsureControllerSelection()
		{
			ControllerMenuFocus.EnsureSelection();
		}

        public void SimplifyCampaignMenu()
		{
			if (!mainMenuScreen || !buttonLookup.TryGetValue("create", out var start) || !buttonLookup.TryGetValue("load", out var resume)) return;
			foreach (var button in mainMenuScreen.GetComponentsInChildren<Button>(true))
				if (button != start.button && button != resume.button
					&& (!buttonLookup.TryGetValue("settings", out var settings) || button != settings.button)
					&& (!buttonLookup.TryGetValue("main_journal", out var journal) || button != journal.button)
					&& (!buttonLookup.TryGetValue("quit", out var quit) || button != quit.button)) button.gameObject.SetActive(false);
		}

		public void SetButton(string id, string label, bool interactable = true, bool visible = true)
		{
			if (id == "pause_streamer" || id == "new_game_settings" || id == "load_game_settings")
			{
				visible = false;
				interactable = false;
			}
			if (mainMenuScreen && buttonLookup.TryGetValue(id, out var mainRow) && mainRow.button
				&& mainRow.button.transform.IsChildOf(mainMenuScreen.transform) && id != "create" && id != "load" && id != "settings" && id != "main_journal" && id != "quit")
			{
				visible = false;
				interactable = false;
			}
			if (id == "settings" || id == "main_journal" || id == "quit")
			{
				if (buttonLookup.TryGetValue("create", out var first) && buttonLookup.TryGetValue("load", out var second)
					&& buttonLookup.TryGetValue(id, out var row) && first.button && second.button && row.button
					&& row.button.transform.IsChildOf(mainMenuScreen.transform))
				{
					var a = first.button.transform as RectTransform;
					var b = second.button.transform as RectTransform;
					var r = row.button.transform as RectTransform;
					if (a && b && r) r.anchoredPosition = a.anchoredPosition + (b.anchoredPosition - a.anchoredPosition) * (id == "settings" ? 2 : id == "main_journal" ? 3 : 4);
				}
			}
			if (buttonLookup.TryGetValue(id, out var value) && !(value.button == null))
			{
				value.button.gameObject.SetActive(visible);
				if (mainMenuScreen && value.button.transform.IsChildOf(mainMenuScreen.transform)
					&& (id == "create" || id == "load" || id == "settings" || id == "main_journal" || id == "quit"))
				{
					var menuRow = value.button.transform as RectTransform;
					if (menuRow)
					{
						if (!menuRow.GetComponent<RecoveryMenuScreenPosition>()) menuRow.gameObject.AddComponent<RecoveryMenuScreenPosition>();
					}
				}
				value.button.interactable = interactable;
				if (id.StartsWith("pause_", StringComparison.Ordinal))
				{
					HudOutline.Text(value.label);
				}
				if (UiTitleCase.IsActionButton(id))
				{
					UiTitleCase.Apply(value.label, label);
				}
				else
				{
					SetText(value.label, label);
				}
			}
		}

		public void SetButtonSelected(string id, bool selected)
		{
			if (!string.IsNullOrEmpty(id) && buttonLookup.TryGetValue(id, out var value) && !(value?.button == null))
			{
				SetSelectedFill(value.button, value.label, selected);
			}
		}

		public void SetControlsSubtabsVisible(bool visible)
		{
			if (buttonLookup.TryGetValue("settings_controls_keyboard", out var value) && !(value?.button == null))
			{
				Transform parent = value.button.transform.parent;
				if (parent != null && parent.gameObject.activeSelf != visible)
				{
					parent.gameObject.SetActive(visible);
				}
			}
		}

		public void SetSteamOnlyNetworking(bool steamOnly)
		{
		}

		public void SetSettingsRow(string id, string label, string value, bool interactable = true, bool visible = true)
		{
			if (string.IsNullOrEmpty(id) || !settingsRowLookup.TryGetValue(id, out var value2) || value2 == null)
			{
				return;
			}
			if (value2.root != null && value2.root.activeSelf != visible)
			{
				value2.root.SetActive(visible);
				RefreshRowDividers();
			}
			if (!visible)
			{
				return;
			}
			UiTitleCase.Apply(value2.label, label);
			SetText(value2.value, value);
			if (value2.control == null)
			{
				return;
			}
			if (value2.control.interactable != interactable)
			{
				value2.control.interactable = interactable;
			}
			if (value2.control.targetGraphic != null && value2.control.targetGraphic.TryGetComponent<CanvasGroup>(out var component))
			{
				float num = (interactable ? 1f : PillDisabled.a);
				if (!Mathf.Approximately(component.alpha, num))
				{
					component.alpha = num;
				}
			}
		}

		public void SetSettingsBindingIcon(string id, string token)
		{
			if (!settingsRowLookup.TryGetValue(id, out var value) || value?.value == null || value.control == null || !value.root.activeInHierarchy)
			{
				return;
			}
			bool flag = TryResolveInputPrompt(token, out var sprite, out var _);
			if (!bindingIcons.TryGetValue(id, out var value2) & flag)
			{
				GameObject obj = new GameObject("Input icon", typeof(RectTransform), typeof(Image));
				obj.transform.SetParent(value.value.transform.parent, worldPositionStays: false);
				value2 = obj.GetComponent<Image>();
				value2.raycastTarget = false;
				value2.preserveAspect = true;
				RectTransform obj2 = (RectTransform)obj.transform;
				Vector2 anchorMin = (obj2.anchorMax = new Vector2(0.5f, 0.5f));
				obj2.anchorMin = anchorMin;
				obj2.sizeDelta = new Vector2(76f, 30f);
				obj2.anchoredPosition = value.value.rectTransform.anchoredPosition;
				bindingIcons[id] = value2;
			}
			if (value2 != null)
			{
				value2.gameObject.SetActive(flag);
				if (flag)
				{
					value2.sprite = sprite;
					value2.color = Color.white;
				}
			}
			if (value.value.gameObject.activeSelf == flag)
			{
				value.value.gameObject.SetActive(!flag);
			}
		}

		public void SetTabActive(string id, bool active)
		{
			if (string.IsNullOrEmpty(id) || !buttonLookup.TryGetValue(id, out var value))
			{
				return;
			}
			SetTabTint(value.button, active);
			Color color = (active ? TabActiveText : TabInactiveText);
			if (value.label != null && value.label.color != color)
			{
				value.label.color = color;
			}
			if (!active || !id.StartsWith("settings_", StringComparison.Ordinal))
			{
				return;
			}
			bool flag = id.StartsWith("settings_controls_", StringComparison.Ordinal);
			if (!string.Equals(flag ? activeControlsTabId : activeSettingsTabId, id, StringComparison.Ordinal))
			{
				if (flag)
				{
					activeControlsTabId = id;
				}
				else
				{
					activeSettingsTabId = id;
				}
				if (settingsRowScroll != null)
				{
					settingsRowScroll.verticalNormalizedPosition = 1f;
				}
			}
		}

		public void SetSettingsBody(string value)
		{
			SetText(settingsBodyText, value);
		}

		public bool TryGetSettingsRow(string id, out SettingsRow row)
		{
			row = null;
			if (!string.IsNullOrEmpty(id) && settingsRowLookup.TryGetValue(id, out row))
			{
				return row != null;
			}
			return false;
		}

		public void SetSettingsSlider(string id, float value, string display)
		{
			if (TryGetSettingsRow(id, out var row))
			{
				if (row.slider != null && !Mathf.Approximately(row.slider.value, value))
				{
					row.slider.SetValueWithoutNotify(value);
				}
				if (row.input != null && !row.input.isFocused && row.input.text != display)
				{
					row.input.SetTextWithoutNotify(display ?? string.Empty);
				}
			}
		}

		public void ApplyTitleCapitalization()
		{
			TMP_Text[] componentsInChildren = GetComponentsInChildren<TMP_Text>(includeInactive: true);
			foreach (TMP_Text tMP_Text in componentsInChildren)
			{
				if (UiTitleCase.IsAuthoredTitle(tMP_Text.name) && tMP_Text.GetComponentInParent<TMP_InputField>() == null)
				{
					UiTitleCase.Apply(tMP_Text, tMP_Text.text);
				}
			}
			if (buttons != null)
			{
				NamedButton[] array = buttons;
				foreach (NamedButton namedButton in array)
				{
					if (namedButton?.label != null && UiTitleCase.IsActionButton(namedButton.id))
					{
						UiTitleCase.Apply(namedButton.label, namedButton.label.text);
					}
				}
			}
			if (settingsRows == null)
			{
				return;
			}
			SettingsRow[] array2 = settingsRows;
			foreach (SettingsRow settingsRow in array2)
			{
				if (settingsRow?.label != null)
				{
					UiTitleCase.Apply(settingsRow.label, settingsRow.label.text);
				}
			}
		}

		private void RebuildLookup()
		{
			buttonLookup.Clear();
			if (buttons != null)
			{
				for (int i = 0; i < buttons.Length; i++)
				{
					NamedButton namedButton = buttons[i];
					if (namedButton != null && !string.IsNullOrWhiteSpace(namedButton.id))
					{
						buttonLookup[namedButton.id] = namedButton;
					}
				}
			}
			textLookup.Clear();
			if (namedTexts != null)
			{
				for (int j = 0; j < namedTexts.Length; j++)
				{
					NamedText namedText = namedTexts[j];
					if (namedText != null && !string.IsNullOrWhiteSpace(namedText.id))
					{
						textLookup[namedText.id] = namedText.text;
					}
				}
			}
			settingsRowLookup.Clear();
			if (settingsRows == null)
			{
				return;
			}
			for (int k = 0; k < settingsRows.Length; k++)
			{
				SettingsRow settingsRow = settingsRows[k];
				if (settingsRow != null && !string.IsNullOrWhiteSpace(settingsRow.id))
				{
					settingsRowLookup[settingsRow.id] = settingsRow;
				}
			}
		}

		private void AttachUiSfxRelays()
		{
			if (!Application.isPlaying || uiSfxLibrary == null)
			{
				return;
			}
			GameplayEventSfx.RegisterLibrary(uiSfxLibrary);
			if (buttons != null)
			{
				for (int i = 0; i < buttons.Length; i++)
				{
					Button button = buttons[i]?.button;
					if (button != null)
					{
						ProductionUiSfxRelay.Attach(button.gameObject, isSlider: false);
					}
				}
			}
			if (settingsRows == null)
			{
				return;
			}
			for (int j = 0; j < settingsRows.Length; j++)
			{
				Slider slider = settingsRows[j]?.slider;
				if (slider != null)
				{
					ProductionUiSfxRelay.Attach(slider.gameObject, isSlider: true);
				}
			}
		}

		private void RefreshRowDividers()
		{
			if (settingsRows == null)
			{
				return;
			}
			Image image = null;
			for (int i = 0; i < settingsRows.Length; i++)
			{
				SettingsRow settingsRow = settingsRows[i];
				if (settingsRow != null && !(settingsRow.divider == null) && !(settingsRow.root == null) && settingsRow.root.activeSelf)
				{
					if (!settingsRow.divider.enabled)
					{
						settingsRow.divider.enabled = true;
					}
					image = settingsRow.divider;
				}
			}
			if (image != null)
			{
				image.enabled = false;
			}
		}

		private static void SetTabTint(Selectable selectable, bool active)
		{
			if (!(selectable == null))
			{
				bool num = SettingsBorderArt.IsLive(selectable);
				Color color = (num ? settingsGlassFill : TabInactive);
				if (num)
				{
					SettingsBorderArt.SetGlass(selectable.targetGraphic, !active);
				}
				Color color2 = (active ? TabActive : color);
				if (selectable.targetGraphic != null)
				{
					selectable.targetGraphic.color = Color.white;
				}
				ColorBlock colors = selectable.colors;
				colors.normalColor = color2;
				colors.selectedColor = color2;
				colors.highlightedColor = (active ? TabActive : Color.Lerp(color, TabActive, 0.18f));
				colors.pressedColor = (active ? new Color(0.86f, 0.86f, 0.86f, 1f) : Color.Lerp(color, TabActive, 0.32f));
				colors.disabledColor = color2;
				colors.colorMultiplier = 1f;
				selectable.colors = colors;
				if (!num)
				{
					SetSelectionBorder(selectable);
				}
			}
		}

		internal static void SetSelectedFill(Selectable selectable, TMP_Text label, bool selected)
		{
			SetTabTint(selectable, selected);
			if (label != null)
			{
				label.color = (selected ? TabActiveText : TabInactiveText);
			}
		}

		private static void SetSelectionBorder(Selectable selectable)
		{
			if (selectable == null)
			{
				return;
			}
			Transform transform = selectable.transform.Find("Reference Border Overlay");
			if (!(transform == null) && transform.TryGetComponent<Image>(out var component))
			{
				if (component.color != Color.white)
				{
					component.color = Color.white;
				}
				if (selectable.targetGraphic is Image image && image != component && component.sprite != null && component.sprite.name == "Reference Rounded White Outline" && image.sprite != OutlineMatchedFill)
				{
					image.sprite = OutlineMatchedFill;
					image.type = Image.Type.Sliced;
					image.pixelsPerUnitMultiplier = component.pixelsPerUnitMultiplier;
				}
			}
		}

		private static void SetGroup(CanvasGroup group, bool active)
		{
			if (!(group == null))
			{
				if (group.gameObject.activeSelf != active)
				{
					group.gameObject.SetActive(active);
				}
				group.alpha = (active ? 1f : 0f);
				group.interactable = active;
				group.blocksRaycasts = active;
			}
		}

		private static int ScreenFamily(string screen)
		{
			switch (screen)
			{
			case "main":
			case "create":
			case "find":
			case "load":
			case "leaderboards":
			case "wardrobe":
			case "lobby":
				return 1;
			case "gameplay":
			case "van":
			case "pause":
			case "settings":
			case "results":
				return 2;
			default:
				return 0;
			}
		}

		private static bool CanCrossfadeScreens(string from, string to)
		{
			int num = ScreenFamily(from);
			if (Application.isPlaying && !GameplayPresentationSettings.ReducedMotion && !string.Equals(from, to, StringComparison.Ordinal) && num != 0)
			{
				return num == ScreenFamily(to);
			}
			return false;
		}

		private void SetScreenGroup(CanvasGroup group, bool visible, bool animate)
		{
			if (group == null)
			{
				return;
			}
			animate &= !GameplayPresentationSettings.ReducedMotion;
			if (!screenTransitions.TryGetValue(group, out var value))
			{
				RectTransform rectTransform = group.transform as RectTransform;
				value = new ScreenTransitionState
				{
					Group = group,
					Rect = rectTransform,
					RestingPosition = ((rectTransform != null) ? rectTransform.anchoredPosition : Vector2.zero)
				};
				screenTransitions.Add(group, value);
			}
			if (!animate || !base.isActiveAndEnabled)
			{
				value.Running = false;
				if (value.Rect != null)
				{
					value.Rect.anchoredPosition = value.RestingPosition;
				}
				SetGroup(group, visible);
			}
			else
			{
				if ((value.Running && value.TargetVisible == visible) || (!value.Running && group.gameObject.activeSelf == visible && Mathf.Approximately(group.alpha, visible ? 1f : 0f)))
				{
					return;
				}
				if (visible && !group.gameObject.activeSelf)
				{
					group.gameObject.SetActive(value: true);
					group.alpha = 0f;
					if (value.Rect != null)
					{
						value.Rect.anchoredPosition = value.RestingPosition + Vector2.right * 14f;
					}
				}
				value.TargetVisible = visible;
				value.StartedAt = Time.unscaledTime;
				value.StartAlpha = group.alpha;
				value.TargetAlpha = (visible ? 1f : 0f);
				value.StartPosition = ((value.Rect != null) ? value.Rect.anchoredPosition : Vector2.zero);
				value.TargetPosition = value.RestingPosition + (visible ? Vector2.zero : (Vector2.left * 9f));
				value.Running = true;
				group.interactable = false;
				group.blocksRaycasts = false;
			}
		}

		private void UpdateScreenTransitions()
		{
			if (screenTransitions.Count == 0)
			{
				return;
			}
			float unscaledTime = Time.unscaledTime;
			foreach (ScreenTransitionState value in screenTransitions.Values)
			{
				if (!value.Running || value.Group == null)
				{
					continue;
				}
				float num = Mathf.Clamp01((unscaledTime - value.StartedAt) / 0.16f);
				float t = num * num * (3f - 2f * num);
				value.Group.alpha = Mathf.Lerp(value.StartAlpha, value.TargetAlpha, t);
				if (value.Rect != null)
				{
					value.Rect.anchoredPosition = Vector2.LerpUnclamped(value.StartPosition, value.TargetPosition, t);
				}
				if (!(num < 1f))
				{
					value.Running = false;
					if (value.Rect != null)
					{
						value.Rect.anchoredPosition = value.RestingPosition;
					}
					value.Group.alpha = (value.TargetVisible ? 1f : 0f);
					value.Group.interactable = value.TargetVisible;
					value.Group.blocksRaycasts = value.TargetVisible;
					if (!value.TargetVisible && value.Group.gameObject.activeSelf)
					{
						value.Group.gameObject.SetActive(value: false);
					}
				}
			}
		}

		public void BeginLoadingFade()
		{
			if (!(loadingScreen == null))
			{
				if (!loadingScreen.gameObject.activeSelf)
				{
					loadingScreen.alpha = 0f;
					loadingScreen.gameObject.SetActive(value: true);
				}
				loadingScreen.transform.SetAsLastSibling();
				loadingFadeTarget = 1f;
				loadingScreen.interactable = true;
				loadingScreen.blocksRaycasts = true;
			}
		}

		public void ShowLoadingImmediately()
		{
			if (!(loadingScreen == null))
			{
				if (!loadingScreen.gameObject.activeSelf)
				{
					loadingScreen.gameObject.SetActive(value: true);
				}
				loadingScreen.transform.SetAsLastSibling();
				loadingFadeTarget = 1f;
				loadingScreen.alpha = 1f;
				loadingScreen.interactable = true;
				loadingScreen.blocksRaycasts = true;
			}
		}

		private void SetLoadingGroup(bool visible)
		{
			if (!(loadingScreen == null))
			{
				if (visible)
				{
					ShowLoadingImmediately();
					return;
				}
				loadingFadeTarget = 0f;
				loadingScreen.interactable = false;
				loadingScreen.blocksRaycasts = loadingScreen.gameObject.activeSelf;
			}
		}

		private void Update()
		{
			UpdateMoneyIncreaseAnimation();
			UpdateBigMoneyGain();
			UpdateStreamerAlert();
			UpdateStreamerResetCountdown();
			UpdateWardrobeSwatchPulses();
			UpdateSettingsDirectionPulses();
			UpdateMicrophoneActivityAnimation();
			UpdateSaveActivityAnimation();
			UpdateConfirmDialogAnimation();
			UpdateScreenTransitions();
			UpdateMenuBorders();
			UpdateSettingsNavigation();
			UpdateInteractionPromptAnimation();
			UpdateLookPromptPulseAnimations();
			UpdateUpgradeDenied();
			if (loadingScreen == null || !loadingScreen.gameObject.activeSelf)
			{
				return;
			}
			ApplyBootLoadingLabel();
			float num = Mathf.MoveTowards(loadingScreen.alpha, loadingFadeTarget, Time.unscaledDeltaTime * 3.4f);
			if (!Mathf.Approximately(num, loadingScreen.alpha))
			{
				loadingScreen.alpha = num;
			}
			if (loadingFadeTarget <= 0f && num <= 0.001f)
			{
				NoteLoadingCoverLifted();
				loadingScreen.blocksRaycasts = false;
				loadingScreen.gameObject.SetActive(value: false);
				HidePhotosensitivityWarning();
				if (pendingFrontEndReveal != null)
				{
					CanvasGroup canvasGroup = pendingFrontEndReveal;
					pendingFrontEndReveal = null;
					SetScreenGroup(canvasGroup, visible: true, animate: true);
					SetElementActive(titleText, activeScreenName != "gameplay" && activeScreenName != "results" && activeScreenName != "loading" && activeScreenName != "settings");
					SetElementActive(statusText, activeScreenName == "create" || activeScreenName == "find" || activeScreenName == "load" || activeScreenName == "leaderboards" || activeScreenName == "lobby");
				}
			}
		}

		private void UpdateWardrobeSwatchPulses()
		{
			if (wardrobeSwatchPulseStartedAt.Count == 0)
			{
				return;
			}
			foreach (KeyValuePair<RectTransform, float> item in wardrobeSwatchPulseStartedAt)
			{
				RectTransform key = item.Key;
				if (!(key == null) && wardrobeSwatchBaseScale.TryGetValue(key, out var value))
				{
					float num = Mathf.Clamp01((Time.unscaledTime - item.Value) / 0.18f);
					float num2 = (GameplayPresentationSettings.ReducedMotion ? 0f : (Mathf.Sin(num * MathF.PI) * 0.1f));
					key.localScale = value * (1f + num2);
				}
			}
		}

		private void UpdateConfirmDialogAnimation()
		{
			if (confirmDialog == null || confirmDialogTransitionStartedAt < 0f)
			{
				return;
			}
			float num = Mathf.Clamp01((Time.unscaledTime - confirmDialogTransitionStartedAt) / 0.14f);
			float t = num * num * (3f - 2f * num);
			float b = (confirmDialogTargetVisible ? 1f : 0f);
			confirmDialog.alpha = Mathf.Lerp(confirmDialogTransitionStartAlpha, b, t);
			if (confirmDialogPanelRect != null)
			{
				if (GameplayPresentationSettings.ReducedMotion)
				{
					confirmDialogPanelRect.localScale = confirmDialogPanelBaseScale;
				}
				else
				{
					float a = (confirmDialogTargetVisible ? 0.96f : 1f);
					float b2 = (confirmDialogTargetVisible ? 1f : 0.98f);
					confirmDialogPanelRect.localScale = confirmDialogPanelBaseScale * Mathf.Lerp(a, b2, t);
				}
			}
			if (num < 1f)
			{
				return;
			}
			confirmDialogTransitionStartedAt = -1f;
			if (!confirmDialogTargetVisible)
			{
				confirmDialog.alpha = 0f;
				confirmDialog.gameObject.SetActive(value: false);
				if (confirmDialogPanelRect != null)
				{
					confirmDialogPanelRect.localScale = confirmDialogPanelBaseScale;
				}
			}
		}

		private void UpdateSaveActivityAnimation()
		{
			if (!(saveActivityGroup == null))
			{
				float t = 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
				saveActivityGroup.alpha = Mathf.Lerp(saveActivityGroup.alpha, saveActivityTargetAlpha, t);
				if (saveActivityRect != null)
				{
					float num = (GameplayPresentationSettings.ReducedMotion ? 1f : (1f + Mathf.Sin(Time.unscaledTime * 7f) * 0.035f * saveActivityGroup.alpha));
					saveActivityRect.localScale = Vector3.one * num;
				}
			}
		}

		private void UpdateSettingsDirectionPulses()
		{
			for (int i = 0; i < settingsDirectionPulseKeys.Count; i++)
			{
				SettingsDirectionPulse settingsDirectionPulse = settingsDirectionPulses[settingsDirectionPulseKeys[i]];
				if (settingsDirectionPulse.ValueRect == null)
				{
					continue;
				}
				if (GameplayPresentationSettings.ReducedMotion)
				{
					settingsDirectionPulse.ValueRect.anchoredPosition = settingsDirectionPulse.BasePosition;
					settingsDirectionPulse.ValueRect.localScale = settingsDirectionPulse.BaseScale;
					continue;
				}
				float num = Mathf.Clamp01((Time.unscaledTime - settingsDirectionPulse.StartedAt) / 0.16f);
				float num2 = Mathf.Sin(num * MathF.PI);
				settingsDirectionPulse.ValueRect.anchoredPosition = settingsDirectionPulse.BasePosition + Vector2.right * ((float)settingsDirectionPulse.Direction * 7f * num2);
				settingsDirectionPulse.ValueRect.localScale = settingsDirectionPulse.BaseScale * (1f + 0.035f * num2);
				if (!(num < 1f))
				{
					settingsDirectionPulse.ValueRect.anchoredPosition = settingsDirectionPulse.BasePosition;
					settingsDirectionPulse.ValueRect.localScale = settingsDirectionPulse.BaseScale;
				}
			}
		}

		private void UpdateInteractionPromptAnimation()
		{
			if (interactionPromptText == null || interactionPromptTransitionStartedAt < 0f)
			{
				return;
			}
			float num = Mathf.Clamp01((Time.unscaledTime - interactionPromptTransitionStartedAt) / 0.1f);
			bool num2 = string.IsNullOrEmpty(interactionPromptFrom);
			bool flag = string.IsNullOrEmpty(interactionPromptTo);
			if (num2)
			{
				interactionPromptText.alpha = Mathf.SmoothStep(0f, 1f, num);
			}
			else if (flag)
			{
				interactionPromptText.alpha = Mathf.Lerp(interactionPromptStartAlpha, 0f, Mathf.SmoothStep(0f, 1f, num));
			}
			else if (num < 0.42f)
			{
				interactionPromptText.alpha = Mathf.Lerp(interactionPromptStartAlpha, 0f, Mathf.SmoothStep(0f, 1f, num / 0.42f));
			}
			else
			{
				if (!string.Equals(interactionPromptText.text, interactionPromptTo, StringComparison.Ordinal))
				{
					SetText(interactionPromptText, interactionPromptTo);
				}
				interactionPromptText.alpha = Mathf.SmoothStep(0f, 1f, (num - 0.42f) / 0.58f);
			}
			if (!(num < 1f))
			{
				SetText(interactionPromptText, interactionPromptTo);
				interactionPromptText.alpha = (flag ? 0f : 1f);
				interactionPromptFrom = interactionPromptTo;
				interactionPromptTransitionStartedAt = -1f;
			}
		}

		private void EnsureLookPromptPulseState()
		{
			LookPromptRow[] array = lookPromptRows;
			int num = ((array != null) ? array.Length : 0);
			if (lastLookPromptKeys.Length != num)
			{
				lastLookPromptKeys = new string[num];
				lastLookPromptLabels = new string[num];
				lookPromptPulseStartedAt = new float[num];
				lookPromptIconABaseScales = new Vector3[num];
				lookPromptIconBBaseScales = new Vector3[num];
				lookPromptKeyTextBaseScales = new Vector3[num];
				for (int i = 0; i < num; i++)
				{
					lookPromptPulseStartedAt[i] = -1f;
					LookPromptRow lookPromptRow = lookPromptRows[i];
					lookPromptIconABaseScales[i] = ((lookPromptRow.iconA != null) ? lookPromptRow.iconA.rectTransform.localScale : Vector3.one);
					lookPromptIconBBaseScales[i] = ((lookPromptRow.iconB != null) ? lookPromptRow.iconB.rectTransform.localScale : Vector3.one);
					lookPromptKeyTextBaseScales[i] = ((lookPromptRow.keyText != null) ? lookPromptRow.keyText.rectTransform.localScale : Vector3.one);
				}
			}
		}

		private void UpdateLookPromptPulseAnimations()
		{
			for (int i = 0; i < lookPromptPulseStartedAt.Length; i++)
			{
				if (lookPromptPulseStartedAt[i] < 0f)
				{
					continue;
				}
				if (GameplayPresentationSettings.ReducedMotion)
				{
					ResetLookPromptKeycapScale(i);
					lookPromptPulseStartedAt[i] = -1f;
					continue;
				}
				float num = Mathf.Clamp01((Time.unscaledTime - lookPromptPulseStartedAt[i]) / 0.16f);
				float scale = 1f + Mathf.Sin(num * MathF.PI) * 0.14f * (1f - num * 0.25f);
				ApplyLookPromptKeycapScale(i, scale);
				if (!(num < 1f))
				{
					ResetLookPromptKeycapScale(i);
					lookPromptPulseStartedAt[i] = -1f;
				}
			}
		}

		private void ApplyLookPromptKeycapScale(int index, float scale)
		{
			LookPromptRow lookPromptRow = lookPromptRows[index];
			if (lookPromptRow.iconA != null)
			{
				lookPromptRow.iconA.rectTransform.localScale = lookPromptIconABaseScales[index] * scale;
			}
			if (lookPromptRow.iconB != null)
			{
				lookPromptRow.iconB.rectTransform.localScale = lookPromptIconBBaseScales[index] * scale;
			}
			if (lookPromptRow.keyText != null)
			{
				lookPromptRow.keyText.rectTransform.localScale = lookPromptKeyTextBaseScales[index] * scale;
			}
		}

		private void ResetLookPromptKeycapScale(int index)
		{
			ApplyLookPromptKeycapScale(index, 1f);
		}

		private void UpdateMoneyIncreaseAnimation()
		{
			if (animatedMoneyRect == null || moneyAnimationStartedAt < 0f)
			{
				return;
			}
			float num = (Time.unscaledTime - moneyAnimationStartedAt) / 0.48f;
			if (num >= 1f)
			{
				animatedMoneyRect.anchoredPosition = animatedMoneyBasePosition;
				animatedMoneyRect.localScale = animatedMoneyBaseScale;
				moneyAnimationStartedAt = -1f;
				return;
			}
			num = Mathf.Clamp01(num);
			if (GameplayPresentationSettings.ReducedMotion)
			{
				animatedMoneyRect.anchoredPosition = animatedMoneyBasePosition;
				animatedMoneyRect.localScale = animatedMoneyBaseScale;
				return;
			}
			float num2 = Mathf.Sin(num * MathF.PI);
			float num3 = (1f - num) * num2;
			Vector2 vector = new Vector2(Mathf.Sin(num * MathF.PI * 12f) * 3.6f, Mathf.Cos(num * MathF.PI * 10f) * 1.6f) * num3;
			animatedMoneyRect.anchoredPosition = animatedMoneyBasePosition + vector;
			animatedMoneyRect.localScale = animatedMoneyBaseScale * (1f + num2 * 0.18f);
		}

		private void UpdateMicrophoneActivityAnimation()
		{
			if (!(microphoneActivityGroup == null))
			{
				float t = 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);
				microphoneActivityGroup.alpha = Mathf.Lerp(microphoneActivityGroup.alpha, microphoneTargetAlpha, t);
				float num = ((microphoneTargetLevel > 0f && !GameplayPresentationSettings.ReducedMotion) ? (1f + Mathf.Sin(Time.unscaledTime * 12f) * 0.035f * microphoneTargetLevel) : 1f);
				if (microphoneActivityRect != null)
				{
					microphoneActivityRect.localScale = Vector3.one * num;
				}
				if (microphoneActivityImage != null)
				{
					microphoneActivityImage.color = Color.Lerp(new Color(0.9f, 1f, 0.89f, 1f), new Color(0.45f, 1f, 0.52f, 1f), microphoneTargetLevel);
				}
			}
		}

		private static bool IsAuthoredTitleLabel(TMP_Text text)
		{
			int instanceID = text.GetInstanceID();
			if (!authoredTitleLabels.TryGetValue(instanceID, out var value))
			{
				if (authoredTitleLabels.Count > 4096)
				{
					authoredTitleLabels.Clear();
				}
				value = (authoredTitleLabels[instanceID] = UiTitleCase.IsAuthoredTitle(text.name));
			}
			return value;
		}

		private static void SetText(TMP_Text text, string value)
		{
			if (text == null)
			{
				return;
			}
			if (IsAuthoredTitleLabel(text))
			{
				UiTitleCase.Apply(text, value);
				return;
			}
			if (value == null)
			{
				value = string.Empty;
			}
			if (!string.Equals(text.text, value, StringComparison.Ordinal))
			{
				text.text = value;
			}
		}

		internal static int RefreshScrollableText(ScrollRect scroll)
		{
			if (scroll?.content == null)
			{
				return 0;
			}
			int num = 0;
			TMP_Text[] componentsInChildren = scroll.content.GetComponentsInChildren<TMP_Text>(includeInactive: true);
			foreach (TMP_Text tMP_Text in componentsInChildren)
			{
				if (!(tMP_Text == null) && tMP_Text.gameObject.activeSelf)
				{
					tMP_Text.havePropertiesChanged = true;
					tMP_Text.SetVerticesDirty();
					tMP_Text.RecalculateClipping();
					num++;
				}
			}
			return num;
		}

		private static void SetElementActive(Component component, bool active)
		{
			if (component != null && component.gameObject.activeSelf != active)
			{
				component.gameObject.SetActive(active);
			}
		}
	}
}


