using UnityEngine;

namespace NeedleInAHaystack
{
	public static class MusicVolumePlayback
	{
		public const float DefaultMusicVolume = 0.5f;

		public const float StoryMusicFloor = 0.2f;

		public static float ResolveSourceVolume(float authoredVolume)
		{
			float value = (LocalPauseSettingsService.Instance?.EffectiveSettings)?.musicVolume ?? 0.5f;
			return Mathf.Clamp01(authoredVolume) * Mathf.Clamp01(value);
		}

		public static float ResolveStoryVolume(float authoredVolume)
		{
			LocalGameSettings localGameSettings = LocalPauseSettingsService.Instance?.EffectiveSettings;
			float value = localGameSettings?.musicVolume ?? 0.5f;
			float value2 = localGameSettings?.masterVolume ?? 1f;
			float b = Mathf.Clamp01(Mathf.Clamp01(value) / 0.5f);
			return Mathf.Clamp01(authoredVolume) * Mathf.Max(0.2f, b) * Mathf.Max(0.2f, Mathf.Clamp01(value2));
		}
	}
}
