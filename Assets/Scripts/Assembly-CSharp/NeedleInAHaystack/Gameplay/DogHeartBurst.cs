using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class DogHeartBurst
	{
		internal const int MinimumHearts = 5;

		internal const int MaximumHearts = 7;

		internal const float MinimumLifetime = 1.3f;

		internal const float MaximumLifetime = 1.55f;

		internal const float PopInterval = 0.07f;

		internal const float MinimumRise = 0.36f;

		internal const float MaximumRise = 0.48f;

		internal const float Sway = 0.16f;

		internal const float MinimumSize = 0.15f;

		internal const float MaximumSize = 0.185f;

		internal const float SpawnRadius = 0.22f;

		internal const string ShaderPath = "VFX/Gameplay/Dog Hearts";

		internal static readonly Color HeartColor = new Color(0.84f, 0.26f, 0.34f, 1f);

		private static Mesh heartMesh;

		private static Material material;

		private static int played;

		private readonly ParticleSystem system;

		private readonly ParticleSystem.Burst[] bursts = new ParticleSystem.Burst[1];

		internal static int PlayedCount => played;

		internal bool IsAlive
		{
			get
			{
				if (system != null)
				{
					return system.IsAlive(withChildren: true);
				}
				return false;
			}
		}

		internal int Count
		{
			get
			{
				if (!(system != null))
				{
					return 0;
				}
				return system.particleCount;
			}
		}

		private static Material HeartMaterial
		{
			get
			{
				if (material != null)
				{
					return material;
				}
				Shader shader = Resources.Load<Shader>("VFX/Gameplay/Dog Hearts");
				if (shader == null)
				{
					shader = Shader.Find("Universal Render Pipeline/Particles/Simple Lit");
				}
				if (shader == null)
				{
					shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
				}
				return material = new Material(shader)
				{
					name = "Dog hearts",
					hideFlags = HideFlags.HideAndDontSave
				};
			}
		}

		internal static Mesh HeartMesh
		{
			get
			{
				if (!(heartMesh != null))
				{
					return heartMesh = BuildHeartMesh();
				}
				return heartMesh;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetPlayed()
		{
			played = 0;
		}

		private DogHeartBurst(ParticleSystem system)
		{
			this.system = system;
		}

		internal static DogHeartBurst Create(Transform dog)
		{
			GameObject gameObject = new GameObject("Dog hearts");
			gameObject.transform.SetParent(dog, worldPositionStays: false);
			ParticleSystem particleSystem = gameObject.AddComponent<ParticleSystem>();
			particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			ParticleSystem.MainModule main = particleSystem.main;
			main.playOnAwake = false;
			main.loop = false;
			main.duration = 0.54f;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.scalingMode = ParticleSystemScalingMode.Shape;
			main.cullingMode = ParticleSystemCullingMode.Automatic;
			main.maxParticles = 8;
			main.startLifetime = new ParticleSystem.MinMaxCurve(1.3f, 1.55f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.14f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.185f);
			main.startRotation = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);
			main.startColor = HeartColor;
			main.gravityModifier = 0f;
			ParticleSystem.EmissionModule emission = particleSystem.emission;
			emission.enabled = true;
			emission.rateOverTime = 0f;
			ParticleSystem.ShapeModule shape = particleSystem.shape;
			shape.enabled = true;
			shape.shapeType = ParticleSystemShapeType.Sphere;
			shape.radius = 0.22f;
			shape.radiusThickness = 1f;
			ParticleSystem.VelocityOverLifetimeModule velocityOverLifetime = particleSystem.velocityOverLifetime;
			velocityOverLifetime.enabled = true;
			velocityOverLifetime.space = ParticleSystemSimulationSpace.World;
			AnimationCurve animationCurve = SwayCurve(1f);
			AnimationCurve animationCurve2 = SwayCurve(-1f);
			velocityOverLifetime.x = new ParticleSystem.MinMaxCurve(0.16f, animationCurve, animationCurve2);
			velocityOverLifetime.y = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 0.36f), AnimationCurve.Constant(0f, 1f, 0.48f));
			velocityOverLifetime.z = new ParticleSystem.MinMaxCurve(0.16f, animationCurve2, animationCurve);
			ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particleSystem.sizeOverLifetime;
			sizeOverLifetime.enabled = true;
			sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.09f, 1.12f), new Keyframe(0.18f, 1f), new Keyframe(1f, 0.92f)));
			ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particleSystem.colorOverLifetime;
			colorOverLifetime.enabled = true;
			Gradient gradient = new Gradient();
			gradient.SetKeys(new GradientColorKey[2]
			{
				new GradientColorKey(Color.white, 0f),
				new GradientColorKey(Color.white, 1f)
			}, new GradientAlphaKey[3]
			{
				new GradientAlphaKey(1f, 0f),
				new GradientAlphaKey(1f, 0.55f),
				new GradientAlphaKey(0f, 1f)
			});
			colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);
			ParticleSystemRenderer component = gameObject.GetComponent<ParticleSystemRenderer>();
			component.renderMode = ParticleSystemRenderMode.Mesh;
			component.mesh = HeartMesh;
			component.alignment = ParticleSystemRenderSpace.View;
			component.sharedMaterial = HeartMaterial;
			component.shadowCastingMode = ShadowCastingMode.Off;
			component.receiveShadows = false;
			component.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
			{
				ParticleSystemVertexStream.Position,
				ParticleSystemVertexStream.Color,
				ParticleSystemVertexStream.UV
			});
			return new DogHeartBurst(particleSystem);
		}

		internal void Play(Vector3 at)
		{
			played++;
			if (!(system == null) && GameplayVfxRouter.Quality != GameplayVfxQuality.Disabled)
			{
				int cycleCount = (GameplayVfxRouter.ReducedParticles ? 5 : UnityEngine.Random.Range(5, 8));
				system.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
				system.transform.position = at;
				bursts[0] = new ParticleSystem.Burst(0f, 1, 1, cycleCount, 0.07f);
				system.emission.SetBursts(bursts, 1);
				system.Play(withChildren: true);
			}
		}

		private static AnimationCurve SwayCurve(float sign)
		{
			return new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.3f, sign), new Keyframe(0.65f, (0f - sign) * 0.7f), new Keyframe(1f, sign * 0.4f));
		}

		internal static Mesh BuildHeartMesh()
		{
			Vector3[] array = new Vector3[64];
			for (int i = 0; i < 64; i++)
			{
				float num = (float)i * MathF.PI * 2f / 64f;
				float num2 = Mathf.Sin(num);
				float x = 16f * num2 * num2 * num2;
				float num3 = 13f * Mathf.Cos(num) - 5f * Mathf.Cos(2f * num) - 2f * Mathf.Cos(3f * num) - Mathf.Cos(4f * num);
				array[i] = new Vector3(x, num3 + 2.5f, 0f) / 30f;
			}
			List<Vector3> list = new List<Vector3>(193);
			List<Vector2> list2 = new List<Vector2>(193);
			List<int> list3 = new List<int>(576);
			list.Add(Vector3.zero);
			list2.Add(Vector2.zero);
			for (int j = 0; j < 64; j++)
			{
				list.Add(array[j] * 0.87f);
				list2.Add(Vector2.zero);
			}
			for (int k = 0; k < 64; k++)
			{
				list3.Add(0);
				list3.Add(1 + (k + 1) % 64);
				list3.Add(1 + k);
			}
			int count = list.Count;
			for (int l = 0; l < 64; l++)
			{
				list.Add(array[l] * 0.87f);
				list.Add(array[l]);
				list2.Add(Vector2.right);
				list2.Add(Vector2.right);
			}
			for (int m = 0; m < 64; m++)
			{
				int num4 = count + m * 2;
				int item = num4 + 1;
				int num5 = count + (m + 1) % 64 * 2;
				int item2 = num5 + 1;
				list3.Add(num4);
				list3.Add(num5);
				list3.Add(item);
				list3.Add(item);
				list3.Add(num5);
				list3.Add(item2);
			}
			Mesh mesh = new Mesh
			{
				name = "Dog heart",
				hideFlags = HideFlags.HideAndDontSave
			};
			mesh.SetVertices(list);
			mesh.SetUVs(0, list2);
			mesh.SetTriangles(list3, 0);
			Vector3[] array2 = new Vector3[list.Count];
			for (int n = 0; n < array2.Length; n++)
			{
				array2[n] = Vector3.back;
			}
			mesh.normals = array2;
			mesh.RecalculateBounds();
			return mesh;
		}
	}
}
