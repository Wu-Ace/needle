using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class GameplaySfxPlayback
	{
		public static void ConfigureSpatialSource(AudioSource source, float minimumDistance, float maximumDistance)
		{
			if (!(source == null))
			{
				source.playOnAwake = false;
				source.loop = false;
				source.spatialBlend = 1f;
				source.rolloffMode = AudioRolloffMode.Logarithmic;
				source.minDistance = Mathf.Max(0.01f, minimumDistance);
				source.maxDistance = Mathf.Max(source.minDistance, maximumDistance);
				source.dopplerLevel = 0f;
			}
		}

		public static void ConfigureSpatialLoopSource(AudioSource source, float minimumDistance, float maximumDistance)
		{
			ConfigureSpatialSource(source, minimumDistance, maximumDistance);
			if (source != null)
			{
				source.loop = true;
			}
		}

		public static void PlayOneShot(AudioSource source, AudioClip clip, float authoredVolume)
		{
			if (!(source == null) && !(clip == null))
			{
				source.PlayOneShot(global::RecoveryAudio.Resolve(clip), ResolveSfxVolume(authoredVolume));
			}
		}

		public static void ApplyLoopVolume(AudioSource source, float authoredVolume)
		{
			if (!(source == null))
			{
				source.volume = ResolveSfxVolume(authoredVolume);
			}
		}

		internal static float ResolveSfxVolume(float authoredVolume)
		{
			return Mathf.Clamp01((LocalPauseSettingsService.Instance?.EffectiveSettings)?.sfxVolume ?? 1f) * Mathf.Clamp01(authoredVolume);
		}
	}
}
