using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public static class ConveyorBeltVisualFactory
	{
		private const string BeltMaterialResourcePath = "NeedleInAHaystack/Materials/ConveyorBeltAnimated";

		private const string PropTextureMaterialRoot = "NeedleInAHaystack/Materials/PropTexturePass/";

		public const float Length = 5.8f;

		public const float HalfLength = 2.9f;

		public const float CornerTangentInset = 0.68f;

		public const float CornerMinimumTurnAngle = 62f;

		public const float CornerMaximumTurnAngle = 172f;

		public static readonly Vector3 PlacementBoundsCenter = new Vector3(0f, 0.26f, 0f);

		public static readonly Vector3 PlacementBoundsSize = new Vector3(1.18f, 0.52f, 5.92f);

		public static readonly Vector3 ColliderCenter = new Vector3(0f, 0.39f, 0f);

		public static readonly Vector3 ColliderSize = new Vector3(0.96f, 0.1f, 5.84f);

		public const float DeckTopHeight = 0.44f;

		public static readonly Vector3 SeamColliderSize = new Vector3(0.96f, 0.06f, 0.34f);

		public static readonly Vector3 SeamColliderCenter = new Vector3(0f, 0.41f, 0f);

		public static readonly Vector3 FoldedBlueprintColliderCenter = new Vector3(0f, 0.055f, 0f);

		public static readonly Vector3 FoldedBlueprintColliderSize = new Vector3(0.4f, 0.12f, 0.3f);

		private static Material frameMaterial;

		private static Material beltMaterial;

		private static Material blueprintBeltMaterial;

		private static Material railCapMaterial;

		private static Material blueprintMaterial;

		private static Material validGhostMaterial;

		private static Material invalidGhostMaterial;

		private static Texture2D blueprintGridTexture;

		private static Material FrameMaterial
		{
			get
			{
				object obj = frameMaterial;
				if (obj == null)
				{
					obj = global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/PropTexturePass/ConveyorFrameTextured") ?? CreateOpaque("Conveyor Frame Charcoal", new Color(0.035f, 0.045f, 0.055f));
					frameMaterial = (Material)obj;
				}
				return (Material)obj;
			}
		}

		private static Material BeltMaterial
		{
			get
			{
				object obj = beltMaterial;
				if (obj == null)
				{
					obj = global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/ConveyorBeltAnimated") ?? CreateAnimatedBeltFallback();
					beltMaterial = (Material)obj;
				}
				return (Material)obj;
			}
		}

		internal static Material CornerBeltMaterial => BeltMaterial;

		internal static Material CornerFrameMaterial => FrameMaterial;

		private static Material BlueprintBeltMaterial => blueprintBeltMaterial ?? (blueprintBeltMaterial = CreateOpaque("Conveyor Blueprint Charcoal Belt", new Color(0.035f, 0.045f, 0.055f)));

		private static Material RailCapMaterial
		{
			get
			{
				object obj = railCapMaterial;
				if (obj == null)
				{
					obj = global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/PropTexturePass/ConveyorRailTextured") ?? CreateOpaque("Conveyor Soft Steel Rail", new Color(0.52f, 0.57f, 0.58f));
					railCapMaterial = (Material)obj;
				}
				return (Material)obj;
			}
		}

		internal static Material CornerRailMaterial => RailCapMaterial;

		private static Material BlueprintMaterial => blueprintMaterial ?? (blueprintMaterial = CreateBlueprintMaterial());

		private static Material ValidGhostMaterial => validGhostMaterial ?? (validGhostMaterial = CreateGhost("Valid Conveyor Placement", new Color(0.18f, 1f, 0.32f, 0.48f)));

		private static Material InvalidGhostMaterial => invalidGhostMaterial ?? (invalidGhostMaterial = CreateGhost("Invalid Conveyor Placement", new Color(1f, 0.16f, 0.12f, 0.48f)));

		private static Texture2D BlueprintGridTexture
		{
			get
			{
				if (blueprintGridTexture != null)
				{
					return blueprintGridTexture;
				}
				Texture2D texture2D = new Texture2D(64, 64, TextureFormat.RGBA32, mipChain: false, linear: true)
				{
					name = "Conveyor Blueprint Grid",
					wrapMode = TextureWrapMode.Repeat,
					filterMode = FilterMode.Point,
					hideFlags = HideFlags.HideAndDontSave
				};
				Color color = new Color(0.075f, 0.31f, 0.48f, 1f);
				Color color2 = new Color(0.3f, 0.61f, 0.7f, 1f);
				Color color3 = new Color(0.55f, 0.82f, 0.86f, 1f);
				Color[] array = new Color[4096];
				for (int i = 0; i < 64; i++)
				{
					for (int j = 0; j < 64; j++)
					{
						bool flag = j % 32 == 0 || i % 32 == 0;
						bool flag2 = j % 8 == 0 || i % 8 == 0;
						array[i * 64 + j] = (flag ? color3 : (flag2 ? color2 : color));
					}
				}
				texture2D.SetPixels(array);
				texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
				blueprintGridTexture = texture2D;
				return blueprintGridTexture;
			}
		}

		public static GameObject CreateBeltVisual(bool ghost = false)
		{
			GameObject gameObject = new GameObject(ghost ? "Conveyor Placement Preview" : "Conveyor Belt");
			Material material = (ghost ? ValidGhostMaterial : FrameMaterial);
			Material material2 = (ghost ? ValidGhostMaterial : BeltMaterial);
			Material material3 = (ghost ? ValidGhostMaterial : RailCapMaterial);
			AddPart(gameObject.transform, "Left Frame Charcoal", PrimitiveType.Cube, new Vector3(-0.55f, 0.25f, 0f), new Vector3(0.08f, 0.34f, 5.82f), material);
			AddPart(gameObject.transform, "Right Frame Charcoal", PrimitiveType.Cube, new Vector3(0.55f, 0.25f, 0f), new Vector3(0.08f, 0.34f, 5.82f), material);
			AddPart(gameObject.transform, "Left Rail Soft Steel", PrimitiveType.Cube, new Vector3(-0.55f, 0.43f, 0f), new Vector3(0.08f, 0.075f, 5.82f), material3);
			AddPart(gameObject.transform, "Right Rail Soft Steel", PrimitiveType.Cube, new Vector3(0.55f, 0.43f, 0f), new Vector3(0.08f, 0.075f, 5.82f), material3);
			AddPart(gameObject.transform, "Moving Belt", PrimitiveType.Cube, new Vector3(0f, 0.39f, 0f), new Vector3(1.04f, 0.1f, 5.84f), material2);
			for (int i = 0; i < 15; i++)
			{
				float z = Mathf.Lerp(-2.68f, 2.68f, (float)i / 14f);
				AddPart(gameObject.transform, $"Roller {i + 1}", PrimitiveType.Cylinder, new Vector3(0f, 0.31f, z), new Vector3(0.075f, 0.47f, 0.075f), material3, Quaternion.Euler(0f, 0f, 90f));
			}
			if (ghost)
			{
				gameObject.AddComponent<ConveyorGhostFeedback>().Initialize(ValidGhostMaterial);
			}
			return gameObject;
		}

		public static GameObject CreateTJunctionVisual(bool ghost = false)
		{
			GameObject gameObject = new GameObject(ghost ? "T-junction Conveyor Placement Preview" : "T-junction Conveyor");
			Material material = (ghost ? ValidGhostMaterial : FrameMaterial);
			Material material2 = (ghost ? ValidGhostMaterial : BeltMaterial);
			Material material3 = (ghost ? ValidGhostMaterial : RailCapMaterial);
			AddPart(gameObject.transform, "Main Moving Belt", PrimitiveType.Cube, new Vector3(0f, 0.39f, 0f), new Vector3(1.04f, 0.1f, 4.04f), material2, Quaternion.Euler(0f, 90f, 0f));
			AddPart(gameObject.transform, "Stem Moving Belt", PrimitiveType.Cube, new Vector3(0f, 0.39f, -1.27f), new Vector3(1.04f, 0.1f, 1.5f), material2);
			AddPart(gameObject.transform, "Main North Frame", PrimitiveType.Cube, new Vector3(0f, 0.25f, 0.55f), new Vector3(4.06f, 0.34f, 0.08f), material);
			AddPart(gameObject.transform, "Main North Rail", PrimitiveType.Cube, new Vector3(0f, 0.43f, 0.55f), new Vector3(4.06f, 0.075f, 0.08f), material3);
			int[] array = new int[2] { -1, 1 };
			foreach (int num in array)
			{
				AddPart(gameObject.transform, "Main South Frame", PrimitiveType.Cube, new Vector3((float)num * 1.28f, 0.25f, -0.55f), new Vector3(1.44f, 0.34f, 0.08f), material);
				AddPart(gameObject.transform, "Main South Rail", PrimitiveType.Cube, new Vector3((float)num * 1.28f, 0.43f, -0.55f), new Vector3(1.44f, 0.075f, 0.08f), material3);
				AddPart(gameObject.transform, "Stem Frame", PrimitiveType.Cube, new Vector3((float)num * 0.55f, 0.25f, -1.28f), new Vector3(0.08f, 0.34f, 1.44f), material);
				AddPart(gameObject.transform, "Stem Rail", PrimitiveType.Cube, new Vector3((float)num * 0.55f, 0.43f, -1.28f), new Vector3(0.08f, 0.075f, 1.44f), material3);
			}
			for (int j = 0; j < 11; j++)
			{
				AddPart(gameObject.transform, $"Main Roller {j + 1}", PrimitiveType.Cylinder, new Vector3(Mathf.Lerp(-1.8f, 1.8f, (float)j / 10f), 0.31f, 0f), new Vector3(0.075f, 0.47f, 0.075f), material3, Quaternion.Euler(90f, 0f, 0f));
			}
			for (int k = 0; k < 4; k++)
			{
				AddPart(gameObject.transform, $"Stem Roller {k + 1}", PrimitiveType.Cylinder, new Vector3(0f, 0.31f, Mathf.Lerp(-1.8f, -0.72f, (float)k / 3f)), new Vector3(0.075f, 0.47f, 0.075f), material3, Quaternion.Euler(0f, 0f, 90f));
			}
			if (!ghost)
			{
				ConveyorContinuousDeck.CreateTJunction(gameObject.transform);
			}
			else
			{
				gameObject.AddComponent<ConveyorGhostFeedback>().Initialize(ValidGhostMaterial);
			}
			return gameObject;
		}

		public static GameObject CreateEquippedBlueprintVisual()
		{
			GameObject gameObject = new GameObject("Equipped Conveyor Blueprint");
			AddPart(gameObject.transform, "Thin Blueprint Sheet", PrimitiveType.Cube, Vector3.zero, new Vector3(0.78f, 0.01f, 0.52f), BlueprintMaterial);
			AddBlueprintFoldLine(gameObject.transform, new Vector3(0f, 0.006f, 0f), new Vector3(0.01f, 0.003f, 0.5f));
			AddBlueprintFoldLine(gameObject.transform, new Vector3(0f, 0.006f, 0f), new Vector3(0.76f, 0.003f, 0.01f));
			return gameObject;
		}

		public static GameObject CreateFoldedBlueprintVisual()
		{
			GameObject gameObject = new GameObject("Folded Conveyor Blueprint");
			AddPart(gameObject.transform, "Folded Blueprint Bottom", PrimitiveType.Cube, new Vector3(0.012f, 0.018f, 0.006f), new Vector3(0.36f, 0.028f, 0.26f), BlueprintMaterial, Quaternion.Euler(0f, 2.5f, 0f));
			AddPart(gameObject.transform, "Folded Blueprint Top", PrimitiveType.Cube, new Vector3(-0.01f, 0.05f, -0.004f), new Vector3(0.35f, 0.026f, 0.25f), BlueprintMaterial, Quaternion.Euler(0f, -2f, 0f));
			AddBlueprintFoldLine(gameObject.transform, new Vector3(0f, 0.065f, 0f), new Vector3(0.008f, 0.003f, 0.235f));
			return gameObject;
		}

		public static GameObject CreateBlueprintVisual()
		{
			return CreateEquippedBlueprintVisual();
		}

		private static void AddBlueprintFoldLine(Transform parent, Vector3 position, Vector3 scale)
		{
			AddPart(parent, "Blueprint Fold Line", PrimitiveType.Cube, position, scale, BlueprintBeltMaterial);
		}

		public static void SetGhostValidity(GameObject root, bool valid)
		{
			if (root == null)
			{
				return;
			}
			Material material = (valid ? ValidGhostMaterial : InvalidGhostMaterial);
			ConveyorGhostFeedback component = root.GetComponent<ConveyorGhostFeedback>();
			if (component != null)
			{
				component.SetValidityMaterial(material);
				return;
			}
			Renderer[] componentsInChildren = root.GetComponentsInChildren<Renderer>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].sharedMaterial = material;
			}
		}

		private static void AddPart(Transform parent, string name, PrimitiveType primitive, Vector3 position, Vector3 scale, Material material, Quaternion? rotation = null)
		{
			GameObject gameObject = GameObject.CreatePrimitive(primitive);
			gameObject.name = name;
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.transform.localPosition = position;
			gameObject.transform.localRotation = rotation ?? Quaternion.identity;
			gameObject.transform.localScale = scale;
			if (gameObject.TryGetComponent<Collider>(out var component))
			{
				component.enabled = false;
				if (Application.isPlaying)
				{
					Object.Destroy(component);
				}
				else
				{
					Object.DestroyImmediate(component);
				}
			}
			if (gameObject.TryGetComponent<Renderer>(out var component2))
			{
				component2.sharedMaterial = material;
			}
		}

		internal static Material ResolveCornerGhostMaterial(bool valid)
		{
			if (!valid)
			{
				return InvalidGhostMaterial;
			}
			return ValidGhostMaterial;
		}

		private static Material CreateOpaque(string name, Color color)
		{
			Material material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"))
			{
				name = name,
				color = color,
				hideFlags = HideFlags.HideAndDontSave
			};
			if (material.HasProperty("_BaseColor"))
			{
				material.SetColor("_BaseColor", color);
			}
			if (material.HasProperty("_Metallic"))
			{
				material.SetFloat("_Metallic", 0f);
			}
			if (material.HasProperty("_Smoothness"))
			{
				material.SetFloat("_Smoothness", 0.035f);
			}
			return material;
		}

		private static Material CreateBlueprintMaterial()
		{
			Material material = CreateOpaque("Conveyor Blueprint Grid Paper", new Color(0.075f, 0.31f, 0.48f));
			Texture2D value = (Texture2D)(material.mainTexture = BlueprintGridTexture);
			material.mainTextureScale = new Vector2(4f, 3f);
			if (material.HasProperty("_BaseMap"))
			{
				material.SetTexture("_BaseMap", value);
			}
			return material;
		}

		private static Material CreateAnimatedBeltFallback()
		{
			Shader shader = Shader.Find("Needle in a Haystack/Animated Conveyor Belt");
			if (shader == null)
			{
				return CreateOpaque("Conveyor Charcoal Belt Fallback", new Color(0.035f, 0.045f, 0.055f));
			}
			Material material = new Material(shader);
			material.name = "Conveyor Animated Rubber Belt (Runtime Fallback)";
			material.hideFlags = HideFlags.HideAndDontSave;
			material.SetColor("_BaseColor", new Color(0.035f, 0.045f, 0.055f, 1f));
			material.SetColor("_GrooveColor", new Color(0.012f, 0.016f, 0.02f, 1f));
			material.SetFloat("_GrooveCount", 34f);
			material.SetFloat("_GrooveWidth", 0.055f);
			material.SetFloat("_ScrollSpeed", 1.45f);
			material.SetFloat("_Smoothness", 0f);
			return material;
		}

		private static Material CreateGhost(string name, Color color)
		{
			Material material = CreateOpaque(name, color);
			material.renderQueue = 3050;
			if (material.HasProperty("_Surface"))
			{
				material.SetFloat("_Surface", 1f);
			}
			if (material.HasProperty("_ZWrite"))
			{
				material.SetFloat("_ZWrite", 0f);
			}
			material.SetInt("_SrcBlend", 5);
			material.SetInt("_DstBlend", 10);
			material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			return material;
		}
	}
}
