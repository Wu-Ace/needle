using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	public sealed partial class ProductionCanvasView
	{
		private RectTransform journalPanel, journalRows;
		private Button journalOpener;
		private CanvasGroup journalSourceMenu;
		private float journalSourceAlpha;
		private readonly Dictionary<Sprite, Sprite> journalGrayIcons = new Dictionary<Sprite, Sprite>();
		private TMP_Text journalHeading, journalPageLabel;
		private NeedleFieldGuide journalAlbum;
		private int journalPage;
		private const int JournalPageSize = 10;
		private static bool JournalChinese => GameLocalization.CurrentCode.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
		internal static string JournalTitle => GameLocalization.Text("Needle journal");
		internal static string MainJournalLabel =>
			JournalTitle + $" <color=#FFD45A>{new NeedleFieldGuide().Count}/{NeedleTypeCatalog.Count}</color>";
		internal bool JournalOpen => journalPanel != null && journalPanel.gameObject.activeInHierarchy;

		private void EnsureJournalButton(string templateId, string id)
		{
			if (SettingsButtonTemplate(id)) return;
			var template = SettingsButtonTemplate(templateId);
			if (!template) return;
			var button = Instantiate(template, template.transform.parent, false);
			ClearClonedControlEvents(button.gameObject);
			button.name = id;
			button.transform.SetSiblingIndex(template.transform.GetSiblingIndex() + 1);
			var label = button.GetComponentInChildren<TMP_Text>(true);
			if (id == "main_journal" && label)
			{
				label.richText = true;
				label.textWrappingMode = TextWrappingModes.NoWrap;
				label.overflowMode = TextOverflowModes.Overflow;
			}
			buttons = new List<NamedButton>(buttons) { new NamedButton {
				id = id, button = button, label = label
			} }.ToArray();
		}

		private static RectTransform JournalRect(Transform parent, string name, float x, float y, float w, float h)
		{
			var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
			rect.SetParent(parent, false);
			rect.anchorMin = new Vector2(x, y);
			rect.anchorMax = new Vector2(x + w, y + h);
			rect.offsetMin = rect.offsetMax = Vector2.zero;
			return rect;
		}

		private TMP_Text JournalText(RectTransform parent, string value, float size, TextAlignmentOptions alignment)
		{
			var text = JournalRect(parent, "Label", .025f, .04f, .95f, .92f).gameObject.AddComponent<TextMeshProUGUI>();
			text.font = journalOpener.GetComponentInChildren<TMP_Text>(true).font;
			text.fontStyle = journalOpener.GetComponentInChildren<TMP_Text>(true).fontStyle;
			text.text = value;
			HudOutline.Text(text);
			text.fontSize = size;
			text.enableAutoSizing = true;
			text.fontSizeMin = size * .55f;
			text.fontSizeMax = size;
			text.alignment = alignment;
			text.raycastTarget = false;
			return text;
		}

		private Button JournalAction(RectTransform parent, string label, float x, float y, float w, UnityEngine.Events.UnityAction action)
		{
			var rect = JournalRect(parent, label, x, y, w, .085f);
			var image = rect.gameObject.AddComponent<Image>();
			image.color = Color.clear;
			var button = rect.gameObject.AddComponent<Button>();
			button.targetGraphic = image;
			button.onClick.AddListener(action);
			SkinSettingsControl(button, "FooterButtonBorder");
			JournalText(rect,label,30,TextAlignmentOptions.Center);
			return button;
		}

		internal void OpenJournal(string source)
		{
			if (JournalOpen) return;
			journalOpener = SettingsButtonTemplate(source);
			journalPanel = JournalRect(journalOpener.GetComponentInParent<Canvas>().rootCanvas.transform,"Needle journal",0,0,1,1);
			journalPanel.gameObject.AddComponent<Image>().color = new Color(0.055f,0.075f,0.085f,.86f);
			var sheet = JournalRect(journalPanel,"Collection panel",.09f,.17f,.82f,.65f);
			sheet.gameObject.AddComponent<Image>().color = new Color(.12f,.15f,.15f,.92f);
			SkinSettingsPanel(sheet);
			journalSourceMenu = source == "pause_journal" ? pauseScreen : mainMenuScreen;
			journalSourceAlpha = journalSourceMenu.alpha;
			journalSourceMenu.alpha = 0f;
			journalAlbum = new NeedleFieldGuide();
			journalPage = 0;
			journalHeading = JournalText(JournalRect(journalPanel,"Heading",.12f,.84f,.76f,.12f), "",44,TextAlignmentOptions.Center);
			journalRows = JournalRect(journalPanel,"Entries",.10f,.20f,.80f,.59f);
			journalPageLabel = JournalText(JournalRect(journalPanel,"Page",.44f,.075f,.12f,.085f),"",24,TextAlignmentOptions.Center);
			var previous = JournalAction(journalPanel,JournalChinese ? "上一页" : "Previous",.27f,.075f,.16f,()=>ChangeJournalPage(-1));
			var next = JournalAction(journalPanel,JournalChinese ? "下一页" : "Next",.57f,.075f,.16f,()=>ChangeJournalPage(1));
			var back = JournalAction(journalPanel,JournalChinese ? "返回" : "Back",.79f,.85f,.13f,CloseJournal);
			foreach(var control in new[]{previous,next,back})
				control.navigation = new Navigation { mode=Navigation.Mode.Explicit,selectOnUp=back,selectOnDown=next,
					selectOnLeft=control==next ? previous : back,selectOnRight=control==previous ? next : previous };
			ChangeJournalPage(0);
			back.Select();
		}

		private void ChangeJournalPage(int delta)
		{
			int total = NeedleTypeCatalog.Count;
			int pages = (total + JournalPageSize - 1) / JournalPageSize;
			journalPage = (journalPage + delta + pages) % pages;
			journalHeading.text = JournalTitle + "     " + journalAlbum.Count + " / " + total;
			journalPageLabel.text = (journalPage + 1) + " / " + pages;
			foreach (Transform child in journalRows) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
			for (int slot=0; slot<JournalPageSize; slot++)
			{
				int type=journalPage*JournalPageSize+slot;
				if(type>=total) break;
				int quantity = journalAlbum.Quantity(type);
				bool owned = quantity > 0;
				var row=JournalRect(journalRows,"Needle "+type,(slot%2)*.51f, .81f-(slot/2)*.20f,.49f,.18f);
				var divider = JournalRect(row,"Divider",.03f,0,.93f,.012f);
				divider.gameObject.AddComponent<Image>().color = new Color(1f,1f,1f,.15f);
				var icon=JournalRect(row,"Icon",.02f,.08f,.15f,.84f).gameObject.AddComponent<Image>();
				icon.sprite=global::RecoveryArt.LoadSprite(NeedleTypeCatalog.IconResource(type));
				if (!owned && icon.sprite) icon.sprite = JournalGrayIcon(icon.sprite);
				icon.enabled=icon.sprite!=null;
				icon.preserveAspect=true;
				var name = JournalText(JournalRect(row,"Name",.20f,.12f,.59f,.76f),NeedleTypeCatalog.Name(type),30,TextAlignmentOptions.MidlineLeft);
				var amount = JournalText(JournalRect(row,"Quantity",.79f,.12f,.19f,.76f),"×" + quantity.ToString(GameLocalization.Culture),26,TextAlignmentOptions.MidlineRight);
                amount.color = name.color = owned ? Color.white : (Color)new Color32(172,172,172,255);

			}
		}

		private Sprite JournalGrayIcon(Sprite source)
		{
			if (journalGrayIcons.TryGetValue(source, out var cached)) return cached;
			var rect = source.textureRect;
			float scale = Mathf.Min(1f,128f / Mathf.Max(rect.width,rect.height));
			int width = Mathf.Max(1,Mathf.RoundToInt(rect.width * scale));
			int height = Mathf.Max(1,Mathf.RoundToInt(rect.height * scale));
			var target = RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGB32);
			var previous = RenderTexture.active;
			var texture = new Texture2D(width,height,TextureFormat.RGBA32,false);
			try
			{
				var atlas = source.texture;
				Graphics.Blit(atlas,target,new Vector2(rect.width/atlas.width,rect.height/atlas.height),
					new Vector2(rect.x/atlas.width,rect.y/atlas.height));
				RenderTexture.active = target;
				texture.ReadPixels(new Rect(0,0,width,height),0,0,false);
				var pixels = texture.GetPixels32();
				for (int i=0; i<pixels.Length; i++)
				{
					var c=pixels[i];
					byte gray=(byte)(80 + (54*c.r + 183*c.g + 19*c.b)/512);
					pixels[i]=new Color32(gray,gray,gray,c.a);
				}
				texture.SetPixels32(pixels);
				texture.Apply(false,true);
			}
			finally
			{
				RenderTexture.active=previous;
				RenderTexture.ReleaseTemporary(target);
			}
			var sprite=Sprite.Create(texture,new Rect(0,0,width,height),new Vector2(.5f,.5f));
			journalGrayIcons.Add(source,sprite);
			return sprite;
		}

		private void ReleaseJournalIcons()
		{
			foreach (var sprite in journalGrayIcons.Values)
			{
				Destroy(sprite.texture);
				Destroy(sprite);
			}
			journalGrayIcons.Clear();
		}

		internal void CloseJournal()
		{
			if (!journalPanel) return;
			journalPanel.gameObject.SetActive(false);
			Destroy(journalPanel.gameObject);
			journalPanel=null;
			if (journalSourceMenu) journalSourceMenu.alpha = journalSourceAlpha;
			if(journalOpener) journalOpener.Select();
		}
	}
}

