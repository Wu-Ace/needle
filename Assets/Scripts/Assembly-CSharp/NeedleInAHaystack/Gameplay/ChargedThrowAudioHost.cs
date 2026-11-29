using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class ChargedThrowAudioHost : MonoBehaviour
	{
		private const float ChargeStartVolume = 0.62f;

		private const float ChargeBuildupVolume = 0.48f;

		private const float MaximumTickVolume = 0.58f;

		private const float RefreshLeaseSeconds = 0.3f;

		private readonly ChargedThrowAudioStateMachine state = new ChargedThrowAudioStateMachine();

		private readonly AudioShuffleBag startBag = new AudioShuffleBag(917107021u);

		private readonly AudioShuffleBag buildupBag = new AudioShuffleBag(2351282147u);

		private Object owner;

		private Transform anchor;

		private AudioSource source;

		private GameplaySfxLibrary library;

		private AudioShuffleBag maximumTickBag;

		private float lastRefreshAt = float.NegativeInfinity;

		internal ChargedThrowAudioPhase Phase => state.Phase;

		internal bool TryGetActiveCharge01(out float charge01)
		{
			if (owner == null || anchor == null || state.Phase == ChargedThrowAudioPhase.Idle)
			{
				charge01 = 0f;
				return false;
			}
			charge01 = state.ResolveCharge01(Time.unscaledTime);
			return true;
		}

		public void BeginCharge(Object requestedOwner, Transform requestedAnchor, float fullChargeSeconds)
		{
			if (requestedOwner == null || requestedAnchor == null)
			{
				return;
			}
			if (owner == requestedOwner && state.Phase != ChargedThrowAudioPhase.Idle)
			{
				anchor = requestedAnchor;
				lastRefreshAt = Time.unscaledTime;
				return;
			}
			StopImmediately();
			owner = requestedOwner;
			anchor = requestedAnchor;
			lastRefreshAt = Time.unscaledTime;
			if (state.Begin(Time.unscaledTime, fullChargeSeconds))
			{
				uint seed = 0xB5297A4Du ^ (state.SessionGeneration * 1759714724);
				maximumTickBag = new AudioShuffleBag(seed);
				if (ResolveLibraryAndSource())
				{
					source.transform.position = anchor.position;
					source.pitch = 1f;
					source.volume = 1f;
					PlayChargeLayer(startBag.Next(library.GetEventBank(GameplaySfxEvent.ThrowChargeStart)), 0.62f);
					PlayChargeLayer(buildupBag.Next(library.GetEventBank(GameplaySfxEvent.ThrowChargeBuildup)), 0.48f);
				}
			}
		}

		public void RefreshCharge(Object requestedOwner, Transform requestedAnchor)
		{
			if (!(owner != requestedOwner) && state.Phase != ChargedThrowAudioPhase.Idle)
			{
				if (requestedAnchor == null)
				{
					EndCharge(requestedOwner);
					return;
				}
				anchor = requestedAnchor;
				lastRefreshAt = Time.unscaledTime;
			}
		}

		public void EndCharge(Object requestedOwner)
		{
			if (!(owner != requestedOwner))
			{
				StopImmediately();
			}
		}

		private void Update()
		{
			if (state.Phase == ChargedThrowAudioPhase.Idle)
			{
				return;
			}
			if (owner == null || anchor == null)
			{
				StopImmediately();
				return;
			}
			if (Time.unscaledTime - lastRefreshAt > 0.3f)
			{
				StopImmediately();
				return;
			}
			if (source != null)
			{
				source.transform.position = anchor.position;
			}
			if (state.Advance(Time.unscaledTime))
			{
				StopSource();
			}
			if (state.CanStartMaximumTick(source != null && source.isPlaying))
			{
				PlayNextMaximumTick();
			}
		}

		private void PlayNextMaximumTick()
		{
			if (ResolveLibraryAndSource() && maximumTickBag != null)
			{
				AudioClip[] eventBank = library.GetEventBank(GameplaySfxEvent.ThrowMaxTick);
				AudioClip audioClip = maximumTickBag.Next(eventBank);
				if (!(audioClip == null))
				{
					byte variant = ResolveVariant(eventBank, audioClip);
					source.clip = global::RecoveryAudio.Resolve(audioClip);
					source.pitch = 1f;
					source.volume = GameplaySfxPlayback.ResolveSfxVolume(0.58f * library.GetEventVolumeScale(GameplaySfxEvent.ThrowMaxTick, variant));
					source.Play();
				}
			}
		}

		private void PlayChargeLayer(AudioClip clip, float volume)
		{
			if (!(source == null) && !(clip == null))
			{
				source.PlayOneShot(global::RecoveryAudio.Resolve(clip), GameplaySfxPlayback.ResolveSfxVolume(volume));
			}
		}

		private bool ResolveLibraryAndSource()
		{
			GameplaySfxLibrary gameplaySfxLibrary = GameplaySfxLibrary.ResolveActiveLibrary();
			if (gameplaySfxLibrary == null)
			{
				return false;
			}
			if (library != gameplaySfxLibrary)
			{
				library = gameplaySfxLibrary;
				if (source != null)
				{
					source.outputAudioMixerGroup = library.WorldOutput;
				}
			}
			if (source != null)
			{
				return true;
			}
			source = base.gameObject.AddComponent<AudioSource>();
			source.playOnAwake = false;
			source.loop = false;
			source.spatialBlend = 0f;
			source.dopplerLevel = 0f;
			source.outputAudioMixerGroup = library.WorldOutput;
			return true;
		}

		public void ResetForPlayerLifecycle()
		{
			StopImmediately();
		}

		private void StopImmediately()
		{
			StopSource();
			state.End();
			owner = null;
			anchor = null;
			maximumTickBag = null;
			lastRefreshAt = float.NegativeInfinity;
		}

		private void StopSource()
		{
			if (!(source == null))
			{
				source.Stop();
				source.clip = global::RecoveryAudio.Resolve(null);
			}
		}

		private static byte ResolveVariant(AudioClip[] bank, AudioClip clip)
		{
			if (bank == null || clip == null)
			{
				return 0;
			}
			int num = Mathf.Min(bank.Length, 256);
			for (int i = 0; i < num; i++)
			{
				if (bank[i] == clip)
				{
					return (byte)i;
				}
			}
			return 0;
		}

		private void OnDisable()
		{
			StopImmediately();
		}
	}
}
