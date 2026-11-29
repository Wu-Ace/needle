using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class OilVisuals
	{
		internal static readonly Color OilBlack = new Color(0.09f, 0.08f, 0.1f);

		internal static bool Supports(HayTool tool)
		{
			if (tool != HayTool.OilPump)
			{
				return tool == HayTool.Sprinkler;
			}
			return true;
		}

		internal static GameObject Create(HayTool tool)
		{
			GameObject obj = ((tool == HayTool.OilPump) ? CreatePump() : CreateSprinkler());
			obj.AddComponent<OilMachinePresentation>().Configure(tool);
			return obj;
		}

		private static GameObject CreatePump()
		{
			GameObject gameObject = new GameObject("Oil pump visual");
			Transform transform = gameObject.transform;
			Material material = MachineRemakes.SlotMaterial("Body", Color.white);
			Material material2 = MachineRemakes.SlotMaterial("Working", Color.white);
			Material material3 = MachineRemakes.SlotMaterial("Trim", Color.white);
			Material material4 = MachineRemakes.SlotMaterial("Accent", OilBlack);
			float y = 0.35f;
			float num = 1.6f;
			Part(transform, "Pump skid", PrimitiveType.Cube, new Vector3(0f, 0.09f, 0f), new Vector3(1.3f, 0.18f, 3f), material2, solid: true);
			for (int i = -1; i <= 1; i += 2)
			{
				Part(transform, "Samson post", PrimitiveType.Cube, new Vector3((float)i * 0.38f, 1.12f, -0.05f), new Vector3(0.14f, 1.9f, 0.14f), material, solid: true, Quaternion.Euler(0f, 0f, (float)i * 6f));
			}
			Part(transform, "Beam bearing", PrimitiveType.Cube, new Vector3(0f, 2.08f, -0.05f), new Vector3(0.9f, 0.14f, 0.24f), material3, solid: false);
			Transform parent = Pivot(transform, "Walking beam", new Vector3(0f, 2.2f, -0.05f));
			Part(parent, "Beam", PrimitiveType.Cube, new Vector3(0f, 0f, 0.1f), new Vector3(0.22f, 0.24f, 2.7f), material, solid: false);
			Part(parent, "Horse head", PrimitiveType.Cube, new Vector3(0f, -0.25f, 1.45f), new Vector3(0.32f, 0.8f, 0.22f), material3, solid: false);
			Part(parent, "Horse head cap", PrimitiveType.Cube, new Vector3(0f, 0.14f, 1.4f), new Vector3(0.34f, 0.12f, 0.34f), material, solid: false);
			Part(parent, "Bridle", PrimitiveType.Cube, new Vector3(0f, -0.95f, 1.55f), new Vector3(0.04f, 0.9f, 0.04f), material2, solid: false);
			Part(parent, "Equalizer", PrimitiveType.Cube, new Vector3(0f, -0.12f, -1.25f), new Vector3(0.3f, 0.4f, 0.3f), material2, solid: false);
			Part(transform, "Gearbox", PrimitiveType.Cube, new Vector3(0f, 0.7f, -0.95f), new Vector3(0.62f, 0.6f, 0.62f), material3, solid: true);
			Part(transform, "Motor", PrimitiveType.Cube, new Vector3(0f, 0.38f, -1.36f), new Vector3(0.46f, 0.4f, 0.26f), material, solid: false);
			Transform parent2 = Pivot(transform, "Crank", new Vector3(0f, 0.95f, -0.95f));
			for (int j = -1; j <= 1; j += 2)
			{
				Part(parent2, "Crank arm", PrimitiveType.Cube, new Vector3((float)j * 0.4f, -0.22f, 0f), new Vector3(0.08f, 0.66f, 0.26f), material2, solid: false);
				Part(parent2, "Counterweight", PrimitiveType.Cube, new Vector3((float)j * 0.4f, -0.52f, 0f), new Vector3(0.1f, 0.36f, 0.56f), material4, solid: false);
			}
			Part(transform, "Wellhead", PrimitiveType.Cylinder, new Vector3(0f, 0.42f, 1.3f), new Vector3(0.34f, 0.24f, 0.34f), material3, solid: false);
			Part(transform, "Polished rod", PrimitiveType.Cylinder, new Vector3(0f, 0.95f, 1.3f), new Vector3(0.05f, 0.35f, 0.05f), material3, solid: false);
			Part(transform, "Outlet pipe", PrimitiveType.Cylinder, new Vector3(0f, y, (1.3f + num) * 0.5f), new Vector3(0.2f, (num - 1.3f) * 0.5f, 0.2f), material3, solid: false, Quaternion.Euler(90f, 0f, 0f));
			Part(transform, "Outlet flange", PrimitiveType.Cylinder, new Vector3(0f, y, num - 0.025f), new Vector3(0.32f, 0.025f, 0.32f), material, solid: false, Quaternion.Euler(90f, 0f, 0f));
			return gameObject;
		}

		private static GameObject CreateSprinkler()
		{
			GameObject gameObject = new GameObject("Sprinkler visual");
			Transform transform = gameObject.transform;
			Material material = MachineRemakes.SlotMaterial("Body", Color.white);
			Material material2 = MachineRemakes.SlotMaterial("Working", Color.white);
			Material material3 = MachineRemakes.SlotMaterial("Trim", Color.white);
			Material material4 = MachineRemakes.SlotMaterial("Accent", OilBlack);
			float num = 0.45f;
			Part(transform, "Inlet flange", PrimitiveType.Cylinder, new Vector3(0f, 0.025f, 0f), new Vector3(0.32f, 0.025f, 0.32f), material, solid: false);
			Part(transform, "Valve body", PrimitiveType.Cylinder, new Vector3(0f, (num - 0.02f) * 0.5f + 0.03f, 0f), new Vector3(0.17f, (num - 0.08f) * 0.5f, 0.17f), material3, solid: true);
			Part(transform, "Valve band", PrimitiveType.Cylinder, new Vector3(0f, num * 0.55f, 0f), new Vector3(0.21f, 0.03f, 0.21f), material4, solid: false);
			Part(transform, "Valve nut", PrimitiveType.Cube, new Vector3(0f, num - 0.06f, 0f), new Vector3(0.2f, 0.05f, 0.2f), material2, solid: false);
			Transform parent = Pivot(transform, "Sprinkler head", new Vector3(0f, num, 0f));
			Part(parent, "Head hub", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.3f, 0.07f, 0.3f), material, solid: false);
			Part(parent, "Head cap", PrimitiveType.Sphere, new Vector3(0f, 0.08f, 0f), Vector3.one * 0.18f, material4, solid: false);
			for (int i = -1; i <= 1; i += 2)
			{
				Part(parent, "Head arm", PrimitiveType.Cube, new Vector3((float)i * 0.26f, 0.02f, 0f), new Vector3(0.32f, 0.06f, 0.06f), material3, solid: false);
				Part(parent, "Nozzle", PrimitiveType.Cube, new Vector3((float)i * 0.44f, 0.05f, 0f), new Vector3(0.08f, 0.12f, 0.08f), material4, solid: false);
			}
			return gameObject;
		}

		private static Transform Pivot(Transform parent, string name, Vector3 position)
		{
			Transform transform = new GameObject(name).transform;
			transform.SetParent(parent, worldPositionStays: false);
			transform.localPosition = position;
			return transform;
		}

		private static void Part(Transform parent, string name, PrimitiveType primitive, Vector3 position, Vector3 scale, Material material, bool solid, Quaternion? rotation = null)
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
