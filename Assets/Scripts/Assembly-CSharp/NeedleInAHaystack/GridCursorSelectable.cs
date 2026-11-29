using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NeedleInAHaystack
{
	public sealed class GridCursorSelectable : Selectable, ISubmitHandler, IEventSystemHandler, ICancelHandler
	{
		private static int releasedFrame = -1;

		public Action<Vector2Int> Step;

		public static GridCursorSelectable Editing { get; private set; }

		public static bool CapturesBack
		{
			get
			{
				if (!(Editing != null))
				{
					return Time.frameCount == releasedFrame;
				}
				return true;
			}
		}

		public static GridCursorSelectable Attach(GameObject target, Action<Vector2Int> step)
		{
			GridCursorSelectable gridCursorSelectable = target.GetComponent<GridCursorSelectable>() ?? target.AddComponent<GridCursorSelectable>();
			gridCursorSelectable.transition = Transition.None;
			if (gridCursorSelectable.targetGraphic != null)
			{
				gridCursorSelectable.targetGraphic.canvasRenderer.SetColor(Color.white);
			}
			gridCursorSelectable.targetGraphic = null;
			gridCursorSelectable.Step = step;
			return gridCursorSelectable;
		}

		public override void OnMove(AxisEventData eventData)
		{
			if (Editing != this)
			{
				base.OnMove(eventData);
				return;
			}
			Vector2Int vector2Int = eventData.moveDir switch
			{
				MoveDirection.Left => Vector2Int.left, 
				MoveDirection.Right => Vector2Int.right, 
				MoveDirection.Up => Vector2Int.up, 
				MoveDirection.Down => Vector2Int.down, 
				_ => Vector2Int.zero, 
			};
			if (vector2Int != Vector2Int.zero)
			{
				Step?.Invoke(vector2Int);
			}
			eventData.Use();
		}

		public void OnSubmit(BaseEventData eventData)
		{
			if (Editing == this)
			{
				Finish();
			}
			else if (IsInteractable())
			{
				Editing = this;
				GameplayEventSfx.PlayUiPressed();
			}
		}

		public void OnCancel(BaseEventData eventData)
		{
			if (Editing == this)
			{
				Finish();
			}
		}

		public override void OnDeselect(BaseEventData eventData)
		{
			if (Editing == this)
			{
				Finish();
			}
			base.OnDeselect(eventData);
		}

		private void Update()
		{
			if (Editing == this && SteamInputRuntime.Instance != null && SteamInputRuntime.Instance.MenuBackPressedThisFrame)
			{
				Finish();
			}
		}

		protected override void OnDisable()
		{
			if (Editing == this)
			{
				Finish();
			}
			base.OnDisable();
		}

		private static void Finish()
		{
			Editing = null;
			releasedFrame = Time.frameCount;
		}
	}
}
