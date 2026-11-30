using System;

namespace NeedleInAHaystack.Gameplay
{
	public static class PortableFanBattery
	{
		public const int Capacity = 120;

		public const double QuantumSeconds = 0.5;

		public static byte Normalize(int state)
		{
			return (byte)Math.Clamp(state, 0, 241);
		}

		public static bool IsOn(byte state)
		{
			return (state & 1) != 0;
		}

		public static float Fraction(byte state)
		{
			return (float)Math.Max(0, 120 - (state >> 1)) / 120f;
		}

		public static byte Toggle(byte state)
		{
			return (byte)((IsOn(state) || state >> 1 >= 120) ? (state & -2) : (state | 1));
		}

		public static byte Advance(byte state, double now, ref double paidUntil)
		{
			if (!IsOn(state))
			{
				paidUntil = 0.0;
				return state;
			}
			if (paidUntil > now)
			{
				return state;
			}
			int num = Math.Max(0, 120 - (state >> 1));
			int num2 = ((!(paidUntil > 0.0)) ? 1 : ((int)Math.Min(121.0, Math.Floor((now - paidUntil) / 0.5) + 1.0)));
			if (num2 > num)
			{
				paidUntil = 0.0;
				return 240;
			}
			paidUntil = ((paidUntil > 0.0) ? paidUntil : now) + (double)num2 * 0.5;
			return (byte)(state + num2 * 2);
		}
	}
}
