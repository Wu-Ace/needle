using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class DailyQuotaPolicy
	{
		public static readonly bool Enabled;

		public const int MaximumDay = 10000;

		public const double DaylightSeconds = 720.0;

		public const double PaymentWindowSeconds = 95.0;

		public const double DaySeconds = 815.0;

		public const float SunsetAmount = 0.18f;

		public const double StormSeconds = 100.0;

		public const double ClearanceSeconds = 9.0;

		public const double UrgentSeconds = 120.0;

		public const int StormEventBase = 2000000;

		public static int PaymentWarningStage(DailyQuotaState state, double now)
		{
			if (!state.Started || state.Failed || state.Rate <= 0f)
			{
				return 0;
			}
			double num = state.Elapsed(now);
			if (num >= 805.0)
			{
				return 5;
			}
			if (num >= 785.0)
			{
				return 4;
			}
			if (num >= 720.0)
			{
				return 3;
			}
			if (num >= 660.0)
			{
				return 2;
			}
			if (!(num >= 600.0))
			{
				return 0;
			}
			return 1;
		}

		public static int Target(int day, int players)
		{
			int num = ((day <= 1) ? 600 : (day switch
			{
				2 => 1200, 
				3 => 2400, 
				4 => 5000, 
				5 => 10000, 
				6 => 16000, 
				7 => 24000, 
				_ => (int)Math.Min(120000L, 24000 + (long)(day - 7) * 10000L), 
			}));
			int num2 = num;
			int num3 = NeedleHaystackPlayerScale.Normalize(players);
			double num5;
			if (day <= 3)
			{
				double num4;
				switch (num3)
				{
				case 1:
				case 2:
					num4 = 1.0;
					break;
				case 3:
				case 4:
					num4 = 2.0;
					break;
				default:
					num4 = 2.75;
					break;
				}
				num5 = num4;
			}
			else
			{
				double num4;
				switch (num3)
				{
				case 1:
					num4 = 1.0;
					break;
				case 2:
					num4 = 1.5;
					break;
				case 3:
				case 4:
					num4 = 2.75;
					break;
				default:
					num4 = 4.0;
					break;
				}
				num5 = num4;
			}
			double num6 = num5;
			return WorkTimeEconomy.RoundToWholeDollars((double)num2 * num6);
		}

		public static DailyQuotaState Fresh(int players, double now, int day = 1, bool started = false)
		{
			return new DailyQuotaState
			{
				Day = Math.Clamp(day, 1, 10000),
				Target = Target(day, players),
				Anchor = now,
				Started = started,
				Rate = (started ? 1f : 0f)
			};
		}

		public static DailyQuotaState RetryAfterCrewWipe(DailyQuotaState previous, double now)
		{
			previous.Failed = false;
			previous.Started = false;
			previous.PhaseSeconds = 0.0;
			previous.Anchor = now;
			previous.Rate = 0f;
			return previous;
		}

		public static DailyQuotaState Restore(DailyQuotaSaveData saved, int players, double now)
		{
			if (saved == null || saved.day < 1)
			{
				return Fresh(players, now);
			}
			bool flag = saved.started && saved.failed;
			double max = (flag ? 109.0 : ((saved.tributeVersion < 1) ? 720.0 : 815.0));
			return new DailyQuotaState
			{
				Day = Math.Clamp(saved.day, 1, 10000),
				Target = ((saved.target > 0) ? WorkTimeEconomy.RoundToWholeDollars(Math.Clamp(saved.target, 1, 1000000)) : Target(saved.day, players)),
				Started = saved.started,
				Failed = flag,
				MissedPayments = Math.Clamp(saved.missedPayments, flag ? 1 : 0, 2),
				PhaseSeconds = ((saved.started && double.IsFinite(saved.phaseSeconds)) ? Math.Clamp(saved.phaseSeconds, 0.0, max) : 0.0),
				Anchor = now,
				Rate = 0f
			};
		}

		public static bool Advance(ref DailyQuotaState state, ref int balance, double now, int players, bool allowNextDay)
		{
			if (!state.Started || state.Rate <= 0f)
			{
				return false;
			}
			double num = state.Elapsed(now);
			if (!state.Failed && num >= 815.0)
			{
				state.Failed = true;
				state.MissedPayments = Math.Min(2, state.MissedPayments + 1);
				state.PhaseSeconds = 0.0;
				state.Anchor = now;
				state.Rate = 1f;
				return true;
			}
			if ((state.Failed && !state.IsFinalStorm && num >= 109.0) & allowNextDay)
			{
				int missedPayments = state.MissedPayments;
				state = Fresh(players, now, Math.Min(10000, state.Day + 1), started: true);
				state.MissedPayments = missedPayments;
				return true;
			}
			return false;
		}

		public static bool TryPay(ref DailyQuotaState state, ref int balance, double now, int players, int expectedDay)
		{
			if (state.Day != expectedDay || state.Rate <= 0f || !state.IsPaymentWindow(now) || !state.CanPay(balance))
			{
				return false;
			}
			balance -= state.Target;
			float rate = state.Rate;
			int missedPayments = state.MissedPayments;
			state = Fresh(players, now, Math.Min(10000, state.Day + 1), started: true);
			state.MissedPayments = missedPayments;
			state.Rate = rate;
			return true;
		}

		public static float NightAmount(DailyQuotaState state, double now)
		{
			if (!state.Started)
			{
				return 0f;
			}
			if (state.Failed)
			{
				return 0.18f;
			}
			double num = state.Elapsed(now);
			if (state.Day > 1 && num < 8.0)
			{
				return 0.18f * (1f - Mathf.SmoothStep(0f, 1f, (float)(num / 8.0)));
			}
			return 0.18f * Mathf.SmoothStep(0f, 1f, (float)((num - 690.0) / 30.0));
		}

		public static void WeatherWindow(DailyQuotaState state, int balance, double now, out bool warning, out bool storm, out double warningStart, out double activeStart, out double activeEnd)
		{
			warning = (storm = false);
			warningStart = (activeStart = (activeEnd = now));
			if (state.Started && !(state.Rate <= 0f))
			{
				if (state.Failed)
				{
					activeStart = now - state.Elapsed(now);
					activeEnd = activeStart + 100.0;
					warningStart = activeStart - 26.0;
					storm = now < activeEnd;
				}
				else
				{
					activeStart = now + state.Remaining(now) / (double)state.Rate;
					warningStart = activeStart - 26.0;
					activeEnd = activeStart + 100.0;
					warning = now >= warningStart;
				}
			}
		}
	}
}
