using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class HayPickupOutlineFadePool : MonoBehaviour
	{
		private sealed class Slot
		{
			public HayStrandHoverVisual Visual;

			public MeshRenderer[] Renderers;

			public MaterialPropertyBlock[] Properties;

			public Color[] BaseColors;

			public float StartedAt;

			public bool Active;
		}

		private const int Capacity = 12;

		private const float Duration = 0.1f;

		private static HayPickupOutlineFadePool instance;

		private readonly Slot[] slots = new Slot[12];

		private int cursor;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			instance = null;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void Prewarm()
		{
			if (!(instance != null))
			{
				GameObject obj = new GameObject("Hay Pickup Outline Fade Pool");
				Object.DontDestroyOnLoad(obj);
				instance = obj.AddComponent<HayPickupOutlineFadePool>();
				instance.Build();
			}
		}

		public static void Play(HayStrandPose strand)
		{
			if (!(instance == null))
			{
				Slot slot = instance.slots[instance.cursor];
				instance.cursor = (instance.cursor + 1) % 12;
				slot.Visual.Show(strand);
				slot.Visual.transform.localScale = Vector3.one;
				instance.ApplyOpacity(slot, 1f);
				slot.StartedAt = Time.unscaledTime;
				slot.Active = true;
			}
		}

		private void Build()
		{
			for (int i = 0; i < slots.Length; i++)
			{
				HayStrandHoverVisual hayStrandHoverVisual = HayStrandHoverVisual.Create(base.transform);
				hayStrandHoverVisual.name = $"Pickup Outline Fade {i + 1:00}";
				MeshRenderer[] componentsInChildren = hayStrandHoverVisual.GetComponentsInChildren<MeshRenderer>(includeInactive: true);
				MaterialPropertyBlock[] array = new MaterialPropertyBlock[componentsInChildren.Length];
				Color[] array2 = new Color[componentsInChildren.Length];
				for (int j = 0; j < componentsInChildren.Length; j++)
				{
					array[j] = new MaterialPropertyBlock();
					Material sharedMaterial = componentsInChildren[j].sharedMaterial;
					array2[j] = ((sharedMaterial != null && sharedMaterial.HasProperty("_BaseColor")) ? sharedMaterial.GetColor("_BaseColor") : Color.white);
				}
				slots[i] = new Slot
				{
					Visual = hayStrandHoverVisual,
					Renderers = componentsInChildren,
					Properties = array,
					BaseColors = array2
				};
			}
		}

		private void Update()
		{
			for (int i = 0; i < slots.Length; i++)
			{
				Slot slot = slots[i];
				if (slot != null && slot.Active)
				{
					float num = Mathf.Clamp01((Time.unscaledTime - slot.StartedAt) / 0.1f);
					slot.Visual.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.78f, num);
					ApplyOpacity(slot, 1f - num);
					if (!(num < 1f))
					{
						slot.Visual.Hide();
						slot.Active = false;
					}
				}
			}
		}

		private void ApplyOpacity(Slot slot, float opacity)
		{
			opacity = Mathf.Clamp01(opacity);
			for (int i = 0; i < slot.Renderers.Length; i++)
			{
				MeshRenderer meshRenderer = slot.Renderers[i];
				if (!(meshRenderer == null))
				{
					MaterialPropertyBlock materialPropertyBlock = slot.Properties[i];
					meshRenderer.GetPropertyBlock(materialPropertyBlock);
					Color value = slot.BaseColors[i];
					value.a *= opacity;
					materialPropertyBlock.SetColor("_BaseColor", value);
					materialPropertyBlock.SetColor("_Color", value);
					meshRenderer.SetPropertyBlock(materialPropertyBlock);
				}
			}
		}
	}
}
