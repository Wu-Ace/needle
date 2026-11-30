using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public class ChargedBuriedFindItem : BuriedFindItem
	{
		[Header("Charged throw")]
		[SerializeField]
		[Min(0.1f)]
		private float fullChargeSeconds = 1.1f;

		[Tooltip("Minimum launch impulse for this specific item prefab.")]
		[SerializeField]
		[Min(0f)]
		private float minimumThrowImpulse = 2.5f;

		[Tooltip("Maximum launch impulse for this specific item prefab at full charge.")]
		[SerializeField]
		[Min(0.1f)]
		private float maximumThrowImpulse = 10f;

		[SerializeField]
		[Min(0f)]
		private float upwardAimBias = 0.08f;

		[SerializeField]
		[Min(0f)]
		private float maximumAimDifferenceDegrees = 16f;

		[SerializeField]
		[Min(0f)]
		private float throwerCollisionGraceSeconds = 0.2f;

		[SerializeField]
		[Min(0f)]
		private float throwSpinImpulse = 1.4f;

		[Header("Throw presentation")]
		[SerializeField]
		[Min(0f)]
		private float maximumChargePullback = 0.18f;

		[SerializeField]
		[Min(0f)]
		private float followThroughDistance = 0.13f;

		[SerializeField]
		[Min(0.01f)]
		private float followThroughSeconds = 0.14f;

		[SerializeField]
		[Min(0.1f)]
		private float airborneWhooshSpeed = 7.5f;

		[SerializeField]
		[Min(0.05f)]
		private float airborneWhooshInterval = 0.62f;

		private readonly List<(Collider item, Collider holder)> ignoredCollisions = new List<(Collider, Collider)>(16);

		private double serverChargeStartedAt = -1.0;

		private float restoreCollisionAt;

		private float thrownAt = -100f;

		private float ownerChargeStartedAt = -1f;

		private float ownerCharge01;

		private float ownerFollowThroughUntil = -1f;

		private float ownerFollowThroughStrength;

		private float nextOwnerStrainCueAt = 0.24f;

		private float nextAirborneWhooshAt;

		private float nextImpactKnockbackAt;

		private float nextDropCueAt;

		private bool dropVfxArmed;

		private ThrownDamageSource serverThrownDamageSource;

		protected ulong LastThrowerClientIdServer { get; private set; } = ulong.MaxValue;

		internal ulong RoyaleLastThrowerServer => LastThrowerClientIdServer;

		protected float LastThrowChargeServer { get; private set; }

		protected virtual float ThrowWhooshPitch => 1f;

		protected virtual float ThrowWhooshVolume => 0.55f;

		protected virtual float AirborneWhooshThreshold => airborneWhooshSpeed;

		protected virtual float ThrownImpactMultiplier => 1f;

		protected virtual GameplaySfxEvent? DropSoundEvent => GameplaySfxEvent.TinyObjectDrop;

		internal float FullChargeSeconds => Mathf.Max(0.1f, fullChargeSeconds);

		protected virtual ThrownDamageKind DamageClassification => ThrownDamageKind.Generic;

		protected virtual float? ThrownDamageSeconds => null;

		protected bool WasRecentlyThrown(float seconds = 1.5f)
		{
			if (base.IsServer)
			{
				return Time.unscaledTime - thrownAt <= Mathf.Max(0f, seconds);
			}
			return false;
		}

		internal bool WasThrownWithinServer(float seconds)
		{
			return WasRecentlyThrown(seconds);
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			if (base.IsServer)
			{
				serverThrownDamageSource = GetComponent<ThrownDamageSource>();
				if (serverThrownDamageSource == null)
				{
					serverThrownDamageSource = base.gameObject.AddComponent<ThrownDamageSource>();
				}
				serverThrownDamageSource.ConfigureServer(DamageClassification);
			}
		}

		protected override void OnDisable()
		{
			ChargedThrowAudioPresentation.EndCharge(this);
			ownerChargeStartedAt = -1f;
			base.OnDisable();
		}

		protected virtual void OnCollisionEnter(Collision collision)
		{
			if (base.IsServer && collision != null)
			{
				float magnitude = collision.relativeVelocity.magnitude;
				if (DropSoundEvent.HasValue && !base.IsHeld && !base.InventoryStowed && base.Body != null && !base.Body.isKinematic && magnitude >= 0.85f && Time.unscaledTime >= nextDropCueAt)
				{
					nextDropCueAt = Time.unscaledTime + 0.42f;
					ContactPoint contactPoint = ((collision.contactCount > 0) ? collision.GetContact(0) : default(ContactPoint));
					Vector3 contactPoint2 = ((collision.contactCount > 0) ? contactPoint.point : base.transform.position);
					Vector3 contactNormal = ((collision.contactCount > 0 && contactPoint.normal.sqrMagnitude > 0.0001f) ? contactPoint.normal : Vector3.up);
					DropCueClientRpc(DropSoundEvent.Value, (byte)Mathf.RoundToInt(Mathf.InverseLerp(0.85f, 5f, magnitude) * 255f), contactPoint2, contactNormal, dropVfxArmed);
					dropVfxArmed = false;
				}
				if (WasRecentlyThrown(2.5f) && !(Time.unscaledTime < nextImpactKnockbackAt) && ThrownImpactKnockback.TryApply(collision, base.Body, ThrownImpactMultiplier))
				{
					nextImpactKnockbackAt = Time.unscaledTime + 0.14f;
				}
			}
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void DropCueClientRpc(GameplaySfxEvent eventType, byte quantizedStrength, Vector3 contactPoint, Vector3 contactNormal, bool playDropVfx)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(3573609396u, clientRpcParams, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in eventType, default(FastBufferWriter.ForEnums));
				bufferWriter.WriteValueSafe(in quantizedStrength, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in contactPoint);
				bufferWriter.WriteValueSafe(in contactNormal);
				bufferWriter.WriteValueSafe(in playDropVfx, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 3573609396u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				float t = (float)(int)quantizedStrength / 255f;
				GameplayEventSfx.PlayAttached(eventType, base.transform, Mathf.Lerp(0.97f, 1.04f, t), Mathf.Lerp(0.3f, 0.72f, t));
				if (playDropVfx)
				{
					GameplayVfxRouter.Play(GameplayVfxEvent.ContactPuff, contactPoint + contactNormal.normalized * 0.025f, contactNormal, Mathf.Lerp(0.45f, 1f, t));
				}
			}
		}

		protected override void OnPickedUpServer(HandheldItemController holder, HandSide hand)
		{
			serverChargeStartedAt = -1.0;
			base.OnPickedUpServer(holder, hand);
		}

		protected override void OnReleasedServer(HandheldItemController holder, bool forced)
		{
			serverChargeStartedAt = -1.0;
			ChargedThrowAudioPresentation.EndCharge(this);
			ownerChargeStartedAt = -1f;
			dropVfxArmed = true;
			base.OnReleasedServer(holder, forced);
		}

		public override void BeginChargedThrowOwner(HandheldItemController holder)
		{
			if (UsesChargedThrowInput && base.IsHeld && !(holder == null) && holder.IsOwner)
			{
				ownerChargeStartedAt = Time.unscaledTime;
				ownerCharge01 = 0f;
				ownerFollowThroughUntil = -1f;
				nextOwnerStrainCueAt = 0.24f;
				ChargedThrowAudioPresentation.BeginCharge(this, base.transform, FullChargeSeconds);
				BeginChargeServerRpc();
			}
		}

		public override void ReleaseChargedThrowOwner(HandheldItemController holder)
		{
			if (base.IsHeld && !(holder == null) && holder.IsOwner)
			{
				ownerCharge01 = ResolveOwnerCharge01();
				ownerChargeStartedAt = -1f;
				ownerFollowThroughStrength = Mathf.Lerp(0.35f, 1f, ownerCharge01);
				ownerFollowThroughUntil = Time.unscaledTime + followThroughSeconds;
				BuriedFindPolishPresentation.ClearThrowCharge(this);
				ChargedThrowAudioPresentation.EndCharge(this);
				Vector3 requestedDirection = (holder.TryGetViewPose(authoritativeServerPose: false, out var pose) ? (pose.rotation * Vector3.forward) : base.transform.forward);
				ReleaseChargeServerRpc(requestedDirection);
			}
		}

		public override void CancelChargedThrowPresentationOwner(HandheldItemController holder)
		{
			if (!(holder == null) && holder.IsOwner)
			{
				ownerChargeStartedAt = -1f;
				ownerCharge01 = 0f;
				BuriedFindPolishPresentation.ClearThrowCharge(this);
				ChargedThrowAudioPresentation.EndCharge(this);
			}
		}

		public override void CancelChargedThrowForEquipmentChangeOwner(HandheldItemController holder)
		{
			bool num = ownerChargeStartedAt >= 0f;
			CancelChargedThrowPresentationOwner(holder);
			if (num && base.IsSpawned && base.IsHeld)
			{
				CancelChargeServerRpc();
			}
		}

		public override Pose GetHeldPose(HandheldItemController holder, bool authoritativeServerPose)
		{
			Pose heldPose = base.GetHeldPose(holder, authoritativeServerPose);
			float charge = (authoritativeServerPose ? ResolveServerCharge01() : ResolveOwnerCharge01());
			bool flag = !authoritativeServerPose && GameplayPresentationSettings.ReducedMotion;
			if (!flag)
			{
				float num = BuriedFindPolishPolicy.ResolveChargePullback(charge, maximumChargePullback);
				heldPose.position -= heldPose.rotation * Vector3.forward * num;
			}
			if (!authoritativeServerPose && !flag && Time.unscaledTime < ownerFollowThroughUntil)
			{
				float num2 = Mathf.Sin(Mathf.Clamp01(Mathf.InverseLerp(ownerFollowThroughUntil, ownerFollowThroughUntil - Mathf.Max(0.01f, followThroughSeconds), Time.unscaledTime)) * MathF.PI);
				heldPose.position += heldPose.rotation * Vector3.forward * (followThroughDistance * ownerFollowThroughStrength * num2);
			}
			return heldPose;
		}

		[ServerRpc(RequireOwnership = false)]
		private void BeginChargeServerRpc(ServerRpcParams rpcParams = default(ServerRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendServerRpc(57389570u, rpcParams, RpcDelivery.Reliable);
				__endSendServerRpc(ref bufferWriter, 57389570u, rpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (UsesChargedThrowInput && base.IsHeld && base.HolderClientId == rpcParams.Receive.SenderClientId)
				{
					serverChargeStartedAt = base.NetworkManager.ServerTime.Time;
				}
			}
		}

		[ServerRpc(RequireOwnership = false)]
		private void CancelChargeServerRpc(ServerRpcParams rpcParams = default(ServerRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendServerRpc(4031702236u, rpcParams, RpcDelivery.Reliable);
				__endSendServerRpc(ref bufferWriter, 4031702236u, rpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsHeld && base.HolderClientId == rpcParams.Receive.SenderClientId)
				{
					serverChargeStartedAt = -1.0;
				}
			}
		}

		[ServerRpc(RequireOwnership = false)]
		private void ReleaseChargeServerRpc(Vector3 requestedDirection, ServerRpcParams rpcParams = default(ServerRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendServerRpc(218392777u, rpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in requestedDirection);
				__endSendServerRpc(ref bufferWriter, 218392777u, rpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute || (!networkManager.IsServer && !networkManager.IsHost))
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (!UsesChargedThrowInput || !base.IsHeld || base.HolderClientId != rpcParams.Receive.SenderClientId || !TryResolveHolder(out var holder))
			{
				return;
			}
			Vector3 vector = base.transform.forward;
			if (holder.TryGetViewPose(authoritativeServerPose: true, out var pose))
			{
				vector = pose.rotation * Vector3.forward;
			}
			if (!IsFinite(requestedDirection) || requestedDirection.sqrMagnitude < 0.5f || Vector3.Angle(vector, requestedDirection) > maximumAimDifferenceDegrees)
			{
				requestedDirection = vector;
			}
			double num = ((serverChargeStartedAt < 0.0) ? base.NetworkManager.ServerTime.Time : serverChargeStartedAt);
			float num2 = Mathf.Clamp01((float)(base.NetworkManager.ServerTime.Time - num) / Mathf.Max(0.1f, fullChargeSeconds));
			serverChargeStartedAt = -1.0;
			float t = num2 * num2 * (3f - 2f * num2);
			float impulse = ResolveThrowImpulse(Mathf.Lerp(minimumThrowImpulse, maximumThrowImpulse, t));
			Vector3 normalized = (requestedDirection.normalized + Vector3.up * upwardAimBias).normalized;
			Collider[] componentsInChildren = holder.GetComponentsInChildren<Collider>(includeInactive: true);
			Collider[] componentsInChildren2 = GetComponentsInChildren<Collider>(includeInactive: true);
			if (!TryResolveHeldThrowPosition(holder, out var position, out var canThrow) || !TryVoluntaryDropServer(holder, base.HoldingHand, out var _))
			{
				return;
			}
			SetServerPose(position, base.transform.rotation, dynamic: false);
			IgnoreHolderCollisions(componentsInChildren2, componentsInChildren);
			if (!canThrow)
			{
				if (base.Body != null)
				{
					base.Body.linearVelocity = Vector3.zero;
					base.Body.angularVelocity = Vector3.zero;
				}
				return;
			}
			if (base.Body != null)
			{
				base.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
				base.Body.linearVelocity = Vector3.zero;
				base.Body.angularVelocity = Vector3.zero;
				base.Body.linearVelocity = ResolveLaunchVelocity(holder, position, normalized, num2, impulse);
				Vector3 vector2 = Vector3.Cross(Vector3.up, normalized);
				if (vector2.sqrMagnitude < 0.01f)
				{
					vector2 = Vector3.right;
				}
				base.Body.AddTorque(vector2.normalized * throwSpinImpulse, ForceMode.Impulse);
			}
			thrownAt = Time.unscaledTime;
			LastThrowChargeServer = num2;
			ThrownFeedbackClientRpc(base.transform.position, num2);
			OnThrownServer(holder, normalized, impulse);
			ReportStateServer(BuriedFindLifecycle.World, base.VariantStage, 0uL);
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void ThrownFeedbackClientRpc(Vector3 worldPosition, float charge01)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(2814081819u, clientRpcParams, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in worldPosition);
				bufferWriter.WriteValueSafe(in charge01, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 2814081819u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ChargedThrowAudioPresentation.PlayReleaseWhoosh(base.transform, ThrowWhooshPitch, ThrowWhooshVolume * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(charge01)));
				GameplayVfxRouter.Play(GameplayVfxEvent.ThrowChargePulse, worldPosition, base.transform.forward, Mathf.Lerp(0.35f, 0.9f, Mathf.Clamp01(charge01)));
			}
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void AirborneWhooshClientRpc(byte quantizedSpeed)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(1023906506u, clientRpcParams, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in quantizedSpeed, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 1023906506u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				float t = (float)(int)quantizedSpeed / 255f;
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.BowlingWhoosh, base.transform, ThrowWhooshPitch, ThrowWhooshVolume * Mathf.Lerp(0.22f, 0.62f, t));
			}
		}

		protected virtual void OnThrownServer(HandheldItemController previousHolder, Vector3 direction, float impulse)
		{
			LastThrowerClientIdServer = ((previousHolder != null) ? previousHolder.OwnerClientId : ulong.MaxValue);
			NeedleRunFunStats.RecordThrow(LastThrowerClientIdServer, base.transform.position);
			Vector3 throwOrigin = ((previousHolder != null) ? previousHolder.transform.position : base.transform.position);
			float? thrownDamageSeconds = ThrownDamageSeconds;
			if (thrownDamageSeconds.HasValue)
			{
				float valueOrDefault = thrownDamageSeconds.GetValueOrDefault();
				serverThrownDamageSource?.ArmThrownDamageServer(throwOrigin, valueOrDefault);
			}
			else
			{
				serverThrownDamageSource?.ArmThrownDamageServer(throwOrigin);
			}
		}

		internal float ResolveHotbarThrowImpulse(float charge01)
		{
			float num = Mathf.Clamp01(charge01);
			float t = num * num * (3f - 2f * num);
			return ResolveThrowImpulse(Mathf.Lerp(minimumThrowImpulse, maximumThrowImpulse, t));
		}

		internal virtual Vector3 ResolvePredictedHotbarVelocity(Vector3 requestedDirection, float charge01)
		{
			Vector3 normalized = (((requestedDirection.sqrMagnitude > 0.01f) ? requestedDirection.normalized : base.transform.forward) + Vector3.up * upwardAimBias).normalized;
			float num = ((base.Body != null) ? Mathf.Max(0.0001f, base.Body.mass) : 1f);
			return normalized * (ResolveHotbarThrowImpulse(charge01) / num);
		}

		internal bool TryThrowFromHotbarServer(HandheldItemController previousHolder, Pose releasePose, Vector3 requestedDirection, float charge01)
		{
			if (!UsesChargedThrowInput || !base.IsServer || previousHolder == null || !base.InventoryStowed || requestedDirection.sqrMagnitude < 0.01f || !TryRestoreFromHotbarServer(releasePose))
			{
				return false;
			}
			Vector3 normalized = (requestedDirection.normalized + Vector3.up * upwardAimBias).normalized;
			float impulse = ResolveHotbarThrowImpulse(charge01);
			Collider[] componentsInChildren = previousHolder.GetComponentsInChildren<Collider>(includeInactive: true);
			Collider[] componentsInChildren2 = GetComponentsInChildren<Collider>(includeInactive: true);
			IgnoreHolderCollisions(componentsInChildren2, componentsInChildren);
			if (base.Body != null)
			{
				base.Body.linearVelocity = Vector3.zero;
				base.Body.angularVelocity = Vector3.zero;
				base.Body.linearVelocity = ResolveLaunchVelocity(previousHolder, releasePose.position, normalized, charge01, impulse);
				Vector3 vector = Vector3.Cross(Vector3.up, normalized);
				if (vector.sqrMagnitude < 0.01f)
				{
					vector = Vector3.right;
				}
				base.Body.AddTorque(vector.normalized * throwSpinImpulse, ForceMode.Impulse);
			}
			thrownAt = Time.unscaledTime;
			LastThrowChargeServer = Mathf.Clamp01(charge01);
			ThrownFeedbackClientRpc(base.transform.position, Mathf.Clamp01(charge01));
			OnThrownServer(previousHolder, normalized, impulse);
			ReportStateServer(BuriedFindLifecycle.World, base.VariantStage, 0uL);
			return true;
		}

		protected virtual float ResolveThrowImpulse(float baseImpulse)
		{
			return baseImpulse;
		}

		protected virtual Vector3 ResolveLaunchVelocity(HandheldItemController holder, Vector3 origin, Vector3 direction, float charge, float impulse)
		{
			return direction * (impulse / Mathf.Max(0.0001f, base.Body.mass));
		}

		protected override void OnServerFixedUpdate()
		{
			base.OnServerFixedUpdate();
			if (!base.IsServer)
			{
				return;
			}
			if (ignoredCollisions.Count > 0 && Time.unscaledTime >= restoreCollisionAt)
			{
				for (int i = 0; i < ignoredCollisions.Count; i++)
				{
					(Collider, Collider) tuple = ignoredCollisions[i];
					if (tuple.Item1 != null && tuple.Item2 != null)
					{
						Physics.IgnoreCollision(tuple.Item1, tuple.Item2, ignore: false);
					}
				}
				ignoredCollisions.Clear();
			}
			if (!base.IsHeld && !(base.Body == null) && !base.Body.isKinematic && !(Time.unscaledTime < nextAirborneWhooshAt))
			{
				float magnitude = base.Body.linearVelocity.magnitude;
				float num = Mathf.Max(0.1f, AirborneWhooshThreshold);
				if (!(magnitude < num))
				{
					nextAirborneWhooshAt = Time.unscaledTime + airborneWhooshInterval;
					byte quantizedSpeed = (byte)Mathf.RoundToInt(Mathf.InverseLerp(num, num * 2.25f, magnitude) * 255f);
					AirborneWhooshClientRpc(quantizedSpeed);
				}
			}
		}

		protected override void UpdateItemPresentation()
		{
			base.UpdateItemPresentation();
			if (!base.IsHeld || !TryResolveHolder(out var holder) || !holder.IsOwner)
			{
				BuriedFindPolishPresentation.ClearThrowCharge(this);
				ChargedThrowAudioPresentation.EndCharge(this);
				ownerChargeStartedAt = -1f;
				return;
			}
			ownerCharge01 = ResolveOwnerCharge01();
			if (ownerChargeStartedAt < 0f)
			{
				BuriedFindPolishPresentation.ClearThrowCharge(this);
				ChargedThrowAudioPresentation.EndCharge(this);
				return;
			}
			ChargedThrowAudioPresentation.RefreshCharge(this, base.transform);
			BuriedFindPolishPresentation.ShowThrowCharge(this, ownerCharge01);
			if (!(ownerCharge01 + 0.0001f < nextOwnerStrainCueAt))
			{
				GameplayVfxRouter.Play(GameplayVfxEvent.ThrowChargePulse, base.transform.position, base.transform.forward, Mathf.Lerp(0.2f, 0.55f, ownerCharge01));
				nextOwnerStrainCueAt += 0.24f;
			}
		}

		private float ResolveOwnerCharge01()
		{
			if (!(ownerChargeStartedAt < 0f))
			{
				return BuriedFindPolishPolicy.ResolveCharge01(Time.unscaledTime - ownerChargeStartedAt, fullChargeSeconds);
			}
			return 0f;
		}

		private float ResolveServerCharge01()
		{
			if (!base.IsServer || serverChargeStartedAt < 0.0 || base.NetworkManager == null)
			{
				return 0f;
			}
			return BuriedFindPolishPolicy.ResolveCharge01((float)(base.NetworkManager.ServerTime.Time - serverChargeStartedAt), fullChargeSeconds);
		}

		private void IgnoreHolderCollisions(Collider[] itemColliders, Collider[] holderColliders)
		{
			ignoredCollisions.Clear();
			for (int i = 0; i < itemColliders.Length; i++)
			{
				for (int j = 0; j < holderColliders.Length; j++)
				{
					Collider collider = itemColliders[i];
					Collider collider2 = holderColliders[j];
					if (!(collider == null) && !(collider2 == null) && !collider.isTrigger && !collider2.isTrigger)
					{
						Physics.IgnoreCollision(collider, collider2, ignore: true);
						ignoredCollisions.Add((collider, collider2));
					}
				}
			}
			restoreCollisionAt = Time.unscaledTime + throwerCollisionGraceSeconds;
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
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(3573609396u, __rpc_handler_3573609396, "DropCueClientRpc", RpcInvokePermission.Server);
			__registerRpc(57389570u, __rpc_handler_57389570, "BeginChargeServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(4031702236u, __rpc_handler_4031702236, "CancelChargeServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(218392777u, __rpc_handler_218392777, "ReleaseChargeServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(2814081819u, __rpc_handler_2814081819, "ThrownFeedbackClientRpc", RpcInvokePermission.Server);
			__registerRpc(1023906506u, __rpc_handler_1023906506, "AirborneWhooshClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_3573609396(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out GameplaySfxEvent value, default(FastBufferWriter.ForEnums));
				reader.ReadValueSafe(out byte value2, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out Vector3 value3);
				reader.ReadValueSafe(out Vector3 value4);
				reader.ReadValueSafe(out bool value5, default(FastBufferWriter.ForPrimitives));
				((ChargedBuriedFindItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((ChargedBuriedFindItem)target).DropCueClientRpc(value, value2, value3, value4, value5);
				((ChargedBuriedFindItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_57389570(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ServerRpcParams server = rpcParams.Server;
				((ChargedBuriedFindItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((ChargedBuriedFindItem)target).BeginChargeServerRpc(server);
				((ChargedBuriedFindItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_4031702236(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ServerRpcParams server = rpcParams.Server;
				((ChargedBuriedFindItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((ChargedBuriedFindItem)target).CancelChargeServerRpc(server);
				((ChargedBuriedFindItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_218392777(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				ServerRpcParams server = rpcParams.Server;
				((ChargedBuriedFindItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((ChargedBuriedFindItem)target).ReleaseChargeServerRpc(value, server);
				((ChargedBuriedFindItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2814081819(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out float value2, default(FastBufferWriter.ForPrimitives));
				((ChargedBuriedFindItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((ChargedBuriedFindItem)target).ThrownFeedbackClientRpc(value, value2);
				((ChargedBuriedFindItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1023906506(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out byte value, default(FastBufferWriter.ForPrimitives));
				((ChargedBuriedFindItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((ChargedBuriedFindItem)target).AirborneWhooshClientRpc(value);
				((ChargedBuriedFindItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "ChargedBuriedFindItem";
		}
	}
}
