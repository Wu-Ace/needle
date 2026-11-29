using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal sealed class TornadoHuntRoute
	{
		private struct OpenNode
		{
			internal int Index;

			internal float Score;
		}

		private readonly Vector3 center;

		private readonly float radius;

		private readonly float spacing;

		private readonly int width;

		private readonly Vector3[] obstacles;

		private readonly float[] obstacleRadii;

		private readonly bool[] walkable;

		private readonly bool[] closed;

		private readonly float[] cost;

		private readonly int[] parent;

		private readonly List<OpenNode> open = new List<OpenNode>(512);

		private readonly List<Vector3> reverse = new List<Vector3>(128);

		internal TornadoHuntRoute(Vector3 center, float radius, IReadOnlyList<Vector3> obstacles, IReadOnlyList<float> radii)
		{
			this.center = center;
			this.radius = Mathf.Max(12f, radius);
			width = Mathf.Clamp(Mathf.CeilToInt(this.radius * 2f / 4f) + 1, 9, 129);
			spacing = this.radius * 2f / (float)(width - 1);
			this.obstacles = new Vector3[obstacles.Count];
			obstacleRadii = new float[obstacles.Count];
			for (int i = 0; i < obstacles.Count; i++)
			{
				this.obstacles[i] = obstacles[i];
				obstacleRadii[i] = radii[i] + 1f;
			}
			int num = width * width;
			walkable = new bool[num];
			closed = new bool[num];
			cost = new float[num];
			parent = new int[num];
			for (int j = 0; j < num; j++)
			{
				walkable[j] = IsWalkable(Point(j));
			}
		}

		private static float PlanarSquared(Vector3 delta)
		{
			return delta.x * delta.x + delta.z * delta.z;
		}

		private Vector3 Point(int i)
		{
			return new Vector3(center.x - radius + (float)(i % width) * spacing, center.y, center.z - radius + (float)(i / width) * spacing);
		}

		internal bool IsWalkable(Vector3 point)
		{
			if (PlanarSquared(point - center) > radius * radius)
			{
				return false;
			}
			for (int i = 0; i < obstacles.Length; i++)
			{
				if (PlanarSquared(point - obstacles[i]) < obstacleRadii[i] * obstacleRadii[i])
				{
					return false;
				}
			}
			return true;
		}

		internal bool IsSegmentClear(Vector3 start, Vector3 end)
		{
			Vector3 vector = Vector3.ProjectOnPlane(end - start, Vector3.up);
			float sqrMagnitude = vector.sqrMagnitude;
			for (int i = 0; i < obstacles.Length; i++)
			{
				Vector3 lhs = Vector3.ProjectOnPlane(obstacles[i] - start, Vector3.up);
				float num = ((sqrMagnitude > 0.0001f) ? Mathf.Clamp01(Vector3.Dot(lhs, vector) / sqrMagnitude) : 0f);
				if (PlanarSquared(start + vector * num - obstacles[i]) < obstacleRadii[i] * obstacleRadii[i] - 0.001f)
				{
					return false;
				}
			}
			return true;
		}

		private int NearestNode(Vector3 point, Vector3 approach, bool preferVisible)
		{
			int result = -1;
			float num = float.PositiveInfinity;
			for (int i = 0; i < walkable.Length; i++)
			{
				if (walkable[i])
				{
					Vector3 vector = Point(i);
					float num2 = PlanarSquared(vector - point) + PlanarSquared(vector - approach) * 0.015f;
					if (!(num2 >= num) && (!preferVisible || IsSegmentClear(point, vector)))
					{
						result = i;
						num = num2;
					}
				}
			}
			return result;
		}

		internal bool Build(Vector3 start, Vector3 goal, List<Vector3> path)
		{
			path.Clear();
			open.Clear();
			reverse.Clear();
			if (IsWalkable(goal) && IsSegmentClear(start, goal))
			{
				path.Add(goal);
				return true;
			}
			int num = NearestNode(start, start, preferVisible: true);
			if (num < 0)
			{
				num = NearestNode(start, start, preferVisible: false);
			}
			int num2 = NearestNode(goal, start, preferVisible: false);
			if (num < 0 || num2 < 0)
			{
				return false;
			}
			for (int i = 0; i < cost.Length; i++)
			{
				cost[i] = float.PositiveInfinity;
				parent[i] = -1;
				closed[i] = false;
			}
			cost[num] = 0f;
			Push(num, 0f);
			Vector3 vector = Point(num2);
			while (open.Count > 0)
			{
				int num3 = Pop();
				if (closed[num3])
				{
					continue;
				}
				if (num3 == num2)
				{
					break;
				}
				closed[num3] = true;
				int num4 = num3 % width;
				int num5 = num3 / width;
				for (int j = -1; j <= 1; j++)
				{
					for (int k = -1; k <= 1; k++)
					{
						if ((k == 0 && j == 0) || num4 + k < 0 || num4 + k >= width || num5 + j < 0 || num5 + j >= width)
						{
							continue;
						}
						int num6 = num3 + k + j * width;
						if (walkable[num6] && !closed[num6])
						{
							float num7 = cost[num3] + spacing * ((k != 0 && j != 0) ? 1.414214f : 1f);
							if (!(num7 >= cost[num6]) && IsSegmentClear(Point(num3), Point(num6)))
							{
								cost[num6] = num7;
								parent[num6] = num3;
								Push(num6, num7 + Mathf.Sqrt(PlanarSquared(Point(num6) - vector)));
							}
						}
					}
				}
			}
			if (num != num2 && parent[num2] < 0)
			{
				return false;
			}
			if (IsWalkable(goal) && IsSegmentClear(vector, goal))
			{
				reverse.Add(goal);
			}
			for (int num8 = num2; num8 >= 0; num8 = parent[num8])
			{
				reverse.Add(Point(num8));
				if (num8 == num)
				{
					break;
				}
			}
			Vector3 vector2 = start;
			int num9 = reverse.Count - 1;
			while (num9 >= 0)
			{
				int num10 = num9;
				for (int l = 0; l <= num9; l++)
				{
					if (IsSegmentClear(vector2, reverse[l]))
					{
						num10 = l;
						break;
					}
				}
				vector2 = reverse[num10];
				path.Add(vector2);
				num9 = num10 - 1;
			}
			return path.Count > 0;
		}

		internal bool BuildReposition(Vector3 start, Vector3 focus, Vector3 heading, float side, List<Vector3> path)
		{
			Vector3 vector = Vector3.ProjectOnPlane(start - focus, Vector3.up);
			if (vector.sqrMagnitude < 1f)
			{
				vector = -heading;
			}
			if (vector.sqrMagnitude < 0.01f)
			{
				vector = Vector3.forward;
			}
			float num = Mathf.Clamp(vector.magnitude, 20f, 30f);
			vector.Normalize();
			for (int i = 0; i < 8; i++)
			{
				float y = (55f + (float)(i / 2) * 30f) * side * ((i % 2 == 0) ? 1f : (-1f));
				Vector3 goal = focus + Quaternion.Euler(0f, y, 0f) * vector * num;
				if (Build(start, goal, path) && PlanarSquared(path[path.Count - 1] - start) >= 144f)
				{
					return true;
				}
			}
			path.Clear();
			return false;
		}

		private void Push(int index, float score)
		{
			OpenNode openNode = new OpenNode
			{
				Index = index,
				Score = score
			};
			int num = open.Count;
			open.Add(openNode);
			while (num > 0)
			{
				int num2 = (num - 1) / 2;
				if (open[num2].Score <= score)
				{
					break;
				}
				open[num] = open[num2];
				num = num2;
			}
			open[num] = openNode;
		}

		private int Pop()
		{
			int index = open[0].Index;
			OpenNode value = open[open.Count - 1];
			open.RemoveAt(open.Count - 1);
			if (open.Count == 0)
			{
				return index;
			}
			int num = 0;
			while (num * 2 + 1 < open.Count)
			{
				int num2 = num * 2 + 1;
				if (num2 + 1 < open.Count && open[num2 + 1].Score < open[num2].Score)
				{
					num2++;
				}
				if (open[num2].Score >= value.Score)
				{
					break;
				}
				open[num] = open[num2];
				num = num2;
			}
			open[num] = value;
			return index;
		}
	}
}
