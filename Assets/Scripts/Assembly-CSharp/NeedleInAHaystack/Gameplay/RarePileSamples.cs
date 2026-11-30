using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class RarePileSamples : IDisposable
	{
		private Vector2Int[] overrides;

		private readonly Dictionary<int, List<int>> byCell = new Dictionary<int, List<int>>();

		private readonly Dictionary<int, int> occupied = new Dictionary<int, int>();

		private int lastCells = -1;

		private int lastSamples = -1;

		private int lastTotal = -1;

		private int lastRevision = -1;

		private bool gpuDirty;

		public int Stride { get; private set; } = 1;

		public GraphicsBuffer Buffer { get; private set; }

		public void Ensure(int cells, int samples, int total, int revision, IReadOnlyList<int> ids)
		{
			if (cells == lastCells && samples == lastSamples && total == lastTotal && revision == lastRevision)
			{
				return;
			}
			lastCells = cells;
			lastSamples = samples;
			lastTotal = total;
			lastRevision = revision;
			byCell.Clear();
			Stride = 1;
			foreach (int id in ids)
			{
				if ((uint)id < (uint)total)
				{
					int key = id % cells;
					if (!byCell.TryGetValue(key, out var value))
					{
						byCell.Add(key, value = new List<int>());
					}
					value.Add(id);
					Stride = Mathf.Max(Stride, value.Count);
				}
			}
			overrides = new Vector2Int[cells * Stride];
			for (int i = 0; i < overrides.Length; i++)
			{
				overrides[i] = new Vector2Int(-1, -1);
			}
			foreach (KeyValuePair<int, List<int>> item in byCell)
			{
				int cellStrandCapacity = HayDomeRenderer.GetCellStrandCapacity(item.Key, cells, total);
				int num = Mathf.Min(samples, cellStrandCapacity);
				if (item.Value.Count > num)
				{
					throw new InvalidOperationException("Too few visual samples for this cell's rare pieces.");
				}
				occupied.Clear();
				foreach (int item2 in item.Value)
				{
					int num2 = item2 / cells;
					int num3 = Mathf.Clamp(Mathf.FloorToInt(((float)num2 + 0.5f) * (float)num / (float)cellStrandCapacity), 0, num - 1);
					if (HayDomeRenderer.ResolveStableSampledOrdinal(num3, num, cellStrandCapacity) == num2)
					{
						occupied[num3] = item2;
					}
				}
				foreach (int item3 in item.Value)
				{
					if (occupied.ContainsValue(item3))
					{
						continue;
					}
					int key2 = -1;
					int num4 = int.MaxValue;
					for (int j = 0; j < num; j++)
					{
						if (!occupied.ContainsKey(j))
						{
							int num5 = Math.Abs(HayDomeRenderer.ResolveStableSampledOrdinal(j, num, cellStrandCapacity) - item3 / cells);
							if (num5 < num4)
							{
								key2 = j;
								num4 = num5;
							}
						}
					}
					occupied.Add(key2, item3);
				}
				int num6 = item.Key * Stride;
				foreach (KeyValuePair<int, int> item4 in occupied)
				{
					overrides[num6++] = new Vector2Int(item4.Key, item4.Value);
				}
			}
			gpuDirty = true;
		}

		public int Resolve(int cell, int sample, int natural)
		{
			int i = cell * Stride;
			for (int num = i + Stride; i < num; i++)
			{
				if (overrides[i].x == sample)
				{
					return overrides[i].y;
				}
			}
			return natural;
		}

		public void Upload()
		{
			if (Buffer == null || Buffer.count != overrides.Length)
			{
				Buffer?.Dispose();
				Buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, overrides.Length, 8);
				gpuDirty = true;
			}
			if (gpuDirty)
			{
				Buffer.SetData(overrides);
				gpuDirty = false;
			}
		}

		public void Dispose()
		{
			Buffer?.Dispose();
			Buffer = null;
		}
	}
}
