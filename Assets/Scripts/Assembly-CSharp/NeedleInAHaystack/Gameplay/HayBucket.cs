using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject), typeof(Rigidbody))]
	public sealed class HayBucket : HandheldItem
	{
		public const int SideCount = 16;

		public const float Height = 0.68f;

		public const float OuterBottomRadius = 0.36f;

		public const float OuterTopRadius = 0.42f;

		public const float WallThickness = 0.055f;

		public const string VisualName = "Open Bucket Visual";

		public const float AutoCollectionRadius = 1.5f;

		private const float ContentRefreshInterval = 0.12f;

		internal readonly NetworkVariable<int> CompetitiveSourceSlot = new NetworkVariable<int>(-1);

		private readonly NetworkVariable<int> networkContainedHay = new NetworkVariable<int>(0);

		private static readonly Collider[] ContentOverlapBuffer = new Collider[256];

		private readonly HashSet<HayPiecePickup> contentPieces = new HashSet<HayPiecePickup>();

		private readonly List<Collider> ignoredHolderCapsules = new List<Collider>(2);

		private Collider activeHolderCapsule;

		private Collider[] bucketColliders;

		private Rigidbody bucketBody;

		private HayBucketDepositDip depositDip;

		private float nextContentRefreshAt;

		private float suppressDepositFeedbackUntil;

		private readonly NetworkVariable<uint> networkSkinStyle = new NetworkVariable<uint>(0u);

		public override string DisplayName => "Hay Bucket";

		public int ContainedHayPieces => networkContainedHay.Value;

		public uint SkinStyle => networkSkinStyle.Value;

		internal void SetContainedHayCountServer(int count)
		{
			if (base.IsServer)
			{
				networkContainedHay.Value = Mathf.Max(0, count);
			}
		}

		internal bool ContainsWorldPoint(Vector3 worldPoint)
		{
			Vector3 vector = base.transform.InverseTransformPoint(worldPoint);
			float magnitude = new Vector2(vector.x, vector.z).magnitude;
			if (vector.y >= -0.08f && vector.y <= 0.88f)
			{
				return magnitude <= 0.5f;
			}
			return false;
		}

		protected override void Awake()
		{
			base.transform.localScale = Vector3.one;
			base.Awake();
			bucketBody = GetComponent<Rigidbody>();
			bucketBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
			bucketBody.maxDepenetrationVelocity = 2f;
			bucketColliders = GetComponentsInChildren<Collider>(includeInactive: true);
			Transform transform = EnsureVisual();
			depositDip = HayBucketDepositDip.Ensure(transform);
			HayBucketContentVisuals.Prewarm(transform);
			HayHeldPresentationProfile hayHeldPresentationProfile = HayHeldPresentationProfiles.ForTool(HayTool.Bucket);
			ConfigureHeldPresentationRuntime(transform, HandSide.Right, configuredOccupiesBothHands: true, hayHeldPresentationProfile.OwnerPosition, hayHeldPresentationProfile.OwnerEuler, hayHeldPresentationProfile.OwnerRightGripLocalPosition, hayHeldPresentationProfile.OwnerLeftGripLocalPosition, new Vector3(0f, 0.34f, 0f), hayHeldPresentationProfile.OwnerScale, hayHeldPresentationProfile.ObserverScale, default, configuredHeldVisualScaleIsWorldSpace: false, hayHeldPresentationProfile.OwnerItemOffsetPosition, hayHeldPresentationProfile.OwnerItemOffsetEuler, hayHeldPresentationProfile.ObserverItemOffsetPosition, hayHeldPresentationProfile.ObserverItemOffsetEuler, hayHeldPresentationProfile.OwnerItemOffsetScale, hayHeldPresentationProfile.ObserverItemOffsetScale);
			ConfigureObserverHeldPoseRuntime(hayHeldPresentationProfile.ObserverPosition, hayHeldPresentationProfile.ObserverEuler, hayHeldPresentationProfile.ObserverItemOffsetPosition, hayHeldPresentationProfile.ObserverItemOffsetEuler, hayHeldPresentationProfile.ObserverItemOffsetScale);
			ConfigureObserverHeldGripsRuntime(hayHeldPresentationProfile.ObserverRightGripLocalPosition, hayHeldPresentationProfile.ObserverLeftGripLocalPosition);
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			suppressDepositFeedbackUntil = Time.unscaledTime + 0.35f;
			NetworkVariable<int> networkVariable = networkContainedHay;
			networkVariable.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleContainedHayChanged));
			RefreshContainedHayPresentation();
			RestoreCanonicalWorldScale();
			global::RecoveryFarmTools.Apply(transform,HayTool.Bucket);
            BeginSkinPresentation();
		}

		public override void OnNetworkDespawn()
		{
			EndSkinPresentation();
			NetworkVariable<int> networkVariable = networkContainedHay;
			networkVariable.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandleContainedHayChanged));
			base.OnNetworkDespawn();
		}

		public override Quaternion GetHeldWristOffset(HandSide hand)
		{
			HayHeldPresentationProfile hayHeldPresentationProfile = HayHeldPresentationProfiles.ForTool(HayTool.Bucket);
			return Quaternion.Euler((hand == HandSide.Left) ? hayHeldPresentationProfile.LeftWristEuler : hayHeldPresentationProfile.RightWristEuler);
		}

		public override Quaternion GetHeldWristOffset(HandSide hand, bool firstPerson)
		{
			HayHeldPresentationProfile hayHeldPresentationProfile = HayHeldPresentationProfiles.ForTool(HayTool.Bucket);
			return Quaternion.Euler((!firstPerson) ? ((hand == HandSide.Left) ? hayHeldPresentationProfile.ObserverLeftWristEuler : hayHeldPresentationProfile.ObserverRightWristEuler) : ((hand == HandSide.Left) ? hayHeldPresentationProfile.OwnerLeftWristEuler : hayHeldPresentationProfile.OwnerRightWristEuler));
		}

		public override bool HeldWristUsesItemLocalOrientation(bool firstPerson)
		{
			HayHeldPresentationProfile hayHeldPresentationProfile = HayHeldPresentationProfiles.ForTool(HayTool.Bucket);
			if (!firstPerson)
			{
				return hayHeldPresentationProfile.ObserverWristsUseItemLocalOrientation;
			}
			return hayHeldPresentationProfile.OwnerWristsUseItemLocalOrientation;
		}

		public override bool TryPrimaryUseOwner(HandheldItemController holder)
		{
			return false;
		}

		public override string GetContextPromptOwner(HandheldItemController holder)
		{
			if (!base.IsHeld)
			{
				return EconomyDisplay.HayText("Hay: {0}", ContainedHayPieces);
			}
			return ((base.HoldingHand == HandSide.Right) ? "RIGHT CLICK" : "LEFT CLICK") + "  Drop";
		}

		protected override bool ShouldEnableColliderForMode(Collider collider, HandheldItemMode mode)
		{
			if (mode != HandheldItemMode.Held)
			{
				return true;
			}
			if (!base.IsServer)
			{
				return false;
			}
			if (collider != null && collider.transform != base.transform)
			{
				return !collider.isTrigger;
			}
			return false;
		}

		protected override void OnPickedUpServer(HandheldItemController holder, HandSide hand)
		{
			RestoreCanonicalWorldScale();
			base.OnPickedUpServer(holder, hand);
			activeHolderCapsule = ResolveHolderCapsule(holder);
			AddHolderCollisionIgnore(activeHolderCapsule);
		}

		protected override void OnReleasedServer(HandheldItemController holder, bool forced)
		{
			RestoreCanonicalWorldScale();
			base.OnReleasedServer(holder, forced);
			activeHolderCapsule = null;
		}

		private void RestoreCanonicalWorldScale()
		{
			if (base.transform.localScale != Vector3.one)
			{
				base.transform.localScale = Vector3.one;
			}
			if (base.IsServer)
			{
				NetworkPoseSnap.SnapIfPresent(base.gameObject);
			}
		}

		protected override void OnHeldServerFixedUpdate(HandheldItemController holder)
		{
			base.OnHeldServerFixedUpdate(holder);
			if (!(activeHolderCapsule != null))
			{
				AddHolderCollisionIgnore(activeHolderCapsule = ResolveHolderCapsule(holder));
			}
		}

		protected override void OnServerFixedUpdate()
		{
			base.OnServerFixedUpdate();
			for (int num = ignoredHolderCapsules.Count - 1; num >= 0; num--)
			{
				Collider collider = ignoredHolderCapsules[num];
				if (collider == null)
				{
					ignoredHolderCapsules.RemoveAt(num);
				}
				else if ((!base.IsHeld || !(collider == activeHolderCapsule)) && (!collider.enabled || !IntersectsHolder(collider)))
				{
					SetHolderCollisionIgnored(collider, ignored: false);
					ignoredHolderCapsules.RemoveAt(num);
				}
			}
			StabilizeContainedHayServer();
		}

		private void StabilizeContainedHayServer()
		{
			if (!base.IsServer || Time.time < nextContentRefreshAt)
			{
				return;
			}
			nextContentRefreshAt = Time.time + 0.12f;
			if (bucketBody == null)
			{
				bucketBody = GetComponent<Rigidbody>();
			}
			HaystackDirector haystackDirector = HaystackDirector.ForWorldComponent(this, server: true);
			if (haystackDirector != null)
			{
				using (haystackDirector.RoyaleUpgradeScope(base.HolderClientId))
				{
					haystackDirector.AutoCollectNearbyHayForBucketServer(this, 1.5f * CrewToolUpgradeBalance.BucketScoop(haystackDirector.ToolScoopLevel(HayTool.Bucket)));
				}
			}
			int num = Physics.OverlapSphereNonAlloc(base.transform.TransformPoint(new Vector3(0f, 0.32639998f, 0f)), 0.58f, ContentOverlapBuffer, -1, QueryTriggerInteraction.Ignore);
			contentPieces.Clear();
			for (int i = 0; i < num; i++)
			{
				Collider collider = ContentOverlapBuffer[i];
				HayPiecePickup hayPiecePickup = ((collider != null) ? collider.GetComponentInParent<HayPiecePickup>() : null);
				if (hayPiecePickup == null || hayPiecePickup.IsHeld || !contentPieces.Add(hayPiecePickup))
				{
					continue;
				}
				Vector3 vector = base.transform.InverseTransformPoint(hayPiecePickup.transform.position);
				float magnitude = new Vector2(vector.x, vector.z).magnitude;
				if (vector.y < -0.04f || vector.y > 0.84000003f || magnitude > 0.45999998f)
				{
					contentPieces.Remove(hayPiecePickup);
					continue;
				}
				Rigidbody component = hayPiecePickup.GetComponent<Rigidbody>();
				if (!(component == null) && !component.isKinematic)
				{
					Vector3 b = ((bucketBody != null) ? bucketBody.GetPointVelocity(component.worldCenterOfMass) : Vector3.zero);
					float t = (base.IsHeld ? 0.72f : 0.28f);
					component.linearVelocity = Vector3.Lerp(component.linearVelocity, b, t);
					component.angularVelocity *= (base.IsHeld ? 0.22f : 0.62f);
				}
			}
			int num2 = ((haystackDirector != null) ? haystackDirector.CountBucketContentsServer(this) : contentPieces.Count);
			if (networkContainedHay.Value != num2)
			{
				networkContainedHay.Value = num2;
			}
		}

		private static Collider ResolveHolderCapsule(HandheldItemController holder)
		{
			if (holder == null)
			{
				return null;
			}
			PhysicsPlayerController component = holder.GetComponent<PhysicsPlayerController>();
			if (!(component != null))
			{
				return null;
			}
			return component.GetComponent<CapsuleCollider>();
		}

		private void AddHolderCollisionIgnore(Collider capsule)
		{
			if (!(capsule == null) && capsule.enabled)
			{
				if (!ignoredHolderCapsules.Contains(capsule))
				{
					ignoredHolderCapsules.Add(capsule);
				}
				SetHolderCollisionIgnored(capsule, ignored: true);
			}
		}

		private void SetHolderCollisionIgnored(Collider capsule, bool ignored)
		{
			if (capsule == null)
			{
				return;
			}
			EnsureBucketColliderCache();
			for (int i = 0; i < bucketColliders.Length; i++)
			{
				Collider collider = bucketColliders[i];
				if (!(collider == null) && !collider.isTrigger)
				{
					Physics.IgnoreCollision(collider, capsule, ignored);
				}
			}
		}

		private bool IntersectsHolder(Collider capsule)
		{
			Bounds bounds = capsule.bounds;
			bounds.Expand(0.08f);
			EnsureBucketColliderCache();
			for (int i = 0; i < bucketColliders.Length; i++)
			{
				Collider collider = bucketColliders[i];
				if (collider != null && !collider.isTrigger && collider.enabled && collider.bounds.Intersects(bounds))
				{
					return true;
				}
			}
			return false;
		}

		private void EnsureBucketColliderCache()
		{
			if (bucketColliders == null || bucketColliders.Length == 0)
			{
				bucketColliders = GetComponentsInChildren<Collider>(includeInactive: true);
			}
		}

		private Transform EnsureVisual()
		{
			Transform transform = base.transform.Find("Open Bucket Visual");
			if (transform != null)
			{
				return transform;
			}
			return HayBucketVisualResources.InstantiateVisual(base.transform).transform;
		}

		private void HandleContainedHayChanged(int previous, int current)
		{
			bool flag = current > previous && Time.unscaledTime >= suppressDepositFeedbackUntil;
			RefreshContainedHayPresentation(flag);
			if (!flag)
			{
				if (previous > 0 && current == 0 && Time.unscaledTime >= suppressDepositFeedbackUntil)
				{
					GameplayEventSfx.PlayAttached(GameplaySfxEvent.BucketEmpty, base.transform);
				}
				return;
			}
			Transform bucketVisual = EnsureVisual();
			if (depositDip == null)
			{
				depositDip = HayBucketDepositDip.Ensure(bucketVisual);
			}
			depositDip?.Play();
			GameplayEventSfx.PlayAttached(GameplaySfxEvent.BucketDeposit, base.transform);
		}

		private void RefreshContainedHayPresentation(bool animateIncrease = false)
		{
			HayBucketContentVisuals.Refresh(EnsureVisual(), networkContainedHay.Value, animateIncrease);
		}

		internal void SetSkinServer(uint style)
		{
			if (base.IsServer && SkinCatalog.IsValidStyle(style))
			{
				networkSkinStyle.Value = style;
			}
		}

		private void BeginSkinPresentation()
		{
			NetworkVariable<uint> networkVariable = networkSkinStyle;
			networkVariable.OnValueChanged = (NetworkVariable<uint>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<uint>.OnValueChangedDelegate(ApplyWorldSkin));
			ApplyWorldSkin(0u, SkinStyle);
		}

		private void EndSkinPresentation()
		{
			NetworkVariable<uint> networkVariable = networkSkinStyle;
			networkVariable.OnValueChanged = (NetworkVariable<uint>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<uint>.OnValueChangedDelegate(ApplyWorldSkin));
		}

		private void ApplyWorldSkin(uint previous, uint current)
		{
			SkinPresentation.Attach(base.gameObject, SkinTarget.Bucket).Apply(current);
		}

		protected override void __initializeVariables()
		{
			if (CompetitiveSourceSlot == null)
			{
				throw new Exception("HayBucket.CompetitiveSourceSlot cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			CompetitiveSourceSlot.Initialize(this);
			__nameNetworkVariable(CompetitiveSourceSlot, "CompetitiveSourceSlot");
			NetworkVariableFields.Add(CompetitiveSourceSlot);
			if (networkContainedHay == null)
			{
				throw new Exception("HayBucket.networkContainedHay cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkContainedHay.Initialize(this);
			__nameNetworkVariable(networkContainedHay, "networkContainedHay");
			NetworkVariableFields.Add(networkContainedHay);
			if (networkSkinStyle == null)
			{
				throw new Exception("HayBucket.networkSkinStyle cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkSkinStyle.Initialize(this);
			__nameNetworkVariable(networkSkinStyle, "networkSkinStyle");
			NetworkVariableFields.Add(networkSkinStyle);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "HayBucket";
		}
	}
}
