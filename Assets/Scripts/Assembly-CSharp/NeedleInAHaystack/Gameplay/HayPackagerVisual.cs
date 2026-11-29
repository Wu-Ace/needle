using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class HayPackagerVisual
	{
		private static Material cardboard;

		private static Material tape;

		private static Material orange;

		private static Material Matte(string name, Color color)
		{
			Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
			material.name = name;
			material.SetColor("_BaseColor", color);
			material.SetFloat("_Smoothness", 0.04f);
			return material;
		}

		private static void Materials()
		{
			if (cardboard == null)
			{
				cardboard = Matte("Hay box matte cardboard", new Color(0.48f, 0.3f, 0.14f));
			}
			if (tape == null)
			{
				tape = Matte("Hay box paper tape", new Color(0.72f, 0.59f, 0.36f));
			}
			if (orange == null)
			{
				orange = Matte("Packager machine orange", new Color(0.72f, 0.25f, 0.08f));
			}
		}

		private static GameObject Part(Transform parent, string name, Vector3 position, Vector3 size, Material material, bool solid)
		{
			GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
			gameObject.name = name;
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.transform.localPosition = position;
			gameObject.transform.localScale = size;
			gameObject.GetComponent<Renderer>().sharedMaterial = material;
			if (!solid)
			{
				Collider component = gameObject.GetComponent<Collider>();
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
			return gameObject;
		}

		internal static GameObject CreateBox()
		{
			Materials();
			GameObject gameObject = new GameObject("Packaged hay box");
			Part(gameObject.transform, "Cardboard", Vector3.zero, Vector3.one, cardboard, solid: false);
			Part(gameObject.transform, "Top paper seal", new Vector3(0f, 0.501f, 0f), new Vector3(0.16f, 0.006f, 1.005f), tape, solid: false);
			for (int i = -1; i <= 1; i += 2)
			{
				Part(gameObject.transform, "Folded paper seal", new Vector3(0f, 0.28f, (float)i * 0.501f), new Vector3(0.16f, 0.44f, 0.006f), tape, solid: false);
			}
			return gameObject;
		}

		internal static GameObject Create()
		{
			Materials();
			GameObject gameObject = new GameObject("Hay packager");
			GameObject gameObject2 = ConveyorBeltVisualFactory.CreateBeltVisual();
			gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
			gameObject2.transform.localScale = new Vector3(1f, 1f, 0.51724136f);
			BoxCollider boxCollider = gameObject2.AddComponent<BoxCollider>();
			boxCollider.center = new Vector3(0f, 0.39f, 0f);
			boxCollider.size = new Vector3(1.04f, 0.1f, 5.84f);
			boxCollider.sharedMaterial = ConveyorContinuousDeck.DeckMaterial;
			for (int i = -1; i <= 1; i += 2)
			{
				Part(gameObject.transform, "Packing arch upright", new Vector3((float)i * 1.08f, 1.4f, 0f), new Vector3(0.3f, 2.1f, 0.65f), orange, solid: true);
			}
			Part(gameObject.transform, "Packing arch header", new Vector3(0f, 2.4f, 0f), new Vector3(2.46f, 0.24f, 0.65f), orange, solid: true);
			Part(gameObject.transform, "Paper supply", new Vector3(1.1f, 1.2f, -0.58f), new Vector3(0.25f, 0.8f, 0.42f), cardboard, solid: true);
			return gameObject;
		}
	}
}
