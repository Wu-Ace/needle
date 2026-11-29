using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class MachineUpgradeControl : MonoBehaviour
	{
		private static readonly RaycastHit[] Hits = new RaycastHit[128];

		private static Material housing;

		private static Material mark;

		public HayInventoryWorldItem Machine { get; private set; }

		public int Price => RoyaleEconomy.Price(MachineUpgradeBalance.UpgradePrice(Machine.Tool, Machine.UpgradeLevel, HaystackDirector.ActiveLocalDirector?.TargetPlayerCount ?? 1));

		public bool CanAfford
		{
			get
			{
				if (Price > 0)
				{
					return (HaystackDirector.ActiveLocalDirector?.CrewCash ?? 0) >= Price;
				}
				return false;
			}
		}

		public string Effect
		{
			get
			{
				if (Machine.Tool != HayTool.Conveyor)
				{
					return GameLocalization.Format("Payout: {0:0.0}x", MachineUpgradeBalance.PayoutMultiplier(Machine.UpgradeLevel));
				}
				return GameLocalization.Format("Speed: {0:0.##}x", MachineUpgradeBalance.SpeedMultiplier(Machine.UpgradeLevel));
			}
		}

		public string Title => GameLocalization.Format("{0} · Level {1}", GameLocalization.Text((Machine.Tool == HayTool.Conveyor) ? "Conveyor belt" : "Hay shredder"), Machine.UpgradeLevel);

		public string Action
		{
			get
			{
				if (Machine.UpgradeLevel < MachineUpgradeBalance.PurchasableMaxLevel)
				{
					return EconomyDisplay.MoneyText("Upgrade · ${0:N0}", Price);
				}
				return GameLocalization.Text("Max level");
			}
		}

		internal static void PlayDeniedFeedback(uint dropId)
		{
			GameplayEventSfx.PlayUiDenied();
			PhysicsPlayerController physicsPlayerController = NetworkManager.Singleton?.LocalClient?.PlayerObject?.GetComponent<PhysicsPlayerController>();
			if (physicsPlayerController != null && TryGetAimed(physicsPlayerController, out var control) && control.Machine.DropId == dropId)
			{
				Object.FindFirstObjectByType<ProductionCanvasView>(FindObjectsInactive.Include)?.PlayUpgradeDenied();
			}
		}

		internal static void Ensure(HayInventoryWorldItem machine)
		{
			if (!Application.isPlaying)
			{
				return;
			}
			MachineUpgradeControl componentInChildren = machine.GetComponentInChildren<MachineUpgradeControl>(includeInactive: true);
			bool flag = CrewToolUpgradeBalance.PurchasesEnabled && machine.ToolActive && MachineUpgradeBalance.Supports(machine.Tool);
			if (componentInChildren != null)
			{
				componentInChildren.gameObject.SetActive(flag);
			}
			else
			{
				if (!flag)
				{
					return;
				}
				GameObject gameObject = new GameObject("Machine upgrade control");
				gameObject.transform.SetParent(machine.transform, worldPositionStays: false);
				gameObject.transform.localPosition = ((machine.Tool == HayTool.Conveyor) ? new Vector3(0.57f, 0.45f, -1.15f) : new Vector3(0.65f, 0.65f, -0.3f));
				gameObject.transform.localRotation = Quaternion.Euler(0f, 0f, -22f);
				if (machine.Tool == HayTool.Shredder)
				{
					Renderer[] componentsInChildren = machine.GetComponentsInChildren<Renderer>();
					foreach (Renderer renderer in componentsInChildren)
					{
						if (!(renderer.name != "Bottom Intake Right Rail"))
						{
							Bounds bounds = renderer.bounds;
							gameObject.transform.position = bounds.center + Vector3.up * (bounds.extents.y + 0.12f) + machine.transform.right * 0.11f;
							break;
						}
					}
				}
				componentInChildren = gameObject.AddComponent<MachineUpgradeControl>();
				componentInChildren.Machine = machine;
				if (housing == null)
				{
					housing = MakeMaterial(new Color(0.08f, 0.13f, 0.15f));
				}
				if (mark == null)
				{
					mark = MakeMaterial(new Color(0.9f, 0.72f, 0.22f));
				}
				Part(gameObject.transform, "Plate", Vector3.zero, new Vector3(0.28f, 0.065f, 0.36f), housing);
				if (machine.Tool == HayTool.Shredder)
				{
					Part(gameObject.transform, "Mount", new Vector3(0f, -0.075f, 0f), new Vector3(0.055f, 0.12f, 0.07f), housing);
				}
				Part(gameObject.transform, "Arrow stem", new Vector3(0f, 0.04f, -0.015f), new Vector3(0.035f, 0.014f, 0.17f), mark);
				Part(gameObject.transform, "Arrow left", new Vector3(-0.033f, 0.04f, 0.065f), new Vector3(0.035f, 0.014f, 0.11f), mark).localRotation = Quaternion.Euler(0f, 42f, 0f);
				Part(gameObject.transform, "Arrow right", new Vector3(0.033f, 0.04f, 0.065f), new Vector3(0.035f, 0.014f, 0.11f), mark).localRotation = Quaternion.Euler(0f, -42f, 0f);
				BoxCollider boxCollider = gameObject.AddComponent<BoxCollider>();
				boxCollider.size = new Vector3(0.3f, 0.1f, 0.38f);
				boxCollider.isTrigger = true;
			}
		}

		private static Material MakeMaterial(Color color)
		{
			Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
			material.SetColor("_BaseColor", color);
			material.SetFloat("_Smoothness", 0f);
			return material;
		}

		private static Transform Part(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
		{
			GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
			obj.name = name;
			obj.transform.SetParent(parent, worldPositionStays: false);
			obj.transform.localPosition = position;
			obj.transform.localScale = scale;
			Collider component = obj.GetComponent<Collider>();
			component.enabled = false;
			Object.Destroy(component);
			obj.GetComponent<Renderer>().sharedMaterial = material;
			return obj.transform;
		}

		public static bool TryGetAimed(PhysicsPlayerController player, out MachineUpgradeControl control)
		{
			control = null;
			if (player != null && player.AcceptGameplayInput && player.ViewCamera != null)
			{
				return TryHit(player, new Ray(player.ViewCamera.transform.position, player.ViewCamera.transform.forward), 4.5f, out control);
			}
			return false;
		}

		internal static bool TryHit(PhysicsPlayerController player, Ray ray, float range, out MachineUpgradeControl control)
		{
			control = null;
			if (!CrewToolUpgradeBalance.PurchasesEnabled)
			{
				return false;
			}
			int num = Physics.RaycastNonAlloc(ray, Hits, range, -1, QueryTriggerInteraction.Collide);
			if (num == Hits.Length)
			{
				return false;
			}
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = Hits[i];
				if (!(raycastHit.collider == null) && !raycastHit.collider.transform.IsChildOf(player.transform))
				{
					MachineUpgradeControl component = raycastHit.collider.GetComponent<MachineUpgradeControl>();
					if ((!raycastHit.collider.isTrigger || !(component == null)) && !(raycastHit.distance >= num2))
					{
						num2 = raycastHit.distance;
						control = component;
					}
				}
			}
			if (control != null && control.Machine != null)
			{
				return control.Machine.ToolActive;
			}
			return false;
		}
	}
}
