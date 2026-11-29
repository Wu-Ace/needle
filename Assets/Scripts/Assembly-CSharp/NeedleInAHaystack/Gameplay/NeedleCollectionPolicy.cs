using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class NeedleCollectionPolicy
	{
		public const int MinPileNeedles = 1;

		public const int MaxPileNeedles = 4;

		public const int MinCampaignNeedles = 1;

		public const int MaxCampaignNeedles = 2;

		public const int NormalTypeWeight = 100;

		public static readonly string[] RareTypesRarestFirst = new string[10] { "Mimic needle", "Angel needle", "Devil needle", "Dev needle", "Meteor needle", "Toothpick of destiny", "Lightning needle", "Moon needle", "Gold needle", "Ghost needle" };

		private static readonly int[] RareWeights = new int[10] { 12, 15, 19, 24, 30, 36, 43, 50, 58, 68 };

		public static readonly string[] ExpandedRareTypesRarestFirst = new string[7] { "Unicorn horn needle", "Galaxy needle", "Crown needle", "Diamond needle", "Magic wand needle", "Narwhal tusk needle", "Rainbow needle" };

		private static readonly int[] ExpandedRareWeights = new int[7] { 12, 17, 24, 33, 43, 54, 68 };

		internal const int MissingKindBoostAtFullBoard = 40;

		internal static readonly int[] PileNeedleCountWeights = new int[4] { 35, 35, 20, 10 };

		public static int ExpandedTypeCount => NeedleTypeCatalog.Count - 47;

		public static int TypeWeight(int type)
		{
			if (type < 0 || type >= NeedleTypeCatalog.Count)
			{
				return 0;
			}
			int num = Array.IndexOf(RareTypesRarestFirst, NeedleTypeCatalog.Names[type]);
			if (num >= 0)
			{
				return RareWeights[num];
			}
			num = Array.IndexOf(ExpandedRareTypesRarestFirst, NeedleTypeCatalog.Names[type]);
			if (num < 0)
			{
				return 100;
			}
			return ExpandedRareWeights[num];
		}

		public static bool IsBoardExpanded(IReadOnlyList<int> depositedByType)
		{
			if (depositedByType == null || depositedByType.Count < 47)
			{
				return false;
			}
			for (int i = 0; i < 47; i++)
			{
				if (depositedByType[i] <= 0)
				{
					return false;
				}
			}
			return true;
		}

		public static int BoardTypeCount(IReadOnlyList<int> depositedByType)
		{
			if (!IsBoardExpanded(depositedByType))
			{
				return 47;
			}
			return NeedleTypeCatalog.Count;
		}

		public static int BoardTypeCountFor(IReadOnlyList<int> depositedByType, bool firstBoardOnly)
		{
			if (!firstBoardOnly)
			{
				return BoardTypeCount(depositedByType);
			}
			return 47;
		}

		public static int CountForPile(int seed)
		{
			int num = (int)(Mix(seed, 20037) % 100);
			for (int i = 0; i < PileNeedleCountWeights.Length; i++)
			{
				num -= PileNeedleCountWeights[i];
				if (num < 0)
				{
					return 1 + i;
				}
			}
			return 4;
		}

		public static int CountForCampaignPile(int seed)
		{
			return (int)(1 + Mix(seed, 20037) % 2);
		}

		private static uint Mix(int seed, int salt)
		{
			int num = (seed * -1640531527) ^ (salt * -2048144789);
			uint num2 = ((uint)num ^ ((uint)num >> 16)) * 2146121005;
			int num3 = (int)(num2 ^ (num2 >> 15)) * -2073254261;
			return (uint)num3 ^ ((uint)num3 >> 16);
		}

		public static long RollWeight(int type, bool onBoard, int kindsOnBoard, int typeCount)
		{
			long num = TypeWeight(type);
			if (onBoard || typeCount <= 0)
			{
				return num;
			}
			long num2 = Math.Clamp(kindsOnBoard, 0, typeCount);
			return num + num * 40 * num2 * num2 / ((long)typeCount * (long)typeCount);
		}

		public static long RollWeightWithInstinct(int type, bool onBoard, int kindsOnBoard, int typeCount, int newKindPercent)
		{
			long num = RollWeight(type, onBoard, kindsOnBoard, typeCount);
			if (!onBoard && newKindPercent > 0)
			{
				return num + num * newKindPercent / 100;
			}
			return num;
		}

		private static bool OnBoard(IReadOnlyList<int> depositedByType, int type)
		{
			if (depositedByType != null && type < depositedByType.Count)
			{
				return depositedByType[type] > 0;
			}
			return false;
		}

		internal static byte RollType(int seed, int slot, IReadOnlyList<int> depositedByType, ICollection<byte> pileTypes, int typeCount)
		{
			return RollTypeWithInstinct(seed, slot, depositedByType, pileTypes, typeCount, 0);
		}

		internal static byte RollTypeWithInstinct(int seed, int slot, IReadOnlyList<int> depositedByType, ICollection<byte> pileTypes, int typeCount, int newKindPercent)
		{
			uint num = Mix(seed, slot * 2 + 2);
			int firstBoard = Math.Min(typeCount, 47);
			int firstOnBoard = 0;
			int expandedOnBoard = 0;
			for (int i = 0; i < typeCount; i++)
			{
				if (OnBoard(depositedByType, i))
				{
					if (i < firstBoard)
					{
						firstOnBoard++;
					}
					else
					{
						expandedOnBoard++;
					}
				}
			}
			bool missingAvailable = false;
			for (int i = 0; i < typeCount; i++)
			{
				if (!OnBoard(depositedByType, i) && !pileTypes.Contains((byte)i))
				{
					missingAvailable = true;
					break;
				}
			}
			long num2 = 0L;
			for (int j = 0; j < typeCount; j++)
			{
				if (!pileTypes.Contains((byte)j))
				{
					num2 += Weight(j);
				}
			}
			bool flag = num2 > 0;
			if (!flag)
			{
				for (int k = 0; k < typeCount; k++)
				{
					num2 += Weight(k);
				}
			}
			if (num2 <= 0)
			{
				return (byte)(num % (uint)Math.Max(1, typeCount));
			}
			long num3 = num % num2;
			for (int l = 0; l < typeCount; l++)
			{
				if (!flag || !pileTypes.Contains((byte)l))
				{
					num3 -= Weight(l);
					if (num3 < 0)
					{
						return (byte)l;
					}
				}
			}
			return (byte)(typeCount - 1);
			long Weight(int type)
			{
				if (missingAvailable && OnBoard(depositedByType, type)) return 0;
				if (type >= firstBoard)
				{
					return RollWeightWithInstinct(type, OnBoard(depositedByType, type), expandedOnBoard, typeCount - firstBoard, newKindPercent);
				}
				return RollWeightWithInstinct(type, OnBoard(depositedByType, type), firstOnBoard, firstBoard, newKindPercent);
			}
		}

		public static byte RollRarity(int seed, int logical)
		{
			int num = seed ^ (logical * -1640531527);
			uint num2 = ((uint)num ^ ((uint)num >> 16)) * 2146121005;
			int num3 = (int)(num2 ^ (num2 >> 15)) * -2073254261;
			uint num4 = ((uint)num3 ^ ((uint)num3 >> 16)) % 10000;
			if (num4 >= 6000)
			{
				if (num4 >= 8800)
				{
					if (num4 >= 9800)
					{
						return 3;
					}
					return 2;
				}
				return 1;
			}
			return 0;
		}

		public static void EnsureLegacy(NeedleRunSaveData run)
		{
			NeedleRunSaveData needleRunSaveData = run;
			if (needleRunSaveData.needleCollection == null)
			{
				needleRunSaveData.needleCollection = new List<NeedleCollectionEntry>();
			}
			if (!run.freePlay || run.needleCollectionInitialized)
			{
				return;
			}
			HashSet<int> known = new HashSet<int>();
			foreach (NeedleCollectionEntry item in run.needleCollection)
			{
				known.Add(item.logicalIndex);
			}
			Add(run.needleLogicalIndex, run.freePlayResetCount);
			if (run.freePlayRetiredNeedles != null)
			{
				foreach (int freePlayRetiredNeedle in run.freePlayRetiredNeedles)
				{
					Add(freePlayRetiredNeedle, -1);
				}
			}
			run.needleCollectionInitialized = true;
			void Add(int id, int generation)
			{
				if (id >= 0 && id < run.totalHayPieces && known.Add(id))
				{
					run.needleCollection.Add(new NeedleCollectionEntry
					{
						logicalIndex = id,
						generation = generation
					});
				}
			}
		}

		public static void PopulateNewPile(NeedleRunSaveData run, int seed, Func<int, int> choose, Func<int, bool> available = null)
		{
			PopulateNewPileInHay(run, seed, choose, available, null);
		}

		public static void PopulateNewPileInHay(NeedleRunSaveData run, int seed, Func<int, int> choose, Func<int, bool> available, Func<int, bool> inHay)
		{
			PopulateNewPileOnBoard(run, seed, choose, available, inHay, firstBoardOnly: false);
		}

		public static void PopulateNewPileOnBoard(NeedleRunSaveData run, int seed, Func<int, int> choose, Func<int, bool> available, Func<int, bool> inHay, bool firstBoardOnly)
		{
			if (!run.freePlay)
			{
				return;
			}
			NeedleRunSaveData needleRunSaveData = run;
			if (needleRunSaveData.needleCollection == null)
			{
				needleRunSaveData.needleCollection = new List<NeedleCollectionEntry>();
			}
			HashSet<int> excluded = new HashSet<int>(run.freePlayRetiredNeedles ?? new List<int>());
			foreach (NeedleCollectionEntry item2 in run.needleCollection)
			{
				excluded.Add(item2.logicalIndex);
			}
			int[] array = run.rarePieceLogicalIndices ?? Array.Empty<int>();
			foreach (int item in array)
			{
				excluded.Add(item);
			}
			foreach (NeedleBuriedFindSaveData item3 in run.buriedFinds ?? new List<NeedleBuriedFindSaveData>())
			{
				if (item3 != null)
				{
					excluded.Add(item3.logicalStrandIndex);
				}
			}
			int num = CountForPile(seed);
			int count = 0;
			if (Mix(seed, 19777) % 100 < (uint)NeedlePerkPolicy.ExtraNeedlePercent(run.needlePerkLevels, run.needlePerkLevelsHigh))
			{
				num = Math.Min(4, num + 1);
			}
			int instinct = NeedlePerkPolicy.NewKindPercent(run.needlePerkLevels, run.needlePerkLevelsHigh);
			int[] deposited = DepositedByType(run, NeedleTypeCatalog.Count);
			int typeCount = BoardTypeCountFor(deposited, firstBoardOnly);
			HashSet<byte> pileTypes = new HashSet<byte>();
			int placed = 0;
			foreach (NeedleCollectionEntry item4 in run.needleCollection)
			{
				if (item4.generation == run.freePlayResetCount)
				{
					count++;
					placed++;
					pileTypes.Add(item4.Type);
				}
			}
			if (!excluded.Contains(run.needleLogicalIndex))
			{
				Add(run.needleLogicalIndex);
			}
			for (int j = 0; j < 8192; j++)
			{
				if (count >= num)
				{
					break;
				}
				int num2 = choose(seed + (j + 1) * 7919);
				if (num2 >= 0 && num2 < run.totalHayPieces && !excluded.Contains(num2) && (available == null || available(num2)))
				{
					if (inHay != null && !inHay(num2))
					{
						excluded.Add(num2);
						count++;
					}
					else
					{
						Add(num2);
					}
				}
			}
			for (int k = 8192; k < 32768; k++)
			{
				if (placed != 0)
				{
					break;
				}
				int num3 = choose(seed + (k + 1) * 7919);
				if (num3 >= 0 && num3 < run.totalHayPieces && !excluded.Contains(num3) && (available == null || available(num3)))
				{
					if (inHay != null && !inHay(num3))
					{
						excluded.Add(num3);
					}
					else
					{
						Add(num3);
					}
				}
			}
			if (count < num)
			{
				throw new InvalidOperationException("Not enough unowned needle locations for this pile.");
			}
			run.needleCollectionInitialized = true;
			void Add(int id)
			{
				byte b = RollTypeWithInstinct(seed, count, deposited, pileTypes, typeCount, instinct);
				List<NeedleCollectionEntry> needleCollection = run.needleCollection;
				NeedleCollectionEntry needleCollectionEntry = new NeedleCollectionEntry
				{
					logicalIndex = id,
					generation = run.freePlayResetCount,
					rarity = RollRarity(seed, id)
				};
				needleCollection.Add(needleCollectionEntry.WithType(b));
				pileTypes.Add(b);
				excluded.Add(id);
				count++;
				placed++;
			}
		}

		public static void Validate(NeedleRunSaveData run)
		{
			ValidateTotals(run.additionalNeedlesDepositedByType, 47);
			ValidateTotals(run.expandedNeedlesDepositedByType, ExpandedTypeCount);
			if (run.legacyNeedlesDeposited < 0)
			{
				throw new InvalidDataException("Invalid needle deposit count; preserve the original save.");
			}
			if (run.additionalNeedlesDepositedByRarity != null)
			{
				if (run.additionalNeedlesDepositedByRarity.Length != 0 && run.additionalNeedlesDepositedByRarity.Length != 4)
				{
					throw new InvalidDataException("Invalid needle rarity counts; preserve the original save.");
				}
				int[] additionalNeedlesDepositedByRarity = run.additionalNeedlesDepositedByRarity;
				for (int i = 0; i < additionalNeedlesDepositedByRarity.Length; i++)
				{
					if (additionalNeedlesDepositedByRarity[i] < 0)
					{
						throw new InvalidDataException("Invalid needle rarity count; preserve the original save.");
					}
				}
			}
			HashSet<int> hashSet = new HashSet<int>();
			foreach (NeedleCollectionEntry item in run.needleCollection ?? new List<NeedleCollectionEntry>())
			{
				string text = ((item.logicalIndex < 0 || item.logicalIndex >= run.totalHayPieces) ? "outside the pile" : ((item.rarity > 3) ? ("unknown rarity " + item.rarity) : ((item.needleType >= NeedleTypeCatalog.Count) ? ("unknown type " + item.needleType) : ((item.expandedNeedleType >= NeedleTypeCatalog.Count) ? ("unknown type " + item.expandedNeedleType) : ((item.generation < -1 || item.generation > run.freePlayResetCount) ? ("generation " + item.generation) : ((!hashSet.Add(item.logicalIndex)) ? "duplicate" : null))))));
				if (text != null)
				{
					throw new InvalidDataException("Invalid needle collection (" + text + ", id " + item.logicalIndex + "); preserve the original save.");
				}
			}
		}

		private static void ValidateTotals(int[] types, int typeCount)
		{
			if (types == null || types.Length <= 0)
			{
				return;
			}
			if (types.Length > typeCount)
			{
				throw new InvalidDataException("Unsupported needle type totals; preserve the original save.");
			}
			for (int i = 0; i < types.Length; i++)
			{
				if (types[i] < 0)
				{
					throw new InvalidDataException("Invalid needle type totals; preserve the original save.");
				}
			}
		}

		public static void EnsureTypeCounts(NeedleRunSaveData run)
		{
			EnsureTypeCountsFor(run, 47);
			int[] expandedNeedlesDepositedByType = run.expandedNeedlesDepositedByType;
			if (expandedNeedlesDepositedByType != null && expandedNeedlesDepositedByType.Length > 0)
			{
				ValidateTotals(expandedNeedlesDepositedByType, ExpandedTypeCount);
				if (expandedNeedlesDepositedByType.Length < ExpandedTypeCount)
				{
					Array.Resize(ref run.expandedNeedlesDepositedByType, ExpandedTypeCount);
				}
			}
		}

		public static int AdditionalDeposited(NeedleRunSaveData run, int type)
		{
			int[] array = (NeedleTypeCatalog.IsExpandedType(type) ? run.expandedNeedlesDepositedByType : run.additionalNeedlesDepositedByType);
			int num = (NeedleTypeCatalog.IsExpandedType(type) ? (type - 47) : type);
			if (array == null || num < 0 || num >= array.Length)
			{
				return 0;
			}
			return array[num];
		}

		public static bool AddAdditionalDeposit(NeedleRunSaveData run, int type)
		{
			if (type < 0 || type >= NeedleTypeCatalog.Count)
			{
				return false;
			}
			EnsureTypeCounts(run);
			if (!NeedleTypeCatalog.IsExpandedType(type))
			{
				if (type >= run.additionalNeedlesDepositedByType.Length)
				{
					return false;
				}
				run.additionalNeedlesDepositedByType[type] = checked(run.additionalNeedlesDepositedByType[type] + 1);
				return true;
			}
			int[] expandedNeedlesDepositedByType = run.expandedNeedlesDepositedByType;
			if (expandedNeedlesDepositedByType == null || expandedNeedlesDepositedByType.Length <= 0)
			{
				run.expandedNeedlesDepositedByType = new int[ExpandedTypeCount];
			}
			int num = type - 47;
			run.expandedNeedlesDepositedByType[num] = checked(run.expandedNeedlesDepositedByType[num] + 1);
			return true;
		}

		internal static void EnsureTypeCountsFor(NeedleRunSaveData run, int typeCount)
		{
			int[] array;
			if (run.additionalNeedlesDepositedByType == null || run.additionalNeedlesDepositedByType.Length == 0)
			{
				long num = 0L;
				array = run.additionalNeedlesDepositedByRarity ?? Array.Empty<int>();
				foreach (int num2 in array)
				{
					if (num2 < 0)
					{
						throw new InvalidDataException("Invalid legacy collection totals; preserve the original save.");
					}
					num += num2;
				}
				if (num < 0 || num > int.MaxValue)
				{
					throw new InvalidDataException("Invalid legacy collection totals; preserve the original save.");
				}
				run.additionalNeedlesDepositedByType = new int[typeCount];
				run.additionalNeedlesDepositedByType[0] = (int)num;
			}
			if (run.additionalNeedlesDepositedByType.Length > typeCount)
			{
				throw new InvalidDataException("Unsupported needle type totals; preserve the original save.");
			}
			array = run.additionalNeedlesDepositedByType;
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i] < 0)
				{
					throw new InvalidDataException("Invalid needle type count; preserve the original save.");
				}
			}
			if (run.additionalNeedlesDepositedByType.Length < typeCount)
			{
				int[] array2 = new int[typeCount];
				Array.Copy(run.additionalNeedlesDepositedByType, array2, run.additionalNeedlesDepositedByType.Length);
				run.additionalNeedlesDepositedByType = array2;
			}
		}

		internal static void InheritDeposits(NeedleRunSaveData target, NeedleRunSaveData source)
		{
			// Pile-local strand IDs cannot be reused in a new run. Carry the board totals instead.
			if (source.additionalNeedlesDepositedByType == null || source.additionalNeedlesDepositedByType.Length == 0)
			{
				source = (NeedleRunSaveData)source.CloneManaged();
				EnsureTypeCounts(source);
			}
			int[] counts = DepositedByType(source, NeedleTypeCatalog.Count);
			target.additionalNeedlesDepositedByType ??= new int[47];
			target.expandedNeedlesDepositedByType ??= new int[ExpandedTypeCount];
			for (int type = 0; type < counts.Length; type++)
			{
				int[] totals = type < 47 ? target.additionalNeedlesDepositedByType : target.expandedNeedlesDepositedByType;
				int index = type < 47 ? type : type - 47;
				// Other slots may already contain the same inherited deposits.
				totals[index] = Math.Max(totals[index], counts[type]);
			}
			int[] rarityCounts = new int[4];
			Array.Copy(source.additionalNeedlesDepositedByRarity ?? Array.Empty<int>(), rarityCounts,
				Math.Min(4, source.additionalNeedlesDepositedByRarity?.Length ?? 0));
			foreach (NeedleCollectionEntry entry in source.needleCollection ?? new List<NeedleCollectionEntry>())
			{
				if (entry.deposited && entry.rarity < rarityCounts.Length)
				{
					rarityCounts[entry.rarity]++;
				}
			}
			target.additionalNeedlesDepositedByRarity ??= new int[4];
			for (int i = 0; i < rarityCounts.Length; i++)
			{
				target.additionalNeedlesDepositedByRarity[i] = Math.Max(target.additionalNeedlesDepositedByRarity[i], rarityCounts[i]);
			}
		}

		public static int[] DepositedByType(NeedleRunSaveData run, int typeCount)
		{
			int[] array = new int[Math.Max(1, typeCount)];
			array[0] = Math.Max(0, run.legacyNeedlesDeposited);
			int[] array2 = run.additionalNeedlesDepositedByType ?? Array.Empty<int>();
			for (int i = 0; i < array2.Length && i < array.Length && i < 47; i++)
			{
				array[i] += array2[i];
			}
			int[] array3 = run.expandedNeedlesDepositedByType ?? Array.Empty<int>();
			for (int j = 0; j < array3.Length && 47 + j < array.Length; j++)
			{
				array[47 + j] += array3[j];
			}
			foreach (NeedleCollectionEntry item in run.needleCollection ?? new List<NeedleCollectionEntry>())
			{
				if (item.deposited && item.Type < array.Length)
				{
					array[item.Type]++;
				}
			}
			return array;
		}

		public static string Name(int presentation)
		{
			return NeedleTypeCatalog.Name(NeedleTypeCatalog.Type(presentation));
		}

		public static Color ColorFor(int rarity)
		{
			return rarity switch
			{
				1 => new Color(0.26f, 0.65f, 1f), 
				2 => new Color(1f, 0.7f, 0.16f), 
				3 => new Color(0.8f, 0.38f, 1f), 
				_ => new Color(0.82f, 0.86f, 0.9f), 
			};
		}
	}
}
