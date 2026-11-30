using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class CrewUpgradeTerminal : MonoBehaviour
	{
		[SerializeField]
		private bool automationShop;

		private static readonly RaycastHit[] Hits = new RaycastHit[48];

		private HaystackDirector director;

		public bool IsAutomationShop => automationShop;

		public HaystackDirector Director
		{
			get
			{
				if (!(CompetitiveRace.Active != null))
				{
					return director;
				}
				return HaystackDirector.ActiveLocalDirector;
			}
			private set
			{
				director = value;
			}
		}

		public void ConfigureShop(HaystackDirector value)
		{
			automationShop = true;
			Director = value;
		}

		public static CrewUpgradeTerminal Ensure(HaystackDirector director)
		{
			Scene scene = director.gameObject.scene;
			HayGloveUpgradeStationMarker hayGloveUpgradeStationMarker = null;
			GameObject[] rootGameObjects = scene.GetRootGameObjects();
			foreach (GameObject gameObject in rootGameObjects)
			{
				CrewUpgradeTerminal[] componentsInChildren = gameObject.GetComponentsInChildren<CrewUpgradeTerminal>(includeInactive: true);
				foreach (CrewUpgradeTerminal crewUpgradeTerminal in componentsInChildren)
				{
					if (!crewUpgradeTerminal.IsAutomationShop)
					{
						crewUpgradeTerminal.Director = director;
						RetireLegacyDisplays(scene);
						CrewUpgradeMenu.PrewarmWhenCovered(crewUpgradeTerminal);
						return crewUpgradeTerminal;
					}
				}
				HayGloveUpgradeStationMarker[] componentsInChildren2 = gameObject.GetComponentsInChildren<HayGloveUpgradeStationMarker>(includeInactive: true);
				foreach (HayGloveUpgradeStationMarker hayGloveUpgradeStationMarker2 in componentsInChildren2)
				{
					if (!hayGloveUpgradeStationMarker2.IsBackpackUpgrade && !hayGloveUpgradeStationMarker2.IsToolUpgrade)
					{
						hayGloveUpgradeStationMarker = hayGloveUpgradeStationMarker2;
					}
				}
			}
			GameObject gameObject2 = global::RecoveryArt.LoadModel("Automation/UpgradeTerminal");
			if (hayGloveUpgradeStationMarker == null || gameObject2 == null)
			{
				return null;
			}
			GameObject gameObject3 = Object.Instantiate(gameObject2, hayGloveUpgradeStationMarker.transform.position, hayGloveUpgradeStationMarker.transform.rotation);
			gameObject3.name = "Crew Upgrade Terminal";
			SceneManager.MoveGameObjectToScene(gameObject3, scene);
			CrewUpgradeTerminal obj = gameObject3.GetComponent<CrewUpgradeTerminal>() ?? gameObject3.AddComponent<CrewUpgradeTerminal>();
			obj.Director = director;
			RetireLegacyDisplays(scene);
			CrewUpgradeMenu.PrewarmWhenCovered(obj);
			return obj;
		}

		public static void RetireLegacyDisplays(Scene scene)
		{
			GameObject[] rootGameObjects = scene.GetRootGameObjects();
			for (int i = 0; i < rootGameObjects.Length; i++)
			{
				HayGloveUpgradeStationMarker[] componentsInChildren = rootGameObjects[i].GetComponentsInChildren<HayGloveUpgradeStationMarker>(includeInactive: true);
				for (int j = 0; j < componentsInChildren.Length; j++)
				{
					componentsInChildren[j].gameObject.SetActive(value: false);
				}
			}
		}

		public static bool TryGetAimed(PhysicsPlayerController player, out CrewUpgradeTerminal terminal)
		{
			terminal = null;
			if (player == null || !player.AcceptGameplayInput || player.ViewCamera == null)
			{
				return false;
			}
			Transform transform = player.ViewCamera.transform;
			int num = Physics.RaycastNonAlloc(transform.position, transform.forward, Hits, 4.5f, -1, QueryTriggerInteraction.Ignore);
			if (num == Hits.Length)
			{
				return false;
			}
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = Hits[i];
				if (!raycastHit.collider.transform.IsChildOf(player.transform) && !(raycastHit.distance >= num2))
				{
					num2 = raycastHit.distance;
					terminal = raycastHit.collider.GetComponentInParent<CrewUpgradeTerminal>();
				}
			}
			if (terminal != null)
			{
				return terminal.Director != null;
			}
			return false;
		}

		public static bool TryInteract(PhysicsPlayerController player)
		{
			if (!TryGetAimed(player, out var terminal))
			{
				return false;
			}
			(terminal.GetComponent<CrewUpgradeMenu>() ?? terminal.gameObject.AddComponent<CrewUpgradeMenu>()).Open(player, terminal);
			return true;
		}
	}
}
