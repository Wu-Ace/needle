using UnityEngine;
using UnityEngine.EventSystems;

namespace NeedleInAHaystack
{
	internal sealed class PaintingCanvasInput : MonoBehaviour, IPointerDownHandler, IEventSystemHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
	{
		private HopperSettingsMenu menu;

		internal void Configure(HopperSettingsMenu owner)
		{
			menu = owner;
		}

		public void OnInitializePotentialDrag(PointerEventData data)
		{
			data.useDragThreshold = false;
		}

		public void OnPointerDown(PointerEventData data)
		{
			menu?.BeginPaint(data);
		}

		public void OnDrag(PointerEventData data)
		{
			menu?.DragPaint(data);
		}

		public void OnPointerUp(PointerEventData data)
		{
			menu?.EndPaint();
		}
	}
}
