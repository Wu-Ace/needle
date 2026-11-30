using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(SuperGlueBond))]
	public sealed class SuperGlueItem : HandheldItem
	{
		private struct SideCandidate
		{
			public NetworkObject TargetObject;

			public GrabbableBody Body;

			public int PointIndex;

			public Vector3 Point;

			public Vector3 Normal;

			public float Score;

			public bool Valid
			{
				get
				{
					if (TargetObject != null && Body != null)
					{
						return PointIndex >= 0;
					}
					return false;
				}
			}
		}

		[Header("Super glue references")]
		[SerializeField]
		private SuperGlueBond bond;

		[Tooltip("Optional authored owner-only placement disc. A cosmetic cylinder is created when empty.")]
		[SerializeField]
		private Renderer previewRenderer;

		[SerializeField]
		private Material validPreviewMaterialTemplate;

		[SerializeField]
		private Material invalidPreviewMaterialTemplate;

		[Header("Coating targeting")]
		[SerializeField]
		[Min(0.5f)]
		private float maximumCoatDistance = 5.2f;

		[SerializeField]
		[Min(0.05f)]
		private float pointAimRadius = 0.5f;

		[SerializeField]
		[Min(0.01f)]
		private float aimAssistRadius = 0.22f;

		[SerializeField]
		[Min(0f)]
		private float serverAimTolerance = 0.22f;

		[SerializeField]
		[Min(0.01f)]
		private float surfaceVisibilityTolerance = 0.14f;

		[SerializeField]
		[Min(0f)]
		private float deployedSurfaceOffset = 0.075f;

		[SerializeField]
		private LayerMask interactionLayers = -1;

		[Header("Owner preview")]
		[SerializeField]
		[Min(0.05f)]
		private float previewDiameter = 0.32f;

		[SerializeField]
		[Min(0.002f)]
		private float previewThickness = 0.018f;

		[SerializeField]
		[Min(0f)]
		private float previewSurfaceLift = 0.014f;

		[SerializeField]
		private Color validPreviewColor = new Color(0.48f, 1f, 0.24f, 0.54f);

		[SerializeField]
		private Color invalidPreviewColor = new Color(0.94f, 0.14f, 0.1f, 0.46f);

		private readonly HashSet<int> visitedBodies = new HashSet<int>();

		private SideCandidate ownerCandidate;

		private Vector3 ownerFallbackPoint;

		private Vector3 ownerFallbackNormal;

		private bool ownerHasFallback;

		private Material runtimeValidPreviewMaterial;

		private Material runtimeInvalidPreviewMaterial;

		private GameObject runtimePreviewObject;

		private bool resettingFromBond;

		public SuperGlueBond Bond => bond;

		public bool IsConsumed => base.IsDeployed;

		public float MaximumCoatDistance => maximumCoatDistance;

		public override bool IsDropLockedForOwner
		{
			get
			{
				if (bond != null)
				{
					return bond.HasCoatedSurface;
				}
				return false;
			}
		}

		protected override void Reset()
		{
			base.Reset();
			bond = GetComponent<SuperGlueBond>();
		}

		protected override void Awake()
		{
			base.Awake();
			EnsureGlueReferences();
			SetPreview(visible: false, valid: false, default, default);
		}

		protected override void OnValidate()
		{
			base.OnValidate();
			EnsureGlueReferences();
			maximumCoatDistance = Mathf.Max(0.5f, maximumCoatDistance);
			pointAimRadius = Mathf.Max(0.05f, pointAimRadius);
			aimAssistRadius = Mathf.Max(0.01f, aimAssistRadius);
			serverAimTolerance = Mathf.Max(0f, serverAimTolerance);
			surfaceVisibilityTolerance = Mathf.Max(0.01f, surfaceVisibilityTolerance);
			deployedSurfaceOffset = Mathf.Max(0f, deployedSurfaceOffset);
			previewDiameter = Mathf.Max(0.05f, previewDiameter);
			previewThickness = Mathf.Max(0.002f, previewThickness);
			previewSurfaceLift = Mathf.Max(0f, previewSurfaceLift);
		}

		public override void OnDestroy()
		{
			if (runtimeValidPreviewMaterial != null)
			{
				UnityEngine.Object.Destroy(runtimeValidPreviewMaterial);
			}
			if (runtimeInvalidPreviewMaterial != null)
			{
				UnityEngine.Object.Destroy(runtimeInvalidPreviewMaterial);
			}
			if (runtimePreviewObject != null)
			{
				UnityEngine.Object.Destroy(runtimePreviewObject);
			}
			base.OnDestroy();
		}

		public void ConfigureReferences(SuperGlueBond configuredBond, Renderer configuredPreviewRenderer, Material configuredValidPreviewMaterial, Material configuredInvalidPreviewMaterial)
		{
			bond = configuredBond;
			previewRenderer = configuredPreviewRenderer;
			validPreviewMaterialTemplate = configuredValidPreviewMaterial;
			invalidPreviewMaterialTemplate = configuredInvalidPreviewMaterial;
		}

		public override bool TryPrimaryUseOwner(HandheldItemController holder)
		{
			if (holder == null || !holder.IsOwner || !IsHeldBy(holder.OwnerClientId, base.PickupHand))
			{
				return false;
			}
			if (!ownerCandidate.Valid)
			{
				ShowFeedback(holder, "Aim at a visible point on the side of a movable block", accepted: false);
				return true;
			}
			RequestCoatServerRpc(new NetworkObjectReference(holder.NetworkObject), new NetworkObjectReference(ownerCandidate.TargetObject), ownerCandidate.PointIndex);
			return true;
		}

		public override string GetContextPromptOwner(HandheldItemController holder)
		{
			if (holder != null && IsHeldBy(holder.OwnerClientId, base.PickupHand))
			{
				return "LEFT CLICK  Glue point    RIGHT CLICK  Drop";
			}
			if (!IsConsumed)
			{
				return base.GetContextPromptOwner(holder);
			}
			return "Glued until reset";
		}

		protected override void OnForcedCleanupServer()
		{
			EnsureGlueReferences();
			bond?.ResetBondServer();
			ownerCandidate = default;
			ownerHasFallback = false;
		}

		protected override bool CanVoluntarilyDropServer(HandheldItemController holder, out string rejection)
		{
			if (bond != null && bond.HasCoatedSurface)
			{
				rejection = "Applied super glue remains until the level is reset";
				return false;
			}
			rejection = string.Empty;
			return true;
		}

		protected override void OnServerFixedUpdate()
		{
			if (base.IsDeployed && (bond == null || !bond.ServerTick()))
			{
				HandleBondEndpointInvalidatedServer();
			}
		}

		protected override void UpdateItemPresentation()
		{
			bool isDeployed = base.IsDeployed;
			if (base.VisualRoot != null && base.VisualRoot.gameObject.activeSelf == isDeployed)
			{
				base.VisualRoot.gameObject.SetActive(!isDeployed);
			}
			if (base.PickupCollider != null)
			{
				base.PickupCollider.enabled = base.IsWorldPickup;
			}
			if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
			{
				return;
			}
			HandheldItemController handheldItemController = FindLocalHolder();
			if (!(handheldItemController != null) || !IsHeldBy(handheldItemController.OwnerClientId, base.PickupHand))
			{
				ownerCandidate = default;
				ownerHasFallback = false;
				SetPreview(visible: false, valid: false, default, default);
				return;
			}
			ownerCandidate = FindOwnerCandidate(handheldItemController);
			ownerHasFallback = TryGetOwnerFallback(handheldItemController, out ownerFallbackPoint, out ownerFallbackNormal);
			if (ownerCandidate.Valid)
			{
				SetFacePreview(ownerCandidate.Body, ownerCandidate.PointIndex);
			}
			else
			{
				SetPreview(ownerHasFallback, valid: false, ownerFallbackPoint, ownerFallbackNormal);
			}
		}

		internal void HandleBondEndpointInvalidatedServer()
		{
			if (!base.IsServer || !base.IsSpawned || resettingFromBond)
			{
				return;
			}
			resettingFromBond = true;
			try
			{
				bond?.ClearConsumedBondServer();
				ownerCandidate = default;
				ownerHasFallback = false;
			}
			finally
			{
				resettingFromBond = false;
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestCoatServerRpc(NetworkObjectReference holderReference, NetworkObjectReference targetReference, int pointIndex, RpcParams rpcParams = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(250727802u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in holderReference, default(FastBufferWriter.ForNetworkSerializable));
				bufferWriter.WriteValueSafe(in targetReference, default(FastBufferWriter.ForNetworkSerializable));
				BytePacker.WriteValueBitPacked(bufferWriter, pointIndex);
				__endSendRpc(ref bufferWriter, 250727802u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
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
			if (!TryValidateSideTargetServer(holder, targetReference, pointIndex, out var targetObject, out var targetBody, out var point, out var normal, out rejection))
			{
				SendUseResult(senderClientId, accepted: false, rejection);
				return;
			}
			EnsureGlueReferences();
			if (bond == null || !bond.BeginCoatingServer(targetObject, targetBody, pointIndex))
			{
				SendUseResult(senderClientId, accepted: false, "Could not apply glue to that point");
				return;
			}
			Quaternion rotation = Quaternion.FromToRotation(Vector3.up, normal.normalized);
			CompleteDeploymentServer(new Pose(point + normal.normalized * deployedSurfaceOffset, rotation));
			if (base.PickupCollider != null)
			{
				base.PickupCollider.enabled = false;
			}
			SendUseResult(senderClientId, accepted: true, "Glue used up - align another object with the green patch");
		}

		private bool TryValidateHeldRequester(NetworkObjectReference holderReference, ulong sender, out HandheldItemController holder, out string rejection)
		{
			holder = null;
			rejection = "Invalid super glue user";
			if (!holderReference.TryGet(out var networkObject) || networkObject == null || !networkObject.IsSpawned || networkObject.OwnerClientId != sender || !networkObject.TryGetComponent<HandheldItemController>(out holder) || !holder.IsSpawned || !IsHeldBy(sender, base.PickupHand) || holder.GetHeldItem(base.PickupHand) != this)
			{
				return false;
			}
			TwoHandGrabController component = holder.GetComponent<TwoHandGrabController>();
			if (base.PrimaryUseHand == base.PickupHand || component == null || !component.IsServerHandFree(base.PrimaryUseHand))
			{
				rejection = "Free your " + base.PrimaryUseHand.ToString().ToLowerInvariant() + " hand to use super glue";
				return false;
			}
			rejection = string.Empty;
			return true;
		}

		private bool TryValidateSideTargetServer(HandheldItemController holder, NetworkObjectReference targetReference, int pointIndex, out NetworkObject targetObject, out GrabbableBody targetBody, out Vector3 point, out Vector3 normal, out string rejection)
		{
			targetObject = null;
			targetBody = null;
			point = default;
			normal = default;
			rejection = "Aim at a visible point on the side of a movable block";
			if (!targetReference.TryGet(out targetObject) || targetObject == null || !targetObject.IsSpawned || !targetObject.TryGetComponent<GrabbableBody>(out targetBody) || targetBody.Body == null || targetBody.Body.isKinematic || pointIndex < 0 || pointIndex >= targetBody.PointCount)
			{
				return false;
			}
			if (SuperGlueBond.IsProtectedRepairBody(targetBody, forceRefresh: true))
			{
				rejection = "The designated repair module cannot be glued";
				return false;
			}
			GrabPointSet component = targetBody.GetComponent<GrabPointSet>();
			if (component == null)
			{
				rejection = "Super glue needs an authored grab surface";
				return false;
			}
			if (!SuperGlueSurfaceRules.TryGetSideFaceGeometry(targetBody, pointIndex, out var geometry) || !holder.TryGetViewPose(authoritativeServerPose: true, out var pose))
			{
				return false;
			}
			RaycastHit[] array = Physics.RaycastAll(pose.position, pose.rotation * Vector3.forward, maximumCoatDistance + 0.75f, interactionLayers, QueryTriggerInteraction.Ignore);
			Array.Sort(array, (RaycastHit left, RaycastHit right) => left.distance.CompareTo(right.distance));
			RaycastHit raycastHit = default;
			bool flag = false;
			for (int num = 0; num < array.Length; num++)
			{
				Transform transform = array[num].transform;
				if (!(transform == null) && !transform.IsChildOf(holder.transform) && !(transform == base.transform) && !transform.IsChildOf(base.transform))
				{
					raycastHit = array[num];
					flag = true;
					break;
				}
			}
			if (((flag && raycastHit.collider != null) ? raycastHit.collider.GetComponentInParent<GrabbableBody>() : null) != targetBody || !SuperGlueSurfaceRules.TryGetSideFaceCenterPointIndex(targetBody, raycastHit.normal, out var pointIndex2) || component.GetFace(pointIndex2) != component.GetFace(pointIndex))
			{
				rejection = "Look directly at the side you want to coat";
				return false;
			}
			point = geometry.Center;
			normal = geometry.Normal;
			rejection = string.Empty;
			return true;
		}

		private SideCandidate FindOwnerCandidate(HandheldItemController holder)
		{
			if (!holder.TryGetViewPose(authoritativeServerPose: false, out var pose))
			{
				return default;
			}
			RaycastHit[] array = Physics.RaycastAll(new Ray(pose.position, pose.rotation * Vector3.forward), maximumCoatDistance, interactionLayers, QueryTriggerInteraction.Ignore);
			Array.Sort(array, (RaycastHit left, RaycastHit right) => left.distance.CompareTo(right.distance));
			for (int num = 0; num < array.Length; num++)
			{
				Transform transform = array[num].transform;
				if (!(transform == null) && !transform.IsChildOf(holder.transform) && !(transform == base.transform) && !transform.IsChildOf(base.transform))
				{
					GrabbableBody grabbableBody = ((array[num].collider != null) ? array[num].collider.GetComponentInParent<GrabbableBody>() : null);
					if (!IsAimableDynamicBody(grabbableBody) || SuperGlueBond.IsProtectedRepairBody(grabbableBody))
					{
						return default;
					}
					NetworkObject component = grabbableBody.GetComponent<NetworkObject>();
					GrabPointSet component2 = grabbableBody.GetComponent<GrabPointSet>();
					if (component == null || !component.IsSpawned || component2 == null || !SuperGlueSurfaceRules.TryGetSideFaceCenterPointIndex(grabbableBody, array[num].normal, out var pointIndex) || !SuperGlueSurfaceRules.TryGetSideFaceGeometry(grabbableBody, pointIndex, out var geometry))
					{
						return default;
					}
					return new SideCandidate
					{
						TargetObject = component,
						Body = grabbableBody,
						PointIndex = pointIndex,
						Point = geometry.Center,
						Normal = geometry.Normal,
						Score = array[num].distance
					};
				}
			}
			return default;
		}

		private bool TryGetOwnerFallback(HandheldItemController holder, out Vector3 point, out Vector3 normal)
		{
			point = default;
			normal = Vector3.up;
			if (!holder.TryGetViewPose(authoritativeServerPose: false, out var pose))
			{
				return false;
			}
			RaycastHit[] array = Physics.RaycastAll(pose.position, pose.rotation * Vector3.forward, maximumCoatDistance, interactionLayers, QueryTriggerInteraction.Ignore);
			Array.Sort(array, (RaycastHit left, RaycastHit right) => left.distance.CompareTo(right.distance));
			for (int num = 0; num < array.Length; num++)
			{
				if (!(array[num].collider == null) && !array[num].transform.IsChildOf(holder.transform))
				{
					point = array[num].point;
					normal = array[num].normal;
					if (SuperGlueSurfaceRules.IsFinite(point))
					{
						return SuperGlueSurfaceRules.TryNormalize(normal, out normal);
					}
					return false;
				}
			}
			return false;
		}

		private void SetPreview(bool visible, bool valid, Vector3 point, Vector3 normal)
		{
			if (!visible)
			{
				if (previewRenderer != null)
				{
					previewRenderer.gameObject.SetActive(value: false);
				}
				return;
			}
			EnsurePreviewObject();
			if (!(previewRenderer == null) && SuperGlueSurfaceRules.TryNormalize(normal, out normal))
			{
				previewRenderer.gameObject.SetActive(value: true);
				Vector3 upwards = ((Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.96f) ? Vector3.forward : Vector3.up);
				previewRenderer.transform.SetPositionAndRotation(point + normal * previewSurfaceLift, Quaternion.LookRotation(normal, upwards));
				previewRenderer.transform.localScale = new Vector3(previewDiameter, previewDiameter, 1f);
				previewRenderer.sharedMaterial = (valid ? runtimeValidPreviewMaterial : runtimeInvalidPreviewMaterial);
				previewRenderer.shadowCastingMode = ShadowCastingMode.Off;
				previewRenderer.receiveShadows = false;
			}
		}

		private void SetFacePreview(GrabbableBody body, int pointIndex)
		{
			EnsurePreviewObject();
			if (previewRenderer == null || !SuperGlueSurfaceRules.TryGetSideFaceGeometry(body, pointIndex, out var geometry))
			{
				SetPreview(visible: false, valid: false, default, default);
				return;
			}
			previewRenderer.gameObject.SetActive(value: true);
			previewRenderer.transform.SetPositionAndRotation(geometry.Center + geometry.Normal * previewSurfaceLift, Quaternion.LookRotation(geometry.Normal, geometry.AxisV));
			previewRenderer.transform.localScale = new Vector3(geometry.HalfWidth * 2f, geometry.HalfHeight * 2f, 1f);
			previewRenderer.sharedMaterial = runtimeValidPreviewMaterial;
			previewRenderer.shadowCastingMode = ShadowCastingMode.Off;
			previewRenderer.receiveShadows = false;
		}

		private void EnsurePreviewObject()
		{
			if (runtimePreviewObject == null)
			{
				if (previewRenderer != null)
				{
					previewRenderer.gameObject.SetActive(value: false);
				}
				runtimePreviewObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
				runtimePreviewObject.name = "Super Glue Placement Preview";
				runtimePreviewObject.transform.SetParent(base.transform, worldPositionStays: false);
				Collider component = runtimePreviewObject.GetComponent<Collider>();
				if (component != null)
				{
					UnityEngine.Object.Destroy(component);
				}
				previewRenderer = runtimePreviewObject.GetComponent<Renderer>();
			}
			if (runtimeValidPreviewMaterial == null)
			{
				runtimeValidPreviewMaterial = CreateRuntimeMaterial(validPreviewMaterialTemplate, validPreviewColor, "Valid preview");
			}
			if (runtimeInvalidPreviewMaterial == null)
			{
				runtimeInvalidPreviewMaterial = CreateRuntimeMaterial(invalidPreviewMaterialTemplate, invalidPreviewColor, "Invalid preview");
			}
		}

		private Material CreateRuntimeMaterial(Material template, Color color, string suffix)
		{
			Material material = ((template != null) ? new Material(template) : null);
			if (material == null)
			{
				Shader shader = Shader.Find("Needle in a Haystack/Handheld Preview Unlit");
				if (shader == null)
				{
					shader = Shader.Find("Universal Render Pipeline/Unlit");
				}
				if (shader != null)
				{
					material = new Material(shader);
				}
			}
			if (material == null)
			{
				return null;
			}
			material.name = "Runtime Super Glue " + suffix;
			material.color = color;
			if (material.HasProperty("_BaseColor"))
			{
				material.SetColor("_BaseColor", color);
			}
			if (material.HasProperty("_Color"))
			{
				material.SetColor("_Color", color);
			}
			return material;
		}

		private HandheldItemController FindLocalHolder()
		{
			HandheldItemController[] array = UnityEngine.Object.FindObjectsByType<HandheldItemController>(FindObjectsSortMode.None);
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(1558315668u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in accepted, default(FastBufferWriter.ForPrimitives));
				bool value = message != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(message);
				}
				__endSendClientRpc(ref bufferWriter, 1558315668u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				HandheldItemController handheldItemController = FindLocalHolder();
				if (handheldItemController != null && !string.IsNullOrWhiteSpace(message))
				{
					ShowFeedback(handheldItemController, message, accepted);
				}
			}
		}

		private static void ShowFeedback(HandheldItemController holder, string message, bool accepted)
		{
			holder?.GetComponent<TwoHandGrabController>()?.ShowInteractionFeedback(message, accepted ? 1.8f : 2.4f);
		}

		private void EnsureGlueReferences()
		{
			if (bond == null)
			{
				bond = GetComponent<SuperGlueBond>();
			}
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(250727802u, __rpc_handler_250727802, "RequestCoatServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(1558315668u, __rpc_handler_1558315668, "UseResultClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_250727802(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				reader.ReadValueSafe(out NetworkObjectReference value2, default(FastBufferWriter.ForNetworkSerializable));
				ByteUnpacker.ReadValueBitPacked(reader, out int value3);
				RpcParams ext = rpcParams.Ext;
				((SuperGlueItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((SuperGlueItem)target).RequestCoatServerRpc(value, value2, value3, ext);
				((SuperGlueItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1558315668(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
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
				((SuperGlueItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((SuperGlueItem)target).UseResultClientRpc(value, s, client);
				((SuperGlueItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "SuperGlueItem";
		}
	}
}
