using System;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class NavigationMapItem : HandheldItem
	{
		[SerializeField]
		private Transform directionArrowRoot;

		[SerializeField]
		private Renderer[] mapRenderers = Array.Empty<Renderer>();

		[SerializeField]
		private Renderer[] arrowRenderers = Array.Empty<Renderer>();

		[SerializeField]
		[Min(0.5f)]
		private float arrowForwardDistance = 2.15f;

		[SerializeField]
		private float arrowVerticalOffset = -0.72f;

		[SerializeField]
		[Min(0.5f)]
		private float recoveryBelowY = -12f;

		private readonly NetworkVariable<bool> unlocked = new NetworkVariable<bool>(value: false);

		private Pose unlockedSpawnPose;

		public bool IsUnlocked => unlocked.Value;

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			NetworkVariable<bool> networkVariable = unlocked;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleUnlockedChanged));
			ApplyUnlockedPresentation();
			if (base.IsServer && base.Body != null)
			{
				base.Body.isKinematic = !unlocked.Value;
				base.Body.useGravity = unlocked.Value;
			}
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<bool> networkVariable = unlocked;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleUnlockedChanged));
			base.OnNetworkDespawn();
		}

		public void UnlockAtServer(Pose pose)
		{
			if (base.IsServer && float.IsFinite(pose.position.x) && float.IsFinite(pose.position.y) && float.IsFinite(pose.position.z))
			{
				unlockedSpawnPose = pose;
				if (base.Body != null)
				{
					base.Body.isKinematic = true;
					base.Body.position = pose.position;
					base.Body.rotation = pose.rotation;
					base.Body.isKinematic = false;
					base.Body.useGravity = true;
					base.Body.linearVelocity = Vector3.zero;
					base.Body.angularVelocity = Vector3.zero;
					base.Body.WakeUp();
				}
				else
				{
					base.transform.SetPositionAndRotation(pose.position, pose.rotation);
				}
				NetworkTransform component = GetComponent<NetworkTransform>();
				if (component != null)
				{
					component.Teleport(base.transform.position, base.transform.rotation, base.transform.localScale);
				}
				unlocked.Value = true;
				RecaptureResetPoseAtCurrentWorldPose();
				ApplyUnlockedPresentation();
			}
		}

		public void LockAndResetServer()
		{
			if (base.IsServer)
			{
				unlocked.Value = false;
				ResetItemServer();
				if (base.Body != null)
				{
					base.Body.isKinematic = true;
					base.Body.useGravity = false;
				}
				ApplyUnlockedPresentation();
			}
		}

		public override bool TryPrimaryUseOwner(HandheldItemController holder)
		{
			return true;
		}

		public override string GetContextPromptOwner(HandheldItemController holder)
		{
			if (!base.IsHeld)
			{
				return string.Empty;
			}
			return "RIGHT CLICK  Drop";
		}

		protected override bool CanPickupServer(HandheldItemController holder, HandSide hand, out string rejection)
		{
			rejection = (unlocked.Value ? string.Empty : "The route map has not been issued yet");
			return unlocked.Value;
		}

		protected override bool ShouldEnableColliderForMode(Collider collider, HandheldItemMode mode)
		{
			if (unlocked.Value)
			{
				return base.ShouldEnableColliderForMode(collider, mode);
			}
			return false;
		}

		protected override void OnServerFixedUpdate()
		{
			if (unlocked.Value && !base.IsHeld && !(base.Body == null) && !(base.Body.position.y >= recoveryBelowY))
			{
				base.Body.isKinematic = true;
				base.Body.position = unlockedSpawnPose.position;
				base.Body.rotation = unlockedSpawnPose.rotation;
				base.Body.isKinematic = false;
				base.Body.linearVelocity = Vector3.zero;
				base.Body.angularVelocity = Vector3.zero;
				base.Body.WakeUp();
				NetworkTransform component = GetComponent<NetworkTransform>();
				if (component != null)
				{
					component.Teleport(base.transform.position, base.transform.rotation, base.transform.localScale);
				}
			}
		}

		protected override void UpdateItemPresentation()
		{
			ApplyUnlockedPresentation();
			bool num = unlocked.Value && base.IsHeld && base.NetworkManager != null && base.HolderClientId == base.NetworkManager.LocalClientId;
			Vector3 target = default;
			bool flag = num && OutdoorWorldDirector.Instance != null && OutdoorWorldDirector.Instance.TryGetNavigationTarget(out target);
			SetRendererState(arrowRenderers, flag);
			if (!flag || directionArrowRoot == null)
			{
				return;
			}
			NetworkObject networkObject = base.NetworkManager.SpawnManager?.GetPlayerNetworkObject(base.HolderClientId);
			PhysicsPlayerController physicsPlayerController = ((networkObject != null) ? networkObject.GetComponent<PhysicsPlayerController>() : null);
			Camera camera = ((physicsPlayerController != null) ? physicsPlayerController.ViewCamera : null);
			if (!(camera == null))
			{
				Vector3 vector = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
				if (vector.sqrMagnitude < 0.001f)
				{
					vector = Vector3.forward;
				}
				Vector3 vector2 = Vector3.ProjectOnPlane(target - camera.transform.position, Vector3.up);
				if (vector2.sqrMagnitude < 0.001f)
				{
					vector2 = vector;
				}
				directionArrowRoot.SetPositionAndRotation(camera.transform.position + vector.normalized * arrowForwardDistance + Vector3.up * arrowVerticalOffset, Quaternion.LookRotation(vector2.normalized, Vector3.up));
			}
		}

		private void HandleUnlockedChanged(bool _, bool __)
		{
			ApplyUnlockedPresentation();
		}

		private void ApplyUnlockedPresentation()
		{
			SetRendererState(mapRenderers, unlocked.Value);
			if (!unlocked.Value || !base.IsHeld)
			{
				SetRendererState(arrowRenderers, enabled: false);
			}
			if (base.PickupCollider != null)
			{
				base.PickupCollider.enabled = unlocked.Value && !base.IsHeld;
			}
		}

		private static void SetRendererState(Renderer[] renderers, bool enabled)
		{
			if (renderers == null)
			{
				return;
			}
			for (int i = 0; i < renderers.Length; i++)
			{
				if (renderers[i] != null)
				{
					renderers[i].enabled = enabled;
				}
			}
		}

		protected override void __initializeVariables()
		{
			if (unlocked == null)
			{
				throw new Exception("NavigationMapItem.unlocked cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			unlocked.Initialize(this);
			__nameNetworkVariable(unlocked, "unlocked");
			NetworkVariableFields.Add(unlocked);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "NavigationMapItem";
		}
	}
}
