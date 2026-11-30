using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NeedleInAHaystack
{
	public static class ControllerInputIcons
	{
		public const string ActionPrefix = "PAD_ACTION:";

		public const string ControlPrefix = "PAD_CONTROL:";

		private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>(StringComparer.Ordinal);

		public static string NativeToken(GameBindingAction action)
		{
			return "PAD_ACTION:" + action;
		}

		public static string ControlToken(string path)
		{
			return "PAD_CONTROL:" + ControlName(path).Replace('/', '.');
		}

		public static string Fallback(string token)
		{
			string text = null;
			if (token.StartsWith("PAD_ACTION:", StringComparison.Ordinal) && Enum.TryParse<GameBindingAction>(token.Substring("PAD_ACTION:".Length), out var result))
			{
				text = ((LocalPauseSettingsService.Instance != null) ? LocalPauseSettingsService.Instance.GetGamepadBindingPath(result) : LocalGamepadBindings.CreateDefaults().Get(result));
			}
			else if (token.StartsWith("PAD_CONTROL:", StringComparison.Ordinal))
			{
				text = "<Gamepad>/" + token.Substring("PAD_CONTROL:".Length).Replace('.', '/');
			}
			if (text != null)
			{
				return InputControlPath.ToHumanReadableString(text, InputControlPath.HumanReadableStringOptions.OmitDevice);
			}
			return token;
		}

		public static bool TryResolve(string token, out Sprite sprite)
		{
			sprite = null;
			if (string.IsNullOrEmpty(token))
			{
				return false;
			}
			string path;
			if (token.StartsWith("PAD_ACTION:", StringComparison.Ordinal) && Enum.TryParse<GameBindingAction>(token.Substring("PAD_ACTION:".Length), out var result))
			{
				LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
				path = ((instance != null) ? instance.GetGamepadBindingPath(result) : LocalGamepadBindings.CreateDefaults().Get(result));
			}
			else
			{
				if (!token.StartsWith("PAD_CONTROL:", StringComparison.Ordinal))
				{
					return false;
				}
				path = token.Substring("PAD_CONTROL:".Length).Replace('.', '/');
			}
			return TryLoad(NativeFile(CurrentFamily(), path), out sprite);
		}

		public static string CurrentFamily()
		{
			Gamepad current = Gamepad.current;
			if (current == null)
			{
				return "X";
			}
			string text = (current.layout + " " + current.description.product).ToLowerInvariant();
			if (text.Contains("dualsense") || text.Contains("ps5"))
			{
				return "P5";
			}
			if (text.Contains("dualshock") || text.Contains("ps4"))
			{
				return "P4";
			}
			if (text.Contains("switch") || text.Contains("joycon"))
			{
				return "S";
			}
			return "X";
		}

		internal static string NativeFile(string family, string path)
		{
			string text = ControlName(path).ToLowerInvariant();
			bool flag = family == "P4" || family == "P5";
			bool flag2 = family == "S";
			string text2 = text switch
			{
				"buttonsouth" => flag ? "Cross" : (flag2 ? "B" : "A_White"), 
				"buttoneast" => flag ? "Circle" : (flag2 ? "A" : "B_White"), 
				"buttonwest" => flag ? "Square" : (flag2 ? "Y" : "X_White"), 
				"buttonnorth" => flag ? "Triangle" : (flag2 ? "X" : "Y_White"), 
				"leftshoulder" => flag ? "L1" : "LB", 
				"rightshoulder" => flag ? "R1" : "RB", 
				"lefttrigger" => flag ? "L2" : "LT", 
				"righttrigger" => flag ? "R2" : "RT", 
				"leftstickpress" => flag2 ? "L" : ((family == "P5") ? "Left_Stick_Click_Alt" : "Left_Stick_Click"), 
				"rightstickpress" => flag2 ? "R" : ((family == "P5") ? "Right_Stick_Click_Alt" : "Right_Stick_Click"), 
				"leftstick" => "L_2D", 
				"rightstick" => "R_2D", 
				"start" => flag ? "Options" : (flag2 ? "Plus" : "Menu"), 
				"select" => flag ? "Share" : (flag2 ? "Minus" : "Share"), 
				"dpad" => "Dpad", 
				_ => null, 
			};
			if (text2 == null && (text.StartsWith("leftstick/") || text.StartsWith("rightstick/") || text.StartsWith("dpad/")))
			{
				string[] array = text.Split('/');
				string text3 = ((array[1] == "up" && !flag2 && array[0] != "dpad") ? "UP" : (((array[1] == "up") & flag) ? "UP" : (char.ToUpperInvariant(array[1][0]) + array[1].Substring(1))));
				text2 = ((array[0] == "dpad") ? "Dpad" : ((array[0] == "leftstick") ? "L" : "R")) + "_" + text3;
			}
			if (text2 != null)
			{
				return "T_" + family + "_" + text2 + "_Light";
			}
			return null;
		}

		private static string ControlName(string path)
		{
			if (string.IsNullOrEmpty(path))
			{
				return string.Empty;
			}
			int num = path.IndexOf('>');
			if (num >= 0)
			{
				return path.Substring(num + 1).TrimStart('/');
			}
			if (path.StartsWith("/", StringComparison.Ordinal))
			{
				int num2 = path.IndexOf('/', 1);
				if (num2 > 0)
				{
					return path.Substring(num2 + 1);
				}
			}
			return path;
		}

		public static bool TrySteamOrigin(string origin, out Sprite sprite)
		{
			sprite = null;
			string text = SteamOriginFile(origin);
			if (text != null)
			{
				return TryLoad(text, out sprite);
			}
			return false;
		}

		internal static string SteamOriginFile(string origin)
		{
			if (string.IsNullOrEmpty(origin))
			{
				return null;
			}
			string text = origin.Replace("k_EInputActionOrigin_", string.Empty);
			int num = text.IndexOf('_');
			if (num < 0)
			{
				return null;
			}
			string text2 = text.Substring(0, num) switch
			{
				"PS4" => "P4", 
				"PS5" => "P5", 
				"XBoxOne" => "X", 
				"XBox360" => "X", 
				"Switch" => "S", 
				_ => null, 
			};
			if (text2 == null)
			{
				return null;
			}
			string text3 = text.Substring(num + 1);
			bool flag = text2 == "P4" || text2 == "P5";
			string text4;
			switch (text3)
			{
			case "A":
				text4 = ((text2 == "S") ? "buttonEast" : "buttonSouth");
				break;
			case "B":
				text4 = ((text2 == "S") ? "buttonSouth" : "buttonEast");
				break;
			case "X":
				text4 = (flag ? "buttonSouth" : ((text2 == "S") ? "buttonNorth" : "buttonWest"));
				break;
			case "Y":
				text4 = ((text2 == "S") ? "buttonWest" : "buttonNorth");
				break;
			case "Cross":
				text4 = "buttonSouth";
				break;
			case "Circle":
				text4 = "buttonEast";
				break;
			case "Square":
				text4 = "buttonWest";
				break;
			case "Triangle":
				text4 = "buttonNorth";
				break;
			case "LeftBumper":
				text4 = "leftShoulder";
				break;
			case "RightBumper":
				text4 = "rightShoulder";
				break;
			case "LeftTrigger_Pull":
			case "LeftTrigger_Click":
				text4 = "leftTrigger";
				break;
			case "RightTrigger_Pull":
			case "RightTrigger_Click":
				text4 = "rightTrigger";
				break;
			case "LeftStick_Click":
				text4 = "leftStickPress";
				break;
			case "RightStick_Click":
				text4 = "rightStickPress";
				break;
			case "LeftStick_Move":
				text4 = "leftStick";
				break;
			case "RightStick_Move":
				text4 = "rightStick";
				break;
			case "Start":
			case "Menu":
			case "Option":
			case "Options":
			case "Plus":
				text4 = "start";
				break;
			case "Back":
			case "View":
			case "Share":
			case "Create":
			case "Minus":
				text4 = "select";
				break;
			case "DPad_Move":
				text4 = "dpad";
				break;
			default:
				text4 = null;
				break;
			}
			string text5 = text4;
			string[] array = new string[4] { "North", "South", "West", "East" };
			foreach (string text6 in array)
			{
				string text7 = text6 switch
				{
					"North" => "up", 
					"South" => "down", 
					"West" => "left", 
					_ => "right", 
				};
				if (text3 == "DPad_" + text6)
				{
					text5 = "dpad/" + text7;
				}
				if (text3 == "LeftStick_DPad" + text6)
				{
					text5 = "leftStick/" + text7;
				}
				if (text3 == "RightStick_DPad" + text6)
				{
					text5 = "rightStick/" + text7;
				}
			}
			if (flag && text3.Contains("Pad") && text5 == null)
			{
				return "T_" + text2 + "_Touch_Pad_Light";
			}
			if (text5 != null)
			{
				return NativeFile(text2, text5);
			}
			return null;
		}

		private static bool TryLoad(string name, out Sprite sprite)
		{
			sprite = null;
			if (string.IsNullOrEmpty(name))
			{
				return false;
			}
			if (!sprites.TryGetValue(name, out sprite))
			{
				sprites[name] = (sprite = global::RecoveryArt.LoadSprite("UI/InputGlyphs/" + name));
			}
			return sprite != null;
		}
	}
}
