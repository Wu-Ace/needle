using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class IndoorStageSection : MonoBehaviour
	{
		private struct BodySnapshot
		{
			public Rigidbody Body;

			public Vector3 Position;

			public Quaternion Rotation;

			public bool IsKinematic;

			public bool UseGravity;

			public bool DetectCollisions;

			public RigidbodyConstraints Constraints;

			public CollisionDetectionMode CollisionMode;

			public bool HasDedicatedReset;
		}

		private struct ColliderSnapshot
		{
			public Collider Collider;

			public bool Enabled;
		}

		private struct RendererSnapshot
		{
			public Renderer Renderer;

			public bool Enabled;
		}

		[Header("Identity")]
		[SerializeField]
		[Min(-1f)]
		private int stageIndex;

		[SerializeField]
		private string displayName = "Indoor stage";

		[Header("Scene boundaries")]
		[Tooltip("Static, non-networked root containing this section's PlayerSpawnPoint points.")]
		[SerializeField]
		private GameObject checkpointRoot;

		[Tooltip("Roots containing only this landing's puzzle bodies, tools, sockets and controls.")]
		[SerializeField]
		private GameObject[] contentRoots = Array.Empty<GameObject>();

		[SerializeField]
		private IndoorStageGate entryGate;

		[SerializeField]
		private IndoorStageGate exitGate;

		[SerializeField]
		private IndoorStageGate shortcutGate;

		[Tooltip("Completion rope lowered for teammates after the exit button is pressed.")]
		[SerializeField]
		private IndoorStageRope completionRope;

		[Header("Dormant presentation")]
		[SerializeField]
		private bool showFutureContent = true;

		[SerializeField]
		private bool showCompletedContent = true;

		[Header("Discovered content (builder may override)")]
		[SerializeField]
		private GrabbableBody[] grabbableBodies = Array.Empty<GrabbableBody>();

		[SerializeField]
		private HandheldItem[] handheldItems = Array.Empty<HandheldItem>();

		[SerializeField]
		private RepairSocket[] repairSockets = Array.Empty<RepairSocket>();

		[SerializeField]
		private MonoBehaviour[] objectiveBehaviours = Array.Empty<MonoBehaviour>();

		[SerializeField]
		private SeededSupplyPile[] seededSupplyPiles = Array.Empty<SeededSupplyPile>();

		[SerializeField]
		private Rigidbody[] controlledBodies = Array.Empty<Rigidbody>();

		[SerializeField]
		private Collider[] controlledColliders = Array.Empty<Collider>();

		[SerializeField]
		private Renderer[] controlledRenderers = Array.Empty<Renderer>();

		[SerializeField]
		private Renderer[] stageOnlyTextRenderers = Array.Empty<Renderer>();

		private BodySnapshot[] bodySnapshots = Array.Empty<BodySnapshot>();

		private ColliderSnapshot[] colliderSnapshots = Array.Empty<ColliderSnapshot>();

		private RendererSnapshot[] rendererSnapshots = Array.Empty<RendererSnapshot>();

		private bool runtimeStateCaptured;

		private bool checkpointSafetyChecked;

		private bool checkpointCanToggle = true;

		private bool objectivesSatisfied;

		private IIndoorStageObjective[] stageObjectives = Array.Empty<IIndoorStageObjective>();

		private IndoorRunRecipeCoordinator subscribedRecipeCoordinator;

		private IndoorStageSectionState runtimeState;

		public int StageIndex => stageIndex;

		public string DisplayName
		{
			get
			{
				if (!string.IsNullOrWhiteSpace(displayName))
				{
					return displayName;
				}
				return base.name;
			}
		}

		public IndoorStageSectionState RuntimeState => runtimeState;

		public int ObjectiveCount => CountActiveObjectives();

		public bool HasObjectives => ObjectiveCount > 0;

		public bool AreObjectivesSatisfied
		{
			get
			{
				if (!objectivesSatisfied)
				{
					return EvaluateObjectives();
				}
				return true;
			}
		}

		public GameObject CheckpointRoot => checkpointRoot;

		public IReadOnlyList<GrabbableBody> GrabbableBodies => grabbableBodies;

		public IReadOnlyList<HandheldItem> HandheldItems => handheldItems;

		public IReadOnlyList<RepairSocket> RepairSockets => repairSockets;

		public IReadOnlyList<IIndoorStageObjective> StageObjectives => stageObjectives;

		public IReadOnlyList<SeededSupplyPile> SeededSupplyPiles => seededSupplyPiles;

		public event Action<IndoorStageSection> ObjectivesSatisfied;

		private void Awake()
		{
			NormalizeArrays();
			DiscoverContentIfNeeded();
			CaptureRuntimeState();
		}

		private void OnEnable()
		{
			SubscribeToSockets();
			SubscribeToRecipeCoordinator();
		}

		private void Start()
		{
			SubscribeToRecipeCoordinator();
			ApplyCurrentRecipeToObjectives();
		}

		private void OnDisable()
		{
			UnsubscribeFromSockets();
			UnsubscribeFromRecipeCoordinator();
		}

		private void OnValidate()
		{
			stageIndex = Mathf.Max(-1, stageIndex);
			NormalizeArrays();
		}

		private void FixedUpdate()
		{
			if (runtimeState != IndoorStageSectionState.Active)
			{
				NetworkManager singleton = NetworkManager.Singleton;
				if (singleton != null && singleton.IsListening && singleton.IsServer)
				{
					EnforceFrozenBodies();
				}
			}
		}

		private void LateUpdate()
		{
			if (runtimeState == IndoorStageSectionState.Future)
			{
				SetAllControlledColliders(enabled: false);
			}
			else if (runtimeState == IndoorStageSectionState.Completed)
			{
				DisableHandheldPickupColliders();
			}
			for (int i = 0; i < seededSupplyPiles.Length; i++)
			{
				seededSupplyPiles[i]?.ReassertPresentation();
			}
		}

		public void Configure(int configuredStageIndex, string configuredDisplayName, GameObject configuredCheckpointRoot, IndoorStageGate configuredEntryGate, IndoorStageGate configuredExitGate, IndoorStageGate configuredShortcutGate, IndoorStageRope configuredCompletionRope, GameObject[] configuredContentRoots, bool renderFutureContent = true, bool renderCompletedContent = true)
		{
			stageIndex = Mathf.Max(-1, configuredStageIndex);
			displayName = (string.IsNullOrWhiteSpace(configuredDisplayName) ? $"Indoor stage {stageIndex + 1}" : configuredDisplayName.Trim());
			checkpointRoot = configuredCheckpointRoot;
			entryGate = configuredEntryGate;
			exitGate = configuredExitGate;
			shortcutGate = configuredShortcutGate;
			completionRope = configuredCompletionRope;
			contentRoots = configuredContentRoots ?? Array.Empty<GameObject>();
			showFutureContent = renderFutureContent;
			showCompletedContent = renderCompletedContent;
			DiscoverContent(overwriteAll: true);
			runtimeStateCaptured = false;
			checkpointSafetyChecked = false;
			CaptureRuntimeState();
			SubscribeToSockets();
		}

		public void ApplyPreNetworkState(IndoorStageSectionState state, bool selectCheckpoint)
		{
			EnsureRuntimeState();
			ApplyCurrentRecipeToObjectives();
			runtimeState = state;
			ApplyPresentationState(state, selectCheckpoint);
			if (state != IndoorStageSectionState.Active)
			{
				EnforceFrozenBodies();
			}
			else
			{
				RestoreAuthoredBodyState();
			}
		}

		public void ApplyReplicatedPresentation(IndoorStageSectionState state, bool selectCheckpoint)
		{
			EnsureRuntimeState();
			ApplyCurrentRecipeToObjectives();
			runtimeState = state;
			ApplyPresentationState(state, selectCheckpoint);
		}

		public bool ActivateAndResetServer(int partySize, bool selectCheckpoint)
		{
			if (!IsServerRuntime())
			{
				return false;
			}
			EnsureRuntimeState();
			ResetContentServer(partySize);
			runtimeState = IndoorStageSectionState.Active;
			RestoreAuthoredBodyState();
			FinalizeObjectiveResetServer();
			ApplyPresentationState(runtimeState, selectCheckpoint);
			return true;
		}

		public bool ResetActiveServer(int partySize)
		{
			if (!IsServerRuntime() || runtimeState != IndoorStageSectionState.Active)
			{
				return false;
			}
			ResetContentServer(partySize);
			RestoreAuthoredBodyState();
			FinalizeObjectiveResetServer();
			ApplyPresentationState(runtimeState, selectCheckpoint: true);
			return true;
		}

		public bool PrepareFutureServer(int partySize)
		{
			if (!IsServerRuntime())
			{
				return false;
			}
			EnsureRuntimeState();
			ResetContentServer(partySize);
			FinalizeObjectiveResetServer();
			FreezeBodiesServer();
			runtimeState = IndoorStageSectionState.Future;
			ApplyPresentationState(runtimeState, selectCheckpoint: false);
			return true;
		}

		public bool MarkCompletedServer(bool selectCheckpoint = false)
		{
			if (!IsServerRuntime())
			{
				return false;
			}
			EnsureRuntimeState();
			CleanupToolsAndGripsServer();
			FreezeBodiesServer();
			runtimeState = IndoorStageSectionState.Completed;
			ApplyPresentationState(runtimeState, selectCheckpoint);
			return true;
		}

		public bool EvaluateObjectives()
		{
			int num = 0;
			for (int i = 0; i < stageObjectives.Length; i++)
			{
				IIndoorStageObjective indoorStageObjective = stageObjectives[i];
				if (indoorStageObjective != null && indoorStageObjective.IsActiveForRecipe)
				{
					num++;
					if (!indoorStageObjective.IsSatisfied)
					{
						return false;
					}
				}
			}
			for (int j = 0; j < repairSockets.Length; j++)
			{
				RepairSocket repairSocket = repairSockets[j];
				if (!(repairSocket == null))
				{
					num++;
					if (!repairSocket.IsCompleted)
					{
						return false;
					}
				}
			}
			return num > 0;
		}

		private void ResetContentServer(int partySize)
		{
			int count = Mathf.Clamp(partySize, 1, 4);
			CleanupToolsAndGripsServer();
			for (int i = 0; i < repairSockets.Length; i++)
			{
				repairSockets[i]?.ResetSocket();
			}
			for (int j = 0; j < grabbableBodies.Length; j++)
			{
				GrabbableBody grabbableBody = grabbableBodies[j];
				if (!(grabbableBody == null))
				{
					grabbableBody.ApplyPartySize(count);
					grabbableBody.ResetBody();
				}
			}
			for (int k = 0; k < bodySnapshots.Length; k++)
			{
				BodySnapshot bodySnapshot = bodySnapshots[k];
				Rigidbody body = bodySnapshot.Body;
				if (!(body == null) && !bodySnapshot.HasDedicatedReset)
				{
					body.isKinematic = bodySnapshot.IsKinematic;
					body.position = bodySnapshot.Position;
					body.rotation = bodySnapshot.Rotation;
					if (!body.isKinematic)
					{
						body.linearVelocity = Vector3.zero;
						body.angularVelocity = Vector3.zero;
						body.Sleep();
					}
					NetworkTransform component = body.GetComponent<NetworkTransform>();
					if (component != null && component.IsSpawned)
					{
						component.Teleport(body.position, body.rotation, body.transform.localScale);
					}
				}
			}
			objectivesSatisfied = false;
		}

		private void FinalizeObjectiveResetServer()
		{
			ApplyCurrentRecipeToObjectives();
			for (int i = 0; i < stageObjectives.Length; i++)
			{
				IIndoorStageObjective indoorStageObjective = stageObjectives[i];
				if (indoorStageObjective != null && indoorStageObjective.IsActiveForRecipe)
				{
					indoorStageObjective.ResetObjectiveServer();
				}
			}
		}

		private void CleanupToolsAndGripsServer()
		{
			for (int i = 0; i < handheldItems.Length; i++)
			{
				HandheldItem handheldItem = handheldItems[i];
				if (handheldItem != null)
				{
					handheldItem.ResetItemServer();
				}
			}
			for (int j = 0; j < grabbableBodies.Length; j++)
			{
				grabbableBodies[j]?.ReleaseAllPoints();
			}
		}

		private void RestoreAuthoredBodyState()
		{
			for (int i = 0; i < bodySnapshots.Length; i++)
			{
				BodySnapshot bodySnapshot = bodySnapshots[i];
				Rigidbody body = bodySnapshot.Body;
				if (!(body == null))
				{
					body.isKinematic = bodySnapshot.IsKinematic;
					body.useGravity = bodySnapshot.UseGravity;
					body.detectCollisions = bodySnapshot.DetectCollisions;
					body.constraints = bodySnapshot.Constraints;
					body.collisionDetectionMode = bodySnapshot.CollisionMode;
					if (!body.isKinematic)
					{
						body.WakeUp();
					}
				}
			}
		}

		private void FreezeBodiesServer()
		{
			EnforceFrozenBodies();
		}

		private void EnforceFrozenBodies()
		{
			for (int i = 0; i < bodySnapshots.Length; i++)
			{
				Rigidbody body = bodySnapshots[i].Body;
				if (!(body == null))
				{
					if (!body.isKinematic)
					{
						body.linearVelocity = Vector3.zero;
						body.angularVelocity = Vector3.zero;
						body.isKinematic = true;
					}
					body.Sleep();
				}
			}
		}

		private void ApplyPresentationState(IndoorStageSectionState state, bool selectCheckpoint)
		{
			bool flag = state == IndoorStageSectionState.Future;
			bool flag2 = state == IndoorStageSectionState.Completed;
			if (flag)
			{
				SetAllControlledColliders(enabled: false);
			}
			else
			{
				RestoreControlledColliders();
				if (flag2)
				{
					DisableHandheldPickupColliders();
				}
			}
			bool flag3 = state == IndoorStageSectionState.Active || (flag ? showFutureContent : showCompletedContent);
			SetControlledRenderers(flag3);
			SetStageOnlyTextVisible(state == IndoorStageSectionState.Active);
			SetCheckpointSelected(selectCheckpoint);
			entryGate?.SetOpen(!flag);
			exitGate?.SetOpen(flag2);
			shortcutGate?.SetOpen(flag2);
			completionRope?.SetDeployed(flag2);
			ApplyCurrentRecipeToObjectives();
			if (flag)
			{
				SetAllControlledColliders(enabled: false);
			}
			if (!flag3)
			{
				SetControlledRenderers(visible: false);
			}
		}

		private void SetCheckpointSelected(bool selected)
		{
			if (checkpointRoot == null)
			{
				return;
			}
			if (!checkpointSafetyChecked)
			{
				checkpointSafetyChecked = true;
				checkpointCanToggle = checkpointRoot.GetComponentInChildren<NetworkObject>(includeInactive: true) == null;
				if (!checkpointCanToggle)
				{
					Debug.LogError("Checkpoint root '" + checkpointRoot.name + "' cannot contain a NetworkObject. Only static PlayerSpawnPoint markers may be toggled.", checkpointRoot);
				}
			}
			if (checkpointCanToggle && checkpointRoot.activeSelf != selected)
			{
				checkpointRoot.SetActive(selected);
			}
		}

		private void SetAllControlledColliders(bool enabled)
		{
			for (int i = 0; i < colliderSnapshots.Length; i++)
			{
				Collider collider = colliderSnapshots[i].Collider;
				if (!(collider == null))
				{
					collider.enabled = IsPersistentSupportCollider(collider) | enabled;
				}
			}
		}

		private void RestoreControlledColliders()
		{
			for (int i = 0; i < colliderSnapshots.Length; i++)
			{
				ColliderSnapshot colliderSnapshot = colliderSnapshots[i];
				if (colliderSnapshot.Collider != null)
				{
					colliderSnapshot.Collider.enabled = IsPersistentSupportCollider(colliderSnapshot.Collider) || colliderSnapshot.Enabled;
				}
			}
		}

		private static bool IsPersistentSupportCollider(Collider collider)
		{
			if (collider != null && !collider.isTrigger)
			{
				return collider.GetComponent<HandheldPlacementSurface>() != null;
			}
			return false;
		}

		private void DisableHandheldPickupColliders()
		{
			for (int i = 0; i < handheldItems.Length; i++)
			{
				Collider collider = ((handheldItems[i] != null) ? handheldItems[i].PickupCollider : null);
				if (collider != null)
				{
					collider.enabled = false;
				}
			}
		}

		private void SetControlledRenderers(bool visible)
		{
			for (int i = 0; i < rendererSnapshots.Length; i++)
			{
				RendererSnapshot rendererSnapshot = rendererSnapshots[i];
				if (rendererSnapshot.Renderer != null)
				{
					rendererSnapshot.Renderer.enabled = visible && rendererSnapshot.Enabled;
				}
			}
		}

		private void SetStageOnlyTextVisible(bool visible)
		{
			for (int i = 0; i < stageOnlyTextRenderers.Length; i++)
			{
				Renderer renderer = stageOnlyTextRenderers[i];
				if (renderer != null)
				{
					renderer.enabled = visible;
				}
			}
		}

		private void HandleSocketAccepted(RepairSocket _, GrabbableBody __)
		{
			if (runtimeState == IndoorStageSectionState.Active && !objectivesSatisfied)
			{
				objectivesSatisfied = EvaluateObjectives();
				if (objectivesSatisfied)
				{
					ObjectivesSatisfied?.Invoke(this);
				}
			}
		}

		private void SubscribeToSockets()
		{
			NormalizeArrays();
			for (int i = 0; i < repairSockets.Length; i++)
			{
				RepairSocket repairSocket = repairSockets[i];
				if (!(repairSocket == null))
				{
					repairSocket.Accepted -= HandleSocketAccepted;
					repairSocket.Accepted += HandleSocketAccepted;
				}
			}
		}

		private void UnsubscribeFromSockets()
		{
			for (int i = 0; i < repairSockets.Length; i++)
			{
				if (repairSockets[i] != null)
				{
					repairSockets[i].Accepted -= HandleSocketAccepted;
				}
			}
		}

		private void EnsureRuntimeState()
		{
			NormalizeArrays();
			DiscoverContentIfNeeded();
			CaptureRuntimeState();
		}

		private void CaptureRuntimeState()
		{
			if (!runtimeStateCaptured)
			{
				bodySnapshots = new BodySnapshot[controlledBodies.Length];
				for (int i = 0; i < controlledBodies.Length; i++)
				{
					Rigidbody rigidbody = controlledBodies[i];
					bool flag = rigidbody != null && (rigidbody.GetComponent<GrabbableBody>() != null || rigidbody.GetComponent<HandheldItem>() != null);
					bodySnapshots[i] = new BodySnapshot
					{
						Body = rigidbody,
						Position = ((rigidbody != null) ? rigidbody.position : Vector3.zero),
						Rotation = ((rigidbody != null) ? rigidbody.rotation : Quaternion.identity),
						IsKinematic = (!flag && rigidbody != null && rigidbody.isKinematic),
						UseGravity = (flag || (rigidbody != null && rigidbody.useGravity)),
						DetectCollisions = (flag || (rigidbody != null && rigidbody.detectCollisions)),
						Constraints = ((rigidbody != null) ? rigidbody.constraints : RigidbodyConstraints.None),
						CollisionMode = ((rigidbody != null) ? rigidbody.collisionDetectionMode : CollisionDetectionMode.Discrete),
						HasDedicatedReset = flag
					};
				}
				colliderSnapshots = new ColliderSnapshot[controlledColliders.Length];
				for (int j = 0; j < controlledColliders.Length; j++)
				{
					Collider collider = controlledColliders[j];
					colliderSnapshots[j] = new ColliderSnapshot
					{
						Collider = collider,
						Enabled = (collider != null && collider.enabled)
					};
				}
				rendererSnapshots = new RendererSnapshot[controlledRenderers.Length];
				for (int k = 0; k < controlledRenderers.Length; k++)
				{
					Renderer renderer = controlledRenderers[k];
					rendererSnapshots[k] = new RendererSnapshot
					{
						Renderer = renderer,
						Enabled = (renderer != null && renderer.enabled)
					};
				}
				for (int l = 0; l < grabbableBodies.Length; l++)
				{
					grabbableBodies[l]?.CaptureResetPose();
				}
				runtimeStateCaptured = true;
			}
		}

		private void DiscoverContentIfNeeded()
		{
			if (contentRoots.Length != 0 && (grabbableBodies.Length == 0 || handheldItems.Length == 0 || repairSockets.Length == 0 || controlledBodies.Length == 0 || controlledColliders.Length == 0 || controlledRenderers.Length == 0))
			{
				DiscoverContent(overwriteAll: false);
			}
		}

		private void DiscoverContent(bool overwriteAll)
		{
			if (overwriteAll || grabbableBodies.Length == 0)
			{
				grabbableBodies = CollectFromRoots<GrabbableBody>(contentRoots);
			}
			if (overwriteAll || handheldItems.Length == 0)
			{
				handheldItems = CollectFromRoots<HandheldItem>(contentRoots);
			}
			if (overwriteAll || repairSockets.Length == 0)
			{
				repairSockets = CollectFromRoots<RepairSocket>(contentRoots);
			}
			if (overwriteAll || objectiveBehaviours.Length == 0)
			{
				objectiveBehaviours = CollectObjectiveBehaviours(contentRoots);
				CacheStageObjectives();
			}
			if (overwriteAll || seededSupplyPiles.Length == 0)
			{
				seededSupplyPiles = CollectFromRoots<SeededSupplyPile>(contentRoots);
			}
			if (overwriteAll || controlledBodies.Length == 0)
			{
				controlledBodies = CollectFromRoots<Rigidbody>(contentRoots);
			}
			if (overwriteAll || controlledColliders.Length == 0)
			{
				controlledColliders = CollectFromRoots<Collider>(contentRoots);
			}
			if (overwriteAll || controlledRenderers.Length == 0)
			{
				controlledRenderers = CollectFromRoots<Renderer>(contentRoots);
			}
			if (overwriteAll || stageOnlyTextRenderers.Length == 0)
			{
				stageOnlyTextRenderers = CollectTextRenderers(contentRoots);
			}
		}

		private static Renderer[] CollectTextRenderers(GameObject[] roots)
		{
			TextMesh[] array = CollectFromRoots<TextMesh>(roots);
			List<Renderer> list = new List<Renderer>(array.Length);
			for (int i = 0; i < array.Length; i++)
			{
				Renderer renderer = ((array[i] != null) ? array[i].GetComponent<Renderer>() : null);
				if (renderer != null && !list.Contains(renderer))
				{
					list.Add(renderer);
				}
			}
			return list.ToArray();
		}

		private static T[] CollectFromRoots<T>(GameObject[] roots) where T : Component
		{
			if (roots == null || roots.Length == 0)
			{
				return Array.Empty<T>();
			}
			List<T> list = new List<T>();
			HashSet<T> hashSet = new HashSet<T>();
			foreach (GameObject gameObject in roots)
			{
				if (gameObject == null)
				{
					continue;
				}
				T[] componentsInChildren = gameObject.GetComponentsInChildren<T>(includeInactive: true);
				foreach (T val in componentsInChildren)
				{
					if (val != null && hashSet.Add(val))
					{
						list.Add(val);
					}
				}
			}
			return list.ToArray();
		}

		private void NormalizeArrays()
		{
			if (contentRoots == null)
			{
				contentRoots = Array.Empty<GameObject>();
			}
			if (grabbableBodies == null)
			{
				grabbableBodies = Array.Empty<GrabbableBody>();
			}
			if (handheldItems == null)
			{
				handheldItems = Array.Empty<HandheldItem>();
			}
			if (repairSockets == null)
			{
				repairSockets = Array.Empty<RepairSocket>();
			}
			if (objectiveBehaviours == null)
			{
				objectiveBehaviours = Array.Empty<MonoBehaviour>();
			}
			if (seededSupplyPiles == null)
			{
				seededSupplyPiles = Array.Empty<SeededSupplyPile>();
			}
			CacheStageObjectives();
			if (controlledBodies == null)
			{
				controlledBodies = Array.Empty<Rigidbody>();
			}
			if (controlledColliders == null)
			{
				controlledColliders = Array.Empty<Collider>();
			}
			if (controlledRenderers == null)
			{
				controlledRenderers = Array.Empty<Renderer>();
			}
			if (stageOnlyTextRenderers == null)
			{
				stageOnlyTextRenderers = Array.Empty<Renderer>();
			}
		}

		private static int CountNonNull<T>(T[] values) where T : UnityEngine.Object
		{
			if (values == null)
			{
				return 0;
			}
			int num = 0;
			for (int i = 0; i < values.Length; i++)
			{
				if (values[i] != null)
				{
					num++;
				}
			}
			return num;
		}

		private int CountActiveObjectives()
		{
			int num = 0;
			for (int i = 0; i < stageObjectives.Length; i++)
			{
				if (stageObjectives[i] != null && stageObjectives[i].IsActiveForRecipe)
				{
					num++;
				}
			}
			return num + CountNonNull(repairSockets);
		}

		private void CacheStageObjectives()
		{
			if (objectiveBehaviours == null || objectiveBehaviours.Length == 0)
			{
				stageObjectives = Array.Empty<IIndoorStageObjective>();
				return;
			}
			List<IIndoorStageObjective> list = new List<IIndoorStageObjective>(objectiveBehaviours.Length);
			for (int i = 0; i < objectiveBehaviours.Length; i++)
			{
				if (objectiveBehaviours[i] is IIndoorStageObjective item && !list.Contains(item))
				{
					list.Add(item);
				}
			}
			stageObjectives = list.ToArray();
		}

		private static MonoBehaviour[] CollectObjectiveBehaviours(GameObject[] roots)
		{
			MonoBehaviour[] array = CollectFromRoots<MonoBehaviour>(roots);
			List<MonoBehaviour> list = new List<MonoBehaviour>();
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i] is IIndoorStageObjective)
				{
					list.Add(array[i]);
				}
			}
			return list.ToArray();
		}

		private void ApplyCurrentRecipeToObjectives()
		{
			IndoorRunRecipeCoordinator instance = IndoorRunRecipeCoordinator.Instance;
			if (!(instance == null) && instance.TryGetStageRecipe(stageIndex, out var recipe))
			{
				for (int i = 0; i < stageObjectives.Length; i++)
				{
					stageObjectives[i]?.ApplyRecipe(recipe);
				}
				for (int j = 0; j < seededSupplyPiles.Length; j++)
				{
					seededSupplyPiles[j]?.ApplyRecipe(recipe);
				}
			}
		}

		private void SubscribeToRecipeCoordinator()
		{
			IndoorRunRecipeCoordinator instance = IndoorRunRecipeCoordinator.Instance;
			if (!(subscribedRecipeCoordinator == instance))
			{
				UnsubscribeFromRecipeCoordinator();
				subscribedRecipeCoordinator = instance;
				if (subscribedRecipeCoordinator != null)
				{
					subscribedRecipeCoordinator.RecipeChanged += HandleRunRecipeChanged;
				}
			}
		}

		private void UnsubscribeFromRecipeCoordinator()
		{
			if (subscribedRecipeCoordinator != null)
			{
				subscribedRecipeCoordinator.RecipeChanged -= HandleRunRecipeChanged;
				subscribedRecipeCoordinator = null;
			}
		}

		private void HandleRunRecipeChanged(IndoorRunRecipe run)
		{
			if (run.IsInitialized && stageIndex >= 0 && stageIndex < 8)
			{
				IndoorStageRecipe stage = run.GetStage(stageIndex);
				for (int i = 0; i < stageObjectives.Length; i++)
				{
					stageObjectives[i]?.ApplyRecipe(stage);
				}
				if (runtimeState == IndoorStageSectionState.Future)
				{
					SetAllControlledColliders(enabled: false);
				}
			}
		}

		private static bool IsServerRuntime()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton != null && singleton.IsListening)
			{
				return singleton.IsServer;
			}
			return false;
		}
	}
}
