using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class HayStrandVisualResources
	{
		public const float NeedleDecoyWorldLength = 0.3f;

		public const float NeedleDecoyWorldDiameter = 0.018f;

		public static readonly Vector3 NeedleDecoyWorldScale = Vector3.one * 0.3f;

		private const string NeedleModelResourcePath = "NeedleInAHaystack/Models/needle";

		private static Mesh unitStraw;

		private static Mesh needlePlaceholder;

		private static Material hayMaterial;

		private static Material hayFadeMaterial;

		private static Material needleMaterial;

		private static Material highlightMaterial;

		private static Material vacuumTransitMaterial;

		private static Material outlineMaterial;

		private static Material hoverInteriorMaterial;

		public static Mesh UnitStraw
		{
			get
			{
				if (!NeedleStackLook.Active)
				{
					return StrawMesh;
				}
				return NeedleStackLook.UnitNeedle;
			}
		}

		public static Mesh StrawMesh
		{
			get
			{
				if (global::RecoveryArt.Ready) return global::RecoveryGrass.PickupMesh;
				if (!(unitStraw != null))
				{
					return unitStraw = CreateUnitStraw();
				}
				return unitStraw;
			}
		}

		public static Mesh NeedlePlaceholder
		{
			get
			{
				if (global::RecoveryArt.Ready && (needlePlaceholder == null || !needlePlaceholder.name.StartsWith("Original replacement")))
				{
					needlePlaceholder = CreateNeedleGameplayMesh();
					needlePlaceholder.name = "Original replacement sewing needle";
				}
				if (!(needlePlaceholder != null))
				{
					return needlePlaceholder = CreateNeedleGameplayMesh();
				}
				return needlePlaceholder;
			}
		}

		public static Material HayMaterial
		{
			get
			{
				if (!NeedleStackLook.Active)
				{
					return StrawHayMaterial;
				}
				return NeedleStackLook.Steel;
			}
		}

		public static Material StrawHayMaterial
		{
			get
			{
				if (!(hayMaterial != null))
				{
					return hayMaterial = CreateMaterial(new Color(0.88f, 0.5f, 0.08f, 1f), unlit: false);
				}
				return hayMaterial;
			}
		}

		public static Material HayFadeMaterial
		{
			get
			{
				if (!NeedleStackLook.Active)
				{
					if (!(hayFadeMaterial != null))
					{
						return hayFadeMaterial = CreateHayFadeMaterial();
					}
					return hayFadeMaterial;
				}
				return NeedleStackLook.SteelFade;
			}
		}

		public static Material NeedleMaterial
		{
			get
			{
				HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
				if ((object)activeLocalDirector == null || !activeLocalDirector.IsImpossible)
				{
					if (!(needleMaterial != null))
					{
						return needleMaterial = CreateMaterial(new Color(0.24f, 0.87f, 1f, 1f), unlit: false);
					}
					return needleMaterial;
				}
				return StrawHayMaterial;
			}
		}

		public static Material HighlightMaterial
		{
			get
			{
				if (!(highlightMaterial != null))
				{
					return highlightMaterial = CreateMaterial(new Color(1f, 0.82f, 0.03f, 1f), unlit: true);
				}
				return highlightMaterial;
			}
		}

		public static Material VacuumTransitMaterial
		{
			get
			{
				if (!NeedleStackLook.Active)
				{
					if (!(vacuumTransitMaterial != null))
					{
						return vacuumTransitMaterial = CreateMaterial(new Color(1f, 0.72f, 0.22f, 1f), unlit: true);
					}
					return vacuumTransitMaterial;
				}
				return NeedleStackLook.Transit;
			}
		}

		public static Material OutlineMaterial
		{
			get
			{
				if (!(outlineMaterial != null))
				{
					return outlineMaterial = CreateOutlineMaterial();
				}
				return outlineMaterial;
			}
		}

		public static Material HoverInteriorMaterial
		{
			get
			{
				if (!(hoverInteriorMaterial != null))
				{
					return hoverInteriorMaterial = CreateHoverLayerMaterial(new Color(0.88f, 0.5f, 0.08f, 1f), 3001, "Runtime Hay Piece Hover Interior");
				}
				return hoverInteriorMaterial;
			}
		}

		private static Mesh CreateUnitStraw()
		{
			Vector3[] vertices = new Vector3[6]
			{
				new Vector3(0f, 0.5f, -0.5f),
				new Vector3(-0.4330127f, -0.25f, -0.5f),
				new Vector3(0.4330127f, -0.25f, -0.5f),
				new Vector3(0f, 0.5f, 0.5f),
				new Vector3(-0.4330127f, -0.25f, 0.5f),
				new Vector3(0.4330127f, -0.25f, 0.5f)
			};
			int[] triangles = new int[24]
			{
				0, 1, 4, 0, 4, 3, 1, 2, 5, 1,
				5, 4, 2, 0, 3, 2, 3, 5, 0, 2,
				1, 3, 4, 5
			};
			Mesh mesh = new Mesh();
			mesh.name = "Runtime Thin Hay Straw";
			mesh.vertices = vertices;
			mesh.triangles = triangles;
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}

		private static Mesh CreateNeedleGameplayMesh()
		{
			GameObject gameObject = global::RecoveryArt.LoadModel("NeedleInAHaystack/Models/needle");
			MeshFilter[] array = ((gameObject != null) ? gameObject.GetComponentsInChildren<MeshFilter>(includeInactive: true) : Array.Empty<MeshFilter>());
			int num = 0;
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i] != null && array[i].sharedMesh != null)
				{
					num++;
				}
			}
			if (num == 0)
			{
				return CreateNeedlePlaceholder();
			}
			CombineInstance[] array2 = new CombineInstance[num];
			int num2 = 0;
			Matrix4x4 worldToLocalMatrix = gameObject.transform.worldToLocalMatrix;
			foreach (MeshFilter meshFilter in array)
			{
				if (!(meshFilter == null) && !(meshFilter.sharedMesh == null))
				{
					array2[num2++] = new CombineInstance
					{
						mesh = meshFilter.sharedMesh,
						transform = worldToLocalMatrix * meshFilter.transform.localToWorldMatrix
					};
				}
			}
			Mesh mesh = new Mesh
			{
				name = "Needle Gameplay Mesh (needle.glb)",
				hideFlags = HideFlags.DontSave
			};
			mesh.CombineMeshes(array2, mergeSubMeshes: true, useMatrices: true, hasLightmapData: false);
			mesh.RecalculateBounds();
			Bounds bounds = mesh.bounds;
			Vector3 size = bounds.size;
			Quaternion quaternion = Quaternion.FromToRotation((size.x >= size.y && size.x >= size.z) ? Vector3.right : ((size.y >= size.z) ? Vector3.up : Vector3.forward), Vector3.forward);
			Vector3 vector = quaternion * bounds.center;
			Vector3[] vertices = mesh.vertices;
			for (int k = 0; k < vertices.Length; k++)
			{
				vertices[k] = quaternion * vertices[k] - vector;
			}
			mesh.vertices = vertices;
			mesh.RecalculateBounds();
			float z = mesh.bounds.size.z;
			if (z > 0.0001f)
			{
				float num3 = 1f / z;
				vertices = mesh.vertices;
				for (int l = 0; l < vertices.Length; l++)
				{
					vertices[l] = Vector3.Scale(vertices[l] * num3, new Vector3(1.75f, 1.75f, 1f));
				}
				mesh.vertices = vertices;
			}
			mesh.SetUVs(0, NeedleSurfaceUvs(mesh.vertices));
			mesh.RecalculateNormals();
			mesh.RecalculateTangents();
			mesh.RecalculateBounds();
			return mesh;
		}

		private static Vector2[] NeedleSurfaceUvs(Vector3[] vertices)
		{
			float a = 0f;
			for (int i = 0; i < vertices.Length; i++)
			{
				Vector3 vector = vertices[i];
				a = Mathf.Max(a, new Vector2(vector.x, vector.y).magnitude);
			}
			a = Mathf.Max(a, 0.0001f);
			Vector2[] array = new Vector2[vertices.Length];
			for (int j = 0; j < vertices.Length; j++)
			{
				Vector3 vector2 = vertices[j];
				array[j] = new Vector2(0.5f + 0.5f * Mathf.Clamp(vector2.x / a, -1f, 1f), Mathf.Clamp01(vector2.z + 0.5f));
			}
			return array;
		}

		private static Mesh CreateNeedlePlaceholder()
		{
			Vector3[] array = new Vector3[22];
			int[] array2 = new int[120];
			int num = 20;
			int num2 = num + 1;
			array[num] = new Vector3(0f, 0f, -0.5f);
			array[num2] = new Vector3(0f, 0f, 0.5f);
			for (int i = 0; i < 10; i++)
			{
				float f = (float)i / 10f * MathF.PI * 2f;
				float x = Mathf.Cos(f) * 0.0525f;
				float y = Mathf.Sin(f) * 0.0525f;
				array[i * 2] = new Vector3(x, y, -0.5f);
				array[i * 2 + 1] = new Vector3(x, y, 0.5f);
				int num3 = (i + 1) % 10;
				int num4 = i * 12;
				int num5 = i * 2;
				int num6 = num5 + 1;
				int num7 = num3 * 2;
				int num8 = num7 + 1;
				array2[num4] = num5;
				array2[num4 + 1] = num6;
				array2[num4 + 2] = num8;
				array2[num4 + 3] = num5;
				array2[num4 + 4] = num8;
				array2[num4 + 5] = num7;
				array2[num4 + 6] = num;
				array2[num4 + 7] = num7;
				array2[num4 + 8] = num5;
				array2[num4 + 9] = num2;
				array2[num4 + 10] = num6;
				array2[num4 + 11] = num8;
			}
			Mesh mesh = new Mesh();
			mesh.name = "Temporary Needle Cylinder";
			mesh.vertices = array;
			mesh.triangles = array2;
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}

		private static Material CreateMaterial(Color color, bool unlit)
		{
			Shader shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
			if (shader == null)
			{
				shader = Shader.Find(unlit ? "Unlit/Color" : "Standard");
			}
			Material material = new Material(shader)
			{
				name = (unlit ? "Runtime Hay Highlight" : "Runtime Hay Piece"),
				color = color,
				hideFlags = HideFlags.HideAndDontSave
			};
			if (material.HasProperty("_BaseColor"))
			{
				material.SetColor("_BaseColor", color);
			}
			if (material.HasProperty("_Smoothness"))
			{
				material.SetFloat("_Smoothness", 0f);
			}
			if (material.HasProperty("_EmissionColor"))
			{
				material.SetColor("_EmissionColor", Color.black);
				material.EnableKeyword("_EMISSION");
			}
			material.enableInstancing = true;
			return material;
		}

		private static Material CreateOutlineMaterial()
		{
			return CreateHoverLayerMaterial(Color.white, 3000, "Runtime Hay Piece Outline Shell");
		}

		private static Material CreateHayFadeMaterial()
		{
			Material material = new Material(StrawHayMaterial)
			{
				name = "Runtime Hay Piece Cleanup Fade",
				renderQueue = 3000,
				hideFlags = HideFlags.HideAndDontSave,
				enableInstancing = true
			};
			material.SetOverrideTag("RenderType", "Transparent");
			if (material.HasProperty("_Surface"))
			{
				material.SetFloat("_Surface", 1f);
			}
			if (material.HasProperty("_Blend"))
			{
				material.SetFloat("_Blend", 0f);
			}
			if (material.HasProperty("_SrcBlend"))
			{
				material.SetFloat("_SrcBlend", 5f);
			}
			if (material.HasProperty("_DstBlend"))
			{
				material.SetFloat("_DstBlend", 10f);
			}
			if (material.HasProperty("_ZWrite"))
			{
				material.SetFloat("_ZWrite", 0f);
			}
			material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			material.DisableKeyword("_ALPHATEST_ON");
			return material;
		}

		private static Material CreateHoverLayerMaterial(Color color, int renderQueue, string materialName)
		{
			Shader shader = Shader.Find("Hidden/NeedleInAHaystack/HayStrandOutlineShell");
			if (shader == null)
			{
				shader = Shader.Find("Universal Render Pipeline/Unlit");
			}
			if (shader == null)
			{
				shader = Shader.Find("Unlit/Color");
			}
			Material material = new Material(shader)
			{
				name = materialName,
				color = color,
				renderQueue = renderQueue,
				hideFlags = HideFlags.HideAndDontSave
			};
			if (material.HasProperty("_BaseColor"))
			{
				material.SetColor("_BaseColor", color);
			}
			material.enableInstancing = true;
			return material;
		}
	}
}
