using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal sealed class ShopProgressionGraph
	{
		internal enum NodeKind
		{
			Item = 0,
			Upgrade = 1,
			MarketTool = 2
		}

		internal enum Band
		{
			Tools = 0,
			Crew = 1,
			Machines = 2
		}

		internal sealed class Node
		{
			public NodeKind Kind;

			public int Index;

			public HayTool Tool;

			public Band Band;

			public int Component;

			public int Depth;

			public Vector2 Position;

			public float TrunkX;

			public readonly List<int> Parents = new List<int>();

			public readonly List<int> Children = new List<int>();

			public string Key => Kind switch
			{
				NodeKind.Item => "Item:" + Tool, 
				NodeKind.MarketTool => "Market:" + Tool, 
				_ => "Upgrade:" + Index, 
			};
		}

		internal sealed class Edge
		{
			public int From;

			public int To;

			public int RequiredLevel;

			public HayTool CountGate = HayTool.None;
		}

		internal readonly struct Header
		{
			public readonly Band Band;

			public readonly float Y;

			public Header(Band band, float y)
			{
				Band = band;
				Y = y;
			}
		}

		internal struct Spacing
		{
			public Vector2 Node;

			public float ColumnGap;

			public float LaneGap;

			public float RowGap;

			public float Padding;

			public float HeaderHeight;

			public float BandGap;

			public float GroupGap;

			public float MinimumWidth;

			public int MaximumRows;
		}

		public readonly List<Node> Nodes = new List<Node>();

		public readonly List<Edge> Edges = new List<Edge>();

		public readonly List<Header> Headers = new List<Header>();

		public Vector2 Size;

		public Vector2 NodeSize;

		public static ShopProgressionGraph Build(Func<HayTool, bool> itemAvailable, Func<HayTool, bool> toolAllowed, int upgradeCategories, Func<int, bool> upgradeShown = null)
		{
			ShopProgressionGraph shopProgressionGraph = new ShopProgressionGraph();
			Dictionary<HayTool, int> dictionary = new Dictionary<HayTool, int>();
			List<Node> nodes = shopProgressionGraph.Nodes;
			for (int i = 0; i < FactoryCatalog.Items.Length; i++)
			{
				HayTool hayTool = FactoryCatalog.Items[i];
				if ((itemAvailable == null || itemAvailable(hayTool)) && !dictionary.ContainsKey(hayTool))
				{
					dictionary[hayTool] = nodes.Count;
					nodes.Add(new Node
					{
						Kind = NodeKind.Item,
						Index = i,
						Tool = hayTool
					});
				}
			}
			int count = nodes.Count;
			for (int j = 0; j < upgradeCategories; j++)
			{
				if (upgradeShown == null || upgradeShown(j))
				{
					nodes.Add(new Node
					{
						Kind = NodeKind.Upgrade,
						Index = j,
						Tool = FactoryProgression.UpgradeRequirement(j)
					});
				}
			}
			for (int k = count; k < nodes.Count && nodes[k].Kind == NodeKind.Upgrade; k++)
			{
				HayTool tool = nodes[k].Tool;
				if (tool != HayTool.None && !dictionary.ContainsKey(tool) && !FactoryCatalog.SoldHere(tool) && (toolAllowed == null || toolAllowed(tool)))
				{
					dictionary[tool] = nodes.Count;
					nodes.Add(new Node
					{
						Kind = NodeKind.MarketTool,
						Index = -1,
						Tool = tool
					});
				}
			}
			for (int l = 0; l < nodes.Count; l++)
			{
				Node node = nodes[l];
				if (node.Kind == NodeKind.Upgrade)
				{
					if (node.Tool != HayTool.None && dictionary.TryGetValue(node.Tool, out var value))
					{
						shopProgressionGraph.Link(value, l, 0, HayTool.None);
					}
					continue;
				}
				ulong num = FactoryProgression.Requirements(node.Tool);
				HayTool hayTool2 = FullGameEconomy.MachineCountGate(node.Tool);
				foreach (KeyValuePair<HayTool, int> item in dictionary)
				{
					if (item.Value != l && (num & FactoryProgression.Bit(item.Key)) != 0L)
					{
						shopProgressionGraph.Link(item.Value, l, 0, (item.Key == hayTool2) ? hayTool2 : HayTool.None);
					}
				}
				if (hayTool2 != HayTool.None && dictionary.TryGetValue(hayTool2, out var value2) && !shopProgressionGraph.HasLink(value2, l))
				{
					shopProgressionGraph.Link(value2, l, 0, hayTool2);
				}
				if (!FullGameEconomy.TryGetToolGate(node.Tool, out var requiredUpgrade, out var requiredLevel) || requiredUpgrade == HayTool.None)
				{
					continue;
				}
				for (int m = count; m < nodes.Count; m++)
				{
					if (nodes[m].Kind == NodeKind.Upgrade && StatUpgradeCatalog.CountsTowardGate(nodes[m].Index, requiredUpgrade))
					{
						shopProgressionGraph.Link(m, l, requiredLevel, HayTool.None);
					}
				}
			}
			return shopProgressionGraph;
		}

		private bool HasLink(int from, int to)
		{
			foreach (Edge edge in Edges)
			{
				if (edge.From == from && edge.To == to)
				{
					return true;
				}
			}
			return false;
		}

		private void Link(int from, int to, int level, HayTool countGate)
		{
			if (from != to && !HasLink(from, to))
			{
				Edges.Add(new Edge
				{
					From = from,
					To = to,
					RequiredLevel = level,
					CountGate = countGate
				});
				Nodes[from].Children.Add(to);
				Nodes[to].Parents.Add(from);
			}
		}

		public void Layout(Spacing spacing)
		{
			NodeSize = spacing.Node;
			Headers.Clear();
			float padding = spacing.Padding;
			int count = Nodes.Count;
			if (count == 0)
			{
				Size = new Vector2(Mathf.Max(spacing.MinimumWidth, padding * 2f), padding * 2f);
				return;
			}
			AssignDepths();
			int num = AssignComponents();
			Vector2[] array = new Vector2[num];
			List<int>[] members = new List<int>[num];
			for (int i = 0; i < num; i++)
			{
				members[i] = new List<int>();
			}
			for (int j = 0; j < count; j++)
			{
				members[Nodes[j].Component].Add(j);
			}
			for (int k = 0; k < num; k++)
			{
				array[k] = LayoutComponent(members[k], spacing);
			}
			for (int l = 0; l < num; l++)
			{
				Band band = Band.Machines;
				foreach (int item in members[l])
				{
					if (Nodes[item].Kind == NodeKind.MarketTool)
					{
						band = Band.Tools;
					}
				}
				if (band != Band.Tools && members[l].Count == 1 && Nodes[members[l][0]].Kind == NodeKind.Upgrade && Nodes[members[l][0]].Tool == HayTool.None)
				{
					band = Band.Crew;
				}
				foreach (int item2 in members[l])
				{
					Nodes[item2].Band = band;
				}
			}
			float num2 = spacing.MinimumWidth - padding * 2f;
			for (int m = 0; m < num; m++)
			{
				num2 = Mathf.Max(num2, array[m].x);
			}
			float num3 = padding;
			bool flag = true;
			Band[] array2 = new Band[3]
			{
				Band.Tools,
				Band.Crew,
				Band.Machines
			};
			foreach (Band band2 in array2)
			{
				List<int> list = new List<int>();
				for (int num4 = 0; num4 < num; num4++)
				{
					if (Nodes[members[num4][0]].Band == band2)
					{
						list.Add(num4);
					}
				}
				if (list.Count == 0)
				{
					continue;
				}
				list.Sort((int a, int b) =>
				{
					int num6 = members[b].Count.CompareTo(members[a].Count);
					return (num6 == 0) ? members[a][0].CompareTo(members[b][0]) : num6;
				});
				if (!flag)
				{
					num3 += spacing.BandGap;
				}
				flag = false;
				Headers.Add(new Header(band2, num3));
				num3 += spacing.HeaderHeight;
				List<Rect> list2 = new List<Rect>();
				float num5 = num3;
				foreach (int item3 in list)
				{
					List<Rect> list3 = GroupShapes(members[item3]);
					List<float> list4 = new List<float> { 0f };
					List<float> list5 = new List<float> { num3 - padding };
					foreach (Rect item4 in list2)
					{
						list4.Add(item4.xMax + spacing.GroupGap);
						list5.Add(item4.yMax + spacing.GroupGap);
					}
					Vector2 vector = new Vector2(0f, float.MaxValue);
					foreach (float item5 in list5)
					{
						foreach (float item6 in list4)
						{
							if (item6 + array[item3].x > num2 + 0.5f || item5 > vector.y || (item5 == vector.y && item6 >= vector.x))
							{
								continue;
							}
							Vector2 vector2 = new Vector2(item6, item5);
							bool flag2 = true;
							foreach (Rect item7 in list3)
							{
								Rect rect = new Rect(item7.position + vector2, item7.size);
								foreach (Rect item8 in list2)
								{
									if (Inflate(rect, spacing.GroupGap * 0.5f).Overlaps(Inflate(item8, spacing.GroupGap * 0.5f)))
									{
										flag2 = false;
										break;
									}
								}
								if (!flag2)
								{
									break;
								}
							}
							if (flag2)
							{
								vector = vector2;
							}
						}
					}
					Vector2 vector3 = new Vector2(padding + vector.x, padding + vector.y);
					foreach (int item9 in members[item3])
					{
						Nodes[item9].Position += vector3;
						Nodes[item9].TrunkX += vector3.x;
					}
					foreach (Rect item10 in list3)
					{
						list2.Add(new Rect(item10.position + vector, item10.size));
					}
					num5 = Mathf.Max(num5, padding + vector.y + array[item3].y);
				}
				num3 = num5;
			}
			Size = new Vector2(Mathf.Ceil(num2 + padding * 2f), Mathf.Ceil(num3 + padding));
		}

		private static Rect Inflate(Rect rect, float by)
		{
			return Rect.MinMaxRect(rect.xMin - by, rect.yMin - by, rect.xMax + by, rect.yMax + by);
		}

		private List<Rect> GroupShapes(List<int> members)
		{
			List<Rect> list = new List<Rect>();
			foreach (int member in members)
			{
				list.Add(new Rect(Nodes[member].Position, NodeSize));
			}
			foreach (Edge edge in Edges)
			{
				if (Nodes[edge.From].Component == Nodes[members[0]].Component)
				{
					Route(edge, out var from, out var trunkTop, out var trunkBottom, out var to);
					(Vector2, Vector2)[] array = new (Vector2, Vector2)[3]
					{
						(from, trunkTop),
						(trunkTop, trunkBottom),
						(trunkBottom, to)
					};
					for (int i = 0; i < array.Length; i++)
					{
						var (vector, vector2) = array[i];
						list.Add(Rect.MinMaxRect(Mathf.Min(vector.x, vector2.x), Mathf.Min(vector.y, vector2.y) - 2f, Mathf.Max(vector.x, vector2.x), Mathf.Max(vector.y, vector2.y) + 2f));
					}
				}
			}
			return list;
		}

		internal Rect BandBounds(Band band)
		{
			bool flag = false;
			Vector2 lhs = Vector2.zero;
			Vector2 lhs2 = Vector2.zero;
			foreach (Node node in Nodes)
			{
				if (node.Band == band)
				{
					Vector2 position = node.Position;
					Vector2 vector = node.Position + NodeSize;
					lhs = (flag ? Vector2.Min(lhs, position) : position);
					lhs2 = (flag ? Vector2.Max(lhs2, vector) : vector);
					flag = true;
				}
			}
			if (!flag)
			{
				return default;
			}
			return Rect.MinMaxRect(lhs.x, lhs.y, lhs2.x, lhs2.y);
		}

		private void AssignDepths()
		{
			int count = Nodes.Count;
			int[] array = new int[count];
			Queue<int> queue = new Queue<int>();
			for (int i = 0; i < count; i++)
			{
				Nodes[i].Depth = 0;
				array[i] = Nodes[i].Parents.Count;
				if (array[i] == 0)
				{
					queue.Enqueue(i);
				}
			}
			while (queue.Count > 0)
			{
				int index = queue.Dequeue();
				foreach (int child in Nodes[index].Children)
				{
					Nodes[child].Depth = Mathf.Max(Nodes[child].Depth, Nodes[index].Depth + 1);
					if (--array[child] == 0)
					{
						queue.Enqueue(child);
					}
				}
			}
			for (int j = 0; j < 4; j++)
			{
				foreach (Node node in Nodes)
				{
					if (node.Parents.Count > 0 || node.Children.Count == 0)
					{
						continue;
					}
					int num = int.MaxValue;
					foreach (int child2 in node.Children)
					{
						num = Mathf.Min(num, Nodes[child2].Depth);
					}
					node.Depth = Mathf.Max(node.Depth, num - 1);
				}
			}
		}

		private int AssignComponents()
		{
			int count = Nodes.Count;
			int[] parent = new int[count];
			for (int i = 0; i < count; i++)
			{
				parent[i] = i;
			}
			foreach (Edge edge in Edges)
			{
				int num = Find(edge.From);
				int num2 = Find(edge.To);
				if (num != num2)
				{
					parent[Mathf.Max(num, num2)] = Mathf.Min(num, num2);
				}
			}
			Dictionary<int, int> dictionary = new Dictionary<int, int>();
			for (int j = 0; j < count; j++)
			{
				int key = Find(j);
				if (!dictionary.TryGetValue(key, out var value))
				{
					value = (dictionary[key] = dictionary.Count);
				}
				Nodes[j].Component = value;
			}
			return dictionary.Count;
			int Find(int n)
			{
				while (parent[n] != n)
				{
					n = (parent[n] = parent[parent[n]]);
				}
				return n;
			}
		}

		private Vector2 LayoutComponent(List<int> members, Spacing spacing)
		{
			Vector2 node = spacing.Node;
			float num = node.y + spacing.RowGap;
			int num2 = int.MaxValue;
			int num3 = 0;
			foreach (int member in members)
			{
				num2 = Mathf.Min(num2, Nodes[member].Depth);
			}
			foreach (int member2 in members)
			{
				Nodes[member2].Depth -= num2;
				num3 = Mathf.Max(num3, Nodes[member2].Depth);
			}
			List<int>[] columns = new List<int>[num3 + 1];
			for (int i = 0; i <= num3; i++)
			{
				columns[i] = new List<int>();
			}
			Dictionary<int, float> order = new Dictionary<int, float>();
			HashSet<int> visited = new HashSet<int>();
			foreach (int member3 in members)
			{
				if (Nodes[member3].Parents.Count == 0)
				{
					Visit(member3);
				}
			}
			foreach (int member4 in members)
			{
				Visit(member4);
			}
			List<int>[] array = columns;
			foreach (List<int> list in array)
			{
				for (int k = 0; k < list.Count; k++)
				{
					order[list[k]] = k;
				}
			}
			for (int l = 0; l < 7; l++)
			{
				bool flag = l % 2 == 0;
				for (int m = 1; m <= num3; m++)
				{
					List<int> list2 = columns[flag ? m : (num3 - m)];
					Dictionary<int, float> key = new Dictionary<int, float>();
					foreach (int item in list2)
					{
						List<int> list3 = (flag ? Nodes[item].Parents : Nodes[item].Children);
						if (list3.Count == 0)
						{
							key[item] = order[item];
							continue;
						}
						float num4 = 0f;
						foreach (int item2 in list3)
						{
							num4 += order[item2];
						}
						key[item] = num4 / (float)list3.Count;
					}
					list2.Sort((int a, int b) =>
					{
						int num32 = key[a].CompareTo(key[b]);
						return (num32 == 0) ? order[a].CompareTo(order[b]) : num32;
					});
					for (int num5 = 0; num5 < list2.Count; num5++)
					{
						order[list2[num5]] = num5;
					}
				}
			}
			int[] array2 = new int[num3 + 1];
			float[] array3 = new float[num3 + 1];
			float[] array4 = new float[num3 + 2];
			int num6 = Mathf.Max(1, spacing.MaximumRows);
			float num7 = 0f;
			for (int num8 = 0; num8 <= num3; num8++)
			{
				num7 = Mathf.Max(num7, (float)(columns[num8].Count - 1) * ((columns[num8].Count > num6) ? (num * 0.5f) : num));
			}
			for (int num9 = 0; num9 <= num3; num9++)
			{
				array2[num9] = ((columns[num9].Count <= num6 || !((float)(columns[num9].Count - 1) * num > num7)) ? 1 : 2);
				array3[num9] = ((array2[num9] == 2) ? (num * 0.5f) : num);
				float num10 = (float)array2[num9] * node.x + (float)(array2[num9] - 1) * spacing.LaneGap;
				array4[num9 + 1] = array4[num9] + num10 + spacing.ColumnGap;
			}
			float num11 = 0f;
			for (int num12 = 0; num12 <= num3; num12++)
			{
				num11 = Mathf.Max(num11, (float)(columns[num12].Count - 1) * array3[num12]);
			}
			Dictionary<int, float> dictionary = new Dictionary<int, float>();
			for (int num13 = 0; num13 <= num3; num13++)
			{
				float num14 = (float)(columns[num13].Count - 1) * array3[num13];
				for (int num15 = 0; num15 < columns[num13].Count; num15++)
				{
					dictionary[columns[num13][num15]] = (float)num15 * array3[num13] + (num11 - num14) * 0.5f;
				}
			}
			for (int num16 = 0; num16 < 8; num16++)
			{
				bool flag2 = num16 % 2 == 0;
				bool flag3 = num16 >= 6;
				for (int num17 = 0; num17 <= num3; num17++)
				{
					int num18 = (flag2 ? num17 : (num3 - num17));
					List<int> list4 = columns[num18];
					float[] array5 = new float[list4.Count];
					for (int num19 = 0; num19 < list4.Count; num19++)
					{
						Node node2 = Nodes[list4[num19]];
						float num20 = 0f;
						int num21 = 0;
						if (flag3 | flag2)
						{
							foreach (int parent in node2.Parents)
							{
								num20 += dictionary[parent];
								num21++;
							}
						}
						if (flag3 || !flag2)
						{
							foreach (int child in node2.Children)
							{
								num20 += dictionary[child];
								num21++;
							}
						}
						array5[num19] = ((num21 > 0) ? (num20 / (float)num21) : dictionary[list4[num19]]) - (float)num19 * array3[num18];
					}
					float[] array6 = Isotonic(array5);
					for (int num22 = 0; num22 < list4.Count; num22++)
					{
						dictionary[list4[num22]] = array6[num22] + (float)num22 * array3[num18];
					}
				}
			}
			float num23 = float.MaxValue;
			float num24 = float.MinValue;
			foreach (int member5 in members)
			{
				num23 = Mathf.Min(num23, dictionary[member5]);
				num24 = Mathf.Max(num24, dictionary[member5]);
			}
			for (int num25 = 0; num25 <= num3; num25++)
			{
				for (int num26 = 0; num26 < columns[num25].Count; num26++)
				{
					int num27 = columns[num25][num26];
					int num28 = ((array2[num25] == 2) ? (num26 % 2) : 0);
					Nodes[num27].Position = new Vector2(array4[num25] + (float)num28 * (node.x + spacing.LaneGap), Mathf.Round(dictionary[num27] - num23));
				}
			}
			for (int num29 = 0; num29 <= num3; num29++)
			{
				List<int> list5 = columns[num29].FindAll((int n) => Nodes[n].Children.Count > 0);
				list5.Sort((int a, int b) => Nodes[a].Position.y.CompareTo(Nodes[b].Position.y));
				float num30 = array4[num29 + 1] - spacing.ColumnGap;
				for (int num31 = 0; num31 < list5.Count; num31++)
				{
					Nodes[list5[num31]].TrunkX = Mathf.Round(num30 + spacing.ColumnGap * (float)(num31 + 1) / (float)(list5.Count + 1));
				}
			}
			return new Vector2(array4[num3 + 1] - spacing.ColumnGap, num24 - num23 + node.y);
			void Visit(int n)
			{
				if (!visited.Add(n))
				{
					return;
				}
				columns[Nodes[n].Depth].Add(n);
				List<int> list6 = new List<int>(Nodes[n].Children);
				list6.Sort();
				foreach (int item3 in list6)
				{
					Visit(item3);
				}
			}
		}

		private static float[] Isotonic(float[] values)
		{
			int num = values.Length;
			float[] array = new float[num];
			int[] array2 = new int[num];
			int num2 = 0;
			for (int i = 0; i < num; i++)
			{
				array[num2] = values[i];
				array2[num2] = 1;
				num2++;
				while (num2 > 1 && array[num2 - 2] / (float)array2[num2 - 2] > array[num2 - 1] / (float)array2[num2 - 1])
				{
					array[num2 - 2] += array[num2 - 1];
					array2[num2 - 2] += array2[num2 - 1];
					num2--;
				}
			}
			float[] array3 = new float[num];
			int j = 0;
			int num3 = 0;
			for (; j < num2; j++)
			{
				for (int k = 0; k < array2[j]; k++)
				{
					array3[num3++] = array[j] / (float)array2[j];
				}
			}
			return array3;
		}

		internal int IndexOf(string key)
		{
			for (int i = 0; i < Nodes.Count; i++)
			{
				if (Nodes[i].Key == key)
				{
					return i;
				}
			}
			return -1;
		}

		internal Edge FindEdge(string from, string to)
		{
			int num = IndexOf(from);
			int num2 = IndexOf(to);
			foreach (Edge edge in Edges)
			{
				if (edge.From == num && edge.To == num2)
				{
					return edge;
				}
			}
			return null;
		}

		internal bool HasEdge(string from, string to)
		{
			return FindEdge(from, to) != null;
		}

		internal int RequiredLevel(string from, string to)
		{
			return FindEdge(from, to)?.RequiredLevel ?? (-1);
		}

		internal void Route(Edge edge, out Vector2 from, out Vector2 trunkTop, out Vector2 trunkBottom, out Vector2 to)
		{
			Node node = Nodes[edge.From];
			Node node2 = Nodes[edge.To];
			from = node.Position + new Vector2(NodeSize.x, NodeSize.y * 0.5f);
			to = node2.Position + new Vector2(0f, NodeSize.y * 0.5f);
			trunkTop = new Vector2(node.TrunkX, from.y);
			trunkBottom = new Vector2(node.TrunkX, to.y);
		}

		internal string LayoutProblem()
		{
			foreach (Edge edge in Edges)
			{
				Route(edge, out var from, out var trunkTop, out var trunkBottom, out var to);
				if (!(from.x < trunkTop.x) || !(trunkTop.x < to.x))
				{
					return Nodes[edge.From].Key + " has no trunk before " + Nodes[edge.To].Key;
				}
				(Vector2, Vector2)[] array = new (Vector2, Vector2)[3]
				{
					(from, trunkTop),
					(trunkTop, trunkBottom),
					(trunkBottom, to)
				};
				for (int i = 0; i < Nodes.Count; i++)
				{
					if (i == edge.From || i == edge.To)
					{
						continue;
					}
					Rect rect = new Rect(Nodes[i].Position - Vector2.one * 3f, NodeSize + Vector2.one * 3f * 2f);
					(Vector2, Vector2)[] array2 = array;
					for (int j = 0; j < array2.Length; j++)
					{
						var (vector, vector2) = array2[j];
						if (rect.Overlaps(Rect.MinMaxRect(Mathf.Min(vector.x, vector2.x), Mathf.Min(vector.y, vector2.y), Mathf.Max(vector.x, vector2.x), Mathf.Max(vector.y, vector2.y))))
						{
							return "The line " + Nodes[edge.From].Key + " -> " + Nodes[edge.To].Key + " passes under " + Nodes[i].Key;
						}
					}
				}
			}
			for (int k = 0; k < Nodes.Count; k++)
			{
				Rect rect2 = new Rect(Nodes[k].Position, NodeSize);
				if (rect2.xMin < 0f || rect2.yMin < 0f || rect2.xMax > Size.x + 0.5f || rect2.yMax > Size.y + 0.5f)
				{
					return Nodes[k].Key + " is outside the tree";
				}
				for (int l = k + 1; l < Nodes.Count; l++)
				{
					if (rect2.Overlaps(new Rect(Nodes[l].Position, NodeSize)))
					{
						return Nodes[k].Key + " overlaps " + Nodes[l].Key;
					}
				}
			}
			foreach (Edge edge2 in Edges)
			{
				if (Nodes[edge2.From].Position.x + NodeSize.x >= Nodes[edge2.To].Position.x)
				{
					return Nodes[edge2.From].Key + " is not left of " + Nodes[edge2.To].Key;
				}
			}
			return null;
		}
	}
}
