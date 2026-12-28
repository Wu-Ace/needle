using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class MenuFrameRatePolicy
	{
		public const int MenuFrameRate = 60;

		public static bool MenuActive { get; private set; }

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			MenuActive = false;
		}

		public static void SetMenuActive(bool active)
		{
			if (MenuActive != active)
			{
				MenuActive = active;
				LocalPauseSettingsService.Instance?.ReapplyFrameRateLimits();
			}
		}

		public static void Resolve(int vSyncCount, int targetFrameRate, bool menuActive, double refreshRateHz, out int effectiveVSyncCount, out int effectiveTargetFrameRate)
		{
			effectiveVSyncCount = vSyncCount;
			effectiveTargetFrameRate = targetFrameRate;
			if (LiveStartupPolicy.LiveLaunch || LiveStartupPolicy.LowMemory)
			{
				effectiveVSyncCount = 0;
				effectiveTargetFrameRate = targetFrameRate > 0 ? Math.Min(targetFrameRate, MenuFrameRate) : MenuFrameRate;
				return;
			}
			if (menuActive)
			{
				if (vSyncCount > 0)
				{
					int value = ((!(refreshRateHz > 0.0)) ? 1 : ((int)Math.Floor(refreshRateHz / 60.0 + 0.001)));
					effectiveVSyncCount = Mathf.Clamp(value, 1, 4);
				}
				else
				{
					effectiveTargetFrameRate = ((targetFrameRate > 0) ? Mathf.Min(targetFrameRate, 60) : 60);
				}
			}
		}
	}
}
