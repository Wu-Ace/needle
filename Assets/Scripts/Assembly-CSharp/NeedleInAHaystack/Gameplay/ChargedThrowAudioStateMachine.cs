using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class ChargedThrowAudioStateMachine
	{
		private float chargeStartedAt;

		private float fullChargeSeconds = 1f;

		private float reachesMaximumAt;

		public ChargedThrowAudioPhase Phase { get; private set; }

		public uint SessionGeneration { get; private set; }

		public bool Begin(float now, float fullChargeSeconds)
		{
			if (Phase != ChargedThrowAudioPhase.Idle)
			{
				return false;
			}
			chargeStartedAt = now;
			this.fullChargeSeconds = Mathf.Max(0.1f, fullChargeSeconds);
			reachesMaximumAt = now + this.fullChargeSeconds;
			Phase = ChargedThrowAudioPhase.Charging;
			SessionGeneration++;
			return true;
		}

		public float ResolveCharge01(float now)
		{
			if (Phase != ChargedThrowAudioPhase.Idle)
			{
				return Mathf.Clamp01((now - chargeStartedAt) / fullChargeSeconds);
			}
			return 0f;
		}

		public bool Advance(float now)
		{
			if (Phase != ChargedThrowAudioPhase.Charging || now < reachesMaximumAt)
			{
				return false;
			}
			Phase = ChargedThrowAudioPhase.MaximumTicks;
			return true;
		}

		public bool CanStartMaximumTick(bool voiceIsPlaying)
		{
			if (Phase == ChargedThrowAudioPhase.MaximumTicks)
			{
				return !voiceIsPlaying;
			}
			return false;
		}

		public void End()
		{
			Phase = ChargedThrowAudioPhase.Idle;
			chargeStartedAt = 0f;
			fullChargeSeconds = 1f;
			reachesMaximumAt = 0f;
		}
	}
}
