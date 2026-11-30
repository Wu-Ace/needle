using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class AirstrikeScore : MonoBehaviour
	{
		private AudioSource music;

		private AudioSource siren;

		private static float trackDuration = -1f;

		private bool started;

		private float fadeStartedAt = -1f;

		private float fadeSeconds;

		internal static float TrackDuration
		{
			get
			{
				if (trackDuration >= 0f)
				{
					return trackDuration;
				}
				AudioClip audioClip = Resources.Load<AudioClip>("FullGameTools/Audio/AirstrikeMusic/AirstrikeMusic");
				AudioClip audioClip2 = Resources.Load<AudioClip>("FullGameTools/Audio/BombingSiren/BombingSiren");
				return trackDuration = Mathf.Max((audioClip != null) ? audioClip.length : 0f, (audioClip2 != null) ? audioClip2.length : 0f);
			}
		}

		internal static bool SirenEnabled
		{
			get
			{
				LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
				if ((object)instance == null)
				{
					return true;
				}
				return instance.EffectiveSettings?.airstrikeSiren != false;
			}
		}

		public void Begin(float elapsed)
		{
			if (!started)
			{
				started = true;
				music = Create(Resources.Load<AudioClip>("FullGameTools/Audio/AirstrikeMusic/AirstrikeMusic"), elapsed, 0);
				siren = Create(Resources.Load<AudioClip>("FullGameTools/Audio/BombingSiren/BombingSiren"), elapsed, 16);
				RecoveryGiftSound.SetAirstrikeMusic(music);
			}
		}

		private AudioSource Create(AudioClip clip, float elapsed, int priority)
		{
			clip = global::RecoveryAudio.Resolve(clip);
			if (clip == null || elapsed >= clip.length)
			{
				return null;
			}
			AudioSource audioSource = base.gameObject.AddComponent<AudioSource>();
			audioSource.playOnAwake = false;
			audioSource.loop = false;
			audioSource.spatialBlend = 0f;
			audioSource.priority = priority;
			audioSource.clip = clip;
			audioSource.time = Mathf.Max(0f, elapsed);
			audioSource.volume = 0f;
			audioSource.Play();
			return audioSource;
		}

		private void Update()
		{
			float num = ((fadeStartedAt < 0f) ? 1f : (1f - Mathf.Clamp01((Time.unscaledTime - fadeStartedAt) / fadeSeconds)));
			if (num <= 0f)
			{
				Cancel();
				return;
			}
			if (music != null)
			{
				music.volume = MusicVolumePlayback.ResolveSourceVolume(AirstrikePolicy.MusicVolume * 0.55f) * num;
			}
			if (siren != null)
			{
				GameplaySfxPlayback.ApplyLoopVolume(siren, AirstrikePolicy.SirenVolume * 0.55f);
				siren.volume *= (SirenEnabled ? num : 0f);
			}
			if (started && !AudioListener.pause && (music == null || !music.isPlaying) && (siren == null || !siren.isPlaying))
			{
				Object.Destroy(base.gameObject);
			}
		}

		public void FadeOut(float seconds)
		{
			if (!(fadeStartedAt >= 0f))
			{
				fadeStartedAt = Time.unscaledTime;
				fadeSeconds = Mathf.Max(0.01f, seconds);
			}
		}

		public void Cancel()
		{
			if (music != null)
			{
				music.Stop();
			}
			if (siren != null)
			{
				siren.Stop();
			}
			Object.Destroy(base.gameObject);
		}
	}
}
