using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class DroneExitPath
	{
		private struct Node
		{
			public Vector3Int Cell;

			public int Parent;

			public float Cost;

			public float Score;
		}

		private const float StepSize = 1.25f;

		private const int MaximumNodes = 1536;

		private static readonly Vector3Int[] Steps = new Vector3Int[10]
		{
			new Vector3Int(1, 0, 0),
			new Vector3Int(-1, 0, 0),
			new Vector3Int(0, 0, 1),
			new Vector3Int(0, 0, -1),
			new Vector3Int(1, 0, 1),
			new Vector3Int(1, 0, -1),
			new Vector3Int(-1, 0, 1),
			new Vector3Int(-1, 0, -1),
			new Vector3Int(0, 1, 0),
			new Vector3Int(0, -1, 0)
		};

		private readonly List<Node> nodes = new List<Node>();

		private readonly List<int> open = new List<int>();

		private readonly HashSet<Vector3Int> reached = new HashSet<Vector3Int>();

		private readonly List<Vector3> path = new List<Vector3>();

		private readonly Vector3 origin;

		private readonly Vector3 outwardGoal;

		private readonly float skyHeight;

		private readonly float maxDistance;

		private int expanding = -1;

		private int neighbor = -1;

		private int cursor = 1;

		public bool Complete { get; private set; }

		public bool Found
		{
			get
			{
				if (Complete)
				{
					return path.Count > 1;
				}
				return false;
			}
		}

		public Vector3 Origin => origin;

		public IReadOnlyList<Vector3> Points => path;

		public DroneExitPath(Vector3 from, Vector3 center, float radius, float flightHeight)
			: this(from, center, radius, flightHeight, float.PositiveInfinity)
		{
		}

		public DroneExitPath(Vector3 from, Vector3 center, float radius, float flightHeight, float ceiling)
		{
			origin = from;
			skyHeight = Mathf.Min(Mathf.Max(from.y + 1f, flightHeight), Mathf.Max(from.y, ceiling));
			maxDistance = Mathf.Max(12f, radius * 2f + 8f);
			Vector3 vector = Vector3.ProjectOnPlane(from - center, Vector3.up).normalized;
			if (vector.sqrMagnitude < 0.01f)
			{
				vector = Vector3.forward;
			}
			outwardGoal = center + vector * (radius + 3f);
			outwardGoal.y = from.y;
			nodes.Add(new Node
			{
				Cell = Vector3Int.zero,
				Parent = -1
			});
			open.Add(0);
			reached.Add(Vector3Int.zero);
		}

		public void Advance(Func<Vector3, Vector3, bool> clear, int probeBudget)
		{
			while (!Complete && probeBudget > 0)
			{
				if (expanding < 0)
				{
					if (open.Count == 0)
					{
						Complete = true;
						break;
					}
					int index = 0;
					for (int i = 1; i < open.Count; i++)
					{
						if (nodes[open[i]].Score < nodes[open[index]].Score)
						{
							index = i;
						}
					}
					expanding = open[index];
					open.RemoveAt(index);
					neighbor = -1;
				}
				Node node = nodes[expanding];
				Vector3 vector = World(node.Cell);
				if (neighbor < 0)
				{
					neighbor = 0;
					probeBudget--;
					Vector3 vector2 = new Vector3(vector.x, skyHeight, vector.z);
					if (!clear(vector, vector2))
					{
						continue;
					}
					for (int parent = expanding; parent >= 0; parent = nodes[parent].Parent)
					{
						path.Add(World(nodes[parent].Cell));
					}
					path.Reverse();
					path.Add(vector2);
					for (int num = path.Count - 2; num > 0; num--)
					{
						if (Vector3.Dot((path[num] - path[num - 1]).normalized, (path[num + 1] - path[num]).normalized) > 0.999f)
						{
							path.RemoveAt(num);
						}
					}
					Complete = true;
					break;
				}
				if (neighbor >= Steps.Length)
				{
					expanding = -1;
					continue;
				}
				Vector3Int vector3Int = node.Cell + Steps[neighbor++];
				if (reached.Contains(vector3Int))
				{
					continue;
				}
				Vector3 vector3 = World(vector3Int);
				if (Vector3.ProjectOnPlane(vector3 - origin, Vector3.up).sqrMagnitude > maxDistance * maxDistance || vector3.y < origin.y - 6f || vector3.y > skyHeight)
				{
					continue;
				}
				probeBudget--;
				if (clear(vector, vector3))
				{
					if (nodes.Count >= 1536)
					{
						Complete = true;
						break;
					}
					float num2 = node.Cost + Vector3.Distance(vector, vector3);
					reached.Add(vector3Int);
					open.Add(nodes.Count);
					nodes.Add(new Node
					{
						Cell = vector3Int,
						Parent = expanding,
						Cost = num2,
						Score = num2 + Vector3.ProjectOnPlane(vector3 - outwardGoal, Vector3.up).magnitude
					});
				}
			}
		}

		public bool TryNext(Vector3 current, out Vector3 next)
		{
			while (cursor < path.Count && Vector3.SqrMagnitude(path[cursor] - current) < 0.04f)
			{
				cursor++;
			}
			next = ((cursor < path.Count) ? path[cursor] : current);
			if (Found)
			{
				return cursor < path.Count;
			}
			return false;
		}

		private Vector3 World(Vector3Int cell)
		{
			return origin + (Vector3)cell * 1.25f;
		}
	}
}
