using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class JetpackPresentation : MonoBehaviour
	{
		private bool thrust;

		private bool firstPerson;

		private MeshFilter meshFilter;

		private Mesh fullMesh;

		private Renderer[] bodyRenderers;

		private bool hiddenForOwner;

		internal const string BodyMesh = "FullGameTools/Jetpack TP handles 0";

		internal const string FirstPersonMesh = "FullGameTools/Jetpack FP handles 0";

		private AudioSource loop;

		private float loopGain;

		private ParticleSystem[] jets;

		private Material flame;

		private Texture2D flameTexture;

		public void SetOwnerFirstPersonVisibility(bool hidden)
		{
			hiddenForOwner = hidden;
			Renderer[] componentsInChildren;
			if (bodyRenderers == null)
			{
				componentsInChildren = GetComponentsInChildren<MeshRenderer>(includeInactive: true);
				bodyRenderers = componentsInChildren;
			}
			componentsInChildren = bodyRenderers;
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].shadowCastingMode = ((!hidden) ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly);
			}
			if (jets != null)
			{
				ParticleSystem[] array = jets;
				for (int i = 0; i < array.Length; i++)
				{
					array[i].GetComponent<ParticleSystemRenderer>().forceRenderingOff = hidden;
				}
			}
		}

		public static void ApplyFirstPersonMesh(GameObject model)
		{
			MeshFilter componentInChildren = model.GetComponentInChildren<MeshFilter>(includeInactive: true);
			Mesh mesh = Resources.Load<Mesh>("FullGameTools/Jetpack FP handles 0");
			if (componentInChildren != null && mesh != null)
			{
				componentInChildren.sharedMesh = mesh;
			}
		}

		private static void ApplyBodyMesh(GameObject model)
		{
			MeshFilter componentInChildren = model.GetComponentInChildren<MeshFilter>(includeInactive: true);
			Mesh mesh = Resources.Load<Mesh>("FullGameTools/Jetpack TP handles 0");
			if (componentInChildren != null && mesh != null)
			{
				componentInChildren.sharedMesh = mesh;
			}
		}

		public void SetFirstPerson(bool value)
		{
			if (meshFilter == null)
			{
				meshFilter = GetComponentInChildren<MeshFilter>(includeInactive: true);
				if (meshFilter != null)
				{
					fullMesh = meshFilter.sharedMesh;
				}
			}
			if (firstPerson == value)
			{
				return;
			}
			firstPerson = value;
			if (value)
			{
				ApplyFirstPersonMesh(base.gameObject);
			}
			else if (meshFilter != null)
			{
				meshFilter.sharedMesh = fullMesh;
			}
			if (value && jets != null)
			{
				ParticleSystem[] array = jets;
				for (int i = 0; i < array.Length; i++)
				{
					array[i].Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
				}
			}
		}

		internal static float AdvanceLoopGain(float gain, bool active, float deltaTime)
		{
			return Mathf.MoveTowards(gain, active ? 1f : 0f, Mathf.Max(0f, deltaTime) / (active ? 0.08f : 0.12f));
		}

		public static GameObject CreateVisual()
		{
			if (!FullGameToolPolicy.Allows(HayTool.Jetpack))
			{
				return null;
			}
			GameObject gameObject = global::RecoveryArt.LoadModel("FullGameTools/Jetpack Visual");
			if (gameObject == null)
			{
				return null;
			}
			GameObject obj = Object.Instantiate(gameObject);
			ApplyBodyMesh(obj);
			obj.AddComponent<JetpackPresentation>();
			return obj;
		}

		public void SetThrust(bool value)
		{
			thrust = value;
		}

		private void EnsureEffects()
		{
			if (loop != null)
			{
				return;
			}
			loop = base.gameObject.AddComponent<AudioSource>();
			GameplaySfxPlayback.ConfigureSpatialLoopSource(loop, 2f, 24f);
			loop.clip = global::RecoveryAudio.Resolve(Resources.Load<AudioClip>("FullGameTools/Audio/JetpackLoop/JetpackLoop"));
			flame = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
			flame.SetColor("_BaseColor", Color.white);
			flameTexture = new Texture2D(32, 32, TextureFormat.RGBA32, mipChain: false)
			{
				name = "Jet exhaust soft edge",
				wrapMode = TextureWrapMode.Clamp
			};
			Color[] array = new Color[1024];
			for (int i = 0; i < 32; i++)
			{
				for (int j = 0; j < 32; j++)
				{
					float magnitude = new Vector2(((float)j - 15.5f) / 15.5f, ((float)i - 15.5f) / 15.5f).magnitude;
					array[i * 32 + j] = new Color(1f, 0.55f, 0.1f, Mathf.Pow(Mathf.Clamp01(1f - magnitude), 2f));
				}
			}
			flameTexture.SetPixels(array);
			flameTexture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			flame.SetTexture("_BaseMap", flameTexture);
			flame.SetFloat("_Surface", 1f);
			flame.SetInt("_SrcBlend", 5);
			flame.SetInt("_DstBlend", 1);
			flame.SetInt("_ZWrite", 0);
			flame.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			flame.renderQueue = 3000;
			jets = new ParticleSystem[2];
			for (int k = 0; k < 2; k++)
			{
				GameObject obj = new GameObject("Jet exhaust " + k);
				obj.transform.SetParent(base.transform, worldPositionStays: false);
				obj.transform.localPosition = new Vector3((k == 0) ? (-0.33f) : 0.33f, 0.03f, 0f);
				obj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
				ParticleSystem particleSystem = obj.AddComponent<ParticleSystem>();
				particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
				ParticleSystem.MainModule main = particleSystem.main;
				main.playOnAwake = false;
				main.loop = true;
				main.duration = 1f;
				main.startLifetime = 0.2f;
				main.startSpeed = 3.5f;
				main.startSize = 0.22f;
				main.maxParticles = 48;
				main.simulationSpace = ParticleSystemSimulationSpace.Local;
				ParticleSystem.EmissionModule emission = particleSystem.emission;
				emission.rateOverTime = 80f;
				ParticleSystem.ShapeModule shape = particleSystem.shape;
				shape.shapeType = ParticleSystemShapeType.Cone;
				shape.angle = 8f;
				shape.radius = 0.05f;
				Gradient gradient = new Gradient();
				gradient.SetKeys(new GradientColorKey[2]
				{
					new GradientColorKey(new Color(3f, 1.8f, 0.3f), 0f),
					new GradientColorKey(new Color(1f, 0.08f, 0f), 1f)
				}, new GradientAlphaKey[2]
				{
					new GradientAlphaKey(0.9f, 0f),
					new GradientAlphaKey(0f, 1f)
				});
				ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particleSystem.colorOverLifetime;
				colorOverLifetime.enabled = true;
				colorOverLifetime.color = gradient;
				ParticleSystemRenderer component = particleSystem.GetComponent<ParticleSystemRenderer>();
				component.sharedMaterial = flame;
				component.shadowCastingMode = ShadowCastingMode.Off;
				jets[k] = particleSystem;
			}
			SetOwnerFirstPersonVisibility(hiddenForOwner);
		}

		private void Update()
		{
			if (thrust)
			{
				EnsureEffects();
			}
			loopGain = AdvanceLoopGain(loopGain, thrust, Time.deltaTime);
			if (loop != null)
			{
				GameplaySfxPlayback.ApplyLoopVolume(loop, 0.65f * loopGain);
				if (loopGain > 0f && !loop.isPlaying && loop.clip != null)
				{
					loop.Play();
				}
				else if (loopGain <= 0f && loop.isPlaying)
				{
					loop.Stop();
				}
			}
			if (jets == null)
			{
				return;
			}
			ParticleSystem[] array = jets;
			foreach (ParticleSystem particleSystem in array)
			{
				if (thrust && !firstPerson)
				{
					if (!particleSystem.isPlaying)
					{
						particleSystem.Play();
					}
				}
				else if (particleSystem.isPlaying)
				{
					particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmitting);
				}
			}
		}

		private void Stop()
		{
			if (loop != null && loop.isPlaying)
			{
				loop.Stop();
			}
			if (jets == null)
			{
				return;
			}
			ParticleSystem[] array = jets;
			foreach (ParticleSystem particleSystem in array)
			{
				if (particleSystem.isPlaying)
				{
					particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmitting);
				}
			}
		}

		private void OnDisable()
		{
			thrust = false;
			loopGain = 0f;
			Stop();
		}

		private void OnDestroy()
		{
			if (flame != null)
			{
				Object.Destroy(flame);
			}
			if (flameTexture != null)
			{
				Object.Destroy(flameTexture);
			}
		}
	}
}
