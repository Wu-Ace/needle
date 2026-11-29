using System.Collections.Generic;

namespace NeedleInAHaystack
{
	internal sealed class CrewTextChatRateLimit
	{
		private readonly Queue<double> recent = new Queue<double>();

		private double last = double.NegativeInfinity;

		public bool TryAccept(double now)
		{
			if (now - last < 0.35)
			{
				return false;
			}
			while (recent.Count > 0 && now - recent.Peek() >= 5.0)
			{
				recent.Dequeue();
			}
			if (recent.Count >= 4)
			{
				return false;
			}
			recent.Enqueue(now);
			last = now;
			return true;
		}
	}
}
