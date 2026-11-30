using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal static class RigidRenderMerge
	{
		private sealed class MergedModel
		{
			public Mesh Mesh;

			public Material Material;

			public int PartCount;
		}

		internal const string MergedName = "Merged rigid render";

		private const string LitShaderName = "Universal Render Pipeline/Lit";

		private const float MaterialTolerance = 0.08f;

		private static readonly Dictionary<string, MergedModel> cache = new Dictionary<string, MergedModel>();

		private static readonly List<MeshRenderer> rendererScratch = new List<MeshRenderer>();

		private static readonly List<Material> materialScratch = new List<Material>();

		internal static int TryMerge(Transform root, Func<Transform, bool> keepSeparate, string cacheKey)
		{
			if (root == null || root.Find("Merged rigid render") != null)
			{
				return 0;
			}
			List<(MeshFilter, MeshRenderer, Material)> list = new List<(MeshFilter, MeshRenderer, Material)>();
			root.GetComponentsInChildren(includeInactive: false, rendererScratch);
			foreach (MeshRenderer item2 in rendererScratch)
			{
				if (item2.enabled && !item2.forceRenderingOff && !item2.HasPropertyBlock() && (keepSeparate == null || !keepSeparate(item2.transform)) && item2.TryGetComponent<MeshFilter>(out var component) && !(component.sharedMesh == null) && component.sharedMesh.isReadable && component.sharedMesh.subMeshCount == 1)
				{
					item2.GetSharedMaterials(materialScratch);
					if (materialScratch.Count == 1 && IsFlatOpaqueLit(materialScratch[0]))
					{
						list.Add((component, item2, materialScratch[0]));
					}
				}
			}
			rendererScratch.Clear();
			materialScratch.Clear();
			if (list.Count < 2 || !SharesSurfaceResponse(list))
			{
				return 0;
			}
			string key = cacheKey + ":" + list.Count + ":" + TotalVertices(list);
			if (!cache.TryGetValue(key, out var value) || value.Mesh == null || value.Material == null)
			{
				value = Build(root, list);
				if (value == null)
				{
					return 0;
				}
				cache[key] = value;
			}
			if (value.PartCount != list.Count)
			{
				return 0;
			}
			GameObject gameObject = new GameObject("Merged rigid render");
			gameObject.AddComponent<MergedRenderNode>();
			gameObject.layer = list[0].Item2.gameObject.layer;
			gameObject.transform.SetParent(root, worldPositionStays: false);
			gameObject.AddComponent<MeshFilter>().sharedMesh = value.Mesh;
			MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
			meshRenderer.sharedMaterial = value.Material;
			MeshRenderer item = list[0].Item2;
			meshRenderer.shadowCastingMode = item.shadowCastingMode;
			meshRenderer.receiveShadows = item.receiveShadows;
			meshRenderer.lightProbeUsage = item.lightProbeUsage;
			meshRenderer.reflectionProbeUsage = item.reflectionProbeUsage;
			meshRenderer.renderingLayerMask = item.renderingLayerMask;
			foreach (var item3 in list)
			{
				item3.Item2.enabled = false;
			}
			return list.Count;
		}

		internal static int TryMergeByAnchors(Transform root, IReadOnlyList<Transform> anchors, string cacheKey)
		{
			if (root == null || anchors == null)
			{
				return 0;
			}
			HashSet<Transform> anchorSet = new HashSet<Transform>();
			foreach (Transform anchor in anchors)
			{
				if (anchor != null && anchor.IsChildOf(root))
				{
					anchorSet.Add(anchor);
				}
			}
			anchorSet.Add(root);
			int num = 0;
			foreach (Transform item in anchorSet)
			{
				Transform owner = item;
				num += TryMerge(owner, (Transform part) => NearestAnchor(part) != owner, cacheKey + "/" + owner.name);
			}
			return num;
			Transform NearestAnchor(Transform part)
			{
				Transform transform = part;
				while (transform != null)
				{
					if (anchorSet.Contains(transform))
					{
						return transform;
					}
					transform = transform.parent;
				}
				return root;
			}
		}

		private static int TotalVertices(List<(MeshFilter Filter, MeshRenderer Renderer, Material Material)> parts)
		{
			int num = 0;
			foreach (var part in parts)
			{
				num += part.Filter.sharedMesh.vertexCount;
			}
			return num;
		}

		internal static bool IsFlatOpaqueLit(Material material)
		{
			if (material == null || material.shader == null || material.shader.name != "Universal Render Pipeline/Lit")
			{
				return false;
			}
			if (material.HasProperty("_Surface") && material.GetFloat("_Surface") != 0f)
			{
				return false;
			}
			if (material.HasProperty("_AlphaClip") && material.GetFloat("_AlphaClip") != 0f)
			{
				return false;
			}
			if (material.IsKeywordEnabled("_EMISSION") || material.IsKeywordEnabled("_NORMALMAP") || material.IsKeywordEnabled("_METALLICSPECGLOSSMAP") || material.IsKeywordEnabled("_OCCLUSIONMAP") || material.IsKeywordEnabled("_PARALLAXMAP") || material.IsKeywordEnabled("_DETAIL_MULX2") || material.IsKeywordEnabled("_SPECULAR_SETUP"))
			{
				return false;
			}
			string[] array = new string[5] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_EmissionMap" };
			foreach (string name in array)
			{
				if (material.HasProperty(name) && material.GetTexture(name) != null)
				{
					return false;
				}
			}
			return material.HasProperty("_BaseColor");
		}

		private static bool SharesSurfaceResponse(List<(MeshFilter Filter, MeshRenderer Renderer, Material Material)> parts)
		{
			float num = Float(parts[0].Material, "_Metallic");
			float num2 = Float(parts[0].Material, "_Smoothness");
			foreach (var part in parts)
			{
				if (Mathf.Abs(Float(part.Material, "_Metallic") - num) > 0.08f || Mathf.Abs(Float(part.Material, "_Smoothness") - num2) > 0.08f)
				{
					return false;
				}
			}
			return true;
		}

		private static float Float(Material material, string name)
		{
			if (!material.HasProperty(name))
			{
				return 0f;
			}
			return material.GetFloat(name);
		}

		private static MergedModel Build(Transform root, List<(MeshFilter Filter, MeshRenderer Renderer, Material Material)> parts)
		{
			List<Color32> list = new List<Color32>();
			Dictionary<Color32, int> dictionary = new Dictionary<Color32, int>();
			int[] array = new int[parts.Count];
			float num = 0f;
			float num2 = 0f;
			for (int i = 0; i < parts.Count; i++)
			{
				Color32 color = parts[i].Material.GetColor("_BaseColor");
				color.a = byte.MaxValue;
				if (!dictionary.TryGetValue(color, out var value))
				{
					value = list.Count;
					list.Add(color);
					dictionary.Add(color, value);
				}
				array[i] = value;
				num += Float(parts[i].Material, "_Metallic");
				num2 += Float(parts[i].Material, "_Smoothness");
			}
			if (list.Count > 256)
			{
				return null;
			}
			List<Vector3> list2 = new List<Vector3>();
			List<Vector3> list3 = new List<Vector3>();
			List<Vector2> list4 = new List<Vector2>();
			List<int> list5 = new List<int>();
			List<Vector3> list6 = new List<Vector3>();
			List<Vector3> list7 = new List<Vector3>();
			List<int> list8 = new List<int>();
			Matrix4x4 worldToLocalMatrix = root.worldToLocalMatrix;
			for (int j = 0; j < parts.Count; j++)
			{
				Mesh sharedMesh = parts[j].Filter.sharedMesh;
				Matrix4x4 matrix4x = worldToLocalMatrix * parts[j].Filter.transform.localToWorldMatrix;
				Matrix4x4 transpose = matrix4x.inverse.transpose;
				bool flag = matrix4x.determinant < 0f;
				Vector2 item = new Vector2(((float)array[j] + 0.5f) / (float)list.Count, 0.5f);
				sharedMesh.GetVertices(list6);
				sharedMesh.GetNormals(list7);
				sharedMesh.GetTriangles(list8, 0);
				int count = list2.Count;
				for (int k = 0; k < list6.Count; k++)
				{
					list2.Add(matrix4x.MultiplyPoint3x4(list6[k]));
					list3.Add((k < list7.Count) ? transpose.MultiplyVector(list7[k]).normalized : Vector3.up);
					list4.Add(item);
				}
				for (int l = 0; l + 2 < list8.Count; l += 3)
				{
					list5.Add(count + list8[l]);
					list5.Add(count + (flag ? list8[l + 2] : list8[l + 1]));
					list5.Add(count + (flag ? list8[l + 1] : list8[l + 2]));
				}
			}
			Mesh mesh = new Mesh
			{
				name = root.name + " merged rigid parts"
			};
			if (list2.Count > 65535)
			{
				mesh.indexFormat = IndexFormat.UInt32;
			}
			mesh.SetVertices(list2);
			mesh.SetNormals(list3);
			mesh.SetUVs(0, list4);
			mesh.SetTriangles(list5, 0, calculateBounds: true);
			mesh.UploadMeshData(markNoLongerReadable: true);
			Texture2D texture2D = new Texture2D(list.Count, 1, TextureFormat.RGBA32, mipChain: false, linear: false)
			{
				name = root.name + " merged palette",
				filterMode = FilterMode.Point,
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.DontSave
			};
			texture2D.SetPixels32(list.ToArray());
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			Material material = new Material(parts[0].Material)
			{
				name = root.name + " merged palette material"
			};
			material.SetTexture("_BaseMap", texture2D);
			material.SetColor("_BaseColor", Color.white);
			if (material.HasProperty("_Metallic"))
			{
				material.SetFloat("_Metallic", num / (float)parts.Count);
			}
			if (material.HasProperty("_Smoothness"))
			{
				material.SetFloat("_Smoothness", num2 / (float)parts.Count);
			}
			material.enableInstancing = true;
			return new MergedModel
			{
				Mesh = mesh,
				Material = material,
				PartCount = parts.Count
			};
		}
	}
}
