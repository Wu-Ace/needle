using System;
using System.Collections.Generic;
using NeedleInAHaystack.FinalArena;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(PhysicsPlayerController))]
	public sealed class PlayerVitals : NetworkBehaviour, ILivingExplosionReceiver
	{
		internal enum RagdollRecoverySource
		{
			None = 0,
			Direct = 1,
			Nearby = 2,
			Van = 3
		}

		internal static readonly bool FallPredictionEnabled = true;

		internal const int MinimumPredictedFallDamage = 3;

		internal const float CollapseGraceSeconds = 1.75f;

		private const int OwnerLandingTicks = 2;

		private bool ownerTrackerPrimed;

		private bool ownerWasAirborne;

		private bool ownerFallUsedJetpack;

		private Vector3 ownerLastPosition;

		private float ownerFallPeak;

		private float ownerLastCollapsedAt = float.NegativeInfinity;

		private int ownerGroundedTicks;

		private float ownerPredictedFallAt = float.NegativeInfinity;

		private float ownerPredictedFallWindow;

		private int ownerPredictedHealth;

		private bool ownerPredictedHealthPending;

		private bool ownerPredictedHurtPending;

		private bool ownerPredictedSfxPending;

		private int serverAppliedMaximum = 100;

		public const int MaxHealth = 100;

		internal const float RegenerationDelaySeconds = 10f;

		internal const float RegenerationPointIntervalSeconds = 0.5f;

		private double nextRegenerationAt;

		[Header("Fall Damage")]
		[SerializeField]
		[Min(0f)]
		private float safeImpactSpeed = 14f;

		[SerializeField]
		[Min(1f)]
		private float fatalImpactSpeed = 34f;

		[SerializeField]
		[Range(1f, 3f)]
		private float impactDamageCurve = 1.5f;

		[SerializeField]
		[Min(0.5f)]
		private float teleportResetDistance = 3f;

		private readonly NetworkVariable<int> networkHealth = new NetworkVariable<int>(100);

		private readonly NetworkVariable<double> networkDownedAt = new NetworkVariable<double>(0.0);

		private readonly NetworkVariable<bool> networkDead = new NetworkVariable<bool>(value: false);

		public const float BleedOutSeconds = 60f;

		public const float NeedleAutoRecoverySeconds = 1f;

		public const float QuickRecoverySeconds = 1f;

		private static readonly List<PlayerVitals> ActiveVitals = new List<PlayerVitals>();

		private PhysicsPlayerController player;

		private TwoHandGrabController hands;

		private HumanCraneController humanCrane;

		private HitFlash hitFlash;

		private ProceduralCrewLocomotion locomotion;

		private CrewRagdoll ragdoll;

		private Vector3 serverLastPosition;

		private bool serverTrackerPrimed;

		private float serverFallPeakAltitude;

		private const float EffectiveFallGravity = 21.6f;

		private bool serverWasAirborne;

		internal const float RemoteLandingSettleSeconds = 0.35f;

		private double serverLandingSettleUntil = -1.0;

		private float serverLandingLowest;

		private double serverDeadAt;

		private bool serverRaisedDrivenForDowned;

		private double serverSlipUntil;

		private double serverCannonFlightImmuneUntil;
		private bool serverYeetBoundaryRecovery;
		private bool tornadoLandingPending;

		private double serverSlipCooldownUntil;

		private bool serverRaisedDrivenForSlip;

		internal const float MaximumRagdollHoldSeconds = 30f;

		internal const float RagdollFallingSpeed = 3f;

		internal const float RagdollSettledSpeed = 0.5f;

		internal const float RagdollSettledHoldSeconds = 0.4f;

		private const float RagdollHoldStepSeconds = 0.25f;

		private const float RagdollGroundProbeDistance = 0.95f;

		internal const float RagdollVoidFloorY = -20f;

		private double serverSlipStartedAt;

		private float serverSlipRecoveryCooldown;

		private Vector3 serverRagdollPreviousHips;

		private bool serverRagdollHipsPrimed;

		private float serverRagdollVerticalSpeed;

		private float serverRagdollSettledSeconds;

		private bool serverFatalTornadoLandingArmed;

		private bool serverFatalTornadoSawAirborne;

		private double serverFatalTornadoLandingArmedAt;

		private const double FatalTornadoLandingSafetySeconds = 15.0;

		private double serverNextPushAllowedAt;

		private const float FriendPushRange = 2.45f;

		private const float FriendPushRadius = 0.22f;

		private const float FriendPushKnockdownSeconds = 2.35f;

		private const float FriendPushCooldownSeconds = 0.8f;

		private const float FriendReviveRange = 2.8f;

		private RaycastHit[] reviveAimHits = new RaycastHit[32];

		private const float FriendReviveAimDot = 0.58f;

		private static readonly RaycastHit[] FriendPushHits = new RaycastHit[20];

		public const float DeadRespawnSeconds = 120f;

		internal static double OwnerHitFeedbackAt { get; private set; } = double.NegativeInfinity;

		internal int PresentedHealth
		{
			get
			{
				if (!ownerPredictedHealthPending || !base.IsSpawned || !(Time.unscaledTime - ownerPredictedFallAt <= ownerPredictedFallWindow))
				{
					return Health;
				}
				return Mathf.Min(Health, ownerPredictedHealth);
			}
		}

		public int EffectiveMaxHealth
		{
			get
			{
				HaystackDirector haystackDirector = (base.IsSpawned ? HaystackDirector.ForClient(base.OwnerClientId, base.IsServer) : null);
				if (!(haystackDirector != null))
				{
					return 100;
				}
				return haystackDirector.CrewMaxHealth;
			}
		}

		public int Health
		{
			get
			{
				if (!base.IsSpawned)
				{
					return 100;
				}
				return networkHealth.Value;
			}
		}

		public float HealthFraction => Mathf.Clamp01((float)PresentedHealth / (float)EffectiveMaxHealth);

		public bool IsDowned => Health <= 0;

		public bool IsReviveOnlyBody
		{
			get
			{
				if (IsDowned)
				{
					return NeedleGameMode.IsGameplayScene(this);
				}
				return false;
			}
		}

		public bool IsDead
		{
			get
			{
				if (base.IsSpawned)
				{
					return networkDead.Value;
				}
				return false;
			}
		}

		public bool IsNeedleKnockedOut
		{
			get
			{
				if (base.IsSpawned && IsDowned)
				{
					return NeedleGameMode.IsGameplayScene(this);
				}
				return false;
			}
		}

		public float NeedleAutoRecoveryRemaining
		{
			get
			{
				if (!IsNeedleKnockedOut || networkDownedAt.Value <= 0.0)
				{
					return NeedleAutoRecoverySeconds;
				}
				double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
				return Mathf.Clamp((float)(NeedleAutoRecoverySeconds - (num - networkDownedAt.Value)), 0f, NeedleAutoRecoverySeconds);
			}
		}

		public float BleedOutRemaining
		{
			get
			{
				if (IsDead)
				{
					return 0f;
				}
				if (!IsDowned || !base.IsSpawned || networkDownedAt.Value <= 0.0)
				{
					return 60f;
				}
				double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : 0.0);
				return Mathf.Clamp((float)(60.0 - (num - networkDownedAt.Value)), 0f, 60f);
			}
		}

		bool ILivingExplosionReceiver.IsAliveForExplosion
		{
			get
			{
				if (Health > 0)
				{
					return !IsDead;
				}
				return false;
			}
		}

		public float DeadRespawnRemaining
		{
			get
			{
				if (!IsDead || networkDownedAt.Value <= 0.0)
				{
					return 120f;
				}
				double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : 0.0);
				return Mathf.Clamp((float)(180.0 - (num - networkDownedAt.Value)), 0f, 120f);
			}
		}

		private bool BalloonHeldServer => BalloonHeld(server: true);

		internal bool IsCannonFlightImmuneServer
		{
			get
			{
				if (serverCannonFlightImmuneUntil <= 0.0)
				{
					return false;
				}
				return ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble) < serverCannonFlightImmuneUntil;
			}
		}

		public event Action<int, int> HealthChanged;

		public static event Action<PlayerVitals, int> ServerDamageApplied;

		internal static int FallDamageForImpact(float impactSpeed, float safeSpeed, float fatalSpeed, float curve)
		{
			if (!(impactSpeed > safeSpeed))
			{
				return 0;
			}
			float num = Mathf.Max(0.01f, fatalSpeed - safeSpeed);
			float f = Mathf.Clamp01((impactSpeed - safeSpeed) / num);
			return Mathf.RoundToInt(100f * Mathf.Pow(f, curve));
		}

		internal int FallLandingDamage(float impactSpeed, bool exempt)
		{
			if (!exempt)
			{
				return FallDamageForImpact(impactSpeed, safeImpactSpeed, fatalImpactSpeed, impactDamageCurve);
			}
			return 0;
		}

		internal static int OwnerLandingDecision(int damage, bool exempt, bool unknowable)
		{
			if ((damage <= 0) | exempt)
			{
				return 0;
			}
			if (!unknowable && damage >= 3)
			{
				return damage;
			}
			return -1;
		}

		private void TickOwnerFallPrediction()
		{
			if (!FallPredictionEnabled || player == null || player.Body == null)
			{
				return;
			}
			float unscaledTime = Time.unscaledTime;
			if (unscaledTime - ownerPredictedFallAt > ownerPredictedFallWindow)
			{
				ownerPredictedHealthPending = (ownerPredictedHurtPending = (ownerPredictedSfxPending = false));
			}
			if (player.IsCollapsed)
			{
				ownerLastCollapsedAt = unscaledTime;
			}
			if (player.IsAdminFlying)
			{
				ResetOwnerFallTracker();
				return;
			}
			Vector3 position = player.Body.position;
			if (!ownerTrackerPrimed)
			{
				ResetOwnerFallTracker();
				ownerWasAirborne = !player.IsGrounded;
				return;
			}
			Vector3 vector = position - ownerLastPosition;
			ownerLastPosition = position;
			if (vector.sqrMagnitude > teleportResetDistance * teleportResetDistance)
			{
				ResetOwnerFallTracker();
				ownerWasAirborne = !player.IsGrounded;
				return;
			}
			bool flag = player.IsExternallyDriven || player.IsBodyHeldKinematic;
			if (!player.IsGrounded && !flag)
			{
				if (!ownerWasAirborne)
				{
					ownerFallUsedJetpack = false;
				}
				if (!ownerWasAirborne || position.y > ownerFallPeak || BalloonHeld(server: false))
				{
					ownerFallPeak = position.y;
				}
				ownerWasAirborne = true;
				ownerGroundedTicks = 0;
			}
			else if (ownerWasAirborne && !flag)
			{
				if (++ownerGroundedTicks < 2)
				{
					return;
				}
				float num = Mathf.Max(0f, ownerFallPeak - position.y);
				float impactSpeed = Mathf.Sqrt(43.2f * num);
				bool flag2 = ownerFallUsedJetpack;
				ResetOwnerFallTracker();
				int num2 = FallLandingDamage(impactSpeed, exempt: false);
				if (num2 > 0)
				{
					bool exempt = Health <= 0 || BalloonHeld(server: false) || player.IsOnRescueRope || PostCreditsFinalArenaController.IsHazardDamageBlocked || LandedOnImpactAbsorber(position);
					bool unknowable = flag2 || unscaledTime - ownerLastCollapsedAt < 1.75f;
					int num3 = OwnerLandingDecision(num2, exempt, unknowable);
					if (num3 > 0)
					{
						PredictOwnerLanding(num3, unscaledTime);
					}
				}
			}
			else
			{
				ownerWasAirborne = false;
				ownerGroundedTicks = 0;
			}
		}

		private void ResetOwnerFallTracker()
		{
			if (!(player == null) && !(player.Body == null))
			{
				ownerLastPosition = player.Body.position;
				ownerFallPeak = ownerLastPosition.y;
				ownerTrackerPrimed = true;
				ownerWasAirborne = false;
				ownerGroundedTicks = 0;
				ownerFallUsedJetpack = false;
			}
		}

		private void NoteJetpackBrakingOwner()
		{
			if (!base.IsServer)
			{
				ownerFallUsedJetpack = true;
			}
		}

		private void PredictOwnerLanding(int damage, float now)
		{
			int health = Health;
			ownerPredictedFallAt = now;
			ownerPredictedFallWindow = PredictedFallWindowSeconds();
			ownerPredictedHealth = Mathf.Max(1, health - damage);
			ownerPredictedHealthPending = (ownerPredictedHurtPending = (ownerPredictedSfxPending = true));
			OwnerHitFeedbackAt = Time.realtimeSinceStartupAsDouble;
			GameplayEventSfx.PlayAttached(GameplaySfxEvent.FallDamage, base.transform);
			PresentHurtFeedback((byte)Mathf.Clamp(Mathf.Min(damage, health), 0, 255), base.transform.position - base.transform.forward, hasDirection: false);
		}

		private float PredictedFallWindowSeconds()
		{
			float num = 0.15f;
			try
			{
				if (base.NetworkManager != null)
				{
					num = (float)base.NetworkManager.NetworkConfig.NetworkTransport.GetCurrentRtt(0uL) / 1000f;
				}
			}
			catch (Exception)
			{
			}
			return Mathf.Clamp(num * 2f + 0.35f + 0.6f, 1f, 2.5f);
		}

		private void ResolvePredictedFallHealthOwner()
		{
			ownerPredictedHealthPending = false;
		}

		private bool ConsumePredictedFallSfxOwner()
		{
			if (!base.IsOwner || base.IsServer || !ownerPredictedSfxPending || Time.unscaledTime - ownerPredictedFallAt > ownerPredictedFallWindow)
			{
				return false;
			}
			ownerPredictedSfxPending = false;
			return true;
		}

		private bool ConsumePredictedFallHurtOwner(bool hasDirection)
		{
			if (!base.IsOwner)
			{
				return false;
			}
			if (!base.IsServer && ownerPredictedHurtPending && !hasDirection && Time.unscaledTime - ownerPredictedFallAt <= ownerPredictedFallWindow)
			{
				ownerPredictedHurtPending = false;
				return true;
			}
			OwnerHitFeedbackAt = Time.realtimeSinceStartupAsDouble;
			return false;
		}

		private void TickMaxHealthServer()
		{
			int effectiveMaxHealth = EffectiveMaxHealth;
			if (effectiveMaxHealth == serverAppliedMaximum)
			{
				return;
			}
			int num = effectiveMaxHealth - serverAppliedMaximum;
			serverAppliedMaximum = effectiveMaxHealth;
			int value = networkHealth.Value;
			if (value > 0 && !networkDead.Value)
			{
				int num2 = Mathf.Min(effectiveMaxHealth, (num > 0) ? (value + num) : value);
				if (num2 != value)
				{
					networkHealth.Value = num2;
				}
			}
		}

		private void Awake()
		{
			player = GetComponent<PhysicsPlayerController>();
			hands = GetComponent<TwoHandGrabController>();
			humanCrane = GetComponent<HumanCraneController>();
			hitFlash = GetComponent<HitFlash>();
			locomotion = GetComponent<ProceduralCrewLocomotion>();
			ragdoll = GetComponent<CrewRagdoll>();
		}

		void ILivingExplosionReceiver.ReceiveExplosionServer(Vector3 origin)
		{
			ApplyDamageServer(100, origin);
		}

		public override void OnNetworkSpawn()
		{
			LivingExplosionDamage.Register(this);
			ResetOwnerActionPresentation();
			NetworkVariable<int> networkVariable = networkHealth;
			networkVariable.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleHealthChanged));
			NetworkVariable<double> networkVariable2 = networkDownedAt;
			networkVariable2.OnValueChanged = (NetworkVariable<double>.OnValueChangedDelegate)Delegate.Combine(networkVariable2.OnValueChanged, new NetworkVariable<double>.OnValueChangedDelegate(HandleDownedStateChanged));
			if (!ActiveVitals.Contains(this))
			{
				ActiveVitals.Add(this);
			}
			if (base.IsServer)
			{
				networkHealth.Value = (serverAppliedMaximum = EffectiveMaxHealth);
				ResetFallTrackerServer();
			}
		}

		public override void OnNetworkDespawn()
		{
			LivingExplosionDamage.Unregister(this);
			ResetOwnerActionPresentation();
			NetworkVariable<int> networkVariable = networkHealth;
			networkVariable.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleHealthChanged));
			NetworkVariable<double> networkVariable2 = networkDownedAt;
			networkVariable2.OnValueChanged = (NetworkVariable<double>.OnValueChangedDelegate)Delegate.Remove(networkVariable2.OnValueChanged, new NetworkVariable<double>.OnValueChangedDelegate(HandleDownedStateChanged));
			ActiveVitals.Remove(this);
		}

		private void HandleHealthChanged(int previous, int current)
		{
			if (current < previous)
			{
				ResolvePredictedFallHealthOwner();
			}
			if (previous <= 0 != current <= 0)
			{
				ResetOwnerActionPresentation();
			}
			HealthChanged?.Invoke(previous, current);
		}

		private void ResetOwnerActionPresentation()
		{
			if (base.IsOwner)
			{
				GetComponent<HandheldItemController>()?.CancelPhysicalChargedThrowPresentationOwner();
				RadioItem.CancelHeldRadioSecondaryForEquipmentChangeOwner(player);
				BuriedFindPolishPresentation.ResetForPlayerLifecycle();
			}
		}

		private void HandleDownedStateChanged(double previous, double current)
		{
			if (base.IsOwner)
			{
				if (current > 0.0)
				{
					GameplayEventSfx.TransitionSnapshot(AudioPresentationSnapshot.Downed, 0.16f);
				}
				else if (previous > 0.0)
				{
					GameplayEventSfx.RestoreEnvironmentSnapshot((player != null && player.ViewCamera != null) ? player.ViewCamera.transform.position : base.transform.position, 0.48f);
				}
			}
		}

		private void FixedUpdate()
		{
			if (base.IsSpawned && base.IsOwner && !base.IsServer)
			{
				TickOwnerFallPrediction();
			}
			if (!base.IsSpawned || !base.IsServer || player == null || player.Body == null)
			{
				return;
			}
			TickFatalTornadoLandingServer();
            TickTemporarySlipServer();
			TickMaxHealthServer();
			TickHealthRegenerationServer();
            if (AwaitingGiftBlastRevive) { TickGiftBlastRevive(); return; }
			if (NeedleGameMode.IsGameplayScene(this))
			{
				if (networkDead.Value)
				{
					networkDead.Value = false;
					serverDeadAt = 0.0;
				}
				TickNeedleAutoRecoveryServer();
				TickFallTrackerServer();
			}
			else
			{
				TickFallTrackerServer();
				TickBleedOutServer();
				TickDeadRespawnServer();
			}
		}

		public bool TryPushAimedPlayerOwner()
		{
			if (!base.IsOwner || !base.IsSpawned || player == null || player.ViewCamera == null || !player.AcceptGameplayInput || !NeedleGameMode.IsGameplayScene(this))
			{
				return false;
			}
			Ray ray = new Ray(player.ViewCamera.transform.position, player.ViewCamera.transform.forward);
			if (!TryResolvePushTarget(ray.origin, ray.direction, out var target))
			{
				return false;
			}
			RequestPushPlayerRpc(new NetworkObjectReference(target.NetworkObject));
			return true;
		}

		public bool TryGetAimedReviveTargetOwner(out PlayerVitals target)
		{
			target = null;
			if (!base.IsOwner || !base.IsSpawned || IsDowned || IsDead || player == null || player.ViewCamera == null || !player.AcceptGameplayInput || !NeedleGameMode.IsGameplayScene(this))
			{
				return false;
			}
			Transform transform = player.ViewCamera.transform;
			return TryResolveNeedleReviveTargetOwner(transform.position, transform.forward, out target);
		}

		public bool TryReviveAimedPlayerOwner()
		{
			if (!TryGetAimedReviveTargetOwner(out var target))
			{
				return false;
			}
			RequestNeedleReviveRpc(new NetworkObjectReference(target.NetworkObject));
			return true;
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestNeedleReviveRpc(NetworkObjectReference proposedTarget, RpcParams rpcParams = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(3488161301u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in proposedTarget, default(FastBufferWriter.ForNetworkSerializable));
				__endSendRpc(ref bufferWriter, 3488161301u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (base.IsServer && base.IsSpawned && rpcParams.Receive.SenderClientId == base.OwnerClientId && NeedleGameMode.IsGameplayScene(this) && !(player == null) && !IsDowned && proposedTarget.TryGet(out var networkObject))
			{
				PlayerVitals component = networkObject.GetComponent<PlayerVitals>();
				if (!(component == null) && !(component == this) && component.IsNeedleKnockedOut && !component.IsDead && CanReviveNeedleTargetFromServerView(component) && component.ReviveServer(component.EffectiveMaxHealth))
				{
					NeedleRunFunStats.RecordRevive(base.OwnerClientId, component.OwnerClientId);
				}
			}
		}

		private bool TryResolveNeedleReviveTargetOwner(Vector3 origin, Vector3 direction, out PlayerVitals target)
		{
			target = null;
			if (direction.sqrMagnitude < 0.001f)
			{
				return false;
			}
			direction.Normalize();
			int num;
			while (true)
			{
				num = Physics.RaycastNonAlloc(origin, direction, reviveAimHits, 2.8f, -1, QueryTriggerInteraction.Ignore);
				if (num < reviveAimHits.Length || reviveAimHits.Length >= 512)
				{
					break;
				}
				Array.Resize(ref reviveAimHits, reviveAimHits.Length * 2);
			}
			Collider collider = null;
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = reviveAimHits[i];
				if (!(raycastHit.collider == null) && !raycastHit.collider.transform.IsChildOf(base.transform) && !(raycastHit.collider.transform == base.transform) && !(raycastHit.distance >= num2))
				{
					collider = raycastHit.collider;
					num2 = raycastHit.distance;
				}
			}
			PlayerVitals playerVitals = ((collider != null) ? collider.GetComponentInParent<PlayerVitals>() : null);
			if (playerVitals == null || playerVitals == this || !playerVitals.IsNeedleKnockedOut || playerVitals.IsDead)
			{
				return false;
			}
			target = playerVitals;
			return true;
		}

		private bool CanReviveNeedleTargetFromServerView(PlayerVitals target)
		{
			if (target == null || player == null)
			{
				return false;
			}
			Vector3 serverEyePosition = player.ServerEyePosition;
			Vector3 vector = ResolveDownedAimPoint(target) - serverEyePosition;
			float magnitude = vector.magnitude;
			if (magnitude < 0.05f || magnitude > 3.4499998f)
			{
				return false;
			}
			Vector3 vector2 = vector / magnitude;
			if (Vector3.Dot(player.ServerViewRotation * Vector3.forward, vector2) < 0.58f)
			{
				return false;
			}
			RaycastHit[] array = Physics.RaycastAll(serverEyePosition, vector2, magnitude + 0.18f, -1, QueryTriggerInteraction.Ignore);
			Array.Sort(array, (RaycastHit left, RaycastHit right) => left.distance.CompareTo(right.distance));
			for (int num = 0; num < array.Length; num++)
			{
				Collider collider = array[num].collider;
				if (!(collider == null) && !(collider.transform == base.transform) && !collider.transform.IsChildOf(base.transform))
				{
					return collider.GetComponentInParent<PlayerVitals>() == target;
				}
			}
			return true;
		}

		private static Vector3 ResolveDownedAimPoint(PlayerVitals target)
		{
			if (target == null)
			{
				return Vector3.zero;
			}
			CrewRagdoll component = target.GetComponent<CrewRagdoll>();
			Transform transform = ((component != null) ? component.HipsAnchor : null);
			if (!(transform != null))
			{
				return target.transform.position + Vector3.up * 0.5f;
			}
			return transform.position;
		}

		private void TickNeedleAutoRecoveryServer()
		{
			if (!base.IsServer || !IsNeedleKnockedOut || networkDownedAt.Value <= 0.0 || IsNeedlePartyWipePending())
			{
				return;
			}
			double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
			HaystackDirector haystackDirector = HaystackDirector.ForClient(base.OwnerClientId, server: true);
			if (haystackDirector != null && haystackDirector.IsRoyaleMatch)
			{
				return;
			}
			bool flag = CompetitiveRace.Active != null;
			bool flag2 = flag || (object)haystackDirector == null || !haystackDirector.IsImpossible;
			if (!(num - networkDownedAt.Value < (double)(flag2 ? QuickRecoverySeconds : NeedleAutoRecoverySeconds)))
			{
				if (flag)
				{
					ResetServer();
					player?.ResetToSpawnServer("competitive_knockout");
					NotifyTeleportedServer();
				}
				else
				{
					ReviveServer(EffectiveMaxHealth);
				}
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestPushPlayerRpc(NetworkObjectReference proposedTarget, RpcParams rpcParams = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(2495154035u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in proposedTarget, default(FastBufferWriter.ForNetworkSerializable));
				__endSendRpc(ref bufferWriter, 2495154035u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (!base.IsServer || rpcParams.Receive.SenderClientId != base.OwnerClientId || !NeedleGameMode.IsGameplayScene(this) || player == null)
			{
				return;
			}
			double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
			if (num < serverNextPushAllowedAt)
			{
				return;
			}
			Vector3 vector = player.ServerViewRotation * Vector3.forward;
			if (TryResolvePushTarget(player.ServerEyePosition, vector, out var target) && proposedTarget.TryGet(out var networkObject) && !(networkObject != target.NetworkObject))
			{
				Vector3 vector2 = Vector3.ProjectOnPlane(vector, Vector3.up);
				if (vector2.sqrMagnitude < 0.001f)
				{
					vector2 = base.transform.forward;
				}
				vector2.Normalize();
				if (target.TrySlipServer(2.35f, vector2 * 1.8f + Vector3.up * 0.32f))
				{
					serverNextPushAllowedAt = num + 0.800000011920929;
					RoyaleHarm.Note(target.OwnerClientId, base.OwnerClientId, num);
				}
			}
		}

		private bool TryResolvePushTarget(Vector3 origin, Vector3 direction, out PlayerVitals target)
		{
			target = null;
			if (direction.sqrMagnitude < 0.001f)
			{
				return false;
			}
			direction.Normalize();
			int num = Physics.SphereCastNonAlloc(origin, 0.22f, direction, FriendPushHits, 2.45f, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num; i++)
			{
				int num2 = -1;
				float num3 = float.PositiveInfinity;
				for (int j = 0; j < num; j++)
				{
					RaycastHit raycastHit = FriendPushHits[j];
					if (!(raycastHit.collider == null) && !(raycastHit.distance >= num3))
					{
						num2 = j;
						num3 = raycastHit.distance;
					}
				}
				if (num2 < 0)
				{
					break;
				}
				RaycastHit raycastHit2 = FriendPushHits[num2];
				FriendPushHits[num2] = default;
				PlayerVitals componentInParent = raycastHit2.collider.GetComponentInParent<PlayerVitals>();
				if (!(componentInParent == this))
				{
					if (componentInParent == null || !componentInParent.IsSpawned || componentInParent.IsDowned)
					{
						return false;
					}
					target = componentInParent;
					return true;
				}
			}
			return false;
		}

		private void TickBleedOutServer()
		{
			if (!networkDead.Value && IsDowned && !(networkDownedAt.Value <= 0.0) && ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : 0.0) - networkDownedAt.Value >= 60.0)
			{
				DieServer();
			}
		}

		private void DieServer()
		{
			if (base.IsServer && !networkDead.Value)
			{
				networkDead.Value = true;
				serverDeadAt = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : 0.0);
				hands?.ReleaseAllPlayerCarryRelationshipsServer();
				humanCrane?.ForceReleaseAllRelationshipsServer();
			}
		}

		private void TickDeadRespawnServer()
		{
			if (!networkDead.Value || serverDeadAt <= 0.0 || ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : 0.0) - serverDeadAt < 120.0)
			{
				return;
			}
			bool flag = false;
			for (int i = 0; i < ActiveVitals.Count; i++)
			{
				PlayerVitals playerVitals = ActiveVitals[i];
				if (!(playerVitals == null) && !(playerVitals == this) && playerVitals.IsSpawned && !playerVitals.IsDowned)
				{
					flag = true;
					break;
				}
			}
			if (flag)
			{
				serverDeadAt = 0.0;
				ResetServer();
				player?.ResetToSpawnServer("revived_after_death");
				NotifyTeleportedServer();
			}
		}

		private void TickFallTrackerServer()
		{
			if (player.IsAdminFlying)
			{
				ResetFallTrackerServer();
				return;
			}
			Vector3 position = player.Body.position;
			if (!serverTrackerPrimed)
			{
				serverTrackerPrimed = true;
				serverLastPosition = position;
				serverWasAirborne = !player.IsGrounded;
				return;
			}
			Vector3 vector = position - serverLastPosition;
			serverLastPosition = position;
			if (vector.sqrMagnitude > teleportResetDistance * teleportResetDistance)
			{
				ResetFallTrackerServer();
				serverWasAirborne = !player.IsGrounded;
				return;
			}
			bool flag = player.IsExternallyDriven || player.IsBodyHeldKinematic;
			bool flag2 = !player.IsGrounded && !flag;
			if (serverLandingSettleUntil >= 0.0)
			{
				serverLandingLowest = Mathf.Min(serverLandingLowest, position.y);
				if (!(((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.timeAsDouble) < serverLandingSettleUntil) || flag2 || flag)
				{
					FinishFallServer(serverLandingLowest);
					if (flag2)
					{
						serverFallPeakAltitude = position.y;
						serverWasAirborne = true;
					}
					else
					{
						serverWasAirborne = false;
					}
				}
				return;
			}
			if (flag2)
			{
				if (!serverWasAirborne || position.y > serverFallPeakAltitude || BalloonHeldServer)
				{
					serverFallPeakAltitude = position.y;
				}
				serverWasAirborne = true;
				return;
			}
			if (serverWasAirborne && !flag && !base.IsOwner)
			{
				serverLandingSettleUntil = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.timeAsDouble) + 0.3499999940395355;
				serverLandingLowest = position.y;
				serverWasAirborne = false;
				return;
			}
			if (serverWasAirborne && !flag)
			{
				float num = Mathf.Max(0f, serverFallPeakAltitude - position.y);
				float impactSpeed = Mathf.Sqrt(43.2f * num);
				ResetFallTrackerServer();
				if (!LandedOnImpactAbsorberServer())
				{
					ApplyFallImpactServer(impactSpeed);
				}
			}
			serverWasAirborne = false;
		}

		private bool LandedOnImpactAbsorberServer()
		{
			return LandedOnImpactAbsorber(player.Body.position);
		}

		internal static bool LandedOnImpactAbsorber(Vector3 bodyPosition)
		{
			if (Physics.SphereCast(bodyPosition + Vector3.up * 0.4f, layerMask: CrewRagdoll.ExcludeFrom(-1), radius: 0.32f, direction: Vector3.down, hitInfo: out var hitInfo, maxDistance: 1.3f, queryTriggerInteraction: QueryTriggerInteraction.Ignore))
			{
				if (hitInfo.collider != null)
				{
					return hitInfo.collider.GetComponentInParent<SpringyMattress>() != null;
				}
				return false;
			}
			return false;
		}

		private bool BalloonHeld(bool server)
		{
			return BalloonMovementPolicy.GravityScale(HaystackDirector.ForClient(base.OwnerClientId, server)?.GetEquippedTool(base.OwnerClientId) ?? HayTool.Hands) < 1f;
		}

		private void ApplyFallImpactServer(float impactSpeed)
		{
			int num = FallLandingDamage(impactSpeed, IsCannonFlightImmuneServer || BalloonHeldServer);
			if (num > 0 && ApplyDamageServer(num) > 0)
			{
				PlayFallDamageSfxClientRpc();
			}
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void PlayFallDamageSfxClientRpc()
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(2864050115u, clientRpcParams, RpcDelivery.Unreliable);
				__endSendClientRpc(ref bufferWriter, 2864050115u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (!ConsumePredictedFallSfxOwner())
				{
					GameplayEventSfx.PlayAttached(GameplaySfxEvent.FallDamage, base.transform);
				}
			}
		}

		internal static float BrakedFallPeak(float previousPeak, float altitude, float verticalSpeed)
		{
			if (!float.IsFinite(altitude) || !float.IsFinite(verticalSpeed))
			{
				return previousPeak;
			}
			float num = Mathf.Max(0f, 0f - verticalSpeed);
			return Mathf.Min(previousPeak, altitude + num * num / 43.2f);
		}

		public void ReportJetpackBrakingOwner(float altitude, float verticalSpeed)
		{
			if (base.IsSpawned && base.IsOwner)
			{
				NoteJetpackBrakingOwner();
				ReportJetpackBrakingServerRpc(altitude, verticalSpeed);
			}
		}

		[ServerRpc]
		private void ReportJetpackBrakingServerRpc(float altitude, float verticalSpeed)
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
				FastBufferWriter bufferWriter = __beginSendServerRpc(1923429664u, serverRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in altitude, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in verticalSpeed, default(FastBufferWriter.ForPrimitives));
				__endSendServerRpc(ref bufferWriter, 1923429664u, serverRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				HaystackDirector haystackDirector = HaystackDirector.ForClient(base.OwnerClientId, server: true);
				if (serverWasAirborne && !(haystackDirector == null) && haystackDirector.TryGetJetpackFuel(base.OwnerClientId, out var _, out var _))
				{
					serverFallPeakAltitude = BrakedFallPeak(serverFallPeakAltitude, altitude, verticalSpeed);
				}
			}
		}

		private void FinishFallServer(float landedAltitude)
		{
			serverLandingSettleUntil = -1.0;
			float num = Mathf.Max(0f, serverFallPeakAltitude - landedAltitude);
			float num2 = Mathf.Sqrt(43.2f * num);
			ResetFallTrackerServer();
			bool flag = LandedOnImpactAbsorberServer();
			if (num > 3f)
			{
				Debug.Log($"[FallDamage] client {base.OwnerClientId} landed: drop {num:0.0} m, impact {num2:0.0} m/s " + $"(safe {safeImpactSpeed:0.#}), absorbed={flag}, immune={IsCannonFlightImmuneServer}");
			}
			if (!flag)
			{
				ApplyFallImpactServer(num2);
			}
		}

		private void ResetFallTrackerServer()
		{
			serverLandingSettleUntil = -1.0;
			serverLastPosition = ((player != null && player.Body != null) ? player.Body.position : base.transform.position);
			serverFallPeakAltitude = serverLastPosition.y;
			serverTrackerPrimed = true;
		}

		public bool TrySlipServer(float durationSeconds, Vector3 inheritedImpulse)
		{
			return TryTemporaryRagdollServer(durationSeconds, inheritedImpulse, 3.25f, 2f, canEscalateActiveSlip: false);
		}

		public bool TryCannonLaunchServer(Vector3 launchVelocity)
		{
			if (!base.IsServer || !base.IsSpawned || IsDowned || networkDead.Value || player == null || player.IsCollapsed)
			{
				return false;
			}
			serverSlipCooldownUntil = 0.0;
			if (!TryTemporaryRagdollServer(6f, launchVelocity, 50f, 0.8f, canEscalateActiveSlip: false))
			{
				return false;
			}
			player.ServerCommandCannonRagdollView();
			serverCannonFlightImmuneUntil = serverSlipUntil + 1.5;
			CannonRagdollHayImpact cannonRagdollHayImpact = GetComponent<CannonRagdollHayImpact>();
			if (cannonRagdollHayImpact == null)
			{
				cannonRagdollHayImpact = base.gameObject.AddComponent<CannonRagdollHayImpact>();
			}
			cannonRagdollHayImpact.Begin(HaystackDirector.ForClient(base.OwnerClientId, server: true));
			return true;
		}

		public bool TryRecoveryYeetBoostServer(Vector3 velocityChange)
		{
			if (!TryTemporaryRagdollServer(6f, velocityChange, 50f, 0.8f, canEscalateActiveSlip: true))
			{
				return false;
			}
			serverCannonFlightImmuneUntil = serverSlipUntil + 1.5;
			return true;
		}

		internal void ArmYeetBoundaryRecoveryServer()
		{
			if (base.IsServer) serverYeetBoundaryRecovery = true;
		}

		public bool TryCannonBodyStrikeServer(Vector3 inheritedImpulse)
		{
			return TryTemporaryRagdollServer(3f, inheritedImpulse, 10f, 1.15f, canEscalateActiveSlip: false);
		}

		internal bool TrySharkTackleServer(Vector3 forward)
        {
            if (!IsServer || !IsSpawned || IsDowned || networkDead.Value || !player || !player.Body ||
                player.Body.isKinematic || player.IsRagdollActive || player.IsExternallyDriven) return false;
            Vector3 launch=Vector3.ProjectOnPlane(forward,Vector3.up).normalized*4f +
                Vector3.up*Mathf.Sqrt(20f*Mathf.Abs(Physics.gravity.y));
            if (!TryTemporaryRagdollServer(1.5f,launch,24f,.55f,canEscalateActiveSlip:false)) return false;
            player.GetComponentInChildren<NativeMolePlayer>(true)?.BeginImpactTumble();
            double now=NetworkManager!=null ? NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble;
            serverCannonFlightImmuneUntil=Math.Max(serverCannonFlightImmuneUntil,now+9.0);
            return true;
        }

        bool chestPigSlip;
        float nextChestPigHit;
        internal bool TryChestPigStrikeServer(Vector3 heading)
        {
            if (!IsServer || !player || player.IsCollapsed) return false;
            if(Time.time < nextChestPigHit) return false;
            nextChestPigHit = Time.time + .22f;
            player.ServerCommandImpulse(heading * 3f + Vector3.up * 12f);
            player.GetComponentInChildren<NativeMolePlayer>(true)?.BeginBlowerRoll(heading);
            return true;
        }

        public bool TryPigLaunchServer(Vector3 impulse)
        {
            return TryTemporaryRagdollServer(3.2f, impulse, 12f, 1f, canEscalateActiveSlip: true);
        }

		internal bool TryResetPileLaunchServer(Vector3 impulse)
		{
			return TryTemporaryRagdollServer(6f, impulse, 12f, 1f, canEscalateActiveSlip: true);
		}

        public bool TryBowlingStrikeServer(float durationSeconds, Vector3 inheritedImpulse)
		{
			return TryTemporaryRagdollServer(durationSeconds, inheritedImpulse, 7.5f, 1.15f, canEscalateActiveSlip: false);
		}

		public bool TryTornadoTossServer(float durationSeconds, Vector3 launchVelocity)
		{
			bool num = TryTemporaryRagdollServer(durationSeconds, launchVelocity, 20f, 0.8f, canEscalateActiveSlip: true);
			if (num)
			{
				tornadoLandingPending = true;
				player.ServerCommandCannonRagdollView();
			}
			return num;
		}

		public bool TryFanPushServer(float durationSeconds, Vector3 velocityChange)
		{
			return TryTemporaryRagdollServer(durationSeconds, velocityChange, 25f, 0.8f, canEscalateActiveSlip: true);
		}

		public bool ArmFatalTornadoLandingServer()
		{
			if (!base.IsServer || !base.IsSpawned || IsDowned || networkDead.Value || ragdoll == null || !NeedleGameMode.IsGameplayScene(this))
			{
				return false;
			}
			serverFatalTornadoLandingArmed = true;
			serverFatalTornadoSawAirborne = false;
			serverFatalTornadoLandingArmedAt = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
			return true;
		}

		private void TickFatalTornadoLandingServer()
		{
			if (!serverFatalTornadoLandingArmed)
			{
				return;
			}
			if (IsDowned || networkDead.Value)
			{
				ClearFatalTornadoLandingServer();
				return;
			}
			Rigidbody rigidbody = ((ragdoll != null) ? ragdoll.HipsBody : null);
			if (!(rigidbody == null) && !rigidbody.isKinematic)
			{
				double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
				if (!Physics.Raycast(rigidbody.worldCenterOfMass + Vector3.up * 0.18f, Vector3.down, 0.95f, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore))
				{
					serverFatalTornadoSawAirborne = true;
				}
				else if (serverFatalTornadoSawAirborne || !(num - serverFatalTornadoLandingArmedAt < 15.0))
				{
					ClearFatalTornadoLandingServer();
					KillInstantlyServer();
				}
			}
		}

		private void ClearFatalTornadoLandingServer()
		{
			serverFatalTornadoLandingArmed = false;
			serverFatalTornadoSawAirborne = false;
			serverFatalTornadoLandingArmedAt = 0.0;
		}

		public bool SustainTornadoRagdollServer(float durationSeconds)
		{
			if (!base.IsServer || !base.IsSpawned || IsDowned || networkDead.Value || serverSlipUntil <= 0.0)
			{
				return false;
			}
			double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
			if (serverSlipUntil <= num)
			{
				return false;
			}
			chestPigSlip=false;
                serverSlipUntil = Math.Max(serverSlipUntil, num + (double)Mathf.Clamp(durationSeconds, 1.5f, 6f));
			serverSlipCooldownUntil = serverSlipUntil + 0.800000011920929;
			return true;
		}

		public bool TryRecoverTemporaryRagdollServer() => TryRecoverTemporaryRagdollServer(null);

		private bool TryRecoverTemporaryRagdollServer(Vector3? landing)
		{
			if (!base.IsServer || !base.IsSpawned || IsDowned || networkDead.Value || serverSlipUntil <= 0.0 || player == null)
			{
				return false;
			}
            if (serverFatalTornadoLandingArmed)
			{
				TickFatalTornadoLandingServer();
				return IsDowned;
			}
			serverSlipUntil = 0.0; chestPigSlip=false;
			if (landing.HasValue) {
				MoveToRagdollRecoveryServer(landing.Value);
				NotifyTeleportedServer();
			} else ReanchorCapsuleUnderRagdollServer();
			player.ServerSetCollapsed(collapsed: false);
			if (serverRaisedDrivenForSlip)
			{
				player.ServerSetExternallyDriven(driven: false);
			}
			serverRaisedDrivenForSlip = false;
			ResetFallTrackerServer();
			serverWasAirborne = false;
			return true;
		}

		private bool TryTemporaryRagdollServer(float durationSeconds, Vector3 inheritedImpulse, float maximumImpulse, float recoveryCooldown, bool canEscalateActiveSlip, bool shortChestHit=false)
		{
			if (!base.IsServer || !base.IsSpawned || IsDowned || networkDead.Value || player == null || player.Body == null || player.IsBodyHeldKinematic)
			{
				return false;
			}
			double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
			Vector3 vector = (IsFinite(inheritedImpulse) ? Vector3.ClampMagnitude(inheritedImpulse, Mathf.Max(0f, maximumImpulse)) : Vector3.zero);
			if (serverSlipUntil > num)
			{
				if (!canEscalateActiveSlip)
				{
					return false;
				}
				player.ServerCommandRagdollLaunch(vector, maximumImpulse);
				chestPigSlip=false;
                serverSlipUntil = Math.Max(serverSlipUntil, num + (double)Mathf.Clamp(durationSeconds, 1.5f, 6f));
				serverSlipCooldownUntil = serverSlipUntil + (double)Mathf.Max(0f, recoveryCooldown);
				serverSlipRecoveryCooldown = Mathf.Max(0f, recoveryCooldown);
				return true;
			}
			if (serverSlipCooldownUntil > num || player.IsExternallyDriven)
			{
				return false;
			}
			chestPigSlip=shortChestHit;
            float num2 = shortChestHit ? .76f : Mathf.Clamp(durationSeconds, 1.5f, 6f);
			HaystackDirector.ForClient(base.OwnerClientId, server: true)?.ForceDropEquippedToolForRagdollServer(player);
			hands?.ForceReleaseAllServer();
			humanCrane?.ForceReleaseAllRelationshipsServer();
			if (vector.sqrMagnitude > 0.001f)
			{
				if (ragdoll != null && ragdoll.HasBodies)
				{
					player.ServerCommandRagdollLaunch(vector, maximumImpulse);
				}
				else
				{
					player.ServerCommandImpulse(vector);
				}
			}
			player.ServerSetExternallyDriven(driven: true);
			serverRaisedDrivenForSlip = true;
			player.ServerSetCollapsed(collapsed: true);
			serverSlipUntil = num + (double)num2;
			serverSlipStartedAt = num;
			serverSlipCooldownUntil = serverSlipUntil + (double)Mathf.Max(0f, recoveryCooldown);
			serverSlipRecoveryCooldown = Mathf.Max(0f, recoveryCooldown);
			serverRagdollHipsPrimed = false;
			serverRagdollVerticalSpeed = 0f;
			serverRagdollSettledSeconds = 0f;
			ResetFallTrackerServer();
			serverWasAirborne = false;
			return true;
		}

		private void TickTemporarySlipServer()
		{
			if (serverSlipUntil <= 0.0)
			{
				return;
			}
			if (IsDowned)
			{
				serverSlipUntil = 0.0; chestPigSlip=false;
				if (serverRaisedDrivenForSlip)
				{
					serverRaisedDrivenForSlip = false;
					serverRaisedDrivenForDowned = true;
				}
				return;
			}
			double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
			SampleRagdollMotionServer();
			if (tornadoLandingPending && !serverFatalTornadoLandingArmed && ragdoll != null && ragdoll.HipsBody != null)
			{
				var hips = ragdoll.HipsBody;
				if (hips.linearVelocity.y <= 0f &&
					Physics.Raycast(hips.worldCenterOfMass + Vector3.up * .18f, Vector3.down, .95f, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore) &&
					player.TryFindYeetBoundaryRecoveryServer(hips.position, out var inside))
				{
					tornadoLandingPending = false;
					ragdoll.ClearExternalField();
					TryRecoverTemporaryRagdollServer(inside);
					TornadoAgent.ActiveServerTornado?.ProtectRespawnedCrewServer(player);
					return;
				}
			}
            if (!serverFatalTornadoLandingArmed && !(num < serverSlipUntil) && (chestPigSlip || !TryHoldAirborneRagdollServer(num)))
			{
				serverSlipUntil = 0.0; chestPigSlip=false;
				ReanchorCapsuleUnderRagdollServer();
				player?.ServerSetCollapsed(collapsed: false);
				if (serverRaisedDrivenForSlip && player != null)
				{
					player.ServerSetExternallyDriven(driven: false);
				}
				serverRaisedDrivenForSlip = false;
				ResetFallTrackerServer();
				serverWasAirborne = false;
			}
		}

		internal static bool ShouldHoldAirborneRagdoll(double secondsSinceStart, bool grounded, float verticalSpeed, float settledSeconds, bool belowWorld)
		{
			if (belowWorld || !(secondsSinceStart < 30.0))
			{
				return false;
			}
			if (settledSeconds >= 0.4f)
			{
				return false;
			}
			if (grounded)
			{
				return verticalSpeed < -3f;
			}
			return true;
		}

		private void SampleRagdollMotionServer()
		{
			Transform transform = ((ragdoll != null && ragdoll.IsRagdolling) ? ragdoll.HipsAnchor : null);
			if (transform == null)
			{
				serverRagdollHipsPrimed = false;
				serverRagdollVerticalSpeed = 0f;
				serverRagdollSettledSeconds = 0f;
				return;
			}
			Vector3 position = transform.position;
			float num = Mathf.Max(0.0001f, Time.fixedDeltaTime);
			if (serverRagdollHipsPrimed)
			{
				Vector3 vector = (position - serverRagdollPreviousHips) / num;
				serverRagdollVerticalSpeed = vector.y;
				serverRagdollSettledSeconds = ((vector.sqrMagnitude < 0.25f) ? (serverRagdollSettledSeconds + num) : 0f);
			}
			serverRagdollPreviousHips = position;
			serverRagdollHipsPrimed = true;
		}

		private bool TryHoldAirborneRagdollServer(double now)
		{
			Transform transform = ((ragdoll != null && ragdoll.IsRagdolling) ? ragdoll.HipsAnchor : null);
			if (transform == null || !serverRagdollHipsPrimed)
			{
				return false;
			}
			Vector3 position = transform.position;
			bool grounded = Physics.Raycast(position + Vector3.up * 0.18f, Vector3.down, 0.95f, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
			if (!ShouldHoldAirborneRagdoll(now - serverSlipStartedAt, grounded, serverRagdollVerticalSpeed, serverRagdollSettledSeconds, position.y < -20f))
			{
				return false;
			}
			serverSlipUntil = now + 0.25;
			serverSlipCooldownUntil = Math.Max(serverSlipCooldownUntil, serverSlipUntil + (double)serverSlipRecoveryCooldown);
			if (serverCannonFlightImmuneUntil > now)
			{
				serverCannonFlightImmuneUntil = Math.Max(serverCannonFlightImmuneUntil, serverSlipUntil + 1.5);
			}
			return true;
		}

		private static bool IsFinite(Vector3 value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y))
			{
				return float.IsFinite(value.z);
			}
			return false;
		}

		public int ApplyDamageServer(int amount)
		{
			return ApplyDamageServer(amount, base.transform.position - base.transform.forward, hasDirection: false);
		}

		public int ApplyDamageServer(int amount, Vector3 sourceWorld)
		{
			return ApplyDamageServer(amount, sourceWorld, hasDirection: true);
		}

		public int ApplyBurnDamageServer(int amount, Vector3 sourceWorld)
		{
			int num = ApplyDamageServer(amount, sourceWorld);
			if (num > 0)
			{
				PlayBurnDamageClientRpc();
			}
			return num;
		}

		[ClientRpc]
		private void PlayBurnDamageClientRpc()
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(976463749u, clientRpcParams, RpcDelivery.Reliable);
				__endSendClientRpc(ref bufferWriter, 976463749u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				GameplayEventSfx.PlayWorld(GameplaySfxEvent.CampfireHaySizzle, base.transform.position, 1f, 0.8f);
				if (base.IsOwner)
				{
					GameplayEventSfx.PlayAttached(GameplaySfxEvent.FallDamage, base.transform, 1f, 0.7f);
				}
			}
		}

		private int ApplyDamageServer(int amount, Vector3 sourceWorld, bool hasDirection)
		{
			if (!base.IsServer || amount <= 0 || (player != null && player.IsOnRescueRope) || PostCreditsFinalArenaController.IsHazardDamageBlocked)
			{
				return 0;
			}
			if (HaystackDirector.RoyaleSparesPlayerServer(base.OwnerClientId))
			{
				return 0;
			}
			int value = networkHealth.Value;
			if (value <= 0)
			{
				return 0;
			}
			int num = Mathf.Min(value, amount);
			networkHealth.Value = value - num;
			nextRegenerationAt = Time.unscaledTimeAsDouble + 10.0;
			ServerDamageApplied?.Invoke(this, num);
			PlayHurtFeedbackClientRpc((byte)Mathf.Clamp(num, 0, 255), sourceWorld, hasDirection);
			if (networkHealth.Value <= 0)
			{
				EnterDownedServer();
			}
			return num;
		}

		private double giftBlastReviveAt;
        private double giftBlastProtectedUntil;

        internal bool AwaitingGiftBlastRevive => giftBlastReviveAt > 0.0;

        internal static void ApplyLethalBlastServer(UnityEngine.SceneManagement.Scene scene, Vector3 origin, float radius, PlayerVitals spared = null, bool giftBlast = false)
        {
            foreach (var target in ActiveVitals)
            {
                if (!target || target == spared || !target.IsServer || !target.IsSpawned || target.IsDead || target.gameObject.scene != scene ||
                    (giftBlast && Time.timeAsDouble < target.giftBlastProtectedUntil)) continue;
                var body = target.GetComponent<CapsuleCollider>();
                var nearest = body && body.enabled ? body.ClosestPoint(origin) : target.transform.position;
                if ((nearest - origin).sqrMagnitude <= radius * radius && target.KillInstantlyServer() && target.IsDowned)
                {
                    target.DieServer();
                    if (giftBlast && NeedleGameMode.IsGameplayScene(target))
                        target.giftBlastReviveAt = Time.timeAsDouble + .55;
                }
            }
        }

        internal static void ApplyGiftAirstrikeServer(UnityEngine.SceneManagement.Scene scene, Vector3 origin)
        {
            foreach (var target in ActiveVitals)
            {
                if (!target || !target.IsSpawned || !target.IsServer || target.gameObject.scene != scene ||
                    target.IsDowned || target.IsDead || !target.player || Time.timeAsDouble < target.giftBlastProtectedUntil) continue;
                target.ApplyDamageServer(target.Health, origin);
                if (!target.IsDowned) continue;
                target.DieServer();
                target.giftBlastReviveAt = Time.timeAsDouble + .55;
                Debug.Log("[GiftAirstrike] player killed " + target.OwnerClientId);
            }
        }

        private void TickGiftBlastRevive()
        {
            if (!AwaitingGiftBlastRevive || Time.timeAsDouble < giftBlastReviveAt) return;
            giftBlastReviveAt = 0.0;
            if (!IsDead) return;
            ResetServer();
            NotifyTeleportedServer();
            giftBlastProtectedUntil = Time.timeAsDouble + 1.0;
            Debug.Log("[GiftBlast] player revived " + OwnerClientId);
        }

        public bool KillInstantlyServer()
		{
			if (!base.IsServer || networkDead.Value || PostCreditsFinalArenaController.IsHazardDamageBlocked || HaystackDirector.RoyaleSparesPlayerServer(base.OwnerClientId))
			{
				return false;
			}
			if (networkHealth.Value > 0)
			{
				ApplyDamageServer(networkHealth.Value);
			}
			if (NeedleGameMode.IsGameplayScene(this))
			{
				return IsDowned;
			}
			if (!networkDead.Value)
			{
				DieServer();
			}
			return networkDead.Value;
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void PlayHurtFeedbackClientRpc(byte amount, Vector3 sourceWorld, bool hasDirection)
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(1392567503u, clientRpcParams, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in amount, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in sourceWorld);
				bufferWriter.WriteValueSafe(in hasDirection, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 1392567503u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (!ConsumePredictedFallHurtOwner(hasDirection))
				{
					PresentHurtFeedback(amount, sourceWorld, hasDirection);
				}
			}
		}

		private void PresentHurtFeedback(byte amount, Vector3 sourceWorld, bool hasDirection)
		{
			float num = Mathf.Clamp01((float)(int)amount / 100f);
			hitFlash?.Play();
			Vector3 point = base.transform.position + Vector3.up * 1.2f;
			if (!base.IsOwner)
			{
				HurtBurst.Emit(point, num);
			}
			GetComponent<ProceduralCrewLocomotion>()?.TriggerDamagePresentation(sourceWorld);
			if (base.IsOwner)
			{
				DamageEdgePulse.Show(base.transform, sourceWorld, hasDirection, num);
			}
		}

		private void EnterDownedServer()
		{
			if (!base.IsServer)
			{
				return;
			}
			if (serverSlipUntil > 0.0)
			{
				serverSlipUntil = 0.0; chestPigSlip=false;
				if (serverRaisedDrivenForSlip)
				{
					serverRaisedDrivenForSlip = false;
					serverRaisedDrivenForDowned = true;
				}
			}
			if (player != null && !player.IsExternallyDriven)
			{
				player.ServerSetExternallyDriven(driven: true);
				serverRaisedDrivenForDowned = true;
			}
			player?.ServerSetCollapsed(collapsed: true);
			HaystackDirector.ForClient(base.OwnerClientId, server: true)?.StowInventoryForDeathServer(player);
			CompetitiveRace.Active?.RecordKnockdown(base.OwnerClientId);
			hands?.ForceReleaseAllServer();
			humanCrane?.ForceReleaseAllRelationshipsServer();
			double val = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
			networkDownedAt.Value = Math.Max(0.001, val);
			ResetFallTrackerServer();
			serverWasAirborne = false;
			if (!NeedleGameMode.IsGameplayScene(this))
			{
				EvaluateCrewWipeServer();
			}
		}

		public bool ReviveServer(int restoredHealth)
		{
			if (!base.IsServer || !IsDowned || networkDead.Value)
			{
				return false;
			}
			if (IsNeedlePartyWipePending())
			{
				return false;
			}
			HaystackDirector haystackDirector = HaystackDirector.ForClient(base.OwnerClientId, server: true);
			if ((object)haystackDirector != null && haystackDirector.IsRoyaleMatch)
			{
				return false;
			}
			if (!TryResolveRagdollRecoveryPositionServer(out var recoveryPosition))
			{
				return false;
			}
			hands?.ReleaseAllPlayerCarryRelationshipsServer();
			networkDownedAt.Value = 0.0;
			networkHealth.Value = Mathf.Clamp(restoredHealth, 1, EffectiveMaxHealth);
			MoveToRagdollRecoveryServer(recoveryPosition);
			NotifyTeleportedServer();
			player?.ServerSetCollapsed(collapsed: false);
			if (serverRaisedDrivenForDowned && player != null)
			{
				player.ServerSetExternallyDriven(driven: false);
			}
			serverRaisedDrivenForDowned = false;
			ResetFallTrackerServer();
			serverWasAirborne = false;
			PlayReviveFeedbackClientRpc();
			return true;
		}

		private bool IsNeedlePartyWipePending()
		{
			CampaignVanHub active = CampaignVanHub.Active;
			if (NeedleGameMode.IsGameplayScene(this) && active != null && active.gameObject.scene.handle == base.gameObject.scene.handle)
			{
				return active.IsNeedlePartyWipePending;
			}
			return false;
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void PlayReviveFeedbackClientRpc()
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
				FastBufferWriter bufferWriter = __beginSendClientRpc(2453919438u, clientRpcParams, RpcDelivery.Unreliable);
				__endSendClientRpc(ref bufferWriter, 2453919438u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				Vector3 vector = base.transform.position + Vector3.up * 1.05f;
				hitFlash?.PlayRecovery();
				locomotion?.TriggerRevivePresentation();
				GameplayVfxRouter.Play(GameplayVfxEvent.ReviveBurst, vector);
				GameplayEventSfx.PlayWorld(GameplaySfxEvent.Revive, vector, 1f, 0.82f);
			}
		}

		private bool TryResolveRagdollRecoveryPositionServer(out Vector3 recoveryPosition)
		{
			recoveryPosition = default;
			if (!base.IsServer || player == null || ragdoll == null || !ragdoll.IsRagdolling)
			{
				return false;
			}
			Transform hipsAnchor = ragdoll.HipsAnchor;
			if (hipsAnchor == null)
			{
				return false;
			}
			Vector3 hipsPosition = hipsAnchor.position;
			HaystackDirector.TryFindActiveForScene(base.gameObject.scene, out var hay);
			bool insideHay = hay != null && hay.IsHayDropSpaceOccupied(hipsPosition);
			bool belowWorld = hipsPosition.y < -20f;
			Vector3 resolved = default;
			switch (ResolveRagdollRecoverySource(insideHay, () => TryResolveDirectRagdollRecoveryServer(hipsPosition, out resolved), () =>
			{
				if (!belowWorld && TryResolveNearbyRagdollRecoveryServer(hay, hipsPosition, insideHay, out resolved))
					return true;
				if (!tornadoLandingPending || !player.TryFindTornadoLandingRecoveryServer(hipsPosition, out resolved))
					return false;
				Debug.Log($"[Tornado] Recovered on safe ground near landing {hipsPosition} at {resolved}");
				return true;
			}, () =>
			{
				if (!player.TryResolveSafeRespawnPose(out var pose))
				{
					return false;
				}
				resolved = pose.position;
				return true;
			}))
			{
			case RagdollRecoverySource.None:
				return false;
			case RagdollRecoverySource.Van:
				Debug.Log($"[Respawn] Player {base.OwnerClientId} ragdoll found no clear spot near {hipsPosition}; using the van.");
				break;
			}
			recoveryPosition = resolved;
			return true;
		}

		internal static RagdollRecoverySource ResolveRagdollRecoverySource(bool hipsInsideHay, Func<bool> direct, Func<bool> nearby, Func<bool> van)
		{
			if (!hipsInsideHay && direct != null && direct())
			{
				return RagdollRecoverySource.Direct;
			}
			if (nearby != null && nearby())
			{
				return RagdollRecoverySource.Nearby;
			}
			if (van == null || !van())
			{
				return RagdollRecoverySource.None;
			}
			return RagdollRecoverySource.Van;
		}

		private bool TryResolveDirectRagdollRecoveryServer(Vector3 hipsPosition, out Vector3 position)
		{
			Vector3 vector = hipsPosition;
			int layerMask = CrewRagdoll.ExcludeFrom(-1);
			if (Physics.Raycast(vector + Vector3.up * 0.6f, Vector3.down, out var hitInfo, 5f, layerMask, QueryTriggerInteraction.Ignore))
			{
				vector = hitInfo.point;
			}
			return player.TryFindClearStandingPositionServer(vector, out position);
		}

		private bool TryResolveNearbyRagdollRecoveryServer(HaystackDirector hay, Vector3 hipsPosition, bool insideHay, out Vector3 position)
		{
			Vector3 near = ((insideHay && hay != null) ? hay.NearestPointOutsideHayFootprints(hipsPosition, 1f) : hipsPosition);
			return player.TryFindNearbyRecoveryPositionServer(near, hipsPosition.y + 3f, insideHay, out position);
		}

		private void MoveToRagdollRecoveryServer(Vector3 position)
		{
			if (ragdoll != null && ragdoll.HipsAnchor != null && Vector3.Distance(position, ragdoll.HipsAnchor.position) < 3f)
			{
				player.ServerCommandRagdollRecovery(position, player.ReplicatedViewYaw);
			}
			else
			{
				player.ServerCommandTeleport(position, player.ReplicatedViewYaw);
			}
		}

		private void ReanchorCapsuleUnderRagdollServer()
		{
			bool recoverAtBoundary = serverYeetBoundaryRecovery || tornadoLandingPending;
			serverYeetBoundaryRecovery = false;
			if (recoverAtBoundary && ragdoll != null && ragdoll.IsRagdolling &&
				ragdoll.HipsAnchor != null && player.TryFindYeetBoundaryRecoveryServer(ragdoll.HipsAnchor.position, out var boundaryPosition))
			{
				tornadoLandingPending = false;
				MoveToRagdollRecoveryServer(boundaryPosition);
				NotifyTeleportedServer();
				Debug.Log($"[YEET] Recovered at the play area boundary: {boundaryPosition}");
				return;
			}
			if (TryResolveRagdollRecoveryPositionServer(out var recoveryPosition))
			{
				MoveToRagdollRecoveryServer(recoveryPosition);
				NotifyTeleportedServer();
			}
			tornadoLandingPending = false;
		}

		private static void EvaluateCrewWipeServer()
		{
			int num = 0;
			int num2 = 0;
			for (int i = 0; i < ActiveVitals.Count; i++)
			{
				PlayerVitals playerVitals = ActiveVitals[i];
				if (!(playerVitals == null) && playerVitals.IsSpawned)
				{
					num2++;
					if (!playerVitals.IsDowned)
					{
						num++;
					}
				}
			}
			if (num2 == 0 || num > 0 || UnityEngine.Object.FindFirstObjectByType<CampaignVanHub>() != null)
			{
				return;
			}
			NetworkLevelCoordinator instance = NetworkLevelCoordinator.Instance;
			if (!(instance == null))
			{
				for (int j = 0; j < ActiveVitals.Count; j++)
				{
					ActiveVitals[j]?.ResetServer();
				}
				instance.FailRunServer();
			}
		}

		public int HealServer(int amount)
		{
			if (!base.IsServer || amount <= 0)
			{
				return 0;
			}
			int value = networkHealth.Value;
			if (value <= 0 || IsDead)
			{
				return 0;
			}
			int num = Mathf.Min(EffectiveMaxHealth - value, amount);
			if (num <= 0)
			{
				return 0;
			}
			networkHealth.Value = value + num;
			return num;
		}

		private void TickHealthRegenerationServer()
		{
			double unscaledTimeAsDouble = Time.unscaledTimeAsDouble;
			if (IsDowned || IsDead || player.IsCollapsed || player.IsExternallyDriven)
			{
				nextRegenerationAt = unscaledTimeAsDouble + 10.0;
			}
			else if (Health < EffectiveMaxHealth && !(unscaledTimeAsDouble < nextRegenerationAt))
			{
				HealServer(1);
				nextRegenerationAt = unscaledTimeAsDouble + 0.5;
			}
		}

		public void ResetServer()
		{
			if (base.IsServer)
			{
				if (IsDowned)
				{
					hands?.ReleaseAllPlayerCarryRelationshipsServer();
				}
				serverSlipUntil = 0.0; chestPigSlip=false;
				serverSlipCooldownUntil = 0.0;
				if (serverRaisedDrivenForSlip && player != null)
				{
					player.ServerSetExternallyDriven(driven: false);
				}
				serverRaisedDrivenForSlip = false;
				ClearFatalTornadoLandingServer();
				networkHealth.Value = (serverAppliedMaximum = EffectiveMaxHealth);
				networkDead.Value = false;
				nextRegenerationAt = Time.unscaledTimeAsDouble + 10.0;
				networkDownedAt.Value = 0.0;
				serverDeadAt = 0.0;
				player?.ServerSetCollapsed(collapsed: false);
				if (serverRaisedDrivenForDowned && player != null)
				{
					player.ServerSetExternallyDriven(driven: false);
				}
				serverRaisedDrivenForDowned = false;
				ResetFallTrackerServer();
				serverWasAirborne = false;
			}
		}

		public void NotifyTeleportedServer()
		{
			if (base.IsServer)
			{
				tornadoLandingPending = false;
				serverYeetBoundaryRecovery = false;
				ClearFatalTornadoLandingServer();
				ResetFallTrackerServer();
				serverWasAirborne = false;
			}
		}

		public void NotifyFallConsumedOwner()
		{
			ResetOwnerFallTracker();
			if (base.IsServer)
			{
				NotifyTeleportedServer();
			}
			else if (base.IsOwner && base.IsSpawned)
			{
				NotifyFallConsumedServerRpc();
			}
		}

		[ServerRpc]
		private void NotifyFallConsumedServerRpc()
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
				FastBufferWriter bufferWriter = __beginSendServerRpc(1822597569u, serverRpcParams, RpcDelivery.Reliable);
				__endSendServerRpc(ref bufferWriter, 1822597569u, serverRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				NotifyTeleportedServer();
			}
		}

		protected override void __initializeVariables()
		{
			if (networkHealth == null)
			{
				throw new Exception("PlayerVitals.networkHealth cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkHealth.Initialize(this);
			__nameNetworkVariable(networkHealth, "networkHealth");
			NetworkVariableFields.Add(networkHealth);
			if (networkDownedAt == null)
			{
				throw new Exception("PlayerVitals.networkDownedAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkDownedAt.Initialize(this);
			__nameNetworkVariable(networkDownedAt, "networkDownedAt");
			NetworkVariableFields.Add(networkDownedAt);
			if (networkDead == null)
			{
				throw new Exception("PlayerVitals.networkDead cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkDead.Initialize(this);
			__nameNetworkVariable(networkDead, "networkDead");
			NetworkVariableFields.Add(networkDead);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(3488161301u, __rpc_handler_3488161301, "RequestNeedleReviveRpc", RpcInvokePermission.Everyone);
			__registerRpc(2495154035u, __rpc_handler_2495154035, "RequestPushPlayerRpc", RpcInvokePermission.Everyone);
			__registerRpc(2864050115u, __rpc_handler_2864050115, "PlayFallDamageSfxClientRpc", RpcInvokePermission.Server);
			__registerRpc(1923429664u, __rpc_handler_1923429664, "ReportJetpackBrakingServerRpc", RpcInvokePermission.Owner);
			__registerRpc(976463749u, __rpc_handler_976463749, "PlayBurnDamageClientRpc", RpcInvokePermission.Server);
			__registerRpc(1392567503u, __rpc_handler_1392567503, "PlayHurtFeedbackClientRpc", RpcInvokePermission.Server);
			__registerRpc(2453919438u, __rpc_handler_2453919438, "PlayReviveFeedbackClientRpc", RpcInvokePermission.Server);
			__registerRpc(1822597569u, __rpc_handler_1822597569, "NotifyFallConsumedServerRpc", RpcInvokePermission.Owner);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_3488161301(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				RpcParams ext = rpcParams.Ext;
				((PlayerVitals)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PlayerVitals)target).RequestNeedleReviveRpc(value, ext);
				((PlayerVitals)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2495154035(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				RpcParams ext = rpcParams.Ext;
				((PlayerVitals)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PlayerVitals)target).RequestPushPlayerRpc(value, ext);
				((PlayerVitals)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2864050115(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((PlayerVitals)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PlayerVitals)target).PlayFallDamageSfxClientRpc();
				((PlayerVitals)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1923429664(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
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
				reader.ReadValueSafe(out float value, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out float value2, default(FastBufferWriter.ForPrimitives));
				((PlayerVitals)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PlayerVitals)target).ReportJetpackBrakingServerRpc(value, value2);
				((PlayerVitals)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_976463749(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((PlayerVitals)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PlayerVitals)target).PlayBurnDamageClientRpc();
				((PlayerVitals)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1392567503(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out byte value, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out Vector3 value2);
				reader.ReadValueSafe(out bool value3, default(FastBufferWriter.ForPrimitives));
				((PlayerVitals)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PlayerVitals)target).PlayHurtFeedbackClientRpc(value, value2, value3);
				((PlayerVitals)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2453919438(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((PlayerVitals)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PlayerVitals)target).PlayReviveFeedbackClientRpc();
				((PlayerVitals)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1822597569(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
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
				((PlayerVitals)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((PlayerVitals)target).NotifyFallConsumedServerRpc();
				((PlayerVitals)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "PlayerVitals";
		}
	}
}
