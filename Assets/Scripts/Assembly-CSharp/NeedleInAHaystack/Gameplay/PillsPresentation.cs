using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class PillsPresentation : MonoBehaviour
	{
		private readonly PillsMaterialPulse materialPulse = new PillsMaterialPulse();

		private AudioSource music;

		private ResourceRequest musicRequest;

		private AudioClip preparedMusic;

		private UniversalAdditionalCameraData effectCamera;

		private bool cameraPostProcessingBeforeEffect;

		private Volume volume;

		private VolumeProfile profile;

		private LensDistortion distortion;

		private ChromaticAberration chromatic;

		private ColorAdjustments color;

		private readonly float[] spectrum = new float[128];

		private float envelope;

		private float baseline = 0.001f;

		private float effectWeight;

		private float musicDuck = 1f;

		private static readonly int Pulse = Shader.PropertyToID("_PillsBeatPulse");

		internal static PillsPresentation Active { get; private set; }

		internal static float HudPulse
		{
			get
			{
				if (!(Active != null))
				{
					return 0f;
				}
				return (0.12f + Active.envelope * 0.22f) * Active.effectWeight;
			}
		}

		public void Prepare()
		{
			if (!FullGameFeatures.Enabled)
			{
				return;
			}
			materialPulse.Prepare(Time.unscaledTime);
			if (musicRequest == null)
			{
				musicRequest = Resources.LoadAsync<AudioClip>("FullGameTools/Audio/PillsMusic/Saloon Shuffle");
			}
			if (preparedMusic == null && musicRequest.isDone)
			{
				preparedMusic = musicRequest.asset as AudioClip;
				if (preparedMusic != null)
				{
					preparedMusic.LoadAudioData();
				}
			}
		}

		internal static bool RequiresPostProcessing(Camera camera)
		{
			if (Active != null && Active.effectWeight > 0f && camera != null)
			{
				return camera == Camera.main;
			}
			return false;
		}

		private void EnsureEffectCamera()
		{
			Camera main = Camera.main;
			if (!(main == null) && main.TryGetComponent<UniversalAdditionalCameraData>(out var component))
			{
				if (effectCamera != component)
				{
					RestoreCamera();
					effectCamera = component;
					cameraPostProcessingBeforeEffect = component.renderPostProcessing;
				}
				component.renderPostProcessing = true;
			}
		}

		private void RestoreCamera()
		{
			if (effectCamera != null)
			{
				effectCamera.renderPostProcessing = LocalPauseSettingsService.Instance?.EffectiveSettings?.postProcessing ?? cameraPostProcessingBeforeEffect;
			}
			effectCamera = null;
		}

		public bool OwnsVolume(Volume candidate)
		{
			return volume == candidate;
		}

		private bool EnsureResources()
		{
			if (!FullGameFeatures.Enabled)
			{
				base.enabled = false;
				return false;
			}
			Prepare();
			if (preparedMusic == null || preparedMusic.loadState != AudioDataLoadState.Loaded)
			{
				return false;
			}
			if (music == null)
			{
				music = base.gameObject.AddComponent<AudioSource>();
				music.playOnAwake = false;
				music.spatialBlend = 0f;
				music.loop = true;
				music.clip = global::RecoveryAudio.Resolve(preparedMusic);
				GameObject gameObject = new GameObject("Local pill color effect");
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				volume = gameObject.AddComponent<Volume>();
				volume.isGlobal = true;
				volume.priority = 200f;
				profile = ScriptableObject.CreateInstance<VolumeProfile>();
				volume.sharedProfile = profile;
				distortion = profile.Add<LensDistortion>(overrides: true);
				distortion.intensity.overrideState = true;
				chromatic = profile.Add<ChromaticAberration>(overrides: true);
				chromatic.intensity.overrideState = true;
				color = profile.Add<ColorAdjustments>(overrides: true);
				color.hueShift.overrideState = true;
			}
			return true;
		}

		public void SetEffectWeight(float weight)
		{
			weight = (FullGameFeatures.Enabled ? Mathf.Clamp01(weight) : 0f);
			if (weight <= 0f)
			{
				if (effectWeight > 0f || materialPulse.HasBindings)
				{
					base.enabled = false;
					OnDisable();
				}
			}
			else if (EnsureResources())
			{
				if (effectWeight <= 0f)
				{
					music.time = 0f;
					music.Play();
					envelope = 0f;
					baseline = 0.001f;
				}
				effectWeight = weight;
				Active = this;
				EnsureEffectCamera();
				base.enabled = true;
				volume.gameObject.SetActive(value: true);
				volume.enabled = true;
				volume.weight = effectWeight;
			}
		}

		private void Update()
		{
			if (!(music == null))
			{
				EnsureEffectCamera();
				bool flag = Time.unscaledTime - ProximityVoiceChat.LastRemoteSpeechTime < 0.6f;
				musicDuck = Mathf.MoveTowards(musicDuck, flag ? 0.35f : 1f, Time.unscaledDeltaTime * (flag ? 4f : 1.2f));
				music.volume = MusicVolumePlayback.ResolveSourceVolume(1f) * effectWeight * musicDuck;
				music.GetSpectrumData(spectrum, 0, FFTWindow.BlackmanHarris);
				float num = 0f;
				for (int i = 1; i < 12; i++)
				{
					num += spectrum[i];
				}
				baseline = Mathf.Lerp(baseline, num, 1f - Mathf.Exp(0f - Time.unscaledDeltaTime));
				float num2 = Mathf.Clamp01((num / Mathf.Max(0.0001f, baseline) - 0.7f) * 0.65f);
				envelope = Mathf.Lerp(envelope, num2, 1f - Mathf.Exp((0f - Time.unscaledDeltaTime) * (float)((num2 > envelope) ? 30 : 8)));
				Shader.SetGlobalFloat(Pulse, (0.18f + envelope * 0.42f) * effectWeight);
				float tripTime = Time.unscaledTime * 3f;
                distortion.intensity.value = -0.58f - envelope * 0.22f + Mathf.Sin(tripTime * 1.3f) * 0.12f;
                distortion.center.value = new Vector2(0.5f + Mathf.Sin(tripTime * 0.83f) * 0.22f, 0.5f + Mathf.Cos(tripTime * 1.07f) * 0.18f);
                distortion.xMultiplier.value = 0.75f + Mathf.Sin(tripTime * 1.17f) * 0.24f;
                distortion.yMultiplier.value = 0.75f + Mathf.Cos(tripTime * 0.93f) * 0.24f;
                distortion.scale.value = 1.08f + Mathf.Sin(tripTime * 1.5f) * 0.07f;
				chromatic.intensity.value = 0.75f + envelope * 0.25f;
				color.hueShift.value = Mathf.Sin(tripTime * 0.9f) * (85f + envelope * 65f);
			}
		}

		        private Camera shakenCamera;
        private Vector3 cameraPositionBeforeShake;
        private Quaternion cameraRotationBeforeShake;

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += BeginCameraShake;
            RenderPipelineManager.endCameraRendering += EndCameraShake;
        }

        private void BeginCameraShake(ScriptableRenderContext context, Camera camera)
        {
            if (effectWeight <= 0f || camera != Camera.main) return;
            RestoreShake();
            shakenCamera = camera;
            cameraPositionBeforeShake = camera.transform.localPosition;
            cameraRotationBeforeShake = camera.transform.localRotation;
            float t = Time.unscaledTime;
            float strength = effectWeight * (0.65f + envelope * 0.35f);
            camera.transform.localPosition += new Vector3(Mathf.Sin(t * 19f), Mathf.Sin(t * 23f + 1f), 0f) * (0.045f * strength);
            camera.transform.localRotation *= Quaternion.Euler(
                Mathf.Sin(t * 17f) * 2.8f * strength,
                Mathf.Sin(t * 21f + 0.7f) * 3.2f * strength,
                (Mathf.Sin(t * 9f) * 5f + Mathf.Sin(t * 27f) * 1.5f) * strength);
        }

        private void EndCameraShake(ScriptableRenderContext context, Camera camera)
        {
            if (camera == shakenCamera) RestoreShake();
        }

        private void RestoreShake()
        {
            if (shakenCamera != null)
            {
                shakenCamera.transform.localPosition = cameraPositionBeforeShake;
                shakenCamera.transform.localRotation = cameraRotationBeforeShake;
            }
            shakenCamera = null;
        }

		private void OnDisable()
		{
			RenderPipelineManager.beginCameraRendering -= BeginCameraShake;
            RenderPipelineManager.endCameraRendering -= EndCameraShake;
            RestoreShake();
            effectWeight = 0f;
			if (Active == this)
			{
				Active = null;
			}
			RestoreCamera();
			if (music != null)
			{
				music.Stop();
			}
			if (volume != null)
			{
				volume.weight = 0f;
				volume.enabled = false;
				volume.gameObject.SetActive(value: false);
			}
			Shader.SetGlobalFloat(Pulse, 0f);
			materialPulse.Restore();
		}

		private void OnDestroy()
		{
			OnDisable();
			materialPulse.Dispose();
			if (music != null)
			{
				Object.Destroy(music);
			}
			if (volume != null)
			{
				Object.Destroy(volume.gameObject);
			}
			if (profile != null)
			{
				Object.Destroy(profile);
			}
		}
	}
}


