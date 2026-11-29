using System;
using System.Collections.Generic;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class CompostSaleLedger
	{
		public const double Multiplier = 1.5;

		public const int BonusPercent = 50;

		private readonly HashSet<int> composted = new HashSet<int>();

		private readonly double rate;

		public double BonusRemainder { get; private set; }

		public int Count => composted.Count;

		public CompostSaleLedger()
			: this(1.5)
		{
		}

		public CompostSaleLedger(double multiplier)
		{
			rate = multiplier;
		}

		public bool Contains(int id)
		{
			return composted.Contains(id);
		}

		public void Clear()
		{
			composted.Clear();
			BonusRemainder = 0.0;
		}

		public int MarkFresh(IEnumerable<int> ids)
		{
			int num = 0;
			if (ids != null)
			{
				foreach (int id in ids)
				{
					if (id >= 0 && composted.Add(id))
					{
						num++;
					}
				}
			}
			return num;
		}

		public long Sell(IEnumerable<int> ids, Func<int, int> value)
		{
			return SellAt(ids, value, rate);
		}

		public long SellAt(IEnumerable<int> ids, Func<int, int> value, double multiplier)
		{
			double num = BonusRemainder;
			double num2 = ((double.IsNaN(multiplier) || double.IsInfinity(multiplier)) ? (rate - 1.0) : Math.Max(0.0, multiplier - 1.0));
			foreach (int id in ids)
			{
				if (composted.Remove(id))
				{
					num = Math.Min(2147483647.0, num + (double)Math.Max(0, value(id)) * num2);
				}
			}
			long num3 = (long)Math.Floor(num);
			BonusRemainder = num - (double)num3;
			return num3;
		}

		public int Take(IEnumerable<int> ids)
		{
			int num = 0;
			if (ids != null)
			{
				foreach (int id in ids)
				{
					if (composted.Remove(id))
					{
						num++;
					}
				}
			}
			return num;
		}

		public List<int> Capture()
		{
			List<int> list = new List<int>(composted);
			list.Sort();
			return list;
		}

		public void Restore(IEnumerable<int> ids, double remainder, int total)
		{
			Clear();
			BonusRemainder = ((double.IsNaN(remainder) || double.IsInfinity(remainder)) ? 0.0 : Math.Clamp(remainder, 0.0, 0.9999999999999999));
			if (ids == null)
			{
				return;
			}
			foreach (int id in ids)
			{
				if (id >= 0 && id < total)
				{
					composted.Add(id);
				}
			}
		}
	}
}
