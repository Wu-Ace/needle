using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class BlueprintShelfVisual
	{
		internal static readonly Color Gold = new Color(0.86f, 0.66f, 0.2f);

		internal static readonly Color BlueprintBlue = new Color(0.22f, 0.44f, 0.78f);

		internal static readonly Color LabelPaper = new Color(0.93f, 0.9f, 0.82f);

		internal const int Boards = 3;

		internal const int PlacesPerBoard = 8;

		internal static readonly float[] BoardTops = new float[3] { 0.676f, 1.117f, 1.559f };

		internal const float PlaceSpacing = 0.25f;

		internal static GameObject Create()
		{
			GameObject gameObject = new GameObject("Blueprint Shelf visual");
			Transform transform = gameObject.transform;
			Material material = MachineRemakes.SlotMaterial("Body", Color.white);
			Material material2 = MachineRemakes.SlotMaterial("Working", Color.white);
			Material material3 = MachineRemakes.SlotMaterial("Trim", Color.white);
			Material material4 = MachineRemakes.SlotMaterial("Accent", Gold);
			Vector3 size = BlueprintShelfPolicy.Size;
			float num = size.x * 0.5f;
			float z = size.z;
			Part(transform, "Shelf plinth", PrimitiveType.Cube, new Vector3(0f, 0.06f, 0f), new Vector3(size.x, 0.12f, z), material2, solid: true);
			for (int i = -1; i <= 1; i += 2)
			{
				Part(transform, "Shelf upright", PrimitiveType.Cube, new Vector3((float)i * (num - 0.04f), size.y * 0.5f, 0f), new Vector3(0.08f, size.y, z), material3, solid: true);
			}
			Part(transform, "Shelf back", PrimitiveType.Cube, new Vector3(0f, size.y * 0.5f + 0.06f, (0f - z) * 0.5f + 0.02f), new Vector3(size.x - 0.16f, size.y - 0.12f, 0.04f), material2, solid: true);
			Part(transform, "Shelf base board", PrimitiveType.Cube, new Vector3(0f, BoardTops[0] - 0.03f, 0f), new Vector3(size.x - 0.16f, 0.06f, z - 0.04f), material, solid: true);
			for (int j = 1; j < BoardTops.Length; j++)
			{
				Part(transform, "Shelf board", PrimitiveType.Cube, new Vector3(0f, BoardTops[j] - 0.03f, 0f), new Vector3(size.x - 0.16f, 0.06f, z - 0.04f), material, solid: true);
			}
			Part(transform, "Shelf top", PrimitiveType.Cube, new Vector3(0f, size.y - 0.03f, 0f), new Vector3(size.x, 0.06f, z), material3, solid: true);
			float[] boardTops = BoardTops;
			foreach (float num2 in boardTops)
			{
				Part(transform, "Board lip", PrimitiveType.Cube, new Vector3(0f, num2 + 0.02f, z * 0.5f - 0.03f), new Vector3(size.x - 0.16f, 0.04f, 0.03f), material3, solid: false);
			}
			Part(transform, "Shelf name plate", PrimitiveType.Cube, new Vector3(0f, size.y - 0.13f, z * 0.5f + 0.01f), new Vector3(0.7f, 0.1f, 0.02f), material4, solid: false);
			Material material5 = MachineRemakes.SlotMaterial("Accent", BlueprintBlue);
			Material material6 = MachineRemakes.SlotMaterial("Accent", LabelPaper);
			Transform transform2 = new GameObject("Blueprint places").transform;
			transform2.SetParent(transform, worldPositionStays: false);
			for (int l = 0; l < 3; l++)
			{
				for (int m = 0; m < 8; m++)
				{
					float x = ((float)m - 3.5f) * 0.25f;
					Transform transform3 = new GameObject("Blueprint place " + (l * 8 + m)).transform;
					transform3.SetParent(transform2, worldPositionStays: false);
					transform3.localPosition = new Vector3(x, BoardTops[l], 0f);
					for (int n = 0; n < 3; n++)
					{
						float x2 = n switch
						{
							0 => -0.045f, 
							2 => 0f, 
							_ => 0.045f, 
						};
						float y = ((n == 2) ? 0.118f : 0.045f);
						Part(transform3, "Blueprint roll", PrimitiveType.Cylinder, new Vector3(x2, y, -0.04f), new Vector3(0.085f, 0.22f, 0.085f), material5, solid: false, Quaternion.Euler(90f, 0f, 0f));
					}
					Part(transform3, "Label card", PrimitiveType.Cube, new Vector3(0f, 0.11f, z * 0.5f - 0.01f), new Vector3(0.21f, 0.2f, 0.01f), material6, solid: false);
					SpriteRenderer spriteRenderer = new GameObject("Label icon").AddComponent<SpriteRenderer>();
					spriteRenderer.transform.SetParent(transform3, worldPositionStays: false);
					spriteRenderer.transform.localPosition = new Vector3(0f, 0.11f, z * 0.5f + 0.002f);
					spriteRenderer.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
					spriteRenderer.drawMode = SpriteDrawMode.Simple;
					transform3.gameObject.SetActive(value: false);
				}
			}
			gameObject.AddComponent<BlueprintShelfPresentation>();
			return gameObject;
		}

		internal static void Part(Transform parent, string name, PrimitiveType primitive, Vector3 position, Vector3 scale, Material material, bool solid, Quaternion? rotation = null)
		{
			GameObject gameObject = GameObject.CreatePrimitive(primitive);
			gameObject.name = name;
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.transform.localPosition = position;
			gameObject.transform.localRotation = rotation ?? Quaternion.identity;
			gameObject.transform.localScale = scale;
			if (material != null)
			{
				gameObject.GetComponent<Renderer>().sharedMaterial = material;
			}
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
		}
	}
}
