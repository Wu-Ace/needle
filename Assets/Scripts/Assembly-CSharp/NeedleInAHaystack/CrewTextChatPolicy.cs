using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class CrewTextChatPolicy
	{
		public const int MaximumLength = 120;

		public const int ClosedLines = 6;

		public const int HistoryLines = 12;

		public const float FadeInSeconds = 0.2f;

		public const float HoldSeconds = 9f;

		public const float FadeOutSeconds = 1.6f;

		public const int BurstMessages = 4;

		public const double BurstWindowSeconds = 5.0;

		public const double MinimumGapSeconds = 0.35;

		public static string Sanitize(string text)
		{
			if (string.IsNullOrEmpty(text))
			{
				return string.Empty;
			}
			char[] array = new char[Math.Min(text.Length, 120)];
			int num = 0;
			bool flag = true;
			for (int i = 0; i < text.Length; i++)
			{
				if (num >= array.Length)
				{
					break;
				}
				char c = text[i];
				if (char.IsControl(c) || char.IsWhiteSpace(c))
				{
					if (!flag)
					{
						array[num++] = ' ';
						flag = true;
					}
				}
				else if (char.IsHighSurrogate(c))
				{
					if (i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
					{
						if (num + 2 > array.Length)
						{
							break;
						}
						array[num++] = c;
						array[num++] = text[++i];
						flag = false;
					}
				}
				else if (!char.IsLowSurrogate(c))
				{
					array[num++] = c;
					flag = false;
				}
			}
			return new string(array, 0, num).Trim();
		}

		public static string EscapeRichText(string text)
		{
			if (!string.IsNullOrEmpty(text))
			{
				return text.Replace("<", "<noparse><</noparse>");
			}
			return string.Empty;
		}

		public static float Alpha(float age, bool open)
		{
			if (open)
			{
				return 1f;
			}
			if (age < 0f)
			{
				return 0f;
			}
			if (age < 0.2f)
			{
				return age / 0.2f;
			}
			if (age < 9f)
			{
				return 1f;
			}
			return Mathf.Clamp01(1f - (age - 9f) / 1.6f);
		}

		public static Color NameColor(Color suit)
		{
			return Color.Lerp(new Color(suit.r, suit.g, suit.b, 1f), Color.white, 0.4f);
		}
	}
}
