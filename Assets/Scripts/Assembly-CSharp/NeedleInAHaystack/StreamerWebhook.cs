using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace NeedleInAHaystack
{
	internal static class StreamerWebhook
	{
		public const int TokenLength = 32;

		public const int MaximumCount = 20;

		public const int MaximumNameLength = 24;

		public const int RateBurst = 60;

		public const double RatePerSecond = 30.0;

		private static readonly string[] EffectSlugs = new string[24]
		{
			"add-hay", "remove-hay", "tornado", "storm", "needle-rain", "supply-crate", "add-money", "remove-money", "reset-money", "slow-down",
			"speed-up", "lock-upgrades", "reset-haystack", "save-haystack", "bee-swarm", "lit-bomb", "airstrike", "launch-streamer", "pill-trip", "snakes",
			"lucky-hay", "first-aid", "moon-jump", "nightfall"
		};

		private const string ExtraSlugPrefix = "extra-";

		private static readonly string[] ViewerFields = new string[6] { "viewer", "user", "name", "nickname", "username", "uniqueId" };

		private static readonly string[] GiftFields = new string[2] { "gift", "giftName" };

		private static readonly string[] CountFields = new string[2] { "count", "repeat" };

		public static string Slug(int key)
		{
			if (key >= 0 && key < 24)
			{
				return EffectSlugs[key];
			}
			if (LocalStreamerKeyBindings.IsExtraKey(key))
			{
				return "extra-" + (key - 25 + 1).ToString(CultureInfo.InvariantCulture);
			}
			return null;
		}

		public static int KeyOf(string slug)
		{
			if (string.IsNullOrEmpty(slug))
			{
				return -1;
			}
			for (int i = 0; i < EffectSlugs.Length; i++)
			{
				if (string.Equals(EffectSlugs[i], slug, StringComparison.OrdinalIgnoreCase))
				{
					return i;
				}
			}
			if (slug.StartsWith("extra-", StringComparison.OrdinalIgnoreCase) && int.TryParse(slug.Substring("extra-".Length), NumberStyles.None, CultureInfo.InvariantCulture, out var result) && result >= 1 && result <= 10)
			{
				return 25 + result - 1;
			}
			return -1;
		}

		public static string Url(int port, string token, int key)
		{
			return string.Format(CultureInfo.InvariantCulture, "http://127.0.0.1:{0}/{1}/{2}", port, token, Slug(key));
		}

		public static string NewToken()
		{
			byte[] array = new byte[16];
			using (RandomNumberGenerator randomNumberGenerator = RandomNumberGenerator.Create())
			{
				randomNumberGenerator.GetBytes(array);
			}
			StringBuilder stringBuilder = new StringBuilder(32);
			byte[] array2 = array;
			foreach (byte b in array2)
			{
				stringBuilder.Append(b.ToString("x2", CultureInfo.InvariantCulture));
			}
			return stringBuilder.ToString();
		}

		public static bool IsValidToken(string token)
		{
			if (token == null || token.Length != 32)
			{
				return false;
			}
			foreach (char c in token)
			{
				if ((c < '0' || c > '9') && (c < 'a' || c > 'f'))
				{
					return false;
				}
			}
			return true;
		}

		public static bool TokensMatch(string expected, string given)
		{
			if (!IsValidToken(expected) || given == null)
			{
				return false;
			}
			int num = expected.Length ^ given.Length;
			for (int i = 0; i < expected.Length; i++)
			{
				num |= expected[i] ^ ((i < given.Length) ? given[i] : '\0');
			}
			return num == 0;
		}

		public static StreamerWebhookOutcome Evaluate(string method, string target, string host, string contentType, string body, string expectedToken, out StreamerWebhookCall call)
		{
			call = default;
			if (!IsLoopbackHost(host))
			{
				return StreamerWebhookOutcome.Forbidden;
			}
			if (!TrySplitTarget(target, out var token, out var slug, out var query))
			{
				return StreamerWebhookOutcome.NotFound;
			}
			if (!TokensMatch(expectedToken, token))
			{
				return StreamerWebhookOutcome.Forbidden;
			}
			bool flag = string.Equals(method, "GET", StringComparison.Ordinal);
			bool flag2 = string.Equals(method, "POST", StringComparison.Ordinal);
			if (string.Equals(method, "OPTIONS", StringComparison.Ordinal))
			{
				return StreamerWebhookOutcome.Preflight;
			}
			if (!flag && !flag2)
			{
				return StreamerWebhookOutcome.BadMethod;
			}
			if (slug.Length == 0)
			{
				if (!flag)
				{
					return StreamerWebhookOutcome.NotFound;
				}
				return StreamerWebhookOutcome.Listening;
			}
			int num = KeyOf(slug);
			if (num < 0)
			{
				return StreamerWebhookOutcome.NotFound;
			}
			Dictionary<string, string> fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			if (flag2 && !string.IsNullOrEmpty(body))
			{
				if ((contentType != null && contentType.IndexOf("json", StringComparison.OrdinalIgnoreCase) >= 0) || body.TrimStart().StartsWith("{", StringComparison.Ordinal))
				{
					ReadJsonObject(body, fields);
				}
				else
				{
					ReadForm(body, fields);
				}
			}
			ReadForm(query, fields);
			string viewer = CleanName(First(fields, ViewerFields));
			string gift = CleanName(First(fields, GiftFields));
			int count = 1;
			string text = First(fields, CountFields);
			if (text != null && int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
			{
				count = Math.Clamp(result, 1, 20);
			}
			call = new StreamerWebhookCall(num, count, viewer, gift);
			return StreamerWebhookOutcome.Queued;
		}

		public static int StatusCode(StreamerWebhookOutcome outcome)
		{
			switch (outcome)
			{
			case StreamerWebhookOutcome.Queued:
			case StreamerWebhookOutcome.Listening:
				return 200;
			case StreamerWebhookOutcome.Preflight:
				return 204;
			case StreamerWebhookOutcome.BadRequest:
				return 400;
			case StreamerWebhookOutcome.Forbidden:
				return 403;
			case StreamerWebhookOutcome.NotFound:
				return 404;
			case StreamerWebhookOutcome.BadMethod:
				return 405;
			case StreamerWebhookOutcome.TooLarge:
				return 413;
			default:
				return 429;
			}
		}

		internal static bool IsLoopbackHost(string host)
		{
			if (host == null)
			{
				return true;
			}
			host = host.Trim();
			int num = (host.StartsWith("[", StringComparison.Ordinal) ? (host.IndexOf("]:", StringComparison.Ordinal) + 1) : host.LastIndexOf(':'));
			if (num > 0)
			{
				host = host.Substring(0, num);
			}
			if (!string.Equals(host, "127.0.0.1", StringComparison.Ordinal) && !string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
			{
				return string.Equals(host, "[::1]", StringComparison.Ordinal);
			}
			return true;
		}

		internal static bool TrySplitTarget(string target, out string token, out string slug, out string query)
		{
			token = (slug = (query = string.Empty));
			if (string.IsNullOrEmpty(target))
			{
				return false;
			}
			if (target.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
			{
				int num = target.IndexOf('/', 7);
				target = ((num < 0) ? "/" : target.Substring(num));
			}
			if (!target.StartsWith("/", StringComparison.Ordinal))
			{
				return false;
			}
			int num2 = target.IndexOf('?');
			if (num2 >= 0)
			{
				query = target.Substring(num2 + 1);
				target = target.Substring(0, num2);
			}
			int num3 = query.IndexOf('#');
			if (num3 >= 0)
			{
				query = query.Substring(0, num3);
			}
			string[] array = target.Trim('/').Split('/');
			if (array.Length == 0 || array.Length > 2 || array[0].Length == 0)
			{
				return false;
			}
			token = array[0];
			slug = ((array.Length > 1) ? array[1] : string.Empty);
			return true;
		}

		private static string First(Dictionary<string, string> fields, string[] names)
		{
			foreach (string key in names)
			{
				if (fields.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) && !IsPlaceholder(value))
				{
					return value;
				}
			}
			return null;
		}

		private static bool IsPlaceholder(string value)
		{
			value = value.Trim();
			if (value.Length >= 2)
			{
				if (value[0] != '{' || value[value.Length - 1] != '}')
				{
					if (value[0] == '%')
					{
						return value[value.Length - 1] == '%';
					}
					return false;
				}
				return true;
			}
			return false;
		}

		internal static string CleanName(string value)
		{
			if (string.IsNullOrWhiteSpace(value))
			{
				return null;
			}
			StringBuilder stringBuilder = new StringBuilder(Math.Min(value.Length, 25));
			bool flag = false;
			foreach (char c in value)
			{
				if (char.IsSurrogate(c) || char.IsControl(c) || (c >= '\u200b' && c <= '\u200f') || (c >= '\u2028' && c <= '\u202e') || (c >= '\u2060' && c <= '\u206f') || (c >= '\ufe00' && c <= '\ufe0f') || c == '\ufeff' || (c >= '☀' && c <= '➿') || (c >= '⬀' && c <= '⯿'))
				{
					continue;
				}
				if (char.IsWhiteSpace(c))
				{
					flag = stringBuilder.Length > 0;
					continue;
				}
				if (flag)
				{
					stringBuilder.Append(' ');
					flag = false;
				}
				stringBuilder.Append(c);
				if (stringBuilder.Length > 24)
				{
					break;
				}
			}
			if (stringBuilder.Length == 0)
			{
				return null;
			}
			if (stringBuilder.Length > 24)
			{
				stringBuilder.Length = 21;
				stringBuilder.Append("...");
			}
			return stringBuilder.ToString();
		}

		internal static void ReadForm(string form, Dictionary<string, string> fields)
		{
			if (string.IsNullOrEmpty(form))
			{
				return;
			}
			string[] array = form.Split('&');
			foreach (string text in array)
			{
				if (text.Length != 0)
				{
					int num = text.IndexOf('=');
					string text2 = Unescape((num < 0) ? text : text.Substring(0, num));
					if (text2.Length > 0)
					{
						fields[text2] = ((num < 0) ? string.Empty : Unescape(text.Substring(num + 1)));
					}
				}
			}
		}

		private static string Unescape(string value)
		{
			try
			{
				return Uri.UnescapeDataString(value.Replace('+', ' '));
			}
			catch (UriFormatException)
			{
				return value;
			}
		}

		internal static void ReadJsonObject(string json, Dictionary<string, string> fields)
		{
			int index = 0;
			SkipSpace(json, ref index);
			if (index >= json.Length || json[index] != '{')
			{
				return;
			}
			index++;
			while (true)
			{
				SkipSpace(json, ref index);
				if (index >= json.Length || json[index] == '}')
				{
					break;
				}
				if (json[index] == ',')
				{
					index++;
					continue;
				}
				if (json[index] != '"' || !TryReadJsonString(json, ref index, out var value))
				{
					break;
				}
				SkipSpace(json, ref index);
				if (index >= json.Length || json[index] != ':')
				{
					break;
				}
				index++;
				SkipSpace(json, ref index);
				if (index >= json.Length)
				{
					break;
				}
				switch (json[index])
				{
				case '"':
				{
					if (!TryReadJsonString(json, ref index, out var value2))
					{
						return;
					}
					fields[value] = value2;
					continue;
				}
				case '[':
				case '{':
					if (!SkipJsonNested(json, ref index))
					{
						return;
					}
					continue;
				}
				int num = index;
				for (; index < json.Length && json[index] != ',' && json[index] != '}' && !char.IsWhiteSpace(json[index]); index++)
				{
				}
				string text = json.Substring(num, index - num);
				if (text != "null")
				{
					fields[value] = text;
				}
			}
		}

		private static void SkipSpace(string text, ref int index)
		{
			while (index < text.Length && char.IsWhiteSpace(text[index]))
			{
				index++;
			}
		}

		private static bool TryReadJsonString(string json, ref int index, out string value)
		{
			value = null;
			StringBuilder stringBuilder = new StringBuilder();
			index++;
			while (index < json.Length)
			{
				char c = json[index];
				switch (c)
				{
				case '"':
					index++;
					value = stringBuilder.ToString();
					return true;
				default:
					stringBuilder.Append(c);
					break;
				case '\\':
					if (++index >= json.Length)
					{
						return false;
					}
					switch (json[index])
					{
					case 'n':
						stringBuilder.Append('\n');
						break;
					case 'r':
						stringBuilder.Append('\r');
						break;
					case 't':
						stringBuilder.Append('\t');
						break;
					case 'b':
						stringBuilder.Append('\b');
						break;
					case 'f':
						stringBuilder.Append('\f');
						break;
					case 'u':
					{
						if (index + 4 >= json.Length || !int.TryParse(json.Substring(index + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var result))
						{
							return false;
						}
						stringBuilder.Append((char)result);
						index += 4;
						break;
					}
					default:
						stringBuilder.Append(json[index]);
						break;
					}
					break;
				}
				index++;
			}
			return false;
		}

		private static bool SkipJsonNested(string json, ref int index)
		{
			int num = 0;
			while (index < json.Length)
			{
				switch (json[index])
				{
				case '"':
				{
					if (!TryReadJsonString(json, ref index, out var _))
					{
						return false;
					}
					index--;
					break;
				}
				case '[':
				case '{':
					num++;
					break;
				case ']':
				case '}':
					if (--num == 0)
					{
						index++;
						return true;
					}
					break;
				}
				index++;
			}
			return false;
		}
	}
}
