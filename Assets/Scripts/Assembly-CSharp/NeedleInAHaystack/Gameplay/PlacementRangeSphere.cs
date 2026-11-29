using System;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class PlacementRangeSphere : MonoBehaviour
	{
		private Material material;

		public static void Add(GameObject ghost, HayTool tool)
		{
			if (tool == HayTool.PowerPole && ghost.GetComponent<PowerLinePreview>() == null)
			{
				ghost.AddComponent<PowerLinePreview>();
			}
			bool flag = tool == HayTool.Sprinkler;
			if (!FactoryPowerPolicy.IsNode(tool) && !AutomationBalance.IsHarvester(tool) && !flag)
			{
				return;
			}
			GameObject gameObject = new GameObject("Placement reach");
			gameObject.transform.SetParent(ghost.transform, worldPositionStays: false);
			PlacementRangeSphere placementRangeSphere = gameObject.AddComponent<PlacementRangeSphere>();
			placementRangeSphere.material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
			placementRangeSphere.material.color = (FactoryPowerPolicy.IsNode(tool) ? new Color(1f, 0.85f, 0.15f) : (flag ? new Color(0.62f, 0.5f, 0.95f) : new Color(0.7f, 0.9f, 1f)));
			float num = (FactoryPowerPolicy.IsNode(tool) ? 15f : ((!flag) ? AutomationBalance.Reach(tool, HaystackDirector.ActiveLocalDirector?.HarvesterReachLevel(tool) ?? 1) : (HaystackDirector.ActiveLocalDirector?.SprinklerRadius ?? 11f)));
			if (flag)
			{
				gameObject.transform.localPosition = Vector3.up * 0.45f;
			}
			if (tool == HayTool.Crane)
			{
				CranePresentation.PreparePreview(ghost, gameObject, placementRangeSphere.material);
				return;
			}
			if (tool == HayTool.Clutcher)
			{
				gameObject.transform.localPosition = ClutcherPolicy.MountLocal;
				LineRenderer lineRenderer = gameObject.AddComponent<LineRenderer>();
				lineRenderer.sharedMaterial = placementRangeSphere.material;
				lineRenderer.useWorldSpace = false;
				float startWidth = (lineRenderer.endWidth = 0.035f);
				lineRenderer.startWidth = startWidth;
				lineRenderer.positionCount = 16;
				Vector3 vector = new Vector3(-0.12f, -0.12f, 1f);
				for (int i = 0; i < 4; i++)
				{
					Vector3 vector2 = i switch
					{
						0 => new Vector3(0.12f, -0.12f, 1f), 
						1 => new Vector3(0.12f, 0.12f, 1f), 
						2 => new Vector3(-0.12f, 0.12f, 1f), 
						_ => new Vector3(-0.12f, -0.12f, 1f), 
					};
					lineRenderer.SetPosition(i * 4, Vector3.zero);
					lineRenderer.SetPosition(i * 4 + 1, vector.normalized * num);
					lineRenderer.SetPosition(i * 4 + 2, vector2.normalized * num);
					lineRenderer.SetPosition(i * 4 + 3, Vector3.zero);
					vector = vector2;
				}
				return;
			}
			if (tool == HayTool.RobotArm)
			{
				AutomationArmRig componentInChildren = ghost.GetComponentInChildren<AutomationArmRig>();
				if ((object)componentInChildren != null && componentInChildren.Ready)
				{
					componentInChildren.SetReachLevel(HaystackDirector.ActiveLocalDirector?.HarvesterReachLevel(tool) ?? 1);
					num = componentInChildren.MaximumReach;
					gameObject.transform.localPosition = ghost.transform.InverseTransformPoint(componentInChildren.Shoulder);
					goto IL_02f8;
				}
			}
			if (tool == HayTool.Drone)
			{
				gameObject.transform.localPosition = Vector3.up;
			}
			goto IL_02f8;
			IL_02f8:
			for (int j = 0; j < 11; j++)
			{
				GameObject obj = new GameObject("Range grid");
				obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
				LineRenderer lineRenderer2 = obj.AddComponent<LineRenderer>();
				lineRenderer2.sharedMaterial = placementRangeSphere.material;
				lineRenderer2.useWorldSpace = false;
				lineRenderer2.loop = true;
				lineRenderer2.positionCount = 48;
				float startWidth = (lineRenderer2.endWidth = 0.065f);
				lineRenderer2.startWidth = startWidth;
				for (int k = 0; k < 48; k++)
				{
					float f = (float)k * MathF.PI * 2f / 48f;
					Vector3 vector3;
					if (j < 5)
					{
						float f2 = (float)(j - 2) * MathF.PI / 6f;
						vector3 = new Vector3(Mathf.Cos(f) * Mathf.Cos(f2), Mathf.Sin(f2), Mathf.Sin(f) * Mathf.Cos(f2));
					}
					else
					{
						vector3 = Quaternion.Euler(0f, (j - 5) * 30, 0f) * new Vector3(Mathf.Cos(f), Mathf.Sin(f), 0f);
					}
					lineRenderer2.SetPosition(k, vector3 * num);
				}
			}
		}

		private void OnDestroy()
		{
			if (material != null)
			{
				UnityEngine.Object.Destroy(material);
			}
		}
	}
}
