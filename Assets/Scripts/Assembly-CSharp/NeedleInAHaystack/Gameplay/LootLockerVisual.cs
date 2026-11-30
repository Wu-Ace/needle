using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class LootLockerVisual
	{
		private static readonly Color Gold = new Color(0.86f, 0.66f, 0.2f);

		internal static GameObject Create()
		{
			GameObject gameObject = new GameObject("Loot Locker visual");
			Transform transform = gameObject.transform;
			Material material = MachineRemakes.SlotMaterial("Body", Color.white);
			Material material2 = MachineRemakes.SlotMaterial("Working", Color.white);
			Material material3 = MachineRemakes.SlotMaterial("Trim", Color.white);
			Material material4 = MachineRemakes.SlotMaterial("Accent", Gold);
			Part(transform, "Locker plinth", PrimitiveType.Cube, new Vector3(0f, 0.07f, 0f), new Vector3(1.7f, 0.14f, 1.16f), material2, solid: true);
			Part(transform, "Locker cabinet", PrimitiveType.Cube, new Vector3(0f, 1.09f, 0f), new Vector3(1.6f, 1.9f, 1.1f), material3, solid: true);
			Part(transform, "Locker roof", PrimitiveType.Cube, new Vector3(0f, 2.09f, 0f), new Vector3(1.7f, 0.1f, 1.2f), material, solid: false);
			for (int i = -1; i <= 1; i += 2)
			{
				Part(transform, "Locker door", PrimitiveType.Cube, new Vector3((float)i * 0.39f, 1.22f, 0.565f), new Vector3(0.76f, 1.42f, 0.04f), material, solid: false);
				Part(transform, "Locker handle", PrimitiveType.Cube, new Vector3((float)i * 0.08f, 1.28f, 0.6f), new Vector3(0.05f, 0.34f, 0.05f), material2, solid: false);
				for (int j = 0; j < 3; j++)
				{
					Part(transform, "Locker vent", PrimitiveType.Cube, new Vector3((float)i * 0.39f, 1.66f + (float)j * 0.08f, 0.59f), new Vector3(0.5f, 0.035f, 0.02f), material2, solid: false);
				}
			}
			Part(transform, "Locker name plate", PrimitiveType.Cube, new Vector3(0f, 1.99f, 0.57f), new Vector3(0.62f, 0.1f, 0.03f), material4, solid: false);
			Part(transform, "Output mouth", PrimitiveType.Cube, new Vector3(0f, 0.42f, 0.565f), new Vector3(1f, 0.3f, 0.03f), material2, solid: false);
			Part(transform, "Output tray", PrimitiveType.Cube, new Vector3(0f, 0.3f, 0.66f), new Vector3(1f, 0.05f, 0.26f), material2, solid: false, Quaternion.Euler(10f, 0f, 0f));
			Part(transform, "Intake chute", PrimitiveType.Cube, new Vector3(0f, 0.66f, -0.66f), new Vector3(1.2f, 0.52f, 0.22f), material2, solid: false);
			Part(transform, "Intake rim", PrimitiveType.Cube, new Vector3(0f, 0.95f, -0.72f), new Vector3(1.28f, 0.06f, 0.1f), material3, solid: false);
			for (int k = -1; k <= 1; k += 2)
			{
				Part(transform, "Intake cheek", PrimitiveType.Cube, new Vector3((float)k * 0.64f, 0.66f, -0.68f), new Vector3(0.06f, 0.6f, 0.22f), material, solid: false);
			}
			Part(transform, "Intake mark", PrimitiveType.Cube, new Vector3(0f, 1.25f, -0.565f), new Vector3(0.42f, 0.1f, 0.03f), material4, solid: false);
			return gameObject;
		}

		private static void Part(Transform parent, string name, PrimitiveType primitive, Vector3 position, Vector3 scale, Material material, bool solid, Quaternion rotation = default(Quaternion))
		{
			GameObject gameObject = GameObject.CreatePrimitive(primitive);
			gameObject.name = name;
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.transform.localPosition = position;
			gameObject.transform.localRotation = (rotation.Equals(default) ? Quaternion.identity : rotation);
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
