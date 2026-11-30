using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class PlaybackClock
	{
		internal const double MaximumRateChange = 0.5;

		internal const double EaseSeconds = 0.4;

		internal const double SnapSeconds = 1.5;

		private static NetworkManager owner;

		private static int frame = -1;

		private static bool started;

		private static double clock;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			owner = null;
			frame = -1;
			started = false;
			clock = 0.0;
		}

		internal static double Now(NetworkManager manager)
		{
			if (manager == null)
			{
				return 0.0;
			}
			double time = manager.ServerTime.Time;
			if ((object)owner != manager || !manager.IsListening)
			{
				owner = manager;
				started = false;
			}
			if (frame == Time.frameCount && started)
			{
				return clock;
			}
			frame = Time.frameCount;
			clock = Step(clock, time, Time.unscaledDeltaTime, started);
			started = true;
			return clock;
		}

		internal static double Step(double clock, double target, double deltaSeconds, bool started)
		{
			if (!started || double.IsNaN(clock) || double.IsInfinity(clock))
			{
				return target;
			}
			if (!(deltaSeconds > 0.0))
			{
				return clock;
			}
			double num = clock + deltaSeconds;
			double num2 = target - num;
			if (Math.Abs(num2) > 1.5)
			{
				return target;
			}
			double num3 = 0.5 * deltaSeconds;
			double value = num2 * Math.Min(1.0, deltaSeconds / 0.4);
			return num + Math.Clamp(value, 0.0 - num3, num3);
		}
	}
}
