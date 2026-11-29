using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class WildlifeDeathPresentation
	{
		internal readonly struct FadingMaterial
		{
			internal Material Material { get; }

			internal int ColorProperty { get; }

			internal Color BaseColor { get; }

			internal FadingMaterial(Material material, int colorProperty, Color baseColor)
			{
				Material = material;
				ColorProperty = colorProperty;
				BaseColor = baseColor;
			}
		}

		private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

		private static readonly int ColorId = Shader.PropertyToID("_Color");

		private static readonly int GltfBaseColorId = Shader.PropertyToID("baseColorFactor");

		internal static float ResolveFade01(float elapsedSeconds, float presentationSeconds, float fadeSeconds)
		{
			float num = Mathf.Max(0.1f, presentationSeconds);
			float num2 = Mathf.Clamp(fadeSeconds, 0.1f, num);
			float a = num - num2;
			return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, num, Mathf.Max(0f, elapsedSeconds)));
		}

		internal static void PrepareFadingMaterials(Renderer[] renderers, List<FadingMaterial> targets)
		{
			if (targets == null || targets.Count > 0 || renderers == null)
			{
				return;
			}
			foreach (Renderer renderer in renderers)
			{
				if (renderer == null)
				{
					continue;
				}
				Material[] sharedMaterials = renderer.sharedMaterials;
				Material[] array = new Material[sharedMaterials.Length];
				for (int j = 0; j < sharedMaterials.Length; j++)
				{
					Material material = sharedMaterials[j];
					if (!(material == null))
					{
						Material material2 = new Material(material)
						{
							name = material.name + " (Corpse Fade)",
							hideFlags = HideFlags.DontSave
						};
						ConfigureTransparent(material2);
						int num = ResolveColorProperty(material2);
						Color baseColor = ((num >= 0) ? material2.GetColor(num) : Color.white);
						array[j] = material2;
						targets.Add(new FadingMaterial(material2, num, baseColor));
					}
				}
				renderer.sharedMaterials = array;
				renderer.SetPropertyBlock(null);
			}
		}

		internal static void ApplyTintAndFade(List<FadingMaterial> targets, Color tint, float tintStrength, float fade01)
		{
			if (targets == null)
			{
				return;
			}
			float t = Mathf.Clamp01(tintStrength);
			float num = 1f - Mathf.Clamp01(fade01);
			for (int i = 0; i < targets.Count; i++)
			{
				FadingMaterial fadingMaterial = targets[i];
				if (!(fadingMaterial.Material == null) && fadingMaterial.ColorProperty >= 0)
				{
					Color value = Color.Lerp(fadingMaterial.BaseColor, tint, t);
					value.a = fadingMaterial.BaseColor.a * num;
					fadingMaterial.Material.SetColor(fadingMaterial.ColorProperty, value);
				}
			}
		}

		internal static void ReleaseFadingMaterials(List<FadingMaterial> targets)
		{
			if (targets == null)
			{
				return;
			}
			for (int i = 0; i < targets.Count; i++)
			{
				Material material = targets[i].Material;
				if (!(material == null))
				{
					if (Application.isPlaying)
					{
						Object.Destroy(material);
					}
					else
					{
						Object.DestroyImmediate(material);
					}
				}
			}
			targets.Clear();
		}

		private static int ResolveColorProperty(Material material)
		{
			if (material.HasProperty(BaseColorId))
			{
				return BaseColorId;
			}
			if (material.HasProperty(ColorId))
			{
				return ColorId;
			}
			if (material.HasProperty(GltfBaseColorId))
			{
				return GltfBaseColorId;
			}
			return -1;
		}

		private static void ConfigureTransparent(Material material)
		{
			SetFloatWhenPresent(material, "_Surface", 1f);
			SetFloatWhenPresent(material, "_BUILTIN_Surface", 1f);
			SetFloatWhenPresent(material, "_Blend", 0f);
			SetFloatWhenPresent(material, "_BUILTIN_Blend", 0f);
			SetFloatWhenPresent(material, "_SrcBlend", 5f);
			SetFloatWhenPresent(material, "_BUILTIN_SrcBlend", 5f);
			SetFloatWhenPresent(material, "_DstBlend", 10f);
			SetFloatWhenPresent(material, "_BUILTIN_DstBlend", 10f);
			SetFloatWhenPresent(material, "_SrcBlendAlpha", 1f);
			SetFloatWhenPresent(material, "_DstBlendAlpha", 10f);
			SetFloatWhenPresent(material, "_ZWrite", 0f);
			material.SetOverrideTag("RenderType", "Transparent");
			material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			material.DisableKeyword("_SURFACE_TYPE_OPAQUE");
			material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
			material.renderQueue = 3000;
		}

		private static void SetFloatWhenPresent(Material material, string property, float value)
		{
			if (material.HasProperty(property))
			{
				material.SetFloat(property, value);
			}
		}
	}
}
