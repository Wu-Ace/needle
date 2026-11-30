using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class AutomationDeliveryLink : MonoBehaviour
	{
		private HayInventoryWorldItem machine;

		private HayTool previewTool;

		private LineRenderer line;

		private Material material;

		public void Configure(HayInventoryWorldItem owner)
		{
			machine = owner;
		}

		public void ConfigurePreview(HayTool tool)
		{
			previewTool = tool;
		}

		internal static HayInventoryWorldItem Nearest(HayTool tool, Transform source, Scene scene, out Vector3 point, bool beltsOnly = false)
		{
			point = default;
			if (!AutomationBalance.IsHarvester(tool) || tool == HayTool.Clutcher)
			{
				return null;
			}
			AutomationArmRig componentInChildren = source.GetComponentInChildren<AutomationArmRig>();
			HayInventoryWorldItem componentInParent = source.GetComponentInParent<HayInventoryWorldItem>();
			HaystackDirector haystackDirector = ((componentInParent != null) ? HaystackDirector.ForWorldTool(componentInParent.DropId, componentInParent.IsServer) : HaystackDirector.ActiveLocalDirector);
			int num = ((!(haystackDirector != null)) ? 1 : haystackDirector.HarvesterReachLevel(tool));
			if (componentInChildren != null && componentInChildren.Ready)
			{
				componentInChildren.SetReachLevel(num);
			}
			Vector3 vector = ((componentInChildren != null && componentInChildren.Ready) ? componentInChildren.Shoulder : (source.position + Vector3.up));
			float num2 = ((componentInChildren != null && componentInChildren.Ready) ? componentInChildren.MaximumReach : AutomationBalance.Reach(tool, num));
			float num3 = float.PositiveInfinity;
			HayInventoryWorldItem hayInventoryWorldItem = null;
			bool flag = tool == HayTool.RobotVacuum && !beltsOnly;
			foreach (HayInventoryWorldItem activeInstance in HayInventoryWorldItem.ActiveInstances)
			{
				if (activeInstance == null || !activeInstance.IsSpawned || !activeInstance.ToolActive || activeInstance.IsHeld || activeInstance.gameObject.scene != scene || (haystackDirector != null && !haystackDirector.RoyaleMayFeed(componentInParent, activeInstance)))
				{
					continue;
				}
				if (flag && RobotVacuumIntakes.IsIntake(activeInstance.Tool))
				{
					if (TryGetIntakeLinkPoint(activeInstance, haystackDirector, out var point2) && !((point2 - vector).sqrMagnitude > num2 * num2))
					{
						float sqrMagnitude = (point2 - source.position).sqrMagnitude;
						if (!(sqrMagnitude > num3) && (sqrMagnitude != num3 || !(hayInventoryWorldItem != null) || activeInstance.DropId < hayInventoryWorldItem.DropId))
						{
							num3 = sqrMagnitude;
							hayInventoryWorldItem = activeInstance;
							point = point2;
						}
					}
				}
				else
				{
					if (activeInstance.Tool != HayTool.Conveyor)
					{
						continue;
					}
					for (int i = 0; i <= 12; i++)
					{
						Vector3 point3 = activeInstance.ConveyorSurface((float)i / 12f) + Vector3.up * (0.39249998f + ((tool == HayTool.RobotArm) ? (37f / 160f) : 0f));
						float sqrMagnitude2 = (point3 - source.position).sqrMagnitude;
						if (!(sqrMagnitude2 > num3) && !((componentInChildren != null && componentInChildren.Ready) ? (!HaystackDirector.TryArmReleasePoint(componentInChildren, vector, num2, belt: true, ref point3)) : ((point3 - vector).sqrMagnitude > num2 * num2)) && !(sqrMagnitude2 > num3) && (sqrMagnitude2 != num3 || !(hayInventoryWorldItem != null) || activeInstance.DropId < hayInventoryWorldItem.DropId))
						{
							num3 = sqrMagnitude2;
							hayInventoryWorldItem = activeInstance;
							point = point3;
						}
					}
				}
			}
			return hayInventoryWorldItem;
		}

		private static bool TryGetIntakeLinkPoint(HayInventoryWorldItem receiver, HaystackDirector director, out Vector3 point)
		{
			point = default;
			if (receiver.Tool == HayTool.Generator)
			{
				if (!RobotVacuumIntakes.GeneratorTakesFuel(receiver.GeneratorBroken, receiver.StoredHay, 1, (director != null) ? director.GeneratorTankLevelOf(receiver) : 0, FullGameFeatures.Enabled))
				{
					return false;
				}
				point = receiver.transform.TransformPoint(RobotVacuumIntakes.GeneratorChuteDrop);
				return true;
			}
			HayBalerStationMarker componentInChildren = receiver.GetComponentInChildren<HayBalerStationMarker>();
			if (componentInChildren == null)
			{
				return false;
			}
			point = ((componentInChildren.DepositCollider != null) ? componentInChildren.DepositCollider.bounds.center : componentInChildren.transform.position);
			return true;
		}

		private void LateUpdate()
		{
			if (!(machine == null) || !AutomationBalance.IsHarvester(previewTool))
			{
				if (line != null)
				{
					line.enabled = false;
				}
				return;
			}
			if (Nearest(previewTool, base.transform, base.gameObject.scene, out var point) == null)
			{
				if (line != null)
				{
					line.enabled = false;
				}
				return;
			}
			if (line == null)
			{
				GameObject gameObject = new GameObject("Conveyor delivery link");
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				line = gameObject.AddComponent<LineRenderer>();
				line.useWorldSpace = true;
				line.positionCount = 2;
				LineRenderer lineRenderer = line;
				float startWidth = (line.endWidth = 0.04f);
				lineRenderer.startWidth = startWidth;
				material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
				material.color = Color.white;
				line.sharedMaterial = material;
				line.shadowCastingMode = ShadowCastingMode.Off;
				line.receiveShadows = false;
			}
			line.enabled = true;
			line.SetPosition(0, base.transform.position + Vector3.up * 0.65f);
			line.SetPosition(1, point);
		}

		private void OnDisable()
		{
			if (line != null)
			{
				line.enabled = false;
			}
		}

		private void OnDestroy()
		{
			if (material != null)
			{
				Object.Destroy(material);
			}
		}
	}
}
