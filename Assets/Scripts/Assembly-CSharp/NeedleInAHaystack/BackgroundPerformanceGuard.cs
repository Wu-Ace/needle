using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class BackgroundPerformanceGuard
	{
		private struct PowerThrottlingState
		{
			public uint Version;

			public uint ControlMask;

			public uint StateMask;
		}

		private const int ProcessPowerThrottling = 4;

		private const uint ExecutionSpeed = 1u;

		private const uint IgnoreTimerResolution = 4u;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void Apply()
		{
			Application.runInBackground = true;
			try
			{
				PowerThrottlingState information = new PowerThrottlingState
				{
					Version = 1u,
					ControlMask = 5u,
					StateMask = 0u
				};
				Debug.Log(SetProcessInformation(GetCurrentProcess(), 4, ref information, (uint)Marshal.SizeOf<PowerThrottlingState>()) ? "[Performance] Background power throttling disabled." : ("[Performance] Could not disable background power throttling (" + Marshal.GetLastWin32Error() + ")."));
			}
			catch (Exception ex) when (ex is EntryPointNotFoundException || ex is DllNotFoundException)
			{
			}
		}

		[DllImport("kernel32.dll")]
		private static extern IntPtr GetCurrentProcess();

		[DllImport("kernel32.dll", SetLastError = true)]
		private static extern bool SetProcessInformation(IntPtr process, int informationClass, ref PowerThrottlingState information, uint size);
	}
}
