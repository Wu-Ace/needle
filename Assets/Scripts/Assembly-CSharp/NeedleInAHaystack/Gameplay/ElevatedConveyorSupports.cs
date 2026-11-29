using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class ElevatedConveyorSupports
	{
		internal static int SurfaceSignature(Transform root)
		{
			if (!FullGameFeatures.Enabled)
			{
				return 0;
			}
			int num = (TerrainSandService.TryGetTerrainHeight(root.position, out var height) ? Mathf.RoundToInt(height * 100f) : int.MinValue);
			return root.position.GetHashCode() * 31 + num;
		}

		internal static void Build(Transform root, Vector3[] centers, Vector3[] rights, Material material)
		{
			if (!FullGameFeatures.Enabled || centers.Length < 2)
			{
				return;
			}
			float num = 0f;
			for (int i = 0; i < centers.Length; i++)
			{
				if (i > 0)
				{
					num += Vector3.Distance(root.TransformPoint(centers[i - 1]), root.TransformPoint(centers[i]));
				}
				if (i != 0 && i != centers.Length - 1 && num < 3f)
				{
					continue;
				}
				num = 0f;
				for (int j = -1; j <= 1; j += 2)
				{
					Vector3 vector = root.TransformPoint(centers[i] + rights[i] * ((float)j * 0.48f)) - Vector3.up * 0.15f;
					if (!TerrainSandService.TryGetTerrainHeight(vector, out var height) || vector.y - height < 0.75f)
					{
						continue;
					}
					foreach (HayInventoryWorldItem activeInstance in HayInventoryWorldItem.ActiveInstances)
					{
						if (activeInstance == null || !DeckStructures.IsWalkDeck(activeInstance.Tool) || !activeInstance.ToolActive || activeInstance.IsHeld || activeInstance.gameObject.scene != root.gameObject.scene)
						{
							continue;
						}
						Collider[] componentsInChildren = activeInstance.GetComponentsInChildren<Collider>();
						foreach (Collider collider in componentsInChildren)
						{
							if (!collider.isTrigger && collider.enabled && collider.Raycast(new Ray(vector, Vector3.down), out var hitInfo, vector.y - height))
							{
								height = Mathf.Max(height, hitInfo.point.y);
							}
						}
					}
					float num2 = vector.y - height;
					if (!(num2 < 0.4f))
					{
						GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
						gameObject.name = "Conveyor support";
						gameObject.transform.position = vector - Vector3.up * (num2 * 0.5f);
						gameObject.transform.rotation = Quaternion.identity;
						gameObject.transform.localScale = new Vector3(0.12f, num2, 0.12f);
						gameObject.transform.SetParent(root, worldPositionStays: true);
						gameObject.GetComponent<MeshRenderer>().sharedMaterial = material;
					}
				}
			}
		}
	}
}
