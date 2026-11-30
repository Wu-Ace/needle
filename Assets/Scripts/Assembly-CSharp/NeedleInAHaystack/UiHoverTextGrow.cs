using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class UiHoverTextGrow : MonoBehaviour, IPointerEnterHandler, IEventSystemHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
	{
		[SerializeField]
		private TMP_Text label;

		[SerializeField]
		[Min(1f)]
		private float hoverScale = 1.14f;

		[SerializeField]
		[Min(1f)]
		private float sharpness = 18f;

		[SerializeField]
		private bool legacyLabelOnlyMode;

		private Vector3 restScale = Vector3.one;

		private bool hovered;

		private bool selected;

		private bool restCaptured;

		private RectTransform hitRect;

		private Canvas rootCanvas;

		private Selectable selectable;

		private static Shader frostedGlass;

		private static bool frostedGlassLooked;

		public void Configure(TMP_Text target, float scale = 1.14f, float response = 18f)
		{
			label = target;
			hoverScale = Mathf.Max(1f, scale);
			sharpness = Mathf.Max(1f, response);
			legacyLabelOnlyMode = false;
			restCaptured = false;
		}

		public void ConfigureLegacyLabelOnly(TMP_Text target)
		{
			if (!legacyLabelOnlyMode || !(label == target))
			{
				label = target;
				hoverScale = 1.09f;
				sharpness = 14f;
				legacyLabelOnlyMode = true;
				restCaptured = false;
			}
		}

		private void OnEnable()
		{
			hovered = false;
			selected = false;
			hitRect = base.transform as RectTransform;
			rootCanvas = GetComponentInParent<Canvas>();
			selectable = GetComponent<Selectable>();
			CaptureRestScaleOnce();
			if (legacyLabelOnlyMode)
			{
				if (label != null)
				{
					label.rectTransform.localScale = restScale;
				}
			}
			else
			{
				base.transform.localScale = restScale;
				ApplyLabelColor(transientHighlight: false);
			}
		}

		public void OnPointerEnter(PointerEventData eventData)
		{
			hovered = true;
		}

		public void OnPointerExit(PointerEventData eventData)
		{
			hovered = false;
		}

		public void OnSelect(BaseEventData eventData)
		{
			selected = !(eventData is PointerEventData);
			SetEventSelectionTint(selected);
		}

		public void OnDeselect(BaseEventData eventData)
		{
			selected = false;
			SetEventSelectionTint(navigationFocus: false);
		}

		private void Update()
		{
			if (legacyLabelOnlyMode)
			{
				if (!(label == null))
				{
					CaptureRestScaleOnce();
					Vector3 b = (hovered ? (restScale * hoverScale) : restScale);
					float t = 1f - Mathf.Exp((0f - sharpness) * Time.unscaledDeltaTime);
					label.rectTransform.localScale = Vector3.Lerp(label.rectTransform.localScale, b, t);
				}
			}
			else
			{
				CaptureRestScaleOnce();
				bool flag = hovered || selected || IsPointerInsideRect();
				Vector3 b2 = (flag ? (restScale * hoverScale) : restScale);
				float t2 = 1f - Mathf.Exp((0f - sharpness) * Time.unscaledDeltaTime);
				base.transform.localScale = Vector3.Lerp(base.transform.localScale, b2, t2);
				ApplyLabelColor(flag);
			}
		}

		private void SetEventSelectionTint(bool navigationFocus)
		{
			if (selectable == null)
			{
				selectable = GetComponent<Selectable>();
			}
			if (!(selectable == null))
			{
				ColorBlock colors = selectable.colors;
				Color color = (navigationFocus ? colors.highlightedColor : colors.normalColor);
				if (!(colors.selectedColor == color))
				{
					colors.selectedColor = color;
					selectable.colors = colors;
				}
			}
		}

		private static bool IsFrostedGlass(Material material)
		{
			if (material == null)
			{
				return false;
			}
			if (!frostedGlassLooked)
			{
				frostedGlassLooked = true;
				frostedGlass = Shader.Find("Needle in a Haystack/UI/Frosted Panel");
			}
			if (frostedGlass != null)
			{
				return material.shader == frostedGlass;
			}
			return false;
		}

		private void ApplyLabelColor(bool transientHighlight)
		{
			if (!(label == null))
			{
				Graphic graphic = ((selectable != null) ? selectable.targetGraphic : null);
				if (graphic != null && IsFrostedGlass(graphic.material))
				{
					label.color = Color.white;
					return;
				}
				Color color = ((graphic != null) ? (graphic.canvasRenderer.GetColor() * graphic.color) : Color.clear);
				float num = color.r * 0.2126f + color.g * 0.7152f + color.b * 0.0722f;
				label.color = ((color.a > 0.5f && num >= 0.65f) ? Color.black : Color.white);
			}
		}

		private bool UsesPersistentSelectedFill()
		{
			if (selectable == null)
			{
				selectable = GetComponent<Selectable>();
			}
			if (selectable == null)
			{
				return false;
			}
			Color normalColor = selectable.colors.normalColor;
			return normalColor.r * 0.2126f + normalColor.g * 0.7152f + normalColor.b * 0.0722f >= 0.72f;
		}

		private bool IsPointerInsideRect()
		{
			Mouse current = Mouse.current;
			if (current == null || hitRect == null || !base.isActiveAndEnabled)
			{
				return false;
			}
			Camera cam = null;
			if (rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
			{
				cam = rootCanvas.worldCamera;
			}
			return RectTransformUtility.RectangleContainsScreenPoint(hitRect, current.position.ReadValue(), cam);
		}

		private void CaptureRestScaleOnce()
		{
			if (!restCaptured)
			{
				restScale = ((legacyLabelOnlyMode && label != null) ? label.rectTransform.localScale : base.transform.localScale);
				restCaptured = true;
			}
		}
	}
}
