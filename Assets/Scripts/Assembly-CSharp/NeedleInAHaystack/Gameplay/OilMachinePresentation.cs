using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal sealed class OilMachinePresentation : MonoBehaviour
	{
		private const float PumpStrokesPerSecond = 0.45f;

		private const float BeamSwingDegrees = 12f;

		private const float HeadDegreesPerSecond = 200f;

		private HayTool tool;

		private Transform beam;

		private Transform crank;

		private Transform head;

		private readonly List<Transform> nozzles = new List<Transform>();

		private HayInventoryWorldItem owner;

		private float nextOwnerLookup;

		private float pace;

		private float phase;

		internal void Configure(HayTool kind)
		{
			tool = kind;
			beam = base.transform.Find("Walking beam");
			crank = base.transform.Find("Crank");
			head = base.transform.Find("Sprinkler head");
			nozzles.Clear();
			if (!(head != null))
			{
				return;
			}
			foreach (Transform item in head)
			{
				if (item.name == "Nozzle")
				{
					nozzles.Add(item);
				}
			}
		}

		private void Update()
		{
			if (owner == null && Time.unscaledTime >= nextOwnerLookup)
			{
				nextOwnerLookup = Time.unscaledTime + 1f;
				owner = GetComponentInParent<HayInventoryWorldItem>();
			}
			bool flag = owner != null && owner.IsSpawned && owner.ToolActive && !owner.IsHeld && owner.HasOil;
			pace = Mathf.MoveTowards(pace, flag ? 1f : 0f, Time.deltaTime * 0.8f);
			if (pace <= 0f)
			{
				return;
			}
			if (tool == HayTool.OilPump)
			{
				phase = Mathf.Repeat(phase + Time.deltaTime * pace * 0.45f * MathF.PI * 2f, MathF.PI * 2f);
				if (beam != null)
				{
					beam.localRotation = Quaternion.Euler(Mathf.Sin(phase) * 12f, 0f, 0f);
				}
				if (crank != null)
				{
					crank.localRotation = Quaternion.Euler(phase * 57.29578f, 0f, 0f);
				}
			}
			else
			{
				if (head == null)
				{
					return;
				}
				head.Rotate(0f, Time.deltaTime * pace * 200f, 0f, Space.Self);
				if (!flag)
				{
					return;
				}
				Vector3 position = head.position;
				Vector3 up = head.up;
				foreach (Transform nozzle in nozzles)
				{
					Vector3 vector = Vector3.ProjectOnPlane(nozzle.position - position, up);
					if (!(vector.sqrMagnitude < 0.0001f))
					{
						vector.Normalize();
						Vector3 vector2 = Vector3.Cross(up, vector);
						OilSprayVfx.Spray(nozzle.position, (vector * 0.75f + up * 0.55f + vector2 * 0.35f).normalized, Time.deltaTime * pace);
					}
				}
			}
		}
	}
}
