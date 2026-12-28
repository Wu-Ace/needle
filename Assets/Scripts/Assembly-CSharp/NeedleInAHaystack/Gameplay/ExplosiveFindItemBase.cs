using System;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	public abstract class ExplosiveFindItemBase : ChargedBuriedFindItem
	{
		public const string FuseVfxAnchorName = "Fuse VFX Anchor";

		public const float MinimumAdminExplosionSizeMultiplier = 0.25f;

		public const float MaximumAdminExplosionSizeMultiplier = 10f;

		internal const float ChainFuseDelaySeconds = 0.25f;

		internal const double BlastFrameBudgetMilliseconds = 8.0;

		private static int blastBudgetFrame = -1;

		private static double blastBudgetSpent;

		[Header("Explosion")]
		[SerializeField]
		[Min(0.25f)]
		private float fuseSeconds = 5f;

		[SerializeField]
		[Min(0.5f)]
		private float lethalRadius = 4.5f;

		[SerializeField]
		[Min(0.5f)]
		private float hayRemovalRadius = 5.4f;

		[SerializeField]
		[Min(0f)]
		private float physicsForce = 24f;

		[SerializeField]
		[Min(0f)]
		private float physicsUpwardModifier = 0.65f;

		[SerializeField]
		[Min(0.02f)]
		private float fuseSparkInterval = 0.08f;

		private readonly NetworkVariable<bool> networkLit = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<double> networkDetonateAt = new NetworkVariable<double>(0.0);

		private static readonly Collider[] BlastHits = new Collider[192];

		private readonly HashSet<Rigidbody> pushedBodies = new HashSet<Rigidbody>();

		private float nextFuseSparkAt;

		private bool detonating;

		private ulong competitiveIgniter = ulong.MaxValue;

		private Transform currentFuseAudioAnchor;

		private double nextFusePersistenceAt;

		private static float adminExplosionSizeMultiplier = 1f;

		private Transform cachedFuseRoot;

		private Transform cachedFuseAnchor;

		private ParticleSystem fuseFlame;
		private ParticleSystem fuseSmoke;
		private static Material fuseFlameMaterial;
		private static Material fuseSmokeMaterial;
		private static Mesh fuseFlameMesh;

		public bool IsLit => networkLit.Value;

		public float FuseSeconds => hotPotatoAccent ? 3f : Mathf.Max(0.25f, fuseSeconds);

		public float LethalRadius => Mathf.Max(0.5f, lethalRadius);

		public float HayRemovalRadius => Mathf.Max(0.5f, hayRemovalRadius);

		public float EffectiveLethalRadius => LethalRadius * BlastRadiusMultiplier * EffectRadiusScale * AdminExplosionSizeMultiplier;

		public float EffectiveHayRemovalRadius => HayRemovalRadius * BlastRadiusMultiplier * HayRemovalScale * AdminExplosionSizeMultiplier;

		protected virtual float BlastRadiusMultiplier => 1f;

		protected virtual float HayRemovalScale => 1f;

		protected virtual float EffectRadiusScale => 1f;

		public static float AdminExplosionSizeMultiplier
		{
			get
			{
				return adminExplosionSizeMultiplier;
			}
			set
			{
				adminExplosionSizeMultiplier = (float.IsFinite(value) ? Mathf.Clamp(value, 0.25f, 10f) : 1f);
			}
		}

		internal static bool BlastBudgetAvailable(int frame)
		{
			if (frame != blastBudgetFrame)
			{
				blastBudgetFrame = frame;
				blastBudgetSpent = 0.0;
			}
			return blastBudgetSpent < 8.0;
		}

		internal static void SpendBlastBudget(int frame, double milliseconds)
		{
			if (frame != blastBudgetFrame)
			{
				blastBudgetFrame = frame;
				blastBudgetSpent = 0.0;
			}
			blastBudgetSpent += milliseconds;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetAdminExplosionSizeMultiplier()
		{
			adminExplosionSizeMultiplier = 1f;
		}

		internal bool hotPotatoAccent;
        private PotatoWarning potatoWarning;
        public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
            global::RecoveryFarmTools.Apply(transform.Find("Visual"),this is DynamiteFindItem ? HayTool.Dynamite : HayTool.Bomb);
			NetworkVariable<bool> networkVariable = networkLit;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleLitChanged));
			RefreshFusePresentation();
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<bool> networkVariable = networkLit;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleLitChanged));
			GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.ExplosiveFuse, (currentFuseAudioAnchor != null) ? currentFuseAudioAnchor : base.transform, playing: false);
			currentFuseAudioAnchor = null;
			ClearFuseFlame();
			base.OnNetworkDespawn();
		}

		internal bool TryLightFuseServer(ulong clientId)
		{
			return TryLightFuseCoreServer(clientId, rocket: false);
		}

		internal bool TryLightRocketFuseServer(ulong clientId)
		{
			return TryLightFuseCoreServer(clientId, rocket: true);
		}

		private bool TryLightFuseCoreServer(ulong clientId, bool rocket)
		{
			if (base.SourceDirector != null && base.SourceDirector.IsCompetitive && !base.SourceDirector.AcceptsCompetitivePlayer(clientId))
			{
				return false;
			}
			competitiveIgniter = clientId;
			if (base.SourceDirector == null)
			{
				return false;
			}
			return TryStartFuseServer(clientId, rocket);
		}

		public override bool TryInteractOwner(HandheldItemController holder)
		{
			if (holder == null || !CanRequestDirectIgnition(base.IsSpawned, base.IsHeld, base.InventoryStowed, networkLit.Value, base.HolderClientId, holder.OwnerClientId, holder.IsOwner && holder.GetHeldItem(base.HoldingHand) == this))
			{
				return false;
			}
			RequestDirectFuseLightServerRpc();
			return true;
		}

		public override string GetContextPromptOwner(HandheldItemController holder)
		{
			if (!base.IsHeld)
			{
				return string.Empty;
			}
			if (!networkLit.Value)
			{
				return "E  Light fuse    HOLD RIGHT CLICK  Throw    G  Drop";
			}
			return "FUSE LIT    HOLD RIGHT CLICK  Throw    G  Drop";
		}

		[ServerRpc(RequireOwnership = false)]
		private void RequestDirectFuseLightServerRpc(ServerRpcParams rpcParams = default(ServerRpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				UnityEngine.Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				FastBufferWriter bufferWriter = __beginSendServerRpc(3913489824u, rpcParams, RpcDelivery.Reliable);
				__endSendServerRpc(ref bufferWriter, 3913489824u, rpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ulong senderClientId = rpcParams.Receive.SenderClientId;
				bool flag = TryResolveHolder(out var holder);
				if (CanRequestDirectIgnition(base.IsSpawned, base.IsHeld, base.InventoryStowed, networkLit.Value, base.HolderClientId, senderClientId, flag && holder.OwnerClientId == senderClientId && holder.GetHeldItem(base.HoldingHand) == this))
				{
					TryStartFuseServer(senderClientId);
				}
			}
		}

		internal static bool CanRequestDirectIgnition(bool isSpawned, bool isHeld, bool inventoryStowed, bool isAlreadyLit, ulong holderClientId, ulong senderClientId, bool holderSlotMatches)
		{
			return ((isSpawned & isHeld) && !inventoryStowed && !isAlreadyLit && holderClientId == senderClientId) & holderSlotMatches;
		}

		private bool TryStartFuseServer(ulong clientId, bool rocket = false)
		{
			if (!CanStartFuse(base.IsServer, base.IsSpawned, detonating, networkLit.Value, base.NetworkManager != null))
			{
				return false;
			}
			networkLit.Value = true;
			networkDetonateAt.Value = base.NetworkManager.ServerTime.Time + (double)FuseSeconds;
			if(RecoveryGiftPanel.OriginalSender is { } sender){ GiftSender=sender; sender.Model=transform; }
            base.SourceDirector?.TryUpdateExplosiveFuseServer(base.FindId, lit: true, FuseSeconds);
			nextFusePersistenceAt = base.NetworkManager.ServerTime.Time + 0.25;
			FuseLitClientRpc(clientId, rocket);
			return true;
		}

		internal static bool CanStartFuse(bool isServer, bool isSpawned, bool isDetonating, bool isAlreadyLit, bool hasNetworkManager)
		{
			return ((isServer & isSpawned) && !isDetonating && !isAlreadyLit) & hasNetworkManager;
		}

		internal bool TryPrimeFromExplosionServer()
		{
			if (this is BombFindItem { IsHayAirstrike: true }) return false;
			if (!CanPrimeFromExplosion(base.IsServer, base.IsSpawned, detonating, networkLit.Value) || base.NetworkManager == null)
			{
				return false;
			}
			networkLit.Value = true;
			networkDetonateAt.Value = base.NetworkManager.ServerTime.Time + 0.25;
			base.SourceDirector?.TryUpdateExplosiveFuseServer(base.FindId, lit: true, 0.25f);
			nextFusePersistenceAt = base.NetworkManager.ServerTime.Time + 0.25;
			FuseLitClientRpc(0uL);
			return true;
		}

		internal static bool CanPrimeFromExplosion(bool isServer, bool isSpawned, bool isDetonating, bool isAlreadyLit)
		{
			if ((isServer & isSpawned) && !isDetonating)
			{
				return !isAlreadyLit;
			}
			return false;
		}

		internal static bool IsWithinChainRadius(Vector3 blastCenter, Vector3 chargePosition, float radius)
		{
			float num = Mathf.Max(0f, radius);
			return (chargePosition - blastCenter).sqrMagnitude <= num * num;
		}

		protected void ArmAirstrikeFuseServer(ulong client, float maximumSeconds)
		{
			if (base.IsServer && base.IsSpawned && !detonating)
			{
				competitiveIgniter = client;
				networkLit.Value = true;
				float seconds = Mathf.Min(FuseSeconds, maximumSeconds);
				networkDetonateAt.Value = base.NetworkManager.ServerTime.Time + seconds;
				base.SourceDirector?.TryUpdateExplosiveFuseServer(base.FindId, lit: true, seconds);
			}
		}

		internal void RestoreFuseServer(bool lit, float remainingSeconds)
		{
			if (base.IsServer && base.IsSpawned && lit && !detonating && !(base.NetworkManager == null))
			{
				float num = Mathf.Clamp(remainingSeconds, 0.01f, FuseSeconds);
				networkLit.Value = true;
				networkDetonateAt.Value = base.NetworkManager.ServerTime.Time + (double)num;
				nextFusePersistenceAt = base.NetworkManager.ServerTime.Time + 0.25;
			}
		}

		protected override void OnServerFixedUpdate()
		{
			base.OnServerFixedUpdate();
			if (base.IsServer && networkLit.Value && !detonating && !(base.NetworkManager == null))
			{
				double time = base.NetworkManager.ServerTime.Time;
				if (time >= nextFusePersistenceAt)
				{
					nextFusePersistenceAt = time + 0.25;
					base.SourceDirector?.TryUpdateExplosiveFuseServer(base.FindId, lit: true, Mathf.Max(0.01f, (float)(networkDetonateAt.Value - time)));
				}
				if (!(this is BombFindItem { IsHayAirstrike: true }) && !(time < networkDetonateAt.Value) && BlastBudgetAvailable(Time.frameCount))
				{
					DetonateServer();
				}
			}
		}

		protected override void UpdateItemPresentation()
		{
			base.UpdateItemPresentation();
            if (hotPotatoAccent && networkLit.Value && VisualRoot && NetworkManager != null) {
                if (!potatoWarning) potatoWarning = gameObject.AddComponent<PotatoWarning>();
                float maxGrowth = 1.48f;
                if (SourceDirector && SourceDirector.TryGetComponent<RecoveryBlindbox>(out var blindbox) &&
                    blindbox.TryChestExclusion(out var bounds) && TryGetComponent<SphereCollider>(out var sphere))
                {
                    Vector3 center = transform.TransformPoint(sphere.center);
                    Vector3 scale = transform.lossyScale;
                    float radius = sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                    if (radius > .001f)
                        maxGrowth = Mathf.Clamp((Vector3.Distance(center, bounds.ClosestPoint(center)) - .04f) / radius, 1f, maxGrowth);
                }
                potatoWarning.Draw(VisualRoot, Mathf.Clamp01(1f-(float)(networkDetonateAt.Value-NetworkManager.ServerTime.Time)/3f),
                    Mathf.Max(EffectiveLethalRadius,EffectiveHayRemovalRadius), maxGrowth);
            }
			if (networkLit.Value)
			{
				Transform transform = ResolveFuseAnchor();
				if (currentFuseAudioAnchor != null && currentFuseAudioAnchor != transform)
				{
					GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.ExplosiveFuse, currentFuseAudioAnchor, playing: false);
				}
				currentFuseAudioAnchor = transform;
				EnsureFuseFlame(transform);
				GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.ExplosiveFuse, transform, playing: true, 0.72f);
			if (fuseSmoke != null) return;
				if (!(Time.unscaledTime < nextFuseSparkAt))
				{
					nextFuseSparkAt = Time.unscaledTime + Mathf.Max(0.02f, fuseSparkInterval);
					Vector3 position = ((transform != null && transform.name == "Fuse VFX Anchor") ? transform.position : ((transform != base.transform) ? (transform.position + transform.up * 0.22f) : ((base.VisualRoot != null) ? (base.VisualRoot.position + base.VisualRoot.up * 0.24f) : (base.transform.position + Vector3.up * 0.24f))));
					GameplayVfxRouter.Play(GameplayVfxEvent.FuseSparks, position, transform.up, 0.9f);
				}
			}
		}

		private void HandleLitChanged(bool _, bool __)
		{
			RefreshFusePresentation();
		}

		private void RefreshFusePresentation()
		{
			if (Application.isPlaying)
			{
				Transform transform = ResolveFuseAnchor();
				if (currentFuseAudioAnchor != null && (currentFuseAudioAnchor != transform || !networkLit.Value))
				{
					GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.ExplosiveFuse, currentFuseAudioAnchor, playing: false);
				}
				currentFuseAudioAnchor = (networkLit.Value ? transform : null);
				GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.ExplosiveFuse, transform, networkLit.Value, 0.72f);
				nextFuseSparkAt = Time.unscaledTime;
				if (!networkLit.Value) ClearFuseFlame();
			}
		}

		private Transform burningRope;
        private Vector3 ropeScale,ropeOrigin;
        private void EnsureFuseFlame(Transform tip)
		{
			if (!(this is BombFindItem) || tip.name != FuseVfxAnchorName)
			{
				ClearFuseFlame();
				return;
			}
			if(tip.parent && tip.parent.name=="Object_3" && NetworkManager){
                var rope=tip.parent;
                if(burningRope!=rope){burningRope=rope;ropeScale=rope.localScale;ropeOrigin=rope.localPosition;}
                float remaining=Mathf.Clamp((float)(networkDetonateAt.Value-NetworkManager.ServerTime.Time)/FuseSeconds,.035f,1f);
                var burnedScale=ropeScale;burnedScale.z*=remaining;rope.localScale=burnedScale;
                float baseZ=rope.GetComponent<MeshFilter>().sharedMesh.bounds.min.z;
                rope.localPosition=ropeOrigin+rope.localRotation*Vector3.forward*(baseZ*(ropeScale.z-burnedScale.z));
            }
            if (fuseFlame != null && fuseFlame.transform.parent == tip)
			{
				fuseFlame.transform.rotation = Quaternion.FromToRotation(Vector3.forward, Vector3.up);
				fuseSmoke.transform.rotation = fuseFlame.transform.rotation;
				var smokeEmission = fuseSmoke.emission;
				smokeEmission.rateOverTime = GameplayVfxRouter.ReducedParticles ? 6f : 14f;
				return;
			}
			ClearFuseFlame();

			if (fuseFlameMaterial == null)
			{
				var shader = Shader.Find("Sprites/Default");
				if (shader == null) return;
				fuseFlameMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
				fuseFlameMesh = global::RecoveryEngravingFlames.BuildFlameMesh();
			}

			var flame = new GameObject("Fuse Flame");
			flame.transform.SetParent(tip, false);
			flame.transform.rotation = Quaternion.FromToRotation(Vector3.forward, Vector3.up);
			fuseFlame = flame.AddComponent<ParticleSystem>();
			fuseFlame.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
			var main = fuseFlame.main;
			main.simulationSpace = ParticleSystemSimulationSpace.Local;
			main.scalingMode = ParticleSystemScalingMode.Local;
			main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.29f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 1.05f);
			main.startSize3D = true;
			main.startSizeX = new ParticleSystem.MinMaxCurve(0.15f, 0.24f);
			main.startSizeY = new ParticleSystem.MinMaxCurve(0.36f, 0.6f);
			main.startSizeZ = new ParticleSystem.MinMaxCurve(0.15f, 0.24f);
			main.startRotation3D = true;
			main.startRotationX = new ParticleSystem.MinMaxCurve(-0.45f, 0.45f);
			main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
			main.startRotationZ = new ParticleSystem.MinMaxCurve(-0.45f, 0.45f);
			main.maxParticles = 32;

			var shape = fuseFlame.shape;
			shape.shapeType = ParticleSystemShapeType.Cone;
			shape.radius = 0.012f;
			shape.angle = 11f;
			var emission = fuseFlame.emission;
			emission.rateOverTime = 75f;
			var tint = fuseFlame.colorOverLifetime;
			tint.enabled = true;
			var heat = new Gradient();
			heat.SetKeys(new[] {
				new GradientColorKey(new Color(1f, 0.94f, 0.38f), 0f),
				new GradientColorKey(new Color(1f, 0.43f, 0.05f), 0.45f),
				new GradientColorKey(new Color(0.94f, 0.16f, 0.02f), 1f)
			}, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
			tint.color = new ParticleSystem.MinMaxGradient(heat);
			var size = fuseFlame.sizeOverLifetime;
			size.enabled = true;
			size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
			var renderer = flame.GetComponent<ParticleSystemRenderer>();
			renderer.sharedMaterial = fuseFlameMaterial;
			renderer.renderMode = ParticleSystemRenderMode.Mesh;
			renderer.mesh = fuseFlameMesh;
			fuseFlame.Play();
			CreateFuseSmoke(tip, flame.transform.rotation);
		}

		private void CreateFuseSmoke(Transform tip, Quaternion rotation)
		{
			if (fuseSmokeMaterial == null) fuseSmokeMaterial = GameplayVfxPoolHost.CreateSharedMaterial();

			var smoke = new GameObject("Fuse Smoke");
			smoke.transform.SetParent(tip, false);
			smoke.transform.rotation = rotation;
			fuseSmoke = smoke.AddComponent<ParticleSystem>();
			fuseSmoke.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);

			var main = fuseSmoke.main;
			main.simulationSpace = ParticleSystemSimulationSpace.Local;
			main.scalingMode = ParticleSystemScalingMode.Local;
			main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.7f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 0.85f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.13f, 0.2f);
			main.startColor = new Color(0.34f, 0.32f, 0.30f, 0.55f);
			main.maxParticles = 16;

			var shape = fuseSmoke.shape;
			shape.shapeType = ParticleSystemShapeType.Cone;
			shape.radius = 0.01f;
			shape.angle = 9f;
			var emission = fuseSmoke.emission;
			emission.rateOverTime = GameplayVfxRouter.ReducedParticles ? 6f : 14f;
			var fade = new Gradient();
			fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f) },
				new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
			var color = fuseSmoke.colorOverLifetime;
			color.enabled = true;
			color.color = new ParticleSystem.MinMaxGradient(fade);
			var size = fuseSmoke.sizeOverLifetime;
			size.enabled = true;
			size.size = new ParticleSystem.MinMaxCurve(2f, AnimationCurve.Linear(0f, 0.5f, 1f, 1f));
			smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial = fuseSmokeMaterial;
			fuseSmoke.Play();
		}

		private void ClearFuseFlame()
		{
			if (fuseSmoke != null)
			{
				fuseSmoke.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
				Destroy(fuseSmoke.gameObject);
				fuseSmoke = null;
			}
			if (fuseFlame == null) return;
			fuseFlame.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
			Destroy(fuseFlame.gameObject);
			fuseFlame = null;
		}

		private Transform ResolveFuseAnchor()
		{
			HaystackDirector haystackDirector = ((base.SourceDirector != null) ? base.SourceDirector : HaystackDirector.ActiveLocalDirector);
			Transform transform = ((base.InventoryStowed && haystackDirector != null && haystackDirector.TryGetBuriedFindPresentationAnchor(base.FindId, out var anchor) && anchor != null) ? anchor : base.transform);
			if (transform == cachedFuseRoot && cachedFuseAnchor != null && cachedFuseAnchor.IsChildOf(transform))
			{
				return cachedFuseAnchor;
			}
			Transform transform2 = FindNamedDescendant(transform, "Fuse VFX Anchor");
			if (this is BombFindItem && FindNamedDescendant(transform, "Object_3") is Transform rope
				&& rope.GetComponent<MeshFilter>() is MeshFilter filter && filter.sharedMesh != null
				&& Mathf.Abs(filter.sharedMesh.bounds.max.z - 2.2085f) < 0.02f)
			{
				transform2 = rope.Find("Fuse VFX Anchor");
				if (transform2 == null)
				{
					transform2 = new GameObject("Fuse VFX Anchor").transform;
					transform2.SetParent(rope, false);
					// End cap of the braided rope in the bomb mesh's local coordinates.
					transform2.localPosition = new Vector3(-0.331f, 0.1f, 2.199f);
					transform2.localRotation = Quaternion.FromToRotation(Vector3.up, Vector3.forward);
				}
			}
			if (transform2 != null)
			{
				cachedFuseRoot = transform;
				cachedFuseAnchor = transform2;
			}
			if (!(transform2 != null))
			{
				return transform;
			}
			return transform2;
		}

		private static Transform FindNamedDescendant(Transform root, string targetName)
		{
			if (root == null)
			{
				return null;
			}
			if (root.name == targetName)
			{
				return root;
			}
			for (int i = 0; i < root.childCount; i++)
			{
				Transform transform = FindNamedDescendant(root.GetChild(i), targetName);
				if (transform != null)
				{
					return transform;
				}
			}
			return null;
		}

		internal RecoveryViewerGifts.Sender GiftSender;
		protected void DetonateServer()
		{
			if (!base.IsServer || !base.IsSpawned || detonating)
			{
				return;
			}
			detonating = true;
			networkLit.Value = false;
			Vector3 vector = ((base.SourceDirector != null) ? base.SourceDirector.ConsumeExplosiveFindServer(base.FindId, base.transform.position) : base.transform.position);
			if (this is BombFindItem { GroundImpact: Vector3 contact }) vector = contact;
			float visualSizeMultiplier = BlastRadiusMultiplier * EffectRadiusScale * AdminExplosionSizeMultiplier;
			bool giftBlast = this is BombFindItem { IsHayAirstrike: true };
			Vector3? groundOrigin = giftBlast ? ((BombFindItem)this).GroundBlastVisual : null;
			float effectiveLethalRadius = giftBlast ? Mathf.Max(16f, EffectiveLethalRadius) : EffectiveLethalRadius;
			float effectiveHayRemovalRadius = EffectiveHayRemovalRadius;
			float num = Mathf.Max(EffectiveLethalRadius, effectiveHayRemovalRadius);
			long timestamp = Stopwatch.GetTimestamp();
			if (giftBlast)
            {
                var director = base.SourceDirector;
                int removed = director ? director.RemoveGiftAirstrikeHayServer(vector, competitiveIgniter, HayRemovalRadius * AdminExplosionSizeMultiplier) : 0;
                if (GiftSender != null) GiftSender.Removed += removed;
                PlayerVitals.ApplyGiftAirstrikeServer(gameObject.scene, vector);
                UnityEngine.Debug.Log($"[GiftAirstrike] bomb={base.FindId} removed={removed} sender={GiftSender?.Id}");
            }
            else
            {
                int removed = GiftSender != null && base.SourceDirector
                    ? base.SourceDirector.RemoveGiftBombHayServer(vector, effectiveHayRemovalRadius, competitiveIgniter)
                    : base.SourceDirector?.RemoveHaySphereServer(vector, effectiveHayRemovalRadius, competitiveIgniter) ?? 0;
                if(GiftSender!=null)GiftSender.Removed+=removed;
                if (hotPotatoAccent && removed > 0) DigOddity.OnBlastClear(vector);
			}
			SpendBlastBudget(Time.frameCount, (double)(Stopwatch.GetTimestamp() - timestamp) * 1000.0 / (double)Stopwatch.Frequency);
			PrimeNearbyExplosivesServer(vector, num);
			using (RoyaleHarm.By(competitiveIgniter))
			{
				if (hotPotatoAccent) PlayerVitals.ApplyLethalBlastServer(base.gameObject.scene, vector, effectiveLethalRadius, giftBlast: true);
				LivingExplosionDamage.ApplyServer(base.gameObject.scene, vector, effectiveLethalRadius, groundOrigin);
			}
			pushedBodies.Clear();
			int num2 = Physics.OverlapSphereNonAlloc(vector, num, BlastHits, -1, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num2; i++)
			{
				Collider collider = BlastHits[i];
				BlastHits[i] = null;
				Rigidbody rigidbody = ((collider != null) ? collider.attachedRigidbody : null);
				if (!(rigidbody == null) && !rigidbody.isKinematic && pushedBodies.Add(rigidbody) && !(rigidbody == base.Body))
				{
					rigidbody.AddExplosionForce(physicsForce, vector, num, physicsUpwardModifier, ForceMode.Impulse);
				}
			}
			pushedBodies.Clear();
			Vector3 presentationCenter = vector;
			ExplosionClientRpc(presentationCenter, num, visualSizeMultiplier, hotPotatoAccent);
            if (hotPotatoAccent) RecoveryGiftPanel.FinishNativeActor(transform, "exploded");
			ReportStateServer(BuriedFindLifecycle.Consumed, base.VariantStage, 0uL);
			if (base.NetworkObject != null && base.NetworkObject.IsSpawned)
			{
				base.NetworkObject.Despawn();
			}
		}

		private void PrimeNearbyExplosivesServer(Vector3 center, float radius)
		{
			ExplosiveFindItemBase[] array = UnityEngine.Object.FindObjectsByType<ExplosiveFindItemBase>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			foreach (ExplosiveFindItemBase explosiveFindItemBase in array)
			{
				if (explosiveFindItemBase == null || explosiveFindItemBase == this || !explosiveFindItemBase.TryResolveChainPositionServer(out var position) || !IsWithinChainRadius(center, position, radius))
				{
					continue;
				}
				if (base.SourceDirector != null && base.SourceDirector.IsCompetitive)
				{
					if (explosiveFindItemBase.SourceDirector != base.SourceDirector || !base.SourceDirector.CompetitiveCanExcavate(competitiveIgniter))
					{
						continue;
					}
					explosiveFindItemBase.competitiveIgniter = competitiveIgniter;
				}
				explosiveFindItemBase.TryPrimeFromExplosionServer();
			}
		}

		private bool TryResolveChainPositionServer(out Vector3 position)
		{
			position = base.transform.position;
			if (!base.InventoryStowed)
			{
				return IsFinite(position);
			}
			HaystackDirector haystackDirector = ((base.SourceDirector != null) ? base.SourceDirector : HaystackDirector.ActiveServerDirector);
			if (haystackDirector == null || !haystackDirector.TryGetBuriedFindPresentationAnchor(base.FindId, out var anchor) || anchor == null)
			{
				return false;
			}
			position = anchor.position;
			return IsFinite(position);
		}

		private static bool IsFinite(Vector3 value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y))
			{
				return float.IsFinite(value.z);
			}
			return false;
		}

		[ClientRpc]
		private void FuseLitClientRpc(ulong lightingClientId, bool rocket = false)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				UnityEngine.Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				ClientRpcParams clientRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendClientRpc(3236244248u, clientRpcParams, RpcDelivery.Reliable);
				BytePacker.WriteValueBitPacked(bufferWriter, lightingClientId);
				bufferWriter.WriteValueSafe(in rocket, default(FastBufferWriter.ForPrimitives));
                bufferWriter.WriteValueSafe(in hotPotatoAccent, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 3236244248u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (rocket)
				{
					GameplayEventSfx.PlayWorld(GameplaySfxEvent.RocketLauncherFire, base.transform.position);
				}
				else
				{
					GameplayEventSfx.PlayAttached(GameplaySfxEvent.ExplosiveLight, ResolveFuseAnchor());
				}
				RefreshFusePresentation();
			}
		}

		[ClientRpc]
		private void ExplosionClientRpc(Vector3 center, float radius, float visualSizeMultiplier, bool potatoWave)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				UnityEngine.Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				ClientRpcParams clientRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendClientRpc(3636637738u, clientRpcParams, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in center);
				bufferWriter.WriteValueSafe(in radius, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in visualSizeMultiplier, default(FastBufferWriter.ForPrimitives));
                bufferWriter.WriteValueSafe(in potatoWave, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 3636637738u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				GameplayEventSfx.SetWorldLoop(GameplaySfxEvent.ExplosiveFuse, (currentFuseAudioAnchor != null) ? currentFuseAudioAnchor : base.transform, playing: false);
				float blastGain = this is BombFindItem { IsAirstrikeBomb: true } ? 0.42f : 1f;
				GameplayEventSfx.PlayWorld(GameplaySfxEvent.Explosion, center, volumeScale: blastGain);
				GameplayCameraShake.Impulse(center, Mathf.Max(80f, radius * 20f), potatoWave ? 1.65f : .85f, potatoWave ? .65f : .55f);
				if (this is BombFindItem { IsHayAirstrike: true })
				{
					PlayBombSmokeAndDebris(center, AdminExplosionSizeMultiplier);
					ExplosionFlashPresentation.PlayAirstrikeAccent(center, Mathf.Clamp(radius * 1.6f, 2.8f, 8f), giantBlast: true);
					return;
				}
				if(potatoWave) {
                    PotatoWarning.PlayDetonation(center, radius, visualSizeMultiplier, onGround: false);
                    return;
                }
                PlayBombSmokeAndDebris(center, visualSizeMultiplier);
				ExplosionFlashPresentation.Play(center, this is BombFindItem && base.VariantStage == BombFindItem.AirstrikeVariant ? radius * 0.55f : radius);
				if (this is BombFindItem && base.VariantStage == BombFindItem.AirstrikeVariant)
				{
					AirstrikeGiftCamera.AccentExplosion(center, radius);
				}
			}
		}

		private static void PlayBombSmokeAndDebris(Vector3 center, float visualSizeMultiplier)
		{
			GameplayVfxRouter.PlayScaled(GameplayVfxEvent.ExplosionSmoke, center, Vector3.up, 1f, visualSizeMultiplier);
			GameplayVfxRouter.PlayScaled(GameplayVfxEvent.ExplosionDebris, center, Vector3.up, 1f, visualSizeMultiplier);
		}

		protected override void __initializeVariables()
		{
			if (networkLit == null)
			{
				throw new Exception("ExplosiveFindItemBase.networkLit cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkLit.Initialize(this);
			__nameNetworkVariable(networkLit, "networkLit");
			NetworkVariableFields.Add(networkLit);
			if (networkDetonateAt == null)
			{
				throw new Exception("ExplosiveFindItemBase.networkDetonateAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkDetonateAt.Initialize(this);
			__nameNetworkVariable(networkDetonateAt, "networkDetonateAt");
			NetworkVariableFields.Add(networkDetonateAt);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(3913489824u, __rpc_handler_3913489824, "RequestDirectFuseLightServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(3236244248u, __rpc_handler_3236244248, "FuseLitClientRpc", RpcInvokePermission.Server);
			__registerRpc(3636637738u, __rpc_handler_3636637738, "ExplosionClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_3913489824(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ServerRpcParams server = rpcParams.Server;
				((ExplosiveFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((ExplosiveFindItemBase)target).RequestDirectFuseLightServerRpc(server);
				((ExplosiveFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3236244248(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ByteUnpacker.ReadValueBitPacked(reader, out ulong value);
				reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
				((ExplosiveFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				reader.ReadValueSafe(out bool potato, default(FastBufferWriter.ForPrimitives));
                ((ExplosiveFindItemBase)target).hotPotatoAccent=potato;
                ((ExplosiveFindItemBase)target).FuseLitClientRpc(value, value2);
				((ExplosiveFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3636637738(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out float value2, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out float value3, default(FastBufferWriter.ForPrimitives));
				((ExplosiveFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Execute;
				bool potatoWave = false;
                if (reader.TryBeginRead(1)) reader.ReadValueSafe(out potatoWave, default(FastBufferWriter.ForPrimitives));
                ((ExplosiveFindItemBase)target).ExplosionClientRpc(value, value2, value3, potatoWave);
				((ExplosiveFindItemBase)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "ExplosiveFindItemBase";
		}
	}
}
