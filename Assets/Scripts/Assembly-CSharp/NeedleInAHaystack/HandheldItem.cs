using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(100)]
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(Rigidbody))]
	public abstract class HandheldItem : NetworkBehaviour
	{
		internal struct ReplicatedItemState : INetworkSerializable, IEquatable<ReplicatedItemState>
		{
			public HandheldItemMode Mode;

			public ulong HolderClientId;

			public HandSide HoldingHand;

			public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
			{
				serializer.SerializeValue(ref Mode, default(FastBufferWriter.ForEnums));
				serializer.SerializeValue(ref HolderClientId, default(FastBufferWriter.ForPrimitives));
				serializer.SerializeValue(ref HoldingHand, default(FastBufferWriter.ForEnums));
			}

			public bool Equals(ReplicatedItemState other)
			{
				if (Mode == other.Mode && HolderClientId == other.HolderClientId)
				{
					return HoldingHand == other.HoldingHand;
				}
				return false;
			}

			public override bool Equals(object obj)
			{
				if (obj is ReplicatedItemState other)
				{
					return Equals(other);
				}
				return false;
			}

			public override int GetHashCode()
			{
				return ((((int)Mode * 397) ^ HolderClientId.GetHashCode()) * 397) ^ (int)HoldingHand;
			}
		}

		private sealed class OwnerShadowRendererBinding
		{
			public Renderer Source;

			public Renderer Proxy;

			public MeshFilter SourceMeshFilter;

			public MeshFilter ProxyMeshFilter;

			public SkinnedMeshRenderer SourceSkinnedRenderer;

			public SkinnedMeshRenderer ProxySkinnedRenderer;
		}

		private bool consumptionAnticipated;

		private uint consumptionSequence;

		private float consumptionStarted;

		internal const double ConveyorRideRenderDelay = 0.12;

		internal const double ConveyorRideHeartbeat = 5.0;

		internal const double ConveyorRideMaximumExtrapolation = 7.5;

		private readonly NetworkVariable<ConveyorRideState> conveyorRide = new NetworkVariable<ConveyorRideState>();

		private const int RideHistoryLength = 8;

		private readonly ConveyorRideState[] rideHistory = new ConveyorRideState[8];

		private int rideHistoryCount;

		private bool conveyorRideReplicaActive;

		private NetworkTransform conveyorRideTransform;

		private const float RideGuardProbeSeconds = 0.08f;

		private const double RideSpeculationSeconds = 0.3;

		private static readonly RaycastHit[] RideGuardHits = new RaycastHit[16];

		private static readonly Dictionary<Collider, HayInventoryWorldItem> RideGuardDecks = new Dictionary<Collider, HayInventoryWorldItem>();

		private double rideGuardStateTime = double.NaN;

		private double rideGuardSafeUntil;

		private float rideGuardNextProbe;

		private double rideAppliedStillTime = double.NaN;

		private bool worldReleaseBlending;

		private float worldReleaseBlendStarted;

		private Vector3 worldReleasePositionOffset;

		private Quaternion worldReleaseRotationOffset;

		private bool dropAnticipated;

		private bool dropAccepted;

		private uint dropAnticipationSequence;

		private float dropAnticipatedAt;

		private float dropAcceptedAt;

		private LODGroup[] movingLodGroups;

		private LOD[][] restingLods;

		private LOD[][] movingLods;

		private Vector3 lastVisibilityPosition;

		private Quaternion lastVisibilityRotation;

		private float movingVisibilityUntil;

		private bool movingVisibilityApplied;

		private bool pickupAnticipated;

		private uint pickupAnticipationSequence;

		private float pickupAnticipatedAt;

		private ReplicatedItemState anticipatedPickupState;

		private HandheldItemController anticipatingHolder;

		private bool inventoryPickupAnticipated;

		private readonly Dictionary<Renderer, bool> pickupHiddenRenderers = new Dictionary<Renderer, bool>();

		private const float PickupAnticipationTimeout = 5f;

		private const ulong NoHolderClientId = ulong.MaxValue;

		private static readonly HashSet<HandheldItem> ActiveItems = new HashSet<HandheldItem>();

		private static readonly HashSet<HandheldItem> HeldCandidateItems = new HashSet<HandheldItem>();

		private bool activeItemRegistered;

		private bool heldCandidateRegistered;

		[Header("Handheld item")]
		[SerializeField]
		private string displayName = "Handheld item";

		[SerializeField]
		private Rigidbody body;

		[SerializeField]
		private Collider pickupCollider;

		[Tooltip("Render-only hierarchy moved to a latency-free owner view pose while held.")]
		[SerializeField]
		private Transform visualRoot;

		[SerializeField]
		private HandSide pickupHand = HandSide.Right;

		[Tooltip("Hold-to-carry items use the opposite hand for their primary action.")]
		[SerializeField]
		private HandSide primaryUseHand;

		[Tooltip("Reserve both player hands while this item is held. The pickup hand still controls dropping.")]
		[SerializeField]
		private bool occupiesBothHands;

		[Header("Held pose (camera local)")]
		[SerializeField]
		private Vector3 heldViewOffset = new Vector3(0.43f, -0.36f, 0.78f);

		[SerializeField]
		private Vector3 heldViewEuler = new Vector3(8f, -18f, -4f);

		[SerializeField]
		private Vector3 gripLocalOffset = new Vector3(-0.16f, -0.07f, 0.02f);

		[Tooltip("Grip used by the hand opposite Pickup Hand when Occupies Both Hands is enabled.")]
		[SerializeField]
		private Vector3 secondaryGripLocalOffset = new Vector3(0.16f, -0.07f, 0.02f);

		[SerializeField]
		private Vector3 pickupLocalOffset = Vector3.zero;

		private readonly NetworkVariable<ReplicatedItemState> replicatedState = new NetworkVariable<ReplicatedItemState>(new ReplicatedItemState
		{
			Mode = HandheldItemMode.World,
			HolderClientId = ulong.MaxValue,
			HoldingHand = HandSide.Right
		});

		private Collider[] itemColliders = Array.Empty<Collider>();

		private Vector3 resetPosition;

		private Quaternion resetRotation;

		private Vector3 visualLocalPosition;

		private Quaternion visualLocalRotation;

		private Vector3 visualLocalScale;

		private Transform visualOriginalParent;

		private float ownerHeldVisualScale = 1f;

		private float observerHeldVisualScale = 1f;

		private Vector3 ownerHeldItemOffsetPosition;

		private Vector3 ownerHeldItemOffsetEuler;

		private Vector3 observerHeldItemOffsetPosition;

		private Vector3 observerHeldItemOffsetEuler;

		private float ownerHeldItemOffsetScale = 1f;

		private float observerHeldItemOffsetScale = 1f;

		private Vector3 observerHeldOffset;

		private Vector3 observerHeldEuler;

		private Vector3 observerGripLocalOffset;

		private Vector3 observerSecondaryGripLocalOffset;

		private bool hasObserverHeldPose;

		private Vector3 heldVisualAspectScale = Vector3.one;

		private bool heldVisualScaleIsWorldSpace;

		private readonly Dictionary<Transform, int> ownerVisualOriginalLayers = new Dictionary<Transform, int>();

		private readonly Dictionary<Renderer, ShadowCastingMode> ownerVisualOriginalShadowModes = new Dictionary<Renderer, ShadowCastingMode>();

		private GameObject ownerShadowProxyRoot;

		private Transform ownerShadowProxyVisual;

		private Transform ownerShadowSourceVisual;

		private Transform[] ownerShadowSourceTransforms = Array.Empty<Transform>();

		private Transform[] ownerShadowProxyTransforms = Array.Empty<Transform>();

		private readonly List<OwnerShadowRendererBinding> ownerShadowRendererBindings = new List<OwnerShadowRendererBinding>();

		private readonly List<Material> ownerShadowMaterialBuffer = new List<Material>();

		private MaterialPropertyBlock ownerShadowPropertyBlock;

		private bool resetPoseCaptured;

		private bool ownerVisualOverridden;

		private PlayerVitals heldElectricalVictim;

		private const float EquipSettleSeconds = 0.12f;

		private float equipSettleStartedAt = float.NegativeInfinity;

		private float nextWorldBoundsCheck;

		private static readonly RaycastHit[] DropObstructionHits = new RaycastHit[16];

		private Collider dropSeparationIgnoredCapsule;

		private static readonly List<PhysicsPlayerController> initialSeparationPlayers = new List<PhysicsPlayerController>(6);

		private static int initialSeparationPlayerFrame = -1;

		private readonly List<Collider> initialSeparationCapsules = new List<Collider>(2);

		private bool separationWasWorld;

		private float initialSeparationUntil = float.NegativeInfinity;

		private HandheldItemController cachedHolder;

		private ulong cachedHolderClientId = ulong.MaxValue;

		internal bool IsOwnerConsumptionAnticipated
		{
			get
			{
				if (consumptionAnticipated)
				{
					return !base.IsServer;
				}
				return false;
			}
		}

		internal ConveyorRideState PublishedConveyorRide => conveyorRide.Value;

		internal bool ConveyorRideReplicaActive => conveyorRideReplicaActive;

		internal bool ConveyorRideVariablePending => conveyorRide.IsDirty();

		internal bool IsOwnerDropAnticipated
		{
			get
			{
				if (dropAnticipated)
				{
					return !base.IsServer;
				}
				return false;
			}
		}

		internal bool IsOwnerPickupAnticipated
		{
			get
			{
				if (pickupAnticipated)
				{
					return !base.IsServer;
				}
				return false;
			}
		}

		private bool InventoryPickupPending
		{
			get
			{
				if (inventoryPickupAnticipated && pickupAnticipated)
				{
					return Time.unscaledTime - pickupAnticipatedAt <= 5f;
				}
				return false;
			}
		}

		private ReplicatedItemState PresentedItemState
		{
			get
			{
				if ((dropAnticipated || consumptionAnticipated) && !base.IsServer)
				{
					return new ReplicatedItemState
					{
						Mode = HandheldItemMode.World,
						HolderClientId = ulong.MaxValue,
						HoldingHand = pickupHand
					};
				}
				if (!pickupAnticipated || inventoryPickupAnticipated || base.IsServer)
				{
					return replicatedState.Value;
				}
				return anticipatedPickupState;
			}
		}

		public virtual string DisplayName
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

		public Rigidbody Body => body;

		public Collider PickupCollider => pickupCollider;

		public Transform VisualRoot => visualRoot;

		public HandSide PickupHand => pickupHand;

		public HandSide PrimaryUseHand => primaryUseHand;

		public bool OccupiesBothHands => occupiesBothHands;

		public HandheldItemMode Mode => PresentedItemState.Mode;

		public virtual bool IsAvailableAsHandheld => true;

		public bool IsWorldPickup
		{
			get
			{
				if (!IsOwnerConsumptionAnticipated && !InventoryPickupPending && IsAvailableAsHandheld)
				{
					return Mode == HandheldItemMode.World;
				}
				return false;
			}
		}

		public bool IsHeld => Mode == HandheldItemMode.Held;

		public bool IsDeployed => Mode == HandheldItemMode.Deployed;

		public ulong HolderClientId
		{
			get
			{
				if (!IsHeld)
				{
					return ulong.MaxValue;
				}
				return PresentedItemState.HolderClientId;
			}
		}

		public HandSide HoldingHand => PresentedItemState.HoldingHand;

		public Vector3 PickupWorldPoint => base.transform.TransformPoint(pickupLocalOffset);

		public virtual bool IsDropLockedForOwner => false;

		public virtual bool UsesHoldToCarryInput => false;

		public virtual bool UsesChargedThrowInput => false;

		public virtual bool AllowsWorldInteract => IsDeployed;

		public virtual bool RepeatsPrimaryUseWhileHeld => false;

		protected virtual bool HeldPoseMirroredForLeftHand
		{
			get
			{
				if (!occupiesBothHands)
				{
					return (IsHeld ? HoldingHand : pickupHand) == HandSide.Left;
				}
				return false;
			}
		}

		internal uint AnticipateConsumptionOwner(HandheldItemController holder)
		{
			if (base.IsServer || !base.IsSpawned || holder == null || !holder.IsOwner || !IsHeldBy(holder.OwnerClientId, HoldingHand) || consumptionAnticipated)
			{
				return 0u;
			}
			consumptionAnticipated = true;
			consumptionStarted = Time.unscaledTime;
			if (++consumptionSequence == 0)
			{
				consumptionSequence++;
			}
			Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (!pickupHiddenRenderers.ContainsKey(renderer))
				{
					pickupHiddenRenderers.Add(renderer, renderer.forceRenderingOff);
				}
				renderer.forceRenderingOff = true;
			}
			return consumptionSequence;
		}

		internal void ResolveConsumptionOwner(uint sequence, bool accepted)
		{
			if (consumptionAnticipated && sequence == consumptionSequence && !accepted)
			{
				CancelConsumptionAnticipation();
			}
		}

		private void CancelConsumptionAnticipation()
		{
			consumptionAnticipated = false;
			if (!pickupAnticipated || !inventoryPickupAnticipated)
			{
				RestorePickupVisibility();
			}
			RefreshOwnerPresentationNow();
		}

		private void TickConsumptionAnticipation()
		{
			if (!consumptionAnticipated)
			{
				return;
			}
			if (!base.IsSpawned || Time.unscaledTime - consumptionStarted > 5f)
			{
				CancelConsumptionAnticipation();
				return;
			}
			foreach (KeyValuePair<Renderer, bool> pickupHiddenRenderer in pickupHiddenRenderers)
			{
				if (pickupHiddenRenderer.Key != null)
				{
					pickupHiddenRenderer.Key.forceRenderingOff = true;
				}
			}
		}

		internal void PublishConveyorRideServer(in ConveyorRideState state)
		{
			if (base.IsServer && base.IsSpawned)
			{
				if (state.Riding && conveyorRide.Value.Riding && !conveyorRide.IsDirty() && ConveyorRideRelay.TryQueueServer(this, in state))
				{
					conveyorRide.Value = state;
					conveyorRide.ResetDirty();
				}
				else
				{
					conveyorRide.Value = state;
				}
			}
		}

		private void HookConveyorRide()
		{
			NetworkVariable<ConveyorRideState> networkVariable = conveyorRide;
			networkVariable.OnValueChanged = (NetworkVariable<ConveyorRideState>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<ConveyorRideState>.OnValueChangedDelegate(HandleConveyorRideChanged));
			if (!base.IsServer)
			{
				ConveyorRideRelay.EnsureClientHandler(base.NetworkManager);
			}
		}

		private void UnhookConveyorRide()
		{
			NetworkVariable<ConveyorRideState> networkVariable = conveyorRide;
			networkVariable.OnValueChanged = (NetworkVariable<ConveyorRideState>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<ConveyorRideState>.OnValueChangedDelegate(HandleConveyorRideChanged));
			EndConveyorRideReplica();
		}

		private void HandleConveyorRideChanged(ConveyorRideState previous, ConveyorRideState current)
		{
			if (current.Riding && !base.IsServer)
			{
				PushRideHistory(in current);
			}
		}

		internal bool ReceiveConveyorRideClient(in ConveyorRideState state)
		{
			if (base.IsServer || !base.IsSpawned)
			{
				return false;
			}
			ConveyorRideState value = conveyorRide.Value;
			if (!value.Riding || state.Time <= value.Time)
			{
				return false;
			}
			if (rideHistoryCount > 0 && state.Time <= rideHistory[rideHistoryCount - 1].Time)
			{
				return false;
			}
			PushRideHistory(in state);
			return true;
		}

		private void PushRideHistory(in ConveyorRideState state)
		{
			if (rideHistoryCount == 8)
			{
				Array.Copy(rideHistory, 1, rideHistory, 0, 7);
				rideHistoryCount--;
			}
			int num = rideHistoryCount;
			while (num > 0 && rideHistory[num - 1].Time > state.Time)
			{
				rideHistory[num] = rideHistory[num - 1];
				num--;
			}
			rideHistory[num] = state;
			rideHistoryCount++;
		}

		private bool TryRideStateAt(double render, out ConveyorRideState state)
		{
			state = default;
			if (rideHistoryCount == 0)
			{
				return false;
			}
			state = rideHistory[0];
			for (int num = rideHistoryCount - 1; num >= 0; num--)
			{
				if (rideHistory[num].Time <= render)
				{
					state = rideHistory[num];
					break;
				}
			}
			return true;
		}

		private void TickConveyorRideReplica()
		{
			if (!base.IsSpawned || base.IsServer || base.NetworkManager == null)
			{
				return;
			}
			ConveyorRideState value = conveyorRide.Value;
			if (!value.Riding && !conveyorRideReplicaActive)
			{
				return;
			}
			double num = PlaybackClock.Now(base.NetworkManager) - 0.12;
			if (!value.Riding)
			{
				if (num >= value.Time || !TryRideStateAt(num, out var state))
				{
					EndConveyorRideReplica();
				}
				else
				{
					ApplyConveyorRidePose(in state, num, value.Time);
				}
				return;
			}
			if (!conveyorRideReplicaActive)
			{
				if (conveyorRideTransform == null)
				{
					TryGetComponent<NetworkTransform>(out conveyorRideTransform);
				}
				if (conveyorRideTransform != null)
				{
					conveyorRideTransform.enabled = false;
				}
				conveyorRideReplicaActive = true;
			}
			if (!TryRideStateAt(num, out var state2))
			{
				state2 = value;
			}
			ApplyConveyorRidePose(in state2, num);
		}

		private bool RideHasDeckBelow(Vector3 position)
		{
			int num = Physics.RaycastNonAlloc(position + Vector3.up * 0.4f, Vector3.down, RideGuardHits, 1.1f, -1, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num; i++)
			{
				Collider collider = RideGuardHits[i].collider;
				if (collider == null || collider.transform.IsChildOf(base.transform))
				{
					continue;
				}
				if (!RideGuardDecks.TryGetValue(collider, out var value))
				{
					if (RideGuardDecks.Count > 4096)
					{
						RideGuardDecks.Clear();
					}
					value = (RideGuardDecks[collider] = collider.GetComponentInParent<HayInventoryWorldItem>());
				}
				if (value != null && value != this && value.ToolActive)
				{
					return true;
				}
			}
			return false;
		}

		internal static double ConveyorRideShownTime(double render, double confirmed, double safeUntil, double speculation)
		{
			if (render <= confirmed)
			{
				return render;
			}
			return Math.Min(Math.Min(render, confirmed + speculation), Math.Max(safeUntil, confirmed));
		}

		private void ApplyConveyorRidePose(in ConveyorRideState state, double render, double confirmedAtLeast = double.NegativeInfinity)
		{
			if (!state.Time.Equals(rideGuardStateTime))
			{
				rideGuardStateTime = state.Time;
				rideGuardSafeUntil = state.Time;
				rideGuardNextProbe = 0f;
			}
			double time = render;
			if (state.IsMoving)
			{
				rideAppliedStillTime = double.NaN;
				bool clientHasClock = ConveyorRideRelay.ClientHasClock;
				double num = Math.Max(Math.Max(state.Time, confirmedAtLeast), ConveyorRideRelay.ClientConfirmedTime);
				double num2 = (clientHasClock ? 0.3 : 7.5);
				if (num > rideGuardSafeUntil)
				{
					rideGuardSafeUntil = num;
				}
				if (render > rideGuardSafeUntil)
				{
					double val = num + num2;
					double num3 = Math.Min(render, val);
					if (num3 > rideGuardSafeUntil && Time.unscaledTime >= rideGuardNextProbe)
					{
						rideGuardNextProbe = Time.unscaledTime + 0.08f;
						double time2 = Math.Min(num3 + 0.07999999821186066, val);
						if (RideHasDeckBelow(state.PositionAt(time2, 7.5)))
						{
							rideGuardSafeUntil = time2;
						}
					}
				}
				time = ConveyorRideShownTime(render, num, rideGuardSafeUntil, num2);
			}
			else
			{
				if (state.Time.Equals(rideAppliedStillTime))
				{
					return;
				}
				rideAppliedStillTime = state.Time;
			}
			Vector3 position = state.PositionAt(time, 7.5);
			Quaternion rotation = state.RotationAt(time, 7.5);
			if (body != null && body.isKinematic)
			{
				body.position = position;
				body.rotation = rotation;
			}
			base.transform.SetPositionAndRotation(position, rotation);
		}

		private void EndConveyorRideReplica()
		{
			rideHistoryCount = 0;
			rideAppliedStillTime = double.NaN;
			rideGuardStateTime = double.NaN;
			if (conveyorRideReplicaActive)
			{
				conveyorRideReplicaActive = false;
				if (conveyorRideTransform != null)
				{
					conveyorRideTransform.enabled = true;
				}
			}
		}

		internal GameObject CreateWorldReleasePresentation(Pose pose)
		{
			if (visualRoot == null)
			{
				return null;
			}
			GameObject gameObject = new GameObject("Predicted world release");
			gameObject.SetActive(value: false);
			gameObject.transform.SetPositionAndRotation(pose.position, pose.rotation);
			gameObject.transform.localScale = base.transform.lossyScale;
			Transform transform = (resetPoseCaptured ? visualOriginalParent : visualRoot.parent);
			Transform transform2 = gameObject.transform;
			if (transform != null && transform != base.transform)
			{
				transform2 = new GameObject("Authored visual parent").transform;
				transform2.SetParent(gameObject.transform, worldPositionStays: false);
				transform2.localPosition = base.transform.InverseTransformPoint(transform.position);
				transform2.localRotation = Quaternion.Inverse(base.transform.rotation) * transform.rotation;
				Vector3 lossyScale = transform.lossyScale;
				Vector3 lossyScale2 = base.transform.lossyScale;
				transform2.localScale = new Vector3(lossyScale.x / lossyScale2.x, lossyScale.y / lossyScale2.y, lossyScale.z / lossyScale2.z);
			}
			GameObject obj = UnityEngine.Object.Instantiate(visualRoot.gameObject, transform2, worldPositionStays: false);
			obj.transform.localPosition = (resetPoseCaptured ? visualLocalPosition : visualRoot.localPosition);
			obj.transform.localRotation = (resetPoseCaptured ? visualLocalRotation : visualRoot.localRotation);
			obj.transform.localScale = (resetPoseCaptured ? visualLocalScale : visualRoot.localScale);
			obj.SetActive(value: true);
			return gameObject;
		}

		internal void BeginWorldReleaseVisualHandoff(Pose previewPose)
		{
			if (base.IsServer || IsHeld || visualRoot == null || !resetPoseCaptured || visualRoot == base.transform)
			{
				return;
			}
			if (itemColliders != null)
			{
				Collider[] array = itemColliders;
				foreach (Collider collider in array)
				{
					if (collider != null && collider.enabled && collider.transform.IsChildOf(visualRoot))
					{
						return;
					}
				}
			}
			RestoreVisualLocalPose();
			worldReleaseRotationOffset = previewPose.rotation * Quaternion.Inverse(base.transform.rotation);
			Vector3 vector = previewPose.position + worldReleaseRotationOffset * (visualRoot.position - base.transform.position);
			worldReleasePositionOffset = vector - visualRoot.position;
			worldReleaseBlendStarted = Time.unscaledTime;
			worldReleaseBlending = true;
			TickWorldReleaseVisualHandoff(worldReleaseBlendStarted);
		}

		private void TickWorldReleaseVisualHandoff(float now)
		{
			if (!worldReleaseBlending)
			{
				return;
			}
			if (IsHeld || base.IsServer || visualRoot == null)
			{
				worldReleaseBlending = false;
				return;
			}
			RestoreVisualLocalPose();
			float num = 1f - Mathf.SmoothStep(0f, 1f, (now - worldReleaseBlendStarted) / 0.12f);
			if (num <= 0f)
			{
				worldReleaseBlending = false;
				return;
			}
			visualRoot.position += worldReleasePositionOffset * num;
			visualRoot.rotation = Quaternion.Slerp(Quaternion.identity, worldReleaseRotationOffset, num) * visualRoot.rotation;
		}

		internal void AnticipateDropOwner(HandheldItemController holder, HandSide hand, uint sequence)
		{
			if (!base.IsServer && base.IsSpawned && !(holder == null) && holder.IsOwner && IsHeldBy(holder.OwnerClientId, hand))
			{
				dropAnticipated = true;
				dropAccepted = false;
				dropAnticipationSequence = sequence;
				dropAnticipatedAt = Time.unscaledTime;
			}
		}

		internal void ResolveDropAnticipationOwner(uint sequence, bool accepted)
		{
			if (dropAnticipated && sequence == dropAnticipationSequence)
			{
				if (!accepted)
				{
					CancelDropAnticipation();
					return;
				}
				dropAccepted = true;
				dropAcceptedAt = Time.unscaledTime;
			}
		}

		private void TickDropAnticipation()
		{
			if (dropAnticipated)
			{
				if (!base.IsSpawned || Time.unscaledTime - dropAnticipatedAt > 5f)
				{
					CancelDropAnticipation();
				}
				else if (dropAccepted && replicatedState.Value.Mode == HandheldItemMode.World && Time.unscaledTime - dropAcceptedAt >= 0.05f)
				{
					CancelDropAnticipation();
				}
			}
		}

		private void CancelDropAnticipation()
		{
			if (dropAnticipated)
			{
				dropAnticipated = false;
				dropAccepted = false;
			}
		}

		private void TickMovingItemVisibility()
		{
			if (movingLodGroups == null)
			{
				movingLodGroups = GetComponentsInChildren<LODGroup>(includeInactive: true);
				restingLods = new LOD[movingLodGroups.Length][];
				movingLods = new LOD[movingLodGroups.Length][];
				for (int i = 0; i < movingLodGroups.Length; i++)
				{
					restingLods[i] = movingLodGroups[i].GetLODs();
					movingLods[i] = (LOD[])restingLods[i].Clone();
					if (movingLods[i].Length != 0)
					{
						movingLods[i][movingLods[i].Length - 1].screenRelativeTransitionHeight = 0f;
					}
				}
				lastVisibilityPosition = base.transform.position;
				lastVisibilityRotation = base.transform.rotation;
			}
			if (movingLodGroups.Length == 0)
			{
				return;
			}
			bool num = (base.transform.position - lastVisibilityPosition).sqrMagnitude > 1E-06f || Quaternion.Angle(base.transform.rotation, lastVisibilityRotation) > 0.05f || (body != null && !body.isKinematic && !body.IsSleeping());
			lastVisibilityPosition = base.transform.position;
			lastVisibilityRotation = base.transform.rotation;
			if (num)
			{
				movingVisibilityUntil = Time.unscaledTime + 1f;
			}
			bool flag = IsWorldPickup && Time.unscaledTime < movingVisibilityUntil;
			if (flag == movingVisibilityApplied)
			{
				return;
			}
			movingVisibilityApplied = flag;
			for (int j = 0; j < movingLodGroups.Length; j++)
			{
				if (movingLodGroups[j] != null)
				{
					movingLodGroups[j].SetLODs(flag ? movingLods[j] : restingLods[j]);
				}
			}
		}

		internal void ClearStalePickupAnticipation()
		{
			if (pickupAnticipated && Time.unscaledTime - pickupAnticipatedAt > 5f)
			{
				CancelPickupAnticipation();
			}
			else if (!pickupAnticipated && inventoryPickupAnticipated)
			{
				RestorePickupVisibility();
			}
		}

		internal void AnticipatePickupOwner(HandheldItemController holder, HandSide hand, uint sequence)
		{
			if (base.IsServer || !base.IsSpawned || !IsWorldPickup || holder == null || !holder.IsOwner)
			{
				return;
			}
			anticipatingHolder = holder;
			pickupAnticipationSequence = sequence;
			pickupAnticipatedAt = Time.unscaledTime;
			anticipatedPickupState = new ReplicatedItemState
			{
				Mode = HandheldItemMode.Held,
				HolderClientId = holder.OwnerClientId,
				HoldingHand = hand
			};
			pickupAnticipated = true;
			RefreshHeldCandidate();
			EnsureReferences();
			inventoryPickupAnticipated = HaystackDirector.PickupNeedsInventorySlot(this);
			if (inventoryPickupAnticipated)
			{
				Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: true);
				foreach (Renderer renderer in componentsInChildren)
				{
					if (!pickupHiddenRenderers.ContainsKey(renderer))
					{
						pickupHiddenRenderers.Add(renderer, renderer.forceRenderingOff);
					}
					renderer.forceRenderingOff = true;
				}
			}
			else
			{
				BeginEquipSettle();
				ApplyReplicatedState(anticipatedPickupState);
				UpdateOwnerVisualPose();
				UpdateHeldVisualScale();
			}
		}

		internal void ContinueOwnerPickupPresentation(float inputTime)
		{
			if (!base.IsServer)
			{
				equipSettleStartedAt = inputTime;
			}
		}

		internal void RejectPickupAnticipation(uint sequence)
		{
			if (pickupAnticipated && sequence == pickupAnticipationSequence)
			{
				CancelPickupAnticipation();
			}
		}

		internal void CancelPickupAnticipation()
		{
			if (pickupAnticipated)
			{
				pickupAnticipated = false;
				RefreshHeldCandidate();
				RestorePickupVisibility();
				ApplyReplicatedState(replicatedState.Value);
				UpdateOwnerVisualPose();
				UpdateHeldVisualScale();
			}
		}

		private void RestorePickupVisibility()
		{
			inventoryPickupAnticipated = false;
			if (consumptionAnticipated)
			{
				return;
			}
			foreach (KeyValuePair<Renderer, bool> pickupHiddenRenderer in pickupHiddenRenderers)
			{
				if (pickupHiddenRenderer.Key != null)
				{
					pickupHiddenRenderer.Key.forceRenderingOff = pickupHiddenRenderer.Value;
				}
			}
			pickupHiddenRenderers.Clear();
			inventoryPickupAnticipated = false;
		}

		private void TickPickupAnticipation()
		{
			if (!pickupAnticipated)
			{
				return;
			}
			if (inventoryPickupAnticipated && !IsAvailableAsHandheld)
			{
				CancelPickupAnticipation();
				return;
			}
			PhysicsPlayerController physicsPlayerController = ((anticipatingHolder != null) ? anticipatingHolder.GetComponent<PhysicsPlayerController>() : null);
			if (physicsPlayerController == null || physicsPlayerController.IsCollapsed || !anticipatingHolder.IsSpawned || Time.unscaledTime - pickupAnticipatedAt > 5f)
			{
				CancelPickupAnticipation();
			}
		}

		protected bool TryResolveHeldThrowPosition(HandheldItemController holder, out Vector3 position, out bool canThrow)
		{
			position = base.transform.position;
			canThrow = false;
			PhysicsPlayerController player = ((holder != null) ? holder.GetComponent<PhysicsPlayerController>() : null);
			if (player == null)
			{
				return false;
			}
			Bounds bounds = new Bounds(base.transform.position, Vector3.one * 0.1f);
			bool flag = false;
			Collider[] array = itemColliders;
			foreach (Collider collider in array)
			{
				if (collider == null || collider.isTrigger)
				{
					continue;
				}
				Bounds bounds2;
				if (collider is BoxCollider boxCollider)
				{
					bounds2 = new Bounds(boxCollider.center, boxCollider.size);
				}
				else if (collider is SphereCollider sphereCollider)
				{
					bounds2 = new Bounds(sphereCollider.center, Vector3.one * sphereCollider.radius * 2f);
				}
				else if (collider is CapsuleCollider capsuleCollider)
				{
					Vector3 size = Vector3.one * capsuleCollider.radius * 2f;
					size[capsuleCollider.direction] = Mathf.Max(capsuleCollider.height, size[capsuleCollider.direction]);
					bounds2 = new Bounds(capsuleCollider.center, size);
				}
				else
				{
					if (!(collider is MeshCollider meshCollider) || !(meshCollider.sharedMesh != null))
					{
						continue;
					}
					bounds2 = meshCollider.sharedMesh.bounds;
				}
				for (int j = 0; j < 8; j++)
				{
					Vector3 vector = collider.transform.TransformPoint(bounds2.center + Vector3.Scale(bounds2.extents, new Vector3(((j & 1) != 0) ? 1 : (-1), ((j & 2) != 0) ? 1 : (-1), ((j & 4) != 0) ? 1 : (-1))));
					if (!flag)
					{
						bounds = new Bounds(vector, Vector3.zero);
						flag = true;
					}
					else
					{
						bounds.Encapsulate(vector);
					}
				}
			}
			Vector3 offset = bounds.center - base.transform.position;
			Vector3 extents = Vector3.Max(bounds.extents, Vector3.one * 0.05f);
			if (Clear(position))
			{
				canThrow = true;
				return true;
			}
			Vector3 vector2 = Vector3.ProjectOnPlane(player.ServerViewRotation * Vector3.forward, Vector3.up).normalized;
			if (vector2.sqrMagnitude < 0.01f)
			{
				vector2 = Vector3.forward;
			}
			for (int k = 0; k < 5; k++)
			{
				for (int l = 0; l < 8; l++)
				{
					Vector3 vector3 = player.transform.position + Quaternion.Euler(0f, l * 45, 0f) * vector2 * (0.6f + 0.5f * (float)k);
					float num = float.NegativeInfinity;
					RaycastHit[] array2 = Physics.RaycastAll(vector3 + Vector3.up * 1.5f, Vector3.down, 3f, -1, QueryTriggerInteraction.Ignore);
					for (int i = 0; i < array2.Length; i++)
					{
						RaycastHit raycastHit = array2[i];
						if (!Ignore(raycastHit.collider) && raycastHit.normal.y > 0.65f)
						{
							num = Mathf.Max(num, raycastHit.point.y);
						}
					}
					if (!float.IsNegativeInfinity(num))
					{
						vector3.y = num + extents.y - offset.y + 0.08f;
						if (Clear(vector3))
						{
							position = vector3;
							return true;
						}
					}
				}
			}
			Vector3 vector4 = Vector3.ProjectOnPlane(player.ServerViewRotation * Vector3.forward, Vector3.up);
			vector4 = ((vector4.sqrMagnitude < 0.01f) ? Vector3.forward : vector4.normalized);
			position = player.transform.position + vector4 * 0.45f + Vector3.up * (extents.y - offset.y + 0.35f);
			return true;
			bool Clear(Vector3 root)
			{
				Collider[] array3 = Physics.OverlapBox(root + offset, extents, Quaternion.identity, -1, QueryTriggerInteraction.Ignore);
				foreach (Collider shape in array3)
				{
					if (!Ignore(shape))
					{
						return false;
					}
				}
				Vector3 vector5 = root + offset - player.ServerEyePosition;
				float radius = Mathf.Min(extents.x, extents.y, extents.z);
				RaycastHit[] array4 = Physics.SphereCastAll(player.ServerEyePosition, radius, vector5.normalized, vector5.magnitude, -1, QueryTriggerInteraction.Ignore);
				foreach (RaycastHit raycastHit2 in array4)
				{
					if (!Ignore(raycastHit2.collider))
					{
						return false;
					}
				}
				return true;
			}
			bool Ignore(Collider shape)
			{
				if (!(shape == null) && !shape.transform.IsChildOf(base.transform))
				{
					return shape.transform.IsChildOf(holder.transform);
				}
				return true;
			}
		}

		protected virtual void Reset()
		{
			body = GetComponent<Rigidbody>();
			pickupCollider = GetComponent<Collider>();
			visualRoot = ((base.transform.childCount > 0) ? base.transform.GetChild(0) : null);
		}

		protected virtual void Awake()
		{
			observerGripLocalOffset = gripLocalOffset;
			observerSecondaryGripLocalOffset = secondaryGripLocalOffset;
			EnsureReferences();
			CaptureResetPose();
		}

		protected virtual void OnEnable()
		{
			ActiveItems.Add(this);
			activeItemRegistered = true;
			StormPhysicsRegistry.Register(body);
			ClearStalePickupAnticipation();
			RefreshHeldCandidate();
		}

		protected virtual void OnDisable()
		{
			if (base.IsServer)
			{
				CancelHeldElectricalExposureServer();
			}
			if (dropSeparationIgnoredCapsule != null)
			{
				SetHolderCollisionIgnored(dropSeparationIgnoredCapsule, ignored: false);
				dropSeparationIgnoredCapsule = null;
			}
			ActiveItems.Remove(this);
			activeItemRegistered = false;
			RefreshHeldCandidate();
			StormPhysicsRegistry.Unregister(body);
			RestoreVisualLocalPose();
		}

		protected virtual void OnValidate()
		{
			EnsureReferences();
			if (primaryUseHand == pickupHand)
			{
				primaryUseHand = ((pickupHand == HandSide.Left) ? HandSide.Right : HandSide.Left);
			}
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			if (TryGetComponent<NetworkTransform>(out var component) && !component.SwitchTransformSpaceWhenParented)
			{
				component.UseUnreliableDeltas = true;
			}
			NetworkVariable<ReplicatedItemState> networkVariable = replicatedState;
			networkVariable.OnValueChanged = (NetworkVariable<ReplicatedItemState>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<ReplicatedItemState>.OnValueChangedDelegate(HandleReplicatedStateChanged));
			HookConveyorRide();
			if (replicatedState.Value.Mode == HandheldItemMode.Held)
			{
				BeginEquipSettle();
			}
			ApplyReplicatedState(replicatedState.Value);
			RefreshHeldCandidate();
			if (base.IsServer && replicatedState.Value.Mode == HandheldItemMode.World)
			{
				SetServerBodyDynamic(dynamic: true);
			}
		}

		public override void OnNetworkDespawn()
		{
			RestoreInitialPlayerSeparation();
			pickupAnticipated = false;
			dropAnticipated = false;
			consumptionAnticipated = false;
			RefreshHeldCandidate();
			RestorePickupVisibility();
			NetworkVariable<ReplicatedItemState> networkVariable = replicatedState;
			networkVariable.OnValueChanged = (NetworkVariable<ReplicatedItemState>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<ReplicatedItemState>.OnValueChangedDelegate(HandleReplicatedStateChanged));
			UnhookConveyorRide();
			if (base.IsServer)
			{
				CancelHeldElectricalExposureServer();
				OnForcedCleanupServer();
				if (TryGetComponent<NetworkTransform>(out var component))
				{
					NetworkTransformMute.ReleaseAll(component);
				}
			}
			RestoreVisualLocalPose();
			base.OnNetworkDespawn();
		}

		private void FixedUpdate()
		{
			if (base.IsSpawned)
			{
				TickInitialPlayerSeparation();
			}
			if (!base.IsSpawned || !base.IsServer)
			{
				return;
			}
			if (IsHeld)
			{
				if (!TryResolveHolder(out var holder))
				{
					ForceDropServer(restoreSpawnPose: false);
					return;
				}
				Pose heldPose = GetHeldPose(holder, authoritativeServerPose: true);
				if (!IsFinite(heldPose.position) || !IsFinite(heldPose.rotation))
				{
					ForceDropServer(restoreSpawnPose: false);
					return;
				}
				if (body != null)
				{
					body.MovePosition(heldPose.position);
					body.MoveRotation(heldPose.rotation);
				}
				else
				{
					base.transform.SetPositionAndRotation(heldPose.position, heldPose.rotation);
				}
				ContinueHeldElectricalExposureServer(holder);
				OnHeldServerFixedUpdate(holder);
			}
			TickDropSeparationServer();
			TickWorldBoundsGuardServer();
			OnServerFixedUpdate();
		}

		private void TickWorldBoundsGuardServer()
		{
			if (Mode != HandheldItemMode.World || body == null || body.isKinematic)
			{
				return;
			}
			float time = Time.time;
			if (!(time < nextWorldBoundsCheck))
			{
				nextWorldBoundsCheck = time + 0.4f + (float)(GetInstanceID() & 7) * 0.025f;
				Rigidbody rigidbody = body;
				float halfHeight = ((pickupCollider != null && pickupCollider.enabled) ? pickupCollider.bounds.extents.y : 0.1f);
				if (WorldItemBoundsGuard.TryResolveRecovery(rigidbody.worldCenterOfMass, halfHeight, out var recovery, this is HayPiecePickup))
				{
					Vector3 vector = recovery - rigidbody.worldCenterOfMass;
					rigidbody.position += vector;
					base.transform.position = rigidbody.position;
					rigidbody.linearVelocity = Vector3.zero;
					rigidbody.angularVelocity = Vector3.zero;
					rigidbody.WakeUp();
				}
			}
		}

		private void LateUpdate()
		{
			RefreshHeldCandidate();
			TickConveyorRideReplica();
			TickPickupAnticipation();
			TickDropAnticipation();
			UpdateOwnerVisualPose();
			UpdateHeldVisualScale();
			UpdateOwnerShadowProxy();
			UpdateItemPresentation();
			TickWorldReleaseVisualHandoff(Time.unscaledTime);
			TickMovingItemVisibility();
			TickConsumptionAnticipation();
		}

		internal bool TryPickupServer(HandheldItemController holder, HandSide hand, out string rejection)
		{
			rejection = string.Empty;
			if (!base.IsServer || holder == null || !holder.IsSpawned || !base.IsSpawned)
			{
				rejection = "Item is not available";
				return false;
			}
			if (this is HayPiecePickup { UsesNeedleInventory: not false } hayPiecePickup)
			{
				HaystackDirector haystackDirector = HaystackDirector.ForClient(holder.OwnerClientId, server: true);
				if (haystackDirector != null)
				{
					return haystackDirector.TryCollectNeedleServer(holder.OwnerClientId, hayPiecePickup, out rejection, hand);
				}
				return false;
			}
			if (this is HayInventoryWorldItem { Tool: HayTool.Needle } hayInventoryWorldItem)
			{
				HaystackDirector haystackDirector2 = HaystackDirector.ForClient(holder.OwnerClientId, server: true);
				if (haystackDirector2 != null)
				{
					return haystackDirector2.TryCollectWorldToolServer(holder.OwnerClientId, hayInventoryWorldItem, out rejection);
				}
				return false;
			}
			if (!IsAvailableAsHandheld)
			{
				rejection = "This object is not a handheld item";
				return false;
			}
			if (!IsWorldPickup)
			{
				rejection = (IsHeld ? "Someone is already holding this item" : "This item is already deployed");
				return false;
			}
			if (hand != pickupHand)
			{
				rejection = "Pick up " + DisplayName + " with your " + pickupHand.ToString().ToLowerInvariant() + " hand";
				return false;
			}
			if (!holder.CanServerReserveHandsFor(this, out rejection))
			{
				return false;
			}
			if (!CanPickupServer(holder, hand, out rejection))
			{
				return false;
			}
			HaystackDirector haystackDirector3 = HaystackDirector.ForClient(holder.OwnerClientId, server: true);
			if (haystackDirector3 != null && !haystackDirector3.TryUnequipHotbarForWorldCarryServer(holder.GetComponent<PhysicsPlayerController>()))
			{
				rejection = string.Empty;
				return false;
			}
			GetComponent<CampaignVanStockItem>()?.ReleaseRackServer();
			SetServerBodyDynamic(dynamic: false);
			SetReplicatedState(HandheldItemMode.Held, holder.OwnerClientId, hand);
			OnPickedUpServer(holder, hand);
			return true;
		}

		internal bool TryVoluntaryDropServer(HandheldItemController holder, HandSide hand, out string rejection)
		{
			rejection = string.Empty;
			if (!base.IsServer || holder == null || !IsHeldBy(holder.OwnerClientId, hand))
			{
				rejection = "You are not holding that item";
				return false;
			}
			if (!CanVoluntarilyDropServer(holder, out rejection))
			{
				return false;
			}
			OnReleasedServer(holder, forced: false);
			CancelHeldElectricalExposureServer();
			SetReplicatedState(HandheldItemMode.World, ulong.MaxValue, pickupHand);
			AdjustWorldDropPoseServer(holder);
			SetServerBodyDynamic(dynamic: true);
			return true;
		}

		internal void ForceDropServer(bool restoreSpawnPose)
		{
			if (base.IsServer)
			{
				TryResolveHolder(out var holder);
				OnReleasedServer(holder, forced: true);
				CancelHeldElectricalExposureServer();
				OnForcedCleanupServer();
				SetReplicatedState(HandheldItemMode.World, ulong.MaxValue, pickupHand);
				if (restoreSpawnPose)
				{
					RestoreResetPoseServer();
					return;
				}
				AdjustWorldDropPoseServer(holder);
				SetServerBodyDynamic(dynamic: true);
			}
		}

		internal void StowHeldWithoutPhysicsServer()
		{
			if (base.IsServer)
			{
				TryResolveHolder(out var holder);
				OnReleasedServer(holder, forced: true);
				CancelHeldElectricalExposureServer();
				OnForcedCleanupServer();
				SetReplicatedState(HandheldItemMode.World, ulong.MaxValue, pickupHand);
				SetServerBodyDynamic(dynamic: false);
			}
		}

		public void ResetItemServer()
		{
			if (base.IsServer)
			{
				TryResolveHolder(out var holder);
				OnReleasedServer(holder, forced: true);
				CancelHeldElectricalExposureServer();
				OnForcedCleanupServer();
				SetReplicatedState(HandheldItemMode.World, ulong.MaxValue, pickupHand);
				RestoreResetPoseServer();
			}
		}

		public void RecaptureResetPoseAtCurrentWorldPose()
		{
			EnsureReferences();
			resetPoseCaptured = false;
			CaptureResetPose();
		}

		protected void CompleteDeploymentServer(Pose deployedPose, bool dynamicBody = false)
		{
			if (base.IsServer && IsHeld && IsFinite(deployedPose.position) && IsFinite(deployedPose.rotation))
			{
				CancelHeldElectricalExposureServer();
				SetServerPose(deployedPose.position, deployedPose.rotation, dynamicBody);
				SetReplicatedState(HandheldItemMode.Deployed, ulong.MaxValue, pickupHand);
			}
		}

		protected void ReturnDeployedToWorldServer()
		{
			if (base.IsServer && IsDeployed)
			{
				OnForcedCleanupServer();
				SetReplicatedState(HandheldItemMode.World, ulong.MaxValue, pickupHand);
				SetServerBodyDynamic(dynamic: true);
			}
		}

		public bool IsHeldBy(ulong clientId, HandSide hand)
		{
			ReplicatedItemState presentedItemState = PresentedItemState;
			if (presentedItemState.Mode == HandheldItemMode.Held && presentedItemState.HolderClientId == clientId)
			{
				return presentedItemState.HoldingHand == hand;
			}
			return false;
		}

		public bool OccupiesHandFor(ulong clientId, HandSide hand)
		{
			ReplicatedItemState presentedItemState = PresentedItemState;
			if (presentedItemState.Mode == HandheldItemMode.Held && presentedItemState.HolderClientId == clientId)
			{
				if (presentedItemState.HoldingHand != hand)
				{
					return occupiesBothHands;
				}
				return true;
			}
			return false;
		}

		public bool RequiresHandReservation(HandSide hand)
		{
			if (!occupiesBothHands)
			{
				return pickupHand == hand;
			}
			return true;
		}

		public virtual Pose GetHeldPose(HandheldItemController holder, bool authoritativeServerPose)
		{
			if (holder == null || !holder.TryGetViewPose(authoritativeServerPose, out var pose))
			{
				return new Pose(base.transform.position, base.transform.rotation);
			}
			if (!authoritativeServerPose && holder.IsOwner && holder.TryGetOwnerHeldItemPoseRoot(out var poseRoot))
			{
				pose = new Pose(poseRoot.position, poseRoot.rotation);
			}
			Vector3 localPosition = heldViewOffset;
			Quaternion localRotation = Quaternion.Euler(heldViewEuler);
			HandSide handSide = (IsHeld ? HoldingHand : pickupHand);
			if (!occupiesBothHands && handSide == HandSide.Left)
			{
				HayHeldPresentationMath.MirrorPoseAcrossLocalX(ref localPosition, ref localRotation);
			}
			Quaternion rotation = pose.rotation * localRotation;
			return new Pose(pose.position + pose.rotation * localPosition, rotation);
		}

		public virtual Vector3 GetHeldGripWorldPoint(HandheldItemController holder, HandSide hand, bool authoritativeServerPose)
		{
			Pose heldPose = GetHeldPose(holder, authoritativeServerPose);
			HandSide handSide = (IsHeld ? HoldingHand : pickupHand);
			Vector3 vector = ((occupiesBothHands && hand != handSide) ? secondaryGripLocalOffset : gripLocalOffset);
			if (!occupiesBothHands && handSide == HandSide.Left)
			{
				vector.x = 0f - vector.x;
			}
			return heldPose.position + heldPose.rotation * (vector * ownerHeldVisualScale);
		}

		public Vector3 GetHeldGripWorldPoint(HandheldItemController holder, bool authoritativeServerPose)
		{
			return GetHeldGripWorldPoint(holder, IsHeld ? HoldingHand : pickupHand, authoritativeServerPose);
		}

		public virtual Vector3 GetReplicatedGripWorldPoint(HandSide hand)
		{
			HandSide handSide = (IsHeld ? HoldingHand : pickupHand);
			Vector3 vector = ((occupiesBothHands && hand != handSide) ? observerSecondaryGripLocalOffset : observerGripLocalOffset);
			if (!occupiesBothHands && handSide == HandSide.Left)
			{
				vector.x = 0f - vector.x;
			}
			if (TryResolveHolder(out var holder) && TryGetFilmedObserverPose(holder, out var pose))
			{
				return pose.position + pose.rotation * (vector * observerHeldVisualScale);
			}
			return base.transform.position + base.transform.rotation * (vector * observerHeldVisualScale);
		}

		public virtual bool TryGetHeldPresentationFrame(HandheldItemController holder, bool firstPerson, out Quaternion frame)
		{
			frame = base.transform.rotation;
			if (holder == null)
			{
				return IsFinite(frame);
			}
			if (firstPerson && holder.IsOwner && !IsFilmedObserverView())
			{
				frame = GetHeldPose(holder, authoritativeServerPose: false).rotation;
				return IsFinite(frame);
			}
			if (TryGetFilmedObserverPose(holder, out var pose))
			{
				frame = pose.rotation;
			}
			return IsFinite(frame);
		}

		public virtual Quaternion GetHeldWristOffset(HandSide hand)
		{
			return Quaternion.identity;
		}

		public virtual Quaternion GetHeldWristOffset(HandSide hand, bool firstPerson)
		{
			return GetHeldWristOffset(hand);
		}

		public virtual bool HeldWristUsesItemLocalOrientation(bool firstPerson)
		{
			return false;
		}

		public virtual bool TryGetHeldGripWorldNormal(HandheldItemController holder, HandSide hand, out Vector3 normal)
		{
			normal = Vector3.zero;
			if (!occupiesBothHands || holder == null)
			{
				return false;
			}
			HandSide handSide = (IsHeld ? HoldingHand : pickupHand);
			Vector3 vector = ((hand != handSide) ? secondaryGripLocalOffset : gripLocalOffset);
			if (Mathf.Abs(vector.x) < 0.01f)
			{
				return false;
			}
			normal = GetHeldPose(holder, authoritativeServerPose: false).rotation * ((vector.x >= 0f) ? Vector3.right : Vector3.left);
			return true;
		}

		public abstract bool TryPrimaryUseOwner(HandheldItemController holder);

		public virtual void BeginChargedThrowOwner(HandheldItemController holder)
		{
		}

		public virtual void ReleaseChargedThrowOwner(HandheldItemController holder)
		{
		}

		public virtual void CancelChargedThrowPresentationOwner(HandheldItemController holder)
		{
		}

		public virtual void CancelChargedThrowForEquipmentChangeOwner(HandheldItemController holder)
		{
			CancelChargedThrowPresentationOwner(holder);
		}

		public virtual bool TryInteractOwner(HandheldItemController holder)
		{
			return false;
		}

		public virtual string GetContextPromptOwner(HandheldItemController holder)
		{
			if (!IsHeld)
			{
				return string.Empty;
			}
			string text = ((PrimaryUseHand == HandSide.Right) ? "RIGHT CLICK" : "LEFT CLICK");
			string text2 = ((HoldingHand == HandSide.Right) ? "RIGHT CLICK" : "LEFT CLICK");
			if (!(text == text2))
			{
				return text + "  Use    " + text2 + "  Drop";
			}
			return text + "  Use";
		}

		protected virtual bool CanPickupServer(HandheldItemController holder, HandSide hand, out string rejection)
		{
			rejection = string.Empty;
			return true;
		}

		protected virtual bool CanVoluntarilyDropServer(HandheldItemController holder, out string rejection)
		{
			rejection = string.Empty;
			return true;
		}

		protected virtual void OnPickedUpServer(HandheldItemController holder, HandSide hand)
		{
		}

		protected virtual void OnReleasedServer(HandheldItemController holder, bool forced)
		{
		}

		protected virtual void AdjustWorldDropPoseServer(HandheldItemController holder)
		{
			EnsureDropClearOfObstructionsServer(holder);
		}

		private void TickInitialPlayerSeparation()
		{
			if (!(this is HayPiecePickup) && !(this is HayBucket))
			{
				return;
			}
			if (Time.unscaledTime <= initialSeparationUntil && IsWorldPickup)
			{
				if (initialSeparationPlayerFrame != Time.frameCount)
				{
					PhysicsPlayerController.CopySpawnedPlayers(initialSeparationPlayers);
					initialSeparationPlayerFrame = Time.frameCount;
				}
				foreach (PhysicsPlayerController initialSeparationPlayer in initialSeparationPlayers)
				{
					if (!(initialSeparationPlayer == null))
					{
						Collider component = initialSeparationPlayer.GetComponent<CapsuleCollider>();
						if (component != null && component.enabled && !initialSeparationCapsules.Contains(component) && IntersectsInitialPlayer(component))
						{
							initialSeparationCapsules.Add(component);
						}
					}
				}
			}
			for (int num = initialSeparationCapsules.Count - 1; num >= 0; num--)
			{
				Collider collider = initialSeparationCapsules[num];
				bool flag = !IsWorldPickup || collider == null || !collider.enabled || !IntersectsInitialPlayer(collider);
				if (collider != null)
				{
					SetHolderCollisionIgnored(collider, !flag);
				}
				if (flag)
				{
					initialSeparationCapsules.RemoveAt(num);
				}
			}
		}

		private bool IntersectsInitialPlayer(Collider capsule)
		{
			Bounds bounds = capsule.bounds;
			bounds.Expand(0.2f);
			Collider[] array = itemColliders;
			foreach (Collider collider in array)
			{
				if (collider != null && collider.enabled && !collider.isTrigger && bounds.Intersects(collider.bounds))
				{
					return true;
				}
			}
			return false;
		}

		private void RestoreInitialPlayerSeparation()
		{
			foreach (Collider initialSeparationCapsule in initialSeparationCapsules)
			{
				if (initialSeparationCapsule != null)
				{
					SetHolderCollisionIgnored(initialSeparationCapsule, ignored: false);
				}
			}
			initialSeparationCapsules.Clear();
			separationWasWorld = false;
			initialSeparationUntil = float.NegativeInfinity;
		}

		protected void EnsureDropClearOfObstructionsServer(HandheldItemController holder)
		{
			if (!base.IsServer || holder == null)
			{
				return;
			}
			PhysicsPlayerController component = holder.GetComponent<PhysicsPlayerController>();
			if (component == null || component.Body == null)
			{
				return;
			}
			Vector3 serverEyePosition = component.ServerEyePosition;
			Vector3 vector = base.transform.position - serverEyePosition;
			float magnitude = vector.magnitude;
			if (magnitude < 0.05f)
			{
				return;
			}
			Vector3 direction = vector / magnitude;
			int num = Physics.SphereCastNonAlloc(serverEyePosition, 0.09f, direction, DropObstructionHits, magnitude, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
			bool flag = false;
			for (int i = 0; i < num; i++)
			{
				RaycastHit raycastHit = DropObstructionHits[i];
				if (!(raycastHit.collider == null) && !raycastHit.collider.transform.IsChildOf(base.transform) && !raycastHit.collider.transform.IsChildOf(holder.transform) && !(raycastHit.distance >= magnitude - 0.15f))
				{
					flag = true;
					break;
				}
			}
			if (flag)
			{
				SetServerPose(component.Body.position + Vector3.up * 0.35f, base.transform.rotation, dynamic: false);
				CapsuleCollider component2 = component.GetComponent<CapsuleCollider>();
				if (component2 != null && component2.enabled)
				{
					SetHolderCollisionIgnored(component2, ignored: true);
					dropSeparationIgnoredCapsule = component2;
				}
			}
		}

		private void SetHolderCollisionIgnored(Collider playerCapsule, bool ignored)
		{
			for (int i = 0; i < itemColliders.Length; i++)
			{
				Collider collider = itemColliders[i];
				if (collider != null && !collider.isTrigger && (!ignored || collider.enabled))
				{
					Physics.IgnoreCollision(collider, playerCapsule, ignored);
				}
			}
		}

		private void TickDropSeparationServer()
		{
			if (dropSeparationIgnoredCapsule == null)
			{
				return;
			}
			if (!dropSeparationIgnoredCapsule.enabled || IsHeld)
			{
				SetHolderCollisionIgnored(dropSeparationIgnoredCapsule, ignored: false);
				dropSeparationIgnoredCapsule = null;
				return;
			}
			Bounds bounds = dropSeparationIgnoredCapsule.bounds;
			bounds.Expand(0.1f);
			bool flag = false;
			for (int i = 0; i < itemColliders.Length; i++)
			{
				Collider collider = itemColliders[i];
				if (collider != null && collider.enabled && collider.bounds.Intersects(bounds))
				{
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				SetHolderCollisionIgnored(dropSeparationIgnoredCapsule, ignored: false);
				dropSeparationIgnoredCapsule = null;
			}
		}

		protected virtual void OnForcedCleanupServer()
		{
		}

		protected virtual void OnHeldServerFixedUpdate(HandheldItemController holder)
		{
		}

		protected virtual void OnServerFixedUpdate()
		{
		}

		protected virtual void UpdateItemPresentation()
		{
		}

		private void ContinueHeldElectricalExposureServer(HandheldItemController holder)
		{
			if (!base.IsServer || holder == null)
			{
				return;
			}
			WeatherElectricalHazard component = GetComponent<WeatherElectricalHazard>();
			if (!(component == null))
			{
				PlayerVitals component2 = holder.GetComponent<PlayerVitals>();
				if (!(component2 == null))
				{
					heldElectricalVictim = component2;
					component.TryElectrocuteAfterGrabDelayServer(component2, this);
				}
			}
		}

		private void CancelHeldElectricalExposureServer()
		{
			if (base.IsServer)
			{
				GetComponent<WeatherElectricalHazard>()?.CancelElectrocutionExposureServer(heldElectricalVictim, this);
				heldElectricalVictim = null;
			}
		}

		protected void ConfigureHeldPresentationRuntime(Transform configuredVisualRoot, HandSide configuredPickupHand, bool configuredOccupiesBothHands, Vector3 configuredViewOffset, Vector3 configuredViewEuler, Vector3 configuredPrimaryGripOffset, Vector3 configuredSecondaryGripOffset, Vector3 configuredPickupOffset, float configuredOwnerVisualScale = 1f, float configuredObserverVisualScale = 1f, Vector3 configuredHeldVisualAspectScale = default(Vector3), bool configuredHeldVisualScaleIsWorldSpace = false, Vector3 configuredOwnerItemOffsetPosition = default(Vector3), Vector3 configuredOwnerItemOffsetEuler = default(Vector3), Vector3 configuredObserverItemOffsetPosition = default(Vector3), Vector3 configuredObserverItemOffsetEuler = default(Vector3), float configuredOwnerItemOffsetScale = 1f, float configuredObserverItemOffsetScale = 1f)
		{
			bool flag = IsHeld && resetPoseCaptured && configuredVisualRoot == visualRoot;
			if (!flag)
			{
				RestoreVisualLocalPose();
			}
			visualRoot = configuredVisualRoot;
			pickupHand = configuredPickupHand;
			primaryUseHand = ((pickupHand == HandSide.Left) ? HandSide.Right : HandSide.Left);
			occupiesBothHands = configuredOccupiesBothHands;
			heldViewOffset = configuredViewOffset;
			heldViewEuler = configuredViewEuler;
			gripLocalOffset = configuredPrimaryGripOffset;
			secondaryGripLocalOffset = configuredSecondaryGripOffset;
			observerGripLocalOffset = configuredPrimaryGripOffset;
			observerSecondaryGripLocalOffset = configuredSecondaryGripOffset;
			pickupLocalOffset = configuredPickupOffset;
			ownerHeldVisualScale = Mathf.Max(0.01f, configuredOwnerVisualScale);
			observerHeldVisualScale = Mathf.Max(0.01f, configuredObserverVisualScale);
			ownerHeldItemOffsetPosition = configuredOwnerItemOffsetPosition;
			ownerHeldItemOffsetEuler = configuredOwnerItemOffsetEuler;
			observerHeldItemOffsetPosition = configuredObserverItemOffsetPosition;
			observerHeldItemOffsetEuler = configuredObserverItemOffsetEuler;
			ownerHeldItemOffsetScale = NormalizeItemOffsetScale(configuredOwnerItemOffsetScale);
			observerHeldItemOffsetScale = NormalizeItemOffsetScale(configuredObserverItemOffsetScale);
			heldVisualAspectScale = ((configuredHeldVisualAspectScale.sqrMagnitude <= 1E-06f) ? Vector3.one : new Vector3(Mathf.Max(0.01f, Mathf.Abs(configuredHeldVisualAspectScale.x)), Mathf.Max(0.01f, Mathf.Abs(configuredHeldVisualAspectScale.y)), Mathf.Max(0.01f, Mathf.Abs(configuredHeldVisualAspectScale.z))));
			heldVisualScaleIsWorldSpace = configuredHeldVisualScaleIsWorldSpace;
			EnsureReferences();
			if (!(visualRoot == null))
			{
				if (!flag)
				{
					visualOriginalParent = visualRoot.parent;
					visualLocalPosition = visualRoot.localPosition;
					visualLocalRotation = visualRoot.localRotation;
					visualLocalScale = visualRoot.localScale;
				}
				if (!flag)
				{
					ownerVisualOverridden = false;
				}
				UpdateHeldVisualScale();
			}
		}

		protected void ConfigureObserverHeldPoseRuntime(Vector3 configuredObserverOffset, Vector3 configuredObserverEuler, Vector3 configuredObserverItemOffsetPosition = default(Vector3), Vector3 configuredObserverItemOffsetEuler = default(Vector3), float configuredObserverItemOffsetScale = 1f)
		{
			observerHeldOffset = configuredObserverOffset;
			observerHeldEuler = configuredObserverEuler;
			observerHeldItemOffsetPosition = configuredObserverItemOffsetPosition;
			observerHeldItemOffsetEuler = configuredObserverItemOffsetEuler;
			observerHeldItemOffsetScale = NormalizeItemOffsetScale(configuredObserverItemOffsetScale);
			hasObserverHeldPose = true;
		}

		protected void ConfigureObserverHeldGripsRuntime(Vector3 configuredPrimaryGripOffset, Vector3 configuredSecondaryGripOffset)
		{
			observerGripLocalOffset = configuredPrimaryGripOffset;
			observerSecondaryGripLocalOffset = configuredSecondaryGripOffset;
		}

		protected void RefreshHeldVisualScaleRuntime(float configuredOwnerVisualScale, float configuredObserverVisualScale, Vector3 configuredHeldVisualAspectScale, bool configuredHeldVisualScaleIsWorldSpace, Vector3 configuredOwnerItemOffsetPosition = default(Vector3), Vector3 configuredOwnerItemOffsetEuler = default(Vector3), Vector3 configuredObserverItemOffsetPosition = default(Vector3), Vector3 configuredObserverItemOffsetEuler = default(Vector3), float configuredOwnerItemOffsetScale = 1f, float configuredObserverItemOffsetScale = 1f)
		{
			ownerHeldVisualScale = Mathf.Max(0.01f, configuredOwnerVisualScale);
			observerHeldVisualScale = Mathf.Max(0.01f, configuredObserverVisualScale);
			heldVisualAspectScale = ((configuredHeldVisualAspectScale.sqrMagnitude <= 1E-06f) ? Vector3.one : new Vector3(Mathf.Max(0.01f, Mathf.Abs(configuredHeldVisualAspectScale.x)), Mathf.Max(0.01f, Mathf.Abs(configuredHeldVisualAspectScale.y)), Mathf.Max(0.01f, Mathf.Abs(configuredHeldVisualAspectScale.z))));
			heldVisualScaleIsWorldSpace = configuredHeldVisualScaleIsWorldSpace;
			ownerHeldItemOffsetPosition = configuredOwnerItemOffsetPosition;
			ownerHeldItemOffsetEuler = configuredOwnerItemOffsetEuler;
			observerHeldItemOffsetPosition = configuredObserverItemOffsetPosition;
			observerHeldItemOffsetEuler = configuredObserverItemOffsetEuler;
			ownerHeldItemOffsetScale = NormalizeItemOffsetScale(configuredOwnerItemOffsetScale);
			observerHeldItemOffsetScale = NormalizeItemOffsetScale(configuredObserverItemOffsetScale);
			UpdateHeldVisualScale();
		}

		private static float NormalizeItemOffsetScale(float scale)
		{
			if (!(scale <= 0.0001f))
			{
				return Mathf.Max(0.01f, scale);
			}
			return 1f;
		}

		protected bool IsAimableDynamicBody(GrabbableBody body)
		{
			if (body != null && body.Body != null)
			{
				if (base.IsServer)
				{
					return !body.Body.isKinematic;
				}
				return true;
			}
			return false;
		}

		protected virtual bool ShouldEnableColliderForMode(Collider collider, HandheldItemMode mode)
		{
			return mode != HandheldItemMode.Held;
		}

		internal static HandheldItem FindHeldItem(ulong holderClientId, HandSide hand)
		{
			foreach (HandheldItem heldCandidateItem in HeldCandidateItems)
			{
				if (heldCandidateItem != null && heldCandidateItem.OccupiesHandFor(holderClientId, hand))
				{
					return heldCandidateItem;
				}
			}
			return null;
		}

		private void RefreshHeldCandidate()
		{
			bool flag = activeItemRegistered && (pickupAnticipated || replicatedState.Value.Mode == HandheldItemMode.Held);
			if (flag != heldCandidateRegistered)
			{
				heldCandidateRegistered = flag;
				if (flag)
				{
					HeldCandidateItems.Add(this);
				}
				else
				{
					HeldCandidateItems.Remove(this);
				}
			}
		}

		internal static void CopyActiveItems(List<HandheldItem> destination)
		{
			destination.Clear();
			foreach (HandheldItem activeItem in ActiveItems)
			{
				if (activeItem != null)
				{
					destination.Add(activeItem);
				}
			}
		}

		private void HandleReplicatedStateChanged(ReplicatedItemState previous, ReplicatedItemState current)
		{
			if (previous.Mode == HandheldItemMode.Held && current.Mode == HandheldItemMode.World && this is HayPiecePickup hayPiecePickup)
			{
				hayPiecePickup.NoteHandRelease(previous.HolderClientId);
			}
			bool num = pickupAnticipated;
			pickupAnticipated = false;
			RefreshHeldCandidate();
			RestorePickupVisibility();
			if (!num && previous.Mode != HandheldItemMode.Held && current.Mode == HandheldItemMode.Held)
			{
				BeginEquipSettle();
			}
			ApplyReplicatedState(current);
		}

		private void BeginEquipSettle()
		{
			equipSettleStartedAt = (GameplayPresentationSettings.ReducedMotion ? float.NegativeInfinity : Time.unscaledTime);
		}

		private void ApplyReplicatedState(ReplicatedItemState state)
		{
			for (int i = 0; i < itemColliders.Length; i++)
			{
				if (itemColliders[i] != null)
				{
					itemColliders[i].enabled = ShouldEnableColliderForMode(itemColliders[i], state.Mode);
				}
			}
			if (state.Mode != HandheldItemMode.Held && !dropAnticipated)
			{
				RestoreVisualLocalPose();
			}
			bool flag = state.Mode == HandheldItemMode.World;
			if (flag && !separationWasWorld)
			{
				initialSeparationUntil = Time.unscaledTime + 0.2f;
			}
			separationWasWorld = flag;
			TickInitialPlayerSeparation();
		}

		internal void ReassertCurrentPresentation()
		{
			EnsureReferences();
			ApplyReplicatedState(PresentedItemState);
			UpdateItemPresentation();
		}

		private void SetReplicatedState(HandheldItemMode mode, ulong holderClientId, HandSide hand)
		{
			if (replicatedState.Value.Mode != HandheldItemMode.Held && mode == HandheldItemMode.Held)
			{
				BeginEquipSettle();
			}
			ReplicatedItemState replicatedItemState = new ReplicatedItemState
			{
				Mode = mode,
				HolderClientId = holderClientId,
				HoldingHand = hand
			};
			replicatedState.Value = replicatedItemState;
			RefreshHeldCandidate();
			ApplyReplicatedState(replicatedItemState);
		}

		private bool UsesHayBundleBroadcastPose(HandheldItemController holder) =>
			this is HayPiecePickup { IsThrowableHayBundle: true } && holder.BroadcastShowsWorldBody;

		private void UpdateOwnerVisualPose()
		{
			if (visualRoot == null || !IsHeld || !TryResolveHolder(out var holder))
			{
				DestroyOwnerShadowProxy();
				if (ownerVisualOverridden)
				{
					RestoreVisualLocalPose();
				}
			}
			else if (!holder.IsOwner)
			{
				DestroyOwnerShadowProxy();
				RestoreOwnerViewmodelLayers();
				RestoreVisualParent();
				if (TryGetFilmedObserverPose(holder, out var pose))
				{
					Pose pose2 = ApplyModelOnlyOffset(pose, observerHeldItemOffsetPosition, observerHeldItemOffsetEuler, observerHeldVisualScale, HeldPoseMirroredForLeftHand);
					visualRoot.SetPositionAndRotation(pose2.position, pose2.rotation);
					ownerVisualOverridden = true;
				}
				else if (ownerVisualOverridden)
				{
					RestoreVisualLocalPose();
				}
			}
			else if (IsFilmedObserverView() || UsesHayBundleBroadcastPose(holder) || (this is PigNpcItem { IsChestCarryPig: true } && holder.BroadcastShowsWorldBody))
			{
				DestroyOwnerShadowProxy();
				RestoreOwnerViewmodelLayers();
				RestoreVisualParent();
				if (TryGetFilmedObserverPose(holder, out var pose3))
				{
					Pose pose4 = ApplyModelOnlyOffset(pose3, observerHeldItemOffsetPosition, observerHeldItemOffsetEuler, observerHeldVisualScale, HeldPoseMirroredForLeftHand);
					visualRoot.SetPositionAndRotation(pose4.position, pose4.rotation);
					ownerVisualOverridden = true;
				}
			}
			else
			{
				ApplyOwnerViewmodelLayer(holder);
				if (holder.TryGetOwnerHeldItemPoseRoot(out var poseRoot) && visualRoot.parent != poseRoot)
				{
					visualRoot.SetParent(poseRoot, worldPositionStays: false);
				}
				Pose pose5 = ApplyModelOnlyOffset(GetHeldPose(holder, authoritativeServerPose: false), ownerHeldItemOffsetPosition, ownerHeldItemOffsetEuler, ownerHeldVisualScale, HeldPoseMirroredForLeftHand);
				visualRoot.SetPositionAndRotation(pose5.position, pose5.rotation);
				ownerVisualOverridden = true;
			}
		}

		internal void RefreshOwnerPresentationNow()
		{
			UpdateOwnerVisualPose();
			UpdateHeldVisualScale();
		}

		protected static Pose ApplyModelOnlyOffset(Pose basePose, Vector3 localPosition, Vector3 localEuler, float scale, bool mirrored = false)
		{
			float num = Mathf.Max(0.01f, scale);
			Quaternion localRotation = Quaternion.Euler(localEuler);
			if (mirrored)
			{
				HayHeldPresentationMath.MirrorPoseAcrossLocalX(ref localPosition, ref localRotation);
			}
			return new Pose(basePose.position + basePose.rotation * (localPosition * num), basePose.rotation * localRotation);
		}

		private void UpdateHeldVisualScale()
		{
			if (!(visualRoot == null) && resetPoseCaptured && IsHeld)
			{
				float num = ((TryResolveHolder(out var holder) && holder.IsOwner && !IsFilmedObserverView() && !UsesHayBundleBroadcastPose(holder)) ? (ownerHeldVisualScale * ownerHeldItemOffsetScale) : (observerHeldVisualScale * observerHeldItemOffsetScale));
				Vector3 localScale = Vector3.Scale(visualLocalScale, heldVisualAspectScale) * num;
				localScale *= GetEquipSettleScale();
				if (heldVisualScaleIsWorldSpace && visualRoot.parent != null)
				{
					Vector3 lossyScale = visualRoot.parent.lossyScale;
					localScale = new Vector3(localScale.x / Mathf.Max(0.0001f, Mathf.Abs(lossyScale.x)), localScale.y / Mathf.Max(0.0001f, Mathf.Abs(lossyScale.y)), localScale.z / Mathf.Max(0.0001f, Mathf.Abs(lossyScale.z)));
				}
				visualRoot.localScale = localScale;
			}
		}

		private void ApplyOwnerViewmodelLayer(HandheldItemController holder)
		{
			if (visualRoot == null || holder == null)
			{
				return;
			}
			int num = LayerMask.NameToLayer("OwnerViewmodel");
			if (num < 0)
			{
				return;
			}
			Transform[] componentsInChildren = visualRoot.GetComponentsInChildren<Transform>(includeInactive: true);
			foreach (Transform transform in componentsInChildren)
			{
				if (!(transform == null))
				{
					if (!ownerVisualOriginalLayers.ContainsKey(transform))
					{
						ownerVisualOriginalLayers.Add(transform, transform.gameObject.layer);
					}
					transform.gameObject.layer = num;
				}
			}
			Renderer[] componentsInChildren2 = visualRoot.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren2)
			{
				if (!(renderer == null))
				{
					if (!ownerVisualOriginalShadowModes.ContainsKey(renderer))
					{
						ownerVisualOriginalShadowModes.Add(renderer, renderer.shadowCastingMode);
					}
					renderer.shadowCastingMode = ShadowCastingMode.Off;
				}
			}
			PhysicsPlayerController component = holder.GetComponent<PhysicsPlayerController>();
			if (component != null && component.ViewCamera != null)
			{
				component.ViewCamera.cullingMask |= 1 << num;
			}
		}

		protected void RestoreOwnerViewmodelLayers()
		{
			foreach (KeyValuePair<Transform, int> ownerVisualOriginalLayer in ownerVisualOriginalLayers)
			{
				if (ownerVisualOriginalLayer.Key != null)
				{
					ownerVisualOriginalLayer.Key.gameObject.layer = ownerVisualOriginalLayer.Value;
				}
			}
			ownerVisualOriginalLayers.Clear();
			foreach (KeyValuePair<Renderer, ShadowCastingMode> ownerVisualOriginalShadowMode in ownerVisualOriginalShadowModes)
			{
				if (ownerVisualOriginalShadowMode.Key != null)
				{
					ownerVisualOriginalShadowMode.Key.shadowCastingMode = ownerVisualOriginalShadowMode.Value;
				}
			}
			ownerVisualOriginalShadowModes.Clear();
		}

		private void UpdateOwnerShadowProxy()
		{
			if (visualRoot == null || !IsHeld || IsFilmedObserverView() || !TryResolveHolder(out var holder) || !holder.IsOwner || UsesHayBundleBroadcastPose(holder))
			{
				DestroyOwnerShadowProxy();
				return;
			}
			if (!OwnerShadowProxyMatchesVisual())
			{
				RebuildOwnerShadowProxy();
			}
			if (!(ownerShadowProxyRoot == null) && !(ownerShadowProxyVisual == null))
			{
				SynchronizeOwnerShadowHierarchy();
				Pose pose2;
				if (TryGetFilmedObserverPose(holder, out var pose))
				{
					pose2 = ApplyModelOnlyOffset(pose, observerHeldItemOffsetPosition, observerHeldItemOffsetEuler, observerHeldVisualScale);
				}
				else
				{
					Transform transform = ((visualOriginalParent != null) ? visualOriginalParent : base.transform);
					pose2 = new Pose(transform.TransformPoint(visualLocalPosition), transform.rotation * visualLocalRotation);
				}
				ownerShadowProxyVisual.SetPositionAndRotation(pose2.position, pose2.rotation);
				ownerShadowProxyVisual.localScale = GetOwnerShadowWorldScale();
			}
		}

		private bool OwnerShadowProxyMatchesVisual()
		{
			if (ownerShadowProxyRoot == null || ownerShadowSourceVisual != visualRoot)
			{
				return false;
			}
			Transform[] componentsInChildren = visualRoot.GetComponentsInChildren<Transform>(includeInactive: true);
			if (componentsInChildren.Length != ownerShadowSourceTransforms.Length)
			{
				return false;
			}
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				if (componentsInChildren[i] != ownerShadowSourceTransforms[i])
				{
					return false;
				}
			}
			return true;
		}

		private void RebuildOwnerShadowProxy()
		{
			DestroyOwnerShadowProxy();
			if (visualRoot == null)
			{
				return;
			}
			ownerShadowProxyRoot = new GameObject(base.name + " Owner Held Shadow Proxy")
			{
				hideFlags = HideFlags.DontSave
			};
			ownerShadowProxyRoot.SetActive(value: false);
			ownerShadowProxyRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
			ownerShadowProxyRoot.transform.localScale = Vector3.one;
			ownerShadowSourceVisual = visualRoot;
			ownerShadowSourceTransforms = visualRoot.GetComponentsInChildren<Transform>(includeInactive: true);
			ownerShadowProxyTransforms = new Transform[ownerShadowSourceTransforms.Length];
			Dictionary<Transform, Transform> dictionary = new Dictionary<Transform, Transform>(ownerShadowSourceTransforms.Length);
			for (int i = 0; i < ownerShadowSourceTransforms.Length; i++)
			{
				Transform transform = ownerShadowSourceTransforms[i];
				GameObject obj = new GameObject(transform.name + " [Shadow]")
				{
					hideFlags = HideFlags.DontSave,
					layer = ResolveOwnerShadowLayer(transform)
				};
				Transform transform2 = obj.transform;
				Transform parent = ((transform == visualRoot) ? ownerShadowProxyRoot.transform : dictionary[transform.parent]);
				transform2.SetParent(parent, worldPositionStays: false);
				transform2.localPosition = transform.localPosition;
				transform2.localRotation = transform.localRotation;
				transform2.localScale = transform.localScale;
				obj.SetActive(transform.gameObject.activeSelf);
				dictionary.Add(transform, transform2);
				ownerShadowProxyTransforms[i] = transform2;
			}
			ownerShadowProxyVisual = ((ownerShadowProxyTransforms.Length != 0) ? ownerShadowProxyTransforms[0] : null);
			ownerShadowRendererBindings.Clear();
			for (int j = 0; j < ownerShadowSourceTransforms.Length; j++)
			{
				Transform transform3 = ownerShadowSourceTransforms[j];
				Transform transform4 = ownerShadowProxyTransforms[j];
				SkinnedMeshRenderer component = transform3.GetComponent<SkinnedMeshRenderer>();
				if (component != null)
				{
					SkinnedMeshRenderer skinnedMeshRenderer = transform4.gameObject.AddComponent<SkinnedMeshRenderer>();
					skinnedMeshRenderer.sharedMesh = component.sharedMesh;
					skinnedMeshRenderer.localBounds = component.localBounds;
					skinnedMeshRenderer.quality = component.quality;
					skinnedMeshRenderer.updateWhenOffscreen = true;
					skinnedMeshRenderer.skinnedMotionVectors = false;
					skinnedMeshRenderer.rootBone = RemapShadowBone(component.rootBone, dictionary);
					Transform[] bones = component.bones;
					Transform[] array = new Transform[bones.Length];
					for (int k = 0; k < bones.Length; k++)
					{
						array[k] = RemapShadowBone(bones[k], dictionary);
					}
					skinnedMeshRenderer.bones = array;
					OwnerShadowRendererBinding ownerShadowRendererBinding = new OwnerShadowRendererBinding
					{
						Source = component,
						Proxy = skinnedMeshRenderer,
						SourceSkinnedRenderer = component,
						ProxySkinnedRenderer = skinnedMeshRenderer
					};
					ownerShadowRendererBindings.Add(ownerShadowRendererBinding);
					CopyOwnerShadowRendererState(ownerShadowRendererBinding);
				}
				else
				{
					MeshRenderer component2 = transform3.GetComponent<MeshRenderer>();
					MeshFilter component3 = transform3.GetComponent<MeshFilter>();
					if (!(component2 == null) && !(component3 == null))
					{
						MeshFilter meshFilter = transform4.gameObject.AddComponent<MeshFilter>();
						meshFilter.sharedMesh = component3.sharedMesh;
						MeshRenderer proxy = transform4.gameObject.AddComponent<MeshRenderer>();
						OwnerShadowRendererBinding ownerShadowRendererBinding2 = new OwnerShadowRendererBinding
						{
							Source = component2,
							Proxy = proxy,
							SourceMeshFilter = component3,
							ProxyMeshFilter = meshFilter
						};
						ownerShadowRendererBindings.Add(ownerShadowRendererBinding2);
						CopyOwnerShadowRendererState(ownerShadowRendererBinding2);
					}
				}
			}
			ownerShadowProxyRoot.SetActive(value: true);
		}

		private static Transform RemapShadowBone(Transform sourceBone, Dictionary<Transform, Transform> transformMap)
		{
			if (sourceBone == null)
			{
				return null;
			}
			if (!transformMap.TryGetValue(sourceBone, out var value))
			{
				return sourceBone;
			}
			return value;
		}

		private void SynchronizeOwnerShadowHierarchy()
		{
			for (int i = 0; i < ownerShadowSourceTransforms.Length; i++)
			{
				Transform transform = ownerShadowSourceTransforms[i];
				Transform transform2 = ownerShadowProxyTransforms[i];
				if (!(transform == null) && !(transform2 == null))
				{
					transform2.gameObject.layer = ResolveOwnerShadowLayer(transform);
					transform2.gameObject.SetActive(transform.gameObject.activeSelf);
					if (i != 0)
					{
						transform2.localPosition = transform.localPosition;
						transform2.localRotation = transform.localRotation;
						transform2.localScale = transform.localScale;
					}
				}
			}
			for (int j = 0; j < ownerShadowRendererBindings.Count; j++)
			{
				OwnerShadowRendererBinding ownerShadowRendererBinding = ownerShadowRendererBindings[j];
				if (ownerShadowRendererBinding.Source == null || ownerShadowRendererBinding.Proxy == null)
				{
					continue;
				}
				CopyOwnerShadowRendererState(ownerShadowRendererBinding);
				if (ownerShadowRendererBinding.SourceMeshFilter != null && ownerShadowRendererBinding.ProxyMeshFilter != null)
				{
					ownerShadowRendererBinding.ProxyMeshFilter.sharedMesh = ownerShadowRendererBinding.SourceMeshFilter.sharedMesh;
				}
				if (!(ownerShadowRendererBinding.SourceSkinnedRenderer == null) && !(ownerShadowRendererBinding.ProxySkinnedRenderer == null))
				{
					SkinnedMeshRenderer sourceSkinnedRenderer = ownerShadowRendererBinding.SourceSkinnedRenderer;
					SkinnedMeshRenderer proxySkinnedRenderer = ownerShadowRendererBinding.ProxySkinnedRenderer;
					proxySkinnedRenderer.sharedMesh = sourceSkinnedRenderer.sharedMesh;
					proxySkinnedRenderer.localBounds = sourceSkinnedRenderer.localBounds;
					Mesh sharedMesh = sourceSkinnedRenderer.sharedMesh;
					int num = ((sharedMesh != null) ? sharedMesh.blendShapeCount : 0);
					for (int k = 0; k < num; k++)
					{
						proxySkinnedRenderer.SetBlendShapeWeight(k, sourceSkinnedRenderer.GetBlendShapeWeight(k));
					}
				}
			}
		}

		private void CopyOwnerShadowRendererState(OwnerShadowRendererBinding binding)
		{
			Renderer source = binding.Source;
			Renderer proxy = binding.Proxy;
			proxy.enabled = source.enabled;
			proxy.forceRenderingOff = source.forceRenderingOff;
			proxy.renderingLayerMask = source.renderingLayerMask;
			proxy.receiveShadows = false;
			proxy.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
			ownerShadowMaterialBuffer.Clear();
			source.GetSharedMaterials(ownerShadowMaterialBuffer);
			proxy.SetSharedMaterials(ownerShadowMaterialBuffer);
			if (ownerShadowPropertyBlock == null)
			{
				ownerShadowPropertyBlock = new MaterialPropertyBlock();
			}
			ownerShadowPropertyBlock.Clear();
			source.GetPropertyBlock(ownerShadowPropertyBlock);
			proxy.SetPropertyBlock(ownerShadowPropertyBlock);
		}

		private int ResolveOwnerShadowLayer(Transform source)
		{
			if (!(source != null) || !ownerVisualOriginalLayers.TryGetValue(source, out var value))
			{
				if (!(source != null))
				{
					return base.gameObject.layer;
				}
				return source.gameObject.layer;
			}
			return value;
		}

		private Vector3 GetOwnerShadowWorldScale()
		{
			float num = observerHeldVisualScale * observerHeldItemOffsetScale;
			Vector3 vector = Vector3.Scale(visualLocalScale, heldVisualAspectScale) * num * GetEquipSettleScale();
			if (!heldVisualScaleIsWorldSpace && visualOriginalParent != null)
			{
				vector = Vector3.Scale(vector, visualOriginalParent.lossyScale);
			}
			return vector;
		}

		private float GetEquipSettleScale()
		{
			if (GameplayPresentationSettings.ReducedMotion || float.IsNegativeInfinity(equipSettleStartedAt))
			{
				return 1f;
			}
			float num = Mathf.Clamp01((Time.unscaledTime - equipSettleStartedAt) / 0.12f);
			float t = num * num * (3f - 2f * num);
			if (num >= 1f)
			{
				equipSettleStartedAt = float.NegativeInfinity;
			}
			return Mathf.Lerp(0.9f, 1f, t);
		}

		private void DestroyOwnerShadowProxy()
		{
			if (ownerShadowProxyRoot != null)
			{
				ownerShadowProxyRoot.SetActive(value: false);
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(ownerShadowProxyRoot);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(ownerShadowProxyRoot);
				}
			}
			ownerShadowProxyRoot = null;
			ownerShadowProxyVisual = null;
			ownerShadowSourceVisual = null;
			ownerShadowSourceTransforms = Array.Empty<Transform>();
			ownerShadowProxyTransforms = Array.Empty<Transform>();
			ownerShadowRendererBindings.Clear();
		}

		protected static Pose RightShoulderCarryPose(HandheldItemController holder, float liftStarted, Vector3 shoulderOffset, float yaw)
		{
			var root = holder.transform;
			float lift = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - liftStarted) / .32f);
			Vector3 shoulder = Vector3.Lerp(new Vector3(.23f, .92f, .5f), new Vector3(.37f, 1.48f, .04f) + shoulderOffset, lift);
			return new Pose(root.TransformPoint(shoulder), root.rotation * Quaternion.Euler(0f, yaw, -8f));
		}

		protected virtual bool TryGetFilmedObserverPose(HandheldItemController holder, out Pose pose)
		{
			pose = default;
			if (!hasObserverHeldPose || holder == null)
			{
				return false;
			}
			Vector3 localPosition = observerHeldOffset;
			Quaternion localRotation = Quaternion.Euler(observerHeldEuler);
			HandSide handSide = (IsHeld ? HoldingHand : pickupHand);
			if (!occupiesBothHands && handSide == HandSide.Left)
			{
				HayHeldPresentationMath.MirrorPoseAcrossLocalX(ref localPosition, ref localRotation);
			}
			PhysicsPlayerController component = holder.GetComponent<PhysicsPlayerController>();
			if (component != null)
			{
				localPosition.y -= component.VisualCrouch01 * 0.58f;
				float num = HayHeldPresentationMath.ClampObserverPitch(component.ReplicatedViewPitch);
				HayHeldPresentationMath.ApplyLookPitch(new Vector3(0f, 1.42f, 0f), num, ref localPosition, ref localRotation);
				HayHeldPresentationProfile profile = new HayHeldPresentationProfile(Vector3.zero, Vector3.zero, 1f, observerHeldOffset, observerHeldEuler, observerHeldVisualScale, observerGripLocalOffset, observerSecondaryGripLocalOffset, occupiesBothHands);
				if (Mathf.Abs(num) > 0.01f)
				{
					HayHeldPresentationMath.KeepObserverGripsInFront(profile, observerHeldVisualScale, ref localPosition, localRotation);
				}
			}
			pose = new Pose(holder.transform.TransformPoint(localPosition), holder.transform.rotation * localRotation);
			return true;
		}

		private static bool IsFilmedObserverView()
		{
			if (!FilmCameraController.IsActive)
			{
				return MarketingStagingController.IsActive;
			}
			return true;
		}

		protected bool TryResolveHolder(out HandheldItemController holder)
		{
			holder = null;
			if (!IsHeld || base.NetworkManager == null || base.NetworkManager.SpawnManager == null)
			{
				return false;
			}
			ulong holderClientId = HolderClientId;
			if (cachedHolder != null && cachedHolderClientId == holderClientId && cachedHolder.IsSpawned && cachedHolder.OwnerClientId == holderClientId)
			{
				holder = cachedHolder;
				return true;
			}
			NetworkObject networkObject = null;
			if (base.NetworkManager.IsServer || holderClientId == base.NetworkManager.LocalClientId)
			{
				networkObject = base.NetworkManager.SpawnManager.GetPlayerNetworkObject(holderClientId);
			}
			else
			{
				foreach (NetworkObject spawnedObjects in base.NetworkManager.SpawnManager.SpawnedObjectsList)
				{
					if (spawnedObjects != null && spawnedObjects.IsPlayerObject && spawnedObjects.OwnerClientId == holderClientId)
					{
						networkObject = spawnedObjects;
						break;
					}
				}
			}
			if (networkObject == null)
			{
				return false;
			}
			holder = networkObject.GetComponent<HandheldItemController>();
			if (holder != null && holder.IsSpawned)
			{
				cachedHolder = holder;
				cachedHolderClientId = holderClientId;
				return true;
			}
			holder = null;
			return false;
		}

		private void CaptureResetPose()
		{
			if (!resetPoseCaptured)
			{
				resetPosition = base.transform.position;
				resetRotation = base.transform.rotation;
				if (visualRoot != null)
				{
					visualOriginalParent = visualRoot.parent;
					visualLocalPosition = visualRoot.localPosition;
					visualLocalRotation = visualRoot.localRotation;
					visualLocalScale = visualRoot.localScale;
				}
				resetPoseCaptured = true;
			}
		}

		protected void ConfigurePickupHandRuntime(HandSide configuredPickupHand)
		{
			pickupHand = configuredPickupHand;
			primaryUseHand = ((pickupHand == HandSide.Left) ? HandSide.Right : HandSide.Left);
		}

		private void RestoreResetPoseServer()
		{
			CaptureResetPose();
			CampaignVanStockItem component = GetComponent<CampaignVanStockItem>();
			bool flag = component != null && component.IsMaterialized;
			SetServerPose(resetPosition, resetRotation, !flag);
			if (flag)
			{
				component.TryRestoreRackServer();
			}
		}

		protected void SetServerPose(Vector3 position, Quaternion rotation, bool dynamic)
		{
			if (body != null)
			{
				if (!body.isKinematic)
				{
					body.linearVelocity = Vector3.zero;
					body.angularVelocity = Vector3.zero;
				}
				body.isKinematic = true;
				body.position = position;
				body.rotation = rotation;
				base.transform.SetPositionAndRotation(position, rotation);
				body.isKinematic = !dynamic;
				if (dynamic)
				{
					body.linearVelocity = Vector3.zero;
					body.angularVelocity = Vector3.zero;
					body.WakeUp();
				}
			}
			else
			{
				base.transform.SetPositionAndRotation(position, rotation);
			}
			SnapNetworkTransformServer(position, rotation);
		}

		private void SetServerBodyDynamic(bool dynamic)
		{
			if (body == null)
			{
				return;
			}
			if (dynamic)
			{
				body.isKinematic = false;
				body.linearVelocity = Vector3.zero;
				body.angularVelocity = Vector3.zero;
				body.WakeUp();
				return;
			}
			if (!body.isKinematic)
			{
				body.linearVelocity = Vector3.zero;
				body.angularVelocity = Vector3.zero;
			}
			body.isKinematic = true;
		}

		protected void SnapNetworkTransformServer(Vector3 position, Quaternion rotation)
		{
			if (base.IsSpawned && base.IsServer)
			{
				NetworkTransform component = GetComponent<NetworkTransform>();
				if (component != null)
				{
					component.Teleport(position, rotation, base.transform.localScale);
				}
			}
		}

		private void RestoreVisualLocalPose()
		{
			DestroyOwnerShadowProxy();
			RestoreOwnerViewmodelLayers();
			if (visualRoot != null && resetPoseCaptured)
			{
				RestoreVisualParent();
				visualRoot.localPosition = visualLocalPosition;
				visualRoot.localRotation = visualLocalRotation;
				visualRoot.localScale = visualLocalScale;
			}
			ownerVisualOverridden = false;
		}

		private void RestoreVisualParent()
		{
			if (visualRoot != null && visualRoot.parent != visualOriginalParent)
			{
				visualRoot.SetParent(visualOriginalParent, worldPositionStays: false);
			}
		}

		private void EnsureReferences()
		{
			if (body == null)
			{
				body = GetComponent<Rigidbody>();
			}
			if (pickupCollider == null)
			{
				pickupCollider = GetComponent<Collider>();
			}
			if (visualRoot == null && base.transform.childCount > 0)
			{
				visualRoot = base.transform.GetChild(0);
			}
			itemColliders = GetComponentsInChildren<Collider>(includeInactive: true);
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
			if (conveyorRide == null)
			{
				throw new Exception("HandheldItem.conveyorRide cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			conveyorRide.Initialize(this);
			__nameNetworkVariable(conveyorRide, "conveyorRide");
			NetworkVariableFields.Add(conveyorRide);
			if (replicatedState == null)
			{
				throw new Exception("HandheldItem.replicatedState cannot be null. All NetworkVariableBase instances must be initialized.");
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
			return "HandheldItem";
		}
	}
}
