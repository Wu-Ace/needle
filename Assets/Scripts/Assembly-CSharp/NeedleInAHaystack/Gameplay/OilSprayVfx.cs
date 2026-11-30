using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class OilSprayVfx : MonoBehaviour
	{
		private const float DropsPerSecond = 72f;

		private const float GlobShare = 0.14f;

		private const string ShaderPath = "VFX/Gameplay/Oil Droplets";

		private static OilSprayVfx instance;

		private static Mesh dropMesh;

		private static Mesh splatMesh;

		private static Material material;

		private ParticleSystem drops;

		private ParticleSystem splats;

		private ParticleSystem specks;

		private ParticleSystem.EmitParams emit;

		private float owed;

		private static readonly Color[] OilTones = new Color[4]
		{
			new Color(0.14f, 0.085f, 0.045f),
			new Color(0.18f, 0.11f, 0.055f),
			new Color(0.115f, 0.072f, 0.042f),
			new Color(0.21f, 0.13f, 0.064f)
		};

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatic()
		{
			instance = null;
		}

		public static void Spray(Vector3 nozzle, Vector3 direction, float seconds)
		{
			if (GameplayVfxRouter.Quality != GameplayVfxQuality.Disabled && !(seconds <= 0f) && float.IsFinite(seconds))
			{
				if (instance == null)
				{
					GameObject obj = new GameObject("Oil spray VFX")
					{
						hideFlags = HideFlags.HideAndDontSave
					};
					UnityEngine.Object.DontDestroyOnLoad(obj);
					instance = obj.AddComponent<OilSprayVfx>();
					instance.Build();
				}
				instance.Emit(nozzle, (direction.sqrMagnitude > 0.001f) ? direction.normalized : Vector3.up, Mathf.Min(seconds, 0.1f));
			}
		}

		private void Emit(Vector3 nozzle, Vector3 direction, float seconds)
		{
			bool flag = GameplayVfxRouter.Quality == GameplayVfxQuality.Low;
			ParticleSystem.EmissionModule emission = specks.emission;
			if (emission.enabled == flag)
			{
				emission.enabled = !flag;
			}
			owed += 72f * (flag ? 0.5f : 1f) * seconds;
			int num = Mathf.FloorToInt(owed);
			owed -= num;
			for (int i = 0; i < num; i++)
			{
				Vector3 vector = Vector3.Slerp(direction, UnityEngine.Random.onUnitSphere, UnityEngine.Random.Range(0.01f, 0.045f));
				bool flag2 = UnityEngine.Random.value < 0.14f;
				float num2 = (flag2 ? UnityEngine.Random.Range(0.12f, 0.16f) : UnityEngine.Random.Range(0.065f, 0.1f));
				emit.position = nozzle + UnityEngine.Random.insideUnitSphere * 0.02f;
				emit.velocity = vector * UnityEngine.Random.Range(3.2f, 4.1f) * (flag2 ? 0.92f : 1f);
				emit.startSize3D = new Vector3(num2, num2, num2 * UnityEngine.Random.Range(1.05f, 1.3f));
				emit.startLifetime = UnityEngine.Random.Range(1.1f, 1.4f);
				emit.startColor = OilTones[UnityEngine.Random.Range(0, OilTones.Length)];
				drops.Emit(emit, 1);
			}
		}

		private void Build()
		{
			Material lit = Material();
			drops = CreateSystem("Oil drops", 900, lit, DropMesh());
			ParticleSystem.MainModule main = drops.main;
			main.startSize3D = true;
			main.gravityModifier = 1.3f;
			ParticleSystem.LimitVelocityOverLifetimeModule limitVelocityOverLifetime = drops.limitVelocityOverLifetime;
			limitVelocityOverLifetime.enabled = true;
			limitVelocityOverLifetime.drag = 0.55f;
			limitVelocityOverLifetime.multiplyDragByParticleSize = false;
			limitVelocityOverLifetime.limit = 1000f;
			limitVelocityOverLifetime.dampen = 0f;
			limitVelocityOverLifetime.multiplyDragByParticleVelocity = false;
			ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = drops.sizeOverLifetime;
			sizeOverLifetime.enabled = true;
			sizeOverLifetime.separateAxes = true;
			AnimationCurve curve = new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.08f, 1.08f), new Keyframe(0.2f, 0.9f), new Keyframe(0.34f, 1.06f), new Keyframe(0.5f, 0.95f), new Keyframe(0.66f, 1.03f), new Keyframe(0.9f, 1f), new Keyframe(1f, 0f));
			AnimationCurve curve2 = new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.08f, 0.86f), new Keyframe(0.2f, 1.18f), new Keyframe(0.34f, 0.92f), new Keyframe(0.5f, 1.08f), new Keyframe(0.66f, 0.97f), new Keyframe(0.9f, 1f), new Keyframe(1f, 0f));
			sizeOverLifetime.x = new ParticleSystem.MinMaxCurve(1f, curve);
			sizeOverLifetime.y = new ParticleSystem.MinMaxCurve(1f, curve);
			sizeOverLifetime.z = new ParticleSystem.MinMaxCurve(1f, curve2);
			drops.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Velocity;
			ParticleSystem.CollisionModule collision = drops.collision;
			collision.enabled = true;
			collision.type = ParticleSystemCollisionType.World;
			collision.mode = ParticleSystemCollisionMode.Collision3D;
			collision.quality = ParticleSystemCollisionQuality.Medium;
			collision.collidesWith = CollisionMask();
			collision.radiusScale = 0.4f;
			collision.lifetimeLoss = 1f;
			collision.bounce = 0f;
			collision.dampen = 1f;
			collision.enableDynamicColliders = false;
			splats = CreateSystem("Oil splats", 500, lit, SplatMesh());
			main = splats.main;
			main.startSize3D = true;
			ParticleSystem.MinMaxCurve startSizeX = (main.startSizeZ = new ParticleSystem.MinMaxCurve(0.17f, 0.3f));
			main.startSizeX = startSizeX;
			main.startSizeY = new ParticleSystem.MinMaxCurve(0.14f, 0.22f);
			main.startRotation3D = true;
			main.startRotationY = new ParticleSystem.MinMaxCurve(0f, MathF.PI * 2f);
			main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 1.8f);
			main.startSpeed = 0f;
			ParticleSystem.SizeOverLifetimeModule sizeOverLifetime2 = splats.sizeOverLifetime;
			sizeOverLifetime2.enabled = true;
			sizeOverLifetime2.separateAxes = true;
			AnimationCurve curve3 = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.06f, 1.1f), new Keyframe(0.14f, 0.97f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0.55f));
			AnimationCurve curve4 = new AnimationCurve(new Keyframe(0f, 1.6f), new Keyframe(0.06f, 0.7f), new Keyframe(0.14f, 1f), new Keyframe(0.65f, 0.85f), new Keyframe(1f, 0f));
			sizeOverLifetime2.x = new ParticleSystem.MinMaxCurve(1f, curve3);
			sizeOverLifetime2.y = new ParticleSystem.MinMaxCurve(1f, curve4);
			sizeOverLifetime2.z = new ParticleSystem.MinMaxCurve(1f, curve3);
			splats.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.World;
			specks = CreateSystem("Oil specks", 400, lit, DropMesh());
			main = specks.main;
			main.startSize3D = false;
			main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.06f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 1.7f);
			main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.42f);
			main.gravityModifier = 1.6f;
			ParticleSystem.ShapeModule shape = specks.shape;
			shape.enabled = true;
			shape.shapeType = ParticleSystemShapeType.Hemisphere;
			shape.radius = 0.04f;
			ParticleSystem.SizeOverLifetimeModule sizeOverLifetime3 = specks.sizeOverLifetime;
			sizeOverLifetime3.enabled = true;
			sizeOverLifetime3.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0f)));
			specks.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Velocity;
			ParticleSystem.SubEmittersModule subEmitters = drops.subEmitters;
			subEmitters.enabled = true;
			subEmitters.AddSubEmitter(splats, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritColor);
			subEmitters.AddSubEmitter(specks, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritColor, 0.6f);
			SetBurst(splats, 1, 1);
			SetBurst(specks, 1, 3);
			emit = new ParticleSystem.EmitParams
			{
				applyShapeToPosition = false
			};
		}

		private ParticleSystem CreateSystem(string name, int capacity, Material lit, Mesh mesh)
		{
			GameObject gameObject = new GameObject(name)
			{
				hideFlags = HideFlags.HideAndDontSave
			};
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			ParticleSystem particleSystem = gameObject.AddComponent<ParticleSystem>();
			particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			ParticleSystem.MainModule main = particleSystem.main;
			main.playOnAwake = false;
			main.loop = false;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.maxParticles = capacity;
			ParticleSystem.EmissionModule emission = particleSystem.emission;
			emission.enabled = false;
			ParticleSystem.ShapeModule shape = particleSystem.shape;
			shape.enabled = false;
			ParticleSystemRenderer component = gameObject.GetComponent<ParticleSystemRenderer>();
			component.renderMode = ParticleSystemRenderMode.Mesh;
			component.mesh = mesh;
			component.sharedMaterial = lit;
			component.shadowCastingMode = ShadowCastingMode.Off;
			component.receiveShadows = false;
			return particleSystem;
		}

		private static void SetBurst(ParticleSystem system, short min, short max)
		{
			ParticleSystem.EmissionModule emission = system.emission;
			emission.enabled = true;
			emission.rateOverTime = 0f;
			emission.SetBursts(new ParticleSystem.Burst[1]
			{
				new ParticleSystem.Burst(0f, min, max)
			});
		}

		private static LayerMask CollisionMask()
		{
			int num = -5;
			string[] array = new string[3] { "OwnerViewmodel", "OwnerFirstPerson", "OwnerFirstPersonFeet" };
			for (int i = 0; i < array.Length; i++)
			{
				int num2 = LayerMask.NameToLayer(array[i]);
				if (num2 >= 0)
				{
					num &= ~(1 << num2);
				}
			}
			return num;
		}

		private static Material Material()
		{
			if (material != null)
			{
				return material;
			}
			Shader shader = Resources.Load<Shader>("VFX/Gameplay/Oil Droplets");
			if (shader == null)
			{
				shader = Shader.Find("Universal Render Pipeline/Particles/Lit");
			}
			if (shader == null)
			{
				shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
			}
			return material = new Material(shader)
			{
				name = "Oil droplets",
				hideFlags = HideFlags.HideAndDontSave
			};
		}

		internal static Mesh DropMesh()
		{
			if (dropMesh != null)
			{
				return dropMesh;
			}
			Vector3[] array = new Vector3[110];
			array[0] = new Vector3(0f, 0f, 0.42f);
			for (int i = 1; i < 10; i++)
			{
				float num = MathF.PI * (float)i / 10f;
				float z = Mathf.Cos(num) * ((num > MathF.PI / 2f) ? 0.62f : 0.42f);
				float num2 = 0.42f * Mathf.Sin(num) * Mathf.Pow(Mathf.Cos(num * 0.5f), 0.55f);
				for (int j = 0; j < 12; j++)
				{
					float f = MathF.PI * 2f * (float)j / 12f;
					array[1 + (i - 1) * 12 + j] = new Vector3(Mathf.Cos(f) * num2, Mathf.Sin(f) * num2, z);
				}
			}
			int num3 = array.Length - 1;
			array[num3] = new Vector3(0f, 0f, -0.62f);
			List<int> list = new List<int>(720);
			for (int k = 0; k < 12; k++)
			{
				int num4 = (k + 1) % 12;
				list.Add(0);
				list.Add(1 + k);
				list.Add(1 + num4);
				int num5 = 97;
				list.Add(num3);
				list.Add(num5 + num4);
				list.Add(num5 + k);
			}
			for (int l = 0; l < 8; l++)
			{
				for (int m = 0; m < 12; m++)
				{
					int num6 = (m + 1) % 12;
					int num7 = 1 + l * 12 + m;
					int num8 = 1 + l * 12 + num6;
					int item = num7 + 12;
					int item2 = num8 + 12;
					list.Add(num7);
					list.Add(item);
					list.Add(num8);
					list.Add(num8);
					list.Add(item);
					list.Add(item2);
				}
			}
			dropMesh = new Mesh
			{
				name = "Oil drop",
				hideFlags = HideFlags.HideAndDontSave,
				vertices = array,
				triangles = list.ToArray()
			};
			dropMesh.RecalculateNormals();
			dropMesh.RecalculateBounds();
			return dropMesh;
		}

		internal static Mesh SplatMesh()
		{
			if (splatMesh != null)
			{
				return splatMesh;
			}
			float[] array = new float[3] { 0.22f, 0.4f, 0.5f };
			float[] array2 = new float[3] { 0.2f, 0.13f, 0.02f };
			Vector3[] array3 = new Vector3[1 + array.Length * 18];
			array3[0] = new Vector3(0f, 0.24f, 0f);
			for (int i = 0; i < array.Length; i++)
			{
				for (int j = 0; j < 18; j++)
				{
					float num = MathF.PI * 2f * (float)j / 18f;
					float b = 1f + 0.16f * Mathf.Sin(num * 3f + 0.7f) + 0.09f * Mathf.Sin(num * 5f + 2.1f);
					float num2 = array[i] * Mathf.Lerp(1f, b, (float)i / ((float)array.Length - 1f));
					array3[1 + i * 18 + j] = new Vector3(Mathf.Cos(num) * num2, array2[i], Mathf.Sin(num) * num2);
				}
			}
			List<int> list = new List<int>(54 * (1 + 2 * (array.Length - 1)));
			for (int k = 0; k < 18; k++)
			{
				int num3 = (k + 1) % 18;
				list.Add(0);
				list.Add(1 + num3);
				list.Add(1 + k);
			}
			for (int l = 0; l < array.Length - 1; l++)
			{
				for (int m = 0; m < 18; m++)
				{
					int num4 = (m + 1) % 18;
					int num5 = 1 + l * 18 + m;
					int num6 = 1 + l * 18 + num4;
					int item = num5 + 18;
					int item2 = num6 + 18;
					list.Add(num5);
					list.Add(num6);
					list.Add(item);
					list.Add(num6);
					list.Add(item2);
					list.Add(item);
				}
			}
			splatMesh = new Mesh
			{
				name = "Oil splat",
				hideFlags = HideFlags.HideAndDontSave,
				vertices = array3,
				triangles = list.ToArray()
			};
			splatMesh.RecalculateNormals();
			splatMesh.RecalculateBounds();
			return splatMesh;
		}
	}
}
