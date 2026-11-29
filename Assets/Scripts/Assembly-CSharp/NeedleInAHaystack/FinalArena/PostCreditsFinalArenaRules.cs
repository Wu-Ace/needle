using NeedleInAHaystack.Gameplay;

namespace NeedleInAHaystack.FinalArena
{
	public static class PostCreditsFinalArenaRules
	{
		public const ulong NoClient = ulong.MaxValue;

		public static bool TryResolveWinner(ulong needleHolderClientId, ulong[] standingClientIds, out ulong winnerClientId)
		{
			winnerClientId = ulong.MaxValue;
			if (needleHolderClientId == ulong.MaxValue || standingClientIds == null || standingClientIds.Length != 1 || standingClientIds[0] != needleHolderClientId)
			{
				return false;
			}
			winnerClientId = needleHolderClientId;
			return true;
		}

		public static bool ShouldConcludeWithoutWinner(int competitorCount, int standingCount)
		{
			if (competitorCount > 0)
			{
				return standingCount == 0;
			}
			return false;
		}

		public static bool IsFindStockReusable(BuriedFindType itemType, bool inventoryStowed, int variantStage)
		{
			if (!inventoryStowed)
			{
				if (itemType == BuriedFindType.BeeNest)
				{
					return variantStage == 0;
				}
				return true;
			}
			return false;
		}
	}
}
