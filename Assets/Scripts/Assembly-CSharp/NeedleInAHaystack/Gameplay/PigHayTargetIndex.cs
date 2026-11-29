using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class PigHayTargetIndex
	{
		private static readonly List<HayPiecePickup> Cached = new List<HayPiecePickup>(128);

		private static float nextRefreshAt;

		internal static IReadOnlyList<HayPiecePickup> GetSnapshot()
		{
			if (Time.unscaledTime < nextRefreshAt)
			{
				return Cached;
			}
			nextRefreshAt = Time.unscaledTime + 0.12f;
			HayPiecePickup.CopySpawnedPickups(Cached);
			return Cached;
		}
	}
}
