using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace NeedleInAHaystack.Gameplay
{
	[DefaultExecutionOrder(900)]
	[RequireComponent(typeof(NetworkObject), typeof(Rigidbody))]
	public sealed class BirdAgent : NetworkBehaviour, ILivingExplosionReceiver, IAnimalToolTarget
	{
		private const float StandingHeight = 0.28f;

		private const float TakeoffSeconds = 0.4f;

		private const float TakeoffSpeed = 16f;

		private Vector3 takeoffDirection;

		private float nextRestAt;

		private float cargoStolenAt;

		private float localPhaseStarted;

		private float landingApproachStarted;

		private float touchdownStarted = -1f;

		private Vector3 landingPoint;

		private Vector3 touchdownStart;

		private Vector3 groundStart;

		private Vector3 groundHeading;

		private Transform leftWing;

		private Transform rightWing;

		private Transform leftTip;

		private Transform rightTip;

		private Vector3 leftWingScale = Vector3.one;

		private Vector3 rightWingScale = Vector3.one;

		private float wingFold;

		private int lastGroundHop;

		private bool deadSettled;

		private bool targetsInventoryNeedle;

		private readonly Collider[] nearbyPigHits = new Collider[64];

		private float nextProgressCheck;

		private Vector3 progressPosition;

		private bool routeStalled;

		private static readonly RaycastHit[] recoveryHits = new RaycastHit[48];

		internal const float RecoveryReach = 3.1f;

		[SerializeField]
		private Transform visual;

		[SerializeField]
		private Animator animator;

		[SerializeField]
		private AnimationClip flap;

		private readonly NetworkVariable<BirdFlightPhase> phase = new NetworkVariable<BirdFlightPhase>(BirdFlightPhase.Circling);

		private readonly NetworkVariable<ulong> cargoId = new NetworkVariable<ulong>(ulong.MaxValue);

		private Rigidbody body;

		private HaystackDirector director;

		private HayPiecePickup target;

		private HayPiecePickup cargo;

		private CarrotFindItem carrotTarget;

		private float nextCarrotScan;

		private ulong targetHolder;

		private Vector3 swoopStart;

		private Vector3 swoopDeparture;

		private float phaseStarted;

		private float deadAt;

		private Vector3 lastPosition;

		private Vector3 velocity;

		private float bank;

		private Bounds mapBounds;

		private System.Random routeRandom;

		private Vector3 roamingDestination;

		private float nextDestinationAt;

		private float cruiseSpeed;

		private float heightPhase;

		private Terrain[] terrains;

		private float cruiseHeight;

		private int roamingLeg;

		private BirdFlightSpace flightSpace;

		private Vector3 safeNeedleDrop;

		private float needleReleaseAt;

		private bool timedNeedle;

		private Vector3 cargoDestination;

		private float nextCargoDestinationAt;

		private static readonly float[] AvoidanceAngles = new float[8] { 35f, -35f, 70f, -70f, 115f, -115f, 165f, -165f };

		private PlayableGraph animationGraph;

		private AnimationClipPlayable flapPlayable;

		private readonly RaycastHit[] pathHits = new RaycastHit[48];

		private static readonly List<BirdAgent> Flock = new List<BirdAgent>();

		internal const float SeparationRadius = 5f;

		internal const float LandingSpacing = 3f;

		private Vector3 TheftTargetPosition
		{
			get
			{
				if (!targetsInventoryNeedle)
				{
					return target.transform.position;
				}
				return BirdFlockRuntime.InventoryNeedlePosition(targetHolder);
			}
		}

		private bool TheftTargetIsNeedle
		{
			get
			{
				if (!targetsInventoryNeedle)
				{
					if (target != null)
					{
						return target.IsNeedle;
					}
					return false;
				}
				return true;
			}
		}

		private bool TheftIsDue
		{
			get
			{
				if (!targetsInventoryNeedle)
				{
					return BirdFlockRuntime.IsTheftDue(target);
				}
				return BirdFlockRuntime.IsInventoryNeedleTheftDue(targetHolder);
			}
		}

		private bool TheftGoesAhead
		{
			get
			{
				if (!targetsInventoryNeedle)
				{
					return BirdFlockRuntime.IsTheftGoingAhead(target);
				}
				return BirdFlockRuntime.IsInventoryNeedleTheftGoingAhead(targetHolder);
			}
		}

		private bool HasClearTheftApproach
		{
			get
			{
				if (!targetsInventoryNeedle)
				{
					return BirdFlockRuntime.HasClearApproach(this, target);
				}
				return BirdFlockRuntime.ClearInventoryNeedleApproach(this, targetHolder);
			}
		}

		public bool IsDead => phase.Value == BirdFlightPhase.Dead;

		internal bool CanSwoop
		{
			get
			{
				if (base.IsSpawned && phase.Value == BirdFlightPhase.Circling)
				{
					return Time.time - phaseStarted > 5f;
				}
				return false;
			}
		}

		internal BirdFlightPhase Phase => phase.Value;

		internal Vector3 CargoPosition => base.transform.position + base.transform.rotation * new Vector3(0f, -0.322f, 0.207f);

		internal Quaternion CargoRotation => Quaternion.Euler(0f, base.transform.eulerAngles.y + 90f, 8f);

		bool ILivingExplosionReceiver.IsAliveForExplosion => !IsDead;

		bool IAnimalToolTarget.CanReceiveToolStrike => !IsDead;

		private float NavigationRadius
		{
			get
			{
				BirdFlightPhase value = phase.Value;
				if (value != BirdFlightPhase.Landing && value != BirdFlightPhase.Grounded)
				{
					return 0.4f;
				}
				return 0.22f;
			}
		}

		private void CacheLandingRig()
		{
			if (visual == null)
			{
				return;
			}
			Transform[] componentsInChildren = visual.GetComponentsInChildren<Transform>(includeInactive: true);
			foreach (Transform transform in componentsInChildren)
			{
				if (transform.name == "Bird_LeftWing_Pivot_01")
				{
					leftWing = transform;
				}
				else if (transform.name == "Bird_RightWing_Pivot_03")
				{
					rightWing = transform;
				}
				else if (transform.name == "Bird_LeftWing_Tip_02")
				{
					leftTip = transform;
				}
				else if (transform.name == "Bird_RightWing_Tip_04")
				{
					rightTip = transform;
				}
			}
			if (leftWing != null)
			{
				leftWingScale = leftWing.localScale;
			}
			if (rightWing != null)
			{
				rightWingScale = rightWing.localScale;
			}
		}

		private bool TryBeginLanding()
		{
			if (!TryFindDropColumn(base.transform.position, out var result))
			{
				nextRestAt = Time.time + 8f;
				return false;
			}
			landingPoint = result;
			landingPoint.y = flightSpace.Ground(result) + 0.28f;
			landingApproachStarted = Time.time;
			touchdownStarted = -1f;
			phase.Value = BirdFlightPhase.Landing;
			phaseStarted = Time.time;
			return true;
		}

		private bool PlayerNearGroundVisit(float distance)
		{
			if (base.NetworkManager == null)
			{
				return false;
			}
			foreach (NetworkClient connectedClients in base.NetworkManager.ConnectedClientsList)
			{
				if (connectedClients.PlayerObject != null && (connectedClients.PlayerObject.transform.position - base.transform.position).sqrMagnitude < distance * distance)
				{
					return true;
				}
			}
			return false;
		}

		private void TickGroundVisit()
		{
			if (phase.Value == BirdFlightPhase.TakingOff)
			{
				TickTakeoff();
				return;
			}
			if (phase.Value == BirdFlightPhase.Grounded)
			{
				if (PlayerNearGroundVisit(6f) || Time.time - phaseStarted >= 3.8f)
				{
					BeginTakeoff();
					return;
				}
				float num = Mathf.Clamp01((Time.time - phaseStarted - 0.7f) / 1.6f);
				Vector3 vector = groundStart + groundHeading * (0.65f * num);
				if (flightSpace.PlayArea.Contains(vector, 5f) && flightSpace.IsDropColumn(vector))
				{
					vector.y = flightSpace.Ground(vector) + 0.28f + ((num > 0f && num < 1f) ? (Mathf.Abs(Mathf.Sin(num * MathF.PI * 2f)) * 0.13f) : 0f);
					if (!PathClear(body.position, vector, null))
					{
						BeginTakeoff();
					}
					else
					{
						body.MovePosition(vector);
					}
				}
				return;
			}
			if (Time.time - landingApproachStarted > 16f)
			{
				if (timedNeedle)
				{
					DropCargoServer(automaticReturn: true);
				}
				BeginTakeoff();
				return;
			}
			Vector3 vector2 = Vector3.ProjectOnPlane(landingPoint - base.transform.position, Vector3.up);
			if (touchdownStarted < 0f && vector2.sqrMagnitude < 25f && base.transform.position.y - landingPoint.y < 5f)
			{
				touchdownStarted = Time.time;
				touchdownStart = base.transform.position;
			}
			if (touchdownStarted < 0f)
			{
				Vector3 point = landingPoint + Vector3.up * 3f;
				FlyToward(point, 5f, 100f);
				return;
			}
			float num2 = Mathf.SmoothStep(0f, 1f, (Time.time - touchdownStarted) / 1.1f);
			Vector3 vector3 = Vector3.Lerp(touchdownStart, landingPoint, num2);
			if (!PathClear(base.transform.position, vector3, null))
			{
				if (timedNeedle)
				{
					DropCargoServer(automaticReturn: true);
				}
				BeginTakeoff();
				return;
			}
			velocity = (vector3 - base.transform.position) / Time.fixedDeltaTime;
			body.MovePosition(vector3);
			body.MoveRotation(Quaternion.RotateTowards(body.rotation, Quaternion.Euler(0f, body.rotation.eulerAngles.y, 0f), 140f * Time.fixedDeltaTime));
			if (!(num2 < 1f))
			{
				if (cargo != null && cargo.IsSpawned)
				{
					Vector3 vector4 = landingPoint - base.transform.forward * 0.85f;
					vector4.y = flightSpace.Ground(vector4) + 0.45f;
					cargo.ReturnFromBirdServer(vector4);
					cargo = null;
					cargoId.Value = ulong.MaxValue;
					timedNeedle = false;
				}
				phase.Value = BirdFlightPhase.Grounded;
				phaseStarted = Time.time;
				groundStart = landingPoint;
				groundHeading = Vector3.ProjectOnPlane(base.transform.forward, Vector3.up).normalized;
				lastGroundHop = 0;
				velocity = Vector3.zero;
			}
		}

		private void BeginTakeoff()
		{
			Vector3 heading = Vector3.ProjectOnPlane(base.transform.forward, Vector3.up);
			float num = 36f;
			if (base.NetworkManager != null)
			{
				foreach (NetworkClient connectedClients in base.NetworkManager.ConnectedClientsList)
				{
					if (!(connectedClients.PlayerObject == null))
					{
						Vector3 vector = base.transform.position - connectedClients.PlayerObject.transform.position;
						if (!(vector.sqrMagnitude >= num))
						{
							num = vector.sqrMagnitude;
							heading = Vector3.ProjectOnPlane(vector, Vector3.up);
						}
					}
				}
			}
			takeoffDirection = BirdRoaming.TakeoffDirection(heading, base.transform.forward);
			float num2 = 6.4f;
			if (!PathClear(base.transform.position, base.transform.position + takeoffDirection * num2, null))
			{
				bool flag = false;
				float[] avoidanceAngles = AvoidanceAngles;
				for (int i = 0; i < avoidanceAngles.Length; i++)
				{
					Vector3 vector2 = Quaternion.AngleAxis(avoidanceAngles[i], Vector3.up) * takeoffDirection;
					if (PathClear(base.transform.position, base.transform.position + vector2 * num2, null))
					{
						takeoffDirection = vector2;
						flag = true;
						break;
					}
				}
				if (!flag)
				{
					takeoffDirection = Vector3.up;
				}
			}
			phase.Value = BirdFlightPhase.TakingOff;
			phaseStarted = Time.time;
			nextRestAt = Time.time + ((cargo != null && cargo.IsSpawned) ? 10f : Mathf.Lerp(70f, 130f, (float)routeRandom.NextDouble()));
			PlayGroundDustRpc();
			TickTakeoff();
		}

		private void TickTakeoff()
		{
			Vector3 position = body.position;
			Vector3 vector = position + takeoffDirection * (16f * Time.fixedDeltaTime);
			if (!PathClear(position, vector, null))
			{
				vector = position + Vector3.up * (16f * Time.fixedDeltaTime);
				if (!PathClear(position, vector, null))
				{
					velocity = Vector3.zero;
					return;
				}
			}
			Move(vector, 900f);
			if (!(Time.time - phaseStarted < 0.4f))
			{
				if (cargo != null && cargo.IsSpawned)
				{
					phase.Value = BirdFlightPhase.Carrying;
					phaseStarted = Time.time;
					PickCargoDestination();
				}
				else
				{
					ReturnToOrbit();
				}
			}
		}

		private void UpdateLandingPresentation()
		{
			float num = ((phase.Value == BirdFlightPhase.Grounded) ? 1f : ((phase.Value == BirdFlightPhase.Landing) ? 0.55f : 0f));
			wingFold = Mathf.MoveTowards(wingFold, num, Time.deltaTime * ((phase.Value == BirdFlightPhase.TakingOff) ? 16f : 4f));
			if (IsDead || visual == null)
			{
				return;
			}
			if (leftWing != null)
			{
				leftWing.localScale = leftWingScale * Mathf.Lerp(1f, 0.5f, wingFold);
			}
			if (rightWing != null)
			{
				rightWing.localScale = rightWingScale * Mathf.Lerp(1f, 0.5f, wingFold);
			}
			if (wingFold > 0.001f)
			{
				FoldWing(leftWing, leftTip, -1f);
				FoldWing(rightWing, rightTip, 1f);
			}
			if (phase.Value == BirdFlightPhase.Grounded)
			{
				if (animationGraph.IsValid())
				{
					flapPlayable.SetSpeed(0.0);
				}
				int num2 = Mathf.Clamp(Mathf.FloorToInt((Time.time - localPhaseStarted - 0.7f) / 0.8f), 0, 2);
				if (num2 > lastGroundHop)
				{
					lastGroundHop = num2;
					PlayGroundDust();
				}
			}
		}

		private void FoldWing(Transform pivot, Transform tip, float side)
		{
			if (!(pivot == null) && !(tip == null))
			{
				Vector3 fromDirection = tip.position - pivot.position;
				Vector3 toDirection = base.transform.TransformDirection(new Vector3(side * 0.17f, -0.3f, -0.94f));
				Quaternion b = Quaternion.FromToRotation(fromDirection, toDirection) * pivot.rotation;
				pivot.rotation = Quaternion.Slerp(pivot.rotation, b, wingFold);
				tip.localRotation = Quaternion.Slerp(tip.localRotation, Quaternion.identity, wingFold);
			}
		}

		[Rpc(SendTo.Everyone)]
		private void PlayGroundDustRpc()
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcAttribute.RpcAttributeParams attributeParams = default;
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(528859183u, rpcParams, attributeParams, SendTo.Everyone, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 528859183u, rpcParams, attributeParams, SendTo.Everyone, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				PlayGroundDust();
			}
		}

		private void PlayGroundDust()
		{
			GameplayVfxRouter.Play(GameplayVfxEvent.FootstepSoftPuff, base.transform.position - Vector3.up * 0.28f, Vector3.up, 0.4f);
		}

		private void SettleDeadBird()
		{
			if (!deadSettled && !(body == null) && flightSpace != null)
			{
				float num = flightSpace.Ground(body.position) + 0.3f;
				if (!(body.position.y > num + 0.12f) && !(body.linearVelocity.y > 0f))
				{
					Vector3 position = body.position;
					position.y = Mathf.Max(position.y, num);
					body.position = position;
					body.linearVelocity = Vector3.zero;
					body.angularVelocity = Vector3.zero;
					body.useGravity = false;
					body.isKinematic = true;
					deadSettled = true;
					PlayGroundDustRpc();
				}
			}
		}

		internal bool IsTargetingInventoryNeedle(ulong clientId)
		{
			if (targetsInventoryNeedle && targetHolder == clientId)
			{
				if (Phase != BirdFlightPhase.Approaching)
				{
					return Phase == BirdFlightPhase.Swooping;
				}
				return true;
			}
			return false;
		}

		internal bool TryBeginInventoryNeedleSwoopServer(ulong clientId)
		{
			if (!base.IsServer || !CanSwoop || BirdFlockRuntime.StayAway || !BirdFlockRuntime.InventoryNeedleAvailable(clientId))
			{
				return false;
			}
			target = null;
			targetHolder = clientId;
			targetsInventoryNeedle = true;
			phase.Value = BirdFlightPhase.Approaching;
			phaseStarted = Time.time;
			return true;
		}

		private bool TryEscapeObstacleOverlap()
		{
			bool flag = phase.Value == BirdFlightPhase.Grounded;
			if (Time.time >= nextProgressCheck)
			{
				routeStalled = !flag && (body.position - progressPosition).sqrMagnitude < 0.04f;
				progressPosition = body.position;
				nextProgressCheck = Time.time + 0.8f;
			}
			bool flag2 = flightSpace != null && !flightSpace.Clear(body.position, body.position);
			int num = Physics.OverlapSphereNonAlloc(body.position, NavigationRadius, nearbyPigHits, -1, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num; i++)
			{
				Collider collider = nearbyPigHits[i];
				if (!(collider == null) && !(collider.attachedRigidbody == body) && !(collider.GetComponentInParent<BirdAgent>() != null) && !BirdRoaming.IsPlayerBoundary(collider) && (!(cargo != null) || !(collider.GetComponentInParent<HayPiecePickup>() == cargo)) && (!(collider is TerrainCollider) || (!flag && phase.Value != BirdFlightPhase.Landing)) && (!(collider.attachedRigidbody != null) || collider.attachedRigidbody.isKinematic || !(collider.attachedRigidbody.linearVelocity.sqrMagnitude > 9f)))
				{
					flag2 = true;
				}
			}
			if (!flag2 && !routeStalled)
			{
				return false;
			}
			for (int j = 0; j < 17; j++)
			{
				Vector3 vector = ((j == 0) ? Vector3.up : (Quaternion.AngleAxis((float)((j - 1) % 8) * 45f, Vector3.up) * new Vector3(1f, (j <= 8) ? 1f : 0.15f, 0f).normalized));
				Vector3 vector2 = body.position + vector * (10f * Time.fixedDeltaTime);
				if (PathClear(body.position, vector2, null, null, flag2))
				{
					BirdFlightPhase value = phase.Value;
					if (value == BirdFlightPhase.Landing || value == BirdFlightPhase.Grounded)
					{
						phase.Value = BirdFlightPhase.TakingOff;
						phaseStarted = Time.time;
						takeoffDirection = vector;
						nextRestAt = Time.time + 10f;
						PlayGroundDustRpc();
					}
					if (phase.Value == BirdFlightPhase.Swooping)
					{
						ReturnToOrbit();
					}
					Move(vector2, 900f);
					routeStalled = false;
					return true;
				}
			}
			return false;
		}

		public static BirdAgent FindRecoverable(Ray ray, PhysicsPlayerController player)
		{
			int num = Physics.RaycastNonAlloc(ray, recoveryHits, 3.1f, -1, QueryTriggerInteraction.Collide);
			BirdAgent result = null;
			float num2 = float.PositiveInfinity;
			float num3 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = recoveryHits[i];
				if (raycastHit.collider == null || raycastHit.collider.GetComponentInParent<PhysicsPlayerController>() == player)
				{
					continue;
				}
				BirdAgent birdAgent = raycastHit.collider.GetComponentInParent<BirdAgent>();
				if (birdAgent == null)
				{
					birdAgent = raycastHit.collider.GetComponentInParent<HayPiecePickup>()?.RecoverableBird;
				}
				if (birdAgent != null)
				{
					birdAgent.ResolveCargo();
					if (!birdAgent.IsDead && birdAgent.cargo != null && birdAgent.cargo.IsSpawned && raycastHit.distance < num2)
					{
						result = birdAgent;
						num2 = raycastHit.distance;
					}
				}
				else if (!raycastHit.collider.isTrigger)
				{
					num3 = Mathf.Min(num3, raycastHit.distance);
				}
			}
			if (num >= recoveryHits.Length || !(num2 <= num3 + 0.03f))
			{
				return null;
			}
			return result;
		}

		public static BirdAgent FindRecoverableOwner(PhysicsPlayerController player)
		{
			if (!(player != null) || !player.AcceptGameplayInput || !(player.ViewCamera != null))
			{
				return null;
			}
			return FindRecoverable(new Ray(player.ViewCamera.transform.position, player.ViewCamera.transform.forward), player);
		}

		public static bool TryRecoverOwner(PhysicsPlayerController player)
		{
			BirdAgent birdAgent = FindRecoverableOwner(player);
			if (birdAgent == null || !player.IsOwner)
			{
				return false;
			}
			birdAgent.RecoverCargoRpc(player.ViewCamera.transform.forward);
			return true;
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RecoverCargoRpc(Vector3 direction, RpcParams rpc = default(RpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcParams rpcParams = rpc;
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Everyone
				};
				FastBufferWriter bufferWriter = __beginSendRpc(3028951864u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in direction);
				__endSendRpc(ref bufferWriter, 3028951864u, rpc, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (base.NetworkManager.ConnectedClients.TryGetValue(rpc.Receive.SenderClientId, out var value) && !(value.PlayerObject == null))
			{
				PhysicsPlayerController component = value.PlayerObject.GetComponent<PhysicsPlayerController>();
				if (!(component == null))
				{
					TryRecoverCargoServer(component);
				}
			}
		}

		internal bool TryRecoverCargoServer(PhysicsPlayerController player)
		{
			ResolveCargo();
			if (!base.IsServer || IsDead || player == null || cargo == null || !cargo.IsSpawned || !HaystackDirector.IsPlayerWithinTrustedReach(player, CargoPosition, 3.1f))
			{
				return false;
			}
			HandheldItemController component = player.GetComponent<HandheldItemController>();
			PlayerVitals component2 = player.GetComponent<PlayerVitals>();
			if (component == null || component2 == null || component2.IsDead || component2.IsDowned)
			{
				return false;
			}
			HayPiecePickup hayPiecePickup = cargo;
			if (hayPiecePickup.IsNeedle)
			{
				director?.NoteBirdDroppedNeedleServer();
			}
			hayPiecePickup.ReleaseFromBirdServer(Vector3.zero);
			string result;
			bool num;
			if (!hayPiecePickup.IsNeedle || !(director != null) || director.PileMode != SearchPileMode.NeedleInHay)
			{
				if (hayPiecePickup.TryPickupWithHandServer(component, HandSide.Right, out result))
				{
					goto IL_0113;
				}
				num = hayPiecePickup.TryPickupWithHandServer(component, HandSide.Left, out result);
			}
			else
			{
				num = director.TryCollectNeedleServer(player.OwnerClientId, hayPiecePickup, out result);
			}
			if (!num)
			{
				hayPiecePickup.BeginBirdCarryServer(this);
				return false;
			}
			goto IL_0113;
			IL_0113:
			cargo = null;
			cargoId.Value = ulong.MaxValue;
			timedNeedle = false;
			target = null;
			ReturnToOrbit();
			return true;
		}

		internal bool BelongsTo(HaystackDirector owner)
		{
			return director == owner;
		}

		internal bool IsTargeting(HayPiecePickup item)
		{
			if (target == item)
			{
				if (phase.Value != BirdFlightPhase.Approaching)
				{
					return phase.Value == BirdFlightPhase.Swooping;
				}
				return true;
			}
			return false;
		}

		internal void Configure(HaystackDirector owner, Bounds bounds, int routeSeed, BirdFlightSpace space)
		{
			director = owner;
			mapBounds = bounds;
			routeRandom = new System.Random(routeSeed);
			terrains = Terrain.activeTerrains;
			flightSpace = space;
			cruiseHeight = Mathf.Lerp(6f, 9f, (float)routeRandom.NextDouble());
			heightPhase = (float)routeRandom.NextDouble() * MathF.PI * 2f;
			nextRestAt = Time.time + Mathf.Lerp(70f, 130f, (float)routeRandom.NextDouble());
			PickRoamingDestination();
		}

		bool IAnimalToolTarget.ReceiveToolStrikeServer(HayTool tool, Vector3 point, Vector3 direction, Vector3 origin)
		{
			if (!base.IsSpawned || !base.IsServer || IsDead || !AnimalToolCombat.IsWeapon(tool))
			{
				return false;
			}
			KillServer(AnimalToolCombat.Impulse(tool, direction));
			PlayToolStrikeFeedbackRpc(point);
			return true;
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server, Delivery = RpcDelivery.Unreliable)]
		private void PlayToolStrikeFeedbackRpc(Vector3 point)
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
				FastBufferWriter bufferWriter = __beginSendRpc(48953661u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in point);
				__endSendRpc(ref bufferWriter, 48953661u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				GameplayVfxRouter.PlayWildlifeDamage(base.transform, point, lethal: true);
			}
		}

		void ILivingExplosionReceiver.ReceiveExplosionServer(Vector3 origin)
		{
			KillServer((base.transform.position - origin).normalized * 9f + Vector3.up * 3f);
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetFlock()
		{
			Flock.Clear();
		}

		private Vector3 FlockSeparation()
		{
			Vector3 zero = Vector3.zero;
			foreach (BirdAgent item in Flock)
			{
				if (item == null || item == this || item.IsDead || item.phase.Value == BirdFlightPhase.Grounded)
				{
					continue;
				}
				Vector3 vector = base.transform.position - item.transform.position;
				float magnitude = vector.magnitude;
				if (!(magnitude >= 5f))
				{
					if (magnitude < 0.01f)
					{
						vector = ((GetInstanceID() < item.GetInstanceID()) ? Vector3.right : Vector3.left) * 0.01f;
					}
					zero += vector.normalized * (1f - magnitude / 5f);
				}
			}
			return zero;
		}

		private bool LandingSpotTaken(Vector3 point)
		{
			foreach (BirdAgent item in Flock)
			{
				if (item != null && item != this)
				{
					BirdFlightPhase value = item.phase.Value;
					if ((value == BirdFlightPhase.Landing || value == BirdFlightPhase.Grounded) && Vector3.ProjectOnPlane(item.landingPoint - point, Vector3.up).sqrMagnitude < 9f)
					{
						return true;
					}
				}
			}
			return false;
		}

		public override void OnNetworkSpawn()
		{
			if (base.IsServer && !Flock.Contains(this))
			{
				Flock.Add(this);
			}
			LivingExplosionDamage.Register(this);
			body = GetComponent<Rigidbody>();
			body.isKinematic = !base.IsServer || !IsDead;
			body.useGravity = IsDead;
			lastPosition = base.transform.position;
			phaseStarted = Time.time;
			NetworkVariable<BirdFlightPhase> networkVariable = phase;
			networkVariable.OnValueChanged = (NetworkVariable<BirdFlightPhase>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<BirdFlightPhase>.OnValueChangedDelegate(OnPhaseChanged));
			NetworkVariable<ulong> networkVariable2 = cargoId;
			networkVariable2.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Combine(networkVariable2.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(OnCargoChanged));
			if (animator != null && flap != null)
			{
				animator.applyRootMotion = false;
				animationGraph = PlayableGraph.Create("Bird wing flap");
				AnimationPlayableOutput output = AnimationPlayableOutput.Create(animationGraph, "Wings", animator);
				flapPlayable = AnimationClipPlayable.Create(animationGraph, flap);
				output.SetSourcePlayable(flapPlayable);
				flapPlayable.SetTime((double)(base.NetworkObjectId % 11) * 0.071);
				animationGraph.Play();
			}
			OnPhaseChanged(phase.Value, phase.Value);
			CacheLandingRig();
		}

		public override void OnNetworkDespawn()
		{
			Flock.Remove(this);
			LivingExplosionDamage.Unregister(this);
			if (base.IsServer)
			{
				DropCargoServer();
			}
			else if (cargo != null)
			{
				cargo.SetBirdCarrierPresentation(null);
			}
			NetworkVariable<BirdFlightPhase> networkVariable = phase;
			networkVariable.OnValueChanged = (NetworkVariable<BirdFlightPhase>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<BirdFlightPhase>.OnValueChangedDelegate(OnPhaseChanged));
			NetworkVariable<ulong> networkVariable2 = cargoId;
			networkVariable2.OnValueChanged = (NetworkVariable<ulong>.OnValueChangedDelegate)Delegate.Remove(networkVariable2.OnValueChanged, new NetworkVariable<ulong>.OnValueChangedDelegate(OnCargoChanged));
			if (animationGraph.IsValid())
			{
				animationGraph.Destroy();
			}
		}

		public override void OnDestroy()
		{
			Flock.Remove(this);
			try
			{
				if (animationGraph.IsValid())
				{
					animationGraph.Destroy();
				}
			}
			finally
			{
				base.OnDestroy();
			}
		}

		private void OnCargoChanged(ulong previous, ulong current)
		{
			if (cargo != null)
			{
				cargo.SetBirdCarrierPresentation(null);
			}
			cargo = null;
			ResolveCargo();
		}

		private void ResolveCargo()
		{
			if (cargoId.Value != ulong.MaxValue && !(cargo != null) && !(base.NetworkManager == null) && base.NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(cargoId.Value, out var value))
			{
				cargo = value.GetComponent<HayPiecePickup>();
				if (cargo != null)
				{
					cargo.SetBirdCarrierPresentation(this);
				}
			}
		}

		private void OnPhaseChanged(BirdFlightPhase previous, BirdFlightPhase current)
		{
			localPhaseStarted = Time.time;
			if (current == BirdFlightPhase.Grounded)
			{
				lastGroundHop = 0;
				PlayGroundDust();
			}
			if (body == null)
			{
				return;
			}
			body.isKinematic = !base.IsServer || current != BirdFlightPhase.Dead;
			body.useGravity = current == BirdFlightPhase.Dead;
			if (current == BirdFlightPhase.Dead)
			{
				deadAt = Time.time;
				if (animationGraph.IsValid())
				{
					flapPlayable.SetSpeed(0.0);
				}
			}
		}

		private bool TickCarrotLureServer()
		{
			if (!CarrotFindItem.TryFindLure(body.position, ref carrotTarget, ref nextCarrotScan, out var point, out var carried))
			{
				return false;
			}
			if (phase.Value != BirdFlightPhase.Circling)
			{
				ReturnToOrbit();
			}
			if (!carried)
			{
				carrotTarget.AnimalArrivedServer(body.position);
			}
			Vector3 vector = point + Vector3.up * (carried ? 1.4f : 0.4f);
			if ((vector - body.position).sqrMagnitude < 1f)
			{
				vector += new Vector3(Mathf.Sin(Time.time + heightPhase), 0.15f, Mathf.Cos(Time.time + heightPhase)) * 0.45f;
			}
			if (!PathClear(body.position, vector, null))
			{
				vector.y = flightSpace.CruiseAltitude(vector, body.position, 0.5f);
			}
			FlyToward(vector, (Vector3.Distance(body.position, vector) > 8f) ? 14f : 3f, 180f);
			return true;
		}

		private void FixedUpdate()
		{
			if (!base.IsServer || !base.IsSpawned || body == null)
			{
				return;
			}
			if (director == null || !director.IsSpawned)
			{
				DropCargoServer();
				RuntimeNetworkSpawner.DespawnServer(base.NetworkObject);
			}
			else
			{
				if (flightSpace == null)
				{
					return;
				}
				if (IsDead)
				{
					SettleDeadBird();
					if (Time.time - deadAt > 7f)
					{
						RuntimeNetworkSpawner.DespawnServer(base.NetworkObject);
					}
					return;
				}
				if (BirdFlockRuntime.StayAway && phase.Value != BirdFlightPhase.Retreating)
				{
					RetreatServer();
				}
				if (timedNeedle && Time.time - cargoStolenAt >= 90f)
				{
					DropCargoServer(automaticReturn: true);
				}
				if (FullGameFeatures.Enabled && cargoId.Value != ulong.MaxValue && Time.time - cargoStolenAt >= 4f)
				{
					ResolveCargo();
					if (cargo != null && cargo.IsNeedle)
					{
						DropCargoServer();
					}
				}
				if (TryEscapeObstacleOverlap())
				{
					ResolveCargo();
					if (cargo != null)
					{
						cargo.FollowBirdServer(this);
					}
				}
				else
				{
					if (!BirdFlockRuntime.StayAway && phase.Value != BirdFlightPhase.Carrying && TickCarrotLureServer())
					{
						return;
					}
					if (phase.Value == BirdFlightPhase.Landing || phase.Value == BirdFlightPhase.Grounded || phase.Value == BirdFlightPhase.TakingOff)
					{
						TickGroundVisit();
						ResolveCargo();
						if (cargo != null)
						{
							cargo.FollowBirdServer(this);
						}
						return;
					}
					if (phase.Value == BirdFlightPhase.Retreating)
					{
						Vector3 point = flightSpace.PlayArea.Clamp(flightSpace.PlayArea.Center, 12f);
						point.y = flightSpace.Ground(point) + 14f;
						FlyToward(point, 21f);
						if (Time.time - phaseStarted > 3f)
						{
							RuntimeNetworkSpawner.DespawnServer(base.NetworkObject);
						}
						return;
					}
					if (phase.Value == BirdFlightPhase.Approaching)
					{
						TickApproach();
					}
					else if (phase.Value == BirdFlightPhase.Swooping)
					{
						TickSwoop();
					}
					else if (phase.Value == BirdFlightPhase.Carrying)
					{
						if (timedNeedle)
						{
							if (flightSpace.IsDropColumn(CargoPosition) && ClearDropColumn(CargoPosition))
							{
								safeNeedleDrop = CargoPosition;
							}
							if (Time.time >= needleReleaseAt - 12f && TryBeginLanding())
							{
								return;
							}
						}
						else if (Time.time >= nextRestAt && TryBeginLanding())
						{
							return;
						}
						TickCargoRoaming();
					}
					else if (Time.time < nextRestAt || !TryBeginLanding())
					{
						TickRoaming();
					}
					ResolveCargo();
					if (cargo != null)
					{
						cargo.FollowBirdServer(this);
					}
					else if (phase.Value == BirdFlightPhase.Carrying)
					{
						ReturnToOrbit();
					}
				}
			}
		}

		internal bool TryBeginSwoopServer(HayPiecePickup valuable)
		{
			if (!base.IsServer || !CanSwoop || BirdFlockRuntime.StayAway || valuable == null || !valuable.IsHeld)
			{
				return false;
			}
			if (!BirdFlockRuntime.HasOpenSky(valuable))
			{
				return false;
			}
			target = valuable;
			targetsInventoryNeedle = false;
			targetHolder = valuable.HolderClientId;
			phase.Value = BirdFlightPhase.Approaching;
			phaseStarted = Time.time;
			return true;
		}

		private void BeginFinalSwoop()
		{
			swoopStart = base.transform.position;
			swoopDeparture = base.transform.forward;
			phase.Value = BirdFlightPhase.Swooping;
			phaseStarted = Time.time;
		}

		private bool TargetStillAvailable()
		{
			if (!targetsInventoryNeedle)
			{
				if (target != null && target.IsSpawned && target.IsHeld && target.HolderClientId == targetHolder && BirdFlockRuntime.HolderIsAlive(target))
				{
					return BirdFlockRuntime.HasOpenSky(target);
				}
				return false;
			}
			if (BirdFlockRuntime.InventoryNeedleAvailable(targetHolder))
			{
				return BirdFlockRuntime.InventoryNeedleHasSky(targetHolder);
			}
			return false;
		}

		private void TickApproach()
		{
			if (!TargetStillAvailable() || !TheftGoesAhead || Time.time - phaseStarted > 60f)
			{
				ReturnToOrbit();
				return;
			}
			float num = Vector3.Distance(base.transform.position, TheftTargetPosition);
			if (num <= 38f && TheftIsDue && HasClearTheftApproach && SwoopRouteClear())
			{
				BeginFinalSwoop();
				return;
			}
			Vector3 theftTargetPosition = TheftTargetPosition;
			theftTargetPosition.y = flightSpace.CruiseAltitude(theftTargetPosition, base.transform.position, 0.5f);
			if (num < 14f)
			{
				float f = Time.time * 0.7f + heightPhase;
				theftTargetPosition += new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * 8f;
			}
			FlyToward(theftTargetPosition, (num > 24f) ? 24f : 7f, 125f);
		}

		private bool SwoopRouteClear()
		{
			Vector3 vector = base.transform.position;
			Vector3 vector2 = TheftTargetPosition + Vector3.up * 0.3f - base.transform.forward * 0.18f;
			for (int i = 1; i <= 16; i++)
			{
				Vector3 vector3 = BirdTheftPolicy.SwoopPoint(base.transform.position, base.transform.forward, vector2, (float)i / 16f);
				if (!PathClear(vector, vector3, target))
				{
					return false;
				}
				vector = vector3;
			}
			return true;
		}

		private void TickSwoop()
		{
			if (!TargetStillAvailable() || !HasClearTheftApproach)
			{
				ReturnToOrbit();
				return;
			}
			float num = (Time.time - phaseStarted) / 1.35f;
			Vector3 vector = TheftTargetPosition + Vector3.up * 0.3f - base.transform.forward * 0.18f;
			Vector3 vector2 = BirdTheftPolicy.SwoopPoint(swoopStart, swoopDeparture, vector, num);
			if (!PathClear(base.transform.position, vector2, target))
			{
				ReturnToOrbit();
				return;
			}
			Move(vector2, 180f);
			if (!(num < 1f))
			{
				bool flag = BirdTheftPolicy.HasTimedReturn(TheftTargetIsNeedle, director.PileMode);
				bool flag2 = TryFindDropColumn(TheftTargetPosition, out var result);
				HayPiecePickup stolen;
				if (flag && !flag2)
				{
					ReturnToOrbit();
				}
				else if (Vector3.Distance(CargoPosition, TheftTargetPosition) < 0.8f && (targetsInventoryNeedle ? director.TryStealInventoryNeedleServer(this, targetHolder, out stolen) : director.TryStealBirdValuableServer(this, target, out stolen)))
				{
					cargoId.Value = stolen.NetworkObjectId;
					cargo = stolen;
					BirdFlockRuntime.NotifyStolen(targetHolder);
					timedNeedle = flag;
					cargoStolenAt = Time.time;
					safeNeedleDrop = result;
					needleReleaseAt = Time.time + Mathf.Lerp(55f, 85f, (float)routeRandom.NextDouble());
					phase.Value = BirdFlightPhase.Carrying;
					phaseStarted = Time.time;
					target = null;
					targetsInventoryNeedle = false;
					nextRestAt = Time.time + Mathf.Lerp(70f, 130f, (float)routeRandom.NextDouble());
					PickCargoDestination();
				}
				else
				{
					ReturnToOrbit();
				}
			}
		}

		private void ReturnToOrbit()
		{
			target = null;
			targetsInventoryNeedle = false;
			phase.Value = BirdFlightPhase.Circling;
			phaseStarted = Time.time;
			PickRoamingDestination();
		}

		private void PickCargoDestination()
		{
			float num = float.NegativeInfinity;
			Vector3 normalized = Vector3.ProjectOnPlane(base.transform.forward, Vector3.up).normalized;
			for (int i = 0; i < 24; i++)
			{
				float f = (float)routeRandom.NextDouble() * MathF.PI * 2f;
				float num2 = Mathf.Sqrt((float)routeRandom.NextDouble()) * Mathf.Max(0f, flightSpace.PlayArea.Radius - 12f);
				Vector3 vector = flightSpace.PlayArea.Center + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * num2;
				vector.y = flightSpace.Ground(vector) + 5f;
				if (flightSpace.Clear(vector, vector))
				{
					Vector3 vector2 = Vector3.ProjectOnPlane(vector - base.transform.position, Vector3.up);
					float num3 = Mathf.Min(vector2.magnitude, 50f) / 25f + Vector3.Dot(normalized, vector2.normalized);
					if (!(num3 <= num))
					{
						num = num3;
						cargoDestination = vector;
					}
				}
			}
			if (float.IsNegativeInfinity(num))
			{
				cargoDestination = flightSpace.PlayArea.Clamp(base.transform.position, 15f);
			}
			nextCargoDestinationAt = Time.time + Mathf.Clamp(Vector3.Distance(base.transform.position, cargoDestination) / 5f, 8f, 25f);
		}

		private void TickCargoRoaming()
		{
			if (Vector3.ProjectOnPlane(cargoDestination - base.transform.position, Vector3.up).sqrMagnitude < 64f || Time.time >= nextCargoDestinationAt)
			{
				PickCargoDestination();
			}
			Vector3 normalized = Vector3.ProjectOnPlane(cargoDestination - base.transform.position, Vector3.up).normalized;
			Vector3 vector = base.transform.position + normalized * 8f;
			Vector3 point = vector;
			point.y = Mathf.Max(flightSpace.Ground(base.transform.position), flightSpace.Ground(vector)) + 5f + Mathf.Sin(Time.time * 0.37f + heightPhase) * 0.35f;
			FlyToward(point, BirdTheftPolicy.CargoFlightSpeed(Time.time - cargoStolenAt, cargo != null && cargo.IsNeedle), 95f);
		}

		private void PickRoamingDestination()
		{
			roamingDestination = BirdRoaming.NextDestination(mapBounds, base.transform.position, base.transform.forward, routeRandom);
			if (++roamingLeg % 2 == 0 && base.NetworkManager != null && base.NetworkManager.ConnectedClientsList.Count > 0)
			{
				NetworkObject playerObject = base.NetworkManager.ConnectedClientsList[routeRandom.Next(base.NetworkManager.ConnectedClientsList.Count)].PlayerObject;
				if (playerObject != null)
				{
					float f = (float)routeRandom.NextDouble() * MathF.PI * 2f;
					roamingDestination = playerObject.transform.position + new Vector3(Mathf.Sin(f), 0f, Mathf.Cos(f)) * 24f;
				}
			}
			roamingDestination = flightSpace.PlayArea.Clamp(roamingDestination, 8f);
			cruiseSpeed = Mathf.Lerp(10f, 14f, (float)routeRandom.NextDouble());
			nextDestinationAt = Time.time + Vector3.Distance(base.transform.position, roamingDestination) / cruiseSpeed * 1.5f + 8f;
		}

		private void TickRoaming()
		{
			if (Vector3.ProjectOnPlane(roamingDestination - base.transform.position, Vector3.up).sqrMagnitude < 484f || Time.time >= nextDestinationAt)
			{
				PickRoamingDestination();
			}
			Vector3 vector = roamingDestination;
			Vector3 ahead = base.transform.position + Vector3.ProjectOnPlane(base.transform.forward, Vector3.up).normalized * 30f;
			vector.y = flightSpace.CruiseAltitude(base.transform.position, ahead, cruiseHeight - 6f) + Mathf.Sin(Time.time * 0.37f + heightPhase) * 0.35f;
			Vector3 normalized = Vector3.ProjectOnPlane(vector - base.transform.position, Vector3.up).normalized;
			vector.x = base.transform.position.x + normalized.x * 12f;
			vector.z = base.transform.position.z + normalized.z * 12f;
			FlyToward(vector, cruiseSpeed, 38f);
		}

		private void FlyToward(Vector3 point, float speed, float turnSpeed = 115f)
		{
			Vector3 vector = point - base.transform.position;
			if (vector.sqrMagnitude < 0.001f)
			{
				return;
			}
			Vector3 vector2 = Vector3.ProjectOnPlane(vector, Vector3.up);
			float num = BirdRoaming.GroundHeight(terrains, base.transform.position, mapBounds.min.y);
			Vector3 direction = vector2.normalized * Mathf.Min(10f, vector2.magnitude);
			BirdFlightPhase value = phase.Value;
			if (value == BirdFlightPhase.Circling || value == BirdFlightPhase.Retreating || value == BirdFlightPhase.Carrying || value == BirdFlightPhase.TakingOff)
			{
				direction += FlockSeparation() * 8f;
			}
			direction.y = Mathf.Max(point.y, num + 4f) - base.transform.position.y;
			Vector3 fallback = BirdRoaming.CruiseDirection(direction, base.transform.forward);
			Vector3 vector3 = Vector3.RotateTowards(BirdRoaming.CruiseDirection(base.transform.forward, fallback), fallback, turnSpeed * (MathF.PI / 180f) * Time.fixedDeltaTime, 0f);
			Vector3 vector4 = base.transform.position + vector3 * speed * Time.fixedDeltaTime;
			float num2 = Mathf.Max(4f, speed * 1.5f);
			if (!PathClear(base.transform.position, base.transform.position + vector3 * num2, null))
			{
				bool flag = false;
				float[] avoidanceAngles = AvoidanceAngles;
				for (int i = 0; i < avoidanceAngles.Length; i++)
				{
					Vector3 vector5 = Quaternion.AngleAxis(avoidanceAngles[i], Vector3.up) * BirdRoaming.CruiseDirection(new Vector3(vector3.x, Mathf.Max(0.2f, vector3.y), vector3.z), fallback);
					if (PathClear(base.transform.position, base.transform.position + vector5 * num2, null))
					{
						Vector3 vector6 = Vector3.RotateTowards(BirdRoaming.CruiseDirection(base.transform.forward, vector5), vector5, turnSpeed * (MathF.PI / 180f) * Time.fixedDeltaTime, 0f);
						vector4 = base.transform.position + vector6 * speed * Time.fixedDeltaTime;
						if (PathClear(base.transform.position, vector4 + vector6, null))
						{
							flag = true;
							break;
						}
					}
				}
				if (!flag)
				{
					Vector3 vector7 = body.position + Vector3.up * speed * Time.fixedDeltaTime;
					if (PathClear(body.position, vector7, null))
					{
						Move(vector7, 900f);
						return;
					}
					body.MoveRotation(Quaternion.AngleAxis(turnSpeed * Time.fixedDeltaTime, Vector3.up) * base.transform.rotation);
					velocity = Vector3.zero;
					return;
				}
			}
			if (PathClear(base.transform.position, vector4, null))
			{
				Move(vector4, turnSpeed);
			}
		}

		private bool PathClear(Vector3 from, Vector3 to, HayPiecePickup ignored, PigNpcItem escapingPig = null, bool escaping = false)
		{
			if (flightSpace != null && !flightSpace.Clear(from, to, 1f, escaping))
			{
				return false;
			}
			Vector3 vector = to - from;
			float magnitude = vector.magnitude;
			if (magnitude < 0.0001f)
			{
				return true;
			}
			int num = Physics.SphereCastNonAlloc(from, NavigationRadius, vector / magnitude, pathHits, magnitude, -1, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num; i++)
			{
				Collider collider = pathHits[i].collider;
				if (collider == null || collider.attachedRigidbody == body || collider.GetComponentInParent<BirdAgent>() != null || BirdRoaming.IsPlayerBoundary(collider) || (targetsInventoryNeedle && collider.GetComponentInParent<PhysicsPlayerController>()?.OwnerClientId == targetHolder) || (ignored != null && (collider.GetComponentInParent<HayPiecePickup>() == ignored || collider.GetComponentInParent<PhysicsPlayerController>()?.OwnerClientId == ignored.HolderClientId)) || (cargo != null && collider.GetComponentInParent<HayPiecePickup>() == cargo) || (escaping && BirdFlightSpace.IsLeavingBounds(collider.bounds, from, to, NavigationRadius)))
				{
					continue;
				}
				PigNpcItem componentInParent = collider.GetComponentInParent<PigNpcItem>();
				if (componentInParent != null)
				{
					if (!(componentInParent == escapingPig) && !componentInParent.IsThrownProjectileServer)
					{
						return false;
					}
				}
				else if (!(collider.attachedRigidbody != null) || collider.attachedRigidbody.isKinematic || !(collider.attachedRigidbody.linearVelocity.sqrMagnitude > 9f) || (!(collider.GetComponentInParent<HandheldItem>() != null) && !(collider.GetComponentInParent<GrabbableBody>() != null)))
				{
					return false;
				}
			}
			return num < pathHits.Length;
		}

		private void Move(Vector3 position, float turnSpeed)
		{
			if (flightSpace != null && !IsDead)
			{
				position = flightSpace.PlayArea.Clamp(position, 1.5f);
			}
			Vector3 vector = position - base.transform.position;
			if (vector.sqrMagnitude > 1E-06f)
			{
				body.MoveRotation(Quaternion.RotateTowards(base.transform.rotation, Quaternion.LookRotation(vector.normalized, Vector3.up), turnSpeed * Time.fixedDeltaTime));
			}
			velocity = vector / Time.fixedDeltaTime;
			body.MovePosition(position);
		}

		internal void RetreatServer()
		{
			if (base.IsServer && !IsDead && phase.Value != BirdFlightPhase.Retreating)
			{
				DropCargoServer();
				target = null;
				phase.Value = BirdFlightPhase.Retreating;
				phaseStarted = Time.time;
			}
		}

		private bool ClearDropColumn(Vector3 point)
		{
			Vector3 vector = new Vector3(point.x, flightSpace.Ground(point) + 0.75f, point.z);
			return PathClear(vector, vector + Vector3.up * 60f, target);
		}

		private bool TryFindDropColumn(Vector3 preferred, out Vector3 result)
		{
			result = default;
			if (flightSpace == null)
			{
				return false;
			}
			for (int i = 0; i < 96; i++)
			{
				float f = (float)i * 2.399963f;
				float num = ((i == 0) ? 0f : (4f * Mathf.Sqrt(i)));
				Vector3 point = preferred + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * num;
				point = flightSpace.PlayArea.Clamp(point, 10f);
				point.y = flightSpace.Ground(point) + 5f;
				if (flightSpace.IsDropColumn(point) && ClearDropColumn(point) && !LandingSpotTaken(point))
				{
					result = point;
					return true;
				}
			}
			result = default;
			return false;
		}

		private void DropCargoServer(bool automaticReturn = false)
		{
			if (!base.IsServer)
			{
				return;
			}
			ResolveCargo();
			if (cargo != null && cargo.IsSpawned)
			{
				if (cargo.IsNeedle)
				{
					HaystackDirector.ActiveServerDirector?.NoteBirdDroppedNeedleServer();
				}
				if (timedNeedle && (automaticReturn || director == null || !director.IsSpawned || flightSpace == null || !flightSpace.IsDropColumn(CargoPosition)))
				{
					cargo.ReturnFromBirdServer(safeNeedleDrop);
				}
				else
				{
					cargo.ReleaseFromBirdServer(Vector3.ClampMagnitude(velocity, 4f));
				}
			}
			cargo = null;
			timedNeedle = false;
			if (base.IsSpawned)
			{
				cargoId.Value = ulong.MaxValue;
			}
		}

		private void OnCollisionEnter(Collision collision)
		{
			if (!base.IsServer || IsDead || collision.rigidbody == null || collision.rigidbody.isKinematic)
			{
				return;
			}
			HandheldItem componentInParent = collision.collider.GetComponentInParent<HandheldItem>();
			if (!(componentInParent is PigNpcItem { IsThrownProjectileServer: false }))
			{
				GrabbableBody componentInParent2 = collision.collider.GetComponentInParent<GrabbableBody>();
				if ((!(componentInParent == null) || !(componentInParent2 == null)) && (!(componentInParent != null) || (!componentInParent.IsHeld && !(componentInParent == cargo))) && (!(componentInParent2 != null) || componentInParent2.ActiveReservationCount <= 0) && (!(collision.relativeVelocity.sqrMagnitude < 1f) || !(collision.rigidbody.linearVelocity.sqrMagnitude < 1f)))
				{
					KillServer(collision.rigidbody.linearVelocity);
				}
			}
		}

		internal void KillServer(Vector3 impulse)
		{
			if (base.IsServer && !IsDead)
			{
				DropCargoServer();
				target = null;
				phase.Value = BirdFlightPhase.Dead;
				body.isKinematic = false;
				body.useGravity = true;
				body.linearVelocity = velocity * 0.45f + Vector3.ClampMagnitude(impulse, 9f) * 0.35f;
				body.angularVelocity = new Vector3(3f, 1.2f, 4f);
				deadAt = Time.time;
			}
		}

		private void LateUpdate()
		{
			if (!base.IsSpawned)
			{
				return;
			}
			ResolveCargo();
			if (!base.IsServer && cargo != null)
			{
				cargo.transform.SetPositionAndRotation(CargoPosition, CargoRotation);
			}
			Vector3 vector = (base.transform.position - lastPosition) / Mathf.Max(0.0001f, Time.deltaTime);
			lastPosition = base.transform.position;
			if (!IsDead && visual != null)
			{
				float b = Mathf.Clamp((0f - Vector3.Dot(base.transform.right, vector.normalized)) * 50f, -28f, 28f);
				bank = Mathf.Lerp(bank, b, 1f - Mathf.Exp(-6f * Time.deltaTime));
				visual.localRotation = Quaternion.Euler(0f, 0f, bank);
			}
			if (animationGraph.IsValid() && !IsDead)
			{
				flapPlayable.SetSpeed((phase.Value == BirdFlightPhase.Swooping || phase.Value == BirdFlightPhase.TakingOff) ? 10.5f : 7.5f);
				if (flap.length > 0f && flapPlayable.GetTime() > (double)flap.length)
				{
					flapPlayable.SetTime(flapPlayable.GetTime() % (double)flap.length);
				}
			}
			UpdateLandingPresentation();
			if (IsDead && visual != null)
			{
				visual.localScale = Vector3.one * Mathf.Clamp01((7f - (Time.time - deadAt)) / 0.7f);
			}
		}

		protected override void __initializeVariables()
		{
			if (phase == null)
			{
				throw new Exception("BirdAgent.phase cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			phase.Initialize(this);
			__nameNetworkVariable(phase, "phase");
			NetworkVariableFields.Add(phase);
			if (cargoId == null)
			{
				throw new Exception("BirdAgent.cargoId cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			cargoId.Initialize(this);
			__nameNetworkVariable(cargoId, "cargoId");
			NetworkVariableFields.Add(cargoId);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(528859183u, __rpc_handler_528859183, "PlayGroundDustRpc", RpcInvokePermission.Everyone);
			__registerRpc(3028951864u, __rpc_handler_3028951864, "RecoverCargoRpc", RpcInvokePermission.Everyone);
			__registerRpc(48953661u, __rpc_handler_48953661, "PlayToolStrikeFeedbackRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_528859183(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((BirdAgent)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((BirdAgent)target).PlayGroundDustRpc();
				((BirdAgent)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3028951864(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				RpcParams ext = rpcParams.Ext;
				((BirdAgent)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((BirdAgent)target).RecoverCargoRpc(value, ext);
				((BirdAgent)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_48953661(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				((BirdAgent)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((BirdAgent)target).PlayToolStrikeFeedbackRpc(value);
				((BirdAgent)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "BirdAgent";
		}
	}
}
