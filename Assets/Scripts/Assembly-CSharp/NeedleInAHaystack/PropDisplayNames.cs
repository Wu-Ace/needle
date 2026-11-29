using System;
using System.Collections.Generic;

namespace NeedleInAHaystack
{
	public static class PropDisplayNames
	{
		private static readonly HashSet<string> ModifierWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
		{
			"flat-pack", "boxed", "crated", "stacked", "packed", "tall", "wide", "long", "low", "narrow",
			"double", "grand", "heavy", "solid", "insulated", "upholstered", "extra-long", "luxury", "accent", "household",
			"moving", "storage", "cube", "spring", "sectional", "executive", "ranger", "compact"
		};

		private static readonly HashSet<string> ContainerWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "crate", "stack", "bale", "bundle", "pair", "column", "base" };

		private static readonly Dictionary<string, string> Cache = new Dictionary<string, string>(StringComparer.Ordinal);

		public static string Simplify(string authoredName)
		{
			if (string.IsNullOrWhiteSpace(authoredName))
			{
				return authoredName;
			}
			if (Cache.TryGetValue(authoredName, out var value))
			{
				return value;
			}
			string[] array = authoredName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
			List<string> list = new List<string>(array.Length);
			string[] array2 = array;
			foreach (string item in array2)
			{
				if (!ModifierWords.Contains(item))
				{
					list.Add(item);
				}
			}
			while (list.Count > 1 && ContainerWords.Contains(list[list.Count - 1]))
			{
				list.RemoveAt(list.Count - 1);
			}
			while (list.Count > 1 && list[list.Count - 1].Length == 1)
			{
				list.RemoveAt(list.Count - 1);
			}
			string text = ((list.Count > 0) ? string.Join(" ", list) : authoredName);
			Cache[authoredName] = text;
			return text;
		}
	}
}
