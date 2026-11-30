using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class HayRarityResolver
	{
		public const int RollResolution = 1000000;

		public const float GoldMaximumNormalizedHeight = 0.82f;

		public const float LapisMaximumNormalizedHeight = 0.6f;

		public const float DiamondMaximumNormalizedHeight = 0.38f;

		public static HayRarity Resolve(int layoutSeed, int logicalStrandIndex, HayRarityTuning tuning = default(HayRarityTuning))
		{
			if (logicalStrandIndex < 0)
			{
				return HayRarity.Common;
			}
			ResolveCumulativeSlotThresholds(tuning, out var diamondEnd, out var lapisEnd, out var goldEnd);
			return ResolveWithThresholds(layoutSeed, logicalStrandIndex, diamondEnd, lapisEnd, goldEnd);
		}

		public static HayRarity ResolveWithThresholds(int layoutSeed, int logicalStrandIndex, int diamondEnd, int lapisEnd, int goldEnd)
		{
			if (logicalStrandIndex < 0)
			{
				return HayRarity.Common;
			}
			int num = (int)(Mix(layoutSeed, logicalStrandIndex) % 1000000);
			if (num < diamondEnd)
			{
				return HayRarity.Diamond;
			}
			if (num < lapisEnd)
			{
				return HayRarity.Lapis;
			}
			if (num < goldEnd)
			{
				return HayRarity.Gold;
			}
			return HayRarity.Common;
		}

		public static HayRarity ResolveAtNormalizedDepth(int layoutSeed, int logicalStrandIndex, float normalizedHeight, HayRarityTuning tuning = default(HayRarityTuning))
		{
			HayRarity hayRarity = Resolve(layoutSeed, logicalStrandIndex, tuning);
			if (!IsEligibleAtNormalizedDepth(hayRarity, normalizedHeight))
			{
				return HayRarity.Common;
			}
			return hayRarity;
		}

		public static bool IsEligibleAtNormalizedDepth(HayRarity rarity, float normalizedHeight)
		{
			if (float.IsNaN(normalizedHeight) || float.IsInfinity(normalizedHeight))
			{
				return rarity == HayRarity.Common;
			}
			float num = Mathf.Clamp01(normalizedHeight);
			return rarity switch
			{
				HayRarity.Gold => num <= 0.82f, 
				HayRarity.Lapis => num <= 0.6f, 
				HayRarity.Diamond => num <= 0.38f, 
				_ => true, 
			};
		}

		public static void ResolveCumulativeSlotThresholds(HayRarityTuning tuning, out int diamondEnd, out int lapisEnd, out int goldEnd)
		{
			HayRarityTuning hayRarityTuning = tuning.Validated();
			int num = Math.Max(1, 1000000 / hayRarityTuning.diamondOneIn);
			int num2 = Math.Max(1, 1000000 / hayRarityTuning.lapisOneIn);
			int num3 = Math.Max(1, 1000000 / hayRarityTuning.goldOneIn);
			int num4 = num + num2 + num3;
			if (num4 > 1000000)
			{
				double num5 = 999999.0 / (double)num4;
				num = Math.Max(1, (int)Math.Floor((double)num * num5));
				num2 = Math.Max(1, (int)Math.Floor((double)num2 * num5));
				num3 = Math.Max(1, (int)Math.Floor((double)num3 * num5));
			}
			diamondEnd = num;
			lapisEnd = num + num2;
			goldEnd = lapisEnd + num3;
		}

		public static bool IsRare(int layoutSeed, int logicalStrandIndex, HayRarityTuning tuning = default(HayRarityTuning))
		{
			return Resolve(layoutSeed, logicalStrandIndex, tuning) != HayRarity.Common;
		}

		public static int GetSaleValue(HayRarity rarity, HayRarityTuning tuning = default(HayRarityTuning))
		{
			HayRarityTuning hayRarityTuning = tuning.Validated();
			return rarity switch
			{
				HayRarity.Gold => hayRarityTuning.goldSaleValue, 
				HayRarity.Lapis => hayRarityTuning.lapisSaleValue, 
				HayRarity.Diamond => hayRarityTuning.diamondSaleValue, 
				_ => 1, 
			};
		}

		public static Color GetColor(HayRarity rarity)
		{
			return rarity switch
			{
				HayRarity.Gold => new Color(1f, 0.69f, 0.08f, 1f), 
				HayRarity.Lapis => new Color(0.08f, 0.3f, 0.88f, 1f), 
				HayRarity.Diamond => new Color(0.36f, 0.95f, 1f, 1f), 
				_ => new Color(0.97f, 0.59f, 0.09f, 1f), 
			};
		}

		private static uint Mix(int layoutSeed, int logicalStrandIndex)
		{
			uint num = (uint)logicalStrandIndex;
			num ^= (uint)(layoutSeed + -1640531527 + (int)(num << 6) + (int)(num >> 2));
			num ^= num >> 16;
			num *= 2146121005;
			num ^= num >> 15;
			num *= 2221713035u;
			return num ^ (num >> 16);
		}
	}
}
