using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal sealed class RoyaleTrafficGuard
	{
		internal enum Verdict
		{
			Admit = 0,
			Drop = 1,
			Kick = 2
		}

		private sealed class Window
		{
			internal double Start;

			internal int Bytes;

			internal int Messages;

			internal bool Abusive;

			internal int History;

			internal double LastDropLog = double.NegativeInfinity;
		}

		internal int MaxBytesPerSecond = 98304;

		internal int MaxMessagesPerSecond = 600;

		internal int MaxMessageBytes = 262144;

		internal int KickAfterAbusiveSeconds = 5;

		private const int HistoryMask = 1023;

		private const double DropLogSeconds = 5.0;

		private readonly Dictionary<ulong, Window> windows = new Dictionary<ulong, Window>();

		private int reportPeakBytes;

		private int reportPeakMessages;

		private long reportBytes;

		private long reportMessages;

		private double reportStartedAt = double.NaN;

		internal Verdict Observe(ulong clientId, int bytes, double now, int messageBytes = -1)
		{
			if (double.IsNaN(reportStartedAt))
			{
				reportStartedAt = now;
			}
			if (!windows.TryGetValue(clientId, out var value))
			{
				Dictionary<ulong, Window> dictionary = windows;
				Window obj = new Window
				{
					Start = now
				};
				value = obj;
				dictionary.Add(clientId, obj);
			}
			Roll(value, now);
			value.Bytes += Math.Max(0, bytes);
			value.Messages++;
			reportBytes += Math.Max(0, bytes);
			reportMessages++;
			if (Math.Max(bytes, messageBytes) > MaxMessageBytes)
			{
				return Verdict.Kick;
			}
			if (value.Bytes <= MaxBytesPerSecond && value.Messages <= MaxMessagesPerSecond)
			{
				return Verdict.Admit;
			}
			value.Abusive = true;
			if (CountBits(value.History) + 1 < KickAfterAbusiveSeconds)
			{
				return Verdict.Drop;
			}
			return Verdict.Kick;
		}

		private void Roll(Window window, double now)
		{
			double num = now - window.Start;
			if (!(num < 1.0))
			{
				reportPeakBytes = Math.Max(reportPeakBytes, window.Bytes);
				reportPeakMessages = Math.Max(reportPeakMessages, window.Messages);
				int num2 = (int)Math.Min(10.0, Math.Floor(num));
				window.History = ((num2 < 10) ? ((((window.History << 1) | (window.Abusive ? 1 : 0)) << num2 - 1) & 0x3FF) : 0);
				window.Start = ((num2 >= 10) ? now : (window.Start + (double)num2));
				window.Bytes = (window.Messages = 0);
				window.Abusive = false;
			}
		}

		private static int CountBits(int value)
		{
			int num = 0;
			while (value != 0)
			{
				num++;
				value &= value - 1;
			}
			return num;
		}

		internal bool ShouldLogDrop(ulong clientId, double now)
		{
			if (!windows.TryGetValue(clientId, out var value) || now - value.LastDropLog < 5.0)
			{
				return false;
			}
			value.LastDropLog = now;
			return true;
		}

		internal string Describe(ulong clientId)
		{
			if (!windows.TryGetValue(clientId, out var value))
			{
				return "no traffic";
			}
			return $"{value.Bytes / 1024} KB and {value.Messages} messages this second";
		}

		internal void Forget(ulong clientId)
		{
			windows.Remove(clientId);
		}

		internal void Clear()
		{
			windows.Clear();
			reportPeakBytes = (reportPeakMessages = 0);
			reportBytes = (reportMessages = 0L);
			reportStartedAt = double.NaN;
		}

		internal string DescribeAndResetReport()
		{
			double realtimeSinceStartupAsDouble = Time.realtimeSinceStartupAsDouble;
			double num = (double.IsNaN(reportStartedAt) ? 0.0 : Math.Max(1.0, realtimeSinceStartupAsDouble - reportStartedAt));
			int num2 = Math.Max(1, windows.Count);
			string result = ((num <= 0.0) ? "no client traffic" : ($"from clients {(double)reportBytes / num / 1024.0:0.0} KB/s and {(double)reportMessages / num:0} messages/s in all " + $"({(double)reportBytes / num / 1024.0 / (double)num2:0.00} KB/s, {(double)reportMessages / num / (double)num2:0.0}/s per client); " + $"busiest client second {(double)reportPeakBytes / 1024.0:0.0} KB, {reportPeakMessages} messages"));
			reportPeakBytes = (reportPeakMessages = 0);
			reportBytes = (reportMessages = 0L);
			reportStartedAt = realtimeSinceStartupAsDouble;
			return result;
		}
	}
}
