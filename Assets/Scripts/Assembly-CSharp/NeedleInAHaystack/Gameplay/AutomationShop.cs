using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	public static class AutomationShop
	{
		public static CrewUpgradeTerminal Ensure(HaystackDirector director)
		{
			Scene scene = director.gameObject.scene;
			CrewUpgradeTerminal crewUpgradeTerminal = CrewUpgradeTerminal.Ensure(director);
			GameObject[] rootGameObjects;
			if (crewUpgradeTerminal != null)
			{
				rootGameObjects = scene.GetRootGameObjects();
				foreach (GameObject gameObject in rootGameObjects)
				{
					CrewUpgradeTerminal[] componentsInChildren = gameObject.GetComponentsInChildren<CrewUpgradeTerminal>(includeInactive: true);
					foreach (CrewUpgradeTerminal crewUpgradeTerminal2 in componentsInChildren)
					{
						if (crewUpgradeTerminal2 != crewUpgradeTerminal && crewUpgradeTerminal2.IsAutomationShop)
						{
							crewUpgradeTerminal2.gameObject.SetActive(value: false);
						}
					}
					HayToolStationMarker[] componentsInChildren2 = gameObject.GetComponentsInChildren<HayToolStationMarker>(includeInactive: true);
					foreach (HayToolStationMarker hayToolStationMarker in componentsInChildren2)
					{
						if (hayToolStationMarker.IsPurchaseDisplay && FactoryCatalog.SoldHere(hayToolStationMarker.Tool))
						{
							hayToolStationMarker.gameObject.SetActive(value: false);
						}
					}
				}
				return crewUpgradeTerminal;
			}
			CrewUpgradeTerminal crewUpgradeTerminal3 = null;
			HayToolStationMarker hayToolStationMarker2 = null;
			rootGameObjects = scene.GetRootGameObjects();
			foreach (GameObject gameObject2 in rootGameObjects)
			{
				CrewUpgradeTerminal[] componentsInChildren = gameObject2.GetComponentsInChildren<CrewUpgradeTerminal>(includeInactive: true);
				foreach (CrewUpgradeTerminal crewUpgradeTerminal4 in componentsInChildren)
				{
					if (crewUpgradeTerminal4.IsAutomationShop)
					{
						crewUpgradeTerminal3 = crewUpgradeTerminal4;
					}
				}
				HayToolStationMarker[] componentsInChildren2 = gameObject2.GetComponentsInChildren<HayToolStationMarker>(includeInactive: true);
				foreach (HayToolStationMarker hayToolStationMarker3 in componentsInChildren2)
				{
					if (hayToolStationMarker3.Tool == HayTool.Conveyor)
					{
						hayToolStationMarker2 = hayToolStationMarker3;
					}
				}
			}
			if (crewUpgradeTerminal3 == null && hayToolStationMarker2 != null)
			{
				GameObject gameObject3 = global::RecoveryArt.LoadModel("Automation/AutomationShop");
				if (gameObject3 == null)
				{
					return null;
				}
				Vector3 position = hayToolStationMarker2.transform.position;
				rootGameObjects = scene.GetRootGameObjects();
				for (int i = 0; i < rootGameObjects.Length; i++)
				{
					Terrain[] componentsInChildren3 = rootGameObjects[i].GetComponentsInChildren<Terrain>(includeInactive: true);
					foreach (Terrain terrain in componentsInChildren3)
					{
						Vector3 vector = position - terrain.transform.position;
						if (!(terrain.terrainData == null) && !(vector.x < 0f) && !(vector.z < 0f) && !(vector.x > terrain.terrainData.size.x) && !(vector.z > terrain.terrainData.size.z))
						{
							position.y = terrain.SampleHeight(position) + terrain.transform.position.y + 1.1f;
						}
					}
				}
				GameObject gameObject4 = Object.Instantiate(gameObject3, position, hayToolStationMarker2.transform.rotation);
				gameObject4.name = "Automation Shop Computer";
				SceneManager.MoveGameObjectToScene(gameObject4, scene);
				crewUpgradeTerminal3 = gameObject4.GetComponent<CrewUpgradeTerminal>() ?? gameObject4.AddComponent<CrewUpgradeTerminal>();
			}
			if (crewUpgradeTerminal3 == null)
			{
				return null;
			}
			crewUpgradeTerminal3.ConfigureShop(director);
			rootGameObjects = scene.GetRootGameObjects();
			for (int i = 0; i < rootGameObjects.Length; i++)
			{
				HayToolStationMarker[] componentsInChildren2 = rootGameObjects[i].GetComponentsInChildren<HayToolStationMarker>(includeInactive: true);
				foreach (HayToolStationMarker hayToolStationMarker4 in componentsInChildren2)
				{
					if (hayToolStationMarker4.IsPurchaseDisplay && FactoryCatalog.SoldHere(hayToolStationMarker4.Tool))
					{
						hayToolStationMarker4.gameObject.SetActive(value: false);
					}
				}
			}
			return crewUpgradeTerminal3;
		}
	}
}
