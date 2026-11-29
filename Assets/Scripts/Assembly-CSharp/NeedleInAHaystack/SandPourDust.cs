using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	public static class SandPourDust
	{
		private static ParticleSystem sharedSystem;

		private static Texture2D puffTexture;

		public static void EmitPour(Vector3 point, float radius)
		{
			ParticleSystem particleSystem = EnsureSystem();
			if (!(particleSystem == null))
			{
				float num = Mathf.Max(0.4f, radius * 0.5f);
				for (int i = 0; i < 16; i++)
				{
					Vector2 vector = UnityEngine.Random.insideUnitCircle * num;
					ParticleSystem.EmitParams emitParams = new ParticleSystem.EmitParams
					{
						position = point + new Vector3(vector.x, 0.06f, vector.y),
						velocity = new Vector3(vector.x * 1.3f, UnityEngine.Random.Range(0.9f, 2.3f), vector.y * 1.3f) * UnityEngine.Random.Range(0.75f, 1.2f),
						startSize = particleSystem.main.startSize.Evaluate(0f, UnityEngine.Random.value),
						startLifetime = particleSystem.main.startLifetime.Evaluate(0f, UnityEngine.Random.value)
					};
					particleSystem.Emit(emitParams, 1);
				}
			}
		}

		private static ParticleSystem EnsureSystem()
		{
			if (sharedSystem != null)
			{
				return sharedSystem;
			}
			if (!Application.isPlaying)
			{
				return null;
			}
			ParticleSystem particleSystem = Resources.Load<ParticleSystem>("VFX/Special/SandPourDust");
			if (particleSystem != null)
			{
				sharedSystem = UnityEngine.Object.Instantiate(particleSystem);
				UnityEngine.Object.DontDestroyOnLoad(sharedSystem.gameObject);
				return sharedSystem;
			}
			return CreateDefaultSystem();
		}

		private static ParticleSystem CreateDefaultSystem()
		{
			GameObject gameObject = new GameObject("Sand Pour Dust");
			if (Application.isPlaying)
			{
				UnityEngine.Object.DontDestroyOnLoad(gameObject);
			}
			sharedSystem = gameObject.AddComponent<ParticleSystem>();
			ParticleSystem.MainModule main = sharedSystem.main;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.playOnAwake = false;
			main.loop = false;
			main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.2f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.1f);
			main.maxParticles = 1024;
			main.startColor = new Color(0.87f, 0.73f, 0.47f, 0.42f);
			main.gravityModifier = 0.22f;
			main.startRotation = new ParticleSystem.MinMaxCurve(0f, MathF.PI * 2f);
			ParticleSystem.EmissionModule emission = sharedSystem.emission;
			emission.rateOverTime = 0f;
			ParticleSystem.LimitVelocityOverLifetimeModule limitVelocityOverLifetime = sharedSystem.limitVelocityOverLifetime;
			limitVelocityOverLifetime.enabled = true;
			limitVelocityOverLifetime.dampen = 0.3f;
			limitVelocityOverLifetime.limit = 0.15f;
			ParticleSystem.ColorOverLifetimeModule colorOverLifetime = sharedSystem.colorOverLifetime;
			colorOverLifetime.enabled = true;
			Gradient gradient = new Gradient();
			gradient.SetKeys(new GradientColorKey[2]
			{
				new GradientColorKey(Color.white, 0f),
				new GradientColorKey(Color.white, 1f)
			}, new GradientAlphaKey[3]
			{
				new GradientAlphaKey(0f, 0f),
				new GradientAlphaKey(1f, 0.1f),
				new GradientAlphaKey(0f, 1f)
			});
			colorOverLifetime.color = gradient;
			ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = sharedSystem.sizeOverLifetime;
			sizeOverLifetime.enabled = true;
			sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 1.9f));
			ParticleSystemRenderer component = gameObject.GetComponent<ParticleSystemRenderer>();
			component.renderMode = ParticleSystemRenderMode.Billboard;
			component.shadowCastingMode = ShadowCastingMode.Off;
			component.receiveShadows = false;
			component.material = CreatePuffMaterial();
			return sharedSystem;
		}

		private static Material CreatePuffMaterial()
		{
			puffTexture = new Texture2D(64, 64, TextureFormat.RGBA32, mipChain: false)
			{
				name = "Sand Puff",
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.HideAndDontSave
			};
			Vector2 b = new Vector2(32f, 32f);
			for (int i = 0; i < 64; i++)
			{
				for (int j = 0; j < 64; j++)
				{
					float num = Vector2.Distance(new Vector2((float)j + 0.5f, (float)i + 0.5f), b) / 32f;
					float num2 = Mathf.Clamp01(1f - num);
					num2 *= num2;
					puffTexture.SetPixel(j, i, new Color(1f, 1f, 1f, num2));
				}
			}
			puffTexture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			return new Material(Shader.Find("Sprites/Default"))
			{
				name = "Sand Puff",
				hideFlags = HideFlags.HideAndDontSave,
				mainTexture = puffTexture
			};
		}
	}
}
