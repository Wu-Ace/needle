using System;
using System.Collections.Generic;
using System.IO;
using Steamworks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-10000)]
	[DisallowMultipleComponent]
	public sealed class SteamInputRuntime : MonoBehaviour
	{
		private sealed class GlyphAsset
		{
			public Texture2D Texture;

			public Sprite Sprite;
		}

		public const string PromptTokenPrefix = "STEAM_ACTION:";

		private const string GameplaySetName = "Gameplay";

		private const string MenuSetName = "Menu";

		private const string MoveActionName = "Move";

		private const string CameraActionName = "Camera";

		private const string MenuNavigateActionName = "MenuNavigate";

		private const string MenuSelectActionName = "MenuSelect";

		private const string MenuBackActionName = "MenuBack";

		private const string MenuPauseActionName = "MenuPause";

		private const float MenuInitialRepeatDelay = 0.42f;

		private const float MenuRepeatRate = 0.11f;

		private static readonly GameBindingAction[] DigitalGameplayActions = new GameBindingAction[13]
		{
			GameBindingAction.Sprint,
			GameBindingAction.Jump,
			GameBindingAction.Crouch,
			GameBindingAction.Interact,
			GameBindingAction.LeftGrab,
			GameBindingAction.RightGrab,
			GameBindingAction.RotateHeldObject,
			GameBindingAction.ReachIn,
			GameBindingAction.ReachOut,
			GameBindingAction.PushToTalk,
			GameBindingAction.Reset,
			GameBindingAction.Pause,
			GameBindingAction.Configure
		};

		public const string HotbarPreviousAction = "HotbarPrevious";

		public const string HotbarNextAction = "HotbarNext";

		public const string DropItemAction = "DropItem";

		public const string TabPreviousAction = "MenuTabPrevious";

		public const string TabNextAction = "MenuTabNext";

		private static readonly string[] NamedGameplayActions = new string[3] { "HotbarPrevious", "HotbarNext", "DropItem" };

		private static readonly string[] NamedMenuActions = new string[2] { "MenuTabPrevious", "MenuTabNext" };

		private readonly Dictionary<string, bool> namedDown = new Dictionary<string, bool>(StringComparer.Ordinal);

		private readonly Dictionary<string, bool> namedPrevious = new Dictionary<string, bool>(StringComparer.Ordinal);

		private readonly Dictionary<string, bool> namedPressed = new Dictionary<string, bool>(StringComparer.Ordinal);

		private readonly Dictionary<GameBindingAction, bool> digitalDown = new Dictionary<GameBindingAction, bool>();

		private readonly Dictionary<GameBindingAction, bool> digitalPressed = new Dictionary<GameBindingAction, bool>();

		private readonly Dictionary<GameBindingAction, bool> digitalReleased = new Dictionary<GameBindingAction, bool>();

		private readonly Dictionary<string, GlyphAsset> glyphs = new Dictionary<string, GlyphAsset>(StringComparer.OrdinalIgnoreCase);

		private Vector2 move;

		private Vector2 previousMove;

		private Vector2 cameraDelta;

		private Vector2 menuNavigation;

		private bool menuSetActive;

		private bool menuSelectDown;

		private bool menuSelectPressed;

		private bool menuBackDown;

		private bool menuBackPressed;

		private Vector2Int heldMenuDirection;

		private float nextMenuRepeatAt;

		private bool shuttingDown;

		private readonly Dictionary<string, InputDigitalActionHandle_t> namedHandles = new Dictionary<string, InputDigitalActionHandle_t>(StringComparer.Ordinal);

		private readonly Dictionary<GameBindingAction, InputDigitalActionHandle_t> digitalHandles = new Dictionary<GameBindingAction, InputDigitalActionHandle_t>();

		private readonly InputHandle_t[] controllerHandles = new InputHandle_t[16];

		private readonly EInputActionOrigin[] originBuffer = new EInputActionOrigin[8];

		private InputActionSetHandle_t gameplaySet;

		private InputActionSetHandle_t menuSet;

		private InputAnalogActionHandle_t moveAction;

		private InputAnalogActionHandle_t cameraAction;

		private InputAnalogActionHandle_t menuNavigateAction;

		private InputDigitalActionHandle_t menuSelectAction;

		private InputDigitalActionHandle_t menuBackAction;

		private InputDigitalActionHandle_t menuPauseAction;

		private SteamLobbySessionAdapter steamLobby;

		private bool steamInputInitialized;

		private int controllerCount;

		private Vector2 previousActivityMove;

		private Vector2 previousActivityLook;

		private Vector2 previousActivityNavigation;

		internal static readonly bool UseSteamInputApi = false;

		private readonly Dictionary<GameBindingAction, bool> previousDigitalState = new Dictionary<GameBindingAction, bool>();

		public static SteamInputRuntime Instance { get; private set; }

		public bool IsAvailable { get; private set; }

		public bool HasController
		{
			get
			{
				if (IsAvailable)
				{
					return controllerCount > 0;
				}
				return false;
			}
		}

		public bool HadInputThisFrame { get; private set; }

		public bool MenuBackPressedThisFrame => menuBackPressed;

		public bool HasActiveCameraAction { get; private set; }

		public Vector2 Move => move;

		public Vector2 CameraDelta => cameraDelta;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void EnsureRuntime()
		{
			if (!(UnityEngine.Object.FindFirstObjectByType<SteamInputRuntime>() != null))
			{
				GameObject obj = new GameObject("Steam Input Runtime");
				UnityEngine.Object.DontDestroyOnLoad(obj);
				obj.AddComponent<SteamInputRuntime>();
			}
		}

		private void Awake()
		{
			if (Instance != null && Instance != this)
			{
				UnityEngine.Object.Destroy(base.gameObject);
				return;
			}
			Instance = this;
			UnityEngine.Object.DontDestroyOnLoad(base.gameObject);
			GameBindingAction[] digitalGameplayActions = DigitalGameplayActions;
			foreach (GameBindingAction key in digitalGameplayActions)
			{
				digitalDown[key] = false;
				digitalPressed[key] = false;
				digitalReleased[key] = false;
			}
		}

		private void Update()
		{
			HadInputThisFrame = false;
			cameraDelta = Vector2.zero;
			if (!steamInputInitialized && !TryInitializeSteamInput())
			{
				return;
			}
			try
			{
				SteamInput.RunFrame();
				RefreshSteamActions();
			}
			catch (Exception ex)
			{
				Debug.LogWarning("Steam Input disabled after an API error: " + ex.Message, this);
				ShutdownSteamInput();
			}
		}

		private void OnDestroy()
		{
			if (Instance == this)
			{
				Instance = null;
			}
			ShutdownSteamInput();
			DestroyGlyphs();
		}

		private void OnApplicationQuit()
		{
			shuttingDown = true;
			ShutdownSteamInput();
		}

		public bool IsActionPressed(GameBindingAction action)
		{
			if (!HasController)
			{
				return false;
			}
			return action switch
			{
				GameBindingAction.MoveForward => move.y > 0.45f, 
				GameBindingAction.MoveBackward => move.y < -0.45f, 
				GameBindingAction.MoveLeft => move.x < -0.45f, 
				GameBindingAction.MoveRight => move.x > 0.45f, 
				_ => GetDigitalDown(action), 
			};
		}

		public bool WasActionPressedThisFrame(GameBindingAction action)
		{
			if (!HasController)
			{
				return false;
			}
			switch (action)
			{
			case GameBindingAction.MoveForward:
				if (move.y > 0.45f)
				{
					return previousMove.y <= 0.45f;
				}
				return false;
			case GameBindingAction.MoveBackward:
				if (move.y < -0.45f)
				{
					return previousMove.y >= -0.45f;
				}
				return false;
			case GameBindingAction.MoveLeft:
				if (move.x < -0.45f)
				{
					return previousMove.x >= -0.45f;
				}
				return false;
			case GameBindingAction.MoveRight:
				if (move.x > 0.45f)
				{
					return previousMove.x <= 0.45f;
				}
				return false;
			default:
				return GetDigitalPressed(action);
			}
		}

		public bool WasActionReleasedThisFrame(GameBindingAction action)
		{
			if (!HasController)
			{
				return false;
			}
			switch (action)
			{
			case GameBindingAction.MoveForward:
				if (move.y <= 0.45f)
				{
					return previousMove.y > 0.45f;
				}
				return false;
			case GameBindingAction.MoveBackward:
				if (move.y >= -0.45f)
				{
					return previousMove.y < -0.45f;
				}
				return false;
			case GameBindingAction.MoveLeft:
				if (move.x >= -0.45f)
				{
					return previousMove.x < -0.45f;
				}
				return false;
			case GameBindingAction.MoveRight:
				if (move.x <= 0.45f)
				{
					return previousMove.x > 0.45f;
				}
				return false;
			default:
			{
				bool value;
				return digitalReleased.TryGetValue(action, out value) & value;
			}
			}
		}

		public string GetPromptToken(GameBindingAction action)
		{
			return "STEAM_ACTION:" + action;
		}

		public bool WasNamedActionPressed(string name)
		{
			bool value = default;
			return (HasController && namedPressed.TryGetValue(name, out value)) & value;
		}

		public bool TryGetMenuBackGlyph(out Sprite sprite)
		{
			sprite = null;
			if (!HasController)
			{
				return false;
			}
			try
			{
				return SteamInput.GetDigitalActionOrigins(controllerHandles[0], menuSet, menuBackAction, originBuffer) > 0 && TryGetOriginGlyph(originBuffer[0], out sprite);
			}
			catch (Exception)
			{
				return false;
			}
		}

		public string GetActionOriginName(GameBindingAction action)
		{
			if (TryGetActionOrigin(action, out var origin))
			{
				try
				{
					string stringForActionOrigin = SteamInput.GetStringForActionOrigin(origin);
					if (!string.IsNullOrWhiteSpace(stringForActionOrigin))
					{
						return stringForActionOrigin.ToUpperInvariant();
					}
				}
				catch (Exception)
				{
				}
			}
			return action.ToString().ToUpperInvariant();
		}

		public bool OpenBindingPanel()
		{
			if (!HasController)
			{
				return false;
			}
			try
			{
				return SteamInput.ShowBindingPanel(controllerHandles[0]);
			}
			catch (Exception)
			{
				return false;
			}
		}

		public static bool TryResolvePromptToken(string token, out Sprite sprite, out string fallbackText)
		{
			sprite = null;
			fallbackText = token ?? string.Empty;
			if (Instance == null || string.IsNullOrWhiteSpace(token) || !token.StartsWith("STEAM_ACTION:", StringComparison.Ordinal))
			{
				return false;
			}
			if (!Enum.TryParse<GameBindingAction>(token.Substring("STEAM_ACTION:".Length), ignoreCase: true, out var result))
			{
				return false;
			}
			fallbackText = Instance.GetActionOriginName(result);
			if (Instance.TryGetActionGlyph(result, out sprite))
			{
				return true;
			}
			string token2 = ControllerInputIcons.NativeToken(result);
			fallbackText = ControllerInputIcons.Fallback(token2);
			return ControllerInputIcons.TryResolve(token2, out sprite);
		}

		private bool GetDigitalDown(GameBindingAction action)
		{
			bool value;
			return digitalDown.TryGetValue(action, out value) & value;
		}

		private bool GetDigitalPressed(GameBindingAction action)
		{
			bool value;
			return digitalPressed.TryGetValue(action, out value) & value;
		}

		private bool TryInitializeSteamInput()
		{
			if (!UseSteamInputApi || Application.isBatchMode)
			{
				return false;
			}
			if ((object)steamLobby == null)
			{
				steamLobby = UnityEngine.Object.FindFirstObjectByType<SteamLobbySessionAdapter>();
			}
			if (steamLobby == null || !steamLobby.IsAvailable)
			{
				return false;
			}
			try
			{
				string path = Path.Combine(Application.streamingAssetsPath, "SteamInput", "steam_input_manifest.vdf");
				if ((Application.isEditor || Debug.isDebugBuild) && File.Exists(path))
				{
					SteamInput.SetInputActionManifestFilePath(Path.GetFullPath(path));
				}
				if (!SteamInput.Init(bExplicitlyCallRunFrame: true))
				{
					return false;
				}
				steamInputInitialized = true;
				gameplaySet = SteamInput.GetActionSetHandle("Gameplay");
				menuSet = SteamInput.GetActionSetHandle("Menu");
				moveAction = SteamInput.GetAnalogActionHandle("Move");
				cameraAction = SteamInput.GetAnalogActionHandle("Camera");
				menuNavigateAction = SteamInput.GetAnalogActionHandle("MenuNavigate");
				menuSelectAction = SteamInput.GetDigitalActionHandle("MenuSelect");
				menuBackAction = SteamInput.GetDigitalActionHandle("MenuBack");
				menuPauseAction = SteamInput.GetDigitalActionHandle("MenuPause");
				digitalHandles.Clear();
				GameBindingAction[] digitalGameplayActions = DigitalGameplayActions;
				for (int i = 0; i < digitalGameplayActions.Length; i++)
				{
					GameBindingAction key = digitalGameplayActions[i];
					digitalHandles[key] = SteamInput.GetDigitalActionHandle(key.ToString());
				}
				namedHandles.Clear();
				string[] namedGameplayActions = NamedGameplayActions;
				foreach (string text in namedGameplayActions)
				{
					namedHandles[text] = SteamInput.GetDigitalActionHandle(text);
				}
				namedGameplayActions = NamedMenuActions;
				foreach (string text2 in namedGameplayActions)
				{
					namedHandles[text2] = SteamInput.GetDigitalActionHandle(text2);
				}
				IsAvailable = gameplaySet.m_InputActionSetHandle != 0L && menuSet.m_InputActionSetHandle != 0;
				if (!IsAvailable)
				{
					ShutdownSteamInput();
				}
				return IsAvailable;
			}
			catch (Exception ex)
			{
				if (!shuttingDown)
				{
					Debug.LogWarning("Steam Input initialization failed; native controller fallback remains active: " + ex.Message, this);
				}
				ShutdownSteamInput();
				return false;
			}
		}

		private void RefreshSteamActions()
		{
			previousMove = move;
			move = Vector2.zero;
			menuNavigation = Vector2.zero;
			HasActiveCameraAction = false;
			GameBindingAction[] digitalGameplayActions = DigitalGameplayActions;
			foreach (GameBindingAction key in digitalGameplayActions)
			{
				digitalDown[key] = false;
				digitalPressed[key] = false;
				digitalReleased[key] = false;
			}
			string[] namedGameplayActions = NamedGameplayActions;
			foreach (string key2 in namedGameplayActions)
			{
				namedDown[key2] = false;
			}
			namedGameplayActions = NamedMenuActions;
			foreach (string key3 in namedGameplayActions)
			{
				namedDown[key3] = false;
			}
			bool flag = menuSelectDown;
			bool flag2 = menuBackDown;
			menuSelectDown = false;
			menuBackDown = false;
			controllerCount = Mathf.Clamp(SteamInput.GetConnectedControllers(controllerHandles), 0, controllerHandles.Length);
			bool flag3 = (menuSetActive = ShouldUseMenuSet());
			if (controllerCount > 0)
			{
				InputHandle_t inputHandle_t = controllerHandles[0];
				SteamInput.ActivateActionSet(inputHandle_t, flag3 ? menuSet : gameplaySet);
				if (flag3)
				{
					ReadMenuController(inputHandle_t);
				}
				else
				{
					ReadGameplayController(inputHandle_t);
				}
			}
			digitalGameplayActions = DigitalGameplayActions;
			foreach (GameBindingAction gameBindingAction in digitalGameplayActions)
			{
				bool flag4 = GetDigitalDown(gameBindingAction);
				bool flag5 = previousDigitalState.TryGetValue(gameBindingAction, out var value) & value;
				digitalPressed[gameBindingAction] = flag4 && !flag5;
				digitalReleased[gameBindingAction] = !flag4 & flag5;
				previousDigitalState[gameBindingAction] = flag4;
			}
			foreach (string key4 in namedDown.Keys)
			{
				bool flag6 = namedDown[key4];
				namedPressed[key4] = flag6 && !(namedPrevious.TryGetValue(key4, out var value2) & value2);
			}
			foreach (KeyValuePair<string, bool> item in namedDown)
			{
				namedPrevious[item.Key] = item.Value;
			}
			menuSelectPressed = menuSelectDown && !flag;
			menuBackPressed = menuBackDown && !flag2;
			HadInputThisFrame = ChangedIntent(move, previousActivityMove) || ChangedIntent(cameraDelta, previousActivityLook) || ChangedIntent(menuNavigation, previousActivityNavigation) || menuSelectPressed || menuBackPressed;
			previousActivityMove = move;
			previousActivityLook = cameraDelta;
			previousActivityNavigation = menuNavigation;
			if (!HadInputThisFrame)
			{
				foreach (bool value3 in digitalPressed.Values)
				{
					if (value3)
					{
						HadInputThisFrame = true;
						break;
					}
				}
				foreach (bool value4 in namedPressed.Values)
				{
					HadInputThisFrame |= value4;
				}
			}
			DispatchMenuNavigation();
		}

		private static bool ChangedIntent(Vector2 current, Vector2 previous)
		{
			if (current.sqrMagnitude > 0.0225f)
			{
				return (current - previous).sqrMagnitude > 0.0025f;
			}
			return false;
		}

		private void ReadGameplayController(InputHandle_t controller)
		{
			InputAnalogActionData_t analogActionData = SteamInput.GetAnalogActionData(controller, moveAction);
			if (analogActionData.bActive != 0)
			{
				Vector2 vector = Vector2.ClampMagnitude(new Vector2(analogActionData.x, analogActionData.y), 1f);
				if (vector.sqrMagnitude > move.sqrMagnitude)
				{
					move = vector;
				}
			}
			InputAnalogActionData_t analogActionData2 = SteamInput.GetAnalogActionData(controller, cameraAction);
			if (analogActionData2.bActive != 0)
			{
				HasActiveCameraAction = true;
				cameraDelta += new Vector2(analogActionData2.x, analogActionData2.y);
			}
			foreach (var (key, digitalActionHandle) in digitalHandles)
			{
				InputDigitalActionData_t digitalActionData = SteamInput.GetDigitalActionData(controller, digitalActionHandle);
				if (digitalActionData.bActive != 0 && digitalActionData.bState != 0)
				{
					digitalDown[key] = true;
				}
			}
			ReadNamed(controller, NamedGameplayActions);
		}

		private void ReadNamed(InputHandle_t controller, string[] names)
		{
			foreach (string key in names)
			{
				if (namedHandles.TryGetValue(key, out var value) && value.m_InputDigitalActionHandle != 0L)
				{
					InputDigitalActionData_t digitalActionData = SteamInput.GetDigitalActionData(controller, value);
					if (digitalActionData.bActive != 0 && digitalActionData.bState != 0)
					{
						namedDown[key] = true;
					}
				}
			}
		}

		private void ReadMenuController(InputHandle_t controller)
		{
			InputAnalogActionData_t analogActionData = SteamInput.GetAnalogActionData(controller, menuNavigateAction);
			if (analogActionData.bActive != 0)
			{
				Vector2 vector = Vector2.ClampMagnitude(new Vector2(analogActionData.x, analogActionData.y), 1f);
				if (vector.sqrMagnitude > menuNavigation.sqrMagnitude)
				{
					menuNavigation = vector;
				}
			}
			InputDigitalActionData_t digitalActionData = SteamInput.GetDigitalActionData(controller, menuSelectAction);
			InputDigitalActionData_t digitalActionData2 = SteamInput.GetDigitalActionData(controller, menuBackAction);
			InputDigitalActionData_t digitalActionData3 = SteamInput.GetDigitalActionData(controller, menuPauseAction);
			menuSelectDown |= digitalActionData.bActive != 0 && digitalActionData.bState != 0;
			menuBackDown |= digitalActionData2.bActive != 0 && digitalActionData2.bState != 0;
			if (digitalActionData3.bActive != 0 && digitalActionData3.bState != 0)
			{
				digitalDown[GameBindingAction.Pause] = true;
			}
			ReadNamed(controller, NamedMenuActions);
		}

		private bool ShouldUseMenuSet()
		{
			LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
			if (!Cursor.visible && Cursor.lockState == CursorLockMode.Locked)
			{
				if (instance != null)
				{
					return instance.IsPauseMenuOpen;
				}
				return false;
			}
			return true;
		}

		private bool TryGetActionOrigin(GameBindingAction action, out EInputActionOrigin origin)
		{
			origin = EInputActionOrigin.k_EInputActionOrigin_None;
			if (!HasController)
			{
				return false;
			}
			int num;
			if (action == GameBindingAction.MoveForward || action == GameBindingAction.MoveBackward || action == GameBindingAction.MoveLeft || action == GameBindingAction.MoveRight)
			{
				num = SteamInput.GetAnalogActionOrigins(controllerHandles[0], gameplaySet, moveAction, originBuffer);
			}
			else
			{
				if (!digitalHandles.TryGetValue(action, out var value))
				{
					return false;
				}
				num = SteamInput.GetDigitalActionOrigins(controllerHandles[0], gameplaySet, value, originBuffer);
			}
			if (num <= 0)
			{
				return false;
			}
			origin = originBuffer[0];
			return origin != EInputActionOrigin.k_EInputActionOrigin_None;
		}

		private bool TryGetActionGlyph(GameBindingAction action, out Sprite sprite)
		{
			sprite = null;
			if (!TryGetActionOrigin(action, out var origin))
			{
				return false;
			}
			return TryGetOriginGlyph(origin, out sprite);
		}

		private bool TryGetOriginGlyph(EInputActionOrigin origin, out Sprite sprite)
		{
			if (ControllerInputIcons.TrySteamOrigin(origin.ToString(), out sprite))
			{
				return true;
			}
			try
			{
				string glyphPNGForActionOrigin = SteamInput.GetGlyphPNGForActionOrigin(origin, ESteamInputGlyphSize.k_ESteamInputGlyphSize_Medium, 17u);
				if (string.IsNullOrWhiteSpace(glyphPNGForActionOrigin) || !File.Exists(glyphPNGForActionOrigin))
				{
					return false;
				}
				if (glyphs.TryGetValue(glyphPNGForActionOrigin, out var value) && value.Sprite != null)
				{
					sprite = value.Sprite;
					return true;
				}
				byte[] data = File.ReadAllBytes(glyphPNGForActionOrigin);
				Texture2D texture2D = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false)
				{
					name = "Steam Input Glyph " + origin,
					hideFlags = HideFlags.HideAndDontSave,
					filterMode = FilterMode.Bilinear
				};
				if (!texture2D.LoadImage(data, markNonReadable: true))
				{
					UnityEngine.Object.Destroy(texture2D);
					return false;
				}
				Sprite sprite2 = Sprite.Create(texture2D, new Rect(0f, 0f, texture2D.width, texture2D.height), new Vector2(0.5f, 0.5f), 100f);
				sprite2.name = texture2D.name;
				sprite2.hideFlags = HideFlags.HideAndDontSave;
				glyphs[glyphPNGForActionOrigin] = new GlyphAsset
				{
					Texture = texture2D,
					Sprite = sprite2
				};
				sprite = sprite2;
				return true;
			}
			catch (Exception)
			{
				return false;
			}
		}

		private void DispatchMenuNavigation()
		{
			if (menuSetActive && HasController && !ControllerMenuFocus.Suppressed)
			{
				if (!HadInputThisFrame)
				{
					LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
					if ((object)instance == null || !instance.LastInputWasGamepad)
					{
						goto IL_0035;
					}
				}
				ControllerMenuFocus.EnsureSelection();
				Vector2Int vector2Int = ((Mathf.Abs(menuNavigation.x) > Mathf.Abs(menuNavigation.y)) ? new Vector2Int((menuNavigation.x > 0.55f) ? 1 : ((menuNavigation.x < -0.55f) ? (-1) : 0), 0) : new Vector2Int(0, (menuNavigation.y > 0.55f) ? 1 : ((menuNavigation.y < -0.55f) ? (-1) : 0)));
				bool flag = vector2Int != heldMenuDirection;
				if (vector2Int == Vector2Int.zero)
				{
					heldMenuDirection = Vector2Int.zero;
				}
				else if (flag || Time.unscaledTime >= nextMenuRepeatAt)
				{
					MoveUiSelection(vector2Int);
					nextMenuRepeatAt = Time.unscaledTime + (flag ? 0.42f : 0.11f);
					heldMenuDirection = vector2Int;
				}
				EventSystem current = EventSystem.current;
				GameObject gameObject = ((current != null) ? current.currentSelectedGameObject : null);
				if (gameObject != null && menuSelectPressed)
				{
					ExecuteEvents.Execute(gameObject, new BaseEventData(current), ExecuteEvents.submitHandler);
				}
				if (gameObject != null && menuBackPressed)
				{
					ExecuteEvents.Execute(gameObject, new BaseEventData(current), ExecuteEvents.cancelHandler);
				}
				return;
			}
			goto IL_0035;
			IL_0035:
			heldMenuDirection = Vector2Int.zero;
		}

		private static void MoveUiSelection(Vector2Int direction)
		{
			EventSystem current = EventSystem.current;
			if (current == null)
			{
				return;
			}
			GameObject gameObject = ((current != null) ? current.currentSelectedGameObject : null);
			Selectable selectable = ((gameObject != null) ? gameObject.GetComponent<Selectable>() : null);
			if (selectable == null)
			{
				Selectable[] allSelectablesArray = Selectable.allSelectablesArray;
				foreach (Selectable selectable2 in allSelectablesArray)
				{
					if (!(selectable2 == null) && selectable2.IsInteractable() && selectable2.gameObject.activeInHierarchy)
					{
						current.SetSelectedGameObject(selectable2.gameObject);
						break;
					}
				}
			}
			else
			{
				Selectable selectable3 = ((direction.x > 0) ? selectable.FindSelectableOnRight() : ((direction.x < 0) ? selectable.FindSelectableOnLeft() : ((direction.y > 0) ? selectable.FindSelectableOnUp() : selectable.FindSelectableOnDown())));
				if (selectable3 != null && selectable3.IsInteractable() && selectable3.gameObject.activeInHierarchy)
				{
					current.SetSelectedGameObject(selectable3.gameObject);
				}
			}
		}

		private void ShutdownSteamInput()
		{
			if (!steamInputInitialized)
			{
				IsAvailable = false;
				return;
			}
			try
			{
				SteamInput.Shutdown();
			}
			catch (Exception)
			{
			}
			steamInputInitialized = false;
			IsAvailable = false;
			controllerCount = 0;
			move = Vector2.zero;
			cameraDelta = Vector2.zero;
		}

		private void DestroyGlyphs()
		{
			foreach (GlyphAsset value in glyphs.Values)
			{
				if (value.Sprite != null)
				{
					UnityEngine.Object.Destroy(value.Sprite);
				}
				if (value.Texture != null)
				{
					UnityEngine.Object.Destroy(value.Texture);
				}
			}
			glyphs.Clear();
		}
	}
}
