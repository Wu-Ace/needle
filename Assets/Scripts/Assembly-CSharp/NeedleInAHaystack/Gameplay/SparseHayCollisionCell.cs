using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class SparseHayCollisionCell
	{
		private readonly Bounds bounds;

		private readonly int nx;

		private readonly int ny;

		private readonly int nz;

		private readonly Vector3 step;

		private readonly ulong[] occupied;

		internal const int MinimumBlockingVoxels = 12;

		[ThreadStatic]
		private static ulong[] pruneSnapshot;

		[ThreadStatic]
		private static int[] pruneStack;

		[ThreadStatic]
		private static int[] pruneComponent;

		[ThreadStatic]
		private static Dictionary<Vector3Int, int> cornerScratch;

		[ThreadStatic]
		private static sbyte[] maskScratch;

		internal SparseHayCollisionCell(Bounds region)
		{
			bounds = region;
			nx = Mathf.Clamp(Mathf.CeilToInt(region.size.x / 0.22f), 1, 8);
			ny = Mathf.Clamp(Mathf.CeilToInt(region.size.y / 0.22f), 1, 64);
			nz = Mathf.Clamp(Mathf.CeilToInt(region.size.z / 0.22f), 1, 8);
			step = new Vector3(region.size.x / (float)nx, region.size.y / (float)ny, region.size.z / (float)nz);
			occupied = new ulong[(nx * ny * nz + 63) / 64];
		}

		internal static Bounds StrandBounds(HayStrandPose pose, Vector3 origin)
		{
			Bounds result = new Bounds(pose.Root - origin, Vector3.zero);
			result.Encapsulate(pose.Root + pose.Direction * pose.Length - origin);
			result.Expand(Mathf.Max(0.08f, pose.Width * 3f));
			return result;
		}

		internal void Add(Bounds piece)
		{
			Vector3 vector = piece.min - bounds.min;
			Vector3 vector2 = piece.max - bounds.min;
			int num = Index(vector.x, step.x, nx);
			int num2 = Index(vector2.x, step.x, nx);
			int num3 = Index(vector.y, step.y, ny);
			int num4 = Index(vector2.y, step.y, ny);
			int num5 = Index(vector.z, step.z, nz);
			int num6 = Index(vector2.z, step.z, nz);
			for (int i = num5; i <= num6; i++)
			{
				for (int j = num; j <= num2; j++)
				{
					int num7 = (i * nx + j) * ny + num3;
					int num8 = (i * nx + j) * ny + num4;
					int num9 = num7 >> 6;
					int num10 = num8 >> 6;
					ulong num11 = (ulong)(-1L << num7);
					ulong num12 = ulong.MaxValue >> 63 - (num8 & 0x3F);
					if (num9 == num10)
					{
						occupied[num9] |= num11 & num12;
						continue;
					}
					occupied[num9] |= num11;
					occupied[num10] |= num12;
				}
			}
		}

		internal void Prune()
		{
			int num = nx * ny * nz;
			if (pruneSnapshot == null || pruneSnapshot.Length < occupied.Length)
			{
				pruneSnapshot = new ulong[Mathf.Max(64, occupied.Length)];
			}
			Array.Copy(occupied, pruneSnapshot, occupied.Length);
			for (int i = 0; i < num; i++)
			{
				if ((pruneSnapshot[i >> 6] & (ulong)(1L << i)) != 0L && Neighbours(pruneSnapshot, i) <= 1)
				{
					occupied[i >> 6] &= (ulong)(~(1L << i));
				}
			}
			Array.Clear(pruneSnapshot, 0, occupied.Length);
			if (pruneStack == null || pruneStack.Length < num)
			{
				pruneStack = new int[Mathf.Max(512, num)];
				pruneComponent = new int[pruneStack.Length];
			}
			for (int j = 0; j < num; j++)
			{
				if (!Bit(occupied, j) || Bit(pruneSnapshot, j))
				{
					continue;
				}
				int top = 0;
				int num2 = 0;
				pruneStack[top++] = j;
				pruneSnapshot[j >> 6] |= (ulong)(1L << j);
				while (top > 0)
				{
					int num3 = pruneStack[--top];
					pruneComponent[num2++] = num3;
					int num4 = num3 % ny;
					int num5 = num3 / ny;
					int num6 = num5 % nx;
					int num7 = num5 / nx;
					if (num4 > 0)
					{
						Visit(num3 - 1);
					}
					if (num4 < ny - 1)
					{
						Visit(num3 + 1);
					}
					if (num6 > 0)
					{
						Visit(num3 - ny);
					}
					if (num6 < nx - 1)
					{
						Visit(num3 + ny);
					}
					if (num7 > 0)
					{
						Visit(num3 - nx * ny);
					}
					if (num7 < nz - 1)
					{
						Visit(num3 + nx * ny);
					}
				}
				if (num2 < 12)
				{
					for (int k = 0; k < num2; k++)
					{
						occupied[pruneComponent[k] >> 6] &= (ulong)(~(1L << pruneComponent[k]));
					}
				}
				void Visit(int nxIndex)
				{
					if (Bit(occupied, nxIndex) && !Bit(pruneSnapshot, nxIndex))
					{
						pruneSnapshot[nxIndex >> 6] |= (ulong)(1L << nxIndex);
						pruneStack[top++] = nxIndex;
					}
				}
			}
		}

		private static bool Bit(ulong[] bits, int index)
		{
			return (bits[index >> 6] & (ulong)(1L << index)) != 0;
		}

		private int Neighbours(ulong[] bits, int index)
		{
			int num = index % ny;
			int num2 = index / ny;
			int num3 = num2 % nx;
			int num4 = num2 / nx;
			int num5 = 0;
			if (num > 0 && Bit(bits, index - 1))
			{
				num5++;
			}
			if (num < ny - 1 && Bit(bits, index + 1))
			{
				num5++;
			}
			if (num3 > 0 && Bit(bits, index - ny))
			{
				num5++;
			}
			if (num3 < nx - 1 && Bit(bits, index + ny))
			{
				num5++;
			}
			if (num4 > 0 && Bit(bits, index - nx * ny))
			{
				num5++;
			}
			if (num4 < nz - 1 && Bit(bits, index + nx * ny))
			{
				num5++;
			}
			return num5;
		}

		private static int Index(float value, float size, int count)
		{
			return Mathf.Clamp(Mathf.FloorToInt(value / Mathf.Max(0.001f, size)), 0, count - 1);
		}

		private bool Filled(int x, int y, int z)
		{
			int num = (z * nx + x) * ny + y;
			return (occupied[num >> 6] & (ulong)(1L << num)) != 0;
		}

		internal bool Contains(Vector3 point)
		{
			if (!bounds.Contains(point))
			{
				return false;
			}
			Vector3 vector = point - bounds.min;
			return Filled(Index(vector.x, step.x, nx), Index(vector.y, step.y, ny), Index(vector.z, step.z, nz));
		}

		internal bool SameAs(SparseHayCollisionCell other)
		{
			if (other == null || bounds != other.bounds || occupied.Length != other.occupied.Length)
			{
				return false;
			}
			for (int i = 0; i < occupied.Length; i++)
			{
				if (occupied[i] != other.occupied[i])
				{
					return false;
				}
			}
			return true;
		}

		internal void Append(List<Vector3> vertices, List<int> triangles)
		{
			Vector3Int dimensions = new Vector3Int(nx, ny, nz);
			Dictionary<Vector3Int, int> corners = cornerScratch ?? (cornerScratch = new Dictionary<Vector3Int, int>(256));
			corners.Clear();
			for (int i = 0; i < 3; i++)
			{
				int index = (i + 1) % 3;
				int index2 = (i + 2) % 3;
				int num = dimensions[index];
				int num2 = dimensions[index2];
				if (maskScratch == null || maskScratch.Length < num * num2)
				{
					maskScratch = new sbyte[Mathf.Max(512, num * num2)];
				}
				sbyte[] array = maskScratch;
				for (int j = 0; j <= dimensions[i]; j++)
				{
					for (int k = 0; k < num2; k++)
					{
						for (int l = 0; l < num; l++)
						{
							Vector3Int zero = Vector3Int.zero;
							zero[i] = j - 1;
							zero[index] = l;
							zero[index2] = k;
							bool flag = j > 0 && Filled(zero.x, zero.y, zero.z);
							zero[i] = j;
							bool flag2 = j < dimensions[i] && Filled(zero.x, zero.y, zero.z);
							array[k * num + l] = (sbyte)((flag != flag2) ? (flag ? 1 : (-1)) : 0);
						}
					}
					for (int m = 0; m < num2; m++)
					{
						int num3 = 0;
						while (num3 < num)
						{
							sbyte b = array[m * num + num3];
							if (b == 0)
							{
								num3++;
								continue;
							}
							int n = 1;
							int num4 = 1;
							for (; num3 + n < num && array[m * num + num3 + n] == b; n++)
							{
							}
							bool flag3 = true;
							while ((m + num4 < num2) & flag3)
							{
								for (int num5 = 0; num5 < n; num5++)
								{
									if (array[(m + num4) * num + num3 + num5] != b)
									{
										flag3 = false;
										break;
									}
								}
								if (flag3)
								{
									num4++;
								}
							}
							Vector3Int zero2 = Vector3Int.zero;
							zero2[i] = j;
							zero2[index] = num3;
							zero2[index2] = m;
							Vector3Int vector3Int = zero2;
							vector3Int[index] += n;
							Vector3Int key = vector3Int;
							key[index2] += num4;
							Vector3Int key2 = zero2;
							key2[index2] += num4;
							int a = Corner(zero2);
							int num6 = Corner(vector3Int);
							int c = Corner(key);
							int num7 = Corner(key2);
							if (b > 0)
							{
								Face(triangles, a, num6, c, num7);
							}
							else
							{
								Face(triangles, a, num7, c, num6);
							}
							for (int num8 = 0; num8 < num4; num8++)
							{
								for (int num9 = 0; num9 < n; num9++)
								{
									array[(m + num8) * num + num3 + num9] = 0;
								}
							}
							num3 += n;
						}
					}
				}
			}
			int Corner(Vector3Int vector3Int2)
			{
				if (corners.TryGetValue(vector3Int2, out var value))
				{
					return value;
				}
				Vector3 item = bounds.min + Vector3.Scale(step, vector3Int2);
				for (int num10 = 0; num10 < 3; num10++)
				{
					float num11 = Mathf.Min(step[num10] * 0.2f, 0.025f);
					if (vector3Int2[num10] == 0)
					{
						item[num10] += num11;
					}
					else if (vector3Int2[num10] == dimensions[num10])
					{
						item[num10] -= num11;
					}
				}
				value = vertices.Count;
				vertices.Add(item);
				corners.Add(vector3Int2, value);
				return value;
			}
		}

		private static void Face(List<int> triangles, int a, int b, int c, int d)
		{
			triangles.Add(a);
			triangles.Add(b);
			triangles.Add(c);
			triangles.Add(a);
			triangles.Add(c);
			triangles.Add(d);
		}
	}
}
