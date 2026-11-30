using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	public sealed class InputIconLibrary : ScriptableObject
	{
		[Serializable]
		public struct Entry
		{
			public string Token;

			public Sprite Sprite;
		}

		[SerializeField]
		private Entry[] entries = Array.Empty<Entry>();

		public void SetEntries(Entry[] value)
		{
			entries = value ?? Array.Empty<Entry>();
		}

		public bool TryGet(string token, out Sprite sprite)
		{
			token = token?.Trim();
			string text;
			switch (token?.ToUpperInvariant())
			{
			case "LEFTBUTTON":
			case "LEFT MOUSE BUTTON":
			case "LEFT CLICK":
				text = "LMB";
				break;
			case "RIGHTBUTTON":
			case "RIGHT MOUSE BUTTON":
			case "RIGHT CLICK":
				text = "RMB";
				break;
			case "MIDDLEBUTTON":
			case "MIDDLE MOUSE BUTTON":
			case "MIDDLE CLICK":
				text = "MMB";
				break;
			default:
				text = token;
				break;
			}
			token = text;
			if (!string.IsNullOrWhiteSpace(token))
			{
				for (int i = 0; i < entries.Length; i++)
				{
					if (string.Equals(entries[i].Token, token, StringComparison.OrdinalIgnoreCase) && entries[i].Sprite != null)
					{
						sprite = entries[i].Sprite;
						return true;
					}
				}
			}
			sprite = null;
			return false;
		}
	}
}
