namespace NeedleInAHaystack.Gameplay
{
	public readonly struct NeedleDifficultyProfile
	{
		public NeedleRunDifficulty Difficulty { get; }

		public float Radius { get; }

		public float Height { get; }

		public int HayPieces { get; }

		public float StrandScale { get; }

		public string DisplayName
		{
			get
			{
				if (Difficulty != NeedleRunDifficulty.Easy)
				{
					return Difficulty.ToString().ToUpperInvariant();
				}
				return "NORMAL";
			}
		}

		public NeedleDifficultyProfile(NeedleRunDifficulty difficulty, float radius, float height, int hayPieces, float strandScale)
		{
			Difficulty = difficulty;
			Radius = radius;
			Height = height;
			HayPieces = hayPieces;
			StrandScale = strandScale;
		}
	}
}
