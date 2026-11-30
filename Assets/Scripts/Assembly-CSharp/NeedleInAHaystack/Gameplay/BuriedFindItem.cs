using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public class BuriedFindItem : HandheldItem
	{
		private static readonly HashSet<BuriedFindItem> SpawnedFinds = new HashSet<BuriedFindItem>();

		private readonly NetworkVariable<uint> networkFindId = new NetworkVariable<uint>(0u);

		private readonly NetworkVariable<BuriedFindType> networkFindType = new NetworkVariable<BuriedFindType>(BuriedFindType.BeeNest);

		private readonly NetworkVariable<int> networkVariantStage = new NetworkVariable<int>(0);

		private readonly NetworkVariable<bool> networkInventoryStowed = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<bool> networkBuriedAnchored = new NetworkVariable<bool>(value: false);

		private HaystackDirector sourceDirector;

		private uint preparedFindId;

		private BuriedFindType preparedFindType;

		private int preparedVariantStage;

		private bool hasPreparedIdentity;

		private bool preparedAnchoredOnReveal;

		private bool anchoredUntilFirstPickup;

		private float nextWorldPersistenceAt;

		private BuriedFindLifecycle persistenceLifecycle = BuriedFindLifecycle.World;

		private bool hasPersistedPose;

		private Vector3 lastPersistedPosition;

		private Quaternion lastPersistedRotation = Quaternion.identity;

		private Vector3 lastSafeWorldPosition;

		private Quaternion lastSafeWorldRotation = Quaternion.identity;

		private bool hasSafeWorldPose;

		private float nextWorldSafetyCheckAt;

		private Collider[] inventoryStowedColliders = Array.Empty<Collider>();

		private bool[] inventoryStowedColliderStates = Array.Empty<bool>();

		private bool inventoryVisualWasActive = true;

		private bool inventoryStowedPresentationApplied;

		private Collider[] anchoredColliders = Array.Empty<Collider>();

		private bool[] anchoredTriggerStates = Array.Empty<bool>();

		private bool anchoredPassThroughApplied;

		private Renderer[] anchoredRenderers = Array.Empty<Renderer>();

		private bool[] anchoredRendererEnabledStates = Array.Empty<bool>();

		private bool[] anchoredRendererForceOffStates = Array.Empty<bool>();

		private bool[] anchoredRendererOcclusionStates = Array.Empty<bool>();

		private bool anchoredVisibilityApplied;

		private bool anchoredVisualRootWasActive;

		private float nextBuriedSupportCheckAt;

		private int consecutiveUnsupportedBuriedChecks;

		private readonly NetworkVariable<int> competitiveSourceSlot = new NetworkVariable<int>(-1);

		private static readonly List<Terrain> SafetyTerrainScratch = new List<Terrain>(8);

		private static WildlifePlayArea cachedPlayArea;

		private static HaystackDirector cachedPlayAreaDirector;

		private static float cachedPlayAreaAt = float.NegativeInfinity;

		public uint FindId => networkFindId.Value;

		public BuriedFindType FindType => networkFindType.Value;

		public int VariantStage => networkVariantStage.Value;

		public HaystackDirector SourceDirector
		{
			get
			{
				if (competitiveSourceSlot.Value < 0)
				{
					return sourceDirector;
				}
				return CompetitiveRace.Active?.ForSlot(competitiveSourceSlot.Value);
			}
		}

		public bool InventoryStowed => networkInventoryStowed.Value;

		internal bool IsSceneryRock => FindType == BuriedFindType.Rock && SurfaceRockPopulation.IsSurfaceRockId(FindId);

		public bool IsBuriedAnchored => networkBuriedAnchored.Value;

		public override bool IsAvailableAsHandheld
		{
			get
			{
				if (!InventoryStowed && !IsSceneryRock)
				{
					if (FindType != BuriedFindType.JokerNeedle)
					{
						return SourceDirector?.AllowsTool(BuriedFindInventory.ToTool(FindType, VariantStage)) ?? true;
					}
					return true;
				}
				return false;
			}
		}

		public override string DisplayName
		{
			get
			{
				if (FindType != BuriedFindType.JokerNeedle)
				{
					return base.DisplayName;
				}
				return GameLocalization.Text("Needle");
			}
		}

		public override bool UsesChargedThrowInput => true;

		public static event Action<BuriedFindStateChange> StateChangedServer;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetSpawnedFinds()
		{
			SpawnedFinds.Clear();
		}

		internal void TransferCompetitiveSource(HaystackDirector destination)
		{
			if (base.IsServer && !(destination == null) && destination.IsCompetitive)
			{
				sourceDirector = destination;
				competitiveSourceSlot.Value = destination.CompetitiveSlot;
			}
		}

		protected override bool ShouldEnableColliderForMode(Collider collider, HandheldItemMode mode)
		{
			if (!networkInventoryStowed.Value)
			{
				return base.ShouldEnableColliderForMode(collider, mode);
			}
			return false;
		}

		public virtual void ConfigureBeforeSpawnServer(HaystackDirector director, uint findId, BuriedFindType type, int variantStage = 0, bool anchorUntilPickedUp = false)
		{
			if (base.IsSpawned || findId == 0)
			{
				throw new InvalidOperationException("A buried find must be configured once before NetworkObject.Spawn.");
			}
			sourceDirector = director;
			preparedFindId = findId;
			preparedFindType = type;
			preparedVariantStage = Mathf.Clamp(variantStage, 0, BombFindItem.HayAirstrikeVariant);
			preparedAnchoredOnReveal = anchorUntilPickedUp;
			hasPreparedIdentity = true;
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			if (base.IsServer && sourceDirector != null)
			{
				competitiveSourceSlot.Value = sourceDirector.CompetitiveSlot;
			}
			NetworkVariable<bool> networkVariable = networkInventoryStowed;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleInventoryStowedChanged));
			NetworkVariable<bool> networkVariable2 = networkBuriedAnchored;
			networkVariable2.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable2.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleBuriedAnchoredChanged));
			if (base.IsServer && hasPreparedIdentity)
			{
				networkFindId.Value = preparedFindId;
				networkFindType.Value = preparedFindType;
				networkVariantStage.Value = preparedVariantStage;
				anchoredUntilFirstPickup = preparedAnchoredOnReveal;
				networkBuriedAnchored.Value = preparedAnchoredOnReveal;
				hasPreparedIdentity = false;
			}
			if (base.IsServer && sourceDirector == null)
			{
				sourceDirector = HaystackDirector.ActiveServerDirector;
			}
			if (base.IsServer && !hasSafeWorldPose && IsFinite(base.transform.position) && IsFinite(base.transform.rotation))
			{
				lastSafeWorldPosition = base.transform.position;
				lastSafeWorldRotation = base.transform.rotation;
				hasSafeWorldPose = true;
			}
			SpawnedFinds.Add(this);
			if (FindType == BuriedFindType.JokerNeedle)
			{
				Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].enabled = false;
				}
				GameObject obj = HayInventoryWorldItem.CreateObjectiveModelVisual(goose: false);
				Transform transform = ((base.VisualRoot != null) ? base.VisualRoot : base.transform);
				obj.transform.SetParent(transform, worldPositionStays: false);
				obj.transform.localScale = new Vector3(1f / transform.lossyScale.x, 1f / transform.lossyScale.y, 1f / transform.lossyScale.z);
			}
			ApplyInventoryStowedPresentation(networkInventoryStowed.Value);
			if (base.IsServer && anchoredUntilFirstPickup && base.Body != null)
			{
				base.Body.linearVelocity = Vector3.zero;
				base.Body.angularVelocity = Vector3.zero;
				base.Body.useGravity = false;
				base.Body.isKinematic = true;
				base.Body.Sleep();
			}
			ApplyBuriedAnchoredPresentation(networkBuriedAnchored.Value);
			if (base.IsServer && anchoredUntilFirstPickup)
			{
				nextBuriedSupportCheckAt = Time.unscaledTime + 0.35f;
			}
		}

		public override void OnNetworkDespawn()
		{
			SpawnedFinds.Remove(this);
			NetworkVariable<bool> networkVariable = networkInventoryStowed;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleInventoryStowedChanged));
			NetworkVariable<bool> networkVariable2 = networkBuriedAnchored;
			networkVariable2.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable2.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleBuriedAnchoredChanged));
			ApplyBuriedAnchoredPresentation(anchored: false);
			base.OnNetworkDespawn();
		}

		public override bool TryPrimaryUseOwner(HandheldItemController holder)
		{
			return false;
		}

		internal void PlayBuriedRevealPresentationServer()
		{
			if (base.IsServer && base.IsSpawned)
			{
				PlayBuriedRevealPresentationClientRpc();
			}
		}

		[ClientRpc]
		private void PlayBuriedRevealPresentationClientRpc()
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				ClientRpcParams clientRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendClientRpc(3439667069u, clientRpcParams, RpcDelivery.Reliable);
				__endSendClientRpc(ref bufferWriter, 3439667069u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				BuriedFindRuntimeCoordinator.NotifyFindSpawned(this);
			}
		}

		internal bool TryGetCurrentHolderServer(out HandheldItemController holder)
		{
			return TryResolveHolder(out holder);
		}

		internal static BuriedFindItem FindSpawnedById(uint findId)
		{
			if (findId == 0)
			{
				return null;
			}
			foreach (BuriedFindItem spawnedFind in SpawnedFinds)
			{
				if (spawnedFind != null && spawnedFind.IsSpawned && spawnedFind.FindId == findId)
				{
					return spawnedFind;
				}
			}
			return null;
		}

		internal static void CopySpawnedFinds(List<BuriedFindItem> destination)
		{
			if (destination == null)
			{
				return;
			}
			destination.Clear();
			foreach (BuriedFindItem spawnedFind in SpawnedFinds)
			{
				if (spawnedFind != null && spawnedFind.IsSpawned)
				{
					destination.Add(spawnedFind);
				}
			}
		}

		internal bool TryDropForDisplayServer(HandheldItemController holder)
		{
			string rejection;
			if (holder != null)
			{
				return TryVoluntaryDropServer(holder, base.HoldingHand, out rejection);
			}
			return false;
		}

		public override string GetContextPromptOwner(HandheldItemController holder)
		{
			if (!base.IsHeld)
			{
				return string.Empty;
			}
			return "HOLD RIGHT CLICK  Throw    G  Drop";
		}

		protected override void OnPickedUpServer(HandheldItemController holder, HandSide hand)
		{
			SourceDirector?.ClaimTributeGnomeServer(FindId);
			anchoredUntilFirstPickup = false;
			networkBuriedAnchored.Value = false;
			ApplyBuriedAnchoredPresentation(anchored: false);
			if (base.Body != null)
			{
				base.Body.useGravity = true;
			}
			ReportStateServer(BuriedFindLifecycle.World, VariantStage, 0uL);
		}

		protected override void OnReleasedServer(HandheldItemController holder, bool forced)
		{
			anchoredUntilFirstPickup = false;
			networkBuriedAnchored.Value = false;
			ApplyBuriedAnchoredPresentation(anchored: false);
			if (base.Body != null)
			{
				base.Body.useGravity = true;
				base.Body.isKinematic = false;
				base.Body.WakeUp();
			}
			ReportStateServer(BuriedFindLifecycle.World, VariantStage, 0uL);
		}

		internal bool ReleaseForMagnetServer()
		{
			if (!base.IsServer || base.IsHeld || InventoryStowed || base.Body == null || !(this is NailFindItem))
			{
				return false;
			}
			if (sourceDirector != null && !sourceDirector.TryPromoteBuriedFindForPhysicsReleaseServer(FindId) && !HaystackDirector.IsExternalBuriedFindPickupEligible(FindId, base.IsSpawned, InventoryStowed, SourceDirector == sourceDirector, base.gameObject.scene == sourceDirector.gameObject.scene))
			{
				return false;
			}
			anchoredUntilFirstPickup = false;
			networkBuriedAnchored.Value = false;
			ApplyBuriedAnchoredPresentation(anchored: false);
			base.Body.isKinematic = false;
			base.Body.useGravity = true;
			base.Body.WakeUp();
			ReportStateServer(BuriedFindLifecycle.World, VariantStage, 0uL);
			return true;
		}

		internal bool TakeIntoCraneGrabServer()
		{
			if (!base.IsServer || !base.IsSpawned || FindId == 0 || base.IsHeld || InventoryStowed || base.Body == null)
			{
				return false;
			}
			if (this is CarrotFindItem { IsPlanted: not false })
			{
				return false;
			}
			setSourceDirectorIfNeeded();
			if (anchoredUntilFirstPickup && sourceDirector != null && !sourceDirector.TryPromoteBuriedFindForPhysicsReleaseServer(FindId) && !HaystackDirector.IsExternalBuriedFindPickupEligible(FindId, base.IsSpawned, InventoryStowed, SourceDirector == sourceDirector, base.gameObject.scene == sourceDirector.gameObject.scene))
			{
				return false;
			}
			anchoredUntilFirstPickup = false;
			consecutiveUnsupportedBuriedChecks = 0;
			networkBuriedAnchored.Value = false;
			ApplyBuriedAnchoredPresentation(anchored: false);
			if (!base.Body.isKinematic)
			{
				base.Body.linearVelocity = Vector3.zero;
				base.Body.angularVelocity = Vector3.zero;
			}
			base.Body.isKinematic = true;
			base.Body.useGravity = false;
			ReportStateServer(BuriedFindLifecycle.World, VariantStage, 0uL);
			return true;
		}

		internal void ReleaseFromCraneGrabServer()
		{
			if (base.IsServer && base.IsSpawned && !(base.Body == null) && !base.IsHeld && !InventoryStowed)
			{
				base.Body.isKinematic = false;
				base.Body.useGravity = true;
				base.Body.linearVelocity = Vector3.down * 0.5f;
				base.Body.angularVelocity = Vector3.zero;
				base.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
				base.Body.WakeUp();
				CommitServerMoveServer();
			}
		}

		internal bool ReleaseFromOldPileServer()
		{
			if (!base.IsServer || !base.IsSpawned || FindId == 0 || base.IsHeld || InventoryStowed)
			{
				return false;
			}
			setSourceDirectorIfNeeded();
			if (anchoredUntilFirstPickup)
			{
				if (this is CarrotFindItem { IsPlanted: not false })
				{
					return false;
				}
				Collider[] findColliders = ((anchoredColliders.Length != 0) ? anchoredColliders : GetComponentsInChildren<Collider>(includeInactive: true));
				Vector3 correction = Vector3.zero;
				if (sourceDirector != null && sourceDirector.IsSpawned)
				{
					ResolveBuriedSupportProbe(out var bottomCenter, out var footprintRadius);
					if (sourceDirector.HasBuriedFindSupport(bottomCenter, footprintRadius, out var _, out var _) || !sourceDirector.TryResolveBuriedFindCollisionOverlap(findColliders, out correction))
					{
						ReportStateServer(BuriedFindLifecycle.Revealed, VariantStage, 0uL);
						return false;
					}
				}
				if (correction != Vector3.zero)
				{
					base.transform.position += correction;
					if (base.Body != null)
					{
						base.Body.position = base.transform.position;
					}
				}
				anchoredUntilFirstPickup = false;
				consecutiveUnsupportedBuriedChecks = 0;
				networkBuriedAnchored.Value = false;
				ApplyBuriedAnchoredPresentation(anchored: false);
			}
			if (base.Body != null)
			{
				base.Body.isKinematic = false;
				base.Body.useGravity = true;
				base.Body.linearVelocity = Vector3.zero;
				base.Body.angularVelocity = Vector3.zero;
				base.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
				base.Body.WakeUp();
			}
			ReportStateServer(BuriedFindLifecycle.World, VariantStage, 0uL);
			return true;
		}

		internal void CommitServerMoveServer()
		{
			if (base.IsServer && base.IsSpawned && FindId != 0 && !InventoryStowed)
			{
				SnapNetworkTransformServer(base.transform.position, base.transform.rotation);
				FlushPersistenceServer();
			}
		}

		internal void WakeLooseServer()
		{
			if (base.IsServer && base.IsSpawned && !base.IsHeld && !InventoryStowed && !anchoredUntilFirstPickup && !(base.Body == null) && !base.Body.isKinematic)
			{
				base.Body.WakeUp();
			}
		}

		private void HandleBuriedAnchoredChanged(bool _, bool anchored)
		{
			ApplyBuriedAnchoredPresentation(anchored);
		}

		private void ApplyBuriedAnchoredPresentation(bool anchored)
		{
			ApplyAnchoredPassThrough(anchored);
			ApplyAnchoredVisibility(anchored);
		}

		private void ApplyAnchoredPassThrough(bool passThrough)
		{
			if (passThrough)
			{
				if (anchoredPassThroughApplied)
				{
					return;
				}
				anchoredColliders = GetComponentsInChildren<Collider>(includeInactive: true);
				anchoredTriggerStates = new bool[anchoredColliders.Length];
				for (int i = 0; i < anchoredColliders.Length; i++)
				{
					Collider collider = anchoredColliders[i];
					if (!(collider == null) && collider.enabled)
					{
						anchoredTriggerStates[i] = collider.isTrigger;
						collider.isTrigger = true;
					}
				}
				anchoredPassThroughApplied = true;
			}
			else
			{
				if (!anchoredPassThroughApplied)
				{
					return;
				}
				int num = Mathf.Min(anchoredColliders.Length, anchoredTriggerStates.Length);
				for (int j = 0; j < num; j++)
				{
					Collider collider2 = anchoredColliders[j];
					if (collider2 != null)
					{
						collider2.isTrigger = anchoredTriggerStates[j];
					}
				}
				anchoredColliders = Array.Empty<Collider>();
				anchoredTriggerStates = Array.Empty<bool>();
				anchoredPassThroughApplied = false;
			}
		}

		private void ApplyAnchoredVisibility(bool visible)
		{
			if (visible)
			{
				if (!anchoredVisibilityApplied)
				{
					anchoredVisualRootWasActive = base.VisualRoot == null || base.VisualRoot.gameObject.activeSelf;
					anchoredRenderers = ((base.VisualRoot != null) ? base.VisualRoot.GetComponentsInChildren<Renderer>(includeInactive: true) : GetComponentsInChildren<Renderer>(includeInactive: true));
					anchoredRendererForceOffStates = new bool[anchoredRenderers.Length];
					anchoredRendererOcclusionStates = new bool[anchoredRenderers.Length];
					anchoredRendererEnabledStates = new bool[anchoredRenderers.Length];
					for (int i = 0; i < anchoredRenderers.Length; i++)
					{
						Renderer renderer = anchoredRenderers[i];
						if (!(renderer == null))
						{
							anchoredRendererEnabledStates[i] = renderer.enabled;
							anchoredRendererForceOffStates[i] = renderer.forceRenderingOff;
							anchoredRendererOcclusionStates[i] = renderer.allowOcclusionWhenDynamic;
						}
					}
					anchoredVisibilityApplied = true;
				}
				MaintainAnchoredVisibility();
			}
			else
			{
				if (!anchoredVisibilityApplied)
				{
					return;
				}
				int num = Mathf.Min(anchoredRenderers.Length, Mathf.Min(anchoredRendererEnabledStates.Length, Mathf.Min(anchoredRendererForceOffStates.Length, anchoredRendererOcclusionStates.Length)));
				for (int j = 0; j < num; j++)
				{
					Renderer renderer2 = anchoredRenderers[j];
					if (!(renderer2 == null))
					{
						renderer2.enabled = anchoredRendererEnabledStates[j];
						renderer2.forceRenderingOff = anchoredRendererForceOffStates[j];
						renderer2.allowOcclusionWhenDynamic = anchoredRendererOcclusionStates[j];
					}
				}
				anchoredRenderers = Array.Empty<Renderer>();
				anchoredRendererEnabledStates = Array.Empty<bool>();
				anchoredRendererForceOffStates = Array.Empty<bool>();
				anchoredRendererOcclusionStates = Array.Empty<bool>();
				anchoredVisibilityApplied = false;
			}
		}

		private void MaintainAnchoredVisibility()
		{
			if (!anchoredVisibilityApplied || InventoryStowed)
			{
				return;
			}
			if (anchoredVisualRootWasActive && base.VisualRoot != null && !base.VisualRoot.gameObject.activeSelf)
			{
				base.VisualRoot.gameObject.SetActive(value: true);
			}
			for (int i = 0; i < anchoredRenderers.Length; i++)
			{
				Renderer renderer = anchoredRenderers[i];
				if (!(renderer == null))
				{
					renderer.enabled = i < anchoredRendererEnabledStates.Length && anchoredRendererEnabledStates[i];
					renderer.forceRenderingOff = false;
					renderer.allowOcclusionWhenDynamic = false;
				}
			}
		}

		protected override void UpdateItemPresentation()
		{
			base.UpdateItemPresentation();
			if (networkBuriedAnchored.Value)
			{
				MaintainAnchoredVisibility();
			}
		}

		protected override void OnServerFixedUpdate()
		{
			base.OnServerFixedUpdate();
			if (!base.IsServer || base.IsHeld || InventoryStowed)
			{
				return;
			}
			if (anchoredUntilFirstPickup && Time.unscaledTime >= nextBuriedSupportCheckAt)
			{
				nextBuriedSupportCheckAt = Time.unscaledTime + 0.2f;
				EvaluateBuriedSupportServer();
			}
			if (Time.unscaledTime >= nextWorldSafetyCheckAt)
			{
				nextWorldSafetyCheckAt = Time.unscaledTime + 0.45f;
				UpdateWorldSafetyServer();
			}
			if (!(Time.unscaledTime < nextWorldPersistenceAt))
			{
				nextWorldPersistenceAt = Time.unscaledTime + 1f;
				if (!hasPersistedPose || (!(base.Body == null) && !base.Body.IsSleeping()) || !((base.transform.position - lastPersistedPosition).sqrMagnitude < 0.0004f) || !(Quaternion.Angle(base.transform.rotation, lastPersistedRotation) < 0.5f))
				{
					ReportStateServer(persistenceLifecycle, VariantStage, 0uL);
				}
			}
		}

		private void EvaluateBuriedSupportServer()
		{
			if (!base.IsServer || !anchoredUntilFirstPickup || base.IsHeld || InventoryStowed || this is CarrotFindItem { IsPlanted: not false })
			{
				return;
			}
			MaintainAnchoredVisibility();
			setSourceDirectorIfNeeded();
			if (sourceDirector == null || !sourceDirector.IsSpawned)
			{
				return;
			}
			ResolveBuriedSupportProbe(out var bottomCenter, out var footprintRadius);
			bool flag = sourceDirector.HasBuriedFindSupport(bottomCenter, footprintRadius, out var occupiedSamples, out var sampleCount);
			consecutiveUnsupportedBuriedChecks = ((!flag) ? (consecutiveUnsupportedBuriedChecks + 1) : 0);
			if (!BuriedFindSupportPolicy.ShouldRelease(occupiedSamples, sampleCount, consecutiveUnsupportedBuriedChecks))
			{
				return;
			}
			Collider[] findColliders = ((anchoredColliders.Length != 0) ? anchoredColliders : GetComponentsInChildren<Collider>(includeInactive: true));
			if (!sourceDirector.TryResolveBuriedFindCollisionOverlap(findColliders, out var correction) || !sourceDirector.TryPromoteBuriedFindForPhysicsReleaseServer(FindId))
			{
				return;
			}
			if (correction != Vector3.zero)
			{
				base.transform.position += correction;
				if (base.Body != null)
				{
					base.Body.position = base.transform.position;
				}
			}
			anchoredUntilFirstPickup = false;
			consecutiveUnsupportedBuriedChecks = 0;
			networkBuriedAnchored.Value = false;
			ApplyBuriedAnchoredPresentation(anchored: false);
			if (base.Body != null)
			{
				base.Body.isKinematic = false;
				base.Body.linearVelocity = Vector3.zero;
				base.Body.angularVelocity = Vector3.zero;
				base.Body.useGravity = true;
				base.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
				base.Body.WakeUp();
			}
			ReportStateServer(BuriedFindLifecycle.World, VariantStage, 0uL);
		}

		private void ResolveBuriedSupportProbe(out Vector3 bottomCenter, out float footprintRadius)
		{
			bool flag = false;
			Bounds bounds = new Bounds(base.transform.position, Vector3.zero);
			Collider[] array = ((anchoredColliders.Length != 0) ? anchoredColliders : GetComponentsInChildren<Collider>(includeInactive: true));
			foreach (Collider collider in array)
			{
				if (!(collider == null) && collider.enabled)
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
			if (!flag)
			{
				Renderer[] array2 = ((base.VisualRoot != null) ? base.VisualRoot.GetComponentsInChildren<Renderer>(includeInactive: true) : Array.Empty<Renderer>());
				foreach (Renderer renderer in array2)
				{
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
			}
			bottomCenter = (flag ? new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) : base.transform.position);
			footprintRadius = (flag ? Mathf.Clamp(Mathf.Max(bounds.extents.x, bounds.extents.z), 0.1f, 1.1f) : 0.2f);
		}

		protected void SetVariantStageServer(int stage)
		{
			if (base.IsServer)
			{
				networkVariantStage.Value = Mathf.Clamp(stage, 0, BombFindItem.HayAirstrikeVariant);
			}
		}

		public void ReportStateServer(BuriedFindLifecycle lifecycle, int variantStage, ulong attachmentNetworkId = 0uL, string attachmentSocket = "", string attachmentTargetPath = "")
		{
			if (base.IsServer && FindId != 0)
			{
				persistenceLifecycle = lifecycle;
				setSourceDirectorIfNeeded();
				if (this is NailFindItem && (lifecycle == BuriedFindLifecycle.Revealed || lifecycle == BuriedFindLifecycle.Inventory))
				{
					sourceDirector?.RecordContractNailServer(FindId);
				}
				sourceDirector?.TryUpdateBuriedFindStateServer(FindId, lifecycle, base.transform.position, base.transform.rotation, variantStage, attachmentNetworkId, attachmentSocket, attachmentTargetPath);
				hasPersistedPose = true;
				lastPersistedPosition = base.transform.position;
				lastPersistedRotation = base.transform.rotation;
				StateChangedServer?.Invoke(new BuriedFindStateChange(this, lifecycle, variantStage, attachmentNetworkId, attachmentSocket, attachmentTargetPath));
			}
		}

		public virtual void FlushPersistenceServer()
		{
			if (base.IsServer && FindId != 0)
			{
				ReportStateServer(persistenceLifecycle, VariantStage, 0uL);
			}
		}

		private void setSourceDirectorIfNeeded()
		{
			if (sourceDirector == null)
			{
				sourceDirector = HaystackDirector.ActiveServerDirector;
			}
		}

		protected virtual void OnWorldRecoveryServer()
		{
		}

		internal virtual bool TryStowInHotbarServer()
		{
			if (!base.IsServer || !base.IsSpawned || FindId == 0 || InventoryStowed || HaystackDirector.IsLoadedCannonPayload(base.NetworkObjectId))
			{
				return false;
			}
			if (base.IsHeld)
			{
				StowHeldWithoutPhysicsServer();
			}
			else
			{
				OnPickedUpServer(null, base.PickupHand);
			}
			if (base.Body != null)
			{
				if (!base.Body.isKinematic)
				{
					base.Body.linearVelocity = Vector3.zero;
					base.Body.angularVelocity = Vector3.zero;
				}
				base.Body.isKinematic = true;
				base.Body.Sleep();
			}
			networkInventoryStowed.Value = true;
			ApplyInventoryStowedPresentation(stowed: true);
			ReportStateServer(BuriedFindLifecycle.Inventory, VariantStage, 0uL);
			return true;
		}

		internal bool TryRestoreFromHotbarServer(Pose worldPose)
		{
			if (this is PigPlushFindItem { RedemptionPending: not false })
			{
				return false;
			}
			if (!base.IsServer || !base.IsSpawned || FindId == 0 || !InventoryStowed || !IsFinite(worldPose.position) || !IsFinite(worldPose.rotation))
			{
				return false;
			}
			base.transform.SetPositionAndRotation(worldPose.position, worldPose.rotation);
			if (base.Body != null)
			{
				base.Body.position = worldPose.position;
				base.Body.rotation = worldPose.rotation;
				base.Body.isKinematic = false;
				base.Body.linearVelocity = Vector3.zero;
				base.Body.angularVelocity = Vector3.zero;
				base.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
				base.Body.WakeUp();
			}
			SnapNetworkTransformServer(worldPose.position, worldPose.rotation);
			networkInventoryStowed.Value = false;
			ApplyInventoryStowedPresentation(stowed: false);
			ReportStateServer(BuriedFindLifecycle.World, VariantStage, 0uL);
			return true;
		}

		private void HandleInventoryStowedChanged(bool _, bool stowed)
		{
			ApplyInventoryStowedPresentation(stowed);
		}

		private void ApplyInventoryStowedPresentation(bool stowed)
		{
			if (stowed)
			{
				if (inventoryStowedPresentationApplied)
				{
					return;
				}
				inventoryStowedColliders = GetComponentsInChildren<Collider>(includeInactive: true);
				inventoryStowedColliderStates = new bool[inventoryStowedColliders.Length];
				for (int i = 0; i < inventoryStowedColliders.Length; i++)
				{
					Collider collider = inventoryStowedColliders[i];
					if (!(collider == null))
					{
						inventoryStowedColliderStates[i] = collider.enabled;
						collider.enabled = false;
					}
				}
				if (base.VisualRoot != null)
				{
					inventoryVisualWasActive = base.VisualRoot.gameObject.activeSelf;
					base.VisualRoot.gameObject.SetActive(value: false);
				}
				inventoryStowedPresentationApplied = true;
				return;
			}
			if (inventoryStowedPresentationApplied)
			{
				for (int j = 0; j < inventoryStowedColliders.Length; j++)
				{
					Collider collider2 = inventoryStowedColliders[j];
					if (collider2 != null)
					{
						collider2.enabled = inventoryStowedColliderStates[j];
					}
				}
				if (base.VisualRoot != null)
				{
					base.VisualRoot.gameObject.SetActive(inventoryVisualWasActive);
				}
				inventoryStowedColliders = Array.Empty<Collider>();
				inventoryStowedColliderStates = Array.Empty<bool>();
				inventoryStowedPresentationApplied = false;
			}
			ReassertCurrentPresentation();
		}

		private static bool IsFinite(Quaternion value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z) && float.IsFinite(value.w))
			{
				return value.x * value.x + value.y * value.y + value.z * value.z + value.w * value.w > 0.01f;
			}
			return false;
		}

		private static bool IsFinite(Vector3 value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y))
			{
				return float.IsFinite(value.z);
			}
			return false;
		}

		private void UpdateWorldSafetyServer()
		{
			if (this is CarrotFindItem { IsPlanted: not false })
			{
				return;
			}
			setSourceDirectorIfNeeded();
			Vector3 position = base.transform.position;
			bool flag = float.IsFinite(position.x) && float.IsFinite(position.y) && float.IsFinite(position.z);
			SafetyTerrainScratch.Clear();
			Terrain.GetActiveTerrains(SafetyTerrainScratch);
			bool num = SafetyTerrainScratch.Count > 0;
			SafetyTerrainScratch.Clear();
			bool flag2 = TerrainSandService.TryGetTerrainHeight(position, out var height);
			bool flag3 = !num | flag2;
			if (!flag2)
			{
				height = -50f;
			}
			float num2 = ((sourceDirector != null) ? Mathf.Max(120f, sourceDirector.DomeRadius * 3f, PlayAreaRecoveryRadius(sourceDirector) + 25f) : 220f);
			bool flag4 = sourceDirector == null || Vector3.ProjectOnPlane(position - sourceDirector.transform.position, Vector3.up).sqrMagnitude <= num2 * num2;
			if (!flag || !flag3 || !flag4 || position.y < height - 8f)
			{
				Vector3 position2 = (hasSafeWorldPose ? (lastSafeWorldPosition + Vector3.up * 0.35f) : ResolveFallbackRecoveryPoint());
				Quaternion rotation = (hasSafeWorldPose ? lastSafeWorldRotation : Quaternion.identity);
				OnWorldRecoveryServer();
				base.transform.SetPositionAndRotation(position2, rotation);
				if (base.Body != null)
				{
					base.Body.position = position2;
					base.Body.rotation = rotation;
					base.Body.linearVelocity = Vector3.zero;
					base.Body.angularVelocity = Vector3.zero;
					base.Body.isKinematic = false;
					base.Body.WakeUp();
				}
				ReportStateServer(BuriedFindLifecycle.World, VariantStage, 0uL);
			}
			else if (position.y <= height + 3f || base.Body == null || base.Body.IsSleeping())
			{
				lastSafeWorldPosition = position;
				lastSafeWorldRotation = base.transform.rotation;
				hasSafeWorldPose = true;
			}
		}

		private static float PlayAreaRecoveryRadius(HaystackDirector director)
		{
			if (director == null)
			{
				return 0f;
			}
			if (cachedPlayAreaDirector != director || Time.unscaledTime - cachedPlayAreaAt > 10f)
			{
				cachedPlayAreaDirector = director;
				cachedPlayAreaAt = Time.unscaledTime;
				cachedPlayArea = WildlifePlayArea.Capture(director.DomeCenterWorld, 0f);
			}
			if (cachedPlayArea == null || !cachedPlayArea.HasFence)
			{
				return 0f;
			}
			return cachedPlayArea.FarthestWallDistance;
		}

		private Vector3 ResolveFallbackRecoveryPoint()
		{
			Vector3 vector = ((CampaignVanHub.Active != null) ? (CampaignVanHub.Active.transform.position + CampaignVanHub.Active.transform.right * 3f) : ((sourceDirector != null) ? (sourceDirector.transform.position + Vector3.right * Mathf.Min(sourceDirector.DomeRadius + 4f, 75f)) : (Vector3.up * 2f)));
			if (TerrainSandService.TryGetTerrainHeight(vector, out var height))
			{
				vector.y = height + 1f;
			}
			return vector;
		}

		protected override void __initializeVariables()
		{
			if (networkFindId == null)
			{
				throw new Exception("BuriedFindItem.networkFindId cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkFindId.Initialize(this);
			__nameNetworkVariable(networkFindId, "networkFindId");
			NetworkVariableFields.Add(networkFindId);
			if (networkFindType == null)
			{
				throw new Exception("BuriedFindItem.networkFindType cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkFindType.Initialize(this);
			__nameNetworkVariable(networkFindType, "networkFindType");
			NetworkVariableFields.Add(networkFindType);
			if (networkVariantStage == null)
			{
				throw new Exception("BuriedFindItem.networkVariantStage cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkVariantStage.Initialize(this);
			__nameNetworkVariable(networkVariantStage, "networkVariantStage");
			NetworkVariableFields.Add(networkVariantStage);
			if (networkInventoryStowed == null)
			{
				throw new Exception("BuriedFindItem.networkInventoryStowed cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkInventoryStowed.Initialize(this);
			__nameNetworkVariable(networkInventoryStowed, "networkInventoryStowed");
			NetworkVariableFields.Add(networkInventoryStowed);
			if (networkBuriedAnchored == null)
			{
				throw new Exception("BuriedFindItem.networkBuriedAnchored cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkBuriedAnchored.Initialize(this);
			__nameNetworkVariable(networkBuriedAnchored, "networkBuriedAnchored");
			NetworkVariableFields.Add(networkBuriedAnchored);
			if (competitiveSourceSlot == null)
			{
				throw new Exception("BuriedFindItem.competitiveSourceSlot cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			competitiveSourceSlot.Initialize(this);
			__nameNetworkVariable(competitiveSourceSlot, "competitiveSourceSlot");
			NetworkVariableFields.Add(competitiveSourceSlot);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(3439667069u, __rpc_handler_3439667069, "PlayBuriedRevealPresentationClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_3439667069(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((BuriedFindItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((BuriedFindItem)target).PlayBuriedRevealPresentationClientRpc();
				((BuriedFindItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "BuriedFindItem";
		}
	}
}
