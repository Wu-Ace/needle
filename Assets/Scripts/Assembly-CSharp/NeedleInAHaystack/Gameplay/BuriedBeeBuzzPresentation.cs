using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class BuriedBeeBuzzPresentation : MonoBehaviour
	{
		private sealed class Voice
		{
			public uint SourceId;

			public AudioSource Source;

			public AudioLowPassFilter LowPass;

			public ParticleSystem Scouts;

			public readonly ParticleSystem.Particle[] ScoutParticles = new ParticleSystem.Particle[3];

			public float LastRefreshAt = float.NegativeInfinity;

			public float TargetVolume;

			public float Clarity;

			public float BasePitch;

			public float SurgeUntil;

			public bool AllowScouts;

			public bool Active;
		}

		internal const int MaximumBuzzVoices = 8;

		internal const bool YellowQuadScoutParticlesEnabled = false;

		private const float VoiceFreshSeconds = 0.75f;

		private const float VoiceRecycleSeconds = 1.8f;

		internal const float BuzzMinimumDistance = 0.65f;

		internal const float BuzzMaximumDistance = 6.5f;

		private static BuriedBeeBuzzPresentation instance;

		private static AudioClip buzzClip;

		private static Material scoutMaterial;

		private readonly Dictionary<uint, Voice> bySource = new Dictionary<uint, Voice>(8);

		private readonly Voice[] voices = new Voice[8];

		private readonly List<HaystackDirector> cachedDirectors = new List<HaystackDirector>(2);

		private float nextDirectorRefreshAt;

		private AudioMixerGroup ambienceOutput;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void EnsureRuntime()
		{
			if (!(instance != null))
			{
				GameObject obj = new GameObject("Buried Bee Buzz Presentation");
				UnityEngine.Object.DontDestroyOnLoad(obj);
				instance = obj.AddComponent<BuriedBeeBuzzPresentation>();
			}
		}

		private void Awake()
		{
			if (instance != null && instance != this)
			{
				base.enabled = false;
				return;
			}
			instance = this;
			GetOrCreateBuzzClip();
			ResolveMixerRouting();
			for (int i = 0; i < voices.Length; i++)
			{
				voices[i] = CreateVoice(i);
			}
		}

		public static void Refresh(uint sourceId, Vector3 position, float intensity, bool allowScouts = true)
		{
			if (sourceId != 0)
			{
				EnsureRuntime();
				Voice voice = instance.Acquire(sourceId);
				float num = Mathf.Clamp01(intensity);
				float num2 = BuriedBeePolishPolicy.ResolveWarningClarity(instance.ResolveSurroundingDensity(position), num);
				voice.Source.transform.position = position;
				voice.LastRefreshAt = Time.unscaledTime;
				voice.Clarity = num2;
				voice.AllowScouts = allowScouts;
				voice.TargetVolume = ((num <= 0.001f) ? 0f : (Mathf.Lerp(0.026f, 0.15f, num) * Mathf.Lerp(0.48f, 1.12f, num2)));
				voice.BasePitch = 0.9f + (float)(sourceId % 9) * 0.008f;
				if (!voice.Source.isPlaying)
				{
					voice.Source.Play();
				}
			}
		}

		public static void Surge(uint sourceId, Vector3 position)
		{
			if (sourceId != 0)
			{
				Refresh(sourceId, position, 1f, allowScouts: false);
				if (instance.bySource.TryGetValue(sourceId, out var value))
				{
					value.SurgeUntil = Time.unscaledTime + 0.34f;
				}
			}
		}

		public static void Release(uint sourceId)
		{
			if (!(instance == null) && sourceId != 0 && instance.bySource.TryGetValue(sourceId, out var value))
			{
				value.LastRefreshAt = float.NegativeInfinity;
				value.TargetVolume = 0f;
				value.AllowScouts = false;
				value.Scouts.SetParticles(value.ScoutParticles, 0);
			}
		}

		private Voice Acquire(uint sourceId)
		{
			if (bySource.TryGetValue(sourceId, out var value))
			{
				return value;
			}
			Voice voice = null;
			for (int i = 0; i < voices.Length; i++)
			{
				Voice voice2 = voices[i];
				if (!voice2.Active)
				{
					voice = voice2;
					break;
				}
				if (voice == null || voice2.LastRefreshAt < voice.LastRefreshAt)
				{
					voice = voice2;
				}
			}
			if (voice.Active)
			{
				bySource.Remove(voice.SourceId);
				voice.Source.Stop();
				voice.Scouts.SetParticles(voice.ScoutParticles, 0);
			}
			voice.SourceId = sourceId;
			voice.Active = true;
			voice.TargetVolume = 0f;
			voice.Source.volume = 0f;
			voice.SurgeUntil = float.NegativeInfinity;
			voice.AllowScouts = false;
			bySource[sourceId] = voice;
			return voice;
		}

		private void Update()
		{
			float unscaledTime = Time.unscaledTime;
			for (int i = 0; i < voices.Length; i++)
			{
				Voice voice = voices[i];
				if (voice != null && voice.Active)
				{
					bool num = unscaledTime - voice.LastRefreshAt <= 0.75f;
					bool flag = unscaledTime < voice.SurgeUntil;
					float num2 = (num ? voice.TargetVolume : 0f);
					if (flag)
					{
						num2 = Mathf.Max(num2, 0.24f);
					}
					voice.Source.volume = Mathf.MoveTowards(voice.Source.volume, num2, Time.unscaledDeltaTime * (flag ? 1.8f : 0.3f));
					float target = voice.BasePitch + voice.Clarity * 0.14f + (flag ? 0.22f : 0f);
					voice.Source.pitch = Mathf.MoveTowards(voice.Source.pitch, target, Time.unscaledDeltaTime * 2.5f);
					voice.LowPass.cutoffFrequency = Mathf.Lerp(720f, 9800f, voice.Clarity);
					int count = 0;
					UpdateScouts(voice, count, unscaledTime, GameplayPresentationSettings.ReducedMotion);
					if (!(num | flag) && !(voice.Source.volume > 0.001f) && !(unscaledTime - voice.LastRefreshAt <= 1.8f))
					{
						Deactivate(voice);
					}
				}
			}
		}

		private static void UpdateScouts(Voice voice, int count, float now, bool reducedMotion)
		{
			count = Mathf.Clamp(count, 0, 3);
			if (count == 0)
			{
				voice.Scouts.SetParticles(voice.ScoutParticles, 0);
				return;
			}
			Vector3 vector = voice.Source.transform.position + Vector3.up * 0.24f;
			for (int i = 0; i < count; i++)
			{
				float num = (reducedMotion ? 0f : (now * (5.2f + (float)i * 0.55f))) + (float)i * MathF.PI * 2f / (float)count + (float)voice.SourceId * 0.013f;
				float num2 = 0.18f + (float)i * 0.035f;
				Vector3 position = vector + new Vector3(Mathf.Cos(num) * num2, Mathf.Sin(num * 1.7f) * 0.07f, Mathf.Sin(num) * num2);
				voice.ScoutParticles[i] = new ParticleSystem.Particle
				{
					position = position,
					velocity = Vector3.zero,
					remainingLifetime = 0.2f,
					startLifetime = 0.2f,
					startSize = 0.055f,
					startColor = Color.white,
					rotation3D = new Vector3(0f, num * 57.29578f, 0f)
				};
			}
			voice.Scouts.SetParticles(voice.ScoutParticles, count);
		}

		private void Deactivate(Voice voice)
		{
			bySource.Remove(voice.SourceId);
			voice.Source.Stop();
			voice.Source.volume = 0f;
			voice.Scouts.SetParticles(voice.ScoutParticles, 0);
			voice.SourceId = 0u;
			voice.Active = false;
			voice.TargetVolume = 0f;
			voice.AllowScouts = false;
		}

		private Voice CreateVoice(int index)
		{
			GameObject gameObject = new GameObject($"Bee Warning Voice {index + 1:00}");
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			AudioSource audioSource = gameObject.AddComponent<AudioSource>();
			audioSource.clip = global::RecoveryAudio.Resolve(buzzClip);
			audioSource.loop = true;
			audioSource.playOnAwake = false;
			audioSource.spatialBlend = 1f;
			audioSource.dopplerLevel = 0.05f;
			audioSource.rolloffMode = AudioRolloffMode.Linear;
			audioSource.minDistance = 0.65f;
			audioSource.maxDistance = 6.5f;
			audioSource.volume = 0f;
			audioSource.outputAudioMixerGroup = ambienceOutput;
			AudioLowPassFilter audioLowPassFilter = gameObject.AddComponent<AudioLowPassFilter>();
			audioLowPassFilter.cutoffFrequency = 720f;
			audioLowPassFilter.lowpassResonanceQ = 1.1f;
			GameObject obj = new GameObject("Scout Bees");
			obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
			ParticleSystem particleSystem = obj.AddComponent<ParticleSystem>();
			particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			ParticleSystem.MainModule main = particleSystem.main;
			main.playOnAwake = false;
			main.loop = false;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.maxParticles = 3;
			ParticleSystem.EmissionModule emission = particleSystem.emission;
			emission.enabled = false;
			ParticleSystemRenderer component = obj.GetComponent<ParticleSystemRenderer>();
			component.renderMode = ParticleSystemRenderMode.Billboard;
			component.shadowCastingMode = ShadowCastingMode.Off;
			component.receiveShadows = false;
			component.sharedMaterial = GetOrCreateScoutMaterial();
			component.enabled = false;
			return new Voice
			{
				Source = audioSource,
				LowPass = audioLowPassFilter,
				Scouts = particleSystem,
				BasePitch = 0.96f
			};
		}

		private float ResolveSurroundingDensity(Vector3 position)
		{
			if (Time.unscaledTime >= nextDirectorRefreshAt)
			{
				nextDirectorRefreshAt = Time.unscaledTime + 1.5f;
				HaystackDirector.CopyActiveDirectors(cachedDirectors);
			}
			HaystackDirector haystackDirector = null;
			float num = float.PositiveInfinity;
			for (int i = 0; i < cachedDirectors.Count; i++)
			{
				HaystackDirector haystackDirector2 = cachedDirectors[i];
				if (!(haystackDirector2 == null) && haystackDirector2.IsSpawned)
				{
					float sqrMagnitude = (position - haystackDirector2.DomeCenterWorld).sqrMagnitude;
					float num2 = Mathf.Max(haystackDirector2.DomeRadius, haystackDirector2.DomeHeight) + 4f;
					if (!(sqrMagnitude > num2 * num2) && !(sqrMagnitude >= num))
					{
						num = sqrMagnitude;
						haystackDirector = haystackDirector2;
					}
				}
			}
			if (haystackDirector == null)
			{
				return 0f;
			}
			int cellIndex = haystackDirector.ResolveCellIndex(position);
			return haystackDirector.GetCellRemaining01(cellIndex);
		}

		private void ResolveMixerRouting()
		{
			GameplaySfxLibrary gameplaySfxLibrary = GameplaySfxLibrary.ResolveActiveLibrary();
			if (gameplaySfxLibrary != null)
			{
				ambienceOutput = gameplaySfxLibrary.AmbienceOutput;
			}
		}

		private static AudioClip GetOrCreateBuzzClip()
		{
			if (buzzClip != null)
			{
				return buzzClip;
			}
			AudioClip[] array = GameplaySfxLibrary.ResolveActiveLibrary()?.GetEventBank(GameplaySfxEvent.BeehiveAmbience);
			if (array != null)
			{
				for (int i = 0; i < array.Length; i++)
				{
					if (!(array[i] == null))
					{
						buzzClip = array[i];
						return buzzClip;
					}
				}
			}
			float[] array2 = new float[44100];
			uint num = 781905u;
			for (int j = 0; j < array2.Length; j++)
			{
				float num2 = (float)j / 22050f;
				num = num * 1664525 + 1013904223;
				float num3 = ((float)((num >> 16) & 0xFFFF) / 32767.5f - 1f) * 0.08f;
				float num4 = 0.68f + Mathf.Sin(num2 * MathF.PI * 2f * 7.3f) * 0.18f;
				array2[j] = (Mathf.Sin(num2 * MathF.PI * 2f * 143f) * 0.24f + Mathf.Sin(num2 * MathF.PI * 2f * 197f) * 0.16f + num3) * num4;
			}
			buzzClip = AudioClip.Create("Procedural Bee Buzz", 44100, 1, 22050, stream: false);
			buzzClip.SetData(array2, 0);
			return buzzClip;
		}

		private static Material GetOrCreateScoutMaterial()
		{
			if (scoutMaterial != null)
			{
				return scoutMaterial;
			}
			Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
			if (shader == null)
			{
				shader = Shader.Find("Particles/Standard Unlit");
			}
			if (shader == null)
			{
				shader = Shader.Find("Sprites/Default");
			}
			scoutMaterial = new Material(shader)
			{
				name = "Pooled Scout Bee Material",
				hideFlags = HideFlags.HideAndDontSave
			};
			Texture2D texture2D = new Texture2D(16, 16, TextureFormat.RGBA32, mipChain: false)
			{
				name = "Pooled Scout Bee Stripe",
				filterMode = FilterMode.Point,
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.HideAndDontSave
			};
			Vector2 vector = Vector2.one * 7.5f;
			for (int i = 0; i < 16; i++)
			{
				for (int j = 0; j < 16; j++)
				{
					bool flag = (new Vector2((float)j - vector.x, ((float)i - vector.y) * 1.65f) / 8f).sqrMagnitude <= 0.82f;
					Color color = ((j / 3 % 2 == 0) ? new Color(1f, 0.68f, 0.04f, flag ? 1f : 0f) : new Color(0.04f, 0.035f, 0.02f, flag ? 1f : 0f));
					texture2D.SetPixel(j, i, color);
				}
			}
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			scoutMaterial.mainTexture = texture2D;
			return scoutMaterial;
		}
	}
}
