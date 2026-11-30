using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class PillsMaterialPulse
	{
		internal const string ShaderName = "Needle in a Haystack/Pills Lit";

		private readonly Dictionary<(Material source, Vector3 pivot), Material> variants = new Dictionary<(Material, Vector3), Material>();

		private readonly Dictionary<Material, Material> originals = new Dictionary<Material, Material>();

		private readonly HashSet<Renderer> bindings = new HashSet<Renderer>();

		private readonly List<Material> materials = new List<Material>();

		private Renderer[] pending;

		private int cursor;

		private float nextScan;

		private Shader shader;

		private readonly Dictionary<string, Shader> importedShaders = new Dictionary<string, Shader>();

		internal bool HasBindings => bindings.Count != 0;

		internal void Prepare(float now)
		{
			if (!FullGameFeatures.Enabled)
			{
				return;
			}
			if ((object)shader == null)
			{
				shader = Resources.Load<Shader>("FullGameTools/PillsLit");
			}
			if (shader == null)
			{
				return;
			}
			if (pending == null && now >= nextScan)
			{
				pending = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
				cursor = 0;
				nextScan = now + 2f;
			}
			double num = Time.realtimeSinceStartupAsDouble + 0.00075;
			int num2 = 32;
			while (pending != null && cursor < pending.Length && num2 > 0)
			{
				PrepareRenderer(pending[cursor++]);
				if (Time.realtimeSinceStartupAsDouble >= num)
				{
					break;
				}
				num2--;
			}
			if (pending != null && cursor == pending.Length)
			{
				pending = null;
			}
		}

		internal void PrepareRenderer(Renderer renderer)
		{
			if (renderer == null || (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)))
			{
				return;
			}
			if ((object)shader == null)
			{
				shader = Resources.Load<Shader>("FullGameTools/PillsLit");
			}
			if (shader == null)
			{
				return;
			}
			renderer.GetSharedMaterials(materials);
			bool flag = false;
			foreach (Material material2 in materials)
			{
				if (NeedsVariant(renderer, material2))
				{
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				return;
			}
			Material[] array = materials.ToArray();
			for (int i = 0; i < array.Length; i++)
			{
				Material material = array[i];
				if (!(material == null) && !originals.ContainsKey(material) && NeedsVariant(renderer, material))
				{
					Vector3 vector = (renderer.isPartOfStaticBatch ? renderer.worldToLocalMatrix.MultiplyPoint3x4(renderer.bounds.center) : Vector3.zero);
					(Material, Vector3) key = (material, vector);
					if (!variants.TryGetValue(key, out var value))
					{
						value = new Material(material)
						{
							shader = ReplacementShader(material.shader),
							name = material.name + " (local pill pulse)",
							hideFlags = HideFlags.DontSave
						};
						value.shaderKeywords = material.shaderKeywords;
						value.renderQueue = material.renderQueue;
						value.SetVector("_PillsPivotOS", vector);
						variants.Add(key, value);
						originals.Add(value, material);
					}
					array[i] = value;
				}
			}
			renderer.sharedMaterials = array;
			bindings.Add(renderer);
		}

		private bool NeedsVariant(Renderer renderer, Material material)
		{
			if (material != null && material.shader != null && !originals.ContainsKey(material))
			{
				if (!(material.shader.name == "Universal Render Pipeline/Lit") && ImportedResource(material.shader.name) == null)
				{
					if (renderer.isPartOfStaticBatch)
					{
						return material.HasProperty("_PillsPivotOS");
					}
					return false;
				}
				return true;
			}
			return false;
		}

		internal static string ImportedResource(string sourceName)
		{
			if (!(sourceName == "Shader Graphs/glTF-pbrMetallicRoughness"))
			{
				if (sourceName == "Shader Graphs/glTF-pbrSpecularGlossiness")
				{
					return "FullGameTools/PillsGltfSpecularGlossiness";
				}
				return null;
			}
			return "FullGameTools/PillsGltfMetallicRoughness";
		}

		private Shader ReplacementShader(Shader source)
		{
			if (source.name == "Universal Render Pipeline/Lit")
			{
				return shader;
			}
			string text = ImportedResource(source.name);
			if (text == null)
			{
				return source;
			}
			if (!importedShaders.TryGetValue(text, out var value))
			{
				value = Resources.Load<Shader>(text);
				importedShaders.Add(text, value);
			}
			if (!(value != null))
			{
				return source;
			}
			return value;
		}

		internal void Restore()
		{
			foreach (Renderer binding in bindings)
			{
				if (binding == null)
				{
					continue;
				}
				binding.GetSharedMaterials(materials);
				bool flag = false;
				for (int i = 0; i < materials.Count; i++)
				{
					if (materials[i] != null && originals.TryGetValue(materials[i], out var value))
					{
						materials[i] = value;
						flag = true;
					}
				}
				if (flag)
				{
					binding.SetSharedMaterials(materials);
				}
			}
			bindings.Clear();
			pending = null;
			nextScan = 0f;
		}

		internal void Dispose()
		{
			Restore();
			foreach (Material value in variants.Values)
			{
				if (value != null)
				{
					if (Application.isPlaying)
					{
						Object.Destroy(value);
					}
					else
					{
						Object.DestroyImmediate(value);
					}
				}
			}
			variants.Clear();
			originals.Clear();
		}
	}
}
