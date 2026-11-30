using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal static class DeckStructureVisuals
	{
		internal const string FloorResource = "MachineRemakes/Floor";

		internal const string BridgeResource = "MachineRemakes/Bridge";

		internal const string TreadMaterial = "MachineRemakes/Materials/MachineTread";

		internal const string DeckColliderName = "Walk deck";

		private static Material tread;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			tread = null;
		}

		internal static GameObject Create(HayTool tool)
		{
			if (tool == HayTool.Bridge)
			{
				GameObject gameObject = new GameObject("Bridge visual");
				gameObject.AddComponent<BridgeGeometry>().Apply(BridgeSpan.Default);
				return gameObject;
			}
			GameObject gameObject2 = new GameObject("Floor visual");
			GameObject gameObject3 = global::RecoveryArt.LoadModel("MachineRemakes/Floor");
			if (gameObject3 != null)
			{
				GameObject gameObject4 = Object.Instantiate(gameObject3, gameObject2.transform, worldPositionStays: false);
				gameObject4.name = "Model";
				ApplyPalette(gameObject4);
			}
			else
			{
				GameObject gameObject5 = GameObject.CreatePrimitive(PrimitiveType.Cube);
				Object.DestroyImmediate(gameObject5.GetComponent<Collider>());
				gameObject5.name = "Floor slab";
				gameObject5.transform.SetParent(gameObject2.transform, worldPositionStays: false);
				gameObject5.transform.localPosition = new Vector3(0f, 0.009999998f, 0f);
				gameObject5.transform.localScale = new Vector3(5f, 0.1f, 5f);
				gameObject5.GetComponent<Renderer>().sharedMaterial = MachineRemakes.SlotMaterial("Working", Color.white);
			}
			GameObject gameObject6 = new GameObject("Walk deck");
			gameObject6.transform.SetParent(gameObject2.transform, worldPositionStays: false);
			BoxCollider boxCollider = gameObject6.AddComponent<BoxCollider>();
			boxCollider.center = new Vector3(0f, -0.09f, 0f);
			boxCollider.size = new Vector3(5f, 0.3f, 5f);
			return gameObject2;
		}

		internal static void ApplyPalette(GameObject model)
		{
			Renderer[] componentsInChildren = model.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				Material[] sharedMaterials = renderer.sharedMaterials;
				for (int j = 0; j < sharedMaterials.Length; j++)
				{
					if (!(sharedMaterials[j] == null))
					{
						string name = sharedMaterials[j].name;
						sharedMaterials[j] = (name.Contains("Tread") ? Tread() : MachineRemakes.SlotMaterial(name.Contains("Working") ? "Working" : (name.Contains("Trim") ? "Trim" : "Body"), Color.white));
					}
				}
				renderer.sharedMaterials = sharedMaterials;
				renderer.shadowCastingMode = ShadowCastingMode.On;
			}
		}

		private static Material Tread()
		{
			if (tread == null)
			{
				tread = global::RecoveryArt.LoadMaterial("MachineRemakes/Materials/MachineTread");
			}
			if (!(tread != null))
			{
				return MachineRemakes.SlotMaterial("Working", Color.white);
			}
			return tread;
		}

		internal static GameObject InstantiatePart(GameObject source, string part, Transform parent)
		{
			GameObject gameObject = Object.Instantiate(source, parent, worldPositionStays: false);
			gameObject.name = part;
			List<GameObject> list = new List<GameObject>();
			MeshFilter[] componentsInChildren = gameObject.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			foreach (MeshFilter meshFilter in componentsInChildren)
			{
				if (meshFilter.gameObject.name != part)
				{
					list.Add(meshFilter.gameObject);
				}
			}
			foreach (GameObject item in list)
			{
				if (Application.isPlaying)
				{
					item.SetActive(value: false);
					Object.Destroy(item);
				}
				else
				{
					Object.DestroyImmediate(item);
				}
			}
			return gameObject;
		}
	}
}
