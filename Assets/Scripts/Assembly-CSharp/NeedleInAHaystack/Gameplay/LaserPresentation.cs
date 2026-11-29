using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	[DefaultExecutionOrder(200)]
	public sealed class LaserPresentation : MonoBehaviour
	{
		private Transform muzzle;

		private PhysicsPlayerController player;

		private bool firing;

		private LineRenderer halo;

		private LineRenderer beam;

		private LineRenderer core;

		private Material haloGlow;

		private Material beamGlow;

		private Material coreGlow;

		private Light impactLight;

		private AudioSource loop;

		private AudioClip startBurst;

		private float nextSpark;

		public static GameObject CreateVisual()
		{
			if (!FullGameToolPolicy.Allows(HayTool.Laser))
			{
				return null;
			}
			GameObject gameObject = global::RecoveryArt.LoadModel("FullGameTools/Laser Visual");
			if (gameObject == null)
			{
				return null;
			}
			GameObject obj = Object.Instantiate(gameObject);
			obj.AddComponent<LaserPresentation>();
			return obj;
		}

		public void Configure(PhysicsPlayerController owner, bool active)
		{
			player = owner;
			firing = active;
			if (beam == null)
			{
				EnsureEffects();
				Stop();
			}
		}

		internal static Vector3 ResolveMuzzle(Transform model, Vector3 aimDirection)
		{
			Transform transform = model.Find("Laser muzzle");
			if (!(transform != null))
			{
				return model.position;
			}
			return transform.position;
		}

		internal static float ResolveDiameter(Transform marker)
		{
			return Mathf.Max(marker.TransformVector(Vector3.right).magnitude, marker.TransformVector(Vector3.up).magnitude);
		}

		private Material CreateGlow(Material authored, Color hdr)
		{
			Material material = new Material(authored);
			material.SetColor("_BaseColor", hdr);
			material.SetFloat("_Surface", 1f);
			material.SetInt("_SrcBlend", 5);
			material.SetInt("_DstBlend", 1);
			material.SetInt("_ZWrite", 0);
			material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			material.renderQueue = 3005;
			return material;
		}

		private void EnsureEffects()
		{
			if (beam != null)
			{
				return;
			}
			muzzle = base.transform.Find("Laser muzzle");
			Material material = global::RecoveryArt.LoadMaterial("FullGameTools/Laser Beam");
			if (material == null)
			{
				Debug.LogError("Missing laser beam material", this);
				return;
			}
			haloGlow = CreateGlow(material, new Color(2.2f, 0.05f, 0.03f, 0.45f));
			beamGlow = CreateGlow(material, new Color(9f, 0.25f, 0.12f, 1f));
			coreGlow = CreateGlow(material, new Color(12f, 6f, 4.5f, 1f));
			halo = Line("Laser glow halo", 0.34f, haloGlow);
			beam = Line("Heavy laser beam", 0.12f, beamGlow);
			core = Line("Laser bright core", 0.05f, coreGlow);
			GameObject gameObject = new GameObject("Laser impact light");
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			impactLight = gameObject.AddComponent<Light>();
			impactLight.type = LightType.Point;
			impactLight.color = new Color(1f, 0.22f, 0.12f);
			impactLight.range = 3.5f;
			impactLight.intensity = 0f;
			impactLight.shadows = LightShadows.None;
			loop = base.gameObject.AddComponent<AudioSource>();
			GameplaySfxPlayback.ConfigureSpatialLoopSource(loop, 2f, 35f);
			loop.clip = global::RecoveryAudio.Resolve(Resources.Load<AudioClip>("FullGameTools/Audio/Laser/Laser"));
			if (loop.clip != null)
			{
				loop.clip.LoadAudioData();
			}
			startBurst = Resources.Load<AudioClip>("FullGameTools/Audio/Laser/LaserStart");
			if (startBurst != null)
			{
				startBurst.LoadAudioData();
			}
			LineRenderer Line(string name, float width, Material sharedMaterial)
			{
				GameObject obj = new GameObject(name);
				obj.transform.SetParent(base.transform, worldPositionStays: false);
				LineRenderer lineRenderer = obj.AddComponent<LineRenderer>();
				lineRenderer.sharedMaterial = sharedMaterial;
				lineRenderer.useWorldSpace = true;
				lineRenderer.positionCount = 2;
				lineRenderer.widthMultiplier = width;
				lineRenderer.numCapVertices = 0;
				Color startColor = (lineRenderer.endColor = Color.white);
				lineRenderer.startColor = startColor;
				lineRenderer.shadowCastingMode = ShadowCastingMode.Off;
				lineRenderer.receiveShadows = false;
				return lineRenderer;
			}
		}

		private void LateUpdate()
		{
			if (player != null && player.IsOwner)
			{
				firing = HaystackDirector.ForClient(player.OwnerClientId, server: false)?.OwnerLaserFiring(player.OwnerClientId) ?? false;
			}
			if (!firing || player == null || !player.IsSpawned || player.IsCollapsed || player.IsExternallyDriven)
			{
				Stop();
				return;
			}
			EnsureEffects();
			if (beam == null)
			{
				return;
			}
			Ray ray = new Ray((player.IsOwner && player.ViewCamera != null) ? player.ViewCamera.transform.position : player.ServerEyePosition, (player.IsOwner && player.ViewCamera != null) ? player.ViewCamera.transform.forward : (Quaternion.Euler(player.ReplicatedViewPitch, player.ReplicatedViewYaw, 0f) * Vector3.forward));
			bool flag = ToolRaycast.FirstSolidHit(ray, 60f, player.transform, out var hit);
			float num = (flag ? hit.distance : 60f);
			Vector3 point = ray.GetPoint(num);
			Vector3 vector = ((muzzle != null) ? muzzle.position : base.transform.position);
			Vector3 start = ((Vector3.Dot(vector - ray.origin, ray.direction) < num) ? vector : point);
			float num2 = 1f + 0.12f * (Mathf.PerlinNoise(Time.time * 24f, 0f) - 0.5f);
			Draw(halo, start, point);
			Draw(beam, start, point);
			Draw(core, start, point);
			float num3 = ((muzzle != null) ? ResolveDiameter(muzzle) : 0.1f);
			halo.widthMultiplier = num3 * 1.15f;
			beam.widthMultiplier = num3;
			core.widthMultiplier = num3 * 0.4f;
			impactLight.enabled = flag;
			if (flag)
			{
				impactLight.transform.position = point - ray.direction * 0.15f;
				impactLight.intensity = 7f * num2;
				if (Time.time >= nextSpark)
				{
					nextSpark = Time.time + 0.06f;
					GameplayVfxRouter.Play(GameplayVfxEvent.FuseSparks, point, hit.normal);
				}
			}
			GameplaySfxPlayback.ApplyLoopVolume(loop, 0.65f);
			if (!loop.isPlaying && loop.clip != null)
			{
				loop.Play();
				if (startBurst != null)
				{
					loop.PlayOneShot(global::RecoveryAudio.Resolve(startBurst));
				}
			}
			if (player.IsOwner)
			{
				GameplayCameraShake.Sustain(GetInstanceID(), ray.origin, 3f, 0.55f);
			}
		}

		private static void Draw(LineRenderer line, Vector3 start, Vector3 end)
		{
			line.enabled = true;
			line.SetPosition(0, start);
			line.SetPosition(1, end);
		}

		private void Stop()
		{
			if (halo != null)
			{
				halo.enabled = false;
			}
			if (beam != null)
			{
				beam.enabled = false;
			}
			if (core != null)
			{
				core.enabled = false;
			}
			if (impactLight != null)
			{
				impactLight.enabled = false;
			}
			if (loop != null && loop.isPlaying)
			{
				loop.Stop();
			}
		}

		private void OnDisable()
		{
			firing = false;
			Stop();
		}

		private void OnDestroy()
		{
			if (haloGlow != null)
			{
				Object.Destroy(haloGlow);
			}
			if (beamGlow != null)
			{
				Object.Destroy(beamGlow);
			}
			if (coreGlow != null)
			{
				Object.Destroy(coreGlow);
			}
		}
	}
}
