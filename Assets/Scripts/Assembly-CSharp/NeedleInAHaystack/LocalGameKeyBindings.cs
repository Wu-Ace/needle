using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class LocalGameKeyBindings
	{
		public string moveForward = "<Keyboard>/w";

		public string moveBackward = "<Keyboard>/s";

		public string moveLeft = "<Keyboard>/a";

		public string moveRight = "<Keyboard>/d";

		public string sprint = "<Keyboard>/leftShift";

		public string jump = "<Keyboard>/space";

		public string crouch = "<Keyboard>/leftCtrl";

		public string interact = "<Keyboard>/e";

		public string leftGrab = "<Mouse>/leftButton";

		public string rightGrab = "<Mouse>/rightButton";

		public string rotateHeldObject = "<Keyboard>/r";

		public string reachIn = "<Mouse>/scroll/down";

		public string reachOut = "<Mouse>/scroll/up";

		public string pushToTalk = "<Keyboard>/t";

		public string reset = "<Keyboard>/backspace";

		public string pause = "<Keyboard>/escape";

		public string configure = "<Keyboard>/f";

		public LocalGameKeyBindings Clone()
		{
			return new LocalGameKeyBindings
			{
				moveForward = moveForward,
				moveBackward = moveBackward,
				moveLeft = moveLeft,
				moveRight = moveRight,
				sprint = sprint,
				jump = jump,
				crouch = crouch,
				interact = interact,
				leftGrab = leftGrab,
				rightGrab = rightGrab,
				rotateHeldObject = rotateHeldObject,
				reachIn = reachIn,
				reachOut = reachOut,
				pushToTalk = pushToTalk,
				reset = reset,
				pause = pause,
				configure = configure
			};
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

		public static LocalGameKeyBindings CreateDefaults()
		{
			return new LocalGameKeyBindings();
		}

		internal void Normalize()
		{
			LocalGameKeyBindings localGameKeyBindings = CreateDefaults();
			foreach (GameBindingAction value in Enum.GetValues(typeof(GameBindingAction)))
			{
				string text = NormalizePath(Get(value));
				Set(value, string.IsNullOrEmpty(text) ? localGameKeyBindings.Get(value) : text);
			}
		}

		private static string NormalizePath(string controlPath)
		{
			return controlPath?.Trim() ?? string.Empty;
		}
	}
}
