using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(Rigidbody))]
	public sealed class SuperGlueBond : NetworkBehaviour
	{
		internal struct ReplicatedBondState : INetworkSerializable, IEquatable<ReplicatedBondState>
		{
			public SuperGlueBondPhase Phase;

			public NetworkObjectReference CoatedObject;

			public int CoatedPointIndex;

			public NetworkObjectReference BondedObject;

			public int BondedPointIndex;

			public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
			{
				serializer.SerializeValue(ref Phase, default(FastBufferWriter.ForEnums));
				serializer.SerializeValue(ref CoatedObject, default(FastBufferWriter.ForNetworkSerializable));
				serializer.SerializeValue(ref CoatedPointIndex, default(FastBufferWriter.ForPrimitives));
				serializer.SerializeValue(ref BondedObject, default(FastBufferWriter.ForNetworkSerializable));
				serializer.SerializeValue(ref BondedPointIndex, default(FastBufferWriter.ForPrimitives));
			}

			public bool Equals(ReplicatedBondState other)
			{
				if (Phase == other.Phase && CoatedObject.Equals(other.CoatedObject) && CoatedPointIndex == other.CoatedPointIndex && BondedObject.Equals(other.BondedObject))
				{
					return BondedPointIndex == other.BondedPointIndex;
				}
				return false;
			}

			public override bool Equals(object obj)
			{
				if (obj is ReplicatedBondState other)
				{
					return Equals(other);
				}
				return false;
			}

			public override int GetHashCode()
			{
				return ((((((((int)Phase * 397) ^ CoatedObject.GetHashCode()) * 397) ^ CoatedPointIndex) * 397) ^ BondedObject.GetHashCode()) * 397) ^ BondedPointIndex;
			}
		}

		private const float ProtectedBodyCacheSeconds = 0.5f;

		[Header("References")]
		[SerializeField]
		private SuperGlueItem ownerItem;

		[Tooltip("Optional authored patch renderer. A cosmetic cylinder is created at runtime when empty.")]
		[SerializeField]
		private Renderer patchRenderer;

		[Tooltip("Optional authored seam line. A cosmetic LineRenderer is created at runtime when empty.")]
		[SerializeField]
		private LineRenderer bondLine;

		[SerializeField]
		private Material coatedMaterialTemplate;

		[SerializeField]
		private Material bondedMaterialTemplate;

		[Header("Automatic fusion")]
		[SerializeField]
		private LayerMask candidateLayers = -1;

		[SerializeField]
		[Min(0.05f)]
		private float bondSearchRadius = 0.28f;

		[Tooltip("Short magnetic reach in front of the coated face. Compatible nearby faces square up and snap flush before the permanent weld is installed.")]
		[SerializeField]
		[Min(0.05f)]
		private float magneticSnapDistance = 0.34f;

		[Tooltip("Maximum point-to-point gap. Kept close to collider contact so glue cannot weld across air.")]
		[SerializeField]
		[Min(0.005f)]
		private float maximumSurfaceDistance = 0.065f;

		[SerializeField]
		[Min(0f)]
		private float maximumTangentialOffset = 0.16f;

		[SerializeField]
		[Range(0f, 1f)]
		private float minimumOpposingNormalDot = 0.9f;

		[Tooltip("Facing tolerance used before the final pose is squared. Allows visibly misaligned props to snap cleanly.")]
		[SerializeField]
		[Range(0f, 1f)]
		private float minimumSnapFacingDot = 0.55f;

		[SerializeField]
		[Min(0f)]
		private float maximumPenetration = 0.045f;

		[Tooltip("Largest host-authoritative reposition allowed while squaring the approaching prop.")]
		[SerializeField]
		[Min(0.05f)]
		private float maximumSnapTranslation = 2.25f;

		[Tooltip("Fast-moving props must settle before an irreversible weld is created.")]
		[SerializeField]
		[Min(0f)]
		private float maximumRelativePointSpeed = 1.25f;

		[SerializeField]
		[Min(0.001f)]
		private float snapClearanceInset = 0.018f;

		[Header("Permanent joint")]
		[SerializeField]
		private bool disableCollisionBetweenBondedBodies = true;

		[Header("Replicated presentation")]
		[SerializeField]
		[Min(0.05f)]
		private float patchDiameter = 0.34f;

		[SerializeField]
		[Min(0.002f)]
		private float patchThickness = 0.025f;

		[SerializeField]
		[Min(0f)]
		private float patchSurfaceLift = 0.014f;

		[SerializeField]
		[Min(0.005f)]
		private float bondLineWidth = 0.11f;

		[SerializeField]
		private Color coatedColor = new Color(0.48f, 1f, 0.24f, 0.82f);

		[SerializeField]
		private Color bondedColor = new Color(0.2f, 0.92f, 0.12f, 0.96f);

		private readonly NetworkVariable<ReplicatedBondState> replicatedState = new NetworkVariable<ReplicatedBondState>(CreateEmptyState());

		private readonly HashSet<int> visitedBodies = new HashSet<int>();

		private static readonly HashSet<GrabbableBody> ProtectedRepairBodies = new HashSet<GrabbableBody>();

		private static float nextProtectedBodyRefreshTime = float.NegativeInfinity;

		private GrabbableBody serverCoatedBody;

		private GrabbableBody serverBondedBody;

		private int serverCoatedPointIndex = -1;

		private int serverBondedPointIndex = -1;

		private GrabbableBody pendingCandidateBody;

		private int pendingCandidatePointIndex = -1;

		private FixedJoint serverJoint;

		private Material runtimeCoatedMaterial;

		private Material runtimeBondedMaterial;

		private GameObject runtimePatchObject;

		private GameObject runtimeLineObject;

		private bool subscribedToCoatedReset;

		private bool subscribedToBondedReset;

		private bool clearing;

		public SuperGlueBondPhase Phase => replicatedState.Value.Phase;

		public bool HasCoatedSurface => (int)Phase >= 1;

		public bool IsBonded => Phase == SuperGlueBondPhase.Bonded;

		public int CoatedPointIndex => replicatedState.Value.CoatedPointIndex;

		public int BondedPointIndex => replicatedState.Value.BondedPointIndex;

		public SuperGlueItem OwnerItem => ownerItem;

		public Renderer PatchRenderer => patchRenderer;

		public LineRenderer BondLine => bondLine;

		private int RegistryOwnerToken => GetInstanceID();

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetProtectedBodyCache()
		{
			ProtectedRepairBodies.Clear();
			nextProtectedBodyRefreshTime = float.NegativeInfinity;
		}

		private void Reset()
		{
			ownerItem = GetComponent<SuperGlueItem>();
		}

		private void Awake()
		{
			EnsureReferences();
			HidePresentation();
		}

		private void OnValidate()
		{
			EnsureReferences();
			maximumSurfaceDistance = Mathf.Max(0.005f, maximumSurfaceDistance);
			magneticSnapDistance = Mathf.Max(maximumSurfaceDistance, magneticSnapDistance);
			maximumTangentialOffset = Mathf.Max(0f, maximumTangentialOffset);
			minimumOpposingNormalDot = Mathf.Clamp01(minimumOpposingNormalDot);
			minimumSnapFacingDot = Mathf.Clamp01(minimumSnapFacingDot);
			maximumPenetration = Mathf.Max(0f, maximumPenetration);
			maximumSnapTranslation = Mathf.Max(0.05f, maximumSnapTranslation);
			maximumRelativePointSpeed = Mathf.Max(0f, maximumRelativePointSpeed);
			snapClearanceInset = Mathf.Max(0.001f, snapClearanceInset);
			float num = Mathf.Sqrt(maximumSurfaceDistance * maximumSurfaceDistance + maximumTangentialOffset * maximumTangentialOffset);
			bondSearchRadius = Mathf.Max(0.05f, bondSearchRadius, num);
			patchDiameter = Mathf.Max(0.05f, patchDiameter);
			patchThickness = Mathf.Max(0.002f, patchThickness);
			patchSurfaceLift = Mathf.Max(0f, patchSurfaceLift);
			bondLineWidth = Mathf.Max(0.005f, bondLineWidth);
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			NetworkVariable<ReplicatedBondState> networkVariable = replicatedState;
			networkVariable.OnValueChanged = (NetworkVariable<ReplicatedBondState>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<ReplicatedBondState>.OnValueChangedDelegate(HandleReplicatedStateChanged));
			if (base.IsServer && Phase == SuperGlueBondPhase.None)
			{
				SuperGlueBondRegistry.Shared.Release(RegistryOwnerToken);
				replicatedState.Value = CreateEmptyState();
			}
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<ReplicatedBondState> networkVariable = replicatedState;
			networkVariable.OnValueChanged = (NetworkVariable<ReplicatedBondState>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<ReplicatedBondState>.OnValueChangedDelegate(HandleReplicatedStateChanged));
			if (base.IsServer)
			{
				ClearServer(updateReplication: false);
			}
			HidePresentation();
			base.OnNetworkDespawn();
		}

		public override void OnDestroy()
		{
			UnsubscribeEndpointResets();
			DestroyServerJoint();
			SuperGlueBondRegistry.Shared.Release(RegistryOwnerToken);
			if (runtimeCoatedMaterial != null)
			{
				UnityEngine.Object.Destroy(runtimeCoatedMaterial);
			}
			if (runtimeBondedMaterial != null)
			{
				UnityEngine.Object.Destroy(runtimeBondedMaterial);
			}
			if (runtimePatchObject != null)
			{
				UnityEngine.Object.Destroy(runtimePatchObject);
			}
			if (runtimeLineObject != null)
			{
				UnityEngine.Object.Destroy(runtimeLineObject);
			}
			base.OnDestroy();
		}

		private void LateUpdate()
		{
			UpdatePresentation();
		}

		public void ConfigureReferences(SuperGlueItem configuredOwner, Renderer configuredPatchRenderer, LineRenderer configuredBondLine, Material configuredCoatedMaterial, Material configuredBondedMaterial)
		{
			ownerItem = configuredOwner;
			patchRenderer = configuredPatchRenderer;
			bondLine = configuredBondLine;
			coatedMaterialTemplate = configuredCoatedMaterial;
			bondedMaterialTemplate = configuredBondedMaterial;
		}

		internal bool BeginCoatingServer(NetworkObject targetObject, GrabbableBody targetBody, int pointIndex)
		{
			if (!base.IsServer || !base.IsSpawned || targetObject == null || !targetObject.IsSpawned || !IsValidDynamicSideEndpoint(targetBody, pointIndex) || IsProtectedRepairBody(targetBody, forceRefresh: true) || !TryCreateRegistryEndpoint(targetBody, pointIndex, out var endpoint))
			{
				return false;
			}
			ClearServer(updateReplication: false);
			if (!SuperGlueBondRegistry.Shared.TryReserveCoating(RegistryOwnerToken, endpoint))
			{
				return false;
			}
			serverCoatedBody = targetBody;
			serverCoatedPointIndex = pointIndex;
			SubscribeCoatedReset();
			replicatedState.Value = new ReplicatedBondState
			{
				Phase = SuperGlueBondPhase.Coated,
				CoatedObject = new NetworkObjectReference(targetObject),
				CoatedPointIndex = pointIndex,
				BondedPointIndex = -1
			};
			return true;
		}

		internal bool ServerTick()
		{
			if (!base.IsServer || !base.IsSpawned || Phase == SuperGlueBondPhase.None || !EnsureCoatedEndpoint())
			{
				return false;
			}
			if (Phase == SuperGlueBondPhase.Coated)
			{
				if (TryFindCompatibleEndpoint(out var candidateObject, out var candidateBody, out var candidatePointIndex))
				{
					pendingCandidateBody = candidateBody;
					pendingCandidatePointIndex = candidatePointIndex;
					if (!CreatePermanentBondServer(candidateObject, candidateBody, candidatePointIndex))
					{
						ResetPendingCandidate();
					}
				}
				else
				{
					ResetPendingCandidate();
				}
				return true;
			}
			if (!EnsureBondedEndpoint())
			{
				return false;
			}
			if (serverJoint != null && serverJoint.connectedBody != serverBondedBody.Body)
			{
				DestroyServerJoint();
			}
			if (serverJoint == null)
			{
				if (AreConnectedByFixedJointPath(serverCoatedBody.Body, serverBondedBody.Body))
				{
					return true;
				}
				return CreateServerJoint(serverCoatedBody, serverCoatedPointIndex, serverBondedBody, serverBondedPointIndex);
			}
			return true;
		}

		internal void ResetBondServer()
		{
			if (base.IsServer)
			{
				ClearServer(updateReplication: true);
			}
		}

		internal void ClearConsumedBondServer()
		{
			if (base.IsServer)
			{
				ClearServer(updateReplication: true);
			}
		}

		private bool TryFindCompatibleEndpoint(out NetworkObject candidateObject, out GrabbableBody candidateBody, out int candidatePointIndex)
		{
			candidateObject = null;
			candidateBody = null;
			candidatePointIndex = -1;
			if (!SuperGlueSurfaceRules.TryGetSideFaceGeometry(serverCoatedBody, serverCoatedPointIndex, out var geometry) || HasAnyJointConnection(serverCoatedBody.Body, allowFixedJoints: true))
			{
				return false;
			}
			float num = 0f - maximumPenetration;
			float num2 = magneticSnapDistance;
			float a = (num2 - num) * 0.5f + 0.025f;
			Collider[] array = Physics.OverlapBox(geometry.Center + geometry.Normal * ((num + num2) * 0.5f), orientation: Quaternion.LookRotation(geometry.Normal, geometry.AxisV), halfExtents: new Vector3(geometry.HalfWidth + maximumTangentialOffset, geometry.HalfHeight + maximumTangentialOffset, Mathf.Max(a, 0.025f)), layerMask: candidateLayers, queryTriggerInteraction: QueryTriggerInteraction.Ignore);
			visitedBodies.Clear();
			float num3 = float.MaxValue;
			for (int i = 0; i < array.Length; i++)
			{
				GrabbableBody grabbableBody = ((array[i] != null) ? array[i].GetComponentInParent<GrabbableBody>() : null);
				if (grabbableBody == null || grabbableBody == serverCoatedBody || grabbableBody.Body == serverCoatedBody.Body || !visitedBodies.Add(grabbableBody.GetInstanceID()) || grabbableBody.Body == null || grabbableBody.Body.isKinematic || grabbableBody.SupportedMass > 0.05f || IsProtectedRepairBody(grabbableBody) || HasAnyJointConnection(grabbableBody.Body, allowFixedJoints: false) || !CanReplicateSnap(grabbableBody) || AreAlreadyFixedTogether(serverCoatedBody.Body, grabbableBody.Body))
				{
					continue;
				}
				NetworkObject component = grabbableBody.GetComponent<NetworkObject>();
				GrabPointSet component2 = grabbableBody.GetComponent<GrabPointSet>();
				if (component == null || !component.IsSpawned || component2 == null)
				{
					continue;
				}
				for (int j = 0; j < 6; j++)
				{
					int num4 = j * 9 + 4;
					if (TryCreateRegistryEndpoint(grabbableBody, num4, out var endpoint) && SuperGlueBondRegistry.Shared.CanCompleteBond(RegistryOwnerToken, endpoint) && SuperGlueSurfaceRules.TryGetSideFaceGeometry(grabbableBody, num4, out var geometry2) && SuperGlueSurfaceRules.AreOpposingSideFacesCompatible(geometry, geometry2, magneticSnapDistance, maximumTangentialOffset, minimumSnapFacingDot, maximumPenetration, out var coatedContact, out var candidateContact) && SuperGlueSurfaceRules.HasUnobstructedSurfaceGap(coatedContact, serverCoatedBody.transform, candidateContact, grabbableBody.transform, candidateLayers))
					{
						float num5 = (candidateContact - coatedContact).sqrMagnitude + (1f + Vector3.Dot(geometry.Normal, geometry2.Normal)) * 0.025f;
						if (!(num5 >= num3))
						{
							num3 = num5;
							candidateObject = component;
							candidateBody = grabbableBody;
							candidatePointIndex = num4;
						}
					}
				}
			}
			if (candidateObject != null && candidateBody != null)
			{
				return candidatePointIndex >= 0;
			}
			return false;
		}

		private bool CreatePermanentBondServer(NetworkObject candidateObject, GrabbableBody candidateBody, int candidatePointIndex)
		{
			if (Phase != SuperGlueBondPhase.Coated || candidateObject == null || !candidateObject.IsSpawned || candidateBody == null || candidateBody == serverCoatedBody || !IsValidDynamicSideEndpoint(candidateBody, candidatePointIndex) || IsProtectedRepairBody(serverCoatedBody) || IsProtectedRepairBody(candidateBody) || candidateBody.SupportedMass > 0.05f || AreConnectedByFixedJointPath(serverCoatedBody.Body, candidateBody.Body) || HasAnyJointConnection(candidateBody.Body, allowFixedJoints: false) || HasAnyJointConnection(serverCoatedBody.Body, allowFixedJoints: true) || !CanReplicateSnap(candidateBody) || !TryCreateRegistryEndpoint(candidateBody, candidatePointIndex, out var endpoint) || !SuperGlueBondRegistry.Shared.TryCompleteBond(RegistryOwnerToken, endpoint))
			{
				return false;
			}
			if (!TryPrepareSnappedCandidate(candidateBody, candidatePointIndex, out var snappedPose, out var coatedContact, out var _))
			{
				SuperGlueBondRegistry.Shared.RevertCompletion(RegistryOwnerToken);
				return false;
			}
			Rigidbody body = candidateBody.Body;
			Pose pose = new Pose(body.position, body.rotation);
			Vector3 linearVelocity = body.linearVelocity;
			Vector3 angularVelocity = body.angularVelocity;
			ReleaseEndpointHandsServer(serverCoatedBody);
			ReleaseEndpointHandsServer(candidateBody);
			body.position = snappedPose.position;
			body.rotation = snappedPose.rotation;
			Physics.SyncTransforms();
			body.angularVelocity = serverCoatedBody.Body.angularVelocity;
			body.linearVelocity = serverCoatedBody.Body.GetPointVelocity(coatedContact) - Vector3.Cross(body.angularVelocity, coatedContact - body.worldCenterOfMass);
			SnapNetworkPoseServer(candidateBody);
			if (!CreateServerJoint(serverCoatedBody, serverCoatedPointIndex, candidateBody, candidatePointIndex))
			{
				body.position = pose.position;
				body.rotation = pose.rotation;
				body.linearVelocity = linearVelocity;
				body.angularVelocity = angularVelocity;
				Physics.SyncTransforms();
				SnapNetworkPoseServer(candidateBody);
				SuperGlueBondRegistry.Shared.RevertCompletion(RegistryOwnerToken);
				return false;
			}
			serverBondedBody = candidateBody;
			serverBondedPointIndex = candidatePointIndex;
			SubscribeBondedReset();
			ReplicatedBondState value = replicatedState.Value;
			value.Phase = SuperGlueBondPhase.Bonded;
			value.BondedObject = new NetworkObjectReference(candidateObject);
			value.BondedPointIndex = candidatePointIndex;
			replicatedState.Value = value;
			ResetPendingCandidate();
			return true;
		}

		private bool TryPrepareSnappedCandidate(GrabbableBody candidateBody, int candidatePointIndex, out Pose snappedPose, out Vector3 coatedContact, out Vector3 candidateContact)
		{
			snappedPose = default;
			coatedContact = default;
			candidateContact = default;
			if (!SuperGlueSurfaceRules.TryGetSideFaceGeometry(serverCoatedBody, serverCoatedPointIndex, out var geometry) || !SuperGlueSurfaceRules.TryGetSideFaceGeometry(candidateBody, candidatePointIndex, out var geometry2) || !SuperGlueSurfaceRules.AreOpposingSideFacesCompatible(geometry, geometry2, magneticSnapDistance, maximumTangentialOffset, minimumSnapFacingDot, maximumPenetration, out coatedContact, out candidateContact) || !SuperGlueSurfaceRules.HasUnobstructedSurfaceGap(coatedContact, serverCoatedBody.transform, candidateContact, candidateBody.transform, candidateLayers) || !SuperGlueSurfaceRules.IsRelativePointSpeedAcceptable(serverCoatedBody.Body, coatedContact, candidateBody.Body, candidateContact, maximumRelativePointSpeed) || !SuperGlueSurfaceRules.TrySolveFaceSnapPose(geometry2, geometry, candidateBody.Body.position, candidateBody.Body.rotation, candidateContact, coatedContact, maximumSnapTranslation, out snappedPose))
			{
				return false;
			}
			return HasSnapClearance(candidateBody, serverCoatedBody, snappedPose);
		}

		private bool HasSnapClearance(GrabbableBody moving, GrabbableBody stationary, Pose snappedPose)
		{
			GrabPointSet grabPointSet = ((moving != null) ? moving.GetComponent<GrabPointSet>() : null);
			BoxCollider boxCollider = ((grabPointSet != null) ? grabPointSet.SourceCollider : null);
			if (boxCollider == null || stationary == null)
			{
				return false;
			}
			Transform transform = moving.transform;
			Quaternion quaternion = snappedPose.rotation * Quaternion.Inverse(transform.rotation);
			Vector3 vector = boxCollider.transform.TransformPoint(boxCollider.center);
			Vector3 center = snappedPose.position + quaternion * (vector - transform.position);
			Quaternion orientation = quaternion * boxCollider.transform.rotation;
			Vector3 lossyScale = boxCollider.transform.lossyScale;
			Vector3 vector2 = Vector3.Scale(boxCollider.size * 0.5f, new Vector3(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.y), Mathf.Abs(lossyScale.z)));
			vector2 = new Vector3(Mathf.Max(0.001f, vector2.x - snapClearanceInset), Mathf.Max(0.001f, vector2.y - snapClearanceInset), Mathf.Max(0.001f, vector2.z - snapClearanceInset));
			Collider[] array = Physics.OverlapBox(center, vector2, orientation, candidateLayers, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < array.Length; i++)
			{
				Transform transform2 = ((array[i] != null) ? array[i].transform : null);
				if (!(transform2 == null) && !IsPartOf(transform2, moving.transform) && !IsPartOf(transform2, stationary.transform))
				{
					return false;
				}
			}
			return true;
		}

		private static bool HasAnyJointConnection(Rigidbody body, bool allowFixedJoints)
		{
			if (body == null)
			{
				return true;
			}
			Joint[] array = UnityEngine.Object.FindObjectsByType<Joint>(FindObjectsSortMode.None);
			foreach (Joint joint in array)
			{
				Rigidbody rigidbody = ((joint != null) ? joint.GetComponent<Rigidbody>() : null);
				if (!(joint == null) && (!(rigidbody != body) || !(joint.connectedBody != body)) && (!allowFixedJoints || !(joint is FixedJoint)))
				{
					return true;
				}
			}
			return false;
		}

		private static void ReleaseEndpointHandsServer(GrabbableBody body)
		{
			if (body == null)
			{
				return;
			}
			TwoHandGrabController[] array = UnityEngine.Object.FindObjectsByType<TwoHandGrabController>(FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i] != null && array[i].IsServer)
				{
					array[i].ForceReleaseGrabbableForAllPlayersServer(body);
					break;
				}
			}
		}

		private static bool CanReplicateSnap(GrabbableBody body)
		{
			if (body == null)
			{
				return false;
			}
			NetworkObject component = body.GetComponent<NetworkObject>();
			if (component != null && component.IsSpawned)
			{
				if (!(body.GetComponent<NetworkPoseSnap>() != null))
				{
					return body.GetComponent<NetworkTransform>() != null;
				}
				return true;
			}
			return false;
		}

		private static void SnapNetworkPoseServer(GrabbableBody body)
		{
			if (body == null)
			{
				return;
			}
			NetworkPoseSnap component = body.GetComponent<NetworkPoseSnap>();
			if (component != null)
			{
				component.SnapCurrentPose();
				return;
			}
			NetworkTransform component2 = body.GetComponent<NetworkTransform>();
			if (component2 != null)
			{
				component2.Teleport(body.transform.position, body.transform.rotation, body.transform.localScale);
			}
		}

		private static bool IsPartOf(Transform candidate, Transform root)
		{
			if (!(candidate == root) && !candidate.IsChildOf(root))
			{
				return root.IsChildOf(candidate);
			}
			return true;
		}

		private bool CreateServerJoint(GrabbableBody first, int firstPointIndex, GrabbableBody second, int secondPointIndex)
		{
			if (!IsValidDynamicSideEndpoint(first, firstPointIndex) || !IsValidDynamicSideEndpoint(second, secondPointIndex) || first == second || first.Body == second.Body || serverJoint != null || AreConnectedByFixedJointPath(first.Body, second.Body))
			{
				return false;
			}
			if (!TryGetCompatibleFaceContacts(first, firstPointIndex, second, secondPointIndex, out var firstContact, out var secondContact))
			{
				return false;
			}
			Vector3 position = (firstContact + secondContact) * 0.5f;
			serverJoint = first.Body.gameObject.AddComponent<FixedJoint>();
			serverJoint.autoConfigureConnectedAnchor = false;
			serverJoint.connectedBody = second.Body;
			serverJoint.anchor = first.Body.transform.InverseTransformPoint(position);
			serverJoint.connectedAnchor = second.Body.transform.InverseTransformPoint(position);
			serverJoint.breakForce = float.PositiveInfinity;
			serverJoint.breakTorque = float.PositiveInfinity;
			serverJoint.enableCollision = !disableCollisionBetweenBondedBodies;
			serverJoint.enablePreprocessing = true;
			serverJoint.massScale = 1f;
			serverJoint.connectedMassScale = 1f;
			return true;
		}

		private bool EnsureCoatedEndpoint()
		{
			if (IsValidDynamicSideEndpoint(serverCoatedBody, serverCoatedPointIndex))
			{
				return true;
			}
			ReplicatedBondState value = replicatedState.Value;
			if (!TryResolveEndpoint(value.CoatedObject, value.CoatedPointIndex, out serverCoatedBody, out var _, out var _))
			{
				return false;
			}
			serverCoatedPointIndex = value.CoatedPointIndex;
			SubscribeCoatedReset();
			return IsValidDynamicSideEndpoint(serverCoatedBody, serverCoatedPointIndex);
		}

		private bool EnsureBondedEndpoint()
		{
			if (IsValidDynamicSideEndpoint(serverBondedBody, serverBondedPointIndex))
			{
				return true;
			}
			ReplicatedBondState value = replicatedState.Value;
			if (value.Phase != SuperGlueBondPhase.Bonded || !TryResolveEndpoint(value.BondedObject, value.BondedPointIndex, out serverBondedBody, out var _, out var _))
			{
				return false;
			}
			serverBondedPointIndex = value.BondedPointIndex;
			SubscribeBondedReset();
			return IsValidDynamicSideEndpoint(serverBondedBody, serverBondedPointIndex);
		}

		private static bool IsValidDynamicSideEndpoint(GrabbableBody body, int pointIndex)
		{
			if (IsValidSpawnedSideEndpoint(body, pointIndex) && body.Body != null)
			{
				return !body.Body.isKinematic;
			}
			return false;
		}

		private static bool IsValidSpawnedSideEndpoint(GrabbableBody body, int pointIndex)
		{
			if (body == null || pointIndex < 0 || pointIndex >= body.PointCount)
			{
				return false;
			}
			NetworkObject component = body.GetComponent<NetworkObject>();
			GrabPointSet component2 = body.GetComponent<GrabPointSet>();
			if (component != null && component.IsSpawned)
			{
				return component2 != null;
			}
			return false;
		}

		private static bool AreAlreadyFixedTogether(Rigidbody first, Rigidbody second)
		{
			if (first == null || second == null)
			{
				return false;
			}
			FixedJoint[] components = first.GetComponents<FixedJoint>();
			for (int i = 0; i < components.Length; i++)
			{
				if (components[i] != null && components[i].connectedBody == second)
				{
					return true;
				}
			}
			FixedJoint[] components2 = second.GetComponents<FixedJoint>();
			for (int j = 0; j < components2.Length; j++)
			{
				if (components2[j] != null && components2[j].connectedBody == first)
				{
					return true;
				}
			}
			return false;
		}

		private static bool AreConnectedByFixedJointPath(Rigidbody first, Rigidbody second)
		{
			if (first == null || second == null)
			{
				return false;
			}
			if (first == second)
			{
				return true;
			}
			FixedJoint[] array = UnityEngine.Object.FindObjectsByType<FixedJoint>(FindObjectsSortMode.None);
			Dictionary<Rigidbody, List<Rigidbody>> dictionary = new Dictionary<Rigidbody, List<Rigidbody>>();
			foreach (FixedJoint fixedJoint in array)
			{
				Rigidbody rigidbody = ((fixedJoint != null) ? fixedJoint.GetComponent<Rigidbody>() : null);
				Rigidbody rigidbody2 = ((fixedJoint != null) ? fixedJoint.connectedBody : null);
				if (!(rigidbody == null) && !(rigidbody2 == null) && !(rigidbody == rigidbody2))
				{
					AddJointNeighbour(dictionary, rigidbody, rigidbody2);
					AddJointNeighbour(dictionary, rigidbody2, rigidbody);
				}
			}
			HashSet<Rigidbody> hashSet = new HashSet<Rigidbody> { first };
			Queue<Rigidbody> queue = new Queue<Rigidbody>();
			queue.Enqueue(first);
			while (queue.Count > 0)
			{
				Rigidbody key = queue.Dequeue();
				if (!dictionary.TryGetValue(key, out var value))
				{
					continue;
				}
				for (int j = 0; j < value.Count; j++)
				{
					Rigidbody rigidbody3 = value[j];
					if (rigidbody3 == second)
					{
						return true;
					}
					if (rigidbody3 != null && hashSet.Add(rigidbody3))
					{
						queue.Enqueue(rigidbody3);
					}
				}
			}
			return false;
		}

		private static void AddJointNeighbour(Dictionary<Rigidbody, List<Rigidbody>> graph, Rigidbody body, Rigidbody neighbour)
		{
			if (!graph.TryGetValue(body, out var value))
			{
				value = new List<Rigidbody>();
				graph.Add(body, value);
			}
			value.Add(neighbour);
		}

		private bool AreEndpointsCurrentlyCompatible(GrabbableBody candidateBody, int candidatePointIndex)
		{
			if (!IsValidDynamicSideEndpoint(serverCoatedBody, serverCoatedPointIndex) || !IsValidDynamicSideEndpoint(candidateBody, candidatePointIndex))
			{
				return false;
			}
			Vector3 firstContact;
			Vector3 secondContact;
			return TryGetCompatibleFaceContacts(serverCoatedBody, serverCoatedPointIndex, candidateBody, candidatePointIndex, out firstContact, out secondContact);
		}

		private bool TryGetCompatibleFaceContacts(GrabbableBody first, int firstPointIndex, GrabbableBody second, int secondPointIndex, out Vector3 firstContact, out Vector3 secondContact)
		{
			firstContact = default;
			secondContact = default;
			if (SuperGlueSurfaceRules.TryGetSideFaceGeometry(first, firstPointIndex, out var geometry) && SuperGlueSurfaceRules.TryGetSideFaceGeometry(second, secondPointIndex, out var geometry2) && SuperGlueSurfaceRules.AreOpposingSideFacesCompatible(geometry, geometry2, maximumSurfaceDistance, maximumTangentialOffset, minimumOpposingNormalDot, maximumPenetration, out firstContact, out secondContact))
			{
				return SuperGlueSurfaceRules.HasUnobstructedSurfaceGap(firstContact, first.transform, secondContact, second.transform, candidateLayers);
			}
			return false;
		}

		private static bool TryCreateRegistryEndpoint(GrabbableBody body, int pointIndex, out SuperGlueBondRegistry.Endpoint endpoint)
		{
			endpoint = default;
			if (body == null || pointIndex < 0 || pointIndex >= body.PointCount)
			{
				return false;
			}
			NetworkObject component = body.GetComponent<NetworkObject>();
			GrabPointSet component2 = body.GetComponent<GrabPointSet>();
			if (component == null || !component.IsSpawned || component2 == null)
			{
				return false;
			}
			endpoint = new SuperGlueBondRegistry.Endpoint(component.NetworkObjectId, pointIndex, (int)component2.GetFace(pointIndex));
			return true;
		}

		internal static bool IsProtectedRepairBody(GrabbableBody body, bool forceRefresh = false)
		{
			if (body == null)
			{
				return true;
			}
			if (ObjectiveCriticalProp.IsProtected(body))
			{
				return true;
			}
			float unscaledTime = Time.unscaledTime;
			if (forceRefresh || unscaledTime >= nextProtectedBodyRefreshTime)
			{
				ProtectedRepairBodies.Clear();
				RepairSocket[] array = UnityEngine.Object.FindObjectsByType<RepairSocket>(FindObjectsSortMode.None);
				for (int i = 0; i < array.Length; i++)
				{
					if (array[i] != null && array[i].DesignatedRepairBody != null)
					{
						ProtectedRepairBodies.Add(array[i].DesignatedRepairBody);
					}
				}
				nextProtectedBodyRefreshTime = unscaledTime + 0.5f;
			}
			return ProtectedRepairBodies.Contains(body);
		}

		private void ResetPendingCandidate()
		{
			pendingCandidateBody = null;
			pendingCandidatePointIndex = -1;
		}

		private void ClearServer(bool updateReplication)
		{
			if (clearing)
			{
				return;
			}
			clearing = true;
			try
			{
				UnsubscribeEndpointResets();
				DestroyServerJoint();
				SuperGlueBondRegistry.Shared.Release(RegistryOwnerToken);
				ResetPendingCandidate();
				serverCoatedBody = null;
				serverBondedBody = null;
				serverCoatedPointIndex = -1;
				serverBondedPointIndex = -1;
				if (updateReplication && base.IsSpawned)
				{
					replicatedState.Value = CreateEmptyState();
				}
			}
			finally
			{
				clearing = false;
			}
		}

		private void DestroyServerJoint()
		{
			if (!(serverJoint == null))
			{
				Vector3 connectedAnchor = serverJoint.transform.TransformPoint(serverJoint.anchor);
				serverJoint.connectedBody = null;
				serverJoint.autoConfigureConnectedAnchor = false;
				serverJoint.connectedAnchor = connectedAnchor;
				serverJoint.breakForce = 0f;
				serverJoint.breakTorque = 0f;
				UnityEngine.Object.Destroy(serverJoint);
				serverJoint = null;
			}
		}

		private void SubscribeCoatedReset()
		{
			if (!(serverCoatedBody == null) && !subscribedToCoatedReset)
			{
				serverCoatedBody.ResetPerformed += HandleEndpointReset;
				subscribedToCoatedReset = true;
			}
		}

		private void SubscribeBondedReset()
		{
			if (!(serverBondedBody == null) && !subscribedToBondedReset)
			{
				serverBondedBody.ResetPerformed += HandleEndpointReset;
				subscribedToBondedReset = true;
			}
		}

		private void UnsubscribeEndpointResets()
		{
			if (subscribedToCoatedReset && serverCoatedBody != null)
			{
				serverCoatedBody.ResetPerformed -= HandleEndpointReset;
			}
			if (subscribedToBondedReset && serverBondedBody != null)
			{
				serverBondedBody.ResetPerformed -= HandleEndpointReset;
			}
			subscribedToCoatedReset = false;
			subscribedToBondedReset = false;
		}

		private void HandleEndpointReset()
		{
			if (base.IsServer && !clearing)
			{
				EnsureReferences();
				if (ownerItem != null)
				{
					ownerItem.HandleBondEndpointInvalidatedServer();
				}
				else
				{
					ClearServer(updateReplication: true);
				}
			}
		}

		private void UpdatePresentation()
		{
			if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
			{
				return;
			}
			ReplicatedBondState value = replicatedState.Value;
			if (value.Phase == SuperGlueBondPhase.None || !TryResolveEndpoint(value.CoatedObject, value.CoatedPointIndex, out var body, out var point, out var _))
			{
				HidePresentation();
				return;
			}
			EnsurePresentationObjects();
			SetPatch(body, value.CoatedPointIndex, value.Phase == SuperGlueBondPhase.Bonded);
			if (value.Phase != SuperGlueBondPhase.Bonded || !TryResolveEndpoint(value.BondedObject, value.BondedPointIndex, out var _, out var point2, out var _))
			{
				SetBondLine(visible: false, default, default);
			}
			else
			{
				SetBondLine(visible: true, point, point2);
			}
		}

		private void EnsurePresentationObjects()
		{
			if (runtimePatchObject == null)
			{
				if (patchRenderer != null)
				{
					patchRenderer.gameObject.SetActive(value: false);
				}
				runtimePatchObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
				runtimePatchObject.name = "Super Glue Patch";
				runtimePatchObject.transform.SetParent(base.transform, worldPositionStays: false);
				Collider component = runtimePatchObject.GetComponent<Collider>();
				if (component != null)
				{
					UnityEngine.Object.Destroy(component);
				}
				patchRenderer = runtimePatchObject.GetComponent<Renderer>();
			}
			if (bondLine == null)
			{
				runtimeLineObject = new GameObject("Super Glue Bond Seam");
				runtimeLineObject.transform.SetParent(base.transform, worldPositionStays: false);
				bondLine = runtimeLineObject.AddComponent<LineRenderer>();
			}
			if (runtimeCoatedMaterial == null)
			{
				runtimeCoatedMaterial = CreateRuntimeMaterial(coatedMaterialTemplate, coatedColor, "Coated");
			}
			if (runtimeBondedMaterial == null)
			{
				runtimeBondedMaterial = CreateRuntimeMaterial(bondedMaterialTemplate, bondedColor, "Bonded");
			}
			ConfigureLineRenderer();
		}

		private void SetPatch(GrabbableBody body, int pointIndex, bool bonded)
		{
			if (!(patchRenderer == null) && SuperGlueSurfaceRules.TryGetSideFaceGeometry(body, pointIndex, out var geometry))
			{
				patchRenderer.gameObject.SetActive(value: true);
				patchRenderer.transform.SetPositionAndRotation(geometry.Center + geometry.Normal * patchSurfaceLift, Quaternion.LookRotation(geometry.Normal, geometry.AxisV));
				patchRenderer.transform.localScale = new Vector3(geometry.HalfWidth * 2f, geometry.HalfHeight * 2f, 1f);
				patchRenderer.sharedMaterial = (bonded ? runtimeBondedMaterial : runtimeCoatedMaterial);
				patchRenderer.shadowCastingMode = ShadowCastingMode.Off;
				patchRenderer.receiveShadows = false;
			}
		}

		private void SetBondLine(bool visible, Vector3 start, Vector3 end)
		{
			if (!(bondLine == null))
			{
				bondLine.enabled = visible;
				if (visible)
				{
					bondLine.SetPosition(0, start);
					bondLine.SetPosition(1, end);
				}
			}
		}

		private void ConfigureLineRenderer()
		{
			if (!(bondLine == null))
			{
				bondLine.useWorldSpace = true;
				bondLine.loop = false;
				bondLine.positionCount = 2;
				bondLine.startWidth = bondLineWidth;
				bondLine.endWidth = bondLineWidth;
				bondLine.numCapVertices = 8;
				bondLine.numCornerVertices = 4;
				bondLine.alignment = LineAlignment.View;
				bondLine.shadowCastingMode = ShadowCastingMode.Off;
				bondLine.receiveShadows = false;
				bondLine.startColor = Color.white;
				bondLine.endColor = Color.white;
				if (runtimeBondedMaterial != null)
				{
					bondLine.sharedMaterial = runtimeBondedMaterial;
				}
			}
		}

		private void HidePresentation()
		{
			if (patchRenderer != null)
			{
				patchRenderer.gameObject.SetActive(value: false);
			}
			if (bondLine != null)
			{
				bondLine.enabled = false;
			}
		}

		private Material CreateRuntimeMaterial(Material template, Color color, string suffix)
		{
			Material material = ((template != null) ? new Material(template) : null);
			if (material == null)
			{
				Shader shader = Shader.Find("Needle in a Haystack/Handheld Preview Unlit");
				if (shader == null)
				{
					shader = Shader.Find("Universal Render Pipeline/Unlit");
				}
				if (shader != null)
				{
					material = new Material(shader);
				}
			}
			if (material == null)
			{
				return null;
			}
			material.name = "Runtime Super Glue " + suffix;
			material.color = color;
			if (material.HasProperty("_BaseColor"))
			{
				material.SetColor("_BaseColor", color);
			}
			if (material.HasProperty("_Color"))
			{
				material.SetColor("_Color", color);
			}
			return material;
		}

		private static bool TryResolveEndpoint(NetworkObjectReference objectReference, int pointIndex, out GrabbableBody body, out Vector3 point, out Vector3 normal)
		{
			body = null;
			point = default;
			normal = default;
			if (!objectReference.TryGet(out var networkObject) || networkObject == null || !networkObject.IsSpawned || !networkObject.TryGetComponent<GrabbableBody>(out body) || pointIndex < 0 || pointIndex >= body.PointCount)
			{
				return false;
			}
			if (body.GetComponent<GrabPointSet>() == null)
			{
				body = null;
				return false;
			}
			point = body.GetPointWorld(pointIndex);
			normal = body.GetPointNormalWorld(pointIndex);
			if (SuperGlueSurfaceRules.IsFinite(point))
			{
				return SuperGlueSurfaceRules.IsFinite(normal);
			}
			return false;
		}

		private void HandleReplicatedStateChanged(ReplicatedBondState _, ReplicatedBondState current)
		{
			if (current.Phase == SuperGlueBondPhase.None)
			{
				HidePresentation();
			}
		}

		private void EnsureReferences()
		{
			if (ownerItem == null)
			{
				ownerItem = GetComponent<SuperGlueItem>();
			}
		}

		private static ReplicatedBondState CreateEmptyState()
		{
			return new ReplicatedBondState
			{
				Phase = SuperGlueBondPhase.None,
				CoatedPointIndex = -1,
				BondedPointIndex = -1
			};
		}

		protected override void __initializeVariables()
		{
			if (replicatedState == null)
			{
				throw new Exception("SuperGlueBond.replicatedState cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			replicatedState.Initialize(this);
			__nameNetworkVariable(replicatedState, "replicatedState");
			NetworkVariableFields.Add(replicatedState);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "SuperGlueBond";
		}
	}
}
