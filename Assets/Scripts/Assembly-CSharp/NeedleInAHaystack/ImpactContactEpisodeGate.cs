using System;
using System.Collections.Generic;

namespace NeedleInAHaystack
{
	public sealed class ImpactContactEpisodeGate
	{
		private sealed class Episode
		{
			public bool Active;

			public bool ArmedForRenewedImpact;

			public double RearmAt;

			public double QuietSince = -1.0;

			public double LastTouchedAt;
		}

		private readonly Dictionary<ulong, Episode> episodes = new Dictionary<ulong, Episode>();

		private readonly List<ulong> staleKeys = new List<ulong>(8);

		public int TrackedPairCount => episodes.Count;

		public bool TryBeginContact(ulong contactKey, double now, float impactSpeed, float minimumImpactSpeed, float meaningfulRenewedImpactSpeed, float quietSpeed, double quietRearmSeconds)
		{
			if (!episodes.TryGetValue(contactKey, out var value))
			{
				value = new Episode
				{
					Active = true,
					RearmAt = double.NegativeInfinity
				};
				episodes.Add(contactKey, value);
				value.QuietSince = ((impactSpeed <= quietSpeed) ? now : (-1.0));
				value.LastTouchedAt = now;
				return impactSpeed >= minimumImpactSpeed;
			}
			value.LastTouchedAt = now;
			if (value.Active)
			{
				return TryRenewedImpact(value, now, impactSpeed, meaningfulRenewedImpactSpeed, quietSpeed, quietRearmSeconds);
			}
			bool num = now >= value.RearmAt;
			bool flag = impactSpeed >= meaningfulRenewedImpactSpeed;
			value.Active = true;
			value.ArmedForRenewedImpact = false;
			value.QuietSince = ((impactSpeed <= quietSpeed) ? now : (-1.0));
			if (num | flag)
			{
				return impactSpeed >= minimumImpactSpeed;
			}
			return false;
		}

		public bool TryContinueContact(ulong contactKey, double now, float impactSpeed, float meaningfulRenewedImpactSpeed, float quietSpeed, double quietRearmSeconds)
		{
			if (!episodes.TryGetValue(contactKey, out var value))
			{
				value = new Episode
				{
					Active = true,
					RearmAt = double.NegativeInfinity
				};
				episodes.Add(contactKey, value);
			}
			value.Active = true;
			value.LastTouchedAt = now;
			return TryRenewedImpact(value, now, impactSpeed, meaningfulRenewedImpactSpeed, quietSpeed, quietRearmSeconds);
		}

		public void NoteSeparation(ulong contactKey, double now, double separationRearmSeconds)
		{
			if (!episodes.TryGetValue(contactKey, out var value))
			{
				value = new Episode();
				episodes.Add(contactKey, value);
			}
			value.Active = false;
			value.ArmedForRenewedImpact = false;
			value.QuietSince = -1.0;
			value.RearmAt = now + Math.Max(0.0, separationRearmSeconds);
			value.LastTouchedAt = now;
		}

		public void Prune(double now, double retentionSeconds)
		{
			if (episodes.Count == 0)
			{
				return;
			}
			double num = now - Math.Max(0.0, retentionSeconds);
			staleKeys.Clear();
			foreach (KeyValuePair<ulong, Episode> episode in episodes)
			{
				if (!episode.Value.Active && episode.Value.LastTouchedAt < num)
				{
					staleKeys.Add(episode.Key);
				}
			}
			for (int i = 0; i < staleKeys.Count; i++)
			{
				episodes.Remove(staleKeys[i]);
			}
			staleKeys.Clear();
		}

		public void Clear()
		{
			episodes.Clear();
			staleKeys.Clear();
		}

		private static bool TryRenewedImpact(Episode episode, double now, float impactSpeed, float meaningfulRenewedImpactSpeed, float quietSpeed, double quietRearmSeconds)
		{
			UpdateQuietState(episode, now, impactSpeed, quietSpeed, quietRearmSeconds);
			if (!episode.ArmedForRenewedImpact || impactSpeed < meaningfulRenewedImpactSpeed)
			{
				return false;
			}
			episode.ArmedForRenewedImpact = false;
			episode.QuietSince = -1.0;
			return true;
		}

		private static void UpdateQuietState(Episode episode, double now, float impactSpeed, float quietSpeed, double quietRearmSeconds)
		{
			if (impactSpeed <= quietSpeed)
			{
				if (episode.QuietSince < 0.0)
				{
					episode.QuietSince = now;
				}
				if (now - episode.QuietSince >= Math.Max(0.0, quietRearmSeconds))
				{
					episode.ArmedForRenewedImpact = true;
				}
			}
			else
			{
				episode.QuietSince = -1.0;
			}
		}
	}
}
