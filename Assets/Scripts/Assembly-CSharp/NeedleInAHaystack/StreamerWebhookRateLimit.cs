using System;

namespace NeedleInAHaystack
{
	internal sealed class StreamerWebhookRateLimit
	{
		private readonly double burst;

		private readonly double perSecond;

		private double allowance;

		private double lastSeconds = double.NaN;

		public StreamerWebhookRateLimit(double burst = 60.0, double perSecond = 30.0)
		{
			this.burst = burst;
			this.perSecond = perSecond;
			allowance = burst;
		}

		public bool TryTake(double nowSeconds)
		{
			if (!double.IsNaN(lastSeconds) && nowSeconds > lastSeconds)
			{
				allowance = Math.Min(burst, allowance + (nowSeconds - lastSeconds) * perSecond);
			}
			lastSeconds = (double.IsNaN(lastSeconds) ? nowSeconds : Math.Max(lastSeconds, nowSeconds));
			if (allowance < 1.0)
			{
				return false;
			}
			allowance--;
			return true;
		}
	}
}
