using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class RescueRadioTreatment : MonoBehaviour
	{
		private AudioSource voice;

		private AudioSource hiss;

		private AudioSource cues;

		private HelicopterRescueSettings settings;

		private AudioClip open;

		private AudioClip close;

		private bool transmitting;

		public void Configure(AudioSource source, HelicopterRescueSettings config)
		{
			voice = source;
			settings = config;
			GameObject gameObject = new GameObject("Radio transmission texture");
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			hiss = gameObject.AddComponent<AudioSource>();
			cues = gameObject.AddComponent<AudioSource>();
			AudioSource[] array = new AudioSource[2] { hiss, cues };
			foreach (AudioSource obj in array)
			{
				obj.playOnAwake = false;
				obj.spatialBlend = 1f;
				obj.dopplerLevel = 0f;
				obj.minDistance = 1f;
				obj.maxDistance = 18f;
				obj.ignoreListenerPause = true;
			}
			hiss.clip = global::RecoveryAudio.Resolve(Resources.Load<AudioClip>("Audio/Rescue/RadioStaticLoop"));
			hiss.loop = true;
			hiss.volume = 0f;
			open = Resources.Load<AudioClip>("Audio/Rescue/RadioOpen");
			close = Resources.Load<AudioClip>("Audio/Rescue/RadioClose");
		}

		private void LateUpdate()
		{
			if (voice == null || hiss == null)
			{
				return;
			}
			bool isPlaying = voice.isPlaying;
			AudioSource audioSource = hiss;
			float spatialBlend = (cues.spatialBlend = voice.spatialBlend);
			audioSource.spatialBlend = spatialBlend;
			if (isPlaying != transmitting)
			{
				AudioClip audioClip = (isPlaying ? open : close);
				if (audioClip != null)
				{
					cues.PlayOneShot(global::RecoveryAudio.Resolve(audioClip), settings.RadioCueVolume);
				}
				transmitting = isPlaying;
			}
			if (isPlaying && !hiss.isPlaying && hiss.clip != null)
			{
				hiss.Play();
			}
			hiss.volume = Mathf.MoveTowards(hiss.volume, isPlaying ? settings.RadioStaticVolume : 0f, Time.unscaledDeltaTime * 0.65f);
			if (!isPlaying && hiss.volume <= 0f)
			{
				hiss.Stop();
			}
		}
	}
}
