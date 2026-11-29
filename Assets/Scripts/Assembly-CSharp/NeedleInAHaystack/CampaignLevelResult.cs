using System;

namespace NeedleInAHaystack
{
	public readonly struct CampaignLevelResult
	{
		public int LevelIndex { get; }

		public string LevelId { get; }

		public double CompletionSeconds { get; }

		public double PreviousBestSeconds { get; }

		public double BestCompletionSeconds { get; }

		public int CompletionCount { get; }

		public bool FirstCompletion { get; }

		public bool NewBest { get; }

		public bool UnlockedNextLevel { get; }

		public int HighestUnlockedLevelIndex { get; }

		public int PreservedPropValue { get; }

		public int MaximumPropValue { get; }

		public CampaignLevelResult(int levelIndex, string levelId, double completionSeconds, double previousBestSeconds, double bestCompletionSeconds, int completionCount, bool firstCompletion, bool newBest, bool unlockedNextLevel, int highestUnlockedLevelIndex, int preservedPropValue = 0, int maximumPropValue = 0)
		{
			LevelIndex = levelIndex;
			LevelId = levelId;
			CompletionSeconds = completionSeconds;
			PreviousBestSeconds = previousBestSeconds;
			BestCompletionSeconds = bestCompletionSeconds;
			CompletionCount = completionCount;
			FirstCompletion = firstCompletion;
			NewBest = newBest;
			UnlockedNextLevel = unlockedNextLevel;
			HighestUnlockedLevelIndex = highestUnlockedLevelIndex;
			MaximumPropValue = Math.Max(0, maximumPropValue);
			PreservedPropValue = Math.Clamp(preservedPropValue, 0, MaximumPropValue);
		}
	}
}
