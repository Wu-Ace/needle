using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class FactoryPowerPolicy
	{
		public enum LinkMode : byte
		{
			Legacy = 0,
			Multi = 1,
			Single = 2
		}

		public readonly struct Node
		{
			public readonly uint Id;

			public readonly Vector3 Position;

			public readonly bool Generator;

			public readonly LinkMode Mode;

			public readonly int Group;

			internal bool Legacy => Mode == LinkMode.Legacy;

			internal int Capacity
			{
				get
				{
					if (Mode != LinkMode.Single)
					{
						return int.MaxValue;
					}
					return 2;
				}
			}

			public Node(uint id, Vector3 position, bool generator)
				: this(id, position, generator, LinkMode.Legacy, 0)
			{
			}

			public Node(uint id, Vector3 position, bool generator, LinkMode mode, int group)
			{
				Id = id;
				Position = position;
				Generator = generator;
				Mode = ((!generator) ? mode : LinkMode.Legacy);
				Group = group;
			}
		}

		public sealed class Layout
		{
			private struct Entry
			{
				public Node Node;

				public int Source;
			}

			private struct Candidate
			{
				public float Distance;

				public int Index;
			}

			private sealed class ByGroupThenId : IComparer<Entry>
			{
				internal static readonly ByGroupThenId Instance = new ByGroupThenId();

				public int Compare(Entry a, Entry b)
				{
					if (a.Node.Group == b.Node.Group)
					{
						return a.Node.Id.CompareTo(b.Node.Id);
					}
					return a.Node.Group.CompareTo(b.Node.Group);
				}
			}

			private sealed class Nearest : IComparer<Candidate>
			{
				internal static readonly Nearest Instance = new Nearest();

				public int Compare(Candidate a, Candidate b)
				{
					if (a.Distance == b.Distance)
					{
						return a.Index.CompareTo(b.Index);
					}
					return a.Distance.CompareTo(b.Distance);
				}
			}

			private readonly List<Entry> entries = new List<Entry>();

			private readonly List<List<int>> links = new List<List<int>>();

			private readonly List<Candidate> candidates = new List<Candidate>();

			private readonly List<int> joined = new List<int>();

			private int[] sets = Array.Empty<int>();

			private int[] degrees = Array.Empty<int>();

			public const int MultiFanOut = 3;

			private readonly List<int> linkedNow = new List<int>();

			public int Count => entries.Count;

			public Node this[int index] => entries[index].Node;

			public int Source(int index)
			{
				return entries[index].Source;
			}

			public IReadOnlyList<int> Links(int index)
			{
				return links[index];
			}

			public void Build(IReadOnlyList<Node> nodes)
			{
				entries.Clear();
				for (int i = 0; i < nodes.Count; i++)
				{
					entries.Add(new Entry
					{
						Node = nodes[i],
						Source = i
					});
				}
				entries.Sort(ByGroupThenId.Instance);
				int count = entries.Count;
				if (sets.Length < count)
				{
					sets = new int[count];
					degrees = new int[count];
				}
				for (int j = 0; j < count; j++)
				{
					sets[j] = j;
					degrees[j] = 0;
					if (links.Count <= j)
					{
						links.Add(new List<int>());
					}
					else
					{
						links[j].Clear();
					}
				}
				for (int k = 0; k < count; k++)
				{
					Join(entries[k].Node, k, null);
				}
				for (int l = 0; l < count; l++)
				{
					links[l].Sort();
				}
			}

			public void Propose(Node node, List<int> into)
			{
				into.Clear();
				Join(node, -1, into);
			}

			private void Join(Node node, int index, List<int> proposal)
			{
				int num = ((index >= 0) ? index : entries.Count);
				joined.Clear();
				candidates.Clear();
				for (int i = 0; i < num; i++)
				{
					Node node2 = entries[i].Node;
					if ((node.Group != int.MinValue && node2.Group != node.Group) || (node2.Generator && node.Generator) || !InRange(node2.Position, node.Position))
					{
						continue;
					}
					if (node2.Legacy && node.Legacy)
					{
						if (index < 0)
						{
							joined.Add(Find(i));
						}
						Link(i, index, proposal);
					}
					else
					{
						candidates.Add(new Candidate
						{
							Distance = (node2.Position - node.Position).sqrMagnitude,
							Index = i
						});
					}
				}
				if (candidates.Count == 0)
				{
					return;
				}
				candidates.Sort(Nearest.Instance);
				if (index >= 0)
				{
					joined.Add(Find(index));
				}
				linkedNow.Clear();
				for (int j = 0; j < candidates.Count; j++)
				{
					int index2 = candidates[j].Index;
					if (degrees[index2] >= entries[index2].Node.Capacity)
					{
						continue;
					}
					int item = Find(index2);
					if (node.Mode == LinkMode.Single || !joined.Contains(item) || (linkedNow.Count < 3 && !CabledToAny(index2, linkedNow)))
					{
						Link(index2, index, proposal);
						joined.Add(item);
						linkedNow.Add(index2);
						if (node.Mode == LinkMode.Single)
						{
							break;
						}
					}
				}
			}

			private bool CabledToAny(int other, List<int> nodes)
			{
				List<int> list = links[other];
				for (int i = 0; i < nodes.Count; i++)
				{
					if (list.Contains(nodes[i]))
					{
						return true;
					}
				}
				return false;
			}

			private void Link(int other, int index, List<int> proposal)
			{
				if (index < 0)
				{
					proposal.Add(other);
					return;
				}
				links[other].Add(index);
				links[index].Add(other);
				degrees[other]++;
				degrees[index]++;
				int num = Find(other);
				int num2 = Find(index);
				if (num != num2)
				{
					sets[num] = num2;
				}
			}

			private int Find(int index)
			{
				while (sets[index] != index)
				{
					sets[index] = sets[sets[index]];
					index = sets[index];
				}
				return index;
			}
		}

		public const int HayPerMinute = 200;

		public const float Radius = 15f;

		public const int AnyGroup = int.MinValue;

		private static readonly Layout serverLayout = new Layout();

		private static readonly Queue<int> spread = new Queue<int>();

		public static int FuelCapacity(int level)
		{
			return 65535 * (1 + Mathf.Clamp(level, 0, 5));
		}

		public static bool CanAcceptFuel(int stored, int incoming, int level)
		{
			if (incoming > 0 && incoming <= FuelCapacity(level))
			{
				return Math.Max(0, stored) < FuelCapacity(level);
			}
			return false;
		}

		public static int FuelPerMinute(int level)
		{
			return Mathf.Clamp(level, 0, 5) switch
			{
				0 => 200, 
				1 => 150, 
				2 => 100, 
				3 => 50, 
				4 => 35, 
				_ => 25, 
			};
		}

		public static double LoadMultiplier(int connectedMachines)
		{
			return 1.0 + 0.25 * (double)Math.Max(0, connectedMachines - 1);
		}

		public static int LoadedFuelPerMinute(int level, int connectedMachines)
		{
			return (int)Math.Ceiling((double)FuelPerMinute(level) * LoadMultiplier(connectedMachines));
		}

		public static bool IsNode(HayTool tool)
		{
			if (tool != HayTool.Generator)
			{
				return tool == HayTool.PowerPole;
			}
			return true;
		}

		public static bool RequiresPower(HayTool tool)
		{
			if (tool == HayTool.Shredder)
			{
				return false;
			}
			if (!AutomationBalance.IsHarvester(tool) && (!FactoryCatalog.IsMachine(tool) || tool == HayTool.Splitter || tool == HayTool.LootLocker))
			{
				if (tool != HayTool.ConveyorDetector)
				{
					return tool == HayTool.IndustrialLight;
				}
				return true;
			}
			return true;
		}

		public static byte NormalizeLinkMode(int state)
		{
			return (byte)Mathf.Clamp(state, 0, 2);
		}

		public static LinkMode PlacedLinkMode(int requested)
		{
			if (requested != 2)
			{
				return LinkMode.Multi;
			}
			return LinkMode.Single;
		}

		public static LinkMode LinkModeOf(HayTool tool, byte machineState)
		{
			if (tool != HayTool.PowerPole)
			{
				return LinkMode.Legacy;
			}
			return (LinkMode)NormalizeLinkMode(machineState);
		}

		public static bool InRange(Vector3 a, Vector3 b)
		{
			return (a - b).sqrMagnitude <= 225f;
		}

		public static void Build(IReadOnlyList<Node> nodes, Dictionary<uint, uint> parents, Dictionary<uint, uint> roots)
		{
			parents.Clear();
			roots.Clear();
			Layout layout = serverLayout;
			layout.Build(nodes);
			spread.Clear();
			for (int i = 0; i < layout.Count; i++)
			{
				if (layout[i].Generator)
				{
					roots[layout[i].Id] = layout[i].Id;
					spread.Enqueue(i);
				}
			}
			while (spread.Count > 0)
			{
				int index = spread.Dequeue();
				Node node = layout[index];
				IReadOnlyList<int> readOnlyList = layout.Links(index);
				for (int j = 0; j < readOnlyList.Count; j++)
				{
					Node node2 = layout[readOnlyList[j]];
					if (!node2.Generator && !roots.ContainsKey(node2.Id))
					{
						parents[node2.Id] = node.Id;
						roots[node2.Id] = roots[node.Id];
						spread.Enqueue(readOnlyList[j]);
					}
				}
			}
		}
	}
}
