using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class HayHeightfield : IHayHeights
	{
		public readonly struct Marker
		{
			public readonly int Id;

			public readonly int Cell;

			public readonly int UnitsBelow;

			public Marker(int id, int cell, int unitsBelow)
			{
				Id = id;
				Cell = cell;
				UnitsBelow = unitsBelow;
			}
		}

		public delegate bool GroundSampler(Vector3 point, out float height);

		private readonly Dictionary<int, Marker> markers = new Dictionary<int, Marker>();

		private readonly Dictionary<int, List<int>> cellMarkers = new Dictionary<int, List<int>>();

		private readonly List<int> markerScratch = new List<int>();

		private readonly List<int> planTake = new List<int>();

		private readonly List<int> planCutTops = new List<int>();

		private int[] planShares = new int[64];

		private readonly List<int> evenCutMarkers = new List<int>();

		private const uint FormatMagic = 1497450576u;

		private const int FormatVersion = 1;

		private bool[] replicaChanged;

		private readonly List<int> replicaChangedList = new List<int>();

		private int replicaChangedHead;

		private readonly object serializationGate = new object();

		private MemoryStream serializationScratch;

		private byte[] serializationVarints;

		private int serializationLength;

		public const int UnitsPerPiece = 64;

        // The room reserves existing bottom units. No extra pieces or separate save ledger.
        internal Dictionary<int,int> roomFloor;
        internal bool roomOccupied;
        int Sheltered(int cell) => roomFloor != null && roomFloor.TryGetValue(cell,out int floor)
            ? Math.Min(units[cell],floor) : 0;
        int Reserved(int cell) => roomOccupied ? 0 : Sheltered(cell);
        int Available(int cell) => units[cell] - Reserved(cell);

        internal long LimitOutdoorRemoval(long requested)
        {
            if (roomFloor == null || roomOccupied) return requested;
            long remaining = TotalUnits;
            foreach (int cell in roomFloor.Keys) remaining -= Sheltered(cell);
            return Math.Min(requested,remaining / UnitsPerPiece);
        }

		public const float CellSize = 0.2f;

		public const int ChunkCells = 32;

		public const float DefaultSkirt = 6f;

		public const float DefaultLooseSlopeDegrees = 40f;

		public const float DefaultPackedSlopeDegrees = 70f;

		public const float CrestLimit = 0.1f;

		public const float BuiltSlopeDegrees = 62f;

		public const float DigLoosenDepth = 0f;

		private const byte BlockedFlag = 1;

		private static readonly int[] NeighborX = new int[8] { 1, -1, 0, 0, 1, 1, -1, -1 };

		private static readonly int[] NeighborZ = new int[8] { 0, 0, 1, -1, 1, -1, 1, -1 };

		private readonly int[] units;

		private float[] ground;

		private readonly int[] loose;

		private readonly byte[] flags;

		private readonly int[] queue;

		private readonly bool[] queued;

		private int queueHead;

		private int queueCount;

		private readonly bool[] dirtyChunks;

		private readonly List<int> dirtyChunkList = new List<int>();

		private readonly int[] excessScratch = new int[8];

		private readonly int[] neighborOffsets;

		private readonly int chunksPerSide;

		private float looseSlopeDegrees = 40f;

		private float packedSlopeDegrees = 70f;

		private int looseStep;

		private int looseDiagonalStep;

		private int packedStep;

		private int packedDiagonalStep;

		private int crestStep;

		private static readonly Vector2[] SingleDome = new Vector2[1] { Vector2.zero };

		internal const float MaximumGroundRise = 40f;

		internal const float MaximumGroundDrop = 40f;

		public const float RayHayDepth = 0.005f;

		private readonly List<int> crumbDonorCells = new List<int>();

		private readonly List<int> crumbDonorShares = new List<int>();

		private int crumbCursor;

		private const int CrumbReachCells = 15;

		private const int MaximumThinSearchesPerSweep = 128;

		public int MarkerCount => markers.Count;

		public IEnumerable<Marker> Markers => markers.Values;

		public int PendingReplicaCells => replicaChangedList.Count - replicaChangedHead;

		public int Width { get; }

		public int ChunksPerSide => Width / 32;

		public int CellCount => Width * Width;

		public Vector3 Origin { get; }

		public Vector3 Center => Origin + new Vector3((float)Width * 0.2f * 0.5f, 0f, (float)Width * 0.2f * 0.5f);

		public float PiecesPerCubicMetre { get; }

		public float MetresPerUnit { get; }

		public long TotalUnits { get; private set; }

		public long TotalPieces => TotalUnits / 64;

		public int PendingSettleCells => queueCount;

		public bool IsSettling => queueCount > 0;

		public float LooseSlopeDegrees
		{
			get
			{
				return looseSlopeDegrees;
			}
			set
			{
				looseSlopeDegrees = Mathf.Clamp(value, 10f, 80f);
				RecomputeSteps();
			}
		}

		public float PackedSlopeDegrees
		{
			get
			{
				return packedSlopeDegrees;
			}
			set
			{
				packedSlopeDegrees = Mathf.Clamp(value, 10f, 89f);
				RecomputeSteps();
			}
		}

		public int GroundVersion { get; private set; }

		public bool FollowsGround => ground != null;

		public bool SetMarkerAt(int id, Vector3 world)
		{
			if (!TryCellAt(world, out var x, out var z))
			{
				return false;
			}
			int num = z * Width + x;
			if (units[num] <= 0 || IsBlocked(num))
			{
				return false;
			}
			SetMarker(id, num, Mathf.FloorToInt((world.y - Origin.y - GroundAt(num)) / MetresPerUnit));
			return true;
		}

		public void SetMarker(int id, int cell, int unitsBelow)
		{
			RemoveMarker(id);
			if ((uint)cell < (uint)units.Length)
			{
				unitsBelow = Mathf.Clamp(unitsBelow, 0, Mathf.Max(0, units[cell] - 1));
				markers[id] = new Marker(id, cell, unitsBelow);
				if (!cellMarkers.TryGetValue(cell, out var value))
				{
					value = (cellMarkers[cell] = new List<int>(2));
				}
				value.Add(id);
			}
		}

		internal void CollectMarkerIds(HashSet<int> ids){ foreach(int id in markers.Keys) ids.Add(id); }

        public bool TryGetMarker(int id, out Marker marker)
		{
			return markers.TryGetValue(id, out marker);
		}

		public bool RemoveMarker(int id)
		{
			if (!markers.TryGetValue(id, out var value))
			{
				return false;
			}
			markers.Remove(id);
			if (cellMarkers.TryGetValue(value.Cell, out var value2))
			{
				value2.Remove(id);
				if (value2.Count == 0)
				{
					cellMarkers.Remove(value.Cell);
				}
			}
			return true;
		}

		public Vector3 MarkerPosition(in Marker marker)
		{
			return CellCenter(marker.Cell % Width, marker.Cell / Width) + Vector3.up * (((float)marker.UnitsBelow + 0.5f) * MetresPerUnit);
		}

		public float HayAboveMarker(in Marker marker)
		{
			return (float)Mathf.Max(0, units[marker.Cell] - marker.UnitsBelow) * MetresPerUnit;
		}

		private void CutMarkers(int cell, int segmentBottom, int segmentTop, List<int> hitMarkers)
		{
			if (!cellMarkers.TryGetValue(cell, out var value))
			{
				return;
			}
			markerScratch.Clear();
			markerScratch.AddRange(value);
			int num = segmentTop - segmentBottom;
			foreach (int item in markerScratch)
			{
				Marker marker = markers[item];
				if (marker.UnitsBelow >= segmentBottom && marker.UnitsBelow < segmentTop)
				{
					RemoveMarker(item);
					hitMarkers?.Add(item);
				}
				else if (marker.UnitsBelow >= segmentTop)
				{
					markers[item] = new Marker(item, cell, marker.UnitsBelow - num);
				}
			}
		}

		private void SlideMarkers(int cell, int movingBottom, int neighbour, int neighbourTop, int received)
		{
			if (!cellMarkers.TryGetValue(cell, out var value))
			{
				return;
			}
			markerScratch.Clear();
			markerScratch.AddRange(value);
			foreach (int item in markerScratch)
			{
				Marker marker = markers[item];
				if (marker.UnitsBelow >= movingBottom)
				{
					int num = Mathf.Clamp(marker.UnitsBelow - movingBottom, 0, Mathf.Max(0, received - 1));
					SetMarker(item, neighbour, neighbourTop + num);
				}
			}
		}

		private void RelocateMarkersToNeighbour(int cell)
		{
			if (!cellMarkers.TryGetValue(cell, out var value))
			{
				return;
			}
			markerScratch.Clear();
			markerScratch.AddRange(value);
			int num = cell % Width;
			int num2 = cell / Width;
			for (int i = 1; i < Width; i++)
			{
				if (markerScratch.Count <= 0)
				{
					break;
				}
				for (int j = -i; j <= i; j++)
				{
					for (int k = -i; k <= i; k++)
					{
						int num3 = num + k;
						int num4 = num2 + j;
						if (num3 < 0 || num4 < 0 || num3 >= Width || num4 >= Width)
						{
							continue;
						}
						int num5 = num4 * Width + num3;
						if (IsBlocked(num5) || units[num5] <= 0 || markerScratch.Count == 0)
						{
							continue;
						}
						foreach (int item in markerScratch)
						{
							SetMarker(item, num5, units[num5] - 1);
						}
						markerScratch.Clear();
					}
				}
			}
		}

		public long PlanCapsule(Vector3 a, Vector3 b, float radius, int maxPieces, List<int> cells, List<int> shares)
		{
			cells.Clear();
			shares.Clear();
			if (maxPieces <= 0 || radius <= 0f)
			{
				return 0L;
			}
			a -= Origin;
			b -= Origin;
			float num = radius + 0.2f;
			int num2 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - num) / 0.2f));
			int num3 = Mathf.Min(Width - 1, Mathf.FloorToInt((Mathf.Max(a.x, b.x) + num) / 0.2f));
			int num4 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.z, b.z) - num) / 0.2f));
			int num5 = Mathf.Min(Width - 1, Mathf.FloorToInt((Mathf.Max(a.z, b.z) + num) / 0.2f));
			if (num2 > num3 || num4 > num5)
			{
				return 0L;
			}
			planTake.Clear();
			planCutTops.Clear();
			long num6 = GatherCapsuleCut(a, b, radius, num2, num3, num4, num5, cells, planTake, planCutTops);
			long num7 = Math.Min(maxPieces, num6 / 64) * 64;
			if (num7 <= 0)
			{
				cells.Clear();
				return 0L;
			}
			if (planShares.Length < cells.Count)
			{
				planShares = new int[Mathf.NextPowerOfTwo(cells.Count)];
			}
			ShareCutExactly(planTake, num6, num7, planShares);
			for (int i = 0; i < cells.Count; i++)
			{
				shares.Add(planShares[i]);
			}
			return num7;
		}

		private long GatherCapsuleCut(Vector3 a, Vector3 b, float radius, int minX, int maxX, int minZ, int maxZ, List<int> cells, List<int> take, List<int> cutTops, Dictionary<int,int> roverFloors = null, float retainedFraction = 0f)
		{
			long num = 0L;
			for (int i = minZ; i <= maxZ; i++)
			{
				for (int j = minX; j <= maxX; j++)
				{
					int num2 = i * Width + j;
					if (units[num2] <= 0 || IsBlocked(num2))
					{
						continue;
					}
					float px = ((float)j + 0.5f) * 0.2f;
					float pz = ((float)i + 0.5f) * 0.2f;
					if (!CapsuleColumnInterval(px, pz, a, b, radius, out var low, out var high))
					{
						continue;
					}
					float num3 = GroundAt(num2);
					low -= num3;
                    high -= num3;
                    if(suspended.TryGetValue(num2,out var roof))
                    {
                        low-=Mathf.Clamp(low-roof.floor,0,roof.remaining);
                        high-=Mathf.Clamp(high-roof.floor,0,roof.remaining);
                    }
                    if(openings.TryGetValue(num2,out var opening))
                    {
                        float floor=opening.floor*MetresPerUnit, gap=opening.gap*MetresPerUnit;
                        low -= Mathf.Clamp(low-floor,0,gap);
                        high -= Mathf.Clamp(high-floor,0,gap);
                    }
					float b2 = (float)units[num2] * MetresPerUnit;
					if (retainedFraction > 0f && !roverFloors.ContainsKey(num2))
                        roverFloors.Add(num2, Mathf.CeilToInt(units[num2] * retainedFraction));
                    if(roverFloors!=null) low=Mathf.Max(low,RoverFloor(num2,roverFloors)*MetresPerUnit);
                    int reserved = Reserved(num2);
                    if (reserved > 0) low = Mathf.Max(low,reserved * MetresPerUnit);
                    float num4 = Mathf.Min(high, b2) - Mathf.Max(low, 0f);
					if (!(num4 <= 0f))
					{
						int num5 = Mathf.Min(units[num2]-reserved, Mathf.FloorToInt(num4 / MetresPerUnit));
						if (num5 > 0)
						{
							int item = Mathf.Clamp(Mathf.CeilToInt(Mathf.Min(high, b2) / MetresPerUnit), num5, units[num2]);
							cells.Add(num2);
							take.Add(num5);
							cutTops.Add(item);
							num += num5;
						}
					}
				}
			}
			return num;
		}

		private static void ShareCutExactly(List<int> take, long available, long wanted, int[] shares)
		{
			int count = take.Count;
			long num = 0L;
			for (int i = 0; i < count; i++)
			{
				shares[i] = (int)(take[i] * wanted / available);
				num += shares[i];
			}
			int num2 = 0;
			while (num < wanted)
			{
				if (take[num2] - shares[num2] > 0)
				{
					shares[num2]++;
					num++;
				}
				num2 = (num2 + 1) % count;
			}
		}

		public long RemovePiecesEvenly(long pieces)
		{
			if (pieces <= 0)
			{
				return 0L;
			}
			long num = 0L;
			for (int i = 0; i < units.Length; i++)
			{
				if (units[i] > 0 && !IsBlocked(i))
				{
					num += Available(i);
                }
            }
            long num2 = Math.Min(pieces * 64, roomFloor == null || roomOccupied ? num : num / 64 * 64);
			if (num2 <= 0)
			{
				return 0L;
			}
			long num3 = 0L;
			for (int j = 0; j < units.Length; j++)
			{
				if (units[j] > 0 && !IsBlocked(j))
				{
					num3 += TakeOffTop(j, (int)Math.Min(Available(j), Available(j) * num2 / num));
				}
			}
			int num4 = 0;
			int num5 = 0;
			while (num3 < num2 && num5 < 2 * units.Length)
			{
				if (Available(num4) > 0 && !IsBlocked(num4))
				{
					num3 += TakeOffTop(num4, 1);
				}
				num4 = (num4 + 1) % units.Length;
				num5++;
			}
			TotalUnits -= num3;
			return num3 / 64;
		}

		private int TakeOffTop(int cell, int amount)
		{
			if (amount <= 0)
			{
				return 0;
			}
			int num = units[cell];
			evenCutMarkers.Clear();
			CutMarkers(cell, num - amount, num, evenCutMarkers);
			RemoveFromColumn(cell, amount, num);
			foreach (int evenCutMarker in evenCutMarkers)
			{
				SetMarker(evenCutMarker, cell, units[cell] - 1);
			}
			if (units[cell] <= 0 && evenCutMarkers.Count > 0)
			{
				RelocateMarkersToNeighbour(cell);
			}
			EnqueueWithNeighbors(cell);
			return amount;
		}

		public void DrainChangedCells(List<int> destination, int maximum)
		{
			destination.Clear();
			while (replicaChangedHead < replicaChangedList.Count && destination.Count < maximum)
			{
				int num = replicaChangedList[replicaChangedHead++];
				replicaChanged[num] = false;
				destination.Add(num);
			}
			if (replicaChangedHead >= replicaChangedList.Count)
			{
				replicaChangedList.Clear();
				replicaChangedHead = 0;
			}
		}

		public void ClearReplicaChanges()
		{
			foreach (int replicaChanged in replicaChangedList)
			{
				this.replicaChanged[replicaChanged] = false;
			}
			replicaChangedList.Clear();
			replicaChangedHead = 0;
		}

		public void ApplyReplicatedCell(int cell, int value)
		{
			if ((uint)cell < (uint)units.Length && value >= 0 && units[cell] != value)
			{
				TotalUnits += value - units[cell];
				units[cell] = value;
				if (loose[cell] > value)
				{
					loose[cell] = value;
				}
				MarkDirty(cell);
			}
		}

		private void NoteReplicaChange(int cell)
		{
			if (replicaChanged == null)
			{
				replicaChanged = new bool[units.Length];
			}
			if (!replicaChanged[cell])
			{
				replicaChanged[cell] = true;
				replicaChangedList.Add(cell);
			}
		}

		public byte[] ToBytes(bool serverState)
		{
			lock (serializationGate)
			{
				if (serializationScratch == null)
				{
					serializationScratch = new MemoryStream();
				}
				serializationScratch.SetLength(0L);
				using (BinaryWriter writer = new BinaryWriter(serializationScratch, Encoding.UTF8, leaveOpen: true))
				{
					WriteFields(writer, serverState);
				}
				using MemoryStream memoryStream = new MemoryStream();
				using (DeflateStream deflateStream = new DeflateStream(memoryStream, serverState ? System.IO.Compression.CompressionLevel.Fastest : System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
				{
					deflateStream.Write(serializationScratch.GetBuffer(), 0, (int)serializationScratch.Length);
				}
				return memoryStream.ToArray();
			}
		}

		private void PutVarint(uint value)
		{
			if (serializationLength + 5 > serializationVarints.Length)
			{
				Array.Resize(ref serializationVarints, serializationVarints.Length * 2);
			}
			byte[] array = serializationVarints;
			while (value >= 128)
			{
				array[serializationLength++] = (byte)(value | 0x80);
				value >>= 7;
			}
			array[serializationLength++] = (byte)value;
		}

		private void PutInt32(int value)
		{
			if (serializationLength + 4 > serializationVarints.Length)
			{
				Array.Resize(ref serializationVarints, serializationVarints.Length * 2);
			}
			serializationVarints[serializationLength++] = (byte)value;
			serializationVarints[serializationLength++] = (byte)(value >> 8);
			serializationVarints[serializationLength++] = (byte)(value >> 16);
			serializationVarints[serializationLength++] = (byte)(value >> 24);
		}

		private void PutSparse(int[] values)
		{
			int num = 0;
			for (int i = 0; i < values.Length; i++)
			{
				if (values[i] != 0)
				{
					num++;
				}
			}
			PutVarint((uint)num);
			int num2 = 0;
			for (int j = 0; j < values.Length; j++)
			{
				if (values[j] != 0)
				{
					PutVarint((uint)(j - num2));
					PutVarint((uint)values[j]);
					num2 = j;
				}
			}
		}

		private void WriteFields(BinaryWriter writer, bool serverState)
		{
			writer.Write(1497450576u);
			writer.Write(openings.Count==0 ? 1 : 2);
            writer.Write(serverState);
			writer.Write(Width);
			writer.Write(Origin.x);
			writer.Write(Origin.y);
			writer.Write(Origin.z);
			writer.Write(PiecesPerCubicMetre);
			writer.Write(looseSlopeDegrees);
			writer.Write(packedSlopeDegrees);
			writer.Write(TotalUnits);
			if (serializationVarints == null)
			{
				serializationVarints = new byte[262144];
			}
			serializationLength = 0;
			int[] array = units;
			for (int i = 0; i < array.Length; i += Width)
			{
				int num = 0;
				for (int j = i; j < i + Width; j++)
				{
					PutVarint(ZigZag(array[j] - num));
					num = array[j];
				}
			}
			if (serverState)
			{
				PutSparse(loose);
				int num2 = 0;
				for (int k = 0; k < flags.Length; k++)
				{
					if (IsBlocked(k))
					{
						num2++;
					}
				}
				PutVarint((uint)num2);
				int num3 = 0;
				for (int l = 0; l < flags.Length; l++)
				{
					if (IsBlocked(l))
					{
						PutVarint((uint)(l - num3));
						num3 = l;
					}
				}
				PutVarint((uint)markers.Count);
				foreach (Marker value in markers.Values)
				{
					PutInt32(value.Id);
					PutVarint((uint)value.Cell);
					PutVarint((uint)value.UnitsBelow);
				}
			}
			writer.Write(serializationVarints, 0, serializationLength);
            if(openings.Count>0){
                writer.Write(openings.Count);
                foreach(var c in openings){writer.Write(c.Key);writer.Write(c.Value.floor);writer.Write(c.Value.gap);}
            }
			serializationLength = 0;
		}

		public static HayHeightfield FromBytes(byte[] data)
		{
			if (data == null || data.Length < 8)
			{
				return null;
			}
			try
			{
				using MemoryStream stream = new MemoryStream(data);
				using DeflateStream stream2 = new DeflateStream(stream, CompressionMode.Decompress);
				using BufferedStream input = new BufferedStream(stream2, 65536);
				using BinaryReader binaryReader = new BinaryReader(input);
				if (binaryReader.ReadUInt32() != 1497450576)
				{
					return null;
				}
				int num = binaryReader.ReadInt32();
				if (num < 1 || num > 2)
				{
					return null;
				}
				bool flag = binaryReader.ReadBoolean();
				int num2 = binaryReader.ReadInt32();
				if (num2 <= 0 || num2 % 32 != 0 || num2 > 4096)
				{
					return null;
				}
				Vector3 origin = new Vector3(binaryReader.ReadSingle(), binaryReader.ReadSingle(), binaryReader.ReadSingle());
				float num3 = binaryReader.ReadSingle();
				if (!(num3 > 0f) || float.IsInfinity(num3))
				{
					return null;
				}
				HayHeightfield hayHeightfield = new HayHeightfield(num2, origin, num3);
				hayHeightfield.looseSlopeDegrees = binaryReader.ReadSingle();
				hayHeightfield.packedSlopeDegrees = binaryReader.ReadSingle();
				long num4 = binaryReader.ReadInt64();
				long num5 = 0L;
				int num6 = 0;
				for (int i = 0; i < hayHeightfield.units.Length; i++)
				{
					if (i % num2 == 0)
					{
						num6 = 0;
					}
					int num7 = num6 + UnZigZag(ReadVarint(binaryReader));
					if (num7 < 0)
					{
						return null;
					}
					hayHeightfield.units[i] = num7;
					num6 = num7;
					num5 += num7;
				}
				if (num5 != num4)
				{
					return null;
				}
				hayHeightfield.TotalUnits = num4;
				if (flag)
				{
					if (!ReadSparse(binaryReader, hayHeightfield.loose, hayHeightfield.units))
					{
						return null;
					}
					int num8 = (int)ReadVarint(binaryReader);
					int num9 = 0;
					for (int j = 0; j < num8; j++)
					{
						num9 += (int)ReadVarint(binaryReader);
						if ((uint)num9 >= (uint)hayHeightfield.flags.Length)
						{
							return null;
						}
						hayHeightfield.flags[num9] |= 1;
					}
					int num10 = (int)ReadVarint(binaryReader);
					for (int k = 0; k < num10; k++)
					{
						int id = binaryReader.ReadInt32();
						int num11 = (int)ReadVarint(binaryReader);
						int unitsBelow = (int)ReadVarint(binaryReader);
						if ((uint)num11 < (uint)hayHeightfield.units.Length)
						{
							hayHeightfield.SetMarker(id, num11, unitsBelow);
						}
					}
				}
				if(num==2){
                    int count=binaryReader.ReadInt32();
                    if(count<0 || count>hayHeightfield.CellCount)return null;
                    for(int i=0;i<count;i++){
                        int cell=binaryReader.ReadInt32(),floor=binaryReader.ReadInt32(),gap=binaryReader.ReadInt32();
                        if((uint)cell>=hayHeightfield.CellCount || floor<0 || floor>=hayHeightfield.units[cell] || gap<=0 || (long)gap+hayHeightfield.units[cell]>int.MaxValue)return null;
                        hayHeightfield.openings.Add(cell,(floor,gap));
                    }
                }
                hayHeightfield.RecomputeSteps();
                hayHeightfield.ClearDirty();
				hayHeightfield.ClearReplicaChanges();
				return hayHeightfield;
			}
			catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is ArgumentException || ex is OverflowException)
			{
				return null;
			}
		}

		private static void WriteSparse(BinaryWriter writer, int[] values)
		{
			int num = 0;
			for (int i = 0; i < values.Length; i++)
			{
				if (values[i] != 0)
				{
					num++;
				}
			}
			WriteVarint(writer, (uint)num);
			int num2 = 0;
			for (int j = 0; j < values.Length; j++)
			{
				if (values[j] != 0)
				{
					WriteVarint(writer, (uint)(j - num2));
					WriteVarint(writer, (uint)values[j]);
					num2 = j;
				}
			}
		}

		private static bool ReadSparse(BinaryReader reader, int[] values, int[] limits)
		{
			int num = (int)ReadVarint(reader);
			int num2 = 0;
			for (int i = 0; i < num; i++)
			{
				num2 += (int)ReadVarint(reader);
				if ((uint)num2 >= (uint)values.Length)
				{
					return false;
				}
				values[num2] = Mathf.Min((int)ReadVarint(reader), limits[num2]);
			}
			return true;
		}

		internal static uint ZigZag(int value)
		{
			return (uint)((value << 1) ^ (value >> 31));
		}

		internal static int UnZigZag(uint value)
		{
			return (int)((value >> 1) ^ (0 - (value & 1)));
		}

		internal static void WriteVarint(BinaryWriter writer, uint value)
		{
			while (value >= 128)
			{
				writer.Write((byte)(value | 0x80));
				value >>= 7;
			}
			writer.Write((byte)value);
		}

		internal static uint ReadVarint(BinaryReader reader)
		{
			uint num = 0u;
			for (int i = 0; i < 35; i += 7)
			{
				byte b = reader.ReadByte();
				num |= (uint)((b & 0x7F) << i);
				if ((b & 0x80) == 0)
				{
					return num;
				}
			}
			throw new InvalidDataException("Bad varint in a haystack.");
		}

		private HayHeightfield(int width, Vector3 origin, float piecesPerCubicMetre)
		{
			Width = width;
			Origin = origin;
			PiecesPerCubicMetre = piecesPerCubicMetre;
			MetresPerUnit = 1f / (64f * piecesPerCubicMetre * 0.2f * 0.2f);
			units = new int[width * width];
			loose = new int[width * width];
			flags = new byte[width * width];
			queue = new int[width * width];
			queued = new bool[width * width];
			dirtyChunks = new bool[ChunksPerSide * ChunksPerSide];
			neighborOffsets = new int[8]
			{
				1,
				-1,
				width,
				-width,
				width + 1,
				-width + 1,
				width - 1,
				-width - 1
			};
			chunksPerSide = width / 32;
			RecomputeSteps();
		}

		public static HayHeightfield Generate(Vector3 groundCenter, float radius, float height, int totalPieces, int seed, float skirt = 6f)
		{
			return GenerateDomes(groundCenter, SingleDome, radius, height, totalPieces, seed, skirt);
		}

		public static HayHeightfield GenerateMany(Vector3 groundCenter, IReadOnlyList<Vector3> pileCenters, float radius, float height, int totalPieces, int seed, float skirt = 6f)
		{
			Vector2[] array = new Vector2[Mathf.Max(1, pileCenters?.Count ?? 0)];
			int num = 0;
			while (pileCenters != null && num < pileCenters.Count)
			{
				array[num] = new Vector2(pileCenters[num].x - groundCenter.x, pileCenters[num].z - groundCenter.z);
				num++;
			}
			return GenerateDomes(groundCenter, array, radius, height, totalPieces, seed, skirt);
		}

		private static HayHeightfield GenerateDomes(Vector3 groundCenter, IReadOnlyList<Vector2> domes, float radius, float height, int totalPieces, int seed, float skirt)
		{
			radius = Mathf.Max(1f, radius);
			height = Mathf.Max(0.5f, height);
			totalPieces = Mathf.Max(1, totalPieces);
			float num = 0f;
			foreach (Vector2 dome in domes)
			{
				num = Mathf.Max(num, Mathf.Max(Mathf.Abs(dome.x), Mathf.Abs(dome.y)));
			}
			int num2 = Mathf.CeilToInt(2f * (num + radius * 1.08f + Mathf.Max(1f, skirt)) / 6.4f) * 32;
			float num3 = (float)num2 * 0.2f * 0.5f;
			double[] metres = DomeShape(num2, domes, radius, height, seed, out var volume);
			HayHeightfield hayHeightfield = new HayHeightfield(num2, groundCenter - new Vector3(num3, 0f, num3), (float)((double)totalPieces / Math.Max(1E-06, volume)));
			hayHeightfield.FillExactly(metres, (long)totalPieces * 64L);
			for (int i = 0; i < hayHeightfield.units.Length; i++)
			{
				if (hayHeightfield.units[i] > 0)
				{
					hayHeightfield.Enqueue(i);
				}
			}
			while (hayHeightfield.queueCount > 0)
			{
				hayHeightfield.Settle(int.MaxValue, shedLoose: false);
			}
			hayHeightfield.ClearDirty();
			hayHeightfield.ClearReplicaChanges();
			return hayHeightfield;
		}

		private static double[] DomeShape(int width, IReadOnlyList<Vector2> domes, float radius, float height, int seed, out double volume)
		{
			double[] array = new double[width * width];
			volume = 0.0;
			DomeShapeRows(array, width, domes, radius, height, seed, 0, width, ref volume);
			return array;
		}

		private static void DomeShapeRows(double[] shape, int width, IReadOnlyList<Vector2> domes, float radius, float height, int seed, int firstRow, int endRow, ref double volume)
		{
			float num = (float)width * 0.2f * 0.5f;
			for (int i = firstRow; i < endRow; i++)
			{
				for (int j = 0; j < width; j++)
				{
					float num2 = ((float)j + 0.5f) * 0.2f - num;
					float num3 = ((float)i + 0.5f) * 0.2f - num;
					double num4 = 0.0;
					for (int k = 0; k < domes.Count; k++)
					{
						int num5 = seed + k * 7919;
						float num6 = num2 - domes[k].x;
						float num7 = num3 - domes[k].y;
						float angle = Mathf.Atan2(num7, num6);
						float num8 = radius * Outline(angle, num5);
						float num9 = Mathf.Sqrt(num6 * num6 + num7 * num7);
						float num10 = num9 / num8;
						if (!(num10 >= 1f))
						{
							float num11 = 1f + 0.015f * ValueNoise(num6 / 3.5f, num7 / 3.5f, num5) + 0.004f * ValueNoise(num6 / 1.2f, num7 / 1.2f, num5 + 7);
							double val = height * Mathf.Sqrt(1f - num10 * num10) * num11;
							val = Math.Min(val, (num8 - num9) * Mathf.Tan(1.0821041f));
							num4 = Math.Max(num4, val);
						}
					}
					if (!(num4 <= 0.0))
					{
						shape[i * width + j] = num4;
						volume += num4 * 0.20000000298023224 * 0.20000000298023224;
					}
				}
			}
		}

		public double[] BuiltDomeShape(IReadOnlyList<Vector3> pileCenters, float radius, float height, int seed)
		{
			double[] array = new double[units.Length];
			BuiltDomeShapeRows(array, pileCenters, radius, height, seed, 0, Width);
			return array;
		}

		public void BuiltDomeShapeRows(double[] shape, IReadOnlyList<Vector3> pileCenters, float radius, float height, int seed, int firstRow, int rowCount)
		{
			if (shape == null || shape.Length != units.Length)
			{
				throw new ArgumentException("The shape needs one value per column.", "shape");
			}
			Vector2[] array = new Vector2[Mathf.Max(1, pileCenters?.Count ?? 0)];
			int num = 0;
			while (pileCenters != null && num < pileCenters.Count)
			{
				array[num] = new Vector2(pileCenters[num].x - Center.x, pileCenters[num].z - Center.z);
				num++;
			}
			double volume = 0.0;
			DomeShapeRows(shape, Width, array, Mathf.Max(1f, radius), Mathf.Max(0.5f, height), seed, Mathf.Clamp(firstRow, 0, Width), Mathf.Clamp(firstRow + rowCount, 0, Width), ref volume);
		}

		public void AddPiecesTowardShape(double[] shape, long pieces)
		{
			if (pieces <= 0)
			{
				return;
			}
			if (shape == null || shape.Length != units.Length)
			{
				AddPiecesEvenly(pieces);
				return;
			}
			long num = pieces * 64;
			long num2 = 0L;
			double num3 = 0.0;
			for (int i = 0; i < units.Length; i++)
			{
				if (shape[i] > 0.0 && !IsBlocked(i))
				{
					num3 += shape[i];
				}
				else
				{
					num2 += units[i];
				}
			}
			if (num3 <= 0.0)
			{
				AddPiecesEvenly(pieces);
				return;
			}
			double num4 = (double)Math.Max(0L, TotalUnits + num - num2) / num3;
			long[] array = new long[units.Length];
			long num5 = 0L;
			for (int j = 0; j < units.Length; j++)
			{
				if (!(shape[j] <= 0.0) && !IsBlocked(j))
				{
					long num6 = (long)(shape[j] * num4) - units[j];
					if (num6 > 0)
					{
						array[j] = num6;
						num5 += num6;
					}
				}
			}
			long num7 = 0L;
			if (num5 > 0)
			{
				long num8 = Math.Min(num, num5);
				for (int k = 0; k < units.Length; k++)
				{
					if (array[k] > 0)
					{
						long val = ((num8 == num5) ? array[k] : (array[k] * num8 / num5));
						val = Math.Min(val, 2147483647L - (long)units[k]);
						if (val > 0)
						{
							ChangeUnits(k, (int)val);
							EnqueueWithNeighbors(k);
							array[k] -= val;
							num7 += val;
						}
					}
				}
				int num9 = 0;
				int num10 = 0;
				while (num7 < num8 && num10 < 2 * units.Length)
				{
					if (array[num9] > 0)
					{
						ChangeUnits(num9, 1);
						EnqueueWithNeighbors(num9);
						array[num9]--;
						num7++;
					}
					num9 = (num9 + 1) % units.Length;
					num10++;
				}
			}
			long num11 = num - num7;
			if (num11 > 0)
			{
				long num12 = 0L;
				for (int l = 0; l < units.Length; l++)
				{
					if (!(shape[l] <= 0.0) && !IsBlocked(l))
					{
						long num13 = Math.Min((long)(shape[l] / num3 * (double)num11), 2147483647L - (long)units[l]);
						if (num13 > 0)
						{
							ChangeUnits(l, (int)num13);
							EnqueueWithNeighbors(l);
							num12 += num13;
						}
					}
				}
				int num14 = 0;
				while (num12 < num11)
				{
					if (!(shape[num14] <= 0.0) && !IsBlocked(num14))
					{
						ChangeUnits(num14, 1);
						EnqueueWithNeighbors(num14);
						num12++;
					}
					num14 = (num14 + 1) % units.Length;
				}
				num7 += num12;
			}
			TotalUnits += num7;
		}

		private void FillExactly(double[] metres, long targetUnits)
		{
			double num = MetresPerUnit;
			List<(double, int)> list = new List<(double, int)>();
			long num2 = 0L;
			for (int i = 0; i < units.Length; i++)
			{
				if (!(metres[i] <= 0.0))
				{
					double num3 = metres[i] / num;
					int num4 = (int)Math.Floor(num3);
					units[i] = num4;
					num2 += num4;
					list.Add((num3 - (double)num4, i));
				}
			}
			list.Sort(((double fraction, int index) a, (double fraction, int index) b) => (a.fraction == b.fraction) ? a.index.CompareTo(b.index) : b.fraction.CompareTo(a.fraction));
			long num5 = targetUnits - num2;
			int num6 = 0;
			while (num5 != 0L && list.Count > 0)
			{
				int item = list[num6].Item2;
				if (num5 > 0)
				{
					units[item]++;
					num5--;
				}
				else if (units[item] > 0)
				{
					units[item]--;
					num5++;
				}
				num6 = (num6 + 1) % list.Count;
			}
			TotalUnits = targetUnits;
		}

		public void FollowGround(GroundSampler sample)
		{
			if (sample == null)
			{
				return;
			}
			float[] array = new float[units.Length];
			for (int i = 0; i < Width; i++)
			{
				for (int j = 0; j < Width; j++)
				{
					Vector3 point = Origin + new Vector3(((float)j + 0.5f) * 0.2f, 0f, ((float)i + 0.5f) * 0.2f);
					array[i * Width + j] = ((sample(point, out var height) && float.IsFinite(height)) ? Mathf.Clamp(height - Origin.y, -40f, 40f) : 0f);
				}
			}
			ground = array;
			GroundVersion++;
			for (int k = 0; k < dirtyChunks.Length; k++)
			{
				if (!dirtyChunks[k])
				{
					dirtyChunks[k] = true;
					dirtyChunkList.Add(k);
				}
			}
		}

		public float GroundAt(int cell)
		{
			if (ground != null)
			{
				return ground[cell];
			}
			return 0f;
		}

		private float GroundSample(int x, int z)
		{
			if (ground != null)
			{
				return ground[Mathf.Clamp(z, 0, Width - 1) * Width + Mathf.Clamp(x, 0, Width - 1)];
			}
			return 0f;
		}

		public float GroundHeight(Vector3 world)
		{
			Bilinear(world, out var x, out var z, out var tx, out var tz);
			return Origin.y + Mathf.Lerp(Mathf.Lerp(GroundSample(x, z), GroundSample(x + 1, z), tx), Mathf.Lerp(GroundSample(x, z + 1), GroundSample(x + 1, z + 1), tx), tz);
		}

		public float HayDepth(Vector3 world)
		{
			Bilinear(world, out var x, out var z, out var tx, out var tz);
			return Mathf.Lerp(Mathf.Lerp(Sample(x, z), Sample(x + 1, z), tx), Mathf.Lerp(Sample(x, z + 1), Sample(x + 1, z + 1), tx), tz);
		}

		private void Bilinear(Vector3 world, out int x0, out int z0, out float tx, out float tz)
		{
			float num = (world.x - Origin.x) / 0.2f - 0.5f;
			float num2 = (world.z - Origin.z) / 0.2f - 0.5f;
			x0 = Mathf.FloorToInt(num);
			z0 = Mathf.FloorToInt(num2);
			tx = num - (float)x0;
			tz = num2 - (float)z0;
		}

		public int CellIndex(int x, int z)
		{
			return z * Width + x;
		}

		// For an undercut column, units[cell] remains the solid volume. The interval
        // [floor, floor + gap) is air. The remaining solid sits above the opening.
        // Removed units are charged once. Until settlement the empty span supports the roof.
        sealed class RoofSpan { internal float depth, remaining, along, floor; }
        readonly Dictionary<int,RoofSpan> suspended = new();
        internal void CopySuspendedRoof(byte[] mask)
        {
            Array.Clear(mask,0,mask.Length);
            foreach(var pair in suspended)
                if(pair.Value.remaining>0 && units[pair.Key]*MetresPerUnit>pair.Value.floor+.02f)
                    mask[pair.Key]=255;
        }
        internal readonly List<int> exposedCuts=new List<int>();
        internal bool cuttingRoof;
        internal Vector3 roofOrigin,roofAxis;
        float AirDepth(int cell) => suspended.Count!=0 && suspended.TryGetValue(cell,out var r) ? r.remaining : 0f;
        internal void SettleRoof(float time,float length)
        {
            foreach(var pair in suspended)
            {
                var r=pair.Value;
                float delay=Mathf.Clamp((length-Mathf.Floor(r.along/2)*2)*.022f,0,.60f);
                float t=Mathf.Clamp01((time-delay)/.34f);
                float next=r.depth*(1-t*t);
                if(next==r.remaining)continue;
                r.remaining=next;
                MarkDirty(pair.Key);
            }
            if(time>=1 && suspended.Count>0){
                float peak=0;
                foreach(var r in suspended.Values)peak=Mathf.Max(peak,r.depth);
                Debug.Log($"Roof settled cells={suspended.Count} peakDrop={peak:F3}m");
                suspended.Clear();
            }
        }
        internal readonly Dictionary<int,(int floor,int gap)> openings = new();
        internal float FloorDepth(int cell) => openings.TryGetValue(cell,out var opening)
            ? opening.floor * MetresPerUnit : HeightAt(cell);

        public int UnitsAt(int cell)
		{
			return units[cell];
		}

		public int LooseUnitsAt(int cell)
		{
			return loose[cell];
		}

		public float HeightAt(int cell)
		{
			return (float)units[cell] * MetresPerUnit + AirDepth(cell);
		}

		public float HeightAt(int x, int z)
		{
			return HeightAt(CellIndex(x,z));
		}

		internal void CopyChunkHeights(int chunk, float[] destination, int offset)
		{
			int num = chunksPerSide;
			int num2 = chunk % num * 32;
			int num3 = chunk / num * 32;
			float metresPerUnit = MetresPerUnit;
			int[] array = units;
			for (int i = 0; i < 32; i++)
			{
				int num4 = (num3 + i) * Width + num2;
				int num5 = offset + i * 32;
				for (int j = 0; j < 32; j++)
				{
					destination[num5 + j] = openings.Count == 0 && suspended.Count == 0 ? (float)array[num4+j]*metresPerUnit : FloorDepth(num4+j);
				}
			}
		}

		public float HeightOrZero(int x, int z)
		{
			return Sample(x, z);
		}

		public bool IsPacked(int cell)
		{
			return loose[cell] == 0;
		}

		public bool IsBlocked(int cell)
		{
			return (flags[cell] & 1) != 0;
		}

		public Vector3 CellCenter(int x, int z)
		{
			return Origin + new Vector3(((float)x + 0.5f) * 0.2f, GroundSample(x, z), ((float)z + 0.5f) * 0.2f);
		}

		public bool TryCellAt(Vector3 world, out int x, out int z)
		{
			x = Mathf.FloorToInt((world.x - Origin.x) / 0.2f);
			z = Mathf.FloorToInt((world.z - Origin.z) / 0.2f);
			if (x >= 0 && z >= 0 && x < Width)
			{
				return z < Width;
			}
			return false;
		}


        internal const float RoverCutDepth = 2f;
        private int[] beforeRover;
        private Dictionary<int,int> settlingFloors;
        private float roverSettlesUntil;
        internal void BeginRoverPass(Dictionary<int,int> floors)
        {
            beforeRover=(int[])units.Clone();
            settlingFloors=floors;
            roverSettlesUntil=Time.unscaledTime+30f;
        }
        private int RoverFloor(int cell,Dictionary<int,int> floors)
        {
            if(!floors.TryGetValue(cell,out int floor)){
                int original=beforeRover!=null && floors==settlingFloors ? beforeRover[cell] : units[cell];
                floor=Mathf.CeilToInt(original*.49f);
                floors.Add(cell,floor);
            }
            return floor;
        }
        internal bool PloughRoverLane(Vector3 nose, Vector3 right, Vector3 heapCenter,Dictionary<int,int> floors,bool train=false)
        {
            if (!TryCellAt(nose,out int cx,out int cz)) return false;
            // Lay excess straw back into the pile, beyond the bevel, so the lane stays open.
            Vector3 discharge = Vector3.Dot(heapCenter-nose,right)>=0 ? right : -right;
            Vector3 forward = Vector3.Cross(right,Vector3.up);
            bool changed=false;
            int rx=Mathf.CeilToInt((5.3f*Mathf.Abs(right.x)+1.6f*Mathf.Abs(forward.x))/CellSize)+1;
            int rz=Mathf.CeilToInt((5.3f*Mathf.Abs(right.z)+1.6f*Mathf.Abs(forward.z))/CellSize)+1;
            for(int z=Mathf.Max(0,cz-rz);z<=Mathf.Min(Width-1,cz+rz);z++)
            for(int x=Mathf.Max(0,cx-rx);x<=Mathf.Min(Width-1,cx+rx);x++){
                int cell=z*Width+x;
                if(units[cell]==0 || IsBlocked(cell))continue;
                var world=CellCenter(x,z);
                var offset=world-nose;
                float lateral=Mathf.Abs(Vector3.Dot(offset,right));
                float along=Vector3.Dot(offset,forward);
                if(lateral>=5.3f || along < -1.6f || along > 1.6f)continue;
                int keep=Mathf.RoundToInt(Mathf.Max(0,lateral-3.6f)*2.8f/MetresPerUnit);
                if(train){
                    // Overlapping samples should not repeatedly halve the remaining height.
                    if(!floors.TryGetValue(~cell,out int trainFloor)){
                        int previousKeep=Mathf.Max(keep,Mathf.RoundToInt(units[cell]*.12f));
                        trainFloor=units[cell]-Mathf.Max(0,units[cell]-previousKeep)/2;
                        floors[~cell]=trainFloor;
                    }
                    keep=Mathf.Max(keep,trainFloor);
                } else keep=Mathf.Max(keep,RoverFloor(cell,floors));
                keep=Mathf.Max(keep,Sheltered(cell));
                int move=units[cell]-keep;
                if(move<=0)continue;
                var landing=train ? world + right*(Vector3.Dot(offset,right)>=0 ? 1f : -1f)*7f : world+discharge*12f;
                if(!TryCellAt(landing,out int tx,out int tz))continue;
                int target=tz*Width+tx;
                if(IsBlocked(target))continue;
                if(train){
                    // Fan the displaced hay across the shoulder instead of stacking a vertical wall.
                    var dir=right*(Vector3.Dot(offset,right)>=0 ? 1f : -1f);
                    int ceiling=units[cell]+Mathf.CeilToInt(1.5f/MetresPerUnit);
                    for(int band=0;band<12 && move>0;band++){
                        var deposit=landing+dir*band;
                        if(!TryCellAt(deposit,out int dx,out int dz))continue;
                        int dest=dz*Width+dx;
                        if(IsBlocked(dest))continue;
                        int amount=Mathf.Min(move,Mathf.Min(Mathf.Max(0,ceiling-units[dest]),Mathf.Max(1,(units[cell]-keep+3)/4)));
                        if(amount==0)continue;
                        SlideMarkers(cell,units[cell]-amount,dest,units[dest],amount);
                        ChangeUnits(cell,-amount);ChangeUnits(dest,amount);
                        move-=amount;changed=true;
                    }
                    loose[cell]=Mathf.Min(loose[cell],units[cell]);
                    continue;
                }
                SlideMarkers(cell,keep,target,units[target],move);
                loose[cell]=Mathf.Min(loose[cell],keep);
                ChangeUnits(cell,-move);
                ChangeUnits(target,move);
                changed=true;
            }
            return changed;
        }
		internal float HighestSurfaceHeight()
		{
			float highest = Origin.y;
			for (int cell = 0; cell < units.Length; cell++)
			{
				if (units[cell] == 0) continue;
				int gap = openings.TryGetValue(cell, out var opening) ? opening.gap : 0;
				float surface = Origin.y + GroundAt(cell) + (units[cell] + (float)gap) * MetresPerUnit;
				highest = Mathf.Max(highest, surface);
			}
			return highest;
		}

		internal float OdditySupport(Vector3 world)
        {
            // Inside a tunnel use its floor, not the hay above the opening.
            if (openings.Count != 0 && TryCellAt(world, out int x, out int z))
            {
                int cell = CellIndex(x, z);
                if (openings.TryGetValue(cell, out var cut))
                {
                    float ground = Origin.y + GroundAt(cell);
                    float floor = ground + cut.floor * MetresPerUnit;
                    return world.y < floor + cut.gap * MetresPerUnit
                        ? floor : ground + (units[cell] + cut.gap) * MetresPerUnit;
                }
            }
            return SurfaceHeight(world);
        }

        public float SurfaceHeight(Vector3 world)
		{
			return GroundHeight(world) + HayDepth(world);
		}

		private float Sample(int x, int z)
		{
			if (x >= 0 && z >= 0 && x < Width && z < Width)
			{
				return HeightAt(z*Width+x);
			}
			return 0f;
		}

		public bool InHay(Vector3 point)
		{
			if(openings.Count>0 && TryCellAt(point,out int x,out int z) && openings.TryGetValue(CellIndex(x,z),out var cut))
            {
                float height=(point.y-Origin.y-GroundAt(CellIndex(x,z)))/MetresPerUnit;
                return height <= cut.floor || (height >= cut.floor+cut.gap && height <= units[CellIndex(x,z)]+cut.gap);
            }
            float num = HayDepth(point);
			if (num > 0.005f)
			{
				return point.y <= GroundHeight(point) + num;
			}
			return false;
		}

		public bool Raycast(Ray ray, float maxDistance, out Vector3 hit)
		{
			hit = default;
			Vector3 normalized = ray.direction.normalized;
			float num = 0.1f;
			float num2 = 0f;
			bool flag = true;
			float num3 = 0f;
			while (true)
			{
				bool flag2 = num3 >= maxDistance;
				if (flag2)
				{
					num3 = maxDistance;
				}
				Vector3 point = ray.origin + normalized * num3;
				bool flag3 = !InHay(point);
				if ((!flag3 && num3 > 0f) & flag)
				{
					float num4 = num2;
					float num5 = num3;
					for (int i = 0; i < 16; i++)
					{
						float num6 = (num4 + num5) * 0.5f;
						if (!InHay(ray.origin + normalized * num6))
						{
							num4 = num6;
						}
						else
						{
							num5 = num6;
						}
					}
					hit = ray.origin + normalized * num5;
					return true;
				}
				if (flag2)
				{
					break;
				}
				flag = flag3;
				num2 = num3;
				num3 += num;
			}
			return false;
		}

		public int RemoveCapsule(Vector3 a, Vector3 b, float radius, int maxPieces, float loosenReach = -1f, float loosenDepth = 0f, List<int> hitMarkers = null)
			=> RemoveCapsule(a, b, radius, maxPieces, loosenReach, loosenDepth, hitMarkers, false);

		private readonly List<int> capsuleCells = new List<int>();
		private readonly List<int> capsuleTake = new List<int>();
		private readonly List<int> capsuleTops = new List<int>();
		private int[] capsuleShares = Array.Empty<int>();

		internal int RemoveCapsule(Vector3 a, Vector3 b, float radius, int maxPieces, float loosenReach, float loosenDepth, List<int> hitMarkers, bool halfYield, Dictionary<int,int> roverFloors = null, float retainedFraction = 0f, bool sideCut = false)
		{
			if (maxPieces <= 0 || radius <= 0f)
			{
				return 0;
			}
			a -= Origin;
			b -= Origin;
			if (loosenReach < 0f)
			{
				loosenReach = 0.2f;
			}
			float num = radius + loosenReach;
			int num2 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - num) / 0.2f));
			int num3 = Mathf.Min(Width - 1, Mathf.FloorToInt((Mathf.Max(a.x, b.x) + num) / 0.2f));
			int num4 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.z, b.z) - num) / 0.2f));
			int num5 = Mathf.Min(Width - 1, Mathf.FloorToInt((Mathf.Max(a.z, b.z) + num) / 0.2f));
			if (num2 > num3 || num4 > num5)
			{
				return 0;
			}
			var list = capsuleCells;
			var take = capsuleTake;
			var cutTops = capsuleTops;
			list.Clear(); take.Clear(); cutTops.Clear();
			long num6 = GatherCapsuleCut(a, b, radius, num2, num3, num4, num5, list, take, cutTops, roverFloors, retainedFraction);
			long num7 = Math.Min(maxPieces, num6 / 64) * 64;
			if (halfYield)
			{
				num7 = num7 / 128 * 64;
				if (num7 == 0) return 0;
			}
			int num8 = (int)num6;
			int num9;
			if (num7 == 0L && num8 > 0 && roverFloors==null)
			{
				num9 = (TryPlanCrumbCompletion(list, 64 - num8) ? 1 : 0);
				if (num9 != 0)
				{
					num7 = num6;
				}
			}
			else
			{
				num9 = 0;
			}
			if (num7 > 0)
			{
				TakeExactly(list, take, cutTops, num6, num7, hitMarkers, sideCut, Origin.y+(a.y+b.y)*.5f);
			}
			if (num9 != 0)
			{
				CompleteCrumbPiece();
				num7 += 64 - num8;
			}
			Loosen(a, b, num, Mathf.Max(0, Mathf.RoundToInt(loosenDepth / MetresPerUnit)), num2, num3, num4, num5);
			return (int)(num7 / 64);
		}

		public float SkimRadius(int pieces, float depth = 0.08f)
		{
			return Mathf.Clamp(Mathf.Sqrt((float)Mathf.Max(1, pieces) / (PiecesPerCubicMetre * MathF.PI * depth)), 0.1f, 0.6f);
		}

		public int RemoveSurfaceLayer(Vector3 center, float radius, int maxPieces, List<int> hitMarkers = null)
		{
			List<int> list = new List<int>();
			List<int> list2 = new List<int>();
			long num = PlanSurfaceLayer(center, radius, maxPieces, list, list2);
			if (num <= 0)
			{
				return 0;
			}
			int num2 = (int)(num % 64);
			if (num2 > 0 && !TryPlanCrumbCompletion(list, 64 - num2))
			{
				return 0;
			}
			for (int i = 0; i < list.Count; i++)
			{
				if (list2[i] > 0)
				{
					int num3 = units[list[i]];
					CutMarkers(list[i], num3 - list2[i], num3, hitMarkers);
					RemoveFromColumn(list[i], list2[i], num3);
					EnqueueWithNeighbors(list[i]);
				}
			}
			TotalUnits -= num;
			if (num2 > 0)
			{
				CompleteCrumbPiece();
				num += 64 - num2;
			}
			return (int)(num / 64);
		}

		public long PlanSurfaceLayer(Vector3 center, float radius, int maxPieces, List<int> cells, List<int> shares)
		{
			cells.Clear();
			shares.Clear();
			if (maxPieces <= 0 || radius <= 0f)
			{
				return 0L;
			}
			Vector3 vector = center - Origin;
			int num = Mathf.Max(0, Mathf.FloorToInt((vector.x - radius) / 0.2f));
			int num2 = Mathf.Min(Width - 1, Mathf.FloorToInt((vector.x + radius) / 0.2f));
			int num3 = Mathf.Max(0, Mathf.FloorToInt((vector.z - radius) / 0.2f));
			int num4 = Mathf.Min(Width - 1, Mathf.FloorToInt((vector.z + radius) / 0.2f));
			if (num > num2 || num3 > num4)
			{
				return 0L;
			}
			List<double> weights = new List<double>();
			double num5 = 0.0;
			long num6 = 0L;
			for (int i = num3; i <= num4; i++)
			{
				for (int j = num; j <= num2; j++)
				{
					int num7 = i * Width + j;
					if (Available(num7) > 0 && !IsBlocked(num7))
					{
						float num8 = ((float)j + 0.5f) * 0.2f - vector.x;
						float num9 = ((float)i + 0.5f) * 0.2f - vector.z;
						float num10 = (num8 * num8 + num9 * num9) / (radius * radius);
						if (!(num10 >= 1f))
						{
							double num11 = 1.0 - (double)num10;
							cells.Add(num7);
							weights.Add(num11);
							num5 += num11;
							num6 += Available(num7);
						}
					}
				}
			}
			if (cells.Count == 0)
			{
				return 0L;
			}
			long num12 = Math.Min((long)maxPieces * 64L, num6 / 64 * 64);
			if (num12 == 0L && num6 > 0 && TryPlanCrumbCompletion(cells, 64 - (int)num6))
			{
				num12 = num6;
			}
			if (num12 <= 0)
			{
				cells.Clear();
				return 0L;
			}
			long num13 = 0L;
			for (int k = 0; k < cells.Count; k++)
			{
				shares.Add((int)Math.Min(Available(cells[k]), (long)((double)num12 * weights[k] / num5)));
				num13 += shares[k];
			}
			List<int> list = new List<int>(cells.Count);
			for (int l = 0; l < cells.Count; l++)
			{
				list.Add(l);
			}
			list.Sort((int a, int b) => weights[b].CompareTo(weights[a]));
			int num14 = 0;
			while (num13 < num12)
			{
				int index = list[num14];
				if (shares[index] < Available(cells[index]))
				{
					shares[index]++;
					num13++;
				}
				num14 = (num14 + 1) % list.Count;
			}
			return num12;
		}

		public int RemoveSphere(Vector3 center, float radius, int maxPieces = int.MaxValue)
		{
			return RemoveCapsule(center, center, radius, maxPieces, radius * 0.5f, radius * 0.2f);
		}

		private bool TryFindCrumbDonor(List<int> grabbed, out int donor)
		{
			donor = -1;
			int num = 128;
			for (int i = 0; i < units.Length; i++)
			{
				if (units[i] > num && !IsBlocked(i) && !cellMarkers.ContainsKey(i) && !grabbed.Contains(i))
				{
					num = units[i];
					donor = i;
				}
			}
			return donor >= 0;
		}

		private bool TryPlanCrumbCompletion(List<int> grabbed, int amount)
		{
			crumbDonorCells.Clear();
			crumbDonorShares.Clear();
			if (amount <= 0)
			{
				return true;
			}
			if (TryFindCrumbDonor(grabbed, out var donor))
			{
				crumbDonorCells.Add(donor);
				crumbDonorShares.Add(amount);
				return true;
			}
			if (grabbed.Count == 0)
			{
				return false;
			}
			int num = 0;
			int num2 = 0;
			foreach (int item in grabbed)
			{
				num += item % Width;
				num2 += item / Width;
			}
			num /= grabbed.Count;
			num2 /= grabbed.Count;
			int left = amount;
			for (int i = 0; i < Width; i++)
			{
				if (left <= 0)
				{
					break;
				}
				for (int j = -i; j <= i; j++)
				{
					if (left <= 0)
					{
						break;
					}
					TakeCrumbShare(grabbed, num + j, num2 - i, ref left);
					if (i > 0)
					{
						TakeCrumbShare(grabbed, num + j, num2 + i, ref left);
					}
				}
				for (int k = -i + 1; k <= i - 1; k++)
				{
					if (left <= 0)
					{
						break;
					}
					TakeCrumbShare(grabbed, num - i, num2 + k, ref left);
					TakeCrumbShare(grabbed, num + i, num2 + k, ref left);
				}
			}
			if (left <= 0)
			{
				return true;
			}
			crumbDonorCells.Clear();
			crumbDonorShares.Clear();
			return false;
		}

		private void TakeCrumbShare(List<int> grabbed, int x, int z, ref int left)
		{
			if (left > 0 && x >= 0 && z >= 0 && x < Width && z < Width)
			{
				int num = z * Width + x;
				if (units[num] > 0 && !IsBlocked(num) && !cellMarkers.ContainsKey(num) && !grabbed.Contains(num))
				{
					int num2 = Mathf.Min(Available(num), left);
                    if (num2 == 0) return;
					crumbDonorCells.Add(num);
					crumbDonorShares.Add(num2);
					left -= num2;
				}
			}
		}

		private void CompleteCrumbPiece()
		{
			for (int i = 0; i < crumbDonorCells.Count; i++)
			{
				int num = crumbDonorCells[i];
				int num2 = crumbDonorShares[i];
				if (num2 > 0)
				{
					RemoveFromColumn(num, num2, units[num]);
					EnqueueWithNeighbors(num);
					TotalUnits -= num2;
				}
			}
			crumbDonorCells.Clear();
			crumbDonorShares.Clear();
		}

		private void TakeExactly(List<int> cells, List<int> take, List<int> cutTops, long available, long wanted, List<int> hitMarkers, bool sideCut = false, float cutY = 0)
		{
			if (capsuleShares.Length < cells.Count) Array.Resize(ref capsuleShares, Mathf.NextPowerOfTwo(cells.Count));
			var array = capsuleShares;
			ShareCutExactly(take, available, wanted, array);
			for (int i = 0; i < cells.Count; i++)
			{
				if (array[i] > 0)
				{
					CutMarkers(cells[i], cutTops[i] - array[i], cutTops[i], hitMarkers);
					int cell = cells[i], amount = array[i], top = cutTops[i];
                    bool hadOpening = openings.TryGetValue(cell,out var opening);
                    bool retainRoof = sideCut && (hadOpening || (units[cell]-top)*MetresPerUnit >= .06f);
                    // Once the cut reaches daylight the remaining column is the floor.
                    // There is no unsupported roof to keep aloft or settle later.
                    bool openSky=cuttingRoof && (units[cell]-top)*MetresPerUnit<.03f;
                    if(openSky){suspended.Remove(cell);exposedCuts.Add(cell);}
                    if(cuttingRoof && !openSky && units[cell]>amount && !openings.ContainsKey(cell)){
                        if(!suspended.TryGetValue(cell,out var span)){
                            var center=CellCenter(cell%Width,cell/Width);
                            span=new RoofSpan{along=Vector3.Dot(center-roofOrigin,roofAxis)};
                            suspended.Add(cell,span);
                        }
                        span.floor=span.depth==0 ? (top-amount)*MetresPerUnit : Mathf.Min(span.floor,(top-amount)*MetresPerUnit);
                        span.depth+=amount*MetresPerUnit;
                        span.remaining=span.depth;
                    }
                    RemoveFromColumn(cell, amount, top);
                    if (retainRoof && units[cell]>0)
                    {
                        int mid=Mathf.RoundToInt((cutY-Origin.y-GroundAt(cell))/MetresPerUnit);
                        int floor=hadOpening ? Mathf.Max(0,opening.floor-amount/2) : Mathf.Clamp(mid-amount/2,0,units[cell]-1);
                        if(floor<units[cell]) openings[cell]=(floor,opening.gap+amount);
                    }
				}
			}
			TotalUnits -= wanted;
		}

		private void RemoveFromColumn(int cell, int amount, int segmentTop)
		{
			if (amount > 0)
			{
				int b = units[cell] - loose[cell];
				int b2 = Mathf.Max(0, segmentTop - Mathf.Max(segmentTop - amount, b));
				loose[cell] -= Mathf.Min(loose[cell], b2);
				ChangeUnits(cell, -amount);
				if (loose[cell] > units[cell])
				{
					loose[cell] = units[cell];
				}
			}
		}

		private int RoomForDeposit(int cell)
        {
            int gap = openings.TryGetValue(cell, out var opening) ? opening.gap : 0;
            return int.MaxValue - units[cell] - gap;
        }

        // Keep the column format compatible with existing saves. Move excess volume
        // into other writable columns before a local 32-bit column could overflow.
        private long SpreadExcessUnits(long excess, int start, bool looseHay)
        {
            long left = excess;
            int cell = start;
            for (int i = 0; left > 0 && i < units.Length; i++)
            {
                if (!IsBlocked(cell))
                {
                    int accepted = (int)Math.Min(left, RoomForDeposit(cell));
                    if (looseHay) AddLoose(cell, accepted);
                    else ChangeUnits(cell, accepted);
                    left -= accepted;
                }
                if (++cell == units.Length) cell = 0;
            }
            return excess - left;
        }

        internal void AddPackedRidge(IReadOnlyList<(int cell, int units)> columns, long requestedUnits, int pieces)
		{
			long available = (long)pieces * UnitsPerPiece;
			long weight = 0;
			long distributed = 0;
            long excess = 0;
			foreach (var column in columns)
			{
				weight += column.units;
				long target = weight == requestedUnits ? available : (long)((double)weight * available / requestedUnits);
				long share = target - distributed;
                int added = (int)Math.Min(share, RoomForDeposit(column.cell));
                excess += share - added;
				// AirDrop deposits an already shaped, packed ridge.
				ChangeUnits(column.cell, added);
				distributed = target;
			}
			TotalUnits += distributed - excess;
            if (excess > 0) TotalUnits += SpreadExcessUnits(excess, columns[0].cell, false);
		}

		public void AddPieces(Vector3 world, float radius, int pieces)
		{
			if (pieces <= 0)
			{
				return;
			}
			List<int> list = new List<int>();
			radius = Mathf.Max(0.2f, radius);
			if (!TryCellAt(world, out var x, out var z))
			{
				return;
			}
			int num = Mathf.CeilToInt(radius / 0.2f);
			for (int i = z - num; i <= z + num; i++)
			{
				for (int j = x - num; j <= x + num; j++)
				{
					if (j >= 0 && i >= 0 && j < Width && i < Width && !IsBlocked(i * Width + j))
					{
						float num2 = ((float)j + 0.5f) * 0.2f - (world.x - Origin.x);
						float num3 = ((float)i + 0.5f) * 0.2f - (world.z - Origin.z);
						if (num2 * num2 + num3 * num3 <= radius * radius)
						{
							list.Add(i * Width + j);
						}
					}
				}
			}
			if (list.Count != 0)
			{
				long num4 = (long)pieces * 64L;
                long excess = 0;
				for (int k = 0; k < list.Count; k++)
				{
					long share = num4 / list.Count + (k < num4 % list.Count ? 1 : 0);
                    int accepted = (int)Math.Min(share, RoomForDeposit(list[k]));
                    AddLoose(list[k], accepted);
                    excess += share - accepted;
				}
				TotalUnits += num4 - excess;
                if (excess > 0) TotalUnits += SpreadExcessUnits(excess, list[0], true);
			}
		}

		public void AddPiecesEvenly(long pieces)
		{
			if (pieces <= 0)
			{
				return;
			}
			long num = pieces * 64;
			long num2 = 0L;
			for (int i = 0; i < units.Length; i++)
			{
				if (units[i] > 0 && !IsBlocked(i))
				{
					num2 += units[i];
				}
			}
			if (num2 <= 0)
			{
				float radius = Mathf.Max(1f, Mathf.Sqrt((float)pieces / (PiecesPerCubicMetre * MathF.PI)));
				AddPieces(Center, radius, (int)Math.Min(2147483647L, pieces));
				return;
			}
			long num3 = 0L;
			for (int j = 0; j < units.Length; j++)
			{
				if (units[j] > 0 && !IsBlocked(j))
				{
					int num4 = (int)Math.Min(RoomForDeposit(j), (double)units[j] * num / num2);
					if (num4 > 0)
					{
						ChangeUnits(j, num4);
						EnqueueWithNeighbors(j);
						num3 += num4;
					}
				}
			}
			int num5 = 0;
			while (num3 < num && num5 < units.Length)
			{
				if (units[num5] > 0 && !IsBlocked(num5) && RoomForDeposit(num5) > 0)
				{
					ChangeUnits(num5, 1);
					EnqueueWithNeighbors(num5);
					num3++;
				}
				num5++;
			}
			TotalUnits += num3 + SpreadExcessUnits(num - num3, 0, false);
		}

		private void AddLoose(int cell, int amount)
		{
			if (amount > 0)
			{
				loose[cell] += amount;
				ChangeUnits(cell, amount);
				EnqueueWithNeighbors(cell);
			}
		}

		public bool TryPlaceFootprint(int minX, int minZ, int maxX, int maxZ)
		{
			minX = Mathf.Clamp(minX, 0, Width - 1);
			maxX = Mathf.Clamp(maxX, 0, Width - 1);
			minZ = Mathf.Clamp(minZ, 0, Width - 1);
			maxZ = Mathf.Clamp(maxZ, 0, Width - 1);
			for (int i = minZ; i <= maxZ; i++)
			{
				for (int j = minX; j <= maxX; j++)
				{
					int num = i * Width + j;
					if (units[num] >= 64 || IsBlocked(num))
					{
						return false;
					}
				}
			}
			Block(minX, minZ, maxX, maxZ);
			return true;
		}

		public void ReleaseFootprint(int minX, int minZ, int maxX, int maxZ)
		{
			for (int i = Mathf.Max(0, minZ); i <= Mathf.Min(Width - 1, maxZ); i++)
			{
				for (int j = Mathf.Max(0, minX); j <= Mathf.Min(Width - 1, maxX); j++)
				{
					int num = i * Width + j;
					flags[num] &= 254;
					EnqueueWithNeighbors(num);
				}
			}
		}

		public int SetBlockedCells(HashSet<int> cells)
		{
			int num = 0;
			for (int i = 0; i < flags.Length; i++)
			{
				bool flag = cells?.Contains(i) ?? false;
				if (flag == IsBlocked(i))
				{
					continue;
				}
				num++;
				if (!flag)
				{
					flags[i] &= 254;
					EnqueueWithNeighbors(i);
					continue;
				}
				flags[i] |= 1;
				int num2 = units[i];
				if (num2 > 0)
				{
					int num3 = NearestOpenCell(i);
					if (num3 < 0)
					{
						flags[i] &= 254;
						num--;
						continue;
					}
					int neighbourTop = units[num3];
					RemoveFromColumn(i, num2, num2);
					AddLoose(num3, num2);
					SlideMarkers(i, 0, num3, neighbourTop, num2);
				}
			}
			return num;
		}

		public int SweepCovered(IReadOnlyList<int> covered, ISet<int> coveredSet, int maxUnits, int budget, ref int cursor)
		{
			if (covered == null || covered.Count == 0 || budget <= 0)
			{
				return 0;
			}
			int num = 0;
			for (int i = 0; i < budget && i < covered.Count; i++)
			{
				if (cursor >= covered.Count)
				{
					cursor = 0;
				}
				int num2 = covered[cursor++];
				if ((uint)num2 >= (uint)units.Length || IsBlocked(num2))
				{
					continue;
				}
				int num3 = units[num2];
				if (num3 > 0 && num3 <= maxUnits && Sheltered(num2)==0)
				{
					int num4 = NearestOpenCell(num2, coveredSet);
					if (num4 >= 0)
					{
						int neighbourTop = units[num4];
						RemoveFromColumn(num2, num3, num3);
						AddLoose(num4, num3);
						SlideMarkers(num2, 0, num4, neighbourTop, num3);
						num++;
					}
				}
			}
			return num;
		}

		private int NearestOpenCell(int cell)
		{
			return NearestOpenCell(cell, null);
		}

		private int NearestOpenCell(int cell, ISet<int> avoid)
		{
			int num = cell % Width;
			int num2 = cell / Width;
			int num3 = -1;
			int num4 = int.MaxValue;
			for (int i = 1; i < Width; i++)
			{
				if (num3 >= 0)
				{
					break;
				}
				for (int j = -i; j <= i; j++)
				{
					for (int k = -i; k <= i; k++)
					{
						if (Mathf.Max(Mathf.Abs(k), Mathf.Abs(j)) != i)
						{
							continue;
						}
						int num5 = num + k;
						int num6 = num2 + j;
						if (num5 >= 0 && num6 >= 0 && num5 < Width && num6 < Width)
						{
							int num7 = num6 * Width + num5;
							if (!IsBlocked(num7) && units[num7] < num4 && (avoid == null || !avoid.Contains(num7)))
							{
								num3 = num7;
								num4 = units[num7];
							}
						}
					}
				}
			}
			return num3;
		}

		private void Block(int minX, int minZ, int maxX, int maxZ)
		{
			long num = 0L;
			for (int i = minZ; i <= maxZ; i++)
			{
				for (int j = minX; j <= maxX; j++)
				{
					int num2 = i * Width + j;
					num += units[num2];
					RelocateMarkersToNeighbour(num2);
					RemoveFromColumn(num2, units[num2], units[num2]);
					flags[num2] |= 1;
				}
			}
			if (num <= 0)
			{
				return;
			}
			for (int k = 1; k < Width; k++)
			{
				List<int> list = new List<int>();
				for (int l = minZ - k; l <= maxZ + k; l++)
				{
					for (int m = minX - k; m <= maxX + k; m++)
					{
						if (m >= 0 && l >= 0 && m < Width && l < Width && (m <= minX - k || m >= maxX + k || l <= minZ - k || l >= maxZ + k))
						{
							int num3 = l * Width + m;
							if (!IsBlocked(num3))
							{
								list.Add(num3);
							}
						}
					}
				}
				if (list.Count != 0)
				{
					for (int n = 0; n < list.Count; n++)
					{
						AddLoose(list[n], (int)(num / list.Count + ((n < num % list.Count) ? 1 : 0)));
					}
					break;
				}
			}
		}

		public int Settle(int visitBudget)
		{
			return Settle(visitBudget, shedLoose: true);
		}

		public int SettleStep(int visitBudget)
		{
			return Settle(Mathf.Min(visitBudget, queueCount), shedLoose: true);
		}

		private int occupiedX = -100, occupiedZ = -100;
        private void UpdateExcavationFootprint()
        {
            int nextX=-100,nextZ=-100;
            var view=FarmBroadcastView.LocalView;
            var director=HaystackDirector.ActiveLocalDirector;
            if(view && director && director.IsServer && director.PhysicsHay==this){
                Vector3 feet=view.transform.position;
                if(TryCellAt(feet,out int x,out int z) && Mathf.Abs(SurfaceHeight(feet)-feet.y)<2.5f){
                    const float reach=3.5f;
                    float rim=Mathf.Min(SurfaceHeight(feet+Vector3.left*reach),SurfaceHeight(feet+Vector3.right*reach),
                        SurfaceHeight(feet+Vector3.forward*reach),SurfaceHeight(feet+Vector3.back*reach));
                    if(rim>feet.y+2f){nextX=x;nextZ=z;}
                }
            }
            if(nextX==occupiedX && nextZ==occupiedZ)return;
            if(occupiedX>=0){
                for(int z=Mathf.Max(0,occupiedZ-5);z<=Mathf.Min(Width-1,occupiedZ+5);z++)
                for(int x=Mathf.Max(0,occupiedX-5);x<=Mathf.Min(Width-1,occupiedX+5);x++)Enqueue(z*Width+x);
            }
            occupiedX=nextX;occupiedZ=nextZ;
        }

		private int Settle(int visitBudget, bool shedLoose)
		{
            if(shedLoose)UpdateExcavationFootprint();
			int num = 0;
			int num2 = queue.Length;
			for (int i = 0; i < visitBudget && queueCount > 0; i++)
			{
				int num3 = queue[queueHead];
				if (++queueHead == num2)
				{
					queueHead = 0;
				}
				queueCount--;
				queued[num3] = false;
				int num4 = units[num3];
				if (num4 <= 0 || IsBlocked(num3))
				{
					continue;
				}
				int x = num3 % Width;
				int z = num3 / Width;
				int num5 = Mathf.Max(MaxExcess(num3, x, z, num4, packedStep, packedDiagonalStep), CrestExcess(x, z, num4));
				if (num5 > 0)
				{
					int num6 = Mathf.Min(num4 - loose[num3], (num5 + 1) / 2);
					if (!shedLoose)
					{
						if (MaxExcess(num3, x, z, num4, packedStep, packedDiagonalStep) > 0 || MaxExcess(num3, x, z, num4, looseStep, looseDiagonalStep) > 0)
						{
							Distribute(num3, x, z, num6, asLoose: false);
							num++;
						}
						continue;
					}
					loose[num3] += num6;
				}
				if (loose[num3] > 0)
				{
					int num7 = MaxExcess(num3, x, z, num4, looseStep, looseDiagonalStep);
					if (num7 > 0)
					{
						Distribute(num3, x, z, Mathf.Min(loose[num3], (num7 + 1) / 2), asLoose: true);
						num++;
					}
				}
			}
			return num;
		}

		private int CrestExcess(int x, int z, int height)
		{
			if (x > 0 && z > 0 && x < Width - 1 && z < Width - 1)
			{
				return CrestExcessInside(z * Width + x, height);
			}
			long num = 0L;
			int num2 = 0;
			int num3 = 0;
			for (int i = 0; i < 4; i++)
			{
				int num4 = x + NeighborX[i];
				int num5 = z + NeighborZ[i];
				int num6 = 0;
				if (num4 >= 0 && num5 >= 0 && num4 < Width && num5 < Width)
				{
					int num7 = num5 * Width + num4;
					if (IsBlocked(num7))
					{
						continue;
					}
					num6 = units[num7];
				}
				num += num6;
				num2++;
				num3 = Mathf.Max(num3, height - num6);
			}
			if (num2 == 0 || num3 <= looseStep)
			{
				return 0;
			}
			return height - (int)(num / num2) - crestStep;
		}

		private int CrestExcessInside(int cell, int height)
		{
			int[] array = neighborOffsets;
			int[] array2 = units;
			byte[] array3 = flags;
			long num = 0L;
			int num2 = 0;
			int num3 = 0;
			for (int i = 0; i < 4; i++)
			{
				int num4 = cell + array[i];
				if ((array3[num4] & 1) == 0)
				{
					int num5 = array2[num4];
					num += num5;
					num2++;
					if (height - num5 > num3)
					{
						num3 = height - num5;
					}
				}
			}
			if (num2 == 0 || num3 <= looseStep)
			{
				return 0;
			}
			return height - (int)(num / num2) - crestStep;
		}

		private int MaxExcess(int cell, int x, int z, int height, int straight, int diagonal)
		{
			if (x > 0 && z > 0 && x < Width - 1 && z < Width - 1)
			{
				return MaxExcessInside(cell, height, straight, diagonal);
			}
			int num = 0;
			for (int i = 0; i < 8; i++)
			{
				excessScratch[i] = 0;
				int num2 = x + NeighborX[i];
				int num3 = z + NeighborZ[i];
				if (num2 < 0 || num3 < 0 || num2 >= Width || num3 >= Width)
				{
					continue;
				}
				int num4 = num3 * Width + num2;
				if (IsBlocked(num4))
				{
					continue;
				}
				int num5 = height - units[num4] - ((i < 4) ? straight : diagonal);
				if (num5 > 0)
				{
					excessScratch[i] = num5;
					if (num5 > num)
					{
						num = num5;
					}
				}
			}
			return num;
		}

		private int MaxExcessInside(int cell, int height, int straight, int diagonal)
		{
			int[] array = excessScratch;
			int[] array2 = neighborOffsets;
			int[] array3 = units;
			byte[] array4 = flags;
			int num = 0;
			for (int i = 0; i < 8; i++)
			{
				int num2 = cell + array2[i];
				int num3 = (((array4[num2] & 1) == 0) ? (height - array3[num2] - ((i < 4) ? straight : diagonal)) : 0);
				if (num3 <= 0)
				{
					array[i] = 0;
					continue;
				}
				array[i] = num3;
				if (num3 > num)
				{
					num = num3;
				}
			}
			return num;
		}

		private void Distribute(int cell, int x, int z, int amount, bool asLoose)
        {
            if (roomFloor != null) amount = Math.Min(amount,units[cell]-Sheltered(cell));
            if(settlingFloors!=null){
                if(Time.unscaledTime>roverSettlesUntil){settlingFloors=null;beforeRover=null;}
                else if(settlingFloors.TryGetValue(cell,out int floor)){
                    amount=Mathf.Min(amount,units[cell]-floor);
                    if(amount<=0)return;
                }
            }

			if (amount <= 0)
			{
				return;
			}
			if(asLoose && Mathf.Abs(x-occupiedX)<=5 && Mathf.Abs(z-occupiedZ)<=5){
                bool open=false;
                for(int i=0;i<8;i++){
                    int dx=x+NeighborX[i]-occupiedX,dz=z+NeighborZ[i]-occupiedZ;
                    if(dx*dx+dz*dz<=16)excessScratch[i]=0;
                    open|=excessScratch[i]>0;
                }
                if(!open)return;
            }
            long num = 0L;
			int num2 = -1;
			for (int i = 0; i < 8; i++)
			{
				if (excessScratch[i] > 0)
				{
					num += excessScratch[i];
					if (num2 < 0 || excessScratch[i] > excessScratch[num2])
					{
						num2 = i;
					}
				}
			}
			int num3 = 0;
            // A single unit or a single outlet sends everything to the steepest neighbor.
            if (amount > 1 && num > excessScratch[num2])
            {
                for (int j = 0; j < 8; j++)
                {
                    if (j == num2 || excessScratch[j] <= 0) continue;
                    int share = (int)((long)amount * excessScratch[j] / num);
                    if (share == 0) continue;
                    GiveTo((z + NeighborZ[j]) * Width + x + NeighborX[j], share, asLoose);
                    num3 += share;
                }
            }
            int num5 = (z + NeighborZ[num2]) * Width + x + NeighborX[num2];
			int neighbourTop = units[num5];
			GiveTo(num5, amount - num3, asLoose);
			SlideMarkers(cell, units[cell] - amount, num5, neighbourTop, amount - num3);
			if (asLoose)
			{
				loose[cell] -= amount;
			}
			ChangeUnits(cell, -amount);
			EnqueueWithNeighbors(cell);
		}

		private void GiveTo(int cell, int amount, bool asLoose)
		{
			if (amount > 0)
			{
				if (asLoose)
				{
					loose[cell] += amount;
				}
				ChangeUnits(cell, amount);
				EnqueueWithNeighbors(cell);
			}
		}

		public void DrainDirtyChunks(List<int> destination)
		{
			destination.Clear();
			destination.AddRange(dirtyChunkList);
			ClearDirty();
		}

		public ulong HeightHash()
		{
			ulong num = 14695981039346656037uL;
			for (int i = 0; i < units.Length; i++)
			{
				num = (num ^ (uint)units[i]) * 1099511628211L;
			}
			return num;
		}

		public long CountUnits()
		{
			long num = 0L;
			for (int i = 0; i < units.Length; i++)
			{
				if (loose[i] < 0 || loose[i] > units[i])
				{
					return -1L;
				}
				num += units[i];
			}
			return num;
		}

		public int MaxExcessOverLimit()
		{
			int num = int.MinValue;
			for (int i = 0; i < Width; i++)
			{
				for (int j = 0; j < Width; j++)
				{
					int num2 = i * Width + j;
					if (units[num2] > 0 && !IsBlocked(num2))
					{
						num = Mathf.Max(num, MaxExcess(num2, j, i, units[num2], packedStep, packedDiagonalStep));
						if (loose[num2] > 0)
						{
							num = Mathf.Max(num, MaxExcess(num2, j, i, units[num2], looseStep, looseDiagonalStep));
						}
					}
				}
			}
			if (num != int.MinValue)
			{
				return num;
			}
			return 0;
		}

		internal int GiftPeak;
        internal string PeakHolder;
        internal RecoveryViewerGifts.Sender Contributor;

        private void ChangeUnits(int cell, int delta)
		{
			if (delta != 0)
			{
				units[cell] += delta;
                if (delta > 0 && Contributor != null)
                {
                    int height = Mathf.RoundToInt(HeightAt(cell) * 10f);
                    if (height > GiftPeak) { GiftPeak = height; PeakHolder = Contributor.Name; }
                }
                if(openings.TryGetValue(cell,out var cut) && units[cell]<=cut.floor) openings.Remove(cell);
				MarkDirty(cell);
				NoteReplicaChange(cell);
			}
		}

		public long ClearLeftoverCrumbs()
		{
			if (TotalUnits <= 0 || TotalUnits >= 64)
			{
				return 0L;
			}
			long num = 0L;
			for (int i = 0; i < units.Length; i++)
			{
				int num2 = units[i];
				if (num2 > 0 && !IsBlocked(i))
				{
					loose[i] = 0;
					ChangeUnits(i, -num2);
					num += num2;
				}
			}
			TotalUnits -= num;
			return num;
		}

		public int UnitsForHeight(float metres)
		{
			return Mathf.Max(1, Mathf.CeilToInt(metres / MetresPerUnit + 0.001f));
		}

		public int SweepCrumbs(int budget)
		{
			return SweepThinColumns(budget, Mathf.Max(1, Mathf.CeilToInt(0.005f / MetresPerUnit)), null);
		}

		public int SweepThinHay(int budget, float showHeight, ISet<int> avoid = null)
		{
			return SweepThinColumns(budget, UnitsForHeight(showHeight), avoid);
		}

		private int SweepThinColumns(int budget, int thinUnits, ISet<int> avoid)
		{
			int num = 0;
			int num2 = 0;
			for (int i = 0; i < budget; i++)
			{
				if (num2 >= 128)
				{
					break;
				}
				int num3 = crumbCursor;
				crumbCursor = (crumbCursor + 1) % units.Length;
				int num4 = units[num3];
				if (num4 <= 0 || num4 >= thinUnits || Sheltered(num3)>0 || IsBlocked(num3) || cellMarkers.ContainsKey(num3))
				{
					continue;
				}
				int num5 = num3 % Width;
				int num6 = num3 / Width;
				bool flag = false;
				for (int j = -1; j <= 1; j++)
				{
					if (flag)
					{
						break;
					}
					for (int k = -1; k <= 1; k++)
					{
						int num7 = num5 + k;
						int num8 = num6 + j;
						if (num7 >= 0 && num8 >= 0 && num7 < Width && num8 < Width && (k != 0 || j != 0))
						{
							int num9 = num8 * Width + num7;
							if (units[num9] >= thinUnits && (avoid == null || !avoid.Contains(num9)))
							{
								flag = true;
								break;
							}
						}
					}
				}
				if (flag)
				{
					continue;
				}
				num2++;
				int num10 = -1;
				int num11 = 0;
				bool flag2 = false;
				for (int l = 1; l <= 15; l++)
				{
					if (flag2)
					{
						break;
					}
					for (int m = -l; m <= l; m++)
					{
						for (int n = -l; n <= l; n++)
						{
							if (Mathf.Max(Mathf.Abs(n), Mathf.Abs(m)) != l)
							{
								continue;
							}
							int num12 = num5 + n;
							int num13 = num6 + m;
							if (num12 < 0 || num13 < 0 || num12 >= Width || num13 >= Width)
							{
								continue;
							}
							int num14 = num13 * Width + num12;
							int num15 = units[num14];
							if (IsBlocked(num14) || num15 <= 0 || (avoid != null && avoid.Contains(num14)))
							{
								continue;
							}
							if (num15 >= thinUnits)
							{
								if (!flag2 || num15 > num11)
								{
									num10 = num14;
									num11 = num15;
									flag2 = true;
								}
							}
							else if (!flag2 && (num15 > num4 || (num15 == num4 && num14 < num3)) && num15 > num11)
							{
								num10 = num14;
								num11 = num15;
							}
						}
					}
				}
				if (num10 >= 0)
				{
					ChangeUnits(num3, -num4);
					loose[num3] = 0;
					ChangeUnits(num10, num4);
					EnqueueWithNeighbors(num10);
					num++;
				}
			}
			return num;
		}

		public bool AnyColumnHolds(int minimumUnits, ISet<int> avoid = null)
		{
			for (int i = 0; i < units.Length; i++)
			{
				if (units[i] >= minimumUnits && !IsBlocked(i) && (avoid == null || !avoid.Contains(i)))
				{
					return true;
				}
			}
			return false;
		}

		public int GatherInto(int anchor, int depthUnits, ISet<int> avoid = null)
		{
			if ((uint)anchor >= (uint)units.Length)
			{
				return 0;
			}
			int num = ((!IsBlocked(anchor) && (avoid == null || !avoid.Contains(anchor))) ? anchor : NearestOpenCell(anchor, avoid));
			if (num < 0)
			{
				return 0;
			}
			long num2 = 0L;
			for (int i = 0; i < units.Length; i++)
			{
				if (units[i] > 0 && !IsBlocked(i))
				{
					num2 += Available(i);
				}
			}
			if (num2 <= 0)
			{
				return 0;
			}
			markerScratch.Clear();
			foreach (Marker value in markers.Values)
			{
				if (!IsBlocked(value.Cell) && value.UnitsBelow >= Reserved(value.Cell))
				{
					markerScratch.Add(value.Id);
				}
			}
			markerScratch.Sort();
			List<int> list = new List<int>(markerScratch);
			depthUnits = Mathf.Max(1, depthUnits);
			long num3 = Math.Max(1L, (num2 + depthUnits - 1) / depthUnits);
			int num4 = num % Width;
			int num5 = num / Width;
			List<(float, int)> list2 = new List<(float, int)>();
			int num6 = Mathf.CeilToInt(Mathf.Sqrt((float)num3 / MathF.PI)) + 1;
			while (true)
			{
				list2.Clear();
				for (int j = Mathf.Max(0, num5 - num6); j <= Mathf.Min(Width - 1, num5 + num6); j++)
				{
					for (int k = Mathf.Max(0, num4 - num6); k <= Mathf.Min(Width - 1, num4 + num6); k++)
					{
						int num7 = j * Width + k;
						if (!IsBlocked(num7) && (avoid == null || !avoid.Contains(num7)))
						{
							float num8 = k - num4;
							float num9 = j - num5;
							if (!(num8 * num8 + num9 * num9 > (float)(num6 * num6)))
							{
								list2.Add((num8 * num8 + num9 * num9, num7));
							}
						}
					}
				}
				if (list2.Count >= num3 || num6 >= Width)
				{
					break;
				}
				num6++;
			}
			list2.Sort(((float distance, int cell) a, (float distance, int cell) b) => (a.distance == b.distance) ? a.cell.CompareTo(b.cell) : a.distance.CompareTo(b.distance));
			int num10 = (int)Math.Min(list2.Count, num3);
			if (num10 <= 0)
			{
				return 0;
			}
			for (int num11 = 0; num11 < units.Length; num11++)
			{
				if (units[num11] > 0 && !IsBlocked(num11))
				{
					loose[num11] = 0;
					ChangeUnits(num11, -Available(num11));
					EnqueueWithNeighbors(num11);
				}
			}
			for (int num12 = 0; num12 < num10; num12++)
			{
				AddLoose(list2[num12].Item2, (int)(num2 / num10 + ((num12 < num2 % num10) ? 1 : 0)));
			}
			for (int num13 = 0; num13 < list.Count; num13++)
			{
				SetMarker(list[num13], num, units[num] - 1 - num13);
			}
			return num10;
		}

		private void MarkDirty(int cell)
		{
			int z = cell / Width;
			int x = cell - z * Width;
			int chunkX = x / ChunkCells;
			int chunkZ = z / ChunkCells;
			int chunk = chunkZ * chunksPerSide + chunkX;
			MarkChunkDirty(chunk);

			// Corner height samples straddle each chunk boundary.
            int dx = x % ChunkCells == 0 ? -1 : x % ChunkCells == ChunkCells - 1 ? 1 : 0;
            int dz = z % ChunkCells == 0 ? -1 : z % ChunkCells == ChunkCells - 1 ? 1 : 0;
            if (chunkX + dx < 0 || chunkX + dx >= chunksPerSide) dx = 0;
            if (chunkZ + dz < 0 || chunkZ + dz >= chunksPerSide) dz = 0;
            if (dx != 0) MarkChunkDirty(chunk + dx);
            if (dz != 0) MarkChunkDirty(chunk + dz * chunksPerSide);
            if (dx != 0 && dz != 0) MarkChunkDirty(chunk + dx + dz * chunksPerSide);
        }

        private void MarkChunkDirty(int chunk)
		{
			if (!dirtyChunks[chunk])
			{
				dirtyChunks[chunk] = true;
				dirtyChunkList.Add(chunk);
			}
		}

		private void ClearDirty()
		{
			foreach (int dirtyChunk in dirtyChunkList)
			{
				dirtyChunks[dirtyChunk] = false;
			}
			dirtyChunkList.Clear();
		}

		private void Loosen(Vector3 a, Vector3 b, float reach, int depthUnits, int minX, int maxX, int minZ, int maxZ)
		{
			for (int i = minZ; i <= maxZ; i++)
			{
				for (int j = minX; j <= maxX; j++)
				{
					int num = i * Width + j;
					float px = ((float)j + 0.5f) * 0.2f;
					float pz = ((float)i + 0.5f) * 0.2f;
					if (units[num] > 0 && !(HorizontalDistanceToSegmentSqr(px, pz, a, b) > reach * reach))
					{
						int num2 = Mathf.Min(units[num], Mathf.Max(loose[num], depthUnits));
						if (num2 != loose[num])
						{
							loose[num] = num2;
							MarkDirty(num);
						}
						EnqueueWithNeighbors(num);
					}
				}
			}
		}

		public void CheckEverywhere()
		{
			for (int i = 0; i < units.Length; i++)
			{
				if (units[i] > 0)
				{
					Enqueue(i);
				}
			}
		}

		private void Enqueue(int cell)
		{
			if (!queued[cell])
			{
				queued[cell] = true;
				int num = queueHead + queueCount;
				if (num >= queue.Length)
				{
					num -= queue.Length;
				}
				queue[num] = cell;
				queueCount++;
			}
		}

		private void EnqueueWithNeighbors(int cell)
		{
			Enqueue(cell);
			int num = cell / Width;
			int num2 = cell - num * Width;
			if (num2 > 0 && num > 0 && num2 < Width - 1 && num < Width - 1)
			{
				int[] array = neighborOffsets;
				for (int i = 0; i < 8; i++)
				{
					Enqueue(cell + array[i]);
				}
				return;
			}
			for (int j = 0; j < 8; j++)
			{
				int num3 = num2 + NeighborX[j];
				int num4 = num + NeighborZ[j];
				if (num3 >= 0 && num4 >= 0 && num3 < Width && num4 < Width)
				{
					Enqueue(num4 * Width + num3);
				}
			}
		}

		private void RecomputeSteps()
		{
			float num = Mathf.Tan(looseSlopeDegrees * (MathF.PI / 180f)) * 0.2f / MetresPerUnit;
			float num2 = Mathf.Tan(Mathf.Max(packedSlopeDegrees, looseSlopeDegrees) * (MathF.PI / 180f)) * 0.2f / MetresPerUnit;
			looseStep = Mathf.Max(1, Mathf.RoundToInt(num));
			looseDiagonalStep = Mathf.Max(1, Mathf.RoundToInt(num * 1.4142135f));
			packedStep = Mathf.Max(looseStep, Mathf.RoundToInt(num2));
			packedDiagonalStep = Mathf.Max(looseDiagonalStep, Mathf.RoundToInt(num2 * 1.4142135f));
			crestStep = Mathf.Max(1, Mathf.RoundToInt(0.1f / MetresPerUnit));
			if (units == null)
			{
				return;
			}
			for (int i = 0; i < units.Length; i++)
			{
				if (units[i] > 0)
				{
					Enqueue(i);
				}
			}
		}

		private static bool CapsuleColumnInterval(float px, float pz, Vector3 a, Vector3 b, float radius, out float low, out float high)
		{
			double dx = b.x - a.x, dz = b.z - a.z, dy = b.y - a.y;
			double x = px - a.x, z = pz - a.z;
			double horizontalLengthSq = dx * dx + dz * dz;
			double radiusSq = (double)radius * radius;
			double projection = horizontalLengthSq > 0 ? (x * dx + z * dz) / horizontalLengthSq : 0;
			double nearest = Math.Max(0, Math.Min(1, projection));
			double nearX = x - nearest * dx, nearZ = z - nearest * dz;
			double clearance = radiusSq - nearX * nearX - nearZ * nearZ;
			if (clearance < 0)
			{
				low = high = 0;
				return false;
			}
			if (dy == 0 || horizontalLengthSq == 0)
			{
				float halfHeight = (float)Math.Sqrt(clearance);
				low = Mathf.Min(a.y, b.y) - halfHeight;
				high = Mathf.Max(a.y, b.y) + halfHeight;
				return true;
			}

			// Each point on the segment contributes a sphere. The top and bottom
			// of their union occur either at a stationary point or at an end cap.
			double cross = x * dz - z * dx;
			double radialSq = Math.Max(0, radiusSq - cross * cross / horizontalLengthSq);
			double shift = dy * Math.Sqrt(radialSq / (horizontalLengthSq * (horizontalLengthSq + dy * dy)));
			double upper = Math.Max(0, Math.Min(1, projection + shift));
			double lower = Math.Max(0, Math.Min(1, projection - shift));
			high = (float)(a.y + upper * dy + VerticalRadius(upper));
			low = (float)(a.y + lower * dy - VerticalRadius(lower));
			return high > low;

			double VerticalRadius(double t)
			{
				double offsetX = x - t * dx, offsetZ = z - t * dz;
				return Math.Sqrt(Math.Max(0, radiusSq - offsetX * offsetX - offsetZ * offsetZ));
			}
		}

		private static float HorizontalDistanceToSegmentSqr(float px, float pz, Vector3 a, Vector3 b)
		{
			float num = b.x - a.x;
			float num2 = b.z - a.z;
			float num3 = num * num + num2 * num2;
			float num4 = ((num3 > 1E-08f) ? Mathf.Clamp01(((px - a.x) * num + (pz - a.z) * num2) / num3) : 0f);
			float num5 = px - a.x - num4 * num;
			float num6 = pz - a.z - num4 * num2;
			return num5 * num5 + num6 * num6;
		}

		private static float Outline(float angle, int seed)
		{
			float num = Hash01(seed, 1) * 6.283f;
			float num2 = Hash01(seed, 2) * 6.283f;
			return 1f + 0.012f * Mathf.Sin(angle * 3f + num) + 0.006f * Mathf.Sin(angle * 7f + num2);
		}

		private static float ValueNoise(float x, float z, int seed)
		{
			int num = Mathf.FloorToInt(x);
			int num2 = Mathf.FloorToInt(z);
			float num3 = x - (float)num;
			float num4 = z - (float)num2;
			num3 = num3 * num3 * (3f - 2f * num3);
			num4 = num4 * num4 * (3f - 2f * num4);
			return Mathf.Lerp(Mathf.Lerp(Corner(num, num2), Corner(num + 1, num2), num3), Mathf.Lerp(Corner(num, num2 + 1), Corner(num + 1, num2 + 1), num3), num4);
			float Corner(int cx, int cz)
			{
				return Hash01(seed, (cx * 73856093) ^ (cz * 19349663)) * 2f - 1f;
			}
		}

		private static float Hash01(int seed, int salt)
		{
			uint num = (uint)(seed * 747796405 + salt * -1403630843 + 1442695041);
			num = ((num >> (int)((num >> 28) + 4)) ^ num) * 277803737;
			num = (num >> 22) ^ num;
			return (float)num / 4.2949673E+09f;
		}
	}
}
