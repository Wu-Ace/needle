using System;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Jobs;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	[ExecuteAlways]
	[DisallowMultipleComponent]
	public sealed class HayExcavationCollider : MonoBehaviour
	{
		internal struct CollisionCookJob : IJob
		{
			public int MeshId;

			public MeshColliderCookingOptions Options;

			public void Execute()
			{
				Physics.BakeMesh(MeshId, convex: false, Options);
			}
		}

		private struct DynamicBodyInterest
		{
			public Rigidbody Body;

			public Bounds LocalBounds;
		}

        private sealed class Chunk
		{
			public GameObject GameObject;

			public Mesh Mesh;

			public MeshCollider Collider;

			public int AngularStart;

			public int AngularCount;

			public int ElevationStart;

			public int ElevationCount;

			public Bounds LocalBounds;

			public Bounds WorldBounds;

			public bool HasLocalBounds;

			public bool HasSparseCollision;

			public Mesh Next;

			public JobHandle Cook;

			public bool Cooking;

			public bool ActivateOnSwap;

			public readonly List<Vector3> Vertices = new List<Vector3>(256);

			public readonly List<int> Triangles = new List<int>(2048);
		}

		private static readonly ProfilerMarker ChunkActivationMarker = new ProfilerMarker("Needle.Hay.ChunkActivation");

		private static readonly ProfilerMarker ActorFloorsMarker = new ProfilerMarker("Needle.Hay.ActorFloors");

		private static readonly ProfilerMarker RebuildDirtyMarker = new ProfilerMarker("Needle.Hay.RebuildDirty");

		private static readonly ProfilerMarker InteriorChunkMarker = new ProfilerMarker("Needle.Hay.ColliderInterior");

		private static readonly ProfilerMarker ExteriorChunkMarker = new ProfilerMarker("Needle.Hay.ColliderExterior");

		private static readonly ProfilerMarker CellCommitsMarker = new ProfilerMarker("Needle.Hay.CellCommits");

		private static readonly ProfilerMarker ColliderRebuildMarker = new ProfilerMarker("Needle.Hay.ColliderRebuild");

		private static readonly ProfilerMarker CookSwapMarker = new ProfilerMarker("Needle.Hay.CookSwap");

		internal static bool DeferCooksForTesting;

		private const float BackgroundRuntimeRebuildIntervalSeconds = 0.18f;

		private const float RuntimePlayerRefreshSeconds = 0.35f;

		private const float MissingPlayerRefreshSeconds = 0.05f;

		private const float RuntimeDynamicBodyRefreshSeconds = 0.12f;

		private const float PlayerChunkActivationPadding = 1.25f;

		private const float PlayerChunkDeactivationPadding = 2.25f;

		private const float DynamicChunkActivationPadding = 1f;

		private const float DynamicChunkDeactivationPadding = 1.75f;

		private const float PlayerPredictionSeconds = 0.45f;

		private const float DynamicBodyPredictionSeconds = 0.35f;

		private const float MaximumPredictionDistance = 6f;

		private const float DynamicBodyDiscoveryPadding = 8f;

		private const float ChunkReleaseHoldSeconds = 0.45f;

		private const int MaximumDynamicOverlapColliders = 512;

		private const int MaximumTrackedPriorityBodies = 128;

		private const int DynamicDiscoveryPartitionsPerAxis = 2;

		private const int MaximumSaturatedDynamicRegions = 4;

		private const float FullyClearedEpsilon = 1E-06f;

		private const byte PendingInteriorCommit = 1;

		private const byte PendingSurfaceCommit = 2;

		[Header("Layout")]
		[SerializeField]
		private HayDomeLayout layout;

		[Header("Collider Chunks")]
		[SerializeField]
		[Range(1f, 32f)]
		private int angularCellsPerChunk = 8;

		[SerializeField]
		[Range(1f, 16f)]
		private int elevationCellsPerChunk = 4;

		[SerializeField]
		[Range(1f, 16f)]
		private int maximumChunkRebuildsPerTick = 2;

		[SerializeField]
		[Min(0.01f)]
		private float rebuildIntervalSeconds = 0.05f;

		[SerializeField]
		[Range(0.2f, 1f)]
		private float collisionDepthExponent = 0.72f;

		[SerializeField]
		[HideInInspector]
		private float strandEnvelopePadding = 0.22f;

		internal const float SurfaceInset = 0.045f;

		[Tooltip("Optional authored full-dome collider replaced by these deformable chunks.")]
		[SerializeField]
		private Collider monolithicSurfaceToDisable;

		private HayDomeLayout activeLayout;

		private float[] cellRemaining;

		private ushort[] cellVerticalOccupancy;

		private readonly Dictionary<int, SparseHayCollisionCell> sparseCells = new Dictionary<int, SparseHayCollisionCell>();

		private readonly HashSet<int> builtSparseCells = new HashSet<int>();

		private Chunk[] chunks = Array.Empty<Chunk>();

		private Chunk[] exteriorSurfaceChunks = Array.Empty<Chunk>();

		private bool[] chunkDirty = Array.Empty<bool>();

		private bool[] exteriorSurfaceDirty = Array.Empty<bool>();

		private long[] chunkDirtyOrder = Array.Empty<long>();

		private long[] exteriorSurfaceDirtyOrder = Array.Empty<long>();

		private long nextDirtyOrder;

		private readonly Dictionary<Mesh, uint> collisionMeshRevisions = new Dictionary<Mesh, uint>();

		private uint collisionMeshRevision;

		private int lastRuntimeRebuildFrame = -1;

		private int pendingCookCount;

		private bool deferringCooks;

		private int dirtyInteriorChunkCount;

		private int dirtyExteriorSurfaceCount;

		private int angularChunkCount;

		private int elevationChunkCount;

		private double nextRebuildAt;

		private double nextPlayerRefreshAt;

		private double nextDynamicBodyRefreshAt;

		private int runtimeChunkRebuildCount;

		private double lastRuntimeChunkRebuildMilliseconds;

		private double maximumRuntimeChunkRebuildMilliseconds;

		private bool initialized;

		private Bounds worldBounds;

		private bool[] chunksNeeded = Array.Empty<bool>();

		private bool[] exteriorSurfaceChunksNeeded = Array.Empty<bool>();

		private byte[] pendingCellCommitRequirements = Array.Empty<byte>();

		private bool[] pendingCellCommitQueued = Array.Empty<bool>();

		private readonly List<int> pendingCellCommits = new List<int>(64);

		private double[] chunkLastNeededAt = Array.Empty<double>();

		private readonly List<PhysicsPlayerController> runtimePlayers = new List<PhysicsPlayerController>(4);

		private readonly Collider[] dynamicOverlapBuffer = new Collider[512];

		private readonly List<DynamicBodyInterest> runtimeDynamicBodies = new List<DynamicBodyInterest>(32);

		private readonly Dictionary<int, int> dynamicBodyIndices = new Dictionary<int, int>(32);

		private readonly HashSet<int> rejectedDiscoveryBodyIds = new HashSet<int>();

		private readonly Bounds[] saturatedDynamicRegions = new Bounds[4];

		private int saturatedDynamicRegionCount;

		private PhysicsMaterial runtimeHayPhysicsMaterial;

		private Bounds[] chunkColumnBounds = Array.Empty<Bounds>();

		private bool[] chunkColumnHasBounds = Array.Empty<bool>();

		private Bounds interiorChunkUnionBounds;

		private bool hasInteriorChunkUnionBounds;

		private const float SleepingBodyInteriorMargin = 0.25f;

		private float[] cornerCos;

		private float[] cornerSin;

		private float[] cornerRadial;

		private float[] cornerApexPadding;

		private float[] cornerSurfaceTop;

		private int cornerAngularCells = -1;

		private int cornerElevationCells = -1;

		private int cornerDistribution = -1;

		private float cornerRadius = float.NaN;

		private float cornerHeight = float.NaN;

		private static bool DeferRuntimeCooks
		{
			get
			{
				if (!Application.isPlaying)
				{
					return DeferCooksForTesting;
				}
				return true;
			}
		}

		public HayDomeLayout Layout => activeLayout;

		public float StrandEnvelopePadding => strandEnvelopePadding;

		public Vector3Int CellGrid => activeLayout.cellGrid;

		public int CellCount
		{
			get
			{
				float[] array = cellRemaining;
				if (array == null)
				{
					return GetCellCount(activeLayout.Validated().cellGrid);
				}
				return array.Length;
			}
		}

		public int ChunkCount
		{
			get
			{
				Chunk[] array = chunks;
				if (array == null)
				{
					return 0;
				}
				return array.Length;
			}
		}

		public int ExteriorSurfaceChunkCount
		{
			get
			{
				Chunk[] array = exteriorSurfaceChunks;
				if (array == null)
				{
					return 0;
				}
				return array.Length;
			}
		}

		public int DirtyChunkCount => dirtyInteriorChunkCount + dirtyExteriorSurfaceCount;

		public int PendingInteriorRebuildCount => dirtyInteriorChunkCount;

		public int PendingExteriorSurfaceRebuildCount => dirtyExteriorSurfaceCount;

		public int RuntimeChunkRebuildCount => runtimeChunkRebuildCount;

		internal bool RebuiltThisFrame => lastRuntimeRebuildFrame == Time.frameCount;

		public double LastRuntimeChunkRebuildMilliseconds => lastRuntimeChunkRebuildMilliseconds;

		public double MaximumRuntimeChunkRebuildMilliseconds => maximumRuntimeChunkRebuildMilliseconds;

		public Bounds WorldBounds => worldBounds;

		public Collider MonolithicSurfaceCollider => monolithicSurfaceToDisable;

		public event Action<int, float, ushort> CellStateCommitted;

		internal ushort MovementOccupancy(int cell)
		{
			if (cellVerticalOccupancy == null || (uint)cell >= cellVerticalOccupancy.Length)
			{
				return ushort.MaxValue;
			}
			return HayDomeRenderer.SettledMask(cell, cellVerticalOccupancy[cell]);
		}

		internal void RefreshSettledCollision()
		{
			if (initialized)
			{
				MarkAllChunksDirty();
			}
		}

		internal void SetSparseCell(int cell, SparseHayCollisionCell detail)
		{
			if (!sparseCells.TryGetValue(cell, out var value) || !detail.SameAs(value))
			{
				sparseCells[cell] = detail;
				MarkCellDirty(cell, exteriorSurfaceChanged: true, queueCommit: true);
			}
		}

		internal void RemoveSparseCell(int cell)
		{
			if (sparseCells.Remove(cell))
			{
				MarkCellDirty(cell, exteriorSurfaceChanged: true, queueCommit: true);
			}
		}

		internal bool TryGetSparseOccupancy(int cell, Vector3 localPoint, out bool occupied)
		{
			occupied = false;
			if (!sparseCells.TryGetValue(cell, out var value))
			{
				return false;
			}
			occupied = value.Contains(localPoint);
			return true;
		}

		internal void ClearSparseCells()
		{
			if (sparseCells.Count != 0)
			{
				sparseCells.Clear();
				if (initialized)
				{
					MarkAllChunksDirty();
				}
			}
		}

		public uint GetCollisionMeshRevision(Mesh mesh)
		{
			if (!(mesh != null) || !collisionMeshRevisions.TryGetValue(mesh, out var value))
			{
				return 0u;
			}
			return value;
		}

		private void OnEnable()
		{
			if (!initialized)
			{
				Configure(layout);
				return;
			}
			SetChunkObjectsActive(active: true);
			SetExteriorSurfaceObjectsActive(active: true);
			nextPlayerRefreshAt = 0.0;
			nextDynamicBodyRefreshAt = 0.0;
			SetMonolithicSurfaceEnabled(!base.isActiveAndEnabled);
		}

		private void OnDisable()
		{
			SetChunkObjectsActive(active: false);
			SetExteriorSurfaceObjectsActive(active: false);
			SetMonolithicSurfaceEnabled(enabled: true);
		}

		private void OnDestroy()
		{
			ReleaseChunks(destroyChunkObjects: false);
			if (runtimeHayPhysicsMaterial != null)
			{
				DestroyGeneratedObject(runtimeHayPhysicsMaterial);
				runtimeHayPhysicsMaterial = null;
			}
		}

		private void OnValidate()
		{
			angularCellsPerChunk = Mathf.Clamp(angularCellsPerChunk, 1, 32);
			elevationCellsPerChunk = Mathf.Clamp(elevationCellsPerChunk, 1, 16);
			maximumChunkRebuildsPerTick = Mathf.Clamp(maximumChunkRebuildsPerTick, 1, 16);
			rebuildIntervalSeconds = Mathf.Max(0.01f, rebuildIntervalSeconds);
			collisionDepthExponent = Mathf.Clamp(collisionDepthExponent, 0.2f, 1f);
			strandEnvelopePadding = Mathf.Clamp(strandEnvelopePadding, 0f, 0.5f);
		}

		private void LateUpdate()
		{
			if (!initialized)
			{
				return;
			}
			if (pendingCookCount > 0 && ApplyPendingCooks() > 0)
			{
				using (ChunkActivationMarker.Auto())
				{
					UpdateRuntimeChunkActivation();
				}
			}
			if (DirtyChunkCount != 0)
			{
				double realtimeSinceStartupAsDouble = Time.realtimeSinceStartupAsDouble;
				if (Application.isPlaying)
				{
					RebuildRuntimeDirty(realtimeSinceStartupAsDouble, Time.frameCount);
				}
				else if (!(realtimeSinceStartupAsDouble < nextRebuildAt))
				{
					nextRebuildAt = realtimeSinceStartupAsDouble + (double)rebuildIntervalSeconds;
					RebuildDirtyNow(maximumChunkRebuildsPerTick);
				}
			}
		}

		private void RebuildRuntimeDirty(double now, int frame)
		{
			if (!initialized || DirtyChunkCount == 0 || lastRuntimeRebuildFrame == frame || (!HasActorInterestedDirtyWork() && now < nextRebuildAt))
			{
				return;
			}
			lastRuntimeRebuildFrame = frame;
			nextRebuildAt = now + (double)Mathf.Max(rebuildIntervalSeconds, 0.18f);
			long timestamp = Stopwatch.GetTimestamp();
			deferringCooks = DeferRuntimeCooks;
			int num;
			try
			{
				using (ColliderRebuildMarker.Auto())
				{
					num = RebuildDirtyNow(1);
				}
			}
			finally
			{
				deferringCooks = false;
			}
			if (num > 0)
			{
				double val = (double)(Stopwatch.GetTimestamp() - timestamp) * 1000.0 / (double)Stopwatch.Frequency;
				runtimeChunkRebuildCount += num;
				lastRuntimeChunkRebuildMilliseconds = val;
				maximumRuntimeChunkRebuildMilliseconds = Math.Max(maximumRuntimeChunkRebuildMilliseconds, val);
			}
		}

		private void CommitMissingActorFloors()
		{
			for (int i = 0; i < chunks.Length; i++)
			{
				Chunk chunk = chunks[i];
				if (chunksNeeded[i] && chunkDirty[i] && !(chunk?.GameObject == null) && !chunk.GameObject.activeSelf)
				{
					chunkDirty[i] = false;
					dirtyInteriorChunkCount--;
					RebuildChunk(chunk);
					if (chunk.HasLocalBounds)
					{
						ActivateChunk(chunk);
					}
					if (chunk.Mesh != null)
					{
						collisionMeshRevisions[chunk.Mesh] = ++collisionMeshRevision;
					}
					runtimeChunkRebuildCount++;
				}
			}
			PublishReadyCellCommits();
		}

		private void FixedUpdate()
		{
			if (!initialized)
			{
				return;
			}
			using (ChunkActivationMarker.Auto())
			{
				UpdateRuntimeChunkActivation();
			}
			if (!Application.isPlaying)
			{
				return;
			}
			int num = ((pendingCookCount > 0) ? ApplyPendingCooks() : 0);
			using (ActorFloorsMarker.Auto())
			{
				CommitMissingActorFloors();
			}
			long num2 = runtimeChunkRebuildCount;
			using (RebuildDirtyMarker.Auto())
			{
				RebuildRuntimeDirty(Time.realtimeSinceStartupAsDouble, Time.frameCount);
			}
			if (runtimeChunkRebuildCount != num2 || num > 0)
			{
				using (ChunkActivationMarker.Auto())
				{
					UpdateRuntimeChunkActivation();
				}
			}
		}

		public void Configure(HayDomeLayout value)
		{
			HayDomeLayout other = value.Validated();
			collisionDepthExponent = other.DepthExponent;
			if (initialized && activeLayout.SamePiles(other) && activeLayout.cellGrid == other.cellGrid && activeLayout.distributionVersion == other.distributionVersion && Mathf.Approximately(activeLayout.radius, other.radius) && Mathf.Approximately(activeLayout.height, other.height))
			{
				layout = other;
				activeLayout.strandCount = other.strandCount;
				activeLayout.seed = other.seed;
				SetWorldCenter(other.center);
				SetMonolithicSurfaceEnabled(!base.isActiveAndEnabled);
				return;
			}
			layout = other;
			activeLayout = other;
			UpdateBounds();
			if (monolithicSurfaceToDisable == null)
			{
				monolithicSurfaceToDisable = GetComponent<MeshCollider>();
			}
			SetMonolithicSurfaceEnabled(!base.isActiveAndEnabled);
			ReleaseChunks(destroyChunkObjects: true);
			EnsureRuntimeHayPhysicsMaterial();
			int cellCount = GetCellCount(other.cellGrid);
			cellRemaining = new float[cellCount];
			sparseCells.Clear();
			builtSparseCells.Clear();
			cellVerticalOccupancy = new ushort[cellCount];
			pendingCellCommitRequirements = new byte[cellCount];
			pendingCellCommitQueued = new bool[cellCount];
			pendingCellCommits.Clear();
			Array.Fill(cellRemaining, 1f);
			Array.Fill(cellVerticalOccupancy, ushort.MaxValue);
			CreateChunks();
			initialized = true;
			MarkAllChunksDirty();
			RebuildDirtyNow(int.MaxValue);
			if (!base.isActiveAndEnabled)
			{
				SetChunkObjectsActive(active: false);
				SetExteriorSurfaceObjectsActive(active: false);
			}
		}

		public void Configure(Vector3 center, float radius, float height, Vector3Int cellGrid)
		{
			HayDomeLayout value = HayDomeLayout.Default;
			value.center = center;
			value.radius = radius;
			value.height = height;
			value.cellGrid = cellGrid;
			Configure(value);
		}

		public void SetWorldCenter(Vector3 center)
		{
			if (float.IsNaN(center.x) || float.IsInfinity(center.x) || float.IsNaN(center.y) || float.IsInfinity(center.y) || float.IsNaN(center.z) || float.IsInfinity(center.z))
			{
				return;
			}
			layout.center = center;
			activeLayout.center = center;
			UpdateBounds();
			if (chunks == null)
			{
				return;
			}
			for (int i = 0; i < chunks.Length; i++)
			{
				if (chunks[i]?.GameObject != null)
				{
					chunks[i].GameObject.transform.position = activeLayout.CenterForCell(chunks[i].AngularStart);
					UpdateChunkWorldBounds(chunks[i]);
				}
			}
			for (int j = 0; j < exteriorSurfaceChunks.Length; j++)
			{
				if (!(exteriorSurfaceChunks[j]?.GameObject == null))
				{
					exteriorSurfaceChunks[j].GameObject.transform.position = activeLayout.CenterForCell(exteriorSurfaceChunks[j].AngularStart);
					UpdateChunkWorldBounds(exteriorSurfaceChunks[j]);
				}
			}
			nextDynamicBodyRefreshAt = 0.0;
		}

		public void SetMonolithicSurfaceCollider(Collider configuredCollider)
		{
			if (monolithicSurfaceToDisable != null && monolithicSurfaceToDisable != configuredCollider && !base.isActiveAndEnabled)
			{
				monolithicSurfaceToDisable.enabled = true;
			}
			monolithicSurfaceToDisable = configuredCollider;
			SetMonolithicSurfaceEnabled(!base.isActiveAndEnabled);
		}

		public void SetCellRemaining01(int cellIndex, float remaining)
		{
			if (cellRemaining != null && (uint)cellIndex < (uint)cellRemaining.Length)
			{
				float num = Mathf.Clamp01(remaining);
				if (!Mathf.Approximately(cellRemaining[cellIndex], num))
				{
					ushort occupancyMask = MovementOccupancy(cellIndex);
					float a = EvaluateExteriorSurfaceHeight01(cellRemaining[cellIndex], collisionDepthExponent, occupancyMask);
					bool flag = sparseCells.Remove(cellIndex);
					cellRemaining[cellIndex] = num;
					float b = EvaluateExteriorSurfaceHeight01(num, collisionDepthExponent, occupancyMask);
					MarkCellDirty(cellIndex, flag || !Mathf.Approximately(a, b), queueCommit: true);
				}
			}
		}

		public void SetCellVerticalOccupancy(int cellIndex, ushort occupancyMask)
		{
			if (cellVerticalOccupancy != null && (uint)cellIndex < (uint)cellVerticalOccupancy.Length && cellVerticalOccupancy[cellIndex] != occupancyMask)
			{
				sparseCells.Remove(cellIndex);
				cellVerticalOccupancy[cellIndex] = occupancyMask;
				MarkCellDirty(cellIndex, exteriorSurfaceChanged: true, queueCommit: true);
			}
		}

		public void ApplyCellSnapshot(IReadOnlyList<float> remainingByCell)
		{
			if (!initialized || cellRemaining == null)
			{
				Configure(layout);
			}
			float[] array = cellRemaining;
			int num = ((array != null) ? array.Length : 0);
			for (int i = 0; i < num; i++)
			{
				cellRemaining[i] = ((remainingByCell != null && i < remainingByCell.Count) ? Mathf.Clamp01(remainingByCell[i]) : 1f);
			}
			MarkAllChunksDirty();
			if (!Application.isPlaying)
			{
				RebuildDirtyNow(int.MaxValue);
			}
		}

		public void ApplyVerticalOccupancySnapshot(IReadOnlyList<ushort> occupancyByCell)
		{
			if (!initialized || cellVerticalOccupancy == null)
			{
				Configure(layout);
			}
			ushort[] array = cellVerticalOccupancy;
			int num = ((array != null) ? array.Length : 0);
			for (int i = 0; i < num; i++)
			{
				cellVerticalOccupancy[i] = ((occupancyByCell != null && i < occupancyByCell.Count) ? occupancyByCell[i] : ushort.MaxValue);
			}
			MarkAllChunksDirty();
			if (!Application.isPlaying)
			{
				RebuildDirtyNow(int.MaxValue);
			}
		}

		public float GetCellRemaining01(int cellIndex)
		{
			if (cellRemaining == null || (uint)cellIndex >= (uint)cellRemaining.Length)
			{
				return 0f;
			}
			return cellRemaining[cellIndex];
		}

		public void ResetDepletion()
		{
			ClearSparseCells();
			if (cellRemaining == null)
			{
				Configure(layout);
				return;
			}
			Array.Fill(cellRemaining, 1f);
			if (cellVerticalOccupancy == null || cellVerticalOccupancy.Length != cellRemaining.Length)
			{
				cellVerticalOccupancy = new ushort[cellRemaining.Length];
			}
			Array.Fill(cellVerticalOccupancy, ushort.MaxValue);
			MarkAllChunksDirty();
			if (!Application.isPlaying)
			{
				RebuildDirtyNow(int.MaxValue);
			}
		}

		public int RebuildDirtyNow(int maxChunks)
		{
			if (!deferringCooks && pendingCookCount > 0)
			{
				ApplyPendingCooks();
			}
			int num = Mathf.Max(0, maxChunks);
			int i;
			for (i = 0; i < num; i++)
			{
				if (!TryTakeNextDirtyCollisionWork(out var exteriorSurface, out var chunkIndex))
				{
					break;
				}
				Chunk chunk = (exteriorSurface ? exteriorSurfaceChunks[chunkIndex] : chunks[chunkIndex]);
				if (exteriorSurface)
				{
					using (ExteriorChunkMarker.Auto())
					{
						RebuildExteriorSurfaceChunk(chunk);
					}
				}
				else
				{
					using (InteriorChunkMarker.Auto())
					{
						RebuildChunk(chunk);
					}
				}
				if (chunk?.Mesh != null && !chunk.Cooking)
				{
					collisionMeshRevisions[chunk.Mesh] = ++collisionMeshRevision;
				}
			}
			using (CellCommitsMarker.Auto())
			{
				PublishReadyCellCommits();
				return i;
			}
		}

		public static float EvaluateCollisionHeight01(float remaining01, float exponent)
		{
			float num = Mathf.Clamp01(remaining01);
			if (num <= 1E-06f)
			{
				return 0f;
			}
			return Mathf.Pow(num, Mathf.Clamp(exponent, 0.2f, 1f));
		}

		public static bool ShouldEmitCell(float remaining01)
		{
			return Mathf.Clamp01(remaining01) > 1E-06f;
		}

		public static float EvaluateExteriorSurfaceHeight01(float remaining01, float exponent, ushort occupancyMask)
		{
			float num = EvaluateCollisionHeight01(remaining01, exponent);
			if (num <= 1E-06f || occupancyMask == 0)
			{
				return 0f;
			}
			int num2 = 16;
			for (int num3 = num2 - 1; num3 >= 0; num3--)
			{
				if ((occupancyMask & (1 << num3)) != 0 && !((float)num3 / (float)num2 >= num))
				{
					return Mathf.Min(num, (float)(num3 + 1) / (float)num2);
				}
			}
			return 0f;
		}

		private void EnsureRuntimeHayPhysicsMaterial()
		{
			if (!(runtimeHayPhysicsMaterial != null))
			{
				runtimeHayPhysicsMaterial = new PhysicsMaterial("Hay Dome Low Friction")
				{
					hideFlags = HideFlags.HideAndDontSave,
					staticFriction = 0f,
					dynamicFriction = 0f,
					bounciness = 0f,
					frictionCombine = PhysicsMaterialCombine.Minimum,
					bounceCombine = PhysicsMaterialCombine.Minimum
				};
			}
		}

		private void CreateChunks()
		{
			int x = activeLayout.cellGrid.x;
			int y = activeLayout.cellGrid.y;
			angularChunkCount = Mathf.CeilToInt((float)x / (float)angularCellsPerChunk);
			elevationChunkCount = Mathf.CeilToInt((float)y / (float)elevationCellsPerChunk);
			chunks = new Chunk[angularChunkCount * elevationChunkCount];
			exteriorSurfaceChunks = new Chunk[angularChunkCount];
			chunkDirty = new bool[chunks.Length];
			exteriorSurfaceDirty = new bool[exteriorSurfaceChunks.Length];
			chunkDirtyOrder = new long[chunks.Length];
			exteriorSurfaceDirtyOrder = new long[exteriorSurfaceChunks.Length];
			chunksNeeded = new bool[chunks.Length];
			exteriorSurfaceChunksNeeded = new bool[exteriorSurfaceChunks.Length];
			chunkLastNeededAt = new double[chunks.Length];
			Array.Fill(chunkLastNeededAt, double.NegativeInfinity);
			int num = 0;
			for (int i = 0; i < elevationChunkCount; i++)
			{
				int num2 = i * elevationCellsPerChunk;
				int elevationCount = Mathf.Min(elevationCellsPerChunk, y - num2);
				for (int j = 0; j < angularChunkCount; j++)
				{
					int num3 = j * angularCellsPerChunk;
					int angularCount = Mathf.Min(angularCellsPerChunk, x - num3);
					GameObject gameObject = new GameObject($"Hay Collision Chunk {j}:{i}");
					gameObject.hideFlags = HideFlags.HideAndDontSave;
					gameObject.layer = base.gameObject.layer;
					gameObject.transform.SetParent(base.transform, worldPositionStays: true);
					gameObject.transform.SetPositionAndRotation(activeLayout.CenterForCell(num3), Quaternion.identity);
					Vector3 lossyScale = base.transform.lossyScale;
					gameObject.transform.localScale = new Vector3(SafeReciprocal(lossyScale.x), SafeReciprocal(lossyScale.y), SafeReciprocal(lossyScale.z));
					Mesh mesh = new Mesh
					{
						name = $"Hay Collision {j}:{i}",
						hideFlags = HideFlags.HideAndDontSave
					};
					mesh.MarkDynamic();
					MeshCollider meshCollider = gameObject.AddComponent<MeshCollider>();
					meshCollider.convex = false;
					meshCollider.cookingOptions = MeshColliderCookingOptions.UseFastMidphase;
					meshCollider.material = runtimeHayPhysicsMaterial;
					chunks[num++] = new Chunk
					{
						GameObject = gameObject,
						Mesh = mesh,
						Collider = meshCollider,
						AngularStart = num3,
						AngularCount = angularCount,
						ElevationStart = num2,
						ElevationCount = elevationCount
					};
				}
			}
			for (int k = 0; k < angularChunkCount; k++)
			{
				int num4 = k * angularCellsPerChunk;
				int angularCount2 = Mathf.Min(angularCellsPerChunk, x - num4);
				GameObject gameObject2 = new GameObject($"Hay Exterior Collision {k}");
				gameObject2.hideFlags = HideFlags.HideAndDontSave;
				gameObject2.layer = base.gameObject.layer;
				gameObject2.transform.SetParent(base.transform, worldPositionStays: true);
				gameObject2.transform.SetPositionAndRotation(activeLayout.CenterForCell(num4), Quaternion.identity);
				Vector3 lossyScale2 = base.transform.lossyScale;
				gameObject2.transform.localScale = new Vector3(SafeReciprocal(lossyScale2.x), SafeReciprocal(lossyScale2.y), SafeReciprocal(lossyScale2.z));
				Mesh mesh2 = new Mesh
				{
					name = $"Hay Exterior Collision {k}",
					hideFlags = HideFlags.HideAndDontSave
				};
				mesh2.MarkDynamic();
				MeshCollider meshCollider2 = gameObject2.AddComponent<MeshCollider>();
				meshCollider2.convex = false;
				meshCollider2.cookingOptions = MeshColliderCookingOptions.EnableMeshCleaning | MeshColliderCookingOptions.WeldColocatedVertices | MeshColliderCookingOptions.UseFastMidphase;
				meshCollider2.material = runtimeHayPhysicsMaterial;
				exteriorSurfaceChunks[k] = new Chunk
				{
					GameObject = gameObject2,
					Mesh = mesh2,
					Collider = meshCollider2,
					AngularStart = num4,
					AngularCount = angularCount2,
					ElevationStart = 0,
					ElevationCount = y
				};
			}
		}

		private void RebuildChunk(Chunk chunk)
		{
			if (chunk == null || chunk.Mesh == null || chunk.Collider == null)
			{
				return;
			}
			List<Vector3> vertices = chunk.Vertices;
			List<int> triangles = chunk.Triangles;
			vertices.Clear();
			triangles.Clear();
			int num = chunk.AngularCount * chunk.ElevationCount * 8;
			int num2 = chunk.AngularCount * chunk.ElevationCount * 60;
			if (vertices.Capacity < num)
			{
				vertices.Capacity = num;
			}
			if (triangles.Capacity < num2)
			{
				triangles.Capacity = num2;
			}
			int x = activeLayout.cellGrid.x;
			bool hasSparseCollision = chunk.HasSparseCollision;
			chunk.HasSparseCollision = false;
			for (int i = 0; i < chunk.ElevationCount; i++)
			{
				int num3 = chunk.ElevationStart + i;
				for (int j = 0; j < chunk.AngularCount; j++)
				{
					int num4 = chunk.AngularStart + j;
					int num5 = num3 * x + num4;
					builtSparseCells.Remove(num5);
					if (ShouldEmitCell(cellRemaining[num5]) && MovementOccupancy(num5) != 0)
					{
						if (sparseCells.TryGetValue(num5, out var value))
						{
							value.Append(vertices, triangles);
							builtSparseCells.Add(num5);
							chunk.HasSparseCollision = true;
						}
						else
						{
							AppendOccupiedCellSegments(vertices, triangles, num4, num3, cellRemaining[num5], MovementOccupancy(num5));
						}
					}
				}
			}
			if (hasSparseCollision || chunk.HasSparseCollision)
			{
				MarkExteriorSurfaceDirty(ResolveSurfaceChunkIndex(chunk.AngularStart));
				MarkExteriorSurfaceDirty(ResolveSurfaceChunkIndex(activeLayout.AdjacentAngular(chunk.AngularStart, -1)));
			}
			PublishChunkMesh(chunk, chunk.HasSparseCollision);
			if (chunk.HasSparseCollision && !chunk.Cooking && chunk.HasLocalBounds)
			{
				chunk.GameObject.SetActive(value: true);
			}
		}

		private void PublishChunkMesh(Chunk chunk, bool activateOnSwap)
		{
			List<Vector3> vertices = chunk.Vertices;
			List<int> triangles = chunk.Triangles;
			CancelCook(chunk);
			if (deferringCooks && triangles.Count > 0)
			{
				if ((object)chunk.Next == null)
				{
					chunk.Next = NewCollisionMesh(chunk.Mesh.name);
				}
				FillMesh(chunk.Next, vertices, triangles);
				chunk.Cook = new CollisionCookJob
				{
					MeshId = chunk.Next.GetInstanceID(),
					Options = chunk.Collider.cookingOptions
				}.Schedule();
				JobHandle.ScheduleBatchedJobs();
				chunk.Cooking = true;
				chunk.ActivateOnSwap = activateOnSwap;
				pendingCookCount++;
			}
			else
			{
				chunk.Collider.sharedMesh = null;
				chunk.Mesh.Clear(keepVertexLayout: false);
				if (triangles.Count == 0)
				{
					chunk.HasLocalBounds = false;
					chunk.Collider.enabled = false;
					return;
				}
				FillMesh(chunk.Mesh, vertices, triangles);
				chunk.LocalBounds = chunk.Mesh.bounds;
				chunk.HasLocalBounds = true;
				UpdateChunkWorldBounds(chunk);
				chunk.Collider.sharedMesh = chunk.Mesh;
				chunk.Collider.enabled = true;
			}
		}

		private static void FillMesh(Mesh mesh, List<Vector3> vertices, List<int> triangles)
		{
			mesh.Clear(keepVertexLayout: false);
			mesh.indexFormat = ((vertices.Count > 65535) ? IndexFormat.UInt32 : IndexFormat.UInt16);
			mesh.SetVertices(vertices);
			mesh.SetTriangles(triangles, 0, calculateBounds: true);
			mesh.RecalculateBounds();
		}

		private static Mesh NewCollisionMesh(string name)
		{
			Mesh mesh = new Mesh();
			mesh.name = name;
			mesh.hideFlags = HideFlags.HideAndDontSave;
			mesh.MarkDynamic();
			return mesh;
		}

		private void CancelCook(Chunk chunk)
		{
			if (chunk != null && chunk.Cooking)
			{
				chunk.Cook.Complete();
				chunk.Cooking = false;
				pendingCookCount--;
			}
		}

		private int ApplyPendingCooks()
		{
			if (pendingCookCount <= 0)
			{
				return 0;
			}
			int num = 0;
			using (CookSwapMarker.Auto())
			{
				num += ApplyPendingCooks(chunks);
				num += ApplyPendingCooks(exteriorSurfaceChunks);
			}
			if (num > 0)
			{
				using (CellCommitsMarker.Auto())
				{
					PublishReadyCellCommits();
				}
			}
			return num;
		}

		private int ApplyPendingCooks(Chunk[] list)
		{
			int num = 0;
			foreach (Chunk chunk in list)
			{
				if (chunk != null && chunk.Cooking)
				{
					chunk.Cook.Complete();
					chunk.Cooking = false;
					pendingCookCount--;
					Chunk chunk2 = chunk;
					Mesh next = chunk.Next;
					Mesh mesh = chunk.Mesh;
					chunk.Mesh = next;
					chunk2.Next = mesh;
					chunk.LocalBounds = chunk.Mesh.bounds;
					chunk.HasLocalBounds = true;
					UpdateChunkWorldBounds(chunk);
					chunk.Collider.sharedMesh = chunk.Mesh;
					chunk.Collider.enabled = true;
					if (chunk.ActivateOnSwap)
					{
						chunk.GameObject.SetActive(value: true);
					}
					collisionMeshRevisions[chunk.Mesh] = ++collisionMeshRevision;
					num++;
				}
			}
			return num;
		}

		private void RebuildExteriorSurfaceChunk(Chunk chunk)
		{
			if (chunk == null || chunk.Mesh == null || chunk.Collider == null)
			{
				return;
			}
			List<Vector3> vertices = chunk.Vertices;
			List<int> triangles = chunk.Triangles;
			vertices.Clear();
			triangles.Clear();
			int num = chunk.AngularCount * chunk.ElevationCount;
			if (vertices.Capacity < num * 4)
			{
				vertices.Capacity = num * 4;
			}
			if (triangles.Capacity < num * 6)
			{
				triangles.Capacity = num * 6;
			}
			int x = activeLayout.cellGrid.x;
			for (int i = 0; i < chunk.ElevationCount; i++)
			{
				for (int j = 0; j < chunk.AngularCount; j++)
				{
					int num2 = chunk.AngularStart + j;
					int num3 = i * x + num2;
					if (sparseCells.ContainsKey(num3) && builtSparseCells.Contains(num3))
					{
						continue;
					}
					ushort num4 = MovementOccupancy(num3);
					float num5 = EvaluateExteriorSurfaceHeight01(cellRemaining[num3], collisionDepthExponent, num4);
					if (num5 > 1E-06f)
					{
						AppendExteriorCellSurface(vertices, triangles, num2, i, num5);
					}
					int num6 = activeLayout.AdjacentAngular(num2, 1);
					int num7 = i * x + num6;
					ushort neighborOccupancy = MovementOccupancy(num7);
					if (!sparseCells.ContainsKey(num7) || !builtSparseCells.Contains(num7))
					{
						AppendExteriorTransitionSegments(vertices, triangles, num2 + 1, i, num2 + 1, i + 1, cellRemaining[num3], num4, cellRemaining[num7], neighborOccupancy);
					}
					if (i + 1 < activeLayout.cellGrid.y)
					{
						int num8 = (i + 1) * x + num2;
						ushort neighborOccupancy2 = MovementOccupancy(num8);
						if (!sparseCells.ContainsKey(num8) || !builtSparseCells.Contains(num8))
						{
							AppendExteriorTransitionSegments(vertices, triangles, num2, i + 1, num2 + 1, i + 1, cellRemaining[num3], num4, cellRemaining[num8], neighborOccupancy2);
						}
					}
					if (i == 0)
					{
						AppendExteriorBoundarySegments(vertices, triangles, num2, cellRemaining[num3], num4);
					}
				}
			}
			PublishChunkMesh(chunk, activateOnSwap: false);
		}

		private void AppendExteriorCellSurface(List<Vector3> vertices, List<int> triangles, int angular, int elevation, float surfaceHeight01)
		{
			Vector3 item = EvaluateCellCornerLocal(angular, elevation, surfaceHeight01);
			Vector3 vector = EvaluateCellCornerLocal(angular, elevation + 1, surfaceHeight01);
			Vector3 vector2 = EvaluateCellCornerLocal(angular + 1, elevation + 1, surfaceHeight01);
			Vector3 item2 = EvaluateCellCornerLocal(angular + 1, elevation, surfaceHeight01);
			int count = vertices.Count;
			vertices.Add(item);
			vertices.Add(vector);
			vertices.Add(vector2);
			vertices.Add(item2);
			if ((vector - vector2).sqrMagnitude <= 1E-08f)
			{
				AddTriangle(triangles, count, count + 1, count + 3);
				AddTriangle(triangles, count, count + 3, count + 1);
			}
			else
			{
				AddDoubleSidedQuad(triangles, count, count + 1, count + 2, count + 3);
			}
		}

		private float GetExteriorSurfaceHeight01(int angular, int elevation)
		{
			int x = activeLayout.cellGrid.x;
			int y = activeLayout.cellGrid.y;
			if (x <= 0 || elevation < 0 || elevation >= y)
			{
				return 0f;
			}
			int num = elevation * x + Mod(angular, x);
			if ((uint)num >= (uint)cellRemaining.Length)
			{
				return 0f;
			}
			ushort occupancyMask = MovementOccupancy(num);
			return EvaluateExteriorSurfaceHeight01(cellRemaining[num], collisionDepthExponent, occupancyMask);
		}

		private void AppendExteriorBoundarySegments(List<Vector3> vertices, List<int> triangles, int angular, float remaining01, ushort occupancyMask)
		{
			float num = EvaluateCollisionHeight01(remaining01, collisionDepthExponent);
			if (num <= 1E-06f || occupancyMask == 0)
			{
				return;
			}
			int num2 = 16;
			int i = 0;
			while (i < num2)
			{
				for (; i < num2 && (occupancyMask & (1 << i)) == 0; i++)
				{
				}
				if (i < num2)
				{
					int num3 = i;
					for (; i < num2 && (occupancyMask & (1 << i)) != 0; i++)
					{
					}
					int num4 = i;
					float num5 = (float)num3 / (float)num2;
					if (!(num5 >= num))
					{
						float num6 = Mathf.Min((float)num4 / (float)num2, num);
						if (!(num6 <= num5 + 1E-06f))
						{
							int count = vertices.Count;
							vertices.Add(EvaluateCellCornerLocal(angular, 0, num6));
							vertices.Add(EvaluateCellCornerLocal(angular + 1, 0, num6));
							vertices.Add(EvaluateCellCornerLocal(angular + 1, 0, num5));
							vertices.Add(EvaluateCellCornerLocal(angular, 0, num5));
							AddDoubleSidedQuad(triangles, count, count + 1, count + 2, count + 3);
						}
						continue;
					}
					break;
				}
				break;
			}
		}

		private void AppendExteriorTransitionSegments(List<Vector3> vertices, List<int> triangles, int firstAngularCorner, int firstElevationCorner, int secondAngularCorner, int secondElevationCorner, float currentRemaining01, ushort currentOccupancy, float neighborRemaining01, ushort neighborOccupancy)
		{
			float num = EvaluateCollisionHeight01(currentRemaining01, collisionDepthExponent);
			float num2 = EvaluateCollisionHeight01(neighborRemaining01, collisionDepthExponent);
			int num3 = 16;
			bool flag = false;
			bool flag2 = false;
			float bottom = 0f;
			float num4 = 0f;
			for (int i = 0; i < num3; i++)
			{
				float num5 = (float)i / (float)num3;
				float a = (float)(i + 1) / (float)num3;
				float num6 = (((currentOccupancy & (1 << i)) != 0 && num5 < num) ? Mathf.Min(a, num) : num5);
				float num7 = (((neighborOccupancy & (1 << i)) != 0 && num5 < num2) ? Mathf.Min(a, num2) : num5);
				float num8 = Mathf.Min(num6, num7);
				float num9 = Mathf.Max(num6, num7);
				bool flag3 = num6 > num7;
				bool num10 = num9 > num8 + 1E-06f;
				bool flag4 = (num10 & flag) && flag3 == flag2 && Mathf.Abs(num8 - num4) <= 1E-06f;
				if (!flag4 & flag)
				{
					AppendExteriorTransitionQuad(vertices, triangles, firstAngularCorner, firstElevationCorner, secondAngularCorner, secondElevationCorner, bottom, num4);
					flag = false;
				}
				if (num10)
				{
					if (flag4)
					{
						num4 = num9;
						continue;
					}
					flag = true;
					flag2 = flag3;
					bottom = num8;
					num4 = num9;
				}
			}
			if (flag)
			{
				AppendExteriorTransitionQuad(vertices, triangles, firstAngularCorner, firstElevationCorner, secondAngularCorner, secondElevationCorner, bottom, num4);
			}
		}

		private void AppendExteriorTransitionQuad(List<Vector3> vertices, List<int> triangles, int firstAngularCorner, int firstElevationCorner, int secondAngularCorner, int secondElevationCorner, float bottom01, float top01)
		{
			int count = vertices.Count;
			vertices.Add(EvaluateCellCornerLocal(firstAngularCorner, firstElevationCorner, top01));
			vertices.Add(EvaluateCellCornerLocal(secondAngularCorner, secondElevationCorner, top01));
			vertices.Add(EvaluateCellCornerLocal(secondAngularCorner, secondElevationCorner, bottom01));
			vertices.Add(EvaluateCellCornerLocal(firstAngularCorner, firstElevationCorner, bottom01));
			AddDoubleSidedQuad(triangles, count, count + 1, count + 2, count + 3);
		}

		private static void ActivateChunk(Chunk chunk)
		{
			chunk.GameObject.SetActive(value: true);
			if (chunk.Collider != null && chunk.HasLocalBounds && chunk.Collider.sharedMesh != chunk.Mesh)
			{
				chunk.Collider.sharedMesh = chunk.Mesh;
			}
		}

		private void UpdateRuntimeChunkActivation()
		{
			if (!Application.isPlaying || chunks == null || chunks.Length == 0)
			{
				return;
			}
			double realtimeSinceStartupAsDouble = Time.realtimeSinceStartupAsDouble;
			RefreshRuntimePlayers(realtimeSinceStartupAsDouble);
			RefreshRuntimeDynamicBodies(realtimeSinceStartupAsDouble);
			Array.Clear(chunksNeeded, 0, chunksNeeded.Length);
			Array.Clear(exteriorSurfaceChunksNeeded, 0, exteriorSurfaceChunksNeeded.Length);
			RefreshChunkColumnBounds();
			for (int i = 0; i < runtimePlayers.Count; i++)
			{
				MarkPlayerCollisionInterest(runtimePlayers[i]);
			}
			for (int j = 0; j < runtimeDynamicBodies.Count; j++)
			{
				MarkDynamicBodyCollisionInterest(runtimeDynamicBodies[j]);
			}
			for (int k = 0; k < saturatedDynamicRegionCount; k++)
			{
				MarkBoundsCollisionInterest(saturatedDynamicRegions[k], 0f, 0f, includeNeighborRing: true);
			}
			for (int l = 0; l < chunks.Length; l++)
			{
				Chunk chunk = chunks[l];
				if (!(chunk?.GameObject == null))
				{
					if (chunksNeeded[l])
					{
						chunkLastNeededAt[l] = realtimeSinceStartupAsDouble;
					}
					bool activeSelf = chunk.GameObject.activeSelf;
					bool flag = chunk.HasLocalBounds && (chunk.HasSparseCollision || chunksNeeded[l] || (activeSelf && realtimeSinceStartupAsDouble - chunkLastNeededAt[l] <= 0.44999998807907104));
					if (!activeSelf && chunkDirty[l])
					{
						flag = false;
					}
					if (flag)
					{
						ActivateChunk(chunk);
					}
					else if (activeSelf)
					{
						chunk.GameObject.SetActive(value: false);
					}
				}
			}
		}

		private void RefreshRuntimePlayers(double now)
		{
			if (!(now < nextPlayerRefreshAt))
			{
				PhysicsPlayerController.CopySpawnedPlayers(runtimePlayers);
				nextPlayerRefreshAt = now + (double)((runtimePlayers.Count == 0) ? 0.05f : 0.35f);
			}
		}

		private void RefreshRuntimeDynamicBodies(double now)
		{
			if (now < nextDynamicBodyRefreshAt)
			{
				return;
			}
			nextDynamicBodyRefreshAt = now + 0.11999999731779099;
			runtimeDynamicBodies.Clear();
			dynamicBodyIndices.Clear();
			rejectedDiscoveryBodyIds.Clear();
			saturatedDynamicRegionCount = 0;
			Bounds bounds = worldBounds;
			bounds.Expand(Vector3.one * 16f);
			Vector3 size = new Vector3(bounds.size.x / 2f, bounds.size.y, bounds.size.z / 2f);
			Vector3 min = bounds.min;
			for (int i = 0; i < 2; i++)
			{
				for (int j = 0; j < 2; j++)
				{
					Bounds region = new Bounds(min + new Vector3(((float)j + 0.5f) * size.x, size.y * 0.5f, ((float)i + 0.5f) * size.z), size);
					DiscoverDynamicBodiesInRegion(region);
				}
			}
		}

		private void DiscoverDynamicBodiesInRegion(Bounds region)
		{
			int num = Physics.OverlapBoxNonAlloc(region.center, region.extents, dynamicOverlapBuffer, Quaternion.identity, -1, QueryTriggerInteraction.Ignore);
			bool flag = num >= dynamicOverlapBuffer.Length;
			for (int i = 0; i < num; i++)
			{
				Collider collider = dynamicOverlapBuffer[i];
				Rigidbody rigidbody = ((collider != null) ? collider.attachedRigidbody : null);
				if (rigidbody == null || !rigidbody.detectCollisions || !rigidbody.gameObject.activeInHierarchy || Physics.GetIgnoreLayerCollision(base.gameObject.layer, collider.gameObject.layer))
				{
					continue;
				}
				int instanceID = rigidbody.GetInstanceID();
				bool flag2 = dynamicBodyIndices.TryGetValue(instanceID, out var value);
				if (!flag2)
				{
					if (rejectedDiscoveryBodyIds.Contains(instanceID))
					{
						continue;
					}
					if (IsPlacedKinematicMachine(rigidbody))
					{
						rejectedDiscoveryBodyIds.Add(instanceID);
						continue;
					}
					if (rigidbody.TryGetComponent<HayPiecePickup>(out var component) && !component.IsBundle && !component.IsNeedle)
					{
						rejectedDiscoveryBodyIds.Add(instanceID);
						continue;
					}
				}
				Bounds bounds = collider.bounds;
				if (!IsFinite(bounds.center) || !IsFinite(bounds.extents))
				{
					continue;
				}
				Bounds bounds2 = TransformWorldBoundsToLocal(bounds, rigidbody.transform);
				if (IsFinite(bounds2.center) && IsFinite(bounds2.extents))
				{
					if (flag2)
					{
						DynamicBodyInterest value2 = runtimeDynamicBodies[value];
						value2.LocalBounds.Encapsulate(bounds2);
						runtimeDynamicBodies[value] = value2;
					}
					else if (runtimeDynamicBodies.Count >= 128)
					{
						flag = true;
					}
					else
					{
						dynamicBodyIndices.Add(instanceID, runtimeDynamicBodies.Count);
						runtimeDynamicBodies.Add(new DynamicBodyInterest
						{
							Body = rigidbody,
							LocalBounds = bounds2
						});
					}
				}
			}
			if (flag && saturatedDynamicRegionCount < saturatedDynamicRegions.Length)
			{
				saturatedDynamicRegions[saturatedDynamicRegionCount++] = region;
			}
			Array.Clear(dynamicOverlapBuffer, 0, dynamicOverlapBuffer.Length);
		}

		private static bool IsPlacedKinematicMachine(Rigidbody body)
		{
			if (!body.isKinematic)
			{
				return false;
			}
			HayInventoryWorldItem componentInParent = body.GetComponentInParent<HayInventoryWorldItem>();
			if (componentInParent != null && componentInParent.ToolActive)
			{
				return !componentInParent.IsHeld;
			}
			return false;
		}

		private void MarkPlayerCollisionInterest(PhysicsPlayerController player)
		{
			if (!(player == null) && player.isActiveAndEnabled)
			{
				Rigidbody body = player.Body;
				Collider collider = ((body != null) ? body.GetComponent<Collider>() : player.GetComponent<Collider>());
				Bounds actorBounds = ((collider != null && collider.enabled) ? collider.bounds : new Bounds(player.transform.position + Vector3.up, new Vector3(1f, 2.2f, 1f)));
				Vector3 vector = player.ServerObservedVelocity;
				if (player.TryGetRagdollCollisionInterest(out var bounds, out var velocity))
				{
					actorBounds = bounds;
					vector = velocity;
				}
				if (!IsFinite(vector))
				{
					vector = Vector3.zero;
				}
				Bounds interestBounds = BuildSweptInterestBounds(actorBounds, vector, 0.45f, 6f);
				MarkBoundsCollisionInterest(interestBounds, 1.25f, 2.25f, includeNeighborRing: true);
			}
		}

		private void MarkDynamicBodyCollisionInterest(DynamicBodyInterest interest)
		{
			Rigidbody body = interest.Body;
			if (body == null || !body.detectCollisions || !body.gameObject.activeInHierarchy)
			{
				return;
			}
			Bounds bounds = TransformLocalBoundsToWorld(interest.LocalBounds, body.transform);
			if (!body.IsSleeping() || OverlapsInteriorChunks(bounds, 0.25f))
			{
				Vector3 vector = body.linearVelocity;
				if (!IsFinite(vector))
				{
					vector = Vector3.zero;
				}
				Bounds interestBounds = BuildSweptInterestBounds(bounds, vector, 0.35f, 6f);
				MarkBoundsCollisionInterest(interestBounds, 1f, 1.75f, includeNeighborRing: true);
			}
		}

		private void RefreshChunkColumnBounds()
		{
			if (chunkColumnBounds.Length != angularChunkCount)
			{
				chunkColumnBounds = new Bounds[angularChunkCount];
				chunkColumnHasBounds = new bool[angularChunkCount];
			}
			Array.Clear(chunkColumnHasBounds, 0, chunkColumnHasBounds.Length);
			hasInteriorChunkUnionBounds = false;
			for (int i = 0; i < chunks.Length; i++)
			{
				Chunk chunk = chunks[i];
				if (!(chunk?.GameObject == null) && chunk.HasLocalBounds)
				{
					int num = i % angularChunkCount;
					if (chunkColumnHasBounds[num])
					{
						chunkColumnBounds[num].Encapsulate(chunk.WorldBounds);
					}
					else
					{
						chunkColumnBounds[num] = chunk.WorldBounds;
						chunkColumnHasBounds[num] = true;
					}
					if (hasInteriorChunkUnionBounds)
					{
						interiorChunkUnionBounds.Encapsulate(chunk.WorldBounds);
						continue;
					}
					interiorChunkUnionBounds = chunk.WorldBounds;
					hasInteriorChunkUnionBounds = true;
				}
			}
		}

		private bool OverlapsInteriorChunks(Bounds bounds, float margin)
		{
			if (hasInteriorChunkUnionBounds)
			{
				return BoundsWithinDistance(interiorChunkUnionBounds, bounds, margin);
			}
			return false;
		}

		private void MarkBoundsCollisionInterest(Bounds interestBounds, float activationPadding, float deactivationPadding, bool includeNeighborRing)
		{
			float distance = Mathf.Max(activationPadding, deactivationPadding);
			for (int i = 0; i < chunkColumnBounds.Length; i++)
			{
				if (!chunkColumnHasBounds[i] || !BoundsWithinDistance(chunkColumnBounds[i], interestBounds, distance))
				{
					continue;
				}
				for (int j = i; j < chunks.Length; j += angularChunkCount)
				{
					Chunk chunk = chunks[j];
					if (chunk?.GameObject == null || !chunk.HasLocalBounds)
					{
						continue;
					}
					float distance2 = (chunk.GameObject.activeSelf ? deactivationPadding : activationPadding);
					if (BoundsWithinDistance(chunk.WorldBounds, interestBounds, distance2))
					{
						if (includeNeighborRing)
						{
							MarkChunkNeighborhoodNeeded(j);
						}
						else
						{
							chunksNeeded[j] = true;
						}
					}
				}
			}
			for (int k = 0; k < exteriorSurfaceChunks.Length; k++)
			{
				Chunk chunk2 = exteriorSurfaceChunks[k];
				if (chunk2 != null && chunk2.HasLocalBounds && BoundsWithinDistance(chunk2.WorldBounds, interestBounds, deactivationPadding))
				{
					exteriorSurfaceChunksNeeded[k] = true;
				}
			}
		}

		private void MarkChunkNeighborhoodNeeded(int sourceChunkIndex)
		{
			int num = sourceChunkIndex % angularChunkCount;
			int num2 = sourceChunkIndex / angularChunkCount;
			for (int i = -1; i <= 1; i++)
			{
				int num3 = num2 + i;
				if (num3 >= 0 && num3 < elevationChunkCount)
				{
					for (int j = -1; j <= 1; j++)
					{
						int num4 = Mod(num + j, angularChunkCount);
						chunksNeeded[num3 * angularChunkCount + num4] = true;
					}
				}
			}
		}

		public static Bounds BuildSweptInterestBounds(Bounds actorBounds, Vector3 velocity, float predictionSeconds, float maximumPredictionDistance)
		{
			Vector3 vector = (IsFinite(velocity) ? (velocity * Mathf.Max(0f, predictionSeconds)) : Vector3.zero);
			vector = Vector3.ClampMagnitude(vector, Mathf.Max(0f, maximumPredictionDistance));
			Bounds bounds = actorBounds;
			bounds.center += vector;
			actorBounds.Encapsulate(bounds);
			return actorBounds;
		}

		public static bool BoundsWithinDistance(Bounds first, Bounds second, float distance)
		{
			Vector3 min = first.min;
			Vector3 max = first.max;
			Vector3 min2 = second.min;
			Vector3 max2 = second.max;
			float num = Mathf.Max(0f, Mathf.Max(min.x - max2.x, min2.x - max.x));
			float num2 = Mathf.Max(0f, Mathf.Max(min.y - max2.y, min2.y - max.y));
			float num3 = Mathf.Max(0f, Mathf.Max(min.z - max2.z, min2.z - max.z));
			float num4 = Mathf.Max(0f, distance);
			return num * num + num2 * num2 + num3 * num3 <= num4 * num4;
		}

		private void AppendOccupiedCellSegments(List<Vector3> vertices, List<int> triangles, int angular, int elevation, float remaining01, ushort occupancyMask)
		{
			float num = EvaluateCollisionHeight01(remaining01, collisionDepthExponent);
			if (num <= 1E-06f || occupancyMask == 0)
			{
				return;
			}
			float num2 = EvaluateExteriorSurfaceHeight01(remaining01, collisionDepthExponent, occupancyMask);
			int num3 = 16;
			int i = 0;
			while (i < num3)
			{
				for (; i < num3 && (occupancyMask & (1 << i)) == 0; i++)
				{
				}
				if (i < num3)
				{
					int num4 = i;
					for (; i < num3 && (occupancyMask & (1 << i)) != 0; i++)
					{
					}
					int num5 = i;
					float num6 = (float)num4 / (float)num3;
					float a = (float)num5 / (float)num3;
					if (!(num6 >= num))
					{
						float num7 = Mathf.Min(a, num);
						AppendClosedCellVolume(vertices, triangles, angular, elevation, num6, num7, num7 < num2 - 1E-06f);
						continue;
					}
					break;
				}
				break;
			}
		}

		private void AppendClosedCellVolume(List<Vector3> vertices, List<int> triangles, int angular, int elevation, float bottomHeight01, float topHeight01, bool includeTopFace)
		{
			if (!(topHeight01 <= bottomHeight01 + 1E-06f))
			{
				int count = vertices.Count;
				vertices.Add(EvaluateCellCornerLocal(angular, elevation, topHeight01));
				vertices.Add(EvaluateCellCornerLocal(angular, elevation + 1, topHeight01));
				vertices.Add(EvaluateCellCornerLocal(angular + 1, elevation + 1, topHeight01));
				vertices.Add(EvaluateCellCornerLocal(angular + 1, elevation, topHeight01));
				vertices.Add(EvaluateCellCornerLocal(angular, elevation, bottomHeight01));
				vertices.Add(EvaluateCellCornerLocal(angular, elevation + 1, bottomHeight01));
				vertices.Add(EvaluateCellCornerLocal(angular + 1, elevation + 1, bottomHeight01));
				vertices.Add(EvaluateCellCornerLocal(angular + 1, elevation, bottomHeight01));
				if (includeTopFace)
				{
					AddTriangle(triangles, count, count + 1, count + 2);
					AddTriangle(triangles, count, count + 2, count + 3);
				}
				AddTriangle(triangles, count + 4, count + 6, count + 5);
				AddTriangle(triangles, count + 4, count + 7, count + 6);
				AddDoubleSidedQuad(triangles, count, count + 4, count + 5, count + 1);
				AddDoubleSidedQuad(triangles, count + 1, count + 5, count + 6, count + 2);
				AddDoubleSidedQuad(triangles, count + 2, count + 6, count + 7, count + 3);
				AddDoubleSidedQuad(triangles, count + 3, count + 7, count + 4, count);
			}
		}

		private bool EnsureCornerCache()
		{
			int anglesPerPile = activeLayout.AnglesPerPile;
			int y = activeLayout.cellGrid.y;
			if (anglesPerPile <= 0 || y <= 0)
			{
				return false;
			}
			if (cornerCos != null && anglesPerPile == cornerAngularCells && y == cornerElevationCells && activeLayout.distributionVersion == cornerDistribution && activeLayout.radius == cornerRadius && activeLayout.height == cornerHeight)
			{
				return true;
			}
			cornerCos = new float[anglesPerPile];
			cornerSin = new float[anglesPerPile];
			for (int i = 0; i < anglesPerPile; i++)
			{
				float f = (float)i / (float)anglesPerPile * MathF.PI * 2f;
				cornerCos[i] = Mathf.Cos(f);
				cornerSin[i] = Mathf.Sin(f);
			}
			cornerRadial = new float[y + 1];
			cornerApexPadding = new float[y + 1];
			cornerSurfaceTop = new float[y + 1];
			for (int j = 0; j <= y; j++)
			{
				float ring = Mathf.Clamp01((float)j / (float)y);
				float num = activeLayout.RadiusAtRing(ring);
				cornerApexPadding[j] = Mathf.Clamp01(num * (float)y);
				cornerRadial[j] = activeLayout.radius * num;
				float num2 = activeLayout.height * Mathf.Sqrt(Mathf.Max(0f, 1f - num * num));
				cornerSurfaceTop[j] = Mathf.Max(0f, num2 - 0.045f);
			}
			cornerAngularCells = anglesPerPile;
			cornerElevationCells = y;
			cornerDistribution = activeLayout.distributionVersion;
			cornerRadius = activeLayout.radius;
			cornerHeight = activeLayout.height;
			return true;
		}

		private Vector3 EvaluateCellCornerLocal(int angularCorner, int elevationCorner, float height01)
		{
			if ((uint)elevationCorner <= (uint)activeLayout.cellGrid.y && EnsureCornerCache())
			{
				int num = Mod(angularCorner, cornerAngularCells);
				float num2 = Mathf.Clamp01(height01);
				float num3 = Mathf.Max(0f, cornerRadial[elevationCorner] - 0.045f * num2 * cornerApexPadding[elevationCorner]);
				return new Vector3(cornerCos[num] * num3, cornerSurfaceTop[elevationCorner] * num2, cornerSin[num] * num3);
			}
			return EvaluateCellCornerLocalDirect(angularCorner, elevationCorner, height01);
		}

		private Vector3 EvaluateCellCornerLocalDirect(int angularCorner, int elevationCorner, float height01)
		{
			int anglesPerPile = activeLayout.AnglesPerPile;
			int y = activeLayout.cellGrid.y;
			float f = (float)Mod(angularCorner, anglesPerPile) / (float)anglesPerPile * MathF.PI * 2f;
			float ring = Mathf.Clamp01((float)elevationCorner / (float)y);
			float num = activeLayout.RadiusAtRing(ring);
			float num2 = Mathf.Clamp01(num * (float)y);
			float num3 = Mathf.Clamp01(height01);
			float num4 = Mathf.Max(0f, activeLayout.radius * num - 0.045f * num3 * num2);
			float num5 = activeLayout.height * Mathf.Sqrt(Mathf.Max(0f, 1f - num * num));
			float y2 = Mathf.Max(0f, num5 - 0.045f) * num3;
			return new Vector3(Mathf.Cos(f) * num4, y2, Mathf.Sin(f) * num4);
		}

		private static void AddDoubleSidedQuad(List<int> triangles, int a, int b, int c, int d)
		{
			AddTriangle(triangles, a, b, c);
			AddTriangle(triangles, a, c, d);
			AddTriangle(triangles, a, c, b);
			AddTriangle(triangles, a, d, c);
		}

		private static void AddTriangle(List<int> triangles, int a, int b, int c)
		{
			triangles.Add(a);
			triangles.Add(b);
			triangles.Add(c);
		}

		private void MarkCellDirty(int cellIndex, bool exteriorSurfaceChanged, bool queueCommit)
		{
			int x = activeLayout.cellGrid.x;
			int angular = cellIndex % x;
			int elevation = cellIndex / x;
			if (exteriorSurfaceChanged)
			{
				MarkExteriorSurfaceDirty(ResolveSurfaceChunkIndex(angular));
				int angular2 = activeLayout.AdjacentAngular(angular, -1);
				MarkExteriorSurfaceDirty(ResolveSurfaceChunkIndex(angular2));
			}
			MarkChunkDirty(ResolveChunkIndex(angular, elevation));
			if (queueCommit)
			{
				QueueCellCommit(cellIndex, exteriorSurfaceChanged);
			}
		}

		private void QueueCellCommit(int cellIndex, bool exteriorSurfaceChanged)
		{
			if ((uint)cellIndex < (uint)pendingCellCommitRequirements.Length)
			{
				pendingCellCommitRequirements[cellIndex] |= 1;
				if (exteriorSurfaceChanged)
				{
					pendingCellCommitRequirements[cellIndex] |= 2;
				}
				if (!pendingCellCommitQueued[cellIndex])
				{
					pendingCellCommitQueued[cellIndex] = true;
					pendingCellCommits.Add(cellIndex);
				}
			}
		}

		private void PublishReadyCellCommits()
		{
			for (int num = pendingCellCommits.Count - 1; num >= 0; num--)
			{
				int num2 = pendingCellCommits[num];
				if ((uint)num2 >= (uint)pendingCellCommitRequirements.Length)
				{
					pendingCellCommits.RemoveAt(num);
				}
				else
				{
					byte b = pendingCellCommitRequirements[num2];
					int x = activeLayout.cellGrid.x;
					int angular = num2 % x;
					int elevation = num2 / x;
					int num3 = ResolveChunkIndex(angular, elevation);
					int num4 = ResolveSurfaceChunkIndex(angular);
					int num5 = ResolveSurfaceChunkIndex(activeLayout.AdjacentAngular(angular, -1));
					if (((b & 1) == 0 || (!chunkDirty[num3] && !chunks[num3].Cooking)) && ((b & 2) == 0 || (!exteriorSurfaceDirty[num4] && !exteriorSurfaceDirty[num5] && !exteriorSurfaceChunks[num4].Cooking && !exteriorSurfaceChunks[num5].Cooking)))
					{
						pendingCellCommitRequirements[num2] = 0;
						pendingCellCommitQueued[num2] = false;
						pendingCellCommits.RemoveAt(num);
						ushort arg = ((cellVerticalOccupancy != null && (uint)num2 < cellVerticalOccupancy.Length) ? cellVerticalOccupancy[num2] : ushort.MaxValue);
						CellStateCommitted?.Invoke(num2, cellRemaining[num2], arg);
					}
				}
			}
		}

		private int ResolveChunkIndex(int angular, int elevation)
		{
			int num = Mathf.Clamp(angular / angularCellsPerChunk, 0, angularChunkCount - 1);
			return Mathf.Clamp(elevation / elevationCellsPerChunk, 0, elevationChunkCount - 1) * angularChunkCount + num;
		}

		private int ResolveSurfaceChunkIndex(int angular)
		{
			return Mathf.Clamp(angular / angularCellsPerChunk, 0, angularChunkCount - 1);
		}

		private void MarkAllChunksDirty()
		{
			nextDirtyOrder = 0L;
			pendingCellCommits.Clear();
			if (pendingCellCommitQueued != null)
			{
				Array.Clear(pendingCellCommitQueued, 0, pendingCellCommitQueued.Length);
			}
			if (pendingCellCommitRequirements != null)
			{
				Array.Clear(pendingCellCommitRequirements, 0, pendingCellCommitRequirements.Length);
			}
			Array.Clear(chunkDirty, 0, chunkDirty.Length);
			Array.Clear(exteriorSurfaceDirty, 0, exteriorSurfaceDirty.Length);
			dirtyInteriorChunkCount = 0;
			dirtyExteriorSurfaceCount = 0;
			for (int i = 0; i < chunks.Length; i++)
			{
				MarkChunkDirty(i);
			}
			for (int j = 0; j < exteriorSurfaceChunks.Length; j++)
			{
				MarkExteriorSurfaceDirty(j);
			}
		}

		private void MarkChunkDirty(int chunkIndex)
		{
			if ((uint)chunkIndex < (uint)chunkDirty.Length && !chunkDirty[chunkIndex])
			{
				chunkDirty[chunkIndex] = true;
				chunkDirtyOrder[chunkIndex] = ++nextDirtyOrder;
				dirtyInteriorChunkCount++;
			}
		}

		private void MarkExteriorSurfaceDirty(int chunkIndex)
		{
			if ((uint)chunkIndex < (uint)exteriorSurfaceDirty.Length && !exteriorSurfaceDirty[chunkIndex])
			{
				exteriorSurfaceDirty[chunkIndex] = true;
				exteriorSurfaceDirtyOrder[chunkIndex] = ++nextDirtyOrder;
				dirtyExteriorSurfaceCount++;
			}
		}

		private bool HasActorInterestedDirtyWork()
		{
			for (int i = 0; i < chunkDirty.Length; i++)
			{
				if (chunkDirty[i] && chunksNeeded[i])
				{
					return true;
				}
			}
			for (int j = 0; j < exteriorSurfaceDirty.Length; j++)
			{
				if (exteriorSurfaceDirty[j] && exteriorSurfaceChunksNeeded[j])
				{
					return true;
				}
			}
			return false;
		}

		private bool TryTakeNextDirtyCollisionWork(out bool exteriorSurface, out int chunkIndex)
		{
			if (!TryTakeOldestDirtyCollisionWork(requireActorInterest: true, out exteriorSurface, out chunkIndex))
			{
				return TryTakeOldestDirtyCollisionWork(requireActorInterest: false, out exteriorSurface, out chunkIndex);
			}
			return true;
		}

		private bool TryTakeOldestDirtyCollisionWork(bool requireActorInterest, out bool exteriorSurface, out int chunkIndex)
		{
			long num = long.MaxValue;
			exteriorSurface = false;
			chunkIndex = -1;
			for (int i = 0; i < exteriorSurfaceDirty.Length; i++)
			{
				if (exteriorSurfaceDirty[i] && !exteriorSurfaceChunks[i].Cooking && (!requireActorInterest || exteriorSurfaceChunksNeeded[i]) && exteriorSurfaceDirtyOrder[i] < num)
				{
					num = exteriorSurfaceDirtyOrder[i];
					exteriorSurface = true;
					chunkIndex = i;
				}
			}
			for (int j = 0; j < chunkDirty.Length; j++)
			{
				if (chunkDirty[j] && !chunks[j].Cooking && (!requireActorInterest || chunksNeeded[j]) && chunkDirtyOrder[j] < num)
				{
					num = chunkDirtyOrder[j];
					exteriorSurface = false;
					chunkIndex = j;
				}
			}
			if (chunkIndex < 0)
			{
				return false;
			}
			if (exteriorSurface)
			{
				exteriorSurfaceDirty[chunkIndex] = false;
				dirtyExteriorSurfaceCount--;
			}
			else
			{
				chunkDirty[chunkIndex] = false;
				dirtyInteriorChunkCount--;
			}
			return true;
		}

		private void SetChunkObjectsActive(bool active)
		{
			if (chunks == null)
			{
				return;
			}
			for (int i = 0; i < chunks.Length; i++)
			{
				if (chunks[i]?.GameObject != null)
				{
					chunks[i].GameObject.SetActive(active);
				}
			}
		}

		private void SetExteriorSurfaceObjectsActive(bool active)
		{
			if (exteriorSurfaceChunks == null)
			{
				return;
			}
			for (int i = 0; i < exteriorSurfaceChunks.Length; i++)
			{
				if (exteriorSurfaceChunks[i]?.GameObject != null)
				{
					exteriorSurfaceChunks[i].GameObject.SetActive(active);
				}
			}
		}

		private void SetMonolithicSurfaceEnabled(bool enabled)
		{
			if (monolithicSurfaceToDisable != null)
			{
				monolithicSurfaceToDisable.enabled = enabled;
			}
		}

		private void UpdateBounds()
		{
			if (activeLayout.HasMultiplePiles)
			{
				worldBounds = activeLayout.CombinedBounds();
				worldBounds.Expand(strandEnvelopePadding * 2f);
			}
			else
			{
				worldBounds = new Bounds(activeLayout.center + Vector3.up * (activeLayout.height * 0.5f), new Vector3(activeLayout.radius * 2f, activeLayout.height, activeLayout.radius * 2f));
			}
		}

		private static void UpdateChunkWorldBounds(Chunk chunk)
		{
			if (chunk != null && !(chunk.GameObject == null) && chunk.HasLocalBounds)
			{
				chunk.WorldBounds = TransformLocalBoundsToWorld(chunk.LocalBounds, chunk.GameObject.transform);
			}
		}

		public static Bounds TransformLocalBoundsToWorld(Bounds localBounds, Transform target)
		{
			Vector3 extents = localBounds.extents;
			Vector3 vector = target.TransformVector(extents.x, 0f, 0f);
			Vector3 vector2 = target.TransformVector(0f, extents.y, 0f);
			Vector3 vector3 = target.TransformVector(0f, 0f, extents.z);
			return new Bounds(target.TransformPoint(localBounds.center), 2f * new Vector3(Mathf.Abs(vector.x) + Mathf.Abs(vector2.x) + Mathf.Abs(vector3.x), Mathf.Abs(vector.y) + Mathf.Abs(vector2.y) + Mathf.Abs(vector3.y), Mathf.Abs(vector.z) + Mathf.Abs(vector2.z) + Mathf.Abs(vector3.z)));
		}

		private static Bounds TransformWorldBoundsToLocal(Bounds worldSpaceBounds, Transform target)
		{
			Vector3 extents = worldSpaceBounds.extents;
			Vector3 vector = target.InverseTransformVector(extents.x, 0f, 0f);
			Vector3 vector2 = target.InverseTransformVector(0f, extents.y, 0f);
			Vector3 vector3 = target.InverseTransformVector(0f, 0f, extents.z);
			return new Bounds(target.InverseTransformPoint(worldSpaceBounds.center), 2f * new Vector3(Mathf.Abs(vector.x) + Mathf.Abs(vector2.x) + Mathf.Abs(vector3.x), Mathf.Abs(vector.y) + Mathf.Abs(vector2.y) + Mathf.Abs(vector3.y), Mathf.Abs(vector.z) + Mathf.Abs(vector2.z) + Mathf.Abs(vector3.z)));
		}

		private void ReleaseChunks(bool destroyChunkObjects)
		{
			collisionMeshRevisions.Clear();
			collisionMeshRevision = 0u;
			lastRuntimeRebuildFrame = -1;
			if (chunks != null)
			{
				for (int i = 0; i < chunks.Length; i++)
				{
					Chunk chunk = chunks[i];
					if (chunk != null)
					{
						CancelCook(chunk);
						if (chunk.Collider != null)
						{
							chunk.Collider.sharedMesh = null;
						}
						if (chunk.Mesh != null)
						{
							DestroyGeneratedObject(chunk.Mesh);
						}
						if (chunk.Next != null)
						{
							DestroyGeneratedObject(chunk.Next);
						}
						if (destroyChunkObjects && chunk.GameObject != null)
						{
							chunk.GameObject.SetActive(value: false);
							DestroyGeneratedObject(chunk.GameObject);
						}
					}
				}
			}
			if (exteriorSurfaceChunks != null)
			{
				for (int j = 0; j < exteriorSurfaceChunks.Length; j++)
				{
					Chunk chunk2 = exteriorSurfaceChunks[j];
					if (chunk2 != null)
					{
						CancelCook(chunk2);
						if (chunk2.Collider != null)
						{
							chunk2.Collider.sharedMesh = null;
						}
						if (chunk2.Mesh != null)
						{
							DestroyGeneratedObject(chunk2.Mesh);
						}
						if (chunk2.Next != null)
						{
							DestroyGeneratedObject(chunk2.Next);
						}
						if (destroyChunkObjects && chunk2.GameObject != null)
						{
							chunk2.GameObject.SetActive(value: false);
							DestroyGeneratedObject(chunk2.GameObject);
						}
					}
				}
			}
			chunks = Array.Empty<Chunk>();
			exteriorSurfaceChunks = Array.Empty<Chunk>();
			pendingCookCount = 0;
			chunkDirtyOrder = Array.Empty<long>();
			exteriorSurfaceDirtyOrder = Array.Empty<long>();
			chunkDirty = Array.Empty<bool>();
			exteriorSurfaceDirty = Array.Empty<bool>();
			chunksNeeded = Array.Empty<bool>();
			exteriorSurfaceChunksNeeded = Array.Empty<bool>();
			chunkLastNeededAt = Array.Empty<double>();
			dirtyInteriorChunkCount = 0;
			dirtyExteriorSurfaceCount = 0;
			runtimePlayers.Clear();
			runtimeDynamicBodies.Clear();
			dynamicBodyIndices.Clear();
			rejectedDiscoveryBodyIds.Clear();
			saturatedDynamicRegionCount = 0;
			angularChunkCount = 0;
			elevationChunkCount = 0;
			initialized = false;
		}

		private static void DestroyGeneratedObject(UnityEngine.Object target)
		{
			if (!(target == null))
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(target);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(target);
				}
			}
		}

		private static int GetCellCount(Vector3Int grid)
		{
			return (int)Math.Min((long)Mathf.Max(1, grid.x) * (long)Mathf.Max(1, grid.y), 16384L);
		}

		private static int Mod(int value, int modulus)
		{
			int num = value % modulus;
			if (num >= 0)
			{
				return num;
			}
			return num + modulus;
		}

		private static float SafeReciprocal(float value)
		{
			if (!(Mathf.Abs(value) > 1E-05f))
			{
				return 1f;
			}
			return 1f / value;
		}

		private static bool IsFinite(Vector3 value)
		{
			if (!float.IsNaN(value.x) && !float.IsInfinity(value.x) && !float.IsNaN(value.y) && !float.IsInfinity(value.y) && !float.IsNaN(value.z))
			{
				return !float.IsInfinity(value.z);
			}
			return false;
		}
	}
}
