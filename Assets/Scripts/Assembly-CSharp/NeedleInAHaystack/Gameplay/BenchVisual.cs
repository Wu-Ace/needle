using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal static class BenchVisual
	{
		internal const string ModelName = "Bench model";

		internal const string CollisionName = "Bench collision";

		private const string WoodMaterialPath = "NeedleInAHaystack/Materials/PropTexturePass/Wood_Market_Dark_Wood_Textured";

		private static readonly Color FallbackWood = new Color(0.396f, 0.294f, 0.22f);

		private static Material wood;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			wood = null;
		}

		internal static GameObject Create()
		{
			GameObject gameObject = new GameObject("Bench visual");
			GameObject gameObject2 = global::RecoveryArt.LoadModel("Structures/Bench");
			if (gameObject2 != null)
			{
				Transform transform = new GameObject("Bench model").transform;
				transform.SetParent(gameObject.transform, worldPositionStays: false);
				transform.localPosition = BenchPolicy.ModelOffset;
				transform.localScale = Vector3.one * 0.0028504105f;
				GameObject gameObject3 = Object.Instantiate(gameObject2, transform, worldPositionStays: false);
				gameObject3.name = "Imported bench";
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
			gameObject.AddComponent<BenchSeatPresentation>();
			return gameObject;
		}

		private static void Restyle(GameObject model)
		{
			Renderer[] componentsInChildren = model.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				Material[] sharedMaterials = renderer.sharedMaterials;
				Material material = Wood((sharedMaterials.Length != 0) ? sharedMaterials[0] : null);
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

		private static Material Wood(Material imported)
		{
			if (wood != null)
			{
				return wood;
			}
			Material material = global::RecoveryArt.LoadMaterial("NeedleInAHaystack/Materials/PropTexturePass/Wood_Market_Dark_Wood_Textured");
			if (material == null)
			{
				return imported;
			}
			wood = new Material(material)
			{
				name = "Wood_Bench_Textured (runtime)"
			};
			Texture texture = ColourMap(imported);
			if (texture != null)
			{
				wood.SetTexture("_BaseMap", texture);
				wood.SetColor("_BaseColor", Color.white);
			}
			else
			{
				wood.SetColor("_BaseColor", FallbackWood);
			}
			return wood;
		}

		private static Texture ColourMap(Material imported)
		{
			if (imported == null)
			{
				return null;
			}
			string[] array = new string[4] { "baseColorTexture", "_BaseMap", "_MainTex", "_BaseColorMap" };
			foreach (string name in array)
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
			return imported.mainTexture;
		}

		private static void BuildCollision(Transform root)
		{
			Transform transform = new GameObject("Bench collision").transform;
			transform.SetParent(root, worldPositionStays: false);
			float num = 0.05400002f;
			float z = 0.2446f;
			float num2 = 0.85300004f;
			for (int i = -1; i <= 1; i += 2)
			{
				Box(transform, "Bench plank", new Vector3(0f, 0.486f + num * 0.5f, (float)i * num2), new Vector3(1.8064f, num, z), Quaternion.identity);
			}
			float num3 = 0.0546f;
			Box(transform, "Table top", new Vector3(0f, 0.8586f + num3 * 0.5f, 0f), new Vector3(1.8042f, num3, 1.016f), Quaternion.identity);
			float num4 = 0.7544f;
			float x = 0.09960002f;
			float num5 = 0.68729997f;
			float num6 = 0.30045f;
			for (int j = -1; j <= 1; j += 2)
			{
				for (int k = -1; k <= 1; k += 2)
				{
					Vector3 vector = new Vector3((float)j * num4, 0f, (float)k * num5);
					Vector3 vector2 = new Vector3((float)j * num4, 0.8514f, (float)k * num6);
					Vector3 toDirection = vector2 - vector;
					float z2 = 0.107787214f / toDirection.magnitude;
					Box(transform, "A-frame leg", (vector + vector2) * 0.5f, new Vector3(x, toDirection.magnitude, z2), Quaternion.FromToRotation(Vector3.up, toDirection));
				}
			}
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
			Material material = Wood(null);
			float num = 0.85300004f;
			for (int i = -1; i <= 1; i += 2)
			{
				Plank(root, new Vector3(0f, 0.513f, (float)i * num), new Vector3(1.8064f, 0.05400002f, 0.2446f), material);
			}
			Plank(root, new Vector3(0f, 0.8859f, 0f), new Vector3(1.8042f, 0.0546f, 1.016f), material);
			for (int j = -1; j <= 1; j += 2)
			{
				Plank(root, new Vector3((float)j * 1.5088f * 0.5f, 0.4293f, 0f), new Vector3(0.09960002f, 0.8586f, 1.9644f), material);
			}
		}

		private static void Plank(Transform parent, Vector3 center, Vector3 size, Material material)
		{
			GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
			gameObject.name = "Bench plank (fallback)";
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.transform.localPosition = center;
			gameObject.transform.localScale = size;
			if (material != null)
			{
				gameObject.GetComponent<Renderer>().sharedMaterial = material;
			}
			Retire(gameObject.GetComponent<Collider>());
		}

		private static void Retire(Collider collider)
		{
			if (!(collider == null))
			{
				collider.enabled = false;
				if (Application.isPlaying)
				{
					Object.Destroy(collider);
				}
				else
				{
					Object.DestroyImmediate(collider);
				}
			}
		}
	}
}
