using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[DefaultExecutionOrder(120)]
	[RequireComponent(typeof(NetworkObject))]
	public sealed class ProceduralCrewLocomotion : NetworkBehaviour
	{
		private struct BoneChain
		{
			public bool WheelbarrowReachLocked;

			public Transform Upper;

			public Transform Lower;

			public Transform End;

			public float UpperLength;

			public float LowerLength;

			public Quaternion EndRestOffset;

			public Quaternion EndLowerOffset;

			public bool Valid;

			public float Reach => UpperLength + LowerLength;
		}

		private const float SeatedLeanDegrees = 4f;

		private const float SeatedLookYawClamp = 75f;

		private bool benchSeated;

		private static readonly HashSet<ProceduralCrewLocomotion> ActiveLocomotions = new HashSet<ProceduralCrewLocomotion>();

		public const string ArmsRendererNodeName = "Crew Arms";

		[Header("References")]
		[Tooltip("Animator of the imported character; used only for its humanoid bone map.")]
		[SerializeField]
		private Animator animator;

		[SerializeField]
		private PhysicsPlayerController player;

		[Tooltip("Arms-only skinned renderer; never drawn here, it is the mesh source the first-person viewmodel clones from.")]
		[SerializeField]
		private SkinnedMeshRenderer armsRenderer;

		[Header("Gait")]
		[Tooltip("Metres one full step covers at walking pace; speed over this drives the cycle.")]
		[SerializeField]
		[Min(0.2f)]
		private float strideLength = 1.35f;

		[SerializeField]
		[Min(0f)]
		private float strideHalf = 0.38f;

		[SerializeField]
		[Min(0f)]
		private float stepHeight = 0.22f;

		[SerializeField]
		[Min(0f)]
		private float hipBobAmount = 0.055f;

		[SerializeField]
		[Min(0f)]
		private float hipSwayDegrees = 4f;

		[SerializeField]
		[Min(0f)]
		private float leanDegreesPerSpeed = 1.6f;

		[SerializeField]
		[Min(0f)]
		private float armSwingAmount = 0.3f;

		[SerializeField]
		[Min(1f)]
		private float velocitySharpness = 14f;

		[Header("Pose")]
		[Tooltip("Fraction of standing hip height the hips drop while crouched.")]
		[SerializeField]
		[Range(0f, 0.9f)]
		private float crouchHipDrop = 0.44f;

		[SerializeField]
		[Range(0f, 40f)]
		private float crouchHunchDegrees = 18f;

		[SerializeField]
		[Range(0f, 80f)]
		private float headPitchClamp = 45f;

		[SerializeField]
		[Range(0f, 1f)]
		private float headLookWeight = 0.75f;

		[Header("Idle Life")]
		[SerializeField]
		[Min(0f)]
		private float breathAmount = 0.012f;

		[SerializeField]
		[Min(0.01f)]
		private float breathRate = 0.24f;

		[SerializeField]
		[Min(0f)]
		private float weightShiftAmount = 0.026f;

		[SerializeField]
		[Min(0f)]
		private float idleHandWander = 0.015f;

		[Header("Reach")]
		[Tooltip("Safety ceiling above the real grab tether. It is deliberately high enough that a remote arm keeps following its grip until the server disconnects it.")]
		[SerializeField]
		[Range(1f, 16f)]
		private float maxArmReachScale = 12f;

		[Tooltip("Distance from the wrist pivot to the visual middle of the mitt; grab goals are pulled back by this so the palm lands on the grip point.")]
		[SerializeField]
		[Min(0f)]
		private float palmCenterOffset = 0.15f;

		[Tooltip("Must match PhysicsPlayerController.sprintSpeed; it has no public accessor.")]
		[SerializeField]
		[Min(0.1f)]
		private float sprintSpeed = 6f;

		private TwoHandGrabController grabs;

		private HandheldItemController handheldItems;
        private HayPiecePickup lastBroadcastLeftHay;
        private HayPiecePickup lastBroadcastRightHay;
        private float broadcastPullUntil;

        private bool TrackBroadcastHay(HandSide side, ref HayPiecePickup previous)
        {
            var hay = handheldItems ? handheldItems.GetHeldItem(side) as HayPiecePickup : null;
            bool pulled = hay && hay != previous && !hay.IsNeedle;
            previous = hay;
            if (pulled)
                GameplayVfxRouter.Play(GameplayVfxEvent.PickupChaff, hay.transform.position, Vector3.up, .8f);
            return pulled;
        }

		private HumanCraneController humanCrane;

		private CrewRagdoll ragdoll;

		private IHandIkGoalSource replicatedGoals;

		private SkinnedMeshRenderer bodyRenderer;

		private Transform[] restBones;

		private Vector3[] restLocalPositions;

		private Quaternion[] restLocalRotations;

		private RescueCrewHangMotion rescueHangMotion;

		private Transform hips;

		private Transform spine;

		private Transform head;

		private BoneChain leftLeg;

		private BoneChain rightLeg;

		private BoneChain leftArm;

		private BoneChain rightArm;

		private Vector3 hipsRestOffset;

		private Quaternion hipsRestRotation;

		private Quaternion spineRestRotation;

		private Vector3 spineRestOffset;

		private Quaternion headRestRotation;

		private Vector3 leftFootRestOffset;

		private Vector3 rightFootRestOffset;

		private Vector3 leftHandRestOffset;

		private Vector3 rightHandRestOffset;

		private bool runtimeActive;

		private bool rigReady;

		private bool rigChecked;

		private float gaitPhase;

		private float gaitLevel;

		private int lastFootPlantHalfCycle;

		private bool footPlantPhasePrimed;

		private bool landingStatePrimed;

		private bool wasSolverGrounded;

		private float crouchBlend;

		private float crouchEase;

		private float crouchDropWorld;

		private float airborneBlend;

		private float leftGoalBlend;

		private float rightGoalBlend;

		private Vector3 smoothedVelocity;

		private Vector3 lastSampledPosition;

		private bool hasSampledPosition;

		private Vector3 leftFootSmoothed;

		private Vector3 rightFootSmoothed;

		private Vector3 leftHandSmoothed;

		private Vector3 rightHandSmoothed;

		private bool endEffectorsPrimed;

		private bool wasRagdolling;

		private float beePanicUntil;

		private float reviveGestureStartedAt = float.NegativeInfinity;

		private float reviveGestureUntil = float.NegativeInfinity;

		private float damageRecoilStartedAt = float.NegativeInfinity;

		private float damageRecoilUntil = float.NegativeInfinity;

		private Vector3 damageRecoilLocalDirection = Vector3.back;

		private static readonly RaycastHit[] FootHits = new RaycastHit[64];

		private bool ridingHands;

		private Vector3 ridingLeftHand;

		private Vector3 ridingRightHand;

		private Vector3[] standingLocalPositions;

		private Quaternion[] standingLocalRotations;

		private float nextStandingPoseAt;

		internal RescueCrewHangMotion RescueHangMotion => rescueHangMotion;

		public float PalmCenterOffset => palmCenterOffset;

		internal Transform[] PoseBones => restBones;

		public event Action<HandSide, Vector3> FootPlanted;

		public event Action<Vector3, Vector3> Landed;

		private bool TrySolveBenchSeat(float deltaTime)
		{
			var rover = RecoveryViewerGiftActor.DrivenRover;
            Transform driverSeat = rover ? rover.SeatFor(player) : null;
            bool onBench = HaystackDirector.TryGetBenchSeat(player, out var bench, out var seat);
            if (hips == null || !leftLeg.Valid || !rightLeg.Valid || (!driverSeat && !onBench))
			{
				if (benchSeated)
				{
					benchSeated = false;
					ResetSolverContinuity();
				}
				return false;
			}
			if (!benchSeated)
			{
				benchSeated = true;
				ResetSolverContinuity();
				gaitLevel = 0f;
				airborneBlend = 0f;
				crouchBlend = 0f;
				crouchEase = 0f;
				crouchDropWorld = 0f;
			}
			if (driverSeat) seat = 1;
            Transform transform = driverSeat ? driverSeat : bench.transform;
			Quaternion quaternion = BenchPolicy.SeatRotation(transform.rotation);
			float num = Mathf.Sin(Time.time * breathRate * MathF.PI * 2f);
			hips.rotation = quaternion * hipsRestRotation;
			Vector3 vector = (leftLeg.Upper.position + rightLeg.Upper.position) * 0.5f;
			hips.position += transform.TransformPoint(BenchPolicy.HipJointLocal(seat)) - vector;
			float num2 = Mathf.Clamp(Mathf.DeltaAngle(quaternion.eulerAngles.y, player.ReplicatedViewYaw), -75f, 75f);
			if (spine != null)
			{
				spine.rotation = quaternion * Quaternion.Euler(4f + num * 1.1f, num2 * 0.2f, 0f) * spineRestRotation;
			}
			SolveSeatedLeg(ref leftLeg, ref leftFootSmoothed, -1f, transform, seat, quaternion, leftFootRestOffset.y, deltaTime);
			SolveSeatedLeg(ref rightLeg, ref rightFootSmoothed, 1f, transform, seat, quaternion, rightFootRestOffset.y, deltaTime);
			if (head != null && headLookWeight > 0f)
			{
				float num3 = Mathf.Clamp(NormalizePitch(player.ReplicatedViewPitch), 0f - headPitchClamp, headPitchClamp);
				head.rotation = Quaternion.AngleAxis(num2 * 0.8f, Vector3.up) * Quaternion.AngleAxis(num3 * headLookWeight, quaternion * Vector3.right) * (quaternion * headRestRotation);
			}
			Vector3 seatRoot = hips.position - quaternion * hipsRestOffset;
			SolveSeatedArm(ref leftArm, ref leftGoalBlend, ref leftHandSmoothed, HandSide.Left, leftLeg, seatRoot, quaternion, deltaTime);
			SolveSeatedArm(ref rightArm, ref rightGoalBlend, ref rightHandSmoothed, HandSide.Right, rightLeg, seatRoot, quaternion, deltaTime);
			endEffectorsPrimed = true;
			return true;
		}

		private void SolveSeatedLeg(ref BoneChain leg, ref Vector3 smoothedTarget, float sideSign, Transform bench, int seat, Quaternion seatRotation, float ankleHeight, float deltaTime)
		{
			if (leg.Valid)
			{
				Vector3 vector = bench.TransformPoint(BenchPolicy.SeatedAnkleLocal(seat, sideSign, leg.UpperLength, leg.LowerLength, Mathf.Max(0.02f, ankleHeight)));
				smoothedTarget = (endEffectorsPrimed ? Vector3.Lerp(smoothedTarget, vector, 1f - Mathf.Exp(-16f * deltaTime)) : vector);
				SolveTwoBone(ref leg, smoothedTarget, seatRotation * new Vector3(sideSign * 0.2f, 0.5f, 1f));
				leg.End.rotation = seatRotation * leg.EndRestOffset;
			}
		}

		private void SolveSeatedArm(ref BoneChain arm, ref float goalBlend, ref Vector3 smoothedTarget, HandSide side, BoneChain leg, Vector3 seatRoot, Quaternion seatRotation, float deltaTime)
		{
			if (!arm.Valid)
			{
				return;
			}
			float num = ((side == HandSide.Left) ? (-1f) : 1f);
			Vector3 vector = Vector3.Lerp(leg.Upper.position, leg.Lower.position, 0.48f) + seatRotation * new Vector3(num * 0.045f, 0.085f, 0f);
			if (goalBlend > 0.001f || (grabs != null && grabs.IsPointingPresentation(side)) || TryResolveGoal(side, firstPerson: false, out var _, out var _, out var _, out var _, out var _, out var _))
			{
				Vector3 handRestOffset = Quaternion.Inverse(seatRotation) * (vector - seatRoot);
				SolveArm(ref arm, ref goalBlend, ref smoothedTarget, handRestOffset, side, seatRoot, seatRotation, 0f, 1f, deltaTime, mounted: false);
				return;
			}
			float num2 = ((num < 0f) ? 3.1f : 27.4f);
			Vector3 vector2 = new Vector3(Mathf.PerlinNoise(num2, Time.time * 0.3f) - 0.5f, Mathf.PerlinNoise(num2 + 7.7f, Time.time * 0.23f) - 0.5f, Mathf.PerlinNoise(num2 + 15.2f, Time.time * 0.27f) - 0.5f) * idleHandWander;
			Vector3 vector3 = vector + vector2;
			smoothedTarget = (endEffectorsPrimed ? Vector3.Lerp(smoothedTarget, vector3, 1f - Mathf.Exp(-18f * deltaTime)) : vector3);
			Vector3 seatedElbowPole = BenchPolicy.SeatedElbowPole;
			SolveTwoBone(ref arm, smoothedTarget, seatRotation * new Vector3(num * seatedElbowPole.x, seatedElbowPole.y, seatedElbowPole.z));
			Vector3 normalized = (arm.End.position - arm.Lower.position).normalized;
			if (normalized.sqrMagnitude > 0.0001f)
			{
				arm.End.rotation = Quaternion.LookRotation(normalized, seatRotation * Vector3.up) * arm.EndLowerOffset;
			}
		}

		private void ResetSolverContinuity()
		{
			endEffectorsPrimed = false;
			hasSampledPosition = false;
			smoothedVelocity = Vector3.zero;
			lastSampledPosition = base.transform.position;
			footPlantPhasePrimed = false;
			landingStatePrimed = false;
		}

		public void TriggerBeePanicPresentation(float durationSeconds)
		{
			beePanicUntil = Mathf.Max(beePanicUntil, Time.unscaledTime + Mathf.Max(0f, durationSeconds));
		}

		public void TriggerRevivePresentation(float durationSeconds = 0.72f)
		{
			reviveGestureStartedAt = Time.unscaledTime;
			reviveGestureUntil = reviveGestureStartedAt + Mathf.Max(0.1f, durationSeconds);
		}

		public void TriggerDamagePresentation(Vector3 sourceWorld, float durationSeconds = 0.22f)
		{
			Vector3 vector = base.transform.position - sourceWorld;
			if (vector.sqrMagnitude < 0.001f)
			{
				vector = -base.transform.forward;
			}
			damageRecoilLocalDirection = Quaternion.Inverse(base.transform.rotation) * vector.normalized;
			damageRecoilStartedAt = Time.unscaledTime;
			damageRecoilUntil = damageRecoilStartedAt + Mathf.Max(0.1f, durationSeconds);
		}

		private void Reset()
		{
			animator = GetComponentInChildren<Animator>(includeInactive: true);
			player = GetComponent<PhysicsPlayerController>();
		}

		private void Awake()
		{
			if (animator == null)
			{
				animator = GetComponentInChildren<Animator>(includeInactive: true);
			}
			if (player == null)
			{
				player = GetComponent<PhysicsPlayerController>();
			}
			grabs = GetComponent<TwoHandGrabController>();
			handheldItems = GetComponent<HandheldItemController>();
			humanCrane = GetComponent<HumanCraneController>();
			replicatedGoals = GetComponent<IHandIkGoalSource>();
			ragdoll = GetComponent<CrewRagdoll>();
			runtimeActive = Application.isPlaying;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetActiveLocomotions()
		{
			ActiveLocomotions.Clear();
		}

		internal static void CopyActiveLocomotions(List<ProceduralCrewLocomotion> destination)
		{
			destination.Clear();
			foreach (ProceduralCrewLocomotion activeLocomotion in ActiveLocomotions)
			{
				if (activeLocomotion != null && activeLocomotion.isActiveAndEnabled)
				{
					destination.Add(activeLocomotion);
				}
			}
		}

		private void OnEnable()
		{
			ActiveLocomotions.Add(this);
		}

		private void OnDisable()
		{
			ActiveLocomotions.Remove(this);
			rescueHangMotion?.Dispose();
			rescueHangMotion = null;
		}

		public bool TryGetViewmodelHandGoal(HandSide side, out Vector3 position)
		{
			Quaternion wristOffset;
			return TryGetViewmodelHandGoal(side, out position, out wristOffset);
		}

		public bool TryGetViewmodelHandGoal(HandSide side, out Vector3 position, out Quaternion wristOffset)
		{
			bool heldItemGoal;
			return TryGetViewmodelHandGoal(side, out position, out wristOffset, out heldItemGoal);
		}

		public bool TryGetViewmodelHandGoal(HandSide side, out Vector3 position, out Quaternion wristOffset, out bool heldItemGoal)
		{
			Quaternion itemFrame;
			bool hasItemFrame;
			return TryGetViewmodelHandGoal(side, out position, out wristOffset, out heldItemGoal, out itemFrame, out hasItemFrame);
		}

		public bool TryGetViewmodelHandGoal(HandSide side, out Vector3 position, out Quaternion wristOffset, out bool heldItemGoal, out Quaternion itemFrame, out bool hasItemFrame)
		{
			bool wristUsesItemLocalOrientation;
			return TryGetViewmodelHandGoal(side, out position, out wristOffset, out heldItemGoal, out itemFrame, out hasItemFrame, out wristUsesItemLocalOrientation);
		}

		public bool TryGetViewmodelHandGoal(HandSide side, out Vector3 position, out Quaternion wristOffset, out bool heldItemGoal, out Quaternion itemFrame, out bool hasItemFrame, out bool wristUsesItemLocalOrientation)
		{
			if (runtimeActive && TryResolveGoal(side, firstPerson: true, out position, out heldItemGoal, out wristOffset, out itemFrame, out hasItemFrame, out wristUsesItemLocalOrientation))
			{
				return true;
			}
			position = Vector3.zero;
			wristOffset = Quaternion.identity;
			heldItemGoal = false;
			itemFrame = Quaternion.identity;
			hasItemFrame = false;
			wristUsesItemLocalOrientation = false;
			return false;
		}

		public bool TryGetShoulderWorld(HandSide side, out Vector3 position)
		{
			BoneChain boneChain = ((side == HandSide.Left) ? leftArm : rightArm);
			if (rigReady && boneChain.Valid)
			{
				position = boneChain.Upper.position;
				return true;
			}
			position = Vector3.zero;
			return false;
		}

		private void LateUpdate()
		{
			if (!runtimeActive || !base.IsSpawned || player == null || !EnsureRig())
			{
				return;
			}
			bool flag = ragdoll != null && ragdoll.IsRagdolling;
			if (flag != wasRagdolling)
			{
				wasRagdolling = flag;
				if (!flag)
				{
					ResetSolverContinuity();
				}
			}
			if (flag)
			{
				return;
			}
			RememberStandingPose();
			if (armsRenderer != null && armsRenderer.enabled)
			{
				armsRenderer.enabled = false;
			}
			RestoreRestPose();
			float deltaTime = Time.deltaTime;
			if (!(deltaTime > 0f))
			{
				lastSampledPosition = base.transform.position;
				return;
			}
			Transform obj = player.transform;
			Vector3 position = obj.position;
			Quaternion rotation = obj.rotation;
			Vector3 b = SampleVelocity(deltaTime);
			float t = 1f - Mathf.Exp((0f - velocitySharpness) * deltaTime);
			smoothedVelocity = Vector3.Lerp(smoothedVelocity, b, t);
			Vector3 vector = Vector3.ProjectOnPlane(smoothedVelocity, Vector3.up);
			bool num = player.IsOperatingVehicle || ClawMachineStation.IsPlayerOperating(player);
			bool flag2 = humanCrane != null && humanCrane.IsMounted;
			bool flag3 = grabs != null && grabs.IsBeingCarried;
			bool flag4 = !flag2 && (flag3 || player.IsExternallyDriven);
			bool isGrounded = player.IsGrounded;
			bool isCrouched = player.IsCrouched;
			Vector2 replicatedAnimationMove = player.ReplicatedAnimationMove;
			bool flag5 = (landingStatePrimed & isGrounded) && !wasSolverGrounded && !flag2 && !flag4;
			wasSolverGrounded = isGrounded;
			landingStatePrimed = true;
			Matrix4x4 frame;
			if (num)
			{
				if (head != null && headLookWeight > 0f)
				{
					float num2 = Mathf.Clamp(NormalizePitch(player.ReplicatedViewPitch), 0f - headPitchClamp, headPitchClamp);
					head.rotation = Quaternion.AngleAxis(num2 * headLookWeight, rotation * Vector3.right) * (rotation * headRestRotation);
				}
				SolveArm(ref leftArm, ref leftGoalBlend, ref leftHandSmoothed, leftHandRestOffset, HandSide.Left, position, rotation, 0f, 0f, deltaTime, mounted: false);
				SolveArm(ref rightArm, ref rightGoalBlend, ref rightHandSmoothed, rightHandRestOffset, HandSide.Right, position, rotation, 0f, 0f, deltaTime, mounted: false);
				endEffectorsPrimed = true;
			}
			else if (HorseNpcItem.TryGetRiderFrame(player, out frame))
			{
				SolveHorseRidingPose(frame, position, deltaTime);
			}
			else
			{
				if (TrySolveBenchSeat(deltaTime))
				{
					return;
				}
				float magnitude = vector.magnitude;
				bool flag6 = isGrounded && !flag2 && !flag4 && replicatedAnimationMove.sqrMagnitude > 0.04f;
				gaitLevel = Mathf.MoveTowards(gaitLevel, flag6 ? 1f : 0f, deltaTime * 4f);
				if ((gaitLevel > 0.01f) & flag6)
				{
					float num3 = 1f - crouchBlend * 0.4f;
					gaitPhase += Mathf.Max(magnitude, 1.2f) / Mathf.Max(0.2f, strideLength * num3) * deltaTime * MathF.PI;
					if (gaitPhase > MathF.PI * 512f)
					{
						gaitPhase -= MathF.PI * 512f;
					}
				}
				float num4 = gaitLevel * gaitLevel * (3f - 2f * gaitLevel);
				bool num5 = TryConsumeFootPlant(flag6, num4, out var plantedSide);
				crouchBlend = Mathf.MoveTowards(crouchBlend, isCrouched ? 1f : 0f, deltaTime * 4.5f);
				crouchEase = crouchBlend * crouchBlend * (3f - 2f * crouchBlend);
				crouchDropWorld = crouchEase * crouchHipDrop * hipsRestOffset.y;
				bool flag7 = (!isGrounded && !flag2) | flag4;
				airborneBlend = Mathf.MoveTowards(airborneBlend, flag7 ? 1f : 0f, deltaTime * 5f);
				Vector3 vector2 = Quaternion.Inverse(rotation) * vector;
				Vector2 vector3 = ((replicatedAnimationMove.sqrMagnitude > 0.04f) ? replicatedAnimationMove.normalized : ((vector2.sqrMagnitude > 0.01f) ? new Vector2(vector2.x, vector2.z).normalized : Vector2.up));
				float speedScale = Mathf.Clamp01(magnitude / Mathf.Max(0.1f, sprintSpeed)) * 0.6f + 0.4f;
				float num6 = (1f - num4) * (1f - airborneBlend);
				float time = Time.time;
				float num7 = Mathf.Sin(time * breathRate * MathF.PI * 2f) * breathAmount * num6;
				float num8 = Mathf.Sin(time * 0.33f) * weightShiftAmount * num6;
				float num9 = (Mathf.PerlinNoise(11.7f, time * 0.11f) - 0.5f) * 4f * num6;
				float num10 = (0f - hipBobAmount) * (0.5f - 0.5f * Mathf.Cos(gaitPhase * 2f)) * num4 * (1f - crouchEase * 0.45f);
				float num11 = airborneBlend * 0.04f;
				Vector3 vector4 = hipsRestOffset + new Vector3(num8, num10 - crouchDropWorld + num11 + num7, -0.11f * crouchEase);
				float num12 = Mathf.Sin(gaitPhase) * hipSwayDegrees * num4 + num9;
				Vector2 vector5 = vector3 * (num4 * Mathf.Clamp01(magnitude / 3f));
				float num13 = vector5.y * leanDegreesPerSpeed * 2.2f + crouchEase * crouchHunchDegrees * 0.55f;
				float num14 = (0f - vector5.x) * leanDegreesPerSpeed * 1.6f - num8 * 42f;
				float num15 = ((Time.unscaledTime < damageRecoilUntil) ? Mathf.Sin(Mathf.Clamp01((Time.unscaledTime - damageRecoilStartedAt) / Mathf.Max(0.1f, damageRecoilUntil - damageRecoilStartedAt)) * MathF.PI) : 0f);
				num13 += (0f - damageRecoilLocalDirection.z) * num15 * 7f;
				num14 += (0f - damageRecoilLocalDirection.x) * num15 * 8f;
				if (player.IsOwner &&
                    HaystackDirector.ActiveLocalDirector && HaystackDirector.ActiveLocalDirector.FarmTasksActive)
                {
                    if (TrackBroadcastHay(HandSide.Left, ref lastBroadcastLeftHay) |
                        TrackBroadcastHay(HandSide.Right, ref lastBroadcastRightHay))
                        broadcastPullUntil = Time.time + .48f;

                    float pull = Mathf.Clamp01((broadcastPullUntil - Time.time) / .48f);
                    float overshoot = Mathf.Sin((1f - pull) * Mathf.PI * 2f) * pull;
                    num13 += Mathf.Sin(gaitPhase * 2f - .55f) * num4 * 5f - overshoot * 36f;
                    num14 += Mathf.Sin(gaitPhase - .55f) * num4 * 11f;
                    num12 += Mathf.Cos(gaitPhase - .4f) * num4 * 8f;
                    if (num15 > 0f)
                    {
                        float rebound = num15 * Mathf.Cos(8f * (Time.unscaledTime - damageRecoilStartedAt));
                        num13 -= damageRecoilLocalDirection.z * rebound * 23f;
                        num14 -= damageRecoilLocalDirection.x * rebound * 30f;
                    }
                }
                hips.position = position + rotation * vector4;
				hips.rotation = rotation * Quaternion.Euler(num13, num12, num14) * hipsRestRotation;
				if (spine != null)
				{
					spine.rotation = rotation * Quaternion.Euler(crouchEase * crouchHunchDegrees * 0.85f + num13 * 0.5f + Mathf.Sin(time * breathRate * MathF.PI * 2f + 0.7f) * 1.1f * num6, (0f - num12) * 0.6f, num14 * 0.5f) * spineRestRotation;
				}
				SolveLeg(ref leftLeg, ref leftFootSmoothed, leftFootRestOffset, -1f, position, rotation, vector3, speedScale, num4, isGrounded, flag2, HandSide.Left, deltaTime);
				SolveLeg(ref rightLeg, ref rightFootSmoothed, rightFootRestOffset, 1f, position, rotation, vector3, speedScale, num4, isGrounded, flag2, HandSide.Right, deltaTime);
				endEffectorsPrimed = true;
				if (num5)
				{
					BoneChain boneChain = ((plantedSide == HandSide.Left) ? leftLeg : rightLeg);
					if (boneChain.Valid && boneChain.End != null)
					{
						FootPlanted?.Invoke(plantedSide, boneChain.End.position);
					}
				}
				if (flag5 && leftLeg.Valid && rightLeg.Valid && leftLeg.End != null && rightLeg.End != null)
				{
					Landed?.Invoke(leftLeg.End.position, rightLeg.End.position);
				}
				if (head != null && headLookWeight > 0f)
				{
					float num16 = Mathf.Clamp(NormalizePitch(player.ReplicatedViewPitch), 0f - headPitchClamp, headPitchClamp);
					float num17 = ((Time.unscaledTime < reviveGestureUntil) ? (Mathf.Sin(Mathf.Clamp01((Time.unscaledTime - reviveGestureStartedAt) / Mathf.Max(0.1f, reviveGestureUntil - reviveGestureStartedAt)) * MathF.PI) * 7f) : 0f);
					head.rotation = Quaternion.AngleAxis(num16 * headLookWeight + num17, rotation * Vector3.right) * (rotation * headRestRotation);
				}
				SolveArm(ref leftArm, ref leftGoalBlend, ref leftHandSmoothed, leftHandRestOffset, HandSide.Left, position, rotation, num4, num6, deltaTime, flag2);
				SolveArm(ref rightArm, ref rightGoalBlend, ref rightHandSmoothed, rightHandRestOffset, HandSide.Right, position, rotation, num4, num6, deltaTime, flag2);
                var rapid = player.GetComponent<RecoveryRapidSweep>();
                if (rapid && rapid.Playing && player.CanFrameBroadcast && leftArm.Valid && rightArm.Valid)
                {
                    float beat = Time.time * 29f;
                    float swing = Mathf.Sin(beat);
                    if (spine) spine.rotation *= Quaternion.Euler(18f, swing * 24f, swing * 12f);
                    Vector3 chest = player.transform.position + Vector3.up * 1.25f;
                    Vector3 left = chest + rotation * new Vector3(-.39f,.28f*swing,.45f+.4f*swing);
                    Vector3 right = chest + rotation * new Vector3(.39f,-.28f*swing,.45f-.4f*swing);
                    SolveTwoBone(ref leftArm,left,rotation * new Vector3(-1f,-.3f,0));
                    SolveTwoBone(ref rightArm,right,rotation * new Vector3(1f,-.3f,0));
                }
				if (player.IsOnRescueRope)
				{
					HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
					if ((object)activeLocalDirector != null)
					{
						if (rescueHangMotion == null)
						{
							rescueHangMotion = new RescueCrewHangMotion(base.transform, animator.GetBoneTransform);
						}
						rescueHangMotion.Sample(deltaTime, (float)(activeLocalDirector.RescueNow - activeLocalDirector.Rescue.StartedAt), activeLocalDirector.RescueSlot(player.OwnerClientId), activeLocalDirector.RescueSettings.CrewLimbMotion, HayHeldPresentationProfiles.RescueRope.ObserverUsesLeftGrip, restorePose: false);
						return;
					}
				}
				rescueHangMotion?.Dispose();
				rescueHangMotion = null;
			}
		}

		private bool TryConsumeFootPlant(bool striding, float visibleGait, out HandSide plantedSide)
		{
			int num = ((Mathf.Repeat(gaitPhase + 0.9f, MathF.PI * 2f) >= MathF.PI) ? 1 : 0);
			if (!footPlantPhasePrimed || !striding || visibleGait <= 0.05f)
			{
				lastFootPlantHalfCycle = num;
				footPlantPhasePrimed = true;
				plantedSide = HandSide.Right;
				return false;
			}
			if (num == lastFootPlantHalfCycle)
			{
				plantedSide = HandSide.Right;
				return false;
			}
			lastFootPlantHalfCycle = num;
			plantedSide = ((num == 1) ? HandSide.Right : HandSide.Left);
			return true;
		}

		private void SolveHorseRidingPose(Matrix4x4 horseFrame, Vector3 rootPosition, float deltaTime)
		{
			HorseRidingPose current = HorseRidingPose.Current;
			Matrix4x4 matrix4x = horseFrame * current.RiderRootInHorse;
			Vector3 position = matrix4x.GetPosition();
			Quaternion rotation = matrix4x.rotation;
			Quaternion quaternion = Quaternion.AngleAxis(Mathf.Clamp(Mathf.DeltaAngle(rotation.eulerAngles.y, player.ReplicatedViewYaw), -55f, 55f), rotation * Vector3.up) * rotation;
			hips.position = position + rotation * hipsRestOffset;
			hips.rotation = rotation * hipsRestRotation;
			if (spine != null)
			{
				spine.rotation = quaternion * Quaternion.Euler(6f, 0f, 0f) * spineRestRotation;
			}
			SolveRidingLeg(ref leftLeg, ref leftFootSmoothed, Horse(current.LeftFoot), Horse(current.LeftKnee), rotation, deltaTime);
			SolveRidingLeg(ref rightLeg, ref rightFootSmoothed, Horse(current.RightFoot), Horse(current.RightKnee), rotation, deltaTime);
			if (head != null && headLookWeight > 0f)
			{
				float num = Mathf.Clamp(NormalizePitch(player.ReplicatedViewPitch), 0f - headPitchClamp, headPitchClamp);
				head.rotation = Quaternion.AngleAxis(num * headLookWeight, quaternion * Vector3.right) * (quaternion * headRestRotation);
			}
			ridingHands = true;
			ridingLeftHand = Horse(current.LeftHand);
			ridingRightHand = Horse(current.RightHand);
			SolveArm(ref leftArm, ref leftGoalBlend, ref leftHandSmoothed, leftHandRestOffset, HandSide.Left, rootPosition, quaternion, 0f, 0f, deltaTime, mounted: true);
			SolveArm(ref rightArm, ref rightGoalBlend, ref rightHandSmoothed, rightHandRestOffset, HandSide.Right, rootPosition, quaternion, 0f, 0f, deltaTime, mounted: true);
			ridingHands = false;
			endEffectorsPrimed = true;
			Vector3 Horse(Vector3 local)
			{
				return horseFrame.MultiplyPoint3x4(local);
			}
		}

		private void SolveRidingLeg(ref BoneChain leg, ref Vector3 smoothedTarget, Vector3 stirrup, Vector3 kneeAim, Quaternion seat, float deltaTime)
		{
			if (leg.Valid)
			{
				smoothedTarget = (endEffectorsPrimed ? Vector3.Lerp(smoothedTarget, stirrup, 1f - Mathf.Exp(-16f * deltaTime)) : stirrup);
				SolveTwoBone(ref leg, smoothedTarget, kneeAim - leg.Upper.position);
				leg.End.rotation = seat * leg.EndRestOffset;
			}
		}

		private void SolveLeg(ref BoneChain leg, ref Vector3 smoothedTarget, Vector3 footRestOffset, float sideSign, Vector3 rootPosition, Quaternion rootRotation, Vector2 stepDirection, float speedScale, float gait, bool grounded, bool mounted, HandSide side, float deltaTime)
		{
			if (!leg.Valid)
			{
				return;
			}
			Vector3 vector = footRestOffset;
			vector.x *= 1f + crouchEase * 0.55f;
			vector.z += crouchEase * ((sideSign < 0f) ? 0.07f : (-0.05f));
			float num = 0f;
			Vector3 vector2;
			if (mounted && TryGetCarrierShoulder(side, out var point))
			{
				vector2 = point + rootRotation * new Vector3(sideSign * 0.05f, 0.03f, 0.04f);
			}
			else if (airborneBlend > 0.5f)
			{
				Vector3 vector3 = new Vector3(stepDirection.x * sideSign * 0.05f, 0.14f, stepDirection.y * ((sideSign < 0f) ? 0.1f : (-0.08f)) - 0.04f);
				vector2 = rootPosition + rootRotation * (vector + vector3);
			}
			else
			{
				float num2 = gaitPhase + ((sideSign < 0f) ? MathF.PI : 0f);
				float num3 = 1f - crouchEase * 0.5f;
				float num4 = Mathf.Sin(num2) * strideHalf * speedScale * gait * num3;
				num = Mathf.Max(0f, Mathf.Sin(num2 + 0.9f)) * stepHeight * gait * (1f - crouchEase * 0.15f);
				Vector3 vector4 = new Vector3(stepDirection.x, 0f, stepDirection.y) * num4;
				Vector3 vector5 = vector + vector4 + Vector3.up * num;
				vector2 = rootPosition + rootRotation * vector5;
				if (grounded)
				{
					vector2 = SnapFootToGround(vector2, num, footRestOffset.y);
				}
			}
			smoothedTarget = (endEffectorsPrimed ? Vector3.Lerp(smoothedTarget, vector2, 1f - Mathf.Exp(-16f * deltaTime)) : vector2);
			Vector3 pole = rootRotation * new Vector3(sideSign * (0.25f + crouchEase * 0.3f), 0f, 1f);
			SolveTwoBone(ref leg, smoothedTarget, pole);
			float angle = ((airborneBlend > 0.5f) ? 10f : (num / Mathf.Max(0.01f, stepHeight) * 16f * (1f - crouchEase * 0.5f)));
			leg.End.rotation = Quaternion.AngleAxis(angle, rootRotation * Vector3.right) * (rootRotation * leg.EndRestOffset);
		}

		private Vector3 SnapFootToGround(Vector3 target, float swingLift, float ankleRestHeight)
		{
			Vector3 vector = target + Vector3.up * 0.6f;
			int num = Physics.RaycastNonAlloc(vector, Vector3.down, FootHits, 1.4f, -1, QueryTriggerInteraction.Ignore);
			if (num == FootHits.Length)
			{
				return target;
			}
			float num2 = float.PositiveInfinity;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = FootHits[i];
				if (!(raycastHit.collider == null) && !raycastHit.collider.transform.IsChildOf(base.transform) && !(raycastHit.collider.GetComponentInParent<HayPiecePickup>() != null) && raycastHit.distance < num2)
				{
					num2 = raycastHit.distance;
				}
			}
			if (float.IsPositiveInfinity(num2))
			{
				return target;
			}
			Vector3 result = vector + Vector3.down * num2;
			result.y += Mathf.Max(0.02f, ankleRestHeight) + swingLift;
			return result;
		}

		private void SolveArm(ref BoneChain arm, ref float goalBlend, ref Vector3 smoothedTarget, Vector3 handRestOffset, HandSide side, Vector3 rootPosition, Quaternion rootRotation, float gait, float idle, float deltaTime, bool mounted)
		{
			if (!arm.Valid)
			{
				return;
			}
			bool flag = TryResolveGoal(side, firstPerson: false, out var position, out var heldItemGoal, out var wristOffset, out var itemFrame, out var hasItemFrame, out var wristUsesItemLocalOrientation);
			if (!flag && grabs != null && grabs.IsPointingPresentation(side))
			{
				Quaternion quaternion = Quaternion.Euler(NormalizePitch(player.ReplicatedViewPitch), player.ReplicatedViewYaw, 0f);
				position = arm.Upper.position + quaternion * Vector3.forward * (arm.Reach * 1.4f);
				flag = true;
			}
			goalBlend = ((heldItemGoal & flag) ? 1f : Mathf.MoveTowards(goalBlend, flag ? 1f : 0f, deltaTime * 6f));
			float num = goalBlend * goalBlend * (3f - 2f * goalBlend);
			if (player.IsOnRescueRope || (grabs != null && grabs.IsPushingWheelbarrowPresentation(side)))
			{
				arm.WheelbarrowReachLocked = true;
			}
			else if (num < 0.001f)
			{
				arm.WheelbarrowReachLocked = false;
			}
			float num2 = ((side == HandSide.Left) ? (-1f) : 1f);
			float z = Mathf.Sin(gaitPhase + ((num2 < 0f) ? 0f : MathF.PI)) * armSwingAmount * gait * (1f - crouchEase * 0.55f);
			float num3 = ((num2 < 0f) ? 3.1f : 27.4f);
			Vector3 vector = new Vector3(Mathf.PerlinNoise(num3, Time.time * 0.3f) - 0.5f, Mathf.PerlinNoise(num3 + 7.7f, Time.time * 0.23f) - 0.5f, Mathf.PerlinNoise(num3 + 15.2f, Time.time * 0.27f) - 0.5f) * (2f * idleHandWander * idle);
			Vector3 vector2 = handRestOffset + new Vector3(0f, 0f, z) + vector;
			if (Time.unscaledTime < beePanicUntil && !mounted && (ragdoll == null || !ragdoll.IsRagdolling))
			{
				float num4 = Time.time * 15f + ((num2 < 0f) ? 0.35f : 2.4f);
				float num5 = Mathf.Sin(num4);
				float num6 = Mathf.Sin(num4 * 0.63f + 1.1f);
				vector2 = handRestOffset + new Vector3(num2 * (0.12f + num5 * 0.16f), 0.34f + Mathf.Abs(num5) * 0.22f, 0.2f + num6 * 0.16f);
			}
			else if (Time.unscaledTime < reviveGestureUntil && !mounted)
			{
				float num7 = Mathf.Sin(Mathf.Clamp01((Time.unscaledTime - reviveGestureStartedAt) / Mathf.Max(0.1f, reviveGestureUntil - reviveGestureStartedAt)) * MathF.PI);
				vector2 = handRestOffset + new Vector3((0f - num2) * 0.12f * num7, 0.12f * num7, 0.18f * num7);
			}
			else if (mounted)
			{
				vector2 = handRestOffset + new Vector3(0f, 0.12f, 0.16f);
			}
			else if (airborneBlend > 0.5f)
			{
				vector2 = handRestOffset + new Vector3(num2 * 0.1f, 0.16f, 0.04f);
			}
			else if (crouchEase > 0.001f)
			{
				vector2 += new Vector3((0f - num2) * 0.03f, (0f - crouchDropWorld) * 0.9f + 0.1f * crouchEase, 0.17f * crouchEase);
			}
			Vector3 vector3 = rootPosition + rootRotation * vector2;
			if (mounted && ridingHands)
			{
				vector3 = ((side == HandSide.Left) ? ridingLeftHand : ridingRightHand);
			}
			Vector3 vector4 = vector3;
			float stretch = 1f;
			if (flag && num > 0.001f)
			{
				Vector3 position2 = arm.Upper.position;
				Vector3 vector5 = position - position2;
				if (palmCenterOffset > 0f && vector5.sqrMagnitude > 0.0001f)
				{
					position -= vector5.normalized * palmCenterOffset;
					vector5 = position - position2;
				}
				float magnitude = vector5.magnitude;
				float num8 = (arm.WheelbarrowReachLocked ? 1f : Mathf.Clamp(magnitude / Mathf.Max(0.01f, arm.Reach), 1f, maxArmReachScale));
				stretch = Mathf.Lerp(1f, num8, num);
				Vector3 b = position2 + Vector3.ClampMagnitude(vector5, arm.Reach * num8 * 0.999f);
				vector4 = Vector3.Lerp(vector3, b, num);
			}
			else if (num > 0.001f && endEffectorsPrimed)
			{
				float num9 = Vector3.Distance(arm.Upper.position, smoothedTarget);
				float b2 = (arm.WheelbarrowReachLocked ? 1f : Mathf.Clamp(num9 / Mathf.Max(0.01f, arm.Reach), 1f, maxArmReachScale));
				stretch = Mathf.Lerp(1f, b2, num);
				vector4 = Vector3.Lerp(vector3, smoothedTarget, num);
			}
			smoothedTarget = (heldItemGoal ? vector4 : (endEffectorsPrimed ? Vector3.Lerp(smoothedTarget, vector4, 1f - Mathf.Exp(-18f * deltaTime)) : vector4));
			Vector3 pole = rootRotation * (heldItemGoal ? new Vector3(num2 * 0.9f, -0.25f, 0.35f) : new Vector3(num2 * 0.9f, -0.5f, -0.35f));
			SolveTwoBone(ref arm, smoothedTarget, pole, stretch);
			Vector3 normalized = (arm.End.position - arm.Lower.position).normalized;
			if (normalized.sqrMagnitude > 0.0001f)
			{
				Quaternion quaternion2 = Quaternion.Slerp(Quaternion.identity, wristOffset, num);
				arm.End.rotation = ((!(heldItemGoal & hasItemFrame)) ? (Quaternion.LookRotation(normalized, rootRotation * Vector3.up) * arm.EndLowerOffset * quaternion2) : (wristUsesItemLocalOrientation ? HayHeldPresentationMath.ResolveItemLocalHandRotation(itemFrame, quaternion2) : HayHeldPresentationMath.ResolvePoseLabHandRotation(normalized, rootRotation, itemFrame, side == HandSide.Left, quaternion2)));
			}
		}

		private bool TryGetCarrierShoulder(HandSide side, out Vector3 point)
		{
			point = Vector3.zero;
			if (humanCrane == null || !humanCrane.TryGetMountedCarrier(out var carrier))
			{
				return false;
			}
			ProceduralCrewLocomotion component = carrier.GetComponent<ProceduralCrewLocomotion>();
			if (component != null && component.TryGetShoulderWorld(side, out point))
			{
				return true;
			}
			CapsuleCollider component2 = carrier.GetComponent<CapsuleCollider>();
			if (component2 == null)
			{
				return false;
			}
			Vector3 vector = component2.transform.TransformPoint(component2.center + Vector3.up * (component2.height * 0.5f));
			point = vector + carrier.transform.right * ((side == HandSide.Left) ? (-0.18f) : 0.18f);
			return true;
		}

		private bool TryResolveGoal(HandSide side, bool firstPerson, out Vector3 position, out bool heldItemGoal, out Quaternion wristOffset, out Quaternion itemFrame, out bool hasItemFrame, out bool wristUsesItemLocalOrientation)
		{
			position = Vector3.zero;
			heldItemGoal = false;
			wristOffset = Quaternion.identity;
			itemFrame = Quaternion.identity;
			hasItemFrame = false;
			wristUsesItemLocalOrientation = false;
			if (player != null)
			{
				HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
				if ((object)activeLocalDirector != null && activeLocalDirector.TryRescueHandPose(player, side, firstPerson, out position, out itemFrame, out wristOffset, out wristUsesItemLocalOrientation))
				{
					heldItemGoal = true;
					hasItemFrame = true;
					return true;
				}
			}
			if (ClawMachineStation.TryGetHandGoal(player, side, out var pose))
			{
				position = pose.position;
				heldItemGoal = true;
				return true;
			}
			if (player != null && VehicleCrane.TryGetOperatorLeverGrip(player, side, out position) && IsFinite(position))
			{
				return true;
			}
			HaystackDirector activeLocalDirector2 = HaystackDirector.ActiveLocalDirector;
			if (activeLocalDirector2 != null && player != null && activeLocalDirector2.TryGetEquippedToolHandTarget(player.OwnerClientId, side, firstPerson, out position) && IsFinite(position))
			{
				activeLocalDirector2.TryGetEquippedToolWristOffset(player.OwnerClientId, side, firstPerson, out wristOffset, out wristUsesItemLocalOrientation);
				hasItemFrame = activeLocalDirector2.TryGetEquippedToolHandFrame(player.OwnerClientId, side, firstPerson, out itemFrame);
				heldItemGoal = true;
				return true;
			}
			bool holding = default;
			if (((grabs != null && grabs.TryGetVisualTarget(side, firstPerson, out position, out holding)) & holding) && IsFinite(position))
			{
				bool flag = handheldItems != null && handheldItems.HasPresentedHandItem(side);
				heldItemGoal = flag || grabs.IsPushingWheelbarrowPresentation(side);
				if (flag)
				{
					handheldItems.TryGetHeldItemWristOffset(side, firstPerson, out wristOffset, out wristUsesItemLocalOrientation);
					hasItemFrame = handheldItems.TryGetHeldItemPresentationFrame(side, firstPerson, out itemFrame);
				}
				return true;
			}
			if (replicatedGoals != null && replicatedGoals.TryGetHandIkGoal(side, out var goal) && IsFinite(goal.position))
			{
				position = goal.position;
				return true;
			}
			position = Vector3.zero;
			wristOffset = Quaternion.identity;
			itemFrame = Quaternion.identity;
			hasItemFrame = false;
			wristUsesItemLocalOrientation = false;
			return false;
		}

		private bool EnsureRig()
		{
			if (rigChecked)
			{
				return rigReady;
			}
			rigChecked = true;
			string text = null;
			if (animator == null)
			{
				text = "no Animator was found";
			}
			else if (animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman)
			{
				text = "the Animator has no valid humanoid avatar";
			}
			else if (player == null)
			{
				text = "no PhysicsPlayerController was found";
			}
			if (text == null)
			{
				hips = animator.GetBoneTransform(HumanBodyBones.Hips);
				spine = animator.GetBoneTransform(HumanBodyBones.Chest);
				if (spine == null)
				{
					spine = animator.GetBoneTransform(HumanBodyBones.Spine);
				}
				head = animator.GetBoneTransform(HumanBodyBones.Head);
				leftLeg = CaptureChain(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
				rightLeg = CaptureChain(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
				leftArm = CaptureChain(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
				rightArm = CaptureChain(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
				if (hips == null || !leftLeg.Valid || !rightLeg.Valid || !leftArm.Valid || !rightArm.Valid)
				{
					text = "the humanoid bones did not resolve (Optimize Game Objects must stay off)";
				}
			}
			if (text == null && !TrySeatBindPose())
			{
				text = "the bind pose could not be seated";
			}
			if (text != null)
			{
				Debug.LogWarning("ProceduralCrewLocomotion on '" + base.name + "' is disabled because " + text + ". Run Needle in a Haystack/Rebuild Crew Character to author the rig.", this);
				rigReady = false;
				base.enabled = false;
				return false;
			}
			animator.enabled = false;
			CaptureRestMeasurements();
			rigReady = true;
			return true;
		}

		private BoneChain CaptureChain(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end)
		{
			BoneChain result = new BoneChain
			{
				Upper = animator.GetBoneTransform(upper),
				Lower = animator.GetBoneTransform(lower),
				End = animator.GetBoneTransform(end)
			};
			result.Valid = result.Upper != null && result.Lower != null && result.End != null;
			return result;
		}

		private bool TrySeatBindPose()
		{
			bodyRenderer = null;
			SkinnedMeshRenderer[] componentsInChildren = GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				if (componentsInChildren[i] != null && componentsInChildren[i].gameObject.name == "Crew Body")
				{
					bodyRenderer = componentsInChildren[i];
					break;
				}
			}
			if (bodyRenderer == null || bodyRenderer.sharedMesh == null)
			{
				return false;
			}
			Matrix4x4[] bindposes = bodyRenderer.sharedMesh.bindposes;
			Transform[] bones = bodyRenderer.bones;
			int num = Mathf.Min(bones.Length, bindposes.Length);
			if (num == 0)
			{
				return false;
			}
			List<int> list = new List<int>(num);
			for (int j = 0; j < num; j++)
			{
				if (bones[j] != null)
				{
					list.Add(j);
				}
			}
			list.Sort((int left, int right) => HierarchyDepth(bones[left]).CompareTo(HierarchyDepth(bones[right])));
			Matrix4x4 localToWorldMatrix = bodyRenderer.transform.localToWorldMatrix;
			for (int num2 = 0; num2 < list.Count; num2++)
			{
				int num3 = list[num2];
				Matrix4x4 matrix4x = localToWorldMatrix * bindposes[num3].inverse;
				bones[num3].SetPositionAndRotation(matrix4x.GetPosition(), matrix4x.rotation);
			}
			restBones = new Transform[list.Count];
			restLocalPositions = new Vector3[list.Count];
			restLocalRotations = new Quaternion[list.Count];
			for (int num4 = 0; num4 < list.Count; num4++)
			{
				Transform transform = bones[list[num4]];
				restBones[num4] = transform;
				restLocalPositions[num4] = transform.localPosition;
				restLocalRotations[num4] = transform.localRotation;
			}
			return true;
		}

		internal bool TryGetSpineRest(out Transform bone, out Vector3 restPosition, out Quaternion restRotation)
		{
			bone = spine;
			restPosition = spineRestOffset;
			restRotation = spineRestRotation;
			if (spine != null)
			{
				return hips != null;
			}
			return false;
		}

		private void CaptureRestMeasurements()
		{
			Transform transform = player.transform;
			Quaternion quaternion = Quaternion.Inverse(transform.rotation);
			hipsRestOffset = transform.InverseTransformPoint(hips.position);
			hipsRestRotation = quaternion * hips.rotation;
			if (spine != null)
			{
				spineRestRotation = quaternion * spine.rotation;
				spineRestOffset = transform.InverseTransformPoint(spine.position);
			}
			if (head != null)
			{
				headRestRotation = quaternion * head.rotation;
			}
			MeasureChain(ref leftLeg, transform, out leftFootRestOffset);
			MeasureChain(ref rightLeg, transform, out rightFootRestOffset);
			MeasureChain(ref leftArm, transform, out leftHandRestOffset);
			MeasureChain(ref rightArm, transform, out rightHandRestOffset);
			leftHandRestOffset = new Vector3(-0.3f, hipsRestOffset.y * 0.82f, 0.06f);
			rightHandRestOffset = new Vector3(0.3f, hipsRestOffset.y * 0.82f, 0.06f);
		}

		private void MeasureChain(ref BoneChain chain, Transform root, out Vector3 endRestOffset)
		{
			endRestOffset = Vector3.zero;
			if (chain.Valid)
			{
				chain.UpperLength = Vector3.Distance(chain.Upper.position, chain.Lower.position);
				chain.LowerLength = Vector3.Distance(chain.Lower.position, chain.End.position);
				chain.EndRestOffset = Quaternion.Inverse(root.rotation) * chain.End.rotation;
				Vector3 normalized = (chain.End.position - chain.Lower.position).normalized;
				if (normalized.sqrMagnitude > 0.0001f)
				{
					chain.EndLowerOffset = Quaternion.Inverse(Quaternion.LookRotation(normalized, root.up)) * chain.End.rotation;
				}
				endRestOffset = root.InverseTransformPoint(chain.End.position);
				chain.Valid = chain.UpperLength > 0.0001f && chain.LowerLength > 0.0001f;
			}
		}

		internal bool TryGetStandingPose(out Vector3[] positions, out Quaternion[] rotations)
		{
			positions = standingLocalPositions;
			rotations = standingLocalRotations;
			if (restBones != null && positions != null && rotations != null)
			{
				return positions.Length == restBones.Length;
			}
			return false;
		}

		private void RememberStandingPose()
		{
			if (restBones == null || Time.unscaledTime < nextStandingPoseAt || player == null || !player.IsGrounded || player.IsCollapsed || player.IsRagdollActive || player.IsOnRescueRope || player.IsExternallyDriven || player.IsOperatingVehicle || player.IsCrouched || benchSeated)
			{
				return;
			}
			nextStandingPoseAt = Time.unscaledTime + 1f;
			if (standingLocalPositions == null || standingLocalPositions.Length != restBones.Length)
			{
				standingLocalPositions = new Vector3[restBones.Length];
				standingLocalRotations = new Quaternion[restBones.Length];
			}
			for (int i = 0; i < restBones.Length; i++)
			{
				Transform transform = restBones[i];
				if (!(transform == null))
				{
					standingLocalPositions[i] = transform.localPosition;
					standingLocalRotations[i] = transform.localRotation;
				}
			}
		}

		private void RestoreRestPose()
		{
			if (restBones == null)
			{
				return;
			}
			for (int i = 0; i < restBones.Length; i++)
			{
				Transform transform = restBones[i];
				if (!(transform == null))
				{
					transform.localPosition = restLocalPositions[i];
					transform.localRotation = restLocalRotations[i];
				}
			}
		}

		private static void SolveTwoBone(ref BoneChain chain, Vector3 target, Vector3 pole, float stretch = 1f)
		{
			Vector3 position = chain.Upper.position;
			Vector3 position2 = chain.Lower.position;
			_ = chain.End.position;
			float num = chain.UpperLength * Mathf.Max(1f, stretch);
			float num2 = chain.LowerLength * Mathf.Max(1f, stretch);
			Vector3 vector = target - position;
			float num3 = Mathf.Clamp(vector.magnitude, 0.02f, (num + num2) * 0.999f);
			if (vector.sqrMagnitude < 1E-06f)
			{
				return;
			}
			Vector3 normalized = vector.normalized;
			Vector3 vector2 = Vector3.ProjectOnPlane(pole, normalized);
			if (vector2.sqrMagnitude < 1E-06f)
			{
				vector2 = Vector3.ProjectOnPlane(Vector3.forward, normalized);
				if (vector2.sqrMagnitude < 1E-06f)
				{
					vector2 = Vector3.ProjectOnPlane(Vector3.right, normalized);
				}
			}
			vector2.Normalize();
			float num4 = Mathf.Clamp((num * num + num3 * num3 - num2 * num2) / (2f * num * num3), -1f, 1f);
			Vector3 vector3 = position + normalized * (num * num4) + vector2 * (num * Mathf.Sqrt(Mathf.Max(0f, 1f - num4 * num4)));
			chain.Upper.rotation = Quaternion.FromToRotation(position2 - position, vector3 - position) * chain.Upper.rotation;
			Vector3 position3 = chain.Lower.position;
			Vector3 normalized2 = (position3 - position).normalized;
			if (stretch > 1.001f && normalized2.sqrMagnitude > 0.0001f)
			{
				chain.Lower.position = position + normalized2 * num;
				position3 = chain.Lower.position;
			}
			Vector3 position4 = chain.End.position;
			Vector3 vector4 = position + normalized * num3;
			chain.Lower.rotation = Quaternion.FromToRotation(position4 - position3, vector4 - position3) * chain.Lower.rotation;
			if (stretch > 1.001f)
			{
				Vector3 normalized3 = (vector4 - position3).normalized;
				if (normalized3.sqrMagnitude > 0.0001f)
				{
					chain.End.position = position3 + normalized3 * num2;
				}
			}
		}

		private Vector3 SampleVelocity(float deltaTime)
		{
			Rigidbody body = player.Body;
			Vector3 position = base.transform.position;
			if (!hasSampledPosition)
			{
				hasSampledPosition = true;
				lastSampledPosition = position;
				return Vector3.zero;
			}
			Vector3 vector = position - lastSampledPosition;
			lastSampledPosition = position;
			float num = sprintSpeed * 4f * deltaTime + 0.5f;
			if (vector.sqrMagnitude > num * num)
			{
				return Vector3.zero;
			}
            Vector3 measured = vector / Mathf.Max(.0001f,deltaTime);
            if (body && !body.isKinematic && player.IsOwner && body.linearVelocity.sqrMagnitude > measured.sqrMagnitude)
                return body.linearVelocity;
			return measured;
		}

		private static int HierarchyDepth(Transform transform)
		{
			int num = 0;
			while (transform.parent != null)
			{
				num++;
				transform = transform.parent;
			}
			return num;
		}

		private static float NormalizePitch(float degrees)
		{
			degrees = Mathf.Repeat(degrees, 360f);
			if (!(degrees > 180f))
			{
				return degrees;
			}
			return degrees - 360f;
		}

		private static bool IsFinite(Vector3 value)
		{
			if (!float.IsNaN(value.x) && !float.IsInfinity(value.x) && !float.IsNaN(value.y) && !float.IsInfinity(value.y) && !float.IsNaN(value.z))
			{
				return !float.IsInfinity(value.z);
			}
			return false;
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "ProceduralCrewLocomotion";
		}
	}
}
