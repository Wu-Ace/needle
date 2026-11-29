using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class MenuFocusRing : MonoBehaviour, ISelectHandler, IEventSystemHandler, IDeselectHandler
	{
		internal static readonly Color RingColor = Color.white;

		private Image ring;

		public static MenuFocusRing Attach(Selectable control, Sprite outline)
		{
			if (control == null || outline == null)
			{
				return null;
			}
			MenuFocusRing component = control.GetComponent<MenuFocusRing>();
			if (component != null)
			{
				return component;
			}
			MenuFocusRing menuFocusRing = control.gameObject.AddComponent<MenuFocusRing>();
			RectTransform rectTransform = (RectTransform)new GameObject("Focus ring", typeof(RectTransform), typeof(Image)).transform;
			rectTransform.SetParent(control.transform, worldPositionStays: false);
			rectTransform.anchorMin = Vector2.zero;
			rectTransform.anchorMax = Vector2.one;
			rectTransform.offsetMin = new Vector2(-7f, -7f);
			rectTransform.offsetMax = new Vector2(7f, 7f);
			menuFocusRing.ring = rectTransform.GetComponent<Image>();
			menuFocusRing.ring.sprite = outline;
			menuFocusRing.ring.type = Image.Type.Sliced;
			menuFocusRing.ring.pixelsPerUnitMultiplier = 0.55f;
			menuFocusRing.ring.color = RingColor;
			menuFocusRing.ring.raycastTarget = false;
			menuFocusRing.ring.enabled = false;
			return menuFocusRing;
		}

		public void OnSelect(BaseEventData data)
		{
			if (ring != null)
			{
				ring.enabled = !(data is PointerEventData) && !ControllerFocusBox.Active;
			}
		}

		public void OnDeselect(BaseEventData data)
		{
			if (ring != null)
			{
				ring.enabled = false;
			}
		}

		private void Update()
		{
			if (!(ring == null) && ring.enabled)
			{
				Mouse current = Mouse.current;
				if (current != null && current.delta.ReadValue().sqrMagnitude > 4f)
				{
					ring.enabled = false;
				}
			}
		}

		private void OnDisable()
		{
			if (ring != null)
			{
				ring.enabled = false;
			}
		}
	}
}
