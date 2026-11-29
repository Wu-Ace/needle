using UnityEngine;

namespace NeedleInAHaystack
{
	public static class ToonWaterMaterialFactory
	{
		public const string ShaderName = "Needle in a Haystack/Toon Water";

		public const string DefaultMaterialResourcePath = "Water/ToonWater_Default";

		private static readonly Color DefaultShallow = new Color(0.035f, 0.24f, 0.3f, 1f);

		private static readonly Color DefaultDeep = new Color(0.012f, 0.085f, 0.13f, 1f);

		public static Material CreateRuntimeMaterial(string materialName, bool useAuthoredMeshShoreline = false)
		{
			Material material = global::RecoveryArt.LoadMaterial("Water/ToonWater_Default");
			Shader shader = ((material != null) ? material.shader : Shader.Find("Needle in a Haystack/Toon Water"));
			if (material == null)
			{
				Debug.LogError("[ToonWaterMaterialFactory] Missing required Resources material 'Water/ToonWater_Default'. Falling back to direct shader lookup.");
			}
			if (shader == null)
			{
				Debug.LogError("[ToonWaterMaterialFactory] Missing required shader 'Needle in a Haystack/Toon Water'.");
				return null;
			}
			Material obj = ((material != null) ? new Material(material) : new Material(shader));
			obj.name = (string.IsNullOrWhiteSpace(materialName) ? "Runtime Toon Water" : materialName);
			obj.enableInstancing = true;
			obj.renderQueue = 3000;
			Configure(obj, DefaultShallow, DefaultDeep, useAuthoredMeshShoreline);
			return obj;
		}

		public static void Configure(Material material, Color shallowColor, Color deepColor, bool useAuthoredMeshShoreline = false)
		{
			if (!(material == null))
			{
				SetColor(material, "_BaseColor", Color.white);
				SetColor(material, "_ShallowColor", shallowColor);
				SetColor(material, "_DeepColor", deepColor);
				SetColor(material, "_FoamColor", Color.white);
				SetFloat(material, "_Opacity", 0.46f);
				SetFloat(material, "_DepthFadeDistance", 1.4f);
				SetFloat(material, "_ShoreDistance", 0.025f);
				SetFloat(material, "_ShoreSoftness", 0.025f);
				SetFloat(material, "_VertexShoreStrength", useAuthoredMeshShoreline ? 1f : 0f);
				SetFloat(material, "_VertexShoreStart", 0.87f);
				SetFloat(material, "_WaveScale", 1.15f);
				SetVector(material, "_WaveSpeed", new Vector4(0.55f, 0.38f, -0.31f, 0.44f));
				SetFloat(material, "_WaveStrength", 0.11f);
				SetFloat(material, "_WaveHeight", 0.008f);
				SetFloat(material, "_RefractionStrength", 0.008f);
				SetFloat(material, "_SpeckScale", 2.5f);
				SetFloat(material, "_SpeckSpeed", 0.22f);
				SetFloat(material, "_SpeckDensity", 0.24f);
				SetFloat(material, "_SpeckSize", 0.105f);
				SetFloat(material, "_SpeckStrength", 0f);
			}
		}

		private static void SetColor(Material material, string property, Color value)
		{
			if (material.HasProperty(property))
			{
				material.SetColor(property, value);
			}
		}

		private static void SetFloat(Material material, string property, float value)
		{
			if (material.HasProperty(property))
			{
				material.SetFloat(property, value);
			}
		}

		private static void SetVector(Material material, string property, Vector4 value)
		{
			if (material.HasProperty(property))
			{
				material.SetVector(property, value);
			}
		}
	}
}
