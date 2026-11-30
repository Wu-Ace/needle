using System;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class HayToolHotbarView : MonoBehaviour
	{
		private enum IconTransitionPhase : byte
		{
			None = 0,
			Out = 1,
			In = 2
		}

		private struct IconTransition
		{
			public IconTransitionPhase Phase;

			public float Elapsed;

			public Sprite PendingSprite;
		}

		private const int SlotCount = 7;

		private int visibleSlots = 3;

		private RectTransform stripRoot;

		private const float IconOutDuration = 0.11f;

		private const float IconInDuration = 0.17f;

		private const float IconTransitionScale = 0.82f;

		private const float HotbarVisualScale = 1.38f;

		private const float ItemNameMaximumFontSize = 9.5f;

		private const float ItemNameMinimumFontSize = 5.5f;

		private const string IconResourceRoot = "NeedleInAHaystack/ToolIcons/";

		private const string FrameResource = "HotbarFrames/HotbarIcon";

		private static readonly Color SlotBorderColor = new Color(0.71f, 0.72f, 0.7f, 0.62f);

		private static readonly Color SelectedBorderColor = new Color(1f, 1f, 1f, 0.96f);

		private static readonly Color NumberColor = new Color(0.96f, 0.97f, 0.94f, 0.72f);

		private static readonly Color NameColor = new Color(0.91f, 0.92f, 0.89f, 0.72f);

		private static readonly Color EmptyIconColor = new Color(1f, 1f, 1f, 0f);

		private static HayToolHotbarView active;

		private readonly HayTool[] tools = new HayTool[7];

		private readonly bool[] occupied = new bool[7];

		private readonly string[] controllerLabels = new string[3] { "D-PAD L", "D-PAD U", "D-PAD R" };

		private readonly Image[] slotCards = new Image[7];
		private readonly Image[] cleanSelectedLines = new Image[7];

		private readonly TMP_Text[] slotNumbers = new TMP_Text[7];

		private readonly Image[] slotPadGlyphs = new Image[7];

		private Image previousGlyph;

		private Image nextGlyph;

		private bool padPromptsShown;

		private bool padPromptsLive;

		private string padGlyphFamily;

		private int padPromptSlots;

		private readonly Image[] slotIcons = new Image[7];

		private readonly TMP_Text[] slotNames = new TMP_Text[7];

		private readonly RectTransform[] slotNameRects = new RectTransform[7];

		private readonly RectTransform[] slotRoots = new RectTransform[7];

		private readonly float[] slotLift = new float[7];

		private readonly IconTransition[] iconTransitions = new IconTransition[7];

		private readonly Dictionary<HayTool, Sprite> iconCache = new Dictionary<HayTool, Sprite>();

		private readonly int[] findVariantStages = new int[7];

		private readonly Sprite[] prizeIconCache = new Sprite[4];

		private CanvasGroup canvasGroup;

		private TMP_Text carryLoadLabel;

		private float nextCarryLabelAt;

		private int equippedSlot = -1;

		private bool shown;

		[NonSerialized] private bool built;

		private bool reducedMotion;

		private readonly int[] blueprintCounts = new int[7];

		private readonly byte[] needleTypes = new byte[7];

		private readonly Sprite[] needleIcons = new Sprite[NeedleTypeCatalog.Count];

		private readonly Sprite[] hayKindIcons = new Sprite[47];

		private float appliedHudScale = 1f;

		internal const string OverweightNoticeKey = "overweight";

		private const float OverweightIconSize = 18f;

		private static readonly Color OverweightColor = new Color(1f, 0.3f, 0.26f, 1f);

		private Image overweightIcon;

		private bool overweightNoticeCleared;

		private Sprite hayPieceIcon;

		public bool IsShown => shown;

		public int EquippedSlot => equippedSlot;

		public bool ReducedMotion => reducedMotion;

		public static HayToolHotbarView Ensure()
		{
			if (active != null)
			{
				return active;
			}
			active = UnityEngine.Object.FindFirstObjectByType<HayToolHotbarView>(FindObjectsInactive.Include);
			if (active != null)
			{
				return active;
			}
			active = new GameObject("Hay Tool Hotbar View", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup))
			{
				hideFlags = HideFlags.DontSave
			}.AddComponent<HayToolHotbarView>();
			return active;
		}

		public static void Show()
		{
			HayToolHotbarView hayToolHotbarView = Ensure();
			hayToolHotbarView.shown = true;
			hayToolHotbarView.RefreshVisibility();
		}

		public static void Hide()
		{
			if (!(active == null))
			{
				active.shown = false;
				active.RefreshVisibility();
			}
		}

		public void SetSnapshot(HayTool slot0, bool occupied0, HayTool slot1, bool occupied1, HayTool slot2, bool occupied2, int equippedSlotIndex)
		{
			HayTool hayTool = tools[0];
			HayTool hayTool2 = tools[1];
			HayTool hayTool3 = tools[2];
			bool hadOldItem = HasVisibleItem(hayTool, occupied[0]);
			bool hadOldItem2 = HasVisibleItem(hayTool2, occupied[1]);
			bool hadOldItem3 = HasVisibleItem(hayTool3, occupied[2]);
			tools[0] = slot0;
			tools[1] = slot1;
			tools[2] = slot2;
			occupied[0] = occupied0;
			occupied[1] = occupied1;
			occupied[2] = occupied2;
			equippedSlot = ((equippedSlotIndex >= 0 && equippedSlotIndex < 7) ? equippedSlotIndex : (-1));
			EnsureBuilt();
			RefreshSlots(refreshIcons: false);
			BeginIconTransitionIfChanged(0, hayTool, hadOldItem, tools[0], HasVisibleItem(tools[0], occupied[0]));
			BeginIconTransitionIfChanged(1, hayTool2, hadOldItem2, tools[1], HasVisibleItem(tools[1], occupied[1]));
			BeginIconTransitionIfChanged(2, hayTool3, hadOldItem3, tools[2], HasVisibleItem(tools[2], occupied[2]));
		}

		public void SetStateSnapshot(HayPlayerToolState state, int unlockedSlots)
		{
			EnsureBuilt();
			visibleSlots = Mathf.Clamp(unlockedSlots, 3, 7);
			stripRoot.sizeDelta = new Vector2((float)visibleSlots * 67f - 5f, 78f);
			equippedSlot = ((state.SelectedSlot < visibleSlots) ? state.SelectedSlot : (-1));
			for (int i = 0; i < 7; i++)
			{
				HayTool hayTool = tools[i];
				byte b = needleTypes[i];
				bool hadOldItem = HasVisibleItem(hayTool, occupied[i]);
				tools[i] = state.GetSlot(i);
				blueprintCounts[i] = state.GetBlueprintCount(i);
				needleTypes[i] = (byte)NeedleTypeCatalog.Known(NeedleTypeCatalog.Type(state.GetNeedlePresentation(i)));
				occupied[i] = tools[i] != HayTool.None;
				findVariantStages[i] = state.GetBuriedFindVariantStage(i);
				slotRoots[i].gameObject.SetActive(i < visibleSlots);
				BeginIconTransitionIfChanged(i, hayTool, hadOldItem, tools[i], HasVisibleItem(tools[i], occupied[i]));
				if (tools[i] == HayTool.Needle && b != needleTypes[i])
				{
					ApplyIconImmediate(i);
				}
				if (i < visibleSlots && tools[i] == HayTool.Needle)
				{
					FirstNeedleAudio.NotePickedUp();
				}
			}
			if (equippedSlot >= 0 && tools[equippedSlot] == HayTool.Needle)
			{
				FirstNeedleAudio.NoteEquipped();
			}
			RefreshSlots(refreshIcons: false);
		}

		public void SetFindVariantStages(int slot0, int slot1, int slot2)
		{
			findVariantStages[0] = slot0;
			findVariantStages[1] = slot1;
			findVariantStages[2] = slot2;
		}

		public void SetReducedMotion(bool value)
		{
			if (reducedMotion == value)
			{
				return;
			}
			reducedMotion = value;
			if (reducedMotion)
			{
				for (int i = 0; i < 7; i++)
				{
					ApplyIconImmediate(i);
				}
			}
		}

		public void SetControllerLabels(string slot0, string slot1, string slot2)
		{
			controllerLabels[0] = NormalizeControllerLabel(slot0, "D-PAD L");
			controllerLabels[1] = NormalizeControllerLabel(slot1, "D-PAD U");
			controllerLabels[2] = NormalizeControllerLabel(slot2, "D-PAD R");
		}

		public bool IsSlotOccupied(int slotIndex)
		{
			if (slotIndex >= 0 && slotIndex < 7)
			{
				return occupied[slotIndex];
			}
			return false;
		}

		public HayTool GetSlotTool(int slotIndex)
		{
			if (slotIndex < 0 || slotIndex >= 7)
			{
				return HayTool.Hands;
			}
			return tools[slotIndex];
		}

		public string GetSlotDisplayName(int slotIndex)
		{
			if (!IsSlotOccupied(slotIndex))
			{
				return "Empty";
			}
			if (tools[slotIndex] == HayTool.Needle && NeedleStackLook.ObjectiveIsHay)
			{
				return UiTitleCase.Format(GameLocalization.Text("Hay piece"));
			}
			if (tools[slotIndex] == HayTool.Needle)
			{
				return UiTitleCase.Format(NeedleTypeCatalog.Name(needleTypes[slotIndex]));
			}
			if (tools[slotIndex] != HayTool.PigPlush || !PigPlushFindItem.TryGetRedeemablePrize(findVariantStages[slotIndex], out var rarity, out var cash))
			{
				return ToolName(tools[slotIndex]);
			}
			return UiTitleCase.Format(rarity.ToString() + (cash ? " cash plushie" : " pig plushie"));
		}

		private void Awake()
		{
			if (active != null && active != this)
			{
				UnityEngine.Object.Destroy(base.gameObject);
				return;
			}
			active = this;
			EnsureBuilt();
			RefreshVisibility();
		}

		private void ApplyHudScale()
		{
			float num = Mathf.Clamp(LocalPauseSettingsService.Instance?.EffectiveSettings?.hudScale ?? 1f, 0.6f, 1.5f);
			if (!Mathf.Approximately(num, appliedHudScale) && TryGetComponent<CanvasScaler>(out var component))
			{
				appliedHudScale = num;
				component.referenceResolution = new Vector2(1920f, 1080f) / num;
			}
		}

		private void LateUpdate()
		{
			EnsureBuilt();
			ApplyHudScale();
			SetReducedMotion(GameplayPresentationSettings.ReducedMotion);
			float unscaledDeltaTime = Time.unscaledDeltaTime;
			UpdateCarryLabel();
			UpdateControllerPrompts();
			AnimateSlots(unscaledDeltaTime);
			AnimateIconTransitions(unscaledDeltaTime);
			if (stripRoot != null)
			{
				stripRoot.localScale = Vector3.one * (1.38f * (1f - PillsPresentation.HudPulse));
			}
			RefreshCleanStrip();
			RefreshVisibility();
		}

		private void RefreshCleanStrip()
		{
			if (!built || stripRoot == null) return;
			int count = 0;
			for(int i=0;i<visibleSlots;i++) if(HasVisibleItem(tools[i],occupied[i])) count += tools[i] == HayTool.Tutorial ? 2 : 1;
			stripRoot.anchorMin=stripRoot.anchorMax=new Vector2(.5f,0);
			stripRoot.pivot=new Vector2(.5f,0);
			stripRoot.anchoredPosition=new Vector2(0,34);
			stripRoot.sizeDelta=new Vector2(Mathf.Max(0,count*77-9),78);
			int at=0;
			for(int i=0;i<7;i++)
			{
				bool show=i<visibleSlots && HasVisibleItem(tools[i],occupied[i]);
				slotRoots[i].gameObject.SetActive(show);
				if(!show)continue;
                if(slotIcons[i] && !slotIcons[i].sprite && iconTransitions[i].Phase==IconTransitionPhase.None)ApplyIconImmediate(i);
				CleanHudArtwork.ApplyFont(slotNames[i]);CleanHudArtwork.ApplyFont(slotNumbers[i]);
				// Presentation compacts; underlying indices, network state and key bindings stay intact.
				bool guide = tools[i] == HayTool.Tutorial;
                slotRoots[i].anchoredPosition = new Vector2(at * 77, slotLift[i]);
                at += guide ? 2 : 1;
				slotRoots[i].sizeDelta = new Vector2(guide ? 145 : 68, 78);
				var card=slotCards[i];card.sprite=CleanHudArtwork.Glyph("pill");card.type=Image.Type.Sliced;card.preserveAspect=false;
				card.color=CleanHudArtwork.Panel;card.material=null;card.rectTransform.sizeDelta = new Vector2(guide ? 145 : 68, 58);
                var icon = slotIcons[i];
                icon.rectTransform.anchorMin = guide ? new Vector2(.07f, .18f) : new Vector2(-.05f, -.05f);
                icon.rectTransform.anchorMax = guide ? new Vector2(.34f, .82f) : new Vector2(1.05f, 1.05f);
                if (guide) icon.sprite = CleanHudArtwork.Glyph("book");

                var title = slotNames[i];
                title.rectTransform.anchorMin = new Vector2(guide ? .36f : 0f, 0);
                title.rectTransform.anchorMax = new Vector2(guide ? .96f : 1f, 0);
                title.rectTransform.anchoredPosition = new Vector2(0, guide ? 26 : 1);
                title.rectTransform.sizeDelta = new Vector2(0, guide ? 40 : 24);
                title.alignment = guide ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Top;
                title.fontSizeMin = guide ? 13 : 5.5f;
                title.fontSizeMax = guide ? 23 : 9.5f;
                if (guide)
                {
                    title.text = GameLocalization.Text("Tutorial");
                    title.color = CleanHudArtwork.Ink;
                }
				if(!cleanSelectedLines[i])
				{
					var r=CreateRect("Selected accent",slotRoots[i]);r.anchorMin=r.anchorMax=new Vector2(.5f,0);r.pivot=new Vector2(.5f,0);r.anchoredPosition=new Vector2(0,-8);r.sizeDelta=new Vector2(38,3);
					cleanSelectedLines[i]=r.gameObject.AddComponent<Image>();cleanSelectedLines[i].color=CleanHudArtwork.Gold;cleanSelectedLines[i].raycastTarget=false;
				}
				cleanSelectedLines[i].gameObject.SetActive(equippedSlot==i);
			}
			if(previousGlyph)previousGlyph.gameObject.SetActive(padPromptsLive && count>0);
			if(nextGlyph){nextGlyph.gameObject.SetActive(padPromptsLive && count>0);nextGlyph.rectTransform.anchoredPosition=new Vector2(stripRoot.sizeDelta.x+14,-29);}
		}

		private static Image CreateBumperGlyph(RectTransform strip, string name)
		{
			RectTransform rectTransform = CreateRect(name, strip);
			Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0f, 1f));
			rectTransform.anchorMin = anchorMin;
			rectTransform.pivot = new Vector2(0.5f, 0.5f);
			rectTransform.sizeDelta = new Vector2(22f, 22f);
			Image image = rectTransform.gameObject.AddComponent<Image>();
			image.preserveAspect = true;
			image.raycastTarget = false;
			rectTransform.gameObject.SetActive(value: false);
			return image;
		}

		private void UpdateControllerPrompts()
		{
			if (!built || previousGlyph == null)
			{
				return;
			}
			bool flag = LocalPauseSettingsService.Instance != null && LocalPauseSettingsService.Instance.LastInputWasGamepad;
			string text = (flag ? ControllerInputIcons.CurrentFamily() : null);
			bool live = flag && Cursor.lockState == CursorLockMode.Locked;
			if (flag == padPromptsShown && live == padPromptsLive && text == padGlyphFamily && visibleSlots == padPromptSlots)
			{
				return;
			}
			padPromptsShown = flag;
			padPromptsLive = live;
			padGlyphFamily = text;
			padPromptSlots = visibleSlots;
			Glyph(previousGlyph, "leftShoulder");
			Glyph(nextGlyph, "rightShoulder");
			previousGlyph.rectTransform.anchoredPosition = new Vector2(-14f, -29f);
			nextGlyph.rectTransform.anchoredPosition = new Vector2((float)visibleSlots * 67f + 5f, -29f);
			string[] array = new string[3] { "dpad.left", "dpad.up", "dpad.right" };
			for (int i = 0; i < 7; i++)
			{
				if (i < 3 && slotPadGlyphs[i] != null)
				{
					Glyph(slotPadGlyphs[i], array[i]);
				}
				if (slotNumbers[i] != null)
				{
					slotNumbers[i].gameObject.SetActive(!flag);
				}
			}
			bool Glyph(Image image, string control)
			{
				int num;
				if (live && ControllerInputIcons.TryResolve("PAD_CONTROL:" + control, out var sprite))
				{
					Sprite sprite2 = (image.sprite = sprite);
					num = ((sprite2 != null) ? 1 : 0);
				}
				else
				{
					num = 0;
				}
				bool result = (byte)num != 0;
				image.gameObject.SetActive(result);
				return result;
			}
		}

		private void UpdateCarryLabel()
		{
			if (carryLoadLabel == null || Time.unscaledTime < nextCarryLabelAt)
			{
				return;
			}
			nextCarryLabelAt = Time.unscaledTime + 0.1f;
			NetworkManager singleton = NetworkManager.Singleton;
			PhysicsPlayerController physicsPlayerController = ((singleton != null && singleton.LocalClient?.PlayerObject != null) ? singleton.LocalClient.PlayerObject.GetComponent<PhysicsPlayerController>() : null);
			carryLoadLabel.text = ((physicsPlayerController != null && physicsPlayerController.CarriedWeight >= 0.1f) ? GameLocalization.Format("Load: {0:0.0} / {1:0} kg", physicsPlayerController.CarriedWeight, physicsPlayerController.CarryCapacity) : string.Empty);
			carryLoadLabel.color = ((physicsPlayerController != null && physicsPlayerController.CarriedWeight > physicsPlayerController.CarryCapacity) ? new Color(1f, 0.65f, 0.38f, 0.9f) : NameColor);
			bool flag = physicsPlayerController != null && physicsPlayerController.IsOverweight;
			if (overweightIcon != null)
			{
				if (overweightIcon.gameObject.activeSelf != flag)
				{
					overweightIcon.gameObject.SetActive(flag);
				}
				if (flag)
				{
					overweightIcon.rectTransform.anchoredPosition = new Vector2(0f - (carryLoadLabel.preferredWidth + 4f), 12f);
				}
			}
			if (!overweightNoticeCleared)
			{
				overweightNoticeCleared = true;
				UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>(FindObjectsInactive.Include)?.SetPinnedGameplayNotice("overweight", null, null);
			}
		}

		private static Sprite FilterIcon(string name)
		{
			Sprite[] array = Resources.LoadAll<Sprite>("UI/MinimalIcons/FilterIcons");
			foreach (Sprite sprite in array)
			{
				if (sprite.name == name)
				{
					return sprite;
				}
			}
			return null;
		}

		private void AnimateSlots(float deltaTime)
		{
			if (!built)
			{
				return;
			}
			float t = (reducedMotion ? 1f : (1f - Mathf.Exp(-15f * deltaTime)));
			for (int i = 0; i < 7; i++)
			{
				RectTransform rectTransform = slotRoots[i];
				if (!(rectTransform == null))
				{
					float b = ((equippedSlot == i) ? 7f : 0f);
					slotLift[i] = Mathf.Lerp(slotLift[i], b, t);
					Vector2 anchoredPosition = rectTransform.anchoredPosition;
					anchoredPosition.y = slotLift[i];
					rectTransform.anchoredPosition = anchoredPosition;
				}
			}
		}

		private void OnDestroy()
		{
			if (active == this)
			{
				active = null;
			}
			foreach (KeyValuePair<HayTool, Sprite> item in iconCache)
			{
				if (item.Value != null && item.Value.hideFlags != HideFlags.None)
				{
					UnityEngine.Object.Destroy(item.Value);
				}
			}
			iconCache.Clear();
		}

		private void EnsureBuilt()
		{
			if (built) return;
			// A script reload preserves the generated hierarchy but clears the runtime slot arrays.
			if (stripRoot != null)
			{
				stripRoot.gameObject.SetActive(false);
				Destroy(stripRoot.gameObject);
				stripRoot = null;
			}
			if (!base.gameObject.TryGetComponent<Canvas>(out var component))
			{
				component = base.gameObject.AddComponent<Canvas>();
			}
			if (component == null)
			{
				return;
			}
			component.renderMode = RenderMode.ScreenSpaceOverlay;
			component.overrideSorting = true;
			component.sortingOrder = 72;
			CanvasScaler obj = base.gameObject.GetComponent<CanvasScaler>() ?? base.gameObject.AddComponent<CanvasScaler>();
			obj.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			obj.referenceResolution = new Vector2(1920f, 1080f);
			obj.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
			obj.matchWidthOrHeight = 0.55f;
			if (base.gameObject.GetComponent<GraphicRaycaster>() == null)
			{
				base.gameObject.AddComponent<GraphicRaycaster>();
			}
			if (!base.gameObject.TryGetComponent<CanvasGroup>(out canvasGroup))
			{
				canvasGroup = base.gameObject.AddComponent<CanvasGroup>();
			}
			canvasGroup.interactable = false;
			canvasGroup.blocksRaycasts = false;
			TMP_FontAsset tMP_FontAsset = Resources.Load<TMP_FontAsset>("Main Display SDF") ?? TMP_Settings.defaultFontAsset;
			TMP_FontAsset tMP_FontAsset2 = tMP_FontAsset;
			RectTransform rectTransform = (stripRoot = CreateRect("Subtle Hotbar", base.transform));
            stripRoot.gameObject.SetActive(false);
			Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(1f, 0f));
			rectTransform.anchorMin = anchorMin;
			rectTransform.pivot = new Vector2(1f, 0f);
			rectTransform.anchoredPosition = new Vector2(-30f, 40f);
			rectTransform.sizeDelta = new Vector2(196f, 78f);
			rectTransform.localScale = Vector3.one * 1.38f;
			RectTransform rectTransform2 = CreateRect("Carried load", rectTransform);
			anchorMin = (rectTransform2.anchorMax = new Vector2(1f, 1f));
			rectTransform2.anchorMin = anchorMin;
			rectTransform2.pivot = new Vector2(1f, 0f);
			rectTransform2.anchoredPosition = new Vector2(0f, 14f);
			rectTransform2.sizeDelta = new Vector2(240f, 20f);
			carryLoadLabel = rectTransform2.gameObject.AddComponent<TextMeshProUGUI>();
			carryLoadLabel.font = tMP_FontAsset;
			carryLoadLabel.fontSize = 12f;
			carryLoadLabel.alignment = TextAlignmentOptions.BottomRight;
			carryLoadLabel.raycastTarget = false;
			carryLoadLabel.color = NameColor;
			RectTransform rectTransform3 = CreateRect("Overweight icon", rectTransform);
			anchorMin = (rectTransform3.anchorMax = new Vector2(1f, 1f));
			rectTransform3.anchorMin = anchorMin;
			rectTransform3.pivot = new Vector2(1f, 0f);
			rectTransform3.sizeDelta = new Vector2(18f, 18f);
			overweightIcon = rectTransform3.gameObject.AddComponent<Image>();
			overweightIcon.sprite = FilterIcon("Weight");
			overweightIcon.preserveAspect = true;
			overweightIcon.raycastTarget = false;
			overweightIcon.color = OverweightColor;
			HudOutline.Icon(overweightIcon);
			overweightIcon.gameObject.SetActive(value: false);
			for (int i = 0; i < 7; i++)
			{
				RectTransform rectTransform4 = CreateRect($"Slot {i + 1}", rectTransform);
				anchorMin = (rectTransform4.anchorMax = new Vector2(0f, 1f));
				rectTransform4.anchorMin = anchorMin;
				rectTransform4.pivot = new Vector2(0f, 1f);
				rectTransform4.anchoredPosition = new Vector2((float)i * 67f, 0f);
				rectTransform4.sizeDelta = new Vector2(62f, 78f);
				slotRoots[i] = rectTransform4;
				rectTransform4.gameObject.SetActive(i < visibleSlots);
				RectTransform rectTransform5 = CreateRect("Item Card", rectTransform4);
				anchorMin = (rectTransform5.anchorMax = new Vector2(0.5f, 1f));
				rectTransform5.anchorMin = anchorMin;
				rectTransform5.pivot = new Vector2(0.5f, 1f);
				rectTransform5.anchoredPosition = Vector2.zero;
				rectTransform5.sizeDelta = new Vector2(58f, 58f);
				Image image = rectTransform5.gameObject.AddComponent<Image>();
				image.sprite = global::RecoveryArt.LoadSprite("HotbarFrames/HotbarIcon");
				image.preserveAspect = true;
				image.color = ((image.sprite != null) ? SlotBorderColor : Color.clear);
				image.raycastTarget = false;
				slotCards[i] = image;
				RectTransform rectTransform6 = CreateRect("Item Icon", rectTransform5);
				rectTransform6.anchorMin = new Vector2(-0.05f, -0.05f);
				rectTransform6.anchorMax = new Vector2(1.05f, 1.05f);
				anchorMin = (rectTransform6.offsetMax = Vector2.zero);
				rectTransform6.offsetMin = anchorMin;
				Image image2 = rectTransform6.gameObject.AddComponent<Image>();
				image2.preserveAspect = true;
				image2.raycastTarget = false;
				image2.color = EmptyIconColor;
				slotIcons[i] = image2;
				RectTransform rectTransform7 = CreateRect("Slot Number", rectTransform5);
				anchorMin = (rectTransform7.anchorMax = new Vector2(0f, 1f));
				rectTransform7.anchorMin = anchorMin;
				rectTransform7.pivot = new Vector2(0f, 1f);
				rectTransform7.anchoredPosition = new Vector2(9f, -4f);
				rectTransform7.sizeDelta = new Vector2(16f, 15f);
				TMP_Text tMP_Text = rectTransform7.gameObject.AddComponent<TextMeshProUGUI>();
				tMP_Text.text = (i + 1).ToString();
				tMP_Text.fontSize = 10f;
				tMP_Text.fontStyle = FontStyles.Normal;
				tMP_Text.alignment = TextAlignmentOptions.TopLeft;
				tMP_Text.color = NumberColor;
				tMP_Text.raycastTarget = false;
				if (tMP_FontAsset != null)
				{
					tMP_Text.font = tMP_FontAsset;
				}
				slotNumbers[i] = tMP_Text;
				if (i < 3)
				{
					RectTransform rectTransform8 = CreateRect("Controller slot glyph", rectTransform5);
					anchorMin = (rectTransform8.anchorMax = new Vector2(0f, 1f));
					rectTransform8.anchorMin = anchorMin;
					rectTransform8.pivot = new Vector2(0f, 1f);
					rectTransform8.anchoredPosition = new Vector2(5f, -3f);
					rectTransform8.sizeDelta = new Vector2(16f, 16f);
					slotPadGlyphs[i] = rectTransform8.gameObject.AddComponent<Image>();
					slotPadGlyphs[i].preserveAspect = true;
					slotPadGlyphs[i].raycastTarget = false;
					rectTransform8.gameObject.SetActive(value: false);
				}
				RectTransform rectTransform9 = CreateRect("Item Name", rectTransform4);
				rectTransform9.anchorMin = new Vector2(0f, 0f);
				rectTransform9.anchorMax = new Vector2(1f, 0f);
				rectTransform9.pivot = new Vector2(0.5f, 0f);
				rectTransform9.anchoredPosition = new Vector2(0f, 1f);
				rectTransform9.sizeDelta = new Vector2(0f, 24f);
				TMP_Text tMP_Text2 = rectTransform9.gameObject.AddComponent<TextMeshProUGUI>();
				tMP_Text2.text = string.Empty;
				tMP_Text2.fontSize = 9.5f;
				tMP_Text2.enableAutoSizing = true;
				tMP_Text2.fontSizeMin = 5.5f;
				tMP_Text2.fontSizeMax = 9.5f;
				tMP_Text2.fontStyle = FontStyles.Normal;
				tMP_Text2.alignment = TextAlignmentOptions.Top;
				tMP_Text2.textWrappingMode = TextWrappingModes.Normal;
				tMP_Text2.overflowMode = TextOverflowModes.Truncate;
				tMP_Text2.color = NameColor;
				tMP_Text2.raycastTarget = false;
				if (tMP_FontAsset2 != null)
				{
					tMP_Text2.font = tMP_FontAsset2;
				}
				slotNames[i] = tMP_Text2;
				slotNameRects[i] = rectTransform9;
			}
			previousGlyph = CreateBumperGlyph(rectTransform, "Controller previous slot");
			nextGlyph = CreateBumperGlyph(rectTransform, "Controller next slot");
			built = true;
			RefreshSlots(refreshIcons: true);
		}

		private void RefreshSlots(bool refreshIcons)
		{
			if (!built)
			{
				return;
			}
			for (int i = 0; i < 7; i++)
			{
				bool flag = occupied[i] && HaystackBalance.IsValidTool(tools[i]) && tools[i] != HayTool.Hands;
				bool flag2 = equippedSlot == i;
				if (slotCards[i] != null)
				{
					Color color = ((!(slotCards[i].sprite != null)) ? Color.clear : (flag2 ? SelectedBorderColor : SlotBorderColor));
					if (slotCards[i].color != color)
					{
						slotCards[i].color = color;
					}
				}
				if (slotNames[i] != null)
				{
					string text = (flag ? GetSlotDisplayName(i) : string.Empty);
					if (flag && blueprintCounts[i] > 1)
					{
						text = text + " ×" + blueprintCounts[i];
					}
					if (!string.Equals(slotNames[i].text, text, StringComparison.Ordinal))
					{
						slotNames[i].text = text;
					}
					slotNames[i].ForceMeshUpdate(ignoreActiveState: true);
					if (slotNameRects[i] != null)
					{
						bool flag3 = flag && slotNames[i].textInfo.lineCount <= 1;
						Vector2 vector = new Vector2(0f, flag3 ? (-4f) : (-6f));
						if (slotNameRects[i].anchoredPosition != vector)
						{
							slotNameRects[i].anchoredPosition = vector;
						}
					}
				}
				if (refreshIcons)
				{
					ApplyIconImmediate(i);
				}
			}
			RefreshCleanStrip();
		}

		private void BeginIconTransitionIfChanged(int slotIndex, HayTool oldTool, bool hadOldItem, HayTool newTool, bool hasNewItem)
		{
			if (hadOldItem == hasNewItem && (!(hadOldItem & hasNewItem) || oldTool == newTool))
			{
				if (iconTransitions[slotIndex].Phase == IconTransitionPhase.None)
				{
					ApplyIconImmediate(slotIndex);
				}
				return;
			}
			if (reducedMotion)
			{
				ApplyIconImmediate(slotIndex);
				return;
			}
			Sprite sprite = (hasNewItem ? ResolveSlotIcon(slotIndex) : null);
			if (hadOldItem && slotIcons[slotIndex] != null && slotIcons[slotIndex].sprite != null)
			{
				iconTransitions[slotIndex] = new IconTransition
				{
					Phase = IconTransitionPhase.Out,
					Elapsed = 0f,
					PendingSprite = sprite
				};
				return;
			}
			if (slotIcons[slotIndex] != null)
			{
				slotIcons[slotIndex].sprite = sprite;
			}
			iconTransitions[slotIndex] = new IconTransition
			{
				Phase = IconTransitionPhase.In,
				Elapsed = 0f,
				PendingSprite = null
			};
			SetIconPresentation(slotIndex, 0f, 0.82f);
		}

		private void AnimateIconTransitions(float deltaTime)
		{
			if (!built || deltaTime <= 0f)
			{
				return;
			}
			for (int i = 0; i < 7; i++)
			{
				IconTransition iconTransition = iconTransitions[i];
				if (iconTransition.Phase == IconTransitionPhase.None)
				{
					continue;
				}
				iconTransition.Elapsed += deltaTime;
				if (iconTransition.Phase == IconTransitionPhase.Out)
				{
					float num = Mathf.Clamp01(iconTransition.Elapsed / 0.11f);
					float num2 = SmoothStep01(num);
					SetIconPresentation(i, 1f - num2, Mathf.Lerp(1f, 0.82f, num2));
					if (num >= 1f)
					{
						if (slotIcons[i] != null)
						{
							slotIcons[i].sprite = iconTransition.PendingSprite;
						}
						if (iconTransition.PendingSprite == null)
						{
							iconTransitions[i] = default;
							SetIconPresentation(i, 0f, 1f);
							continue;
						}
						iconTransition.Phase = IconTransitionPhase.In;
						iconTransition.Elapsed = 0f;
						iconTransition.PendingSprite = null;
						SetIconPresentation(i, 0f, 0.82f);
					}
				}
				else
				{
					float num3 = Mathf.Clamp01(iconTransition.Elapsed / 0.17f);
					float num4 = SmoothStep01(num3);
					SetIconPresentation(i, num4, Mathf.Lerp(0.82f, 1f, num4));
					if (num3 >= 1f)
					{
						iconTransition = default;
						SetIconPresentation(i, 1f, 1f);
					}
				}
				iconTransitions[i] = iconTransition;
			}
		}

		private void ApplyIconImmediate(int slotIndex)
		{
			if (slotIndex >= 0 && slotIndex < 7 && !(slotIcons[slotIndex] == null))
			{
				bool flag = HasVisibleItem(tools[slotIndex], occupied[slotIndex]);
				Sprite sprite = (flag ? ResolveSlotIcon(slotIndex) : null);
				if (slotIcons[slotIndex].sprite != sprite)
				{
					slotIcons[slotIndex].sprite = sprite;
				}
				iconTransitions[slotIndex] = default;
				SetIconPresentation(slotIndex, flag ? 1f : 0f, 1f);
			}
		}

		private void SetIconPresentation(int slotIndex, float alpha, float scale)
		{
			Image image = slotIcons[slotIndex];
			if (!(image == null))
			{
				float num = ((image.sprite != null) ? Mathf.Clamp01(alpha) : 0f);
				Color color = ((num > 0f) ? new Color(1f, 1f, 1f, num) : EmptyIconColor);
				if (image.color != color)
				{
					image.color = color;
				}
				Vector3 vector = Vector3.one * scale;
				if (image.rectTransform.localScale != vector)
				{
					image.rectTransform.localScale = vector;
				}
			}
		}

		private static bool HasVisibleItem(HayTool tool, bool isOccupied)
		{
			if (isOccupied && HaystackBalance.IsValidTool(tool))
			{
				return tool != HayTool.Hands;
			}
			return false;
		}

		private static float SmoothStep01(float progress)
		{
			progress = Mathf.Clamp01(progress);
			return progress * progress * (3f - 2f * progress);
		}

		private void RefreshVisibility()
		{
			if (!(canvasGroup == null))
			{
				NetworkObject networkObject = NetworkManager.Singleton?.LocalClient?.PlayerObject;
				PhysicsPlayerController physicsPlayerController = ((networkObject != null) ? networkObject.GetComponent<PhysicsPlayerController>() : null);
				canvasGroup.alpha = ((shown && physicsPlayerController != null && physicsPlayerController.IsSpawned && !physicsPlayerController.IsDeveloperSpectator && !physicsPlayerController.IsCollapsed && !DevAdminPanel.HideGameplayHud && !HelicopterRescuePresentation.IsCinematicPlaying && !ShouldYieldToPauseMenu() && !CrewUpgradeMenu.IsLocalOpen) ? 1f : 0f);
			}
		}

		private Sprite ResolveIcon(HayTool tool)
		{
			if (iconCache.TryGetValue(tool, out var value))
			{
				return value;
			}
			Sprite sprite = global::RecoveryArt.LoadSprite("NeedleInAHaystack/ToolIcons/" + ResolveIconTool(tool));
			iconCache[tool] = sprite;
			return sprite;
		}

		internal static HayTool ResolveIconTool(HayTool tool)
		{
			return tool;
		}

		private Sprite ResolveSlotIcon(int slot)
		{
			if (tools[slot] == HayTool.Needle && NeedleStackLook.ObjectiveIsHay)
			{
				if (hayPieceIcon == null)
				{
					hayPieceIcon = global::RecoveryArt.LoadSprite(SearchPileModes.GoalIconResource(SearchPileMode.HayInNeedles));
				}
				if (hayPieceIcon != null)
				{
					return hayPieceIcon;
				}
			}
			if (tools[slot] == HayTool.Needle)
			{
				int num = needleTypes[slot];
				if (HayKindCatalog.Shows(num))
				{
					if (hayKindIcons[num] == null)
					{
						hayKindIcons[num] = global::RecoveryArt.LoadSprite(HayKindCatalog.IconResource(num));
					}
					if (hayKindIcons[num] != null)
					{
						return hayKindIcons[num];
					}
				}
				if (needleIcons[num] == null)
				{
					needleIcons[num] = global::RecoveryArt.LoadSprite("NeedleInAHaystack/ToolIcons/NeedleType" + num);
				}
				if (!(needleIcons[num] != null))
				{
					return ResolveIcon(HayTool.Needle);
				}
				return needleIcons[num];
			}
			if (tools[slot] == HayTool.PigPlush && PigPlushFindItem.TryGetRedeemablePrize(findVariantStages[slot], out var rarity, out var _))
			{
				int num2 = (int)rarity;
				if (prizeIconCache[num2] == null)
				{
					prizeIconCache[num2] = global::RecoveryArt.LoadSprite("NeedleInAHaystack/ToolIcons/PigPlush" + rarity);
				}
				return prizeIconCache[num2];
			}
			return ResolveIcon(tools[slot]);
		}

		private static TMP_FontAsset ResolveGameFont(string preferredName, TMP_FontAsset fallback)
		{
			ProductionCanvasView productionCanvasView = UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>(FindObjectsInactive.Include);
			if (productionCanvasView != null)
			{
				TMP_Text[] componentsInChildren = productionCanvasView.GetComponentsInChildren<TMP_Text>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					TMP_FontAsset tMP_FontAsset = ((componentsInChildren[i] != null) ? componentsInChildren[i].font : null);
					if (tMP_FontAsset != null && tMP_FontAsset.name.StartsWith(preferredName, StringComparison.OrdinalIgnoreCase))
					{
						return tMP_FontAsset;
					}
				}
			}
			TMP_FontAsset[] array = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
			foreach (TMP_FontAsset tMP_FontAsset2 in array)
			{
				if (tMP_FontAsset2 != null && tMP_FontAsset2.name.StartsWith(preferredName, StringComparison.OrdinalIgnoreCase))
				{
					return tMP_FontAsset2;
				}
			}
			return fallback;
		}

		private static RectTransform CreateRect(string name, Transform parent)
		{
			RectTransform component = new GameObject(name, typeof(RectTransform))
			{
				hideFlags = HideFlags.DontSave
			}.GetComponent<RectTransform>();
			component.SetParent(parent, worldPositionStays: false);
			return component;
		}

		private static bool ShouldYieldToPauseMenu()
		{
			LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
			if (instance != null)
			{
				return instance.IsPauseMenuOpen;
			}
			return false;
		}

		private static string ToolName(HayTool tool)
		{
			return UiTitleCase.Format(HayToolNames.DisplayName(tool));
		}

		private static string NormalizeControllerLabel(string value, string fallback)
		{
			if (!string.IsNullOrWhiteSpace(value))
			{
				return value.Trim().ToUpperInvariant();
			}
			return fallback;
		}
	}
}
