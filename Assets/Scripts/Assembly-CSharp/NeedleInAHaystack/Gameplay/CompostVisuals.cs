using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal static class CompostVisuals
	{
		internal const string BaleResource = "MachineRemakes/CompostBale";

		internal const string BaleMaterial = "MachineRemakes/Materials/CompostBale";

		private static Material bale;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			bale = null;
		}

		internal static bool Supports(HayTool tool)
		{
			if (!WaterNetwork.IsNode(tool))
			{
				return tool == HayTool.HayMolder;
			}
			return true;
		}

		internal static GameObject Create(HayTool tool)
		{
			if (tool == HayTool.FlexiblePipe)
			{
				return FlexiblePipeCurve.CreateDemo();
			}
			if (OilVisuals.Supports(tool))
			{
				return OilVisuals.Create(tool);
			}
			GameObject gameObject = new GameObject(tool.ToString() + " visual");
			Material material = MachineRemakes.SlotMaterial("Body", Color.white);
			Material material2 = MachineRemakes.SlotMaterial("Trim", Color.white);
			switch (tool)
			{
			case HayTool.Composter:
			case HayTool.HayMixer:
			case HayTool.HayMolder:
			{
				GameObject gameObject2 = ConveyorBeltVisualFactory.CreateBeltVisual();
				gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
				gameObject2.transform.localScale = new Vector3(1f, 1f, 0.51724136f);
				BoxCollider boxCollider = gameObject2.AddComponent<BoxCollider>();
				boxCollider.center = new Vector3(0f, 0.39f, 0f);
				boxCollider.size = new Vector3(1.04f, 0.1f, 5.84f);
				boxCollider.sharedMaterial = ConveyorContinuousDeck.DeckMaterial;
				switch (tool)
				{
				case HayTool.Composter:
					Part(gameObject.transform, "Drum", PrimitiveType.Cylinder, new Vector3(0f, 1.42f, 0f), new Vector3(1.24f, 0.85f, 1.24f), Quaternion.Euler(90f, 0f, 0f), material, solid: false);
					break;
				case HayTool.HayMixer:
					Part(gameObject.transform, "Tank", PrimitiveType.Cylinder, new Vector3(0f, 1.55f, 0f), new Vector3(1.2f, 0.53f, 1.2f), Quaternion.identity, material, solid: false);
					break;
				default:
					Part(gameObject.transform, "Press head", PrimitiveType.Cube, new Vector3(0f, 1.24f, 0f), new Vector3(1f, 0.16f, 0.62f), Quaternion.identity, material2, solid: false);
					break;
				}
				for (int i = -1; i <= 1; i += 2)
				{
					Part(gameObject.transform, "Drum frame", PrimitiveType.Cube, new Vector3((float)i * 0.73f, 1.05f, 0f), new Vector3(0.24f, 1.5f, 2.5f), Quaternion.identity, material, solid: true);
				}
				break;
			}
			case HayTool.WaterPump:
				Part(gameObject.transform, "Pump", PrimitiveType.Cube, new Vector3(0f, 0.5f, 0f), new Vector3(1.1f, 1f, 1.4f), Quaternion.identity, material, solid: true);
				break;
			case HayTool.HorizontalPipe:
				Part(gameObject.transform, "Pipe", PrimitiveType.Cylinder, new Vector3(0f, 0.35f, 0f), new Vector3(0.2f, 1f, 0.2f), Quaternion.Euler(90f, 0f, 0f), material2, solid: true);
				break;
			case HayTool.VerticalPipe:
				Part(gameObject.transform, "Pipe", PrimitiveType.Cylinder, new Vector3(0f, 0.5f, 0f), new Vector3(0.2f, 0.5f, 0.2f), Quaternion.identity, material2, solid: true);
				break;
			case HayTool.PipeJunction:
				Part(gameObject.transform, "Hub", PrimitiveType.Sphere, new Vector3(0f, 0.35f, 0f), Vector3.one * 0.5f, Quaternion.identity, material2, solid: true);
				break;
			}
			return gameObject;
		}

		private static void Part(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Quaternion rotation, Material material, bool solid)
		{
			GameObject gameObject = GameObject.CreatePrimitive(type);
			gameObject.name = name;
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.transform.localPosition = position;
			gameObject.transform.localRotation = rotation;
			gameObject.transform.localScale = scale;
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
		}

		internal static GameObject CreateBale()
		{
			GameObject gameObject = global::RecoveryArt.LoadModel("MachineRemakes/CompostBale");
			GameObject gameObject2;
			if (gameObject != null)
			{
				gameObject2 = Object.Instantiate(gameObject);
			}
			else
			{
				gameObject2 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
				gameObject2.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
			}
			gameObject2.name = "Compost bale";
			if (bale == null)
			{
				bale = global::RecoveryArt.LoadMaterial("MachineRemakes/Materials/CompostBale");
			}
			Renderer[] componentsInChildren = gameObject2.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				Material[] sharedMaterials = renderer.sharedMaterials;
				for (int j = 0; j < sharedMaterials.Length; j++)
				{
					sharedMaterials[j] = ((sharedMaterials[j] != null && sharedMaterials[j].name.Contains("Trim")) ? MachineRemakes.SlotMaterial("Trim", Color.white) : ((bale != null) ? bale : MachineRemakes.SlotMaterial("Working", Color.white)));
				}
				renderer.sharedMaterials = sharedMaterials;
				renderer.shadowCastingMode = ShadowCastingMode.On;
			}
			Collider[] componentsInChildren2 = gameObject2.GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider collider in componentsInChildren2)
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
			return gameObject2;
		}
	}
}
