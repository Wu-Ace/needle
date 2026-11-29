using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class AutomationExpansionVisuals
	{
		private static Material dark;

		private static Material orange;

		private static Material cream;

		private static Material green;

		private static Material red;

		internal static GameObject CreateJoiner()
		{
			GameObject gameObject = global::RecoveryArt.LoadModel(AutomationBalance.Resource(HayTool.Joiner));
			if (gameObject == null)
			{
				return null;
			}
			GameObject gameObject2 = new GameObject("Joiner visual");
			GameObject gameObject3 = Object.Instantiate(gameObject, gameObject2.transform, worldPositionStays: false);
			gameObject3.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
			Renderer renderer = gameObject3.transform.Find("Moving Belt")?.GetComponent<Renderer>();
			if (renderer != null)
			{
				MaterialPropertyBlock materialPropertyBlock = new MaterialPropertyBlock();
				renderer.GetPropertyBlock(materialPropertyBlock);
				materialPropertyBlock.SetFloat("_ScrollSpeed", -1.45f);
				renderer.SetPropertyBlock(materialPropertyBlock);
			}
			return gameObject2;
		}

		internal static bool Supports(HayTool tool)
		{
			if (tool != HayTool.StorageSilo && tool != HayTool.BeltLift && tool != HayTool.HayPackager && tool != HayTool.FilterConveyor && tool != HayTool.RobotVacuum && tool != HayTool.AutomationSwitch && tool != HayTool.ConveyorTJunction && tool != HayTool.Floor && tool != HayTool.Bridge && tool != HayTool.LootLocker && tool != HayTool.Bench && tool != HayTool.Easel && tool != HayTool.Torch && tool != HayTool.BlueprintShelf && tool != HayTool.IndustrialLight)
			{
				return CompostVisuals.Supports(tool);
			}
			return true;
		}

		internal static GameObject Create(HayTool tool)
		{
			if (DeckStructures.IsFloorOrBridge(tool))
			{
				return DeckStructureVisuals.Create(tool);
			}
			switch (tool)
			{
			case HayTool.LootLocker:
				return LootLockerVisual.Create();
			case HayTool.Bench:
				return BenchVisual.Create();
			case HayTool.Easel:
				return PaintingVisuals.CreateEasel();
			case HayTool.Torch:
				return TorchVisual.Create();
			case HayTool.BlueprintShelf:
				return BlueprintShelfVisual.Create();
			case HayTool.IndustrialLight:
				return IndustrialLightVisual.Create();
			default:
				if (CompostVisuals.Supports(tool))
				{
					return CompostVisuals.Create(tool);
				}
				switch (tool)
				{
				case HayTool.HayPackager:
					return HayPackagerVisual.Create();
				case HayTool.FilterConveyor:
					return FilterConveyorPolicy.CreateVisual();
				case HayTool.ConveyorTJunction:
					return ConveyorBeltVisualFactory.CreateTJunctionVisual();
				default:
				{
					EnsureMaterials();
					GameObject gameObject = new GameObject(tool.ToString() + " logic placeholder");
					switch (tool)
					{
					case HayTool.StorageSilo:
						BuildSilo(gameObject.transform);
						break;
					case HayTool.BeltLift:
						BuildLift(gameObject.transform);
						break;
					case HayTool.RobotVacuum:
						BuildVacuum(gameObject.transform);
						break;
					case HayTool.AutomationSwitch:
						BuildSwitch(gameObject.transform);
						break;
					}
					return gameObject;
				}
				}
			}
		}

		private static void BuildSilo(Transform root)
		{
			Part(root, "Silo body", PrimitiveType.Cylinder, new Vector3(0f, 2.15f, 0f), new Vector3(1.15f, 1.7f, 1.15f), cream, default, keepCollider: true);
			Part(root, "Silo roof", PrimitiveType.Cylinder, new Vector3(0f, 3.92f, 0f), new Vector3(1.25f, 0.12f, 1.25f), orange);
			Part(root, "Input chute", PrimitiveType.Cube, new Vector3(0f, 0.72f, -1.18f), new Vector3(1.15f, 0.45f, 0.65f), dark);
			Part(root, "Output chute", PrimitiveType.Cube, new Vector3(0f, 0.72f, 1.18f), new Vector3(1.15f, 0.45f, 0.65f), dark);
			for (int i = -1; i <= 1; i += 2)
			{
				Part(root, "Silo leg", PrimitiveType.Cube, new Vector3((float)i * 0.72f, 0.55f, 0f), new Vector3(0.18f, 1.1f, 0.18f), orange);
			}
		}

		private static void BuildLift(Transform root)
		{
			BeltLiftGeometry.RampPose(2f, 0.14f, out var position, out var rotation, out var length);
			Part(root, "Lift belt", PrimitiveType.Cube, position, new Vector3(1.15f, 0.14f, length), dark, rotation, keepCollider: true);
			for (int i = -1; i <= 1; i += 2)
			{
				Part(root, "Lift rail", PrimitiveType.Cube, position + rotation * new Vector3((float)i * 0.61f, 0.1f, 0f), new Vector3(0.08f, 0.2f, length + 0.1f), orange, rotation);
				Part(root, "Lift leg", PrimitiveType.Cube, new Vector3((float)i * 0.58f, 1f, 1.2f), new Vector3(0.14f, 2f, 0.14f), orange);
			}
		}

		private static void BuildVacuum(Transform root)
		{
			Transform transform = new GameObject("Model").transform;
			transform.SetParent(root, worldPositionStays: false);
			Part(transform, "Vacuum body", PrimitiveType.Cylinder, new Vector3(0f, 0.28f, 0f), new Vector3(0.48f, 0.16f, 0.48f), orange);
			Part(transform, "Vacuum top", PrimitiveType.Cylinder, new Vector3(0f, 0.46f, 0f), new Vector3(0.3f, 0.08f, 0.3f), cream);
			for (int i = -1; i <= 1; i += 2)
			{
				Part(transform, "Wheel", PrimitiveType.Cylinder, new Vector3((float)i * 0.43f, 0.2f, 0f), new Vector3(0.12f, 0.06f, 0.12f), dark, Quaternion.Euler(0f, 0f, 90f));
			}
			Part(root, "Home pad", PrimitiveType.Cylinder, new Vector3(0f, 0.035f, 0f), new Vector3(0.62f, 0.035f, 0.62f), dark);
		}

		private static void BuildSwitch(Transform root)
		{
			Part(root, "Switch pedestal", PrimitiveType.Cube, new Vector3(0f, 0.42f, 0f), new Vector3(0.58f, 0.84f, 0.58f), dark, default, keepCollider: true);
			Part(root, "Switch plate", PrimitiveType.Cube, new Vector3(0f, 0.88f, -0.12f), new Vector3(0.46f, 0.12f, 0.34f), cream, Quaternion.Euler(-18f, 0f, 0f));
			Part(root, "Switch indicator", PrimitiveType.Cube, new Vector3(0f, 0.95f, -0.21f), new Vector3(0.18f, 0.08f, 0.18f), green, Quaternion.Euler(-18f, 0f, 0f));
		}

		private static void BuildTJunction(Transform root)
		{
			Part(root, "T main belt", PrimitiveType.Cube, new Vector3(0f, 0.3f, 0f), new Vector3(4f, 0.2f, 1.12f), dark, default, keepCollider: true);
			Part(root, "T merge belt", PrimitiveType.Cube, new Vector3(0f, 0.3f, -1.44f), new Vector3(1.12f, 0.2f, 2.88f), dark, default, keepCollider: true);
			for (int i = -1; i <= 1; i += 2)
			{
				Part(root, "Main rail", PrimitiveType.Cube, new Vector3(0f, 0.46f, (float)i * 0.62f), new Vector3(4.06f, 0.16f, 0.1f), orange);
				Part(root, "Stem rail", PrimitiveType.Cube, new Vector3((float)i * 0.62f, 0.46f, -1.46f), new Vector3(0.1f, 0.16f, 2.92f), orange);
			}
			for (int j = -1; j <= 1; j++)
			{
				Part(root, "Main flow arrow", PrimitiveType.Cube, new Vector3((float)j * 1.15f, 0.415f, 0f), new Vector3(0.42f, 0.025f, 0.16f), cream, Quaternion.Euler(0f, 0f, -18f));
			}
			Part(root, "Merge flow arrow", PrimitiveType.Cube, new Vector3(0f, 0.415f, -1.35f), new Vector3(0.16f, 0.025f, 0.42f), cream, Quaternion.Euler(0f, 18f, 0f));
		}

		private static Transform Part(Transform parent, string name, PrimitiveType primitive, Vector3 position, Vector3 scale, Material material, Quaternion rotation = default(Quaternion), bool keepCollider = false)
		{
			GameObject gameObject = GameObject.CreatePrimitive(primitive);
			gameObject.name = name;
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.transform.localPosition = position;
			gameObject.transform.localRotation = ((rotation == default(Quaternion)) ? Quaternion.identity : rotation);
			gameObject.transform.localScale = scale;
			if (!keepCollider)
			{
				Collider component = gameObject.GetComponent<Collider>();
				if (Application.isPlaying)
				{
					Object.Destroy(component);
				}
				else
				{
					Object.DestroyImmediate(component);
				}
			}
			gameObject.GetComponent<Renderer>().sharedMaterial = material;
			return gameObject.transform;
		}

		private static void EnsureMaterials()
		{
			if (!(dark != null))
			{
				dark = Material("Automation dark", new Color(0.07f, 0.11f, 0.13f));
				orange = Material("Automation orange", new Color(0.72f, 0.25f, 0.08f));
				cream = Material("Automation cream", new Color(0.78f, 0.67f, 0.45f));
				green = Material("Automation enabled", new Color(0.25f, 0.8f, 0.32f));
				red = Material("Automation disabled", new Color(0.9f, 0.2f, 0.13f));
			}
		}

		internal static Material SwitchMaterial(bool enabled)
		{
			EnsureMaterials();
			if (!enabled)
			{
				return red;
			}
			return green;
		}

		private static Material Material(string name, Color color)
		{
			Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
			material.name = name;
			material.SetColor("_BaseColor", color);
			material.SetFloat("_Smoothness", 0.06f);
			return material;
		}
	}
}
