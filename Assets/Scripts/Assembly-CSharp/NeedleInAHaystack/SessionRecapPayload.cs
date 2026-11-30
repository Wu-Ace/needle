using System;
using System.Collections.Generic;

namespace NeedleInAHaystack
{
	internal static class SessionRecapPayload
	{
		internal const char CardSeparator = '\u001e';

		internal const char FieldSeparator = '\u001f';

		internal static string Encode(IReadOnlyList<SessionRecapCard> cards)
		{
			if (cards == null || cards.Count == 0)
			{
				return string.Empty;
			}
			string[] array = new string[cards.Count];
			for (int i = 0; i < cards.Count; i++)
			{
				SessionRecapCard sessionRecapCard = cards[i];
				array[i] = (byte)sessionRecapCard.Moment + "\u001f" + Sanitize(sessionRecapCard.Text) + ((sessionRecapCard.ActorClientId == ulong.MaxValue && sessionRecapCard.Scene == EpilogueScene.None) ? string.Empty : ("\u001f" + sessionRecapCard.ActorClientId + ((sessionRecapCard.Scene == EpilogueScene.None) ? string.Empty : ('\u001f'.ToString() + (byte)sessionRecapCard.Scene))));
			}
			return string.Join('\u001e'.ToString(), array);
		}

		internal static List<SessionRecapCard> Decode(string payload)
		{
			List<SessionRecapCard> list = new List<SessionRecapCard>(8);
			if (string.IsNullOrEmpty(payload))
			{
				return list;
			}
			string[] array = payload.Split('\u001e');
			foreach (string text in array)
			{
				if (!string.IsNullOrWhiteSpace(text))
				{
					int num = text.IndexOf('\u001f');
					if (num > 0 && byte.TryParse(text.Substring(0, num), out var result) && Enum.IsDefined(typeof(SessionRecapMomentKind), result))
					{
						string[] array2 = text.Substring(num + 1).Split('\u001f');
						ulong actorClientId = ((array2.Length > 1 && ulong.TryParse(array2[1], out var result2)) ? result2 : ulong.MaxValue);
						EpilogueScene scene = (EpilogueScene)((array2.Length > 2 && byte.TryParse(array2[2], out var result3) && Enum.IsDefined(typeof(EpilogueScene), result3)) ? result3 : 0);
						list.Add(new SessionRecapCard((SessionRecapMomentKind)result, array2[0], actorClientId, scene));
					}
					else
					{
						list.Add(new SessionRecapCard(SessionRecapMomentKind.Unknown, text));
					}
				}
			}
			return list;
		}

		private static string Sanitize(string value)
		{
			if (!string.IsNullOrWhiteSpace(value))
			{
				return value.Replace('\u001e', ' ').Replace('\u001f', ' ').Replace("\r", " ")
					.Replace("\n", " ")
					.Trim();
			}
			return string.Empty;
		}
	}
}
