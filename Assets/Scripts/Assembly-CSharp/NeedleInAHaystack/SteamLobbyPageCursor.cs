using System.Collections.Generic;

namespace NeedleInAHaystack
{
	internal sealed class SteamLobbyPageCursor
	{
		private readonly HashSet<ulong> seen = new HashSet<ulong>();

		internal readonly HashSet<ulong> Boundary = new HashSet<ulong>();

		internal IEnumerable<ulong> Seen => seen;

		internal int Order { get; private set; }

		internal static int Key(ulong id)
		{
			return (int)(id & 0x7FFFFFFF);
		}

		internal void Reset()
		{
			seen.Clear();
			Boundary.Clear();
			Order = 0;
		}

		internal bool Observe(ulong id)
		{
			if (id == 0L || !seen.Add(id))
			{
				return false;
			}
			int num = Key(id);
			if (num > Order)
			{
				Order = num;
				Boundary.Clear();
			}
			if (num == Order)
			{
				Boundary.Add(id);
			}
			return true;
		}
	}
}
