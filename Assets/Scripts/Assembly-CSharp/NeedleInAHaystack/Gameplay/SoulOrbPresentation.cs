using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	public sealed class SoulOrbPresentation : MonoBehaviour
	{
		private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

		public static readonly Color GlowColor = new Color(0.42f, 0.86f, 0.92f) * 0.85f;

		internal const float PulseDepth = 0.14f;

		internal const float PulseSeconds = 3.2f;

		internal const float HumVolume = 0.16f;

		internal const float HumMinimumDistance = 1f;

		internal const float HumMaximumDistance = 10f;

		private static AudioClip humClip;

		private Renderer[] renderers;

		private Color[] glows;

		private MaterialPropertyBlock block;

		private AudioSource hum;

		private bool held;

		private float phase;

		private float nextVolumeAt;

		internal static AudioClip HumClip
		{
			get
			{
				if (humClip != null)
				{
					return humClip;
				}
				float[] array = new float[88200];
				for (int i = 0; i < array.Length; i++)
				{
					double num = (double)i / 44100.0;
					double num2 = 0.8 + 0.2 * Math.Sin(Math.PI * num);
					double num3 = Math.Sin(Math.PI * 124.0 * num) * 0.55 + Math.Sin(Math.PI * 248.0 * num + 0.7) * 0.28 + Math.Sin(Math.PI * 372.0 * num + 1.9) * 0.12 + Math.Sin(Math.PI * 622.0 * num + 0.4) * 0.05 * (0.5 + 0.5 * Math.Sin(Math.PI * 3.0 * num));
					array[i] = (float)(num3 * num2 * 0.7);
				}
				humClip = AudioClip.Create("Soul Orb hum", array.Length, 1, 44100, stream: false);
				humClip.SetData(array, 0);
				return humClip;
			}
		}

		private void OnEnable()
		{
			if (renderers == null)
			{
				renderers = GetComponentsInChildren<Renderer>(includeInactive: true);
			}
			if (glows == null)
			{
				glows = new Color[renderers.Length];
				for (int i = 0; i < renderers.Length; i++)
				{
					Material material = ((renderers[i] != null) ? renderers[i].sharedMaterial : null);
					glows[i] = ((material != null && material.HasProperty(EmissionColorId)) ? material.GetColor(EmissionColorId) : GlowColor);
				}
			}
			if (block == null)
			{
				block = new MaterialPropertyBlock();
			}
			held = GetComponentInParent<SoulOrbFindItem>() == null && Application.isPlaying;
			phase = UnityEngine.Random.value * 3.2f;
			if (held)
			{
				StartHum();
			}
		}

		private void OnDisable()
		{
			if (hum != null)
			{
				hum.Stop();
			}
		}

		private void Update()
		{
			phase += Time.deltaTime;
			float num = 0.5f + 0.5f * Mathf.Sin(phase * MathF.PI * 2f / 3.2f);
			float num2 = 0.86f + 0.28f * num;
			for (int i = 0; i < renderers.Length; i++)
			{
				Renderer renderer = renderers[i];
				if (!(renderer == null))
				{
					renderer.GetPropertyBlock(block);
					block.SetColor(EmissionColorId, glows[i] * num2);
					renderer.SetPropertyBlock(block);
				}
			}
			if (held && Time.unscaledTime >= nextVolumeAt)
			{
				nextVolumeAt = Time.unscaledTime + 0.5f;
				if (hum == null || !hum.enabled || !hum.isPlaying)
				{
					StartHum();
				}
				GameplaySfxPlayback.ApplyLoopVolume(hum, 0.16f * (0.85f + 0.15f * num));
			}
		}

		private void StartHum()
		{
			if (hum == null)
			{
				hum = base.gameObject.AddComponent<AudioSource>();
				GameplaySfxPlayback.ConfigureSpatialLoopSource(hum, 1f, 10f);
				hum.outputAudioMixerGroup = GameplaySfxLibrary.ResolveActiveLibrary()?.WorldOutput;
				hum.clip = global::RecoveryAudio.Resolve(HumClip);
				hum.priority = 160;
			}
			hum.enabled = true;
			GameplaySfxPlayback.ApplyLoopVolume(hum, 0.16f);
			if (!hum.isPlaying)
			{
				hum.Play();
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			humClip = null;
		}
	}
}
