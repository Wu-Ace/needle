using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack
{
	public static class GameLocalization
	{
		private sealed class Template
		{
			internal readonly string Source;

			internal readonly string Translated;

			internal readonly string Anchor;

			private readonly string normalizedSource;

			internal readonly int LiteralLength;

			private readonly string expression;

			private Regex pattern;

			internal Regex Pattern => pattern ?? (pattern = new Regex(expression, RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(20.0)));

			internal Template(string source, string translated)
			{
				Source = Canonical(source);
				Translated = translated;
				normalizedSource = source.ToLowerInvariant();
				string text = Source;
				StringBuilder stringBuilder = new StringBuilder("\\A");
				int num = 0;
				string text2 = "";
				HashSet<string> hashSet = new HashSet<string>();
				foreach (Match item in Slots.Matches(text))
				{
					string text3 = text.Substring(num, item.Index - num);
					if (text3.Length > text2.Length)
					{
						text2 = text3;
					}
					LiteralLength += text3.Length;
					stringBuilder.Append(Regex.Escape(text3));
					string text4 = "v" + item.Groups[1].Value;
					string text5 = (Regex.IsMatch(item.Value, ":(?:[NnFfGgDdPpEe])?[0-9]+(?:\\.[0-9]+)?\\}$") ? "[-+−]?\\d[\\d.,'\\u00a0\\u202f %]*" : ".*?");
					stringBuilder.Append(hashSet.Add(text4) ? ("(?<" + text4 + ">" + text5 + ")") : ("\\k<" + text4 + ">"));
					num = item.Index + item.Length;
				}
				string text6 = text.Substring(num);
				if (text6.Length > text2.Length)
				{
					text2 = text6;
				}
				LiteralLength += text6.Length;
				stringBuilder.Append(Regex.Escape(text6)).Append("\\z");
				expression = stringBuilder.ToString();
				Anchor = text2;
			}

			internal bool LocalizesArgument(int index)
			{
				switch (normalizedSource)
				{
				case "{0} x{1}":
					return index == 0;
				case "{0} ({1})":
				case "{0}\n{1}":
				case "{0}: {1}":
				case "{0} and {1}":
				case "{0}, {1} and {2}":
					return true;
				case "{0} - {1}":
					return index == 1;
				case "collect {0}":
				case "unload {0}":
				case "equip {0}":
				case "gamble {0}":
				case "{0} pig!":
				case "{0}  ${1:n0}":
				case "no unspawned {0} pieces remain in this run.":
				case "{0} picked up {1} loose hay pieces  ({2} loaded)":
				case "your {0} hand is busy":
				case "gold {0}":
				case "diamond {0}":
				case "lapis {0}":
				case "{0} ({1:n0} pieces)":
				case "equipped {0} in slot {1}":
				case "added {0} to slot {1}":
				case "purchased {0} for ${1:n0}":
				case "unlock {0} first":
				case "part   {0}":
				case "expression   {0}":
				case "click to select {0}":
				case "selected: {0}   click a part   drag to turn":
				case "f6  spectator {0}":
				case "that {0} is no longer available":
				case "that {0} was already picked up":
				case "that {0} could not be stored safely":
				case "the network connection failed:\n{0}":
				case "waiting for a controller binding for {0}...":
				case "waiting for a keyboard or mouse binding for {0}...":
				case "that controller input is already assigned to {0}.":
				case "that input is already assigned to {0}.":
				case "{0} set to {1}.":
				case "pick up {0}":
				case "pick up the {0}":
				case "pick up {0} as an item":
				case "buy {0}":
				case "check in the {0}":
				case "spawn {0}":
				case "spawned {0} in front of you.":
				case "spawned {0} hay in front of you.":
				case "online host failed: {0}":
				case "online join failed: {0}":
				case "could not leave the session cleanly: {0}":
				case "could not connect from steam lobby: {0}":
					return index == 0;
				case "color   #{0}   {1}":
				case "{0} found the {1}.":
				case "{0} picked up the {1} first. everyone else was supervising.":
					return index == 1;
				case "so you actually just spent {0} looking for {1}, wow.":
					return true;
				case "{0} and {1} cannot use the same binding.":
				case "controller actions {0} and {1} cannot use the same binding.":
					return true;
				case "release your {0} hand to use {1}":
					return true;
				default:
					return false;
				}
			}
		}

		private sealed class TextProcessor : ITextPreprocessor
		{
			public string PreprocessText(string text)
			{
				string translated = InputGlyphText.Format(Text(text));
				if (CurrentCode != "ar" && CurrentCode != "he")
					return translated;

				string[] parts = Markup.Split(translated);
				for (int i = 0; i < parts.Length; i += 2)
					parts[i] = GameLocalizationSupplement.ForDisplay(parts[i], CurrentCode);
				return string.Concat(parts);
			}
		}

		private sealed class OriginalTextProcessor : ITextPreprocessor
		{
			public string PreprocessText(string text)
			{
				return text;
			}
		}

		public static readonly string[] SourceColumns = new string[30]
		{
			"en", "zh-Hans", "ru", "es", "pt-BR", "de", "ja", "fr", "pl", "ko",
			"zh-Hant", "tr", "es-419", "uk", "it", "th", "cs", "hu", "nl", "vi",
			"pt-PT", "da", "no", "sv", "fi", "ro", "bg", "el", "id", "ms"
		};

		public static readonly string[] Codes = new string[35]
		{
			"en", "zh-Hans", "ru", "es", "pt-BR", "de", "ja", "fr", "pl", "ko",
			"zh-Hant", "tr", "es-419", "uk", "it", "th", "cs", "hu", "nl", "vi",
			"pt-PT", "da", "no", "sv", "fi", "ro", "bg", "el", "id", "ms",
			"ar", "az", "my", "he", "hr"
		};

		public static readonly string[] NativeNames = new string[35]
		{
			"English", "简体中文", "Русский", "Español (España)", "Português (Brasil)", "Deutsch", "日本語", "Français", "Polski", "한국어",
			"繁體中文", "Türkçe", "Español (Latinoamérica)", "Українська", "Italiano", "ไทย", "Čeština", "Magyar", "Nederlands", "Tiếng Việt",
			"Português (Portugal)", "Dansk", "Norsk", "Svenska", "Suomi", "Română", "Български", "Ελληνικά", "Bahasa Indonesia", "Bahasa Melayu",
			"العربية", "Azərbaycanca", "မြန်မာ", "עברית", "Hrvatski"
		};

		public static readonly string[] MenuOrder = new string[35]
		{
			"id", "ms", "cs", "da", "de", "en", "es", "es-419", "fr", "it",
			"hu", "nl", "no", "pl", "pt-PT", "pt-BR", "ro", "fi", "sv", "vi",
			"tr", "el", "bg", "ru", "uk", "th", "ja", "zh-Hans", "zh-Hant", "ko",
			"ar", "az", "my", "he", "hr"
		};

		private static readonly Dictionary<string, CultureInfo> cultures = new Dictionary<string, CultureInfo>(StringComparer.Ordinal);

		private static GameLocalizationCatalog catalog;

		private static readonly Dictionary<string, string> translations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		private static readonly Dictionary<string, string> cache = new Dictionary<string, string>(StringComparer.Ordinal);

		private static readonly List<Template> templates = new List<Template>();

		private static readonly HashSet<TMP_Text> labels = new HashSet<TMP_Text>();

		private static readonly Regex Slots = new Regex("\\{(\\d+)(?:,[^}:]+)?(?::[^}]+)?\\}", RegexOptions.CultureInvariant);

		private static readonly Regex Markup = new Regex("(<noparse>.*?</noparse>|<[^>]+>)", RegexOptions.Singleline | RegexOptions.CultureInvariant);

		private static readonly Regex Layout = new Regex("(\\n|\\s+[|•]\\s+|[ \\t]{3,}|(?<=[.!?]) +(?=[A-Z]))", RegexOptions.CultureInvariant);

		private static readonly Regex InputPrefix = new Regex("\\A(?:(?<verb>HOLD|TAP)\\s+)?(?<key>\\[[A-Z0-9/]+\\]|LMB/RMB|LMB|RMB|LEFT CLICK|RIGHT CLICK|SPACE|ESC|WASD|[EGRT])(?<gap>\\s+)(?<action>.+)\\z", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);

		private static readonly TextProcessor Processor = new TextProcessor();

		private static readonly OriginalTextProcessor OriginalProcessor = new OriginalTextProcessor();

		private static bool ready;

		public static string CurrentCode { get; private set; } = "en";

		public static int CurrentIndex => Math.Max(0, Array.IndexOf(Codes, CurrentCode));

		public static CultureInfo Culture => CultureFor(CurrentCode);

		public static GameLocalizationCatalog Catalog
		{
			get
			{
				if (!(catalog != null))
				{
					return catalog = Resources.Load<GameLocalizationCatalog>("Localization/GameLocalizationCatalog");
				}
				return catalog;
			}
		}

		public static event Action LanguageChanged;

		internal static string VaryForNeedleStack(string source)
		{
			if (string.IsNullOrEmpty(source))
			{
				return source;
			}
			if (NeedleStackWording.TryCached(source, out var varied))
			{
				return varied;
			}
			string text = Vary(source, 0);
			NeedleStackWording.Remember(source, text);
			return text;
		}

		private static string Vary(string source, int depth)
		{
			if (depth > 3 || source.Length == 0 || source.Length > 4096)
			{
				return source;
			}
			if (source.StartsWith("<noparse>", StringComparison.Ordinal))
			{
				return source;
			}
			string text = Canonical(source);
			if (NeedleStackWording.IsVariant(text))
			{
				return source;
			}
			string text2 = NeedleStackWording.Exact(text);
			if (text2 != null)
			{
				return PreserveWhitespace(source, MatchCase(text, text2));
			}
			Match match = InputPrefix.Match(text);
			if (match.Success)
			{
				string value = match.Groups["action"].Value;
				string text3 = Vary(value, depth + 1);
				if ((object)text3 != value && text3 != value)
				{
					return PreserveWhitespace(source, ((match.Groups["verb"].Value.Length > 0) ? (match.Groups["verb"].Value + " ") : "") + match.Groups["key"].Value + match.Groups["gap"].Value + text3);
				}
				return source;
			}
			text2 = NeedleStackWording.Formatted(text);
			if (text2 != null)
			{
				return PreserveWhitespace(source, MatchCase(text, text2));
			}
			string[] array = Markup.Split(source);
			if (array.Length <= 1)
			{
				array = Layout.Split(source);
			}
			if (array.Length <= 1)
			{
				return source;
			}
			bool flag = false;
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i].Length != 0 && array[i][0] != '<' && !(array[i] == "\n") && !string.IsNullOrWhiteSpace(array[i]))
				{
					string text4 = Vary(array[i], depth + 1);
					if (text4 != array[i])
					{
						array[i] = text4;
						flag = true;
					}
				}
			}
			if (!flag)
			{
				return source;
			}
			return string.Concat(array);
		}

		private static string MatchCase(string source, string variant)
		{
			bool flag = false;
			foreach (char c in source)
			{
				if (char.IsLetter(c))
				{
					flag = true;
					if (!char.IsUpper(c))
					{
						return variant;
					}
				}
			}
			if (!flag)
			{
				return variant;
			}
			return variant.ToUpperInvariant();
		}

		public static string NativeName(string code)
		{
			return NativeNames[Math.Max(0, Array.IndexOf(Codes, NormalizeCode(code)))];
		}

		public static CultureInfo CultureFor(string code)
		{
			if (code != null && cultures.TryGetValue(code, out var value))
			{
				return value;
			}
			code = NormalizeCode(code);
			if (cultures.TryGetValue(code, out var value2))
			{
				return value2;
			}
			string name = code switch
			{
				"zh-Hans" => "zh-CN", 
				"zh-Hant" => "zh-TW", 
				"es-419" => "es-MX", 
				"no" => "nb-NO", 
				_ => code, 
			};
			try
			{
				value2 = CultureInfo.GetCultureInfo(name);
			}
			catch (ArgumentException)
			{
				value2 = CultureInfo.InvariantCulture;
			}
			cultures[code] = value2;
			return value2;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Reset()
		{
			SceneManager.sceneLoaded -= OnSceneLoaded;
			TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTextChanged);
			ready = false;
			CurrentCode = "en";
			catalog = null;
			translations.Clear();
			templates.Clear();
			cache.Clear();
			labels.Clear();
			LanguageChanged = null;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void Initialize()
		{
			if (!ready)
			{
				ready = true;
				if (Catalog != null)
				{
					LocalizationSettings.AvailableLocales = new GameLocalizationCatalog.BundledLocales(Catalog.locales);
					foreach (string code in Codes)
					{
						if (GameLocalizationSupplement.HasTranslations(code))
							LocalizationSettings.AvailableLocales.AddLocale(Locale.CreateLocale(new LocaleIdentifier(code)));
					}
					LocalizationSettings.StringDatabase.TableProvider = new GameLocalizationCatalog.BundledTables(Catalog);
					LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
					LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
				}
				SceneManager.sceneLoaded += OnSceneLoaded;
				TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTextChanged);
			}
		}

		public static string NormalizeCode(string code)
		{
			string text = ResolveCode(code);
			if (Array.IndexOf(Codes, text) >= 0)
			{
				return text;
			}
			string text2 = text switch
			{
				"pt-PT" => "pt-BR", 
				"es-419" => "es", 
				"zh-Hant" => "zh-Hans", 
				_ => "en", 
			};
			if (Array.IndexOf(Codes, text2) < 0)
			{
				return "en";
			}
			return text2;
		}

		private static string ResolveCode(string code)
		{
			if (string.IsNullOrWhiteSpace(code))
			{
				return "en";
			}
			code = code.Trim().Replace('_', '-');
			string[] codes = Codes;
			foreach (string text in codes)
			{
				if (code.Equals(text, StringComparison.OrdinalIgnoreCase))
				{
					return text;
				}
			}
			string text2 = FromSteamLanguage(code);
			if (text2 != null)
			{
				return text2;
			}
			string[] array = code.Split('-');
			string language = array[0];
			if (language.Equals("iw", StringComparison.OrdinalIgnoreCase))
				return "he";
			if (language.Equals("zh", StringComparison.OrdinalIgnoreCase))
			{
				for (int j = 1; j < array.Length; j++)
				{
					if (array[j].Equals("Hant", StringComparison.OrdinalIgnoreCase) || array[j].Equals("TW", StringComparison.OrdinalIgnoreCase) || array[j].Equals("HK", StringComparison.OrdinalIgnoreCase) || array[j].Equals("MO", StringComparison.OrdinalIgnoreCase))
					{
						return "zh-Hant";
					}
				}
				return "zh-Hans";
			}
			if (language.Equals("pt", StringComparison.OrdinalIgnoreCase))
			{
				if (array.Length <= 1 || !array[1].Equals("PT", StringComparison.OrdinalIgnoreCase))
				{
					return "pt-BR";
				}
				return "pt-PT";
			}
			if (language.Equals("es", StringComparison.OrdinalIgnoreCase))
			{
				if (array.Length <= 1 || array[1].Equals("ES", StringComparison.OrdinalIgnoreCase))
				{
					return "es";
				}
				return "es-419";
			}
			switch (language.ToLowerInvariant())
			{
			case "tr":
				return "tr";
			case "uk":
				return "uk";
			case "it":
				return "it";
			case "th":
				return "th";
			case "cs":
				return "cs";
			case "hu":
				return "hu";
			case "nl":
				return "nl";
			case "vi":
				return "vi";
			case "nb":
			case "nn":
			case "no":
				return "no";
			case "in":
				return "id";
			default:
				return Array.Find(Codes, (string candidate) => language.Equals(candidate, StringComparison.OrdinalIgnoreCase)) ?? "en";
			}
		}

		public static string FromSteamLanguage(string steamLanguage)
		{
			switch (steamLanguage?.Trim().ToLowerInvariant())
			{
			case "english":
				return "en";
			case "schinese":
				return "zh-Hans";
			case "tchinese":
				return "zh-Hant";
			case "russian":
				return "ru";
			case "spanish":
				return "es";
			case "latam":
				return "es-419";
			case "brazilian":
				return "pt-BR";
			case "portuguese":
				return "pt-PT";
			case "german":
				return "de";
			case "japanese":
				return "ja";
			case "french":
				return "fr";
			case "polish":
				return "pl";
			case "koreana":
			case "korean":
				return "ko";
			case "turkish":
				return "tr";
			case "ukrainian":
				return "uk";
			case "italian":
				return "it";
			case "thai":
				return "th";
			case "czech":
				return "cs";
			case "hungarian":
				return "hu";
			case "dutch":
				return "nl";
			case "vietnamese":
				return "vi";
			case "danish":
				return "da";
			case "norwegian":
				return "no";
			case "swedish":
				return "sv";
			case "finnish":
				return "fi";
			case "romanian":
				return "ro";
			case "bulgarian":
				return "bg";
			case "greek":
				return "el";
			case "indonesian":
				return "id";
			case "malay":
				return "ms";
			default:
				return null;
			}
		}

		public static void SetLanguage(string code)
		{
			if (!ready)
			{
				Initialize();
			}
			code = NormalizeCode(code);
			bool num = CurrentCode != code || (code != "en" && translations.Count == 0);
			CurrentCode = code;
			if (num)
			{
				RebuildTranslations();
			}
			if (Catalog != null)
			{
				Locale locale = LocalizationSettings.AvailableLocales.GetLocale(new LocaleIdentifier(code));
				if (locale != null && LocalizationSettings.SelectedLocale != locale)
				{
					LocalizationSettings.SelectedLocale = locale;
				}
			}
			if (!num)
			{
				return;
			}
			labels.RemoveWhere((TMP_Text t) => t == null);
			foreach (TMP_Text label in labels)
			{
				GameUiTypography.Apply(label);
				label.havePropertiesChanged = true;
				label.SetAllDirty();
			}
			LanguageChanged?.Invoke();
		}

		private static void OnLocaleChanged(Locale locale)
		{
			if (locale != null && locale.Identifier.Code != CurrentCode)
			{
				SetLanguage(locale.Identifier.Code);
			}
		}

		private static void RebuildTranslations()
		{
			translations.Clear();
			templates.Clear();
			cache.Clear();
			if (CurrentCode == "en")
				return;

			var supplemental = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			GameLocalizationSupplement.AddTranslations(CurrentCode, supplemental);
			if (Catalog != null)
			{
				Catalog.RetainTables("en", CurrentCode);
				StringTable english = Catalog.Table("en");
				StringTable selected = Catalog.Table(CurrentCode);
				if (english != null && selected != null)
				{
					foreach (StringTableEntry entry in english.Values)
					{
						string source = entry.LocalizedValue;
						if (!string.IsNullOrEmpty(source) && !supplemental.ContainsKey(Canonical(source)))
							AddTranslation(source, selected.GetEntry(entry.KeyId)?.LocalizedValue);
					}
				}
			}

			foreach (var translation in supplemental)
				AddTranslation(translation.Key, translation.Value);

			string[] names = Enum.GetNames(typeof(GameBindingAction));
			foreach (string text2 in names)
			{
				string key = Regex.Replace(text2, "([a-z])([A-Z])", "$1 $2");
				if (translations.TryGetValue(key, out var value))
				{
					translations[text2] = value;
				}
			}
			templates.Sort((Template a, Template b) => b.LiteralLength.CompareTo(a.LiteralLength));
		}

		private static void AddTranslation(string source, string translated)
		{
			if (string.IsNullOrEmpty(translated))
				return;

			if (!Slots.IsMatch(source))
			{
				translations[Canonical(source)] = translated;
				return;
			}

			var template = new Template(source, translated);
			if (template.LiteralLength > 0)
				templates.Add(template);
		}

		internal static string Canonical(string text)
		{
			return text.Trim().Replace('’', '\'').Replace("\r\n", "\n");
		}

		public static string Text(string source)
		{
			return RecoveryTextCopy.Rewrite(source ?? string.Empty, OriginalText(source), CurrentCode);
		}

		private static string OriginalText(string source)
		{
			if (source == null)
			{
				return string.Empty;
			}
			if (NeedleStackWording.Active)
			{
				source = VaryForNeedleStack(source);
			}
			if (CurrentCode == "en" || source.Length == 0)
			{
				return source;
			}
			if (cache.TryGetValue(source, out var value))
			{
				return value;
			}
			value = Translate(source, 0);
			if (cache.Count >= 2048)
			{
				cache.Clear();
			}
			cache[source] = value;
			return value;
		}

		private static string Translate(string source, int depth)
		{
            var known = RecoveryPlayerLocale.TranslateKnown(source);
            if (known != null) return known;
			if (depth > 4 || source.Length == 0 || source.Length > 16384)
			{
				return source;
			}
			if (source.StartsWith("<noparse>", StringComparison.Ordinal) && source.EndsWith("</noparse>", StringComparison.Ordinal))
			{
				return source;
			}
			string text = Canonical(source);
			if (translations.TryGetValue(text, out var value))
			{
				return PreserveWhitespace(source, value);
			}
			Match match = InputPrefix.Match(text);
			if (match.Success)
			{
				string value2 = match.Groups["verb"].Value;
				return PreserveWhitespace(source, ((value2.Length > 0) ? (Translate(value2, depth + 1) + " ") : "") + match.Groups["key"].Value + match.Groups["gap"].Value + Translate(match.Groups["action"].Value, depth + 1));
			}
			foreach (Template template in templates)
			{
				if ((text.StartsWith("<", StringComparison.Ordinal) && !template.Source.StartsWith("<", StringComparison.Ordinal)) || text.IndexOf(template.Anchor, StringComparison.OrdinalIgnoreCase) < 0)
				{
					continue;
				}
				Match match2;
				try
				{
					match2 = template.Pattern.Match(text);
				}
				catch (RegexMatchTimeoutException)
				{
					continue;
				}
				if (match2.Success)
				{
					return PreserveWhitespace(source, Slots.Replace(template.Translated, (Match slot) =>
					{
						string value3 = match2.Groups["v" + slot.Groups[1].Value].Value;
						return (!template.LocalizesArgument(int.Parse(slot.Groups[1].Value))) ? value3 : Translate(value3, depth + 1);
					}));
				}
			}
			string[] array = Markup.Split(source);
			if (array.Length > 1)
			{
				for (int num = 0; num < array.Length; num++)
				{
					if (array[num].Length > 0 && array[num][0] != '<' && array[num] != "\n")
					{
						array[num] = Translate(array[num], depth + 1);
					}
				}
				return string.Concat(array);
			}
			array = Layout.Split(source);
			if (array.Length > 1)
			{
				for (int num2 = 0; num2 < array.Length; num2 += 2)
				{
					array[num2] = Translate(array[num2], depth + 1);
				}
				return string.Concat(array);
			}
			return source;
		}

		public static string Format(string source, params object[] values)
		{
			if (NeedleStackWording.Active && source != null)
			{
				source = VaryForNeedleStack(source);
			}
			string key = Canonical(source);
			string format = (translations.TryGetValue(key, out var value) ? value : source);
			foreach (Template template in templates)
			{
				if (string.Equals(template.Source, key, StringComparison.OrdinalIgnoreCase))
				{
					format = template.Translated;
					break;
				}
			}
			return string.Format(Culture, format, values);
		}

		public static string PlayerText(string value)
		{
			return "<noparse>" + (value ?? string.Empty).Replace("</noparse>", "</no\u200bparse>", StringComparison.OrdinalIgnoreCase) + "</noparse>";
		}

		private static string PreserveWhitespace(string source, string result)
		{
			int i = 0;
			int num;
			for (num = source.Length; i < num && char.IsWhiteSpace(source[i]); i++)
			{
			}
			while (num > i && char.IsWhiteSpace(source[num - 1]))
			{
				num--;
			}
			return source.Substring(0, i) + result + source.Substring(num);
		}

		public static void KeepOriginal(TMP_Text text)
		{
			if (!(text == null))
			{
				labels.Add(text);
				text.textPreprocessor = OriginalProcessor;
				text.havePropertiesChanged = true;
			}
		}

		public static void Attach(TMP_Text text)
		{
			if (!Application.isPlaying || text == null || GameUiTypography.IsVersionLabel(text))
			{
				return;
			}
			TMP_InputField componentInParent = text.GetComponentInParent<TMP_InputField>(includeInactive: true);
			if (componentInParent != null && text == componentInParent.textComponent)
			{
				return;
			}
			if (text.GetComponentInParent<NetworkPlayerNameTag>(includeInactive: true) != null)
			{
				KeepOriginal(text);
			}
			else
			{
				if ((text.textPreprocessor != null && text.textPreprocessor != Processor) || !labels.Add(text))
				{
					return;
				}
				text.textPreprocessor = Processor;
				text.havePropertiesChanged = true;
				if (labels.Count % 128 == 0)
				{
					labels.RemoveWhere((TMP_Text t) => t == null);
				}
			}
		}

		private static void OnTextChanged(UnityEngine.Object target)
		{
			if (target is TMP_Text text)
			{
				Attach(text);
				GameUiTypography.Apply(text);
			}
		}

		private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
		{
			GameObject[] rootGameObjects = scene.GetRootGameObjects();
			for (int i = 0; i < rootGameObjects.Length; i++)
			{
				TMP_Text[] componentsInChildren = rootGameObjects[i].GetComponentsInChildren<TMP_Text>(includeInactive: true);
				for (int j = 0; j < componentsInChildren.Length; j++)
				{
					Attach(componentsInChildren[j]);
				}
			}
		}

		internal static void RefreshInputGlyphs()
		{
			foreach (TMP_Text label in labels)
			{
				if (label != null)
				{
					label.havePropertiesChanged = true;
				}
			}
		}
	}
}
