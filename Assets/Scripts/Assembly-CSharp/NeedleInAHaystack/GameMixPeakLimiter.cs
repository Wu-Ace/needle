using System;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class GameMixPeakLimiter : MonoBehaviour
	{
		private const float PeakCeiling = 0.50f;
		private volatile float releaseStep;
		private float gain = 1f;

		private void OnEnable()
		{
			UpdateReleaseTime(false);
			AudioSettings.OnAudioConfigurationChanged += UpdateReleaseTime;
		}

		private void OnDisable()
		{
			AudioSettings.OnAudioConfigurationChanged -= UpdateReleaseTime;
		}

		private void UpdateReleaseTime(bool deviceChanged)
		{
			int rate = Math.Max(1, AudioSettings.outputSampleRate);
			releaseStep = (float)(1.0 - Math.Exp(-1.0 / (0.075 * rate)));
		}

		private void OnAudioFilterRead(float[] samples, int channels)
		{
			// Link channels so overlapping gift sounds cannot shift the stereo image.
			float release = releaseStep;
			for (int frame = 0; frame < samples.Length; frame += channels)
			{
				float peak = 0f;
				for (int c = 0; c < channels; c++)
					peak = Math.Max(peak, Math.Abs(samples[frame + c]));
				float target = peak > PeakCeiling ? PeakCeiling / peak : 1f;
				gain = Math.Min(target, gain + (1f - gain) * release);
				if (gain < 1f)
					for (int c = 0; c < channels; c++)
						samples[frame + c] *= gain;
			}
		}
	}
}
