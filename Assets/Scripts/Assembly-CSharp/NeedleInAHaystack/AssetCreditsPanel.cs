using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(1100)]
	public sealed class AssetCreditsPanel : MonoBehaviour
	{
		private ProductionCanvasView view;

		private RectTransform overlay;

		private RectTransform viewport;

		private RectTransform content;

		private Button icon;

		private Button back;

		private TMP_Text heading;

		private TMP_Text development;

		private TMP_Text capsuleArt;

		private TMP_Text communityManager;

		private TMP_Text playtesterThanks;

		internal const string Developer = "Jahvin";

		internal const string CapsuleArtist = "Josed Luna";

		internal const string CommunityManager = "Zypher";

		internal static readonly string[] Playtesters = new string[27]
		{
			"e1oc_", "BigBird", "drCerulean", "Cali", "Karmin", "Elliott", "Alex", "IShowFornit", "astroknot0401", "Osinator",
			"henishh", "Ninjo", "cziterek", "Xela_Hister", "CougarBaguette", "x61", "TheBFGiant", "Itzmeshon", "Evan", "scottia",
			"Noone", "CrsntMoon", "niklas", "Müller Yogurt", "hQ1uB", "mw", "Buddy"
		};

		private readonly List<(Button button, bool interactable)> suspended = new List<(Button, bool)>();

		private float rollPosition;

		private Canvas versionCanvas;

		private bool versionCanvasWasEnabled;

		public bool IsOpen
		{
			get
			{
				if (overlay != null)
				{
					return overlay.gameObject.activeSelf;
				}
				return false;
			}
		}

		public static void Install(ProductionCanvasView view, CanvasGroup mainMenu)
		{
			if (Application.isPlaying && !(mainMenu == null) && !(mainMenu.GetComponent<AssetCreditsPanel>() != null))
			{
				AssetCreditsPanel assetCreditsPanel = mainMenu.gameObject.AddComponent<AssetCreditsPanel>();
				assetCreditsPanel.view = view;
				assetCreditsPanel.icon = assetCreditsPanel.MakeButton(mainMenu.transform, "Credits", "i", new Vector2(-48f, 84f), new Vector2(46f, 46f), assetCreditsPanel.Open);
				RectTransform obj = (RectTransform)assetCreditsPanel.icon.transform;
				Vector2 anchorMin = (((RectTransform)assetCreditsPanel.icon.transform).anchorMax = new Vector2(1f, 0f));
				obj.anchorMin = anchorMin;
				GameLocalization.KeepOriginal(assetCreditsPanel.icon.GetComponentInChildren<TMP_Text>());
				Sprite sprite = global::RecoveryArt.LoadSprite("UI/MinimalIcons/CreditsInfo");
				if ((object)sprite != null)
				{
					assetCreditsPanel.icon.GetComponentInChildren<TMP_Text>().gameObject.SetActive(value: false);
					RectTransform rectTransform = Rect(assetCreditsPanel.icon.transform, "Credits icon", Vector2.zero, new Vector2(30f, 30f));
					Vector2 vector2 = (rectTransform.pivot = new Vector2(0.5f, 0.5f));
					anchorMin = (rectTransform.anchorMax = vector2);
					rectTransform.anchorMin = anchorMin;
					Image image = rectTransform.gameObject.AddComponent<Image>();
					image.sprite = sprite;
					image.preserveAspect = true;
					image.raycastTarget = false;
					image.color = Color.white;
				}
				view.SkinBorderArtControl(assetCreditsPanel.icon, "ValueBoxBorder");
				GameLocalization.LanguageChanged += assetCreditsPanel.RefreshLanguage;
			}
		}

		public void Open()
		{
			if (IsOpen)
			{
				return;
			}
			if (overlay == null)
			{
				BuildRoll();
			}
			suspended.Clear();
			Button[] componentsInChildren = base.transform.GetComponentsInChildren<Button>(includeInactive: true);
			foreach (Button button in componentsInChildren)
			{
				if (!button.transform.IsChildOf(overlay))
				{
					suspended.Add((button, button.interactable));
					button.interactable = false;
				}
			}
			rollPosition = -48f;
			content.anchoredPosition = new Vector2(0f, rollPosition);
			versionCanvas = BuildVersionLabel.EnsureExists().GetComponent<Canvas>();
			versionCanvasWasEnabled = versionCanvas.enabled;
			versionCanvas.enabled = false;
			overlay.gameObject.SetActive(value: true);
			overlay.SetAsLastSibling();
			RefreshLanguage();
			EventSystem.current?.SetSelectedGameObject(back.gameObject);
		}

		public void Close()
		{
			if (overlay != null)
			{
				overlay.gameObject.SetActive(value: false);
			}
			foreach (var item in suspended)
			{
				if (item.button != null)
				{
					item.button.interactable = item.interactable;
				}
			}
			suspended.Clear();
			if (versionCanvas != null)
			{
				versionCanvas.enabled = versionCanvasWasEnabled;
			}
			versionCanvas = null;
			if (icon != null && icon.gameObject.activeInHierarchy)
			{
				EventSystem.current?.SetSelectedGameObject(icon.gameObject);
			}
		}

		private void OnDisable()
		{
			Close();
		}

		private void OnDestroy()
		{
			GameLocalization.LanguageChanged -= RefreshLanguage;
		}

		private void Update()
		{
			if (!IsOpen)
			{
				return;
			}
			foreach (var item in suspended)
			{
				if (item.button != null)
				{
					item.button.interactable = false;
				}
			}
			if (!view.IsMainMenuScreenVisible)
			{
				Close();
				return;
			}
			Keyboard current2 = Keyboard.current;
			if (current2 == null || !current2.escapeKey.wasPressedThisFrame)
			{
				Gamepad current3 = Gamepad.current;
				if (current3 == null || !current3.buttonEast.wasPressedThisFrame)
				{
					SteamInputRuntime instance = SteamInputRuntime.Instance;
					if ((object)instance == null || !instance.MenuBackPressedThisFrame)
					{
						rollPosition += 85f * Time.unscaledDeltaTime;
						if (rollPosition > content.rect.height + viewport.rect.height)
						{
							rollPosition = -48f;
						}
						content.anchoredPosition = new Vector2(0f, rollPosition);
						return;
					}
				}
			}
			Close();
		}

		private void BuildRoll()
		{
			overlay = Rect(base.transform, "Credits roll", Vector2.zero, Vector2.zero);
			Stretch(overlay);
			overlay.gameObject.AddComponent<Image>().color = Color.black;
			viewport = Rect(overlay, "Credits viewport", Vector2.zero, Vector2.zero);
			Stretch(viewport);
			viewport.offsetMin = new Vector2(170f, 0f);
			viewport.offsetMax = new Vector2(-170f, 0f);
			viewport.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(0, 90);
			content = Rect(viewport, "Credits content", Vector2.zero, new Vector2(1140f, 0f));
			RectTransform rectTransform = content;
			Vector2 anchorMin = (content.anchorMax = new Vector2(0.5f, 0f));
			rectTransform.anchorMin = anchorMin;
			content.pivot = new Vector2(0.5f, 1f);
			float num = 0f;
			Sprite sprite = global::RecoveryArt.LoadSprite("NeedleInAHaystack/Credits/NoGlyphLogo");
			if (sprite != null)
			{
				RectTransform rectTransform2 = Rect(content, "No Glyph logo", Vector2.zero, new Vector2(250f * sprite.rect.width / sprite.rect.height, 250f));
				Vector2 vector2 = (rectTransform2.pivot = new Vector2(0.5f, 1f));
				anchorMin = (rectTransform2.anchorMax = vector2);
				rectTransform2.anchorMin = anchorMin;
				Image image = rectTransform2.gameObject.AddComponent<Image>();
				image.sprite = sprite;
				image.preserveAspect = true;
				image.raycastTarget = false;
				num += 310f;
			}
			development = Label(content, "Development credit", "", num, 1100f, 36f);
			num += 58f;
			capsuleArt = Label(content, "Capsule art credit", "", num, 1100f, 30f);
			num += 58f;
			communityManager = Label(content, "Community manager credit", "", num, 1100f, 30f);
			num += 110f;
			playtesterThanks = Label(content, "Playtester thanks", "", num, 1100f, 32f);
			num += 64f;
			string[] playtesters = Playtesters;
			foreach (string text in playtesters)
			{
				CreditLabel(text, num, 26f);
				num += 40f;
			}
			num += 110f;
			heading = Label(content, "Credits heading", "Credits", num, 1100f, 52f);
			num += 138f;
			AssetCredit[] entries = AssetCreditCatalog.Load().entries;
			foreach (AssetCredit assetCredit in entries)
			{
				CreditLabel(assetCredit.title, num, 30f);
				CreditLabel(assetCredit.displayAuthor ?? assetCredit.author, num + 39f, 25f);
				CreditLabel(assetCredit.license, num + 73f, 22f);
				float num2 = 124f;
				if (!string.IsNullOrEmpty(assetCredit.notice))
				{
					GameLocalization.KeepOriginal(Label(content, "Original attribution notice", assetCredit.notice, num + 104f, 1100f, 19f));
					num2 += 31f;
				}
				num += num2 + 45f;
			}
			content.sizeDelta = new Vector2(1140f, num);
			back = MakeButton(overlay, "Back from credits", "Back", new Vector2(95f, 46f), new Vector2(130f, 44f), Close);
			RectTransform obj = (RectTransform)back.transform;
			anchorMin = (((RectTransform)back.transform).anchorMax = Vector2.zero);
			obj.anchorMin = anchorMin;
			((Image)back.targetGraphic).color = new Color(0f, 0f, 0f, 0f);
			back.GetComponentInChildren<TMP_Text>().fontSize = 27f;
			GameUiTypography.Apply(overlay);
		}

		private void RefreshLanguage()
		{
			if (!(overlay == null))
			{
				heading.text = GameLocalization.Text("Credits");
				development.text = GameLocalization.Format("Development by {0}", "Jahvin");
				capsuleArt.text = GameLocalization.Format("Capsule Art by {0}", "Josed Luna");
				communityManager.text = GameLocalization.Format("Community Manager: {0}", "Zypher");
				playtesterThanks.text = GameLocalization.Text("Thank you to our playtesters:");
				back.GetComponentInChildren<TMP_Text>().text = GameLocalization.Text("Back");
				GameUiTypography.Apply(overlay);
			}
		}

		private void CreditLabel(string text, float y, float size)
		{
			GameLocalization.KeepOriginal(Label(content, "Source credit", text, y, 1100f, size));
		}

		private static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size)
		{
			RectTransform component = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
			component.SetParent(parent, worldPositionStays: false);
			Vector2 vector = (component.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (component.anchorMax = vector);
			component.anchorMin = anchorMin;
			component.anchoredPosition = position;
			component.sizeDelta = size;
			return component;
		}

		private static void Stretch(RectTransform rect)
		{
			rect.anchorMin = Vector2.zero;
			rect.anchorMax = Vector2.one;
			Vector2 offsetMin = (rect.offsetMax = Vector2.zero);
			rect.offsetMin = offsetMin;
		}

		private TMP_Text Label(Transform parent, string name, string text, float y, float width, float size)
		{
			RectTransform rectTransform = Rect(parent, name, new Vector2(0f, 0f - y), new Vector2(width, size + 10f));
			Vector2 vector = (rectTransform.pivot = new Vector2(0.5f, 1f));
			Vector2 anchorMin = (rectTransform.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			TextMeshProUGUI textMeshProUGUI = rectTransform.gameObject.AddComponent<TextMeshProUGUI>();
			textMeshProUGUI.font = ((view.MainMenuFont != null) ? view.MainMenuFont : GameUiTypography.MainFont);
			float fontSize = (textMeshProUGUI.fontSizeMax = size);
			textMeshProUGUI.fontSize = fontSize;
			textMeshProUGUI.fontSizeMin = size * 0.72f;
			textMeshProUGUI.enableAutoSizing = true;
			textMeshProUGUI.alignment = TextAlignmentOptions.Center;
			textMeshProUGUI.textWrappingMode = TextWrappingModes.NoWrap;
			textMeshProUGUI.color = Color.white;
			textMeshProUGUI.raycastTarget = false;
			textMeshProUGUI.richText = false;
			textMeshProUGUI.text = text;
			GameUiTypography.Apply(textMeshProUGUI);
			return textMeshProUGUI;
		}

		private Button MakeButton(Transform parent, string name, string text, Vector2 position, Vector2 size, Action clicked)
		{
			RectTransform rectTransform = Rect(parent, name, position, size);
			Image image = rectTransform.gameObject.AddComponent<Image>();
			if (view.SettingsButtonTemplate("settings_back")?.targetGraphic is Image image2)
			{
				image.sprite = image2.sprite;
				image.type = image2.type;
			}
			image.color = new Color(0.12f, 0.09f, 0.07f, 1f);
			Button button = rectTransform.gameObject.AddComponent<Button>();
			button.targetGraphic = image;
			button.onClick.AddListener(() =>
			{
				clicked();
			});
			TMP_Text tMP_Text = Label(rectTransform, "Label", text, 0f, size.x - 10f, 26f);
			RectTransform rectTransform2 = tMP_Text.rectTransform;
			RectTransform rectTransform3 = tMP_Text.rectTransform;
			Vector2 vector = (tMP_Text.rectTransform.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (rectTransform3.anchorMax = vector);
			rectTransform2.anchorMin = anchorMin;
			return button;
		}
	}
}
