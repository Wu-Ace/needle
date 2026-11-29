using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class SkinPresentation
	{
		private static readonly int[] CrewIds = new int[5]
		{
			Shader.PropertyToID("_SkinJumpsuit"),
			Shader.PropertyToID("_SkinGloves"),
			Shader.PropertyToID("_SkinBoots"),
			Shader.PropertyToID("_SkinStrap"),
			Shader.PropertyToID("_SkinHair")
		};

		public static readonly int ToolId = Shader.PropertyToID("_SkinTool");

		private static readonly Dictionary<Material, Material> Finishes = new Dictionary<Material, Material>();

		private static readonly Dictionary<Mesh, Mesh> RestMeshes = new Dictionary<Mesh, Mesh>();

		private static readonly HashSet<Mesh> PreparedMeshes = new HashSet<Mesh>();

		public static Mesh WithRestCoordinates(Mesh source)
		{
			if (source == null || PreparedMeshes.Contains(source))
			{
				return source;
			}
			if (RestMeshes.TryGetValue(source, out var value) && value != null)
			{
				return value;
			}
			if (!source.isReadable)
			{
				return source;
			}
			Mesh mesh = UnityEngine.Object.Instantiate(source);
			mesh.name = source.name + " (skin coordinates)";
			mesh.hideFlags = HideFlags.HideAndDontSave;
			List<Vector4> list = new List<Vector4>(source.vertexCount);
			Vector3[] vertices = source.vertices;
			for (int i = 0; i < vertices.Length; i++)
			{
				Vector3 vector = vertices[i];
				list.Add(new Vector4(vector.x, vector.y, vector.z, 1f));
			}
			mesh.SetUVs(3, list);
			RestMeshes[source] = mesh;
			PreparedMeshes.Add(mesh);
			return mesh;
		}

		public static void PrepareCrew(Renderer renderer)
		{
			if (renderer is SkinnedMeshRenderer { sharedMesh: var sharedMesh } skinnedMeshRenderer)
			{
				Mesh mesh = WithRestCoordinates(sharedMesh);
				if (mesh != sharedMesh)
				{
					skinnedMeshRenderer.sharedMesh = mesh;
				}
			}
		}

		public static void ApplyCrew(MaterialPropertyBlock block, SkinLoadout loadout)
		{
			for (int i = 0; i < CrewIds.Length; i++)
			{
				block.SetVector(CrewIds[i], SkinCatalog.Parameters(loadout.Get((SkinTarget)i)));
			}
		}

		public static bool IsAccent(SkinTarget target, Renderer renderer, Material material)
		{
			if (material == null || renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer)
			{
				return false;
			}
			string text = material.name.Replace(" ", "").Replace("_", "").ToLowerInvariant();
			return target switch
			{
				SkinTarget.Pitchfork => (text.Contains("pitchfork") && text.Contains("wood")) || renderer.name == "Wood Handle", 
				SkinTarget.Shovel => (text.Contains("shovel") && text.Contains("wood")) || (text.StartsWith("material.002", StringComparison.Ordinal) && renderer.transform.parent != null && renderer.transform.parent.name == "Cylinder_1") || renderer.name == "Shovel Handle", 
				SkinTarget.Vacuum => text == "body" || text == "phase" || (text.Contains("vacuum") && (text.Contains("black") || text.Contains("charcoal"))), 
				SkinTarget.Bucket => text.Contains("bucket") && (text.Contains("brown") || text.Contains("wood")), 
				SkinTarget.Wheelbarrow => text.Contains("wheelbarrow") && text.Contains("yellow"), 
				SkinTarget.MetalDetector => text.Contains("metaldetector") && (text.Contains("mustard") || text.Contains("accent")), 
				SkinTarget.Magnet => text.Contains("magnet") && text.Contains("red"), 
				_ => false, 
			};
		}

		internal static Material Finish(Material source)
		{
			if (Finishes.TryGetValue(source, out var value) && value != null)
			{
				return value;
			}
			Shader shader = Shader.Find("Needle in a Haystack/Stylized PBR Lit");
			if (shader == null)
			{
				return source;
			}
			Material material;
			if (source.shader == shader)
			{
				material = new Material(source);
			}
			else
			{
				material = new Material(shader);
				CopyTexture(source, material, "_BaseMap", "baseColorTexture", "diffuseTexture", "_BaseMap");
				CopyTexture(source, material, "_NormalMap", "normalTexture", "_BumpMap");
				float value2 = (source.HasProperty("_Metallic") ? source.GetFloat("_Metallic") : 0f);
				material.SetFloat("_Metallic", value2);
				material.SetFloat("_Smoothness", 0.3f);
				material.SetFloat("_WorldVariationStrength", 0f);
				material.EnableKeyword("_STYLIZED_DIFFUSE");
			}
			material.name = source.name + " (skin finish)";
			material.hideFlags = HideFlags.HideAndDontSave;
			Color value3 = (source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : (source.HasProperty("baseColorFactor") ? source.GetColor("baseColorFactor") : (source.HasProperty("diffuseFactor") ? source.GetColor("diffuseFactor") : Color.white)));
			material.SetColor("_SkinOriginalTint", value3);
			material.SetColor("_BaseColor", Color.white);
			Finishes[source] = material;
			return material;
		}

		private static void CopyTexture(Material source, Material target, string destination, params string[] names)
		{
			foreach (string name in names)
			{
				if (source.HasProperty(name) && source.GetTexture(name) != null)
				{
					target.SetTexture(destination, source.GetTexture(name));
					if (destination == "_NormalMap")
					{
						target.EnableKeyword("_NORMALMAP");
					}
					target.SetTextureScale(destination, source.GetTextureScale(name));
					target.SetTextureOffset(destination, source.GetTextureOffset(name));
					break;
				}
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Reset()
		{
			foreach (Material value in Finishes.Values)
			{
				if (value != null)
				{
					UnityEngine.Object.DestroyImmediate(value);
				}
			}
			Finishes.Clear();
			foreach (Mesh value2 in RestMeshes.Values)
			{
				if (value2 != null)
				{
					UnityEngine.Object.DestroyImmediate(value2);
				}
			}
			RestMeshes.Clear();
			PreparedMeshes.Clear();
		}

		public static ToolSkinPresentation Attach(GameObject root, SkinTarget target)
		{
			ToolSkinPresentation toolSkinPresentation = root.GetComponent<ToolSkinPresentation>();
			if (toolSkinPresentation == null)
			{
				toolSkinPresentation = root.AddComponent<ToolSkinPresentation>();
			}
			toolSkinPresentation.Configure(target);
			return toolSkinPresentation;
		}
	}
}
