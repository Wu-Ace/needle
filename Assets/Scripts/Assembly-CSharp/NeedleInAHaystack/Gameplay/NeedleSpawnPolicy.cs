using System;
using System.IO;

namespace NeedleInAHaystack.Gameplay
{
	public static class NeedleSpawnPolicy
	{
		public const int CurrentRemovedPermille = 800;

		public const int FirstCampaignRemovedPermille = 500;

		public const int LegacyMinimumRemovedPermille = 800;

		public const int LegacyMaximumRemovedPermille = 900;

		public const int MediumRemovedPermille = 700;

		public const int LargeRemovedPermille = 600;

		public const int MassiveRemovedPermille = 500;

		public const int KindsRemovedPermille = 500;

		public const int SmallPileRemovedPermille = 900;

		public const int MediumPileRemovedPermille = 850;

		public const int LargePileRemovedPermille = 800;

		public const int MassivePileRemovedPermille = 700;

		public const int SurfaceBuriedNeedleRemovedPermille = 990;

		internal static bool DelayNewCampaign(bool freePlay, bool creatorHasCompletedCampaign)
		{
			return !freePlay;
		}

		public static int RollThreshold(int seed, int haystackSize)
		{
			int num = NeedleHaystackPlayerScale.NormalizeSelectableSize(NeedleHaystackPlayerScale.Normalize(haystackSize));
			if (num > 1)
			{
				if (num <= 4)
				{
					if (num == 2)
					{
						return 850;
					}
					return 800;
				}
				return 700;
			}
			return 900;
		}

		public static bool IsSupportedThreshold(int threshold)
		{
			if (threshold != 800 && threshold != 500 && threshold != 700 && threshold != 600)
			{
				if (threshold >= 800)
				{
					return threshold <= 900;
				}
				return false;
			}
			return true;
		}

		public static int FindUnownedFallback(int total, int seed, Func<int, bool> reserved)
		{
			if (total <= 0)
			{
				return -1;
			}
			int num = new Random(seed).Next(total);
			for (int i = 0; i < total; i++)
			{
				int num2 = (int)(((long)num + (long)i) % total);
				if (!reserved(num2))
				{
					return num2;
				}
			}
			return -1;
		}

		public static bool HasReachedThreshold(int total, long remaining, int threshold)
		{
			if (total > 0 && IsSupportedThreshold(threshold))
			{
				return (total - Math.Clamp(remaining, 0L, total)) * 1000 >= (long)total * (long)threshold;
			}
			return false;
		}

		public static bool ShouldSurfaceBuriedNeedle(int total, long remaining)
		{
			if (total > 0)
			{
				return (total - Math.Clamp(remaining, 0L, total)) * 1000 >= (long)total * 990L;
			}
			return false;
		}

		public static bool IsPending(NeedleRunSaveData run)
		{
			if (run != null && !run.freePlay && IsSupportedThreshold(run.needleSpawnAtRemovedPermille) && run.needleLogicalIndex == -1)
			{
				return run.needleCell == -1;
			}
			return false;
		}

		public static void Validate(NeedleRunSaveData run)
		{
			int needleSpawnAtRemovedPermille = run.needleSpawnAtRemovedPermille;
			if (needleSpawnAtRemovedPermille != 0 && !IsSupportedThreshold(needleSpawnAtRemovedPermille))
			{
				throw new InvalidDataException("Unsupported needle spawn threshold; preserve the original save.");
			}
			if (NeedsRepair(run))
			{
				throw new InvalidDataException("Invalid pending needle checkpoint; preserve the original save.");
			}
		}

		public static bool NeedsRepair(NeedleRunSaveData run)
		{
			if (CanRecoverNeedleCell(run))
				return true;
			if (run == null || run.needleSpawnAtRemovedPermille <= 0 || !IsSupportedThreshold(run.needleSpawnAtRemovedPermille) || !run.initialized || run.freePlay)
			{
				return false;
			}
			if (run.needleLogicalIndex >= 0 && run.needleCell >= 0)
			{
				return false;
			}
			if (IsPending(run))
			{
				if (run.phase != 1)
				{
					return run.phase != 3;
				}
				return false;
			}
			return true;
		}

		public static bool Repair(NeedleRunSaveData run)
		{
			if (!NeedsRepair(run))
			{
				return false;
			}
			int num = (int)Math.Clamp((long)Math.Max(0, run.angularCells) * Math.Max(0, run.elevationCells), 0L, int.MaxValue);
			if (run.needleLogicalIndex >= 0 && run.needleLogicalIndex < Math.Max(0, run.totalHayPieces) && num > 0)
			{
				run.needleCell = run.needleLogicalIndex % num;
			}
			else
			{
				run.needleLogicalIndex = -1;
				run.needleCell = -1;
				run.needleExposeAtRemaining = 0;
				if (run.phase != 3)
				{
					run.phase = 1;
				}
			}
			return true;
		}

		private static bool CanRecoverNeedleCell(NeedleRunSaveData run)
		{
			if (run == null || !run.initialized || run.schemaVersion != 10 ||
			    run.needleLogicalIndex < 0 || run.needleLogicalIndex >= run.totalHayPieces)
				return false;
			long cells = (long)run.angularCells * run.elevationCells;
			return run.angularCells > 0 && run.elevationCells > 0 && cells <= 16384 &&
			       (run.needleCell < 0 || run.needleCell >= cells);
		}
	}
}
