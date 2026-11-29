using System;
using System.Collections.Generic;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class OwnerPurchasePrediction
	{
		private sealed class Entry
		{
			internal uint Sequence;

			internal int Price;

			internal long ExpectedCash;

			internal float Started;

			internal bool Accepted;
		}

		private readonly List<Entry> pending = new List<Entry>();

		public int PendingCount => pending.Count;

		public void Begin(uint sequence, long visibleCash, int price, float now)
		{
			if (sequence != 0 && price > 0)
			{
				pending.Add(new Entry
				{
					Sequence = sequence,
					Price = price,
					ExpectedCash = Math.Max(0L, visibleCash - price),
					Started = now
				});
			}
		}

		public void Resolve(uint sequence, bool accepted)
		{
			for (int num = pending.Count - 1; num >= 0; num--)
			{
				Entry entry = pending[num];
				if (entry.Sequence == sequence)
				{
					if (!accepted)
					{
						pending.RemoveAt(num);
					}
					else
					{
						entry.Accepted = true;
					}
					break;
				}
			}
		}

		public long Project(long authoritativeCash, float now)
		{
			long num = Math.Max(0L, authoritativeCash);
			for (int num2 = pending.Count - 1; num2 >= 0; num2--)
			{
				Entry entry = pending[num2];
				if (now - entry.Started > 5f || (entry.Accepted && authoritativeCash <= entry.ExpectedCash))
				{
					pending.RemoveAt(num2);
				}
				else
				{
					num = Math.Max(0L, num - entry.Price);
				}
			}
			return num;
		}

		public void Clear()
		{
			pending.Clear();
		}
	}
}
