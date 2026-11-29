using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	public sealed class AlphaBandwidthController
	{
		public const int DefaultTargetBytesPerSecond = 49152;

		public const int DefaultMinimumBytesPerSecond = 6144;

		public const int CongestedQueueMilliseconds = 80;

		public const int SevereQueueMilliseconds = 250;

		public const int CongestedUnreliableBytes = 8192;

		public const int GrowingReliableBytes = 65536;

		public const int SevereReliableBytes = 262144;

		public const float DecreaseFactor = 0.75f;

		public const float SevereDecreaseFactor = 0.5f;

		public const float DecreaseCooldownSeconds = 0.5f;

		public const float RecoveryDelaySeconds = 2f;

		public const float RecoveryBytesPerSecondPerSecond = 4096f;

		public const int PingRiseMilliseconds = 60;

		public const int PingHighSamples = 2;

		public const float PingBaselineSeconds = 20f;

		private float baselinePing = -1f;

		private double lastSampleAt = double.NaN;

		private double lastDecreaseAt = double.NegativeInfinity;

		private int previousPendingReliable = -1;

		private int pingHighStreak;

		public int TargetBytesPerSecond { get; }

		public int MinimumBytesPerSecond { get; }

		public float BytesPerSecond { get; private set; }

		public bool Congested { get; private set; }

		public bool Severe { get; private set; }

		public string Reason { get; private set; } = "ok";

		public int BaselinePingMilliseconds
		{
			get
			{
				if (!(baselinePing < 0f))
				{
					return Mathf.RoundToInt(baselinePing);
				}
				return -1;
			}
		}

		public bool HoldsBulk
		{
			get
			{
				if (!Severe)
				{
					if (Congested)
					{
						return BytesPerSecond <= (float)MinimumBytesPerSecond;
					}
					return false;
				}
				return true;
			}
		}

		public AlphaBandwidthController(int targetBytesPerSecond, int minimumBytesPerSecond)
		{
			MinimumBytesPerSecond = Mathf.Max(1024, minimumBytesPerSecond);
			TargetBytesPerSecond = Mathf.Max(MinimumBytesPerSecond, targetBytesPerSecond);
			BytesPerSecond = TargetBytesPerSecond;
		}

		public void Observe(double now, int pendingReliableBytes, int pendingUnreliableBytes, int queueMilliseconds, int pingMilliseconds)
		{
			float num = (double.IsNaN(lastSampleAt) ? 0f : ((float)Math.Min(2.0, Math.Max(0.0, now - lastSampleAt))));
			lastSampleAt = now;
			int num2 = Mathf.Max(0, pendingReliableBytes);
			int num3 = Mathf.Max(0, pendingUnreliableBytes);
			bool flag = false;
			if (pingMilliseconds > 0)
			{
				if (baselinePing < 0f || (float)pingMilliseconds < baselinePing)
				{
					baselinePing = pingMilliseconds;
				}
				else
				{
					baselinePing += ((float)pingMilliseconds - baselinePing) * Mathf.Min(1f, num / 20f);
				}
				flag = (float)pingMilliseconds > baselinePing + Mathf.Max(60f, baselinePing * 0.5f);
			}
			pingHighStreak = (flag ? (pingHighStreak + 1) : 0);
			bool flag2 = num2 >= 65536 && previousPendingReliable >= 0 && num2 > previousPendingReliable;
			previousPendingReliable = num2;
			bool flag3 = queueMilliseconds >= 250;
			bool flag4 = num2 >= 262144;
			Severe = flag3 | flag4;
			bool flag5 = queueMilliseconds >= 80;
			bool flag6 = num3 >= 8192;
			bool flag7 = pingHighStreak >= 2;
			Congested = Severe | flag5 | flag6 | flag2 | flag7;
			Reason = ((flag3 | flag5) ? "queue" : (flag4 ? "reliable backlog" : (flag6 ? "unreliable backlog" : (flag2 ? "reliable growing" : (flag7 ? "ping" : "ok")))));
			if (Congested)
			{
				if (now - lastDecreaseAt >= 0.5)
				{
					BytesPerSecond = Mathf.Max(MinimumBytesPerSecond, BytesPerSecond * (Severe ? 0.5f : 0.75f));
					lastDecreaseAt = now;
				}
			}
			else if (now - lastDecreaseAt >= 2.0)
			{
				BytesPerSecond = Mathf.Min(TargetBytesPerSecond, BytesPerSecond + 4096f * num);
			}
		}
	}
}
