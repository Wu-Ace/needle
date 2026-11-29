using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal static class IndustrialLightVisual
	{
		internal const string ModelName = "Industrial light model";

		internal const string CollisionName = "Industrial light collision";

		internal const string PaintResource = "Structures/IndustrialLightPaint";

		private const string BodyMaterialPath = "MachineRemakes/Materials/MachineBody";

		private const string LitMaterialPath = "MachineRemakes/Materials/MachineLampLit";

		private const string SteelMaterialPath = "MachineRemakes/Materials/MachineTrim";

		private static readonly Color FallbackSteel = new Color(0.52f, 0.57f, 0.58f);

		private static readonly Color FallbackBody = new Color(0.82f, 0.42f, 0.05f);

		private static readonly Color FallbackGlass = new Color(1f, 0.96f, 0.86f);

		private static Material body;

		private static Material lit;

		private static Material fallbackBody;

		private static Material fallbackGlass;

		private static Material fallbackGlassLit;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			body = (lit = (fallbackBody = (fallbackGlass = (fallbackGlassLit = null))));
		}

		internal static GameObject Create()
		{
			GameObject gameObject = new GameObject("Industrial light visual");
			GameObject gameObject2 = global::RecoveryArt.LoadModel("Structures/IndustrialLight");
			if (gameObject2 != null)
			{
				Transform transform = new GameObject("Industrial light model").transform;
				transform.SetParent(gameObject.transform, worldPositionStays: false);
				transform.localPosition = IndustrialLightPolicy.ModelOffset;
				transform.localScale = Vector3.one * 11.751171f;
				GameObject gameObject3 = Object.Instantiate(gameObject2, transform, worldPositionStays: false);
				gameObject3.name = "Imported industrial light";
				Restyle(gameObject3);
				Collider[] componentsInChildren = gameObject3.GetComponentsInChildren<Collider>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					Retire(componentsInChildren[i]);
				}
			}
			else
			{
				BuildFallback(gameObject.transform);
			}
			BuildCollision(gameObject.transform);
			gameObject.AddComponent<IndustrialLightLamp>();
			return gameObject;
		}

		internal static Material LitFor(Material unlit)
		{
			if (unlit == null)
			{
				return null;
			}
			if (unlit == body)
			{
				if (!(lit != null) || !(lit != body))
				{
					return null;
				}
				return lit;
			}
			if (unlit == fallbackGlass)
			{
				return fallbackGlassLit;
			}
			return null;
		}

		private static void Restyle(GameObject model)
		{
			Renderer[] componentsInChildren = model.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				Material[] sharedMaterials = renderer.sharedMaterials;
				Material material = Body((sharedMaterials.Length != 0) ? sharedMaterials[0] : null);
				for (int j = 0; j < sharedMaterials.Length; j++)
				{
					sharedMaterials[j] = material;
				}
				if (material != null)
				{
					renderer.sharedMaterials = sharedMaterials;
				}
				renderer.shadowCastingMode = ShadowCastingMode.On;
				renderer.receiveShadows = true;
			}
		}

		private static Material Body(Material imported)
		{
			if (body != null)
			{
				return body;
			}
			Texture texture = Resources.Load<Texture2D>("Structures/IndustrialLightPaint");
			if (texture == null)
			{
				texture = Map(imported, "baseColorTexture", "_BaseMap", "_MainTex", "_BaseColorMap");
			}
			Texture texture2 = Map(imported, "emissiveTexture", "_EmissionMap", "_EmissiveColorMap");
			Material material = global::RecoveryArt.LoadMaterial("MachineRemakes/Materials/MachineBody");
			if (material == null)
			{
				return body = (lit = imported);
			}
			body = Styled(material, texture, "Industrial light (runtime)");
			Material material2 = global::RecoveryArt.LoadMaterial("MachineRemakes/Materials/MachineLampLit");
			if (material2 == null || texture2 == null)
			{
				lit = body;
				return body;
			}
			lit = Styled(material2, texture, "Industrial light lit (runtime)");
			lit.EnableKeyword("_EMISSION");
			lit.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
			lit.SetTexture("_EmissionMap", texture2);
			lit.SetColor("_EmissionColor", IndustrialLightPolicy.LensGlow.linear * 6f);
			return body;
		}

		private static Material Styled(Material template, Texture colour, string name)
		{
			Material material = new Material(template)
			{
				name = name,
				hideFlags = HideFlags.DontSave
			};
			if (colour != null && material.HasProperty("_BaseMap"))
			{
				material.SetTexture("_BaseMap", colour);
				material.SetTextureScale("_BaseMap", Vector2.one);
				material.SetTextureOffset("_BaseMap", Vector2.zero);
				material.SetColor("_BaseColor", Color.white);
			}
			if (material.HasProperty("_Cull"))
			{
				material.SetFloat("_Cull", 0f);
			}
			return material;
		}

		private static Texture Map(Material imported, params string[] properties)
		{
			if (imported == null)
			{
				return null;
			}
			foreach (string name in properties)
			{
				if (imported.HasProperty(name))
				{
					Texture texture = imported.GetTexture(name);
					if ((object)texture != null && texture != null)
					{
						return texture;
					}
				}
			}
			return null;
		}

		private static void BuildCollision(Transform root)
		{
			Transform transform = new GameObject("Industrial light collision").transform;
			transform.SetParent(root, worldPositionStays: false);
			Vector2 legHub = IndustrialLightPolicy.LegHub;
			Vector2 legFoot = IndustrialLightPolicy.LegFoot;
			float num = 0.09f;
			for (int i = 0; i < 4; i++)
			{
				Quaternion quaternion = Quaternion.Euler(0f, (float)i * 90f, 0f);
				Vector3 vector = quaternion * new Vector3(0f, legHub.y, legHub.x);
				Vector3 vector2 = quaternion * new Vector3(0f, legFoot.y, legFoot.x);
				Vector3 toDirection = vector2 - vector;
				Box(transform, "Industrial light leg", (vector + vector2) * 0.5f, new Vector3(num, toDirection.magnitude, num), Quaternion.FromToRotation(Vector3.up, toDirection));
			}
			float num2 = 1.671f;
			float num3 = 0.14f;
			Box(transform, "Industrial light pole", new Vector3(0f, num2 * 0.5f, 0f), new Vector3(num3, num2, num3), Quaternion.identity);
			Box(transform, "Industrial light heads", IndustrialLightPolicy.HeadCentre, IndustrialLightPolicy.HeadSize, Quaternion.identity);
		}

		private static void Box(Transform parent, string name, Vector3 center, Vector3 size, Quaternion rotation)
		{
			Transform transform = new GameObject(name).transform;
			transform.SetParent(parent, worldPositionStays: false);
			transform.localPosition = center;
			transform.localRotation = rotation;
			transform.gameObject.AddComponent<BoxCollider>().size = size;
		}

		private static void BuildFallback(Transform root)
		{
			Material material = global::RecoveryArt.LoadMaterial("MachineRemakes/Materials/MachineTrim") ?? Plain("Industrial light steel (fallback)", FallbackSteel);
			if (fallbackBody == null)
			{
				fallbackBody = Plain("Industrial light heads (fallback)", FallbackBody);
			}
			float num = 1.671f;
			float num2 = 1.322f;
			Cube(root, "Industrial light stand", new Vector3(0f, num * 0.5f, 0f), new Vector3(0.09f, num, 0.09f), material);
			Cube(root, "Industrial light feet", new Vector3(0f, 0.04f, 0f), new Vector3(num2, 0.06f, 0.07f), material);
			Cube(root, "Industrial light feet", new Vector3(0f, 0.04f, 0f), new Vector3(0.07f, 0.06f, num2), material);
			Vector3 headSize = IndustrialLightPolicy.HeadSize;
			Cube(root, "Industrial light heads", IndustrialLightPolicy.HeadCentre - new Vector3(0f, 0f, 0.02f), headSize - new Vector3(0f, 0f, 0.04f), fallbackBody);
			Vector3 lensCentre = IndustrialLightPolicy.LensCentre;
			Cube(root, "Industrial light glass", new Vector3(lensCentre.x, lensCentre.y, 0.126f), new Vector3(headSize.x - 0.1f, 0.3f, 0.03f), FallbackGlassMaterial());
		}

		private static Material FallbackGlassMaterial()
		{
			if (fallbackGlass != null)
			{
				return fallbackGlass;
			}
			fallbackGlass = Plain("Industrial light glass (fallback)", FallbackGlass);
			Material material = global::RecoveryArt.LoadMaterial("MachineRemakes/Materials/MachineLampLit");
			if (material == null)
			{
				return fallbackGlass;
			}
			fallbackGlassLit = new Material(material)
			{
				name = "Industrial light glass lit (fallback)",
				hideFlags = HideFlags.DontSave
			};
			fallbackGlassLit.SetColor("_BaseColor", IndustrialLightPolicy.LensGlow);
			fallbackGlassLit.EnableKeyword("_EMISSION");
			fallbackGlassLit.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
			fallbackGlassLit.SetColor("_EmissionColor", IndustrialLightPolicy.LensGlow.linear * 6f);
			return fallbackGlass;
		}

		private static void Cube(Transform parent, string name, Vector3 center, Vector3 size, Material material)
		{
			GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
			gameObject.name = name;
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.transform.localPosition = center;
			gameObject.transform.localScale = size;
			Retire(gameObject.GetComponent<Collider>());
			MeshRenderer component = gameObject.GetComponent<MeshRenderer>();
			if (material != null)
			{
				component.sharedMaterial = material;
			}
		}

		private static Material Plain(string name, Color color)
		{
			Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
			material.name = name;
			material.hideFlags = HideFlags.DontSave;
			material.SetColor("_BaseColor", color);
			material.SetFloat("_Smoothness", 0.08f);
			return material;
		}

		internal static void Retire(Object value)
		{
			if (!(value == null))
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
	}
}
