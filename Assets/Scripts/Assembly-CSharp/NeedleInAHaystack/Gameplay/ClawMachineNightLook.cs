using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class ClawMachineNightLook : MonoBehaviour
	{
		internal const float NightCabinet = 0.6f;

		internal const float NightGlass = 0.3f;

		private const string CabinetMaterial = "Hay Sign Cabinet";

		private const string GlassMaterial = "Clear Glass";

		private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

		private readonly List<(Renderer renderer, int index, Color day, float nightScale)> parts = new List<(Renderer, int, Color, float)>();

		private MaterialPropertyBlock block;

		private float applied = -1f;

		internal static float Scale(float nightScale, float night)
		{
			return Mathf.Lerp(1f, nightScale, Mathf.Clamp01(night));
		}

		private void Awake()
		{
			block = new MaterialPropertyBlock();
			Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				Material[] sharedMaterials = renderer.sharedMaterials;
				for (int j = 0; j < sharedMaterials.Length; j++)
				{
					Material material = sharedMaterials[j];
					if (!(material == null) && material.HasProperty(BaseColor))
					{
						float num = (material.name.StartsWith("Hay Sign Cabinet") ? 0.6f : (material.name.StartsWith("Clear Glass") ? 0.3f : 1f));
						if (num < 1f)
						{
							parts.Add((renderer, j, material.GetColor(BaseColor), num));
						}
					}
				}
			}
		}

		private void LateUpdate()
		{
			float currentNightAmount = ProceduralCampaignLevel.CurrentNightAmount;
			if (Mathf.Abs(currentNightAmount - applied) < 0.005f)
			{
				return;
			}
			applied = currentNightAmount;
			foreach (var (renderer, materialIndex, color, nightScale) in parts)
			{
				if (!(renderer == null))
				{
					float num = Scale(nightScale, currentNightAmount);
					renderer.GetPropertyBlock(block, materialIndex);
					block.SetColor(BaseColor, new Color(color.r * num, color.g * num, color.b * num, color.a));
					renderer.SetPropertyBlock(block, materialIndex);
				}
			}
		}
	}
}
