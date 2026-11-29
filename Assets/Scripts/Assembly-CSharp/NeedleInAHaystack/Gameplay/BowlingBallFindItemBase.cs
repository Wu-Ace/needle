using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public class BowlingBallFindItemBase : ChargedBuriedFindItem
	{
		[Header("Bowling throw tuning")]
		[Tooltip("Multiplies the shared charged-throw impulse. Increase this to make a fully charged bowling ball launch farther without changing lighter buried props.")]
		[SerializeField]
		[Range(1f, 3f)]
		private float bowlingThrowForceMultiplier = 2f;

		[SerializeField]
		[Min(0f)]
		private float minimumImpactSpeed = 2.5f;

		[Tooltip("A player is only knocked into a temporary ragdoll above this real impact speed. Ordinary rolling and light bumps remain harmless.")]
		[SerializeField]
		[Min(3f)]
		private float playerRagdollImpactSpeed = 6.5f;

		[SerializeField]
		[Range(1.5f, 4f)]
		private float playerRagdollSeconds = 2.25f;

		[SerializeField]
		[Min(0.1f)]
		private float quietRollAngularSpeed = 1.1f;

		[SerializeField]
		[Min(0.1f)]
		private float fullRollAngularSpeed = 14f;

		[Tooltip("Speed lost per second while rolling on a supporting surface. Does not damp airborne throws.")]
		[SerializeField]
		[Min(0f)]
		private float groundRollingDeceleration = 1.8f;

		private float lastGroundContactAt = float.NegativeInfinity;

		private Vector3 groundContactNormal = Vector3.up;

		private Vector3 groundContactVelocity;

		private bool rollCueActive;

		private readonly ImpactContactEpisodeGate impactEpisodes = new ImpactContactEpisodeGate();

		private Transform wobbleVisual;

		private Quaternion wobbleBaseRotation;

		private float wobbleStartedAt = float.NegativeInfinity;

		private float wobbleStrength;

		private const float NonGroundImpactShare = 0.6f;

		protected override float ThrowWhooshPitch => 0.68f;

		protected override float ThrowWhooshVolume => 0.72f;

		protected override float AirborneWhooshThreshold => 6.2f;

		protected override GameplaySfxEvent? DropSoundEvent => null;

		public float BowlingThrowForceMultiplier => bowlingThrowForceMultiplier;

		protected override float ThrownImpactMultiplier => 1.65f;

		protected override float? ThrownDamageSeconds => 6f;

		protected override float ResolveThrowImpulse(float baseImpulse)
		{
			return Mathf.Max(0f, baseImpulse) * Mathf.Clamp(bowlingThrowForceMultiplier, 1f, 3f);
		}

		protected override void OnCollisionEnter(Collision collision)
		{
			base.OnCollisionEnter(collision);
			NoteGroundContact(collision);
			if (base.IsServer && !(base.Body == null) && collision != null)
			{
				float num = (IsGround(collision.collider) ? minimumImpactSpeed : (minimumImpactSpeed * 0.6f));
				if (!(collision.relativeVelocity.magnitude < num))
				{
					PlayImpactFeedbackServer(collision, num);
					TryRagdollPlayerServer(collision);
				}
			}
		}

		private static bool IsGround(Collider collider)
		{
			if (!(collider == null))
			{
				return BuriedFindPolishPolicy.IsSoftSurface(collider);
			}
			return true;
		}

		private static bool IsLiving(Collider collider)
		{
			if (collider != null)
			{
				if (!(collider.GetComponentInParent<PigNpcItem>() != null) && !(collider.GetComponentInParent<HorseNpcItem>() != null) && !(collider.GetComponentInParent<SnakeAgent>() != null))
				{
					return collider.GetComponentInParent<PlayerVitals>() != null;
				}
				return true;
			}
			return false;
		}

		private void OnCollisionStay(Collision collision)
		{
			NoteGroundContact(collision);
		}

		private void NoteGroundContact(Collision collision)
		{
			if (!base.IsServer || base.IsHeld || base.InventoryStowed || collision == null)
			{
				return;
			}
			for (int i = 0; i < collision.contactCount; i++)
			{
				ContactPoint contact = collision.GetContact(i);
				if (!(Vector3.Dot(contact.normal, Vector3.up) < 0.5f))
				{
					lastGroundContactAt = Time.fixedTime;
					groundContactNormal = contact.normal;
					groundContactVelocity = ((collision.rigidbody != null) ? collision.rigidbody.GetPointVelocity(contact.point) : Vector3.zero);
					break;
				}
			}
		}

		internal static void ApplyGroundRollingResistance(Rigidbody body, Vector3 normal, Vector3 supportVelocity, float deceleration, float deltaTime)
		{
			if (!(body == null) && !body.isKinematic && !(deceleration <= 0f) && !(deltaTime <= 0f) && !(Vector3.Dot(body.linearVelocity - supportVelocity, normal) > 0.25f))
			{
				Vector3 vector = Vector3.ProjectOnPlane(body.linearVelocity - supportVelocity, normal);
				float magnitude = vector.magnitude;
				float num = Mathf.Max(0f, magnitude - deceleration * deltaTime);
				float num2 = ((magnitude > 0.001f) ? (num / magnitude) : 0f);
				body.linearVelocity -= vector * (1f - num2);
				body.angularVelocity *= num2;
			}
		}

		protected virtual void OnCollisionExit(Collision collision)
		{
			if (base.IsServer && collision != null)
			{
				impactEpisodes.NoteSeparation(ResolveContactKey(collision), Time.timeAsDouble, 0.45);
			}
		}

		protected override void OnServerFixedUpdate()
		{
			base.OnServerFixedUpdate();
			if (!base.IsServer || base.IsHeld || base.InventoryStowed || base.Body == null || base.Body.isKinematic)
			{
				rollCueActive = false;
				lastGroundContactAt = float.NegativeInfinity;
				return;
			}
			if (Time.fixedTime - lastGroundContactAt <= Time.fixedDeltaTime * 1.5f)
			{
				ApplyGroundRollingResistance(base.Body, groundContactNormal, groundContactVelocity, groundRollingDeceleration, Time.fixedDeltaTime);
			}
			float num = BuriedFindPolishPolicy.ResolveBowlingRollIntensity(base.Body.angularVelocity.magnitude, quietRollAngularSpeed, fullRollAngularSpeed);
			RaycastHit hitInfo;
			if (num <= 0.015f)
			{
				rollCueActive = false;
			}
			else if (!rollCueActive && Physics.Raycast(base.Body.worldCenterOfMass + Vector3.up * 0.12f, Vector3.down, out hitInfo, 0.95f, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore))
			{
				rollCueActive = true;
				BowlingRollClientRpc(hitInfo.point, (byte)Mathf.RoundToInt(num * 255f), BuriedFindPolishPolicy.IsSoftSurface(hitInfo.collider));
			}
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void BowlingRollClientRpc(Vector3 contactPoint, byte quantizedIntensity, bool softSurface)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(646268840u, clientRpcParams, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in contactPoint);
				bufferWriter.WriteValueSafe(in quantizedIntensity, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in softSurface, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 646268840u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				float num = (float)(int)quantizedIntensity / 255f;
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.BowlingRoll, base.transform, BuriedFindPolishPolicy.ResolveBowlingSurfacePitch(softSurface), Mathf.Lerp(0.08f, softSurface ? 0.2f : 0.26f, num));
				if (num > 0.42f)
				{
					GameplayVfxRouter.Play(GameplayVfxEvent.ContactPuff, contactPoint, Vector3.up, Mathf.Lerp(0.1f, softSurface ? 0.34f : 0.22f, num));
				}
			}
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void BowlingImpactClientRpc(Vector3 contactPoint, Vector3 contactNormal, byte quantizedStrength, bool softSurface, bool living)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(604262985u, clientRpcParams, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in contactPoint);
				bufferWriter.WriteValueSafe(in contactNormal);
				bufferWriter.WriteValueSafe(in quantizedStrength, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in softSurface, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in living, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 604262985u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				float t = (float)(int)quantizedStrength / 255f;
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.BowlingImpact, base.transform, BuriedFindPolishPolicy.ResolveBowlingSurfacePitch(softSurface), Mathf.Lerp(0.32f, 0.9f, t));
				if (living)
				{
					GameplayEventSfx.PlayWorld(GameplaySfxEvent.BodyImpact, contactPoint, Mathf.Lerp(0.9f, 1f, t), Mathf.Lerp(0.75f, 1.1f, t));
				}
				GameplayVfxRouter.Play(GameplayVfxEvent.ContactPuff, contactPoint, (contactNormal.sqrMagnitude > 0.01f) ? contactNormal : Vector3.up, Mathf.Lerp(0.25f, 0.72f, t));
				wobbleStrength = Mathf.Lerp(2.5f, 8f, t);
				wobbleStartedAt = Time.unscaledTime;
			}
		}

		protected override void UpdateItemPresentation()
		{
			base.UpdateItemPresentation();
			if (wobbleStartedAt < 0f)
			{
				return;
			}
			EnsureWobbleVisual();
			if (wobbleVisual == null)
			{
				return;
			}
			if (GameplayPresentationSettings.ReducedMotion)
			{
				wobbleVisual.localRotation = wobbleBaseRotation;
				wobbleStartedAt = float.NegativeInfinity;
				return;
			}
			float num = (Time.unscaledTime - wobbleStartedAt) / 0.28f;
			if (num >= 1f)
			{
				wobbleVisual.localRotation = wobbleBaseRotation;
				wobbleStartedAt = float.NegativeInfinity;
			}
			else
			{
				float num2 = 1f - num;
				float num3 = Mathf.Sin(num * MathF.PI * 4f) * wobbleStrength * num2;
				wobbleVisual.localRotation = wobbleBaseRotation * Quaternion.Euler(num3, 0f, (0f - num3) * 0.65f);
			}
		}

		private void PlayImpactFeedbackServer(Collision collision, float threshold)
		{
			double timeAsDouble = Time.timeAsDouble;
			float magnitude = collision.relativeVelocity.magnitude;
			bool num = impactEpisodes.TryBeginContact(ResolveContactKey(collision), timeAsDouble, magnitude, threshold, threshold * 1.35f, 0.16f, 0.18);
			impactEpisodes.Prune(timeAsDouble, 20.0);
			if (num)
			{
				ContactPoint contactPoint = ((collision.contactCount > 0) ? collision.GetContact(0) : default(ContactPoint));
				Collider collider = ((contactPoint.otherCollider != null) ? contactPoint.otherCollider : collision.collider);
				float num2 = Mathf.InverseLerp(threshold, minimumImpactSpeed * 3f, magnitude);
				BowlingImpactClientRpc((collision.contactCount > 0) ? contactPoint.point : base.transform.position, (collision.contactCount > 0) ? contactPoint.normal : Vector3.up, (byte)Mathf.RoundToInt(num2 * 255f), BuriedFindPolishPolicy.IsSoftSurface(collider), IsLiving(collider));
			}
		}

		private void TryRagdollPlayerServer(Collision collision)
		{
			if (!WasRecentlyThrown(2.5f) || collision == null || base.Body == null)
			{
				return;
			}
			float num = Mathf.Max(base.Body.linearVelocity.magnitude, collision.relativeVelocity.magnitude);
			if (num < Mathf.Max(3f, playerRagdollImpactSpeed))
			{
				return;
			}
			PlayerVitals playerVitals = ((collision.collider != null) ? collision.collider.GetComponentInParent<PlayerVitals>() : null);
			if (!(playerVitals == null))
			{
				Vector3 vector = Vector3.ProjectOnPlane((base.Body.linearVelocity.sqrMagnitude > 0.04f) ? base.Body.linearVelocity.normalized : ((collision.relativeVelocity.sqrMagnitude > 0.04f) ? collision.relativeVelocity.normalized : base.transform.forward), Vector3.up);
				if (vector.sqrMagnitude < 0.01f)
				{
					vector = Vector3.ProjectOnPlane(base.transform.forward, Vector3.up);
				}
				if (vector.sqrMagnitude < 0.01f)
				{
					vector = Vector3.forward;
				}
				vector.Normalize();
				float t = Mathf.InverseLerp(playerRagdollImpactSpeed, 16f, num);
				Vector3 inheritedImpulse = vector * Mathf.Lerp(3.2f, 6.5f, t) + Vector3.up * Mathf.Lerp(0.5f, 1.15f, t);
				if (playerVitals.TryBowlingStrikeServer(playerRagdollSeconds, inheritedImpulse))
				{
					CaptureBowlingKnockoutRpc(playerVitals.transform.position, playerVitals.OwnerClientId);
				}
			}
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
		private void CaptureBowlingKnockoutRpc(Vector3 position, ulong victim)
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
					InvokePermission = RpcInvokePermission.Server
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(3669381019u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in position);
				BytePacker.WriteValueBitPacked(bufferWriter, victim);
				__endSendRpc(ref bufferWriter, 3669381019u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				SessionRecapCapture.RequestMoment(SessionRecapMomentKind.BowlingKnockout, position, victim, ulong.MaxValue, 96);
			}
		}

		private static ulong ResolveContactKey(Collision collision)
		{
			NetworkObject networkObject = ((collision.collider != null) ? collision.collider.GetComponentInParent<NetworkObject>() : null);
			if (networkObject != null && networkObject.IsSpawned)
			{
				return networkObject.NetworkObjectId;
			}
			UnityEngine.Object obj = ((collision.rigidbody != null) ? ((Component)collision.rigidbody) : ((Component)collision.collider));
			return (ulong)(long.MinValue | (uint)((obj != null) ? obj.GetInstanceID() : 0));
		}

		private void EnsureWobbleVisual()
		{
			if (!(wobbleVisual != null) && !(base.VisualRoot == null))
			{
				Renderer componentInChildren = base.VisualRoot.GetComponentInChildren<Renderer>(includeInactive: true);
				wobbleVisual = ((componentInChildren != null) ? componentInChildren.transform : base.VisualRoot);
				wobbleBaseRotation = wobbleVisual.localRotation;
			}
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(646268840u, __rpc_handler_646268840, "BowlingRollClientRpc", RpcInvokePermission.Server);
			__registerRpc(604262985u, __rpc_handler_604262985, "BowlingImpactClientRpc", RpcInvokePermission.Server);
			__registerRpc(3669381019u, __rpc_handler_3669381019, "CaptureBowlingKnockoutRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_646268840(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out byte value2, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out bool value3, default(FastBufferWriter.ForPrimitives));
				((BowlingBallFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((BowlingBallFindItemBase)target).BowlingRollClientRpc(value, value2, value3);
				((BowlingBallFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_604262985(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out Vector3 value2);
				reader.ReadValueSafe(out byte value3, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out bool value4, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out bool value5, default(FastBufferWriter.ForPrimitives));
				((BowlingBallFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((BowlingBallFindItemBase)target).BowlingImpactClientRpc(value, value2, value3, value4, value5);
				((BowlingBallFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3669381019(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				ByteUnpacker.ReadValueBitPacked(reader, out ulong value2);
				((BowlingBallFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((BowlingBallFindItemBase)target).CaptureBowlingKnockoutRpc(value, value2);
				((BowlingBallFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "BowlingBallFindItemBase";
		}
	}
}
