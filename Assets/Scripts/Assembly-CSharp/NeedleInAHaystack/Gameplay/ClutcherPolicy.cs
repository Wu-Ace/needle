using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class ClutcherPolicy
	{
		public static readonly Vector3 MountLocal = new Vector3(0f, 1.05f, 0.95f);

		public const int ScanDirections = 25;

		private static readonly float[] Sideways = new float[5] { 0f, -0.42f, 0.42f, -0.84f, 0.84f };

		private static readonly float[] Pitches = new float[5] { -0.12f, 0f, 0.12f, -0.32f, -0.6f };

		public static Vector3 Mount(Transform machine)
		{
			return machine.TransformPoint(MountLocal);
		}

		public static Vector3 Outlet(Transform machine)
		{
			return machine.TransformPoint(new Vector3(0f, 0.9f, -1.95f));
		}

		public static Vector3 ScanDirection(Transform machine, int index)
		{
			index = (index % 25 + 25) % 25;
			return machine.TransformDirection(new Vector3(Sideways[index / Pitches.Length], Pitches[index % Pitches.Length], 1f).normalized);
		}

		public static float StrokeDuration(float distance, int level)
		{
			return Mathf.Max(0.55f, 0.55f + Mathf.Max(0f, distance) * 0.4f) / AutomationBalance.ArmSpeed(level);
		}

		public static Vector3 Grip(AutomationFlightState state, double now, Vector3 rest)
		{
			byte phase = state.Phase;
			if (phase != 1 && phase != 2)
			{
				return rest;
			}
			return Vector3.Lerp(state.From, state.To, Mathf.SmoothStep(0f, 1f, AutomationMotion.Progress(state, now)));
		}
	}
}
