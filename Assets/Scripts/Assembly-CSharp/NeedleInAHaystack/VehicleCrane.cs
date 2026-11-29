using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(Rigidbody))]
	public sealed class VehicleCrane : NetworkBehaviour
	{
		private sealed class RaycastHitDistanceComparer : IComparer<RaycastHit>
		{
			public static readonly RaycastHitDistanceComparer Instance = new RaycastHitDistanceComparer();

			public int Compare(RaycastHit left, RaycastHit right)
			{
				return left.distance.CompareTo(right.distance);
			}
		}

		private const ulong NoClient = ulong.MaxValue;

		private const ulong NoObject = ulong.MaxValue;

		private static readonly List<VehicleCrane> ActiveCranes = new List<VehicleCrane>();

		private static readonly RaycastHit[] OwnerInteractionHits = new RaycastHit[32];

		[Header("References")]
		[SerializeField]
		private Rigidbody craneBody;

		[SerializeField]
		private Transform turretRoot;

		[SerializeField]
		private Transform boomTip;

		[SerializeField]
		private Transform hookRoot;

		[SerializeField]
		private Transform operatorSeat;

		[SerializeField]
		private Transform operatorExit;

		[SerializeField]
		private Collider interactionCollider;

		[SerializeField]
		private LineRenderer hoistCable;

		[Header("Interaction")]
		[SerializeField]
		[Min(0.5f)]
		private float enterDistance = 4.25f;

		[SerializeField]
		private LayerMask interactionLayers = -1;

		[Header("Cab")]
		[Tooltip("Lever the operator sees tilt with hoist input; authored inside the cab console.")]
		[SerializeField]
		private Transform hoistLever;

		[Tooltip("Lever the operator sees tilt with slew input; authored inside the cab console.")]
		[SerializeField]
		private Transform slewLever;

		[Header("Motion")]
		[SerializeField]
		[Min(1f)]
		private float rotationSpeedDegrees = 40f;

		[SerializeField]
		[Min(0.1f)]
		private float hoistSpeed = 3.4f;

		[SerializeField]
		[Min(0.1f)]
		private float minimumCableLength = 1.1f;

		[SerializeField]
		[Min(0.2f)]
		private float maximumCableLength = 9.5f;

		[SerializeField]
		[Min(1f)]
		private float commandRate = 24f;

		[SerializeField]
		[Min(0.1f)]
		private float commandTimeout = 0.4f;

		[Header("Hook")]
		[SerializeField]
		[Min(0.1f)]
		private float grabRadius = 0.9f;

		[SerializeField]
		private LayerMask grabbableLayers = -1;

		[Tooltip("Fastest the winch drives a carried prop toward its ride pose; contacts can always hold it back.")]
		[SerializeField]
		[Min(0.5f)]
		private float carryMaxSpeed = 7f;

		[SerializeField]
		[Min(0.5f)]
		private float carryMaxAngularSpeed = 9f;

		private readonly NetworkVariable<ulong> operatorClientId = new NetworkVariable<ulong>(ulong.MaxValue);

		private readonly NetworkVariable<ulong> grabbedNetworkObjectId = new NetworkVariable<ulong>(ulong.MaxValue);

		private readonly NetworkVariable<float> turretYaw = new NetworkVariable<float>(0f);

		private readonly NetworkVariable<float> cableLength = new NetworkVariable<float>(0f);

		private readonly Collider[] grabResults = new Collider[32];

		private Quaternion authoredTurretRotation;

		private float authoredCableLength;

		private PhysicsPlayerController hiddenOperatorPlayer;

		private readonly List<Renderer> hiddenOperatorRenderers = new List<Renderer>();

		private readonly List<bool> hiddenOperatorRendererStates = new List<bool>();

		private float localSeatStartTime = float.NegativeInfinity;

		private bool wasLocalOperator;

		private bool localGrabHeld;

		private float previousLeverYaw;

		private float previousLeverCable;

		private float leverSlewBlend;

		private float leverHoistBlend;

		private PhysicsPlayerController serverOperator;

		private CapsuleCollider replicatedOperatorCapsule;

		private GrabbableBody serverGrabbedBody;

		private bool serverGrabbedBodyHadGravity;

		private Vector3 serverGrabTurretLocalOffset;

		private Quaternion serverGrabTurretLocalRotation;

		private float serverRotationInput;

		private float serverHoistInput;

		private float lastServerCommandTime;

		private float nextOwnerCommandTime;

		private uint ownerCommandSequence;

		private uint lastServerCommandSequence;

		private float presentedYaw;

		private float presentedCable;

		private bool presentationPrimed;

		public ulong OperatorClientId => operatorClientId.Value;

		public bool HasOperator => OperatorClientId != ulong.MaxValue;

		public bool HasGrabbedProp => grabbedNetworkObjectId.Value != ulong.MaxValue;

		public Vector3 HookPosition
		{
			get
			{
				if (!(hookRoot != null))
				{
					return base.transform.position;
				}
				return hookRoot.position;
			}
		}

		private void Reset()
		{
			ResolveReferences();
		}

		private void Awake()
		{
			ResolveReferences();
			authoredTurretRotation = ((turretRoot != null) ? turretRoot.localRotation : Quaternion.identity);
			authoredCableLength = Mathf.Clamp((cableLength.Value > 0f) ? cableLength.Value : 4.2f, minimumCableLength, Mathf.Max(minimumCableLength, maximumCableLength));
			if (!ActiveCranes.Contains(this))
			{
				ActiveCranes.Add(this);
			}
		}

		private void OnEnable()
		{
			if (!ActiveCranes.Contains(this))
			{
				ActiveCranes.Add(this);
			}
		}

		private void OnDisable()
		{
			RestoreOperatorBody();
			ActiveCranes.Remove(this);
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			ResolveReferences();
			NetworkVariable<ulong> networkVariable = operatorClientId;
			networkVariable.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(HandleOperatorChanged));
			if (base.IsServer)
			{
				turretYaw.Value = 0f;
				cableLength.Value = authoredCableLength;
				grabbedNetworkObjectId.Value = ulong.MaxValue;
			}
			ApplyPresentation();
			RefreshReplicatedOperatorCapsule();
			RefreshLocalOperatorState();
		}

		public override void OnNetworkDespawn()
		{
			if (base.IsServer)
			{
				ResetCraneServer();
			}
			NetworkVariable<ulong> networkVariable = operatorClientId;
			networkVariable.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(HandleOperatorChanged));
			RestoreReplicatedOperatorCapsule();
			RestoreOperatorBody();
			ActiveCranes.Remove(this);
			base.OnNetworkDespawn();
		}

		private void Update()
		{
			ApplyPresentation();
			UpdateLeverPresentation();
			if (HasOperator && replicatedOperatorCapsule == null)
			{
				RefreshReplicatedOperatorCapsule();
			}
			RefreshLocalOperatorState();
			if (HasOperator && hiddenOperatorPlayer == null)
			{
				HideOperatorBody();
			}
			if (!IsLocalOperator(out var player) || !player.AcceptGameplayInput)
			{
				return;
			}
			LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
			Keyboard current = Keyboard.current;
			Mouse current2 = Mouse.current;
			if (Time.unscaledTime - localSeatStartTime > 0.35f && WasPressed(instance, GameBindingAction.Interact, current?.eKey))
			{
				RequestExitServerRpc();
				return;
			}
			Vector2 obj = ((instance != null) ? instance.ReadMovementVector() : ReadFallbackMovement(current));
			float x = obj.x;
			float y = obj.y;
			if (Time.unscaledTime >= nextOwnerCommandTime)
			{
				nextOwnerCommandTime = Time.unscaledTime + 1f / Mathf.Max(1f, commandRate);
				SubmitControlsServerRpc(x, y, ++ownerCommandSequence);
			}
			bool flag = IsPressed(instance, GameBindingAction.LeftGrab, current2?.leftButton);
			if (flag && !localGrabHeld)
			{
				localGrabHeld = true;
				RequestGrabServerRpc(grab: true);
			}
			else if (!flag && localGrabHeld)
			{
				localGrabHeld = false;
				RequestGrabServerRpc(grab: false);
			}
		}

		private void UpdateLeverPresentation()
		{
			if (!(hoistLever == null) || !(slewLever == null))
			{
				float num = Mathf.Max(0.0001f, Time.deltaTime);
				float num2 = Mathf.DeltaAngle(previousLeverYaw, turretYaw.Value) / num;
				float num3 = (cableLength.Value - previousLeverCable) / num;
				previousLeverYaw = turretYaw.Value;
				previousLeverCable = cableLength.Value;
				float b = Mathf.Clamp(num2 / Mathf.Max(1f, rotationSpeedDegrees), -1f, 1f);
				float b2 = Mathf.Clamp((0f - num3) / Mathf.Max(0.1f, hoistSpeed), -1f, 1f);
				float t = 1f - Mathf.Exp(-10f * num);
				leverSlewBlend = Mathf.Lerp(leverSlewBlend, b, t);
				leverHoistBlend = Mathf.Lerp(leverHoistBlend, b2, t);
				if (hoistLever != null)
				{
					hoistLever.localRotation = Quaternion.Euler(0f, 0f, leverHoistBlend * -26f);
				}
				if (slewLever != null)
				{
					slewLever.localRotation = Quaternion.Euler(leverSlewBlend * -26f, 0f, 0f);
				}
			}
		}

		private void FixedUpdate()
		{
			if (!base.IsSpawned || !base.IsServer)
			{
				return;
			}
			if (HasOperator)
			{
				if (!TryResolvePlayer(OperatorClientId, out var player))
				{
					ExitOperatorServer(placeAtExit: false);
				}
				else
				{
					serverOperator = player;
					SeatOperatorServer();
				}
			}
			if (Time.unscaledTime - lastServerCommandTime > commandTimeout)
			{
				serverRotationInput = 0f;
				serverHoistInput = 0f;
			}
			if (HasOperator)
			{
				turretYaw.Value = Mathf.Repeat(turretYaw.Value + serverRotationInput * rotationSpeedDegrees * Time.fixedDeltaTime, 360f);
				cableLength.Value = Mathf.Clamp(cableLength.Value - serverHoistInput * hoistSpeed * Time.fixedDeltaTime, minimumCableLength, Mathf.Max(minimumCableLength, maximumCableLength));
			}
			ApplyPresentation();
			UpdateGrabAnchorServer();
		}

		public void Configure(Rigidbody rootBody, Transform turret, Transform tip, Transform hook, Transform seat, Transform exit, Collider cabInteraction, LineRenderer cable)
		{
			craneBody = rootBody;
			turretRoot = turret;
			boomTip = tip;
			hookRoot = hook;
			operatorSeat = seat;
			operatorExit = exit;
			interactionCollider = cabInteraction;
			hoistCable = cable;
			ResolveReferences();
			authoredTurretRotation = ((turretRoot != null) ? turretRoot.localRotation : Quaternion.identity);
			authoredCableLength = Mathf.Clamp(4.2f, minimumCableLength, maximumCableLength);
			ApplyPresentation();
		}

		public static bool IsPlayerOperating(PhysicsPlayerController player)
		{
			if (player == null || !player.IsSpawned)
			{
				return false;
			}
			if (HaystackDirector.IsOperatingCrane(player))
			{
				return true;
			}
			for (int i = 0; i < ActiveCranes.Count; i++)
			{
				VehicleCrane vehicleCrane = ActiveCranes[i];
				if (vehicleCrane != null && vehicleCrane.IsSpawned && vehicleCrane.OperatorClientId == player.OwnerClientId)
				{
					return true;
				}
			}
			return false;
		}

		public static bool TryGetOperatorLeverGrip(PhysicsPlayerController player, HandSide side, out Vector3 point)
		{
			point = Vector3.zero;
			if (player == null || !player.IsSpawned)
			{
				return false;
			}
			for (int i = 0; i < ActiveCranes.Count; i++)
			{
				VehicleCrane vehicleCrane = ActiveCranes[i];
				if (vehicleCrane != null && vehicleCrane.IsSpawned && vehicleCrane.OperatorClientId == player.OwnerClientId)
				{
					return vehicleCrane.TryGetLeverGrip(side, out point);
				}
			}
			return false;
		}

		private bool TryGetLeverGrip(HandSide side, out Vector3 point)
		{
			Transform transform = ((side == HandSide.Left) ? hoistLever : slewLever);
			if (transform == null)
			{
				point = Vector3.zero;
				return false;
			}
			point = transform.TransformPoint(0f, 0.3f, 0f);
			return true;
		}

		public static bool TryHandleAimedCraneOwner(PhysicsPlayerController player)
		{
			VehicleCrane vehicleCrane = FindAimedCraneOwner(player);
			if (vehicleCrane == null)
			{
				return false;
			}
			vehicleCrane.RequestEnterServerRpc();
			return true;
		}

		public static bool IsAimingAtCraneOwner(PhysicsPlayerController player)
		{
			return FindAimedCraneOwner(player) != null;
		}

		public static VehicleCrane FindAimedCraneForPromptOwner(PhysicsPlayerController player)
		{
			return FindAimedCraneOwner(player);
		}

		private static VehicleCrane FindAimedCraneOwner(PhysicsPlayerController player)
		{
			if (player == null || !player.IsOwner || !player.AcceptGameplayInput || player.ViewCamera == null)
			{
				return null;
			}
			if (IsPlayerOperating(player))
			{
				return null;
			}
			int num = Physics.RaycastNonAlloc(new Ray(player.ViewCamera.transform.position, player.ViewCamera.transform.forward), OwnerInteractionHits, 5f, -1, QueryTriggerInteraction.Ignore);
			if (num <= 0)
			{
				return null;
			}
			Array.Sort(OwnerInteractionHits, 0, num, RaycastHitDistanceComparer.Instance);
			for (int i = 0; i < num; i++)
			{
				Collider collider = OwnerInteractionHits[i].collider;
				if (!(collider == null) && !collider.transform.IsChildOf(player.transform))
				{
					VehicleCrane componentInParent = collider.GetComponentInParent<VehicleCrane>();
					if (componentInParent == null)
					{
						return null;
					}
					if (!componentInParent.IsSpawned || componentInParent.interactionCollider == null || !componentInParent.interactionCollider.enabled || !collider.transform.IsChildOf(componentInParent.transform))
					{
						return null;
					}
					return componentInParent;
				}
			}
			return null;
		}

		public void ResetCraneServer()
		{
			if (base.IsServer)
			{
				DropGrabbedPropServer();
				ExitOperatorServer(placeAtExit: true);
				turretYaw.Value = 0f;
				cableLength.Value = authoredCableLength;
				serverRotationInput = 0f;
				serverHoistInput = 0f;
				ApplyPresentation();
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestEnterServerRpc(RpcParams rpcParams = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(974222571u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 974222571u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			ulong senderClientId = rpcParams.Receive.SenderClientId;
			if (!HasOperator && !(interactionCollider == null) && interactionCollider.enabled && TryResolvePlayer(senderClientId, out var player) && ValidateEnterServer(player))
			{
				TwoHandGrabController component = player.GetComponent<TwoHandGrabController>();
				HumanCraneController component2 = player.GetComponent<HumanCraneController>();
				if (!(component == null) && !component.IsBeingCarriedServer && !component.IsCarryingPlayerServer && (!(component2 != null) || (!component2.IsMounted && !component2.HasMountedRider)))
				{
					component2?.ForceReleaseAllRelationshipsServer();
					component.ForceReleaseAllServer();
					serverOperator = player;
					player.ServerCommandSeatState(seated: true, (operatorSeat != null) ? operatorSeat.position : player.Body.position, SeatFacingYawServer());
					operatorClientId.Value = senderClientId;
					lastServerCommandTime = Time.unscaledTime;
				}
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestExitServerRpc(RpcParams rpcParams = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(2048573933u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 2048573933u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (rpcParams.Receive.SenderClientId == OperatorClientId)
				{
					ExitOperatorServer(placeAtExit: true);
				}
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
		private void SubmitControlsServerRpc(float rotate, float hoist, uint sequence, RpcParams rpcParams = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(2590682016u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in rotate, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in hoist, default(FastBufferWriter.ForPrimitives));
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				__endSendRpc(ref bufferWriter, 2590682016u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (rpcParams.Receive.SenderClientId == OperatorClientId && IsNewerSequence(sequence, lastServerCommandSequence) && IsFinite(rotate) && IsFinite(hoist))
				{
					lastServerCommandSequence = sequence;
					serverRotationInput = Mathf.Clamp(rotate, -1f, 1f);
					serverHoistInput = Mathf.Clamp(hoist, -1f, 1f);
					lastServerCommandTime = Time.unscaledTime;
				}
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestGrabServerRpc(bool grab, RpcParams rpcParams = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(95225944u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in grab, default(FastBufferWriter.ForPrimitives));
				__endSendRpc(ref bufferWriter, 95225944u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (rpcParams.Receive.SenderClientId == OperatorClientId)
			{
				if (!grab)
				{
					DropGrabbedPropServer();
				}
				else if (serverGrabbedBody == null)
				{
					TryGrabNearestPropServer();
				}
			}
		}

		private bool ValidateEnterServer(PhysicsPlayerController player)
		{
			Vector3 serverEyePosition = player.ServerEyePosition;
			if (!IsFinite(serverEyePosition.x) || !IsFinite(serverEyePosition.y) || !IsFinite(serverEyePosition.z))
			{
				return false;
			}
			Collider[] componentsInChildren = GetComponentsInChildren<Collider>(includeInactive: false);
			float num = float.PositiveInfinity;
			foreach (Collider collider in componentsInChildren)
			{
				if (!(collider == null) && collider.enabled && !collider.isTrigger)
				{
					num = Mathf.Min(num, (collider.ClosestPointOnBounds(serverEyePosition) - serverEyePosition).sqrMagnitude);
				}
			}
			return num <= enterDistance * enterDistance;
		}

		private void TryGrabNearestPropServer()
		{
			Vector3 hookPosition = HookPosition;
			int num = Physics.OverlapSphereNonAlloc(hookPosition, grabRadius, grabResults, grabbableLayers, QueryTriggerInteraction.Ignore);
			GrabbableBody grabbableBody = null;
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				Collider collider = grabResults[i];
				GrabbableBody grabbableBody2 = ((collider != null) ? collider.GetComponentInParent<GrabbableBody>() : null);
				if (grabbableBody2 == null || grabbableBody2.Body == null || grabbableBody2.Body.isKinematic || grabbableBody2.HasAnyReservation || ObjectiveCriticalProp.IsProtected(grabbableBody2) || grabbableBody2.GetComponents<Joint>().Length != 0)
				{
					continue;
				}
				NetworkObject component = grabbableBody2.GetComponent<NetworkObject>();
				if (!(component == null) && component.IsSpawned)
				{
					float num3 = Vector3.Distance(hookPosition, grabbableBody2.Body.worldCenterOfMass);
					if (num3 < num2)
					{
						grabbableBody = grabbableBody2;
						num2 = num3;
					}
				}
			}
			if (grabbableBody == null)
			{
				return;
			}
			TwoHandGrabController[] array = UnityEngine.Object.FindObjectsByType<TwoHandGrabController>(FindObjectsSortMode.None);
			for (int j = 0; j < array.Length; j++)
			{
				if (array[j] != null && array[j].IsServer)
				{
					array[j].ForceReleaseGrabbableForAllPlayersServer(grabbableBody);
				}
			}
			serverGrabbedBody = grabbableBody;
			serverGrabbedBody.ResetPerformed += HandleGrabbedBodyReset;
			Rigidbody body = grabbableBody.Body;
			body.linearVelocity = Vector3.zero;
			body.angularVelocity = Vector3.zero;
			serverGrabbedBodyHadGravity = body.useGravity;
			body.useGravity = false;
			Quaternion rotation = CarryFrameRotation();
			serverGrabTurretLocalOffset = Quaternion.Inverse(rotation) * (body.position - HookPosition);
			serverGrabTurretLocalRotation = Quaternion.Inverse(rotation) * body.rotation;
			grabbedNetworkObjectId.Value = grabbableBody.GetComponent<NetworkObject>().NetworkObjectId;
		}

		private Quaternion CarryFrameRotation()
		{
			if (!(turretRoot != null))
			{
				return base.transform.rotation;
			}
			return turretRoot.rotation;
		}

		private void UpdateGrabAnchorServer()
		{
			if (serverGrabbedBody == null || serverGrabbedBody.Body == null)
			{
				if (serverGrabbedBody != null)
				{
					DropGrabbedPropServer();
				}
				return;
			}
			Rigidbody body = serverGrabbedBody.Body;
			if (body.isKinematic)
			{
				DropGrabbedPropServer();
				return;
			}
			float fixedDeltaTime = Time.fixedDeltaTime;
			if (!(fixedDeltaTime <= 0f))
			{
				Quaternion quaternion = CarryFrameRotation();
				Vector3 vector = HookPosition + quaternion * serverGrabTurretLocalOffset;
				body.linearVelocity = Vector3.ClampMagnitude((vector - body.position) / fixedDeltaTime, carryMaxSpeed);
				(quaternion * serverGrabTurretLocalRotation * Quaternion.Inverse(body.rotation)).ToAngleAxis(out var angle, out var axis);
				if (angle > 180f)
				{
					angle -= 360f;
				}
				body.angularVelocity = ((IsFinite(axis.x) && axis.sqrMagnitude > 0.0001f && Mathf.Abs(angle) > 0.01f) ? Vector3.ClampMagnitude(axis.normalized * (angle * (MathF.PI / 180f) / fixedDeltaTime), carryMaxAngularSpeed) : Vector3.zero);
			}
		}

		private void DropGrabbedPropServer()
		{
			if (serverGrabbedBody != null)
			{
				serverGrabbedBody.ResetPerformed -= HandleGrabbedBodyReset;
				if (serverGrabbedBody.Body != null)
				{
					serverGrabbedBody.Body.useGravity = serverGrabbedBodyHadGravity;
				}
			}
			serverGrabbedBody = null;
			grabbedNetworkObjectId.Value = ulong.MaxValue;
		}

		private void HandleGrabbedBodyReset()
		{
			DropGrabbedPropServer();
		}

		private void SeatOperatorServer()
		{
			if (!(serverOperator == null) && !(operatorSeat == null))
			{
				serverOperator.ServerCommandSeatPose(operatorSeat.position, SeatFacingYawServer());
			}
		}

		private float SeatFacingYawServer()
		{
			Vector3 vector = ((operatorSeat != null) ? operatorSeat.forward : Vector3.zero);
			vector.y = 0f;
			if (vector.sqrMagnitude < 0.0001f)
			{
				vector = ((turretRoot != null) ? turretRoot.right : base.transform.right);
				vector.y = 0f;
			}
			if (vector.sqrMagnitude < 0.0001f)
			{
				return base.transform.eulerAngles.y;
			}
			return Mathf.Repeat(Mathf.Atan2(vector.x, vector.z) * 57.29578f, 360f);
		}

		private void ExitOperatorServer(bool placeAtExit)
		{
			ulong num = OperatorClientId;
			PhysicsPlayerController player = serverOperator;
			if (player == null && num != ulong.MaxValue)
			{
				TryResolvePlayer(num, out player);
			}
			if (player != null)
			{
				player.ServerCommandSeatState(seated: false, ResolveSafeExitPositionServer(player, placeAtExit), player.ReplicatedViewYaw);
			}
			serverOperator = null;
			serverRotationInput = 0f;
			serverHoistInput = 0f;
			operatorClientId.Value = ulong.MaxValue;
		}

		private Vector3 ResolveSafeExitPositionServer(PhysicsPlayerController player, bool preferAuthoredExit)
		{
			Vector3 vector = ((operatorSeat != null) ? operatorSeat.position : base.transform.position);
			Vector3 vector2 = ((preferAuthoredExit && operatorExit != null) ? operatorExit.position : (vector + base.transform.right * 2.6f));
			Span<Vector3> span = stackalloc Vector3[5];
			span[0] = vector2;
			span[1] = vector + base.transform.right * 2.6f;
			span[2] = vector - base.transform.right * 2.6f;
			span[3] = vector + base.transform.forward * 3.4f;
			span[4] = vector - base.transform.forward * 3.4f;
			for (int i = 0; i < span.Length; i++)
			{
				if (!Physics.Raycast(span[i] + Vector3.up * 2.5f, Vector3.down, out var hitInfo, 12f, interactionLayers, QueryTriggerInteraction.Ignore) || hitInfo.collider == null || hitInfo.collider.transform.IsChildOf(base.transform) || (player != null && hitInfo.collider.transform.IsChildOf(player.transform)))
				{
					continue;
				}
				Vector3 vector3 = hitInfo.point + Vector3.up * 1.14f;
				Vector3 point = vector3 + Vector3.up * 0.55999994f;
				int num = Physics.OverlapCapsuleNonAlloc(vector3 - Vector3.up * 0.55999994f, point, 0.475f, grabResults, interactionLayers, QueryTriggerInteraction.Ignore);
				bool flag = false;
				for (int j = 0; j < num; j++)
				{
					Collider collider = grabResults[j];
					if (!(collider == null) && (!(player != null) || !collider.transform.IsChildOf(player.transform)))
					{
						flag = true;
						break;
					}
				}
				if (!flag)
				{
					return vector3;
				}
			}
			return vector + Vector3.up * 3f;
		}

		private void ApplyPresentation()
		{
			float value = turretYaw.Value;
			float num = Mathf.Clamp((cableLength.Value > 0f) ? cableLength.Value : authoredCableLength, minimumCableLength, maximumCableLength);
			if (!presentationPrimed || Mathf.Abs(Mathf.DeltaAngle(presentedYaw, value)) > 30f || Mathf.Abs(presentedCable - num) > 3f)
			{
				presentedYaw = value;
				presentedCable = num;
				presentationPrimed = true;
			}
			else
			{
				float t = 1f - Mathf.Exp(-14f * Time.deltaTime);
				presentedYaw = Mathf.LerpAngle(presentedYaw, value, t);
				presentedCable = Mathf.Lerp(presentedCable, num, t);
			}
			if (turretRoot != null)
			{
				turretRoot.localRotation = authoredTurretRotation * Quaternion.Euler(0f, presentedYaw, 0f);
			}
			if (boomTip != null && hookRoot != null)
			{
				hookRoot.position = boomTip.position + Vector3.down * presentedCable;
			}
			if (hoistCable != null && boomTip != null && hookRoot != null)
			{
				hoistCable.positionCount = 2;
				hoistCable.SetPosition(0, boomTip.position);
				hoistCable.SetPosition(1, hookRoot.position);
			}
		}

		private void HandleOperatorChanged(ulong previous, ulong current)
		{
			RestoreReplicatedOperatorCapsule();
			RestoreOperatorBody();
			ownerCommandSequence = 0u;
			lastServerCommandSequence = 0u;
			localGrabHeld = false;
			if (current != ulong.MaxValue)
			{
				RefreshReplicatedOperatorCapsule();
				HideOperatorBody();
			}
			RefreshLocalOperatorState();
		}

		private void HideOperatorBody()
		{
			if (!HasOperator || hiddenOperatorPlayer != null || !TryResolvePlayer(OperatorClientId, out var player))
			{
				return;
			}
			hiddenOperatorPlayer = player;
			player.GetComponentsInChildren(includeInactive: true, hiddenOperatorRenderers);
			hiddenOperatorRendererStates.Clear();
			for (int i = 0; i < hiddenOperatorRenderers.Count; i++)
			{
				Renderer renderer = hiddenOperatorRenderers[i];
				hiddenOperatorRendererStates.Add(renderer != null && renderer.enabled);
				if (renderer != null)
				{
					renderer.enabled = false;
				}
			}
		}

		private void RestoreOperatorBody()
		{
			if (hiddenOperatorPlayer == null)
			{
				return;
			}
			for (int i = 0; i < hiddenOperatorRenderers.Count; i++)
			{
				if (hiddenOperatorRenderers[i] != null && i < hiddenOperatorRendererStates.Count)
				{
					hiddenOperatorRenderers[i].enabled = hiddenOperatorRendererStates[i];
				}
			}
			hiddenOperatorRenderers.Clear();
			hiddenOperatorRendererStates.Clear();
			hiddenOperatorPlayer = null;
		}

		private void RefreshReplicatedOperatorCapsule()
		{
			if (HasOperator && TryResolvePlayer(OperatorClientId, out var player) && !player.IsOwner)
			{
				replicatedOperatorCapsule = player.GetComponent<CapsuleCollider>();
				if (replicatedOperatorCapsule != null)
				{
					replicatedOperatorCapsule.enabled = false;
				}
			}
		}

		private void RestoreReplicatedOperatorCapsule()
		{
			if (replicatedOperatorCapsule != null)
			{
				replicatedOperatorCapsule.enabled = true;
			}
			replicatedOperatorCapsule = null;
		}

		private void RefreshLocalOperatorState()
		{
			bool flag = base.IsSpawned && HasOperator && base.NetworkManager != null && base.NetworkManager.LocalClientId == OperatorClientId;
			if (flag && !wasLocalOperator)
			{
				localSeatStartTime = Time.unscaledTime;
			}
			if (!flag)
			{
				localGrabHeld = false;
			}
			wasLocalOperator = flag;
		}

		private bool IsLocalOperator(out PhysicsPlayerController player)
		{
			player = null;
			if (base.IsSpawned && base.NetworkManager != null && HasOperator && base.NetworkManager.LocalClientId == OperatorClientId)
			{
				return TryResolvePlayer(OperatorClientId, out player);
			}
			return false;
		}

		private bool TryResolvePlayer(ulong clientId, out PhysicsPlayerController player)
		{
			player = null;
			if (base.NetworkManager == null || base.NetworkManager.SpawnManager == null)
			{
				return false;
			}
			NetworkObject playerNetworkObject = base.NetworkManager.SpawnManager.GetPlayerNetworkObject(clientId);
			player = ((playerNetworkObject != null) ? playerNetworkObject.GetComponent<PhysicsPlayerController>() : null);
			if (player != null)
			{
				return player.IsSpawned;
			}
			return false;
		}

		private void ResolveReferences()
		{
			if (craneBody == null)
			{
				craneBody = GetComponent<Rigidbody>();
			}
			if (craneBody != null)
			{
				craneBody.isKinematic = true;
				craneBody.useGravity = false;
			}
		}

		private static float Axis(bool negative, bool positive)
		{
			return (positive ? 1f : 0f) - (negative ? 1f : 0f);
		}

		private static Vector2 ReadFallbackMovement(Keyboard keyboard)
		{
			if (keyboard == null)
			{
				return Vector2.zero;
			}
			return Vector2.ClampMagnitude(new Vector2(Axis(keyboard.aKey.isPressed, keyboard.dKey.isPressed), Axis(keyboard.sKey.isPressed, keyboard.wKey.isPressed)), 1f);
		}

		private static bool IsPressed(LocalPauseSettingsService settings, GameBindingAction action, ButtonControl fallback)
		{
			if (!(settings != null))
			{
				return fallback?.isPressed ?? false;
			}
			return settings.IsBindingPressed(action);
		}

		private static bool WasPressed(LocalPauseSettingsService settings, GameBindingAction action, ButtonControl fallback)
		{
			if (!(settings != null))
			{
				return fallback?.wasPressedThisFrame ?? false;
			}
			return settings.WasBindingPressedThisFrame(action);
		}

		private static bool IsNewerSequence(uint incoming, uint previous)
		{
			return (int)(incoming - previous) > 0;
		}

		private static bool IsFinite(float value)
		{
			if (!float.IsNaN(value))
			{
				return !float.IsInfinity(value);
			}
			return false;
		}

		protected override void __initializeVariables()
		{
			if (operatorClientId == null)
			{
				throw new Exception("VehicleCrane.operatorClientId cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			operatorClientId.Initialize(this);
			__nameNetworkVariable(operatorClientId, "operatorClientId");
			NetworkVariableFields.Add(operatorClientId);
			if (grabbedNetworkObjectId == null)
			{
				throw new Exception("VehicleCrane.grabbedNetworkObjectId cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			grabbedNetworkObjectId.Initialize(this);
			__nameNetworkVariable(grabbedNetworkObjectId, "grabbedNetworkObjectId");
			NetworkVariableFields.Add(grabbedNetworkObjectId);
			if (turretYaw == null)
			{
				throw new Exception("VehicleCrane.turretYaw cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			turretYaw.Initialize(this);
			__nameNetworkVariable(turretYaw, "turretYaw");
			NetworkVariableFields.Add(turretYaw);
			if (cableLength == null)
			{
				throw new Exception("VehicleCrane.cableLength cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			cableLength.Initialize(this);
			__nameNetworkVariable(cableLength, "cableLength");
			NetworkVariableFields.Add(cableLength);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(974222571u, __rpc_handler_974222571, "RequestEnterServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(2048573933u, __rpc_handler_2048573933, "RequestExitServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(2590682016u, __rpc_handler_2590682016, "SubmitControlsServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(95225944u, __rpc_handler_95225944, "RequestGrabServerRpc", RpcInvokePermission.Everyone);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_974222571(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				RpcParams ext = rpcParams.Ext;
				((VehicleCrane)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((VehicleCrane)target).RequestEnterServerRpc(ext);
				((VehicleCrane)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2048573933(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				RpcParams ext = rpcParams.Ext;
				((VehicleCrane)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((VehicleCrane)target).RequestExitServerRpc(ext);
				((VehicleCrane)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2590682016(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out float value, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out float value2, default(FastBufferWriter.ForPrimitives));
				ByteUnpacker.ReadValueBitPacked(reader, out uint value3);
				RpcParams ext = rpcParams.Ext;
				((VehicleCrane)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((VehicleCrane)target).SubmitControlsServerRpc(value, value2, value3, ext);
				((VehicleCrane)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_95225944(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out bool value, default(FastBufferWriter.ForPrimitives));
				RpcParams ext = rpcParams.Ext;
				((VehicleCrane)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((VehicleCrane)target).RequestGrabServerRpc(value, ext);
				((VehicleCrane)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "VehicleCrane";
		}
	}
}
