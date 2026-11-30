using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class DogGridPath
	{
		internal enum Status : byte
		{
			Idle = 0,
			Running = 1,
			Found = 2,
			Failed = 3
		}

		internal const float CellSize = 0.75f;

		internal const float MaximumStep = 0.55f;

		internal const float Margin = 10f;

		internal const int MaximumSpanCells = 160;

		internal const int MaximumExpansions = 4000;

		private static readonly int[] OffsetX = new int[8] { 1, -1, 0, 0, 1, 1, -1, -1 };

		private static readonly int[] OffsetZ = new int[8] { 0, 0, 1, -1, 1, -1, 1, -1 };

		private float[] gScore = Array.Empty<float>();

		private int[] cameFrom = Array.Empty<int>();

		private float[] ground = Array.Empty<float>();

		private byte[] state = Array.Empty<byte>();

		private byte[] closed = Array.Empty<byte>();

		private int[] visitStamp = Array.Empty<int>();

		private int stamp;

		private readonly List<(float f, int cell)> heap = new List<(float, int)>(256);

		private readonly List<Vector2> path = new List<Vector2>(32);

		private readonly List<int> cellPath = new List<int>(64);

		private Vector2 origin;

		private Vector2 goalPoint;

		private Vector2 startPoint;

		private int width;

		private int height;

		private int startCell;

		private int goalCell;

		private int expansions;

		internal Status State { get; private set; }

		internal IReadOnlyList<Vector2> Path => path;

		internal int Expansions => expansions;

		internal int Width => width;

		internal int Height => height;

		internal bool Begin(Vector2 start, Vector2 goal)
		{
			path.Clear();
			cellPath.Clear();
			heap.Clear();
			expansions = 0;
			startPoint = start;
			goalPoint = goal;
			Vector2 vector = Vector2.Min(start, goal) - Vector2.one * 10f;
			Vector2 vector2 = Vector2.Max(start, goal) + Vector2.one * 10f;
			width = Mathf.CeilToInt((vector2.x - vector.x) / 0.75f) + 1;
			height = Mathf.CeilToInt((vector2.y - vector.y) / 0.75f) + 1;
			if (!IsFinite(start) || !IsFinite(goal) || width > 160 || height > 160)
			{
				State = Status.Failed;
				return false;
			}
			origin = vector;
			int num = width * height;
			if (gScore.Length < num)
			{
				gScore = new float[num];
				cameFrom = new int[num];
				ground = new float[num];
				state = new byte[num];
				closed = new byte[num];
				visitStamp = new int[num];
			}
			stamp++;
			if (stamp == int.MaxValue)
			{
				stamp = 1;
				Array.Clear(visitStamp, 0, visitStamp.Length);
			}
			startCell = CellOf(start);
			goalCell = CellOf(goal);
			Touch(startCell);
			gScore[startCell] = 0f;
			Push(Heuristic(startCell), startCell);
			State = Status.Running;
			return true;
		}

		internal Status Step(int budget, Func<Vector2, float> groundAt)
		{
			if (State != Status.Running || groundAt == null)
			{
				return State;
			}
			for (int i = 0; i < budget; i++)
			{
				if (heap.Count == 0 || expansions >= 4000)
				{
					State = Status.Failed;
					return State;
				}
				int num = Pop();
				if (closed[num] == 1)
				{
					i--;
					continue;
				}
				closed[num] = 1;
				expansions++;
				if (num == goalCell)
				{
					BuildPath(groundAt);
					State = Status.Found;
					return State;
				}
				float num2 = Ground(num, groundAt);
				int num3 = num % width;
				int num4 = num / width;
				for (int j = 0; j < 8; j++)
				{
					int num5 = num3 + OffsetX[j];
					int num6 = num4 + OffsetZ[j];
					if (num5 < 0 || num6 < 0 || num5 >= width || num6 >= height)
					{
						continue;
					}
					int num7 = num6 * width + num5;
					Touch(num7);
					if (closed[num7] == 1)
					{
						continue;
					}
					float num8 = Ground(num7, groundAt);
					if (float.IsNaN(num8) || (float.IsFinite(num2) && Mathf.Abs(num8 - num2) > 0.55f))
					{
						continue;
					}
					if (j >= 4)
					{
						int cell = num4 * width + num5;
						int cell2 = num6 * width + num3;
						Touch(cell);
						Touch(cell2);
						if (float.IsNaN(Ground(cell, groundAt)) || float.IsNaN(Ground(cell2, groundAt)))
						{
							continue;
						}
					}
					float num9 = gScore[num] + ((j >= 4) ? 1.4142135f : 1f);
					if (!(num9 >= gScore[num7]))
					{
						gScore[num7] = num9;
						cameFrom[num7] = num;
						Push(num9 + Heuristic(num7), num7);
					}
				}
			}
			return State;
		}

		internal void Cancel()
		{
			State = Status.Idle;
			heap.Clear();
		}

		private void Touch(int cell)
		{
			if (visitStamp[cell] != stamp)
			{
				visitStamp[cell] = stamp;
				gScore[cell] = float.PositiveInfinity;
				cameFrom[cell] = -1;
				state[cell] = 0;
				closed[cell] = 0;
			}
		}

		private float Ground(int cell, Func<Vector2, float> groundAt)
		{
			if (state[cell] == 0)
			{
				float num = groundAt(Center(cell));
				if (float.IsNaN(num) && (cell == startCell || cell == goalCell))
				{
					num = float.PositiveInfinity;
				}
				ground[cell] = num;
				state[cell] = (byte)((!float.IsNaN(num)) ? 1 : 2);
			}
			if (state[cell] != 2)
			{
				return ground[cell];
			}
			return float.NaN;
		}

		private void BuildPath(Func<Vector2, float> groundAt)
		{
			cellPath.Clear();
			for (int num = goalCell; num >= 0; num = cameFrom[num])
			{
				cellPath.Add(num);
				if (num == startCell || cellPath.Count > width * height)
				{
					break;
				}
			}
			cellPath.Reverse();
			path.Clear();
			path.Add(startPoint);
			int num2 = 0;
			while (num2 < cellPath.Count - 1)
			{
				int num3 = num2 + 1;
				for (int num4 = cellPath.Count - 1; num4 > num2 + 1; num4--)
				{
					if (ClearLine(cellPath[num2], cellPath[num4], groundAt))
					{
						num3 = num4;
						break;
					}
				}
				path.Add((num3 == cellPath.Count - 1) ? goalPoint : Center(cellPath[num3]));
				num2 = num3;
			}
			if (path.Count == 1)
			{
				path.Add(goalPoint);
			}
		}

		private bool ClearLine(int from, int to, Func<Vector2, float> groundAt)
		{
			Vector2 a = Center(from);
			Vector2 b = Center(to);
			int num = Mathf.CeilToInt(Vector2.Distance(a, b) / 0.375f);
			float num2 = Ground(from, groundAt);
			for (int i = 1; i <= num; i++)
			{
				int num3 = CellOf(Vector2.Lerp(a, b, (float)i / (float)num));
				if (num3 < 0)
				{
					return false;
				}
				Touch(num3);
				float num4 = Ground(num3, groundAt);
				if (float.IsNaN(num4))
				{
					return false;
				}
				if (float.IsFinite(num4) && float.IsFinite(num2) && Mathf.Abs(num4 - num2) > 0.55f)
				{
					return false;
				}
				if (float.IsFinite(num4))
				{
					num2 = num4;
				}
			}
			return true;
		}

		private int CellOf(Vector2 point)
		{
			int num = Mathf.Clamp(Mathf.FloorToInt((point.x - origin.x) / 0.75f), 0, width - 1);
			return Mathf.Clamp(Mathf.FloorToInt((point.y - origin.y) / 0.75f), 0, height - 1) * width + num;
		}

		internal Vector2 Center(int cell)
		{
			return origin + new Vector2(((float)(cell % width) + 0.5f) * 0.75f, ((float)(cell / width) + 0.5f) * 0.75f);
		}

		private float Heuristic(int cell)
		{
			int a = Mathf.Abs(cell % width - goalCell % width);
			int b = Mathf.Abs(cell / width - goalCell / width);
			return (float)Mathf.Max(a, b) + 0.41421357f * (float)Mathf.Min(a, b);
		}

		private void Push(float f, int cell)
		{
			heap.Add((f, cell));
			int num = heap.Count - 1;
			while (num > 0)
			{
				int num2 = (num - 1) / 2;
				if (!(heap[num2].f <= heap[num].f))
				{
					List<(float f, int cell)> list = heap;
					int index = num2;
					List<(float, int)> list2 = heap;
					int index2 = num;
					(float, int) tuple = heap[num];
					(float, int) tuple2 = heap[num2];
					(float, int) tuple3 = (list[index] = tuple);
					tuple3 = (list2[index2] = tuple2);
					num = num2;
					continue;
				}
				break;
			}
		}

		private int Pop()
		{
			int item = heap[0].cell;
			int index = heap.Count - 1;
			heap[0] = heap[index];
			heap.RemoveAt(index);
			int num = 0;
			while (true)
			{
				int num2 = num * 2 + 1;
				int num3 = num2 + 1;
				int num4 = num;
				if (num2 < heap.Count && heap[num2].f < heap[num4].f)
				{
					num4 = num2;
				}
				if (num3 < heap.Count && heap[num3].f < heap[num4].f)
				{
					num4 = num3;
				}
				if (num4 == num)
				{
					break;
				}
				List<(float f, int cell)> list = heap;
				int index2 = num4;
				List<(float, int)> list2 = heap;
				int index3 = num;
				(float, int) tuple = heap[num];
				(float, int) tuple2 = heap[num4];
				(float, int) tuple3 = (list[index2] = tuple);
				tuple3 = (list2[index3] = tuple2);
				num = num4;
			}
			return item;
		}

		private static bool IsFinite(Vector2 value)
		{
			if (float.IsFinite(value.x))
			{
				return float.IsFinite(value.y);
			}
			return false;
		}
	}
}
