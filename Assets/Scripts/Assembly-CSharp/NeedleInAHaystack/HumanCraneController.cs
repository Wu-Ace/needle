using System;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(PhysicsPlayerController), typeof(TwoHandGrabController))]
	public sealed class HumanCraneController : NetworkBehaviour
	{
		private const ulong NoNetworkObjectId = ulong.MaxValue;

		[Header("References")]
		[SerializeField]
		private PhysicsPlayerController player;

		[SerializeField]
		private TwoHandGrabController hands;

		[SerializeField]
		private CapsuleCollider capsule;

		[Header("Mount targeting")]
		[SerializeField]
		[Min(0.5f)]
		private float mountRange = 3.1f;

		[SerializeField]
		[Min(0f)]
		private float serverRangeTolerance = 0.55f;

		[SerializeField]
		[Range(1f, 45f)]
		private float serverAimConeDegrees = 20f;

		[SerializeField]
		private LayerMask interactionLayers = -1;

		[Header("Physical mount")]
		[SerializeField]
		[Min(0f)]
		private float standingGap = 0.035f;

		[SerializeField]
		[Min(0.5f)]
		private float maximumMountedSeparation = 3.25f;

		[SerializeField]
		[Min(0f)]
		private float interactDismountUpwardSpeed = 1.35f;

		[SerializeField]
		[Min(0f)]
		private float dismountForwardSpeed = 0.55f;

		[SerializeField]
		[Min(0.01f)]
		private float jointProjectionDistance = 0.04f;

		[SerializeField]
		[Range(1f, 45f)]
		private float jointProjectionAngle = 12f;

		private readonly NetworkVariable<ulong> mountedCarrierNetworkObjectId = new NetworkVariable<ulong>(ulong.MaxValue);

		private readonly NetworkVariable<ulong> mountedRiderNetworkObjectId = new NetworkVariable<ulong>(ulong.MaxValue);

		private readonly Collider[] clearanceResults = new Collider[24];

		private ConfigurableJoint serverMountJoint;

		private HumanCraneController serverCarrier;

		private Vector3 serverCarrierLastPosition;

		private Vector3 serverCarrierVelocityEstimate;

		private bool serverCarrierVelocityPrimed;

		private HumanCraneController ignoredCollisionCarrier;

		private CapsuleCollider riderClearance;

		private bool ownerInteractionPending;

		private float ownerInteractionPendingUntil;

		private Vector3 localCarrierLastPosition;

		private bool localCarrierVelocityPrimed;

		public bool IsMounted => mountedCarrierNetworkObjectId.Value != ulong.MaxValue;

		public bool HasMountedRider => mountedRiderNetworkObjectId.Value != ulong.MaxValue;

		public bool IsMountedServer
		{
			get
			{
				if (base.IsServer)
				{
					return IsMounted;
				}
				return false;
			}
		}

		public ulong MountedCarrierNetworkObjectId => mountedCarrierNetworkObjectId.Value;

		public ulong MountedRiderNetworkObjectId => mountedRiderNetworkObjectId.Value;

		public PhysicsPlayerController Player => player;

		private void Reset()
		{
			ResolveReferences();
		}

		private void Awake()
		{
			ResolveReferences();
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			ResolveReferences();
			NetworkVariable<ulong> networkVariable = mountedCarrierNetworkObjectId;
			networkVariable.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(HandleMountedCarrierChanged));
			NetworkVariable<ulong> networkVariable2 = mountedRiderNetworkObjectId;
			networkVariable2.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Combine(networkVariable2.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(HandleMountedRiderChanged));
			RefreshReplicatedCollisionIgnore();
			SetRiderClearanceActive(HasMountedRider);
		}

		public override void OnNetworkDespawn()
		{
			if (base.IsServer)
			{
				ForceReleaseAllRelationshipsServer();
			}
			NetworkVariable<ulong> networkVariable = mountedCarrierNetworkObjectId;
			networkVariable.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(HandleMountedCarrierChanged));
			NetworkVariable<ulong> networkVariable2 = mountedRiderNetworkObjectId;
			networkVariable2.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Remove(networkVariable2.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(HandleMountedRiderChanged));
			RestoreIgnoredCollision();
			SetRiderClearanceActive(active: false);
			DestroyServerJoint();
			ownerInteractionPending = false;
			base.OnNetworkDespawn();
		}

		private void HandleMountedRiderChanged(ulong previous, ulong current)
		{
			SetRiderClearanceActive(current != ulong.MaxValue);
		}

		private void SetRiderClearanceActive(bool active)
		{
			active &= player != null && !player.IsRagdollActive;
			if (active && riderClearance == null)
			{
				GameObject gameObject = new GameObject("Rider Clearance");
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				riderClearance = gameObject.AddComponent<CapsuleCollider>();
				float num = ((capsule != null) ? capsule.height : 2.1f);
				float radius = ((capsule != null) ? (capsule.radius * 0.95f) : 0.4f);
				riderClearance.direction = 1;
				riderClearance.radius = radius;
				riderClearance.height = num;
				riderClearance.center = new Vector3(0f, num * 1.5f + standingGap, 0f);
			}
			if (riderClearance != null)
			{
				HumanCraneController controller = null;
				bool num2 = active && TryResolveController(mountedRiderNetworkObjectId.Value, out controller) && controller.capsule != null && controller.player != null && !controller.player.IsRagdollActive;
				riderClearance.enabled = false;
				if (num2)
				{
					riderClearance.enabled = true;
					Physics.IgnoreCollision(riderClearance, controller.capsule, ignore: true);
				}
			}
		}

		internal void RefreshRagdollClearance()
		{
			SetRiderClearanceActive(HasMountedRider);
			if (TryGetMountedCarrier(out var carrier))
			{
				carrier.SetRiderClearanceActive(carrier.HasMountedRider);
			}
		}

		public override void OnDestroy()
		{
			RestoreIgnoredCollision();
			base.OnDestroy();
		}

		private void Update()
		{
			if (base.IsSpawned)
			{
				if (IsMounted && ignoredCollisionCarrier == null)
				{
					RefreshReplicatedCollisionIgnore();
				}
				if (base.IsOwner && ownerInteractionPending && Time.unscaledTime >= ownerInteractionPendingUntil)
				{
					ownerInteractionPending = false;
				}
			}
		}

		public bool TryGetMountedCarrier(out HumanCraneController carrier)
		{
			carrier = null;
			if (base.IsSpawned && IsMounted)
			{
				return TryResolveController(mountedCarrierNetworkObjectId.Value, out carrier);
			}
			return false;
		}

		public bool TryGetMountedRiderPlayer(out PhysicsPlayerController rider)
		{
			rider = null;
			if (!base.IsSpawned || !HasMountedRider || !TryResolveController(mountedRiderNetworkObjectId.Value, out var controller) || controller == null)
			{
				return false;
			}
			rider = controller.player;
			return rider != null;
		}

		private bool TryGetMountAnchor(HumanCraneController carrier, out Vector3 riderPosition)
		{
			riderPosition = Vector3.zero;
			if (carrier == null || carrier.capsule == null || capsule == null || carrier.player?.Body == null || player?.Body == null)
			{
				return false;
			}
			GetCapsuleExtremes(carrier.capsule, out var _, out var top, out var worldAxis);
			Vector3 a = capsule.center - Vector3.up * (capsule.height * 0.5f);
			Vector3 vector = player.Body.rotation * Vector3.Scale(a, capsule.transform.lossyScale);
			riderPosition = top + worldAxis * standingGap - vector;
			return IsFiniteVector(riderPosition);
		}

		private void OwnerFollowCarrierFixed()
		{
			HumanCraneController carrier;
			Vector3 riderPosition;
			if (!base.IsSpawned || !base.IsOwner || !IsMounted || player == null || player.Body == null || player.IsRagdollActive)
			{
				localCarrierVelocityPrimed = false;
			}
			else if (!base.IsServer && player.IsExternallyDriven && TryGetMountedCarrier(out carrier) && !(carrier.player == null) && !carrier.player.IsRagdollActive && TryGetMountAnchor(carrier, out riderPosition))
			{
				Rigidbody body = player.Body;
				if (!body.isKinematic)
				{
					Vector3 linearVelocity = EstimateCarrierVelocityLocal(carrier);
					body.position = riderPosition;
					body.linearVelocity = linearVelocity;
					body.angularVelocity = Vector3.zero;
				}
			}
		}

		private Vector3 EstimateCarrierVelocityLocal(HumanCraneController carrier)
		{
			Vector3 position = carrier.transform.position;
			Vector3 vector = Vector3.zero;
			if (localCarrierVelocityPrimed)
			{
				vector = (position - localCarrierLastPosition) / Mathf.Max(0.0001f, Time.fixedDeltaTime);
			}
			localCarrierVelocityPrimed = true;
			localCarrierLastPosition = position;
			return Vector3.ClampMagnitude(vector, 30f);
		}

		private void LateUpdate()
		{
			if (base.IsSpawned && IsMounted && !(player == null) && !player.IsRagdollActive && !player.IsOwner && TryGetMountedCarrier(out var carrier) && !(carrier.player == null) && !carrier.player.IsRagdollActive && TryGetMountAnchor(carrier, out var riderPosition))
			{
				base.transform.position = riderPosition;
			}
		}

		private void FixedUpdate()
		{
			if (HasMountedRider && (riderClearance == null || !riderClearance.enabled))
			{
				SetRiderClearanceActive(active: true);
			}
			OwnerFollowCarrierFixed();
			if (!base.IsSpawned || !base.IsServer || !IsMounted)
			{
				return;
			}
			if (!TryResolveController(mountedCarrierNetworkObjectId.Value, out var controller) || !IsRelationshipStillValidServer(controller))
			{
				DetachFromCarrierServer(0f, addForwardMotion: false);
				return;
			}
			serverCarrier = controller;
			DriveMountedRiderServer(controller);
			float num = Vector3.Distance(player.Body.position, controller.player.Body.position);
			if (!IsFinite(num) || num > maximumMountedSeparation)
			{
				DetachFromCarrierServer(0f, addForwardMotion: false);
			}
		}

		private void DriveMountedRiderServer(HumanCraneController carrier)
		{
			Rigidbody body = player.Body;
			Vector3 position = carrier.player.Body.position;
			if (!serverCarrierVelocityPrimed)
			{
				serverCarrierVelocityPrimed = true;
				serverCarrierVelocityEstimate = Vector3.zero;
			}
			else
			{
				serverCarrierVelocityEstimate = (position - serverCarrierLastPosition) / Mathf.Max(0.0001f, Time.fixedDeltaTime);
			}
			serverCarrierLastPosition = position;
			serverCarrierVelocityEstimate = Vector3.ClampMagnitude(serverCarrierVelocityEstimate, 15f);
			player.ServerSetExternallyDriven(driven: true);
			if (TryGetMountAnchor(carrier, out var riderPosition))
			{
				if (player.IsOwner)
				{
					player.ServerCommandDrivenPose(riderPosition, serverCarrierVelocityEstimate);
				}
				else
				{
					body.position = riderPosition;
				}
			}
		}

		public static bool IsAimingAtMountablePlayer(PhysicsPlayerController localPlayer)
		{
			Transform mountTarget;
			return TryGetAimedMountablePlayer(localPlayer, out mountTarget);
		}

		public static bool TryGetAimedMountablePlayer(PhysicsPlayerController localPlayer, out Transform mountTarget)
		{
			mountTarget = null;
			if (localPlayer == null || !localPlayer.IsOwner || !localPlayer.AcceptGameplayInput)
			{
				return false;
			}
			HumanCraneController component = localPlayer.GetComponent<HumanCraneController>();
			if (component == null || !component.IsSpawned || component.IsMounted || component.HasMountedRider || component.ownerInteractionPending)
			{
				return false;
			}
			if (!component.TryGetAimedPlayerOwner(out var target) || target.IsMounted || target.HasMountedRider || (target.Player != null && target.Player.IsCollapsed))
			{
				return false;
			}
			mountTarget = target.transform;
			return true;
		}

		public bool TryHandleInteractOwner()
		{
			if (!base.IsSpawned || !base.IsOwner || player == null || !player.AcceptGameplayInput)
			{
				return false;
			}
			if (IsMounted || HasMountedRider)
			{
				return false;
			}
			if (ownerInteractionPending)
			{
				return true;
			}
			if (!TryGetAimedPlayerOwner(out var target))
			{
				return false;
			}
			ownerInteractionPending = true;
			ownerInteractionPendingUntil = Time.unscaledTime + 0.75f;
			RequestMountServerRpc(new NetworkObjectReference(target.NetworkObject));
			return true;
		}

		public bool TryJumpDismountServer(float upwardSpeed)
		{
			if (!base.IsServer || !IsMounted || !IsFinite(upwardSpeed))
			{
				return false;
			}
			DetachFromCarrierServer(Mathf.Max(0f, upwardSpeed), addForwardMotion: true);
			return true;
		}

		public void ForceReleaseAllRelationshipsServer()
		{
			if (!base.IsServer)
			{
				return;
			}
			if (IsMounted)
			{
				DetachFromCarrierServer(0f, addForwardMotion: false);
			}
			if (mountedRiderNetworkObjectId.Value != ulong.MaxValue)
			{
				ulong value = mountedRiderNetworkObjectId.Value;
				if (TryResolveController(value, out var controller) && controller.IsMountedServer && controller.mountedCarrierNetworkObjectId.Value == base.NetworkObjectId)
				{
					controller.DetachFromCarrierServer(0f, addForwardMotion: false);
				}
				else
				{
					mountedRiderNetworkObjectId.Value = ulong.MaxValue;
				}
			}
		}

		[ServerRpc]
		private void RequestMountServerRpc(NetworkObjectReference targetReference)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				if (base.OwnerClientId != networkManager.LocalClientId)
				{
					if (networkManager.LogLevel <= LogLevel.Normal)
					{
						Debug.LogError("Only the owner can invoke a ServerRpc that requires ownership!");
					}
					return;
				}
				ServerRpcParams serverRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendServerRpc(786533831u, serverRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in targetReference, default(FastBufferWriter.ForNetworkSerializable));
				__endSendServerRpc(ref bufferWriter, 786533831u, serverRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsServer && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			bool accepted = false;
			if (targetReference.TryGet(out var networkObject))
			{
				HumanCraneController component = networkObject.GetComponent<HumanCraneController>();
				if (CanMountServer(component, out var mountTranslation))
				{
					accepted = MountOnServer(component, mountTranslation);
				}
			}
			MountInteractionResultClientRpc(accepted);
		}

		[ServerRpc]
		private void RequestDismountServerRpc()
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				if (base.OwnerClientId != networkManager.LocalClientId)
				{
					if (networkManager.LogLevel <= LogLevel.Normal)
					{
						Debug.LogError("Only the owner can invoke a ServerRpc that requires ownership!");
					}
					return;
				}
				ServerRpcParams serverRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendServerRpc(3079745840u, serverRpcParams, RpcDelivery.Reliable);
				__endSendServerRpc(ref bufferWriter, 3079745840u, serverRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				bool isMounted = IsMounted;
				if (isMounted)
				{
					DetachFromCarrierServer(interactDismountUpwardSpeed, addForwardMotion: true);
				}
				MountInteractionResultClientRpc(isMounted);
			}
		}

		[ClientRpc]
		private void MountInteractionResultClientRpc(bool accepted)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				ClientRpcParams clientRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendClientRpc(1821777340u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in accepted, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 1821777340u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsOwner)
				{
					ownerInteractionPending = false;
				}
			}
		}

		private bool CanMountServer(HumanCraneController target, out Vector3 mountTranslation)
		{
			mountTranslation = Vector3.zero;
			if (!base.IsServer || !base.IsSpawned || target == null || target == this || !target.IsSpawned || player == null || player.Body == null || capsule == null || hands == null || target.player == null || target.player.Body == null || target.capsule == null || target.hands == null || player.IsBodyHeldKinematic || target.player.IsBodyHeldKinematic)
			{
				return false;
			}
			if (!IsFiniteVector(player.Body.position) || !IsFiniteVector(target.player.Body.position) || IsMounted || HasMountedRider || target.IsMounted || target.HasMountedRider)
			{
				return false;
			}
			if (player.IsCollapsed || target.player.IsCollapsed)
			{
				return false;
			}
			if (!hands.IsBeingCarriedServer && !target.hands.IsBeingCarriedServer && !hands.HasAnyServerGrip && !target.hands.HasAnyServerGrip)
			{
				HandheldItemController component = GetComponent<HandheldItemController>();
				if ((object)component == null || !component.HasAnyHeldItemServer)
				{
					component = target.GetComponent<HandheldItemController>();
					if ((object)component == null || !component.HasAnyHeldItemServer)
					{
						float num = Vector3.Distance(player.ServerEyePosition, target.capsule.bounds.center);
						if (!IsFinite(num) || num > mountRange + serverRangeTolerance || !ServerHasAimAndLineOfSight(target))
						{
							return false;
						}
						GetCapsuleExtremes(capsule, out var bottom, out var _, out var worldAxis);
						GetCapsuleExtremes(target.capsule, out worldAxis, out var top2, out var worldAxis2);
						mountTranslation = top2 + worldAxis2 * standingGap - bottom;
						if (IsFiniteVector(mountTranslation))
						{
							return IsMountDestinationClear(target, mountTranslation);
						}
						return false;
					}
				}
			}
			return false;
		}

		private bool MountOnServer(HumanCraneController carrier, Vector3 mountTranslation)
		{
			if (!base.IsServer || carrier == null || !IsFiniteVector(mountTranslation) || !CanMountServer(carrier, out mountTranslation))
			{
				return false;
			}
			Rigidbody body = player.Body;
			Rigidbody body2 = carrier.player.Body;
			if (!TryGetMountAnchor(carrier, out var riderPosition))
			{
				return false;
			}
			serverCarrier = carrier;
			SetIgnoredCollision(carrier);
			serverCarrierVelocityPrimed = false;
			mountedCarrierNetworkObjectId.Value = carrier.NetworkObjectId;
			carrier.mountedRiderNetworkObjectId.Value = base.NetworkObjectId;
			player.ServerSetExternallyDriven(driven: true);
			body.position = riderPosition;
			if (!body.isKinematic)
			{
				body.linearVelocity = body2.linearVelocity;
				body.angularVelocity = Vector3.zero;
			}
			PlayMountSoundRpc();
			if (player.IsOwner)
			{
				NetworkTransform component = GetComponent<NetworkTransform>();
				if (component != null && component.IsSpawned)
				{
					component.Teleport(body.position, body.rotation, base.transform.localScale);
				}
			}
			return true;
		}

		[Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Unreliable)]
		private void PlayMountSoundRpc()
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					Delivery = RpcDelivery.Unreliable
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(1998333271u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
				__endSendRpc(ref bufferWriter, 1998333271u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.PlayerStackMount, base.transform, 1f, 0.72f);
			}
		}

		private void DetachFromCarrierServer(float upwardSpeed, bool addForwardMotion)
		{
			if (!base.IsServer)
			{
				return;
			}
			HumanCraneController controller = serverCarrier;
			if (controller == null && mountedCarrierNetworkObjectId.Value != ulong.MaxValue)
			{
				TryResolveController(mountedCarrierNetworkObjectId.Value, out controller);
			}
			Vector3 vector = ((player != null && player.Body != null) ? player.Body.linearVelocity : Vector3.zero);
			if (controller != null && controller.player != null && controller.player.Body != null)
			{
				vector = (controller.player.IsOwner ? controller.player.Body.linearVelocity : serverCarrierVelocityEstimate);
			}
			DestroyServerJoint();
			RestoreIgnoredCollision();
			serverCarrierVelocityPrimed = false;
			player?.ServerSetExternallyDriven(driven: false);
			if (controller != null && controller.IsSpawned && controller.mountedRiderNetworkObjectId.Value == base.NetworkObjectId)
			{
				controller.mountedRiderNetworkObjectId.Value = ulong.MaxValue;
			}
			mountedCarrierNetworkObjectId.Value = ulong.MaxValue;
			serverCarrier = null;
			if (upwardSpeed <= 0f || player == null || player.Body == null || player.IsBodyHeldKinematic)
			{
				return;
			}
			Vector3 vector2 = Vector3.ProjectOnPlane(vector, Vector3.up);
			if (addForwardMotion)
			{
				Vector3 vector3 = Vector3.ProjectOnPlane(player.ServerViewRotation * Vector3.forward, Vector3.up);
				if (vector3.sqrMagnitude > 0.0001f)
				{
					vector2 += vector3.normalized * dismountForwardSpeed;
				}
			}
			float num = Mathf.Clamp(Vector3.Dot(vector, Vector3.up), 0f, 6f);
			player.ServerCommandVelocity(vector2 + Vector3.up * (num + upwardSpeed));
		}

		private bool IsRelationshipStillValidServer(HumanCraneController carrier)
		{
			if (carrier != null && carrier != this && carrier.IsSpawned && carrier.mountedRiderNetworkObjectId.Value == base.NetworkObjectId && player != null && player.Body != null && capsule != null && hands != null && carrier.player != null && carrier.player.Body != null && carrier.capsule != null && carrier.hands != null && !player.IsBodyHeldKinematic && !carrier.player.IsBodyHeldKinematic && !hands.IsBeingCarriedServer && !carrier.hands.IsBeingCarriedServer && !hands.IsCarryingPlayerServer)
			{
				return !carrier.hands.IsCarryingPlayerServer;
			}
			return false;
		}

		private bool ServerHasAimAndLineOfSight(HumanCraneController target)
		{
			Vector3 serverEyePosition = player.ServerEyePosition;
			Vector3 vector = target.capsule.bounds.center - serverEyePosition;
			float magnitude = vector.magnitude;
			if (magnitude < 0.01f || !IsFinite(magnitude))
			{
				return false;
			}
			Vector3 vector2 = vector / magnitude;
			Vector3 value = player.ServerViewRotation * Vector3.forward;
			float num = Mathf.Cos(serverAimConeDegrees * (MathF.PI / 180f));
			if (!IsFiniteVector(value) || Vector3.Dot(value.normalized, vector2) < num)
			{
				return false;
			}
			RaycastHit[] array = Physics.RaycastAll(serverEyePosition, vector2, magnitude + 0.25f, interactionLayers, QueryTriggerInteraction.Ignore);
			Array.Sort(array, (RaycastHit left, RaycastHit right) => left.distance.CompareTo(right.distance));
			for (int num2 = 0; num2 < array.Length; num2++)
			{
				Collider collider = array[num2].collider;
				if (!(collider == null) && !BelongsTo(collider, this))
				{
					return BelongsTo(collider, target);
				}
			}
			return false;
		}

		private bool TryGetAimedPlayerOwner(out HumanCraneController target)
		{
			target = null;
			if (player == null || player.ViewCamera == null)
			{
				return false;
			}
			Transform transform = player.ViewCamera.transform;
			RaycastHit[] array = Physics.RaycastAll(transform.position, transform.forward, mountRange, interactionLayers, QueryTriggerInteraction.Ignore);
			Array.Sort(array, (RaycastHit left, RaycastHit right) => left.distance.CompareTo(right.distance));
			for (int num = 0; num < array.Length; num++)
			{
				Collider collider = array[num].collider;
				if (!(collider == null) && !BelongsTo(collider, this))
				{
					HumanCraneController componentInParent = collider.GetComponentInParent<HumanCraneController>();
					if (componentInParent == null || componentInParent == this || !componentInParent.IsSpawned)
					{
						return false;
					}
					target = componentInParent;
					return true;
				}
			}
			return false;
		}

		private bool IsMountDestinationClear(HumanCraneController carrier, Vector3 translation)
		{
			GetCapsuleExtremes(capsule, out var bottom, out var top, out var worldAxis);
			float worldCapsuleRadius = GetWorldCapsuleRadius(capsule);
			Vector3 vector = bottom + translation + worldAxis * worldCapsuleRadius;
			Vector3 vector2 = top + translation - worldAxis * worldCapsuleRadius;
			if (Vector3.Dot(vector2 - vector, worldAxis) < 0f)
			{
				vector2 = (vector = (vector + vector2) * 0.5f);
			}
			int num = Physics.OverlapCapsuleNonAlloc(vector, vector2, worldCapsuleRadius * 0.96f, clearanceResults, interactionLayers, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num; i++)
			{
				Collider collider = clearanceResults[i];
				clearanceResults[i] = null;
				if (!(collider == null) && !BelongsTo(collider, this) && !BelongsTo(collider, carrier))
				{
					return false;
				}
			}
			return true;
		}

		private void CreateServerJoint(HumanCraneController carrier)
		{
			DestroyServerJoint();
			if (base.IsServer && !(carrier == null) && !(player == null) && !(player.Body == null) && !(carrier.player == null) && !(carrier.player.Body == null))
			{
				serverMountJoint = base.gameObject.AddComponent<ConfigurableJoint>();
				serverMountJoint.autoConfigureConnectedAnchor = false;
				serverMountJoint.connectedBody = carrier.player.Body;
				serverMountJoint.xMotion = ConfigurableJointMotion.Locked;
				serverMountJoint.yMotion = ConfigurableJointMotion.Locked;
				serverMountJoint.zMotion = ConfigurableJointMotion.Locked;
				serverMountJoint.angularXMotion = ConfigurableJointMotion.Free;
				serverMountJoint.angularYMotion = ConfigurableJointMotion.Free;
				serverMountJoint.angularZMotion = ConfigurableJointMotion.Free;
				serverMountJoint.projectionMode = JointProjectionMode.PositionAndRotation;
				serverMountJoint.projectionDistance = jointProjectionDistance;
				serverMountJoint.projectionAngle = jointProjectionAngle;
				serverMountJoint.enableCollision = false;
				serverMountJoint.enablePreprocessing = false;
				serverMountJoint.breakForce = float.PositiveInfinity;
				serverMountJoint.breakTorque = float.PositiveInfinity;
				UpdateServerJointAnchors(carrier);
			}
		}

		private void UpdateServerJointAnchors(HumanCraneController carrier)
		{
			if (!(serverMountJoint == null) && !(carrier == null) && !(capsule == null) && !(carrier.capsule == null))
			{
				GetCapsuleExtremes(capsule, out var bottom, out var _, out var worldAxis);
				GetCapsuleExtremes(carrier.capsule, out worldAxis, out var top2, out var worldAxis2);
				serverMountJoint.anchor = base.transform.InverseTransformPoint(bottom);
				serverMountJoint.connectedAnchor = carrier.transform.InverseTransformPoint(top2 + worldAxis2 * standingGap);
			}
		}

		private void DestroyServerJoint()
		{
			if (!(serverMountJoint == null))
			{
				serverMountJoint.xMotion = ConfigurableJointMotion.Free;
				serverMountJoint.yMotion = ConfigurableJointMotion.Free;
				serverMountJoint.zMotion = ConfigurableJointMotion.Free;
				serverMountJoint.connectedBody = null;
				UnityEngine.Object.Destroy(serverMountJoint);
				serverMountJoint = null;
			}
		}

		private void HandleMountedCarrierChanged(ulong previous, ulong current)
		{
			ownerInteractionPending = false;
			RestoreIgnoredCollision();
			if (current != ulong.MaxValue)
			{
				RefreshReplicatedCollisionIgnore();
			}
		}

		private void RefreshReplicatedCollisionIgnore()
		{
			if (IsMounted && !(ignoredCollisionCarrier != null) && TryResolveController(mountedCarrierNetworkObjectId.Value, out var controller))
			{
				SetIgnoredCollision(controller);
			}
		}

		private void SetIgnoredCollision(HumanCraneController carrier)
		{
			RestoreIgnoredCollision();
			if (!(capsule == null) && !(carrier == null) && !(carrier.capsule == null))
			{
				Physics.IgnoreCollision(capsule, carrier.capsule, ignore: true);
				ignoredCollisionCarrier = carrier;
			}
		}

		private void RestoreIgnoredCollision()
		{
			if (ignoredCollisionCarrier != null && capsule != null && ignoredCollisionCarrier.capsule != null)
			{
				Physics.IgnoreCollision(capsule, ignoredCollisionCarrier.capsule, ignore: false);
			}
			ignoredCollisionCarrier = null;
		}

		private bool TryResolveController(ulong networkObjectId, out HumanCraneController controller)
		{
			controller = null;
			if (networkObjectId == ulong.MaxValue || base.NetworkManager == null || base.NetworkManager.SpawnManager == null || !base.NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(networkObjectId, out var value) || value == null)
			{
				return false;
			}
			controller = value.GetComponent<HumanCraneController>();
			return controller != null;
		}

		private void ResolveReferences()
		{
			if (player == null)
			{
				player = GetComponent<PhysicsPlayerController>();
			}
			if (hands == null)
			{
				hands = GetComponent<TwoHandGrabController>();
			}
			if (capsule == null)
			{
				capsule = GetComponent<CapsuleCollider>();
			}
		}

		private static bool BelongsTo(Collider candidate, HumanCraneController controller)
		{
			if (candidate == null || controller == null)
			{
				return false;
			}
			if (controller.player != null && candidate.attachedRigidbody == controller.player.Body)
			{
				return true;
			}
			if (!(candidate.transform == controller.transform))
			{
				return candidate.transform.IsChildOf(controller.transform);
			}
			return true;
		}

		private static void GetCapsuleExtremes(CapsuleCollider targetCapsule, out Vector3 bottom, out Vector3 top, out Vector3 worldAxis)
		{
			Vector3 vector = targetCapsule.direction switch
			{
				0 => Vector3.right, 
				2 => Vector3.forward, 
				_ => Vector3.up, 
			};
			worldAxis = targetCapsule.transform.TransformDirection(vector).normalized;
			float num = targetCapsule.height * 0.5f;
			bottom = targetCapsule.transform.TransformPoint(targetCapsule.center - vector * num);
			top = targetCapsule.transform.TransformPoint(targetCapsule.center + vector * num);
		}

		private static float GetWorldCapsuleRadius(CapsuleCollider targetCapsule)
		{
			Vector3 lossyScale = targetCapsule.transform.lossyScale;
			float num = targetCapsule.direction switch
			{
				0 => Mathf.Max(Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z)), 
				2 => Mathf.Max(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.y)), 
				_ => Mathf.Max(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.z)), 
			};
			return Mathf.Max(0.001f, targetCapsule.radius * num);
		}

		private static bool IsFinite(float value)
		{
			if (!float.IsNaN(value))
			{
				return !float.IsInfinity(value);
			}
			return false;
		}

		private static bool IsFiniteVector(Vector3 value)
		{
			if (IsFinite(value.x) && IsFinite(value.y))
			{
				return IsFinite(value.z);
			}
			return false;
		}

		protected override void __initializeVariables()
		{
			if (mountedCarrierNetworkObjectId == null)
			{
				throw new Exception("HumanCraneController.mountedCarrierNetworkObjectId cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			mountedCarrierNetworkObjectId.Initialize(this);
			__nameNetworkVariable(mountedCarrierNetworkObjectId, "mountedCarrierNetworkObjectId");
			NetworkVariableFields.Add(mountedCarrierNetworkObjectId);
			if (mountedRiderNetworkObjectId == null)
			{
				throw new Exception("HumanCraneController.mountedRiderNetworkObjectId cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			mountedRiderNetworkObjectId.Initialize(this);
			__nameNetworkVariable(mountedRiderNetworkObjectId, "mountedRiderNetworkObjectId");
			NetworkVariableFields.Add(mountedRiderNetworkObjectId);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(786533831u, __rpc_handler_786533831, "RequestMountServerRpc", RpcInvokePermission.Owner);
			__registerRpc(3079745840u, __rpc_handler_3079745840, "RequestDismountServerRpc", RpcInvokePermission.Owner);
			__registerRpc(1821777340u, __rpc_handler_1821777340, "MountInteractionResultClientRpc", RpcInvokePermission.Server);
			__registerRpc(1998333271u, __rpc_handler_1998333271, "PlayMountSoundRpc", RpcInvokePermission.Everyone);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_786533831(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				return;
			}
			if (rpcParams.Server.Receive.SenderClientId != target.OwnerClientId)
			{
				if (networkManager.LogLevel <= LogLevel.Normal)
				{
					Debug.LogError("Only the owner can invoke a ServerRpc that requires ownership!");
				}
			}
			else
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				((HumanCraneController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((HumanCraneController)target).RequestMountServerRpc(value);
				((HumanCraneController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3079745840(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				return;
			}
			if (rpcParams.Server.Receive.SenderClientId != target.OwnerClientId)
			{
				if (networkManager.LogLevel <= LogLevel.Normal)
				{
					Debug.LogError("Only the owner can invoke a ServerRpc that requires ownership!");
				}
			}
			else
			{
				((HumanCraneController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((HumanCraneController)target).RequestDismountServerRpc();
				((HumanCraneController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1821777340(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out bool value, default(FastBufferWriter.ForPrimitives));
				((HumanCraneController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((HumanCraneController)target).MountInteractionResultClientRpc(value);
				((HumanCraneController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1998333271(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((HumanCraneController)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((HumanCraneController)target).PlayMountSoundRpc();
				((HumanCraneController)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "HumanCraneController";
		}
	}
}
