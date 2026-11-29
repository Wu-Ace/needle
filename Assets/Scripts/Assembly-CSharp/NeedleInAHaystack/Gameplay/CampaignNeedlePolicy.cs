using System;
using System.Collections.Generic;

namespace NeedleInAHaystack.Gameplay
{
	public static class CampaignNeedlePolicy
	{
		private static readonly HashSet<byte> NoPileTypes = new HashSet<byte>();

		private static readonly int[] NoDeposits = Array.Empty<int>();

		public const int MaximumExtraNeedles = 5;

		public static int TotalNeedles(int seed)
		{
			return 1;
		}

		public static int ExtraNeedles(int seed)
		{
			return Math.Max(0, TotalNeedles(seed) - 1);
		}

		public static int TotalNeedles(int seed, bool kinds)
		{
			if (!kinds)
			{
				return TotalNeedles(seed);
			}
			return NeedleCollectionPolicy.CountForCampaignPile(seed);
		}

		public static int ExtraNeedles(int seed, bool kinds)
		{
			return Math.Max(0, TotalNeedles(seed, kinds) - 1);
		}

		public static byte KindFor(int seed, int logical)
		{
			return NeedleCollectionPolicy.RollType(seed * 31 + logical, 0, NoDeposits, NoPileTypes, 47);
		}

		public static byte RarityFor(int seed, int logical)
		{
			return NeedleCollectionPolicy.RollRarity(seed, logical);
		}

		public static bool CanHoldExtras(bool freePlay, bool bonusLevel, bool competitive, int threshold, int primary, int total, bool primaryInPile, bool searching)
		{
			return (!freePlay && !bonusLevel && !competitive && threshold > 0 && primary >= 0 && primary < total) & primaryInPile & searching;
		}

		public static int PrimaryAfterLeavingPile(int primary, int leaving, bool leavingIsExtra, bool canTransfer)
		{
			if (!((leaving >= 0 && leaving != primary) & leavingIsExtra & canTransfer))
			{
				return primary;
			}
			return leaving;
		}

		public static List<int> ChooseExtras(int total, int cells, int primary, int seed, int count, Func<int, int> remaining, Func<int, int> cutoff, Func<int, bool> available, IEnumerable<int> existing = null)
		{
			List<int> list = new List<int>();
			if (total <= 0 || cells <= 0 || count <= 0 || remaining == null || cutoff == null || available == null)
			{
				return list;
			}
			HashSet<int> taken = new HashSet<int> { primary };
			if (existing != null)
			{
				taken.UnionWith(existing);
			}
			int num = 0;
			while (list.Count < count)
			{
				int num2 = HaystackDirector.ChooseSoldNeedleLocation(total, cells, -1, Mix(seed, num), remaining, cutoff, (int id) => !taken.Contains(id) && available(id));
				if (num2 < 0 || !taken.Add(num2))
				{
					break;
				}
				list.Add(num2);
				num++;
			}
			return list;
		}

		public static List<int> SanitizeRestored(IEnumerable<int> saved, int total, int primary, Func<int, bool> usable, int limit = 5)
		{
			List<int> list = new List<int>();
			if (saved == null || primary < 0 || total <= 0)
			{
				return list;
			}
			HashSet<int> hashSet = new HashSet<int>();
			foreach (int item in saved)
			{
				if (list.Count >= limit)
				{
					break;
				}
				if (item >= 0 && item < total && item != primary && hashSet.Add(item) && (usable == null || usable(item)))
				{
					list.Add(item);
				}
			}
			return list;
		}

		private static int Mix(int seed, int attempt)
		{
			int num = (seed * -1640531527) ^ ((attempt + 1) * -2048144789) ^ 0x3C6EF372;
			uint num2 = ((uint)num ^ ((uint)num >> 16)) * 2146121005;
			return (int)(num2 ^ (num2 >> 15));
		}
	}
}
