using System;
using System.Collections.Generic;
using System.Text;
using Steamworks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	public sealed class ControllerTextEntry : MonoBehaviour
	{
		private const float KeyWidth = 78f;

		private const float KeyHeight = 54f;

		private const float KeyGap = 10f;

		private const float Pad = 24f;

		private const float PreviewHeight = 58f;

		private static readonly string[] Rows = new string[4] { "1234567890", "qwertyuiop", "asdfghjkl-", "zxcvbnm.:_" };

		private static ControllerTextEntry instance;

		private TMP_InputField armed;

		private TMP_InputField editing;

		private string originalText;

		private bool padMode;

		private bool caps = true;

		private float nextScanAt;

		private bool wasMenuInteractive;

		private int closedFrame = -1;

		private GameObject keyboardRoot;

		private TMP_Text preview;

		private readonly List<(Button button, TMP_Text label, char character)> letterKeys = new List<(Button, TMP_Text, char)>();

		private Button shiftKey;

		private Callback<GamepadTextInputDismissed_t> steamDismissed;

		private TMP_InputField steamModalField;

		private SteamLobbySessionAdapter steam;

		public static bool IsOpen
		{
			get
			{
				if (instance != null)
				{
					if (!(instance.keyboardRoot != null) && !instance.SteamModalOpen)
					{
						return Time.frameCount == instance.closedFrame;
					}
					return true;
				}
				return false;
			}
		}

		private bool SteamModalOpen => steamModalField != null;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (instance != null)
			{
				return;
			}
			GameObject obj = new GameObject("Controller text entry");
			UnityEngine.Object.DontDestroyOnLoad(obj);
			instance = obj.AddComponent<ControllerTextEntry>();
			SceneManager.sceneLoaded += (Scene _, LoadSceneMode _) =>
			{
				if (instance != null)
				{
					instance.nextScanAt = 0f;
				}
			};
		}

		private void Update()
		{
			LocalPauseSettingsService localPauseSettingsService = LocalPauseSettingsService.Instance;
			bool flag = localPauseSettingsService != null && localPauseSettingsService.LastInputWasGamepad;
			bool flag2 = Cursor.lockState != CursorLockMode.Locked;
			bool flag3 = flag2 && !wasMenuInteractive;
			wasMenuInteractive = flag2;
			if (((flag != padMode || nextScanAt <= 0f) | flag3) || (flag2 && Time.unscaledTime >= nextScanAt))
			{
				ApplySelectMode(flag);
			}
			if (keyboardRoot != null)
			{
				UpdateKeyboard();
			}
			else
			{
				if (SteamModalOpen)
				{
					return;
				}
				GameObject gameObject = ((EventSystem.current != null) ? EventSystem.current.currentSelectedGameObject : null);
				TMP_InputField tMP_InputField = ((gameObject != null) ? gameObject.GetComponent<TMP_InputField>() : null);
				if (tMP_InputField == null || !tMP_InputField.isFocused || tMP_InputField.readOnly)
				{
					armed = null;
				}
				else if (!(tMP_InputField == armed))
				{
					armed = tMP_InputField;
					if (flag)
					{
						Open(tMP_InputField);
					}
				}
			}
		}

		private void ApplySelectMode(bool pad)
		{
			padMode = pad;
			nextScanAt = Time.unscaledTime + 2f;
			TMP_InputField[] array = UnityEngine.Object.FindObjectsByType<TMP_InputField>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				array[i].shouldActivateOnSelect = !pad;
			}
		}

		private void Open(TMP_InputField field)
		{
			if (!TryOpenSteamKeyboard(field))
			{
				OpenInGameKeyboard(field);
			}
		}

		private bool TryOpenSteamKeyboard(TMP_InputField field)
		{
			if (steam == null)
			{
				steam = UnityEngine.Object.FindFirstObjectByType<SteamLobbySessionAdapter>();
			}
			if (steam == null || !steam.IsAvailable)
			{
				return false;
			}
			try
			{
				if (!SteamUtils.IsSteamRunningOnSteamDeck() && !SteamUtils.IsSteamInBigPictureMode())
				{
					return false;
				}
				RectTransform obj = (RectTransform)field.transform;
				Vector3[] array = new Vector3[4];
				obj.GetWorldCorners(array);
				Canvas canvas = field.GetComponentInParent<Canvas>()?.rootCanvas;
				Camera cam = ((canvas != null && canvas.renderMode == RenderMode.ScreenSpaceCamera) ? canvas.worldCamera : null);
				Vector2 vector = RectTransformUtility.WorldToScreenPoint(cam, array[0]);
				Vector2 vector2 = RectTransformUtility.WorldToScreenPoint(cam, array[2]);
				TMP_InputField.ContentType contentType = field.contentType;
				if (SteamUtils.ShowFloatingGamepadTextInput((contentType == TMP_InputField.ContentType.IntegerNumber || contentType == TMP_InputField.ContentType.DecimalNumber || contentType == TMP_InputField.ContentType.Pin) ? EFloatingGamepadTextInputMode.k_EFloatingGamepadTextInputModeModeNumeric : EFloatingGamepadTextInputMode.k_EFloatingGamepadTextInputModeModeSingleLine, Mathf.RoundToInt(vector.x), Mathf.RoundToInt((float)Screen.height - vector2.y), Mathf.RoundToInt(vector2.x - vector.x), Mathf.RoundToInt(vector2.y - vector.y)))
				{
					return true;
				}
				if (steamDismissed == null)
				{
					steamDismissed = Callback<GamepadTextInputDismissed_t>.Create(OnSteamDismissed);
				}
				uint unCharMax = ((field.characterLimit > 0) ? ((uint)field.characterLimit) : 64u);
				if (!SteamUtils.ShowGamepadTextInput(EGamepadTextInputMode.k_EGamepadTextInputModeNormal, EGamepadTextInputLineMode.k_EGamepadTextInputLineModeSingleLine, "", unCharMax, field.text ?? ""))
				{
					return false;
				}
				steamModalField = field;
				field.DeactivateInputField();
				return true;
			}
			catch (Exception ex)
			{
				Debug.LogWarning("Steam keyboard unavailable: " + ex.Message);
				return false;
			}
		}

		private void OnSteamDismissed(GamepadTextInputDismissed_t result)
		{
			TMP_InputField tMP_InputField = steamModalField;
			steamModalField = null;
			closedFrame = Time.frameCount;
			if (tMP_InputField == null)
			{
				return;
			}
			if (result.m_bSubmitted)
			{
				uint enteredGamepadTextLength = SteamUtils.GetEnteredGamepadTextLength();
				if (SteamUtils.GetEnteredGamepadTextInput(out var pchText, enteredGamepadTextLength + 1))
				{
					Commit(tMP_InputField, Filter(tMP_InputField, pchText));
				}
			}
			Reselect(tMP_InputField);
		}

		private void OpenInGameKeyboard(TMP_InputField field)
		{
			Canvas canvas = field.GetComponentInParent<Canvas>()?.rootCanvas;
			Button button = FindKeyTemplate(field);
			if (canvas == null || button == null)
			{
				return;
			}
			editing = field;
			originalText = field.text ?? "";
			caps = originalText.Length == 0;
			field.DeactivateInputField();
			RectTransform rectTransform = (RectTransform)canvas.transform;
			keyboardRoot = new GameObject("Controller keyboard", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(Image));
			RectTransform rectTransform2 = (RectTransform)keyboardRoot.transform;
			rectTransform2.SetParent(rectTransform, worldPositionStays: false);
			rectTransform2.anchorMin = Vector2.zero;
			rectTransform2.anchorMax = Vector2.one;
			Vector2 offsetMin = (rectTransform2.offsetMax = Vector2.zero);
			rectTransform2.offsetMin = offsetMin;
			rectTransform2.SetAsLastSibling();
			Canvas component = keyboardRoot.GetComponent<Canvas>();
			component.overrideSorting = true;
			component.sortingOrder = 31000;
			keyboardRoot.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
			float num = (float)Rows[0].Length * 78f + (float)(Rows[0].Length - 1) * 10f + 48f;
			float num2 = 73f + (float)(Rows.Length + 1) * 54f + (float)Rows.Length * 10f + 48f;
			float y = rectTransform.InverseTransformPoint(field.transform.position).y;
			float num3 = rectTransform.rect.height * 0.5f;
			float num4 = 40f + num2 * 0.5f;
			float y2 = Mathf.Clamp((y < 0f) ? ((num3 + y) * 0.5f) : ((y - num3) * 0.5f), 0f - num3 + num4, num3 - num4);
			RectTransform parent = Frame(button, rectTransform2, "Keyboard panel", new Vector2(0f, y2), new Vector2(num, num2));
			float num5 = num2 * 0.5f - 24f;
			RectTransform rectTransform3 = Frame(button, parent, "Preview", new Vector2(0f, num5 - 29f), new Vector2(num - 48f, 58f));
			preview = rectTransform3.GetComponentInChildren<TMP_Text>(includeInactive: true);
			if (preview != null)
			{
				preview.gameObject.SetActive(value: true);
				preview.alignment = TextAlignmentOptions.MidlineLeft;
				preview.margin = new Vector4(18f, 0f, 18f, 0f);
				preview.textWrappingMode = TextWrappingModes.NoWrap;
				preview.overflowMode = TextOverflowModes.Ellipsis;
				GameLocalization.KeepOriginal(preview);
			}
			letterKeys.Clear();
			List<Button[]> list = new List<Button[]>();
			float rowTop = num5 - 58f - 15f;
			float left = (0f - num) * 0.5f + 24f;
			for (int i = 0; i < Rows.Length; i++)
			{
				Button[] array = new Button[Rows[i].Length];
				for (int j = 0; j < Rows[i].Length; j++)
				{
					char c = Rows[i][j];
					Button button2 = Key(button, parent, KeyPosition(left, rowTop, i, j, 1), 78f, c.ToString(), out var label);
					GameLocalization.KeepOriginal(label);
					char captured = c;
					button2.onClick.AddListener(() =>
					{
						Type(captured);
					});
					letterKeys.Add((button2, label, c));
					array[j] = button2;
				}
				list.Add(array);
			}
			int[] array2 = new int[4] { 2, 4, 2, 2 };
			string[] array3 = new string[4] { "Shift", "Space", "Delete", "Done" };
			Action[] array4 = new Action[4]
			{
				ToggleCaps,
				() =>
				{
					Type(' ');
				},
				Backspace,
				Done
			};
			Button[] array5 = new Button[Rows[0].Length];
			int num6 = 0;
			int num7 = 0;
			for (; num6 < array2.Length; num6++)
			{
				float width = (float)array2[num6] * 78f + (float)(array2[num6] - 1) * 10f;
				Button button3 = Key(button, parent, KeyPosition(left, rowTop, Rows.Length, num7, array2[num6]), width, GameLocalization.Text(array3[num6]), out var _);
				Action action = array4[num6];
				button3.onClick.AddListener(() =>
				{
					action();
				});
				for (int num8 = num7; num8 < num7 + array2[num6]; num8++)
				{
					array5[num8] = button3;
				}
				if (num6 == 0)
				{
					shiftKey = button3;
				}
				num7 += array2[num6];
			}
			list.Add(array5);
			Wire(list);
			RefreshLabels();
			EventSystem.current?.SetSelectedGameObject(list[1][0].gameObject);
		}

		private static Vector2 KeyPosition(float left, float rowTop, int row, int column, int span)
		{
			float x = left + (float)column * 88f + ((float)span * 78f + (float)(span - 1) * 10f) * 0.5f;
			float y = rowTop - (float)row * 64f - 27f;
			return new Vector2(x, y);
		}

		private static void Wire(List<Button[]> grid)
		{
			for (int i = 0; i < grid.Count; i++)
			{
				for (int j = 0; j < grid[i].Length; j++)
				{
					Button button = grid[i][j];
					if (j <= 0 || !(grid[i][j - 1] == button))
					{
						int k;
						for (k = j; k + 1 < grid[i].Length && grid[i][k + 1] == button; k++)
						{
						}
						int num = grid[i].Length;
						button.navigation = new Navigation
						{
							mode = Navigation.Mode.Explicit,
							selectOnLeft = grid[i][(j - 1 + num) % num],
							selectOnRight = grid[i][(k + 1) % num],
							selectOnUp = grid[(i - 1 + grid.Count) % grid.Count][j],
							selectOnDown = grid[(i + 1) % grid.Count][j]
						};
					}
				}
			}
		}

		private void UpdateKeyboard()
		{
			if (editing == null || !editing.gameObject.activeInHierarchy)
			{
				Close(keep: false);
				return;
			}
			Gamepad current = Gamepad.current;
			SteamInputRuntime steamInputRuntime = SteamInputRuntime.Instance;
			if ((current != null && current.buttonEast.wasPressedThisFrame) || (steamInputRuntime != null && steamInputRuntime.MenuBackPressedThisFrame) || (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame))
			{
				Close(keep: false);
				return;
			}
			if (current != null)
			{
				if (current.buttonWest.wasPressedThisFrame)
				{
					Backspace();
				}
				if (current.buttonNorth.wasPressedThisFrame)
				{
					Type(' ');
				}
				if (current.leftStickButton.wasPressedThisFrame)
				{
					ToggleCaps();
				}
				if (current.startButton.wasPressedThisFrame)
				{
					Done();
					return;
				}
			}
			GameObject gameObject = ((EventSystem.current != null) ? EventSystem.current.currentSelectedGameObject : null);
			if (EventSystem.current != null && (gameObject == null || !gameObject.transform.IsChildOf(keyboardRoot.transform)))
			{
				EventSystem.current.SetSelectedGameObject(letterKeys[Rows[0].Length].button.gameObject);
			}
			if (preview != null)
			{
				bool flag = Mathf.Repeat(Time.unscaledTime, 1f) < 0.55f;
				preview.text = Escape(editing.text) + (flag ? "|" : "<color=#0000>|</color>");
			}
		}

		private void Type(char character)
		{
			if (editing == null)
			{
				return;
			}
			if (caps && char.IsLetter(character))
			{
				character = char.ToUpperInvariant(character);
			}
			string text = editing.text ?? "";
			if (editing.characterLimit > 0 && text.Length >= editing.characterLimit)
			{
				return;
			}
			string text2 = Filter(editing, text + character);
			if (text2.Length != text.Length)
			{
				editing.text = text2;
				if (caps && char.IsLetter(character) && text.Length == 0)
				{
					caps = false;
					RefreshLabels();
				}
			}
		}

		private void Backspace()
		{
			if (!(editing == null) && !string.IsNullOrEmpty(editing.text))
			{
				editing.text = editing.text.Substring(0, editing.text.Length - 1);
			}
		}

		private void ToggleCaps()
		{
			caps = !caps;
			RefreshLabels();
		}

		private void Done()
		{
			TMP_InputField tMP_InputField = editing;
			Close(keep: true);
			if (tMP_InputField != null)
			{
				Commit(tMP_InputField, tMP_InputField.text);
			}
		}

		private void Close(bool keep)
		{
			TMP_InputField tMP_InputField = editing;
			if (!keep && tMP_InputField != null && tMP_InputField.text != originalText)
			{
				tMP_InputField.text = originalText;
			}
			if (keyboardRoot != null)
			{
				keyboardRoot.SetActive(value: false);
				UnityEngine.Object.Destroy(keyboardRoot);
			}
			keyboardRoot = null;
			editing = null;
			preview = null;
			shiftKey = null;
			letterKeys.Clear();
			closedFrame = Time.frameCount;
			if (tMP_InputField != null)
			{
				Reselect(tMP_InputField);
			}
		}

		private void RefreshLabels()
		{
			foreach (var letterKey in letterKeys)
			{
				TMP_Text item = letterKey.label;
				char item2 = letterKey.character;
				if (item != null)
				{
					item.text = (caps ? char.ToUpperInvariant(item2) : item2).ToString();
				}
			}
			if (shiftKey != null)
			{
				shiftKey.targetGraphic?.canvasRenderer.SetAlpha(caps ? 1f : 0.75f);
			}
		}

		private static void Commit(TMP_InputField field, string text)
		{
			if (field.text != text)
			{
				field.text = text;
			}
			field.onEndEdit?.Invoke(field.text);
			field.onSubmit?.Invoke(field.text);
		}

		private void Reselect(TMP_InputField field)
		{
			armed = field;
			if (field != null && field.gameObject.activeInHierarchy)
			{
				EventSystem.current?.SetSelectedGameObject(field.gameObject);
			}
		}

		public static string Filter(TMP_InputField field, string text)
		{
			if (string.IsNullOrEmpty(text))
			{
				return "";
			}
			StringBuilder stringBuilder = new StringBuilder(text.Length);
			for (int i = 0; i < text.Length; i++)
			{
				char c = text[i];
				if (field.characterValidation switch
				{
					TMP_InputField.CharacterValidation.Digit => char.IsDigit(c) ? 1 : 0, 
					TMP_InputField.CharacterValidation.Integer => (char.IsDigit(c) || (c == '-' && stringBuilder.Length == 0)) ? 1 : 0, 
					TMP_InputField.CharacterValidation.Decimal => (char.IsDigit(c) || c == '.' || (c == '-' && stringBuilder.Length == 0)) ? 1 : 0, 
					TMP_InputField.CharacterValidation.Alphanumeric => char.IsLetterOrDigit(c) ? 1 : 0, 
					_ => (!char.IsControl(c)) ? 1 : 0, 
				} == 0)
				{
					continue;
				}
				if (field.onValidateInput != null)
				{
					c = field.onValidateInput(stringBuilder.ToString(), stringBuilder.Length, c);
					if (c == '\0')
					{
						continue;
					}
				}
				stringBuilder.Append(c);
				if (field.characterLimit > 0 && stringBuilder.Length >= field.characterLimit)
				{
					break;
				}
			}
			return stringBuilder.ToString();
		}

		private static string Escape(string text)
		{
			return (text ?? "").Replace("<", "<noparse><</noparse>");
		}

		private static Button FindKeyTemplate(TMP_InputField field)
		{
			Button button = null;
			Transform parent = field.transform.parent;
			while (parent != null)
			{
				Button button2 = null;
				Button[] componentsInChildren = parent.GetComponentsInChildren<Button>(includeInactive: false);
				foreach (Button button3 in componentsInChildren)
				{
					TMP_Text componentInChildren = button3.GetComponentInChildren<TMP_Text>(includeInactive: true);
					if (!(button3.GetComponent<CarouselStepper>() != null) && !(componentInChildren == null) && button3.targetGraphic is Image)
					{
						if ((object)button == null)
						{
							button = button3;
						}
						if (button3.IsInteractable() && IsNeutral(componentInChildren.color) && (button2 == null || button3.transform.childCount < button2.transform.childCount))
						{
							button2 = button3;
						}
					}
				}
				if (button2 != null)
				{
					return button2;
				}
				parent = parent.parent;
			}
			return button;
		}

		private static bool IsNeutral(Color color)
		{
			Color.RGBToHSV(color, out var _, out var S, out var V);
			if (S < 0.2f)
			{
				return V > 0.6f;
			}
			return false;
		}

		private static RectTransform Frame(Button template, RectTransform parent, string name, Vector2 position, Vector2 size)
		{
			GameObject gameObject = Clone(template, parent, name, position, size);
			Button component = gameObject.GetComponent<Button>();
			bool flag = component.transition == Selectable.Transition.ColorTint;
			component.transition = Selectable.Transition.None;
			component.interactable = false;
			Graphic targetGraphic = component.targetGraphic;
			if ((object)targetGraphic != null)
			{
				Color color = (flag ? (targetGraphic.color * component.colors.normalColor * component.colors.colorMultiplier) : targetGraphic.color);
				targetGraphic.color = new Color(color.r, color.g, color.b, 1f);
				targetGraphic.canvasRenderer.SetColor(Color.white);
			}
			MonoBehaviour[] components = gameObject.GetComponents<MonoBehaviour>();
			foreach (MonoBehaviour monoBehaviour in components)
			{
				if (!(monoBehaviour is Graphic) && !(monoBehaviour is BaseMeshEffect))
				{
					UnityEngine.Object.Destroy(monoBehaviour);
				}
			}
			TMP_Text componentInChildren = gameObject.GetComponentInChildren<TMP_Text>(includeInactive: true);
			if (componentInChildren != null)
			{
				componentInChildren.text = "";
			}
			return (RectTransform)gameObject.transform;
		}

		private static Button Key(Button template, RectTransform parent, Vector2 position, float width, string caption, out TMP_Text label)
		{
			GameObject gameObject = Clone(template, parent, "Key " + caption, position, new Vector2(width, 54f));
			Button component = gameObject.GetComponent<Button>();
			component.onClick = new Button.ButtonClickedEvent();
			component.interactable = true;
			label = gameObject.GetComponentInChildren<TMP_Text>(includeInactive: true);
			if (label != null)
			{
				label.text = caption;
				label.enableAutoSizing = true;
				label.fontSizeMax = Mathf.Max(label.fontSize, 26f);
				label.fontSizeMin = 12f;
			}
			return component;
		}

		private static GameObject Clone(Button template, RectTransform parent, string name, Vector2 position, Vector2 size)
		{
			GameObject gameObject = UnityEngine.Object.Instantiate(template.gameObject, parent, worldPositionStays: false);
			gameObject.name = name;
			gameObject.SetActive(value: true);
			TMP_Text componentInChildren = gameObject.GetComponentInChildren<TMP_Text>(includeInactive: true);
			foreach (Transform item in gameObject.transform)
			{
				if ((componentInChildren == null || !componentInChildren.transform.IsChildOf(item)) && item.name.IndexOf("Border", StringComparison.OrdinalIgnoreCase) < 0)
				{
					UnityEngine.Object.Destroy(item.gameObject);
				}
			}
			MonoBehaviour[] componentsInChildren = gameObject.GetComponentsInChildren<MonoBehaviour>(includeInactive: true);
			foreach (MonoBehaviour monoBehaviour in componentsInChildren)
			{
				if (!(monoBehaviour is Graphic) && !(monoBehaviour is Selectable) && !(monoBehaviour is BaseMeshEffect) && !(monoBehaviour is ProductionUiSfxRelay) && !(monoBehaviour is UiHoverTextGrow))
				{
					UnityEngine.Object.Destroy(monoBehaviour);
				}
			}
			RectTransform obj = (RectTransform)gameObject.transform;
			Vector2 vector = (obj.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (obj.anchorMax = vector);
			obj.anchorMin = anchorMin;
			obj.anchoredPosition = position;
			obj.sizeDelta = size;
			obj.localScale = Vector3.one;
			obj.localRotation = Quaternion.identity;
			return gameObject;
		}
	}
}
