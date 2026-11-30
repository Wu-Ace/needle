using System;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class ProductionRateWindow
	{
		private readonly long[] seconds = new long[60];

		private readonly long[] hay = new long[60];

		private readonly long[] credits = new long[60];

		public void Add(double time, int amount, long value)
		{
			long num = (long)Math.Floor(time);
			int num2 = (int)(num % 60);
			if (seconds[num2] != num)
			{
				seconds[num2] = num;
				hay[num2] = (credits[num2] = 0L);
			}
			hay[num2] += Math.Max(0, amount);
			credits[num2] += Math.Max(0L, value);
		}

		public (long hay, long credits) Read(double time)
		{
			long num = (long)Math.Floor(time);
			long num2 = 0L;
			long num3 = 0L;
			for (int i = 0; i < 60; i++)
			{
				if (seconds[i] <= num && num - seconds[i] < 60)
				{
					num2 += hay[i];
					num3 += credits[i];
				}
			}
			return (hay: num2, credits: num3);
		}
	}
}
