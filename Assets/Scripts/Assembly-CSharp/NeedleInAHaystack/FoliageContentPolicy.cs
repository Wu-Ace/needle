using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class FoliageContentPolicy
	{
		public static bool IsDisallowed(GameObject prefab)
		{
			if (prefab != null)
			{
				return prefab.name.StartsWith("Lupin", StringComparison.OrdinalIgnoreCase);
			}
			return false;
		}
	}
}
