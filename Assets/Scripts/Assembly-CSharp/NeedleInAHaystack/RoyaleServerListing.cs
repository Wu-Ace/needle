using UnityEngine;

namespace NeedleInAHaystack
{
	internal sealed class RoyaleServerListing
	{
		internal ulong SteamId { get; }

		internal string Name { get; }

		internal int Ping { get; }

		internal int Players { get; }

		internal int MaxPlayers { get; }

		internal uint Address { get; }

		internal ushort GamePort { get; }

		internal ushort QueryPort { get; }

		internal bool IsOfficial { get; }

		internal bool IsFull
		{
			get
			{
				if (MaxPlayers > 0)
				{
					return Players >= MaxPlayers;
				}
				return false;
			}
		}

		internal DedicatedServerMode Mode { get; }

		internal RoyaleMatchmaking.Candidate Candidate => new RoyaleMatchmaking.Candidate(SteamId, Name, Ping, Players, MaxPlayers, Mode);

		internal RoyaleServerListing(ulong steamId, string name, int ping, int players, int maxPlayers, uint address, ushort gamePort)
			: this(steamId, name, ping, players, maxPlayers, address, gamePort, 0)
		{
		}

		internal RoyaleServerListing(ulong steamId, string name, int ping, int players, int maxPlayers, uint address, ushort gamePort, ushort queryPort)
			: this(steamId, name, ping, players, maxPlayers, address, gamePort, queryPort, DedicatedServerMode.Royale)
		{
		}

		internal RoyaleServerListing(ulong steamId, string name, int ping, int players, int maxPlayers, uint address, ushort gamePort, ushort queryPort, DedicatedServerMode mode)
		{
			Mode = mode;
			SteamId = steamId;
			Name = RoyaleServerSteam.CleanServerName(name);
			Ping = ping;
			Players = Mathf.Max(0, players);
			MaxPlayers = Mathf.Max(0, maxPlayers);
			Address = address;
			GamePort = gamePort;
			QueryPort = queryPort;
			IsOfficial = RoyaleOfficialServers.IsOfficial(address, gamePort);
		}

		internal bool SameAs(RoyaleServerListing other)
		{
			if (other != null && other.SteamId == SteamId && other.Name == Name && other.Ping == Ping && other.Players == Players && other.MaxPlayers == MaxPlayers && other.Address == Address && other.GamePort == GamePort && other.QueryPort == QueryPort)
			{
				return other.Mode == Mode;
			}
			return false;
		}
	}
}
