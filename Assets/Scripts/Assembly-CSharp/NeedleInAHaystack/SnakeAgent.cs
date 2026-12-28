using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(Rigidbody))]
	public sealed class SnakeAgent : NetworkBehaviour, IThrownDamageReceiver, ILivingExplosionReceiver, IAnimalToolTarget, IWindForceReceiver
	{
		[Header("References")]
		[SerializeField]
		private Rigidbody body;

		[SerializeField]
		private SnakePresentation presentation;

		private float toolKnockbackUntil;

		[Header("Exposure")]
		[SerializeField]
		[Min(0.05f)]
		private float exposureProbeSeconds = 0.2f;

		[SerializeField]
		[Range(0.1f, 0.75f)]
		private float exposureFootprintRadius = 0.18f;

		[SerializeField]
		[Min(0.1f)]
		private float exposureProbeHalfLength = 0.48f;

		[Header("Pursuit")]
		[SerializeField]
		[Min(0.1f)]
		private float moveSpeed = 5.1f;

		[SerializeField]
		[Min(1f)]
		private float turnDegreesPerSecond = 180f;

		[SerializeField]
		[Min(1f)]
		private float detectionRadius = 14f;

		[SerializeField]
		[Min(1f)]
		private float homeRadius = 140f;

		[SerializeField]
		[Min(0.05f)]
		private float targetRefreshSeconds = 0.25f;

		[SerializeField]
		[Min(0f)]
		private float targetSwitchAdvantage = 0.6f;

		[SerializeField]
		[Min(0f)]
		private float targetMinimumHoldSeconds = 0.45f;

		[SerializeField]
		[Min(1f)]
		private float targetAbandonDistance = 20f;

		[Header("Attention and resting")]
		[SerializeField]
		[Min(5f)]
		private float minimumPursuitSeconds = 22f;

		[SerializeField]
		[Min(5f)]
		private float maximumPursuitSeconds = 32f;

		[SerializeField]
		[Min(1f)]
		private float loseSightSeconds = 2.5f;

		[SerializeField]
		[Min(1f)]
		private float restWakeDistance = 3.5f;

		private SnakeAttentionCycle serverAttention;

		private bool serverHasAwoken;

		private Vector3 serverRetreatFrom;

		private float serverNextSightCheck;

		private bool serverCanSeeTarget;

		[Header("Wandering")]
		[SerializeField]
		[Min(0.1f)]
		private float wanderSpeed = 1.8f;

		[SerializeField]
		[Min(1f)]
		private float wanderStepRadius = 11f;

		[SerializeField]
		[Min(0.5f)]
		private float wanderGoalSeconds = 6f;

		[SerializeField]
		[Min(0f)]
		private float wanderMinimumPauseSeconds = 0.7f;

		[SerializeField]
		[Min(0f)]
		private float wanderMaximumPauseSeconds = 1.8f;

		[SerializeField]
		[Min(0.05f)]
		private float wanderArrivalDistance = 0.55f;

		[Header("Obstacle routing")]
		[SerializeField]
		[Min(0.2f)]
		private float obstacleProbeDistance = 2.4f;

		[SerializeField]
		[Min(0.03f)]
		private float obstacleProbeRadius = 0.22f;

		[SerializeField]
		[Min(0.1f)]
		private float stuckCheckSeconds = 0.35f;

		[SerializeField]
		[Min(0.01f)]
		private float stuckMinimumProgress = 0.14f;

		[SerializeField]
		[Min(0.1f)]
		private float stuckDetourSeconds = 1.8f;

		[SerializeField]
		[Range(15f, 85f)]
		private float stuckDetourDegrees = 62f;

		[SerializeField]
		[Min(0.1f)]
		private float routeSideHoldSeconds = 2.4f;

		[Header("Bite")]
		[SerializeField]
		[Min(0.2f)]
		private float biteRange = 0.82f;

		[SerializeField]
		[Min(0.1f)]
		private float biteCooldownSeconds = 1.4f;

		[SerializeField]
		[Min(1f)]
		private int biteDamage = 18;

		[SerializeField]
		[Range(0f, 1f)]
		private float biteMinimumForwardDot = 0.5f;

		[SerializeField]
		[Min(0f)]
		private float biteOriginForwardOffset = 0.64f;

		[SerializeField]
		[Min(0f)]
		private float biteHorizontalImpulse = 5.5f;

		[SerializeField]
		[Min(0f)]
		private float biteVerticalImpulse = 2.2f;

		[Header("Thrown damage")]
		[SerializeField]
		[Min(0f)]
		private float minimumDamageImpactSpeed = 1.25f;

		[SerializeField]
		[Min(0.1f)]
		private float deathPresentationSeconds = 4.4f;

		[SerializeField]
		[Min(0.1f)]
		private float deathFadeSeconds = 0.9f;

		private readonly NetworkVariable<bool> networkActive = new NetworkVariable<bool>(value: false);

		private const byte MaxHealth = SnakeDamageRules.MaximumHealth;

		private readonly NetworkVariable<byte> networkHealth = new NetworkVariable<byte>(MaxHealth);

		private readonly NetworkVariable<bool> networkDead = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<double> networkDeathStartedAt = new NetworkVariable<double>(-1.0);

		private readonly NetworkVariable<ushort> networkAttackSequence = new NetworkVariable<ushort>(0);

		private readonly Dictionary<int, uint> acceptedThrowSequenceBySource = new Dictionary<int, uint>(32);

		private readonly List<PhysicsPlayerController> serverPlayerScratch = new List<PhysicsPlayerController>(6);

		private readonly List<PigNpcItem> serverPigScratch = new List<PigNpcItem>(12);

		private readonly List<HorseNpcItem> serverHorseScratch = new List<HorseNpcItem>(4);

		private Collider[] snakeColliders = Array.Empty<Collider>();

		private HaystackDirector serverDirector;

		private HayExcavationCollider serverExcavationCollider;

		private Vector3 serverHomePosition;

		private NetworkObject serverTargetActor;

		private ulong serverTargetNetworkObjectId = ulong.MaxValue;

		private float serverNextTargetRefreshTime;

		private float serverTargetLockedUntil;

		private float serverNextBiteTime;

		private float serverNextExposureProbeTime;

		private int serverConsecutiveClearChecks;

		private int serverLogicalStrandIndex = -1;

		private bool serverConfigured;

		private bool serverStartActive;

		private bool serverBushAmbush;

		private Vector3 serverLastProgressPosition;

		private float serverNextProgressCheckTime;

		private float serverBlockedDuration;

		private float serverDetourUntil;

		private float serverDetourSign;

		private Vector3 serverDetourHeading;

		private float serverRouteSideLockedUntil;

		private Vector3 serverSteeringHeading;

		private float serverNextSteeringRefreshTime;

		private Vector3 serverWanderGoal;

		private float serverWanderGoalExpiresAt;

		private float serverWanderPauseUntil;

		private uint serverWanderSequence;

		private bool serverHasWanderGoal;

		private WildlifeCorpseSettleState serverCorpseSettleState;

		private bool corpseCollisionApplied;

		private float nextHayCollisionRefresh;

		private const float SteeringRefreshSeconds = 0.12f;

		private const float MaximumSteeringChangePerRefresh = 58f;

		private const float MaximumForwardRouteDeflection = 89f;

		private bool serverSentByChat;
		private bool serverFollowHaySurface;
		private NetworkObject serverStreamerTarget;

		private double serverChatLeavesAt = double.PositiveInfinity;

		private readonly RaycastHit[] biteObstructions = new RaycastHit[24];

		private double nextPursuitHiss;

		public bool IsActive => networkActive.Value;

		public bool IsDead => networkDead.Value;

		public byte Health => networkHealth.Value;

		public float HealthFraction => Mathf.Clamp01((float)Health / MaxHealth);

		public ushort AttackSequence => networkAttackSequence.Value;

		public float DeathElapsedSeconds
		{
			get
			{
				if (!networkDead.Value || networkDeathStartedAt.Value < 0.0)
				{
					return 0f;
				}
				double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
				return Mathf.Max(0f, (float)(num - networkDeathStartedAt.Value));
			}
		}

		public float DeathFade01 => WildlifeDeathPresentation.ResolveFade01(DeathElapsedSeconds, deathPresentationSeconds, deathFadeSeconds);

		public HaystackDirector SourceDirector => serverDirector;

		public int SpawnLogicalStrandIndex => serverLogicalStrandIndex;

		public bool IsBushAmbush => serverBushAmbush;

		bool ILivingExplosionReceiver.IsAliveForExplosion => !networkDead.Value;

		bool IAnimalToolTarget.CanReceiveToolStrike => !networkDead.Value;

		public bool ConfigureBuriedServer(HaystackDirector director, int logicalStrandIndex, int seed)
		{
			if (director == null || !director.TryGetBuriedFindAnchorPose(logicalStrandIndex, out var pose))
			{
				return false;
			}
			float y = ResolveSeed01(seed, 1397637451u) * 360f;
			base.transform.SetPositionAndRotation(pose.position, Quaternion.Euler(0f, y, 0f));
			ConfigureBuriedServer(director, pose.position, seed);
			serverLogicalStrandIndex = logicalStrandIndex;
			return true;
		}

		public void ConfigureBuriedServer(HaystackDirector director, Vector3 home, int seed)
		{
			serverBushAmbush = false;
			serverDirector = director;
			serverHomePosition = home;
			serverConfigured = true;
			serverStartActive = false;
			serverLogicalStrandIndex = -1;
			presentation?.ConfigurePhase(ResolveSeed01(seed, 1463899717u));
		}

		public void ConfigureActiveServer(Vector3 home, int seed)
		{
			serverBushAmbush = false;
			serverDirector = null;
			serverHomePosition = home;
			serverConfigured = true;
			serverStartActive = true;
			serverLogicalStrandIndex = -1;
			presentation?.ConfigurePhase(ResolveSeed01(seed, 1463899717u));
		}

		public void ConfigureChatServer(Vector3 home, int seed, float lifetimeSeconds, NetworkObject streamer)
		{
			ConfigureActiveServer(home, seed);
			serverSentByChat = true;
			serverStreamerTarget = streamer;
			serverChatLeavesAt = Time.timeAsDouble + (double)Mathf.Max(5f, lifetimeSeconds);
		}

		public void ConfigureBushServer(HaystackDirector director, Vector3 home, int seed)
		{
			ConfigureBuriedServer(director, home, seed);
			serverBushAmbush = true;
			serverFollowHaySurface = true;
		}

		public void NotifyHayCollisionCommittedServer()
		{
			if (base.IsServer && !networkActive.Value && !networkDead.Value)
			{
				serverNextExposureProbeTime = 0f;
			}
		}

		private void Awake()
		{
			if (body == null)
			{
				body = GetComponent<Rigidbody>();
			}
			if (presentation == null)
			{
				presentation = GetComponentInChildren<SnakePresentation>(includeInactive: true);
			}
			snakeColliders = GetComponentsInChildren<Collider>(includeInactive: true);
		}

		void ILivingExplosionReceiver.ReceiveExplosionServer(Vector3 origin)
		{
			TryApplyExplosionDamageServer(origin);
		}

		public override void OnNetworkSpawn()
		{
			detectionRadius = Mathf.Min(detectionRadius, 14f);
			targetAbandonDistance = Mathf.Min(targetAbandonDistance, 20f);
			targetRefreshSeconds = Mathf.Min(targetRefreshSeconds, 0.25f);
			targetSwitchAdvantage = Mathf.Min(targetSwitchAdvantage, 0.6f);
			targetMinimumHoldSeconds = Mathf.Min(targetMinimumHoldSeconds, 0.45f);
			loseSightSeconds = Mathf.Min(loseSightSeconds, 2.5f);
			if (FullGameFeatures.Enabled)
			{
				minimumPursuitSeconds = Mathf.Min(minimumPursuitSeconds, 8f);
				maximumPursuitSeconds = Mathf.Min(maximumPursuitSeconds, 12f);
			}
			LivingExplosionDamage.Register(this);
			NetworkVariable<bool> networkVariable = networkActive;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleActiveChanged));
			NetworkVariable<byte> networkVariable2 = networkHealth;
			networkVariable2.OnValueChanged = (NetworkVariable<byte>.OnValueChangedDelegate)Delegate.Combine(networkVariable2.OnValueChanged, new NetworkVariable<byte>.OnValueChangedDelegate(HandleHealthChanged));
			NetworkVariable<bool> networkVariable3 = networkDead;
			networkVariable3.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable3.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleDeadChanged));
			NetworkVariable<ushort> networkVariable4 = networkAttackSequence;
			networkVariable4.OnValueChanged = (NetworkVariable<ushort>.OnValueChangedDelegate)Delegate.Combine(networkVariable4.OnValueChanged, new NetworkVariable<ushort>.OnValueChangedDelegate(HandleAttackSequenceChanged));
			if (base.IsServer)
			{
				corpseCollisionApplied = false;
				serverCorpseSettleState = default;
				if (!serverConfigured)
				{
					serverHomePosition = base.transform.position;
				}
				networkHealth.Value = MaxHealth;
				networkDeathStartedAt.Value = -1.0;
				networkDead.Value = false;
				networkActive.Value = serverStartActive;
				if (serverStartActive)
				{
					BeginPursuitServer();
				}
				if (!serverStartActive)
				{
					if ((object)serverDirector == null)
					{
						serverDirector = UnityEngine.Object.FindFirstObjectByType<HaystackDirector>();
					}
					if (!serverBushAmbush)
					{
						SubscribeToCollisionCommitsServer();
					}
				}
				serverLastProgressPosition = ((body != null) ? body.position : base.transform.position);
				serverNextProgressCheckTime = Time.time + stuckCheckSeconds;
				serverDetourSign = (((GetInstanceID() & 1) == 0) ? (-1f) : 1f);
				serverRouteSideLockedUntil = Time.time + routeSideHoldSeconds;
				serverHasWanderGoal = false;
				serverWanderPauseUntil = Time.time + ResolveWanderPauseSeconds();
			}
			ApplyReplicatedPhysicsState();
			presentation?.ApplyStateImmediate(networkActive.Value, networkDead.Value);
			if (!base.IsServer && networkActive.Value)
			{
				PlayAlertAudio();
			}
		}

		public override void OnNetworkDespawn()
		{
			LivingExplosionDamage.Unregister(this);
			NetworkVariable<bool> networkVariable = networkActive;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleActiveChanged));
			NetworkVariable<byte> networkVariable2 = networkHealth;
			networkVariable2.OnValueChanged = (NetworkVariable<byte>.OnValueChangedDelegate)Delegate.Remove(networkVariable2.OnValueChanged, new NetworkVariable<byte>.OnValueChangedDelegate(HandleHealthChanged));
			NetworkVariable<bool> networkVariable3 = networkDead;
			networkVariable3.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable3.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleDeadChanged));
			NetworkVariable<ushort> networkVariable4 = networkAttackSequence;
			networkVariable4.OnValueChanged = (NetworkVariable<ushort>.OnValueChangedDelegate)Delegate.Remove(networkVariable4.OnValueChanged, new NetworkVariable<ushort>.OnValueChangedDelegate(HandleAttackSequenceChanged));
			UnsubscribeFromCollisionCommitsServer();
		}

		public override void OnDestroy()
		{
			UnsubscribeFromCollisionCommitsServer();
			base.OnDestroy();
		}

		private void FixedUpdate()
		{
			if (!base.IsSpawned || !base.IsServer || body == null)
			{
				return;
			}
			if (serverSentByChat ? (Time.timeAsDouble >= serverChatLeavesAt) : NeedleGameMode.IsFreePlayScene(this))
			{
				RuntimeNetworkSpawner.DespawnServer(base.NetworkObject);
			}
			else if (networkDead.Value)
			{
				WildlifeCorpseCollisionPolicy.TickSettleServer(body, base.transform, Time.fixedDeltaTime, ref serverCorpseSettleState);
				if (DeathElapsedSeconds >= Mathf.Max(0.1f, deathPresentationSeconds))
				{
					RuntimeNetworkSpawner.DespawnServer(base.NetworkObject);
				}
			}
			else
			{
				if (Time.time < toolKnockbackUntil)
				{
					return;
				}
				if (!networkActive.Value)
				{
					if (serverHasAwoken)
					{
						TickRestingServer();
					}
					else
					{
						TickDormantExposureServer();
					}
					return;
				}
				if (!serverFollowHaySurface && Time.time >= nextHayCollisionRefresh)
				{
					nextHayCollisionRefresh = Time.time + 0.5f;
					serverDirector?.LetSnakeFallThroughHay(body);
				}
				CritterSurfaceLocomotion.RecoverFreedBodyServer(body);
				if (serverAttention.Retreating)
				{
					TickRetreatServer();
					return;
				}
				bool flag = TryResolvePlayerTargetServer(out var target);
				float time = Time.time;
				if (time >= serverNextSightCheck)
				{
					serverNextSightCheck = time + targetRefreshSeconds;
					serverCanSeeTarget = flag && CanNoticeTarget(target, targetAbandonDistance);
				}
				if (!serverSentByChat && serverAttention.TickPursuit(time, flag && serverCanSeeTarget, loseSightSeconds))
				{
					serverRetreatFrom = (flag ? target.transform.position : (body.position - base.transform.forward));
					SetTargetServer(null);
					serverHasWanderGoal = false;
					serverWanderPauseUntil = time;
					TickRetreatServer();
				}
				else
				{
					if (CritterSurfaceLocomotion.IsFalling(body))
					{
						return;
					}
					body.angularVelocity = Vector3.zero;
					if (!flag)
					{
						TickWanderingServer();
						return;
					}
					if (base.NetworkManager.ServerTime.Time >= nextPursuitHiss)
					{
						nextPursuitHiss = base.NetworkManager.ServerTime.Time + 3.0 + (double)((float)(base.NetworkObjectId % 7) * 0.2f);
						PursuitHissRpc();
					}
					Vector3 vector = target.transform.position - body.position;
					vector.y = 0f;
					if (vector.sqrMagnitude < 0.01f)
					{
						TryBiteTargetServer(target, body.rotation);
						CritterSurfaceLocomotion.DriveAlongGroundServer(body, Vector3.zero, 0f);
						return;
					}
					float magnitude = vector.magnitude;
					float num = biteOriginForwardOffset + biteRange * 0.65f;
					vector.Normalize();
					vector = ((magnitude <= num) ? vector : ResolvePursuitHeadingServer(vector, target.transform.position, Time.time));
					Quaternion quaternion = SnakePursuitRules.ResolveTurnRotation(body.rotation, vector, turnDegreesPerSecond * Time.fixedDeltaTime);
					body.rotation = quaternion;
					Vector3 vector2 = SnakePursuitRules.ResolveHorizontalForward(quaternion);
					float num2 = SnakePursuitRules.ResolveForwardSpeedScale(vector2, vector);
					CritterSurfaceLocomotion.DriveAlongGroundServer(body, vector2, SnakePursuitRules.ResolveApproachSpeed(moveSpeed * num2, magnitude, num, Time.fixedDeltaTime));
					body.angularVelocity = Vector3.zero;
					TryBiteTargetServer(target, quaternion);
				}
			}
		}

		private void TickWanderingServer()
		{
			float time = Time.time;
			if (time < serverWanderPauseUntil)
			{
				CritterSurfaceLocomotion.DriveAlongGroundServer(body, Vector3.zero, 0f);
				return;
			}
			Vector3 vector = serverWanderGoal - body.position;
			vector.y = 0f;
			bool flag = serverHasWanderGoal && vector.sqrMagnitude <= wanderArrivalDistance * wanderArrivalDistance;
			if ((!serverHasWanderGoal || time >= serverWanderGoalExpiresAt) | flag)
			{
				if (flag)
				{
					serverWanderPauseUntil = time + ResolveWanderPauseSeconds();
				}
				serverHasWanderGoal = TryChooseWanderGoalServer(time);
				CritterSurfaceLocomotion.DriveAlongGroundServer(body, Vector3.zero, 0f);
			}
			else
			{
				float magnitude = vector.magnitude;
				Vector3 desired = vector / Mathf.Max(magnitude, 0.0001f);
				Vector3 desiredHeading = ResolvePursuitHeadingServer(desired, serverWanderGoal, time);
				Quaternion rotation = SnakePursuitRules.ResolveTurnRotation(body.rotation, desiredHeading, turnDegreesPerSecond * 0.62f * Time.fixedDeltaTime);
				body.rotation = rotation;
				Vector3 vector2 = SnakePursuitRules.ResolveHorizontalForward(rotation);
				float num = SnakePursuitRules.ResolveForwardSpeedScale(vector2, desiredHeading);
				CritterSurfaceLocomotion.DriveAlongGroundServer(body, vector2, SnakePursuitRules.ResolveApproachSpeed(wanderSpeed * num, magnitude, wanderArrivalDistance, Time.fixedDeltaTime));
				body.angularVelocity = Vector3.zero;
			}
		}

		private void BeginPursuitServer()
		{
			nextPursuitHiss = base.NetworkManager.ServerTime.Time + 3.0 + (double)((float)(base.NetworkObjectId % 7) * 0.2f);
			serverHasAwoken = true;
			float duration = Mathf.Lerp(minimumPursuitSeconds, Mathf.Max(minimumPursuitSeconds, maximumPursuitSeconds), ResolveSeed01(GetInstanceID(), 1096045646u));
			serverAttention.Awaken(Time.time, duration);
			serverNextSightCheck = 0f;
			serverCanSeeTarget = false;
			serverNextTargetRefreshTime = 0f;
		}

		private void TickRetreatServer()
		{
			bool flag = !CritterSurfaceLocomotion.IsFalling(body);
			bool arrived = serverHasWanderGoal && HorizontalDistanceSq(body.position, serverWanderGoal) <= wanderArrivalDistance * wanderArrivalDistance;
			if (serverAttention.TryRest(Time.time, flag, arrived))
			{
				SetTargetServer(null);
				serverHasWanderGoal = false;
				networkActive.Value = false;
			}
			else if (flag)
			{
				TickWanderingServer();
			}
		}

		private void TickRestingServer()
		{
			if (Time.time < serverNextExposureProbeTime || !serverAttention.CanWake(Time.time))
			{
				return;
			}
			serverNextExposureProbeTime = Time.time + exposureProbeSeconds;
			PhysicsPlayerController.CopySpawnedPlayers(serverPlayerScratch);
			foreach (PhysicsPlayerController item in serverPlayerScratch)
			{
				if (!(item == null) && !(item.gameObject.scene != base.gameObject.scene) && IsEligiblePlayer(item.NetworkObject) && base.NetworkManager.ConnectedClients.ContainsKey(item.OwnerClientId) && CanNoticeTarget(item.NetworkObject, restWakeDistance))
				{
					networkActive.Value = true;
					SetTargetServer(item.NetworkObject);
					break;
				}
			}
		}

		private bool CanNoticeTarget(NetworkObject target, float range)
		{
			if (target == null)
			{
				return false;
			}
			Vector3 vector = base.transform.position + Vector3.up * 0.3f;
			Vector3 vector2 = target.transform.position + Vector3.up * 0.6f - vector;
			if (vector2.sqrMagnitude > range * range || Mathf.Abs(vector2.y) > 3f)
			{
				return false;
			}
			if (Physics.Raycast(vector, vector2.normalized, out var hitInfo, vector2.magnitude, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore))
			{
				return hitInfo.collider.transform.IsChildOf(target.transform);
			}
			return true;
		}

		private bool TryChooseWanderGoalServer(float now)
		{
			Vector3 position = body.position;
			float num = Mathf.Max(1f, homeRadius);
			for (int i = 0; i < 8; i++)
			{
				serverWanderSequence++;
				int seed = GetInstanceID() ^ ((int)serverWanderSequence * -1640531527);
				float f = ResolveSeed01(seed, 1463897668u) * MathF.PI * 2f;
				if (serverAttention.Retreating)
				{
					Vector3 vector = position - serverRetreatFrom;
					f = Mathf.Atan2(vector.z, vector.x) + Mathf.Lerp(-1.1f, 1.1f, ResolveSeed01(seed, 1380275028u));
				}
				float num2 = Mathf.Lerp(wanderStepRadius * 0.45f, wanderStepRadius, ResolveSeed01(seed, 1398031696u));
				Vector3 vector2 = position + new Vector3(Mathf.Cos(f) * num2, 0f, Mathf.Sin(f) * num2);
				Vector3 vector3 = vector2 - serverHomePosition;
				vector3.y = 0f;
				if (vector3.sqrMagnitude > num * num)
				{
					Vector3 vector4 = vector3.normalized * num;
					vector2.x = serverHomePosition.x + vector4.x;
					vector2.z = serverHomePosition.z + vector4.z;
				}
				if (Physics.Raycast(vector2 + Vector3.up * 5f, Vector3.down, out var hitInfo, 14f, -1, QueryTriggerInteraction.Ignore) && !(hitInfo.normal.y < 0.2f))
				{
					serverWanderGoal = hitInfo.point + Vector3.up * 0.04f;
					serverWanderGoalExpiresAt = now + Mathf.Max(0.5f, wanderGoalSeconds);
					serverSteeringHeading = Vector3.zero;
					serverNextSteeringRefreshTime = 0f;
					return true;
				}
			}
			serverWanderPauseUntil = now + Mathf.Max(0.5f, wanderMinimumPauseSeconds);
			return false;
		}

		private float ResolveWanderPauseSeconds()
		{
			float a = Mathf.Max(0f, wanderMinimumPauseSeconds);
			float b = Mathf.Max(a, wanderMaximumPauseSeconds);
			serverWanderSequence++;
			int seed = GetInstanceID() ^ ((int)serverWanderSequence * -2048144789);
			return Mathf.Lerp(a, b, ResolveSeed01(seed, 1346458963u));
		}

		private Vector3 ResolvePursuitHeadingServer(Vector3 desired, Vector3 targetPosition, float now)
		{
			if (now < serverNextSteeringRefreshTime && serverSteeringHeading.sqrMagnitude > 0.0001f)
			{
				return serverSteeringHeading;
			}
			float probeDistance = Mathf.Min(obstacleProbeDistance, Mathf.Sqrt(HorizontalDistanceSq(targetPosition, body.position)));
			Vector3 vector = CritterSteering.SteerAroundObstacles(body, desired, probeDistance, obstacleProbeRadius, serverDetourSign, skipConservativeNonConvexOverlaps: true, 89f);
			if (Vector3.Dot(vector, desired) > 0.999f)
			{
				serverBlockedDuration = 0f;
				serverDetourUntil = 0f;
				serverDetourHeading = Vector3.zero;
				serverLastProgressPosition = body.position;
				serverNextProgressCheckTime = now + stuckCheckSeconds;
				serverSteeringHeading = desired;
				serverNextSteeringRefreshTime = now + 0.12f;
				return desired;
			}
			if (now >= serverNextProgressCheckTime)
			{
				float num = Mathf.Sqrt(HorizontalDistanceSq(body.position, serverLastProgressPosition));
				float num2 = HorizontalDistanceSq(targetPosition, body.position);
				Vector3 rhs = ((serverSteeringHeading.sqrMagnitude > 0.0001f) ? serverSteeringHeading : desired);
				bool flag = num2 > biteRange * biteRange * 1.35f && Vector3.Dot(SnakePursuitRules.ResolveHorizontalForward(body.rotation), rhs) > 0.35f;
				serverBlockedDuration = ((flag && num < stuckMinimumProgress) ? (serverBlockedDuration + stuckCheckSeconds) : 0f);
				serverLastProgressPosition = body.position;
				serverNextProgressCheckTime = now + stuckCheckSeconds;
				if (serverBlockedDuration >= stuckCheckSeconds * 2f && now >= serverDetourUntil)
				{
					if (Mathf.Approximately(serverDetourSign, 0f))
					{
						serverDetourSign = (((GetInstanceID() & 1) == 0) ? (-1f) : 1f);
					}
					else if (now >= serverRouteSideLockedUntil)
					{
						serverDetourSign = 0f - serverDetourSign;
					}
					serverDetourUntil = now + stuckDetourSeconds;
					serverDetourHeading = SnakePursuitRules.ResolveCommittedDetour(desired, serverDetourSign, stuckDetourDegrees);
					serverRouteSideLockedUntil = now + Mathf.Max(stuckDetourSeconds, routeSideHoldSeconds);
					serverBlockedDuration = 0f;
					serverNextSteeringRefreshTime = 0f;
				}
			}
			Vector3 desiredDirection = ((now < serverDetourUntil && serverDetourHeading.sqrMagnitude > 0.0001f) ? serverDetourHeading : desired);
			Vector3 candidateHeading = ((now >= serverDetourUntil) ? vector : CritterSteering.SteerAroundObstacles(body, desiredDirection, probeDistance, obstacleProbeRadius, serverDetourSign, skipConservativeNonConvexOverlaps: true, 89f));
			if (candidateHeading.sqrMagnitude < 0.0001f)
			{
				candidateHeading = SnakePursuitRules.ResolveCommittedDetour(desired, Mathf.Approximately(serverDetourSign, 0f) ? 1f : serverDetourSign, Mathf.Min(78f, stuckDetourDegrees + 12f));
			}
			serverSteeringHeading = SnakePursuitRules.RetainRouteHeading(serverSteeringHeading, candidateHeading, 58f);
			serverNextSteeringRefreshTime = now + 0.12f;
			return serverSteeringHeading;
		}

		private void TickDormantExposureServer()
		{
			if (serverDirector == null || Time.time < serverNextExposureProbeTime)
			{
				return;
			}
			serverNextExposureProbeTime = Time.time + exposureProbeSeconds;
			if (serverBushAmbush)
			{
				TickBushAmbushServer();
				return;
			}
			Bounds bounds = ResolveColliderBounds();
			Vector3 vector = bounds.center + Vector3.down * bounds.extents.y;
			Vector3 forward = base.transform.forward;
			forward.y = 0f;
			if (forward.sqrMagnitude < 0.0001f)
			{
				forward = Vector3.forward;
			}
			else
			{
				forward.Normalize();
			}
			float num = Mathf.Min(Mathf.Max(0.1f, exposureProbeHalfLength), Mathf.Max(0.1f, bounds.extents.z * 0.72f));
			int num2 = 0;
			if (HasSupportAtServer(vector - forward * num))
			{
				num2++;
			}
			if (HasSupportAtServer(vector))
			{
				num2++;
			}
			if (HasSupportAtServer(vector + forward * num))
			{
				num2++;
			}
			if (!serverDirector.IsHayColumnSolidBelow(vector))
			{
				num2 = 0;
			}
			bool overlapsCertifiedHay = serverDirector.HasBuriedFindCollisionOverlap(snakeColliders);
			bool exposedOnSurface = false;
			if (num2 > 0 && !overlapsCertifiedHay && !serverDirector.IsHayDropSpaceOccupied(bounds.center)
				&& !serverDirector.IsHayDropSpaceOccupied(bounds.center + forward * num)
				&& !serverDirector.IsHayDropSpaceOccupied(bounds.center - forward * num))
			{
				// Excavating the sides can expose a snake with hay still supporting its belly.
				PhysicsPlayerController.CopySpawnedPlayers(serverPlayerScratch);
				foreach (var player in serverPlayerScratch)
				{
					if (player && player.gameObject.scene == gameObject.scene && IsEligiblePlayer(player.NetworkObject)
						&& CanNoticeTarget(player.NetworkObject, restWakeDistance))
					{
						num2 = 0;
						exposedOnSurface = true;
						break;
					}
				}
			}
			if (num2 == 0)
			{
				serverConsecutiveClearChecks++;
			}
			else
			{
				serverConsecutiveClearChecks = 0;
			}
			if (SnakeExposureRules.ShouldActivate(num2, 3, overlapsCertifiedHay, serverConsecutiveClearChecks))
			{
				serverFollowHaySurface = exposedOnSurface;
				networkActive.Value = true;
				serverConsecutiveClearChecks = 0;
				UnsubscribeFromCollisionCommitsServer();
			}
		}

		private void TickBushAmbushServer()
		{
			PhysicsPlayerController.CopySpawnedPlayers(serverPlayerScratch);
			foreach (PhysicsPlayerController item in serverPlayerScratch)
			{
				if (item == null || item.gameObject.scene != base.gameObject.scene || !IsEligiblePlayer(item.NetworkObject) || !base.NetworkManager.ConnectedClients.ContainsKey(item.OwnerClientId))
				{
					continue;
				}
				Vector3 vector = item.transform.position + Vector3.up * 0.6f;
				Vector3 vector2 = base.transform.position + Vector3.up * 0.3f;
				if (!((vector - vector2).sqrMagnitude > 25f))
				{
					Vector3 vector3 = vector - vector2;
					if (!Physics.Raycast(vector2, vector3.normalized, out var hitInfo, vector3.magnitude, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore) || hitInfo.collider.transform.IsChildOf(item.transform))
					{
						networkActive.Value = true;
						SetTargetServer(item.NetworkObject);
						break;
					}
				}
			}
		}

		private bool HasSupportAtServer(Vector3 point)
		{
			int occupiedSamples;
			int sampleCount;
			return serverDirector.HasBuriedFindSupport(point, exposureFootprintRadius, out occupiedSamples, out sampleCount);
		}

		private Bounds ResolveColliderBounds()
		{
			bool flag = false;
			Bounds result = new Bounds(base.transform.position, Vector3.one * 0.2f);
			for (int i = 0; i < snakeColliders.Length; i++)
			{
				Collider collider = snakeColliders[i];
				if (!(collider == null) && collider.enabled)
				{
					if (!flag)
					{
						result = collider.bounds;
						flag = true;
					}
					else
					{
						result.Encapsulate(collider.bounds);
					}
				}
			}
			return result;
		}

		private void SubscribeToCollisionCommitsServer()
		{
			if (base.IsServer && !(serverExcavationCollider != null))
			{
				serverExcavationCollider = ((serverDirector != null) ? serverDirector.GetComponentInChildren<HayExcavationCollider>(includeInactive: true) : null);
				if ((object)serverExcavationCollider == null)
				{
					serverExcavationCollider = UnityEngine.Object.FindFirstObjectByType<HayExcavationCollider>();
				}
				if (serverExcavationCollider != null)
				{
					serverExcavationCollider.CellStateCommitted += HandleCellStateCommittedServer;
				}
			}
		}

		private void UnsubscribeFromCollisionCommitsServer()
		{
			if (serverExcavationCollider != null)
			{
				serverExcavationCollider.CellStateCommitted -= HandleCellStateCommittedServer;
				serverExcavationCollider = null;
			}
		}

		private void HandleCellStateCommittedServer(int _, float __, ushort ___)
		{
			NotifyHayCollisionCommittedServer();
		}

		private bool TryResolvePlayerTargetServer(out NetworkObject target)
		{
			target = null;
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.IsListening)
			{
				return false;
			}
			if (serverSentByChat && IsEligiblePlayer(serverStreamerTarget) && serverStreamerTarget.gameObject.scene == gameObject.scene)
			{
				target = serverStreamerTarget;
				return true;
			}
			bool flag = IsEligibleAttackTarget(serverTargetActor) && serverTargetActor.NetworkObjectId == serverTargetNetworkObjectId && (serverTargetActor.transform.position - body.position).sqrMagnitude <= targetAbandonDistance * targetAbandonDistance;
			if ((serverTargetActor != null && !flag) || Time.time >= serverNextTargetRefreshTime)
			{
				serverNextTargetRefreshTime = Time.time + targetRefreshSeconds;
				NetworkObject nearest = null;
				float nearestDistanceSq = detectionRadius * detectionRadius;
				NetworkObject networkObject = (flag ? serverTargetActor : null);
				float num = ((networkObject != null) ? (networkObject.transform.position - body.position).sqrMagnitude : float.PositiveInfinity);
				foreach (NetworkClient connectedClients in singleton.ConnectedClientsList)
				{
					NetworkObject candidate = connectedClients?.PlayerObject;
					ConsiderTargetCandidate(candidate, ref nearest, ref nearestDistanceSq);
				}
				PigNpcItem.CopySpawnedPigs(serverPigScratch);
				for (int i = 0; i < serverPigScratch.Count; i++)
				{
					PigNpcItem pigNpcItem = serverPigScratch[i];
					NetworkObject candidate2 = ((pigNpcItem != null) ? pigNpcItem.GetComponent<NetworkObject>() : null);
					ConsiderTargetCandidate(candidate2, ref nearest, ref nearestDistanceSq);
				}
				HorseNpcItem.CopySpawnedHorses(serverHorseScratch);
				for (int j = 0; j < serverHorseScratch.Count; j++)
				{
					HorseNpcItem horseNpcItem = serverHorseScratch[j];
					ConsiderTargetCandidate((horseNpcItem != null) ? horseNpcItem.NetworkObject : null, ref nearest, ref nearestDistanceSq);
				}
				serverHorseScratch.Clear();
				PhysicsPlayerController.CopySpawnedPlayers(serverPlayerScratch);
				for (int k = 0; k < serverPlayerScratch.Count; k++)
				{
					PhysicsPlayerController physicsPlayerController = serverPlayerScratch[k];
					NetworkObject networkObject2 = ((physicsPlayerController != null) ? physicsPlayerController.GetComponent<NetworkObject>() : null);
					if (!(networkObject2 == null) && singleton.ConnectedClients.ContainsKey(networkObject2.OwnerClientId))
					{
						ConsiderTargetCandidate(networkObject2, ref nearest, ref nearestDistanceSq);
					}
				}
				bool targetLockActive = networkObject != null && Time.time < serverTargetLockedUntil;
				if (networkObject == null)
				{
					SetTargetServer(nearest);
				}
				else if (num > targetAbandonDistance * targetAbandonDistance)
				{
					SetTargetServer(nearest);
				}
				else if (nearest != null && nearest != networkObject)
				{
					float currentDistance = Mathf.Sqrt(num);
					float candidateDistance = Mathf.Sqrt(nearestDistanceSq);
					if (!CanNoticeTarget(networkObject, targetAbandonDistance) || SnakePursuitRules.ShouldSwitchTarget(currentDistance, candidateDistance, targetSwitchAdvantage, targetLockActive))
					{
						SetTargetServer(nearest);
					}
				}
			}
			target = (IsEligibleAttackTarget(serverTargetActor) ? serverTargetActor : null);
			if (target != null)
			{
				return true;
			}
			serverTargetNetworkObjectId = ulong.MaxValue;
			return false;
		}

		private void ConsiderTargetCandidate(NetworkObject candidate, ref NetworkObject nearest, ref float nearestDistanceSq)
		{
			if (IsEligibleAttackTarget(candidate) && !(candidate.gameObject.scene.handle != base.gameObject.scene.handle))
			{
				float sqrMagnitude = (candidate.transform.position - body.position).sqrMagnitude;
				if (!(sqrMagnitude >= nearestDistanceSq) && CanNoticeTarget(candidate, detectionRadius))
				{
					nearest = candidate;
					nearestDistanceSq = sqrMagnitude;
				}
			}
		}

		private void SetTargetServer(NetworkObject target)
		{
			if (!(serverTargetActor == target) || serverTargetNetworkObjectId != (ulong)((target != null) ? ((long)target.NetworkObjectId) : (-1L)))
			{
				serverTargetActor = target;
				serverTargetNetworkObjectId = ((target != null) ? target.NetworkObjectId : ulong.MaxValue);
				serverTargetLockedUntil = ((target != null) ? (Time.time + targetMinimumHoldSeconds) : 0f);
				if (target != null)
				{
					serverHasWanderGoal = false;
				}
				serverSteeringHeading = Vector3.zero;
				serverNextSteeringRefreshTime = 0f;
				serverNextSightCheck = 0f;
				serverCanSeeTarget = false;
			}
		}

		private static bool IsEligibleAttackTarget(NetworkObject candidate)
		{
			if (candidate == null || !candidate.IsSpawned)
			{
				return false;
			}
			PigNpcItem component = candidate.GetComponent<PigNpcItem>();
			if (component != null)
			{
				if (!component.IsDead && !component.InventoryStowed)
				{
					return !component.IsBeingShredded;
				}
				return false;
			}
			HorseNpcItem component2 = candidate.GetComponent<HorseNpcItem>();
			if (component2 != null)
			{
				return !component2.IsDead;
			}
			return IsEligiblePlayer(candidate);
		}

		private static bool IsEligiblePlayer(NetworkObject candidate)
		{
			if (candidate == null || !candidate.IsSpawned)
			{
				return false;
			}
			PlayerVitals component = candidate.GetComponent<PlayerVitals>();
			if (component == null || component.IsDowned)
			{
				return false;
			}
			PhysicsPlayerController component2 = candidate.GetComponent<PhysicsPlayerController>();
			if (!(component2 == null))
			{
				return !component2.IsDeveloperSpectator;
			}
			return true;
		}

		private void TryBiteTargetServer(NetworkObject target, Quaternion facingRotation)
		{
			if (Time.time < serverNextBiteTime || !IsEligibleAttackTarget(target))
			{
				return;
			}
			Vector3 vector = SnakePursuitRules.ResolveHorizontalForward(facingRotation);
			Vector3 vector2 = SnakePursuitRules.ResolveBiteOrigin(body.position, vector, biteOriginForwardOffset);
			if (!CanReachBiteTarget(target.GetComponent<Collider>(), vector2, vector))
			{
				return;
			}
			PigNpcItem component = target.GetComponent<PigNpcItem>();
			HorseNpcItem horseNpcItem = ((component == null) ? target.GetComponent<HorseNpcItem>() : null);
			PlayerVitals playerVitals = ((component == null && horseNpcItem == null) ? target.GetComponent<PlayerVitals>() : null);
			bool num;
			if (!(component != null))
			{
				if (!(horseNpcItem != null))
				{
					if (!(playerVitals != null))
					{
						return;
					}
					int damage = biteDamage;
					if ((target.TryGetComponent<RecoveryRapidSweep>(out var sweep) && sweep.isActiveAndEnabled && sweep.Playing) ||
						(target.TryGetComponent<RecoveryRapidSweepGorilla>(out var gorilla) && gorilla.isActiveAndEnabled && gorilla.Playing))
					{
						damage = Mathf.Min(damage, Mathf.Max(0, playerVitals.Health - 1));
					}
					num = playerVitals.ApplyDamageServer(damage, vector2) > 0;
				}
				else
				{
					num = horseNpcItem.TryApplySnakeBiteDamageServer(biteDamage, vector2);
				}
			}
			else
			{
				num = component.TryApplySnakeBiteDamageServer(biteDamage, vector2);
			}
			if (!num)
			{
				return;
			}
			serverNextBiteTime = Time.time + biteCooldownSeconds;
			networkAttackSequence.Value++;
			if (!(component != null) && !(horseNpcItem != null))
			{
				PhysicsPlayerController component2 = target.GetComponent<PhysicsPlayerController>();
				if (!(component2 == null))
				{
					Vector3 vector3 = target.transform.position - body.position;
					vector3.y = 0f;
					Vector3 vector4 = ((vector3.sqrMagnitude > 0.0001f) ? vector3.normalized : (-target.transform.forward));
					component2.ServerCommandImpulse(vector4 * biteHorizontalImpulse + Vector3.up * biteVerticalImpulse);
				}
			}
		}

		internal bool CanReachBiteTarget(Collider target, Vector3 origin, Vector3 facing)
		{
			if (target == null || !target.enabled || target.isTrigger)
			{
				return false;
			}
			Vector3 vector = target.ClosestPoint(origin);
			Vector3 vector2 = vector - origin;
			// Check the arc from the body: at contact the head can already be past
			// the near side of a capsule while the player is directly in front.
			if (Mathf.Abs(vector2.y) > 0.45f || vector2.sqrMagnitude > biteRange * biteRange ||
				!SnakePursuitRules.IsInsideForwardBiteArc(body.position, facing, target.bounds.center, float.PositiveInfinity, biteMinimumForwardDot))
			{
				return false;
			}
			float magnitude = vector2.magnitude;
			if (magnitude < 0.001f)
			{
				return true;
			}
			int num = Physics.RaycastNonAlloc(origin, vector2 / magnitude, biteObstructions, magnitude, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
			if (num == biteObstructions.Length)
			{
				return false;
			}
			for (int i = 0; i < num; i++)
			{
				Collider collider = biteObstructions[i].collider;
				if (!(collider == null) && !(collider == target) && !collider.transform.IsChildOf(base.transform) && !collider.transform.IsChildOf(target.transform))
				{
					return false;
				}
			}
			return true;
		}

		internal bool IsWithinExplosion(Vector3 center, float radius)
		{
			Collider[] array = snakeColliders;
			foreach (Collider collider in array)
			{
				if (collider != null && collider.enabled && (collider.ClosestPoint(center) - center).sqrMagnitude <= radius * radius)
				{
					return true;
				}
			}
			return (base.transform.position - center).sqrMagnitude <= radius * radius;
		}

		private static float HorizontalDistanceSq(Vector3 a, Vector3 b)
		{
			Vector3 vector = a - b;
			vector.y = 0f;
			return vector.sqrMagnitude;
		}

		private static float ResolveSeed01(int seed, uint salt)
		{
			int num = seed ^ (int)salt;
			uint num2 = ((uint)num ^ ((uint)num >> 16)) * 2146121005;
			int num3 = (int)(num2 ^ (num2 >> 15)) * -2073254261;
			return (float)(((uint)num3 ^ ((uint)num3 >> 16)) & 0xFFFFFF) / 16777215f;
		}

		private void OnCollisionEnter(Collision collision)
		{
			if (!base.IsSpawned || !base.IsServer || (!networkActive.Value && !serverHasAwoken) || networkDead.Value || collision == null || collision.collider == null)
			{
				return;
			}
			Vector3 point = ((collision.contactCount > 0) ? collision.GetContact(0).point : collision.collider.bounds.center);
			MonoBehaviour[] componentsInParent = collision.collider.GetComponentsInParent<MonoBehaviour>(includeInactive: true);
			for (int i = 0; i < componentsInParent.Length; i++)
			{
				if (componentsInParent[i] is IThrownDamageSource thrownDamageSource && thrownDamageSource.TryCreateThrownDamageHitServer(collision.relativeVelocity.magnitude, point, out var hit))
				{
					TryApplyThrownDamageServer(in hit);
					break;
				}
			}
		}

		void IWindForceReceiver.ApplyWindServer(Vector3 velocityChange)
		{
			if (base.IsSpawned && base.IsServer && !networkDead.Value && !(body == null) && !body.isKinematic)
			{
				toolKnockbackUntil = Time.time + 0.2f;
				body.AddForce(velocityChange, ForceMode.VelocityChange);
				body.WakeUp();
			}
		}

		bool IAnimalToolTarget.ReceiveToolStrikeServer(HayTool tool, Vector3 point, Vector3 direction, Vector3 origin)
		{
			if (!base.IsSpawned || !base.IsServer || networkDead.Value || (!AnimalToolCombat.IsWeapon(tool) && tool != HayTool.Hands && tool != HayTool.Katana))
			{
				return false;
			}
			if (!networkActive.Value)
			{
				networkActive.Value = true;
			}
			else if (serverAttention.Retreating)
			{
				BeginPursuitServer();
			}
			networkHealth.Value = (byte)Mathf.Max(0, networkHealth.Value - AnimalToolCombat.Damage(tool));
			PlayWildlifeDamageVfxRpc(point, networkHealth.Value == 0);
			if (networkHealth.Value == 0)
			{
				EnterDeadStateServer();
			}
			toolKnockbackUntil = Time.time + 0.5f;
			if (body != null && !body.isKinematic)
			{
				body.AddForce(AnimalToolCombat.Impulse(tool, direction), ForceMode.VelocityChange);
				body.WakeUp();
			}
			return true;
		}

		public bool TryApplyThrownDamageServer(in ThrownDamageHit hit)
		{
			if (!base.IsSpawned || !base.IsServer || !networkActive.Value || networkDead.Value || !hit.IsValid || hit.RelativeSpeed < minimumDamageImpactSpeed)
			{
				return false;
			}
			int instanceID = hit.Source.GetInstanceID();
			if (acceptedThrowSequenceBySource.TryGetValue(instanceID, out var value) && value == hit.ThrowSequence)
			{
				return false;
			}
			acceptedThrowSequenceBySource[instanceID] = hit.ThrowSequence;
			byte b = SnakeDamageRules.Apply(networkHealth.Value, hit.Kind);
			if (b == networkHealth.Value)
			{
				return false;
			}
			networkHealth.Value = b;
			PlayWildlifeDamageVfxRpc(hit.Point, b == 0);
			if (b > 0)
			{
				if (!networkActive.Value)
				{
					networkActive.Value = true;
				}
				else if (serverAttention.Retreating)
				{
					BeginPursuitServer();
				}
				return true;
			}
			EnterDeadStateServer();
			return true;
		}

		internal bool TryApplyExplosionDamageServer(Vector3 blastCenter)
		{
			if (!base.IsSpawned || !base.IsServer || networkDead.Value)
			{
				return false;
			}
			networkHealth.Value = 0;
			Vector3 impactPoint = Vector3.Lerp(base.transform.position, blastCenter, 0.18f) + Vector3.up * 0.1f;
			PlayWildlifeDamageVfxRpc(impactPoint, lethal: true);
			EnterDeadStateServer();
			return true;
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server, Delivery = RpcDelivery.Unreliable)]
		private void PlayWildlifeDamageVfxRpc(Vector3 impactPoint, bool lethal)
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
					InvokePermission = RpcInvokePermission.Server,
					Delivery = RpcDelivery.Unreliable
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(763049590u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in impactPoint);
				bufferWriter.WriteValueSafe(in lethal, default(FastBufferWriter.ForPrimitives));
				__endSendRpc(ref bufferWriter, 763049590u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				GameplayVfxRouter.PlayWildlifeDamage(base.transform, impactPoint, lethal);
			}
		}

		private void EnterDeadStateServer()
		{
			if (!networkDead.Value)
			{
				networkDeathStartedAt.Value = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
				networkDead.Value = true;
				SetTargetServer(null);
				ApplyReplicatedPhysicsState();
			}
		}

		private void HandleActiveChanged(bool previous, bool current)
		{
			if ((base.IsServer && !previous) & current)
			{
				BeginPursuitServer();
				serverLastProgressPosition = ((body != null) ? body.position : base.transform.position);
				serverNextProgressCheckTime = Time.time + stuckCheckSeconds;
				serverBlockedDuration = 0f;
				serverDetourUntil = 0f;
				serverDetourHeading = Vector3.zero;
				serverDetourSign = (((GetInstanceID() & 1) == 0) ? (-1f) : 1f);
				serverRouteSideLockedUntil = Time.time + routeSideHoldSeconds;
				serverSteeringHeading = Vector3.zero;
				serverNextSteeringRefreshTime = 0f;
			}
			ApplyReplicatedPhysicsState();
			if (!previous & current)
			{
				PlayAlertAudio();
			}
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
		private void PursuitHissRpc()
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
				FastBufferWriter bufferWriter = __beginSendRpc(31831807u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 31831807u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				PlayAlertAudio();
			}
		}

		private void PlayAlertAudio()
		{
			GameplayEventSfx.PlayAttached(GameplaySfxEvent.SnakeAlert, base.transform);
		}

		private void HandleHealthChanged(byte previous, byte current)
		{
			if (current < previous)
			{
				(GetComponent<HitFlash>() ?? base.gameObject.AddComponent<HitFlash>()).Play();
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.SnakeDamage, base.transform, (current == 0) ? 0.9f : 1f, (current == 0) ? 1f : 0.82f);
			}
		}

		private void HandleAttackSequenceChanged(ushort previous, ushort current)
		{
			if (current != previous && !networkDead.Value)
			{
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.SnakeAttack, base.transform);
			}
		}

		private void HandleDeadChanged(bool previous, bool current)
		{
			if (!(!current | previous))
			{
				EnsureCorpseCollisionState();
				ApplyReplicatedPhysicsState();
				presentation?.ApplyStateImmediate(networkActive.Value, dead: true);
			}
		}

		private void ApplyReplicatedPhysicsState()
		{
			bool flag = networkActive.Value && !networkDead.Value;
			for (int i = 0; i < snakeColliders.Length; i++)
			{
				Collider collider = snakeColliders[i];
				if (collider != null)
				{
					collider.isTrigger = !flag;
				}
			}
			if (base.IsServer && !(body == null))
			{
				if (flag)
				{
					body.isKinematic = false;
					body.useGravity = true;
					if (!serverFollowHaySurface) serverDirector?.LetSnakeFallThroughHay(body);
					body.constraints = (RigidbodyConstraints)80;
					body.angularVelocity = Vector3.zero;
					body.WakeUp();
				}
				else if (networkDead.Value)
				{
					EnsureCorpseCollisionState();
				}
				else
				{
					body.linearVelocity = Vector3.zero;
					body.angularVelocity = Vector3.zero;
					body.useGravity = false;
					body.isKinematic = true;
				}
			}
		}

		private void EnsureCorpseCollisionState()
		{
			if (!corpseCollisionApplied)
			{
				corpseCollisionApplied = true;
				WildlifeCorpseCollisionPolicy.Enter(body, base.transform, snakeColliders, ref serverCorpseSettleState);
			}
		}

		bool IThrownDamageReceiver.TryApplyThrownDamageServer(in ThrownDamageHit hit)
		{
			return TryApplyThrownDamageServer(in hit);
		}

		protected override void __initializeVariables()
		{
			if (networkActive == null)
			{
				throw new Exception("SnakeAgent.networkActive cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkActive.Initialize(this);
			__nameNetworkVariable(networkActive, "networkActive");
			NetworkVariableFields.Add(networkActive);
			if (networkHealth == null)
			{
				throw new Exception("SnakeAgent.networkHealth cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkHealth.Initialize(this);
			__nameNetworkVariable(networkHealth, "networkHealth");
			NetworkVariableFields.Add(networkHealth);
			if (networkDead == null)
			{
				throw new Exception("SnakeAgent.networkDead cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkDead.Initialize(this);
			__nameNetworkVariable(networkDead, "networkDead");
			NetworkVariableFields.Add(networkDead);
			if (networkDeathStartedAt == null)
			{
				throw new Exception("SnakeAgent.networkDeathStartedAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkDeathStartedAt.Initialize(this);
			__nameNetworkVariable(networkDeathStartedAt, "networkDeathStartedAt");
			NetworkVariableFields.Add(networkDeathStartedAt);
			if (networkAttackSequence == null)
			{
				throw new Exception("SnakeAgent.networkAttackSequence cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkAttackSequence.Initialize(this);
			__nameNetworkVariable(networkAttackSequence, "networkAttackSequence");
			NetworkVariableFields.Add(networkAttackSequence);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(763049590u, __rpc_handler_763049590, "PlayWildlifeDamageVfxRpc", RpcInvokePermission.Server);
			__registerRpc(31831807u, __rpc_handler_31831807, "PursuitHissRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_763049590(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
				((SnakeAgent)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((SnakeAgent)target).PlayWildlifeDamageVfxRpc(value, value2);
				((SnakeAgent)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_31831807(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((SnakeAgent)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((SnakeAgent)target).PursuitHissRpc();
				((SnakeAgent)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "SnakeAgent";
		}
	}
}
