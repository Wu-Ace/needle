using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	public sealed class SoftPoofVfx : MonoBehaviour
	{
		private static SoftPoofVfx instance;

		private ParticleSystem system;

		private ParticleSystem.EmitParams emit;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatic()
		{
			instance = null;
		}

		public static void Play(Vector3 position, Vector3 normal, float scale = 1f)
		{
			if (GameplayVfxRouter.Quality != GameplayVfxQuality.Disabled)
			{
				if (instance == null)
				{
					GameObject obj = new GameObject("Soft poof VFX")
					{
						hideFlags = HideFlags.HideAndDontSave
					};
					Object.DontDestroyOnLoad(obj);
					instance = obj.AddComponent<SoftPoofVfx>();
					instance.Build();
				}
				instance.Emit(position, (normal.sqrMagnitude > 0.001f) ? normal.normalized : Vector3.up, Mathf.Max(0.1f, scale));
			}
		}

		private void Emit(Vector3 position, Vector3 normal, float scale)
		{
			for (int i = 0; i < 7; i++)
			{
				Vector3 vector = Vector3.ProjectOnPlane(Random.insideUnitSphere, normal);
				emit.position = position + vector * 0.03f * scale;
				emit.velocity = (normal * Random.Range(0.2f, 0.45f) + vector * Random.Range(0.35f, 0.7f)) * scale;
				emit.startSize = Random.Range(0.07f, 0.12f) * scale;
				emit.startLifetime = Random.Range(0.8f, 1.2f);
				emit.rotation = Random.Range(0f, 360f);
				system.Emit(emit, 1);
			}
		}

		private void Build()
		{
			system = base.gameObject.AddComponent<ParticleSystem>();
			system.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			ParticleSystem.MainModule main = system.main;
			main.playOnAwake = false;
			main.loop = false;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.maxParticles = 64;
			main.startColor = new Color(1f, 0.98f, 0.94f, 1f);
			ParticleSystem.EmissionModule emission = system.emission;
			emission.enabled = false;
			ParticleSystem.LimitVelocityOverLifetimeModule limitVelocityOverLifetime = system.limitVelocityOverLifetime;
			limitVelocityOverLifetime.enabled = true;
			limitVelocityOverLifetime.drag = 2.5f;
			limitVelocityOverLifetime.multiplyDragByParticleSize = false;
			limitVelocityOverLifetime.limit = 1000f;
			limitVelocityOverLifetime.dampen = 0f;
			limitVelocityOverLifetime.multiplyDragByParticleVelocity = false;
			ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = system.sizeOverLifetime;
			sizeOverLifetime.enabled = true;
			sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.35f, 1.35f), new Keyframe(1f, 2.1f)));
			ParticleSystem.ColorOverLifetimeModule colorOverLifetime = system.colorOverLifetime;
			colorOverLifetime.enabled = true;
			Gradient gradient = new Gradient();
			gradient.SetKeys(new GradientColorKey[2]
			{
				new GradientColorKey(Color.white, 0f),
				new GradientColorKey(Color.white, 1f)
			}, new GradientAlphaKey[4]
			{
				new GradientAlphaKey(0f, 0f),
				new GradientAlphaKey(0.3f, 0.12f),
				new GradientAlphaKey(0.18f, 0.5f),
				new GradientAlphaKey(0f, 1f)
			});
			colorOverLifetime.color = gradient;
			ParticleSystemRenderer component = GetComponent<ParticleSystemRenderer>();
			component.renderMode = ParticleSystemRenderMode.Billboard;
			component.shadowCastingMode = ShadowCastingMode.Off;
			component.receiveShadows = false;
			component.sharedMaterial = CreateMaterial();
			emit = new ParticleSystem.EmitParams
			{
				applyShapeToPosition = false
			};
		}

		private static Material CreateMaterial()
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
				name = "Soft poof",
				hideFlags = HideFlags.HideAndDontSave
			};
			Texture2D texture2D = new Texture2D(32, 32, TextureFormat.RGBA32, mipChain: false)
			{
				name = "Soft poof disc",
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
					texture2D.SetPixel(j, i, new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(num2 * num2 + num3 * num3)), 2f)));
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
