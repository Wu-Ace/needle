using System;
using NeedleInAHaystack.Gameplay;

namespace NeedleInAHaystack
{
	public static class ModeLeaderboardPolicy
	{
		public static readonly LeaderboardGameMode[] BrowsableModes = new LeaderboardGameMode[7]
		{
			LeaderboardGameMode.Campaign,
			LeaderboardGameMode.Legacy,
			LeaderboardGameMode.MultiHaystacks,
			LeaderboardGameMode.Impossible,
			LeaderboardGameMode.Competitive,
			LeaderboardGameMode.Endless,
			LeaderboardGameMode.NeedleStack
		};

		public static readonly LeaderboardGameMode[] MenuModes = new LeaderboardGameMode[7]
		{
			LeaderboardGameMode.Campaign,
			LeaderboardGameMode.Endless,
			LeaderboardGameMode.MultiHaystacks,
			LeaderboardGameMode.Impossible,
			LeaderboardGameMode.Legacy,
			LeaderboardGameMode.NeedleStack,
			LeaderboardGameMode.Royale
		};

		public const string RoyaleWinsBoard = "Needle Royale Wins";

		public static readonly LeaderboardMetric[] BrowsableMetrics = new LeaderboardMetric[4]
		{
			LeaderboardMetric.NeedleTime,
			LeaderboardMetric.Hay,
			LeaderboardMetric.Money,
			LeaderboardMetric.ClearTime
		};

		public static readonly int[] Sizes = new int[6] { 1, 2, 4, 6, 7, 8 };

		public static readonly int[] RetiredSizes = new int[4] { 1, 2, 4, 6 };

		internal const long LargestHayPieces = 50000000L;

		public static bool Timed(LeaderboardMetric metric)
		{
			if (metric != LeaderboardMetric.NeedleTime)
			{
				return metric == LeaderboardMetric.ClearTime;
			}
			return true;
		}

		public static bool HasSizes(LeaderboardGameMode mode)
		{
			if (mode != LeaderboardGameMode.Campaign && mode != LeaderboardGameMode.Legacy && mode != LeaderboardGameMode.Impossible)
			{
				return mode == LeaderboardGameMode.NeedleStack;
			}
			return true;
		}

		public static bool SplitsBySize(LeaderboardGameMode mode, LeaderboardMetric metric)
		{
			if (HasSizes(mode))
			{
				if (metric != LeaderboardMetric.Hay)
				{
					return metric != LeaderboardMetric.Money;
				}
				return false;
			}
			return false;
		}

		public static bool EncodesTotals(LeaderboardMetric metric)
		{
			if (metric != LeaderboardMetric.Hay)
			{
				return metric == LeaderboardMetric.Money;
			}
			return true;
		}

		public static long MostHayARunHolds(int resets)
		{
			return (1L + (long)Math.Max(0, resets)) * 2 * 50000000;
		}

		public static string[] MergedFrom(LeaderboardGameMode mode, LeaderboardMetric metric, int haystackSize)
		{
			if (!EncodesTotals(metric) || mode == LeaderboardGameMode.Endless || mode == LeaderboardGameMode.NeedleStack)
			{
				return null;
			}
			string[] array = RetiredSources(mode, metric);
			string[] array2 = new string[1 + ((array != null) ? array.Length : 0)];
			array2[0] = RawName(mode, metric, haystackSize);
			array?.CopyTo(array2, 1);
			return array2;
		}

		private static string[] RetiredSources(LeaderboardGameMode mode, LeaderboardMetric metric)
		{
			if (metric == LeaderboardMetric.Money)
			{
				if (!HasSizes(mode))
				{
					return new string[1] { BoardTitle(mode) + " - " + MetricTitle(metric) };
				}
				string[] array = new string[RetiredSizes.Length * 2];
				for (int i = 0; i < RetiredSizes.Length; i++)
				{
					array[i] = BoardTitle(mode) + " " + SizeTitle(RetiredSizes[i]) + " - " + MetricTitle(metric);
					array[RetiredSizes.Length + i] = BoardTitle(mode) + " " + SizeTitle(RetiredSizes[i]) + " - " + BoardMetricTitle(metric);
				}
				return array;
			}
			if (!HasSizes(mode) || SplitsBySize(mode, metric))
			{
				return null;
			}
			string[] array2 = new string[RetiredSizes.Length];
			for (int j = 0; j < RetiredSizes.Length; j++)
			{
				array2[j] = BoardTitle(mode) + " " + SizeTitle(RetiredSizes[j]) + " - " + MetricTitle(metric);
			}
			return array2;
		}

		public static int MergeDivisor(LeaderboardMetric metric, string source)
		{
			if (metric != LeaderboardMetric.Money || !source.EndsWith(" - " + MetricTitle(metric), StringComparison.Ordinal))
			{
				return 1;
			}
			return 100;
		}

		public static int MergeGroup(LeaderboardMetric metric, int sourceCount, int index)
		{
			if (EncodesTotals(metric))
			{
				if (index == 0)
				{
					return -1;
				}
				sourceCount--;
				index--;
			}
			if (metric != LeaderboardMetric.Money || sourceCount != RetiredSizes.Length * 2)
			{
				return index;
			}
			return index % RetiredSizes.Length;
		}

		public static bool ScoresInWholeDollars(LeaderboardMetric metric)
		{
			return metric == LeaderboardMetric.Money;
		}

		private static string BoardMetricTitle(LeaderboardMetric metric)
		{
			if (metric != LeaderboardMetric.Money)
			{
				return MetricTitle(metric);
			}
			return "Dollars Earned";
		}

		private static string ModeMetricTitle(LeaderboardGameMode mode, LeaderboardMetric metric)
		{
			if (mode != LeaderboardGameMode.NeedleStack)
			{
				return BoardMetricTitle(metric);
			}
			return metric switch
			{
				LeaderboardMetric.NeedleTime => "Hay Time", 
				LeaderboardMetric.Hay => "Needles Collected", 
				_ => BoardMetricTitle(metric), 
			};
		}

		public static bool Supports(LeaderboardGameMode mode, LeaderboardMetric metric)
		{
			if (mode != LeaderboardGameMode.Royale)
			{
				if (Array.IndexOf(BrowsableModes, mode) >= 0 && Array.IndexOf(BrowsableMetrics, metric) >= 0 && (mode != LeaderboardGameMode.Competitive || metric != LeaderboardMetric.ClearTime))
				{
					if (mode == LeaderboardGameMode.Endless)
					{
						return !Timed(metric);
					}
					return true;
				}
				return false;
			}
			return metric == LeaderboardMetric.Wins;
		}

		public static string Title(LeaderboardGameMode mode)
		{
			return mode switch
			{
				LeaderboardGameMode.MultiHaystacks => "Multi-Haystacks", 
				LeaderboardGameMode.Impossible => "Impossible", 
				LeaderboardGameMode.Competitive => "Competitive", 
				LeaderboardGameMode.Legacy => "Legacy", 
				LeaderboardGameMode.Endless => "Endless", 
				LeaderboardGameMode.Royale => "Needle Royale", 
				LeaderboardGameMode.NeedleStack => "Hay in a Needle Stack", 
				_ => "Campaign", 
			};
		}

		private static string BoardTitle(LeaderboardGameMode mode)
		{
			return mode switch
			{
				LeaderboardGameMode.Legacy => "Campaign", 
				LeaderboardGameMode.Campaign => "Physics Campaign", 
				_ => Title(mode), 
			};
		}

		public static string MetricTitle(LeaderboardMetric metric)
		{
			return metric switch
			{
				LeaderboardMetric.Hay => "Hay Collected", 
				LeaderboardMetric.Money => "Money Earned", 
				LeaderboardMetric.ClearTime => "Clear Time", 
				LeaderboardMetric.Wins => "Wins", 
				_ => "Needle Time", 
			};
		}

		public static string SizeTitle(int haystackSize)
		{
			return NeedleHaystackPlayerScale.NormalizeSelectableSize(haystackSize) switch
			{
				1 => "Small", 
				2 => "Medium", 
				4 => "Large", 
				6 => "Massive", 
				7 => "Colossal", 
				_ => "Titan", 
			};
		}

		public static string Name(LeaderboardGameMode mode, LeaderboardMetric metric, int haystackSize)
		{
			if (mode != LeaderboardGameMode.Royale)
			{
				if (!EncodesTotals(metric))
				{
					return RawName(mode, metric, haystackSize);
				}
				return RawName(mode, metric, haystackSize) + " v2";
			}
			return "Needle Royale Wins";
		}

		private static string RawName(LeaderboardGameMode mode, LeaderboardMetric metric, int haystackSize)
		{
			if (!SplitsBySize(mode, metric))
			{
				return BoardTitle(mode) + " - " + ModeMetricTitle(mode, metric);
			}
			return BoardTitle(mode) + " " + SizeTitle(haystackSize) + " - " + ModeMetricTitle(mode, metric);
		}

		public static LeaderboardGameMode ModeOf(bool competitive, bool impossible, bool multiHaystacks, bool legacy = false, bool endless = false)
		{
			if (!competitive)
			{
				if (!impossible)
				{
					if (!endless)
					{
						if (!multiHaystacks)
						{
							if (!legacy)
							{
								return LeaderboardGameMode.Campaign;
							}
							return LeaderboardGameMode.Legacy;
						}
						return LeaderboardGameMode.MultiHaystacks;
					}
					return LeaderboardGameMode.Endless;
				}
				return LeaderboardGameMode.Impossible;
			}
			return LeaderboardGameMode.Competitive;
		}

		public static LeaderboardGameMode RunModeOf(bool needleStack, bool competitive, bool impossible, bool multiHaystacks, bool legacy, bool endless)
		{
			if (!needleStack)
			{
				return ModeOf(competitive, impossible, multiHaystacks, legacy, endless);
			}
			return LeaderboardGameMode.NeedleStack;
		}

		public static bool Records(LeaderboardGameMode mode, LeaderboardMetric metric, bool endless)
		{
			if (Supports(mode, metric))
			{
				if (endless)
				{
					return !Timed(metric);
				}
				return true;
			}
			return false;
		}
	}
}
