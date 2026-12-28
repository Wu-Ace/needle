using System;
using System.Collections.Generic;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject))]
	public sealed class TornadoAgent : NetworkBehaviour
	{
		private sealed class FlyingTree
		{
			public Transform Visual;

			public Pose Start;

			public Vector3 Scale;

			public double At;

			public float Phase;
		}

		private struct CapturedHayState
		{
			public HayPiecePickup Pickup;

			public double StartedAt;

			public double LastConfirmedAt;

			public bool PresentationStarted;
		}

		private enum NatureDebrisKind
		{
			Tree = 0,
			Rock = 1,
			Foliage = 2
		}

		private sealed class NatureDebrisProxy
		{
			public Transform Root;

			public ProceduralNatureRenderer Renderer;

			public int PrefabIndex;

			public NatureDebrisKind Kind;

			public int SearchCursor;

			public bool Active;

			public Vector3 SourcePosition;

			public Quaternion SourceRotation;

			public Vector3 SourceScale;

			public float StartedAt;

			public float Lifetime;

			public float Phase;

			public float OrbitDirection;
		}

		private readonly NetworkVariable<bool> networkFinalStorm = new NetworkVariable<bool>(value: false);

		private NetworkList<TornadoUprootedTree> uprootedTrees;

		private FinalTornadoNature finalNature;

		private double nextFinalDestructionAt;

		private double nextFinalCrewAuditAt;

		private int finalStripStep;

		private ParticleSystem strippedPieces;

		private readonly List<FlyingTree> flyingTrees = new List<FlyingTree>(24);

		internal const int MaximumPhysicalDebris = 12;

		internal const int MaximumCapturedDrones = 4;

		private const int PropCandidatesPerRefresh = 128;

		private readonly List<StormPhysicsBody> stormPropCandidates = new List<StormPhysicsBody>();

		private readonly List<HayInventoryWorldItem> stormDrones = new List<HayInventoryWorldItem>(4);

		private int stormPropCursor;

		private static readonly ProfilerMarker ForceMarker = new ProfilerMarker(ProfilerCategory.Scripts, "Needle.Weather.TornadoForces");

		private const float BodyCacheRefreshSeconds = 0.25f;

		private const double CrewFieldCommandIntervalSeconds = 0.08;

		private const int SettledHayWakeBudgetPerTick = 72;

		private const float FunnelHeight = 78f;

		private const float FunnelEjectStartHeight = 66f;

		private const float CrewCaptureRampSeconds = 1.8f;

		private const float CrewRagdollRadiusFraction = 0.2f;

		private const float CrewReleaseHeight = 58f;

		private const float CrewClimbSeconds = 5.25f;

		private const float CrewTopHoldSeconds = 2.15f;

		private const float CrewMaximumCaptureSeconds = 9.25f;

		private const float CrewReleaseImmunitySeconds = 8f;

		private const float CrewOrbitSpeed = 18f;

		private const float CrewCaptureSpeedCap = 27f;

		private const float CrewGroundedRecoverySeconds = 2.1f;

		private const float CrewGroundedRecoverySpeed = 1.15f;

		private const float StormTargetReviewSeconds = 0.5f;

		private const float StormTargetCommitSeconds = 8f;

		private readonly RaycastHit[] stormCoverHits = new RaycastHit[16];

		private const float PresentationMaximumTravelSpeed = 11f;

		private const float TornadoBoundaryClearance = 2f;

		private const float CrewBorderReleaseGuardDistance = 26f;

		private const float CrewBoundaryContainmentInset = 2.5f;

		private const float CrewBoundaryReturnBand = 12f;

		private const float CrewBoundaryRecoveryMargin = 2f;

		private const float CrewBoundaryRecoveryCooldownSeconds = 1.25f;

		private const int TornadoVisualSortingOrder = 24;

		private const string FogFreeShaderResourcePath = "NeedleInAHaystack/Shaders/TornadoFogFree";

		private const float FormationSeconds = 11f;

		private const float DissipationSeconds = 8f;

		[Header("Legacy crossing")]
		[SerializeField]
		[Min(0.5f)]
		private float travelSpeed = 3.4f;

		[SerializeField]
		[Min(0f)]
		private float meanderAmplitude = 7f;

		[Header("Tornado force field")]
		[SerializeField]
		[Min(4f)]
		private float influenceRadius = 35f;

		[SerializeField]
		[Min(0f)]
		private float swirlAcceleration = 72f;

		[SerializeField]
		[Min(0f)]
		private float inwardAcceleration = 64f;

		[SerializeField]
		[Min(0f)]
		private float liftAcceleration = 52f;

		[SerializeField]
		[Min(1f)]
		private float propSpeedCap = 40f;

		[SerializeField]
		[Min(0f)]
		private float airborneThrowAcceleration = 96f;

		[Header("Crew")]
		[SerializeField]
		[Min(0f)]
		private float crewDriftSpeed = 7.5f;

		[SerializeField]
		[Min(1f)]
		private float crewRagdollSeconds = 6f;

		[SerializeField]
		[Min(0.1f)]
		private float crewRetossCooldownSeconds = 0.65f;

		private readonly Dictionary<ulong, double> crewNextTossAt = new Dictionary<ulong, double>();

		private readonly Dictionary<ulong, double> crewNextFieldCommandAt = new Dictionary<ulong, double>();

		private readonly Dictionary<ulong, double> crewCaptureStartedAt = new Dictionary<ulong, double>();

		private readonly Dictionary<ulong, double> crewTopReachedAt = new Dictionary<ulong, double>();

		private readonly Dictionary<ulong, double> crewReleaseImmunityUntil = new Dictionary<ulong, double>();

		private readonly Dictionary<ulong, double> crewGroundedSince = new Dictionary<ulong, double>();

		private readonly Dictionary<ulong, double> crewNextBoundaryRecoveryAt = new Dictionary<ulong, double>();

		private readonly Dictionary<ulong, CapturedHayState> capturedHay = new Dictionary<ulong, CapturedHayState>(32);

		private readonly List<ulong> capturedHayKeys = new List<ulong>(32);

		private readonly NetworkVariable<bool> networkDissipating = new NetworkVariable<bool>(value: false);

		private readonly List<StormPhysicsBody> cachedBodies = new List<StormPhysicsBody>(256);

		private readonly List<PhysicsPlayerController> cachedPlayers = new List<PhysicsPlayerController>(8);

		private float nextBodyCacheRefreshAt;

		private Vector3 pathStart;

		private Vector3 pathEnd;

		private float pathDuration;

		private Vector3 stormRoamCenter;

		private float stormRoamRadius;

		private double serverStartTime;

		private uint meanderSeed;

		private bool serverConfigured;

		private bool stormBound;

		private bool hasStormEntryPosition;

		private Vector3 stormEntryPosition;

		private PhysicsPlayerController stormChaseTarget;
		private bool followsGiftPlayer;
		private TornadoGiftFilm giftFilm;
        private bool playedGiftFilm;
        internal void TrackGiftPlayer(int duration)
        {
            pathDuration = duration;
            followsGiftPlayer = true;
            if (playedGiftFilm || !IsServer || IsFinalStorm) return;
            playedGiftFilm = true;
            giftFilm = gameObject.AddComponent<TornadoGiftFilm>();
        }
		private CrewRagdoll giftPlayerRagdoll;

		private float nextStormTargetReviewAt;

		private float stormTargetAcquiredAt;

		private Vector3 stormCourseHeading;

		private float stormCourseTurnRate;

		private TornadoHuntCycle stormHunt;

		private TornadoHuntRoute stormNavigation;

		private readonly List<Vector3> stormRoute = new List<Vector3>(32);

		private int stormRouteIndex;

		private Vector3 stormHuntGoal;

		private Vector3 stormRoutedGoal;

		private Vector3 stormLastPlayerPosition;

		private float stormTravelSpeed;

		private float nextStormRouteAt;

		private bool gnomePrankStorm;

		private bool stormCourseReady;

		private bool stormApproachInterrupted;

		private bool visualsBuilt;

		private float stormDomeRadius;

		private float stormDomeExclusionRadius;

		private Vector3 playAreaCenter;

		private float playAreaRadius;

		private bool hasPlayAreaBoundary;

		private Transform presentationRoot;

		private Vector3 presentationWorldPosition;

		private bool presentationPositionInitialized;

		private Transform outerFunnelVisual;

		private Transform innerFunnelVisual;

		private ParticleSystem[] presentationSystems = Array.Empty<ParticleSystem>();

		private ParticleSystem groundSkirtSystem;

		private ParticleSystem groundContactCloudSystem;

		private ParticleSystem groundDirtPlumeSystem;

		private ParticleSystem groundDebrisChunksSystem;

		private Terrain groundPaletteTerrain;

		private Color groundDustColor = new Color(0.52f, 0.37f, 0.21f, 1f);

		private Color targetGroundDustColor = new Color(0.52f, 0.37f, 0.21f, 1f);

		private float nextGroundPaletteSampleAt;

		private float localPresentationStartedAt;

		private float localDissipationStartedAt = -1f;

		private float nextNatureDebrisActivationAt;

		private readonly List<NatureDebrisProxy> natureDebrisProxies = new List<NatureDebrisProxy>(16);

		private static Material sharedDustMaterial;

		private static Material sharedGroundDebrisMaterial;

		private static Material sharedOuterFunnelMaterial;

		private static Material sharedInnerFunnelMaterial;

		private static Shader sharedFogFreeVisualShader;

		private static Mesh sharedFunnelMesh;

		private static Mesh sharedGroundDebrisMesh;

		private AudioSource eventMusic;

		internal bool IsFinalStorm => networkFinalStorm.Value;

		public static TornadoAgent ActiveTornado { get; private set; }

		public static TornadoAgent ActiveServerTornado { get; private set; }

		public float InfluenceRadius => influenceRadius;

		public float PresentationStrength01 => ResolvePresentationStrength(Time.unscaledTime, localPresentationStartedAt, localDissipationStartedAt, networkDissipating.Value);

		public bool ReadyToDespawnServer
		{
			get
			{
				if (base.IsServer && networkDissipating.Value && localDissipationStartedAt >= 0f)
				{
					return Time.unscaledTime - localDissipationStartedAt >= 8f;
				}
				return false;
			}
		}

		private void Awake()
		{
            if(RecoveryGiftPanel.OriginalGift=="Tornado")RecoveryGiftPanel.OriginalSender.Model=transform;
			uprootedTrees = new NetworkList<TornadoUprootedTree>();
		}

		private void InitializeFinalStormPresentation()
		{
			if (!IsFinalStorm)
			{
				return;
			}
			finalNature = new FinalTornadoNature(base.gameObject.scene);
			uprootedTrees.OnListChanged += OnUprootedTreeChanged;
			foreach (TornadoUprootedTree uprootedTree in uprootedTrees)
			{
				ApplyUprootedTree(uprootedTree);
			}
		}

		private void OnUprootedTreeChanged(NetworkListEvent<TornadoUprootedTree> change)
		{
			if ((uint)change.Type == 0u)
			{
				ApplyUprootedTree(change.Value);
			}
		}

		private void ApplyUprootedTree(TornadoUprootedTree tree)
		{
			if (finalNature == null || !finalNature.Remove(tree.Terrain, tree.Tree, out var prefab, out var pose, out var scale))
			{
				return;
			}
			double num = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.timeAsDouble);
			if (base.IsClient && !(num - tree.At >= 8.0) && flyingTrees.Count < 24)
			{
				Transform transform = BuildUprootedTreeVisual(prefab);
				if (!(transform == null))
				{
					transform.SetPositionAndRotation(pose.position, pose.rotation);
					transform.localScale = scale;
					flyingTrees.Add(new FlyingTree
					{
						Visual = transform,
						Start = pose,
						Scale = scale,
						At = tree.At,
						Phase = (float)tree.Tree * 1.73f
					});
				}
			}
		}

		private Transform BuildUprootedTreeVisual(GameObject prefab)
		{
			HashSet<Renderer> hashSet = new HashSet<Renderer>(prefab.GetComponentsInChildren<MeshRenderer>(includeInactive: true));
			LODGroup[] componentsInChildren = prefab.GetComponentsInChildren<LODGroup>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				LOD[] lODs = componentsInChildren[i].GetLODs();
				LOD[] array = lODs;
				for (int j = 0; j < array.Length; j++)
				{
					Renderer[] renderers = array[j].renderers;
					foreach (Renderer item in renderers)
					{
						hashSet.Remove(item);
					}
				}
				if (lODs.Length != 0)
				{
					Renderer[] renderers = lODs[Mathf.Min(1, lODs.Length - 1)].renderers;
					foreach (Renderer item2 in renderers)
					{
						hashSet.Add(item2);
					}
				}
			}
			GameObject gameObject = new GameObject("Uprooted " + prefab.name);
			gameObject.transform.SetParent(base.transform, worldPositionStays: false);
			foreach (Renderer item3 in hashSet)
			{
				if (!(item3 == null) && item3.enabled && item3.TryGetComponent<MeshFilter>(out var component) && !(component.sharedMesh == null))
				{
					GameObject obj = new GameObject(item3.name);
					obj.transform.SetParent(gameObject.transform, worldPositionStays: false);
					Matrix4x4 matrix4x = prefab.transform.worldToLocalMatrix * item3.transform.localToWorldMatrix;
					obj.transform.SetLocalPositionAndRotation(matrix4x.GetColumn(3), matrix4x.rotation);
					obj.transform.localScale = matrix4x.lossyScale;
					obj.AddComponent<MeshFilter>().sharedMesh = component.sharedMesh;
					MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
					meshRenderer.sharedMaterials = item3.sharedMaterials;
					meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
				}
			}
			return gameObject.transform;
		}

		private Vector3 ResolveFinalStormCourse(Vector3 current)
		{
			PhysicsPlayerController.CopySpawnedPlayers(cachedPlayers);
			PhysicsPlayerController physicsPlayerController = null;
			float num = float.PositiveInfinity;
			foreach (PhysicsPlayerController cachedPlayer in cachedPlayers)
			{
				if (!IsFinalStormCrew(cachedPlayer))
				{
					continue;
				}
				PlayerVitals component = cachedPlayer.GetComponent<PlayerVitals>();
				if (!(component == null) && !component.IsDowned && !component.IsDead)
				{
					float sqrMagnitude = Vector3.ProjectOnPlane(cachedPlayer.transform.position - current, Vector3.up).sqrMagnitude;
					if (!(sqrMagnitude >= num))
					{
						physicsPlayerController = cachedPlayer;
						num = sqrMagnitude;
					}
				}
			}
			if (physicsPlayerController == null)
			{
				return Vector3.zero;
			}
			Vector3 vector = ((physicsPlayerController.Body != null) ? (Vector3.ClampMagnitude(physicsPlayerController.Body.linearVelocity, 10f) * 0.35f) : Vector3.zero);
			Vector3 vector2 = Vector3.ProjectOnPlane(physicsPlayerController.transform.position + vector - current, Vector3.up);
			if (!(vector2.sqrMagnitude > 0.001f))
			{
				return Vector3.zero;
			}
			return vector2.normalized;
		}

		private bool IsFinalStormCrew(PhysicsPlayerController player)
		{
			if (player != null && player.IsSpawned && player.gameObject.scene == base.gameObject.scene)
			{
				return !player.IsDeveloperSpectator;
			}
			return false;
		}

		private void TickFinalStormServer(double now)
		{
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			if (now >= nextFinalCrewAuditAt)
			{
				nextFinalCrewAuditAt = now + 0.1;
				double num = ((activeServerDirector != null && activeServerDirector.DailyQuota.IsFinalStorm) ? activeServerDirector.DailyQuota.Elapsed(now) : (now - serverStartTime));
				PhysicsPlayerController.CopySpawnedPlayers(cachedPlayers);
				foreach (PhysicsPlayerController cachedPlayer in cachedPlayers)
				{
					if (!IsFinalStormCrew(cachedPlayer))
					{
						continue;
					}
					PlayerVitals component = cachedPlayer.GetComponent<PlayerVitals>();
					if (!(component == null) && !component.IsDowned && !component.IsDead)
					{
						float magnitude = Vector3.ProjectOnPlane(cachedPlayer.transform.position - base.transform.position, Vector3.up).magnitude;
						if (num >= 75.0 || (magnitude < 12f && !IsEligibleCrew(cachedPlayer)))
						{
							component.KillInstantlyServer();
						}
					}
				}
			}
			if (now < nextFinalDestructionAt)
			{
				return;
			}
			nextFinalDestructionAt = now + 0.4;
			if (finalNature == null)
			{
				return;
			}
			for (int i = 0; i < 2; i++)
			{
				if (!finalNature.TryChoose(base.transform.position, influenceRadius * 0.7f, out var terrainIndex, out var treeIndex))
				{
					break;
				}
				uprootedTrees.Add(new TornadoUprootedTree
				{
					Terrain = terrainIndex,
					Tree = treeIndex,
					At = now
				});
			}
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
		private void EmitStrippedPiecesRpc(Vector3 position, SearchPileMode mode)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Server
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(3124791088u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in position);
				bufferWriter.WriteValueSafe(in mode, default(FastBufferWriter.ForEnums));
				__endSendRpc(ref bufferWriter, 3124791088u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				bool flag = SearchPileModes.UsesMeshPile(mode);
				if (strippedPieces == null)
				{
					GameObject gameObject = new GameObject("Tornado stripped pile pieces");
					gameObject.transform.SetParent(base.transform, worldPositionStays: false);
					strippedPieces = gameObject.AddComponent<ParticleSystem>();
					ParticleSystem.MainModule main = strippedPieces.main;
					main.playOnAwake = false;
					main.loop = false;
					main.maxParticles = 192;
					main.simulationSpace = ParticleSystemSimulationSpace.World;
					main.startSize3D = true;
					main.startRotation3D = true;
					main.gravityModifier = -0.15f;
					ParticleSystem.EmissionModule emission = strippedPieces.emission;
					emission.enabled = false;
					ParticleSystem.ShapeModule shape = strippedPieces.shape;
					shape.enabled = false;
					ParticleSystemRenderer component = strippedPieces.GetComponent<ParticleSystemRenderer>();
					component.renderMode = ParticleSystemRenderMode.Mesh;
					component.mesh = (flag ? SearchPileVisuals.MeshFor(mode, goal: false) : HayStrandVisualResources.UnitStraw);
					component.sharedMaterial = (flag ? SearchPileVisuals.MaterialFor(mode, goal: false) : HayStrandVisualResources.HayMaterial);
					component.shadowCastingMode = ShadowCastingMode.Off;
				}
				for (int i = 0; i < (flag ? 6 : 36); i++)
				{
					ParticleSystem.EmitParams emitParams = new ParticleSystem.EmitParams
					{
						position = position + UnityEngine.Random.insideUnitSphere * 2f,
						velocity = (base.transform.position - position).normalized * 13f + Vector3.up * UnityEngine.Random.Range(8f, 14f),
						startLifetime = 2.8f,
						startSize3D = (flag ? (Vector3.one * 0.28f) : new Vector3(0.045f, 0.045f, UnityEngine.Random.Range(0.4f, 0.8f))),
						rotation3D = UnityEngine.Random.insideUnitSphere * 180f,
						startColor = Color.white
					};
					HayVisualBudget.Emit(strippedPieces, emitParams, 1);
				}
				if (!strippedPieces.isPlaying)
				{
					strippedPieces.Play();
				}
			}
		}

		private void UpdateFinalStormPresentation()
		{
			if (!IsFinalStorm || base.NetworkManager == null)
			{
				return;
			}
			double time = base.NetworkManager.ServerTime.Time;
			for (int num = flyingTrees.Count - 1; num >= 0; num--)
			{
				FlyingTree flyingTree = flyingTrees[num];
				float num2 = Mathf.Max(0f, (float)(time - flyingTree.At));
				if (num2 >= 8f || flyingTree.Visual == null)
				{
					if (flyingTree.Visual != null)
					{
						UnityEngine.Object.Destroy(flyingTree.Visual.gameObject);
					}
					flyingTrees.RemoveAt(num);
				}
				else
				{
					float t = Mathf.SmoothStep(0f, 1f, num2 / 2f);
					float f = flyingTree.Phase + num2 * 1.4f;
					Vector3 b = base.transform.position + new Vector3(Mathf.Cos(f) * 9f, 4f + num2 * 5f, Mathf.Sin(f) * 9f);
					flyingTree.Visual.position = Vector3.Lerp(flyingTree.Start.position, b, t);
					flyingTree.Visual.rotation = flyingTree.Start.rotation * Quaternion.Euler(num2 * 67f, num2 * 55f, num2 * 81f);
					flyingTree.Visual.localScale = flyingTree.Scale * (1f - Mathf.SmoothStep(0f, 1f, (num2 - 6.5f) / 1.5f));
				}
			}
		}

		private void DisposeFinalStormPresentation()
		{
			if (uprootedTrees != null)
			{
				uprootedTrees.OnListChanged -= OnUprootedTreeChanged;
			}
			finalNature?.Restore();
			finalNature = null;
			foreach (FlyingTree flyingTree in flyingTrees)
			{
				if (flyingTree.Visual != null)
				{
					UnityEngine.Object.Destroy(flyingTree.Visual.gameObject);
				}
			}
			flyingTrees.Clear();
		}

		private void RefreshStormPropBudget(Vector3 centre)
		{
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			for (int num = stormDrones.Count - 1; num >= 0; num--)
			{
				if (stormDrones[num] == null || !stormDrones[num].IsSpawned || stormDrones[num].Automation.Phase != 5)
				{
					stormDrones.RemoveAt(num);
				}
			}
			for (int num2 = cachedBodies.Count - 1; num2 >= 0; num2--)
			{
				StormPhysicsBody stormPhysicsBody = cachedBodies[num2];
				if (stormPhysicsBody.Body == null || stormPhysicsBody.Body.IsSleeping() || !IsEligibleStormProp(stormPhysicsBody.Item, stormPhysicsBody.Wheelbarrow, stormPhysicsBody.Grabbable))
				{
					cachedBodies.RemoveAt(num2);
				}
			}
			StormPhysicsRegistry.CopyActiveBodyMetadata(stormPropCandidates);
			int count = stormPropCandidates.Count;
			for (int i = 0; i < Mathf.Min(count, 128); i++)
			{
				if (stormPropCursor >= count)
				{
					stormPropCursor = 0;
				}
				StormPhysicsBody item = stormPropCandidates[stormPropCursor++];
				if (item.Body == null || item.Player != null || item.Ragdoll != null)
				{
					continue;
				}
				if (item.Item is HayInventoryWorldItem { Tool: HayTool.Drone, ToolActive: not false } hayInventoryWorldItem)
				{
					if (!(activeServerDirector == null) && stormDrones.Count < 4 && hayInventoryWorldItem.Automation.Phase != 5)
					{
						Vector3 vector = activeServerDirector.DroneStormPosition(hayInventoryWorldItem);
						if (WithinStormPropRange(vector, centre) && (IsFinalStorm || !IsShelteredByObstacle(vector, hayInventoryWorldItem.transform, item.Body)) && activeServerDirector.TryCaptureTornadoDroneServer(hayInventoryWorldItem, centre))
						{
							stormDrones.Add(hayInventoryWorldItem);
						}
					}
				}
				else
				{
					if (cachedBodies.Count >= 12 || !WithinStormPropRange(item.Body.worldCenterOfMass, centre) || !IsEligibleStormProp(item.Item, item.Wheelbarrow, item.Grabbable) || (item.Hay != null && item.Hay.IsSecuredAsCargo) || (item.Body.isKinematic && (item.Hay == null || !item.Hay.IsWorldPickup)))
					{
						continue;
					}
					bool flag = false;
					foreach (StormPhysicsBody cachedBody in cachedBodies)
					{
						if (cachedBody.Body == item.Body)
						{
							flag = true;
							break;
						}
					}
					if (!flag && (IsFinalStorm || !IsBodySheltered(activeServerDirector, item.Body)))
					{
						cachedBodies.Add(item);
					}
				}
			}
		}

		private bool WithinStormPropRange(Vector3 point, Vector3 centre)
		{
			if (Vector3.ProjectOnPlane(point - centre, Vector3.up).sqrMagnitude <= influenceRadius * influenceRadius && point.y >= centre.y - 4f)
			{
				return point.y <= centre.y + 78f + 8f;
			}
			return false;
		}

		public void ConfigureServer(Vector3 start, Vector3 end, uint seed)
		{
			pathStart = start;
			pathEnd = end;
			meanderSeed = seed;
			pathDuration = Vector3.Distance(start, end) / Mathf.Max(0.5f, travelSpeed);
			stormBound = false;
			serverConfigured = true;
		}

		public void ConfigureStormServer(Vector3 center, float roamRadius, uint seed)
		{
			ConfigureStormServer(center, roamRadius, seed, null);
		}

		public void ConfigureStormServer(Vector3 center, float roamRadius, uint seed, Vector3? entryPosition)
		{
			ConfigureStormServer(center, roamRadius, seed, entryPosition, finalStorm: false);
		}

		public void ConfigureStormServer(Vector3 center, float roamRadius, uint seed, Vector3? entryPosition, bool finalStorm)
		{
			networkFinalStorm.Value = false;
			gnomePrankStorm = !finalStorm && WeatherHazardDirector.Active != null && WeatherHazardDirector.Active.ActiveNeedleStormIndex == 1000001;
			followsGiftPlayer |= !finalStorm && WeatherHazardDirector.Active != null && WeatherHazardDirector.Active.ChatStormRunning;
			stormRoamCenter = center;
			stormRoamRadius = Mathf.Max(8f, roamRadius);
			meanderSeed = ((seed == 0) ? 1u : seed);
			hasStormEntryPosition = entryPosition.HasValue && IsFiniteVector(entryPosition.Value);
			stormEntryPosition = (hasStormEntryPosition ? entryPosition.Value : Vector3.zero);
			influenceRadius = Mathf.Max(influenceRadius, 46f);
			swirlAcceleration = Mathf.Max(swirlAcceleration, 72f);
			inwardAcceleration = Mathf.Max(inwardAcceleration, 64f);
			liftAcceleration = Mathf.Max(liftAcceleration, 52f);
			propSpeedCap = Mathf.Max(propSpeedCap, 40f);
			airborneThrowAcceleration = Mathf.Max(airborneThrowAcceleration, 96f);
			crewDriftSpeed = Mathf.Max(crewDriftSpeed, 12f);
			if (gnomePrankStorm)
			{
				influenceRadius = 14f;
				crewDriftSpeed = 2.2f;
				swirlAcceleration *= 0.25f;
				inwardAcceleration *= 0.25f;
				liftAcceleration = 0f;
			}
			CacheStormDomeBoundary();
			CachePlayAreaBoundary();
			stormBound = true;
			stormChaseTarget = null;
			nextStormTargetReviewAt = 0f;
			stormCourseHeading = Vector3.zero;
			stormCourseTurnRate = 0f;
			stormTravelSpeed = 0f;
			stormCourseReady = false;
			stormApproachInterrupted = false;
			stormLastPlayerPosition = center;
			stormHunt = new TornadoHuntCycle(meanderSeed);
			Vector3[] obstacles = new Vector3[1] { stormRoamCenter };
			float[] radii = new float[1] { stormDomeExclusionRadius };
			stormNavigation = new TornadoHuntRoute(playAreaCenter, Mathf.Max(12f, playAreaRadius - 2f - 1f), obstacles, radii);
			stormRoute.Clear();
			serverConfigured = true;
		}

		public override void OnNetworkSpawn()
		{
			localPresentationStartedAt = Time.unscaledTime;
			localDissipationStartedAt = (networkDissipating.Value ? Time.unscaledTime : (-1f));
			NetworkVariable<bool> networkVariable = networkDissipating;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleDissipatingChanged));
			ActiveTornado = this;
			if (base.IsServer)
			{
				ActiveServerTornado = this;
			}
			if (base.IsServer && serverConfigured)
			{
				NetworkManager singleton = NetworkManager.Singleton;
				serverStartTime = ((singleton != null) ? singleton.ServerTime.Time : 0.0);
				Vector3 vector = ((!stormBound) ? pathStart : (hasStormEntryPosition ? stormEntryPosition : ResolveProtectedStormPosition(EvaluateStormPosition(stormRoamCenter, stormRoamRadius, 0f, meanderSeed))));
				base.transform.position = (stormBound ? ResolveGroundedStormPosition(vector) : vector);
				if (!stormBound)
				{
					GroundTransform();
				}
			}
			if (Application.isPlaying && !visualsBuilt)
			{
				visualsBuilt = true;
				BuildFunnelVisuals();
			}
			InitializeFinalStormPresentation();
			AudioClip audioClip = Resources.Load<AudioClip>("FullGameTools/Audio/TornadoMusic/TornadoMusic");
			if (audioClip != null)
			{
				eventMusic = base.gameObject.AddComponent<AudioSource>();
				eventMusic.playOnAwake = false;
				eventMusic.spatialBlend = 0f;
				eventMusic.loop = true;
				eventMusic.clip = global::RecoveryAudio.Resolve(audioClip);
				eventMusic.volume = 0f;
				eventMusic.Play();
			}
		}

		public override void OnNetworkDespawn()
		{
			if (eventMusic != null)
			{
				eventMusic.Stop();
				UnityEngine.Object.Destroy(eventMusic);
				eventMusic = null;
			}
			DisposeFinalStormPresentation();
			NetworkVariable<bool> networkVariable = networkDissipating;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandleDissipatingChanged));
			capturedHay.Clear();
			capturedHayKeys.Clear();
			cachedBodies.Clear();
			stormDrones.Clear();
			stormPropCandidates.Clear();
			if ((object)ActiveTornado == this)
			{
				ActiveTornado = null;
			}
			if ((object)ActiveServerTornado == this)
			{
				ActiveServerTornado = null;
			}
			base.OnNetworkDespawn();
		}

		public override void OnDestroy()
		{
			DisposeFinalStormPresentation();
			uprootedTrees?.Dispose();
			if ((object)ActiveTornado == this)
			{
				ActiveTornado = null;
			}
			if ((object)ActiveServerTornado == this)
			{
				ActiveServerTornado = null;
			}
			base.OnDestroy();
		}

		private void Update()
		{
			float deltaTime = Time.deltaTime;
			UpdateSmoothedPresentationPosition(deltaTime);
			float presentationStrength = PresentationStrength01;
			if (eventMusic != null)
			{
				eventMusic.volume = MusicVolumePlayback.ResolveSourceVolume(0.48f) * presentationStrength * RecoveryGiftSound.TornadoMix;
			}
			GameplayCameraShake.Sustain(GetInstanceID(), base.transform.position, 65f, presentationStrength * 0.8f);
			if (outerFunnelVisual != null)
			{
				outerFunnelVisual.Rotate(Vector3.up, 34f * deltaTime, Space.Self);
				float num = 1f + Mathf.Sin(Time.time * 1.35f) * 0.035f;
				float num2 = Mathf.Lerp(0.08f, 1f, presentationStrength);
				outerFunnelVisual.localScale = new Vector3(num * num2, Mathf.Lerp(0.04f, 1f, presentationStrength), num * num2);
			}
			if (innerFunnelVisual != null)
			{
				innerFunnelVisual.Rotate(Vector3.up, -58f * deltaTime, Space.Self);
				float num3 = 0.58f + Mathf.Sin(Time.time * 1.8f + 1.2f) * 0.025f;
				float num4 = Mathf.Lerp(0.06f, 1f, presentationStrength);
				innerFunnelVisual.localScale = new Vector3(num3 * num4, Mathf.Lerp(0.03f, 0.92f, presentationStrength), num3 * num4);
			}
			for (int i = 0; i < presentationSystems.Length; i++)
			{
				ParticleSystem particleSystem = presentationSystems[i];
				if (!(particleSystem == null))
				{
					ParticleSystem.EmissionModule emission = particleSystem.emission;
					emission.rateOverTimeMultiplier = presentationStrength;
				}
			}
			UpdateGroundDustPresentation(deltaTime);
			UpdateNatureDebrisPresentation(presentationStrength);
			UpdateFinalStormPresentation();
		}

		private void UpdateSmoothedPresentationPosition(float deltaTime)
		{
			if (!(presentationRoot == null))
			{
				Vector3 position = base.transform.position;
				if (!presentationPositionInitialized || !IsFiniteVector(presentationWorldPosition))
				{
					presentationWorldPosition = position;
					presentationPositionInitialized = true;
				}
				else
				{
					presentationWorldPosition = StepStormPosition(presentationWorldPosition, position, IsFinalStorm ? 16f : 11f, deltaTime);
				}
				presentationRoot.position = presentationWorldPosition;
			}
		}

		private static bool IsFiniteVector(Vector3 value)
		{
			if (float.IsFinite(value.x) && float.IsFinite(value.y))
			{
				return float.IsFinite(value.z);
			}
			return false;
		}

		private void FixedUpdate()
		{
			if (!base.IsSpawned || !base.IsServer || !serverConfigured)
			{
				return;
			}
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null)
			{
				return;
			}
			float num = Mathf.Max(0f, (float)(singleton.ServerTime.Time - serverStartTime));
			if (stormBound)
			{
				WeatherHazardDirector active = WeatherHazardDirector.Active;
				if (active == null || !active.CombinedStormActive)
				{
					BeginDissipationServer();
				}
				if (followsGiftPlayer)
				{
					if (!networkDissipating.Value) FollowGiftPlayer(singleton);
				}
				else
				{
					Vector3 position = base.transform.position;
					Vector3 desired = (IsFinalStorm ? ResolveFinalStormCourse(position) : ResolveStormCourse(position));
					stormCourseHeading = StepStormCourseHeading(stormCourseHeading, desired, ref stormCourseTurnRate, Time.fixedDeltaTime);
					float num2 = ((networkDissipating.Value || !(desired.sqrMagnitude > 0.001f)) ? 0f : (IsFinalStorm ? 13.5f : (stormHunt.Speed * (gnomePrankStorm ? 0.65f : 1f))));
					if (!IsFinalStorm && stormRoute.Count > 0)
					{
						float magnitude = Vector3.ProjectOnPlane(stormRoute[stormRoute.Count - 1] - position, Vector3.up).magnitude;
						num2 = Mathf.Min(num2, Mathf.Max(0f, magnitude - 1.5f) * 2f);
					}
					stormTravelSpeed = TornadoHuntCycle.StepSpeed(stormTravelSpeed, num2, Vector3.Dot(stormCourseHeading, desired.normalized), Time.fixedDeltaTime);
					Vector3 desired2 = position + stormCourseHeading * (stormTravelSpeed * Time.fixedDeltaTime);
					if (!IsFinalStorm)
					{
						desired2 = ResolveProtectedStormPosition(desired2);
					}
					desired2 = StepStormPosition(position, desired2, stormTravelSpeed, Time.fixedDeltaTime);
					base.transform.position = ResolveGroundedStormPosition(desired2);
				}
			}
			else
			{
				float num3 = ((pathDuration > 0f) ? (num / pathDuration) : 1f);
				if (num3 >= 1f)
				{
					ClearAllCapturedHayServer();
					RuntimeNetworkSpawner.DespawnServer(base.NetworkObject);
					return;
				}
				if (followsGiftPlayer) FollowGiftPlayer(singleton);
				else
				{
					Vector3 vector = Vector3.Lerp(pathStart, pathEnd, num3);
					Vector3 normalized = (pathEnd - pathStart).normalized;
					Vector3 vector2 = Vector3.Cross(Vector3.up, normalized);
					float num4 = (Mathf.PerlinNoise(meanderSeed % 1024, num * 0.07f) - 0.5f) * 2f;
					base.transform.position = vector + vector2 * (num4 * meanderAmplitude);
				}
			}
			if (!stormBound)
			{
				GroundTransform();
			}
			if (networkDissipating.Value)
			{
				if (ReadyToDespawnServer)
				{
					RuntimeNetworkSpawner.DespawnServer(base.NetworkObject);
				}
				return;
			}
			ApplyForcesServer(base.transform.position, singleton.ServerTime.Time, PresentationStrength01);
			if (IsFinalStorm)
			{
				TickFinalStormServer(singleton.ServerTime.Time);
			}
		}

		public void BeginDissipationServer()
		{
			if (base.IsServer && !networkDissipating.Value)
			{
				ClearAllCapturedHayServer();
				networkDissipating.Value = true;
				localDissipationStartedAt = Time.unscaledTime;
			}
		}

		private void FollowGiftPlayer(NetworkManager manager)
		{
			var owner = manager.LocalClient?.PlayerObject;
			if (!owner) return;
			if (!stormChaseTarget || stormChaseTarget.gameObject != owner.gameObject)
			{
				stormChaseTarget = owner.GetComponent<PhysicsPlayerController>();
				giftPlayerRagdoll = owner.GetComponent<CrewRagdoll>();
			}
			if (!stormChaseTarget) return;
			if (giftFilm && giftFilm.HoldingCentre) return;
			Vector3 target = stormChaseTarget.IsRagdollActive && giftPlayerRagdoll && giftPlayerRagdoll.HipsBody
				? giftPlayerRagdoll.HipsBody.position : stormChaseTarget.transform.position;
			target.y = transform.position.y;
			transform.position = ResolveGroundedStormPosition(StepStormPosition(transform.position, target, 11f, Time.fixedDeltaTime));
		}

		private Vector3 ResolveStormCourse(Vector3 current)
		{
			if (!stormCourseReady)
			{
				PrepareStormHuntLeg(current, stormHunt.Phase == TornadoHuntPhase.Approach);
				stormCourseReady = true;
				Vector3 vector = ((stormRoute.Count > 0) ? (stormRoute[0] - current) : (stormRoamCenter - current));
				stormCourseHeading = Vector3.ProjectOnPlane(vector, Vector3.up).normalized;
			}
			bool flag = stormRoute.Count > 0 && Vector3.ProjectOnPlane(stormRoute[stormRoute.Count - 1] - current, Vector3.up).sqrMagnitude < 16f;
			bool flag2 = stormHunt.Phase == TornadoHuntPhase.WarningDrift;
			if (stormHunt.Step(Time.fixedDeltaTime, flag || stormApproachInterrupted))
			{
				if (flag2)
				{
					PrepareStormHuntLeg(current, approach: true);
				}
				if (stormHunt.Phase == TornadoHuntPhase.PauseAfterApproach)
				{
					PrepareStormHuntLeg(current, approach: false);
				}
				if (stormHunt.Phase == TornadoHuntPhase.PauseBeforeApproach)
				{
					PrepareStormHuntLeg(current, approach: true);
				}
			}
			if (Time.unscaledTime >= nextStormTargetReviewAt)
			{
				nextStormTargetReviewAt = Time.unscaledTime + 0.5f;
				if (stormHunt.Phase == TornadoHuntPhase.Approach)
				{
					bool flag3 = stormChaseTarget != null;
					ReviewStormTarget(current, !flag3);
					if (flag3 && stormChaseTarget == null)
					{
						stormApproachInterrupted = true;
					}
					if (stormChaseTarget != null)
					{
						stormLastPlayerPosition = stormChaseTarget.transform.position;
						stormHuntGoal = ResolvePlayerHuntGoal(current, stormChaseTarget);
					}
				}
			}
			if (Time.unscaledTime >= nextStormRouteAt && Vector3.ProjectOnPlane(stormHuntGoal - stormRoutedGoal, Vector3.up).sqrMagnitude >= 9f)
			{
				RebuildStormRoute(current);
			}
			if (stormRoute.Count == 0)
			{
				return Vector3.zero;
			}
			for (int num = stormRoute.Count - 1; num > stormRouteIndex; num--)
			{
				if (stormNavigation.IsSegmentClear(current, stormRoute[num]))
				{
					stormRouteIndex = num;
					break;
				}
			}
			while (stormRouteIndex < stormRoute.Count - 1 && Vector3.ProjectOnPlane(stormRoute[stormRouteIndex] - current, Vector3.up).sqrMagnitude < 4f && stormNavigation.IsSegmentClear(current, stormRoute[stormRouteIndex + 1]))
			{
				stormRouteIndex++;
			}
			Vector3 vector2 = Vector3.ProjectOnPlane(stormRoute[stormRouteIndex] - current, Vector3.up);
			if (!(vector2.sqrMagnitude < 0.01f))
			{
				return vector2.normalized;
			}
			return Vector3.zero;
		}

		private void PrepareStormHuntLeg(Vector3 current, bool approach)
		{
			stormApproachInterrupted = false;
			if (approach)
			{
				ReviewStormTarget(current, allowSwitch: true);
				if (stormChaseTarget != null)
				{
					stormLastPlayerPosition = stormChaseTarget.transform.position;
					stormHuntGoal = ResolvePlayerHuntGoal(current, stormChaseTarget);
					RebuildStormRoute(current);
					return;
				}
			}
			float side = (((((int)meanderSeed + stormHunt.Pass) & 1) == 0) ? 1f : (-1f));
			stormNavigation.BuildReposition(current, stormLastPlayerPosition, stormCourseHeading, side, stormRoute);
			stormRouteIndex = 0;
			stormHuntGoal = ((stormRoute.Count > 0) ? stormRoute[stormRoute.Count - 1] : current);
			stormRoutedGoal = stormHuntGoal;
			nextStormRouteAt = Time.unscaledTime + 0.75f;
		}

		private Vector3 ResolvePlayerHuntGoal(Vector3 current, PhysicsPlayerController player)
		{
			return ResolvePursuitGoal(current, player.transform.position, (player.Body != null) ? player.Body.linearVelocity : Vector3.zero, stormRoamCenter, stormDomeRadius, stormDomeExclusionRadius, ((meanderSeed & 1) == 0) ? 1f : (-1f));
		}

		internal static Vector3 ResolvePursuitGoal(Vector3 current, Vector3 player, Vector3 velocity, Vector3 domeCenter, float domeRadius, float exclusionRadius, float orbitSign)
		{
			if (Vector3.ProjectOnPlane(player - domeCenter, Vector3.up).sqrMagnitude <= (domeRadius + 0.5f) * (domeRadius + 0.5f))
			{
				Vector3 vector = Vector3.ProjectOnPlane(current - domeCenter, Vector3.up);
				if (vector.sqrMagnitude < 0.001f)
				{
					vector = Vector3.right;
				}
				return domeCenter + Quaternion.Euler(0f, 30f * Mathf.Sign(orbitSign), 0f) * vector.normalized * (exclusionRadius + 6f);
			}
			return player + Vector3.ClampMagnitude(Vector3.ProjectOnPlane(velocity, Vector3.up), 7f) * 0.6f;
		}

		private void RebuildStormRoute(Vector3 current)
		{
			stormNavigation.Build(current, stormHuntGoal, stormRoute);
			stormRouteIndex = 0;
			stormRoutedGoal = stormHuntGoal;
			nextStormRouteAt = Time.unscaledTime + 0.75f;
		}

		private void ReviewStormTarget(Vector3 current, bool allowSwitch)
		{
			PhysicsPlayerController.CopySpawnedPlayers(cachedPlayers);
			PhysicsPlayerController physicsPlayerController = null;
			float num = float.PositiveInfinity;
			float currentDistanceSquared = float.PositiveInfinity;
			bool flag = false;
			foreach (PhysicsPlayerController cachedPlayer in cachedPlayers)
			{
				if (cachedPlayer == null || !cachedPlayer.IsSpawned || cachedPlayer.Body == null || cachedPlayer.IsDeveloperSpectator || cachedPlayer.IsCollapsed || cachedPlayer.IsRagdollActive)
				{
					continue;
				}
				PlayerVitals component = cachedPlayer.GetComponent<PlayerVitals>();
				if ((!(component != null) || (!component.IsDowned && !component.IsDead)) && (!crewReleaseImmunityUntil.TryGetValue(cachedPlayer.NetworkObjectId, out var value) || !(base.NetworkManager != null) || !(base.NetworkManager.ServerTime.Time < value)))
				{
					float sqrMagnitude = Vector3.ProjectOnPlane(cachedPlayer.transform.position - current, Vector3.up).sqrMagnitude;
					if (cachedPlayer == stormChaseTarget)
					{
						flag = true;
						currentDistanceSquared = sqrMagnitude;
					}
					if (!(sqrMagnitude >= num))
					{
						physicsPlayerController = cachedPlayer;
						num = sqrMagnitude;
					}
				}
			}
			if (!allowSwitch)
			{
				if (!flag)
				{
					stormChaseTarget = null;
				}
			}
			else if (ShouldSwitchStormTarget(flag, Time.unscaledTime - stormTargetAcquiredAt, currentDistanceSquared, num))
			{
				if (stormChaseTarget != physicsPlayerController)
				{
					stormTargetAcquiredAt = Time.unscaledTime;
				}
				stormChaseTarget = physicsPlayerController;
			}
		}

		internal static bool ShouldSwitchStormTarget(bool currentExposed, float heldSeconds, float currentDistanceSquared, float nearestDistanceSquared)
		{
			if (currentExposed)
			{
				if (heldSeconds >= 8f)
				{
					return nearestDistanceSquared < currentDistanceSquared * 0.64f;
				}
				return false;
			}
			return true;
		}

		internal static Vector3 StepStormCourseHeading(Vector3 heading, Vector3 desired, ref float turnRate, float deltaTime)
		{
			heading = Vector3.ProjectOnPlane(heading, Vector3.up);
			desired = Vector3.ProjectOnPlane(desired, Vector3.up);
			if (heading.sqrMagnitude < 0.0001f)
			{
				heading = Vector3.forward;
			}
			heading.Normalize();
			if (desired.sqrMagnitude < 0.0001f)
			{
				desired = heading;
			}
			float num = Mathf.Max(0f, deltaTime);
			float target = Mathf.Clamp(Vector3.SignedAngle(heading, desired.normalized, Vector3.up) * 1.2f, -28f, 28f);
			turnRate = Mathf.MoveTowards(turnRate, target, 18f * num);
			return (Quaternion.Euler(0f, turnRate * num, 0f) * heading).normalized;
		}

		private void HandleDissipatingChanged(bool _, bool current)
		{
			localDissipationStartedAt = (current ? Time.unscaledTime : (-1f));
		}

		internal static float ResolvePresentationStrength(float now, float formedAt, float dissipatingAt, bool dissipating)
		{
			float num = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((now - formedAt) / 11f));
			if (!dissipating)
			{
				return num;
			}
			float num2 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((now - dissipatingAt) / 8f));
			return num * num2;
		}

		private void GroundTransform()
		{
			Vector3 position = base.transform.position;
			if (TerrainSandService.TryGetTerrainHeight(position, out var height))
			{
				position.y = height;
			}
			base.transform.position = position;
		}

		public static Vector3 StepStormPosition(Vector3 current, Vector3 desired, float maximumSpeed, float deltaTime)
		{
			if (!float.IsFinite(current.x) || !float.IsFinite(current.y) || !float.IsFinite(current.z))
			{
				return desired;
			}
			float num = Mathf.Max(0f, maximumSpeed) * Mathf.Max(0f, deltaTime);
			Vector2 current2 = new Vector2(current.x, current.z);
			Vector2 target = new Vector2(desired.x, desired.z);
			Vector2 vector = Vector2.MoveTowards(current2, target, num);
			float y = Mathf.MoveTowards(current.y, desired.y, num);
			return new Vector3(vector.x, y, vector.y);
		}

		public static Vector3 EnsureMinimumStormPlanarTravel(Vector3 current, Vector3 candidate, Vector3 orbitCenter, uint seed, float minimumSpeed, float deltaTime)
		{
			float num = Mathf.Max(0f, minimumSpeed) * Mathf.Max(0f, deltaTime);
			if (num <= 0f)
			{
				return candidate;
			}
			Vector3 vector = Vector3.ProjectOnPlane(candidate - current, Vector3.up);
			if (vector.sqrMagnitude >= num * num)
			{
				return candidate;
			}
			Vector3 vector2 = vector;
			if (vector2.sqrMagnitude < 1E-06f)
			{
				Vector3 vector3 = Vector3.ProjectOnPlane(current - orbitCenter, Vector3.up);
				if (vector3.sqrMagnitude < 1E-06f)
				{
					vector3 = Vector3.right;
				}
				float num2 = (((seed & 0x10000) == 0) ? 1f : (-1f));
				vector2 = Vector3.Cross(Vector3.up, vector3.normalized) * num2;
			}
			vector2.Normalize();
			Vector3 result = current + vector2 * num;
			result.y = candidate.y;
			return result;
		}

		private Vector3 ResolveGroundedStormPosition(Vector3 position)
		{
			if (TerrainSandService.TryGetTerrainHeight(position, out var height))
			{
				position.y = height;
			}
			return position;
		}

		private void CacheStormDomeBoundary()
		{
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			stormDomeRadius = ((activeServerDirector != null) ? activeServerDirector.DomeRadius : Mathf.Max(6f, stormRoamRadius * 0.35f));
			stormDomeExclusionRadius = stormDomeRadius + 6f;
		}

		private void CachePlayAreaBoundary()
		{
			hasPlayAreaBoundary = false;
			playAreaCenter = stormRoamCenter;
			playAreaRadius = Mathf.Max(24f, stormRoamRadius + 20f);
			GameObject gameObject = GameObject.Find("Play Area Fence");
			if (gameObject == null)
			{
				hasPlayAreaBoundary = true;
				return;
			}
			Transform transform = gameObject.transform;
			playAreaCenter = transform.position;
			float num = float.PositiveInfinity;
			Collider[] componentsInChildren = transform.GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider collider in componentsInChildren)
			{
				if (!(collider == null) && collider.name.Contains("Fence Safety Wall"))
				{
					float magnitude = Vector3.ProjectOnPlane(collider.bounds.center - playAreaCenter, Vector3.up).magnitude;
					if (magnitude > 1f)
					{
						num = Mathf.Min(num, magnitude);
					}
				}
			}
			if (float.IsFinite(num))
			{
				playAreaRadius = num;
			}
			hasPlayAreaBoundary = true;
		}

		private Vector3 ResolveProtectedStormPosition(Vector3 desired)
		{
			Vector3 vector = Vector3.ProjectOnPlane(desired - stormRoamCenter, Vector3.up);
			if (vector.sqrMagnitude < stormDomeExclusionRadius * stormDomeExclusionRadius)
			{
				Vector3 vector2 = ((vector.sqrMagnitude > 0.001f) ? vector.normalized : Vector3.right);
				desired = stormRoamCenter + vector2 * stormDomeExclusionRadius;
			}
			if (hasPlayAreaBoundary)
			{
				Vector3 vector3 = Vector3.ProjectOnPlane(desired - playAreaCenter, Vector3.up);
				float num = Mathf.Max(8f, playAreaRadius - 2f);
				if (vector3.sqrMagnitude > num * num)
				{
					Vector3 vector4 = ((vector3.sqrMagnitude > 0.001f) ? vector3.normalized : Vector3.right);
					desired = playAreaCenter + vector4 * num;
				}
			}
			return desired;
		}

		public static Vector3 EvaluateStormPosition(Vector3 center, float roamRadius, float elapsedSeconds, uint seed)
		{
			roamRadius = Mathf.Max(0f, roamRadius);
			elapsedSeconds = Mathf.Max(0f, elapsedSeconds);
			float num = (float)(seed & 0xFFFF) / 65535f * MathF.PI * 2f;
			float num2 = (((seed & 0x10000) == 0) ? 1f : (-1f));
			float num3 = elapsedSeconds * 0.052f * num2 + num;
			float num4 = 0.905f + Mathf.Sin(num3 * 1.7f + 0.4f) * 0.008f + Mathf.Sin(num3 * 0.63f - 1.1f) * 0.004f;
			float num5 = Mathf.Sin(num3 * 2.2f + 0.8f) * 0.09f;
			float f = num3 + num5;
			Vector2 vector = new Vector2(Mathf.Cos(f), Mathf.Sin(f)) * (roamRadius * num4);
			return center + new Vector3(vector.x, 0f, vector.y);
		}

		public static Vector3 ResolveBorderSafeReleaseDirection(Vector3 tornadoCenter, Vector3 preferredDirection, Vector3 boundaryCenter, float boundaryRadius, float guardDistance)
		{
			Vector3 result = Vector3.ProjectOnPlane(preferredDirection, Vector3.up);
			if (result.sqrMagnitude < 0.0001f)
			{
				result = Vector3.right;
			}
			result.Normalize();
			if (boundaryRadius <= 0f || guardDistance <= 0f)
			{
				return result;
			}
			Vector3 vector = Vector3.ProjectOnPlane(tornadoCenter - boundaryCenter, Vector3.up);
			if (boundaryRadius - vector.magnitude > guardDistance || vector.sqrMagnitude < 0.0001f)
			{
				return result;
			}
			return -vector.normalized;
		}

		public static bool IsOutsidePlayableArea(Vector3 worldPosition, Vector3 boundaryCenter, float boundaryRadius, float inset)
		{
			if (!IsFiniteVector(worldPosition) || !IsFiniteVector(boundaryCenter))
			{
				return true;
			}
			if (!float.IsFinite(boundaryRadius) || boundaryRadius <= 0f)
			{
				return false;
			}
			float num = Mathf.Max(1f, boundaryRadius - Mathf.Max(0f, inset));
			return Vector3.ProjectOnPlane(worldPosition - boundaryCenter, Vector3.up).sqrMagnitude > num * num;
		}

		public static bool IsBeyondRecoveryBoundary(Vector3 worldPosition, Vector3 boundaryCenter, float boundaryRadius, float outwardMargin)
		{
			if (!IsFiniteVector(worldPosition) || !IsFiniteVector(boundaryCenter))
			{
				return true;
			}
			if (!float.IsFinite(boundaryRadius) || boundaryRadius <= 0f)
			{
				return false;
			}
			float num = boundaryRadius + Mathf.Max(0f, outwardMargin);
			return Vector3.ProjectOnPlane(worldPosition - boundaryCenter, Vector3.up).sqrMagnitude > num * num;
		}

		public static Vector3 ApplyPlayAreaReturnAcceleration(Vector3 requestedAcceleration, Vector3 worldPosition, Vector3 velocity, Vector3 boundaryCenter, float boundaryRadius, float inset, float returnBand)
		{
			if (!IsFiniteVector(requestedAcceleration) || !IsFiniteVector(worldPosition) || !IsFiniteVector(velocity) || !IsFiniteVector(boundaryCenter) || !float.IsFinite(boundaryRadius) || boundaryRadius <= 0f)
			{
				return Vector3.zero;
			}
			Vector3 vector = Vector3.ProjectOnPlane(worldPosition - boundaryCenter, Vector3.up);
			float magnitude = vector.magnitude;
			if (magnitude <= 0.001f)
			{
				return requestedAcceleration;
			}
			float num = Mathf.Max(1f, boundaryRadius - Mathf.Max(0f, inset));
			float num2 = Mathf.Clamp(returnBand, 0.25f, num);
			float num3 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(num - num2, num, magnitude));
			if (num3 <= 0f)
			{
				return requestedAcceleration;
			}
			Vector3 vector2 = vector / magnitude;
			Vector3 vector3 = requestedAcceleration;
			float num4 = Vector3.Dot(vector3, vector2);
			if (num4 > 0f)
			{
				vector3 -= vector2 * (num4 * num3);
			}
			float num5 = Mathf.Max(0f, Vector3.Dot(velocity, vector2));
			vector3 -= vector2 * num3 * (72f + num5 * 9f);
			return Vector3.ClampMagnitude(vector3, 250f);
		}

		public static float EvaluateProximityStrength(float horizontalDistance, float radius)
		{
			if (radius <= 0f)
			{
				return 0f;
			}
			float num = 1f - Mathf.Clamp01(horizontalDistance / radius);
			float num2 = num * num * (3f - 2f * num);
			return num2 * num2;
		}

		public bool OwnsForceAt(Vector3 worldPosition)
		{
			return Vector3.ProjectOnPlane(worldPosition - base.transform.position, Vector3.up).sqrMagnitude <= influenceRadius * influenceRadius;
		}

		public Vector3 GetCoherentWindDirection(Vector3 worldPosition)
		{
			Vector3 vector = Vector3.ProjectOnPlane(worldPosition - base.transform.position, Vector3.up);
			Vector3 vector2 = ((vector.sqrMagnitude > 0.0004f) ? vector.normalized : Vector3.right);
			return (Vector3.Cross(Vector3.up, vector2) * 0.78f - vector2 * 0.62f).normalized;
		}

		private void ApplyForcesServer(Vector3 centre, double serverNow, float stormStrength)
		{
			using (ForceMarker.Auto())
			{
				if (Time.unscaledTime >= nextBodyCacheRefreshAt)
				{
					RefreshStormPropBudget(centre);
					PhysicsPlayerController.CopySpawnedPlayers(cachedPlayers);
					nextBodyCacheRefreshAt = Time.unscaledTime + 0.25f;
				}
				HaystackDirector haystackDirector = (NeedleGameMode.ProjectEnabled ? HaystackDirector.ActiveServerDirector : null);
				int num = CrewRagdoll.ExcludeFrom(-1);
				int num2 = 72;
				float num3 = influenceRadius * influenceRadius;
				for (int i = 0; i < cachedBodies.Count; i++)
				{
					StormPhysicsBody stormPhysicsBody = cachedBodies[i];
					Rigidbody body = stormPhysicsBody.Body;
					if (body == null || (num & (1 << body.gameObject.layer)) == 0 || stormPhysicsBody.Player != null || stormPhysicsBody.Ragdoll != null)
					{
						continue;
					}
					Vector3 worldCenterOfMass = body.worldCenterOfMass;
					Vector3 vector = Vector3.ProjectOnPlane(worldCenterOfMass - centre, Vector3.up);
					float sqrMagnitude = vector.sqrMagnitude;
					if (sqrMagnitude > num3 || worldCenterOfMass.y < centre.y - 4f || worldCenterOfMass.y > centre.y + 78f + 8f)
					{
						continue;
					}
					float num4 = Mathf.Sqrt(sqrMagnitude);
					float num5 = EvaluateProximityStrength(num4, influenceRadius) * Mathf.Clamp01(stormStrength);
					if (num5 <= 0f)
					{
						continue;
					}
					Vector3 vector2 = ((num4 > 0.02f) ? (vector / num4) : SeededCoreDirection(body.GetInstanceID()));
					Vector3 vector3 = Vector3.Cross(Vector3.up, vector2);
					HayPiecePickup hay = stormPhysicsBody.Hay;
					HandheldItem item = stormPhysicsBody.Item;
					HayWheelbarrowVehicle wheelbarrow = stormPhysicsBody.Wheelbarrow;
					GrabbableBody grabbable = stormPhysicsBody.Grabbable;
					bool embeddedNeedle = hay != null && haystackDirector != null && haystackDirector.PickupContainsNeedleServer(hay);
					bool needleInventoryDrop = item is HayInventoryWorldItem hayInventoryWorldItem && hayInventoryWorldItem.Tool == HayTool.Needle;
					if (HasNeedlePhysicsImmunity(hay != null && hay.IsNeedle, embeddedNeedle, needleInventoryDrop) || !IsEligibleStormProp(item, wheelbarrow, grabbable) || (hay != null && hay.IsSecuredAsCargo))
					{
						continue;
					}
					bool flag = !IsFinalStorm && IsBodySheltered(haystackDirector, body);
					if (flag)
					{
						continue;
					}
					if (body.isKinematic && hay != null && hay.IsWorldPickup && num2 > 0)
					{
						num2--;
						hay.WakeForToolServer(Vector3.zero, Vector3.zero);
					}
					if (body.isKinematic)
					{
						continue;
					}
					Vector3 vector4 = ComputeFunnelAcceleration(worldCenterOfMass, centre, num4, vector2, vector3, num5, swirlAcceleration, inwardAcceleration, liftAcceleration, airborneThrowAcceleration);
					float num6 = ResolveTornadoMassResponse(body.mass);
					body.AddForce(vector4 * num6, ForceMode.Acceleration);
					body.AddTorque((Vector3.up * 14f + vector3 * 7f) * num5 * num6, ForceMode.Acceleration);
					float num7 = propSpeedCap * Mathf.Lerp(1.16f, 0.72f, Mathf.InverseLerp(0.5f, 80f, Mathf.Max(0.01f, body.mass)));
					if (body.linearVelocity.sqrMagnitude > num7 * num7)
					{
						body.linearVelocity = Vector3.ClampMagnitude(body.linearVelocity, num7);
					}
					if (hay != null && hay.NetworkObject != null && hay.NetworkObject.IsSpawned && haystackDirector != null)
					{
						ulong networkObjectId = hay.NetworkObjectId;
						bool alreadyTracked = capturedHay.ContainsKey(networkObjectId);
						bool eligible = haystackDirector.CanTornadoCaptureWorldHayServer(hay);
						if (TornadoHayCapturePolicy.IsGenuinelyCaptured(num4, influenceRadius, worldCenterOfMass.y - centre.y, body.linearVelocity.magnitude, eligible, flag, alreadyTracked))
						{
							ConfirmCapturedHayServer(hay, serverNow, haystackDirector);
						}
					}
				}
				ReconcileCapturedHayServer(serverNow);
				ApplyCrewForcesServer(centre, haystackDirector, serverNow, stormStrength);
			}
		}

		private void ConfirmCapturedHayServer(HayPiecePickup pickup, double serverNow, HaystackDirector haystack)
		{
			if (!base.IsServer || pickup == null || pickup.NetworkObject == null || !pickup.NetworkObject.IsSpawned || haystack == null)
			{
				return;
			}
			ulong networkObjectId = pickup.NetworkObjectId;
			if (!capturedHay.TryGetValue(networkObjectId, out var value) || value.Pickup != pickup)
			{
				value = new CapturedHayState
				{
					Pickup = pickup,
					StartedAt = serverNow,
					LastConfirmedAt = serverNow,
					PresentationStarted = false
				};
			}
			else
			{
				value.LastConfirmedAt = serverNow;
			}
			double captureAge = serverNow - value.StartedAt;
			if (!value.PresentationStarted && TornadoHayCapturePolicy.ShouldBeginFade(captureAge))
			{
				value.PresentationStarted = true;
				SetCapturedHayPresentationRpc(new NetworkObjectReference(pickup.NetworkObject), active: true, value.StartedAt + 1.5499999523162842, value.StartedAt + 3.5999999046325684);
			}
			if (TornadoHayCapturePolicy.ShouldConsume(captureAge))
			{
				capturedHay.Remove(networkObjectId);
				if (!haystack.TryDestroyTornadoCapturedHayServer(pickup, out var _))
				{
					SetCapturedHayPresentationRpc(new NetworkObjectReference(pickup.NetworkObject), active: false, 0.0, 0.0);
				}
			}
			else
			{
				capturedHay[networkObjectId] = value;
			}
		}

		private void ReconcileCapturedHayServer(double serverNow)
		{
			if (!base.IsServer || capturedHay.Count == 0)
			{
				return;
			}
			capturedHayKeys.Clear();
			foreach (KeyValuePair<ulong, CapturedHayState> item in capturedHay)
			{
				capturedHayKeys.Add(item.Key);
			}
			for (int i = 0; i < capturedHayKeys.Count; i++)
			{
				ulong key = capturedHayKeys[i];
				if (!capturedHay.TryGetValue(key, out var value))
				{
					continue;
				}
				bool flag = value.Pickup == null || value.Pickup.NetworkObject == null || !value.Pickup.NetworkObject.IsSpawned;
				if (flag || TornadoHayCapturePolicy.ShouldClear(serverNow - value.LastConfirmedAt))
				{
					capturedHay.Remove(key);
					if (!flag && value.PresentationStarted)
					{
						SetCapturedHayPresentationRpc(new NetworkObjectReference(value.Pickup.NetworkObject), active: false, 0.0, 0.0);
					}
				}
			}
			capturedHayKeys.Clear();
		}

		private void ClearAllCapturedHayServer()
		{
			if (!base.IsServer || capturedHay.Count == 0)
			{
				return;
			}
			capturedHayKeys.Clear();
			foreach (KeyValuePair<ulong, CapturedHayState> item in capturedHay)
			{
				capturedHayKeys.Add(item.Key);
			}
			for (int i = 0; i < capturedHayKeys.Count; i++)
			{
				if (capturedHay.TryGetValue(capturedHayKeys[i], out var value) && value.PresentationStarted && !(value.Pickup == null) && !(value.Pickup.NetworkObject == null) && value.Pickup.NetworkObject.IsSpawned)
				{
					SetCapturedHayPresentationRpc(new NetworkObjectReference(value.Pickup.NetworkObject), active: false, 0.0, 0.0);
				}
			}
			capturedHay.Clear();
			capturedHayKeys.Clear();
		}

		[Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server, Delivery = RpcDelivery.Reliable)]
		private void SetCapturedHayPresentationRpc(NetworkObjectReference pickupReference, bool active, double fadeStartsAt, double consumeAt)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Server,
					Delivery = RpcDelivery.Reliable
				};
				RpcParams rpcParams = default;
				FastBufferWriter bufferWriter = __beginSendRpc(3178985894u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in pickupReference, default(FastBufferWriter.ForNetworkSerializable));
				bufferWriter.WriteValueSafe(in active, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in fadeStartsAt, default(FastBufferWriter.ForPrimitives));
				bufferWriter.WriteValueSafe(in consumeAt, default(FastBufferWriter.ForPrimitives));
				__endSendRpc(ref bufferWriter, 3178985894u, rpcParams, attributeParams, SendTo.ClientsAndHost, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				return;
			}
			__rpc_exec_stage = __RpcExecStage.Send;
			if (pickupReference.TryGet(out var networkObject) && !(networkObject == null) && networkObject.TryGetComponent<HayPiecePickup>(out var component))
			{
				if (active)
				{
					TornadoHayCapturePresentation.Begin(component, fadeStartsAt, consumeAt);
				}
				else
				{
					TornadoHayCapturePresentation.Cancel(component);
				}
			}
		}

		private void ApplyCrewForcesServer(Vector3 centre, HaystackDirector haystack, double serverNow, float stormStrength)
		{
			float num = influenceRadius * influenceRadius;
			for (int i = 0; i < cachedPlayers.Count; i++)
			{
				PhysicsPlayerController physicsPlayerController = cachedPlayers[i];
				if ((giftFilm && giftFilm.Controls(physicsPlayerController)) || !IsEligibleCrew(physicsPlayerController))
				{
					continue;
				}
				PlayerVitals component = physicsPlayerController.GetComponent<PlayerVitals>();
				ulong crewId = physicsPlayerController.NetworkObjectId;
				// Death and respawn protection must precede boundary recovery as well as forces.
				if ((component != null && (component.IsDowned || component.IsDead)) ||
					(crewReleaseImmunityUntil.TryGetValue(crewId, out var protectedUntil) && serverNow < protectedUntil))
				{
					ClearCrewCapture(crewId);
					physicsPlayerController.ServerClearWindDrift();
					continue;
				}
				CrewRagdoll component2 = physicsPlayerController.GetComponent<CrewRagdoll>();
				bool flag = physicsPlayerController.IsCollapsed && component2 != null && component2.IsRagdolling && component2.HipsBody != null;
				if (gnomePrankStorm & flag)
				{
					continue;
				}
				Vector3 vector = (flag ? component2.HipsBody.worldCenterOfMass : physicsPlayerController.Body.worldCenterOfMass);
				ulong networkObjectId = physicsPlayerController.NetworkObjectId;
				// The van/spawn can be outside the storm's play-area boundary. Only
				// recover a crew member actually captured by this storm.
				if (!IsFinalStorm && crewCaptureStartedAt.ContainsKey(networkObjectId) && hasPlayAreaBoundary && IsBeyondRecoveryBoundary(vector, playAreaCenter, playAreaRadius, 2f))
				{
					// Let the toss finish. PlayerVitals resolves the nearest inside landing before standing up.
					physicsPlayerController.ServerClearWindDrift();
					component2?.ClearExternalField();
					ClearCrewCapture(networkObjectId);
				}
				else
				{
					if (component != null && (component.IsDowned || component.IsDead))
					{
						continue;
					}
					Vector3 vector2 = Vector3.ProjectOnPlane(vector - centre, Vector3.up);
					float sqrMagnitude = vector2.sqrMagnitude;
					float num2 = vector.y - centre.y;
					if (sqrMagnitude > num || num2 < -4f || num2 > 88f)
					{
						if (!flag)
						{
							physicsPlayerController.ServerClearWindDrift();
						}
						ClearCrewCapture(physicsPlayerController.NetworkObjectId);
						continue;
					}
					if (!IsFinalStorm && (flag ? IsBodySheltered(haystack, component2.HipsBody) : IsPlayerSheltered(haystack, physicsPlayerController)))
					{
						if (!flag)
						{
							physicsPlayerController.ServerClearWindDrift();
						}
						ClearCrewCapture(physicsPlayerController.NetworkObjectId);
						continue;
					}
					float num3 = Mathf.Sqrt(sqrMagnitude);
					float num4 = EvaluateProximityStrength(num3, influenceRadius) * Mathf.Clamp01(stormStrength);
					if (num4 <= 0f)
					{
						continue;
					}
					Vector3 vector3 = ((num3 > 0.02f) ? (vector2 / num3) : SeededCoreDirection(physicsPlayerController.GetInstanceID()));
					Vector3 tangent = Vector3.Cross(Vector3.up, vector3);
					if ((!IsFinalStorm & flag) && TryRecoverSettledCrewServer(physicsPlayerController, component, component2, networkObjectId, serverNow))
					{
						continue;
					}
					if (crewReleaseImmunityUntil.TryGetValue(networkObjectId, out var value))
					{
						if (serverNow < value)
						{
							if (!flag)
							{
								physicsPlayerController.ServerClearWindDrift();
							}
							continue;
						}
						crewReleaseImmunityUntil.Remove(networkObjectId);
					}
					if (flag)
					{
						ApplyCollapsedCrewForcesServer(physicsPlayerController, component, vector, centre, num3, vector3, tangent, num4, serverNow);
					}
					else
					{
						ApplyStandingCrewForcesServer(physicsPlayerController, component, vector3, tangent, num3, num4, serverNow);
					}
				}
			}
		}

		private void ApplyStandingCrewForcesServer(PhysicsPlayerController player, PlayerVitals vitals, Vector3 radial, Vector3 tangent, float distance, float strength, double serverNow)
		{
			Vector3 vector = tangent * 0.48f - radial * 0.88f;
			float num = Mathf.Sqrt(Mathf.Clamp01(strength));
			player.ServerCommandWindDrift(vector.normalized * (crewDriftSpeed * num), 0.24f);
			if (gnomePrankStorm || !ShouldRagdollCrew(distance, influenceRadius))
			{
				return;
			}
			ulong networkObjectId = player.NetworkObjectId;
			crewNextTossAt.TryGetValue(networkObjectId, out var value);
			if (serverNow < value)
			{
				return;
			}
			Vector3 vector2 = tangent * 1.25f - radial * 1.1f + Vector3.up * 0.65f;
			if (vitals != null && vitals.TryTornadoTossServer(crewRagdollSeconds, vector2))
			{
				if (IsFinalStorm)
				{
					vitals.ArmFatalTornadoLandingServer();
				}
				NeedleRunFunStats.RecordTornadoPickup(player.OwnerClientId);
				crewCaptureStartedAt[networkObjectId] = serverNow;
				player.ServerCommandTornadoRagdollView(enabled: true);
			}
			else
			{
				player.ServerCommandImpulse(vector2 * 0.55f);
			}
			crewNextTossAt[networkObjectId] = serverNow + (double)crewRetossCooldownSeconds;
		}

		private void ApplyCollapsedCrewForcesServer(PhysicsPlayerController player, PlayerVitals vitals, Vector3 sample, Vector3 centre, float distance, Vector3 radial, Vector3 tangent, float strength, double serverNow)
		{
			ulong networkObjectId = player.NetworkObjectId;
			crewNextFieldCommandAt.TryGetValue(networkObjectId, out var value);
			if (serverNow < value)
			{
				return;
			}
			if (!crewCaptureStartedAt.TryGetValue(networkObjectId, out var value2))
			{
				value2 = serverNow;
				crewCaptureStartedAt[networkObjectId] = value2;
			}
			float num = Mathf.Max(0f, (float)(serverNow - value2));
			float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(num / 1.8f));
			Rigidbody rigidbody = player.GetComponent<CrewRagdoll>()?.HipsBody;
			Vector3 velocity = ((rigidbody != null) ? rigidbody.linearVelocity : Vector3.zero);
			if (Mathf.Max(0f, sample.y - centre.y) >= 58f)
			{
				if (!crewTopReachedAt.ContainsKey(networkObjectId))
				{
					crewTopReachedAt[networkObjectId] = serverNow;
				}
			}
			else
			{
				crewTopReachedAt.Remove(networkObjectId);
			}
			bool num2 = crewTopReachedAt.TryGetValue(networkObjectId, out var value3) && serverNow - value3 >= 2.1500000953674316;
			bool flag = num >= 9.25f;
			if (num2 | flag)
			{
				Vector3 vector = (hasPlayAreaBoundary ? ResolveBorderSafeReleaseDirection(centre, radial, playAreaCenter, playAreaRadius, 26f) : radial);
				Vector3 vector2 = Vector3.Cross(Vector3.up, vector);
				Vector3 vector3 = vector * 10.5f + vector2 * 3.5f + Vector3.up * 4.5f;
				vitals?.ArmFatalTornadoLandingServer();
				player.ServerCommandRagdollLaunch(IsFinalStorm ? (vector3 * 2.5f) : vector3);
				crewCaptureStartedAt.Remove(networkObjectId);
				crewTopReachedAt.Remove(networkObjectId);
				crewNextFieldCommandAt.Remove(networkObjectId);
				crewReleaseImmunityUntil[networkObjectId] = serverNow + 8.0;
			}
			else
			{
				Vector3 vector4 = ComputeCrewCaptureAcceleration(sample, centre, velocity, radial, tangent, num, strength) * Mathf.Lerp(0.18f, 1f, t);
				if (hasPlayAreaBoundary)
				{
					vector4 = ApplyPlayAreaReturnAcceleration(vector4, sample, velocity, playAreaCenter, playAreaRadius, 2.5f, 12f);
				}
				player.ServerCommandRagdollFieldAcceleration(vector4, 27f, 0.2f, hasPlayAreaBoundary ? playAreaCenter : Vector3.zero, hasPlayAreaBoundary ? Mathf.Max(1f, playAreaRadius - 2.5f) : 0f);
				vitals?.SustainTornadoRagdollServer(crewRagdollSeconds);
				crewNextFieldCommandAt[networkObjectId] = serverNow + 0.08;
			}
		}

		private bool TryRecoverSettledCrewServer(PhysicsPlayerController player, PlayerVitals vitals, CrewRagdoll ragdoll, ulong playerId, double serverNow)
		{
			Rigidbody rigidbody = ((ragdoll != null) ? ragdoll.HipsBody : null);
			if (player == null || vitals == null || rigidbody == null || rigidbody.isKinematic || rigidbody.linearVelocity.sqrMagnitude > 1.3225f)
			{
				crewGroundedSince.Remove(playerId);
				return false;
			}
			if (!Physics.Raycast(rigidbody.worldCenterOfMass + Vector3.up * 0.18f, Vector3.down, 0.95f, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore))
			{
				crewGroundedSince.Remove(playerId);
				return false;
			}
			if (!crewGroundedSince.TryGetValue(playerId, out var value))
			{
				crewGroundedSince[playerId] = serverNow;
				return false;
			}
			if (serverNow - value < 2.0999999046325684)
			{
				return false;
			}
			if (!vitals.TryRecoverTemporaryRagdollServer())
			{
				return false;
			}
			player.ServerCommandTornadoRagdollView(enabled: false);
			player.ServerClearWindDrift();
			ClearCrewCapture(playerId);
			crewReleaseImmunityUntil[playerId] = serverNow + 8.0;
			return true;
		}

		public static bool ShouldRagdollCrew(float horizontalDistance, float radius)
		{
			if (radius > 0f)
			{
				return horizontalDistance <= radius * 0.2f;
			}
			return false;
		}

		public static Vector3 ComputeCrewCaptureAcceleration(Vector3 worldCenter, Vector3 tornadoCenter, Vector3 velocity, Vector3 radial, Vector3 tangent, float captureAge, float strength)
		{
			captureAge = Mathf.Max(0f, captureAge);
			strength = Mathf.Clamp01(strength);
			float t = Mathf.Clamp01(captureAge / 5.25f);
			float num = Mathf.Max(0f, worldCenter.y - tornadoCenter.y);
			float num2 = Mathf.Lerp(4f, 60f, Mathf.SmoothStep(0f, 1f, t));
			float f = captureAge * 2.45f;
			float num3 = EvaluateVisibleFunnelRadius(num2) + 2.4f + Mathf.Sin(f) * 0.75f;
			float magnitude = Vector3.ProjectOnPlane(worldCenter - tornadoCenter, Vector3.up).magnitude;
			float num4 = Vector3.Dot(velocity, radial);
			float num5 = Vector3.Dot(velocity, tangent);
			float y = velocity.y;
			Vector3 vector = radial * ((num3 - magnitude) * 7.5f - num4 * 3f);
			Vector3 vector2 = tangent * ((18f - num5) * 4.2f);
			Vector3 vector3 = Vector3.up * Mathf.Clamp((num2 - num) * 3.8f - y * 2.6f, -36f, 36f);
			return (vector + vector2 + vector3) * Mathf.Lerp(0.72f, 1f, strength);
		}

		private void ClearCrewCapture(ulong playerId)
		{
			crewCaptureStartedAt.Remove(playerId);
			crewTopReachedAt.Remove(playerId);
			crewNextFieldCommandAt.Remove(playerId);
			crewGroundedSince.Remove(playerId);
		}

		internal void ProtectRespawnedCrewServer(PhysicsPlayerController player, bool returningToSpawn = false)
		{
			if (!IsServer || player == null) return;
			ulong id = player.NetworkObjectId;
			ClearCrewCapture(id);
			crewNextTossAt.Remove(id);
			crewNextBoundaryRecoveryAt.Remove(id);
			if (returningToSpawn && followsGiftPlayer && !IsFinalStorm)
			{
				crewReleaseImmunityUntil.Remove(id);
				if (giftFilm) giftFilm.ResetLift(player);
			}
			else crewReleaseImmunityUntil[id] = NetworkManager.ServerTime.Time + CrewReleaseImmunitySeconds;
			player.ServerClearWindDrift();
			player.ServerCommandTornadoRagdollView(enabled: false);
		}

		public static Vector3 ComputeFunnelAcceleration(Vector3 worldCenter, Vector3 tornadoCenter, float horizontalDistance, Vector3 radial, Vector3 tangent, float strength, float swirl, float inward, float lift, float outwardThrow)
		{
			float num = Mathf.Max(0f, worldCenter.y - tornadoCenter.y);
			float num2 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(66f, 77f, num));
			float num3 = EvaluateVisibleFunnelRadius(num) + 2.4f;
			float num4 = Mathf.Clamp((horizontalDistance - num3) / Mathf.Max(1f, num3), -1f, 2.5f);
			Vector3 vector = -radial * (inward * num4) * (1f - num2);
			Vector3 vector2 = tangent * swirl * Mathf.Lerp(1.05f, 0.62f, num2);
			Vector3 vector3 = Vector3.up * lift * Mathf.Lerp(1f, 0.04f, num2);
			Vector3 vector4 = radial * outwardThrow * num2;
			return (vector + vector2 + vector3 + vector4) * Mathf.Clamp01(strength);
		}

		public static float EvaluateVisibleFunnelRadius(float height)
		{
			float f = Mathf.Clamp01(Mathf.Max(0f, height) / 78f);
			return Mathf.Lerp(0.75f, 17.5f, Mathf.Pow(f, 0.72f));
		}

		public static float ResolveTornadoMassResponse(float mass)
		{
			if (!float.IsFinite(mass) || mass <= 0f)
			{
				return 0f;
			}
			return Mathf.Lerp(1.8f, 0.42f, Mathf.InverseLerp(0.5f, 80f, mass));
		}

		internal static bool HasNeedlePhysicsImmunity(bool directNeedle, bool embeddedNeedle, bool needleInventoryDrop)
		{
			return directNeedle | embeddedNeedle | needleInventoryDrop;
		}

		private static bool IsEligibleCrew(PhysicsPlayerController player)
		{
			if (player != null && player.IsSpawned && player.Body != null && !player.IsDeveloperSpectator && !player.IsBodyHeldKinematic && !LadderItem.IsPlayerClimbingServer(player))
			{
				return !IndoorStageRope.IsPlayerClimbingServer(player);
			}
			return false;
		}

		private static bool IsEligibleStormProp(HandheldItem item, HayWheelbarrowVehicle wheelbarrow, GrabbableBody grabbable)
		{
			if (item != null)
			{
				if (!item.IsSpawned || !item.IsWorldPickup)
				{
					return false;
				}
				if (item is HayPiecePickup hayPiecePickup && ((!hayPiecePickup.IsHayBale && !hayPiecePickup.IsHayChunk) || hayPiecePickup.IsNeedle))
				{
					return false;
				}
				if (item is HayInventoryWorldItem { ToolActive: not false } hayInventoryWorldItem && (hayInventoryWorldItem.Tool == HayTool.Conveyor || hayInventoryWorldItem.Tool == HayTool.Shredder || AutomationBalance.IsBlueprint(hayInventoryWorldItem.Tool)))
				{
					return false;
				}
				if (!(grabbable == null))
				{
					return !grabbable.HasAnyReservation;
				}
				return true;
			}
			if (wheelbarrow != null)
			{
				if (wheelbarrow.IsSpawned)
				{
					if (!(grabbable == null))
					{
						return !grabbable.HasAnyReservation;
					}
					return true;
				}
				return false;
			}
			if (grabbable != null)
			{
				return !grabbable.HasAnyReservation;
			}
			return false;
		}

		private bool IsPlayerSheltered(HaystackDirector haystack, PhysicsPlayerController player)
		{
			if (player == null || player.Body == null)
			{
				return false;
			}
			if (haystack != null && haystack.IsStormSheltered(player.Body.position, player.ServerEyePosition, 0.42f))
			{
				return true;
			}
			Vector3 worldSample = Vector3.Lerp(player.Body.worldCenterOfMass, player.ServerEyePosition, 0.62f);
			return IsShelteredByObstacle(worldSample, player.transform, player.Body);
		}

		private bool IsBodySheltered(HaystackDirector haystack, Rigidbody body)
		{
			if (body == null)
			{
				return false;
			}
			Vector3 worldCenterOfMass = body.worldCenterOfMass;
			if (haystack != null && haystack.IsStormSheltered(worldCenterOfMass - Vector3.up * 0.2f, worldCenterOfMass + Vector3.up * 0.28f, 0.22f))
			{
				return true;
			}
			return IsShelteredByObstacle(worldCenterOfMass, body.transform, body);
		}

		public bool IsShelteredByObstacle(Vector3 worldSample, Transform targetRoot, Rigidbody targetBody = null)
		{
			Vector3 vector = new Vector3(base.transform.position.x, worldSample.y, base.transform.position.z);
			Vector3 vector2 = worldSample - vector;
			float magnitude = vector2.magnitude;
			if (magnitude <= 0.35f)
			{
				return false;
			}
			Vector3 direction = vector2 / magnitude;
			float maxDistance = Mathf.Max(0f, magnitude - 0.18f);
			int num = Physics.RaycastNonAlloc(vector, direction, stormCoverHits, maxDistance, CrewRagdoll.ExcludeFrom(-1), QueryTriggerInteraction.Ignore);
			for (int i = 0; i < num; i++)
			{
				Collider collider = stormCoverHits[i].collider;
				if (!(collider == null) && (!(targetBody != null) || !(collider.attachedRigidbody == targetBody)))
				{
					Transform transform = collider.transform;
					if (!(transform == base.transform) && !transform.IsChildOf(base.transform) && (!(targetRoot != null) || (!(transform == targetRoot) && !transform.IsChildOf(targetRoot))))
					{
						return true;
					}
				}
			}
			return false;
		}

		private Vector3 SeededCoreDirection(int instanceId)
		{
			float f = (float)((meanderSeed ^ (uint)(instanceId * -1640531527)) & 0xFFFF) / 65535f * MathF.PI * 2f;
			return new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f));
		}

		private void BuildFunnelVisuals()
		{
			EnsureSharedVisualResources();
			presentationRoot = new GameObject("Tornado Smoothed Presentation").transform;
			presentationRoot.SetParent(base.transform, worldPositionStays: false);
			presentationWorldPosition = base.transform.position;
			presentationPositionInitialized = true;
			outerFunnelVisual = BuildFunnelMeshObject("Tornado Translucent Funnel", sharedOuterFunnelMaterial, Vector3.one);
			innerFunnelVisual = BuildFunnelMeshObject("Tornado Dense Core", sharedInnerFunnelMaterial, new Vector3(0.58f, 0.92f, 0.58f));
			BuildColumn(sharedDustMaterial);
			BuildSpiralBands(sharedDustMaterial);
			BuildGroundSkirt(sharedDustMaterial);
			BuildGroundContactCloud(sharedDustMaterial);
			BuildGroundDirtPlume(sharedDustMaterial);
			BuildGroundDebrisChunks();
			BuildDebrisFlecks(sharedDustMaterial);
			BuildNatureDebrisPool();
			presentationSystems = GetComponentsInChildren<ParticleSystem>(includeInactive: true);
		}

		private Transform BuildFunnelMeshObject(string objectName, Material material, Vector3 scale)
		{
			GameObject obj = new GameObject(objectName);
			obj.transform.SetParent((presentationRoot != null) ? presentationRoot : base.transform, worldPositionStays: false);
			obj.transform.localScale = scale;
			obj.AddComponent<MeshFilter>().sharedMesh = sharedFunnelMesh;
			MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
			meshRenderer.sharedMaterial = material;
			meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
			meshRenderer.receiveShadows = false;
			meshRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
			meshRenderer.sortingOrder = 24;
			meshRenderer.allowOcclusionWhenDynamic = false;
			return obj.transform;
		}

		private void BuildColumn(Material sprite)
		{
			ParticleSystem particleSystem = CreateSystem("Tornado Dust Column", Vector3.zero, sprite);
			ParticleSystem.MainModule main = particleSystem.main;
			main.startLifetime = new ParticleSystem.MinMaxCurve(4.2f, 6.1f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(12f, 18f);
			main.startSize = new ParticleSystem.MinMaxCurve(3.4f, 7.4f);
			main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.72f, 0.74f, 0.75f, 0.3f), new Color(0.91f, 0.92f, 0.9f, 0.21f));
			main.maxParticles = 760;
			main.simulationSpace = ParticleSystemSimulationSpace.Local;
			ParticleSystem.ShapeModule shape = particleSystem.shape;
			shape.enabled = true;
			shape.shapeType = ParticleSystemShapeType.Circle;
			shape.radius = 1.35f;
			ParticleSystem.EmissionModule emission = particleSystem.emission;
			emission.rateOverTime = 150f;
			ParticleSystem.VelocityOverLifetimeModule velocityOverLifetime = particleSystem.velocityOverLifetime;
			velocityOverLifetime.enabled = true;
			velocityOverLifetime.space = ParticleSystemSimulationSpace.Local;
			velocityOverLifetime.orbitalX = new ParticleSystem.MinMaxCurve(0f);
			velocityOverLifetime.orbitalY = new ParticleSystem.MinMaxCurve(14.5f);
			velocityOverLifetime.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
			velocityOverLifetime.radial = new ParticleSystem.MinMaxCurve(2.2f);
			ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particleSystem.sizeOverLifetime;
			sizeOverLifetime.enabled = true;
			sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.45f, 1f, 1.55f));
			ApplyDustFade(particleSystem, 0.68f);
			particleSystem.Play();
		}

		private void BuildSpiralBands(Material sprite)
		{
			for (int i = 0; i < 8; i++)
			{
				float num = (float)i / 7f;
				ParticleSystem particleSystem = CreateSystem($"Tornado Spiral Band {i + 1}", Vector3.up * Mathf.Lerp(2.2f, 70f, num), sprite);
				ParticleSystem.MainModule main = particleSystem.main;
				main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.15f);
				main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
				main.startSize = new ParticleSystem.MinMaxCurve(0.65f, 1.6f);
				main.startColor = new Color(0.88f, 0.89f, 0.87f, 0.37f);
				main.maxParticles = 100;
				main.simulationSpace = ParticleSystemSimulationSpace.Local;
				ParticleSystem.ShapeModule shape = particleSystem.shape;
				shape.enabled = true;
				shape.shapeType = ParticleSystemShapeType.Circle;
				shape.radius = Mathf.Lerp(1.15f, 15.2f, Mathf.Pow(num, 0.78f));
				ParticleSystem.EmissionModule emission = particleSystem.emission;
				emission.rateOverTime = 38f;
				ParticleSystem.VelocityOverLifetimeModule velocityOverLifetime = particleSystem.velocityOverLifetime;
				velocityOverLifetime.enabled = true;
				velocityOverLifetime.space = ParticleSystemSimulationSpace.Local;
				velocityOverLifetime.orbitalX = new ParticleSystem.MinMaxCurve(0f);
				velocityOverLifetime.orbitalY = new ParticleSystem.MinMaxCurve(13f + (float)i * 1.5f);
				velocityOverLifetime.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
				ApplyDustFade(particleSystem, 0.8f);
				particleSystem.Play();
			}
		}

		private void BuildGroundSkirt(Material sprite)
		{
			ParticleSystem particleSystem = (groundSkirtSystem = CreateSystem("Tornado Ground Skirt", Vector3.zero, sprite));
			ParticleSystem.MainModule main = particleSystem.main;
			main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 8f);
			main.startSize = new ParticleSystem.MinMaxCurve(2.2f, 4.8f);
			main.startColor = new Color(0.47f, 0.42f, 0.35f, 0.42f);
			main.maxParticles = 320;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			ParticleSystem.ShapeModule shape = particleSystem.shape;
			shape.enabled = true;
			shape.shapeType = ParticleSystemShapeType.Circle;
			shape.radius = 5.6f;
			ParticleSystem.EmissionModule emission = particleSystem.emission;
			emission.rateOverTime = 145f;
			ParticleSystem.VelocityOverLifetimeModule velocityOverLifetime = particleSystem.velocityOverLifetime;
			velocityOverLifetime.enabled = true;
			velocityOverLifetime.space = ParticleSystemSimulationSpace.Local;
			velocityOverLifetime.orbitalX = new ParticleSystem.MinMaxCurve(0f);
			velocityOverLifetime.orbitalY = new ParticleSystem.MinMaxCurve(9f);
			velocityOverLifetime.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
			ApplyDustFade(particleSystem, 0.7f);
			particleSystem.Play();
		}

		private void BuildGroundContactCloud(Material sprite)
		{
			ParticleSystem particleSystem = (groundContactCloudSystem = CreateSystem("Tornado Massive Ground Contact Cloud", Vector3.up * 0.55f, sprite));
			ParticleSystem.MainModule main = particleSystem.main;
			main.startLifetime = new ParticleSystem.MinMaxCurve(2.1f, 3.8f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(2.8f, 6.5f);
			main.startSize = new ParticleSystem.MinMaxCurve(6.5f, 13.5f);
			main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.5f, 0.38f, 0.25f, 0.92f), new Color(0.76f, 0.61f, 0.4f, 0.76f));
			main.maxParticles = 1400;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			ParticleSystem.ShapeModule shape = particleSystem.shape;
			shape.enabled = true;
			shape.shapeType = ParticleSystemShapeType.Donut;
			shape.radius = 6.2f;
			shape.donutRadius = 4.7f;
			ParticleSystem.EmissionModule emission = particleSystem.emission;
			emission.rateOverTime = 520f;
			ParticleSystem.VelocityOverLifetimeModule velocityOverLifetime = particleSystem.velocityOverLifetime;
			velocityOverLifetime.enabled = true;
			velocityOverLifetime.space = ParticleSystemSimulationSpace.Local;
			velocityOverLifetime.x = new ParticleSystem.MinMaxCurve(0f);
			velocityOverLifetime.y = new ParticleSystem.MinMaxCurve(2.4f);
			velocityOverLifetime.z = new ParticleSystem.MinMaxCurve(0f);
			velocityOverLifetime.orbitalX = new ParticleSystem.MinMaxCurve(0f);
			velocityOverLifetime.orbitalY = new ParticleSystem.MinMaxCurve(8.5f);
			velocityOverLifetime.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
			velocityOverLifetime.radial = new ParticleSystem.MinMaxCurve(3.8f);
			ParticleSystem.NoiseModule noise = particleSystem.noise;
			noise.enabled = true;
			noise.strength = new ParticleSystem.MinMaxCurve(1.1f);
			noise.frequency = 0.25f;
			noise.scrollSpeed = 0.28f;
			ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particleSystem.sizeOverLifetime;
			sizeOverLifetime.enabled = true;
			sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.34f), new Keyframe(0.14f, 1f), new Keyframe(0.72f, 1.22f), new Keyframe(1f, 0.18f)));
			ApplyDustFade(particleSystem, 0.94f);
			particleSystem.GetComponent<ParticleSystemRenderer>().sortingOrder = 28;
			particleSystem.Play();
		}

		private void BuildGroundDirtPlume(Material sprite)
		{
			ParticleSystem particleSystem = (groundDirtPlumeSystem = CreateSystem("Tornado Dense Ground Dirt Plume", Vector3.up * 0.18f, sprite));
			ParticleSystem.MainModule main = particleSystem.main;
			main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.55f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(10f, 21f);
			main.startSize = new ParticleSystem.MinMaxCurve(1.8f, 6.2f);
			main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.42f, 0.3f, 0.19f, 0.72f), new Color(0.68f, 0.49f, 0.27f, 0.48f));
			main.maxParticles = 2600;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			ParticleSystem.ShapeModule shape = particleSystem.shape;
			shape.enabled = true;
			shape.shapeType = ParticleSystemShapeType.Donut;
			shape.radius = 8f;
			shape.donutRadius = 4.8f;
			ParticleSystem.EmissionModule emission = particleSystem.emission;
			emission.rateOverTime = 1250f;
			ParticleSystem.VelocityOverLifetimeModule velocityOverLifetime = particleSystem.velocityOverLifetime;
			velocityOverLifetime.enabled = true;
			velocityOverLifetime.space = ParticleSystemSimulationSpace.Local;
			velocityOverLifetime.x = new ParticleSystem.MinMaxCurve(0f);
			velocityOverLifetime.y = new ParticleSystem.MinMaxCurve(6.2f);
			velocityOverLifetime.z = new ParticleSystem.MinMaxCurve(0f);
			velocityOverLifetime.orbitalX = new ParticleSystem.MinMaxCurve(0f);
			velocityOverLifetime.orbitalY = new ParticleSystem.MinMaxCurve(23f);
			velocityOverLifetime.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
			velocityOverLifetime.radial = new ParticleSystem.MinMaxCurve(5.2f);
			ParticleSystem.NoiseModule noise = particleSystem.noise;
			noise.enabled = true;
			noise.strength = new ParticleSystem.MinMaxCurve(0.8f, 2.1f);
			noise.frequency = 0.42f;
			noise.scrollSpeed = 0.35f;
			ApplyDustFade(particleSystem, 0.92f);
			particleSystem.Play();
		}

		private void BuildGroundDebrisChunks()
		{
			ParticleSystem particleSystem = (groundDebrisChunksSystem = CreateSystem("Tornado Massive Ground Debris Ring", Vector3.up * 0.24f, sharedGroundDebrisMaterial));
			ParticleSystem.MainModule main = particleSystem.main;
			main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.85f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(9f, 18f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.42f, 1.48f);
			main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.42f, 0.3f, 0.18f, 0.96f), new Color(0.7f, 0.5f, 0.28f, 0.86f));
			main.gravityModifier = 0.48f;
			main.maxParticles = 1700;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.startRotation3D = true;
			main.startRotationX = new ParticleSystem.MinMaxCurve(-MathF.PI, MathF.PI);
			main.startRotationY = new ParticleSystem.MinMaxCurve(-MathF.PI, MathF.PI);
			main.startRotationZ = new ParticleSystem.MinMaxCurve(-MathF.PI, MathF.PI);
			ParticleSystem.ShapeModule shape = particleSystem.shape;
			shape.enabled = true;
			shape.shapeType = ParticleSystemShapeType.Donut;
			shape.radius = 8.2f;
			shape.donutRadius = 5f;
			ParticleSystem.EmissionModule emission = particleSystem.emission;
			emission.rateOverTime = 760f;
			ParticleSystem.VelocityOverLifetimeModule velocityOverLifetime = particleSystem.velocityOverLifetime;
			velocityOverLifetime.enabled = true;
			velocityOverLifetime.space = ParticleSystemSimulationSpace.Local;
			velocityOverLifetime.x = new ParticleSystem.MinMaxCurve(0f);
			velocityOverLifetime.y = new ParticleSystem.MinMaxCurve(6.8f);
			velocityOverLifetime.z = new ParticleSystem.MinMaxCurve(0f);
			velocityOverLifetime.orbitalX = new ParticleSystem.MinMaxCurve(0f);
			velocityOverLifetime.orbitalY = new ParticleSystem.MinMaxCurve(26f);
			velocityOverLifetime.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
			velocityOverLifetime.radial = new ParticleSystem.MinMaxCurve(7.5f);
			ParticleSystem.RotationOverLifetimeModule rotationOverLifetime = particleSystem.rotationOverLifetime;
			rotationOverLifetime.enabled = true;
			rotationOverLifetime.x = new ParticleSystem.MinMaxCurve(-2.7f, 2.7f);
			rotationOverLifetime.y = new ParticleSystem.MinMaxCurve(-4.2f, 4.2f);
			rotationOverLifetime.z = new ParticleSystem.MinMaxCurve(-3.4f, 3.4f);
			ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particleSystem.sizeOverLifetime;
			sizeOverLifetime.enabled = true;
			sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.12f, 1f), new Keyframe(0.72f, 0.82f), new Keyframe(1f, 0f)));
			ApplyDustFade(particleSystem, 0.96f);
			ParticleSystemRenderer component = particleSystem.GetComponent<ParticleSystemRenderer>();
			component.renderMode = ParticleSystemRenderMode.Mesh;
			component.mesh = sharedGroundDebrisMesh;
			component.sharedMaterial = sharedGroundDebrisMaterial;
			component.sortingOrder = 27;
			particleSystem.Play();
		}

		private void UpdateGroundDustPresentation(float deltaTime)
		{
			if (groundSkirtSystem == null && groundContactCloudSystem == null && groundDirtPlumeSystem == null && groundDebrisChunksSystem == null)
			{
				return;
			}
			if (Time.unscaledTime >= nextGroundPaletteSampleAt)
			{
				nextGroundPaletteSampleAt = Time.unscaledTime + 0.22f;
				if (TrySampleTerrainDustColor(presentationWorldPosition, out var color))
				{
					targetGroundDustColor = color;
				}
			}
			float t = 1f - Mathf.Exp(-2.8f * Mathf.Max(0f, deltaTime));
			groundDustColor = Color.Lerp(groundDustColor, targetGroundDustColor, t);
			ApplyGroundDustTint(groundSkirtSystem, groundDustColor, 0.28f, 0.48f);
			ApplyGroundDustTint(groundContactCloudSystem, groundDustColor, 0.76f, 0.96f);
			ApplyGroundDustTint(groundDirtPlumeSystem, groundDustColor, 0.68f, 0.92f);
			ApplyGroundDustTint(groundDebrisChunksSystem, groundDustColor, 0.82f, 0.98f);
		}

		private bool TrySampleTerrainDustColor(Vector3 worldPosition, out Color color)
		{
			color = targetGroundDustColor;
			Terrain terrain = groundPaletteTerrain;
			if (!ContainsTerrainPoint(terrain, worldPosition))
			{
				terrain = null;
				Terrain[] activeTerrains = Terrain.activeTerrains;
				for (int i = 0; i < activeTerrains.Length; i++)
				{
					if (ContainsTerrainPoint(activeTerrains[i], worldPosition))
					{
						terrain = activeTerrains[i];
						break;
					}
				}
				groundPaletteTerrain = terrain;
			}
			TerrainData terrainData = ((terrain != null) ? terrain.terrainData : null);
			TerrainLayer[] array = ((terrainData != null) ? terrainData.terrainLayers : null);
			if (terrainData == null || array == null || array.Length == 0 || terrainData.alphamapWidth <= 0 || terrainData.alphamapHeight <= 0)
			{
				return false;
			}
			Vector3 vector = worldPosition - terrain.transform.position;
			float num = Mathf.Clamp01(vector.x / Mathf.Max(0.001f, terrainData.size.x));
			float num2 = Mathf.Clamp01(vector.z / Mathf.Max(0.001f, terrainData.size.z));
			int x = Mathf.Clamp(Mathf.RoundToInt(num * (float)(terrainData.alphamapWidth - 1)), 0, terrainData.alphamapWidth - 1);
			int y = Mathf.Clamp(Mathf.RoundToInt(num2 * (float)(terrainData.alphamapHeight - 1)), 0, terrainData.alphamapHeight - 1);
			float[,,] alphamaps = terrainData.GetAlphamaps(x, y, 1, 1);
			int num3 = Mathf.Min(array.Length, alphamaps.GetLength(2));
			Color black = Color.black;
			float num4 = 0f;
			for (int j = 0; j < num3; j++)
			{
				float num5 = Mathf.Max(0f, alphamaps[0, 0, j]);
				if (!(num5 <= 0.0001f))
				{
					black += ResolveTerrainLayerDustColor((array[j] != null) ? array[j].name : string.Empty) * num5;
					num4 += num5;
				}
			}
			if (num4 <= 0.0001f)
			{
				return false;
			}
			color = black / num4;
			color.a = 1f;
			return true;
		}

		private static bool ContainsTerrainPoint(Terrain terrain, Vector3 worldPosition)
		{
			TerrainData terrainData = ((terrain != null) ? terrain.terrainData : null);
			if (terrainData == null)
			{
				return false;
			}
			Vector3 position = terrain.transform.position;
			if (worldPosition.x >= position.x && worldPosition.z >= position.z && worldPosition.x <= position.x + terrainData.size.x)
			{
				return worldPosition.z <= position.z + terrainData.size.z;
			}
			return false;
		}

		public static Color ResolveTerrainLayerDustColor(string layerName)
		{
			string text = (layerName ?? string.Empty).ToLowerInvariant();
			if (text.Contains("grass") || text.Contains("moss") || text.Contains("lush") || text.Contains("field"))
			{
				return new Color(0.28f, 0.43f, 0.19f, 1f);
			}
			if (text.Contains("dirt") || text.Contains("soil") || text.Contains("mud") || text.Contains("clay"))
			{
				return new Color(0.58f, 0.29f, 0.14f, 1f);
			}
			if (text.Contains("sand") || text.Contains("path") || text.Contains("dry") || text.Contains("worn"))
			{
				return new Color(0.69f, 0.5f, 0.28f, 1f);
			}
			if (text.Contains("rock") || text.Contains("stone"))
			{
				return new Color(0.43f, 0.42f, 0.38f, 1f);
			}
			return new Color(0.52f, 0.37f, 0.21f, 1f);
		}

		private static void ApplyGroundDustTint(ParticleSystem system, Color color, float lightAlpha, float darkAlpha)
		{
			if (!(system == null))
			{
				Color min = Color.Lerp(color, Color.black, 0.12f);
				Color max = Color.Lerp(color, Color.white, 0.2f);
				min.a = darkAlpha;
				max.a = lightAlpha;
				ParticleSystem.MainModule main = system.main;
				main.startColor = new ParticleSystem.MinMaxGradient(min, max);
			}
		}

		private void BuildDebrisFlecks(Material sprite)
		{
			ParticleSystem particleSystem = CreateSystem("Tornado Flying Debris", Vector3.up * 2f, sprite);
			ParticleSystem.MainModule main = particleSystem.main;
			main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(9f, 16f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.13f, 0.42f);
			main.startColor = new Color(0.28f, 0.24f, 0.19f, 0.95f);
			main.gravityModifier = 0.22f;
			main.maxParticles = 190;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			ParticleSystem.ShapeModule shape = particleSystem.shape;
			shape.enabled = true;
			shape.shapeType = ParticleSystemShapeType.Circle;
			shape.radius = 3.2f;
			ParticleSystem.EmissionModule emission = particleSystem.emission;
			emission.rateOverTime = 44f;
			particleSystem.Play();
		}

		private void BuildNatureDebrisPool()
		{
			if (IsFinalStorm)
			{
				return;
			}
			ProceduralNatureRenderer[] array = UnityEngine.Object.FindObjectsByType<ProceduralNatureRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
			List<NatureDebrisProxy> list = new List<NatureDebrisProxy>(8);
			List<NatureDebrisProxy> list2 = new List<NatureDebrisProxy>(8);
			List<NatureDebrisProxy> list3 = new List<NatureDebrisProxy>(8);
			foreach (ProceduralNatureRenderer proceduralNatureRenderer in array)
			{
				if (proceduralNatureRenderer == null || proceduralNatureRenderer.RepresentsGrass)
				{
					continue;
				}
				IReadOnlyList<GameObject> currentPrefabs = proceduralNatureRenderer.CurrentPrefabs;
				IReadOnlyList<ProceduralNaturePlacement> currentPlacements = proceduralNatureRenderer.CurrentPlacements;
				if (currentPrefabs == null || currentPlacements == null || currentPlacements.Count == 0)
				{
					continue;
				}
				for (int j = 0; j < currentPrefabs.Count; j++)
				{
					GameObject gameObject = currentPrefabs[j];
					if (!(gameObject == null))
					{
						NatureDebrisKind natureDebrisKind = ClassifyNatureDebris(gameObject.name);
						NatureDebrisProxy item = new NatureDebrisProxy
						{
							Renderer = proceduralNatureRenderer,
							PrefabIndex = j,
							Kind = natureDebrisKind
						};
						switch (natureDebrisKind)
						{
						case NatureDebrisKind.Tree:
							list.Add(item);
							break;
						case NatureDebrisKind.Rock:
							list2.Add(item);
							break;
						default:
							list3.Add(item);
							break;
						}
					}
				}
			}
			AddNatureDebrisCategory(list, 6);
			AddNatureDebrisCategory(list2, 4);
			AddNatureDebrisCategory(list3, 4);
			nextNatureDebrisActivationAt = Time.unscaledTime + 0.6f;
		}

		private void AddNatureDebrisCategory(List<NatureDebrisProxy> candidates, int count)
		{
			if (candidates == null || candidates.Count == 0)
			{
				return;
			}
			for (int i = 0; i < count; i++)
			{
				NatureDebrisProxy natureDebrisProxy = candidates[i % candidates.Count];
				IReadOnlyList<GameObject> currentPrefabs = natureDebrisProxy.Renderer.CurrentPrefabs;
				if (currentPrefabs != null && natureDebrisProxy.PrefabIndex >= 0 && natureDebrisProxy.PrefabIndex < currentPrefabs.Count)
				{
					GameObject prefab = currentPrefabs[natureDebrisProxy.PrefabIndex];
					Transform transform = BuildRenderOnlyNatureProxy(prefab, natureDebrisProxies.Count);
					if (!(transform == null))
					{
						NatureDebrisProxy item = new NatureDebrisProxy
						{
							Root = transform,
							Renderer = natureDebrisProxy.Renderer,
							PrefabIndex = natureDebrisProxy.PrefabIndex,
							Kind = natureDebrisProxy.Kind,
							SearchCursor = i * 17,
							Phase = ((float)i * 1.913f + (float)natureDebrisProxies.Count * 0.73f) % (MathF.PI * 2f),
							OrbitDirection = (((i & 1) == 0) ? 1f : (-1f))
						};
						transform.gameObject.SetActive(value: false);
						natureDebrisProxies.Add(item);
					}
				}
			}
		}

		private Transform BuildRenderOnlyNatureProxy(GameObject prefab, int poolIndex)
		{
			if (prefab == null)
			{
				return null;
			}
			GameObject gameObject = new GameObject($"Tornado Nature Debris {poolIndex + 1} ({prefab.name})");
			gameObject.transform.SetParent((presentationRoot != null) ? presentationRoot : base.transform, worldPositionStays: true);
			CloneNatureVisualHierarchy(prefab.transform, gameObject.transform);
			if (gameObject.GetComponentsInChildren<Renderer>(includeInactive: true).Length == 0)
			{
				UnityEngine.Object.Destroy(gameObject);
				return null;
			}
			return gameObject.transform;
		}

		private static void CloneNatureVisualHierarchy(Transform source, Transform destinationParent)
		{
			if (!(source == null) && !(destinationParent == null))
			{
				GameObject gameObject = new GameObject(source.name);
				Transform transform = gameObject.transform;
				transform.SetParent(destinationParent, worldPositionStays: false);
				transform.localPosition = source.localPosition;
				transform.localRotation = source.localRotation;
				transform.localScale = source.localScale;
				MeshFilter component = source.GetComponent<MeshFilter>();
				MeshRenderer component2 = source.GetComponent<MeshRenderer>();
				if (component != null && component2 != null && component.sharedMesh != null)
				{
					gameObject.AddComponent<MeshFilter>().sharedMesh = component.sharedMesh;
					MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
					meshRenderer.sharedMaterials = component2.sharedMaterials;
					meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
					meshRenderer.receiveShadows = false;
					meshRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
				}
				for (int i = 0; i < source.childCount; i++)
				{
					CloneNatureVisualHierarchy(source.GetChild(i), transform);
				}
			}
		}

		private void UpdateNatureDebrisPresentation(float presentation)
		{
			if (natureDebrisProxies.Count == 0)
			{
				return;
			}
			float unscaledTime = Time.unscaledTime;
			if (!networkDissipating.Value && presentation > 0.22f && unscaledTime >= nextNatureDebrisActivationAt)
			{
				nextNatureDebrisActivationAt = unscaledTime + Mathf.Lerp(1.15f, 0.34f, presentation);
				for (int i = 0; i < natureDebrisProxies.Count; i++)
				{
					NatureDebrisProxy natureDebrisProxy = natureDebrisProxies[i];
					if (!natureDebrisProxy.Active && TryActivateNatureDebris(natureDebrisProxy, unscaledTime))
					{
						break;
					}
				}
			}
			Vector3 vector = ((presentationRoot != null) ? presentationRoot.position : base.transform.position);
			for (int j = 0; j < natureDebrisProxies.Count; j++)
			{
				NatureDebrisProxy natureDebrisProxy2 = natureDebrisProxies[j];
				if (natureDebrisProxy2.Active && !(natureDebrisProxy2.Root == null))
				{
					float num = unscaledTime - natureDebrisProxy2.StartedAt;
					float num2 = Mathf.Clamp01(num / natureDebrisProxy2.Lifetime);
					if (num2 >= 1f || presentation <= 0.001f)
					{
						natureDebrisProxy2.Active = false;
						natureDebrisProxy2.Root.gameObject.SetActive(value: false);
						continue;
					}
					float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(num2 / 0.18f));
					float num3 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.78f, 1f, num2));
					float num4 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.78f, 1f, num2));
					float num5 = (networkDissipating.Value ? Mathf.SmoothStep(0f, 1f, presentation) : 1f);
					float t2 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(num2 / 0.78f));
					float num6 = Mathf.Lerp(natureDebrisProxy2.SourcePosition.y - vector.y, 63f, t2);
					float b = EvaluateVisibleFunnelRadius(Mathf.Max(0f, num6)) + ((natureDebrisProxy2.Kind == NatureDebrisKind.Tree) ? 6f : 3.2f);
					float num7 = Mathf.Lerp(Vector3.ProjectOnPlane(natureDebrisProxy2.SourcePosition - vector, Vector3.up).magnitude, b, t);
					num7 += num3 * Mathf.Lerp(0f, 28f, num3);
					float num8 = ((natureDebrisProxy2.Kind == NatureDebrisKind.Tree) ? 1.35f : 2.15f);
					float f = natureDebrisProxy2.Phase + num * num8 * natureDebrisProxy2.OrbitDirection;
					Vector3 vector2 = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f));
					Vector3 b2 = vector + vector2 * num7 + Vector3.up * num6;
					b2 += vector2 * Mathf.Sin(num * 3.4f + natureDebrisProxy2.Phase) * 1.4f;
					b2.y -= num3 * num3 * 9f;
					natureDebrisProxy2.Root.position = Vector3.Lerp(natureDebrisProxy2.SourcePosition, b2, t);
					Quaternion quaternion = Quaternion.Euler(num * ((natureDebrisProxy2.Kind == NatureDebrisKind.Tree) ? 75f : 190f), num * 160f * natureDebrisProxy2.OrbitDirection, num * 115f);
					natureDebrisProxy2.Root.rotation = natureDebrisProxy2.SourceRotation * quaternion;
					natureDebrisProxy2.Root.localScale = natureDebrisProxy2.SourceScale * (Mathf.Lerp(0.92f, 1f, presentation) * num4 * num5);
				}
			}
		}

		private bool TryActivateNatureDebris(NatureDebrisProxy proxy, float now)
		{
			if (proxy == null || proxy.Root == null || proxy.Renderer == null)
			{
				return false;
			}
			IReadOnlyList<ProceduralNaturePlacement> currentPlacements = proxy.Renderer.CurrentPlacements;
			if (currentPlacements == null || currentPlacements.Count == 0)
			{
				return false;
			}
			float num = Mathf.Pow(influenceRadius * 1.28f, 2f);
			int num2 = -1;
			int count = currentPlacements.Count;
			for (int i = 0; i < count; i++)
			{
				int num3 = (proxy.SearchCursor + i) % count;
				ProceduralNaturePlacement proceduralNaturePlacement = currentPlacements[num3];
				if (proceduralNaturePlacement.PrefabIndex == proxy.PrefabIndex)
				{
					float sqrMagnitude = Vector3.ProjectOnPlane(proceduralNaturePlacement.Position - base.transform.position, Vector3.up).sqrMagnitude;
					if (!(sqrMagnitude >= num))
					{
						num = sqrMagnitude;
						num2 = num3;
					}
				}
			}
			if (num2 < 0)
			{
				return false;
			}
			ProceduralNaturePlacement proceduralNaturePlacement2 = currentPlacements[num2];
			proxy.SearchCursor = (num2 + 31) % count;
			proxy.SourcePosition = proceduralNaturePlacement2.Position;
			proxy.SourceRotation = proceduralNaturePlacement2.Rotation;
			proxy.SourceScale = proceduralNaturePlacement2.Scale;
			proxy.StartedAt = now;
			proxy.Lifetime = ((proxy.Kind == NatureDebrisKind.Tree) ? 8.4f : ((proxy.Kind == NatureDebrisKind.Rock) ? 6.7f : 5.4f));
			proxy.Active = true;
			proxy.Root.SetPositionAndRotation(proxy.SourcePosition, proxy.SourceRotation);
			proxy.Root.localScale = proxy.SourceScale;
			proxy.Root.gameObject.SetActive(value: true);
			return true;
		}

		private static NatureDebrisKind ClassifyNatureDebris(string objectName)
		{
			string text = (string.IsNullOrEmpty(objectName) ? string.Empty : objectName.ToLowerInvariant());
			if (text.Contains("tree") || text.Contains("pine") || text.Contains("fir") || text.Contains("birch") || text.Contains("trunk"))
			{
				return NatureDebrisKind.Tree;
			}
			if (text.Contains("rock") || text.Contains("stone") || text.Contains("boulder"))
			{
				return NatureDebrisKind.Rock;
			}
			return NatureDebrisKind.Foliage;
		}

		private ParticleSystem CreateSystem(string childName, Vector3 localPosition, Material material)
		{
			GameObject obj = new GameObject(childName);
			obj.transform.SetParent((presentationRoot != null) ? presentationRoot : base.transform, worldPositionStays: false);
			obj.transform.localPosition = localPosition;
			ParticleSystem particleSystem = obj.AddComponent<ParticleSystem>();
			particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			ParticleSystem.MainModule main = particleSystem.main;
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.playOnAwake = false;
			ParticleSystemRenderer component = obj.GetComponent<ParticleSystemRenderer>();
			component.renderMode = ParticleSystemRenderMode.Billboard;
			component.shadowCastingMode = ShadowCastingMode.Off;
			component.receiveShadows = false;
			component.sharedMaterial = material;
			component.sortingOrder = 25;
			return particleSystem;
		}

		private static void ApplyDustFade(ParticleSystem system, float peakAlpha)
		{
			ParticleSystem.ColorOverLifetimeModule colorOverLifetime = system.colorOverLifetime;
			colorOverLifetime.enabled = true;
			Gradient gradient = new Gradient();
			gradient.SetKeys(new GradientColorKey[2]
			{
				new GradientColorKey(new Color(0.72f, 0.73f, 0.72f), 0f),
				new GradientColorKey(new Color(0.94f, 0.95f, 0.93f), 1f)
			}, new GradientAlphaKey[4]
			{
				new GradientAlphaKey(0f, 0f),
				new GradientAlphaKey(peakAlpha, 0.18f),
				new GradientAlphaKey(peakAlpha * 0.7f, 0.72f),
				new GradientAlphaKey(0f, 1f)
			});
			colorOverLifetime.color = gradient;
		}

		private static void EnsureSharedVisualResources()
		{
			if (sharedFunnelMesh == null)
			{
				sharedFunnelMesh = CreateFunnelMesh();
			}
			if (sharedGroundDebrisMesh == null)
			{
				sharedGroundDebrisMesh = CreateGroundDebrisMesh();
			}
			if (sharedDustMaterial == null)
			{
				sharedDustMaterial = CreateSpriteMaterial();
			}
			if (sharedGroundDebrisMaterial == null)
			{
				sharedGroundDebrisMaterial = CreateGroundDebrisMaterial();
			}
			if (sharedOuterFunnelMaterial == null)
			{
				sharedOuterFunnelMaterial = CreateFunnelMaterial("Tornado Funnel Outer", new Color(0.68f, 0.7f, 0.72f, 0.2f));
			}
			if (sharedInnerFunnelMaterial == null)
			{
				sharedInnerFunnelMaterial = CreateFunnelMaterial("Tornado Funnel Core", new Color(0.54f, 0.56f, 0.58f, 0.29f));
			}
		}

		private static Mesh CreateGroundDebrisMesh()
		{
			Mesh mesh = new Mesh();
			mesh.name = "Tornado Low-Poly Ground Chunk";
			mesh.hideFlags = HideFlags.HideAndDontSave;
			mesh.vertices = new Vector3[6]
			{
				new Vector3(-0.62f, -0.26f, -0.43f),
				new Vector3(0.55f, -0.22f, -0.38f),
				new Vector3(0.48f, -0.18f, 0.51f),
				new Vector3(-0.5f, -0.24f, 0.46f),
				new Vector3(-0.18f, 0.42f, -0.12f),
				new Vector3(0.24f, 0.31f, 0.18f)
			};
			mesh.triangles = new int[24]
			{
				0, 4, 1, 1, 4, 5, 1, 5, 2, 2,
				5, 3, 3, 5, 4, 3, 4, 0, 0, 1,
				2, 0, 2, 3
			};
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}

		private static Material CreateGroundDebrisMaterial()
		{
			Material material = new Material(ResolveFogFreeVisualShader())
			{
				name = "Tornado Surface Debris Chunks",
				hideFlags = HideFlags.HideAndDontSave,
				renderQueue = 3028
			};
			material.SetColor("_BaseColor", Color.white);
			material.SetColor("_Color", Color.white);
			if (material.HasProperty("_Surface"))
			{
				material.SetFloat("_Surface", 1f);
			}
			if (material.HasProperty("_Blend"))
			{
				material.SetFloat("_Blend", 0f);
			}
			if (material.HasProperty("_ZWrite"))
			{
				material.SetFloat("_ZWrite", 0f);
			}
			material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			material.DisableKeyword("_ALPHATEST_ON");
			return material;
		}

		private static Mesh CreateFunnelMesh()
		{
			Vector3[] array = new Vector3[416];
			Color[] array2 = new Color[array.Length];
			Vector2[] array3 = new Vector2[array.Length];
			int[] array4 = new int[4608];
			for (int i = 0; i <= 12; i++)
			{
				float num = (float)i / 12f;
				float num2 = Mathf.Lerp(0.75f, 17.5f, Mathf.Pow(num, 0.72f));
				float num3 = num * MathF.PI * 2.7f;
				for (int j = 0; j < 32; j++)
				{
					float num4 = (float)j / 32f * MathF.PI * 2f + num3;
					int num5 = i * 32 + j;
					float num6 = 1f + Mathf.Sin(num4 * 3f + (float)i * 0.7f) * 0.055f;
					array[num5] = new Vector3(Mathf.Cos(num4) * num2 * num6, num * 78f, Mathf.Sin(num4) * num2 * num6);
					array2[num5] = new Color(1f, 1f, 1f, Mathf.Sin(num * MathF.PI) * 0.9f);
					array3[num5] = new Vector2((float)j / 32f, num);
				}
			}
			int num7 = 0;
			for (int k = 0; k < 12; k++)
			{
				for (int l = 0; l < 32; l++)
				{
					int num8 = (l + 1) % 32;
					int num9 = k * 32 + l;
					int num10 = k * 32 + num8;
					int num11 = (k + 1) * 32 + l;
					int num12 = (k + 1) * 32 + num8;
					array4[num7++] = num9;
					array4[num7++] = num11;
					array4[num7++] = num10;
					array4[num7++] = num10;
					array4[num7++] = num11;
					array4[num7++] = num12;
					array4[num7++] = num10;
					array4[num7++] = num11;
					array4[num7++] = num9;
					array4[num7++] = num12;
					array4[num7++] = num11;
					array4[num7++] = num10;
				}
			}
			Mesh mesh = new Mesh();
			mesh.name = "Procedural Tornado Funnel";
			mesh.hideFlags = HideFlags.HideAndDontSave;
			mesh.vertices = array;
			mesh.colors = array2;
			mesh.uv = array3;
			mesh.triangles = array4;
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}

		private static Material CreateFunnelMaterial(string materialName, Color color)
		{
			Material material = new Material(ResolveFogFreeVisualShader())
			{
				name = materialName,
				hideFlags = HideFlags.HideAndDontSave,
				renderQueue = 3024
			};
			material.SetColor("_BaseColor", color);
			material.SetColor("_Color", color);
			if (material.HasProperty("_Surface"))
			{
				material.SetFloat("_Surface", 1f);
			}
			if (material.HasProperty("_Blend"))
			{
				material.SetFloat("_Blend", 0f);
			}
			if (material.HasProperty("_ZWrite"))
			{
				material.SetFloat("_ZWrite", 0f);
			}
			material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			material.DisableKeyword("_ALPHATEST_ON");
			return material;
		}

		private static Material CreateSpriteMaterial()
		{
			Texture2D texture2D = new Texture2D(64, 64, TextureFormat.RGBA32, mipChain: false)
			{
				name = "Tornado Soft Sprite",
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.HideAndDontSave
			};
			Vector2 b = new Vector2(32f, 32f);
			for (int i = 0; i < 64; i++)
			{
				for (int j = 0; j < 64; j++)
				{
					float num = Vector2.Distance(new Vector2((float)j + 0.5f, (float)i + 0.5f), b) / 32f;
					float num2 = Mathf.Clamp01(1f - num);
					texture2D.SetPixel(j, i, new Color(1f, 1f, 1f, num2 * num2));
				}
			}
			texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: true);
			Material material = new Material(ResolveFogFreeVisualShader())
			{
				name = "Tornado Dust",
				mainTexture = texture2D,
				hideFlags = HideFlags.HideAndDontSave,
				renderQueue = 3026
			};
			if (material.HasProperty("_BaseColor"))
			{
				material.SetColor("_BaseColor", Color.white);
			}
			return material;
		}

		private static Shader ResolveFogFreeVisualShader()
		{
			if (sharedFogFreeVisualShader != null)
			{
				return sharedFogFreeVisualShader;
			}
			sharedFogFreeVisualShader = Resources.Load<Shader>("NeedleInAHaystack/Shaders/TornadoFogFree") ?? Shader.Find("NeedleInAHaystack/Tornado Fog-Free Transparent") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
			return sharedFogFreeVisualShader;
		}

		protected override void __initializeVariables()
		{
			if (networkFinalStorm == null)
			{
				throw new Exception("TornadoAgent.networkFinalStorm cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkFinalStorm.Initialize(this);
			__nameNetworkVariable(networkFinalStorm, "networkFinalStorm");
			NetworkVariableFields.Add(networkFinalStorm);
			if (uprootedTrees == null)
			{
				throw new Exception("TornadoAgent.uprootedTrees cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			uprootedTrees.Initialize(this);
			__nameNetworkVariable(uprootedTrees, "uprootedTrees");
			NetworkVariableFields.Add(uprootedTrees);
			if (networkDissipating == null)
			{
				throw new Exception("TornadoAgent.networkDissipating cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkDissipating.Initialize(this);
			__nameNetworkVariable(networkDissipating, "networkDissipating");
			NetworkVariableFields.Add(networkDissipating);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(3124791088u, __rpc_handler_3124791088, "EmitStrippedPiecesRpc", RpcInvokePermission.Server);
			__registerRpc(3178985894u, __rpc_handler_3178985894, "SetCapturedHayPresentationRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_3124791088(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out SearchPileMode value2, default(FastBufferWriter.ForEnums));
				((TornadoAgent)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((TornadoAgent)target).EmitStrippedPiecesRpc(value, value2);
				((TornadoAgent)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3178985894(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out double value3, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out double value4, default(FastBufferWriter.ForPrimitives));
				((TornadoAgent)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((TornadoAgent)target).SetCapturedHayPresentationRpc(value, value2, value3, value4);
				((TornadoAgent)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "TornadoAgent";
		}
	}
}

