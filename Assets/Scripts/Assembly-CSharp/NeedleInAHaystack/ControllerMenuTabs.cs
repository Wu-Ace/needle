using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NeedleInAHaystack
{
	public static class ControllerMenuTabs
	{
		private static int frame = -1;

		private static int step;

		private static int triggerStep;

		public static int Step
		{
			get
			{
				Sample();
				return step;
			}
		}

		public static int TriggerStep
		{
			get
			{
				Sample();
				return triggerStep;
			}
		}

		private static void Sample()
		{
			if (frame == Time.frameCount)
			{
				return;
			}
			frame = Time.frameCount;
			int num = 0;
			int num2 = 0;
			Gamepad current = Gamepad.current;
			if (current != null)
			{
				if (current.leftShoulder.wasPressedThisFrame)
				{
					num--;
				}
				if (current.rightShoulder.wasPressedThisFrame)
				{
					num++;
				}
				if (current.leftTrigger.wasPressedThisFrame)
				{
					num2--;
				}
				if (current.rightTrigger.wasPressedThisFrame)
				{
					num2++;
				}
			}
			SteamInputRuntime instance = SteamInputRuntime.Instance;
			if (instance != null)
			{
				if (instance.WasNamedActionPressed("MenuTabPrevious"))
				{
					num--;
				}
				if (instance.WasNamedActionPressed("MenuTabNext"))
				{
					num++;
				}
			}
			step = Math.Sign(num);
			triggerStep = Math.Sign(num2);
		}

		public static int Next(int index, int count, int delta)
		{
			if (count > 0)
			{
				return ((index + delta) % count + count) % count;
			}
			return 0;
		}
	}
}
