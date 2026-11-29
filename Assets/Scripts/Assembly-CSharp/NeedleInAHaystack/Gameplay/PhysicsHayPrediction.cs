using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class PhysicsHayPrediction
	{
		private struct Portion
		{
			public int Units;

			public float Expires;
		}

		private sealed class Column
		{
			public int Server;

			public int Returning;

			public int Pending;

			public readonly List<Portion> Portions = new List<Portion>(4);
		}

		internal const float MergeSeconds = 0.25f;

		private readonly Dictionary<int, Column> columns = new Dictionary<int, Column>();

		private readonly Stack<Column> pool = new Stack<Column>();

		private readonly List<int> scratch = new List<int>();

		private float earliestExpiry = float.PositiveInfinity;

		private bool anyReturning;

		public int Count => columns.Count;

		public long PendingUnits
		{
			get
			{
				long num = 0L;
				foreach (Column value in columns.Values)
				{
					num += value.Pending + value.Returning;
				}
				return num;
			}
		}

		public long PredictedTotal { get; private set; }

		public long ConfirmedTotal { get; private set; }

		public long ReturnedTotal { get; private set; }

		public int ServerUnits(int cell)
		{
			if (!columns.TryGetValue(cell, out var value))
			{
				return -1;
			}
			return value.Server;
		}

		public long Predict(HayHeightfield field, IReadOnlyList<int> cells, IReadOnlyList<int> shares, float expires)
		{
			if (field == null || cells == null || shares == null)
			{
				return 0L;
			}
			long num = 0L;
			int num2 = Mathf.Min(cells.Count, shares.Count);
			for (int i = 0; i < num2; i++)
			{
				int num3 = cells[i];
				int num4 = shares[i];
				if (num4 <= 0 || (uint)num3 >= (uint)field.CellCount)
				{
					continue;
				}
				bool flag = columns.TryGetValue(num3, out var value);
				int b = (flag ? Shown(value) : field.UnitsAt(num3));
				int num5 = Mathf.Min(num4, b);
				if (num5 > 0)
				{
					if (!flag)
					{
						value = ((pool.Count > 0) ? pool.Pop() : new Column());
						value.Server = field.UnitsAt(num3);
						columns.Add(num3, value);
					}
					int num6 = value.Portions.Count - 1;
					if (num6 >= 0 && expires - value.Portions[num6].Expires <= 0.25f)
					{
						Portion value2 = value.Portions[num6];
						value2.Units += num5;
						value2.Expires = Mathf.Max(value2.Expires, expires);
						value.Portions[num6] = value2;
					}
					else
					{
						value.Portions.Add(new Portion
						{
							Units = num5,
							Expires = expires
						});
					}
					value.Pending += num5;
					earliestExpiry = Mathf.Min(earliestExpiry, expires);
					field.ApplyReplicatedCell(num3, Shown(value));
					num += num5;
				}
			}
			PredictedTotal += num;
			return num;
		}

		public void Reconcile(HayHeightfield field, IReadOnlyList<int> changedCells)
		{
			if (field == null || changedCells == null || columns.Count == 0)
			{
				return;
			}
			for (int i = 0; i < changedCells.Count; i++)
			{
				int num = changedCells[i];
				if (columns.TryGetValue(num, out var value))
				{
					int num2 = field.UnitsAt(num);
					int num3 = value.Server - num2;
					value.Server = num2;
					if (num3 > 0)
					{
						ConfirmedTotal += Confirm(value, num3);
					}
					Show(field, num, value);
				}
			}
		}

		public void Tick(HayHeightfield field, float now, int riseUnits)
		{
			if (field == null || columns.Count == 0 || (now < earliestExpiry && !anyReturning))
			{
				return;
			}
			earliestExpiry = float.PositiveInfinity;
			anyReturning = false;
			scratch.Clear();
			foreach (KeyValuePair<int, Column> column2 in columns)
			{
				scratch.Add(column2.Key);
			}
			foreach (int item in scratch)
			{
				Column column = columns[item];
				bool flag = false;
				while (column.Portions.Count > 0 && column.Portions[0].Expires <= now)
				{
					int units = column.Portions[0].Units;
					column.Portions.RemoveAt(0);
					column.Pending -= units;
					column.Returning += units;
				}
				if (column.Returning > 0)
				{
					int num = Mathf.Min(column.Returning, Mathf.Max(1, riseUnits));
					column.Returning -= num;
					ReturnedTotal += num;
					flag = true;
				}
				if (column.Portions.Count > 0)
				{
					earliestExpiry = Mathf.Min(earliestExpiry, column.Portions[0].Expires);
				}
				anyReturning |= column.Returning > 0;
				if (flag || column.Pending + column.Returning == 0)
				{
					Show(field, item, column);
				}
			}
		}

		public void Forget()
		{
			foreach (Column value in columns.Values)
			{
				Release(value);
			}
			columns.Clear();
			earliestExpiry = float.PositiveInfinity;
			anyReturning = false;
		}

		public void Restore(HayHeightfield field)
		{
			if (field != null)
			{
				foreach (KeyValuePair<int, Column> column in columns)
				{
					field.ApplyReplicatedCell(column.Key, column.Value.Server);
				}
			}
			Forget();
		}

		private static int Confirm(Column column, int removed)
		{
			int num = removed;
			int num2 = Mathf.Min(column.Returning, removed);
			column.Returning -= num2;
			removed -= num2;
			while (removed > 0 && column.Portions.Count > 0)
			{
				Portion value = column.Portions[0];
				int num3 = Mathf.Min(value.Units, removed);
				value.Units -= num3;
				removed -= num3;
				column.Pending -= num3;
				if (value.Units <= 0)
				{
					column.Portions.RemoveAt(0);
				}
				else
				{
					column.Portions[0] = value;
				}
			}
			return num - removed;
		}

		private static int Shown(Column column)
		{
			return Mathf.Max(0, column.Server - column.Pending - column.Returning);
		}

		private void Show(HayHeightfield field, int cell, Column column)
		{
			field.ApplyReplicatedCell(cell, Shown(column));
			if (column.Pending + column.Returning <= 0)
			{
				columns.Remove(cell);
				Release(column);
			}
		}

		private void Release(Column column)
		{
			column.Server = (column.Returning = (column.Pending = 0));
			column.Portions.Clear();
			pool.Push(column);
		}
	}
}
