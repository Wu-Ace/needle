using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class MenuRowHover : MonoBehaviour, IPointerEnterHandler, IEventSystemHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
	{
		private Action<int, bool> changed;

		private int row;

		private bool pointer;

		public static void Attach(GameObject target, int row, bool pointer, Action<int, bool> changed)
		{
			if (!(target == null))
			{
				MenuRowHover menuRowHover = target.GetComponent<MenuRowHover>();
				if (menuRowHover == null)
				{
					menuRowHover = target.AddComponent<MenuRowHover>();
				}
				menuRowHover.row = row;
				menuRowHover.pointer = pointer;
				menuRowHover.changed = changed;
			}
		}

		public void OnPointerEnter(PointerEventData data)
		{
			if (pointer)
			{
				changed?.Invoke(row, arg2: true);
			}
		}

		public void OnPointerExit(PointerEventData data)
		{
			if (pointer)
			{
				changed?.Invoke(row, arg2: false);
			}
		}

		public void OnSelect(BaseEventData data)
		{
			if (!pointer && !(data is PointerEventData))
			{
				changed?.Invoke(row, arg2: true);
			}
		}

		public void OnDeselect(BaseEventData data)
		{
			if (!pointer)
			{
				changed?.Invoke(row, arg2: false);
			}
		}

		private void OnDisable()
		{
			changed?.Invoke(row, arg2: false);
		}
	}
}
