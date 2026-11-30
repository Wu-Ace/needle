using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	public sealed class ProgressionTreeViewport : MonoBehaviour, IScrollHandler, IEventSystemHandler, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		public const float ReadableZoom = 0.35f;

		public const float MaximumZoom = 1f;

		public const float PastFit = 0.85f;

		private const float EdgeMargin = 28f;

		public const float SidewaysSlack = 0.33f;

		public const float VerticalSlack = 0.2f;

		private RectTransform viewport;

		private RectTransform content;

		private Vector2 dragFrom;

		private Vector2 glideTo;

		private bool dragging;

		private bool gliding;

		public float MinimumZoom { get; private set; } = 0.35f;

		public float Zoom
		{
			get
			{
				if (!(content != null))
				{
					return 1f;
				}
				return content.localScale.x;
			}
		}

		public bool Dragging => dragging;

		public void Configure(RectTransform viewport, RectTransform content)
		{
			this.viewport = viewport;
			this.content = content;
			Vector2 vector = (content.pivot = new Vector2(0f, 1f));
			Vector2 anchorMin = (content.anchorMax = vector);
			content.anchorMin = anchorMin;
			if (!viewport.TryGetComponent<Graphic>(out var component))
			{
				Image image = viewport.gameObject.AddComponent<Image>();
				image.color = new Color(0f, 0f, 0f, 0f);
				component = image;
			}
			component.raycastTarget = true;
			Vector2 size = viewport.rect.size;
			Vector2 size2 = content.rect.size;
			float num = Mathf.Min(size.x / Mathf.Max(1f, size2.x), size.y / Mathf.Max(1f, size2.y));
			MinimumZoom = Mathf.Clamp(num * 0.85f, 0.35f, 1f);
			SetZoom(Zoom);
		}

		public void SetZoom(float zoom)
		{
			if (!(content == null))
			{
				float num = Mathf.Clamp(zoom, MinimumZoom, 1f);
				content.localScale = new Vector3(num, num, 1f);
				content.anchoredPosition = Clamped(content.anchoredPosition, num);
			}
		}

		public void ZoomAround(float zoom, Vector2 pivot)
		{
			if (!(content == null))
			{
				float zoom2 = Zoom;
				float num = Mathf.Clamp(zoom, MinimumZoom, 1f);
				if (!(Mathf.Abs(num - zoom2) < 0.0001f))
				{
					Vector2 anchoredPosition = content.anchoredPosition;
					content.localScale = new Vector3(num, num, 1f);
					content.anchoredPosition = Clamped(pivot - (pivot - anchoredPosition) * (num / zoom2), num);
					gliding = false;
				}
			}
		}

		public void ZoomAroundCentre(float zoom)
		{
			ZoomAround(zoom, new Vector2(viewport.rect.width * 0.5f, (0f - viewport.rect.height) * 0.5f));
		}

		public void Pan(Vector2 delta)
		{
			if (!(content == null))
			{
				gliding = false;
				content.anchoredPosition = Clamped(content.anchoredPosition + delta, Zoom);
			}
		}

		public void Home()
		{
			if (!(content == null))
			{
				Vector2 size = viewport.rect.size;
				Vector2 vector = content.rect.size * Zoom;
				content.anchoredPosition = Clamped(new Vector2((vector.x <= size.x) ? ((size.x - vector.x) * 0.5f) : 0f, (vector.y <= size.y) ? ((0f - (size.y - vector.y)) * 0.5f) : 0f), Zoom);
				gliding = false;
			}
		}

		internal Vector2 Clamped(Vector2 position, float zoom)
		{
			Vector2 size = viewport.rect.size;
			Vector2 vector = content.rect.size * zoom;
			float num = size.x * 0.33f;
			float x = ((vector.x <= size.x) ? Mathf.Clamp(position.x, 0f - num, size.x - vector.x + num) : Mathf.Clamp(position.x, size.x - vector.x - num, num));
			float num2 = size.y * 0.2f;
			float y = ((vector.y <= size.y) ? Mathf.Clamp(position.y, 0f - (size.y - vector.y) - num2, num2) : Mathf.Clamp(position.y, 0f - num2, vector.y - size.y + num2));
			return new Vector2(x, y);
		}

		public void Reveal(Rect area, bool instant)
		{
			if (!(content == null))
			{
				float zoom = Zoom;
				float num = 28f / zoom;
				Vector2 vector = viewport.rect.size / zoom;
				Vector2 anchoredPosition = content.anchoredPosition;
				float num2 = (0f - anchoredPosition.x) / zoom;
				float num3 = anchoredPosition.y / zoom;
				if (area.xMin - num < num2)
				{
					num2 = area.xMin - num;
				}
				else if (area.xMax + num > num2 + vector.x)
				{
					num2 = area.xMax + num - vector.x;
				}
				if (area.yMin - num < num3)
				{
					num3 = area.yMin - num;
				}
				else if (area.yMax + num > num3 + vector.y)
				{
					num3 = area.yMax + num - vector.y;
				}
				Vector2 vector2 = Clamped(new Vector2((0f - num2) * zoom, num3 * zoom), zoom);
				if (instant)
				{
					content.anchoredPosition = vector2;
					gliding = false;
				}
				else
				{
					glideTo = vector2;
					gliding = (vector2 - anchoredPosition).sqrMagnitude > 0.25f;
				}
			}
		}

		public void OnScroll(PointerEventData data)
		{
			if (!(content == null) && RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, data.position, data.enterEventCamera, out var localPoint))
			{
				float num = Mathf.Clamp(data.scrollDelta.y * 0.12f, -0.2f, 0.2f);
				if (Mathf.Abs(num) > 0.0001f)
				{
					ZoomAround(Zoom * Mathf.Exp(num), FromTopLeft(localPoint));
				}
				data.Use();
			}
		}

		public void OnInitializePotentialDrag(PointerEventData data)
		{
			data.useDragThreshold = true;
		}

		public void OnBeginDrag(PointerEventData data)
		{
			dragging = content != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, data.position, data.pressEventCamera, out dragFrom);
			if (dragging)
			{
				gliding = false;
			}
		}

		public void OnDrag(PointerEventData data)
		{
			if (dragging && RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, data.position, data.pressEventCamera, out var localPoint))
			{
				Pan(localPoint - dragFrom);
				dragFrom = localPoint;
			}
		}

		public void OnEndDrag(PointerEventData data)
		{
			dragging = false;
		}

		private void OnDisable()
		{
			dragging = (gliding = false);
		}

		private Vector2 FromTopLeft(Vector2 local)
		{
			return new Vector2(local.x - viewport.rect.xMin, local.y - viewport.rect.yMax);
		}

		private void Update()
		{
			if (content == null)
			{
				return;
			}
			float num = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
			if (gliding)
			{
				Vector2 vector = Vector2.Lerp(content.anchoredPosition, glideTo, 1f - Mathf.Exp(-16f * num));
				if ((vector - glideTo).sqrMagnitude < 0.25f)
				{
					vector = glideTo;
					gliding = false;
				}
				content.anchoredPosition = vector;
			}
			Gamepad current = Gamepad.current;
			if (current != null)
			{
				float num2 = current.rightTrigger.ReadValue() - current.leftTrigger.ReadValue();
				if (Mathf.Abs(num2) > 0.2f)
				{
					ZoomAroundCentre(Zoom * Mathf.Exp(num2 * 1.4f * num));
				}
			}
		}
	}
}
