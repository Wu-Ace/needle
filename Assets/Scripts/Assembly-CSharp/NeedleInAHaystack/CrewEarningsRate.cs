using System.Collections.Generic;

namespace NeedleInAHaystack
{
	internal sealed class CrewEarningsRate
	{
		internal const float WindowSeconds = 60f;

		internal const float SettleSeconds = 2f;

		private readonly Queue<(float time, long credits)> window = new Queue<(float, long)>();

		private object source;

		private long lastBalance = long.MinValue;

		private long inWindow;

		private long best;

		private float trackingSince;

		public long PerMinute => inWindow;

		public long BestMinute => best;

		public void Sample(object currentSource, long balance, float now)
		{
			if (currentSource != source)
			{
				source = currentSource;
				window.Clear();
				inWindow = (best = 0L);
				lastBalance = long.MinValue;
				trackingSince = now;
			}
			if (lastBalance != long.MinValue && balance > lastBalance && now - trackingSince >= 2f)
			{
				long num = balance - lastBalance;
				window.Enqueue((now, num));
				inWindow += num;
			}
			lastBalance = balance;
			while (window.Count > 0 && now - window.Peek().time > 60f)
			{
				inWindow -= window.Dequeue().credits;
			}
			if (now - trackingSince >= 62f && inWindow > best)
			{
				best = inWindow;
			}
		}
	}
}
