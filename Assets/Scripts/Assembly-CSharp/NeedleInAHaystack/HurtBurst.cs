using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	public static class HurtBurst
	{
		private static ParticleSystem sharedSystem;

		private static Texture2D moteTexture;

		public static void Emit(Vector3 point, float strength01)
		{
			ParticleSystem particleSystem = EnsureSystem();
			if (!(particleSystem == null))
			{
				strength01 = Mathf.Clamp01(strength01);
				int num = 4 + Mathf.RoundToInt(strength01 * 10f);
				for (int i = 0; i < num; i++)
				{
					Vector3 vector = UnityEngine.Random.insideUnitSphere * (0.16f + strength01 * 0.24f);
					ParticleSystem.EmitParams emitParams = new ParticleSystem.EmitParams
					{
						position = point + vector,
						velocity = (vector.normalized * (1.1f + strength01 * 2.2f) + Vector3.up * 0.7f) * UnityEngine.Random.Range(0.65f, 1.2f),
						startSize = particleSystem.main.startSize.Evaluate(0f, UnityEngine.Random.value) * (1f + strength01 * 0.8f),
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
			ParticleSystem particleSystem = Resources.Load<ParticleSystem>("VFX/Special/HurtBurst");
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
			GameObject gameObject = new GameObject("Hurt Burst");
			if (Application.isPlaying)
			{
				UnityEngine.Object.DontDestroyOnLoad(gameObject);
			}
			sharedSystem = gameObject.AddComponent<ParticleSystem>();
			ParticleSystem.MainModule main = sharedSystem.main;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.playOnAwake = false;
			main.loop = false;
			main.startLifetime = new ParticleSystem.MinMaxCurve(0.26f, 0.46f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
			main.maxParticles = 256;
			main.startColor = new Color(0.72f, 0.09f, 0.08f, 0.9f);
			main.gravityModifier = 1.5f;
			main.startRotation = new ParticleSystem.MinMaxCurve(0f, MathF.PI * 2f);
			ParticleSystem.EmissionModule emission = sharedSystem.emission;
			emission.rateOverTime = 0f;
			ParticleSystem.ColorOverLifetimeModule colorOverLifetime = sharedSystem.colorOverLifetime;
			colorOverLifetime.enabled = true;
			Gradient gradient = new Gradient();
			gradient.SetKeys(new GradientColorKey[2]
			{
				new GradientColorKey(Color.white, 0f),
				new GradientColorKey(Color.white, 1f)
			}, new GradientAlphaKey[3]
			{
				new GradientAlphaKey(1f, 0f),
				new GradientAlphaKey(1f, 0.45f),
				new GradientAlphaKey(0f, 1f)
			});
			colorOverLifetime.color = gradient;
			ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = sharedSystem.sizeOverLifetime;
			sizeOverLifetime.enabled = true;
			sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.35f));
			ParticleSystemRenderer component = gameObject.GetComponent<ParticleSystemRenderer>();
			component.renderMode = ParticleSystemRenderMode.Billboard;
			component.shadowCastingMode = ShadowCastingMode.Off;
			component.receiveShadows = false;
			component.material = CreateMoteMaterial();
			return sharedSystem;
		}

		private static Material CreateMoteMaterial()
		{
			moteTexture = new Texture2D(64, 64, TextureFormat.RGBA32, mipChain: false)
			{
				name = "Hurt Mote",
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
					num2 *= num2 * num2;
					moteTexture.SetPixel(j, i, new Color(1f, 1f, 1f, num2));
				}
			}
			moteTexture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			return new Material(Shader.Find("Sprites/Default"))
			{
				name = "Hurt Mote",
				hideFlags = HideFlags.HideAndDontSave,
				mainTexture = moteTexture
			};
		}
	}
}
