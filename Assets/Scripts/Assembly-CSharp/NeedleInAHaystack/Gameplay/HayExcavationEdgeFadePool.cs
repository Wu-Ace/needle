using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class HayExcavationEdgeFadePool : MonoBehaviour
	{
		private sealed class Slot
		{
			public Transform Transform;

			public MeshRenderer Renderer;

			public MaterialPropertyBlock Properties;

			public Vector3 BaseScale;

			public Color BaseColor;

			public int LogicalIndex;

			public float StartedAt;

			public bool Active;

			public HayStrandPose PendingPose;

			public bool PosePending;
		}

		private const int Capacity = 36;

		private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

		private static HayExcavationEdgeFadePool instance;

		private readonly Slot[] slots = new Slot[36];

		private Material sharedMaterial;

		private int cursor;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			instance = null;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void Prewarm()
		{
			if (Application.isPlaying && !(instance != null))
			{
				GameObject obj = new GameObject("Hay Excavation Edge Fade Pool");
				Object.DontDestroyOnLoad(obj);
				instance = obj.AddComponent<HayExcavationEdgeFadePool>();
				instance.Build();
			}
		}

		public static void Play(HayStrandPose pose)
		{
			if (instance == null || pose.Length <= 0f || pose.Width <= 0f)
			{
				return;
			}
			for (int i = 0; i < instance.slots.Length; i++)
			{
				Slot slot = instance.slots[i];
				if (slot != null && slot.Active && slot.LogicalIndex == pose.LogicalIndex)
				{
					return;
				}
			}
			Slot slot2 = instance.slots[instance.cursor];
			instance.cursor = (instance.cursor + 1) % instance.slots.Length;
			if (slot2 != null)
			{
				slot2.PendingPose = pose;
				slot2.PosePending = true;
				slot2.LogicalIndex = pose.LogicalIndex;
				slot2.StartedAt = Time.unscaledTime;
				slot2.Active = true;
			}
		}

		private void Build()
		{
			Shader shader = Shader.Find("Hidden/NeedleInAHaystack/Hay Excavation Fade");
			if (shader == null)
			{
				shader = Shader.Find("Universal Render Pipeline/Unlit");
			}
			if (!(shader == null))
			{
				sharedMaterial = new Material(shader)
				{
					name = "Hay Excavation Edge Fade (Runtime)",
					hideFlags = HideFlags.HideAndDontSave,
					enableInstancing = true
				};
				for (int i = 0; i < slots.Length; i++)
				{
					GameObject gameObject = new GameObject($"Excavation Edge {i + 1:00}");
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
						Properties = new MaterialPropertyBlock(),
						LogicalIndex = -1
					};
					gameObject.SetActive(value: false);
				}
			}
		}

		private void LateUpdate()
		{
			for (int i = 0; i < slots.Length; i++)
			{
				Slot slot = slots[i];
				if (slot != null && slot.Active)
				{
					if (slot.PosePending)
					{
						HayStrandPose pendingPose = slot.PendingPose;
						slot.Transform.SetPositionAndRotation(pendingPose.Midpoint, pendingPose.Rotation);
						slot.BaseScale = new Vector3(Mathf.Max(0.002f, pendingPose.Width * 2f), Mathf.Max(0.002f, pendingPose.Width * 2f), Mathf.Max(0.02f, pendingPose.Length));
						slot.BaseColor = pendingPose.Color;
						slot.BaseColor.a = 1f;
						slot.Transform.gameObject.SetActive(value: true);
						slot.PosePending = false;
					}
					float num = Time.unscaledTime - slot.StartedAt;
					Apply(slot, num);
					if (!(num < 0.11f))
					{
						slot.Active = false;
						slot.LogicalIndex = -1;
						slot.Transform.gameObject.SetActive(value: false);
					}
				}
			}
		}

		private static void Apply(Slot slot, float elapsed)
		{
			float num = (GameplayPresentationSettings.ReducedMotion ? 1f : HayExcavationPolishPolicy.ResolveEdgeScale(elapsed));
			slot.Transform.localScale = slot.BaseScale * num;
			Color baseColor = slot.BaseColor;
			baseColor.a *= HayExcavationPolishPolicy.ResolveEdgeOpacity(elapsed);
			slot.Renderer.GetPropertyBlock(slot.Properties);
			slot.Properties.SetColor(BaseColorId, baseColor);
			slot.Renderer.SetPropertyBlock(slot.Properties);
		}

		private void OnDestroy()
		{
			if (sharedMaterial != null)
			{
				Object.Destroy(sharedMaterial);
			}
		}
	}
}
