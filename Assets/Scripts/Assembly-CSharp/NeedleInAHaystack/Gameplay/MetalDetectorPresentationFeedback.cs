using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class MetalDetectorPresentationFeedback : MonoBehaviour
	{
		private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

		private static readonly int ColorId = Shader.PropertyToID("_Color");

		private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

		private const int PulseSampleRate = 24000;

		private const float PulseDurationSeconds = 0.055f;

		private static AudioClip sharedPulseClip;

		private MaterialPropertyBlock properties;

		private Renderer indicator;

		private AudioSource pulseSource;

		private Color indicatorBaseColor = Color.black;

		private MetalDetectorSignalKind kind;

		private float distance01 = 1f;

		private float signalUpdatedAt = float.NegativeInfinity;

		private float appliedSignalUpdatedAt = float.NegativeInfinity;

		private float nextPingAt;

		private float needleEchoAt = float.PositiveInfinity;

		private float pulse01;

		private int appliedEmptySequence = -1;

		private int emptyBeepsRemaining;

		private float nextEmptyBeepAt;

		private void Awake()
		{
			EnsureProperties();
		}

		private void OnDisable()
		{
			if (pulseSource != null)
			{
				pulseSource.Stop();
			}
		}

		public void ApplySignal(MetalDetectorSignalKind signalKind, float normalizedDistance, float updatedAt, int emptySequence)
		{
			if (!Mathf.Approximately(updatedAt, appliedSignalUpdatedAt))
			{
				bool num = kind != signalKind;
				kind = signalKind;
				distance01 = Mathf.Clamp01(normalizedDistance);
				signalUpdatedAt = updatedAt;
				appliedSignalUpdatedAt = updatedAt;
				if (num && kind != MetalDetectorSignalKind.None)
				{
					nextPingAt = Mathf.Min(nextPingAt, Time.unscaledTime);
				}
			}
			if (emptySequence != appliedEmptySequence)
			{
				appliedEmptySequence = emptySequence;
				if (emptySequence > 0)
				{
					kind = MetalDetectorSignalKind.None;
					emptyBeepsRemaining = 3;
					nextEmptyBeepAt = Time.unscaledTime;
					needleEchoAt = float.PositiveInfinity;
				}
			}
		}

		public void Tick()
		{
			ResolveIndicatorOnce();
			float unscaledTime = Time.unscaledTime;
			bool flag = emptyBeepsRemaining > 0;
			if (emptyBeepsRemaining > 0 && unscaledTime >= nextEmptyBeepAt)
			{
				int num = 3 - emptyBeepsRemaining;
				PlayPulse(num switch
				{
					0 => 0.92f, 
					1 => 0.72f, 
					_ => 0.54f, 
				}, 0.72f);
				pulse01 = 1f;
				emptyBeepsRemaining--;
				nextEmptyBeepAt = unscaledTime + ((num == 0) ? 0.13f : 0.17f);
			}
			bool flag2 = unscaledTime - signalUpdatedAt <= 0.3f;
			bool flag3 = flag2 && kind != MetalDetectorSignalKind.None;
			if ((!flag & flag2) && unscaledTime >= nextPingAt)
			{
				float pitch = (flag3 ? MetalDetectorFeedbackPolicy.ResolvePitch(distance01, kind) : 0.72f);
				float volume = (flag3 ? MetalDetectorFeedbackPolicy.ResolveVolume(distance01, kind) : 0.18f);
				PlayPulse(pitch, volume);
				pulse01 = 1f;
				nextPingAt = unscaledTime + (flag3 ? MetalDetectorFeedbackPolicy.ResolveInterval(distance01, kind) : 1.35f);
				if (flag3 && kind == MetalDetectorSignalKind.Needle)
				{
					needleEchoAt = unscaledTime + Mathf.Lerp(0.075f, 0.12f, distance01);
				}
			}
			if ((!flag & flag3) && kind == MetalDetectorSignalKind.Needle && unscaledTime >= needleEchoAt)
			{
				PlayPulse(MetalDetectorFeedbackPolicy.ResolvePitch(distance01, kind) - 0.16f, 0.55f);
				pulse01 = Mathf.Max(pulse01, 0.72f);
				needleEchoAt = float.PositiveInfinity;
			}
			pulse01 = Mathf.MoveTowards(pulse01, 0f, Time.unscaledDeltaTime * 4.8f);
			ApplyIndicator((flag2 || emptyBeepsRemaining > 0) ? pulse01 : 0f);
		}

		private void PlayPulse(float pitch, float volume)
		{
			EnsurePulseAudio();
			if (!(pulseSource == null) && !(sharedPulseClip == null))
			{
				pulseSource.pitch = Mathf.Clamp(pitch, 0.5f, 1.8f);
				GameplaySfxPlayback.PlayOneShot(pulseSource, sharedPulseClip, volume);
			}
		}

		private void EnsurePulseAudio()
		{
			if (pulseSource == null)
			{
				pulseSource = base.gameObject.AddComponent<AudioSource>();
				GameplaySfxPlayback.ConfigureSpatialSource(pulseSource, 0.7f, 10f);
				GameplaySfxLibrary gameplaySfxLibrary = GameplaySfxLibrary.ResolveActiveLibrary();
				if (gameplaySfxLibrary != null)
				{
					pulseSource.outputAudioMixerGroup = gameplaySfxLibrary.WorldOutput;
				}
			}
			if (sharedPulseClip == null)
			{
				sharedPulseClip = CreatePulseClip();
			}
		}

		private static AudioClip CreatePulseClip()
		{
			int num = Mathf.CeilToInt(1320f);
			float[] array = new float[num];
			for (int i = 0; i < num; i++)
			{
				float num2 = (float)i / 24000f;
				float num3 = Mathf.Clamp01(num2 / 0.0035f);
				float num4 = Mathf.Clamp01((0.055f - num2) / 0.028f);
				float num5 = num3 * num4 * num4;
				float num6 = Mathf.Sin(MathF.PI * 1760f * num2);
				float num7 = Mathf.Sin(MathF.PI * 3520f * num2);
				array[i] = (num6 * 0.82f + num7 * 0.18f) * num5 * 0.72f;
			}
			AudioClip audioClip = AudioClip.Create("Metal Detector Pulse", num, 1, 24000, stream: false);
			audioClip.SetData(array, 0);
			return audioClip;
		}

		private void ResolveIndicatorOnce()
		{
			if (indicator != null)
			{
				return;
			}
			Renderer renderer = null;
			Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer2 in componentsInChildren)
			{
				if (!(renderer2 == null))
				{
					if ((object)renderer == null)
					{
						renderer = renderer2;
					}
					if (ContainsIndicatorToken(renderer2.name) || ContainsIndicatorMaterial(renderer2))
					{
						indicator = renderer2;
						break;
					}
				}
			}
			if ((object)indicator == null)
			{
				indicator = renderer;
			}
			Material material = ((indicator != null) ? indicator.sharedMaterial : null);
			if (material != null)
			{
				indicatorBaseColor = (material.HasProperty(BaseColorId) ? material.GetColor(BaseColorId) : material.color);
			}
		}

		private static bool ContainsIndicatorMaterial(Renderer candidate)
		{
			Material[] sharedMaterials = candidate.sharedMaterials;
			for (int i = 0; i < sharedMaterials.Length; i++)
			{
				if (sharedMaterials[i] != null && ContainsIndicatorToken(sharedMaterials[i].name))
				{
					return true;
				}
			}
			return false;
		}

		private static bool ContainsIndicatorToken(string value)
		{
			if (string.IsNullOrEmpty(value))
			{
				return false;
			}
			if (value.IndexOf("screen", StringComparison.OrdinalIgnoreCase) < 0 && value.IndexOf("display", StringComparison.OrdinalIgnoreCase) < 0 && value.IndexOf("indicator", StringComparison.OrdinalIgnoreCase) < 0 && value.IndexOf("led", StringComparison.OrdinalIgnoreCase) < 0)
			{
				return value.IndexOf("control box", StringComparison.OrdinalIgnoreCase) >= 0;
			}
			return true;
		}

		private void ApplyIndicator(float strength)
		{
			if (!(indicator == null))
			{
				EnsureProperties();
				strength = Mathf.Clamp01(strength);
				Color color = ((kind == MetalDetectorSignalKind.Needle) ? new Color(1f, 0.3f, 0.12f, 1f) : new Color(0.2f, 1f, 0.42f, 1f));
				Color value = Color.Lerp(indicatorBaseColor, color, strength * 0.82f);
				indicator.GetPropertyBlock(properties);
				properties.SetColor(BaseColorId, value);
				properties.SetColor(ColorId, value);
				properties.SetColor(EmissionColorId, color * (strength * 0.65f));
				indicator.SetPropertyBlock(properties);
			}
		}

		private void EnsureProperties()
		{
			if (properties == null)
			{
				properties = new MaterialPropertyBlock();
			}
		}
	}
}
