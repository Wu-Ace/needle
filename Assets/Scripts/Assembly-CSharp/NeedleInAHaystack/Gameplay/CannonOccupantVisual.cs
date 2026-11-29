using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	public sealed class CannonOccupantVisual : MonoBehaviour
	{
		private CannonPresentation cannon;

		private NetworkObject lastPayload;

		private PhysicsPlayerController player;

		private Transform visual;

		private Transform changedCamera;

		private Vector3 visualPosition;

		private Vector3 cameraPosition;

		private Quaternion visualRotation;

		private Quaternion cameraRotation;

		private bool posed;

		private readonly List<Renderer> gathered = new List<Renderer>();

		private readonly List<Renderer> hidden = new List<Renderer>();

		private HandheldItemController hands;

		private static readonly HandSide[] Sides = new HandSide[2]
		{
			HandSide.Left,
			HandSide.Right
		};

		private void Awake()
		{
			cannon = GetComponent<CannonPresentation>();
		}

		private void OnEnable()
		{
			RenderPipelineManager.beginCameraRendering += Begin;
			RenderPipelineManager.endCameraRendering += End;
		}

		private void OnDisable()
		{
			Restore();
			RenderPipelineManager.beginCameraRendering -= Begin;
			RenderPipelineManager.endCameraRendering -= End;
		}

		private void Begin(ScriptableRenderContext context, Camera camera)
		{
			Restore();
			HayInventoryWorldItem hayInventoryWorldItem = ((cannon != null) ? cannon.Item : null);
			if (hayInventoryWorldItem == null || !hayInventoryWorldItem.IsSpawned || hayInventoryWorldItem.Automation.Phase != 1 || hayInventoryWorldItem.NetworkManager == null || hayInventoryWorldItem.NetworkManager.SpawnManager == null || !hayInventoryWorldItem.NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(hayInventoryWorldItem.Automation.CargoNetworkId, out var value))
			{
				return;
			}
			if (value != lastPayload)
			{
				lastPayload = value;
				player = value.GetComponent<PhysicsPlayerController>();
				hands = value.GetComponent<HandheldItemController>();
				Animator componentInChildren = value.GetComponentInChildren<Animator>(includeInactive: true);
				visual = ((componentInChildren != null) ? componentInChildren.transform : null);
			}
			if (!(player == null) && !player.IsCollapsed)
			{
				HideEquipment(value.transform);
				Vector3 vector = CannonPolicy.Direction(hayInventoryWorldItem.transform, hayInventoryWorldItem.MachineState);
				Vector3 vector2 = CannonPolicy.Pivot(hayInventoryWorldItem.transform);
				if (visual != null)
				{
					visualPosition = visual.localPosition;
					visualRotation = visual.localRotation;
					Vector3 normalized = Vector3.ProjectOnPlane(Vector3.up, vector).normalized;
					visual.SetPositionAndRotation(vector2 - vector * 0.3f, Quaternion.LookRotation(normalized, vector) * visualRotation);
				}
				if (player.IsOwner && camera == player.ViewCamera)
				{
					changedCamera = camera.transform;
					cameraPosition = changedCamera.localPosition;
					cameraRotation = changedCamera.localRotation;
					changedCamera.SetPositionAndRotation(vector2 + vector * 1.25f, Quaternion.Euler(player.OwnerPitch - CannonPolicy.Pitch(hayInventoryWorldItem.MachineState), player.OwnerYaw, 0f));
				}
				posed = true;
			}
		}

		private void End(ScriptableRenderContext context, Camera camera)
		{
			Restore();
		}

		private void LateUpdate()
		{
			Restore();
		}

		private void HideEquipment(Transform root)
		{
			gathered.Clear();
			root.GetComponentsInChildren(includeInactive: false, gathered);
			foreach (Renderer item in gathered)
			{
				if (item != null && !item.forceRenderingOff && (visual == null || !item.transform.IsChildOf(visual)))
				{
					item.forceRenderingOff = true;
					hidden.Add(item);
				}
			}
			if (hands == null)
			{
				return;
			}
			HandSide[] sides = Sides;
			foreach (HandSide hand in sides)
			{
				HandheldItem heldItem = hands.GetHeldItem(hand);
				if (heldItem == null)
				{
					continue;
				}
				gathered.Clear();
				heldItem.GetComponentsInChildren(includeInactive: false, gathered);
				foreach (Renderer item2 in gathered)
				{
					if (item2 != null && !item2.forceRenderingOff)
					{
						item2.forceRenderingOff = true;
						hidden.Add(item2);
					}
				}
			}
		}

		private void Restore()
		{
			foreach (Renderer item in hidden)
			{
				if (item != null)
				{
					item.forceRenderingOff = false;
				}
			}
			hidden.Clear();
			if (posed)
			{
				if (visual != null)
				{
					visual.SetLocalPositionAndRotation(visualPosition, visualRotation);
				}
				if (changedCamera != null)
				{
					changedCamera.SetLocalPositionAndRotation(cameraPosition, cameraRotation);
				}
				changedCamera = null;
				posed = false;
			}
		}
	}
}
