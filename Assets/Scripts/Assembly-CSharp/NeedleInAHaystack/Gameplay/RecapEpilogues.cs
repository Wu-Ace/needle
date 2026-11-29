using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class RecapEpilogues
	{
		internal const bool Enabled = true;

		internal const string HistoryKey = "recap-epilogue-history";

		internal const int HistoryLength = 24;

		internal static readonly string[] General = new string[11]
		{
			"{0} went on to retire and raise three kids. None of them are allowed near hay.", "{0} still wakes up at night and checks the bed for needles.", "{0} opened a sewing business. It closed within a week.", "{0} never left. Some say they are still digging.", "{0} left a review: \"Found the needle. Lost my mind. 10/10.\"", "{0} now owns four hundred needles and trusts none of them.", "{0} is still waiting for the helicopter to come back for them.", "{0} tells everyone they found the needle alone. They did not.", "{0} started a podcast about hay. It has one listener.", "{0} moved to the city and never looked at a haystack again.",
			"{0} is convinced the gnome is still watching them. It is."
		};

		internal static readonly string[] Solo = new string[11]
		{
			"You went on to retire and raise three kids. None of them are allowed near hay.", "You still wake up at night and check the bed for needles.", "You opened a sewing business. It closed within a week.", "You never left. Some say you are still digging.", "You left a review: \"Found the needle. Lost my mind. 10/10.\"", "You now own four hundred needles and trust none of them.", "You are still waiting for the helicopter to come back for you.", "You tell everyone you found the needle alone. Nobody believes you.", "You started a podcast about hay. It has one listener.", "You moved to the city and never looked at a haystack again.",
			"You are convinced the gnome is still watching you. It is."
		};

		internal static readonly Dictionary<string, string[]> ByStandout = new Dictionary<string, string[]>
		{
			["tornado"] = new string[1] { "{0} never fully came down from the tornado. They send postcards." },
			["feeding"] = new string[1] { "{0} opened a pig sanctuary. The pigs run it now." },
			["hay"] = new string[1] { "{0} still finds straw in their pockets." },
			["sales"] = new string[1] { "{0} retired rich. The money still smells like a barn." },
			["belts"] = new string[1] { "{0} automated their whole kitchen. The toast arrives by conveyor belt." }
		};

		internal static IEnumerable<string> AllLines()
		{
			string[] general = General;
			for (int i = 0; i < general.Length; i++)
			{
				yield return general[i];
			}
			general = Solo;
			for (int i = 0; i < general.Length; i++)
			{
				yield return general[i];
			}
			foreach (KeyValuePair<string, string[]> item in ByStandout)
			{
				general = item.Value;
				for (int i = 0; i < general.Length; i++)
				{
					yield return general[i];
				}
			}
		}

		internal static EpilogueScene SceneFor(string line)
		{
			string text = (line ?? string.Empty).ToLowerInvariant();
			if (Has(new string[1] { "podcast" }))
			{
				return EpilogueScene.Radio;
			}
			if (Has(new string[2] { "sewing", "knitting" }))
			{
				return EpilogueScene.SewingMachine;
			}
			if (Has(new string[1] { "gnome" }))
			{
				return EpilogueScene.Gnome;
			}
			if (Has(new string[1] { "helicopter" }))
			{
				return EpilogueScene.Helipad;
			}
			if (Has(new string[2] { "pig", "bacon" }))
			{
				return EpilogueScene.PigPen;
			}
			if (Has(new string[4] { "vacuum", "parcel", "conveyor", "throw" }))
			{
				return EpilogueScene.Market;
			}
			if (Has(new string[6] { "refund", "review", "alt-tab", "reading this", "bought this game", "retired rich" }))
			{
				return EpilogueScene.ShopComputer;
			}
			if (Has(new string[4] { "moved to the city", "went home", "wake up", "wakes up" }))
			{
				return EpilogueScene.Van;
			}
			if (Has(new string[1] { "retire" }))
			{
				return EpilogueScene.Campfire;
			}
			if (Has(new string[5] { "needles", "tattoo", "framed the needle", "named their first child", "peaked here" }))
			{
				return EpilogueScene.NeedleBoard;
			}
			if (Has(new string[6] { "hay", "tornado", "storm", "digging", "straw", "pitchfork" }))
			{
				return EpilogueScene.Haystack;
			}
			return EpilogueScene.Campfire;
			bool Has(string[] words)
			{
				foreach (string value in words)
				{
					if (text.Contains(value))
					{
						return true;
					}
				}
				return false;
			}
		}

		internal static bool NeedsSecondName(string line)
		{
			return line.IndexOf("{1}", StringComparison.Ordinal) >= 0;
		}

		internal static string PickSolo(System.Random random, ISet<string> usedThisRun, IReadOnlyCollection<string> recent)
		{
			string text = Choose(Solo, hasCrewmate: false, random, usedThisRun, recent) ?? Choose(Solo, hasCrewmate: false, random, usedThisRun, null);
			if (text != null)
			{
				usedThisRun.Add(text);
			}
			return text;
		}

		internal static string Pick(string standout, bool hasCrewmate, System.Random random, ISet<string> usedThisRun, IReadOnlyCollection<string> recent)
		{
			string text = Choose((standout != null && ByStandout.TryGetValue(standout, out var value) && random.NextDouble() < 0.5) ? value : Array.Empty<string>(), hasCrewmate, random, usedThisRun, recent) ?? Choose(General, hasCrewmate, random, usedThisRun, recent) ?? Choose(General, hasCrewmate, random, usedThisRun, null);
			if (text != null)
			{
				usedThisRun.Add(text);
			}
			return text;
		}

		private static string Choose(string[] pool, bool hasCrewmate, System.Random random, ISet<string> usedThisRun, IReadOnlyCollection<string> recent)
		{
			List<string> list = new List<string>();
			foreach (string text in pool)
			{
				if (!usedThisRun.Contains(text) && (hasCrewmate || !NeedsSecondName(text)) && (recent == null || !Contains(recent, text)))
				{
					list.Add(text);
				}
			}
			if (list.Count != 0)
			{
				return list[random.Next(list.Count)];
			}
			return null;
		}

		private static bool Contains(IReadOnlyCollection<string> values, string value)
		{
			foreach (string value2 in values)
			{
				if (value2 == value)
				{
					return true;
				}
			}
			return false;
		}

		internal static List<string> LoadHistory()
		{
			string text = global::RecoveryPrefs.GetString("recap-epilogue-history", string.Empty);
			List<string> list = new List<string>();
			string[] array = text.Split(',');
			for (int i = 0; i < array.Length; i++)
			{
				if (int.TryParse(array[i], out var result) && TryLine(result, out var line))
				{
					list.Add(line);
				}
			}
			return list;
		}

		internal static void SaveHistory(IEnumerable<string> shown, List<string> history)
		{
			List<string> list = new List<string>(AllLines());
			foreach (string item in shown)
			{
				history.Remove(item);
				history.Add(item);
			}
			while (history.Count > 24)
			{
				history.RemoveAt(0);
			}
			List<string> list2 = new List<string>();
			foreach (string item2 in history)
			{
				int num = list.IndexOf(item2);
				if (num >= 0)
				{
					list2.Add(num.ToString());
				}
			}
			global::RecoveryPrefs.SetString("recap-epilogue-history", string.Join(",", list2));
			global::RecoveryPrefs.Save();
		}

		private static bool TryLine(int index, out string line)
		{
			int num = 0;
			foreach (string item in AllLines())
			{
				if (num++ == index)
				{
					line = item;
					return true;
				}
			}
			line = null;
			return false;
		}
	}
}
