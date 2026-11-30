using System;
using System.Threading.Tasks;

namespace NeedleInAHaystack
{
	public interface IRelaySession
	{
		bool HasSession { get; }

		bool IsHost { get; }

		string SessionCode { get; }

		int PlayerCount { get; }

		int MaxPlayers { get; }

		event Action Changed;

		Task HostAsync(int maxPlayers, string sessionName);

		Task JoinByCodeAsync(string sessionCode);

		Task LeaveAsync();
	}
}
