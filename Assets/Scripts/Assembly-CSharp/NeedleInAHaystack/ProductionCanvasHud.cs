using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NeedleInAHaystack.Gameplay;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(1000)]
	[DisallowMultipleComponent]
	public sealed class ProductionCanvasHud : MonoBehaviour
	{
		internal enum GameplayRevealStallAction
		{
			Wait = 0,
			Reveal = 1,
			Leave = 2
		}

		private readonly struct StreamerPress
		{
			public readonly StreamerEffect Effect;

			public readonly string Viewer;

			public readonly string Gift;

			private readonly int amount;

			private readonly bool sized;

			public StreamerPress(StreamerEffect effect, string viewer = null, string gift = null)
			{
				Effect = effect;
				amount = 0;
				sized = false;
				Viewer = viewer;
				Gift = gift;
			}

			public StreamerPress(StreamerEffect effect, int amount, string viewer = null, string gift = null)
			{
				Effect = effect;
				this.amount = amount;
				sized = true;
				Viewer = viewer;
				Gift = gift;
			}

			public StreamerPress(StreamerEffect effect)
				: this(effect, null, null)
			{
			}

			public StreamerPress(StreamerEffect effect, int amount)
				: this(effect, amount, null, null)
			{
			}

			public LocalStreamerEffectSettings Tuning(LocalStreamerEffectSettings host)
			{
				if (!sized)
				{
					return host;
				}
				return host.WithAmount(Effect, amount);
			}
		}

		private sealed class StreamerSetting
		{
			public string Id;

			public string Label;

			public Func<LocalStreamerEffectSettings, float> Get;

			public Action<LocalStreamerEffectSettings, float> Set;

			public float[] Table;

			public float Minimum;

			public float Maximum;

			public float Step;

			public float TypedMinimum;

			public float TypedMaximum;

			public bool WholeNumber;

			public bool Automatic;

			public bool Toggle;

			public Func<float, string> Format;

			public int Positions
			{
				get
				{
					float[] table = Table;
					if (table == null)
					{
						return Mathf.RoundToInt((Maximum - Minimum) / Step) + 1;
					}
					return table.Length;
				}
			}

			public float ValueAt(int position)
			{
				position = Mathf.Clamp(position, 0, Positions - 1);
				if (Table == null)
				{
					return Minimum + (float)position * Step;
				}
				return Table[position];
			}

			public int PositionOf(float value)
			{
				if (Table == null)
				{
					return Mathf.Clamp(Mathf.RoundToInt((value - Minimum) / Step), 0, Positions - 1);
				}
				int num = 0;
				for (int i = 1; i < Table.Length; i++)
				{
					if (Mathf.Abs(Table[i] - value) < Mathf.Abs(Table[num] - value))
					{
						num = i;
					}
				}
				return num;
			}

			public float FromTyped(float typed)
			{
				if (Automatic && typed <= 0f)
				{
					return 0f;
				}
				float num = Mathf.Clamp(typed, TypedMinimum, TypedMaximum);
				if (WholeNumber)
				{
					return Mathf.Round(num);
				}
				if (Table != null)
				{
					return num;
				}
				return Mathf.Clamp(Minimum + Mathf.Round((num - Minimum) / Step) * Step, TypedMinimum, TypedMaximum);
			}
		}

		[Serializable]
		private sealed class VanProductThumbnail
		{
			public string imageKey = "placeholder";

			public Sprite sprite;
		}

		private enum MainPage
		{
			Root = 0,
			Create = 1,
			Find = 2,
			Load = 3,
			Leaderboards = 4
		}

		private enum SettingsTab
		{
			Graphics = 0,
			Video = 1,
			Sound = 2,
			Keybinds = 3,
			General = 4,
			Game = 5,
			Streamer = 6
		}

		private enum ControlsTab
		{
			Keyboard = 0,
			Controller = 1
		}

		internal enum NewGameModeChoice
		{
			Campaign = 0,
			MultiHaystacks = 1,
			Impossible = 2,
			Competitive = 3,
			Chill = 4,
			Legacy = 5,
			Endless = 6
		}

		private const float CrewRosterPollSeconds = 0.25f;

		private readonly List<PhysicsPlayerController> crewRosterPlayers = new List<PhysicsPlayerController>(8);

		private readonly List<CrewRosterEntry> crewRosterEntries = new List<CrewRosterEntry>(8);

		private readonly StringBuilder crewRosterSignatureBuilder = new StringBuilder(256);

		private string crewRosterSignature = string.Empty;

		private ulong crewRosterMembership;

		private float nextCrewRosterPollAt;

		private bool crewRosterShown;

		internal const string EndlessRegrowLabel = "Endless regrowth";

		internal const string EndlessRegrowSavedNote = "These settings are saved with this game.";

		internal const string EndlessRegrowBoardsNote = "Regrowth faster than Standard never counts toward the leaderboards.";

		private EndlessRegrowSpeed gameSettingsRegrow;

		private EndlessRegrowSpeed newGameRegrowSpeed;

		private bool gameSettingsEndless;

		private static string joinFilterMode = string.Empty;

		private static int joinFilterMinimumPlayers = 1;

		private static bool joinFilterShowFull;

		private static int joinFilterLatencies = 7;

		private readonly List<SteamLobbyBrowserEntry> joinFiltered = new List<SteamLobbyBrowserEntry>();

		private readonly List<string> joinModeChoices = new List<string>();

		private string joinFilterOptionsLanguage;

		private readonly Dictionary<string, string> joinCellFits = new Dictionary<string, string>();

		private string joinCellFitsLanguage;

		private float nextGameModePublishAt;

		private bool newGameNeedleStack;

		internal const float GameplayRevealStallSeconds = 45f;

		internal const string GameplayRevealStalledClientDetails = "Loading the farm stalled. Left the crew and returned to the menu.";

		private float gameplayRevealCoveredSince = -1f;

		private float gameplayRevealCrewReadySince = -1f;

		private bool gameplayRevealStallHandled;

		private const string OfficialBadgeColor = "#F2B54A";

		private const string ServerModeTagColor = "#B9C4CF";

		private readonly List<SteamLobbyBrowserEntry> royaleServerRows = new List<SteamLobbyBrowserEntry>();

		private readonly Dictionary<SteamLobbyBrowserEntry, RoyaleServerListing> royaleServerOf = new Dictionary<SteamLobbyBrowserEntry, RoyaleServerListing>();

		private bool royaleServersWatched;

		private bool newGameStreamerMode;

		private bool gameSettingsStreamer;

		private int rebindingStreamerKey = -1;

		private readonly InputAction[] streamerKeyActions = new InputAction[35];

		private readonly string[] streamerKeyPaths = new string[35];

		private readonly Queue<StreamerPress> streamerEffectQueue = new Queue<StreamerPress>();

		private float nextStreamerEffectAt;

		private HaystackDirector streamerNoticeDirector;

		private readonly StreamerBackgroundKeys streamerBackgroundKeys = new StreamerBackgroundKeys();

		private readonly HashSet<int> streamerKeysTakenNoticed = new HashSet<int>();

		private const string StreamerSaveNote = "Interactive Streamer Mode: this save will never count toward achievements or leaderboards.";

		private const string StreamerUsedNote = "This save ran Interactive Streamer Mode, so it still never counts toward achievements or leaderboards.";

		private static readonly Func<string, string> StreamerKeyName = HumanizeControlPath;

		private bool streamerSettingsMode;

		private SettingsTab tabBeforeStreamerSettings = SettingsTab.General;

		private const string StreamerSettingsNote = "These settings change what each streamer key does.";

		private static readonly float[] StreamerHaySteps = new float[23]
		{
			0f, 250f, 500f, 1000f, 2000f, 3000f, 5000f, 7500f, 10000f, 15000f,
			20000f, 30000f, 50000f, 75000f, 100000f, 150000f, 250000f, 500000f, 1000000f, 2500000f,
			5000000f, 10000000f, 100000000f
		};

		private static readonly float[] StreamerMoneySteps = new float[14]
		{
			0f, 100f, 250f, 500f, 1000f, 2500f, 5000f, 10000f, 25000f, 50000f,
			100000f, 250000f, 500000f, 1000000f
		};

		private static readonly StreamerSetting[] StreamerSettings = new StreamerSetting[18]
		{
			StreamerAmountSetting("streamer_hay_added", "Hay added per press", money: false, (LocalStreamerEffectSettings s) => s.hayAdded, (LocalStreamerEffectSettings s, int v) =>
			{
				s.hayAdded = v;
			}),
			StreamerAmountSetting("streamer_hay_removed", "Hay removed per press", money: false, (LocalStreamerEffectSettings s) => s.hayRemoved, (LocalStreamerEffectSettings s, int v) =>
			{
				s.hayRemoved = v;
			}),
			StreamerToggleSetting("streamer_countdowns", "Countdowns", (LocalStreamerEffectSettings s) => s.countdowns, (LocalStreamerEffectSettings s, bool on) =>
			{
				s.countdowns = on;
			}),
			StreamerRangeSetting("streamer_reset_delay", "Reset countdown (seconds)", 0f, 120f, 1f, "0", (LocalStreamerEffectSettings s) => s.resetDelaySeconds, (LocalStreamerEffectSettings s, float v) =>
			{
				s.resetDelaySeconds = v;
			}),
			StreamerRangeSetting("streamer_saves_needed", "Saves needed to stop a reset", 1f, 100f, 1f, "0", (LocalStreamerEffectSettings s) => s.savesToStopReset, (LocalStreamerEffectSettings s, float v) =>
			{
				s.savesToStopReset = Mathf.RoundToInt(v);
			}, whole: true),
			StreamerAmountSetting("streamer_money_given", "Money given per press", money: true, (LocalStreamerEffectSettings s) => s.moneyGiven, (LocalStreamerEffectSettings s, int v) =>
			{
				s.moneyGiven = v;
			}),
			StreamerAmountSetting("streamer_money_taken", "Money taken per press", money: true, (LocalStreamerEffectSettings s) => s.moneyTaken, (LocalStreamerEffectSettings s, int v) =>
			{
				s.moneyTaken = v;
			}),
			StreamerRangeSetting("streamer_slow_seconds", "Slow-down length (seconds)", 5f, 120f, 1f, "0", (LocalStreamerEffectSettings s) => s.slowSeconds, (LocalStreamerEffectSettings s, float v) =>
			{
				s.slowSeconds = v;
			}),
			StreamerSpeedSetting("streamer_slow_speed", "Speed while slowed down", 0.1f, 0.9f, 0.05f, (LocalStreamerEffectSettings s) => s.slowSpeed, (LocalStreamerEffectSettings s, float v) =>
			{
				s.slowSpeed = v;
			}),
			StreamerRangeSetting("streamer_fast_seconds", "Speed-boost length (seconds)", 5f, 120f, 1f, "0", (LocalStreamerEffectSettings s) => s.speedSeconds, (LocalStreamerEffectSettings s, float v) =>
			{
				s.speedSeconds = v;
			}),
			StreamerSpeedSetting("streamer_fast_speed", "Speed while sped up", 1.1f, 3f, 0.1f, (LocalStreamerEffectSettings s) => s.fastSpeed, (LocalStreamerEffectSettings s, float v) =>
			{
				s.fastSpeed = v;
			}),
			StreamerRangeSetting("streamer_lock_seconds", "Upgrade lock length (seconds)", 10f, 600f, 5f, "0", (LocalStreamerEffectSettings s) => s.noUpgradesSeconds, (LocalStreamerEffectSettings s, float v) =>
			{
				s.noUpgradesSeconds = v;
			}),
			StreamerRangeSetting("streamer_rain_seconds", "Needle rain length (seconds)", 5f, 120f, 1f, "0", (LocalStreamerEffectSettings s) => s.needleRainSeconds, (LocalStreamerEffectSettings s, float v) =>
			{
				s.needleRainSeconds = v;
			}),
			StreamerRangeSetting("streamer_moon_seconds", "Moon jump length (seconds)", 5f, 120f, 1f, "0", (LocalStreamerEffectSettings s) => s.moonJumpSeconds, (LocalStreamerEffectSettings s, float v) =>
			{
				s.moonJumpSeconds = v;
			}),
			StreamerRangeSetting("streamer_night_seconds", "Nightfall length (seconds)", 5f, 120f, 1f, "0", (LocalStreamerEffectSettings s) => s.nightSeconds, (LocalStreamerEffectSettings s, float v) =>
			{
				s.nightSeconds = v;
			}),
			StreamerRangeSetting("streamer_press_spacing", "Delay between gift presses (seconds)", 0.1f, 2f, 0.05f, "0.00", (LocalStreamerEffectSettings s) => s.pressSpacingSeconds, (LocalStreamerEffectSettings s, float v) =>
			{
				s.pressSpacingSeconds = v;
			}),
			StreamerRangeSetting("streamer_queue_limit", "Most presses waiting", 1f, 100f, 1f, "0", (LocalStreamerEffectSettings s) => s.queueLimit, (LocalStreamerEffectSettings s, float v) =>
			{
				s.queueLimit = Mathf.RoundToInt(v);
			}, whole: true),
			StreamerRangeSetting("streamer_alert_seconds", "Alert time on screen (seconds)", 1f, 10f, 0.1f, "0.0", (LocalStreamerEffectSettings s) => s.alertSeconds, (LocalStreamerEffectSettings s, float v) =>
			{
				s.alertSeconds = v;
			})
		};

		private static readonly StreamerSetting StreamerSavesPerPress = StreamerRangeSetting(string.Empty, "Saves per press", 1f, 100f, 1f, "0", (LocalStreamerEffectSettings _) => 1f, (LocalStreamerEffectSettings _, float _) =>
		{
		}, whole: true);

		private StreamerWebhookListener streamerWebhook;

		private int streamerWebhookTriedPort = -1;

		private string streamerWebhookTriedToken;

		private bool streamerWebhookRetry;

		private const string StreamerWebhookHelp0 = "Turn the connection on and press Apply, then copy the link of each effect you want below.";

		private const string StreamerWebhookHelp1 = "In TikFinity, open Actions & Events, create an action, turn on Trigger Webhook and paste the link.";

		private const string StreamerWebhookHelp2 = "Then create an event in TikFinity (a gift, a follow, likes or a chat command) that runs the action.";

		private float studioTitleElapsed = -1f;

		private float studioBootCoverUntil;

		private CrewTextChat textChat;

		public const int VanProductButtonCount = 48;

		private const string DiscordInviteUrl = "https://discord.gg/WNjVbFf88N";

		private const int WardrobePaletteCount = 12;

		private static readonly CrewAppearancePart[] WardrobeParts = new CrewAppearancePart[5]
		{
			CrewAppearancePart.Top,
			CrewAppearancePart.Helmet,
			CrewAppearancePart.Gloves,
			CrewAppearancePart.Boots,
			CrewAppearancePart.Accent
		};

		private static readonly string[] WardrobePartNames = new string[5] { "JUMPSUIT", "HEAD", "GLOVES", "BOOTS", "STRAP" };

		private static readonly CrewFaceExpression[] WardrobeExpressions = new CrewFaceExpression[5]
		{
			CrewFaceExpression.Neutral,
			CrewFaceExpression.Happy,
			CrewFaceExpression.Sad,
			CrewFaceExpression.Shocked,
			CrewFaceExpression.Grumpy
		};

		private static readonly string[] WardrobeExpressionNames = new string[5] { "NEUTRAL", "HAPPY", "SAD", "SHOCKED", "GRUMPY" };

		[SerializeField]
		private GameNetworkSession session;

		[SerializeField]
		private CampaignDefinition campaign;

		[SerializeField]
		private CampaignProgressService progressService;

		[SerializeField]
		private CampaignSessionDirector campaignDirector;

		[SerializeField]
		private LocalPauseSettingsService settingsService;

		[SerializeField]
		private SteamLobbySessionAdapter steamLobby;

		[SerializeField]
		private SteamLeaderboardService steamLeaderboards;

		[SerializeField]
		private SteamAchievementService steamAchievements;

		[SerializeField]
		private ProductionCanvasView view;

		[Header("Van shop presentation")]
		[Tooltip("Optional catalog art, matched to CampaignVanShopProduct.ImageKey. Missing keys use the authored placeholder.")]
		[SerializeField]
		private VanProductThumbnail[] vanProductThumbnails = Array.Empty<VanProductThumbnail>();

		private CampaignLevelRuntime levelRuntime;

		private NetworkLevelTimer levelTimer;

		private IndoorStageDirector indoorStage;

		private OutdoorWorldDirector outdoorWorld;

		private CampaignVanHub campaignVanHub;

		private HaystackDirector haySearchDirector;

		private ProximityVoiceChat ownerVoice;

		private HandheldItemController ownerItems;

		private TwoHandGrabController ownerHands;

		private PhysicsPlayerController ownerPlayer;

		private PlayerVitals ownerVitals;

		private RectTransform minuteHand;

		private RectTransform hourHand;

		private bool resolvedClockHands;

		private HumanCraneController ownerHumanCrane;

		private CrewSuitColor ownerSuit;

		private CrewAppearancePart wardrobePart;

		private bool wardrobePickerSyncing;

		private bool wardrobePickerDirty;

		private float wardrobeCommitAt;

		private readonly List<(string Key, string Label)> lookPromptRows = new List<(string, string)>(3);

		private int vanSortMode;

		private string vanSearchFilter = string.Empty;

		private readonly List<int> vanCardProducts = new List<int>(64);

		private MainPage mainPage;

		private float tutorialSkipHeldSince = -1f;

		private SettingsTab settingsTab = SettingsTab.General;

		private bool gameSettingsMode;

		private bool gameSettingsFromCreate;

		private bool gameSettingsDayNight;

		private const bool NewGameDayNightCycleDefault = false;

		private bool newGameDayNightCycle;

		private SettingsTab tabBeforeGameSettings = SettingsTab.General;

		private ControlsTab controlsTab;

		private LocalGameSettings settingsDraft;

		private InputAction rebindCaptureAction;

		private InputActionRebindingExtensions.RebindingOperation rebindOperation;

		private GameBindingAction? rebindingAction;

		private bool rebindingGamepad;

		private bool settingsOpen;

		private bool settingsFromGameplay;

		private bool networkOperationInProgress;

		private bool menuInputMode;

		private bool needlePartyWipeClickArmed;

		private bool wasSessionListening;

		private int microphoneIndex = -1;

		private long lastDisplayedGameplayMoney = -1L;

		private float animatedGameplayMoney = -1f;

		private float animatedGameplayMoneyFrom = -1f;

		private long animatedGameplayMoneyTarget = -1L;

		private float animatedGameplayMoneyStartedAt = -1f;

		private float animatedGameplayMoneyDuration;

		private float nextReferenceRefresh;

		private static ProductionCanvasHud activeHud;
        internal static bool FarmMeterVisible => !CoveringFarm && activeHud.isActiveAndEnabled && activeHud.view && activeHud.view.GameplayHudShowing && !CrewUpgradeMenu.IsLocalOpen && !FilmCameraController.IsActive && !DevAdminPanel.HideGameplayHud && !RecoveryStrawAscension.HideHud;
        internal static bool CoveringFarm => RecoveryMeteorLasso.CoversHud || RecoveryStrawAscension.CoversHud || RecoveryHayEngraving.CoversHud || AirstrikeIntro.CoversHud || (TornadoGiftFilm.CoversHud || SharkPaperRelay.CoversHud) || HayRainIntro.CoversHud || (HaystackDirector.ActiveLocalDirector is { } farm && (farm.ShowingClearingResult || farm.ShowingFarmNeedleReveal)) || !activeHud || activeHud.lastScreen != "gameplay" || activeHud.gameplayRevealPending || (activeHud.view != null && activeHud.view.LoadingCoverAlpha > .01f);
        private string lastScreen = string.Empty;

		private Coroutine autoStartRoutine;

		private string settingsStatus = string.Empty;

		private float settingsSavedCheckUntil = -1f;

		private string vanRequestStatus = string.Empty;

		private string vanTransitionFailureStatus = string.Empty;

		private bool developerFeatureAvailabilityKnown;

		private bool lastDeveloperFeatureAvailable;

		private bool spectatorFilmAutoEntered;

		private bool vanUiDirty = true;

		private bool stateRefreshPending;

		private int lastDisplayedOrderSecond = -1;

		private float vanControllerSelectionAllowedAt;

		private readonly Dictionary<string, Sprite> vanThumbnailLookup = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

		private readonly CampaignSlotUxState campaignSlotUx = new CampaignSlotUxState();

		private string newGameName = string.Empty;

		private int newGameVisibility;

		private SearchPileMode newGamePileMode;

		private bool newGameFreePlay;

		private bool newGameCompetitive;

		private NeedleRunDifficulty newGameDifficulty;

		private NeedleMap newGameMap;

		private bool newGameImpossibleMode;

		private bool newGameChillMode;

		private bool newGameLegacyMode;

		private bool newGameEndlessMode;

		private int newGameTargetPlayerCount = 2;

		private int loadSelectedSlot = -1;

		private int loadGameVisibility;

		private bool loadDeleteArmed;

		private bool joinFriendsTab = true;

		private int joinSelectedRow = -1;

		private string joinSearch = string.Empty;

		private int joinSearchPagesLeft;

		private const int JoinSearchAutoPages = 3;

		private readonly List<SteamLobbyBrowserEntry> joinMatches = new List<SteamLobbyBrowserEntry>();

		private int joinPage;

		private const float BootMenuCoverSeconds = 1.75f;

		private static bool studioTitleShown;

		private const float ReturnMenuCoverSeconds = 1.25f;

		private const float GameplayRevealSettleSeconds = 0.25f;

		internal const int GameplayRevealSmoothFramesNeeded = 3;

		internal const float GameplayRevealSmoothFrameSeconds = 0.25f;

		internal const float GameplayRevealMaximumSettleSeconds = 1f;

		private int gameplayRevealSmoothFrames;

		private int gameplayRevealCountedFrame = -1;

		private float gameplayRevealWorldReadyAt = -1f;

		private float menuCoverUntil;

		private float gameplayRevealNotBefore;

		private bool gameplayRevealPending;

		private bool hasPresentedLobbyScene;

		private int menuRevealAfterRenderedFrame;

		private Action pendingConfirmAction;

		private Action pendingAlternativeAction;

		private bool cloudConflictShown;

		private bool connectionErrorModalVisible;

		private string pendingConnectionError = string.Empty;

		private string lastPresentedConnectionError = string.Empty;

		private const float JoinWatchdogSeconds = 45f;

		private float joinWatchdogDeadline = -1f;

		private static readonly string[] SessionVisibilityNames = new string[4] { "FRIENDS ONLY", "PUBLIC", "INVITE ONLY", "SINGLE-PLAYER" };

		private static readonly string[] LobbyVisibilityTags = new string[3] { "Friends only", "Public", "Invite only" };

		private bool menuLaunchFadePending;

		private int newerVersionLoadConfirmedSlot = -1;

		private readonly List<ProductionCanvasView.LeaderboardCard> leaderboardCards = new List<ProductionCanvasView.LeaderboardCard>(100);

		private readonly CrewEarningsRate crewEarnings = new CrewEarningsRate();

		private readonly GameplayTips gameplayTips = new GameplayTips();

		private float nextCrewRatesRefresh;

		private long crewHayLeft = -1L;

		private static readonly string[] CarouselSettingIds = new string[9] { "gfx_quality", "gfx_shadow_resolution", "gfx_texture", "gfx_antialiasing", "video_resolution", "video_window", "video_vsync", "video_frame_cap", "sound_microphone" };

		private static readonly (string id, SettingsTab tab)[] SettingsTabOrder = new (string, SettingsTab)[5]
		{
			("settings_general", SettingsTab.General),
			("settings_graphics", SettingsTab.Graphics),
			("settings_video", SettingsTab.Video),
			("settings_sound", SettingsTab.Sound),
			("settings_keybinds", SettingsTab.Keybinds)
		};

		private bool sceneExitFadePending;

		private bool sceneExitHoldActive;

		private float sceneExitHeldSince = -1f;

		private float sceneExitRefreshBlockedUntil;

		private static readonly string[] GenericGamepadControls = new string[15]
		{
			"buttonSouth", "buttonEast", "buttonWest", "buttonNorth", "leftShoulder", "rightShoulder", "leftTrigger", "rightTrigger", "leftStickPress", "rightStickPress",
			"start", "select", "dpad", "leftStick", "rightStick"
		};

		private float summaryStartTime = -1f;

		private float summaryFadeStartTime = -1f;

		private bool summaryFailed;

		private string summaryJobLine = string.Empty;

		private string summaryTimeLine = string.Empty;

		private string summaryCrewLine = string.Empty;

		private int summaryPayout;

		private long summaryBank;

		private const float SummaryFadeInSeconds = 0.7f;

		private const float SummaryHoldSeconds = 6f;

		private const float SummaryFadeOutSeconds = 0.9f;

		private float downedBannerAlpha;

		private const float DeadBannerHoldSeconds = 2.6f;

		private float deadObservedAt = -1f;

		private float nowWatchingAlpha;

		private float nextCrewStandingRefreshAt;

		private bool cachedAnyOtherCrewStanding;

		private CrewRagdoll ownerRagdoll;

		private int spectateStickDirection;

		private static readonly Dictionary<string, string> humanizedControlPaths = new Dictionary<string, string>(StringComparer.Ordinal);

		private bool JoinFiltersNarrow
		{
			get
			{
				if (joinFilterMode.Length <= 0 && joinFilterMinimumPlayers <= 1)
				{
					return joinFilterLatencies != 7;
				}
				return true;
			}
		}

		private bool NewGameOffersNeedleStack
		{
			get
			{
				if (PhysicsHaystackOffered && !newGameFreePlay && newGameMap == NeedleMap.Haystack && !newGameCompetitive && !newGameImpossibleMode)
				{
					return !newGameLegacyMode;
				}
				return false;
			}
		}

		private bool NewGameIsNeedleStack
		{
			get
			{
				if (newGameNeedleStack)
				{
					return NewGameOffersNeedleStack;
				}
				return false;
			}
		}

		private SearchPileMode NewGamePileForStart
		{
			get
			{
				if (!NewGameIsNeedleStack)
				{
					return newGamePileMode;
				}
				return SearchPileMode.HayInNeedles;
			}
		}

		private static bool RoyaleServersOffered => true;

		private bool CanOpenStreamerSettings
		{
			get
			{
				if (!RecoveryIsolation.PlayerRelease && session != null && session.IsHost && haySearchDirector != null && haySearchDirector.IsSpawned && haySearchDirector.IsServer)
				{
					return haySearchDirector.IsStreamerMode;
				}
				return false;
			}
		}

		private LocalStreamerWebhookSettings LiveStreamerWebhook => settingsService?.EffectiveSettings?.streamerWebhook;

		private static bool PhysicsHaystackOffered => true;

		public static IReadOnlyList<string> RootMainMenuButtonLabels { get; } = Array.AsReadOnly(new string[4] { "New game", "Continue game", "Settings", "Quit" });

		private bool IsGameplayScene
		{
			get
			{
				if (!(campaignDirector != null) || !campaignDirector.IsGameplayScene)
				{
					if (campaign != null)
					{
						return campaign.FindLevelIndexBySceneName(SceneManager.GetActiveScene().name) >= 0;
					}
					return false;
				}
				return true;
			}
		}

		private static bool IsFinalArenaScene => string.Equals(SceneManager.GetActiveScene().name, "FinalNeedleArena", StringComparison.OrdinalIgnoreCase);

		private bool HasResult
		{
			get
			{
				if (!(outdoorWorld != null) || !outdoorWorld.IsCampaignComplete)
				{
					if (indoorStage != null)
					{
						return indoorStage.IsCampaignComplete;
					}
					return false;
				}
				return true;
			}
		}

		private IReadOnlyList<SteamLobbyBrowserEntry> CurrentJoinEntries
		{
			get
			{
				IReadOnlyList<SteamLobbyBrowserEntry> readOnlyList = FilterJoinEntries((!joinFriendsTab) ? steamLobby?.PublicLobbies : steamLobby?.FriendLobbies);
				if (readOnlyList == null || joinSearch.Length == 0)
				{
					return readOnlyList;
				}
				joinMatches.Clear();
				foreach (SteamLobbyBrowserEntry item in readOnlyList)
				{
					if (JoinEntryMatches(item, joinSearch))
					{
						joinMatches.Add(item);
					}
				}
				return joinMatches;
			}
		}

		private bool NewGameUsesPhysicsHaystack
		{
			get
			{
				if (PhysicsHaystackOffered && !newGameLegacyMode && !newGameCompetitive && !newGameFreePlay)
				{
					NeedleMap needleMap = newGameMap;
					return needleMap == NeedleMap.Haystack || needleMap == NeedleMap.MultiHaystacks;
				}
				return false;
			}
		}

		private bool IsDepartingWorldScene
		{
			get
			{
				if (!IsGameplayScene)
				{
					return IsFinalArenaScene;
				}
				return true;
			}
		}

		private bool IsSceneExitCoverHeld
		{
			get
			{
				if (sceneExitHoldActive)
				{
					return IsDepartingWorldScene;
				}
				return false;
			}
		}

		private void TickCrewRoster()
		{
			if (view == null)
			{
				return;
			}
			// Single-player menus do not need a crew roster.
			view.HideCrewRoster();
			view.PreferPauseActionFocus(settingsService != null && settingsService.LastInputWasGamepad);
		}

		private void BuildCrewRosterEntries(List<PhysicsPlayerController> players, List<CrewRosterEntry> entries)
		{
			entries.Clear();
			bool localIsHost = session != null && session.IsHost;
			players.Sort((PhysicsPlayerController left, PhysicsPlayerController right) => left.OwnerClientId.CompareTo(right.OwnerClientId));
			for (int num = 0; num < players.Count; num++)
			{
				PhysicsPlayerController physicsPlayerController = players[num];
				if (!(physicsPlayerController == null) && CrewKickPolicy.IsListedInCrewRoster(physicsPlayerController.IsSpawned, physicsPlayerController.IsDeveloperSpectator, physicsPlayerController.IsAdminHiddenFromLocalViewer))
				{
					ulong ownerClientId = physicsPlayerController.OwnerClientId;
					entries.Add(new CrewRosterEntry(ownerClientId, ResolveCrewRosterName(physicsPlayerController), CrewKickPolicy.CanShowKickControl(localIsHost, ownerClientId, 0uL)));
				}
			}
		}

		private static string ResolveCrewRosterName(PhysicsPlayerController player)
		{
			NetworkPlayerNameTag component = player.GetComponent<NetworkPlayerNameTag>();
			if (component != null)
			{
				return component.DisplayName;
			}
			return NetworkPlayerNameTag.SanitizeDisplayName(string.Empty, player.OwnerClientId);
		}

		private static ulong ComputeCrewRosterMembership(List<PhysicsPlayerController> players)
		{
			ulong num = (ulong)(players.Count * -7046029254386353131L);
			for (int i = 0; i < players.Count; i++)
			{
				PhysicsPlayerController physicsPlayerController = players[i];
				if (!(physicsPlayerController == null))
				{
					ulong num2 = physicsPlayerController.OwnerClientId + 1;
					if (physicsPlayerController.IsDeveloperSpectator || physicsPlayerController.IsAdminHiddenFromLocalViewer)
					{
						num2 |= 0x4000000000000000L;
					}
					num += (ulong)((long)num2 * -4658895280553007687L) ^ (num2 >> 29);
				}
			}
			if (num != 0L)
			{
				return num;
			}
			return 1uL;
		}

		private string BuildCrewRosterSignature(List<CrewRosterEntry> entries)
		{
			StringBuilder stringBuilder = crewRosterSignatureBuilder;
			stringBuilder.Clear();
			stringBuilder.Append(GameLocalization.CurrentCode).Append('|').Append(session != null && session.IsHost);
			foreach (CrewRosterEntry entry in entries)
			{
				stringBuilder.Append('\n').Append(entry.ClientId.ToString(CultureInfo.InvariantCulture)).Append(entry.Kickable ? "+" : "-")
					.Append(entry.Name);
			}
			return stringBuilder.ToString();
		}

		private void RequestCrewKick(ulong clientId, string displayName)
		{
			if (!(session == null) && session.IsHost && clientId != 0L)
			{
				string message = string.Format(CultureInfo.InvariantCulture, "Kick {0} from the crew?", GameLocalization.PlayerText(displayName));
				ShowConfirm(message, () =>
				{
					ConfirmCrewKick(clientId);
				});
			}
		}

		private void ConfirmCrewKick(ulong clientId)
		{
			if (!(session == null) && session.IsHost)
			{
				if (!session.TryKickFromCrew(clientId, out var failure))
				{
					Debug.LogWarning(string.Format("[{0}] Kick of client {1} skipped: {2}", "ProductionCanvasHud", clientId, failure), this);
				}
				crewRosterMembership = 0uL;
			}
		}

		private void BindEndlessRegrowSetting()
		{
			BindCarousel("game_endless_regrow", (int direction) =>
			{
				gameSettingsRegrow = EndlessRegrowSpeeds.Step(gameSettingsRegrow, direction);
				UpdateEndlessRegrowNote();
				RefreshSettings();
			});
		}

		private void RefreshEndlessRegrowRow()
		{
			view.SetSettingsRow("game_endless_regrow", "Endless regrowth", EndlessRegrowSpeeds.Label(gameSettingsRegrow), interactable: true, gameSettingsMode && gameSettingsEndless);
		}

		private void OpenEndlessRegrowSetting(bool fromCreate)
		{
			gameSettingsEndless = (fromCreate ? newGameEndlessMode : (progressService != null && progressService.SlotEndlessHaystack(loadSelectedSlot)));
			gameSettingsRegrow = (fromCreate ? newGameRegrowSpeed : (progressService?.SlotEndlessRegrowSpeed(loadSelectedSlot) ?? EndlessRegrowSpeed.Normal));
			UpdateEndlessRegrowNote();
		}

		private void UpdateEndlessRegrowNote()
		{
			if (gameSettingsEndless && (!(settingsStatus != "These settings are saved with this game.") || !(settingsStatus != "Regrowth faster than Standard never counts toward the leaderboards.")))
			{
				settingsStatus = (EndlessRegrowSpeeds.CountsForLeaderboards(gameSettingsRegrow) ? "These settings are saved with this game." : "Regrowth faster than Standard never counts toward the leaderboards.");
			}
		}

		private bool CommitEndlessRegrowSetting()
		{
			if (!gameSettingsEndless)
			{
				return true;
			}
			if (gameSettingsFromCreate)
			{
				newGameRegrowSpeed = gameSettingsRegrow;
				return true;
			}
			if (progressService != null)
			{
				return progressService.TrySetSlotEndlessRegrowSpeed(loadSelectedSlot, gameSettingsRegrow);
			}
			return false;
		}

		private void ResetEndlessRegrowSetting()
		{
			gameSettingsRegrow = EndlessRegrowSpeed.Normal;
			UpdateEndlessRegrowNote();
		}

		private void ApplyNewGameEndlessRegrow(int slot)
		{
			if (newGameEndlessMode && newGameRegrowSpeed != EndlessRegrowSpeed.Normal)
			{
				progressService.TrySetSlotEndlessRegrowSpeed(slot, newGameRegrowSpeed);
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetJoinFilters()
		{
			joinFilterMode = string.Empty;
			joinFilterMinimumPlayers = 1;
			joinFilterShowFull = false;
			joinFilterLatencies = 7;
		}

		private IReadOnlyList<SteamLobbyBrowserEntry> FilterJoinEntries(IReadOnlyList<SteamLobbyBrowserEntry> all)
		{
			bool flag = joinFilterShowFull || SteamLobbySessionAdapter.CanInspectPlaytestSessions;
			WatchRoyaleServers();
			bool flag2 = royaleServerRows.Count > 0;
			bool flag3 = joinFilterMode == "royale";
			if (all == null || ((!flag2 && !JoinFiltersNarrow) & flag))
			{
				return all;
			}
			joinFiltered.Clear();
			if (flag2)
			{
				AddRoyaleServerRows(joinFiltered, flag);
			}
			if (flag3)
			{
				return joinFiltered;
			}
			foreach (SteamLobbyBrowserEntry item in all)
			{
				if (item != null && JoinLobbyFilters.Matches(item.GameMode, item.InteractiveStreamer, item.MemberCount, item.MemberLimit, item.EstimatedPingMs, joinFilterMode, joinFilterMinimumPlayers, flag, joinFilterLatencies))
				{
					joinFiltered.Add(item);
				}
			}
			return joinFiltered;
		}

		private void ApplyJoinFiltersToSteam()
		{
			if (!(steamLobby == null))
			{
				steamLobby.IncludeFullLobbies = joinFilterShowFull;
				steamLobby.PublicLobbyDistance = JoinLobbyFilters.SearchDistance(joinFilterLatencies);
				RefreshRoyaleServers();
			}
		}

		private void RefreshJoinFilters()
		{
			if (view == null || !view.EnsureJoinFilters(ChooseJoinMode, ChooseJoinMinimumPlayers, ChooseJoinPing, ToggleJoinFilter))
			{
				return;
			}
			string currentCode = GameLocalization.CurrentCode;
			if (joinFilterOptionsLanguage != currentCode)
			{
				joinFilterOptionsLanguage = currentCode;
				joinModeChoices.Clear();
				List<string> list = new List<string> { GameLocalization.Text("Any mode") };
				joinModeChoices.Add(string.Empty);
				if (RoyaleServersOffered)
				{
					joinModeChoices.Add("royale");
					list.Add(GameLocalization.Text("Needle Royale servers"));
				}
				for (int i = 0; i < JoinLobbyFilters.ModeIds.Length; i++)
				{
					string text = JoinLobbyFilters.ModeIds[i];
					if (JoinModeOffered(text))
					{
						joinModeChoices.Add(text);
						list.Add(GameLocalization.Text(JoinLobbyFilters.ModeLabels[i]));
					}
				}
				List<string> list2 = new List<string> { GameLocalization.Text("Any players") };
				for (int j = 2; j <= 6; j++)
				{
					list2.Add(GameLocalization.Format("{0}+ players", j));
				}
				List<string> list3 = new List<string>();
				string[] pingChoiceLabels = JoinLobbyFilters.PingChoiceLabels;
				foreach (string source in pingChoiceLabels)
				{
					list3.Add(GameLocalization.Text(source));
				}
				view.SetJoinFilterOptions(list, list2, list3);
			}
			int num = joinModeChoices.IndexOf(joinFilterMode);
			if (num < 0)
			{
				joinFilterMode = string.Empty;
				num = 0;
			}
			view.SetJoinFilterChoices(num, Mathf.Clamp(joinFilterMinimumPlayers - 1, 0, 5), JoinLobbyFilters.PingChoiceOf(joinFilterLatencies));
			view.SetJoinFilterSwitch("join_filter_full", GameLocalization.Text("Full lobbies"), joinFilterShowFull);
		}

		private static bool JoinModeOffered(string mode)
		{
			switch (mode)
			{
			case "competitive":
				return CompetitiveReleasePolicy.Available;
			case "freeplay":
				return NeedleFreePlayPolicy.Enabled;
			case "streamer":
			case "endless":
			case "legacy":
			case "chill":
				return true;
			case "multi":
				return NeedleMapPolicy.MultiHaystacksAvailable;
			case "impossible":
				return NeedleMapPolicy.FullGameOptions;
			default:
				return true;
			}
		}

		private void ChooseJoinMode(int index)
		{
			string text = ((index >= 0 && index < joinModeChoices.Count) ? joinModeChoices[index] : string.Empty);
			if (!(text == joinFilterMode))
			{
				joinFilterMode = text;
				JoinFiltersChanged(searchAgain: false);
			}
		}

		private void ChooseJoinMinimumPlayers(int index)
		{
			int num = Mathf.Clamp(index + 1, 1, 6);
			if (num != joinFilterMinimumPlayers)
			{
				joinFilterMinimumPlayers = num;
				JoinFiltersChanged(searchAgain: false);
			}
		}

		private void ChooseJoinPing(int index)
		{
			int num = JoinLobbyFilters.PingChoices[Mathf.Clamp(index, 0, JoinLobbyFilters.PingChoices.Length - 1)];
			if (num != joinFilterLatencies)
			{
				int num2 = JoinLobbyFilters.SearchDistance(joinFilterLatencies);
				joinFilterLatencies = num;
				JoinFiltersChanged(num2 != JoinLobbyFilters.SearchDistance(joinFilterLatencies));
			}
		}

		private void ToggleJoinFilter(string id)
		{
			if (!(id != "join_filter_full"))
			{
				joinFilterShowFull = !joinFilterShowFull;
				JoinFiltersChanged(searchAgain: true);
			}
		}

		private void JoinFiltersChanged(bool searchAgain)
		{
			joinSelectedRow = -1;
			joinSearchPagesLeft = ((!(joinFilterMode == "royale")) ? 3 : 0);
			if (searchAgain)
			{
				RefreshJoinBrowser();
			}
			else
			{
				view?.ResetJoinSessionScroll();
			}
			RefreshAll(force: false);
		}

		private string JoinFilteredListStatus(int shown)
		{
			if (joinFilterMode == "royale")
			{
				return RoyaleServerListStatus(shown);
			}
			shown -= ShownRoyaleServerRows();
			IReadOnlyList<SteamLobbyBrowserEntry> readOnlyList = ((!joinFriendsTab) ? steamLobby?.PublicLobbies : steamLobby?.FriendLobbies);
			bool flag = !joinFriendsTab && steamLobby != null && steamLobby.IsRefreshingPublicLobbies;
			if (shown == 0 && !flag && joinSearch.Length == 0 && (readOnlyList?.Count ?? 0) > 0)
			{
				return GameLocalization.Text("No crews match the filters");
			}
			return JoinListStatus(shown);
		}

		internal static string JoinPingLabel(int pingMs)
		{
			object obj;
			switch (JoinLobbyFilters.LatencyOf(pingMs))
			{
			case 0:
				return "-";
			default:
				obj = "#F08A6E";
				break;
			case 2:
				obj = "#E0C070";
				break;
			case 1:
				obj = "#8CE08C";
				break;
			}
			string text = (string)obj;
			return "<color=" + text + ">" + pingMs.ToString(CultureInfo.InvariantCulture) + "</color>";
		}

		private string FitJoinCell(string kind, string text, float room, Func<string, string> cell)
		{
			if (text == null)
			{
				text = string.Empty;
			}
			string currentCode = GameLocalization.CurrentCode;
			if (joinCellFitsLanguage != currentCode)
			{
				joinCellFits.Clear();
				joinCellFitsLanguage = currentCode;
			}
			string key = kind + "\u0001" + text + "\u0001" + room.ToString("0", CultureInfo.InvariantCulture);
			if (joinCellFits.TryGetValue(key, out var value))
			{
				return value;
			}
			value = ((view != null) ? view.FitJoinRowText(text, room, cell) : cell(text));
			if (joinCellFits.Count >= 512)
			{
				joinCellFits.Clear();
			}
			joinCellFits[key] = value;
			return value;
		}

		private string JoinNameCell(SteamLobbyBrowserEntry entry, float room)
		{
			string tags = string.Empty;
			if (SteamLobbySessionAdapter.CanInspectPlaytestSessions && entry.Visibility >= 0)
			{
				tags = "<size=70%><color=" + ((entry.Visibility == 1) ? "#8CE08C" : "#E0B070") + ">" + GameLocalization.Text(LobbyVisibilityTags[Mathf.Clamp(entry.Visibility, 0, 2)]) + "</color></size>  ";
			}
			return FitJoinCell("name" + tags, entry.OwnerName, room, (string owner) => tags + GameLocalization.Format("{0}'s Lobby", GameLocalization.PlayerText(owner)));
		}

		private string JoinSizeCell(bool compatible, string haystackSize, float room)
		{
			if (!compatible)
			{
				return FitJoinCell("incompatible", GameLocalization.Text("Incompatible version"), room, (string text2) => "<color=#FF7777>" + text2 + "</color>");
			}
			string text = (string.IsNullOrWhiteSpace(haystackSize) ? "-" : GameLocalization.Text(haystackSize));
			return FitJoinCell("size", text, room, (string result) => result);
		}

		private string JoinModeCell(SteamLobbyBrowserEntry entry, float room)
		{
			string text = JoinLobbyFilters.ModeLabel(entry?.GameMode);
			if (text.Length > 0 && entry != null && SteamLobbySessionAdapter.IsNeedleStackLobby(entry.LobbyId))
			{
				return FitJoinCell("mode", GameLocalization.Format("{0} (Needle Stack)", GameLocalization.Text(text)), room, (string result) => result);
			}
			return FitJoinCell("mode", (text.Length == 0) ? "-" : GameLocalization.Text(text), room, (string result) => result);
		}

		private static bool IsFullEntry(SteamLobbyBrowserEntry entry)
		{
			if (entry.MemberLimit > 0)
			{
				return entry.MemberCount >= entry.MemberLimit;
			}
			return false;
		}

		private static bool CanJoinEntry(SteamLobbyBrowserEntry entry)
		{
			if (entry != null && entry.IsCompatible)
			{
				if (IsFullEntry(entry))
				{
					return SteamLobbySessionAdapter.CanInspectPlaytestSessions;
				}
				return true;
			}
			return false;
		}

		private static string JoinPlayersLabel(SteamLobbyBrowserEntry entry)
		{
			string text = entry.MemberCount.ToString(CultureInfo.InvariantCulture) + "/" + entry.MemberLimit.ToString(CultureInfo.InvariantCulture);
			if (!IsFullEntry(entry))
			{
				return text;
			}
			return "<color=#FF7777>" + text + "</color>";
		}

		private void PublishSteamGameMode()
		{
			HaystackDirector haystackDirector = haySearchDirector;
			if (!(steamLobby == null) && !(haystackDirector == null) && haystackDirector.IsSpawned && !(Time.unscaledTime < nextGameModePublishAt))
			{
				nextGameModePublishAt = Time.unscaledTime + 2f;
				bool flag = progressService != null && progressService.ActiveNeedleMap == NeedleMap.MultiHaystacks;
				bool legacy = PhysicsHaystackOffered && !flag && !haystackDirector.UsesPhysicsPile && haystackDirector.PileMode == SearchPileMode.NeedleInHay;
				steamLobby.PublishGameMode(JoinLobbyFilters.ModeOf(haystackDirector.IsCompetitive, haystackDirector.IsImpossible, haystackDirector.IsChill, haystackDirector.IsEndless, flag, legacy, haystackDirector.IsFreePlay), haystackDirector.IsStreamerMode);
				steamLobby.PublishNeedleStack(haystackDirector.IsNeedleStack);
			}
		}

		private void StepNewGamePile()
		{
			if (NewGameOffersNeedleStack)
			{
				newGameNeedleStack = !newGameNeedleStack;
				RefreshAll(force: true);
			}
		}

		private void BindNewGamePileControls()
		{
			view.Bind("new_game_pile_prev", StepNewGamePile);
			view.Bind("new_game_pile_next", StepNewGamePile);
		}

		private void RefreshNewGamePileRow()
		{
			bool newGameOffersNeedleStack = NewGameOffersNeedleStack;
			view.SetNewGamePile(newGameOffersNeedleStack, NewGameIsNeedleStack);
			view.SetButton("new_game_pile_prev", "<", newGameOffersNeedleStack, newGameOffersNeedleStack);
			view.SetButton("new_game_pile_next", ">", newGameOffersNeedleStack, newGameOffersNeedleStack);
		}

		private static string NeedleStackSaveLabel(CampaignSlotSummary save, string mode)
		{
			if (!NeedleStackRules.IsNeedleStackSlot((int)save.PileMode, save.PhysicsHaystack))
			{
				return mode;
			}
			return GameLocalization.Format("{0} (Needle Stack)", GameLocalization.Text(mode));
		}

		private void RefreshNeedleStackHealth(bool meters)
		{
			bool flag = meters && haySearchDirector != null && haySearchDirector.IsSpawned && haySearchDirector.IsNeedleStack && ownerVitals != null && ownerVitals.IsSpawned && !ownerVitals.IsDowned && !ownerVitals.IsDead;
			view.SetNeedleStackHealth(flag, flag ? ownerVitals.PresentedHealth : 0, flag ? ownerVitals.EffectiveMaxHealth : 0);
		}

		internal static GameplayRevealStallAction EvaluateGameplayRevealStall(float secondsCovered, float secondsSinceCrewReady, bool worldSpawned, bool localViewReady, float crewLoadTimeoutSeconds)
		{
			if (!(secondsSinceCrewReady >= 45f) && !(secondsCovered >= Mathf.Max(0f, crewLoadTimeoutSeconds) + 45f))
			{
				return GameplayRevealStallAction.Wait;
			}
			if (!(worldSpawned & localViewReady))
			{
				return GameplayRevealStallAction.Leave;
			}
			return GameplayRevealStallAction.Reveal;
		}

		private void ArmGameplayRevealWatchdog()
		{
			gameplayRevealCoveredSince = Time.unscaledTime;
			gameplayRevealCrewReadySince = -1f;
			gameplayRevealStallHandled = false;
		}

		private void UpdateGameplayRevealWatchdog()
		{
			if (RoyaleSession.IsDedicatedServer || !gameplayRevealPending || gameplayRevealStallHandled || !IsGameplayScene)
			{
				return;
			}
			float unscaledTime = Time.unscaledTime;
			if (gameplayRevealCoveredSince < 0f)
			{
				gameplayRevealCoveredSince = unscaledTime;
			}
			NetworkManager networkManager = ((session != null) ? session.NetworkManager : NetworkManager.Singleton);
			bool num = networkManager != null && networkManager.IsListening;
			bool flag = session != null && session.IsLocalSpectatorClient;
			bool flag2 = levelRuntime != null && levelTimer != null && campaignVanHub != null;
			bool flag3 = flag2 && (campaignDirector == null || (campaignDirector.IsCurrentSceneReadyForVan && !campaignDirector.IsTransitionInProgress));
			if (!flag3)
			{
				gameplayRevealCrewReadySince = -1f;
			}
			else if (gameplayRevealCrewReadySince < 0f)
			{
				gameplayRevealCrewReadySince = unscaledTime;
			}
			bool flag4 = (!num | flag) || networkManager.LocalClient?.PlayerObject != null;
			float crewLoadTimeoutSeconds = ((num && networkManager.NetworkConfig != null) ? ((float)networkManager.NetworkConfig.LoadSceneTimeOut) : 0f);
			GameplayRevealStallAction gameplayRevealStallAction = EvaluateGameplayRevealStall(unscaledTime - gameplayRevealCoveredSince, (gameplayRevealCrewReadySince < 0f) ? (-1f) : (unscaledTime - gameplayRevealCrewReadySince), flag2, flag4, crewLoadTimeoutSeconds);
			if (gameplayRevealStallAction == GameplayRevealStallAction.Wait)
			{
				return;
			}
			if (session != null && session.IsServer)
			{
				gameplayRevealStallAction = GameplayRevealStallAction.Reveal;
			}
			gameplayRevealStallHandled = true;
			string text = $"world={flag2}, crewReady={flag3}, view={flag4}, " + $"spectator={flag}, filmCamera={FilmCameraController.IsActive}, " + $"covered={unscaledTime - gameplayRevealCoveredSince:0}s";
			if (gameplayRevealStallAction == GameplayRevealStallAction.Reveal)
			{
				Debug.LogWarning("[ProductionCanvasHud] The loading cover waited too long; showing the world anyway (" + text + ").", this);
				gameplayRevealPending = false;
				if (campaignDirector != null && campaignDirector.IsVanTransitionMasked)
				{
					campaignDirector.CancelVanTransitionMask();
				}
				RefreshAll(force: true);
			}
			else
			{
				Debug.LogWarning("[ProductionCanvasHud] The world never became ready behind the loading cover; leaving the crew (" + text + ").", this);
				LeaveCrew();
				PresentConnectionErrorOnce("Loading the farm stalled. Left the crew and returned to the menu.");
			}
		}

		internal void OpenRoyaleJoinPage()
		{
			joinFriendsTab = false;
			OpenJoinPage();
		}

		private void RefreshRoyaleServers()
		{
			if (RoyaleServersOffered && !(steamLobby == null) && steamLobby.IsAvailable && !steamLobby.IsOfflineMode)
			{
				WatchRoyaleServers();
				RoyaleServerBrowser.Refresh(steamLobby.SteamAppId);
			}
		}

		private void TickRoyaleServers()
		{
			if (royaleServersWatched)
			{
				float now = RoyaleServerBrowser.Now;
				RoyaleServerBrowser.Tick(now);
				if (mainPage == MainPage.Find && lastScreen == "find" && RoyaleServerBrowser.AutoRefreshDue(now))
				{
					RefreshRoyaleServers();
				}
			}
		}

		private void WatchRoyaleServers()
		{
			if (!royaleServersWatched && RoyaleServersOffered)
			{
				royaleServersWatched = true;
				RoyaleServerBrowser.Changed += HandleRoyaleServersChanged;
				RebuildRoyaleServerRows();
			}
		}

		private void HandleRoyaleServersChanged()
		{
			if (this == null)
			{
				RoyaleServerBrowser.Changed -= HandleRoyaleServersChanged;
				return;
			}
			ulong num = SelectedJoinEntryId();
			RebuildRoyaleServerRows();
			joinSelectedRow = ((num == 0L) ? (-1) : JoinEntryIndex(num));
			if (mainPage == MainPage.Find)
			{
				RefreshAll(force: false);
			}
		}

		private void RebuildRoyaleServerRows()
		{
			royaleServerRows.Clear();
			royaleServerOf.Clear();
			string mapName = NeedleHaystackPlayerScale.DisplayName(7);
			foreach (RoyaleServerListing server in RoyaleServerBrowser.Servers)
			{
				SteamLobbyBrowserEntry steamLobbyBrowserEntry = new SteamLobbyBrowserEntry(server.SteamId, server.Name, server.Name, server.Players, server.MaxPlayers, Application.version, mapName, -1, 0L, server.Ping)
				{
					GameMode = ((server.Mode == DedicatedServerMode.Endless) ? "endless" : "royale")
				};
				royaleServerRows.Add(steamLobbyBrowserEntry);
				royaleServerOf[steamLobbyBrowserEntry] = server;
			}
		}

		private void AddRoyaleServerRows(List<SteamLobbyBrowserEntry> shown, bool showFull)
		{
			foreach (SteamLobbyBrowserEntry royaleServerRow in royaleServerRows)
			{
				if (royaleServerOf.TryGetValue(royaleServerRow, out var value) && (value.IsOfficial || !joinFriendsTab) && JoinLobbyFilters.MatchesServerOfMode(value.IsOfficial, value.Players, value.MaxPlayers, value.Ping, joinFilterMode, joinFilterMinimumPlayers, showFull, joinFilterLatencies, value.Mode == DedicatedServerMode.Endless))
				{
					shown.Add(royaleServerRow);
				}
			}
		}

		private ulong SelectedJoinEntryId()
		{
			IReadOnlyList<SteamLobbyBrowserEntry> currentJoinEntries = CurrentJoinEntries;
			if (currentJoinEntries == null || joinSelectedRow < 0 || joinSelectedRow >= currentJoinEntries.Count)
			{
				return 0uL;
			}
			return currentJoinEntries[joinSelectedRow].LobbyId;
		}

		private int JoinEntryIndex(ulong id)
		{
			IReadOnlyList<SteamLobbyBrowserEntry> currentJoinEntries = CurrentJoinEntries;
			if (currentJoinEntries != null)
			{
				for (int i = 0; i < currentJoinEntries.Count; i++)
				{
					if (currentJoinEntries[i] != null && currentJoinEntries[i].LobbyId == id)
					{
						return i;
					}
				}
			}
			return -1;
		}

		private int ShownRoyaleServerRows()
		{
			if (royaleServerOf.Count == 0)
			{
				return 0;
			}
			int num = 0;
			IReadOnlyList<SteamLobbyBrowserEntry> currentJoinEntries = CurrentJoinEntries;
			if (currentJoinEntries != null)
			{
				foreach (SteamLobbyBrowserEntry item in currentJoinEntries)
				{
					if (item != null && royaleServerOf.ContainsKey(item))
					{
						num++;
					}
				}
			}
			return num;
		}

		private void DescribeRoyaleServerRow(SteamLobbyBrowserEntry entry, ref string name, ref string mode, ref string haystack)
		{
			if (entry != null && royaleServerOf.TryGetValue(entry, out var value))
			{
				string badge = (value.IsOfficial ? JoinTag(GameLocalization.Text("Official"), "#F2B54A") : string.Empty);
				name = FitJoinCell("server" + badge, value.Name, ProductionCanvasView.JoinColumnRoom(0), (string text) => badge + GameLocalization.PlayerText(text));
				mode = FitJoinCell("mode", GameLocalization.Text((value.Mode == DedicatedServerMode.Endless) ? JoinLobbyFilters.ModeLabel("endless") : "Needle Royale"), ProductionCanvasView.JoinColumnRoom(1), (string text) => text);
				haystack = FitJoinCell("size", GameLocalization.Text(entry.HaystackSize), ProductionCanvasView.JoinColumnRoom(3), (string text) => text);
			}
		}

		private static string JoinTag(string text, string color)
		{
			return "<size=70%><color=" + color + ">" + text + "</color></size>  ";
		}

		private bool TryJoinRoyaleServerRow(SteamLobbyBrowserEntry entry)
		{
			if (entry == null || !royaleServerOf.TryGetValue(entry, out var server))
			{
				return false;
			}
			if (!server.IsFull || DeveloperAccessPolicy.IsLocalDeveloper)
			{
				RunNetworkOperationAsync(() => JoinRoyaleServerAsync(server));
			}
			return true;
		}

		private async Task JoinRoyaleServerAsync(RoyaleServerListing server)
		{
			if (!(await RoyaleMatchmaking.JoinServerAsync(server.Candidate)) && RoyaleMatchmaking.State == RoyaleMatchmakingState.Failed)
			{
				PresentConnectionErrorOnce(RoyaleMatchmaking.StatusText);
			}
		}

		private string RoyaleServerListStatus(int shown)
		{
			if (shown > 0)
			{
				return GameLocalization.Format((shown == 1) ? "Found {0} Needle Royale server" : "Found {0} Needle Royale servers", shown);
			}
			if (RoyaleServerBrowser.IsRefreshing)
			{
				return GameLocalization.Text("Looking for a Needle Royale server...");
			}
			return GameLocalization.Text((royaleServerRows.Count > 0) ? "No Needle Royale servers match the filters" : "No Needle Royale servers are online right now. Please try again soon.");
		}

		private void BindStreamerModeSettings()
		{
			view.Bind("game_streamer_mode", ToggleStreamerGameSetting);
			for (int i = 0; i < 25; i++)
			{
				int captured = i;
				view.Bind(ProductionCanvasView.StreamerKeyRowId(i), () =>
				{
					BeginStreamerKeyRebind(captured);
				});
			}
			BindStreamerSettingsPage();
		}

		private void ToggleNewGameStreamerMode()
		{
			if (!newGameCompetitive)
			{
				newGameStreamerMode = !newGameStreamerMode;
				RefreshAll(force: true);
			}
		}

		private static string StreamerModeSaveName(string mode)
		{
			if (!string.IsNullOrEmpty(mode))
			{
				return GameLocalization.Text(mode) + " + " + GameLocalization.Text("Interactive Streamer Mode");
			}
			return GameLocalization.Text("Interactive Streamer Mode");
		}

		private void OpenStreamerGameSetting(bool fromCreate)
		{
			gameSettingsStreamer = (fromCreate ? newGameStreamerMode : (progressService != null && progressService.SlotStreamerMode(loadSelectedSlot)));
			if (!fromCreate && progressService != null && progressService.SlotStreamerSave(loadSelectedSlot))
			{
				settingsStatus = (gameSettingsStreamer ? "Interactive Streamer Mode: this save will never count toward achievements or leaderboards." : "This save ran Interactive Streamer Mode, so it still never counts toward achievements or leaderboards.");
			}
		}

		private void ToggleStreamerGameSetting()
		{
			gameSettingsStreamer = !gameSettingsStreamer;
			bool flag = !gameSettingsFromCreate && progressService != null && progressService.SlotStreamerSave(loadSelectedSlot);
			settingsStatus = (gameSettingsStreamer ? "Interactive Streamer Mode: this save will never count toward achievements or leaderboards." : (flag ? "This save ran Interactive Streamer Mode, so it still never counts toward achievements or leaderboards." : "These settings are saved with this game."));
			RefreshSettings();
		}

		private void RefreshStreamerModeSettingsRows(bool keyboardTab)
		{
			view.SetSettingsRow("game_streamer_mode", "Interactive Streamer Mode", OnOff(gameSettingsStreamer), interactable: false, visible: false);
			bool flag = true && (keyboardTab || streamerSettingsMode) && !gameSettingsMode && haySearchDirector != null && haySearchDirector.IsSpawned && haySearchDirector.IsStreamerMode;
			view.SetSettingsRow("streamer_keys_heading", "Interactive Streamer Mode keys", string.Empty, interactable: false, flag);
			LocalStreamerKeyBindings localStreamerKeyBindings = settingsDraft?.streamerKeys ?? LocalStreamerKeyBindings.CreateDefaults();
			for (int i = 0; i < 25; i++)
			{
				string id = ProductionCanvasView.StreamerKeyRowId(i);
				bool flag2 = rebindingStreamerKey == i && rebindOperation != null;
				string text = (flag2 ? "PRESS A KEY..." : HumanizeControlPath(localStreamerKeyBindings.Get(i)));
				string label = ((i == 11) ? StreamerEffects.SourceName(StreamerEffect.NoUpgrades, (settingsDraft?.streamerEffects ?? LocalStreamerEffectSettings.Host).noUpgradesSeconds) : LocalStreamerKeyBindings.KeyName(i));
				view.SetSettingsRow(id, label, text, flag, flag);
				view.SetSettingsBindingIcon(id, flag2 ? null : text);
			}
		}

		private void BeginStreamerKeyRebind(int key)
		{
			if (settingsDraft != null && key >= 0 && key < 35)
			{
				CancelInteractiveRebind();
				LocalGameSettings localGameSettings = settingsDraft;
				if (localGameSettings.streamerKeys == null)
				{
					localGameSettings.streamerKeys = LocalStreamerKeyBindings.CreateDefaults();
				}
				rebindingStreamerKey = key;
				string text = settingsDraft.streamerKeys.Get(key);
				rebindCaptureAction = new InputAction("Capture streamer key", InputActionType.Button);
				string text2 = (string.IsNullOrWhiteSpace(text) ? LocalStreamerKeyBindings.CreateDefaults().Get(key) : text);
				rebindCaptureAction.AddBinding(string.IsNullOrWhiteSpace(text2) ? "<Keyboard>/space" : text2);
				rebindOperation = rebindCaptureAction.PerformInteractiveRebinding(0).WithControlsExcluding("<Gamepad>").WithCancelingThrough("<Keyboard>/escape")
					.WithControlsExcluding("<Pointer>/position")
					.WithControlsExcluding("<Pointer>/delta")
					.OnCancel((InputActionRebindingExtensions.RebindingOperation _) =>
					{
						CompleteStreamerKeyRebind(null);
					})
					.OnComplete((InputActionRebindingExtensions.RebindingOperation operation) =>
					{
						CompleteStreamerKeyRebind(BindingPathFor(operation.selectedControl, gamepad: false));
					});
				settingsStatus = "Waiting for a keyboard or mouse binding for " + LocalStreamerKeyBindings.KeyName(key) + "...";
				rebindOperation.Start();
				RefreshSettings();
			}
		}

		private void CompleteStreamerKeyRebind(string path)
		{
			int num = rebindingStreamerKey;
			rebindingStreamerKey = -1;
			CancelInteractiveRebind(cancel: false);
			if (num < 0 || settingsDraft == null || string.IsNullOrWhiteSpace(path))
			{
				settingsStatus = "Rebinding cancelled.";
			}
			else
			{
				LocalGameSettings localGameSettings = settingsDraft;
				if (!(localGameSettings.streamerKeys ?? (localGameSettings.streamerKeys = LocalStreamerKeyBindings.CreateDefaults())).TrySetUnique(num, path, settingsDraft.keyBindings, out var conflict))
				{
					settingsStatus = "That input is already assigned to " + conflict + ".";
				}
				else
				{
					settingsStatus = LocalStreamerKeyBindings.KeyName(num) + " set to " + HumanizeControlPath(path) + ".";
				}
			}
			RefreshSettings();
		}

		private void TickStreamerMode(bool gameplay)
		{
			bool streamerSessionBlocksRecords = HaystackDirector.StreamerSessionBlocksRecords;
			HaystackDirector haystackDirector = haySearchDirector;
			if (RecoveryIsolation.PlayerRelease || !(gameplay & streamerSessionBlocksRecords) || !(haystackDirector != null) || !haystackDirector.IsSpawned || !haystackDirector.IsServer || !haystackDirector.IsClient || !haystackDirector.IsStreamerMode)
			{
				streamerBackgroundKeys.Update(active: false, null);
				int key;
				while (streamerBackgroundKeys.TryDequeue(out key))
				{
				}
				StopStreamerWebhook();
				if (streamerEffectQueue.Count > 0)
				{
					streamerEffectQueue.Clear();
				}
				if (StreamerKeysPanel.IsOpen)
				{
					StreamerKeysPanel.Hide();
				}
				if (haystackDirector == null || !haystackDirector.IsSpawned)
				{
					streamerNoticeDirector = null;
				}
				return;
			}
			LocalStreamerKeyBindings localStreamerKeyBindings = settingsService?.EffectiveSettings?.streamerKeys ?? LocalStreamerKeyBindings.CreateDefaults();
			LocalStreamerEffectSettings localStreamerEffectSettings = settingsService?.EffectiveSettings?.streamerEffects ?? LocalStreamerEffectSettings.Host;
			SyncStreamerKeyActions(localStreamerKeyBindings);
			if (rebindOperation == null && !ControllerTextEntry.IsOpen && !IsTypingInTextField())
			{
				for (int i = 0; i < 35; i++)
				{
					InputAction inputAction = streamerKeyActions[i];
					if (!RecoveryGiftPanel.IsReservedBinding(localStreamerKeyBindings.Get(i)) && inputAction != null && inputAction.WasPressedThisFrame())
					{
						ReceiveStreamerKey(i, localStreamerKeyBindings, localStreamerEffectSettings);
					}
				}
			}
			streamerBackgroundKeys.Update(!Application.isFocused && rebindOperation == null, localStreamerKeyBindings);
			int key2;
			while (streamerBackgroundKeys.TryDequeue(out key2))
			{
				ReceiveStreamerKey(key2, localStreamerKeyBindings, localStreamerEffectSettings);
			}
			int key3;
			while (streamerBackgroundKeys.TryDequeueRefused(out key3))
			{
				if (streamerKeysTakenNoticed.Add(key3))
				{
					view.ShowGameplayNotice(GameLocalization.Format("{0} only works while the game window is active: another program uses that key.", HumanizeControlPath(localStreamerKeyBindings.Get(key3))), MinimalUiIcons.Get("Speaker"));
				}
			}
			TickStreamerWebhook(localStreamerKeyBindings, localStreamerEffectSettings);
			if (streamerEffectQueue.Count > 0 && Time.unscaledTime >= nextStreamerEffectAt)
			{
				nextStreamerEffectAt = Time.unscaledTime + localStreamerEffectSettings.pressSpacingSeconds;
				StreamerPress streamerPress = streamerEffectQueue.Dequeue();
				bool flag = LiveStreamerWebhook?.showViewerNames ?? true;
				view.NoteStreamerViewer(streamerPress.Effect, flag ? streamerPress.Viewer : null, flag ? streamerPress.Gift : null);
				if (!haystackDirector.ApplyStreamerEffectServer(streamerPress.Effect, streamerPress.Tuning(localStreamerEffectSettings)))
				{
					view.NoteStreamerViewer(streamerPress.Effect, null, null);
					GameplayEventSfx.PlayUiDenied();
					view.ShowGameplayNotice(GameLocalization.Text("The command is unavailable right now."), MinimalUiIcons.Get("Speaker"));
				}
			}
			if (streamerNoticeDirector != haystackDirector && view.TutorialOverlayAllowed)
			{
				streamerNoticeDirector = haystackDirector;
				view.ShowGameplayNotice(GameLocalization.Format("Interactive Streamer Mode is on. Press {0} to show the streamer keys.", HumanizeControlPath(localStreamerKeyBindings.Get(24))), MinimalUiIcons.Get("Speaker"));
			}
			StreamerKeysPanel.Present(view, localStreamerKeyBindings, view.TutorialOverlayAllowed, StreamerKeyName);
		}

		private void ReceiveStreamerKey(int key, LocalStreamerKeyBindings keys, LocalStreamerEffectSettings tuning)
		{
			StreamerKeysPanel.NoteReceived(key);
			if (key == 24)
			{
				StreamerKeysPanel.Toggle();
			}
			else
			{
				if (streamerEffectQueue.Count >= tuning.queueLimit)
				{
					return;
				}
				if (key >= 0 && key < 24)
				{
					streamerEffectQueue.Enqueue(new StreamerPress((StreamerEffect)key));
					return;
				}
				LocalStreamerExtraEvent localStreamerExtraEvent = keys?.ExtraEvent(key);
				if (localStreamerExtraEvent != null && localStreamerExtraEvent.InUse)
				{
					streamerEffectQueue.Enqueue(new StreamerPress((StreamerEffect)localStreamerExtraEvent.effect, localStreamerExtraEvent.amount));
				}
			}
		}

		private void RefreshStreamerModeHud(bool needleSearch)
		{
			HaystackDirector haystackDirector = (needleSearch ? haySearchDirector : null);
			string text = ((haystackDirector == null || !haystackDirector.ExcludedFromRecords) ? null : (haystackDirector.IsStreamerMode ? GameLocalization.Text("Interactive Streamer Mode") : GameLocalization.Text("Streamer save: no achievements or leaderboards")));
			view.SetPinnedGameplayNotice("streamer_mode", text, MinimalUiIcons.Get("Speaker"));
			view.SetStreamerWatermark(haystackDirector != null && (haystackDirector.IsStreamerMode || ModdedGame.Detected));
		}

		private void SyncStreamerKeyActions(LocalStreamerKeyBindings keys)
		{
			for (int i = 0; i < 35; i++)
			{
				string text = keys.Get(i) ?? string.Empty;
				if (streamerKeyActions[i] == null || !string.Equals(streamerKeyPaths[i], text, StringComparison.Ordinal))
				{
					streamerKeyActions[i]?.Dispose();
					streamerKeyActions[i] = null;
					streamerKeyPaths[i] = text;
					if (text.Length != 0)
					{
						InputAction inputAction = new InputAction("Streamer key " + i, InputActionType.Button);
						inputAction.AddBinding(text);
						inputAction.Enable();
						streamerKeyActions[i] = inputAction;
					}
				}
			}
		}

		private static bool IsTypingInTextField()
		{
			EventSystem current = EventSystem.current;
			GameObject gameObject = ((current != null) ? current.currentSelectedGameObject : null);
			if (gameObject != null && gameObject.TryGetComponent<TMP_InputField>(out var component))
			{
				return component.isFocused;
			}
			return false;
		}

		private void DisposeStreamerKeyActions()
		{
			for (int i = 0; i < streamerKeyActions.Length; i++)
			{
				streamerKeyActions[i]?.Dispose();
				streamerKeyActions[i] = null;
				streamerKeyPaths[i] = null;
			}
			StopStreamerWebhook();
		}

		private static string StreamerAmount(float value, bool money)
		{
			if (!(value <= 0f))
			{
				return (money ? "$" : string.Empty) + ((long)Math.Round(value)).ToString("N0", GameLocalization.Culture);
			}
			return GameLocalization.Text("Auto");
		}

		private static string StreamerDecimal(float value, string format)
		{
			return value.ToString(format, CultureInfo.InvariantCulture);
		}

		private static StreamerSetting StreamerAmountSetting(string id, string label, bool money, Func<LocalStreamerEffectSettings, int> get, Action<LocalStreamerEffectSettings, int> set)
		{
			return new StreamerSetting
			{
				Id = id,
				Label = label,
				Automatic = true,
				WholeNumber = true,
				Table = (money ? StreamerMoneySteps : StreamerHaySteps),
				TypedMinimum = (money ? 1 : 100),
				TypedMaximum = (money ? 1000000 : 100000000),
				Get = (LocalStreamerEffectSettings s) => get(s),
				Set = (LocalStreamerEffectSettings s, float v) =>
				{
					set(s, Mathf.RoundToInt(v));
				},
				Format = (float v) => StreamerAmount(v, money)
			};
		}

		private static StreamerSetting StreamerRangeSetting(string id, string label, float minimum, float maximum, float step, string format, Func<LocalStreamerEffectSettings, float> get, Action<LocalStreamerEffectSettings, float> set, bool whole = false)
		{
			return new StreamerSetting
			{
				Id = id,
				Label = label,
				Minimum = minimum,
				Maximum = maximum,
				Step = step,
				TypedMinimum = minimum,
				TypedMaximum = maximum,
				WholeNumber = whole,
				Get = get,
				Set = set,
				Format = (float v) => StreamerDecimal(v, format)
			};
		}

		private static StreamerSetting StreamerSpeedSetting(string id, string label, float minimum, float maximum, float step, Func<LocalStreamerEffectSettings, float> get, Action<LocalStreamerEffectSettings, float> set)
		{
			return new StreamerSetting
			{
				Id = id,
				Label = label,
				Minimum = minimum * 100f,
				Maximum = maximum * 100f,
				Step = step * 100f,
				TypedMinimum = minimum * 100f,
				TypedMaximum = maximum * 100f,
				WholeNumber = true,
				Get = (LocalStreamerEffectSettings s) => Mathf.Round(get(s) * 100f),
				Set = (LocalStreamerEffectSettings s, float v) =>
				{
					set(s, v / 100f);
				},
				Format = (float v) => Mathf.RoundToInt(v) + "%"
			};
		}

		private static StreamerSetting StreamerToggleSetting(string id, string label, Func<LocalStreamerEffectSettings, bool> get, Action<LocalStreamerEffectSettings, bool> set)
		{
			return new StreamerSetting
			{
				Id = id,
				Label = label,
				Toggle = true,
				Minimum = 0f,
				Maximum = 1f,
				Step = 1f,
				TypedMinimum = 0f,
				TypedMaximum = 1f,
				WholeNumber = true,
				Get = (LocalStreamerEffectSettings s) => (!get(s)) ? 0f : 1f,
				Set = (LocalStreamerEffectSettings s, float v) =>
				{
					set(s, v >= 0.5f);
				},
				Format = (float v) => OnOff(v >= 0.5f)
			};
		}

		private static string StreamerSettingsHeading(string id)
		{
			return id switch
			{
				"streamer_heading_hay" => "Hay", 
				"streamer_heading_money" => "Money", 
				"streamer_heading_speed" => "Speed", 
				"streamer_heading_effects" => "Upgrades and needle rain", 
				"streamer_heading_chaos" => "Chaos", 
				"streamer_heading_extra" => "Extra events", 
				_ => "Gifts and alerts", 
			};
		}

		private void BindStreamerSettingsPage()
		{
			view.Bind("pause_streamer", OpenStreamerSettings);
			BindStreamerWebhookRows();
			StreamerSetting[] streamerSettings = StreamerSettings;
			foreach (StreamerSetting setting in streamerSettings)
			{
				BindStreamerSetting(setting);
			}
			for (int j = 0; j < 10; j++)
			{
				BindStreamerExtraEvent(j);
			}
		}

		private static StreamerSetting StreamerExtraAmountSetting(StreamerEffect effect)
		{
			string text;
			switch (effect)
			{
			case StreamerEffect.SaveHaystack:
				return StreamerSavesPerPress;
			case StreamerEffect.AddHay:
				text = "streamer_hay_added";
				break;
			case StreamerEffect.RemoveHay:
				text = "streamer_hay_removed";
				break;
			case StreamerEffect.AddMoney:
				text = "streamer_money_given";
				break;
			case StreamerEffect.RemoveMoney:
				text = "streamer_money_taken";
				break;
			case StreamerEffect.SlowMovement:
				text = "streamer_slow_seconds";
				break;
			case StreamerEffect.SpeedBoost:
				text = "streamer_fast_seconds";
				break;
			case StreamerEffect.NoUpgrades:
				text = "streamer_lock_seconds";
				break;
			case StreamerEffect.NeedleRain:
				text = "streamer_rain_seconds";
				break;
			case StreamerEffect.ResetHaystack:
				text = "streamer_reset_delay";
				break;
			case StreamerEffect.MoonJump:
				text = "streamer_moon_seconds";
				break;
			case StreamerEffect.Nightfall:
				text = "streamer_night_seconds";
				break;
			default:
				text = null;
				break;
			}
			string id = text;
			if (id != null)
			{
				return Array.Find(StreamerSettings, (StreamerSetting setting) => setting.Id == id);
			}
			return null;
		}

		private LocalStreamerExtraEvent StreamerExtraDraft(int index)
		{
			if (settingsDraft == null)
			{
				settingsDraft = settingsService?.CreateSettingsDraft() ?? new LocalGameSettings();
			}
			LocalGameSettings localGameSettings = settingsDraft;
			if (localGameSettings.streamerKeys == null)
			{
				localGameSettings.streamerKeys = LocalStreamerKeyBindings.CreateDefaults();
			}
			int key = 25 + index;
			if (settingsDraft.streamerKeys.ExtraEvent(key) == null)
			{
				settingsDraft.streamerKeys.Set(key, string.Empty);
			}
			return settingsDraft.streamerKeys.ExtraEvent(key);
		}

		private void BindStreamerExtraEvent(int index)
		{
			BindCarousel(ProductionCanvasView.StreamerExtraRowId(index), (int direction) =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					LocalStreamerExtraEvent localStreamerExtraEvent = StreamerExtraDraft(index);
					int num = (localStreamerExtraEvent.InUse ? localStreamerExtraEvent.effect : (-1));
					int num2 = Mathf.Clamp(num + direction, -1, 23);
					if (num2 != num)
					{
						if (num2 < 0)
						{
							localStreamerExtraEvent.effect = -1;
							localStreamerExtraEvent.key = string.Empty;
							localStreamerExtraEvent.amount = 0;
						}
						else
						{
							localStreamerExtraEvent.effect = num2;
							localStreamerExtraEvent.amount = StreamerDraft(draft).AmountOf((StreamerEffect)num2);
						}
					}
				});
			});
			view.Bind(ProductionCanvasView.StreamerExtraKeyRowId(index), () =>
			{
				BeginStreamerKeyRebind(25 + index);
			});
			if (!view.TryGetSettingsRow(ProductionCanvasView.StreamerExtraAmountRowId(index), out var row) || row.slider == null)
			{
				return;
			}
			row.slider.minValue = 0f;
			row.slider.wholeNumbers = true;
			row.slider.onValueChanged.AddListener((float position) =>
			{
				MutateDraft((LocalGameSettings _) =>
				{
					LocalStreamerExtraEvent localStreamerExtraEvent = StreamerExtraDraft(index);
					if (localStreamerExtraEvent.InUse)
					{
						StreamerSetting streamerSetting = StreamerExtraAmountSetting((StreamerEffect)localStreamerExtraEvent.effect);
						if (streamerSetting != null)
						{
							localStreamerExtraEvent.amount = Mathf.RoundToInt(streamerSetting.ValueAt(Mathf.RoundToInt(position)));
						}
					}
				});
			});
			row.input?.onEndEdit.AddListener((string text) =>
			{
				LocalStreamerExtraEvent extra = StreamerExtraDraft(index);
				StreamerSetting setting = (extra.InUse ? StreamerExtraAmountSetting((StreamerEffect)extra.effect) : null);
				if (setting != null && TryParseStreamerNumber(text, setting.WholeNumber, out var typed))
				{
					MutateDraft((LocalGameSettings _) =>
					{
						extra.amount = Mathf.RoundToInt(setting.FromTyped(typed));
					});
				}
				else
				{
					RefreshSettings();
				}
			});
		}

		private void RefreshStreamerExtraRows(bool page, LocalStreamerEffectSettings values)
		{
			LocalStreamerKeyBindings localStreamerKeyBindings = settingsDraft?.streamerKeys ?? LocalStreamerKeyBindings.CreateDefaults();
			view.SetSettingsRow("streamer_heading_extra", StreamerSettingsHeading("streamer_heading_extra"), string.Empty, interactable: false, page);
			bool flag = false;
			for (int i = 0; i < 10; i++)
			{
				int num = 25 + i;
				LocalStreamerExtraEvent localStreamerExtraEvent = localStreamerKeyBindings.ExtraEvent(num);
				bool flag2 = localStreamerExtraEvent?.InUse ?? false;
				bool flag3 = page && (flag2 || !flag);
				if (page && !flag2)
				{
					flag = true;
				}
				StreamerEffect streamerEffect = (flag2 ? ((StreamerEffect)localStreamerExtraEvent.effect) : StreamerEffect.AddHay);
				view.SetSettingsRow(ProductionCanvasView.StreamerExtraRowId(i), LocalStreamerKeyBindings.ExtraEventName(i), flag2 ? StreamerEffects.SourceName(streamerEffect, (streamerEffect == StreamerEffect.NoUpgrades) ? ((float)localStreamerExtraEvent.amount) : values.noUpgradesSeconds) : "OFF", interactable: true, flag3);
				StreamerSetting streamerSetting = (flag2 ? StreamerExtraAmountSetting(streamerEffect) : null);
				string id = ProductionCanvasView.StreamerExtraAmountRowId(i);
				string text = ((streamerSetting != null) ? StreamerKeysPanel.ExtraAmountText(streamerEffect, localStreamerExtraEvent.amount) : string.Empty);
				view.SetSettingsRow(id, streamerSetting?.Label ?? string.Empty, text, interactable: true, flag3 && streamerSetting != null);
				if (flag3 && streamerSetting != null && view.TryGetSettingsRow(id, out var row) && row.slider != null)
				{
					row.slider.maxValue = streamerSetting.Positions - 1;
					view.SetSettingsSlider(id, streamerSetting.PositionOf(localStreamerExtraEvent.amount), text);
				}
				string id2 = ProductionCanvasView.StreamerExtraKeyRowId(i);
				bool flag4 = rebindingStreamerKey == num && rebindOperation != null;
				string text2 = (flag4 ? "PRESS A KEY..." : HumanizeControlPath(localStreamerKeyBindings.Get(num)));
				view.SetSettingsRow(id2, string.Format(CultureInfo.InvariantCulture, "Extra event {0} key", i + 1), text2, interactable: true, flag3 & flag2);
				view.SetSettingsBindingIcon(id2, flag4 ? null : text2);
			}
		}

		private void BindStreamerSetting(StreamerSetting setting)
		{
			if (setting.Toggle)
			{
				view.Bind(setting.Id, () =>
				{
					MutateDraft((LocalGameSettings draft) =>
					{
						LocalStreamerEffectSettings localStreamerEffectSettings = StreamerDraft(draft);
						setting.Set(localStreamerEffectSettings, (setting.Get(localStreamerEffectSettings) >= 0.5f) ? 0f : 1f);
					});
				});
			}
			else
			{
				if (!view.TryGetSettingsRow(setting.Id, out var row) || row.slider == null)
				{
					return;
				}
				row.slider.minValue = 0f;
				row.slider.maxValue = setting.Positions - 1;
				row.slider.wholeNumbers = true;
				row.slider.onValueChanged.AddListener((float position) =>
				{
					MutateDraft((LocalGameSettings draft) =>
					{
						setting.Set(StreamerDraft(draft), setting.ValueAt(Mathf.RoundToInt(position)));
					});
				});
				row.input?.onEndEdit.AddListener((string text) =>
				{
					if (TryParseStreamerNumber(text, setting.WholeNumber, out var typed))
					{
						MutateDraft((LocalGameSettings draft) =>
						{
							setting.Set(StreamerDraft(draft), setting.FromTyped(typed));
						});
					}
					else
					{
						RefreshSettings();
					}
				});
			}
		}

		private static LocalStreamerEffectSettings StreamerDraft(LocalGameSettings draft)
		{
			return draft.streamerEffects ?? (draft.streamerEffects = LocalStreamerEffectSettings.CreateDefaults());
		}

		internal static bool TryParseStreamerNumber(string text, bool wholeNumber, out float value)
		{
			value = 0f;
			StringBuilder stringBuilder = new StringBuilder();
			int num = -1;
			string text2 = text ?? string.Empty;
			foreach (char c in text2)
			{
				if (c >= '0' && c <= '9')
				{
					stringBuilder.Append(c);
				}
				else if (!wholeNumber && (c == '.' || c == ','))
				{
					num = stringBuilder.Length;
				}
			}
			if (stringBuilder.Length == 0)
			{
				return false;
			}
			if (float.TryParse((num > 0 && num < stringBuilder.Length) ? (stringBuilder.ToString(0, num) + "." + stringBuilder.ToString(num, stringBuilder.Length - num)) : stringBuilder.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
			{
				return !float.IsInfinity(value);
			}
			return false;
		}

		private void OpenStreamerSettings()
		{
			if (CanOpenStreamerSettings)
			{
				OpenSettings(fromGameplay: true);
				tabBeforeStreamerSettings = settingsTab;
				streamerSettingsMode = true;
				settingsTab = SettingsTab.Streamer;
				settingsStatus = "These settings change what each streamer key does.";
				RefreshAll(force: true);
			}
		}

		private void LeaveStreamerSettings()
		{
			if (streamerSettingsMode)
			{
				streamerSettingsMode = false;
				settingsTab = ((tabBeforeStreamerSettings == SettingsTab.Streamer) ? SettingsTab.General : tabBeforeStreamerSettings);
			}
		}

		private void ResetStreamerSettingsDefaults()
		{
			CancelInteractiveRebind();
			if (settingsDraft == null)
			{
				settingsDraft = settingsService?.CreateSettingsDraft() ?? new LocalGameSettings();
			}
			settingsDraft.streamerEffects = LocalStreamerEffectSettings.CreateDefaults();
			settingsDraft.streamerKeys = LocalStreamerKeyBindings.CreateDefaults();
			settingsService?.PreviewAudioSettings(settingsDraft);
			settingsStatus = "Defaults loaded. Apply to keep them.";
			RefreshSettings();
		}

		private static string GiftGuideLabel => GameLocalization.Text("Gift panel");

		private static string EngagementProgressLabel => GameLocalization.Text("Likes / comments progress");

		private static void ToggleEngagementProgress()
		{
			RecoveryAudienceEvents.EngagementProgressVisible = !RecoveryAudienceEvents.EngagementProgressVisible;
		}

		private static void ToggleGiftGuide()
		{
			RecoveryAudienceEvents.GiftGuideVisible = !RecoveryAudienceEvents.GiftGuideVisible;
		}

		private void RefreshAudienceHudPauseActions()
		{
			view.SetButton("pause_gift_guide", GiftGuideLabel + " · " + ColoredOnOff(RecoveryAudienceEvents.GiftGuideVisible));
			view.SetButton("pause_engagement_progress", EngagementProgressLabel + " · " + ColoredOnOff(RecoveryAudienceEvents.EngagementProgressVisible));
		}

		private void RefreshStreamerPauseAction()
		{
			bool canOpenStreamerSettings = CanOpenStreamerSettings;
			view.SetButton("pause_streamer", "Streamer settings", canOpenStreamerSettings, canOpenStreamerSettings);
		}

		private void RefreshStreamerSettingsRows()
		{
			bool flag = streamerSettingsMode;
			RefreshStreamerWebhookRows(flag);
			(string, bool)[] streamerSettingRows = ProductionCanvasView.StreamerSettingRows;
			for (int i = 0; i < streamerSettingRows.Length; i++)
			{
				(string, bool) tuple = streamerSettingRows[i];
				var (id, _) = tuple;
				if (tuple.Item2)
				{
					view.SetSettingsRow(id, StreamerSettingsHeading(id), string.Empty, interactable: false, flag);
				}
			}
			LocalStreamerEffectSettings localStreamerEffectSettings = settingsDraft?.streamerEffects ?? LocalStreamerEffectSettings.Host;
			StreamerSetting[] streamerSettings = StreamerSettings;
			foreach (StreamerSetting streamerSetting in streamerSettings)
			{
				float num = streamerSetting.Get(localStreamerEffectSettings);
				string text = streamerSetting.Format(num);
				view.SetSettingsRow(streamerSetting.Id, streamerSetting.Label, text, interactable: true, flag);
				if (flag && !streamerSetting.Toggle)
				{
					view.SetSettingsSlider(streamerSetting.Id, streamerSetting.PositionOf(num), text);
				}
			}
			RefreshStreamerExtraRows(flag, localStreamerEffectSettings);
		}

		private void TickStreamerWebhook(LocalStreamerKeyBindings keys, LocalStreamerEffectSettings tuning)
		{
			LocalStreamerWebhookSettings liveStreamerWebhook = LiveStreamerWebhook;
			if (liveStreamerWebhook == null || !liveStreamerWebhook.enabled)
			{
				StopStreamerWebhook();
				return;
			}
			if (streamerWebhook == null)
			{
				streamerWebhook = new StreamerWebhookListener();
			}
			if (streamerWebhookRetry || streamerWebhookTriedPort != liveStreamerWebhook.port || !string.Equals(streamerWebhookTriedToken, liveStreamerWebhook.token, StringComparison.Ordinal))
			{
				streamerWebhookRetry = false;
				streamerWebhookTriedPort = liveStreamerWebhook.port;
				streamerWebhookTriedToken = liveStreamerWebhook.token;
				if (!streamerWebhook.Start(liveStreamerWebhook.port, liveStreamerWebhook.token))
				{
					Debug.LogWarning(string.Format("[{0}] TikFinity connection: port {1} is {2}.", "ProductionCanvasHud", liveStreamerWebhook.port, streamerWebhook.Status));
				}
				if (settingsOpen)
				{
					RefreshSettings();
				}
			}
			StreamerWebhookCall call;
			while (streamerWebhook.TryDequeue(out call))
			{
				ReceiveStreamerCall(call, keys, tuning);
			}
		}

		private void StopStreamerWebhook()
		{
			if (streamerWebhook == null)
			{
				return;
			}
			if (streamerWebhook.Status != StreamerWebhookListener.State.Off)
			{
				streamerWebhook.Stop();
				if (settingsOpen)
				{
					RefreshSettings();
				}
			}
			StreamerWebhookCall call;
			while (streamerWebhook.TryDequeue(out call))
			{
			}
			streamerWebhookTriedPort = -1;
			streamerWebhookTriedToken = null;
		}

		private void ReceiveStreamerCall(StreamerWebhookCall call, LocalStreamerKeyBindings keys, LocalStreamerEffectSettings tuning)
		{
			StreamerKeysPanel.NoteReceived(call.Key);
			for (int i = 0; i < call.Count; i++)
			{
				if (streamerEffectQueue.Count >= tuning.queueLimit)
				{
					break;
				}
				if (call.Key >= 0 && call.Key < 24)
				{
					streamerEffectQueue.Enqueue(new StreamerPress((StreamerEffect)call.Key, call.Viewer, call.Gift));
					continue;
				}
				LocalStreamerExtraEvent localStreamerExtraEvent = keys?.ExtraEvent(call.Key);
				if (localStreamerExtraEvent != null && localStreamerExtraEvent.InUse)
				{
					streamerEffectQueue.Enqueue(new StreamerPress((StreamerEffect)localStreamerExtraEvent.effect, localStreamerExtraEvent.amount, call.Viewer, call.Gift));
					continue;
				}
				break;
			}
		}

		private LocalStreamerWebhookSettings StreamerWebhookDraft()
		{
			if (settingsDraft == null)
			{
				settingsDraft = settingsService?.CreateSettingsDraft() ?? new LocalGameSettings();
			}
			LocalGameSettings localGameSettings = settingsDraft;
			return localGameSettings.streamerWebhook ?? (localGameSettings.streamerWebhook = new LocalStreamerWebhookSettings());
		}

		private void BindStreamerWebhookRows()
		{
			view.Bind("streamer_tikfinity", () =>
			{
				MutateDraft((LocalGameSettings _) =>
				{
					LocalStreamerWebhookSettings localStreamerWebhookSettings = StreamerWebhookDraft();
					localStreamerWebhookSettings.enabled = !localStreamerWebhookSettings.enabled;
					localStreamerWebhookSettings.Normalize();
				});
			});
			view.Bind("streamer_tikfinity_names", () =>
			{
				MutateDraft((LocalGameSettings _) =>
				{
					LocalStreamerWebhookSettings localStreamerWebhookSettings = StreamerWebhookDraft();
					localStreamerWebhookSettings.showViewerNames = !localStreamerWebhookSettings.showViewerNames;
				});
			});
			view.Bind("streamer_tikfinity_status", () =>
			{
				LocalStreamerWebhookSettings liveStreamerWebhook = LiveStreamerWebhook;
				if (liveStreamerWebhook != null && liveStreamerWebhook.enabled && streamerWebhook != null && streamerWebhook.Status != StreamerWebhookListener.State.Listening)
				{
					streamerWebhookRetry = true;
					settingsStatus = GameLocalization.Format("Trying port {0} again...", liveStreamerWebhook.port);
					RefreshSettings();
				}
			});
			view.Bind("streamer_tikfinity_new_links", () =>
			{
				MutateDraft((LocalGameSettings _) =>
				{
					StreamerWebhookDraft().token = StreamerWebhook.NewToken();
					settingsStatus = GameLocalization.Text("New links made. Press Apply, then paste every link into TikFinity again.");
				});
			});
			if (view.TryGetSettingsRow("streamer_tikfinity_port", out var row) && row.input != null)
			{
				row.input.onEndEdit.AddListener((string text) =>
				{
					if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var typed))
					{
						MutateDraft((LocalGameSettings _) =>
						{
							StreamerWebhookDraft().port = Mathf.Clamp(typed, 1024, 65535);
						});
					}
					else
					{
						RefreshSettings();
					}
				});
			}
			foreach (int item in ProductionCanvasView.StreamerWebhookKeys())
			{
				int captured = item;
				view.Bind(ProductionCanvasView.StreamerWebhookLinkRowId(item), () =>
				{
					CopyStreamerWebhookLink(captured);
				});
				view.Bind(ProductionCanvasView.StreamerWebhookTestId(item), () =>
				{
					TestStreamerWebhookKey(captured);
				});
			}
		}

		private void CopyStreamerWebhookLink(int key)
		{
			LocalStreamerWebhookSettings localStreamerWebhookSettings = StreamerWebhookDraft();
			LocalStreamerWebhookSettings liveStreamerWebhook = LiveStreamerWebhook;
			if (liveStreamerWebhook == null || !liveStreamerWebhook.enabled || !localStreamerWebhookSettings.SameConnection(liveStreamerWebhook))
			{
				GameplayEventSfx.PlayUiDenied();
				settingsStatus = GameLocalization.Text("Press Apply first, then copy the link.");
				RefreshSettings();
			}
			else
			{
				GUIUtility.systemCopyBuffer = StreamerWebhook.Url(liveStreamerWebhook.port, liveStreamerWebhook.token, key);
				settingsStatus = GameLocalization.Format("Link copied: {0}. Paste it into a TikFinity action.", StreamerWebhookKeyName(key));
				RefreshSettings();
			}
		}

		private void TestStreamerWebhookKey(int key)
		{
			LocalStreamerEffectSettings tuning = settingsService?.EffectiveSettings?.streamerEffects ?? LocalStreamerEffectSettings.Host;
			LocalStreamerKeyBindings keys = settingsService?.EffectiveSettings?.streamerKeys ?? LocalStreamerKeyBindings.CreateDefaults();
			ReceiveStreamerCall(new StreamerWebhookCall(key, 1, null, null), keys, tuning);
			settingsStatus = GameLocalization.Format("Test sent: {0}. Close the settings to watch it.", StreamerWebhookKeyName(key));
			RefreshSettings();
		}

		private string StreamerWebhookKeyName(int key)
		{
			if (!LocalStreamerKeyBindings.IsExtraKey(key))
			{
				return StreamerEffects.LocalizedName((StreamerEffect)key, (settingsDraft?.streamerEffects ?? LocalStreamerEffectSettings.Host).noUpgradesSeconds);
			}
			return GameLocalization.Format("Extra event {0}", key - 25 + 1);
		}

		private string StreamerWebhookStatusText(LocalStreamerWebhookSettings draft)
		{
			LocalStreamerWebhookSettings liveStreamerWebhook = LiveStreamerWebhook;
			if (!draft.enabled)
			{
				return "OFF";
			}
			if (liveStreamerWebhook == null || !draft.SameConnection(liveStreamerWebhook))
			{
				return "Press Apply to connect";
			}
			return (streamerWebhook?.Status ?? StreamerWebhookListener.State.Off) switch
			{
				StreamerWebhookListener.State.Listening => GameLocalization.Format("Listening on port {0}", streamerWebhook.Port), 
				StreamerWebhookListener.State.PortInUse => GameLocalization.Format("Port {0} is in use", liveStreamerWebhook.port), 
				StreamerWebhookListener.State.Failed => GameLocalization.Text("Could not connect"), 
				_ => GameLocalization.Format("Listening on port {0}", liveStreamerWebhook.port), 
			};
		}

		private void RefreshStreamerWebhookRows(bool page)
		{
			LocalStreamerWebhookSettings localStreamerWebhookSettings = settingsDraft?.streamerWebhook ?? new LocalStreamerWebhookSettings();
			view.SetSettingsRow("streamer_heading_tikfinity", "TikFinity connection", string.Empty, interactable: false, page);
			view.SetStreamerWebhookHelp(0, "Turn the connection on and press Apply, then copy the link of each effect you want below.", page);
			view.SetStreamerWebhookHelp(1, "In TikFinity, open Actions & Events, create an action, turn on Trigger Webhook and paste the link.", page);
			view.SetStreamerWebhookHelp(2, "Then create an event in TikFinity (a gift, a follow, likes or a chat command) that runs the action.", page);
			view.SetSettingsRow("streamer_tikfinity", "Connect to TikFinity", OnOff(localStreamerWebhookSettings.enabled), interactable: true, page);
			view.SetSettingsRow("streamer_tikfinity_status", "Status", StreamerWebhookStatusText(localStreamerWebhookSettings), interactable: true, page);
			bool flag = page && localStreamerWebhookSettings.enabled;
			if (flag)
			{
				view.SkinStreamerWebhookTestPills();
			}
			string text = localStreamerWebhookSettings.port.ToString(CultureInfo.InvariantCulture);
			view.SetSettingsRow("streamer_tikfinity_port", "Port", text, interactable: true, flag);
			if (flag)
			{
				view.SetSettingsSlider("streamer_tikfinity_port", 0f, text);
			}
			view.SetSettingsRow("streamer_tikfinity_names", "Viewer names in alerts", OnOff(localStreamerWebhookSettings.showViewerNames), interactable: true, flag);
			view.SetSettingsRow("streamer_tikfinity_new_links", "Secret links", "Make new links", interactable: true, flag);
			LocalStreamerKeyBindings localStreamerKeyBindings = settingsDraft?.streamerKeys ?? LocalStreamerKeyBindings.CreateDefaults();
			float noUpgradesSeconds = (settingsDraft?.streamerEffects ?? LocalStreamerEffectSettings.Host).noUpgradesSeconds;
			foreach (int item in ProductionCanvasView.StreamerWebhookKeys())
			{
				bool flag2 = LocalStreamerKeyBindings.IsExtraKey(item);
				bool visible = flag && (!flag2 || (localStreamerKeyBindings.ExtraEvent(item)?.InUse ?? false));
				string label = (flag2 ? LocalStreamerKeyBindings.ExtraEventName(item - 25) : StreamerEffects.SourceName((StreamerEffect)item, noUpgradesSeconds));
				view.SetSettingsRow(ProductionCanvasView.StreamerWebhookLinkRowId(item), label, "Copy link", interactable: true, visible);
				view.SetButton(ProductionCanvasView.StreamerWebhookTestId(item), "Test", interactable: true, visible);
			}
		}

		private void BeginStartupCover()
		{
			if (!studioTitleShown && !Application.isBatchMode && view != null && view.ShowStudioTitleCard())
			{
				studioTitleShown = true;
				studioTitleElapsed = 0f;
				studioBootCoverUntil = menuCoverUntil;
				menuCoverUntil = Mathf.Max(menuCoverUntil, Time.unscaledTime + 3f);
			}
		}

		private void UpdateStudioTitleCard()
		{
			if (studioTitleElapsed >= 0f && view != null)
			{
				studioTitleElapsed += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
				if (studioTitleElapsed < 3f && !StudioTitleSkipPressed())
				{
					view.SetStudioTitleCardAlpha(ProductionCanvasView.StudioTitleCardAlpha(studioTitleElapsed));
					menuCoverUntil = Mathf.Max(menuCoverUntil, Time.unscaledTime + 3f - studioTitleElapsed);
				}
				else
				{
					studioTitleElapsed = -1f;
					view.HideStudioTitleCard();
					menuCoverUntil = studioBootCoverUntil;
				}
			}
		}

		private static bool StudioTitleSkipPressed()
		{
			Keyboard current = Keyboard.current;
			if (current != null && current.anyKey.wasPressedThisFrame)
			{
				return true;
			}
			Mouse current2 = Mouse.current;
			if (current2 != null && (current2.leftButton.wasPressedThisFrame || current2.rightButton.wasPressedThisFrame || current2.middleButton.wasPressedThisFrame))
			{
				return true;
			}
			foreach (Gamepad item in Gamepad.all)
			{
				if (item.buttonSouth.wasPressedThisFrame || item.buttonEast.wasPressedThisFrame || item.buttonWest.wasPressedThisFrame || item.buttonNorth.wasPressedThisFrame || item.startButton.wasPressedThisFrame || item.selectButton.wasPressedThisFrame || item.leftShoulder.wasPressedThisFrame || item.rightShoulder.wasPressedThisFrame)
				{
					return true;
				}
			}
			return false;
		}

		private void TickTextChat(bool gameplay, bool menusOpen)
		{
			if (!gameplay)
			{
				if (textChat != null)
				{
					textChat.Clear();
				}
				return;
			}
			if (textChat == null)
			{
				textChat = GetComponent<CrewTextChat>();
				if (textChat == null)
				{
					textChat = base.gameObject.AddComponent<CrewTextChat>();
				}
			}
			bool flag = ownerPlayer != null && ownerPlayer.IsSpawned && !ownerPlayer.IsDeveloperSpectator && !FilmCameraController.IsActive && !ControllerTextEntry.IsOpen && !HelicopterRescuePresentation.IsCinematicPlaying && !NeedleVictoryCinematic.BlocksGameplay;
			textChat.SetShown(CrewTextChat.IsLocalOpen || (flag && !menusOpen));
			if (!((CrewTextChat.IsLocalOpen || !flag) | menusOpen) && rebindOperation == null && !textChat.ClosedThisFrame && !PhysicsPlayerController.TextEntryFocused())
			{
				Keyboard current = Keyboard.current;
				if (current != null && (current.enterKey.wasPressedThisFrame || current.numpadEnterKey.wasPressedThisFrame))
				{
					textChat.Open(ownerPlayer);
				}
			}
		}

		public static bool CanAffordVanCartUnitForPresentation(bool developerPreview, int currentCartTotal, int nextUnitPrice, long crewBank)
		{
			if (!developerPreview)
			{
				return (long)Mathf.Max(0, currentCartTotal) + (long)Mathf.Max(0, nextUnitPrice) <= Math.Max(0L, crewBank);
			}
			return true;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStudioTitleShown()
		{
			studioTitleShown = false;
		}

		private void Awake()
		{
            activeHud=this;
			RebuildVanThumbnailLookup();
			ResolvePersistentReferences();
			view?.EnsureNeedleDifficultyControls();
			view?.EnsureLoadVisibilityControls();
			view?.EnsureSaveSlotList();
			BindControls();
			menuCoverUntil = Time.unscaledTime + 1.75f;
			menuRevealAfterRenderedFrame = Time.renderedFrameCount + 2;
			view?.ShowLoadingImmediately();
			view?.ShowOnly("loading");
			BeginStartupCover();
			view?.SetVanTransitionVisible(visible: false);
			view?.SetVanTransitionStatus(string.Empty);
		}

		private void OnEnable()
		{
			SkinInventory.Instance.Redeemed += HandleSkinRedeemed;
			SceneManager.activeSceneChanged += HandleSceneChanged;
			SubscribeServices();
			ResolveOwnerReferences();
			DemoReleasePolicy.PresentationChanged += HandleChanged;
			ShaderWarmupGate.StateChanged += HandleChanged;
			GameLocalization.LanguageChanged += HandleChanged;
			RefreshAll(force: true);
			PresentConnectionErrorIfNeeded();
		}

		private void OnDisable()
		{
			if (SkinInventory.Existing != null)
			{
				SkinInventory.Existing.Redeemed -= HandleSkinRedeemed;
			}
			CommitWardrobeAppearance();
			if (view != null && view.WardrobeCharacterPreview != null)
			{
				view.WardrobeCharacterPreview.PartSelected -= HandleWardrobePreviewPartSelected;
				view.WardrobeCharacterPreview.PartHovered -= HandleWardrobePreviewPartHovered;
				view.ClearWardrobePreview();
			}
			SceneManager.activeSceneChanged -= HandleSceneChanged;
			DemoReleasePolicy.PresentationChanged -= HandleChanged;
			ShaderWarmupGate.StateChanged -= HandleChanged;
			GameLocalization.LanguageChanged -= HandleChanged;
			UnsubscribeServices();
			SetOwnerVitals(null);
			SetOwnerSuit(null);
			CancelInteractiveRebind();
			DisposeStreamerKeyActions();
		}

		private void HandleSkinRedeemed(SkinReward reward)
		{
			if (reward != null)
			{
				view?.ShowSkinUnlocked(reward);
			}
		}

		private void Update()
		{
			if (view != null && view.JournalOpen)
			{
				if ((Keyboard.current?.escapeKey.wasPressedThisFrame ?? false) || (Gamepad.current?.buttonEast.wasPressedThisFrame ?? false))
					view.CloseJournal();
				return;
			}
			view?.ApplyHudScale(settingsService?.EffectiveSettings?.hudScale ?? 1f);
			UpdateStudioTitleCard();
			CommitWardrobeAppearanceIfDue();
			TryPresentPendingConnectionError();
			bool areDeveloperSettingsAvailable = DeveloperAccessPolicy.AreDeveloperSettingsAvailable;
			if (!developerFeatureAvailabilityKnown || areDeveloperSettingsAvailable != lastDeveloperFeatureAvailable)
			{
				developerFeatureAvailabilityKnown = true;
				lastDeveloperFeatureAvailable = areDeveloperSettingsAvailable;
				view?.SetButton("settings_dev", "DEV", areDeveloperSettingsAvailable, areDeveloperSettingsAvailable);
			}
			bool flag = session == null || campaignDirector == null || progressService == null || settingsService == null;
			bool flag2 = IsGameplayScene && (levelRuntime == null || levelTimer == null || campaignVanHub == null);
			NetworkManager networkManager = ((session != null) ? session.NetworkManager : NetworkManager.Singleton);
			bool flag3 = session != null && session.IsLocalSpectatorClient;
			bool flag4 = networkManager != null && networkManager.IsListening && !flag3 && (ownerItems == null || ownerVoice == null || ownerHands == null || ownerPlayer == null || ownerVitals == null);
			if ((flag | flag2 | flag4) && Time.unscaledTime >= nextReferenceRefresh)
			{
				nextReferenceRefresh = Time.unscaledTime + 0.35f;
				if (flag)
				{
					ResolvePersistentReferences();
				}
				if (flag2)
				{
					ResolveSceneReferences();
				}
				if (flag4)
				{
					ResolveOwnerReferences();
				}
				ApplyVoiceSettings();
				RefreshAll(force: false);
			}
			bool flag5 = session != null && session.IsListening;
			if (flag5 != wasSessionListening)
			{
				wasSessionListening = flag5;
				if (!flag5)
				{
					mainPage = MainPage.Root;
					CancelConfirm();
					menuCoverUntil = Time.unscaledTime + 1.25f;
					if (IsDepartingWorldScene && view != null)
					{
						BeginSceneExitCover();
					}
				}
				RefreshAll(force: false);
			}
			UpdateSceneExitCover();
			if (menuCoverUntil > 0f && Time.unscaledTime >= menuCoverUntil)
			{
				menuCoverUntil = 0f;
				RefreshAll(force: false);
			}
			if (lastScreen == "loading" && !IsGameplayScene && IsMenuRevealReady())
			{
				RefreshAll(force: false);
			}
			if (gameplayRevealPending && IsGameplayRevealReady())
			{
				gameplayRevealPending = false;
				RefreshAll(force: false);
			}
			UpdateGameplayRevealWatchdog();
			bool flag6 = IsGameplayScene || IsFinalArenaScene;
			FirstTimeShopTutorial.Tick(progressService, view, ownerPlayer, IsGameplayScene && !(haySearchDirector && haySearchDirector.FarmTasksActive));
			if (!flag6)
			{
				string text = lastScreen;
				if ((text == "main" || text == "load") && !networkOperationInProgress && pendingConfirmAction == null && progressService != null && progressService.HasCloudSaveConflict && !cloudConflictShown)
				{
					cloudConflictShown = true;
					ShowConfirm(GameLocalization.Format("Choose which saves to use. Both copies will be kept.\nThis PC: {0}\nSteam Cloud: {1}", progressService.CloudSaveLastPlayed(remote: false), progressService.CloudSaveLastPlayed(remote: true)), () =>
					{
						progressService.ResolveCloudSaveConflict(useCloud: true);
					});
					pendingAlternativeAction = () =>
					{
						progressService.ResolveCloudSaveConflict(useCloud: false);
					};
					view.SetButton("confirm_yes", "Steam Cloud");
					view.SetButton("confirm_no", "This PC");
					goto IL_049a;
				}
			}
			if (!flag6)
			{
				string text = lastScreen;
				if ((text == "main" || text == "load") && !networkOperationInProgress && pendingConfirmAction == null && progressService != null && !progressService.HasCloudSaveConflict && progressService.TryTakeBackupRestoreNotice(out var notice))
				{
					ShowNotice(notice);
				}
			}
			goto IL_049a;
			IL_049a:
			bool flag7 = flag6 && campaignVanHub != null && campaignVanHub.IsNeedlePartyWipePending;
			Mouse current = Mouse.current;
			if (flag7 && (settingsService == null || !settingsService.IsPauseMenuOpen) && !settingsOpen)
			{
				Gamepad current2 = Gamepad.current;
				bool flag8 = current2 != null && (current2.buttonSouth.isPressed || current2.leftTrigger.isPressed || current2.rightTrigger.isPressed);
				bool flag9 = current2 != null && (current2.buttonSouth.wasPressedThisFrame || current2.leftTrigger.wasPressedThisFrame || current2.rightTrigger.wasPressedThisFrame);
				if ((current == null || !current.leftButton.isPressed) && !flag8)
				{
					needlePartyWipeClickArmed = true;
				}
				if (needlePartyWipeClickArmed && ((current?.leftButton.wasPressedThisFrame ?? false) | flag9))
				{
					needlePartyWipeClickArmed = false;
					campaignVanHub.TryRequestNeedlePartyRespawnOwner();
				}
			}
			else
			{
				needlePartyWipeClickArmed = false;
			}
			bool flag10 = flag3 || (ownerPlayer != null && ownerPlayer.IsDeveloperSpectator);
			bool flag11 = flag3 && IsGameplayScene && gameplayRevealPending && !FilmCameraController.IsActive;
			if ((flag6 & flag10) && (!spectatorFilmAutoEntered | flag11) && !HelicopterRescuePresentation.IsCinematicPlaying)
			{
				FilmCameraController filmCameraController = GetComponent<FilmCameraController>();
				if (filmCameraController == null)
				{
					filmCameraController = base.gameObject.AddComponent<FilmCameraController>();
				}
				if (!FilmCameraController.IsActive)
				{
					if (flag3)
					{
						filmCameraController.EnterNetworkSpectatorView();
					}
					else
					{
						filmCameraController.Toggle();
					}
				}
				spectatorFilmAutoEntered = FilmCameraController.IsActive;
				RefreshAll(force: false);
			}
			else if (!flag10)
			{
				spectatorFilmAutoEntered = false;
			}
			Keyboard current3 = Keyboard.current;
			bool flag12 = ((settingsService != null) ? settingsService.WasBindingPressedThisFrame(GameBindingAction.Pause) : (current3?.escapeKey.wasPressedThisFrame ?? false));
			int num;
			if (flag6 && !settingsOpen)
			{
				LocalPauseSettingsService localPauseSettingsService = settingsService;
				if ((object)localPauseSettingsService == null || !localPauseSettingsService.IsPauseMenuOpen)
				{
					CampaignVanHub obj = campaignVanHub;
					if (((object)obj == null || !obj.IsConsoleOpenLocal) && !CrewUpgradeMenu.IsLocalOpen && !HopperSettingsMenu.IsLocalOpen && !VanWardrobeLocker.IsLocalOpen && pendingConfirmAction == null && !PlayerFeedbackForm.IsLocalOpen)
					{
						num = (DevAdminPanel.IsLocalOpen ? 1 : 0);
						goto IL_070f;
					}
				}
			}
			num = 1;
			goto IL_070f;
			IL_070f:
			bool flag13 = (byte)num != 0;
			bool num2 = flag12;
			int num3;
			if (flag13)
			{
				Gamepad current4 = Gamepad.current;
				num3 = (((current4 != null && current4.buttonEast.wasPressedThisFrame) || (SteamInputRuntime.Instance?.MenuBackPressedThisFrame ?? false)) ? 1 : 0);
			}
			else
			{
				num3 = 0;
			}
			flag12 = (byte)((num2 ? 1u : 0u) | (uint)num3) != 0;
			if (HelicopterRescuePresentation.IsCinematicPlaying)
			{
				flag12 = false;
			}
			if (flag6 && !flag13 && FirstTimeShopTutorial.CardShown && settingsService != null)
			{
				FirstTimeShopTutorial.SkipKeyToken = CompactKeyToken(BindingKey(GameBindingAction.Pause));
				if (flag12)
				{
					tutorialSkipHeldSince = Time.unscaledTime;
					flag12 = false;
				}
			}
			if (tutorialSkipHeldSince >= 0f)
			{
				bool flag14 = (settingsService != null && settingsService.IsBindingPressed(GameBindingAction.Pause)) || (FirstTimeShopTutorial.SkipKeyToken == "ESC" && current3 != null && current3.escapeKey.isPressed);
				if (flag14 && Time.unscaledTime - tutorialSkipHeldSince >= 1f)
				{
					FirstTimeShopTutorial.SkipAll();
					tutorialSkipHeldSince = -1f;
				}
				else if (!flag14)
				{
					Debug.Log($"[TutorialSkip] pause key released after {Time.unscaledTime - tutorialSkipHeldSince:0.00}s; treated as a pause tap");
					tutorialSkipHeldSince = -1f;
					flag12 = true;
				}
			}
			if (ControllerTextEntry.IsOpen || GridCursorSelectable.CapturesBack)
			{
				flag12 = false;
			}
			if (CrewTextChat.IsLocalOpen & flag12)
			{
				CrewTextChat.Active.Close();
				flag12 = false;
			}
			bool flag15 = campaignVanHub != null && campaignVanHub.IsConsoleOpenLocal;
			if ((view.LanguageDropdown != null && view.LanguageDropdown.IsExpanded) & flag12)
			{
				view.LanguageDropdown.Hide();
				flag12 = false;
			}
			if (HopperSettingsMenu.IsLocalOpen & flag12)
			{
				HopperSettingsMenu.Active.Close();
				flag12 = false;
			}
			if (CrewUpgradeMenu.IsLocalOpen & flag12)
			{
				CrewUpgradeMenu.Active.Close();
				flag12 = false;
			}
			if (PlayerFeedbackForm.IsLocalOpen & flag12)
			{
				PlayerFeedbackForm.Active.Close();
			}
			else if (DevAdminPanel.IsLocalOpen & flag12)
			{
				GetComponent<DevAdminPanel>()?.Close();
			}
			else if (VanWardrobeLocker.IsLocalOpen & flag12)
			{
				CloseWardrobe();
			}
			else if ((pendingConfirmAction != null) & flag12)
			{
				CancelConfirm();
			}
			else if ((settingsOpen && rebindOperation == null) & flag12)
			{
				ApplySettings(close: true);
			}
			else if ((flag6 && !flag7 && rebindOperation == null) & flag12)
			{
				if (FilmCameraController.IsActive && !flag10)
				{
					FilmCameraController.ExitActive();
				}
				else if (flag15)
				{
					campaignVanHub.CloseLocalConsole();
				}
				else
				{
					TogglePause();
				}
			}
			if (flag13 && pendingConfirmAction == null && rebindOperation == null && !ControllerTextEntry.IsOpen)
			{
				int step = ControllerMenuTabs.Step;
				int triggerStep = ControllerMenuTabs.TriggerStep;
				if (step != 0)
				{
					CycleMenuTabs(step, flag6);
				}
				if (triggerStep != 0 && !flag6 && !settingsOpen && mainPage == MainPage.Leaderboards)
				{
					steamLeaderboards?.CycleMode(triggerStep);
					RefreshAll(force: false);
				}
				if (triggerStep != 0 && settingsOpen && settingsTab == SettingsTab.Keybinds && rebindOperation == null)
				{
					SelectControlsTab((controlsTab == ControlsTab.Keyboard) ? ControlsTab.Controller : ControlsTab.Keyboard);
					GameplayEventSfx.PlayUiPressed();
				}
			}
			ownerVoice?.SetPushToTalkPressed(flag6 && settingsService != null && !PhysicsPlayerController.TextEntryFocused() && settingsService.IsBindingPressed(GameBindingAction.PushToTalk));
			if (((DeveloperAccessPolicy.AreDeveloperSettingsAvailable && !HelicopterRescuePresentation.IsCinematicPlaying) & flag6) && current3 != null && current3.f10Key.wasPressedThisFrame)
			{
				DevAdminPanel devAdminPanel = GetComponent<DevAdminPanel>();
				if (devAdminPanel == null)
				{
					devAdminPanel = base.gameObject.AddComponent<DevAdminPanel>();
				}
				devAdminPanel.Toggle();
			}
			if ((MarketingStagingController.IsDeveloperFeatureAvailable & flag6) && current3 != null && current3.f9Key.wasPressedThisFrame && !flag15 && !settingsOpen && pendingConfirmAction == null && (settingsService == null || !settingsService.IsPauseMenuOpen))
			{
				FilmCameraController filmCameraController2 = GetComponent<FilmCameraController>();
				if (filmCameraController2 == null)
				{
					filmCameraController2 = base.gameObject.AddComponent<FilmCameraController>();
				}
				filmCameraController2.Toggle();
				RefreshAll(force: false);
			}
			if (!flag6 && !settingsOpen)
			{
				if (flag12 && mainPage != MainPage.Root && (session == null || !session.IsListening))
				{
					mainPage = MainPage.Root;
					RefreshAll(force: true);
				}
				else if (current3 != null && string.Equals(lastScreen, "find", StringComparison.Ordinal))
				{
					if (current3.f5Key.wasPressedThisFrame)
					{
						RefreshJoinBrowser();
						RefreshAll(force: false);
					}
					if (DeveloperAccessPolicy.IsLocalDeveloper && current3.f6Key.wasPressedThisFrame)
					{
						DeveloperAccessPolicy.JoinAsSpectator = !DeveloperAccessPolicy.JoinAsSpectator;
						RefreshAll(force: false);
					}
					if (current3.xKey.wasPressedThisFrame && !IsTypingInTextField())
					{
						JoinSelectedBrowserRow();
					}
				}
			}
			bool flag16 = settingsService != null && settingsService.IsPauseMenuOpen;
			bool hasResult = HasResult;
			bool isLocalOpen = VanWardrobeLocker.IsLocalOpen;
			bool isLocalOpen2 = DevAdminPanel.IsLocalOpen;
			bool flag17 = (haySearchDirector && (haySearchDirector.ShowingClearingResult || haySearchDirector.ShowingFarmNeedleReveal)) || flag6 && (((((flag16 || pendingConfirmAction != null || connectionErrorModalVisible) | hasResult | flag15 | isLocalOpen | isLocalOpen2) || PlayerFeedbackForm.IsLocalOpen || CrewUpgradeMenu.IsLocalOpen || HopperSettingsMenu.IsLocalOpen) | flag7) || NeedleVictoryCinematic.BlocksGameplay || CrewTextChat.IsLocalOpen);
			flag17 |= HaystackDirector.ActiveLocalDirector?.IsFarmOpeningPlaying == true;
			if (flag17 != menuInputMode)
			{
				menuInputMode = flag17;
				SetLocalPlayerMenuInput(flag17);
			}
			TickTextChat(flag6, (((flag16 || settingsOpen || pendingConfirmAction != null || connectionErrorModalVisible) | hasResult | flag15 | isLocalOpen | isLocalOpen2) || PlayerFeedbackForm.IsLocalOpen || CrewUpgradeMenu.IsLocalOpen || HopperSettingsMenu.IsLocalOpen) | flag7);
			TickCrewRoster();
			TickStreamerMode(IsGameplayScene);
			bool flag18 = (!flag6 | flag17) || settingsOpen;
			SetCursor(flag18);
			if (((!NeedleVictoryCinematic.BlocksGameplay && (settingsService?.LastInputWasGamepad ?? false)) & flag18) && Time.unscaledTime >= vanControllerSelectionAllowedAt)
			{
				view.EnsureControllerSelection();
			}
			UpdateDownedBanner(flag16 || settingsOpen || pendingConfirmAction != null);
			UpdateJobSummary();
			UpdateJoinWatchdog();
			TickRoyaleServers();
			bool detected = flag6 && !flag16 && !flag15 && !settingsOpen && !FilmCameraController.IsActive && !DevAdminPanel.HideGameplayHud && (ownerVitals == null || (!ownerVitals.IsDowned && !ownerVitals.IsDead)) && ownerVoice != null && ownerVoice.IsSpeakingForPresentation;
			view?.SetMicrophoneActivity(detected, (ownerVoice != null) ? ownerVoice.PresentationVoiceLevel : 0f);
			int num4;
			if (flag6 && !flag17 && !settingsOpen && !hasResult && !FilmCameraController.IsActive && !DevAdminPanel.HideGameplayHud && ownerPlayer != null && !ownerPlayer.IsCollapsed && !ownerPlayer.IsDeveloperSpectator)
			{
				GameNetworkSession gameNetworkSession = session;
				if ((object)gameNetworkSession == null || !gameNetworkSession.IsLocalSpectatorClient)
				{
					num4 = ((haySearchDirector == null || !haySearchDirector.IsRescueBoarded(ownerPlayer.OwnerClientId)) ? 1 : 0);
					goto IL_0ede;
				}
			}
			num4 = 0;
			goto IL_0ede;
			IL_0ede:
			bool flag19 = (byte)num4 != 0;
			HayTool hayTool = ((flag19 && haySearchDirector != null) ? haySearchDirector.GetEquippedTool(ownerPlayer.OwnerClientId) : HayTool.None);
			int fuel = 0;
			bool visible = flag19 && haySearchDirector != null && haySearchDirector.TryGetJetpackFuel(ownerPlayer.OwnerClientId, out fuel, out var _);
			view.SetJetpackFuel(visible, (float)fuel / 100f);
			bool flag20 = flag19 && hayTool == HayTool.Fan;
			view.SetFanCharge(flag20, flag20 ? haySearchDirector.GetEquippedFanCharge(ownerPlayer.OwnerClientId) : 0f);
			RefreshNeedleStackHealth(flag19);
			bool flag21 = flag19 && (hayTool == HayTool.None || hayTool == HayTool.Hands);
			view.SetDefaultControlHints(flag21, flag21, flag19, BindingKey(GameBindingAction.LeftGrab), BindingKey(GameBindingAction.RightGrab), BindingKey(GameBindingAction.PushToTalk));
			if (flag6 && !flag16 && !hasResult && !flag15)
			{
				RefreshTimer();
				RefreshInteractionPrompt();
			}
			else if (flag6 & flag15)
			{
				RefreshVanDeliveryCountdown();
			}
		}

		private void BindControls()
		{
			if (view == null)
			{
				return;
			}
			view.SetSteamOnlyNetworking(steamOnly: true);
			view.Bind("create", StartDefaultCampaign);
			view.Bind("load", ContinueDefaultCampaign);
			view.Bind("find", OpenJoinPage);
			view.Bind("leaderboards", OpenLeaderboardPage);
			view.Bind("settings", () =>
			{
				OpenSettings(fromGameplay: false);
			});
			view.Bind("join_discord", OpenDiscordInvite);
			view.Bind("report_bugs", OpenBugReport);
			view.Bind("quit", () =>
			{
				ShowConfirm("QUIT THE GAME?", Application.Quit);
			});
			view.Bind("confirm_yes", RunConfirmedAction);
			view.Bind("confirm_no", RunAlternativeAction);
			view.Bind("back_from_create", CloseCreatePage);
			view.Bind("back_from_find", () =>
			{
				mainPage = MainPage.Root;
				RefreshAll(force: true);
			});
			view.Bind("back_from_load", () =>
			{
				mainPage = MainPage.Root;
				RefreshAll(force: true);
			});
			view.Bind("back_from_leaderboards", () =>
			{
				mainPage = MainPage.Root;
				RefreshAll(force: true);
			});
			view.Bind("leaderboard_refresh", RefreshLeaderboard);
			view.Bind("leaderboard_time", () =>
			{
				steamLeaderboards?.SelectMetric(LeaderboardMetric.NeedleTime);
				RefreshAll(force: false);
			});
			view.Bind("leaderboard_hay", () =>
			{
				steamLeaderboards?.SelectMetric(LeaderboardMetric.Hay);
				RefreshAll(force: false);
			});
			view.Bind("leaderboard_money", () =>
			{
				steamLeaderboards?.SelectMetric(LeaderboardMetric.Money);
				RefreshAll(force: false);
			});
			view.Bind("leaderboard_clear", () =>
			{
				steamLeaderboards?.SelectMetric(LeaderboardMetric.ClearTime);
				RefreshAll(force: false);
			});
			view.Bind("leaderboard_mode_prev", () =>
			{
				steamLeaderboards?.CycleMode(-1);
				RefreshAll(force: false);
			});
			view.Bind("leaderboard_mode_next", () =>
			{
				steamLeaderboards?.CycleMode(1);
				RefreshAll(force: false);
			});
			view.Bind("leaderboard_mode", () =>
			{
				steamLeaderboards?.CycleMode(1);
				RefreshAll(force: false);
			});
			view.Bind("leaderboard_crew_prev", () =>
			{
				steamLeaderboards?.CycleLeaderboardHaystackSize(-1);
				RefreshAll(force: false);
			});
			view.Bind("leaderboard_crew_next", () =>
			{
				steamLeaderboards?.CycleLeaderboardHaystackSize(1);
				RefreshAll(force: false);
			});
			view.Bind("leaderboard_crew", () =>
			{
				steamLeaderboards?.CycleLeaderboardHaystackSize(1);
				RefreshAll(force: false);
			});
			view.Bind("new_game_visibility_prev", () =>
			{
				CycleNewGameVisibility(-1);
			});
			view.Bind("new_game_visibility_next", () =>
			{
				CycleNewGameVisibility(1);
			});
			view.Bind("new_game_difficulty_prev", () =>
			{
				CycleNewGameDifficulty(-1);
			});
			view.Bind("new_game_difficulty_next", () =>
			{
				CycleNewGameDifficulty(1);
			});
			view.Bind("new_game_level_prev", () =>
			{
				CycleNewGameLevel(-1);
			});
			view.Bind("new_game_level_next", () =>
			{
				CycleNewGameLevel(1);
			});
			view.Bind("new_game_mode_prev", () =>
			{
				StepNewGameMode(-1);
			});
			view.Bind("new_game_mode_next", () =>
			{
				StepNewGameMode(1);
			});
			view.Bind("new_game_players_prev", () =>
			{
				CycleNewGameTargetPlayerCount(-1);
			});
			view.Bind("new_game_players_next", () =>
			{
				CycleNewGameTargetPlayerCount(1);
			});
			view.Bind("new_game_streamer_prev", ToggleNewGameStreamerMode);
			view.Bind("new_game_streamer_next", ToggleNewGameStreamerMode);
			BindNewGamePileControls();
			view.Bind("new_game_start", StartNewGame);
			for (int num = 0; num < 50; num++)
			{
				int slotIndex = num;
				view.Bind($"load_slot_{num}", () =>
				{
					SelectLoadSlot(slotIndex);
				});
			}
			view.Bind("load_game", LoadSelectedSave);
			view.Bind("delete_game", DeleteSelectedSave);
			view.Bind("new_game_settings", () =>
			{
				OpenGameSettings(fromCreate: true);
			});
			view.Bind("load_game_settings", () =>
			{
				OpenGameSettings(fromCreate: false);
			});
			view.Bind("load_game_visibility_prev", () =>
			{
				CycleLoadVisibility(-1);
			});
			view.Bind("load_game_visibility_next", () =>
			{
				CycleLoadVisibility(1);
			});
			view.Bind("join_tab_friends", () =>
			{
				SelectJoinTab(friends: true);
			});
			view.Bind("join_tab_public", () =>
			{
				SelectJoinTab(friends: false);
			});
			view.Bind("refresh_lobbies", RefreshJoinBrowser);
			view.Bind("join_selected", JoinSelectedBrowserRow);
			view.Bind("join_previous_page", () =>
			{
				ChangeJoinPage(-1);
			});
			view.Bind("join_next_page", () =>
			{
				ChangeJoinPage(1);
			});
			for (int num2 = 0; num2 < 8; num2++)
			{
				int lobbyIndex = num2;
				view.Bind($"join_lobby_{num2}", () =>
				{
					SelectJoinRow(joinPage * 8 + lobbyIndex);
				});
			}
			view.Bind("start_expedition", StartPreferredCampaignLevel);
			view.Bind("invite", () =>
			{
				steamLobby?.ShowInviteOverlay();
			});
			view.Bind("suit_color", OpenWardrobe);
			view.Bind("leave", () =>
			{
				ShowConfirm("LEAVE THE CREW?", LeaveCrew);
			});
			view.Bind("main_journal", () => view.OpenJournal("main_journal"));
			view.Bind("pause_journal", () => view.OpenJournal("pause_journal"));
			view.Bind("pause_resume", ClosePause);
			view.Bind("pause_engagement_progress", () =>
			{
				ToggleEngagementProgress();
				RefreshAudienceHudPauseActions();
			});
			view.Bind("pause_gift_guide", () =>
			{
				ToggleGiftGuide();
				RefreshAudienceHudPauseActions();
			});
			view.Bind("pause_reset", () =>
			{
				ownerPlayer?.RequestUnstuckOwner();
				ClosePause();
			});
			view.Bind("pause_invite", () =>
			{
				steamLobby?.ShowInviteOverlay();
			});
			view.Bind("pause_settings", () =>
			{
				OpenSettings(fromGameplay: true);
			});
			view.Bind("pause_report_bugs", OpenBugReport);
			view.Bind("pause_leave", () =>
			{
				ShowConfirm("LEAVE THE CREW?", LeaveFromPause);
			});
			view.Bind("van_close", CloseVanTerminal);
			view.Bind("van_cart_clear", ClearVanCart);
			view.Bind("van_order", SubmitVanOrder);
			WardrobeCharacterPreview wardrobeCharacterPreview = view.WardrobeCharacterPreview;
			if (wardrobeCharacterPreview != null)
			{
				wardrobeCharacterPreview.PartSelected -= HandleWardrobePreviewPartSelected;
				wardrobeCharacterPreview.PartSelected += HandleWardrobePreviewPartSelected;
				wardrobeCharacterPreview.PartHovered -= HandleWardrobePreviewPartHovered;
				wardrobeCharacterPreview.PartHovered += HandleWardrobePreviewPartHovered;
			}
			if (view.WardrobeColorPicker != null)
			{
				view.WardrobeColorPicker.ColorChanged -= HandleWardrobeColorPicked;
				view.WardrobeColorPicker.ColorChanged += HandleWardrobeColorPicked;
			}
			for (int num3 = 0; num3 < 12; num3++)
			{
				int paletteIndex = num3;
				view.Bind($"wardrobe_palette_{num3}", () =>
				{
					SelectWardrobePalette(paletteIndex);
				});
			}
			for (int num4 = 0; num4 < WardrobeExpressions.Length; num4++)
			{
				CrewFaceExpression expression = WardrobeExpressions[num4];
				view.Bind($"wardrobe_face_{num4}", () =>
				{
					SelectWardrobeExpression(expression);
				});
			}
			view.Bind("wardrobe_close", CloseWardrobe);
			for (int num5 = 0; num5 < 48; num5++)
			{
				int cardIndex = num5;
				view.Bind($"van_product_{num5}", () =>
				{
					AdjustVanCartFromCard(cardIndex, 1);
				});
				view.Bind($"van_product_remove_{num5}", () =>
				{
					AdjustVanCartFromCard(cardIndex, -1);
				});
			}
			view.VanSortDropdown?.onValueChanged.AddListener(HandleVanSortChanged);
			view.VanSearchInput?.onValueChanged.AddListener(HandleVanSearchChanged);
			view.Bind("result_primary", HandleResultPrimary);
			view.Bind("result_lobby", ReturnToLobby);
			view.Bind("settings_previous", () =>
			{
				StepSelectedSetting(-1);
			});
			view.Bind("settings_next", () =>
			{
				StepSelectedSetting(1);
			});
			view.Bind("settings_toggle", ToggleSelectedSetting);
			view.Bind("settings_defaults", ResetSettingsDefaults);
			view.Bind("settings_apply", () =>
			{
				ApplySettings(close: false);
			});
			view.Bind("settings_back", CloseSettings);
			view.SetButton("settings_back", "ESC  BACK");
			view.Bind("settings_save", () =>
			{
				ApplySettings(close: true);
			});
			view.Bind("settings_dev", () =>
			{
				if (DeveloperAccessPolicy.AreDeveloperSettingsAvailable)
				{
					DevAdminPanel devAdminPanel = GetComponent<DevAdminPanel>();
					if (devAdminPanel == null)
					{
						devAdminPanel = base.gameObject.AddComponent<DevAdminPanel>();
					}
					devAdminPanel.Toggle();
				}
			});
			view.SetButton("settings_dev", "DEV", DeveloperAccessPolicy.AreDeveloperSettingsAvailable, DeveloperAccessPolicy.AreDeveloperSettingsAvailable);
			view.Bind("settings_general", () =>
			{
				SelectSettingsTab(SettingsTab.General);
			});
			view.Bind("settings_graphics", () =>
			{
				SelectSettingsTab(SettingsTab.Graphics);
			});
			view.Bind("settings_video", () =>
			{
				SelectSettingsTab(SettingsTab.Video);
			});
			view.Bind("settings_sound", () =>
			{
				SelectSettingsTab(SettingsTab.Sound);
			});
			view.Bind("settings_keybinds", () =>
			{
				SelectSettingsTab(SettingsTab.Keybinds);
			});
			view.Bind("settings_controls_keyboard", () =>
			{
				SelectControlsTab(ControlsTab.Keyboard);
			});
			view.Bind("settings_controls_controller", () =>
			{
				SelectControlsTab(ControlsTab.Controller);
			});
			Button button = view.SettingsButtonTemplate("settings_controls_keyboard");
			if ((object)button != null)
			{
				Button button2 = view.SettingsButtonTemplate("settings_controls_controller");
				if ((object)button2 != null && button.transform.parent != null)
				{
					ControllerTabHints.AttachTriggers(button.transform.parent, (RectTransform)button.transform, (RectTransform)button2.transform);
				}
			}
			BindSettingsControls();
			view.SettingsTabDropdown?.onValueChanged.AddListener(HandleSettingsTabChanged);
		}

		private void ShowNotice(string message)
		{
			connectionErrorModalVisible = false;
			pendingConfirmAction = null;
			pendingAlternativeAction = null;
			view?.SetConfirmMessageTall(tall: false);
			view?.SetNamedText("confirm_message", message);
			view?.FitConfirmMessage();
			view?.SetButton("confirm_yes", "CLOSE");
			view?.SetButton("confirm_no", "NO", interactable: true, visible: false);
			view?.SetConfirmVisible(visible: true);
		}

		private void ShowErrorModal(string message)
		{
			connectionErrorModalVisible = true;
			pendingAlternativeAction = null;
			string details = (string.IsNullOrWhiteSpace(message) ? "An unknown connection error occurred." : message.Trim());
			pendingConfirmAction = () =>
			{
				GUIUtility.systemCopyBuffer = details;
			};
			view?.SetConfirmMessageTall(tall: false);
			view?.SetNamedText("confirm_message", ConnectionErrorText.Friendly(details));
			view?.FitConfirmMessage();
			view?.SetButton("confirm_yes", "COPY DETAILS");
			view?.SetButton("confirm_no", "CLOSE");
			view?.SetConfirmVisible(visible: true);
			GameplayEventSfx.PlayUiDenied();
		}

		private void ArmJoinWatchdog()
		{
			joinWatchdogDeadline = Time.unscaledTime + 45f;
		}

		private void UpdateJoinWatchdog()
		{
			if (!(joinWatchdogDeadline < 0f))
			{
				if ((ownerVitals != null && ownerVitals.IsSpawned) || (session != null && session.IsLocalSpectatorClient && FilmCameraController.IsActive))
				{
					joinWatchdogDeadline = -1f;
				}
				else if (session != null && !session.IsBusy && !session.IsListening && session.ConnectionMode == NetworkConnectionMode.Offline)
				{
					joinWatchdogDeadline = -1f;
				}
				else if (!(Time.unscaledTime < joinWatchdogDeadline))
				{
					joinWatchdogDeadline = -1f;
					LeaveCrew();
					PresentConnectionErrorOnce("JOINING TOOK TOO LONG - THE CONNECTION STALLED.\nBACK AT THE MENU. TRY AGAIN.");
				}
			}
		}

		private void ShowConfirm(string message, Action confirmedAction)
		{
			pendingAlternativeAction = null;
			connectionErrorModalVisible = false;
			pendingConfirmAction = confirmedAction;
			view?.SetConfirmMessageTall(tall: false);
			view?.SetNamedText("confirm_message", message);
			view?.SetButton("confirm_yes", "YES");
			view?.SetButton("confirm_no", "NO");
			view?.SetConfirmVisible(visible: true);
		}

		public void ShowWarningConfirm(string message, Action confirmed, string confirmLabel)
		{
			view?.ClearConfirmChoices();
			ShowConfirm(message, confirmed);
			view?.SetConfirmMessageTall(tall: true);
			view?.FitConfirmMessage();
			view?.SetButton("confirm_yes", confirmLabel);
			view?.SetButton("confirm_no", "Cancel");
		}

		public void ShowChoiceConfirm(string message, IReadOnlyList<string> labels, int selected, Action<int> chosen, string confirmLabel = "Order")
		{
			pendingAlternativeAction = null;
			connectionErrorModalVisible = false;
			int choice = selected;
			pendingConfirmAction = () =>
			{
				chosen?.Invoke(choice);
			};
			view?.SetConfirmMessageTall(tall: false);
			view?.SetNamedText("confirm_message", message);
			view?.SetButton("confirm_yes", confirmLabel);
			view?.SetButton("confirm_no", "Cancel");
			view?.SetConfirmChoices(labels, choice, Select);
			view?.SetConfirmVisible(visible: true);
			void Select(int index)
			{
				choice = index;
				view?.SetConfirmChoices(labels, choice, Select);
			}
		}

		private void CancelConfirm()
		{
			view?.ClearConfirmChoices();
			pendingAlternativeAction = null;
			connectionErrorModalVisible = false;
			if (pendingConfirmAction != null || !(view == null))
			{
				pendingConfirmAction = null;
				view?.SetConfirmVisible(visible: false);
			}
		}

		private void RunConfirmedAction()
		{
			view?.ClearConfirmChoices();
			pendingAlternativeAction = null;
			connectionErrorModalVisible = false;
			Action action = pendingConfirmAction;
			pendingConfirmAction = null;
			view?.SetConfirmVisible(visible: false);
			action?.Invoke();
		}

		private void RunAlternativeAction()
		{
			Action action = pendingAlternativeAction;
			CancelConfirm();
			action?.Invoke();
		}

		private void RefreshAll(bool force)
		{
			if (view == null || menuLaunchFadePending || sceneExitFadePending || Time.unscaledTime < sceneExitRefreshBlockedUntil)
			{
				return;
			}
			stateRefreshPending = false;
			string text;
			if (IsSceneExitCoverHeld)
			{
				text = "loading";
			}
			else if (IsFinalArenaScene)
			{
				text = "final_arena";
			}
			else if (ShaderWarmupGate.ShouldBlockReveal)
			{
				text = "loading";
			}
			else if (VanWardrobeLocker.IsLocalOpen)
			{
				text = "wardrobe";
			}
			else if (!IsGameplayScene)
			{
				text = ((!networkOperationInProgress && (!(session != null) || !session.IsListening)) ? ((!IsMenuRevealReady()) ? "loading" : (settingsOpen ? "settings" : ((mainPage == MainPage.Create) ? "create" : ((mainPage == MainPage.Find) ? "find" : ((mainPage == MainPage.Load) ? "load" : ((mainPage == MainPage.Leaderboards) ? "leaderboards" : "main")))))) : "loading");
			}
			else
			{
				if (gameplayRevealPending && IsGameplayRevealReady())
				{
					gameplayRevealPending = false;
				}
				text = (gameplayRevealPending ? "loading" : ((campaignVanHub != null && campaignVanHub.IsConsoleOpenLocal) ? "van" : (settingsOpen ? "settings" : ((settingsService != null && settingsService.IsPauseMenuOpen) ? "pause" : ((DemoReleasePolicy.IsThankYouVisible || HasResult) ? "results" : "gameplay")))));
			}
			bool flag = !string.Equals(lastScreen, text, StringComparison.Ordinal);
			if (force | flag)
			{
				lastScreen = text;
				MenuFrameRatePolicy.SetMenuActive(text != "gameplay");
				view.ShowOnly(text);
				if (flag && !connectionErrorModalVisible)
				{
					CancelConfirm();
				}
				if (text == "van")
				{
					view.ResetVanCatalogScroll();
				}
			}
			NeedleStackWording.MenuPreview = text == "create" && NewGameIsNeedleStack;
			RefreshCommon();
			bool flag2 = campaignDirector != null && campaignDirector.IsVanTransitionMasked;
			if (flag2 && string.IsNullOrWhiteSpace(vanTransitionFailureStatus) && campaignVanHub != null && !string.IsNullOrWhiteSpace(campaignVanHub.LastLocalFailure))
			{
				vanTransitionFailureStatus = FormatVanTransitionFailure(campaignVanHub.LastLocalFailure);
			}
			view.SetVanTransitionVisible(flag2);
			view.SetVanTransitionStatus(flag2 ? vanTransitionFailureStatus : string.Empty);
			if (text == "gameplay")
			{
				RefreshGameplay();
				return;
			}
			if (text == "van" && ((force | flag) || vanUiDirty))
			{
				RefreshVanTerminal();
				return;
			}
			switch (text)
			{
			case "wardrobe":
				RefreshWardrobe();
				break;
			case "create":
				RefreshCreatePage();
				break;
			case "find":
				RefreshFindPage();
				break;
			case "load":
				RefreshLoadPage();
				break;
			case "leaderboards":
				RefreshLeaderboardPage();
				break;
			case "pause":
				RefreshPause();
				break;
			case "settings":
				RefreshSettings();
				break;
			case "results":
				RefreshResults();
				break;
			default:
				RefreshMainMenu();
				break;
			}
		}

		private void RefreshVanTerminal()
		{
			vanUiDirty = false;
			CampaignVanHub campaignVanHub = this.campaignVanHub;
			if (campaignVanHub == null)
			{
				view.SetTitle("VAN SUPPLY TERMINAL");
				view.SetNamedText("van_status", "THE VAN COMPUTER IS OFFLINE");
				view.SetNamedText("van_cart_count", "CART UNAVAILABLE");
				view.SetNamedText("van_cart_lines", string.Empty);
				view.SetNamedText("van_cart_subtotal", "SUBTOTAL   --");
				view.SetNamedText("van_delivery_status", string.Empty);
				for (int i = 0; i < 48; i++)
				{
					view.SetVanProductCard(i, null, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, 0, canAdd: false, canRemove: false, visible: false);
				}
				view.SetButton("van_cart_clear", "CLEAR", interactable: false);
				view.SetButton("van_order", "ORDER UNAVAILABLE", interactable: false);
				view.SetButton("van_close", "CLOSE TERMINAL");
				view.SetVanAislePickerVisible(visible: false);
				return;
			}
			view.SetTitle(string.Empty);
			string text = ((levelRuntime != null && levelRuntime.Campaign != null && levelRuntime.Campaign.TryGetLevel(levelRuntime.LevelIndex, out var level)) ? $"JOB {levelRuntime.LevelIndex + 1:00}  {level.DisplayName}" : "JOB");
			view.SetNamedText("van_job", text.ToUpperInvariant());
			view.SetNamedText("van_balance", $"BANK   ${EconomyDisplay.Money(campaignVanHub.CrewBank)}");
			view.SetNamedText("van_boarding", $"ABOARD   {campaignVanHub.PlayersAboard}/{campaignVanHub.ConnectedPlayers}");
			if (session != null)
			{
				_ = session.IsHost;
			}
			else
				_ = 0;
			bool isDeveloperPreviewActive = campaignVanHub.IsDeveloperPreviewActive;
			view.SetNamedText("van_status", (!string.IsNullOrWhiteSpace(vanRequestStatus)) ? vanRequestStatus : (campaignVanHub.IsDeveloperPreviewActive ? "DEV PREVIEW - ORDERS ARE FREE AND EPHEMERAL" : (campaignVanHub.HasPendingOrder ? "SUPPLY PLANE INBOUND" : (campaignVanHub.IsReadyToDepart ? "REPAIR COMPLETE - BOARD UP AND PULL THE VAN LEVER" : (campaignVanHub.IsCrewLobbyClosed ? "PULL THE VAN LEVER TO OPEN THE DOORS AND START THE JOB" : string.Empty)))));
			int num = campaignVanHub.Products?.Count ?? 0;
			view.SetVanAislePickerVisible(visible: false);
			RefreshVanCatalogFilters(campaignVanHub, num);
			int num2 = Mathf.Min(vanCardProducts.Count, 48);
			StringBuilder stringBuilder = new StringBuilder(256);
			int num3 = 0;
			int num4 = 0;
			for (int j = 0; j < 48; j++)
			{
				if (j >= num2)
				{
					view.SetVanProductCard(j, null, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, 0, canAdd: false, canRemove: false, visible: false);
					continue;
				}
				CampaignVanProductView productView = campaignVanHub.GetProductView(vanCardProducts[j]);
				bool flag = productView.CartQuantity < productView.OwnedUnclaimed;
				string price = (((isDeveloperPreviewActive | flag) || productView.Price <= 0) ? "FREE" : $"${EconomyDisplay.Money(productView.Price)}");
				int num5 = Mathf.Max(0, productView.Available - productView.CartQuantity);
				string availability = (flag ? $"{productView.OwnedUnclaimed - productView.CartQuantity} OWNED" : (productView.AlreadyOwned ? "OWNED" : ((num5 <= 0) ? "OUT OF STOCK" : $"{num5} IN STOCK")));
				string description = productView.Description ?? string.Empty;
				bool num6 = campaignVanHub.CanLocalEditCart && !campaignVanHub.IsTransitionMaskActive;
				int nextUnitPrice = ((!(isDeveloperPreviewActive | flag)) ? productView.Price : 0);
				bool canAdd = num6 && num5 > 0 && ((isDeveloperPreviewActive || !productView.AlreadyOwned) | flag) && CanAffordVanCartUnitForPresentation(isDeveloperPreviewActive, campaignVanHub.CartTotal, nextUnitPrice, campaignVanHub.CrewBank);
				bool canRemove = num6 && productView.CartQuantity > 0;
				view.SetVanProductCard(j, ResolveVanProductThumbnail(productView.ImageKey), PropDisplayNames.Simplify(productView.DisplayName).ToUpperInvariant(), string.Empty, description, price, availability, productView.CartQuantity, canAdd, canRemove, visible: true);
			}
			for (int k = 0; k < num; k++)
			{
				CampaignVanProductView productView2 = campaignVanHub.GetProductView(k);
				if (productView2.CartQuantity <= 0)
				{
					continue;
				}
				num3++;
				if (num4 < 7)
				{
					if (stringBuilder.Length > 0)
					{
						stringBuilder.AppendLine();
					}
					stringBuilder.Append(productView2.CartQuantity).Append(" x ").Append(TruncateForCartLine(PropDisplayNames.Simplify(productView2.DisplayName).ToUpperInvariant()))
						.Append("   $")
						.Append(isDeveloperPreviewActive ? "0" : EconomyDisplay.Money(productView2.CartLineTotal).ToString());
					num4++;
				}
			}
			view.SetVanCatalogVisibleCount(num2);
			if (num3 > num4)
			{
				stringBuilder.AppendLine().Append("+ ").Append(num3 - num4)
					.Append(" MORE");
			}
			view.SetNamedText("van_cart_count", (campaignVanHub.CartItemCount <= 0) ? "CART EMPTY" : string.Format("{0} ITEM{1}", campaignVanHub.CartItemCount, (campaignVanHub.CartItemCount == 1) ? string.Empty : "S"));
			view.SetNamedText("van_cart_lines", stringBuilder.ToString());
			view.SetNamedText("van_cart_subtotal", $"TOTAL   ${EconomyDisplay.Money((!isDeveloperPreviewActive) ? campaignVanHub.CartTotal : 0)}");
			lastDisplayedOrderSecond = -1;
			RefreshVanDeliveryCountdown(force: true);
			bool flag2 = campaignVanHub.CanLocalEditCart && !campaignVanHub.IsTransitionMaskActive;
			view.SetButton("van_cart_clear", "CLEAR", flag2 && campaignVanHub.CartItemCount > 0);
			string label = (((campaignVanHub.HasPendingOrder || campaignVanHub.IsRoundSupplyPending) && !campaignVanHub.CanLocalSubmitOrder) ? "PLANE BUSY" : "ORDER");
			view.SetButton("van_order", label, campaignVanHub.CanLocalSubmitOrder);
			view.SetButton("van_close", "CLOSE", campaignVanHub.IsConsoleOpenLocal && !campaignVanHub.IsTransitionMaskActive);
		}

		private void RefreshVanCatalogFilters(CampaignVanHub hub, int productCount)
		{
			vanCardProducts.Clear();
			string text = vanSearchFilter.Trim();
			for (int i = 0; i < productCount; i++)
			{
				CampaignVanProductView productView = hub.GetProductView(i);
				if (text.Length <= 0 || (productView.DisplayName != null && (productView.DisplayName.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0 || PropDisplayNames.Simplify(productView.DisplayName).IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0)))
				{
					vanCardProducts.Add(i);
				}
			}
			bool priciestFirst = vanSortMode == 1;
			vanCardProducts.Sort((int left, int right) =>
			{
				int price = hub.GetProductView(left).Price;
				int price2 = hub.GetProductView(right).Price;
				int num = (priciestFirst ? price2.CompareTo(price) : price.CompareTo(price2));
				return (num == 0) ? left.CompareTo(right) : num;
			});
			if (view.VanSortDropdown != null && view.VanSortDropdown.options.Count == 0)
			{
				view.VanSortDropdown.ClearOptions();
				view.VanSortDropdown.AddOptions(new List<string> { "CHEAPEST FIRST", "PRICIEST FIRST" });
			}
			view.VanSortDropdown?.SetValueWithoutNotify(vanSortMode);
		}

		private void AdjustVanCartFromCard(int cardIndex, int delta)
		{
			if (cardIndex >= 0 && cardIndex < vanCardProducts.Count)
			{
				AdjustVanCart(vanCardProducts[cardIndex], delta);
			}
		}

		private void AdjustVanCart(int productIndex, int delta)
		{
			CampaignVanHub campaignVanHub = this.campaignVanHub;
			IReadOnlyList<CampaignVanShopProduct> readOnlyList = campaignVanHub?.Products;
			if (!(campaignVanHub == null) && readOnlyList != null && productIndex >= 0 && productIndex < readOnlyList.Count)
			{
				vanRequestStatus = string.Empty;
				if (!campaignVanHub.TryRequestCartDeltaOwner(readOnlyList[productIndex].ProductId, delta))
				{
					vanRequestStatus = ((delta > 0) ? "THAT ITEM CANNOT BE ADDED TO THE CART RIGHT NOW" : "THAT ITEM CANNOT BE REMOVED FROM THE CART RIGHT NOW");
				}
				vanUiDirty = true;
				RefreshAll(force: false);
			}
		}

		private void HandleVanSortChanged(int option)
		{
			vanSortMode = Mathf.Clamp(option, 0, 1);
			vanUiDirty = true;
			RefreshAll(force: false);
		}

		private void HandleVanSearchChanged(string value)
		{
			vanSearchFilter = value ?? string.Empty;
			vanUiDirty = true;
			RefreshAll(force: false);
		}

		private void ClearVanCart()
		{
			vanRequestStatus = string.Empty;
			if (campaignVanHub == null || !campaignVanHub.TryRequestClearCartOwner())
			{
				vanRequestStatus = "THE CART CANNOT BE CLEARED RIGHT NOW";
			}
			vanUiDirty = true;
			RefreshAll(force: false);
		}

		private void SubmitVanOrder()
		{
			vanRequestStatus = string.Empty;
			if (campaignVanHub == null || !campaignVanHub.TryRequestSubmitOrderOwner())
			{
				CampaignVanHub obj = campaignVanHub;
				vanRequestStatus = (((object)obj != null && obj.IsDeveloperPreviewActive) ? "THE FREE PREVIEW ORDER COULD NOT BE SUBMITTED" : "THE ORDER COULD NOT BE SUBMITTED");
			}
			vanUiDirty = true;
			RefreshAll(force: false);
		}

		private void RefreshVanDeliveryCountdown(bool force = false)
		{
			CampaignVanHub campaignVanHub = this.campaignVanHub;
			if (campaignVanHub == null || (!campaignVanHub.HasPendingOrder && !campaignVanHub.IsRoundSupplyPending))
			{
				if (force || lastDisplayedOrderSecond != -1)
				{
					lastDisplayedOrderSecond = -1;
					view?.SetNamedText("van_delivery_status", string.Empty);
				}
				return;
			}
			if (!campaignVanHub.HasPendingOrder && campaignVanHub.IsRoundSupplyPending)
			{
				int num = (campaignVanHub.IsRoundSupplyFlybyActive ? (-2) : (-3));
				if (force || lastDisplayedOrderSecond != num)
				{
					lastDisplayedOrderSecond = num;
					view?.SetNamedText("van_delivery_status", campaignVanHub.IsRoundSupplyFlybyActive ? "ROUND SUPPLY PLANE OVERHEAD" : "ROUND SUPPLIES PREPARING");
				}
				return;
			}
			int num2 = Math.Max(0, (int)Math.Ceiling(campaignVanHub.OrderSecondsRemaining));
			if (force || num2 != lastDisplayedOrderSecond)
			{
				lastDisplayedOrderSecond = num2;
				string value = ((campaignVanHub.OrderPhase == VanOrderPhase.Delivering) ? "PLANE OVERHEAD" : $"PLANE ETA   {num2:00}s");
				view?.SetNamedText("van_delivery_status", value);
			}
		}

		private void RebuildVanThumbnailLookup()
		{
			vanThumbnailLookup.Clear();
			if (vanProductThumbnails == null)
			{
				return;
			}
			for (int i = 0; i < vanProductThumbnails.Length; i++)
			{
				VanProductThumbnail vanProductThumbnail = vanProductThumbnails[i];
				if (vanProductThumbnail != null && !(vanProductThumbnail.sprite == null) && !string.IsNullOrWhiteSpace(vanProductThumbnail.imageKey))
				{
					vanThumbnailLookup[vanProductThumbnail.imageKey.Trim()] = vanProductThumbnail.sprite;
				}
			}
		}

		private Sprite ResolveVanProductThumbnail(string imageKey)
		{
			if (string.IsNullOrWhiteSpace(imageKey) || string.Equals(imageKey, "placeholder", StringComparison.OrdinalIgnoreCase))
			{
				return null;
			}
			if (!vanThumbnailLookup.TryGetValue(imageKey.Trim(), out var value))
			{
				return null;
			}
			return value;
		}

		private static string GetVanProductSizeLabel(VanProductSizeClass sizeClass)
		{
			return sizeClass switch
			{
				VanProductSizeClass.Large => "<color=#E0523E>SIZE: LARGE</color>", 
				VanProductSizeClass.Medium => "<color=#E3B341>SIZE: MEDIUM</color>", 
				_ => "<color=#5FBF63>SIZE: SMALL</color>", 
			};
		}

		private void OpenWardrobe()
		{
			ResolveOwnerReferences();
			PhysicsPlayerController physicsPlayerController = ownerPlayer;
			if (!(physicsPlayerController == null))
			{
				VanWardrobeLocker.OpenLocal(physicsPlayerController);
			}
		}

		internal bool ResetWardrobeToDefault()
		{
			CrewSuitColor crewSuitColor = ((ownerSuit != null) ? ownerSuit : CrewSuitColor.FindLocalOwner());
			if (crewSuitColor == null || !SkinInventory.Instance.ResetSelections())
			{
				return false;
			}
			wardrobePickerDirty = false;
			wardrobePickerSyncing = true;
			crewSuitColor.ResetLocalAppearance();
			wardrobePickerSyncing = false;
			RefreshWardrobe();
			return true;
		}

		private void CloseWardrobe()
		{
			CommitWardrobeAppearance();
			view?.ClearWardrobePreview();
			VanWardrobeLocker.CloseLocal();
		}

		private void SelectWardrobePart(int partIndex)
		{
			if (partIndex >= 0 && partIndex < WardrobeParts.Length)
			{
				CommitWardrobeAppearance();
				wardrobePart = WardrobeParts[partIndex];
				GameplayEventSfx.PlayLocalUiEvent(GameplaySfxEvent.ColorCustomizationNavigate, 1f, 0.82f);
				RefreshWardrobe();
			}
		}

		private void HandleWardrobePreviewPartSelected(CrewAppearancePart part)
		{
			if (part == CrewAppearancePart.Pants)
			{
				part = CrewAppearancePart.Top;
			}
			int num = Array.IndexOf(WardrobeParts, part);
			if (num >= 0)
			{
				SelectWardrobePart(num);
			}
		}

		private void HandleWardrobePreviewPartHovered(CrewAppearancePart? part)
		{
			view?.SetNamedText("wardrobe_preview_hint", "Drag to rotate");
		}

		private static string GetWardrobePartName(CrewAppearancePart part)
		{
			if (part == CrewAppearancePart.Pants)
			{
				part = CrewAppearancePart.Top;
			}
			int num = Array.IndexOf(WardrobeParts, part);
			if (num < 0)
			{
				return "JUMPSUIT";
			}
			return WardrobePartNames[num];
		}

		private void SelectWardrobePalette(int paletteIndex)
		{
			CrewSuitColor crewSuitColor = ((ownerSuit != null) ? ownerSuit : CrewSuitColor.FindLocalOwner());
			IReadOnlyList<Color32> wardrobePalette = GetWardrobePalette(wardrobePart);
			if (!(crewSuitColor == null) && paletteIndex >= 0 && paletteIndex < wardrobePalette.Count)
			{
				wardrobePickerDirty = false;
				wardrobePickerSyncing = true;
				crewSuitColor.SetLocalPartPaletteIndex(wardrobePart, paletteIndex);
				wardrobePickerSyncing = false;
				GameplayEventSfx.PlayLocalUiEvent(GameplaySfxEvent.ColorCustomizationSelect, 1f, 0.88f);
				RefreshWardrobe();
			}
		}

		private void SelectWardrobeExpression(CrewFaceExpression expression)
		{
			CrewSuitColor crewSuitColor = ((ownerSuit != null) ? ownerSuit : CrewSuitColor.FindLocalOwner());
			if (!(crewSuitColor == null) && Array.IndexOf(WardrobeExpressions, expression) >= 0)
			{
				wardrobePickerSyncing = true;
				crewSuitColor.SetLocalFaceExpression(expression);
				wardrobePickerSyncing = false;
				GameplayEventSfx.PlayLocalUiEvent(GameplaySfxEvent.ColorCustomizationSelect, 1.04f, 0.82f);
				RefreshWardrobe();
			}
		}

		private void HandleWardrobeColorPicked(Color32 picked)
		{
			if (!wardrobePickerSyncing && !(view == null) && wardrobePart != CrewAppearancePart.Helmet)
			{
				CrewSuitColor crewSuitColor = ((ownerSuit != null) ? ownerSuit : CrewSuitColor.FindLocalOwner());
				if (!(crewSuitColor == null))
				{
					Color color = picked;
					wardrobePickerDirty = true;
					wardrobeCommitAt = Time.unscaledTime + 0.22f;
					crewSuitColor.SetLocalPartColor(wardrobePart, color, persist: false);
					view.SetWardrobeColorPreview(color);
					view.SetNamedText("wardrobe_color_value", "COLOR   #" + ColorUtility.ToHtmlStringRGB(color) + "   CUSTOM");
					RefreshWardrobeSwatches(color, crewSuitColor != null);
				}
			}
		}

		private void CommitWardrobeAppearanceIfDue()
		{
			if (wardrobePickerDirty && !(Time.unscaledTime < wardrobeCommitAt))
			{
				CommitWardrobeAppearance();
			}
		}

		private void CommitWardrobeAppearance()
		{
			if (wardrobePickerDirty)
			{
				wardrobePickerDirty = false;
				((ownerSuit != null) ? ownerSuit : CrewSuitColor.FindLocalOwner())?.CommitLocalAppearance();
			}
		}

		private void CloseVanTerminal()
		{
			campaignVanHub?.CloseLocalConsole();
		}

		private void RefreshCommon()
		{
			string text = (string.Equals(lastScreen, "create", StringComparison.Ordinal) ? campaignSlotUx.GetVisibleFeedback(progressService, string.Empty) : string.Empty);
			bool flag = !string.IsNullOrWhiteSpace(session?.LastError) || (steamLobby != null && steamLobby.HasConnectionError);
			string status = ((string.Equals(lastScreen, "main", StringComparison.Ordinal) | flag) ? string.Empty : (networkOperationInProgress ? "WORKING..." : ((!string.IsNullOrWhiteSpace(text)) ? text : (session?.StatusMessage ?? "Network services unavailable"))));
			view.SetStatus(status);
		}

		private void RefreshMainMenu()
		{
			view.SetTitle(string.Empty);
			bool flag = session != null && session.CanStart;
			view.SetButton("create", "NEW GAME", flag);
			view.SetButton("load", GameLocalization.Text("CONTINUE GAME"), flag && FindContinueCampaignSlot() >= 0);
			view.SetButton("find", "JOIN", false, false);
			view.SetButton("leaderboards", "LEADERBOARDS", false, false);
			view.SetButton("settings", "SETTINGS");
			view.SetButton("main_journal", ProductionCanvasView.MainJournalLabel);
			view.SetButton("join_discord", "Join Discord", false, false);
			view.SetButton("report_bugs", string.Empty, interactable: false, visible: false);
			view.SetButton("quit", "QUIT");
			view.SimplifyCampaignMenu();
		}

		private void OpenBugReport()
		{
			if (DemoReleasePolicy.HasBugReportUrl)
			{
				Application.OpenURL("https://discord.com/invite/ZCdSfJBqn3");
			}
		}

		private static void OpenDiscordInvite()
		{
			Application.OpenURL("https://discord.gg/WNjVbFf88N");
		}

		private void RefreshCreatePage()
		{
			view.SetTitle(string.Empty);
			newGameFreePlay &= NeedleFreePlayPolicy.Enabled;
			newGameCompetitive &= CompetitiveReleasePolicy.Available;
			newGamePileMode = SearchPileMode.NeedleInHay;
			newGameChillMode &= !newGameCompetitive && !newGameFreePlay && !newGameImpossibleMode;
			newGameEndlessMode &= PhysicsHaystackOffered && !newGameCompetitive && !newGameFreePlay && !newGameImpossibleMode && !newGameChillMode;
			newGameStreamerMode &= !newGameCompetitive;
			newGameLegacyMode &= PhysicsHaystackOffered && !newGameCompetitive && !newGameFreePlay && !newGameImpossibleMode && !newGameChillMode && !newGameEndlessMode;
			if (!NeedleMapPolicy.CanSelect(newGameMap, newGameFreePlay) || newGameCompetitive || newGameImpossibleMode || newGameChillMode || newGameLegacyMode || newGameEndlessMode)
			{
				newGameMap = NeedleMap.Haystack;
			}
			bool flag = newGameMap == NeedleMap.MultiHaystacks;
			view.SetNewGamePlayerCountVisible(!newGameCompetitive && !newGameFreePlay && !flag && !newGameEndlessMode);
			newGameImpossibleMode &= NeedleMapPolicy.FullGameOptions && !newGameCompetitive && !newGameFreePlay;
			view.SetNamedText("new_game_mode", newGameCompetitive ? "Competitive" : (newGameFreePlay ? "Free Play" : (newGameImpossibleMode ? "Impossible Mode" : (newGameChillMode ? "Chill" : (newGameEndlessMode ? "Endless" : (newGameLegacyMode ? "Legacy" : (flag ? NeedleMapPolicy.Title(NeedleMap.MultiHaystacks) : "Campaign")))))));
			bool flag2 = !newGameCompetitive;
			view.SetNewGameStreamerVisible(flag2);
			view.SetNamedText("new_game_streamer", OnOff(newGameStreamerMode));
			view.SetButton("new_game_streamer_prev", "<", flag2, flag2);
			view.SetButton("new_game_streamer_next", ">", flag2, flag2);
			RefreshNewGamePileRow();
			int num;
			if (newGameImpossibleMode)
			{
				CampaignProgressService campaignProgressService = progressService;
				num = (((object)campaignProgressService == null || !campaignProgressService.IsImpossibleModeUnlocked) ? 1 : 0);
			}
			else
			{
				num = 0;
			}
			bool flag3 = (byte)num != 0;
			view.SetNewGameModeDescription(newGameCompetitive, newGameFreePlay, newGameImpossibleMode, flag3, flag, newGameChillMode, newGameLegacyMode, NewGameUsesPhysicsHaystack, newGameEndlessMode);
			newGameDifficulty = NeedleRunDifficultyCatalog.NormalizeAvailable(newGameDifficulty);
			view.SetNamedText("new_game_visibility", SessionVisibilityNames[Mathf.Clamp(newGameVisibility, 0, SessionVisibilityNames.Length - 1)]);
			view.SetNamedText("new_game_difficulty", newGameImpossibleMode ? "Impossible Mode" : "NORMAL");
			view.SetNewGameDifficultyVisible(visible: false);
			view.SetButton("new_game_difficulty_prev", "<", interactable: false, visible: false);
			view.SetButton("new_game_difficulty_next", ">", interactable: false, visible: false);
			view.SetNamedText("new_game_players", NeedleHaystackPlayerScale.DisplayName(newGameTargetPlayerCount));
			int num2 = NeedleHaystackPlayerScale.NormalizeSelectableSize(newGameTargetPlayerCount);
			view.SetNewGameSizeHayCount(newGameImpossibleMode ? NeedleHaystackPlayerScale.ScaleImpossibleRun().HayPieces : ((num2 == 8 && newGameMap == NeedleMap.Haystack) ? NeedleHaystackPlayerScale.ScaleTitan(NeedleRunDifficultyCatalog.Get(newGameDifficulty)).HayPieces : ((num2 == 7 && NewGameUsesPhysicsHaystack && newGameMap == NeedleMap.Haystack) ? NeedleHaystackPlayerScale.ScaleTallColossal(NeedleRunDifficultyCatalog.Get(newGameDifficulty)).HayPieces : NeedleHaystackPlayerScale.ScaleNewRun(NeedleRunDifficultyCatalog.Get(newGameDifficulty), num2).HayPieces)));
			bool flag4 = progressService?.CanAccessSearchLevel(newGamePileMode) ?? (newGamePileMode == SearchPileMode.NeedleInHay);
			view.SetNamedText("new_game_level", NeedleMapPolicy.Title(newGameMap));
			bool flag5 = newGameFreePlay && NeedleMapPolicy.CanSelect(NeedleMap.MultiHaystacks, freePlay: true);
			view.SetNewGameMapVisible(flag5);
			view.SetButton("new_game_level_prev", "<", flag5, flag5);
			view.SetButton("new_game_level_next", ">", flag5, flag5);
			view.SetNamedText("new_game_players_warning", (!flag4) ? "DIG OUT THE NEEDLE TO UNLOCK THIS LEVEL." : (newGameStreamerMode ? GameLocalization.Text("Interactive Streamer Mode: this save will never count toward achievements or leaderboards.") : GameLocalization.Text("The player with the best PC and internet connection should host.")));
			bool interactable = flag4 && !flag3 && session != null && session.CanStart && progressService != null && !networkOperationInProgress;
			view.SetButton("new_game_start", "START GAME", interactable);
			view.SetButton("new_game_settings", "Game settings", !networkOperationInProgress, !newGameCompetitive);
			view.SetButton("back_from_create", "ESC  BACK");
		}

		private void RefreshLoadPage()
		{
			view.SetTitle(string.Empty);
			if (loadSelectedSlot >= 0 && (progressService == null || loadSelectedSlot >= 50 || !progressService.GetSlotSummary(loadSelectedSlot).Occupied))
			{
				loadSelectedSlot = -1;
				loadDeleteArmed = false;
			}
			for (int i = 0; i < 50; i++)
			{
				CampaignSlotSummary summary = ((progressService != null) ? progressService.GetSlotSummary(i) : default(CampaignSlotSummary));
				string label = (summary.Occupied ? (DisplaySaveName(summary, i) + "\n<size=70%><color=#CFC5B4>" + FormatLastPlayed(summary.LastPlayedUtc) + "</color></size>") : DisplaySaveName(summary, i));
				view.SetButton($"load_slot_{i}", label, progressService != null && summary.Occupied, CampaignProgressService.ShowSaveSlot(i, summary.Occupied));
				view.SetButtonSelected($"load_slot_{i}", i == loadSelectedSlot);
			}
			view.LayoutVisibleSaveSlots(FullGameFeatures.Enabled ? SaveSlotDisplayOrder(progressService) : null);
			bool flag = loadSelectedSlot >= 0 && progressService != null;
			CampaignSlotSummary selected = (flag ? progressService.GetSlotSummary(loadSelectedSlot) : default(CampaignSlotSummary));
			bool flag2 = flag && selected.Occupied;
			view.SetNamedText("load_info_name", flag2 ? DisplaySaveName(selected, loadSelectedSlot) : "-");
			view.SetNamedText("load_info_time", flag2 ? FormatLastPlayed(selected.LastPlayedUtc) : "-");
			view.SetNamedText("load_info_playtime", flag2 ? FormatPlaytime(selected.PlaytimeSeconds) : "-");
			view.SetSavePlayerDetails(flag2 && !selected.FreePlay && !selected.Competitive && !selected.ImpossibleMode, selected.NeedleTargetPlayerCount);
			view.SetNamedText("load_info_map", (!flag2) ? "-" : (selected.Competitive ? "Competitive" : (IsLegacySave(selected) ? "Legacy" : NeedleMapPolicy.Title(selected.Map))));
			view.SetNamedText("load_info_checkpoint", flag2 ? NeedleStackSaveLabel(selected, selected.ImpossibleMode ? "Impossible Mode" : (selected.ChillMode ? "Chill" : (progressService.SlotEndlessHaystack(loadSelectedSlot) ? "Endless" : NeedleRunDifficultyCatalog.DisplayName(selected.NeedleDifficulty)))) : "-");
			if (flag2 && progressService.SlotStreamerMode(loadSelectedSlot))
			{
				view.SetNamedText("load_info_checkpoint", StreamerModeSaveName(selected.ImpossibleMode ? "Impossible Mode" : (selected.ChillMode ? "Chill" : (progressService.SlotEndlessHaystack(loadSelectedSlot) ? "Endless" : null))));
			}
			view.SetNamedText("load_game_visibility", SessionVisibilityNames[Mathf.Clamp(loadGameVisibility, 0, SessionVisibilityNames.Length - 1)]);
			bool interactable = flag2 && selected.CanResume && !networkOperationInProgress;
			view.SetButton("load_game_visibility_prev", "<", interactable);
			view.SetButton("load_game_visibility_next", ">", interactable);
			bool flag3 = session != null && session.CanStart && !networkOperationInProgress;
			bool flag4 = SearchPileModes.IsEnabled(selected.PileMode) && (!selected.Competitive || CompetitiveReleasePolicy.Available) && (NeedleMapPolicy.FullGameOptions || (selected.Map == NeedleMap.Haystack && !selected.ImpossibleMode));
			string key = (flag2 ? SessionRecapArchive.Key(selected) : null);
			string caption = ((SessionRecapArchive.Read(key) != null && !SessionRecapArchive.HasExport(key)) ? "Export video" : "Open video folder");
			view.SetButton("load_game", "Load game", (flag2 && selected.CanResume) & flag4 & flag3);
			view.SetLoadRecapAction(caption, flag2 && selected.Completed, () =>
			{
				NeedleVictoryCinematic.OpenCompletedSaveRecap(SessionRecapArchive.Key(selected));
			});
			view.SetButton("delete_game", (loadDeleteArmed & flag2) ? "CONFIRM DELETE" : "DELETE GAME", flag2);
			view.SetButton("load_game_settings", "Game settings", flag2 && !selected.Competitive && !networkOperationInProgress);
			view.RefreshLoadPanelLayout();
			view.SetButton("back_from_load", "ESC  BACK");
		}

		private static string DisplaySaveName(CampaignSlotSummary summary, int slotIndex)
		{
			return GameLocalization.Format("Save slot {0}", slotIndex + 1);
		}

		internal static List<int> SaveSlotDisplayOrder(CampaignProgressService progressService)
		{
			List<int> list = new List<int>(50);
			Dictionary<int, DateTime> played = new Dictionary<int, DateTime>();
			for (int i = 0; i < 50; i++)
			{
				list.Add(i);
				if (!(progressService == null))
				{
					CampaignSlotSummary slotSummary = progressService.GetSlotSummary(i);
					if (slotSummary.Occupied && TryParseLastPlayed(slotSummary.LastPlayedUtc, out var parsed))
					{
						played[i] = parsed;
					}
				}
			}
			return (from index in list
				orderby (!played.TryGetValue(index, out var value)) ? DateTime.MinValue : value descending, index
				select index).ToList();
		}

		private static bool TryParseLastPlayed(string lastPlayedUtc, out DateTime parsed)
		{
			return DateTime.TryParse(lastPlayedUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out parsed);
		}

		private static string FormatLastPlayed(string lastPlayedUtc)
		{
			if (!DateTime.TryParse(lastPlayedUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var result))
			{
				return "-";
			}
			return result.ToLocalTime().ToString("g", GameLocalization.Culture);
		}

		private static string FormatPlaytime(double seconds)
		{
			TimeSpan timeSpan = TimeSpan.FromSeconds(Math.Max(0.0, seconds));
			return $"{(int)timeSpan.TotalHours}h {timeSpan.Minutes}min {timeSpan.Seconds}s";
		}

		private void CycleNewGameLevel(int direction)
		{
			if (NeedleMapPolicy.CanSelect(NeedleMap.MultiHaystacks, newGameFreePlay))
			{
				newGameMap = ((newGameMap == NeedleMap.Haystack) ? NeedleMap.MultiHaystacks : NeedleMap.Haystack);
			}
			RefreshAll(force: false);
		}

		private void CycleNewGameVisibility(int direction)
		{
			newGameVisibility = (newGameVisibility + direction + SessionVisibilityNames.Length) % SessionVisibilityNames.Length;
			RefreshAll(force: false);
		}

		private void CycleNewGameDifficulty(int direction)
		{
			newGameDifficulty = NeedleRunDifficultyCatalog.NormalizeAvailable(newGameDifficulty);
			RefreshAll(force: false);
		}

		private void CycleNewGameTargetPlayerCount(int direction)
		{
			if (!newGameEndlessMode)
			{
				newGameTargetPlayerCount = NeedleHaystackPlayerScale.CycleNewRunSize(newGameTargetPlayerCount, direction, demo: false);
				RefreshAll(force: false);
			}
		}

		private const string ContinueCampaignSlotKey = "recovery-campaign-auto-slot";

		private int FindContinueCampaignSlot()
		{
			if (progressService == null) return -1;
			int managed = RecoveryPrefs.GetInt(ContinueCampaignSlotKey, -1);
			// Once a new campaign has been started, never fall back to an older run.
			if (managed >= 0 && managed < 50)
				return IsContinueCampaign(managed) ? managed : -1;
			int latest = -1;
			DateTime latestTime = DateTime.MinValue;
			for (int i = 0; i < 50; i++)
			{
				if (!IsContinueCampaign(i)) continue;
				TryParseLastPlayed(progressService.GetSlotSummary(i).LastPlayedUtc, out DateTime played);
				if (latest < 0 || played > latestTime) { latest = i; latestTime = played; }
			}
			return latest;
		}

		private bool IsContinueCampaign(int index)
		{
			CampaignSlotSummary saved = progressService.GetSlotSummary(index);
			return saved.CanResume && !saved.NewerVersionOnly && saved.PileMode == SearchPileMode.NeedleInHay
				&& saved.Map == NeedleMap.Haystack && !saved.ImpossibleMode && !saved.ChillMode
				&& !saved.Competitive && !saved.FreePlay && !progressService.SlotEndlessHaystack(index);
		}

		private void ContinueDefaultCampaign()
		{
			if (networkOperationInProgress || menuLaunchFadePending) return;
			int slot = FindContinueCampaignSlot();
			if (slot < 0) { RefreshAll(force: true); return; }
			loadSelectedSlot = slot;
			loadGameVisibility = 3;
			LoadSelectedSave();
		}

		private void StartDefaultCampaign()
		{
			if (progressService == null || session == null || !session.CanStart || networkOperationInProgress || menuLaunchFadePending) return;
			if (FindContinueCampaignSlot() >= 0)
			{
				ShowConfirm("Start a new game? Your current progress will be replaced.", StartDefaultCampaignConfirmed);
				return;
			}
			StartDefaultCampaignConfirmed();
		}

		private void StartDefaultCampaignConfirmed()
		{
			progressService.EndCompetitiveMemoryRun();
			campaignSlotUx.Reset();
			newGameName = string.Empty;
			newGameVisibility = 3;
			newGameDifficulty = NeedleRunDifficulty.Easy;
			newGameTargetPlayerCount = 2;
			newGameMap = NeedleMap.Haystack;
			newGamePileMode = SearchPileMode.NeedleInHay;
			newGameCompetitive = newGameFreePlay = newGameImpossibleMode = newGameChillMode = false;
			newGameLegacyMode = newGameEndlessMode = newGameStreamerMode = false;
			newGameDayNightCycle = false;
			newGameRegrowSpeed = EndlessRegrowSpeed.Normal;
			StartNewGameConfirmed();
		}

		private void StartNewGame()
		{
			if (newGameImpossibleMode)
			{
				ShowConfirm("<color=#FF5C5C>" + GameLocalization.Text("Warning: Impossible Mode is not for the weak. Play at your own risk.") + "</color>", StartNewGameConfirmed);
			}
			else
			{
				StartNewGameConfirmed();
			}
		}

		private void StartNewGameConfirmed()
		{
			BeginMenuLaunchFade(StartNewGameAfterFade);
		}

		private void StartNewGameAfterFade()
		{
			if (progressService == null || session == null)
			{
				return;
			}
			newGameName = string.Empty;
			int managed = RecoveryPrefs.GetInt(ContinueCampaignSlotKey, -1);
			int num = managed >= 0 && managed < 50 ? managed : FindContinueCampaignSlot();
			if (num < 0) num = FindSlotForNewGame();
			if (num < 0)
			{
				campaignSlotUx.SetFailure("Could not start a new campaign. Existing progress has been kept.");
				RefreshAll(force: true);
				ShowNotice("Could not start a new campaign. Existing progress has been kept.");
				GameplayEventSfx.PlayUiDenied();
				return;
			}
			if (!progressService.StartNewRun(num, newGameName, newGameVisibility, 0, newGameDifficulty, (newGameCompetitive || newGameFreePlay || newGameMap == NeedleMap.MultiHaystacks) ? 6 : newGameTargetPlayerCount, NewGamePileForStart, newGameFreePlay, newGameMap, newGameImpossibleMode, newGameCompetitive, newGameChillMode, NewGameUsesPhysicsHaystack, newGameEndlessMode))
			{
				campaignSlotUx.SetPersistenceFailure(progressService, $"Could not create the new game in slot {num + 1}.");
				RefreshAll(force: true);
				PresentConnectionErrorOnce(campaignSlotUx.Feedback);
				return;
			}
			if (!newGameDayNightCycle && !newGameCompetitive)
			{
				progressService.TrySetSlotDayNightCycle(num, on: false);
			}
			if (newGameStreamerMode && !newGameCompetitive)
			{
				progressService.TrySetSlotStreamerMode(num, on: true);
			}
			ApplyNewGameEndlessRegrow(num);
			RecoveryPrefs.SetInt(ContinueCampaignSlotKey, num);
			session.MaxPlayers = 6;
			RunNetworkOperationAsync(() => HostSessionAsync(newGameName, newGameVisibility));
		}

		private Task HostLocalSessionAsync()
		{
			if (SteamLobbySessionAdapter.PlaytestInspectionEnabled && !SteamLobbySessionAdapter.LocalLaunchRequested)
			{
				return HostSessionAsync(string.Empty, 2);
			}
			if (session != null && session.StartLocalHost())
			{
				BeginAutoStartCampaign();
			}
			return Task.CompletedTask;
		}

		private int FindSlotForNewGame()
		{
			if (progressService == null)
			{
				return -1;
			}
			for (int i = 0; i < 50; i++)
			{
				if (!progressService.GetSlotSummary(i).Occupied)
				{
					return i;
				}
			}
			return -1;
		}

		private void SelectLoadSlot(int slotIndex)
		{
			if (!(progressService == null) && slotIndex >= 0 && slotIndex < 50 && progressService.GetSlotSummary(slotIndex).Occupied)
			{
				loadSelectedSlot = slotIndex;
				loadGameVisibility = Mathf.Clamp(progressService.GetSlotSummary(slotIndex).SessionVisibility, 0, SessionVisibilityNames.Length - 1);
				loadDeleteArmed = false;
				RefreshAll(force: false);
			}
		}

		private void LoadSelectedSave()
		{
			if (progressService == null || session == null || loadSelectedSlot < 0 || !progressService.GetSlotSummary(loadSelectedSlot).Occupied)
			{
				LogLoadRefused("no occupied save is selected");
				return;
			}
			CampaignSlotSummary slotSummary = progressService.GetSlotSummary(loadSelectedSlot);
			if (slotSummary.NewerVersionOnly)
			{
				LogLoadRefused("its haystack is from a newer version of the game");
				ShowNotice(GameLocalization.Text("This save's haystack comes from a newer version of the game (the beta), and this version can't build it. Your save is kept as it is: play it on the beta."));
			}
			else if (slotSummary.NewerVersionContent && newerVersionLoadConfirmedSlot != loadSelectedSlot)
			{
				int slot = loadSelectedSlot;
				Debug.Log($"[ProductionCanvasHud] Save {slot + 1} was last played on a newer version; asking first.");
				ShowWarningConfirm(GameLocalization.Text("This save was last played on a newer version of the game (the beta). Things this version doesn't have won't appear here, but they stay in your save and come back when you play it on the beta again."), () =>
				{
					if (loadSelectedSlot == slot)
					{
						if (!progressService.PreserveCopyBeforeNewerVersionSlot(slot))
						{
							LogLoadRefused("no copy of the save could be kept");
							ShowNotice(GameLocalization.Text("Could not keep a copy of this save before opening it, so it was not opened. Nothing was changed."));
						}
						else
						{
							newerVersionLoadConfirmedSlot = slot;
							LoadSelectedSave();
						}
					}
				}, "Continue");
			}
			else
			{
				newerVersionLoadConfirmedSlot = -1;
				Debug.Log($"[ProductionCanvasHud] Load pressed for save {loadSelectedSlot + 1}.");
				BeginMenuLaunchFade(LoadSelectedSaveAfterFade);
			}
		}

		private void BeginMenuLaunchFade(Action launch)
		{
			if (menuLaunchFadePending || networkOperationInProgress || view == null)
			{
				LogLoadRefused($"launch blocked (fade pending {menuLaunchFadePending}, network operation {networkOperationInProgress})");
				return;
			}
			menuLaunchFadePending = true;
			view.BeginLoadingFade();
			StartCoroutine(LaunchAfterMenuFade(launch));
		}

		private IEnumerator LaunchAfterMenuFade(Action launch)
		{
			yield return new WaitForSecondsRealtime(0.32f);
			if (view != null)
			{
				view.ShowLoadingImmediately();
			}
			yield return null;
			menuLaunchFadePending = false;
			lastPresentedConnectionError = string.Empty;
			try
			{
				launch();
			}
			catch (Exception ex)
			{
				Debug.LogException(ex, this);
				PresentConnectionErrorOnce(ex.Message);
			}
			finally
			{
				RefreshAll(force: true);
			}
		}

		private void LoadSelectedSaveAfterFade()
		{
			if (progressService == null || session == null || loadSelectedSlot < 0)
			{
				LogLoadRefused("no save selected after the fade");
				return;
			}
			CampaignSlotSummary slotSummary = progressService.GetSlotSummary(loadSelectedSlot);
			if (!slotSummary.Occupied)
			{
				LogLoadRefused("the selected save is empty after the fade");
			}
			else if (!SearchPileModes.IsEnabled(slotSummary.PileMode))
			{
				LogLoadRefused("level disabled");
				campaignSlotUx.SetFailure("This level is temporarily disabled. Your save has been kept.");
				RefreshAll(force: true);
			}
			else if (!slotSummary.CanResume)
			{
				LogLoadRefused($"save cannot resume (completed {slotSummary.Completed})");
				RefreshAll(force: true);
			}
			else if (!progressService.ResumeSlotWithVisibility(loadSelectedSlot, loadGameVisibility))
			{
				LogLoadRefused("ResumeSlot failed: " + progressService.LastPersistenceError);
				campaignSlotUx.SetPersistenceFailure(progressService, $"Could not load save {loadSelectedSlot + 1}.");
				RefreshAll(force: true);
				PresentConnectionErrorOnce(campaignSlotUx.Feedback);
			}
			else
			{
				session.MaxPlayers = 6;
				Debug.Log($"[ProductionCanvasHud] Save {loadSelectedSlot + 1} resumed; hosting (can start {session.CanStart}, " + $"cloud conflict {progressService.HasCloudSaveConflict}).");
				RecoveryPrefs.SetInt(ContinueCampaignSlotKey, loadSelectedSlot);
				RunNetworkOperationAsync(() => HostSessionAsync(string.Empty, loadGameVisibility));
			}
		}

		private void LogLoadRefused(string reason)
		{
			Debug.LogWarning("[ProductionCanvasHud] Load did not start: " + reason + ".");
		}

		private void DeleteSelectedSave()
		{
			if (progressService == null || loadSelectedSlot < 0 || !progressService.GetSlotSummary(loadSelectedSlot).Occupied)
			{
				return;
			}
			if (!loadDeleteArmed)
			{
				loadDeleteArmed = true;
				RefreshAll(force: false);
				return;
			}
			loadDeleteArmed = false;
			if (!progressService.DeleteSlot(loadSelectedSlot))
			{
				campaignSlotUx.SetPersistenceFailure(progressService, $"Could not delete save {loadSelectedSlot + 1}.");
			}
			RefreshAll(force: true);
		}

		private async Task HostSessionAsync(string sessionName, int visibility)
		{
			if (session == null)
			{
				return;
			}
			if (SteamLobbySessionAdapter.LocalLaunchRequested || visibility == 3)
			{
				await HostLocalSessionAsync();
				return;
			}
			if (steamLobby != null && !steamLobby.IsAvailable)
			{
				steamLobby.InitializeSteam();
			}
			if (steamLobby != null && steamLobby.IsAvailable && steamLobby.IsOfflineMode)
			{
				Debug.Log("[ProductionCanvasHud] Steam is in offline mode: the save is hosted locally.");
				if (session.StartLocalHost())
				{
					BeginAutoStartCampaign();
				}
			}
			else if (steamLobby != null && steamLobby.IsAvailable)
			{
				await session.HostRelayAsync();
				if (!session.IsHost)
				{
					Debug.LogWarning("[ProductionCanvasHud] Steam hosting did not start: " + session.LastError);
				}
				if (session.IsHost)
				{
					steamLobby.CreateForCurrentSession(sessionName, ToPlatformVisibility(visibility));
					BeginAutoStartCampaign();
				}
			}
			else
			{
				campaignSlotUx.SetFailure("Steam is unavailable. Start Steam and launch Needle in a Haystack from your Steam Library.");
				RefreshAll(force: true);
				PresentConnectionErrorOnce("Steam is unavailable. Start Steam and launch Needle in a Haystack from your Steam Library.");
			}
		}

		private void BeginAutoStartCampaign()
		{
			if (autoStartRoutine != null)
			{
				StopCoroutine(autoStartRoutine);
			}
			autoStartRoutine = StartCoroutine(AutoStartCampaignRoutine());
		}

		private IEnumerator AutoStartCampaignRoutine()
		{
			float deadline = Time.unscaledTime + 8f;
			while (Time.unscaledTime < deadline)
			{
				if (session == null || !session.IsListening || !session.IsHost || IsGameplayScene || (campaignDirector != null && campaignDirector.TryStartSelectedCampaign()))
				{
					yield break;
				}
				yield return null;
			}
			string text = campaignDirector?.LastTransitionError;
			if (string.IsNullOrWhiteSpace(text))
			{
				text = progressService?.LastPersistenceError;
			}
			if (string.IsNullOrWhiteSpace(text))
			{
				text = "The network connection failed. Please try again.";
			}
			Debug.LogWarning("[ProductionCanvasHud] The saved job did not auto-start after hosting: " + text);
			session?.EndSessionWithError(text);
		}

		private static PlatformLobbyVisibility ToPlatformVisibility(int stored)
		{
			return Mathf.Clamp(stored, 0, 2) switch
			{
				1 => PlatformLobbyVisibility.Public, 
				2 => PlatformLobbyVisibility.Private, 
				_ => PlatformLobbyVisibility.FriendsOnly, 
			};
		}

		private void CycleLoadVisibility(int direction)
		{
			if (!networkOperationInProgress)
			{
				loadGameVisibility = (loadGameVisibility + direction + SessionVisibilityNames.Length) % SessionVisibilityNames.Length;
				RefreshAll(force: false);
			}
		}

		private void OpenLoadPage()
		{
			progressService?.EndCompetitiveMemoryRun();
			loadGameVisibility = 0;
			loadSelectedSlot = -1;
			loadDeleteArmed = false;
			mainPage = MainPage.Load;
			RefreshAll(force: true);
		}

		private void OpenLeaderboardPage()
		{
			mainPage = MainPage.Leaderboards;
			steamLeaderboards?.RefreshGlobal();
			RefreshAll(force: true);
		}

		private void RefreshLeaderboard()
		{
			steamLeaderboards?.RefreshGlobal();
			RefreshAll(force: false);
		}

		private string FormatLeaderboardScore(SteamLeaderboardService.Entry entry, bool hay, bool money)
		{
			if (!money)
			{
				if (!hay)
				{
					if (!steamLeaderboards.ShowingCount)
					{
						return SteamLeaderboardService.FormatMilliseconds(entry.Milliseconds);
					}
					return entry.Score.ToString("N0", CultureInfo.InvariantCulture);
				}
				return EconomyDisplay.Hay(entry.Score).ToString();
			}
			return "$" + entry.Score.ToString("N0", CultureInfo.InvariantCulture);
		}

		private bool IsImpossibleLeaderboardTime(SteamLeaderboardService.Entry entry)
		{
			if (steamLeaderboards == null || steamLeaderboards.ShowingHay || steamLeaderboards.ShowingMoney || steamLeaderboards.ShowingCount)
			{
				return false;
			}
			double num = (steamLeaderboards.ShowingHayClear ? 90.0 : 30.0);
			if (entry.Milliseconds > 0)
			{
				return (double)entry.Milliseconds < num * 1000.0;
			}
			return false;
		}

		private void RefreshLeaderboardPage()
		{
			view.SetTitle(string.Empty);
			bool flag = steamLeaderboards?.ShowingHay ?? false;
			bool flag2 = steamLeaderboards?.ShowingMoney ?? false;
			ProductionCanvasView productionCanvasView = view;
			bool clear = steamLeaderboards?.ShowingHayClear ?? false;
			SteamLeaderboardService steamLeaderboardService = steamLeaderboards;
			productionCanvasView.SetLeaderboardCategory(flag, flag2, clear, (object)steamLeaderboardService != null && steamLeaderboardService.SelectedMetric == LeaderboardMetric.Wins);
			view.SetLeaderboardMode(steamLeaderboards);
			StringBuilder stringBuilder = new StringBuilder(1024);
			IReadOnlyList<SteamLeaderboardService.Entry> readOnlyList = steamLeaderboards?.Entries;
			leaderboardCards.Clear();
			int num = 0;
			if (readOnlyList != null)
			{
				foreach (SteamLeaderboardService.Entry item in readOnlyList)
				{
					if (IsImpossibleLeaderboardTime(item))
					{
						num++;
					}
					else
					{
						leaderboardCards.Add(new ProductionCanvasView.LeaderboardCard(item.Rank - num, string.IsNullOrWhiteSpace(item.PlayerName) ? "Unknown player" : item.PlayerName.Trim(), FormatLeaderboardScore(item, flag, flag2), item.IsLocal));
					}
				}
			}
			view.SetLeaderboardCards(leaderboardCards, (steamLeaderboards == null || !steamLeaderboards.IsAvailable) ? string.Empty : (steamLeaderboards.IsLoadingDisplay ? (GameLocalization.Text("Loading") + "...") : "No scores yet. Be the first!"));
			if (readOnlyList != null)
			{
				int count = readOnlyList.Count;
				for (int i = 0; i < count; i++)
				{
					SteamLeaderboardService.Entry entry = readOnlyList[i];
					if (!IsImpossibleLeaderboardTime(entry))
					{
						string text = (string.IsNullOrWhiteSpace(entry.PlayerName) ? "UNKNOWN PLAYER" : entry.PlayerName.Trim());
						if (text.Length > 26)
						{
							text = text.Substring(0, 26);
						}
						string value = (entry.IsLocal ? "#F2B54A" : "#FFFFFF");
						stringBuilder.Append("<color=").Append(value).Append("><pos=28>")
							.Append(entry.Rank.ToString("N0", CultureInfo.InvariantCulture))
							.Append("<pos=165>")
							.Append(GameLocalization.PlayerText(text))
							.Append("<pos=790>")
							.Append(flag2 ? ("$" + entry.Score.ToString("N0", CultureInfo.InvariantCulture)) : (flag ? EconomyDisplay.Hay(entry.Score).ToString() : (steamLeaderboards.ShowingCount ? entry.Score.ToString("N0", CultureInfo.InvariantCulture) : SteamLeaderboardService.FormatMilliseconds(entry.Milliseconds))))
							.Append("</color>");
						if (i + 1 < count)
						{
							stringBuilder.AppendLine();
						}
					}
				}
			}
			view.SetNamedText("leaderboard_rows", stringBuilder.ToString());
			string text2 = ((steamLeaderboards == null) ? "STEAM LEADERBOARD SERVICE IS UNAVAILABLE" : steamLeaderboards.StatusMessage);
			view.SetNamedText("leaderboard_status", (text2 == "Ready") ? string.Empty : text2);
			view.SetButton("leaderboard_refresh", "F5  REFRESH", steamLeaderboards != null && !steamLeaderboards.IsBusy);
			view.SetButton("back_from_leaderboards", "ESC  BACK");
		}

		private void OpenJoinPage()
		{
			joinSelectedRow = -1;
			joinSearch = string.Empty;
			view.ClearJoinSearch();
			mainPage = MainPage.Find;
			RefreshJoinBrowser();
			RefreshAll(force: true);
		}

		private void SelectJoinTab(bool friends)
		{
			joinFriendsTab = friends;
			joinSelectedRow = -1;
			RefreshJoinBrowser();
			RefreshAll(force: false);
		}

		private void RefreshJoinBrowser()
		{
			if (!(steamLobby == null))
			{
				joinPage = 0;
				view.ResetJoinSessionScroll();
				joinSelectedRow = -1;
				ApplyJoinFiltersToSteam();
				if (joinFriendsTab)
				{
					steamLobby.RefreshFriendLobbies();
				}
				else
				{
					steamLobby.RefreshPublicLobbies();
				}
			}
		}

		private void SelectJoinRow(int index)
		{
			IReadOnlyList<SteamLobbyBrowserEntry> currentJoinEntries = CurrentJoinEntries;
			if (currentJoinEntries != null && index >= 0 && index < currentJoinEntries.Count)
			{
				joinSelectedRow = index;
				RefreshAll(force: false);
			}
		}

		private bool LoadMoreJoinSessions()
		{
			if (mainPage == MainPage.Find && !joinFriendsTab && steamLobby != null && !steamLobby.IsRefreshingPublicLobbies && steamLobby.HasMorePublicLobbies)
			{
				return steamLobby.LoadMorePublicLobbies();
			}
			return false;
		}

		private void ChangeJoinPage(int direction)
		{
			joinPage = Mathf.Clamp(joinPage + direction, 0, Mathf.Max(0, ((CurrentJoinEntries?.Count ?? 0) - 1) / 8));
			joinSelectedRow = -1;
			RefreshAll(force: false);
		}

		private string JoinListStatus(int shown)
		{
			if (joinFriendsTab)
			{
				return SteamLobbySessionAdapter.FriendListStatus(shown);
			}
			if (!(steamLobby != null) || !steamLobby.IsRefreshingPublicLobbies)
			{
				return SteamLobbySessionAdapter.PublicListStatus(shown);
			}
			return SteamLobbySessionAdapter.PublicListSearchingStatus;
		}

		private void JoinSelectedBrowserRow()
		{
			IReadOnlyList<SteamLobbyBrowserEntry> currentJoinEntries = CurrentJoinEntries;
			if (currentJoinEntries != null && joinSelectedRow >= 0 && joinSelectedRow < currentJoinEntries.Count && CanJoinEntry(currentJoinEntries[joinSelectedRow]) && !TryJoinRoyaleServerRow(currentJoinEntries[joinSelectedRow]))
			{
				steamLobby?.JoinLobby(currentJoinEntries[joinSelectedRow].LobbyId);
			}
		}

		private void OpenCreatePage()
		{
			OpenCreatePageAfterWarning();
		}

		private void OpenCreatePageAfterWarning()
		{
			progressService?.EndCompetitiveMemoryRun();
			campaignSlotUx.Reset();
			newGameVisibility = 0;
			newGameDifficulty = NeedleRunDifficulty.Easy;
			newGameTargetPlayerCount = 2;
			newGameDayNightCycle = false;
			newGameStreamerMode = false;
			newGameEndlessMode = false;
			newGameRegrowSpeed = EndlessRegrowSpeed.Normal;
			mainPage = MainPage.Create;
			RefreshAll(force: true);
		}

		private void CloseCreatePage()
		{
			campaignSlotUx.Reset();
			mainPage = MainPage.Root;
			RefreshAll(force: true);
		}

		internal static bool JoinEntryMatches(SteamLobbyBrowserEntry entry, string search)
		{
			if (string.IsNullOrWhiteSpace(search))
			{
				return true;
			}
			if (entry == null)
			{
				return false;
			}
			search = search.Trim();
			CompareInfo compare = CultureInfo.CurrentCulture.CompareInfo;
			if (!Has(entry.OwnerName) && !Has(entry.LobbyName) && !Has(entry.HaystackSize))
			{
				if (!string.IsNullOrEmpty(entry.HaystackSize))
				{
					return Has(GameLocalization.Text(entry.HaystackSize));
				}
				return false;
			}
			return true;
			bool Has(string text)
			{
				if (!string.IsNullOrEmpty(text))
				{
					return compare.IndexOf(text, search, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth) >= 0;
				}
				return false;
			}
		}

		private void SetJoinSearch(string value)
		{
			value = (value ?? string.Empty).Trim();
			if (!(value == joinSearch))
			{
				joinSearch = value;
				joinSearchPagesLeft = ((value.Length > 0) ? 3 : 0);
				joinSelectedRow = -1;
				view.ResetJoinSessionScroll();
				RefreshAll(force: false);
			}
		}

		private void RefreshFindPage()
		{
			view.SetSteamOnlyNetworking(steamOnly: true);
			view.SetTitle(string.Empty);
			view.SetButton("join_tab_friends", "FRIENDS");
			view.SetButton("join_tab_public", SteamLobbySessionAdapter.CanInspectPlaytestSessions ? "All sessions" : "PUBLIC");
			view.SetJoinSessionHeader();
			view.EnsureJoinSearch(SetJoinSearch);
			RefreshJoinFilters();
			view.SetTabActive("join_tab_friends", joinFriendsTab);
			view.SetTabActive("join_tab_public", !joinFriendsTab);
			IReadOnlyList<SteamLobbyBrowserEntry> currentJoinEntries = CurrentJoinEntries;
			if (joinSelectedRow >= (currentJoinEntries?.Count ?? 0))
			{
				joinSelectedRow = -1;
			}
			if ((joinSearch.Length > 0 || JoinFiltersNarrow) && (currentJoinEntries?.Count ?? 0) < 8 && joinSearchPagesLeft > 0 && LoadMoreJoinSessions())
			{
				joinSearchPagesLeft--;
			}
			int num = view.EnsureJoinSessionList(currentJoinEntries?.Count ?? 0, SelectJoinRow, () =>
			{
				LoadMoreJoinSessions();
			});
			view.SetButton("join_previous_page", "Previous", interactable: false, visible: false);
			view.SetButton("join_next_page", "Next", interactable: false, visible: false);
			for (int num2 = 0; num2 < num; num2++)
			{
				int num3 = num2;
				bool flag = currentJoinEntries != null && num3 < currentJoinEntries.Count;
				string label = string.Empty;
				if (flag)
				{
					SteamLobbyBrowserEntry steamLobbyBrowserEntry = currentJoinEntries[num3];
					string text = JoinPingLabel(steamLobbyBrowserEntry.EstimatedPingMs);
					string haystack = JoinSizeCell(steamLobbyBrowserEntry.IsCompatible, steamLobbyBrowserEntry.HaystackSize, ProductionCanvasView.JoinColumnRoom(3));
					int[] joinColumns = ProductionCanvasView.JoinColumns;
					string text2 = JoinNameCell(steamLobbyBrowserEntry, ProductionCanvasView.JoinColumnRoom(0));
					string mode = JoinModeCell(steamLobbyBrowserEntry, ProductionCanvasView.JoinColumnRoom(1));
					DescribeRoyaleServerRow(steamLobbyBrowserEntry, ref text2, ref mode, ref haystack);
					label = $"<pos={joinColumns[0]}>{text2}<pos={joinColumns[1]}>{mode}<pos={joinColumns[2]}>{text}" + $"<pos={joinColumns[3]}>{haystack}<pos={joinColumns[4]}>{JoinPlayersLabel(steamLobbyBrowserEntry)}" + $"<pos={joinColumns[5]}>{FormatSessionLength(steamLobbyBrowserEntry.SessionStartedAtUnix)}";
				}
				view.SetButton($"join_lobby_{num2}", label, flag, flag);
				view.SetButtonSelected($"join_lobby_{num2}", flag && num3 == joinSelectedRow);
			}
			string text3 = ((steamLobby == null || !steamLobby.IsAvailable) ? "Steam is offline. Launch Needle in a Haystack from your Steam Library." : steamLobby.StatusMessage);
			if (steamLobby != null && steamLobby.IsAvailable && steamLobby.StatusIsListResult)
			{
				text3 = JoinFilteredListStatus(currentJoinEntries?.Count ?? 0);
			}
			if (DeveloperAccessPolicy.IsLocalDeveloper)
			{
				string text4 = (DeveloperAccessPolicy.JoinAsSpectator ? "ON" : "OFF");
				text3 = (string.IsNullOrWhiteSpace(text3) ? ("F6  SPECTATOR " + text4) : (text3 + "    •    F6  SPECTATOR " + text4));
			}
			view.SetLobbyList(text3);
			view.SetButton("refresh_lobbies", (SteamLobbySessionAdapter.CanInspectPlaytestSessions && !joinFriendsTab) ? "Refresh" : "FIND FRIENDS", steamLobby != null && steamLobby.IsAvailable && !steamLobby.IsRefreshingPublicLobbies);
			bool flag2 = session != null && session.CanStart && !networkOperationInProgress;
			object obj;
			if (!DeveloperAccessPolicy.IsLocalDeveloper || !DeveloperAccessPolicy.JoinAsSpectator)
			{
				LocalPauseSettingsService localPauseSettingsService = settingsService;
				obj = (((object)localPauseSettingsService != null && localPauseSettingsService.LastInputWasGamepad) ? "JOIN GAME" : "X  JOIN GAME");
			}
			else
			{
				obj = "X  JOIN AS SPECTATOR";
			}
			string label2 = (string)obj;
			view.SetButton("join_selected", label2, flag2 && joinSelectedRow >= 0 && currentJoinEntries != null && joinSelectedRow < currentJoinEntries.Count && CanJoinEntry(currentJoinEntries[joinSelectedRow]));
			view.SetButton("back_from_find", "ESC  BACK");
		}

		private static string FormatSessionLength(long startedAtUnix)
		{
			if (startedAtUnix <= 0)
			{
				return "-";
			}
			long num = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - startedAtUnix;
			if (num < 0)
			{
				return "-";
			}
			TimeSpan timeSpan = TimeSpan.FromSeconds(num);
			if (!(timeSpan.TotalHours >= 1.0))
			{
				return $"{timeSpan.Minutes}m {timeSpan.Seconds}s";
			}
			return $"{(int)timeSpan.TotalHours}h {timeSpan.Minutes}m";
		}

		private void PublishSteamProgress()
		{
			if (!(steamLobby == null) && !(campaign == null))
			{
				int b = ((campaignDirector != null && campaignDirector.AuthoritativeLevelIndex >= 0) ? campaignDirector.AuthoritativeLevelIndex : ((progressService != null) ? progressService.CurrentLevelIndex : (-1)));
				int playerCount = ((haySearchDirector != null && haySearchDirector.IsSpawned) ? haySearchDirector.TargetPlayerCount : ((!(progressService != null)) ? 1 : progressService.ActiveNeedleTargetPlayerCount));
				steamLobby.PublishGameplayProgress(NeedleHaystackPlayerScale.DisplayName(playerCount), Mathf.Max(0, b));
				PublishSteamGameMode();
			}
		}

		private int GetPreferredCampaignLevelIndex()
		{
			if (campaign == null || campaign.LevelCount == 0)
			{
				return -1;
			}
			int num = ((progressService != null) ? progressService.ResumeLevelIndex : (-1));
			if (num < 0)
			{
				return -1;
			}
			return Mathf.Clamp(num, 0, campaign.LevelCount - 1);
		}

		private void StartPreferredCampaignLevel()
		{
			campaignDirector?.TryStartSelectedCampaign();
		}

		private void RefreshGameplay()
		{
			RefreshTimer();
			RefreshInteractionPrompt();
			view.SetSaveActivity(progressService != null && progressService.IsDiskWriteInFlight);
		}

		private void RefreshTimer()
		{
			PublishSteamProgress();
			bool flag = haySearchDirector != null && haySearchDirector.IsSpawned;
			double num = (flag ? ((double)haySearchDirector.ElapsedSeconds) : ((levelTimer != null) ? levelTimer.ElapsedSeconds : ((outdoorWorld != null) ? outdoorWorld.ElapsedSeconds : ((indoorStage != null) ? indoorStage.ElapsedSeconds : 0.0))));
			view.SetTimer(flag ? FormatTimerCompact(num) : RunClock.Format(num));
			SetClockHandsVisible(!flag);
			if (!flag)
			{
				DriveClockHands(num);
			}
			long authoritativeMoney = (flag ? haySearchDirector.CrewCash : ((campaignVanHub != null) ? campaignVanHub.CrewBank : (-1)));
			long num2 = ResolveDisplayedGameplayMoney(authoritativeMoney);
			view.SetNamedText("hud_money", (!flag && num2 >= 0) ? ("<color=#6BAE66>$ " + EconomyDisplay.CompactMoney(num2) + "</color>") : string.Empty);
			view.SetSessionHayCollected(flag, flag ? haySearchDirector.SessionHayCollected : 0);
			view.SetNamedText("hud_tower", string.Empty);
			RefreshStreamerModeHud(flag);
			RefreshDailyQuota();
			RefreshCrewRates(flag);
			RefreshHealthBar();
		}

		private void RefreshCrewRates(bool needleSearch)
		{
			if ((haySearchDirector && haySearchDirector.ClearingFarm) || !needleSearch || haySearchDirector == null || CompetitiveRace.Active != null)
			{
				view.SetCrewRates(visible: false, null, null);
				return;
			}
			float unscaledTime = Time.unscaledTime;
			crewEarnings.Sample(haySearchDirector, haySearchDirector.CrewCash, unscaledTime);
			GameplayTips obj = gameplayTips;
			HaystackDirector director = haySearchDirector;
			ProductionCanvasView productionCanvasView = view;
			LocalPauseSettingsService localPauseSettingsService = settingsService;
			obj.Tick(director, productionCanvasView, ((object)localPauseSettingsService == null || !localPauseSettingsService.IsPauseMenuOpen) && !CrewUpgradeMenu.IsLocalOpen && !settingsOpen);
			if (!(unscaledTime < nextCrewRatesRefresh) || crewHayLeft < 0)
			{
				nextCrewRatesRefresh = unscaledTime + 0.5f;
				crewHayLeft = haySearchDirector.RemainingPileHay;
				string rate = EconomyDisplay.MoneyText("${0}/min", crewEarnings.PerMinute);
				view.SetCrewRates(visible: true, rate, EconomyDisplay.HayText("Hay left: {0:N0}", crewHayLeft));
			}
		}

		private void RefreshDailyQuota()
		{
            if (haySearchDirector && haySearchDirector.ClearingFarm) {view.SetDailyQuota(false,null,null,null,Color.white); return;}
			if (haySearchDirector && haySearchDirector.FarmTasksActive)
            {
                int stage = haySearchDirector.FarmTaskStage;
                int lesson = stage == 3 ? 2 : stage == 6 ? 5 : stage;
                int number = lesson <= 2 ? lesson : Mathf.Min(5,lesson - (lesson >= 7 ? 2 : 1));
                string keys = string.Empty;
                if (stage == 1)
                {
                    int seen = haySearchDirector.FarmLessonInputs;
                    string move = BindingKey(GameBindingAction.MoveForward) + " " + BindingKey(GameBindingAction.MoveLeft) + " " +
                        BindingKey(GameBindingAction.MoveBackward) + " " + BindingKey(GameBindingAction.MoveRight);
                    string sprint = BindingKey(GameBindingAction.Sprint) + " · " + GameLocalization.Text("Sprint");
                    keys = ((seen & 1) != 0 ? "<color=#94E59B>✓ " + move + "</color>" : move) + "    " +
                        ((seen & 2) != 0 ? "<color=#94E59B>✓ " + sprint + "</color>" : sprint);
                }
                else if (lesson == 2 || lesson == 5)
                    keys = BindingKey(GameBindingAction.LeftGrab);
                else if (stage == 4)
                    keys = BindingKey(GameBindingAction.Interact);
                view.SetPinnedGameplayNotice("milestone", null, null);
                view.SetDailyQuota(true, FarmTaskText.Get(0) + "  " + number + "/5", FarmTaskText.Get(lesson), keys, CleanHudArtwork.GrassInk);
                return;
            }
            bool flag = !DailyQuotaPolicy.Enabled;
			view.SetPinnedGameplayNotice("milestone", (!flag && haySearchDirector != null && haySearchDirector.IsSpawned) ? haySearchDirector.MilestoneGoalText() : null, MinimalUiIcons.Get("Unlock"));
			view.SetCompetitiveStandings(CompetitiveRace.Active);
			if (CompetitiveRace.Active != null)
			{
				view.SetDailyQuota(visible: false, null, null, null, Color.white);
				return;
			}
			if (!(haySearchDirector != null) || !haySearchDirector.DailyQuotaVisible)
			{
				int num = ((flag && haySearchDirector != null && haySearchDirector.IsSpawned) ? haySearchDirector.CurrentMilestone : 0);
				if (num > 0)
				{
					int b = MilestonePolicy.Target(num);
					string amount = Mathf.Min(haySearchDirector.MilestoneProgress, b).ToString("N0") + "/" + b.ToString("N0");
					view.SetDailyQuota(visible: true, GameLocalization.Format("Milestone {0}/{1}", num, 7), HaystackDirector.MilestoneObjectiveText(num, amount), string.Empty, Color.white);
				}
				else
				{
					view.SetDailyQuota(visible: false, null, null, null, Color.white);
				}
				return;
			}
			DailyQuotaState dailyQuota = haySearchDirector.DailyQuota;
			bool flag2 = dailyQuota.IsPaymentWindow(haySearchDirector.DailyQuotaNow);
			double num2 = ((flag2 || dailyQuota.Failed) ? dailyQuota.Remaining(haySearchDirector.DailyQuotaNow) : Math.Max(0.0, 720.0 - dailyQuota.Elapsed(haySearchDirector.DailyQuotaNow)));
			if (!dailyQuota.Failed && dailyQuota.Rate > 0f)
			{
				num2 /= (double)dailyQuota.Rate;
			}
			string text = FormatTimerCompact(Math.Ceiling(num2));
			string status = GameLocalization.Format(dailyQuota.Failed ? "Storm ends in {0}" : (flag2 ? "Pay within {0}" : "Sunset in {0}"), text);
			long crewCash = haySearchDirector.CrewCash;
			Color color = (dailyQuota.CanPay(crewCash) ? new Color32(135, 206, 127, byte.MaxValue) : new Color32(239, 101, 91, byte.MaxValue));
			int gnomeFavourPercent = haySearchDirector.GnomeFavourPercent;
			view.SetDailyQuota(visible: true, (gnomeFavourPercent > 0) ? GameLocalization.Format("Day {0} · Gnome's favour +{1}%", dailyQuota.Day, gnomeFavourPercent) : GameLocalization.Format("Day {0}", dailyQuota.Day), EconomyDisplay.MoneyText("${0:N0} / ${1:N0}", crewCash, dailyQuota.Target), status, color);
			view.SetDailyQuotaWarning(dailyQuota.Day, DailyQuotaPolicy.PaymentWarningStage(dailyQuota, haySearchDirector.DailyQuotaNow));
			view.SetQuotaPaymentNotice(dailyQuota.Day, flag2 && !dailyQuota.Failed);
		}

		private void RefreshHealthBar()
		{
			bool flag = false;
			view?.SetHealthBar(flag ? ownerVitals.HealthFraction : 0f, flag);
		}

		private long ResolveDisplayedGameplayMoney(long authoritativeMoney)
		{
			if (authoritativeMoney < 0)
			{
				lastDisplayedGameplayMoney = -1L;
				animatedGameplayMoney = -1f;
				animatedGameplayMoneyTarget = -1L;
				animatedGameplayMoneyStartedAt = -1f;
				return -1L;
			}
			if (lastDisplayedGameplayMoney < 0 || animatedGameplayMoney < 0f)
			{
				lastDisplayedGameplayMoney = authoritativeMoney;
				animatedGameplayMoney = authoritativeMoney;
				animatedGameplayMoneyFrom = authoritativeMoney;
				animatedGameplayMoneyTarget = authoritativeMoney;
				animatedGameplayMoneyStartedAt = -1f;
				return authoritativeMoney;
			}
			if (authoritativeMoney != lastDisplayedGameplayMoney)
			{
				bool num = authoritativeMoney > lastDisplayedGameplayMoney;
				animatedGameplayMoney = GameplayMoneyCountUpPolicy.Evaluate(animatedGameplayMoneyFrom, animatedGameplayMoneyTarget, Time.unscaledTime - animatedGameplayMoneyStartedAt, animatedGameplayMoneyDuration, animatedGameplayMoney);
				animatedGameplayMoneyFrom = animatedGameplayMoney;
				animatedGameplayMoneyTarget = authoritativeMoney;
				animatedGameplayMoneyStartedAt = Time.unscaledTime;
				animatedGameplayMoneyDuration = GameplayMoneyCountUpPolicy.ResolveDuration((int)Math.Clamp(Math.Abs(authoritativeMoney - lastDisplayedGameplayMoney), 1L, 2147483647L));
				if (num)
				{
					view.PlayMoneyIncreaseAnimation();
				}
				else
				{
					view.PlayMoneyDecreaseAnimation();
				}
				lastDisplayedGameplayMoney = authoritativeMoney;
			}
			if (animatedGameplayMoneyStartedAt >= 0f)
			{
				float num2 = Time.unscaledTime - animatedGameplayMoneyStartedAt;
				animatedGameplayMoney = GameplayMoneyCountUpPolicy.Evaluate(animatedGameplayMoneyFrom, animatedGameplayMoneyTarget, num2, animatedGameplayMoneyDuration, animatedGameplayMoney);
				if (num2 >= animatedGameplayMoneyDuration)
				{
					animatedGameplayMoney = animatedGameplayMoneyTarget;
					animatedGameplayMoneyStartedAt = -1f;
				}
			}
			return GameplayMoneyCountUpPolicy.DisplayAmount(animatedGameplayMoney, animatedGameplayMoneyTarget, animatedGameplayMoneyStartedAt >= 0f);
		}

		private void DriveClockHands(double seconds)
		{
			if (!resolvedClockHands)
			{
				resolvedClockHands = true;
				Transform transform = ((view != null) ? view.ClockDial : null);
				if (transform != null)
				{
					minuteHand = transform.Find("Minute Hand") as RectTransform;
					hourHand = transform.Find("Hour Hand") as RectTransform;
				}
			}
			if (!(minuteHand == null) || !(hourHand == null))
			{
				float num = RunClock.HourOfDay(seconds);
				float num2 = (num - Mathf.Floor(num)) * 60f;
				if (minuteHand != null)
				{
					minuteHand.localRotation = Quaternion.Euler(0f, 0f, (0f - num2) * 6f);
				}
				if (hourHand != null)
				{
					hourHand.localRotation = Quaternion.Euler(0f, 0f, (0f - num % 12f) * 30f);
				}
			}
		}

		private void SetClockHandsVisible(bool visible)
		{
			if (!resolvedClockHands)
			{
				resolvedClockHands = true;
				Transform transform = ((view != null) ? view.ClockDial : null);
				if (transform != null)
				{
					minuteHand = transform.Find("Minute Hand") as RectTransform;
					hourHand = transform.Find("Hour Hand") as RectTransform;
				}
			}
			if (minuteHand != null && minuteHand.gameObject.activeSelf != visible)
			{
				minuteHand.gameObject.SetActive(visible);
			}
			if (hourHand != null && hourHand.gameObject.activeSelf != visible)
			{
				hourHand.gameObject.SetActive(visible);
			}
		}

        private bool TryGetShredderReleasePrompt(out string keys)
        {
            keys = string.Empty;
            if (!ownerItems || !ownerPlayer || !ownerPlayer.ViewCamera)
                return false;

            var left = ownerItems.GetHeldItem(HandSide.Left) as HayPiecePickup;
            var right = ownerItems.GetHeldItem(HandSide.Right) as HayPiecePickup;
            bool leftHay = left && !left.IsNeedle && !left.IsRare;
            bool rightHay = right && !right.IsNeedle && !right.IsRare;
            if (!leftHay && !rightHay)
                return false;

            var aim = ownerPlayer.ViewCamera.ViewportPointToRay(new Vector3(.5f, .5f));
            foreach (var station in HayBalerStationMarker.Enabled)
            {
                if (!station || !station.HasPower || !station.DepositCollider ||
                    station.gameObject.scene != ownerPlayer.gameObject.scene ||
                    !station.DepositCollider.Raycast(aim, out _, 3f))
                    continue;

                keys = leftHay && rightHay ? GrabKeysToken() :
                    BindingKey(leftHay ? GameBindingAction.LeftGrab : GameBindingAction.RightGrab);
                return true;
            }
            return false;
        }
		private void RefreshInteractionPrompt()
		{
			bool flag = false;
			float fraction = 0f;
			lookPromptRows.Clear();
			string text = string.Empty;
			string statement = string.Empty;
			Transform transform = null;
			Color color = Color.white;
			HandheldItem handheldItem = ((ownerItems != null) ? (ownerItems.GetHeldItem(HandSide.Right) ?? ownerItems.GetHeldItem(HandSide.Left)) : null);
			bool flag2 = ownerHands != null && ownerItems != null && ownerHands.IsOwnerOrdinaryHandFree(HandSide.Left) && !ownerItems.IsOwnerHandOccupied(HandSide.Left);
			if (ownerPlayer != null)
			{
				HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
				if ((object)activeLocalDirector != null && activeLocalDirector.IsRescueBoarded(ownerPlayer.OwnerClientId))
				{
					if (activeLocalDirector.Rescue.Phase == HelicopterRescuePhase.Boarding)
					{
						lookPromptRows.Add((BindingKey(GameBindingAction.Jump), "Let go"));
					}
					goto IL_19aa;
				}
			}
			if (HaystackDirector.IsInCannonOwner(ownerPlayer))
			{
				text = "Cannon";
				lookPromptRows.Add((BindingKey(GameBindingAction.Jump), "Fire yourself"));
				lookPromptRows.Add(("G", "Exit"));
			}
			else if (handheldItem is PigNpcItem)
            {
                text = HayToolNames.DisplayName(HayTool.Pig);
                lookPromptRows.Add((BindingKey(GameBindingAction.RightGrab), "Throw"));
                lookPromptRows.Add(("G", "Drop"));
            }
            else if (handheldItem is HayPiecePickup { UsesChargedThrowInput: true } ||
                ownerItems?.GetHeldItem(HandSide.Left) is HayPiecePickup { UsesChargedThrowInput: true })
            {
                HandheldItem machineHay = handheldItem is HayPiecePickup { UsesChargedThrowInput: true }
                    ? handheldItem : ownerItems.GetHeldItem(HandSide.Left);
                bool chinese = GameLocalization.CurrentCode.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
                text = PropDisplayNames.Simplify(machineHay.DisplayName);
                lookPromptRows.Add((BindingKey(GameBindingAction.RightGrab), chinese ? "蓄力投掷" : "Charge throw"));
                lookPromptRows.Add(("G", chinese ? "丢下" : "Drop"));
            }
            else if (HorseNpcItem.IsPlayerRiding(ownerPlayer))
			{
				text = "Horse";
				lookPromptRows.Add(("W A S D", "Ride"));
				lookPromptRows.Add((BindingKey(GameBindingAction.Sprint), "Gallop"));
				lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Dismount"));
			}
            else if (TryGetShredderReleasePrompt(out string releaseKeys))
            {
                text = HayToolNames.DisplayName(HayTool.Shredder);
                string action = GameLocalization.CurrentCode.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
                    ? "松开，投入草料" : "Release to sell hay";
                lookPromptRows.Add((releaseKeys, action));
            }
			else
			{
				if (haySearchDirector != null)
				{
					HayInventoryWorldItem hayInventoryWorldItem = HaystackDirector.LocalOperatedCrane(ownerPlayer);
					if ((object)hayInventoryWorldItem != null)
					{
						text = HayToolNames.DisplayName(HayTool.Crane);
						statement = haySearchDirector.AddCraneCabPrompt(hayInventoryWorldItem, lookPromptRows, BindingKey, CompactKeyToken);
						goto IL_19aa;
					}
				}
				if (HaystackDirector.IsOnBenchOwner(ownerPlayer))
				{
					text = HayToolNames.DisplayName(HayTool.Bench);
					string text2 = CompactKeyToken(BindingKey(GameBindingAction.Interact));
					string text3 = CompactKeyToken(BindingKey(GameBindingAction.Jump));
					lookPromptRows.Add(((text2 == text3) ? text2 : (text2 + "/" + text3), "Stand up"));
				}
				else
				{
					if (ownerPlayer != null)
					{
						HaystackDirector activeLocalDirector2 = HaystackDirector.ActiveLocalDirector;
						if ((object)activeLocalDirector2 != null && activeLocalDirector2.CanAimRescueRope(ownerPlayer))
						{
							lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Grab rope"));
							goto IL_19aa;
						}
					}
					BirdAgent birdAgent = BirdAgent.FindRecoverableOwner(ownerPlayer);
					if ((object)birdAgent != null)
					{
						lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Take item"));
						transform = birdAgent.transform;
					}
					else
					{
						ClawMachineStation clawMachineStation = ClawMachineStation.ForPlayer(ownerPlayer);
						PlayerVitals target;
						HayGambleWheelMarker marker;
						if ((object)clawMachineStation != null)
						{
							text = "The claw";
							if (clawMachineStation.CanAim)
							{
								lookPromptRows.Add(("W A S D", "Move claw"));
								lookPromptRows.Add((BindingKey(GameBindingAction.Jump), "Drop claw"));
							}
							lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Leave controls"));
						}
						else if (ownerHands != null && ownerHands.IsPushingWheelbarrowOwner)
						{
							lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Empty"));
							lookPromptRows.Add((GrabKeysToken(), "Let go"));
							if (haySearchDirector != null)
							{
								statement = haySearchDirector.FullStorageWarning(HayTool.Wheelbarrow, ownerHands.PushedWheelbarrowCargoOwner, placed: false);
							}
						}
						else if (ownerVitals != null && ownerVitals.TryGetAimedReviveTargetOwner(out target))
						{
							text = "Downed teammate";
							lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Revive"));
							transform = target.transform;
						}
						else if (handheldItem is HayPiecePickup hayPiecePickup && HayGambleWheelMarker.CanAccept(hayPiecePickup) && HaystackDirector.TryGetAimedGambleWheelOwner(ownerPlayer, out marker))
						{
							text = "Gambling wheel";
							if (marker.IsSpinning)
							{
								statement = "Wheel is spinning";
							}
							else
							{
								lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Gamble " + hayPiecePickup.DisplayName));
							}
							transform = marker.OutlineRoot;
						}
						else
						{
							ClawMachineStation clawMachineStation2 = ClawMachineStation.FindAimedOwner(ownerPlayer);
							NeedleSewingMachineStation station;
							HayToolStationMarker marker2;
							HayGloveUpgradeStationMarker marker3;
							HayWheelbarrowVehicle cart;
							PlayerFeedbackBox box;
							CrewUpgradeTerminal terminal;
							FreePlayResetControl control;
							LooseHayClearControl control2;
							FindsClearControl control3;
							DevCashControl control4;
							FreePlayContractBoard board;
							int slot;
							NeedleCollectionBoard board2;
							GnomeTributeStatue statue;
							MachineUpgradeControl control5;
							if ((object)clawMachineStation2 != null)
							{
								text = "The claw";
								if (!clawMachineStation2.CanInsertPayment || (clawMachineStation2.HasPaidCredit && clawMachineStation2.Phase != ClawMachinePhase.Idle))
								{
									statement = "Machine in use";
								}
								else
								{
									lookPromptRows.Add((BindingKey(GameBindingAction.Interact), clawMachineStation2.EntryPrompt));
								}
								transform = clawMachineStation2.transform;
							}
							else if (HaystackDirector.TryGetAimedSewingMachineOwner(ownerPlayer, out station))
							{
								text = (SearchPileModes.IsMeshLevel ? "Check-in station" : "Sewing machine");
								if ((haySearchDirector != null && haySearchDirector.GetEquippedTool(ownerPlayer.OwnerClientId) == HayTool.Needle) || (ownerItems != null && (ownerItems.GetHeldItem(HandSide.Right) is HayPiecePickup { IsNeedle: not false } || ownerItems.GetHeldItem(HandSide.Left) is HayPiecePickup { IsNeedle: not false })))
								{
									lookPromptRows.Add((BindingKey(GameBindingAction.Interact), SearchPileModes.IsMeshLevel ? "Place objective" : "Place needle"));
								}
								else
								{
									statement = (SearchPileModes.IsMeshLevel ? ("Bring the " + SearchPileModes.Objective(SearchPileModes.ActiveMode) + " here") : "Place the needle here");
								}
								transform = station.OutlineRoot;
							}
							else if (HayToolStationMarker.TryGetLocalHovered(out marker2))
							{
								statement = GameLocalization.Text(ShopItemDescriptions.For(marker2.Tool));
								transform = marker2.DisplayVisual;
							}
							else if (HayGloveUpgradeStationMarker.TryGetLocalHovered(out marker3))
							{
								transform = marker3.DisplayVisual;
							}
							else if (ownerItems != null && ownerItems.HoveredPickupItem is HayPiecePickup { IsNeedle: not false } hayPiecePickup4)
							{
								text = UiTitleCase.Format(SearchPileModes.ObjectiveDisplayName(NeedleStackRules.ObjectiveMode));
								lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Pick up"));
								transform = hayPiecePickup4.transform;
							}
							else if (handheldItem is HayPiecePickup { IsNeedle: false } && HaystackDirector.TryGetAimedWheelbarrowOwner(ownerPlayer, out cart))
							{
								text = "Wheelbarrow";
								if (haySearchDirector != null)
								{
									statement = haySearchDirector.FullStorageWarning(HayTool.Wheelbarrow, cart.CargoUnits, placed: false);
								}
								lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Load hay"));
								transform = cart.transform;
							}
							else if (handheldItem is HayPiecePickup { IsNeedle: false, IsHayBale: false } && ownerItems != null && ownerItems.HoveredPickupItem is HayBucket hayBucket)
							{
								text = "Hay bucket";
								lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Put hay in bucket"));
								statement = EconomyDisplay.HayText("Hay: {0}", hayBucket.ContainedHayPieces);
								transform = hayBucket.transform;
							}
							else if (ownerItems?.HoveredPickupItem is HayPiecePickup { UsesChargedThrowInput: true } machineOutput)
							{
								text = PropDisplayNames.Simplify(machineOutput.DisplayName);
								lookPromptRows.Add((BindingKey(GameBindingAction.Interact), GameLocalization.CurrentCode.StartsWith("zh") ? "拾取" : "Pick up"));
								transform = machineOutput.transform;
							}
							else if (flag2 && ownerItems != null && ownerItems.HoveredPickupItem is HayPiecePickup { IsNeedle: false } hayPiecePickup7)
							{
								text = PropDisplayNames.Simplify(hayPiecePickup7.DisplayName);
								lookPromptRows.Add((BindingKey(GameBindingAction.LeftGrab), "Pick up"));
								transform = hayPiecePickup7.transform;
							}
							else if (flag2 && haySearchDirector != null && haySearchDirector.HasLocalHayPickupHover)
							{
								text = HayPiecePickup.FormatDisplayName(HayRarity.Common, 1, needle: false);
								lookPromptRows.Add((BindingKey(GameBindingAction.LeftGrab), "Pick up"));
							}
							else if (ownerItems != null && ownerItems.HoveredPickupItem is WrappedPackageFindItemBase { CanOpenWhileDropped: not false } wrappedPackageFindItemBase)
							{
								text = "Suspiciously well wrapped package";
								lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Open"));
								transform = wrappedPackageFindItemBase.transform;
							}
							else if (PlayerFeedbackBox.TryGetAimed(ownerPlayer, out box))
							{
								text = "Feedback";
								lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Open"));
								transform = box.transform;
							}
							else if (CrewUpgradeTerminal.TryGetAimed(ownerPlayer, out terminal))
							{
								text = "Online shop";
								lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Open"));
								transform = terminal.transform;
							}
							else if (FreePlayResetControl.TryGetAimed(ownerPlayer, out control))
							{
								text = string.Empty;
								statement = control.Director.PileResetStatus;
								if (!control.Director.PileResetLocked)
								{
									lookPromptRows.Add((BindingKey(GameBindingAction.Interact), control.Action));
								}
								transform = control.transform;
							}
							else if (LooseHayClearControl.TryGetAimed(ownerPlayer, out control2))
							{
								text = string.Empty;
								statement = GameLocalization.Text("Removes all loose hay, including hay on conveyors. Rare hay and needles are kept.");
								lookPromptRows.Add((BindingKey(GameBindingAction.Interact), control2.Action));
								transform = control2.transform;
							}
							else if (FindsClearControl.TryGetAimed(ownerPlayer, out control3))
							{
								text = string.Empty;
								statement = GameLocalization.Text("Sells the kinds of dug-up finds you choose. Finds you hold or display are kept.");
								lookPromptRows.Add((BindingKey(GameBindingAction.Interact), control3.Action));
								transform = control3.transform;
							}
							else if (DevCashControl.TryGetAimed(ownerPlayer, out control4))
							{
								text = string.Empty;
								statement = GameLocalization.Text("Adds money to the crew.");
								lookPromptRows.Add((BindingKey(GameBindingAction.Interact), control4.Action));
								transform = control4.transform;
							}
							else if (FreePlayContractBoard.TryGetAimed(ownerPlayer, out board, out slot))
							{
								text = "Contracts";
								if (board.Director.ContractActive == 0 && board.Director.ContractBoardOpensIn > 0.0)
								{
									statement = FreePlayContractBoard.CooldownText(board.Director.ContractBoardOpensIn);
								}
								else if (board.Director.ContractActive != 0 || !board.Director.ContractOffer(slot).IsEmpty)
								{
									if (board.Director.ContractActive == 0)
									{
										lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Accept contract"));
									}
									else if (board.Director.ContractActive == board.Director.ContractOffer(slot).Id)
									{
										lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Cancel contract"));
									}
									else
									{
										statement = GameLocalization.Text("A team contract is already active.");
									}
								}
								transform = board.PaperTarget(slot);
							}
							else if (NeedleCollectionBoard.TryGetAimed(ownerPlayer, out board2))
							{
								text = "Needle collection";
								if (!board2.Director.IsFreePlay)
								{
									statement = GameLocalization.Text("Finish the campaign to start your collection.");
								}
								else
								{
									if (board2.Director.CanPlaceCollectionNeedle(ownerPlayer))
									{
										lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Place needle"));
									}
									else
									{
										lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Choose perks"));
									}
									statement = GameLocalization.Text("Bring your needles here.");
								}
								transform = board2.transform;
							}
							else if (haySearchDirector != null && GnomeTributeStatue.TryGetAimed(ownerPlayer, out statue))
							{
								text = "Gnome tribute";
								DailyQuotaState dailyQuota = haySearchDirector.DailyQuota;
								if (dailyQuota.IsPaymentWindow(haySearchDirector.DailyQuotaNow))
								{
									string text4 = EconomyDisplay.MoneyText("Pay tribute · ${0:N0}", dailyQuota.Target);
									lookPromptRows.Add((BindingKey(GameBindingAction.Interact), dailyQuota.CanPay(haySearchDirector.CrewCash) ? text4 : ("<color=#FF6161>" + text4 + "</color>")));
								}
								else if (!dailyQuota.Failed)
								{
									statement = GameLocalization.Text("Return at sunset");
								}
								transform = statue.transform;
							}
							else if (MachineUpgradeControl.TryGetAimed(ownerPlayer, out control5))
							{
								text = control5.Title;
								statement = control5.Effect;
								if (control5.Machine.UpgradeLevel < MachineUpgradeBalance.PurchasableMaxLevel)
								{
									lookPromptRows.Add((BindingKey(GameBindingAction.Interact), control5.CanAfford ? control5.Action : ("<color=#FF6161>" + control5.Action + "</color>")));
								}
								else
								{
									statement = statement + " · " + GameLocalization.Text("Max level");
								}
								transform = control5.transform;
							}
							else
							{
								HorseNpcItem horseNpcItem = HorseNpcItem.FindAimedOwner(ownerPlayer);
								if ((object)horseNpcItem != null)
								{
									if (!horseNpcItem.IsTamed)
									{
										text = "Wild horse";
										statement = GameLocalization.Text("Feed it a carrot to tame it.");
										if (HorseNpcItem.LocalHoldsCarrot(ownerPlayer))
										{
											lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Feed"));
										}
									}
									else
									{
										text = "Horse";
										if (horseNpcItem.HasRider)
										{
											statement = GameLocalization.Text("Someone is already riding this horse.");
										}
										else
										{
											lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Ride"));
										}
									}
									transform = horseNpcItem.transform;
								}
								else
								{
									DogNpcItem dogNpcItem = DogNpcItem.FindAimedOwner(ownerPlayer);
									string displayName;
									HandSide pickupHand;
									string prompt;
									string displayName2;
									string targetName;
									if ((object)dogNpcItem != null)
									{
										if (!dogNpcItem.IsTamed)
										{
											text = "Wild dog";
											statement = GameLocalization.Text("Feed it a bone to tame it.");
											if (DogNpcItem.LocalHoldsBone(ownerPlayer))
											{
												lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Feed"));
											}
										}
										else
										{
											text = "Dog";
											statement = dogNpcItem.StatusText();
											lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Pet"));
											lookPromptRows.Add((BindingKey(GameBindingAction.Configure), dogNpcItem.IsFollowing(ownerPlayer.OwnerClientId) ? "Stop following" : "Follow me"));
										}
										transform = dogNpcItem.transform;
									}
									else if (ownerItems != null && !(ownerItems.HoveredPickupItem is HayPiecePickup) && ownerItems.TryGetHoveredPickup(out displayName, out pickupHand))
									{
										text = PropDisplayNames.Simplify(displayName);
										if (ownerItems.HoveredPickupItem is HayInventoryWorldItem machine && haySearchDirector != null)
										{
											statement = haySearchDirector.AutomationStatus(machine);
										}
										else if (ownerItems.HoveredPickupItem is HayBucket hayBucket2 && haySearchDirector != null)
										{
											statement = haySearchDirector.FullStorageWarning(HayTool.Bucket, hayBucket2.ContainedHayPieces, placed: false);
										}
										if (ownerItems.HoveredPickupItem is HayInventoryWorldItem { Tool: HayTool.Cannon, ToolActive: not false })
										{
											HayInventoryWorldItem hayInventoryWorldItem3 = (HayInventoryWorldItem)ownerItems.HoveredPickupItem;
											lookPromptRows.Add((BindingKey(GameBindingAction.Interact), HaystackDirector.CannonUseLabel(ownerPlayer, hayInventoryWorldItem3)));
											lookPromptRows.Add((BindingKey(GameBindingAction.LeftGrab), "Raise"));
											lookPromptRows.Add((BindingKey(GameBindingAction.RightGrab), "Lower"));
											if (hayInventoryWorldItem3.Automation.Phase == 0)
											{
												lookPromptRows.Add((BindingKey(GameBindingAction.Configure), "Hold to pick up"));
											}
										}
										else if (ownerItems.HoveredPickupItem is HayInventoryWorldItem { Tool: HayTool.Crane, ToolActive: not false })
										{
											lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Get in"));
											lookPromptRows.Add((BindingKey(GameBindingAction.Configure), "Hold to pick up"));
										}
										else if (ownerItems.HoveredPickupItem is HayInventoryWorldItem { Tool: HayTool.Bench, ToolActive: not false } hayInventoryWorldItem5)
										{
											statement = HaystackDirector.BenchSeatStatus(hayInventoryWorldItem5);
											lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Sit"));
											lookPromptRows.Add((BindingKey(GameBindingAction.Configure), "Hold to pick up"));
										}
										else
										{
											string action = ownerItems.HoveredPickupItem is PigNpcItem { IsChestCarryPig: true }
												? (GameLocalization.CurrentCode.StartsWith("zh") ? "扛起小猪" : "Carry pig")
												: PigNpcItem.CanFeedAimedOwner(ownerItems) ? "Feed"
												: HandheldItemController.RequiresStructurePickupHold(ownerItems.HoveredPickupItem) ? "Hold to pick up" : "Pick up";
											lookPromptRows.Add((BindingKey(GameBindingAction.Interact), action));
										}
										if (ownerItems.HoveredPickupItem is HayInventoryWorldItem { ToolActive: not false } hayInventoryWorldItem6 && AutomationCargoFilter.IsConfigurable(hayInventoryWorldItem6.Tool))
										{
											lookPromptRows.Add((BindingKey(GameBindingAction.Configure), "Configure"));
										}
										else if (ownerItems.HoveredPickupItem is HayInventoryWorldItem { ToolActive: not false } hayInventoryWorldItem7 && CranePolicy.IsMarker(hayInventoryWorldItem7.Tool))
										{
											lookPromptRows.Add((BindingKey(GameBindingAction.Configure), "Link to next crane"));
										}
										else if (ownerItems.HoveredPickupItem is HayInventoryWorldItem hayInventoryWorldItem8 && HaystackDirector.CanTurnPlaced(hayInventoryWorldItem8))
										{
											lookPromptRows.Add((BindingKey(GameBindingAction.Configure), HaystackDirector.TurnPlacedLabel(hayInventoryWorldItem8.Tool)));
										}
										if (ownerItems.HoveredPickupItem is RadioItem radioItem)
										{
											lookPromptRows.Add((BindingKey(GameBindingAction.LeftGrab), radioItem.IsPowered ? "Turn off" : "Turn on"));
											lookPromptRows.Add((BindingKey(GameBindingAction.RightGrab), "Next track"));
										}
										if (ownerItems.HoveredPickupItem is HayBucket hayBucket3)
										{
											statement = EconomyDisplay.HayText("Hay: {0}", hayBucket3.ContainedHayPieces);
										}
										transform = ((ownerItems.HoveredPickupItem != null) ? ownerItems.HoveredPickupItem.transform : null);
									}
									else if (handheldItem != null)
									{
										ParsePromptSegments(handheldItem.GetContextPromptOwner(ownerItems), lookPromptRows, ref statement);
										if (handheldItem is HayBucket hayBucket4 && haySearchDirector != null)
										{
											string text5 = haySearchDirector.FullStorageWarning(HayTool.Bucket, hayBucket4.ContainedHayPieces, placed: false);
											if (text5.Length > 0)
											{
												statement = text5;
											}
										}
									}
									else if (HaystackDirector.TryGetLocalEquippedToolPrompt(out prompt))
									{
										ParsePromptSegments(prompt, lookPromptRows, ref statement);
										flag = HaystackDirector.TryGetLocalVacuumFill(out fraction);
									}
									else if (ownerHands != null && ownerHands.HasLocalGrip)
									{
										lookPromptRows.Add((GrabKeysToken(), "Let go"));
										if (!ownerHands.IsPushingWheelbarrowOwner && ownerHands.HasHeldEdibleInsectOwner)
										{
											lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Eat"));
										}
									}
									else if (ownerItems != null && ownerItems.TryGetHoveredWorldItemName(out displayName2))
									{
										text = PropDisplayNames.Simplify(displayName2);
										ParsePromptSegments(ownerItems.ContextPrompt, lookPromptRows, ref statement);
										if (lookPromptRows.Count > 0 || !string.IsNullOrWhiteSpace(statement))
										{
											transform = ((ownerItems.HoveredWorldItem != null) ? ownerItems.HoveredWorldItem.transform : null);
										}
									}
									else if (ownerHands != null && ownerHands.TryGetHoveredGrabbableName(out targetName))
									{
										string text6 = PropDisplayNames.Simplify(targetName);
										if (ownerHands.TryGetHoveredGrabbable(out var hovered) && hovered != null && hovered.Body != null)
										{
											CampaignVanStockItem component = hovered.GetComponent<CampaignVanStockItem>();
											MissionCargoIntegrity component2 = hovered.GetComponent<MissionCargoIntegrity>();
											string text7 = string.Empty;
											if (component != null && component.HasRoundValue)
											{
												float num = ((component.StartingRoundValue > 0) ? ((float)component.RemainingRoundValue / (float)component.StartingRoundValue) : 0f);
												string arg = ((num > 0.62f) ? "#70DB78" : ((num > 0.28f) ? "#F1A33B" : "#F05A4F"));
												text7 = $"   <color={arg}>${EconomyDisplay.Money(component.RemainingRoundValue)}</color>";
											}
											if (component2 != null)
											{
												bool num2 = RepairSocket.IsObjectiveAvailableFor(hovered);
												text6 = component2.DisplayName;
												float integrity = component2.Integrity01;
												string text8 = ((integrity > 0.62f) ? "#70DB78" : ((integrity > 0.28f) ? "#F1A33B" : "#F05A4F"));
												text7 = "   <color=" + text8 + ">INTEGRITY " + $"{Mathf.RoundToInt(integrity * 100f)}%</color>";
												if (num2)
												{
													color = new Color(2.1f, 1.18f, 0.18f, 1f);
												}
											}
											else if (component != null && component.IsRequiredObjective)
											{
												color = new Color(2.1f, 1.18f, 0.18f, 1f);
											}
											text = text6 + "  <size=68%><color=#CBBFA4>" + FormatKilograms(hovered.Body.mass) + "</color>" + text7 + "</size>";
											transform = hovered.transform;
										}
										else
										{
											text = text6;
										}
										lookPromptRows.Add((GrabKeysToken(), "Hold to grab"));
									}
									else
									{
										VehicleCrane vehicleCrane = VehicleCrane.FindAimedCraneForPromptOwner(ownerPlayer);
										if ((object)vehicleCrane != null)
										{
											text = "Crane";
											lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Get in"));
											transform = vehicleCrane.transform;
										}
										else
										{
											VanDoorLever vanDoorLever = VanDoorLever.FindAimedLeverOwner(ownerPlayer);
											if ((object)vanDoorLever != null)
											{
												text = ((CompetitiveRace.Active != null) ? "Ready button" : "Van lever");
												CampaignVanHub hub = vanDoorLever.Hub;
												transform = OutlineRootOf(vanDoorLever.transform);
												switch (vanDoorLever.ResolveLocalAction())
												{
												case VanDoorLever.LeverAction.OpenDoors:
													lookPromptRows.Add((BindingKey(GameBindingAction.Interact), (!(CompetitiveRace.Active != null)) ? "Open the doors - start the job" : (CompetitiveRace.Active.LocalReady ? "Cancel ready" : "Ready up")));
													break;
												case VanDoorLever.LeverAction.CloseDoors:
													lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Close up - next job"));
													break;
												case VanDoorLever.LeverAction.WaitingForCrew:
													lookPromptRows.Add((BindingKey(GameBindingAction.Interact), (hub != null) ? $"Waiting for crew  {hub.PlayersAboard}/{hub.ConnectedPlayers} aboard" : "Waiting for crew"));
													break;
												default:
													lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Open the doors"));
													break;
												}
											}
											else
											{
												VanWardrobeLocker vanWardrobeLocker = VanWardrobeLocker.FindAimedLockerOwner(ownerPlayer);
												Transform mountTarget;
												if ((object)vanWardrobeLocker != null)
												{
													text = "Locker";
													lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Change suit"));
													transform = OutlineRootOf(vanWardrobeLocker.transform);
												}
												else if (CampaignVanHub.IsAimingAtConsoleOwner(ownerPlayer))
												{
													text = "Van computer";
													lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Shop"));
													transform = ((CampaignVanHub.Active != null) ? CampaignVanHub.Active.ConsoleOutlineRoot : null);
												}
												else if (HumanCraneController.TryGetAimedMountablePlayer(ownerPlayer, out mountTarget))
												{
													text = "Crewmate";
													lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Climb on shoulders"));
													transform = mountTarget;
												}
											}
										}
									}
								}
							}
						}
					}
				}
			}
			goto IL_19aa;
			IL_19aa:
			if (ownerHumanCrane != null && ownerHumanCrane.IsMounted)
			{
				if (string.IsNullOrWhiteSpace(text))
				{
					text = "Riding shoulders";
				}
				if (lookPromptRows.Count < 3)
				{
					lookPromptRows.Add((BindingKey(GameBindingAction.Jump), "Jump off"));
				}
			}
			if (haySearchDirector != null && ownerPlayer != null && HaystackBalance.IsConstructableTool(haySearchDirector.GetEquippedTool(ownerPlayer.OwnerClientId)) && !lookPromptRows.Exists(((string Key, string Label) row) => row.Label == "Rotate"))
			{
				lookPromptRows.Insert(0, (BindingKey(GameBindingAction.RightGrab), "Rotate"));
			}
			if (haySearchDirector != null && ownerPlayer != null)
			{
				HayTool equippedTool = haySearchDirector.GetEquippedTool(ownerPlayer.OwnerClientId);
				if (equippedTool == HayTool.Conveyor || equippedTool == HayTool.Ladder || equippedTool == HayTool.FlexiblePipe)
				{
					HayTool equippedTool2 = haySearchDirector.GetEquippedTool(ownerPlayer.OwnerClientId);
					lookPromptRows.Clear();
					lookPromptRows.Add((BindingKey(GameBindingAction.LeftGrab), equippedTool2 switch
					{
						HayTool.FlexiblePipe => haySearchDirector.FlexiblePipePlacementPrompt, 
						HayTool.Ladder => haySearchDirector.LadderPlacementPrompt, 
						_ => haySearchDirector.ConveyorPlacementPrompt, 
					}));
					lookPromptRows.Add((BindingKey(GameBindingAction.RightGrab), "Cancel placement"));
					if (PlacementGrid.Applies(equippedTool2))
					{
						lookPromptRows.Add((ResolvePromptKeyToken("B"), HaystackDirector.PlacementGridLabel));
					}
				}
			}
			if (haySearchDirector != null && transform != null)
			{
				HayInventoryWorldItem componentInParent = transform.GetComponentInParent<HayInventoryWorldItem>();
				string text9 = haySearchDirector.ProductionRateText(componentInParent);
				if (!string.IsNullOrEmpty(text9))
				{
					statement = (string.IsNullOrEmpty(statement) ? text9 : (statement + "\n" + text9));
				}
			}
			if (haySearchDirector != null && haySearchDirector.TryGetBrokenGenerator(ownerPlayer, out var generator))
			{
				text = GameLocalization.Text("Hay generator");
				lookPromptRows.Clear();
				lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Repair"));
				statement = haySearchDirector.AutomationStatus(generator);
				transform = generator.transform;
			}
			if (haySearchDirector != null && haySearchDirector.TryGetHopper(ownerPlayer, out var hopper))
			{
				text = HayToolNames.DisplayName(hopper.Tool);
				lookPromptRows.Clear();
				if (hopper.Tool == HayTool.BlueprintShelf && haySearchDirector.CanStoreEquippedBlueprint(ownerPlayer.OwnerClientId))
				{
					lookPromptRows.Add((BindingKey(GameBindingAction.Interact), "Place blueprint"));
				}
				lookPromptRows.Add((BindingKey(GameBindingAction.Interact), HandheldItemController.RequiresStructurePickupHold(hopper) ? "Hold to pick up" : "Pick up"));
				List<(string Key, string Label)> list = lookPromptRows;
				string item = BindingKey(GameBindingAction.Configure);
				HayTool equippedTool = hopper.Tool;
				list.Add((item, (equippedTool == HayTool.LootLocker || equippedTool == HayTool.BlueprintShelf) ? "Open" : "Configure"));
				transform = hopper.transform;
			}
			if (haySearchDirector != null && haySearchDirector.TryGetEaselPrompt(ownerPlayer, out var easel, out var use, out var canTake))
			{
				text = HayToolNames.DisplayName(HayTool.Easel);
				lookPromptRows.Clear();
				if (!string.IsNullOrEmpty(use))
				{
					lookPromptRows.Add((BindingKey(GameBindingAction.Interact), use));
				}
				if (canTake)
				{
					lookPromptRows.Add((BindingKey(GameBindingAction.Configure), "Take canvas"));
				}
				lookPromptRows.Add((BindingKey(GameBindingAction.Configure), "Hold to pick up"));
				if (string.IsNullOrEmpty(use))
				{
					statement = GameLocalization.Text("Hold a canvas to hang it here");
				}
				transform = easel.transform;
			}
			bool canSellAtFarm = haySearchDirector && haySearchDirector.AtFarmSeller(ownerPlayer, false);
            if (canSellAtFarm || (haySearchDirector && haySearchDirector.FarmTasksActive && ownerItems && ownerItems.HoveredPickupItem &&
                ownerItems.HoveredPickupItem == RecoveryStarterShredder.Seller))
            {
                text = FarmTaskText.Get(11);
                lookPromptRows.Clear();
                if (canSellAtFarm) lookPromptRows.Add((BindingKey(GameBindingAction.Interact), FarmTaskText.Get(12)));
                statement = string.Empty;
                transform = RecoveryStarterShredder.Seller.transform;
            }
            var focusedMachine = transform ? transform.GetComponentInParent<HayInventoryWorldItem>() : null;
            if (focusedMachine && haySearchDirector && haySearchDirector.IsFixedFarmMachine(focusedMachine.DropId))
            {
                text = string.Empty;
                statement = string.Empty;
                lookPromptRows.Clear();
                transform = null;
            }
            view.SetLookPrompt(text, lookPromptRows);
			view.SetInteractionPrompt(statement ?? string.Empty);
			if (!flag)
			{
				flag = HaystackDirector.TryGetLocalVacuumFill(out fraction);
			}
			view.SetVacuumCapacity(fraction, flag);
			view.SetSprintStamina((ownerPlayer != null) ? ownerPlayer.SprintStamina : 1f, ownerPlayer != null && ownerPlayer.UsesSprintStamina && !ownerPlayer.IsCollapsed);
			InteractionOutlineController.PublishPromptFocus((ownerPlayer != null) ? ownerPlayer.ViewCamera : null, transform, color);
		}

		private static Transform OutlineRootOf(Transform interactable)
		{
			if (interactable == null)
			{
				return null;
			}
			VanFixtureOutlineTarget componentInParent = interactable.GetComponentInParent<VanFixtureOutlineTarget>();
			if (!(componentInParent != null))
			{
				return interactable;
			}
			return componentInParent.transform;
		}

		private void ParsePromptSegments(string prompt, List<(string Key, string Label)> rows, ref string statement)
		{
			if (string.IsNullOrWhiteSpace(prompt))
			{
				return;
			}
			string[] array = prompt.Split(new string[1] { "    " }, StringSplitOptions.RemoveEmptyEntries);
			for (int i = 0; i < array.Length; i++)
			{
				string text = array[i].Trim();
				if (text.Length == 0)
				{
					continue;
				}
				int num = text.IndexOf("  ", StringComparison.Ordinal);
				if (num > 0 && rows.Count < 5)
				{
					string text2 = text.Substring(0, num).Trim();
					string text3 = text.Substring(num + 2).Trim();
					if (text2.StartsWith("HOLD ", StringComparison.OrdinalIgnoreCase))
					{
						text2 = text2.Substring(5).Trim();
						text3 = "Hold " + text3;
					}
					else if (text2.StartsWith("TAP ", StringComparison.OrdinalIgnoreCase))
					{
						text2 = text2.Substring(4).Trim();
						text3 = "Tap " + text3;
					}
					rows.Add((ResolvePromptKeyToken(text2), text3));
				}
				else if (string.IsNullOrEmpty(statement))
				{
					statement = text;
				}
			}
		}

		private string ResolvePromptKeyToken(string token)
		{
			string text = CompactKeyToken(token);
			if (string.Equals(text, "E", StringComparison.OrdinalIgnoreCase))
			{
				return CompactKeyToken(BindingKey(GameBindingAction.Interact));
			}
			if (string.Equals(text, "LMB", StringComparison.OrdinalIgnoreCase))
			{
				return CompactKeyToken(BindingKey(GameBindingAction.LeftGrab));
			}
			if (string.Equals(text, "RMB", StringComparison.OrdinalIgnoreCase))
			{
				return CompactKeyToken(BindingKey(GameBindingAction.RightGrab));
			}
			if (string.Equals(text, "LMB/RMB", StringComparison.OrdinalIgnoreCase))
			{
				return CompactKeyToken(BindingKey(GameBindingAction.LeftGrab)) + "/" + CompactKeyToken(BindingKey(GameBindingAction.RightGrab));
			}
			if (string.Equals(text, "G", StringComparison.OrdinalIgnoreCase) && settingsService != null && settingsService.LastInputWasGamepad)
			{
				return ControllerInputIcons.ControlToken("buttonNorth");
			}
			if (string.Equals(text, "X", StringComparison.OrdinalIgnoreCase) && settingsService != null && settingsService.LastInputWasGamepad)
			{
				return ControllerInputIcons.ControlToken("rightStickPress");
			}
			if (string.Equals(text, "B", StringComparison.OrdinalIgnoreCase) && settingsService != null && settingsService.LastInputWasGamepad)
			{
				return ControllerInputIcons.ControlToken("select");
			}
			return text;
		}

		private static string TruncateForCartLine(string name)
		{
			if (string.IsNullOrEmpty(name) || name.Length <= 18)
			{
				return name;
			}
			return name.Substring(0, 16).TrimEnd() + "..";
		}

		private static string FormatKilograms(float mass)
		{
			if (!(mass > 0f))
			{
				return string.Empty;
			}
			if (!(mass < 10f))
			{
				return $"{mass:0} kg";
			}
			return $"{mass:0.#} kg";
		}

		private static string CompactKeyToken(string token)
		{
			switch (token)
			{
			case "LEFT CLICK":
			case "LEFT BUTTON":
				return "LMB";
			case "RIGHT CLICK":
			case "RIGHT BUTTON":
				return "RMB";
			case "W / S":
				return "W/S";
			default:
				return token;
			}
		}

		private string BindingKey(GameBindingAction action)
		{
			bool flag = settingsService != null && settingsService.LastInputWasGamepad;
			SteamInputRuntime instance = SteamInputRuntime.Instance;
			if (flag && instance != null && instance.HasController)
			{
				return instance.GetPromptToken(action);
			}
			if (flag)
			{
				return ControllerInputIcons.NativeToken(action);
			}
			return HumanizeControlPath((!(settingsService != null)) ? (flag ? LocalGamepadBindings.CreateDefaults().Get(action) : LocalGameKeyBindings.CreateDefaults().Get(action)) : (flag ? settingsService.GetGamepadBindingPath(action) : settingsService.GetBindingPath(action)));
		}

		private string GrabKeysToken()
		{
			string text = CompactKeyToken(BindingKey(GameBindingAction.LeftGrab));
			string text2 = CompactKeyToken(BindingKey(GameBindingAction.RightGrab));
			if (!(text == text2))
			{
				return text + "/" + text2;
			}
			return text;
		}

		private void RefreshPause()
		{
			view.SetTitle(string.Empty);
			bool flag = session != null && session.IsHost;
			bool flag2 = steamLobby != null && steamLobby.IsAvailable && session != null && session.IsSteamNetworkingSession;
			if (RoyaleSession.IsServerSession)
			{
				flag2 = false;
			}
			view.SetButton("pause_invite", "INVITE FRIENDS", flag2 && steamLobby.HasLobby, flag2);
			view.SetButton("pause_report_bugs", string.Empty, interactable: false, visible: false);
			view.SetButton("pause_reset", "Respawn", ownerPlayer != null && ownerPlayer.CanRequestUnstuck);
			view.SetButton("pause_settings", "Settings");
			view.SetButton("pause_journal", "Needle journal");
			RefreshDailyQuota();
			RefreshCrewRates(haySearchDirector != null && haySearchDirector.IsSpawned);
			view.SetButton("pause_lobby", string.Empty, interactable: false, visible: false);
			view.SetButton("pause_leave", "LEAVE", flag ? (campaignDirector != null) : (session != null && session.CanStop));
			RefreshStreamerPauseAction();
			RefreshAudienceHudPauseActions();
			view.LayoutPauseActions();
		}

		private void RefreshWardrobe()
		{
			view.SetTitle(string.Empty);
			CrewSuitColor crewSuitColor = ((ownerSuit != null) ? ownerSuit : CrewSuitColor.FindLocalOwner());
			if (crewSuitColor != null && ownerSuit != crewSuitColor)
			{
				SetOwnerSuit(crewSuitColor);
			}
			if (wardrobePart == CrewAppearancePart.Pants)
			{
				wardrobePart = CrewAppearancePart.Top;
			}
			int num = Mathf.Max(0, Array.IndexOf(WardrobeParts, wardrobePart));
			view.SetWardrobePreview(crewSuitColor, wardrobePart);
			CrewAppearancePart? part = ((view.WardrobeCharacterPreview != null) ? view.WardrobeCharacterPreview.HoveredPart : ((CrewAppearancePart?)null));
			HandleWardrobePreviewPartHovered(part);
			Color color = ((crewSuitColor != null) ? ((Color)crewSuitColor.GetPartColor(wardrobePart)) : Color.white);
			RefreshWardrobeSwatches(color, crewSuitColor != null);
			IReadOnlyList<Color32> wardrobePalette = GetWardrobePalette(wardrobePart);
			string[] array = ((wardrobePart == CrewAppearancePart.Helmet) ? CrewSuitColor.SkinToneNames : CrewSuitColor.PaletteColorNames);
			int num2 = FindWardrobePaletteIndex(color, wardrobePalette);
			string text = ((num2 >= 0 && num2 < array.Length) ? array[num2].ToUpperInvariant() : "CUSTOM");
			view.SetNamedText("wardrobe_part_label", "PART   " + WardrobePartNames[num]);
			view.SetNamedText("wardrobe_color_value", "COLOR   #" + ColorUtility.ToHtmlStringRGB(color) + "   " + text);
			view.SetWardrobeColorPreview(color);
			bool flag = wardrobePart != CrewAppearancePart.Helmet;
			view.SetWardrobeCustomColorAvailable(flag);
			wardrobePickerSyncing = true;
			if (flag)
			{
				view.WardrobeColorPicker?.SetColorWithoutNotify(color);
			}
			wardrobePickerSyncing = false;
			CrewFaceExpression value = ((crewSuitColor != null) ? crewSuitColor.CurrentFaceExpression : CrewFaceExpression.Neutral);
			int num3 = Array.IndexOf(WardrobeExpressions, value);
			for (int i = 0; i < WardrobeExpressions.Length; i++)
			{
				view.SetWardrobeExpressionActive(i, i == num3);
				view.SetButton($"wardrobe_face_{i}", WardrobeExpressionNames[i], crewSuitColor != null);
			}
			string text2 = ((num3 >= 0) ? WardrobeExpressionNames[num3] : "NEUTRAL");
			view.SetNamedText("wardrobe_expression_value", "EXPRESSION   " + text2);
			view.SetButton("wardrobe_close", "ESC  CLOSE");
		}

		private void RefreshWardrobeSwatches(Color current, bool interactable)
		{
			IReadOnlyList<Color32> wardrobePalette = GetWardrobePalette(wardrobePart);
			int num = FindWardrobePaletteIndex(current, wardrobePalette);
			for (int i = 0; i < 12; i++)
			{
				bool flag = i < wardrobePalette.Count;
				Color color = (flag ? ((Color)wardrobePalette[i]) : Color.clear);
				view.SetWardrobeSwatch(i, color, i == num, interactable & flag);
			}
		}

		private static IReadOnlyList<Color32> GetWardrobePalette(CrewAppearancePart part)
		{
			if (part != CrewAppearancePart.Helmet)
			{
				return CrewSuitColor.Palette;
			}
			return CrewSuitColor.SkinTonePalette;
		}

		private static int FindWardrobePaletteIndex(Color color, IReadOnlyList<Color32> palette)
		{
			Color32 color2 = color;
			for (int i = 0; i < palette.Count; i++)
			{
				Color32 color3 = palette[i];
				if (Mathf.Abs(color2.r - color3.r) <= 1 && Mathf.Abs(color2.g - color3.g) <= 1 && Mathf.Abs(color2.b - color3.b) <= 1)
				{
					return i;
				}
			}
			return -1;
		}

		private void RefreshResults()
		{
			bool flag = session != null && session.IsHost;
			if (outdoorWorld != null && outdoorWorld.IsCampaignComplete)
			{
				view.SetResult("ALL TOWERS RESTORED", FormatTime(outdoorWorld.LastCompletionSeconds));
				view.SetButton("result_primary", flag ? "RESTART" : "WAITING FOR HOST", flag);
			}
			else if (indoorStage != null && indoorStage.IsCampaignComplete)
			{
				view.SetResult("STAIRCASE COMPLETE", FormatTime(indoorStage.LastCompletionSeconds));
				view.SetButton("result_primary", flag ? "RESTART" : "WAITING FOR HOST", flag);
			}
			else if (levelRuntime != null && levelRuntime.HasLocalResult)
			{
				CampaignLevelResult latestLocalResult = levelRuntime.LatestLocalResult;
				string text = (latestLocalResult.NewBest ? "NEW PERSONAL BEST" : ("BEST  " + FormatTime(latestLocalResult.BestCompletionSeconds)));
				view.SetResult("REPAIR COMPLETE", FormatTime(latestLocalResult.CompletionSeconds) + "\n" + text);
				view.SetButton("result_primary", levelRuntime.CanHostContinue ? "NEXT JOB" : "REPLAY JOB", flag);
			}
			view.SetButton("result_lobby", "LOBBY", flag);
		}

		private void RefreshSettings()
		{
			if (settingsDraft == null)
			{
				settingsDraft = settingsService?.CreateSettingsDraft() ?? new LocalGameSettings();
			}
			if (!gameSettingsMode && !streamerSettingsMode && view.SettingsTabDropdown != null && view.SettingsTabDropdown.value != (int)settingsTab)
			{
				view.SettingsTabDropdown.SetValueWithoutNotify((int)settingsTab);
			}
			view.SetTitle(gameSettingsMode ? "Game settings" : (streamerSettingsMode ? "Streamer settings" : "SETTINGS"));
			view.SetSettingsHeading(gameSettingsMode ? "Game settings" : (streamerSettingsMode ? "Streamer settings" : "Settings"));
			view.SetNamedText("settings_status", (Time.unscaledTime < settingsSavedCheckUntil) ? "✓  Saved and applied." : settingsStatus);
			RefreshSettingsButtons();
		}

		private bool moreSettingsOpen, controlSettingsOpen;
		private void BindSettingsControls()
		{
			view.Bind("hay_mode",()=>MutateDraft(draft=>draft.manualHayClearing=!draft.manualHayClearing));
            view.Bind("wheel_rule",()=>MutateDraft(draft=>draft.wheelUsesLikes=!draft.wheelUsesLikes));
            BindSlider("wheel_likes",1,100,true,(draft,value)=>draft.wheelLikeGoal=100*Mathf.RoundToInt(value));
            BindSlider("wheel_people",1,100,true,(draft,value)=>draft.wheelGifterGoal=Mathf.RoundToInt(value));
			view.Bind("general_engagement_progress", () =>
			{
				ToggleEngagementProgress();
				RefreshSettings();
			});
			view.Bind("general_gift_guide", () =>
			{
				ToggleGiftGuide();
				RefreshSettings();
			});
			view.Bind("compact_more", () =>
			{
				moreSettingsOpen = !moreSettingsOpen;
				RefreshSettings();
				view.RevealMoreSettings(moreSettingsOpen);
			});
			view.Bind("compact_controls", () => { controlSettingsOpen = !controlSettingsOpen; RefreshSettings(); });
			view.Bind("game_day_night", () =>
			{
				gameSettingsDayNight = !gameSettingsDayNight;
				RefreshSettings();
			});
			BindEndlessRegrowSetting();
			view.Bind("general_screen_shake", () =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					draft.screenShake = !draft.screenShake;
				});
			});
			view.Bind("general_player_outlines", () =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					draft.playerOutlines = !draft.playerOutlines;
				});
			});
			view.Bind("general_hay_outlines", () =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					draft.hayOutlines = !draft.hayOutlines;
				});
			});
			view.Bind("general_gameplay_tips", () =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					draft.gameplayTips = !draft.gameplayTips;
				});
			});
			view.Bind("general_auto_sprint", () =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					draft.autoSprint = !draft.autoSprint;
				});
			});
			view.Bind("general_debug_stats", () =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					draft.debugStats = !draft.debugStats;
				});
			});
			view.Bind("general_airstrike_siren", () =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					draft.airstrikeSiren = !draft.airstrikeSiren;
				});
			});
			view.Bind("general_hide_nametags", () =>
			{
				if (settingsDraft == null)
				{
					settingsDraft = settingsService?.CreateSettingsDraft() ?? new LocalGameSettings();
				}
				bool flag = !settingsDraft.hideNametags;
				if (settingsService != null && !settingsService.TrySetHideNametags(flag, out var error))
				{
					settingsStatus = error;
				}
				else
				{
					settingsDraft.hideNametags = flag;
				}
				RefreshSettings();
			});
			ConfigureLanguageDropdown();
			view.Bind("general_performance_diagnostics", () =>
			{
				LiveHitchAnalytics.SetConsent(!LiveHitchAnalytics.IsAllowed);
				RefreshSettings();
			});
			BindCarousel("gfx_quality", (int direction) =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					GraphicsQualityPresets.Apply(draft, draft.qualityPreset + direction);
				});
			});
			view.Bind("gfx_shadows", () =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					draft.shadowsEnabled = !draft.shadowsEnabled;
				});
			});
			BindCarousel("gfx_shadow_resolution", (int direction) =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					draft.shadowResolution = Mathf.Clamp(draft.shadowResolution + direction, 0, 3);
				});
			});
			BindCarousel("gfx_texture", (int direction) =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					draft.textureQuality = Mathf.Clamp(draft.textureQuality - direction, 0, 3);
				});
			});
			BindCarousel("gfx_antialiasing", (int direction) =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					int[] array = new int[4] { 0, 2, 4, 8 };
					int num = Mathf.Max(0, Array.IndexOf(array, draft.antiAliasing));
					draft.antiAliasing = array[Mathf.Clamp(num + direction, 0, array.Length - 1)];
				});
			});
			view.Bind("gfx_bloom", () =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					draft.bloom = !draft.bloom;
				});
			});
			view.Bind("gfx_motion_blur", () =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					draft.motionBlur = !draft.motionBlur;
				});
			});
			view.Bind("gfx_reduced_motion", () =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					draft.reducedMotion = !draft.reducedMotion;
					draft.reducedParticles = draft.reducedMotion;
				});
			});
			view.Bind("gfx_reduced_particles", () =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					draft.reducedParticles = !draft.reducedParticles;
				});
			});
			BindCarousel("video_resolution", (int direction) =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					CycleResolution(draft, direction);
				});
			});
			BindCarousel("video_window", (int direction) =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					int[] array = new int[3] { 0, 1, 3 };
					int num = Mathf.Max(0, Array.IndexOf(array, draft.windowMode));
					draft.windowMode = array[(num + direction + array.Length) % array.Length];
					draft.fullscreen = draft.windowMode != 3;
				});
			});
			BindCarousel("video_vsync", (int direction) =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					draft.vSyncCount = Mathf.Clamp(draft.vSyncCount + direction, 0, 1);
				});
			});
			BindCarousel("video_frame_cap", (int direction) =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					CycleFrameCap(draft, direction);
				});
			});
			view.Bind("video_invert", () =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					draft.invertLookY = !draft.invertLookY;
				});
			});
			view.Bind("controller_invert", () =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					draft.invertGamepadLookY = !draft.invertGamepadLookY;
				});
			});
			view.Bind("controller_rumble", () =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					draft.controllerRumble = !draft.controllerRumble;
				});
			});
			view.Bind("sound_voice_enabled", () =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					draft.voiceEnabled = !draft.voiceEnabled;
				});
			});
			view.Bind("sound_ptt", () =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					draft.pushToTalk = !draft.pushToTalk;
				});
			});
			view.Bind("sound_mic_muted", () =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					draft.microphoneMuted = !draft.microphoneMuted;
				});
			});
			BindCarousel("sound_microphone", (int direction) =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					CycleMicrophone(draft, direction);
				});
			});
			if (view.TryGetSettingsRow("general_hud_scale", out var row) && row.slider != null)
			{
				float minimum = 60.000004f;
				float maximum = 150f;
				row.slider.minValue = minimum;
				row.slider.maxValue = maximum;
				row.slider.wholeNumbers = true;
				row.slider.onValueChanged.AddListener((float percent) =>
				{
					MutateDraft((LocalGameSettings draft) =>
					{
						draft.hudScale = Snap(percent / 100f, 0.05f);
					});
				});
				row.input?.onEndEdit.AddListener((string text) =>
				{
					if (float.TryParse((text ?? string.Empty).Trim().TrimEnd('%').Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
					{
						MutateDraft((LocalGameSettings draft) =>
						{
							draft.hudScale = Snap(Mathf.Clamp(parsed, minimum, maximum) / 100f, 0.05f);
						});
					}
					else
					{
						RefreshSettings();
					}
				});
			}
			BindSlider("gfx_render_scale", 0.5f, 1f, wholeNumbers: false, (LocalGameSettings draft, float value) =>
			{
				draft.renderScale = Snap(value, 0.05f);
			});
			BindSlider("video_brightness", 0.5f, 1.5f, wholeNumbers: false, (LocalGameSettings draft, float value) =>
			{
				draft.brightness = Snap(value, 0.05f);
			});
			BindSlider("video_fov", 55f, 110f, wholeNumbers: true, (LocalGameSettings draft, float value) =>
			{
				draft.fieldOfView = value;
			});
			BindSlider("video_sensitivity", 0.025f, 0.3f, wholeNumbers: false, (LocalGameSettings draft, float value) =>
			{
				draft.mouseSensitivity = Snap(value, 0.005f);
			});
			BindSlider("controller_sensitivity", 0.1f, 4f, wholeNumbers: false, (LocalGameSettings draft, float value) =>
			{
				draft.gamepadLookSensitivity = Snap(value, 0.05f);
			});
			BindSlider("controller_deadzone", 0f, 0.5f, wholeNumbers: false, (LocalGameSettings draft, float value) =>
			{
				draft.gamepadDeadzone = Snap(value, 0.01f);
			});
			BindSlider("controller_rumble_strength", 0f, 1f, wholeNumbers: false, (LocalGameSettings draft, float value) =>
			{
				draft.controllerRumbleStrength = Snap(value, 0.05f);
			});
			BindPercentSlider("sound_master", (LocalGameSettings draft, float value) =>
			{
				draft.masterVolume = Snap(value, 0.01f);
				settingsService?.PreviewAudioSettings(draft);
			});
			BindPercentSlider("sound_music", (LocalGameSettings draft, float value) =>
			{
				draft.musicVolume = Snap(value, 0.01f);
				settingsService?.PreviewAudioSettings(draft);
			});
			BindPercentSlider("sound_sfx", (LocalGameSettings draft, float value) =>
			{
				draft.sfxVolume = Snap(value, 0.01f);
				settingsService?.PreviewAudioSettings(draft);
			});
			BindPercentSlider("sound_voice", (LocalGameSettings draft, float value) =>
			{
				draft.voiceVolume = Snap(value, 0.01f);
				draft.outputVolume = draft.voiceVolume;
			});
			BindSlider("sound_input_gain", 0f, 2f, wholeNumbers: false, (LocalGameSettings draft, float value) =>
			{
				draft.inputGain = Snap(value, 0.05f);
			});
			foreach (GameBindingAction value in Enum.GetValues(typeof(GameBindingAction)))
			{
				GameBindingAction captured = value;
				view.Bind($"binding_{value}", () =>
				{
					BeginInteractiveRebind(captured);
				});
				view.Bind($"controller_binding_{value}", () =>
				{
					SteamInputRuntime instance = SteamInputRuntime.Instance;
					if (instance != null && instance.HasController)
					{
						CancelInteractiveRebind();
						settingsStatus = (instance.OpenBindingPanel() ? "Steam controller layout opened." : "Steam could not open the controller layout.");
						RefreshSettings();
					}
					else
					{
						BeginInteractiveRebind(captured, gamepad: true);
					}
				});
			}
			view.Bind("steam_input_config", () =>
			{
				SteamInputRuntime instance = SteamInputRuntime.Instance;
				settingsStatus = ((instance != null && instance.OpenBindingPanel()) ? "Steam controller layout opened." : "Connect a Steam Input controller to edit its layout.");
				RefreshSettings();
			});
			view.Bind("binding_reset", () =>
			{
				CancelInteractiveRebind();
				if (settingsDraft == null)
				{
					settingsDraft = settingsService?.CreateSettingsDraft() ?? new LocalGameSettings();
				}
				settingsDraft.keyBindings = LocalGameKeyBindings.CreateDefaults();
				settingsDraft.gamepadBindings = LocalGamepadBindings.CreateDefaults();
				settingsDraft.streamerKeys = LocalStreamerKeyBindings.CreateDefaults();
				settingsStatus = "Keyboard and controller defaults restored.";
				RefreshSettings();
			});
			BindStreamerModeSettings();
		}

		private void RefreshSettingsButtons()
		{
			if (settingsDraft == null)
			{
				return;
			}
			bool visible = !gameSettingsMode && !streamerSettingsMode;
			bool more = visible && moreSettingsOpen;
			bool controls = more && controlSettingsOpen;
			bool controller = Gamepad.current != null || (SteamInputRuntime.Instance?.HasController ?? false);
			if (!controller) controlsTab = ControlsTab.Keyboard;
			bool chinese = GameLocalization.CurrentCode.StartsWith("zh");
			view.SetSettingsRow("hay_mode",GameLocalization.Text("Hay clearing mode"),GameLocalization.Text(settingsDraft.manualHayClearing ? "Manual clearing" : "Automatic clearing"),true,visible);
            view.SetSettingsRow("wheel_rule",chinese ? "转盘抽奖触发条件" : "Prize wheel trigger",settingsDraft.wheelUsesLikes ? (chinese ? "点赞数" : "Likes") : (chinese ? "送礼人数" : "Gift senders"),true,visible);
            int people=settingsDraft.wheelGifterGoal>0 ? settingsDraft.wheelGifterGoal : LocalGameSettings.DefaultWheelGifterGoal;
            view.SetSettingsRow("wheel_people",chinese ? "所需送礼人数" : "Gift senders needed",people.ToString(),true,visible && !settingsDraft.wheelUsesLikes);
            view.SetSettingsSlider("wheel_people",people,people.ToString());
            view.SetSettingsRow("wheel_likes",chinese ? "所需点赞数" : "Likes needed",settingsDraft.WheelLikes.ToString(),true,visible && settingsDraft.wheelUsesLikes);
            view.SetSettingsSlider("wheel_likes",settingsDraft.WheelLikes/100f,settingsDraft.WheelLikes.ToString());
            view.SetSettingsRow("compact_more", string.Empty, more ? (chinese ? "收起更多设置" : "Hide more settings") : (chinese ? "更多设置" : "More settings"), true, visible);
			view.SetSettingsRow("compact_controls", chinese ? "操作设置" : "Controls", controls ? "−" : "+", true, more);
			view.SetButton("settings_general", "General", interactable: true, false);
			view.SetSettingsRow("general_engagement_progress", EngagementProgressLabel, ColoredOnOff(RecoveryAudienceEvents.EngagementProgressVisible), true, visible || gameSettingsMode);
			view.SetSettingsRow("general_gift_guide", GiftGuideLabel, ColoredOnOff(RecoveryAudienceEvents.GiftGuideVisible), true, visible || gameSettingsMode);
			view.SetSettingsRow("game_day_night", "Day/night cycle", OnOff(gameSettingsDayNight), interactable: true, gameSettingsMode);
			RefreshEndlessRegrowRow();
			view.SetTabActive("settings_general", settingsTab == SettingsTab.General);
			view.SetSettingsRow("general_screen_shake", "Screen shake", OnOff(settingsDraft.screenShake), interactable: true, false);
			view.SetSettingsRow("general_player_outlines", "Player outlines", OnOff(settingsDraft.playerOutlines), interactable: true, false);
			view.SetSettingsRow("general_hay_outlines", "Hay outline", OnOff(settingsDraft.hayOutlines), interactable: true, false);
			view.SetSettingsRow("general_gameplay_tips", "Gameplay tips", OnOff(settingsDraft.gameplayTips), interactable: true, false);
			view.SetSettingsRow("general_hud_scale", "HUD scale", $"{Mathf.RoundToInt(settingsDraft.hudScale * 100f)}%", interactable: true, more);
			view.SetSettingsRow("general_auto_sprint", "Auto sprint", OnOff(settingsDraft.autoSprint), interactable: true, controls);
			view.SetSettingsRow("general_debug_stats", "Debug stats", OnOff(settingsDraft.debugStats), interactable: true, false);
			view.SetSettingsRow("general_airstrike_siren", "Airstrike siren", OnOff(settingsDraft.airstrikeSiren), interactable: true, false);
			view.SetSettingsRow("general_hide_nametags", "Hide nametags", OnOff(settingsDraft.hideNametags), interactable: true, more);
			view.SetSettingsRow("general_performance_diagnostics", "Share performance diagnostics", OnOff(LiveHitchAnalytics.IsAllowed), interactable: true, more);
			view.SetSettingsRow("general_language", "Language", GameLocalization.NativeNames[Mathf.Max(0, Array.IndexOf(GameLocalization.Codes, settingsDraft.languageCode))], interactable: true, visible);
			view.SetButton("settings_graphics", "GRAPHICS", interactable: true, false);
			view.SetTabActive("settings_graphics", settingsTab == SettingsTab.Graphics);
			view.SetButton("settings_video", "VIDEO", interactable: true, false);
			view.SetTabActive("settings_video", settingsTab == SettingsTab.Video);
			view.SetButton("settings_sound", "SOUND", interactable: true, false);
			view.SetTabActive("settings_sound", settingsTab == SettingsTab.Sound);
			view.SetButton("settings_keybinds", "CONTROLS", interactable: true, false);
			view.SetTabActive("settings_keybinds", settingsTab == SettingsTab.Keybinds);
			bool flag = controls;
			view.SetControlsSubtabsVisible(flag && controller);
			view.SetButton("settings_controls_keyboard", "KEYBOARD", interactable: true, flag);
			view.SetTabActive("settings_controls_keyboard", flag && controlsTab == ControlsTab.Keyboard);
			view.SetButton("settings_controls_controller", "CONTROLLER", interactable: true, flag && controller);
			view.SetTabActive("settings_controls_controller", flag && controlsTab == ControlsTab.Controller);
			foreach (GameBindingAction value3 in Enum.GetValues(typeof(GameBindingAction)))
			{
				bool flag2 = flag && controlsTab == ControlsTab.Keyboard && GameBindingAvailability.IsCurrent(value3);
				bool flag3 = flag && controlsTab == ControlsTab.Controller && GameBindingAvailability.IsCurrent(value3);
				SteamInputRuntime instance = SteamInputRuntime.Instance;
				bool flag4 = instance != null && instance.HasController;
				string text = ((rebindingAction == value3 && !rebindingGamepad) ? "PRESS A KEY..." : HumanizeControlPath(settingsDraft.keyBindings.Get(value3)));
				string value = (flag4 ? ("STEAM  " + instance.GetActionOriginName(value3)) : ((rebindingAction == value3 && rebindingGamepad) ? "PRESS A BUTTON..." : HumanizeControlPath(settingsDraft.gamepadBindings.Get(value3))));
				view.SetSettingsRow($"binding_{value3}", BindingLabel(value3), text, flag2, flag2);
				view.SetSettingsRow($"controller_binding_{value3}", BindingLabel(value3), value, flag3, flag3);
				view.SetSettingsBindingIcon($"binding_{value3}", (rebindingAction == value3 && !rebindingGamepad) ? null : text);
				view.SetSettingsBindingIcon($"controller_binding_{value3}", (rebindingAction == value3 && rebindingGamepad) ? null : (flag4 ? instance.GetPromptToken(value3) : ControllerInputIcons.ControlToken(settingsDraft.gamepadBindings.Get(value3))));
			}
			RefreshStreamerModeSettingsRows(flag && controlsTab == ControlsTab.Keyboard);
			view.SetSettingsRow("controller_sensitivity", "CONTROLLER LOOK SENSITIVITY", $"{settingsDraft.gamepadLookSensitivity:0.00}", interactable: true, flag && controlsTab == ControlsTab.Controller);
			view.SetSettingsRow("controller_deadzone", "CONTROLLER DEADZONE", $"{settingsDraft.gamepadDeadzone:0.00}", interactable: true, flag && controlsTab == ControlsTab.Controller);
			view.SetSettingsRow("controller_invert", "INVERT CONTROLLER LOOK", OnOff(settingsDraft.invertGamepadLookY), interactable: true, flag && controlsTab == ControlsTab.Controller);
			view.SetSettingsRow("controller_rumble", "CONTROLLER RUMBLE", OnOff(settingsDraft.controllerRumble), interactable: true, flag && controlsTab == ControlsTab.Controller);
			view.SetSettingsRow("controller_rumble_strength", "RUMBLE STRENGTH", $"{settingsDraft.controllerRumbleStrength:0.00}", settingsDraft.controllerRumble, false);
			SteamInputRuntime instance2 = SteamInputRuntime.Instance;
			bool flag5 = instance2 != null && instance2.HasController;
			view.SetSettingsRow("steam_input_config", string.Empty, "OPEN STEAM CONTROLLER LAYOUT", flag5, (flag && controlsTab == ControlsTab.Controller) & flag5);
			view.SetSettingsRow("binding_reset", string.Empty, "RESET ALL CONTROLS", interactable: true, flag);
			string value2 = GraphicsQualityPresets.Names[Mathf.Clamp(settingsDraft.qualityPreset, 0, 2)];
			view.SetSettingsRow("gfx_quality", "QUALITY PRESET", value2, interactable: true, visible);
			view.SetSettingsRow("gfx_render_scale", "RENDER SCALE", $"{settingsDraft.renderScale:0.00}", interactable: true, false);
			view.SetSettingsRow("gfx_shadows", "SHADOWS", OnOff(settingsDraft.shadowsEnabled), interactable: true, false);
			view.SetSettingsRow("gfx_shadow_resolution", "SHADOW RESOLUTION", (new string[4] { "LOW", "MEDIUM", "HIGH", "VERY HIGH" })[Mathf.Clamp(settingsDraft.shadowResolution, 0, 3)], interactable: true, false);
			view.SetSettingsRow("gfx_texture", "TEXTURE QUALITY", (new string[4] { "FULL", "HALF", "QUARTER", "EIGHTH" })[Mathf.Clamp(settingsDraft.textureQuality, 0, 3)], interactable: true, false);
			view.SetSettingsRow("gfx_antialiasing", "ANTI-ALIASING", (settingsDraft.antiAliasing == 0) ? "OFF" : (settingsDraft.antiAliasing + "X"), interactable: true, false);
			view.SetSettingsRow("gfx_post", "POST-PROCESSING", "ON", interactable: false, visible: false);
			view.SetSettingsRow("gfx_bloom", "BLOOM", OnOff(settingsDraft.bloom), settingsDraft.postProcessing, false);
			view.SetSettingsRow("gfx_motion_blur", "MOTION BLUR", OnOff(settingsDraft.motionBlur), settingsDraft.postProcessing, false);
			view.SetSettingsRow("gfx_reduced_motion", "REDUCED MOTION", OnOff(settingsDraft.reducedMotion), interactable: true, false);
			view.SetSettingsRow("gfx_reduced_particles", "REDUCED PARTICLES", OnOff(settingsDraft.reducedParticles), interactable: true, false);
			view.SetSettingsRow("video_resolution", "RESOLUTION", $"{settingsDraft.resolutionWidth} x {settingsDraft.resolutionHeight}", interactable: true, more);
			view.SetSettingsRow("video_window", "WINDOW MODE", WindowModeLabel(settingsDraft.windowMode), interactable: true, visible);
			view.SetSettingsRow("video_vsync", "V-SYNC", OnOff(settingsDraft.vSyncCount > 0), interactable: true, false);
			view.SetSettingsRow("video_frame_cap", "FRAME CAP", (settingsDraft.targetFrameRate < 0) ? "UNLIMITED" : settingsDraft.targetFrameRate.ToString(CultureInfo.InvariantCulture), interactable: true, more);
			view.SetSettingsRow("video_brightness", "BRIGHTNESS", $"{settingsDraft.brightness:0.00}", interactable: true, false);
			view.SetSettingsRow("video_fov", "FIELD OF VIEW", $"{settingsDraft.fieldOfView:0}", interactable: true, false);
			view.SetSettingsRow("video_sensitivity", "MOUSE SENSITIVITY", $"{settingsDraft.mouseSensitivity:0.000}", interactable: true, flag && controlsTab == ControlsTab.Keyboard);
			view.SetSettingsRow("video_invert", "INVERT MOUSE LOOK", OnOff(settingsDraft.invertLookY), interactable: true, flag && controlsTab == ControlsTab.Keyboard);
			view.SetSettingsRow("sound_master", "MASTER", FormatVolumePercent(settingsDraft.masterVolume), interactable: true, visible);
			view.SetSettingsRow("sound_music", "MUSIC", FormatVolumePercent(settingsDraft.musicVolume), interactable: true, visible);
			view.SetSettingsRow("sound_sfx", "SOUND EFFECTS", FormatVolumePercent(settingsDraft.sfxVolume), interactable: true, more);
			view.SetSettingsRow("sound_voice", "VOICE CHAT", FormatVolumePercent(settingsDraft.voiceVolume), interactable: true, false);
			view.SetSettingsRow("sound_voice_enabled", "VOICE CHAT ENABLED", OnOff(settingsDraft.voiceEnabled), interactable: true, false);
			view.SetSettingsRow("sound_ptt", "PUSH TO TALK", OnOff(settingsDraft.pushToTalk), settingsDraft.voiceEnabled, false);
			view.SetSettingsRow("sound_mic_muted", "MICROPHONE MUTED", OnOff(settingsDraft.microphoneMuted), settingsDraft.voiceEnabled, false);
			view.SetSettingsRow("sound_input_gain", "MICROPHONE GAIN", $"{settingsDraft.inputGain:0.00}", settingsDraft.voiceEnabled, false);
			view.SetSettingsRow("sound_microphone", "MICROPHONE", MicrophoneLabel(settingsDraft.microphoneDevice), settingsDraft.voiceEnabled, false);
			view.SetSettingsSlider("general_hud_scale", settingsDraft.hudScale * 100f, $"{Mathf.RoundToInt(settingsDraft.hudScale * 100f)}%");
			view.SetSettingsSlider("gfx_render_scale", settingsDraft.renderScale, $"{settingsDraft.renderScale:0.00}");
			view.SetSettingsSlider("video_brightness", settingsDraft.brightness, $"{settingsDraft.brightness:0.00}");
			view.SetSettingsSlider("video_fov", settingsDraft.fieldOfView, $"{settingsDraft.fieldOfView:0}");
			view.SetSettingsSlider("video_sensitivity", settingsDraft.mouseSensitivity, $"{settingsDraft.mouseSensitivity:0.000}");
			view.SetSettingsSlider("controller_sensitivity", settingsDraft.gamepadLookSensitivity, $"{settingsDraft.gamepadLookSensitivity:0.00}");
			view.SetSettingsSlider("controller_deadzone", settingsDraft.gamepadDeadzone, $"{settingsDraft.gamepadDeadzone:0.00}");
			view.SetSettingsSlider("controller_rumble_strength", settingsDraft.controllerRumbleStrength, $"{settingsDraft.controllerRumbleStrength:0.00}");
			view.SetSettingsSlider("sound_master", settingsDraft.masterVolume * 100f, FormatVolumePercent(settingsDraft.masterVolume));
			view.SetSettingsSlider("sound_music", settingsDraft.musicVolume * 100f, FormatVolumePercent(settingsDraft.musicVolume));
			view.SetSettingsSlider("sound_sfx", settingsDraft.sfxVolume * 100f, FormatVolumePercent(settingsDraft.sfxVolume));
			view.SetSettingsSlider("sound_voice", settingsDraft.voiceVolume * 100f, FormatVolumePercent(settingsDraft.voiceVolume));
			view.SetSettingsSlider("sound_input_gain", settingsDraft.inputGain, $"{settingsDraft.inputGain:0.00}");
			RefreshStreamerSettingsRows();
			RefreshCarouselArrowStates();
		}

		private void RefreshCarouselArrowStates()
		{
			for (int i = 0; i < CarouselSettingIds.Length; i++)
			{
				string id = CarouselSettingIds[i];
				if (view.TryGetSettingsRow(id, out var row) && TryGetCarouselState(id, out var position, out var count))
				{
					bool wraps = id == "video_window";
					if (row.previous != null)
					{
						row.previous.interactable = wraps || position > 0;
					}
					if (row.next != null)
					{
						row.next.interactable = wraps || position < count - 1;
					}
				}
			}
		}

		private bool TryGetCarouselState(string id, out int position, out int count)
		{
			position = 0;
			count = 0;
			if (settingsDraft == null)
			{
				return false;
			}
			switch (id)
			{
			case "gfx_quality":
				count = 3;
				position = Mathf.Clamp(settingsDraft.qualityPreset, 0, count - 1);
				return true;
			case "gfx_shadow_resolution":
				count = 4;
				position = Mathf.Clamp(settingsDraft.shadowResolution, 0, 3);
				return true;
			case "gfx_texture":
				count = 4;
				position = 3 - Mathf.Clamp(settingsDraft.textureQuality, 0, 3);
				return true;
			case "gfx_antialiasing":
				count = 4;
				position = Mathf.Max(0, Array.IndexOf(new int[4] { 0, 2, 4, 8 }, settingsDraft.antiAliasing));
				return true;
			case "video_resolution":
			{
				List<Vector2Int> availableResolutionSizes = GetAvailableResolutionSizes();
				if (availableResolutionSizes.Count == 0)
				{
					return false;
				}
				count = availableResolutionSizes.Count;
				for (int i = 0; i < availableResolutionSizes.Count; i++)
				{
					if (availableResolutionSizes[i].x == settingsDraft.resolutionWidth && availableResolutionSizes[i].y == settingsDraft.resolutionHeight)
					{
						position = i;
					}
				}
				return true;
			}
			case "video_window":
				count = 3;
				position = Mathf.Max(0, Array.IndexOf(new int[3] { 0, 1, 3 }, settingsDraft.windowMode));
				return true;
			case "video_vsync":
				count = 2;
				position = ((settingsDraft.vSyncCount > 0) ? 1 : 0);
				return true;
			case "video_frame_cap":
				count = 9;
				position = Mathf.Max(0, Array.IndexOf(new int[9] { -1, 30, 60, 90, 120, 144, 165, 240, 360 }, settingsDraft.targetFrameRate));
				return true;
			case "sound_microphone":
			{
				string[] array = Array.Empty<string>();
				count = array.Length + 1;
				int num = Array.IndexOf(array, settingsDraft.microphoneDevice);
				position = ((num >= 0) ? (num + 1) : 0);
				return true;
			}
			default:
				return false;
			}
		}

		private void MutateDraft(Action<LocalGameSettings> mutation)
		{
			if (settingsDraft == null)
			{
				settingsDraft = settingsService?.CreateSettingsDraft() ?? new LocalGameSettings();
			}
			mutation?.Invoke(settingsDraft);
			RefreshSettings();
		}

		private void BindCarousel(string id, Action<int> step)
		{
			view.Bind(id, () =>
			{
				step(1);
				view.PlaySettingsDirection(id, 1);
			});
			view.Bind(id + "_prev", () =>
			{
				step(-1);
				view.PlaySettingsDirection(id, -1);
			});
			view.Bind(id + "_next", () =>
			{
				step(1);
				view.PlaySettingsDirection(id, 1);
			});
		}

		private void ConfigureLanguageDropdown()
		{
			if (settingsDraft == null)
			{
				settingsDraft = settingsService?.CreateSettingsDraft() ?? new LocalGameSettings();
			}
			string[] codes = OrderedShippedLanguageCodes();
			view.SetLanguageOptions(codes, settingsDraft.languageCode, (string code) =>
			{
				if (settingsDraft == null)
				{
					settingsDraft = settingsService?.CreateSettingsDraft() ?? new LocalGameSettings();
				}
				if (settingsService != null && !settingsService.TrySetLanguage(code, out var error))
				{
					settingsStatus = error;
				}
				else
				{
					settingsDraft.languageCode = code;
					settingsDraft.languageChosen = true;
					GameLocalization.SetLanguage(code);
				}
				RefreshAll(force: true);
			});
		}

		private static string[] OrderedShippedLanguageCodes()
		{
			List<string> list = new List<string>();
			string[] menuOrder = GameLocalization.MenuOrder;
			foreach (string text in menuOrder)
			{
				if (Array.IndexOf(GameLocalization.Codes, text) >= 0)
				{
					list.Add(text);
				}
			}
			return list.ToArray();
		}

		private void BindSlider(string id, float minimum, float maximum, bool wholeNumbers, Action<LocalGameSettings, float> apply)
		{
			if (view == null || !view.TryGetSettingsRow(id, out var row) || row.slider == null)
			{
				return;
			}
			row.slider.minValue = minimum;
			row.slider.maxValue = maximum;
			row.slider.wholeNumbers = wholeNumbers;
			row.slider.onValueChanged.AddListener((float value) =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					apply(draft, value);
				});
			});
			if (!(row.input != null))
			{
				return;
			}
			row.input.onEndEdit.AddListener((string text) =>
			{
				if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
				{
					MutateDraft((LocalGameSettings draft) =>
					{
						apply(draft, Mathf.Clamp(parsed, minimum, maximum));
					});
				}
				else
				{
					RefreshSettings();
				}
			});
		}

		private void BindPercentSlider(string id, Action<LocalGameSettings, float> apply)
		{
			if (view == null || !view.TryGetSettingsRow(id, out var row) || row.slider == null)
			{
				return;
			}
			row.slider.minValue = 0f;
			row.slider.maxValue = 100f;
			row.slider.wholeNumbers = true;
			row.slider.onValueChanged.AddListener((float percent) =>
			{
				MutateDraft((LocalGameSettings draft) =>
				{
					apply(draft, Mathf.Clamp01(percent / 100f));
				});
			});
			if (!(row.input != null))
			{
				return;
			}
			row.input.onEndEdit.AddListener((string text) =>
			{
				if (float.TryParse((text ?? string.Empty).Trim().TrimEnd('%').Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
				{
					MutateDraft((LocalGameSettings draft) =>
					{
						apply(draft, Mathf.Clamp(parsed, 0f, 100f) / 100f);
					});
				}
				else
				{
					RefreshSettings();
				}
			});
		}

		internal static string FormatVolumePercent(float normalized)
		{
			return $"{Mathf.RoundToInt(Mathf.Clamp01(normalized) * 100f)}%";
		}

		private static float Snap(float value, float step)
		{
			return Mathf.Round(value / step) * step;
		}

		private void CycleMenuTabs(int step, bool gameplay)
		{
			if (CrewUpgradeMenu.IsLocalOpen)
			{
				CrewUpgradeMenu.Active.CycleTab(step);
			}
			else if (VanWardrobeLocker.IsLocalOpen && !settingsOpen)
			{
				if (view.CycleWardrobeTab())
				{
					GameplayEventSfx.PlayUiPressed();
				}
			}
			else if (settingsOpen)
			{
				List<SettingsTab> list = new List<SettingsTab>();
				(string, SettingsTab)[] settingsTabOrder = SettingsTabOrder;
				for (int i = 0; i < settingsTabOrder.Length; i++)
				{
					(string, SettingsTab) tuple = settingsTabOrder[i];
					string item = tuple.Item1;
					SettingsTab item2 = tuple.Item2;
					Button button = view.SettingsButtonTemplate(item);
					if ((object)button != null && button.gameObject.activeInHierarchy)
					{
						list.Add(item2);
					}
				}
				if (list.Count != 0)
				{
					SelectSettingsTab(list[ControllerMenuTabs.Next(Mathf.Max(0, list.IndexOf(settingsTab)), list.Count, step)]);
					GameplayEventSfx.PlayUiPressed();
				}
			}
			else
			{
				if (gameplay)
				{
					return;
				}
				if (mainPage == MainPage.Leaderboards && steamLeaderboards != null)
				{
					List<LeaderboardMetric> list2 = new List<LeaderboardMetric>();
					LeaderboardMetric[] browsableMetrics = ModeLeaderboardPolicy.BrowsableMetrics;
					foreach (LeaderboardMetric leaderboardMetric in browsableMetrics)
					{
						if (ModeLeaderboardPolicy.Supports(steamLeaderboards.SelectedMode, leaderboardMetric))
						{
							list2.Add(leaderboardMetric);
						}
					}
					steamLeaderboards.SelectMetric(list2[ControllerMenuTabs.Next(Mathf.Max(0, list2.IndexOf(steamLeaderboards.SelectedMetric)), list2.Count, step)]);
					GameplayEventSfx.PlayUiPressed();
					RefreshAll(force: false);
				}
				else if (mainPage == MainPage.Find)
				{
					SelectJoinTab(!joinFriendsTab);
					GameplayEventSfx.PlayUiPressed();
				}
			}
		}

		private void SelectSettingsTab(SettingsTab tab)
		{
			settingsTab = tab;
			RefreshSettings();
		}

		private void SelectControlsTab(ControlsTab tab)
		{
			controlsTab = tab;
			CancelInteractiveRebind();
			RefreshSettings();
		}

		private static void CycleResolution(LocalGameSettings draft, int direction = 1)
		{
			List<Vector2Int> availableResolutionSizes = GetAvailableResolutionSizes();
			if (availableResolutionSizes.Count == 0)
			{
				return;
			}
			int num = 0;
			long num2 = long.MaxValue;
			for (int i = 0; i < availableResolutionSizes.Count; i++)
			{
				long num3 = (long)availableResolutionSizes[i].x - (long)draft.resolutionWidth;
				long num4 = (long)availableResolutionSizes[i].y - (long)draft.resolutionHeight;
				long num5 = num3 * num3 + num4 * num4;
				if (num5 < num2)
				{
					num2 = num5;
					num = i;
				}
			}
			num = Mathf.Clamp(num + direction, 0, availableResolutionSizes.Count - 1);
			draft.resolutionWidth = availableResolutionSizes[num].x;
			draft.resolutionHeight = availableResolutionSizes[num].y;
		}

		private static List<Vector2Int> GetAvailableResolutionSizes()
		{
			Resolution[] resolutions = Screen.resolutions;
			List<Vector2Int> list = new List<Vector2Int>((resolutions == null) ? 1 : resolutions.Length);
			if (resolutions != null)
			{
				for (int i = 0; i < resolutions.Length; i++)
				{
					Vector2Int item = new Vector2Int(resolutions[i].width, resolutions[i].height);
					if (item.x >= 640 && item.y >= 480 && !list.Contains(item))
					{
						list.Add(item);
					}
				}
			}
			if (list.Count == 0)
			{
				list.Add(new Vector2Int(Mathf.Max(640, Screen.width), Mathf.Max(480, Screen.height)));
			}
			list.Sort((Vector2Int left, Vector2Int right) =>
			{
				long num = (long)left.x * (long)left.y;
				long value = (long)right.x * (long)right.y;
				int num2 = num.CompareTo(value);
				return (num2 == 0) ? left.x.CompareTo(right.x) : num2;
			});
			return list;
		}

		private static void CycleFrameCap(LocalGameSettings draft, int direction = 1)
		{
			int[] array = new int[9] { -1, 30, 60, 90, 120, 144, 165, 240, 360 };
			int num = Mathf.Max(0, Array.IndexOf(array, draft.targetFrameRate));
			draft.targetFrameRate = array[Mathf.Clamp(num + direction, 0, array.Length - 1)];
		}

		private void CycleMicrophone(LocalGameSettings draft, int direction = 1)
		{
			string[] array = Array.Empty<string>();
			if (array.Length == 0)
			{
				draft.microphoneDevice = string.Empty;
				return;
			}
			int num = Array.IndexOf(array, draft.microphoneDevice);
			microphoneIndex = ((num >= 0) ? (num + 1) : 0);
			microphoneIndex = Mathf.Clamp(microphoneIndex + direction, 0, array.Length);
			draft.microphoneDevice = ((microphoneIndex == 0) ? string.Empty : array[microphoneIndex - 1]);
		}

		private static string BindingLabel(GameBindingAction action)
		{
			string text = action.ToString();
			StringBuilder stringBuilder = new StringBuilder(text.Length + 8);
			for (int i = 0; i < text.Length; i++)
			{
				if (i > 0 && char.IsUpper(text[i]))
				{
					stringBuilder.Append(' ');
				}
				stringBuilder.Append(char.ToUpperInvariant(text[i]));
			}
			return stringBuilder.ToString();
		}

		private void StepSelectedSetting(int direction)
		{
			if (settingsDraft == null)
			{
				settingsDraft = settingsService?.CreateSettingsDraft() ?? new LocalGameSettings();
			}
			switch (settingsTab)
			{
			case SettingsTab.Video:
				settingsDraft.fieldOfView = Mathf.Clamp(settingsDraft.fieldOfView + (float)direction * 2f, 55f, 110f);
				break;
			case SettingsTab.Sound:
				settingsDraft.masterVolume = Mathf.Clamp01(settingsDraft.masterVolume + (float)direction * 0.05f);
				settingsService?.PreviewAudioSettings(settingsDraft);
				break;
			case SettingsTab.Keybinds:
				BeginInteractiveRebind(GameBindingAction.Interact);
				break;
			default:
				GraphicsQualityPresets.Apply(settingsDraft, settingsDraft.qualityPreset + direction);
				break;
			}
			RefreshSettings();
		}

		private void ToggleSelectedSetting()
		{
			if (settingsDraft == null)
			{
				settingsDraft = settingsService?.CreateSettingsDraft() ?? new LocalGameSettings();
			}
			if (settingsTab == SettingsTab.Graphics)
			{
				settingsDraft.bloom = !settingsDraft.bloom;
			}
			else if (settingsTab == SettingsTab.Video)
			{
				settingsDraft.invertLookY = !settingsDraft.invertLookY;
			}
			else if (settingsTab == SettingsTab.Sound)
			{
				settingsDraft.voiceEnabled = !settingsDraft.voiceEnabled;
			}
			else
			{
				BeginInteractiveRebind(GameBindingAction.Interact);
			}
			RefreshSettings();
		}

		private void OpenGameSettings(bool fromCreate)
		{
			if (fromCreate || (!(progressService == null) && loadSelectedSlot >= 0))
			{
				gameSettingsMode = true;
				gameSettingsFromCreate = fromCreate;
				gameSettingsDayNight = (fromCreate ? newGameDayNightCycle : progressService.SlotDayNightCycle(loadSelectedSlot));
				tabBeforeGameSettings = ((settingsTab == SettingsTab.Game) ? SettingsTab.General : settingsTab);
				settingsTab = SettingsTab.Game;
				settingsFromGameplay = false;
				settingsOpen = true;
				settingsDraft = settingsService?.CreateSettingsDraft() ?? new LocalGameSettings();
				settingsStatus = "These settings are saved with this game.";
				OpenStreamerGameSetting(fromCreate);
				OpenEndlessRegrowSetting(fromCreate);
				RefreshAll(force: true);
			}
		}

		private void CommitGameSettings()
		{
			if (gameSettingsFromCreate)
			{
				newGameDayNightCycle = gameSettingsDayNight;
			}
			else if (progressService == null || !progressService.TrySetSlotDayNightCycle(loadSelectedSlot, gameSettingsDayNight))
			{
				settingsStatus = "The save could not be written. Please try again.";
				RefreshSettings();
				return;
			}
			if (!CommitEndlessRegrowSetting())
			{
				settingsStatus = "The save could not be written. Please try again.";
				RefreshSettings();
			}
			else
			{
				CloseSettings();
			}
		}

		private void OpenSettings(bool fromGameplay)
		{
			moreSettingsOpen = controlSettingsOpen = false;
			settingsTab = SettingsTab.General;
			controlsTab = ControlsTab.Keyboard;
			LeaveStreamerSettings();
			gameSettingsMode = false;
			if (settingsTab == SettingsTab.Game)
			{
				settingsTab = SettingsTab.General;
			}
			settingsFromGameplay = fromGameplay;
			settingsOpen = true;
			settingsDraft = settingsService?.CreateSettingsDraft() ?? new LocalGameSettings();
			settingsStatus = string.Empty;
			settingsService?.SetPauseMenuOpen(open: true);
			SetLocalPlayerMenuInput(fromGameplay);
			RefreshAll(force: true);
		}

		private void CloseSettings()
		{
			if (view.LanguageDropdown != null && view.LanguageDropdown.IsExpanded)
			{
				view.LanguageDropdown.Hide();
			}
			settingsService?.RevertSettingsPreview();
			settingsOpen = false;
			settingsDraft = null;
			settingsStatus = string.Empty;
			settingsService?.SetPauseMenuOpen(settingsFromGameplay);
			CancelInteractiveRebind();
			if (!settingsFromGameplay)
			{
				settingsService?.SetPauseMenuOpen(open: false);
			}
			settingsFromGameplay = false;
			if (gameSettingsMode)
			{
				gameSettingsMode = false;
				settingsTab = tabBeforeGameSettings;
			}
			LeaveStreamerSettings();
			RefreshAll(force: true);
		}

		private void ApplySettings(bool close)
		{
			if (gameSettingsMode)
			{
				CommitGameSettings();
				return;
			}
			string error = string.Empty;
			if (settingsService == null || !settingsService.TryCommitSettings(settingsDraft, out error))
			{
				settingsStatus = (string.IsNullOrWhiteSpace(error) ? "Settings could not be saved." : error);
				RefreshSettings();
				return;
			}
			settingsStatus = "Saved and applied.";
			settingsSavedCheckUntil = Time.unscaledTime + 0.9f;
			settingsDraft = settingsService.CreateSettingsDraft();
			ApplyVoiceSettings();
			if (close)
			{
				settingsOpen = false;
				settingsDraft = null;
				settingsService.SetPauseMenuOpen(settingsFromGameplay);
				LeaveStreamerSettings();
			}
			RefreshAll(force: true);
		}

		private void ResetSettingsDefaults()
		{
			if (gameSettingsMode)
			{
				gameSettingsDayNight = false;
				gameSettingsStreamer = false;
				ResetEndlessRegrowSetting();
				RefreshSettings();
				return;
			}
			if (streamerSettingsMode)
			{
				ResetStreamerSettingsDefaults();
				return;
			}
			string token = settingsDraft?.streamerWebhook?.token;
			settingsDraft = new LocalGameSettings();
			if (StreamerWebhook.IsValidToken(token))
			{
				settingsDraft.streamerWebhook.token = token;
			}
			settingsService?.PreviewAudioSettings(settingsDraft);
			settingsStatus = "Defaults loaded. Apply to keep them.";
			RefreshSettings();
		}

		private void TogglePause()
		{
			if (settingsOpen)
			{
				CloseSettings();
			}
			else if (!(settingsService == null))
			{
				settingsService.SetPauseMenuOpen(!settingsService.IsPauseMenuOpen);
				RefreshAll(force: true);
			}
		}

		private void ClosePause()
		{
			settingsOpen = false;
			settingsService?.SetPauseMenuOpen(open: false);
			RefreshAll(force: true);
		}

		internal static List<NewGameModeChoice> NewGameModeOrder(bool multiHaystacks, bool impossible, bool competitive, bool chill, bool legacy, bool endless = false)
		{
			List<NewGameModeChoice> list = new List<NewGameModeChoice> { NewGameModeChoice.Campaign };
			if (chill)
			{
				list.Add(NewGameModeChoice.Chill);
			}
			if (endless)
			{
				list.Add(NewGameModeChoice.Endless);
			}
			if (multiHaystacks)
			{
				list.Add(NewGameModeChoice.MultiHaystacks);
			}
			if (impossible)
			{
				list.Add(NewGameModeChoice.Impossible);
			}
			if (legacy)
			{
				list.Add(NewGameModeChoice.Legacy);
			}
			if (competitive)
			{
				list.Add(NewGameModeChoice.Competitive);
			}
			return list;
		}

		internal static NewGameModeChoice StepNewGameModeChoice(NewGameModeChoice current, int step, List<NewGameModeChoice> order)
		{
			int num = Mathf.Max(0, order.IndexOf(current));
			int count = order.Count;
			return order[((num + step) % count + count) % count];
		}

		private void StepNewGameMode(int step)
		{
			if (NeedleFreePlayPolicy.Enabled)
			{
				newGameFreePlay = false;
				List<NewGameModeChoice> order = NewGameModeOrder(NeedleMapPolicy.CanSelect(NeedleMap.MultiHaystacks, freePlay: false), NeedleMapPolicy.FullGameOptions, CompetitiveReleasePolicy.Available, chill: true, PhysicsHaystackOffered, PhysicsHaystackOffered);
				NewGameModeChoice newGameModeChoice = StepNewGameModeChoice(newGameCompetitive ? NewGameModeChoice.Competitive : (newGameImpossibleMode ? NewGameModeChoice.Impossible : (newGameChillMode ? NewGameModeChoice.Chill : (newGameEndlessMode ? NewGameModeChoice.Endless : (newGameLegacyMode ? NewGameModeChoice.Legacy : ((newGameMap == NeedleMap.MultiHaystacks) ? NewGameModeChoice.MultiHaystacks : NewGameModeChoice.Campaign))))), step, order);
				newGameCompetitive = newGameModeChoice == NewGameModeChoice.Competitive;
				newGameImpossibleMode = newGameModeChoice == NewGameModeChoice.Impossible;
				newGameChillMode = newGameModeChoice == NewGameModeChoice.Chill;
				newGameLegacyMode = newGameModeChoice == NewGameModeChoice.Legacy;
				newGameEndlessMode = newGameModeChoice == NewGameModeChoice.Endless;
				newGameMap = ((newGameModeChoice == NewGameModeChoice.MultiHaystacks) ? NeedleMap.MultiHaystacks : NeedleMap.Haystack);
				RefreshAll(force: true);
			}
		}

		private static bool IsLegacySave(CampaignSlotSummary save)
		{
			if (PhysicsHaystackOffered && !save.PhysicsHaystack && !save.Competitive && !save.ImpossibleMode && !save.FreePlay)
			{
				return save.Map == NeedleMap.Haystack;
			}
			return false;
		}

		internal void PrepareForRescueCinematic()
		{
			CancelConfirm();
			if (settingsOpen)
			{
				CloseSettings();
			}
			else
			{
				CancelInteractiveRebind();
			}
			if (DevAdminPanel.IsLocalOpen)
			{
				GetComponent<DevAdminPanel>()?.Close();
			}
			if (FilmCameraController.IsActive)
			{
				FilmCameraController.ExitActive();
			}
			spectatorFilmAutoEntered = false;
			ClosePause();
		}

		private void HandleResultPrimary()
		{
			if (session == null || !session.IsHost)
			{
				return;
			}
			if (outdoorWorld != null && outdoorWorld.IsCampaignComplete)
			{
				outdoorWorld.TryRestartCampaignAsHost();
			}
			else if (indoorStage != null && indoorStage.IsCampaignComplete)
			{
				indoorStage.StartAtStageServer(0);
			}
			else if (levelRuntime != null)
			{
				if (levelRuntime.CanHostContinue)
				{
					levelRuntime.TryLoadNextLevelAsHost();
				}
				else
				{
					levelRuntime.TryLoadUnlockedLevelAsHost(levelRuntime.LevelIndex);
				}
			}
		}

		private void ReturnToLobby()
		{
			if (session != null && session.IsHost)
			{
				campaignDirector?.TryReturnToLobby();
			}
			settingsService?.SetPauseMenuOpen(open: false);
		}

		private void LeaveFromPause()
		{
			LeaveCrew();
		}

		private void LeaveCrew()
		{
			if (sceneExitFadePending)
			{
				return;
			}
			ResolvePersistentReferences();
			if (view == null || !IsDepartingWorldScene)
			{
				LeaveCrewNow();
				return;
			}
			if (session != null && session.IsHost && session.IsListening)
			{
				campaignDirector?.BroadcastCrewSceneExitFadeServer();
			}
			float wait = BeginSceneExitCover();
			sceneExitFadePending = true;
			StartCoroutine(LeaveAfterSceneExitFade(LeaveCrewNow, wait));
		}

		private IEnumerator LeaveAfterSceneExitFade(Action exit, float wait)
		{
			if (wait > 0f)
			{
				yield return new WaitForSecondsRealtime(wait);
			}
			if (view != null)
			{
				view.ShowLoadingImmediately();
			}
			yield return null;
			sceneExitFadePending = false;
			try
			{
				exit?.Invoke();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception, this);
			}
			finally
			{
				RefreshAll(force: true);
			}
		}

		private float BeginSceneExitCover()
		{
			if (view == null)
			{
				return 0f;
			}
			if (!sceneExitHoldActive)
			{
				sceneExitHoldActive = true;
				sceneExitHeldSince = Time.unscaledTime;
			}
			view.BeginLoadingFade();
			float num = SceneTransitionFade.SecondsUntilOpaque(view.LoadingCoverAlpha);
			sceneExitRefreshBlockedUntil = Mathf.Max(sceneExitRefreshBlockedUntil, Time.unscaledTime + num);
			return num;
		}

		private void ClearSceneExitCover()
		{
			sceneExitHoldActive = false;
			sceneExitHeldSince = -1f;
			sceneExitRefreshBlockedUntil = 0f;
		}

		private void UpdateSceneExitCover()
		{
			if (sceneExitRefreshBlockedUntil > 0f && Time.unscaledTime >= sceneExitRefreshBlockedUntil)
			{
				sceneExitRefreshBlockedUntil = 0f;
				RefreshAll(force: true);
			}
			if (sceneExitHoldActive && !sceneExitFadePending)
			{
				bool flag = SceneTransitionFade.HasHoldExpired(sceneExitHeldSince, Time.unscaledTime) && (session == null || !session.IsBusy);
				if (!IsDepartingWorldScene || flag)
				{
					ClearSceneExitCover();
					RefreshAll(force: true);
				}
			}
		}

		private void HandleCrewSceneExitFadeRequested()
		{
			if (!(view == null) && IsDepartingWorldScene)
			{
				BeginSceneExitCover();
			}
		}

		private void LeaveCrewNow()
		{
			ResolvePersistentReferences();
			FilmCameraController.EndSessionView();
			spectatorFilmAutoEntered = true;
			settingsService?.SetPauseMenuOpen(open: false);
			try
			{
				steamLobby?.LeaveLobby();
			}
			finally
			{
				session?.BeginShutdown();
			}
		}

		private async Task RunNetworkOperationAsync(Func<Task> operation)
		{
			if (networkOperationInProgress || operation == null)
			{
				return;
			}
			lastPresentedConnectionError = string.Empty;
			pendingConnectionError = string.Empty;
			networkOperationInProgress = true;
			RefreshAll(force: false);
			try
			{
				await operation();
			}
			catch (Exception ex)
			{
				Debug.LogException(ex, this);
				PresentConnectionErrorOnce(string.IsNullOrWhiteSpace(ex.Message) ? "The network connection failed. Please try again." : ("The network connection failed:\n" + ex.Message));
			}
			finally
			{
				networkOperationInProgress = false;
				RefreshAll(force: true);
			}
		}

		private void HandleSettingsTabChanged(int value)
		{
			if (!gameSettingsMode && !streamerSettingsMode)
			{
				settingsTab = (SettingsTab)Mathf.Clamp(value, 0, 4);
				RefreshSettings();
			}
		}

		private void BeginInteractiveRebind(GameBindingAction action, bool gamepad = false)
		{
			if (settingsDraft != null)
			{
				CancelInteractiveRebind();
				rebindingAction = action;
				rebindingGamepad = gamepad;
				rebindCaptureAction = new InputAction($"Capture {action}", InputActionType.Button);
				rebindCaptureAction.AddBinding(gamepad ? settingsDraft.gamepadBindings.Get(action) : settingsDraft.keyBindings.Get(action));
				rebindOperation = rebindCaptureAction.PerformInteractiveRebinding(0);
				if (gamepad)
				{
					rebindOperation.WithControlsHavingToMatchPath("<Gamepad>").WithCancelingThrough("<Gamepad>/buttonEast");
				}
				else
				{
					rebindOperation.WithControlsExcluding("<Gamepad>").WithCancelingThrough("<Keyboard>/escape");
				}
				rebindOperation.WithControlsExcluding("<Pointer>/position").WithControlsExcluding("<Pointer>/delta").OnCancel((InputActionRebindingExtensions.RebindingOperation _) =>
				{
					CompleteInteractiveRebind(null);
				})
					.OnComplete((InputActionRebindingExtensions.RebindingOperation operation) =>
					{
						CompleteInteractiveRebind(BindingPathFor(operation.selectedControl, gamepad));
					});
				settingsStatus = (gamepad ? $"Waiting for a controller binding for {action}..." : $"Waiting for a keyboard or mouse binding for {action}...");
				rebindOperation.Start();
				RefreshSettings();
			}
		}

		internal static string BindingPathFor(InputControl control, bool gamepad)
		{
			if (control == null || control.device == null)
			{
				return null;
			}
			string text = ((control.path.Length > control.device.path.Length) ? control.path.Substring(control.device.path.Length) : control.path);
			string text2 = text.TrimStart('/');
			int num = text2.IndexOf('/');
			if (num >= 0)
			{
				text2 = text2.Substring(0, num);
			}
			if (gamepad && control.device is Gamepad && Array.IndexOf(GenericGamepadControls, text2) >= 0)
			{
				return "<Gamepad>" + text;
			}
			return "<" + control.device.layout + ">" + text;
		}

		private void CompleteInteractiveRebind(string path)
		{
			GameBindingAction? gameBindingAction = rebindingAction;
			bool flag = rebindingGamepad;
			CancelInteractiveRebind(cancel: false);
			GameBindingAction conflictingAction;
			GameBindingAction conflictingAction2;
			if (!gameBindingAction.HasValue || string.IsNullOrWhiteSpace(path))
			{
				settingsStatus = "Rebinding cancelled.";
			}
			else if (flag && !settingsDraft.gamepadBindings.TrySetUnique(gameBindingAction.Value, path, out conflictingAction))
			{
				settingsStatus = $"That controller input is already assigned to {conflictingAction}.";
			}
			else if (!flag && !settingsDraft.keyBindings.TrySetUnique(gameBindingAction.Value, path, out conflictingAction2))
			{
				settingsStatus = $"That input is already assigned to {conflictingAction2}.";
			}
			else
			{
				settingsStatus = $"{gameBindingAction.Value} set to {HumanizeControlPath(path)}.";
			}
			RefreshSettings();
		}

		private void CancelInteractiveRebind(bool cancel = true)
		{
			InputActionRebindingExtensions.RebindingOperation rebindingOperation = rebindOperation;
			rebindOperation = null;
			rebindingAction = null;
			rebindingGamepad = false;
			if (cancel)
			{
				rebindingOperation?.Cancel();
			}
			rebindingOperation?.Dispose();
			rebindCaptureAction?.Dispose();
			rebindCaptureAction = null;
		}

		private void ResolvePersistentReferences()
		{
			if ((object)session == null)
			{
				session = GetComponent<GameNetworkSession>() ?? UnityEngine.Object.FindFirstObjectByType<GameNetworkSession>();
			}
			if ((object)campaignDirector == null)
			{
				campaignDirector = CampaignSessionDirector.Instance;
			}
			if (campaign == null && campaignDirector != null)
			{
				campaign = campaignDirector.Campaign;
			}
			if ((object)progressService == null)
			{
				progressService = CampaignProgressService.Instance;
			}
			if ((object)settingsService == null)
			{
				settingsService = LocalPauseSettingsService.Instance;
			}
			if ((object)steamLobby == null)
			{
				steamLobby = GetComponent<SteamLobbySessionAdapter>() ?? UnityEngine.Object.FindFirstObjectByType<SteamLobbySessionAdapter>();
			}
			if ((object)steamLeaderboards == null)
			{
				steamLeaderboards = GetComponent<SteamLeaderboardService>() ?? UnityEngine.Object.FindFirstObjectByType<SteamLeaderboardService>();
			}
			if (steamLeaderboards == null && steamLobby != null)
			{
				steamLeaderboards = steamLobby.gameObject.AddComponent<SteamLeaderboardService>();
				steamLeaderboards.Configure(steamLobby);
			}
			if ((object)steamAchievements == null)
			{
				steamAchievements = GetComponent<SteamAchievementService>() ?? UnityEngine.Object.FindFirstObjectByType<SteamAchievementService>() ?? SteamAchievementService.FindOrCreate();
			}
		}

		private void ResolveSceneReferences()
		{
			CampaignLevelRuntime campaignLevelRuntime = UnityEngine.Object.FindFirstObjectByType<CampaignLevelRuntime>();
			NetworkLevelTimer networkLevelTimer = UnityEngine.Object.FindFirstObjectByType<NetworkLevelTimer>();
			IndoorStageDirector indoorStageDirector = UnityEngine.Object.FindFirstObjectByType<IndoorStageDirector>();
			OutdoorWorldDirector outdoorWorldDirector = UnityEngine.Object.FindFirstObjectByType<OutdoorWorldDirector>();
			CampaignVanHub campaignVanHub = ((CampaignVanHub.Active != null) ? CampaignVanHub.Active : UnityEngine.Object.FindFirstObjectByType<CampaignVanHub>());
			HaystackDirector haystackDirector = ((CompetitiveRace.Active != null) ? HaystackDirector.ActiveLocalDirector : UnityEngine.Object.FindFirstObjectByType<HaystackDirector>());
			if (levelRuntime != campaignLevelRuntime || levelTimer != networkLevelTimer || indoorStage != indoorStageDirector || outdoorWorld != outdoorWorldDirector || this.campaignVanHub != campaignVanHub || haySearchDirector != haystackDirector)
			{
				UnsubscribeSceneServices();
				levelRuntime = campaignLevelRuntime;
				levelTimer = networkLevelTimer;
				indoorStage = indoorStageDirector;
				outdoorWorld = outdoorWorldDirector;
				this.campaignVanHub = campaignVanHub;
				haySearchDirector = haystackDirector;
				SubscribeSceneServices();
				vanUiDirty = true;
			}
		}

		private void ResolveOwnerReferences()
		{
			NetworkObject networkObject = ((session != null) ? session.NetworkManager : NetworkManager.Singleton)?.LocalClient?.PlayerObject;
			ownerItems = ((networkObject != null) ? networkObject.GetComponent<HandheldItemController>() : null);
			ownerVoice = ((networkObject != null) ? networkObject.GetComponent<ProximityVoiceChat>() : null);
			ownerHands = ((networkObject != null) ? networkObject.GetComponent<TwoHandGrabController>() : null);
			ownerPlayer = ((networkObject != null) ? networkObject.GetComponent<PhysicsPlayerController>() : null);
			ownerHumanCrane = ((networkObject != null) ? networkObject.GetComponent<HumanCraneController>() : null);
			SetOwnerSuit((networkObject != null) ? networkObject.GetComponent<CrewSuitColor>() : null);
			SetOwnerVitals((networkObject != null) ? networkObject.GetComponent<PlayerVitals>() : null);
			ownerRagdoll = ((networkObject != null) ? networkObject.GetComponent<CrewRagdoll>() : null);
		}

		private void SetOwnerVitals(PlayerVitals vitals)
		{
			if (!(ownerVitals == vitals))
			{
				if (ownerVitals != null)
				{
					ownerVitals.HealthChanged -= HandleOwnerHealthChanged;
				}
				ownerVitals = vitals;
				if (ownerVitals != null)
				{
					ownerVitals.HealthChanged += HandleOwnerHealthChanged;
				}
				RefreshHealthBar();
			}
		}

		private void HandleOwnerHealthChanged(int previous, int current)
		{
			RefreshHealthBar();
		}

		private void SetOwnerSuit(CrewSuitColor suit)
		{
			if (!(ownerSuit == suit))
			{
				if (ownerSuit != null)
				{
					ownerSuit.AppearanceChanged -= HandleSuitAppearanceChanged;
				}
				ownerSuit = suit;
				if (ownerSuit != null)
				{
					ownerSuit.AppearanceChanged += HandleSuitAppearanceChanged;
				}
			}
		}

		private void HandleSuitAppearanceChanged()
		{
			if (!wardrobePickerDirty && !wardrobePickerSyncing && string.Equals(lastScreen, "wardrobe", StringComparison.Ordinal))
			{
				RefreshWardrobe();
			}
		}

		private void SubscribeServices()
		{
			ResolvePersistentReferences();
			if (session != null)
			{
				session.StatusChanged += HandleChanged;
			}
			if (steamLobby != null)
			{
				steamLobby.Changed += HandleChanged;
			}
			if (steamLeaderboards != null)
			{
				steamLeaderboards.Changed += HandleChanged;
			}
			if (settingsService != null)
			{
				settingsService.Changed += HandleChanged;
			}
			if (progressService != null)
			{
				progressService.ProgressChanged += HandleChanged;
			}
			if (campaignDirector != null)
			{
				campaignDirector.Changed += HandleChanged;
				campaignDirector.VanTransitionMaskChanged += HandleTransitionMaskChanged;
				campaignDirector.CrewSceneExitFadeRequested += HandleCrewSceneExitFadeRequested;
			}
			ResolveSceneReferences();
		}

		private void UnsubscribeServices()
		{
			if (session != null)
			{
				session.StatusChanged -= HandleChanged;
			}
			if (steamLobby != null)
			{
				steamLobby.Changed -= HandleChanged;
			}
			if (steamLeaderboards != null)
			{
				steamLeaderboards.Changed -= HandleChanged;
			}
			if (settingsService != null)
			{
				settingsService.Changed -= HandleChanged;
			}
			if (progressService != null)
			{
				progressService.ProgressChanged -= HandleChanged;
			}
			if (campaignDirector != null)
			{
				campaignDirector.Changed -= HandleChanged;
				campaignDirector.VanTransitionMaskChanged -= HandleTransitionMaskChanged;
				campaignDirector.CrewSceneExitFadeRequested -= HandleCrewSceneExitFadeRequested;
			}
			UnsubscribeSceneServices();
		}

		private void SubscribeSceneServices()
		{
			if (levelTimer != null)
			{
				levelTimer.Changed += HandleChanged;
			}
			if (indoorStage != null)
			{
				indoorStage.Changed += HandleChanged;
			}
			if (outdoorWorld != null)
			{
				outdoorWorld.Changed += HandleChanged;
			}
			if (levelRuntime != null)
			{
				levelRuntime.LocalResultReady += HandleResult;
				levelRuntime.LocalResultCleared += HandleChanged;
			}
			if (campaignVanHub != null)
			{
				campaignVanHub.Changed += HandleVanChanged;
				campaignVanHub.ConsoleOpened += HandleVanConsoleOpened;
				campaignVanHub.ConsoleClosed += HandleVanConsoleClosed;
				campaignVanHub.LocalRequestFailed += HandleVanRequestFailed;
			}
			if (haySearchDirector != null)
			{
				haySearchDirector.StateChanged += HandleVanChanged;
			}
			VanWardrobeLocker.LocalOpenChanged -= HandleWardrobeChanged;
			VanWardrobeLocker.LocalOpenChanged += HandleWardrobeChanged;
		}

		private void HandleWardrobeChanged()
		{
			if (!VanWardrobeLocker.IsLocalOpen)
			{
				CommitWardrobeAppearance();
				view?.ClearWardrobePreview();
			}
			RefreshAll(force: true);
		}

		private void UnsubscribeSceneServices()
		{
			if (levelTimer != null)
			{
				levelTimer.Changed -= HandleChanged;
			}
			if (indoorStage != null)
			{
				indoorStage.Changed -= HandleChanged;
			}
			if (outdoorWorld != null)
			{
				outdoorWorld.Changed -= HandleChanged;
			}
			if (levelRuntime != null)
			{
				levelRuntime.LocalResultReady -= HandleResult;
				levelRuntime.LocalResultCleared -= HandleChanged;
			}
			if (campaignVanHub != null)
			{
				campaignVanHub.Changed -= HandleVanChanged;
				campaignVanHub.ConsoleOpened -= HandleVanConsoleOpened;
				campaignVanHub.ConsoleClosed -= HandleVanConsoleClosed;
				campaignVanHub.LocalRequestFailed -= HandleVanRequestFailed;
			}
			if (haySearchDirector != null)
			{
				haySearchDirector.StateChanged -= HandleVanChanged;
			}
			VanWardrobeLocker.LocalOpenChanged -= HandleWardrobeChanged;
		}

		private void HandleChanged()
		{
			RefreshAll(force: false);
			PresentConnectionErrorIfNeeded();
		}

		private void PresentConnectionErrorIfNeeded()
		{
			string text = ((!string.IsNullOrWhiteSpace(session?.LastError)) ? session.LastError.Trim() : ((steamLobby != null && steamLobby.HasConnectionError) ? steamLobby.StatusMessage.Trim() : string.Empty));
			if (!string.IsNullOrWhiteSpace(text))
			{
				PresentConnectionErrorOnce(text);
			}
		}

		private void PresentConnectionErrorOnce(string failure)
		{
			string a = (string.IsNullOrWhiteSpace(failure) ? "An unknown connection error occurred." : failure.Trim());
			if (!string.Equals(a, lastPresentedConnectionError, StringComparison.Ordinal))
			{
				pendingConnectionError = a;
				mainPage = MainPage.Root;
				settingsOpen = false;
				TryPresentPendingConnectionError();
			}
		}

		private void TryPresentPendingConnectionError()
		{
			if (string.IsNullOrWhiteSpace(pendingConnectionError) || view == null || !string.Equals(SceneManager.GetActiveScene().name, "Lobby", StringComparison.Ordinal) || IsGameplayScene || IsFinalArenaScene)
			{
				return;
			}
			GameNetworkSession gameNetworkSession = session;
			if ((object)gameNetworkSession != null && gameNetworkSession.IsBusy)
			{
				return;
			}
			GameNetworkSession gameNetworkSession2 = session;
			if (((object)gameNetworkSession2 != null && gameNetworkSession2.IsListening) || networkOperationInProgress)
			{
				return;
			}
			CampaignSessionDirector campaignSessionDirector = campaignDirector;
			if (((object)campaignSessionDirector == null || !campaignSessionDirector.IsVanTransitionMasked) && !ShaderWarmupGate.ShouldBlockReveal && !(Time.unscaledTime < menuCoverUntil))
			{
				mainPage = MainPage.Root;
				settingsOpen = false;
				if (lastScreen != "main")
				{
					RefreshAll(force: false);
				}
				if (!(lastScreen != "main"))
				{
					string message = pendingConnectionError;
					pendingConnectionError = string.Empty;
					lastPresentedConnectionError = message;
					ShowErrorModal(message);
				}
			}
		}

		private void HandleVanChanged()
		{
			vanUiDirty = true;
			stateRefreshPending = true;
		}

		private void LateUpdate()
		{
			if (stateRefreshPending)
			{
				RefreshAll(force: false);
			}
		}

		private void HandleVanConsoleOpened()
		{
			vanRequestStatus = string.Empty;
			lastDisplayedOrderSecond = -1;
			vanUiDirty = true;
			vanControllerSelectionAllowedAt = Time.unscaledTime + 0.25f;
			ControllerMenuFocus.SuppressFor(0.25f);
			EventSystem.current?.SetSelectedGameObject(null);
			RefreshAll(force: true);
		}

		private void HandleVanConsoleClosed()
		{
			vanRequestStatus = string.Empty;
			lastDisplayedOrderSecond = -1;
			vanUiDirty = true;
			RefreshAll(force: true);
		}

		private void HandleVanRequestFailed(string message)
		{
			string message2 = (string.IsNullOrWhiteSpace(message) ? "THE VAN COMPUTER REJECTED THAT REQUEST" : message.ToUpperInvariant());
			if (campaignDirector != null && campaignDirector.IsVanTransitionMasked)
			{
				vanTransitionFailureStatus = FormatVanTransitionFailure(message2);
			}
			else
			{
				vanRequestStatus = message2;
			}
			vanUiDirty = true;
			RefreshAll(force: false);
		}

		private void HandleTransitionMaskChanged(bool active)
		{
			vanTransitionFailureStatus = ((active && campaignVanHub != null) ? FormatVanTransitionFailure(campaignVanHub.LastLocalFailure) : string.Empty);
			if (active && summaryStartTime < 0f && campaignVanHub != null && campaignVanHub.Phase == VanDeparturePhase.ClosingDoors && levelTimer != null && levelTimer.IsCompleted)
			{
				CaptureJobSummary(failed: false);
			}
			RefreshAll(force: true);
		}

		private static string FormatVanTransitionFailure(string message)
		{
			message = message?.Trim() ?? string.Empty;
			if (message.Length != 0)
			{
				return "TRAVEL DELAYED\n" + message.ToUpperInvariant();
			}
			return string.Empty;
		}

		private void CaptureJobSummary(bool failed)
		{
			summaryFailed = failed;
			summaryStartTime = Time.unscaledTime;
			summaryFadeStartTime = -1f;
			int num = ((levelRuntime != null) ? (levelRuntime.LevelIndex + 1) : 0);
			string text = PrettifySceneName(SceneManager.GetActiveScene().name);
			summaryJobLine = ((num > 0) ? $"{text}  -  JOB {num}" : text);
			double seconds = ((levelTimer == null) ? 0.0 : (failed ? levelTimer.ElapsedSeconds : levelTimer.CompletionSeconds));
			summaryTimeLine = FormatSummaryDuration(seconds);
			summaryPayout = ((!failed && campaignVanHub != null) ? campaignVanHub.CompletionPayout : 0);
			summaryBank = ((campaignVanHub != null) ? campaignVanHub.CrewBank : 0);
			int num2 = UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None).Length;
			summaryCrewLine = ((num2 <= 1) ? "SOLO SHIFT" : $"{num2} CREW ABOARD");
		}

		private void UpdateDownedBanner(bool menuOwnsScreen)
		{
			if (view == null)
			{
				return;
			}
			if (HelicopterRescuePresentation.IsCinematicPlaying || CrewUpgradeMenu.IsLocalOpen || HopperSettingsMenu.IsLocalOpen)
			{
				view.SetNeedleDownedScreen(visible: false);
				view.SetNeedlePartyWipeScreen(visible: false);
				view.SetGameplayHudVisible(visible: false);
				return;
			}
			if (campaignVanHub != null && campaignVanHub.IsNeedlePartyWipePending)
			{
				view.SetNeedlePartyWipeScreen(visible: true);
				downedBannerAlpha = 0f;
				nowWatchingAlpha = 0f;
				deadObservedAt = -1f;
				view.SetDownedBanner(0f, string.Empty, string.Empty);
				view.SetDownedBleedBar(0f, visible: false);
				view.SetNowWatching(0f, string.Empty, string.Empty);
				view.SetGameplayHudVisible(visible: false);
				return;
			}
			if ((session != null && session.IsLocalSpectatorClient) || (ownerPlayer != null && ownerPlayer.IsDeveloperSpectator))
			{
				view.SetNeedleDownedScreen(visible: false);
				view.SetDownedBanner(0f, string.Empty, string.Empty);
				view.SetDownedBleedBar(0f, visible: false);
				view.SetNowWatching(0f, string.Empty, string.Empty);
				view.SetGameplayHudVisibility(!DevAdminPanel.HideGameplayHud, showCrosshair: false);
				return;
			}
			if (ownerVitals != null && NeedleGameMode.IsGameplayScene(ownerVitals))
			{
				bool flag = ownerVitals != null && ownerVitals.IsSpawned && ownerVitals.IsDowned;
				view.SetNeedleDownedScreen(flag && !menuOwnsScreen && summaryStartTime < 0f, haySearchDirector != null && haySearchDirector.IsCompetitive, haySearchDirector != null && haySearchDirector.IsFreePlay, haySearchDirector != null && !haySearchDirector.IsFreePlay && !haySearchDirector.IsCompetitive && GameNetworkSession.CountPlayableClients(ownerVitals.NetworkManager) <= 1);
				downedBannerAlpha = 0f;
				nowWatchingAlpha = 0f;
				deadObservedAt = -1f;
				view.SetDownedBanner(0f, string.Empty, string.Empty);
				view.SetDownedBleedBar(0f, visible: false);
				view.SetNowWatching(0f, string.Empty, string.Empty);
				bool flag2 = ownerVitals == null || !ownerVitals.IsDowned;
				view.SetGameplayHudVisibility(flag2 && !RecoveryStrawAscension.HideHud && !RecoveryMeteorLasso.Active && !FilmCameraController.IsActive && !DevAdminPanel.HideGameplayHud, haySearchDirector == null || ownerPlayer == null || haySearchDirector.GetEquippedTool(ownerPlayer.OwnerClientId) != HayTool.Tutorial);
				return;
			}
			view.SetNeedlePartyWipeScreen(visible: false);
			bool flag3 = ownerVitals != null && ownerVitals.IsSpawned && ownerVitals.IsDead;
			if (flag3 && deadObservedAt < 0f)
			{
				deadObservedAt = Time.unscaledTime;
			}
			if (!flag3)
			{
				deadObservedAt = -1f;
			}
			bool flag4 = ownerVitals != null && ownerVitals.IsSpawned && (ownerVitals.IsDowned | flag3);
			view.SetGameplayHudVisible(!flag4 && !FilmCameraController.IsActive && !DevAdminPanel.HideGameplayHud && !RecoveryStrawAscension.HideHud && !RecoveryMeteorLasso.Active);
			if (menuOwnsScreen)
			{
				downedBannerAlpha = 0f;
				nowWatchingAlpha = 0f;
				view.SetDownedBanner(0f, string.Empty, string.Empty);
				view.SetDownedBleedBar(0f, visible: false);
				view.SetNowWatching(0f, string.Empty, string.Empty);
				return;
			}
			bool flag5 = flag3 && Time.unscaledTime - deadObservedAt >= 2.6f;
			UpdateNowWatching(flag5 && summaryStartTime < 0f);
			float target = ((ownerVitals != null && ownerVitals.IsSpawned && ownerVitals.IsDowned && summaryStartTime < 0f && !flag5) ? 1f : 0f);
			downedBannerAlpha = Mathf.MoveTowards(downedBannerAlpha, target, Time.unscaledDeltaTime * 3.2f);
			if (downedBannerAlpha <= 0.001f)
			{
				view.SetDownedBanner(0f, string.Empty, string.Empty);
				view.SetDownedBleedBar(0f, visible: false);
				return;
			}
			bool visible = false;
			float fraction = 0f;
			string title;
			string subtitle;
			if (ownerVitals != null && ownerVitals.IsDead)
			{
				title = "You are dead";
				subtitle = string.Empty;
			}
			else
			{
				int num = Mathf.CeilToInt((ownerVitals != null) ? ownerVitals.BleedOutRemaining : 0f);
				title = "DOWNED";
				subtitle = (AnyOtherCrewStanding() ? $"AN EPI PEN CAN SAVE YOU - {num}s" : "NOBODY LEFT STANDING");
				visible = true;
				fraction = ((ownerVitals != null) ? Mathf.Clamp01(ownerVitals.BleedOutRemaining / 60f) : 0f);
			}
			view.SetDownedBanner(downedBannerAlpha, title, subtitle);
			view.SetDownedBleedBar(fraction, visible);
		}

		private void UpdateNowWatching(bool wanted)
		{
			if (view == null)
			{
				return;
			}
			bool flag = wanted && ownerRagdoll != null && !string.IsNullOrEmpty(ownerRagdoll.SpectateTargetDisplayName);
			nowWatchingAlpha = Mathf.MoveTowards(nowWatchingAlpha, flag ? 1f : 0f, Time.unscaledDeltaTime * 2.6f);
			if (nowWatchingAlpha <= 0.001f)
			{
				view.SetNowWatching(0f, string.Empty, string.Empty);
				return;
			}
			if (flag && nowWatchingAlpha > 0.5f)
			{
				LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
				Keyboard current = Keyboard.current;
				bool flag2 = ((instance != null) ? instance.WasBindingPressedThisFrame(GameBindingAction.MoveLeft) : (current?.aKey.wasPressedThisFrame ?? false));
				bool flag3 = ((instance != null) ? instance.WasBindingPressedThisFrame(GameBindingAction.MoveRight) : (current?.dKey.wasPressedThisFrame ?? false));
				Gamepad current2 = Gamepad.current;
				if (current2 != null)
				{
					float x = current2.leftStick.ReadValue().x;
					int num = ((x <= -0.6f) ? (-1) : ((x >= 0.6f) ? 1 : 0));
					if (num != 0 && num != spectateStickDirection)
					{
						flag2 |= num < 0;
						flag3 |= num > 0;
					}
					spectateStickDirection = ((!(Mathf.Abs(x) < 0.3f)) ? ((num != 0) ? num : spectateStickDirection) : 0);
					flag2 |= current2.dpad.left.wasPressedThisFrame || current2.leftShoulder.wasPressedThisFrame;
					flag3 |= current2.dpad.right.wasPressedThisFrame || current2.rightShoulder.wasPressedThisFrame;
				}
				if (flag2)
				{
					ownerRagdoll.CycleSpectateTarget(-1);
				}
				if (flag3)
				{
					ownerRagdoll.CycleSpectateTarget(1);
				}
			}
			string subtitle = string.Empty;
			if (ownerVitals != null && AnyOtherCrewStanding())
			{
				int num2 = Mathf.CeilToInt(ownerVitals.DeadRespawnRemaining);
				subtitle = $"BACK ON YOUR FEET IN {num2}s";
			}
			view.SetNowWatching(nowWatchingAlpha, (ownerRagdoll != null) ? ownerRagdoll.SpectateTargetDisplayName : string.Empty, subtitle);
		}

		private bool AnyOtherCrewStanding()
		{
			if (Time.unscaledTime < nextCrewStandingRefreshAt)
			{
				return cachedAnyOtherCrewStanding;
			}
			nextCrewStandingRefreshAt = Time.unscaledTime + 0.25f;
			PlayerVitals[] array = UnityEngine.Object.FindObjectsByType<PlayerVitals>(FindObjectsSortMode.None);
			cachedAnyOtherCrewStanding = false;
			foreach (PlayerVitals playerVitals in array)
			{
				if (playerVitals != null && playerVitals != ownerVitals && playerVitals.IsSpawned && !playerVitals.IsDowned)
				{
					cachedAnyOtherCrewStanding = true;
					break;
				}
			}
			return cachedAnyOtherCrewStanding;
		}

		private void UpdateJobSummary()
		{
			if (view == null)
			{
				return;
			}
			if (campaignVanHub != null && campaignVanHub.IsNeedlePartyWipePending)
			{
				summaryStartTime = -1f;
				summaryFadeStartTime = -1f;
				view.SetJobSummaryVisible(0f);
				return;
			}
			if (summaryStartTime < 0f && campaignVanHub != null && campaignVanHub.SecondsSinceRunFailure < 1.0)
			{
				CaptureJobSummary(failed: true);
			}
			if (summaryStartTime < 0f)
			{
				view.SetJobSummaryVisible(0f);
				return;
			}
			float num = Time.unscaledTime - summaryStartTime;
			bool flag = campaignDirector != null && campaignDirector.IsVanTransitionMasked;
			float num2 = (summaryFailed ? 9f : 6f);
			bool flag2 = num >= 0.7f + num2;
			if (((summaryFadeStartTime < 0f) & flag2) && (summaryFailed || !flag))
			{
				summaryFadeStartTime = Time.unscaledTime;
			}
			float jobSummaryVisible;
			if (summaryFadeStartTime >= 0f)
			{
				float num3 = (Time.unscaledTime - summaryFadeStartTime) / 0.9f;
				if (num3 >= 1f)
				{
					summaryStartTime = -1f;
					summaryFadeStartTime = -1f;
					view.SetJobSummaryVisible(0f);
					return;
				}
				jobSummaryVisible = 1f - num3;
			}
			else
			{
				jobSummaryVisible = Mathf.Clamp01(num / 0.7f);
			}
			view.SetJobSummaryVisible(jobSummaryVisible);
			AnimateSummaryElement(num, 0.35f, out var alpha, out var rise);
			view.SetJobSummaryTitle(summaryFailed ? "RUN FAILED" : "JOB COMPLETE", alpha, rise);
			string[] array = new string[5]
			{
				summaryJobLine,
				"SHIFT TIME   " + summaryTimeLine,
				summaryFailed ? "PAYOUT   FORFEITED" : ("PAYOUT   $" + CountUp(summaryPayout, num, 2.1f)),
				"CREW BANK   $" + CountUp(summaryBank, num, 2.7f),
				summaryCrewLine
			};
			for (int i = 0; i < array.Length; i++)
			{
				AnimateSummaryElement(num, 1.05f + (float)i * 0.5f, out var alpha2, out var rise2);
				view.SetJobSummaryRow(i, array[i], alpha2, rise2);
			}
		}

		private static void AnimateSummaryElement(float elapsed, float startAt, out float alpha, out float rise)
		{
			float num = Mathf.Clamp01((elapsed - startAt) / 0.45f);
			rise = (1f - (alpha = 1f - (1f - num) * (1f - num) * (1f - num))) * 30f;
		}

		private static string CountUp(long target, float elapsed, float startAt)
		{
			float num = Mathf.Clamp01((elapsed - startAt) / 0.8f);
			float num2 = 1f - (1f - num) * (1f - num);
			return EconomyDisplay.Money((long)Math.Round((double)target * (double)num2)).ToString();
		}

		private static string FormatSummaryDuration(double seconds)
		{
			seconds = Math.Max(0.0, seconds);
			return $"{(int)(seconds / 60.0)}m {(int)(seconds % 60.0):00}s";
		}

		private static string PrettifySceneName(string sceneName)
		{
			if (string.IsNullOrEmpty(sceneName))
			{
				return "FIELD JOB";
			}
			int num = sceneName.IndexOf('_');
			string text = ((num >= 0 && num < sceneName.Length - 1) ? sceneName.Substring(num + 1) : sceneName);
			StringBuilder stringBuilder = new StringBuilder(text.Length + 8);
			for (int i = 0; i < text.Length; i++)
			{
				char c = text[i];
				if (i > 0 && char.IsUpper(c) && !char.IsUpper(text[i - 1]))
				{
					stringBuilder.Append(' ');
				}
				stringBuilder.Append(char.ToUpperInvariant(c));
			}
			return stringBuilder.ToString();
		}

		private void HandleResult(CampaignLevelResult _)
		{
			RefreshAll(force: true);
		}

		private void HandleSceneChanged(Scene _, Scene destination)
		{
			if (!sceneExitFadePending)
			{
				ClearSceneExitCover();
			}
			spectatorFilmAutoEntered = false;
			bool num = ((campaignDirector != null) ? campaignDirector.IsLobbyScene : string.Equals(destination.name, "Lobby", StringComparison.OrdinalIgnoreCase));
			bool flag = campaign != null && campaign.FindLevelIndexBySceneName(destination.name) >= 0;
			if (num)
			{
				float num2 = (hasPresentedLobbyScene ? 1.25f : 1.75f);
				hasPresentedLobbyScene = true;
				menuCoverUntil = Time.unscaledTime + num2;
				menuRevealAfterRenderedFrame = Time.renderedFrameCount + 2;
				view?.ShowLoadingImmediately();
			}
			else if (flag)
			{
				gameplayRevealNotBefore = Time.unscaledTime + 0.25f;
				ArmGameplayRevealWatchdog();
				gameplayRevealPending = true;
				gameplayRevealWorldReadyAt = -1f;
				gameplayRevealSmoothFrames = 0;
				view?.ShowLoadingImmediately();
			}
			else
			{
				gameplayRevealNotBefore = 0f;
			}
			lastScreen = string.Empty;
			nextReferenceRefresh = 0f;
			ResolvePersistentReferences();
			ResolveSceneReferences();
			ResolveOwnerReferences();
			ApplyVoiceSettings();
			RefreshAll(force: true);
		}

		private bool IsMenuRevealReady()
		{
			Scene activeScene = SceneManager.GetActiveScene();
			if (!activeScene.isLoaded || !string.Equals(activeScene.name, (campaignDirector != null) ? campaignDirector.LobbySceneName : "Lobby", StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
			if (ShaderWarmupGate.ShouldBlockReveal || Time.unscaledTime < menuCoverUntil || Time.renderedFrameCount < menuRevealAfterRenderedFrame)
			{
				return false;
			}
			return true;
		}

		private bool IsGameplayRevealReady()
		{
			if (!IsGameplayWorldReadyForReveal())
			{
				gameplayRevealWorldReadyAt = -1f;
				gameplayRevealSmoothFrames = 0;
				return false;
			}
			SessionRecapCapture.WarmUpPhotoPipelineOnce();
			float unscaledTime = Time.unscaledTime;
			if (gameplayRevealWorldReadyAt < 0f)
			{
				gameplayRevealWorldReadyAt = unscaledTime;
				gameplayRevealSmoothFrames = 0;
			}
			if (gameplayRevealCountedFrame != Time.frameCount)
			{
				gameplayRevealCountedFrame = Time.frameCount;
				gameplayRevealSmoothFrames = ((Time.unscaledDeltaTime < 0.25f) ? (gameplayRevealSmoothFrames + 1) : 0);
			}
            var farmScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (farmScene.name == "NeedleInAHaystack" && RecoveryArt.Ready &&
                (!RecoveryLandscape.PreparedFarm || RecoveryLandscape.PreparedFarm.gameObject.scene != farmScene) &&
                unscaledTime - gameplayRevealWorldReadyAt < 10f)
            {
                gameplayRevealSmoothFrames = 0;
                return false;
            }
            return IsGameplayRevealSettled(gameplayRevealSmoothFrames, unscaledTime - gameplayRevealWorldReadyAt);
		}

		internal static bool IsGameplayRevealSettled(int smoothFrames, float secondsSinceWorldReady)
		{
			if (smoothFrames < GameplayRevealSmoothFramesNeeded)
			{
				return secondsSinceWorldReady >= GameplayRevealMaximumSettleSeconds;
			}
			return true;
		}

		private bool IsGameplayWorldReadyForReveal()
		{
			if (Time.unscaledTime < gameplayRevealNotBefore)
			{
				return false;
			}
			if (levelRuntime == null || levelTimer == null || campaignVanHub == null)
			{
				return false;
			}
			if (campaignDirector != null && (!campaignDirector.IsCurrentSceneReadyForVan || campaignDirector.IsTransitionInProgress || campaignDirector.IsVanTransitionMasked))
			{
				return false;
			}
			if (campaignVanHub.IsTransitionMaskActive)
			{
				return false;
			}
			NetworkManager networkManager = ((session != null) ? session.NetworkManager : NetworkManager.Singleton);
			if (networkManager == null || !networkManager.IsListening)
			{
				return true;
			}
			if (session != null && session.IsLocalSpectatorClient)
			{
				return FilmCameraController.IsActive;
			}
			return networkManager.LocalClient?.PlayerObject != null && ownerPlayer != null && ownerPlayer.ViewCamera && ownerPlayer.ViewCamera.isActiveAndEnabled;
		}

		private void ApplyVoiceSettings()
		{
			LocalGameSettings localGameSettings = settingsService?.Settings;
			if (localGameSettings != null && !(ownerVoice == null))
			{
				ownerVoice.VoiceEnabled = localGameSettings.voiceEnabled;
				ownerVoice.PushToTalkEnabled = localGameSettings.pushToTalk;
				ownerVoice.MicrophoneMuted = localGameSettings.microphoneMuted;
				ownerVoice.InputGain = localGameSettings.inputGain;
				ownerVoice.MicrophoneDevice = localGameSettings.microphoneDevice;
			}
		}

		private void SetLocalPlayerMenuInput(bool active)
		{
			((session != null) ? session.NetworkManager : NetworkManager.Singleton)?.LocalClient?.PlayerObject?.GetComponent<PhysicsPlayerController>()?.SetMenuInputMode(active, suppressOwnerView: false);
		}

		private static void SetCursor(bool visible)
		{
			Cursor.lockState = ((!visible) ? CursorLockMode.Locked : CursorLockMode.None);
			Cursor.visible = visible;
		}

		private static string HumanizeControlPath(string path)
		{
			if (string.IsNullOrWhiteSpace(path))
			{
				return "UNBOUND";
			}
			if (humanizedControlPaths.TryGetValue(path, out var value))
			{
				return value;
			}
			string text;
			try
			{
				text = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice).ToUpperInvariant();
			}
			catch (ArgumentException)
			{
				text = path.ToUpperInvariant();
			}
			if (humanizedControlPaths.Count > 256)
			{
				humanizedControlPaths.Clear();
			}
			humanizedControlPaths[path] = text;
			return text;
		}

		private static string FormatTime(double seconds)
		{
			seconds = Math.Max(0.0, seconds);
			int num = (int)(seconds / 60.0);
			double num2 = seconds - (double)num * 60.0;
			return $"{num:00}:{num2:00.000}";
		}

		private static string FormatTimerCompact(double seconds)
		{
			seconds = Math.Max(0.0, seconds);
			TimeSpan timeSpan = TimeSpan.FromSeconds(Math.Floor(seconds));
			if (timeSpan.Days > 0)
			{
				return $"{timeSpan.Days}d {timeSpan.Hours}h {timeSpan.Minutes}m {timeSpan.Seconds:00}s";
			}
			if (timeSpan.Hours > 0)
			{
				return $"{timeSpan.Hours}h {timeSpan.Minutes}m {timeSpan.Seconds:00}s";
			}
			if (timeSpan.Minutes > 0)
			{
				return $"{timeSpan.Minutes}m {timeSpan.Seconds:00}s";
			}
			return $"{timeSpan.Seconds}s";
		}

		private static string ColoredOnOff(bool value)
		{
			string color = value ? "#72E98C" : "#FF6868";
			string key = value ? "Audience HUD on" : "Audience HUD off";
			string label = GameLocalization.Text(key);
			return $"<color={color}>{(label == key ? OnOff(value) : label)}</color>";
		}

		private static string OnOff(bool value)
		{
			if (!value)
			{
				return "OFF";
			}
			return "ON";
		}

		private static string WindowModeLabel(int value)
		{
			return value switch
			{
				3 => "WINDOWED", 
				0 => "FULLSCREEN", 
				_ => "WINDOWED FULLSCREEN", 
			};
		}

		private static string MicrophoneLabel(string value)
		{
			if (!string.IsNullOrWhiteSpace(value))
			{
				return value;
			}
			return "SYSTEM DEFAULT";
		}

		private static void SyncInput(TMP_InputField input, string value)
		{
			if (input != null && input.text != value)
			{
				input.SetTextWithoutNotify(value ?? string.Empty);
			}
		}
	}
}




