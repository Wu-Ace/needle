using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class WaterNetwork
	{
		public readonly struct Socket
		{
			public readonly Vector3 Position;

			public readonly Vector3 Direction;

			public Socket(Vector3 position, Vector3 direction)
			{
				Position = position;
				Direction = direction;
			}
		}

		public readonly struct Piece
		{
			public readonly uint Id;

			public readonly HayTool Tool;

			public readonly Pose Pose;

			public readonly Socket[] Sockets;

			public Piece(uint id, HayTool tool, Pose pose)
				: this(id, tool, pose, null)
			{
			}

			public Piece(uint id, HayTool tool, Pose pose, Socket[] sockets)
			{
				Id = id;
				Tool = tool;
				Pose = pose;
				Sockets = sockets;
			}
		}

		public const float Axis = 0.35f;

		public const float ComposterInletHeight = 1.35f;

		public const float HorizontalLength = 2f;

		public const float VerticalLength = 1f;

		public const float HubArm = 0.35f;

		public const float HubRiser = 0.5f;

		public const float SnapTolerance = 0.08f;

		public const float SnapReach = 2.2f;

		public static bool IsPipe(HayTool tool)
		{
			if (tool != HayTool.HorizontalPipe && tool != HayTool.VerticalPipe)
			{
				return tool == HayTool.PipeJunction;
			}
			return true;
		}

		public static bool IsNode(HayTool tool)
		{
			if (!IsPipe(tool))
			{
				if (tool != HayTool.WaterPump && tool != HayTool.Composter && tool != HayTool.HayMixer && tool != HayTool.FlexiblePipe && tool != HayTool.OilPump)
				{
					return tool == HayTool.Sprinkler;
				}
				return true;
			}
			return true;
		}

		public static bool IsPipeEnd(HayTool tool)
		{
			if (!IsPipe(tool))
			{
				return tool == HayTool.FlexiblePipe;
			}
			return true;
		}

		public static void LocalSockets(HayTool tool, List<Socket> sockets)
		{
			sockets.Clear();
			switch (tool)
			{
			case HayTool.HorizontalPipe:
				sockets.Add(new Socket(new Vector3(0f, 0.35f, -1f), Vector3.back));
				sockets.Add(new Socket(new Vector3(0f, 0.35f, 1f), Vector3.forward));
				break;
			case HayTool.VerticalPipe:
				sockets.Add(new Socket(Vector3.zero, Vector3.down));
				sockets.Add(new Socket(new Vector3(0f, 1f, 0f), Vector3.up));
				break;
			case HayTool.PipeJunction:
				sockets.Add(new Socket(new Vector3(0.35f, 0.35f, 0f), Vector3.right));
				sockets.Add(new Socket(new Vector3(-0.35f, 0.35f, 0f), Vector3.left));
				sockets.Add(new Socket(new Vector3(0f, 0.35f, 0.35f), Vector3.forward));
				sockets.Add(new Socket(new Vector3(0f, 0.35f, -0.35f), Vector3.back));
				sockets.Add(new Socket(new Vector3(0f, 0.85f, 0f), Vector3.up));
				sockets.Add(new Socket(new Vector3(0f, -0.15f, 0f), Vector3.down));
				break;
			case HayTool.WaterPump:
				sockets.Add(new Socket(new Vector3(0f, 0.35f, 0.95f), Vector3.forward));
				break;
			case HayTool.Composter:
			case HayTool.HayMixer:
				sockets.Add(new Socket(new Vector3(1.4f, 1.35f, 0f), Vector3.right));
				break;
			case HayTool.OilPump:
				sockets.Add(new Socket(new Vector3(0f, 0.35f, 1.6f), Vector3.forward));
				break;
			case HayTool.Sprinkler:
				sockets.Add(new Socket(Vector3.zero, Vector3.down));
				break;
			case HayTool.HayMolder:
			case HayTool.FlexiblePipe:
			case HayTool.LootLocker:
			case HayTool.Dice:
				break;
			}
		}

		public static void WorldSockets(Piece piece, List<Socket> local, List<Socket> world)
		{
			if (piece.Sockets != null)
			{
				local.Clear();
				local.AddRange(piece.Sockets);
			}
			else
			{
				LocalSockets(piece.Tool, local);
			}
			world.Clear();
			foreach (Socket item in local)
			{
				world.Add(new Socket(piece.Pose.position + piece.Pose.rotation * item.Position, piece.Pose.rotation * item.Direction));
			}
		}

		public static bool Joins(Socket a, Socket b)
		{
			if ((a.Position - b.Position).sqrMagnitude <= 0.0064f)
			{
				return Vector3.Dot(a.Direction, b.Direction) < -0.9f;
			}
			return false;
		}

		private static Vector3Int Cell(Vector3 p)
		{
			return new Vector3Int(Mathf.FloorToInt(p.x / 0.5f), Mathf.FloorToInt(p.y / 0.5f), Mathf.FloorToInt(p.z / 0.5f));
		}

		public static void Links(IReadOnlyList<Piece> pieces, List<(int a, int b)> links)
		{
			links.Clear();
			Dictionary<Vector3Int, List<(int, Socket)>> dictionary = new Dictionary<Vector3Int, List<(int, Socket)>>();
			List<Socket> local = new List<Socket>();
			List<Socket> list = new List<Socket>();
			for (int i = 0; i < pieces.Count; i++)
			{
				WorldSockets(pieces[i], local, list);
				foreach (Socket item in list)
				{
					Vector3Int vector3Int = Cell(item.Position);
					for (int j = -1; j <= 1; j++)
					{
						for (int k = -1; k <= 1; k++)
						{
							for (int l = -1; l <= 1; l++)
							{
								if (!dictionary.TryGetValue(vector3Int + new Vector3Int(j, k, l), out var value))
								{
									continue;
								}
								foreach (var item2 in value)
								{
									if (item2.Item1 != i && Joins(item, item2.Item2))
									{
										links.Add((item2.Item1, i));
									}
								}
							}
						}
					}
					if (!dictionary.TryGetValue(vector3Int, out var value2))
					{
						value2 = (dictionary[vector3Int] = new List<(int, Socket)>());
					}
					value2.Add((i, item));
				}
			}
		}

		public static bool[] Watered(IReadOnlyList<Piece> pieces, Func<int, bool> source)
		{
			int[] array = Components(pieces);
			HashSet<int> hashSet = new HashSet<int>();
			for (int i = 0; i < pieces.Count; i++)
			{
				if (source(i))
				{
					hashSet.Add(array[i]);
				}
			}
			bool[] array2 = new bool[pieces.Count];
			for (int j = 0; j < pieces.Count; j++)
			{
				array2[j] = hashSet.Contains(array[j]);
			}
			return array2;
		}

		public static int[] Components(IReadOnlyList<Piece> pieces)
		{
			int[] parent = new int[pieces.Count];
			for (int i = 0; i < parent.Length; i++)
			{
				parent[i] = i;
			}
			List<(int, int)> list = new List<(int, int)>();
			Links(pieces, list);
			foreach (var item3 in list)
			{
				int item = item3.Item1;
				int item2 = item3.Item2;
				int num = Find(item);
				int num2 = Find(item2);
				if (num != num2)
				{
					parent[num] = num2;
				}
			}
			int[] array = new int[pieces.Count];
			for (int j = 0; j < pieces.Count; j++)
			{
				array[j] = Find(j);
			}
			return array;
			int Find(int x)
			{
				while (parent[x] != x)
				{
					parent[x] = parent[parent[x]];
					x = parent[x];
				}
				return x;
			}
		}

		public static void FreeSockets(IReadOnlyList<Piece> pieces, List<(Socket socket, uint owner)> free)
		{
			free.Clear();
			List<(int, int)> list = new List<(int, int)>();
			Links(pieces, list);
			HashSet<int> hashSet = new HashSet<int>();
			foreach (var (item, item2) in list)
			{
				hashSet.Add(item);
				hashSet.Add(item2);
			}
			List<Socket> local = new List<Socket>();
			List<Socket> list2 = new List<Socket>();
			List<Socket> list3 = new List<Socket>();
			for (int i = 0; i < pieces.Count; i++)
			{
				WorldSockets(pieces[i], local, list2);
				foreach (Socket item5 in list2)
				{
					bool flag = false;
					if (hashSet.Contains(i))
					{
						foreach (var item6 in list)
						{
							int item3 = item6.Item1;
							int item4 = item6.Item2;
							int num = ((item3 == i) ? item4 : ((item4 == i) ? item3 : (-1)));
							if (num < 0)
							{
								continue;
							}
							WorldSockets(pieces[num], local, list3);
							foreach (Socket item7 in list3)
							{
								if (Joins(item5, item7))
								{
									flag = true;
									break;
								}
							}
							if (flag)
							{
								break;
							}
						}
					}
					if (!flag)
					{
						free.Add((item5, pieces[i].Id));
					}
				}
			}
		}

		public static bool TrySnap(HayTool tool, Ray ray, IReadOnlyList<Piece> pieces, out Pose pose)
		{
			pose = default;
			if (!IsNode(tool))
			{
				return false;
			}
			uint pipe;
			if (tool == HayTool.Sprinkler)
			{
				return TrySnapAttachment(ray, pieces, out pose, out pipe);
			}
			bool flag = !IsPipe(tool);
			List<(int, int)> list = new List<(int, int)>();
			Links(pieces, list);
			List<Socket> local = new List<Socket>();
			List<Socket> list2 = new List<Socket>();
			List<Socket> list3 = new List<Socket>();
			List<Socket> list4 = new List<Socket>();
			foreach (var (index, index2) in list)
			{
				WorldSockets(pieces[index], local, list2);
				List<Socket> list5 = new List<Socket>(list2);
				WorldSockets(pieces[index2], local, list2);
				foreach (Socket item in list5)
				{
					foreach (Socket item2 in list2)
					{
						if (Joins(item, item2))
						{
							list4.Add(item);
							list4.Add(item2);
						}
					}
				}
			}
			LocalSockets(tool, list3);
			float num = 2.2f;
			bool result = false;
			foreach (Piece piece in pieces)
			{
				if (flag && !IsPipeEnd(piece.Tool))
				{
					continue;
				}
				WorldSockets(piece, local, list2);
				foreach (Socket item3 in list2)
				{
					bool flag2 = false;
					foreach (Socket item4 in list4)
					{
						if ((item4.Position - item3.Position).sqrMagnitude < 0.0001f && Vector3.Dot(item4.Direction, item3.Direction) > 0.99f)
						{
							flag2 = true;
							break;
						}
					}
					if (flag2)
					{
						continue;
					}
					float num2 = Vector3.Dot(item3.Position - ray.origin, ray.direction);
					if (num2 < 0f || num2 > 20f)
					{
						continue;
					}
					float num3 = Vector3.Distance(ray.GetPoint(num2), item3.Position);
					if (num3 >= num)
					{
						continue;
					}
					foreach (Socket item5 in list3)
					{
						bool flag3 = Mathf.Abs(item5.Direction.y) > 0.5f;
						if (flag3 != Mathf.Abs(item3.Direction.y) > 0.5f)
						{
							continue;
						}
						Quaternion quaternion;
						if (flag3)
						{
							if (Vector3.Dot(item5.Direction, item3.Direction) > -0.9f)
							{
								continue;
							}
							Vector3 vector = Vector3.ProjectOnPlane(piece.Pose.rotation * Vector3.forward, Vector3.up);
							quaternion = ((vector.sqrMagnitude > 0.0001f) ? Quaternion.LookRotation(vector.normalized, Vector3.up) : Quaternion.identity);
						}
						else
						{
							Vector3 toDirection = -new Vector3(item3.Direction.x, 0f, item3.Direction.z).normalized;
							quaternion = Quaternion.FromToRotation(item5.Direction, toDirection);
							if (Vector3.Dot(quaternion * Vector3.up, Vector3.up) < 0.99f)
							{
								quaternion = Quaternion.AngleAxis(180f, Vector3.up);
							}
						}
						pose = new Pose(item3.Position - quaternion * item5.Position, quaternion);
						num = num3;
						result = true;
						break;
					}
				}
			}
			return result;
		}

		public static bool TrySnapAttachment(Ray ray, IReadOnlyList<Piece> pieces, out Pose pose, out uint pipe)
		{
			pose = default;
			pipe = 0u;
			List<(int, int)> list = new List<(int, int)>();
			Links(pieces, list);
			List<Socket> local = new List<Socket>();
			List<Socket> list2 = new List<Socket>();
			List<Socket> list3 = new List<Socket>();
			List<Socket> list4 = new List<Socket>();
			foreach (var (index, index2) in list)
			{
				WorldSockets(pieces[index], local, list2);
				List<Socket> list5 = new List<Socket>(list2);
				WorldSockets(pieces[index2], local, list3);
				foreach (Socket item in list5)
				{
					foreach (Socket item2 in list3)
					{
						if (Joins(item, item2))
						{
							list4.Add(item);
							list4.Add(item2);
						}
					}
				}
			}
			float num = 2.2f;
			bool result = false;
			foreach (Piece piece in pieces)
			{
				if (!IsPipeEnd(piece.Tool))
				{
					continue;
				}
				WorldSockets(piece, local, list2);
				foreach (Socket item3 in list2)
				{
					if (!OilSprinklerPolicy.AcceptsPipeEnd(item3.Direction))
					{
						continue;
					}
					bool flag = false;
					foreach (Socket item4 in list4)
					{
						if ((item4.Position - item3.Position).sqrMagnitude < 0.0001f && Vector3.Dot(item4.Direction, item3.Direction) > 0.99f)
						{
							flag = true;
							break;
						}
					}
					if (flag)
					{
						continue;
					}
					float num2 = Vector3.Dot(item3.Position - ray.origin, ray.direction);
					if (!(num2 < 0f) && !(num2 > 20f))
					{
						float num3 = Vector3.Distance(ray.GetPoint(num2), item3.Position);
						if (!(num3 >= num))
						{
							pose = OilSprinklerPolicy.AttachmentPose(item3.Position, item3.Direction, piece.Pose.rotation);
							pipe = piece.Id;
							num = num3;
							result = true;
						}
					}
				}
			}
			return result;
		}

		public static uint AttachedPipe(IReadOnlyList<Piece> pieces, HayTool tool, Pose pose, uint self = 0u)
		{
			List<Socket> list = new List<Socket>();
			WorldSockets(new Piece(self, tool, pose), new List<Socket>(), list);
			if (list.Count == 0)
			{
				return 0u;
			}
			List<Socket> local = new List<Socket>();
			List<Socket> list2 = new List<Socket>();
			foreach (Piece piece in pieces)
			{
				if (piece.Id == self || !IsPipeEnd(piece.Tool))
				{
					continue;
				}
				WorldSockets(piece, local, list2);
				foreach (Socket item in list2)
				{
					if (Joins(list[0], item))
					{
						return piece.Id;
					}
				}
			}
			return 0u;
		}

		public static bool PumpInLake(Vector3 pumpPosition, IEnumerable<(Transform lake, Vector2 radii)> lakes)
		{
			foreach (var (transform, radius) in lakes)
			{
				if (!(transform == null))
				{
					Vector3 vector = transform.InverseTransformPoint(pumpPosition);
					if (!(vector.y < -3f) && !(vector.y > 0.6f) && DuckLake.Footprint(new Vector2(vector.x, vector.z), radius) < 1.12f)
					{
						return true;
					}
				}
			}
			return false;
		}
	}
}
