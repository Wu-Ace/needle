using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	internal sealed class TorchFlame : MonoBehaviour
	{
		private readonly List<ParticleSystem> flames = new List<ParticleSystem>();

		private Light fireLight;

		private Transform anchor;

		private Vector3 lightHome;

		private float noiseSeed;

		private bool built;

		private bool registered;

		private bool flamesOn;

		internal float LightLevel;

		internal bool WantsLight;

		internal Light FireLight => fireLight;

		internal IReadOnlyList<ParticleSystem> Flames => flames;

		internal bool FlamesOn => flamesOn;

		internal Vector3 FlamePosition
		{
			get
			{
				if (!(anchor != null))
				{
					return base.transform.position + Vector3.up * 1.58f;
				}
				return anchor.position;
			}
		}

		internal Transform SoundAnchor
		{
			get
			{
				if (!(anchor != null))
				{
					return base.transform;
				}
				return anchor;
			}
		}

		private void Start()
		{
			if (Application.isPlaying)
			{
				Build();
				SetFlames(on: true);
				Register();
			}
		}

		private void OnEnable()
		{
			if (built && Application.isPlaying)
			{
				Register();
			}
		}

		private void Register()
		{
			TorchLightBudget.Register(this);
			registered = true;
		}

		private void OnDisable()
		{
			if (registered)
			{
				registered = false;
				TorchLightBudget.Unregister(this);
				LightLevel = 0f;
				WantsLight = false;
				if (fireLight != null)
				{
					fireLight.enabled = false;
				}
			}
		}

		private void LateUpdate()
		{
			TorchLightBudget.Tick();
		}

		internal void Build()
		{
			if (built)
			{
				return;
			}
			built = true;
			anchor = base.transform.Find("Torch flame");
			if (anchor == null)
			{
				anchor = base.transform;
			}
			noiseSeed = (float)(GetInstanceID() & 0x3FF) * 0.173f;
			GameObject gameObject = global::RecoveryArt.LoadModel("VFX/Campfire/Campfire Particles");
			if (gameObject != null)
			{
				GameObject gameObject2 = Object.Instantiate(gameObject, anchor, worldPositionStays: false);
				gameObject2.name = "Torch flame particles";
				ParticleSystem[] componentsInChildren = gameObject2.GetComponentsInChildren<ParticleSystem>(includeInactive: true);
				foreach (ParticleSystem particleSystem in componentsInChildren)
				{
					if (!particleSystem.main.loop)
					{
						Retire(particleSystem.gameObject);
						continue;
					}
					Fit(particleSystem);
					flames.Add(particleSystem);
				}
				CampfireParticleRig component = gameObject2.GetComponent<CampfireParticleRig>();
				if (component != null)
				{
					Retire(component);
				}
			}
			GameObject gameObject3 = new GameObject("Torch light");
			gameObject3.transform.SetParent(anchor, worldPositionStays: false);
			gameObject3.transform.localPosition = (lightHome = Vector3.up * 0.3399999f);
			fireLight = gameObject3.AddComponent<Light>();
			fireLight.type = LightType.Point;
			fireLight.color = TorchPolicy.LightColor;
			fireLight.range = 9f;
			fireLight.intensity = 0f;
			fireLight.shadows = LightShadows.None;
			fireLight.enabled = false;
		}

		private static void Fit(ParticleSystem system)
		{
			float num = 0.42f;
			float scale = (system.name.Contains("Embers") ? 0.7f : num);
			ParticleSystem.MainModule main = system.main;
			main.playOnAwake = false;
			if (main.startSize3D)
			{
				main.startSizeX = Scaled(main.startSizeX, scale);
				main.startSizeY = Scaled(main.startSizeY, scale);
				main.startSizeZ = Scaled(main.startSizeZ, scale);
			}
			else
			{
				main.startSize = Scaled(main.startSize, scale);
			}
			main.startSpeed = Scaled(main.startSpeed, num);
			ParticleSystem.ShapeModule shape = system.shape;
			shape.radius *= num;
			ParticleSystem.NoiseModule noise = system.noise;
			if (noise.enabled)
			{
				noise.strength = Scaled(noise.strength, num);
				noise.frequency /= num;
			}
			system.transform.localPosition *= num;
			ParticleSystemRenderer component = system.GetComponent<ParticleSystemRenderer>();
			if (component != null)
			{
				component.shadowCastingMode = ShadowCastingMode.Off;
				component.receiveShadows = false;
			}
		}

		private static ParticleSystem.MinMaxCurve Scaled(ParticleSystem.MinMaxCurve curve, float scale)
		{
			switch (curve.mode)
			{
			case ParticleSystemCurveMode.Constant:
				curve.constant *= scale;
				break;
			case ParticleSystemCurveMode.TwoConstants:
				curve.constantMin *= scale;
				curve.constantMax *= scale;
				break;
			default:
				curve.curveMultiplier *= scale;
				break;
			}
			return curve;
		}

		internal void SetFlames(bool on)
		{
			if (flamesOn == on)
			{
				return;
			}
			flamesOn = on;
			foreach (ParticleSystem flame in flames)
			{
				if (flame == null)
				{
					continue;
				}
				if (on)
				{
					if (!flame.isEmitting)
					{
						flame.Play(withChildren: true);
					}
				}
				else
				{
					flame.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmitting);
				}
			}
		}

		internal void ApplyLight(float strength, float time)
		{
			if (!(fireLight == null))
			{
				fireLight.intensity = 3.08f * strength * (0.93f + 0.12f * Mathf.PerlinNoise(noiseSeed, time * 3.8f));
				fireLight.transform.localPosition = lightHome + new Vector3((Mathf.PerlinNoise(noiseSeed + 11.7f, time * 2.1f) - 0.5f) * 0.035f, (Mathf.PerlinNoise(noiseSeed + 23.1f, time * 2.5f) - 0.5f) * 0.025f, (Mathf.PerlinNoise(noiseSeed + 31.9f, time * 1.9f) - 0.5f) * 0.035f);
			}
		}

		internal void ShowForIcon(float seconds)
		{
			Build();
			for (int i = 0; i < flames.Count; i++)
			{
				ParticleSystem particleSystem = flames[i];
				if (!(particleSystem == null))
				{
					particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
					particleSystem.useAutoRandomSeed = false;
					particleSystem.randomSeed = (uint)(7919 + i * 104729);
					particleSystem.Simulate(seconds, withChildren: true, restart: true, fixedTimeStep: true);
				}
			}
			flamesOn = true;
			if (fireLight != null)
			{
				fireLight.enabled = true;
				fireLight.intensity = 3.08f;
			}
		}

		private static void Retire(Object value)
		{
			if (!(value == null))
			{
				if (Application.isPlaying)
				{
					Object.Destroy(value);
				}
				else
				{
					Object.DestroyImmediate(value);
				}
			}
		}
	}
}
