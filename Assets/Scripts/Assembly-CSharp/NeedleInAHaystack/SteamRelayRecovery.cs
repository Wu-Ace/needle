using System;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using Steamworks;

namespace NeedleInAHaystack
{
	internal sealed class SteamRelayRecovery : IDisposable
	{
		private readonly Func<double> clock;

		private readonly Action<string> log;

		private readonly SteamRelayRecoveryPolicy policy = new SteamRelayRecoveryPolicy();

		private readonly CancellationTokenSource lifetime = new CancellationTokenSource();

		private int networkChangePending;

		private bool subscribed;

		private bool disposed;

		private double nextPollAt;

		private string previousStatus;

		private string lastRelayFailure = string.Empty;

		private ESteamNetworkingAvailability authentication;

		private SteamRelayNetworkStatus_t relay;

		internal bool IsReady
		{
			get
			{
				if (!disposed)
				{
					return policy.IsReady;
				}
				return false;
			}
		}

		internal int NetworkRevision => policy.NetworkRevision;

		internal string Status => $"auth={authentication}; relay={relay.m_eAvail}; " + $"config={relay.m_eAvailNetworkConfig}; anyRelay={relay.m_eAvailAnyRelay}";

		internal SteamRelayRecovery(Func<double> clock, Action<string> log)
		{
			this.clock = clock;
			this.log = log;
			try
			{
				NetworkChange.NetworkAddressChanged += OnNetworkAddressChanged;
				NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;
				subscribed = true;
			}
			catch (Exception ex)
			{
				NetworkChange.NetworkAddressChanged -= OnNetworkAddressChanged;
				log("[Steam recovery] Network notifications unavailable: " + ex.GetType().Name);
			}
		}

		private void OnNetworkAddressChanged(object sender, EventArgs args)
		{
			Interlocked.Exchange(ref networkChangePending, 1);
		}

		private void OnNetworkAvailabilityChanged(object sender, NetworkAvailabilityEventArgs args)
		{
			Interlocked.Exchange(ref networkChangePending, 1);
		}

		internal void Tick()
		{
			if (disposed)
			{
				return;
			}
			double num = clock();
			if (Interlocked.Exchange(ref networkChangePending, 0) != 0)
			{
				policy.NetworkChanged(num);
				nextPollAt = 0.0;
				log("[Steam recovery] Network changed; refreshing relay measurements after the route settles.");
			}
			if (!(num < nextPollAt))
			{
				nextPollAt = num + 0.25;
				authentication = SteamNetworkingSockets.GetAuthenticationStatus(out var _);
				SteamNetworkingUtils.GetRelayNetworkStatus(out relay);
				if (NeedsRetry(relay.m_eAvailAnyRelay) && !string.IsNullOrWhiteSpace(relay.m_debugMsg))
				{
					lastRelayFailure = relay.m_debugMsg.Trim();
				}
				bool flag = IsCurrent(authentication) && IsCurrent(relay.m_eAvailNetworkConfig) && (IsCurrent(relay.m_eAvail) || IsCurrent(relay.m_eAvailAnyRelay));
				bool retryable = NeedsRetry(authentication) || NeedsRetry(relay.m_eAvailNetworkConfig) || (!flag && (NeedsRetry(relay.m_eAvail) || NeedsRetry(relay.m_eAvailAnyRelay)));
				int num2 = policy.Evaluate(num, flag, retryable, relay.m_bPingMeasurementInProgress != 0);
				if (policy.IsReady)
				{
					lastRelayFailure = string.Empty;
				}
				if ((num2 & 1) != 0)
				{
					SteamNetworkingSockets.InitAuthentication();
					SteamNetworkingUtils.InitRelayNetworkAccess();
					log("[Steam recovery] Retrying unavailable Steam networking: " + Status);
				}
				if ((num2 & 2) != 0)
				{
					SteamNetworkingUtils.CheckPingDataUpToDate(0f);
				}
				string text = Status + "; ready=" + IsReady;
				if (text != previousStatus)
				{
					previousStatus = text;
					log("[Steam recovery] " + text);
				}
			}
		}

		internal async Task WaitUntilReadyAsync(string operation, CancellationToken cancellation)
		{
			using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancellation, lifetime.Token);
			CancellationToken token = linked.Token;
			token.ThrowIfCancellationRequested();
			double started = clock();
			double deadline = started + 45.0;
			int revision = policy.NetworkRevision;
			policy.RequestConnectionAttempt(started);
			nextPollAt = 0.0;
			while (clock() <= deadline)
			{
				token.ThrowIfCancellationRequested();
				Tick();
				if (revision != policy.NetworkRevision)
				{
					revision = policy.NetworkRevision;
					deadline = Math.Min(started + 60.0, Math.Max(deadline, policy.LastNetworkChangeAt + 20.0));
				}
				if (IsReady)
				{
					log("[SteamNetworkingRelaySession] Steam networking ready for " + operation + ": " + Status + ".");
					return;
				}
				await Task.Delay(200, token);
			}
			string text = ((!string.IsNullOrEmpty(lastRelayFailure)) ? lastRelayFailure : (relay.m_debugMsg?.Trim() ?? string.Empty));
			log("[Steam recovery] " + operation + " timed out: " + Status + "; detail='" + text + "'.");
			throw new InvalidOperationException("Steam's gameplay relay network is unreachable. The game is still retrying in the background. Check your connection and try again once it is stable. " + (string.IsNullOrEmpty(text) ? string.Empty : text));
		}

		private static bool IsCurrent(ESteamNetworkingAvailability value)
		{
			return value == ESteamNetworkingAvailability.k_ESteamNetworkingAvailability_Current;
		}

		private static bool NeedsRetry(ESteamNetworkingAvailability value)
		{
			if (value != ESteamNetworkingAvailability.k_ESteamNetworkingAvailability_Unknown && value != ESteamNetworkingAvailability.k_ESteamNetworkingAvailability_NeverTried)
			{
				return value <= ESteamNetworkingAvailability.k_ESteamNetworkingAvailability_Previously;
			}
			return true;
		}

		public void Dispose()
		{
			if (!disposed)
			{
				disposed = true;
				if (subscribed)
				{
					NetworkChange.NetworkAddressChanged -= OnNetworkAddressChanged;
					NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;
				}
				lifetime.Cancel();
				lifetime.Dispose();
			}
		}
	}
}
