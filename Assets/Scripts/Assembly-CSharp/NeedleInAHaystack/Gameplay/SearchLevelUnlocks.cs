using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class SearchLevelUnlocks
	{
		private const string DuckKey = "Needle.Levels.GooseInDucks.Unlocked";

		public static bool DuckUnlocked => global::RecoveryPrefs.GetInt("Needle.Levels.GooseInDucks.Unlocked", 0) == 1;

		public static void UnlockDucks()
		{
			if (!DuckUnlocked)
			{
				global::RecoveryPrefs.SetInt("Needle.Levels.GooseInDucks.Unlocked", 1);
				global::RecoveryPrefs.Save();
			}
		}
	}
}
