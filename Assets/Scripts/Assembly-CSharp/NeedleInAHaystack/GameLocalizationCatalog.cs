using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace NeedleInAHaystack
{
	public sealed class GameLocalizationCatalog : ScriptableObject
	{
		[Serializable]
		internal sealed class BundledTables : ITableProvider
		{
			[SerializeField]
			private GameLocalizationCatalog catalog;

			public BundledTables(GameLocalizationCatalog catalog)
			{
				this.catalog = catalog;
			}

			public AsyncOperationHandle<TTable> ProvideTableAsync<TTable>(string collectionName, Locale locale) where TTable : LocalizationTable
			{
				if (collectionName != "Game text")
				{
					return default;
				}
				if (catalog == null)
				{
					catalog = GameLocalization.Catalog;
				}
				TTable val = ((catalog != null && locale != null) ? (catalog.Table(locale.Identifier.Code) as TTable) : null);
				if (val == null && catalog != null && locale != null && GameLocalizationSupplement.HasTranslations(locale.Identifier.Code))
					val = catalog.Table("en") as TTable;
				return Addressables.ResourceManager.CreateCompletedOperation(val, (val == null) ? "Missing bundled localization table." : null);
			}
		}

		[Serializable]
		internal sealed class BundledLocales : ILocalesProvider
		{
			[SerializeField]
			private List<Locale> locales;

			public List<Locale> Locales => locales ?? (locales = new List<Locale>((GameLocalization.Catalog != null) ? GameLocalization.Catalog.locales : Array.Empty<Locale>()));

			public BundledLocales(IEnumerable<Locale> source)
			{
				locales = new List<Locale>(source);
			}

			public Locale GetLocale(LocaleIdentifier id)
			{
				return Locales.Find((Locale locale) => locale.Identifier == id);
			}

			public void AddLocale(Locale locale)
			{
				if (!Locales.Contains(locale))
				{
					Locales.Add(locale);
				}
			}

			public bool RemoveLocale(Locale locale)
			{
				return Locales.Remove(locale);
			}
		}

		public const string TableName = "Game text";

		public const string TraditionalChineseFontResource = "Localization/Traditional Chinese SDF";

		public const string ThaiFontResource = "Localization/Thai SDF";

		public const string ExtendedLatinFontResource = "Localization/Latin Extended SDF";

		public const string DisplayExtensionFontResource = "Localization/Main Display Extended SDF";

		public Locale[] locales = Array.Empty<Locale>();

		public StringTable[] tables = Array.Empty<StringTable>();

		public string sourceDigest;

		public TMP_FontAsset latinFallback;

		public TMP_FontAsset chineseFont;

		public TMP_FontAsset japaneseFont;

		public TMP_FontAsset koreanFont;

		public Font latinSource;

		public Font chineseSource;

		public Font japaneseSource;

		public Font koreanSource;

		[NonSerialized]
		private Dictionary<string, StringTable> loadedTables;

		[NonSerialized]
		private Dictionary<string, TMP_FontAsset> loadedFonts;

		public TMP_FontAsset ThaiFont => LoadFont("Localization/Thai SDF");

		public TMP_FontAsset ExtendedLatinFont => LoadFont("Localization/Latin Extended SDF");

		public TMP_FontAsset DisplayExtensionFont => LoadFont("Localization/Main Display Extended SDF");

		public StringTable Table(string code)
		{
			if (string.IsNullOrEmpty(code))
			{
				return null;
			}
			if (tables != null && tables.Length != 0)
			{
				StringTable stringTable = Array.Find(tables, (StringTable t) => t != null && t.LocaleIdentifier.Code == code);
				if (stringTable != null)
				{
					FillMissingEntries(stringTable, code);
					return stringTable;
				}
			}
			if (loadedTables == null)
			{
				loadedTables = new Dictionary<string, StringTable>(StringComparer.Ordinal);
			}
			if (loadedTables.TryGetValue(code, out var value) && value != null)
			{
				return value;
			}
			GameLocalizationLanguage gameLocalizationLanguage = Resources.Load<GameLocalizationLanguage>("Localization/Languages/" + code);
			value = ((gameLocalizationLanguage != null) ? gameLocalizationLanguage.table : null);
			if (value == null && GameLocalizationSupplement.HasTranslations(code))
			{
				value = CreateSupplementalTable(code, Table("en"));
			}
			if (value != null)
			{
				FillMissingEntries(value, code);
				loadedTables[code] = value;
			}
			return value;
		}

		private readonly HashSet<StringTable> checkedTables = new HashSet<StringTable>();

		private void FillMissingEntries(StringTable table, string code)
		{
			if (!checkedTables.Add(table))
				return;

			var additions = GameLocalizationSupplement.LoadTableGaps(code);
			if (additions == null)
				return;

			foreach (var entry in additions)
			{
				if (table.GetEntry(entry.Key) == null)
					table.AddEntry(entry.Key, entry.Value);
			}
		}

		private static StringTable CreateSupplementalTable(string code, StringTable source)
		{
			if (source == null)
				return null;

			var copy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			GameLocalizationSupplement.AddTranslations(code, copy);
			var table = CreateInstance<StringTable>();
			table.SharedData = source.SharedData;
			table.LocaleIdentifier = new LocaleIdentifier(code);
			foreach (StringTableEntry entry in source.Values)
			{
				string text = entry.LocalizedValue;
				if (text != null && copy.TryGetValue(GameLocalization.Canonical(text), out var translated))
					text = translated;
				table.AddEntry(entry.KeyId, text);
			}
			return table;
		}

		public void RetainTables(string first, string second)
		{
			if (loadedTables == null || loadedTables.Count <= 2)
			{
				return;
			}
			List<string> list = new List<string>();
			foreach (string key in loadedTables.Keys)
			{
				if (key != first && key != second)
				{
					list.Add(key);
				}
			}
			foreach (string item in list)
			{
				loadedTables.Remove(item);
			}
		}

		public TMP_FontAsset Font(string code)
		{
			switch (code)
			{
			case "zh-Hans":
				return chineseFont;
			case "ja":
				return japaneseFont;
			case "ko":
				return koreanFont;
			case "ru":
				return latinFallback;
			case "zh-Hant":
				return LoadFont("Localization/Traditional Chinese SDF");
			case "th":
				return LoadFont("Localization/Thai SDF");
			case "uk":
			case "vi":
			case "el":
			case "bg":
			case "az":
			case "hr":
				return LoadFont("Localization/Latin Extended SDF");
			default:
				return GameLocalizationSupplement.Font(code);
			}
		}

		public Font Source(string code)
		{
			switch (code)
			{
			case "zh-Hans":
				return chineseSource;
			case "ja":
				return japaneseSource;
			case "ko":
				return koreanSource;
			case "ru":
				return latinSource;
			case "zh-Hant":
			case "th":
			case "uk":
			case "vi":
			case "el":
			case "bg":
				return (Font(code) != null) ? Font(code).sourceFontFile : null;
			default:
				return null;
			}
		}

		private TMP_FontAsset LoadFont(string path)
		{
			if (loadedFonts == null)
			{
				loadedFonts = new Dictionary<string, TMP_FontAsset>(StringComparer.Ordinal);
			}
			if (loadedFonts.TryGetValue(path, out var value) && value != null)
			{
				return value;
			}
			value = Resources.Load<TMP_FontAsset>(path);
			// Keep the font's baked features. Looking up GSUB again for every new
			// glyph in the extended Latin atlas spikes native memory on a locale change.
			if (value && path == "Localization/Latin Extended SDF") value.getFontFeatures = false;
			if (value != null)
			{
				loadedFonts[path] = value;
			}
			return value;
		}
	}
}
