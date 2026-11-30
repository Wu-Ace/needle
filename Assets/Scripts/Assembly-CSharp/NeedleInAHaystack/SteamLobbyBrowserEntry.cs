namespace NeedleInAHaystack
{
	public sealed class SteamLobbyBrowserEntry
	{
		public ulong LobbyId { get; }

		public string LobbyName { get; }

		public string OwnerName { get; }

		public int MemberCount { get; }

		public int MemberLimit { get; }

		public string Build { get; }

		public bool IsCompatible { get; internal set; } = true;

		public string HaystackSize { get; }

		public string MapName => HaystackSize;

		public int Checkpoint { get; }

		public long SessionStartedAtUnix { get; }

		public int EstimatedPingMs { get; }

		public int Visibility { get; internal set; } = -1;

		public string GameMode { get; internal set; } = string.Empty;

		public bool InteractiveStreamer { get; internal set; }

		public SteamLobbyBrowserEntry(ulong lobbyId, string lobbyName, string ownerName, int memberCount, int memberLimit, string build, string mapName = "", int checkpoint = -1, long sessionStartedAtUnix = 0L, int estimatedPingMs = -1)
		{
			LobbyId = lobbyId;
			LobbyName = lobbyName ?? string.Empty;
			OwnerName = ownerName ?? string.Empty;
			MemberCount = memberCount;
			MemberLimit = memberLimit;
			Build = build ?? string.Empty;
			HaystackSize = mapName ?? string.Empty;
			Checkpoint = checkpoint;
			SessionStartedAtUnix = sessionStartedAtUnix;
			EstimatedPingMs = estimatedPingMs;
		}
	}
}
