using System.Collections.Generic;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class HayPredictionWindow
	{
		private readonly Dictionary<int, float> started = new Dictionary<int, float>();

		public int Count => started.Count;

		public bool Add(int logical, float now)
		{
			return started.TryAdd(logical, now);
		}

		public void Remove(int logical)
		{
			started.Remove(logical);
		}

		public bool Expired(int logical, float now, float timeout)
		{
			if (started.TryGetValue(logical, out var value))
			{
				return now - value >= timeout;
			}
			return false;
		}

		public void Clear()
		{
			started.Clear();
		}
	}
}
