using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	internal sealed class VefectsWindPresentation : MonoBehaviour
	{
		private sealed class Channel
		{
			private readonly ParticleSystem[] systems;

			private readonly float[] baseEmission;

			private readonly float[] baseSimulationSpeed;

			private float weight = -1f;

			public Channel(Transform root)
			{
				systems = ((root != null) ? root.GetComponentsInChildren<ParticleSystem>(includeInactive: true) : Array.Empty<ParticleSystem>());
				baseEmission = new float[systems.Length];
				baseSimulationSpeed = new float[systems.Length];
				for (int i = 0; i < systems.Length; i++)
				{
					ParticleSystem particleSystem = systems[i];
					baseEmission[i] = particleSystem.emission.rateOverTimeMultiplier;
					baseSimulationSpeed[i] = particleSystem.main.simulationSpeed;
					particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
				}
			}

			public void SetWeight(float value)
			{
				value = Mathf.Clamp01(value);
				if (Mathf.Abs(weight - value) <= 0.01f)
				{
					return;
				}
				weight = value;
				for (int i = 0; i < systems.Length; i++)
				{
					ParticleSystem particleSystem = systems[i];
					if (particleSystem == null)
					{
						continue;
					}
					ParticleSystem.EmissionModule emission = particleSystem.emission;
					emission.rateOverTimeMultiplier = baseEmission[i] * Mathf.Lerp(0.06f, 1f, value);
					ParticleSystem.MainModule main = particleSystem.main;
					main.simulationSpeed = baseSimulationSpeed[i] * Mathf.Lerp(0.72f, 1.28f, value);
					if (value > 0.01f)
					{
						if (!particleSystem.isPlaying)
						{
							particleSystem.Play(withChildren: true);
						}
					}
					else
					{
						particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
					}
				}
			}
		}

		private const string ResourceBundlePath = "Prefabs/_ VFX";

		private const string UrpShaderResourcePath = "Weather/VefectsWindURP";

		private const string LightFlowName = "VFX_Wind_Flows_01";

		private const string HeavyFlowName = "VFX_Wind_Flows_02_Fast";

		private const string HeavyTrailName = "VFX_Wind_Flows_Trails_02_Fast";

		private const string LeafDebrisName = "VFX_Wind_Debris_Tree_Leaves_01_Colored_Extreme";

		private const string DustName = "VFX_Wind_Dust_Specs_01";

		private readonly List<Material> runtimeMaterials = new List<Material>();

		private Transform effectAnchor;

		private Channel lightFlow;

		private Channel heavyFlow;

		private Channel heavyTrail;

		private Channel leafDebris;

		private Channel dust;

		private AudioClip environmentLoop;

		private AudioSource loopAudio;

		private bool windAudible;

		private bool attemptedBuild;

		public void Apply(WeatherHazardDirector source, float directAudioMix = 1f)
		{
			if (source == null)
			{
				return;
			}
			EnsureBuilt();
			if (!(effectAnchor == null))
			{
				Camera main = Camera.main;
				if (main != null)
				{
					effectAnchor.position = main.transform.position;
				}
				Vector3 windDirection = source.WindDirection;
				windDirection.y = 0f;
				if (windDirection.sqrMagnitude > 0.001f)
				{
					effectAnchor.rotation = Quaternion.LookRotation(windDirection.normalized, Vector3.up);
				}
				float num = WeatherHazardDirector.NormalizeWindForPresentation(source.CurrentWindStrength);
				lightFlow?.SetWeight(Mathf.InverseLerp(0.02f, 0.75f, num));
				heavyFlow?.SetWeight(Mathf.InverseLerp(0.38f, 0.86f, num));
				heavyTrail?.SetWeight(Mathf.InverseLerp(0.62f, 1f, num));
				leafDebris?.SetWeight(source.IsGreenBiome ? Mathf.InverseLerp(0.58f, 0.96f, num) : 0f);
				dust?.SetWeight(Mathf.InverseLerp(0.42f, 0.92f, num));
				float num2 = (source.CombinedStormActive ? 1f : (source.CombinedStormWarningActive ? Mathf.Max(num, source.CombinedStormWarningProgress01 * 0.62f) : num));
				UpdateAudio(num2 * Mathf.Clamp01(directAudioMix));
			}
		}

		private void OnDisable()
		{
			ResetImmediately();
		}

		public void ResetImmediately()
		{
			lightFlow?.SetWeight(0f);
			heavyFlow?.SetWeight(0f);
			heavyTrail?.SetWeight(0f);
			leafDebris?.SetWeight(0f);
			dust?.SetWeight(0f);
			windAudible = false;
			if (loopAudio != null)
			{
				loopAudio.Stop();
			}
		}

		private void OnDestroy()
		{
			for (int i = 0; i < runtimeMaterials.Count; i++)
			{
				if (runtimeMaterials[i] != null)
				{
					UnityEngine.Object.Destroy(runtimeMaterials[i]);
				}
			}
		}

		private void EnsureBuilt()
		{
			if (!attemptedBuild)
			{
				attemptedBuild = true;
				GameObject gameObject = global::RecoveryArt.LoadModel("Prefabs/_ VFX");
				Shader shader = Resources.Load<Shader>("Weather/VefectsWindURP");
				if (gameObject == null || shader == null)
				{
					Debug.LogWarning("[Weather] Vefects Wind VFX Resources bundle or URP adapter is missing.", this);
					return;
				}
				effectAnchor = new GameObject("Vefects Wind VFX Runtime").transform;
				effectAnchor.SetParent(base.transform, worldPositionStays: true);
				ConfigureAudio();
				GameObject gameObject2 = UnityEngine.Object.Instantiate(gameObject, effectAnchor);
				gameObject2.name = "Vefects Source Staging";
				gameObject2.SetActive(value: false);
				Transform transform = Extract(gameObject2.transform, "VFX_Wind_Flows_01");
				Transform transform2 = Extract(gameObject2.transform, "VFX_Wind_Flows_02_Fast");
				Transform transform3 = Extract(gameObject2.transform, "VFX_Wind_Flows_Trails_02_Fast");
				Transform transform4 = Extract(gameObject2.transform, "VFX_Wind_Debris_Tree_Leaves_01_Colored_Extreme");
				Transform transform5 = Extract(gameObject2.transform, "VFX_Wind_Dust_Specs_01");
				UnityEngine.Object.Destroy(gameObject2);
				PrepareEffect(transform, shader);
				PrepareEffect(transform2, shader);
				PrepareEffect(transform3, shader);
				PrepareEffect(transform4, shader);
				PrepareEffect(transform5, shader);
				lightFlow = new Channel(transform);
				heavyFlow = new Channel(transform2);
				heavyTrail = new Channel(transform3);
				leafDebris = new Channel(transform4);
				dust = new Channel(transform5);
			}
		}

		private void ConfigureAudio()
		{
			GameObject gameObject = global::RecoveryArt.LoadModel("Weather/VefectsWindAudio");
			AudioSource[] array = ((gameObject != null) ? gameObject.GetComponents<AudioSource>() : Array.Empty<AudioSource>());
			if (array.Length < 1)
			{
				Debug.LogWarning("[Weather] Vefects wind audio Resources reference is missing.", this);
				return;
			}
			environmentLoop = array[0].clip;
			loopAudio = effectAnchor.gameObject.AddComponent<AudioSource>();
			loopAudio.playOnAwake = false;
			loopAudio.loop = true;
			loopAudio.spatialBlend = 0f;
			loopAudio.volume = 0f;
			loopAudio.clip = global::RecoveryAudio.Resolve(environmentLoop);
			GameplaySfxLibrary gameplaySfxLibrary = GameplaySfxLibrary.ResolveActiveLibrary();
			if (gameplaySfxLibrary != null)
			{
				loopAudio.outputAudioMixerGroup = gameplaySfxLibrary.AmbienceOutput;
			}
		}

		private void UpdateAudio(float weight)
		{
			if (loopAudio == null)
			{
				return;
			}
			weight = Mathf.Clamp01(weight);
			bool flag = weight > 0.015f;
			if (flag != windAudible)
			{
				windAudible = flag;
				if (windAudible && loopAudio.clip != null && !loopAudio.isPlaying)
				{
					loopAudio.Play();
				}
			}
			float num = GameplaySfxPlayback.ResolveSfxVolume(flag ? Mathf.Lerp(0.03f, 0.18f, weight) : 0f);
			loopAudio.volume = Mathf.MoveTowards(loopAudio.volume, num, Time.unscaledDeltaTime * ((num > loopAudio.volume) ? 0.9f : 0.55f));
			loopAudio.pitch = 1f;
			if (!flag && loopAudio.volume <= 0.001f && loopAudio.isPlaying)
			{
				loopAudio.Stop();
			}
		}

		private Transform Extract(Transform staging, string targetName)
		{
			Transform transform = FindDescendant(staging, targetName);
			if (transform == null)
			{
				Debug.LogWarning("[Weather] Vefects effect '" + targetName + "' was not found in Resources bundle.", this);
				return null;
			}
			transform.SetParent(effectAnchor, worldPositionStays: false);
			transform.localPosition = Vector3.zero;
			transform.localRotation = Quaternion.identity;
			transform.localScale = Vector3.one;
			transform.gameObject.SetActive(value: true);
			return transform;
		}

		private static Transform FindDescendant(Transform root, string targetName)
		{
			if (root == null)
			{
				return null;
			}
			Transform[] componentsInChildren = root.GetComponentsInChildren<Transform>(includeInactive: true);
			foreach (Transform transform in componentsInChildren)
			{
				if (transform != null && string.Equals(transform.name, targetName, StringComparison.OrdinalIgnoreCase))
				{
					return transform;
				}
			}
			return null;
		}

		private void PrepareEffect(Transform effect, Shader urpShader)
		{
			if (global::RecoverySuppliers.Ready) return; // Official Unity-6 URP materials require no BIRP conversion.
			if (effect == null)
			{
				return;
			}
			ParticleSystemRenderer[] componentsInChildren = effect.GetComponentsInChildren<ParticleSystemRenderer>(includeInactive: true);
			foreach (ParticleSystemRenderer particleSystemRenderer in componentsInChildren)
			{
				Material[] sharedMaterials = particleSystemRenderer.sharedMaterials;
				Material[] array = new Material[sharedMaterials.Length];
				for (int j = 0; j < sharedMaterials.Length; j++)
				{
					array[j] = ConvertMaterial(sharedMaterials[j], urpShader);
				}
				particleSystemRenderer.sharedMaterials = array;
			}
		}

		private Material ConvertMaterial(Material source, Shader urpShader)
		{
			Material material = new Material(urpShader)
			{
				name = ((source != null) ? source.name : "Vefects Wind") + " (Runtime URP)",
				renderQueue = 3000
			};
			runtimeMaterials.Add(material);
			Texture texture = FirstTexture(source, "_MainTexture", "_BaseMap", "_MainTex");
			Texture texture2 = FirstTexture(source, "_OpacityTexture", "_CutoutTexture", "_MaskTexture");
			if (texture == null)
			{
				texture = texture2;
			}
			if (texture2 == null)
			{
				texture2 = texture;
			}
			material.SetTexture("_BaseMap", (texture != null) ? texture : Texture2D.whiteTexture);
			material.SetTexture("_MaskMap", (texture2 != null) ? texture2 : Texture2D.whiteTexture);
			material.SetFloat("_UseTextureColor", (source != null && source.HasProperty("_MainTexture")) ? 1f : 0f);
			Vector4 value = new Vector4(0f, 0f, 0f, 1f);
			if (source != null && source.HasProperty("_OpacityTextureChannel"))
			{
				value = source.GetVector("_OpacityTextureChannel");
			}
			else if (source != null && source.HasProperty("_CutoutRGBASelect"))
			{
				value = source.GetVector("_CutoutRGBASelect");
			}
			material.SetVector("_MaskChannel", value);
			material.SetColor("_Tint", Color.white);
			return material;
		}

		private static Texture FirstTexture(Material material, params string[] properties)
		{
			if (material == null)
			{
				return null;
			}
			foreach (string text in properties)
			{
				if (material.HasProperty(text))
				{
					Texture texture = material.GetTexture(text);
					if (texture != null)
					{
						return texture;
					}
				}
			}
			return null;
		}
	}
}
