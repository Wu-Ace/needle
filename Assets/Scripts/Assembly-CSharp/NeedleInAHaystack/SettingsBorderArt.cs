using System;
using UnityEngine;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class SettingsBorderArt : MonoBehaviour
	{
		private enum Role
		{
			Restyled = 0,
			Added = 1
		}

		[SerializeField]
		private Role role;

		[SerializeField]
		private Image image;

		[SerializeField]
		private Sprite originalSprite;

		[SerializeField]
		private Sprite artSprite;

		[SerializeField]
		private Image.Type originalType;

		[SerializeField]
		private float originalPixelsPerUnit = 1f;

		[SerializeField]
		private Color originalColor = Color.white;

		[SerializeField]
		private Color artColor = Color.white;

		[SerializeField]
		private bool originalEnabled = true;

		[SerializeField]
		private bool artEnabled = true;

		[SerializeField]
		private Shadow outline;

		[SerializeField]
		private bool outlineEnabled;

		[SerializeField]
		private Selectable selectable;

		[SerializeField]
		private bool hasColors;

		[SerializeField]
		private bool hasMaterial;

		[SerializeField]
		private Material originalMaterial;

		[SerializeField]
		private Material artMaterial;

		[SerializeField]
		private ColorBlock originalColors;

		[SerializeField]
		private ColorBlock artColors;

		[NonSerialized]
		private bool live;

		private static bool installing;

		internal static bool IsLive(Selectable control)
		{
			if (control != null && control.targetGraphic != null && control.targetGraphic.TryGetComponent<SettingsBorderArt>(out var component) && component.live)
			{
				return component.role == Role.Restyled;
			}
			return false;
		}

		internal static void Restyle(Image image, Sprite sprite, Image.Type type, float pixelsPerUnit, Color? color, bool? enabled, Selectable selectable, ColorBlock? colors, Material material = null)
		{
			if (!(image == null) && !image.TryGetComponent<SettingsBorderArt>(out var _))
			{
				SettingsBorderArt settingsBorderArt = Attach(image.gameObject);
				settingsBorderArt.role = Role.Restyled;
				settingsBorderArt.image = image;
				settingsBorderArt.originalSprite = image.sprite;
				settingsBorderArt.originalType = image.type;
				settingsBorderArt.originalPixelsPerUnit = image.pixelsPerUnitMultiplier;
				settingsBorderArt.originalColor = image.color;
				settingsBorderArt.originalEnabled = image.enabled;
				if (sprite != null)
				{
					image.sprite = sprite;
					image.type = type;
					image.pixelsPerUnitMultiplier = pixelsPerUnit;
					image.preserveAspect = false;
					image.fillCenter = true;
				}
				if (color.HasValue)
				{
					image.color = color.Value;
				}
				if (material != null)
				{
					settingsBorderArt.hasMaterial = true;
					settingsBorderArt.originalMaterial = image.material;
					settingsBorderArt.artMaterial = material;
					image.material = material;
				}
				if (enabled.HasValue)
				{
					image.enabled = enabled.Value;
				}
				settingsBorderArt.artSprite = image.sprite;
				settingsBorderArt.artColor = image.color;
				settingsBorderArt.artEnabled = image.enabled;
				if (image.TryGetComponent<Shadow>(out var component2))
				{
					settingsBorderArt.outline = component2;
					settingsBorderArt.outlineEnabled = component2.enabled;
					component2.enabled = false;
				}
				if (selectable != null && colors.HasValue)
				{
					settingsBorderArt.selectable = selectable;
					settingsBorderArt.hasColors = true;
					settingsBorderArt.originalColors = selectable.colors;
					selectable.colors = colors.Value;
					settingsBorderArt.artColors = colors.Value;
				}
				settingsBorderArt.live = true;
			}
		}

		internal static void SetGlass(Graphic graphic, bool glass)
		{
			if (!(graphic == null) && graphic.TryGetComponent<SettingsBorderArt>(out var component) && component.hasMaterial)
			{
				Material material = (glass ? component.artMaterial : component.originalMaterial);
				if (graphic.material != material)
				{
					graphic.material = material;
				}
			}
		}

		internal static void MarkAdded(Image image)
		{
			if (!(image == null))
			{
				SettingsBorderArt settingsBorderArt = Attach(image.gameObject);
				settingsBorderArt.role = Role.Added;
				settingsBorderArt.image = image;
				settingsBorderArt.live = true;
			}
		}

		private static SettingsBorderArt Attach(GameObject target)
		{
			installing = true;
			try
			{
				return target.AddComponent<SettingsBorderArt>();
			}
			finally
			{
				installing = false;
			}
		}

		private void Awake()
		{
			if (!live && !installing)
			{
				RestoreCopy();
			}
		}

		private void RestoreCopy()
		{
			if (role == Role.Added)
			{
				if (image != null)
				{
					image.enabled = false;
					image.raycastTarget = false;
				}
				UnityEngine.Object.Destroy(base.gameObject);
				return;
			}
			if (image != null)
			{
				if (image.sprite == artSprite)
				{
					image.sprite = originalSprite;
					image.type = originalType;
					image.pixelsPerUnitMultiplier = originalPixelsPerUnit;
				}
				if (image.color == artColor)
				{
					image.color = originalColor;
				}
				if (image.enabled == artEnabled)
				{
					image.enabled = originalEnabled;
				}
				if (hasMaterial && image.material == artMaterial)
				{
					image.material = originalMaterial;
				}
			}
			if (outline != null && !outline.enabled)
			{
				outline.enabled = outlineEnabled;
			}
			if (hasColors && selectable != null)
			{
				ColorBlock colors = selectable.colors;
				if (colors.normalColor == artColors.normalColor && colors.highlightedColor == artColors.highlightedColor && colors.pressedColor == artColors.pressedColor)
				{
					selectable.colors = originalColors;
				}
			}
			UnityEngine.Object.Destroy(this);
		}
	}
}
