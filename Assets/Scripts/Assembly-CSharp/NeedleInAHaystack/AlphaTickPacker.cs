using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	public sealed class AlphaTickPacker
	{
		public const int PacketCapacity = 1100;

		public const int MessageOverheadBytes = 12;

		public const int MaxPacketsPerTick = 8;

		public const int MaxRecordPayloadBytes = 1090;

		public const int HeartbeatBytes = 19;

		public float Tokens { get; private set; }

		public int LastSent { get; private set; }

		public int LastDeferred { get; private set; }

		public int LastDropped { get; private set; }

		public int LastPackets { get; private set; }

		public int LastBytes { get; private set; }

		public static float BucketCapacity(float bytesPerTick)
		{
			return Mathf.Max(2f * bytesPerTick, 1112f);
		}

		public void Refill(float bytesPerTick, int ticks)
		{
			if (ticks > 0 && bytesPerTick > 0f)
			{
				Tokens = Mathf.Min(BucketCapacity(bytesPerTick), Tokens + bytesPerTick * (float)ticks);
			}
		}

		public void Run(int count, Func<int, int> sizeHint, Func<int, int> write, Action<int> commit, Action open, Action flush)
		{
			int num = (LastBytes = 0);
			int num3 = (LastPackets = num);
			int num5 = (LastDropped = num3);
			int lastSent = (LastDeferred = num5);
			LastSent = lastSent;
			int num8 = 0;
			bool flag = false;
			for (int i = 0; i < count; i++)
			{
				int num9 = Mathf.Clamp(sizeHint(i), 0, 1090);
				int num10 = num9 + AlphaPacketCodec.RecordHeaderBytes(num9);
				bool flag2 = !flag || num8 + num10 > 1100;
				int num11 = num10 + (flag2 ? 19 : 0);
				if (Tokens < (float)num11 || (flag2 && LastPackets >= 8))
				{
					LastDeferred = count - i;
					break;
				}
				int num12 = write(i);
				if (num12 <= 0 || num12 > 1090)
				{
					LastDropped++;
					continue;
				}
				int num13 = num12 + AlphaPacketCodec.RecordHeaderBytes(num12);
				if (!flag || num8 + num13 > 1100)
				{
					if (flag)
					{
						flush();
					}
					open();
					flag = true;
					LastPackets++;
					num8 = 7;
					Tokens -= 19f;
					LastBytes += 19;
				}
				commit(i);
				num8 += num13;
				Tokens -= num13;
				LastBytes += num13;
				LastSent++;
			}
			if (flag)
			{
				flush();
			}
		}

		public bool TrySpendHeartbeat()
		{
			if (Tokens < 19f)
			{
				return false;
			}
			Tokens -= 19f;
			return true;
		}
	}
}
