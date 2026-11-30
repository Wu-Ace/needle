using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	internal sealed class ProductionUiSfxRelay : MonoBehaviour, IPointerEnterHandler, IEventSystemHandler, IPointerDownHandler, IDragHandler, ISelectHandler, IDeselectHandler
	{
		private const float MinimumTickInterval = 0.025f;

		private bool slider;

		private Slider sliderControl;

		private int lastSliderStep = int.MinValue;

		private float nextTickAt;

		private int lastHoverFrame = -10;

		private RectTransform focusRect;

		private Vector3 focusBaseScale = Vector3.one;

		private float focusWeight;

		private bool controllerFocused;

		public static void Attach(GameObject target, bool isSlider)
		{
			if (!(target == null))
			{
				ProductionUiSfxRelay productionUiSfxRelay = target.GetComponent<ProductionUiSfxRelay>();
				if (productionUiSfxRelay == null)
				{
					productionUiSfxRelay = target.AddComponent<ProductionUiSfxRelay>();
				}
				productionUiSfxRelay.slider = isSlider;
				productionUiSfxRelay.sliderControl = (isSlider ? target.GetComponent<Slider>() : null);
				productionUiSfxRelay.focusRect = target.transform as RectTransform;
				if (productionUiSfxRelay.focusRect != null)
				{
					productionUiSfxRelay.focusBaseScale = productionUiSfxRelay.focusRect.localScale;
				}
				Selectable component = target.GetComponent<Selectable>();
				if (component != null && component.transition == Selectable.Transition.ColorTint)
				{
					ColorBlock colors = component.colors;
					colors.selectedColor = Color.Lerp(colors.normalColor, Color.white, 0.2f);
					component.colors = colors;
				}
			}
		}

		public void OnPointerEnter(PointerEventData eventData)
		{
			lastHoverFrame = Time.frameCount;
			GameplayEventSfx.PlayUiHover();
		}

		public void OnSelect(BaseEventData eventData)
		{
			controllerFocused = true;
			if (Time.frameCount > lastHoverFrame + 1)
			{
				GameplayEventSfx.PlayUiHover();
			}
		}

		public void OnDeselect(BaseEventData eventData)
		{
			controllerFocused = false;
		}

		public void OnPointerDown(PointerEventData eventData)
		{
			if (!slider)
			{
				GameplayEventSfx.PlayUiPressed();
			}
			else
			{
				PlaySliderTickIfChanged(force: true);
			}
		}

		public void OnDrag(PointerEventData eventData)
		{
			if (slider)
			{
				PlaySliderTickIfChanged(force: false);
			}
		}

		private void PlaySliderTickIfChanged(bool force)
		{
			if (sliderControl == null)
			{
				return;
			}
			int num = Mathf.RoundToInt(sliderControl.normalizedValue * 40f);
			if (force || num != lastSliderStep)
			{
				lastSliderStep = num;
				if (!(Time.unscaledTime < nextTickAt))
				{
					nextTickAt = Time.unscaledTime + 0.025f;
					GameplayEventSfx.PlayUiDragTick();
				}
			}
		}

		private void Update()
		{
			if (!(focusRect == null))
			{
				if (GameplayPresentationSettings.ReducedMotion)
				{
					focusWeight = 0f;
					focusRect.localScale = focusBaseScale;
				}
				else
				{
					float target = (controllerFocused ? 1f : 0f);
					focusWeight = Mathf.MoveTowards(focusWeight, target, Time.unscaledDeltaTime * 12f);
					focusRect.localScale = focusBaseScale * (1f + focusWeight * 0.02f);
				}
			}
		}

		private void OnDisable()
		{
			controllerFocused = false;
			focusWeight = 0f;
			if (focusRect != null)
			{
				focusRect.localScale = focusBaseScale;
			}
		}
	}
}
