using System;

namespace NeedleInAHaystack
{
	public interface IPlatformLobby
	{
		bool IsAvailable { get; }

		bool HasLobby { get; }

		ulong LobbyId { get; }

		int MemberCount { get; }

		string StatusMessage { get; }

		event Action Changed;

		bool CreateForCurrentSession();

		bool JoinLobby(ulong lobbyId);

		bool ShowInviteOverlay();

		bool InviteUser(ulong platformUserId);

		void LeaveLobby();
	}
}
