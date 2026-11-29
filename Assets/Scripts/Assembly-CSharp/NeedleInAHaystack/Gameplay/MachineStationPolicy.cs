using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class MachineStationPolicy
	{
		public const float PressWorkSeconds = 1.2f;

		public const float ProductWorkSeconds = 1.5f;

		public const float SpeedStepPerLevel = 0.15f;

		public const double BusyWindowSeconds = 60.0;

		public const int PressBatchStep = 2000;

		public const int PressValuePointsPerLevel = 3;

		public const int PackagingValuePointsPerLevel = 5;

		private static readonly int[] SiloReleaseBales = new int[5] { 6000, 9000, 12000, 18000, 24000 };

		public const int PackagingBonusPercent = 25;

		public static int SiloReleaseLevels => SiloReleaseBales.Length - 1;

		public static bool IsStation(HayTool tool)
		{
			if (tool != HayTool.BalePress && tool != HayTool.HayPackager && tool != HayTool.Composter && tool != HayTool.HayMixer)
			{
				return tool == HayTool.HayMolder;
			}
			return true;
		}

		public static float WorkSeconds(HayTool tool, int speedLevel, float boost = 1f)
		{
			int category = StatUpgradeCatalog.StationSpeedCategory(tool);
			int num = Mathf.Clamp(speedLevel, 0, StatUpgradeCatalog.Maximum(category));
			return ((tool == HayTool.BalePress) ? 1.2f : 1.5f) / (1f + 0.15f * (float)num) / Mathf.Max(1f, float.IsFinite(boost) ? boost : 1f);
		}

		public static int LoadsPerMinute(HayTool tool, int speedLevel)
		{
			return Mathf.RoundToInt(60f / WorkSeconds(tool, speedLevel));
		}

		public static int PressBatch(int level)
		{
			return 6000 + 2000 * Mathf.Clamp(level, 0, StatUpgradeCatalog.Maximum(46));
		}

		public static int PressValuePercent(int level)
		{
			return 3 * Mathf.Clamp(level, 0, StatUpgradeCatalog.Maximum(45));
		}

		public static double PressValueExtra(int level)
		{
			return (double)PressValuePercent(level) / 100.0;
		}

		public static int PackagingValuePercent(int level)
		{
			return 5 * Mathf.Clamp(level, 0, StatUpgradeCatalog.Maximum(47));
		}

		public static double PackagingValueExtra(int level)
		{
			return (double)PackagingValuePercent(level) / 100.0;
		}

		public static int SiloReleaseBale(int level)
		{
			return SiloReleaseBales[Mathf.Clamp(level, 0, SiloReleaseBales.Length - 1)];
		}

		public static double AdvanceBusy(double share, double elapsed, bool busy)
		{
			share = (double.IsNaN(share) ? 0.0 : Math.Clamp(share, 0.0, 1.0));
			if (!(elapsed > 0.0))
			{
				return share;
			}
			double num = Math.Exp((0.0 - Math.Min(elapsed, 600.0)) / 60.0);
			return share * num + (busy ? (1.0 - num) : 0.0);
		}

		public static int BusyPercent(double share)
		{
			return (int)Math.Round(Math.Clamp(double.IsNaN(share) ? 0.0 : share, 0.0, 1.0) * 100.0);
		}

		public static bool MayStart(bool busy, bool alreadyWorkedHere)
		{
			if (!busy)
			{
				return !alreadyWorkedHere;
			}
			return false;
		}
	}
}
