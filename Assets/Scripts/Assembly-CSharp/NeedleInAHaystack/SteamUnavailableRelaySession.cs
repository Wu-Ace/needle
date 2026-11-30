using System;
using System.Threading.Tasks;

namespace NeedleInAHaystack
{
	internal sealed class SteamUnavailableRelaySession : IRelaySession
	{
		public bool HasSession => false;

		public bool IsHost => false;

		public string SessionCode => string.Empty;

		public int PlayerCount => 0;

		public int MaxPlayers => 0;

		public event Action Changed
		{
			add
			{
			}
			remove
			{
			}
		}

		public Task HostAsync(int maxPlayers, string sessionName)
		{
			return Task.FromException(NotCompiled());
		}

		public Task JoinByCodeAsync(string sessionCode)
		{
			return Task.FromException(NotCompiled());
		}

		public Task LeaveAsync()
		{
			return Task.CompletedTask;
		}

		private static Exception NotCompiled()
		{
			return new InvalidOperationException("Steam networking is not compiled. Install Steamworks.NET and define NEEDLE_STEAMWORKS before building Needle in a Haystack.");
		}
	}
}
