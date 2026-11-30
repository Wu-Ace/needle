using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public class PlungerFindItemBase : ChargedBuriedFindItem
	{
		[Header("Plunger attachment")]
		[SerializeField]
		private Vector3 cupContactLocalAxis = Vector3.down;

		private readonly NetworkVariable<bool> networkAttached = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<NetworkObjectReference> networkAttachTarget = new NetworkVariable<NetworkObjectReference>();

		private readonly NetworkVariable<Vector3> networkLocalPosition = new NetworkVariable<Vector3>();

		private readonly NetworkVariable<Quaternion> networkLocalRotation = new NetworkVariable<Quaternion>(Quaternion.identity);

		private readonly NetworkVariable<FixedString64Bytes> networkAttachSocket = new NetworkVariable<FixedString64Bytes>();

		private Transform serverAttachment;

		private Vector3? lastVictimSocket;

		private Transform followedSocket;

		private NetworkObject followedTarget;

		private FixedString64Bytes followedSocketName;

		private float nextAttachmentPersistenceAt;

		private Transform elasticVisual;

		private float elasticStartedAt = float.NegativeInfinity;

		private bool elasticRemoving;

		private Vector3 lastElasticMultiplier = Vector3.one;

		private Vector3 lastAppliedElasticScale;

		private bool hasAppliedElasticScale;

		private Collider[] attachedColliders = Array.Empty<Collider>();

		private bool[] attachedTriggerStates = Array.Empty<bool>();

		private bool attachedPassThroughApplied;

		private float nextPlungerDropCueAt;

		protected override GameplaySfxEvent? DropSoundEvent => null;

		public bool IsAttached => networkAttached.Value;

		public override bool AllowsWorldInteract
		{
			get
			{
				if (!base.AllowsWorldInteract)
				{
					return IsAttached;
				}
				return true;
			}
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			NetworkVariable<bool> networkVariable = networkAttached;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleAttachmentChanged));
			ApplyAttachedPassThrough(networkAttached.Value);
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<bool> networkVariable = networkAttached;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleAttachmentChanged));
			ApplyAttachedPassThrough(passThrough: false);
			base.OnNetworkDespawn();
		}

		private void HandleAttachmentChanged(bool previous, bool attached)
		{
			ApplyAttachedPassThrough(attached);
		}

		public override bool TryInteractOwner(HandheldItemController holder)
		{
			if (!IsAttached || holder == null || !holder.IsOwner)
			{
				return false;
			}
			RequestDetachServerRpc();
			return true;
		}

		public override string GetContextPromptOwner(HandheldItemController holder)
		{
			if (!IsAttached)
			{
				return base.GetContextPromptOwner(holder);
			}
			return "E  Detach";
		}

		protected override void OnPickedUpServer(HandheldItemController holder, HandSide hand)
		{
			DetachServer();
			base.OnPickedUpServer(holder, hand);
		}

		protected override void OnServerFixedUpdate()
		{
			if (!base.IsServer || !networkAttached.Value || serverAttachment == null)
			{
				base.OnServerFixedUpdate();
				return;
			}
			PhysicsPlayerController componentInParent = serverAttachment.GetComponentInParent<PhysicsPlayerController>();
			if (componentInParent != null)
			{
				PlayerVitals component = componentInParent.GetComponent<PlayerVitals>();
				Vector3 position = serverAttachment.position;
				bool flag = lastVictimSocket.HasValue && (position - lastVictimSocket.Value).sqrMagnitude > 25f;
				if ((component != null && (component.IsDowned || component.IsDead)) | flag)
				{
					lastVictimSocket = null;
					DetachServer();
					return;
				}
				lastVictimSocket = position;
			}
			else
			{
				lastVictimSocket = null;
			}
			base.transform.SetPositionAndRotation(serverAttachment.TransformPoint(networkLocalPosition.Value), serverAttachment.rotation * networkLocalRotation.Value);
			if (Time.unscaledTime >= nextAttachmentPersistenceAt)
			{
				nextAttachmentPersistenceAt = Time.unscaledTime + 2f;
				ReportAttachmentStateServer();
			}
		}

		public override void FlushPersistenceServer()
		{
			if (base.IsServer && networkAttached.Value && serverAttachment != null)
			{
				ReportAttachmentStateServer();
			}
			else
			{
				base.FlushPersistenceServer();
			}
		}

		protected override void OnCollisionEnter(Collision collision)
		{
			base.OnCollisionEnter(collision);
			if (!base.IsServer || networkAttached.Value || collision == null || collision.contactCount == 0)
			{
				return;
			}
			float magnitude = collision.relativeVelocity.magnitude;
			ContactPoint contact = collision.GetContact(0);
			if (WasRecentlyThrown(2.5f) && magnitude >= 2f && !IsProceduralHay(collision.collider))
			{
				Transform transform = ResolveAttachmentSocket(collision.collider, contact.point, contact.normal, out var surfacePoint, out var surfaceNormal);
				if (transform != null)
				{
					Vector3 direction = ((cupContactLocalAxis.sqrMagnitude > 0.001f) ? cupContactLocalAxis.normalized : Vector3.down);
					Vector3 vector = base.transform.TransformDirection(direction);
					Quaternion quaternion = Quaternion.FromToRotation(vector, -surfaceNormal) * base.transform.rotation;
					Vector3 vector2 = ResolveCupContactOffsetWorld(vector);
					Quaternion quaternion2 = quaternion * Quaternion.Inverse(base.transform.rotation);
					Vector3 position = surfacePoint - quaternion2 * vector2;
					AttachServer(transform, position, quaternion);
					return;
				}
			}
			if (!(magnitude < 0.85f) && !(Time.unscaledTime < nextPlungerDropCueAt))
			{
				nextPlungerDropCueAt = Time.unscaledTime + 0.45f;
				PlungerDropClientRpc(magnitude);
			}
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void PlungerDropClientRpc(float collisionSpeed)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(231257592u, clientRpcParams, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in collisionSpeed, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 231257592u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				float t = Mathf.InverseLerp(0.85f, 5f, collisionSpeed);
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.PlungerDrop, base.transform, Mathf.Lerp(0.96f, 1.04f, t), Mathf.Lerp(0.34f, 0.78f, t));
			}
		}

		private Vector3 ResolveCupContactOffsetWorld(Vector3 worldCupAxis)
		{
			Vector3 vector = ((worldCupAxis.sqrMagnitude > 0.001f) ? worldCupAxis.normalized : (-base.transform.up));
			Vector3 position = base.transform.position + vector * 12f;
			Collider[] componentsInChildren = GetComponentsInChildren<Collider>(includeInactive: true);
			Vector3 vector2 = base.transform.position;
			float num = float.NegativeInfinity;
			foreach (Collider collider in componentsInChildren)
			{
				if (!(collider == null) && collider.enabled && !collider.isTrigger)
				{
					Vector3 vector3 = collider.ClosestPoint(position);
					float num2 = Vector3.Dot(vector3 - base.transform.position, vector);
					if (!(num2 <= num))
					{
						num = num2;
						vector2 = vector3;
					}
				}
			}
			return vector2 - base.transform.position;
		}

		private void AttachServer(Transform socket, Vector3 position, Quaternion rotation)
		{
			serverAttachment = socket;
			base.Body.linearVelocity = Vector3.zero;
			base.Body.angularVelocity = Vector3.zero;
			base.Body.isKinematic = true;
			base.transform.SetPositionAndRotation(position, rotation);
			NetworkObject componentInParent = socket.GetComponentInParent<NetworkObject>();
			if (componentInParent != null && componentInParent.IsPlayerObject)
			{
				NeedleRunFunStats.RecordPlungerStick(base.LastThrowerClientIdServer, componentInParent.OwnerClientId);
			}
			networkAttachTarget.Value = ((componentInParent != null && componentInParent.IsSpawned) ? new NetworkObjectReference(componentInParent) : default(NetworkObjectReference));
			networkLocalPosition.Value = socket.InverseTransformPoint(position);
			networkLocalRotation.Value = Quaternion.Inverse(socket.rotation) * rotation;
			networkAttachSocket.Value = SocketNameFor(socket, componentInParent);
			networkAttached.Value = true;
			ApplyAttachedPassThrough(passThrough: true);
			ReportAttachmentStateServer();
			PlungerStickClientRpc(position, rotation * Vector3.back);
		}

		internal bool RestoreAttachmentServer(ulong targetNetworkId, string socketName, string staticTargetPath)
		{
			if (!base.IsServer || (targetNetworkId == 0L && string.IsNullOrWhiteSpace(staticTargetPath)))
			{
				return false;
			}
			Transform transform = null;
			NetworkObject networkObject = null;
			if (targetNetworkId != 0L && base.NetworkManager != null && base.NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(targetNetworkId, out var value))
			{
				networkObject = value;
				transform = value.transform;
			}
			else if (!string.IsNullOrWhiteSpace(staticTargetPath))
			{
				GameObject gameObject = GameObject.Find(staticTargetPath);
				if (gameObject != null)
				{
					transform = gameObject.transform;
				}
			}
			if (transform == null)
			{
				return false;
			}
			Transform transform2 = (serverAttachment = (string.IsNullOrWhiteSpace(socketName) ? transform : (FindNamedChild(transform, socketName) ?? transform)));
			networkAttachTarget.Value = ((networkObject != null) ? new NetworkObjectReference(networkObject) : default(NetworkObjectReference));
			networkLocalPosition.Value = transform2.InverseTransformPoint(base.transform.position);
			networkLocalRotation.Value = Quaternion.Inverse(transform2.rotation) * base.transform.rotation;
			networkAttachSocket.Value = SocketNameFor(transform2, networkObject);
			networkAttached.Value = true;
			if (base.Body != null)
			{
				base.Body.linearVelocity = Vector3.zero;
				base.Body.angularVelocity = Vector3.zero;
				base.Body.isKinematic = true;
			}
			ApplyAttachedPassThrough(passThrough: true);
			ReportStateServer(BuriedFindLifecycle.World, base.VariantStage, targetNetworkId, transform2.name, staticTargetPath);
			return true;
		}

		private void ReportAttachmentStateServer()
		{
			if (base.IsServer && !(serverAttachment == null))
			{
				NetworkObject componentInParent = serverAttachment.GetComponentInParent<NetworkObject>();
				ReportStateServer(BuriedFindLifecycle.World, base.VariantStage, (componentInParent != null) ? componentInParent.NetworkObjectId : 0, serverAttachment.name, (componentInParent == null) ? BuildHierarchyPath(serverAttachment) : string.Empty);
			}
		}

		private void DetachServer()
		{
			if (base.IsServer && networkAttached.Value)
			{
				Vector3 position = base.transform.position;
				networkAttached.Value = false;
				networkAttachTarget.Value = default;
				networkAttachSocket.Value = default;
				serverAttachment = null;
				if (base.Body != null)
				{
					base.Body.isKinematic = base.IsHeld;
				}
				ApplyAttachedPassThrough(passThrough: false);
				ReportStateServer(BuriedFindLifecycle.World, base.VariantStage, 0uL);
				PlungerRemovedClientRpc(position);
			}
		}

		[ServerRpc(RequireOwnership = false)]
		private void RequestDetachServerRpc(ServerRpcParams rpcParams = default(ServerRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendServerRpc(2374713565u, rpcParams, RpcDelivery.Reliable);
				__endSendServerRpc(ref bufferWriter, 2374713565u, rpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsServer && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (networkAttached.Value && !(base.NetworkManager == null) && base.NetworkManager.ConnectedClients.TryGetValue(rpcParams.Receive.SenderClientId, out var value) && !(value.PlayerObject == null))
			{
				PhysicsPlayerController component = value.PlayerObject.GetComponent<PhysicsPlayerController>();
				if (!(component == null) && !((component.ServerEyePosition - base.transform.position).sqrMagnitude > 20.25f))
				{
					DetachServer();
				}
			}
		}

		[ClientRpc]
		private void PlungerStickClientRpc(Vector3 worldPosition, Vector3 surfaceNormal)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(1866493890u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in worldPosition);
				bufferWriter.WriteValueSafe(in surfaceNormal);
				__endSendClientRpc(ref bufferWriter, 1866493890u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				BeginElasticAnimation(removing: false);
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.PlungerStick, base.transform, 0.93f, 0.78f);
				GameplayVfxRouter.Play(GameplayVfxEvent.ContactPuff, worldPosition, (surfaceNormal.sqrMagnitude > 0.01f) ? surfaceNormal : Vector3.up, 0.42f);
				GameplayVfxRouter.Play(GameplayVfxEvent.SnapFlash, worldPosition, (surfaceNormal.sqrMagnitude > 0.01f) ? surfaceNormal : Vector3.up, 0.34f);
			}
		}

		[ClientRpc]
		private void PlungerRemovedClientRpc(Vector3 worldPosition)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(751172325u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in worldPosition);
				__endSendClientRpc(ref bufferWriter, 751172325u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				BeginElasticAnimation(removing: true);
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.PlungerRemove, base.transform, 1.06f, 0.68f);
				GameplayVfxRouter.Play(GameplayVfxEvent.ContactPuff, worldPosition, base.transform.forward, 0.3f);
			}
		}

		private static FixedString64Bytes SocketNameFor(Transform socket, NetworkObject target)
		{
			if (socket == null || target == null || socket == target.transform)
			{
				return default;
			}
			FixedString64Bytes fs = default;
			if (FixedStringMethods.CopyFromTruncated(ref fs, socket.name) != CopyError.None || fs.Length != socket.name.Length)
			{
				return default;
			}
			return fs;
		}

		private void FollowAttachmentPresentation()
		{
			if (!networkAttached.Value)
			{
				followedSocket = null;
				followedTarget = null;
				return;
			}
			Transform transform = (base.IsServer ? serverAttachment : null);
			if (transform == null)
			{
				if (!networkAttachTarget.Value.TryGet(out var networkObject) || networkObject == null)
				{
					return;
				}
				if (networkObject != followedTarget || followedSocket == null || !followedSocketName.Equals(networkAttachSocket.Value))
				{
					followedTarget = networkObject;
					followedSocketName = networkAttachSocket.Value;
					string text = followedSocketName.ToString();
					followedSocket = (string.IsNullOrEmpty(text) ? networkObject.transform : (FindNamedChild(networkObject.transform, text) ?? networkObject.transform));
				}
				transform = followedSocket;
			}
			if (!(transform == null))
			{
				base.transform.SetPositionAndRotation(transform.TransformPoint(networkLocalPosition.Value), transform.rotation * networkLocalRotation.Value);
			}
		}

		protected override void UpdateItemPresentation()
		{
			base.UpdateItemPresentation();
			FollowAttachmentPresentation();
			if (elasticStartedAt < 0f)
			{
				return;
			}
			EnsureElasticVisual();
			if (elasticVisual == null)
			{
				return;
			}
			if (GameplayPresentationSettings.ReducedMotion)
			{
				ApplyElasticMultiplier(elasticRemoving ? Vector3.one : new Vector3(1.02f, 1.02f, 0.94f));
				elasticStartedAt = float.NegativeInfinity;
				return;
			}
			float num = (elasticRemoving ? 0.18f : 0.26f);
			float num2 = Mathf.Clamp01((Time.unscaledTime - elasticStartedAt) / num);
			Vector3 vector = BuriedFindPolishPolicy.ResolvePlungerElasticScale(num2, elasticRemoving);
			if (!elasticRemoving)
			{
				Vector3 b = new Vector3(1.02f, 1.02f, 0.94f);
				vector = Vector3.Lerp(vector, b, Mathf.SmoothStep(0f, 1f, num2));
			}
			ApplyElasticMultiplier(vector);
			if (!(num2 < 1f))
			{
				elasticStartedAt = float.NegativeInfinity;
				if (elasticRemoving)
				{
					ApplyElasticMultiplier(Vector3.one);
				}
			}
		}

		private void BeginElasticAnimation(bool removing)
		{
			EnsureElasticVisual();
			elasticRemoving = removing;
			elasticStartedAt = Time.unscaledTime;
		}

		private void EnsureElasticVisual()
		{
			if (!(elasticVisual != null) && !(base.VisualRoot == null))
			{
				elasticVisual = base.VisualRoot;
			}
		}

		private void ApplyElasticMultiplier(Vector3 multiplier)
		{
			Vector3 localScale = elasticVisual.localScale;
			Vector3 a = ((hasAppliedElasticScale && Approximately(localScale, lastAppliedElasticScale)) ? Divide(localScale, lastElasticMultiplier) : localScale);
			lastElasticMultiplier = multiplier;
			lastAppliedElasticScale = Vector3.Scale(a, multiplier);
			elasticVisual.localScale = lastAppliedElasticScale;
			hasAppliedElasticScale = true;
		}

		private static Vector3 Divide(Vector3 value, Vector3 divisor)
		{
			return new Vector3(value.x / Mathf.Max(0.0001f, divisor.x), value.y / Mathf.Max(0.0001f, divisor.y), value.z / Mathf.Max(0.0001f, divisor.z));
		}

		private static bool Approximately(Vector3 a, Vector3 b)
		{
			return (a - b).sqrMagnitude <= 1E-07f;
		}

		protected override void OnWorldRecoveryServer()
		{
			if (base.IsServer)
			{
				ApplyAttachedPassThrough(passThrough: false);
				networkAttached.Value = false;
				networkAttachTarget.Value = default;
				networkAttachSocket.Value = default;
				serverAttachment = null;
			}
		}

		private static Transform ResolveAttachmentSocket(Collider collider, Vector3 contactPoint, Vector3 contactNormal, out Vector3 surfacePoint, out Vector3 surfaceNormal)
		{
			surfacePoint = contactPoint;
			surfaceNormal = ((contactNormal.sqrMagnitude > 0.001f) ? contactNormal.normalized : Vector3.up);
			if (collider == null || collider.isTrigger)
			{
				return null;
			}
			PhysicsPlayerController componentInParent = collider.GetComponentInParent<PhysicsPlayerController>();
			if (componentInParent != null)
			{
				if (CharacterSurfaceContact.TryResolve(componentInParent.transform, contactPoint, surfaceNormal, out var socket, out var point, out var normal))
				{
					surfacePoint = point;
					surfaceNormal = normal;
					return socket;
				}
				Rigidbody attachedRigidbody = collider.attachedRigidbody;
				CrewRagdoll component = componentInParent.GetComponent<CrewRagdoll>();
				if (attachedRigidbody != null && attachedRigidbody.transform != componentInParent.transform && component != null && attachedRigidbody.transform.IsChildOf(componentInParent.transform))
				{
					return attachedRigidbody.transform;
				}
				if (TryResolveHumanoidSurface(componentInParent, contactPoint, surfaceNormal, out var socket2, out surfacePoint, out surfaceNormal))
				{
					return socket2;
				}
				if (!(component != null) || !(component.HipsAnchor != null))
				{
					return componentInParent.transform;
				}
				return component.HipsAnchor;
			}
			Rigidbody attachedRigidbody2 = collider.attachedRigidbody;
			if (!(attachedRigidbody2 != null))
			{
				return collider.transform;
			}
			return attachedRigidbody2.transform;
		}

		private static bool TryResolveHumanoidSurface(PhysicsPlayerController player, Vector3 contactPoint, Vector3 fallbackNormal, out Transform socket, out Vector3 surfacePoint, out Vector3 surfaceNormal)
		{
			socket = null;
			surfacePoint = contactPoint;
			surfaceNormal = fallbackNormal;
			Animator animator = ((player != null) ? player.GetComponentInChildren<Animator>(includeInactive: true) : null);
			if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
			{
				return false;
			}
			float bestDistanceSquared = float.PositiveInfinity;
			ConsiderBoneSegment(animator, HumanBodyBones.Hips, HumanBodyBones.Spine, 0.23f, contactPoint, fallbackNormal, ref socket, ref surfacePoint, ref surfaceNormal, ref bestDistanceSquared);
			ConsiderBoneSegment(animator, HumanBodyBones.Spine, HumanBodyBones.Chest, 0.21f, contactPoint, fallbackNormal, ref socket, ref surfacePoint, ref surfaceNormal, ref bestDistanceSquared);
			ConsiderBoneSegment(animator, HumanBodyBones.Chest, HumanBodyBones.UpperChest, 0.2f, contactPoint, fallbackNormal, ref socket, ref surfacePoint, ref surfaceNormal, ref bestDistanceSquared);
			ConsiderBoneSegment(animator, HumanBodyBones.UpperChest, HumanBodyBones.Neck, 0.17f, contactPoint, fallbackNormal, ref socket, ref surfacePoint, ref surfaceNormal, ref bestDistanceSquared);
			ConsiderBoneSegment(animator, HumanBodyBones.Neck, HumanBodyBones.Head, 0.14f, contactPoint, fallbackNormal, ref socket, ref surfacePoint, ref surfaceNormal, ref bestDistanceSquared);
			ConsiderHead(animator, contactPoint, fallbackNormal, ref socket, ref surfacePoint, ref surfaceNormal, ref bestDistanceSquared);
			ConsiderLimb(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 0.095f, 0.075f, contactPoint, fallbackNormal, ref socket, ref surfacePoint, ref surfaceNormal, ref bestDistanceSquared);
			ConsiderLimb(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 0.095f, 0.075f, contactPoint, fallbackNormal, ref socket, ref surfacePoint, ref surfaceNormal, ref bestDistanceSquared);
			ConsiderLimb(animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 0.125f, 0.095f, contactPoint, fallbackNormal, ref socket, ref surfacePoint, ref surfaceNormal, ref bestDistanceSquared);
			ConsiderLimb(animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 0.125f, 0.095f, contactPoint, fallbackNormal, ref socket, ref surfacePoint, ref surfaceNormal, ref bestDistanceSquared);
			return socket != null;
		}

		private static void ConsiderLimb(Animator animator, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end, float upperRadius, float lowerRadius, Vector3 contactPoint, Vector3 fallbackNormal, ref Transform socket, ref Vector3 surfacePoint, ref Vector3 surfaceNormal, ref float bestDistanceSquared)
		{
			ConsiderBoneSegment(animator, upper, lower, upperRadius, contactPoint, fallbackNormal, ref socket, ref surfacePoint, ref surfaceNormal, ref bestDistanceSquared);
			ConsiderBoneSegment(animator, lower, end, lowerRadius, contactPoint, fallbackNormal, ref socket, ref surfacePoint, ref surfaceNormal, ref bestDistanceSquared);
		}

		private static void ConsiderHead(Animator animator, Vector3 contactPoint, Vector3 fallbackNormal, ref Transform socket, ref Vector3 surfacePoint, ref Vector3 surfaceNormal, ref float bestDistanceSquared)
		{
			Transform boneTransform = animator.GetBoneTransform(HumanBodyBones.Head);
			if (!(boneTransform == null))
			{
				Vector3 axisPoint = boneTransform.position + boneTransform.up * 0.07f;
				ConsiderSurfaceCandidate(boneTransform, axisPoint, 0.155f, contactPoint, fallbackNormal, ref socket, ref surfacePoint, ref surfaceNormal, ref bestDistanceSquared);
			}
		}

		private static void ConsiderBoneSegment(Animator animator, HumanBodyBones startBone, HumanBodyBones endBone, float radius, Vector3 contactPoint, Vector3 fallbackNormal, ref Transform socket, ref Vector3 surfacePoint, ref Vector3 surfaceNormal, ref float bestDistanceSquared)
		{
			Transform boneTransform = animator.GetBoneTransform(startBone);
			Transform boneTransform2 = animator.GetBoneTransform(endBone);
			if (!(boneTransform == null) && !(boneTransform2 == null))
			{
				Vector3 rhs = boneTransform2.position - boneTransform.position;
				float sqrMagnitude = rhs.sqrMagnitude;
				float t = ((sqrMagnitude > 1E-06f) ? Mathf.Clamp01(Vector3.Dot(contactPoint - boneTransform.position, rhs) / sqrMagnitude) : 0f);
				Vector3 axisPoint = Vector3.Lerp(boneTransform.position, boneTransform2.position, t);
				ConsiderSurfaceCandidate(boneTransform, axisPoint, radius, contactPoint, fallbackNormal, ref socket, ref surfacePoint, ref surfaceNormal, ref bestDistanceSquared);
			}
		}

		private static void ConsiderSurfaceCandidate(Transform candidateSocket, Vector3 axisPoint, float radius, Vector3 contactPoint, Vector3 fallbackNormal, ref Transform socket, ref Vector3 surfacePoint, ref Vector3 surfaceNormal, ref float bestDistanceSquared)
		{
			float num = Mathf.Max(0.25f, (Mathf.Abs(candidateSocket.lossyScale.x) + Mathf.Abs(candidateSocket.lossyScale.y) + Mathf.Abs(candidateSocket.lossyScale.z)) / 3f);
			Vector3 vector = contactPoint - axisPoint;
			Vector3 vector2 = ((vector.sqrMagnitude > 1E-06f) ? vector.normalized : ((fallbackNormal.sqrMagnitude > 1E-06f) ? fallbackNormal.normalized : candidateSocket.forward));
			Vector3 vector3 = axisPoint + vector2 * radius * num;
			float sqrMagnitude = (contactPoint - vector3).sqrMagnitude;
			if (!(sqrMagnitude >= bestDistanceSquared))
			{
				bestDistanceSquared = sqrMagnitude;
				socket = candidateSocket;
				surfacePoint = vector3;
				surfaceNormal = vector2;
			}
		}

		private static bool IsProceduralHay(Collider collider)
		{
			if (collider == null)
			{
				return true;
			}
			if (collider.GetComponentInParent<HayDomeRenderer>() != null)
			{
				return true;
			}
			if (collider.GetComponentInParent<HayExcavationCollider>() != null)
			{
				return true;
			}
			string text = collider.name;
			if (text.IndexOf("hay collision", StringComparison.OrdinalIgnoreCase) < 0)
			{
				return text.IndexOf("hay dome", StringComparison.OrdinalIgnoreCase) >= 0;
			}
			return true;
		}

		private void ApplyAttachedPassThrough(bool passThrough)
		{
			if (passThrough)
			{
				if (attachedPassThroughApplied)
				{
					return;
				}
				attachedColliders = GetComponentsInChildren<Collider>(includeInactive: true);
				attachedTriggerStates = new bool[attachedColliders.Length];
				for (int i = 0; i < attachedColliders.Length; i++)
				{
					Collider collider = attachedColliders[i];
					if (!(collider == null))
					{
						attachedTriggerStates[i] = collider.isTrigger;
						collider.isTrigger = true;
					}
				}
				attachedPassThroughApplied = true;
			}
			else
			{
				if (!attachedPassThroughApplied)
				{
					return;
				}
				int num = Mathf.Min(attachedColliders.Length, attachedTriggerStates.Length);
				for (int j = 0; j < num; j++)
				{
					Collider collider2 = attachedColliders[j];
					if (collider2 != null)
					{
						collider2.isTrigger = attachedTriggerStates[j];
					}
				}
				attachedColliders = Array.Empty<Collider>();
				attachedTriggerStates = Array.Empty<bool>();
				attachedPassThroughApplied = false;
			}
		}

		private static string BuildHierarchyPath(Transform target)
		{
			if (target == null)
			{
				return string.Empty;
			}
			string text = target.name;
			while (target.parent != null)
			{
				target = target.parent;
				text = target.name + "/" + text;
			}
			return text;
		}

		private static Transform FindNamedChild(Transform root, string childName)
		{
			if (root == null)
			{
				return null;
			}
			if (string.Equals(root.name, childName, StringComparison.Ordinal))
			{
				return root;
			}
			for (int i = 0; i < root.childCount; i++)
			{
				Transform transform = FindNamedChild(root.GetChild(i), childName);
				if (transform != null)
				{
					return transform;
				}
			}
			return null;
		}

		protected override void __initializeVariables()
		{
			if (networkAttached == null)
			{
				throw new Exception("PlungerFindItemBase.networkAttached cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkAttached.Initialize(this);
			__nameNetworkVariable(networkAttached, "networkAttached");
			NetworkVariableFields.Add(networkAttached);
			if (networkAttachTarget == null)
			{
				throw new Exception("PlungerFindItemBase.networkAttachTarget cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkAttachTarget.Initialize(this);
			__nameNetworkVariable(networkAttachTarget, "networkAttachTarget");
			NetworkVariableFields.Add(networkAttachTarget);
			if (networkLocalPosition == null)
			{
				throw new Exception("PlungerFindItemBase.networkLocalPosition cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkLocalPosition.Initialize(this);
			__nameNetworkVariable(networkLocalPosition, "networkLocalPosition");
			NetworkVariableFields.Add(networkLocalPosition);
			if (networkLocalRotation == null)
			{
				throw new Exception("PlungerFindItemBase.networkLocalRotation cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkLocalRotation.Initialize(this);
			__nameNetworkVariable(networkLocalRotation, "networkLocalRotation");
			NetworkVariableFields.Add(networkLocalRotation);
			if (networkAttachSocket == null)
			{
				throw new Exception("PlungerFindItemBase.networkAttachSocket cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkAttachSocket.Initialize(this);
			__nameNetworkVariable(networkAttachSocket, "networkAttachSocket");
			NetworkVariableFields.Add(networkAttachSocket);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(231257592u, __rpc_handler_231257592, "PlungerDropClientRpc", RpcInvokePermission.Server);
			__registerRpc(2374713565u, __rpc_handler_2374713565, "RequestDetachServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(1866493890u, __rpc_handler_1866493890, "PlungerStickClientRpc", RpcInvokePermission.Server);
			__registerRpc(751172325u, __rpc_handler_751172325, "PlungerRemovedClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_231257592(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out float value, default(FastBufferWriter.ForPrimitives));
				((PlungerFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PlungerFindItemBase)target).PlungerDropClientRpc(value);
				((PlungerFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2374713565(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ServerRpcParams server = rpcParams.Server;
				((PlungerFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PlungerFindItemBase)target).RequestDetachServerRpc(server);
				((PlungerFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1866493890(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out Vector3 value2);
				((PlungerFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PlungerFindItemBase)target).PlungerStickClientRpc(value, value2);
				((PlungerFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_751172325(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				((PlungerFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PlungerFindItemBase)target).PlungerRemovedClientRpc(value);
				((PlungerFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "PlungerFindItemBase";
		}
	}
}
