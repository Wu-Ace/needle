namespace NeedleInAHaystack
{
	internal sealed class LeaderboardUploadGate
	{
		private double nextAt;

		private bool active;

		public bool TryStart(double now)
		{
			if (active || now < nextAt)
			{
				return false;
			}
			active = true;
			nextAt = now + 61.0;
			return true;
		}

		public void Complete()
		{
			active = false;
		}
	}
}
