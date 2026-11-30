using System;
using System.Collections;
using System.Globalization;
using System.Text;
using Steamworks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	public sealed class PlayerFeedbackForm : MonoBehaviour
	{
		[Serializable]
		private sealed class Payload
		{
			public int schema = 1;

			public string steamId;

			public string version;

			public string message;

			public uint appId;

			public int rating;
		}

		public const int MaximumMessageLength = 2000;

		private GameObject canvas;

		private PhysicsPlayerController owner;

		private TMP_InputField message;

		private TMP_Text status;

		private TMP_Text count;

		private Button up;

		private Button down;

		private Button submit;

		private Button back;

		private int rating;

		private bool sending;

		private bool submitted;

		private string account;

		private uint appId;

		private UnityWebRequest request;

		private string statusSource = "";

		private bool styled;

		private TMP_Text upLabel;

		private TMP_Text downLabel;

		private static readonly Color UpCaption = new Color32(164, 224, 176, byte.MaxValue);

		private static readonly Color UpChosenCaption = new Color32(34, 104, 54, byte.MaxValue);

		private static readonly Color DownCaption = new Color32(244, 166, 156, byte.MaxValue);

		private static readonly Color DownChosenCaption = new Color32(156, 42, 34, byte.MaxValue);

		public static PlayerFeedbackForm Active { get; private set; }

		public static bool IsLocalOpen
		{
			get
			{
				if (Active != null && Active.canvas != null)
				{
					return Active.canvas.activeSelf;
				}
				return false;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Active = null;
		}

		public void Open(PhysicsPlayerController player)
		{
			if (!(player == null) && player.IsOwner && player.IsSpawned)
			{
				if (Active != null && Active != this)
				{
					Active.Close();
				}
				owner = player;
				Active = this;
				if (canvas == null)
				{
					Build();
				}
				canvas.SetActive(value: true);
				owner.SetMenuInputMode(active: true);
				bool flag = TryGetSteamAccount(out var steamId, out var currentApp);
				if (account != steamId)
				{
					account = steamId;
					appId = currentApp;
					rating = 0;
					message.text = "";
					submitted = flag && global::RecoveryPrefs.GetInt("feedback-submitted-" + account, 0) == 1;
				}
				if (!sending)
				{
					SetStatus(submitted ? "You have already submitted feedback. Thank you!" : "");
				}
				RefreshControls();
				EventSystem.current?.SetSelectedGameObject((submitted ? back : up).gameObject);
			}
		}

		private static bool TryGetSteamAccount(out string steamId, out uint currentApp)
		{
			steamId = "";
			currentApp = 0u;
			SteamLobbySessionAdapter steamLobbySessionAdapter = UnityEngine.Object.FindFirstObjectByType<SteamLobbySessionAdapter>();
			if (steamLobbySessionAdapter == null || !steamLobbySessionAdapter.IsAvailable)
			{
				return false;
			}
			currentApp = SteamUtils.GetAppID().m_AppId;
			if (!SteamLobbySessionAdapter.IsSupportedSteamBuildAppId(currentApp))
			{
				return false;
			}
			steamId = SteamUser.GetSteamID().m_SteamID.ToString(CultureInfo.InvariantCulture);
			return steamId.Length == 17;
		}

		public void Close()
		{
			if (canvas != null)
			{
				canvas.SetActive(value: false);
			}
			if (Active == this)
			{
				Active = null;
			}
			if (owner != null && owner.IsOwner)
			{
				owner.SetMenuInputMode(active: false);
			}
			owner = null;
		}

		private void Update()
		{
			if (IsLocalOpen && !(Active != this) && (owner == null || !owner.IsSpawned || owner.IsCollapsed || (CampaignVanHub.Active != null && CampaignVanHub.Active.IsTransitionMaskActive)))
			{
				Close();
			}
		}

		private void OnDestroy()
		{
			Close();
			request?.Abort();
			if (canvas != null)
			{
				UnityEngine.Object.Destroy(canvas);
			}
			GameLocalization.LanguageChanged -= RefreshLanguage;
		}

		private void Choose(int value)
		{
			if (!sending && !submitted)
			{
				rating = value;
				RefreshControls();
			}
		}

		private void RefreshControls()
		{
			bool flag = !sending && !submitted;
			Button button = up;
			Button button2 = down;
			bool flag2 = (message.interactable = flag);
			bool interactable = (button2.interactable = flag2);
			button.interactable = interactable;
			submit.interactable = flag && rating != 0 && !string.IsNullOrEmpty(account);
			if (styled)
			{
				ProductionCanvasView.SetSelectedFill(up, upLabel, rating == 1);
				ProductionCanvasView.SetSelectedFill(down, downLabel, rating == -1);
				if (upLabel != null)
				{
					upLabel.color = ((rating == 1) ? UpChosenCaption : UpCaption);
				}
				if (downLabel != null)
				{
					downLabel.color = ((rating == -1) ? DownChosenCaption : DownCaption);
				}
			}
			else
			{
				up.image.color = ((rating == 1) ? new Color32(99, 171, 113, byte.MaxValue) : new Color32(62, 126, 78, byte.MaxValue));
				down.image.color = ((rating == -1) ? new Color32(214, 86, 74, byte.MaxValue) : new Color32(170, 57, 48, byte.MaxValue));
				SetRatingOutline(up, rating == 1);
				SetRatingOutline(down, rating == -1);
			}
		}

		private static void SetRatingOutline(Button button, bool selected)
		{
			Outline component = button.GetComponent<Outline>();
			component.effectColor = (selected ? Color.white : new Color(1f, 1f, 1f, 0.3f));
			component.effectDistance = (selected ? new Vector2(4f, -4f) : new Vector2(1f, -1f));
		}

		private void SetStatus(string source)
		{
			statusSource = source;
			status.text = GameLocalization.Text(source);
		}

		private void RefreshLanguage()
		{
			if (!(canvas == null))
			{
				GameUiTypography.Apply(canvas.transform);
				status.text = GameLocalization.Text(statusSource);
			}
		}

		private void Submit()
		{
			if (!sending && !submitted && rating != 0 && !string.IsNullOrEmpty(account))
			{
				if (!TryGetSteamAccount(out var steamId, out var currentApp) || account != steamId || appId != currentApp)
				{
					SetStatus("Could not send feedback. Please try again.");
				}
				else
				{
					StartCoroutine(Send());
				}
			}
		}

		private IEnumerator Send()
		{
			sending = true;
			SetStatus("Sending feedback...");
			RefreshControls();
			EventSystem.current?.SetSelectedGameObject(back.gameObject);
			string text = Resources.Load<TextAsset>("FeedbackEndpoint")?.text.Trim();
			if (!ValidEndpoint(text))
			{
				sending = false;
				SetStatus("Could not send feedback. Please try again.");
				RefreshControls();
				yield break;
			}
			Payload obj = new Payload
			{
				steamId = account,
				appId = appId,
				rating = rating,
				message = message.text.Trim(),
				version = Application.version
			};
			using (UnityWebRequest upload = new UnityWebRequest(text, "POST"))
			{
				request = upload;
				upload.timeout = 20;
				upload.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(obj)));
				upload.downloadHandler = new DownloadHandlerBuffer();
				upload.SetRequestHeader("Content-Type", "application/json");
				yield return upload.SendWebRequest();
				request = null;
				if (upload.responseCode == 201 || upload.responseCode == 409)
				{
					submitted = true;
					global::RecoveryPrefs.SetInt("feedback-submitted-" + account, 1);
					global::RecoveryPrefs.Save();
					SetStatus((upload.responseCode == 201) ? "Thank you for your feedback!" : "You have already submitted feedback. Thank you!");
					if (IsLocalOpen && Active == this)
					{
						EventSystem.current?.SetSelectedGameObject(back.gameObject);
					}
				}
				else
				{
					SetStatus("Could not send feedback. Please try again.");
				}
			}
			sending = false;
			RefreshControls();
		}

		internal static bool ValidEndpoint(string endpoint)
		{
			if (Uri.TryCreate(endpoint, UriKind.Absolute, out var result) && result.Scheme == "https" && string.IsNullOrEmpty(result.UserInfo))
			{
				return result.AbsolutePath == "/v1/feedback";
			}
			return false;
		}

		private void Build()
		{
			canvas = new GameObject("Player feedback", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
			canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
			canvas.GetComponent<Canvas>().sortingOrder = 1800;
			CanvasScaler component = canvas.GetComponent<CanvasScaler>();
			component.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			component.referenceResolution = new Vector2(1920f, 1080f);
			component.matchWidthOrHeight = 0.5f;
			RectTransform rectTransform = Rect(canvas.transform, "Backdrop", Vector2.zero, Vector2.zero);
			rectTransform.anchorMin = Vector2.zero;
			rectTransform.anchorMax = Vector2.one;
			rectTransform.gameObject.AddComponent<Image>().color = ProductionCanvasView.MenuBackdropColor;
			ProductionCanvasView productionCanvasView = UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>();
			Sprite panel = null;
			Sprite outline = null;
			Material material = null;
			Color color = Color.white;
			styled = productionCanvasView != null && productionCanvasView.SettingsBorderArtReady && productionCanvasView.TryGetTutorialStyle(out panel, out outline, out material, out color, out var _, out var _);
			RectTransform rectTransform2 = Rect(canvas.transform, "Feedback panel", Vector2.zero, new Vector2(850f, 700f));
			Image image = rectTransform2.gameObject.AddComponent<Image>();
			if (styled)
			{
				image.sprite = panel;
				image.type = Image.Type.Sliced;
				image.material = material;
				image.color = color;
			}
			else
			{
				image.color = new Color32(20, 31, 36, 250);
				Outline outline2 = rectTransform2.gameObject.AddComponent<Outline>();
				outline2.effectColor = Color.white;
				outline2.effectDistance = new Vector2(2f, -2f);
			}
			Label(rectTransform2, "Feedback", new Vector2(0f, 284f), new Vector2(760f, 64f), 44f);
			Label(rectTransform2, "How are you enjoying the game?", new Vector2(0f, 218f), new Vector2(760f, 50f), 28f);
			up = Button(rectTransform2, "Up", new Vector2(-172f, 140f), new Vector2(300f, 70f), () =>
			{
				Choose(1);
			});
			down = Button(rectTransform2, "Down", new Vector2(172f, 140f), new Vector2(300f, 70f), () =>
			{
				Choose(-1);
			});
			upLabel = up.GetComponentInChildren<TMP_Text>(includeInactive: true);
			downLabel = down.GetComponentInChildren<TMP_Text>(includeInactive: true);
			Label(rectTransform2, "Message (optional)", new Vector2(0f, 68f), new Vector2(700f, 32f), 23f).alignment = TextAlignmentOptions.Left;
			RectTransform rectTransform3 = Rect(rectTransform2, "Message input", new Vector2(0f, -50f), new Vector2(710f, 188f));
			Image image2 = rectTransform3.gameObject.AddComponent<Image>();
			image2.color = (styled ? Color.white : ((Color)new Color32(237, 236, 222, byte.MaxValue)));
			RectTransform rectTransform4 = Rect(rectTransform3, "Viewport", Vector2.zero, new Vector2(674f, 158f));
			rectTransform4.gameObject.AddComponent<RectMask2D>();
			TMP_Text tMP_Text = Label(rectTransform4, "", Vector2.zero, new Vector2(674f, 158f), 24f);
			tMP_Text.alignment = TextAlignmentOptions.TopLeft;
			tMP_Text.richText = false;
			tMP_Text.color = (styled ? Color.white : ((Color)new Color32(20, 30, 35, byte.MaxValue)));
			message = rectTransform3.gameObject.AddComponent<TMP_InputField>();
			if (styled)
			{
				message.targetGraphic = image2;
			}
			message.textViewport = rectTransform4;
			message.textComponent = tMP_Text;
			message.characterLimit = 2000;
			GameLocalization.KeepOriginal(tMP_Text);
			message.lineType = TMP_InputField.LineType.MultiLineNewline;
			message.customCaretColor = true;
			message.caretColor = tMP_Text.color;
			count = Label(rectTransform2, "", new Vector2(0f, -165f), new Vector2(710f, 26f), 17f);
			count.alignment = TextAlignmentOptions.Right;
			message.onValueChanged.AddListener((string value) =>
			{
				count.text = value.Length + " / " + 2000;
			});
			count.text = "0 / " + 2000;
			status = Label(rectTransform2, "", new Vector2(0f, -228f), new Vector2(770f, 48f), 20f);
			back = Button(rectTransform2, "Back", new Vector2(-230f, -290f), new Vector2(230f, 52f), Close);
			submit = Button(rectTransform2, "Submit", new Vector2(230f, -290f), new Vector2(230f, 52f), Submit);
			if (styled)
			{
				productionCanvasView.SkinBorderArtPanel(rectTransform2);
				Button[] array = new Button[4] { up, down, back, submit };
				foreach (Button control in array)
				{
					productionCanvasView.SkinBorderArtControl(control, "FooterButtonBorder");
					MenuFocusRing.Attach(control, outline);
				}
				productionCanvasView.SkinBorderArtControl(message, "WideFieldBorder");
			}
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

		private static TMP_Text Label(Transform parent, string source, Vector2 position, Vector2 size, float fontSize)
		{
			TextMeshProUGUI textMeshProUGUI = Rect(parent, (source.Length > 0) ? source : "Text", position, size).gameObject.AddComponent<TextMeshProUGUI>();
			textMeshProUGUI.font = GameUiTypography.MainFont;
			textMeshProUGUI.fontSize = fontSize;
			textMeshProUGUI.color = Color.white;
			textMeshProUGUI.text = source;
			textMeshProUGUI.alignment = TextAlignmentOptions.Center;
			textMeshProUGUI.raycastTarget = false;
			textMeshProUGUI.enableAutoSizing = true;
			textMeshProUGUI.fontSizeMin = fontSize * 0.75f;
			textMeshProUGUI.fontSizeMax = fontSize;
			if (source.Length > 0)
			{
				GameUiTypography.Apply(textMeshProUGUI);
			}
			return textMeshProUGUI;
		}

		private static Button Button(Transform parent, string source, Vector2 position, Vector2 size, UnityAction action)
		{
			RectTransform rectTransform = Rect(parent, source, position, size);
			Image image = rectTransform.gameObject.AddComponent<Image>();
			image.color = new Color32(42, 54, 58, byte.MaxValue);
			Outline outline = rectTransform.gameObject.AddComponent<Outline>();
			outline.effectColor = Color.white;
			outline.effectDistance = new Vector2(1.5f, -1.5f);
			Button button = rectTransform.gameObject.AddComponent<Button>();
			button.targetGraphic = image;
			ColorBlock colors = button.colors;
			colors.highlightedColor = new Color(1.3f, 1.3f, 1.3f);
			colors.selectedColor = new Color(1.3f, 1.3f, 1.3f);
			button.colors = colors;
			button.onClick.AddListener(() =>
			{
				GameplayEventSfx.PlayLocalUiEvent(GameplaySfxEvent.ColorCustomizationSelect, 1f, 0.55f);
			});
			button.onClick.AddListener(action);
			Label(rectTransform, source, Vector2.zero, size - new Vector2(28f, 8f), 28f);
			return button;
		}
	}
}
