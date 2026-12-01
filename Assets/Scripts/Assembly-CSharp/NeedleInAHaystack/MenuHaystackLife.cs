using System;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class MenuHaystackLife : MonoBehaviour
	{
		private const int MaximumMotes = 28;

		private HayDomeRenderer dome;

		private ParticleSystem chaff;

		private Mesh strandMesh;

		private float nextEmitAt;

		private Vector3 cameraOrigin;

		private bool capturedCamera;

		private void Awake()
		{
			dome = GetComponent<HayDomeRenderer>();
			BuildChaff();
		}

		private void LateUpdate()
		{
			if (dome == null || chaff == null)
			{
				return;
			}
			Camera main = Camera.main;
			if (main != null && !GameplayPresentationSettings.ReducedMotion)
			{
				if (!capturedCamera)
				{
					cameraOrigin = main.transform.position;
					capturedCamera = true;
				}
				Vector3 vector = Vector3.ProjectOnPlane(main.transform.position - cameraOrigin, Vector3.up);
				HayDomeLayout hayDomeLayout = dome.Layout.Validated();
				chaff.transform.position = hayDomeLayout.center + Vector3.ClampMagnitude(vector, 3f) * 0.018f;
			}
			if (GameplayVfxRouter.ReducedParticles)
			{
				if (chaff.particleCount > 0)
				{
					chaff.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
				}
			}
			else if (!(Time.unscaledTime < nextEmitAt) && chaff.particleCount < 28)
			{
				HayDomeLayout hayDomeLayout2 = dome.Layout.Validated();
				uint num = (uint)Mathf.Max(1, Mathf.FloorToInt(Time.unscaledTime * 2f));
				float f = Hash01(num * 2654435769u) * MathF.PI * 2f;
				float num2 = Mathf.Sqrt(Hash01(num * 2246822507u)) * hayDomeLayout2.radius * 0.74f;
				Vector3 position = hayDomeLayout2.center + new Vector3(Mathf.Cos(f) * num2, hayDomeLayout2.height * Mathf.Lerp(0.54f, 0.94f, Hash01(num * 3266489909u)), Mathf.Sin(f) * num2);
				ParticleSystem.EmitParams emitParams = new ParticleSystem.EmitParams
				{
					position = position,
					velocity = new Vector3(Mathf.Lerp(-0.12f, 0.12f, Hash01(num * 668265263)), Mathf.Lerp(0.05f, 0.13f, Hash01(num * 374761393)), Mathf.Lerp(-0.1f, 0.1f, Hash01(num * 3550635116u))),
					startLifetime = chaff.main.startLifetime.Evaluate(0f, Hash01(num * 2722868949u)),
					startSize = chaff.main.startSize.Evaluate(0f, Hash01(num * 2679250021u)),
					startColor = chaff.main.startColor.Evaluate(Hash01(num)),
					rotation3D = new Vector3(Hash01(num * 1291169091) * MathF.PI, Hash01(num * 1821285621) * MathF.PI, Hash01(num * 3039394381u) * MathF.PI)
				};
				HayVisualBudget.Emit(chaff, emitParams, 1);
				nextEmitAt = Time.unscaledTime + Mathf.Lerp(0.34f, 0.78f, Hash01(num * 1759714724));
			}
		}

		private void OnDestroy()
		{
			if (strandMesh != null)
			{
				UnityEngine.Object.Destroy(strandMesh);
			}
		}

		private void BuildChaff()
		{
			ParticleSystem particleSystem = Resources.Load<ParticleSystem>("VFX/Special/MenuChaff");
			if (particleSystem != null)
			{
				chaff = UnityEngine.Object.Instantiate(particleSystem, base.transform, worldPositionStays: false);
			}
			else
			{
				BuildDefaultChaff();
			}
		}

		private void BuildDefaultChaff()
		{
			GameObject gameObject = new GameObject("Menu Haystack Loose Chaff");
			gameObject.transform.SetParent(base.transform, worldPositionStays: true);
			chaff = gameObject.AddComponent<ParticleSystem>();
			chaff.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			ParticleSystem.MainModule main = chaff.main;
			main.playOnAwake = false;
			main.loop = false;
			main.maxParticles = 28;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.startSpeed = 0f;
			main.startLifetime = new ParticleSystem.MinMaxCurve(4.2f, 7f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 0.85f);
			main.startColor = new Color(1f, 1f, 1f, 0.44f);
			main.gravityModifier = 0.015f;
			ParticleSystem.EmissionModule emission = chaff.emission;
			emission.enabled = false;
			ParticleSystem.NoiseModule noise = chaff.noise;
			noise.enabled = true;
			noise.strength = 0.055f;
			noise.frequency = 0.24f;
			ParticleSystem.ColorOverLifetimeModule colorOverLifetime = chaff.colorOverLifetime;
			colorOverLifetime.enabled = true;
			colorOverLifetime.color = new ParticleSystem.MinMaxGradient(new Gradient
			{
				colorKeys = new GradientColorKey[2]
				{
					new GradientColorKey(Color.white, 0f),
					new GradientColorKey(new Color(0.88f, 0.64f, 0.24f), 1f)
				},
				alphaKeys = new GradientAlphaKey[4]
				{
					new GradientAlphaKey(0f, 0f),
					new GradientAlphaKey(0.44f, 0.12f),
					new GradientAlphaKey(0.3f, 0.76f),
					new GradientAlphaKey(0f, 1f)
				}
			});
			ParticleSystem.RotationOverLifetimeModule rotationOverLifetime = chaff.rotationOverLifetime;
			rotationOverLifetime.enabled = true;
			rotationOverLifetime.x = new ParticleSystem.MinMaxCurve(-0.45f, 0.45f);
			rotationOverLifetime.y = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
			rotationOverLifetime.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
			ParticleSystemRenderer component = chaff.GetComponent<ParticleSystemRenderer>();
			component.renderMode = ParticleSystemRenderMode.Mesh;
			component.mesh = (strandMesh = BuildStrandMesh());
			component.sharedMaterial = HayStrandVisualResources.HayMaterial;
			component.shadowCastingMode = ShadowCastingMode.Off;
			component.receiveShadows = false;
			component.alignment = ParticleSystemRenderSpace.World;
		}

		private static Mesh BuildStrandMesh()
		{
			Mesh mesh = new Mesh
			{
				name = "Menu Loose Chaff Strand"
			};
			Vector3[] vertices = new Vector3[8]
			{
				new Vector3(-0.012f, -0.1f, -0.008f),
				new Vector3(0.012f, -0.1f, -0.008f),
				new Vector3(0.012f, 0.1f, -0.008f),
				new Vector3(-0.012f, 0.1f, -0.008f),
				new Vector3(-0.012f, -0.1f, 0.008f),
				new Vector3(0.012f, -0.1f, 0.008f),
				new Vector3(0.012f, 0.1f, 0.008f),
				new Vector3(-0.012f, 0.1f, 0.008f)
			};
			int[] triangles = new int[36]
			{
				0, 2, 1, 0, 3, 2, 4, 5, 6, 4,
				6, 7, 0, 1, 5, 0, 5, 4, 3, 7,
				6, 3, 6, 2, 0, 4, 7, 0, 7, 3,
				1, 2, 6, 1, 6, 5
			};
			mesh.vertices = vertices;
			mesh.triangles = triangles;
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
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
	}
}
