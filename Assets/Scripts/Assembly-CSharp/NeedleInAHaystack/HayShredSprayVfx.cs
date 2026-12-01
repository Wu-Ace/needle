using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	public sealed class HayShredSprayVfx : MonoBehaviour
	{
		private struct Stream
		{
			public Vector3 Position;

			public Vector3 Up;

			public float Started;

			public int Total;

			public int Emitted;
		}

		private static HayShredSprayVfx instance;

		private ParticleSystem straws;

		private ParticleSystem dust;

		private ParticleSystem.EmitParams emit;

		private static readonly Color[] HayTones = new Color[5]
		{
			new Color(0.93f, 0.71f, 0.29f),
			new Color(0.84f, 0.58f, 0.19f),
			new Color(0.97f, 0.84f, 0.52f),
			new Color(0.74f, 0.5f, 0.17f),
			new Color(0.9f, 0.66f, 0.24f)
		};

		private const float StreamSeconds = 0.35f;

		private readonly List<Stream> streams = new List<Stream>();

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatic()
		{
			instance = null;
		}

		public static void Play(Vector3 position, Vector3 up, float amount)
		{
			if (GameplayVfxRouter.Quality != GameplayVfxQuality.Disabled)
			{
				if (instance == null)
				{
					GameObject obj = new GameObject("Hay shred spray VFX")
					{
						hideFlags = HideFlags.HideAndDontSave
					};
					Object.DontDestroyOnLoad(obj);
					instance = obj.AddComponent<HayShredSprayVfx>();
					instance.Build();
				}
				instance.Begin(position, (up.sqrMagnitude > 0.001f) ? up.normalized : Vector3.up, Mathf.Clamp01(amount));
			}
		}

		private void Begin(Vector3 position, Vector3 up, float amount)
		{
			float num = ((GameplayVfxRouter.Quality == GameplayVfxQuality.Low) ? 0.5f : 1f);
			if (streams.Count >= 8)
			{
				streams.RemoveAt(0);
			}
			streams.Add(new Stream
			{
				Position = position,
				Up = up,
				Started = Time.time,
				Total = Mathf.RoundToInt(Mathf.Lerp(70f, 140f, amount) * num)
			});
			Puff(position, up, num);
		}

		private void Update()
		{
			for (int num = streams.Count - 1; num >= 0; num--)
			{
				Stream value = streams[num];
				float num2 = Mathf.Clamp01((Time.time - value.Started) / 0.35f);
				int num3 = Mathf.RoundToInt((float)value.Total * (1f - (1f - num2) * (1f - num2)));
				if (num3 > value.Emitted)
				{
					Straws(value.Position, value.Up, num3 - value.Emitted);
					value.Emitted = num3;
				}
				if (num2 >= 1f)
				{
					streams.RemoveAt(num);
				}
				else
				{
					streams[num] = value;
				}
			}
		}

		private void Straws(Vector3 position, Vector3 up, int count)
		{
			for (int i = 0; i < count; i++)
			{
				Vector3 vector = Quaternion.AngleAxis(Random.Range(0f, 360f), up) * Vector3.Slerp(up, Vector3.ProjectOnPlane(Random.onUnitSphere, up).normalized, Random.Range(0.05f, (Random.value < 0.2f) ? 0.7f : 0.42f));
				emit.position = position + Random.insideUnitSphere * 0.15f;
				emit.velocity = vector * Random.Range(4.2f, 7.4f);
				bool num = Random.value < 0.2f;
				float z = (num ? Random.Range(0.06f, 0.11f) : Random.Range(0.12f, 0.3f));
				float num2 = (num ? Random.Range(0.045f, 0.07f) : Random.Range(0.022f, 0.038f));
				emit.startSize3D = new Vector3(num2, num2, z);
				emit.rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f));
				emit.angularVelocity3D = Random.insideUnitSphere * 720f;
				emit.startColor = HayTones[Random.Range(0, HayTones.Length)];
				emit.startLifetime = Random.Range(1f, 1.6f);
				HayVisualBudget.Emit(straws, emit, 1, true);
			}
		}

		private void Puff(Vector3 position, Vector3 up, float quality)
		{
			ParticleSystem.EmitParams emitParams = default;
			for (int i = 0; i < Mathf.RoundToInt(8f * quality) + 3; i++)
			{
				emitParams.position = position + Random.insideUnitSphere * 0.1f;
				emitParams.velocity = up * Random.Range(1.4f, 2.6f) + Random.insideUnitSphere * 0.6f;
				emitParams.startSize = Random.Range(0.45f, 0.8f);
				emitParams.startLifetime = Random.Range(0.8f, 1.2f);
				emitParams.rotation = Random.Range(0f, 360f);
				dust.Emit(emitParams, 1);
			}
		}

		private void Build()
		{
			straws = CreateSystem("Straws", 900);
			ParticleSystem.MainModule main = straws.main;
			main.startSize3D = true;
			main.startRotation3D = true;
			main.gravityModifier = 0.9f;
			ParticleSystem.LimitVelocityOverLifetimeModule limitVelocityOverLifetime = straws.limitVelocityOverLifetime;
			limitVelocityOverLifetime.enabled = true;
			limitVelocityOverLifetime.drag = 1.1f;
			limitVelocityOverLifetime.multiplyDragByParticleSize = false;
			limitVelocityOverLifetime.limit = 1000f;
			limitVelocityOverLifetime.dampen = 0f;
			limitVelocityOverLifetime.multiplyDragByParticleVelocity = false;
			ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = straws.sizeOverLifetime;
			sizeOverLifetime.enabled = true;
			sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));
			ParticleSystemRenderer component = straws.GetComponent<ParticleSystemRenderer>();
			component.renderMode = ParticleSystemRenderMode.Mesh;
			component.mesh = CreateStrawMesh();
			component.alignment = ParticleSystemRenderSpace.World;
			component.sharedMaterial = CreateMaterial(soft: false);
			dust = CreateSystem("Chaff dust", 64);
			ParticleSystem.MainModule main2 = dust.main;
			main2.startColor = new Color(0.96f, 0.86f, 0.6f, 1f);
			main2.gravityModifier = -0.05f;
			ParticleSystem.LimitVelocityOverLifetimeModule limitVelocityOverLifetime2 = dust.limitVelocityOverLifetime;
			limitVelocityOverLifetime2.enabled = true;
			limitVelocityOverLifetime2.drag = 2.5f;
			limitVelocityOverLifetime2.multiplyDragByParticleSize = false;
			limitVelocityOverLifetime2.limit = 1000f;
			limitVelocityOverLifetime2.dampen = 0f;
			limitVelocityOverLifetime2.multiplyDragByParticleVelocity = false;
			ParticleSystem.SizeOverLifetimeModule sizeOverLifetime2 = dust.sizeOverLifetime;
			sizeOverLifetime2.enabled = true;
			sizeOverLifetime2.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.8f)));
			ParticleSystem.ColorOverLifetimeModule colorOverLifetime = dust.colorOverLifetime;
			colorOverLifetime.enabled = true;
			Gradient gradient = new Gradient();
			gradient.SetKeys(new GradientColorKey[2]
			{
				new GradientColorKey(Color.white, 0f),
				new GradientColorKey(Color.white, 1f)
			}, new GradientAlphaKey[3]
			{
				new GradientAlphaKey(0f, 0f),
				new GradientAlphaKey(0.32f, 0.1f),
				new GradientAlphaKey(0f, 1f)
			});
			colorOverLifetime.color = gradient;
			ParticleSystemRenderer component2 = dust.GetComponent<ParticleSystemRenderer>();
			component2.renderMode = ParticleSystemRenderMode.Billboard;
			component2.sharedMaterial = CreateMaterial(soft: true);
			emit = new ParticleSystem.EmitParams
			{
				applyShapeToPosition = false
			};
		}

		private ParticleSystem CreateSystem(string name, int capacity)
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
			ParticleSystemRenderer component = gameObject.GetComponent<ParticleSystemRenderer>();
			component.shadowCastingMode = ShadowCastingMode.Off;
			component.receiveShadows = false;
			return particleSystem;
		}

		private static Mesh CreateStrawMesh()
		{
			Mesh mesh = new Mesh
			{
				name = "Shredded straw",
				hideFlags = HideFlags.HideAndDontSave
			};
			mesh.vertices = new Vector3[6]
			{
				new Vector3(0f, 0.5f, -0.5f),
				new Vector3(-0.433f, -0.25f, -0.5f),
				new Vector3(0.433f, -0.25f, -0.5f),
				new Vector3(0f, 0.5f, 0.5f),
				new Vector3(-0.433f, -0.25f, 0.5f),
				new Vector3(0.433f, -0.25f, 0.5f)
			};
			mesh.triangles = new int[24]
			{
				0, 1, 4, 0, 4, 3, 1, 2, 5, 1,
				5, 4, 2, 0, 3, 2, 3, 5, 0, 2,
				1, 3, 4, 5
			};
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}

		private static Material CreateMaterial(bool soft)
		{
			Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
			if (shader == null)
			{
				shader = Shader.Find("Particles/Standard Unlit");
			}
			if (shader == null)
			{
				shader = Shader.Find("Sprites/Default");
			}
			Material material = new Material(shader)
			{
				name = (soft ? "Chaff dust" : "Shredded straw"),
				hideFlags = HideFlags.HideAndDontSave
			};
			if (!soft)
			{
				material.mainTexture = Texture2D.whiteTexture;
				if (material.HasProperty("_BaseMap"))
				{
					material.SetTexture("_BaseMap", Texture2D.whiteTexture);
				}
				return material;
			}
			Texture2D texture2D = new Texture2D(32, 32, TextureFormat.RGBA32, mipChain: false)
			{
				name = "Chaff dust disc",
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.HideAndDontSave
			};
			float num = 15.5f;
			for (int i = 0; i < 32; i++)
			{
				for (int j = 0; j < 32; j++)
				{
					float num2 = ((float)j - num) / num;
					float num3 = ((float)i - num) / num;
					texture2D.SetPixel(j, i, new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(num2 * num2 + num3 * num3)), 1.8f)));
				}
			}
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			material.mainTexture = texture2D;
			if (material.HasProperty("_BaseMap"))
			{
				material.SetTexture("_BaseMap", texture2D);
			}
			material.renderQueue = 3000;
			material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			if (material.HasProperty("_Surface"))
			{
				material.SetFloat("_Surface", 1f);
			}
			if (material.HasProperty("_Blend"))
			{
				material.SetFloat("_Blend", 0f);
			}
			if (material.HasProperty("_ZWrite"))
			{
				material.SetFloat("_ZWrite", 0f);
			}
			if (material.HasProperty("_SrcBlend"))
			{
				material.SetFloat("_SrcBlend", 5f);
			}
			if (material.HasProperty("_DstBlend"))
			{
				material.SetFloat("_DstBlend", 10f);
			}
			return material;
		}
	}
}
