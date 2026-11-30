using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class CampfireEffects : MonoBehaviour
	{
		[SerializeField]
		private Light fireLight;

		[SerializeField]
		private GameObject vefectsFirePrefab;

		private float baseIntensity;

		private Vector3 baseLightPosition;

		private bool built;

		private bool extinguished;

		private bool extinguishedStateApplied;

		private bool authoredLightEnabled;

		private ParticleSystem[] runtimeFireSystems = Array.Empty<ParticleSystem>();

		private ParticleSystem hayConsumedSparks;

		private ParticleSystem hayConsumedSmoke;

		private CampfireHayBurnPresentation hayBurnPresentation;

		private float nextAmbientPopAt;

		private uint ambientPopSequence = 1u;

		public bool IsExtinguished => extinguished;

		public void Configure(Light light)
		{
			fireLight = light;
		}

		public void Configure(Light light, GameObject firePrefab)
		{
			fireLight = light;
			vefectsFirePrefab = firePrefab;
		}

		private void Start()
		{
			if (!Application.isPlaying || built)
			{
				return;
			}
			built = true;
			CampfireModelReplacement.Apply(base.transform);
			if (fireLight != null)
			{
				baseIntensity = fireLight.intensity;
				baseLightPosition = fireLight.transform.localPosition;
				authoredLightEnabled = fireLight.enabled;
			}
			CampfireParticleRig campfireParticleRig = GetComponentInChildren<CampfireParticleRig>(includeInactive: true);
			if (campfireParticleRig == null)
			{
				CampfireParticleRig campfireParticleRig2 = Resources.Load<CampfireParticleRig>("VFX/Campfire/Campfire Particles");
				if (campfireParticleRig2 != null)
				{
					campfireParticleRig = UnityEngine.Object.Instantiate(campfireParticleRig2, base.transform, worldPositionStays: false);
				}
			}
			if (campfireParticleRig != null)
			{
				hayConsumedSparks = campfireParticleRig.HayContactSparks;
				hayConsumedSmoke = campfireParticleRig.HayContactSmoke;
			}
			else
			{
				BuildDefaultParticles();
			}
			hayBurnPresentation = GetComponent<CampfireHayBurnPresentation>();
			if (hayBurnPresentation == null)
			{
				hayBurnPresentation = base.gameObject.AddComponent<CampfireHayBurnPresentation>();
			}
			global::RecoverySuppliers.InstallCampfire(base.transform);
			nextAmbientPopAt = Time.unscaledTime + 3.1f;
			runtimeFireSystems = GetComponentsInChildren<ParticleSystem>(includeInactive: true);
			ApplyExtinguishedState();
			if (GetComponent<CampfireBurnZone>() == null)
			{
				base.gameObject.AddComponent<CampfireBurnZone>();
			}
		}

		private void BuildDefaultParticles()
		{
			Material material = RoughParticleShapes.Material;
			BuildFlames(material);
			BuildCore(material);
			BuildEmbers(material);
			BuildSmoke(material);
			BuildHayConsumedBurst(material);
			ApplyRoughParticleStyle();
		}

		private void ApplyRoughParticleStyle()
		{
			ParticleSystem[] componentsInChildren = GetComponentsInChildren<ParticleSystem>(includeInactive: true);
			foreach (ParticleSystem particleSystem in componentsInChildren)
			{
				bool flag = particleSystem.name.Contains("Smoke");
				bool flag2 = particleSystem.name == "Campfire Flames" || particleSystem.name == "Campfire Core";
				ParticleSystemRenderer component = particleSystem.GetComponent<ParticleSystemRenderer>();
				component.renderMode = ParticleSystemRenderMode.Mesh;
				component.mesh = (flag2 ? RoughParticleShapes.Circle : RoughParticleShapes.Chunk);
				component.alignment = ((!flag2) ? ParticleSystemRenderSpace.World : ParticleSystemRenderSpace.View);
				component.sharedMaterial = RoughParticleShapes.Material;
				ParticleSystem.MainModule main = particleSystem.main;
				main.startRotation3D = !flag2;
				main.startRotationY = new ParticleSystem.MinMaxCurve(0f, MathF.PI * 2f);
				main.startRotationX = new ParticleSystem.MinMaxCurve(0f, MathF.PI * 2f);
				main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, MathF.PI * 2f);
				ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particleSystem.colorOverLifetime;
				colorOverLifetime.enabled = false;
				main.startColor = (flag ? new ParticleSystem.MinMaxGradient(new Color(0.11f, 0.095f, 0.14f), new Color(0.18f, 0.14f, 0.18f)) : ((particleSystem.name == "Campfire Core") ? new ParticleSystem.MinMaxGradient(new Color(1.5f, 1f, 0.5f)) : new ParticleSystem.MinMaxGradient(new Color(1.25f, 0.56f, 0.25f), new Color(1.45f, 0.84f, 0.42f))));
				ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particleSystem.sizeOverLifetime;
				sizeOverLifetime.enabled = true;
				sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.12f, 1f), new Keyframe(0.55f, 0.85f), new Keyframe(1f, 0f)));
				ParticleSystem.ShapeModule shape = particleSystem.shape;
				shape.rotation = new Vector3(-90f, 0f, 0f);
				if (flag2)
				{
					shape.shapeType = ParticleSystemShapeType.Cone;
					shape.angle = 12f;
					ParticleSystem.EmissionModule emission = particleSystem.emission;
					emission.rateOverTime = ((particleSystem.name == "Campfire Core") ? 7f : 9f);
					main.maxParticles = 32;
				}
			}
		}

		private void Update()
		{
			if (Application.isPlaying)
			{
				GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.CampfireAmbience, base.transform, !extinguished, 0.54f);
				if (!extinguished && Time.unscaledTime >= nextAmbientPopAt)
				{
					GameplayEventSfx.PlayWorld(GameplaySfxEvent.CampfirePop, base.transform.position + Vector3.up * 0.25f, Mathf.Lerp(0.93f, 1.07f, Hash01(ambientPopSequence * 2654435769u)), 0.3f);
					ambientPopSequence++;
					nextAmbientPopAt = Time.unscaledTime + Mathf.Lerp(3.4f, 7.6f, Hash01(ambientPopSequence * 2246822507u));
				}
				if (!(fireLight == null) && !extinguished)
				{
					float time = Time.time;
					fireLight.intensity = baseIntensity * (0.93f + 0.12f * Mathf.PerlinNoise(37.2f, time * 3.8f));
					fireLight.transform.localPosition = baseLightPosition + new Vector3((Mathf.PerlinNoise(11.7f, time * 2.1f) - 0.5f) * 0.035f, (Mathf.PerlinNoise(23.1f, time * 2.5f) - 0.5f) * 0.025f, (Mathf.PerlinNoise(31.9f, time * 1.9f) - 0.5f) * 0.035f);
				}
			}
		}

		private void OnDisable()
		{
			if (Application.isPlaying)
			{
				GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.CampfireAmbience, base.transform, playing: false, 0f);
			}
		}

		public void SetExtinguished(bool value)
		{
			if (extinguished != value || !extinguishedStateApplied)
			{
				extinguished = value;
				ApplyExtinguishedState();
			}
		}

		public void PlayHayConsumedBurst(Vector3 worldPosition)
		{
			if (built && !extinguished && !(hayConsumedSparks == null) && !(hayConsumedSmoke == null))
			{
				hayConsumedSparks.transform.position = worldPosition + Vector3.up * 0.06f;
				hayConsumedSmoke.transform.position = worldPosition + Vector3.up * 0.12f;
				CampfireParticleRig.PlayContact(hayConsumedSparks);
				CampfireParticleRig.PlayContact(hayConsumedSmoke);
			}
		}

		public void PlayHayConsumedTransition(GameObject source, Vector3 worldPosition)
		{
			if (built && !extinguished && !(source == null))
			{
				if (hayBurnPresentation == null)
				{
					hayBurnPresentation = GetComponent<CampfireHayBurnPresentation>();
				}
				hayBurnPresentation?.Play(source, worldPosition);
				PlayHayConsumedBurst(worldPosition);
			}
		}

		private static float Hash01(uint value)
		{
			value ^= value >> 16;
			value *= 2146121005;
			value ^= value >> 15;
			value *= 2221713035u;
			value ^= value >> 16;
			return (float)(value & 0xFFFFFF) / 16777215f;
		}

		private void ApplyExtinguishedState()
		{
			if (!built)
			{
				return;
			}
			extinguishedStateApplied = true;
			if (fireLight != null)
			{
				fireLight.enabled = !extinguished && authoredLightEnabled;
				if (!extinguished)
				{
					fireLight.intensity = baseIntensity;
				}
			}
			if (runtimeFireSystems == null || runtimeFireSystems.Length == 0)
			{
				runtimeFireSystems = GetComponentsInChildren<ParticleSystem>(includeInactive: true);
			}
			for (int i = 0; i < runtimeFireSystems.Length; i++)
			{
				ParticleSystem particleSystem = runtimeFireSystems[i];
				if (!(particleSystem == null))
				{
					if (extinguished)
					{
						particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
					}
					else if (particleSystem != hayConsumedSparks && particleSystem != hayConsumedSmoke && !particleSystem.isPlaying)
					{
						particleSystem.Play(withChildren: true);
					}
				}
			}
		}

		private void BuildFlames(Material material)
		{
			ParticleSystem particleSystem = CreateSystem("Campfire Flames", new Vector3(0f, 0.22f, 0f), material);
			ConfigurePuffs(particleSystem, 0.65f, 0.95f, 0.38f, 0.58f, 1.25f, 1.7f, 0.26f, 9f, 24);
			ParticleSystem.NoiseModule noise = particleSystem.noise;
			noise.enabled = true;
			noise.strength = 0.16f;
			noise.frequency = 0.7f;
			noise.scrollSpeed = 0.45f;
			particleSystem.Play();
		}

		private void BuildCore(Material material)
		{
			ParticleSystem particleSystem = CreateSystem("Campfire Core", new Vector3(0f, 0.16f, 0f), material);
			ConfigurePuffs(particleSystem, 0.3f, 0.55f, 0.26f, 0.42f, 0.6f, 1f, 0.12f, 7f, 16);
			particleSystem.Play();
		}

		private void BuildEmbers(Material material)
		{
			ParticleSystem particleSystem = CreateSystem("Campfire Embers", new Vector3(0f, 0.3f, 0f), material);
			ConfigurePuffs(particleSystem, 1.1f, 2.2f, 0.035f, 0.075f, 1f, 2.2f, 0.16f, 4f, 16);
			particleSystem.Play();
		}

		private void BuildSmoke(Material material)
		{
			ParticleSystem particleSystem = CreateSystem("Campfire Smoke", new Vector3(0f, 0.8f, 0f), material);
			ConfigurePuffs(particleSystem, 2.6f, 3.6f, 0.34f, 0.5f, 0.7f, 1.05f, 0.14f, 2.2f, 12);
			ParticleSystem.RotationOverLifetimeModule rotationOverLifetime = particleSystem.rotationOverLifetime;
			rotationOverLifetime.enabled = true;
			rotationOverLifetime.separateAxes = true;
			rotationOverLifetime.x = new ParticleSystem.MinMaxCurve(-0.14f, 0.14f);
			rotationOverLifetime.y = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);
			rotationOverLifetime.z = new ParticleSystem.MinMaxCurve(-0.14f, 0.14f);
			particleSystem.Play();
		}

		private static void ConfigurePuffs(ParticleSystem system, float lifeMin, float lifeMax, float sizeMin, float sizeMax, float speedMin, float speedMax, float radius, float rate, int cap)
		{
			ParticleSystem.MainModule main = system.main;
			main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
			main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
			main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
			main.maxParticles = cap;
			ParticleSystem.ShapeModule shape = system.shape;
			shape.enabled = true;
			shape.shapeType = ParticleSystemShapeType.Cone;
			shape.radius = radius;
			shape.angle = 10f;
			shape.rotation = new Vector3(-90f, 0f, 0f);
			ParticleSystem.EmissionModule emission = system.emission;
			emission.rateOverTime = rate;
		}

		private void BuildHayConsumedBurst(Material sprite)
		{
			hayConsumedSparks = CreateSystem("Hay Contact Sparks", new Vector3(0f, 0.3f, 0f), sprite);
			ParticleSystem.MainModule main = hayConsumedSparks.main;
			main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.52f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 1.45f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f);
			main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.82f, 0.28f, 1f), new Color(1f, 0.34f, 0.06f, 1f));
			main.gravityModifier = 0.32f;
			main.maxParticles = 48;
			ParticleSystem.ShapeModule shape = hayConsumedSparks.shape;
			shape.enabled = true;
			shape.shapeType = ParticleSystemShapeType.Hemisphere;
			shape.radius = 0.12f;
			ParticleSystem.EmissionModule emission = hayConsumedSparks.emission;
			emission.rateOverTime = 0f;
			emission.SetBursts(new ParticleSystem.Burst[1]
			{
				new ParticleSystem.Burst(0f, 10)
			});
			main.loop = false;
			hayConsumedSmoke = CreateSystem("Hay Contact Smoke", new Vector3(0f, 0.38f, 0f), sprite);
			ParticleSystem.MainModule main2 = hayConsumedSmoke.main;
			main2.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.05f);
			main2.startSpeed = new ParticleSystem.MinMaxCurve(0.22f, 0.48f);
			main2.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.28f);
			main2.startColor = new ParticleSystem.MinMaxGradient(new Color(0.72f, 0.66f, 0.58f, 0.36f), new Color(0.88f, 0.83f, 0.75f, 0.24f));
			main2.maxParticles = 18;
			ParticleSystem.ShapeModule shape2 = hayConsumedSmoke.shape;
			shape2.enabled = true;
			shape2.shapeType = ParticleSystemShapeType.Cone;
			shape2.angle = 9f;
			shape2.radius = 0.1f;
			shape2.rotation = new Vector3(-90f, 0f, 0f);
			ParticleSystem.EmissionModule emission2 = hayConsumedSmoke.emission;
			emission2.rateOverTime = 0f;
			emission2.SetBursts(new ParticleSystem.Burst[1]
			{
				new ParticleSystem.Burst(0f, 3)
			});
			main2.loop = false;
		}

		private ParticleSystem CreateSystem(string childName, Vector3 localPosition, Material material)
		{
			GameObject obj = new GameObject(childName);
			obj.transform.SetParent(base.transform, worldPositionStays: false);
			obj.transform.localPosition = localPosition;
			ParticleSystem particleSystem = obj.AddComponent<ParticleSystem>();
			particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			ParticleSystem.MainModule main = particleSystem.main;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.playOnAwake = false;
			ParticleSystemRenderer component = obj.GetComponent<ParticleSystemRenderer>();
			component.renderMode = ParticleSystemRenderMode.Billboard;
			component.shadowCastingMode = ShadowCastingMode.Off;
			component.receiveShadows = false;
			component.sharedMaterial = material;
			component.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
			{
				ParticleSystemVertexStream.Position,
				ParticleSystemVertexStream.Normal,
				ParticleSystemVertexStream.Color
			});
			return particleSystem;
		}
	}
}
