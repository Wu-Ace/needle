using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class HayKindCatalog
	{
		public static readonly HayKindDefinition[] Definitions = new HayKindDefinition[47]
		{
			new HayKindDefinition("Golden hay", HayKindLook.Plain, C(0.93f, 0.72f, 0.28f), C(0.93f, 0.72f, 0.28f)),
			new HayKindDefinition("Mint hay", HayKindLook.Plain, C(0.6f, 0.82f, 0.62f), C(0.6f, 0.82f, 0.62f)),
			new HayKindDefinition("Rose hay", HayKindLook.Plain, C(0.86f, 0.5f, 0.55f), C(0.86f, 0.5f, 0.55f)),
			new HayKindDefinition("Red-tipped hay", HayKindLook.Tipped, C(0.9f, 0.7f, 0.3f), C(0.8f, 0.2f, 0.16f)),
			new HayKindDefinition("Seagrass hay", HayKindLook.Plain, C(0.34f, 0.6f, 0.56f), C(0.34f, 0.6f, 0.56f)),
			new HayKindDefinition("Sun-tipped hay", HayKindLook.Tipped, C(0.86f, 0.78f, 0.52f), C(0.98f, 0.58f, 0.16f)),
			new HayKindDefinition("Aurora hay", HayKindLook.Aurora, C(0.3f, 0.78f, 0.48f), C(0.62f, 0.42f, 0.86f), 0.22f, C(0.24f, 0.66f, 0.74f)),
			new HayKindDefinition("Gilded hay", HayKindLook.Speckled, C(0.96f, 0.74f, 0.2f), C(1f, 0.93f, 0.62f), 0.06f),
			new HayKindDefinition("Sky hay", HayKindLook.Plain, C(0.55f, 0.72f, 0.88f), C(0.55f, 0.72f, 0.88f)),
			new HayKindDefinition("Paprika hay", HayKindLook.Speckled, C(0.82f, 0.32f, 0.18f), C(0.4f, 0.1f, 0.08f)),
			new HayKindDefinition("Rust hay", HayKindLook.Plain, C(0.64f, 0.31f, 0.16f), C(0.64f, 0.31f, 0.16f)),
			new HayKindDefinition("Speckled hay", HayKindLook.Speckled, C(0.88f, 0.7f, 0.36f), C(0.38f, 0.24f, 0.12f)),
			new HayKindDefinition("Sunrise hay", HayKindLook.Gradient, C(0.98f, 0.8f, 0.3f), C(0.62f, 0.38f, 0.7f), 0.12f, C(0.94f, 0.48f, 0.42f)),
			new HayKindDefinition("Ghost hay", HayKindLook.Gradient, C(0.7f, 0.9f, 0.84f), C(0.94f, 0.98f, 0.96f), 0.2f),
			new HayKindDefinition("Striped hay", HayKindLook.Striped, C(0.92f, 0.72f, 0.3f), C(0.97f, 0.91f, 0.74f)),
			new HayKindDefinition("Toasted hay", HayKindLook.Charred, C(0.86f, 0.66f, 0.38f), C(0.52f, 0.32f, 0.15f)),
			new HayKindDefinition("Mustard hay", HayKindLook.Plain, C(0.8f, 0.66f, 0.18f), C(0.8f, 0.66f, 0.18f)),
			new HayKindDefinition("Lavender hay", HayKindLook.Plain, C(0.7f, 0.62f, 0.86f), C(0.7f, 0.62f, 0.86f)),
			new HayKindDefinition("Sage hay", HayKindLook.Plain, C(0.6f, 0.68f, 0.48f), C(0.6f, 0.68f, 0.48f)),
			new HayKindDefinition("Clover hay", HayKindLook.Plain, C(0.36f, 0.66f, 0.34f), C(0.36f, 0.66f, 0.34f)),
			new HayKindDefinition("Comet hay", HayKindLook.Gradient, C(0.18f, 0.28f, 0.6f), C(0.86f, 0.94f, 1f), 0.2f),
			new HayKindDefinition("Candy hay", HayKindLook.Striped, C(0.92f, 0.5f, 0.62f), C(0.98f, 0.95f, 0.93f)),
			new HayKindDefinition("Autumn hay", HayKindLook.Gradient, C(0.92f, 0.72f, 0.26f), C(0.78f, 0.28f, 0.14f)),
			new HayKindDefinition("Ash hay", HayKindLook.Plain, C(0.62f, 0.62f, 0.6f), C(0.62f, 0.62f, 0.6f)),
			new HayKindDefinition("Carrot hay", HayKindLook.Tipped, C(0.92f, 0.5f, 0.16f), C(0.4f, 0.62f, 0.24f)),
			new HayKindDefinition("Smoked hay", HayKindLook.Gradient, C(0.3f, 0.26f, 0.24f), C(0.52f, 0.45f, 0.38f)),
			new HayKindDefinition("Peach hay", HayKindLook.Plain, C(0.96f, 0.72f, 0.56f), C(0.96f, 0.72f, 0.56f)),
			new HayKindDefinition("Dusk hay", HayKindLook.Gradient, C(0.42f, 0.28f, 0.54f), C(0.88f, 0.54f, 0.4f)),
			new HayKindDefinition("Wheat hay", HayKindLook.Plain, C(0.88f, 0.8f, 0.58f), C(0.88f, 0.8f, 0.58f)),
			new HayKindDefinition("Bumblebee hay", HayKindLook.Striped, C(0.96f, 0.8f, 0.2f), C(0.16f, 0.13f, 0.1f)),
			new HayKindDefinition("Pine hay", HayKindLook.Plain, C(0.22f, 0.42f, 0.28f), C(0.22f, 0.42f, 0.28f)),
			new HayKindDefinition("Cherry hay", HayKindLook.Plain, C(0.66f, 0.14f, 0.2f), C(0.66f, 0.14f, 0.2f)),
			new HayKindDefinition("Cream hay", HayKindLook.Plain, C(0.95f, 0.9f, 0.74f), C(0.95f, 0.9f, 0.74f)),
			new HayKindDefinition("Honey hay", HayKindLook.Plain, C(0.94f, 0.6f, 0.14f), C(0.94f, 0.6f, 0.14f)),
			new HayKindDefinition("Cocoa hay", HayKindLook.Plain, C(0.42f, 0.26f, 0.16f), C(0.42f, 0.26f, 0.16f)),
			new HayKindDefinition("Two-tone hay", HayKindLook.TwoTone, C(0.92f, 0.72f, 0.3f), C(0.48f, 0.66f, 0.4f)),
			new HayKindDefinition("Frosted hay", HayKindLook.Frosted, C(0.78f, 0.76f, 0.66f), C(0.9f, 0.96f, 1f)),
			new HayKindDefinition("Snow hay", HayKindLook.Speckled, C(0.92f, 0.94f, 0.96f), C(0.72f, 0.82f, 0.94f)),
			new HayKindDefinition("Quail hay", HayKindLook.Speckled, C(0.9f, 0.84f, 0.7f), C(0.46f, 0.32f, 0.2f)),
			new HayKindDefinition("Moss hay", HayKindLook.Speckled, C(0.48f, 0.56f, 0.26f), C(0.28f, 0.36f, 0.14f)),
			new HayKindDefinition("Tiger hay", HayKindLook.Striped, C(0.92f, 0.52f, 0.14f), C(0.16f, 0.12f, 0.1f)),
			new HayKindDefinition("Thunder hay", HayKindLook.Thunder, C(0.34f, 0.38f, 0.48f), C(1f, 0.86f, 0.3f), 0.14f),
			new HayKindDefinition("Charred hay", HayKindLook.Charred, C(0.46f, 0.3f, 0.18f), C(0.13f, 0.11f, 0.1f)),
			new HayKindDefinition("Moonlight hay", HayKindLook.Speckled, C(0.76f, 0.8f, 0.92f), C(0.97f, 0.97f, 1f), 0.14f),
			new HayKindDefinition("Rainbow hay", HayKindLook.Rainbow, C(0.86f, 0.36f, 0.36f), C(0.58f, 0.44f, 0.84f), 0.2f),
			new HayKindDefinition("Ember hay", HayKindLook.Ember, C(0.18f, 0.14f, 0.13f), C(1f, 0.52f, 0.16f), 0.45f),
			new HayKindDefinition("Starlight hay", HayKindLook.Starlight, C(0.12f, 0.16f, 0.36f), C(1f, 0.97f, 0.86f), 0.3f)
		};

		public const int Count = 47;

		public static readonly string[] Names = CopyNames();

		public const string OutlineResource = "NeedleTypes/HayCollectionOutline";

		public const string GenericIcon = "HayKind0";

		public const int TextureWidth = 32;

		public const int TextureHeight = 128;

		private static Mesh pieceMesh;

		private static readonly Material[] materials = new Material[47];

		private static readonly Material[][] materialArrays = new Material[47][];

		private static readonly Color[] RainbowBands = new Color[6]
		{
			new Color(0.86f, 0.36f, 0.36f),
			new Color(0.92f, 0.62f, 0.3f),
			new Color(0.92f, 0.84f, 0.36f),
			new Color(0.48f, 0.76f, 0.42f),
			new Color(0.36f, 0.62f, 0.84f),
			new Color(0.58f, 0.44f, 0.84f)
		};

		public static bool Presented => NeedleStackLook.Active;

		public static Mesh PieceMesh
		{
			get
			{
				if (global::RecoveryArt.Ready) return global::RecoveryGrass.PickupMesh;
				if (pieceMesh != null)
				{
					return pieceMesh;
				}
				pieceMesh = UnityEngine.Object.Instantiate(NeedleStackLook.HayPieceMesh);
				pieceMesh.name = "Runtime Hay Kind Piece";
				pieceMesh.hideFlags = HideFlags.HideAndDontSave;
				Vector3[] vertices = pieceMesh.vertices;
				Vector2[] array = new Vector2[vertices.Length];
				for (int i = 0; i < vertices.Length; i++)
				{
					array[i] = new Vector2(Mathf.Repeat(Mathf.Atan2(vertices[i].y, vertices[i].x) / (MathF.PI * 2f), 1f), Mathf.Clamp01(vertices[i].z + 0.5f));
				}
				pieceMesh.uv = array;
				return pieceMesh;
			}
		}

		private static Color C(float r, float g, float b)
		{
			return new Color(r, g, b, 1f);
		}

		public static bool Shows(int type)
		{
			if (Presented)
			{
				return (uint)type < 47u;
			}
			return false;
		}

		public static HayKindDefinition Definition(int type)
		{
			return Definitions[((uint)type < 47u) ? type : 0];
		}

		public static string Name(int type)
		{
			return GameLocalization.Text(Names[((uint)type < 47u) ? type : 0]);
		}

		public static string IconName(int type)
		{
			return "HayKind" + (((uint)type < 47u) ? type : 0);
		}

		public static string IconResource(int type)
		{
			return "NeedleInAHaystack/ToolIcons/" + IconName(type);
		}

		public static bool IsRareKind(int type)
		{
			return NeedleCollectionPolicy.TypeWeight(type) < 100;
		}

		public static string LockerName(int rarity)
		{
			return Mathf.Clamp(rarity, 0, 3) switch
			{
				1 => "Rare special hay", 
				2 => "Legendary special hay", 
				3 => "Exclusive special hay", 
				_ => "Common special hay", 
			};
		}

		private static string[] CopyNames()
		{
			string[] array = new string[Definitions.Length];
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = Definitions[i].Name;
			}
			return array;
		}

		public static Material Material(int type)
		{
			int num = (((uint)type < 47u) ? type : 0);
			if (materials[num] != null)
			{
				return materials[num];
			}
			HayKindDefinition kind = Definitions[num];
			Texture2D texture2D = new Texture2D(32, 128, TextureFormat.RGBA32, mipChain: true)
			{
				name = "Runtime Hay Kind " + num,
				hideFlags = HideFlags.HideAndDontSave,
				wrapModeU = TextureWrapMode.Repeat,
				wrapModeV = TextureWrapMode.Clamp,
				filterMode = FilterMode.Bilinear
			};
			texture2D.SetPixels32(Paint(kind, num));
			texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
			Material material = new Material(HayStrandVisualResources.StrawHayMaterial)
			{
				name = "Runtime Hay Kind " + num + " " + kind.Name,
				hideFlags = HideFlags.HideAndDontSave,
				enableInstancing = true
			};
			material.color = Color.white;
			if (material.HasProperty("_BaseColor"))
			{
				material.SetColor("_BaseColor", Color.white);
			}
			if (material.HasProperty("_BaseMap"))
			{
				material.SetTexture("_BaseMap", texture2D);
			}
			if (material.HasProperty("_MainTex"))
			{
				material.SetTexture("_MainTex", texture2D);
			}
			if (material.HasProperty("_Smoothness"))
			{
				material.SetFloat("_Smoothness", 0f);
			}
			if (material.HasProperty("_Metallic"))
			{
				material.SetFloat("_Metallic", 0f);
			}
			if (material.HasProperty("_EmissionColor"))
			{
				material.SetColor("_EmissionColor", (kind.Glow > 0f) ? (Color.white * kind.Glow) : Color.black);
				if (kind.Glow > 0f && material.HasProperty("_EmissionMap"))
				{
					material.SetTexture("_EmissionMap", texture2D);
				}
			}
			return materials[num] = material;
		}

		public static Material[] MaterialArray(int type)
		{
			int num = (((uint)type < 47u) ? type : 0);
			Material[][] array = materialArrays;
			int num2 = num;
			object obj = array[num2];
			if (obj == null)
			{
				Material[] obj2 = new Material[1] { Material(num) };
				Material[] array2 = obj2;
				array[num2] = obj2;
				obj = array2;
			}
			return (Material[])obj;
		}

		public static Color32[] Paint(HayKindDefinition kind, int seed)
		{
			Color32[] array = new Color32[4096];
			for (int i = 0; i < 128; i++)
			{
				for (int j = 0; j < 32; j++)
				{
					float u = ((float)j + 0.5f) / 32f;
					float t = ((float)i + 0.5f) / 128f;
					Color color = LookAt(kind, u, t, j, i, seed);
					float num = Hash(j, i / 18, seed + 17) - 0.5f;
					float num2 = Hash(j, i, seed + 31) - 0.5f;
					float num3 = 1f + num * 0.08f + num2 * 0.04f;
					color = new Color(Mathf.Clamp01(color.r * num3), Mathf.Clamp01(color.g * num3), Mathf.Clamp01(color.b * num3), 1f);
					array[i * 32 + j] = color;
				}
			}
			return array;
		}

		private static Color LookAt(HayKindDefinition kind, float u, float t, int x, int y, int seed)
		{
			switch (kind.Look)
			{
			case HayKindLook.Tipped:
				return Color.Lerp(kind.Base, kind.Accent, SmoothStep(0.7f, 0.9f, t));
			case HayKindLook.TwoTone:
				return Color.Lerp(kind.Base, kind.Accent, SmoothStep(0.44f, 0.56f, t));
			case HayKindLook.Gradient:
				if (!(t < 0.5f))
				{
					return Color.Lerp(kind.Middle, kind.Accent, SmoothStep(0.5f, 1f, t));
				}
				return Color.Lerp(kind.Base, kind.Middle, SmoothStep(0f, 0.5f, t));
			case HayKindLook.Striped:
			{
				float v2 = Mathf.Repeat(t * 5f, 1f);
				return Color.Lerp(kind.Base, kind.Accent, SmoothStep(0.4f, 0.5f, v2) * (1f - SmoothStep(0.9f, 1f, v2)));
			}
			case HayKindLook.Speckled:
				return Color.Lerp(kind.Base, kind.Accent, 0.85f * Speck(0.45f, 3, 1.5f));
			case HayKindLook.Frosted:
			{
				float num5 = Mathf.Max(SmoothStep(0.55f, 1f, t), 1f - SmoothStep(0f, 0.45f, t));
				return Color.Lerp(Color.Lerp(kind.Base, kind.Accent, num5 * 0.75f), kind.Accent, Speck(0.6f * num5, 5, 1.2f));
			}
			case HayKindLook.Charred:
			{
				float t3 = Mathf.Max(SmoothStep(0.62f, 1f, t), 1f - SmoothStep(0f, 0.38f, t));
				return Color.Lerp(Color.Lerp(kind.Base, kind.Accent, t3), kind.Accent, 0.7f * Speck(0.3f, 7, 1.1f));
			}
			case HayKindLook.Ember:
			{
				float t2 = Mathf.Max(SmoothStep(0.78f, 1f, t), 1f - SmoothStep(0f, 0.22f, t));
				return Color.Lerp(Color.Lerp(kind.Base, kind.Accent, t2), kind.Accent, 0.75f * Speck(0.22f, 11, 1.1f));
			}
			case HayKindLook.Rainbow:
			{
				float num2 = t * (float)RainbowBands.Length;
				int num3 = Mathf.Min(RainbowBands.Length - 1, (int)num2);
				int num4 = Mathf.Min(RainbowBands.Length - 1, num3 + 1);
				return Color.Lerp(RainbowBands[num3], RainbowBands[num4], SmoothStep(0.75f, 1f, num2 - (float)num3));
			}
			case HayKindLook.Starlight:
				return Color.Lerp(Color.Lerp(Color.Lerp(kind.Base, kind.Base * 1.6f, 1f - Mathf.Abs(t - 0.5f) * 2f), kind.Accent, 0.6f * Speck(0.35f, 13, 1f)), kind.Accent, Speck(0.12f, 19, 1.4f));
			case HayKindLook.Aurora:
			{
				float num = 0.5f + 0.5f * Mathf.Sin(t * MathF.PI * 3f + u * MathF.PI * 2f);
				return Color.Lerp(Color.Lerp(kind.Base, kind.Middle, SmoothStep(0f, 0.6f, t)), kind.Accent, num * SmoothStep(0.15f, 1f, t));
			}
			case HayKindLook.Thunder:
			{
				float v = Mathf.Abs(Mathf.Repeat(t * 4f + 0.08f * Mathf.Abs(u - 0.5f), 1f) - 0.5f);
				return Color.Lerp(kind.Base, kind.Accent, 1f - SmoothStep(0.02f, 0.06f, v));
			}
			default:
				return kind.Base;
			}
			static float SmoothStep(float a, float b, float value)
			{
				return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, value));
			}
			float Speck(float density, int salt, float radius)
			{
				float num6 = 0f;
				float num7 = (float)x + 0.5f;
				float num8 = (float)y + 0.5f;
				for (int i = -1; i <= 1; i++)
				{
					for (int j = -1; j <= 1; j++)
					{
						int num9 = x / 4 + j;
						int num10 = y / 6 + i;
						int x2 = (num9 % 8 + 8) % 8;
						if (!(Hash(x2, num10, seed + salt) >= density))
						{
							float num11 = (float)(num9 * 4) + 0.5f + Hash(x2, num10, seed + salt + 1) * 3f;
							float num12 = (float)(num10 * 6) + 0.5f + Hash(x2, num10, seed + salt + 2) * 5f;
							float num13 = radius * (0.7f + 0.6f * Hash(x2, num10, seed + salt + 3));
							float v3 = Mathf.Sqrt((num7 - num11) * (num7 - num11) + (num8 - num12) * (num8 - num12));
							num6 = Mathf.Max(num6, 1f - SmoothStep(num13 - 0.9f, num13 + 0.4f, v3));
						}
					}
				}
				return num6;
			}
		}

		private static float Hash(int x, int y, int seed)
		{
			int num = (x * -1918454973) ^ (y * -669632447) ^ (seed * -887442657);
			uint num2 = ((uint)num ^ ((uint)num >> 15)) * 739982445;
			uint num3 = (num2 ^ (num2 >> 12)) * 695872825;
			return (float)((num3 ^ (num3 >> 15)) & 0xFFFFFF) / 16777216f;
		}
	}
}
