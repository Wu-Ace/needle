using System;
using System.Collections.Generic;
using System.Globalization;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class LocalStreamerKeyBindings
	{
		public const int KeyCount = 25;

		public const int ShowKeysIndex = 24;

		public const int ExtraEventCount = 10;

		public const int AllKeyCount = 35;

		public string addHay = "<Keyboard>/numpad1";

		public string removeHay = "<Keyboard>/numpad2";

		public string tornado = "<Keyboard>/numpad3";

		public string storm = "<Keyboard>/numpad4";

		public string needleRain = "<Keyboard>/numpad5";

		public string supplyCrate = "<Keyboard>/numpad6";

		public string addMoney = "<Keyboard>/numpadPlus";

		public string removeMoney = "<Keyboard>/numpadMinus";

		public string resetMoney = "<Keyboard>/numpadMultiply";

		public string slowMovement = "<Keyboard>/numpad7";

		public string speedBoost = "<Keyboard>/numpad8";

		public string noUpgrades = "<Keyboard>/numpad9";

		public string showKeys = "<Keyboard>/numpad0";

		public string resetHaystack = "<Keyboard>/numpadDivide";

		public string saveHaystack = "<Keyboard>/numpadPeriod";

		public string beeSwarm = string.Empty;

		public string hotPotato = string.Empty;

		public string airstrike = string.Empty;

		public string launchStreamer = string.Empty;

		public string pillTrip = string.Empty;

		public string snakes = string.Empty;

		public string luckyHay = string.Empty;

		public string firstAid = string.Empty;

		public string moonJump = string.Empty;

		public string nightfall = string.Empty;

		public LocalStreamerExtraEvent[] extraEvents = CreateExtraEvents();

		public const string ExtraEventLabel = "Extra event {0}";

		public const string ExtraEventKeyLabel = "Extra event {0} key";

		private static readonly int[] NormalizeOrder = BuildNormalizeOrder();

		public static LocalStreamerKeyBindings CreateDefaults()
		{
			return new LocalStreamerKeyBindings();
		}

		private static LocalStreamerExtraEvent[] CreateExtraEvents()
		{
			LocalStreamerExtraEvent[] array = new LocalStreamerExtraEvent[10];
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = new LocalStreamerExtraEvent();
			}
			return array;
		}

		public static bool IsExtraKey(int key)
		{
			if (key >= 25)
			{
				return key < 35;
			}
			return false;
		}

		public LocalStreamerExtraEvent ExtraEvent(int key)
		{
			if (!IsExtraKey(key) || extraEvents == null || key - 25 >= extraEvents.Length)
			{
				return null;
			}
			return extraEvents[key - 25];
		}

		public static string KeyName(int key)
		{
			if (key != 24)
			{
				if (!IsExtraKey(key))
				{
					return StreamerEffects.Name((StreamerEffect)Math.Clamp(key, 0, 23));
				}
				return ExtraEventName(key - 25);
			}
			return "Show the streamer keys";
		}

		public static string ExtraEventName(int index)
		{
			return string.Format(CultureInfo.InvariantCulture, "Extra event {0}", index + 1);
		}

		private static int[] BuildNormalizeOrder()
		{
			List<int> list = new List<int>
			{
				0, 1, 2, 3, 4, 5, 6, 7, 8, 9,
				10, 11, 24, 12, 13
			};
			for (int i = 14; i < 24; i++)
			{
				list.Add(i);
			}
			for (int j = 25; j < 35; j++)
			{
				list.Add(j);
			}
			return list.ToArray();
		}

		public LocalStreamerKeyBindings Clone()
		{
			LocalStreamerKeyBindings localStreamerKeyBindings = new LocalStreamerKeyBindings();
			for (int i = 0; i < 25; i++)
			{
				localStreamerKeyBindings.Set(i, Get(i));
			}
			for (int j = 0; j < 10; j++)
			{
				localStreamerKeyBindings.extraEvents[j] = ((extraEvents != null && j < extraEvents.Length && extraEvents[j] != null) ? extraEvents[j].Clone() : new LocalStreamerExtraEvent());
			}
			return localStreamerKeyBindings;
		}

		public string Get(int key)
		{
			switch (key)
			{
			case 0:
				return addHay;
			case 1:
				return removeHay;
			case 2:
				return tornado;
			case 3:
				return storm;
			case 4:
				return needleRain;
			case 5:
				return supplyCrate;
			case 6:
				return addMoney;
			case 7:
				return removeMoney;
			case 8:
				return resetMoney;
			case 9:
				return slowMovement;
			case 10:
				return speedBoost;
			case 11:
				return noUpgrades;
			case 12:
				return resetHaystack;
			case 13:
				return saveHaystack;
			case 14:
				return beeSwarm;
			case 15:
				return hotPotato;
			case 16:
				return airstrike;
			case 17:
				return launchStreamer;
			case 18:
				return pillTrip;
			case 19:
				return snakes;
			case 20:
				return luckyHay;
			case 21:
				return firstAid;
			case 22:
				return moonJump;
			case 23:
				return nightfall;
			case 24:
				return showKeys;
			default:
				if (IsExtraKey(key))
				{
					return ExtraEvent(key)?.key ?? string.Empty;
				}
				throw new ArgumentOutOfRangeException("key", key, null);
			}
		}

		public void Set(int key, string controlPath)
		{
			switch (key)
			{
			case 0:
				addHay = controlPath;
				return;
			case 1:
				removeHay = controlPath;
				return;
			case 2:
				tornado = controlPath;
				return;
			case 3:
				storm = controlPath;
				return;
			case 4:
				needleRain = controlPath;
				return;
			case 5:
				supplyCrate = controlPath;
				return;
			case 6:
				addMoney = controlPath;
				return;
			case 7:
				removeMoney = controlPath;
				return;
			case 8:
				resetMoney = controlPath;
				return;
			case 9:
				slowMovement = controlPath;
				return;
			case 10:
				speedBoost = controlPath;
				return;
			case 11:
				noUpgrades = controlPath;
				return;
			case 12:
				resetHaystack = controlPath;
				return;
			case 13:
				saveHaystack = controlPath;
				return;
			case 14:
				beeSwarm = controlPath;
				return;
			case 15:
				hotPotato = controlPath;
				return;
			case 16:
				airstrike = controlPath;
				return;
			case 17:
				launchStreamer = controlPath;
				return;
			case 18:
				pillTrip = controlPath;
				return;
			case 19:
				snakes = controlPath;
				return;
			case 20:
				luckyHay = controlPath;
				return;
			case 21:
				firstAid = controlPath;
				return;
			case 22:
				moonJump = controlPath;
				return;
			case 23:
				nightfall = controlPath;
				return;
			case 24:
				showKeys = controlPath;
				return;
			}
			if (!IsExtraKey(key))
			{
				throw new ArgumentOutOfRangeException("key", key, null);
			}
			EnsureExtraEvents();
			extraEvents[key - 25].key = controlPath ?? string.Empty;
		}

		public bool TrySetUnique(int key, string controlPath, LocalGameKeyBindings gameplay, out string conflict)
		{
			string text = NormalizePath(controlPath);
			conflict = null;
			if (text.Length == 0)
			{
				return false;
			}
			if (gameplay != null)
			{
				foreach (GameBindingAction value in Enum.GetValues(typeof(GameBindingAction)))
				{
					if (GameBindingAvailability.IsCurrent(value) && SamePath(gameplay.Get(value), text))
					{
						conflict = value.ToString();
						return false;
					}
				}
			}
			for (int i = 0; i < 35; i++)
			{
				if (i != key && SamePath(Get(i), text))
				{
					conflict = KeyName(i);
					return false;
				}
			}
			Set(key, text);
			return true;
		}

		public void Normalize(LocalGameKeyBindings gameplay)
		{
			EnsureExtraEvents();
			LocalStreamerExtraEvent[] array = extraEvents;
			for (int i = 0; i < array.Length; i++)
			{
				array[i].Normalize();
			}
			for (int j = 0; j < NormalizeOrder.Length; j++)
			{
				int key = NormalizeOrder[j];
				string text = NormalizePath(Get(key));
				bool flag = false;
				if (text.Length > 0 && gameplay != null)
				{
					foreach (GameBindingAction value in Enum.GetValues(typeof(GameBindingAction)))
					{
						if (GameBindingAvailability.IsCurrent(value) && SamePath(gameplay.Get(value), text))
						{
							flag = true;
							break;
						}
					}
				}
				for (int k = 0; k < j; k++)
				{
					if (flag)
					{
						break;
					}
					if (text.Length <= 0)
					{
						break;
					}
					if (SamePath(Get(NormalizeOrder[k]), text))
					{
						flag = true;
					}
				}
				Set(key, flag ? string.Empty : text);
			}
		}

		private void EnsureExtraEvents()
		{
			if (extraEvents != null && extraEvents.Length == 10 && Array.TrueForAll(extraEvents, (LocalStreamerExtraEvent e) => e != null))
			{
				return;
			}
			LocalStreamerExtraEvent[] array = CreateExtraEvents();
			int num = 0;
			while (extraEvents != null && num < Math.Min(extraEvents.Length, 10))
			{
				if (extraEvents[num] != null)
				{
					array[num] = extraEvents[num];
				}
				num++;
			}
			extraEvents = array;
		}

		private static bool SamePath(string a, string b)
		{
			if (string.Equals(NormalizePath(a), NormalizePath(b), StringComparison.OrdinalIgnoreCase))
			{
				return NormalizePath(a).Length > 0;
			}
			return false;
		}

		private static string NormalizePath(string controlPath)
		{
			return controlPath?.Trim() ?? string.Empty;
		}
	}
}
