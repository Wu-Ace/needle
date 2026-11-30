using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class RatchetStrapTool : HandheldItem
	{
		internal struct ReplicatedRatchetState : INetworkSerializable, IEquatable<ReplicatedRatchetState>
		{
			public RatchetStrapPhase Phase;

			public Vector3 FloorAnchor;

			public Vector3 FloorNormal;

			public NetworkObjectReference TargetObject;

			public int TargetPointIndex;

			public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
			{
				serializer.SerializeValue(ref Phase, default(FastBufferWriter.ForEnums));
				serializer.SerializeValue(ref FloorAnchor);
				serializer.SerializeValue(ref FloorNormal);
				serializer.SerializeValue(ref TargetObject, default(FastBufferWriter.ForNetworkSerializable));
				serializer.SerializeValue(ref TargetPointIndex, default(FastBufferWriter.ForPrimitives));
			}

			public bool Equals(ReplicatedRatchetState other)
			{
				if (Phase == other.Phase && FloorAnchor == other.FloorAnchor && FloorNormal == other.FloorNormal && TargetObject.Equals(other.TargetObject))
				{
					return TargetPointIndex == other.TargetPointIndex;
				}
				return false;
			}

			public override bool Equals(object obj)
			{
				if (obj is ReplicatedRatchetState other)
				{
					return Equals(other);
				}
				return false;
			}

			public override int GetHashCode()
			{
				return ((((((((int)Phase * 397) ^ FloorAnchor.GetHashCode()) * 397) ^ FloorNormal.GetHashCode()) * 397) ^ TargetObject.GetHashCode()) * 397) ^ TargetPointIndex;
			}
		}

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

		[Header("Ratchet references")]
		[SerializeField]
		private Transform cableOrigin;

		[SerializeField]
		private LineRenderer cableLine;

		[SerializeField]
		private Material previewMaterialTemplate;

		[SerializeField]
		private Material invalidPreviewMaterialTemplate;

		[SerializeField]
		private Material cableMaterialTemplate;

		[Header("Placement")]
		[SerializeField]
		[Min(0.5f)]
		private float maximumFloorDistance = 7.5f;

		[SerializeField]
		[Min(0.5f)]
		private float maximumSideTargetDistance = 6.5f;

		[SerializeField]
		[Min(0.5f)]
		private float maximumCableLength = 10f;

		[SerializeField]
		[Min(0.05f)]
		private float sidePointAimRadius = 0.52f;

		[SerializeField]
		[Min(0.01f)]
		private float sideAimAssistRadius = 0.22f;

		[SerializeField]
		[Min(0.01f)]
		private float surfaceVisibilityTolerance = 0.14f;

		[SerializeField]
		[Min(0.05f)]
		private float floorPointTolerance = 0.34f;

		[SerializeField]
		private LayerMask interactionLayers = -1;

		[Header("Constraint")]
		[SerializeField]
		[Min(1f)]
		private float constraintSpring = 1450f;

		[SerializeField]
		[Min(0f)]
		private float constraintDamper = 135f;

		[SerializeField]
		[Range(0f, 0.15f)]
		private float tighteningFraction = 0.035f;

		[SerializeField]
		[Min(0.02f)]
		private float minimumConstraintLength = 0.18f;

		[SerializeField]
		[Min(0.001f)]
		private float constraintTolerance = 0.012f;

		[SerializeField]
		[Min(0f)]
		private float parkedSurfaceOffset = 0.075f;

		[Tooltip("Small clearance added after collider support is solved so the parked winch rests on, rather than intersects, the floor plane.")]
		[SerializeField]
		[Min(0.001f)]
		private float surfaceRestEpsilon = 0.006f;

		[Header("Preview")]
		[SerializeField]
		[Min(0.1f)]
		private float floorMarkerDiameter = 0.54f;

		[SerializeField]
		[Min(0.05f)]
		private float sideMarkerDiameter = 0.21f;

		[SerializeField]
		[Min(0.005f)]
		private float markerSurfaceLift = 0.014f;

		[SerializeField]
		[Min(0.01f)]
		private float previewCableWidth = 0.105f;

		[SerializeField]
		[Min(0.01f)]
		private float committedCableWidth = 0.09f;

		[SerializeField]
		private Color validMarkerColor = new Color(0.94f, 0.92f, 0.72f, 0.28f);

		[SerializeField]
		private Color invalidColor = new Color(0.9f, 0.16f, 0.12f, 0.42f);

		[SerializeField]
		private Color previewCableColor = new Color(0.035f, 0.028f, 0.025f, 0.65f);

		[SerializeField]
		private Color committedCableColor = new Color(0.025f, 0.02f, 0.018f, 0.96f);

		private const float CableClearanceRadius = 0.03f;

		private const float CableClearanceFloorLift = 0.06f;

		private const float CableClearanceEndMargin = 0.09f;

		private readonly NetworkVariable<ReplicatedRatchetState> replicatedRatchet = new NetworkVariable<ReplicatedRatchetState>(new ReplicatedRatchetState
		{
			Phase = RatchetStrapPhase.Ready,
			FloorNormal = Vector3.up,
			TargetPointIndex = -1
		});

		private readonly HashSet<int> visitedBodies = new HashSet<int>();

		private SpringJoint serverConstraint;

		private GrabbableBody serverTargetBody;

		private int serverTargetPointIndex = -1;

		private GameObject floorMarker;

		private GameObject sideMarker;

		private Material runtimeValidMaterial;

		private Material runtimeInvalidMaterial;

		private Material runtimeCableMaterial;

		private SideCandidate ownerSideCandidate;

		private Vector3 ownerFloorPoint;

		private Vector3 ownerFloorNormal;

		private bool ownerFloorValid;

		private Vector3 ownerPreviewEnd;

		private bool ownerCableBlocked;

		private bool subscribedToTargetReset;

		private bool cleaningUp;

		public RatchetStrapPhase Phase => replicatedRatchet.Value.Phase;

		public int AttachedEndpointCount
		{
			get
			{
				if (Phase != RatchetStrapPhase.Deployed)
				{
					if (Phase != RatchetStrapPhase.FloorAnchorPlaced)
					{
						return 0;
					}
					return 1;
				}
				return 2;
			}
		}

		public bool HasFirstEndpoint => AttachedEndpointCount >= 1;

		public bool IsFullyAttached => AttachedEndpointCount == 2;

		public bool DropLocked
		{
			get
			{
				if (base.IsHeld)
				{
					return Phase == RatchetStrapPhase.FloorAnchorPlaced;
				}
				return false;
			}
		}

		public override bool IsDropLockedForOwner => DropLocked;

		protected override void Reset()
		{
			base.Reset();
			cableLine = GetComponentInChildren<LineRenderer>(includeInactive: true);
		}

		protected override void Awake()
		{
			base.Awake();
			EnsureRatchetReferences();
		}

		protected override void OnValidate()
		{
			base.OnValidate();
			maximumFloorDistance = Mathf.Max(0.5f, maximumFloorDistance);
			maximumSideTargetDistance = Mathf.Max(0.5f, maximumSideTargetDistance);
			maximumCableLength = Mathf.Max(0.5f, maximumCableLength);
			sidePointAimRadius = Mathf.Max(0.05f, sidePointAimRadius);
			sideAimAssistRadius = Mathf.Max(0.01f, sideAimAssistRadius);
			surfaceVisibilityTolerance = Mathf.Max(0.01f, surfaceVisibilityTolerance);
			floorPointTolerance = Mathf.Max(0.05f, floorPointTolerance);
			constraintSpring = Mathf.Max(1f, constraintSpring);
			constraintDamper = Mathf.Max(0f, constraintDamper);
			tighteningFraction = Mathf.Clamp(tighteningFraction, 0f, 0.15f);
			minimumConstraintLength = Mathf.Max(0.02f, minimumConstraintLength);
			constraintTolerance = Mathf.Max(0.001f, constraintTolerance);
			parkedSurfaceOffset = Mathf.Max(0f, parkedSurfaceOffset);
			surfaceRestEpsilon = Mathf.Max(0.001f, surfaceRestEpsilon);
			floorMarkerDiameter = Mathf.Max(0.1f, floorMarkerDiameter);
			sideMarkerDiameter = Mathf.Max(0.05f, sideMarkerDiameter);
			markerSurfaceLift = Mathf.Max(0.005f, markerSurfaceLift);
			previewCableWidth = Mathf.Max(0.01f, previewCableWidth);
			committedCableWidth = Mathf.Max(0.01f, committedCableWidth);
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			NetworkVariable<ReplicatedRatchetState> networkVariable = replicatedRatchet;
			networkVariable.OnValueChanged = (NetworkVariable<ReplicatedRatchetState>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<ReplicatedRatchetState>.OnValueChangedDelegate(HandleRatchetStateChanged));
			if (base.IsServer && Phase == RatchetStrapPhase.Ready)
			{
				replicatedRatchet.Value = CreateReadyState();
			}
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<ReplicatedRatchetState> networkVariable = replicatedRatchet;
			networkVariable.OnValueChanged = (NetworkVariable<ReplicatedRatchetState>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<ReplicatedRatchetState>.OnValueChangedDelegate(HandleRatchetStateChanged));
			base.OnNetworkDespawn();
		}

		public override void OnDestroy()
		{
			DestroyPreviewObjects();
			base.OnDestroy();
		}

		public override bool TryPrimaryUseOwner(HandheldItemController holder)
		{
			if (holder == null || !holder.IsOwner || !IsHeldBy(holder.OwnerClientId, base.PickupHand))
			{
				return false;
			}
			if (Phase == RatchetStrapPhase.Ready)
			{
				if (!ownerFloorValid)
				{
					holder.ShowOwnerFeedback("Aim at clear floor to place the ratchet anchor");
					return true;
				}
				RequestFloorAnchorServerRpc(new NetworkObjectReference(holder.NetworkObject), ownerFloorPoint);
				return true;
			}
			if (Phase == RatchetStrapPhase.FloorAnchorPlaced)
			{
				if (!ownerSideCandidate.Valid)
				{
					holder.ShowOwnerFeedback(ownerCableBlocked ? "The strap cannot pass through other objects" : "Aim at a visible point on the side of a block");
					return true;
				}
				RequestSideAttachmentServerRpc(new NetworkObjectReference(holder.NetworkObject), new NetworkObjectReference(ownerSideCandidate.TargetObject), ownerSideCandidate.PointIndex);
				return true;
			}
			holder.ShowOwnerFeedback("This ratchet strap is already deployed");
			return true;
		}

		public override bool TryInteractOwner(HandheldItemController holder)
		{
			if (holder == null || !holder.IsOwner)
			{
				return false;
			}
			if (IsHeldBy(holder.OwnerClientId, base.PickupHand) && Phase == RatchetStrapPhase.FloorAnchorPlaced)
			{
				RequestResetServerRpc(new NetworkObjectReference(holder.NetworkObject), deployedReset: false);
				return true;
			}
			if (base.IsDeployed && Phase == RatchetStrapPhase.Deployed)
			{
				RequestResetServerRpc(new NetworkObjectReference(holder.NetworkObject), deployedReset: true);
				return true;
			}
			return false;
		}

		public override string GetContextPromptOwner(HandheldItemController holder)
		{
			if (IsHeldBy((holder != null) ? holder.OwnerClientId : ulong.MaxValue, base.PickupHand))
			{
				if (Phase != RatchetStrapPhase.FloorAnchorPlaced)
				{
					return "LEFT CLICK  Place anchor    RIGHT CLICK  Drop";
				}
				return "LEFT CLICK  Attach    E  Reset";
			}
			if (!base.IsDeployed)
			{
				return base.GetContextPromptOwner(holder);
			}
			return "E  Reset strap";
		}

		protected override bool CanVoluntarilyDropServer(HandheldItemController holder, out string rejection)
		{
			if (Phase == RatchetStrapPhase.FloorAnchorPlaced)
			{
				rejection = "Anchor placed - attach the cable or press E to reset it";
				return false;
			}
			rejection = string.Empty;
			return true;
		}

		protected override void OnPickedUpServer(HandheldItemController holder, HandSide hand)
		{
			if (Phase != RatchetStrapPhase.Ready)
			{
				CleanupStrapServer();
				replicatedRatchet.Value = CreateReadyState();
			}
		}

		protected override void OnReleasedServer(HandheldItemController holder, bool forced)
		{
			if (Phase == RatchetStrapPhase.FloorAnchorPlaced)
			{
				CleanupStrapServer();
				if (base.IsSpawned)
				{
					replicatedRatchet.Value = CreateReadyState();
				}
			}
		}

		protected override void OnForcedCleanupServer()
		{
			CleanupStrapServer();
			if (base.IsSpawned && base.IsServer)
			{
				replicatedRatchet.Value = CreateReadyState();
			}
		}

		protected override void OnServerFixedUpdate()
		{
			if (Phase != RatchetStrapPhase.Deployed)
			{
				return;
			}
			if (EnsureServerTarget() && !(serverTargetBody == null))
			{
				NetworkObject component = serverTargetBody.GetComponent<NetworkObject>();
				if ((object)component != null && component.IsSpawned)
				{
					return;
				}
			}
			ReturnDeployedToWorldServer();
		}

		protected override void UpdateItemPresentation()
		{
			if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
			{
				return;
			}
			EnsurePreviewObjects();
			ReplicatedRatchetState value = replicatedRatchet.Value;
			HandheldItemController handheldItemController = FindLocalHolder();
			bool flag = handheldItemController != null && IsHeldBy(handheldItemController.OwnerClientId, base.PickupHand);
			ownerFloorValid = false;
			ownerSideCandidate = default;
			ownerPreviewEnd = Vector3.zero;
			ownerCableBlocked = false;
			GrabbableBody grabbableBody;
			Vector3 point;
			Vector3 normal;
			if (flag && value.Phase == RatchetStrapPhase.Ready)
			{
				ownerFloorValid = TryFindOwnerFloor(handheldItemController, out ownerFloorPoint, out ownerFloorNormal);
				SetMarker(floorMarker, ownerFloorValid, ownerFloorPoint, ownerFloorNormal, floorMarkerDiameter);
				SetMarker(sideMarker, visible: false, default, default, sideMarkerDiameter);
				SetCable(visible: false, default, default, committed: false, valid: false);
			}
			else if (value.Phase == RatchetStrapPhase.FloorAnchorPlaced)
			{
				SetMarker(floorMarker, visible: true, value.FloorAnchor, SafeNormal(value.FloorNormal), floorMarkerDiameter * 0.72f);
				if (flag)
				{
					ownerSideCandidate = FindOwnerSideCandidate(handheldItemController, value.FloorAnchor);
					ownerPreviewEnd = (ownerSideCandidate.Valid ? ownerSideCandidate.Point : GetOwnerFallbackPoint(handheldItemController));
					SetMarker(sideMarker, ownerSideCandidate.Valid, ownerSideCandidate.Point, ownerSideCandidate.Normal, sideMarkerDiameter);
					SetCable(visible: true, value.FloorAnchor, ownerPreviewEnd, committed: false, ownerSideCandidate.Valid);
				}
				else
				{
					SetMarker(sideMarker, visible: false, default, default, sideMarkerDiameter);
					SetCable(visible: true, value.FloorAnchor, GetCableOriginWorld(), committed: false, valid: true);
				}
			}
			else if (value.Phase == RatchetStrapPhase.Deployed && TryResolveTarget(value, out grabbableBody, out point, out normal))
			{
				SetMarker(floorMarker, visible: false, default, default, floorMarkerDiameter);
				SetMarker(sideMarker, visible: false, default, default, sideMarkerDiameter);
				SetCable(visible: true, GetCableOriginWorld(), point, committed: true, valid: true);
			}
			else
			{
				SetMarker(floorMarker, visible: false, default, default, floorMarkerDiameter);
				SetMarker(sideMarker, visible: false, default, default, sideMarkerDiameter);
				SetCable(visible: false, default, default, committed: false, valid: false);
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestFloorAnchorServerRpc(NetworkObjectReference holderReference, Vector3 requestedPoint, RpcParams rpcParams = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(106237137u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in holderReference, default(FastBufferWriter.ForNetworkSerializable));
				bufferWriter.WriteValueSafe(in requestedPoint);
				__endSendRpc(ref bufferWriter, 106237137u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ulong senderClientId = rpcParams.Receive.SenderClientId;
				if (!TryValidateHeldRequester(holderReference, senderClientId, out var holder, out var rejection))
				{
					SendUseResult(senderClientId, accepted: false, rejection);
					return;
				}
				if (Phase != RatchetStrapPhase.Ready)
				{
					SendUseResult(senderClientId, accepted: false, "The floor anchor is already placed");
					return;
				}
				if (!holder.ValidateFloorRayServer(requestedPoint, maximumFloorDistance, floorPointTolerance, out var floorHit))
				{
					SendUseResult(senderClientId, accepted: false, "Floor anchor blocked or out of reach");
					return;
				}
				replicatedRatchet.Value = new ReplicatedRatchetState
				{
					Phase = RatchetStrapPhase.FloorAnchorPlaced,
					FloorAnchor = floorHit.point,
					FloorNormal = floorHit.normal.normalized,
					TargetPointIndex = -1
				};
				SendUseResult(senderClientId, accepted: true, "Anchor placed - attach the cable to a side point");
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestSideAttachmentServerRpc(NetworkObjectReference holderReference, NetworkObjectReference targetReference, int pointIndex, RpcParams rpcParams = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(4245810792u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in holderReference, default(FastBufferWriter.ForNetworkSerializable));
				bufferWriter.WriteValueSafe(in targetReference, default(FastBufferWriter.ForNetworkSerializable));
				BytePacker.WriteValueBitPacked(bufferWriter, pointIndex);
				__endSendRpc(ref bufferWriter, 4245810792u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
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
			ReplicatedRatchetState value = replicatedRatchet.Value;
			if (value.Phase != RatchetStrapPhase.FloorAnchorPlaced)
			{
				SendUseResult(senderClientId, accepted: false, "Place the floor anchor first");
				return;
			}
			if (!TryValidateSideTargetServer(holder, value.FloorAnchor, targetReference, pointIndex, out var targetObject, out var targetBody, out var point, out rejection))
			{
				SendUseResult(senderClientId, accepted: false, rejection);
				return;
			}
			if (!CreateConstraintServer(targetBody, pointIndex, value.FloorAnchor, point))
			{
				SendUseResult(senderClientId, accepted: false, "Could not tighten the strap on that object");
				return;
			}
			serverTargetBody = targetBody;
			serverTargetPointIndex = pointIndex;
			SubscribeTargetReset();
			value.Phase = RatchetStrapPhase.Deployed;
			value.TargetObject = new NetworkObjectReference(targetObject);
			value.TargetPointIndex = pointIndex;
			replicatedRatchet.Value = value;
			Vector3 vector = point - value.FloorAnchor;
			Vector3 vector2 = SafeNormal(value.FloorNormal);
			Vector3 vector3 = Vector3.ProjectOnPlane(vector, vector2);
			if (vector3.sqrMagnitude < 0.0001f)
			{
				vector3 = Vector3.ProjectOnPlane(Vector3.forward, vector2);
			}
			Quaternion quaternion = Quaternion.LookRotation(vector3.normalized, vector2);
			CompleteDeploymentServer(new Pose(CalculateParkedRootPosition(value.FloorAnchor, vector2, quaternion), quaternion));
			SendUseResult(senderClientId, accepted: true, "Ratchet strap tightened");
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestResetServerRpc(NetworkObjectReference requesterReference, bool deployedReset, RpcParams rpcParams = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(3760321413u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in requesterReference, default(FastBufferWriter.ForNetworkSerializable));
				bufferWriter.WriteValueSafe(in deployedReset, default(FastBufferWriter.ForPrimitives));
				__endSendRpc(ref bufferWriter, 3760321413u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			ulong senderClientId = rpcParams.Receive.SenderClientId;
			if (!requesterReference.TryGet(out var networkObject) || networkObject == null || networkObject.OwnerClientId != senderClientId || !networkObject.TryGetComponent<HandheldItemController>(out var component))
			{
				SendUseResult(senderClientId, accepted: false, "Invalid ratchet user");
			}
			else if (!deployedReset)
			{
				if (!IsHeldBy(senderClientId, base.PickupHand) || Phase != RatchetStrapPhase.FloorAnchorPlaced)
				{
					SendUseResult(senderClientId, accepted: false, "There is no pending anchor to reset");
					return;
				}
				CleanupStrapServer();
				replicatedRatchet.Value = CreateReadyState();
				SendUseResult(senderClientId, accepted: true, "Ratchet anchor reset - drop is unlocked");
			}
			else if (!base.IsDeployed || Phase != RatchetStrapPhase.Deployed || !component.ValidateWorldItemInteractServer(this, maximumSideTargetDistance))
			{
				SendUseResult(senderClientId, accepted: false, "Move closer to reset this ratchet strap");
			}
			else
			{
				ReturnDeployedToWorldServer();
				SendUseResult(senderClientId, accepted: true, "Ratchet strap reset");
			}
		}

		public void ResetStrapServer()
		{
			ResetItemServer();
		}

		private bool TryValidateHeldRequester(NetworkObjectReference holderReference, ulong sender, out HandheldItemController holder, out string rejection)
		{
			holder = null;
			rejection = "Invalid ratchet user";
			if (!holderReference.TryGet(out var networkObject) || networkObject == null || networkObject.OwnerClientId != sender || !networkObject.IsSpawned || !networkObject.TryGetComponent<HandheldItemController>(out holder) || !holder.IsSpawned || !IsHeldBy(sender, base.PickupHand) || holder.GetHeldItem(base.PickupHand) != this)
			{
				return false;
			}
			if (!holder.IsServerPrimaryUseHandFree(this))
			{
				rejection = "Free your " + base.PrimaryUseHand.ToString().ToLowerInvariant() + " hand to use the ratchet";
				return false;
			}
			rejection = string.Empty;
			return true;
		}

		private bool TryValidateSideTargetServer(HandheldItemController holder, Vector3 floorAnchor, NetworkObjectReference targetReference, int pointIndex, out NetworkObject targetObject, out GrabbableBody targetBody, out Vector3 point, out string rejection)
		{
			targetObject = null;
			targetBody = null;
			point = default;
			rejection = "Aim at a visible point on the side of a block";
			if (!targetReference.TryGet(out targetObject) || targetObject == null || !targetObject.IsSpawned || !targetObject.TryGetComponent<GrabbableBody>(out targetBody) || targetBody.Body == null || targetBody.Body.isKinematic || ObjectiveCriticalProp.IsProtected(targetBody) || pointIndex < 0 || pointIndex >= targetBody.PointCount)
			{
				return false;
			}
			GrabPointSet component = targetBody.GetComponent<GrabPointSet>();
			if (component == null || !component.IsSidePoint(pointIndex))
			{
				rejection = "Ratchet cables attach only to the side faces of blocks";
				return false;
			}
			point = targetBody.GetPointWorld(pointIndex);
			Vector3 pointNormalWorld = targetBody.GetPointNormalWorld(pointIndex);
			PhysicsPlayerController component2 = holder.GetComponent<PhysicsPlayerController>();
			Vector3 serverEyePosition = component2.ServerEyePosition;
			Vector3 vector = point - serverEyePosition;
			float magnitude = vector.magnitude;
			if (!IsFinite(point) || !IsFinite(pointNormalWorld) || magnitude > maximumSideTargetDistance + 0.75f || Vector3.Distance(floorAnchor, point) > maximumCableLength)
			{
				rejection = "Side point is out of cable range";
				return false;
			}
			Vector3 vector2 = component2.ServerViewRotation * Vector3.forward;
			float num = Vector3.Dot(vector, vector2);
			float magnitude2 = (vector - vector2 * num).magnitude;
			if (num <= 0f || magnitude2 > sidePointAimRadius + 0.22f)
			{
				rejection = "Look directly at the highlighted side point";
				return false;
			}
			if (!TwoHandGrabController.IsGrabPointVisible(serverEyePosition, targetBody.transform, point, pointNormalWorld, interactionLayers, surfaceVisibilityTolerance))
			{
				rejection = "That side point is blocked";
				return false;
			}
			if (!IsCableSpanClear(floorAnchor, point, targetBody.transform, holder.transform))
			{
				rejection = "The strap cannot pass through other objects";
				return false;
			}
			return true;
		}

		private bool IsCableSpanClear(Vector3 floorAnchor, Vector3 attachPoint, Transform targetRoot, Transform holderRoot)
		{
			Vector3 vector = floorAnchor + SafeNormal(replicatedRatchet.Value.FloorNormal) * 0.06f;
			Vector3 vector2 = attachPoint - vector;
			float magnitude = vector2.magnitude;
			if (!float.IsFinite(magnitude) || magnitude <= 0.18f)
			{
				return true;
			}
			Vector3 vector3 = vector2 / magnitude;
			RaycastHit[] array = Physics.SphereCastAll(vector + vector3 * 0.09f, 0.03f, vector3, magnitude - 0.18f, interactionLayers, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < array.Length; i++)
			{
				Collider collider = array[i].collider;
				if (!(collider == null) && !IsCableSpanExclusion(collider, targetRoot, holderRoot))
				{
					return false;
				}
			}
			return true;
		}

		private bool IsCableSpanExclusion(Collider blocker, Transform targetRoot, Transform holderRoot)
		{
			Transform transform = blocker.transform;
			if (transform.IsChildOf(base.transform))
			{
				return true;
			}
			if (targetRoot != null && transform.IsChildOf(targetRoot))
			{
				return true;
			}
			if (holderRoot != null)
			{
				return transform.IsChildOf(holderRoot);
			}
			return false;
		}

		private bool CreateConstraintServer(GrabbableBody targetBody, int pointIndex, Vector3 floorAnchor, Vector3 targetPoint)
		{
			DestroyConstraintServer();
			if (targetBody == null || targetBody.Body == null)
			{
				return false;
			}
			float num = Vector3.Distance(floorAnchor, targetPoint);
			if (!float.IsFinite(num) || num < 0.05f)
			{
				return false;
			}
			float num2 = Mathf.Max(minimumConstraintLength, num * (1f - tighteningFraction));
			Rigidbody rigidbody = targetBody.Body;
			serverConstraint = rigidbody.gameObject.AddComponent<SpringJoint>();
			serverConstraint.autoConfigureConnectedAnchor = false;
			serverConstraint.connectedBody = null;
			serverConstraint.anchor = rigidbody.transform.InverseTransformPoint(targetPoint);
			serverConstraint.connectedAnchor = floorAnchor;
			serverConstraint.minDistance = num2;
			serverConstraint.maxDistance = num2;
			serverConstraint.spring = constraintSpring;
			serverConstraint.damper = constraintDamper;
			serverConstraint.tolerance = constraintTolerance;
			serverConstraint.enableCollision = true;
			serverConstraint.breakForce = float.PositiveInfinity;
			serverConstraint.breakTorque = float.PositiveInfinity;
			return true;
		}

		private void CleanupStrapServer()
		{
			if (cleaningUp)
			{
				return;
			}
			cleaningUp = true;
			try
			{
				UnsubscribeTargetReset();
				DestroyConstraintServer();
				serverTargetBody = null;
				serverTargetPointIndex = -1;
			}
			finally
			{
				cleaningUp = false;
			}
		}

		private void DestroyConstraintServer()
		{
			if (!(serverConstraint == null))
			{
				serverConstraint.connectedBody = null;
				UnityEngine.Object.Destroy(serverConstraint);
				serverConstraint = null;
			}
		}

		private bool EnsureServerTarget()
		{
			if (serverTargetBody != null && serverTargetPointIndex >= 0 && serverTargetPointIndex < serverTargetBody.PointCount)
			{
				return true;
			}
			ReplicatedRatchetState value = replicatedRatchet.Value;
			if (!TryResolveTarget(value, out serverTargetBody, out var _, out var _))
			{
				return false;
			}
			serverTargetPointIndex = value.TargetPointIndex;
			SubscribeTargetReset();
			return true;
		}

		private void SubscribeTargetReset()
		{
			if (!subscribedToTargetReset && !(serverTargetBody == null))
			{
				serverTargetBody.ResetPerformed += HandleTargetReset;
				subscribedToTargetReset = true;
			}
		}

		private void UnsubscribeTargetReset()
		{
			if (subscribedToTargetReset && !(serverTargetBody == null))
			{
				serverTargetBody.ResetPerformed -= HandleTargetReset;
				subscribedToTargetReset = false;
			}
		}

		private void HandleTargetReset()
		{
			if (base.IsServer && !cleaningUp)
			{
				ReturnDeployedToWorldServer();
			}
		}

		private bool TryFindOwnerFloor(HandheldItemController holder, out Vector3 point, out Vector3 normal)
		{
			point = default;
			normal = Vector3.up;
			if (!holder.TryGetViewPose(authoritativeServerPose: false, out var pose) || !Physics.Raycast(pose.position, pose.rotation * Vector3.forward, out var hitInfo, maximumFloorDistance, interactionLayers, QueryTriggerInteraction.Ignore) || !HandheldPlacementSurface.AcceptsFloorHit(hitInfo.collider, hitInfo.normal))
			{
				return false;
			}
			point = hitInfo.point;
			normal = hitInfo.normal.normalized;
			if (IsFinite(point))
			{
				return IsFinite(normal);
			}
			return false;
		}

		private Vector3 CalculateParkedRootPosition(Vector3 floorPoint, Vector3 floorNormal, Quaternion parkedRotation)
		{
			floorNormal = SafeNormal(floorNormal);
			if (base.PickupCollider is BoxCollider boxCollider && boxCollider.transform == base.transform)
			{
				Vector3 lossyScale = base.transform.lossyScale;
				Vector3 b = new Vector3(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z));
				Vector3 scaledCenter = Vector3.Scale(boxCollider.center, lossyScale);
				Vector3 scaledHalfSize = Vector3.Scale(boxCollider.size * 0.5f, b);
				float num = CalculateBoxSurfaceRestOffset(scaledCenter, scaledHalfSize, parkedRotation, floorNormal, surfaceRestEpsilon);
				return floorPoint + floorNormal * num;
			}
			return floorPoint + floorNormal * (parkedSurfaceOffset + surfaceRestEpsilon);
		}

		internal static float CalculateBoxSurfaceRestOffset(Vector3 scaledCenter, Vector3 scaledHalfSize, Quaternion rotation, Vector3 surfaceNormal, float epsilon)
		{
			surfaceNormal = SafeNormal(surfaceNormal);
			scaledHalfSize = new Vector3(Mathf.Abs(scaledHalfSize.x), Mathf.Abs(scaledHalfSize.y), Mathf.Abs(scaledHalfSize.z));
			Vector3 lhs = rotation * scaledCenter;
			float num = Mathf.Abs(Vector3.Dot(rotation * Vector3.right, surfaceNormal)) * scaledHalfSize.x + Mathf.Abs(Vector3.Dot(rotation * Vector3.up, surfaceNormal)) * scaledHalfSize.y + Mathf.Abs(Vector3.Dot(rotation * Vector3.forward, surfaceNormal)) * scaledHalfSize.z;
			return Mathf.Max(0f, num - Vector3.Dot(lhs, surfaceNormal)) + Mathf.Max(0.001f, epsilon);
		}

		private SideCandidate FindOwnerSideCandidate(HandheldItemController holder, Vector3 floorAnchor)
		{
			if (!holder.TryGetViewPose(authoritativeServerPose: false, out var pose))
			{
				return default;
			}
			Ray ray = new Ray(pose.position, pose.rotation * Vector3.forward);
			RaycastHit[] array = Physics.SphereCastAll(ray, sideAimAssistRadius, maximumSideTargetDistance, interactionLayers, QueryTriggerInteraction.Ignore);
			visitedBodies.Clear();
			SideCandidate result = new SideCandidate
			{
				PointIndex = -1,
				Score = float.MaxValue
			};
			for (int i = 0; i < array.Length; i++)
			{
				GrabbableBody grabbableBody = ((array[i].collider != null) ? array[i].collider.GetComponentInParent<GrabbableBody>() : null);
				if (!IsAimableDynamicBody(grabbableBody) || ObjectiveCriticalProp.IsProtected(grabbableBody) || !visitedBodies.Add(grabbableBody.GetInstanceID()))
				{
					continue;
				}
				NetworkObject component = grabbableBody.GetComponent<NetworkObject>();
				GrabPointSet component2 = grabbableBody.GetComponent<GrabPointSet>();
				if (component == null || !component.IsSpawned || component2 == null)
				{
					continue;
				}
				for (int j = 0; j < grabbableBody.PointCount; j++)
				{
					if (!component2.IsSidePoint(j))
					{
						continue;
					}
					Vector3 pointWorld = grabbableBody.GetPointWorld(j);
					Vector3 pointNormalWorld = grabbableBody.GetPointNormalWorld(j);
					Vector3 vector = pointWorld - ray.origin;
					float num = Vector3.Dot(vector, ray.direction);
					if (!(num <= 0f) && !(vector.magnitude > maximumSideTargetDistance) && !(Vector3.Distance(floorAnchor, pointWorld) > maximumCableLength))
					{
						float magnitude = (vector - ray.direction * num).magnitude;
						float num2 = magnitude + num * 0.018f;
						if (!(magnitude > sidePointAimRadius) && !(num2 >= result.Score) && TwoHandGrabController.IsGrabPointVisible(ray.origin, grabbableBody.transform, pointWorld, pointNormalWorld, interactionLayers, surfaceVisibilityTolerance))
						{
							result = new SideCandidate
							{
								TargetObject = component,
								Body = grabbableBody,
								PointIndex = j,
								Point = pointWorld,
								Normal = pointNormalWorld,
								Score = num2
							};
						}
					}
				}
			}
			if (result.Valid && !IsCableSpanClear(floorAnchor, result.Point, result.Body.transform, holder.transform))
			{
				ownerCableBlocked = true;
				return default;
			}
			return result;
		}

		private Vector3 GetOwnerFallbackPoint(HandheldItemController holder)
		{
			if (!holder.TryGetViewPose(authoritativeServerPose: false, out var pose))
			{
				return GetCableOriginWorld();
			}
			Vector3 vector = pose.rotation * Vector3.forward;
			if (Physics.Raycast(pose.position, vector, out var hitInfo, maximumSideTargetDistance, interactionLayers, QueryTriggerInteraction.Ignore))
			{
				return hitInfo.point;
			}
			return pose.position + vector * maximumSideTargetDistance;
		}

		private void EnsurePreviewObjects()
		{
			EnsureRatchetReferences();
			if (runtimeValidMaterial == null)
			{
				runtimeValidMaterial = CreateRuntimeMaterial(previewMaterialTemplate, validMarkerColor, "Valid preview");
			}
			if (runtimeInvalidMaterial == null)
			{
				runtimeInvalidMaterial = CreateRuntimeMaterial(invalidPreviewMaterialTemplate, invalidColor, "Invalid preview");
			}
			if (runtimeCableMaterial == null)
			{
				runtimeCableMaterial = CreateRuntimeMaterial(cableMaterialTemplate, Color.white, "Cable preview");
			}
			if (floorMarker == null)
			{
				floorMarker = CreateMarker("Ratchet Floor Anchor Preview", runtimeValidMaterial);
			}
			if (sideMarker == null)
			{
				sideMarker = CreateMarker("Ratchet Side Point Preview", runtimeValidMaterial);
			}
			if (cableLine == null)
			{
				GameObject gameObject = new GameObject("Ratchet Cable");
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				cableLine = gameObject.AddComponent<LineRenderer>();
			}
			ConfigureCableLine();
		}

		private GameObject CreateMarker(string markerName, Material material)
		{
			GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
			obj.name = markerName;
			obj.transform.SetParent(base.transform, worldPositionStays: false);
			Collider component = obj.GetComponent<Collider>();
			if (component != null)
			{
				UnityEngine.Object.Destroy(component);
			}
			Renderer component2 = obj.GetComponent<Renderer>();
			component2.sharedMaterial = material;
			component2.shadowCastingMode = ShadowCastingMode.Off;
			component2.receiveShadows = false;
			obj.SetActive(value: false);
			return obj;
		}

		private void SetMarker(GameObject marker, bool visible, Vector3 point, Vector3 normal, float diameter)
		{
			if (!(marker == null))
			{
				marker.SetActive(visible);
				if (visible)
				{
					normal = SafeNormal(normal);
					marker.transform.SetPositionAndRotation(point + normal * markerSurfaceLift, Quaternion.FromToRotation(Vector3.up, normal));
					marker.transform.localScale = new Vector3(diameter, 0.004f, diameter);
				}
			}
		}

		private void SetCable(bool visible, Vector3 start, Vector3 end, bool committed, bool valid)
		{
			if (!(cableLine == null))
			{
				cableLine.enabled = visible;
				if (visible)
				{
					Color color = (committed ? committedCableColor : (valid ? previewCableColor : invalidColor));
					float num = (committed ? committedCableWidth : previewCableWidth);
					cableLine.startWidth = num;
					cableLine.endWidth = num;
					cableLine.startColor = color;
					cableLine.endColor = color;
					cableLine.SetPosition(0, start);
					cableLine.SetPosition(1, end);
				}
			}
		}

		private void ConfigureCableLine()
		{
			cableLine.useWorldSpace = true;
			cableLine.loop = false;
			cableLine.positionCount = 2;
			cableLine.numCapVertices = 8;
			cableLine.numCornerVertices = 4;
			cableLine.textureMode = LineTextureMode.Stretch;
			cableLine.alignment = LineAlignment.View;
			cableLine.shadowCastingMode = ShadowCastingMode.Off;
			cableLine.receiveShadows = false;
			if (runtimeCableMaterial != null)
			{
				cableLine.sharedMaterial = runtimeCableMaterial;
			}
		}

		private Material CreateRuntimeMaterial(Material template, Color color, string suffix)
		{
			Material material = null;
			if (template != null)
			{
				material = new Material(template);
			}
			else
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
			material.name = "Runtime " + DisplayName + " " + suffix;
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

		private void DestroyPreviewObjects()
		{
			if (floorMarker != null)
			{
				UnityEngine.Object.Destroy(floorMarker);
			}
			if (sideMarker != null)
			{
				UnityEngine.Object.Destroy(sideMarker);
			}
			if (runtimeValidMaterial != null)
			{
				UnityEngine.Object.Destroy(runtimeValidMaterial);
			}
			if (runtimeInvalidMaterial != null)
			{
				UnityEngine.Object.Destroy(runtimeInvalidMaterial);
			}
			if (runtimeCableMaterial != null)
			{
				UnityEngine.Object.Destroy(runtimeCableMaterial);
			}
			floorMarker = null;
			sideMarker = null;
			runtimeValidMaterial = null;
			runtimeInvalidMaterial = null;
			runtimeCableMaterial = null;
		}

		private void HandleRatchetStateChanged(ReplicatedRatchetState _, ReplicatedRatchetState __)
		{
			ownerFloorValid = false;
			ownerSideCandidate = default;
			ownerCableBlocked = false;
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(1358814884u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in accepted, default(FastBufferWriter.ForPrimitives));
				bool value = message != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(message);
				}
				__endSendClientRpc(ref bufferWriter, 1358814884u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				HandheldItemController handheldItemController = FindLocalHolder();
				if (handheldItemController != null && !string.IsNullOrWhiteSpace(message))
				{
					handheldItemController.ShowOwnerFeedback(message, accepted ? 1.7f : 2.3f);
				}
			}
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

		private static bool TryResolveTarget(ReplicatedRatchetState state, out GrabbableBody body, out Vector3 point, out Vector3 normal)
		{
			body = null;
			point = default;
			normal = default;
			if (state.Phase != RatchetStrapPhase.Deployed || !state.TargetObject.TryGet(out var networkObject) || networkObject == null || !networkObject.TryGetComponent<GrabbableBody>(out body) || state.TargetPointIndex < 0 || state.TargetPointIndex >= body.PointCount)
			{
				return false;
			}
			point = body.GetPointWorld(state.TargetPointIndex);
			normal = body.GetPointNormalWorld(state.TargetPointIndex);
			if (IsFinite(point))
			{
				return IsFinite(normal);
			}
			return false;
		}

		private Vector3 GetCableOriginWorld()
		{
			if (!(cableOrigin != null))
			{
				return base.transform.position;
			}
			return cableOrigin.position;
		}

		private void EnsureRatchetReferences()
		{
			if (cableOrigin == null)
			{
				cableOrigin = base.transform;
			}
			if (cableLine == null)
			{
				cableLine = GetComponentInChildren<LineRenderer>(includeInactive: true);
			}
		}

		private static ReplicatedRatchetState CreateReadyState()
		{
			return new ReplicatedRatchetState
			{
				Phase = RatchetStrapPhase.Ready,
				FloorNormal = Vector3.up,
				TargetPointIndex = -1
			};
		}

		private static Vector3 SafeNormal(Vector3 normal)
		{
			if (!IsFinite(normal) || !(normal.sqrMagnitude > 0.0001f))
			{
				return Vector3.up;
			}
			return normal.normalized;
		}

		private static bool IsFinite(Vector3 value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y))
			{
				return float.IsFinite(value.z);
			}
			return false;
		}

		protected override void __initializeVariables()
		{
			if (replicatedRatchet == null)
			{
				throw new Exception("RatchetStrapTool.replicatedRatchet cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			replicatedRatchet.Initialize(this);
			__nameNetworkVariable(replicatedRatchet, "replicatedRatchet");
			NetworkVariableFields.Add(replicatedRatchet);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(106237137u, __rpc_handler_106237137, "RequestFloorAnchorServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(4245810792u, __rpc_handler_4245810792, "RequestSideAttachmentServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(3760321413u, __rpc_handler_3760321413, "RequestResetServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(1358814884u, __rpc_handler_1358814884, "UseResultClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_106237137(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				reader.ReadValueSafe(out Vector3 value2);
				RpcParams ext = rpcParams.Ext;
				((RatchetStrapTool)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((RatchetStrapTool)target).RequestFloorAnchorServerRpc(value, value2, ext);
				((RatchetStrapTool)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_4245810792(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				reader.ReadValueSafe(out NetworkObjectReference value2, default(FastBufferWriter.ForNetworkSerializable));
				ByteUnpacker.ReadValueBitPacked(reader, out int value3);
				RpcParams ext = rpcParams.Ext;
				((RatchetStrapTool)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((RatchetStrapTool)target).RequestSideAttachmentServerRpc(value, value2, value3, ext);
				((RatchetStrapTool)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3760321413(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
				RpcParams ext = rpcParams.Ext;
				((RatchetStrapTool)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((RatchetStrapTool)target).RequestResetServerRpc(value, value2, ext);
				((RatchetStrapTool)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1358814884(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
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
				((RatchetStrapTool)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((RatchetStrapTool)target).UseResultClientRpc(value, s, client);
				((RatchetStrapTool)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "RatchetStrapTool";
		}
	}
}
