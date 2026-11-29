using UnityEngine;

namespace NeedleInAHaystack
{
	public struct SnakeAttentionCycle
	{
		private float deadline;

		private float lastSeenAt;

		private float retreatStartedAt;

		private float wakeAt;

		public static float RestCooldownSeconds
		{
			get
			{
				if (!FullGameFeatures.Enabled)
				{
					return 5f;
				}
				return 20f;
			}
		}

		public bool Retreating { get; private set; }

		public void Awaken(float now, float duration)
		{
			deadline = now + Mathf.Max(1f, duration);
			lastSeenAt = now;
			Retreating = false;
			wakeAt = float.PositiveInfinity;
		}

		public bool TickPursuit(float now, bool seesTarget, float loseSightSeconds)
		{
			if (seesTarget)
			{
				lastSeenAt = now;
			}
			if (now < deadline && now - lastSeenAt < Mathf.Max(1f, loseSightSeconds))
			{
				return false;
			}
			Retreating = true;
			retreatStartedAt = now;
			return true;
		}

		public bool TryRest(float now, bool grounded, bool arrived)
		{
			if (!Retreating || !grounded || now - retreatStartedAt < 2f || (!arrived && now - retreatStartedAt < 8f))
			{
				return false;
			}
			Retreating = false;
			wakeAt = now + RestCooldownSeconds;
			return true;
		}

		public bool CanWake(float now)
		{
			return now >= wakeAt;
		}
	}
}
