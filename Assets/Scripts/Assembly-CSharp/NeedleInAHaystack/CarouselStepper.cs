using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class CarouselStepper : MonoBehaviour, IMoveHandler, IEventSystemHandler
	{
		private Button previous;

		private Button next;

		public RectTransform PreviousRect
		{
			get
			{
				if (!(previous != null))
				{
					return null;
				}
				return (RectTransform)previous.transform;
			}
		}

		public RectTransform NextRect
		{
			get
			{
				if (!(next != null))
				{
					return null;
				}
				return (RectTransform)next.transform;
			}
		}

		public static int Install(Transform root)
		{
			if (root == null)
			{
				return 0;
			}
			int num = 0;
			Button[] componentsInChildren = root.GetComponentsInChildren<Button>(includeInactive: true);
			foreach (Button button in componentsInChildren)
			{
				if (!button.name.EndsWith("_prev"))
				{
					continue;
				}
				string text = button.name.Substring(0, button.name.Length - 5);
				Transform parent = button.transform.parent;
				Button button2 = ((!(parent != null)) ? null : parent.Find(text + "_next")?.GetComponent<Button>());
				if (!(button2 == null))
				{
					Attach(button, button, button2);
					Attach(button2, button, button2);
					Selectable selectable = parent.Find(text)?.GetComponent<Selectable>() ?? parent.Find("Value Pill")?.GetComponent<Selectable>();
					if (selectable != null)
					{
						Attach(selectable, button, button2);
					}
					num++;
				}
			}
			componentsInChildren = root.GetComponentsInChildren<Button>(includeInactive: true);
			foreach (Button button3 in componentsInChildren)
			{
				if (button3.name == "Value Pill" && button3.GetComponent<CarouselStepper>() == null)
				{
					Attach(button3, button3, button3);
					num++;
				}
			}
			return num;
		}

		private static void Attach(Selectable control, Button previous, Button next)
		{
			CarouselStepper obj = control.GetComponent<CarouselStepper>() ?? control.gameObject.AddComponent<CarouselStepper>();
			obj.previous = previous;
			obj.next = next;
			Navigation navigation = control.navigation;
			if (navigation.mode == Navigation.Mode.Automatic)
			{
				navigation.mode = Navigation.Mode.Vertical;
				control.navigation = navigation;
			}
		}

		public void OnMove(AxisEventData eventData)
		{
			Button button = ((eventData.moveDir == MoveDirection.Left) ? previous : ((eventData.moveDir == MoveDirection.Right) ? next : null));
			if (!(button == null) && button.isActiveAndEnabled && button.IsInteractable())
			{
				button.onClick.Invoke();
				eventData.Use();
			}
		}
	}
}
