using System;

namespace NeedleInAHaystack
{
	public static class ConnectionErrorText
	{
		public const string VersionMismatch = "Your game version doesn't match the host's. Both players need the latest update.";

		public const string CrewFull = "That crew is full.";

		public const string LobbyGone = "That crew is no longer available. It may have closed or already started.";

		public const string CouldNotReach = "Couldn't reach the host. Check your internet connection and try again.";

		public const string HostLeft = "The host ended the session or the connection to the host was lost.";

		public const string Removed = "You were removed from the crew.";

		public const string SteamUnavailable = "Steam isn't available. Make sure Steam is running and you're signed in.";

		public const string Busy = "Another connection is still in progress. Please wait a moment and try again.";

		public const string SaveSlot = "Select or create a campaign save slot before hosting a crew.";

		public const string FarmRestoreFailed = "The farm could not be restored. Your save has been preserved. Please reload it.";

		public const string Unknown = "Something went wrong while connecting. Please try again.";

		public static string Classify(string raw)
		{
			if (string.IsNullOrWhiteSpace(raw))
			{
				return "Something went wrong while connecting. Please try again.";
			}
			string text = raw.Trim();
			if (string.Equals(text, FarmRestoreFailed, StringComparison.Ordinal))
			{
				return FarmRestoreFailed;
			}
			if (Has(text, "save slot"))
			{
				return "Select or create a campaign save slot before hosting a crew.";
			}
			if (Has(text, "version") || Has(text, "update the game") || Has(text, "incompatible") || Has(text, "different steam build") || Has(text, "update it in steam"))
			{
				return "Your game version doesn't match the host's. Both players need the latest update.";
			}
			if (HasWord(text, "full") || Has(text, "enterresponsefull") || Has(text, "player limit") || Has(text, "capacity") || Has(text, "no free slot"))
			{
				return "That crew is full.";
			}
			if (Has(text, "kick") || Has(text, "removed") || Has(text, "banned"))
			{
				return "You were removed from the crew.";
			}
			if (Has(text, "already in progress") || Has(text, "before starting another") || Has(text, "before creating") || Has(text, "current network operation") || Has(text, "could not leave the current") || Has(text, "ratelimit"))
			{
				return "Another connection is still in progress. Please wait a moment and try again.";
			}
			if (Has(text, "steam") && (Has(text, "initialization failed") || Has(text, "not running") || Has(text, "offline") || Has(text, "not configured") || Has(text, "not compiled") || Has(text, "app id") || Has(text, "rights") || Has(text, "not available") || Has(text, "not initialized") || Has(text, "noconnection")))
			{
				return "Steam isn't available. Make sure Steam is running and you're signed in.";
			}
			if (Has(text, "does not exist") || Has(text, "doesn't exist") || Has(text, "no longer") || Has(text, "not found") || Has(text, "enter response") || Has(text, "enterresponse") || Has(text, "lobby closed") || Has(text, "limited user") || Has(text, "already started") || Has(text, "refresh the list"))
			{
				return "That crew is no longer available. It may have closed or already started.";
			}
			if (Has(text, "timed out") || Has(text, "timeout") || Has(text, "maxconnectionattempts") || Has(text, "maximum connection attempts") || Has(text, "failed to connect") || Has(text, "could not connect") || Has(text, "unreachable") || Has(text, "no route") || Has(text, "i/o error") || Has(text, "download") || Has(text, "could not be reached") || Has(text, "networking client") || Has(text, "stalled") || (Has(text, "join failed") && Has(text, "could not maintain")))
			{
				return "Couldn't reach the host. Check your internet connection and try again.";
			}
			if (Has(text, "disconnect") || Has(text, "host left") || Has(text, "host loss") || Has(text, "closed by") || Has(text, "transport stopped") || Has(text, "transportshutdown") || Has(text, "problemdetectedlocally") || Has(text, "connection lost") || Has(text, "remote") || Has(text, "could not maintain"))
			{
				return "The host ended the session or the connection to the host was lost.";
			}
			return "Something went wrong while connecting. Please try again.";
		}

		public static string Friendly(string raw)
		{
			return GameLocalization.Text(Classify(raw));
		}

		private static bool Has(string text, string fragment)
		{
			return text.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0;
		}

		private static bool HasWord(string text, string word)
		{
			for (int num = text.IndexOf(word, StringComparison.OrdinalIgnoreCase); num >= 0; num = text.IndexOf(word, num + 1, StringComparison.OrdinalIgnoreCase))
			{
				int num2 = num + word.Length;
				if ((num == 0 || !char.IsLetter(text[num - 1])) && (num2 >= text.Length || !char.IsLetter(text[num2])))
				{
					return true;
				}
			}
			return false;
		}
	}
}
