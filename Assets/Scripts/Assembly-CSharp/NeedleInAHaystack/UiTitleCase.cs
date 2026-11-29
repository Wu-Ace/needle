using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;

namespace NeedleInAHaystack
{
	public static class UiTitleCase
	{
		private static readonly Dictionary<string, string> Cache = new Dictionary<string, string>();

		public static string Format(string value)
		{
			if (string.IsNullOrEmpty(value))
			{
				return value ?? string.Empty;
			}
			if (Cache.TryGetValue(value, out var value2))
			{
				return value2;
			}
			Match match = Regex.Match(value, "^([A-Za-z0-9]{1,4})\\s{2,}(\\S.*)$");
			if (match.Success)
			{
				string text = match.Groups[1].Value + "  " + Format(match.Groups[2].Value);
				if (Cache.Count >= 512)
				{
					Cache.Clear();
				}
				Cache[value] = text;
				return text;
			}
			StringBuilder stringBuilder = new StringBuilder(value.Length);
			bool flag = true;
			for (int i = 0; i < value.Length; i++)
			{
				char c = value[i];
				if (c == '<')
				{
					int num = value.IndexOf('>', i + 1);
					if (num >= 0)
					{
						string text2 = value.Substring(i + 1, num - i - 1).TrimStart('/');
						if (!text2.Equals("uppercase", StringComparison.OrdinalIgnoreCase) && !text2.Equals("lowercase", StringComparison.OrdinalIgnoreCase) && !text2.Equals("allcaps", StringComparison.OrdinalIgnoreCase) && !text2.Equals("smallcaps", StringComparison.OrdinalIgnoreCase))
						{
							stringBuilder.Append(value, i, num - i + 1);
						}
						i = num;
						continue;
					}
				}
				if (char.IsLetter(c))
				{
					c = (flag ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c));
					flag = false;
				}
				stringBuilder.Append(c);
			}
			string input = Regex.Replace(stringBuilder.ToString(), "\\bdiscord\\b", "Discord");
			input = Regex.Replace(input, "\\bhud\\b", "HUD");
			input = Regex.Replace(input, "\\bloot locker\\b", "Loot Locker", RegexOptions.IgnoreCase);
			input = Regex.Replace(input, "\\btikfinity\\b", "TikFinity", RegexOptions.IgnoreCase);
			if (Cache.Count >= 512)
			{
				Cache.Clear();
			}
			Cache[value] = input;
			return input;
		}

		public static void Apply(TMP_Text text, string value)
		{
			if (!(text == null))
			{
				text.fontStyle &= ~(FontStyles.LowerCase | FontStyles.UpperCase | FontStyles.SmallCaps);
				string text2 = Format(value);
				if (!string.Equals(text.text, text2, StringComparison.Ordinal))
				{
					text.text = text2;
				}
			}
		}

		public static bool IsAuthoredTitle(string name)
		{
			if (!string.IsNullOrEmpty(name))
			{
				if (!name.Equals("Title", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(" Title", StringComparison.OrdinalIgnoreCase) && !name.Equals("Heading", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(" Heading", StringComparison.OrdinalIgnoreCase) && !name.Equals("Header", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(" Header", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(" Label", StringComparison.OrdinalIgnoreCase))
				{
					return name.Equals("Product Name", StringComparison.OrdinalIgnoreCase);
				}
				return true;
			}
			return false;
		}

		public static bool IsActionButton(string id)
		{
			if (!string.IsNullOrEmpty(id) && !id.StartsWith("join_lobby_", StringComparison.Ordinal))
			{
				return !id.StartsWith("load_slot_", StringComparison.Ordinal);
			}
			return false;
		}
	}
}
