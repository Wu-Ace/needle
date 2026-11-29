using System;

namespace NeedleInAHaystack
{
	internal static class JoinLobbyFilters
	{
		internal const string ModeKey = "ctr_mode";

		internal const string StreamerKey = "ctr_streamer";

		internal const string Campaign = "campaign";

		internal const string Chill = "chill";

		internal const string Endless = "endless";

		internal const string MultiHaystacks = "multi";

		internal const string Impossible = "impossible";

		internal const string Legacy = "legacy";

		internal const string FreePlay = "freeplay";

		internal const string Competitive = "competitive";

		internal const string Streamer = "streamer";

		internal const string AnyModeLabel = "Any mode";

		internal const string RoyaleServers = "royale";

		internal const string RoyaleServersLabel = "Needle Royale servers";

		internal static readonly string[] ModeIds = new string[9] { "campaign", "chill", "endless", "multi", "impossible", "legacy", "freeplay", "competitive", "streamer" };

		internal static readonly string[] ModeLabels = new string[9] { "Campaign", "Chill", "Endless", "Multi-Haystacks", "Impossible Mode", "Legacy", "Free Play", "Competitive", "Interactive Streamer Mode" };

		internal const int CloseBelowMs = 80;

		internal const int FarBelowMs = 160;

		internal const int Close = 1;

		internal const int Far = 2;

		internal const int VeryFar = 4;

		internal const int AllLatencies = 7;

		internal static readonly int[] PingChoices = new int[3] { 7, 1, 3 };

		internal static readonly string[] PingChoiceLabels = new string[3] { "Ping: any", "Ping: close", "Ping: close or far" };

		internal const int MaximumMinimumPlayers = 6;

		internal static string ModeLabel(string mode)
		{
			int num = (string.IsNullOrEmpty(mode) ? (-1) : Array.IndexOf(ModeIds, mode));
			if (num < 0)
			{
				return string.Empty;
			}
			return ModeLabels[num];
		}

		internal static int LatencyOf(int pingMs)
		{
			if (pingMs >= 0)
			{
				if (pingMs >= 80)
				{
					if (pingMs >= 160)
					{
						return 4;
					}
					return 2;
				}
				return 1;
			}
			return 0;
		}

		internal static int PingChoiceOf(int latencies)
		{
			return Math.Max(0, Array.IndexOf(PingChoices, latencies & 7));
		}

		internal static bool Matches(string mode, bool streamer, int members, int memberLimit, int pingMs, string modeFilter, int minimumPlayers, bool showFull, int latencies)
		{
			if (!showFull && memberLimit > 0 && members >= memberLimit)
			{
				return false;
			}
			if (minimumPlayers > 1 && members < minimumPlayers)
			{
				return false;
			}
			int num = LatencyOf(pingMs);
			if (num != 0 && (latencies & num) == 0)
			{
				return false;
			}
			if (string.IsNullOrEmpty(modeFilter))
			{
				return true;
			}
			if (modeFilter == "streamer")
			{
				return streamer;
			}
			return string.Equals(mode, modeFilter, StringComparison.Ordinal);
		}

		internal static bool MatchesServer(bool official, int players, int maxPlayers, int pingMs, string modeFilter, int minimumPlayers, bool showFull, int latencies)
		{
			return MatchesServerOfMode(official, players, maxPlayers, pingMs, modeFilter, minimumPlayers, showFull, latencies, endless: false);
		}

		internal static bool MatchesServerOfMode(bool official, int players, int maxPlayers, int pingMs, string modeFilter, int minimumPlayers, bool showFull, int latencies, bool endless)
		{
			string text = (endless ? "endless" : "royale");
			if (!string.IsNullOrEmpty(modeFilter) && modeFilter != text)
			{
				return false;
			}
			return Matches(text, streamer: false, players, maxPlayers, official ? (-1) : pingMs, string.Empty, minimumPlayers, showFull, latencies);
		}

		internal static int SearchDistance(int latencies)
		{
			if ((latencies & 4) == 0)
			{
				if ((latencies & 2) == 0)
				{
					return 0;
				}
				return 1;
			}
			return 2;
		}

		internal static string ModeOf(bool competitive, bool impossible, bool chill, bool endless, bool multiHaystacks, bool legacy, bool freePlay)
		{
			if (competitive)
			{
				return "competitive";
			}
			if (impossible)
			{
				return "impossible";
			}
			if (chill)
			{
				return "chill";
			}
			if (endless)
			{
				return "endless";
			}
			if (multiHaystacks)
			{
				return "multi";
			}
			if (legacy)
			{
				return "legacy";
			}
			if (!freePlay)
			{
				return "campaign";
			}
			return "freeplay";
		}
	}
}
