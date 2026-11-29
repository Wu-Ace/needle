using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class LaserPolicy
	{
		public const float Range = 60f;

		public const float BurnDepth = 2.5f;

		public const float BurnRadius = 0.22f;

		public const int BurnBudget = 1200;

		public const int FiringTicks = 75;

		public const float UsageSeconds = 6f;

		public const int BatteryCapacity = 300;

		public const float LookScale = 0.18f;

		public const float MaximumLookDegreesPerSecond = 18f;

		public const float TickSeconds = 0.08f;

		public const float CooldownSeconds = 9.888f;

		public static bool HasBattery(int spent)
		{
			return spent < 300;
		}

		public static int BatteryRemaining(int spent)
		{
			return Mathf.Clamp(300 - spent, 0, 300);
		}

		public static int BatteryPercent(int spent)
		{
			return Mathf.CeilToInt((float)BatteryRemaining(spent) * 100f / 300f);
		}

		public static int ConsumeBattery(int spent, byte before, byte after)
		{
			return Mathf.Clamp(spent + Mathf.Max(0, Heat(after) - Heat(before)), 0, 300);
		}

		public static Vector2 RestrictLook(Vector2 input, float deltaTime)
		{
			return Vector2.ClampMagnitude(input * 0.18f, 18f * Mathf.Max(0f, deltaTime));
		}

		public static int Heat(byte state)
		{
			return Mathf.Min(state & 0x7F, 100);
		}

		public static bool Overheated(byte state)
		{
			return (state & 0x80) != 0;
		}

		public static byte Normalize(int state)
		{
			return (byte)(Mathf.Min(state & 0x7F, 100) | (((state & 0x80) != 0) ? 128 : 0));
		}

		public static byte Cool(byte state, float elapsed, ref float remainder)
		{
			remainder += Mathf.Max(0f, elapsed) * 100f / 9.888f;
			int num = Mathf.FloorToInt(remainder);
			remainder -= num;
			int num2 = Mathf.Max(0, Heat(state) - num);
			if (num2 == 0)
			{
				remainder = 0f;
				return 0;
			}
			return (byte)(num2 | (Overheated(state) ? 128 : 0));
		}

		public static byte Step(byte state, bool trigger)
		{
			int num = Heat(state);
			bool flag = Overheated(state);
			num = ((trigger && !flag) ? Mathf.Min(100, Mathf.CeilToInt((float)(Mathf.FloorToInt((float)(num * 75) / 100f) + 1) * 100f / 75f)) : Mathf.Max(0, num - 1));
			if (num == 100)
			{
				flag = true;
			}
			if (num == 0)
			{
				flag = false;
			}
			return (byte)(num | (flag ? 128 : 0));
		}
	}
}
