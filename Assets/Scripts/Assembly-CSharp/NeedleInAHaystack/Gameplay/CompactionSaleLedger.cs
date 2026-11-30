using System;
using System.Collections.Generic;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class CompactionSaleLedger
	{
		private readonly HashSet<int> compacted = new HashSet<int>();

		private readonly Dictionary<int, ulong> pressBits = new Dictionary<int, ulong>();

		private readonly Dictionary<int, List<int>> extraPresses = new Dictionary<int, List<int>>();

		private readonly List<string> pressNames = new List<string>();

		private readonly Dictionary<string, int> pressNumbers = new Dictionary<string, int>(StringComparer.Ordinal);

		private const int BitPresses = 64;

		public const int MaximumPressStage = 3;

		private static readonly double[] StageMultiplier = new double[4] { 1.0, 1.25, 1.4, 1.5 };

		private int[] pressedIds = Array.Empty<int>();

		private int[] radixIds = Array.Empty<int>();

		private ulong[] pressedBits = Array.Empty<ulong>();

		private ulong[] radixBits = Array.Empty<ulong>();

		private readonly int[] radixCounts = new int[65536];

		private const int OrderBitsLimit = 134217728;

		private ulong[] orderBits = Array.Empty<ulong>();

		public double BonusRemainder { get; private set; }

		public int QuarterRemainder => (int)(BonusRemainder * 4.0);

		public bool Contains(int id)
		{
			if (!compacted.Contains(id))
			{
				return pressBits.ContainsKey(id);
			}
			return true;
		}

		public static double PressStageMultiplier(int stage)
		{
			return StageMultiplier[Math.Clamp(stage, 0, 3)];
		}

		public static int PressStagePercent(int stage)
		{
			return (int)Math.Round((PressStageMultiplier(stage) - 1.0) * 100.0);
		}

		public int PressCount(int id)
		{
			return (compacted.Contains(id) ? 1 : 0) + DistinctPresses(id);
		}

		public int PressStage(int id)
		{
			return Math.Min(3, PressCount(id));
		}

		public void Clear()
		{
			compacted.Clear();
			pressBits.Clear();
			extraPresses.Clear();
			pressNames.Clear();
			pressNumbers.Clear();
			BonusRemainder = 0.0;
		}

		public void Mark(IEnumerable<int> ids)
		{
			MarkFresh(ids);
		}

		public int MarkFresh(IEnumerable<int> ids)
		{
			int num = 0;
			foreach (int id in ids)
			{
				if (id >= 0 && compacted.Add(id))
				{
					num++;
				}
			}
			return num;
		}

		public int MarkAtPress(string pressId, IEnumerable<int> ids)
		{
			if (string.IsNullOrEmpty(pressId) || ids == null)
			{
				return 0;
			}
			if (!pressNumbers.TryGetValue(pressId, out var value))
			{
				value = pressNames.Count;
				pressNames.Add(pressId);
				pressNumbers.Add(pressId, value);
			}
			int num = 0;
			foreach (int id in ids)
			{
				if (id < 0)
				{
					continue;
				}
				bool flag = pressBits.TryGetValue(id, out var value2);
				bool flag2;
				if (value < 64)
				{
					ulong num2 = (ulong)(1L << value);
					flag2 = (value2 & num2) == 0;
					if (flag2)
					{
						pressBits[id] = value2 | num2;
					}
				}
				else
				{
					if (!flag)
					{
						pressBits[id] = value2;
					}
					if (!extraPresses.TryGetValue(id, out var value3))
					{
						value3 = (extraPresses[id] = new List<int>(1));
					}
					flag2 = !value3.Contains(value);
					if (flag2)
					{
						value3.Add(value);
					}
				}
				if (flag2)
				{
					if (DistinctPresses(id) == 1)
					{
						compacted.Remove(id);
					}
					num++;
				}
			}
			return num;
		}

		private int DistinctPresses(int id)
		{
			if (!pressBits.TryGetValue(id, out var value))
			{
				return 0;
			}
			List<int> value2;
			return BitCount(value) + ((extraPresses.Count > 0 && extraPresses.TryGetValue(id, out value2)) ? value2.Count : 0);
		}

		private static int BitCount(ulong value)
		{
			value -= (value >> 1) & 0x5555555555555555L;
			value = (value & 0x3333333333333333L) + ((value >> 2) & 0x3333333333333333L);
			value = (value + (value >> 4)) & 0xF0F0F0F0F0F0F0FL;
			return (int)(value * 72340172838076673L >> 56);
		}

		public List<int> CaptureLegacy()
		{
			return Ascending(compacted, null);
		}

		public List<int> Capture()
		{
			return Ascending(compacted, pressBits.Keys);
		}

		public List<CompactionPressHistory> CapturePresses()
		{
			int count = pressBits.Count;
			if (pressedIds.Length < count)
			{
				int num = Math.Max(count, pressedIds.Length * 2);
				pressedIds = new int[num];
				pressedBits = new ulong[num];
				radixIds = new int[num];
				radixBits = new ulong[num];
			}
			int[] counts = new int[pressNames.Count];
			int num2 = 0;
			foreach (KeyValuePair<int, ulong> pressBit in pressBits)
			{
				pressedIds[num2] = pressBit.Key;
				pressedBits[num2++] = pressBit.Value;
				ulong num3 = pressBit.Value;
				int num4 = 0;
				while (num3 != 0L)
				{
					int num5 = (int)(num3 & 0xFF);
					if (num5 != 0)
					{
						for (int i = 0; i < 8; i++)
						{
							if ((num5 & (1 << i)) != 0)
							{
								counts[num4 + i]++;
							}
						}
					}
					num3 >>= 8;
					num4 += 8;
				}
			}
			SortPressedByPiece(count);
			foreach (List<int> value2 in extraPresses.Values)
			{
				foreach (int item in value2)
				{
					counts[item]++;
				}
			}
			CompactionPressHistory[] byNumber = new CompactionPressHistory[pressNames.Count];
			for (int j = 0; j < count; j++)
			{
				int num6 = pressedIds[j];
				ulong num7 = pressedBits[j];
				int num8 = 0;
				while (num7 != 0L)
				{
					int num9 = (int)(num7 & 0xFF);
					if (num9 != 0)
					{
						for (int k = 0; k < 8; k++)
						{
							if ((num9 & (1 << k)) != 0)
							{
								Row(num8 + k).hayIds.Add(num6);
							}
						}
					}
					num7 >>= 8;
					num8 += 8;
				}
				if (extraPresses.Count <= 0 || !extraPresses.TryGetValue(num6, out var value))
				{
					continue;
				}
				foreach (int item2 in value)
				{
					Row(item2).hayIds.Add(num6);
				}
			}
			List<CompactionPressHistory> list = new List<CompactionPressHistory>();
			CompactionPressHistory[] array = byNumber;
			foreach (CompactionPressHistory compactionPressHistory in array)
			{
				if (compactionPressHistory != null)
				{
					list.Add(compactionPressHistory);
				}
			}
			list.Sort((CompactionPressHistory left, CompactionPressHistory right) => string.CompareOrdinal(left.pressId, right.pressId));
			return list;
			CompactionPressHistory Row(int number)
			{
				ref CompactionPressHistory reference = ref byNumber[number];
				object obj = reference;
				if (obj == null)
				{
					CompactionPressHistory obj2 = new CompactionPressHistory
					{
						pressId = pressNames[number],
						hayIds = new List<int>(counts[number])
					};
					CompactionPressHistory compactionPressHistory2 = obj2;
					reference = obj2;
					obj = compactionPressHistory2;
				}
				return (CompactionPressHistory)obj;
			}
		}

		private void SortPressedByPiece(int count)
		{
			for (int i = 0; i < 32; i += 16)
			{
				Array.Clear(radixCounts, 0, radixCounts.Length);
				for (int j = 0; j < count; j++)
				{
					radixCounts[(pressedIds[j] >> i) & 0xFFFF]++;
				}
				int num = 0;
				for (int k = 0; k < radixCounts.Length; k++)
				{
					int num2 = radixCounts[k];
					radixCounts[k] = num;
					num += num2;
				}
				for (int l = 0; l < count; l++)
				{
					int num3 = radixCounts[(pressedIds[l] >> i) & 0xFFFF]++;
					radixIds[num3] = pressedIds[l];
					radixBits[num3] = pressedBits[l];
				}
				int[] array = radixIds;
				int[] array2 = pressedIds;
				pressedIds = array;
				radixIds = array2;
				ulong[] array3 = radixBits;
				ulong[] array4 = pressedBits;
				pressedBits = array3;
				radixBits = array4;
			}
		}

		private List<int> Ascending(ICollection<int> first, ICollection<int> second)
		{
			List<int> list = new List<int>(first.Count + (second?.Count ?? 0));
			int num = -1;
			bool flag = true;
			foreach (int item in first)
			{
				if (item < 0 || item >= 134217728)
				{
					flag = false;
				}
				else if (item > num)
				{
					num = item;
				}
			}
			if (second != null)
			{
				foreach (int item2 in second)
				{
					if (item2 < 0 || item2 >= 134217728)
					{
						flag = false;
					}
					else if (item2 > num)
					{
						num = item2;
					}
				}
			}
			if (!flag)
			{
				list.AddRange(first);
				if (second != null)
				{
					list.AddRange(second);
				}
				list.Sort();
				int num2 = 0;
				for (int i = 0; i < list.Count; i++)
				{
					if (num2 == 0 || list[i] != list[num2 - 1])
					{
						list[num2++] = list[i];
					}
				}
				list.RemoveRange(num2, list.Count - num2);
				return list;
			}
			if (num < 0)
			{
				return list;
			}
			int num3 = (num >> 6) + 1;
			if (orderBits.Length < num3)
			{
				orderBits = new ulong[Math.Max(num3, orderBits.Length * 2)];
			}
			else
			{
				Array.Clear(orderBits, 0, num3);
			}
			foreach (int item3 in first)
			{
				orderBits[item3 >> 6] |= (ulong)(1L << item3);
			}
			if (second != null)
			{
				foreach (int item4 in second)
				{
					orderBits[item4 >> 6] |= (ulong)(1L << item4);
				}
			}
			for (int j = 0; j < num3; j++)
			{
				ulong num4 = orderBits[j];
				int num5 = j << 6;
				while (num4 != 0L)
				{
					int num6 = (int)(num4 & 0xFF);
					if (num6 != 0)
					{
						for (int k = 0; k < 8; k++)
						{
							if ((num6 & (1 << k)) != 0)
							{
								list.Add(num5 + k);
							}
						}
					}
					num4 >>= 8;
					num5 += 8;
				}
			}
			return list;
		}

		public void Restore(IEnumerable<int> ids, int remainder, int total)
		{
			Clear();
			BonusRemainder = (double)Math.Clamp(remainder, 0, 3) / 4.0;
			if (ids == null)
			{
				return;
			}
			foreach (int id in ids)
			{
				if (id >= 0 && id < total)
				{
					compacted.Add(id);
				}
			}
		}

		public void RestoreDetailed(IEnumerable<int> legacyIds, IEnumerable<CompactionPressHistory> history, double remainder, int total)
		{
			if (history == null)
			{
				return;
			}
			Restore(legacyIds, 0, total);
			BonusRemainder = ((double.IsNaN(remainder) || double.IsInfinity(remainder)) ? 0.0 : Math.Clamp(remainder, 0.0, 0.9999999999999999));
			foreach (CompactionPressHistory item in history)
			{
				if (item != null && item.hayIds != null && !string.IsNullOrEmpty(item.pressId))
				{
					MarkAtPress(item.pressId, InPile(item.hayIds, total));
				}
			}
		}

		private static IEnumerable<int> InPile(List<int> ids, int total)
		{
			foreach (int id in ids)
			{
				if (id >= 0 && id < total)
				{
					yield return id;
				}
			}
		}

		public long Sell(IEnumerable<int> ids, Func<int, int> value)
		{
			return SellWithExtra(ids, value, 0.0);
		}

		public long SellWithExtra(IEnumerable<int> ids, Func<int, int> value, double extra)
		{
			double num = BonusRemainder;
			extra = ((double.IsNaN(extra) || double.IsInfinity(extra)) ? 0.0 : Math.Max(0.0, extra));
			foreach (int id in ids)
			{
				int num2 = (compacted.Remove(id) ? 1 : 0);
				if (pressBits.Remove(id, out var value2))
				{
					num2 += BitCount(value2);
					if (extraPresses.Count > 0 && extraPresses.Remove(id, out var value3))
					{
						num2 += value3.Count;
					}
				}
				if (num2 != 0)
				{
					double num3 = (FullGameFeatures.Enabled ? PressStageMultiplier(num2) : Math.Pow(1.25, Math.Min(num2, 128))) + extra;
					num = Math.Min(2147483647.0, num + (double)Math.Max(0, value(id)) * (num3 - 1.0));
				}
			}
			long num4 = (long)Math.Floor(num);
			BonusRemainder = num - (double)num4;
			return num4;
		}
	}
}
