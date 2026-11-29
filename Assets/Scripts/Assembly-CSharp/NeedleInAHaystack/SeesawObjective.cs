using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-1100)]
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(Rigidbody), typeof(HingeJoint))]
	public sealed class SeesawObjective : NetworkBehaviour, IIndoorStageObjective
	{
		[Header("Recipe")]
		[SerializeField]
		[Min(0f)]
		private int stageIndex;

		[SerializeField]
		private IndoorStageSection stageSection;

		[Header("Physics")]
		[SerializeField]
		private Rigidbody beamBody;

		[SerializeField]
		private HingeJoint hinge;

		[SerializeField]
		private Transform liftedEndpoint;

		[SerializeField]
		private IndoorStageButton activationTarget;

		[Tooltip("Every renderer belonging only to this recipe variant, including its high button.")]
		[SerializeField]
		private Renderer[] authoredRenderers = Array.Empty<Renderer>();

		[Tooltip("Every collider belonging only to this recipe variant, including its high button.")]
		[SerializeField]
		private Collider[] authoredColliders = Array.Empty<Collider>();

		[SerializeField]
		[Range(5f, 35f)]
		private float maximumTiltDegrees = 24f;

		[SerializeField]
		[Min(0.1f)]
		private float hingeDamping = 4.5f;

		[SerializeField]
		[Range(0.25f, 2.5f)]
		private float maximumAngularSpeed = 1.4f;

		[Header("Reach gate")]
		[SerializeField]
		[Min(0.25f)]
		private float requiredEndpointRise = 1.65f;

		[SerializeField]
		[Min(0.01f)]
		private float maximumSettledAngularSpeed = 0.28f;

		[SerializeField]
		[Min(0.05f)]
		private float settledHoldDuration = 0.3f;

		[Header("Certified ballast solution")]
		[Tooltip("Opposing torque the available movable ballast must exceed at its authored placement arm.")]
		[SerializeField]
		[Min(0.1f)]
		private float requiredCounterTorque = 320f;

		[SerializeField]
		[Min(0.25f)]
		private float certifiedPlacementLeverArm = 3.25f;

		[SerializeField]
		[Range(1f, 2f)]
		private float torqueSafetyFactor = 1.15f;

		[Tooltip("Cancels a bounded share of a player's gravity torque so household ballast can physically lift an 80 kg crew member.")]
		[SerializeField]
		[Range(0f, 0.9f)]
		private float playerCounterbalanceAssist = 0.72f;

		[Tooltip("Array ordering must match SeededSupplyPile's recipe witness bit ordering.")]
		[SerializeField]
		private GrabbableBody[] certifiedBallast = Array.Empty<GrabbableBody>();

		private readonly NetworkVariable<bool> networkSatisfied = new NetworkVariable<bool>(value: false);

		private float restingEndpointHeight;

		private float settledTime;

		private bool activeForRecipe;

		private bool ballastCertified;

		private bool endpointGeometryCertified;

		private float certifiedBallastTorque;

		private float certifiedMaximumEndpointRise;

		private uint activeWitnessMask;

		private int activeRequiredTorqueTenths;

		private bool localSatisfied;

		private readonly Collider[] playerAssistOverlaps = new Collider[16];

		private readonly HashSet<int> assistedPlayerBodies = new HashSet<int>();

		private bool presentationCaptured;

		private bool[] authoredRendererEnabled = Array.Empty<bool>();

		private bool[] authoredColliderEnabled = Array.Empty<bool>();

		private bool authoredBodyIsKinematic;

		private bool authoredBodyUseGravity;

		private bool authoredBodyDetectCollisions;

		public int StageIndex => stageIndex;

		public IndoorStageObjectiveKind ObjectiveKind => IndoorStageObjectiveKind.Seesaw;

		public bool IsSatisfied
		{
			get
			{
				if (!base.IsSpawned)
				{
					return localSatisfied;
				}
				return networkSatisfied.Value;
			}
		}

		public bool IsActiveForRecipe => activeForRecipe;

		public bool HasCertifiedSoloSolution
		{
			get
			{
				if (ballastCertified)
				{
					return endpointGeometryCertified;
				}
				return false;
			}
		}

		public float CertifiedBallastTorque => certifiedBallastTorque;

		public float CertifiedMaximumEndpointRise => certifiedMaximumEndpointRise;

		public float EndpointRise
		{
			get
			{
				if (!(liftedEndpoint != null))
				{
					return 0f;
				}
				return liftedEndpoint.position.y - restingEndpointHeight;
			}
		}

		public uint ActiveWitnessMask => activeWitnessMask;

		public event Action<SeesawObjective> Satisfied;

		private void Reset()
		{
			stageSection = GetComponentInParent<IndoorStageSection>();
			beamBody = GetComponent<Rigidbody>();
			hinge = GetComponent<HingeJoint>();
		}

		private void Awake()
		{
			ResolveReferences();
			ResolveRecipePresentationParts();
			CaptureAuthoredState();
			CaptureRestingEndpoint();
			ConfigureHingeSafety();
			CertifyAuthoredBallast();
		}

		private void OnValidate()
		{
			stageIndex = Mathf.Max(0, stageIndex);
			maximumTiltDegrees = Mathf.Clamp(maximumTiltDegrees, 5f, 35f);
			hingeDamping = Mathf.Max(0.1f, hingeDamping);
			maximumAngularSpeed = Mathf.Clamp(maximumAngularSpeed, 0.25f, 2.5f);
			requiredEndpointRise = Mathf.Max(0.25f, requiredEndpointRise);
			maximumSettledAngularSpeed = Mathf.Max(0.01f, maximumSettledAngularSpeed);
			settledHoldDuration = Mathf.Max(0.05f, settledHoldDuration);
			requiredCounterTorque = Mathf.Max(0.1f, requiredCounterTorque);
			certifiedPlacementLeverArm = Mathf.Max(0.25f, certifiedPlacementLeverArm);
			torqueSafetyFactor = Mathf.Clamp(torqueSafetyFactor, 1f, 2f);
			playerCounterbalanceAssist = Mathf.Clamp(playerCounterbalanceAssist, 0f, 0.9f);
			if (certifiedBallast == null)
			{
				certifiedBallast = Array.Empty<GrabbableBody>();
			}
			if (authoredRenderers == null)
			{
				authoredRenderers = Array.Empty<Renderer>();
			}
			if (authoredColliders == null)
			{
				authoredColliders = Array.Empty<Collider>();
			}
			ResolveReferences();
			ConfigureHingeSafety();
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			if (base.IsServer)
			{
				networkSatisfied.Value = localSatisfied;
			}
		}

		private void FixedUpdate()
		{
			if (!activeForRecipe || !HasServerPhysicsAuthority() || !HasCertifiedSoloSolution || beamBody == null || beamBody.isKinematic || hinge == null || liftedEndpoint == null || activationTarget == null || IndoorStageDirector.Instance == null || !IndoorStageDirector.Instance.IsStageCurrent(stageIndex))
			{
				return;
			}
			ApplyPlayerCounterbalanceServer();
			StabilizeHingeServer();
			if (IsSatisfied)
			{
				return;
			}
			bool num = EndpointRise >= requiredEndpointRise;
			float num2 = Mathf.Abs(Vector3.Dot(beamBody.angularVelocity, GetWorldHingeAxis()));
			if (!num || num2 > maximumSettledAngularSpeed)
			{
				settledTime = 0f;
				return;
			}
			settledTime += Time.fixedDeltaTime;
			if (!(settledTime < settledHoldDuration))
			{
				SetSatisfied(satisfied: true);
				Satisfied?.Invoke(this);
			}
		}

		public void Configure(int configuredStageIndex, Rigidbody configuredBeamBody, HingeJoint configuredHinge, Transform configuredLiftedEndpoint, IndoorStageButton configuredActivationTarget, GrabbableBody[] configuredBallast, float configuredEndpointRise = 1.65f, float configuredCounterTorque = 320f, float configuredPlacementLeverArm = 3.25f, Renderer[] configuredRenderers = null, Collider[] configuredColliders = null)
		{
			Configure(configuredStageIndex, GetComponentInParent<IndoorStageSection>(), configuredBeamBody, configuredHinge, configuredLiftedEndpoint, configuredActivationTarget, configuredBallast, configuredEndpointRise, configuredCounterTorque, configuredPlacementLeverArm, configuredRenderers, configuredColliders);
		}

		public void Configure(int configuredStageIndex, IndoorStageSection configuredStageSection, Rigidbody configuredBeamBody, HingeJoint configuredHinge, Transform configuredLiftedEndpoint, IndoorStageButton configuredActivationTarget, GrabbableBody[] configuredBallast, float configuredEndpointRise = 1.65f, float configuredCounterTorque = 320f, float configuredPlacementLeverArm = 3.25f, Renderer[] configuredRenderers = null, Collider[] configuredColliders = null)
		{
			stageIndex = Mathf.Max(0, configuredStageIndex);
			stageSection = ((configuredStageSection != null) ? configuredStageSection : GetComponentInParent<IndoorStageSection>());
			beamBody = ((configuredBeamBody != null) ? configuredBeamBody : GetComponent<Rigidbody>());
			hinge = ((configuredHinge != null) ? configuredHinge : GetComponent<HingeJoint>());
			liftedEndpoint = configuredLiftedEndpoint;
			activationTarget = configuredActivationTarget;
			certifiedBallast = configuredBallast ?? Array.Empty<GrabbableBody>();
			authoredRenderers = configuredRenderers;
			authoredColliders = configuredColliders;
			ResolveRecipePresentationParts();
			requiredEndpointRise = Mathf.Max(0.25f, configuredEndpointRise);
			requiredCounterTorque = Mathf.Max(0.1f, configuredCounterTorque);
			certifiedPlacementLeverArm = Mathf.Max(0.25f, configuredPlacementLeverArm);
			presentationCaptured = false;
			CaptureAuthoredState();
			CaptureRestingEndpoint();
			ConfigureHingeSafety();
			CertifyAuthoredBallast();
		}

		public void ApplyRecipe(IndoorStageRecipe recipe)
		{
			bool flag = recipe.StageIndex == stageIndex && recipe.ObjectiveKind == IndoorStageObjectiveKind.Seesaw;
			activeWitnessMask = (flag ? recipe.SeesawWitnessMask : 0u);
			activeRequiredTorqueTenths = (flag ? recipe.SeesawRequiredTorqueTenths : 0);
			activeForRecipe = flag;
			ApplyRecipeSelection(flag);
			CertifyAuthoredBallast();
			settledTime = 0f;
			if (!flag && HasServerPhysicsAuthority())
			{
				SetSatisfied(satisfied: false);
			}
		}

		public void ResetObjectiveServer()
		{
			if (HasServerPhysicsAuthority())
			{
				settledTime = 0f;
				SetSatisfied(satisfied: false);
				CertifyAuthoredBallast();
			}
		}

		public static bool TryCertifyBallastTorque(IReadOnlyList<float> ballastMasses, float gravityMagnitude, float placementLeverArm, float requiredTorque, float safetyFactor, out float availableTorque)
		{
			availableTorque = 0f;
			if (ballastMasses == null || ballastMasses.Count == 0 || !IsFinite(gravityMagnitude) || gravityMagnitude <= 0f || !IsFinite(placementLeverArm) || placementLeverArm <= 0f || !IsFinite(requiredTorque) || requiredTorque <= 0f || !IsFinite(safetyFactor) || safetyFactor < 1f)
			{
				return false;
			}
			for (int i = 0; i < ballastMasses.Count; i++)
			{
				float num = ballastMasses[i];
				if (IsFinite(num) && !(num <= 0f))
				{
					availableTorque += num * gravityMagnitude * placementLeverArm;
				}
			}
			return availableTorque >= requiredTorque * safetyFactor;
		}

		public static bool TryCertifyWitnessTorque(IReadOnlyList<float> catalogMasses, uint witnessMask, float gravityMagnitude, float placementLeverArm, float requiredTorque, float safetyFactor, out float availableTorque)
		{
			availableTorque = 0f;
			if (catalogMasses == null || witnessMask == 0)
			{
				return false;
			}
			List<float> list = new List<float>(Mathf.Min(catalogMasses.Count, 32));
			uint num = 0u;
			int num2 = Mathf.Min(catalogMasses.Count, 32);
			for (int i = 0; i < num2; i++)
			{
				uint num3 = (uint)(1 << i);
				if ((witnessMask & num3) != 0)
				{
					float num4 = catalogMasses[i];
					if (!IsFinite(num4) || num4 <= 0f)
					{
						return false;
					}
					num |= num3;
					list.Add(num4);
				}
			}
			if (num == witnessMask)
			{
				return TryCertifyBallastTorque(list, gravityMagnitude, placementLeverArm, requiredTorque, safetyFactor, out availableTorque);
			}
			return false;
		}

		public static bool TryCertifyEndpointRise(float horizontalLeverArm, float initialVerticalOffset, float maximumTiltDegrees, float requiredRise, out float maximumRise)
		{
			maximumRise = 0f;
			if (!IsFinite(horizontalLeverArm) || horizontalLeverArm <= 0f || !IsFinite(initialVerticalOffset) || !IsFinite(maximumTiltDegrees) || maximumTiltDegrees <= 0f || !IsFinite(requiredRise) || requiredRise <= 0f)
			{
				return false;
			}
			float f = Mathf.Clamp(maximumTiltDegrees, 0f, 89f) * (MathF.PI / 180f);
			maximumRise = horizontalLeverArm * Mathf.Sin(f) + initialVerticalOffset * (Mathf.Cos(f) - 1f);
			return maximumRise + 0.0001f >= requiredRise;
		}

		private void StabilizeHingeServer()
		{
			Vector3 worldHingeAxis = GetWorldHingeAxis();
			float num = Vector3.Dot(beamBody.angularVelocity, worldHingeAxis);
			float num2 = Mathf.Clamp(num, 0f - maximumAngularSpeed, maximumAngularSpeed);
			if (!Mathf.Approximately(num, num2))
			{
				beamBody.angularVelocity += worldHingeAxis * (num2 - num);
				num = num2;
			}
			beamBody.AddTorque(-worldHingeAxis * num * hingeDamping, ForceMode.Acceleration);
		}

		private void ApplyPlayerCounterbalanceServer()
		{
			if (playerCounterbalanceAssist <= 0f || beamBody == null || liftedEndpoint == null)
			{
				return;
			}
			Collider component = GetComponent<Collider>();
			if (component == null || !component.enabled)
			{
				return;
			}
			Bounds bounds = component.bounds;
			Vector3 center = bounds.center + Vector3.up * 0.9f;
			Vector3 halfExtents = new Vector3(Mathf.Max(0.1f, bounds.extents.x - 0.08f), 1.25f, Mathf.Max(0.1f, bounds.extents.z - 0.08f));
			int num = Physics.OverlapBoxNonAlloc(center, halfExtents, playerAssistOverlaps, base.transform.rotation, -1, QueryTriggerInteraction.Ignore);
			assistedPlayerBodies.Clear();
			Vector3 worldHingeAxis = GetWorldHingeAxis();
			Vector3 vector = hinge.transform.TransformPoint(hinge.anchor);
			Vector3 rhs = Vector3.ProjectOnPlane(liftedEndpoint.position - vector, worldHingeAxis);
			for (int i = 0; i < num; i++)
			{
				Rigidbody rigidbody = ((playerAssistOverlaps[i] != null) ? playerAssistOverlaps[i].attachedRigidbody : null);
				if (!(rigidbody == null) && assistedPlayerBodies.Add(rigidbody.GetInstanceID()) && rigidbody.TryGetComponent<PhysicsPlayerController>(out var component2) && component2.IsGrounded && !(component2.GroundedOn == null) && !(component2.GroundedOn.attachedRigidbody != beamBody) && !(Vector3.Dot(Vector3.ProjectOnPlane(rigidbody.worldCenterOfMass - vector, worldHingeAxis), rhs) <= 0f))
				{
					float num2 = Vector3.Dot(Vector3.Cross(rigidbody.worldCenterOfMass - vector, rigidbody.mass * Physics.gravity), worldHingeAxis);
					beamBody.AddTorque(worldHingeAxis * ((0f - num2) * playerCounterbalanceAssist), ForceMode.Force);
				}
			}
		}

		private void ConfigureHingeSafety()
		{
			if (beamBody != null)
			{
				beamBody.maxAngularVelocity = Mathf.Min(Mathf.Max(0.25f, maximumAngularSpeed), 2.5f);
				beamBody.angularDamping = Mathf.Max(beamBody.angularDamping, 0.35f);
			}
			if (!(hinge == null))
			{
				JointLimits limits = hinge.limits;
				limits.min = 0f - maximumTiltDegrees;
				limits.max = maximumTiltDegrees;
				limits.bounciness = 0f;
				limits.bounceMinVelocity = 0f;
				limits.contactDistance = Mathf.Min(2f, maximumTiltDegrees * 0.15f);
				hinge.limits = limits;
				hinge.useLimits = true;
				hinge.useMotor = false;
				hinge.enableCollision = false;
				hinge.enablePreprocessing = true;
				hinge.breakForce = float.PositiveInfinity;
				hinge.breakTorque = float.PositiveInfinity;
			}
		}

		private void CertifyAuthoredBallast()
		{
			List<float> list = new List<float>(certifiedBallast.Length);
			for (int i = 0; i < certifiedBallast.Length; i++)
			{
				GrabbableBody grabbableBody = certifiedBallast[i];
				list.Add((grabbableBody != null && grabbableBody.Body != beamBody) ? grabbableBody.BaseMass : 0f);
			}
			float magnitude = Physics.gravity.magnitude;
			float num = ((activeRequiredTorqueTenths > 0) ? ((float)activeRequiredTorqueTenths * 0.1f) : requiredCounterTorque);
			ballastCertified = TryCertifyWitnessTorque(list, activeWitnessMask, magnitude, certifiedPlacementLeverArm, num, torqueSafetyFactor, out certifiedBallastTorque);
			ResolveEndpointGeometry(out var horizontalLeverArm, out var initialVerticalOffset);
			endpointGeometryCertified = TryCertifyEndpointRise(horizontalLeverArm, initialVerticalOffset, maximumTiltDegrees, requiredEndpointRise, out certifiedMaximumEndpointRise);
			if (activeForRecipe && (!ballastCertified || !endpointGeometryCertified) && Application.isPlaying)
			{
				Debug.LogError($"{base.name} has no certified ballast solution: {certifiedBallastTorque:0.#} N*m " + $"available, {num * torqueSafetyFactor:0.#} N*m required; " + $"maximum endpoint rise {certifiedMaximumEndpointRise:0.##} m, " + $"required {requiredEndpointRise:0.##} m.", this);
			}
		}

		private void ResolveEndpointGeometry(out float horizontalLeverArm, out float initialVerticalOffset)
		{
			horizontalLeverArm = 0f;
			initialVerticalOffset = 0f;
			if (!(hinge == null) && !(liftedEndpoint == null))
			{
				Vector3 vector = hinge.transform.TransformPoint(hinge.anchor);
				Vector3 lhs = liftedEndpoint.position - vector;
				Vector3 worldHingeAxis = GetWorldHingeAxis();
				Vector3 rhs = Vector3.Cross(Vector3.up, worldHingeAxis);
				if (!(rhs.sqrMagnitude <= 1E-06f))
				{
					rhs.Normalize();
					horizontalLeverArm = Mathf.Abs(Vector3.Dot(lhs, rhs));
					initialVerticalOffset = Vector3.Dot(lhs, Vector3.up);
				}
			}
		}

		private void CaptureRestingEndpoint()
		{
			if (liftedEndpoint != null)
			{
				restingEndpointHeight = liftedEndpoint.position.y;
			}
		}

		private void CaptureAuthoredState()
		{
			if (!presentationCaptured)
			{
				if (authoredRenderers == null)
				{
					authoredRenderers = Array.Empty<Renderer>();
				}
				if (authoredColliders == null)
				{
					authoredColliders = Array.Empty<Collider>();
				}
				authoredRendererEnabled = new bool[authoredRenderers.Length];
				for (int i = 0; i < authoredRenderers.Length; i++)
				{
					Renderer renderer = authoredRenderers[i];
					authoredRendererEnabled[i] = renderer != null && renderer.enabled;
				}
				authoredColliderEnabled = new bool[authoredColliders.Length];
				for (int j = 0; j < authoredColliders.Length; j++)
				{
					Collider collider = authoredColliders[j];
					authoredColliderEnabled[j] = collider != null && collider.enabled;
				}
				if (beamBody != null)
				{
					authoredBodyIsKinematic = false;
					authoredBodyUseGravity = true;
					authoredBodyDetectCollisions = true;
				}
				presentationCaptured = true;
			}
		}

		private void ApplyRecipeSelection(bool selected)
		{
			CaptureAuthoredState();
			bool flag = selected && (stageSection == null || stageSection.RuntimeState != IndoorStageSectionState.Future);
			bool flag2 = selected && (stageSection == null || stageSection.RuntimeState == IndoorStageSectionState.Active);
			for (int i = 0; i < authoredRenderers.Length; i++)
			{
				Renderer renderer = authoredRenderers[i];
				if (!(renderer == null))
				{
					renderer.forceRenderingOff = !selected;
					if (selected && i < authoredRendererEnabled.Length)
					{
						renderer.enabled = authoredRendererEnabled[i];
					}
				}
			}
			for (int j = 0; j < authoredColliders.Length; j++)
			{
				Collider collider = authoredColliders[j];
				if (collider != null)
				{
					collider.enabled = flag && j < authoredColliderEnabled.Length && authoredColliderEnabled[j];
				}
			}
			if (beamBody == null || !HasServerPhysicsAuthority())
			{
				return;
			}
			IndoorStageDirector instance = IndoorStageDirector.Instance;
			if (!flag2 || (instance != null && !instance.IsStageCurrent(stageIndex)))
			{
				beamBody.linearVelocity = Vector3.zero;
				beamBody.angularVelocity = Vector3.zero;
				beamBody.useGravity = false;
				beamBody.detectCollisions = false;
				beamBody.isKinematic = true;
				beamBody.Sleep();
			}
			else
			{
				beamBody.isKinematic = authoredBodyIsKinematic;
				beamBody.useGravity = authoredBodyUseGravity;
				beamBody.detectCollisions = authoredBodyDetectCollisions;
				if (!beamBody.isKinematic)
				{
					beamBody.WakeUp();
				}
			}
		}

		private void SetSatisfied(bool satisfied)
		{
			localSatisfied = satisfied;
			if (base.IsSpawned && base.IsServer)
			{
				networkSatisfied.Value = satisfied;
			}
		}

		private Vector3 GetWorldHingeAxis()
		{
			if (hinge == null)
			{
				return base.transform.right;
			}
			Vector3 normalized = hinge.transform.TransformDirection(hinge.axis).normalized;
			if (!(normalized.sqrMagnitude > 0.9f))
			{
				return base.transform.right;
			}
			return normalized;
		}

		private void ResolveReferences()
		{
			if (stageSection == null)
			{
				stageSection = GetComponentInParent<IndoorStageSection>();
			}
			if (beamBody == null)
			{
				beamBody = GetComponent<Rigidbody>();
			}
			if (hinge == null)
			{
				hinge = GetComponent<HingeJoint>();
			}
		}

		private void ResolveRecipePresentationParts()
		{
			if (authoredRenderers == null || authoredRenderers.Length == 0)
			{
				authoredRenderers = MergeUniqueComponents(GetComponentsInChildren<Renderer>(includeInactive: true), (activationTarget != null) ? activationTarget.GetComponentsInChildren<Renderer>(includeInactive: true) : Array.Empty<Renderer>());
			}
			if (authoredColliders == null || authoredColliders.Length == 0)
			{
				authoredColliders = MergeUniqueComponents(GetComponentsInChildren<Collider>(includeInactive: true), (activationTarget != null) ? activationTarget.GetComponentsInChildren<Collider>(includeInactive: true) : Array.Empty<Collider>());
			}
		}

		private static T[] MergeUniqueComponents<T>(T[] first, T[] second) where T : Component
		{
			List<T> list = new List<T>(((first != null) ? first.Length : 0) + ((second != null) ? second.Length : 0));
			if (first != null)
			{
				for (int i = 0; i < first.Length; i++)
				{
					if (first[i] != null && !list.Contains(first[i]))
					{
						list.Add(first[i]);
					}
				}
			}
			if (second != null)
			{
				for (int j = 0; j < second.Length; j++)
				{
					if (second[j] != null && !list.Contains(second[j]))
					{
						list.Add(second[j]);
					}
				}
			}
			return list.ToArray();
		}

		private bool HasServerPhysicsAuthority()
		{
			if (base.IsSpawned)
			{
				return base.IsServer;
			}
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton == null) && singleton.IsListening)
			{
				return singleton.IsServer;
			}
			return true;
		}

		private static bool IsFinite(float value)
		{
			if (!float.IsNaN(value))
			{
				return !float.IsInfinity(value);
			}
			return false;
		}

		protected override void __initializeVariables()
		{
			if (networkSatisfied == null)
			{
				throw new Exception("SeesawObjective.networkSatisfied cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkSatisfied.Initialize(this);
			__nameNetworkVariable(networkSatisfied, "networkSatisfied");
			NetworkVariableFields.Add(networkSatisfied);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "SeesawObjective";
		}
	}
}
