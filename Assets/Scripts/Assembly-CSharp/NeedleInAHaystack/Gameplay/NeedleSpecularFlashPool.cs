using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class NeedleSpecularFlashPool : MonoBehaviour
	{
		private sealed class Slot
		{
			public Transform Transform;

			public MeshRenderer Renderer;

			public MaterialPropertyBlock Properties;

			public float StartedAt;

			public bool Active;
		}

		private const int Capacity = 3;

		private const float DurationSeconds = 0.24f;

		private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

		private static NeedleSpecularFlashPool instance;

		private readonly Slot[] slots = new Slot[3];

		private Material sharedMaterial;

		private int cursor;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			instance = null;
		}

		public static void Play(Vector3 position, Vector3 outwardNormal)
		{
			NeedleSpecularFlashPool needleSpecularFlashPool = Ensure();
			if (!(needleSpecularFlashPool == null))
			{
				Slot slot = needleSpecularFlashPool.slots[needleSpecularFlashPool.cursor];
				needleSpecularFlashPool.cursor = (needleSpecularFlashPool.cursor + 1) % needleSpecularFlashPool.slots.Length;
				if (slot != null)
				{
					Vector3 vector = ((outwardNormal.sqrMagnitude > 0.001f) ? outwardNormal.normalized : Vector3.up);
					slot.Transform.SetPositionAndRotation(position + vector * 0.012f, Quaternion.LookRotation(vector, (Mathf.Abs(Vector3.Dot(vector, Vector3.up)) > 0.96f) ? Vector3.right : Vector3.up));
					slot.Transform.localScale = new Vector3(0.012f, 0.012f, 0.46f);
					slot.StartedAt = Time.unscaledTime;
					slot.Active = true;
					slot.Transform.gameObject.SetActive(value: true);
				}
			}
		}

		private static NeedleSpecularFlashPool Ensure()
		{
			if (instance != null)
			{
				return instance;
			}
			if (!Application.isPlaying)
			{
				return null;
			}
			GameObject obj = new GameObject("Needle Specular Flash Pool");
			UnityEngine.Object.DontDestroyOnLoad(obj);
			instance = obj.AddComponent<NeedleSpecularFlashPool>();
			instance.Build();
			return instance;
		}

		private void Build()
		{
			Shader shader = Shader.Find("Hidden/NeedleInAHaystack/Hay Excavation Fade");
			if (!(shader == null))
			{
				sharedMaterial = new Material(shader)
				{
					name = "Needle Specular Flash (Runtime)",
					hideFlags = HideFlags.HideAndDontSave,
					enableInstancing = true
				};
				for (int i = 0; i < slots.Length; i++)
				{
					GameObject gameObject = new GameObject($"Needle Flash {i + 1}");
					gameObject.transform.SetParent(base.transform, worldPositionStays: false);
					gameObject.AddComponent<MeshFilter>().sharedMesh = HayStrandVisualResources.UnitStraw;
					MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
					meshRenderer.sharedMaterial = sharedMaterial;
					meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
					meshRenderer.receiveShadows = false;
					meshRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
					slots[i] = new Slot
					{
						Transform = gameObject.transform,
						Renderer = meshRenderer,
						Properties = new MaterialPropertyBlock()
					};
					gameObject.SetActive(value: false);
				}
			}
		}

		private void Update()
		{
			for (int i = 0; i < slots.Length; i++)
			{
				Slot slot = slots[i];
				if (slot != null && slot.Active)
				{
					float num = Mathf.Clamp01((Time.unscaledTime - slot.StartedAt) / 0.24f);
					float num2 = Mathf.Sin(num * MathF.PI);
					if (!GameplayPresentationSettings.ReducedMotion)
					{
						slot.Transform.localScale = new Vector3(0.012f * Mathf.Lerp(0.35f, 1f, num2), 0.012f * Mathf.Lerp(0.35f, 1f, num2), 0.46f * Mathf.Lerp(0.55f, 1.1f, num2));
					}
					Color value = new Color(1f, 0.96f, 0.73f, num2 * 0.76f);
					slot.Renderer.GetPropertyBlock(slot.Properties);
					slot.Properties.SetColor(BaseColorId, value);
					slot.Renderer.SetPropertyBlock(slot.Properties);
					if (!(num < 1f))
					{
						slot.Active = false;
						slot.Transform.gameObject.SetActive(value: false);
					}
				}
			}
		}

		private void OnDestroy()
		{
			if (sharedMaterial != null)
			{
				UnityEngine.Object.Destroy(sharedMaterial);
			}
		}
	}
}
