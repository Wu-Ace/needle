using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	public static class CrewToolUpgradeShops
	{
		private static Material plate;

		private static Material symbol;

		public static void Ensure(Scene scene)
		{
			GameObject[] rootGameObjects;
			if (!CrewToolUpgradeBalance.PurchasesEnabled)
			{
				rootGameObjects = scene.GetRootGameObjects();
				for (int i = 0; i < rootGameObjects.Length; i++)
				{
					HayGloveUpgradeStationMarker[] componentsInChildren = rootGameObjects[i].GetComponentsInChildren<HayGloveUpgradeStationMarker>(includeInactive: true);
					foreach (HayGloveUpgradeStationMarker hayGloveUpgradeStationMarker in componentsInChildren)
					{
						if (hayGloveUpgradeStationMarker.IsToolUpgrade)
						{
							hayGloveUpgradeStationMarker.gameObject.SetActive(value: false);
						}
					}
				}
				return;
			}
			HashSet<HayTool> hashSet = new HashSet<HayTool>();
			List<HayToolStationMarker> list = new List<HayToolStationMarker>();
			rootGameObjects = scene.GetRootGameObjects();
			foreach (GameObject gameObject in rootGameObjects)
			{
				HayGloveUpgradeStationMarker[] componentsInChildren = gameObject.GetComponentsInChildren<HayGloveUpgradeStationMarker>(includeInactive: true);
				foreach (HayGloveUpgradeStationMarker hayGloveUpgradeStationMarker2 in componentsInChildren)
				{
					if (hayGloveUpgradeStationMarker2.IsToolUpgrade)
					{
						hashSet.Add(hayGloveUpgradeStationMarker2.UpgradeTool);
					}
				}
				list.AddRange(gameObject.GetComponentsInChildren<HayToolStationMarker>(includeInactive: true));
			}
			foreach (HayToolStationMarker item in list)
			{
				if (!item.IsPurchaseDisplay || !CrewToolUpgradeBalance.Supports(item.Tool) || !hashSet.Add(item.Tool))
				{
					continue;
				}
				Renderer[] componentsInChildren2 = item.DisplayVisual.GetComponentsInChildren<Renderer>(includeInactive: true);
				if (componentsInChildren2.Length != 0)
				{
					Bounds bounds = componentsInChildren2[0].bounds;
					Renderer[] array = componentsInChildren2;
					foreach (Renderer renderer in array)
					{
						bounds.Encapsulate(renderer.bounds);
					}
					Vector3 vector = (HaystackDirector.ActiveLocalDirector?.DomeCenterWorld ?? Vector3.zero) - bounds.center;
					vector.y = 0f;
					if (vector.sqrMagnitude < 0.01f)
					{
						vector = Vector3.forward;
					}
					vector.Normalize();
					float num = Mathf.Abs(vector.x) * bounds.extents.x + Mathf.Abs(vector.z) * bounds.extents.z;
					GameObject gameObject2 = new GameObject(item.Tool.ToString() + " Crew Upgrade");
					SceneManager.MoveGameObjectToScene(gameObject2, scene);
					gameObject2.transform.SetPositionAndRotation(new Vector3(bounds.center.x, bounds.min.y + 0.09f, bounds.center.z) + vector * (num + 0.24f), Quaternion.LookRotation(vector));
					gameObject2.transform.SetParent(item.transform.parent, worldPositionStays: true);
					if ((object)plate == null)
					{
						plate = Material(new Color(0.13f, 0.19f, 0.2f));
					}
					if ((object)symbol == null)
					{
						symbol = Material(new Color(0.95f, 0.78f, 0.25f));
					}
					Part(gameObject2.transform, "Upgrade plate", Vector3.zero, new Vector3(0.44f, 0.07f, 0.34f), plate);
					Part(gameObject2.transform, "Arrow stem", new Vector3(0f, 0.045f, 0.015f), new Vector3(0.035f, 0.015f, 0.17f), symbol);
					Part(gameObject2.transform, "Arrow left", new Vector3(-0.035f, 0.045f, -0.06f), new Vector3(0.035f, 0.015f, 0.11f), symbol).localRotation = Quaternion.Euler(0f, 42f, 0f);
					Part(gameObject2.transform, "Arrow right", new Vector3(0.035f, 0.045f, -0.06f), new Vector3(0.035f, 0.015f, 0.11f), symbol).localRotation = Quaternion.Euler(0f, -42f, 0f);
					BoxCollider boxCollider = gameObject2.AddComponent<BoxCollider>();
					boxCollider.size = new Vector3(0.48f, 0.18f, 0.38f);
					HayGloveUpgradeStationMarker hayGloveUpgradeStationMarker3 = gameObject2.AddComponent<HayGloveUpgradeStationMarker>();
					hayGloveUpgradeStationMarker3.ConfigureToolUpgrade(item.Tool);
					hayGloveUpgradeStationMarker3.Configure(boxCollider, gameObject2.transform, null);
				}
			}
		}

		private static Material Material(Color color)
		{
			Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
			material.SetColor("_BaseColor", color);
			material.SetFloat("_Smoothness", 0f);
			return material;
		}

		private static Transform Part(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
		{
			GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
			gameObject.name = name;
			gameObject.transform.SetParent(parent, worldPositionStays: false);
			gameObject.transform.localPosition = position;
			gameObject.transform.localScale = scale;
			Collider component = gameObject.GetComponent<Collider>();
			component.enabled = false;
			Object.Destroy(component);
			gameObject.GetComponent<Renderer>().sharedMaterial = material;
			return gameObject.transform;
		}
	}
}
