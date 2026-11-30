using System.Globalization;
using Unity.Netcode;

namespace NeedleInAHaystack.Gameplay
{
	public static class NeedlePlayerIdentity
	{
		public static string Resolve(NetworkManager manager, ulong clientId)
		{
			if (manager != null && manager.TryGetComponent<GameNetworkSession>(out var component) && component.TryGetPlatformUserId(clientId, out var platformUserId, includeDisconnected: true) && platformUserId != 0L)
			{
				return "steam:" + platformUserId.ToString(CultureInfo.InvariantCulture);
			}
			if (manager != null && clientId == 0L)
			{
				return "host";
			}
			return "client:" + clientId.ToString(CultureInfo.InvariantCulture);
		}
	}
}
