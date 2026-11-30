using System;
using System.Collections.Generic;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class LocalGamepadBindings
	{
		public string moveForward = "<Gamepad>/leftStick/up";

		public string moveBackward = "<Gamepad>/leftStick/down";

		public string moveLeft = "<Gamepad>/leftStick/left";

		public string moveRight = "<Gamepad>/leftStick/right";

		public string sprint = "<Gamepad>/leftStickPress";

		public string jump = "<Gamepad>/buttonSouth";

		public string crouch = "<Gamepad>/buttonEast";

		public string interact = "<Gamepad>/buttonWest";

		public string leftGrab = "<Gamepad>/leftTrigger";

		public string rightGrab = "<Gamepad>/rightTrigger";

		public string rotateHeldObject = "<Gamepad>/rightShoulder";

		public string reachIn = "<Gamepad>/dpad/down";

		public string reachOut = "<Gamepad>/dpad/up";

		public string pushToTalk = "<Gamepad>/dpad/down";

		public string reset = "<Gamepad>/dpad/right";

		public string pause = "<Gamepad>/start";

		public string configure = "<Gamepad>/buttonNorth";

		public LocalGamepadBindings Clone()
		{
			LocalGamepadBindings localGamepadBindings = new LocalGamepadBindings();
			foreach (GameBindingAction value in Enum.GetValues(typeof(GameBindingAction)))
			{
				localGamepadBindings.Set(value, Get(value));
			}
			return localGamepadBindings;
		}

		public string Get(GameBindingAction action)
		{
			return action switch
			{
				GameBindingAction.MoveForward => moveForward, 
				GameBindingAction.MoveBackward => moveBackward, 
				GameBindingAction.MoveLeft => moveLeft, 
				GameBindingAction.MoveRight => moveRight, 
				GameBindingAction.Sprint => sprint, 
				GameBindingAction.Jump => jump, 
				GameBindingAction.Crouch => crouch, 
				GameBindingAction.Interact => interact, 
				GameBindingAction.LeftGrab => leftGrab, 
				GameBindingAction.RightGrab => rightGrab, 
				GameBindingAction.RotateHeldObject => rotateHeldObject, 
				GameBindingAction.ReachIn => reachIn, 
				GameBindingAction.ReachOut => reachOut, 
				GameBindingAction.PushToTalk => pushToTalk, 
				GameBindingAction.Reset => reset, 
				GameBindingAction.Pause => pause, 
				GameBindingAction.Configure => configure, 
				_ => throw new ArgumentOutOfRangeException("action", action, null), 
			};
		}

		public void Set(GameBindingAction action, string controlPath)
		{
			switch (action)
			{
			case GameBindingAction.MoveForward:
				moveForward = controlPath;
				break;
			case GameBindingAction.MoveBackward:
				moveBackward = controlPath;
				break;
			case GameBindingAction.MoveLeft:
				moveLeft = controlPath;
				break;
			case GameBindingAction.MoveRight:
				moveRight = controlPath;
				break;
			case GameBindingAction.Sprint:
				sprint = controlPath;
				break;
			case GameBindingAction.Jump:
				jump = controlPath;
				break;
			case GameBindingAction.Crouch:
				crouch = controlPath;
				break;
			case GameBindingAction.Interact:
				interact = controlPath;
				break;
			case GameBindingAction.LeftGrab:
				leftGrab = controlPath;
				break;
			case GameBindingAction.RightGrab:
				rightGrab = controlPath;
				break;
			case GameBindingAction.RotateHeldObject:
				rotateHeldObject = controlPath;
				break;
			case GameBindingAction.ReachIn:
				reachIn = controlPath;
				break;
			case GameBindingAction.ReachOut:
				reachOut = controlPath;
				break;
			case GameBindingAction.PushToTalk:
				pushToTalk = controlPath;
				break;
			case GameBindingAction.Reset:
				reset = controlPath;
				break;
			case GameBindingAction.Pause:
				pause = controlPath;
				break;
			case GameBindingAction.Configure:
				configure = controlPath;
				break;
			default:
				throw new ArgumentOutOfRangeException("action", action, null);
			}
		}

		public bool TrySetUnique(GameBindingAction action, string controlPath, out GameBindingAction conflictingAction)
		{
			string text = NormalizePath(controlPath);
			foreach (GameBindingAction value in Enum.GetValues(typeof(GameBindingAction)))
			{
				if (GameBindingAvailability.IsCurrent(value) && value != action && string.Equals(NormalizePath(Get(value)), text, StringComparison.OrdinalIgnoreCase))
				{
					conflictingAction = value;
					return false;
				}
			}
			Set(action, text);
			conflictingAction = GameBindingAction.MoveForward;
			return true;
		}

		public bool TryFindDuplicate(out GameBindingAction first, out GameBindingAction second)
		{
			Dictionary<string, GameBindingAction> dictionary = new Dictionary<string, GameBindingAction>(StringComparer.OrdinalIgnoreCase);
			foreach (GameBindingAction value in Enum.GetValues(typeof(GameBindingAction)))
			{
				if (GameBindingAvailability.IsCurrent(value))
				{
					string key = NormalizePath(Get(value));
					if (dictionary.TryGetValue(key, out first))
					{
						second = value;
						return true;
					}
					dictionary.Add(key, value);
				}
			}
			first = GameBindingAction.MoveForward;
			second = GameBindingAction.MoveForward;
			return false;
		}

		public static LocalGamepadBindings CreateDefaults()
		{
			return new LocalGamepadBindings();
		}

		internal void Normalize()
		{
			LocalGamepadBindings localGamepadBindings = CreateDefaults();
			foreach (GameBindingAction value in Enum.GetValues(typeof(GameBindingAction)))
			{
				string text = NormalizePath(Get(value));
				Set(value, string.IsNullOrEmpty(text) ? localGamepadBindings.Get(value) : text);
			}
			if (string.Equals(pushToTalk, "<Gamepad>/leftShoulder", StringComparison.OrdinalIgnoreCase))
			{
				pushToTalk = localGamepadBindings.pushToTalk;
			}
		}

		private static string NormalizePath(string controlPath)
		{
			return controlPath?.Trim() ?? string.Empty;
		}
	}
}
