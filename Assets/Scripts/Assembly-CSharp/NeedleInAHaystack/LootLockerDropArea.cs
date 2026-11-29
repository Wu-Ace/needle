using UnityEngine;
using UnityEngine.EventSystems;

namespace NeedleInAHaystack
{
	internal sealed class LootLockerDropArea : MonoBehaviour, IDropHandler, IEventSystemHandler, IPointerEnterHandler, IPointerExitHandler
	{
		private HopperSettingsMenu menu;

		internal void Configure(HopperSettingsMenu owner)
		{
			menu = owner;
		}

		public void OnDrop(PointerEventData data)
		{
			menu?.DropDraggedLoot();
		}

		public void OnPointerEnter(PointerEventData data)
		{
			menu?.SetLootDropHover(hover: true);
		}

		public void OnPointerExit(PointerEventData data)
		{
			menu?.SetLootDropHover(hover: false);
		}
	}
}
