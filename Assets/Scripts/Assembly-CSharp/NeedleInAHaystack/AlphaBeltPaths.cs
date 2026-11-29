using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class AlphaBeltPaths
	{
		private sealed class DeckPaths
		{
			public HayInventoryWorldItem Deck;

			public readonly List<ConveyorCornerFlowSegment> Segments = new List<ConveyorCornerFlowSegment>();

			public readonly List<Vector3[]> Sources = new List<Vector3[]>();

			public readonly List<AlphaPolyline> Paths = new List<AlphaPolyline>();

			public readonly List<byte> Shapes = new List<byte>();

			public Matrix4x4 Pose;

			public bool Reversed;

			public int CheckedFrame = -1;

			public int RebuiltFrame = -1;

			public float RetryAt;
		}

		internal const float TransferMargin = 0.05f;

		private static readonly double[] TransferHorizon = new double[4] { 0.1, 0.25, 0.5, 1.0 };

		private const float SettledLateral = 0.002f;

		private const float SettledDegrees = 0.2f;

		private const float RetrySeconds = 0.5f;

		internal static readonly int[] Events = new int[6];

		internal static int EntriesWritten;

		internal static int EntriesRead;

		internal static int Rebuilds;

		internal static int Unresolved;

		internal static readonly Dictionary<(ulong, byte), AlphaPolyline> Overrides = new Dictionary<(ulong, byte), AlphaPolyline>();

		private static readonly Dictionary<ulong, DeckPaths> Decks = new Dictionary<ulong, DeckPaths>();

		private static readonly List<ConveyorCornerFlowSegment> SegmentScratch = new List<ConveyorCornerFlowSegment>();

		private static NetworkManager decksOwner;

		internal static bool UsesSegmentFlow(HayTool tool)
		{
			if (tool != HayTool.Splitter && tool != HayTool.Joiner && tool != HayTool.FilterConveyor)
			{
				return tool != HayTool.ConveyorTJunction;
			}
			return false;
		}

		internal static float Seconds(double time, double stateTime, double maximumExtrapolation)
		{
			return (float)Math.Clamp(time - stateTime, 0.0, Math.Max(maximumExtrapolation, 30.0));
		}

		internal static bool TryResolve(in AlphaRidePath ride, out AlphaPolyline path)
		{
			path = null;
			if (!ride.IsSet)
			{
				return false;
			}
			if (Overrides.Count > 0 && Overrides.TryGetValue((ride.Deck, ride.Segment), out path))
			{
				return path != null;
			}
			DeckPaths deckPaths = Find(ride.Deck);
			if (deckPaths == null)
			{
				Unresolved++;
				return false;
			}
			int num = ride.Segment;
			if (num >= deckPaths.Shapes.Count || deckPaths.Shapes[num] != ride.Shape)
			{
				num = -1;
				for (int i = 0; i < deckPaths.Shapes.Count; i++)
				{
					if (deckPaths.Shapes[i] == ride.Shape)
					{
						if (num >= 0)
						{
							Unresolved++;
							return false;
						}
						num = i;
					}
				}
				if (num < 0)
				{
					Unresolved++;
					return false;
				}
			}
			path = deckPaths.Paths[num];
			if (path == null)
			{
				Unresolved++;
			}
			return path != null;
		}

		private static DeckPaths Find(ulong id)
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || singleton.SpawnManager == null)
			{
				return null;
			}
			if (decksOwner != singleton)
			{
				Decks.Clear();
				decksOwner = singleton;
			}
			Decks.TryGetValue(id, out var value);
			int frameCount = Time.frameCount;
			if (value != null && value.CheckedFrame == frameCount)
			{
				if (!(value.Deck != null))
				{
					return null;
				}
				return value;
			}
			if (!singleton.SpawnManager.SpawnedObjects.TryGetValue(id, out var value2) || value2 == null || !value2.TryGetComponent<HayInventoryWorldItem>(out var component))
			{
				if (value != null)
				{
					Decks.Remove(id);
				}
				return null;
			}
			if (value == null || value.Deck != component)
			{
				if (Decks.Count > 4096)
				{
					Decks.Clear();
				}
				value = new DeckPaths
				{
					Deck = component
				};
				Decks[id] = value;
				Rebuild(value);
			}
			else if (!IsCurrent(value))
			{
				Rebuild(value);
			}
			value.CheckedFrame = frameCount;
			return value;
		}

		private static bool IsCurrent(DeckPaths entry)
		{
			HayInventoryWorldItem deck = entry.Deck;
			if (deck == null || !deck.transform.localToWorldMatrix.Equals(entry.Pose) || entry.Reversed != BeltLiftDirection.IsDown(deck))
			{
				return false;
			}
			for (int i = 0; i < entry.Segments.Count; i++)
			{
				ConveyorCornerFlowSegment conveyorCornerFlowSegment = entry.Segments[i];
				if (conveyorCornerFlowSegment == null || !conveyorCornerFlowSegment.isActiveAndEnabled || conveyorCornerFlowSegment.LocalPath != entry.Sources[i])
				{
					return false;
				}
			}
			if (entry.Segments.Count <= 0)
			{
				return Time.unscaledTime < entry.RetryAt;
			}
			return true;
		}

		private static void Rebuild(DeckPaths entry)
		{
			Rebuilds++;
			HayInventoryWorldItem deck = entry.Deck;
			entry.Segments.Clear();
			entry.Sources.Clear();
			entry.Paths.Clear();
			entry.Shapes.Clear();
			entry.Pose = deck.transform.localToWorldMatrix;
			entry.Reversed = BeltLiftDirection.IsDown(deck);
			entry.RetryAt = Time.unscaledTime + 0.5f;
			entry.RebuiltFrame = Time.frameCount;
			SegmentScratch.Clear();
			deck.GetComponentsInChildren(includeInactive: false, SegmentScratch);
			for (int i = 0; i < SegmentScratch.Count && i <= 255; i++)
			{
				ConveyorCornerFlowSegment conveyorCornerFlowSegment = SegmentScratch[i];
				Vector3[] localPath = conveyorCornerFlowSegment.LocalPath;
				entry.Segments.Add(conveyorCornerFlowSegment);
				entry.Sources.Add(localPath);
				entry.Paths.Add(AlphaPolyline.FromLocal(conveyorCornerFlowSegment.transform.localToWorldMatrix, localPath, conveyorCornerFlowSegment.AlongPath != entry.Reversed));
				entry.Shapes.Add(AlphaBeltRideMath.Shape(conveyorCornerFlowSegment.gameObject.name, (localPath != null) ? localPath.Length : 0, conveyorCornerFlowSegment.AlongPath));
			}
			SegmentScratch.Clear();
		}

		internal static bool TryDescribe(HayInventoryWorldItem deck, ConveyorCornerFlowSegment segment, out byte index, out byte shape, out AlphaPolyline path)
		{
			index = (shape = 0);
			path = null;
			if (deck == null || segment == null || !deck.IsSpawned)
			{
				return false;
			}
			DeckPaths deckPaths = Find(deck.NetworkObjectId);
			if (deckPaths == null || deckPaths.Deck != deck)
			{
				return false;
			}
			int num = deckPaths.Segments.IndexOf(segment);
			if (num < 0 && deckPaths.RebuiltFrame != Time.frameCount)
			{
				Rebuild(deckPaths);
				num = deckPaths.Segments.IndexOf(segment);
			}
			if (num < 0)
			{
				return false;
			}
			index = (byte)num;
			shape = deckPaths.Shapes[num];
			path = deckPaths.Paths[num];
			return path != null;
		}

		internal static void DescribeServer(ref ConveyorRideState next, HayInventoryWorldItem deck, Collider surface, float speed, bool centering, byte alignment, in ConveyorRideState published)
		{
			if (!(deck == null) && !(surface == null) && UsesSegmentFlow(deck.Tool) && surface.TryGetComponent<ConveyorCornerFlowSegment>(out var component) && TryDescribe(deck, component, out var index, out var shape, out var path))
			{
				if (deck.NetworkManager != null)
				{
					AlphaBeltRideMath.UseTickRate(deck.NetworkManager.NetworkConfig.TickRate);
				}
				float num = AlphaBeltRideMath.QuantizeStart(AlphaBeltRideMath.Project(path, next.Position));
				float num2 = AlphaBeltRideMath.QuantizeSpeed(speed);
				int num3 = alignment & 3;
				if (centering)
				{
					num3 |= 4;
				}
				if (num2 == 0f && ((centering && Mathf.Abs(AlphaBeltRideMath.Lateral(path, num, next.Position)) > 0.002f) || (alignment != 0 && Quaternion.Angle(next.Rotation, AlphaBeltRideMath.AlignedRotation(path, num, alignment)) > 0.2f)))
				{
					num3 |= 8;
				}
				AlphaRidePath next2 = new AlphaRidePath
				{
					Deck = deck.NetworkObjectId,
					Segment = index,
					Shape = shape,
					Start = num,
					Speed = num2
				};
				next2.Flags = (byte)(num3 | (Classify(in published, in next2) << 4));
				next.Path = next2;
			}
		}

		private static int Classify(in ConveyorRideState published, in AlphaRidePath next)
		{
			if (!published.Riding)
			{
				return 1;
			}
			AlphaRidePath path = published.Path;
			if (path.IsSet && (path.Deck != next.Deck || path.Segment != next.Segment))
			{
				return 2;
			}
			float num = (path.IsSet ? path.Speed : new Vector2(published.Velocity.x, published.Velocity.z).magnitude);
			if (num == 0f && next.Speed > 0f)
			{
				return 4;
			}
			if (num > 0f && next.Speed == 0f)
			{
				return 3;
			}
			if (!path.IsSet)
			{
				return 2;
			}
			return 5;
		}

		internal static void Note(in ConveyorRideState state)
		{
			if (state.Path.IsSet)
			{
				Events[state.Path.Kind]++;
			}
		}

		internal static bool IsInsideSegment(in AlphaRidePath ride)
		{
			if (TryResolve(in ride, out var path) && ride.Start >= 0.05f)
			{
				return ride.Start <= path.Length - 0.05f;
			}
			return false;
		}

		internal static bool Diverges(in ConveyorRideState published, in ConveyorRideState candidate, double now)
		{
			double maximumExtrapolation = 7.5;
			float num = 0.04f;
			for (int i = 0; i < TransferHorizon.Length; i++)
			{
				double time = now + TransferHorizon[i];
				if ((published.PositionAt(time, maximumExtrapolation) - candidate.PositionAt(time, maximumExtrapolation)).sqrMagnitude > num * num || Quaternion.Angle(published.RotationAt(time, maximumExtrapolation), candidate.RotationAt(time, maximumExtrapolation)) > 5f)
				{
					return true;
				}
			}
			return false;
		}

		private static long BaseUnits(long baseTicks)
		{
			return (long)Math.Floor((double)baseTicks / 8192.0 * (double)AlphaBeltRideMath.TickRate) * 256;
		}

		internal static void WriteTime(FastBufferWriter writer, double time, long baseTicks)
		{
			long value = AlphaBeltRideMath.TimeUnits(time, AlphaBeltRideMath.TickRate) - BaseUnits(baseTicks);
			BytePacker.WriteValueBitPacked(writer, (int)Math.Clamp(value, -2147483648L, 2147483647L));
		}

		internal static double ReadTime(FastBufferReader reader, long baseTicks)
		{
			ByteUnpacker.ReadValueBitPacked(reader, out int value);
			return AlphaBeltRideMath.TimeFromUnits(BaseUnits(baseTicks) + value, AlphaBeltRideMath.TickRate);
		}

		internal static void WritePath(FastBufferWriter writer, in AlphaRidePath ride)
		{
			BytePacker.WriteValueBitPacked(writer, ride.Deck);
			writer.WriteValueSafe(in ride.Segment, default(FastBufferWriter.ForPrimitives));
			writer.WriteValueSafe(in ride.Shape, default(FastBufferWriter.ForPrimitives));
			writer.WriteValueSafe(in ride.Flags, default(FastBufferWriter.ForPrimitives));
			writer.WriteValueSafe<ushort>(AlphaBeltRideMath.EncodeStart(ride.Start), default(FastBufferWriter.ForPrimitives));
			writer.WriteValueSafe<ushort>(AlphaBeltRideMath.EncodeSpeed(ride.Speed), default(FastBufferWriter.ForPrimitives));
			EntriesWritten++;
		}

		internal static AlphaRidePath ReadPath(FastBufferReader reader)
		{
			ByteUnpacker.ReadValueBitPacked(reader, out ulong value);
			reader.ReadValueSafe(out byte value2, default(FastBufferWriter.ForPrimitives));
			reader.ReadValueSafe(out byte value3, default(FastBufferWriter.ForPrimitives));
			reader.ReadValueSafe(out byte value4, default(FastBufferWriter.ForPrimitives));
			reader.ReadValueSafe(out ushort value5, default(FastBufferWriter.ForPrimitives));
			reader.ReadValueSafe(out ushort value6, default(FastBufferWriter.ForPrimitives));
			EntriesRead++;
			return new AlphaRidePath
			{
				Deck = value,
				Segment = value2,
				Shape = value3,
				Flags = value4,
				Start = AlphaBeltRideMath.DecodeStart(value5),
				Speed = AlphaBeltRideMath.DecodeSpeed(value6)
			};
		}

		internal static string Report()
		{
			return $"alpha belt events enter={Events[1]} transfer={Events[2]} " + $"stop={Events[3]} start={Events[4]} resync={Events[5]} " + $"written={EntriesWritten} read={EntriesRead} unresolved={Unresolved} rebuilds={Rebuilds} decks={Decks.Count}";
		}
	}
}
