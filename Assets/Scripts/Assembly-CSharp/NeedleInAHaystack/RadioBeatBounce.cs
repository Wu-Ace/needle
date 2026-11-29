using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class RadioBeatBounce : MonoBehaviour
	{
		private const int CurrentSettingsVersion = 1;

		private const float LegacyMaximumScalePulse = 0.085f;

		private const float DefaultMaximumScalePulse = 0.14f;

		[SerializeField]
		private AudioSource explicitSource;

		[SerializeField]
		[Range(0f, 0.2f)]
		private float maximumScalePulse = 0.14f;

		[Tooltip("How quickly the visual settles after a peak. Rising samples are applied immediately.")]
		[SerializeField]
		[Min(0f)]
		private float release = 4.5f;

		[SerializeField]
		[Range(0f, 0.2f)]
		private float noiseFloor = 0.014f;

		[SerializeField]
		[Min(0.1f)]
		private float amplitudeGain = 8.5f;

		[SerializeField]
		[Min(0.1f)]
		private float bassGain = 42f;

		[SerializeField]
		[HideInInspector]
		private int settingsVersion;

		private readonly float[] waveform = new float[64];

		private readonly float[] spectrum = new float[64];

		private Vector3 restScale;

		private Vector3 lastAppliedScale;

		private float pulseMultiplier = 1f;

		private float smoothedLevel;

		public void Configure(AudioSource source, float scalePulse = 0.14f, float attack = 9f, float decay = 4.5f)
		{
			explicitSource = source;
			maximumScalePulse = Mathf.Clamp(scalePulse, 0f, 0.2f);
			release = Mathf.Max(0.01f, decay);
			settingsVersion = 1;
		}

		private void Awake()
		{
			UpgradeLegacySettings();
			CaptureRestScale(base.transform.localScale);
		}

		private void OnEnable()
		{
			UpgradeLegacySettings();
			CaptureRestScale(base.transform.localScale);
		}

		private void LateUpdate()
		{
			if ((base.transform.localScale - lastAppliedScale).sqrMagnitude > 1E-06f)
			{
				CaptureRestScale(base.transform.localScale / Mathf.Max(0.0001f, pulseMultiplier));
			}
			AudioSource audioSource = ResolveSource();
			float musicVolume = MusicVolumePlayback.ResolveSourceVolume(1f);
			bool flag = audioSource != null && audioSource.isPlaying;
			float level = 0f;
			if (flag && !RadioBeatEnvelope.TrySample(audioSource, out level))
			{
				level = SampleLevel(audioSource, musicVolume);
			}
			smoothedLevel = UpdateEnvelope(smoothedLevel, level, release, Time.unscaledDeltaTime, flag);
			pulseMultiplier = ResolvePulseMultiplier(smoothedLevel, maximumScalePulse);
			lastAppliedScale = restScale * pulseMultiplier;
			base.transform.localScale = lastAppliedScale;
		}

		private void OnDisable()
		{
			if (restScale.sqrMagnitude > 0f)
			{
				base.transform.localScale = restScale;
			}
			pulseMultiplier = 1f;
			smoothedLevel = 0f;
			lastAppliedScale = base.transform.localScale;
		}

		private AudioSource ResolveSource()
		{
			if (explicitSource != null)
			{
				return explicitSource;
			}
			AudioSource componentInParent = GetComponentInParent<AudioSource>();
			if (componentInParent != null)
			{
				return componentInParent;
			}
			if (!RadioCarryPlaybackHost.TryGetPresentationSource(out var source))
			{
				return null;
			}
			return source;
		}

		private float SampleLevel(AudioSource source, float musicVolume)
		{
			source.GetOutputData(waveform, 0);
			float num = 0f;
			for (int i = 0; i < waveform.Length; i++)
			{
				num += waveform[i] * waveform[i];
			}
			float num2 = Mathf.Sqrt(num / (float)waveform.Length);
			source.GetSpectrumData(spectrum, 0, FFTWindow.BlackmanHarris);
			float num3 = 0f;
			int num4 = Mathf.Min(8, spectrum.Length);
			for (int j = 0; j < num4; j++)
			{
				num3 += spectrum[j];
			}
			num3 /= (float)Mathf.Max(1, num4);
			return Mathf.Clamp01((RestoreLevelBeforeMusicVolume(Mathf.Max(num2 * amplitudeGain, num3 * bassGain), musicVolume) - noiseFloor) / Mathf.Max(0.001f, 1f - noiseFloor));
		}

		private static float RestoreLevelBeforeMusicVolume(float sampledLevel, float musicVolume)
		{
			if (sampledLevel <= 0f || musicVolume <= 0f)
			{
				return 0f;
			}
			return sampledLevel / musicVolume;
		}

		private static float UpdateEnvelope(float currentLevel, float sampledLevel, float releaseSpeed, float deltaTime, bool playing)
		{
			if (!playing)
			{
				return 0f;
			}
			currentLevel = Mathf.Clamp01(currentLevel);
			sampledLevel = Mathf.Clamp01(sampledLevel);
			if (sampledLevel >= currentLevel)
			{
				return sampledLevel;
			}
			float t = 1f - Mathf.Exp((0f - Mathf.Max(0.01f, releaseSpeed)) * Mathf.Max(0f, deltaTime));
			return Mathf.Lerp(currentLevel, sampledLevel, t);
		}

		private static float ResolvePulseMultiplier(float level, float scalePulse)
		{
			return 1f + Mathf.Pow(Mathf.Clamp01(level), 0.72f) * Mathf.Max(0f, scalePulse);
		}

		private void UpgradeLegacySettings()
		{
			if (settingsVersion < 1)
			{
				if (Mathf.Approximately(maximumScalePulse, 0.085f))
				{
					maximumScalePulse = 0.14f;
				}
				settingsVersion = 1;
			}
		}

		private void CaptureRestScale(Vector3 scale)
		{
			restScale = scale;
			lastAppliedScale = scale;
			pulseMultiplier = 1f;
			smoothedLevel = 0f;
		}
	}
}
