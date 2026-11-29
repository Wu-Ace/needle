using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class NetworkHayHeightfield : NetworkVariableBase
	{
		public const int MaximumCellsPerDelta = 4000;

		internal const int SmallChangeUnits = 16;

		internal const int FarChangeUnits = 40;

		internal const int FarBatchInterval = 3;

		internal const int TrickleCellsPerBatch = 400;

		internal const float NearListenerMetres = 40f;

		private int batchesSinceFar;

		private readonly List<int> drainScratch = new List<int>();

		private readonly List<int> receivedCells = new List<int>();

		private readonly List<int> near = new List<int>();

		private readonly List<int> far = new List<int>();

		private readonly List<int> batch = new List<int>();

		private readonly List<Vector2> listenerScratch = new List<Vector2>();

		private bool fullDirty;

		private byte[] fullBytesForDelta;

		private int[] sentUnits;

		private bool[] queued;

		private bool[] deferred;

		private bool[] batched;

		private readonly List<int> queue = new List<int>();

		private readonly Queue<int> deferredQueue = new Queue<int>();

		private byte[] pendingPayload;

		private int pendingCount;

		private byte[] packScratch = new byte[4096];

		private byte[] unpackScratch = new byte[4096];

		private readonly MemoryStream unpackStream = new MemoryStream();

		public HayHeightfield Field { get; private set; }

		public ulong Revision { get; private set; }

		public int UnsentCells => queue.Count + deferredQueue.Count + (Field?.PendingReplicaCells ?? 0);

		public event Action Replaced;

		public event Action<IReadOnlyList<int>> CellsChanged;

		public void SetField(HayHeightfield field)
		{
			Field = field;
			Field?.ClearReplicaChanges();
			Revision++;
			ResetServerQueues();
			fullDirty = true;
			fullBytesForDelta = null;
			if (GetBehaviour() != null)
			{
				MarkNetworkBehaviourDirty();
			}
			Replaced?.Invoke();
		}

		private void ResetServerQueues()
		{
			queue.Clear();
			deferredQueue.Clear();
			pendingPayload = null;
			pendingCount = 0;
			if (Field == null)
			{
				sentUnits = null;
				queued = (deferred = (batched = null));
				return;
			}
			int cellCount = Field.CellCount;
			sentUnits = new int[cellCount];
			for (int i = 0; i < cellCount; i++)
			{
				sentUnits[i] = Field.UnitsAt(i);
			}
			queued = new bool[cellCount];
			deferred = new bool[cellCount];
			batched = new bool[cellCount];
		}

		public void FlushChanges(IReadOnlyList<Vector3> listeners = null)
		{
			if (Field == null || fullDirty || pendingPayload != null || sentUnits == null)
			{
				return;
			}
			Field.DrainChangedCells(drainScratch, int.MaxValue);
			foreach (int item in drainScratch)
			{
				if (!queued[item])
				{
					queued[item] = true;
					queue.Add(item);
				}
			}
			drainScratch.Clear();
			if (queue.Count == 0 && deferredQueue.Count == 0)
			{
				return;
			}
			listenerScratch.Clear();
			if (listeners != null)
			{
				foreach (Vector3 listener in listeners)
				{
					listenerScratch.Add(new Vector2(listener.x, listener.z));
				}
			}
			near.Clear();
			far.Clear();
			batch.Clear();
			int width = Field.Width;
			float num = 1600f;
			bool flag = ++batchesSinceFar >= 3;
			if (flag)
			{
				batchesSinceFar = 0;
			}
			Vector3 origin = Field.Origin;
			int count = listenerScratch.Count;
			foreach (int item2 in queue)
			{
				queued[item2] = false;
				int num2 = Field.UnitsAt(item2);
				int num3 = sentUnits[item2];
				if (num2 == num3)
				{
					continue;
				}
				int num4 = Math.Abs(num2 - num3);
				bool flag2 = num2 == 0 == (num3 == 0);
				if (flag2 && num4 < 16)
				{
					if (!deferred[item2])
					{
						deferred[item2] = true;
						deferredQueue.Enqueue(item2);
					}
					continue;
				}
				int num5 = item2 / width;
				int num6 = item2 - num5 * width;
				float num7 = origin.x + ((float)num6 + 0.5f) * 0.2f;
				float num8 = origin.z + ((float)num5 + 0.5f) * 0.2f;
				bool flag3 = count == 0;
				for (int i = 0; i < count; i++)
				{
					Vector2 vector = listenerScratch[i];
					float num9 = vector.x - num7;
					float num10 = vector.y - num8;
					if (num9 * num9 + num10 * num10 <= num)
					{
						flag3 = true;
						break;
					}
				}
				if (flag2 && num4 < (flag3 ? 16 : 40))
				{
					if (!deferred[item2])
					{
						deferred[item2] = true;
						deferredQueue.Enqueue(item2);
					}
				}
				else
				{
					(flag3 ? near : far).Add(item2);
				}
			}
			queue.Clear();
			foreach (int item3 in near)
			{
				if (batch.Count < 4000)
				{
					batch.Add(item3);
					batched[item3] = true;
				}
				else
				{
					Requeue(item3);
				}
			}
			foreach (int item4 in far)
			{
				if (flag && batch.Count < 4000)
				{
					batch.Add(item4);
					batched[item4] = true;
				}
				else
				{
					Requeue(item4);
				}
			}
			for (int j = 0; j < 400; j++)
			{
				if (batch.Count >= 4000)
				{
					break;
				}
				if (deferredQueue.Count <= 0)
				{
					break;
				}
				int num11 = deferredQueue.Dequeue();
				deferred[num11] = false;
				if (Field.UnitsAt(num11) != sentUnits[num11] && !queued[num11] && !batched[num11])
				{
					batch.Add(num11);
					batched[num11] = true;
				}
			}
			foreach (int item5 in batch)
			{
				batched[item5] = false;
			}
			if (batch.Count != 0)
			{
				batch.Sort();
				pendingPayload = PackBatch(batch);
				pendingCount = batch.Count;
				Revision++;
				if (GetBehaviour() != null)
				{
					MarkNetworkBehaviourDirty();
				}
			}
		}

		private void Requeue(int cell)
		{
			if (!queued[cell])
			{
				queued[cell] = true;
				queue.Add(cell);
			}
		}

		public void SyncWithoutListeners()
		{
			if (Field == null || fullDirty || pendingPayload != null || sentUnits == null)
			{
				return;
			}
			Field.DrainChangedCells(drainScratch, int.MaxValue);
			foreach (int item in drainScratch)
			{
				sentUnits[item] = Field.UnitsAt(item);
			}
			drainScratch.Clear();
			foreach (int item2 in queue)
			{
				queued[item2] = false;
				sentUnits[item2] = Field.UnitsAt(item2);
			}
			queue.Clear();
			while (deferredQueue.Count > 0)
			{
				int num = deferredQueue.Dequeue();
				deferred[num] = false;
				sentUnits[num] = Field.UnitsAt(num);
			}
		}

		private byte[] PackBatch(List<int> cells)
		{
			int num = 0;
			int num2 = 0;
			int num3 = 0;
			foreach (int cell in cells)
			{
				int num4 = Field.UnitsAt(cell);
				num = AppendVarint(ref packScratch, num, (uint)(cell - num2));
				num = AppendVarint(ref packScratch, num, HayHeightfield.ZigZag(num4 - num3));
				sentUnits[cell] = num4;
				num2 = cell;
				num3 = num4;
			}
			using MemoryStream memoryStream = new MemoryStream(num / 2 + 64);
			using (DeflateStream deflateStream = new DeflateStream(memoryStream, System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true))
			{
				deflateStream.Write(packScratch, 0, num);
			}
			return memoryStream.ToArray();
		}

		private static int AppendVarint(ref byte[] bytes, int length, uint value)
		{
			if (length + 5 > bytes.Length)
			{
				Array.Resize(ref bytes, bytes.Length * 2);
			}
			while (value >= 128)
			{
				bytes[length++] = (byte)(value | 0x80);
				value >>= 7;
			}
			bytes[length++] = (byte)value;
			return length;
		}

		private static uint ReadVarint(byte[] bytes, int length, ref int position)
		{
			uint num = 0u;
			for (int i = 0; i < 35; i += 7)
			{
				if (position >= length)
				{
					break;
				}
				byte b = bytes[position++];
				num |= (uint)((b & 0x7F) << i);
				if ((b & 0x80) == 0)
				{
					return num;
				}
			}
			throw new InvalidDataException("Truncated haystack batch.");
		}

		public override bool IsDirty()
		{
			if (!fullDirty)
			{
				return pendingPayload != null;
			}
			return true;
		}

		public override void ResetDirty()
		{
			fullDirty = false;
			fullBytesForDelta = null;
			pendingPayload = null;
			pendingCount = 0;
			base.ResetDirty();
		}

		public override void WriteField(FastBufferWriter writer)
		{
			WriteFull(writer, Field?.ToBytes(serverState: false));
		}

		private void WriteFull(FastBufferWriter writer, byte[] bytes)
		{
			BytePacker.WriteValueBitPacked(writer, Revision);
			if (bytes == null)
			{
				bytes = Array.Empty<byte>();
			}
			BytePacker.WriteValueBitPacked(writer, bytes.Length);
			if (bytes.Length != 0)
			{
				writer.WriteBytesSafe(bytes);
			}
		}

		public override void ReadField(FastBufferReader reader)
		{
			ByteUnpacker.ReadValueBitPacked(reader, out ulong value);
			ByteUnpacker.ReadValueBitPacked(reader, out int value2);
			if (value2 < 0)
			{
				throw new InvalidOperationException("Invalid haystack snapshot length.");
			}
			byte[] value3 = new byte[value2];
			if (value2 > 0)
			{
				reader.ReadBytesSafe(ref value3, value2);
			}
			Revision = value;
			Field = ((value2 > 0) ? HayHeightfield.FromBytes(value3) : null);
			Replaced?.Invoke();
		}

		public override void WriteDelta(FastBufferWriter writer)
		{
			writer.WriteValueSafe(in fullDirty, default(FastBufferWriter.ForPrimitives));
			if (fullDirty)
			{
				if (fullBytesForDelta == null)
				{
					fullBytesForDelta = Field?.ToBytes(serverState: false);
				}
				WriteFull(writer, fullBytesForDelta);
				return;
			}
			byte[] array = pendingPayload ?? Array.Empty<byte>();
			BytePacker.WriteValueBitPacked(writer, Revision);
			BytePacker.WriteValueBitPacked(writer, (pendingPayload != null) ? pendingCount : 0);
			BytePacker.WriteValueBitPacked(writer, array.Length);
			if (array.Length != 0)
			{
				writer.WriteBytesSafe(array);
			}
		}

		public override void ReadDelta(FastBufferReader reader, bool keepDirtyDelta)
		{
			reader.ReadValueSafe(out bool value, default(FastBufferWriter.ForPrimitives));
			if (value)
			{
				ReadField(reader);
				return;
			}
			ByteUnpacker.ReadValueBitPacked(reader, out ulong value2);
			ByteUnpacker.ReadValueBitPacked(reader, out int value3);
			ByteUnpacker.ReadValueBitPacked(reader, out int value4);
			if (value3 < 0 || value4 < 0)
			{
				throw new InvalidOperationException("Invalid haystack delta length.");
			}
			byte[] value5 = new byte[value4];
			if (value4 > 0)
			{
				reader.ReadBytesSafe(ref value5, value4);
			}
			if (Field == null || value2 <= Revision || value3 == 0)
			{
				return;
			}
			receivedCells.Clear();
			unpackStream.SetLength(0L);
			using (MemoryStream stream = new MemoryStream(value5))
			{
				using DeflateStream deflateStream = new DeflateStream(stream, CompressionMode.Decompress);
				deflateStream.CopyTo(unpackStream);
			}
			int num = (int)unpackStream.Length;
			if (unpackScratch.Length < num)
			{
				unpackScratch = new byte[Mathf.NextPowerOfTwo(num)];
			}
			unpackStream.Position = 0L;
			unpackStream.Read(unpackScratch, 0, num);
			int position = 0;
			int num2 = 0;
			int num3 = 0;
			for (int i = 0; i < value3; i++)
			{
				num2 += (int)ReadVarint(unpackScratch, num, ref position);
				num3 += HayHeightfield.UnZigZag(ReadVarint(unpackScratch, num, ref position));
				Field.ApplyReplicatedCell(num2, num3);
				receivedCells.Add(num2);
			}
			Revision = value2;
			if (receivedCells.Count > 0)
			{
				CellsChanged?.Invoke(receivedCells);
			}
		}

		public override void Dispose()
		{
			Field = null;
			Replaced = null;
			CellsChanged = null;
			base.Dispose();
		}
	}
}
