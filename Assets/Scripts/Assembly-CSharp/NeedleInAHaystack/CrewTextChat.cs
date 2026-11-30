using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	public sealed class CrewTextChat : MonoBehaviour
	{
		private struct Line
		{
			public string Text;

			public float Arrived;
		}

		public const string Placeholder = "Say something to your crew";

		private readonly List<Line> lines = new List<Line>();

		private GameObject canvas;

		private RectTransform logRoot;

		private GameObject backdrop;

		private RectTransform inputRoot;

		private TMP_InputField input;

		private TMP_Text placeholder;

		private readonly List<TMP_Text> labels = new List<TMP_Text>();

		private PhysicsPlayerController owner;

		private bool open;

		private bool shown = true;

		private bool styled;

		private int closedFrame = -1;

		public static CrewTextChat Active { get; private set; }

		public static bool IsLocalOpen
		{
			get
			{
				if (Active != null)
				{
					return Active.open;
				}
				return false;
			}
		}

		public bool ClosedThisFrame => closedFrame == Time.frameCount;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Active = null;
		}

		private void Awake()
		{
			if (Active == null)
			{
				Active = this;
			}
		}

		public void Open(PhysicsPlayerController player)
		{
			if (!(player == null) && player.IsOwner && player.IsSpawned)
			{
				if (canvas == null)
				{
					Build();
				}
				owner = player;
				open = true;
				Active = this;
				input.text = string.Empty;
				inputRoot.gameObject.SetActive(value: true);
				backdrop.SetActive(value: true);
				owner.SetMenuInputMode(active: true);
				Focus();
				Refresh();
			}
		}

		public void Close()
		{
			if (open)
			{
				open = false;
				closedFrame = Time.frameCount;
				if (input != null)
				{
					input.DeactivateInputField();
					input.text = string.Empty;
				}
				if (inputRoot != null)
				{
					inputRoot.gameObject.SetActive(value: false);
				}
				if (backdrop != null)
				{
					backdrop.SetActive(value: false);
				}
				if (EventSystem.current != null && input != null && EventSystem.current.currentSelectedGameObject == input.gameObject)
				{
					EventSystem.current.SetSelectedGameObject(null);
				}
				if (owner != null && owner.IsOwner)
				{
					owner.SetMenuInputMode(active: false);
				}
				owner = null;
				Refresh();
			}
		}

		public void SetShown(bool value)
		{
			if (shown != value)
			{
				shown = value;
				if (!value)
				{
					Close();
				}
				if (canvas != null)
				{
					canvas.SetActive(value);
				}
			}
		}

		public void Clear()
		{
			Close();
			lines.Clear();
			Refresh();
		}

		public void Receive(string name, Color nameColor, string text)
		{
			text = CrewTextChatPolicy.Sanitize(text);
			if (text.Length != 0)
			{
				if (canvas == null)
				{
					Build();
				}
				string text2 = CrewTextChatPolicy.EscapeRichText(CrewTextChatPolicy.Sanitize(name));
				lines.Add(new Line
				{
					Text = "<color=#" + ColorUtility.ToHtmlStringRGB(nameColor) + ">" + text2 + "</color>: " + CrewTextChatPolicy.EscapeRichText(text),
					Arrived = Time.unscaledTime
				});
				while (lines.Count > 12)
				{
					lines.RemoveAt(0);
				}
				GameplayEventSfx.PlayLocalUiEvent(GameplaySfxEvent.ColorCustomizationSelect, 0.9f, 0.35f);
				Refresh();
			}
		}

		private void Submit(string text)
		{
			string text2 = CrewTextChatPolicy.Sanitize(text);
			PhysicsPlayerController physicsPlayerController = owner;
			Close();
			if (text2.Length > 0 && physicsPlayerController != null)
			{
				physicsPlayerController.SendTextChatOwner(text2);
			}
		}

		private void Focus()
		{
			if (!(input == null))
			{
				EventSystem.current?.SetSelectedGameObject(input.gameObject);
				input.ActivateInputField();
			}
		}

		private void Update()
		{
			if (open)
			{
				if (owner == null || !owner.IsSpawned || owner.IsCollapsed)
				{
					Close();
				}
				else if (!input.isFocused && !ControllerTextEntry.IsOpen)
				{
					Focus();
				}
			}
			if (lines.Count > 0)
			{
				Refresh();
			}
		}

		private void OnDestroy()
		{
			Close();
			if (canvas != null)
			{
				Object.Destroy(canvas);
			}
			if (Active == this)
			{
				Active = null;
			}
			GameLocalization.LanguageChanged -= RefreshLanguage;
		}

		private void Refresh()
		{
			if (canvas == null)
			{
				return;
			}
			int num = (open ? 12 : 6);
			int num2 = Mathf.Max(0, lines.Count - num);
			float unscaledTime = Time.unscaledTime;
			for (int i = 0; i < labels.Count; i++)
			{
				int num3 = lines.Count - 1 - i;
				TMP_Text tMP_Text = labels[i];
				if (num3 < num2 || num3 < 0)
				{
					if (tMP_Text.gameObject.activeSelf)
					{
						tMP_Text.gameObject.SetActive(value: false);
					}
					continue;
				}
				float num4 = CrewTextChatPolicy.Alpha(unscaledTime - lines[num3].Arrived, open);
				bool flag = num4 > 0.001f;
				if (tMP_Text.gameObject.activeSelf != flag)
				{
					tMP_Text.gameObject.SetActive(flag);
				}
				if (flag)
				{
					if ((object)tMP_Text.text != lines[num3].Text)
					{
						tMP_Text.text = lines[num3].Text;
					}
					tMP_Text.alpha = num4;
				}
			}
		}

		private void RefreshLanguage()
		{
			if (canvas == null)
			{
				return;
			}
			foreach (TMP_Text label in labels)
			{
				GameUiTypography.Apply(label);
			}
			if (input != null)
			{
				GameUiTypography.Apply(input.textComponent);
			}
			if (placeholder != null)
			{
				GameUiTypography.Apply(placeholder);
				placeholder.text = GameLocalization.Text("Say something to your crew");
			}
		}

		private void Build()
		{
			canvas = new GameObject("Crew text chat", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
			canvas.transform.SetParent(base.transform, worldPositionStays: false);
			Canvas component = canvas.GetComponent<Canvas>();
			component.renderMode = RenderMode.ScreenSpaceOverlay;
			component.sortingOrder = 150;
			CanvasScaler component2 = canvas.GetComponent<CanvasScaler>();
			component2.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			component2.referenceResolution = new Vector2(1920f, 1080f);
			component2.matchWidthOrHeight = 0.5f;
			ProductionCanvasView productionCanvasView = Object.FindFirstObjectByType<ProductionCanvasView>();
			Sprite panel = null;
			Sprite outline = null;
			Material material = null;
			Color color = Color.white;
			styled = productionCanvasView != null && productionCanvasView.SettingsBorderArtReady && productionCanvasView.TryGetTutorialStyle(out panel, out outline, out material, out color, out var _, out var _);
			RectTransform rectTransform = Rect(canvas.transform, "Chat", new Vector2(0f, 0f), new Vector2(0f, 0f));
			Vector2 vector = (rectTransform.pivot = Vector2.zero);
			Vector2 anchorMin = (rectTransform.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			rectTransform.anchoredPosition = new Vector2(36f, 250f);
			rectTransform.sizeDelta = new Vector2(660f, 470f);
			RectTransform rectTransform2 = Rect(rectTransform, "Backdrop", Vector2.zero, Vector2.zero);
			Stretch(rectTransform2);
			backdrop = rectTransform2.gameObject;
			Image image = backdrop.AddComponent<Image>();
			image.raycastTarget = false;
			if (styled)
			{
				image.sprite = panel;
				image.type = Image.Type.Sliced;
				image.material = material;
				image.color = color;
			}
			else
			{
				image.color = new Color32(20, 31, 36, 200);
			}
			logRoot = Rect(rectTransform, "Lines", Vector2.zero, Vector2.zero);
			logRoot.anchorMin = new Vector2(0f, 0f);
			logRoot.anchorMax = new Vector2(1f, 1f);
			logRoot.offsetMin = new Vector2(22f, 78f);
			logRoot.offsetMax = new Vector2(-22f, -18f);
			VerticalLayoutGroup verticalLayoutGroup = logRoot.gameObject.AddComponent<VerticalLayoutGroup>();
			verticalLayoutGroup.childAlignment = TextAnchor.LowerLeft;
			verticalLayoutGroup.childControlHeight = true;
			verticalLayoutGroup.childControlWidth = true;
			verticalLayoutGroup.childForceExpandHeight = false;
			verticalLayoutGroup.childForceExpandWidth = true;
			verticalLayoutGroup.spacing = 4f;
			verticalLayoutGroup.reverseArrangement = true;
			for (int i = 0; i < 12; i++)
			{
				TMP_Text tMP_Text = Label(logRoot, "Line " + i, 25f);
				tMP_Text.richText = true;
				tMP_Text.textWrappingMode = TextWrappingModes.Normal;
				tMP_Text.alignment = TextAlignmentOptions.BottomLeft;
				GameLocalization.KeepOriginal(tMP_Text);
				HudOutline.Text(tMP_Text);
				tMP_Text.gameObject.SetActive(value: false);
				labels.Add(tMP_Text);
			}
			inputRoot = Rect(rectTransform, "Message input", Vector2.zero, Vector2.zero);
			inputRoot.anchorMin = new Vector2(0f, 0f);
			inputRoot.anchorMax = new Vector2(1f, 0f);
			inputRoot.pivot = new Vector2(0.5f, 0f);
			inputRoot.offsetMin = new Vector2(18f, 16f);
			inputRoot.offsetMax = new Vector2(-18f, 70f);
			Image image2 = inputRoot.gameObject.AddComponent<Image>();
			image2.color = (styled ? Color.white : ((Color)new Color32(237, 236, 222, byte.MaxValue)));
			RectTransform rectTransform3 = Rect(inputRoot, "Viewport", Vector2.zero, Vector2.zero);
			rectTransform3.anchorMin = Vector2.zero;
			rectTransform3.anchorMax = Vector2.one;
			rectTransform3.offsetMin = new Vector2(16f, 6f);
			rectTransform3.offsetMax = new Vector2(-16f, -6f);
			rectTransform3.gameObject.AddComponent<RectMask2D>();
			TMP_Text tMP_Text2 = Label(rectTransform3, "Text", 25f);
			Stretch(tMP_Text2.rectTransform);
			tMP_Text2.richText = false;
			tMP_Text2.alignment = TextAlignmentOptions.MidlineLeft;
			tMP_Text2.textWrappingMode = TextWrappingModes.NoWrap;
			tMP_Text2.color = (styled ? Color.white : ((Color)new Color32(20, 30, 35, byte.MaxValue)));
			GameLocalization.KeepOriginal(tMP_Text2);
			placeholder = Label(rectTransform3, "Placeholder", 25f);
			Stretch(placeholder.rectTransform);
			placeholder.alignment = TextAlignmentOptions.MidlineLeft;
			placeholder.textWrappingMode = TextWrappingModes.NoWrap;
			placeholder.color = (styled ? new Color(1f, 1f, 1f, 0.55f) : new Color(0.08f, 0.12f, 0.14f, 0.55f));
			placeholder.text = "Say something to your crew";
			input = inputRoot.gameObject.AddComponent<TMP_InputField>();
			if (styled)
			{
				input.targetGraphic = image2;
			}
			input.textViewport = rectTransform3;
			input.textComponent = tMP_Text2;
			input.placeholder = placeholder;
			input.characterLimit = 120;
			input.lineType = TMP_InputField.LineType.SingleLine;
			input.richText = false;
			input.customCaretColor = true;
			input.caretColor = tMP_Text2.color;
			input.onSubmit.AddListener(Submit);
			if (styled)
			{
				productionCanvasView.SkinBorderArtPanel(rectTransform2);
				productionCanvasView.SkinBorderArtControl(input, "WideFieldBorder");
			}
			inputRoot.gameObject.SetActive(value: false);
			backdrop.SetActive(value: false);
			canvas.SetActive(shown);
			GameLocalization.LanguageChanged += RefreshLanguage;
			RefreshLanguage();
		}

		private static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size)
		{
			RectTransform obj = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
			obj.SetParent(parent, worldPositionStays: false);
			Vector2 vector = (obj.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (obj.anchorMax = vector);
			obj.anchorMin = anchorMin;
			obj.anchoredPosition = position;
			obj.sizeDelta = size;
			return obj;
		}

		private static void Stretch(RectTransform rect)
		{
			rect.anchorMin = Vector2.zero;
			rect.anchorMax = Vector2.one;
			Vector2 offsetMin = (rect.offsetMax = Vector2.zero);
			rect.offsetMin = offsetMin;
		}

		private static TMP_Text Label(Transform parent, string name, float fontSize)
		{
			TextMeshProUGUI textMeshProUGUI = Rect(parent, name, Vector2.zero, new Vector2(600f, 32f)).gameObject.AddComponent<TextMeshProUGUI>();
			textMeshProUGUI.font = GameUiTypography.MainFont;
			textMeshProUGUI.fontSize = fontSize;
			textMeshProUGUI.color = Color.white;
			textMeshProUGUI.raycastTarget = false;
			return textMeshProUGUI;
		}
	}
}
