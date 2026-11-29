using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	public static class ControllerMenuFocus
	{
		private static Selectable[] controls = new Selectable[128];

		private static GameObject lastSelection;

		private static float suppressUntil;

		public static bool Suppressed => Time.unscaledTime < suppressUntil;

		public static void SuppressFor(float seconds)
		{
			suppressUntil = Time.unscaledTime + seconds;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetState()
		{
			lastSelection = null;
			suppressUntil = 0f;
		}

		public static void EnsureSelection()
		{
			if (Suppressed)
			{
				return;
			}
			EventSystem current = EventSystem.current;
			if (current == null)
			{
				return;
			}
			if (controls.Length < Selectable.allSelectableCount)
			{
				controls = new Selectable[Selectable.allSelectableCount + 32];
			}
			int num = Selectable.AllSelectablesNoAlloc(controls);
			Selectable selectable = null;
			Canvas canvas = null;
			Transform transform = null;
			for (int i = 0; i < num; i++)
			{
				Selectable selectable2 = controls[i];
				if (!Eligible(selectable2))
				{
					continue;
				}
				Canvas canvas2 = selectable2.GetComponentInParent<Canvas>();
				if (canvas2 == null || !canvas2.isActiveAndEnabled || canvas2.renderMode == RenderMode.WorldSpace)
				{
					continue;
				}
				while (!canvas2.overrideSorting && !canvas2.isRootCanvas)
				{
					Canvas canvas3 = canvas2.transform.parent?.GetComponentInParent<Canvas>();
					if (canvas3 == null)
					{
						break;
					}
					canvas2 = canvas3;
				}
				Transform transform2 = selectable2.transform;
				while (transform2.parent != null && transform2.parent != canvas2.transform)
				{
					transform2 = transform2.parent;
				}
				if (selectable == null || canvas2.sortingOrder > canvas.sortingOrder || (canvas2 == canvas && transform2.GetSiblingIndex() > transform.GetSiblingIndex()))
				{
					selectable = selectable2;
					canvas = canvas2;
					transform = transform2;
				}
			}
			if (selectable == null)
			{
				return;
			}
			GameObject currentSelectedGameObject = current.currentSelectedGameObject;
			Selectable selectable3 = ((currentSelectedGameObject != null) ? currentSelectedGameObject.GetComponent<Selectable>() : null);
			if (!Eligible(selectable3) || !selectable3.transform.IsChildOf(transform))
			{
				current.SetSelectedGameObject(selectable.gameObject);
			}
			currentSelectedGameObject = current.currentSelectedGameObject;
			if (currentSelectedGameObject == null || currentSelectedGameObject == lastSelection)
			{
				return;
			}
			lastSelection = currentSelectedGameObject;
			ScrollRect componentInParent = currentSelectedGameObject.GetComponentInParent<ScrollRect>();
			if (componentInParent == null || componentInParent.content == null || !currentSelectedGameObject.transform.IsChildOf(componentInParent.content))
			{
				return;
			}
			Canvas.ForceUpdateCanvases();
			RectTransform rectTransform = ((componentInParent.viewport != null) ? componentInParent.viewport : ((RectTransform)componentInParent.transform));
			Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(rectTransform, currentSelectedGameObject.transform);
			Vector2 zero = Vector2.zero;
			if (componentInParent.vertical)
			{
				if (bounds.min.y < rectTransform.rect.yMin)
				{
					zero.y = rectTransform.rect.yMin - bounds.min.y;
				}
				else if (bounds.max.y > rectTransform.rect.yMax)
				{
					zero.y = rectTransform.rect.yMax - bounds.max.y;
				}
			}
			if (componentInParent.horizontal)
			{
				if (bounds.min.x < rectTransform.rect.xMin)
				{
					zero.x = rectTransform.rect.xMin - bounds.min.x;
				}
				else if (bounds.max.x > rectTransform.rect.xMax)
				{
					zero.x = rectTransform.rect.xMax - bounds.max.x;
				}
			}
			componentInParent.content.anchoredPosition += zero;
		}

		private static bool Eligible(Selectable control)
		{
			if (control == null || !control.isActiveAndEnabled || !control.IsInteractable() || control.navigation.mode == Navigation.Mode.None)
			{
				return false;
			}
			Transform transform = control.transform;
			while (transform != null)
			{
				if (transform.TryGetComponent<CanvasGroup>(out var component) && component.alpha <= 0.01f)
				{
					return false;
				}
				transform = transform.parent;
			}
			return true;
		}
	}
}
