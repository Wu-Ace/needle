using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[DefaultExecutionOrder(130)]
	[RequireComponent(typeof(PhysicsPlayerController))]
	public sealed class CrewRagdoll : MonoBehaviour
	{
		public const string LayerName = "CrewRagdoll";

		private static int cachedLayer = -2;

		[Tooltip("Seconds the skeleton takes to climb from its collapsed pose back to the solved one.")]
		[SerializeField]
		[Min(0.05f)]
		private float getUpBlendSeconds = 0.55f;

		[Tooltip("Fraction of the capsule's fall speed the limbs inherit when the collapse starts.")]
		[SerializeField]
		[Range(0f, 1f)]
		private float collapseVelocityTransfer = 0.85f;

		[Tooltip("Ceiling on the inherited speed, so a fatal fall scatters the crew member rather than firing them.")]
		[SerializeField]
		[Min(0f)]
		private float maximumCollapseSpeed = 14f;

		[Tooltip("Seconds the owner's view eases from its final ragdoll pose back to the standing camera.")]
		[SerializeField]
		[Min(0.05f)]
		private float cameraRecoveryBlendSeconds = 0.52f;

		private float MaximumSimulationSpeed = 36f;

		private const float MaximumSimulationAngularSpeed = 24f;

		private const float MaximumCarryTargetOffset = 6f;

		private const float MaximumCarryForce = 1800f;

		private const float JointProjectionDistance = 0.002f;

		private const float JointProjectionAngle = 9f;

		private const float MaximumJointAnchorSeparation = 0.04f;

		private const float MaximumDisplayedJointSeparation = 0.012f;

		private const int ActiveSolverIterations = 12;

		private const int ActiveSolverVelocityIterations = 4;

		private const float CameraGroundProbeLift = 0.68f;

		private const float CameraGroundProbeDistance = 1.36f;

		private const float CameraGroundProbeRadius = 0.07f;

		private const float CameraGroundClearance = 0.14f;

		private const float CameraGroundGuardHeight = 0.42f;

		private const float CameraGroundSurfaceAboveHeadTolerance = 0.04f;

		private const float CameraGroundMinimumForwardDot = 0.12f;

		private const float GroundedCameraPositionResponse = 24f;

		private const float GroundedCameraRotationResponse = 20f;

		private PhysicsPlayerController player;

		private Rigidbody rootBody;

		private Rigidbody[] boneBodies;

		private Transform[] boneTransforms;

		private Collider[] boneColliders;

		private CharacterJoint[] boneJoints;

		private Quaternion[] collapsedLocalRotations;

		private Vector3[] correctionStartPositions;

		private Quaternion[] rootReanchorStartRotations;

		private Vector3[] jointRepairCorrections;

		private Quaternion[] jointRepairRotations;

		private bool[] jointRepairBodies;

		private Transform hips;

		private Rigidbody hipsBody;

		private Transform head;

		private Vector3 collapsedHipsLocalPosition;

		private bool active;

		private bool jointRepairPresentationPending;

		private float blendWeight;

		private Vector3 trackedRootPosition;

		private Vector3 trackedRootVelocity;

		private bool trackingPrimed;

		private Vector3 pendingExternalLaunch;
		private Vector3 pendingPigSpin;

		private Vector3 externalFieldAcceleration;

		private float externalFieldSpeedCap;

		private float externalFieldExpiresAt = float.NegativeInfinity;

		private Vector3 externalBoundaryCenter;

		private float externalBoundaryRadius;

		private float externalBoundaryExpiresAt = float.NegativeInfinity;

		private Vector3 firstPersonHeadLocalPosition;

		private Quaternion firstPersonHeadLocalRotation = Quaternion.identity;

		private float ragdollLookYaw;

		private float ragdollLookPitch;

		private bool cameraRecoveryActive;

		private float cameraRecoveryStartedAt;

		private Vector3 cameraRecoveryStartPosition;

		private Quaternion cameraRecoveryStartRotation = Quaternion.identity;

		private bool groundedCameraSmoothingPrimed;

		private Vector3 groundedCameraPosition;

		private Quaternion groundedCameraRotation = Quaternion.identity;

		private bool rootReanchorPrepared;

		private bool rootReanchorCapturedOwnerCamera;

		private Vector3 rootReanchorCameraPosition;

		private Quaternion rootReanchorCameraRotation = Quaternion.identity;

		private readonly RaycastHit[] cameraGroundHits = new RaycastHit[12];

		private Vector3[] restConnectedAnchors;

		private PlayerVitals vitals;

		private bool downedCameraPrimed;

		private PhysicsPlayerController spectateTarget;

		private float spectateRefreshAt;

		public static int Layer
		{
			get
			{
				if (cachedLayer == -2)
				{
					cachedLayer = LayerMask.NameToLayer("CrewRagdoll");
				}
				return cachedLayer;
			}
		}

		public bool IsRagdolling => active;
        private RecoveryPigSightlines pigSightlines;
        public bool FramePigCharges
        {
            get => pigSightlines && pigSightlines.enabled;
            set
            {
                if (value && !pigSightlines) pigSightlines=gameObject.AddComponent<RecoveryPigSightlines>();
                if (pigSightlines) pigSightlines.enabled=value;
            }
        }


		public Transform HeadAnchor
		{
			get
			{
				if (head == null)
				{
					head = ResolveHeadBone();
				}
				return head;
			}
		}

		public Transform HipsAnchor => hips;

		public Rigidbody HipsBody => hipsBody;

		public bool HasBodies
		{
			get
			{
				if (boneBodies != null)
				{
					return boneBodies.Length != 0;
				}
				return false;
			}
		}

		public string SpectateTargetDisplayName
		{
			get
			{
				if (spectateTarget == null)
				{
					return string.Empty;
				}
				NetworkPlayerNameTag component = spectateTarget.GetComponent<NetworkPlayerNameTag>();
				string text = ((component != null) ? component.DisplayName : null);
				if (!string.IsNullOrWhiteSpace(text))
				{
					return text;
				}
				return "CREWMATE";
			}
		}

		public static int ExcludeFrom(int mask)
		{
			int layer = Layer;
			if (layer < 0)
			{
				return mask;
			}
			return mask & ~(1 << layer);
		}

		internal bool TryGetCollisionInterest(out Bounds bounds, out Vector3 velocity)
		{
			bounds = default;
			velocity = Vector3.zero;
			if (!active || boneColliders == null)
			{
				return false;
			}
			bool flag = false;
			Collider[] array = boneColliders;
			foreach (Collider collider in array)
			{
				if (!(collider == null) && collider.enabled && !collider.isTrigger)
				{
					if (!flag)
					{
						bounds = collider.bounds;
						flag = true;
					}
					else
					{
						bounds.Encapsulate(collider.bounds);
					}
				}
			}
			if (hipsBody != null)
			{
				velocity = hipsBody.linearVelocity;
			}
			return flag;
		}

		internal int CopyHayImpactCapsules(Vector3[] starts, Vector3[] ends, float[] radii, Vector3 offset)
		{
			int num = 0;
			if (boneColliders == null)
			{
				return num;
			}
			Collider[] array = boneColliders;
			foreach (Collider collider in array)
			{
				if (!(collider == null) && !collider.isTrigger && collider.enabled)
				{
					if (num >= starts.Length)
					{
						break;
					}
					CannonRagdollHayImpact.ColliderCapsule(collider, out starts[num], out ends[num], out radii[num]);
					starts[num] += offset;
					ends[num] += offset;
					num++;
				}
			}
			return num;
		}

		public Vector3 GetCarryPointWorld(int index)
		{
			Transform transform = ((hips != null) ? hips : base.transform);
			int num = Mathf.Abs(index) % 12;
			int num2 = num / 4;
			int num3 = num % 4;
			float num4 = Mathf.Lerp(-0.28f, 0.28f, (float)num2 * 0.5f);
			Vector3 vector = num3 switch
			{
				0 => Vector3.forward, 
				1 => Vector3.right, 
				2 => Vector3.back, 
				_ => Vector3.left, 
			};
			return transform.TransformPoint(Vector3.up * num4 + vector * 0.27f);
		}

		public Vector3 GetCarryPointNormalWorld(int index)
		{
			Transform transform = ((hips != null) ? hips : base.transform);
			return transform.TransformDirection((Mathf.Abs(index) % 4) switch
			{
				0 => Vector3.forward, 
				1 => Vector3.right, 
				2 => Vector3.back, 
				_ => Vector3.left, 
			}).normalized;
		}

		internal Vector3 ApplyCarrySpring(int pointIndex, Vector3 targetWorld, Vector3 anchorVelocity, float spring, float damping, float forceBudget)
		{
			if (!active || hipsBody == null || hipsBody.isKinematic || pointIndex < 0 || pointIndex >= 12 || !IsFinite(targetWorld) || !IsFinite(anchorVelocity) || !float.IsFinite(spring) || !float.IsFinite(damping) || !float.IsFinite(forceBudget))
			{
				return Vector3.zero;
			}
			Vector3 carryPointWorld = GetCarryPointWorld(pointIndex);
			Vector3 vector = Vector3.ClampMagnitude(targetWorld - carryPointWorld, 6f);
			Vector3 pointVelocity = hipsBody.GetPointVelocity(carryPointWorld);
			Vector3 vector2 = vector * Mathf.Clamp(spring, 0f, 1200f) + (anchorVelocity - pointVelocity) * Mathf.Clamp(damping, 0f, 140f);
			vector2 = Vector3.ClampMagnitude(vector2, Mathf.Clamp(forceBudget, 0f, 1800f));
			hipsBody.WakeUp();
			hipsBody.AddForceAtPosition(vector2, carryPointWorld, ForceMode.Force);
			return vector2;
		}

		internal bool RebaseSimulation(Vector3 targetHipsPosition, Vector3 targetHipsVelocity)
		{
			if (!active || hipsBody == null || hipsBody.isKinematic || !IsFinite(targetHipsPosition) || !IsFinite(targetHipsVelocity))
			{
				return false;
			}
			Vector3 vector = targetHipsPosition - hipsBody.position;
			if (!IsFinite(vector))
			{
				return false;
			}
			Vector3 vector2 = Vector3.ClampMagnitude(targetHipsVelocity, MaximumSimulationSpeed) - Vector3.ClampMagnitude(hipsBody.linearVelocity, MaximumSimulationSpeed);
			for (int i = 0; i < boneBodies.Length; i++)
			{
				Rigidbody rigidbody = boneBodies[i];
				correctionStartPositions[i] = ((rigidbody != null) ? rigidbody.position : Vector3.zero);
			}
			for (int j = 0; j < boneBodies.Length; j++)
			{
				Rigidbody rigidbody2 = boneBodies[j];
				if (!(rigidbody2 == null) && !rigidbody2.isKinematic)
				{
					rigidbody2.position = correctionStartPositions[j] + vector;
					rigidbody2.linearVelocity = Vector3.ClampMagnitude(rigidbody2.linearVelocity + vector2, MaximumSimulationSpeed);
					rigidbody2.angularVelocity = Vector3.ClampMagnitude(rigidbody2.angularVelocity, 24f);
					rigidbody2.WakeUp();
				}
			}
			return true;
		}

		internal void MatchSimulationVelocity(Vector3 desiredHipsVelocity, float blend)
		{
			if (!active || hipsBody == null || hipsBody.isKinematic || !IsFinite(desiredHipsVelocity) || !float.IsFinite(blend))
			{
				return;
			}
			Vector3 b = Vector3.ClampMagnitude(desiredHipsVelocity, MaximumSimulationSpeed);
			Vector3 vector = Vector3.ClampMagnitude(hipsBody.linearVelocity, MaximumSimulationSpeed);
			Vector3 vector2 = Vector3.Lerp(vector, b, Mathf.Clamp01(blend)) - vector;
			for (int i = 0; i < boneBodies.Length; i++)
			{
				Rigidbody rigidbody = boneBodies[i];
				if (!(rigidbody == null) && !rigidbody.isKinematic)
				{
					rigidbody.linearVelocity = Vector3.ClampMagnitude(rigidbody.linearVelocity + vector2, MaximumSimulationSpeed);
					rigidbody.angularVelocity = Vector3.ClampMagnitude(rigidbody.angularVelocity, 24f);
				}
			}
		}

		internal bool BeginRootReanchor()
		{
			rootReanchorPrepared = false;
			rootReanchorCapturedOwnerCamera = false;
			if (!active || boneBodies == null || boneBodies.Length == 0)
			{
				return false;
			}
			for (int i = 0; i < boneBodies.Length; i++)
			{
				Rigidbody rigidbody = boneBodies[i];
				correctionStartPositions[i] = ((rigidbody != null) ? rigidbody.position : Vector3.zero);
				rootReanchorStartRotations[i] = ((rigidbody != null) ? rigidbody.rotation : Quaternion.identity);
			}
			if (player != null && player.IsOwner && player.CameraPivot != null)
			{
				Transform cameraPivot = player.CameraPivot;
				rootReanchorCameraPosition = cameraPivot.position;
				rootReanchorCameraRotation = cameraPivot.rotation;
				rootReanchorCapturedOwnerCamera = true;
			}
			rootReanchorPrepared = true;
			return true;
		}

		internal void CompleteRootReanchor()
		{
			if (!rootReanchorPrepared)
			{
				return;
			}
			rootReanchorPrepared = false;
			for (int i = 0; i < boneBodies.Length; i++)
			{
				Rigidbody rigidbody = boneBodies[i];
				if (!(rigidbody == null))
				{
					rigidbody.position = correctionStartPositions[i];
					rigidbody.rotation = rootReanchorStartRotations[i];
				}
			}
			if (rootReanchorCapturedOwnerCamera && player != null && player.CameraPivot != null)
			{
				player.CameraPivot.SetPositionAndRotation(rootReanchorCameraPosition, rootReanchorCameraRotation);
			}
			rootReanchorCapturedOwnerCamera = false;
			NotifyTeleported();
		}

		internal void CompleteRootTeleport(Vector3 standingPosition)
		{
			ClearExternalField();
			if (!rootReanchorPrepared)
			{
				return;
			}
			int num = Array.IndexOf(boneBodies, hipsBody);
			if (num < 0)
			{
				CompleteRootReanchor();
				return;
			}
			Vector3 vector = standingPosition + Vector3.up * 0.85f - correctionStartPositions[num];
			for (int i = 0; i < correctionStartPositions.Length; i++)
			{
				correctionStartPositions[i] += vector;
			}
			rootReanchorCapturedOwnerCamera = false;
			cameraRecoveryActive = false;
			groundedCameraSmoothingPrimed = false;
			CompleteRootReanchor();
		}

		public void SetExternalFieldAcceleration(Vector3 acceleration, float speedCap, float durationSeconds)
		{
			SetExternalFieldAcceleration(acceleration, speedCap, durationSeconds, Vector3.zero, 0f);
		}

		internal void ClearExternalField()
		{
			externalFieldAcceleration = Vector3.zero;
			externalFieldExpiresAt = float.NegativeInfinity;
			externalBoundaryRadius = 0f;
			externalBoundaryExpiresAt = float.NegativeInfinity;
		}

		public void SetExternalFieldAcceleration(Vector3 acceleration, float speedCap, float durationSeconds, Vector3 boundaryCenter, float boundaryRadius)
		{
			if (IsFinite(acceleration) && float.IsFinite(speedCap) && float.IsFinite(durationSeconds))
			{
				externalFieldAcceleration = Vector3.ClampMagnitude(acceleration, 250f);
				externalFieldSpeedCap = Mathf.Clamp(speedCap, 1f, MaximumSimulationSpeed);
				float num = Mathf.Clamp(durationSeconds, 0.05f, 0.5f);
				externalFieldExpiresAt = Time.unscaledTime + num;
				if (IsFinite(boundaryCenter) && float.IsFinite(boundaryRadius) && boundaryRadius > 1f)
				{
					externalBoundaryCenter = boundaryCenter;
					externalBoundaryRadius = boundaryRadius;
					externalBoundaryExpiresAt = Time.unscaledTime + Mathf.Max(num, 0.75f);
				}
				else
				{
					externalBoundaryRadius = 0f;
					externalBoundaryExpiresAt = float.NegativeInfinity;
				}
			}
		}

		private void FixedUpdate()
		{
			if (!active)
			{
				return;
			}
			int num;
			Vector3 zero;
			if (Time.unscaledTime <= externalFieldExpiresAt)
			{
				num = ((externalFieldAcceleration.sqrMagnitude > 0.0001f) ? 1 : 0);
				if (num != 0)
				{
					zero = externalFieldAcceleration;
					goto IL_003b;
				}
			}
			else
			{
				num = 0;
			}
			zero = Vector3.zero;
			goto IL_003b;
			IL_003b:
			Vector3 vector = zero;
			if (num != 0 || Time.unscaledTime <= externalBoundaryExpiresAt)
			{
				vector = ApplyExternalBoundaryContainment(vector, Mathf.Max(Time.fixedDeltaTime, 0.001f));
			}
			if (num != 0)
			{
				float num2 = Mathf.Min(externalFieldSpeedCap, MaximumSimulationSpeed);
				float num3 = num2 * num2;
				Vector3 vector2 = Vector3.Cross(Vector3.up, vector);
				if (vector2.sqrMagnitude <= 0.0001f)
				{
					vector2 = Vector3.forward;
				}
				else
				{
					vector2.Normalize();
				}
				float num4 = Mathf.Clamp(vector.magnitude * 0.085f, 1.5f, 8f);
				for (int i = 0; i < boneBodies.Length; i++)
				{
					Rigidbody rigidbody = boneBodies[i];
					if (!(rigidbody == null) && !rigidbody.isKinematic)
					{
						rigidbody.WakeUp();
						rigidbody.AddForce(vector, ForceMode.Acceleration);
						if (rigidbody == hipsBody)
						{
							Vector3 normalized = (vector2 + Vector3.up * 0.32f).normalized;
							rigidbody.AddTorque(normalized * num4, ForceMode.Acceleration);
						}
						if (rigidbody.linearVelocity.sqrMagnitude > num3)
						{
							rigidbody.linearVelocity = Vector3.ClampMagnitude(rigidbody.linearVelocity, num2);
						}
					}
				}
			}
			jointRepairPresentationPending |= EnforceJointIntegrity();
		}

		private Vector3 ApplyExternalBoundaryContainment(Vector3 requestedAcceleration, float deltaTime)
		{
			if (Time.unscaledTime > externalBoundaryExpiresAt || externalBoundaryRadius <= 1f || hipsBody == null || hipsBody.isKinematic)
			{
				return requestedAcceleration;
			}
			Vector3 vector = Vector3.ProjectOnPlane(hipsBody.position - externalBoundaryCenter, Vector3.up);
			float magnitude = vector.magnitude;
			if (magnitude <= 0.001f)
			{
				return requestedAcceleration;
			}
			Vector3 vector2 = vector / magnitude;
			Vector3 linearVelocity = hipsBody.linearVelocity;
			float num = Mathf.Max(0f, Vector3.Dot(linearVelocity, vector2));
			float num2 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(externalBoundaryRadius - 12f, externalBoundaryRadius, magnitude));
			if (num2 > 0f)
			{
				float num3 = Vector3.Dot(requestedAcceleration, vector2);
				if (num3 > 0f)
				{
					requestedAcceleration -= vector2 * num3 * num2;
				}
				requestedAcceleration -= vector2 * num2 * (72f + num * 9f);
			}
			Vector3 vector3 = linearVelocity + requestedAcceleration * deltaTime;
			if ((vector + Vector3.ProjectOnPlane(vector3, Vector3.up) * deltaTime).sqrMagnitude > externalBoundaryRadius * externalBoundaryRadius)
			{
				Vector3 vector4 = linearVelocity - vector2 * num;
				if (magnitude > externalBoundaryRadius)
				{
					Vector3 targetHipsPosition = externalBoundaryCenter + vector2 * (externalBoundaryRadius - 0.15f);
					targetHipsPosition.y = hipsBody.position.y;
					RebaseSimulation(targetHipsPosition, vector4);
				}
				else
				{
					MatchSimulationVelocity(vector4, 1f);
				}
			}
			return Vector3.ClampMagnitude(requestedAcceleration, 250f);
		}

		private bool EnforceJointIntegrity()
		{
			if (!active || boneBodies == null || boneJoints == null || jointRepairCorrections == null || jointRepairBodies == null)
			{
				return false;
			}
			for (int i = 0; i < boneBodies.Length; i++)
			{
				Rigidbody rigidbody = boneBodies[i];
				correctionStartPositions[i] = ((rigidbody != null) ? rigidbody.position : Vector3.zero);
				jointRepairCorrections[i] = Vector3.zero;
				jointRepairBodies[i] = false;
			}
			bool flag = false;
			float num = 0.0016f;
			for (int j = 0; j < boneJoints.Length; j++)
			{
				CharacterJoint characterJoint = boneJoints[j];
				Transform transform = boneTransforms[j];
				if (characterJoint == null || characterJoint.connectedBody == null || transform == null)
				{
					continue;
				}
				Vector3 vector = PhysicsAnchorPosition(boneBodies[j], characterJoint.anchor);
				Vector3 vector2 = PhysicsAnchorPosition(characterJoint.connectedBody, characterJoint.connectedAnchor) - vector;
				if (!IsFinite(vector2) || vector2.sqrMagnitude <= num)
				{
					continue;
				}
				flag = true;
				for (int k = 0; k < boneBodies.Length; k++)
				{
					Transform transform2 = boneTransforms[k];
					if (!(transform2 == null) && (!(transform2 != transform) || transform2.IsChildOf(transform)))
					{
						jointRepairCorrections[k] += vector2;
						jointRepairBodies[k] = true;
					}
				}
			}
			if (!flag)
			{
				return false;
			}
			Vector3 b = ((hipsBody != null && !hipsBody.isKinematic) ? Vector3.ClampMagnitude(hipsBody.linearVelocity, MaximumSimulationSpeed) : Vector3.zero);
			for (int l = 0; l < boneBodies.Length; l++)
			{
				Rigidbody rigidbody2 = boneBodies[l];
				if (!(rigidbody2 == null) && !rigidbody2.isKinematic && jointRepairBodies[l])
				{
					Vector3 vector3 = correctionStartPositions[l] + jointRepairCorrections[l];
					if (IsFinite(vector3))
					{
						rigidbody2.position = vector3;
						rigidbody2.linearVelocity = Vector3.ClampMagnitude(Vector3.Lerp(rigidbody2.linearVelocity, b, 0.88f), MaximumSimulationSpeed);
						rigidbody2.angularVelocity = Vector3.ClampMagnitude(rigidbody2.angularVelocity, 24f);
						rigidbody2.WakeUp();
					}
				}
			}
			return true;
		}

		private static Vector3 PhysicsAnchorPosition(Rigidbody body, Vector3 localAnchor)
		{
			return body.position + body.rotation * Vector3.Scale(localAnchor, body.transform.lossyScale);
		}

		private void PresentRepairedPhysicsPose(bool interpolate = false)
		{
			for (int i = 0; i < boneBodies.Length; i++)
			{
				Rigidbody rigidbody = boneBodies[i];
				if (!(rigidbody == null))
				{
					correctionStartPositions[i] = (interpolate ? rigidbody.transform.position : rigidbody.position);
					jointRepairRotations[i] = (interpolate ? rigidbody.transform.rotation : rigidbody.rotation);
				}
			}
			for (int j = 0; j < boneBodies.Length; j++)
			{
				if (!(boneBodies[j] == null))
				{
					CharacterJoint characterJoint = boneJoints[j];
					Vector3 position = correctionStartPositions[j];
					if (characterJoint != null && characterJoint.connectedBody != null)
					{
						position = characterJoint.connectedBody.transform.TransformPoint(characterJoint.connectedAnchor) - jointRepairRotations[j] * Vector3.Scale(characterJoint.anchor, boneTransforms[j].lossyScale);
					}
					boneTransforms[j].SetPositionAndRotation(position, jointRepairRotations[j]);
				}
			}
		}

		private bool HasSeparatedDisplayedJoint()
		{
			float num = 0.000144f;
			CharacterJoint[] array = boneJoints;
			foreach (CharacterJoint characterJoint in array)
			{
				if (!(characterJoint == null) && !(characterJoint.connectedBody == null))
				{
					Vector3 value = characterJoint.transform.TransformPoint(characterJoint.anchor) - characterJoint.connectedBody.transform.TransformPoint(characterJoint.connectedAnchor);
					if (!IsFinite(value) || value.sqrMagnitude > num)
					{
						return true;
					}
				}
			}
			return false;
		}

		internal void QueuePigTumble(Vector3 direction)
		{
			Vector3 axis = Vector3.Cross(Vector3.up, direction).normalized;
			Vector3 spin = axis * 7f + Vector3.up * 1.2f;
			if (active) ApplyPigTumble(spin);
			else pendingPigSpin = spin;
		}

		private void ApplyPigTumble(Vector3 spin)
		{
			if (!hipsBody || boneBodies == null) return;
			Vector3 center = hipsBody.worldCenterOfMass;
			foreach (var bone in boneBodies)
			{
				if (!bone || bone.isKinematic) continue;
				Vector3 lever = bone.worldCenterOfMass - center;
				bone.linearVelocity += Vector3.Cross(spin, lever);
				bone.angularVelocity += spin;
			}
		}
		public void QueueExternalLaunch(Vector3 velocityChange)
		{
			if (!IsFinite(velocityChange))
			{
				return;
			}
			if (velocityChange.magnitude > 36f)
			{
				MaximumSimulationSpeed = Mathf.Max(MaximumSimulationSpeed, Mathf.Min(60f, velocityChange.magnitude + 8f));
			}
			if (boneBodies != null)
			{
				Rigidbody[] array = boneBodies;
				foreach (Rigidbody rigidbody in array)
				{
					if (rigidbody != null)
					{
						rigidbody.maxLinearVelocity = MaximumSimulationSpeed;
					}
				}
			}
			velocityChange = Vector3.ClampMagnitude(velocityChange, MaximumSimulationSpeed);
			if (!active)
			{
				pendingExternalLaunch = Vector3.ClampMagnitude(pendingExternalLaunch + velocityChange, MaximumSimulationSpeed);
			}
			else
			{
				AddVelocityToActiveBodies(velocityChange);
			}
		}

		private void Awake()
		{
			player = GetComponent<PhysicsPlayerController>();
			rootBody = GetComponent<Rigidbody>();
			CacheBones();
		}

		private void CacheBones()
		{
			Rigidbody[] componentsInChildren = GetComponentsInChildren<Rigidbody>(includeInactive: true);
			int num = 0;
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				if (componentsInChildren[i] != null && componentsInChildren[i] != rootBody)
				{
					num++;
				}
			}
			boneBodies = new Rigidbody[num];
			boneTransforms = new Transform[num];
			boneColliders = new Collider[num];
			boneJoints = new CharacterJoint[num];
			restConnectedAnchors = new Vector3[num];
			collapsedLocalRotations = new Quaternion[num];
			correctionStartPositions = new Vector3[num];
			rootReanchorStartRotations = new Quaternion[num];
			jointRepairCorrections = new Vector3[num];
			jointRepairRotations = new Quaternion[num];
			jointRepairBodies = new bool[num];
			int num2 = 0;
			foreach (Rigidbody rigidbody in componentsInChildren)
			{
				if (!(rigidbody == null) && !(rigidbody == rootBody))
				{
					boneBodies[num2] = rigidbody;
					boneTransforms[num2] = rigidbody.transform;
					boneColliders[num2] = rigidbody.GetComponent<Collider>();
					boneJoints[num2] = rigidbody.GetComponent<CharacterJoint>();
					CharacterJoint characterJoint = boneJoints[num2];
					if (characterJoint != null && characterJoint.connectedBody != null)
					{
						restConnectedAnchors[num2] = characterJoint.connectedBody.transform.InverseTransformPoint(rigidbody.transform.TransformPoint(characterJoint.anchor));
					}
					if (boneJoints[num2] == null)
					{
						hips = rigidbody.transform;
						hipsBody = rigidbody;
					}
					num2++;
				}
			}
			if (hips == null && num > 0)
			{
				hips = boneBodies[0].transform;
				hipsBody = boneBodies[0];
			}
			head = ResolveHeadBone();
		}

		private Transform ResolveHeadBone()
		{
			Animator componentInChildren = GetComponentInChildren<Animator>(includeInactive: true);
			if (componentInChildren == null || componentInChildren.avatar == null || !componentInChildren.avatar.isHuman)
			{
				return null;
			}
			return componentInChildren.GetBoneTransform(HumanBodyBones.Head);
		}

		private void Update()
		{
			TrackRootVelocity();
			if (player == null)
			{
				return;
			}
			bool flag = player.IsCollapsed && HasBodies;
			if (flag != active)
			{
				SetRagdollActive(flag);
			}
			if (!active && blendWeight > 0f)
			{
				blendWeight -= Time.deltaTime / Mathf.Max(0.05f, getUpBlendSeconds);
				if (blendWeight < 0f)
				{
					blendWeight = 0f;
				}
			}
		}

		private void TrackRootVelocity()
		{
			Vector3 position = base.transform.position;
			float deltaTime = Time.deltaTime;
			if (!trackingPrimed || deltaTime <= 0f)
			{
				trackingPrimed = true;
				trackedRootPosition = position;
				return;
			}
			Vector3 b = (position - trackedRootPosition) / deltaTime;
			trackedRootPosition = position;
			if (b.sqrMagnitude > 900f)
			{
				b = Vector3.zero;
			}
			trackedRootVelocity = Vector3.Lerp(trackedRootVelocity, b, 0.35f);
		}

		private void SetRagdollActive(bool value)
		{
			if (!value && active && player != null && player.IsOwner && player.CameraPivot != null)
			{
				Transform cameraPivot = player.CameraPivot;
				cameraRecoveryStartPosition = cameraPivot.position;
				cameraRecoveryStartRotation = cameraPivot.rotation;
				cameraRecoveryStartedAt = Time.unscaledTime;
				cameraRecoveryActive = true;
			}
			active = value;
            // Physics owns the skeleton while collapsed; an empty Animator still writes its rest pose.
            foreach(var animator in GetComponentsInChildren<Animator>(true)) animator.enabled = !value;
			jointRepairPresentationPending = false;
			if (value)
			{
				CaptureFirstPersonHeadSeat();
			}
			if (!value)
			{
				pendingPigSpin = Vector3.zero;
				MaximumSimulationSpeed = 36f;
				externalFieldAcceleration = Vector3.zero;
				externalFieldExpiresAt = float.NegativeInfinity;
			}
			if (player != null && player.IsOwner)
			{
				player.SetOwnerBodyRevealedForRagdoll(value);
			}
			if (value)
			{
				blendWeight = 0f;
				SeatJointAnchors();
				ConfigureJointIntegrityGuards();
				Vector3 linearVelocity = Vector3.ClampMagnitude(Vector3.ClampMagnitude(trackedRootVelocity * collapseVelocityTransfer, maximumCollapseSpeed) + pendingExternalLaunch, MaximumSimulationSpeed);
				pendingExternalLaunch = Vector3.zero;
				for (int i = 0; i < boneBodies.Length; i++)
				{
					Rigidbody rigidbody = boneBodies[i];
					if (!(rigidbody == null))
					{
						if (boneColliders[i] != null)
						{
							boneColliders[i].enabled = true;
						}
						rigidbody.isKinematic = false;
						rigidbody.maxLinearVelocity = MaximumSimulationSpeed;
						rigidbody.maxAngularVelocity = 24f;
						rigidbody.solverIterations = Mathf.Max(rigidbody.solverIterations, 12);
						rigidbody.solverVelocityIterations = Mathf.Max(rigidbody.solverVelocityIterations, 4);
						rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
						rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
						rigidbody.linearVelocity = linearVelocity;
						rigidbody.angularVelocity = Vector3.zero;
					}
				}
				IgnoreSelfCollisions();
				if (pendingPigSpin != Vector3.zero)
				{
					ApplyPigTumble(pendingPigSpin);
					pendingPigSpin = Vector3.zero;
				}
			}
			else
			{
				for (int j = 0; j < boneBodies.Length; j++)
				{
					Transform transform = boneTransforms[j];
					collapsedLocalRotations[j] = ((transform != null) ? transform.localRotation : Quaternion.identity);
					if (boneColliders[j] != null)
					{
						boneColliders[j].enabled = false;
					}
					if (boneBodies[j] != null)
					{
						boneBodies[j].isKinematic = true;
						boneBodies[j].interpolation = RigidbodyInterpolation.None;
						boneBodies[j].collisionDetectionMode = CollisionDetectionMode.Discrete;
					}
				}
				collapsedHipsLocalPosition = ((hips != null) ? hips.localPosition : Vector3.zero);
				blendWeight = 1f;
			}
			player?.NotifyRagdollActive(value);
		}

		private void AddVelocityToActiveBodies(Vector3 velocityChange)
		{
			for (int i = 0; i < boneBodies.Length; i++)
			{
				Rigidbody rigidbody = boneBodies[i];
				if (!(rigidbody == null) && !rigidbody.isKinematic)
				{
					rigidbody.linearVelocity = Vector3.ClampMagnitude(rigidbody.linearVelocity + velocityChange, MaximumSimulationSpeed);
					rigidbody.WakeUp();
				}
			}
		}

		private void IgnoreSelfCollisions()
		{
			for (int i = 0; i < boneColliders.Length; i++)
			{
				Collider collider = boneColliders[i];
				if (collider == null || !collider.enabled)
				{
					continue;
				}
				for (int j = i + 1; j < boneColliders.Length; j++)
				{
					Collider collider2 = boneColliders[j];
					if (!(collider2 == null) && collider2.enabled)
					{
						Physics.IgnoreCollision(collider, collider2, ignore: true);
					}
				}
			}
		}

		private void SeatJointAnchors()
		{
			for (int i = 0; i < boneJoints.Length; i++)
			{
				CharacterJoint characterJoint = boneJoints[i];
				if (!(characterJoint == null) && !(characterJoint.connectedBody == null))
				{
					characterJoint.autoConfigureConnectedAnchor = false;
					Vector3 vector = characterJoint.connectedBody.transform.InverseTransformPoint(characterJoint.transform.TransformPoint(characterJoint.anchor));
					Vector3 vector2 = restConnectedAnchors[i];
					float num = vector2.magnitude * 1.2f + 0.04f / Mathf.Max(0.001f, characterJoint.connectedBody.transform.lossyScale.magnitude / Mathf.Sqrt(3f));
					characterJoint.connectedAnchor = ((IsFinite(vector) && vector.magnitude <= num) ? vector : vector2);
				}
			}
		}

		private void ConfigureJointIntegrityGuards()
		{
			for (int i = 0; i < boneJoints.Length; i++)
			{
				CharacterJoint characterJoint = boneJoints[i];
				if (!(characterJoint == null))
				{
					characterJoint.breakForce = float.PositiveInfinity;
					characterJoint.breakTorque = float.PositiveInfinity;
					characterJoint.enableProjection = true;
					characterJoint.projectionDistance = 0.002f;
					characterJoint.projectionAngle = 9f;
				}
			}
		}

		public void NotifyTeleported()
		{
			trackingPrimed = false;
			trackedRootVelocity = Vector3.zero;
			if (!active)
			{
				return;
			}
			for (int i = 0; i < boneBodies.Length; i++)
			{
				Rigidbody rigidbody = boneBodies[i];
				if (!(rigidbody == null) && !rigidbody.isKinematic)
				{
					rigidbody.linearVelocity = Vector3.zero;
					rigidbody.angularVelocity = Vector3.zero;
				}
			}
		}

		private static bool IsFinite(Vector3 value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y))
			{
				return float.IsFinite(value.z);
			}
			return false;
		}

		private static bool IsFinite(Quaternion value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z))
			{
				return float.IsFinite(value.w);
			}
			return false;
		}

		private void LateUpdate()
		{
			if (active)
			{
				bool repaired = EnforceJointIntegrity();
				if (jointRepairPresentationPending || repaired || HasSeparatedDisplayedJoint())
				{
					PresentRepairedPhysicsPose(interpolate: true);
				}
				jointRepairPresentationPending = false;
				AnchorPresentationToHead();
				return;
			}
			downedCameraPrimed = false;
			BlendOwnerCameraBackToStanding();
			if (blendWeight <= 0f)
			{
				return;
			}
			float t = Mathf.SmoothStep(0f, 1f, blendWeight);
			for (int i = 0; i < boneTransforms.Length; i++)
			{
				Transform transform = boneTransforms[i];
				if (!(transform == null))
				{
					transform.localRotation = Quaternion.Slerp(transform.localRotation, collapsedLocalRotations[i], t);
				}
			}
			if (hips != null)
			{
				hips.localPosition = Vector3.Lerp(hips.localPosition, collapsedHipsLocalPosition, t);
			}
		}

		private void BlendOwnerCameraBackToStanding()
		{
			if (!cameraRecoveryActive || player == null || !player.IsOwner)
			{
				return;
			}
			Transform cameraPivot = player.CameraPivot;
			if (cameraPivot == null)
			{
				cameraRecoveryActive = false;
				return;
			}
			Vector3 position = cameraPivot.position;
			Quaternion rotation = cameraPivot.rotation;
			float num = Mathf.Max(0f, Time.unscaledTime - cameraRecoveryStartedAt);
			float num2 = Vector3.Distance(cameraRecoveryStartPosition, position);
			if (!IsFinite(position) || !IsFinite(cameraRecoveryStartPosition) || num2 > 3.25f)
			{
				cameraPivot.SetPositionAndRotation(position, rotation);
				cameraRecoveryActive = false;
				return;
			}
			float t = 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime / Mathf.Max(0.05f, cameraRecoveryBlendSeconds));
			cameraRecoveryStartPosition = Vector3.Lerp(cameraRecoveryStartPosition, position, t);
			cameraRecoveryStartRotation = Quaternion.Slerp(cameraRecoveryStartRotation, rotation, t);
			Transform headAnchor = HeadAnchor;
			GuardCameraAgainstGround((headAnchor != null) ? headAnchor.position : cameraRecoveryStartPosition, ref cameraRecoveryStartPosition, ref cameraRecoveryStartRotation);
			cameraPivot.SetPositionAndRotation(cameraRecoveryStartPosition, cameraRecoveryStartRotation);
			if ((position - cameraRecoveryStartPosition).sqrMagnitude < 2.5E-05f || num >= cameraRecoveryBlendSeconds * 1.75f)
			{
				cameraPivot.SetPositionAndRotation(position, rotation);
				cameraRecoveryActive = false;
			}
		}

		private void AnchorPresentationToHead()
		{
			if (player == null || !player.IsOwner)
			{
				return;
			}
			Transform cameraPivot = player.CameraPivot;
			if (cameraPivot == null)
			{
				return;
			}
			Vector2 vector = player.ReadOwnerRagdollLookDeltaDegrees();
			ragdollLookYaw = Mathf.Clamp(ragdollLookYaw + vector.x, -62f, 62f);
			ragdollLookPitch = Mathf.Clamp(ragdollLookPitch + vector.y, -32f, 42f);
			if (vitals == null)
			{
				vitals = GetComponent<PlayerVitals>();
			}
			if (vitals != null && vitals.IsDead && TryFindSpectateTarget(out var target))
			{
				FollowFromBehind(cameraPivot, target.transform.position + Vector3.up * 1.1f, Quaternion.Euler(0f, target.ReplicatedViewYaw, 0f) * Vector3.back, 4.2f, 2.2f);
				return;
			}
			Transform transform = ((HeadAnchor != null) ? HeadAnchor : HipsAnchor);
			if (transform == null)
			{
				return;
			}
			if (player.UseThirdPersonTornadoRagdollView)
			{
				Transform transform2 = ((HipsAnchor != null) ? HipsAnchor : transform);
				Vector3 vector2 = Vector3.ProjectOnPlane(base.transform.forward, Vector3.up);
				if (vector2.sqrMagnitude < 0.0001f)
				{
					vector2 = Vector3.forward;
				}
				Vector3 backDirection = Quaternion.AngleAxis(ragdollLookYaw, Vector3.up) * -vector2.normalized;
				float height = Mathf.Lerp(1.15f, 2.25f, Mathf.InverseLerp(-32f, 42f, ragdollLookPitch));
				FollowFromBehind(cameraPivot, transform2.position + Vector3.up * 0.32f, backDirection, 2.5f, height);
			}
			else
			{
				downedCameraPrimed = true;
				Vector3 cameraPosition = transform.TransformPoint(firstPersonHeadLocalPosition);
				Quaternion quaternion = transform.rotation * firstPersonHeadLocalRotation;
				Quaternion quaternion2 = Quaternion.AngleAxis(ragdollLookYaw, Vector3.up);
				Vector3 axis = quaternion2 * (quaternion * Vector3.right);
				Quaternion cameraRotation = Quaternion.AngleAxis(ragdollLookPitch, axis) * quaternion2 * quaternion;
				bool groundGuarded = GuardCameraAgainstGround(transform.position, ref cameraPosition, ref cameraRotation);
				StabilizeGroundedCamera(transform.position, groundGuarded, ref cameraPosition, ref cameraRotation);
				cameraPivot.SetPositionAndRotation(cameraPosition, cameraRotation);
			}
		}

		private void StabilizeGroundedCamera(Vector3 headPosition, bool groundGuarded, ref Vector3 cameraPosition, ref Quaternion cameraRotation)
		{
			if (!groundedCameraSmoothingPrimed || !IsFinite(groundedCameraPosition) || !IsFinite(groundedCameraRotation))
			{
				groundedCameraPosition = cameraPosition;
				groundedCameraRotation = cameraRotation;
				groundedCameraSmoothingPrimed = true;
				return;
			}
			if (!groundGuarded)
			{
				groundedCameraPosition = cameraPosition;
				groundedCameraRotation = cameraRotation;
				return;
			}
			float num = Mathf.Max(0f, Time.unscaledDeltaTime);
			float t = 1f - Mathf.Exp(-24f * num);
			float t2 = 1f - Mathf.Exp(-20f * num);
			groundedCameraPosition = Vector3.Lerp(groundedCameraPosition, cameraPosition, t);
			groundedCameraRotation = Quaternion.Slerp(groundedCameraRotation, cameraRotation, t2);
			GuardCameraAgainstGround(headPosition, ref groundedCameraPosition, ref groundedCameraRotation);
			cameraPosition = groundedCameraPosition;
			cameraRotation = groundedCameraRotation;
		}

		private bool GuardCameraAgainstGround(Vector3 headPosition, ref Vector3 cameraPosition, ref Quaternion cameraRotation)
		{
			if (!IsFinite(headPosition) || !IsFinite(cameraPosition) || !IsFinite(cameraRotation))
			{
				return false;
			}
			int num = Physics.SphereCastNonAlloc(headPosition + Vector3.up * 0.68f, 0.07f, Vector3.down, cameraGroundHits, 1.36f, ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
			bool flag = false;
			RaycastHit raycastHit = default;
			float num2 = float.PositiveInfinity;
			float num3 = 0f;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit2 = cameraGroundHits[i];
				if (!(raycastHit2.collider == null) && !(raycastHit2.normal.y < 0.35f) && !(raycastHit2.point.y > headPosition.y + 0.04f))
				{
					float num4 = Vector3.Dot(cameraPosition - raycastHit2.point, raycastHit2.normal);
					if (!(num4 > 0.42f) && !(raycastHit2.distance >= num2))
					{
						flag = true;
						raycastHit = raycastHit2;
						num2 = raycastHit2.distance;
						num3 = num4;
					}
				}
			}
			if (!flag)
			{
				return false;
			}
			Vector3 normalized = raycastHit.normal.normalized;
			if (num3 < 0.14f)
			{
				cameraPosition += normalized * (0.14f - num3);
			}
			Vector3 vector = cameraRotation * Vector3.forward;
			if (Vector3.Dot(vector, normalized) >= 0.12f)
			{
				return true;
			}
			Vector3 vector2 = Vector3.ProjectOnPlane(vector, normalized);
			if (vector2.sqrMagnitude < 0.0001f)
			{
				vector2 = Vector3.ProjectOnPlane(cameraRotation * Vector3.up, normalized);
			}
			if (vector2.sqrMagnitude < 0.0001f)
			{
				vector2 = Vector3.ProjectOnPlane(base.transform.forward, normalized);
			}
			if (vector2.sqrMagnitude < 0.0001f)
			{
				vector2 = Vector3.forward;
			}
			vector2.Normalize();
			float num5 = Mathf.Sqrt(0.9856f);
			Vector3 vector3 = vector2 * num5 + normalized * 0.12f;
			vector3.Normalize();
			Vector3 vector4 = Vector3.ProjectOnPlane(cameraRotation * Vector3.up, vector3);
			if (vector4.sqrMagnitude < 0.0001f)
			{
				vector4 = Vector3.ProjectOnPlane(normalized, vector3);
			}
			if (vector4.sqrMagnitude < 0.0001f)
			{
				vector4 = Vector3.Cross(vector3, Vector3.right);
			}
			cameraRotation = Quaternion.LookRotation(vector3, vector4.normalized);
			return true;
		}

		private void CaptureFirstPersonHeadSeat()
		{
			if (!(player == null) && player.IsOwner)
			{
				Transform cameraPivot = player.CameraPivot;
				Transform transform = ((HeadAnchor != null) ? HeadAnchor : HipsAnchor);
				if (!(cameraPivot == null) && !(transform == null))
				{
					firstPersonHeadLocalPosition = transform.InverseTransformPoint(cameraPivot.position);
					firstPersonHeadLocalRotation = Quaternion.Inverse(transform.rotation) * cameraPivot.rotation;
					ragdollLookYaw = 0f;
					ragdollLookPitch = 0f;
					downedCameraPrimed = false;
					groundedCameraPosition = cameraPivot.position;
					groundedCameraRotation = cameraPivot.rotation;
					groundedCameraSmoothingPrimed = true;
				}
			}
		}

		private void FollowFromBehind(Transform pivot, Vector3 focus, Vector3 backDirection, float distance, float height)
		{
			Vector3 vector = backDirection.normalized * distance + Vector3.up * height;
			Vector3 vector2 = focus + vector;
			Vector3 vector3 = vector2 - focus;
			float magnitude = vector3.magnitude;
			if (magnitude > 0.001f && Physics.SphereCast(focus, 0.25f, vector3 / magnitude, out var hitInfo, magnitude, ExcludeFrom(-1), QueryTriggerInteraction.Ignore))
			{
				vector2 = focus + vector3 / magnitude * Mathf.Max(0.05f, hitInfo.distance - 0.1f);
			}
			float t = (downedCameraPrimed ? (1f - Mathf.Exp(-8f * Time.deltaTime)) : 1f);
			downedCameraPrimed = true;
			pivot.position = Vector3.Lerp(pivot.position, vector2, t);
			Vector3 vector4 = focus - pivot.position;
			if (vector4.sqrMagnitude > 0.0001f)
			{
				pivot.rotation = Quaternion.Slerp(pivot.rotation, Quaternion.LookRotation(vector4.normalized, Vector3.up), t);
			}
		}

		public void CycleSpectateTarget(int direction)
		{
			List<PhysicsPlayerController> list = new List<PhysicsPlayerController>(4);
			PhysicsPlayerController[] array = UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None);
			foreach (PhysicsPlayerController physicsPlayerController in array)
			{
				if (!(physicsPlayerController == null) && !(physicsPlayerController == player) && !SpectateTargetInvalid(physicsPlayerController))
				{
					list.Add(physicsPlayerController);
				}
			}
			if (list.Count != 0)
			{
				list.Sort((PhysicsPlayerController left, PhysicsPlayerController right) => left.OwnerClientId.CompareTo(right.OwnerClientId));
				int num = list.IndexOf(spectateTarget);
				int index = ((num >= 0) ? ((num + direction + list.Count) % list.Count) : ((direction < 0) ? (list.Count - 1) : 0));
				spectateTarget = list[index];
			}
		}

		private bool TryFindSpectateTarget(out PhysicsPlayerController target)
		{
			if ((spectateTarget == null || SpectateTargetInvalid(spectateTarget)) && Time.unscaledTime >= spectateRefreshAt)
			{
				spectateRefreshAt = Time.unscaledTime + 0.5f;
				spectateTarget = null;
				float num = float.MaxValue;
				PhysicsPlayerController[] array = UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None);
				foreach (PhysicsPlayerController physicsPlayerController in array)
				{
					if (!(physicsPlayerController == null) && !(physicsPlayerController == player) && !SpectateTargetInvalid(physicsPlayerController))
					{
						float sqrMagnitude = (physicsPlayerController.transform.position - base.transform.position).sqrMagnitude;
						if (sqrMagnitude < num)
						{
							num = sqrMagnitude;
							spectateTarget = physicsPlayerController;
						}
					}
				}
			}
			target = spectateTarget;
			return target != null;
		}

		private static bool SpectateTargetInvalid(PhysicsPlayerController candidate)
		{
			if (candidate == null)
			{
				return true;
			}
			PlayerVitals component = candidate.GetComponent<PlayerVitals>();
			if (!(component == null))
			{
				return component.IsDowned;
			}
			return true;
		}
	}
}
