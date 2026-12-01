using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	public static class VacuumSuctionDust
	{
		private static ParticleSystem sharedSystem;

		private static Texture2D puffTexture;

		private static float nextEmitAt;

		public static void Emit(Vector3 source, Vector3 nozzle, int collectedUnits = 1, int requestedUnits = 1)
		{
			if (SearchPileModes.ActiveMode == SearchPileMode.GooseInDucks || SearchPileModes.ActiveMode == SearchPileMode.HayInNeedles || NeedleStackLook.Active)
			{
				return;
			}
			float num = HayExcavationPolishPolicy.ResolveVacuumCollectionRate01(collectedUnits, requestedUnits);
			if (num <= 0f || Time.unscaledTime < nextEmitAt)
			{
				return;
			}
			nextEmitAt = Time.unscaledTime + Mathf.Lerp(0.07f, 0.025f, num);
			ParticleSystem particleSystem = EnsureSystem();
			if (!(particleSystem == null))
			{
				Vector3 vector = nozzle - source;
				if (vector.sqrMagnitude < 0.0001f)
				{
					vector = Vector3.up;
				}
				vector.Normalize();
				int num2 = Mathf.RoundToInt(Mathf.Lerp(2f, 7f, num));
				if (GameplayVfxRouter.ReducedParticles)
				{
					num2 = Mathf.Max(1, Mathf.CeilToInt((float)num2 * 0.45f));
				}
				float num3 = Mathf.Lerp(0.72f, 1.28f, num);
				num2 = HayVisualBudget.Reserve(particleSystem, num2, local: true);
                for (int i = 0; i < num2; i++)
				{
					Vector3 vector2 = Random.insideUnitSphere * 0.14f;
					vector2.y = Mathf.Abs(vector2.y) * 0.55f;
					particleSystem.Emit(new ParticleSystem.EmitParams
					{
						position = source + vector2,
						velocity = vector * Random.Range(0.38f, 0.85f) * num3 + vector2 * Random.Range(0.7f, 1.4f) + Vector3.up * Random.Range(0.05f, 0.22f),
						startLifetime = particleSystem.main.startLifetime.Evaluate(0f, Random.value),
						startSize = particleSystem.main.startSize.Evaluate(0f, Random.value) * Mathf.Lerp(0.8f, 1.16f, num)
					}, 1);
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
			ParticleSystem particleSystem = Resources.Load<ParticleSystem>("VFX/Special/VacuumSuctionDust");
			if (particleSystem != null)
			{
				sharedSystem = Object.Instantiate(particleSystem);
				Object.DontDestroyOnLoad(sharedSystem.gameObject);
				return sharedSystem;
			}
			return CreateDefaultSystem();
		}

		private static ParticleSystem CreateDefaultSystem()
		{
			GameObject gameObject = new GameObject("Vacuum Source Dust");
			if (Application.isPlaying)
			{
				Object.DontDestroyOnLoad(gameObject);
			}
			sharedSystem = gameObject.AddComponent<ParticleSystem>();
			sharedSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			ParticleSystem.MainModule main = sharedSystem.main;
			main.loop = false;
			main.startLifetime = new ParticleSystem.MinMaxCurve(0.38f, 0.68f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.22f);
			main.playOnAwake = false;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.maxParticles = 320;
			main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.96f, 0.72f, 0.26f, 0.3f), new Color(0.72f, 0.45f, 0.12f, 0.2f));
			main.gravityModifier = -0.018f;
			ParticleSystem.EmissionModule emission = sharedSystem.emission;
			emission.rateOverTime = 0f;
			ParticleSystem.LimitVelocityOverLifetimeModule limitVelocityOverLifetime = sharedSystem.limitVelocityOverLifetime;
			limitVelocityOverLifetime.enabled = true;
			limitVelocityOverLifetime.limit = 0.16f;
			limitVelocityOverLifetime.dampen = 0.28f;
			ParticleSystem.NoiseModule noise = sharedSystem.noise;
			noise.enabled = true;
			noise.strength = 0.18f;
			noise.frequency = 0.38f;
			ParticleSystem.ColorOverLifetimeModule colorOverLifetime = sharedSystem.colorOverLifetime;
			colorOverLifetime.enabled = true;
			Gradient gradient = new Gradient();
			gradient.SetKeys(new GradientColorKey[2]
			{
				new GradientColorKey(new Color(1f, 0.76f, 0.3f), 0f),
				new GradientColorKey(new Color(0.76f, 0.49f, 0.16f), 1f)
			}, new GradientAlphaKey[4]
			{
				new GradientAlphaKey(0f, 0f),
				new GradientAlphaKey(0.52f, 0.12f),
				new GradientAlphaKey(0.24f, 0.62f),
				new GradientAlphaKey(0f, 1f)
			});
			colorOverLifetime.color = gradient;
			ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = sharedSystem.sizeOverLifetime;
			sizeOverLifetime.enabled = true;
			sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.45f, 1f, 1.38f));
			ParticleSystemRenderer component = gameObject.GetComponent<ParticleSystemRenderer>();
			component.renderMode = ParticleSystemRenderMode.Billboard;
			component.shadowCastingMode = ShadowCastingMode.Off;
			component.receiveShadows = false;
			component.sharedMaterial = CreatePuffMaterial();
			return sharedSystem;
		}

		private static Material CreatePuffMaterial()
		{
			puffTexture = new Texture2D(48, 48, TextureFormat.RGBA32, mipChain: false)
			{
				name = "Vacuum Dust Puff",
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.HideAndDontSave
			};
			Vector2 vector = Vector2.one * 24f;
			for (int i = 0; i < 48; i++)
			{
				for (int j = 0; j < 48; j++)
				{
					Vector2 vector2 = new Vector2((float)j + 0.5f, (float)i + 0.5f) - vector;
					float num = vector2.magnitude / 24f;
					float num2 = Mathf.Atan2(vector2.y, vector2.x);
					float num3 = 0.83f + Mathf.Sin(num2 * 5f) * 0.07f + Mathf.Sin(num2 * 8f + 1.2f) * 0.04f;
					float a = Mathf.Pow(Mathf.Clamp01(1f - num / num3), 1.55f);
					puffTexture.SetPixel(j, i, new Color(1f, 1f, 1f, a));
				}
			}
			puffTexture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			return new Material(Shader.Find("Sprites/Default"))
			{
				name = "Vacuum Dust Puff",
				mainTexture = puffTexture,
				hideFlags = HideFlags.HideAndDontSave
			};
		}
	}
}
