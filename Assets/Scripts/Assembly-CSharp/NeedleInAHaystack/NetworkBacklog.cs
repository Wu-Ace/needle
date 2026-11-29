using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class NetworkBacklog
	{
		internal struct Link
		{
			public int PendingReliableBytes;

			public int PendingUnreliableBytes;

			public int QueueMilliseconds;

			public int PingMilliseconds;

			public int SendRateBytesPerSecond;

			public float OutBytesPerSecond;

			public double SampledAt;
		}

		internal const int HoldBulkBytes = 262144;

		internal const int LogBytes = 524288;

		internal const float LogRepeatSeconds = 10f;

		private static readonly Dictionary<ulong, Link> Links = new Dictionary<ulong, Link>();

		internal static int LargestReliableBytes { get; set; }

		internal static bool SchedulerHoldsBulk { get; set; }

		internal static bool HoldBulk
		{
			get
			{
				if (LargestReliableBytes <= 262144)
				{
					return SchedulerHoldsBulk;
				}
				return true;
			}
		}

		internal static void ReportLink(ulong transportId, int pendingReliableBytes, int pendingUnreliableBytes, int queueMilliseconds, int pingMilliseconds, int sendRateBytesPerSecond, float outBytesPerSecond)
		{
			Links[transportId] = new Link
			{
				PendingReliableBytes = pendingReliableBytes,
				PendingUnreliableBytes = pendingUnreliableBytes,
				QueueMilliseconds = queueMilliseconds,
				PingMilliseconds = pingMilliseconds,
				SendRateBytesPerSecond = sendRateBytesPerSecond,
				OutBytesPerSecond = outBytesPerSecond,
				SampledAt = Time.realtimeSinceStartupAsDouble
			};
		}

		internal static bool TryGetLink(ulong transportId, out Link link)
		{
			return Links.TryGetValue(transportId, out link);
		}

		internal static void ForgetLink(ulong transportId)
		{
			Links.Remove(transportId);
		}

		internal static void ClearLinks()
		{
			Links.Clear();
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			LargestReliableBytes = 0;
			SchedulerHoldsBulk = false;
			Links.Clear();
		}
	}
}
