using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class NeedleStackLook
	{
		public static readonly Color SteelBase = new Color(0.4f, 0.46f, 0.55f);

		public static readonly Color SteelTip = new Color(0.68f, 0.76f, 0.86f);

		public static readonly Color SteelDark = new Color(0.1f, 0.12f, 0.16f);

		public static readonly Color TransitColor = new Color(0.74f, 0.78f, 0.84f);

		public static readonly Color HayGold = new Color(0.95f, 0.7f, 0.2f);

		internal const float SteelMetallic = 0.2f;

		internal const float SteelSmoothness = 0.25f;

		public static readonly Color PieceSteel = new Color(0.63f, 0.65f, 0.68f);

		private static Mesh unitNeedle;

		private static Mesh hayPieceMesh;

		private static Material steel;

		private static Material steelFade;

		private static Material transit;

		private static Material bundle;

		private static Material hayPiece;

		private static Material bundleSource;

		public static bool Active { get; private set; }

		public static bool ObjectiveIsHay { get; private set; }

		public static Mesh UnitNeedle
		{
			get
			{
				if (!(unitNeedle != null))
				{
					return unitNeedle = CreateUnitNeedle();
				}
				return unitNeedle;
			}
		}

		public static Material Steel
		{
			get
			{
				if (!(steel != null))
				{
					return steel = CreateSteel("Runtime Needle Stack Steel");
				}
				return steel;
			}
		}

		public static Material SteelFade
		{
			get
			{
				if (steelFade != null)
				{
					return steelFade;
				}
				steelFade = new Material(Steel)
				{
					name = "Runtime Needle Stack Steel Fade",
					renderQueue = 3000,
					hideFlags = HideFlags.HideAndDontSave,
					enableInstancing = true
				};
				steelFade.SetOverrideTag("RenderType", "Transparent");
				if (steelFade.HasProperty("_Surface"))
				{
					steelFade.SetFloat("_Surface", 1f);
				}
				if (steelFade.HasProperty("_Blend"))
				{
					steelFade.SetFloat("_Blend", 0f);
				}
				if (steelFade.HasProperty("_SrcBlend"))
				{
					steelFade.SetFloat("_SrcBlend", 5f);
				}
				if (steelFade.HasProperty("_DstBlend"))
				{
					steelFade.SetFloat("_DstBlend", 10f);
				}
				if (steelFade.HasProperty("_ZWrite"))
				{
					steelFade.SetFloat("_ZWrite", 0f);
				}
				steelFade.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
				steelFade.DisableKeyword("_ALPHATEST_ON");
				return steelFade;
			}
		}

		public static Material Transit
		{
			get
			{
				if (transit != null)
				{
					return transit;
				}
				transit = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"))
				{
					name = "Runtime Needle Stack Transit",
					color = TransitColor,
					hideFlags = HideFlags.HideAndDontSave,
					enableInstancing = true
				};
				if (transit.HasProperty("_BaseColor"))
				{
					transit.SetColor("_BaseColor", TransitColor);
				}
				return transit;
			}
		}

		public static Mesh HayPieceMesh
		{
			get
			{
				if (hayPieceMesh != null)
				{
					return hayPieceMesh;
				}
				hayPieceMesh = UnityEngine.Object.Instantiate(HayStrandVisualResources.StrawMesh);
				hayPieceMesh.name = "Runtime Needle Stack Hay Piece";
				hayPieceMesh.hideFlags = HideFlags.HideAndDontSave;
				Vector3[] vertices = hayPieceMesh.vertices;
				for (int i = 0; i < vertices.Length; i++)
				{
					vertices[i] = Vector3.Scale(vertices[i], new Vector3(0.075f, 0.05f, 1f));
				}
				hayPieceMesh.vertices = vertices;
				hayPieceMesh.RecalculateNormals();
				hayPieceMesh.RecalculateBounds();
				return hayPieceMesh;
			}
		}

		public static Material HayPiece
		{
			get
			{
				if (hayPiece != null)
				{
					return hayPiece;
				}
				hayPiece = new Material(HayStrandVisualResources.StrawHayMaterial)
				{
					name = "Runtime Needle Stack Hay Piece",
					hideFlags = HideFlags.HideAndDontSave
				};
				if (hayPiece.HasProperty("_BaseColor"))
				{
					hayPiece.SetColor("_BaseColor", HayGold);
				}
				hayPiece.color = HayGold;
				if (hayPiece.HasProperty("_EmissionColor"))
				{
					hayPiece.SetColor("_EmissionColor", HayGold * 0.18f);
				}
				return hayPiece;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Active = (ObjectiveIsHay = false);
			bundle = null;
			bundleSource = null;
		}

		internal static void SetRun(bool active, bool objectiveIsHay)
		{
			objectiveIsHay &= active;
			if (active != Active || objectiveIsHay != ObjectiveIsHay)
			{
				Active = active;
				ObjectiveIsHay = objectiveIsHay;
				NeedleStackWording.NotifyChanged();
			}
		}

		private static Mesh CreateUnitNeedle()
		{
			List<Vector3> list = new List<Vector3>();
			List<int> list2 = new List<int>();
			float[] array = new float[3] { -0.5f, -0.44f, 0.22f };
			float[] array2 = new float[3] { 0.2808f, 0.36f, 0.36f };
			for (int i = 0; i < array.Length; i++)
			{
				for (int j = 0; j < 6; j++)
				{
					float f = (float)j * MathF.PI * 2f / 6f;
					float num = ((i == 0) ? 0.7f : 1f);
					list.Add(new Vector3(Mathf.Cos(f) * array2[i], Mathf.Sin(f) * array2[i] * num, array[i]));
				}
			}
			int count = list.Count;
			list.Add(new Vector3(0f, 0f, 0.5f));
			int count2 = list.Count;
			list.Add(new Vector3(0f, 0f, -0.51f));
			for (int k = 0; k < array.Length - 1; k++)
			{
				for (int l = 0; l < 6; l++)
				{
					int num2 = k * 6 + l;
					int num3 = k * 6 + (l + 1) % 6;
					int num4 = num2 + 6;
					int num5 = num3 + 6;
					list2.AddRange(new int[6] { num2, num4, num3, num3, num4, num5 });
				}
			}
			int num6 = (array.Length - 1) * 6;
			for (int m = 0; m < 6; m++)
			{
				list2.AddRange(new int[3]
				{
					num6 + m,
					count,
					num6 + (m + 1) % 6
				});
				list2.AddRange(new int[3]
				{
					(m + 1) % 6,
					count2,
					m
				});
			}
			Mesh mesh = new Mesh();
			mesh.name = "Runtime Needle Stack Needle";
			mesh.hideFlags = HideFlags.HideAndDontSave;
			mesh.SetVertices(list);
			mesh.SetTriangles(list2, 0);
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}

		private static Material CreateSteel(string name)
		{
			Material material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"))
			{
				name = name,
				color = PieceSteel,
				hideFlags = HideFlags.HideAndDontSave,
				enableInstancing = true
			};
			if (material.HasProperty("_BaseColor"))
			{
				material.SetColor("_BaseColor", PieceSteel);
			}
			if (material.HasProperty("_Metallic"))
			{
				material.SetFloat("_Metallic", 0.2f);
			}
			if (material.HasProperty("_Smoothness"))
			{
				material.SetFloat("_Smoothness", 0.25f);
			}
			if (material.HasProperty("_EmissionColor"))
			{
				material.SetColor("_EmissionColor", Color.black);
				material.EnableKeyword("_EMISSION");
			}
			return material;
		}

		public static Material Bundle(Material hayBale)
		{
			if (bundle != null && bundleSource == hayBale)
			{
				return bundle;
			}
			bundle = new Material((hayBale != null) ? hayBale : Steel)
			{
				name = "Runtime Needle Bundle",
				hideFlags = HideFlags.HideAndDontSave,
				enableInstancing = true
			};
			bundleSource = hayBale;
			Color value = new Color(0.67f, 0.85f, 1.28f, 1f);
			if (bundle.HasProperty("_BaseColor"))
			{
				bundle.SetColor("_BaseColor", value);
			}
			if (bundle.HasProperty("_Color"))
			{
				bundle.SetColor("_Color", value);
			}
			if (bundle.HasProperty("_Metallic"))
			{
				bundle.SetFloat("_Metallic", 0.2f);
			}
			if (bundle.HasProperty("_Smoothness"))
			{
				bundle.SetFloat("_Smoothness", 0.25f);
			}
			if (bundle.HasProperty("_SpecularStrength"))
			{
				bundle.SetFloat("_SpecularStrength", 0.4f);
			}
			return bundle;
		}

		public static void TintProduct(GameObject product, int kind)
		{
			if (!Active || product == null)
			{
				return;
			}
			Color value = kind switch
			{
				2 => new Color(0.42f, 0.44f, 0.47f), 
				1 => new Color(0.34f, 0.4f, 0.55f), 
				_ => new Color(0.7f, 0.73f, 0.78f), 
			};
			MaterialPropertyBlock materialPropertyBlock = new MaterialPropertyBlock();
			Renderer[] componentsInChildren = product.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (!(renderer == null) && !(renderer.sharedMaterial == null) && !renderer.sharedMaterial.name.Contains("Trim"))
				{
					renderer.GetPropertyBlock(materialPropertyBlock);
					materialPropertyBlock.SetColor("_BaseColor", value);
					materialPropertyBlock.SetColor("_Color", value);
					renderer.SetPropertyBlock(materialPropertyBlock);
				}
			}
		}
	}
}
