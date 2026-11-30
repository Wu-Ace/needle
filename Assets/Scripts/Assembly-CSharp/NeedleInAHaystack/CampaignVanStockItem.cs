using System;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-1050)]
	[DisallowMultipleComponent]
	public sealed class CampaignVanStockItem : NetworkBehaviour
	{
		[SerializeField]
		private string productId;

		[SerializeField]
		private NetworkObject networkObject;

		[SerializeField]
		private GrabbableBody grabbableBody;

		[SerializeField]
		private HandheldItem handheldItem;

		[SerializeField]
		private CampaignVanStockRole stockRole;

		[Tooltip("Maximum credits this automatically supplied round prop contributes when undamaged.")]
		[SerializeField]
		[Min(0f)]
		private int startingRoundValue;

		[Tooltip("Rotation applied after the supply marker. Use this to lay tall stock flat.")]
		[SerializeField]
		private Vector3 supplyEulerOffset;

		[SerializeField]
		private int preferredSupplyMarkerIndex = -1;

		[SerializeField]
		private Transform installedPose;

		[SerializeField]
		private bool keepKinematicWhenMaterialized;

		[SerializeField]
		private bool countsTowardCertifiedBudget = true;

		[Tooltip("Model instantiated above an airdropped item while it descends; destroyed on landing.")]
		[SerializeField]
		private GameObject parachuteVisual;

		[SerializeField]
		[Min(0.5f)]
		private float parachuteFallSpeed = 2.8f;

		private Renderer[] renderers = Array.Empty<Renderer>();

		private Collider[] colliders = Array.Empty<Collider>();

		private bool[] authoredRendererStates = Array.Empty<bool>();

		private bool[] authoredColliderStates = Array.Empty<bool>();

		private Rigidbody targetBody;

		private GameLevelManager subscribedLevelManager;

		private bool captured;

		private bool locallyAppliedMaterializedState;

		private Bounds localStagingBounds;

		private Pose authoredStartingPose;

		private bool hasAuthoredStartingPose;

		private readonly NetworkVariable<bool> networkMaterialized = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<bool> networkRacked = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<bool> networkParachuting = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<int> networkRemainingRoundValue = new NetworkVariable<int>(0);

		private GameObject parachuteInstance;

		private Quaternion parachuteUprightRotation = Quaternion.identity;

		private bool hasParachuteUprightRotation;

		private RigidbodyConstraints constraintsBeforeParachute;

		private bool hasSavedParachuteConstraints;

		private NetworkLevelTimer valueDamageTimer;

		private double nextValueDamageTime;

		private double valueDamageArmedAt;

		private const float MinimumValueDamageSpeed = 4.8f;

		private const float FullValueDamageSpeed = 14f;

		private const float ValueDamageCooldownSeconds = 0.28f;

		private const float MaterializationDamageGraceSeconds = 1.5f;

		public string ProductId => productId;

		public bool IsMaterialized => networkMaterialized.Value;

		public new NetworkObject NetworkObject => networkObject;

		public GrabbableBody GrabbableBody => grabbableBody;

		public HandheldItem HandheldItem
		{
			get
			{
				if (!(handheldItem != null) || !handheldItem.IsAvailableAsHandheld)
				{
					return null;
				}
				return handheldItem;
			}
		}

		public int PreferredSupplyMarkerIndex => preferredSupplyMarkerIndex;

		public bool IsInstalledUpgrade => installedPose != null;

		public Transform InstalledPose => installedPose;

		public bool CountsTowardCertifiedBudget => countsTowardCertifiedBudget;

		public CampaignVanStockRole StockRole => stockRole;

		public bool IsAutomaticRoundProp => stockRole == CampaignVanStockRole.AutomaticRoundProp;

		public bool IsRequiredObjective => stockRole == CampaignVanStockRole.RequiredObjective;

		public bool IsShopEquipment => stockRole == CampaignVanStockRole.ShopEquipment;

		internal bool IsParachuting => networkParachuting.Value;

		public int StartingRoundValue
		{
			get
			{
				if (!IsAutomaticRoundProp)
				{
					return 0;
				}
				return Mathf.Max(0, startingRoundValue);
			}
		}

		public int RemainingRoundValue
		{
			get
			{
				if (!IsAutomaticRoundProp)
				{
					return 0;
				}
				return Mathf.Clamp(networkRemainingRoundValue.Value, 0, StartingRoundValue);
			}
		}

		public bool HasRoundValue
		{
			get
			{
				if (IsAutomaticRoundProp)
				{
					return StartingRoundValue > 0;
				}
				return false;
			}
		}

		public float Fragility01
		{
			get
			{
				if (!IsAutomaticRoundProp)
				{
					return 0f;
				}
				return InferFragility(productId + " " + base.gameObject.name, (grabbableBody != null && grabbableBody.Body != null) ? grabbableBody.Body.mass : 1f);
			}
		}

		public string FragilityLabel
		{
			get
			{
				if (!(Fragility01 >= 0.72f))
				{
					if (!(Fragility01 >= 0.42f))
					{
						return "LOW";
					}
					return "MEDIUM";
				}
				return "HIGH";
			}
		}

		private void Awake()
		{
			if (handheldItem != null && !handheldItem.IsAvailableAsHandheld)
			{
				handheldItem = null;
			}
			CaptureAuthoredStartingPose();
			if (IsAutomaticRoundProp && grabbableBody != null)
			{
				AccuratePropColliders.EnsureInstalled(grabbableBody);
			}
			CapturePresentation();
			ApplyHiddenState();
		}

		private void Start()
		{
			bool flag = false;
			if (IsAutomaticRoundProp && grabbableBody != null)
			{
				RestoreCapturedPresentationForCollisionRebuild();
				AccuratePropColliders accuratePropColliders = AccuratePropColliders.EnsureInstalled(grabbableBody);
				flag = accuratePropColliders != null && accuratePropColliders.RebuildAfterRuntimeVisualsInstalled();
			}
			if (flag)
			{
				captured = false;
				CapturePresentation();
			}
			else
			{
				CapturePresentation(refresh: true);
			}
			ApplyReplicatedState();
		}

		private void RestoreCapturedPresentationForCollisionRebuild()
		{
			if (!captured)
			{
				return;
			}
			int num = Mathf.Min(renderers.Length, authoredRendererStates.Length);
			for (int i = 0; i < num; i++)
			{
				if (renderers[i] != null)
				{
					renderers[i].enabled = authoredRendererStates[i];
				}
			}
			int num2 = Mathf.Min(colliders.Length, authoredColliderStates.Length);
			for (int j = 0; j < num2; j++)
			{
				if (colliders[j] != null)
				{
					colliders[j].enabled = authoredColliderStates[j];
				}
			}
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			NetworkVariable<bool> networkVariable = networkMaterialized;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleMaterializedChanged));
			NetworkVariable<bool> networkVariable2 = networkRacked;
			networkVariable2.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable2.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleRackedChanged));
			NetworkVariable<bool> networkVariable3 = networkParachuting;
			networkVariable3.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable3.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleParachutingChanged));
			NetworkVariable<int> networkVariable4 = networkRemainingRoundValue;
			networkVariable4.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Combine(networkVariable4.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleRemainingRoundValueChanged));
			BindLevelReset();
			if (base.IsServer)
			{
				networkRemainingRoundValue.Value = StartingRoundValue;
			}
			ApplyReplicatedState();
			ToggleParachuteVisual(networkParachuting.Value);
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<bool> networkVariable = networkMaterialized;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleMaterializedChanged));
			NetworkVariable<bool> networkVariable2 = networkRacked;
			networkVariable2.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable2.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleRackedChanged));
			NetworkVariable<bool> networkVariable3 = networkParachuting;
			networkVariable3.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable3.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleParachutingChanged));
			NetworkVariable<int> networkVariable4 = networkRemainingRoundValue;
			networkVariable4.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Remove(networkVariable4.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleRemainingRoundValueChanged));
			RestoreConstraintsAfterParachute();
			ToggleParachuteVisual(active: false);
			if (subscribedLevelManager != null)
			{
				subscribedLevelManager.LevelReset -= HandleLevelReset;
				subscribedLevelManager = null;
			}
			base.OnNetworkDespawn();
		}

		private void FixedUpdate()
		{
			Rigidbody rigidbody = ((targetBody != null) ? targetBody : (targetBody = ResolveBody()));
			if (networkRacked.Value)
			{
				EnforceRackedBodyState(rigidbody);
				if (base.IsSpawned && base.IsServer && networkParachuting.Value)
				{
					networkParachuting.Value = false;
				}
			}
			else
			{
				if (!base.IsSpawned || !base.IsServer || !networkParachuting.Value)
				{
					return;
				}
				bool flag = grabbableBody != null && grabbableBody.HasAnyReservation;
				if ((rigidbody == null || rigidbody.isKinematic) | flag)
				{
					networkParachuting.Value = false;
					return;
				}
				ApplyParachuteDescent(rigidbody, parachuteFallSpeed, holdUpright: false, Quaternion.identity);
				if (hasParachuteUprightRotation)
				{
					rigidbody.MoveRotation(parachuteUprightRotation);
				}
			}
		}

		private void OnCollisionEnter(Collision collision)
		{
			if (base.IsSpawned && base.IsServer)
			{
				ApplyRoundValueDamageServer(collision);
				HandleParachuteContactServer(collision);
			}
		}

		private void OnCollisionStay(Collision collision)
		{
			if (base.IsSpawned && base.IsServer)
			{
				HandleParachuteContactServer(collision);
			}
		}

		private void HandleParachuteContactServer(Collision collision)
		{
			if (!networkParachuting.Value || collision == null || collision.contactCount <= 0)
			{
				return;
			}
			CampaignVanStockItem campaignVanStockItem = ((collision.collider != null) ? collision.collider.GetComponentInParent<CampaignVanStockItem>() : null);
			if (!(campaignVanStockItem != null) || !(campaignVanStockItem != this) || campaignVanStockItem.IsGroundSupportedServer())
			{
				RepairRewardBag repairRewardBag = ((collision.collider != null) ? collision.collider.GetComponentInParent<RepairRewardBag>() : null);
				if (!(repairRewardBag != null) || !repairRewardBag.IsParachuting)
				{
					networkParachuting.Value = false;
				}
			}
		}

		private bool IsGroundSupportedServer()
		{
			return IsGroundSupportedServer(0, this);
		}

		private bool IsGroundSupportedServer(int depth, CampaignVanStockItem origin)
		{
			Rigidbody rigidbody = ((targetBody != null) ? targetBody : (targetBody = ResolveBody()));
			if (rigidbody != null && !rigidbody.isKinematic && (networkParachuting.Value || Mathf.Abs(rigidbody.linearVelocity.y) > 0.45f))
			{
				return false;
			}
			Bounds bounds = CalculateWorldColliderBounds();
			float maxDistance = Mathf.Max(0.16f, bounds.extents.y + 0.18f);
			RaycastHit[] array = Physics.RaycastAll(bounds.center, Vector3.down, maxDistance, -1, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < array.Length; i++)
			{
				Collider collider = array[i].collider;
				if (collider == null || collider.transform == base.transform || collider.transform.IsChildOf(base.transform))
				{
					continue;
				}
				Rigidbody attachedRigidbody = collider.attachedRigidbody;
				if (!(rigidbody != null) || !(attachedRigidbody == rigidbody))
				{
					CampaignVanStockItem componentInParent = collider.GetComponentInParent<CampaignVanStockItem>();
					if (!(componentInParent != null) || (!(componentInParent == origin) && depth < 6 && componentInParent.IsGroundSupportedServer(depth + 1, origin)))
					{
						return true;
					}
				}
			}
			return false;
		}

		private Bounds CalculateWorldColliderBounds()
		{
			Collider[] array = ((colliders.Length != 0) ? colliders : GetComponentsInChildren<Collider>(includeInactive: true));
			bool flag = false;
			Bounds result = new Bounds(base.transform.position, Vector3.one * 0.1f);
			foreach (Collider collider in array)
			{
				if (!(collider == null) && !collider.isTrigger && collider.enabled)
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

		private void HandleParachutingChanged(bool previous, bool current)
		{
			if (!current)
			{
				RestoreConstraintsAfterParachute();
			}
			ToggleParachuteVisual(current);
		}

		private void LockRotationForParachute(Rigidbody body)
		{
			if (!(body == null))
			{
				if (!hasSavedParachuteConstraints)
				{
					constraintsBeforeParachute = body.constraints;
					hasSavedParachuteConstraints = true;
				}
				body.constraints = constraintsBeforeParachute | RigidbodyConstraints.FreezeRotation;
			}
		}

		private void RestoreConstraintsAfterParachute()
		{
			if (hasSavedParachuteConstraints)
			{
				Rigidbody rigidbody = ((targetBody != null) ? targetBody : ResolveBody());
				if (rigidbody != null)
				{
					rigidbody.constraints = constraintsBeforeParachute;
				}
				hasSavedParachuteConstraints = false;
			}
		}

		private void HandleRemainingRoundValueChanged(int previous, int current)
		{
			if (previous != current)
			{
				CampaignVanHub.Active?.NotifyRoundValueChanged();
				if (previous > current && IsMaterialized)
				{
					WorldValueLossPopup.Show(previous - current, ResolveValuePopupPosition());
				}
			}
		}

		private Vector3 ResolveValuePopupPosition()
		{
			CapturePresentation();
			bool flag = false;
			Bounds bounds = default;
			for (int i = 0; i < renderers.Length; i++)
			{
				Renderer renderer = renderers[i];
				if (!(renderer == null) && renderer.enabled)
				{
					if (!flag)
					{
						bounds = renderer.bounds;
						flag = true;
					}
					else
					{
						bounds.Encapsulate(renderer.bounds);
					}
				}
			}
			if (!flag)
			{
				return base.transform.position + Vector3.up * 0.8f;
			}
			return new Vector3(bounds.center.x, bounds.max.y + 0.25f, bounds.center.z);
		}

		private void ToggleParachuteVisual(bool active)
		{
			if (!active)
			{
				if (parachuteInstance != null)
				{
					UnityEngine.Object.Destroy(parachuteInstance);
					parachuteInstance = null;
				}
			}
			else if (!(parachuteInstance != null))
			{
				parachuteInstance = CreateParachutePresentation(base.transform, "Airdrop Parachute");
			}
		}

		private GameObject CreateParachutePresentation(Transform cargo, string instanceName)
		{
			return InstantiateParachutePresentation(parachuteVisual, cargo, instanceName);
		}

		internal static GameObject InstantiateParachutePresentation(GameObject visualPrefab, Transform cargo, string instanceName, float canopySpan = 3.4f)
		{
			if (visualPrefab == null || cargo == null)
			{
				return null;
			}
			GameObject gameObject = UnityEngine.Object.Instantiate(visualPrefab, cargo);
			gameObject.name = (string.IsNullOrWhiteSpace(instanceName) ? "Airdrop Parachute" : instanceName);
			Collider[] componentsInChildren = gameObject.GetComponentsInChildren<Collider>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				UnityEngine.Object.Destroy(componentsInChildren[i]);
			}
			Renderer[] componentsInChildren2 = gameObject.GetComponentsInChildren<Renderer>(includeInactive: true);
			for (int i = 0; i < componentsInChildren2.Length; i++)
			{
				Material[] materials = componentsInChildren2[i].materials;
				foreach (Material material in materials)
				{
					if (material != null && material.HasProperty("_Cull"))
					{
						material.SetFloat("_Cull", 0f);
						material.doubleSidedGI = true;
					}
				}
			}
			Light[] componentsInChildren3 = gameObject.GetComponentsInChildren<Light>(includeInactive: true);
			for (int i = 0; i < componentsInChildren3.Length; i++)
			{
				componentsInChildren3[i].enabled = false;
			}
			Vector3 lossyScale = cargo.lossyScale;
			Vector3 localScale = gameObject.transform.localScale;
			localScale.x /= Mathf.Max(0.0001f, Mathf.Abs(lossyScale.x));
			localScale.y /= Mathf.Max(0.0001f, Mathf.Abs(lossyScale.y));
			localScale.z /= Mathf.Max(0.0001f, Mathf.Abs(lossyScale.z));
			gameObject.transform.localScale = localScale;
			canopySpan = Mathf.Max(0.1f, canopySpan);
			Bounds bounds = CalculateWorldRenderBounds(cargo, gameObject.transform);
			Bounds bounds2 = CalculateWorldRenderBounds(gameObject.transform, null);
			float num = Mathf.Max(0.05f, Mathf.Max(bounds2.size.x, bounds2.size.z));
			float num2 = canopySpan / num;
			gameObject.transform.localScale = gameObject.transform.localScale * num2;
			bounds2 = CalculateWorldRenderBounds(gameObject.transform, null);
			Vector3 vector = new Vector3(bounds.center.x - bounds2.center.x, bounds.max.y + 0.25f - bounds2.min.y, bounds.center.z - bounds2.center.z);
			gameObject.transform.position += vector;
			return gameObject;
		}

		private static Bounds CalculateWorldRenderBounds(Transform root, Transform exclude)
		{
			Bounds result = new Bounds(root.position, Vector3.zero);
			bool flag = true;
			Renderer[] componentsInChildren = root.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (!(renderer == null) && (!(exclude != null) || !renderer.transform.IsChildOf(exclude)))
				{
					if (flag)
					{
						result = renderer.bounds;
						flag = false;
					}
					else
					{
						result.Encapsulate(renderer.bounds);
					}
				}
			}
			return result;
		}

		private void OnValidate()
		{
			productId = productId?.Trim() ?? string.Empty;
			if (networkObject == null)
			{
				networkObject = GetComponent<NetworkObject>();
			}
			if (grabbableBody == null)
			{
				grabbableBody = GetComponent<GrabbableBody>();
			}
			if (handheldItem == null)
			{
				HandheldItem component = GetComponent<HandheldItem>();
				if (component != null && component.IsAvailableAsHandheld)
				{
					handheldItem = component;
				}
			}
			else if (!handheldItem.IsAvailableAsHandheld)
			{
				handheldItem = null;
			}
		}

		public void Configure(string configuredProductId, NetworkObject configuredNetworkObject, GrabbableBody configuredGrabbableBody, HandheldItem configuredHandheldItem, Vector3 configuredSupplyEulerOffset = default(Vector3), int configuredPreferredSupplyMarkerIndex = -1, Transform configuredInstalledPose = null, bool configuredKeepKinematicWhenMaterialized = false, bool configuredCountsTowardCertifiedBudget = true, CampaignVanStockRole configuredStockRole = CampaignVanStockRole.ShopEquipment, int configuredStartingRoundValue = 0)
		{
			productId = configuredProductId?.Trim() ?? string.Empty;
			networkObject = ((configuredNetworkObject != null) ? configuredNetworkObject : GetComponent<NetworkObject>());
			grabbableBody = configuredGrabbableBody;
			handheldItem = ((configuredHandheldItem != null && configuredHandheldItem.IsAvailableAsHandheld) ? configuredHandheldItem : null);
			supplyEulerOffset = configuredSupplyEulerOffset;
			preferredSupplyMarkerIndex = configuredPreferredSupplyMarkerIndex;
			installedPose = configuredInstalledPose;
			keepKinematicWhenMaterialized = configuredKeepKinematicWhenMaterialized;
			countsTowardCertifiedBudget = configuredCountsTowardCertifiedBudget;
			stockRole = configuredStockRole;
			startingRoundValue = ((stockRole == CampaignVanStockRole.AutomaticRoundProp) ? Mathf.Max(0, configuredStartingRoundValue) : 0);
			captured = false;
			CapturePresentation();
		}

		public bool MaterializeServer(Pose pose)
		{
			return MaterializeServer(pose, pose);
		}

		public bool MaterializeServer(Pose pose, Pose resetPose)
		{
			if (!CanMaterializeServer())
			{
				return false;
			}
			CapturePresentation();
			if (!TryResolveMaterializationPose(pose, out var stagedPose))
			{
				return false;
			}
			if (!TryResolveMaterializationPose(resetPose, out var stagedPose2))
			{
				return false;
			}
			bool aircraftDrop = grabbableBody != null && installedPose == null && stagedPose.position.y - stagedPose2.position.y > 2f;
			return MaterializeResolvedServer(stagedPose, stagedPose2, aircraftDrop);
		}

		public bool MaterializeAtAuthoredPoseServer()
		{
			if (!CanMaterializeServer())
			{
				return false;
			}
			if (!hasAuthoredStartingPose)
			{
				CaptureAuthoredStartingPose();
			}
			if (!IsAuthoredStartingPoseUsable())
			{
				return false;
			}
			CapturePresentation();
			return MaterializeResolvedServer(authoredStartingPose, authoredStartingPose, aircraftDrop: false);
		}

		private bool IsAuthoredStartingPoseUsable()
		{
			Terrain activeTerrain = Terrain.activeTerrain;
			TerrainData terrainData = ((activeTerrain != null) ? activeTerrain.terrainData : null);
			if (activeTerrain == null || terrainData == null)
			{
				return true;
			}
			Vector3 vector = authoredStartingPose.position - activeTerrain.transform.position;
			if (vector.x < 0f || vector.z < 0f || vector.x > terrainData.size.x || vector.z > terrainData.size.z)
			{
				return true;
			}
			float num = activeTerrain.SampleHeight(authoredStartingPose.position) + activeTerrain.transform.position.y;
			return authoredStartingPose.position.y >= num - 2.5f;
		}

		private bool CanMaterializeServer()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if ((!(singleton != null) || !singleton.IsListening || singleton.IsServer) && !IsMaterialized)
			{
				return !string.IsNullOrWhiteSpace(productId);
			}
			return false;
		}

		private void CaptureAuthoredStartingPose()
		{
			authoredStartingPose = new Pose(base.transform.position, base.transform.rotation);
			hasAuthoredStartingPose = true;
		}

		private bool MaterializeResolvedServer(Pose stagedPose, Pose stagedResetPose, bool aircraftDrop)
		{
			if (aircraftDrop)
			{
				parachuteUprightRotation = CalculateUprightRotation(stagedPose.rotation);
				hasParachuteUprightRotation = true;
				stagedPose = new Pose(stagedPose.position, parachuteUprightRotation);
			}
			else
			{
				hasParachuteUprightRotation = false;
				networkParachuting.Value = false;
			}
			if ((object)targetBody == null)
			{
				targetBody = ResolveBody();
			}
			if (targetBody != null)
			{
				StopDynamicMotion(targetBody);
				targetBody.isKinematic = true;
				targetBody.position = stagedPose.position;
				targetBody.rotation = stagedPose.rotation;
				if (aircraftDrop)
				{
					LockRotationForParachute(targetBody);
				}
				else
				{
					RestoreConstraintsAfterParachute();
				}
				base.transform.SetPositionAndRotation(stagedPose.position, stagedPose.rotation);
			}
			else
			{
				base.transform.SetPositionAndRotation(stagedPose.position, stagedPose.rotation);
			}
			if (grabbableBody != null)
			{
				grabbableBody.SetResetPose(stagedResetPose.position, stagedResetPose.rotation);
			}
			if (handheldItem != null)
			{
				handheldItem.RecaptureResetPoseAtCurrentWorldPose();
			}
			NetworkPoseSnap.SnapIfPresent(base.gameObject);
			networkRacked.Value = handheldItem != null;
			networkMaterialized.Value = true;
			if (IsAutomaticRoundProp)
			{
				networkRemainingRoundValue.Value = StartingRoundValue;
				valueDamageArmedAt = Time.timeAsDouble + 1.5;
				nextValueDamageTime = valueDamageArmedAt;
			}
			if (aircraftDrop)
			{
				networkParachuting.Value = true;
			}
			ApplyReplicatedState();
			StopDynamicMotion(targetBody);
			return true;
		}

		public bool CanMaterializeAt(Pose markerPose)
		{
			if (!TryResolveMaterializationPose(markerPose, out var stagedPose))
			{
				return false;
			}
			Vector3 center = stagedPose.position + stagedPose.rotation * localStagingBounds.center;
			Vector3 halfExtents = Vector3.Max(localStagingBounds.extents - Vector3.one * 0.015f, Vector3.one * 0.02f);
			Collider[] array = Physics.OverlapBox(center, halfExtents, stagedPose.rotation, -1, QueryTriggerInteraction.Ignore);
			foreach (Collider collider in array)
			{
				if (!(collider == null) && !(collider.transform == base.transform) && !collider.transform.IsChildOf(base.transform))
				{
					return false;
				}
			}
			return true;
		}

		public Pose GetGroundedPose(Vector3 groundPoint, Quaternion rotation)
		{
			CapturePresentation();
			Vector3 vector = rotation * localStagingBounds.center;
			Vector3 extents = localStagingBounds.extents;
			float num = Mathf.Abs((rotation * Vector3.right).y) * extents.x + Mathf.Abs((rotation * Vector3.up).y) * extents.y + Mathf.Abs((rotation * Vector3.forward).y) * extents.z;
			float y = groundPoint.y - (vector.y - num);
			return new Pose(new Vector3(groundPoint.x, y, groundPoint.z), rotation);
		}

		private bool TryResolveMaterializationPose(Pose markerPose, out Pose stagedPose)
		{
			CapturePresentation();
			Quaternion quaternion = markerPose.rotation * Quaternion.Euler(supplyEulerOffset);
			Vector3 vector = quaternion * localStagingBounds.center;
			Vector3 extents = localStagingBounds.extents;
			float num = Mathf.Abs((quaternion * Vector3.right).y) * extents.x + Mathf.Abs((quaternion * Vector3.up).y) * extents.y + Mathf.Abs((quaternion * Vector3.forward).y) * extents.z;
			float y = markerPose.position.y + 0.035f - (vector.y - num);
			stagedPose = new Pose(new Vector3(markerPose.position.x, y, markerPose.position.z), quaternion);
			if (IsFinite(stagedPose.position))
			{
				return IsFinite(stagedPose.rotation);
			}
			return false;
		}

		public void ResetStockServer()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton != null) || !singleton.IsListening || singleton.IsServer)
			{
				networkRacked.Value = false;
				networkMaterialized.Value = false;
				networkParachuting.Value = false;
				if (IsAutomaticRoundProp)
				{
					networkRemainingRoundValue.Value = StartingRoundValue;
				}
				ApplyHiddenState();
			}
		}

		internal void ReleaseRackServer()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if ((!(singleton != null) || !singleton.IsListening || singleton.IsServer) && networkRacked.Value)
			{
				networkRacked.Value = false;
			}
		}

		internal bool TryRestoreRackServer()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton != null && singleton.IsListening && !singleton.IsServer)
			{
				return false;
			}
			if (!IsMaterialized || handheldItem == null)
			{
				return false;
			}
			networkRacked.Value = true;
			ApplyReplicatedState();
			return true;
		}

		internal void ApplyDeliveryVelocityServer(Vector3 velocity)
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton != null) || !singleton.IsListening || singleton.IsServer)
			{
				if ((object)targetBody == null)
				{
					targetBody = ResolveBody();
				}
				if (!(targetBody == null) && !targetBody.isKinematic && IsFinite(velocity))
				{
					targetBody.linearVelocity = (networkParachuting.Value ? (Vector3.down * Mathf.Clamp(Mathf.Abs(velocity.y), 1.8f, 4f)) : Vector3.ClampMagnitude(velocity, 14f));
					targetBody.angularVelocity = Vector3.zero;
					targetBody.WakeUp();
				}
			}
		}

		internal static void ApplyParachuteDescent(Rigidbody body, float authoredFallSpeed, bool holdUpright, Quaternion uprightRotation)
		{
			if (!(body == null))
			{
				Vector3 linearVelocity = body.linearVelocity;
				float num = Mathf.Max(0.5f, authoredFallSpeed) * CalculateParachuteMassMultiplier(body.mass);
				if (linearVelocity.y < 0f - num)
				{
					linearVelocity.y = 0f - num;
				}
				linearVelocity.x = 0f;
				linearVelocity.z = 0f;
				body.linearVelocity = linearVelocity;
				body.angularVelocity = Vector3.zero;
				if (holdUpright)
				{
					body.MoveRotation(uprightRotation);
				}
			}
		}

		internal static float CalculateParachuteMassMultiplier(float mass)
		{
			return Mathf.Lerp(0.68f, 1.9f, Mathf.InverseLerp(8f, 148f, mass));
		}

		public static Quaternion CalculateUprightRotation(Quaternion rotation)
		{
			Vector3 vector = Vector3.ProjectOnPlane(rotation * Vector3.forward, Vector3.up);
			if (vector.sqrMagnitude < 0.0001f)
			{
				vector = Vector3.ProjectOnPlane(rotation * Vector3.right, Vector3.up);
			}
			if (vector.sqrMagnitude < 0.0001f)
			{
				vector = Vector3.forward;
			}
			return Quaternion.LookRotation(vector.normalized, Vector3.up);
		}

		public void ReassertReplicatedState()
		{
			ApplyReplicatedState();
		}

		private void HandleMaterializedChanged(bool _, bool __)
		{
			ApplyReplicatedState();
		}

		private void HandleRackedChanged(bool _, bool __)
		{
			ApplyReplicatedState();
		}

		private void BindLevelReset()
		{
			GameLevelManager gameLevelManager = UnityEngine.Object.FindFirstObjectByType<GameLevelManager>();
			if (!(gameLevelManager == subscribedLevelManager))
			{
				if (subscribedLevelManager != null)
				{
					subscribedLevelManager.LevelReset -= HandleLevelReset;
				}
				subscribedLevelManager = gameLevelManager;
				if (subscribedLevelManager != null)
				{
					subscribedLevelManager.LevelReset += HandleLevelReset;
				}
			}
		}

		private void HandleLevelReset()
		{
			if (base.IsServer && IsAutomaticRoundProp)
			{
				networkRemainingRoundValue.Value = StartingRoundValue;
				valueDamageArmedAt = Time.timeAsDouble + 1.5;
				nextValueDamageTime = valueDamageArmedAt;
			}
			if (IsMaterialized && handheldItem != null && (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening || base.IsServer))
			{
				TryRestoreRackServer();
			}
			else
			{
				ApplyReplicatedState();
			}
		}

		private void ApplyRoundValueDamageServer(Collision collision)
		{
			if (!IsAutomaticRoundProp || !IsMaterialized || RemainingRoundValue <= 0 || collision == null || grabbableBody == null || grabbableBody.HasAnyReservation || networkParachuting.Value || Time.timeAsDouble < valueDamageArmedAt || Time.timeAsDouble < nextValueDamageTime)
			{
				return;
			}
			if ((object)valueDamageTimer == null)
			{
				valueDamageTimer = UnityEngine.Object.FindFirstObjectByType<NetworkLevelTimer>();
			}
			if (!(valueDamageTimer == null) && valueDamageTimer.Phase == LevelTimerPhase.Running && (!(collision.collider != null) || !(collision.collider.GetComponentInParent<PhysicsPlayerController>() != null)))
			{
				float num = 0f;
				for (int i = 0; i < collision.contactCount; i++)
				{
					Vector3 normal = collision.GetContact(i).normal;
					num = Mathf.Max(num, Mathf.Abs(Vector3.Dot(collision.relativeVelocity, normal)));
				}
				int num2 = CalculateFragilityAdjustedRoundValueLoss(StartingRoundValue, num, Fragility01);
				if (num2 > 0)
				{
					nextValueDamageTime = Time.timeAsDouble + 0.2800000011920929;
					networkRemainingRoundValue.Value = Mathf.Max(0, RemainingRoundValue - num2);
				}
			}
		}

		public static int CalculateRoundValueLoss(int startingValue, float impactSpeed)
		{
			return CalculateFragilityAdjustedRoundValueLoss(startingValue, impactSpeed, 0.5f);
		}

		public static int CalculateFragilityAdjustedRoundValueLoss(int startingValue, float impactSpeed, float fragility01)
		{
			startingValue = Mathf.Max(0, startingValue);
			fragility01 = Mathf.Clamp01(float.IsFinite(fragility01) ? fragility01 : 0.5f);
			float num = Mathf.Lerp(6.8f, 4.8f, fragility01);
			float b = Mathf.Lerp(15.5f, 11.5f, fragility01);
			if (startingValue == 0 || !float.IsFinite(impactSpeed) || impactSpeed < num)
			{
				return 0;
			}
			float num2 = Mathf.InverseLerp(num, b, impactSpeed);
			float a = Mathf.Lerp(0.025f, 0.055f, fragility01);
			float b2 = Mathf.Lerp(0.24f, 0.5f, fragility01);
			float num3 = Mathf.Lerp(a, b2, num2 * num2);
			return Mathf.Clamp(Mathf.CeilToInt((float)startingValue * num3), 1, startingValue);
		}

		public static float InferFragility(string itemName, float mass)
		{
			string value = itemName ?? string.Empty;
			bool flag = ContainsAny(value, "glass", "mirror", "lamp", "screen", "monitor", "television", "tv", "vase", "ceramic", "porcelain", "chandelier", "bulb");
			bool flag2 = ContainsAny(value, "crate", "container", "barrel", "beam", "pallet", "anvil", "metal", "steel", "safe", "mattress", "tire", "tyre");
			float num = (flag ? 0.9f : (flag2 ? 0.2f : 0.5f));
			float num2 = Mathf.InverseLerp(2f, 90f, Mathf.Max(0f, mass));
			return Mathf.Clamp(num - num2 * (flag ? 0.08f : 0.18f), 0.08f, 0.95f);
		}

		private static bool ContainsAny(string value, params string[] tokens)
		{
			for (int i = 0; i < tokens.Length; i++)
			{
				if (value.IndexOf(tokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return true;
				}
			}
			return false;
		}

		private void ApplyReplicatedState()
		{
			CapturePresentation();
			if (!IsMaterialized)
			{
				locallyAppliedMaterializedState = false;
				ApplyHiddenState();
				return;
			}
			bool flag = !locallyAppliedMaterializedState;
			locallyAppliedMaterializedState = true;
			if (flag || networkRacked.Value)
			{
				for (int i = 0; i < renderers.Length; i++)
				{
					if (renderers[i] != null)
					{
						renderers[i].enabled = authoredRendererStates[i];
					}
				}
				for (int j = 0; j < colliders.Length; j++)
				{
					if (colliders[j] != null)
					{
						colliders[j].enabled = authoredColliderStates[j];
					}
				}
			}
			if (handheldItem != null && !networkRacked.Value)
			{
				handheldItem.ReassertCurrentPresentation();
			}
			if ((object)targetBody == null)
			{
				targetBody = ResolveBody();
			}
			if (!(targetBody != null) || (!(NetworkManager.Singleton == null) && NetworkManager.Singleton.IsListening && !NetworkManager.Singleton.IsServer))
			{
				return;
			}
			if (handheldItem != null)
			{
				if (networkRacked.Value)
				{
					EnforceRackedBodyState(targetBody);
				}
			}
			else if (flag && !keepKinematicWhenMaterialized)
			{
				targetBody.isKinematic = false;
				targetBody.WakeUp();
			}
			else if (keepKinematicWhenMaterialized)
			{
				StopDynamicMotion(targetBody);
				targetBody.isKinematic = true;
				targetBody.Sleep();
			}
		}

		private void ApplyHiddenState()
		{
			CapturePresentation();
			for (int i = 0; i < renderers.Length; i++)
			{
				if (renderers[i] != null)
				{
					renderers[i].enabled = false;
				}
			}
			for (int j = 0; j < colliders.Length; j++)
			{
				if (colliders[j] != null)
				{
					colliders[j].enabled = false;
				}
			}
			if ((object)targetBody == null)
			{
				targetBody = ResolveBody();
			}
			if (!(targetBody == null))
			{
				StopDynamicMotion(targetBody);
				targetBody.isKinematic = true;
				targetBody.Sleep();
			}
		}

		private static void StopDynamicMotion(Rigidbody body)
		{
			if (!(body == null) && !body.isKinematic)
			{
				body.linearVelocity = Vector3.zero;
				body.angularVelocity = Vector3.zero;
			}
		}

		private static void EnforceRackedBodyState(Rigidbody body)
		{
			if (!(body == null))
			{
				StopDynamicMotion(body);
				if (!body.isKinematic)
				{
					body.isKinematic = true;
				}
				body.Sleep();
			}
		}

		private Rigidbody ResolveBody()
		{
			if (handheldItem != null)
			{
				return handheldItem.Body;
			}
			if (grabbableBody != null)
			{
				return grabbableBody.Body;
			}
			return GetComponent<Rigidbody>();
		}

		private void CapturePresentation(bool refresh = false)
		{
			if (captured && !refresh)
			{
				return;
			}
			Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: true);
			Collider[] componentsInChildren2 = GetComponentsInChildren<Collider>(includeInactive: true);
			if (!captured)
			{
				renderers = componentsInChildren;
				colliders = componentsInChildren2;
				authoredRendererStates = new bool[renderers.Length];
				authoredColliderStates = new bool[colliders.Length];
				for (int i = 0; i < renderers.Length; i++)
				{
					authoredRendererStates[i] = renderers[i] != null && renderers[i].enabled;
				}
				for (int j = 0; j < colliders.Length; j++)
				{
					authoredColliderStates[j] = colliders[j] != null && colliders[j].enabled;
				}
				CaptureLocalStagingBounds();
			}
			else
			{
				Array.Resize(ref authoredRendererStates, componentsInChildren.Length);
				for (int k = renderers.Length; k < componentsInChildren.Length; k++)
				{
					authoredRendererStates[k] = componentsInChildren[k] != null && componentsInChildren[k].enabled;
				}
				renderers = componentsInChildren;
				Array.Resize(ref authoredColliderStates, componentsInChildren2.Length);
				for (int l = colliders.Length; l < componentsInChildren2.Length; l++)
				{
					authoredColliderStates[l] = componentsInChildren2[l] != null && componentsInChildren2[l].enabled;
				}
				colliders = componentsInChildren2;
				CaptureLocalStagingBounds();
			}
			if ((object)targetBody == null)
			{
				targetBody = ResolveBody();
			}
			captured = true;
		}

		private void CaptureLocalStagingBounds()
		{
			bool initialized = false;
			Bounds bounds = default;
			for (int i = 0; i < colliders.Length; i++)
			{
				Collider collider = colliders[i];
				if (collider == null || !authoredColliderStates[i] || collider.isTrigger)
				{
					continue;
				}
				bool flag = collider.enabled;
				collider.enabled = true;
				Physics.SyncTransforms();
				if (collider is BoxCollider boxCollider)
				{
					Vector3 vector = boxCollider.size * 0.5f;
					for (int j = 0; j < 8; j++)
					{
						Vector3 position = boxCollider.center + new Vector3(((j & 1) == 0) ? (0f - vector.x) : vector.x, ((j & 2) == 0) ? (0f - vector.y) : vector.y, ((j & 4) == 0) ? (0f - vector.z) : vector.z);
						EncapsulateLocalPoint(base.transform.InverseTransformPoint(boxCollider.transform.TransformPoint(position)), ref bounds, ref initialized);
					}
				}
				else
				{
					Bounds bounds2 = collider.bounds;
					Vector3 min = bounds2.min;
					Vector3 max = bounds2.max;
					for (int k = 0; k < 8; k++)
					{
						Vector3 position2 = new Vector3(((k & 1) == 0) ? min.x : max.x, ((k & 2) == 0) ? min.y : max.y, ((k & 4) == 0) ? min.z : max.z);
						EncapsulateLocalPoint(base.transform.InverseTransformPoint(position2), ref bounds, ref initialized);
					}
				}
				collider.enabled = flag;
			}
			localStagingBounds = (initialized ? bounds : new Bounds(Vector3.zero, Vector3.one * 0.5f));
		}

		private static void EncapsulateLocalPoint(Vector3 point, ref Bounds bounds, ref bool initialized)
		{
			if (!initialized)
			{
				bounds = new Bounds(point, Vector3.zero);
				initialized = true;
			}
			else
			{
				bounds.Encapsulate(point);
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

		protected override void __initializeVariables()
		{
			if (networkMaterialized == null)
			{
				throw new Exception("CampaignVanStockItem.networkMaterialized cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkMaterialized.Initialize(this);
			__nameNetworkVariable(networkMaterialized, "networkMaterialized");
			NetworkVariableFields.Add(networkMaterialized);
			if (networkRacked == null)
			{
				throw new Exception("CampaignVanStockItem.networkRacked cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkRacked.Initialize(this);
			__nameNetworkVariable(networkRacked, "networkRacked");
			NetworkVariableFields.Add(networkRacked);
			if (networkParachuting == null)
			{
				throw new Exception("CampaignVanStockItem.networkParachuting cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkParachuting.Initialize(this);
			__nameNetworkVariable(networkParachuting, "networkParachuting");
			NetworkVariableFields.Add(networkParachuting);
			if (networkRemainingRoundValue == null)
			{
				throw new Exception("CampaignVanStockItem.networkRemainingRoundValue cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkRemainingRoundValue.Initialize(this);
			__nameNetworkVariable(networkRemainingRoundValue, "networkRemainingRoundValue");
			NetworkVariableFields.Add(networkRemainingRoundValue);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "CampaignVanStockItem";
		}
	}
}
