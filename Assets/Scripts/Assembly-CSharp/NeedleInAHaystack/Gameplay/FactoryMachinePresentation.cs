using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class FactoryMachinePresentation : MonoBehaviour
	{
		private HayInventoryWorldItem machine;

		private Transform fill;

		private Transform press;

		private Transform gate;

		private Vector3 pressRest;

		private Transform[] rollers;

		private Transform piston;

		private float pistonAnchor;

		private float pressHalfHeight;

		private HayPiecePickup pressingPickup;

		private Transform pressingVisual;

		private Vector3 visualRestScale;

		private Vector3 visualRestPosition;

		private float visualBottom;

		private float visualHeight;

		private float visualOrigin;

		private double observedPress = double.MinValue;

		private void ReleasePressedVisual()
		{
			if (pressingVisual != null)
			{
				pressingVisual.localScale = visualRestScale;
				pressingVisual.localPosition = visualRestPosition;
			}
			pressingVisual = null;
			pressingPickup = null;
		}

		private void OnDisable()
		{
			ReleasePressedVisual();
		}

		private void UpdatePressedVisual(AutomationFlightState state, float t)
		{
			if (press == null)
			{
				return;
			}
			if (state.Started != observedPress)
			{
				ReleasePressedVisual();
				observedPress = state.Started;
			}
			if (state.Phase == 0 || t >= 1f)
			{
				ReleasePressedVisual();
				return;
			}
			if (pressingVisual == null && machine.NetworkManager != null && machine.NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(state.CargoNetworkId, out var value))
			{
				HayPiecePickup component = value.GetComponent<HayPiecePickup>();
				if (component != null && !component.IsHeld && component.IsWorldPickup && component.PressVisual != null)
				{
					pressingPickup = component;
					pressingVisual = component.PressVisual;
					visualRestScale = pressingVisual.localScale;
					visualRestPosition = pressingVisual.localPosition;
					Renderer[] componentsInChildren = pressingVisual.GetComponentsInChildren<Renderer>();
					Bounds bounds = new Bounds(pressingVisual.position, Vector3.zero);
					Renderer[] array = componentsInChildren;
					foreach (Renderer renderer in array)
					{
						bounds.Encapsulate(renderer.bounds);
					}
					visualBottom = bounds.min.y;
					visualHeight = Mathf.Max(0.01f, bounds.size.y);
					visualOrigin = pressingVisual.position.y;
				}
			}
			if (pressingVisual == null)
			{
				return;
			}
			if (state.Phase == 0 || t >= 1f || pressingPickup == null || pressingPickup.IsHeld || !pressingPickup.IsWorldPickup || (pressingPickup.transform.position - machine.transform.position).sqrMagnitude > 16f)
			{
				ReleasePressedVisual();
				return;
			}
			float num = base.transform.TransformPoint(press.localPosition - Vector3.up * pressHalfHeight).y;
			float num2 = visualBottom + Mathf.Max(0.02f, visualHeight * 0.05f) + 0.015f;
			if (num < num2)
			{
				press.position += Vector3.up * (num2 - num);
				num = num2;
			}
			float num3 = Mathf.Clamp((num - visualBottom - 0.015f) / visualHeight, 0.03f, 1f);
			pressingVisual.localScale = Vector3.Scale(visualRestScale, new Vector3(1f, num3, 1f));
			pressingVisual.localPosition = visualRestPosition + pressingVisual.parent.InverseTransformVector(Vector3.up * ((1f - num3) * (visualBottom - visualOrigin)));
		}

		public void Configure(HayInventoryWorldItem value)
		{
			machine = value;
			HayTool tool = machine.Tool;
			if (tool == HayTool.BalePress || tool == HayTool.HayPackager || tool == HayTool.Sorter || tool == HayTool.Hopper)
			{
				Transform transform = base.transform.Find("Deck");
				if (transform != null)
				{
					ConveyorContinuousDeck.ReplaceMachineDeck(transform.GetComponent<BoxCollider>());
				}
			}
			base.gameObject.AddComponent<MachineActionAudio>().Configure(machine);
			press = base.transform.Find("Press head");
			gate = base.transform.Find("Diverter");
			if (press != null)
			{
				base.gameObject.AddComponent<ConveyorDetectorHayPassThrough>().ConfigureColliders(machine, press.GetComponentsInChildren<Collider>(includeInactive: true));
			}
			if (press != null)
			{
				pressRest = press.localPosition;
				pressHalfHeight = press.localScale.y * 0.5f;
			}
			Transform transform2 = base.transform.Find("Press crossbeam");
			pistonAnchor = ((transform2 != null) ? transform2.localPosition.y : (pressRest.y + 0.35f));
			List<Transform> list = new List<Transform>();
			Transform[] componentsInChildren = GetComponentsInChildren<Transform>();
			foreach (Transform transform3 in componentsInChildren)
			{
				if (transform3.name == "Steel roller" && transform3.TryGetComponent<Renderer>(out var component) && component.enabled)
				{
					list.Add(transform3);
				}
				if (transform3.name == "Piston")
				{
					piston = transform3;
				}
			}
			rollers = list.ToArray();
			if (machine.Tool == HayTool.StorageSilo || (machine.Tool == HayTool.BalePress && FullGameFeatures.Enabled))
			{
				GameObject gameObject = ((machine.Tool == HayTool.BalePress) ? HayPiecePickup.CreateHandfulVisual(base.transform) : HayPiecePickup.CreateChunkVisual(base.transform));
				gameObject.name = "Stored hay preview";
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				fill = gameObject.transform;
			}
		}

		internal static float CompressedHayHeight(float size, float underside)
		{
			return Mathf.Max(0.02f, Mathf.Min(size, underside - 0.44f - 0.02f));
		}

		private int StoredCapacity()
		{
			if (machine.Tool != HayTool.StorageSilo)
			{
				if (machine.Tool != HayTool.Hopper)
				{
					return HaystackDirector.ActiveLocalDirector?.PressBatchSizeOf(machine) ?? 6000;
				}
				return 30000;
			}
			return HaystackDirector.ActiveLocalDirector?.MachineBufferCapacityOf(machine) ?? SiloStorageUpgrade.Capacity(0);
		}

		private void Update()
		{
			if (machine == null)
			{
				return;
			}
			AutomationFlightState state = machine.PresentedAutomation(out var renderTime);
			float num = Mathf.Clamp01((float)(renderTime - state.Started) / Mathf.Max(0.01f, state.Duration));
			if (press != null)
			{
				press.localPosition = pressRest - Vector3.up * ((state.Phase > 0) ? (Mathf.Sin(num * MathF.PI) * 0.65f) : 0f);
			}
			UpdatePressedVisual(state, num);
			if (piston != null && press != null)
			{
				float num2 = press.localPosition.y + pressHalfHeight - 0.01f;
				piston.localPosition = new Vector3(pressRest.x, (pistonAnchor + num2) * 0.5f, pressRest.z);
				piston.localScale = new Vector3(0.18f, Mathf.Max(0.01f, pistonAnchor - num2) * 0.5f, 0.18f);
			}
			if (fill != null)
			{
				fill.gameObject.SetActive(machine.StoredHay > 0);
				float f = Mathf.Clamp01((float)machine.StoredHay / (float)Mathf.Max(1, StoredCapacity()));
				float num3 = Mathf.Lerp(0.15f, 1.1f, Mathf.Pow(f, 1f / 3f));
				float underside = ((press != null) ? (press.localPosition.y - pressHalfHeight) : 0f);
				if (press != null && state.Phase > 0 && num >= 0.5f)
				{
					underside = pressRest.y - 0.65f - pressHalfHeight;
				}
				float num4 = ((press != null) ? CompressedHayHeight(num3, underside) : num3);
				Vector3 vector = ((machine.Tool == HayTool.BalePress) ? (HayPiecePickup.ResolveBundleHalfExtents(HayRepresentationTier.Handful) * 2f) : HayPiecePickup.ChunkColliderSize);
				fill.localScale = new Vector3(num3 / vector.x, num4 / vector.y, num3 / vector.z);
				fill.localPosition = new Vector3(0f, 0.44f + num4 * 0.5f, (press != null) ? pressRest.z : 0f);
			}
			if (rollers != null && machine.ToolActive && machine.HasPower)
			{
				Transform[] array = rollers;
				for (int i = 0; i < array.Length; i++)
				{
					array[i].Rotate(0f, Time.deltaTime * 150f, 0f, Space.Self);
				}
			}
			if (gate != null && state.Phase > 0)
			{
				gate.localRotation = Quaternion.Slerp(gate.localRotation, Quaternion.Euler(0f, (state.Phase == 1) ? (-35) : 35, 0f), Time.deltaTime * 10f);
			}
		}
	}
}
