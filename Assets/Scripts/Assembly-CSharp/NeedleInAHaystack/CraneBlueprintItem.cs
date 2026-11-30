using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class CraneBlueprintItem : HandheldItem
	{
		[Header("Crane blueprint references")]
		[SerializeField]
		private CampaignVanStockItem craneStock;

		[SerializeField]
		private Material validPreviewMaterialTemplate;

		[SerializeField]
		private Material invalidPreviewMaterialTemplate;

		[Tooltip("Authored park spot in WORLD space, deep under any terrain. The blueprint is a scene-root NetworkObject (never nested under the van), so its park cannot ride a parent.")]
		[SerializeField]
		private Vector3 parkWorldPosition = new Vector3(0f, -40f, 0f);

		[Header("Placement")]
		[SerializeField]
		[Min(2f)]
		private float placeRange = 14f;

		[SerializeField]
		[Range(0.5f, 1f)]
		private float maximumGroundNormalY = 0.85f;

		private static readonly Collider[] PlacementOverlaps = new Collider[24];

		private GameObject ghostRoot;

		private Material ghostMaterial;

		private Bounds craneLocalBounds;

		private bool craneBoundsCaptured;

		private bool ownerPlacementValid;

		private Vector3 ownerPlacementPoint;

		private float ownerPlacementYaw;

		public bool IsIssuedServer => base.transform.position.y > parkWorldPosition.y + 10f;

		public void ConfigureReferences(CampaignVanStockItem configuredCraneStock, Material configuredValidPreview, Material configuredInvalidPreview, Vector3 configuredParkWorldPosition)
		{
			craneStock = configuredCraneStock;
			validPreviewMaterialTemplate = configuredValidPreview;
			invalidPreviewMaterialTemplate = configuredInvalidPreview;
			parkWorldPosition = configuredParkWorldPosition;
		}

		public void IssueServer(Pose pose)
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton != null) || !singleton.IsListening || singleton.IsServer)
			{
				Rigidbody component = GetComponent<Rigidbody>();
				if (component != null)
				{
					component.isKinematic = false;
					component.linearVelocity = Vector3.zero;
					component.angularVelocity = Vector3.zero;
					component.position = pose.position;
					component.rotation = pose.rotation;
				}
				base.transform.SetPositionAndRotation(pose.position, pose.rotation);
				RecaptureResetPoseAtCurrentWorldPose();
				NetworkPoseSnap.SnapIfPresent(base.gameObject);
			}
		}

		public void ReparkServer()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton != null && singleton.IsListening && !singleton.IsServer)
			{
				return;
			}
			ResetItemServer();
			base.transform.SetPositionAndRotation(parkWorldPosition, Quaternion.identity);
			Rigidbody component = GetComponent<Rigidbody>();
			if (component != null)
			{
				if (!component.isKinematic)
				{
					component.linearVelocity = Vector3.zero;
					component.angularVelocity = Vector3.zero;
				}
				component.position = parkWorldPosition;
				component.rotation = Quaternion.identity;
				component.isKinematic = true;
			}
			RecaptureResetPoseAtCurrentWorldPose();
			NetworkPoseSnap.SnapIfPresent(base.gameObject);
		}

		public override bool TryPrimaryUseOwner(HandheldItemController holder)
		{
			if (holder == null || !holder.IsOwner || !IsHeldBy(holder.OwnerClientId, base.PickupHand))
			{
				return false;
			}
			if (!ownerPlacementValid)
			{
				holder.ShowOwnerFeedback("Aim at open, level ground for the crane.");
				return true;
			}
			PlaceCraneServerRpc(new NetworkObjectReference(holder.NetworkObject), ownerPlacementPoint, ownerPlacementYaw);
			return true;
		}

		public override string GetContextPromptOwner(HandheldItemController holder)
		{
			if (holder != null && IsHeldBy(holder.OwnerClientId, base.PickupHand))
			{
				if (!ownerPlacementValid)
				{
					return "LEFT CLICK  Place crane    RIGHT CLICK  Drop    Needs open, level ground";
				}
				return "LEFT CLICK  Place crane    RIGHT CLICK  Drop";
			}
			return base.GetContextPromptOwner(holder);
		}

		protected override void UpdateItemPresentation()
		{
			base.UpdateItemPresentation();
			HandheldItemController handheldItemController = FindLocalHolder();
			if (!(handheldItemController != null) || !IsHeldBy(handheldItemController.OwnerClientId, base.PickupHand))
			{
				ownerPlacementValid = false;
				SetGhostVisible(visible: false, valid: false, default);
				return;
			}
			PhysicsPlayerController component = handheldItemController.GetComponent<PhysicsPlayerController>();
			Camera camera = ((component != null) ? component.ViewCamera : null);
			if (camera == null || craneStock == null)
			{
				ownerPlacementValid = false;
				SetGhostVisible(visible: false, valid: false, default);
				return;
			}
			Transform transform = camera.transform;
			int layerMask = CrewRagdoll.ExcludeFrom(-1);
			if (!Physics.Raycast(transform.position, transform.forward, out var hitInfo, placeRange, layerMask, QueryTriggerInteraction.Ignore))
			{
				ownerPlacementValid = false;
				SetGhostVisible(visible: false, valid: false, default);
				return;
			}
			float y = transform.eulerAngles.y;
			Pose groundedPose = craneStock.GetGroundedPose(hitInfo.point, Quaternion.Euler(0f, y, 0f));
			bool valid = (ownerPlacementValid = hitInfo.rigidbody == null && hitInfo.normal.y >= maximumGroundNormalY && !IsPlacementBlocked(groundedPose));
			ownerPlacementPoint = hitInfo.point;
			ownerPlacementYaw = y;
			SetGhostVisible(visible: true, valid, groundedPose);
		}

		private bool IsPlacementBlocked(Pose pose)
		{
			EnsureCraneBounds();
			Vector3 center = pose.position + pose.rotation * craneLocalBounds.center + Vector3.up * 0.12f;
			Vector3 halfExtents = Vector3.Max(craneLocalBounds.extents * 0.92f, Vector3.one * 0.05f);
			int num = Physics.OverlapBoxNonAlloc(center, halfExtents, PlacementOverlaps, pose.rotation, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num; i++)
			{
				Collider collider = PlacementOverlaps[i];
				if (!(collider == null) && !collider.transform.IsChildOf(base.transform) && (!(craneStock != null) || !collider.transform.IsChildOf(craneStock.transform)) && (!(collider.attachedRigidbody == null) || (!(collider is TerrainCollider) && !(collider.bounds.max.y <= pose.position.y + 0.35f))))
				{
					return true;
				}
			}
			return false;
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void PlaceCraneServerRpc(NetworkObjectReference holderReference, Vector3 groundPoint, float yawDegrees, RpcParams rpcParams = default(RpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcParams rpcParams2 = rpcParams;
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Everyone
				};
				FastBufferWriter bufferWriter = __beginSendRpc(4009791323u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in holderReference, default(FastBufferWriter.ForNetworkSerializable));
				bufferWriter.WriteValueSafe(in groundPoint);
				bufferWriter.WriteValueSafe(in yawDegrees, default(FastBufferWriter.ForPrimitives));
				__endSendRpc(ref bufferWriter, 4009791323u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			ulong senderClientId = rpcParams.Receive.SenderClientId;
			if (!TryValidateHeldRequester(holderReference, senderClientId, out var holder, out var rejection))
			{
				SendUseResult(senderClientId, accepted: false, rejection);
				return;
			}
			if (craneStock == null)
			{
				SendUseResult(senderClientId, accepted: false, "The crane rig is missing from this site.");
				return;
			}
			PhysicsPlayerController component = holder.GetComponent<PhysicsPlayerController>();
			if (component == null || Vector3.Distance(component.ServerEyePosition, groundPoint) > placeRange + 3f)
			{
				SendUseResult(senderClientId, accepted: false, "Too far away to place the crane there.");
				return;
			}
			Pose groundedPose = craneStock.GetGroundedPose(groundPoint, Quaternion.Euler(0f, yawDegrees, 0f));
			if (IsPlacementBlocked(groundedPose))
			{
				SendUseResult(senderClientId, accepted: false, "Something is in the way of the crane.");
				return;
			}
			CampaignVanHub campaignVanHub = Object.FindFirstObjectByType<CampaignVanHub>();
			if (craneStock.IsMaterialized)
			{
				campaignVanHub?.NotifyCranePlacementChangedServer(craneStock, placed: false);
				craneStock.ResetStockServer();
			}
			if (!craneStock.MaterializeServer(groundedPose))
			{
				SendUseResult(senderClientId, accepted: false, "The crane could not stand there.");
				return;
			}
			campaignVanHub?.NotifyCranePlacementChangedServer(craneStock, placed: true);
			ReparkServer();
			SendUseResult(senderClientId, accepted: true, "Crane placed.");
		}

		private bool TryValidateHeldRequester(NetworkObjectReference holderReference, ulong sender, out HandheldItemController holder, out string rejection)
		{
			holder = null;
			rejection = "Invalid blueprint user";
			if (!holderReference.TryGet(out var networkObject) || networkObject == null || !networkObject.IsSpawned || networkObject.OwnerClientId != sender || !networkObject.TryGetComponent<HandheldItemController>(out holder) || !holder.IsSpawned || !IsHeldBy(sender, base.PickupHand) || holder.GetHeldItem(base.PickupHand) != this)
			{
				return false;
			}
			rejection = string.Empty;
			return true;
		}

		private HandheldItemController FindLocalHolder()
		{
			HandheldItemController[] array = Object.FindObjectsByType<HandheldItemController>(FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i] != null && array[i].IsOwner)
				{
					return array[i];
				}
			}
			return null;
		}

		private void SendUseResult(ulong clientId, bool accepted, string message)
		{
			if (!(base.NetworkManager == null) && base.NetworkManager.ConnectedClients.ContainsKey(clientId))
			{
				UseResultClientRpc(accepted, message, new ClientRpcParams
				{
					Send = new ClientRpcSendParams
					{
						TargetClientIds = new ulong[1] { clientId }
					}
				});
			}
		}

		[ClientRpc]
		private void UseResultClientRpc(bool accepted, string message, ClientRpcParams clientRpcParams = default(ClientRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendClientRpc(3963370581u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in accepted, default(FastBufferWriter.ForPrimitives));
				bool value = message != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(message);
				}
				__endSendClientRpc(ref bufferWriter, 3963370581u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				HandheldItemController handheldItemController = FindLocalHolder();
				if (handheldItemController != null && !string.IsNullOrWhiteSpace(message))
				{
					handheldItemController.GetComponent<TwoHandGrabController>()?.ShowInteractionFeedback(message, accepted ? 1.8f : 2.4f);
				}
			}
		}

		private void EnsureCraneBounds()
		{
			if (craneBoundsCaptured || craneStock == null)
			{
				return;
			}
			MeshFilter[] componentsInChildren = craneStock.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			bool flag = false;
			Bounds bounds = default;
			Transform transform = craneStock.transform;
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				Mesh mesh = ((componentsInChildren[i] != null) ? componentsInChildren[i].sharedMesh : null);
				if (mesh == null)
				{
					continue;
				}
				Bounds bounds2 = mesh.bounds;
				Matrix4x4 matrix4x = transform.worldToLocalMatrix * componentsInChildren[i].transform.localToWorldMatrix;
				for (int j = 0; j < 8; j++)
				{
					Vector3 vector = matrix4x.MultiplyPoint3x4(bounds2.center + new Vector3(((j & 1) == 0) ? (0f - bounds2.extents.x) : bounds2.extents.x, ((j & 2) == 0) ? (0f - bounds2.extents.y) : bounds2.extents.y, ((j & 4) == 0) ? (0f - bounds2.extents.z) : bounds2.extents.z));
					if (!flag)
					{
						bounds = new Bounds(vector, Vector3.zero);
						flag = true;
					}
					else
					{
						bounds.Encapsulate(vector);
					}
				}
			}
			craneLocalBounds = (flag ? bounds : new Bounds(Vector3.up * 2f, Vector3.one * 4f));
			craneBoundsCaptured = true;
		}

		private void SetGhostVisible(bool visible, bool valid, Pose pose)
		{
			if (!visible)
			{
				if (ghostRoot != null && ghostRoot.activeSelf)
				{
					ghostRoot.SetActive(value: false);
				}
			}
			else
			{
				if (ghostRoot == null && !TryBuildGhost())
				{
					return;
				}
				if (!ghostRoot.activeSelf)
				{
					ghostRoot.SetActive(value: true);
				}
				ghostRoot.transform.SetPositionAndRotation(pose.position, pose.rotation);
				if (ghostMaterial != null)
				{
					Material material = (valid ? validPreviewMaterialTemplate : invalidPreviewMaterialTemplate);
					if (material != null)
					{
						ghostMaterial.color = material.color;
					}
				}
			}
		}

		private bool TryBuildGhost()
		{
			if (craneStock == null)
			{
				return false;
			}
			Material material = validPreviewMaterialTemplate;
			if (material == null)
			{
				return false;
			}
			ghostMaterial = new Material(material);
			ghostRoot = new GameObject("Crane Placement Ghost");
			ghostRoot.hideFlags = HideFlags.DontSave;
			Transform transform = craneStock.transform;
			MeshFilter[] componentsInChildren = craneStock.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			List<MeshFilter> list = new List<MeshFilter>(componentsInChildren.Length);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				if (componentsInChildren[i] != null && componentsInChildren[i].sharedMesh != null)
				{
					list.Add(componentsInChildren[i]);
				}
			}
			for (int j = 0; j < list.Count; j++)
			{
				GameObject obj = new GameObject("Ghost Piece");
				obj.transform.SetParent(ghostRoot.transform, worldPositionStays: false);
				Matrix4x4 matrix4x = transform.worldToLocalMatrix * list[j].transform.localToWorldMatrix;
				obj.transform.localPosition = matrix4x.GetColumn(3);
				obj.transform.localRotation = matrix4x.rotation;
				obj.transform.localScale = matrix4x.lossyScale;
				obj.AddComponent<MeshFilter>().sharedMesh = list[j].sharedMesh;
				MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
				meshRenderer.sharedMaterial = ghostMaterial;
				meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
				meshRenderer.receiveShadows = false;
			}
			return true;
		}

		public override void OnDestroy()
		{
			if (ghostRoot != null)
			{
				Object.Destroy(ghostRoot);
			}
			if (ghostMaterial != null)
			{
				Object.Destroy(ghostMaterial);
			}
			base.OnDestroy();
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(4009791323u, __rpc_handler_4009791323, "PlaceCraneServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(3963370581u, __rpc_handler_3963370581, "UseResultClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_4009791323(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				reader.ReadValueSafe(out Vector3 value2);
				reader.ReadValueSafe(out float value3, default(FastBufferWriter.ForPrimitives));
				RpcParams ext = rpcParams.Ext;
				((CraneBlueprintItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CraneBlueprintItem)target).PlaceCraneServerRpc(value, value2, value3, ext);
				((CraneBlueprintItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3963370581(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out bool value, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
				string s = null;
				if (value2)
				{
					reader.ReadValueSafe(out s, false);
				}
				ClientRpcParams client = rpcParams.Client;
				((CraneBlueprintItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((CraneBlueprintItem)target).UseResultClientRpc(value, s, client);
				((CraneBlueprintItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "CraneBlueprintItem";
		}
	}
}
