using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	public sealed class ProgressionTreeNavigation : MonoBehaviour, IBeginDragHandler, IEventSystemHandler, IDragHandler, IScrollHandler
	{
		public const float MinimumZoom = 0.35f;

		public const float MaximumZoom = 1.6f;

		private RectTransform viewport;

		private RectTransform content;

		private Vector2 previousPointer;

		private void Update()
		{
			if (content == null)
			{
				return;
			}
			LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
			if ((object)instance != null && instance.LastInputWasGamepad && Gamepad.current != null)
			{
				GameObject gameObject = ((EventSystem.current != null) ? EventSystem.current.currentSelectedGameObject : null);
				if (!(gameObject == null) && gameObject.transform.IsChildOf(content))
				{
					Gamepad current = Gamepad.current;
					ApplyControllerNavigation(current.rightStick.ReadValue(), current.rightTrigger.ReadValue() - current.leftTrigger.ReadValue(), Time.unscaledDeltaTime);
				}
			}
		}

		internal void ApplyControllerNavigation(Vector2 pan, float zoom, float deltaTime)
		{
			if (!(content == null) && !(viewport == null))
			{
				float num = Mathf.Clamp(deltaTime, 0f, 0.1f);
				if (pan.sqrMagnitude > 0.04f)
				{
					content.anchoredPosition -= Vector2.ClampMagnitude(pan, 1f) * (600f * num);
				}
				if (Mathf.Abs(zoom) > 0.2f)
				{
					float x = content.localScale.x;
					float num2 = Mathf.Clamp(x * Mathf.Exp(zoom * num), 0.35f, 1.6f);
					content.anchoredPosition *= num2 / x;
					content.localScale = Vector3.one * num2;
				}
				ClampPosition();
			}
		}

		public void Configure(ScrollRect scroll, RectTransform focus = null)
		{
			viewport = scroll.viewport;
			content = scroll.content;
			scroll.enabled = false;
			if (scroll.verticalScrollbar != null)
			{
				scroll.verticalScrollbar.gameObject.SetActive(value: false);
			}
			if (scroll.horizontalScrollbar != null)
			{
				scroll.horizontalScrollbar.gameObject.SetActive(value: false);
			}
			VerticalLayoutGroup component = content.GetComponent<VerticalLayoutGroup>();
			if (component != null)
			{
				component.enabled = false;
			}
			ContentSizeFitter component2 = content.GetComponent<ContentSizeFitter>();
			if (component2 != null)
			{
				component2.enabled = false;
			}
			Vector2 size = content.rect.size;
			RectTransform rectTransform = content;
			RectTransform rectTransform2 = content;
			Vector2 vector = (content.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (rectTransform2.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			foreach (RectTransform item in content)
			{
				size.x = Mathf.Max(size.x, item.rect.width);
			}
			content.sizeDelta = size;
			content.anchoredPosition = Vector2.zero;
			Image image = viewport.GetComponent<Image>();
			if (image == null)
			{
				image = viewport.gameObject.AddComponent<Image>();
				image.color = Color.clear;
			}
			image.raycastTarget = true;
			float value = Mathf.Min(viewport.rect.width / Mathf.Max(1f, content.rect.width), viewport.rect.height / Mathf.Max(1f, content.rect.height));
			content.localScale = Vector3.one * Mathf.Clamp(value, 0.65f, 1f);
			content.anchoredPosition = new Vector2(0f, Mathf.Min(0f, (viewport.rect.height - content.rect.height * content.localScale.x) * 0.5f));
			if (focus != null)
			{
				Vector3 vector4 = content.InverseTransformPoint(focus.TransformPoint(focus.rect.center));
				content.anchoredPosition = -(Vector2)vector4 * content.localScale.x;
			}
		}

		public void OnBeginDrag(PointerEventData e)
		{
			if (e.button == PointerEventData.InputButton.Right && !(content == null))
			{
				RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, e.position, e.pressEventCamera, out previousPointer);
			}
		}

		public void OnDrag(PointerEventData e)
		{
			if (e.button == PointerEventData.InputButton.Right && !(content == null) && RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, e.position, e.pressEventCamera, out var localPoint))
			{
				content.anchoredPosition += localPoint - previousPointer;
				previousPointer = localPoint;
				ClampPosition();
				e.Use();
			}
		}

		public void OnScroll(PointerEventData e)
		{
			if (!(content == null) && RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, e.position, e.enterEventCamera, out var localPoint))
			{
				float x = content.localScale.x;
				float num = Mathf.Clamp(x * Mathf.Exp(e.scrollDelta.y * 0.12f), 0.35f, 1.6f);
				content.anchoredPosition = localPoint - (localPoint - content.anchoredPosition) * (num / x);
				content.localScale = Vector3.one * num;
				ClampPosition();
				e.Use();
			}
		}

		private void ClampPosition()
		{
			Vector2 rhs = (content.rect.size * content.localScale.x + viewport.rect.size) * 0.5f - Vector2.one * 80f;
			rhs = Vector2.Max(Vector2.zero, rhs);
			Vector2 anchoredPosition = content.anchoredPosition;
			content.anchoredPosition = new Vector2(Mathf.Clamp(anchoredPosition.x, 0f - rhs.x, rhs.x), Mathf.Clamp(anchoredPosition.y, 0f - rhs.y, rhs.y));
		}
	}
}
