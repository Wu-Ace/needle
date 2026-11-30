using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;

namespace NeedleInAHaystack
{
	internal sealed class SteamSnapshotStream : IDisposable
	{
		private sealed class Pending
		{
			internal byte[] Data;

			internal int Length;

			internal int Offset;
		}

		internal const int HeaderSize = 12;

		internal const int ChunkSize = 65536;

		internal const int MaximumBufferedBytes = 134217728;

		private const int Magic = 1313362738;

		private readonly Queue<Pending> outbound = new Queue<Pending>();

		private readonly byte[] frame = new byte[65548];

		private int queuedBytes;

		private byte[] incoming;

		private int incomingLength;

		private int incomingOffset;

		internal bool HasPendingOutgoing => outbound.Count != 0;

		internal int QueuedBytes => queuedBytes;

		internal void Enqueue(ArraySegment<byte> payload)
		{
			if (payload.Count > 134217728 - queuedBytes)
			{
				throw new IOException("Steam reliable transfer queue exceeded its memory budget.");
			}
			byte[] array = ArrayPool<byte>.Shared.Rent(payload.Count);
			Buffer.BlockCopy(payload.Array, payload.Offset, array, 0, payload.Count);
			outbound.Enqueue(new Pending
			{
				Data = array,
				Length = payload.Count
			});
			queuedBytes += payload.Count;
		}

		internal void Flush(Func<ArraySegment<byte>, bool> send, int budget = 16)
		{
			while (budget-- > 0 && outbound.Count > 0)
			{
				Pending pending = outbound.Peek();
				int num = Math.Min(65536, pending.Length - pending.Offset);
				WriteHeader(frame, pending.Length, pending.Offset);
				Buffer.BlockCopy(pending.Data, pending.Offset, frame, 12, num);
				if (!send(new ArraySegment<byte>(frame, 0, num + 12)))
				{
					break;
				}
				pending.Offset += num;
				if (pending.Offset == pending.Length)
				{
					outbound.Dequeue();
					queuedBytes -= pending.Length;
					ArrayPool<byte>.Shared.Return(pending.Data);
				}
			}
		}

		internal static void WriteHeader(byte[] destination, int length, int offset)
		{
			Put(destination, 0, 1313362738);
			Put(destination, 4, length);
			Put(destination, 8, offset);
		}

		private static void Put(byte[] b, int p, int n)
		{
			for (int i = 0; i < 4; i++)
			{
				b[p + i] = (byte)(n >> i * 8);
			}
		}

		private static int Get(byte[] b, int p)
		{
			return b[p] | (b[p + 1] << 8) | (b[p + 2] << 16) | (b[p + 3] << 24);
		}

		internal static int ClaimedLength(byte[] packet, int count)
		{
			if (count < 12 || Get(packet, 0) != 1313362738)
			{
				return count;
			}
			return Math.Max(count - 12, Get(packet, 4));
		}

		internal static bool IsWholeMessage(byte[] packet, int count)
		{
			if (count >= 12 && Get(packet, 0) == 1313362738 && Get(packet, 8) == 0)
			{
				return Get(packet, 4) == count - 12;
			}
			return false;
		}

		internal byte[] Receive(byte[] packet, int count, out int length)
		{
			length = 0;
			if (count < 12 || Get(packet, 0) != 1313362738)
			{
				throw new IOException("Invalid Steam transport frame.");
			}
			int num = Get(packet, 4);
			int num2 = Get(packet, 8);
			int num3 = count - 12;
			if (num <= 0 || num > 134217728 || num2 < 0 || num3 <= 0 || num2 > num - num3)
			{
				throw new IOException("Invalid Steam snapshot chunk bounds.");
			}
			if (num2 == 0 && num3 == num)
			{
				byte[] array = ArrayPool<byte>.Shared.Rent(num);
				Buffer.BlockCopy(packet, 12, array, 0, num);
				length = num;
				return array;
			}
			if (num2 == 0)
			{
				if (incoming != null)
				{
					throw new IOException("Overlapping Steam snapshots.");
				}
				incoming = ArrayPool<byte>.Shared.Rent(num);
				incomingLength = num;
				incomingOffset = 0;
			}
			if (incoming == null || incomingLength != num || incomingOffset != num2)
			{
				throw new IOException("Out-of-order Steam snapshot chunk.");
			}
			Buffer.BlockCopy(packet, 12, incoming, num2, num3);
			incomingOffset += num3;
			if (incomingOffset != incomingLength)
			{
				return null;
			}
			byte[] result = incoming;
			length = incomingLength;
			incoming = null;
			incomingLength = (incomingOffset = 0);
			return result;
		}

		public void Dispose()
		{
			while (outbound.Count > 0)
			{
				ArrayPool<byte>.Shared.Return(outbound.Dequeue().Data);
			}
			if (incoming != null)
			{
				ArrayPool<byte>.Shared.Return(incoming);
			}
			incoming = null;
			incomingLength = (incomingOffset = (queuedBytes = 0));
		}
	}
}
