using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class LadderItem : HandheldItem
	{
		internal struct ReplicatedLadderState : INetworkSerializable, IEquatable<ReplicatedLadderState>
		{
			public LadderItemPhase Phase;

			public NetworkObjectReference TargetObject;

			public int TargetPointIndex;

			public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
			{
				serializer.SerializeValue(ref Phase, default(FastBufferWriter.ForEnums));
				serializer.SerializeValue(ref TargetObject, default(FastBufferWriter.ForNetworkSerializable));
				serializer.SerializeValue(ref TargetPointIndex, default(FastBufferWriter.ForPrimitives));
			}

			public bool Equals(ReplicatedLadderState other)
			{
				if (Phase == other.Phase && TargetObject.Equals(other.TargetObject))
				{
					return TargetPointIndex == other.TargetPointIndex;
				}
				return false;
			}

			public override bool Equals(object obj)
			{
				if (obj is ReplicatedLadderState other)
				{
					return Equals(other);
				}
				return false;
			}

			public override int GetHashCode()
			{
				return ((((int)Phase * 397) ^ TargetObject.GetHashCode()) * 397) ^ TargetPointIndex;
			}
		}

		private struct AttachCandidate
		{
			public NetworkObject TargetObject;

			public GrabbableBody Body;

			public int PointIndex;

			public Vector3 Point;

			public Vector3 Normal;

			public Pose LadderPose;

			public Vector3 TopPoint;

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

		private struct DeploymentSupport
		{
			public Collider Collider;

			public Vector3 Point;

			public Vector3 Normal;

			public bool Valid
			{
				get
				{
					if (Collider != null && IsFinite(Point) && IsFinite(Normal))
					{
						return Normal.sqrMagnitude > 0.0001f;
					}
					return false;
				}
			}
		}

		private sealed class ServerClimbCommand
		{
			public PhysicsPlayerController Player;

			public float Input;

			public double UpdatedAt;
		}

		private static readonly Dictionary<ulong, LadderItem> ActiveServerClimbs = new Dictionary<ulong, LadderItem>();

		private static readonly Dictionary<ulong, double> ServerClimbReclaimAllowedAt = new Dictionary<ulong, double>();

		[Header("Ladder references")]
		[Tooltip("Top attachment pivot. Author the ladder length along local +Y.")]
		[SerializeField]
		private Transform ladderTop;

		[Tooltip("Optional bottom pivot used to derive the preview length.")]
		[SerializeField]
		private Transform ladderBottom;

		[Tooltip("Trigger covering the usable rungs. It is enabled only while deployed.")]
		[SerializeField]
		private BoxCollider climbVolume;

		[Tooltip("Compact/folded visual shown while the ladder is a pickup or held.")]
		[SerializeField]
		private GameObject carriedVisualRoot;

		[Tooltip("Full ladder visual shown after attachment.")]
		[SerializeField]
		private GameObject deployedVisualRoot;

		[Tooltip("Solid ladder colliders, excluding the ordinary pickup collider.")]
		[SerializeField]
		private Collider[] deployedCollisionColliders = Array.Empty<Collider>();

		[Tooltip("Optional translucent material cloned for the top marker and wire preview.")]
		[SerializeField]
		private Material previewMaterialTemplate;

		[Header("Top attachment")]
		[SerializeField]
		[Min(0.5f)]
		private float maximumAttachDistance = 7f;

		[SerializeField]
		[Min(0.5f)]
		private float maximumDetachDistance = 4.25f;

		[SerializeField]
		[Min(0.05f)]
		private float pointAimRadius = 0.5f;

		[SerializeField]
		[Min(0.01f)]
		private float aimAssistRadius = 0.22f;

		[SerializeField]
		[Min(0.01f)]
		private float surfaceVisibilityTolerance = 0.14f;

		[SerializeField]
		[Min(0f)]
		private float topSurfaceOffset = 0.08f;

		[SerializeField]
		[Min(0f)]
		private float bottomOutwardLean = 0.5f;

		[SerializeField]
		private LayerMask interactionLayers = -1;

		[Header("Deployment clearance")]
		[Tooltip("Approximate front-to-back depth used by the authoritative placement check.")]
		[SerializeField]
		[Min(0.05f)]
		private float deploymentClearanceDepth = 0.22f;

		[SerializeField]
		[Min(0f)]
		private float deploymentClearancePadding = 0.035f;

		[Tooltip("Length below the top that may touch the selected target body.")]
		[SerializeField]
		[Min(0.05f)]
		private float topContactAllowance = 0.7f;

		[Tooltip("Small unchecked length at the foot so the ladder may settle onto a floor.")]
		[SerializeField]
		[Min(0f)]
		private float bottomContactAllowance = 0.14f;

		[Header("Climbing")]
		[SerializeField]
		[Min(0.1f)]
		private float climbSpeed = 3.35f;

		[SerializeField]
		[Min(0.1f)]
		private float climbAcceleration = 32f;

		[SerializeField]
		[Min(0f)]
		private float stickSpring = 38f;

		[SerializeField]
		[Min(0f)]
		private float stickDamping = 8f;

		[SerializeField]
		[Min(0f)]
		private float maximumStickAcceleration = 20f;

		[SerializeField]
		[Min(0f)]
		private float climbSurfaceOffset = 0.54f;

		[SerializeField]
		[Range(0f, 1f)]
		private float minimumFacingDot = 0.12f;

		[SerializeField]
		[Min(0f)]
		private float serverClimbRegionTolerance = 0.2f;

		[SerializeField]
		[Range(10f, 60f)]
		private float climbInputSendRate = 30f;

		[SerializeField]
		[Range(0.1f, 1f)]
		private float climbCommandTimeout = 0.35f;

		[SerializeField]
		[Range(0f, 1f)]
		private float climbReactionFraction = 0.22f;

		[SerializeField]
		[Min(0f)]
		private float jumpOffPush = 1.8f;

		[SerializeField]
		[Range(0.05f, 1f)]
		private float jumpRegrabDelay = 0.3f;

		[Header("Preview")]
		[SerializeField]
		[Min(0.5f)]
		private float fallbackLadderLength = 3.5f;

		[SerializeField]
		[Min(0.2f)]
		private float previewWidth = 0.9f;

		[SerializeField]
		[Range(2f, 16f)]
		private int previewRungCount = 9;

		[SerializeField]
		[Min(0.005f)]
		private float previewLineWidth = 0.045f;

		[SerializeField]
		[Min(0.05f)]
		private float topMarkerDiameter = 0.2f;

		[SerializeField]
		[Min(0.001f)]
		private float markerSurfaceLift = 0.014f;

		[SerializeField]
		private Color validPreviewColor = new Color(0.94f, 0.92f, 0.72f, 0.34f);

		[SerializeField]
		private Color invalidPreviewColor = new Color(0.9f, 0.16f, 0.12f, 0.42f);

		private const float FootSupportClearance = 0.08f;

		private const float SupportProbeLift = 0.2f;

		private const float SupportProbeExtraDepth = 0.75f;

		private const float MinimumSupportUpDot = 0.65f;

		private const float MinimumSupportedVerticalDrop = 0.35f;

		private const int SupportSolveIterations = 4;

		private const float DroppedGroundClearance = 0.035f;

		private const float DroppedSupportProbeLift = 0.35f;

		private const float DroppedSupportProbeDepth = 3.5f;

		private const float ClimberCapsuleHalfHeight = 1.05f;

		private readonly NetworkVariable<ReplicatedLadderState> replicatedLadder = new NetworkVariable<ReplicatedLadderState>(CreateReadyState());

		private readonly Dictionary<ulong, ServerClimbCommand> serverClimbCommands = new Dictionary<ulong, ServerClimbCommand>();

		private readonly Dictionary<ulong, uint> lastServerClimbSequences = new Dictionary<ulong, uint>();

		private readonly List<ulong> expiredClimbers = new List<ulong>(4);

		private readonly Collider[] deploymentClearanceHits = new Collider[64];

		private readonly RaycastHit[] supportProbeHits = new RaycastHit[32];

		private GrabbableBody serverTargetBody;

		private int serverTargetPointIndex = -1;

		private Vector3 serverTargetLocalTopPoint;

		private Quaternion serverTargetLocalLadderRotation = Quaternion.identity;

		private Collider[] serverTargetColliders = Array.Empty<Collider>();

		private GameObject serverAttachmentProxy;

		private bool hasServerAttachmentFrame;

		private bool subscribedToTargetReset;

		private bool cleaningUp;

		private Vector3 topLocalAnchor;

		private Vector3 bottomLocalAnchor;

		private AttachCandidate ownerCandidate;

		private LineRenderer[] previewLines = Array.Empty<LineRenderer>();

		private GameObject topMarker;

		private Material runtimeValidMaterial;

		private Material runtimeInvalidMaterial;

		private Material runtimeLineMaterial;

		private float nextLocalClimbSendTime;

		private float lastLocalClimbInput;

		private uint localClimbSequence;

		private bool localClimbEngaged;

		public LadderItemPhase Phase => replicatedLadder.Value.Phase;

		public bool IsAttached
		{
			get
			{
				if (base.IsDeployed)
				{
					return Phase == LadderItemPhase.Deployed;
				}
				return false;
			}
		}

		public int AttachedPointIndex => replicatedLadder.Value.TargetPointIndex;

		public Transform LadderTop => ladderTop;

		public Transform LadderBottom => ladderBottom;

		public BoxCollider ClimbVolume => climbVolume;

		public static bool IsPlayerClimbingServer(PhysicsPlayerController player)
		{
			LadderItem ladder;
			return TryGetActiveServerClimb(player, out ladder);
		}

		public static bool TryJumpOffServer(PhysicsPlayerController player, float jumpVelocity)
		{
			if (!TryGetActiveServerClimb(player, out var ladder))
			{
				return false;
			}
			ladder.JumpOffServer(player, jumpVelocity);
			return true;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStaticClimbClaims()
		{
			ActiveServerClimbs.Clear();
			ServerClimbReclaimAllowedAt.Clear();
		}

		private static bool TryGetActiveServerClimb(PhysicsPlayerController player, out LadderItem ladder)
		{
			ladder = null;
			if (player == null || !player.IsServer || !player.IsSpawned)
			{
				return false;
			}
			ulong ownerClientId = player.OwnerClientId;
			if (!ActiveServerClimbs.TryGetValue(ownerClientId, out ladder) || ladder == null || !ladder.IsServer || !ladder.IsSpawned || !ladder.IsAttached || !ladder.serverClimbCommands.TryGetValue(ownerClientId, out var value) || value == null || value.Player != player)
			{
				ActiveServerClimbs.Remove(ownerClientId);
				ladder = null;
				return false;
			}
			if (((ladder.NetworkManager != null) ? ladder.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble) - value.UpdatedAt > (double)ladder.climbCommandTimeout || !ladder.CanPlayerClimbServer(player, ladder.serverClimbRegionTolerance))
			{
				ladder.ReleaseClimberServer(ownerClientId);
				ladder = null;
				return false;
			}
			return true;
		}

		protected override void Reset()
		{
			base.Reset();
			ResolveReferences();
		}

		protected override void Awake()
		{
			base.Awake();
			ResolveReferences();
			CacheLocalAnchors();
			ApplyLadderPresentation();
		}

		protected override void OnValidate()
		{
			base.OnValidate();
			maximumAttachDistance = Mathf.Max(0.5f, maximumAttachDistance);
			maximumDetachDistance = Mathf.Max(0.5f, maximumDetachDistance);
			pointAimRadius = Mathf.Max(0.05f, pointAimRadius);
			aimAssistRadius = Mathf.Max(0.01f, aimAssistRadius);
			surfaceVisibilityTolerance = Mathf.Max(0.01f, surfaceVisibilityTolerance);
			topSurfaceOffset = Mathf.Max(0f, topSurfaceOffset);
			bottomOutwardLean = Mathf.Max(0f, bottomOutwardLean);
			deploymentClearanceDepth = Mathf.Max(0.05f, deploymentClearanceDepth);
			deploymentClearancePadding = Mathf.Max(0f, deploymentClearancePadding);
			topContactAllowance = Mathf.Max(0.05f, topContactAllowance);
			bottomContactAllowance = Mathf.Max(0f, bottomContactAllowance);
			climbSpeed = Mathf.Max(0.1f, climbSpeed);
			climbAcceleration = Mathf.Max(0.1f, climbAcceleration);
			stickSpring = Mathf.Max(0f, stickSpring);
			stickDamping = Mathf.Max(0f, stickDamping);
			maximumStickAcceleration = Mathf.Max(0f, maximumStickAcceleration);
			climbSurfaceOffset = Mathf.Max(0f, climbSurfaceOffset);
			minimumFacingDot = Mathf.Clamp01(minimumFacingDot);
			serverClimbRegionTolerance = Mathf.Max(0f, serverClimbRegionTolerance);
			climbInputSendRate = Mathf.Clamp(climbInputSendRate, 10f, 60f);
			climbCommandTimeout = Mathf.Clamp(climbCommandTimeout, 0.1f, 1f);
			climbReactionFraction = Mathf.Clamp01(climbReactionFraction);
			jumpOffPush = Mathf.Max(0f, jumpOffPush);
			jumpRegrabDelay = Mathf.Clamp(jumpRegrabDelay, 0.05f, 1f);
			fallbackLadderLength = Mathf.Max(0.5f, fallbackLadderLength);
			previewWidth = Mathf.Max(0.2f, previewWidth);
			previewRungCount = Mathf.Clamp(previewRungCount, 2, 16);
			previewLineWidth = Mathf.Max(0.005f, previewLineWidth);
			topMarkerDiameter = Mathf.Max(0.05f, topMarkerDiameter);
			markerSurfaceLift = Mathf.Max(0.001f, markerSurfaceLift);
			ResolveReferences();
			CacheLocalAnchors();
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			NetworkVariable<ReplicatedLadderState> networkVariable = replicatedLadder;
			networkVariable.OnValueChanged = (NetworkVariable<ReplicatedLadderState>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<ReplicatedLadderState>.OnValueChangedDelegate(HandleLadderStateChanged));
			if (base.IsServer && Phase == LadderItemPhase.Ready)
			{
				replicatedLadder.Value = CreateReadyState();
			}
			ApplyLadderPresentation();
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<ReplicatedLadderState> networkVariable = replicatedLadder;
			networkVariable.OnValueChanged = (NetworkVariable<ReplicatedLadderState>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<ReplicatedLadderState>.OnValueChangedDelegate(HandleLadderStateChanged));
			ClearLocalClimbState();
			base.OnNetworkDespawn();
		}

		public override void OnDestroy()
		{
			ReleaseAllClimbersServer();
			DestroyPreviewObjects();
			base.OnDestroy();
		}

		public override bool TryPrimaryUseOwner(HandheldItemController holder)
		{
			if (holder == null || !holder.IsOwner || !IsHeldBy(holder.OwnerClientId, base.PickupHand))
			{
				return false;
			}
			if (!ownerCandidate.Valid)
			{
				holder.ShowOwnerFeedback("Look at a visible side of a block");
				return true;
			}
			RequestAttachServerRpc(new NetworkObjectReference(holder.NetworkObject), new NetworkObjectReference(ownerCandidate.TargetObject), ownerCandidate.PointIndex);
			return true;
		}

		public override bool TryInteractOwner(HandheldItemController holder)
		{
			if (holder == null || !holder.IsOwner || !IsAttached)
			{
				return false;
			}
			RequestDetachServerRpc(new NetworkObjectReference(holder.NetworkObject));
			return true;
		}

		public override string GetContextPromptOwner(HandheldItemController holder)
		{
			if (holder != null && IsHeldBy(holder.OwnerClientId, base.PickupHand))
			{
				return "LEFT CLICK  Attach    RIGHT CLICK  Drop";
			}
			if (!IsAttached)
			{
				return base.GetContextPromptOwner(holder);
			}
			return "W / S  Climb    E  Detach";
		}

		protected override bool CanPickupServer(HandheldItemController holder, HandSide hand, out string rejection)
		{
			rejection = string.Empty;
			if (holder == null)
			{
				rejection = "A valid player is required to pick up the ladder";
				return false;
			}
			if (!holder.CanServerReserveHandsFor(this, out rejection))
			{
				if (string.IsNullOrWhiteSpace(rejection))
				{
					rejection = "Free both hands before picking up the ladder";
				}
				return false;
			}
			return true;
		}

		protected override void OnPickedUpServer(HandheldItemController holder, HandSide hand)
		{
			if (Phase != LadderItemPhase.Ready)
			{
				CleanupDeploymentServer();
				replicatedLadder.Value = CreateReadyState();
			}
		}

		protected override void OnHeldServerFixedUpdate(HandheldItemController holder)
		{
			if (holder == null || !holder.IsServerPrimaryUseHandFree(this))
			{
				ForceDropServer(restoreSpawnPose: false);
			}
		}

		protected override void OnForcedCleanupServer()
		{
			CleanupDeploymentServer();
			if (base.IsSpawned && base.IsServer)
			{
				replicatedLadder.Value = CreateReadyState();
			}
		}

		protected override void AdjustWorldDropPoseServer(HandheldItemController holder)
		{
			base.AdjustWorldDropPoseServer(holder);
			Collider collider = base.PickupCollider;
			if (collider == null || !collider.enabled)
			{
				return;
			}
			Physics.SyncTransforms();
			Bounds bounds = collider.bounds;
			Vector3 extents = bounds.extents;
			Vector3[] array = new Vector3[5]
			{
				bounds.center,
				bounds.center + new Vector3(extents.x * 0.72f, 0f, extents.z * 0.72f),
				bounds.center + new Vector3(extents.x * 0.72f, 0f, (0f - extents.z) * 0.72f),
				bounds.center + new Vector3((0f - extents.x) * 0.72f, 0f, extents.z * 0.72f),
				bounds.center + new Vector3((0f - extents.x) * 0.72f, 0f, (0f - extents.z) * 0.72f)
			};
			float num = float.NegativeInfinity;
			for (int i = 0; i < array.Length; i++)
			{
				int num2 = Physics.RaycastNonAlloc(new Vector3(array[i].x, bounds.max.y + 0.35f, array[i].z), Vector3.down, supportProbeHits, bounds.size.y + 0.35f + 3.5f, interactionLayers, QueryTriggerInteraction.Ignore);
				for (int j = 0; j < num2; j++)
				{
					RaycastHit raycastHit = supportProbeHits[j];
					if (!(raycastHit.collider == null) && !raycastHit.collider.transform.IsChildOf(base.transform) && !(raycastHit.collider.GetComponentInParent<PhysicsPlayerController>() != null) && !(Vector3.Dot(raycastHit.normal, Vector3.up) < 0.65f) && !(raycastHit.point.y > bounds.center.y + 0.05f))
					{
						num = Mathf.Max(num, raycastHit.point.y);
					}
				}
			}
			if (float.IsFinite(num))
			{
				float num3 = CalculateDroppedGroundLift(bounds.min.y, num, 0.035f);
				if (!(num3 <= 0.001f))
				{
					SetServerPose(base.transform.position + Vector3.up * num3, base.transform.rotation, dynamic: false);
				}
			}
		}

		private static float CalculateDroppedGroundLift(float lowestColliderPoint, float supportHeight, float clearance)
		{
			if (!float.IsFinite(lowestColliderPoint) || !float.IsFinite(supportHeight) || !float.IsFinite(clearance))
			{
				return 0f;
			}
			return Mathf.Max(0f, supportHeight + Mathf.Max(0f, clearance) - lowestColliderPoint);
		}

		protected override void OnServerFixedUpdate()
		{
			if (!IsAttached)
			{
				return;
			}
			if (EnsureServerTarget() && !(serverTargetBody == null))
			{
				NetworkObject component = serverTargetBody.GetComponent<NetworkObject>();
				if ((object)component != null && component.IsSpawned)
				{
					if (serverAttachmentProxy == null)
					{
						CreateAttachmentProxyServer(new Pose(base.transform.position, base.transform.rotation));
					}
					FollowAttachedTargetServer();
					TickServerClimbers();
					return;
				}
			}
			ReturnDeployedToWorldServer();
		}

		protected override void UpdateItemPresentation()
		{
			ApplyLadderPresentation();
			UpdateLocalClimbInput();
			if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
			{
				return;
			}
			EnsurePreviewObjects();
			HandheldItemController handheldItemController = FindLocalHolder();
			if (!(handheldItemController != null) || !IsHeldBy(handheldItemController.OwnerClientId, base.PickupHand) || Phase != LadderItemPhase.Ready)
			{
				ownerCandidate = default;
				SetPreviewVisible(visible: false);
				return;
			}
			ownerCandidate = FindOwnerAttachCandidate(handheldItemController);
			Pose pose;
			Vector3 topPoint;
			Vector3 normal;
			if (ownerCandidate.Valid)
			{
				SetTopMarker(visible: true, ownerCandidate.TopPoint, ownerCandidate.Normal, valid: true);
				DrawLadderPreview(ownerCandidate.LadderPose, ownerCandidate.TopPoint, valid: true);
			}
			else if (TryBuildOwnerFallbackPreview(handheldItemController, out pose, out topPoint, out normal))
			{
				SetTopMarker(visible: true, topPoint, normal, valid: false);
				DrawLadderPreview(pose, topPoint, valid: false);
			}
			else
			{
				SetPreviewVisible(visible: false);
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestAttachServerRpc(NetworkObjectReference holderReference, NetworkObjectReference targetReference, int pointIndex, RpcParams rpcParams = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(2608590894u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in holderReference, default(FastBufferWriter.ForNetworkSerializable));
				bufferWriter.WriteValueSafe(in targetReference, default(FastBufferWriter.ForNetworkSerializable));
				BytePacker.WriteValueBitPacked(bufferWriter, pointIndex);
				__endSendRpc(ref bufferWriter, 2608590894u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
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
			if (!TryValidateAttachTargetServer(holder, targetReference, pointIndex, out var targetObject, out var targetBody, out var deployedPose, out var topPoint, out rejection))
			{
				SendUseResult(senderClientId, accepted: false, rejection);
				return;
			}
			serverTargetBody = targetBody;
			serverTargetPointIndex = pointIndex;
			CaptureServerAttachmentFrame(targetBody, deployedPose, topPoint);
			CompleteDeploymentServer(deployedPose);
			if (!base.IsDeployed)
			{
				serverTargetBody = null;
				serverTargetPointIndex = -1;
				hasServerAttachmentFrame = false;
				SendUseResult(senderClientId, accepted: false, "The ladder could not be deployed");
			}
			else
			{
				SetTargetCollisionIgnored(ignored: true);
				SubscribeTargetReset();
				replicatedLadder.Value = new ReplicatedLadderState
				{
					Phase = LadderItemPhase.Deployed,
					TargetObject = new NetworkObjectReference(targetObject),
					TargetPointIndex = pointIndex
				};
				SendUseResult(senderClientId, accepted: true, "Ladder attached - use movement keys to climb");
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestDetachServerRpc(NetworkObjectReference requesterReference, RpcParams rpcParams = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(3313557680u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in requesterReference, default(FastBufferWriter.ForNetworkSerializable));
				__endSendRpc(ref bufferWriter, 3313557680u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ulong senderClientId = rpcParams.Receive.SenderClientId;
				if (!requesterReference.TryGet(out var networkObject) || networkObject == null || !networkObject.IsSpawned || networkObject.OwnerClientId != senderClientId || !networkObject.TryGetComponent<HandheldItemController>(out var component) || !IsAttached || !ValidateDetachInteractServer(component))
				{
					SendUseResult(senderClientId, accepted: false, "Move closer and look at the ladder to detach it");
					return;
				}
				ReturnDeployedToWorldServer();
				SendUseResult(senderClientId, accepted: true, "Ladder detached and ready to pick up");
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
		private void SubmitClimbInputServerRpc(NetworkObjectReference playerReference, float input, uint sequence, RpcParams rpcParams = default(RpcParams))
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
					InvokePermission = RpcInvokePermission.Everyone,
					Delivery = RpcDelivery.Unreliable
				};
				FastBufferWriter bufferWriter = __beginSendRpc(2505064494u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in playerReference, default(FastBufferWriter.ForNetworkSerializable));
				bufferWriter.WriteValueSafe(in input, default(FastBufferWriter.ForPrimitives));
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				__endSendRpc(ref bufferWriter, 2505064494u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			ulong senderClientId = rpcParams.Receive.SenderClientId;
			if (!playerReference.TryGet(out var networkObject) || networkObject == null || !networkObject.IsSpawned || networkObject.OwnerClientId != senderClientId || !networkObject.TryGetComponent<PhysicsPlayerController>(out var component))
			{
				return;
			}
			uint current = (lastServerClimbSequences.TryGetValue(senderClientId, out var value) ? value : 0u);
			if (!IsNewerSequence(sequence, current))
			{
				return;
			}
			lastServerClimbSequences[senderClientId] = sequence;
			input = (float.IsFinite(input) ? Mathf.Clamp(input, -1f, 1f) : 0f);
			bool flag = serverClimbCommands.TryGetValue(senderClientId, out var value2) && value2 != null && value2.Player == component;
			if (!IsAttached || !CanPlayerClimbServer(component, serverClimbRegionTolerance))
			{
				if (flag || (ActiveServerClimbs.TryGetValue(senderClientId, out var value3) && value3 == this))
				{
					ReleaseClimberServer(senderClientId);
				}
			}
			else if ((!(Mathf.Abs(input) < 0.05f) || flag) && TryClaimClimberServer(component))
			{
				if (!flag)
				{
					value2 = new ServerClimbCommand
					{
						Player = component
					};
					serverClimbCommands[senderClientId] = value2;
				}
				value2.Input = input;
				value2.UpdatedAt = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
			}
		}

		public void ResetLadderServer()
		{
			ResetItemServer();
		}

		private bool ValidateDetachInteractServer(HandheldItemController requester)
		{
			PhysicsPlayerController physicsPlayerController = ((requester != null) ? requester.GetComponent<PhysicsPlayerController>() : null);
			if (!base.IsServer || physicsPlayerController == null)
			{
				return false;
			}
			Vector3 serverEyePosition = physicsPlayerController.ServerEyePosition;
			Vector3 vector = physicsPlayerController.ServerViewRotation * Vector3.forward;
			if (!IsFinite(serverEyePosition) || !IsFinite(vector) || !Physics.Raycast(serverEyePosition, vector, out var hitInfo, maximumDetachDistance, interactionLayers, QueryTriggerInteraction.Ignore))
			{
				return false;
			}
			if (hitInfo.collider != null)
			{
				return hitInfo.collider.GetComponentInParent<LadderItem>() == this;
			}
			return false;
		}

		private bool TryValidateHeldRequester(NetworkObjectReference holderReference, ulong sender, out HandheldItemController holder, out string rejection)
		{
			holder = null;
			rejection = "Invalid ladder user";
			if (!holderReference.TryGet(out var networkObject) || networkObject == null || !networkObject.IsSpawned || networkObject.OwnerClientId != sender || !networkObject.TryGetComponent<HandheldItemController>(out holder) || !holder.IsSpawned || !IsHeldBy(sender, base.PickupHand) || holder.GetHeldItem(base.PickupHand) != this)
			{
				return false;
			}
			if (!holder.IsServerPrimaryUseHandFree(this))
			{
				rejection = "The ladder requires both hands";
				return false;
			}
			rejection = string.Empty;
			return true;
		}

		private bool TryValidateAttachTargetServer(HandheldItemController holder, NetworkObjectReference targetReference, int pointIndex, out NetworkObject targetObject, out GrabbableBody targetBody, out Pose deployedPose, out Vector3 topPoint, out string rejection)
		{
			targetObject = null;
			targetBody = null;
			deployedPose = default;
			topPoint = default;
			rejection = "Look at a visible side of a block";
			if (!targetReference.TryGet(out targetObject) || targetObject == null || !targetObject.IsSpawned || !targetObject.TryGetComponent<GrabbableBody>(out targetBody) || targetBody.Body == null || ObjectiveCriticalProp.IsProtected(targetBody) || pointIndex < 0 || pointIndex >= targetBody.PointCount)
			{
				return false;
			}
			GrabPointSet component = targetBody.GetComponent<GrabPointSet>();
			if (component == null || !component.IsSidePoint(pointIndex))
			{
				return false;
			}
			PhysicsPlayerController component2 = holder.GetComponent<PhysicsPlayerController>();
			if (component2 == null)
			{
				return false;
			}
			Vector3 serverEyePosition = component2.ServerEyePosition;
			Vector3 vector = component2.ServerViewRotation * Vector3.forward;
			if (!IsFinite(serverEyePosition) || !IsFinite(vector) || !TryGetFirstSideSurface(new Ray(serverEyePosition, vector), aimAssistRadius + 0.06f, maximumAttachDistance + 0.75f, holder.transform, out var targetObject2, out var targetBody2, out var pointIndex2, out var topEdgePoint, out var sideNormal) || targetObject2 != targetObject || targetBody2 != targetBody || component.GetFace(pointIndex2) != component.GetFace(pointIndex))
			{
				rejection = "Look directly at a visible side of the block within reach";
				return false;
			}
			if (!TryBuildDeploymentPose(topEdgePoint, sideNormal, serverEyePosition, targetBody, out deployedPose, out topPoint, out var support))
			{
				rejection = "The ladder cannot hang from that point";
				return false;
			}
			if (!HasDeploymentClearance(deployedPose, topPoint, targetBody, support))
			{
				rejection = "The ladder is blocked along its deployed path";
				return false;
			}
			return true;
		}

		private AttachCandidate FindOwnerAttachCandidate(HandheldItemController holder)
		{
			if (!holder.TryGetViewPose(authoritativeServerPose: false, out var pose))
			{
				return default;
			}
			Ray ray = new Ray(pose.position, pose.rotation * Vector3.forward);
			if (!TryGetFirstSideSurface(ray, aimAssistRadius, maximumAttachDistance, holder.transform, out var targetObject, out var targetBody, out var pointIndex, out var topEdgePoint, out var sideNormal) || !TryBuildDeploymentPose(topEdgePoint, sideNormal, ray.origin, targetBody, out var pose2, out var topPoint, out var support) || !HasDeploymentClearance(pose2, topPoint, targetBody, support))
			{
				return default;
			}
			return new AttachCandidate
			{
				TargetObject = targetObject,
				Body = targetBody,
				PointIndex = pointIndex,
				Point = topEdgePoint,
				Normal = sideNormal,
				LadderPose = pose2,
				TopPoint = topPoint,
				Score = Vector3.Distance(ray.origin, topEdgePoint)
			};
		}

		private bool TryGetFirstSideSurface(Ray ray, float radius, float distance, Transform ignoredPlayer, out NetworkObject targetObject, out GrabbableBody targetBody, out int pointIndex, out Vector3 topEdgePoint, out Vector3 sideNormal)
		{
			targetObject = null;
			targetBody = null;
			pointIndex = -1;
			topEdgePoint = default;
			sideNormal = default;
			if (!IsFinite(ray.origin) || !IsFinite(ray.direction) || ray.direction.sqrMagnitude < 0.0001f)
			{
				return false;
			}
			RaycastHit[] array = Physics.SphereCastAll(ray, Mathf.Max(0.001f, radius), Mathf.Max(0.05f, distance), interactionLayers, QueryTriggerInteraction.Ignore);
			Array.Sort(array, (RaycastHit left, RaycastHit right) => left.distance.CompareTo(right.distance));
			for (int num = 0; num < array.Length; num++)
			{
				Collider collider = array[num].collider;
				if (!(collider == null) && !(collider.transform == base.transform) && !collider.transform.IsChildOf(base.transform) && (!(ignoredPlayer != null) || (!(collider.transform == ignoredPlayer) && !collider.transform.IsChildOf(ignoredPlayer))))
				{
					targetBody = collider.GetComponentInParent<GrabbableBody>();
					targetObject = ((targetBody != null) ? targetBody.GetComponent<NetworkObject>() : null);
					GrabPointSet grabPointSet = ((targetBody != null) ? targetBody.GetComponent<GrabPointSet>() : null);
					if (targetBody == null || targetBody.Body == null || targetObject == null || !targetObject.IsSpawned || ObjectiveCriticalProp.IsProtected(targetBody) || grabPointSet == null || grabPointSet.SourceCollider == null)
					{
						targetObject = null;
						targetBody = null;
						return false;
					}
					return TryBuildTopOfSideAnchor(grabPointSet, array[num].point, array[num].normal, out pointIndex, out topEdgePoint, out sideNormal);
				}
			}
			return false;
		}

		private static bool TryBuildTopOfSideAnchor(GrabPointSet points, Vector3 hitPoint, Vector3 hitNormal, out int pointIndex, out Vector3 topEdgePoint, out Vector3 sideNormal)
		{
			pointIndex = -1;
			topEdgePoint = default;
			sideNormal = default;
			BoxCollider boxCollider = ((points != null) ? points.SourceCollider : null);
			if (boxCollider == null || !IsFinite(hitPoint) || !IsFinite(hitNormal))
			{
				return false;
			}
			Transform transform = boxCollider.transform;
			Vector3 rhs = hitNormal;
			rhs.y = 0f;
			if (rhs.sqrMagnitude < 0.0004f)
			{
				Vector3 vector = boxCollider.size * 0.5f;
				Vector3 vector2 = transform.InverseTransformPoint(hitPoint) - boxCollider.center;
				rhs = transform.TransformDirection(new Vector3((vector.x > 0.0001f) ? (vector2.x / vector.x) : 0f, (vector.y > 0.0001f) ? (vector2.y / vector.y) : 0f, (vector.z > 0.0001f) ? (vector2.z / vector.z) : 0f));
				rhs.y = 0f;
			}
			if (rhs.sqrMagnitude < 0.0001f)
			{
				return false;
			}
			rhs.Normalize();
			int num = -1;
			float num2 = 0f;
			float num3 = 0.2f;
			for (int i = 0; i < 3; i++)
			{
				for (int j = -1; j <= 1; j += 2)
				{
					Vector3 zero = Vector3.zero;
					zero[i] = j;
					Vector3 normalized = transform.TransformDirection(zero).normalized;
					if (!(Mathf.Abs(normalized.y) > 0.5f))
					{
						float num4 = Vector3.Dot(normalized, rhs);
						if (num4 > num3)
						{
							num3 = num4;
							num = i;
							num2 = j;
						}
					}
				}
			}
			if (num < 0)
			{
				return false;
			}
			Vector3 vector3 = boxCollider.size * 0.5f;
			Vector3 vector4 = transform.InverseTransformPoint(hitPoint) - boxCollider.center;
			vector4[num] = vector3[num] * num2;
			int num5 = (num + 1) % 3;
			int num6 = (num + 2) % 3;
			Vector3 zero2 = Vector3.zero;
			zero2[num5] = 1f;
			Vector3 zero3 = Vector3.zero;
			zero3[num6] = 1f;
			float num7 = Vector3.Dot(transform.TransformDirection(zero2).normalized, Vector3.up);
			float num8 = Vector3.Dot(transform.TransformDirection(zero3).normalized, Vector3.up);
			int num9 = ((Mathf.Abs(num7) >= Mathf.Abs(num8)) ? num5 : num6);
			int index = ((num9 == num5) ? num6 : num5);
			float num10 = ((((num9 == num5) ? num7 : num8) >= 0f) ? 1f : (-1f));
			vector4[num9] = vector3[num9] * num10;
			vector4[index] = Mathf.Clamp(vector4[index], (0f - vector3[index]) * 0.82f, vector3[index] * 0.82f);
			topEdgePoint = transform.TransformPoint(boxCollider.center + vector4);
			Vector3 zero4 = Vector3.zero;
			zero4[num] = num2;
			sideNormal = transform.TransformDirection(zero4).normalized;
			BoxGrabFace boxGrabFace = FaceFromAxis(num, num2);
			pointIndex = (int)boxGrabFace * 9 + 4;
			if (pointIndex >= 0 && pointIndex < points.Count && IsFinite(topEdgePoint))
			{
				return IsFinite(sideNormal);
			}
			return false;
		}

		private static BoxGrabFace FaceFromAxis(int axis, float sign)
		{
			switch (axis)
			{
			case 0:
				if (!(sign > 0f))
				{
					return BoxGrabFace.NegativeX;
				}
				return BoxGrabFace.PositiveX;
			case 1:
				if (!(sign > 0f))
				{
					return BoxGrabFace.NegativeY;
				}
				return BoxGrabFace.PositiveY;
			default:
				if (!(sign > 0f))
				{
					return BoxGrabFace.NegativeZ;
				}
				return BoxGrabFace.PositiveZ;
			}
		}

		private bool TryBuildDeploymentPose(Vector3 point, Vector3 normal, Vector3 viewerPosition, GrabbableBody targetBody, out Pose pose, out Vector3 topPoint, out DeploymentSupport support)
		{
			pose = default;
			topPoint = default;
			support = default;
			if (!IsFinite(point) || !IsFinite(normal) || normal.sqrMagnitude < 0.0001f)
			{
				return false;
			}
			normal.Normalize();
			Vector3 vector = Vector3.ProjectOnPlane(normal, Vector3.up);
			if (vector.sqrMagnitude < 0.0001f)
			{
				vector = Vector3.ProjectOnPlane(viewerPosition - point, Vector3.up);
			}
			if (vector.sqrMagnitude < 0.0001f)
			{
				vector = Vector3.forward;
			}
			vector.Normalize();
			float num = Mathf.Max(0.5f, GetEffectiveLadderLength());
			float outwardRun = Mathf.Clamp(bottomOutwardLean, 0f, num - 0.001f);
			float verticalDrop = Mathf.Sqrt(Mathf.Max(0f, num * num - outwardRun * outwardRun));
			topPoint = point + normal * topSurfaceOffset;
			if (!TryResolveGroundAwareDimensions(topPoint, vector, num, outwardRun, targetBody, out outwardRun, out verticalDrop, out support, out var supportBlocksPlacement))
			{
				if (supportBlocksPlacement)
				{
					return false;
				}
				support = default;
			}
			Vector3 vector2 = (Vector3.up * verticalDrop - vector * outwardRun) / num;
			vector2.Normalize();
			Vector3 normalized = Vector3.ProjectOnPlane(vector, vector2).normalized;
			if (normalized.sqrMagnitude < 0.0001f)
			{
				return false;
			}
			Quaternion quaternion = Quaternion.LookRotation(normalized, vector2);
			Vector3 vector3 = Vector3.Scale(topLocalAnchor, base.transform.lossyScale);
			Vector3 vector4 = topPoint - quaternion * vector3;
			if (!IsFinite(vector4) || !IsFinite(quaternion))
			{
				return false;
			}
			pose = new Pose(vector4, quaternion);
			return true;
		}

		private bool TryResolveGroundAwareDimensions(Vector3 topPoint, Vector3 outward, float length, float preferredOutwardRun, GrabbableBody targetBody, out float outwardRun, out float verticalDrop, out DeploymentSupport support, out bool supportBlocksPlacement)
		{
			outwardRun = Mathf.Clamp(preferredOutwardRun, 0f, Mathf.Max(0f, length - 0.001f));
			verticalDrop = Mathf.Sqrt(Mathf.Max(0f, length * length - outwardRun * outwardRun));
			support = default;
			supportBlocksPlacement = false;
			float num = outwardRun;
			bool flag = false;
			for (int i = 0; i < 4; i++)
			{
				if (!TryProbeSupportingFloor(topPoint, outward, num, length, targetBody, out var support2))
				{
					supportBlocksPlacement = flag;
					return false;
				}
				float availableVerticalDrop = Vector3.Dot(topPoint - support2.Point, Vector3.up) - 0.08f;
				if (!TrySolveGroundAwareDimensions(length, preferredOutwardRun, availableVerticalDrop, 0.35f, out var outwardRun2, out var verticalDrop2))
				{
					supportBlocksPlacement = true;
					return false;
				}
				float num2 = Mathf.Sqrt(Mathf.Max(0f, length * length - preferredOutwardRun * preferredOutwardRun));
				if (verticalDrop2 >= num2 - 0.001f)
				{
					return false;
				}
				flag = true;
				outwardRun = outwardRun2;
				verticalDrop = verticalDrop2;
				support = support2;
				if (Mathf.Abs(num - outwardRun2) <= 0.005f)
				{
					return true;
				}
				num = outwardRun2;
			}
			if (!TryProbeSupportingFloor(topPoint, outward, outwardRun, length, targetBody, out var support3))
			{
				supportBlocksPlacement = flag;
				return false;
			}
			float availableVerticalDrop2 = Vector3.Dot(topPoint - support3.Point, Vector3.up) - 0.08f;
			if (!TrySolveGroundAwareDimensions(length, preferredOutwardRun, availableVerticalDrop2, 0.35f, out outwardRun, out verticalDrop))
			{
				supportBlocksPlacement = true;
				return false;
			}
			support = support3;
			return true;
		}

		private static bool TrySolveGroundAwareDimensions(float length, float preferredOutwardRun, float availableVerticalDrop, float minimumVerticalDrop, out float outwardRun, out float verticalDrop)
		{
			outwardRun = 0f;
			verticalDrop = 0f;
			if (!float.IsFinite(length) || !float.IsFinite(preferredOutwardRun) || !float.IsFinite(availableVerticalDrop) || !float.IsFinite(minimumVerticalDrop) || length <= 0.001f)
			{
				return false;
			}
			preferredOutwardRun = Mathf.Clamp(preferredOutwardRun, 0f, length - 0.001f);
			float num = Mathf.Sqrt(Mathf.Max(0f, length * length - preferredOutwardRun * preferredOutwardRun));
			if (availableVerticalDrop >= num)
			{
				outwardRun = preferredOutwardRun;
				verticalDrop = num;
				return true;
			}
			float num2 = Mathf.Clamp(minimumVerticalDrop, 0.001f, length);
			if (availableVerticalDrop < num2)
			{
				return false;
			}
			verticalDrop = Mathf.Clamp(availableVerticalDrop, num2, length);
			outwardRun = Mathf.Sqrt(Mathf.Max(0f, length * length - verticalDrop * verticalDrop));
			if (float.IsFinite(outwardRun))
			{
				return float.IsFinite(verticalDrop);
			}
			return false;
		}

		private bool TryProbeSupportingFloor(Vector3 topPoint, Vector3 outward, float outwardRun, float length, GrabbableBody targetBody, out DeploymentSupport support)
		{
			support = default;
			Vector3 origin = topPoint + outward * outwardRun + Vector3.up * 0.2f;
			float maxDistance = length + 0.2f + 0.75f;
			int num = Physics.RaycastNonAlloc(origin, Vector3.down, supportProbeHits, maxDistance, interactionLayers, QueryTriggerInteraction.Ignore);
			float num2 = float.MaxValue;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = supportProbeHits[i];
				supportProbeHits[i] = default;
				Collider collider = raycastHit.collider;
				if (IsValidSupportingFloor(collider, raycastHit.normal, targetBody) && !(raycastHit.distance >= num2))
				{
					num2 = raycastHit.distance;
					support = new DeploymentSupport
					{
						Collider = collider,
						Point = raycastHit.point,
						Normal = raycastHit.normal.normalized
					};
				}
			}
			return support.Valid;
		}

		private bool IsValidSupportingFloor(Collider collider, Vector3 surfaceNormal, GrabbableBody targetBody)
		{
			if (collider == null || !IsFinite(surfaceNormal) || Vector3.Dot(surfaceNormal.normalized, Vector3.up) < 0.65f || collider.transform == base.transform || collider.transform.IsChildOf(base.transform))
			{
				return false;
			}
			if ((targetBody != null && (collider.attachedRigidbody == targetBody.Body || collider.transform == targetBody.transform || collider.transform.IsChildOf(targetBody.transform))) || collider.GetComponentInParent<PhysicsPlayerController>() != null || collider.GetComponentInParent<HandheldItem>() != null)
			{
				return false;
			}
			Rigidbody attachedRigidbody = collider.attachedRigidbody;
			if (!(attachedRigidbody == null))
			{
				return attachedRigidbody.isKinematic;
			}
			return true;
		}

		private bool TryBuildOwnerFallbackPreview(HandheldItemController holder, out Pose pose, out Vector3 topPoint, out Vector3 normal)
		{
			pose = default;
			topPoint = default;
			normal = Vector3.up;
			if (!holder.TryGetViewPose(authoritativeServerPose: false, out var pose2))
			{
				return false;
			}
			Vector3 vector = pose2.rotation * Vector3.forward;
			Vector3 point;
			if (Physics.Raycast(pose2.position, vector, out var hitInfo, maximumAttachDistance, interactionLayers, QueryTriggerInteraction.Ignore))
			{
				point = hitInfo.point;
				normal = hitInfo.normal;
			}
			else
			{
				point = pose2.position + vector * Mathf.Min(4f, maximumAttachDistance);
				normal = -vector;
			}
			DeploymentSupport support;
			return TryBuildDeploymentPose(point, normal, pose2.position, null, out pose, out topPoint, out support);
		}

		private bool HasDeploymentClearance(Pose pose, Vector3 topPoint, GrabbableBody targetBody, DeploymentSupport support)
		{
			if (!IsFinite(pose.position) || !IsFinite(pose.rotation) || !IsFinite(topPoint))
			{
				return false;
			}
			float effectiveLadderLength = GetEffectiveLadderLength();
			float num = Mathf.Clamp(topContactAllowance, 0.05f, effectiveLadderLength * 0.35f);
			float num2 = Mathf.Clamp(bottomContactAllowance, 0f, Mathf.Max(0f, effectiveLadderLength - num - 0.05f));
			Vector3 vector = pose.rotation * Vector3.up;
			Vector3 vector2 = new Vector3(previewWidth * 0.5f + deploymentClearancePadding, 0f, deploymentClearanceDepth * 0.5f + deploymentClearancePadding);
			if (support.Valid)
			{
				Vector3 lhs = pose.rotation * Vector3.right;
				Vector3 lhs2 = pose.rotation * Vector3.forward;
				Vector3 normalized = support.Normal.normalized;
				float num3 = Vector3.Dot(vector, normalized);
				if (num3 <= 0.001f)
				{
					return false;
				}
				float num4 = Mathf.Abs(Vector3.Dot(lhs, normalized)) * vector2.x + Mathf.Abs(Vector3.Dot(lhs2, normalized)) * vector2.z;
				float num5 = Vector3.Dot(topPoint - vector * effectiveLadderLength - support.Point, normalized);
				float num6 = Mathf.Max(0f, (num4 + 0.01f - num5) / num3);
				num2 = Mathf.Clamp(Mathf.Max(num2, num6 + 0.02f), 0f, Mathf.Max(0f, effectiveLadderLength - num - 0.05f));
			}
			float num7 = effectiveLadderLength - num - num2;
			if (num7 > 0.04f)
			{
				Vector3 center = topPoint - vector * (num + num7 * 0.5f);
				Vector3 halfExtents = new Vector3(vector2.x, num7 * 0.5f, vector2.z);
				if (IsDeploymentBoxBlocked(center, halfExtents, pose.rotation, targetBody, allowTargetContact: false, support, allowSupportContact: false))
				{
					return false;
				}
			}
			if (num2 > 0.04f)
			{
				Vector3 center2 = topPoint - vector * effectiveLadderLength + vector * (num2 * 0.5f);
				Vector3 halfExtents2 = new Vector3(vector2.x, num2 * 0.5f, vector2.z);
				if (IsDeploymentBoxBlocked(center2, halfExtents2, pose.rotation, targetBody, allowTargetContact: false, support, support.Valid))
				{
					return false;
				}
			}
			Vector3 center3 = topPoint - vector * (num * 0.5f);
			Vector3 halfExtents3 = new Vector3(vector2.x, num * 0.5f, vector2.z);
			return !IsDeploymentBoxBlocked(center3, halfExtents3, pose.rotation, targetBody, allowTargetContact: true, support, allowSupportContact: false);
		}

		private bool IsDeploymentBoxBlocked(Vector3 center, Vector3 halfExtents, Quaternion rotation, GrabbableBody targetBody, bool allowTargetContact, DeploymentSupport support, bool allowSupportContact)
		{
			int num = Physics.OverlapBoxNonAlloc(center, halfExtents, deploymentClearanceHits, rotation, interactionLayers, QueryTriggerInteraction.Ignore);
			bool result = num >= deploymentClearanceHits.Length;
			for (int i = 0; i < num; i++)
			{
				Collider collider = deploymentClearanceHits[i];
				deploymentClearanceHits[i] = null;
				if (collider == null || collider.attachedRigidbody == base.Body || collider.transform == base.transform || collider.transform.IsChildOf(base.transform))
				{
					continue;
				}
				bool flag = targetBody != null && (collider.attachedRigidbody == targetBody.Body || collider.transform == targetBody.transform || collider.transform.IsChildOf(targetBody.transform));
				if (!(allowTargetContact & flag))
				{
					bool flag2 = support.Valid && (collider == support.Collider || (support.Collider.attachedRigidbody != null && collider.attachedRigidbody == support.Collider.attachedRigidbody));
					if (!(allowSupportContact & flag2))
					{
						return true;
					}
				}
			}
			return result;
		}

		private void CaptureServerAttachmentFrame(GrabbableBody targetBody, Pose deployedPose, Vector3 topPoint)
		{
			if (targetBody == null || targetBody.Body == null)
			{
				hasServerAttachmentFrame = false;
				return;
			}
			Transform transform = targetBody.Body.transform;
			serverTargetLocalTopPoint = transform.InverseTransformPoint(topPoint);
			serverTargetLocalLadderRotation = Quaternion.Inverse(transform.rotation) * deployedPose.rotation;
			hasServerAttachmentFrame = IsFinite(serverTargetLocalTopPoint) && IsFinite(serverTargetLocalLadderRotation);
		}

		private void FollowAttachedTargetServer()
		{
			if (!base.IsServer || base.Body == null || serverTargetBody == null || serverTargetBody.Body == null || !hasServerAttachmentFrame)
			{
				return;
			}
			Transform obj = serverTargetBody.Body.transform;
			Quaternion quaternion = obj.rotation * serverTargetLocalLadderRotation;
			Vector3 vector = obj.TransformPoint(serverTargetLocalTopPoint);
			Vector3 vector2 = Vector3.Scale(topLocalAnchor, base.transform.lossyScale);
			Vector3 vector3 = vector - quaternion * vector2;
			if (IsFinite(vector3) && IsFinite(quaternion))
			{
				if (!base.Body.isKinematic)
				{
					base.Body.linearVelocity = Vector3.zero;
					base.Body.angularVelocity = Vector3.zero;
					base.Body.isKinematic = true;
				}
				base.Body.MovePosition(vector3);
				base.Body.MoveRotation(quaternion);
			}
		}

		private void SetTargetCollisionIgnored(bool ignored)
		{
			if (ignored)
			{
				serverTargetColliders = ((serverTargetBody != null) ? serverTargetBody.GetComponentsInChildren<Collider>(includeInactive: true) : Array.Empty<Collider>());
			}
			for (int i = 0; i < deployedCollisionColliders.Length; i++)
			{
				Collider collider = deployedCollisionColliders[i];
				if (collider == null)
				{
					continue;
				}
				for (int j = 0; j < serverTargetColliders.Length; j++)
				{
					Collider collider2 = serverTargetColliders[j];
					if (collider2 != null && collider2 != collider)
					{
						Physics.IgnoreCollision(collider, collider2, ignored);
					}
				}
			}
			if (!ignored)
			{
				serverTargetColliders = Array.Empty<Collider>();
			}
		}

		private void CreateAttachmentProxyServer(Pose ladderPose)
		{
			DestroyAttachmentProxyServer();
			if (serverTargetBody == null || serverTargetBody.Body == null || deployedCollisionColliders == null || !serverTargetBody.Body.isKinematic)
			{
				return;
			}
			bool flag = false;
			Bounds bounds = default;
			Quaternion quaternion = Quaternion.Inverse(ladderPose.rotation);
			for (int i = 0; i < deployedCollisionColliders.Length; i++)
			{
				Collider collider = deployedCollisionColliders[i];
				if (!(collider == null))
				{
					Vector3 lossyScale = collider.transform.lossyScale;
					Vector3 vector;
					Vector3 size;
					if (collider is BoxCollider boxCollider)
					{
						vector = boxCollider.transform.TransformPoint(boxCollider.center);
						size = Vector3.Scale(boxCollider.size, Abs(lossyScale));
					}
					else if (collider is CapsuleCollider capsuleCollider)
					{
						vector = capsuleCollider.transform.TransformPoint(capsuleCollider.center);
						float num = capsuleCollider.radius * 2f * Mathf.Max(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.z));
						float num2 = Mathf.Max(capsuleCollider.height * Mathf.Abs(lossyScale.y), num);
						size = capsuleCollider.direction switch
						{
							0 => new Vector3(num2, num, num), 
							2 => new Vector3(num, num, num2), 
							_ => new Vector3(num, num2, num), 
						};
					}
					else
					{
						vector = collider.bounds.center;
						size = collider.bounds.size;
					}
					Vector3 center = quaternion * (vector - ladderPose.position);
					Bounds bounds2 = new Bounds(center, size);
					if (!flag)
					{
						bounds = bounds2;
						flag = true;
					}
					else
					{
						bounds.Encapsulate(bounds2);
					}
				}
			}
			if (!flag)
			{
				return;
			}
			serverAttachmentProxy = new GameObject("Ladder Attachment Collision Proxy");
			Transform obj = serverAttachmentProxy.transform;
			obj.SetParent(serverTargetBody.Body.transform, worldPositionStays: false);
			obj.SetPositionAndRotation(ladderPose.position, ladderPose.rotation);
			serverAttachmentProxy.layer = serverTargetBody.gameObject.layer;
			BoxCollider boxCollider2 = serverAttachmentProxy.AddComponent<BoxCollider>();
			boxCollider2.center = bounds.center;
			boxCollider2.size = bounds.size;
			Collider collider2 = base.PickupCollider;
			if (collider2 != null)
			{
				boxCollider2.sharedMaterial = collider2.sharedMaterial;
			}
			Collider[] componentsInChildren = GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider collider3 in componentsInChildren)
			{
				if (collider3 != null && !collider3.isTrigger)
				{
					Physics.IgnoreCollision(boxCollider2, collider3, ignore: true);
				}
			}
		}

		private static Vector3 Abs(Vector3 value)
		{
			return new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
		}

		private void DestroyAttachmentProxyServer()
		{
			if (!(serverAttachmentProxy == null))
			{
				UnityEngine.Object.Destroy(serverAttachmentProxy);
				serverAttachmentProxy = null;
			}
		}

		private void CleanupDeploymentServer()
		{
			if (cleaningUp)
			{
				return;
			}
			cleaningUp = true;
			try
			{
				UnsubscribeTargetReset();
				SetTargetCollisionIgnored(ignored: false);
				DestroyAttachmentProxyServer();
				serverTargetBody = null;
				serverTargetPointIndex = -1;
				hasServerAttachmentFrame = false;
				ReleaseAllClimbersServer();
				lastServerClimbSequences.Clear();
			}
			finally
			{
				cleaningUp = false;
			}
		}

		private bool EnsureServerTarget()
		{
			if (serverTargetBody != null && serverTargetPointIndex >= 0 && serverTargetPointIndex < serverTargetBody.PointCount)
			{
				return true;
			}
			ReplicatedLadderState value = replicatedLadder.Value;
			if (value.Phase != LadderItemPhase.Deployed || !value.TargetObject.TryGet(out var networkObject) || networkObject == null || !networkObject.IsSpawned || !networkObject.TryGetComponent<GrabbableBody>(out serverTargetBody) || value.TargetPointIndex < 0 || value.TargetPointIndex >= serverTargetBody.PointCount)
			{
				serverTargetBody = null;
				serverTargetPointIndex = -1;
				return false;
			}
			serverTargetPointIndex = value.TargetPointIndex;
			if (!hasServerAttachmentFrame && serverTargetBody.Body != null)
			{
				Vector3 topPoint = base.transform.TransformPoint(topLocalAnchor);
				CaptureServerAttachmentFrame(serverTargetBody, new Pose(base.transform.position, base.transform.rotation), topPoint);
				SetTargetCollisionIgnored(ignored: true);
			}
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
			if (subscribedToTargetReset && serverTargetBody != null)
			{
				serverTargetBody.ResetPerformed -= HandleTargetReset;
			}
			subscribedToTargetReset = false;
		}

		private void HandleTargetReset()
		{
			if (base.IsServer && !cleaningUp && IsAttached)
			{
				ReturnDeployedToWorldServer();
			}
		}

		private void UpdateLocalClimbInput()
		{
			if (!base.IsSpawned || !base.IsClient || base.NetworkManager == null || base.NetworkManager.LocalClient == null || base.NetworkManager.LocalClient.PlayerObject == null)
			{
				ClearLocalClimbState();
				return;
			}
			NetworkObject playerObject = base.NetworkManager.LocalClient.PlayerObject;
			PhysicsPlayerController component = playerObject.GetComponent<PhysicsPlayerController>();
			float num = 0f;
			bool flag = IsAttached && component != null && component.IsOwner && component.AcceptGameplayInput && IsPlayerInsideClimbRegion(component, 0.08f) && IsOwnerFacingLadder(component);
			if (flag)
			{
				LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
				Keyboard current = Keyboard.current;
				bool flag2 = ((instance != null) ? instance.IsBindingPressed(GameBindingAction.MoveForward) : (current?.wKey.isPressed ?? false));
				bool num2 = ((instance != null) ? instance.IsBindingPressed(GameBindingAction.MoveBackward) : (current?.sKey.isPressed ?? false));
				if (flag2)
				{
					num++;
				}
				if (num2)
				{
					num--;
				}
			}
			bool flag3 = false;
			if (flag && Mathf.Abs(num) >= 0.05f && !localClimbEngaged)
			{
				localClimbEngaged = true;
				flag3 = true;
			}
			else if (!flag && localClimbEngaged)
			{
				localClimbEngaged = false;
				flag3 = true;
			}
			if (!localClimbEngaged)
			{
				num = 0f;
			}
			float unscaledTime = Time.unscaledTime;
			bool flag4 = !Mathf.Approximately(num, lastLocalClimbInput);
			bool flag5 = localClimbEngaged && unscaledTime >= nextLocalClimbSendTime;
			if (flag3 || flag4 || flag5)
			{
				lastLocalClimbInput = num;
				nextLocalClimbSendTime = unscaledTime + 1f / Mathf.Max(10f, climbInputSendRate);
				SubmitClimbInputServerRpc(new NetworkObjectReference(playerObject), num, ++localClimbSequence);
			}
		}

		private void ClearLocalClimbState()
		{
			lastLocalClimbInput = 0f;
			nextLocalClimbSendTime = 0f;
			localClimbEngaged = false;
		}

		private void TickServerClimbers()
		{
			if (serverClimbCommands.Count == 0)
			{
				return;
			}
			double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
			expiredClimbers.Clear();
			foreach (KeyValuePair<ulong, ServerClimbCommand> serverClimbCommand in serverClimbCommands)
			{
				ServerClimbCommand value = serverClimbCommand.Value;
				if (value == null || value.Player == null || !value.Player.IsSpawned || !ActiveServerClimbs.TryGetValue(serverClimbCommand.Key, out var value2) || value2 != this || num - value.UpdatedAt > (double)climbCommandTimeout || !CanPlayerClimbServer(value.Player, serverClimbRegionTolerance))
				{
					expiredClimbers.Add(serverClimbCommand.Key);
				}
				else
				{
					ApplyClimbForceServer(value.Player, value.Input);
				}
			}
			for (int i = 0; i < expiredClimbers.Count; i++)
			{
				ReleaseClimberServer(expiredClimbers[i]);
			}
		}

		private bool TryClaimClimberServer(PhysicsPlayerController player)
		{
			if (!base.IsServer || player == null || !player.IsSpawned)
			{
				return false;
			}
			double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
			if (ServerClimbReclaimAllowedAt.TryGetValue(player.OwnerClientId, out var value))
			{
				if (num < value)
				{
					return false;
				}
				ServerClimbReclaimAllowedAt.Remove(player.OwnerClientId);
			}
			if (TryGetActiveServerClimb(player, out var ladder))
			{
				return ladder == this;
			}
			if (IndoorStageRope.IsPlayerClimbingServer(player))
			{
				return false;
			}
			ActiveServerClimbs[player.OwnerClientId] = this;
			player.ServerSetExternallyDriven(driven: true);
			return true;
		}

		private void ReleaseClimberServer(ulong clientId)
		{
			PhysicsPlayerController physicsPlayerController = null;
			if (serverClimbCommands.TryGetValue(clientId, out var value) && value != null)
			{
				physicsPlayerController = value.Player;
			}
			if (physicsPlayerController == null && base.NetworkManager != null && base.NetworkManager.ConnectedClients.TryGetValue(clientId, out var value2) && value2.PlayerObject != null)
			{
				physicsPlayerController = value2.PlayerObject.GetComponent<PhysicsPlayerController>();
			}
			serverClimbCommands.Remove(clientId);
			if (ActiveServerClimbs.TryGetValue(clientId, out var value3) && value3 == this)
			{
				ActiveServerClimbs.Remove(clientId);
				physicsPlayerController?.ServerSetExternallyDriven(driven: false);
			}
		}

		private void ReleaseAllClimbersServer()
		{
			expiredClimbers.Clear();
			foreach (KeyValuePair<ulong, LadderItem> activeServerClimb in ActiveServerClimbs)
			{
				if (activeServerClimb.Value == this)
				{
					expiredClimbers.Add(activeServerClimb.Key);
				}
			}
			for (int i = 0; i < expiredClimbers.Count; i++)
			{
				ActiveServerClimbs.Remove(expiredClimbers[i]);
			}
			serverClimbCommands.Clear();
			expiredClimbers.Clear();
		}

		private void JumpOffServer(PhysicsPlayerController player, float jumpVelocity)
		{
			if (!(player == null) && !(player.Body == null))
			{
				Rigidbody rigidbody = player.Body;
				Vector3 up = Vector3.up;
				Vector3 vector = Vector3.ProjectOnPlane(base.transform.forward, up).normalized;
				if (vector.sqrMagnitude < 0.0001f)
				{
					vector = Vector3.ProjectOnPlane(base.transform.up, up).normalized;
				}
				if (vector.sqrMagnitude < 0.0001f)
				{
					vector = Vector3.forward;
				}
				float num = ((Vector3.Dot(rigidbody.worldCenterOfMass - base.transform.position, vector) >= 0f) ? 1f : (-1f));
				Vector3 vector2 = vector * num;
				ReleaseClimberServer(player.OwnerClientId);
				double num2 = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
				ServerClimbReclaimAllowedAt[player.OwnerClientId] = num2 + (double)jumpRegrabDelay;
				player.ServerCommandVelocity(up * Mathf.Max(0f, jumpVelocity) + vector2 * jumpOffPush);
			}
		}

		private bool CanPlayerClimbServer(PhysicsPlayerController player, float tolerance)
		{
			if (!base.IsServer || !IsAttached || player == null || player.Body == null || player.IsBodyHeldKinematic || !IsPlayerInsideClimbRegion(player, tolerance) || !IsPlayerFacingLadder(player))
			{
				return false;
			}
			TwoHandGrabController component = player.GetComponent<TwoHandGrabController>();
			if (component != null && (component.IsBeingCarriedServer || component.IsCarryingPlayerServer))
			{
				return false;
			}
			HumanCraneController component2 = player.GetComponent<HumanCraneController>();
			if (!(component2 == null))
			{
				if (!component2.IsMountedServer)
				{
					return !component2.HasMountedRider;
				}
				return false;
			}
			return true;
		}

		private bool IsPlayerInsideClimbRegion(PhysicsPlayerController player, float tolerance)
		{
			if (player == null || player.Body == null)
			{
				return false;
			}
			Vector3 worldCenterOfMass = player.Body.worldCenterOfMass;
			float num = Mathf.Max(0f, GetTiltAwarePerpendicularOffset() - climbSurfaceOffset);
			if (climbVolume != null)
			{
				Vector3 vector = climbVolume.transform.InverseTransformPoint(worldCenterOfMass) - climbVolume.center;
				Vector3 vector2 = climbVolume.size * 0.5f;
				Vector3 lossyScale = climbVolume.transform.lossyScale;
				Vector3 vector3 = new Vector3(tolerance / Mathf.Max(0.001f, Mathf.Abs(lossyScale.x)), tolerance / Mathf.Max(0.001f, Mathf.Abs(lossyScale.y)), (tolerance + num) / Mathf.Max(0.001f, Mathf.Abs(lossyScale.z)));
				if (Mathf.Abs(vector.x) <= vector2.x + vector3.x && Mathf.Abs(vector.y) <= vector2.y + vector3.y)
				{
					return Mathf.Abs(vector.z) <= vector2.z + vector3.z;
				}
				return false;
			}
			Vector3 vector4 = base.transform.InverseTransformPoint(worldCenterOfMass);
			float y = topLocalAnchor.y;
			float num2 = y - GetEffectiveLadderLength();
			if (vector4.y >= num2 - tolerance && vector4.y <= y + tolerance && Mathf.Abs(vector4.x) <= previewWidth * 0.75f + tolerance)
			{
				return Mathf.Abs(vector4.z) <= climbSurfaceOffset + 0.45f + tolerance + num;
			}
			return false;
		}

		private float GetTiltAwarePerpendicularOffset()
		{
			Vector3 up = base.transform.up;
			float num = Mathf.Clamp01(Vector3.ProjectOnPlane(up, Vector3.up).magnitude);
			float num2 = Mathf.Clamp01(Vector3.Dot(up, Vector3.up));
			return climbSurfaceOffset * num2 + 1.05f * num;
		}

		private bool IsPlayerFacingLadder(PhysicsPlayerController player)
		{
			Vector3 viewForward = ((player != null) ? (player.ServerViewRotation * Vector3.forward) : Vector3.zero);
			return IsViewFacingLadder(player, viewForward);
		}

		private bool IsOwnerFacingLadder(PhysicsPlayerController player)
		{
			Vector3 viewForward = ((player != null && player.ViewCamera != null) ? player.ViewCamera.transform.forward : ((player != null) ? (Quaternion.Euler(player.OwnerPitch, player.OwnerYaw, 0f) * Vector3.forward) : Vector3.zero));
			return IsViewFacingLadder(player, viewForward);
		}

		private bool IsViewFacingLadder(PhysicsPlayerController player, Vector3 viewForward)
		{
			if (player == null || player.Body == null || !IsFinite(viewForward))
			{
				return false;
			}
			Vector3 normalized = base.transform.up.normalized;
			Vector3 lhs = player.Body.worldCenterOfMass - base.transform.position;
			Vector3 normalized2 = Vector3.ProjectOnPlane(base.transform.forward, normalized).normalized;
			if (normalized2.sqrMagnitude < 0.0001f)
			{
				return false;
			}
			float num = ((Vector3.Dot(lhs, normalized2) >= 0f) ? 1f : (-1f));
			Vector3 rhs = -normalized2 * num;
			Vector3 vector = Vector3.ProjectOnPlane(viewForward, normalized);
			if (vector.sqrMagnitude < 0.09f)
			{
				return true;
			}
			return Vector3.Dot(vector.normalized, rhs) >= minimumFacingDot;
		}

		private void ApplyClimbForceServer(PhysicsPlayerController player, float input)
		{
			Rigidbody rigidbody = player.Body;
			Rigidbody rigidbody2 = base.Body;
			if (!(rigidbody == null) && !(rigidbody2 == null))
			{
				Vector3 normalized = base.transform.up.normalized;
				Vector3 worldCenterOfMass = rigidbody.worldCenterOfMass;
				Vector3 vector = base.transform.InverseTransformPoint(worldCenterOfMass);
				float num = ((vector.z >= 0f) ? 1f : (-1f));
				float num2 = previewWidth * 0.26f;
				Vector3 position = vector;
				position.x = Mathf.Clamp(vector.x, 0f - num2, num2);
				position.z = num * GetTiltAwarePerpendicularOffset();
				Vector3 vector2 = base.transform.TransformPoint(position);
				Vector3 pointVelocity = rigidbody2.GetPointVelocity(vector2);
				Vector3 vector3 = rigidbody.linearVelocity - pointVelocity;
				float num3 = Vector3.Dot(vector3, normalized);
				float num4 = Mathf.Clamp((Mathf.Clamp(input, -1f, 1f) * climbSpeed - num3) / Mathf.Max(0.001f, Time.fixedDeltaTime), 0f - climbAcceleration, climbAcceleration);
				Vector3 vector4 = Vector3.ProjectOnPlane(vector2 - worldCenterOfMass, normalized);
				Vector3 vector5 = Vector3.ProjectOnPlane(vector3, normalized);
				Vector3 vector6 = vector4 * stickSpring - vector5 * stickDamping;
				vector6 = Vector3.ClampMagnitude(vector6, maximumStickAcceleration);
				Vector3 vector7 = normalized * num4 + vector6;
				player.ServerCommandForce(vector7 * rigidbody.mass);
				if (climbReactionFraction > 0f && !rigidbody2.isKinematic)
				{
					rigidbody2.AddForceAtPosition(-vector7 * rigidbody.mass * climbReactionFraction, vector2, ForceMode.Force);
				}
			}
		}

		private void ApplyLadderPresentation()
		{
			bool isAttached = IsAttached;
			if (carriedVisualRoot != null)
			{
				carriedVisualRoot.SetActive(!isAttached);
			}
			if (deployedVisualRoot != null)
			{
				deployedVisualRoot.SetActive(isAttached);
			}
			if (base.PickupCollider != null)
			{
				base.PickupCollider.enabled = base.IsWorldPickup;
			}
			if (deployedCollisionColliders != null)
			{
				for (int i = 0; i < deployedCollisionColliders.Length; i++)
				{
					Collider collider = deployedCollisionColliders[i];
					if (collider != null && collider != base.PickupCollider && collider != climbVolume)
					{
						collider.enabled = isAttached;
					}
				}
			}
			if (climbVolume != null)
			{
				climbVolume.enabled = isAttached;
			}
		}

		protected override bool ShouldEnableColliderForMode(Collider collider, HandheldItemMode mode)
		{
			if (collider == null)
			{
				return false;
			}
			if (collider == base.PickupCollider)
			{
				return mode == HandheldItemMode.World;
			}
			if (collider == climbVolume || Array.IndexOf(deployedCollisionColliders, collider) >= 0)
			{
				if (mode == HandheldItemMode.Deployed)
				{
					return Phase == LadderItemPhase.Deployed;
				}
				return false;
			}
			return mode != HandheldItemMode.Held;
		}

		private void EnsurePreviewObjects()
		{
			int num = 2 + previewRungCount;
			if (previewLines.Length != num)
			{
				for (int i = 0; i < previewLines.Length; i++)
				{
					if (previewLines[i] != null)
					{
						UnityEngine.Object.Destroy(previewLines[i].gameObject);
					}
				}
				previewLines = new LineRenderer[num];
			}
			if (runtimeValidMaterial == null)
			{
				runtimeValidMaterial = CreateRuntimeMaterial(validPreviewColor, "Valid preview");
			}
			if (runtimeInvalidMaterial == null)
			{
				runtimeInvalidMaterial = CreateRuntimeMaterial(invalidPreviewColor, "Invalid preview");
			}
			if (runtimeLineMaterial == null)
			{
				runtimeLineMaterial = CreateRuntimeMaterial(Color.white, "Wire preview");
			}
			for (int j = 0; j < previewLines.Length; j++)
			{
				if (!(previewLines[j] != null))
				{
					GameObject obj = new GameObject($"Ladder Preview Line {j + 1}");
					obj.transform.SetParent(base.transform, worldPositionStays: false);
					LineRenderer lineRenderer = obj.AddComponent<LineRenderer>();
					lineRenderer.useWorldSpace = true;
					lineRenderer.positionCount = 2;
					lineRenderer.loop = false;
					lineRenderer.startWidth = previewLineWidth;
					lineRenderer.endWidth = previewLineWidth;
					lineRenderer.numCapVertices = 4;
					lineRenderer.alignment = LineAlignment.View;
					lineRenderer.shadowCastingMode = ShadowCastingMode.Off;
					lineRenderer.receiveShadows = false;
					lineRenderer.sharedMaterial = runtimeLineMaterial;
					lineRenderer.enabled = false;
					previewLines[j] = lineRenderer;
				}
			}
			if (topMarker == null)
			{
				topMarker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
				topMarker.name = "Ladder Top Attachment Preview";
				topMarker.transform.SetParent(base.transform, worldPositionStays: false);
				Collider component = topMarker.GetComponent<Collider>();
				if (component != null)
				{
					UnityEngine.Object.Destroy(component);
				}
				Renderer component2 = topMarker.GetComponent<Renderer>();
				component2.shadowCastingMode = ShadowCastingMode.Off;
				component2.receiveShadows = false;
				topMarker.SetActive(value: false);
			}
		}

		private void DrawLadderPreview(Pose pose, Vector3 topPoint, bool valid)
		{
			if (previewLines.Length >= 2 + previewRungCount)
			{
				Color color = (valid ? validPreviewColor : invalidPreviewColor);
				float effectiveLadderLength = GetEffectiveLadderLength();
				Vector3 vector = pose.rotation * Vector3.up;
				Vector3 vector2 = pose.rotation * Vector3.right;
				Vector3 vector3 = topPoint - vector * effectiveLadderLength;
				Vector3 vector4 = vector2 * (previewWidth * 0.5f);
				SetPreviewLine(previewLines[0], vector3 - vector4, topPoint - vector4, color);
				SetPreviewLine(previewLines[1], vector3 + vector4, topPoint + vector4, color);
				for (int i = 0; i < previewRungCount; i++)
				{
					float t = ((float)i + 0.5f) / (float)previewRungCount;
					Vector3 vector5 = Vector3.Lerp(vector3, topPoint, t);
					SetPreviewLine(previewLines[2 + i], vector5 - vector4, vector5 + vector4, color);
				}
			}
		}

		private void SetPreviewLine(LineRenderer line, Vector3 start, Vector3 end, Color color)
		{
			if (!(line == null))
			{
				line.enabled = true;
				line.startWidth = previewLineWidth;
				line.endWidth = previewLineWidth;
				line.startColor = color;
				line.endColor = color;
				line.SetPosition(0, start);
				line.SetPosition(1, end);
			}
		}

		private void SetTopMarker(bool visible, Vector3 point, Vector3 normal, bool valid)
		{
			if (topMarker == null)
			{
				return;
			}
			topMarker.SetActive(visible);
			if (visible)
			{
				normal = SafeNormal(normal);
				Renderer component = topMarker.GetComponent<Renderer>();
				if (component != null)
				{
					component.sharedMaterial = (valid ? runtimeValidMaterial : runtimeInvalidMaterial);
				}
				topMarker.transform.SetPositionAndRotation(point + normal * markerSurfaceLift, Quaternion.FromToRotation(Vector3.up, normal));
				topMarker.transform.localScale = new Vector3(topMarkerDiameter, 0.004f, topMarkerDiameter);
			}
		}

		private void SetPreviewVisible(bool visible)
		{
			for (int i = 0; i < previewLines.Length; i++)
			{
				if (previewLines[i] != null)
				{
					previewLines[i].enabled = visible;
				}
			}
			if (topMarker != null)
			{
				topMarker.SetActive(visible);
			}
		}

		private Material CreateRuntimeMaterial(Color color, string suffix)
		{
			Material material = null;
			if (previewMaterialTemplate != null)
			{
				material = new Material(previewMaterialTemplate);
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
			for (int i = 0; i < previewLines.Length; i++)
			{
				if (previewLines[i] != null)
				{
					UnityEngine.Object.Destroy(previewLines[i].gameObject);
				}
			}
			previewLines = Array.Empty<LineRenderer>();
			if (topMarker != null)
			{
				UnityEngine.Object.Destroy(topMarker);
			}
			if (runtimeValidMaterial != null)
			{
				UnityEngine.Object.Destroy(runtimeValidMaterial);
			}
			if (runtimeInvalidMaterial != null)
			{
				UnityEngine.Object.Destroy(runtimeInvalidMaterial);
			}
			if (runtimeLineMaterial != null)
			{
				UnityEngine.Object.Destroy(runtimeLineMaterial);
			}
			topMarker = null;
			runtimeValidMaterial = null;
			runtimeInvalidMaterial = null;
			runtimeLineMaterial = null;
		}

		private void HandleLadderStateChanged(ReplicatedLadderState _, ReplicatedLadderState __)
		{
			ownerCandidate = default;
			ApplyLadderPresentation();
			if (!IsAttached)
			{
				ClearLocalClimbState();
			}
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(1512595947u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in accepted, default(FastBufferWriter.ForPrimitives));
				bool value = message != null;
				bufferWriter.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				if (value)
				{
					bufferWriter.WriteValueSafe(message);
				}
				__endSendClientRpc(ref bufferWriter, 1512595947u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				HandheldItemController handheldItemController = FindLocalHolder();
				if (handheldItemController != null && !string.IsNullOrWhiteSpace(message))
				{
					handheldItemController.ShowOwnerFeedback(message, accepted ? 1.8f : 2.3f);
				}
			}
		}

		private HandheldItemController FindLocalHolder()
		{
			NetworkObject networkObject = ((base.NetworkManager != null && base.NetworkManager.LocalClient != null) ? base.NetworkManager.LocalClient.PlayerObject : null);
			if (!(networkObject != null))
			{
				return null;
			}
			return networkObject.GetComponent<HandheldItemController>();
		}

		private float GetEffectiveLadderLength()
		{
			float num = Vector3.Distance(topLocalAnchor, bottomLocalAnchor);
			float num2 = Mathf.Max(0.001f, Mathf.Abs(base.transform.lossyScale.y));
			return Mathf.Max(0.5f, (num > 0.05f) ? (num * num2) : fallbackLadderLength);
		}

		private void ResolveReferences()
		{
			if (ladderTop == null)
			{
				Transform transform = base.transform.Find("Ladder Top");
				if (transform != null)
				{
					ladderTop = transform;
				}
			}
			if (ladderBottom == null)
			{
				Transform transform2 = base.transform.Find("Ladder Bottom");
				if (transform2 != null)
				{
					ladderBottom = transform2;
				}
			}
			if (climbVolume == null)
			{
				BoxCollider[] componentsInChildren = GetComponentsInChildren<BoxCollider>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					if (componentsInChildren[i] != null && componentsInChildren[i].isTrigger)
					{
						climbVolume = componentsInChildren[i];
						break;
					}
				}
			}
			if (deployedCollisionColliders == null)
			{
				deployedCollisionColliders = Array.Empty<Collider>();
			}
		}

		private void CacheLocalAnchors()
		{
			topLocalAnchor = ((ladderTop != null) ? base.transform.InverseTransformPoint(ladderTop.position) : (Vector3.up * (fallbackLadderLength * 0.5f)));
			bottomLocalAnchor = ((ladderBottom != null) ? base.transform.InverseTransformPoint(ladderBottom.position) : (topLocalAnchor - Vector3.up * fallbackLadderLength));
		}

		private static ReplicatedLadderState CreateReadyState()
		{
			return new ReplicatedLadderState
			{
				Phase = LadderItemPhase.Ready,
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

		private static bool IsNewerSequence(uint candidate, uint current)
		{
			if (candidate != current)
			{
				return candidate - current < 2147483648u;
			}
			return false;
		}

		private static bool IsFinite(Vector3 value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y))
			{
				return float.IsFinite(value.z);
			}
			return false;
		}

		private static bool IsFinite(Quaternion value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z))
			{
				return float.IsFinite(value.w);
			}
			return false;
		}

		protected override void __initializeVariables()
		{
			if (replicatedLadder == null)
			{
				throw new Exception("LadderItem.replicatedLadder cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			replicatedLadder.Initialize(this);
			__nameNetworkVariable(replicatedLadder, "replicatedLadder");
			NetworkVariableFields.Add(replicatedLadder);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(2608590894u, __rpc_handler_2608590894, "RequestAttachServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(3313557680u, __rpc_handler_3313557680, "RequestDetachServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(2505064494u, __rpc_handler_2505064494, "SubmitClimbInputServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(1512595947u, __rpc_handler_1512595947, "UseResultClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_2608590894(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				reader.ReadValueSafe(out NetworkObjectReference value2, default(FastBufferWriter.ForNetworkSerializable));
				ByteUnpacker.ReadValueBitPacked(reader, out int value3);
				RpcParams ext = rpcParams.Ext;
				((LadderItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((LadderItem)target).RequestAttachServerRpc(value, value2, value3, ext);
				((LadderItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3313557680(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				RpcParams ext = rpcParams.Ext;
				((LadderItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((LadderItem)target).RequestDetachServerRpc(value, ext);
				((LadderItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2505064494(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				reader.ReadValueSafe(out float value2, default(FastBufferWriter.ForPrimitives));
				ByteUnpacker.ReadValueBitPacked(reader, out uint value3);
				RpcParams ext = rpcParams.Ext;
				((LadderItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((LadderItem)target).SubmitClimbInputServerRpc(value, value2, value3, ext);
				((LadderItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1512595947(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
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
				((LadderItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((LadderItem)target).UseResultClientRpc(value, s, client);
				((LadderItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "LadderItem";
		}
	}
}
