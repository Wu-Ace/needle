using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class BuriedFindLayout
	{
		public const float MaximumHiddenNormalizedHeight = 0.92f;

		public const float MaximumHiddenNormalizedRadius = 0.9f;

		public const float GeneratedFindNormalizedHeightInset = 0.08f;

		public const int GuaranteedEarlyFindCount = 1;

		public const float MinimumEarlyFindNormalizedHeight = 0.6f;

		public const float MinimumEarlyFindNormalizedRadius = 0.72f;

		public const float MaximumEarlyFindNormalizedRadius = 0.94f;

		public const int OuterFindsPerPlayer = 2;

		public const int MaximumOuterFinds = 3;

		public const float OuterFindBandWidth = 0.06f;

		public const int GuaranteedNailCount = 2;

		public const int GuaranteedExplosiveCount = 1;

		public const int MinimumFindCount = 9;

		public const int MaximumFindCount = 60;

		private const int MinimumRandomFindCount = 6;

		private const int MaximumRandomFindCount = 7;

		private const int MaximumCandidateAttemptsPerFind = 512;

		private static readonly BuriedFindType[] GuaranteedOrdinaryTypes = new BuriedFindType[6]
		{
			BuriedFindType.BeeNest,
			BuriedFindType.WrappedPackage,
			BuriedFindType.GardenGnome,
			BuriedFindType.BowlingBall,
			BuriedFindType.Plunger,
			BuriedFindType.Carrot
		};

		private const uint BeeNestWeight = 20u;

		private const uint WrappedPackageWeight = 25u;

		private const uint GardenGnomeWeight = 5u;

		private const uint BowlingBallWeight = 25u;

		private const uint PlungerWeight = 25u;

		public const int MaximumTitanFindCount = 80;

		public static int MaximumFindCountFor(int targetPlayers)
		{
			if (targetPlayers < 8)
			{
				return 60;
			}
			return 80;
		}

		public static int ResolveFindCount(int targetPlayers, int totalHayPieces)
		{
			return Mathf.Min(60, ResolveBaseFindCount(targetPlayers, totalHayPieces) + 1);
		}

		private static int ResolveBaseFindCount(int targetPlayers, int totalHayPieces)
		{
			int num = NeedleHaystackPlayerScale.Normalize(targetPlayers);
			int num2 = Mathf.Clamp(Mathf.FloorToInt((float)Mathf.Max(0, totalHayPieces - 15000000) / 8000000f), 0, 1);
			return Mathf.Clamp((GuaranteedOrdinaryTypes.Length + num2 + 2 + 1) * num, 9, 60);
		}

		public static float ResolveMaximumHiddenNormalizedHeight(BuriedFindType type)
		{
			return type switch
			{
				BuriedFindType.WrappedPackage => 0.84f, 
				BuriedFindType.GardenGnome => 0.82f, 
				BuriedFindType.BowlingBall => 0.86f, 
				BuriedFindType.BeeNest => 0.88f, 
				BuriedFindType.Plunger => 0.92f, 
				BuriedFindType.Nail => 0.9f, 
				BuriedFindType.Bomb => 0.84f, 
				BuriedFindType.Dynamite => 0.88f, 
				_ => 0.82f, 
			} - 0.08f;
		}

		public static float ResolveMaximumHiddenNormalizedRadius(BuriedFindType type)
		{
			return type switch
			{
				BuriedFindType.WrappedPackage => 0.8f, 
				BuriedFindType.GardenGnome => 0.82f, 
				BuriedFindType.BowlingBall => 0.84f, 
				BuriedFindType.BeeNest => 0.86f, 
				BuriedFindType.Plunger => 0.9f, 
				BuriedFindType.Nail => 0.88f, 
				BuriedFindType.Bomb => 0.8f, 
				BuriedFindType.Dynamite => 0.85f, 
				_ => 0.8f, 
			};
		}

		public static float ResolveMaximumEarlyHiddenNormalizedRadius(BuriedFindType type)
		{
			return type switch
			{
				BuriedFindType.WrappedPackage => 0.88f, 
				BuriedFindType.BowlingBall => 0.91f, 
				BuriedFindType.BeeNest => 0.92f, 
				BuriedFindType.Plunger => 0.94f, 
				BuriedFindType.Nail => 0.93f, 
				_ => ResolveMaximumHiddenNormalizedRadius(type), 
			};
		}

		public static List<NeedleBuriedFindSaveData> Generate(int layoutSeed, int targetPlayers, int angularCells, int elevationCells, int totalHayPieces, int needleLogicalIndex)
		{
			return GenerateForDistribution(layoutSeed, targetPlayers, angularCells, elevationCells, totalHayPieces, needleLogicalIndex);
		}

		public static List<NeedleBuriedFindSaveData> GenerateForDistribution(int layoutSeed, int targetPlayers, int angularCells, int elevationCells, int totalHayPieces, int needleLogicalIndex, int distributionVersion = 0)
		{
			return GenerateWithCoverage(layoutSeed, targetPlayers, angularCells, elevationCells, totalHayPieces, needleLogicalIndex, distributionVersion, -1);
		}

		public static List<NeedleBuriedFindSaveData> GenerateWithCoverage(int layoutSeed, int targetPlayers, int angularCells, int elevationCells, int totalHayPieces, int needleLogicalIndex, int distributionVersion, int discoveryCoverage)
		{
            return new List<NeedleBuriedFindSaveData>();
        }

		private static BuriedFindType ResolveType(uint state)
		{
			uint num = Mix(state ^ 0x54595045) % 100;
			if (num < 20)
			{
				return BuriedFindType.BeeNest;
			}
			num -= 20;
			if (num < 25)
			{
				return BuriedFindType.WrappedPackage;
			}
			num -= 25;
			if (num < 5)
			{
				return BuriedFindType.GardenGnome;
			}
			num -= 5;
			if (num < 25)
			{
				return BuriedFindType.BowlingBall;
			}
			return BuriedFindType.Plunger;
		}

		private static bool IsEligibleCandidate(int candidate, BuriedFindType type, int layoutSeed, int angularCells, int elevationCells, int totalCells, int totalStrands, bool earlyAccessible, int distributionVersion, bool outerLayer = false)
		{
			float num = HayDomeRenderer.ResolveNormalizedDepthHeightForDistribution(candidate, layoutSeed, totalCells, totalStrands, distributionVersion);
			if (num > ResolveMaximumHiddenNormalizedHeight(type))
			{
				return false;
			}
			if (earlyAccessible && num < 0.6f)
			{
				return false;
			}
			float num2 = HayDomeLayout.RadiusAtRing(((float)(candidate % totalCells / angularCells) + 0.5f) / (float)elevationCells, distributionVersion);
			float num3 = (earlyAccessible ? ResolveMaximumEarlyHiddenNormalizedRadius(type) : ResolveMaximumHiddenNormalizedRadius(type));
			if (num2 > num3)
			{
				return false;
			}
			if (outerLayer)
			{
				return num2 >= Mathf.Max(0.72f, num3 - 0.06f);
			}
			if (earlyAccessible)
			{
				return num2 >= 0.72f;
			}
			if (!(num2 >= 0.7f))
			{
				if (num2 >= 0.12f)
				{
					return (Mix((uint)(candidate ^ layoutSeed ^ 0x494E4E52)) & 3) == 0;
				}
				return false;
			}
			return true;
		}

		private static bool IsSpatiallySeparated(int candidate, HashSet<int> usedLogical, int angularCells, int elevationCells, int totalCells)
		{
			int num = candidate % totalCells;
			int num2 = num % angularCells;
			int num3 = num / angularCells;
			foreach (int item in usedLogical)
			{
				if (item >= 0)
				{
					int num4 = item % totalCells;
					int num5 = Mathf.Abs(num2 - num4 % angularCells);
					num5 = Mathf.Min(num5, angularCells - num5);
					int num6 = Mathf.Abs(num3 - num4 / angularCells);
					if (num5 <= 2 && num6 <= Mathf.Min(1, elevationCells - 1))
					{
						return false;
					}
				}
			}
			return true;
		}

		private static uint Next(uint state)
		{
			return Mix(state + 2654435769u);
		}

		private static uint Mix(uint value)
		{
			value ^= value >> 16;
			value *= 2146121005;
			value ^= value >> 15;
			value *= 2221713035u;
			value ^= value >> 16;
			return value;
		}

		public static bool AppendSoulOrb(List<NeedleBuriedFindSaveData> layout, int heapSeed, int angularCells, int elevationCells, int totalHayPieces, int needleLogicalIndex, int distributionVersion, Func<int, bool> excluded = null, uint findId = 0u)
		{
			if (layout == null || !SoulOrbPolicy.HeapHoldsOrb(heapSeed))
			{
				return false;
			}
			return PlaceSoulOrb(layout, heapSeed, angularCells, elevationCells, totalHayPieces, needleLogicalIndex, distributionVersion, excluded, findId, allowFullScan: true);
		}

		internal static bool PlaceSoulOrb(List<NeedleBuriedFindSaveData> layout, int heapSeed, int angularCells, int elevationCells, int totalHayPieces, int needleLogicalIndex, int distributionVersion, Func<int, bool> excluded, uint findId, bool allowFullScan)
		{
            return false;
        }
	}
}
