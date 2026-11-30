using System;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class LeaderboardScoreGuard
	{
		public struct Context
		{
			public LeaderboardMetric Metric;

			public double Amount;

			public bool Tainted;

			public bool DebugClock;

			public bool ClockMismatch;

			public double RunElapsed;

			public bool OwnClock;

			public double RealSecondsInSession;

			public long WorldPieces;

			public int Refills;

			public long Regrown;

			public long SessionHay;

			public long SessionCredits;
		}

		internal const double MinimumNeedleSeconds = 30.0;

		internal const double MinimumClearSeconds = 90.0;

		internal const double MaximumClearPiecesPerSecond = 4000.0;

		internal const double MaximumHayPerSecond = 50000.0;

		internal const double MaximumCreditsPerPiece = 25.0;

		internal const double CreditsAllowance = 250000.0;

		internal const double ClockTolerance = 1.08;

		internal const double ClockSlackSeconds = 20.0;

		private static HaystackDirector sessionDirector;

		private static double sessionRealStart;

		private static DateTime sessionUtcStart;

		private static int sessionResetsAtJoin;

		private static long sessionRegrownAtJoin;

		private static long sessionHay;

		private static long sessionCredits;

		public static bool Evaluate(in Context c, out string reason)
		{
			reason = null;
			if (c.Tainted)
			{
				reason = "developer tools were used in this run";
				return false;
			}
			if (c.DebugClock)
			{
				reason = "the run clock is sped up";
				return false;
			}
			if (c.ClockMismatch)
			{
				reason = "the game clock ran faster than real time";
				return false;
			}
			if (!double.IsFinite(c.Amount) || c.Amount <= 0.0)
			{
				reason = "invalid value";
				return false;
			}
			double num = c.RealSecondsInSession * 1.08 + 20.0;
			long num2 = Math.Max(1L, c.WorldPieces) * (1L + (long)Math.Max(0, c.Refills)) + Math.Max(0L, c.Regrown);
			switch (c.Metric)
			{
			case LeaderboardMetric.NeedleTime:
			case LeaderboardMetric.ClearTime:
			{
				bool flag = c.Metric == LeaderboardMetric.ClearTime;
				if (c.Amount < (flag ? 90.0 : 30.0))
				{
					reason = "faster than physically possible";
					return false;
				}
				if (flag && c.Amount < (double)Math.Max(1L, c.WorldPieces) / 4000.0)
				{
					reason = "cleared faster than the hay can be removed";
					return false;
				}
				if (!c.OwnClock && c.Amount > c.RunElapsed + 5.0)
				{
					reason = "time does not match the run clock";
					return false;
				}
				return true;
			}
			case LeaderboardMetric.Hay:
			{
				long num3 = c.SessionHay + (long)Math.Ceiling(c.Amount);
				if (num3 > num2)
				{
					reason = "more hay than this world holds";
					return false;
				}
				if ((double)num3 > num * 50000.0 + (double)Math.Max(1L, c.WorldPieces))
				{
					reason = "collected faster than possible";
					return false;
				}
				return true;
			}
			case LeaderboardMetric.Money:
				if ((double)c.SessionCredits + c.Amount > (double)num2 * 25.0 + 250000.0)
				{
					reason = "more money than this world can pay";
					return false;
				}
				return true;
			default:
				reason = "not a leaderboard metric";
				return false;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatic()
		{
			sessionDirector = null;
			sessionHay = (sessionCredits = 0L);
		}

		public static bool Accept(HaystackDirector director, LeaderboardMetric metric, double amount, bool ownClock = false)
		{
			if (director == null)
			{
				return false;
			}
			if ((object)director != sessionDirector)
			{
				sessionDirector = director;
				sessionRealStart = Time.realtimeSinceStartupAsDouble;
				sessionUtcStart = DateTime.UtcNow;
				sessionResetsAtJoin = director.FreePlayResetCount;
				sessionRegrownAtJoin = director.EndlessHayRegrown;
				sessionHay = (sessionCredits = 0L);
			}
			double num = Time.realtimeSinceStartupAsDouble - sessionRealStart;
			double totalSeconds = (DateTime.UtcNow - sessionUtcStart).TotalSeconds;
			if (!Evaluate(new Context
			{
				Metric = metric,
				Amount = amount,
				Tainted = director.LeaderboardTainted,
				DebugClock = !Mathf.Approximately(RunClock.DebugSpeedMultiplier, 1f),
				ClockMismatch = (totalSeconds > 30.0 && num > totalSeconds * 1.08 + 20.0),
				RunElapsed = director.ElapsedSeconds,
				OwnClock = ownClock,
				RealSecondsInSession = Math.Min(num, Math.Max(0.0, totalSeconds)),
				WorldPieces = director.TotalHayPieces,
				Refills = Math.Max(0, director.FreePlayResetCount - sessionResetsAtJoin),
				Regrown = Math.Max(0L, director.EndlessHayRegrown - sessionRegrownAtJoin),
				SessionHay = sessionHay,
				SessionCredits = sessionCredits
			}, out var reason))
			{
				Debug.LogWarning("[Leaderboard] Score not submitted (" + metric.ToString() + " " + amount.ToString("0.###") + "): " + reason + ".");
				return false;
			}
			if (metric == LeaderboardMetric.Hay)
			{
				sessionHay += (long)Math.Ceiling(amount);
			}
			if (metric == LeaderboardMetric.Money)
			{
				sessionCredits += (long)Math.Ceiling(amount);
			}
			return true;
		}
	}
}
