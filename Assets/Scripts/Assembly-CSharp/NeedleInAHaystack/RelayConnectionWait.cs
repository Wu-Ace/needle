using System;

namespace NeedleInAHaystack
{
	internal sealed class RelayConnectionWait
	{
		private double deadline;

		private bool reachedPeer;

		internal RelayConnectionWait(double started, bool datagram)
		{
			deadline = started + (datagram ? 6.0 : 25.0);
		}

		internal bool ObservePeer(double now, bool connected)
		{
			if (!connected || reachedPeer)
			{
				return false;
			}
			reachedPeer = true;
			deadline = Math.Max(deadline, now + 45.0);
			return true;
		}

		internal bool Expired(double now)
		{
			return now >= deadline;
		}
	}
}
