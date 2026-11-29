using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class JetpackPolicy
	{
		public const int MaximumDrainSteps = 30;

		public static bool AirborneTrigger(bool engaged, bool held, bool wasHeld, bool grounded, bool suppressed)
		{
			if ((grounded | suppressed) || !held)
			{
				return false;
			}
			if (!engaged)
			{
				return !wasHeld;
			}
			return true;
		}

		public static int FindSlot(HayPlayerToolState inventory)
		{
			for (int i = 0; i < 7; i++)
			{
				if (inventory.GetSlot(i) == HayTool.Jetpack)
				{
					return i;
				}
			}
			return -1;
		}

		public static int HandleCount(HayTool selected)
		{
			return 0;
		}

		public static byte Normalize(int value)
		{
			return (byte)Mathf.Clamp(value, 0, 100);
		}

		public static byte Step(byte depletion, bool thrusting, bool grounded)
		{
			return Normalize(depletion + ((thrusting && !grounded) ? 2 : (grounded ? (-2) : 0)));
		}

		public static byte StepExtended(byte depletion, bool thrusting, bool grounded, ref byte consumptionTick)
		{
			if (grounded)
			{
				consumptionTick = 0;
				return Step(depletion, thrusting: false, grounded: true);
			}
			if (!thrusting)
			{
				return depletion;
			}
			consumptionTick++;
			if (consumptionTick < 3)
			{
				return depletion;
			}
			consumptionTick = 0;
			return Step(depletion, thrusting: true, grounded: false);
		}

		public static int DrainSteps(double elapsed, float tickSeconds)
		{
			return Mathf.Clamp((int)(Mathf.Max(0f, (float)elapsed) / Mathf.Max(0.001f, tickSeconds)), 1, 30);
		}

		public static float VelocityGain(float speed, float dt)
		{
			return Mathf.Min(Mathf.Max(0f, 8f - speed), 24f * Mathf.Max(0f, dt));
		}
	}
}
