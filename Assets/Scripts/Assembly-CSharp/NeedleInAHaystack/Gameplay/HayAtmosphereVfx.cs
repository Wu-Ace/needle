using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(HaystackDirector))]
	internal sealed class HayAtmosphereVfx : MonoBehaviour
	{
		private readonly HayVisualBudget.Flights streamBudget = new();
        private sealed class StreamMote
		{
			public Vector3 Start;

			public Vector3 Side;

			public int Id;
            public float BornAt;

			public float Duration;

			public float TargetHeight;

			public float ArcHeight;

			public Color Color;
		}

		private const int MaximumAmbientMotes = 480;

		private const int MaximumStreamMotes = 224;

		private const float TornadoSearchInterval = 0.2f;

		private const float TornadoStreamRangeBeyondDome = 62f;

		private static readonly Color[] HayPalette = new Color[4]
		{
			new Color(1f, 0.62f, 0.12f, 0.94f),
			new Color(0.94f, 0.46f, 0.055f, 0.94f),
			new Color(0.83f, 0.34f, 0.035f, 0.92f),
			new Color(1f, 0.72f, 0.22f, 0.92f)
		};

		private static Material sharedAtmosphereMaterial;

		private readonly List<StreamMote> streamMotes = new List<StreamMote>(224);

		private readonly ParticleSystem.Particle[] streamParticles = new ParticleSystem.Particle[224];

		private HaystackDirector director;

		private ParticleSystem ambientSystem;

		private ParticleSystem streamSystem;

		private TornadoAgent tornado;

		private float nextTornadoSearchAt;

		private float ambientEmissionCarry;

		private float streamEmissionCarry;

		private uint sequence = 1u;

		private bool stormPresentationActive;

		private void Awake()
		{
			director = GetComponent<HaystackDirector>();
			ambientSystem = CreateHayParticleSystem("Ambient Hay Motes", 480);
			streamSystem = CreateHayParticleSystem("Tornado Hay Streams", 224);
		}

		private void OnEnable()
		{
			SetStormPresentationActive(active: false);
		}

		private void OnDisable()
		{
			stormPresentationActive = false;
            streamBudget.Clear();
			streamMotes.Clear();
			ambientSystem?.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			streamSystem?.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
		}

		private void Update()
		{
			if (!(director == null) && !(ambientSystem == null) && !(streamSystem == null))
			{
				bool flag = director.PileMode == SearchPileMode.NeedleInHay && WeatherHazardDirector.Active != null && WeatherHazardDirector.Active.CombinedStormActive;
				SetStormPresentationActive(flag);
				if (flag)
				{
					RefreshPresentationSources();
					EmitAmbientHay(Time.deltaTime);
					EmitTornadoStream(Time.deltaTime);
					UpdateTornadoStreamParticles();
				}
			}
		}

		private void RefreshPresentationSources()
		{
			float unscaledTime = Time.unscaledTime;
			if (unscaledTime >= nextTornadoSearchAt)
			{
				if (tornado == null || !tornado.isActiveAndEnabled)
				{
					tornado = TornadoAgent.ActiveTornado;
				}
				nextTornadoSearchAt = unscaledTime + 0.2f;
			}
		}

		private void SetStormPresentationActive(bool active)
		{
			if (stormPresentationActive != active)
			{
				stormPresentationActive = active;
                streamBudget.Clear();
				ambientEmissionCarry = 0f;
				streamEmissionCarry = 0f;
				streamMotes.Clear();
				if (active)
				{
					ambientSystem?.Play();
					streamSystem?.Play();
				}
				else
				{
					tornado = null;
					ambientSystem?.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
					streamSystem?.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
				}
			}
		}

		private void EmitAmbientHay(float deltaTime)
		{
			ambientEmissionCarry += Mathf.Max(0f, deltaTime) * 52f;
			int num = Mathf.Min(12, Mathf.FloorToInt(ambientEmissionCarry));
			ambientEmissionCarry -= num;
			for (int i = 0; i < num; i++)
			{
				if (director.TryGetDenseHayPresentationSource(director.DomeCenterWorld + RandomPlanarDirection() * director.DomeRadius, sequence++, out var sourceWorld, out var density))
				{
					Vector3 vector = RandomPlanarDirection();
					Vector3 b = ((tornado != null && tornado.isActiveAndEnabled) ? Vector3.ProjectOnPlane(tornado.transform.position - sourceWorld, Vector3.up).normalized : vector);
					Vector3 velocity = Vector3.Lerp(vector, b, (tornado != null) ? 0.72f : 0f).normalized * Mathf.Lerp(0.28f, 0.82f, Next01()) + Vector3.up * Mathf.Lerp(0.22f, 0.68f, Next01());
					ParticleSystem.EmitParams emitParams = new ParticleSystem.EmitParams
					{
						position = sourceWorld + RandomPlanarDirection() * Mathf.Lerp(0.04f, 0.42f, Next01()),
						velocity = velocity,
						startLifetime = Mathf.Lerp(1.8f, 3.5f, Next01()),
						startColor = PickHayColor(),
						rotation3D = new Vector3(Next01() * 180f, Next01() * 180f, Next01() * 180f),
						startSize3D = new Vector3(Mathf.Lerp(0.02f, 0.03f, density), Mathf.Lerp(0.02f, 0.03f, density), Mathf.Lerp(0.22f, 0.42f, Next01()))
					};
					HayVisualBudget.Emit(ambientSystem, emitParams, 1);
				}
			}
		}

		private void EmitTornadoStream(float deltaTime)
		{
			if (tornado == null || !tornado.isActiveAndEnabled)
			{
				return;
			}
			Vector3 domeCenterWorld = director.DomeCenterWorld;
			float num = Vector2.Distance(new Vector2(domeCenterWorld.x, domeCenterWorld.z), new Vector2(tornado.transform.position.x, tornado.transform.position.z));
			float num2 = Mathf.Max(0f, num - director.DomeRadius);
			float num3 = 1f - Mathf.Clamp01(num2 / 62f);
			if (num3 <= 0f)
			{
				return;
			}
			streamEmissionCarry += Mathf.Max(0f, deltaTime) * Mathf.Lerp(10f, 58f, num3);
			int num4 = Mathf.Min(10, Mathf.FloorToInt(streamEmissionCarry));
			streamEmissionCarry -= num4;
			for (int i = 0; i < num4; i++)
			{
				if (streamMotes.Count >= 224)
				{
					break;
				}
				if (!director.TryGetDenseHayPresentationSource(tornado.transform.position, sequence++, out var sourceWorld, out var density))
				{
					break;
				}
				Vector3 vector = tornado.transform.position - sourceWorld;
				Vector3 side = Vector3.Cross(Vector3.up, vector.normalized) * Mathf.Lerp(-1.8f, 1.8f, Next01());
				streamMotes.Add(new StreamMote
				{
					Start = sourceWorld,
					Side = side,
					Id = unchecked((int)sequence), BornAt = Time.unscaledTime,
					Duration = Mathf.Lerp(1.05f, 2.15f, Mathf.Clamp01(num / 70f)),
					TargetHeight = Mathf.Lerp(2.5f, 18f, Next01()),
					ArcHeight = Mathf.Lerp(2.5f, 8f, num3) * Mathf.Lerp(0.7f, 1.2f, density),
					Color = PickHayColor()
				});
			}
		}

		private void UpdateTornadoStreamParticles()
		{
			if (tornado == null || !tornado.isActiveAndEnabled)
			{
				streamBudget.Clear();
                streamMotes.Clear();
				streamSystem.SetParticles(streamParticles, 0);
				return;
			}
			float unscaledTime = Time.unscaledTime;
			streamBudget.Begin(this);
            int size = 0;
			for (int num = streamMotes.Count - 1; num >= 0; num--)
			{
				StreamMote streamMote = streamMotes[num];
				float num2 = Mathf.Clamp01((unscaledTime - streamMote.BornAt) / Mathf.Max(0.05f, streamMote.Duration));
				if (num2 >= 1f)
				{
					streamMotes.RemoveAt(num);
				}
				else
				{
					if (!streamBudget.Show(streamMote.Id)) continue;
                    Vector3 vector = tornado.transform.position + Vector3.up * streamMote.TargetHeight;
					Vector3 vector2 = Vector3.Lerp(streamMote.Start, vector, 0.52f) + Vector3.up * streamMote.ArcHeight + streamMote.Side;
					float num3 = 1f - num2;
					Vector3 position = num3 * num3 * streamMote.Start + 2f * num3 * num2 * vector2 + num2 * num2 * vector;
					Vector3 vector3 = 2f * num3 * (vector2 - streamMote.Start) + 2f * num2 * (vector - vector2);
					Quaternion quaternion = ((vector3.sqrMagnitude > 0.0001f) ? Quaternion.LookRotation(vector3.normalized, Vector3.up) : Quaternion.identity);
					streamParticles[size++] = new ParticleSystem.Particle
					{
						position = position,
						rotation3D = quaternion.eulerAngles,
						startColor = streamMote.Color,
						startLifetime = 1f,
						remainingLifetime = 1f - num2,
						startSize3D = new Vector3(0.018f, 0.018f, Mathf.Lerp(0.2f, 0.1f, num2))
					};
				}
			}
			streamBudget.End();
            streamSystem.SetParticles(streamParticles, size);
		}

		private ParticleSystem CreateHayParticleSystem(string childName, int maximumParticles)
		{
			GameObject gameObject = new GameObject(childName);
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			ParticleSystem particleSystem = gameObject.AddComponent<ParticleSystem>();
			particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			ParticleSystem.MainModule main = particleSystem.main;
			main.playOnAwake = false;
			main.loop = true;
			main.maxParticles = maximumParticles;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.scalingMode = ParticleSystemScalingMode.Local;
			main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
			main.startSize3D = true;
			ParticleSystem.EmissionModule emission = particleSystem.emission;
			emission.enabled = false;
			ParticleSystem.ShapeModule shape = particleSystem.shape;
			shape.enabled = false;
			ParticleSystemRenderer component = gameObject.GetComponent<ParticleSystemRenderer>();
			component.renderMode = ParticleSystemRenderMode.Mesh;
			component.alignment = ParticleSystemRenderSpace.World;
			component.mesh = HayStrandVisualResources.UnitStraw;
			component.sharedMaterial = GetAtmosphereMaterial();
			component.shadowCastingMode = ShadowCastingMode.Off;
			component.receiveShadows = false;
			component.sortingOrder = 10;
			return particleSystem;
		}

		private static Material GetAtmosphereMaterial()
		{
			if (sharedAtmosphereMaterial != null)
			{
				return sharedAtmosphereMaterial;
			}
			Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
			if (shader == null)
			{
				shader = Shader.Find("Particles/Standard Unlit");
			}
			if (shader == null)
			{
				shader = Shader.Find("Universal Render Pipeline/Unlit");
			}
			if (shader == null)
			{
				shader = Shader.Find("Unlit/Color");
			}
			sharedAtmosphereMaterial = new Material(shader)
			{
				name = "Runtime Hay Atmosphere",
				color = new Color(1f, 0.58f, 0.1f, 1f),
				hideFlags = HideFlags.HideAndDontSave
			};
			if (sharedAtmosphereMaterial.HasProperty("_BaseColor"))
			{
				sharedAtmosphereMaterial.SetColor("_BaseColor", Color.white);
			}
			if (sharedAtmosphereMaterial.HasProperty("_Color"))
			{
				sharedAtmosphereMaterial.SetColor("_Color", Color.white);
			}
			sharedAtmosphereMaterial.enableInstancing = true;
			return sharedAtmosphereMaterial;
		}

		private Vector3 RandomPlanarDirection()
		{
			float f = Next01() * MathF.PI * 2f;
			return new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f));
		}

		private Color PickHayColor()
		{
			return HayPalette[Mathf.Min(HayPalette.Length - 1, Mathf.FloorToInt(Next01() * (float)HayPalette.Length))];
		}

		private float Next01()
		{
			sequence = sequence * 1664525 + 1013904223;
			return (float)(sequence >> 8) / 16777215f;
		}
	}
}
