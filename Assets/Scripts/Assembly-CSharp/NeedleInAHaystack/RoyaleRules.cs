using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class RoyaleRules
	{
		public const int DefaultMinimumPlayers = 4;

		public const float CountdownSeconds = 60f;

		public const float FastCountdownSeconds = 15f;

		public const float FastCountdownShare = 0.7f;

		public const float VictorySeconds = 15f;

		public const float RespawnSeconds = 6f;

		public const float NeedleHoldSeconds = 20f;

		public const float KillCreditSeconds = 10f;

		public const float NeedleRadiusShare = 0.8f;

		public const float NeedleMinimumDepth = 0.2f;

		public const float NeedleMaximumDepth = 0.8f;

		public const float NeedleMinimumBed = 0.15f;

		public const float NeedleMinimumColumn = 2f;

		public const float NeedleUncoveredAt = 0.03f;

		public const float FindReach = 0.45f;

		public const float FindDepth = 0.5f;

		public const float FindAbove = 0.6f;

		public const float FindPlayerReach = 7f;

		public const float NeedlePlayAreaMargin = 30f;

		public const float ExcavationBurst = 30f;

		public const float ExcavationPerSecond = 25f;

		public const float SupplyFirstMinimum = 60f;

		public const float SupplyFirstMaximum = 120f;

		public const float SupplyGapMinimum = 240f;

		public const float SupplyGapMaximum = 300f;

		public const int SupplyCrates = 3;

		public const int MaximumSupplyTools = 18;

		public const float SupplyLeadSeconds = 7f;

		public const float SupplyTailSeconds = 9f;

		public const float SupplyDropHeight = 26f;

		public const float SupplyDescentSeconds = 8f;

		public const float SupplyCrateSpacing = 20f;

		public const float SupplyArenaMargin = 22f;

		public const float SupplyPassTurnDegrees = 137.508f;

		public const float SpawnRingInner = 1.5f;

		public const float SpawnRingOuter = 5f;

		public const float RespawnVanClearance = 15f;

		public const float RespawnPlayerSpacing = 3f;

		public const float RespawnEnemyClearance = 8f;

		public const float StandsDistance = 14f;

		public const float SpectatorReportSeconds = 0.5f;

		public const int SpectatorReportsPerSecond = 8;

		public const float SpectatorReach = 400f;

		public const float MusicFadeInSeconds = 3f;

		public static float CountdownFor(int present, int cap, float normal = 60f, float fast = 15f)
		{
			return CountdownFor(present, cap, normal, fast, 0.7f);
		}

		public static float CountdownFor(int present, int cap, float normal, float fast, float share)
		{
			if (present < FastCountdownThreshold(cap, share))
			{
				return normal;
			}
			return Mathf.Min(normal, fast);
		}

		public static int FastCountdownThreshold(int cap)
		{
			return FastCountdownThreshold(cap, 0.7f);
		}

		public static int FastCountdownThreshold(int cap, float share)
		{
			return Math.Max(1, Mathf.CeilToInt((float)Math.Max(1, cap) * Mathf.Clamp(float.IsFinite(share) ? share : 0.7f, 0.01f, 1f)));
		}

		public static double ShortenCountdown(double endsAt, double now, int present, int cap, float fast = 15f)
		{
			return ShortenCountdown(endsAt, now, present, cap, fast, 0.7f);
		}

		public static double ShortenCountdown(double endsAt, double now, int present, int cap, float fast, float share)
		{
			if (present < FastCountdownThreshold(cap, share))
			{
				return endsAt;
			}
			return Math.Min(endsAt, now + (double)fast);
		}

		public static RoyalePlayerState JoinState(RoyalePhase phase)
		{
			if (phase != RoyalePhase.Warmup && phase != RoyalePhase.Countdown)
			{
				return RoyalePlayerState.Waiting;
			}
			return RoyalePlayerState.Playing;
		}

		public static bool IsInMatch(RoyalePlayerState state)
		{
			if (state != RoyalePlayerState.Playing && state != RoyalePlayerState.Down)
			{
				return state == RoyalePlayerState.Winner;
			}
			return true;
		}

		public static bool IsWatching(RoyalePlayerState state)
		{
			return state == RoyalePlayerState.Waiting;
		}

		public static bool CanDig(RoyalePhase phase, RoyalePlayerState state)
		{
			if (phase == RoyalePhase.Playing)
			{
				return state == RoyalePlayerState.Playing;
			}
			return false;
		}

		public static RoyalePlayerState StartState(RoyalePlayerState state)
		{
			return RoyalePlayerState.Playing;
		}

		public static bool RespawnDue(double respawnAt, double now)
		{
			if (respawnAt > 0.0)
			{
				return now >= respawnAt;
			}
			return false;
		}

		public static bool HoldWins(double heldSince, double now, float seconds = 20f)
		{
			if (heldSince > 0.0)
			{
				return now - heldSince >= (double)Math.Max(0f, seconds);
			}
			return false;
		}

		public static double HoldLeft(double heldSince, double now, float seconds = 20f)
		{
			if (!(heldSince > 0.0))
			{
				return seconds;
			}
			return Math.Max(0.0, (double)seconds - (now - heldSince));
		}

		public static bool IsUncovered(float surface, float needleHeight)
		{
			return surface <= needleHeight + 0.03f;
		}

		public static bool InPlayArea(Vector3 position, Vector3 centre, float heapRadius, float groundHeight)
		{
			if (!float.IsFinite(position.x) || !float.IsFinite(position.y) || !float.IsFinite(position.z))
			{
				return false;
			}
			float num = position.x - centre.x;
			float num2 = position.z - centre.z;
			float num3 = Mathf.Max(0f, heapRadius) + 30f;
			if (num * num + num2 * num2 <= num3 * num3)
			{
				return position.y >= groundHeight - 0.5f;
			}
			return false;
		}

		public static bool CreditsKill(ulong victim, ulong attacker, double harmedAt, double now)
		{
			return CreditsKill(victim, attacker, harmedAt, now, 10f);
		}

		public static bool CreditsKill(ulong victim, ulong attacker, double harmedAt, double now, float window)
		{
			if (attacker != ulong.MaxValue && attacker != victim && harmedAt > 0.0)
			{
				return now - harmedAt <= (double)window;
			}
			return false;
		}

		public static double NextSupplyAt(double matchStartedAt, double lastPassAt, double random01, float firstMinimum = 60f, float firstMaximum = 120f, float gapMinimum = 240f, float gapMaximum = 300f)
		{
			double num = Math.Max(0.0, Math.Min(1.0, random01));
			if (!(lastPassAt > 0.0))
			{
				return matchStartedAt + Math.Max(1.0, (double)firstMinimum + (double)(Math.Max(firstMinimum, firstMaximum) - firstMinimum) * num);
			}
			return lastPassAt + Math.Max(5.0, (double)gapMinimum + (double)(Math.Max(gapMinimum, gapMaximum) - gapMinimum) * num);
		}

		public static float MusicGain(RoyalePhase phase, double phaseEndsAt, double now, float fadeIn = 3f)
		{
			return phase switch
			{
				RoyalePhase.Countdown => Mathf.Clamp01(1f - (float)(phaseEndsAt - now) / Mathf.Max(0.01f, fadeIn)), 
				RoyalePhase.Playing => 1f, 
				_ => 0f, 
			};
		}

		public static float SupplyArenaRadius(float heapRadius)
		{
			return Mathf.Max(0f, heapRadius) + 22f;
		}

		public static Vector3[] SupplyLandings(Vector3 centre, float heapRadius, int pass, int crates, double randomSector, double randomReach, double randomHeading, out float heading, float spacing = 20f)
		{
			float num = SupplyArenaRadius(heapRadius);
			float num2 = (float)((double)pass * 137.50799560546875 * 0.01745329238474369) + (float)(Clamp01(randomSector) - 0.5) * 0.6f;
			float num3 = num * Mathf.Lerp(0.15f, 0.55f, (float)Clamp01(randomReach));
			Vector3 vector = centre + new Vector3(Mathf.Cos(num2), 0f, Mathf.Sin(num2)) * num3;
			heading = num2 + MathF.PI / 2f + (float)(Clamp01(randomHeading) - 0.5) * 0.8f;
			Vector3 vector2 = new Vector3(Mathf.Cos(heading), 0f, Mathf.Sin(heading));
			Vector3[] array = new Vector3[Math.Max(0, crates)];
			for (int i = 0; i < array.Length; i++)
			{
				Vector3 vector3 = vector + vector2 * (((float)i - (float)(array.Length - 1) * 0.5f) * spacing);
				Vector3 vector4 = vector3 - centre;
				vector4.y = 0f;
				if (vector4.magnitude > num * 0.95f)
				{
					vector3 = centre + vector4.normalized * (num * 0.95f);
				}
				vector3.y = centre.y;
				array[i] = vector3;
			}
			return array;
		}

		public static float ClosestPair(IReadOnlyList<Vector3> points)
		{
			float num = float.MaxValue;
			for (int i = 0; i < points.Count; i++)
			{
				for (int j = i + 1; j < points.Count; j++)
				{
					num = Mathf.Min(num, Flat(points[i] - points[j]));
				}
			}
			if (num != float.MaxValue)
			{
				return num;
			}
			return 0f;
		}

		private static double Clamp01(double value)
		{
			return Math.Max(0.0, Math.Min(1.0, value));
		}

		public static bool DigFindsNeedle(Vector3 digCentre, float digRadius, Vector3 needle)
		{
			float num = Mathf.Max(0f, digRadius) + 0.45f;
			float num2 = needle.x - digCentre.x;
			float num3 = needle.z - digCentre.z;
			if (num2 * num2 + num3 * num3 > num * num)
			{
				return false;
			}
			float num4 = needle.y - digCentre.y;
			if (num4 >= -0.5f - Mathf.Max(0f, digRadius))
			{
				return num4 <= 0.6f;
			}
			return false;
		}

		public static bool TryConsumeExcavation(ref float tokens, ref double lastAt, double now, float burst = 30f, float perSecond = 25f)
		{
			double num = Math.Max(0.0, now - lastAt);
			lastAt = Math.Max(lastAt, now);
			tokens = (float)Math.Min(burst, (double)tokens + num * (double)perSecond);
			if (tokens < 1f)
			{
				return false;
			}
			tokens--;
			return true;
		}

		public static Vector3 SpreadAround(Vector3 centre, float radius, int index, int count, float turn = 0f)
		{
			float f = turn + ((float)index + 0.5f) / (float)Mathf.Max(1, count) * MathF.PI * 2f;
			return centre + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * radius;
		}

		public static Vector3 RandomAround(Vector3 centre, float heapRadius, double angle01, double distance01)
		{
			float f = (float)(angle01 * Math.PI * 2.0);
			float num = heapRadius + Mathf.Lerp(1.5f, 5f, (float)distance01);
			return centre + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * num;
		}

		public static int PickRespawnPoint(IReadOnlyList<Vector3> candidates, Vector3 van, bool hasVan, IReadOnlyList<Vector3> others)
		{
			if (candidates == null || candidates.Count == 0)
			{
				return -1;
			}
			int num = -1;
			int result = 0;
			float num2 = float.MinValue;
			for (int i = 0; i < candidates.Count; i++)
			{
				Vector3 vector = candidates[i];
				bool flag = !hasVan || Flat(vector - van) >= 15f;
				float num3 = float.MaxValue;
				if (others != null)
				{
					for (int j = 0; j < others.Count; j++)
					{
						num3 = Mathf.Min(num3, Flat(vector - others[j]));
					}
				}
				if (flag && num3 >= 8f)
				{
					return i;
				}
				if (flag && num3 >= 3f && num < 0)
				{
					num = i;
				}
				float num4 = (flag ? 1000f : 0f) + Mathf.Min(num3, 999f);
				if (num4 > num2)
				{
					num2 = num4;
					result = i;
				}
			}
			if (num < 0)
			{
				return result;
			}
			return num;
		}

		private static float Flat(Vector3 offset)
		{
			return new Vector2(offset.x, offset.z).magnitude;
		}

		public static int CompareForScoreboard(RoyalePlayerState stateA, long moneyA, int killsA, string nameA, RoyalePlayerState stateB, long moneyB, int killsB, string nameB)
		{
			int num = Rank(stateA).CompareTo(Rank(stateB));
			if (num != 0)
			{
				return num;
			}
			int num2 = moneyB.CompareTo(moneyA);
			if (num2 != 0)
			{
				return num2;
			}
			int num3 = killsB.CompareTo(killsA);
			if (num3 == 0)
			{
				return string.CompareOrdinal(nameA ?? string.Empty, nameB ?? string.Empty);
			}
			return num3;
		}

		private static int Rank(RoyalePlayerState state)
		{
			switch (state)
			{
			case RoyalePlayerState.Winner:
				return 0;
			case RoyalePlayerState.Playing:
			case RoyalePlayerState.Down:
				return 1;
			default:
				return 2;
			}
		}

		public static string Clock(double seconds)
		{
			int num = (int)Math.Ceiling(Math.Max(0.0, seconds));
			return (num / 60).ToString(CultureInfo.InvariantCulture) + ":" + (num % 60).ToString("00", CultureInfo.InvariantCulture);
		}

		public static string Elapsed(double seconds)
		{
			return Clock(Math.Floor(Math.Max(0.0, seconds)));
		}
	}
}
