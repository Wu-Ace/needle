using System;
using System.Collections.Generic;
using System.Linq;
using NeedleInAHaystack.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	public sealed class WardrobeSkinBrowser : MonoBehaviour
	{
		private struct Entry
		{
			public SkinReward Reward;

			public uint Style;

			public bool Locked;
		}

		private const int Columns = 3;

		private const int PageSize = 9;

		private const float CategoryX = -28f;

		private const float CategoryWidth = 252f;

		private const float EditorX = 435f;

		private const float EditorWidth = 610f;

		private const float CategoryTop = 318f;

		private const float SkinsPageScale = 0.8f;

		private static readonly Color Muted = new Color32(215, 208, 190, byte.MaxValue);

		private static readonly Color Ink = new Color(0.07f, 0.085f, 0.1f);

		private RectTransform panel;

		private Transform pageRoot;

		private static readonly CrewHairStyle[] HairStyles = new CrewHairStyle[2]
		{
			CrewHairStyle.Short,
			CrewHairStyle.Long
		};

		private static readonly string[] HairStyleNames = new string[2] { "SHORT", "LONG" };

		private TMP_Text hairHeading;

		private readonly List<Button> hairButtons = new List<Button>();

		private readonly List<TMP_Text> hairLabels = new List<TMP_Text>();

		private GameObject appearancePanel;

		private GameObject appearanceControls;

		private Button buttonTemplate;

		private TMP_Text labelTemplate;

		private Sprite roundedSprite;

		private Sprite outlineSprite;

		private Button appearanceTab;

		private Button skinsTab;

		private Button reset;

		private Button previous;

		private Button next;

		private RectTransform appearanceMarker;

		private RectTransform skinsMarker;

		private readonly List<Button> targetButtons = new List<Button>();

		private readonly List<Button> tiles = new List<Button>();

		private readonly List<Image> targetIcons = new List<Image>();

		private readonly List<TMP_Text> targetLabels = new List<TMP_Text>();

		private readonly List<RawImage> tileSwatches = new List<RawImage>();

		private readonly List<Image> tileRarities = new List<Image>();

		private readonly List<GameObject> tileLocks = new List<GameObject>();

		private readonly List<Material> rowPreviewMaterials = new List<Material>();

		private TMP_Text heading;

		private TMP_Text status;

		private TMP_Text pagination;

		private TMP_Text hint;

		private TMP_Text title;

		private WardrobeCharacterPreview character;

		private SkinToolPreview tool;

		private SkinTarget target;

		private string selectedReceipt = "";

		private uint selectedStyle;

		private int page;

		private bool built;

		private bool skinMode;

		private readonly List<Button> appearanceParts = new List<Button>();

		private readonly List<WardrobePartIcon> appearanceIcons = new List<WardrobePartIcon>();

		private readonly List<TMP_Text> appearanceLabels = new List<TMP_Text>();

		private static readonly CrewAppearancePart[] AppearanceParts = new CrewAppearancePart[5]
		{
			CrewAppearancePart.Top,
			CrewAppearancePart.Helmet,
			CrewAppearancePart.Gloves,
			CrewAppearancePart.Boots,
			CrewAppearancePart.Accent
		};

		private static readonly string[] AppearancePartNames = new string[5] { "Jumpsuit", "Head", "Gloves", "Boots", "Strap" };

		private CrewAppearancePart lastAppearancePart = (CrewAppearancePart)byte.MaxValue;

		private bool subscribed;

		private SkinSyncState lastSync;

		private readonly List<Entry> entries = new List<Entry>();

		public bool IsBrowsing => skinMode;

		public static void Install(Transform screen)
		{
			if (!(screen == null) && !(screen.GetComponent<WardrobeSkinBrowser>() != null))
			{
				screen.gameObject.AddComponent<WardrobeSkinBrowser>();
			}
		}

		private void Build()
		{
			if (built)
			{
				return;
			}
			Transform transform = base.transform.Find("Design Frame");
			pageRoot = (((object)transform != null && transform.Find("Wardrobe Panel") != null) ? transform : base.transform);
			appearancePanel = pageRoot.Find("Wardrobe Panel")?.gameObject;
			if (appearancePanel == null)
			{
				return;
			}
			buttonTemplate = appearancePanel.GetComponentsInChildren<Button>(includeInactive: true).FirstOrDefault((Button b) => b.name == "wardrobe_face_1");
			labelTemplate = appearancePanel.transform.Find("Palette Heading")?.GetComponent<TMP_Text>();
			character = appearancePanel.GetComponentInChildren<WardrobeCharacterPreview>(includeInactive: true);
			if (buttonTemplate == null || labelTemplate == null || character == null)
			{
				return;
			}
			ProductionCanvasView productionCanvasView = UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>();
			if (productionCanvasView != null)
			{
				productionCanvasView.TryGetTutorialStyle(out roundedSprite, out outlineSprite, out var _, out var _, out var _, out var _);
			}
			Image image = buttonTemplate.targetGraphic as Image;
			if (roundedSprite == null && image != null)
			{
				roundedSprite = image.sprite;
			}
			if (outlineSprite == null)
			{
				outlineSprite = buttonTemplate.transform.Find("Reference Border Overlay")?.GetComponent<Image>()?.sprite;
			}
			built = true;
			Transform[] array = appearancePanel.transform.Cast<Transform>().ToArray();
			RectTransform rectTransform = Rect(appearancePanel.transform, "Appearance controls", Vector2.zero, Vector2.zero);
			rectTransform.anchorMin = Vector2.zero;
			rectTransform.anchorMax = Vector2.one;
			rectTransform.sizeDelta = Vector2.zero;
			appearanceControls = rectTransform.gameObject;
			Transform[] array2 = array;
			foreach (Transform transform2 in array2)
			{
				if (!(transform2.name == "Wardrobe Heading") && !(transform2.name == "Wardrobe Character Backdrop") && !(transform2 == character.transform) && !(transform2.name == "Reference Border Overlay"))
				{
					transform2.SetParent(rectTransform, worldPositionStays: false);
				}
			}
			title = appearancePanel.transform.Find("Wardrobe Heading")?.GetComponent<TMP_Text>();
			ArrangeAppearanceEditor(rectTransform);
			for (int num2 = 0; num2 < AppearanceParts.Length; num2++)
			{
				CrewAppearancePart part = AppearanceParts[num2];
				Button button = CategoryButton(rectTransform, AppearancePartNames[num2], new Vector2(-28f, 290f - (float)num2 * 66f), 56f, () =>
				{
					character.SelectPartFromControl(part);
				}, out var label);
				button.name = "Appearance " + part;
				WardrobePartIcon wardrobePartIcon = Rect(button.transform, "Part icon", Vector2.zero, new Vector2(36f, 36f)).gameObject.AddComponent<WardrobePartIcon>();
				PlaceIcon(wardrobePartIcon.rectTransform);
				wardrobePartIcon.Part = part;
				wardrobePartIcon.raycastTarget = false;
				appearanceParts.Add(button);
				appearanceIcons.Add(wardrobePartIcon);
				appearanceLabels.Add(label);
			}
			appearanceTab = MakeButton(pageRoot, "Appearance", new Vector2(-160f, 482f), new Vector2(300f, 60f), () =>
			{
				SetMode(value: false);
			});
			skinsTab = MakeButton(pageRoot, "Skins", new Vector2(160f, 482f), new Vector2(300f, 60f), () =>
			{
				SetMode(value: true);
			});
			Button[] array3 = new Button[2] { appearanceTab, skinsTab };
			for (int num = 0; num < array3.Length; num++)
			{
				TMP_Text componentInChildren = array3[num].GetComponentInChildren<TMP_Text>();
				componentInChildren.fontSizeMax = 30f;
				componentInChildren.fontSize = 30f;
			}
			ControllerTabHints.Attach(this, (RectTransform)appearanceTab.transform, (RectTransform)skinsTab.transform);
			appearanceMarker = Marker(new Vector2(-160f, 445f));
			skinsMarker = Marker(new Vector2(160f, 445f));
			reset = MakeButton(appearancePanel.transform, "Reset to default", new Vector2(608f, -392f), new Vector2(240f, 48f), ResetWardrobe);
			panel = Rect(appearancePanel.transform, "Skin controls", Vector2.zero, Vector2.zero);
			panel.anchorMin = Vector2.zero;
			panel.anchorMax = Vector2.one;
			panel.sizeDelta = Vector2.zero;
			reset.transform.SetAsLastSibling();
			if (rectTransform.Find("wardrobe_preview_hint") is RectTransform rectTransform2 && rectTransform2.TryGetComponent<TMP_Text>(out var component))
			{
				hint = UnityEngine.Object.Instantiate(component, panel, worldPositionStays: false);
				hint.name = "Skins preview hint";
				RectTransform rectTransform3 = hint.rectTransform;
				rectTransform3.anchorMin = rectTransform2.anchorMin;
				rectTransform3.anchorMax = rectTransform2.anchorMax;
				rectTransform3.pivot = rectTransform2.pivot;
				rectTransform3.anchoredPosition = rectTransform2.anchoredPosition;
				rectTransform3.sizeDelta = rectTransform2.sizeDelta;
			}
			else
			{
				hint = Label(panel, "Drag to rotate", new Vector2(-450f, -325f), new Vector2(560f, 30f), 16f);
			}
			for (int num3 = 0; num3 < 12; num3++)
			{
				int id = num3;
				float y = 296f - (float)num3 * 50f - ((num3 < 5) ? 0f : 16f);
				Button button2 = CategoryButton(panel, SkinCatalog.TargetNames[num3], new Vector2(-28f, y), 44f, () =>
				{
					ChooseTarget((SkinTarget)id);
				}, out var label2);
				button2.name = "Skin target " + (SkinTarget)num3/*cast due to constrained. prefix*/;
				Image image2 = Rect(button2.transform, "Target icon", Vector2.zero, new Vector2(30f, 30f)).gameObject.AddComponent<Image>();
				PlaceIcon(image2.rectTransform);
				MinimalUiIcons.Set(image2, ((SkinTarget)num3/*cast due to constrained. prefix*/).ToString());
				targetButtons.Add(button2);
				targetIcons.Add(image2);
				targetLabels.Add(label2);
			}
			heading = Label(panel, "", new Vector2(435f, 300f), new Vector2(610f, 36f), 27f);
			heading.alignment = TextAlignmentOptions.MidlineLeft;
			RectTransform rectTransform4 = Rect(panel, "Skin tool preview", new Vector2(-450f, 8f), new Vector2(520f, 600f));
			rectTransform4.gameObject.AddComponent<RawImage>();
			tool = rectTransform4.gameObject.AddComponent<SkinToolPreview>();
			Shader shader = Resources.Load<Shader>("SkinPatternPreview");
			float num4 = 194f;
			float num5 = 168f;
			for (int num6 = 0; num6 < 9; num6++)
			{
				int slot = num6;
				float x = 130f + num4 * 0.5f + (float)(num6 % 3) * (num4 + 14f);
				float y2 = 196f - (float)(num6 / 3) * (num5 + 14f);
				Button button3 = MakeButton(panel, "", new Vector2(x, y2), new Vector2(num4, num5), () =>
				{
					int num7 = page * 9 + slot;
					if (num7 < entries.Count && !entries[num7].Locked)
					{
						Select(entries[num7].Reward);
					}
				});
				button3.name = "Skin tile " + num6;
				button3.GetComponentInChildren<TMP_Text>().gameObject.SetActive(value: false);
				Material item = null;
				RectTransform rectTransform5 = Rect(button3.transform, "Pattern preview", new Vector2(0f, 6f), new Vector2(num4 - 26f, num5 - 38f));
				RawImage rawImage = rectTransform5.gameObject.AddComponent<RawImage>();
				rawImage.texture = Texture2D.whiteTexture;
				rawImage.raycastTarget = false;
				if (shader != null)
				{
					item = (rawImage.material = new Material(shader)
					{
						name = "Locker skin swatch",
						hideFlags = HideFlags.HideAndDontSave
					});
				}
				rowPreviewMaterials.Add(item);
				Stretch(Image(rectTransform5, "Border", outlineSprite, new Color(1f, 1f, 1f, 0.55f)).rectTransform);
				Image image3 = Image(rectTransform5, "Locked shade", roundedSprite, new Color(0.02f, 0.025f, 0.03f, 0.72f));
				Stretch(image3.rectTransform);
				Image image4 = Image(image3.transform, "Lock badge", roundedSprite, new Color(0.06f, 0.07f, 0.08f, 0.96f));
				image4.rectTransform.sizeDelta = new Vector2(38f, 38f);
				Stretch(Image(image4.transform, "Border", outlineSprite, new Color(1f, 1f, 1f, 0.7f)).rectTransform);
				UiLockGlyph uiLockGlyph = Rect(image4.transform, "Lock", Vector2.zero, new Vector2(18f, 21f)).gameObject.AddComponent<UiLockGlyph>();
				uiLockGlyph.raycastTarget = false;
				uiLockGlyph.color = new Color32(byte.MaxValue, 178, 122, byte.MaxValue);
				Image image5 = Image(button3.transform, "Rarity", roundedSprite, Color.white);
				image5.rectTransform.anchoredPosition = new Vector2(0f, (0f - num5) * 0.5f + 13f);
				image5.rectTransform.sizeDelta = new Vector2(num4 - 26f, 10f);
				tiles.Add(button3);
				tileSwatches.Add(rawImage);
				tileLocks.Add(image3.gameObject);
				tileRarities.Add(image5);
			}
			previous = MakeButton(panel, "Previous", new Vector2(215f, -300f), new Vector2(170f, 46f), () =>
			{
				page--;
				RefreshRows();
			});
			next = MakeButton(panel, "Next", new Vector2(655f, -300f), new Vector2(170f, 46f), () =>
			{
				page++;
				RefreshRows();
			});
			pagination = Label(panel, "", new Vector2(435f, -300f), new Vector2(200f, 40f), 22f);
			status = Label(panel, "", new Vector2(250f, -392f), new Vector2(400f, 30f), 17f);
			status.color = Muted;
			BuildHairChoice(rectTransform);
			CompactAppearanceOnly(rectTransform);
			SetMode(value: false);
			GameUiTypography.Apply(panel);
		}

		private void ArrangeAppearanceEditor(Transform controls)
		{
			Hide("Palette Heading");
			Hide("wardrobe_part_label");
			Hide("wardrobe_color_value");
			Hide("wardrobe_expression_value");
			for (int i = 0; i < 12; i++)
			{
				Move($"wardrobe_palette_{i}", new Vector2(435f + ((float)(i % 6) - 2.5f) * 102f, 240f - (float)(i / 6) * 60f), new Vector2(90f, 48f));
			}
			Move("wardrobe_custom_heading", new Vector2(395f, 300f), new Vector2(510f, 32f));
			Move("Wardrobe Color Preview", new Vector2(700f, 300f), new Vector2(72f, 28f));
			Move("Wardrobe Color Grid", new Vector2(435f, 70f), new Vector2(610f, 330f));
			Move("Face Heading", new Vector2(435f, -150f), new Vector2(610f, 28f));
			for (int j = 0; j < 5; j++)
			{
				Move($"wardrobe_face_{j}", new Vector2(435f + (float)(j - 2) * 122f, -196f), new Vector2(112f, 42f));
			}
			void Hide(string name)
			{
				controls.Find(name)?.gameObject.SetActive(value: false);
			}
			void Move(string name, Vector2 position, Vector2? size = null)
			{
				if (controls.Find(name) is RectTransform rectTransform)
				{
					Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0.5f, 0.5f));
					rectTransform.anchorMin = anchorMin;
					rectTransform.anchoredPosition = position;
					if (size.HasValue)
					{
						rectTransform.sizeDelta = size.Value;
					}
				}
			}
		}

		private void CompactAppearanceOnly(Transform controls)
		{
			Button[] array = new Button[2] { appearanceTab, skinsTab };
			for (int i = 0; i < array.Length; i++)
			{
				array[i].gameObject.SetActive(value: true);
			}
			controls.Find("Wardrobe Hint")?.gameObject.SetActive(value: false);
			controls.Find("wardrobe_preview_hint")?.gameObject.SetActive(value: false);
			hint.gameObject.SetActive(value: false);
			status.gameObject.SetActive(value: false);
			((RectTransform)appearancePanel.transform).sizeDelta = new Vector2(1422f, 618f);
			float num = 309f;
			float num2 = num - 24f - 27f;
			float num3 = num2 - 27f - 10f;
			float num4 = num3 - 500f;
			float num5 = -711f + 30f + 220f;
			float num6 = num5 + 220f + 30f + 126f;
			float num7 = num6 + 126f + 30f + 305f;
			float y = (num3 + num4) * 0.5f;
			if (title != null)
			{
				Place(title.transform, new Vector2(0f, num2));
			}
			Place(appearanceTab.transform, new Vector2(-160f, num + 40f));
			Place(skinsTab.transform, new Vector2(160f, num + 40f));
			panel.localScale = Vector3.one * 0.8f;
			panel.anchoredPosition = new Vector2(20f, -34f);
			Place(appearancePanel.transform.Find("Wardrobe Character Backdrop"), new Vector2(num5, y), new Vector2(440f, 500f));
			Place(character.transform, new Vector2(num5, y));
			character.transform.localScale = Vector3.one * 0.8f;
			for (int j = 0; j < appearanceParts.Count; j++)
			{
				Place(appearanceParts[j].transform, new Vector2(num6, num3 - 28f - (float)j * 66f));
			}
			Place(reset.transform, new Vector2(num6, num4 + 26f), new Vector2(252f, 48f));
			Place(controls.Find("wardrobe_custom_heading"), new Vector2(num7 - 40f, num3 - 16f));
			Place(controls.Find("Wardrobe Color Preview"), new Vector2(num7 + 305f - 40f, num3 - 16f));
			float num8 = num3 - 44f;
			Place(controls.Find("Wardrobe Color Grid"), new Vector2(num7, num8 - 165f));
			for (int k = 0; k < 12; k++)
			{
				Place(controls.Find($"wardrobe_palette_{k}"), new Vector2(num7 + ((float)(k % 6) - 2.5f) * 102f, num8 - 24f - (float)(k / 6) * 60f));
			}
			if (hairHeading != null)
			{
				Place(hairHeading.transform, new Vector2(num7, num8 - 150f));
			}
			for (int l = 0; l < hairButtons.Count; l++)
			{
				Place(hairButtons[l].transform, new Vector2(num7 + ((float)l - 0.5f) * 122f, num8 - 196f), new Vector2(112f, 42f));
			}
			float y2 = num8 - 330f - 34f;
			Place(controls.Find("Face Heading"), new Vector2(num7, y2));
			for (int m = 0; m < 5; m++)
			{
				Place(controls.Find($"wardrobe_face_{m}"), new Vector2(num7 + (float)(m - 2) * 122f, num4 + 26f));
			}
			static void Place(Transform item, Vector2 position, Vector2? size = null)
			{
				if (item is RectTransform rectTransform)
				{
					Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0.5f, 0.5f));
					rectTransform.anchorMin = anchorMin;
					rectTransform.anchoredPosition = position;
					if (size.HasValue)
					{
						rectTransform.sizeDelta = size.Value;
					}
				}
			}
		}

		private void LateUpdate()
		{
			if (!built || skinMode || appearanceControls == null)
			{
				return;
			}
			bool flag = appearanceControls.transform.Find("Wardrobe Color Grid")?.gameObject.activeSelf ?? false;
			for (int i = 0; i < 12; i++)
			{
				Transform transform = appearanceControls.transform.Find($"wardrobe_palette_{i}");
				if ((object)transform != null && transform.gameObject.activeSelf == flag)
				{
					transform.gameObject.SetActive(!flag);
				}
			}
			if (hairHeading != null && hairHeading.gameObject.activeSelf == flag)
			{
				hairHeading.gameObject.SetActive(!flag);
			}
			foreach (Button hairButton in hairButtons)
			{
				if (hairButton != null && hairButton.gameObject.activeSelf == flag)
				{
					hairButton.gameObject.SetActive(!flag);
				}
			}
			if (!flag)
			{
				RefreshHairChoice();
			}
		}

		private void BuildHairChoice(Transform controls)
		{
			TMP_Text tMP_Text = controls.Find("Face Heading")?.GetComponent<TMP_Text>();
			if ((object)tMP_Text != null)
			{
				hairHeading = UnityEngine.Object.Instantiate(tMP_Text, controls, worldPositionStays: false);
				hairHeading.name = "Hair Heading";
				hairHeading.text = "Hair";
			}
			for (int i = 0; i < HairStyles.Length; i++)
			{
				CrewHairStyle style = HairStyles[i];
				Button button = UnityEngine.Object.Instantiate(buttonTemplate, controls, worldPositionStays: false);
				button.name = "wardrobe_hair_" + i;
				ProductionCanvasView.ClearClonedControlEvents(button.gameObject);
				button.onClick.AddListener(() =>
				{
					ChooseHair(style);
				});
				TMP_Text componentInChildren = button.GetComponentInChildren<TMP_Text>(includeInactive: true);
				if (componentInChildren != null)
				{
					componentInChildren.text = HairStyleNames[i];
				}
				hairButtons.Add(button);
				hairLabels.Add(componentInChildren);
			}
		}

		private void ChooseHair(CrewHairStyle style)
		{
			CrewSuitColor crewSuitColor = CrewSuitColor.FindLocalOwner();
			if (!(crewSuitColor == null))
			{
				crewSuitColor.SetLocalHairStyle(style);
				GameplayEventSfx.PlayLocalUiEvent(GameplaySfxEvent.ColorCustomizationSelect, 1.04f, 0.82f);
				RefreshHairChoice();
			}
		}

		private void RefreshHairChoice()
		{
			CrewSuitColor crewSuitColor = CrewSuitColor.FindLocalOwner();
			CrewHairStyle crewHairStyle = ((crewSuitColor != null) ? crewSuitColor.CurrentAppearance.Hair : CrewHairStyle.Short);
			for (int i = 0; i < hairButtons.Count; i++)
			{
				if (!(hairButtons[i] == null))
				{
					hairButtons[i].interactable = crewSuitColor != null;
					ProductionCanvasView.SetSelectedFill(hairButtons[i], hairLabels[i], HairStyles[i] == crewHairStyle);
				}
			}
		}

		private void OnEnable()
		{
			Build();
			if (built)
			{
				if (!subscribed)
				{
					character.PartSelected += ChooseCharacterPart;
					SkinInventory.Instance.Changed += InventoryChanged;
					GameLocalization.LanguageChanged += Refresh;
					subscribed = true;
				}
				SetMode(value: false);
				Refresh();
			}
		}

		private void Unsubscribe()
		{
			if (subscribed)
			{
				subscribed = false;
				if (SkinInventory.Existing != null)
				{
					SkinInventory.Existing.Changed -= InventoryChanged;
				}
				GameLocalization.LanguageChanged -= Refresh;
				if (character != null)
				{
					character.PartSelected -= ChooseCharacterPart;
				}
			}
		}

		private void OnDisable()
		{
			Unsubscribe();
			if (built)
			{
				skinMode = false;
				if (panel != null)
				{
					panel.gameObject.SetActive(value: false);
				}
				if (appearanceControls != null)
				{
					appearanceControls.SetActive(value: true);
				}
				if (character != null)
				{
					character.SetSkinPreview(null, 0u);
					character.gameObject.SetActive(value: true);
					character.ClearSource();
				}
			}
		}

		private void OnDestroy()
		{
			Unsubscribe();
			foreach (Material rowPreviewMaterial in rowPreviewMaterials)
			{
				if (rowPreviewMaterial != null)
				{
					UnityEngine.Object.Destroy(rowPreviewMaterial);
				}
			}
			rowPreviewMaterials.Clear();
		}

		private void Update()
		{
			if (skinMode && lastSync != SkinInventory.Instance.SyncState)
			{
				RefreshStatus();
			}
			if (!skinMode && built && character != null && lastAppearancePart != character.SelectedPart)
			{
				lastAppearancePart = character.SelectedPart;
				for (int i = 0; i < appearanceParts.Count; i++)
				{
					bool flag = AppearanceParts[i] == lastAppearancePart;
					Tint(appearanceParts[i], flag);
					appearanceIcons[i].color = (flag ? Ink : Color.white);
				}
			}
		}

		public void CycleMode()
		{
			SetMode(!skinMode);
			foreach (Button item in skinMode ? targetButtons : appearanceParts)
			{
				if (item != null && item.gameObject.activeInHierarchy && item.IsInteractable())
				{
					EventSystem.current?.SetSelectedGameObject(item.gameObject);
					break;
				}
			}
		}

		private void SetMode(bool value)
		{
			skinMode = value;
			appearanceControls.SetActive(!value);
			panel.gameObject.SetActive(value);
			reset.gameObject.SetActive(!value);
			Tint(appearanceTab, !value);
			Tint(skinsTab, value);
			appearanceMarker.gameObject.SetActive(value: false);
			skinsMarker.gameObject.SetActive(value: false);
			lastAppearancePart = (CrewAppearancePart)byte.MaxValue;
			if (value)
			{
				ChooseTarget(target);
				return;
			}
			character.gameObject.SetActive(value: true);
			character.SetSkinPreview(null, 0u);
			character.SetSource(CrewSuitColor.FindLocalOwner());
			character.RenderNow();
		}

		public void SetPreviewSource(CrewSuitColor suit)
		{
			if (skinMode && (int)target < 5)
			{
				character.SetSource(suit);
				character.SetSkinPreview(target, selectedStyle);
			}
		}

		private void ChooseCharacterPart(CrewAppearancePart part)
		{
			if (skinMode)
			{
				ChooseTarget(part switch
				{
					CrewAppearancePart.Gloves => SkinTarget.Gloves, 
					CrewAppearancePart.Boots => SkinTarget.Boots, 
					CrewAppearancePart.Accent => SkinTarget.Strap, 
					CrewAppearancePart.Helmet => SkinTarget.Hair, 
					_ => SkinTarget.Jumpsuit, 
				});
			}
		}

		private void InventoryChanged()
		{
			if (skinMode)
			{
				Refresh();
			}
		}

		private void ChooseTarget(SkinTarget value)
		{
			target = value;
			page = 0;
			string receipt = SkinInventory.Instance.EquippedReceipt(target);
			SkinReward skinReward = SkinInventory.Instance.Rewards.FirstOrDefault((SkinReward r) => r.receipt == receipt);
			selectedReceipt = receipt;
			selectedStyle = skinReward?.style ?? 0;
			Refresh();
		}

		private void Refresh()
		{
			if (this == null || !built || appearanceTab == null || skinsTab == null || panel == null)
			{
				return;
			}
			appearanceTab.GetComponentInChildren<TMP_Text>().text = GameLocalization.Text("Appearance");
			skinsTab.GetComponentInChildren<TMP_Text>().text = GameLocalization.Text("Skins");
			reset.GetComponentInChildren<TMP_Text>().text = GameLocalization.Text("Reset to default");
			if (title != null)
			{
				title.text = GameLocalization.Text("Locker");
			}
			previous.GetComponentInChildren<TMP_Text>().text = GameLocalization.Text("Previous");
			next.GetComponentInChildren<TMP_Text>().text = GameLocalization.Text("Next");
			hint.text = GameLocalization.Text("Drag to rotate");
			for (int i = 0; i < appearanceLabels.Count; i++)
			{
				appearanceLabels[i].text = GameLocalization.Text(AppearancePartNames[i]);
			}
			for (int j = 0; j < targetLabels.Count; j++)
			{
				targetLabels[j].text = SkinCatalog.TargetName((SkinTarget)j);
			}
			TMP_Text tMP_Text = appearanceControls.transform.Find("Wardrobe Hint")?.GetComponent<TMP_Text>();
			if (tMP_Text != null)
			{
				tMP_Text.text = GameLocalization.Text("Choose a part, then pick a color.");
			}
			if (!skinMode)
			{
				return;
			}
			entries.Clear();
			entries.Add(new Entry
			{
				Style = 0u
			});
			List<SkinReward> list = (from r in SkinInventory.Instance.Rewards
				orderby SkinCatalog.Rarity(r.style) descending, SkinCatalog.Pattern(r.style)
				select r).ThenBy((SkinReward r) => r.receipt, StringComparer.Ordinal).ToList();
			foreach (SkinReward item in list)
			{
				entries.Add(new Entry
				{
					Reward = item,
					Style = item.style
				});
			}
			int pattern;
			for (pattern = 1; pattern <= 8; pattern++)
			{
				if (!list.Any((SkinReward r) => (int)SkinCatalog.Pattern(r.style) == pattern))
				{
					entries.Add(new Entry
					{
						Style = SampleStyle((SkinPattern)pattern),
						Locked = true
					});
				}
			}
			heading.text = SkinCatalog.TargetName(target);
			for (int num = 0; num < targetButtons.Count; num++)
			{
				bool flag = num == (int)target;
				Tint(targetButtons[num], flag);
				targetIcons[num].color = (flag ? Ink : Color.white);
			}
			RefreshRows();
			RefreshSelection();
			RefreshStatus();
		}

		private static uint SampleStyle(SkinPattern pattern)
		{
			ClawPrizeRarity clawPrizeRarity;
			switch (pattern)
			{
			case SkinPattern.Stripe:
			case SkinPattern.Speckle:
			case SkinPattern.Patchwork:
				clawPrizeRarity = ClawPrizeRarity.Common;
				break;
			case SkinPattern.Camo:
			case SkinPattern.Marble:
				clawPrizeRarity = ClawPrizeRarity.Rare;
				break;
			case SkinPattern.Contour:
			case SkinPattern.Constellation:
				clawPrizeRarity = ClawPrizeRarity.Legendary;
				break;
			default:
				clawPrizeRarity = ClawPrizeRarity.Exclusive;
				break;
			}
			ClawPrizeRarity clawPrizeRarity2 = clawPrizeRarity;
			return 0x3A6F1D00 | ((uint)clawPrizeRarity2 << 4) | (uint)pattern;
		}

		private void RefreshRows()
		{
			int num = Mathf.Max(1, (entries.Count + 9 - 1) / 9);
			page = Mathf.Clamp(page, 0, num - 1);
			for (int i = 0; i < 9; i++)
			{
				int num2 = page * 9 + i;
				bool flag = num2 < entries.Count;
				tiles[i].gameObject.SetActive(flag);
				if (flag)
				{
					Entry entry = entries[num2];
					if (rowPreviewMaterials[i] != null)
					{
						rowPreviewMaterials[i].SetVector("_Style", SkinCatalog.Parameters(entry.Style));
					}
					bool flag2 = entry.Reward == null && !entry.Locked;
					tileSwatches[i].material = (flag2 ? null : rowPreviewMaterials[i]);
					tileSwatches[i].color = (flag2 ? new Color(0.19f, 0.22f, 0.25f, 1f) : Color.white);
					bool selected = !entry.Locked && (flag2 ? string.IsNullOrEmpty(selectedReceipt) : (entry.Reward.receipt == selectedReceipt));
					tileRarities[i].gameObject.SetActive(!flag2);
					if (!flag2)
					{
						tileRarities[i].color = SkinCatalog.RarityColor(SkinCatalog.Rarity(entry.Style));
					}
					tileLocks[i].SetActive(entry.Locked);
					tiles[i].interactable = !entry.Locked;
					Tint(tiles[i], selected);
				}
			}
			previous.interactable = page > 0;
			next.interactable = page < num - 1;
			previous.gameObject.SetActive(num > 1);
			next.gameObject.SetActive(num > 1);
			pagination.text = ((num > 1) ? (page + 1 + " / " + num) : string.Empty);
			bool num3 = entries.Any((Entry e) => e.Locked);
			bool flag3 = entries.Any((Entry e) => e.Reward != null);
			if (!flag3)
			{
				pagination.text = GameLocalization.Text("Redeem a plushie to unlock skins.");
			}
			pagination.rectTransform.sizeDelta = new Vector2(flag3 ? 200f : 610f, 40f);
			if ((!num3 & flag3) && num == 1)
			{
				pagination.text = string.Empty;
			}
		}

		private void Select(SkinReward reward)
		{
			selectedReceipt = reward?.receipt ?? "";
			selectedStyle = reward?.style ?? 0;
			if (!(SkinInventory.Instance.EquippedReceipt(target) == selectedReceipt))
			{
				if (SkinInventory.Instance.Equip(target, selectedReceipt))
				{
					Refresh();
					return;
				}
				ChooseTarget(target);
				status.gameObject.SetActive(value: true);
				status.text = GameLocalization.Text("Skin could not be saved. Try again.");
			}
		}

		private void RefreshSelection()
		{
			bool flag = (int)target < 5;
			character.gameObject.SetActive(flag);
			tool.gameObject.SetActive(!flag);
			if (flag)
			{
				character.SetSource(CrewSuitColor.FindLocalOwner());
				character.SetSkinPreview(target, selectedStyle);
			}
			else
			{
				character.ClearSource();
				tool.Show(target, selectedStyle);
			}
		}

		private void ResetWardrobe()
		{
			ProductionCanvasHud productionCanvasHud = GetComponentInParent<ProductionCanvasHud>() ?? UnityEngine.Object.FindFirstObjectByType<ProductionCanvasHud>();
			if (!(productionCanvasHud == null) && productionCanvasHud.ResetWardrobeToDefault())
			{
				selectedReceipt = "";
				selectedStyle = 0u;
				Refresh();
				character.SetSkinPreview(skinMode ? new SkinTarget?(target) : ((SkinTarget?)null), 0u);
				character.RenderNow();
			}
		}

		private void RefreshStatus()
		{
			lastSync = SkinInventory.Instance.SyncState;
			TMP_Text tMP_Text = status;
			tMP_Text.text = GameLocalization.Text(lastSync switch
			{
				SkinSyncState.Synced => "Saved to Steam Cloud", 
				SkinSyncState.Pending => "Saved locally. Steam Cloud sync pending.", 
				SkinSyncState.SteamUnavailable => "Connect to Steam to redeem and equip account skins.", 
				SkinSyncState.Protected => "Skin inventory could not be read. Existing data has been preserved.", 
				_ => "Saved on this computer", 
			});
		}

		private RectTransform Marker(Vector2 position)
		{
			Image image = Image(pageRoot, "Selected tab marker", roundedSprite, Color.white);
			image.rectTransform.anchoredPosition = position;
			image.rectTransform.sizeDelta = new Vector2(244f, 6f);
			return image.rectTransform;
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

		private static Image Image(Transform parent, string name, Sprite sprite, Color color)
		{
			Image component = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
			component.transform.SetParent(parent, worldPositionStays: false);
			component.sprite = sprite;
			component.type = ((sprite != null) ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple);
			component.color = color;
			component.raycastTarget = false;
			RectTransform rectTransform = component.rectTransform;
			Vector2 vector = (rectTransform.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (rectTransform.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			return component;
		}

		private static void Stretch(RectTransform rect)
		{
			rect.anchorMin = Vector2.zero;
			rect.anchorMax = Vector2.one;
			Vector2 offsetMin = (rect.offsetMax = Vector2.zero);
			rect.offsetMin = offsetMin;
		}

		private static void PlaceIcon(RectTransform icon)
		{
			Vector2 anchorMin = (icon.anchorMax = new Vector2(0f, 0.5f));
			icon.anchorMin = anchorMin;
			icon.pivot = new Vector2(0.5f, 0.5f);
			icon.anchoredPosition = new Vector2(30f, 0f);
		}

		private TMP_Text Label(Transform parent, string text, Vector2 position, Vector2 size, float fontSize)
		{
			TMP_Text tMP_Text = UnityEngine.Object.Instantiate(labelTemplate, parent, worldPositionStays: false);
			tMP_Text.name = text;
			tMP_Text.gameObject.SetActive(value: true);
			RectTransform rectTransform = tMP_Text.rectTransform;
			Vector2 vector = (rectTransform.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (rectTransform.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			rectTransform.anchoredPosition = position;
			rectTransform.sizeDelta = size;
			tMP_Text.fontSize = fontSize;
			tMP_Text.fontSizeMin = fontSize * 0.7f;
			tMP_Text.fontSizeMax = fontSize;
			tMP_Text.enableAutoSizing = true;
			tMP_Text.alignment = TextAlignmentOptions.Center;
			tMP_Text.color = Color.white;
			tMP_Text.fontStyle = FontStyles.Normal;
			tMP_Text.richText = true;
			tMP_Text.raycastTarget = false;
			tMP_Text.text = GameLocalization.Text(text);
			GameUiTypography.Apply(tMP_Text);
			return tMP_Text;
		}

		private Button CategoryButton(Transform parent, string text, Vector2 position, float height, Action clicked, out TMP_Text label)
		{
			Button button = MakeButton(parent, text, position, new Vector2(252f, height), clicked);
			label = button.GetComponentInChildren<TMP_Text>();
			label.rectTransform.offsetMin = new Vector2(58f, 4f);
			label.alignment = TextAlignmentOptions.MidlineLeft;
			label.fontSizeMax = ((height > 50f) ? 24f : 21f);
			label.fontSize = label.fontSizeMax;
			return button;
		}

		private Button MakeButton(Transform parent, string text, Vector2 position, Vector2 size, Action clicked)
		{
			Button button = UnityEngine.Object.Instantiate(buttonTemplate, parent, worldPositionStays: false);
			button.name = text;
			button.onClick = new Button.ButtonClickedEvent();
			button.onClick.AddListener(() =>
			{
				clicked();
			});
			button.interactable = true;
			RectTransform obj = (RectTransform)button.transform;
			Vector2 vector = (obj.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (obj.anchorMax = vector);
			obj.anchorMin = anchorMin;
			obj.anchoredPosition = position;
			obj.sizeDelta = size;
			TMP_Text componentInChildren = button.GetComponentInChildren<TMP_Text>();
			componentInChildren.rectTransform.offsetMin = new Vector2(10f, 4f);
			componentInChildren.rectTransform.offsetMax = new Vector2(-10f, -4f);
			componentInChildren.margin = Vector4.zero;
			componentInChildren.textWrappingMode = TextWrappingModes.NoWrap;
			componentInChildren.text = GameLocalization.Text(text);
			componentInChildren.fontSize = 24f;
			componentInChildren.fontSizeMin = 12f;
			componentInChildren.fontSizeMax = 24f;
			componentInChildren.enableAutoSizing = true;
			MenuFocusRing.Attach(button, outlineSprite);
			Tint(button, selected: false);
			return button;
		}

		private static void Tint(Button button, bool selected)
		{
			ProductionCanvasView.SetSelectedFill(button, button.GetComponentInChildren<TMP_Text>(), selected);
		}
	}
}
