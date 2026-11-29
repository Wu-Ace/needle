using System;
using System.Collections.Generic;

namespace NeedleInAHaystack.Gameplay
{
	public static class RarePileLayout
	{
		public const int DiamondCount = 10;

		public const int MinimumGold = 20;

		public const int MaximumGold = 50;

		public static int GoldCount(int seed)
		{
			return (int)(20 + Mix((uint)seed) % 31);
		}

		public static bool IsValid(IReadOnlyList<int> ids, int total, int goal, ISet<int> excluded)
		{
			if (ids == null || ids.Count < 30 || ids.Count > 60)
			{
				return false;
			}
			HashSet<int> hashSet = new HashSet<int>();
			foreach (int id in ids)
			{
				if (id < 0 || id >= total || id == goal || (excluded != null && excluded.Contains(id)) || !hashSet.Add(id))
				{
					return false;
				}
			}
			return true;
		}

		public static int[] Generate(HayDomeRenderer dome, int goal, ISet<int> excluded)
		{
			if (dome == null)
			{
				throw new ArgumentNullException("dome");
			}
			List<int> list = new List<int>(10 + GoldCount(dome.Layout.seed));
			HashSet<int> hashSet = ((excluded != null) ? new HashSet<int>(excluded) : new HashSet<int>());
			hashSet.Add(goal);
			uint num = Mix((uint)(dome.Layout.seed ^ 0x52415245));
			int num2 = 10 + GoldCount(dome.Layout.seed);
			int num3 = 0;
			while (list.Count < num2 && num3 < 65536)
			{
				num = Mix(num + 2654435769u);
				int cellIndex = (int)(num % (uint)dome.CellCount);
				int renderedCellStrandCapacity = dome.GetRenderedCellStrandCapacity(cellIndex);
				if (renderedCellStrandCapacity > 0)
				{
					num = Mix(num + 2654435769u);
					int cellStrandCapacity = HayDomeRenderer.GetCellStrandCapacity(cellIndex, dome.CellCount, dome.Layout.strandCount);
					int ordinalWithinCell = HayDomeRenderer.ResolveStableSampledOrdinal((int)(num % (uint)renderedCellStrandCapacity), renderedCellStrandCapacity, cellStrandCapacity);
					int num4 = HayDomeRenderer.ResolveLogicalStrandIndex(cellIndex, ordinalWithinCell, dome.CellCount, dome.Layout.strandCount);
					HayRarity hayRarity = ((list.Count >= 10) ? HayRarity.Gold : HayRarity.Diamond);
					if (num4 >= 0 && !hashSet.Contains(num4) && dome.TryGetNormalizedDepthHeight(num4, out var normalizedHeight) && HayRarityResolver.IsEligibleAtNormalizedDepth(hayRarity, normalizedHeight) && (hayRarity != HayRarity.Gold || !(normalizedHeight < 0.62f)))
					{
						hashSet.Add(num4);
						list.Add(num4);
					}
				}
				num3++;
			}
			if (list.Count != num2)
			{
				throw new InvalidOperationException("The pile has too few eligible pieces for its rare-piece budget.");
			}
			return list.ToArray();
		}

		private static uint Mix(uint value)
		{
			value ^= value >> 16;
			value *= 2146121005;
			value ^= value >> 15;
			value *= 2221713035u;
			return value ^ (value >> 16);
		}
	}
}
