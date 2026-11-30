using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using NeedleInAHaystack.Gameplay;

namespace NeedleInAHaystack
{
	public static class NeedleStackWording
	{
		private sealed class Pattern
		{
			public Regex Expression;

			public string Anchor;

			public string Variant;

			public bool Objective;
		}

		private static bool menuPreview;

		internal static readonly Dictionary<string, string> Pieces;

		internal static readonly Dictionary<string, string> Objective;

		private static HashSet<string> variants;

		private static readonly Regex Slots;

		private static List<Pattern> patterns;

		private static readonly Dictionary<string, string> cache;

		private const int ShortAnchor = 10;

		private const string ShortValue = "[-+]?[0-9](?:[0-9.,'\\u00A0\\u202F\\u2009 ]*[0-9])?[KMBT%]?";

		internal static bool MenuPreview
		{
			get
			{
				return menuPreview;
			}
			set
			{
				if (menuPreview != value)
				{
					menuPreview = value;
					NotifyChanged();
				}
			}
		}

		public static bool Active
		{
			get
			{
				if (!NeedleStackLook.Active)
				{
					return menuPreview;
				}
				return true;
			}
		}

		internal static bool ObjectiveIsHay
		{
			get
			{
				if (!NeedleStackLook.ObjectiveIsHay)
				{
					if (menuPreview)
					{
						return !NeedleStackLook.Active;
					}
					return false;
				}
				return true;
			}
		}

		internal static IEnumerable<string> AllVariants
		{
			get
			{
				foreach (KeyValuePair<string, string> piece in Pieces)
				{
					yield return piece.Value;
				}
				foreach (KeyValuePair<string, string> item in Objective)
				{
					yield return item.Value;
				}
			}
		}

		static NeedleStackWording()
		{
			Pieces = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
			{
				["Hay bale ({0} hay)"] = "Needle bundle ({0} needles)",
				["Hay chunk ({0} hay)"] = "Needle clump ({0} needles)",
				["Hay handful ({0} hay)"] = "Needle handful ({0} needles)",
				["Hay cube ({0} hay)"] = "Needle block ({0} needles)",
				["Hay bale"] = "Needle bundle",
				["Compost bale"] = "Tempered needle bundle",
				["Hay paste"] = "Steel slurry",
				["Heavy hay"] = "Steel ingot",
				["Hay package"] = "Needle package",
				["Hay left: {0:N0}"] = "Needles left: {0:N0}",
				["Load hay"] = "Load needles",
				["Put hay in bucket"] = "Put needles in bucket",
				["Hay: {0}"] = "Needles: {0}",
				["Pick up hay"] = "Pick up needles",
				["Grab hay"] = "Grab needles",
				["{0} pieces of hay"] = "{0} needles",
				["Load: {0:N0} hay"] = "Load: {0:N0} needles",
				["Stored hay: {0:N0}"] = "Stored needles: {0:N0}",
				["Stored hay: {0:N0} / {1:N0}"] = "Stored needles: {0:N0} / {1:N0}",
				["Hay collected"] = "Needles collected",
				["Sold {0} hay · +${1}"] = "Sold {0} needles · +${1}",
				["Sold {0:N0} hay pieces"] = "Sold {0:N0} needles",
				["Sold {0:N0} hay piece"] = "Sold {0:N0} needle",
				["Collect {0} hay"] = "Collect {0} needles",
				["Collect {0} hay with Clutchers"] = "Collect {0} needles with Clutchers",
				["Press {0} hay loads"] = "Press {0} needle loads",
				["Make {0} hay packages or compost bales"] = "Make {0} needle packages or tempered bundles",
				["Mix {0} loads of hay paste"] = "Mix {0} loads of steel slurry",
				["Mold {0} heavy hay ingots"] = "Mold {0} steel ingots",
				["Package {0} hay packages"] = "Package {0} needle packages",
				["Sell a gold or blue piece of hay"] = "Sell a gold or blue needle",
				["Sell hay through a conveyor into a shredder"] = "Sell needles through a conveyor into a shredder",
				["Sell {0} hay from conveyors without touching it"] = "Sell {0} needles from conveyors without touching them",
				["Sell {0} hay in 3 minutes"] = "Sell {0} needles in 3 minutes",
				["Collect {0} hay using robot arms or drones"] = "Collect {0} needles using robot arms or drones",
				["Clear {0}% of the remaining haystack"] = "Clear {0}% of the remaining needle stack",
				["Have robot vacuums deliver {0} hay to shredders or generators"] = "Have robot vacuums deliver {0} needles to shredders or generators",
				["Move {0} hay with a crane"] = "Move {0} needles with a crane",
				["Hay per grab: {0} / {1}"] = "Needles per grab: {0} / {1}",
				["Hay per load: {0} / {1}"] = "Needles per load: {0} / {1}",
				["Hay per trip: {0} / {1}"] = "Needles per trip: {0} / {1}",
				["Hay per stroke: {0} / {1}"] = "Needles per stroke: {0} / {1}",
				["Hay capacity: {0:N0} / {1:N0}"] = "Needle capacity: {0:N0} / {1:N0}",
				["Suction (hay/s): {0:N0} / {1:N0}"] = "Suction (needles/s): {0:N0} / {1:N0}",
				["Hay sale value: {0:0}% / {1:0}%"] = "Needle sale value: {0:0}% / {1:0}%",
				["Hay paste value: +{0}% / +{1}%"] = "Steel slurry value: +{0}% / +{1}%",
				["Heavy hay value: +{0}% / +{1}%"] = "Steel ingot value: +{0}% / +{1}%",
				["Compost value: +{0}% / +{1}%"] = "Tempered bundle value: +{0}% / +{1}%",
				["Fuel tank (hay): {0:N0} / {1:N0}"] = "Fuel tank (needles): {0:N0} / {1:N0}",
				["Fuel use (hay/min, lower is better): {0} / {1}"] = "Fuel use (needles/min, lower is better): {0} / {1}",
				["Upgrade your Gloves at the computer to grab more hay with each click."] = "Upgrade your Gloves at the computer to grab more needles with each click.",
				["Keep clicking the haystack to grow your handful. Click away from it to drop the handful."] = "Keep clicking the needle stack to grow your handful. Click away from it to drop the handful.",
				["Loose pieces of hay combine into bigger bundles when they touch."] = "Loose needles combine into bigger bundles when they touch.",
				["Gold, blue and diamond hay sell for more. Keep an eye out for them."] = "Gold, blue and diamond needles sell for more. Keep an eye out for them.",
				["Reset the haystack whenever you want a fresh search."] = "Reset the needle stack whenever you want a fresh search.",
				["Free Play from the start. The haystack never runs out: the hay you sell grows back on top."] = "Free Play from the start. The needle stack never runs out: the needles you sell pile back on top."
			};
			Objective = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
			{
				["Dig out the needle and make it off the farm. Expect crazy stuff along the way."] = "Dig out the hay and make it off the farm. Expect crazy stuff along the way.",
				["Place needle"] = "Place the hay",
				["Place the needle here"] = "Place the hay here",
				["Use the needle"] = "Use the hay",
				["The needle surfaced in the middle of the haystack."] = "The hay surfaced in the middle of the needle stack.",
				["The needle was lost. It is back in the middle of the haystack."] = "The hay was lost. It is back in the middle of the needle stack.",
				["The needle was lost. It is hidden in the haystack again."] = "The hay was lost. It is hidden in the needle stack again.",
				["Get to the helicopter with the needle."] = "Get to the helicopter with the hay.",
				["Affirmative. We have confirmation on the needle. We're sending in recon to get you out of there."] = "Affirmative. We have confirmation on the hay. We're sending in recon to get you out of there.",
				["We have confirmation on the needle. Sending in recon to get you out of there."] = "We have confirmation on the hay. Sending in recon to get you out of there.",
				["{0} leaves with the needle."] = "{0} leaves with the hay.",
				["Nobody leaves with the needle"] = "Nobody leaves with the hay",
				["You sold the needle. It has respawned."] = "You sold the hay. It has respawned.",
				["The generator destroyed a needle and broke! The needle has respawned."] = "The generator burned the hay and broke! The hay has respawned.",
				["Collect hay, earn money and dig out the needle."] = "Collect needles, earn money and dig out the hay."
			};
			Slots = new Regex("\\{(\\d+)(?:,[^}:]+)?(?::[^}]+)?\\}", RegexOptions.CultureInvariant);
			cache = new Dictionary<string, string>(StringComparer.Ordinal);
			Merge(Pieces, HayBoardWording.Pieces);
			Merge(Pieces, NeedleStackWordTable.Pieces);
			Merge(Objective, NeedleStackWordTable.Objective);
		}

		private static void Merge(Dictionary<string, string> table, string[] pairs)
		{
			for (int i = 0; i + 1 < pairs.Length; i += 2)
			{
				if (!table.ContainsKey(pairs[i]))
				{
					table.Add(pairs[i], pairs[i + 1]);
				}
			}
		}

		internal static bool IsVariant(string canonical)
		{
			HashSet<string> hashSet = variants;
			if (hashSet == null)
			{
				hashSet = (variants = new HashSet<string>(AllVariants, StringComparer.OrdinalIgnoreCase));
			}
			return hashSet.Contains(canonical);
		}

		internal static void NotifyChanged()
		{
			lock (cache)
			{
				cache.Clear();
			}
			GameLocalization.RefreshInputGlyphs();
		}

		internal static string Exact(string canonical)
		{
			if (ObjectiveIsHay && Objective.TryGetValue(canonical, out var value))
			{
				return value;
			}
			if (!Pieces.TryGetValue(canonical, out value))
			{
				return null;
			}
			return value;
		}

		internal static string Formatted(string canonical)
		{
			List<Pattern> list = patterns ?? (patterns = BuildPatterns());
			for (int i = ((!ObjectiveIsHay) ? 1 : 0); i < 2; i++)
			{
				foreach (Pattern item in list)
				{
					if (item.Objective != (i == 0) || canonical.IndexOf(item.Anchor, StringComparison.OrdinalIgnoreCase) < 0)
					{
						continue;
					}
					Match match;
					try
					{
						match = item.Expression.Match(canonical);
					}
					catch (RegexMatchTimeoutException)
					{
						continue;
					}
					if (match.Success)
					{
						return Slots.Replace(item.Variant, (Match slot) => match.Groups["v" + slot.Groups[1].Value].Value);
					}
				}
			}
			return null;
		}

		private static List<Pattern> BuildPatterns()
		{
			List<Pattern> list = new List<Pattern>();
			Add(Pieces, objective: false);
			Add(Objective, objective: true);
			list.Sort((Pattern a, Pattern b) => b.Anchor.Length.CompareTo(a.Anchor.Length));
			return list;
			void Add(Dictionary<string, string> table, bool objective)
			{
				foreach (KeyValuePair<string, string> item in table)
				{
					if (Slots.IsMatch(item.Key))
					{
						MatchCollection matchCollection = Slots.Matches(item.Key);
						string text = string.Empty;
						int num = 0;
						foreach (Match item2 in matchCollection)
						{
							string text2 = item.Key.Substring(num, item2.Index - num).Trim();
							if (text2.Length > text.Length)
							{
								text = text2;
							}
							num = item2.Index + item2.Length;
						}
						if (item.Key.Substring(num).Trim().Length > text.Length)
						{
							text = item.Key.Substring(num).Trim();
						}
						string text3 = ((text.Length < 10) ? "[-+]?[0-9](?:[0-9.,'\\u00A0\\u202F\\u2009 ]*[0-9])?[KMBT%]?" : ".+?");
						StringBuilder stringBuilder = new StringBuilder("\\A");
						int num2 = 0;
						HashSet<string> hashSet = new HashSet<string>();
						foreach (Match item3 in matchCollection)
						{
							stringBuilder.Append(Regex.Escape(item.Key.Substring(num2, item3.Index - num2)));
							string text4 = "v" + item3.Groups[1].Value;
							stringBuilder.Append(hashSet.Add(text4) ? ("(?<" + text4 + ">" + text3 + ")") : ("\\k<" + text4 + ">"));
							num2 = item3.Index + item3.Length;
						}
						string str = item.Key.Substring(num2);
						stringBuilder.Append(Regex.Escape(str)).Append("\\z");
						list.Add(new Pattern
						{
							Expression = new Regex(stringBuilder.ToString(), RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(20.0)),
							Anchor = text,
							Variant = item.Value,
							Objective = objective
						});
					}
				}
			}
		}

		internal static bool TryCached(string source, out string varied)
		{
			lock (cache)
			{
				return cache.TryGetValue(source, out varied);
			}
		}

		internal static void Remember(string source, string varied)
		{
			lock (cache)
			{
				if (cache.Count >= 1024)
				{
					cache.Clear();
				}
				cache[source] = varied;
			}
		}
	}
}
