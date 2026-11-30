using UnityEngine;

namespace NeedleInAHaystack
{
	internal sealed class ClawMachineMusic
	{
		private const float AuthoredVolume = 0.35f;

		private const float FadeInSeconds = 0.4f;

		private const float FadeOutSeconds = 0.3f;

		private readonly AudioSource source;

		private float gain;

		private bool running;

		internal ClawMachineMusic(Transform station)
		{
			GameObject gameObject = new GameObject("Claw arcade music");
			gameObject.transform.SetParent(station, worldPositionStays: false);
			source = gameObject.AddComponent<AudioSource>();
			source.playOnAwake = false;
			source.loop = true;
			source.spatialBlend = 1f;
			source.minDistance = 2f;
			source.maxDistance = 24f;
			source.rolloffMode = AudioRolloffMode.Linear;
			source.spatialize = false;
			source.spatializePostEffects = false;
			source.dopplerLevel = 0f;
			source.panStereo = 0f;
			source.volume = 0f;
			source.clip = global::RecoveryAudio.Resolve(Resources.Load<AudioClip>("Audio/ClawMachine/Music/Plushie Claw Drift"));
		}

		internal void Tick(bool roundActive, float deltaTime)
		{
			if (!(source == null) && (roundActive || running || !(gain <= 0f)))
			{
				if (roundActive && !running && source.clip != null)
				{
					running = true;
					source.Play();
				}
				gain = Mathf.MoveTowards(gain, roundActive ? 1f : 0f, Mathf.Max(0f, deltaTime) / (roundActive ? 0.4f : 0.3f));
				source.volume = MusicVolumePlayback.ResolveSourceVolume(0.35f) * gain;
				if (!roundActive && gain <= 0f)
				{
					Stop();
				}
			}
		}

		internal void Stop()
		{
			if (source != null)
			{
				source.Stop();
				source.volume = 0f;
			}
			gain = 0f;
			running = false;
		}

		internal void Dispose()
		{
			Stop();
			if (source != null)
			{
				Object.Destroy(source.gameObject);
			}
		}
	}
}
