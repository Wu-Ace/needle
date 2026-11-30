using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(Rigidbody))]
	public sealed class DogNpcItem : NetworkBehaviour, IThrownDamageReceiver, ILivingExplosionReceiver, IAnimalToolTarget
	{
		private enum FetchPhase : byte
		{
			Rest = 0,
			Seek = 1,
			Grab = 2,
			Carry = 3,
			Deliver = 4
		}

		private enum NavResult : byte
		{
			Moving = 0,
			Arrived = 1,
			Failed = 2
		}

		private const int PathBudgetPerStep = 260;

		private static int pathBudgetFrame = -1;

		private static int pathBudgetLeft;

		private static readonly Dictionary<ulong, DogNpcItem> Claims = new Dictionary<ulong, DogNpcItem>();

		private static float farmVoiceReadyAt;

		private FetchPhase phase;

		private DogFetchTarget target;

		private HayInventoryWorldItem targetLocker;

		private Vector3 targetSeenAt;

		private float phaseStartedAt;

		private float nextScanAt;

		private HandheldItem carried;

		private DogFetchKind carriedKind;

		private uint carriedIdentity;

		private readonly List<Collider> carriedColliders = new List<Collider>(8);

		private readonly List<bool> carriedTriggerStates = new List<bool>(8);

		private DogFetchTarget delivered;

		private float deliveredAt = float.NegativeInfinity;

		private readonly Dictionary<string, float> unreachableUntil = new Dictionary<string, float>();

		private readonly DogGridPath planner = new DogGridPath();

		private readonly List<Vector3> waypoints = new List<Vector3>(32);

		private Func<Vector2, float> plannerGround;

		private readonly Collider[] cellHits = new Collider[24];

		private Vector3 navGoal;

		private int waypointIndex;

		private int replans;

		private bool navPlanning;

		private bool navHasPath;

		private float blockedSince = float.NegativeInfinity;

		private float progressCheckAt;

		private float bestGoalDistance;

		private Vector3 wanderGoal;

		private float pauseUntil;

		private float leaveAt;

		private float leaveBy;

		private float lastLuredAt = float.NegativeInfinity;

		private float nextSniffAt;

		private bool leaving;

		private bool backingOff;

		private Vector3 exitPoint;

		private float followRetryPathAt;

		private DogMotionRig motionRig;

		private DogHeartBurst hearts;

		private float localVoiceUntil;

		internal const ulong NoClient = ulong.MaxValue;

		internal const ulong NoObject = ulong.MaxValue;

		private static readonly List<DogNpcItem> SpawnedDogs = new List<DogNpcItem>(4);

		private static readonly RaycastHit[] AimHits = new RaycastHit[24];

		private const int MaximumGroundHits = 12;

		private const int MaximumObstacleHits = 16;

		private const float GravityAcceleration = 22f;

		private const float MaximumStepDown = 1.2f;

		private const float GroundSnapBelow = 0.3f;

		internal const float WalkSpeed = 1.35f;

		internal const float TrotSpeed = 3.3f;

		internal const float RunSpeed = 5.4f;

		private const float Acceleration = 7f;

		private const float Braking = 12f;

		private const float TurnDegreesPerSecond = 300f;

		[Header("References (authored by DogNpcAuthoring)")]
		[SerializeField]
		private Rigidbody body;

		[SerializeField]
		private Transform visualRoot;

		[SerializeField]
		private Transform modelRoot;

		[SerializeField]
		private BoxCollider bodyCollider;

		[Header("Anatomy (root space)")]
		[SerializeField]
		private Vector3 mouthLocal = new Vector3(0f, 0.7f, 0.6f);

		[SerializeField]
		private Vector3 groundMouthLocal = new Vector3(0f, 0.14f, 0.56f);

		[Header("Ground")]
		[SerializeField]
		[Min(0.05f)]
		private float stepHeight = 0.32f;

		[SerializeField]
		[Range(0.3f, 0.99f)]
		private float minimumWalkableNormalY = 0.6f;

		private readonly NetworkVariable<bool> networkTamed = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<byte> networkActivity = new NetworkVariable<byte>(0);

		private readonly NetworkVariable<ulong> networkCarried = new NetworkVariable<ulong>(ulong.MaxValue);

		private readonly NetworkVariable<double> networkHappyUntil = new NetworkVariable<double>(-1.0);

		private readonly NetworkVariable<double> networkGrabStartedAt = new NetworkVariable<double>(-1.0);

		private readonly NetworkVariable<int> networkFetched = new NetworkVariable<int>(0);

		private readonly NetworkVariable<ulong> networkFollowing = new NetworkVariable<ulong>(ulong.MaxValue);

		private readonly RaycastHit[] groundHits = new RaycastHit[12];

		private readonly RaycastHit[] obstacleHits = new RaycastHit[16];

		private Collider[] ownColliders = Array.Empty<Collider>();

		private bool prepared;

		private bool preparedTamed;

		private bool preparedFromSave;

		private Vector3 preparedHome;

		private int preparedSeed;

		private int preparedFetched;

		private string preparedTamerId = string.Empty;

		private bool serverPrimed;

		private System.Random serverRandom;

		private Vector3 homePosition;

		private WildlifePlayArea playArea;

		private float serverYaw;

		private float serverSpeed;

		private float serverVerticalSpeed;

		private float avoidYaw;

		private float avoidUntil = float.NegativeInfinity;

		private float diversionSign = 1f;

		private string tamerId = string.Empty;

		private ulong tamerClientId = ulong.MaxValue;

		private float nextTamerLookupAt;

		private float dodgeUntil = float.NegativeInfinity;

		private float dodgeYaw;

		private float fleeUntil = float.NegativeInfinity;

		private Vector3 fleeFrom;

		private float nextYelpAt;

		private float nextBarkAt;

		private float nextNoticeBarkAt;

		private float nextWhineAt;

		private float nextPantAt;

		private float pantDueAt = float.PositiveInfinity;

		private float runSeconds;

		private readonly Dictionary<int, uint> acceptedThrowSequenceBySource = new Dictionary<int, uint>(8);

		private float ownerRequestPendingUntil;

		private Vector3 MouthWorld => base.transform.TransformPoint(mouthLocal);

		private Quaternion MouthRotation => base.transform.rotation * Quaternion.Euler(0f, 90f, 0f);

		private double ServerNow
		{
			get
			{
				if (!(base.NetworkManager != null))
				{
					return Time.unscaledTimeAsDouble;
				}
				return base.NetworkManager.ServerTime.Time;
			}
		}

		internal ulong FollowingClient
		{
			get
			{
				if (!base.IsSpawned)
				{
					return ulong.MaxValue;
				}
				return networkFollowing.Value;
			}
		}

		internal bool IsCollarShownLocal
		{
			get
			{
				if (motionRig != null)
				{
					return motionRig.CollarShown;
				}
				return false;
			}
		}

		internal bool HeartsAliveLocal
		{
			get
			{
				if (hearts != null)
				{
					return hearts.IsAlive;
				}
				return false;
			}
		}

		internal int HeartsInAirLocal
		{
			get
			{
				if (hearts == null)
				{
					return 0;
				}
				return hearts.Count;
			}
		}

		public bool IsTamed
		{
			get
			{
				if (base.IsSpawned)
				{
					return networkTamed.Value;
				}
				return false;
			}
		}

		internal DogActivity Activity
		{
			get
			{
				if (!base.IsSpawned)
				{
					return DogActivity.Idle;
				}
				return (DogActivity)networkActivity.Value;
			}
		}

		internal int FetchedCount
		{
			get
			{
				if (!base.IsSpawned)
				{
					return 0;
				}
				return networkFetched.Value;
			}
		}

		internal bool IsCarrying
		{
			get
			{
				if (base.IsSpawned)
				{
					return networkCarried.Value != ulong.MaxValue;
				}
				return false;
			}
		}

		internal bool IsWaitingForLocker
		{
			get
			{
				if (IsTamed)
				{
					return Activity == DogActivity.WaitForLocker;
				}
				return false;
			}
		}

		bool ILivingExplosionReceiver.IsAliveForExplosion => base.IsSpawned;

		bool IAnimalToolTarget.CanReceiveToolStrike => base.IsSpawned;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetClaims()
		{
			Claims.Clear();
			pathBudgetFrame = -1;
			farmVoiceReadyAt = 0f;
		}

		internal static bool IsCarried(HandheldItem item)
		{
			if (item != null && item.IsSpawned && Claims.TryGetValue(item.NetworkObjectId, out var value) && value != null)
			{
				return value.carried == item;
			}
			return false;
		}

		internal static bool IsClaimedByOther(HandheldItem item, DogNpcItem dog)
		{
			if (item != null && item.IsSpawned && Claims.TryGetValue(item.NetworkObjectId, out var value) && value != null && value != dog)
			{
				return value.IsSpawned;
			}
			return false;
		}

		internal bool IsUnreachableServer(string key)
		{
			if (unreachableUntil.TryGetValue(key, out var value))
			{
				return Time.unscaledTime < value;
			}
			return false;
		}

		private void BeginBehaviourServer(float now)
		{
			plannerGround = SampleCellGround;
			phase = FetchPhase.Rest;
			nextScanAt = now + 1f + (float)serverRandom.NextDouble();
			leaveAt = now + DogPopulationPolicy.StaySeconds(serverRandom.NextDouble());
			wanderGoal = base.transform.position;
			pauseUntil = now + 1f;
			nextWhineAt = now + 10f;
		}

		private void EndBehaviourServer()
		{
			ClearTargetServer();
			planner.Cancel();
		}

		private void ResetBehaviourServer()
		{
			ClearTargetServer();
			phase = FetchPhase.Rest;
			ClearNavigation();
			leaving = false;
		}

		private void OnTamedServer()
		{
			leaving = false;
			backingOff = false;
			ResetBehaviourServer();
			nextScanAt = Time.unscaledTime + 1.5f;
		}

		private void FixedUpdate()
		{
			if (!base.IsSpawned || !base.IsServer || !serverPrimed || body == null)
			{
				return;
			}
			float fixedDeltaTime = Time.fixedDeltaTime;
			float unscaledTime = Time.unscaledTime;
			if (Time.frameCount != pathBudgetFrame)
			{
				pathBudgetFrame = Time.frameCount;
				pathBudgetLeft = 260;
			}
			if (unscaledTime < dodgeUntil)
			{
				MoveServer(dodgeYaw, 5.4f, fixedDeltaTime, steerAroundObstacles: false);
				FollowCarriedServer();
				return;
			}
			if (networkActivity.Value == 11)
			{
				SetActivityServer(DogActivity.Idle);
			}
			if (TryResolveTornadoFleeYawServer(out var yaw))
			{
				MoveServer(yaw, 5.4f, fixedDeltaTime, steerAroundObstacles: true);
				SetActivityServer(DogActivity.Flee);
				FollowCarriedServer();
				return;
			}
			if (networkTamed.Value)
			{
				TickTamedServer(fixedDeltaTime, unscaledTime);
			}
			else
			{
				TickWildServer(fixedDeltaTime, unscaledTime);
			}
			FollowCarriedServer();
			TickVoiceServer(fixedDeltaTime, unscaledTime);
		}

		private bool TryVoiceServer(byte kind, float now, float dogReadyAt = float.NegativeInfinity)
		{
			if (!DogVoicePolicy.MayVoice(now, dogReadyAt, farmVoiceReadyAt))
			{
				return false;
			}
			farmVoiceReadyAt = now + 6f;
			PlayDogVoiceRpc(kind, (byte)serverRandom.Next(0, DogAudio.VariantCount(kind)));
			return true;
		}

		private void NoticeBarkServer(float now)
		{
			if (TryVoiceServer(0, now, nextNoticeBarkAt))
			{
				nextNoticeBarkAt = now + 9f;
			}
		}

		private void TickVoiceServer(float dt, float now)
		{
			bool value = networkTamed.Value;
			if (!DogVoicePolicy.IsWaiting(value, (DogActivity)networkActivity.Value, serverSpeed))
			{
				nextWhineAt = Mathf.Max(nextWhineAt, now + 10f);
			}
			else if (now >= nextWhineAt && TryVoiceServer(3, now))
			{
				nextWhineAt = now + DogVoicePolicy.NextWhineDelay(serverRandom.NextDouble());
			}
			if (!value)
			{
				return;
			}
			if (serverSpeed >= 4.2f)
			{
				runSeconds += dt;
			}
			else if (serverSpeed < 0.3f)
			{
				if (runSeconds >= 3f)
				{
					pantDueAt = Mathf.Min(pantDueAt, now + 0.4f);
				}
				runSeconds = 0f;
			}
			if (!(now < pantDueAt))
			{
				pantDueAt = float.PositiveInfinity;
				if (TryVoiceServer(4, now, nextPantAt))
				{
					nextPantAt = now + 40f;
					BeginHappyServer(2.2f, bark: false);
				}
			}
		}

		private void TickWildServer(float dt, float now)
		{
			if (now < fleeUntil)
			{
				Vector3 direction = PigNpcNavigationPolicy.ResolveFleeHeading(body.position, fleeFrom, base.transform.forward, 0f);
				MoveServer((now < avoidUntil) ? avoidYaw : YawOf(direction, serverYaw), 3.3f, dt, steerAroundObstacles: true);
				SetActivityServer(DogActivity.Flee);
				return;
			}
			if (BoneFindItem.TryFindLure(body.position, 16f, out var point))
			{
				if (now - lastLuredAt > 3f)
				{
					NoticeBarkServer(now);
				}
				lastLuredAt = now;
				leaving = false;
				backingOff = false;
				Vector3 direction2 = Vector3.ProjectOnPlane(point - body.position, Vector3.up);
				float num = YawOf(direction2, serverYaw);
				if (direction2.magnitude <= 1.6f)
				{
					MoveServer(num, 0f, dt, steerAroundObstacles: false);
					SetActivityServer(DogActivity.Curious);
				}
				else
				{
					MoveServer((now < avoidUntil) ? avoidYaw : num, (direction2.magnitude > 6f) ? 3.3f : 1.35f, dt, steerAroundObstacles: true);
					SetActivityServer(DogActivity.Curious);
				}
				return;
			}
			if (!leaving && DogPopulationPolicy.ShouldLeave(now, leaveAt, lastLuredAt))
			{
				leaving = true;
				exitPoint = ResolveExitPoint();
				leaveBy = now + DogPopulationPolicy.LeaveSeconds(Vector3.ProjectOnPlane(exitPoint - body.position, Vector3.up).magnitude, 3.3f);
			}
			if (leaving)
			{
				Vector3 direction3 = Vector3.ProjectOnPlane(exitPoint - body.position, Vector3.up);
				if (direction3.magnitude < 2f || now >= leaveBy)
				{
					DogPopulationRuntime.DespawnWildServer(this);
					return;
				}
				MoveServer((now < avoidUntil) ? avoidYaw : YawOf(direction3, serverYaw), 3.3f, dt, steerAroundObstacles: true);
				SetActivityServer(DogActivity.Leave);
				return;
			}
			float nearestPlayerDistance = NearestPlayerDistance(out var position);
			bool flag = backingOff;
			backingOff = DogTamingPolicy.ShouldBackOff(nearestPlayerDistance, lured: false, backingOff);
			if (backingOff)
			{
				if (!flag)
				{
					NoticeBarkServer(now);
				}
				Vector3 direction4 = PigNpcNavigationPolicy.ResolveFleeHeading(body.position, position, base.transform.forward, 0f);
				MoveServer((now < avoidUntil) ? avoidYaw : YawOf(direction4, serverYaw), 2.64f, dt, steerAroundObstacles: true);
				SetActivityServer(DogActivity.Wary);
				pauseUntil = now + 1.5f;
			}
			else
			{
				TickWanderServer(dt, now, wild: true);
			}
		}

		private void TickWanderServer(float dt, float now, bool wild)
		{
			if (now < pauseUntil)
			{
				MoveServer(serverYaw, 0f, dt, steerAroundObstacles: false);
				if (networkActivity.Value != 4)
				{
					SetActivityServer(DogActivity.Idle);
				}
				return;
			}
			Vector3 direction = Vector3.ProjectOnPlane(wanderGoal - body.position, Vector3.up);
			if (direction.sqrMagnitude < 1f)
			{
				double num = serverRandom.NextDouble();
				pauseUntil = now + Mathf.Lerp(2f, 7f, (float)serverRandom.NextDouble());
				SetActivityServer((num < 0.35) ? DogActivity.Sit : DogActivity.Idle);
				wanderGoal = ChooseWanderGoal(wild);
				MoveServer(serverYaw, 0f, dt, steerAroundObstacles: false);
				return;
			}
			if (MoveServer((now < avoidUntil) ? avoidYaw : YawOf(direction, serverYaw), 1.35f, dt, steerAroundObstacles: true))
			{
				if (!float.IsFinite(blockedSince))
				{
					blockedSince = now;
				}
				else if (now - blockedSince > 3f)
				{
					blockedSince = float.NegativeInfinity;
					wanderGoal = ChooseWanderGoal(wild);
				}
			}
			else
			{
				blockedSince = float.NegativeInfinity;
			}
			SetActivityServer(DogActivity.Wander);
		}

		private Vector3 ChooseWanderGoal(bool wild)
		{
			Vector3 vector = ((body != null) ? body.position : base.transform.position);
			if (playArea == null || !playArea.HasFence)
			{
				return vector + Quaternion.Euler(0f, (float)serverRandom.NextDouble() * 360f, 0f) * Vector3.forward * 6f;
			}
			if (!wild)
			{
				return playArea.Clamp(homePosition + Quaternion.Euler(0f, (float)serverRandom.NextDouble() * 360f, 0f) * Vector3.forward * 4f, 3f);
			}
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			for (int i = 0; i < 6; i++)
			{
				float num = Mathf.Lerp(2f, 8f, (float)serverRandom.NextDouble());
				Vector3 vector2 = homePosition + Quaternion.Euler(0f, (float)serverRandom.NextDouble() * 360f, 0f) * Vector3.forward * num;
				if (!playArea.Contains(vector2, 3f) || NearestPlayerDistance(vector2, out var position) < 10f)
				{
					continue;
				}
				if (activeServerDirector != null)
				{
					float num2 = activeServerDirector.DomeRadius + 12f;
					position = Vector3.ProjectOnPlane(vector2 - activeServerDirector.DomeCenterWorld, Vector3.up);
					if (position.sqrMagnitude < num2 * num2)
					{
						continue;
					}
				}
				vector2.y = vector.y;
				return vector2;
			}
			return vector;
		}

		private Vector3 ResolveExitPoint()
		{
			Vector3 position = body.position;
			if (playArea == null || !playArea.HasFence)
			{
				return position + base.transform.forward * 10f;
			}
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			Vector3 vector = Vector3.ProjectOnPlane(position - ((activeServerDirector != null) ? activeServerDirector.DomeCenterWorld : playArea.Center), Vector3.up);
			if (vector.sqrMagnitude < 0.01f)
			{
				vector = Vector3.ProjectOnPlane(position - playArea.Center, Vector3.up);
			}
			Vector3 result = playArea.PointNearBoundary(Mathf.Atan2(vector.x, vector.z), 1.6f);
			result.y = position.y;
			return result;
		}

		private float NearestPlayerDistance(out Vector3 position)
		{
			return NearestPlayerDistance(body.position, out position);
		}

		private float NearestPlayerDistance(Vector3 from, out Vector3 position)
		{
			position = default;
			float num = float.PositiveInfinity;
			if (base.NetworkManager == null)
			{
				return num;
			}
			foreach (NetworkClient connectedClients in base.NetworkManager.ConnectedClientsList)
			{
				if (!(connectedClients?.PlayerObject == null) && connectedClients.PlayerObject.TryGetComponent<PhysicsPlayerController>(out var component) && !component.IsDeveloperSpectator && !component.IsCollapsed)
				{
					float magnitude = Vector3.ProjectOnPlane(component.transform.position - from, Vector3.up).magnitude;
					if (!(magnitude >= num))
					{
						num = magnitude;
						position = component.transform.position;
					}
				}
			}
			return num;
		}

		private bool TryResolveTornadoFleeYawServer(out float yaw)
		{
			yaw = serverYaw;
			TornadoAgent activeServerTornado = TornadoAgent.ActiveServerTornado;
			if (activeServerTornado == null || !activeServerTornado.isActiveAndEnabled || !activeServerTornado.IsSpawned)
			{
				return false;
			}
			if (!PigNpcNavigationPolicy.ShouldFleeTornado(Vector3.ProjectOnPlane(body.position - activeServerTornado.transform.position, Vector3.up).magnitude, activeServerTornado.InfluenceRadius, alreadyFleeing: false))
			{
				return false;
			}
			yaw = ((Time.unscaledTime < avoidUntil) ? avoidYaw : YawOf(PigNpcNavigationPolicy.ResolveFleeHeading(body.position, activeServerTornado.transform.position, base.transform.forward, 0f), serverYaw));
			return true;
		}

		private void TickTamedServer(float dt, float now)
		{
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			if (activeServerDirector == null || !activeServerDirector.DogsAllowedServer)
			{
				ReleaseCarriedServer(Vector3.zero, intoLocker: false);
				MoveServer(serverYaw, 0f, dt, steerAroundObstacles: false);
				SetActivityServer(DogActivity.Sit);
			}
			else
			{
				if (networkFollowing.Value != ulong.MaxValue && TickFollowServer(dt, now))
				{
					return;
				}
				switch (phase)
				{
				case FetchPhase.Seek:
					TickSeekServer(activeServerDirector, dt, now);
					return;
				case FetchPhase.Grab:
					TickGrabServer(activeServerDirector, dt, now);
					return;
				case FetchPhase.Carry:
					TickCarryServer(activeServerDirector, dt, now);
					return;
				case FetchPhase.Deliver:
					TickDeliverServer(activeServerDirector, dt, now);
					return;
				}
				if (now >= nextScanAt)
				{
					nextScanAt = now + 1.25f * Mathf.Lerp(0.85f, 1.15f, (float)serverRandom.NextDouble());
					if (activeServerDirector.TryChooseDogFetchServer(this, out var next, out var locker))
					{
						BeginSeekServer(next, locker, now);
						return;
					}
				}
				TickRestServer(activeServerDirector, dt, now);
			}
		}

		private void TickRestServer(HaystackDirector director, float dt, float now)
		{
			PhysicsPlayerController tamer;
			if (director.TryGetNearestLootLockerServer(body.position, out var locker))
			{
				Vector3 vector = (homePosition = locker.transform.TransformPoint(new Vector3(1.5f, 0f, 1.3f)));
				if (Vector3.ProjectOnPlane(vector - body.position, Vector3.up).magnitude > 2.2f)
				{
					NavResult num = NavigateServer(vector, 2.64f, 1.2f, dt, now);
					SetActivityServer(DogActivity.Follow);
					if (num == NavResult.Failed)
					{
						homePosition = body.position;
					}
				}
				else
				{
					ClearNavigation();
					MoveServer(YawOf(locker.transform.position - body.position, serverYaw), 0f, dt, steerAroundObstacles: false);
					SetActivityServer((networkHappyUntil.Value > ServerNow) ? DogActivity.Happy : DogActivity.Sit);
				}
			}
			else if (TryResolveTamer(now, out tamer))
			{
				Vector3 direction = Vector3.ProjectOnPlane(tamer.transform.position - body.position, Vector3.up);
				float magnitude = direction.magnitude;
				if (magnitude > 3.2f)
				{
					Vector3 goal = tamer.transform.position - direction.normalized * 2f;
					NavigateServer(goal, (magnitude > 9f) ? 5.4f : 3.3f, 1f, dt, now);
					SetActivityServer(DogActivity.WaitForLocker);
				}
				else
				{
					ClearNavigation();
					MoveServer(YawOf(direction, serverYaw), 0f, dt, steerAroundObstacles: false);
					SetActivityServer(DogActivity.WaitForLocker);
				}
			}
			else
			{
				ClearNavigation();
				TickWanderServer(dt, now, wild: false);
				byte value = networkActivity.Value;
				if (value == 1 || value == 0 || value == 4)
				{
					SetActivityServer(DogActivity.WaitForLocker);
				}
			}
		}

		private bool TryResolveTamer(float now, out PhysicsPlayerController tamer)
		{
			tamer = null;
			if (now >= nextTamerLookupAt)
			{
				nextTamerLookupAt = now + 2f;
				tamerClientId = ulong.MaxValue;
				if (!string.IsNullOrEmpty(tamerId) && base.NetworkManager != null)
				{
					foreach (ulong connectedClientsId in base.NetworkManager.ConnectedClientsIds)
					{
						if (NeedlePlayerIdentity.Resolve(base.NetworkManager, connectedClientsId) == tamerId)
						{
							tamerClientId = connectedClientsId;
							break;
						}
					}
				}
			}
			if (TryResolvePlayer(tamerClientId, out tamer))
			{
				return !tamer.IsDeveloperSpectator;
			}
			return false;
		}

		private void BeginSeekServer(DogFetchTarget next, HayInventoryWorldItem locker, float now)
		{
			ClearTargetServer();
			target = next;
			targetLocker = locker;
			targetSeenAt = next.Item.transform.position;
			Claims[next.Item.NetworkObjectId] = this;
			phase = FetchPhase.Seek;
			phaseStartedAt = now;
			ClearNavigation();
			SetActivityServer(DogActivity.Seek);
		}

		private void TickSeekServer(HaystackDirector director, float dt, float now)
		{
			if (!target.IsValid || !director.IsDogTargetLooseServer(in target) || IsClaimedByOther(target.Item, this))
			{
				GiveUpServer(unreachable: false, now);
				return;
			}
			Vector3 position = target.Item.transform.position;
			if ((position - targetSeenAt).sqrMagnitude > 2.25f)
			{
				targetSeenAt = position;
				ClearNavigation();
			}
			Vector3 vector = base.transform.TransformPoint(groundMouthLocal);
			if (Vector3.ProjectOnPlane(position - vector, Vector3.up).magnitude <= 0.55f)
			{
				phase = FetchPhase.Grab;
				phaseStartedAt = now;
				networkGrabStartedAt.Value = ServerNow;
				SetActivityServer(DogActivity.Grab);
				ClearNavigation();
				return;
			}
			Vector3 goal = position - Vector3.ProjectOnPlane(position - body.position, Vector3.up).normalized * (groundMouthLocal.z * 0.9f);
			switch (NavigateServer(goal, 3.3f, 0.35f, dt, now))
			{
			case NavResult.Failed:
				GiveUpServer(unreachable: true, now);
				return;
			case NavResult.Arrived:
				MoveServer(YawOf(position - body.position, serverYaw), 0.81000006f, dt, steerAroundObstacles: false);
				if (now - phaseStartedAt > 25f)
				{
					GiveUpServer(unreachable: true, now);
				}
				break;
			}
			SetActivityServer(DogActivity.Seek);
		}

		private void TickGrabServer(HaystackDirector director, float dt, float now)
		{
			MoveServer(YawOf(target.IsValid ? (target.Item.transform.position - body.position) : base.transform.forward, serverYaw), 0f, dt, steerAroundObstacles: false);
			if (!(now - phaseStartedAt < 0.45f))
			{
				if (!target.IsValid || !director.IsDogTargetLooseServer(in target) || !TryPickUpServer(in target))
				{
					networkGrabStartedAt.Value = -1.0;
					GiveUpServer(unreachable: false, now);
					return;
				}
				networkGrabStartedAt.Value = -1.0;
				phase = FetchPhase.Carry;
				phaseStartedAt = now;
				ClearNavigation();
				SetActivityServer(DogActivity.Carry);
			}
		}

		private void TickCarryServer(HaystackDirector director, float dt, float now)
		{
			if (carried == null || !carried.IsSpawned || carried.IsHeld || !StillInMouth())
			{
				AbandonCarriedServer();
				GiveUpServer(unreachable: false, now);
				return;
			}
			DogFetchTarget dogFetchTarget = new DogFetchTarget(carriedKind, carried, carriedIdentity);
			if (targetLocker == null || !director.DogLockerAcceptsServer(targetLocker, in dogFetchTarget))
			{
				if (!director.TryResolveDogLockerServer(in dogFetchTarget, out targetLocker))
				{
					ReleaseCarriedServer(Vector3.zero, intoLocker: false);
					GiveUpServer(unreachable: false, now);
					return;
				}
				ClearNavigation();
			}
			Vector3 goal = ResolveLockerApproach(targetLocker);
			NavResult navResult = NavigateServer(goal, 3.3f, 0.4f, dt, now);
			if (navResult == NavResult.Failed)
			{
				ReleaseCarriedServer(Vector3.zero, intoLocker: false);
				unreachableUntil[dogFetchTarget.Key] = now + 90f;
				GiveUpServer(unreachable: false, now);
				return;
			}
			SetActivityServer(DogActivity.Carry);
			if (navResult == NavResult.Arrived)
			{
				MoveServer(targetLocker.transform.eulerAngles.y, 0f, dt, steerAroundObstacles: false);
				if (!(Mathf.Abs(Mathf.DeltaAngle(serverYaw, targetLocker.transform.eulerAngles.y)) > 25f))
				{
					delivered = dogFetchTarget;
					Vector3 intakePoint = targetLocker.transform.TransformPoint(new Vector3(0f, 0.95f, -0.95f));
					ReleaseCarriedServer(targetLocker.transform.forward * 0.8f + Vector3.down * 0.4f, intoLocker: true, intakePoint);
					deliveredAt = now;
					phase = FetchPhase.Deliver;
					phaseStartedAt = now;
					SetActivityServer(DogActivity.Deliver);
				}
			}
		}

		private void TickDeliverServer(HaystackDirector director, float dt, float now)
		{
			MoveServer(serverYaw, 0f, dt, steerAroundObstacles: false);
			bool flag = director.DogDeliveryStoredServer(in delivered);
			if (!flag && now - deliveredAt < 1.6f)
			{
				return;
			}
			if (flag)
			{
				networkFetched.Value += 1;
				director.RecordContractDogFetchServer();
				BeginHappyServer(1.6f, bark: false);
				switch (DogVoicePolicy.DeliveryVoice(serverRandom.NextDouble()))
				{
				case 1:
					TryVoiceServer(1, now);
					break;
				case 2:
					pantDueAt = Mathf.Min(pantDueAt, now + 1.7f);
					break;
				}
			}
			else
			{
				director.RecordDogDeclinedServer(in delivered);
			}
			delivered = default;
			if (targetLocker != null)
			{
				homePosition = targetLocker.transform.TransformPoint(new Vector3(1.5f, 0f, 1.3f));
			}
			phase = FetchPhase.Rest;
			ClearTargetServer();
			nextScanAt = now + 0.4f;
			SetActivityServer(DogActivity.Idle);
		}

		private Vector3 ResolveLockerApproach(HayInventoryWorldItem locker)
		{
			Transform transform = locker.transform;
			Vector3 vector = transform.TransformPoint(new Vector3(0f, 0f, 0f - (LootLockerPolicy.Size.z * 0.5f + 0.82f)));
			if (IsCellOpen(vector))
			{
				return vector;
			}
			for (int i = -1; i <= 1; i += 2)
			{
				Vector3 vector2 = transform.TransformPoint(new Vector3((float)i * 1.25f, 0f, 0f - (LootLockerPolicy.Size.z * 0.5f + 0.55f)));
				if (IsCellOpen(vector2))
				{
					return vector2;
				}
			}
			return vector;
		}

		private void GiveUpServer(bool unreachable, float now)
		{
			if (unreachable && target.Kind != DogFetchKind.None)
			{
				unreachableUntil[target.Key] = now + 90f;
			}
			if (carried != null)
			{
				ReleaseCarriedServer(Vector3.zero, intoLocker: false);
			}
			ClearTargetServer();
			phase = FetchPhase.Rest;
			ClearNavigation();
			nextScanAt = now + 1f;
			networkGrabStartedAt.Value = -1.0;
			SetActivityServer(DogActivity.Idle);
			if (unreachableUntil.Count <= 64)
			{
				return;
			}
			List<string> list = new List<string>();
			foreach (KeyValuePair<string, float> item in unreachableUntil)
			{
				if (item.Value <= now)
				{
					list.Add(item.Key);
				}
			}
			foreach (string item2 in list)
			{
				unreachableUntil.Remove(item2);
			}
		}

		private void ClearTargetServer()
		{
			if (target.Item != null && target.Item.NetworkObject != null && Claims.TryGetValue(target.Item.NetworkObjectId, out var value) && value == this && target.Item != carried)
			{
				Claims.Remove(target.Item.NetworkObjectId);
			}
			target = default;
			if (carried == null)
			{
				targetLocker = null;
			}
		}

		private bool StillInMouth()
		{
			if (carried != null)
			{
				return (carried.transform.position - MouthWorld).sqrMagnitude < 1.44f;
			}
			return false;
		}

		private bool TryPickUpServer(in DogFetchTarget item)
		{
			if (!item.IsValid || item.Item.IsHeld || carried != null)
			{
				return false;
			}
			carried = item.Item;
			carriedKind = item.Kind;
			carriedIdentity = item.Identity;
			Claims[carried.NetworkObjectId] = this;
			if (carried is HayPiecePickup hayPiecePickup)
			{
				hayPiecePickup.BeginDogCarryServer(this, MouthWorld, MouthRotation);
			}
			else
			{
				Rigidbody rigidbody = carried.Body;
				if (!rigidbody.isKinematic)
				{
					rigidbody.linearVelocity = Vector3.zero;
					rigidbody.angularVelocity = Vector3.zero;
				}
				rigidbody.isKinematic = true;
				rigidbody.useGravity = false;
				carriedColliders.Clear();
				carriedTriggerStates.Clear();
				Collider[] componentsInChildren = carried.GetComponentsInChildren<Collider>(includeInactive: true);
				foreach (Collider collider in componentsInChildren)
				{
					if (!(collider == null) && collider.enabled)
					{
						carriedColliders.Add(collider);
						carriedTriggerStates.Add(collider.isTrigger);
						collider.isTrigger = true;
					}
				}
			}
			networkCarried.Value = carried.NetworkObjectId;
			FollowCarriedServer();
			NetworkTransform component = carried.GetComponent<NetworkTransform>();
			if (component != null && component.IsSpawned)
			{
				component.Teleport(carried.transform.position, carried.transform.rotation, carried.transform.localScale);
			}
			return true;
		}

		private void FollowCarriedServer()
		{
			if (carried == null)
			{
				return;
			}
			if (!carried.IsSpawned)
			{
				AbandonCarriedServer();
			}
			else
			{
				if (carried.IsHeld)
				{
					return;
				}
				Vector3 mouthWorld = MouthWorld;
				Quaternion mouthRotation = MouthRotation;
				if (carried is HayPiecePickup hayPiecePickup)
				{
					hayPiecePickup.FollowDogServer(this, mouthWorld, mouthRotation);
					return;
				}
				Rigidbody rigidbody = carried.Body;
				if (rigidbody != null)
				{
					rigidbody.position = mouthWorld;
					rigidbody.rotation = mouthRotation;
				}
				carried.transform.SetPositionAndRotation(mouthWorld, mouthRotation);
			}
		}

		private void ReleaseCarriedServer(Vector3 velocity, bool intoLocker, Vector3 intakePoint = default(Vector3))
		{
			if (carried == null)
			{
				return;
			}
			HandheldItem handheldItem = carried;
			carried = null;
			networkCarried.Value = ulong.MaxValue;
			if (handheldItem.NetworkObject != null && Claims.TryGetValue(handheldItem.NetworkObjectId, out var value) && value == this)
			{
				Claims.Remove(handheldItem.NetworkObjectId);
			}
			if (!handheldItem.IsSpawned || handheldItem.IsHeld)
			{
				RestoreCarriedColliders();
				return;
			}
			Vector3 vector = (intoLocker ? intakePoint : (body.position + base.transform.forward * 0.45f + Vector3.up * 0.25f));
			if (handheldItem is HayPiecePickup hayPiecePickup)
			{
				hayPiecePickup.FollowDogServer(this, vector, handheldItem.transform.rotation);
				hayPiecePickup.ReleaseFromDogServer(velocity);
			}
			else
			{
				RestoreCarriedColliders();
				Rigidbody rigidbody = handheldItem.Body;
				handheldItem.transform.position = vector;
				if (rigidbody != null)
				{
					rigidbody.position = vector;
					rigidbody.isKinematic = false;
					rigidbody.useGravity = true;
					rigidbody.linearVelocity = velocity;
					rigidbody.angularVelocity = Vector3.zero;
					rigidbody.WakeUp();
				}
				if (handheldItem is BuriedFindItem buriedFindItem)
				{
					buriedFindItem.FlushPersistenceServer();
				}
			}
			NetworkTransform component = handheldItem.GetComponent<NetworkTransform>();
			if (component != null && component.IsSpawned)
			{
				component.Teleport(vector, handheldItem.transform.rotation, handheldItem.transform.localScale);
			}
		}

		private void AbandonCarriedServer()
		{
			if (!(carried == null))
			{
				HandheldItem handheldItem = carried;
				carried = null;
				networkCarried.Value = ulong.MaxValue;
				if (handheldItem != null && handheldItem.NetworkObject != null && Claims.TryGetValue(handheldItem.NetworkObjectId, out var value) && value == this)
				{
					Claims.Remove(handheldItem.NetworkObjectId);
				}
				if (handheldItem is HayPiecePickup { IsSpawned: not false } hayPiecePickup)
				{
					hayPiecePickup.AbandonDogCarryServer();
				}
				else
				{
					RestoreCarriedColliders();
				}
			}
		}

		private void RestoreCarriedColliders()
		{
			int num = Mathf.Min(carriedColliders.Count, carriedTriggerStates.Count);
			for (int i = 0; i < num; i++)
			{
				if (carriedColliders[i] != null)
				{
					carriedColliders[i].isTrigger = carriedTriggerStates[i];
				}
			}
			carriedColliders.Clear();
			carriedTriggerStates.Clear();
		}

		private void ClearNavigation()
		{
			planner.Cancel();
			waypoints.Clear();
			navPlanning = false;
			navHasPath = false;
			waypointIndex = 0;
			replans = 0;
			blockedSince = float.NegativeInfinity;
		}

		private NavResult NavigateServer(Vector3 goal, float speed, float arriveRadius, float dt, float now)
		{
			Vector3 vector = Vector3.ProjectOnPlane(goal - body.position, Vector3.up);
			if (vector.magnitude <= arriveRadius)
			{
				MoveServer(serverYaw, 0f, dt, steerAroundObstacles: false);
				return NavResult.Arrived;
			}
			if ((!navPlanning && !navHasPath) || (goal - navGoal).sqrMagnitude > 2.25f)
			{
				bool num = navHasPath && (goal - navGoal).sqrMagnitude <= 2.25f;
				navGoal = goal;
				waypoints.Clear();
				waypointIndex = 0;
				navHasPath = false;
				progressCheckAt = now + 10f;
				bestGoalDistance = vector.magnitude;
				if (!num)
				{
					replans = 0;
				}
				if (IsStraightLineClear(body.position, goal))
				{
					waypoints.Add(goal);
					navHasPath = true;
				}
				else
				{
					if (!planner.Begin(new Vector2(body.position.x, body.position.z), new Vector2(goal.x, goal.z)))
					{
						return NavResult.Failed;
					}
					navPlanning = true;
				}
			}
			if (navPlanning)
			{
				MoveServer(serverYaw, 0f, dt, steerAroundObstacles: false);
				int num2 = Mathf.Min(pathBudgetLeft, 160);
				if (num2 <= 0)
				{
					return NavResult.Moving;
				}
				int expansions = planner.Expansions;
				DogGridPath.Status status = planner.Step(num2, plannerGround);
				pathBudgetLeft -= Mathf.Max(1, planner.Expansions - expansions);
				if (status == DogGridPath.Status.Running)
				{
					return NavResult.Moving;
				}
				navPlanning = false;
				if (status != DogGridPath.Status.Found)
				{
					return NavResult.Failed;
				}
				waypoints.Clear();
				for (int i = 1; i < planner.Path.Count; i++)
				{
					Vector2 vector2 = planner.Path[i];
					waypoints.Add(new Vector3(vector2.x, goal.y, vector2.y));
				}
				if (waypoints.Count == 0)
				{
					waypoints.Add(goal);
				}
				waypoints[waypoints.Count - 1] = goal;
				navHasPath = true;
				waypointIndex = 0;
			}
			if (!navHasPath || waypoints.Count == 0)
			{
				return NavResult.Failed;
			}
			Vector3 direction = Vector3.ProjectOnPlane(waypoints[Mathf.Min(waypointIndex, waypoints.Count - 1)] - body.position, Vector3.up);
			if (direction.magnitude < 0.55f && waypointIndex < waypoints.Count - 1)
			{
				waypointIndex++;
				direction = Vector3.ProjectOnPlane(waypoints[waypointIndex] - body.position, Vector3.up);
			}
			float targetSpeed = ((waypointIndex >= waypoints.Count - 1 && vector.magnitude < 2.5f) ? Mathf.Min(speed, 1.35f) : speed);
			if (MoveServer((now < avoidUntil) ? avoidYaw : YawOf(direction, serverYaw), targetSpeed, dt, steerAroundObstacles: true))
			{
				if (!float.IsFinite(blockedSince))
				{
					blockedSince = now;
				}
				else if (now - blockedSince > 1.2f)
				{
					blockedSince = float.NegativeInfinity;
					if (++replans > 4)
					{
						return NavResult.Failed;
					}
					navHasPath = false;
					waypoints.Clear();
					if (!planner.Begin(new Vector2(body.position.x, body.position.z), new Vector2(goal.x, goal.z)))
					{
						return NavResult.Failed;
					}
					navPlanning = true;
				}
			}
			else
			{
				blockedSince = float.NegativeInfinity;
			}
			if (vector.magnitude < bestGoalDistance - 0.5f)
			{
				bestGoalDistance = vector.magnitude;
				progressCheckAt = now + 10f;
			}
			else if (now > progressCheckAt)
			{
				return NavResult.Failed;
			}
			return NavResult.Moving;
		}

		private bool IsStraightLineClear(Vector3 from, Vector3 to)
		{
			Vector3 vector = Vector3.ProjectOnPlane(to - from, Vector3.up);
			float magnitude = vector.magnitude;
			if (magnitude < 0.2f)
			{
				return true;
			}
			if (magnitude > 30f)
			{
				return false;
			}
			int num = Physics.BoxCastNonAlloc(from + Vector3.up * 0.55f, new Vector3(0.22f, 0.22f, 0.1f), vector / magnitude, obstacleHits, Quaternion.LookRotation(vector / magnitude, Vector3.up), magnitude, -1, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num; i++)
			{
				if (IsHardObstacleServer(obstacleHits[i].collider, obstacleHits[i].normal, planning: true))
				{
					return false;
				}
			}
			int num2 = Mathf.CeilToInt(magnitude / 0.75f);
			float num3 = from.y;
			for (int j = 1; j <= num2; j++)
			{
				Vector3 point = Vector3.Lerp(from, to, (float)j / (float)num2);
				if (!TerrainSandService.TryGetTerrainHeight(point, out var height))
				{
					return false;
				}
				if (DuckLake.IsSubmergedGround(new Vector3(point.x, height, point.z)))
				{
					return false;
				}
				if (playArea != null && playArea.HasFence && !playArea.Contains(point, 0.8f))
				{
					return false;
				}
				if (j > 1 && Mathf.Abs(height - num3) > 0.55f)
				{
					return false;
				}
				num3 = height;
			}
			return true;
		}

		private bool IsCellOpen(Vector3 point)
		{
			return !float.IsNaN(SampleCellGround(new Vector2(point.x, point.z)));
		}

		private float SampleCellGround(Vector2 cell)
		{
			Vector3 vector = new Vector3(cell.x, 0f, cell.y);
			if (playArea != null && playArea.HasFence && !playArea.Contains(vector, 0.8f))
			{
				return float.NaN;
			}
			if (!TerrainSandService.TryGetTerrainHeight(vector, out var height))
			{
				return float.NaN;
			}
			vector.y = height;
			if (DuckLake.IsSubmergedGround(vector))
			{
				return float.NaN;
			}
			float num = 0.315f;
			int num2 = Physics.OverlapBoxNonAlloc(vector + Vector3.up * 0.56f, new Vector3(num, 0.27f, num), cellHits, Quaternion.identity, -1, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num2; i++)
			{
				Collider collider = cellHits[i];
				cellHits[i] = null;
				if (IsHardObstacleServer(collider, Vector3.up, planning: true))
				{
					return float.NaN;
				}
			}
			return height;
		}

		internal bool IsFollowing(ulong client)
		{
			if (IsTamed && client != ulong.MaxValue)
			{
				return FollowingClient == client;
			}
			return false;
		}

		public static bool TryToggleFollowAimedOwner(PhysicsPlayerController player)
		{
			DogNpcItem dogNpcItem = FindAimedOwner(player);
			if (dogNpcItem == null || !dogNpcItem.IsTamed)
			{
				return false;
			}
			if (Time.unscaledTime < dogNpcItem.ownerRequestPendingUntil)
			{
				return true;
			}
			dogNpcItem.ownerRequestPendingUntil = Time.unscaledTime + 0.5f;
			dogNpcItem.RequestFollowToggleServerRpc();
			return true;
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestFollowToggleServerRpc(RpcParams rpcParams = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(491897405u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 491897405u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ToggleFollowServer(rpcParams.Receive.SenderClientId);
			}
		}

		internal bool ToggleFollowServer(ulong sender)
		{
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			if (!base.IsServer || !base.IsSpawned || activeServerDirector == null || !activeServerDirector.DogsAllowedServer || !TryResolvePlayer(sender, out var player) || !DogFollowPolicy.MayToggle(networkTamed.Value, IsPlayingServer(player)) || !IsWithinReachServer(player.transform.position, 3.4f))
			{
				return false;
			}
			SetFollowingServer(DogFollowPolicy.Toggle(networkFollowing.Value, sender));
			BeginHappyServer(1.2f, bark: false);
			return true;
		}

		private void SetFollowingServer(ulong client)
		{
			if (networkFollowing.Value != client)
			{
				float unscaledTime = Time.unscaledTime;
				HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
				if (phase == FetchPhase.Deliver && activeServerDirector != null && activeServerDirector.DogDeliveryStoredServer(in delivered))
				{
					networkFetched.Value += 1;
					activeServerDirector.RecordContractDogFetchServer();
				}
				delivered = default;
				GiveUpServer(unreachable: false, unscaledTime);
				networkFollowing.Value = client;
				followRetryPathAt = unscaledTime;
				if (client == ulong.MaxValue)
				{
					nextScanAt = unscaledTime + 0.5f;
				}
			}
		}

		private static bool IsPlayingServer(PhysicsPlayerController player)
		{
			if (player == null || !player.IsSpawned || player.IsDeveloperSpectator)
			{
				return false;
			}
			if (player.TryGetComponent<PlayerVitals>(out var component) && component.IsSpawned)
			{
				if (!component.IsDowned)
				{
					return !component.IsDead;
				}
				return false;
			}
			return true;
		}

		private bool TickFollowServer(float dt, float now)
		{
			ulong value = networkFollowing.Value;
			bool flag = TryResolvePlayer(value, out var player);
			bool downedOrDead = flag && player.TryGetComponent<PlayerVitals>(out var component) && component.IsSpawned && (component.IsDowned || component.IsDead);
			if (!DogFollowPolicy.KeepsFollowing(flag, downedOrDead, flag && player.IsDeveloperSpectator))
			{
				SetFollowingServer(ulong.MaxValue);
				return false;
			}
			Vector3 vector = Vector3.ProjectOnPlane(player.transform.position - body.position, Vector3.up);
			float magnitude = vector.magnitude;
			if (magnitude < 1.3f)
			{
				ClearNavigation();
				MoveServer((now < avoidUntil) ? avoidYaw : YawOf(-vector, serverYaw), 1.35f, dt, steerAroundObstacles: true);
				SetActivityServer(DogActivity.Follow);
				return true;
			}
			if (magnitude <= 3.4f)
			{
				ClearNavigation();
				MoveServer(YawOf(vector, serverYaw), 0f, dt, steerAroundObstacles: false);
				SetActivityServer(DogActivity.Follow);
				return true;
			}
			Vector3 vector2 = Vector3.ProjectOnPlane(-player.transform.forward, Vector3.up);
			if (vector2.sqrMagnitude < 0.01f)
			{
				vector2 = -vector;
			}
			Vector3 vector3 = Vector3.Cross(Vector3.up, vector2.normalized);
			float num = ((Vector3.Dot(-vector, vector3) >= 0f) ? 1f : (-1f));
			Vector3 goal = player.transform.position + vector2.normalized * 2.2f + vector3 * (num * 0.8f);
			float num2 = ((magnitude > 9f) ? 5.4f : 3.3f);
			SetActivityServer(DogActivity.Follow);
			if (now < followRetryPathAt)
			{
				MoveServer((now < avoidUntil) ? avoidYaw : YawOf(vector, serverYaw), num2, dt, steerAroundObstacles: true);
				return true;
			}
			if (NavigateServer(goal, num2, 1f, dt, now) == NavResult.Failed)
			{
				ClearNavigation();
				followRetryPathAt = now + 1.5f;
			}
			return true;
		}

		private string FollowStatusText()
		{
			ulong followingClient = FollowingClient;
			if (base.NetworkManager != null && followingClient == base.NetworkManager.LocalClientId)
			{
				return GameLocalization.Text("Following you");
			}
			string text = string.Empty;
			if (base.NetworkManager != null && base.NetworkManager.SpawnManager != null)
			{
				NetworkObject playerNetworkObject = base.NetworkManager.SpawnManager.GetPlayerNetworkObject(followingClient);
				if (playerNetworkObject != null && playerNetworkObject.TryGetComponent<NetworkPlayerNameTag>(out var component))
				{
					text = component.DisplayName;
				}
			}
			return GameLocalization.Format("Following {0}", string.IsNullOrWhiteSpace(text) ? GameLocalization.Format("Player {0}", followingClient + 1) : text);
		}

		private void CreatePresentation()
		{
			Transform visual = ((modelRoot != null) ? modelRoot : visualRoot);
			motionRig = DogMotionRig.Create(base.transform, visual, mouthLocal);
		}

		private void ReleasePresentation()
		{
			motionRig = null;
			hearts = null;
		}

		internal bool TryGetCarriedLocal(out ulong item, out float gap)
		{
			item = networkCarried.Value;
			gap = float.PositiveInfinity;
			if (item == ulong.MaxValue || base.NetworkManager == null || base.NetworkManager.SpawnManager == null)
			{
				return false;
			}
			if (motionRig != null && base.NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(item, out var value) && value != null)
			{
				gap = Vector3.Distance(value.transform.position, motionRig.Mouth.position);
			}
			return true;
		}

		private void ApplyTamedPresentation(bool tamed)
		{
			motionRig?.SetTamed(tamed);
		}

		private void PlayTamedHeartsLocal()
		{
			Transform transform = ((motionRig != null) ? motionRig.Head : null);
			Vector3 at = ((transform != null) ? (transform.position + Vector3.up * 0.28f) : (base.transform.position + Vector3.up * 1.05f));
			if (hearts == null)
			{
				hearts = DogHeartBurst.Create(base.transform);
			}
			hearts.Play(at);
		}

		private void LateUpdate()
		{
			if (base.IsSpawned && !(base.NetworkManager == null))
			{
				double time = base.NetworkManager.ServerTime.Time;
				bool happy = networkHappyUntil.Value > time;
				float grabElapsed = ((networkGrabStartedAt.Value >= 0.0) ? ((float)(time - networkGrabStartedAt.Value)) : (-1f));
				motionRig?.Update(Activity, happy, grabElapsed, networkCarried.Value != ulong.MaxValue, Time.deltaTime);
				GlueCarriedLocal();
			}
		}

		private void GlueCarriedLocal()
		{
			ulong value = networkCarried.Value;
			if (value != ulong.MaxValue && motionRig != null && base.NetworkManager.SpawnManager != null && base.NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(value, out var value2) && !(value2 == null) && (!value2.TryGetComponent<HandheldItem>(out var component) || !component.IsHeld))
			{
				value2.transform.SetPositionAndRotation(motionRig.Mouth.position, motionRig.Mouth.rotation);
			}
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server, Delivery = RpcDelivery.Unreliable)]
		private void PlayDogVoiceRpc(byte kind, byte variant)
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
				FastBufferWriter bufferWriter = __beginSendRpc(34757263u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in kind, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in variant, default(FastBufferWriter.ForPrimitives));
				__endSendRpc(ref bufferWriter, 34757263u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			float unscaledTime = Time.unscaledTime;
			if (kind == 2 || !(unscaledTime < localVoiceUntil))
			{
				AudioClip audioClip = DogAudio.ResolveClip(kind, variant);
				if (!(audioClip == null))
				{
					float num = UnityEngine.Random.Range(0.95f, 1.06f);
					AuthoredClipSfx.PlayAttached(audioClip, (motionRig != null && motionRig.Head != null) ? motionRig.Head : base.transform, DogAudio.ResolveVolume(kind), num, 1.5f, 28f);
					localVoiceUntil = unscaledTime + Mathf.Max(0.35f, audioClip.length / num);
					DogAudio.NotePlayed(kind);
				}
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetRegistry()
		{
			SpawnedDogs.Clear();
		}

		internal void ConfigureBeforeSpawnServer(Vector3 home, int seed, bool tamed, bool fromSave, string tamer, int fetched)
		{
			if (base.IsSpawned)
			{
				throw new InvalidOperationException("The dog population must configure a dog before spawning it.");
			}
			preparedHome = home;
			preparedSeed = seed;
			preparedTamed = tamed;
			preparedFromSave = fromSave;
			preparedTamerId = tamer ?? string.Empty;
			preparedFetched = Math.Max(0, fetched);
			prepared = true;
		}

		internal NeedleDogSaveData CaptureSaveServer()
		{
			Vector3 position = base.transform.position;
			bool flag = DogSavePolicy.IsFinite(position);
			float y = base.transform.eulerAngles.y;
			return new NeedleDogSaveData
			{
				position = (flag ? position : Vector3.zero),
				yaw = (float.IsFinite(y) ? y : 0f),
				home = ((DogSavePolicy.IsFinite(homePosition) && serverPrimed) ? homePosition : (flag ? position : Vector3.zero)),
				tamerId = (tamerId ?? string.Empty),
				fetched = networkFetched.Value,
				respawn = !flag
			};
		}

		internal static void CopySpawnedDogs(List<DogNpcItem> destination)
		{
			if (destination == null)
			{
				return;
			}
			destination.Clear();
			foreach (DogNpcItem spawnedDog in SpawnedDogs)
			{
				if (spawnedDog != null && spawnedDog.IsSpawned)
				{
					destination.Add(spawnedDog);
				}
			}
		}

		private void Awake()
		{
			ResolveReferences();
			ownColliders = GetComponentsInChildren<Collider>(includeInactive: true);
			CreatePresentation();
		}

		private void ResolveReferences()
		{
			if (body == null)
			{
				body = GetComponent<Rigidbody>();
			}
			if (bodyCollider == null)
			{
				bodyCollider = GetComponent<BoxCollider>();
			}
			if (visualRoot == null)
			{
				visualRoot = base.transform.Find("VisualRoot");
			}
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			AlphaUnreliableDeltas.Apply(this);
			if (!SpawnedDogs.Contains(this))
			{
				SpawnedDogs.Add(this);
			}
			LivingExplosionDamage.Register(this);
			NetworkVariable<bool> networkVariable = networkTamed;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleTamedChanged));
			ApplyTamedPresentation(networkTamed.Value);
			if (body != null)
			{
				body.isKinematic = true;
				body.useGravity = false;
				body.interpolation = (base.IsServer ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None);
			}
			if (!base.IsServer)
			{
				return;
			}
			homePosition = (prepared ? preparedHome : base.transform.position);
			playArea = WildlifePlayArea.Capture(homePosition, 70f);
			serverRandom = new System.Random(prepared ? preparedSeed : ((int)base.NetworkObjectId * 486187739));
			diversionSign = ((serverRandom.NextDouble() < 0.5) ? (-1f) : 1f);
			networkTamed.Value = prepared && preparedTamed;
			networkFetched.Value = (prepared ? preparedFetched : 0);
			networkFollowing.Value = ulong.MaxValue;
			tamerId = (prepared ? preparedTamerId : string.Empty);
			networkCarried.Value = ulong.MaxValue;
			networkActivity.Value = 0;
			networkGrabStartedAt.Value = -1.0;
			ApplyTamedPresentation(networkTamed.Value);
			serverYaw = base.transform.eulerAngles.y;
			serverSpeed = 0f;
			serverVerticalSpeed = 0f;
			Vector3 position = base.transform.position;
			if (body != null)
			{
				if (TrySampleGroundServer(position, position.y, out var ground, out var _) && (!preparedFromSave || position.y < ground))
				{
					position.y = ground;
				}
				base.transform.position = position;
				body.position = position;
			}
			BeginBehaviourServer(Time.unscaledTime);
			serverPrimed = true;
		}

		public override void OnNetworkDespawn()
		{
			if (base.IsServer)
			{
				ReleaseCarriedServer(Vector3.zero, intoLocker: false);
			}
			EndBehaviourServer();
			LivingExplosionDamage.Unregister(this);
			NetworkVariable<bool> networkVariable = networkTamed;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleTamedChanged));
			SpawnedDogs.Remove(this);
			base.OnNetworkDespawn();
		}

		public override void OnDestroy()
		{
			SpawnedDogs.Remove(this);
			ReleasePresentation();
			base.OnDestroy();
		}

		private void HandleTamedChanged(bool previous, bool current)
		{
			ApplyTamedPresentation(current);
		}

		public static bool TryHandleAimedOwner(PhysicsPlayerController player)
		{
			DogNpcItem dogNpcItem = FindAimedOwner(player);
			if (dogNpcItem == null)
			{
				return false;
			}
			if (Time.unscaledTime < dogNpcItem.ownerRequestPendingUntil)
			{
				return true;
			}
			dogNpcItem.ownerRequestPendingUntil = Time.unscaledTime + 0.5f;
			if (!dogNpcItem.IsTamed)
			{
				if (!LocalHoldsBone(player))
				{
					GameplayEventSfx.PlayUiDenied();
					return true;
				}
				dogNpcItem.RequestTameServerRpc();
				return true;
			}
			dogNpcItem.RequestPetServerRpc();
			return true;
		}

		public static bool LocalHoldsBone(PhysicsPlayerController player)
		{
			if (FullGameFeatures.Enabled && player != null && player.IsOwner && HaystackDirector.ActiveLocalDirector != null)
			{
				return HaystackDirector.ActiveLocalDirector.GetEquippedTool(player.OwnerClientId) == HayTool.Bone;
			}
			return false;
		}

		public static DogNpcItem FindAimedOwner(PhysicsPlayerController player)
		{
			if (player == null || !player.IsOwner || !player.AcceptGameplayInput || player.ViewCamera == null || SpawnedDogs.Count == 0 || HorseNpcItem.IsPlayerRiding(player))
			{
				return null;
			}
			Transform transform = player.ViewCamera.transform;
			int num = Physics.RaycastNonAlloc(transform.position, transform.forward, AimHits, 3.6f, -1, QueryTriggerInteraction.Ignore);
			float num2 = float.PositiveInfinity;
			DogNpcItem dogNpcItem = null;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = AimHits[i];
				if (!(raycastHit.collider == null) && !raycastHit.collider.transform.IsChildOf(player.transform) && !(raycastHit.distance >= num2))
				{
					num2 = raycastHit.distance;
					dogNpcItem = raycastHit.collider.GetComponentInParent<DogNpcItem>();
				}
			}
			if (!(dogNpcItem != null) || !dogNpcItem.IsSpawned)
			{
				return null;
			}
			return dogNpcItem;
		}

		internal string StatusText()
		{
			string text;
			if (FollowingClient != ulong.MaxValue)
			{
				text = FollowStatusText();
			}
			else
			{
				string text2;
				switch (Activity)
				{
				case DogActivity.Seek:
				case DogActivity.Grab:
					text2 = GameLocalization.Text("Fetching");
					break;
				case DogActivity.Carry:
				case DogActivity.Deliver:
					text2 = GameLocalization.Text("Bringing it to a Loot Locker");
					break;
				case DogActivity.WaitForLocker:
					text2 = GameLocalization.Text("Waiting for a Loot Locker");
					break;
				default:
					text2 = GameLocalization.Text("Resting");
					break;
				}
				text = text2;
			}
			return text + " · " + GameLocalization.Format("Items fetched: {0}", FetchedCount);
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestTameServerRpc(RpcParams rpcParams = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(1681233972u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 1681233972u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ulong senderClientId = rpcParams.Receive.SenderClientId;
				HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
				if (base.IsServer && base.IsSpawned && !networkTamed.Value && !(activeServerDirector == null))
				{
					activeServerDirector.TryFeedBoneToDogServer(senderClientId, this);
				}
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestPetServerRpc(RpcParams rpcParams = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(3700548109u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 3700548109u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ulong senderClientId = rpcParams.Receive.SenderClientId;
				HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
				if (base.IsServer && base.IsSpawned && networkTamed.Value && !(activeServerDirector == null) && TryResolvePlayer(senderClientId, out var player) && IsWithinReachServer(player.transform.position, 3.4f))
				{
					BeginHappyServer(2.5f, bark: true);
				}
			}
		}

		internal void TameServer(string tamer, ulong tamerClient)
		{
			if (base.IsServer && !networkTamed.Value)
			{
				networkTamed.Value = true;
				tamerId = tamer ?? string.Empty;
				tamerClientId = tamerClient;
				homePosition = base.transform.position;
				ApplyTamedPresentation(tamed: true);
				OnTamedServer();
				BeginHappyServer(3f, bark: true);
				DogTamedRpc();
				DogPopulationRuntime.NoteTamedServer(this);
			}
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
		private void DogTamedRpc()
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
				FastBufferWriter bufferWriter = __beginSendRpc(478595998u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 478595998u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>()?.ShowGameplayNotice(GameLocalization.Text("Dog tamed! It brings loose finds to your Loot Locker."), MinimalUiIcons.Get("Unlock"));
				PlayTamedHeartsLocal();
			}
		}

		private void BeginHappyServer(float seconds, bool bark)
		{
			double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble);
			networkHappyUntil.Value = num + (double)Mathf.Max(0.5f, seconds);
			if (bark && Time.unscaledTime >= nextBarkAt)
			{
				nextBarkAt = Time.unscaledTime + 1.2f;
				PlayDogVoiceRpc(1, (byte)serverRandom.Next(0, 3));
			}
		}

		internal bool IsWithinReachServer(Vector3 point, float range)
		{
			float num = float.PositiveInfinity;
			Collider[] array = ownColliders;
			foreach (Collider collider in array)
			{
				if (!(collider == null) && collider.enabled && !collider.isTrigger)
				{
					num = Mathf.Min(num, (collider.ClosestPointOnBounds(point) - point).sqrMagnitude);
				}
			}
			if (!float.IsFinite(num))
			{
				num = (base.transform.position - point).sqrMagnitude;
			}
			return num <= range * range;
		}

		void ILivingExplosionReceiver.ReceiveExplosionServer(Vector3 origin)
		{
			StartleServer(origin, blast: true);
		}

		bool IAnimalToolTarget.ReceiveToolStrikeServer(HayTool tool, Vector3 point, Vector3 direction, Vector3 origin)
		{
			if (!AnimalToolCombat.IsWeapon(tool))
			{
				return false;
			}
			StartleServer(origin, blast: false);
			return true;
		}

		public bool TryApplyThrownDamageServer(in ThrownDamageHit hit)
		{
			if (!base.IsSpawned || !base.IsServer || !hit.IsValid || hit.RelativeSpeed < 1.25f)
			{
				return false;
			}
			int instanceID = hit.Source.GetInstanceID();
			if (acceptedThrowSequenceBySource.TryGetValue(instanceID, out var value) && value == hit.ThrowSequence)
			{
				return false;
			}
			acceptedThrowSequenceBySource[instanceID] = hit.ThrowSequence;
			StartleServer(hit.Origin, blast: false);
			return true;
		}

		private void OnCollisionEnter(Collision collision)
		{
			if (!base.IsServer || !base.IsSpawned || collision == null || collision.collider == null || collision.rigidbody == null)
			{
				return;
			}
			IThrownDamageSource componentInParent = collision.collider.GetComponentInParent<IThrownDamageSource>();
			if (componentInParent != null)
			{
				Vector3 point = ((collision.contactCount > 0) ? collision.GetContact(0).point : collision.collider.bounds.center);
				if (componentInParent.TryCreateThrownDamageHitServer(collision.relativeVelocity.magnitude, point, out var hit))
				{
					TryApplyThrownDamageServer(in hit);
				}
			}
		}

		private void StartleServer(Vector3 origin, bool blast)
		{
			if (base.IsServer && base.IsSpawned && !(body == null))
			{
				float unscaledTime = Time.unscaledTime;
				Vector3 direction = Vector3.ProjectOnPlane(body.position - origin, Vector3.up);
				if (direction.sqrMagnitude < 0.01f)
				{
					direction = -base.transform.forward;
				}
				dodgeYaw = YawOf(direction, serverYaw);
				dodgeUntil = unscaledTime + (blast ? 0.9f : 0.6f);
				if (!networkTamed.Value)
				{
					fleeFrom = origin;
					fleeUntil = unscaledTime + 3.5f;
				}
				SetActivityServer(DogActivity.Dodge);
				if (unscaledTime >= nextYelpAt)
				{
					nextYelpAt = unscaledTime + 0.7f;
					PlayDogVoiceRpc(2, (byte)serverRandom.Next(0, 3));
				}
			}
		}

		private void SetActivityServer(DogActivity activity)
		{
			if ((uint)networkActivity.Value != (uint)activity)
			{
				networkActivity.Value = (byte)activity;
			}
		}

		private bool MoveServer(float targetYaw, float targetSpeed, float dt, bool steerAroundObstacles)
		{
			serverYaw = Mathf.Repeat(Mathf.MoveTowardsAngle(serverYaw, targetYaw, 300f * dt), 360f);
			float f = Mathf.DeltaAngle(serverYaw, targetYaw);
			float num = Mathf.Clamp01(0.2f + 0.8f * Mathf.Cos(Mathf.Min(180f, Mathf.Abs(f)) * (MathF.PI / 180f)));
			float num2 = ((targetSpeed > 0f) ? (targetSpeed * num) : 0f);
			bool flag = num2 > serverSpeed;
			serverSpeed = Mathf.MoveTowards(serverSpeed, num2, (flag ? 7f : 12f) * dt);
			Vector3 position = body.position;
			bool result = false;
			float num3 = serverSpeed * dt;
			if (num3 > 0.0001f)
			{
				Vector3 vector = Quaternion.Euler(0f, serverYaw, 0f) * Vector3.forward;
				Vector3 vector2 = vector * num3;
				if (TryResolveStepServer(position, vector2, out var next, out var normal))
				{
					position = next;
				}
				else
				{
					Vector3 vector3 = Vector3.ProjectOnPlane(normal, Vector3.up);
					Vector3 step = ((vector3.sqrMagnitude > 0.001f) ? Vector3.ProjectOnPlane(vector2, vector3.normalized) : Vector3.zero);
					if (step.sqrMagnitude > vector2.sqrMagnitude * 0.04f && TryResolveStepServer(position, step, out next, out var _))
					{
						position = next;
						serverSpeed *= Mathf.Lerp(1f, step.magnitude / Mathf.Max(0.0001f, vector2.magnitude), 0.25f);
					}
					else
					{
						result = true;
						serverSpeed = 0f;
						if (steerAroundObstacles)
						{
							TryChooseAvoidanceServer(vector);
						}
					}
				}
			}
			position = ApplyGroundServer(position, dt);
			body.MovePosition(position);
			body.MoveRotation(Quaternion.Euler(0f, serverYaw, 0f));
			return result;
		}

		private void TryChooseAvoidanceServer(Vector3 heading)
		{
			float unscaledTime = Time.unscaledTime;
			if (unscaledTime < avoidUntil)
			{
				return;
			}
			for (int i = 1; i <= 8; i++)
			{
				Vector3 vector = PigNpcNavigationPolicy.ResolveAlternateHeading(heading, i, 35f, diversionSign);
				if (!(vector.sqrMagnitude < 0.001f) && TryResolveStepServer(body.position, vector * 0.7f, out var _, out var _))
				{
					avoidYaw = YawOf(vector, serverYaw);
					avoidUntil = unscaledTime + 1.1f;
					return;
				}
			}
			diversionSign = 0f - diversionSign;
		}

		private bool TryResolveStepServer(Vector3 position, Vector3 step, out Vector3 next, out Vector3 normal)
		{
			next = position + step;
			normal = Vector3.zero;
			if (playArea != null && playArea.HasFence && !playArea.Contains(next, 1.2f))
			{
				Vector3 normalized = Vector3.ProjectOnPlane(playArea.Center - position, Vector3.up).normalized;
				if (playArea.Contains(position, 1.2f) || Vector3.Dot(step, normalized) <= 0f)
				{
					normal = normalized;
					return false;
				}
			}
			if (TrySweepObstacleServer(position, step, out normal))
			{
				return false;
			}
			if (!TrySampleGroundServer(next, position.y, out var ground, out var groundNormal) || ground < position.y - 1.2f)
			{
				normal = -step.normalized;
				return false;
			}
			if (ground > position.y + 0.05f && groundNormal.y < minimumWalkableNormalY)
			{
				normal = groundNormal;
				return false;
			}
			return true;
		}

		private bool TrySweepObstacleServer(Vector3 position, Vector3 step, out Vector3 normal)
		{
			normal = Vector3.zero;
			if (bodyCollider == null)
			{
				return false;
			}
			float magnitude = step.magnitude;
			if (magnitude < 1E-05f)
			{
				return false;
			}
			Vector3 vector = step / magnitude;
			Quaternion quaternion = Quaternion.Euler(0f, serverYaw, 0f);
			Vector3 center = position + quaternion * Vector3.Scale(bodyCollider.center, base.transform.lossyScale);
			Vector3 halfExtents = Vector3.Scale(bodyCollider.size * 0.5f, base.transform.lossyScale) * 0.94f;
			int num = Physics.BoxCastNonAlloc(center, halfExtents, vector, obstacleHits, quaternion, magnitude + 0.04f, -1, QueryTriggerInteraction.Ignore);
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = obstacleHits[i];
				if (!IsHardObstacleServer(raycastHit.collider, raycastHit.normal, planning: false))
				{
					continue;
				}
				if (raycastHit.distance <= 0.0001f)
				{
					if ((!Physics.ComputePenetration(bodyCollider, position, quaternion, raycastHit.collider, raycastHit.collider.transform.position, raycastHit.collider.transform.rotation, out var direction, out var _) || !(Vector3.Dot(Vector3.ProjectOnPlane(direction, Vector3.up), vector) > -0.1f)) && num2 > 0f)
					{
						num2 = 0f;
						normal = -vector;
					}
				}
				else if (!(raycastHit.distance >= num2))
				{
					num2 = raycastHit.distance;
					normal = raycastHit.normal;
				}
			}
			return float.IsFinite(num2);
		}

		private bool IsHardObstacleServer(Collider collider, Vector3 surfaceNormal, bool planning)
		{
			if (collider == null || collider.isTrigger || collider.transform.IsChildOf(base.transform) || collider is TerrainCollider)
			{
				return false;
			}
			if (carried != null && collider.transform.IsChildOf(carried.transform))
			{
				return false;
			}
			if (collider.GetComponentInParent<PhysicsPlayerController>() != null)
			{
				return !planning;
			}
			if (collider.GetComponentInParent<HayPiecePickup>() != null)
			{
				return false;
			}
			if (collider.GetComponentInParent<HayExcavationCollider>() != null || collider.GetComponentInParent<PhysicsHayCollider>() != null)
			{
				return true;
			}
			Rigidbody attachedRigidbody = collider.attachedRigidbody;
			if (attachedRigidbody != null)
			{
				if (collider.GetComponentInParent<PigNpcItem>() != null || collider.GetComponentInParent<HorseNpcItem>() != null || collider.GetComponentInParent<DogNpcItem>() != null)
				{
					return !planning;
				}
				HayInventoryWorldItem componentInParent = collider.GetComponentInParent<HayInventoryWorldItem>();
				if (componentInParent != null && componentInParent.ToolActive)
				{
					return true;
				}
				if (!attachedRigidbody.isKinematic || collider.GetComponentInParent<HandheldItem>() != null)
				{
					return !(attachedRigidbody.mass < 25f);
				}
				return true;
			}
			return (surfaceNormal.y <= 0.55f) | planning;
		}

		private Vector3 ApplyGroundServer(Vector3 position, float dt)
		{
			bool flag = TrySampleGroundServer(position, position.y, out var ground, out var _);
			if (flag && ground >= position.y - 0.3f)
			{
				position.y = ground;
				serverVerticalSpeed = 0f;
				return position;
			}
			serverVerticalSpeed = Mathf.Max(-40f, serverVerticalSpeed - 22f * dt);
			position.y += serverVerticalSpeed * dt;
			if (flag && position.y <= ground)
			{
				position.y = ground;
				serverVerticalSpeed = 0f;
			}
			return position;
		}

		private bool TrySampleGroundServer(Vector3 point, float currentY, out float ground, out Vector3 groundNormal)
		{
			ground = currentY;
			groundNormal = Vector3.up;
			float num = stepHeight + 0.1f;
			int num2 = Physics.RaycastNonAlloc(new Vector3(point.x, currentY + num, point.z), Vector3.down, groundHits, num + 8f, -1, QueryTriggerInteraction.Ignore);
			float num3 = float.PositiveInfinity;
			for (int i = 0; i < num2; i++)
			{
				RaycastHit raycastHit = groundHits[i];
				if (!(raycastHit.collider == null) && !raycastHit.collider.transform.IsChildOf(base.transform) && !(raycastHit.normal.y <= 0.05f) && !(raycastHit.distance >= num3) && (!(carried != null) || !raycastHit.collider.transform.IsChildOf(carried.transform)) && PigNpcItem.IsStableWalkingSupport(raycastHit.collider))
				{
					num3 = raycastHit.distance;
					ground = raycastHit.point.y;
					groundNormal = raycastHit.normal;
				}
			}
			return float.IsFinite(num3);
		}

		internal void RecoverLostDogServer(Vector3 position)
		{
			if (base.IsServer && base.IsSpawned && !(body == null))
			{
				ReleaseCarriedServer(Vector3.zero, intoLocker: false);
				ResetBehaviourServer();
				serverSpeed = 0f;
				serverVerticalSpeed = 0f;
				if (!networkTamed.Value)
				{
					homePosition = position;
				}
				base.transform.position = position;
				body.position = position;
				NetworkTransform component = GetComponent<NetworkTransform>();
				if (component != null && component.IsSpawned)
				{
					component.Teleport(position, base.transform.rotation, base.transform.localScale);
				}
			}
		}

		private bool TryResolvePlayer(ulong clientId, out PhysicsPlayerController player)
		{
			player = null;
			if (clientId == ulong.MaxValue || base.NetworkManager == null || base.NetworkManager.SpawnManager == null)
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

		internal static float YawOf(Vector3 direction, float fallback)
		{
			direction = Vector3.ProjectOnPlane(direction, Vector3.up);
			if (direction.sqrMagnitude < 0.0001f)
			{
				return fallback;
			}
			return Mathf.Repeat(Mathf.Atan2(direction.x, direction.z) * 57.29578f, 360f);
		}

		bool IThrownDamageReceiver.TryApplyThrownDamageServer(in ThrownDamageHit hit)
		{
			return TryApplyThrownDamageServer(in hit);
		}

		protected override void __initializeVariables()
		{
			if (networkTamed == null)
			{
				throw new Exception("DogNpcItem.networkTamed cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkTamed.Initialize(this);
			__nameNetworkVariable(networkTamed, "networkTamed");
			NetworkVariableFields.Add(networkTamed);
			if (networkActivity == null)
			{
				throw new Exception("DogNpcItem.networkActivity cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkActivity.Initialize(this);
			__nameNetworkVariable(networkActivity, "networkActivity");
			NetworkVariableFields.Add(networkActivity);
			if (networkCarried == null)
			{
				throw new Exception("DogNpcItem.networkCarried cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkCarried.Initialize(this);
			__nameNetworkVariable(networkCarried, "networkCarried");
			NetworkVariableFields.Add(networkCarried);
			if (networkHappyUntil == null)
			{
				throw new Exception("DogNpcItem.networkHappyUntil cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkHappyUntil.Initialize(this);
			__nameNetworkVariable(networkHappyUntil, "networkHappyUntil");
			NetworkVariableFields.Add(networkHappyUntil);
			if (networkGrabStartedAt == null)
			{
				throw new Exception("DogNpcItem.networkGrabStartedAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkGrabStartedAt.Initialize(this);
			__nameNetworkVariable(networkGrabStartedAt, "networkGrabStartedAt");
			NetworkVariableFields.Add(networkGrabStartedAt);
			if (networkFetched == null)
			{
				throw new Exception("DogNpcItem.networkFetched cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkFetched.Initialize(this);
			__nameNetworkVariable(networkFetched, "networkFetched");
			NetworkVariableFields.Add(networkFetched);
			if (networkFollowing == null)
			{
				throw new Exception("DogNpcItem.networkFollowing cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkFollowing.Initialize(this);
			__nameNetworkVariable(networkFollowing, "networkFollowing");
			NetworkVariableFields.Add(networkFollowing);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(491897405u, __rpc_handler_491897405, "RequestFollowToggleServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(34757263u, __rpc_handler_34757263, "PlayDogVoiceRpc", RpcInvokePermission.Server);
			__registerRpc(1681233972u, __rpc_handler_1681233972, "RequestTameServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(3700548109u, __rpc_handler_3700548109, "RequestPetServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(478595998u, __rpc_handler_478595998, "DogTamedRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_491897405(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				RpcParams ext = rpcParams.Ext;
				((DogNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((DogNpcItem)target).RequestFollowToggleServerRpc(ext);
				((DogNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_34757263(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out byte value, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out byte value2, default(FastBufferWriter.ForPrimitives));
				((DogNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((DogNpcItem)target).PlayDogVoiceRpc(value, value2);
				((DogNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1681233972(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				RpcParams ext = rpcParams.Ext;
				((DogNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((DogNpcItem)target).RequestTameServerRpc(ext);
				((DogNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3700548109(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				RpcParams ext = rpcParams.Ext;
				((DogNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((DogNpcItem)target).RequestPetServerRpc(ext);
				((DogNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_478595998(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((DogNpcItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((DogNpcItem)target).DogTamedRpc();
				((DogNpcItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "DogNpcItem";
		}
	}
}
