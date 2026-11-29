using UnityEngine;
using UnityEngine.EventSystems;

namespace NeedleInAHaystack
{
	internal sealed class LootLockerSlotDrag : MonoBehaviour, IBeginDragHandler, IEventSystemHandler, IDragHandler, IEndDragHandler
	{
		private HopperSettingsMenu menu;

		private int slot;

		internal void Configure(HopperSettingsMenu owner, int index)
		{
			menu = owner;
			slot = index;
		}

		public void OnBeginDrag(PointerEventData data)
		{
			menu?.BeginLootDrag(slot, data);
		}

		public void OnDrag(PointerEventData data)
		{
			menu?.MoveLootDrag(data);
		}

		public void OnEndDrag(PointerEventData data)
		{
			menu?.CancelLootDrag();
		}
	}
}
