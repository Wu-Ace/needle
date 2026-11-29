using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-1100)]
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject))]
	public sealed class HangingInsertionReceiver : NetworkBehaviour, IIndoorStageObjective, IIndoorStageInteractable
	{
		private const int MaximumLineOfSightHits = 32;

		[Header("Stage recipe")]
		[SerializeField]
		private IndoorStageDirector director;

		[SerializeField]
		[Min(0f)]
		private int stageIndex;

		[SerializeField]
		private IndoorStageSection stageSection;

		[SerializeField]
		private Transform recipeTargetRoot;

		[Header("Matching cube")]
		[SerializeField]
		private GrabbableBody matchingCube;

		[SerializeField]
		private Transform insertionStartPose;

		[SerializeField]
		private Transform latchedPose;

		[Header("Interaction")]
		[SerializeField]
		private Collider interactionCollider;

		[SerializeField]
		private Transform interactionPoint;

		[SerializeField]
		[Min(0.5f)]
		private float maximumDistance = 3.25f;

		[SerializeField]
		[Range(0.5f, 1f)]
		private float minimumAimDot = 0.9f;

		[SerializeField]
		private LayerMask interactionLayers = -1;

		[Header("Presentation")]
		[SerializeField]
		private Renderer[] receiverRenderers = Array.Empty<Renderer>();

		[SerializeField]
		private Collider[] receiverColliders = Array.Empty<Collider>();

		[SerializeField]
		private Renderer[] cubeRenderers = Array.Empty<Renderer>();

		[SerializeField]
		private Collider[] cubeColliders = Array.Empty<Collider>();

		[SerializeField]
		[Min(0.05f)]
		private float approachDuration = 0.18f;

		[SerializeField]
		[Min(0.1f)]
		private float upwardSlideDuration = 0.48f;

		[SerializeField]
		private Color readyColor = new Color(0.84f, 0.12f, 0.08f, 1f);

		[SerializeField]
		private Color completedColor = new Color(0.14f, 0.9f, 0.26f, 1f);

		private readonly NetworkVariable<HangingInsertionState> replicatedState = new NetworkVariable<HangingInsertionState>(HangingInsertionState.Ready);

		private readonly NetworkVariable<double> replicatedAnimationStartedAt = new NetworkVariable<double>(double.NegativeInfinity);

		private readonly RaycastHit[] lineOfSightHits = new RaycastHit[32];

		private MaterialPropertyBlock propertyBlock;

		private bool[] authoredReceiverRendererEnabled = Array.Empty<bool>();

		private bool[] authoredReceiverColliderEnabled = Array.Empty<bool>();

		private bool[] authoredCubeRendererEnabled = Array.Empty<bool>();

		private bool[] authoredCubeColliderEnabled = Array.Empty<bool>();

		private bool activeForRecipe;

		private HangingInsertionState localState;

		private Vector3 animationOriginPosition;

		private Quaternion animationOriginRotation;

		private bool advanceRequested;

		private Vector3 authoredTargetLocalPosition;

		public int StageIndex => stageIndex;

		public IndoorStageObjectiveKind ObjectiveKind => IndoorStageObjectiveKind.HangingInsertion;

		public bool IsActiveForRecipe => activeForRecipe;

		public bool IsSatisfied => State == HangingInsertionState.Latched;

		public HangingInsertionState State
		{
			get
			{
				if (!base.IsSpawned)
				{
					return localState;
				}
				return replicatedState.Value;
			}
		}

		public GrabbableBody MatchingCube => matchingCube;

		public Vector3 RecipeTargetLocalPosition
		{
			get
			{
				if (!(recipeTargetRoot != null))
				{
					return base.transform.localPosition;
				}
				return recipeTargetRoot.localPosition;
			}
		}

		private void Reset()
		{
			director = UnityEngine.Object.FindFirstObjectByType<IndoorStageDirector>();
			stageSection = GetComponentInParent<IndoorStageSection>();
			interactionCollider = GetComponent<Collider>();
			interactionPoint = base.transform;
			recipeTargetRoot = base.transform;
			receiverRenderers = GetComponentsInChildren<Renderer>(includeInactive: true);
			receiverColliders = GetComponentsInChildren<Collider>(includeInactive: true);
		}

		private void Awake()
		{
			NormalizeConfiguration();
			authoredTargetLocalPosition = recipeTargetRoot.localPosition;
			propertyBlock = new MaterialPropertyBlock();
			CaptureAuthoredPresentation();
		}

		private void OnValidate()
		{
			stageIndex = Mathf.Max(0, stageIndex);
			maximumDistance = Mathf.Max(0.5f, maximumDistance);
			minimumAimDot = Mathf.Clamp(minimumAimDot, 0.5f, 1f);
			approachDuration = Mathf.Max(0.05f, approachDuration);
			upwardSlideDuration = Mathf.Max(0.1f, upwardSlideDuration);
			NormalizeConfiguration();
			CaptureAuthoredPresentation();
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			CacheCubePresentation();
			CaptureAuthoredPresentation();
			NetworkVariable<HangingInsertionState> networkVariable = replicatedState;
			networkVariable.OnValueChanged = (NetworkVariable<HangingInsertionState>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<HangingInsertionState>.OnValueChangedDelegate(HandleStateChanged));
			if (base.IsServer)
			{
				replicatedState.Value = localState;
			}
			ApplyPresentation();
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<HangingInsertionState> networkVariable = replicatedState;
			networkVariable.OnValueChanged = (NetworkVariable<HangingInsertionState>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<HangingInsertionState>.OnValueChangedDelegate(HandleStateChanged));
			base.OnNetworkDespawn();
		}

		private void Update()
		{
			if (State == HangingInsertionState.Inserting && HasServerAuthority())
			{
				AnimateInsertionServer();
			}
		}

		public void Configure(IndoorStageDirector configuredDirector, int configuredStageIndex, GrabbableBody configuredMatchingCube, Collider configuredInteractionCollider, Transform configuredInteractionPoint, Transform configuredInsertionStartPose, Transform configuredLatchedPose, Renderer[] configuredReceiverRenderers, Collider[] configuredReceiverColliders, float configuredMaximumDistance = 3.25f, Transform configuredRecipeTargetRoot = null)
		{
			director = configuredDirector;
			stageIndex = Mathf.Max(0, configuredStageIndex);
			matchingCube = configuredMatchingCube;
			EnsureCriticalMarker();
			interactionCollider = configuredInteractionCollider;
			interactionPoint = ((configuredInteractionPoint != null) ? configuredInteractionPoint : base.transform);
			insertionStartPose = configuredInsertionStartPose;
			latchedPose = configuredLatchedPose;
			receiverRenderers = configuredReceiverRenderers ?? Array.Empty<Renderer>();
			receiverColliders = configuredReceiverColliders ?? Array.Empty<Collider>();
			maximumDistance = Mathf.Max(0.5f, configuredMaximumDistance);
			recipeTargetRoot = ((configuredRecipeTargetRoot != null) ? configuredRecipeTargetRoot : base.transform);
			authoredTargetLocalPosition = recipeTargetRoot.localPosition;
			NormalizeConfiguration();
			authoredReceiverRendererEnabled = Array.Empty<bool>();
			authoredReceiverColliderEnabled = Array.Empty<bool>();
			authoredCubeRendererEnabled = Array.Empty<bool>();
			authoredCubeColliderEnabled = Array.Empty<bool>();
			CaptureAuthoredPresentation();
		}

		public void ApplyRecipe(IndoorStageRecipe recipe)
		{
			if (recipe.StageIndex != stageIndex)
			{
				return;
			}
			activeForRecipe = recipe.ObjectiveKind == IndoorStageObjectiveKind.HangingInsertion;
			if (recipeTargetRoot != null && activeForRecipe)
			{
				recipeTargetRoot.localPosition = new Vector3((float)recipe.TargetXCentimeters * 0.01f, (float)(int)recipe.TargetHeightCentimeters * 0.01f, authoredTargetLocalPosition.z);
			}
			if (matchingCube != null && CanMutateAuthoritativeState())
			{
				matchingCube.ReleaseAllPoints();
				Rigidbody body = matchingCube.Body;
				if (activeForRecipe && IsStageSimulationActive() && State == HangingInsertionState.Ready)
				{
					body.isKinematic = false;
					body.useGravity = true;
					body.detectCollisions = true;
					body.WakeUp();
				}
				else
				{
					body.linearVelocity = Vector3.zero;
					body.angularVelocity = Vector3.zero;
					body.isKinematic = true;
					body.detectCollisions = false;
				}
			}
			ApplyPresentation();
		}

		public void ResetObjectiveServer()
		{
			if (base.IsSpawned && !base.IsServer)
			{
				return;
			}
			advanceRequested = false;
			SetState(HangingInsertionState.Ready);
			if (matchingCube != null)
			{
				Rigidbody body = matchingCube.Body;
				bool flag = activeForRecipe && IsStageSimulationActive();
				body.isKinematic = !flag;
				body.useGravity = flag;
				body.detectCollisions = flag;
				if (flag)
				{
					body.WakeUp();
				}
			}
			ApplyPresentation();
		}

		public bool TryHandleInteractOwner(PhysicsPlayerController player, TwoHandGrabController hands)
		{
			if (!activeForRecipe || State != HangingInsertionState.Ready || !base.IsSpawned || !base.IsClient || director == null || !director.IsStageCurrent(stageIndex) || player == null || hands == null || !player.IsOwner || !hands.IsOwner || !IsOwnerAimingAtReceiver(player))
			{
				return false;
			}
			if (matchingCube != null && hands.IsHoldingGrabbableOwner(matchingCube))
			{
				RequestInsertServerRpc();
			}
			return true;
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void RequestInsertServerRpc(RpcParams rpcParams = default(RpcParams))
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
				FastBufferWriter bufferWriter = __beginSendRpc(1351306926u, rpcParams2, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 1351306926u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ulong senderClientId = rpcParams.Receive.SenderClientId;
				if (ValidateInsertionServer(senderClientId, out var hands))
				{
					hands.ForceReleaseGrabbableForAllPlayersServer(matchingCube);
					matchingCube.ReleaseAllPoints();
					Rigidbody body = matchingCube.Body;
					animationOriginPosition = body.position;
					animationOriginRotation = body.rotation;
					body.linearVelocity = Vector3.zero;
					body.angularVelocity = Vector3.zero;
					body.isKinematic = true;
					body.detectCollisions = false;
					replicatedAnimationStartedAt.Value = GetNetworkTime();
					SetState(HangingInsertionState.Inserting);
					ApplyPresentation();
				}
			}
		}

		private bool ValidateInsertionServer(ulong sender, out TwoHandGrabController hands)
		{
			hands = null;
			if (!base.IsServer || !activeForRecipe || State != HangingInsertionState.Ready || director == null || !director.IsStageCurrent(stageIndex) || matchingCube == null || interactionCollider == null || base.NetworkManager == null || !base.NetworkManager.ConnectedClients.TryGetValue(sender, out var value) || value.PlayerObject == null || !value.PlayerObject.IsSpawned || value.PlayerObject.OwnerClientId != sender || !value.PlayerObject.TryGetComponent<PhysicsPlayerController>(out var component) || !value.PlayerObject.TryGetComponent<TwoHandGrabController>(out hands) || !hands.IsHoldingGrabbableServer(matchingCube))
			{
				return false;
			}
			Vector3 serverEyePosition = component.ServerEyePosition;
			Vector3 obj = ((interactionPoint != null) ? interactionPoint.position : interactionCollider.bounds.center);
			Vector3 vector = interactionCollider.ClosestPoint(serverEyePosition);
			Vector3 vector2 = obj - serverEyePosition;
			float magnitude = vector2.magnitude;
			if (!IsFinite(obj) || !IsFinite(vector) || !float.IsFinite(magnitude) || magnitude < 0.05f || Vector3.Distance(serverEyePosition, vector) > maximumDistance + 0.2f)
			{
				return false;
			}
			Vector3 vector3 = vector2 / magnitude;
			if (Vector3.Dot(component.ServerViewRotation * Vector3.forward, vector3) < minimumAimDot)
			{
				return false;
			}
			return HasClearReceiverRay(serverEyePosition, vector3, magnitude + 0.25f, component.transform);
		}

		private void AnimateInsertionServer()
		{
			if (matchingCube == null || insertionStartPose == null || latchedPose == null)
			{
				return;
			}
			float num = Mathf.Max(0f, (float)(GetNetworkTime() - replicatedAnimationStartedAt.Value));
			Rigidbody body = matchingCube.Body;
			if (num < approachDuration)
			{
				float t = Smooth01(num / approachDuration);
				body.position = Vector3.Lerp(animationOriginPosition, insertionStartPose.position, t);
				body.rotation = Quaternion.Slerp(animationOriginRotation, insertionStartPose.rotation, t);
				return;
			}
			float num2 = Smooth01((num - approachDuration) / upwardSlideDuration);
			body.position = Vector3.Lerp(insertionStartPose.position, latchedPose.position, num2);
			body.rotation = Quaternion.Slerp(insertionStartPose.rotation, latchedPose.rotation, num2);
			if (!(num2 < 1f))
			{
				body.position = latchedPose.position;
				body.rotation = latchedPose.rotation;
				NetworkPoseSnap.SnapIfPresent(matchingCube.gameObject);
				SetState(HangingInsertionState.Latched);
				ApplyPresentation();
				if (!advanceRequested)
				{
					advanceRequested = true;
					director.TryAdvanceStageServer(stageIndex, requireObjectives: true);
				}
			}
		}

		private bool IsOwnerAimingAtReceiver(PhysicsPlayerController player)
		{
			Camera camera = ((player != null) ? player.ViewCamera : null);
			if (camera == null || interactionCollider == null)
			{
				return false;
			}
			Ray ray = new Ray(camera.transform.position, camera.transform.forward);
			return HasClearReceiverRay(ray.origin, ray.direction, maximumDistance, player.transform);
		}

		private bool HasClearReceiverRay(Vector3 origin, Vector3 direction, float distance, Transform requesterRoot)
		{
			int num = Physics.RaycastNonAlloc(origin, direction, lineOfSightHits, distance, interactionLayers, QueryTriggerInteraction.Collide);
			float num2 = float.PositiveInfinity;
			Collider candidate = null;
			Transform matchingCubeRoot = ((matchingCube != null) ? matchingCube.transform : null);
			for (int i = 0; i < num; i++)
			{
				Collider collider = lineOfSightHits[i].collider;
				if (!ShouldIgnoreLineOfSightCollider(collider, matchingCubeRoot, requesterRoot) && !(lineOfSightHits[i].distance >= num2))
				{
					num2 = lineOfSightHits[i].distance;
					candidate = collider;
				}
			}
			return BelongsToReceiver(candidate);
		}

		public static bool ShouldIgnoreLineOfSightCollider(Collider candidate, Transform matchingCubeRoot, Transform requesterRoot)
		{
			if (candidate == null)
			{
				return true;
			}
			Transform transform = candidate.transform;
			if (!(matchingCubeRoot != null) || (!(transform == matchingCubeRoot) && !transform.IsChildOf(matchingCubeRoot)))
			{
				if (requesterRoot != null)
				{
					if (!(transform == requesterRoot))
					{
						return transform.IsChildOf(requesterRoot);
					}
					return true;
				}
				return false;
			}
			return true;
		}

		private bool BelongsToReceiver(Collider candidate)
		{
			if (candidate != null)
			{
				if (!(candidate == interactionCollider))
				{
					return candidate.transform.IsChildOf(base.transform);
				}
				return true;
			}
			return false;
		}

		private void ApplyPresentation()
		{
			bool flag = activeForRecipe;
			bool flag2 = activeForRecipe && matchingCube != null;
			bool flag3 = State == HangingInsertionState.Ready;
			bool flag4 = IsStageCollisionActive();
			for (int i = 0; i < receiverRenderers.Length; i++)
			{
				bool flag5 = i < authoredReceiverRendererEnabled.Length && authoredReceiverRendererEnabled[i];
				if (receiverRenderers[i] != null)
				{
					receiverRenderers[i].enabled = flag & flag5;
				}
			}
			for (int j = 0; j < receiverColliders.Length; j++)
			{
				bool flag6 = j < authoredReceiverColliderEnabled.Length && authoredReceiverColliderEnabled[j];
				if (receiverColliders[j] != null)
				{
					receiverColliders[j].enabled = flag & flag3 & flag4 & flag6;
				}
			}
			for (int k = 0; k < cubeRenderers.Length; k++)
			{
				bool flag7 = k < authoredCubeRendererEnabled.Length && authoredCubeRendererEnabled[k];
				if (cubeRenderers[k] != null)
				{
					cubeRenderers[k].enabled = flag2 & flag7;
				}
			}
			for (int l = 0; l < cubeColliders.Length; l++)
			{
				bool flag8 = l < authoredCubeColliderEnabled.Length && authoredCubeColliderEnabled[l];
				if (cubeColliders[l] != null)
				{
					cubeColliders[l].enabled = flag2 & flag3 & flag4 & flag8;
				}
			}
			Color color = ((State == HangingInsertionState.Latched) ? completedColor : readyColor);
			if (propertyBlock == null)
			{
				propertyBlock = new MaterialPropertyBlock();
			}
			ApplyColor(receiverRenderers, color);
			if (activeForRecipe)
			{
				ApplyColor(cubeRenderers, (State == HangingInsertionState.Latched) ? completedColor : readyColor);
			}
		}

		private void ApplyColor(Renderer[] renderers, Color color)
		{
			foreach (Renderer renderer in renderers)
			{
				if (!(renderer == null))
				{
					renderer.GetPropertyBlock(propertyBlock);
					propertyBlock.SetColor("_BaseColor", color);
					propertyBlock.SetColor("_Color", color);
					renderer.SetPropertyBlock(propertyBlock);
				}
			}
		}

		private void SetState(HangingInsertionState state)
		{
			localState = state;
			if (base.IsSpawned && base.IsServer && replicatedState.Value != state)
			{
				replicatedState.Value = state;
			}
		}

		private void HandleStateChanged(HangingInsertionState _, HangingInsertionState __)
		{
			ApplyPresentation();
		}

		private void NormalizeConfiguration()
		{
			if (receiverRenderers == null)
			{
				receiverRenderers = Array.Empty<Renderer>();
			}
			if (receiverColliders == null)
			{
				receiverColliders = Array.Empty<Collider>();
			}
			if (director == null)
			{
				director = UnityEngine.Object.FindFirstObjectByType<IndoorStageDirector>();
			}
			if (stageSection == null)
			{
				stageSection = GetComponentInParent<IndoorStageSection>();
			}
			if (recipeTargetRoot == null)
			{
				recipeTargetRoot = base.transform;
			}
			if (interactionCollider == null)
			{
				interactionCollider = GetComponent<Collider>();
			}
			if (interactionPoint == null)
			{
				interactionPoint = base.transform;
			}
			if (matchingCube != null)
			{
				EnsureCriticalMarker();
				CacheCubePresentation();
				return;
			}
			if (cubeRenderers == null)
			{
				cubeRenderers = Array.Empty<Renderer>();
			}
			if (cubeColliders == null)
			{
				cubeColliders = Array.Empty<Collider>();
			}
		}

		private bool IsStageCollisionActive()
		{
			if (!(stageSection != null))
			{
				if (director != null)
				{
					return director.IsStageCurrent(stageIndex);
				}
				return false;
			}
			return stageSection.RuntimeState != IndoorStageSectionState.Future;
		}

		private bool IsStageSimulationActive()
		{
			if (!(stageSection != null))
			{
				if (director != null)
				{
					return director.IsStageCurrent(stageIndex);
				}
				return false;
			}
			return stageSection.RuntimeState == IndoorStageSectionState.Active;
		}

		private void EnsureCriticalMarker()
		{
			if (matchingCube != null && matchingCube.GetComponent<ObjectiveCriticalProp>() == null)
			{
				matchingCube.gameObject.AddComponent<ObjectiveCriticalProp>();
			}
		}

		private void CacheCubePresentation()
		{
			if (matchingCube == null)
			{
				cubeRenderers = Array.Empty<Renderer>();
				cubeColliders = Array.Empty<Collider>();
			}
			else
			{
				cubeRenderers = matchingCube.GetComponentsInChildren<Renderer>(includeInactive: true);
				cubeColliders = matchingCube.GetComponentsInChildren<Collider>(includeInactive: true);
			}
		}

		private void CaptureAuthoredPresentation()
		{
			if (authoredReceiverRendererEnabled.Length != receiverRenderers.Length)
			{
				authoredReceiverRendererEnabled = CaptureEnabled(receiverRenderers);
			}
			if (authoredReceiverColliderEnabled.Length != receiverColliders.Length)
			{
				authoredReceiverColliderEnabled = CaptureEnabled(receiverColliders);
			}
			if (authoredCubeRendererEnabled.Length != cubeRenderers.Length)
			{
				authoredCubeRendererEnabled = CaptureEnabled(cubeRenderers);
			}
			if (authoredCubeColliderEnabled.Length != cubeColliders.Length)
			{
				authoredCubeColliderEnabled = CaptureEnabled(cubeColliders);
			}
		}

		private static bool[] CaptureEnabled(Renderer[] components)
		{
			bool[] array = new bool[components.Length];
			for (int i = 0; i < components.Length; i++)
			{
				array[i] = components[i] != null && components[i].enabled;
			}
			return array;
		}

		private static bool[] CaptureEnabled(Collider[] components)
		{
			bool[] array = new bool[components.Length];
			for (int i = 0; i < components.Length; i++)
			{
				array[i] = components[i] != null && components[i].enabled;
			}
			return array;
		}

		private bool CanMutateAuthoritativeState()
		{
			if (base.IsSpawned)
			{
				return base.IsServer;
			}
			NetworkManager singleton = NetworkManager.Singleton;
			if (Application.isPlaying && !(singleton == null) && singleton.IsListening)
			{
				return singleton.IsServer;
			}
			return true;
		}

		private bool HasServerAuthority()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (!base.IsSpawned)
			{
				if (singleton != null && singleton.IsListening)
				{
					return singleton.IsServer;
				}
				return false;
			}
			return base.IsServer;
		}

		private double GetNetworkTime()
		{
			if (!(base.NetworkManager != null) || !base.IsSpawned)
			{
				return Time.unscaledTimeAsDouble;
			}
			return base.NetworkManager.ServerTime.Time;
		}

		private static float Smooth01(float value)
		{
			float num = Mathf.Clamp01(value);
			return num * num * (3f - 2f * num);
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
			if (replicatedState == null)
			{
				throw new Exception("HangingInsertionReceiver.replicatedState cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			replicatedState.Initialize(this);
			__nameNetworkVariable(replicatedState, "replicatedState");
			NetworkVariableFields.Add(replicatedState);
			if (replicatedAnimationStartedAt == null)
			{
				throw new Exception("HangingInsertionReceiver.replicatedAnimationStartedAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			replicatedAnimationStartedAt.Initialize(this);
			__nameNetworkVariable(replicatedAnimationStartedAt, "replicatedAnimationStartedAt");
			NetworkVariableFields.Add(replicatedAnimationStartedAt);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(1351306926u, __rpc_handler_1351306926, "RequestInsertServerRpc", RpcInvokePermission.Everyone);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_1351306926(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				RpcParams ext = rpcParams.Ext;
				((HangingInsertionReceiver)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((HangingInsertionReceiver)target).RequestInsertServerRpc(ext);
				((HangingInsertionReceiver)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "HangingInsertionReceiver";
		}
	}
}
