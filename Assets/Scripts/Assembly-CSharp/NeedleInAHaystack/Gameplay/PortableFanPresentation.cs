using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class PortableFanPresentation : MonoBehaviour
	{
		private AudioSource loop;

		private bool running;

		private Transform blades;

		private float speed;

		private LineRenderer wind;

		private Material windMaterial;

		private readonly Vector3[] windPoints = new Vector3[72];

		private void Awake()
		{
			blades = base.transform.Find("Fan Blades");
		}

		public static GameObject CreateVisual()
		{
			if (!FullGameToolPolicy.Allows(HayTool.Fan))
			{
				return null;
			}
			GameObject gameObject = global::RecoveryArt.LoadModel("FullGameTools/Fan Visual");
			if (gameObject == null)
			{
				return null;
			}
			GameObject obj = UnityEngine.Object.Instantiate(gameObject);
			obj.AddComponent<PortableFanPresentation>();
			return obj;
		}

		public void SetRunning(bool value)
		{
			running = value;
		}

		private void Update()
		{
			UpdateWind();
			speed = Mathf.MoveTowards(speed, running ? 1300f : 0f, 1800f * Time.deltaTime);
			if (blades != null)
			{
				blades.Rotate(Vector3.forward, speed * Time.deltaTime, Space.Self);
			}
			if (loop == null && running)
			{
				loop = base.gameObject.AddComponent<AudioSource>();
				GameplaySfxPlayback.ConfigureSpatialLoopSource(loop, 1f, 16f);
				loop.clip = global::RecoveryAudio.Resolve(Resources.Load<AudioClip>("FullGameTools/Audio/FanLoop/FanLoop"));
			}
			if (!(loop == null))
			{
				GameplaySfxPlayback.ApplyLoopVolume(loop, 0.55f);
				if (running && !loop.isPlaying && loop.clip != null)
				{
					loop.Play();
				}
				else if (!running && loop.isPlaying)
				{
					loop.Stop();
				}
			}
		}

		private void UpdateWind()
		{
			if (!running)
			{
				if (wind != null)
				{
					wind.enabled = false;
				}
				return;
			}
			if (wind == null)
			{
				Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
				if (shader == null)
				{
					return;
				}
				windMaterial = new Material(shader);
				windMaterial.SetFloat("_Surface", 1f);
				windMaterial.SetFloat("_SrcBlend", 5f);
				windMaterial.SetFloat("_DstBlend", 10f);
				windMaterial.SetFloat("_ZWrite", 0f);
				windMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
				windMaterial.renderQueue = 3000;
				GameObject gameObject = new GameObject("Fan wind spiral");
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				wind = gameObject.AddComponent<LineRenderer>();
				wind.sharedMaterial = windMaterial;
				wind.useWorldSpace = true;
				wind.positionCount = windPoints.Length;
				wind.widthMultiplier = 0.025f;
				wind.startColor = new Color(0.85f, 0.95f, 1f, 0.28f);
				wind.endColor = new Color(0.85f, 0.95f, 1f, 0f);
				wind.shadowCastingMode = ShadowCastingMode.Off;
				wind.receiveShadows = false;
			}
			PhysicsPlayerController componentInParent = GetComponentInParent<PhysicsPlayerController>();
			Vector3 vector = ((blades != null) ? blades.forward : base.transform.forward);
			if (componentInParent != null && componentInParent.IsOwner && componentInParent.ViewCamera != null && base.gameObject.layer == LayerMask.NameToLayer("OwnerViewmodel"))
			{
				vector = componentInParent.ViewCamera.transform.forward;
			}
			Vector3 vector2 = ((blades != null) ? blades.position : base.transform.position);
			Vector3 vector3 = Vector3.Cross(Vector3.up, vector).normalized;
			if (vector3.sqrMagnitude < 0.01f)
			{
				vector3 = Vector3.right;
			}
			Vector3 normalized = Vector3.Cross(vector, vector3).normalized;
			for (int i = 0; i < windPoints.Length; i++)
			{
				float num = (float)i / (float)(windPoints.Length - 1);
				float f = num * MathF.PI * 8f - Time.time * 12f;
				float num2 = 0.12f + num * 0.7f;
				windPoints[i] = vector2 + vector * (num * 4f) + (vector3 * Mathf.Cos(f) + normalized * Mathf.Sin(f)) * num2;
			}
			wind.SetPositions(windPoints);
			wind.enabled = true;
		}

		private void OnDisable()
		{
			running = false;
			if (loop != null)
			{
				loop.Stop();
			}
			if (wind != null)
			{
				wind.enabled = false;
			}
		}

		private void OnDestroy()
		{
			if (windMaterial != null)
			{
				UnityEngine.Object.Destroy(windMaterial);
			}
		}
	}
}
