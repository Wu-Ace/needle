using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class NeedleRunDifficultyCatalog
	{
		public const NeedleRunDifficulty Default = NeedleRunDifficulty.Easy;

		public const bool EasyOnlyPlaytest = true;

		public static NeedleRunDifficulty Normalize(int value)
		{
			return (NeedleRunDifficulty)Mathf.Clamp(value, 0, 3);
		}

		public static NeedleRunDifficulty NormalizeAvailable(NeedleRunDifficulty requested)
		{
			Normalize((int)requested);
			return NeedleRunDifficulty.Easy;
		}

		public static bool IsSelectable(NeedleRunDifficulty difficulty)
		{
			return Normalize((int)difficulty) == NeedleRunDifficulty.Easy;
		}

		public static NeedleDifficultyProfile Get(NeedleRunDifficulty difficulty)
		{
			return Normalize((int)difficulty) switch
			{
				NeedleRunDifficulty.Medium => new NeedleDifficultyProfile(NeedleRunDifficulty.Medium, 20f, 15f, 4000000, 1.05f), 
				NeedleRunDifficulty.Hard => new NeedleDifficultyProfile(NeedleRunDifficulty.Hard, 28f, 21f, 5000000, 1.1f), 
				NeedleRunDifficulty.Impossible => new NeedleDifficultyProfile(NeedleRunDifficulty.Impossible, 40f, 30f, 6000000, 1.18f), 
				_ => new NeedleDifficultyProfile(NeedleRunDifficulty.Easy, 15f, 11.5f, 3000000, 1f), 
			};
		}

		public static string DisplayName(int difficulty)
		{
			return Get(Normalize(difficulty)).DisplayName;
		}
	}
}
