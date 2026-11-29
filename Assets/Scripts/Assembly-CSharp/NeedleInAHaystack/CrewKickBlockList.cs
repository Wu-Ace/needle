using System;
using System.Collections.Generic;

namespace NeedleInAHaystack
{
	public sealed class CrewKickBlockList
	{
		private readonly HashSet<string> blocked = new HashSet<string>(StringComparer.Ordinal);

		public int Count => blocked.Count;

		public bool Block(string identityKey)
		{
			if (!string.IsNullOrWhiteSpace(identityKey))
			{
				return blocked.Add(identityKey);
			}
			return false;
		}

		public bool IsBlocked(string identityKey)
		{
			if (!string.IsNullOrWhiteSpace(identityKey))
			{
				return blocked.Contains(identityKey);
			}
			return false;
		}

		public void Clear()
		{
			blocked.Clear();
		}
	}
}
