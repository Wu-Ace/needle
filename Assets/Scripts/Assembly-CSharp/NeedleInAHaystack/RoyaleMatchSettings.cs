using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace NeedleInAHaystack
{
	public sealed class RoyaleMatchSettings
	{
		private enum Kind
		{
			Integer = 0,
			Number = 1,
			Switch = 2,
			Dollars = 3
		}

		private sealed class Key
		{
			public string Name;

			public string Group;

			public string Help;

			public Kind Kind;

			public double Minimum;

			public double Maximum;

			public string[] Arguments;

			public Func<RoyaleMatchSettings, double> Get;

			public Action<RoyaleMatchSettings, double> Set;
		}

		public int MaxPlayers = 50;

		public int MinPlayers = 4;

		public float FastCountdownShare = 0.7f;

		public float CountdownSeconds = 60f;

		public float FastCountdownSeconds = 15f;

		public float HoldSeconds = 20f;

		public float RespawnSeconds = 6f;

		public float KillCreditSeconds = 10f;

		public float VictorySeconds = 15f;

		public bool KnockoutDrops = true;

		public float SupplyFirstMinimum = 60f;

		public float SupplyFirstMaximum = 120f;

		public float SupplyGapMinimum = 240f;

		public float SupplyGapMaximum = 300f;

		public int SupplyCrates = 3;

		public int SupplyMaximumCrates = 18;

		public float SupplyCrateSpacing = 20f;

		public float SupplyLeadSeconds = 7f;

		public float SupplyTailSeconds = 9f;

		public float SupplyDescentSeconds = 8f;

		public float PriceFactor = 0.25f;

		public long StartingMoney = 2500L;

		public float MusicFadeInSeconds = 3f;

		public float DigBurst = 30f;

		public float DigPerSecond = 25f;

		private static readonly Key[] Keys = new Key[25]
		{
			K("players", "max_players", Kind.Integer, 2.0, 50.0, "Most players on the server at once. Steam's server list and the join check follow it; players already in stay when it is lowered.", (RoyaleMatchSettings s) => s.MaxPlayers, (RoyaleMatchSettings s, double v) =>
			{
				s.MaxPlayers = (int)v;
			}, "-royale-max-players"),
			K("players", "min_players", Kind.Integer, 1.0, 50.0, "Players a match waits for (its warmup) before the countdown starts.", (RoyaleMatchSettings s) => s.MinPlayers, (RoyaleMatchSettings s, double v) =>
			{
				s.MinPlayers = (int)v;
			}, "-royale-min-players"),
			K("players", "fast_countdown_share", Kind.Number, 0.05, 1.0, "The countdown is cut to fast_countdown_seconds once this share of max_players is present (0.7: 35 of 50).", (RoyaleMatchSettings s) => s.FastCountdownShare, (RoyaleMatchSettings s, double v) =>
			{
				s.FastCountdownShare = (float)v;
			}),
			K("match", "countdown_seconds", Kind.Number, 3.0, 600.0, "The countdown before a match, once enough players are present.", (RoyaleMatchSettings s) => s.CountdownSeconds, (RoyaleMatchSettings s, double v) =>
			{
				s.CountdownSeconds = (float)v;
			}, "-royale-countdown-seconds"),
			K("match", "fast_countdown_seconds", Kind.Number, 1.0, 600.0, "The countdown when the server is nearly full (never longer than countdown_seconds).", (RoyaleMatchSettings s) => s.FastCountdownSeconds, (RoyaleMatchSettings s, double v) =>
			{
				s.FastCountdownSeconds = (float)v;
			}),
			K("match", "hold_seconds", Kind.Number, 1.0, 300.0, "How long a player must hold the needle in hand to win.", (RoyaleMatchSettings s) => s.HoldSeconds, (RoyaleMatchSettings s, double v) =>
			{
				s.HoldSeconds = (float)v;
			}, "-royale-hold-seconds"),
			K("match", "respawn_seconds", Kind.Number, 1.0, 120.0, "How long a knocked-out player stays down before they are back on their feet.", (RoyaleMatchSettings s) => s.RespawnSeconds, (RoyaleMatchSettings s, double v) =>
			{
				s.RespawnSeconds = (float)v;
			}, "-royale-respawn-seconds"),
			K("match", "kill_credit_seconds", Kind.Number, 1.0, 120.0, "A knockout counts for whoever hurt the player at most this long before.", (RoyaleMatchSettings s) => s.KillCreditSeconds, (RoyaleMatchSettings s, double v) =>
			{
				s.KillCreditSeconds = (float)v;
			}),
			K("match", "victory_seconds", Kind.Number, 3.0, 300.0, "The winner's screen after a match; the next match's warmup starts when it ends.", (RoyaleMatchSettings s) => s.VictorySeconds, (RoyaleMatchSettings s, double v) =>
			{
				s.VictorySeconds = (float)v;
			}, "-royale-victory-seconds"),
			K("match", "knockout_drops", Kind.Switch, 0.0, 1.0, "A knocked-out player drops everything they carry for anyone to take. The needle always drops.", (RoyaleMatchSettings s) => s.KnockoutDrops ? 1 : 0, (RoyaleMatchSettings s, double v) =>
			{
				s.KnockoutDrops = v >= 0.5;
			}),
			K("supply", "supply_first_min_seconds", Kind.Number, 5.0, 3600.0, "The first supply plane comes a random time between these two after the match starts.", (RoyaleMatchSettings s) => s.SupplyFirstMinimum, (RoyaleMatchSettings s, double v) =>
			{
				s.SupplyFirstMinimum = (float)v;
			}, "-royale-supply-first-min-seconds", "-royale-supply-first-seconds"),
			K("supply", "supply_first_max_seconds", Kind.Number, 5.0, 3600.0, "(see supply_first_min_seconds)", (RoyaleMatchSettings s) => s.SupplyFirstMaximum, (RoyaleMatchSettings s, double v) =>
			{
				s.SupplyFirstMaximum = (float)v;
			}, "-royale-supply-first-max-seconds", "-royale-supply-first-seconds"),
			K("supply", "supply_gap_min_seconds", Kind.Number, 5.0, 3600.0, "After that, each plane comes a random time between these two after the last.", (RoyaleMatchSettings s) => s.SupplyGapMinimum, (RoyaleMatchSettings s, double v) =>
			{
				s.SupplyGapMinimum = (float)v;
			}, "-royale-supply-min-seconds", "-royale-supply-seconds"),
			K("supply", "supply_gap_max_seconds", Kind.Number, 5.0, 3600.0, "(see supply_gap_min_seconds)", (RoyaleMatchSettings s) => s.SupplyGapMaximum, (RoyaleMatchSettings s, double v) =>
			{
				s.SupplyGapMaximum = (float)v;
			}, "-royale-supply-max-seconds", "-royale-supply-seconds"),
			K("supply", "supply_crates", Kind.Integer, 1.0, 8.0, "Crates each plane drops.", (RoyaleMatchSettings s) => s.SupplyCrates, (RoyaleMatchSettings s, double v) =>
			{
				s.SupplyCrates = (int)v;
			}),
			K("supply", "supply_max_crates", Kind.Integer, 1.0, 60.0, "Unclaimed crates lying about at most: the oldest go before a new plane's land.", (RoyaleMatchSettings s) => s.SupplyMaximumCrates, (RoyaleMatchSettings s, double v) =>
			{
				s.SupplyMaximumCrates = (int)v;
			}),
			K("supply", "supply_crate_spacing", Kind.Number, 2.0, 60.0, "Metres between one plane's crates along its line.", (RoyaleMatchSettings s) => s.SupplyCrateSpacing, (RoyaleMatchSettings s, double v) =>
			{
				s.SupplyCrateSpacing = (float)v;
			}),
			K("supply", "supply_lead_seconds", Kind.Number, 2.0, 30.0, "The plane's flight from appearing to the drop point.", (RoyaleMatchSettings s) => s.SupplyLeadSeconds, (RoyaleMatchSettings s, double v) =>
			{
				s.SupplyLeadSeconds = (float)v;
			}),
			K("supply", "supply_tail_seconds", Kind.Number, 2.0, 30.0, "The plane's flight from the drop point until it is gone.", (RoyaleMatchSettings s) => s.SupplyTailSeconds, (RoyaleMatchSettings s, double v) =>
			{
				s.SupplyTailSeconds = (float)v;
			}),
			K("supply", "supply_descent_seconds", Kind.Number, 1.0, 30.0, "How long a crate floats down under its parachute.", (RoyaleMatchSettings s) => s.SupplyDescentSeconds, (RoyaleMatchSettings s, double v) =>
			{
				s.SupplyDescentSeconds = (float)v;
			}),
			K("economy", "price_factor", Kind.Number, 0.01, 10.0, "Every Royale price is this share of the co-op price for one player (whole dollars, never under $1).", (RoyaleMatchSettings s) => s.PriceFactor, (RoyaleMatchSettings s, double v) =>
			{
				s.PriceFactor = (float)v;
			}),
			K("economy", "starting_money", Kind.Dollars, 0.0, 1000000.0, "Dollars every player starts a match with (the -royale-start-money argument counts cents).", (RoyaleMatchSettings s) => (double)s.StartingMoney / 100.0, (RoyaleMatchSettings s, double v) =>
			{
				s.StartingMoney = (long)Math.Round(v * 100.0);
			}, "-royale-start-money"),
			K("radio", "radio_fade_in_seconds", Kind.Number, 0.0, 30.0, "The match's radio music fades in over the countdown's last seconds (0: it starts at full volume).", (RoyaleMatchSettings s) => s.MusicFadeInSeconds, (RoyaleMatchSettings s, double v) =>
			{
				s.MusicFadeInSeconds = (float)v;
			}),
			K("digging", "dig_burst", Kind.Number, 1.0, 500.0, "Digs a player may make at once before the human-rate check holds them back.", (RoyaleMatchSettings s) => s.DigBurst, (RoyaleMatchSettings s, double v) =>
			{
				s.DigBurst = (float)v;
			}),
			K("digging", "dig_per_second", Kind.Number, 1.0, 200.0, "Digs a second a player keeps at most (the hand alone allows 25).", (RoyaleMatchSettings s) => s.DigPerSecond, (RoyaleMatchSettings s, double v) =>
			{
				s.DigPerSecond = (float)v;
			})
		};

		private static bool loaded;

		private static string lastWarnings = string.Empty;

		public static IEnumerable<string> KeyNames
		{
			get
			{
				Key[] keys = Keys;
				foreach (Key key in keys)
				{
					yield return key.Name;
				}
			}
		}

		public static RoyaleMatchSettings Current { get; private set; } = new RoyaleMatchSettings();

		public static string ConfigPath => Argument(Environment.GetCommandLineArgs(), "-royale-match-config");

		public static event Action<RoyaleMatchSettings, RoyaleMatchSettings> Applied;

		private static Key K(string group, string name, Kind kind, double minimum, double maximum, string help, Func<RoyaleMatchSettings, double> get, Action<RoyaleMatchSettings, double> set, params string[] arguments)
		{
			return new Key
			{
				Group = group,
				Name = name,
				Kind = kind,
				Minimum = minimum,
				Maximum = maximum,
				Help = help,
				Get = get,
				Set = set,
				Arguments = arguments
			};
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Current = new RoyaleMatchSettings();
			Applied = null;
			loaded = false;
			lastWarnings = string.Empty;
			RoyaleSession.ServerPlayerLimit = 50;
		}

		public static void EnsureLoaded(string reason)
		{
			if (!loaded)
			{
				Reload(reason);
			}
		}

		public static bool Reload(string reason)
		{
			return Reload(reason, ConfigPath, Environment.GetCommandLineArgs());
		}

		internal static bool Reload(string reason, string path, string[] arguments)
		{
			List<string> list = new List<string>();
			RoyaleMatchSettings royaleMatchSettings = Load(path, arguments, list, out var source);
			RoyaleMatchSettings current = Current;
			bool flag = !loaded;
			string text = current.DescribeChanges(royaleMatchSettings);
			string text2 = string.Join("\n", list);
			if (text2 != lastWarnings)
			{
				foreach (string item in list)
				{
					Debug.LogWarning("[RoyaleSettings] " + item);
				}
			}
			lastWarnings = text2;
			Current = royaleMatchSettings;
			loaded = true;
			RoyaleSession.ServerPlayerLimit = royaleMatchSettings.MaxPlayers;
			if (flag)
			{
				Debug.Log("[RoyaleSettings] " + reason + ": " + source + ". In effect:\n" + royaleMatchSettings.Describe());
			}
			else if (text.Length > 0)
			{
				Debug.Log("[RoyaleSettings] " + reason + ": " + source + ". Changed: " + text);
			}
			else
			{
				Debug.Log("[RoyaleSettings] " + reason + ": " + source + ", unchanged.");
			}
			if (flag || text.Length > 0)
			{
				Applied?.Invoke(current, royaleMatchSettings);
			}
			return text.Length > 0;
		}

		public static RoyaleMatchSettings Load(string path, string[] arguments, List<string> warnings, out string source)
		{
			RoyaleMatchSettings royaleMatchSettings = new RoyaleMatchSettings();
			if (string.IsNullOrWhiteSpace(path))
			{
				source = "no settings file (-royale-match-config not given), defaults";
			}
			else if (!File.Exists(path))
			{
				source = "no settings file at " + path + ", defaults";
				warnings?.Add("The match settings file " + path + " does not exist: every setting keeps its default.");
			}
			else
			{
				source = "settings file " + path;
				try
				{
					royaleMatchSettings.ApplyText(File.ReadAllText(path), warnings);
				}
				catch (Exception ex)
				{
					warnings?.Add("Could not read " + path + " (" + ex.GetType().Name + ": " + ex.Message + "): every setting keeps its default.");
					royaleMatchSettings = new RoyaleMatchSettings();
				}
			}
			if (royaleMatchSettings.ApplyArguments(arguments, warnings) > 0)
			{
				source += " with command-line overrides";
			}
			royaleMatchSettings.Validate(warnings);
			return royaleMatchSettings;
		}

		public static RoyaleMatchSettings Parse(string text, List<string> warnings)
		{
			RoyaleMatchSettings royaleMatchSettings = new RoyaleMatchSettings();
			royaleMatchSettings.ApplyText(text, warnings);
			royaleMatchSettings.Validate(warnings);
			return royaleMatchSettings;
		}

		private void ApplyText(string text, List<string> warnings)
		{
			HashSet<string> hashSet = new HashSet<string>();
			string[] array = (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
			for (int i = 0; i < array.Length; i++)
			{
				string text2 = array[i];
				int num = text2.IndexOfAny(new char[2] { '#', ';' });
				if (num >= 0)
				{
					text2 = text2.Substring(0, num);
				}
				text2 = text2.Trim().TrimStart('\ufeff');
				if (text2.Length == 0 || (text2.StartsWith("[", StringComparison.Ordinal) && text2.EndsWith("]", StringComparison.Ordinal)))
				{
					continue;
				}
				int num2 = text2.IndexOf('=');
				if (num2 <= 0)
				{
					warnings?.Add($"Line {i + 1}: \"{text2}\" is not \"key = value\": ignored.");
					continue;
				}
				string text3 = text2.Substring(0, num2).Trim().ToLowerInvariant()
					.Replace('-', '_');
				string text4 = text2.Substring(num2 + 1).Trim().Trim('"', '\'');
				Key key = Find(text3);
				if (key == null)
				{
					string text5 = Nearest(text3);
					warnings?.Add(string.Format("Line {0}: unknown setting \"{1}\"{2}: ignored.", i + 1, text3, (text5 != null) ? (" (did you mean " + text5 + "?)") : string.Empty));
					continue;
				}
				if (!hashSet.Add(key.Name))
				{
					warnings?.Add($"Line {i + 1}: {key.Name} is set more than once: the last one counts.");
				}
				if (!TryParse(key, text4, argument: false, out var parsed))
				{
					warnings?.Add($"Line {i + 1}: {key.Name} = \"{text4}\" is not {Expected(key)}: it keeps {Format(key, key.Get(this))}.");
				}
				else
				{
					key.Set(this, Clamp(key, parsed, $"Line {i + 1}: ", warnings));
				}
			}
		}

		private int ApplyArguments(string[] arguments, List<string> warnings)
		{
			int num = 0;
			if (arguments == null)
			{
				return 0;
			}
			Key[] keys = Keys;
			foreach (Key key in keys)
			{
				if (key.Arguments == null)
				{
					continue;
				}
				string[] arguments2 = key.Arguments;
				foreach (string text in arguments2)
				{
					string text2 = Argument(arguments, text);
					if (text2 != null)
					{
						if (TryParse(key, text2, argument: true, out var parsed))
						{
							key.Set(this, Clamp(key, parsed, text + ": ", warnings));
							num++;
							break;
						}
						warnings?.Add(text + " " + text2 + " is not " + Expected(key) + ": ignored.");
					}
				}
			}
			return num;
		}

		private static bool TryParse(Key key, string value, bool argument, out double parsed)
		{
			parsed = 0.0;
			if (string.IsNullOrWhiteSpace(value))
			{
				return false;
			}
			value = value.Trim();
			if (key.Kind == Kind.Switch)
			{
				switch (value.ToLowerInvariant())
				{
				case "true":
				case "yes":
				case "on":
				case "1":
					parsed = 1.0;
					return true;
				case "false":
				case "no":
				case "off":
				case "0":
					parsed = 0.0;
					return true;
				default:
					return false;
				}
			}
			if (!double.TryParse(value.TrimStart('$'), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) || double.IsNaN(parsed) || double.IsInfinity(parsed))
			{
				return false;
			}
			if (key.Kind == Kind.Integer && Math.Abs(parsed - Math.Round(parsed)) > 1E-09)
			{
				return false;
			}
			if ((key.Kind == Kind.Dollars) & argument)
			{
				parsed /= 100.0;
			}
			return true;
		}

		private static double Clamp(Key key, double value, string where, List<string> warnings)
		{
			double num = Math.Max(key.Minimum, Math.Min(key.Maximum, value));
			if (key.Kind == Kind.Integer)
			{
				num = Math.Round(num);
			}
			if (key.Kind == Kind.Dollars)
			{
				num = Math.Round(num, 2);
			}
			if (Math.Abs(num - value) > 1E-09 && key.Kind != Kind.Switch)
			{
				warnings?.Add(where + key.Name + " = " + Format(key, value) + " is outside " + Format(key, key.Minimum) + " to " + Format(key, key.Maximum) + ": using " + Format(key, num) + ".");
			}
			return num;
		}

		private void Validate(List<string> warnings)
		{
			if (MinPlayers > MaxPlayers)
			{
				warnings?.Add($"min_players {MinPlayers} is more than max_players {MaxPlayers}: using {MaxPlayers}.");
				MinPlayers = MaxPlayers;
			}
			if (SupplyFirstMaximum < SupplyFirstMinimum)
			{
				warnings?.Add($"supply_first_max_seconds {SupplyFirstMaximum:0.##} is under supply_first_min_seconds {SupplyFirstMinimum:0.##}: using {SupplyFirstMinimum:0.##}.");
				SupplyFirstMaximum = SupplyFirstMinimum;
			}
			if (SupplyGapMaximum < SupplyGapMinimum)
			{
				warnings?.Add($"supply_gap_max_seconds {SupplyGapMaximum:0.##} is under supply_gap_min_seconds {SupplyGapMinimum:0.##}: using {SupplyGapMinimum:0.##}.");
				SupplyGapMaximum = SupplyGapMinimum;
			}
			if (FastCountdownSeconds > CountdownSeconds)
			{
				warnings?.Add($"fast_countdown_seconds {FastCountdownSeconds:0.##} is longer than countdown_seconds {CountdownSeconds:0.##}: a full server waits countdown_seconds.");
			}
		}

		private static Key Find(string name)
		{
			Key[] keys = Keys;
			foreach (Key key in keys)
			{
				if (key.Name == name)
				{
					return key;
				}
			}
			return null;
		}

		private static string Nearest(string name)
		{
			string result = null;
			int num = int.MaxValue;
			Key[] keys = Keys;
			foreach (Key key in keys)
			{
				int num2 = Distance(name, key.Name);
				if (num2 < num)
				{
					num = num2;
					result = key.Name;
				}
			}
			if (num > Math.Max(2, name.Length / 3))
			{
				return null;
			}
			return result;
		}

		private static int Distance(string a, string b)
		{
			int[] array = new int[b.Length + 1];
			for (int i = 0; i <= b.Length; i++)
			{
				array[i] = i;
			}
			for (int j = 1; j <= a.Length; j++)
			{
				int num = array[0];
				array[0] = j;
				for (int k = 1; k <= b.Length; k++)
				{
					int num2 = array[k];
					array[k] = Math.Min(Math.Min(array[k] + 1, array[k - 1] + 1), num + ((a[j - 1] != b[k - 1]) ? 1 : 0));
					num = num2;
				}
			}
			return array[b.Length];
		}

		private static string Expected(Key key)
		{
			return key.Kind switch
			{
				Kind.Switch => "true or false", 
				Kind.Integer => "a whole number", 
				_ => "a number", 
			};
		}

		private static string Format(Key key, double value)
		{
			return key.Kind switch
			{
				Kind.Switch => (value >= 0.5) ? "true" : "false", 
				Kind.Integer => ((long)Math.Round(value)).ToString(CultureInfo.InvariantCulture), 
				_ => value.ToString("0.###", CultureInfo.InvariantCulture), 
			};
		}

		private static string Argument(string[] arguments, string name)
		{
			if (arguments == null)
			{
				return null;
			}
			for (int num = arguments.Length - 2; num >= 0; num--)
			{
				if (string.Equals(arguments[num], name, StringComparison.OrdinalIgnoreCase))
				{
					return arguments[num + 1];
				}
			}
			return null;
		}

		public string Describe()
		{
			StringBuilder stringBuilder = new StringBuilder();
			string text = null;
			Key[] keys = Keys;
			foreach (Key key in keys)
			{
				if (key.Group != text)
				{
					text = key.Group;
					stringBuilder.Append('[').Append(text).Append("]\n");
				}
				stringBuilder.Append("  ").Append(key.Name).Append(" = ")
					.Append(Format(key, key.Get(this)))
					.Append('\n');
			}
			return stringBuilder.ToString().TrimEnd('\n');
		}

		public string DescribeChanges(RoyaleMatchSettings next)
		{
			List<string> list = new List<string>();
			Key[] keys = Keys;
			foreach (Key key in keys)
			{
				double num = key.Get(this);
				double num2 = key.Get(next);
				if (Math.Abs(num - num2) > 1E-06)
				{
					list.Add(key.Name + " " + Format(key, num) + " -> " + Format(key, num2));
				}
			}
			return string.Join(", ", list);
		}

		public string ValueText(string name)
		{
			Key key = Find(name);
			if (key == null)
			{
				return null;
			}
			return Format(key, key.Get(this));
		}

		public static string ExampleText()
		{
			RoyaleMatchSettings arg = new RoyaleMatchSettings();
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.Append("# Needle Royale match settings (one file per server instance).\n");
			stringBuilder.Append("# start-server.sh passes /etc/needle-royale/<instance>.match.cfg to the server when it exists\n");
			stringBuilder.Append("# (ROYALE_MATCH_CONFIG names another file). Every line is \"key = value\"; # or ; starts a comment.\n");
			stringBuilder.Append("# A key left out keeps the default shown here. A value out of range is clamped and an unknown\n");
			stringBuilder.Append("# key is reported in the server's log. The server reads this file when it starts, when each match\n");
			stringBuilder.Append("# begins and as its countdown starts: a change applies to the next match, no restart needed.\n");
			stringBuilder.Append("# Command-line arguments (-royale-hold-seconds and the others) win over this file.\n");
			string text = null;
			Key[] keys = Keys;
			foreach (Key key in keys)
			{
				if (key.Group != text)
				{
					text = key.Group;
					stringBuilder.Append('\n').Append('[').Append(text)
						.Append("]\n");
				}
				stringBuilder.Append("# ").Append(key.Help).Append((key.Kind == Kind.Switch) ? " (true or false)\n" : (" (" + Format(key, key.Minimum) + " to " + Format(key, key.Maximum) + ")\n"));
				stringBuilder.Append(key.Name).Append(" = ").Append(Format(key, key.Get(arg)))
					.Append('\n');
			}
			return stringBuilder.ToString();
		}
	}
}
