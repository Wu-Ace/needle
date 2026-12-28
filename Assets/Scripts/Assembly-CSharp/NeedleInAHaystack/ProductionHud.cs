using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(1000)]
	[DisallowMultipleComponent]
	public sealed class ProductionHud : MonoBehaviour
	{
		private enum ConnectionPage
		{
			Internet = 0,
			Direct = 1,
			Steam = 2
		}

		private enum MainMenuPage
		{
			Root = 0,
			CreateLobby = 1,
			FindLobby = 2
		}

		private enum SettingsTab
		{
			Graphics = 0,
			Video = 1,
			Sound = 2,
			Keybinds = 3
		}

		private const float CrosshairDotDrawSize = 12f;

		private static readonly Color32 LegendForegroundColor = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue);

		private static readonly Color32 LegendInkColor = new Color32(13, 13, 12, byte.MaxValue);

		[Header("Persistent services")]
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

		[Header("Presentation")]
		[SerializeField]
		private string gameTitle = "NEEDLE IN A HAYSTACK";

		[SerializeField]
		private Color accent = new Color(1f, 0.55f, 0.12f, 1f);

		[SerializeField]
		private Color cyan = new Color(0.18f, 0.84f, 0.92f, 1f);

		[SerializeField]
		private Color panel = new Color(0.045f, 0.065f, 0.075f, 0.96f);

		[SerializeField]
		private Color panelLight = new Color(0.08f, 0.11f, 0.125f, 0.96f);

		private static ProductionHud instance;

		private CampaignLevelRuntime levelRuntime;

		private NetworkLevelTimer levelTimer;

		private IndoorStageDirector indoorStage;

		private OutdoorWorldDirector outdoorWorld;

		private CampaignVanHub campaignVanHub;

		private ProximityVoiceChat ownerVoice;

		private HandheldItemController ownerItems;

		private TwoHandGrabController ownerHands;

		private ConnectionPage connectionPage;

		private MainMenuPage mainMenuPage;

		private SettingsTab settingsTab;

		private int microphoneIndex = -1;

		private string directPortText = "7777";

		private string steamLobbyIdText = string.Empty;

		private string operationStatus = string.Empty;

		private bool networkOperationInProgress;

		private float nextReferenceRefresh;

		private bool wasGameplayScene;

		private bool gameplayMenuInputMode;

		private bool settingsPanelOpen;

		private bool settingsOpenedFromGameplay;

		private LocalGameSettings settingsDraft;

		private string settingsStatus = string.Empty;

		private Vector2 settingsScroll;

		private Vector2 lobbyBrowserScroll;

		private Vector2 vanProductScroll;

		private GameBindingAction? rebindingAction;

		private InputAction rebindCaptureAction;

		private InputActionRebindingExtensions.RebindingOperation rebindOperation;

		private readonly GUIContent legendKeyContent = new GUIContent();

		private readonly CampaignSlotUxState campaignSlotUx = new CampaignSlotUxState();

		private Texture2D whiteTexture;

		private Texture2D panelTexture;

		private Texture2D panelLightTexture;

		private Texture2D accentTexture;

		private Texture2D keycapTexture;

		private Texture2D crosshairTexture;

		private Texture2D mouseLeftTexture;

		private Texture2D mouseRightTexture;

		private Font legendFont;

		private GUIStyle titleStyle;

		private GUIStyle headingStyle;

		private GUIStyle bodyStyle;

		private GUIStyle mutedStyle;

		private GUIStyle buttonStyle;

		private GUIStyle accentButtonStyle;

		private GUIStyle textFieldStyle;

		private GUIStyle panelStyle;

		private GUIStyle timerStyle;

		private GUIStyle toolPromptStyle;

		private GUIStyle smallStyle;

		private GUIStyle legendLabelStyle;

		private GUIStyle keycapStyle;

		private GUIStyle legendSeparatorStyle;

		public static IReadOnlyList<string> RootMainMenuButtonLabels { get; } = Array.AsReadOnly(new string[5] { "New game", "Load game", "Join", "Settings", "Quit" });

		public static IReadOnlyList<string> GameplayControlLegendLabels { get; } = Array.AsReadOnly(new string[8] { "Grab / use", "Interact", "Move", "Jump", "Sprint", "Crouch", "Talk", "Menu" });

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

		private bool IsLobbyScene => !IsGameplayScene;

		private void Reset()
		{
			ResolvePersistentReferences();
		}

		private void Awake()
		{
			base.enabled = false;
			UnityEngine.Object.Destroy(this);
		}

		private void OnEnable()
		{
			SceneManager.activeSceneChanged += HandleActiveSceneChanged;
			if (progressService != null)
			{
				progressService.ProgressChanged += HandleProgressChanged;
			}
		}

		private void OnDisable()
		{
			SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
			if (progressService != null)
			{
				progressService.ProgressChanged -= HandleProgressChanged;
			}
		}

		private void OnDestroy()
		{
			if (instance == this)
			{
				instance = null;
			}
			DestroyTexture(ref whiteTexture);
			DestroyTexture(ref panelTexture);
			DestroyTexture(ref panelLightTexture);
			DestroyTexture(ref accentTexture);
			DestroyTexture(ref keycapTexture);
			DestroyTexture(ref crosshairTexture);
			DestroyTexture(ref mouseLeftTexture);
			DestroyTexture(ref mouseRightTexture);
			if (legendFont != null)
			{
				UnityEngine.Object.Destroy(legendFont);
				legendFont = null;
			}
			CancelInteractiveRebind();
		}

		private void HandleProgressChanged()
		{
		}

		private void Update()
		{
			if (Time.unscaledTime >= nextReferenceRefresh)
			{
				nextReferenceRefresh = Time.unscaledTime + 0.35f;
				ResolvePersistentReferences();
				ResolveSceneReferences();
				ResolveOwnerVoice();
				ResolveOwnerInteraction();
				ApplyVoiceSettings();
			}
			bool isGameplayScene = IsGameplayScene;
			if (isGameplayScene != wasGameplayScene)
			{
				wasGameplayScene = isGameplayScene;
				if (!isGameplayScene)
				{
					settingsService?.SetPauseMenuOpen(open: false);
					ReleaseCursor();
				}
				else if (settingsService == null || !settingsService.IsPauseMenuOpen)
				{
					CaptureCursor();
				}
			}
			Keyboard current = Keyboard.current;
			bool flag = ((settingsService != null) ? settingsService.WasBindingPressedThisFrame(GameBindingAction.Pause) : (current?.escapeKey.wasPressedThisFrame ?? false));
			bool flag2 = campaignVanHub != null && campaignVanHub.IsConsoleOpenLocal;
			if ((isGameplayScene && rebindOperation == null) & flag)
			{
				if (flag2)
				{
					campaignVanHub.CloseLocalConsole();
				}
				else
				{
					TogglePause();
				}
			}
			bool flag3 = settingsService != null && settingsService.IsPauseMenuOpen;
			bool flag4 = (outdoorWorld != null && outdoorWorld.IsCampaignComplete) || (indoorStage != null && indoorStage.IsCampaignComplete);
			bool flag5 = isGameplayScene && (flag3 | flag4 | flag2);
			if (flag5 != gameplayMenuInputMode)
			{
				gameplayMenuInputMode = flag5;
				SetLocalPlayerMenuInput(flag5, suppressOwnerView: false);
				if (flag5)
				{
					ReleaseCursor();
				}
				else if (isGameplayScene)
				{
					CaptureCursor();
				}
			}
			if (!isGameplayScene)
			{
				ReleaseCursor();
			}
		}

		private void OnGUI()
		{
        using var sahurUi = SahurImpactFeedback.OffsetGui();
			GameUiTypography.ApplyLegacySkin();
			if (!ModalCanvasIsolation.IsActive)
			{
				EnsureStyles();
				float num = Mathf.Clamp(Mathf.Min((float)Screen.width / 1600f, (float)Screen.height / 900f), 0.72f, 1.45f);
				Matrix4x4 matrix = GUI.matrix;
				GUI.matrix = Matrix4x4.Scale(new Vector3(num, num, 1f));
				float width = (float)Screen.width / num;
				float height = (float)Screen.height / num;
				if (IsGameplayScene)
				{
					DrawGameplayHud(width, height);
				}
				else if (session != null && session.IsListening)
				{
					DrawConnectionLoading(width, height);
				}
				else
				{
					DrawMainMenu(width, height);
				}
				GUI.matrix = matrix;
			}
		}

		private void DrawMainMenu(float width, float height)
		{
			DrawScreenShade(0.54f, width, height);
			Rect position = new Rect(70f, 65f, 520f, height - 130f);
			GUI.Box(position, GUIContent.none, panelStyle);
			GUILayout.BeginArea(new Rect(position.x + 34f, position.y + 28f, position.width - 68f, position.height - 56f));
			GUILayout.Label(gameTitle, titleStyle);
			GUILayout.Label("Stack smart. Carry together. Fix the impossible.", mutedStyle);
			GUILayout.Space(22f);
			switch (mainMenuPage)
			{
			case MainMenuPage.CreateLobby:
				DrawCreateLobbyPage();
				break;
			case MainMenuPage.FindLobby:
				DrawFindLobbyPage();
				break;
			default:
				DrawRootMainMenuButtons();
				break;
			}
			GUILayout.FlexibleSpace();
			GUILayout.EndArea();
			if (settingsPanelOpen)
			{
				DrawSettingsOverlay(width, height, gameplay: false);
			}
		}

		private void DrawRootMainMenuButtons()
		{
			if (UiButton(RootMainMenuButtonLabels[0], accentButtonStyle, GUILayout.Height(54f)))
			{
				campaignSlotUx.Reset();
				mainMenuPage = MainMenuPage.CreateLobby;
			}
			GUILayout.Space(10f);
			if (UiButton(RootMainMenuButtonLabels[2], buttonStyle, GUILayout.Height(54f)))
			{
				mainMenuPage = MainMenuPage.FindLobby;
				steamLobby?.RefreshPublicLobbies();
			}
			GUILayout.Space(10f);
			if (UiButton(RootMainMenuButtonLabels[3], buttonStyle, GUILayout.Height(54f)))
			{
				OpenSettings(fromGameplay: false);
			}
			GUILayout.Space(10f);
			if (UiButton(RootMainMenuButtonLabels[4], buttonStyle, GUILayout.Height(54f)))
			{
				Application.Quit();
			}
			GUILayout.Space(22f);
			DrawSessionStatus();
		}

		private void DrawCreateLobbyPage()
		{
			GUILayout.Label("CREATE PUBLIC LOBBY", headingStyle);
			GUILayout.Label("Choose the host campaign save before creating a crew.", bodyStyle);
			GUILayout.Space(8f);
			DrawPartySize();
			for (int i = 0; i < 50; i++)
			{
				CampaignSlotSummary campaignSlotSummary = ((progressService != null) ? progressService.GetSlotSummary(i) : default(CampaignSlotSummary));
				bool flag = progressService != null && progressService.SelectedSlotIndex == i;
				if (GUILayout.Button(campaignSlotSummary.Occupied ? string.Format("SLOT {0} — {1} — {2:N0} CREDITS", i + 1, (campaignSlotSummary.CompletedLevelCount >= (campaign?.LevelCount ?? 8)) ? "COMPLETE" : $"JOB {campaignSlotSummary.CurrentLevelIndex + 1:00}", campaignSlotSummary.Money) : $"SLOT {i + 1} — EMPTY", flag ? accentButtonStyle : buttonStyle, GUILayout.Height(38f)))
				{
					campaignSlotUx.CancelReplacement(clearFeedback: true);
					if (progressService == null)
					{
						campaignSlotUx.SetFailure("Campaign save service is unavailable.");
					}
					else if (!progressService.SelectSlot(i))
					{
						campaignSlotUx.SetPersistenceFailure(progressService, $"Could not select campaign slot {i + 1}.");
					}
					else
					{
						campaignSlotUx.SetSuccess($"SLOT {i + 1} SELECTED.");
					}
				}
			}
			int num;
			int num2;
			if (progressService != null)
			{
				num = (progressService.HasSelectedSlot ? 1 : 0);
				if (num != 0)
				{
					num2 = (progressService.SelectedSlotHasRun ? 1 : 0);
					goto IL_01e0;
				}
			}
			else
			{
				num = 0;
			}
			num2 = 0;
			goto IL_01e0;
			IL_01e0:
			bool flag2 = (byte)num2 != 0;
			int num3 = progressService?.SelectedSlotIndex ?? (-1);
			string fallback = ((num == 0) ? "SELECT A SLOT TO CONTINUE" : (flag2 ? "RESUME THIS RUN OR REPLACE IT WITH A NEW RUN" : "EMPTY SLOT — CREATE A NEW RUN"));
			GUILayout.Label(campaignSlotUx.GetVisibleFeedback(progressService, fallback), mutedStyle);
			GUILayout.BeginHorizontal();
			GUI.enabled = (byte)num != 0;
			if (GUILayout.Button((num != 0 && campaignSlotUx.IsReplacementPendingFor(num3)) ? $"CONFIRM ERASE SLOT {num3 + 1} & START OVER" : (flag2 ? "REPLACE WITH NEW RUN" : "NEW RUN"), buttonStyle, GUILayout.Height(38f)))
			{
				bool occupied = progressService.GetSlotSummary(num3).Occupied;
				if (campaignSlotUx.ConfirmOrArmReplacement(num3, occupied))
				{
					if (!progressService.StartNewRun(num3))
					{
						campaignSlotUx.SetPersistenceFailure(progressService, $"Could not create a new run in slot {num3 + 1}.");
					}
					else
					{
						campaignSlotUx.SetSuccess($"NEW RUN CREATED IN SLOT {num3 + 1}.");
					}
				}
			}
			GUI.enabled = flag2;
			if (GUILayout.Button("RESUME", buttonStyle, GUILayout.Height(38f)))
			{
				campaignSlotUx.CancelReplacement(clearFeedback: true);
				if (!progressService.ResumeSlot(num3))
				{
					campaignSlotUx.SetPersistenceFailure(progressService, $"Could not resume campaign slot {num3 + 1}.");
				}
				else
				{
					campaignSlotUx.SetSuccess($"SLOT {num3 + 1} READY TO RESUME.");
				}
			}
			GUI.enabled = true;
			GUILayout.EndHorizontal();
			GUILayout.Label((steamLobby != null) ? steamLobby.StatusMessage : "Steam service unavailable", mutedStyle);
			GUI.enabled = flag2 && CanStartNetworkOperation() && steamLobby != null && steamLobby.IsAvailable && !steamLobby.IsCreatingLobby;
			if (UiButton("CREATE PUBLIC LOBBY", accentButtonStyle, GUILayout.Height(52f)))
			{
				RunNetworkOperationAsync(HostSteamAsync);
			}
			GUI.enabled = true;
			GUILayout.Space(16f);
			GUILayout.Label("ADVANCED / TESTING", smallStyle);
			GUI.enabled = flag2 && CanStartNetworkOperation();
			if (GUILayout.Button("CREATE RELAY LOBBY (UNLISTED)", buttonStyle, GUILayout.Height(42f)))
			{
				RunNetworkOperationAsync(HostRelayAsync);
			}
			GUI.enabled = true;
			GUILayout.Space(10f);
			if (GUILayout.Button("BACK", buttonStyle, GUILayout.Height(42f)))
			{
				campaignSlotUx.Reset();
				mainMenuPage = MainMenuPage.Root;
			}
		}

		private void DrawFindLobbyPage()
		{
			GUILayout.BeginHorizontal();
			GUILayout.Label("PUBLIC LOBBIES", headingStyle);
			GUILayout.FlexibleSpace();
			GUI.enabled = steamLobby != null && steamLobby.IsAvailable && !steamLobby.IsRefreshingPublicLobbies;
			if (GUILayout.Button("REFRESH", buttonStyle, GUILayout.Width(105f), GUILayout.Height(34f)))
			{
				steamLobby.RefreshPublicLobbies();
			}
			GUI.enabled = true;
			GUILayout.EndHorizontal();
			GUILayout.Label((steamLobby != null) ? steamLobby.StatusMessage : "Steam service unavailable", mutedStyle);
			lobbyBrowserScroll = GUILayout.BeginScrollView(lobbyBrowserScroll, GUILayout.Height(235f));
			IReadOnlyList<SteamLobbyBrowserEntry> readOnlyList = steamLobby?.PublicLobbies;
			if (readOnlyList == null || readOnlyList.Count == 0)
			{
				GUILayout.Label("No compatible public crews are currently listed.", bodyStyle);
			}
			else
			{
				for (int i = 0; i < readOnlyList.Count; i++)
				{
					SteamLobbyBrowserEntry steamLobbyBrowserEntry = readOnlyList[i];
					GUILayout.BeginHorizontal();
					GUILayout.Label(string.Format("{0}\n{1}/{2} CREW", GameLocalization.Format("{0}'s Lobby", steamLobbyBrowserEntry.OwnerName), steamLobbyBrowserEntry.MemberCount, steamLobbyBrowserEntry.MemberLimit), bodyStyle, GUILayout.ExpandWidth(expand: true));
					GUI.enabled = CanStartNetworkOperation() && steamLobbyBrowserEntry.MemberCount < steamLobbyBrowserEntry.MemberLimit;
					if (UiButton("JOIN", accentButtonStyle, GUILayout.Width(92f), GUILayout.Height(44f)))
					{
						steamLobby.JoinLobby(steamLobbyBrowserEntry.LobbyId);
					}
					GUI.enabled = true;
					GUILayout.EndHorizontal();
					GUILayout.Space(5f);
				}
			}
			GUILayout.EndScrollView();
			GUILayout.Label("JOIN CODE FALLBACK", smallStyle);
			session.RelayJoinCode = GUILayout.TextField(session.RelayJoinCode, 16, textFieldStyle, GUILayout.Height(36f));
			GUI.enabled = CanStartNetworkOperation() && !string.IsNullOrWhiteSpace(session.RelayJoinCode);
			if (GUILayout.Button("JOIN UNLISTED RELAY LOBBY", buttonStyle, GUILayout.Height(40f)))
			{
				RunNetworkOperationAsync(JoinRelayAsync);
			}
			GUI.enabled = true;
			if (GUILayout.Button("BACK", buttonStyle, GUILayout.Height(40f)))
			{
				mainMenuPage = MainMenuPage.Root;
			}
		}

		private void DrawRelayConnection()
		{
			GUILayout.Label("PLAY OVER THE INTERNET", headingStyle);
			GUILayout.Label("Unity Relay keeps peer-hosted sessions reachable without opening router ports.", bodyStyle);
			GUILayout.Space(14f);
			DrawPartySize();
			GUI.enabled = progressService != null && progressService.SelectedSlotHasRun && CanStartNetworkOperation();
			if (GUILayout.Button("HOST A CREW", accentButtonStyle, GUILayout.Height(52f)))
			{
				RunNetworkOperationAsync(HostRelayAsync);
			}
			GUILayout.Space(18f);
			GUILayout.Label("JOIN CODE", smallStyle);
			session.RelayJoinCode = GUILayout.TextField(session.RelayJoinCode, 16, textFieldStyle, GUILayout.Height(40f));
			GUI.enabled = CanStartNetworkOperation() && !string.IsNullOrWhiteSpace(session.RelayJoinCode);
			if (GUILayout.Button("JOIN CREW", buttonStyle, GUILayout.Height(48f)))
			{
				RunNetworkOperationAsync(JoinRelayAsync);
			}
			GUI.enabled = true;
		}

		private void DrawSteamConnection()
		{
			GUILayout.Label("STEAM FRIENDS", headingStyle);
			GUILayout.Label("Steam invites advertise a Relay-backed peer-hosted session.", bodyStyle);
			GUILayout.Space(14f);
			if (steamLobby == null || steamLobby.SteamAppId == 0)
			{
				GUILayout.Label("Steam is ready to wire once the project App ID is assigned.", mutedStyle);
			}
			else
			{
				GUILayout.Label(steamLobby.StatusMessage, bodyStyle);
			}
			DrawPartySize();
			GUI.enabled = progressService != null && progressService.SelectedSlotHasRun && CanStartNetworkOperation() && steamLobby != null && steamLobby.IsAvailable && !steamLobby.IsCreatingLobby;
			if (GUILayout.Button("HOST + OPEN INVITES", accentButtonStyle, GUILayout.Height(52f)))
			{
				RunNetworkOperationAsync(HostSteamAsync);
			}
			GUI.enabled = steamLobby != null && steamLobby.IsAvailable && CanStartNetworkOperation();
			GUILayout.Space(16f);
			GUILayout.Label("LOBBY ID", smallStyle);
			steamLobbyIdText = GUILayout.TextField(steamLobbyIdText, 24, textFieldStyle, GUILayout.Height(38f));
			if (GUILayout.Button("JOIN STEAM LOBBY", buttonStyle, GUILayout.Height(46f)) && ulong.TryParse(steamLobbyIdText, NumberStyles.None, CultureInfo.InvariantCulture, out var result))
			{
				steamLobby.JoinLobby(result);
			}
			GUI.enabled = true;
		}

		private void DrawConnectionLoading(float width, float height)
		{
			DrawScreenShade(1f, width, height);
			GUI.Label(new Rect(width * 0.5f - 120f, height * 0.5f - 24f, 240f, 48f), "LOADING", headingStyle);
		}

		private void DrawGameplayHud(float width, float height)
		{
			ResolveSceneReferences();
			string text = ((levelTimer != null) ? FormatTime(levelTimer.ElapsedSeconds) : ((outdoorWorld != null) ? FormatTime(outdoorWorld.ElapsedSeconds) : ((indoorStage != null) ? FormatTime(indoorStage.ElapsedSeconds) : "00:00.000")));
			GUI.Label(new Rect(width * 0.5f - 180f, 15f, 360f, 52f), text, timerStyle);
			int num;
			if (settingsService != null)
			{
				num = (settingsService.IsPauseMenuOpen ? 1 : 0);
				if (num != 0)
				{
					goto IL_0110;
				}
			}
			else
			{
				num = 0;
			}
			if ((outdoorWorld == null || !outdoorWorld.IsCampaignComplete) && (indoorStage == null || !indoorStage.IsCampaignComplete))
			{
				DrawCrosshair(width, height);
				DrawControlsLegend(width, height);
				DrawInteractionPrompt(width, height);
			}
			goto IL_0110;
			IL_0110:
			if (num != 0)
			{
				if (settingsPanelOpen)
				{
					DrawSettingsOverlay(width, height, gameplay: true);
				}
				else
				{
					DrawPauseOverlay(width, height);
				}
			}
			else if (campaignVanHub != null && campaignVanHub.IsConsoleOpenLocal)
			{
				DrawVanTerminalOverlay(width, height);
			}
			else if (outdoorWorld != null && outdoorWorld.IsCampaignComplete)
			{
				DrawOutdoorWorldResultsOverlay(width, height);
			}
			else if (indoorStage != null && indoorStage.IsCampaignComplete)
			{
				DrawIndoorResultsOverlay(width, height);
			}
			if (num == 0 && (campaignVanHub == null || !campaignVanHub.IsConsoleOpenLocal) && levelRuntime != null && levelRuntime.HasLocalResult)
			{
				GUI.Label(new Rect(width * 0.5f - 280f, 72f, 560f, 42f), "JOB COMPLETE - RETURN TO THE VAN", headingStyle);
			}
		}

		private void DrawVanTerminalOverlay(float width, float height)
		{
			CampaignVanHub campaignVanHub = this.campaignVanHub;
			if (campaignVanHub == null)
			{
				return;
			}
			DrawScreenShade(0.78f, width, height);
			Rect position = new Rect(width * 0.5f - 520f, 35f, 1040f, height - 70f);
			GUI.Box(position, GUIContent.none, panelStyle);
			GUILayout.BeginArea(new Rect(position.x + 36f, position.y + 26f, position.width - 72f, position.height - 52f));
			GUILayout.Label("VAN SUPPLY TERMINAL", titleStyle);
			GUILayout.BeginHorizontal();
			GUILayout.Label($"SHARED CREW BANK  {campaignVanHub.CrewBank:N0} CREDITS", headingStyle);
			GUILayout.FlexibleSpace();
			GUILayout.Label($"CREW ABOARD  {campaignVanHub.PlayersAboard}/{campaignVanHub.ConnectedPlayers}", mutedStyle);
			GUILayout.EndHorizontal();
			GUILayout.Space(10f);
			IReadOnlyList<CampaignVanShopProduct> products = campaignVanHub.Products;
			vanProductScroll = GUILayout.BeginScrollView(vanProductScroll, GUILayout.ExpandHeight(expand: true));
			int num = products?.Count ?? 0;
			for (int i = 0; i < num; i++)
			{
				CampaignVanProductView productView = campaignVanHub.GetProductView(i);
				string text = ((productView.Price <= 0) ? "FREE" : $"{productView.Price:N0} CR");
				string text2 = ((productView.OwnedUnclaimed > 0) ? $"CLAIM x{productView.OwnedUnclaimed}" : (productView.AlreadyOwned ? "OWNED" : ((productView.Available <= 0) ? "SOLD OUT" : $"x{productView.Available}")));
				GUI.enabled = campaignVanHub.IsConsoleOpenLocal && !campaignVanHub.IsTransitionMaskActive && (productView.OwnedUnclaimed > 0 || (!productView.AlreadyOwned && productView.Available > 0 && productView.CanAfford));
				if (GUILayout.Button(productView.DisplayName.ToUpperInvariant() + "    " + text + "    " + text2, buttonStyle, GUILayout.Height(40f)))
				{
					campaignVanHub.TryRequestPurchaseOwner(productView.ProductId);
				}
			}
			GUI.enabled = true;
			GUILayout.EndScrollView();
			GUILayout.Label(campaignVanHub.IsReadyToDepart ? "REPAIR COMPLETE - BOARD THE WHOLE CREW AND PULL THE VAN LEVER" : "PURCHASED SUPPLIES APPEAR IN THE VAN STAGING RACK", mutedStyle);
			GUILayout.BeginHorizontal();
			GUI.enabled = !campaignVanHub.IsTransitionMaskActive;
			if (GUILayout.Button("CLOSE TERMINAL", buttonStyle, GUILayout.Width(260f), GUILayout.Height(48f)))
			{
				campaignVanHub.CloseLocalConsole();
			}
			GUI.enabled = true;
			GUILayout.EndHorizontal();
			GUILayout.EndArea();
		}

		private void DrawOutdoorWorldResultsOverlay(float width, float height)
		{
			DrawScreenShade(0.68f, width, height);
			Rect position = new Rect(width * 0.5f - 285f, height * 0.5f - 220f, 570f, 440f);
			GUI.Box(position, GUIContent.none, panelStyle);
			GUILayout.BeginArea(new Rect(position.x + 38f, position.y + 32f, position.width - 76f, position.height - 64f));
			GUILayout.Label("ALL TOWERS RESTORED", titleStyle);
			GUILayout.Space(14f);
			GUILayout.Label(FormatTime(outdoorWorld.LastCompletionSeconds), timerStyle);
			GUILayout.Label("THE WHOLE REGION IS BACK ONLINE", headingStyle);
			GUILayout.FlexibleSpace();
			bool flag = (GUI.enabled = session != null && session.IsHost);
			if (GUILayout.Button(flag ? "RESTART EXPEDITION" : "WAITING FOR HOST", accentButtonStyle, GUILayout.Height(52f)) & flag)
			{
				outdoorWorld.TryRestartCampaignAsHost();
			}
			if (GUILayout.Button("RETURN TO LOBBY", buttonStyle, GUILayout.Height(44f)) & flag)
			{
				campaignDirector?.TryReturnToLobby();
			}
			GUI.enabled = true;
			GUILayout.EndArea();
		}

		private void DrawIndoorResultsOverlay(float width, float height)
		{
			DrawScreenShade(0.68f, width, height);
			Rect position = new Rect(width * 0.5f - 275f, height * 0.5f - 220f, 550f, 440f);
			GUI.Box(position, GUIContent.none, panelStyle);
			GUILayout.BeginArea(new Rect(position.x + 38f, position.y + 32f, position.width - 76f, position.height - 64f));
			GUILayout.Label("GRAND STAIRCASE COMPLETE", titleStyle);
			GUILayout.Space(14f);
			GUILayout.Label(FormatTime(indoorStage.LastCompletionSeconds), timerStyle);
			GUILayout.Label("THE WHOLE CREW MADE IT TO THE TOP", headingStyle);
			GUILayout.FlexibleSpace();
			bool flag = (GUI.enabled = session != null && session.IsHost);
			if (GUILayout.Button(flag ? "RESTART FROM LEVEL 1" : "WAITING FOR HOST", accentButtonStyle, GUILayout.Height(52f)) & flag)
			{
				indoorStage.StartAtStageServer(0);
			}
			if (GUILayout.Button("RETURN TO LOBBY", buttonStyle, GUILayout.Height(44f)) & flag)
			{
				campaignDirector?.TryReturnToLobby();
			}
			GUI.enabled = true;
			GUILayout.EndArea();
		}

		private void DrawResultsOverlay(float width, float height)
		{
			DrawScreenShade(0.68f, width, height);
			CampaignLevelResult latestLocalResult = levelRuntime.LatestLocalResult;
			Rect position = new Rect(width * 0.5f - 275f, height * 0.5f - 245f, 550f, 490f);
			GUI.Box(position, GUIContent.none, panelStyle);
			GUILayout.BeginArea(new Rect(position.x + 38f, position.y + 32f, position.width - 76f, position.height - 64f));
			GUILayout.Label((levelRuntime.LevelIndex + 1 >= (campaign?.LevelCount ?? 0)) ? "TOWER NETWORK RESTORED" : "REPAIR COMPLETE", titleStyle);
			GUILayout.Space(14f);
			GUILayout.Label(FormatTime(latestLocalResult.CompletionSeconds), timerStyle);
			GUILayout.Label(latestLocalResult.NewBest ? "NEW PERSONAL BEST" : ("BEST  " + FormatTime(latestLocalResult.BestCompletionSeconds)), latestLocalResult.NewBest ? headingStyle : mutedStyle);
			if (latestLocalResult.UnlockedNextLevel)
			{
				GUILayout.Label("NEXT JOB UNLOCKED", headingStyle);
			}
			GUILayout.FlexibleSpace();
			bool flag = (GUI.enabled = session != null && session.IsHost);
			if (levelRuntime.CanHostContinue && GUILayout.Button("NEXT JOB", accentButtonStyle, GUILayout.Height(52f)))
			{
				levelRuntime.TryLoadNextLevelAsHost();
			}
			if (GUILayout.Button(flag ? "REPLAY JOB" : "WAITING FOR HOST", buttonStyle, GUILayout.Height(44f)) & flag)
			{
				levelRuntime.TryLoadUnlockedLevelAsHost(levelRuntime.LevelIndex);
			}
			if (GUILayout.Button("RETURN TO LOBBY", buttonStyle, GUILayout.Height(44f)) & flag)
			{
				levelRuntime.TryReturnToLobbyAsHost();
			}
			GUI.enabled = true;
			GUILayout.EndArea();
		}

		private void DrawPauseOverlay(float width, float height)
		{
			DrawScreenShade(0.72f, width, height);
			Rect position = new Rect(width * 0.5f - 315f, 45f, 630f, height - 90f);
			GUI.Box(position, GUIContent.none, panelStyle);
			GUILayout.BeginArea(new Rect(position.x + 40f, position.y + 30f, position.width - 80f, position.height - 60f));
			GUILayout.Label("PAUSED", titleStyle);
			GUILayout.Label((session != null && session.IsListening) ? "The crew and physics keep moving online." : "Simulation paused.", mutedStyle);
			GUILayout.Space(12f);
			if (GUILayout.Button("RESUME", accentButtonStyle, GUILayout.Height(48f)))
			{
				ClosePauseAndCapture();
			}
			if (GUILayout.Button("SETTINGS", buttonStyle, GUILayout.Height(44f)))
			{
				OpenSettings(fromGameplay: true);
			}
			GUILayout.FlexibleSpace();
			bool flag = session != null && session.IsHost;
			bool flag2 = ((!(indoorStage != null)) ? ((!(outdoorWorld != null)) ? (levelRuntime != null && levelRuntime.CanHostReset) : (outdoorWorld.CanHostReset && !outdoorWorld.IsCampaignComplete)) : (indoorStage.CanHostReset && !indoorStage.IsCampaignComplete));
			GUI.enabled = flag & flag2;
			if (GUILayout.Button("RESET WHOLE JOB (HOST)", buttonStyle, GUILayout.Height(42f)))
			{
				if (indoorStage != null)
				{
					indoorStage.TryResetActiveStageAsHost();
				}
				else if (outdoorWorld != null)
				{
					outdoorWorld.TryResetActiveTowerAsHost();
				}
				else
				{
					levelRuntime?.TryResetWholeLevelAsHost();
				}
				ClosePauseAndCapture();
			}
			GUI.enabled = flag && campaignDirector != null;
			if (GUILayout.Button("RETURN CREW TO LOBBY", buttonStyle, GUILayout.Height(42f)))
			{
				campaignDirector.TryReturnToLobby();
				settingsService?.SetPauseMenuOpen(open: false);
			}
			GUI.enabled = session != null && session.CanStop;
			if (GUILayout.Button(flag ? "CLOSE SESSION" : "LEAVE SESSION", buttonStyle, GUILayout.Height(42f)))
			{
				settingsService?.SetPauseMenuOpen(open: false);
				steamLobby?.LeaveLobby();
				session.BeginShutdown();
			}
			GUI.enabled = true;
			GUILayout.EndArea();
		}

		private void DrawSettingsOverlay(float width, float height, bool gameplay)
		{
			DrawScreenShade(0.72f, width, height);
			EnsureSettingsDraft();
			Rect position = new Rect(width * 0.5f - 450f, 35f, 900f, height - 70f);
			GUI.Box(position, GUIContent.none, panelStyle);
			GUILayout.BeginArea(new Rect(position.x + 40f, position.y + 30f, position.width - 80f, position.height - 60f));
			GUILayout.Label("SETTINGS", titleStyle);
			GUILayout.BeginHorizontal();
			DrawSettingsTab("GRAPHICS", SettingsTab.Graphics);
			DrawSettingsTab("VIDEO", SettingsTab.Video);
			DrawSettingsTab("SOUND", SettingsTab.Sound);
			DrawSettingsTab("KEYBINDS", SettingsTab.Keybinds);
			GUILayout.EndHorizontal();
			GUILayout.Space(10f);
			settingsScroll = GUILayout.BeginScrollView(settingsScroll, GUILayout.ExpandHeight(expand: true));
			DrawSettingsContents();
			GUILayout.EndScrollView();
			if (!string.IsNullOrWhiteSpace(settingsStatus))
			{
				GUILayout.Label(settingsStatus, settingsStatus.StartsWith("Saved", StringComparison.Ordinal) ? mutedStyle : bodyStyle);
			}
			GUILayout.BeginHorizontal();
			if (UiButton("RESET DEFAULTS", buttonStyle, GUILayout.Height(44f)))
			{
				settingsDraft = new LocalGameSettings();
				settingsService?.PreviewAudioSettings(settingsDraft);
				settingsStatus = "Defaults loaded. Apply or Save and Close to keep them.";
			}
			if (UiButton("REVERT", buttonStyle, GUILayout.Height(44f)))
			{
				settingsService?.RevertSettingsPreview();
				settingsDraft = settingsService?.CreateSettingsDraft() ?? new LocalGameSettings();
				settingsStatus = "Reverted to saved settings.";
			}
			if (UiButton("APPLY", buttonStyle, GUILayout.Height(44f)))
			{
				ApplySettingsDraft(closeAfterSave: false, gameplay);
			}
			if (UiButton("SAVE AND CLOSE", accentButtonStyle, GUILayout.Height(44f)))
			{
				ApplySettingsDraft(closeAfterSave: true, gameplay);
			}
			GUILayout.EndHorizontal();
			if (UiButton("CANCEL", buttonStyle, GUILayout.Height(36f)))
			{
				settingsService?.RevertSettingsPreview();
				CloseSettingsPanel(gameplay);
			}
			GUILayout.EndArea();
		}

		private void DrawSettingsContents()
		{
			LocalGameSettings localGameSettings = settingsDraft;
			if (localGameSettings == null)
			{
				GUILayout.Label("Settings service unavailable.", mutedStyle);
				return;
			}
			switch (settingsTab)
			{
			case SettingsTab.Video:
				DrawVideoSettings(localGameSettings);
				break;
			case SettingsTab.Sound:
				DrawSoundSettings(localGameSettings);
				break;
			case SettingsTab.Keybinds:
				DrawKeybindSettings(localGameSettings);
				break;
			default:
				DrawGraphicsSettings(localGameSettings);
				break;
			}
		}

		private void DrawMicrophoneSelector(LocalGameSettings settings)
		{
			string[] availableMicrophones = ProximityVoiceChat.AvailableMicrophones;
			string text = (string.IsNullOrWhiteSpace(settings.microphoneDevice) ? "SYSTEM DEFAULT" : settings.microphoneDevice);
			GUILayout.BeginHorizontal();
			GUILayout.Label("INPUT  " + text, smallStyle, GUILayout.ExpandWidth(expand: true));
			GUI.enabled = availableMicrophones != null && availableMicrophones.Length != 0;
			if (GUILayout.Button("NEXT", buttonStyle, GUILayout.Width(86f), GUILayout.Height(30f)))
			{
				microphoneIndex = FindMicrophoneIndex(availableMicrophones, settings.microphoneDevice);
				microphoneIndex = (microphoneIndex + 1) % (availableMicrophones.Length + 1);
				string microphoneDevice = ((microphoneIndex == availableMicrophones.Length) ? string.Empty : availableMicrophones[microphoneIndex]);
				settings.microphoneDevice = microphoneDevice;
			}
			GUI.enabled = true;
			GUILayout.EndHorizontal();
			if (ownerVoice != null)
			{
				GUILayout.Label(ownerVoice.StatusMessage, mutedStyle);
			}
		}

		private void DrawGraphicsSettings(LocalGameSettings settings)
		{
			GUILayout.Label("QUALITY", headingStyle);
			int num = DrawChoice("QUALITY PRESET", Mathf.Clamp(settings.qualityPreset, 0, 2), Array.ConvertAll(GraphicsQualityPresets.Names, GameLocalization.Text));
			if (num != settings.qualityPreset)
			{
				GraphicsQualityPresets.Apply(settings, num);
			}
			settings.renderScale = DrawSlider("RENDER SCALE", settings.renderScale, 0.5f, 1f, "0.00");
			settings.shadowsEnabled = GUILayout.Toggle(settings.shadowsEnabled, " ENABLE SHADOWS", bodyStyle);
			settings.shadowResolution = DrawChoice("SHADOW RESOLUTION", settings.shadowResolution, new string[4] { "Low", "Medium", "High", "Very High" });
			settings.textureQuality = DrawChoice("TEXTURE QUALITY", settings.textureQuality, new string[4] { "Full", "Half", "Quarter", "Eighth" });
			int b = Array.IndexOf(new int[4] { 0, 2, 4, 8 }, settings.antiAliasing);
			b = DrawChoice("ANTI-ALIASING", Mathf.Max(0, b), new string[4] { "Off", "2x", "4x", "8x" });
			settings.antiAliasing = (new int[4] { 0, 2, 4, 8 })[b];
			GUILayout.Space(14f);
			GUILayout.Label("POST-PROCESSING", headingStyle);
			settings.postProcessing = true;
			bool num2 = GUI.enabled;
			GUI.enabled = num2 && settings.postProcessing;
			settings.bloom = GUILayout.Toggle(settings.bloom, " BLOOM", bodyStyle);
			settings.motionBlur = GUILayout.Toggle(settings.motionBlur, " MOTION BLUR", bodyStyle);
			GUI.enabled = num2;
			GUILayout.Label("Motion blur defaults to off for clearer first-person movement.", mutedStyle);
		}

		private void DrawVideoSettings(LocalGameSettings settings)
		{
			GUILayout.Label("DISPLAY", headingStyle);
			DrawResolutionChoice(settings);
			int[] array = new int[3] { 1, 0, 3 };
			string[] choices = new string[3] { "Borderless Fullscreen", "Exclusive Fullscreen", "Windowed" };
			int b = Array.IndexOf(array, settings.windowMode);
			b = DrawChoice("WINDOW MODE", Mathf.Max(0, b), choices);
			settings.windowMode = array[b];
			settings.fullscreen = settings.windowMode != 3;
			settings.vSyncCount = DrawChoice("V-SYNC", Mathf.Clamp(settings.vSyncCount, 0, 2), new string[3] { "Off", "Every Refresh", "Every 2 Refreshes" });
			int[] array2 = new int[9] { -1, 30, 60, 90, 120, 144, 165, 240, 360 };
			string[] choices2 = new string[9] { "Unlimited", "30", "60", "90", "120", "144", "165", "240", "360" };
			int b2 = Array.IndexOf(array2, settings.targetFrameRate);
			b2 = DrawChoice("FRAME CAP", Mathf.Max(0, b2), choices2);
			settings.targetFrameRate = array2[b2];
			settings.brightness = DrawSlider("BRIGHTNESS", settings.brightness, 0.5f, 1.5f, "0.00");
			GUILayout.Space(14f);
			GUILayout.Label("CAMERA", headingStyle);
			settings.fieldOfView = DrawSlider("FIELD OF VIEW", settings.fieldOfView, 55f, 110f, "0");
			settings.mouseSensitivity = DrawSlider("MOUSE SENSITIVITY", settings.mouseSensitivity, 0.01f, 0.3f, "0.000");
			settings.invertLookY = GUILayout.Toggle(settings.invertLookY, " INVERT VERTICAL LOOK", bodyStyle);
		}

		private void DrawSoundSettings(LocalGameSettings settings)
		{
			GUILayout.Label("VOLUME", headingStyle);
			float master = settings.masterVolume;
			float music = settings.musicVolume;
			float sfx = settings.sfxVolume;
			settings.masterVolume = DrawPercentSlider("MASTER", settings.masterVolume);
			settings.musicVolume = DrawPercentSlider("MUSIC", settings.musicVolume);
			settings.sfxVolume = DrawPercentSlider("SOUND EFFECTS", settings.sfxVolume);
			if (master != settings.masterVolume || music != settings.musicVolume || sfx != settings.sfxVolume)
			{
				settingsService?.PreviewAudioSettings(settings);
			}
			settings.voiceVolume = DrawPercentSlider("VOICE CHAT", settings.voiceVolume);
			settings.outputVolume = settings.voiceVolume;
			GUILayout.Space(14f);
			GUILayout.Label("PROXIMITY VOICE", headingStyle);
			settings.voiceEnabled = GUILayout.Toggle(settings.voiceEnabled, " ENABLE VOICE CHAT", bodyStyle);
			settings.pushToTalk = GUILayout.Toggle(settings.pushToTalk, " PUSH TO TALK", bodyStyle);
			settings.microphoneMuted = GUILayout.Toggle(settings.microphoneMuted, " MUTE MY MICROPHONE", bodyStyle);
			settings.inputGain = DrawSlider("MICROPHONE GAIN", settings.inputGain, 0f, 2f, "0.00");
			DrawMicrophoneSelector(settings);
			GUILayout.Space(8f);
			DrawRemoteSpeakerMutes();
		}

		private void DrawKeybindSettings(LocalGameSettings settings)
		{
			GUILayout.Label("KEYBOARD & MOUSE", headingStyle);
			GUILayout.Label("Select a binding, then press a keyboard key or mouse button. Escape cancels.", mutedStyle);
			DrawKeybindRow(settings, GameBindingAction.MoveForward, "MOVE FORWARD");
			DrawKeybindRow(settings, GameBindingAction.MoveBackward, "MOVE BACKWARD");
			DrawKeybindRow(settings, GameBindingAction.MoveLeft, "MOVE LEFT");
			DrawKeybindRow(settings, GameBindingAction.MoveRight, "MOVE RIGHT");
			DrawKeybindRow(settings, GameBindingAction.Sprint, "SPRINT");
			DrawKeybindRow(settings, GameBindingAction.Jump, "JUMP");
			DrawKeybindRow(settings, GameBindingAction.Crouch, "CROUCH");
			DrawKeybindRow(settings, GameBindingAction.Interact, "INTERACT / INSTALL");
			DrawKeybindRow(settings, GameBindingAction.Configure, "CONFIGURE");
			DrawKeybindRow(settings, GameBindingAction.LeftGrab, "LEFT GRAB");
			DrawKeybindRow(settings, GameBindingAction.RightGrab, "RIGHT GRAB");
			DrawKeybindRow(settings, GameBindingAction.PushToTalk, "PUSH TO TALK");
			DrawKeybindRow(settings, GameBindingAction.Pause, "PAUSE");
			GUILayout.Space(8f);
			if (GUILayout.Button("RESET KEYBINDS", buttonStyle, GUILayout.Height(40f)))
			{
				CancelInteractiveRebind();
				settings.keyBindings = LocalGameKeyBindings.CreateDefaults();
				settingsStatus = "Keybind defaults restored.";
			}
		}

		private void DrawKeybindRow(LocalGameSettings settings, GameBindingAction action, string label)
		{
			GUILayout.BeginHorizontal();
			GUILayout.Label(label, smallStyle, GUILayout.Width(260f));
			if (GUILayout.Button((rebindingAction == action) ? "PRESS A KEY..." : HumanizeControlPath(settings.keyBindings.Get(action)), (rebindingAction == action) ? accentButtonStyle : buttonStyle, GUILayout.Height(36f), GUILayout.ExpandWidth(expand: true)))
			{
				BeginInteractiveRebind(action);
			}
			GUILayout.EndHorizontal();
		}

		private int DrawChoice(string label, int selected, string[] choices)
		{
			if (choices == null || choices.Length == 0)
			{
				return 0;
			}
			selected = Mathf.Clamp(selected, 0, choices.Length - 1);
			GUILayout.BeginHorizontal();
			GUILayout.Label(label, smallStyle, GUILayout.Width(230f));
			if (GUILayout.Button("<", buttonStyle, GUILayout.Width(42f), GUILayout.Height(32f)))
			{
				selected = (selected - 1 + choices.Length) % choices.Length;
			}
			GUILayout.Label(choices[selected], bodyStyle, GUILayout.ExpandWidth(expand: true));
			if (GUILayout.Button(">", buttonStyle, GUILayout.Width(42f), GUILayout.Height(32f)))
			{
				selected = (selected + 1) % choices.Length;
			}
			GUILayout.EndHorizontal();
			return selected;
		}

		private void DrawResolutionChoice(LocalGameSettings settings)
		{
			Resolution[] resolutions = Screen.resolutions;
			if (resolutions == null || resolutions.Length == 0)
			{
				GUILayout.Label($"RESOLUTION  {settings.resolutionWidth} x {settings.resolutionHeight}", bodyStyle);
				return;
			}
			int num = 0;
			for (int i = 0; i < resolutions.Length; i++)
			{
				if (resolutions[i].width == settings.resolutionWidth && resolutions[i].height == settings.resolutionHeight)
				{
					num = i;
				}
			}
			GUILayout.BeginHorizontal();
			GUILayout.Label("RESOLUTION", smallStyle, GUILayout.Width(230f));
			if (GUILayout.Button("<", buttonStyle, GUILayout.Width(42f), GUILayout.Height(32f)))
			{
				num = (num - 1 + resolutions.Length) % resolutions.Length;
			}
			GUILayout.Label($"{resolutions[num].width} x {resolutions[num].height}", bodyStyle, GUILayout.ExpandWidth(expand: true));
			if (GUILayout.Button(">", buttonStyle, GUILayout.Width(42f), GUILayout.Height(32f)))
			{
				num = (num + 1) % resolutions.Length;
			}
			GUILayout.EndHorizontal();
			settings.resolutionWidth = resolutions[num].width;
			settings.resolutionHeight = resolutions[num].height;
		}

		private void DrawRemoteSpeakerMutes()
		{
			ProximityVoiceChat[] array = UnityEngine.Object.FindObjectsByType<ProximityVoiceChat>(FindObjectsSortMode.None);
			int num = 0;
			foreach (ProximityVoiceChat proximityVoiceChat in array)
			{
				if (!(proximityVoiceChat == null) && !proximityVoiceChat.IsOwner)
				{
					num++;
					bool flag = GUILayout.Toggle(proximityVoiceChat.LocallyMuted, $" MUTE CREW MEMBER {proximityVoiceChat.SpeakerClientId}", bodyStyle);
					if (flag != proximityVoiceChat.LocallyMuted)
					{
						proximityVoiceChat.LocallyMuted = flag;
					}
				}
			}
			if (num == 0)
			{
				GUILayout.Label("No remote crew members to mute.", mutedStyle);
			}
		}

		private float DrawSlider(string label, float value, float minimum, float maximum, string format)
		{
			GUILayout.BeginHorizontal();
			GUILayout.Label(label, smallStyle, GUILayout.Width(185f));
			float result = GUILayout.HorizontalSlider(value, minimum, maximum, GUILayout.ExpandWidth(expand: true));
			GUILayout.Label(result.ToString(format, CultureInfo.InvariantCulture), smallStyle, GUILayout.Width(58f));
			GUILayout.EndHorizontal();
			return result;
		}

		private float DrawPercentSlider(string label, float normalized)
		{
			GUILayout.BeginHorizontal();
			GUILayout.Label(label, smallStyle, GUILayout.Width(185f));
			float num = GUILayout.HorizontalSlider(Mathf.Clamp01(normalized) * 100f, 0f, 100f, GUILayout.ExpandWidth(expand: true));
			GUILayout.Label($"{Mathf.RoundToInt(num)}%", smallStyle, GUILayout.Width(58f));
			GUILayout.EndHorizontal();
			return Mathf.Clamp01(num / 100f);
		}

		private static bool UiButton(string label, GUIStyle style, params GUILayoutOption[] options)
		{
			return GUILayout.Button(UiTitleCase.Format(label), style, options);
		}

		private void DrawSettingsTab(string label, SettingsTab tab)
		{
			if (UiButton(label, (settingsTab == tab) ? accentButtonStyle : buttonStyle, GUILayout.Height(38f)))
			{
				settingsTab = tab;
				settingsScroll = Vector2.zero;
				CancelInteractiveRebind();
			}
		}

		private void OpenSettings(bool fromGameplay)
		{
			settingsOpenedFromGameplay = fromGameplay;
			settingsPanelOpen = true;
			settingsStatus = string.Empty;
			settingsDraft = settingsService?.CreateSettingsDraft() ?? new LocalGameSettings();
			settingsService?.SetPauseMenuOpen(open: true);
			if (fromGameplay)
			{
				SetLocalPlayerMenuInput(active: true, suppressOwnerView: false);
				ReleaseCursor();
			}
		}

		private void EnsureSettingsDraft()
		{
			if (settingsDraft == null)
			{
				settingsDraft = settingsService?.CreateSettingsDraft() ?? new LocalGameSettings();
			}
		}

		private void ApplySettingsDraft(bool closeAfterSave, bool gameplay)
		{
			CancelInteractiveRebind();
			if (settingsService == null)
			{
				settingsStatus = "Settings service unavailable.";
				return;
			}
			if (!settingsService.TryCommitSettings(settingsDraft, out var error))
			{
				settingsStatus = (string.IsNullOrWhiteSpace(error) ? "Settings could not be saved." : error);
				return;
			}
			settingsDraft = settingsService.CreateSettingsDraft();
			settingsStatus = "Saved and applied.";
			ApplyVoiceSettings();
			if (closeAfterSave)
			{
				CloseSettingsPanel(gameplay);
			}
		}

		private void CloseSettingsPanel(bool gameplay)
		{
			CancelInteractiveRebind();
			settingsPanelOpen = false;
			settingsDraft = null;
			settingsStatus = string.Empty;
			bool num = !gameplay && !settingsOpenedFromGameplay;
			settingsOpenedFromGameplay = false;
			if (num)
			{
				settingsService?.SetPauseMenuOpen(open: false);
			}
		}

		private void BeginInteractiveRebind(GameBindingAction action)
		{
			EnsureSettingsDraft();
			CancelInteractiveRebind();
			rebindingAction = action;
			rebindCaptureAction = new InputAction($"Capture {action}", InputActionType.Button);
			rebindCaptureAction.AddBinding(settingsDraft.keyBindings.Get(action));
			rebindOperation = rebindCaptureAction.PerformInteractiveRebinding(0).WithControlsExcluding("<Pointer>/position").WithControlsExcluding("<Pointer>/delta")
				.WithControlsExcluding("<Mouse>/scroll")
				.WithCancelingThrough("<Keyboard>/escape")
				.OnCancel((InputActionRebindingExtensions.RebindingOperation _) =>
				{
					CompleteInteractiveRebind(null);
				})
				.OnComplete((InputActionRebindingExtensions.RebindingOperation operation) =>
				{
					CompleteInteractiveRebind(operation.selectedControl?.path);
				});
			settingsStatus = $"Waiting for a new {action} binding...";
			rebindOperation.Start();
		}

		private void CompleteInteractiveRebind(string selectedPath)
		{
			GameBindingAction? gameBindingAction = rebindingAction;
			InputActionRebindingExtensions.RebindingOperation rebindingOperation = rebindOperation;
			InputAction inputAction = rebindCaptureAction;
			rebindingAction = null;
			rebindOperation = null;
			rebindCaptureAction = null;
			rebindingOperation?.Dispose();
			inputAction?.Dispose();
			GameBindingAction conflictingAction;
			if (!gameBindingAction.HasValue || string.IsNullOrWhiteSpace(selectedPath))
			{
				settingsStatus = "Rebinding cancelled.";
			}
			else if (!settingsDraft.keyBindings.TrySetUnique(gameBindingAction.Value, selectedPath, out conflictingAction))
			{
				settingsStatus = $"That input is already assigned to {conflictingAction}. Choose another input.";
			}
			else
			{
				settingsStatus = $"{gameBindingAction.Value} set to {HumanizeControlPath(selectedPath)}.";
			}
		}

		private void CancelInteractiveRebind()
		{
			if (rebindOperation == null)
			{
				rebindingAction = null;
				rebindCaptureAction?.Dispose();
				rebindCaptureAction = null;
				return;
			}
			InputActionRebindingExtensions.RebindingOperation rebindingOperation = rebindOperation;
			rebindOperation = null;
			rebindingAction = null;
			rebindingOperation.Cancel();
			rebindingOperation.Dispose();
			rebindCaptureAction?.Dispose();
			rebindCaptureAction = null;
		}

		private static string HumanizeControlPath(string controlPath)
		{
			if (string.IsNullOrWhiteSpace(controlPath))
			{
				return "UNBOUND";
			}
			try
			{
				return InputControlPath.ToHumanReadableString(controlPath, InputControlPath.HumanReadableStringOptions.OmitDevice).ToUpperInvariant();
			}
			catch (ArgumentException)
			{
				return controlPath.ToUpperInvariant();
			}
		}

		private string BindingLabel(GameBindingAction action)
		{
			return HumanizeControlPath((settingsService != null) ? settingsService.GetBindingPath(action) : LocalGameKeyBindings.CreateDefaults().Get(action));
		}

		private void DrawPartySize()
		{
			GUILayout.BeginHorizontal();
			GUILayout.Label("MAX CREW", smallStyle, GUILayout.Width(120f));
			for (int i = 1; i <= 6; i++)
			{
				if (GUILayout.Button(i.ToString(CultureInfo.InvariantCulture), (session.MaxPlayers == i) ? accentButtonStyle : buttonStyle, GUILayout.Width(44f), GUILayout.Height(34f)))
				{
					session.MaxPlayers = i;
				}
			}
			GUILayout.EndHorizontal();
			GUILayout.Space(10f);
		}

		private void DrawSessionStatus()
		{
			GUILayout.Label((!string.IsNullOrWhiteSpace(operationStatus)) ? operationStatus : ((session != null) ? session.StatusMessage : "Network unavailable"), mutedStyle);
			if (session != null && !string.IsNullOrWhiteSpace(session.LastError))
			{
				GUILayout.Label(session.LastError, bodyStyle);
			}
		}

		private void DrawTab(string label, ConnectionPage page)
		{
			if (GUILayout.Button(label, (connectionPage == page) ? accentButtonStyle : buttonStyle, GUILayout.Height(38f)))
			{
				connectionPage = page;
			}
		}

		private void DrawCrosshair(float width, float height)
		{
			Color color = GUI.color;
			GUI.color = Color.white;
			GUI.DrawTexture(new Rect(width * 0.5f - 6f, height * 0.5f - 6f, 12f, 12f), crosshairTexture, ScaleMode.StretchToFill, alphaBlend: true);
			GUI.color = color;
		}

		private void DrawInteractionPrompt(float width, float height)
		{
			string text = ((ownerItems != null) ? ownerItems.ContextPrompt : string.Empty);
			if (string.IsNullOrWhiteSpace(text) && HaystackDirector.TryGetLocalEquippedToolPrompt(out var prompt))
			{
				text = prompt;
			}
			if (string.IsNullOrWhiteSpace(text) && indoorStage != null)
			{
				text = indoorStage.CurrentHudPrompt;
			}
			float num = height * 0.66f;
			if (!string.IsNullOrWhiteSpace(text))
			{
				Color textColor = toolPromptStyle.normal.textColor;
				toolPromptStyle.normal.textColor = new Color(0f, 0f, 0f, 0.78f);
				GUI.Label(new Rect(width * 0.5f - 361f, num + 2f, 722f, 32f), text, toolPromptStyle);
				toolPromptStyle.normal.textColor = Color.white;
				GUI.Label(new Rect(width * 0.5f - 360f, num, 720f, 32f), text, toolPromptStyle);
				toolPromptStyle.normal.textColor = textColor;
			}
		}

		private Rect DrawControlsLegend(float width, float height)
		{
			float num = 30f + 27f * (float)GameplayControlLegendLabels.Count;
			Rect rect = new Rect(width - 326f - 18f, height - num - 18f, 326f, num);
			DrawLegendRow(rect, 0, GameplayControlLegendLabels[0], BindingKeyLabel(GameBindingAction.LeftGrab), BindingKeyLabel(GameBindingAction.RightGrab), null, null, useAmpersand: true);
			DrawLegendRow(rect, 1, GameplayControlLegendLabels[1], BindingKeyLabel(GameBindingAction.Interact));
			DrawLegendRow(rect, 2, GameplayControlLegendLabels[2], BindingKeyLabel(GameBindingAction.MoveForward), BindingKeyLabel(GameBindingAction.MoveLeft), BindingKeyLabel(GameBindingAction.MoveBackward), BindingKeyLabel(GameBindingAction.MoveRight));
			DrawLegendRow(rect, 3, GameplayControlLegendLabels[3], BindingKeyLabel(GameBindingAction.Jump));
			DrawLegendRow(rect, 4, GameplayControlLegendLabels[4], BindingKeyLabel(GameBindingAction.Sprint));
			DrawLegendRow(rect, 5, GameplayControlLegendLabels[5], BindingKeyLabel(GameBindingAction.Crouch));
			DrawLegendRow(rect, 6, GameplayControlLegendLabels[6], BindingKeyLabel(GameBindingAction.PushToTalk));
			DrawLegendRow(rect, 7, GameplayControlLegendLabels[7], BindingKeyLabel(GameBindingAction.Pause));
			return rect;
		}

		private void DrawLegendRow(Rect card, int row, string label, string firstKey, string secondKey = null, string thirdKey = null, string fourthKey = null, bool useAmpersand = false)
		{
			float y = card.y + 15f + (float)row * 27f;
			GUI.Label(new Rect(card.x + 10f, y, 142f, 27f), label, legendLabelStyle);
			float right = card.xMax - 12f;
			if (!string.IsNullOrEmpty(fourthKey))
			{
				right = DrawLegendKey(fourthKey, right, y, 27f);
				right = DrawLegendSeparator(right, y, 27f, useAmpersand);
			}
			if (!string.IsNullOrEmpty(thirdKey))
			{
				right = DrawLegendKey(thirdKey, right, y, 27f);
				right = DrawLegendSeparator(right, y, 27f, useAmpersand);
			}
			if (!string.IsNullOrEmpty(secondKey))
			{
				right = DrawLegendKey(secondKey, right, y, 27f);
				right = DrawLegendSeparator(right, y, 27f, useAmpersand);
			}
			DrawLegendKey(firstKey, right, y, 27f);
		}

		private float DrawLegendKey(string key, float right, float y, float rowHeight)
		{
			Texture2D texture2D = (string.Equals(key, "LMB", StringComparison.Ordinal) ? mouseLeftTexture : (string.Equals(key, "RMB", StringComparison.Ordinal) ? mouseRightTexture : null));
			if (texture2D != null)
			{
				Rect position = new Rect(right - 22f, y + 1f, 22f, rowHeight - 2f);
				GUI.DrawTexture(position, texture2D, ScaleMode.ScaleToFit, alphaBlend: true);
				return position.x;
			}
			legendKeyContent.text = (string.IsNullOrWhiteSpace(key) ? "?" : key);
			float num = Mathf.Clamp(keycapStyle.CalcSize(legendKeyContent).x + 5f, 27f, 88f);
			Rect position2 = new Rect(right - num, y + 2.5f, num, rowHeight - 5f);
			GUI.Label(position2, legendKeyContent, keycapStyle);
			return position2.x;
		}

		private float DrawLegendSeparator(float left, float y, float rowHeight, bool ampersand)
		{
			if (!ampersand)
			{
				return left - 3f;
			}
			GUI.Label(new Rect(left - 15f, y, 15f, rowHeight), "&", legendSeparatorStyle);
			return left - 15f;
		}

		private string BindingKeyLabel(GameBindingAction action)
		{
			return CompactControlPath((settingsService != null) ? settingsService.GetBindingPath(action) : LocalGameKeyBindings.CreateDefaults().Get(action));
		}

		private static string CompactControlPath(string controlPath)
		{
			if (string.IsNullOrWhiteSpace(controlPath))
			{
				return "?";
			}
			int num = controlPath.LastIndexOf('/');
			string text = ((num >= 0) ? controlPath.Substring(num + 1) : controlPath).Trim();
			switch (text.ToLowerInvariant())
			{
			case "leftbutton":
				return "LMB";
			case "rightbutton":
				return "RMB";
			case "middlebutton":
				return "MMB";
			case "leftshift":
			case "rightshift":
				return "SHIFT";
			case "leftctrl":
			case "rightctrl":
				return "CTRL";
			case "leftalt":
			case "rightalt":
				return "ALT";
			case "space":
				return "SPACE";
			case "escape":
				return "ESC";
			case "backspace":
				return "BKSP";
			case "enter":
			case "numpadenter":
				return "ENTER";
			default:
			{
				if (text.Length == 1)
				{
					return text.ToUpperInvariant();
				}
				if (text.StartsWith("digit", StringComparison.OrdinalIgnoreCase) && text.Length == 6)
				{
					return text.Substring(5, 1);
				}
				string text2 = HumanizeControlPath(controlPath).Replace("LEFT ", string.Empty).Replace("RIGHT ", string.Empty).Replace(" BUTTON", string.Empty);
				if (text2.Length > 10)
				{
					return text2.Substring(0, 10);
				}
				return text2;
			}
			}
		}

		private void DrawScreenShade(float alpha, float width, float height)
		{
			Color color = GUI.color;
			GUI.color = new Color(0.01f, 0.018f, 0.022f, alpha);
			GUI.DrawTexture(new Rect(0f, 0f, width, height), whiteTexture);
			GUI.color = color;
		}

		private async Task HostRelayAsync()
		{
			if (!(progressService == null) && progressService.SelectedSlotHasRun)
			{
				await session.HostRelayAsync();
			}
		}

		private async Task JoinRelayAsync()
		{
			await session.JoinRelayByCodeAsync(session.RelayJoinCode);
		}

		private async Task HostSteamAsync()
		{
			if (!(progressService == null) && progressService.SelectedSlotHasRun)
			{
				await session.HostRelayAsync();
				if (session.IsHost && steamLobby != null)
				{
					steamLobby.CreatePublicForCurrentSession();
				}
			}
		}

		private async Task RunNetworkOperationAsync(Func<Task> operation)
		{
			if (networkOperationInProgress || operation == null)
			{
				return;
			}
			networkOperationInProgress = true;
			operationStatus = "WORKING...";
			try
			{
				await operation();
				operationStatus = string.Empty;
			}
			catch (Exception ex)
			{
				operationStatus = ex.Message;
				Debug.LogException(ex, this);
			}
			finally
			{
				networkOperationInProgress = false;
			}
		}

		private bool CanStartNetworkOperation()
		{
			if (session != null && session.CanStart)
			{
				return !networkOperationInProgress;
			}
			return false;
		}

		private void TogglePause()
		{
			if (settingsService == null)
			{
				ReleaseCursor();
				return;
			}
			if (settingsPanelOpen)
			{
				settingsService.RevertSettingsPreview();
				CloseSettingsPanel(gameplay: true);
				return;
			}
			bool flag = !settingsService.IsPauseMenuOpen;
			settingsService.SetPauseMenuOpen(flag);
			bool flag2 = flag || (campaignVanHub != null && campaignVanHub.IsConsoleOpenLocal) || (outdoorWorld != null && outdoorWorld.IsCampaignComplete) || (indoorStage != null && indoorStage.IsCampaignComplete);
			SetLocalPlayerMenuInput(flag2, suppressOwnerView: false);
			if (flag2)
			{
				ReleaseCursor();
			}
			else
			{
				CaptureCursor();
			}
		}

		private void ClosePauseAndCapture()
		{
			settingsPanelOpen = false;
			settingsDraft = null;
			CancelInteractiveRebind();
			settingsService?.SetPauseMenuOpen(open: false);
			bool flag = (gameplayMenuInputMode = (campaignVanHub != null && campaignVanHub.IsConsoleOpenLocal) || (outdoorWorld != null && outdoorWorld.IsCampaignComplete) || (indoorStage != null && indoorStage.IsCampaignComplete));
			SetLocalPlayerMenuInput(flag, suppressOwnerView: false);
			if (flag)
			{
				ReleaseCursor();
			}
			else
			{
				CaptureCursor();
			}
		}

		private void ResolvePersistentReferences()
		{
			if (session == null)
			{
				session = GetComponent<GameNetworkSession>();
			}
			if (session == null)
			{
				session = UnityEngine.Object.FindFirstObjectByType<GameNetworkSession>();
			}
			if (campaignDirector == null)
			{
				campaignDirector = CampaignSessionDirector.Instance;
			}
			if (campaign == null && campaignDirector != null)
			{
				campaign = campaignDirector.Campaign;
			}
			if (progressService == null)
			{
				progressService = CampaignProgressService.Instance;
			}
			if (settingsService == null)
			{
				settingsService = LocalPauseSettingsService.Instance;
			}
			if (steamLobby == null)
			{
				steamLobby = GetComponent<SteamLobbySessionAdapter>();
			}
			if (steamLobby == null)
			{
				steamLobby = UnityEngine.Object.FindFirstObjectByType<SteamLobbySessionAdapter>();
			}
		}

		private void ResolveSceneReferences()
		{
			if (levelRuntime == null)
			{
				levelRuntime = UnityEngine.Object.FindFirstObjectByType<CampaignLevelRuntime>();
			}
			if (levelTimer == null)
			{
				levelTimer = UnityEngine.Object.FindFirstObjectByType<NetworkLevelTimer>();
			}
			if (outdoorWorld == null)
			{
				outdoorWorld = UnityEngine.Object.FindFirstObjectByType<OutdoorWorldDirector>();
			}
			if (indoorStage == null)
			{
				indoorStage = UnityEngine.Object.FindFirstObjectByType<IndoorStageDirector>();
			}
			campaignVanHub = CampaignVanHub.Active ?? UnityEngine.Object.FindFirstObjectByType<CampaignVanHub>();
		}

		private void ResolveOwnerVoice()
		{
			NetworkManager networkManager = ((session != null) ? session.NetworkManager : NetworkManager.Singleton);
			if (networkManager != null && networkManager.LocalClient != null && networkManager.LocalClient.PlayerObject != null)
			{
				ownerVoice = networkManager.LocalClient.PlayerObject.GetComponent<ProximityVoiceChat>();
			}
			else
			{
				ownerVoice = null;
			}
		}

		private void ResolveOwnerInteraction()
		{
			NetworkManager networkManager = ((session != null) ? session.NetworkManager : NetworkManager.Singleton);
			NetworkObject networkObject = ((networkManager != null && networkManager.LocalClient != null) ? networkManager.LocalClient.PlayerObject : null);
			ownerItems = ((networkObject != null) ? networkObject.GetComponent<HandheldItemController>() : null);
			ownerHands = ((networkObject != null) ? networkObject.GetComponent<TwoHandGrabController>() : null);
		}

		private void ApplyVoiceSettings()
		{
			LocalGameSettings localGameSettings = settingsService?.Settings;
			if (localGameSettings != null)
			{
				if (ownerVoice != null)
				{
					ownerVoice.VoiceEnabled = localGameSettings.voiceEnabled;
					ownerVoice.PushToTalkEnabled = localGameSettings.pushToTalk;
					ownerVoice.MicrophoneMuted = localGameSettings.microphoneMuted;
					ownerVoice.InputGain = localGameSettings.inputGain;
					ownerVoice.MicrophoneDevice = localGameSettings.microphoneDevice;
				}
				ProximityVoiceChat[] array = UnityEngine.Object.FindObjectsByType<ProximityVoiceChat>(FindObjectsSortMode.None);
				for (int i = 0; i < array.Length; i++)
				{
					array[i].OutputVolume = localGameSettings.outputVolume;
				}
			}
		}

		private void HandleActiveSceneChanged(Scene _, Scene __)
		{
			levelRuntime = null;
			levelTimer = null;
			indoorStage = null;
			campaignVanHub = null;
			ownerVoice = null;
			ownerItems = null;
			ownerHands = null;
			gameplayMenuInputMode = false;
			nextReferenceRefresh = 0f;
		}

		private void SetLocalPlayerMenuInput(bool active, bool suppressOwnerView)
		{
			NetworkManager networkManager = ((session != null) ? session.NetworkManager : NetworkManager.Singleton);
			if (!(networkManager == null) && networkManager.LocalClient != null && !(networkManager.LocalClient.PlayerObject == null))
			{
				networkManager.LocalClient.PlayerObject.GetComponent<PhysicsPlayerController>()?.SetMenuInputMode(active, suppressOwnerView);
			}
		}

		private void EnsureStyles()
		{
			if (titleStyle == null)
			{
				whiteTexture = CreateTexture(Color.white, "CTR White");
				panelTexture = CreateTexture(panel, "CTR Panel");
				panelLightTexture = CreateTexture(panelLight, "CTR Panel Light");
				accentTexture = CreateTexture(accent, "CTR Accent");
				keycapTexture = CreateTexture(LegendForegroundColor, "CTR Keycap");
				crosshairTexture = CreateCrosshairTexture();
				mouseLeftTexture = CreateMouseTokenTexture(highlightLeftButton: true);
				mouseRightTexture = CreateMouseTokenTexture(highlightLeftButton: false);
				legendFont = CreateLegendFont();
				panelStyle = new GUIStyle(GUI.skin.box)
				{
					normal = 
					{
						background = panelTexture
					},
					padding = new RectOffset(18, 18, 18, 18)
				};
				titleStyle = new GUIStyle(GUI.skin.label)
				{
					fontSize = 34,
					fontStyle = FontStyle.Bold,
					wordWrap = true,
					normal = 
					{
						textColor = LegendForegroundColor
					}
				};
				headingStyle = new GUIStyle(GUI.skin.label)
				{
					fontSize = 17,
					fontStyle = FontStyle.Bold,
					normal = 
					{
						textColor = accent
					}
				};
				bodyStyle = new GUIStyle(GUI.skin.label)
				{
					fontSize = 15,
					wordWrap = true,
					normal = 
					{
						textColor = new Color(0.92f, 0.95f, 0.96f)
					}
				};
				mutedStyle = new GUIStyle(bodyStyle)
				{
					normal = 
					{
						textColor = new Color(0.58f, 0.67f, 0.7f)
					}
				};
				smallStyle = new GUIStyle(bodyStyle)
				{
					fontSize = 13,
					fontStyle = FontStyle.Bold,
					normal = 
					{
						textColor = new Color(0.78f, 0.85f, 0.87f)
					}
				};
				buttonStyle = new GUIStyle(GUI.skin.button)
				{
					fontSize = 14,
					fontStyle = FontStyle.Bold,
					alignment = TextAnchor.MiddleCenter,
					padding = new RectOffset(12, 12, 8, 8),
					normal = 
					{
						background = panelLightTexture,
						textColor = Color.white
					},
					hover = 
					{
						background = whiteTexture,
						textColor = new Color(0.04f, 0.06f, 0.07f)
					},
					active = 
					{
						background = cyanTexture(),
						textColor = Color.black
					}
				};
				accentButtonStyle = new GUIStyle(buttonStyle)
				{
					normal = 
					{
						background = accentTexture,
						textColor = new Color(0.045f, 0.055f, 0.06f)
					},
					hover = 
					{
						background = whiteTexture,
						textColor = Color.black
					},
					active = 
					{
						background = panelLightTexture,
						textColor = Color.white
					}
				};
				textFieldStyle = new GUIStyle(GUI.skin.textField)
				{
					fontSize = 17,
					padding = new RectOffset(12, 12, 8, 8),
					normal = 
					{
						background = panelLightTexture,
						textColor = Color.white
					},
					focused = 
					{
						background = panelLightTexture,
						textColor = Color.white
					}
				};
				timerStyle = new GUIStyle(titleStyle)
				{
					fontSize = 31,
					alignment = TextAnchor.MiddleCenter,
					normal = 
					{
						textColor = Color.white
					}
				};
				toolPromptStyle = new GUIStyle(bodyStyle)
				{
					fontSize = 16,
					fontStyle = FontStyle.Bold,
					alignment = TextAnchor.MiddleCenter,
					normal = 
					{
						textColor = Color.white
					}
				};
				legendLabelStyle = new GUIStyle(GUI.skin.label)
				{
					font = ((GameUiTypography.SourceFont != null) ? GameUiTypography.SourceFont : legendFont),
					fontSize = 15,
					fontStyle = FontStyle.Bold,
					alignment = TextAnchor.MiddleRight,
					clipping = TextClipping.Clip,
					padding = new RectOffset(0, 4, 0, 0),
					normal = 
					{
						textColor = Color.white
					}
				};
				keycapStyle = new GUIStyle(GUI.skin.label)
				{
					font = ((GameUiTypography.SourceFont != null) ? GameUiTypography.SourceFont : legendFont),
					fontSize = 12,
					fontStyle = FontStyle.Bold,
					alignment = TextAnchor.MiddleCenter,
					clipping = TextClipping.Clip,
					padding = new RectOffset(5, 5, 0, 1),
					normal = 
					{
						background = keycapTexture,
						textColor = LegendInkColor
					}
				};
				legendSeparatorStyle = new GUIStyle(legendLabelStyle)
				{
					fontSize = 13,
					alignment = TextAnchor.MiddleCenter,
					padding = new RectOffset(),
					normal = 
					{
						textColor = LegendForegroundColor
					}
				};
			}
		}

		private Texture2D cyanTexture()
		{
			return accentTexture;
		}

		private static Texture2D CreateTexture(Color color, string name)
		{
			Texture2D texture2D = new Texture2D(1, 1, TextureFormat.RGBA32, mipChain: false);
			texture2D.name = name;
			texture2D.hideFlags = HideFlags.HideAndDontSave;
			texture2D.SetPixel(0, 0, color);
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			return texture2D;
		}

		private static Texture2D CreateCrosshairTexture()
		{
			Color32[] array = new Color32[1024];
			StampCircle(array, 32, 32, 16, 16, 15, LegendForegroundColor);
			Texture2D texture2D = new Texture2D(32, 32, TextureFormat.RGBA32, mipChain: false);
			texture2D.name = "CTR Dot Crosshair";
			texture2D.hideFlags = HideFlags.HideAndDontSave;
			texture2D.filterMode = FilterMode.Bilinear;
			texture2D.wrapMode = TextureWrapMode.Clamp;
			texture2D.SetPixels32(array);
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: false);
			return texture2D;
		}

		private static Texture2D CreateMouseTokenTexture(bool highlightLeftButton)
		{
			Color32[] array = new Color32[1008];
			Color32 legendForegroundColor = LegendForegroundColor;
			Color32 color = new Color32(201, 66, 66, byte.MaxValue);
			for (int i = 0; i < 36; i++)
			{
				for (int j = 0; j < 28; j++)
				{
					float num = ((float)j - 13.5f) / 10f;
					float num2 = ((float)i - 17.5f) / 16.5f;
					if (!(num * num + num2 * num2 > 1f))
					{
						Color32 color2 = legendForegroundColor;
						float num3 = ((float)j - 13.5f) / 7.8f;
						float num4 = ((float)i - 17.5f) / 14.2f;
						bool num5 = num3 * num3 + num4 * num4 <= 1f;
						bool flag = (highlightLeftButton ? (j <= 12) : (j >= 15));
						if ((num5 & flag) && i >= 20 && i <= 30)
						{
							color2 = color;
						}
						array[i * 28 + j] = color2;
					}
				}
			}
			Texture2D texture2D = new Texture2D(28, 36, TextureFormat.RGBA32, mipChain: false);
			texture2D.name = (highlightLeftButton ? "CTR Left Mouse Token" : "CTR Right Mouse Token");
			texture2D.hideFlags = HideFlags.HideAndDontSave;
			texture2D.filterMode = FilterMode.Bilinear;
			texture2D.wrapMode = TextureWrapMode.Clamp;
			texture2D.SetPixels32(array);
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: false);
			return texture2D;
		}

		private static void StampCircle(Color32[] pixels, int width, int height, int centerX, int centerY, int radius, Color32 color)
		{
			int num = radius * radius;
			int num2 = Mathf.Max(0, centerX - radius);
			int num3 = Mathf.Min(width - 1, centerX + radius);
			int num4 = Mathf.Max(0, centerY - radius);
			int num5 = Mathf.Min(height - 1, centerY + radius);
			for (int i = num4; i <= num5; i++)
			{
				int num6 = i - centerY;
				for (int j = num2; j <= num3; j++)
				{
					int num7 = j - centerX;
					if (num7 * num7 + num6 * num6 <= num)
					{
						pixels[i * width + j] = color;
					}
				}
			}
		}

		private static Font CreateLegendFont()
		{
			string[] array = new string[4] { "Consolas", "Cascadia Mono", "Courier New", "Lucida Console" };
			try
			{
				string[] oSInstalledFontNames = Font.GetOSInstalledFontNames();
				for (int i = 0; i < array.Length; i++)
				{
					for (int j = 0; j < oSInstalledFontNames.Length; j++)
					{
						if (string.Equals(array[i], oSInstalledFontNames[j], StringComparison.OrdinalIgnoreCase))
						{
							Font font = Font.CreateDynamicFontFromOSFont(oSInstalledFontNames[j], 18);
							if (font != null)
							{
								font.hideFlags = HideFlags.HideAndDontSave;
							}
							return font;
						}
					}
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning("Could not create the controls legend font: " + ex.Message);
			}
			return null;
		}

		private static void DestroyTexture(ref Texture2D texture)
		{
			if (!(texture == null))
			{
				UnityEngine.Object.Destroy(texture);
				texture = null;
			}
		}

		private static int FindMicrophoneIndex(string[] devices, string selected)
		{
			if (devices == null || string.IsNullOrWhiteSpace(selected))
			{
				if (devices == null)
				{
					return 0;
				}
				return devices.Length;
			}
			for (int i = 0; i < devices.Length; i++)
			{
				if (string.Equals(devices[i], selected, StringComparison.Ordinal))
				{
					return i;
				}
			}
			return devices.Length;
		}

		private static string FormatTime(double seconds)
		{
			if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0.0)
			{
				seconds = 0.0;
			}
			int num = Mathf.FloorToInt((float)(seconds / 60.0));
			double num2 = seconds - (double)num * 60.0;
			return $"{num:00}:{num2:00.000}";
		}

		private static void CaptureCursor()
		{
			Cursor.lockState = CursorLockMode.Locked;
			Cursor.visible = false;
		}

		private static void ReleaseCursor()
		{
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}
	}
}
