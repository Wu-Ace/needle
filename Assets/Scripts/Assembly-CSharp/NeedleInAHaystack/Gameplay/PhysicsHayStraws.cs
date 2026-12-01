using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class PhysicsHayStraws
	{
		public readonly struct Look
		{
			public readonly Vector4 Parameters;

			public readonly Color Base;

			public readonly Color Tip;

			public readonly Color Dark;

			public readonly float PileHeight;

			public Look(Vector4 parameters, Color baseColour, Color tipColour, Color darkColour, float pileHeight)
			{
				Parameters = parameters;
				Base = baseColour;
				Tip = tipColour;
				Dark = darkColour;
				PileHeight = Mathf.Max(0.5f, pileHeight);
			}
		}

		public readonly struct Straw
		{
			public readonly Vector3 Start;

			public readonly Vector3 Direction;

			public readonly float Length;

			public readonly float Width;

			public readonly float RootDepth;

			public readonly Color Colour;

			public readonly int X;

			public readonly int Z;

			public readonly int Slot;

			public Vector3 Centre => Start + Direction * (Length * 0.5f);

			public Straw(Vector3 start, Vector3 direction, float length, float width, float rootDepth, Color colour, int x, int z, int slot)
			{
				Start = start;
				Direction = direction;
				Length = length;
				Width = width;
				RootDepth = rootDepth;
				Colour = colour;
				X = x;
				Z = z;
				Slot = slot;
			}

			public bool SameAs(in Straw other)
			{
				if (X == other.X && Z == other.Z && Slot == other.Slot)
				{
					return (Start - other.Start).sqrMagnitude < 1E-08f;
				}
				return false;
			}
		}

		public const float ShortestStraw = 0.16f;

		public const float LongestStraw = 0.32f;

		public const float StrawWidth = 0.019f;

		public const float LayerDepth = 0.07f;

		public const float Generation = 0.06f;

		public const int SlotsPerCell = 28;

		public const float BareHeight = 0.03f;

		public const float TipWidth = 0.8f;

		private const float Follow = 1f;

		private const float GrowIn = 0.12f;

		private const float GenerationsPerMetre = 16.666668f;

		private static readonly List<(float distance, Straw straw)> Scratch = new List<(float, Straw)>();

		private static readonly HashSet<int> CellScratch = new HashSet<int>();

		public static Vector4 StrawParameters(float scale, int seed)
		{
			return new Vector4(0.16f * scale, 0.32f * scale, 0.019f * scale, seed & 0xFFFFFF);
		}

		private static uint Hash(uint state)
		{
			state ^= 0xA3C59AC3u;
			state *= 2654435769u;
			state ^= state >> 16;
			state *= 2654435769u;
			state ^= state >> 16;
			state *= 2654435769u;
			return state;
		}

		private static float Hash01(uint state)
		{
			return (float)Hash(state) / 4.2949673E+09f;
		}

		private static float SurfaceAndNormal(HayHeightfield heap, IHayHeights heights, Vector3 world, out Vector3 normal)
		{
			float num = 0.2f;
			float num2 = (world.x - heap.Origin.x) / num - 0.5f;
			float num3 = (world.z - heap.Origin.z) / num - 0.5f;
			int num4 = Mathf.FloorToInt(num2);
			int num5 = Mathf.FloorToInt(num3);
			float t = num2 - (float)num4;
			float t2 = num3 - (float)num5;
			float num6 = heights.HeightOrZero(num4, num5);
			float num7 = heights.HeightOrZero(num4 + 1, num5);
			float num8 = heights.HeightOrZero(num4, num5 + 1);
			float num9 = heights.HeightOrZero(num4 + 1, num5 + 1);
			float num10 = Mathf.Lerp(num7 - num6, num9 - num8, t2) / num;
			float num11 = Mathf.Lerp(num8 - num6, num9 - num7, t) / num;
			normal = new Vector3(0f - num10, 1f, 0f - num11).normalized;
			return Mathf.Lerp(Mathf.Lerp(num6, num7, t), Mathf.Lerp(num8, num9, t), t2);
		}

		private static uint SlotState(HayHeightfield heap, int x, int z, int slot, Vector4 parameters)
		{
			return Hash((uint)((z * heap.Width + x) * 32 + slot) ^ (uint)parameters.w);
		}

		public static float GenerationAt(HayHeightfield heap, int x, int z, int slot, float height, Vector4 parameters)
		{
			return Mathf.Floor(height * 16.666668f + Hash01(SlotState(heap, x, z, slot, parameters) + 11));
		}

		public static bool Layout(HayHeightfield heap, IHayHeights heights, int x, int z, int slot, in Look look, out Straw straw)
		{
			straw = default;
			float num = heights.HeightOrZero(x, z);
			if (num < 0.03f)
			{
				return false;
			}
			Vector4 parameters = look.Parameters;
			uint num2 = SlotState(heap, x, z, slot, parameters);
			// Keep each strand stable as the supporting surface moves. Match the player shader.
			float slotPhase = Hash01(num2 + 11);
			float num5 = Mathf.SmoothStep(0f, 1f, Mathf.Repeat(slotPhase, 1f) / 0.12f);
			uint num6 = Hash(num2 + (uint)Mathf.FloorToInt(slotPhase) * 2654435761u);
			float num7 = 0.2f;
			Vector3 vector = heap.Origin + new Vector3(((float)x + Hash01(num6 + 1)) * num7, 0f, ((float)z + Hash01(num6 + 2)) * num7);
			vector.y = heap.GroundHeight(vector);
			float num8 = SurfaceAndNormal(heap, heights, vector, out var normal);
			Vector3 normalized = Vector3.Lerp(Vector3.up, normal, 1f).normalized;
			Vector3 normalized2 = Vector3.Cross(normalized, (Mathf.Abs(normalized.z) < 0.95f) ? Vector3.forward : Vector3.right).normalized;
			Vector3 vector2 = Vector3.Cross(normalized, normalized2);
			float f = Hash01(num6 + 3) * (MathF.PI * 2f);
			float num9 = Mathf.Lerp(-0.05f, 0.6f, Hash01(num6 + 4));
			Vector3 normalized3 = (normalized2 * Mathf.Cos(f) + vector2 * Mathf.Sin(f) + normalized * num9).normalized;
			float length = Mathf.Lerp(parameters.x, parameters.y, Hash01(num6 + 5));
			float num10 = Mathf.Lerp(-0.01f, 0.04f, Hash01(num6 + 6));
			Vector3 start = vector + Vector3.up * (num8 - num10);
			float width = parameters.z * Mathf.Lerp(0.72f, 1.28f, Hash01(num6 + 7)) * num5;
			Color b = Color.Lerp(look.Base, look.Tip, Hash01(num6 + 8));
			Color colour = Color.Lerp(look.Dark, b, Mathf.Clamp01(0.34f + (num8 - num10) / look.PileHeight));
			colour.a = 1f;
			straw = new Straw(start, normalized3, length, width, num10, colour, x, z, slot);
			return true;
		}

		public static bool TryRaycast(HayHeightfield heap, IHayHeights heights, Ray ray, float maxDistance, in Look look, out Straw hit)
		{
			hit = default;
			if (heap == null || heights == null)
			{
				return false;
			}
			Vector3 normalized = ray.direction.normalized;
			if (!RaySurface(heap, heights, ray.origin, normalized, maxDistance, out var distance))
			{
				return false;
			}
			Vector3 vector = ray.origin + normalized * distance;
			SurfaceAndNormal(heap, heights, vector, out var normal);
			float num = distance + 0.07f / Mathf.Max(0.25f, Mathf.Abs(Vector3.Dot(normalized, normal)));
			CellScratch.Clear();
			for (float num2 = Mathf.Max(0f, distance - 0.45f); num2 <= distance + 0.1f; num2 += 0.08f)
			{
				if (!heap.TryCellAt(ray.origin + normalized * num2, out var x, out var z))
				{
					continue;
				}
				for (int i = -1; i <= 1; i++)
				{
					for (int j = -1; j <= 1; j++)
					{
						int num3 = x + j;
						int num4 = z + i;
						if (num3 >= 0 && num4 >= 0 && num3 < heap.Width && num4 < heap.Width)
						{
							CellScratch.Add(heap.CellIndex(num3, num4));
						}
					}
				}
			}
			float num5 = float.MaxValue;
			float num6 = float.MaxValue;
			Straw straw = default;
			bool flag = false;
			bool flag2 = false;
			foreach (int item in CellScratch)
			{
				int x2 = item % heap.Width;
				int z2 = item / heap.Width;
				for (int k = 0; k < 28; k++)
				{
					if (!Layout(heap, heights, x2, z2, k, in look, out var straw2) || straw2.Width < 1E-05f)
					{
						continue;
					}
					if (RayStrawDistance(ray.origin, normalized, in straw2, out var along) && along <= num && along < num5)
					{
						num5 = along;
						hit = straw2;
						flag = true;
					}
					if (!flag && !(straw2.RootDepth > 0.03f))
					{
						float sqrMagnitude = (straw2.Centre - vector).sqrMagnitude;
						if (sqrMagnitude < num6)
						{
							num6 = sqrMagnitude;
							straw = straw2;
							flag2 = true;
						}
					}
				}
			}
			if (!flag & flag2)
			{
				hit = straw;
				flag = true;
			}
			return flag;
		}

		private static bool RayStrawDistance(Vector3 origin, Vector3 direction, in Straw straw, out float along)
		{
			along = 0f;
			Vector3 rhs = origin - straw.Start;
			float num = Vector3.Dot(direction, straw.Direction);
			float num2 = Vector3.Dot(direction, rhs);
			float num3 = Vector3.Dot(straw.Direction, rhs);
			float num4 = 1f - num * num;
			float num5 = ((num4 > 1E-06f) ? Mathf.Clamp((num3 - num * num2) / num4, 0f, straw.Length) : 0f);
			float num6 = Mathf.Max(0f, Vector3.Dot(straw.Start + straw.Direction * num5 - origin, direction));
			num5 = Mathf.Clamp(Vector3.Dot(origin + direction * num6 - straw.Start, straw.Direction), 0f, straw.Length);
			num6 = Mathf.Max(0f, Vector3.Dot(straw.Start + straw.Direction * num5 - origin, direction));
			Vector3 vector = origin + direction * num6 - (straw.Start + straw.Direction * num5);
			float num7 = straw.Width * 0.5f * Mathf.Lerp(1f, 0.8f, num5 / Mathf.Max(0.0001f, straw.Length)) + 0.0015f;
			along = num6;
			return vector.sqrMagnitude <= num7 * num7;
		}

		private static bool RaySurface(HayHeightfield heap, IHayHeights heights, Vector3 origin, Vector3 direction, float maxDistance, out float distance)
		{
			distance = 0f;
			float num = 0.1f;
			float num2 = 0f;
			bool flag = true;
			for (float num3 = 0f; num3 <= maxDistance; num3 += num)
			{
				Vector3 world = origin + direction * num3;
				bool flag2 = world.y > heap.GroundHeight(world) + SurfaceAndNormal(heap, heights, world, out var normal);
				if ((!flag2 && num3 > 0f) & flag)
				{
					float num4 = num2;
					float num5 = num3;
					for (int i = 0; i < 16; i++)
					{
						float num6 = (num4 + num5) * 0.5f;
						Vector3 world2 = origin + direction * num6;
						if (world2.y > heap.GroundHeight(world2) + SurfaceAndNormal(heap, heights, world2, out normal))
						{
							num4 = num6;
						}
						else
						{
							num5 = num6;
						}
					}
					distance = num5;
					return distance <= maxDistance;
				}
				flag = flag2;
				num2 = num3;
			}
			return false;
		}

		public static void CollectTaken(HayHeightfield heap, IHayHeights heights, in Straw first, List<int> cells, List<int> shares, in Look look, int maximum, List<Straw> into, float topLayer = 0.03f)
		{
			into.Clear();
			Scratch.Clear();
			bool flag = false;
			Vector3 centre = first.Centre;
			for (int i = 0; i < cells.Count; i++)
			{
				if (shares[i] <= 0)
				{
					continue;
				}
				int x = cells[i] % heap.Width;
				int z = cells[i] / heap.Width;
				float height = heights.HeightOrZero(x, z);
				float num = Mathf.Max(0f, (float)(heap.UnitsAt(cells[i]) - shares[i]) * heap.MetresPerUnit);
				for (int j = 0; j < 28; j++)
				{
					if ((GenerationAt(heap, x, z, j, height, look.Parameters) != GenerationAt(heap, x, z, j, num, look.Parameters) || !(num >= 0.03f)) && Layout(heap, heights, x, z, j, in look, out var straw))
					{
						if (straw.SameAs(in first))
						{
							flag = true;
						}
						else if (!(straw.RootDepth > topLayer) && !(straw.Width < look.Parameters.z * 0.3f))
						{
							Scratch.Add(((straw.Centre - centre).sqrMagnitude, straw));
						}
					}
				}
			}
			if (flag)
			{
				into.Add(first);
			}
			Scratch.Sort(((float distance, Straw straw) a, (float distance, Straw straw) b) => a.distance.CompareTo(b.distance));
			for (int num2 = 0; num2 < Scratch.Count; num2++)
			{
				if (into.Count >= maximum)
				{
					break;
				}
				into.Add(Scratch[num2].straw);
			}
		}

		public static void Collect(HayHeightfield heap, IHayHeights heights, Vector3 point, float radius, int maximum, in Look look, List<Straw> into, bool spread = false, float topLayer = 0.03f)
		{
			into.Clear();
			if (heap == null || heights == null || maximum <= 0 || radius <= 0f)
			{
				return;
			}
			Scratch.Clear();
			int num = Mathf.CeilToInt(radius / 0.2f) + 1;
			heap.TryCellAt(point, out var x, out var z);
			for (int i = z - num; i <= z + num; i++)
			{
				for (int j = x - num; j <= x + num; j++)
				{
					if (j < 0 || i < 0 || j >= heap.Width || i >= heap.Width)
					{
						continue;
					}
					for (int k = 0; k < 28; k++)
					{
						if (Layout(heap, heights, j, i, k, in look, out var straw) && !(straw.RootDepth > topLayer) && !(straw.Width < look.Parameters.z * 0.3f))
						{
							float sqrMagnitude = (straw.Centre - point).sqrMagnitude;
							if (sqrMagnitude <= radius * radius)
							{
								Scratch.Add((sqrMagnitude, straw));
							}
						}
					}
				}
			}
			Scratch.Sort(((float distance, Straw straw) a, (float distance, Straw straw) b) => a.distance.CompareTo(b.distance));
			int num2 = ((!spread) ? 1 : Mathf.Max(1, Mathf.CeilToInt((float)Scratch.Count / (float)maximum)));
			for (int num3 = 0; num3 < Scratch.Count; num3 += num2)
			{
				if (into.Count >= maximum)
				{
					break;
				}
				into.Add(Scratch[num3].straw);
			}
		}
	}
}
