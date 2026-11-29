using System;

namespace NeedleInAHaystack
{
	internal sealed class SteamRelayRecoveryPolicy
	{
		internal const int Retry = 1;

		internal const int RefreshPings = 2;

		private double nextRetryAt;

		private double refreshAt;

		private double measurementStartedAt;

		private int retries;

		private bool refreshPending;

		private bool awaitingMeasurements;

		internal bool IsReady { get; private set; }

		internal int NetworkRevision { get; private set; }

		internal double LastNetworkChangeAt { get; private set; }

		internal void NetworkChanged(double now)
		{
			NetworkRevision++;
			LastNetworkChangeAt = now;
			refreshPending = true;
			refreshAt = now + 0.75;
			retries = 0;
			IsReady = false;
		}

		internal void RequestConnectionAttempt(double now)
		{
			nextRetryAt = now;
		}

		internal int Evaluate(double now, bool ready, bool retryable, bool measuring)
		{
			IsReady = false;
			if (refreshPending)
			{
				if (now < refreshAt)
				{
					return 0;
				}
				refreshPending = false;
				awaitingMeasurements = true;
				measurementStartedAt = now;
				nextRetryAt = now + 4.0;
				return 3;
			}
			if (awaitingMeasurements)
			{
				if (measuring || now < measurementStartedAt + 0.25)
				{
					return 0;
				}
				awaitingMeasurements = false;
			}
			IsReady = ready;
			if (ready)
			{
				retries = 0;
				nextRetryAt = now + 4.0;
				return 0;
			}
			if (!retryable || now < nextRetryAt)
			{
				return 0;
			}
			nextRetryAt = now + (double)Math.Min(20, 4 * (1 << Math.Min(retries++, 3)));
			return 1;
		}
	}
}
