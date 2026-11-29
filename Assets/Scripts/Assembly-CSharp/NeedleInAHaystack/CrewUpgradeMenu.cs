using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using NeedleInAHaystack.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	public sealed class CrewUpgradeMenu : MonoBehaviour
	{
		private sealed class Section
		{
			public RectTransform Root;

			public RectTransform Grid;

			public TMP_Text Title;

			public TMP_Text Count;
		}

		private enum TreeStatus
		{
			Locked = 0,
			Available = 1,
			TooExpensive = 2,
			AtLimit = 3,
			Maxed = 4,
			Owned = 5
		}

		private sealed class TreeCard
		{
			public RectTransform Root;

			public Image Card;

			public Image Border;

			public Image Accent;

			public Image Icon;

			public GameObject Lock;

			public GameObject Fresh;

			public GameObject Stepper;

			public TMP_Text Title;

			public TMP_Text Status;

			public TMP_Text Price;

			public TMP_Text Quantity;

			public UpgradeLevelCircles Levels;

			public Button Button;

			public Button Minus;

			public Button Plus;

			public Image ButtonEdge;

			public Image ButtonArt;

			public Vector2 Centre;

			public float PressedAt = -10f;

			public float DeniedAt = -10f;

			public float ConfirmedAt = -10f;

			public bool Flashing;
		}

		private sealed class TreeHeading
		{
			public ShopProgressionGraph.Band Band;

			public TMP_Text Count;
		}

		private const int ShopGridColumns = 4;

		private const float ShopTileGap = 16f;

		private const float ShopTileInset = 14f;

		private const float ShopTileIcon = 104f;

		private const float ShopTileStepperButton = 38f;

		private const float ShopTileStepperLabel = 42f;

		private const float ShopTileButtonHeight = 50f;

		private readonly Vector2[] buyBase = new Vector2[RowCapacity];

		private readonly int[] displayOrder = new int[RowCapacity];

		private GameObject lastRevealed;

		private EventSystem phoneMutedNavigation;

		private const int PrewarmSortingOrder = -32768;

		private const int PrewarmShowFrames = 10;

		private const float CoverOpaque = 0.999f;

		private static int lastPrewarmFrame = -10;

		private bool prewarmQueued;

		private bool prewarming;

		private bool prewarmed;

		private int prewarmSortingOrder;

		private CanvasGroup prewarmLock;

		private readonly List<bool> prewarmPage = new List<bool>();

		private readonly List<bool> openPage = new List<bool>();

		private const float NavY = 447f;

		private const float NavHeight = 66f;

		private const float TabWidth = 340f;

		private const float PanelLeft = -526f;

		private const float PanelRight = 830f;

		private const float PanelTop = 403f;

		private const float PanelBottom = -430f;

		private const float TextWidth = 820f;

		private const float ToolbarY = 372f;

		private const float ToolbarHeight = 52f;

		private const float ToolbarListTop = 335f;

		private const float FilterSize = 60f;

		private const float FilterGap = 10f;

		private const float SearchWidth = 460f;

		private static readonly Color FilterInk = new Color(0.07f, 0.085f, 0.1f, 1f);

		private const string GoodHex = "#87CE7F";

		private const string LockHex = "#C9CED3";

		private const string AccentHex = "#FFFFFF";

		private static readonly Color Muted = new Color32(201, 206, 211, byte.MaxValue);

		private static readonly Color AccentColor = Color.white;

		private static readonly Color Warning = new Color32(239, 101, 91, byte.MaxValue);

		private static readonly Color Unaffordable = new Color(1f, 1f, 1f, 0.45f);

		private static readonly Color GoodColor = new Color32(135, 206, 127, byte.MaxValue);

		private static readonly Color MoneyColor = new Color32(135, 206, 127, byte.MaxValue);

		private static readonly Color CardFill = new Color(0f, 0f, 0f, 0.24f);

		private static readonly Color CardFillLocked = new Color(0f, 0f, 0f, 0.12f);

		private static readonly Color CardBorder = new Color(1f, 1f, 1f, 0.2f);

		private static readonly int[] CrewUpgrades = new int[6] { 0, 1, 9, 10, 11, 58 };

		internal static bool PreviewDemoLayoutForTesting;

		private readonly RectTransform[] rowRoots = new RectTransform[RowCapacity];

		private readonly Image[] cards = new Image[RowCapacity];

		private readonly Image[] borders = new Image[RowCapacity];

		private readonly Image[] accents = new Image[RowCapacity];

		private readonly Image[] icons = new Image[RowCapacity];

		private readonly GameObject[] lockBadges = new GameObject[RowCapacity];

		private readonly GameObject[] newBadges = new GameObject[RowCapacity];

		private const float ShopBuyWidth = 250f;

		private const float StepperButton = 46f;

		private const float StepperLabel = 60f;

		private readonly int[] shopQuantities = new int[RowCapacity];

		private readonly GameObject[] stepperRoots = new GameObject[RowCapacity];

		private readonly TMP_Text[] quantityLabels = new TMP_Text[RowCapacity];

		private readonly Button[] minusButtons = new Button[RowCapacity];

		private readonly Button[] plusButtons = new Button[RowCapacity];

		private static readonly Color NewBadgeColor = new Color32(242, 181, 74, byte.MaxValue);

		private static readonly HashSet<HayTool> seenNewItems = new HashSet<HayTool>();

		private static bool seenNewLoaded;

		private readonly TMP_Text[] notes = new TMP_Text[RowCapacity];

		private readonly TMP_Text[] buyHints = new TMP_Text[RowCapacity];

		private readonly RectTransform[] columns = new RectTransform[RowCapacity];

		private readonly float[] rowBaseHeight = new float[RowCapacity];

		private readonly int[] rowGroup = new int[RowCapacity];

		private readonly List<Section> sections = new List<Section>();

		private readonly StringBuilder text = new StringBuilder(128);

		private Sprite panelSprite;

		private Sprite outlineSprite;

		private int hoveredRow = -1;

		private int firstRowSibling;

		private long shownState = long.MinValue;

		private float forceRefreshAt;

		private ScrollRect listScroll;

		private bool navigationDirty;

		private int filterGroup = -1;

		private string searchQuery = string.Empty;

		private bool scrollToTop;

		private TMP_InputField searchField;

		private RectTransform emptyRow;

		private readonly List<Button> filterButtons = new List<Button>();

		private readonly List<int> filterGroups = new List<int>();

		private readonly List<Graphic> filterGlyphs = new List<Graphic>();

		private readonly float[] pressedAt = new float[RowCapacity];

		private readonly float[] confirmedAt = new float[RowCapacity];

		private readonly bool[] flashing = new bool[RowCapacity];

		private int pendingRow = -1;

		private float pendingUntil;

		private long pendingCash;

		private int pendingLevel;

		private float cashPopAt = -10f;

		private long shownCash = long.MinValue;

		private static readonly Vector2 BuyButtonPosition = new Vector2(-26f, 12f);

		private readonly List<Button> navigationOrder = new List<Button>(RowCapacity);

		private static readonly Color LockTint = new Color32(byte.MaxValue, 178, 122, byte.MaxValue);

		internal const bool ShopTreeEnabled = true;

		internal const string ShopViewPreference = "shop-view-tabs";

		internal const string TreeViewLabel = "Tree view";

		internal const string TabViewLabel = "List view";

		private bool tabView;

		private RectTransform viewToggle;

		internal const string HideMaxedPreference = "shop-hide-maxed";

		internal const string HideMaxedLabel = "Hide maxed upgrades";

		internal const string ShowMaxedLabel = "Show maxed upgrades";

		private RectTransform hideMaxedToggle;

		private const float ViewToggleLeft = 198f;

		private const float ViewToggleRight = 434f;

		private const float TreeNodeWidth = 320f;

		private const float TreeNodeHeight = 130f;

		private const float TreeColumnGap = 64f;

		private const float TreeLaneGap = 24f;

		private const float TreeRowGap = 24f;

		private const float TreeOpeningZoom = 0.8f;

		private const float TreePadding = 24f;

		private const float TreeHeaderHeight = 54f;

		private const float TreeBandGap = 26f;

		private const float TreeGroupGap = 48f;

		private const int TreeMaximumRows = 6;

		private const float TreeTextLeft = 116f;

		private const float TreeStepperButton = 32f;

		private const float TreeStepperLabel = 44f;

		private static readonly Color LockedButtonEdge = new Color(1f, 1f, 1f, 0.3f);

		private const float TreeDetailsHeight = 116f;

		private const float TreeDetailsGap = 10f;

		private const float TreeButtonHeight = 40f;

		private static readonly Vector2 TreeButtonPosition = new Vector2(-14f, 12f);

		internal const string TreeMarketHint = "Buy it at the market.";

		internal const string TreeTooExpensive = "Too expensive";

		internal const string FreePurchaseLabel = "Buy · Free";

		internal const string FreePurchaseNote = "Your first one is free.";

		private ShopProgressionGraph treeGraph;

		private readonly List<TreeCard> treeCards = new List<TreeCard>();

		private readonly List<TreeHeading> treeHeadings = new List<TreeHeading>();

		private readonly List<int> treeReadingOrder = new List<int>();

		private readonly List<TreeStatus> treeStatuses = new List<TreeStatus>();

		private readonly List<long> treeCosts = new List<long>();

		private readonly Dictionary<GameObject, int> treeControls = new Dictionary<GameObject, int>();

		private readonly List<ProgressionTreeLinks.Link> treeLinkBuffer = new List<ProgressionTreeLinks.Link>();

		private ProgressionTreeLinks treeLinks;

		private ProgressionTreeViewport treeView;

		private long treeLinkState = long.MinValue;

		private int treeHovered = -1;

		private int treeFocus = -1;

		private int treeClicked = -1;

		private int treeSelectedSeen = -1;

		private Image treeDetailIcon;

		private GameObject treeDetailLock;

		private TMP_Text treeDetailTitle;

		private TMP_Text treeDetailState;

		private TMP_Text treeDetailNote;

		private GameObject canvas;

		private PhysicsPlayerController owner;

		private CrewUpgradeTerminal terminal;

		private bool remote;

		private bool shop;

		private NeedleCollectionBoard perkBoard;

		private bool perks;

		private bool orderingDirty;

		private ulong cachedPurchaseHistory;

		private bool handsOnly;

		private readonly TMP_Text[] titles = new TMP_Text[RowCapacity];

		private readonly TMP_Text[] effects = new TMP_Text[RowCapacity];

		private readonly TMP_Text[] prices = new TMP_Text[RowCapacity];

		private readonly Button[] buttons = new Button[RowCapacity];

		private readonly UpgradeLevelCircles[] levels = new UpgradeLevelCircles[RowCapacity];

		private readonly Dictionary<string, Sprite> upgradeIconCrops = new Dictionary<string, Sprite>();

		private readonly float[] deniedAt = new float[RowCapacity];

		private readonly List<int> priceOrder = new List<int>(RowCapacity);

		private TMP_Text cash;

		private TMP_Text cashCaption;

		private TMP_Text perkProgress;

		private TMP_Text shopTutorialNote;

		private RectTransform upgradesTab;

		private RectTransform shopTab;

		private RectTransform cashBox;

		private ProductionCanvasView settingsStyle;

		private float nextClick;

		private readonly int[] requestedLevel = new int[59];

		private readonly float[] requestedUntil = new float[59];

		internal const float ClickInterval = 0.12f;

		private float nextBorderPass;

		private float borderBurstUntil;

		private bool ShopGrid
		{
			get
			{
				if (shop && !perks && ProgressionView)
				{
					return !TreeView;
				}
				return false;
			}
		}

		private static bool ProgressionView
		{
			get
			{
				if (FullGameFeatures.Enabled)
				{
					return !PreviewDemoLayoutForTesting;
				}
				return false;
			}
		}

		private bool ShowsCrewEconomy
		{
			get
			{
				if (!perks && FullGameEconomy.Active)
				{
					return CompetitiveRace.Active == null;
				}
				return false;
			}
		}

		private bool TreeView
		{
			get
			{
				if (shop && !perks && ProgressionView)
				{
					return !tabView;
				}
				return false;
			}
		}

		private bool TreeOnly
		{
			get
			{
				if (ProgressionView && !handsOnly)
				{
					return !tabView;
				}
				return false;
			}
		}

		private bool OffersViewToggle
		{
			get
			{
				if (ProgressionView && !perks)
				{
					return !handsOnly;
				}
				return false;
			}
		}

		private static bool TabViewChosen => global::RecoveryPrefs.GetInt("shop-view-tabs", 0) == 1;

		private static bool HideMaxedChosen => global::RecoveryPrefs.GetInt("shop-hide-maxed", 0) == 1;

		private bool OffersHideMaxed
		{
			get
			{
				if (OffersViewToggle)
				{
					return !tabView;
				}
				return false;
			}
		}

		public static CrewUpgradeMenu Active { get; private set; }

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

		private HaystackDirector Director
		{
			get
			{
				if (!perks)
				{
					return terminal?.Director;
				}
				return perkBoard?.Director;
			}
		}

		private int CategoryCount
		{
			get
			{
				if (!perks)
				{
					if (!shop)
					{
						return UpgradeCategoryCount;
					}
					return FactoryCatalog.Items.Length;
				}
				return 26;
			}
		}

		private static int UpgradeCategoryCount
		{
			get
			{
				if (!NeedleMapPolicy.FullGameOptions)
				{
					if (!FactoryCatalog.SoldHere(HayTool.RobotVacuum))
					{
						return 14;
					}
					return 15;
				}
				return 59;
			}
		}

		private static int RowCapacity => Mathf.Max(Mathf.Max(59, FactoryCatalog.Items.Length), 26);

		internal bool TutorialMenuOpen
		{
			get
			{
				if (IsLocalOpen && Active == this)
				{
					return !perks;
				}
				return false;
			}
		}

		internal bool TutorialShopTabOpen
		{
			get
			{
				if (TutorialMenuOpen)
				{
					return shop;
				}
				return false;
			}
		}

		internal RectTransform TutorialUpgradesTab => upgradesTab;

		internal RectTransform TutorialShopTab => shopTab;

		internal RectTransform TutorialCash
		{
			get
			{
				if (!(cashBox != null))
				{
					if (!(cash != null))
					{
						return null;
					}
					return cash.rectTransform;
				}
				return cashBox;
			}
		}

		private static void ApplyTileBodyFont(TMP_Text label)
		{
			GameLocalizationCatalog catalog = GameLocalization.Catalog;
			TMP_FontAsset tMP_FontAsset = ((catalog != null) ? (catalog.Font(GameLocalization.CurrentCode) ?? catalog.ExtendedLatinFont) : null);
			if (!(label == null) && !(tMP_FontAsset == null) && !(label.font == tMP_FontAsset))
			{
				GameUiTypography.KeepOwnFont(label);
				label.font = tMP_FontAsset;
				label.fontSharedMaterial = tMP_FontAsset.material;
				label.fontStyle = FontStyles.Normal;
			}
		}

		private RectTransform BuildTierGrid(Transform content, int group)
		{
			RectTransform rectTransform = Rect(content, "Section " + group + " grid", Vector2.zero, new Vector2(1200f, 0f));
			GridLayoutGroup gridLayoutGroup = rectTransform.gameObject.AddComponent<GridLayoutGroup>();
			gridLayoutGroup.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
			gridLayoutGroup.constraintCount = 4;
			gridLayoutGroup.spacing = new Vector2(16f, 16f);
			gridLayoutGroup.padding = new RectOffset(0, 0, 4, 10);
			gridLayoutGroup.childAlignment = TextAnchor.UpperLeft;
			gridLayoutGroup.startAxis = GridLayoutGroup.Axis.Horizontal;
			gridLayoutGroup.cellSize = new Vector2(312f, 312f);
			rectTransform.gameObject.AddComponent<SquareGridCells>();
			return rectTransform;
		}

		private void BuildTile(Transform content, int i)
		{
			HayTool hayTool = FactoryCatalog.Items[i];
			int num = GroupOf(i);
			RectTransform rectTransform = Rect((num >= 0 && num < sections.Count && sections[num].Grid != null) ? sections[num].Grid : content, HayToolNames.DisplayName(hayTool), Vector2.zero, new Vector2(312f, 312f));
			rowRoots[i] = rectTransform;
			rowGroup[i] = num;
			columns[i] = null;
			Image image = Image(rectTransform, "Card", panelSprite, CardFill);
			Stretch(image.rectTransform, Vector2.zero, Vector2.zero);
			image.raycastTarget = true;
			cards[i] = image;
			int index = i;
			MenuRowHover.Attach(image.gameObject, i, pointer: true, OnRowHover);
			borders[i] = Image(image.transform, "Card border", outlineSprite, CardBorder);
			Stretch(borders[i].rectTransform, Vector2.zero, Vector2.zero);
			accents[i] = Image(image.transform, "State accent", panelSprite, AccentColor);
			accents[i].gameObject.SetActive(value: false);
			Image image2 = Image(image.transform, "Icon frame", panelSprite, new Color(1f, 1f, 1f, 0.06f));
			Place(image2.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(104f, 104f));
			icons[i] = Image(image2.transform, "Item icon", null, Color.white);
			Place(icons[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(90f, 90f));
			icons[i].preserveAspect = true;
			icons[i].sprite = ShopIcon(hayTool);
			Image image3 = Image(image2.transform, "Lock badge", panelSprite, new Color(0.06f, 0.07f, 0.08f, 0.96f));
			Place(image3.rectTransform, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-6f, 6f), new Vector2(34f, 34f));
			Stretch(Image(image3.transform, "Border", outlineSprite, new Color(1f, 1f, 1f, 0.7f)).rectTransform, Vector2.zero, Vector2.zero);
			UiLockGlyph uiLockGlyph = Rect(image3.transform, "Lock", Vector2.zero, new Vector2(16f, 19f)).gameObject.AddComponent<UiLockGlyph>();
			uiLockGlyph.raycastTarget = false;
			uiLockGlyph.color = LockTint;
			lockBadges[i] = image3.gameObject;
			image3.gameObject.SetActive(value: false);
			Image image4 = Image(image2.transform, "New badge", panelSprite, NewBadgeColor);
			Place(image4.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(-10f, 10f), new Vector2(66f, 28f));
			Label(image4.transform, "NEW", Vector2.zero, new Vector2(60f, 26f), 19f).color = new Color32(30, 26, 22, byte.MaxValue);
			newBadges[i] = image4.gameObject;
			image4.gameObject.SetActive(value: false);
			float num2 = 122f;
			titles[i] = Label(image.transform, "", Vector2.zero, Vector2.zero, 26f);
			titles[i].name = "Title";
			TopBand(titles[i].rectTransform, num2, 40f);
			titles[i].enableAutoSizing = true;
			TMP_Text obj = titles[i];
			float fontSizeMax = (titles[i].fontSize = 26f);
			obj.fontSizeMax = fontSizeMax;
			titles[i].fontSizeMin = 16f;
			titles[i].alignment = TextAlignmentOptions.Center;
			titles[i].color = Color.white;
			titles[i].textWrappingMode = TextWrappingModes.NoWrap;
			titles[i].overflowMode = TextOverflowModes.Overflow;
			float y = 72f;
			effects[i] = Label(image.transform, "", Vector2.zero, Vector2.zero, 19f);
			effects[i].name = "Effect";
			RectTransform rectTransform2 = effects[i].rectTransform;
			rectTransform2.anchorMin = new Vector2(0f, 0f);
			rectTransform2.anchorMax = new Vector2(1f, 1f);
			rectTransform2.pivot = new Vector2(0.5f, 1f);
			rectTransform2.offsetMin = new Vector2(14f, y);
			rectTransform2.offsetMax = new Vector2(-14f, 0f - (num2 + 42f));
			effects[i].enableAutoSizing = true;
			TMP_Text obj2 = effects[i];
			fontSizeMax = (effects[i].fontSize = 19f);
			obj2.fontSizeMax = fontSizeMax;
			effects[i].fontSizeMin = 11f;
			effects[i].alignment = TextAlignmentOptions.Top;
			effects[i].color = Muted;
			effects[i].richText = true;
			effects[i].textWrappingMode = TextWrappingModes.Normal;
			effects[i].overflowMode = TextOverflowModes.Overflow;
			notes[i] = Label(image.transform, "", Vector2.zero, Vector2.zero, 19f);
			notes[i].name = "Unlocks";
			notes[i].gameObject.SetActive(value: false);
			shopQuantities[i] = 1;
			float num5 = 122f;
			RectTransform rectTransform3 = Rect(image.transform, "Quantity stepper", Vector2.zero, Vector2.zero);
			Place(rectTransform3, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(14f, 14f), new Vector2(num5, 50f));
			stepperRoots[i] = rectTransform3.gameObject;
			Vector2 size = new Vector2(38f, 38f);
			minusButtons[i] = MakeButton(rectTransform3, "-", Vector2.zero, size, () =>
			{
				SetShopQuantity(index, ShopQuantity(index) - 1);
			}, out var label);
			StepperSymbol(label, plus: false);
			Place((RectTransform)minusButtons[i].transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, size);
			quantityLabels[i] = Label(rectTransform3, "", Vector2.zero, new Vector2(42f, 36f), 26f);
			Place(quantityLabels[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(42f, 36f));
			plusButtons[i] = MakeButton(rectTransform3, "+", Vector2.zero, size, () =>
			{
				SetShopQuantity(index, ShopQuantity(index) + 1);
			}, out var label2);
			StepperSymbol(label2, plus: true);
			Place((RectTransform)plusButtons[i].transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, size);
			MenuRowHover.Attach(minusButtons[i].gameObject, i, pointer: false, OnRowHover);
			MenuRowHover.Attach(plusButtons[i].gameObject, i, pointer: false, OnRowHover);
			MenuFocusRing.Attach(minusButtons[i], outlineSprite);
			MenuFocusRing.Attach(plusButtons[i], outlineSprite);
			buttons[i] = MakeButton(image.transform, "", Vector2.zero, Vector2.zero, () =>
			{
				Buy(index);
			}, out prices[i]);
			RectTransform rectTransform4 = (RectTransform)buttons[i].transform;
			rectTransform4.anchorMin = new Vector2(0f, 0f);
			rectTransform4.anchorMax = new Vector2(1f, 0f);
			rectTransform4.pivot = new Vector2(0.5f, 0f);
			rectTransform4.offsetMin = new Vector2(14f + num5 + 8f, 14f);
			rectTransform4.offsetMax = new Vector2(-14f, 64f);
			buyBase[i] = rectTransform4.anchoredPosition;
			prices[i].fontSizeMax = 24f;
			prices[i].fontSizeMin = 15f;
			prices[i].fontSize = 24f;
			MenuRowHover.Attach(buttons[i].gameObject, i, pointer: false, OnRowHover);
			MenuFocusRing.Attach(buttons[i], outlineSprite);
			buyHints[i] = Label(image.transform, "", Vector2.zero, Vector2.zero, 19f);
			buyHints[i].gameObject.SetActive(value: false);
		}

		private static void TopBand(RectTransform rect, float top, float height)
		{
			rect.anchorMin = new Vector2(0f, 1f);
			rect.anchorMax = new Vector2(1f, 1f);
			rect.pivot = new Vector2(0.5f, 1f);
			rect.offsetMin = new Vector2(14f, 0f - (top + height));
			rect.offsetMax = new Vector2(-14f, 0f - top);
			rect.localScale = Vector3.one;
		}

		private void WireGridNavigation(Selectable aboveCards)
		{
			Canvas.ForceUpdateCanvases();
			for (int i = 0; i < navigationOrder.Count; i++)
			{
				int num = Array.IndexOf(buttons, navigationOrder[i]);
				if (num >= 0)
				{
					Selectable up = GridNeighbour(num, Vector2.up) ?? aboveCards;
					Selectable down = GridNeighbour(num, Vector2.down);
					Selectable selectable = GridNeighbour(num, Vector2.left);
					Selectable right = GridNeighbour(num, Vector2.right);
					Button button = minusButtons[num];
					Button button2 = plusButtons[num];
					bool flag = button != null && button2 != null && stepperRoots[num] != null && stepperRoots[num].activeInHierarchy;
					navigationOrder[i].navigation = Explicit(up, down, flag ? button2 : selectable, right);
					if (flag)
					{
						button2.navigation = Explicit(up, down, button, navigationOrder[i]);
						button.navigation = Explicit(up, down, selectable, button2);
					}
				}
			}
		}

		private Selectable GridNeighbour(int from, Vector2 direction)
		{
			Vector3 position = rowRoots[from].position;
			float num = ((direction.x != 0f) ? (rowRoots[from].rect.height * rowRoots[from].lossyScale.y * 0.5f) : float.MaxValue);
			Button result = null;
			float num2 = float.MaxValue;
			foreach (Button item in navigationOrder)
			{
				int num3 = Array.IndexOf(buttons, item);
				if (num3 < 0 || num3 == from)
				{
					continue;
				}
				Vector2 lhs = rowRoots[num3].position - position;
				float num4 = Vector2.Dot(lhs, direction);
				if (num4 <= 1f)
				{
					continue;
				}
				float num5 = Mathf.Abs(lhs.x * direction.y - lhs.y * direction.x);
				if (!(num5 > num))
				{
					float num6 = num4 + num5 * 2.5f;
					if (num6 < num2)
					{
						num2 = num6;
						result = item;
					}
				}
			}
			return result;
		}

		private void KeepFocusedTileVisible()
		{
			if ((!ShopGrid && !perks) || listScroll == null || listScroll.viewport == null)
			{
				return;
			}
			GameObject gameObject = EventSystem.current?.currentSelectedGameObject;
			if (gameObject == null || gameObject == lastRevealed || PointerDriven())
			{
				lastRevealed = gameObject;
				return;
			}
			lastRevealed = gameObject;
			int num = -1;
			for (int i = 0; i < CategoryCount; i++)
			{
				if (num >= 0)
				{
					break;
				}
				if (rowRoots[i] != null && gameObject.transform.IsChildOf(rowRoots[i]))
				{
					num = i;
				}
			}
			if (num >= 0)
			{
				RectTransform viewport = listScroll.viewport;
				RectTransform content = listScroll.content;
				Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, rowRoots[num]);
				Rect rect = viewport.rect;
				float num2 = ((bounds.max.y > rect.yMax) ? (bounds.max.y - rect.yMax + 12f) : ((bounds.min.y < rect.yMin) ? (bounds.min.y - rect.yMin - 12f) : 0f));
				if (!(Mathf.Abs(num2) < 0.5f))
				{
					listScroll.StopMovement();
					content.anchoredPosition -= new Vector2(0f, num2);
				}
			}
		}

		private void TickPhoneMovement()
		{
			int num;
			if (remote && !perks && owner != null && owner.IsOwner)
			{
				LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
				if ((object)instance == null || !instance.LastInputWasGamepad)
				{
					num = ((!PhysicsPlayerController.TextEntryFocused()) ? 1 : 0);
					goto IL_004c;
				}
			}
			num = 0;
			goto IL_004c;
			IL_004c:
			bool flag = (byte)num != 0;
			if (owner != null)
			{
				owner.SetPhoneMenuMovementLocal(flag);
			}
			MutePhoneNavigation(flag);
		}

		private void EndPhoneMovement()
		{
			if (owner != null)
			{
				owner.SetPhoneMenuMovementLocal(allowed: false);
			}
			MutePhoneNavigation(mute: false);
		}

		private void MutePhoneNavigation(bool mute)
		{
			MutePhoneNavigation(mute ? EventSystem.current : null);
		}

		internal void MutePhoneNavigation(EventSystem events)
		{
			if (!(phoneMutedNavigation == events))
			{
				if (phoneMutedNavigation != null)
				{
					phoneMutedNavigation.sendNavigationEvents = true;
				}
				phoneMutedNavigation = events;
				if (phoneMutedNavigation != null)
				{
					phoneMutedNavigation.sendNavigationEvents = false;
				}
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetPrewarmStatics()
		{
			lastPrewarmFrame = -10;
		}

		internal static bool PrewarmAllowed(GraphicsDeviceType device, bool dedicatedServer)
		{
			if (device != GraphicsDeviceType.Null)
			{
				return !dedicatedServer;
			}
			return false;
		}

		internal static void PrewarmWhenCovered(CrewUpgradeTerminal station)
		{
			if (!(station == null) && Application.isPlaying && PrewarmAllowed(SystemInfo.graphicsDeviceType, RoyaleSession.IsDedicatedServer))
			{
				CrewUpgradeMenu crewUpgradeMenu = station.GetComponent<CrewUpgradeMenu>() ?? station.gameObject.AddComponent<CrewUpgradeMenu>();
				if (!crewUpgradeMenu.prewarmQueued && !(crewUpgradeMenu.canvas != null) && crewUpgradeMenu.isActiveAndEnabled)
				{
					crewUpgradeMenu.prewarmQueued = true;
					crewUpgradeMenu.StartCoroutine(crewUpgradeMenu.PrewarmBehindCover(station));
				}
			}
		}

		private IEnumerator PrewarmBehindCover(CrewUpgradeTerminal station)
		{
			ProductionCanvasView style = null;
			HaystackDirector director;
			while (true)
			{
				if (canvas != null || Active == this || station == null)
				{
					yield break;
				}
				if (style == null)
				{
					style = UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>();
				}
				if (style == null || style.LoadingCoverAlpha < 0.999f)
				{
					yield break;
				}
				director = station.Director;
				if (director != null && director.ComputerPageReady && Time.frameCount > lastPrewarmFrame + 1)
				{
					break;
				}
				yield return null;
			}
			perks = false;
			perkBoard = null;
			handsOnly = director.IsImpossible;
			tabView = TabViewChosen;
			shop = TreeOnly || !handsOnly;
			terminal = station;
			remote = false;
			if (!PrewarmShow(style))
			{
				yield break;
			}
			yield return KeepPrewarmShown(style);
			NeedleCollectionBoard[] array = UnityEngine.Object.FindObjectsByType<NeedleCollectionBoard>(FindObjectsSortMode.None);
			foreach (NeedleCollectionBoard needleCollectionBoard in array)
			{
				if (needleCollectionBoard.Director == director && director.IsFreePlay)
				{
					PrewarmPerksWhenCovered(needleCollectionBoard);
				}
			}
		}

		private static void PrewarmPerksWhenCovered(NeedleCollectionBoard board)
		{
			CrewUpgradeMenu crewUpgradeMenu = board.GetComponent<CrewUpgradeMenu>() ?? board.gameObject.AddComponent<CrewUpgradeMenu>();
			if (!crewUpgradeMenu.prewarmQueued && !(crewUpgradeMenu.canvas != null) && crewUpgradeMenu.isActiveAndEnabled)
			{
				crewUpgradeMenu.prewarmQueued = true;
				crewUpgradeMenu.StartCoroutine(crewUpgradeMenu.PrewarmPerksBehindCover(board));
			}
		}

		private IEnumerator PrewarmPerksBehindCover(NeedleCollectionBoard board)
		{
			ProductionCanvasView style = UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>();
			while (Time.frameCount <= lastPrewarmFrame + 1)
			{
				yield return null;
			}
			if (!(canvas != null) && !(Active == this) && !(board == null) && !(board.Director == null) && board.Director.IsFreePlay && !(style == null) && !(style.LoadingCoverAlpha < 0.999f))
			{
				perks = true;
				shop = false;
				handsOnly = false;
				perkBoard = board;
				if (PrewarmShow(style))
				{
					yield return KeepPrewarmShown(style);
				}
			}
		}

		private bool PrewarmShow(ProductionCanvasView style)
		{
			Stopwatch stopwatch = Stopwatch.StartNew();
			lastPrewarmFrame = Time.frameCount;
			if (!Build())
			{
				return false;
			}
			PageKey(Director, prewarmPage);
			Canvas component = canvas.GetComponent<Canvas>();
			prewarmSortingOrder = component.sortingOrder;
			component.sortingOrder = -32768;
			canvas.GetComponent<GraphicRaycaster>().enabled = false;
			prewarmLock = canvas.AddComponent<CanvasGroup>();
			prewarmLock.interactable = false;
			prewarmLock.blocksRaycasts = false;
			prewarming = true;
			orderingDirty = true;
			Refresh();
			canvas.SetActive(value: true);
			Canvas.ForceUpdateCanvases();
			CanvasDesignFrame[] componentsInChildren = canvas.GetComponentsInChildren<CanvasDesignFrame>();
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].RefreshLayout();
			}
			SkinBordersNow();
			if (!perks)
			{
				AudioClip[] array = AuthoredClipSfx.Bank("Audio/Feedback", "OnlineShopOpen");
				foreach (AudioClip audioClip in array)
				{
					if (audioClip != null && audioClip.loadState == AudioDataLoadState.Unloaded)
					{
						audioClip.LoadAudioData();
					}
				}
			}
			UnityEngine.Debug.Log("[CrewUpgradeMenu] " + (perks ? "The needle perk board" : "The computer") + " was prepared behind the loading cover " + $"in {stopwatch.Elapsed.TotalMilliseconds:0} ms ({canvas.transform.hierarchyCount} objects).");
			return true;
		}

		private IEnumerator KeepPrewarmShown(ProductionCanvasView style)
		{
			for (int frame = 0; frame < 10; frame++)
			{
				yield return null;
				if (!prewarming)
				{
					yield break;
				}
				if (canvas == null || style == null || style.LoadingCoverAlpha < 0.999f)
				{
					break;
				}
				settingsStyle.SkinMenuBorders(canvas.transform);
				SkinCashBox();
			}
			EndPrewarm();
		}

		private void EndPrewarm()
		{
			if (!prewarming)
			{
				return;
			}
			prewarming = false;
			prewarmed = true;
			if (!(canvas == null))
			{
				canvas.SetActive(value: false);
				canvas.GetComponent<Canvas>().sortingOrder = prewarmSortingOrder;
				canvas.GetComponent<GraphicRaycaster>().enabled = true;
				if (prewarmLock != null)
				{
					CanvasGroup canvasGroup = prewarmLock;
					bool interactable = (prewarmLock.blocksRaycasts = true);
					canvasGroup.interactable = interactable;
					UnityEngine.Object.Destroy(prewarmLock);
				}
				prewarmLock = null;
				hoveredRow = (treeHovered = (pendingRow = -1));
				shownState = (shownCash = long.MinValue);
			}
		}

		private bool TakePrewarmedPage()
		{
			EndPrewarm();
			if (!prewarmed)
			{
				return false;
			}
			prewarmed = false;
			if (canvas == null)
			{
				return false;
			}
			PageKey(Director, openPage);
			if (PageKeysMatch(prewarmPage, openPage))
			{
				return true;
			}
			UnityEngine.Object.Destroy(canvas);
			canvas = null;
			return false;
		}

		private void PlacePreparedTree()
		{
			if (TreeView && treeView != null && treeGraph != null && listScroll != null)
			{
				PlaceTreeOpening(Director, (listScroll.viewport != null) ? listScroll.viewport : ((RectTransform)listScroll.transform));
			}
		}

		private void PageKey(HaystackDirector director, List<bool> key)
		{
			key.Clear();
			key.Add(perks);
			key.Add(shop);
			key.Add(handsOnly);
			key.Add(tabView);
			key.Add(HideMaxedChosen);
			key.Add(RoyaleSession.IsActive);
			key.Add(ShowsCrewEconomy);
			key.Add(CompetitiveRace.Active != null);
			if (!(director == null) && TreeView)
			{
				HayTool[] items = FactoryCatalog.Items;
				foreach (HayTool tool in items)
				{
					key.Add(director.FactoryItemAvailable(tool));
					key.Add(director.AllowsTool(tool));
				}
				for (int j = 0; j < UpgradeCategoryCount; j++)
				{
					key.Add(HidesUpgrade(director, j));
				}
			}
		}

		internal static bool PageKeysMatch(List<bool> prepared, List<bool> wanted)
		{
			if (prepared.Count != wanted.Count)
			{
				return false;
			}
			for (int i = 0; i < prepared.Count; i++)
			{
				if (prepared[i] != wanted[i])
				{
					return false;
				}
			}
			return true;
		}

		private static bool IsToolLine(int category)
		{
			HayTool hayTool = StatUpgradeCatalog.Owner(category);
			return hayTool == HayTool.Shovel || hayTool == HayTool.Pitchfork || hayTool == HayTool.Vacuum || hayTool == HayTool.Bucket || hayTool == HayTool.Wheelbarrow || hayTool == HayTool.Magnet || hayTool == HayTool.MetalDetector;
		}

		private void StepperSymbol(TMP_Text label, bool plus)
		{
			label.text = string.Empty;
			Transform button = label.transform.parent;
			Bar("Minus bar", new Vector2(20f, 5f));
			if (plus)
			{
				Bar("Plus bar", new Vector2(5f, 20f));
			}
			void Bar(string name, Vector2 size)
			{
				Image image = Image(button, name, panelSprite, Color.white);
				image.type = UnityEngine.UI.Image.Type.Sliced;
				image.pixelsPerUnitMultiplier = 6f;
				Place(image.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
			}
		}

		private static void StepperEnabled(Button button, bool enabled)
		{
			button.interactable = enabled;
			Image[] componentsInChildren = button.GetComponentsInChildren<Image>(includeInactive: true);
			foreach (Image image in componentsInChildren)
			{
				if (image.name.EndsWith(" bar"))
				{
					image.color = new Color(1f, 1f, 1f, enabled ? 1f : 0.3f);
				}
			}
		}

		private int ShopQuantity(int row)
		{
			return Mathf.Clamp(shopQuantities[row], 1, 50);
		}

		private void SetShopQuantity(int row, int value)
		{
			shopQuantities[row] = Mathf.Clamp(value, 1, 50);
			shownState = long.MinValue;
		}

		private bool Build()
		{
			settingsStyle = UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>();
			if (settingsStyle == null || settingsStyle.SettingsScreenTemplate == null || settingsStyle.SettingsButtonTemplate("settings_apply") == null || settingsStyle.SettingsButtonTemplate("settings_graphics") == null || !settingsStyle.TryGetTutorialStyle(out panelSprite, out outlineSprite, out var _, out var _, out var _, out var _))
			{
				return false;
			}
			canvas = new GameObject("Crew upgrades", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
			canvas.SetActive(value: false);
			Canvas component = canvas.GetComponent<Canvas>();
			component.renderMode = RenderMode.ScreenSpaceOverlay;
			component.sortingOrder = 1800;
			CanvasScaler component2 = canvas.GetComponent<CanvasScaler>();
			component2.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			CanvasScaler component3 = settingsStyle.Canvas.GetComponent<CanvasScaler>();
			component2.referenceResolution = component3.referenceResolution;
			component2.matchWidthOrHeight = component3.matchWidthOrHeight;
			component2.screenMatchMode = component3.screenMatchMode;
			GameObject gameObject = UnityEngine.Object.Instantiate(settingsStyle.SettingsScreenTemplate.gameObject, canvas.transform, worldPositionStays: false);
			gameObject.name = "Crew upgrade settings";
			ProductionCanvasView.ClearClonedControlEvents(gameObject);
			CanvasGroup component4 = gameObject.GetComponent<CanvasGroup>();
			component4.alpha = 1f;
			component4.interactable = true;
			component4.blocksRaycasts = true;
			ScrollRect componentInChildren = gameObject.GetComponentInChildren<ScrollRect>(includeInactive: true);
			RectTransform content = componentInChildren.content;
			listScroll = componentInChildren;
			Transform transform = gameObject.transform.Find("Design Frame");
			float num = (perks ? 403f : 335f);
			SetVerticalSpan((RectTransform)componentInChildren.transform, num, -430f);
			if (transform.Find("Settings Scrollbar") is RectTransform rect)
			{
				SetVerticalSpan(rect, num - 10f, -420f);
			}
			foreach (Transform item in content)
			{
				item.gameObject.SetActive(value: false);
				UnityEngine.Object.Destroy(item.gameObject);
			}
			if (content.TryGetComponent<VerticalLayoutGroup>(out var component5))
			{
				component5.spacing = 8f;
				component5.padding = new RectOffset(18, 18, 16, 20);
			}
			Button[] componentsInChildren = gameObject.GetComponentsInChildren<Button>(includeInactive: true);
			foreach (Button button in componentsInChildren)
			{
				bool flag = button.name == "settings_back";
				if (flag)
				{
					button.interactable = true;
					button.onClick.AddListener(Close);
					MenuFocusRing.Attach(button, outlineSprite);
				}
				button.gameObject.SetActive(flag);
			}
			TMP_Text[] componentsInChildren2 = gameObject.GetComponentsInChildren<TMP_Text>(includeInactive: true);
			foreach (TMP_Text tMP_Text in componentsInChildren2)
			{
				if (tMP_Text.name == "settings_status")
				{
					tMP_Text.gameObject.SetActive(value: false);
				}
			}
			TMP_Text component6 = transform.Find("Settings Title").GetComponent<TMP_Text>();
			UiTitleCase.Apply(component6, perks ? "Needle perks" : "Online shop");
			RectTransform rectTransform = component6.rectTransform;
			rectTransform.anchoredPosition = new Vector2(-707f, 447f);
			rectTransform.sizeDelta = new Vector2(350f, 66f);
			component6.alignment = TextAlignmentOptions.MidlineLeft;
			component6.enableAutoSizing = true;
			component6.fontSizeMax = component6.fontSize;
			component6.fontSizeMin = component6.fontSize * 0.6f;
			upgradesTab = (shopTab = null);
			if (!perks && !TreeOnly)
			{
				shopTab = AddTab(transform, showShop: true, "Shop", -356f);
				upgradesTab = AddTab(transform, showShop: false, "Upgrades", -2f);
			}
			if (upgradesTab != null && shopTab != null)
			{
				ControllerTabHints.Attach(transform, shopTab, upgradesTab);
			}
			viewToggle = (OffersViewToggle ? AddViewToggle(transform) : null);
			hideMaxedToggle = (OffersHideMaxed ? AddHideMaxedToggle(transform) : null);
			BuildCashBox(transform);
			filterGroup = -1;
			searchQuery = string.Empty;
			searchField = null;
			emptyRow = null;
			filterButtons.Clear();
			filterGroups.Clear();
			filterGlyphs.Clear();
			if (!perks && !TreeView)
			{
				BuildToolbar(transform);
			}
			sections.Clear();
			hoveredRow = -1;
			shownState = long.MinValue;
			pendingRow = -1;
			shownCash = long.MinValue;
			for (int j = 0; j < RowCapacity; j++)
			{
				rowRoots[j] = null;
				buttons[j] = null;
				titles[j] = (effects[j] = (prices[j] = (notes[j] = (buyHints[j] = null))));
				columns[j] = null;
				levels[j] = null;
				pressedAt[j] = (confirmedAt[j] = -10f);
				flashing[j] = false;
			}
			ClearTree();
			if (TreeView)
			{
				BuildTree(gameObject, transform, componentInChildren);
				return true;
			}
			RectTransform rectTransform2 = Row(content, "Menu scope", 52f);
			shopTutorialNote = Label(rectTransform2, perks ? "Deposit needles to unlock permanent crew perks. Every needle grants one perk point." : (shop ? "Buy equipment, then place it where you need it." : ((CompetitiveRace.Active != null) ? "Upgrades apply to you and your equipment." : "All upgrades apply to the whole crew.")), Vector2.zero, Vector2.zero, 25f);
			Stretch(shopTutorialNote.rectTransform, new Vector2(12f, 0f), new Vector2(-12f, 0f));
			shopTutorialNote.alignment = TextAlignmentOptions.MidlineLeft;
			shopTutorialNote.color = Muted;
			rectTransform2.gameObject.SetActive(perks || ShowsCrewEconomy);
			if (perks)
			{
				perkProgress = Label(Row(content, "Perk progress", 44f), "", Vector2.zero, Vector2.zero, 23f);
				Stretch(perkProgress.rectTransform, new Vector2(12f, 0f), new Vector2(-12f, 0f));
				perkProgress.alignment = TextAlignmentOptions.MidlineLeft;
				perkProgress.color = AccentColor;
			}
			firstRowSibling = content.childCount;
			int num2 = GroupCount();
			for (int k = 0; k < num2; k++)
			{
				sections.Add(BuildSection(content, k));
			}
			for (int l = 0; l < CategoryCount; l++)
			{
				if (!handsOnly || shop || perks || ((l <= 1 || l >= 9) && l < 12))
				{
					deniedAt[l] = -10f;
					if (ShopGrid)
					{
						BuildTile(content, l);
					}
					else
					{
						BuildRow(content, l);
					}
				}
			}
			if (!perks)
			{
				emptyRow = Row(content, "No matches", 90f);
				TMP_Text tMP_Text2 = Label(emptyRow, "No matches", Vector2.zero, Vector2.zero, 25f);
				Stretch(tMP_Text2.rectTransform, new Vector2(12f, 0f), new Vector2(-12f, 0f));
				tMP_Text2.color = Muted;
				emptyRow.gameObject.SetActive(value: false);
			}
			gameObject.SetActive(value: true);
			Canvas.ForceUpdateCanvases();
			componentInChildren.verticalNormalizedPosition = 1f;
			return true;
		}

		private int GroupCount()
		{
			if (perks)
			{
				return 6;
			}
			if (!shop)
			{
				return 3;
			}
			if (!ProgressionView)
			{
				return 0;
			}
			int num = 0;
			HayTool[] items = FactoryCatalog.Items;
			foreach (HayTool tool in items)
			{
				num = Mathf.Max(num, FactoryProgression.Tier(tool) + 1);
			}
			return num;
		}

		private int GroupOf(int i)
		{
			if (perks)
			{
				return NeedlePerkPolicy.Category(i);
			}
			if (shop)
			{
				if (!ProgressionView)
				{
					return -1;
				}
				return FactoryProgression.Tier(FactoryCatalog.Items[i]);
			}
			if (Array.IndexOf(CrewUpgrades, i) < 0)
			{
				if (!IsToolLine(i))
				{
					return 2;
				}
				return 1;
			}
			return 0;
		}

		private RectTransform AddTab(Transform parent, bool showShop, string title, float x)
		{
			Button button = UnityEngine.Object.Instantiate(settingsStyle.SettingsButtonTemplate("settings_graphics"), parent, worldPositionStays: false);
			button.name = (showShop ? "Shop tab" : "Upgrades tab");
			ProductionCanvasView.ClearClonedControlEvents(button.gameObject);
			RectTransform rectTransform = (RectTransform)button.transform;
			Vector2 vector = (rectTransform.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (rectTransform.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			rectTransform.anchoredPosition = new Vector2(x, 447f);
			rectTransform.sizeDelta = new Vector2(340f, 66f);
			TMP_Text componentInChildren = button.GetComponentInChildren<TMP_Text>(includeInactive: true);
			componentInChildren.text = GameLocalization.Text(title);
			componentInChildren.rectTransform.anchorMin = Vector2.zero;
			componentInChildren.rectTransform.anchorMax = Vector2.one;
			componentInChildren.rectTransform.offsetMin = new Vector2(16f, 4f);
			componentInChildren.rectTransform.offsetMax = new Vector2(-16f, -4f);
			componentInChildren.enableAutoSizing = true;
			componentInChildren.fontSizeMin = 22f;
			componentInChildren.fontSizeMax = 36f;
			componentInChildren.fontSize = 36f;
			componentInChildren.alignment = TextAlignmentOptions.Center;
			GameLocalization.KeepOriginal(componentInChildren);
			bool selected = shop == showShop;
			ProductionCanvasView.SetSelectedFill(button, componentInChildren, selected);
			button.interactable = !showShop || !handsOnly;
			button.onClick.AddListener(() =>
			{
				SwitchTab(showShop);
			});
			button.gameObject.SetActive(value: true);
			ProductionUiSfxRelay.Attach(button.gameObject, isSlider: false);
			MenuFocusRing.Attach(button, outlineSprite);
			return rectTransform;
		}

		private RectTransform AddViewToggle(Transform parent)
		{
			Button button = UnityEngine.Object.Instantiate(settingsStyle.SettingsButtonTemplate("settings_graphics"), parent, worldPositionStays: false);
			button.name = "Shop view toggle";
			ProductionCanvasView.ClearClonedControlEvents(button.gameObject);
			RectTransform rectTransform = (RectTransform)button.transform;
			Vector2 vector = (rectTransform.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (rectTransform.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			rectTransform.anchoredPosition = new Vector2(316f, 447f);
			rectTransform.sizeDelta = new Vector2(236f, 66f);
			TMP_Text componentInChildren = button.GetComponentInChildren<TMP_Text>(includeInactive: true);
			componentInChildren.text = GameLocalization.Text(tabView ? "Tree view" : "List view");
			componentInChildren.rectTransform.anchorMin = Vector2.zero;
			componentInChildren.rectTransform.anchorMax = Vector2.one;
			componentInChildren.rectTransform.offsetMin = new Vector2(16f, 4f);
			componentInChildren.rectTransform.offsetMax = new Vector2(-16f, -4f);
			componentInChildren.enableAutoSizing = true;
			componentInChildren.fontSizeMin = 22f;
			componentInChildren.fontSizeMax = 36f;
			componentInChildren.fontSize = 36f;
			componentInChildren.alignment = TextAlignmentOptions.Center;
			GameLocalization.KeepOriginal(componentInChildren);
			ProductionCanvasView.SetSelectedFill(button, componentInChildren, selected: false);
			button.onClick.AddListener(SwitchView);
			button.gameObject.SetActive(value: true);
			ProductionUiSfxRelay.Attach(button.gameObject, isSlider: false);
			MenuFocusRing.Attach(button, outlineSprite);
			return rectTransform;
		}

		private RectTransform AddHideMaxedToggle(Transform parent)
		{
			Button button = UnityEngine.Object.Instantiate(settingsStyle.SettingsButtonTemplate("settings_graphics"), parent, worldPositionStays: false);
			button.name = "Hide maxed toggle";
			ProductionCanvasView.ClearClonedControlEvents(button.gameObject);
			RectTransform rectTransform = (RectTransform)button.transform;
			Vector2 vector = (rectTransform.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (rectTransform.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			rectTransform.anchoredPosition = new Vector2(-356f, 447f);
			rectTransform.sizeDelta = new Vector2(340f, 66f);
			TMP_Text componentInChildren = button.GetComponentInChildren<TMP_Text>(includeInactive: true);
			componentInChildren.text = GameLocalization.Text(HideMaxedChosen ? "Show maxed upgrades" : "Hide maxed upgrades");
			componentInChildren.rectTransform.anchorMin = Vector2.zero;
			componentInChildren.rectTransform.anchorMax = Vector2.one;
			componentInChildren.rectTransform.offsetMin = new Vector2(16f, 4f);
			componentInChildren.rectTransform.offsetMax = new Vector2(-16f, -4f);
			componentInChildren.enableAutoSizing = true;
			componentInChildren.fontSizeMin = 22f;
			componentInChildren.fontSizeMax = 36f;
			componentInChildren.fontSize = 36f;
			componentInChildren.alignment = TextAlignmentOptions.Center;
			GameLocalization.KeepOriginal(componentInChildren);
			ProductionCanvasView.SetSelectedFill(button, componentInChildren, selected: false);
			button.onClick.AddListener(SwitchHideMaxed);
			button.gameObject.SetActive(value: true);
			ProductionUiSfxRelay.Attach(button.gameObject, isSlider: false);
			MenuFocusRing.Attach(button, outlineSprite);
			return rectTransform;
		}

		private void BuildToolbar(Transform parent)
		{
			Sprite[] sheet = Resources.LoadAll<Sprite>("UI/MinimalIcons/FilterIcons");
			List<(int, string, string)> list = new List<(int, string, string)> { (-1, "FilterAll", null) };
			if (!shop && !handsOnly)
			{
				list.Add((0, "FilterCrew", null));
				list.Add((1, "FilterTools", null));
				list.Add((2, "FilterMachines", null));
			}
			else if (shop)
			{
				for (int i = 0; i < GroupCount(); i++)
				{
					list.Add((i, null, (i + 1).ToString()));
				}
			}
			if (list.Count == 1)
			{
				list.Clear();
			}
			float num = 830f;
			for (int j = 0; j < list.Count; j++)
			{
				float x = num - (float)(list.Count - 1 - j) * 70f - 30f;
				Button button = UnityEngine.Object.Instantiate(settingsStyle.SettingsButtonTemplate("settings_graphics"), parent, worldPositionStays: false);
				int group = list[j].Item1;
				button.name = ((group < 0) ? "Filter all" : ("Filter " + group));
				ProductionCanvasView.ClearClonedControlEvents(button.gameObject);
				RectTransform obj = (RectTransform)button.transform;
				Vector2 vector = (obj.pivot = new Vector2(0.5f, 0.5f));
				Vector2 anchorMin = (obj.anchorMax = vector);
				obj.anchorMin = anchorMin;
				obj.anchoredPosition = new Vector2(x, 372f);
				obj.sizeDelta = new Vector2(60f, 52f);
				TMP_Text componentInChildren = button.GetComponentInChildren<TMP_Text>(includeInactive: true);
				componentInChildren.rectTransform.anchorMin = Vector2.zero;
				componentInChildren.rectTransform.anchorMax = Vector2.one;
				RectTransform rectTransform = componentInChildren.rectTransform;
				anchorMin = (componentInChildren.rectTransform.offsetMax = Vector2.zero);
				rectTransform.offsetMin = anchorMin;
				componentInChildren.enableAutoSizing = false;
				componentInChildren.fontSize = 30f;
				componentInChildren.alignment = TextAlignmentOptions.Center;
				GameLocalization.KeepOriginal(componentInChildren);
				Graphic item = componentInChildren;
				if (list[j].Item2 != null)
				{
					componentInChildren.text = string.Empty;
					Image image = Image(button.transform, "Filter icon", Icon(list[j].Item2), Color.white);
					image.type = UnityEngine.UI.Image.Type.Simple;
					image.preserveAspect = true;
					Place(image.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(32f, 32f));
					item = image;
				}
				else
				{
					componentInChildren.text = list[j].Item3;
				}
				button.onClick.AddListener(() =>
				{
					SetFilter(group);
				});
				button.interactable = true;
				button.gameObject.SetActive(value: true);
				ProductionUiSfxRelay.Attach(button.gameObject, isSlider: false);
				MenuFocusRing.Attach(button, outlineSprite);
				filterButtons.Add(button);
				filterGroups.Add(group);
				filterGlyphs.Add(item);
			}
			ShowFilterSelection();
			TMP_InputField tMP_InputField = settingsStyle.SettingsRowTemplate("gfx_render_scale")?.input;
			if (!(tMP_InputField == null))
			{
				searchField = UnityEngine.Object.Instantiate(tMP_InputField, parent, worldPositionStays: false);
				searchField.name = "Search";
				ProductionCanvasView.ClearClonedControlEvents(searchField.gameObject);
				RectTransform obj2 = (RectTransform)searchField.transform;
				Vector2 vector = (obj2.pivot = new Vector2(0.5f, 0.5f));
				Vector2 anchorMin = (obj2.anchorMax = vector);
				obj2.anchorMin = anchorMin;
				float num2 = ((list.Count > 0) ? (num - (float)list.Count * 70f) : num);
				float x2 = Mathf.Min(152f, num2 - 230f);
				obj2.anchoredPosition = new Vector2(x2, 372f);
				obj2.sizeDelta = new Vector2(460f, 52f);
				obj2.localScale = Vector3.one;
				searchField.contentType = TMP_InputField.ContentType.Standard;
				searchField.lineType = TMP_InputField.LineType.SingleLine;
				searchField.characterLimit = 40;
				searchField.SetTextWithoutNotify(string.Empty);
				if (searchField.textViewport != null)
				{
					RectTransform textViewport = searchField.textViewport;
					textViewport.anchorMin = Vector2.zero;
					textViewport.anchorMax = Vector2.one;
					textViewport.offsetMin = new Vector2(58f, 4f);
					textViewport.offsetMax = new Vector2(-16f, -4f);
				}
				if (searchField.textComponent != null)
				{
					RectTransform rectTransform2 = searchField.textComponent.rectTransform;
					rectTransform2.anchorMin = Vector2.zero;
					rectTransform2.anchorMax = Vector2.one;
					anchorMin = (rectTransform2.offsetMax = Vector2.zero);
					rectTransform2.offsetMin = anchorMin;
					searchField.textComponent.alignment = TextAlignmentOptions.MidlineLeft;
					searchField.textComponent.enableAutoSizing = false;
					searchField.textComponent.fontSize = 26f;
				}
				Image image2 = Image(searchField.transform, "Search icon", Icon("Search"), new Color(1f, 1f, 1f, 0.8f));
				image2.type = UnityEngine.UI.Image.Type.Simple;
				image2.preserveAspect = true;
				Place(image2.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(32f, 0f), new Vector2(28f, 28f));
				if (searchField.placeholder != null)
				{
					searchField.placeholder.gameObject.SetActive(value: false);
				}
				TMP_Text tMP_Text = Label((searchField.textViewport != null) ? searchField.textViewport : searchField.transform, "Search", Vector2.zero, Vector2.zero, 26f);
				tMP_Text.name = "Search placeholder";
				Stretch(tMP_Text.rectTransform, Vector2.zero, Vector2.zero);
				tMP_Text.alignment = TextAlignmentOptions.MidlineLeft;
				tMP_Text.enableAutoSizing = false;
				tMP_Text.fontSize = 26f;
				tMP_Text.color = new Color(1f, 1f, 1f, 0.45f);
				searchField.placeholder = tMP_Text;
				searchField.onValueChanged.AddListener(SetSearch);
				searchField.interactable = true;
				searchField.gameObject.SetActive(value: true);
				ProductionUiSfxRelay.Attach(searchField.gameObject, isSlider: false);
				MenuFocusRing.Attach(searchField, outlineSprite);
			}
			Sprite Icon(string name)
			{
				Sprite[] array = sheet;
				foreach (Sprite sprite in array)
				{
					if (sprite.name == name)
					{
						return sprite;
					}
				}
				return null;
			}
		}

		private void SetFilter(int group)
		{
			if (filterGroup != group)
			{
				filterGroup = group;
				ShowFilterSelection();
				ReapplyFilters();
			}
		}

		private void SetSearch(string value)
		{
			value = (value ?? string.Empty).Trim();
			if (!(value == searchQuery))
			{
				searchQuery = value;
				ReapplyFilters();
			}
		}

		private void ReapplyFilters()
		{
			shownState = long.MinValue;
			orderingDirty = true;
			scrollToTop = true;
			Refresh();
		}

		private void ShowFilterSelection()
		{
			for (int i = 0; i < filterButtons.Count; i++)
			{
				bool flag = filterGroups[i] == filterGroup;
				TMP_Text componentInChildren = filterButtons[i].GetComponentInChildren<TMP_Text>(includeInactive: true);
				ProductionCanvasView.SetSelectedFill(filterButtons[i], componentInChildren, flag);
				if (filterGlyphs[i] != componentInChildren)
				{
					filterGlyphs[i].color = (flag ? FilterInk : Color.white);
				}
			}
		}

		private bool MatchesFilter(int i)
		{
			if (perks)
			{
				return true;
			}
			if (filterGroup >= 0 && rowGroup[i] != filterGroup)
			{
				return false;
			}
			if (searchQuery.Length == 0)
			{
				return true;
			}
			string source = (shop ? HayToolNames.DisplayName(FactoryCatalog.Items[i]) : CategoryName(i));
			CompareInfo compareInfo = CultureInfo.InvariantCulture.CompareInfo;
			string value = searchQuery.Replace("\u200b", string.Empty);
			if (compareInfo.IndexOf(GameLocalization.Text(source).Replace("\u200b", string.Empty), value, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) < 0)
			{
				return compareInfo.IndexOf(source, value, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
			}
			return true;
		}

		private void BuildCashBox(Transform parent)
		{
			Image image = Image(parent, perks ? "Perk points" : "Crew cash", panelSprite, new Color(0f, 0f, 0f, 0.42f));
			cashBox = image.rectTransform;
			Place(cashBox, new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), new Vector2(830f, 447f), new Vector2(380f, 66f));
			Stretch(Image(image.transform, "Border", outlineSprite, new Color(1f, 1f, 1f, 0.85f)).rectTransform, Vector2.zero, Vector2.zero);
			cashCaption = Label(image.transform, perks ? "" : (RoyaleSession.IsActive ? "Money" : "Crew cash"), Vector2.zero, Vector2.zero, 21f);
			Place(cashCaption.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(150f, 44f));
			cashCaption.alignment = TextAlignmentOptions.MidlineLeft;
			cashCaption.color = Muted;
			cashCaption.gameObject.SetActive(!perks);
			cash = Label(image.transform, "", Vector2.zero, Vector2.zero, perks ? 28f : 38f);
			Place(cash.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(perks ? 340f : 196f, 52f));
			cash.alignment = (perks ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineRight);
			cash.color = (perks ? Color.white : MoneyColor);
			if (perks)
			{
				cash.rectTransform.anchoredPosition = new Vector2(-20f, 0f);
			}
		}

		private Section BuildSection(Transform content, int group)
		{
			RectTransform rectTransform = Row(content, "Section " + group, 50f);
			Section section = new Section
			{
				Root = rectTransform
			};
			section.Title = Label(rectTransform, "", Vector2.zero, Vector2.zero, 28f);
			Place(section.Title.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 2f), new Vector2(520f, 44f));
			section.Title.alignment = TextAlignmentOptions.MidlineLeft;
			section.Title.color = AccentColor;
			section.Title.text = (perks ? GameLocalization.Text(NeedlePerkPolicy.CategoryName(group)) : (shop ? GameLocalization.Format("Tier {0}", group + 1) : GameLocalization.Text(group switch
			{
				1 => "Tools", 
				0 => "Crew", 
				_ => "Machines", 
			})));
			section.Count = Label(rectTransform, "", Vector2.zero, Vector2.zero, 21f);
			Place(section.Count.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-8f, 2f), new Vector2(360f, 40f));
			section.Count.alignment = TextAlignmentOptions.MidlineRight;
			section.Count.color = Muted;
			section.Count.gameObject.SetActive(value: false);
			Image image = Image(rectTransform, "Section rule", panelSprite, new Color(1f, 1f, 1f, 0.28f));
			Place(image.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(8f, 2f), Vector2.zero);
			image.rectTransform.anchorMax = new Vector2(1f, 0f);
			image.rectTransform.offsetMax = new Vector2(-8f, 4f);
			if (ShopGrid)
			{
				section.Grid = BuildTierGrid(content, group);
			}
			return section;
		}

		private void BuildRow(Transform content, int i)
		{
			bool flag = !shop && !perks && (i == 2 || i == 3 || i == 6 || i == 12 || i == 14 || i == 17 || i == 22);
			float num = (shop ? 120f : (flag ? 150f : 128f));
			RectTransform rectTransform = Row(content, perks ? NeedlePerkPolicy.Name(i) : (shop ? HayToolNames.DisplayName(FactoryCatalog.Items[i]) : CategoryName(i)), num);
			rowRoots[i] = rectTransform;
			rowGroup[i] = GroupOf(i);
			Image image = Image(rectTransform, "Card", panelSprite, CardFill);
			Stretch(image.rectTransform, Vector2.zero, Vector2.zero);
			image.raycastTarget = true;
			cards[i] = image;
			int index = i;
			MenuRowHover.Attach(image.gameObject, i, pointer: true, OnRowHover);
			borders[i] = Image(image.transform, "Card border", outlineSprite, CardBorder);
			Stretch(borders[i].rectTransform, Vector2.zero, Vector2.zero);
			accents[i] = Image(image.transform, "State accent", panelSprite, AccentColor);
			accents[i].gameObject.SetActive(value: false);
			Place(accents[i].rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(6f, num - 44f));
			Image image2 = Image(image.transform, "Icon frame", panelSprite, new Color(1f, 1f, 1f, 0.06f));
			Place(image2.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(92f, 92f));
			icons[i] = Image(image2.transform, "Item icon", null, Color.white);
			Place(icons[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(78f, 78f));
			icons[i].preserveAspect = true;
			if (shop)
			{
				icons[i].sprite = ShopIcon(FactoryCatalog.Items[i]);
			}
			else
			{
				SetUpgradeIcon(icons[i], i);
				AddStatBadge(image2.transform, i, 34f);
			}
			Image image3 = Image(image2.transform, "Lock badge", panelSprite, new Color(0.06f, 0.07f, 0.08f, 0.96f));
			Place(image3.rectTransform, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-6f, 6f), new Vector2(34f, 34f));
			Stretch(Image(image3.transform, "Border", outlineSprite, new Color(1f, 1f, 1f, 0.7f)).rectTransform, Vector2.zero, Vector2.zero);
			UiLockGlyph uiLockGlyph = Rect(image3.transform, "Lock", Vector2.zero, new Vector2(16f, 19f)).gameObject.AddComponent<UiLockGlyph>();
			uiLockGlyph.raycastTarget = false;
			uiLockGlyph.color = LockTint;
			lockBadges[i] = image3.gameObject;
			image3.gameObject.SetActive(value: false);
			if (shop)
			{
				Image image4 = Image(image2.transform, "New badge", panelSprite, NewBadgeColor);
				Place(image4.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(-10f, 10f), new Vector2(66f, 28f));
				Label(image4.transform, "NEW", Vector2.zero, new Vector2(60f, 26f), 19f).color = new Color32(30, 26, 22, byte.MaxValue);
				newBadges[i] = image4.gameObject;
				image4.gameObject.SetActive(value: false);
			}
			RectTransform rectTransform2 = Rect(image.transform, "Text column", Vector2.zero, Vector2.zero);
			rectTransform2.anchorMin = new Vector2(0f, 0f);
			rectTransform2.anchorMax = new Vector2(0f, 1f);
			rectTransform2.pivot = new Vector2(0f, 0.5f);
			rectTransform2.anchoredPosition = new Vector2(142f, 0f);
			rectTransform2.sizeDelta = new Vector2(shop ? 700f : 820f, -20f);
			columns[i] = rectTransform2;
			rowBaseHeight[i] = num;
			VerticalLayoutGroup verticalLayoutGroup = rectTransform2.gameObject.AddComponent<VerticalLayoutGroup>();
			verticalLayoutGroup.childAlignment = TextAnchor.MiddleLeft;
			verticalLayoutGroup.spacing = 3f;
			bool childControlWidth = (verticalLayoutGroup.childControlHeight = true);
			verticalLayoutGroup.childControlWidth = childControlWidth;
			verticalLayoutGroup.childForceExpandWidth = true;
			verticalLayoutGroup.childForceExpandHeight = false;
			titles[i] = Line(rectTransform2, 30f, Color.white);
			titles[i].name = "Title";
			titles[i].textWrappingMode = TextWrappingModes.NoWrap;
			titles[i].overflowMode = TextOverflowModes.Ellipsis;
			if (!shop)
			{
				levels[i] = Rect(rectTransform2, "Upgrade levels", Vector2.zero, new Vector2(200f, 18f)).gameObject.AddComponent<UpgradeLevelCircles>();
				levels[i].raycastTarget = false;
				levels[i].color = GoodColor;
				LayoutElement layoutElement = levels[i].gameObject.AddComponent<LayoutElement>();
				float preferredHeight = (layoutElement.minHeight = 18f);
				layoutElement.preferredHeight = preferredHeight;
			}
			effects[i] = Line(rectTransform2, 22f, Muted);
			effects[i].name = "Effect";
			notes[i] = Line(rectTransform2, 21f, Muted);
			notes[i].name = "Unlocks";
			notes[i].gameObject.SetActive(value: false);
			float num3 = (shop ? 250f : 300f);
			buttons[i] = MakeButton(image.transform, "", Vector2.zero, new Vector2(num3, 58f), () =>
			{
				Buy(index);
			}, out prices[i]);
			Place((RectTransform)buttons[i].transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), BuyButtonPosition, new Vector2(num3, 58f));
			buyBase[i] = BuyButtonPosition;
			if (shop)
			{
				shopQuantities[i] = 1;
				RectTransform rectTransform3 = Rect(image.transform, "Quantity stepper", Vector2.zero, Vector2.zero);
				Place(rectTransform3, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-26f - num3 - 14f, 12f), new Vector2(160f, 58f));
				stepperRoots[i] = rectTransform3.gameObject;
				minusButtons[i] = MakeButton(rectTransform3, "-", Vector2.zero, new Vector2(46f, 46f), () =>
				{
					SetShopQuantity(index, ShopQuantity(index) - 1);
				}, out var label);
				StepperSymbol(label, plus: false);
				Place((RectTransform)minusButtons[i].transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(46f, 46f));
				quantityLabels[i] = Label(rectTransform3, "", Vector2.zero, new Vector2(60f, 40f), 28f);
				Place(quantityLabels[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 40f));
				plusButtons[i] = MakeButton(rectTransform3, "+", Vector2.zero, new Vector2(46f, 46f), () =>
				{
					SetShopQuantity(index, ShopQuantity(index) + 1);
				}, out var label2);
				StepperSymbol(label2, plus: true);
				Place((RectTransform)plusButtons[i].transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(46f, 46f));
				MenuRowHover.Attach(minusButtons[i].gameObject, i, pointer: false, OnRowHover);
				MenuRowHover.Attach(plusButtons[i].gameObject, i, pointer: false, OnRowHover);
				MenuFocusRing.Attach(minusButtons[i], outlineSprite);
				MenuFocusRing.Attach(plusButtons[i], outlineSprite);
			}
			MenuRowHover.Attach(buttons[i].gameObject, i, pointer: false, OnRowHover);
			MenuFocusRing.Attach(buttons[i], outlineSprite);
			buyHints[i] = Label(image.transform, "", Vector2.zero, Vector2.zero, 19f);
			Place(buyHints[i].rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-26f, -35f), new Vector2(300f, 26f));
			buyHints[i].color = Warning;
		}

		private void SetUpgradeIcon(Image icon, int i)
		{
			HayTool hayTool = (perks ? HayTool.None : StatUpgradeCatalog.Owner(i));
			string text = ((!perks) ? (i switch
			{
				0 => "Gloves", 
				1 => "Backpack", 
				9 => "Boots", 
				10 => "CrewUpgrade", 
				11 => "Backpack", 
				16 => "Pig", 
				58 => "Jumpsuit", 
				_ => (hayTool != HayTool.None) ? hayTool.ToString() : CategoryName(i), 
			}) : NeedlePerkPolicy.Icon(i));
			string text2 = text;
			switch (text2)
			{
			case "Gloves":
			case "Boots":
			case "CrewUpgrade":
			case "Quota":
			case "MoneySign":
			case "Jumpsuit":
				MinimalUiIcons.Set(icon, text2);
				break;
			case "SessionTimer":
				icon.sprite = global::RecoveryArt.LoadSprite("UI/MinimalIcons/" + text2);
				break;
			default:
				icon.sprite = SnapshotUpgradeIcon(text2) ?? ((hayTool != HayTool.None) ? ShopIcon(hayTool) : null);
				break;
			}
		}

		private void AddStatBadge(Transform iconFrame, int category, float size)
		{
			if (!perks && StatUpgradeCatalog.LineCount(StatUpgradeCatalog.Owner(category)) >= 2)
			{
				Image image = Image(iconFrame, "Stat badge", panelSprite, new Color(0.06f, 0.07f, 0.08f, 0.96f));
				Place(image.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(-4f, -4f), new Vector2(size, size));
				Stretch(Image(image.transform, "Border", outlineSprite, new Color(1f, 1f, 1f, 0.7f)).rectTransform, Vector2.zero, Vector2.zero);
				UiStatGlyph uiStatGlyph = Rect(image.transform, "Stat", Vector2.zero, new Vector2(size * 0.62f, size * 0.62f)).gameObject.AddComponent<UiStatGlyph>();
				uiStatGlyph.raycastTarget = false;
				uiStatGlyph.color = AccentColor;
				uiStatGlyph.SetStat(StatUpgradeCatalog.Stat(category));
			}
		}

		private void OnRowHover(int row, bool entered)
		{
			if (entered)
			{
				hoveredRow = row;
			}
			else if (hoveredRow == row)
			{
				hoveredRow = -1;
			}
		}

		private long StateStamp(HaystackDirector director)
		{
			long num = director.CrewCash * 31 + (long)director.FactoryPurchaseHistory;
			num = num * 31 + director.TargetPlayerCount;
			num = num * 31 + hoveredRow;
			num = num * 31 + (GameLocalization.CurrentCode?.GetHashCode() ?? 0);
			if (perks)
			{
				num = num * 31 + director.AvailableNeedlePerks * 977 + director.NeedlePerkScore;
			}
			for (int i = 0; i < CategoryCount; i++)
			{
				num = num * 7 + (perks ? director.NeedlePerkLevel(i) : ((!shop) ? director.TerminalUpgradeLevel(i) : 0));
			}
			if (TreeView)
			{
				num = num * 31 + TreeStateStamp(director);
			}
			return num;
		}

		private void Refresh()
		{
			HaystackDirector director = Director;
			if (director == null)
			{
				return;
			}
			if (!perks && cachedPurchaseHistory != director.FactoryPurchaseHistory)
			{
				cachedPurchaseHistory = director.FactoryPurchaseHistory;
				orderingDirty = true;
			}
			long num = StateStamp(director);
			if (num != shownState || orderingDirty || Time.unscaledTime >= forceRefreshAt)
			{
				shownState = num;
				forceRefreshAt = Time.unscaledTime + 0.5f;
				RefreshContent(director);
				navigationDirty = true;
			}
			DetectConfirmedPurchase(director);
			AnimatePurchases();
			if (TreeView)
			{
				TickTree();
			}
			if (orderingDirty)
			{
				SortRowsByPrice();
				orderingDirty = false;
				navigationDirty = true;
				if (scrollToTop && listScroll != null)
				{
					scrollToTop = false;
					Canvas.ForceUpdateCanvases();
					listScroll.verticalNormalizedPosition = 1f;
				}
			}
			if (navigationDirty)
			{
				WireNavigation();
				navigationDirty = false;
			}
			KeepFocusedTileVisible();
			ScrollWithRightStick();
		}

		private void NotePurchaseSent(int i)
		{
			HaystackDirector director = Director;
			if (!(director == null))
			{
				pressedAt[i] = Time.unscaledTime;
				pendingRow = i;
				pendingUntil = Time.unscaledTime + 3f;
				pendingCash = director.CrewCash;
				pendingLevel = (perks ? director.NeedlePerkLevel(i) : ((!shop) ? director.TerminalUpgradeLevel(i) : 0));
			}
		}

		private void DetectConfirmedPurchase(HaystackDirector director)
		{
			if (!perks && shownCash != long.MinValue && director.CrewCash < shownCash)
			{
				cashPopAt = Time.unscaledTime;
			}
			shownCash = director.CrewCash;
			if (pendingRow < 0)
			{
				return;
			}
			if (Time.unscaledTime > pendingUntil)
			{
				pendingRow = -1;
			}
			else if (perks ? (director.NeedlePerkLevel(pendingRow) > pendingLevel) : (shop ? (director.CrewCash < pendingCash) : (director.TerminalUpgradeLevel(pendingRow) > pendingLevel)))
			{
				confirmedAt[pendingRow] = Time.unscaledTime;
				if (TreeView)
				{
					TreePurchaseConfirmed();
				}
				pendingRow = -1;
			}
		}

		private void AnimatePurchases()
		{
			float unscaledTime = Time.unscaledTime;
			for (int i = 0; i < CategoryCount; i++)
			{
				if (!(prices[i] == null))
				{
					float num = unscaledTime - deniedAt[i];
					prices[i].rectTransform.anchoredPosition = new Vector2((num < 0.3f) ? (Mathf.Sin(num * 95f) * 7f * (1f - num / 0.3f)) : 0f, 0f);
					float num2 = (unscaledTime - pressedAt[i]) / 0.45f;
					RectTransform rectTransform = (RectTransform)buttons[i].transform;
					if (num2 < 1f)
					{
						float num3 = Mathf.Exp(-5f * num2) * Mathf.Cos(MathF.PI * 3f * num2);
						rectTransform.localScale = Vector3.one * (1f - 0.08f * num3);
						rectTransform.anchoredPosition = buyBase[i] + new Vector2(0f, -5f * num3);
					}
					else if (rectTransform.localScale != Vector3.one)
					{
						rectTransform.localScale = Vector3.one;
						rectTransform.anchoredPosition = buyBase[i];
					}
					float num4 = (unscaledTime - confirmedAt[i]) / 0.6f;
					RectTransform rectTransform2 = cards[i].rectTransform;
					if (num4 < 1f)
					{
						flashing[i] = true;
						rectTransform2.anchoredPosition = new Vector2(10f * Mathf.Sin(num4 * MathF.PI) * (1f - num4), 0f);
						borders[i].color = Color.Lerp(GoodColor, CardBorder, num4 * num4);
					}
					else if (flashing[i])
					{
						flashing[i] = false;
						rectTransform2.anchoredPosition = Vector2.zero;
						shownState = long.MinValue;
					}
				}
			}
			if (cashBox != null)
			{
				float num5 = (unscaledTime - cashPopAt) / 0.35f;
				cash.rectTransform.localScale = Vector3.one * ((num5 < 1f) ? (1f + 0.12f * Mathf.Sin(num5 * MathF.PI)) : 1f);
			}
		}

		private void RefreshContent(HaystackDirector director)
		{
			if (ShowsCrewEconomy && shopTutorialNote != null)
			{
				float crewFactor = FullGameEconomy.CrewFactor;
				SetText(shopTutorialNote, shop ? GameLocalization.Format("Crew size {0:0.#} (last 30 min) · Tools x{1:0.##} · Machines x{2:0.##}", crewFactor, FullGameEconomy.ToolCrewMultiplier(crewFactor), FullGameEconomy.MachineCrewMultiplier(crewFactor)) : GameLocalization.Format("Crew size {0:0.#} (last 30 min) · Upgrades x{0:0.#} · Tool output {1:0}% per player", crewFactor, FullGameEconomy.ToolEfficiency(crewFactor) * 100f));
			}
			if (perks && perkProgress != null)
			{
				perkProgress.text = ((NeedlePerkPolicy.Next(director.NeedlePerkScore) > 0) ? GameLocalization.Format("Collection score: {0} · Next perk: {1}", director.NeedlePerkScore, NeedlePerkPolicy.Next(director.NeedlePerkScore)) : GameLocalization.Text("All perks unlocked"));
			}
			cash.text = (perks ? GameLocalization.Format("Perk points: {0}", director.AvailableNeedlePerks) : EconomyDisplay.MoneyText("${0:N0}", director.CrewCash));
			ulong hoveredNeeds = 0uL;
			ulong hoveredBit = 0uL;
			if (shop && ProgressionView && hoveredRow >= 0 && hoveredRow < FactoryCatalog.Items.Length)
			{
				hoveredNeeds = FactoryProgression.Requirements(FactoryCatalog.Items[hoveredRow]);
				hoveredBit = FactoryProgression.Bit(FactoryCatalog.Items[hoveredRow]);
			}
			for (int i = 0; i < CategoryCount; i++)
			{
				if (!(rowRoots[i] == null))
				{
					if (perks)
					{
						RefreshPerk(director, i);
					}
					else if (shop)
					{
						RefreshItem(director, i, hoveredNeeds, hoveredBit);
					}
					else
					{
						RefreshUpgrade(director, i);
					}
				}
			}
			if (TreeView)
			{
				RefreshTree(director);
			}
			if (shop)
			{
				RefreshSectionCounts(director);
			}
			FitRowHeights();
		}

		private void FitRowHeights()
		{
			for (int i = 0; i < CategoryCount; i++)
			{
				if (!(columns[i] == null) && rowRoots[i].gameObject.activeSelf)
				{
					LayoutRebuilder.ForceRebuildLayoutImmediate(columns[i]);
					float num = Mathf.Max(rowBaseHeight[i], LayoutUtility.GetPreferredHeight(columns[i]) + 24f);
					LayoutElement component = rowRoots[i].GetComponent<LayoutElement>();
					if (!(Mathf.Abs(component.preferredHeight - num) < 0.5f))
					{
						float preferredHeight = (component.minHeight = num);
						component.preferredHeight = preferredHeight;
						accents[i].rectTransform.sizeDelta = new Vector2(6f, num - 44f);
					}
				}
			}
		}

		private void RefreshPerk(HaystackDirector director, int i)
		{
			int num = director.NeedlePerkLevel(i);
			int num2 = NeedlePerkPolicy.MaxRank(i);
			bool flag = num >= num2;
			bool flag2 = flag || director.NeedlePerkUnlocked(i);
			int num3 = NeedlePerkPolicy.Cost(i, num);
			SetText(titles[i], GameLocalization.Text(NeedlePerkPolicy.Name(i)));
			levels[i].SetLevel(num, num2);
			SetText(effects[i], PerkEffectText(i, num, flag));
			bool flag3 = (!flag & flag2) && director.AvailableNeedlePerks >= num3;
			buttons[i].interactable = flag3;
			SetText(prices[i], GameLocalization.Text(flag ? "Max level" : (flag2 ? "Choose perk" : "Locked")));
			ApplyButtonState(i, flag3 ? Color.white : Muted);
			SetState(i, flag ? GoodColor : ((!flag2) ? new Color(1f, 1f, 1f, 0.3f) : (flag3 ? AccentColor : Unaffordable)), flag2, !flag2);
			SetText(buyHints[i], string.Empty);
			SetNote(i, flag ? string.Empty : ((!flag2) ? ("<color=#C9CED3>" + PerkRequiresText(director, i) + "</color>") : GameLocalization.Format("Perk point cost: {0}", num3)));
			if (!flashing[i])
			{
				borders[i].color = ((i == hoveredRow) ? new Color(1f, 1f, 1f, 0.75f) : CardBorder);
			}
		}

		private static string PerkEffectText(int perk, int rank, bool max)
		{
			string text = GameLocalization.Format(NeedlePerkPolicy.Description(perk), NeedlePerkPolicy.DisplayValue(perk, rank), NeedlePerkPolicy.DisplayValue(perk, Mathf.Min(rank + 1, NeedlePerkPolicy.MaxRank(perk))));
			if (!max)
			{
				return text.Replace(" / ", " → ");
			}
			return MaxedEffect(text);
		}

		private string PerkRequiresText(HaystackDirector director, int perk)
		{
			text.Clear();
			NeedlePerkPolicy.Requirement[] requires = NeedlePerkPolicy.Definitions[perk].Requires;
			for (int i = 0; i < requires.Length; i++)
			{
				NeedlePerkPolicy.Requirement requirement = requires[i];
				if (text.Length > 0)
				{
					text.Append(", ");
				}
				int num = Mathf.Min(director.NeedlePerkLevel(requirement.Perk), requirement.Rank);
				bool num2 = num >= requirement.Rank;
				if (num2)
				{
					text.Append("<color=").Append("#87CE7F").Append('>');
				}
				text.Append(GameLocalization.Text(NeedlePerkPolicy.Name(requirement.Perk))).Append(' ').Append(num)
					.Append('/')
					.Append(requirement.Rank);
				if (num2)
				{
					text.Append("</color>");
				}
			}
			if (text.Length != 0)
			{
				return GameLocalization.Format("Requires: {0}", text.ToString());
			}
			return string.Empty;
		}

		private void RefreshItem(HaystackDirector director, int i, ulong hoveredNeeds, ulong hoveredBit)
		{
			HayTool tool = FactoryCatalog.Items[i];
			bool flag = director.FactoryItemAvailable(tool);
			bool flag2 = flag && MatchesFilter(i);
			if (rowRoots[i].gameObject.activeSelf != flag2)
			{
				rowRoots[i].gameObject.SetActive(flag2);
				orderingDirty = true;
			}
			bool flag3 = director.FactoryItemUnlocked(tool);
			bool flag4 = director.FactoryItemPurchased(tool);
			int num = ShopQuantity(i);
			bool flag5 = director.NeedleStackFreePurchase(tool);
			int num2 = (int)Math.Min(2147483647L, director.ShopOrderPrice(tool, num));
			bool flag6 = num2 <= director.CrewCash;
			bool flag7 = director.MachinePurchaseLimitReached(tool);
			if (stepperRoots[i] != null)
			{
				bool flag8 = flag3 && !flag7;
				if (stepperRoots[i].activeSelf != flag8)
				{
					stepperRoots[i].SetActive(flag8);
				}
				SetText(quantityLabels[i], num.ToString(CultureInfo.InvariantCulture));
				StepperEnabled(minusButtons[i], num > 1);
				StepperEnabled(plusButtons[i], num < 50);
			}
			SetText(effects[i], (flag3 || !ProgressionView) ? GameLocalization.Text(FactoryCatalog.Description(tool)) : LockedRequirementText(director, tool));
			if (ShopGrid)
			{
				ApplyTileBodyFont(effects[i]);
			}
			SetNote(i, ((flag5 & flag3) && !flag7) ? GameLocalization.Text("Your first one is free.") : string.Empty);
			buttons[i].interactable = (flag & flag3) && !flag7;
			SetText(prices[i], (!flag3) ? GameLocalization.Text("Locked") : (flag7 ? GameLocalization.Text("Limit reached") : ((flag5 && num2 == 0) ? GameLocalization.Text("Buy · Free") : EconomyDisplay.MoneyText("Buy · ${0:N0}", num2))));
			ApplyButtonState(i, (!flag3 | flag7) ? Muted : (flag6 ? Color.white : Warning));
			SetText(buyHints[i], string.Empty);
			SetState(i, (!flag3) ? new Color(1f, 1f, 1f, 0.3f) : (flag6 ? AccentColor : Unaffordable), flag3, !flag3);
			if (newBadges[i] != null)
			{
				bool flag9 = ((ProgressionView && !RoyaleEconomy.UnlocksEverything) & flag3) && !flag4 && FactoryProgression.Requirements(tool) != 0L && !SeenNew(tool);
				if (flag9 && i == hoveredRow)
				{
					MarkSeenNew(tool);
					flag9 = false;
				}
				if (newBadges[i].activeSelf != flag9)
				{
					newBadges[i].SetActive(flag9);
				}
			}
			ulong num3 = FactoryProgression.Bit(tool);
			bool flag10 = (hoveredNeeds & num3) != 0;
			if (hoveredBit != 0L)
			{
				_ = (FactoryProgression.Requirements(tool) & hoveredBit) != 0;
			}
			else
				_ = 0;
			if (!flashing[i])
			{
				borders[i].color = (flag10 ? new Color(1f, 1f, 1f, 0.75f) : ((i == hoveredRow) ? new Color(1f, 1f, 1f, 0.75f) : CardBorder));
			}
			SetText(titles[i], GameLocalization.Text(HayToolNames.DisplayName(tool)));
		}

		private static bool SeenNew(HayTool tool)
		{
			if (!seenNewLoaded)
			{
				seenNewLoaded = true;
				HayTool[] items = FactoryCatalog.Items;
				for (int i = 0; i < items.Length; i++)
				{
					HayTool item = items[i];
					if (global::RecoveryPrefs.GetInt("shop-new-seen-" + item, 0) == 1)
					{
						seenNewItems.Add(item);
					}
				}
			}
			return seenNewItems.Contains(tool);
		}

		private static void MarkSeenNew(HayTool tool)
		{
			if (seenNewItems.Add(tool))
			{
				global::RecoveryPrefs.SetInt("shop-new-seen-" + tool, 1);
				global::RecoveryPrefs.Save();
			}
		}

		private void RefreshUpgrade(HaystackDirector director, int i)
		{
			int num = director.TerminalUpgradeLevel(i);
			int num2 = director.TerminalUpgradeMaximum(i);
			bool flag = num >= num2;
			bool flag2 = MatchesFilter(i) && !HidesUpgrade(director, i);
			if (rowRoots[i].gameObject.activeSelf != flag2)
			{
				rowRoots[i].gameObject.SetActive(flag2);
				orderingDirty = true;
			}
			SetText(titles[i], GameLocalization.Text(CategoryName(i)));
			levels[i].SetLevel(num, num2);
			int num3 = director.TerminalUpgradePrice(i);
			bool flag3 = director.TerminalUpgradeUnlocked(i);
			bool flag4 = num3 <= director.CrewCash;
			buttons[i].interactable = !flag & flag3;
			SetText(prices[i], flag ? GameLocalization.Text("Max level") : (flag3 ? EconomyDisplay.MoneyText("Upgrade · ${0:N0}", num3) : GameLocalization.Text("Locked")));
			ApplyButtonState(i, (flag || !flag3) ? Muted : (flag4 ? Color.white : Warning));
			SetText(buyHints[i], string.Empty);
			SetText(effects[i], UpgradeEffectText(director, i));
			SetNote(i, flag3 ? string.Empty : ("<color=#C9CED3>" + director.TerminalUpgradeUnlockHint(i) + "</color>"));
			SetState(i, flag ? GoodColor : ((!flag3) ? new Color(1f, 1f, 1f, 0.3f) : (flag4 ? AccentColor : Unaffordable)), flag3, !flag3);
			if (!flashing[i])
			{
				borders[i].color = ((i == hoveredRow) ? new Color(1f, 1f, 1f, 0.75f) : CardBorder);
			}
		}

		private static string UpgradeEffectText(HaystackDirector director, int i)
		{
			int num = director.TerminalUpgradeLevel(i);
			int num2 = director.TerminalUpgradeMaximum(i);
			bool flag = num >= num2;
			int next = Mathf.Min(num + 1, num2);
			string text = LineEffect(director, i, num, next);
			HayTool tool = StatUpgradeCatalog.Owner(i);
			if (StatUpgradeCatalog.StationSpeedCategory(tool) == i && director.BusiestStationPercent(tool) >= 0)
			{
				text = text + "\n" + GameLocalization.Format("Busy now: {0}%", director.BusiestStationPercent(tool));
			}
			if (flag)
			{
				return MaxedEffect(text);
			}
			return text.Replace(" / ", " → ");
		}

		private static string LineEffect(HaystackDirector director, int i, int level, int next)
		{
			HayTool tool = StatUpgradeCatalog.Owner(i);
			switch (i)
			{
			case 0:
				return EconomyDisplay.HayText("Hay per grab: {0} / {1}", HayGloveUpgradeBalance.GetPiecesPerGrab(level), HayGloveUpgradeBalance.GetPiecesPerGrab(next)) + GripLine(FullGameEconomy.GripBonus(level, 0), FullGameEconomy.GripBonus(next, 0)) + (director.IsNeedleStack ? ("\n" + GameLocalization.Format("Needle prick damage: {0} / {1}", NeedleStackRules.ContactDamage(level), NeedleStackRules.ContactDamage(next)) + "\n" + GameLocalization.Format("Prick chance per grab: {0}% / {1}%", NeedleStackRules.GrabPrickChance(level), NeedleStackRules.GrabPrickChance(next)) + "\n" + GameLocalization.Format("Grab prick damage: {0} / {1}", NeedleStackRules.GrabPrickDamage(level), NeedleStackRules.GrabPrickDamage(next))) : string.Empty);
			case 1:
				return GameLocalization.Format("Carry capacity: {0} / {1}", BackpackUpgradeBalance.Capacity(level), BackpackUpgradeBalance.Capacity(next)) + GripLine(FullGameEconomy.GripBonus(0, level), FullGameEconomy.GripBonus(0, next));
			case 9:
				return GameLocalization.Format("Movement speed: {0:0}% / {1:0}%", PlayerMobilityUpgradeBalance.Movement(level) * 100f, PlayerMobilityUpgradeBalance.Movement(next) * 100f);
			case 10:
				return GameLocalization.Format("Jump height: {0:0}% / {1:0}%", PlayerMobilityUpgradeBalance.JumpHeight(level) * 100f, PlayerMobilityUpgradeBalance.JumpHeight(next) * 100f);
			case 11:
				return GameLocalization.Format("Hotbar slots: {0} / {1}", 3 + level, 3 + next);
			case 16:
				return GameLocalization.Format("Pig and horse feeding pays: +{0}% / +{1}%", HaystackDirector.PigFeedBonusPercent(level), HaystackDirector.PigFeedBonusPercent(next));
			case 58:
				return GameLocalization.Format("Max health: {0} / {1}", NeedleStackRules.EffectiveMaxHealth(lineOffered: true, level), NeedleStackRules.EffectiveMaxHealth(lineOffered: true, next));
			case 18:
				return EconomyDisplay.HayText("Hay capacity: {0:N0} / {1:N0}", HopperStorageUpgrade.Capacity(level), HopperStorageUpgrade.Capacity(next));
			case 19:
				return EconomyDisplay.HayText("Hay capacity: {0:N0} / {1:N0}", SiloStorageUpgrade.Capacity(level), SiloStorageUpgrade.Capacity(next));
			case 2:
				return EconomyDisplay.HayText("Hay per trip: {0} / {1}", AutomationBalance.Capacity(tool, level + 1), AutomationBalance.Capacity(tool, next + 1));
			case 3:
				return EconomyDisplay.HayText("Hay per grab: {0} / {1}", AutomationBalance.Capacity(tool, level + 1), AutomationBalance.Capacity(tool, next + 1));
			case 17:
				return EconomyDisplay.HayText("Hay per stroke: {0} / {1}", AutomationBalance.Capacity(tool, level + 1), AutomationBalance.Capacity(tool, next + 1));
			case 14:
				return EconomyDisplay.HayText("Hay capacity: {0:N0} / {1:N0}", AutomationBalance.Capacity(tool, level + 1), AutomationBalance.Capacity(tool, next + 1));
			case 34:
				return GameLocalization.Format("Strokes per minute: {0} / {1}", ClutcherStrokesPerMinute(level + 1), ClutcherStrokesPerMinute(next + 1));
			case 36:
				return GameLocalization.Format("Arm speed: {0:0}% / {1:0}%", 100f * AutomationBalance.RobotArmSpeed(level + 1) / AutomationBalance.RobotArmSpeed(1), 100f * AutomationBalance.RobotArmSpeed(next + 1) / AutomationBalance.RobotArmSpeed(1));
			case 38:
				return GameLocalization.Format("Flight speed (m/s): {0:0} / {1:0}", AutomationBalance.Speed(level + 1), AutomationBalance.Speed(next + 1));
			case 40:
				return GameLocalization.Format("Drive speed: {0:0}% / {1:0}%", 100f * AutomationBalance.RobotVacuumSpeed(level + 1) / AutomationBalance.RobotVacuumSpeed(1), 100f * AutomationBalance.RobotVacuumSpeed(next + 1) / AutomationBalance.RobotVacuumSpeed(1));
			case 35:
			case 37:
				return GameLocalization.Format("Reach: {0:0.#} m / {1:0.#} m", AutomationBalance.Reach(tool, level + 1), AutomationBalance.Reach(tool, next + 1));
			case 39:
			case 41:
				return GameLocalization.Format("Range: {0:0.#} m / {1:0.#} m", AutomationBalance.Reach(tool, level + 1), AutomationBalance.Reach(tool, next + 1));
			case 4:
			case 5:
				return EconomyDisplay.HayText("Hay per load: {0} / {1}", CrewToolUpgradeBalance.Capacity(tool, level), CrewToolUpgradeBalance.Capacity(tool, next)) + ((!FullGameEconomy.Active) ? string.Empty : ((i == 4) ? ("\n" + GameLocalization.Format("Pitchfork load: +{0}% / +{1}%", Percent(0.06f * (float)level), Percent(0.06f * (float)next))) : ("\n" + GameLocalization.Format("Vacuum canister and speed: +{0}% / +{1}%", Percent(0.05f * (float)level), Percent(0.05f * (float)next)))));
			case 26:
			case 27:
				return GameLocalization.Format("Dig speed: {0:0}% / {1:0}%", 100f * CrewToolUpgradeBalance.DigSpeed(level), 100f * CrewToolUpgradeBalance.DigSpeed(next));
			case 6:
			case 7:
			case 8:
				return EconomyDisplay.HayText("Hay capacity: {0:N0} / {1:N0}", CrewToolUpgradeBalance.Capacity(tool, level), CrewToolUpgradeBalance.Capacity(tool, next));
			case 28:
				return EconomyDisplay.HayText("Suction (hay/s): {0:N0} / {1:N0}", (long)HaystackDirector.VacuumHayPerSecond(level, director.PileMode), (long)HaystackDirector.VacuumHayPerSecond(next, director.PileMode));
			case 29:
			case 30:
				return GameLocalization.Format("Scoop reach: {0:0}% / {1:0}%", 100f * CrewToolUpgradeBalance.BucketScoop(level), 100f * CrewToolUpgradeBalance.BucketScoop(next));
			case 31:
				return GameLocalization.Format("Pull strength and range: {0:0}% / {1:0}%", 100f * CrewToolUpgradeBalance.Range(level), 100f * CrewToolUpgradeBalance.Range(next));
			case 32:
				return GameLocalization.Format("Detector range: {0:0}% / {1:0}%", 100f * CrewToolUpgradeBalance.Range(level), 100f * CrewToolUpgradeBalance.Range(next));
			case 33:
				return GameLocalization.Format("Battery life: {0} / {1}", BatteryLife(level), BatteryLife(next));
			case 12:
				return GameLocalization.Format("Fuel use (hay/min, lower is better): {0} / {1}", FactoryPowerPolicy.FuelPerMinute(level), FactoryPowerPolicy.FuelPerMinute(next));
			case 44:
				return EconomyDisplay.HayText("Fuel tank (hay): {0:N0} / {1:N0}", FactoryPowerPolicy.FuelCapacity(level), FactoryPowerPolicy.FuelCapacity(next));
			case 13:
				return GameLocalization.Format("Hay sale value: {0:0}% / {1:0}%", MachineUpgradeBalance.CrewPayoutTenths(level) * 10, MachineUpgradeBalance.CrewPayoutTenths(next) * 10);
			case 42:
				return GameLocalization.Format("Rare hay and finds sell for: {0:0}% / {1:0}%", 100.0 * HaystackDirector.AppraisalMultiplier(level), 100.0 * HaystackDirector.AppraisalMultiplier(next));
			case 43:
				return GameLocalization.Format("Belt speed (m/s): {0:0.0} / {1:0.0}", 2.45f * ConveyorFlow.CrewBeltMultiplier(level), 2.45f * ConveyorFlow.CrewBeltMultiplier(next));
			case 15:
				return GameLocalization.Format("Presses per minute: {0} / {1}", MachineStationPolicy.LoadsPerMinute(tool, level), MachineStationPolicy.LoadsPerMinute(tool, next));
			case 48:
			case 49:
			case 50:
			case 51:
				return GameLocalization.Format("Loads per minute: {0} / {1}", MachineStationPolicy.LoadsPerMinute(tool, level), MachineStationPolicy.LoadsPerMinute(tool, next));
			case 45:
				return GameLocalization.Format("Press bonus (first press): +{0}% / +{1}%", CompactionSaleLedger.PressStagePercent(1) + MachineStationPolicy.PressValuePercent(level), CompactionSaleLedger.PressStagePercent(1) + MachineStationPolicy.PressValuePercent(next));
			case 46:
				return EconomyDisplay.HayText("Bale size (hay): {0:N0} / {1:N0}", MachineStationPolicy.PressBatch(level), MachineStationPolicy.PressBatch(next));
			case 47:
				return GameLocalization.Format("Packaging bonus: +{0}% / +{1}%", 25 + MachineStationPolicy.PackagingValuePercent(level), 25 + MachineStationPolicy.PackagingValuePercent(next));
			case 52:
				return EconomyDisplay.HayText("Release size (hay): {0:N0} / {1:N0}", MachineStationPolicy.SiloReleaseBale(level), MachineStationPolicy.SiloReleaseBale(next));
			case 20:
				return GameLocalization.Format("Items per slot: {0} / {1}", FactoryMachineUpgrades.LootSlotCapacity(level), FactoryMachineUpgrades.LootSlotCapacity(next));
			case 21:
				return GameLocalization.Format("Compost value: +{0}% / +{1}%", FactoryMachineUpgrades.CompostBonusPercent(level), FactoryMachineUpgrades.CompostBonusPercent(next));
			case 22:
				return GameLocalization.Format("Hay paste value: +{0}% / +{1}%", FactoryMachineUpgrades.PasteBonusPercent(level), FactoryMachineUpgrades.PasteBonusPercent(next)) + "\n" + GameLocalization.Format("Heavy hay value: +{0}% / +{1}%", HeavyBonus(director, level, -1), HeavyBonus(director, next, -1));
			case 23:
				return GameLocalization.Format("Heavy hay value: +{0}% / +{1}%", HeavyBonus(director, -1, level), HeavyBonus(director, -1, next));
			case 24:
				return GameLocalization.Format("Sprinkler boost: +{0}% / +{1}%", FactoryMachineUpgrades.SprinklerBoostPercent(level), FactoryMachineUpgrades.SprinklerBoostPercent(next));
			case 25:
				return GameLocalization.Format("Spray radius: {0} m / {1} m", Mathf.RoundToInt(FactoryMachineUpgrades.SprinklerRadius(level)), Mathf.RoundToInt(FactoryMachineUpgrades.SprinklerRadius(next)));
			default:
				return CranePolicy.LineEffect(i, level, next);
			}
		}

		private static int ClutcherStrokesPerMinute(int speedLevel)
		{
			return Mathf.RoundToInt(60f / (2f * ClutcherPolicy.StrokeDuration(2f, speedLevel) + 0.35f));
		}

		private static string BatteryLife(int level)
		{
			int num = Mathf.RoundToInt(10000f / (float)CrewToolUpgradeBalance.BatteryDrain(level) * 0.08f);
			return num / 60 + ":" + (num % 60).ToString("D2");
		}

		private static int Percent(float share)
		{
			return Mathf.RoundToInt(share * 100f);
		}

		private static int HeavyBonus(HaystackDirector director, int mixer, int molder)
		{
			return FactoryMachineUpgrades.HeavyBonusPercent((mixer >= 0) ? mixer : director.FactoryMachineUpgradeLevel(22), (molder >= 0) ? molder : director.FactoryMachineUpgradeLevel(23));
		}

		private static string GripLine(float now, float next)
		{
			if (FullGameEconomy.Active && !(next <= 0f))
			{
				return "\n" + GameLocalization.Format("Shovel and pitchfork load: +{0}% / +{1}%", Percent(now), Percent(next));
			}
			return string.Empty;
		}

		private static string MaxedEffect(string effect)
		{
			string[] array = effect.Split('\n');
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = MaxedLine(array[i]);
			}
			return string.Join("\n", array);
		}

		private static string MaxedLine(string line)
		{
			int num = line.IndexOf(" / ", StringComparison.Ordinal);
			if (num < 0)
			{
				return line;
			}
			if (Mathf.Max(line.LastIndexOf(':', num), line.LastIndexOf('：', num)) < 0)
			{
				return line.Replace(" / ", " → ");
			}
			int num2 = line.IndexOf(" · ", num, StringComparison.Ordinal);
			return line.Substring(0, num) + ((num2 >= 0) ? MaxedLine(line.Substring(num2)) : string.Empty);
		}

		private string RequiresText(HaystackDirector director, HayTool tool)
		{
			ulong num = FactoryProgression.Requirements(tool);
			text.Clear();
			HayTool[] items = FactoryCatalog.Items;
			foreach (HayTool tool2 in items)
			{
				if ((num & FactoryProgression.Bit(tool2)) != 0L)
				{
					if (text.Length > 0)
					{
						text.Append(", ");
					}
					bool num2 = director.FactoryItemPurchased(tool2);
					if (num2)
					{
						text.Append("<color=").Append("#87CE7F").Append('>');
					}
					text.Append(GameLocalization.Text(HayToolNames.DisplayName(tool2)));
					if (num2)
					{
						text.Append("</color>");
					}
				}
			}
			if (text.Length == 0)
			{
				return string.Empty;
			}
			return GameLocalization.Format("Requires: {0}", text.ToString());
		}

		private string LockedRequirementText(HaystackDirector director, HayTool tool)
		{
			string text = (((FactoryProgression.Requirements(tool) & ~director.FactoryPurchaseHistory) != 0L) ? RequiresText(director, tool) : string.Empty);
			string text2 = director.EconomyGateHint(tool);
			if (text.Length <= 0 || text2.Length <= 0)
			{
				return text + text2;
			}
			return text + "  ·  " + text2;
		}

		private string UnlocksText(HayTool tool)
		{
			ulong num = FactoryProgression.Bit(tool);
			text.Clear();
			HayTool[] items = FactoryCatalog.Items;
			foreach (HayTool tool2 in items)
			{
				if ((FactoryProgression.Requirements(tool2) & num) != 0L)
				{
					if (text.Length > 0)
					{
						text.Append(", ");
					}
					text.Append(GameLocalization.Text(HayToolNames.DisplayName(tool2)));
				}
			}
			for (int j = 0; j < UpgradeCategoryCount; j++)
			{
				if (FactoryProgression.UpgradeRequirement(j) == tool)
				{
					if (text.Length > 0)
					{
						text.Append(", ");
					}
					text.Append(GameLocalization.Text(CategoryName(j)));
				}
			}
			if (text.Length == 0)
			{
				return string.Empty;
			}
			return "<color=#FFFFFF>" + GameLocalization.Format("Unlocks: {0}", "<color=#FFFFFF>" + text?.ToString() + "</color>") + "</color>";
		}

		private void RefreshSectionCounts(HaystackDirector director)
		{
			for (int i = 0; i < sections.Count; i++)
			{
				int num = 0;
				int num2 = 0;
				for (int j = 0; j < CategoryCount; j++)
				{
					if (!(rowRoots[j] == null) && rowGroup[j] == i && rowRoots[j].gameObject.activeSelf)
					{
						num++;
						if (director.FactoryItemUnlocked(FactoryCatalog.Items[j]))
						{
							num2++;
						}
					}
				}
				SetText(sections[i].Count, (num == 0) ? string.Empty : (GameLocalization.Text("Unlocked") + "  " + num2 + " / " + num));
			}
		}

		private void ApplyButtonState(int i, Color labelColor)
		{
			ProductionCanvasView.SetSelectedFill(buttons[i], prices[i], selected: false);
			if (prices[i].color != labelColor)
			{
				prices[i].color = labelColor;
			}
		}

		private void SetState(int i, Color accent, bool unlocked, bool locked)
		{
			if (accents[i].color != accent)
			{
				accents[i].color = accent;
			}
			Color color = (locked ? CardFillLocked : CardFill);
			if (cards[i].color != color)
			{
				cards[i].color = color;
			}
			if (lockBadges[i].activeSelf != locked)
			{
				lockBadges[i].SetActive(locked);
			}
			Color color2 = new Color(1f, 1f, 1f, unlocked ? 1f : 0.45f);
			if (icons[i].color != color2)
			{
				icons[i].color = color2;
			}
			Color color3 = (unlocked ? Color.white : new Color(1f, 1f, 1f, 0.72f));
			if (titles[i].color != color3)
			{
				titles[i].color = color3;
			}
		}

		private void SetNote(int i, string value)
		{
			SetText(notes[i], value);
			bool flag = !string.IsNullOrEmpty(value);
			if (notes[i].gameObject.activeSelf != flag)
			{
				notes[i].gameObject.SetActive(flag);
			}
		}

		private static void SetText(TMP_Text label, string value)
		{
			if (label != null && label.text != value)
			{
				label.text = value;
			}
		}

		private void SortRowsByPrice()
		{
			HaystackDirector director = Director;
			if (director == null)
			{
				return;
			}
			priceOrder.Clear();
			for (int i = 0; i < CategoryCount; i++)
			{
				if (rowRoots[i] != null && rowRoots[i].gameObject.activeSelf)
				{
					priceOrder.Add(i);
				}
			}
			priceOrder.Sort((int a, int b) =>
			{
				int num5 = rowGroup[a].CompareTo(rowGroup[b]);
				if (num5 == 0)
				{
					num5 = Owner(a).CompareTo(Owner(b));
				}
				if (num5 == 0)
				{
					num5 = Rank(a).CompareTo(Rank(b));
				}
				if (num5 == 0)
				{
					num5 = Cost(a).CompareTo(Cost(b));
				}
				return (num5 == 0) ? a.CompareTo(b) : num5;
			});
			for (int num = 0; num < priceOrder.Count; num++)
			{
				displayOrder[priceOrder[num]] = num;
			}
			foreach (Section section in sections)
			{
				section.Root.gameObject.SetActive(value: false);
				if (section.Grid != null)
				{
					section.Grid.gameObject.SetActive(value: false);
				}
			}
			if (emptyRow != null)
			{
				emptyRow.gameObject.SetActive(priceOrder.Count == 0);
				emptyRow.SetSiblingIndex(firstRowSibling);
			}
			int num2 = firstRowSibling + ((emptyRow != null && priceOrder.Count == 0) ? 1 : 0);
			int num3 = int.MinValue;
			int num4 = 0;
			foreach (int item in priceOrder)
			{
				if (rowGroup[item] != num3 && rowGroup[item] >= 0 && rowGroup[item] < sections.Count)
				{
					num3 = rowGroup[item];
					RectTransform root = sections[num3].Root;
					root.gameObject.SetActive(value: true);
					if (root.GetSiblingIndex() != num2)
					{
						root.SetSiblingIndex(num2);
					}
					num2++;
					RectTransform grid = sections[num3].Grid;
					if (grid != null)
					{
						grid.gameObject.SetActive(value: true);
						if (grid.GetSiblingIndex() != num2)
						{
							grid.SetSiblingIndex(num2);
						}
						num2++;
						num4 = 0;
					}
				}
				if (rowRoots[item].parent != listScroll.content)
				{
					if (rowRoots[item].GetSiblingIndex() != num4)
					{
						rowRoots[item].SetSiblingIndex(num4);
					}
					num4++;
				}
				else
				{
					if (rowRoots[item].GetSiblingIndex() != num2)
					{
						rowRoots[item].SetSiblingIndex(num2);
					}
					num2++;
				}
			}
			int Cost(int num5)
			{
				if (!perks)
				{
					if (!shop)
					{
						if (director.TerminalUpgradeLevel(num5) < director.TerminalUpgradeMaximum(num5))
						{
							return director.TerminalUpgradePrice(num5);
						}
						return int.MaxValue;
					}
					return (int)Math.Min(2147483647L, director.ShopOrderPrice(FactoryCatalog.Items[num5], 1));
				}
				return 0;
			}
			int Owner(int category)
			{
				if (!perks && !shop)
				{
					if (StatUpgradeCatalog.Owner(category) != HayTool.None)
					{
						return (int)StatUpgradeCatalog.Owner(category);
					}
					return -1;
				}
				return 0;
			}
			int Rank(int num5)
			{
				if (!perks)
				{
					if (!shop)
					{
						if (director.TerminalUpgradeLevel(num5) < director.TerminalUpgradeMaximum(num5))
						{
							if (!director.TerminalUpgradeUnlocked(num5))
							{
								return 1;
							}
							return 0;
						}
						return 2;
					}
					if (!director.FactoryItemUnlocked(FactoryCatalog.Items[num5]))
					{
						return 1;
					}
					return 0;
				}
				return NeedlePerkPolicy.DisplayRank(num5);
			}
		}

		private void WireNavigation()
		{
			if (TreeView)
			{
				WireTreeNavigation();
				return;
			}
			navigationOrder.Clear();
			for (int i = 0; i < CategoryCount; i++)
			{
				if (buttons[i] != null && rowRoots[i].gameObject.activeSelf && buttons[i].interactable)
				{
					navigationOrder.Add(buttons[i]);
				}
			}
			navigationOrder.Sort((Button a, Button b) => displayOrder[Array.IndexOf(buttons, a)].CompareTo(displayOrder[Array.IndexOf(buttons, b)]));
			Button button = ((upgradesTab != null) ? upgradesTab.GetComponent<Button>() : null);
			Button button2 = ((shopTab != null) ? shopTab.GetComponent<Button>() : null);
			if (button2 != null && !button2.interactable)
			{
				button2 = null;
			}
			Button button3 = (shop ? button2 : button);
			Button button4 = ((navigationOrder.Count > 0) ? navigationOrder[0] : null);
			List<Selectable> list = new List<Selectable>();
			if (searchField != null)
			{
				list.Add(searchField);
			}
			list.AddRange(filterButtons);
			Selectable selectable = ((list.Count > 0) ? list[0] : null);
			for (int num = 0; num < filterButtons.Count; num++)
			{
				if (filterGroups[num] == filterGroup)
				{
					selectable = filterButtons[num];
				}
			}
			Selectable down = ((selectable != null) ? selectable : button4);
			Button button5 = ((viewToggle != null) ? viewToggle.GetComponent<Button>() : null);
			if (button != null)
			{
				button.navigation = Explicit(null, down, button2, button5);
			}
			if (button2 != null)
			{
				button2.navigation = Explicit(null, down, null, button);
			}
			if (button5 != null)
			{
				button5.navigation = Explicit(null, down, button, null);
			}
			for (int num2 = 0; num2 < list.Count; num2++)
			{
				list[num2].navigation = Explicit(button3, button4, (num2 > 0) ? list[num2 - 1] : null, (num2 + 1 < list.Count) ? list[num2 + 1] : null);
			}
			Selectable selectable2 = ((selectable != null) ? selectable : button3);
			if (ShopGrid)
			{
				WireGridNavigation(selectable2);
				return;
			}
			for (int num3 = 0; num3 < navigationOrder.Count; num3++)
			{
				Selectable up = ((num3 > 0) ? navigationOrder[num3 - 1] : selectable2);
				Selectable down2 = ((num3 + 1 < navigationOrder.Count) ? navigationOrder[num3 + 1] : null);
				int num4 = Array.IndexOf(buttons, navigationOrder[num3]);
				Button button6 = ((num4 >= 0 && shop && num4 < minusButtons.Length) ? minusButtons[num4] : null);
				Button button7 = ((num4 >= 0 && shop && num4 < plusButtons.Length) ? plusButtons[num4] : null);
				bool flag = button6 != null && button7 != null && stepperRoots[num4] != null && stepperRoots[num4].activeInHierarchy;
				navigationOrder[num3].navigation = Explicit(up, down2, flag ? button7 : null, null);
				if (flag)
				{
					button7.navigation = Explicit(up, down2, button6, navigationOrder[num3]);
					button6.navigation = Explicit(up, down2, null, button7);
				}
			}
		}

		private static Navigation Explicit(Selectable up, Selectable down, Selectable left, Selectable right)
		{
			return new Navigation
			{
				mode = Navigation.Mode.Explicit,
				selectOnUp = up,
				selectOnDown = down,
				selectOnLeft = left,
				selectOnRight = right
			};
		}

		private void ScrollWithRightStick()
		{
			Gamepad current = Gamepad.current;
			if (current == null || listScroll == null || listScroll.content == null)
			{
				return;
			}
			if (TreeView)
			{
				PanTree(current.rightStick.ReadValue(), Time.unscaledDeltaTime);
				return;
			}
			float y = current.rightStick.ReadValue().y;
			if (!(Mathf.Abs(y) < 0.2f))
			{
				float num = listScroll.content.rect.height - listScroll.viewport.rect.height;
				if (!(num <= 1f))
				{
					listScroll.StopMovement();
					listScroll.verticalNormalizedPosition = Mathf.Clamp01(listScroll.verticalNormalizedPosition + y * 900f * Time.unscaledDeltaTime / num);
				}
			}
		}

		private static RectTransform Row(Transform parent, string name, float height)
		{
			RectTransform rectTransform = Rect(parent, name, Vector2.zero, new Vector2(1200f, height));
			LayoutElement layoutElement = rectTransform.gameObject.AddComponent<LayoutElement>();
			layoutElement.preferredHeight = height;
			layoutElement.minHeight = height;
			return rectTransform;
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

		private static void SetVerticalSpan(RectTransform rect, float top, float bottom)
		{
			rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, (top + bottom) * 0.5f + (rect.pivot.y - 0.5f) * (top - bottom));
			rect.sizeDelta = new Vector2(rect.sizeDelta.x, top - bottom);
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

		private TMP_Text Line(Transform parent, float fontSize, Color color)
		{
			TMP_Text tMP_Text = Label(parent, "", Vector2.zero, new Vector2(820f, fontSize + 6f), fontSize);
			tMP_Text.enableAutoSizing = false;
			tMP_Text.fontSize = fontSize;
			tMP_Text.alignment = TextAlignmentOptions.TopLeft;
			tMP_Text.color = color;
			tMP_Text.textWrappingMode = TextWrappingModes.Normal;
			tMP_Text.richText = true;
			return tMP_Text;
		}

		private TMP_Text Label(Transform parent, string text, Vector2 position, Vector2 size, float fontSize)
		{
			TMP_Text tMP_Text = UnityEngine.Object.Instantiate(settingsStyle.SettingsRowTemplate("gfx_shadows").label, parent, worldPositionStays: false);
			RectTransform rectTransform = tMP_Text.rectTransform;
			Vector2 vector = (rectTransform.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (rectTransform.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			rectTransform.anchoredPosition = position;
			rectTransform.sizeDelta = size;
			rectTransform.localScale = Vector3.one;
			tMP_Text.gameObject.SetActive(value: true);
			tMP_Text.fontSize = fontSize;
			tMP_Text.text = text;
			tMP_Text.alignment = TextAlignmentOptions.Center;
			tMP_Text.raycastTarget = false;
			tMP_Text.enableAutoSizing = true;
			tMP_Text.fontSizeMin = fontSize * 0.75f;
			tMP_Text.fontSizeMax = fontSize;
			GameLocalization.KeepOriginal(tMP_Text);
			if (text.Length > 0)
			{
				tMP_Text.text = GameLocalization.Text(text);
			}
			return tMP_Text;
		}

		private Button MakeButton(Transform parent, string text, Vector2 position, Vector2 size, UnityAction action, out TMP_Text label)
		{
			Button button = UnityEngine.Object.Instantiate(settingsStyle.SettingsButtonTemplate("settings_apply"), parent, worldPositionStays: false);
			ProductionCanvasView.ClearClonedControlEvents(button.gameObject);
			RectTransform component = button.GetComponent<RectTransform>();
			Vector2 vector = (component.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (component.anchorMax = vector);
			component.anchorMin = anchorMin;
			component.anchoredPosition = position;
			component.sizeDelta = size;
			component.localScale = Vector3.one;
			label = button.GetComponentInChildren<TMP_Text>(includeInactive: true);
			label.text = GameLocalization.Text(text);
			label.rectTransform.anchorMin = Vector2.zero;
			label.rectTransform.anchorMax = Vector2.one;
			label.rectTransform.anchoredPosition = Vector2.zero;
			label.rectTransform.sizeDelta = new Vector2(-32f, -8f);
			label.enableAutoSizing = true;
			label.fontSizeMin = 20f;
			label.fontSizeMax = 28f;
			label.fontSize = 28f;
			GameLocalization.KeepOriginal(label);
			ProductionUiSfxRelay.Attach(button.gameObject, isSlider: false);
			button.onClick.AddListener(action);
			button.gameObject.SetActive(value: true);
			return button;
		}

		private bool HidesUpgrade(HaystackDirector director, int category)
		{
			if (!SwitchedOffUpgrade(category) && (category != 58 || ((object)director != null && director.MaxHealthLineOffered)))
			{
				if (OffersHideMaxed && HideMaxedChosen && director != null)
				{
					return director.TerminalUpgradeLevel(category) >= director.TerminalUpgradeMaximum(category);
				}
				return false;
			}
			return true;
		}

		internal static bool SwitchedOffUpgrade(int category)
		{
			if (CranePolicy.IsCranePart(StatUpgradeCatalog.Owner(category)))
			{
				return !FullGameToolPolicy.Allows(HayTool.Crane);
			}
			return false;
		}

		private void ClearTree()
		{
			treeGraph = null;
			treeLinks = null;
			treeView = null;
			treeCards.Clear();
			treeHeadings.Clear();
			treeReadingOrder.Clear();
			treeControls.Clear();
			treeLinkBuffer.Clear();
			treeStatuses.Clear();
			treeCosts.Clear();
			treeLinkState = long.MinValue;
			treeHovered = (treeFocus = (treeClicked = (treeSelectedSeen = -1)));
			treeDetailIcon = null;
			treeDetailLock = null;
			treeDetailTitle = (treeDetailState = (treeDetailNote = null));
		}

		private void BuildTree(GameObject screen, Transform frame, ScrollRect scroll)
		{
			HaystackDirector director = Director;
			float top = 403f;
			float bottom = -314f + 10f;
			SetVerticalSpan((RectTransform)scroll.transform, top, bottom);
			if (frame.Find("Settings Scrollbar") is RectTransform rectTransform)
			{
				rectTransform.gameObject.SetActive(value: false);
			}
			if (scroll.verticalScrollbar != null)
			{
				scroll.verticalScrollbar.gameObject.SetActive(value: false);
			}
			scroll.verticalScrollbar = null;
			scroll.horizontalScrollbar = null;
			scroll.StopMovement();
			bool horizontal = (scroll.vertical = false);
			scroll.horizontal = horizontal;
			scroll.enabled = false;
			shopTutorialNote = null;
			BuildTreeDetails(frame, scroll);
			RectTransform content = scroll.content;
			if (content.TryGetComponent<VerticalLayoutGroup>(out var component))
			{
				component.enabled = false;
			}
			if (content.TryGetComponent<ContentSizeFitter>(out var component2))
			{
				component2.enabled = false;
			}
			Vector2 vector = (content.pivot = new Vector2(0f, 1f));
			Vector2 anchorMin = (content.anchorMax = vector);
			content.anchorMin = anchorMin;
			content.localScale = Vector3.one;
			RectTransform rectTransform2 = ((scroll.viewport != null) ? scroll.viewport : ((RectTransform)scroll.transform));
			Func<HayTool, bool> itemAvailable = null;
			Func<HayTool, bool> toolAllowed = null;
			if (director != null)
			{
				itemAvailable = director.FactoryItemAvailable;
				toolAllowed = director.AllowsTool;
			}
			treeGraph = ShopProgressionGraph.Build(itemAvailable, toolAllowed, UpgradeCategoryCount, (int category) => !HidesUpgrade(director, category));
			treeGraph.Layout(new ShopProgressionGraph.Spacing
			{
				Node = new Vector2(320f, 130f),
				ColumnGap = 64f,
				LaneGap = 24f,
				RowGap = 24f,
				Padding = 24f,
				HeaderHeight = 54f,
				BandGap = 26f,
				GroupGap = 48f,
				MinimumWidth = 0f,
				MaximumRows = 6
			});
			content.sizeDelta = treeGraph.Size;
			content.anchoredPosition = Vector2.zero;
			Image image = Image(content, "Tree backdrop", null, new Color(0f, 0f, 0f, 0f));
			Stretch(image.rectTransform, Vector2.zero, Vector2.zero);
			image.raycastTarget = true;
			RectTransform rectTransform3 = Rect(content, "Tree links", Vector2.zero, treeGraph.Size);
			Place(rectTransform3, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, treeGraph.Size);
			treeLinks = rectTransform3.gameObject.AddComponent<ProgressionTreeLinks>();
			treeLinks.raycastTarget = false;
			foreach (ShopProgressionGraph.Header header in treeGraph.Headers)
			{
				BuildTreeHeading(content, header);
			}
			for (int num = 0; num < treeGraph.Nodes.Count; num++)
			{
				BuildTreeCard(content, num);
			}
			treeReadingOrder.Clear();
			for (int num2 = 0; num2 < treeGraph.Nodes.Count; num2++)
			{
				treeReadingOrder.Add(num2);
			}
			treeReadingOrder.Sort((int a, int b) =>
			{
				Vector2 position = treeGraph.Nodes[a].Position;
				Vector2 position2 = treeGraph.Nodes[b].Position;
				int num3 = position.y.CompareTo(position2.y);
				return (num3 == 0) ? position.x.CompareTo(position2.x) : num3;
			});
			screen.SetActive(value: true);
			Canvas.ForceUpdateCanvases();
			treeView = rectTransform2.gameObject.AddComponent<ProgressionTreeViewport>();
			treeView.Configure(rectTransform2, content);
			PlaceTreeOpening(director, rectTransform2);
		}

		private void PlaceTreeOpening(HaystackDirector director, RectTransform viewport)
		{
			Rect rect = treeGraph.BandBounds(ShopProgressionGraph.Band.Tools);
			if (rect.width > 0f)
			{
				treeView.SetZoom(Mathf.Max(0.8f, viewport.rect.width / (rect.xMax + 24f)));
			}
			treeView.Home();
			int num = TreeEntry(director);
			if (num >= 0)
			{
				treeView.Reveal(TreeCardArea(num), instant: true);
			}
		}

		private ShopProgressionGraph.Band TreeBandOf(int category)
		{
			if (treeGraph != null)
			{
				foreach (ShopProgressionGraph.Node node in treeGraph.Nodes)
				{
					if (node.Kind == ShopProgressionGraph.NodeKind.Upgrade && node.Index == category)
					{
						return node.Band;
					}
				}
			}
			if (StatUpgradeCatalog.Owner(category) != HayTool.None)
			{
				if (!IsToolLine(category))
				{
					return ShopProgressionGraph.Band.Machines;
				}
				return ShopProgressionGraph.Band.Tools;
			}
			return ShopProgressionGraph.Band.Crew;
		}

		private Rect TreeCardArea(int n)
		{
			return new Rect(treeGraph.Nodes[n].Position, new Vector2(320f, 130f));
		}

		private void BuildTreeHeading(Transform content, ShopProgressionGraph.Header header)
		{
			float x = treeGraph.Size.x;
			TMP_Text tMP_Text = Label(content, (header.Band == ShopProgressionGraph.Band.Tools) ? "Tools" : ((header.Band == ShopProgressionGraph.Band.Crew) ? "Crew" : "Machines"), Vector2.zero, Vector2.zero, 28f);
			Place(tMP_Text.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, 0f - (header.Y + 2f)), new Vector2(620f, 44f));
			tMP_Text.alignment = TextAlignmentOptions.MidlineLeft;
			tMP_Text.color = AccentColor;
			TMP_Text tMP_Text2 = Label(content, "", Vector2.zero, Vector2.zero, 21f);
			Place(tMP_Text2.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(x - 24f - 6f, 0f - (header.Y + 4f)), new Vector2(420f, 40f));
			tMP_Text2.alignment = TextAlignmentOptions.MidlineRight;
			tMP_Text2.color = Muted;
			Place(Image(content, "Band rule", panelSprite, new Color(1f, 1f, 1f, 0.28f)).rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, 0f - (header.Y + 46f)), new Vector2(x - 48f, 2f));
			treeHeadings.Add(new TreeHeading
			{
				Band = header.Band,
				Count = tMP_Text2
			});
		}

		private void BuildTreeCard(Transform content, int n)
		{
			ShopProgressionGraph.Node node = treeGraph.Nodes[n];
			Vector2 vector = new Vector2(320f, 130f);
			TreeCard treeCard = new TreeCard();
			RectTransform rectTransform = Rect(content, node.Key, Vector2.zero, vector);
			Place(rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(node.Position.x, 0f - node.Position.y), vector);
			treeCard.Root = rectTransform;
			treeCard.Centre = node.Position + vector * 0.5f;
			Image image = Image(rectTransform, "Card", panelSprite, CardFill);
			Stretch(image.rectTransform, Vector2.zero, Vector2.zero);
			image.raycastTarget = true;
			treeCard.Card = image;
			MenuRowHover.Attach(image.gameObject, n, pointer: true, OnTreeHover);
			treeCard.Border = Image(image.transform, "Card border", outlineSprite, CardBorder);
			Stretch(treeCard.Border.rectTransform, Vector2.zero, Vector2.zero);
			treeCard.Accent = Image(image.transform, "State accent", panelSprite, AccentColor);
			Place(treeCard.Accent.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(9f, 0f), new Vector2(5f, 86f));
			Image image2 = Image(image.transform, "Icon frame", panelSprite, new Color(1f, 1f, 1f, 0.06f));
			Place(image2.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(80f, 80f));
			treeCard.Icon = Image(image2.transform, "Item icon", null, Color.white);
			Place(treeCard.Icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(68f, 68f));
			treeCard.Icon.preserveAspect = true;
			if (node.Kind == ShopProgressionGraph.NodeKind.Upgrade)
			{
				SetUpgradeIcon(treeCard.Icon, node.Index);
				AddStatBadge(image2.transform, node.Index, 30f);
			}
			else if (node.Kind == ShopProgressionGraph.NodeKind.MarketTool)
			{
				treeCard.Icon.sprite = SnapshotUpgradeIcon(node.Tool.ToString()) ?? ShopIcon(node.Tool);
			}
			else
			{
				treeCard.Icon.sprite = ShopIcon(node.Tool);
			}
			treeCard.Lock = LockBadge(image.transform, 28f, Vector2.zero);
			Place((RectTransform)treeCard.Lock.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-8f, -10f), new Vector2(28f, 28f));
			if (node.Kind == ShopProgressionGraph.NodeKind.Item)
			{
				Image image3 = Image(image2.transform, "New badge", panelSprite, NewBadgeColor);
				Place(image3.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(-10f, 10f), new Vector2(60f, 26f));
				Label(image3.transform, "NEW", Vector2.zero, new Vector2(56f, 24f), 18f).color = new Color32(30, 26, 22, byte.MaxValue);
				treeCard.Fresh = image3.gameObject;
				image3.gameObject.SetActive(value: false);
			}
			float num = 190f;
			treeCard.Title = Label(image.transform, "", Vector2.zero, Vector2.zero, 24f);
			Place(treeCard.Title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(116f, -10f), new Vector2(num - 26f, 30f));
			treeCard.Title.alignment = TextAlignmentOptions.MidlineLeft;
			treeCard.Title.textWrappingMode = TextWrappingModes.NoWrap;
			treeCard.Title.overflowMode = TextOverflowModes.Ellipsis;
			treeCard.Status = Label(image.transform, "", Vector2.zero, Vector2.zero, 18f);
			Place(treeCard.Status.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(116f, -42f), new Vector2(num, 30f));
			treeCard.Status.alignment = TextAlignmentOptions.MidlineLeft;
			treeCard.Status.color = Muted;
			treeCard.Status.richText = true;
			treeCard.Status.textWrappingMode = TextWrappingModes.NoWrap;
			treeCard.Status.overflowMode = TextOverflowModes.Ellipsis;
			if (node.Kind == ShopProgressionGraph.NodeKind.Upgrade)
			{
				treeCard.Levels = Rect(image.transform, "Upgrade levels", Vector2.zero, Vector2.zero).gameObject.AddComponent<UpgradeLevelCircles>();
				Place(treeCard.Levels.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(118f, -48f), new Vector2(num - 4f, 18f));
				treeCard.Levels.raycastTarget = false;
				treeCard.Levels.color = GoodColor;
			}
			if (node.Kind == ShopProgressionGraph.NodeKind.Item)
			{
				BuildTreeStepper(treeCard, image.transform, n, node.Index);
			}
			treeCard.Button = MakeButton(image.transform, "", Vector2.zero, new Vector2(num, 40f), () =>
			{
				TreeClick(n);
			}, out treeCard.Price);
			Place((RectTransform)treeCard.Button.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), TreeButtonPosition, new Vector2(num, 40f));
			treeCard.Price.fontSizeMax = 22f;
			treeCard.Price.fontSizeMin = 15f;
			treeCard.Price.fontSize = 22f;
			MenuRowHover.Attach(treeCard.Button.gameObject, n, pointer: false, OnTreeHover);
			MenuFocusRing.Attach(treeCard.Button, outlineSprite);
			treeControls[treeCard.Button.gameObject] = n;
			treeCards.Add(treeCard);
		}

		private void BuildTreeStepper(TreeCard view, Transform card, int n, int row)
		{
			shopQuantities[row] = Mathf.Max(1, shopQuantities[row]);
			RectTransform rectTransform = Rect(card, "Quantity stepper", Vector2.zero, Vector2.zero);
			Place(rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(116f, -41f), new Vector2(116f, 32f));
			view.Stepper = rectTransform.gameObject;
			Vector2 size = new Vector2(32f, 32f);
			view.Minus = MakeButton(rectTransform, "-", Vector2.zero, size, () =>
			{
				SetShopQuantity(row, ShopQuantity(row) - 1);
			}, out var label);
			StepperSymbol(label, plus: false);
			Place((RectTransform)view.Minus.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, size);
			view.Quantity = Label(rectTransform, "", Vector2.zero, new Vector2(44f, 30f), 24f);
			Place(view.Quantity.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 30f));
			view.Plus = MakeButton(rectTransform, "+", Vector2.zero, size, () =>
			{
				SetShopQuantity(row, ShopQuantity(row) + 1);
			}, out var label2);
			StepperSymbol(label2, plus: true);
			Place((RectTransform)view.Plus.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, size);
			Button[] array = new Button[2] { view.Minus, view.Plus };
			foreach (Button button in array)
			{
				button.navigation = new Navigation
				{
					mode = Navigation.Mode.None
				};
				MenuRowHover.Attach(button.gameObject, n, pointer: false, OnTreeHover);
				MenuFocusRing.Attach(button, outlineSprite);
				treeControls[button.gameObject] = n;
			}
		}

		private GameObject LockBadge(Transform parent, float size, Vector2 inset)
		{
			Image image = Image(parent, "Lock badge", panelSprite, new Color(0.06f, 0.07f, 0.08f, 0.96f));
			Place(image.rectTransform, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), inset, new Vector2(size, size));
			Stretch(Image(image.transform, "Border", outlineSprite, new Color(1f, 1f, 1f, 0.7f)).rectTransform, Vector2.zero, Vector2.zero);
			UiLockGlyph uiLockGlyph = Rect(image.transform, "Lock", Vector2.zero, new Vector2(size * 0.47f, size * 0.56f)).gameObject.AddComponent<UiLockGlyph>();
			uiLockGlyph.raycastTarget = false;
			uiLockGlyph.color = LockTint;
			image.gameObject.SetActive(value: false);
			return image.gameObject;
		}

		private void BuildTreeDetails(Transform frame, ScrollRect scroll)
		{
			Image component = scroll.GetComponent<Image>();
			Image image = Image(frame, "Tree details", (component != null && component.sprite != null) ? component.sprite : panelSprite, (component != null) ? component.color : new Color(0f, 0f, 0f, 0.42f));
			if (component != null && component.sprite != null)
			{
				image.type = component.type;
				image.pixelsPerUnitMultiplier = component.pixelsPerUnitMultiplier;
				image.material = component.material;
			}
			Place(image.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-526f, -430f), new Vector2(1356f, 116f));
			Transform transform = scroll.transform.Find("Reference Border Overlay");
			if (transform != null)
			{
				Stretch((RectTransform)UnityEngine.Object.Instantiate(transform.gameObject, image.transform, worldPositionStays: false).transform, Vector2.zero, Vector2.zero);
			}
			else
			{
				Stretch(Image(image.transform, "Border", outlineSprite, new Color(1f, 1f, 1f, 0.85f)).rectTransform, Vector2.zero, Vector2.zero);
			}
			Image image2 = Image(image.transform, "Icon frame", panelSprite, new Color(1f, 1f, 1f, 0.06f));
			Place(image2.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(64f, 64f));
			treeDetailIcon = Image(image2.transform, "Item icon", null, Color.white);
			Place(treeDetailIcon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56f, 56f));
			treeDetailIcon.preserveAspect = true;
			treeDetailLock = LockBadge(image2.transform, 24f, new Vector2(-3f, 3f));
			float num = 1244f;
			treeDetailTitle = DetailLine(image.transform, -6f, num - 300f - 12f, 66f);
			treeDetailTitle.textWrappingMode = TextWrappingModes.Normal;
			treeDetailTitle.alignment = TextAlignmentOptions.TopLeft;
			treeDetailState = Label(image.transform, "", Vector2.zero, Vector2.zero, 22f);
			Place(treeDetailState.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -9f), new Vector2(300f, 32f));
			treeDetailState.alignment = TextAlignmentOptions.MidlineRight;
			treeDetailNote = DetailLine(image.transform, -78f, num, 30f);
			TMP_Text DetailLine(Transform parent, float y, float lineWidth, float height)
			{
				TMP_Text tMP_Text = Label(parent, "", Vector2.zero, Vector2.zero, 21f);
				Place(tMP_Text.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(94f, y), new Vector2(lineWidth, height));
				tMP_Text.alignment = TextAlignmentOptions.MidlineLeft;
				tMP_Text.color = Muted;
				tMP_Text.richText = true;
				tMP_Text.textWrappingMode = TextWrappingModes.NoWrap;
				tMP_Text.overflowMode = TextOverflowModes.Ellipsis;
				return tMP_Text;
			}
		}

		private TreeStatus StatusOf(HaystackDirector director, ShopProgressionGraph.Node node, out long cost)
		{
			cost = 0L;
			switch (node.Kind)
			{
			case ShopProgressionGraph.NodeKind.Item:
				if (!director.FactoryItemUnlocked(node.Tool))
				{
					return TreeStatus.Locked;
				}
				if (director.MachinePurchaseLimitReached(node.Tool))
				{
					return TreeStatus.AtLimit;
				}
				cost = director.ShopOrderPrice(node.Tool, ShopQuantity(node.Index));
				if (cost > director.CrewCash)
				{
					return TreeStatus.TooExpensive;
				}
				return TreeStatus.Available;
			case ShopProgressionGraph.NodeKind.Upgrade:
				if (!director.TerminalUpgradeUnlocked(node.Index))
				{
					return TreeStatus.Locked;
				}
				if (director.TerminalUpgradeLevel(node.Index) >= director.TerminalUpgradeMaximum(node.Index))
				{
					return TreeStatus.Maxed;
				}
				cost = director.TerminalUpgradePrice(node.Index);
				if (cost > director.CrewCash)
				{
					return TreeStatus.TooExpensive;
				}
				return TreeStatus.Available;
			default:
				if (director.FactoryItemPurchased(node.Tool))
				{
					return TreeStatus.Owned;
				}
				if (!director.FactoryItemUnlocked(node.Tool))
				{
					return TreeStatus.Locked;
				}
				return TreeStatus.Available;
			}
		}

		private static bool IsOwned(HaystackDirector director, ShopProgressionGraph.Node node, TreeStatus status)
		{
			if (status != TreeStatus.Maxed && status != TreeStatus.Owned)
			{
				if (node.Kind == ShopProgressionGraph.NodeKind.Item)
				{
					return director.FactoryItemPurchased(node.Tool);
				}
				return false;
			}
			return true;
		}

		private string TreeTitle(ShopProgressionGraph.Node node, bool full = false)
		{
			if (node.Kind != ShopProgressionGraph.NodeKind.Upgrade)
			{
				return GameLocalization.Text(HayToolNames.DisplayName(node.Tool));
			}
			return GameLocalization.Text((full || node.Tool == HayTool.None) ? CategoryName(node.Index) : StatUpgradeCatalog.ShortTitle(node.Index));
		}

		private bool EdgeMet(HaystackDirector director, ShopProgressionGraph.Edge edge)
		{
			if (RoyaleEconomy.UnlocksEverything)
			{
				return true;
			}
			ShopProgressionGraph.Node node = treeGraph.Nodes[edge.From];
			ShopProgressionGraph.Node node2 = treeGraph.Nodes[edge.To];
			if (node.Kind == ShopProgressionGraph.NodeKind.Upgrade)
			{
				return director.ToolGateLevels(StatUpgradeCatalog.Owner(node.Index)) >= Mathf.Max(1, edge.RequiredLevel);
			}
			if (node2.Kind == ShopProgressionGraph.NodeKind.Upgrade)
			{
				return director.TerminalUpgradeUnlocked(node2.Index);
			}
			bool flag = director.FactoryItemPurchased(node.Tool);
			if (edge.CountGate != HayTool.None)
			{
				if (flag)
				{
					return director.MachinesEverOwned(edge.CountGate) >= 1;
				}
				return false;
			}
			return flag;
		}

		private long TreeStateStamp(HaystackDirector director)
		{
			long num = (long)treeHovered * 131L + treeFocus;
			for (int i = 0; i < UpgradeCategoryCount; i++)
			{
				num = num * 7 + director.TerminalUpgradeLevel(i);
			}
			return num;
		}

		private void RefreshTree(HaystackDirector director)
		{
			if (treeGraph == null)
			{
				return;
			}
			int num = ((treeHovered >= 0) ? treeHovered : treeFocus);
			treeStatuses.Clear();
			treeCosts.Clear();
			foreach (ShopProgressionGraph.Node node in treeGraph.Nodes)
			{
				treeStatuses.Add(StatusOf(director, node, out var cost));
				treeCosts.Add(cost);
			}
			for (int i = 0; i < treeCards.Count; i++)
			{
				RefreshTreeCard(director, i, num);
			}
			RefreshTreeLinks(director, num);
			foreach (TreeHeading treeHeading in treeHeadings)
			{
				int num2 = 0;
				int num3 = 0;
				int num4 = 0;
				int num5 = 0;
				for (int j = 0; j < treeGraph.Nodes.Count; j++)
				{
					if (treeGraph.Nodes[j].Band == treeHeading.Band)
					{
						num2++;
						if (treeStatuses[j] != TreeStatus.Locked)
						{
							num3++;
						}
					}
				}
				for (int k = 0; k < UpgradeCategoryCount; k++)
				{
					if (TreeBandOf(k) == treeHeading.Band)
					{
						num5 += director.TerminalUpgradeMaximum(k);
						num4 += Mathf.Min(director.TerminalUpgradeLevel(k), director.TerminalUpgradeMaximum(k));
					}
				}
				string text = GameLocalization.Text("Unlocked") + "  " + num3 + " / " + num2;
				if (num5 > 0)
				{
					text = GameLocalization.Format("Upgrades {0} / {1} levels", num4, num5) + "    " + text;
				}
				SetText(treeHeading.Count, text);
			}
			RefreshTreeDetails(director, (num >= 0) ? num : TreeEntry(director));
		}

		private void RefreshTreeCard(HaystackDirector director, int n, int highlight)
		{
			ShopProgressionGraph.Node node = treeGraph.Nodes[n];
			TreeCard treeCard = treeCards[n];
			TreeStatus treeStatus = treeStatuses[n];
			long num = treeCosts[n];
			bool flag = treeStatus == TreeStatus.Locked;
			bool flag2 = IsOwned(director, node, treeStatus);
			SetText(treeCard.Title, TreeTitle(node));
			string text = string.Empty;
			string value;
			Color color;
			switch (node.Kind)
			{
			case ShopProgressionGraph.NodeKind.Item:
			{
				bool flag3 = !flag && treeStatus != TreeStatus.AtLimit && director.NeedleStackFreePurchase(node.Tool);
				value = (flag ? GameLocalization.Text("Locked") : ((treeStatus == TreeStatus.AtLimit) ? GameLocalization.Text("Limit reached") : ((flag3 && num == 0L) ? GameLocalization.Text("Buy · Free") : EconomyDisplay.MoneyText("Buy · ${0:N0}", num))));
				color = ((flag || treeStatus == TreeStatus.AtLimit) ? Muted : ((treeStatus == TreeStatus.Available) ? Color.white : Warning));
				if (flag)
				{
					text = director.FactoryUnlockHint(node.Tool);
				}
				else if (flag3 && treeCard.Stepper == null)
				{
					text = GameLocalization.Text("Your first one is free.");
				}
				break;
			}
			case ShopProgressionGraph.NodeKind.Upgrade:
				value = (flag ? GameLocalization.Text("Locked") : ((treeStatus == TreeStatus.Maxed) ? GameLocalization.Text("Max level") : EconomyDisplay.MoneyText("Upgrade · ${0:N0}", num)));
				color = ((flag || treeStatus == TreeStatus.Maxed) ? Muted : ((treeStatus == TreeStatus.Available) ? Color.white : Warning));
				if (flag)
				{
					text = director.TerminalUpgradeUnlockHint(node.Index);
				}
				treeCard.Levels.SetLevel(director.TerminalUpgradeLevel(node.Index), director.TerminalUpgradeMaximum(node.Index));
				if (treeCard.Levels.gameObject.activeSelf == flag)
				{
					treeCard.Levels.gameObject.SetActive(!flag);
				}
				break;
			default:
				value = GameLocalization.Text(flag2 ? "Purchased" : (flag ? "Locked" : "Available"));
				color = (flag2 ? GoodColor : Muted);
				text = (flag2 ? string.Empty : (flag ? director.FactoryUnlockHint(node.Tool) : GameLocalization.Text("Buy it at the market.")));
				break;
			}
			SetText(treeCard.Price, value);
			ProductionCanvasView.SetSelectedFill(treeCard.Button, treeCard.Price, selected: false);
			if (treeCard.Price.color != color)
			{
				treeCard.Price.color = color;
			}
			if (treeCard.ButtonEdge == null)
			{
				treeCard.Button.transform.Find("Reference Border Overlay")?.TryGetComponent<Image>(out treeCard.ButtonEdge);
			}
			if (treeCard.ButtonArt == null)
			{
				treeCard.Button.transform.Find("Settings Border Art")?.TryGetComponent<Image>(out treeCard.ButtonArt);
			}
			Color color2 = (flag ? LockedButtonEdge : Color.white);
			if (treeCard.ButtonEdge != null && treeCard.ButtonEdge.color != color2)
			{
				treeCard.ButtonEdge.color = color2;
			}
			if (treeCard.ButtonArt != null && treeCard.ButtonArt.color != color2)
			{
				treeCard.ButtonArt.color = color2;
			}
			SetText(treeCard.Status, text);
			if (treeCard.Status.gameObject.activeSelf != text.Length > 0)
			{
				treeCard.Status.gameObject.SetActive(text.Length > 0);
			}
			if (treeCard.Stepper != null)
			{
				bool flag4 = !flag && treeStatus != TreeStatus.AtLimit;
				if (treeCard.Stepper.activeSelf != flag4)
				{
					treeCard.Stepper.SetActive(flag4);
				}
				int num2 = ShopQuantity(node.Index);
				SetText(treeCard.Quantity, num2.ToString(CultureInfo.InvariantCulture));
				StepperEnabled(treeCard.Minus, num2 > 1);
				StepperEnabled(treeCard.Plus, num2 < 50);
			}
			Color color3 = (flag ? new Color(1f, 1f, 1f, 0.3f) : (flag2 ? GoodColor : ((treeStatus == TreeStatus.TooExpensive) ? Warning : AccentColor)));
			if (treeCard.Accent.color != color3)
			{
				treeCard.Accent.color = color3;
			}
			Color color4 = (flag ? CardFillLocked : CardFill);
			if (treeCard.Card.color != color4)
			{
				treeCard.Card.color = color4;
			}
			if (treeCard.Lock.activeSelf != flag)
			{
				treeCard.Lock.SetActive(flag);
			}
			Color color5 = new Color(1f, 1f, 1f, flag ? 0.45f : 1f);
			if (treeCard.Icon.color != color5)
			{
				treeCard.Icon.color = color5;
			}
			Color color6 = (flag ? new Color(1f, 1f, 1f, 0.72f) : Color.white);
			if (treeCard.Title.color != color6)
			{
				treeCard.Title.color = color6;
			}
			if (treeCard.Fresh != null)
			{
				bool flag5 = !RoyaleEconomy.UnlocksEverything && !flag && !director.FactoryItemPurchased(node.Tool) && FactoryProgression.Requirements(node.Tool) != 0L && !SeenNew(node.Tool);
				if (flag5 && n == treeHovered)
				{
					MarkSeenNew(node.Tool);
					flag5 = false;
				}
				if (treeCard.Fresh.activeSelf != flag5)
				{
					treeCard.Fresh.SetActive(flag5);
				}
			}
			if (!treeCard.Flashing)
			{
				bool flag6 = highlight >= 0 && highlight != n && (treeGraph.Nodes[highlight].Parents.Contains(n) || treeGraph.Nodes[highlight].Children.Contains(n));
				Color color7 = ((n == highlight) ? new Color(1f, 1f, 1f, 0.75f) : (flag6 ? new Color(1f, 1f, 1f, 0.5f) : (flag2 ? new Color(GoodColor.r, GoodColor.g, GoodColor.b, 0.45f) : CardBorder)));
				if (treeCard.Border.color != color7)
				{
					treeCard.Border.color = color7;
				}
			}
		}

		private void RefreshTreeLinks(HaystackDirector director, int highlight)
		{
			if (treeLinks == null)
			{
				return;
			}
			treeLinkBuffer.Clear();
			long num = 17L;
			for (int i = 0; i < 3; i++)
			{
				foreach (ShopProgressionGraph.Edge edge in treeGraph.Edges)
				{
					bool flag = EdgeMet(director, edge);
					bool flag2 = highlight >= 0 && (edge.From == highlight || edge.To == highlight);
					if ((flag2 ? 2 : (flag ? 1 : 0)) == i)
					{
						num = num * 31 + (flag ? 1 : 0) + (flag2 ? 2 : 0) + edge.To * 4;
						treeGraph.Route(edge, out var from, out var trunkTop, out var _, out var to);
						Color color = (flag ? new Color(GoodColor.r, GoodColor.g, GoodColor.b, flag2 ? 0.9f : 0.35f) : new Color(1f, 1f, 1f, flag2 ? 0.7f : 0.12f));
						treeLinkBuffer.Add(new ProgressionTreeLinks.Link
						{
							From = new Vector2(from.x, 0f - from.y),
							To = new Vector2(to.x, 0f - to.y),
							TrunkX = trunkTop.x,
							Color = color,
							Width = (flag2 ? 3f : 2f)
						});
					}
				}
			}
			if (num != treeLinkState)
			{
				treeLinkState = num;
				treeLinks.SetLinks(treeLinkBuffer);
			}
		}

		private void RefreshTreeDetails(HaystackDirector director, int n)
		{
			if (treeDetailTitle == null)
			{
				return;
			}
			if (n < 0 || n >= treeCards.Count)
			{
				SetText(treeDetailTitle, string.Empty);
				SetText(treeDetailState, string.Empty);
				SetText(treeDetailNote, string.Empty);
				treeDetailIcon.enabled = false;
				treeDetailLock.SetActive(value: false);
				return;
			}
			ShopProgressionGraph.Node node = treeGraph.Nodes[n];
			TreeStatus treeStatus = ((n < treeStatuses.Count) ? treeStatuses[n] : StatusOf(director, node, out var _));
			bool flag = treeStatus == TreeStatus.Locked;
			bool flag2 = IsOwned(director, node, treeStatus);
			Image icon = treeCards[n].Icon;
			treeDetailIcon.enabled = true;
			if (treeDetailIcon.sprite != icon.sprite)
			{
				treeDetailIcon.sprite = icon.sprite;
			}
			if (treeDetailIcon.material != icon.material)
			{
				treeDetailIcon.material = icon.material;
			}
			treeDetailIcon.color = icon.color;
			if (treeDetailLock.activeSelf != flag)
			{
				treeDetailLock.SetActive(flag);
			}
			string value;
			Color color;
			switch (treeStatus)
			{
			case TreeStatus.Locked:
				value = GameLocalization.Text("Locked");
				color = LockTint;
				break;
			case TreeStatus.Maxed:
				value = GameLocalization.Text("Max level");
				color = GoodColor;
				break;
			case TreeStatus.AtLimit:
				value = GameLocalization.Text("Limit reached");
				color = Muted;
				break;
			case TreeStatus.TooExpensive:
				value = GameLocalization.Text("Too expensive");
				color = Warning;
				break;
			default:
				value = GameLocalization.Text(flag2 ? "Purchased" : "Available");
				color = (flag2 ? GoodColor : AccentColor);
				break;
			}
			if (node.Kind == ShopProgressionGraph.NodeKind.Item && !flag && treeStatus != TreeStatus.AtLimit && director.NeedleStackFreePurchase(node.Tool))
			{
				value = GameLocalization.Text("Your first one is free.");
				color = AccentColor;
			}
			SetText(treeDetailState, value);
			if (treeDetailState.color != color)
			{
				treeDetailState.color = color;
			}
			string text = node.Kind switch
			{
				ShopProgressionGraph.NodeKind.Item => GameLocalization.Text(FactoryCatalog.Description(node.Tool)), 
				ShopProgressionGraph.NodeKind.Upgrade => UpgradeEffectText(director, node.Index).Replace("\n", "  ·  "), 
				_ => (flag2 | flag) ? string.Empty : GameLocalization.Text("Buy it at the market."), 
			};
			SetText(treeDetailTitle, "<size=124%><color=#FFFFFF>" + TreeTitle(node, full: true) + "</color></size>" + ((text.Length > 0) ? ("    " + text) : string.Empty));
			SetText(treeDetailNote, flag ? ("<color=#C9CED3>" + TreeRequirementText(director, node) + "</color>") : (RoyaleEconomy.UnlocksEverything ? string.Empty : TreeUnlocksText(n)));
		}

		private string TreeRequirementText(HaystackDirector director, ShopProgressionGraph.Node node)
		{
			if (node.Kind == ShopProgressionGraph.NodeKind.Upgrade)
			{
				return director.TerminalUpgradeUnlockHint(node.Index);
			}
			return LockedRequirementText(director, node.Tool);
		}

		private string TreeUnlocksText(int n)
		{
			text.Clear();
			foreach (ShopProgressionGraph.Edge edge in treeGraph.Edges)
			{
				if (edge.From == n)
				{
					if (text.Length > 0)
					{
						text.Append(", ");
					}
					text.Append(TreeTitle(treeGraph.Nodes[edge.To], full: true));
					if (edge.RequiredLevel > 0)
					{
						text.Append(" (").Append(GameLocalization.Format("Level {0}", edge.RequiredLevel)).Append(')');
					}
				}
			}
			if (text.Length == 0)
			{
				return string.Empty;
			}
			return GameLocalization.Format("Unlocks: {0}", "<color=#FFFFFF>" + text?.ToString() + "</color>");
		}

		private void OnTreeHover(int n, bool entered)
		{
			if (entered)
			{
				treeHovered = n;
			}
			else if (treeHovered == n)
			{
				treeHovered = -1;
			}
		}

		private void TreeClick(int n)
		{
			HaystackDirector director = Director;
			if (treeGraph == null || director == null || n < 0 || n >= treeCards.Count)
			{
				return;
			}
			ShopProgressionGraph.Node node = treeGraph.Nodes[n];
			TreeCard treeCard = treeCards[n];
			treeClicked = n;
			treeFocus = n;
			TreeStatus treeStatus = StatusOf(director, node, out var _);
			if (node.Kind == ShopProgressionGraph.NodeKind.MarketTool || (treeStatus != TreeStatus.Available && treeStatus != TreeStatus.TooExpensive))
			{
				treeCard.DeniedAt = Time.unscaledTime;
				GameplayEventSfx.PlayUiDenied();
				return;
			}
			Buy(node.Index, node.Kind == ShopProgressionGraph.NodeKind.Item);
			if (pressedAt[node.Index] == Time.unscaledTime)
			{
				treeCard.PressedAt = Time.unscaledTime;
			}
		}

		private void TreeDenied(int index)
		{
			GameplayEventSfx.PlayUiDenied();
			if (treeGraph == null)
			{
				return;
			}
			int num = ((treeClicked >= 0 && treeGraph.Nodes[treeClicked].Index == index) ? treeClicked : (-1));
			ShopProgressionGraph.NodeKind nodeKind = ((treeClicked >= 0) ? treeGraph.Nodes[treeClicked].Kind : ShopProgressionGraph.NodeKind.Item);
			int num2 = 0;
			while (num < 0 && num2 < treeGraph.Nodes.Count)
			{
				if (treeGraph.Nodes[num2].Kind == nodeKind && treeGraph.Nodes[num2].Index == index)
				{
					num = num2;
				}
				num2++;
			}
			if (num >= 0)
			{
				treeCards[num].DeniedAt = Time.unscaledTime;
			}
		}

		private void TreePurchaseConfirmed()
		{
			if (treeClicked >= 0 && treeClicked < treeCards.Count)
			{
				treeCards[treeClicked].ConfirmedAt = Time.unscaledTime;
			}
		}

		private int TreeEntry(HaystackDirector director)
		{
			if (treeGraph == null || director == null)
			{
				return -1;
			}
			int num = -1;
			foreach (int item in treeReadingOrder)
			{
				TreeStatus treeStatus = StatusOf(director, treeGraph.Nodes[item], out var _);
				if (treeGraph.Nodes[item].Kind != ShopProgressionGraph.NodeKind.MarketTool && treeStatus == TreeStatus.Available)
				{
					return item;
				}
				if (num < 0 && treeStatus != TreeStatus.Locked)
				{
					num = item;
				}
			}
			if (num < 0)
			{
				if (treeReadingOrder.Count <= 0)
				{
					return -1;
				}
				return treeReadingOrder[0];
			}
			return num;
		}

		private void FocusTreeEntry()
		{
			int num = ((treeFocus >= 0) ? treeFocus : TreeEntry(Director));
			if (num >= 0)
			{
				Focus(treeCards[num].Button.gameObject);
			}
			else if (shopTab != null)
			{
				Focus(shopTab.gameObject);
			}
		}

		private bool TryGetTreeTutorialPurchase(out RectTransform button, out string itemName, out bool affordable)
		{
			button = null;
			itemName = null;
			affordable = false;
			HaystackDirector director = Director;
			if (treeGraph == null || director == null)
			{
				return false;
			}
			int num = -1;
			int num2 = int.MaxValue;
			foreach (int item in treeReadingOrder)
			{
				ShopProgressionGraph.Node node = treeGraph.Nodes[item];
				if (node.Kind != ShopProgressionGraph.NodeKind.Item)
				{
					continue;
				}
				TreeStatus treeStatus = StatusOf(director, node, out var _);
				if (treeStatus == TreeStatus.Available || treeStatus == TreeStatus.TooExpensive)
				{
					int num3 = (int)Math.Min(2147483647L, director.ShopOrderPrice(node.Tool, 1));
					if (num3 < num2)
					{
						num = item;
						num2 = num3;
					}
				}
			}
			if (num < 0)
			{
				return false;
			}
			button = (RectTransform)treeCards[num].Button.transform;
			itemName = GameLocalization.Text(HayToolNames.DisplayName(treeGraph.Nodes[num].Tool));
			affordable = num2 <= director.CrewCash;
			return true;
		}

		private void WireTreeNavigation()
		{
			if (treeGraph != null)
			{
				Button button = ((upgradesTab != null) ? upgradesTab.GetComponent<Button>() : null);
				Button button2 = ((shopTab != null) ? shopTab.GetComponent<Button>() : null);
				int num = ((treeFocus >= 0) ? treeFocus : TreeEntry(Director));
				Selectable down = ((num >= 0) ? treeCards[num].Button : null);
				Button button3 = ((viewToggle != null) ? viewToggle.GetComponent<Button>() : null);
				if (button != null)
				{
					button.navigation = Explicit(null, down, button2, button3);
				}
				if (button2 != null)
				{
					button2.navigation = Explicit(null, down, null, button);
				}
				Button button4 = ((hideMaxedToggle != null) ? hideMaxedToggle.GetComponent<Button>() : null);
				if (button3 != null)
				{
					button3.navigation = Explicit(null, down, (button4 != null) ? button4 : button, null);
				}
				if (button4 != null)
				{
					button4.navigation = Explicit(null, down, null, button3);
				}
				Selectable selectable = ((button2 != null) ? button2 : ((button != null) ? button : ((button3 != null) ? button3 : button4)));
				for (int i = 0; i < treeCards.Count; i++)
				{
					treeCards[i].Button.navigation = Explicit(TreeNeighbour(i, Vector2.up) ?? selectable, TreeNeighbour(i, Vector2.down), TreeNeighbour(i, Vector2.left), TreeNeighbour(i, Vector2.right));
				}
			}
		}

		private Selectable TreeNeighbour(int from, Vector2 direction)
		{
			Vector2 rhs = new Vector2(direction.x, 0f - direction.y);
			Vector2 centre = treeCards[from].Centre;
			ShopProgressionGraph.Node node = treeGraph.Nodes[from];
			int num = -1;
			float num2 = float.MaxValue;
			for (int i = 0; i < treeCards.Count; i++)
			{
				if (i == from)
				{
					continue;
				}
				Vector2 lhs = treeCards[i].Centre - centre;
				float num3 = Vector2.Dot(lhs, rhs);
				if (!(num3 <= 1f))
				{
					float num4 = Mathf.Abs(lhs.x * rhs.y - lhs.y * rhs.x);
					float num5 = num3 + num4 * 2.5f;
					if ((rhs.x > 0f && node.Children.Contains(i)) || (rhs.x < 0f && node.Parents.Contains(i)))
					{
						num5 *= 0.5f;
					}
					if (num5 < num2)
					{
						num2 = num5;
						num = i;
					}
				}
			}
			if (num < 0)
			{
				return null;
			}
			return treeCards[num].Button;
		}

		private void PanTree(Vector2 stick, float deltaTime)
		{
			if (!(treeView == null) && !(stick.sqrMagnitude < 0.04f))
			{
				treeView.Pan(-stick * (900f * Mathf.Min(deltaTime, 0.1f)));
			}
		}

		private static bool PointerDriven()
		{
			Mouse current = Mouse.current;
			if (current != null)
			{
				if (!current.leftButton.isPressed)
				{
					return current.leftButton.wasReleasedThisFrame;
				}
				return true;
			}
			return false;
		}

		private void TickTree()
		{
			if (treeGraph == null)
			{
				return;
			}
			float unscaledTime = Time.unscaledTime;
			EventSystem current = EventSystem.current;
			GameObject gameObject = ((current != null) ? current.currentSelectedGameObject : null);
			int num = ((gameObject != null && treeControls.TryGetValue(gameObject, out var value)) ? value : (-1));
			if (num != treeSelectedSeen)
			{
				treeSelectedSeen = num;
				if (num >= 0)
				{
					treeFocus = num;
					if (!PointerDriven() && treeView != null)
					{
						treeView.Reveal(TreeCardArea(num), instant: false);
					}
				}
			}
			foreach (TreeCard treeCard in treeCards)
			{
				float num2 = unscaledTime - treeCard.DeniedAt;
				treeCard.Price.rectTransform.anchoredPosition = new Vector2((num2 < 0.3f) ? (Mathf.Sin(num2 * 95f) * 7f * (1f - num2 / 0.3f)) : 0f, 0f);
				float num3 = (unscaledTime - treeCard.PressedAt) / 0.45f;
				RectTransform rectTransform = (RectTransform)treeCard.Button.transform;
				if (num3 < 1f)
				{
					float num4 = Mathf.Exp(-5f * num3) * Mathf.Cos(MathF.PI * 3f * num3);
					rectTransform.localScale = Vector3.one * (1f - 0.08f * num4);
					rectTransform.anchoredPosition = TreeButtonPosition + new Vector2(0f, -5f * num4);
				}
				else if (rectTransform.localScale != Vector3.one)
				{
					rectTransform.localScale = Vector3.one;
					rectTransform.anchoredPosition = TreeButtonPosition;
				}
				float num5 = (unscaledTime - treeCard.ConfirmedAt) / 0.6f;
				RectTransform rectTransform2 = treeCard.Card.rectTransform;
				if (num5 < 1f)
				{
					treeCard.Flashing = true;
					rectTransform2.anchoredPosition = new Vector2(10f * Mathf.Sin(num5 * MathF.PI) * (1f - num5), 0f);
					treeCard.Border.color = Color.Lerp(GoodColor, CardBorder, num5 * num5);
				}
				else if (treeCard.Flashing)
				{
					treeCard.Flashing = false;
					rectTransform2.anchoredPosition = Vector2.zero;
					shownState = long.MinValue;
				}
			}
		}

		public void OpenPerks(PhysicsPlayerController player, NeedleCollectionBoard board)
		{
			if (!(player == null) && player.IsOwner && player.IsSpawned && !(board?.Director == null) && board.Director.IsFreePlay)
			{
				if (Active != null && Active != this)
				{
					Active.Close();
				}
				if (!perks && canvas != null)
				{
					UnityEngine.Object.Destroy(canvas);
					canvas = null;
				}
				perks = true;
				shop = false;
				handsOnly = false;
				perkBoard = board;
				owner = player;
				TakePrewarmedPage();
				if (!(canvas == null) || Build())
				{
					Active = this;
					orderingDirty = true;
					Refresh();
					canvas.SetActive(value: true);
					owner.SetMenuInputMode(active: true);
					SelectFirstAvailable();
				}
			}
		}

		internal bool TryGetTutorialPurchase(out RectTransform button, out string itemName, out bool affordable, out RectTransform unlocks)
		{
			button = null;
			itemName = null;
			affordable = false;
			unlocks = null;
			if (!TutorialShopTabOpen || Director == null)
			{
				return false;
			}
			if (TreeView)
			{
				return TryGetTreeTutorialPurchase(out button, out itemName, out affordable);
			}
			int num = -1;
			for (int i = 0; i < CategoryCount; i++)
			{
				if (!(buttons[i] == null) && !(rowRoots[i] == null) && rowRoots[i].gameObject.activeInHierarchy && buttons[i].interactable && (num < 0 || displayOrder[i] < displayOrder[num]))
				{
					num = i;
				}
			}
			if (num < 0)
			{
				return false;
			}
			button = (RectTransform)buttons[num].transform;
			itemName = GameLocalization.Text(HayToolNames.DisplayName(FactoryCatalog.Items[num]));
			affordable = Director.ShopOrderPrice(FactoryCatalog.Items[num], 1) <= Director.CrewCash;
			if (notes[num] != null && notes[num].gameObject.activeInHierarchy)
			{
				unlocks = TextBounds(notes[num]);
			}
			return true;
		}

		private static RectTransform TextBounds(TMP_Text label)
		{
			RectTransform rectTransform = label.transform.Find("Text bounds") as RectTransform;
			if (rectTransform == null)
			{
				rectTransform = (RectTransform)new GameObject("Text bounds", typeof(RectTransform)).transform;
				rectTransform.SetParent(label.transform, worldPositionStays: false);
			}
			Bounds textBounds = label.textBounds;
			RectTransform rectTransform2 = rectTransform;
			Vector2 anchorMin = (rectTransform.anchorMax = label.rectTransform.pivot);
			rectTransform2.anchorMin = anchorMin;
			rectTransform.pivot = new Vector2(0.5f, 0.5f);
			rectTransform.anchoredPosition = textBounds.center;
			rectTransform.sizeDelta = textBounds.size;
			return rectTransform;
		}

		public static string CategoryName(int index)
		{
			return StatUpgradeCatalog.Name(index);
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Active = null;
			PreviewDemoLayoutForTesting = false;
		}

		public void Open(PhysicsPlayerController player, CrewUpgradeTerminal station, bool remote = false)
		{
			if (player == null || !player.IsOwner || !player.IsSpawned)
			{
				return;
			}
			if (Active != null && Active != this)
			{
				Active.Close();
			}
			if (perks && canvas != null)
			{
				UnityEngine.Object.Destroy(canvas);
				canvas = null;
			}
			perks = false;
			perkBoard = null;
			bool flag = station.Director?.IsImpossible ?? false;
			if (handsOnly != flag && canvas != null)
			{
				UnityEngine.Object.Destroy(canvas);
				canvas = null;
			}
			handsOnly = flag;
			bool tabViewChosen = TabViewChosen;
			if (tabView != tabViewChosen && canvas != null)
			{
				UnityEngine.Object.Destroy(canvas);
				canvas = null;
			}
			tabView = tabViewChosen;
			bool flag2 = TreeOnly || !handsOnly;
			if (shop != flag2 && canvas != null)
			{
				UnityEngine.Object.Destroy(canvas);
				canvas = null;
			}
			shop = flag2;
			owner = player;
			terminal = station;
			this.remote = remote;
			bool flag3 = TakePrewarmedPage();
			if (!(canvas == null) || Build())
			{
				if (flag3)
				{
					PlacePreparedTree();
				}
				Active = this;
				orderingDirty = true;
				Refresh();
				canvas.SetActive(value: true);
				owner.SetMenuInputMode(active: true);
				TickPhoneMovement();
				AuthoredClipSfx.PlayLocal(AuthoredClipSfx.Pick(AuthoredClipSfx.Bank("Audio/Feedback", "OnlineShopOpen")), 0.8f);
				Canvas.ForceUpdateCanvases();
				CanvasDesignFrame[] componentsInChildren = canvas.GetComponentsInChildren<CanvasDesignFrame>();
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].RefreshLayout();
				}
				SkinBordersNow();
				SelectFirstAvailable();
			}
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
			EndPhoneMovement();
			if (owner != null && owner.IsOwner)
			{
				owner.SetMenuInputMode(active: false);
			}
			owner = null;
		}

		public void CycleTab(int step)
		{
			if (!perks && step != 0 && !handsOnly && !TreeOnly)
			{
				GameplayEventSfx.PlayUiPressed();
				SwitchTab(!shop);
			}
		}

		private void SwitchTab(bool showShop)
		{
			if (shop != showShop && (!showShop || !handsOnly))
			{
				shop = showShop;
				if (Rebuild())
				{
					FocusOrFirst(showShop ? shopTab : upgradesTab);
				}
			}
		}

		private void SwitchView()
		{
			if (OffersViewToggle)
			{
				tabView = !tabView;
				global::RecoveryPrefs.SetInt("shop-view-tabs", tabView ? 1 : 0);
				global::RecoveryPrefs.Save();
				shop = true;
				if (Rebuild())
				{
					FocusOrFirst(viewToggle);
				}
			}
		}

		private void SwitchHideMaxed()
		{
			if (OffersHideMaxed)
			{
				global::RecoveryPrefs.SetInt("shop-hide-maxed", (!HideMaxedChosen) ? 1 : 0);
				global::RecoveryPrefs.Save();
				if (Rebuild())
				{
					FocusOrFirst(hideMaxedToggle);
				}
			}
		}

		private bool Rebuild()
		{
			canvas.SetActive(value: false);
			UnityEngine.Object.Destroy(canvas);
			canvas = null;
			if (!Build())
			{
				Close();
				return false;
			}
			orderingDirty = true;
			Refresh();
			canvas.SetActive(value: true);
			Canvas.ForceUpdateCanvases();
			CanvasDesignFrame[] componentsInChildren = canvas.GetComponentsInChildren<CanvasDesignFrame>();
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].RefreshLayout();
			}
			SkinBordersNow();
			return true;
		}

		private void FocusOrFirst(RectTransform target)
		{
			if (target != null)
			{
				Focus(target.gameObject);
			}
			else
			{
				SelectFirstAvailable();
			}
		}

		private static void Focus(GameObject target)
		{
			EventSystem current = EventSystem.current;
			if (!(current == null) && !(target == null))
			{
				Mouse current2 = Mouse.current;
				if (current2 != null && (current2.leftButton.wasReleasedThisFrame || current2.leftButton.isPressed))
				{
					current.SetSelectedGameObject(target, new PointerEventData(current));
				}
				else
				{
					current.SetSelectedGameObject(target);
				}
			}
		}

		private void SelectFirstAvailable()
		{
			Canvas.ForceUpdateCanvases();
			CanvasDesignFrame[] componentsInChildren = canvas.GetComponentsInChildren<CanvasDesignFrame>();
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].RefreshLayout();
			}
			if (TreeView)
			{
				FocusTreeEntry();
				return;
			}
			int num = -1;
			for (int j = 0; j < CategoryCount; j++)
			{
				if (buttons[j] != null && buttons[j].gameObject.activeInHierarchy && buttons[j].interactable && (num < 0 || displayOrder[j] < displayOrder[num]))
				{
					num = j;
				}
			}
			if (num >= 0)
			{
				Focus(buttons[num].gameObject);
			}
			else if (upgradesTab != null)
			{
				Focus((shop ? shopTab : upgradesTab).gameObject);
			}
		}

		private void OnDestroy()
		{
			Close();
			if (canvas != null)
			{
				UnityEngine.Object.Destroy(canvas);
			}
			foreach (Sprite value in upgradeIconCrops.Values)
			{
				if (value != null)
				{
					UnityEngine.Object.Destroy(value);
				}
			}
		}

		private Sprite SnapshotUpgradeIcon(string name)
		{
			if (upgradeIconCrops.TryGetValue(name, out var value))
			{
				return value;
			}
			Sprite sprite = global::RecoveryArt.LoadSprite("NeedleInAHaystack/ToolIcons/" + name);
			if (sprite == null)
			{
				return null;
			}
			Rect rect = name switch
			{
				"Backpack" => new Rect(68f, 47f, 133f, 153f), 
				"Drone" => new Rect(88f, 139f, 336f, 196f), 
				"RobotArm" => new Rect(122f, 97f, 282f, 306f), 
				"Shovel" => new Rect(16f, 89f, 468f, 308f), 
				"Pitchfork" => new Rect(2f, 160f, 502f, 171f), 
				"Vacuum" => new Rect(96f, 62f, 272f, 341f), 
				"Bucket" => new Rect(130f, 114f, 272f, 273f), 
				"Wheelbarrow" => new Rect(111f, 177f, 312f, 159f), 
				_ => sprite.rect, 
			};
			if (rect.xMax > (float)sprite.texture.width || rect.yMax > (float)sprite.texture.height)
			{
				rect = sprite.rect;
			}
			value = Sprite.Create(sprite.texture, rect, new Vector2(0.5f, 0.5f), sprite.pixelsPerUnit);
			value.name = name + " upgrade framing";
			upgradeIconCrops.Add(name, value);
			return value;
		}

		internal static Sprite ShopIcon(HayTool item)
		{
			Sprite sprite = global::RecoveryArt.LoadSprite("NeedleInAHaystack/ToolIcons/" + item);
			if (sprite != null)
			{
				return sprite;
			}
			return global::RecoveryArt.LoadSprite("NeedleInAHaystack/ToolIcons/" + item switch
			{
				HayTool.StorageSilo => HayTool.Hopper, 
				HayTool.LootLocker => HayTool.StorageSilo, 
				HayTool.OilPump => HayTool.WaterPump, 
				HayTool.Sprinkler => HayTool.PipeJunction, 
				HayTool.Bench => HayTool.Fence, 
				HayTool.Torch => HayTool.PowerPole, 
				HayTool.BlueprintShelf => HayTool.StorageSilo, 
				HayTool.IndustrialLight => HayTool.Torch, 
				HayTool.BeltLift => HayTool.Conveyor, 
				HayTool.RobotVacuum => HayTool.Vacuum, 
				HayTool.AutomationSwitch => HayTool.PowerPole, 
				HayTool.ConveyorTJunction => HayTool.Conveyor, 
				HayTool.Joiner => HayTool.Splitter, 
				_ => item, 
			});
		}

		private void Update()
		{
			if (Active != this || !IsLocalOpen)
			{
				return;
			}
			if (owner == null || !owner.IsSpawned || owner.IsCollapsed || Director == null || Director.IsVictory || Director.RescueActive || Director.IsPileResetting || ((remote && !perks) ? (!Director.IsHoldingPhoneOwner(owner)) : (Vector3.Distance(owner.transform.position, perks ? perkBoard.transform.position : terminal.transform.position) > 5.5f)))
			{
				Close();
				return;
			}
			TickPhoneMovement();
			Refresh();
			if (settingsStyle != null && canvas != null && (Time.unscaledTime < borderBurstUntil || Time.unscaledTime >= nextBorderPass))
			{
				nextBorderPass = Time.unscaledTime + 0.35f;
				settingsStyle.SkinMenuBorders(canvas.transform);
				SkinCashBox();
			}
		}

		private void SkinCashBox()
		{
			if (!(settingsStyle == null) && !(cashBox == null) && cashBox.TryGetComponent<Image>(out var component))
			{
				Vector2 size = cashBox.rect.size;
				if (!(size.x < 4f) && !(size.y < 4f) && !component.TryGetComponent<SettingsBorderArt>(out var _) && settingsStyle.SkinBorderArtBox(component, ProductionCanvasView.MenuBorderArtFor(size)))
				{
					cashBox.Find("Border")?.gameObject.SetActive(value: false);
				}
			}
		}

		private void SkinBordersNow()
		{
			if (!(settingsStyle == null) && !(canvas == null))
			{
				TMP_Text[] componentsInChildren = canvas.GetComponentsInChildren<TMP_Text>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					GameLocalization.Attach(componentsInChildren[i]);
				}
				settingsStyle.SkinMenuBorders(canvas.transform);
				SkinCashBox();
				nextBorderPass = Time.unscaledTime + 0.35f;
				borderBurstUntil = Time.unscaledTime + 0.5f;
				orderingDirty = true;
				Refresh();
			}
		}

		private void Buy(int category)
		{
			Buy(category, shop);
		}

		private void Buy(int category, bool shopItem)
		{
			if (Time.unscaledTime < nextClick || Director == null)
			{
				return;
			}
			nextClick = Time.unscaledTime + 0.12f;
			if (perks)
			{
				NotePurchaseSent(category);
				Director.ChooseNeedlePerkOwner(category);
				return;
			}
			HaystackDirector director = Director;
			if (shopItem)
			{
				HayTool tool = FactoryCatalog.Items[category];
				int quantity = ShopQuantity(category);
				if (director.ShopOrderPrice(tool, quantity) > director.CrewCash)
				{
					Denied(category);
					return;
				}
				NotePurchaseSent(category);
				director.BuyFactoryItemOwner(tool, quantity, remote);
				SetShopQuantity(category, 1);
				return;
			}
			int num = director.TerminalUpgradeLevel(category);
			int num2 = NextRequestedLevel(category, num, Time.unscaledTime);
			if (num2 < director.TerminalUpgradeMaximum(category))
			{
				if (num2 == num && director.TerminalUpgradePrice(category) > director.CrewCash)
				{
					Denied(category);
					return;
				}
				NotePurchaseSent(category);
				requestedLevel[category] = num2 + 1;
				requestedUntil[category] = Time.unscaledTime + 1.5f;
				director.BuyTerminalUpgradeOwner(category, num2, remote);
			}
		}

		internal int NextRequestedLevel(int category, int replicatedLevel, float now)
		{
			if (category < 0 || category >= requestedLevel.Length || !(now < requestedUntil[category]) || requestedLevel[category] <= replicatedLevel)
			{
				return replicatedLevel;
			}
			return requestedLevel[category];
		}

		public void Denied(int category)
		{
			if (TreeView)
			{
				TreeDenied(category);
			}
			else if (category >= 0 && category < CategoryCount)
			{
				deniedAt[category] = Time.unscaledTime;
				GameplayEventSfx.PlayUiDenied();
			}
		}
	}
}
