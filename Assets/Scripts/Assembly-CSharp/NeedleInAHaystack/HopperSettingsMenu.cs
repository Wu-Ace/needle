using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NeedleInAHaystack.Gameplay;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	public sealed class HopperSettingsMenu : MonoBehaviour
	{
		private sealed class Setting
		{
			public Button[] Choices;

			public TMP_Text[] Labels;

			public int[] Values;

			public int Shown = int.MinValue;

			public TMP_Text Caption;
		}

		private bool diceStake;

		private string shownStakeAmounts;

		private bool findsClear;

		private const HayTool FindsClearScreen = (HayTool)253;

		private const int FindsColumns = 6;

		private const float FindsTileHeight = 104f;

		private const float FindsIconSize = 52f;

		private HayTool[] findsKinds;

		private Button[] findsTiles;

		private TMP_Text[] findsLabels;

		private Button findsAllButton;

		private Button findsNoneButton;

		private Button findsClearButton;

		private TMP_Text findsAllLabel;

		private TMP_Text findsNoneLabel;

		private TMP_Text findsClearLabel;

		private ulong findsLow;

		private ulong findsHigh;

		private float findsPendingUntil;

		private bool findsKnown;

		private const float LootPanelWidth = 1400f;

		private const float LootPanelHeight = 780f;

		private const float LootCardHeight = 744f;

		private const float LootColumnGap = 32f;

		private const float LootColumnWidth = 642f;

		private const float LootRightLeft = 698f;

		private const float LootBodyTop = 66f;

		private const float LootRowHeight = 72f;

		private const float LootIconSize = 52f;

		private const float LootScrollbarWidth = 12f;

		private const float LootListHeight = 654f;

		private const float LootDropButtonHeight = 64f;

		private const float LootSliderHeight = 44f;

		private const float LootDropIconSize = 190f;

		private const float LootDropIconTop = 24f;

		private const float LootDropButtonTop = 656f;

		private const float LootSliderTop = 594f;

		private const float LootSliderBarHeight = 30f;

		private const float LootAmountTop = 520f;

		private const float LootAmountCaptionTop = 472f;

		private const float LootDropBoxHeight = 390f;

		private static readonly Color LootBoxFill = new Color(0f, 0f, 0f, 0.24f);

		private static readonly Color LootBoxLitFill = new Color(1f, 1f, 1f, 0.14f);

		private static readonly Color LootBoxReadyBorder = new Color(1f, 1f, 1f, 0.55f);

		private readonly HayTool[] lootTools = new HayTool[24];

		private readonly int[] lootVariants = new int[24];

		private readonly int[] lootCounts = new int[24];

		private readonly int[] lootPending = new int[24];

		private readonly HayTool[] lootShownTools = new HayTool[24];

		private readonly int[] lootShownVariants = new int[24];

		private readonly int[] lootShownCounts = new int[24];

		private readonly Dictionary<string, Sprite> lootIconCache = new Dictionary<string, Sprite>();

		private readonly Vector3[] lootCorners = new Vector3[4];

		private Button[] lootTiles;

		private TMP_Text[] lootNames;

		private TMP_Text[] lootCountLabels;

		private Image[] lootIcons;

		private ScrollRect lootList;

		private const int LootRowOutlineInset = 8;

		private TMP_Text lootCaption;

		private TMP_Text lootEmptyLabel;

		private Image lootDropBox;

		private Image lootDropBorder;

		private Image lootDropIcon;

		private TMP_Text lootDropLabel;

		private TMP_Text lootDropAmountLabel;

		private TMP_Text lootStatus;

		private Button[] lootAmountButtons;

		private TMP_Text[] lootAmountLabels;

		private TMP_InputField lootAmountField;

		private Slider lootAmountSlider;

		private Button lootDropButton;

		private TMP_Text lootDropButtonLabel;

		private int lootAmount = LootLockerPolicy.DropOptions[0];

		private int lootSelected = -1;

		private int lootDragSlot = -1;

		private bool lootDropHover;

		private Image lootDragGhost;

		private GameObject lootFollowed;

		private string lootShownCaption;

		private string lootShownStatus;

		private string lootShownDropLabel;

		private int lootShownTotal;

		private int lootShownUsed;

		private int lootShownLeaving;

		private int lootShownDropVariant;

		private int lootShownDropSlot;

		private bool lootShownAtLimit;

		private int lootShownAmount;

		private int lootShownAmountMax;

		private bool lootSliderSetting;

		private HayTool lootShownDropTool = HayTool.None;

		private int lootShownBoxState = -1;

		private const float PaintPanelWidth = 1500f;

		private const float PaintPanelHeight = 800f;

		private const float PaintCardWidth = 1464f;

		private const float PaintCardHeight = 764f;

		private const float PaintCanvasHeight = 716f;

		private const float PaintCanvasWidth = 559.375f;

		private const float PaintColumnLeft = 615.375f;

		private const float PaintColumnWidth = 824.625f;

		private const int SwatchColumns = 8;

		private const float SwatchHeight = 56f;

		private const float PickerHeight = 330f;

		private const float BrushRowHeight = 64f;

		private const float BrushButtonWidth = 84f;

		private static readonly Color32[] paintSwatches = (Color32[])PaintingPolicy.DefaultSwatches.Clone();

		private static int paintSwatch = 3;

		private static int paintBrush = 2;

		private static bool paintEraser;

		private RawImage paintImage;

		private TMP_Text paintLoading;

		private Button[] paintSwatchButtons;

		private Button[] paintBrushButtons;

		private TMP_Text[] paintSwatchLabels;

		private TMP_Text[] paintBrushLabels;

		private Image[] paintSwatchFills;

		private CanvasCircleGraphic[] paintBrushDots;

		private Button paintEraserButton;

		private TMP_Text paintEraserLabel;

		private WardrobeColorPicker paintPicker;

		private ulong paintCanvas;

		private PaintingCanvasData paintData;

		private bool painting;

		private bool paintPending;

		private Vector2Int paintLast;

		private readonly List<byte> paintPoints = new List<byte>(64);

		private int paintLength;

		private float nextPaintSend;

		private const float PanelWidth = 1180f;

		private const float BlockCentreY = 10f;

		private const float ListInset = 18f;

		private const float CardSpacing = 16f;

		private const float CardHeight = 150f;

		private const float TitleHeight = 58f;

		private const float TitleGap = 20f;

		private const float CardInset = 24f;

		private const float CaptionTop = 18f;

		private const float CaptionHeight = 40f;

		private const float ChoiceBottom = 18f;

		private const float ChoiceHeight = 58f;

		private const float ChoiceGap = 10f;

		private static readonly Color CardFill = new Color(0f, 0f, 0f, 0.24f);

		private static readonly Color CardBorder = new Color(1f, 1f, 1f, 0.2f);

		private GameObject screen;

		private HayTool screenTool = HayTool.None;

		private static readonly Color PlainHayColor = new Color(0.86f, 0.74f, 0.46f, 1f);

		private const int FilterColumns = 4;

		private const float FilterTileHeight = 112f;

		private const float FilterIconSize = 56f;

		private const float FilterCardHeight = 318f;

		private byte filterShown;

		private byte filterNetworkSeen;

		private float filterPendingUntil;

		private const int ConfirmValue = -1;

		private int siloAmount = SiloStorageUpgrade.ReleaseOptions[0];

		private TMP_InputField siloAmountField;

		internal const int SiloAmountDigits = 6;

		private string shownSiloStatus;

		private PhysicsPlayerController owner;

		private HayInventoryWorldItem hopper;

		private HaystackDirector director;

		private readonly Setting[] settings = new Setting[2];

		private Button backButton;

		private Sprite panelSprite;

		private Sprite outlineSprite;

		private ScrollRect cardList;

		private float nextBorderPass;

		private float borderBurstUntil;

		private ProductionCanvasView borderStyle;

		private bool IsLootLocker
		{
			get
			{
				if (hopper != null)
				{
					return hopper.Tool == HayTool.LootLocker;
				}
				return false;
			}
		}

		private bool IsBlueprintShelf
		{
			get
			{
				if (hopper != null)
				{
					return hopper.Tool == HayTool.BlueprintShelf;
				}
				return false;
			}
		}

		private bool IsStorageWindow
		{
			get
			{
				if (!IsLootLocker)
				{
					return IsBlueprintShelf;
				}
				return true;
			}
		}

		private bool IsPainting
		{
			get
			{
				if (hopper != null)
				{
					return hopper.Tool == HayTool.Easel;
				}
				return false;
			}
		}

		private Color32 PaintColour
		{
			get
			{
				if (!paintEraser)
				{
					return paintSwatches[Mathf.Clamp(paintSwatch, 0, paintSwatches.Length - 1)];
				}
				if (paintData == null)
				{
					return PaintingPolicy.Ground;
				}
				return paintData.Palette[0];
			}
		}

		public static HopperSettingsMenu Active { get; private set; }

		public static bool IsLocalOpen
		{
			get
			{
				if (Active != null && Active.screen != null)
				{
					return Active.screen.activeSelf;
				}
				return false;
			}
		}

		private bool IsFilter
		{
			get
			{
				if (hopper != null)
				{
					return hopper.Tool == HayTool.FilterConveyor;
				}
				return false;
			}
		}

		private bool IsSilo
		{
			get
			{
				if (hopper != null)
				{
					return hopper.Tool == HayTool.StorageSilo;
				}
				return false;
			}
		}

		private bool IsCargoFilter
		{
			get
			{
				if (hopper != null)
				{
					return AutomationCargoFilter.IsConfigurable(hopper.Tool);
				}
				return false;
			}
		}

		internal static bool OpenDiceStakeFor(PhysicsPlayerController player, HaystackDirector source)
		{
			if (player == null || !player.IsOwner || !player.IsSpawned || source == null)
			{
				return false;
			}
			if (IsLocalOpen)
			{
				return true;
			}
			HopperSettingsMenu hopperSettingsMenu = Object.FindFirstObjectByType<HopperSettingsMenu>(FindObjectsInactive.Include);
			if (hopperSettingsMenu == null)
			{
				hopperSettingsMenu = new GameObject("Hopper settings menu").AddComponent<HopperSettingsMenu>();
			}
			hopperSettingsMenu.OpenDiceStake(player, source);
			return true;
		}

		private void OpenDiceStake(PhysicsPlayerController player, HaystackDirector source)
		{
			diceStake = true;
			findsClear = false;
			shownStakeAmounts = null;
			OpenScreen(player, null, source, HayTool.Dice);
		}

		private void BuildDiceStake(ProductionCanvasView style, GameObject shell, ScrollRect scroll)
		{
			float panelHeight = 186f;
			TMP_Text tMP_Text = LayoutShell(shell, scroll, panelHeight);
			if (tMP_Text != null)
			{
				UiTitleCase.Apply(tMP_Text, HayToolNames.DisplayName(HayTool.Dice));
			}
			settings[0] = (settings[1] = null);
			settings[0] = BuildSetting(style, scroll.content, 0, "Stake: share of the crew's money each roll plays for", DicePolicy.StakePercentOptions);
			WireNavigation();
		}

		private void TickDiceStake()
		{
			if (owner == null || !owner.IsSpawned || owner.IsCollapsed || director == null || !director.IsSpawned || director.GetEquippedTool(owner.OwnerClientId) != HayTool.Dice)
			{
				Close();
			}
			else
			{
				Refresh();
			}
		}

		private void RefreshDiceStake()
		{
			Setting setting = settings[0];
			if (setting == null || director == null)
			{
				return;
			}
			Show(setting, director.DiceStakePercent);
			StringBuilder stringBuilder = new StringBuilder();
			for (int i = 0; i < setting.Values.Length; i++)
			{
				stringBuilder.Append(director.DiceStakeCreditsAt(setting.Values[i])).Append(',');
			}
			string text = stringBuilder.ToString();
			if (text == shownStakeAmounts)
			{
				return;
			}
			shownStakeAmounts = text;
			for (int j = 0; j < setting.Values.Length; j++)
			{
				TMP_Text tMP_Text = setting.Labels[j];
				if (!(tMP_Text == null))
				{
					tMP_Text.richText = true;
					tMP_Text.text = GameLocalization.Format("{0}%", setting.Values[j]) + "\n<size=78%>" + EconomyDisplay.MoneyText("${0}", director.DiceStakeCreditsAt(setting.Values[j])) + "</size>";
				}
			}
		}

		internal static bool OpenFindsClearFor(PhysicsPlayerController player, HaystackDirector source)
		{
			if (player == null || !player.IsOwner || !player.IsSpawned || source == null)
			{
				return false;
			}
			if (IsLocalOpen)
			{
				return true;
			}
			HopperSettingsMenu hopperSettingsMenu = Object.FindFirstObjectByType<HopperSettingsMenu>(FindObjectsInactive.Include);
			if (hopperSettingsMenu == null)
			{
				hopperSettingsMenu = new GameObject("Hopper settings menu").AddComponent<HopperSettingsMenu>();
			}
			hopperSettingsMenu.diceStake = false;
			hopperSettingsMenu.findsClear = true;
			hopperSettingsMenu.findsKnown = false;
			hopperSettingsMenu.OpenScreen(player, null, source, (HayTool)253);
			if (hopperSettingsMenu.findsTiles != null && hopperSettingsMenu.findsTiles.Length != 0)
			{
				EventSystem.current?.SetSelectedGameObject(hopperSettingsMenu.findsTiles[0].gameObject);
			}
			return true;
		}

		private void BuildFindsClear(ProductionCanvasView style, GameObject shell, ScrollRect scroll)
		{
			settings[0] = (settings[1] = null);
			List<HayTool> list = new List<HayTool>(FindsClearPolicy.Kinds.Length);
			HayTool[] kinds = FindsClearPolicy.Kinds;
			foreach (HayTool hayTool in kinds)
			{
				if (director == null || director.AllowsTool(hayTool))
				{
					list.Add(hayTool);
				}
			}
			findsKinds = list.ToArray();
			int num = Mathf.Max(1, (findsKinds.Length + 6 - 1) / 6);
			float num2 = (float)num * 104f + (float)(num - 1) * 10f;
			float num3 = 66f + num2 + 18f;
			float panelHeight = 36f + num3 + 16f + 150f;
			TMP_Text tMP_Text = LayoutShell(shell, scroll, panelHeight);
			if (tMP_Text != null)
			{
				UiTitleCase.Apply(tMP_Text, "Sell finds");
			}
			RectTransform strip = FindsCard(style, scroll.content, "Sells: click an item to turn it on or off", num3, num2);
			findsTiles = new Button[findsKinds.Length];
			findsLabels = new TMP_Text[findsKinds.Length];
			for (int j = 0; j < findsKinds.Length; j++)
			{
				int num4 = j % 6;
				int num5 = j / 6;
				float y = 1f - (float)num5 / (float)num;
				float y2 = 1f - (float)(num5 + 1) / (float)num;
				int i = (int)findsKinds[j];
				Button button = LootButton(style, strip, "Find kind " + i, new Vector2((float)num4 / 6f, y2), new Vector2((float)(num4 + 1) / 6f, y), new Vector2((num4 == 0) ? 0f : 5f, (num5 == num - 1) ? 0f : 5f), new Vector2((num4 == 5) ? 0f : (-5f), (num5 == 0) ? 0f : (-5f)), out var text);
				text.rectTransform.anchorMin = Vector2.zero;
				text.rectTransform.anchorMax = new Vector2(1f, 0f);
				text.rectTransform.pivot = new Vector2(0.5f, 0f);
				text.rectTransform.offsetMin = new Vector2(8f, 6f);
				text.rectTransform.offsetMax = new Vector2(-8f, 42f);
				TMP_Text tMP_Text2 = text;
				float fontSizeMax = (text.fontSize = 22f);
				tMP_Text2.fontSizeMax = fontSizeMax;
				text.fontSizeMin = 13f;
				text.text = GameLocalization.Text(HayToolNames.DisplayName(findsKinds[j]));
				Image image = Image(button.transform, "Icon", LootIcon(findsKinds[j], 0), Color.white);
				image.type = UnityEngine.UI.Image.Type.Simple;
				image.preserveAspect = true;
				image.enabled = image.sprite != null;
				Place(image.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(52f, 52f));
				HayTool kind = findsKinds[j];
				button.onClick.AddListener(() =>
				{
					ToggleFindsKind(kind);
				});
				findsTiles[j] = button;
				findsLabels[j] = text;
			}
			RectTransform strip2 = FindsCard(style, scroll.content, "Sells the kinds of dug-up finds you choose. Finds you hold or display are kept.", 150f, 58f);
			findsAllButton = LootButton(style, strip2, "Select all", Vector2.zero, new Vector2(1f / 3f, 1f), Vector2.zero, new Vector2(-5f, 0f), out findsAllLabel);
			findsAllLabel.text = GameLocalization.Text("Select all");
			findsAllButton.onClick.AddListener(() =>
			{
				SetAllFindsKinds(clear: true);
			});
			findsNoneButton = LootButton(style, strip2, "Select none", new Vector2(1f / 3f, 0f), new Vector2(2f / 3f, 1f), new Vector2(5f, 0f), new Vector2(-5f, 0f), out findsNoneLabel);
			findsNoneLabel.text = GameLocalization.Text("Select none");
			findsNoneButton.onClick.AddListener(() =>
			{
				SetAllFindsKinds(clear: false);
			});
			findsClearButton = LootButton(style, strip2, "Sell finds", new Vector2(2f / 3f, 0f), Vector2.one, new Vector2(5f, 0f), Vector2.zero, out findsClearLabel);
			findsClearLabel.text = GameLocalization.Text("Sell finds");
			findsClearButton.onClick.AddListener(() =>
			{
				director?.ClearFindsOwner();
			});
			WireFindsNavigation();
		}

		private RectTransform FindsCard(ProductionCanvasView style, Transform content, string caption, float height, float stripHeight)
		{
			GameObject obj = new GameObject(caption, typeof(RectTransform), typeof(LayoutElement));
			obj.transform.SetParent(content, worldPositionStays: false);
			LayoutElement component = obj.GetComponent<LayoutElement>();
			float preferredHeight = (component.minHeight = height);
			component.preferredHeight = preferredHeight;
			Image image = Image(obj.transform, "Card", panelSprite, CardFill);
			Stretch(image.rectTransform, Vector2.zero, Vector2.zero);
			if (outlineSprite != null)
			{
				Stretch(Image(image.transform, "Card border", outlineSprite, CardBorder).rectTransform, Vector2.zero, Vector2.zero);
			}
			PaintCaption(style, image.transform, caption, 24f, 18f, 1096f);
			RectTransform obj2 = (RectTransform)new GameObject("Choices", typeof(RectTransform)).transform;
			obj2.SetParent(image.transform, worldPositionStays: false);
			obj2.anchorMin = new Vector2(0f, 0f);
			obj2.anchorMax = new Vector2(1f, 0f);
			obj2.pivot = new Vector2(0.5f, 0f);
			obj2.offsetMin = new Vector2(24f, 18f);
			obj2.offsetMax = new Vector2(-24f, 18f + stripHeight);
			obj2.localScale = Vector3.one;
			return obj2;
		}

		private void WireFindsNavigation()
		{
			int num = findsTiles.Length;
			int num2 = (num + 6 - 1) / 6;
			Button[] array = new Button[3] { findsAllButton, findsNoneButton, findsClearButton };
			for (int i = 0; i < num; i++)
			{
				int num3 = i % 6;
				int num4 = i / 6;
				Selectable selectOnDown = ((i + 6 < num) ? findsTiles[i + 6] : ((num4 < num2 - 1) ? findsTiles[num - 1] : array[Mathf.Clamp(num3 * array.Length / 6, 0, array.Length - 1)]));
				findsTiles[i].navigation = new Navigation
				{
					mode = Navigation.Mode.Explicit,
					selectOnLeft = ((num3 > 0) ? findsTiles[i - 1] : null),
					selectOnRight = ((num3 < 5 && i + 1 < num) ? findsTiles[i + 1] : null),
					selectOnUp = ((i >= 6) ? findsTiles[i - 6] : null),
					selectOnDown = selectOnDown
				};
			}
			int num5 = (num2 - 1) * 6;
			for (int j = 0; j < array.Length; j++)
			{
				array[j].navigation = new Navigation
				{
					mode = Navigation.Mode.Explicit,
					selectOnLeft = ((j > 0) ? array[j - 1] : null),
					selectOnRight = ((j + 1 < array.Length) ? array[j + 1] : null),
					selectOnUp = ((num > 0) ? findsTiles[Mathf.Min(num - 1, num5 + j * 6 / array.Length)] : null),
					selectOnDown = backButton
				};
			}
			if (backButton != null)
			{
				Navigation navigation = backButton.navigation;
				navigation.mode = Navigation.Mode.Explicit;
				navigation.selectOnUp = findsClearButton;
				backButton.navigation = navigation;
			}
		}

		private void TickFindsClear()
		{
			if (owner == null || !owner.IsSpawned || owner.IsCollapsed || director == null || !director.IsSpawned || director.IsPileResetting || director.IsVictory || !director.WithinFindsClearReach(owner.transform.position))
			{
				Close();
			}
			else
			{
				Refresh();
			}
		}

		private void RefreshFindsClear()
		{
			if (findsTiles == null || director == null)
			{
				return;
			}
			(ulong Low, ulong High) findsClearKept = director.FindsClearKept;
			ulong item = findsClearKept.Low;
			ulong item2 = findsClearKept.High;
			bool flag = item == findsLow && item2 == findsHigh;
			if (!findsKnown || flag || !(Time.unscaledTime < findsPendingUntil))
			{
				if (flag)
				{
					findsPendingUntil = 0f;
				}
				if (!(findsKnown & flag))
				{
					findsKnown = true;
					findsPendingUntil = 0f;
					findsLow = item;
					findsHigh = item2;
					ShowFindsKinds();
				}
			}
		}

		private void ShowFindsKinds()
		{
			for (int i = 0; i < findsTiles.Length; i++)
			{
				ProductionCanvasView.SetSelectedFill(findsTiles[i], findsLabels[i], !FindsClearPolicy.Keeps(findsLow, findsHigh, findsKinds[i]));
			}
		}

		private void ToggleFindsKind(HayTool kind)
		{
			if (!(director == null))
			{
				FindsClearPolicy.Set(ref findsLow, ref findsHigh, kind, !FindsClearPolicy.Keeps(findsLow, findsHigh, kind));
				SendFindsKinds();
			}
		}

		private void SetAllFindsKinds(bool clear)
		{
			if (!(director == null) && findsKinds != null)
			{
				HayTool[] array = findsKinds;
				foreach (HayTool tool in array)
				{
					FindsClearPolicy.Set(ref findsLow, ref findsHigh, tool, !clear);
				}
				SendFindsKinds();
			}
		}

		private void SendFindsKinds()
		{
			findsPendingUntil = Time.unscaledTime + 1.5f;
			ShowFindsKinds();
			director.SetFindsClearKeptOwner(findsLow, findsHigh);
		}

		private void BuildLootLocker(ProductionCanvasView style, GameObject shell, ScrollRect scroll)
		{
			settings[0] = (settings[1] = null);
			Scrollbar scrollbarSource = shell.transform.Find("Design Frame")?.Find("Settings Scrollbar")?.GetComponent<Scrollbar>();
			TMP_Text tMP_Text = LayoutShell(shell, scroll, 780f, 1400f);
			if (tMP_Text != null)
			{
				UiTitleCase.Apply(tMP_Text, HayToolNames.DisplayName(hopper.Tool));
			}
			GameObject obj = new GameObject("Loot Locker", typeof(RectTransform), typeof(LayoutElement));
			obj.transform.SetParent(scroll.content, worldPositionStays: false);
			LayoutElement component = obj.GetComponent<LayoutElement>();
			float preferredHeight = (component.minHeight = 744f);
			component.preferredHeight = preferredHeight;
			Image image = Image(obj.transform, "Card", panelSprite, CardFill);
			Stretch(image.rectTransform, Vector2.zero, Vector2.zero);
			BuildLootList(style, image.transform, scrollbarSource);
			BuildLootDropBox(style, image.transform);
			BuildLootAmount(style, image.transform);
			WireLootNavigation();
		}

		private void BuildLootList(ProductionCanvasView style, Transform card, Scrollbar scrollbarSource)
		{
			lootCaption = PaintCaption(style, card, "Stored loot", 24f, 18f, 642f);
			lootCaption.richText = true;
			RectTransform rectTransform = PaintStrip(card, "Loot list", 24f, 66f, 642f, 654f);
			lootList = rectTransform.gameObject.AddComponent<ScrollRect>();
			Image image = Image(rectTransform, "Viewport", null, new Color(0f, 0f, 0f, 0f));
			image.raycastTarget = true;
			image.gameObject.AddComponent<RectMask2D>();
			Stretch(image.rectTransform, Vector2.zero, new Vector2(-24f, 0f));
			RectTransform rectTransform2 = (RectTransform)new GameObject("Rows", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)).transform;
			rectTransform2.SetParent(image.transform, worldPositionStays: false);
			rectTransform2.anchorMin = new Vector2(0f, 1f);
			rectTransform2.anchorMax = new Vector2(1f, 1f);
			rectTransform2.pivot = new Vector2(0.5f, 1f);
			Vector2 offsetMin = (rectTransform2.offsetMax = Vector2.zero);
			rectTransform2.offsetMin = offsetMin;
			rectTransform2.localScale = Vector3.one;
			VerticalLayoutGroup component = rectTransform2.GetComponent<VerticalLayoutGroup>();
			component.spacing = 10f;
			component.childAlignment = TextAnchor.UpperLeft;
			component.padding = new RectOffset(8, 8, 8, 8);
			bool childControlWidth = (component.childControlHeight = true);
			component.childControlWidth = childControlWidth;
			component.childForceExpandWidth = true;
			component.childForceExpandHeight = false;
			rectTransform2.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			lootList.viewport = image.rectTransform;
			lootList.content = rectTransform2;
			lootList.horizontal = false;
			lootList.vertical = true;
			lootList.movementType = ScrollRect.MovementType.Clamped;
			lootList.inertia = false;
			lootList.scrollSensitivity = ((cardList != null) ? Mathf.Max(cardList.scrollSensitivity, 30f) : 40f);
			if (scrollbarSource != null)
			{
				Scrollbar scrollbar = Object.Instantiate(scrollbarSource, card, worldPositionStays: false);
				scrollbar.name = "Loot scrollbar";
				ProductionCanvasView.ClearClonedControlEvents(scrollbar.gameObject);
				TopLeft((RectTransform)scrollbar.transform, 654f, 66f, 12f, 654f);
				scrollbar.direction = Scrollbar.Direction.BottomToTop;
				scrollbar.navigation = new Navigation
				{
					mode = Navigation.Mode.None
				};
				scrollbar.gameObject.SetActive(value: true);
				lootList.verticalScrollbar = scrollbar;
				lootList.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
			}
			lootTiles = new Button[24];
			lootNames = new TMP_Text[24];
			lootCountLabels = new TMP_Text[24];
			lootIcons = new Image[24];
			float preferredHeight;
			for (int i = 0; i < 24; i++)
			{
				Button button = LootButton(style, rectTransform2, "Loot slot " + i, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, out var text);
				LayoutElement layoutElement = button.gameObject.AddComponent<LayoutElement>();
				preferredHeight = (layoutElement.minHeight = 72f);
				layoutElement.preferredHeight = preferredHeight;
				Image image2 = Image(button.transform, "Icon", null, Color.white);
				image2.type = UnityEngine.UI.Image.Type.Simple;
				image2.preserveAspect = true;
				image2.enabled = false;
				Place(image2.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(52f, 52f));
				text.rectTransform.offsetMin = new Vector2(82f, 4f);
				text.rectTransform.offsetMax = new Vector2(-112f, -4f);
				text.alignment = TextAlignmentOptions.MidlineLeft;
				TMP_Text tMP_Text = text;
				preferredHeight = (text.fontSize = 26f);
				tMP_Text.fontSizeMax = preferredHeight;
				text.fontSizeMin = 16f;
				TMP_Text tMP_Text2 = Object.Instantiate(text, button.transform, worldPositionStays: false);
				tMP_Text2.name = "Count";
				Place(tMP_Text2.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(96f, 44f));
				tMP_Text2.alignment = TextAlignmentOptions.MidlineRight;
				tMP_Text2.textWrappingMode = TextWrappingModes.NoWrap;
				preferredHeight = (tMP_Text2.fontSize = 26f);
				tMP_Text2.fontSizeMax = preferredHeight;
				tMP_Text2.fontSizeMin = 16f;
				tMP_Text2.raycastTarget = false;
				GameLocalization.KeepOriginal(tMP_Text2);
				int slot = i;
				button.onClick.AddListener(() =>
				{
					SelectLootSlot(slot);
				});
				button.gameObject.AddComponent<LootLockerSlotDrag>().Configure(this, slot);
				button.gameObject.SetActive(value: false);
				lootTiles[i] = button;
				lootNames[i] = text;
				lootCountLabels[i] = tMP_Text2;
				lootIcons[i] = image2;
			}
			lootEmptyLabel = PaintCaption(style, rectTransform, IsBlueprintShelf ? FactoryCatalog.Description(HayTool.BlueprintShelf) : "Run a conveyor into the back of a Loot Locker to keep every find that arrives, up to 100 of a kind per slot.", 24f, 257f, 594f);
			lootEmptyLabel.rectTransform.sizeDelta = new Vector2(594f, 140f);
			lootEmptyLabel.alignment = TextAlignmentOptions.Center;
			lootEmptyLabel.textWrappingMode = TextWrappingModes.Normal;
			TMP_Text tMP_Text3 = lootEmptyLabel;
			preferredHeight = (lootEmptyLabel.fontSize = 26f);
			tMP_Text3.fontSizeMax = preferredHeight;
			lootEmptyLabel.fontSizeMin = 18f;
			lootEmptyLabel.color = new Color(1f, 1f, 1f, 0.7f);
		}

		private void BuildLootDropBox(ProductionCanvasView style, Transform card)
		{
			PaintCaption(style, card, IsBlueprintShelf ? "Drag a blueprint here to drop it in front of the shelf" : "Drag an item here to drop it in front of the locker", 698f, 18f, 642f);
			lootDropBox = Image(card, "Loot drop box", panelSprite, LootBoxFill);
			TopLeft(lootDropBox.rectTransform, 698f, 66f, 642f, 390f);
			lootDropBox.raycastTarget = true;
			lootDropBox.gameObject.AddComponent<LootLockerDropArea>().Configure(this);
			lootDropBorder = Image(lootDropBox.transform, "Drop box border", outlineSprite, CardBorder);
			Stretch(lootDropBorder.rectTransform, Vector2.zero, Vector2.zero);
			lootDropIcon = Image(lootDropBox.transform, "Chosen item", null, Color.white);
			lootDropIcon.type = UnityEngine.UI.Image.Type.Simple;
			lootDropIcon.preserveAspect = true;
			lootDropIcon.enabled = false;
			Place(lootDropIcon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(190f, 190f));
			float num = 594f;
			lootDropLabel = PaintCaption(style, lootDropBox.transform, "Drop here", 24f, 0f, num);
			lootDropLabel.alignment = TextAlignmentOptions.Center;
			lootDropLabel.textWrappingMode = TextWrappingModes.Normal;
			lootDropLabel.rectTransform.sizeDelta = new Vector2(num, 64f);
			TMP_Text tMP_Text = lootDropLabel;
			float fontSizeMax = (lootDropLabel.fontSize = 34f);
			tMP_Text.fontSizeMax = fontSizeMax;
			lootDropLabel.fontSizeMin = 22f;
			lootDropAmountLabel = PaintCaption(style, lootDropBox.transform, string.Empty, 24f, 0f, num);
			lootDropAmountLabel.alignment = TextAlignmentOptions.Center;
			TMP_Text tMP_Text2 = lootDropAmountLabel;
			fontSizeMax = (lootDropAmountLabel.fontSize = 30f);
			tMP_Text2.fontSizeMax = fontSizeMax;
			lootStatus = PaintCaption(style, lootDropBox.transform, string.Empty, 24f, 326f, num);
			lootStatus.alignment = TextAlignmentOptions.Center;
			lootStatus.richText = true;
			TMP_Text tMP_Text3 = lootStatus;
			fontSizeMax = (lootStatus.fontSize = 24f);
			tMP_Text3.fontSizeMax = fontSizeMax;
			lootStatus.fontSizeMin = 16f;
		}

		private void BuildLootAmount(ProductionCanvasView style, Transform card)
		{
			PaintCaption(style, card, "Amount to drop", 698f, 472f, 642f);
			RectTransform rectTransform = PaintStrip(card, "Loot amounts", 698f, 520f, 642f, 58f);
			int num = LootLockerPolicy.DropOptions.Length;
			lootAmountButtons = new Button[num];
			lootAmountLabels = new TMP_Text[num];
			for (int i = 0; i < num; i++)
			{
				int amount = LootLockerPolicy.DropOptions[i];
				float num2 = 0.62f / (float)num;
				Button button = LootButton(style, rectTransform, "Loot amount " + amount, new Vector2(num2 * (float)i, 0f), new Vector2(num2 * (float)(i + 1), 1f), new Vector2((i == 0) ? 0f : 5f, 0f), new Vector2(-5f, 0f), out var text);
				text.text = ((amount <= 0) ? GameLocalization.Text("All") : amount.ToString(CultureInfo.CurrentCulture));
				button.onClick.AddListener(() =>
				{
					ChooseLootAmount(amount);
				});
				lootAmountButtons[i] = button;
				lootAmountLabels[i] = text;
			}
			lootAmountField = null;
			TMP_InputField tMP_InputField = style.SettingsRowTemplate("gfx_render_scale")?.input;
			float fontSizeMax;
			if (tMP_InputField != null)
			{
				lootAmountField = Object.Instantiate(tMP_InputField, rectTransform, worldPositionStays: false);
				lootAmountField.name = "Loot amount typed";
				ProductionCanvasView.ClearClonedControlEvents(lootAmountField.gameObject);
				RectTransform obj = (RectTransform)lootAmountField.transform;
				obj.anchorMin = new Vector2(0.62f, 0f);
				obj.anchorMax = Vector2.one;
				obj.pivot = new Vector2(0.5f, 0.5f);
				obj.offsetMin = new Vector2(5f, 0f);
				obj.offsetMax = Vector2.zero;
				obj.localScale = Vector3.one;
				lootAmountField.contentType = TMP_InputField.ContentType.IntegerNumber;
				lootAmountField.lineType = TMP_InputField.LineType.SingleLine;
				lootAmountField.characterLimit = 3;
				if (lootAmountField.textViewport != null)
				{
					RectTransform textViewport = lootAmountField.textViewport;
					textViewport.anchorMin = Vector2.zero;
					textViewport.anchorMax = Vector2.one;
					textViewport.offsetMin = new Vector2(16f, 4f);
					textViewport.offsetMax = new Vector2(-16f, -4f);
				}
				if (lootAmountField.textComponent != null)
				{
					RectTransform rectTransform2 = lootAmountField.textComponent.rectTransform;
					rectTransform2.anchorMin = Vector2.zero;
					rectTransform2.anchorMax = Vector2.one;
					Vector2 offsetMin = (rectTransform2.offsetMax = Vector2.zero);
					rectTransform2.offsetMin = offsetMin;
					lootAmountField.textComponent.alignment = TextAlignmentOptions.Center;
					lootAmountField.textComponent.enableAutoSizing = false;
					lootAmountField.textComponent.fontSize = 26f;
				}
				if (lootAmountField.placeholder is TMP_Text tMP_Text)
				{
					Stretch(tMP_Text.rectTransform, Vector2.zero, Vector2.zero);
					tMP_Text.text = GameLocalization.Text("Type an amount");
					GameLocalization.KeepOriginal(tMP_Text);
					tMP_Text.alignment = TextAlignmentOptions.Center;
					tMP_Text.enableAutoSizing = true;
					fontSizeMax = (tMP_Text.fontSize = 24f);
					tMP_Text.fontSizeMax = fontSizeMax;
					tMP_Text.fontSizeMin = 14f;
					tMP_Text.color = new Color(1f, 1f, 1f, 0.45f);
					tMP_Text.gameObject.SetActive(value: true);
				}
				lootAmountField.onValueChanged.AddListener(TypeLootAmount);
				lootAmountField.interactable = true;
				lootAmountField.gameObject.SetActive(value: true);
				ProductionUiSfxRelay.Attach(lootAmountField.gameObject, isSlider: false);
				MenuFocusRing.Attach(lootAmountField, outlineSprite);
			}
			lootAmountSlider = null;
			Slider slider = style.SettingsRowTemplate("gfx_render_scale")?.slider;
			if (slider != null)
			{
				RectTransform parent = PaintStrip(card, "Loot amount slider", 698f, 594f, 642f, 44f);
				lootAmountSlider = Object.Instantiate(slider, parent, worldPositionStays: false);
				lootAmountSlider.name = "Loot amount slider";
				ProductionCanvasView.ClearClonedControlEvents(lootAmountSlider.gameObject);
				lootAmountSlider.onValueChanged = new Slider.SliderEvent();
				RectTransform obj2 = (RectTransform)lootAmountSlider.transform;
				obj2.anchorMin = new Vector2(0f, 0.5f);
				obj2.anchorMax = new Vector2(1f, 0.5f);
				obj2.pivot = new Vector2(0.5f, 0.5f);
				obj2.anchoredPosition = Vector2.zero;
				obj2.sizeDelta = new Vector2(-24f, 30f);
				obj2.localScale = Vector3.one;
				obj2.localRotation = Quaternion.identity;
				lootAmountSlider.SetDirection(Slider.Direction.LeftToRight, includeRectLayouts: true);
				lootAmountSlider.wholeNumbers = true;
				lootAmountSlider.minValue = 1f;
				lootAmountSlider.maxValue = 100f;
				lootAmountSlider.onValueChanged.AddListener(SlideLootAmount);
				lootAmountSlider.interactable = true;
				lootAmountSlider.gameObject.SetActive(value: true);
				ProductionUiSfxRelay.Attach(lootAmountSlider.gameObject, isSlider: true);
				MenuFocusRing.Attach(lootAmountSlider, outlineSprite);
			}
			RectTransform strip = PaintStrip(card, "Loot drop", 698f, 656f, 642f, 64f);
			lootDropButton = LootButton(style, strip, "Loot drop button", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, out lootDropButtonLabel);
			lootDropButtonLabel.text = GameLocalization.Text("Drop");
			TMP_Text tMP_Text2 = lootDropButtonLabel;
			fontSizeMax = (lootDropButtonLabel.fontSize = 30f);
			tMP_Text2.fontSizeMax = fontSizeMax;
			lootDropButton.onClick.AddListener(DropSelectedLoot);
		}

		private Button LootButton(ProductionCanvasView style, RectTransform strip, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, out TMP_Text text)
		{
			Button button = Object.Instantiate(style.SettingsButtonTemplate("settings_apply"), strip, worldPositionStays: false);
			button.name = name;
			ProductionCanvasView.ClearClonedControlEvents(button.gameObject);
			RectTransform obj = (RectTransform)button.transform;
			obj.anchorMin = anchorMin;
			obj.anchorMax = anchorMax;
			obj.pivot = new Vector2(0.5f, 0.5f);
			obj.localScale = Vector3.one;
			obj.offsetMin = offsetMin;
			obj.offsetMax = offsetMax;
			text = button.GetComponentInChildren<TMP_Text>(includeInactive: true);
			text.rectTransform.anchorMin = Vector2.zero;
			text.rectTransform.anchorMax = Vector2.one;
			text.rectTransform.offsetMin = new Vector2(8f, 3f);
			text.rectTransform.offsetMax = new Vector2(-8f, -3f);
			text.alignment = TextAlignmentOptions.Center;
			text.textWrappingMode = TextWrappingModes.Normal;
			text.enableAutoSizing = true;
			text.fontSizeMin = 16f;
			TMP_Text obj2 = text;
			float fontSizeMax = (text.fontSize = 26f);
			obj2.fontSizeMax = fontSizeMax;
			text.text = string.Empty;
			GameLocalization.KeepOriginal(text);
			button.interactable = true;
			ProductionUiSfxRelay.Attach(button.gameObject, isSlider: false);
			MenuFocusRing.Attach(button, outlineSprite);
			ProductionCanvasView.SetSelectedFill(button, text, selected: false);
			button.gameObject.SetActive(value: true);
			return button;
		}

		private void WireLootNavigation()
		{
			if (lootTiles == null)
			{
				return;
			}
			Selectable selectable = null;
			Selectable selectable2 = null;
			Selectable selectable3 = ((lootAmountSlider != null) ? ((Selectable)lootAmountSlider) : ((Selectable)lootDropButton));
			for (int i = 0; i < lootTiles.Length; i++)
			{
				if (lootTiles[i].gameObject.activeSelf)
				{
					if (selectable == null)
					{
						selectable = lootTiles[i];
					}
					lootTiles[i].navigation = new Navigation
					{
						mode = Navigation.Mode.Explicit,
						selectOnUp = selectable2,
						selectOnDown = lootDropButton,
						selectOnRight = lootAmountButtons[0]
					};
					if (selectable2 != null)
					{
						Navigation navigation = selectable2.navigation;
						navigation.selectOnDown = lootTiles[i];
						selectable2.navigation = navigation;
					}
					selectable2 = lootTiles[i];
				}
			}
			Selectable selectable4 = ((lootSelected >= 0 && lootTiles[lootSelected].gameObject.activeSelf) ? lootTiles[lootSelected] : selectable);
			for (int j = 0; j < lootAmountButtons.Length; j++)
			{
				lootAmountButtons[j].navigation = new Navigation
				{
					mode = Navigation.Mode.Explicit,
					selectOnLeft = ((j > 0) ? lootAmountButtons[j - 1] : selectable4),
					selectOnRight = ((j + 1 < lootAmountButtons.Length) ? ((Selectable)lootAmountButtons[j + 1]) : ((Selectable)lootAmountField)),
					selectOnDown = selectable3
				};
			}
			if (lootAmountField != null)
			{
				lootAmountField.navigation = new Navigation
				{
					mode = Navigation.Mode.Explicit,
					selectOnLeft = lootAmountButtons[lootAmountButtons.Length - 1],
					selectOnDown = selectable3
				};
			}
			if (lootAmountSlider != null)
			{
				lootAmountSlider.navigation = new Navigation
				{
					mode = Navigation.Mode.Explicit,
					selectOnUp = lootAmountButtons[0],
					selectOnDown = lootDropButton
				};
			}
			lootDropButton.navigation = new Navigation
			{
				mode = Navigation.Mode.Explicit,
				selectOnUp = ((selectable3 == lootDropButton) ? lootAmountButtons[0] : selectable3),
				selectOnLeft = selectable4,
				selectOnDown = backButton
			};
			if (backButton != null)
			{
				Navigation navigation2 = backButton.navigation;
				navigation2.mode = Navigation.Mode.Explicit;
				navigation2.selectOnUp = lootDropButton;
				backButton.navigation = navigation2;
			}
		}

		private void OpenLootLocker()
		{
			EndLootDrag();
			lootSelected = -1;
			lootFollowed = null;
			lootShownCaption = (lootShownStatus = (lootShownDropLabel = null));
			lootShownBoxState = -1;
			lootShownAmount = (lootShownAmountMax = int.MinValue);
			for (int i = 0; i < 24; i++)
			{
				lootShownTools[i] = (HayTool)254;
				lootShownCounts[i] = -1;
			}
			RefreshLootLocker();
			if (lootList != null)
			{
				lootList.verticalNormalizedPosition = 1f;
			}
			GameObject gameObject = null;
			int num = 0;
			while (lootTiles != null && num < lootTiles.Length && gameObject == null)
			{
				if (lootTiles[num].gameObject.activeSelf)
				{
					gameObject = lootTiles[num].gameObject;
				}
				num++;
			}
			EventSystem.current?.SetSelectedGameObject((gameObject != null) ? gameObject : ((backButton != null) ? backButton.gameObject : null));
		}

		private void RefreshLootLocker()
		{
			if (lootTiles == null || director == null || hopper == null)
			{
				return;
			}
			int num = (IsBlueprintShelf ? director.ReadBlueprintShelfSlots(hopper.DropId, lootTools, lootVariants, lootCounts, lootPending) : director.ReadLootLockerSlots(hopper.DropId, lootTools, lootVariants, lootCounts, lootPending));
			int num2 = 0;
			int num3 = 0;
			bool flag = false;
			for (int i = 0; i < 24; i++)
			{
				if (lootCounts[i] > 0)
				{
					num2++;
				}
				num3 += lootPending[i];
				if (lootShownTools[i] != lootTools[i] || lootShownVariants[i] != lootVariants[i] || lootShownCounts[i] != lootCounts[i])
				{
					lootShownTools[i] = lootTools[i];
					lootShownVariants[i] = lootVariants[i];
					lootShownCounts[i] = lootCounts[i];
					flag |= ShowLootSlot(i);
				}
			}
			if (lootSelected >= 0 && lootCounts[lootSelected] <= 0)
			{
				SelectLootSlot(-1);
			}
			if (flag)
			{
				LootRowsChanged(num2);
			}
			ShowLootDropBox();
			ShowLootAmount();
			FollowLootSelection();
			bool worldItemLimitHit = director.WorldItemLimitHit;
			if (lootShownCaption == null || num != lootShownTotal || num2 != lootShownUsed || num3 != lootShownLeaving || worldItemLimitHit != lootShownAtLimit)
			{
				lootShownTotal = num;
				lootShownUsed = num2;
				lootShownLeaving = num3;
				lootShownAtLimit = worldItemLimitHit;
				string text = GameLocalization.Format(IsBlueprintShelf ? "Stored blueprints: {0}" : "Stored loot: {0}", num) + "  ·  " + GameLocalization.Format("Slots used: {0} / {1}", num2, 24);
				if (text != lootShownCaption)
				{
					lootShownCaption = text;
					lootCaption.text = text;
				}
				string text2 = string.Empty;
				if (num2 >= 24)
				{
					text2 = "<color=#FF6161>" + GameLocalization.Format("{0} is full", GameLocalization.Text(HayToolNames.DisplayName(hopper.Tool))) + "</color>";
				}
				if (num3 > 0)
				{
					text2 = text2 + ((text2.Length > 0) ? "  ·  " : string.Empty) + GameLocalization.Format("Dropping {0}", num3);
				}
				if (worldItemLimitHit)
				{
					text2 = text2 + ((text2.Length > 0) ? "  ·  " : string.Empty) + "<color=#FF6161>" + GameLocalization.Text("Too many items in the world") + "</color>";
				}
				if (text2 != lootShownStatus)
				{
					lootShownStatus = text2;
					lootStatus.text = text2;
				}
			}
		}

		private bool ShowLootSlot(int slot)
		{
			bool flag = lootCounts[slot] > 0;
			Image obj = lootIcons[slot];
			obj.sprite = (flag ? LootIcon(lootTools[slot], lootVariants[slot]) : null);
			obj.color = (flag ? LootIconTint(lootTools[slot], lootVariants[slot]) : Color.white);
			obj.enabled = obj.sprite != null;
			lootNames[slot].text = (flag ? GameLocalization.Text(LootKindName(lootTools[slot], lootVariants[slot])) : string.Empty);
			lootCountLabels[slot].text = (flag ? ("×" + lootCounts[slot].ToString(CultureInfo.CurrentCulture)) : string.Empty);
			ShowLootSelection(slot);
			GameObject gameObject = lootTiles[slot].gameObject;
			if (gameObject.activeSelf == flag)
			{
				return false;
			}
			gameObject.SetActive(flag);
			return true;
		}

		private void LootRowsChanged(int used)
		{
			WireLootNavigation();
			if (lootEmptyLabel != null)
			{
				lootEmptyLabel.gameObject.SetActive(used == 0);
			}
			EventSystem current = EventSystem.current;
			GameObject gameObject = ((current != null) ? current.currentSelectedGameObject : null);
			if (gameObject == null || gameObject.activeInHierarchy)
			{
				return;
			}
			GameObject gameObject2 = null;
			for (int i = 0; i < lootTiles.Length; i++)
			{
				if (!(gameObject2 == null))
				{
					break;
				}
				if (lootTiles[i].gameObject.activeSelf)
				{
					gameObject2 = lootTiles[i].gameObject;
				}
			}
			current.SetSelectedGameObject((gameObject2 != null) ? gameObject2 : lootDropButton.gameObject);
		}

		private void ShowLootSelection(int slot)
		{
			ProductionCanvasView.SetSelectedFill(lootTiles[slot], lootNames[slot], slot == lootSelected);
			lootCountLabels[slot].color = lootNames[slot].color;
		}

		private void FollowLootSelection()
		{
			EventSystem current = EventSystem.current;
			GameObject gameObject = ((current != null) ? current.currentSelectedGameObject : null);
			if (gameObject == lootFollowed)
			{
				return;
			}
			lootFollowed = gameObject;
			if (gameObject == null || lootList == null || !gameObject.transform.IsChildOf(lootList.content))
			{
				return;
			}
			Canvas.ForceUpdateCanvases();
			RectTransform content = lootList.content;
			RectTransform rectTransform = (RectTransform)gameObject.transform;
			float height = lootList.viewport.rect.height;
			float height2 = content.rect.height;
			if (!(height2 <= height))
			{
				rectTransform.GetWorldCorners(lootCorners);
				float num = 0f - content.InverseTransformPoint(lootCorners[1]).y;
				float num2 = 0f - content.InverseTransformPoint(lootCorners[0]).y;
				float num3 = content.anchoredPosition.y;
				if (num < num3)
				{
					num3 = num;
				}
				else if (num2 > num3 + height)
				{
					num3 = num2 - height;
				}
				content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(num3, 0f, height2 - height));
			}
		}

		private Color LootIconTint(HayTool tool, int variant)
		{
			if (!IsBlueprintShelf)
			{
				if (!LootLockerPolicy.IsRareHayKind(tool))
				{
					if (tool != HayTool.Needle)
					{
						return Color.white;
					}
					return SkinCatalog.RarityColor((ClawPrizeRarity)Mathf.Clamp(variant, 0, 3));
				}
				return HayRarityResolver.GetColor(LootLockerPolicy.RareHayRarity(tool));
			}
			return Color.white;
		}

		private Sprite LootIcon(HayTool tool, int variant)
		{
			if (!IsBlueprintShelf && LootLockerPolicy.IsRareHayKind(tool))
			{
				if (!lootIconCache.TryGetValue("RareHay", out var value))
				{
					value = (lootIconCache["RareHay"] = global::RecoveryArt.LoadSprite("UI/MinimalIcons/HayBundle"));
				}
				return value;
			}
			string text = (IsBlueprintShelf ? ("Blueprint " + tool) : LootLockerPolicy.IconName(tool, variant));
			if (!lootIconCache.TryGetValue(text, out var value2))
			{
				value2 = (IsBlueprintShelf ? null : global::RecoveryArt.LoadSprite("NeedleInAHaystack/ToolIcons/" + text));
				if (value2 == null)
				{
					value2 = CrewUpgradeMenu.ShopIcon(tool);
				}
				lootIconCache[text] = value2;
			}
			return value2;
		}

		private string LootKindName(HayTool tool, int variant)
		{
			if (!IsBlueprintShelf)
			{
				return LootLockerPolicy.KindName(tool, variant);
			}
			return BlueprintShelfPolicy.KindName(tool);
		}

		private int LootBoxSlot()
		{
			int num = ((lootDragSlot >= 0) ? lootDragSlot : lootSelected);
			if (num < 0 || lootCounts[num] <= 0)
			{
				return -1;
			}
			return num;
		}

		private void ShowLootDropBox()
		{
			if (!(lootDropBox == null))
			{
				int num = LootBoxSlot();
				HayTool hayTool = ((num >= 0) ? lootTools[num] : HayTool.None);
				int num2 = ((num >= 0) ? lootVariants[num] : 0);
				if (lootShownDropLabel == null || num != lootShownDropSlot || hayTool != lootShownDropTool || num2 != lootShownDropVariant)
				{
					lootShownDropSlot = num;
					lootShownDropTool = hayTool;
					lootShownDropVariant = num2;
					lootShownDropLabel = ((num >= 0) ? GameLocalization.Format("Drop {0} here", GameLocalization.Text(LootKindName(hayTool, num2))) : GameLocalization.Text("Drop here"));
					lootDropLabel.text = lootShownDropLabel;
					lootDropIcon.sprite = ((num >= 0) ? LootIcon(hayTool, num2) : null);
					lootDropIcon.color = ((num >= 0) ? LootIconTint(hayTool, num2) : Color.white);
					lootDropIcon.enabled = lootDropIcon.sprite != null;
					float num3 = (lootDropIcon.enabled ? 222f : 163f);
					lootDropLabel.rectTransform.anchoredPosition = new Vector2(24f, 0f - num3);
					lootDropAmountLabel.rectTransform.anchoredPosition = new Vector2(24f, 0f - (num3 + 60f));
				}
				int num4 = ((lootDragSlot >= 0) ? ((!lootDropHover) ? 1 : 2) : 0);
				if (num4 != lootShownBoxState)
				{
					lootShownBoxState = num4;
					lootDropBox.color = ((num4 == 2) ? LootBoxLitFill : LootBoxFill);
					lootDropBorder.color = num4 switch
					{
						1 => LootBoxReadyBorder, 
						2 => Color.white, 
						_ => CardBorder, 
					};
				}
			}
		}

		private void ShowLootAmount()
		{
			if (lootAmountButtons == null)
			{
				return;
			}
			int num = LootBoxSlot();
			int num2 = ((num >= 0) ? lootCounts[num] : (IsBlueprintShelf ? 99 : ((director != null) ? director.LootLockerSlotCapacity : 100)));
			if (lootAmount == lootShownAmount && num2 == lootShownAmountMax)
			{
				return;
			}
			lootShownAmount = lootAmount;
			lootShownAmountMax = num2;
			for (int i = 0; i < lootAmountButtons.Length; i++)
			{
				ProductionCanvasView.SetSelectedFill(lootAmountButtons[i], lootAmountLabels[i], LootLockerPolicy.DropOptions[i] == lootAmount);
			}
			if (lootAmountField != null && !lootAmountField.isFocused)
			{
				lootAmountField.SetTextWithoutNotify((lootAmount > 0) ? lootAmount.ToString(CultureInfo.InvariantCulture) : string.Empty);
			}
			int b = LootLockerPolicy.DropAmount(lootAmount, num2);
			if (lootAmountSlider != null)
			{
				lootSliderSetting = true;
				try
				{
					lootAmountSlider.maxValue = Mathf.Max(1, num2);
					lootAmountSlider.interactable = num2 > 1;
					lootAmountSlider.SetValueWithoutNotify(Mathf.Max(1, b));
				}
				finally
				{
					lootSliderSetting = false;
				}
			}
			lootDropAmountLabel.text = ((num >= 0) ? ("×" + b.ToString(CultureInfo.CurrentCulture)) : string.Empty);
			lootDropButton.interactable = num >= 0;
		}

		private void ChooseLootAmount(int amount)
		{
			lootAmount = Mathf.Clamp(amount, 0, LootLockerPolicy.MaximumDropRequest);
			ShowLootAmount();
		}

		private void TypeLootAmount(string text)
		{
			if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var result) && result > 0)
			{
				ChooseLootAmount(result);
			}
		}

		private void SlideLootAmount(float value)
		{
			if (!lootSliderSetting)
			{
				ChooseLootAmount(Mathf.Max(1, Mathf.RoundToInt(value)));
			}
		}

		private void SelectLootSlot(int slot)
		{
			if (lootTiles != null)
			{
				int num = lootSelected;
				lootSelected = ((slot >= 0 && slot < 24 && lootCounts[slot] > 0 && slot != num) ? slot : (-1));
				if (num >= 0)
				{
					ShowLootSelection(num);
				}
				if (lootSelected >= 0)
				{
					ShowLootSelection(lootSelected);
				}
				WireLootNavigation();
				ShowLootDropBox();
				ShowLootAmount();
			}
		}

		private void DropSelectedLoot()
		{
			if (lootSelected >= 0)
			{
				RequestLootDrop(lootSelected);
			}
		}

		private void RequestLootDrop(int slot)
		{
			if (!(director == null) && !(hopper == null) && slot >= 0 && slot < 24 && lootCounts[slot] > 0)
			{
				if (IsBlueprintShelf)
				{
					director.TakeBlueprintsOwner(hopper.DropId, slot, lootAmount);
				}
				else
				{
					director.DropLootOwner(hopper.DropId, slot, lootAmount);
				}
			}
		}

		internal void BeginLootDrag(int slot, PointerEventData data)
		{
			if (IsStorageWindow && lootTiles != null && slot >= 0 && slot < 24 && lootCounts[slot] > 0)
			{
				if (lootSelected != slot)
				{
					SelectLootSlot(slot);
				}
				lootDragSlot = slot;
				if (lootDragGhost == null)
				{
					lootDragGhost = Image(screen.transform, "Dragged loot", null, new Color(1f, 1f, 1f, 0.9f));
					lootDragGhost.type = UnityEngine.UI.Image.Type.Simple;
					lootDragGhost.preserveAspect = true;
					Place(lootDragGhost.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(78f, 78f));
				}
				lootDragGhost.sprite = lootIcons[slot].sprite;
				lootDragGhost.enabled = lootDragGhost.sprite != null;
				lootDragGhost.transform.SetAsLastSibling();
				MoveLootDrag(data);
				ShowLootDropBox();
			}
		}

		internal void MoveLootDrag(PointerEventData data)
		{
			if (lootDragSlot >= 0 && !(lootDragGhost == null) && data != null && RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)screen.transform, data.position, null, out var localPoint))
			{
				lootDragGhost.rectTransform.anchoredPosition = localPoint;
			}
		}

		internal void DropDraggedLoot()
		{
			int num = lootDragSlot;
			EndLootDrag();
			if (num >= 0)
			{
				RequestLootDrop(num);
			}
		}

		internal void SetLootDropHover(bool hover)
		{
			lootDropHover = hover;
			ShowLootDropBox();
		}

		private void EndLootDrag()
		{
			lootDragSlot = -1;
			lootDropHover = false;
			if (lootDragGhost != null)
			{
				lootDragGhost.enabled = false;
			}
			if (lootDropBox != null)
			{
				ShowLootDropBox();
			}
		}

		internal void CancelLootDrag()
		{
			EndLootDrag();
		}

		private void BuildPainting(ProductionCanvasView style, GameObject shell, ScrollRect scroll)
		{
			settings[0] = (settings[1] = null);
			TMP_Text tMP_Text = LayoutShell(shell, scroll, 800f, 1500f);
			if (tMP_Text != null)
			{
				UiTitleCase.Apply(tMP_Text, HayToolNames.DisplayName(HayTool.Easel));
			}
			GameObject obj = new GameObject("Painting", typeof(RectTransform), typeof(LayoutElement));
			obj.transform.SetParent(scroll.content, worldPositionStays: false);
			LayoutElement component = obj.GetComponent<LayoutElement>();
			float preferredHeight = (component.minHeight = 764f);
			component.preferredHeight = preferredHeight;
			Image image = Image(obj.transform, "Card", panelSprite, CardFill);
			Stretch(image.rectTransform, Vector2.zero, Vector2.zero);
			if (outlineSprite != null)
			{
				Stretch(Image(image.transform, "Card border", outlineSprite, CardBorder).rectTransform, Vector2.zero, Vector2.zero);
			}
			TopLeft(Image(image.transform, "Canvas frame", outlineSprite, CardBorder).rectTransform, 20f, 20f, 567.375f, 724f);
			paintImage = new GameObject("Painting canvas", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
			paintImage.transform.SetParent(image.transform, worldPositionStays: false);
			TopLeft(paintImage.rectTransform, 24f, 24f, 559.375f, 716f);
			paintImage.color = Color.white;
			paintImage.raycastTarget = true;
			paintImage.gameObject.AddComponent<PaintingCanvasInput>().Configure(this);
			paintLoading = PaintCaption(style, image.transform, "Loading", 24f, 362f, 559.375f);
			paintLoading.alignment = TextAlignmentOptions.Center;
			paintLoading.color = new Color(0.2f, 0.2f, 0.2f, 1f);
			PaintCaption(style, image.transform, "Palette", 615.375f, 18f, 824.625f);
			float num2 = 66f;
			int num3 = (paintSwatches.Length + 8 - 1) / 8;
			RectTransform strip = PaintStrip(image.transform, "Paints", 615.375f, num2, 824.625f, (float)num3 * 56f + (float)(num3 - 1) * 10f);
			paintSwatchButtons = new Button[paintSwatches.Length];
			paintSwatchLabels = new TMP_Text[paintSwatches.Length];
			paintSwatchFills = new Image[paintSwatches.Length];
			for (int i = 0; i < paintSwatches.Length; i++)
			{
				int num4 = i % 8;
				int num5 = i / 8;
				float y = 1f - (float)num5 / (float)num3;
				float y2 = 1f - (float)(num5 + 1) / (float)num3;
				Button button = LootButton(style, strip, "Paint " + i, new Vector2((float)num4 / 8f, y2), new Vector2((float)(num4 + 1) / 8f, y), new Vector2((num4 == 0) ? 0f : 5f, (num5 == num3 - 1) ? 0f : 5f), new Vector2((num4 == 7) ? 0f : (-5f), (num5 == 0) ? 0f : (-5f)), out var text);
				Image image2 = Image(button.transform, "Paint colour", panelSprite, paintSwatches[i]);
				Stretch(image2.rectTransform, new Vector2(8f, 8f), new Vector2(-8f, -8f));
				int swatch = i;
				button.onClick.AddListener(() =>
				{
					ChoosePaint(swatch);
				});
				paintSwatchButtons[i] = button;
				paintSwatchLabels[i] = text;
				paintSwatchFills[i] = image2;
			}
			float num6 = num2 + (float)num3 * 56f + (float)(num3 - 1) * 10f + 16f;
			PaintCaption(style, image.transform, "Pick a new color for the chosen paint", 615.375f, num6, 824.625f);
			float num7 = num6 + 40f + 8f;
			paintPicker = null;
			if (style.WardrobeColorPicker != null)
			{
				paintPicker = Object.Instantiate(style.WardrobeColorPicker, image.transform, worldPositionStays: false);
				paintPicker.name = "Paint color picker";
				TopLeft((RectTransform)paintPicker.transform, 615.375f, num7, 824.625f, 330f);
				paintPicker.gameObject.SetActive(value: true);
				paintPicker.ColorChanged += RecolourPaint;
			}
			float num8 = num7 + 330f + 16f;
			PaintCaption(style, image.transform, "Brush", 615.375f, num8, 824.625f);
			RectTransform strip2 = PaintStrip(image.transform, "Brushes", 615.375f, num8 + 40f + 8f, 824.625f, 64f);
			int num9 = PaintingPolicy.BrushRadii.Length;
			paintBrushButtons = new Button[num9];
			paintBrushLabels = new TMP_Text[num9];
			paintBrushDots = new CanvasCircleGraphic[num9];
			for (int num10 = 0; num10 < num9; num10++)
			{
				float num11 = (float)num10 * 94f;
				Button button2 = LootButton(style, strip2, "Brush " + num10, Vector2.zero, new Vector2(0f, 1f), new Vector2(num11, 0f), new Vector2(num11 + 84f, 0f), out var text2);
				CanvasCircleGraphic component2 = new GameObject("Brush size", typeof(RectTransform), typeof(CanvasRenderer), typeof(CanvasCircleGraphic)).GetComponent<CanvasCircleGraphic>();
				component2.transform.SetParent(button2.transform, worldPositionStays: false);
				component2.ConfigureRing(0f);
				component2.raycastTarget = false;
				float num12 = 8f + (float)PaintingPolicy.BrushRadii[num10] * 4.5f;
				Place(component2.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(num12, num12));
				int brush = num10;
				button2.onClick.AddListener(() =>
				{
					ChooseBrush(brush);
				});
				paintBrushButtons[num10] = button2;
				paintBrushLabels[num10] = text2;
				paintBrushDots[num10] = component2;
			}
			float x = (float)num9 * 94f;
			paintEraserButton = LootButton(style, strip2, "Eraser", Vector2.zero, new Vector2(1f, 1f), new Vector2(x, 0f), Vector2.zero, out paintEraserLabel);
			paintEraserLabel.text = GameLocalization.Text("Eraser");
			paintEraserButton.onClick.AddListener(ToggleEraser);
			WirePaintNavigation();
		}

		private TMP_Text PaintCaption(ProductionCanvasView style, Transform card, string caption, float left, float top, float width)
		{
			TMP_Text tMP_Text = Object.Instantiate(style.SettingsRowTemplate("gfx_shadows").label, card, worldPositionStays: false);
			tMP_Text.name = "Setting name";
			tMP_Text.gameObject.SetActive(value: true);
			TopLeft(tMP_Text.rectTransform, left, top, width, 40f);
			tMP_Text.alignment = TextAlignmentOptions.MidlineLeft;
			tMP_Text.color = Color.white;
			tMP_Text.raycastTarget = false;
			tMP_Text.enableAutoSizing = true;
			float fontSizeMax = (tMP_Text.fontSize = 30f);
			tMP_Text.fontSizeMax = fontSizeMax;
			tMP_Text.fontSizeMin = 18f;
			tMP_Text.text = GameLocalization.Text(caption);
			GameLocalization.KeepOriginal(tMP_Text);
			return tMP_Text;
		}

		private static RectTransform PaintStrip(Transform card, string name, float left, float top, float width, float height)
		{
			RectTransform obj = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
			obj.SetParent(card, worldPositionStays: false);
			TopLeft(obj, left, top, width, height);
			return obj;
		}

		private static void TopLeft(RectTransform rect, float left, float top, float width, float height)
		{
			Place(rect, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(left, 0f - top), new Vector2(width, height));
		}

		private void WirePaintNavigation()
		{
			int num = paintSwatchButtons.Length;
			int num2 = (num + 8 - 1) / 8;
			Selectable selectable = ((paintPicker != null) ? paintPicker.GetComponent<Selectable>() : null);
			Selectable selectable2 = ((selectable != null) ? selectable : paintBrushButtons[0]);
			Selectable selectOnUp = ((selectable != null) ? selectable : paintSwatchButtons[(num2 - 1) * 8]);
			for (int i = 0; i < num; i++)
			{
				int num3 = i % 8;
				paintSwatchButtons[i].navigation = new Navigation
				{
					mode = Navigation.Mode.Explicit,
					selectOnLeft = ((num3 > 0) ? paintSwatchButtons[i - 1] : null),
					selectOnRight = ((num3 < 7 && i + 1 < num) ? paintSwatchButtons[i + 1] : null),
					selectOnUp = ((i >= 8) ? paintSwatchButtons[i - 8] : null),
					selectOnDown = ((i + 8 < num) ? paintSwatchButtons[i + 8] : selectable2)
				};
			}
			List<Button> list = new List<Button>(paintBrushButtons) { paintEraserButton };
			for (int j = 0; j < list.Count; j++)
			{
				list[j].navigation = new Navigation
				{
					mode = Navigation.Mode.Explicit,
					selectOnLeft = ((j > 0) ? list[j - 1] : null),
					selectOnRight = ((j + 1 < list.Count) ? list[j + 1] : null),
					selectOnUp = selectOnUp,
					selectOnDown = backButton
				};
			}
			if (backButton != null)
			{
				Navigation navigation = backButton.navigation;
				navigation.mode = Navigation.Mode.Explicit;
				navigation.selectOnUp = paintEraserButton;
				backButton.navigation = navigation;
			}
		}

		private void OpenPainting()
		{
			EndPaint();
			paintCanvas = 0uL;
			paintData = null;
			RefreshPainting();
			ShowPaintTools();
			paintPicker?.SetColorWithoutNotify(paintSwatches[paintSwatch]);
			if (paintSwatchButtons != null && paintSwatchButtons.Length != 0)
			{
				EventSystem.current?.SetSelectedGameObject(paintSwatchButtons[paintSwatch].gameObject);
			}
		}

		private void RefreshPainting()
		{
			if (hopper == null || paintImage == null)
			{
				return;
			}
			ulong canvasIdentity = hopper.CanvasIdentity;
			if (canvasIdentity == 0L)
			{
				Close();
				return;
			}
			if (canvasIdentity != paintCanvas)
			{
				EndPaint();
				paintCanvas = canvasIdentity;
				paintData = PaintingStore.Ensure(canvasIdentity);
			}
			NetworkManager singleton = NetworkManager.Singleton;
			int num;
			if (singleton != null)
			{
				num = (singleton.IsServer ? 1 : 0);
				if (num != 0)
				{
					goto IL_0094;
				}
			}
			else
			{
				num = 0;
			}
			if (PaintingStore.ShouldRequest(paintData, Time.unscaledTimeAsDouble))
			{
				director?.RequestPaintingOwner(canvasIdentity);
			}
			goto IL_0094;
			IL_0094:
			Texture2D texture2D = PaintingStore.TextureFor(paintData);
			if (paintImage.texture != texture2D)
			{
				paintImage.texture = texture2D;
			}
			bool flag = num != 0 || paintData.Ready;
			if (paintLoading != null && paintLoading.gameObject.activeSelf == flag)
			{
				paintLoading.gameObject.SetActive(!flag);
			}
			if (paintPending && Time.unscaledTime >= nextPaintSend)
			{
				SendPaintStroke();
			}
		}

		private void ShowPaintTools()
		{
			if (paintSwatchButtons != null)
			{
				for (int i = 0; i < paintSwatchButtons.Length; i++)
				{
					ProductionCanvasView.SetSelectedFill(paintSwatchButtons[i], paintSwatchLabels[i], !paintEraser && i == paintSwatch);
					paintSwatchFills[i].color = paintSwatches[i];
				}
				for (int j = 0; j < paintBrushButtons.Length; j++)
				{
					ProductionCanvasView.SetSelectedFill(paintBrushButtons[j], paintBrushLabels[j], j == paintBrush);
					paintBrushDots[j].color = paintBrushLabels[j].color;
				}
				ProductionCanvasView.SetSelectedFill(paintEraserButton, paintEraserLabel, paintEraser);
			}
		}

		private void ChoosePaint(int swatch)
		{
			paintSwatch = Mathf.Clamp(swatch, 0, paintSwatches.Length - 1);
			paintEraser = false;
			paintPicker?.SetColorWithoutNotify(paintSwatches[paintSwatch]);
			ShowPaintTools();
		}

		private void RecolourPaint(Color32 colour)
		{
			paintSwatches[paintSwatch] = new Color32(colour.r, colour.g, colour.b, byte.MaxValue);
			paintEraser = false;
			ShowPaintTools();
		}

		private void ChooseBrush(int brush)
		{
			paintBrush = Mathf.Clamp(brush, 0, PaintingPolicy.BrushRadii.Length - 1);
			ShowPaintTools();
		}

		private void ToggleEraser()
		{
			paintEraser = !paintEraser;
			ShowPaintTools();
		}

		private bool TryPaintTexel(PointerEventData data, bool inside, out Vector2Int texel)
		{
			texel = default;
			if (paintImage == null || data == null)
			{
				return false;
			}
			RectTransform rectTransform = paintImage.rectTransform;
			if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, data.position, data.pressEventCamera, out var localPoint))
			{
				return false;
			}
			Rect rect = rectTransform.rect;
			Vector2 normalized = new Vector2((localPoint.x - rect.xMin) / rect.width, (localPoint.y - rect.yMin) / rect.height);
			if (inside && (normalized.x < 0f || normalized.x > 1f || normalized.y < 0f || normalized.y > 1f))
			{
				return false;
			}
			texel = PaintingPolicy.Texel(normalized);
			return true;
		}

		internal void BeginPaint(PointerEventData data)
		{
			if (IsPainting && IsLocalOpen && paintData != null && data.button == PointerEventData.InputButton.Left && TryPaintTexel(data, inside: true, out var texel))
			{
				EndPaint();
				painting = true;
				paintPoints.Clear();
				paintPoints.Add((byte)texel.x);
				paintPoints.Add((byte)texel.y);
				paintLength = 0;
				paintLast = texel;
				paintPending = true;
				PaintingStore.Predict(paintData, PaintColour, PaintingPolicy.BrushRadius(paintBrush), new byte[2]
				{
					(byte)texel.x,
					(byte)texel.y
				});
			}
		}

		internal void DragPaint(PointerEventData data)
		{
			if (painting && paintData != null && TryPaintTexel(data, inside: false, out var texel) && !(texel == paintLast))
			{
				int num = Mathf.Max(Mathf.Abs(texel.x - paintLast.x), Mathf.Abs(texel.y - paintLast.y));
				if (paintPoints.Count / 2 >= 32 || paintLength + num > 400)
				{
					SendPaintStroke();
				}
				paintPoints.Add((byte)texel.x);
				paintPoints.Add((byte)texel.y);
				paintLength += num;
				PaintingStore.Predict(paintData, PaintColour, PaintingPolicy.BrushRadius(paintBrush), new byte[4]
				{
					(byte)paintLast.x,
					(byte)paintLast.y,
					(byte)texel.x,
					(byte)texel.y
				});
				paintLast = texel;
				paintPending = true;
			}
		}

		internal void EndPaint()
		{
			if (painting || paintPending)
			{
				painting = false;
				SendPaintStroke();
			}
		}

		private void SendPaintStroke()
		{
			if (paintPending)
			{
				paintPending = false;
				if (paintPoints.Count >= 2 && director != null && hopper != null && hopper.IsSpawned && paintCanvas != 0L)
				{
					Color32 paintColour = PaintColour;
					director.SendPaintStrokeOwner(hopper.DropId, paintCanvas, new PaintStrokeMessage
					{
						R = paintColour.r,
						G = paintColour.g,
						B = paintColour.b,
						Radius = (byte)PaintingPolicy.BrushRadius(paintBrush),
						Eraser = paintEraser,
						Points = paintPoints.ToArray()
					});
				}
				nextPaintSend = Time.unscaledTime + 1f / 15f;
				paintPoints.Clear();
				paintPoints.Add((byte)paintLast.x);
				paintPoints.Add((byte)paintLast.y);
				paintLength = 0;
			}
		}

		public void Open(PhysicsPlayerController player, HayInventoryWorldItem machine, HaystackDirector source)
		{
			if (player.IsOwner && player.IsSpawned && !(machine == null) && (!(source != null) || !source.RefuseRoyaleUseOwner(machine)))
			{
				diceStake = (findsClear = false);
				OpenScreen(player, machine, source, machine.Tool);
			}
		}

		private void OpenScreen(PhysicsPlayerController player, HayInventoryWorldItem machine, HaystackDirector source, HayTool tool)
		{
			Active?.Close();
			owner = player;
			hopper = machine;
			director = source;
			if (screen != null && screenTool != tool)
			{
				Object.Destroy(screen);
				screen = null;
			}
			screenTool = tool;
			shownSiloStatus = null;
			if (screen == null && !Build())
			{
				return;
			}
			Active = this;
			screen.SetActive(value: true);
			owner.SetMenuInputMode(active: true);
			Setting[] array = settings;
			foreach (Setting setting in array)
			{
				if (setting != null)
				{
					setting.Shown = int.MinValue;
				}
			}
			Refresh();
			ShowSiloAmountText();
			Canvas.ForceUpdateCanvases();
			ShowListFromTop();
			CanvasDesignFrame[] componentsInChildren = screen.GetComponentsInChildren<CanvasDesignFrame>();
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].RefreshLayout();
			}
			TMP_Text[] componentsInChildren2 = screen.GetComponentsInChildren<TMP_Text>(includeInactive: true);
			for (int i = 0; i < componentsInChildren2.Length; i++)
			{
				GameLocalization.Attach(componentsInChildren2[i]);
			}
			if (borderStyle == null)
			{
				borderStyle = Object.FindFirstObjectByType<ProductionCanvasView>();
			}
			borderStyle?.SkinMenuBorders(screen.transform);
			borderBurstUntil = Time.unscaledTime + 0.5f;
			EventSystem.current?.SetSelectedGameObject(CurrentChoice(settings[0])?.gameObject);
			if (IsStorageWindow)
			{
				OpenLootLocker();
			}
			if (IsPainting)
			{
				OpenPainting();
			}
		}

		public void Close()
		{
			EndLootDrag();
			EndPaint();
			if (screen != null)
			{
				screen.SetActive(value: false);
			}
			if (Active == this)
			{
				Active = null;
			}
			if (owner != null && owner.IsOwner)
			{
				owner.SetMenuInputMode(active: false);
			}
		}

		private void OnDestroy()
		{
			Close();
			if (screen != null)
			{
				Object.Destroy(screen);
			}
		}

		private void Update()
		{
			if (Active != this || !IsLocalOpen)
			{
				return;
			}
			if (diceStake)
			{
				TickDiceStake();
			}
			else if (findsClear)
			{
				TickFindsClear();
			}
			else
			{
				if (owner == null || !owner.IsSpawned || owner.IsCollapsed || hopper == null || !hopper.IsSpawned || !hopper.ToolActive || director == null || director.IsPileResetting || director.IsVictory || director.RescueActive || Vector3.Distance(owner.transform.position, hopper.transform.position) > 5.5f)
				{
					Close();
					return;
				}
				Refresh();
			}
			if (!(Active != this) && IsLocalOpen && screen != null && (Time.unscaledTime >= nextBorderPass || Time.unscaledTime < borderBurstUntil))
			{
				nextBorderPass = Time.unscaledTime + 0.35f;
				if (borderStyle == null)
				{
					borderStyle = Object.FindFirstObjectByType<ProductionCanvasView>();
				}
				borderStyle?.SkinMenuBorders(screen.transform);
				if (lootAmountSlider != null && IsStorageWindow)
				{
					borderStyle?.SkinBorderArtSlider(lootAmountSlider);
				}
			}
		}

		private void Refresh()
		{
			if (diceStake)
			{
				RefreshDiceStake();
			}
			else if (findsClear)
			{
				RefreshFindsClear();
			}
			else if (IsStorageWindow)
			{
				RefreshLootLocker();
			}
			else if (IsPainting)
			{
				RefreshPainting();
			}
			else if (IsFilter)
			{
				Show(settings[0], hopper.MachineState);
			}
			else if (IsCargoFilter)
			{
				RefreshCargoFilter();
			}
			else if (IsSilo)
			{
				Show(settings[0], siloAmount);
				RefreshSiloStatus();
			}
			else
			{
				Show(settings[0], hopper.HopperBatch);
				Show(settings[1], hopper.HopperInterval);
			}
		}

		private void Show(Setting setting, int value)
		{
			if (setting != null && setting.Shown != value)
			{
				setting.Shown = value;
				for (int i = 0; i < setting.Choices.Length; i++)
				{
					ProductionCanvasView.SetSelectedFill(setting.Choices[i], setting.Labels[i], setting.Values[i] == value);
				}
				if (backButton != null && setting == settings[(!IsFilter) ? 1u : 0u] && !IsSilo)
				{
					Navigation navigation = backButton.navigation;
					navigation.mode = Navigation.Mode.Explicit;
					navigation.selectOnUp = CurrentChoice(setting);
					backButton.navigation = navigation;
				}
			}
		}

		private void Choose(int row, int value)
		{
			if (diceStake)
			{
				director?.SetDiceStakeOwner(value);
			}
			else
			{
				if (hopper == null || director == null)
				{
					return;
				}
				if (IsFilter)
				{
					director.ConfigureHopperOwner(hopper.DropId, value, 0);
				}
				else if (IsCargoFilter)
				{
					filterShown = AutomationCargoFilter.Normalize(filterShown ^ (1 << value));
					filterPendingUntil = Time.unscaledTime + 1.5f;
					ShowCargoFilter();
					director.ConfigureCargoFilterOwner(hopper.DropId, filterShown);
				}
				else if (IsSilo)
				{
					if (row == 0)
					{
						siloAmount = value;
						Show(settings[0], value);
						ShowSiloAmountText();
					}
					else if (hopper.StoredHay > 0)
					{
						director.ReleaseSiloOwner(hopper.DropId, siloAmount);
					}
				}
				else
				{
					bool flag = row == 0;
					director.ConfigureHopperOwner(hopper.DropId, flag ? value : hopper.HopperBatch, flag ? hopper.HopperInterval : value);
				}
			}
		}

		private void RefreshCargoFilter()
		{
			byte cargoFilterExcluded = hopper.CargoFilterExcluded;
			if ((settings[0] != null && settings[0].Shown == int.MinValue) || (cargoFilterExcluded != filterNetworkSeen && Time.unscaledTime >= filterPendingUntil) || (cargoFilterExcluded == filterShown && filterPendingUntil > 0f))
			{
				filterNetworkSeen = cargoFilterExcluded;
				filterShown = cargoFilterExcluded;
				filterPendingUntil = 0f;
				ShowCargoFilter();
			}
		}

		private void ShowCargoFilter()
		{
			Setting setting = settings[0];
			if (setting != null)
			{
				setting.Shown = filterShown;
				if (backButton != null && setting.Choices.Length != 0)
				{
					Navigation navigation = backButton.navigation;
					navigation.mode = Navigation.Mode.Explicit;
					navigation.selectOnUp = setting.Choices[(setting.Choices.Length - 1) / 4 * 4];
					backButton.navigation = navigation;
				}
				for (int i = 0; i < setting.Choices.Length; i++)
				{
					ProductionCanvasView.SetSelectedFill(setting.Choices[i], setting.Labels[i], AutomationCargoFilter.Allows(filterShown, setting.Values[i]));
				}
			}
		}

		private void RefreshSiloStatus()
		{
			Setting setting = settings[1];
			if (!(setting?.Caption == null))
			{
				string text = EconomyDisplay.HayText("Stored hay: {0:N0} / {1:N0}", hopper.StoredHay, director.StorageCapacity(HayTool.StorageSilo, placed: true));
				if (hopper.SiloPendingRelease > 0)
				{
					text = text + "  ·  " + EconomyDisplay.HayText("Releasing {0:N0} hay", hopper.SiloPendingRelease);
				}
				if (!(text == shownSiloStatus))
				{
					shownSiloStatus = text;
					setting.Caption.text = text;
					setting.Choices[0].interactable = hopper.StoredHay > 0;
				}
			}
		}

		private void BuildSiloAmountField(ProductionCanvasView style, Setting confirmCard)
		{
			siloAmountField = null;
			TMP_InputField tMP_InputField = style.SettingsRowTemplate("gfx_render_scale")?.input;
			if (!(tMP_InputField == null) && confirmCard != null && confirmCard.Choices.Length != 0)
			{
				RectTransform obj = (RectTransform)confirmCard.Choices[0].transform;
				Transform parent = obj.parent;
				obj.anchorMin = new Vector2(0.52f, 0f);
				siloAmountField = Object.Instantiate(tMP_InputField, parent, worldPositionStays: false);
				siloAmountField.name = "Silo amount";
				ProductionCanvasView.ClearClonedControlEvents(siloAmountField.gameObject);
				RectTransform obj2 = (RectTransform)siloAmountField.transform;
				obj2.anchorMin = new Vector2(0f, 0f);
				obj2.anchorMax = new Vector2(0.48f, 1f);
				obj2.pivot = new Vector2(0.5f, 0.5f);
				Vector2 offsetMin = (obj2.offsetMax = Vector2.zero);
				obj2.offsetMin = offsetMin;
				obj2.localScale = Vector3.one;
				siloAmountField.contentType = TMP_InputField.ContentType.IntegerNumber;
				siloAmountField.lineType = TMP_InputField.LineType.SingleLine;
				siloAmountField.characterLimit = 6;
				if (siloAmountField.textViewport != null)
				{
					RectTransform textViewport = siloAmountField.textViewport;
					textViewport.anchorMin = Vector2.zero;
					textViewport.anchorMax = Vector2.one;
					textViewport.offsetMin = new Vector2(16f, 4f);
					textViewport.offsetMax = new Vector2(-16f, -4f);
				}
				if (siloAmountField.textComponent != null)
				{
					RectTransform rectTransform = siloAmountField.textComponent.rectTransform;
					rectTransform.anchorMin = Vector2.zero;
					rectTransform.anchorMax = Vector2.one;
					offsetMin = (rectTransform.offsetMax = Vector2.zero);
					rectTransform.offsetMin = offsetMin;
					siloAmountField.textComponent.alignment = TextAlignmentOptions.Center;
					siloAmountField.textComponent.enableAutoSizing = false;
					siloAmountField.textComponent.fontSize = 26f;
				}
				if (siloAmountField.placeholder is TMP_Text tMP_Text)
				{
					Stretch(tMP_Text.rectTransform, Vector2.zero, Vector2.zero);
					tMP_Text.text = GameLocalization.Text("Type an amount");
					GameLocalization.KeepOriginal(tMP_Text);
					tMP_Text.alignment = TextAlignmentOptions.Center;
					tMP_Text.enableAutoSizing = false;
					tMP_Text.fontSize = 24f;
					tMP_Text.color = new Color(1f, 1f, 1f, 0.45f);
					tMP_Text.gameObject.SetActive(value: true);
				}
				siloAmountField.onValueChanged.AddListener(TypeSiloAmount);
				siloAmountField.interactable = true;
				siloAmountField.gameObject.SetActive(value: true);
				ProductionUiSfxRelay.Attach(siloAmountField.gameObject, isSlider: false);
				MenuFocusRing.Attach(siloAmountField, outlineSprite);
				ShowSiloAmountText();
			}
		}

		private void TypeSiloAmount(string text)
		{
			if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var result) && result > 0)
			{
				siloAmount = Mathf.Min(result, SiloStorageUpgrade.Capacity(6));
				Show(settings[0], siloAmount);
			}
		}

		private void ShowSiloAmountText()
		{
			if (!(siloAmountField == null))
			{
				siloAmountField.SetTextWithoutNotify((siloAmount > 0) ? siloAmount.ToString(CultureInfo.InvariantCulture) : string.Empty);
			}
		}

		private static Button CurrentChoice(Setting setting)
		{
			if (setting == null || setting.Choices.Length == 0)
			{
				return null;
			}
			for (int i = 0; i < setting.Values.Length; i++)
			{
				if (setting.Values[i] == setting.Shown)
				{
					return setting.Choices[i];
				}
			}
			return setting.Choices[0];
		}

		private bool Build()
		{
			ProductionCanvasView productionCanvasView = Object.FindFirstObjectByType<ProductionCanvasView>();
			if (productionCanvasView == null || productionCanvasView.SettingsScreenTemplate == null || productionCanvasView.SettingsButtonTemplate("settings_apply") == null || productionCanvasView.SettingsRowTemplate("gfx_shadows")?.label == null)
			{
				return false;
			}
			if (!productionCanvasView.TryGetTutorialStyle(out panelSprite, out outlineSprite, out var _, out var _, out var _, out var _))
			{
				panelSprite = (outlineSprite = null);
			}
			screen = new GameObject("Hopper settings", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
			Canvas component = screen.GetComponent<Canvas>();
			component.renderMode = RenderMode.ScreenSpaceOverlay;
			component.sortingOrder = 1800;
			CanvasScaler component2 = screen.GetComponent<CanvasScaler>();
			CanvasScaler component3 = productionCanvasView.Canvas.GetComponent<CanvasScaler>();
			component2.uiScaleMode = component3.uiScaleMode;
			component2.referenceResolution = component3.referenceResolution;
			component2.matchWidthOrHeight = component3.matchWidthOrHeight;
			component2.screenMatchMode = component3.screenMatchMode;
			GameObject gameObject = Object.Instantiate(productionCanvasView.SettingsScreenTemplate.gameObject, screen.transform, worldPositionStays: false);
			ProductionCanvasView.ClearClonedControlEvents(gameObject);
			CanvasGroup component4 = gameObject.GetComponent<CanvasGroup>();
			component4.alpha = 1f;
			bool interactable = (component4.blocksRaycasts = true);
			component4.interactable = interactable;
			ScrollRect scrollRect = (cardList = gameObject.GetComponentInChildren<ScrollRect>(includeInactive: true));
			foreach (Transform item in scrollRect.content)
			{
				item.gameObject.SetActive(value: false);
				Object.Destroy(item.gameObject);
			}
			if (scrollRect.content.TryGetComponent<VerticalLayoutGroup>(out var component5))
			{
				int num = Mathf.RoundToInt(18f);
				component5.spacing = 16f;
				component5.padding = new RectOffset(num, num, num, num);
			}
			backButton = null;
			Button[] componentsInChildren = gameObject.GetComponentsInChildren<Button>(includeInactive: true);
			foreach (Button button in componentsInChildren)
			{
				bool flag2 = button.name == "settings_back";
				button.gameObject.SetActive(flag2);
				if (flag2)
				{
					button.interactable = true;
					button.onClick.AddListener(Close);
					MenuFocusRing.Attach(button, outlineSprite);
					backButton = button;
				}
			}
			TMP_Text[] componentsInChildren2 = gameObject.GetComponentsInChildren<TMP_Text>(includeInactive: true);
			foreach (TMP_Text tMP_Text in componentsInChildren2)
			{
				if (tMP_Text.name == "settings_status")
				{
					tMP_Text.gameObject.SetActive(value: false);
				}
			}
			if (diceStake)
			{
				BuildDiceStake(productionCanvasView, gameObject, scrollRect);
				gameObject.SetActive(value: true);
				return true;
			}
			if (findsClear)
			{
				BuildFindsClear(productionCanvasView, gameObject, scrollRect);
				gameObject.SetActive(value: true);
				return true;
			}
			if (IsStorageWindow)
			{
				BuildLootLocker(productionCanvasView, gameObject, scrollRect);
				gameObject.SetActive(value: true);
				return true;
			}
			if (IsPainting)
			{
				BuildPainting(productionCanvasView, gameObject, scrollRect);
				gameObject.SetActive(value: true);
				return true;
			}
			int num2 = ((IsFilter || IsCargoFilter) ? 1 : 2);
			float panelHeight = 36f + (float)num2 * (IsCargoFilter ? 318f : 150f) + (float)(num2 - 1) * 16f;
			TMP_Text tMP_Text2 = LayoutShell(gameObject, scrollRect, panelHeight);
			if (tMP_Text2 != null)
			{
				UiTitleCase.Apply(tMP_Text2, IsCargoFilter ? HayToolNames.DisplayName(hopper.Tool) : (IsFilter ? "Filter conveyor" : (IsSilo ? "Storage silo" : "Hopper settings")));
			}
			settings[0] = (settings[1] = null);
			if (IsFilter)
			{
				settings[0] = BuildSetting(productionCanvasView, scrollRect.content, 0, "Filter", new int[3] { 0, 1, 2 });
			}
			else if (IsCargoFilter)
			{
				settings[0] = BuildSetting(productionCanvasView, scrollRect.content, 0, "Picks up: click an item to turn it on or off", new int[8] { 0, 1, 2, 3, 4, 5, 6, 7 });
			}
			else if (IsSilo)
			{
				settings[0] = BuildSetting(productionCanvasView, scrollRect.content, 0, "Amount to release", SiloStorageUpgrade.ReleaseOptions);
				settings[1] = BuildSetting(productionCanvasView, scrollRect.content, 1, "Storage silo", new int[1] { -1 });
				BuildSiloAmountField(productionCanvasView, settings[1]);
			}
			else
			{
				settings[0] = BuildSetting(productionCanvasView, scrollRect.content, 0, "Batch size", HayInventoryWorldItem.HopperBatchOptions);
				settings[1] = BuildSetting(productionCanvasView, scrollRect.content, 1, "Release interval", HayInventoryWorldItem.HopperIntervalOptions);
			}
			WireNavigation();
			gameObject.SetActive(value: true);
			return true;
		}

		private Setting BuildSetting(ProductionCanvasView style, Transform content, int row, string caption, int[] values)
		{
			GameObject obj = new GameObject(caption, typeof(RectTransform), typeof(LayoutElement));
			obj.transform.SetParent(content, worldPositionStays: false);
			int num = (IsCargoFilter ? 4 : values.Length);
			int num2 = (values.Length + num - 1) / num;
			float num3 = (IsCargoFilter ? ((float)num2 * 112f + (float)(num2 - 1) * 10f) : 58f);
			LayoutElement component = obj.GetComponent<LayoutElement>();
			float preferredHeight = (component.minHeight = (IsCargoFilter ? 318f : 150f));
			component.preferredHeight = preferredHeight;
			Image image = Image(obj.transform, "Card", panelSprite, CardFill);
			Stretch(image.rectTransform, Vector2.zero, Vector2.zero);
			if (outlineSprite != null)
			{
				Stretch(Image(image.transform, "Card border", outlineSprite, CardBorder).rectTransform, Vector2.zero, Vector2.zero);
			}
			TMP_Text tMP_Text = Object.Instantiate(style.SettingsRowTemplate("gfx_shadows").label, image.transform, worldPositionStays: false);
			tMP_Text.name = "Setting name";
			tMP_Text.gameObject.SetActive(value: true);
			Place(tMP_Text.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -18f), new Vector2(1096f, 40f));
			tMP_Text.alignment = TextAlignmentOptions.MidlineLeft;
			tMP_Text.color = Color.white;
			tMP_Text.raycastTarget = false;
			tMP_Text.enableAutoSizing = true;
			preferredHeight = (tMP_Text.fontSize = 30f);
			tMP_Text.fontSizeMax = preferredHeight;
			tMP_Text.fontSizeMin = 22f;
			tMP_Text.text = GameLocalization.Text(caption);
			GameLocalization.KeepOriginal(tMP_Text);
			if (IsSilo)
			{
				tMP_Text.richText = true;
			}
			RectTransform rectTransform = (RectTransform)new GameObject("Choices", typeof(RectTransform)).transform;
			rectTransform.SetParent(image.transform, worldPositionStays: false);
			rectTransform.anchorMin = new Vector2(0f, 0f);
			rectTransform.anchorMax = new Vector2(1f, 0f);
			rectTransform.pivot = new Vector2(0.5f, 0f);
			rectTransform.offsetMin = new Vector2(24f, 18f);
			rectTransform.offsetMax = new Vector2(-24f, 18f + num3);
			rectTransform.localScale = Vector3.one;
			Setting setting = new Setting
			{
				Choices = new Button[values.Length],
				Labels = new TMP_Text[values.Length],
				Values = values,
				Caption = tMP_Text
			};
			for (int i = 0; i < values.Length; i++)
			{
				int value = values[i];
				Button button = Object.Instantiate(style.SettingsButtonTemplate("settings_apply"), rectTransform, worldPositionStays: false);
				button.name = "Choice " + value;
				ProductionCanvasView.ClearClonedControlEvents(button.gameObject);
				RectTransform obj2 = (RectTransform)button.transform;
				int num6 = i % num;
				int num7 = i / num;
				float y = 1f - (float)num7 / (float)num2;
				obj2.anchorMin = new Vector2(y: 1f - (float)(num7 + 1) / (float)num2, x: (float)num6 / (float)num);
				obj2.anchorMax = new Vector2((float)(num6 + 1) / (float)num, y);
				obj2.pivot = new Vector2(0.5f, 0.5f);
				obj2.localScale = Vector3.one;
				obj2.offsetMin = new Vector2((num6 == 0) ? 0f : 5f, (num7 == num2 - 1) ? 0f : 5f);
				obj2.offsetMax = new Vector2((num6 == num - 1) ? 0f : (-5f), (num7 == 0) ? 0f : (-5f));
				TMP_Text componentInChildren = button.GetComponentInChildren<TMP_Text>(includeInactive: true);
				componentInChildren.rectTransform.anchorMin = Vector2.zero;
				componentInChildren.rectTransform.anchorMax = Vector2.one;
				componentInChildren.rectTransform.offsetMin = new Vector2(8f, 3f);
				componentInChildren.rectTransform.offsetMax = new Vector2(-8f, -3f);
				componentInChildren.alignment = TextAlignmentOptions.Center;
				componentInChildren.textWrappingMode = TextWrappingModes.Normal;
				componentInChildren.enableAutoSizing = true;
				componentInChildren.fontSizeMin = 16f;
				preferredHeight = (componentInChildren.fontSize = 26f);
				componentInChildren.fontSizeMax = preferredHeight;
				componentInChildren.text = ChoiceText(value);
				GameLocalization.KeepOriginal(componentInChildren);
				if (IsCargoFilter)
				{
					AddFilterIcon(button, componentInChildren, value);
				}
				button.interactable = true;
				button.onClick.AddListener(() =>
				{
					Choose(row, value);
				});
				ProductionUiSfxRelay.Attach(button.gameObject, isSlider: false);
				MenuFocusRing.Attach(button, outlineSprite);
				ProductionCanvasView.SetSelectedFill(button, componentInChildren, selected: false);
				button.gameObject.SetActive(value: true);
				setting.Choices[i] = button;
				setting.Labels[i] = componentInChildren;
			}
			return setting;
			string ChoiceText(int option)
			{
				if (diceStake)
				{
					return GameLocalization.Format("{0}%", option);
				}
				if (IsFilter)
				{
					return GameLocalization.Text(FilterConveyorPolicy.Name(option));
				}
				if (IsCargoFilter)
				{
					return GameLocalization.Text(AutomationCargoFilter.Name(option));
				}
				if (IsSilo)
				{
					return option switch
					{
						0 => GameLocalization.Text("All"), 
						-1 => GameLocalization.Text("Confirm"), 
						_ => option.ToString("N0", CultureInfo.CurrentCulture), 
					};
				}
				if (row == 0)
				{
					return option.ToString(CultureInfo.InvariantCulture);
				}
				if (option != 0)
				{
					return GameLocalization.Format("Every {0}s", option);
				}
				return GameLocalization.Text("As soon as possible");
			}
		}

		private static void AddFilterIcon(Button button, TMP_Text label, int kind)
		{
			label.rectTransform.anchorMin = Vector2.zero;
			label.rectTransform.anchorMax = new Vector2(1f, 0f);
			label.rectTransform.pivot = new Vector2(0.5f, 0f);
			label.rectTransform.offsetMin = new Vector2(8f, 8f);
			label.rectTransform.offsetMax = new Vector2(-8f, 48f);
			bool flag = kind == 4;
			bool flag2 = kind >= 5;
			Sprite sprite = global::RecoveryArt.LoadSprite(flag ? "NeedleInAHaystack/ToolIcons/Needle" : (kind switch
			{
				7 => "UI/MinimalIcons/HeavyHay", 
				6 => "UI/MinimalIcons/HayPaste", 
				5 => "UI/MinimalIcons/CompostBale", 
				_ => "UI/MinimalIcons/HayBundle", 
			}));
			if (!(sprite == null))
			{
				Image image = Image(button.transform, "Icon", sprite, (flag | flag2) ? Color.white : ((kind == 0) ? PlainHayColor : HayRarityResolver.GetColor((HayRarity)kind)));
				image.type = UnityEngine.UI.Image.Type.Simple;
				image.preserveAspect = true;
				Place(image.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(56f, 56f));
			}
		}

		private void WireNavigation()
		{
			if (IsCargoFilter && settings[0] != null)
			{
				Button[] choices = settings[0].Choices;
				for (int i = 0; i < choices.Length; i++)
				{
					choices[i].navigation = new Navigation
					{
						mode = Navigation.Mode.Explicit,
						selectOnLeft = ((i % 4 > 0) ? choices[i - 1] : null),
						selectOnRight = ((i % 4 < 3 && i + 1 < choices.Length) ? choices[i + 1] : null),
						selectOnUp = ((i >= 4) ? choices[i - 4] : null),
						selectOnDown = ((i + 4 < choices.Length) ? choices[i + 4] : backButton)
					};
				}
				return;
			}
			int rows = ((settings[1] == null) ? 1 : 2);
			for (int j = 0; j < rows; j++)
			{
				Button[] choices2 = settings[j].Choices;
				int k;
				for (k = 0; k < choices2.Length; k++)
				{
					choices2[k].navigation = new Navigation
					{
						mode = Navigation.Mode.Explicit,
						selectOnLeft = ((k > 0) ? choices2[k - 1] : null),
						selectOnRight = ((k + 1 < choices2.Length) ? choices2[k + 1] : null),
						selectOnUp = Across(j - 1),
						selectOnDown = ((j + 1 < rows) ? Across(j + 1) : backButton)
					};
				}
				Button Across(int other)
				{
					if (other < 0 || other >= rows)
					{
						return null;
					}
					Button[] choices3 = settings[other].Choices;
					int num = Mathf.Clamp(Mathf.RoundToInt(((float)k + 0.5f) * (float)choices3.Length / (float)choices2.Length - 0.5f), 0, choices3.Length - 1);
					return choices3[num];
				}
			}
			if (siloAmountField != null && settings[1] != null && settings[1].Choices.Length != 0 && settings[0] != null)
			{
				Button button = settings[1].Choices[0];
				Navigation navigation = button.navigation;
				navigation.selectOnLeft = siloAmountField;
				button.navigation = navigation;
				siloAmountField.navigation = new Navigation
				{
					mode = Navigation.Mode.Explicit,
					selectOnRight = button,
					selectOnUp = settings[0].Choices[0],
					selectOnDown = backButton
				};
			}
		}

		private void ShowListFromTop()
		{
			if (!(cardList == null) && !(cardList.content == null))
			{
				cardList.StopMovement();
				RectTransform content = cardList.content;
				content.anchoredPosition = new Vector2(content.anchoredPosition.x, 0f);
			}
		}

		private static TMP_Text LayoutShell(GameObject shell, ScrollRect scroll, float panelHeight, float panelWidth = 1180f)
		{
			Transform obj = shell.transform.Find("Design Frame");
			RectTransform rectTransform = obj?.Find("Settings Panel") as RectTransform;
			if (rectTransform == null && scroll != null)
			{
				rectTransform = scroll.transform as RectTransform;
			}
			TMP_Text tMP_Text = obj?.Find("Settings Title")?.GetComponent<TMP_Text>();
			Transform transform = obj?.Find("Settings Scrollbar");
			float num = 78f + panelHeight;
			float num2 = 10f - num * 0.5f + panelHeight * 0.5f;
			if (rectTransform != null)
			{
				Place(rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, num2), new Vector2(panelWidth, panelHeight));
			}
			if (tMP_Text != null)
			{
				Place(tMP_Text.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, num2 + panelHeight * 0.5f + 20f + 29f), new Vector2(panelWidth, 58f));
				tMP_Text.alignment = TextAlignmentOptions.Center;
				tMP_Text.enableAutoSizing = true;
				tMP_Text.fontSizeMax = tMP_Text.fontSize;
				tMP_Text.fontSizeMin = tMP_Text.fontSize * 0.6f;
			}
			if (transform != null)
			{
				transform.gameObject.SetActive(value: false);
			}
			if (scroll != null)
			{
				scroll.vertical = false;
				scroll.verticalScrollbar = null;
			}
			return tMP_Text;
		}

		private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
		{
			Vector2 anchorMin = (rect.anchorMax = anchor);
			rect.anchorMin = anchorMin;
			rect.pivot = pivot;
			rect.anchoredPosition = position;
			rect.sizeDelta = size;
			rect.localScale = Vector3.one;
		}

		private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
		{
			rect.anchorMin = Vector2.zero;
			rect.anchorMax = Vector2.one;
			rect.pivot = new Vector2(0.5f, 0.5f);
			rect.offsetMin = min;
			rect.offsetMax = max;
			rect.localScale = Vector3.one;
		}

		private static Image Image(Transform parent, string name, Sprite sprite, Color color)
		{
			Image component = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
			component.transform.SetParent(parent, worldPositionStays: false);
			component.sprite = sprite;
			component.type = ((sprite != null) ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple);
			component.color = color;
			component.raycastTarget = false;
			return component;
		}
	}
}
