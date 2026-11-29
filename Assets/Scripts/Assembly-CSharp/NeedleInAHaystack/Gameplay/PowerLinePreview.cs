using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class PowerLinePreview : MonoBehaviour
	{
		private readonly List<int> targets = new List<int>();

		private readonly List<LineRenderer> lines = new List<LineRenderer>();

		private readonly Vector3[] points = new Vector3[25];

		private Vector3 lastPosition;

		private Quaternion lastRotation;

		private FactoryPowerPolicy.LinkMode lastMode;

		private int lastRevision = -1;

		private void OnDisable()
		{
			lastRevision = -1;
		}

		private void LateUpdate()
		{
			FactoryPowerPolicy.Layout current = PowerCableLayout.Current;
			FactoryPowerPolicy.LinkMode localPowerPoleLinkMode = HaystackDirector.LocalPowerPoleLinkMode;
			Transform transform = base.transform;
			if (PowerCableLayout.Revision == lastRevision && localPowerPoleLinkMode == lastMode && transform.position == lastPosition && transform.rotation == lastRotation)
			{
				return;
			}
			lastRevision = PowerCableLayout.Revision;
			lastMode = localPowerPoleLinkMode;
			lastPosition = transform.position;
			lastRotation = transform.rotation;
			current.Propose(new FactoryPowerPolicy.Node(uint.MaxValue, transform.position, generator: false, localPowerPoleLinkMode, int.MinValue), targets);
			Vector3 vector = PowerMachinePresentation.PoleTerminal(transform);
			int num = 0;
			for (int i = 0; i < targets.Count; i++)
			{
				HayInventoryWorldItem hayInventoryWorldItem = PowerCableLayout.Item(targets[i]);
				if (!(hayInventoryWorldItem == null))
				{
					Vector3 to;
					if (hayInventoryWorldItem.Tool == HayTool.Generator)
					{
						Vector3 vector2 = PowerMachinePresentation.GeneratorTerminal(hayInventoryWorldItem.transform, terminalA: true);
						Vector3 vector3 = PowerMachinePresentation.GeneratorTerminal(hayInventoryWorldItem.transform, terminalA: false);
						to = (((vector2 - vector).sqrMagnitude <= (vector3 - vector).sqrMagnitude) ? vector2 : vector3);
					}
					else
					{
						to = PowerMachinePresentation.PoleTerminal(hayInventoryWorldItem.transform);
					}
					Draw(num++, vector, to);
				}
			}
			for (int j = num; j < lines.Count; j++)
			{
				if (lines[j] != null)
				{
					lines[j].enabled = false;
				}
			}
		}

		private void Draw(int index, Vector3 from, Vector3 to)
		{
			while (lines.Count <= index)
			{
				GameObject obj = new GameObject("Power cable preview");
				obj.transform.SetParent(base.transform, worldPositionStays: false);
				LineRenderer lineRenderer = obj.AddComponent<LineRenderer>();
				lineRenderer.useWorldSpace = true;
				lineRenderer.positionCount = 25;
				float startWidth = (lineRenderer.endWidth = 0.045f);
				lineRenderer.startWidth = startWidth;
				lineRenderer.shadowCastingMode = ShadowCastingMode.Off;
				lineRenderer.receiveShadows = false;
				MeshRenderer componentInChildren = GetComponentInChildren<MeshRenderer>();
				if (componentInChildren != null)
				{
					lineRenderer.sharedMaterial = componentInChildren.sharedMaterial;
				}
				lines.Add(lineRenderer);
			}
			LineRenderer lineRenderer2 = lines[index];
			if (!(lineRenderer2 == null))
			{
				lineRenderer2.enabled = true;
				PowerMachinePresentation.SagCable(from, to, points);
				lineRenderer2.SetPositions(points);
			}
		}
	}
}
