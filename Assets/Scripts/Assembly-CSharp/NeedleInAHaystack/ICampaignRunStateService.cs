using System;
using System.Collections.Generic;

namespace NeedleInAHaystack
{
	public interface ICampaignRunStateService
	{
		bool HasSelectedSlot { get; }

		int Money { get; }

		int CurrentLevelIndex { get; }

		int ResumeLevelIndex { get; }

		int ActiveGenerationVersion { get; }

		double SelectedRunClockSeconds { get; }

		bool IsDeveloperPreviewActive { get; }

		event Action ProgressChanged;

		bool TryCreditMoney(int amount);

		bool TrySpendMoney(int amount);

		bool TryAwardMoneyOnce(string rewardKey, int amount);

		bool TryAwardCompletionMoney(string rewardKey, int amount);

		bool HasAppliedReward(string rewardKey);

		bool TryPurchasePersistentStock(string stockId, int count, int totalCost);

		bool TryPurchasePersistentStockBatch(IReadOnlyList<CampaignStockPurchase> purchases);

		int GetPersistentStockCount(string stockId);

		bool TryBeginDeveloperLevelTransition(int destinationLevelIndex);

		void ClearDeveloperPreview();

		bool IsLevelCompleted(int levelIndex);

		bool TryGetRecordedCompletionSeconds(int levelIndex, out double seconds);

		bool TryGetRecordedCompletionValue(int levelIndex, out int preservedPropValue, out int maximumPropValue);

		bool TryMarkActiveSaveCompleted();

		bool TryCommitLevelTransition(int loadedLevelIndex);

		bool TryRerollRunSeedAfterWipe(int newRunSeed, double sessionElapsedSeconds);

		bool TryHardResetRunAfterCrewWipe(int newRunSeed, double sessionElapsedSeconds);

		bool TryRecoverRunAfterCrewWipe(int newRunSeed, double sessionElapsedSeconds);
	}
}
