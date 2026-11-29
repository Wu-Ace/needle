using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class DeckStructures
	{
		public delegate bool GroundProbe(Vector3 from, out float height);

		public const float FloorSize = 5f;

		public const float FloorTop = 0.06f;

		public const float FloorSnapDistance = 2.6f;

		public const float BridgeSnapDistance = 2.5f;

		public const float AimReach = 20f;

		public const float RampProbeLift = 0.3f;

		public const float RampMinRise = 0.3f;

		public const float RampAimSlack = 1.25f;

		public const float RampFootSink = 0.02f;

		public const float RampBuryTolerance = 0.3f;

		private const float RampLengthWeight = 0.02f;

		public static bool IsFloorOrBridge(HayTool tool)
		{
			if (tool != HayTool.Floor)
			{
				return tool == HayTool.Bridge;
			}
			return true;
		}

		public static bool IsWalkDeck(HayTool tool)
		{
			if (tool != HayTool.Platform && tool != HayTool.Floor)
			{
				return tool == HayTool.Bridge;
			}
			return true;
		}

		public static void FloorSlots(DeckSurface deck, List<Pose> slots)
		{
			float num = deck.Footprint.x * 0.5f;
			float num2 = deck.Footprint.y * 0.5f;
			float y = deck.TopHeight - 0.06f;
			foreach (float item in Offsets(deck.Footprint.y))
			{
				slots.Add(Slot(deck, new Vector3(num + 2.5f, y, item)));
				slots.Add(Slot(deck, new Vector3(0f - num - 2.5f, y, item)));
			}
			foreach (float item2 in Offsets(deck.Footprint.x))
			{
				slots.Add(Slot(deck, new Vector3(item2, y, num2 + 2.5f)));
				slots.Add(Slot(deck, new Vector3(item2, y, 0f - num2 - 2.5f)));
			}
		}

		private static Pose Slot(DeckSurface deck, Vector3 local)
		{
			return new Pose(deck.Position + deck.Rotation * local, deck.Rotation);
		}

		public static IEnumerable<float> Offsets(float length)
		{
			int count = Mathf.Max(1, Mathf.FloorToInt((length + 0.01f) / 5f));
			float first = (float)(-(count - 1)) * 5f * 0.5f;
			for (int i = 0; i < count; i++)
			{
				yield return first + (float)i * 5f;
			}
		}

		public static bool SlotOccupied(Pose slot, IReadOnlyList<DeckSurface> decks)
		{
			Vector3 vector = slot.position + slot.rotation * (Vector3.up * 0.06f);
			for (int i = 0; i < decks.Count; i++)
			{
				DeckSurface deckSurface = decks[i];
				Vector3 vector2 = Quaternion.Inverse(deckSurface.Rotation) * (vector - deckSurface.Position);
				if (Mathf.Abs(vector2.x) < deckSurface.Footprint.x * 0.5f - 0.5f && Mathf.Abs(vector2.z) < deckSurface.Footprint.y * 0.5f - 0.5f && Mathf.Abs(vector2.y - deckSurface.TopHeight) < 1f)
				{
					return true;
				}
			}
			return false;
		}

		public static bool TrySnapFloor(Ray ray, IReadOnlyList<DeckSurface> decks, out Pose pose)
		{
			pose = default;
			float num = 6.7599993f;
			bool result = false;
			List<Pose> list = new List<Pose>(16);
			for (int i = 0; i < decks.Count; i++)
			{
				list.Clear();
				FloorSlots(decks[i], list);
				foreach (Pose item in list)
				{
					Vector3 vector = item.position + item.rotation * (Vector3.up * 0.06f);
					float num2 = Vector3.Dot(vector - ray.origin, ray.direction);
					if (!(num2 < 0f) && !(num2 > 20f))
					{
						float sqrMagnitude = (ray.GetPoint(num2) - vector).sqrMagnitude;
						if (!(sqrMagnitude >= num) && !SlotOccupied(item, decks))
						{
							num = sqrMagnitude;
							pose = item;
							result = true;
						}
					}
				}
			}
			return result;
		}

		public static void Edges(DeckSurface deck, int index, List<DeckEdge> edges)
		{
			float num = deck.Footprint.x * 0.5f;
			float num2 = deck.Footprint.y * 0.5f;
			Vector3 vector = Flat(deck.Rotation * Vector3.right);
			Vector3 vector2 = Flat(deck.Rotation * Vector3.forward);
			edges.Add(new DeckEdge(Point(num, 0f), vector, vector2, num2, index));
			edges.Add(new DeckEdge(Point(0f - num, 0f), -vector, vector2, num2, index));
			edges.Add(new DeckEdge(Point(0f, num2), vector2, vector, num, index));
			edges.Add(new DeckEdge(Point(0f, 0f - num2), -vector2, vector, num, index));
			Vector3 Point(float lx, float lz)
			{
				return deck.Position + deck.Rotation * new Vector3(lx, deck.TopHeight, lz);
			}
		}

		private static Vector3 Flat(Vector3 v)
		{
			v.y = 0f;
			if (!(v.sqrMagnitude > 1E-06f))
			{
				return Vector3.forward;
			}
			return v.normalized;
		}

		public static bool TryResolveBridge(Ray ray, IReadOnlyList<DeckSurface> decks, IReadOnlyList<Pose> bridges, out Pose pose, out Vector3 size)
		{
			pose = default;
			size = default;
			List<DeckEdge> list = new List<DeckEdge>(decks.Count * 4);
			for (int i = 0; i < decks.Count; i++)
			{
				Edges(decks[i], i, list);
			}
			float num = 2.5f;
			bool result = false;
			float num2 = 1f;
			for (int j = 0; j < list.Count; j++)
			{
				for (int k = j + 1; k < list.Count; k++)
				{
					DeckEdge deckEdge = list[j];
					DeckEdge deckEdge2 = list[k];
					if (deckEdge.Deck == deckEdge2.Deck || Vector3.Dot(deckEdge.Outward, deckEdge2.Outward) > -0.985f)
					{
						continue;
					}
					Vector3 vector = deckEdge2.Center - deckEdge.Center;
					Vector3 lhs = new Vector3(vector.x, 0f, vector.z);
					float num3 = Vector3.Dot(lhs, deckEdge.Outward);
					if (num3 < 0.49f || num3 > 12.01f || Vector3.Dot(lhs, -deckEdge2.Outward) < num3 - 0.5f)
					{
						continue;
					}
					float num4 = Vector3.Dot(lhs, deckEdge.Tangent);
					float num5 = Mathf.Max(0f - deckEdge.HalfLength, num4 - deckEdge2.HalfLength) + num2;
					float num6 = Mathf.Min(deckEdge.HalfLength, num4 + deckEdge2.HalfLength) - num2;
					if (num6 < num5)
					{
						continue;
					}
					float height = (deckEdge.Center.y + deckEdge2.Center.y) * 0.5f;
					float num7 = Mathf.Clamp(Vector3.Dot(AimPoint(ray, height, deckEdge.Center) - deckEdge.Center, deckEdge.Tangent), num5, num6);
					Vector3 vector2 = deckEdge.Center + deckEdge.Tangent * num7;
					vector2.y = deckEdge.Center.y;
					float num8 = Vector3.Dot(vector2 + deckEdge.Outward * num3 - deckEdge2.Center, deckEdge2.Tangent);
					Vector3 vector3 = deckEdge2.Center + deckEdge2.Tangent * num8;
					vector3.y = deckEdge2.Center.y;
					Vector3 span = vector3 - vector2;
					float magnitude = new Vector2(span.x, span.z).magnitude;
					if (!BridgeSpan.Allows(magnitude, Mathf.Abs(span.y)))
					{
						continue;
					}
					float num9 = RaySegmentDistance(ray, vector2, vector3);
					if (num9 >= num)
					{
						continue;
					}
					Vector3 vector4 = (vector2 + vector3) * 0.5f;
					if (!Occupied(vector4, span, bridges))
					{
						if (vector2.y > vector3.y)
						{
							Vector3 vector5 = vector3;
							Vector3 vector6 = vector2;
							vector2 = vector5;
							vector3 = vector6;
						}
						span = vector3 - vector2;
						num = num9;
						result = true;
						pose = new Pose(vector4, Quaternion.LookRotation(new Vector3(span.x, 0f, span.z).normalized, Vector3.up));
						size = BridgeSpan.Normalize(new Vector3(2f, span.y, magnitude));
					}
				}
			}
			return result;
		}

		private static bool Occupied(Vector3 middle, Vector3 span, IReadOnlyList<Pose> bridges)
		{
			if (bridges == null)
			{
				return false;
			}
			Vector3 normalized = new Vector3(span.x, 0f, span.z).normalized;
			for (int i = 0; i < bridges.Count; i++)
			{
				Vector3 vector = Quaternion.Inverse(bridges[i].rotation) * (middle - bridges[i].position);
				if (Mathf.Abs(Vector3.Dot(bridges[i].rotation * Vector3.forward, normalized)) > 0.9f && Mathf.Abs(vector.x) < 2f && Mathf.Abs(vector.y) < 1f)
				{
					return true;
				}
			}
			return false;
		}

		private static Vector3 AimPoint(Ray ray, float height, Vector3 fallback)
		{
			if (Mathf.Abs(ray.direction.y) > 0.05f)
			{
				float num = (height - ray.origin.y) / ray.direction.y;
				if (num > 0f && num < 30f)
				{
					return ray.GetPoint(num);
				}
			}
			return ray.GetPoint(Mathf.Clamp(Vector3.Dot(fallback - ray.origin, ray.direction), 0f, 20f));
		}

		public static float RaySegmentDistance(Ray ray, Vector3 a, Vector3 b)
		{
			Vector3 origin = ray.origin;
			Vector3 vector = ray.direction * 20f;
			Vector3 vector2 = b - a;
			Vector3 rhs = origin - a;
			float num = Vector3.Dot(vector, vector);
			float num2 = Vector3.Dot(vector2, vector2);
			float num3 = Vector3.Dot(vector2, rhs);
			float num4;
			float num5;
			if (num2 < 1E-06f)
			{
				num4 = 0f;
				num5 = Mathf.Clamp01((0f - Vector3.Dot(vector, rhs)) / num);
			}
			else
			{
				float num6 = Vector3.Dot(vector, rhs);
				float num7 = Vector3.Dot(vector, vector2);
				float num8 = num * num2 - num7 * num7;
				num5 = ((num8 > 1E-06f) ? Mathf.Clamp01((num7 * num3 - num6 * num2) / num8) : 0f);
				num4 = (num7 * num5 + num3) / num2;
				if (num4 < 0f)
				{
					num4 = 0f;
					num5 = Mathf.Clamp01((0f - num6) / num);
				}
				else if (num4 > 1f)
				{
					num4 = 1f;
					num5 = Mathf.Clamp01((num7 - num6) / num);
				}
			}
			return Vector3.Distance(origin + vector * num5, a + vector2 * num4);
		}

		public static bool TryResolveRamp(Vector3 aim, IReadOnlyList<DeckSurface> decks, GroundProbe ground, out Pose pose, out Vector3 size, out bool buried)
		{
			pose = default;
			size = default;
			buried = false;
			if (decks == null || ground == null)
			{
				return false;
			}
			List<DeckEdge> list = new List<DeckEdge>(decks.Count * 4);
			for (int i = 0; i < decks.Count; i++)
			{
				Edges(decks[i], i, list);
			}
			float num = 1f;
			List<(float, int)> list2 = new List<(float, int)>();
			for (int j = 0; j < list.Count; j++)
			{
				DeckEdge deckEdge = list[j];
				if (!(deckEdge.HalfLength < num) && !(aim.y > deckEdge.Center.y + 0.3f))
				{
					Vector3 lhs = aim - deckEdge.Center;
					float num2 = Vector3.Dot(lhs, deckEdge.Tangent);
					float num3 = Vector3.Dot(lhs, deckEdge.Outward);
					float num4 = num2 - Mathf.Clamp(num2, num - deckEdge.HalfLength, deckEdge.HalfLength - num);
					float num5 = ((num3 < 0f) ? (0f - num3) : Mathf.Max(0f, num3 - 12f));
					float num6 = Mathf.Sqrt(num4 * num4 + num5 * num5);
					if (num6 <= 1.25f)
					{
						list2.Add((num6 + 0.02f * Mathf.Clamp(num3, 0.5f, 12f), j));
					}
				}
			}
			list2.Sort(((float lower, int edge) x, (float lower, int edge) tuple2) => x.lower.CompareTo(tuple2.lower));
			float num7 = float.PositiveInfinity;
			bool result = false;
			foreach (var (num8, index) in list2)
			{
				if (num8 >= num7)
				{
					break;
				}
				DeckEdge deckEdge2 = list[index];
				float y = deckEdge2.Center.y;
				Vector3 lhs2 = aim - deckEdge2.Center;
				Vector3 vector = deckEdge2.Center + deckEdge2.Tangent * Mathf.Clamp(Vector3.Dot(lhs2, deckEdge2.Tangent), num - deckEdge2.HalfLength, deckEdge2.HalfLength - num);
				if ((ground(Above(vector + deckEdge2.Outward * 0.3f, y), out var height) && height > y - 0.3f) || !TryRampFoot(vector, deckEdge2.Outward, deckEdge2.Tangent, Vector3.Dot(lhs2, deckEdge2.Outward), ground, out var settled, out var footY))
				{
					continue;
				}
				float num9 = FlatDistance(aim, vector, deckEdge2.Outward, settled);
				float num10 = num9 + 0.02f * settled;
				if (!(num9 > 1.25f) && !(num10 >= num7))
				{
					bool flag = RampBuried(vector, deckEdge2.Outward, settled, y - footY, ground);
					if (flag)
					{
						num10 += 1.25f;
					}
					if (!(num10 >= num7))
					{
						num7 = num10;
						result = true;
						buried = flag;
						Vector3 vector2 = vector + deckEdge2.Outward * settled;
						vector2.y = footY;
						pose = new Pose((vector + vector2) * 0.5f, Quaternion.LookRotation(-deckEdge2.Outward, Vector3.up));
						size = BridgeSpan.Normalize(new Vector3(2f, y - footY, settled));
					}
				}
			}
			return result;
		}

		private static bool TryRampFoot(Vector3 high, Vector3 outward, Vector3 tangent, float run, GroundProbe ground, out float settled, out float footY)
		{
			settled = 0f;
			footY = 0f;
			float num = Mathf.Tan(MathF.PI / 6f);
			float num2 = 0.9f;
			run = Mathf.Clamp(run, 0.5f, 12f);
			for (int i = 0; i < 10; i++)
			{
				Vector3 vector = high + outward * run;
				if (!ground(Above(vector, high.y), out var height))
				{
					return false;
				}
				float num3 = height;
				for (int j = -1; j <= 1; j += 2)
				{
					if (ground(Above(vector + tangent * ((float)j * num2), high.y), out var height2))
					{
						num3 = Mathf.Min(num3, Mathf.Max(height2, height - 0.25f));
					}
				}
				num3 -= 0.02f;
				float num4 = high.y - num3;
				if (num4 < 0.3f || num4 > 6f)
				{
					return false;
				}
				float num5 = num4 / num + 0.01f;
				if (run >= num5)
				{
					settled = run;
					footY = num3;
					return true;
				}
				if (num5 > 12f)
				{
					return false;
				}
				run = Mathf.Min(num5 + 0.1f, 12f);
			}
			return false;
		}

		private static bool RampBuried(Vector3 high, Vector3 outward, float run, float rise, GroundProbe ground)
		{
			for (float num = 0.5f; num < run - 1f; num += 0.75f)
			{
				if (ground(Above(high + outward * num, high.y), out var height) && height > high.y - rise * num / run + 0.3f)
				{
					return true;
				}
			}
			return false;
		}

		private static Vector3 Above(Vector3 point, float deckTop)
		{
			return new Vector3(point.x, deckTop + 0.3f, point.z);
		}

		private static float FlatDistance(Vector3 point, Vector3 high, Vector3 outward, float run)
		{
			Vector3 vector = point - high;
			vector.y = 0f;
			return (vector - outward * Mathf.Clamp(Vector3.Dot(vector, outward), 0f, run)).magnitude;
		}

		public static bool MeetsDeckEdge(Vector3 point, IReadOnlyList<DeckEdge> edges)
		{
			for (int i = 0; i < edges.Count; i++)
			{
				DeckEdge deckEdge = edges[i];
				Vector3 lhs = point - deckEdge.Center;
				if (Mathf.Abs(lhs.y) <= 0.1f && Mathf.Abs(Vector3.Dot(lhs, deckEdge.Outward)) <= 0.1f && Mathf.Abs(Vector3.Dot(lhs, deckEdge.Tangent)) <= deckEdge.HalfLength + 0.1f)
				{
					return true;
				}
			}
			return false;
		}
	}
}
