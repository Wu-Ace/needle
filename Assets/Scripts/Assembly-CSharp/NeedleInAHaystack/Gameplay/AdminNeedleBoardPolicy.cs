using System;
using System.Collections.Generic;

namespace NeedleInAHaystack.Gameplay
{
	public static class AdminNeedleBoardPolicy
	{
		public const int RarityCount = 4;

		public static readonly string[] RarityNames = new string[4] { "Common", "Rare", "Legendary", "Exclusive" };

		public static int NeedleArgument(int kind, int rarity)
		{
			return NeedleTypeCatalog.Pack(kind, rarity);
		}

		public static bool IsValidNeedle(int argument)
		{
			if (argument >= 0)
			{
				return argument >> 2 < NeedleTypeCatalog.Count;
			}
			return false;
		}

		public static int KindOf(int argument)
		{
			return argument >> 2;
		}

		public static int RarityOf(int argument)
		{
			return argument & 3;
		}

		public static string KindName(int kind)
		{
			if ((uint)kind >= (uint)NeedleTypeCatalog.Count)
			{
				return "Unknown needle";
			}
			return NeedleTypeCatalog.Names[kind];
		}

		public static string KindNameFor(int kind, bool hay)
		{
			if (!hay || (uint)kind >= 47u)
			{
				return KindName(kind);
			}
			return HayKindCatalog.Names[kind];
		}

		public static string NeedleLabel(int argument)
		{
			return RarityNames[RarityOf(argument)] + " " + KindName(KindOf(argument));
		}

		public static int BoardArgument(AdminNeedleBoardAction action, int pickedKind)
		{
			return (int)action | (Math.Clamp(pickedKind, 0, NeedleTypeCatalog.Count - 1) << 8);
		}

		public static bool IsValidBoardArgument(int argument)
		{
			if (argument >= 0 && (argument & 0xFF) <= 3)
			{
				return argument >> 8 < NeedleTypeCatalog.Count;
			}
			return false;
		}

		public static AdminNeedleBoardAction ActionOf(int argument)
		{
			return (AdminNeedleBoardAction)(argument & 0xFF);
		}

		public static int PickedOf(int argument)
		{
			return argument >> 8;
		}

		public static bool OnBoard(IReadOnlyList<int> deposited, int kind)
		{
			if (deposited != null && kind >= 0 && kind < deposited.Count)
			{
				return deposited[kind] > 0;
			}
			return false;
		}

		public static int KindsOnBoard(IReadOnlyList<int> deposited, int from, int to)
		{
			int num = 0;
			for (int i = from; i < to; i++)
			{
				if (OnBoard(deposited, i))
				{
					num++;
				}
			}
			return num;
		}

		public static List<int> KindsToFill(IReadOnlyList<int> deposited, AdminNeedleBoardAction action, int picked, out int leftOut)
		{
			leftOut = -1;
			List<int> list = new List<int>();
			int num = 47;
			int count = NeedleTypeCatalog.Count;
			int num2;
			switch (action)
			{
			case AdminNeedleBoardAction.FillFirstBoardButOne:
				leftOut = MissingKind(deposited, picked, 0, num);
				num2 = num;
				break;
			case AdminNeedleBoardAction.FillFirstBoard:
				num2 = num;
				break;
			case AdminNeedleBoardAction.FillAllButOne:
				leftOut = MissingKind(deposited, picked, num, count);
				if (leftOut < 0)
				{
					leftOut = MissingKind(deposited, picked, 0, num);
				}
				num2 = count;
				break;
			default:
				return list;
			}
			for (int i = 0; i < num2; i++)
			{
				if (!OnBoard(deposited, i) && i != leftOut)
				{
					list.Add(i);
				}
			}
			return list;
		}

		private static int MissingKind(IReadOnlyList<int> deposited, int picked, int from, int to)
		{
			if (picked >= from && picked < to && !OnBoard(deposited, picked))
			{
				return picked;
			}
			for (int num = to - 1; num >= from; num--)
			{
				if (!OnBoard(deposited, num))
				{
					return num;
				}
			}
			return -1;
		}

		public static double NewKindChance(IReadOnlyList<int> deposited, int instinctPercent, int kind, out double kindChance)
		{
			return NewKindChanceOnBoard(deposited, instinctPercent, kind, NeedleCollectionPolicy.BoardTypeCount(deposited), out kindChance);
		}

		public static double NewKindChanceOnBoard(IReadOnlyList<int> deposited, int instinctPercent, int kind, int typeCount, out double kindChance)
		{
			kindChance = 0.0;
			int num = Math.Min(typeCount, 47);
			int kindsOnBoard = KindsOnBoard(deposited, 0, num);
			int kindsOnBoard2 = KindsOnBoard(deposited, num, typeCount);
			long num2 = 0L;
			long num3 = 0L;
			long num4 = 0L;
			for (int i = 0; i < typeCount; i++)
			{
				bool flag = OnBoard(deposited, i);
				long num5 = ((i < num) ? NeedleCollectionPolicy.RollWeightWithInstinct(i, flag, kindsOnBoard, num, instinctPercent) : NeedleCollectionPolicy.RollWeightWithInstinct(i, flag, kindsOnBoard2, typeCount - num, instinctPercent));
				num2 += num5;
				if (!flag)
				{
					num3 += num5;
				}
				if (i == kind)
				{
					num4 = num5;
				}
			}
			if (num2 <= 0)
			{
				return 0.0;
			}
			kindChance = (double)num4 / (double)num2;
			return (double)num3 / (double)num2;
		}

		public static string DescribeBoardFor(IReadOnlyList<int> deposited, bool hay)
		{
			if (!hay)
			{
				return DescribeBoard(deposited);
			}
			return $"Hay board: {KindsOnBoard(deposited, 0, 47)}/{47} kinds (a needle stack's board never grows).";
		}

		public static string DescribeBoard(IReadOnlyList<int> deposited)
		{
			bool num = NeedleCollectionPolicy.IsBoardExpanded(deposited);
			int num2 = NeedleCollectionPolicy.BoardTypeCount(deposited);
			if (!num)
			{
				return $"Board: {KindsOnBoard(deposited, 0, num2)}/{num2} kinds (the first board; it grows to {NeedleTypeCatalog.Count} at {num2}).";
			}
			return $"Board: {KindsOnBoard(deposited, 0, num2)}/{num2} kinds (expanded).";
		}
	}
}
