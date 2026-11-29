using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class RunClock
	{
		public const float StartHour = 7f;

		public const float DuskHour = 19f;

		public const float NightHour = 21f;

		public const float DawnHour = 5.5f;

		public const float GameMinutesPerRealSecond = 1f;

		public const double DayDurationSeconds = 720.0;

		public const double NightToDayDurationRatio = 0.6;

		public const double NightDurationSeconds = 432.0;

		public const double CycleDurationSeconds = 1152.0;

		public static float DebugSpeedMultiplier = 1f;

		public static float HourOfDay(double elapsedSeconds)
		{
			double num = ResolveCycleTime(elapsedSeconds, out var _);
			double num3;
			if (num < 720.0)
			{
				double num2 = num / 720.0;
				num3 = 7.0 + 12.0 * num2;
			}
			else
			{
				double num4 = (num - 720.0) / 432.0;
				double num5 = 12.0;
				num3 = 19.0 + num5 * num4;
			}
			return (float)(num3 - Math.Floor(num3 / 24.0) * 24.0);
		}

		public static bool TryGetNightWindow(double elapsedSeconds, out long nightIndex, out float normalizedProgress)
		{
			double num = ResolveCycleTime(elapsedSeconds, out nightIndex);
			if (num < 720.0)
			{
				normalizedProgress = 0f;
				return false;
			}
			normalizedProgress = Mathf.Clamp01((float)((num - 720.0) / 432.0));
			return true;
		}

		public static float NightAmount(double elapsedSeconds)
		{
			float num = HourOfDay(elapsedSeconds);
			if (num >= 21f || num < 5.5f)
			{
				return 1f;
			}
			if (num >= 19f)
			{
				return Mathf.InverseLerp(19f, 21f, num);
			}
			if (num < 7f)
			{
				return 1f - Mathf.InverseLerp(5.5f, 7f, num);
			}
			return 0f;
		}

		public static bool IsAfterDusk(double elapsedSeconds)
		{
			return NightAmount(elapsedSeconds) > 0f;
		}

		private static double ResolveCycleTime(double elapsedSeconds, out long cycleIndex)
		{
			double num = Math.Max(0.01f, DebugSpeedMultiplier);
			double num2 = Math.Max(0.0, elapsedSeconds) * num;
			cycleIndex = (long)Math.Floor(num2 / 1152.0);
			return num2 - (double)cycleIndex * 1152.0;
		}

		public static string Format(double elapsedSeconds)
		{
			float num = HourOfDay(elapsedSeconds);
			int num2 = Mathf.FloorToInt(num);
			int num3 = Mathf.FloorToInt((num - (float)num2) * 60f);
			string arg = ((num2 >= 12) ? "PM" : "AM");
			int num4 = num2 % 12;
			if (num4 == 0)
			{
				num4 = 12;
			}
			return $"{num4}:{num3:00} {arg}";
		}
	}
}
