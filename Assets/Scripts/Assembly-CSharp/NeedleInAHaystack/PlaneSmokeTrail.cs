using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	public static class PlaneSmokeTrail
	{
		private static ParticleSystem system;

		private static Transform emitterRoot;

		private static Mesh smokeBlobMesh;

		private static Material smokeMaterial;

		private static ParticleSystem.MinMaxCurve authoredSize;

		private static ParticleSystem.MinMaxCurve authoredDistanceRate;

		private static float authoredRadius;

		private static float configuredVisualScale = -1f;

		private static float configuredTrailScale = -1f;

		public static void SetEmitting(Transform planeVisual, bool active, float trailScale = 1f)
		{
			if (planeVisual == null || (!active && system == null))
			{
				return;
			}
			ParticleSystem particleSystem = EnsureSystem(planeVisual);
			if (!(particleSystem == null))
			{
				if (active)
				{
					float num = ResolveRepresentativeScale(planeVisual);
					ConfigureForVisualScale(particleSystem, num, trailScale);
					emitterRoot.position = planeVisual.position - planeVisual.forward * (2.4f * num) + Vector3.down * (0.4f * num);
				}
				ParticleSystem.EmissionModule emission = particleSystem.emission;
				if (emission.enabled != active)
				{
					emission.enabled = active;
				}
			}
		}

		private static ParticleSystem EnsureSystem(Transform planeVisual)
		{
			if (system != null && emitterRoot != null)
			{
				return system;
			}
			if (!Application.isPlaying)
			{
				return null;
			}
			Transform parent = ((planeVisual.parent != null) ? planeVisual.parent : planeVisual);
			ParticleSystem particleSystem = Resources.Load<ParticleSystem>("VFX/Special/PlaneSmokeTrail");
			system = ((particleSystem != null) ? UnityEngine.Object.Instantiate(particleSystem, parent, worldPositionStays: false) : CreateDefaultSystem(parent));
			emitterRoot = system.transform;
			authoredSize = system.main.startSize;
			authoredRadius = system.shape.radius;
			authoredDistanceRate = system.emission.rateOverDistance;
			configuredVisualScale = (configuredTrailScale = -1f);
			return system;
		}

		private static ParticleSystem CreateDefaultSystem(Transform parent)
		{
			GameObject gameObject = new GameObject("Supply Plane Smoke");
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			emitterRoot = gameObject.transform;
			system = gameObject.AddComponent<ParticleSystem>();
			configuredVisualScale = -1f;
			configuredTrailScale = -1f;
			ParticleSystem.MainModule main = system.main;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.playOnAwake = true;
			main.loop = true;
			main.maxParticles = 768;
			main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 4.4f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.42f);
			main.startSize = new ParticleSystem.MinMaxCurve(1.25f, 2.15f);
			main.startRotation3D = true;
			main.startRotationX = new ParticleSystem.MinMaxCurve(0f, MathF.PI * 2f);
			main.startRotationY = new ParticleSystem.MinMaxCurve(0f, MathF.PI * 2f);
			main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, MathF.PI * 2f);
			main.startColor = Color.white;
			main.gravityModifier = -0.012f;
			ParticleSystem.EmissionModule emission = system.emission;
			emission.rateOverTime = 0f;
			emission.rateOverDistance = 2.4f;
			emission.enabled = false;
			ParticleSystem.ShapeModule shape = system.shape;
			shape.enabled = true;
			shape.shapeType = ParticleSystemShapeType.Sphere;
			shape.radius = 0.58f;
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
				new GradientAlphaKey(0.94f, 0.08f),
				new GradientAlphaKey(0.9f, 0.62f),
				new GradientAlphaKey(0f, 1f)
			});
			colorOverLifetime.color = gradient;
			ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = system.sizeOverLifetime;
			sizeOverLifetime.enabled = true;
			sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.62f, 1f, 2.25f));
			ParticleSystem.RotationOverLifetimeModule rotationOverLifetime = system.rotationOverLifetime;
			rotationOverLifetime.enabled = true;
			rotationOverLifetime.separateAxes = true;
			rotationOverLifetime.x = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);
			rotationOverLifetime.y = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);
			rotationOverLifetime.z = new ParticleSystem.MinMaxCurve(-0.16f, 0.16f);
			ParticleSystem.NoiseModule noise = system.noise;
			noise.enabled = true;
			noise.strength = new ParticleSystem.MinMaxCurve(0.18f);
			noise.frequency = 0.24f;
			noise.scrollSpeed = 0.22f;
			noise.damping = true;
			ParticleSystemRenderer component = gameObject.GetComponent<ParticleSystemRenderer>();
			component.renderMode = ParticleSystemRenderMode.Mesh;
			component.mesh = BuildSmokeBlobMesh();
			component.alignment = ParticleSystemRenderSpace.World;
			component.shadowCastingMode = ShadowCastingMode.Off;
			component.receiveShadows = false;
			component.material = CreateSmokeMaterial();
			return system;
		}

		private static float ResolveRepresentativeScale(Transform planeVisual)
		{
			Vector3 lossyScale = planeVisual.lossyScale;
			return Mathf.Clamp(Mathf.Max(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z)), 0.2f, 2f);
		}

		private static void ConfigureForVisualScale(ParticleSystem trail, float visualScale, float trailScale)
		{
			trailScale = Mathf.Clamp(trailScale, 0.5f, 3f);
			if (!(trail == null) && (!(Mathf.Abs(configuredVisualScale - visualScale) < 0.01f) || !(Mathf.Abs(configuredTrailScale - trailScale) < 0.01f)))
			{
				configuredVisualScale = visualScale;
				configuredTrailScale = trailScale;
				ParticleSystem.MainModule main = trail.main;
				ParticleSystem.MinMaxCurve startSize = authoredSize;
				startSize.curveMultiplier *= visualScale * trailScale;
				main.startSize = startSize;
				ParticleSystem.ShapeModule shape = trail.shape;
				shape.radius = authoredRadius * visualScale * Mathf.Sqrt(trailScale);
				ParticleSystem.EmissionModule emission = trail.emission;
				ParticleSystem.MinMaxCurve rateOverDistance = authoredDistanceRate;
				rateOverDistance.curveMultiplier *= Mathf.Sqrt(trailScale);
				emission.rateOverDistance = rateOverDistance;
			}
		}

		private static Mesh BuildSmokeBlobMesh()
		{
			if (smokeBlobMesh != null)
			{
				return smokeBlobMesh;
			}
			GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
			gameObject.SetActive(value: false);
			Mesh mesh = UnityEngine.Object.Instantiate(gameObject.GetComponent<MeshFilter>().sharedMesh);
			mesh.name = "Supply Plane Low Poly Smoke Blob";
			mesh.hideFlags = HideFlags.HideAndDontSave;
			if (Application.isPlaying)
			{
				UnityEngine.Object.Destroy(gameObject);
			}
			else
			{
				UnityEngine.Object.DestroyImmediate(gameObject);
			}
			Vector3[] vertices = mesh.vertices;
			for (int i = 0; i < vertices.Length; i++)
			{
				Vector3 normalized = vertices[i].normalized;
				float num = 0.15f * Mathf.Sin(normalized.x * 3.4f + 0.9f) + 0.12f * Mathf.Sin(normalized.y * 4.1f + 2.2f) + 0.1f * Mathf.Sin(normalized.z * 5.3f + 4.4f) + 0.07f * Mathf.Sin((normalized.x + normalized.y) * 6.2f + 1.3f);
				vertices[i] = normalized * (0.5f + num * 0.5f);
			}
			mesh.vertices = vertices;
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			smokeBlobMesh = mesh;
			return smokeBlobMesh;
		}

		private static Material CreateSmokeMaterial()
		{
			if (smokeMaterial != null)
			{
				return smokeMaterial;
			}
			Shader shader = Shader.Find("Needle in a Haystack/Toon Smoke");
			if (shader == null)
			{
				shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
			}
			if (shader == null)
			{
				shader = Shader.Find("Particles/Standard Unlit");
			}
			smokeMaterial = new Material(shader)
			{
				name = "Supply Plane Toon Smoke",
				hideFlags = HideFlags.HideAndDontSave
			};
			if (smokeMaterial.HasProperty("_ShadeShadow"))
			{
				smokeMaterial.SetColor("_ShadeShadow", Color.white);
			}
			if (smokeMaterial.HasProperty("_ShadeMid"))
			{
				smokeMaterial.SetColor("_ShadeMid", Color.white);
			}
			if (smokeMaterial.HasProperty("_ShadeLit"))
			{
				smokeMaterial.SetColor("_ShadeLit", Color.white);
			}
			if (smokeMaterial.HasProperty("_RimDarken"))
			{
				smokeMaterial.SetFloat("_RimDarken", 0f);
			}
			return smokeMaterial;
		}
	}
}
