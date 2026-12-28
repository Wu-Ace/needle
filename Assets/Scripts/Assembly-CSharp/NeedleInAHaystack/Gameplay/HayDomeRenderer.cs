using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack.Gameplay
{
	[ExecuteAlways]
	[DisallowMultipleComponent]
	public sealed class HayDomeRenderer : MonoBehaviour
	{
		private Color authoredBaseColor;

		private Color authoredTipColor;

		private Color authoredDarkColor;

		private bool needleStackLook;

		private uint[] scorchedSlices;

		private GraphicsBuffer scorchBuffer;

		private bool scorchDirty;

		private static readonly int ScorchEnabledId = Shader.PropertyToID("_HayScorchEnabled");

		private static readonly int ScorchSlicesId = Shader.PropertyToID("_HayScorchedSlices");

		private static readonly int SettleEnabledId = Shader.PropertyToID("_HaySettleEnabled");

		private static volatile bool columnSettling;

		internal const uint PinnedBit = 65536u;

		private static bool[] pinned = Array.Empty<bool>();

		private uint[] gpuOccupancy;

		internal const float SettleSeconds = 0.45f;

		private static readonly int SettleFromId = Shader.PropertyToID("_HaySettleFrom");

		private static readonly int SettleStartId = Shader.PropertyToID("_HaySettleStart");

		private static readonly int SettleSecondsId = Shader.PropertyToID("_HaySettleSeconds");

		private uint[] settleFrom;

		private float[] settleStart;

		private GraphicsBuffer settleFromBuffer;

		private GraphicsBuffer settleStartBuffer;

		private bool settleUploadDirty;

		private uint shadowContentVersion = uint.MaxValue;

		private float nextShadowContentUpdate;

		private bool shadowMeshExcavated;

		private ushort[] shadowCells;

		private uint shadowContentHash;

		private readonly List<Vector3> shadowVertices = new List<Vector3>(8192);

		private readonly List<int> shadowTriangles = new List<int>(12288);

		private readonly List<int> shadowRemap = new List<int>(4096);

		private readonly List<Vector3> shadowCompacted = new List<Vector3>(4096);

		private static readonly ProfilerMarker GpuStateUploadMarker = new ProfilerMarker("Needle.Hay.GpuStateUpload");

		public const int AbsoluteMaximumStrandCount = 150000000;

		public const int PreTitanMaximumStrandCount = 30000000;

		public const int VerticalOccupancySlices = 16;

		public const ushort FullVerticalOccupancyMask = ushort.MaxValue;

		public const int MaximumRenderedSourceCount = 5000000;

		private const int DefaultExposedStrandsPerCell = 512;

		private const float InteriorVisibleAngularFraction = 0.68f;

		private const float InteriorCameraGuardAngularFraction = 0.25f;

		private const float InteriorForwardViewMarginDegrees = 20f;

		private const float ExteriorFarGuardRemainingThreshold = 0.999999f;

		private const float ExteriorMaximumRenderedAngularFraction = 0.8f;

		private const float InteriorFrontierEnterNormalizedDistance = 1.06f;

		private const float InteriorFrontierExitNormalizedDistance = 1.12f;

		private const float InteriorFullDomeMinimumNormalizedDistance = 0.86f;

		private const float OverheadFullDomeMinimumHeight01 = 0.55f;

		private const float OverheadFullDomeMaximumPlanarRadius01 = 1.08f;

		private const float OverheadPlanarRadiusPerHeight = 1.25f;

		private const float DefaultMinimumStrandLength = 0.16f;

		private const float DefaultMaximumStrandLength = 0.32f;

		private const float DefaultStrandWidth = 0.0095f;

		private const float DefaultRenderDensity = 1f;

		private const string ProceduralShaderName = "Needle in a Haystack/Hay Dome Procedural";

		private const int TriangleIndicesPerStrand = 3;

		private const int QuadIndicesPerStrand = 6;

		private static readonly uint[] StrandQuadIndices = new uint[6] { 0u, 1u, 2u, 0u, 2u, 3u };

		private const int MaximumCachedPickCells = 512;

		private const int MaximumPrewarmBatchCells = 12;

		private static readonly ProfilerMarker PickPoseBuildMarker = new ProfilerMarker("Needle.Hay.PickPoseBuild");

		private static readonly ProfilerMarker PickIndexBuildMarker = new ProfilerMarker("Needle.Hay.PickIndexBuild");

		private static readonly int HayCenterRadiusId = Shader.PropertyToID("_HayCenterRadius");

		private static readonly int HayHeightId = Shader.PropertyToID("_HayHeight");

		private static readonly int HaySeedId = Shader.PropertyToID("_HaySeed");

		private static readonly int HayCellGridId = Shader.PropertyToID("_HayCellGrid");

		private static readonly int HayCellRemainingId = Shader.PropertyToID("_HayCellRemaining");

		private static readonly int HayCellVerticalOccupancyId = Shader.PropertyToID("_HayCellVerticalOccupancy");

		private static readonly int HayHiddenStrandsId = Shader.PropertyToID("_HayHiddenStrands");

		private static readonly int HayStrandSizeId = Shader.PropertyToID("_HayStrandSize");

		private static readonly int HayTriangleModeId = Shader.PropertyToID("_HayTriangleMode");

		private static readonly int HayLogicalStrandCountId = Shader.PropertyToID("_HayLogicalStrandCount");

		private static readonly int HayRenderedStrandCountId = Shader.PropertyToID("_HayRenderedStrandCount");

		private static readonly int HayBaseColorId = Shader.PropertyToID("_HayBaseColor");

		private static readonly int HayTipColorId = Shader.PropertyToID("_HayTipColor");

		private static readonly int HayDarkColorId = Shader.PropertyToID("_HayDarkColor");

		private static readonly int HayDensityStyleId = Shader.PropertyToID("_HayDensityStyle");

		private static readonly int HayInteriorComfortId = Shader.PropertyToID("_HayInteriorComfort");

		private static readonly int HayViewCellWindowId = Shader.PropertyToID("_HayViewCellWindow");

		private static readonly int HayGuardCellWindowId = Shader.PropertyToID("_HayGuardCellWindow");

		private static readonly int HayRarityThresholdsId = Shader.PropertyToID("_HayRarityThresholds");

		private static readonly int HayGoldColorId = Shader.PropertyToID("_HayGoldColor");

		private static readonly int HayLapisColorId = Shader.PropertyToID("_HayLapisColor");

		private static readonly int HayDiamondColorId = Shader.PropertyToID("_HayDiamondColor");

		private static readonly int HayNeedleLogicalIndexId = Shader.PropertyToID("_HayNeedleLogicalIndex");

		private static readonly int HayGuaranteedGoldLogicalIndexId = Shader.PropertyToID("_HayGuaranteedGoldLogicalIndex");

		private static readonly int HayGuaranteedLapisLogicalIndexId = Shader.PropertyToID("_HayGuaranteedLapisLogicalIndex");

		private static readonly int HayGuaranteedDiamondLogicalIndexId = Shader.PropertyToID("_HayGuaranteedDiamondLogicalIndex");

		private const int ShadowProxyRadialSegments = 24;

		private const int ShadowProxyVerticalRings = 7;

		private const string ShadowProxyName = "Hay Dome Shadow Proxy";

		private const int InteriorDensityRadialSegments = 64;

		private const int InteriorDensityVerticalRings = 18;

		private const string InteriorDensityProxyName = "Hay Dome Interior Density Proxy";

		private const string InteriorDensityShaderName = "Needle in a Haystack/Hay Dome Interior Density";

		[Header("Layout")]
		[SerializeField]
		private HayDomeLayout layout;

		[Header("Straw Appearance")]
		[SerializeField]
		[Min(0.005f)]
		private float minimumStrandLength = 0.16f;

		[SerializeField]
		[Min(0.005f)]
		private float maximumStrandLength = 0.32f;

		[SerializeField]
		[Min(0.001f)]
		private float strandWidth = 0.0095f;

		private static AssetBundle nativeHayBundle;
		private static double nextHayBundleRetry;
        private bool recoveryStrawAppearanceApplied;
		public bool RecoveryNativeStrawActive => recoveryStrawAppearanceApplied && runtimeMaterial != null && runtimeMaterial.shader.isSupported;
		public int RecoveryVisibilityBuildCount => visibilityFilter != null ? visibilityFilter.VisibilityBuildCount : 0;
		private void ApplyRecoveryStrawAppearance()
		{
			if (!global::RecoveryArt.Ready || recoveryStrawAppearanceApplied || SearchPileModes.UsesMeshPile(PileMode)) return;
			minimumStrandLength *= 1.08f;
			maximumStrandLength *= 0.96f;
			strandWidth *= 0.94f;
			baseColor = new Color(0.68f, 0.46f, 0.17f, 1f);
			tipColor = new Color(0.93f, 0.77f, 0.39f, 1f);
			darkColor = new Color(0.24f, 0.15f, 0.055f, 1f);
			recoveryStrawAppearanceApplied = true;
			resourcesDirty = true;
			Debug.Log("[ReplacementArt] Native procedural straw path retained; independent appearance recipe applied; length="+minimumStrandLength+".."+maximumStrandLength+"; width="+strandWidth);
		}

		[SerializeField]
		private Color baseColor = new Color(0.72f, 0.43f, 0.09f, 1f);

		[SerializeField]
		private Color tipColor = new Color(1f, 0.76f, 0.25f, 1f);

		[SerializeField]
		private Color darkColor = new Color(0.25f, 0.12f, 0.025f, 1f);

		[Tooltip("Minimum half-width of a distant strand in screen pixels. This fills sub-pixel pinholes without drawing another strand or changing gameplay density.")]
		[SerializeField]
		[Range(0.4f, 0.9f)]
		private float minimumScreenHalfWidthPixels = 0.72f;

		[Tooltip("Buried strands overlap more heavily, giving tunnels a packed wall while the outer silhouette retains the authored thin-hay profile.")]
		[SerializeField]
		[Range(1f, 2.5f)]
		private float buriedStrandWidthMultiplier = 2.15f;

		[Tooltip("Relative brightness at the deepest layer. Cheap depth occlusion restores the dark interior read without a backing shell or extra geometry.")]
		[SerializeField]
		[Range(0.25f, 0.7f)]
		private float buriedBrightness = 0.42f;

		[Tooltip("Legacy quality multiplier. Production runs restore this to full density; exposed-cell virtualization, rather than deleting pieces, owns the GPU budget.")]
		[SerializeField]
		[Range(0.05f, 1f)]
		private float renderDensity = 1f;

		[Header("Rare Hay Presentation")]
		[Tooltip("Deterministic rarity odds. The shader uses the exact same million-slot roll as gameplay.")]
		[SerializeField]
		private HayRarityTuning rarityTuning;

		[SerializeField]
		private Color goldRarityColor = new Color(1f, 0.69f, 0.08f, 1f);

		[SerializeField]
		private Color lapisRarityColor = new Color(0.08f, 0.3f, 0.88f, 1f);

		[SerializeField]
		private Color diamondRarityColor = new Color(0.36f, 0.95f, 1f, 1f);

		[Tooltip("The buried victory needle keeps an ordinary hay shell and must never advertise itself as rare hay.")]
		[SerializeField]
		private int needleLogicalIndex = -1;

		[Header("Depletion")]
		[SerializeField]
		[Min(0.01f)]
		private float depletionFadeSeconds = 0.14f;

		[Header("Optional Override")]
		[Tooltip("Leave empty to use the built-in Hay Dome Procedural shader.")]
		[SerializeField]
		private Material materialTemplate;

		[SerializeField]
		private bool renderInEditMode = true;

		[Header("Client Rendering Optimization")]
		[Tooltip("Use one true three-vertex triangle per rendered hay piece. Disable this to restore the saved indexed four-corner ribbon without changing piece counts.")]
		[SerializeField]
		private bool useTriangularStrands = true;

		[Tooltip("Force the 32-byte-per-sample geometry cache without visibility filtering. Filtering enables this cache automatically; profile before forcing it separately.")]
		[SerializeField]
		private bool cacheStaticStrands;

		[Tooltip("Filter removed and fully off-screen strands before drawing. Preserves all visible backing layers.")]
		[SerializeField]
		private bool filterVisibleStrands = true;

		[Tooltip("Reject hay only when actual straws cover its entire projected bounds in this camera render.")]
		[SerializeField]
		private bool occludeHiddenStrands = true;

		[Tooltip("Full ribbons nearby taper smoothly into the cheaper distant triangles. Keeps every sampled logical ID.")]
		[SerializeField]
		private bool useDistanceLod = true;

		[SerializeField]
		[Min(0.5f)]
		private float quadLodStartDistance = 4f;

		[SerializeField]
		[Min(1f)]
		private float quadLodEndDistance = 8f;

		private HayDomeVisibilityFilter visibilityFilter;

		private bool visibilityFilterFailed;

		private bool filteredDrawReady;

		private RenderParams filteredDrawParams;

		private int filteredFirstAngular;

		private int filteredSamples;

		[Tooltip("Maximum stable logical samples drawn from each visible gameplay cell. The exact 3-million solo / 5-million multiplayer state remains authoritative.")]
		[SerializeField]
		[Range(128f, 2048f)]
		private int exposedStrandsPerCell = 512;

		[Tooltip("Experimental camera-facing angular culling. Keep disabled in production: the gaps between real straw ribbons need the opposite side of the pile behind them or the player can subtly see through the whole haystack.")]
		[SerializeField]
		private bool enableAngularCameraCulling;

		[Tooltip("Angular fraction of the dome facing the active camera. Cells outside this window are submitted when the camera reaches them. Used only by the experimental angular-culling toggle above.")]
		[SerializeField]
		[Range(0.45f, 0.75f)]
		private float visibleAngularFraction = 0.56f;

		private HayDomeLayout activeLayout;

		private Material runtimeMaterial;

		private MaterialPropertyBlock propertyBlock;

		private GraphicsBuffer strandIndexBuffer;

		private GraphicsBuffer cachedStrandBuffer;

		private ComputeShader strandCacheCompute;

		private int cachedStrandSamples;

		private HayDomeLayout cachedStrandLayout;

		private bool strandCacheFailed;

		private const string CachedStrandsKeyword = "_HAY_CACHED_STRANDS";

		internal const string LowDetailKeyword = "_HAY_LOW_DETAIL";

		private static readonly int HayCachedStrandsId = Shader.PropertyToID("_HayCachedStrands");

		private GraphicsBuffer cellRemainingBuffer;

		private GraphicsBuffer cellVerticalOccupancyBuffer;

		private GraphicsBuffer hiddenStrandBuffer;

		private float[] currentCellRemaining;

		private float[] targetCellRemaining;

		private bool cellRemainingUploadDirty;

		private bool exteriorRemainingGuardNeeded;

		private bool exteriorOccupancyGuardNeeded;

		private bool[] transitioningCells;

		private readonly List<int> activeCellTransitions = new List<int>(128);

		private uint[] cellVerticalOccupancy;

		private uint[] hiddenStrandWords;

		private readonly Dictionary<int, bool> predictedStrandVisibility = new Dictionary<int, bool>();

		private readonly Dictionary<int, int> predictedStrandUsers = new Dictionary<int, int>();

		private readonly List<int> predictedVisibilityScratch = new List<int>();

		private bool verticalOccupancyUploadDirty;

		private bool hiddenStrandUploadDirty;

		private int firstDirtyHiddenWord = int.MaxValue;

		private int lastDirtyHiddenWord = -1;

		private Bounds worldBounds;

		private int renderedStrandCount;

		private int sourceBudget;

		private float sourceSurfaceMultiplier = 1f;

		private bool resourcesDirty = true;

		private bool unsupportedWarningSent;

		private bool shaderWarningSent;

		private GameObject shadowProxyObject;

		private MeshRenderer shadowProxyRenderer;

		private Mesh shadowProxyMesh;

		private Material shadowProxyMaterial;

		private float shadowProxyRadius = -1f;

		private float shadowProxyHeight = -1f;

		private GameObject interiorDensityProxyObject;

		private MeshRenderer interiorDensityProxyRenderer;

		private Mesh interiorDensityProxyMesh;

		private Material interiorDensityProxyMaterial;

		private float interiorDensityProxyRadius = -1f;

		private float interiorDensityProxyHeight = -1f;

		private bool cameraUsesInteriorFrontier;

		private int stableInteriorFocusAngularCell = -1;

		private float interiorComfort01;

		private readonly Dictionary<int, HayPickSpatialIndex> renderedPickSpatialCache = new Dictionary<int, HayPickSpatialIndex>();

		private readonly List<HayStrandPose> rayPickCandidates = new List<HayStrandPose>(128);

		private readonly Dictionary<int, HayStrandPose[]> renderedPickPoseCache = new Dictionary<int, HayStrandPose[]>(512);

		private readonly Queue<int> renderedPickPoseCacheOrder = new Queue<int>(512);

		private readonly Dictionary<int, byte[]> renderedSliceCache = new Dictionary<int, byte[]>(512);

		private readonly Queue<int> renderedSliceCacheOrder = new Queue<int>(512);

		private readonly RarePileSamples rareSamples = new RarePileSamples();

		private int rareSampleRevision;

		private int cachedRareSampleRevision = -1;

		private uint[] finiteRarityWords;

		private GraphicsBuffer finiteRarityBuffer;

		private bool finiteRarityDirty;

		private readonly List<int> finiteRareIds = new List<int>(60);

		private int guaranteedGoldLogicalIndex = -1;

		private int guaranteedLapisLogicalIndex = -1;

		private int guaranteedDiamondLogicalIndex = -1;

		private DuckPileRenderer duckRenderer;

		private readonly List<int> coldPickCells = new List<int>();

		private readonly List<int> coldPickCapacities = new List<int>();

		private HayStrandPose[][] coldPickPoses = Array.Empty<HayStrandPose[]>();

		private HayPickSpatialIndex[] coldPickIndices = Array.Empty<HayPickSpatialIndex>();

		private Action<int> buildColdPickCell;

		private readonly List<HayStrandPose[]> pickPosePool = new List<HayStrandPose[]>();

		private const int MaximumPooledPickPoseArrays = 32;

		private readonly Vector4[] multiPileOffsets = new Vector4[8];

		internal static bool ColumnSettling => columnSettling;

		public Color BaseColor => baseColor;

		public Color TipColor => tipColor;

		public Color DarkColor => darkColor;

		public Color GoldRarityColor => goldRarityColor;

		public Color LapisRarityColor => lapisRarityColor;

		public Color DiamondRarityColor => diamondRarityColor;

		private bool UsesLowDetailRendering
		{
			get
			{
				if (Application.isPlaying && materialTemplate == null)
				{
					LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
					if ((object)instance == null)
					{
						return false;
					}
					return instance.EffectiveSettings?.qualityPreset == 0;
				}
				return false;
			}
		}

		internal uint MeshPileStateVersion { get; private set; }

		public IReadOnlyList<int> RareLogicalIndices => finiteRareIds;

		public HayDomeLayout Layout => activeLayout;

		public bool ClearsTerrainFoliage { get; set; } = true;

		public Bounds WorldBounds => worldBounds;

		public Bounds Bounds => worldBounds;

		public int StrandCount => activeLayout.strandCount;

		public int RenderedStrandCount => renderedStrandCount;

		public int RequestedStrandCount => activeLayout.strandCount;

		public float RenderDensity
		{
			get
			{
				return renderDensity;
			}
			set
			{
				renderDensity = Mathf.Clamp(value, 0.05f, 1f);
				resourcesDirty = true;
			}
		}

		public int CellCount
		{
			get
			{
				float[] array = currentCellRemaining;
				if (array == null)
				{
					return GetCellCount(activeLayout.cellGrid);
				}
				return array.Length;
			}
		}

		public Vector3Int CellGrid => activeLayout.cellGrid;

		public bool IsRenderingSupported => SupportsProceduralRendering();

		public HayRarityTuning RarityTuning => rarityTuning.Validated();

		public int NeedleLogicalIndex => needleLogicalIndex;

		public SearchPileMode PileMode { get; private set; }

		public int GuaranteedGoldLogicalIndex => guaranteedGoldLogicalIndex;

		public int GuaranteedLapisLogicalIndex => guaranteedLapisLogicalIndex;

		public int GuaranteedDiamondLogicalIndex => guaranteedDiamondLogicalIndex;

		public Renderer ShadowProxyRenderer => shadowProxyRenderer;

		public Mesh ShadowProxyMesh => shadowProxyMesh;

		public void SetNeedleStackLook(bool needles)
		{
			if (needles != needleStackLook)
			{
				if (needles)
				{
					authoredBaseColor = baseColor;
					authoredTipColor = tipColor;
					authoredDarkColor = darkColor;
					baseColor = NeedleStackLook.SteelBase;
					tipColor = NeedleStackLook.SteelTip;
					darkColor = NeedleStackLook.SteelDark;
				}
				else
				{
					baseColor = authoredBaseColor;
					tipColor = authoredTipColor;
					darkColor = authoredDarkColor;
				}
				needleStackLook = needles;
				ClearRenderedPickPoseCache();
				resourcesDirty = true;
			}
		}

		public void ScorchCell(int cell, ushort mask)
		{
			int cellCount = GetCellCount(activeLayout.cellGrid);
			if ((uint)cell < (uint)cellCount && mask != 0)
			{
				if (scorchedSlices == null || scorchedSlices.Length != cellCount)
				{
					scorchedSlices = new uint[cellCount];
					scorchBuffer?.Dispose();
					scorchBuffer = null;
				}
				uint num = scorchedSlices[cell] | mask;
				if (num != scorchedSlices[cell])
				{
					scorchedSlices[cell] = num;
					scorchDirty = true;
				}
			}
		}

        internal void SettleScorchedSlices(int cell, int occupied, int suspended)
        {
            if (scorchedSlices == null || (uint)cell >= (uint)scorchedSlices.Length) return;
            uint before = scorchedSlices[cell];
            uint active = before & (uint)occupied;
            uint after = (active & ~(uint)suspended) | ((active & (uint)suspended) >> 1);
            if (before == after) return;
            scorchedSlices[cell] = after;
            scorchDirty = true;
        }

		private void ClearScorch()
		{
			scorchedSlices = null;
			scorchBuffer?.Dispose();
			scorchBuffer = null;
			scorchDirty = false;
		}

		private void BindScorch(MaterialPropertyBlock target)
		{
			bool flag = scorchedSlices != null && scorchedSlices.Length != 0;
			target.SetInt(ScorchEnabledId, flag ? 1 : 0);
			if (!flag)
			{
				if (cellVerticalOccupancyBuffer != null)
				{
					target.SetBuffer(ScorchSlicesId, cellVerticalOccupancyBuffer);
				}
				return;
			}
			if (scorchBuffer == null)
			{
				scorchBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, scorchedSlices.Length, 4);
				scorchDirty = true;
			}
			if (scorchDirty)
			{
				scorchBuffer.SetData(scorchedSlices);
				scorchDirty = false;
			}
			target.SetBuffer(ScorchSlicesId, scorchBuffer);
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetSettlingStatics()
		{
			columnSettling = false;
			pinned = Array.Empty<bool>();
		}

		private void RefreshColumnSettling()
		{
			if (Application.isPlaying)
			{
				_ = FullGameFeatures.Enabled;
			}
			columnSettling = false;
		}

		internal static int CountLayers(int mask)
		{
			uint num = (uint)(mask & 0xFFFF);
			num -= (num >> 1) & 0x5555;
			num = (num & 0x3333) + ((num >> 2) & 0x3333);
			num = (num + (num >> 4)) & 0xF0F;
			return (int)((num + (num >> 8)) & 0x1F);
		}

		internal static bool IsPinned(int cell)
		{
			if ((uint)cell < (uint)pinned.Length)
			{
				return pinned[cell];
			}
			return false;
		}

		internal static bool SetPinnedColumns(bool[] cells)
		{
			if (cells == null)
			{
				cells = Array.Empty<bool>();
			}
			if (cells.Length == pinned.Length)
			{
				bool flag = true;
				for (int i = 0; (i < cells.Length) & flag; i++)
				{
					flag = cells[i] == pinned[i];
				}
				if (flag)
				{
					return false;
				}
			}
			pinned = (bool[])cells.Clone();
			return true;
		}

		internal void RefreshPinnedColumns()
		{
			verticalOccupancyUploadDirty = true;
			MeshPileStateVersion++;
		}

		public static ushort SettledMask(int cell, ushort mask)
		{
			if (!IsPinned(cell))
			{
				return SettledMask(mask);
			}
			return mask;
		}

		public static int EmptyLayersBelow(int cell, ushort mask, int slice)
		{
			if (!IsPinned(cell))
			{
				return EmptyLayersBelow(mask, slice);
			}
			return 0;
		}

		public static int LayerAtSettledHeight(int cell, ushort mask, int shownSlice)
		{
			if (!IsPinned(cell))
			{
				return LayerAtSettledHeight(mask, shownSlice);
			}
			return shownSlice;
		}

		private uint[] OccupancyForGpu()
		{
			if (!ColumnSettling || pinned.Length == 0)
			{
				return cellVerticalOccupancy;
			}
			if (gpuOccupancy == null || gpuOccupancy.Length != cellVerticalOccupancy.Length)
			{
				gpuOccupancy = new uint[cellVerticalOccupancy.Length];
			}
			for (int i = 0; i < gpuOccupancy.Length; i++)
			{
				gpuOccupancy[i] = (cellVerticalOccupancy[i] & 0xFFFF) | (uint)(IsPinned(i) ? 65536 : 0);
			}
			return gpuOccupancy;
		}

		public static ushort SettledMask(ushort mask)
		{
			if (!ColumnSettling)
			{
				return mask;
			}
			return SettledMaskAlways(mask);
		}

		internal static ushort SettledMaskAlways(ushort mask)
		{
			return (ushort)((1 << CountLayers(mask)) - 1);
		}

		public static int EmptyLayersBelow(ushort mask, int slice)
		{
			if (!ColumnSettling || slice <= 0)
			{
				return 0;
			}
			slice = Mathf.Min(slice, 16);
			return slice - CountLayers(mask & ((1 << slice) - 1));
		}

		public static int LayerAtSettledHeight(ushort mask, int shownSlice)
		{
			if (!ColumnSettling)
			{
				return shownSlice;
			}
			if (shownSlice < 0)
			{
				return shownSlice;
			}
			int num = 0;
			for (int i = 0; i < 16; i++)
			{
				if ((mask & (1 << i)) != 0)
				{
					if (num == shownSlice)
					{
						return i;
					}
					num++;
				}
			}
			return 16;
		}

		private void EnsureSettleState()
		{
			uint[] array = cellVerticalOccupancy;
			int num = ((array != null) ? array.Length : 0);
			if (num > 0 && (settleFrom == null || settleFrom.Length != num || settleFromBuffer == null || settleStartBuffer == null))
			{
				ReleaseSettleState();
				settleFrom = new uint[num];
				settleStart = new float[num];
				Array.Fill(settleStart, -1000f);
				settleFromBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, num, 4);
				settleStartBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, num, 4);
				settleUploadDirty = true;
			}
		}

		private void ReleaseSettleState()
		{
			settleFromBuffer?.Dispose();
			settleFromBuffer = null;
			settleStartBuffer?.Dispose();
			settleStartBuffer = null;
			settleFrom = null;
			settleStart = null;
		}

		private void NoteSettleChange(int cellIndex, uint previousMask, uint nextMask)
		{
			if (ColumnSettling && previousMask != nextMask)
			{
				EnsureSettleState();
				if (settleFrom != null && (uint)cellIndex < (uint)settleFrom.Length)
				{
					settleFrom[cellIndex] = previousMask;
					settleStart[cellIndex] = Time.timeSinceLevelLoad;
					settleUploadDirty = true;
				}
			}
		}

		private void BindColumnSettling(MaterialPropertyBlock target)
		{
			target.SetInt(SettleEnabledId, ColumnSettling ? 1 : 0);
			target.SetFloat(SettleSecondsId, 0.45f);
			EnsureSettleState();
			if (!ColumnSettling || settleFromBuffer == null)
			{
				if (cellVerticalOccupancyBuffer != null)
				{
					target.SetBuffer(SettleFromId, cellVerticalOccupancyBuffer);
					target.SetBuffer(SettleStartId, cellVerticalOccupancyBuffer);
				}
				return;
			}
			if (settleUploadDirty)
			{
				settleFromBuffer.SetData(settleFrom);
				settleStartBuffer.SetData(settleStart);
				settleUploadDirty = false;
			}
			target.SetBuffer(SettleFromId, settleFromBuffer);
			target.SetBuffer(SettleStartId, settleStartBuffer);
		}

		private void RefreshExcavatedShadow(bool force = false)
		{
			if (shadowProxyMesh == null || currentCellRemaining == null || (!force && (shadowContentVersion == MeshPileStateVersion || Time.unscaledTime < nextShadowContentUpdate)))
			{
				return;
			}
			nextShadowContentUpdate = Time.unscaledTime + 0.25f;
			shadowContentVersion = MeshPileStateVersion;
			HayDomeLayout hayDomeLayout = activeLayout.Validated();
			int angles = Mathf.Min(32, hayDomeLayout.AnglesPerPile);
			int rings = Mathf.Min(16, hayDomeLayout.cellGrid.y);
			int num = angles * rings * hayDomeLayout.PileCount;
			if (shadowCells == null || shadowCells.Length != num)
			{
				shadowCells = new ushort[num];
			}
			else
			{
				Array.Clear(shadowCells, 0, num);
			}
			bool flag = true;
			for (int i = 0; i < currentCellRemaining.Length; i++)
			{
				float num2 = Mathf.Clamp01(currentCellRemaining[i]);
				uint num3 = GetCellVerticalOccupancy(i);
				flag &= num2 >= 0.999999f && num3 == 65535;
				int num4 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Pow(num2, hayDomeLayout.DepthExponent) * 16f), 0, 16);
				ushort num5 = (ushort)(num3 & (uint)((1 << num4) - 1));
				int num6 = i / hayDomeLayout.cellGrid.x * rings / hayDomeLayout.cellGrid.y;
				int num7 = i % hayDomeLayout.cellGrid.x;
				int num8 = num7 / hayDomeLayout.AnglesPerPile;
				int num9 = num7 % hayDomeLayout.AnglesPerPile * angles / hayDomeLayout.AnglesPerPile;
				shadowCells[(num8 * rings + num6) * angles + num9] |= num5;
			}
			if (flag && !hayDomeLayout.HasMultiplePiles)
			{
				if (shadowMeshExcavated)
				{
					DestroyRuntimeObject(shadowProxyMesh);
					shadowProxyMesh = CreateShadowProxyMesh(hayDomeLayout.radius, hayDomeLayout.height);
					shadowProxyObject.GetComponent<MeshFilter>().sharedMesh = shadowProxyMesh;
				}
				shadowMeshExcavated = false;
				return;
			}
			uint num10 = 2166136261u;
			for (int j = 0; j < shadowCells.Length; j++)
			{
				num10 = (num10 ^ shadowCells[j]) * 16777619;
			}
			if (shadowMeshExcavated && num10 == shadowContentHash)
			{
				return;
			}
			shadowContentHash = num10;
			shadowMeshExcavated = true;
			shadowVertices.Clear();
			shadowTriangles.Clear();
			int num11 = rings + 1;
			for (int k = 0; k < hayDomeLayout.PileCount; k++)
			{
				Vector3 vector = (hayDomeLayout.HasMultiplePiles ? (hayDomeLayout.pileCenters[k] - hayDomeLayout.center) : Vector3.zero);
				int count = shadowVertices.Count;
				for (int l = 0; l < angles; l++)
				{
					float f = (float)l * MathF.PI * 2f / (float)angles;
					Vector3 vector2 = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f));
					for (int m = 0; m < num11; m++)
					{
						float num12 = hayDomeLayout.RadiusAtRing((float)m / (float)rings);
						float num13 = hayDomeLayout.height * Mathf.Sqrt(Mathf.Max(0f, 1f - num12 * num12));
						float num14 = 1f;
						for (int n = m - 1; n <= m; n++)
						{
							if (n >= 0 && n < rings)
							{
								num14 = Mathf.Min(num14, Mathf.Min(Top(k, n, l - 1), Top(k, n, l)));
							}
						}
						shadowVertices.Add(vector + vector2 * (num12 * hayDomeLayout.radius) + Vector3.up * (num13 * num14));
					}
				}
				for (int num15 = 0; num15 < angles; num15++)
				{
					int num16 = (num15 + 1) % angles;
					for (int num17 = 0; num17 < rings; num17++)
					{
						int num18 = count + num15 * num11 + num17;
						int num19 = count + num16 * num11 + num17;
						int num20 = count + num16 * num11 + num17 + 1;
						int num21 = count + num15 * num11 + num17 + 1;
						if (!(shadowVertices[num18].y <= vector.y + 0.001f) || !(shadowVertices[num19].y <= vector.y + 0.001f) || !(shadowVertices[num20].y <= vector.y + 0.001f) || !(shadowVertices[num21].y <= vector.y + 0.001f))
						{
							shadowTriangles.Add(num18);
							shadowTriangles.Add(num21);
							shadowTriangles.Add(num20);
							shadowTriangles.Add(num18);
							shadowTriangles.Add(num20);
							shadowTriangles.Add(num19);
						}
					}
				}
			}
			if (shadowTriangles.Count == 0)
			{
				shadowVertices.Clear();
			}
			else
			{
				CompactShadowVertices();
			}
			shadowProxyMesh.Clear();
			shadowProxyMesh.indexFormat = ((shadowVertices.Count > 65535) ? IndexFormat.UInt32 : IndexFormat.UInt16);
			shadowProxyMesh.SetVertices(shadowVertices);
			shadowProxyMesh.SetTriangles(shadowTriangles, 0);
			shadowProxyMesh.RecalculateNormals();
			shadowProxyMesh.RecalculateBounds();
			float Top(int pile, int ring, int angle)
			{
				if (ring < 0 || ring >= rings)
				{
					return 0f;
				}
				int num22 = shadowCells[(pile * rings + ring) * angles + (angle + angles) % angles];
				int num23 = 0;
				while (num22 != 0)
				{
					num23++;
					num22 >>= 1;
				}
				return (float)num23 / 16f;
			}
		}

		private void CompactShadowVertices()
		{
			shadowRemap.Clear();
			shadowCompacted.Clear();
			for (int i = 0; i < shadowVertices.Count; i++)
			{
				shadowRemap.Add(-1);
			}
			for (int j = 0; j < shadowTriangles.Count; j++)
			{
				int index = shadowTriangles[j];
				if (shadowRemap[index] < 0)
				{
					shadowRemap[index] = shadowCompacted.Count;
					shadowCompacted.Add(shadowVertices[index]);
				}
				shadowTriangles[j] = shadowRemap[index];
			}
			shadowVertices.Clear();
			shadowVertices.AddRange(shadowCompacted);
		}

		public void SetSourceSurfaceMultiplier(float multiplier)
		{
			multiplier = Mathf.Clamp(multiplier, 1f, 1.4641001f);
			if (!Mathf.Approximately(sourceSurfaceMultiplier, multiplier))
			{
				sourceSurfaceMultiplier = multiplier;
				renderedStrandCount = CalculateRenderedStrandCount(activeLayout.strandCount);
				resourcesDirty = true;
				ClearRenderedPickPoseCache();
			}
		}

		public void SetSourceBudget(int maximum)
		{
			maximum = Mathf.Clamp(maximum, 0, 5000000);
			if (sourceBudget != maximum)
			{
				sourceBudget = maximum;
				renderedStrandCount = CalculateRenderedStrandCount(activeLayout.strandCount);
				resourcesDirty = true;
				ClearRenderedPickPoseCache();
			}
		}

		public HayRarity ResolveFiniteRarity(int logical)
		{
			if (logical < 0 || logical >= activeLayout.strandCount || finiteRarityWords == null)
			{
				return HayRarity.Common;
			}
			return (HayRarity)((finiteRarityWords[logical >> 4] >> (logical & 0xF) * 2) & 3);
		}

		public void SetRareLogicalIndices(IReadOnlyList<int> ids)
		{
			int num = Math.Max(1, (activeLayout.strandCount + 15) / 16);
			bool flag = finiteRarityWords == null || finiteRarityWords.Length != num || finiteRareIds.Count != ids.Count;
			if (!flag)
			{
				for (int i = 0; i < ids.Count; i++)
				{
					if (ids[i] != finiteRareIds[i])
					{
						flag = true;
						break;
					}
				}
			}
			if (!flag)
			{
				return;
			}
			if (finiteRarityWords == null || finiteRarityWords.Length != num)
			{
				finiteRarityWords = new uint[num];
			}
			else
			{
				foreach (int finiteRareId in finiteRareIds)
				{
					if ((uint)finiteRareId < (uint)activeLayout.strandCount)
					{
						finiteRarityWords[finiteRareId >> 4] &= (uint)(~(3 << (finiteRareId & 0xF) * 2));
					}
				}
			}
			finiteRareIds.Clear();
			for (int j = 0; j < ids.Count; j++)
			{
				int num2 = ids[j];
				finiteRareIds.Add(num2);
				if ((uint)num2 < (uint)activeLayout.strandCount)
				{
					uint num3 = ((j >= 10) ? 1u : 3u);
					finiteRarityWords[num2 >> 4] |= num3 << (num2 & 0xF) * 2;
				}
			}
			guaranteedDiamondLogicalIndex = ((ids.Count > 0) ? ids[0] : (-1));
			guaranteedGoldLogicalIndex = ((ids.Count > 10) ? ids[10] : (-1));
			finiteRarityDirty = true;
			rareSampleRevision++;
			MeshPileStateVersion++;
			ClearRenderedPickPoseCache();
		}

		public void BindFiniteRarity(MaterialPropertyBlock target)
		{
			int num = Math.Max(1, (activeLayout.strandCount + 15) / 16);
			if (finiteRarityWords == null || finiteRarityWords.Length != num)
			{
				SetRareLogicalIndices(finiteRareIds.ToArray());
			}
			if (finiteRarityBuffer == null || finiteRarityBuffer.count != num)
			{
				finiteRarityBuffer?.Dispose();
				finiteRarityBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, num, 4);
				finiteRarityDirty = true;
			}
			if (finiteRarityDirty)
			{
				finiteRarityBuffer.SetData(finiteRarityWords);
				finiteRarityDirty = false;
			}
			target.SetBuffer("_PileRareWords", finiteRarityBuffer);
		}

		public void SetPileMode(SearchPileMode mode)
		{
			mode = SearchPileModes.Normalize((int)mode);
			if (PileMode == mode)
			{
				RefreshColumnSettling();
				return;
			}
			PileMode = mode;
			RefreshColumnSettling();
			duckRenderer?.Dispose();
			duckRenderer = null;
			ClearRenderedPickPoseCache();
			resourcesDirty = true;
		}

		public void ApplyDifficultyStrandScale(float scale)
		{
			recoveryStrawAppearanceApplied = false;
			scale = Mathf.Clamp(scale, 0.75f, 1.5f);
			minimumStrandLength = 0.16f * scale;
			maximumStrandLength = 0.32f * scale;
			strandWidth = 0.0095f * Mathf.Sqrt(scale);
			renderDensity = 1f;
			UpdateBounds();
			resourcesDirty = true;
		}

		private void OnEnable()
		{
			Configure(layout);
			RenderPipelineManager.beginCameraRendering += RenderFilteredCamera;
		}

		private void OnDisable()
		{
			duckRenderer?.Dispose();
			duckRenderer = null;
			RenderPipelineManager.beginCameraRendering -= RenderFilteredCamera;
			filteredDrawReady = false;
			ClearRenderedPickPoseCache();
			ReleaseGpuResources();
			ReleaseSettleState();
			ReleaseShadowProxy();
			ReleaseInteriorDensityProxy();
		}

		private void OnDestroy()
		{
			ClearRenderedPickPoseCache();
			ReleaseGpuResources();
			ReleaseSettleState();
			ReleaseShadowProxy();
			ReleaseInteriorDensityProxy();
		}

		private void OnValidate()
		{
			minimumStrandLength = Mathf.Max(0.005f, minimumStrandLength);
			maximumStrandLength = Mathf.Max(minimumStrandLength, maximumStrandLength);
			strandWidth = Mathf.Max(0.001f, strandWidth);
			minimumScreenHalfWidthPixels = Mathf.Clamp(minimumScreenHalfWidthPixels, 0.4f, 0.9f);
			buriedStrandWidthMultiplier = Mathf.Clamp(buriedStrandWidthMultiplier, 1f, 2.5f);
			buriedBrightness = Mathf.Clamp(buriedBrightness, 0.25f, 0.7f);
			renderDensity = Mathf.Clamp(renderDensity, 0.05f, 1f);
			depletionFadeSeconds = Mathf.Max(0.01f, depletionFadeSeconds);
			exposedStrandsPerCell = Mathf.Clamp(exposedStrandsPerCell, 128, 2048);
			visibleAngularFraction = Mathf.Clamp(visibleAngularFraction, 0.45f, 0.75f);
			rarityTuning = rarityTuning.Validated();
			needleLogicalIndex = Mathf.Max(-1, needleLogicalIndex);
			Configure(layout.Validated());
		}

		public void ConfigureRarityPresentation(HayRarityTuning tuning, int buriedNeedleLogicalIndex = -1)
		{
			rarityTuning = tuning.Validated();
			SetNeedleLogicalIndex(buriedNeedleLogicalIndex);
			RefreshGuaranteedRareLogicalIndices();
		}

		public void SetNeedleLogicalIndex(int logicalIndex)
		{
			needleLogicalIndex = Mathf.Max(-1, logicalIndex);
			RefreshGuaranteedRareLogicalIndices();
		}

		private void RefreshGuaranteedRareLogicalIndices()
		{
			guaranteedGoldLogicalIndex = ((finiteRareIds.Count > 10) ? finiteRareIds[10] : (-1));
			guaranteedLapisLogicalIndex = ResolveGuaranteedRareLogicalIndex(HayRarity.Lapis, 0.35f, 461845907u);
			guaranteedDiamondLogicalIndex = ((finiteRareIds.Count > 0) ? finiteRareIds[0] : (-1));
		}

		private int ResolveGuaranteedRareLogicalIndex(HayRarity rarity, float sampledDepthRank, uint salt)
		{
			if (rarity == HayRarity.Common || activeLayout.strandCount <= 0)
			{
				return -1;
			}
			int cellCount = GetCellCount(activeLayout.cellGrid);
			if (cellCount <= 0)
			{
				return -1;
			}
			int num = (int)(HayHash((uint)activeLayout.seed ^ salt) % (uint)cellCount);
			for (int i = 0; i < Mathf.Min(cellCount, 16); i++)
			{
				int cellIndex = (num + i * 97) % cellCount;
				int renderedCellStrandCapacity = GetRenderedCellStrandCapacity(cellIndex);
				if (renderedCellStrandCapacity > 0)
				{
					int renderedOrdinalWithinCell = Mathf.Clamp(Mathf.RoundToInt((float)(renderedCellStrandCapacity - 1) * sampledDepthRank), 0, renderedCellStrandCapacity - 1);
					int num2 = ResolveRenderedLogicalStrandIndex(cellIndex, renderedOrdinalWithinCell);
					if (num2 >= 0 && num2 != needleLogicalIndex && num2 != guaranteedGoldLogicalIndex && num2 != guaranteedLapisLogicalIndex && TryGetNormalizedDepthHeight(num2, out var normalizedHeight) && HayRarityResolver.IsEligibleAtNormalizedDepth(rarity, normalizedHeight))
					{
						return num2;
					}
				}
			}
			return -1;
		}

		public static Vector4 ResolveRarityShaderThresholds(HayRarityTuning tuning)
		{
			HayRarityResolver.ResolveCumulativeSlotThresholds(tuning, out var diamondEnd, out var lapisEnd, out var goldEnd);
			return new Vector4(diamondEnd, lapisEnd, goldEnd, 1000000f);
		}

		public void Configure(HayDomeLayout value)
		{
			HayDomeLayout other = value.Validated();
			bool num = !activeLayout.SamePiles(other) || activeLayout.center != other.center || !Mathf.Approximately(activeLayout.radius, other.radius) || !Mathf.Approximately(activeLayout.height, other.height) || activeLayout.strandCount != other.strandCount || activeLayout.seed != other.seed || activeLayout.distributionVersion != other.distributionVersion || activeLayout.cellGrid != other.cellGrid;
			bool flag = activeLayout.cellGrid != other.cellGrid;
			layout = other;
			activeLayout = other;
			if (num)
			{
				ClearScorch();
				ClearRenderedPickPoseCache();
				duckRenderer?.Dispose();
				duckRenderer = null;
			}
			renderedStrandCount = CalculateRenderedStrandCount(other.strandCount);
			RefreshGuaranteedRareLogicalIndices();
			UpdateBounds();
			if (flag || currentCellRemaining == null || currentCellRemaining.Length != GetCellCount(other.cellGrid))
			{
				AllocateCellState(GetCellCount(other.cellGrid));
				AllocateVerticalOccupancyState(GetCellCount(other.cellGrid));
			}
			int hiddenWordCount = GetHiddenWordCount(other.strandCount);
			if (hiddenStrandWords == null || hiddenStrandWords.Length != hiddenWordCount)
			{
				AllocateHiddenStrandState(hiddenWordCount);
			}
			resourcesDirty = true;
		}

		public void Configure(Vector3 center, float radius, float height, int strandCount, int seed, Vector3Int cellGrid)
		{
			Configure(new HayDomeLayout
			{
				center = center,
				radius = radius,
				height = height,
				strandCount = strandCount,
				seed = seed,
				cellGrid = cellGrid
			});
		}

		public void SetWorldCenter(Vector3 center)
		{
			if (!float.IsNaN(center.x) && !float.IsInfinity(center.x) && !float.IsNaN(center.y) && !float.IsInfinity(center.y) && !float.IsNaN(center.z) && !float.IsInfinity(center.z))
			{
				layout.center = center;
				activeLayout.center = center;
				ClearRenderedPickPoseCache();
				UpdateBounds();
			}
		}

		public bool TryGetRenderedStrandPose(int cellIndex, int renderedOrdinal, out HayStrandPose pose)
		{
			pose = default;
			int renderedCellStrandCapacity = GetRenderedCellStrandCapacity(cellIndex);
			if (renderedCellStrandCapacity <= 0 || renderedOrdinal < 0 || renderedOrdinal >= renderedCellStrandCapacity)
			{
				return false;
			}
			if (!renderedPickPoseCache.TryGetValue(cellIndex, out var value) || value == null || value.Length != renderedCellStrandCapacity)
			{
				if (value != null)
				{
					renderedPickSpatialCache.Remove(cellIndex);
				}
				EvictOldestPickCellIfFull();
				using (PickPoseBuildMarker.Auto())
				{
					value = RentPickPoses(renderedCellStrandCapacity);
					if (!SearchPileModes.UsesMeshPile(PileMode))
					{
						EnsureRareSamples();
					}
					FillRenderedPickPoses(cellIndex, value);
					renderedPickPoseCache[cellIndex] = value;
					renderedPickPoseCacheOrder.Enqueue(cellIndex);
				}
			}
			pose = value[renderedOrdinal];
			if (pose.LogicalIndex >= 0)
			{
				return pose.CellIndex == cellIndex;
			}
			return false;
		}

		internal void PrewarmPickCells(IReadOnlyList<int> cells, int first, int last)
		{
			if (cells == null)
			{
				return;
			}
			coldPickCells.Clear();
			coldPickCapacities.Clear();
			for (int i = Mathf.Max(0, first); i < last && i < cells.Count; i++)
			{
				int num = cells[i];
				int num2 = ((num >= 0) ? GetRenderedCellStrandCapacity(num) : 0);
				if (num2 > 0 && !coldPickCells.Contains(num) && (!renderedPickPoseCache.TryGetValue(num, out var value) || value == null || value.Length != num2))
				{
					coldPickCells.Add(num);
					coldPickCapacities.Add(num2);
					if (coldPickCells.Count >= 12)
					{
						break;
					}
				}
			}
			int count = coldPickCells.Count;
			if (count >= 2)
			{
				if (coldPickPoses.Length < count)
				{
					coldPickPoses = new HayStrandPose[count][];
					coldPickIndices = new HayPickSpatialIndex[count];
				}
				bool flag = SearchPileModes.UsesMeshPile(PileMode);
				if (!flag)
				{
					EnsureRareSamples();
				}
				if (buildColdPickCell == null)
				{
					buildColdPickCell = BuildColdPickCell;
				}
				for (int j = 0; j < count; j++)
				{
					coldPickPoses[j] = RentPickPoses(coldPickCapacities[j]);
				}
				using (PickPoseBuildMarker.Auto())
				{
					Parallel.For(0, count, buildColdPickCell);
				}
				for (int k = 0; k < count; k++)
				{
					StorePickCell(coldPickCells[k], coldPickPoses[k], coldPickIndices[k], flag);
					coldPickPoses[k] = null;
					coldPickIndices[k] = null;
				}
				coldPickCells.Clear();
				coldPickCapacities.Clear();
			}
		}

		private void BuildColdPickCell(int slot)
		{
			HayStrandPose[] poses = coldPickPoses[slot];
			FillRenderedPickPoses(coldPickCells[slot], poses);
			coldPickIndices[slot] = new HayPickSpatialIndex(poses);
		}

		private void FillRenderedPickPoses(int cellIndex, HayStrandPose[] poses)
		{
			int cellCount = GetCellCount(activeLayout.cellGrid);
			int strandCount = activeLayout.strandCount;
			int cellStrandCapacity = GetCellStrandCapacity(cellIndex, cellCount, strandCount);
			if (cellStrandCapacity <= 0)
			{
				Array.Clear(poses, 0, poses.Length);
				return;
			}
			int num = poses.Length;
			bool flag = SearchPileModes.UsesMeshPile(PileMode);
			for (int i = 0; i < num; i++)
			{
				int num2 = ResolveLogicalStrandIndex(cellIndex, ResolveStableSampledOrdinal(i, num, cellStrandCapacity), cellCount, strandCount);
				if (!flag)
				{
					num2 = rareSamples.Resolve(cellIndex, i, num2);
				}
				if (num2 >= 0)
				{
					TryGetStrandPose(num2, out poses[i]);
				}
				else
				{
					poses[i] = default;
				}
			}
		}

		private HayStrandPose[] RentPickPoses(int capacity)
		{
			for (int num = pickPosePool.Count - 1; num >= 0; num--)
			{
				HayStrandPose[] array = pickPosePool[num];
				if (array.Length == capacity)
				{
					pickPosePool.RemoveAt(num);
					return array;
				}
			}
			return new HayStrandPose[capacity];
		}

		private void EvictOldestPickCellIfFull()
		{
			while (renderedPickPoseCache.Count >= 512 && renderedPickPoseCacheOrder.Count > 0)
			{
				int key = renderedPickPoseCacheOrder.Dequeue();
				if (!renderedPickPoseCache.TryGetValue(key, out var value))
				{
					continue;
				}
				renderedPickPoseCache.Remove(key);
				renderedPickSpatialCache.Remove(key);
				if (value != null)
				{
					if (pickPosePool.Count >= 32)
					{
						pickPosePool.RemoveAt(0);
					}
					pickPosePool.Add(value);
				}
				break;
			}
		}

		private void StorePickCell(int cell, HayStrandPose[] poses, HayPickSpatialIndex index, bool meshPile)
		{
			if (poses != null && index != null)
			{
				EvictOldestPickCellIfFull();
				renderedPickPoseCache[cell] = poses;
				renderedPickPoseCacheOrder.Enqueue(cell);
				if (meshPile)
				{
					index.IncludeMeshBounds(SearchPileVisuals.MeshFor(PileMode, goal: false));
					index.IncludeMeshBounds(SearchPileVisuals.MeshFor(PileMode, goal: true));
				}
				renderedPickSpatialCache[cell] = index;
			}
		}

		private HayPickSpatialIndex GetPickSpatialIndex(int cell)
		{
			if (!TryGetRenderedStrandPose(cell, 0, out var _))
			{
				return null;
			}
			if (!renderedPickSpatialCache.TryGetValue(cell, out var value))
			{
				using (PickIndexBuildMarker.Auto())
				{
					value = new HayPickSpatialIndex(renderedPickPoseCache[cell]);
					if (SearchPileModes.UsesMeshPile(PileMode))
					{
						value.IncludeMeshBounds(SearchPileVisuals.MeshFor(PileMode, goal: false));
						value.IncludeMeshBounds(SearchPileVisuals.MeshFor(PileMode, goal: true));
					}
					renderedPickSpatialCache[cell] = value;
				}
			}
			return value;
		}

		internal void CollectRenderedStrandsInBounds(int cell, Bounds bounds, List<HayStrandPose> result)
		{
			result.Clear();
			GetPickSpatialIndex(cell)?.Query(bounds, result);
		}

		internal void CollectRenderedStrandsInBoundsUnordered(int cell, Bounds bounds, List<HayStrandPose> result)
		{
			result.Clear();
			GetPickSpatialIndex(cell)?.QueryUnordered(bounds, result);
		}

		internal void CollectRenderedStrandsNearRay(int cell, Ray ray, float distance, List<HayStrandPose> result)
		{
			result.Clear();
			HayPickSpatialIndex pickSpatialIndex = GetPickSpatialIndex(cell);
			if (pickSpatialIndex == null)
			{
				return;
			}
			if (!float.IsFinite(pickSpatialIndex.MaximumReach))
			{
				result.AddRange(renderedPickPoseCache[cell]);
				return;
			}
			Bounds midpointBounds = pickSpatialIndex.MidpointBounds;
			midpointBounds.Expand(pickSpatialIndex.MaximumReach * 2f);
			float near = 0f;
			float far = Mathf.Max(0f, distance);
			if (ClipRaySegment(midpointBounds, ray, ref near, ref far))
			{
				Bounds bounds = new Bounds(ray.GetPoint(near), Vector3.zero);
				bounds.Encapsulate(ray.GetPoint(far));
				bounds.Expand(pickSpatialIndex.MaximumReach * 2f);
				pickSpatialIndex.Query(bounds, result);
			}
		}

		internal static bool ClipRaySegment(Bounds box, Ray ray, ref float near, ref float far)
		{
			Vector3 min = box.min;
			Vector3 max = box.max;
			Vector3 origin = ray.origin;
			Vector3 direction = ray.direction;
			for (int i = 0; i < 3; i++)
			{
				float num = origin[i];
				float num2 = direction[i];
				if (Mathf.Abs(num2) < 1E-08f)
				{
					if (num < min[i] || num > max[i])
					{
						return false;
					}
					continue;
				}
				float num3 = (min[i] - num) / num2;
				float num4 = (max[i] - num) / num2;
				if (num3 > num4)
				{
					float num5 = num4;
					float num6 = num3;
					num3 = num5;
					num4 = num6;
				}
				if (num3 > near)
				{
					near = num3;
				}
				if (num4 < far)
				{
					far = num4;
				}
				if (near > far)
				{
					return false;
				}
			}
			return true;
		}

		private void ClearRenderedPickPoseCache()
		{
			renderedPickSpatialCache.Clear();
			renderedPickPoseCache.Clear();
			renderedPickPoseCacheOrder.Clear();
			pickPosePool.Clear();
			renderedSliceCache.Clear();
			renderedSliceCacheOrder.Clear();
		}

		public int ResolveRenderedStrandVerticalSlice(int cellIndex, int renderedOrdinal)
		{
			int renderedCellStrandCapacity = GetRenderedCellStrandCapacity(cellIndex);
			if (renderedCellStrandCapacity <= 0 || renderedOrdinal < 0 || renderedOrdinal >= renderedCellStrandCapacity)
			{
				return -1;
			}
			if (!renderedSliceCache.TryGetValue(cellIndex, out var value) || value == null || value.Length != renderedCellStrandCapacity)
			{
				while (renderedSliceCache.Count >= 512 && renderedSliceCacheOrder.Count > 0)
				{
					int key = renderedSliceCacheOrder.Dequeue();
					if (renderedSliceCache.Remove(key))
					{
						break;
					}
				}
				value = new byte[renderedCellStrandCapacity];
				for (int i = 0; i < renderedCellStrandCapacity; i++)
				{
					int logicalIndex = ResolveRenderedLogicalStrandIndex(cellIndex, i);
					value[i] = (byte)Mathf.Max(0, ResolveLogicalStrandVerticalSlice(logicalIndex));
				}
				renderedSliceCache[cellIndex] = value;
				renderedSliceCacheOrder.Enqueue(cellIndex);
			}
			return value[renderedOrdinal];
		}

		public void SetCellRemaining01(int cellIndex, float remaining)
		{
			if (currentCellRemaining == null || targetCellRemaining == null || (uint)cellIndex >= (uint)targetCellRemaining.Length)
			{
				return;
			}
			float num = Mathf.Clamp01(remaining);
			if (!Mathf.Approximately(targetCellRemaining[cellIndex], num) || !Mathf.Approximately(currentCellRemaining[cellIndex], num))
			{
				targetCellRemaining[cellIndex] = num;
				currentCellRemaining[cellIndex] = num;
				if (CellNeedsExteriorForwardGuard(num, ushort.MaxValue))
				{
					exteriorRemainingGuardNeeded = true;
				}
				if (transitioningCells == null || transitioningCells.Length != targetCellRemaining.Length)
				{
					transitioningCells = new bool[targetCellRemaining.Length];
				}
				transitioningCells[cellIndex] = false;
				activeCellTransitions.Remove(cellIndex);
				cellRemainingUploadDirty = true;
				MeshPileStateVersion++;
			}
		}

		public void ApplyCellSnapshot(IReadOnlyList<float> remainingByCell)
		{
			int cellCount = GetCellCount(activeLayout.Validated().cellGrid);
			if (currentCellRemaining == null || currentCellRemaining.Length != cellCount)
			{
				AllocateCellState(cellCount);
			}
			activeCellTransitions.Clear();
			if (transitioningCells == null || transitioningCells.Length != cellCount)
			{
				transitioningCells = new bool[cellCount];
			}
			else
			{
				Array.Clear(transitioningCells, 0, transitioningCells.Length);
			}
			exteriorRemainingGuardNeeded = false;
			for (int i = 0; i < cellCount; i++)
			{
				float num = ((remainingByCell != null && i < remainingByCell.Count) ? Mathf.Clamp01(remainingByCell[i]) : 1f);
				currentCellRemaining[i] = num;
				targetCellRemaining[i] = num;
				if (CellNeedsExteriorForwardGuard(num, ushort.MaxValue))
				{
					exteriorRemainingGuardNeeded = true;
				}
			}
			UploadCellState();
		}

		public void ApplyVerticalOccupancySnapshot(IReadOnlyList<ushort> occupancyByCell)
		{
			int cellCount = GetCellCount(activeLayout.Validated().cellGrid);
			if (cellVerticalOccupancy == null || cellVerticalOccupancy.Length != cellCount)
			{
				AllocateVerticalOccupancyState(cellCount);
			}
			exteriorOccupancyGuardNeeded = false;
			for (int i = 0; i < cellCount; i++)
			{
				cellVerticalOccupancy[i] = ((occupancyByCell != null && i < occupancyByCell.Count) ? occupancyByCell[i] : ushort.MaxValue);
				if (CellNeedsExteriorForwardGuard(1f, (ushort)cellVerticalOccupancy[i]))
				{
					exteriorOccupancyGuardNeeded = true;
				}
			}
			UploadVerticalOccupancyState();
		}

		public void SetCellVerticalOccupancy(int cellIndex, ushort occupancyMask)
		{
			if (cellVerticalOccupancy == null || (uint)cellIndex >= (uint)cellVerticalOccupancy.Length)
			{
				return;
			}
			if (cellVerticalOccupancy[cellIndex] != occupancyMask)
			{
				NoteSettleChange(cellIndex, cellVerticalOccupancy[cellIndex], occupancyMask);
				cellVerticalOccupancy[cellIndex] = occupancyMask;
				if (CellNeedsExteriorForwardGuard(1f, occupancyMask))
				{
					exteriorOccupancyGuardNeeded = true;
				}
				verticalOccupancyUploadDirty = true;
				MeshPileStateVersion++;
			}
		}

		public void CommitCollisionCertifiedCellState(int cellIndex, float remaining, ushort occupancyMask)
		{
			if (currentCellRemaining != null && targetCellRemaining != null && (uint)cellIndex < (uint)currentCellRemaining.Length && cellVerticalOccupancy != null && (uint)cellIndex < (uint)cellVerticalOccupancy.Length)
			{
				float num = Mathf.Clamp01(remaining);
				targetCellRemaining[cellIndex] = num;
				currentCellRemaining[cellIndex] = num;
				if (CellNeedsExteriorForwardGuard(num, ushort.MaxValue))
				{
					exteriorRemainingGuardNeeded = true;
				}
				if (transitioningCells == null || transitioningCells.Length != currentCellRemaining.Length)
				{
					transitioningCells = new bool[currentCellRemaining.Length];
				}
				transitioningCells[cellIndex] = false;
				activeCellTransitions.Remove(cellIndex);
				cellRemainingUploadDirty = true;
				MeshPileStateVersion++;
				NoteSettleChange(cellIndex, cellVerticalOccupancy[cellIndex], occupancyMask);
				cellVerticalOccupancy[cellIndex] = occupancyMask;
				if (CellNeedsExteriorForwardGuard(1f, occupancyMask))
				{
					exteriorOccupancyGuardNeeded = true;
				}
				verticalOccupancyUploadDirty = true;
				MeshPileStateVersion++;
			}
		}

		public ushort GetCellVerticalOccupancy(int cellIndex)
		{
			if (cellVerticalOccupancy == null || (uint)cellIndex >= (uint)cellVerticalOccupancy.Length)
			{
				return ushort.MaxValue;
			}
			return (ushort)cellVerticalOccupancy[cellIndex];
		}

		public bool IsStrandInOccupiedSlice(HayStrandPose pose)
		{
			ushort num = GetCellVerticalOccupancy(pose.CellIndex);
			int num2 = LayerAtSettledHeight(pose.CellIndex, num, ResolveVerticalOccupancySlice(pose.Root));
			if (num2 >= 0 && num2 < 16)
			{
				return (num & (1 << num2)) != 0;
			}
			return false;
		}

		public int ResolveVerticalOccupancySlice(Vector3 worldPosition)
		{
			Vector3 vector = worldPosition - activeLayout.NearestCenter(worldPosition);
			float num = Mathf.Clamp01(new Vector2(vector.x, vector.z).magnitude / Mathf.Max(0.001f, activeLayout.radius));
			float num2 = activeLayout.height * Mathf.Sqrt(Mathf.Clamp01(1f - num * num));
			return ResolveVerticalOccupancySlice((num2 > 0.0001f) ? Mathf.Clamp01(vector.y / num2) : 1f);
		}

		public static int ResolveVerticalOccupancySlice(float normalizedHeight)
		{
			return Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(normalizedHeight) * 16f), 0, 15);
		}

		public static bool VerticalOccupancyIntersectsSliceNeighborhood(ushort occupancyMask, int sampledSlice, int adjacentSlicePadding = 1)
		{
			if (occupancyMask == 0 || sampledSlice < 0 || sampledSlice >= 16)
			{
				return false;
			}
			int num = Mathf.Clamp(adjacentSlicePadding, 0, 15);
			int num2 = Mathf.Max(0, sampledSlice - num);
			int num3 = Mathf.Min(15, sampledSlice + num);
			for (int i = num2; i <= num3; i++)
			{
				if ((occupancyMask & (1 << i)) != 0)
				{
					return true;
				}
			}
			return false;
		}

		internal static int VerticalSlice(int logicalIndex, int cellCount, int strandCount, int seed, float exponent)
		{
			if ((uint)logicalIndex >= (uint)strandCount || cellCount <= 0)
			{
				return -1;
			}
			int capacity = GetCellStrandCapacity(logicalIndex % cellCount, cellCount, strandCount);
			if (capacity <= 0)
			{
				return -1;
			}
			int ordinal = logicalIndex / cellCount;
			float jitter = HayHash01(HayHash((uint)(logicalIndex ^ seed ^ -1640531527)) + 7);
			return ResolveVerticalOccupancySlice(Mathf.Pow(Mathf.Max(Mathf.Clamp01(((float)ordinal + jitter) / (float)capacity), 0.0001f), exponent));
		}

		internal void ReadSliceFrame(out int seed, out float exponent)
		{
			seed = activeLayout.seed;
			exponent = activeLayout.DepthExponent;
		}

		public int ResolveLogicalStrandVerticalSlice(int logicalIndex)
		{
			int cellCount = GetCellCount(activeLayout.cellGrid);
			if (logicalIndex < 0 || logicalIndex >= activeLayout.strandCount || cellCount <= 0)
			{
				return -1;
			}
			int cellStrandCapacity = GetCellStrandCapacity(logicalIndex % cellCount, cellCount, activeLayout.strandCount);
			if (cellStrandCapacity <= 0)
			{
				return -1;
			}
			int num = logicalIndex / cellCount;
			float num2 = HayHash01(HayHash((uint)(logicalIndex ^ activeLayout.seed ^ -1640531527)) + 7);
			return ResolveVerticalOccupancySlice(Mathf.Pow(Mathf.Max(Mathf.Clamp01(((float)num + num2) / (float)cellStrandCapacity), 0.0001f), activeLayout.DepthExponent));
		}

		public static void ResolveLogicalOrdinalSearchRange(int logicalCapacity, int verticalSlice, out int firstOrdinal, out int endOrdinalExclusive)
		{
			ResolveLogicalOrdinalSearchRangeForDistribution(logicalCapacity, verticalSlice, out firstOrdinal, out endOrdinalExclusive);
		}

		public static void ResolveLogicalOrdinalSearchRangeForDistribution(int logicalCapacity, int verticalSlice, out int firstOrdinal, out int endOrdinalExclusive, int distributionVersion = 0)
		{
			int num = Mathf.Max(0, logicalCapacity);
			if (num == 0 || verticalSlice < 0 || verticalSlice >= 16)
			{
				firstOrdinal = 0;
				endOrdinalExclusive = 0;
				return;
			}
			float num2 = (float)verticalSlice / 16f;
			float num3 = ((float)verticalSlice + 1f) / 16f;
			float p = 1f / ((distributionVersion == 1) ? 1f : 0.72f);
			float num4 = ((num2 <= 0f) ? 0f : Mathf.Pow(num2, p));
			float num5 = ((num3 >= 1f) ? 1f : Mathf.Pow(num3, p));
			firstOrdinal = Mathf.Clamp(Mathf.FloorToInt((float)num * num4) - 1, 0, num);
			endOrdinalExclusive = Mathf.Clamp(Mathf.CeilToInt((float)num * num5) + 1, firstOrdinal, num);
		}

		public void ApplyHiddenStrandSnapshot(IReadOnlyList<int> hiddenLogicalIndices)
		{
			EnsureHiddenStrandState();
			Array.Clear(hiddenStrandWords, 0, hiddenStrandWords.Length);
			if (hiddenLogicalIndices != null)
			{
				for (int i = 0; i < hiddenLogicalIndices.Count; i++)
				{
					int num = hiddenLogicalIndices[i];
					if ((uint)num < (uint)Mathf.Max(0, activeLayout.strandCount))
					{
						hiddenStrandWords[num >> 5] |= (uint)(1 << num);
					}
				}
			}
			predictedVisibilityScratch.Clear();
			predictedVisibilityScratch.AddRange(predictedStrandVisibility.Keys);
			foreach (int item in predictedVisibilityScratch)
			{
				if ((uint)item < (uint)activeLayout.strandCount)
				{
					uint num2 = (uint)(1 << (item & 0x1F));
					predictedStrandVisibility[item] = (hiddenStrandWords[item >> 5] & num2) == 0;
					hiddenStrandWords[item >> 5] |= num2;
				}
			}
			UploadHiddenStrandState();
		}

		public float GetCellRemaining01(int cellIndex)
		{
			if (currentCellRemaining == null || (uint)cellIndex >= (uint)currentCellRemaining.Length)
			{
				return 0f;
			}
			return currentCellRemaining[cellIndex];
		}

		public void SetStrandVisible(int logicalStrandIndex, bool visible)
		{
			if (predictedStrandVisibility.ContainsKey(logicalStrandIndex))
			{
				predictedStrandVisibility[logicalStrandIndex] = visible;
				visible = false;
			}
			SetPresentedStrandVisible(logicalStrandIndex, visible);
		}

		internal void SetStrandsVisible(IReadOnlyList<int> logicals, bool visible)
		{
			if (logicals == null || logicals.Count == 0)
			{
				return;
			}
			// The layout is constant throughout the batch. Allocate/check its bitset once.
            if(!visible && predictedStrandVisibility.Count==0 && logicals.Count>=32)
            {
                EnsureHiddenStrandState();
                int first=int.MaxValue,last=-1;
                for(int i=0;i<logicals.Count;i++){
                    int id=logicals[i];
                    if((uint)id>=(uint)activeLayout.strandCount)continue;
                    int word=id>>5;
                    uint old=hiddenStrandWords[word], next=old|(1u<<id);
                    if(old==next)continue;
                    hiddenStrandWords[word]=next;
                    if(word<first)first=word;
                    if(word>last)last=word;
                }
                if(last>=0){
                    firstDirtyHiddenWord=Mathf.Min(firstDirtyHiddenWord,first);
                    lastDirtyHiddenWord=Mathf.Max(lastDirtyHiddenWord,last);
                    NotifyStrandVisibilityChanged(true);
                }
                return;
            }
            bool flag = false;
			for (int i = 0; i < logicals.Count; i++)
			{
				int num = logicals[i];
				bool visible2 = visible;
				if (predictedStrandVisibility.ContainsKey(num))
				{
					predictedStrandVisibility[num] = visible;
					visible2 = false;
				}
				flag |= SetPresentedStrandVisibleRaw(num, visible2);
			}
			NotifyStrandVisibilityChanged(flag);
		}

		internal void SetStrandPredictedHidden(int logical, bool hidden)
		{
			if ((uint)logical >= (uint)Mathf.Max(0, activeLayout.strandCount))
			{
				return;
			}
			bool value2;
			if (hidden)
			{
				if (!predictedStrandVisibility.ContainsKey(logical))
				{
					predictedStrandVisibility.Add(logical, IsStrandVisible(logical));
				}
				predictedStrandUsers.TryGetValue(logical, out var value);
				predictedStrandUsers[logical] = value + 1;
				SetPresentedStrandVisible(logical, visible: false);
			}
			else if (predictedStrandVisibility.TryGetValue(logical, out value2))
			{
				if (predictedStrandUsers.TryGetValue(logical, out var value3) && value3 > 1)
				{
					predictedStrandUsers[logical] = value3 - 1;
					return;
				}
				predictedStrandUsers.Remove(logical);
				predictedStrandVisibility.Remove(logical);
				SetPresentedStrandVisible(logical, value2);
			}
		}

		internal void SetStrandsPredictedHidden(IReadOnlyList<int> logicals, bool hidden, int startIndex = 0, int count = -1)
		{
			if (logicals == null || logicals.Count == 0)
			{
				return;
			}
			int num = Mathf.Clamp(startIndex, 0, logicals.Count);
			int num2 = ((count < 0) ? logicals.Count : Mathf.Min(logicals.Count, num + Mathf.Max(0, count)));
			bool flag = false;
			int num3 = Mathf.Max(0, activeLayout.strandCount);
			for (int i = num; i < num2; i++)
			{
				int num4 = logicals[i];
				if ((uint)num4 >= (uint)num3)
				{
					continue;
				}
				bool value2;
				if (hidden)
				{
					if (!predictedStrandVisibility.ContainsKey(num4))
					{
						predictedStrandVisibility.Add(num4, IsStrandVisible(num4));
					}
					predictedStrandUsers.TryGetValue(num4, out var value);
					predictedStrandUsers[num4] = value + 1;
					flag |= SetPresentedStrandVisibleRaw(num4, visible: false);
				}
				else if (predictedStrandVisibility.TryGetValue(num4, out value2))
				{
					if (predictedStrandUsers.TryGetValue(num4, out var value3) && value3 > 1)
					{
						predictedStrandUsers[num4] = value3 - 1;
						continue;
					}
					predictedStrandUsers.Remove(num4);
					predictedStrandVisibility.Remove(num4);
					flag |= SetPresentedStrandVisibleRaw(num4, value2);
				}
			}
			NotifyStrandVisibilityChanged(flag);
		}

		private void SetPresentedStrandVisible(int logicalStrandIndex, bool visible)
		{
			NotifyStrandVisibilityChanged(SetPresentedStrandVisibleRaw(logicalStrandIndex, visible));
		}

		private bool SetPresentedStrandVisibleRaw(int logicalStrandIndex, bool visible)
		{
			if ((uint)logicalStrandIndex >= (uint)Mathf.Max(0, activeLayout.strandCount))
			{
				return false;
			}
			EnsureHiddenStrandState();
			int num = logicalStrandIndex >> 5;
			uint num2 = (uint)(1 << logicalStrandIndex);
			uint num3 = hiddenStrandWords[num];
			uint num4 = (visible ? (num3 & ~num2) : (num3 | num2));
			if (num3 == num4)
			{
				return false;
			}
			hiddenStrandWords[num] = num4;
			firstDirtyHiddenWord = Mathf.Min(firstDirtyHiddenWord, num);
			lastDirtyHiddenWord = Mathf.Max(lastDirtyHiddenWord, num);
			return true;
		}

		private void NotifyStrandVisibilityChanged(bool changed)
		{
			if (changed)
			{
				hiddenStrandUploadDirty = true;
				MeshPileStateVersion++;
			}
		}

		public bool IsStrandVisible(int logicalStrandIndex)
		{
			if ((uint)logicalStrandIndex >= (uint)Mathf.Max(0, activeLayout.strandCount))
			{
				return false;
			}
			EnsureHiddenStrandState();
			uint num = (uint)(1 << logicalStrandIndex);
			return (hiddenStrandWords[logicalStrandIndex >> 5] & num) == 0;
		}

		public static int GetCellStrandCapacity(int cellIndex, int totalCells, int totalStrands)
		{
			if (totalCells <= 0 || totalStrands <= 0 || (uint)cellIndex >= (uint)totalCells)
			{
				return 0;
			}
			int num = totalStrands / totalCells;
			int num2 = totalStrands % totalCells;
			return num + ((cellIndex < num2) ? 1 : 0);
		}

		public static int ResolveLogicalStrandIndex(int cellIndex, int ordinalWithinCell, int totalCells, int totalStrands)
		{
			int cellStrandCapacity = GetCellStrandCapacity(cellIndex, totalCells, totalStrands);
			if (ordinalWithinCell < 0 || ordinalWithinCell >= cellStrandCapacity)
			{
				return -1;
			}
			long num = (long)ordinalWithinCell * (long)totalCells + cellIndex;
			if (num >= totalStrands)
			{
				return -1;
			}
			return (int)num;
		}

		public static float ResolveNormalizedDepthHeight(int logicalIndex, int layoutSeed, int totalCells, int totalStrands)
		{
			return ResolveNormalizedDepthHeightForDistribution(logicalIndex, layoutSeed, totalCells, totalStrands);
		}

		public static float ResolveNormalizedDepthHeightForDistribution(int logicalIndex, int layoutSeed, int totalCells, int totalStrands, int distributionVersion = 0)
		{
			if (logicalIndex < 0 || logicalIndex >= totalStrands || totalCells <= 0)
			{
				return 1f;
			}
			int cellStrandCapacity = GetCellStrandCapacity(logicalIndex % totalCells, totalCells, totalStrands);
			if (cellStrandCapacity <= 0)
			{
				return 1f;
			}
			int num = logicalIndex / totalCells;
			float num2 = HayHash01(HayHash((uint)(logicalIndex ^ layoutSeed ^ -1640531527)) + 7);
			return Mathf.Pow(Mathf.Max(Mathf.Clamp01(((float)num + num2) / (float)cellStrandCapacity), 0.0001f), (distributionVersion == 1) ? 1f : 0.72f);
		}

		public static float EvaluateOrdinalVisibility(float remaining01, int ordinalWithinCell, int cellCapacity)
		{
			if (cellCapacity <= 0 || ordinalWithinCell < 0 || ordinalWithinCell >= cellCapacity)
			{
				return 0f;
			}
			return Mathf.Clamp01(Mathf.Clamp01(remaining01) * (float)cellCapacity - (float)ordinalWithinCell);
		}

		public int ResolveRenderedLogicalStrandIndex(int cellIndex, int renderedOrdinalWithinCell)
		{
			int cellCount = GetCellCount(activeLayout.cellGrid);
			int renderedCellStrandCapacity = GetRenderedCellStrandCapacity(cellIndex);
			int cellStrandCapacity = GetCellStrandCapacity(cellIndex, cellCount, activeLayout.strandCount);
			if (renderedOrdinalWithinCell < 0 || renderedOrdinalWithinCell >= renderedCellStrandCapacity || cellStrandCapacity <= 0)
			{
				return -1;
			}
			int ordinalWithinCell = ResolveStableSampledOrdinal(renderedOrdinalWithinCell, renderedCellStrandCapacity, cellStrandCapacity);
			int num = ResolveLogicalStrandIndex(cellIndex, ordinalWithinCell, cellCount, activeLayout.strandCount);
			if (renderedCellStrandCapacity == cellStrandCapacity || SearchPileModes.UsesMeshPile(PileMode))
			{
				return num;
			}
			EnsureRareSamples();
			return rareSamples.Resolve(cellIndex, renderedOrdinalWithinCell, num);
		}

		private void EnsureRareSamples()
		{
			rareSamples.Ensure(GetCellCount(activeLayout.cellGrid), ResolveExposedSamplesPerCell(), activeLayout.strandCount, rareSampleRevision, finiteRareIds);
		}

        public int GetRenderedCellStrandCapacity(int cellIndex)
	{
		int cellStrandCapacity = GetCellStrandCapacity(cellIndex, GetCellCount(activeLayout.cellGrid), activeLayout.strandCount);
		if (!SearchPileModes.UsesMeshPile(PileMode))
		{
			return Mathf.Min(cellStrandCapacity, ResolveExposedSamplesPerCell());
		}
		return cellStrandCapacity;
	}

	private int ResolveExposedSamplesPerCell()
	{
		int num = Mathf.Max(1, GetCellCount(activeLayout.cellGrid));
		int a = Mathf.Max(1, activeLayout.strandCount / num);
		int b = Mathf.Max(1, renderedStrandCount / num);
		float num2 = Mathf.Max(0.01f, activeLayout.radius / 15f);
		float num3 = Mathf.Max(0.01f, activeLayout.height / 11.5f);
		float num4 = (activeLayout.HasMultiplePiles ? ((float)activeLayout.PileCount) : 1f);
		return Mathf.Clamp(Mathf.Max(1, Mathf.RoundToInt((float)exposedStrandsPerCell * num2 * num3 * num4)), 1, Mathf.Min(a, b));
	}

	public static int ResolveStableSampledOrdinal(int sampledOrdinal, int sampledCapacity, int logicalCapacity)
		{
			if (sampledOrdinal < 0 || sampledCapacity <= 0 || logicalCapacity <= 0 || sampledOrdinal >= sampledCapacity)
			{
				return -1;
			}
			return Mathf.Min(logicalCapacity - 1, Mathf.FloorToInt(((float)sampledOrdinal + 0.5f) * ((float)logicalCapacity / (float)sampledCapacity)));
		}

		public bool TryPickVisibleStrand(Ray worldRay, int cellIndex, int logicalRemaining, float maximumRayDistance, out HayStrandPose selected)
		{
			float firstContactDistance;
			float crosshairDistanceSquared;
			return TryPickVisibleStrand(worldRay, cellIndex, logicalRemaining, maximumRayDistance, out selected, out firstContactDistance, out crosshairDistanceSquared);
		}

		public bool TryPickVisibleStrand(Ray worldRay, int cellIndex, int logicalRemaining, float maximumRayDistance, out HayStrandPose selected, out float firstContactDistance, out float crosshairDistanceSquared)
		{
			selected = default;
			firstContactDistance = float.PositiveInfinity;
			crosshairDistanceSquared = float.PositiveInfinity;
			int cellCount = GetCellCount(activeLayout.cellGrid);
			int renderedCellStrandCapacity = GetRenderedCellStrandCapacity(cellIndex);
			int cellStrandCapacity = GetCellStrandCapacity(cellIndex, cellCount, activeLayout.strandCount);
			if (renderedCellStrandCapacity <= 0 || cellStrandCapacity <= 0 || logicalRemaining <= 0 || worldRay.direction.sqrMagnitude < 1E-06f)
			{
				return false;
			}
			Ray ray = new Ray(worldRay.origin, worldRay.direction.normalized);
			int num = Mathf.Clamp(logicalRemaining, 0, cellStrandCapacity);
			CollectRenderedStrandsNearRay(cellIndex, ray, maximumRayDistance, rayPickCandidates);
			for (int i = 0; i < rayPickCandidates.Count; i++)
			{
				HayStrandPose hayStrandPose = rayPickCandidates[i];
				int logicalIndex = hayStrandPose.LogicalIndex;
				if (IsStrandVisible(logicalIndex) && logicalIndex / cellCount < num && IsStrandInOccupiedSlice(hayStrandPose) && TryRaycastRenderedRibbon(ray, hayStrandPose, maximumRayDistance, out var distance))
				{
					float num2 = 0f;
					if (!(distance > maximumRayDistance) && !(distance > firstContactDistance + 0.0001f) && (!(Mathf.Abs(distance - firstContactDistance) <= 0.0001f) || !(num2 >= crosshairDistanceSquared)))
					{
						firstContactDistance = distance;
						crosshairDistanceSquared = num2;
						selected = hayStrandPose;
					}
				}
			}
			return !float.IsPositiveInfinity(firstContactDistance);
		}

		private bool TryRaycastRenderedRibbon(Ray ray, HayStrandPose candidate, float maximumRayDistance, out float distance)
		{
			distance = float.PositiveInfinity;
			if (SearchPileModes.UsesMeshPile(PileMode))
			{
				return SearchPileVisuals.Raycast(PileMode, candidate.LogicalIndex == needleLogicalIndex, ray, candidate, maximumRayDistance, out distance);
			}
			Vector3 vector = ((candidate.Direction.sqrMagnitude > 1E-06f) ? candidate.Direction.normalized : Vector3.up);
			Vector3 root = candidate.Root;
			Vector3 vector2 = root + vector * Mathf.Max(0.001f, candidate.Length);
			Vector3 vector3 = ray.origin - root;
			if (vector3.sqrMagnitude <= 1E-06f)
			{
				vector3 = -ray.direction;
			}
			Vector3 rhs = ((Mathf.Abs(vector.y) < 0.92f) ? Vector3.up : Vector3.right);
			Vector3 vector4 = Vector3.Cross(vector, rhs);
			if (vector4.sqrMagnitude <= 1E-06f)
			{
				vector4 = Vector3.right;
			}
			vector4.Normalize();
			Vector3 b = Vector3.Cross(vector, vector3.normalized);
			if (b.sqrMagnitude <= 1E-06f)
			{
				b = vector4;
			}
			b.Normalize();
			float magnitude = vector3.magnitude;
			float a = Mathf.Lerp(0.55f, 1.05f, interiorComfort01);
			float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, Mathf.Lerp(1.65f, 2.15f, interiorComfort01), magnitude));
			Vector3 vector5 = Vector3.Lerp(vector4, b, t);
			if (vector5.sqrMagnitude <= 1E-06f)
			{
				vector5 = vector4;
			}
			vector5.Normalize();
			float num = Mathf.Lerp(Mathf.Lerp(0.42f, 0.34f, interiorComfort01), 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.16f, Mathf.Lerp(0.72f, 1.05f, interiorComfort01), magnitude)));
			float num2 = Mathf.Max(0.001f, candidate.Width * num);
			Vector3 a2 = root - vector5 * num2;
			Vector3 vector6 = root + vector5 * num2;
			Vector3 vector7 = vector2 - vector5 * num2;
			Vector3 vector8 = vector2 + vector5 * num2;
			bool flag = useTriangularStrands && useDistanceLod && filteredDrawReady && !visibilityFilterFailed;
			float num3 = (flag ? ResolveQuadTipScale(magnitude, quadLodStartDistance, quadLodEndDistance) : 1f);
			if (useTriangularStrands && (!flag || num3 <= 0f))
			{
				return TryRayTriangle(ray, a2, vector6, vector2, maximumRayDistance, out distance);
			}
			vector7 = vector2 - vector5 * (num2 * num3);
			vector8 = vector2 + vector5 * (num2 * num3);
			bool flag2 = TryRayTriangle(ray, a2, vector7, vector8, maximumRayDistance, out var distance2);
			bool flag3 = TryRayTriangle(ray, a2, vector8, vector6, maximumRayDistance, out var distance3);
			if (!flag2 && !flag3)
			{
				return false;
			}
			distance = ((flag2 & flag3) ? Mathf.Min(distance2, distance3) : (flag2 ? distance2 : distance3));
			return true;
		}

		internal static float ResolveQuadTipScale(float distance, float start, float end)
		{
			end = Mathf.Max(start + 0.1f, end);
			return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, distance));
		}

		private static bool TryRayTriangle(Ray ray, Vector3 a, Vector3 b, Vector3 c, float maximumRayDistance, out float distance)
		{
			distance = 0f;
			Vector3 vector = b - a;
			Vector3 vector2 = c - a;
			Vector3 rhs = Vector3.Cross(ray.direction, vector2);
			float num = Vector3.Dot(vector, rhs);
			if (Mathf.Abs(num) <= 1E-07f)
			{
				return false;
			}
			float num2 = 1f / num;
			Vector3 lhs = ray.origin - a;
			float num3 = Vector3.Dot(lhs, rhs) * num2;
			if (num3 < 0f || num3 > 1f)
			{
				return false;
			}
			Vector3 rhs2 = Vector3.Cross(lhs, vector);
			float num4 = Vector3.Dot(ray.direction, rhs2) * num2;
			if (num4 < 0f || num3 + num4 > 1f)
			{
				return false;
			}
			float num5 = Vector3.Dot(vector2, rhs2) * num2;
			if (num5 < 0f || num5 > maximumRayDistance)
			{
				return false;
			}
			distance = num5;
			return true;
		}

		internal bool TryGetStrandGeometry(int logicalIndex, out HayStrandGeometry geometry)
		{
			geometry = default;
			int cellCount = GetCellCount(activeLayout.cellGrid);
			if (logicalIndex < 0 || logicalIndex >= activeLayout.strandCount || cellCount <= 0)
			{
				return false;
			}
			int num = logicalIndex % cellCount;
			int cellStrandCapacity = GetCellStrandCapacity(num, cellCount, activeLayout.strandCount);
			if (cellStrandCapacity <= 0)
			{
				return false;
			}
			int num2 = logicalIndex / cellCount;
			int num3 = Mathf.Max(1, activeLayout.cellGrid.x);
			int num4 = Mathf.Max(1, activeLayout.cellGrid.y);
			int num5 = activeLayout.LocalAngular(num);
			int ring = Mathf.Min(num / num3, num4 - 1);
			uint num6 = HayHash((uint)(logicalIndex ^ activeLayout.seed ^ -1640531527));
			float random = HayHash01(num6);
			float num7 = HayHash01(num6 + 1);
			float num8 = HayHash01(num6 + 3);
			float t = HayHash01(num6 + 4);
			float num9 = HayHash01(num6 + 5);
			float num10 = HayHash01(num6 + 7);
			float num11 = activeLayout.SampleRadius(ring, random);
			float f = ((float)num5 + num7) / (float)activeLayout.AnglesPerPile * MathF.PI * 2f;
			Vector2 vector = new Vector2(Mathf.Cos(f), Mathf.Sin(f)) * (num11 * activeLayout.radius);
			float num12 = activeLayout.height * Mathf.Sqrt(Mathf.Clamp01(1f - num11 * num11));
			float a = Mathf.Clamp01(((float)num2 + num10) / (float)cellStrandCapacity);
			float num13 = num12 * Mathf.Pow(Mathf.Max(a, 0.0001f), activeLayout.DepthExponent);
			float num14 = num13;
			if (ColumnSettling && num12 > 0.0001f && cellVerticalOccupancy != null && num < cellVerticalOccupancy.Length)
			{
				int slice = ResolveVerticalOccupancySlice(num13 / num12);
				num14 -= (float)EmptyLayersBelow(num, (ushort)cellVerticalOccupancy[num], slice) * num12 / 16f;
			}
			Vector3 root = activeLayout.CenterForCell(num) + new Vector3(vector.x, num14, vector.y);
			float f2 = num8 * MathF.PI * 2f;
			float y = Mathf.Lerp(-0.42f, 0.76f, t);
			Vector3 normalized = new Vector3(Mathf.Cos(f2), y, Mathf.Sin(f2)).normalized;
			float length = Mathf.Lerp(minimumStrandLength, maximumStrandLength, num9);
			if (SearchPileModes.UsesMeshPile(PileMode))
			{
				bool goal = logicalIndex == needleLogicalIndex;
				length = SearchPileModes.PieceLength(PileMode, goal, num9);
			}
			geometry = new HayStrandGeometry(logicalIndex, num, root, normalized, length, num13, num12, num6);
			return true;
		}

		internal HayStrandPose PoseFromGeometry(in HayStrandGeometry geometry)
		{
			float f = ((geometry.DomeSurface > 0.0001f) ? Mathf.Clamp01(geometry.LocalHeight / geometry.DomeSurface) : 1f);
			float num = Mathf.Lerp(Mathf.Max(1f, buriedStrandWidthMultiplier), 1f, Mathf.Sqrt(f));
			float width = strandWidth * Mathf.Lerp(0.72f, 1.28f, HayHash01(geometry.HashState + 8)) * num;
			Color b = Color.Lerp(baseColor, tipColor, HayHash01(geometry.HashState + 6));
			Color color = Color.Lerp(darkColor, b, Mathf.Clamp01(0.34f + geometry.LocalHeight / Mathf.Max(activeLayout.height, 0.001f)));
			if (SearchPileModes.UsesMeshPile(PileMode))
			{
				width = geometry.Length * ((PileMode == SearchPileMode.HayInNeedles) ? 0.04f : 0.7f);
				color = Color.white;
			}
			return new HayStrandPose(geometry.LogicalIndex, geometry.CellIndex, geometry.Root, geometry.Direction, geometry.Length, width, color);
		}

		public bool TryGetStrandPose(int logicalIndex, out HayStrandPose pose)
		{
			pose = default;
			if (!TryGetStrandGeometry(logicalIndex, out var geometry))
			{
				return false;
			}
			pose = PoseFromGeometry(in geometry);
			return true;
		}

		public bool TryGetNormalizedDepthHeight(int logicalIndex, out float normalizedHeight)
		{
			normalizedHeight = 1f;
			if (!TryGetStrandGeometry(logicalIndex, out var geometry))
			{
				return false;
			}
			if (geometry.DomeSurface <= 0.0001f)
			{
				return false;
			}
			normalizedHeight = Mathf.Clamp01(geometry.LocalHeight / geometry.DomeSurface);
			return true;
		}

		private static uint HayHash(uint value)
		{
			value ^= value >> 16;
			value *= 2146121005;
			value ^= value >> 15;
			value *= 2221713035u;
			value ^= value >> 16;
			return value;
		}

		private static float HayHash01(uint value)
		{
			return (float)(HayHash(value) & 0xFFFFFF) * 5.9604645E-08f;
		}

		private static float DistanceRayToSegmentSquared(Ray ray, Vector3 segmentStart, Vector3 segmentEnd, float maximumRayDistance, out float distanceAlongRay)
		{
			Vector3 vector = segmentEnd - segmentStart;
			float sqrMagnitude = vector.sqrMagnitude;
			if (sqrMagnitude < 1E-06f)
			{
				distanceAlongRay = Mathf.Clamp(Vector3.Dot(segmentStart - ray.origin, ray.direction), 0f, maximumRayDistance);
				return (ray.GetPoint(distanceAlongRay) - segmentStart).sqrMagnitude;
			}
			Vector3 rhs = ray.origin - segmentStart;
			float num = Vector3.Dot(ray.direction, vector);
			float num2 = Vector3.Dot(ray.direction, rhs);
			float num3 = Vector3.Dot(vector, rhs);
			float num4 = sqrMagnitude - num * num;
			float num5 = ((num4 > 1E-06f) ? Mathf.Clamp01((num3 - num * num2) / num4) : Mathf.Clamp01(num3 / sqrMagnitude));
			distanceAlongRay = Mathf.Clamp(Vector3.Dot(segmentStart + vector * num5 - ray.origin, ray.direction), 0f, maximumRayDistance);
			num5 = Mathf.Clamp01(Vector3.Dot(ray.GetPoint(distanceAlongRay) - segmentStart, vector) / sqrMagnitude);
			Vector3 vector2 = segmentStart + vector * num5;
			distanceAlongRay = Mathf.Clamp(Vector3.Dot(vector2 - ray.origin, ray.direction), 0f, maximumRayDistance);
			return (ray.GetPoint(distanceAlongRay) - vector2).sqrMagnitude;
		}

		public void ResetDepletion()
		{
			ClearScorch();
			predictedStrandVisibility.Clear();
			predictedStrandUsers.Clear();
			if (currentCellRemaining == null || targetCellRemaining == null)
			{
				AllocateCellState(GetCellCount(activeLayout.Validated().cellGrid));
			}
			Array.Fill(currentCellRemaining, 1f);
			Array.Fill(targetCellRemaining, 1f);
			exteriorRemainingGuardNeeded = false;
			activeCellTransitions.Clear();
			if (transitioningCells == null || transitioningCells.Length != currentCellRemaining.Length)
			{
				transitioningCells = new bool[currentCellRemaining.Length];
			}
			else
			{
				Array.Clear(transitioningCells, 0, transitioningCells.Length);
			}
			EnsureHiddenStrandState();
			Array.Clear(hiddenStrandWords, 0, hiddenStrandWords.Length);
			if (cellVerticalOccupancy == null || cellVerticalOccupancy.Length != currentCellRemaining.Length)
			{
				AllocateVerticalOccupancyState(currentCellRemaining.Length);
			}
			else
			{
				Array.Fill(cellVerticalOccupancy, 65535u);
			}
			exteriorOccupancyGuardNeeded = false;
			UploadCellState();
			UploadVerticalOccupancyState();
			UploadHiddenStrandState();
		}

		private void Update()
		{
			if (currentCellRemaining == null || targetCellRemaining == null)
			{
				return;
			}
			float maxDelta = (Application.isPlaying ? Time.unscaledDeltaTime : (1f / 30f)) / Mathf.Max(0.01f, depletionFadeSeconds);
			bool flag = false;
			for (int num = activeCellTransitions.Count - 1; num >= 0; num--)
			{
				int num2 = activeCellTransitions[num];
				if ((uint)num2 >= (uint)currentCellRemaining.Length)
				{
					activeCellTransitions.RemoveAt(num);
				}
				else
				{
					float num3 = Mathf.MoveTowards(currentCellRemaining[num2], targetCellRemaining[num2], maxDelta);
					if (!Mathf.Approximately(num3, currentCellRemaining[num2]))
					{
						flag = true;
					}
					currentCellRemaining[num2] = num3;
					if (Mathf.Approximately(num3, targetCellRemaining[num2]))
					{
						transitioningCells[num2] = false;
						activeCellTransitions.RemoveAt(num);
					}
				}
			}
			if (flag)
			{
				UploadCellState();
			}
		}

		private static readonly Unity.Profiling.ProfilerMarker SweepSurface = new Unity.Profiling.ProfilerMarker("Dome.Surface");
		private static readonly Unity.Profiling.ProfilerMarker SweepShadow = new Unity.Profiling.ProfilerMarker("Dome.Shadow");
		private static readonly Unity.Profiling.ProfilerMarker SweepShadowSetup = new Unity.Profiling.ProfilerMarker("Dome.ShadowSetup");
		private void LateUpdate()
		{
			filteredDrawReady = false;
			if ((!Application.isPlaying && !renderInEditMode) || !base.isActiveAndEnabled)
			{
				return;
			}
			if (Application.isPlaying && (DevAdminPanel.HideHayDomeVisuals || RecoveryMeteorLasso.SuppressesSceneRendering))
			{
				if (shadowProxyRenderer != null)
				{
					shadowProxyRenderer.enabled = false;
				}
				if (interiorDensityProxyRenderer != null)
				{
					interiorDensityProxyRenderer.enabled = false;
				}
				return;
			}
			if (SearchPileModes.UsesMeshPile(PileMode))
			{
				if (shadowProxyRenderer != null)
				{
					shadowProxyRenderer.enabled = false;
				}
				if (interiorDensityProxyRenderer != null)
				{
					interiorDensityProxyRenderer.enabled = false;
				}
				return;
			}
			if (Application.isPlaying) using (SweepSurface.Auto()) global::LayeredFarmHaySurface.TryDraw(this);
            using (SweepShadowSetup.Auto()) EnsureShadowProxy(activeLayout.Validated());
			EnsureInteriorDensityProxy(activeLayout.Validated());
			if (shadowProxyRenderer != null)
			{
				shadowProxyRenderer.enabled = true;
			}
			if (interiorDensityProxyRenderer != null)
			{
				interiorDensityProxyRenderer.enabled = false;
			}
			using (SweepShadow.Auto()) RefreshExcavatedShadow();
			
			if (!EnsureResources() || renderedStrandCount <= 0)
			{
				return;
			}
			FlushPendingGpuState();
			ResolveCameraRenderWindow(out var firstAngularCell, out var visibleAngularCells, out var firstGuardAngularCell, out var guardAngularCells, out var visibleStrandCount, out var samplesPerCell);
			if (visibleStrandCount > 0)
			{
				float num = (cameraUsesInteriorFrontier ? 1f : 0f);
				float num2 = (Application.isPlaying ? Time.unscaledDeltaTime : (1f / 30f));
				interiorComfort01 = Mathf.MoveTowards(interiorComfort01, num, num2 / ((num > interiorComfort01) ? 0.16f : 0.28f));
				UpdateMaterialProperties(propertyBlock);
				// The recovered player shader has no editable source. Keep the native
				// player path intact and preview exact gameplay straw poses in Editor.
				
				interiorDensityProxyRenderer?.SetPropertyBlock(propertyBlock);
				propertyBlock.SetVector(HayViewCellWindowId, new Vector4(firstAngularCell, visibleAngularCells, visibleStrandCount, samplesPerCell));
				propertyBlock.SetVector(HayGuardCellWindowId, new Vector4(firstGuardAngularCell, guardAngularCells, 0f, 0f));
				propertyBlock.SetInt(HayRenderedStrandCountId, visibleStrandCount);
				RenderParams renderParams = new RenderParams(runtimeMaterial);
				renderParams.worldBounds = worldBounds;
				renderParams.matProps = propertyBlock;
				renderParams.layer = base.gameObject.layer;
				renderParams.shadowCastingMode = ShadowCastingMode.Off;
				renderParams.receiveShadows = false;
				renderParams.motionVectorMode = MotionVectorGenerationMode.ForceNoMotion;
				renderParams.reflectionProbeUsage = ReflectionProbeUsage.Off;
				renderParams.lightProbeUsage = LightProbeUsage.Off;
				RenderParams rparams = renderParams;
				EnsureStrandIndexBuffer();
				if (!TryRenderFiltered(rparams, firstAngularCell, visibleAngularCells, guardAngularCells, samplesPerCell))
				{
					Graphics.RenderPrimitivesIndexed(in rparams, MeshTopology.Triangles, strandIndexBuffer, useTriangularStrands ? 3 : 6, 0, visibleStrandCount);
				}
			}
		}

		private bool TryRenderFiltered(RenderParams renderParams, int firstAngular, int visibleAngular, int guardAngular, int samples)
		{
			if (!Application.isPlaying || !filterVisibleStrands || visibilityFilterFailed || !SystemInfo.supportsAsyncGPUReadback || cachedStrandBuffer == null || visibleAngular != activeLayout.cellGrid.x || guardAngular != 0)
			{
				return false;
			}
			filteredDrawParams = renderParams;
			filteredFirstAngular = firstAngular;
			filteredSamples = samples;
			filteredDrawReady = true;
			return true;
		}

		private void RenderFilteredCamera(ScriptableRenderContext context, Camera camera)
		{
			if (RecoveryMeteorLasso.SuppressesSceneRendering) return;
			if (SearchPileModes.UsesMeshPile(PileMode))
			{
				if (camera != null && base.isActiveAndEnabled && (Application.isPlaying || renderInEditMode) && (camera.cullingMask & (1 << base.gameObject.layer)) != 0 && !DevAdminPanel.HideHayDomeVisuals)
				{
					if (duckRenderer == null)
					{
						duckRenderer = new DuckPileRenderer();
					}
					duckRenderer.Render(camera, this, currentCellRemaining, cellVerticalOccupancy, hiddenStrandWords);
				}
			}
			else
			{
				if (!filteredDrawReady || !base.isActiveAndEnabled || camera == null || (camera.cullingMask & (1 << base.gameObject.layer)) == 0 || DevAdminPanel.HideHayDomeVisuals)
				{
					return;
				}
				RenderParams rparams = filteredDrawParams;
				rparams.camera = camera;
				try
				{
					if (visibilityFilter == null)
					{
						visibilityFilter = new HayDomeVisibilityFilter();
					}
					visibilityFilter.StateVersion = MeshPileStateVersion;
					if (!visibilityFilterFailed)
					{
						visibilityFilter.Render(camera, rparams, strandIndexBuffer, useTriangularStrands ? 3 : 6, filteredSamples, filteredFirstAngular, activeLayout, cachedStrandBuffer, cellRemainingBuffer, cellVerticalOccupancyBuffer, hiddenStrandBuffer, rareSamples.Buffer, rareSamples.Stride, maximumStrandLength, strandWidth * 1.28f * Mathf.Max(1f, buriedStrandWidthMultiplier), minimumScreenHalfWidthPixels, occludeHiddenStrands, useDistanceLod && useTriangularStrands, quadLodStartDistance, Mathf.Max(quadLodStartDistance + 0.1f, quadLodEndDistance));
						return;
					}
				}
				catch (Exception ex)
				{
					visibilityFilterFailed = true;
					visibilityFilter?.Dispose();
					visibilityFilter = null;
					Debug.LogWarning("[HayDomeRenderer] Visibility filtering fell back to full drawing: " + ex.Message, this);
				}
				Graphics.RenderPrimitivesIndexed(in rparams, MeshTopology.Triangles, strandIndexBuffer, useTriangularStrands ? 3 : 6, 0, filteredSamples * CellCount);
			}
		}

		private void EnsureStrandIndexBuffer()
		{
			if (strandIndexBuffer == null || !strandIndexBuffer.IsValid())
			{
				strandIndexBuffer?.Dispose();
				strandIndexBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Index, StrandQuadIndices.Length, 4);
				strandIndexBuffer.SetData(StrandQuadIndices);
			}
		}

		private void FlushPendingGpuState()
		{
			using (GpuStateUploadMarker.Auto())
			{
				if (cellRemainingUploadDirty)
				{
					UploadCellState();
				}
				if (verticalOccupancyUploadDirty)
				{
					UploadVerticalOccupancyState();
				}
				if (hiddenStrandUploadDirty)
				{
					UploadHiddenStrandState(changedWordsOnly: true);
				}
			}
		}

		private void ResolveCameraRenderWindow(out int firstAngularCell, out int visibleAngularCells, out int firstGuardAngularCell, out int guardAngularCells, out int visibleStrandCount, out int samplesPerCell)
		{
			int num = Mathf.Max(1, activeLayout.cellGrid.x);
			int num2 = Mathf.Max(1, activeLayout.cellGrid.y);
			firstAngularCell = 0;
			visibleAngularCells = num;
			firstGuardAngularCell = 0;
			guardAngularCells = 0;
			samplesPerCell = ResolveExposedSamplesPerCell();
			Camera camera = (Application.isPlaying ? Camera.main : null);
			if (!activeLayout.HasMultiplePiles && !enableAngularCameraCulling && camera != null && num > 2)
			{
				int num3 = ResolveAngularCellIndex(Vector3.ProjectOnPlane(camera.transform.position - activeLayout.center, Vector3.up), num);
				if (num3 >= 0)
				{
					firstAngularCell = num3;
				}
			}
			if (!activeLayout.HasMultiplePiles && enableAngularCameraCulling && Application.isPlaying && num > 2)
			{
				visibleAngularCells = Mathf.Clamp(Mathf.CeilToInt((float)num * visibleAngularFraction), 1, num);
				Camera camera2 = camera;
				bool marketingCameraActive = FilmCameraController.TryGetEnvironmentVisibilityCamera(out var visibilityCamera) && visibilityCamera != null;
				bool excavationCanExposeFarSide = exteriorRemainingGuardNeeded || exteriorOccupancyGuardNeeded;
				if (RequiresCompleteAngularSubmission(cameraInsideDome: false, marketingCameraActive, excavationCanExposeFarSide))
				{
					visibleAngularCells = num;
				}
				if (camera2 == null)
				{
					visibleAngularCells = num;
					cameraUsesInteriorFrontier = false;
					stableInteriorFocusAngularCell = -1;
				}
				else if (visibleAngularCells < num)
				{
					Vector3 vector = camera2.transform.position - activeLayout.center;
					Vector3 vector2 = Vector3.ProjectOnPlane(vector, Vector3.up);
					if (ShouldRenderFullDomeFromOverhead(vector, activeLayout.radius, activeLayout.height))
					{
						visibleAngularCells = num;
						cameraUsesInteriorFrontier = false;
					}
					else
					{
						float num4 = EvaluateDomeNormalizedDistance(vector, activeLayout.radius, activeLayout.height);
						if (cameraUsesInteriorFrontier)
						{
							if (num4 > 1.12f)
							{
								cameraUsesInteriorFrontier = false;
							}
						}
						else if (num4 < 1.06f)
						{
							cameraUsesInteriorFrontier = true;
						}
						if (cameraUsesInteriorFrontier && num4 >= 0.86f)
						{
							visibleAngularCells = num;
						}
						else if (RequiresCompleteAngularSubmission(cameraUsesInteriorFrontier, marketingCameraActive, excavationCanExposeFarSide))
						{
							visibleAngularCells = num;
						}
						int num5 = ResolveAngularCellIndex(cameraUsesInteriorFrontier ? Vector3.ProjectOnPlane(camera2.transform.forward, Vector3.up) : vector2, num);
						if (cameraUsesInteriorFrontier && num5 >= 0 && visibleAngularCells < num)
						{
							int protectedForwardCells = ResolveForwardProtectedAngularCellCount(num, camera2.fieldOfView, camera2.aspect);
							stableInteriorFocusAngularCell = ResolveHystereticInteriorFocusCell(stableInteriorFocusAngularCell, num5, visibleAngularCells, protectedForwardCells, num);
							num5 = stableInteriorFocusAngularCell;
						}
						if (num5 >= 0)
						{
							firstAngularCell = (num5 - visibleAngularCells / 2 + num) % num;
							if (!cameraUsesInteriorFrontier && visibleAngularCells < num && (exteriorRemainingGuardNeeded || exteriorOccupancyGuardNeeded))
							{
								int forwardCenterCell = ResolveAngularCellIndex(Vector3.ProjectOnPlane(camera2.transform.forward, Vector3.up), num);
								int protectedForwardCells2 = ResolveForwardProtectedAngularCellCount(num, camera2.fieldOfView, camera2.aspect);
								if (TryResolveForwardGuardWindow(num5, visibleAngularCells, forwardCenterCell, protectedForwardCells2, num, out firstGuardAngularCell, out guardAngularCells))
								{
									TryCapForwardGuardWindow(firstGuardAngularCell, guardAngularCells, forwardCenterCell, visibleAngularCells, num, 0.8f, out firstGuardAngularCell, out guardAngularCells);
								}
							}
						}
						else
						{
							visibleAngularCells = num;
							cameraUsesInteriorFrontier = false;
							stableInteriorFocusAngularCell = -1;
						}
						if (cameraUsesInteriorFrontier && visibleAngularCells < num)
						{
							TryResolveInteriorCameraGuardWindow(ResolveAngularCellIndex(vector2, num), firstAngularCell, visibleAngularCells, num, out firstGuardAngularCell, out guardAngularCells);
						}
					}
				}
			}
			if (!cameraUsesInteriorFrontier)
			{
				stableInteriorFocusAngularCell = -1;
			}
			long val = (long)(visibleAngularCells + guardAngularCells) * (long)num2 * samplesPerCell;
			visibleStrandCount = (int)Math.Min(val, 2147483647L);
		}

		public static bool ShouldRenderFullDomeFromOverhead(Vector3 fromBaseCenter, float radius, float height)
		{
			if (float.IsNaN(fromBaseCenter.x) || float.IsInfinity(fromBaseCenter.x) || float.IsNaN(fromBaseCenter.y) || float.IsInfinity(fromBaseCenter.y) || float.IsNaN(fromBaseCenter.z) || float.IsInfinity(fromBaseCenter.z))
			{
				return false;
			}
			float num = Mathf.Max(Mathf.Abs(radius), 0.001f);
			float num2 = Mathf.Max(Mathf.Abs(height), 0.001f);
			float num3 = new Vector2(fromBaseCenter.x, fromBaseCenter.z).magnitude / num;
			float num4 = fromBaseCenter.y / num2;
			float num5 = Mathf.Max(0f, fromBaseCenter.y) / num * 1.25f;
			if (num4 >= 0.55f)
			{
				return num3 <= 1.08f + num5;
			}
			return false;
		}

		public static int ResolveAngularCellIndex(Vector3 planarDirection, int angularCellCount)
		{
			if (angularCellCount <= 0 || planarDirection.sqrMagnitude <= 0.0001f)
			{
				return -1;
			}
			float num = Mathf.Repeat(Mathf.Atan2(planarDirection.z, planarDirection.x) / (MathF.PI * 2f), 1f);
			return Mathf.Min(angularCellCount - 1, Mathf.FloorToInt(num * (float)angularCellCount));
		}

		public static float EvaluateDomeNormalizedDistance(Vector3 fromBaseCenter, float radius, float height)
		{
			if (float.IsNaN(fromBaseCenter.x) || float.IsInfinity(fromBaseCenter.x) || float.IsNaN(fromBaseCenter.y) || float.IsInfinity(fromBaseCenter.y) || float.IsNaN(fromBaseCenter.z) || float.IsInfinity(fromBaseCenter.z) || fromBaseCenter.y < 0f)
			{
				return float.PositiveInfinity;
			}
			float num = Mathf.Max(Mathf.Abs(radius), 0.001f);
			float num2 = Mathf.Max(Mathf.Abs(height), 0.001f);
			float num3 = new Vector2(fromBaseCenter.x, fromBaseCenter.z).magnitude / num;
			float num4 = fromBaseCenter.y / num2;
			return Mathf.Sqrt(num3 * num3 + num4 * num4);
		}

		public static bool IsRayTraversalSampleEligible(Vector3 worldPoint, Vector3 domeBaseCenter, float radius, float height, ushort occupancyMask, int adjacentSlicePadding = 1)
		{
			return IsRayTraversalSampleEligibleInColumn(worldPoint, domeBaseCenter, radius, height, occupancyMask, -1, adjacentSlicePadding);
		}

		public static bool IsRayTraversalSampleEligibleInColumn(Vector3 worldPoint, Vector3 domeBaseCenter, float radius, float height, ushort occupancyMask, int cell, int adjacentSlicePadding = 1)
		{
			Vector3 fromBaseCenter = worldPoint - domeBaseCenter;
			if (EvaluateDomeNormalizedDistance(fromBaseCenter, radius, height) > 1f)
			{
				return false;
			}
			float num = Mathf.Max(Mathf.Abs(radius), 0.001f);
			float num2 = Mathf.Max(Mathf.Abs(height), 0.001f);
			float num3 = Mathf.Clamp01(new Vector2(fromBaseCenter.x, fromBaseCenter.z).magnitude / num);
			float num4 = num2 * Mathf.Sqrt(Mathf.Clamp01(1f - num3 * num3));
			int sampledSlice = ResolveVerticalOccupancySlice((num4 > 0.0001f) ? Mathf.Clamp01(fromBaseCenter.y / num4) : 1f);
			return VerticalOccupancyIntersectsSliceNeighborhood((cell >= 0) ? SettledMask(cell, occupancyMask) : SettledMask(occupancyMask), sampledSlice, adjacentSlicePadding);
		}

		public static bool AngularCellIsInWindow(int angularCell, int firstAngularCell, int angularCellsInWindow, int angularCellCount)
		{
			if (angularCellCount <= 0 || angularCellsInWindow <= 0 || angularCell < 0)
			{
				return false;
			}
			if (angularCellsInWindow >= angularCellCount)
			{
				return true;
			}
			int num = PositiveModulo(angularCell, angularCellCount);
			int num2 = PositiveModulo(firstAngularCell, angularCellCount);
			return PositiveModulo(num - num2, angularCellCount) < angularCellsInWindow;
		}

		public static int ResolveInteriorVisibleAngularCellCount(int angularCellCount, int exteriorVisibleAngularCells)
		{
			if (angularCellCount <= 0)
			{
				return 0;
			}
			int b = Mathf.CeilToInt((float)angularCellCount * 0.68f);
			return Mathf.Clamp(Mathf.Max(exteriorVisibleAngularCells, b), 1, angularCellCount);
		}

		public static int ResolveForwardProtectedAngularCellCount(int angularCellCount, float verticalFieldOfViewDegrees, float aspect, float marginDegrees = 20f)
		{
			if (angularCellCount <= 0)
			{
				return 0;
			}
			float num = Mathf.Clamp(verticalFieldOfViewDegrees, 1f, 179f) * (MathF.PI / 180f);
			float num2 = Mathf.Clamp(Mathf.Abs(aspect), 0.1f, 10f);
			float num3 = Mathf.Clamp(2f * Mathf.Atan(Mathf.Tan(num * 0.5f) * num2) * 57.29578f + Mathf.Max(0f, marginDegrees) * 2f, 1f, 360f);
			return Mathf.Clamp(Mathf.CeilToInt((float)angularCellCount * num3 / 360f), 1, angularCellCount);
		}

		public static bool CellNeedsExteriorForwardGuard(float remaining01, ushort occupancyMask)
		{
			if (!(Mathf.Clamp01(remaining01) <= 0.999999f))
			{
				return occupancyMask != ushort.MaxValue;
			}
			return true;
		}

		public static bool RequiresCompleteAngularSubmission(bool cameraInsideDome, bool marketingCameraActive, bool excavationCanExposeFarSide)
		{
			return cameraInsideDome | marketingCameraActive | excavationCanExposeFarSide;
		}

		public static bool TryCapForwardGuardWindow(int requestedFirstGuardCell, int requestedGuardCells, int forwardCenterCell, int primaryAngularCells, int angularCellCount, float maximumRenderedFraction, out int firstGuardAngularCell, out int guardAngularCells)
		{
			firstGuardAngularCell = 0;
			guardAngularCells = 0;
			if (angularCellCount <= 0 || requestedGuardCells <= 0)
			{
				return false;
			}
			int num = Mathf.Clamp(primaryAngularCells, 1, angularCellCount);
			int num2 = Mathf.Clamp(Mathf.FloorToInt((float)angularCellCount * Mathf.Clamp01(maximumRenderedFraction)), num, angularCellCount) - num;
			if (num2 <= 0)
			{
				return false;
			}
			int num3 = Mathf.Clamp(requestedGuardCells, 1, angularCellCount - num);
			int num4 = Mathf.Min(num3, num2);
			int num5 = PositiveModulo(requestedFirstGuardCell, angularCellCount);
			if (num4 < num3 && forwardCenterCell >= 0 && AngularCellIsInWindow(forwardCenterCell, num5, num3, angularCellCount))
			{
				int num6 = Mathf.Clamp(PositiveModulo(forwardCenterCell - num5, angularCellCount) - num4 / 2, 0, num3 - num4);
				num5 = PositiveModulo(num5 + num6, angularCellCount);
			}
			firstGuardAngularCell = num5;
			guardAngularCells = num4;
			return true;
		}

		public static int ResolveHystereticInteriorFocusCell(int currentFocusCell, int desiredFocusCell, int primaryAngularCells, int protectedForwardCells, int angularCellCount)
		{
			if (angularCellCount <= 0 || desiredFocusCell < 0)
			{
				return -1;
			}
			int num = PositiveModulo(desiredFocusCell, angularCellCount);
			if (currentFocusCell < 0 || currentFocusCell >= angularCellCount || primaryAngularCells >= angularCellCount)
			{
				return num;
			}
			int num2 = PositiveModulo(currentFocusCell, angularCellCount);
			int num3 = Mathf.Clamp(primaryAngularCells, 1, angularCellCount);
			int num4 = Mathf.Clamp(protectedForwardCells, 1, num3);
			int num5 = Mathf.Max(0, (num3 - num4) / 2);
			int num6 = PositiveModulo(num - num2, angularCellCount);
			if (Mathf.Abs((num6 > angularCellCount / 2) ? (num6 - angularCellCount) : num6) > num5)
			{
				return num;
			}
			return num2;
		}

		public static bool TryResolveForwardGuardWindow(int primaryCenterCell, int primaryAngularCells, int forwardCenterCell, int protectedForwardCells, int angularCellCount, out int firstGuardAngularCell, out int guardAngularCells)
		{
			firstGuardAngularCell = 0;
			guardAngularCells = 0;
			if (angularCellCount <= 0 || primaryCenterCell < 0 || forwardCenterCell < 0)
			{
				return false;
			}
			int num = Mathf.Clamp(primaryAngularCells, 1, angularCellCount);
			if (num >= angularCellCount)
			{
				return false;
			}
			int num2 = Mathf.Clamp(protectedForwardCells, 1, angularCellCount);
			int num3 = PositiveModulo(primaryCenterCell, angularCellCount);
			int num4 = PositiveModulo(PositiveModulo(forwardCenterCell, angularCellCount) - num3, angularCellCount);
			int num5 = ((num4 > angularCellCount / 2) ? (num4 - angularCellCount) : num4);
			int num6 = -(num / 2);
			int num7 = num6 + num - 1;
			int num8 = num5 - num2 / 2;
			int num9 = num8 + num2 - 1;
			int num10;
			int num11;
			if (num9 > num7)
			{
				num10 = Mathf.Max(num7 + 1, num8);
				num11 = num9;
			}
			else
			{
				if (num8 >= num6)
				{
					return false;
				}
				num10 = num8;
				num11 = Mathf.Min(num6 - 1, num9);
			}
			guardAngularCells = Mathf.Clamp(num11 - num10 + 1, 0, angularCellCount - num);
			if (guardAngularCells <= 0)
			{
				return false;
			}
			firstGuardAngularCell = PositiveModulo(num3 + num10, angularCellCount);
			return true;
		}

		public static bool TryResolveInteriorCameraGuardWindow(int cameraAngularCell, int firstPrimaryAngularCell, int primaryAngularCells, int angularCellCount, out int firstGuardAngularCell, out int guardAngularCells)
		{
			firstGuardAngularCell = 0;
			guardAngularCells = 0;
			if (angularCellCount <= 0 || cameraAngularCell < 0 || AngularCellIsInWindow(cameraAngularCell, firstPrimaryAngularCell, primaryAngularCells, angularCellCount))
			{
				return false;
			}
			guardAngularCells = Mathf.Clamp(Mathf.CeilToInt((float)angularCellCount * 0.25f), 1, angularCellCount);
			firstGuardAngularCell = PositiveModulo(cameraAngularCell - guardAngularCells / 2, angularCellCount);
			return true;
		}

		private static int PositiveModulo(int value, int divisor)
		{
			int num = value % divisor;
			if (num >= 0)
			{
				return num;
			}
			return num + divisor;
		}

		private bool EnsureResources()
		{
			if (!SupportsProceduralRendering())
			{
				if (!unsupportedWarningSent)
				{
					unsupportedWarningSent = true;
					Debug.LogWarning("[HayDomeRenderer] Procedural hay requires shader model 4.5 and GPU instancing. The cosmetic dome has been disabled on this device; gameplay cells remain usable.", this);
				}
				return false;
			}
			if (runtimeMaterial == null)
			{
				const string shaderPath = "assets/haydomeprocedural.shader";
				if (!nativeHayBundle)
				{
					if (Time.realtimeSinceStartupAsDouble < nextHayBundleRetry) return false;
					// Editor script reloads can reset the static reference while the bundle stays loaded.
					foreach (var bundle in AssetBundle.GetAllLoadedAssetBundles())
					{
						if (!bundle || bundle.isStreamedSceneAssetBundle || !bundle.Contains(shaderPath)) continue;
						nativeHayBundle = bundle;
						break;
					}
					if (!nativeHayBundle)
						nativeHayBundle = AssetBundle.LoadFromFile(System.IO.Path.Combine(Application.streamingAssetsPath, "native-hay-dome"));
					nextHayBundleRetry = nativeHayBundle ? 0 : Time.realtimeSinceStartupAsDouble + 5;
				}
				Shader shader = nativeHayBundle ? nativeHayBundle.LoadAsset<Shader>(shaderPath) : null;
				if (shader == null || !shader.isSupported)
				{
					if (!shaderWarningSent)
					{
						shaderWarningSent = true;
						Debug.LogError("[HayDomeRenderer] Could not find a supported 'Needle in a Haystack/Hay Dome Procedural' shader.", this);
					}
					return false;
				}
				runtimeMaterial = new Material(shader);
                Debug.Log("[NativeHayDraw] " + shader.name);
				runtimeMaterial.name = "Hay Dome Procedural (Runtime)";
				runtimeMaterial.enableInstancing = true;
				runtimeMaterial.hideFlags = HideFlags.HideAndDontSave;
			}
			if (propertyBlock == null)
			{
				propertyBlock = new MaterialPropertyBlock();
			}
			int cellCount = GetCellCount(activeLayout.cellGrid);
			if (cellRemainingBuffer == null || !cellRemainingBuffer.IsValid() || cellRemainingBuffer.count != cellCount)
			{
				cellRemainingBuffer?.Dispose();
				cellRemainingBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, cellCount, 4);
				if (currentCellRemaining == null || currentCellRemaining.Length != cellCount)
				{
					AllocateCellState(cellCount);
				}
				cellRemainingBuffer.SetData(currentCellRemaining);
			}
			if (cellVerticalOccupancyBuffer == null || !cellVerticalOccupancyBuffer.IsValid() || cellVerticalOccupancyBuffer.count != cellCount)
			{
				cellVerticalOccupancyBuffer?.Dispose();
				cellVerticalOccupancyBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, cellCount, 4);
				if (cellVerticalOccupancy == null || cellVerticalOccupancy.Length != cellCount)
				{
					AllocateVerticalOccupancyState(cellCount);
				}
				cellVerticalOccupancyBuffer.SetData(cellVerticalOccupancy);
			}
			int hiddenWordCount = GetHiddenWordCount(activeLayout.strandCount);
			if (hiddenStrandBuffer == null || !hiddenStrandBuffer.IsValid() || hiddenStrandBuffer.count != hiddenWordCount)
			{
				hiddenStrandBuffer?.Dispose();
				hiddenStrandBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, hiddenWordCount, 4);
				if (hiddenStrandWords == null || hiddenStrandWords.Length != hiddenWordCount)
				{
					AllocateHiddenStrandState(hiddenWordCount);
				}
				hiddenStrandBuffer.SetData(hiddenStrandWords);
			}
			if (resourcesDirty)
			{
				renderedStrandCount = CalculateRenderedStrandCount(activeLayout.strandCount);
			}
			resourcesDirty = false;
			EnsureStrandCache();
			return true;
		}

		private void EnsureStrandCache()
		{
			if (Application.isEditor || !Application.isPlaying || (!cacheStaticStrands && (!filterVisibleStrands || visibilityFilterFailed || !SystemInfo.supportsAsyncGPUReadback)) || strandCacheFailed || !SystemInfo.supportsComputeShaders || !(materialTemplate == null))
			{
				runtimeMaterial.DisableKeyword("_HAY_CACHED_STRANDS");
				cachedStrandBuffer?.Dispose();
				cachedStrandBuffer = null;
				return;
			}
			int num = ResolveExposedSamplesPerCell();
			EnsureRareSamples();
			rareSamples.Upload();
			if (cachedStrandBuffer != null && cachedStrandBuffer.IsValid() && cachedRareSampleRevision == rareSampleRevision && num == cachedStrandSamples && cachedStrandLayout.seed == activeLayout.seed && cachedStrandLayout.strandCount == activeLayout.strandCount && cachedStrandLayout.distributionVersion == activeLayout.distributionVersion && cachedStrandLayout.PileCount == activeLayout.PileCount && cachedStrandLayout.cellGrid == activeLayout.cellGrid && cachedStrandLayout.radius == activeLayout.radius && cachedStrandLayout.height == activeLayout.height)
			{
				return;
			}
			cachedStrandBuffer?.Dispose();
			cachedStrandBuffer = null;
			runtimeMaterial.DisableKeyword("_HAY_CACHED_STRANDS");
			try
			{
				if ((object)strandCacheCompute == null)
				{
					strandCacheCompute = Resources.Load<ComputeShader>("HayStrandCache");
				}
				if (strandCacheCompute == null || !strandCacheCompute.HasKernel("BuildStrands"))
				{
					throw new InvalidOperationException("HayStrandCache compute shader is unavailable.");
				}
				int num2 = checked(num * GetCellCount(activeLayout.cellGrid));
				cachedStrandBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, num2, 32);
				int kernelIndex = strandCacheCompute.FindKernel("BuildStrands");
				strandCacheCompute.SetInt("_HayCacheCount", num2);
				strandCacheCompute.SetInt("_HayCacheSamples", num);
				strandCacheCompute.SetInt("_HayLogicalStrandCount", activeLayout.strandCount);
				strandCacheCompute.SetInt("_HaySeed", activeLayout.seed);
				strandCacheCompute.SetInt("_HayDistributionVersion", activeLayout.distributionVersion);
				strandCacheCompute.SetVector("_HayCellGrid", new Vector4(activeLayout.cellGrid.x, activeLayout.cellGrid.y, 1f, GetCellCount(activeLayout.cellGrid)));
				strandCacheCompute.SetVector("_HayCenterRadius", new Vector4(0f, 0f, 0f, activeLayout.radius));
				strandCacheCompute.SetFloat("_HayHeight", activeLayout.height);
				strandCacheCompute.SetInt("_HayPileCount", activeLayout.PileCount);
				strandCacheCompute.SetBuffer(kernelIndex, HayCachedStrandsId, cachedStrandBuffer);
				strandCacheCompute.SetBuffer(kernelIndex, "_HayRareSampleOverrides", rareSamples.Buffer);
				strandCacheCompute.SetInt("_HayRareSampleStride", rareSamples.Stride);
				cachedRareSampleRevision = rareSampleRevision;
				strandCacheCompute.Dispatch(kernelIndex, 256, (num2 + 16383) / 16384, 1);
				cachedStrandSamples = num;
				cachedStrandLayout = activeLayout;
				runtimeMaterial.EnableKeyword("_HAY_CACHED_STRANDS");
			}
			catch (Exception ex)
			{
				cachedStrandBuffer?.Dispose();
				cachedStrandBuffer = null;
				strandCacheFailed = true;
				Debug.LogWarning("[HayDomeRenderer] Using procedural fallback: " + ex.Message, this);
			}
		}

		private void UpdateMaterialProperties(MaterialPropertyBlock target)
		{
			if (runtimeMaterial != null)
			{
				if (UsesLowDetailRendering)
				{
					runtimeMaterial.EnableKeyword("_HAY_LOW_DETAIL");
				}
				else
				{
					runtimeMaterial.DisableKeyword("_HAY_LOW_DETAIL");
				}
			}
			target.Clear();
			BindScorch(target);
			RefreshColumnSettling();
			BindColumnSettling(target);
			target.SetInt("_HayPileCount", activeLayout.PileCount);
			for (int i = 0; i < 8; i++)
			{
				multiPileOffsets[i] = ((activeLayout.HasMultiplePiles && i < activeLayout.PileCount) ? ((Vector4)(activeLayout.pileCenters[i] - activeLayout.center)) : Vector4.zero);
			}
			target.SetVectorArray("_HayPileOffsets", multiPileOffsets);
			if (cachedStrandBuffer != null)
			{
				target.SetBuffer(HayCachedStrandsId, cachedStrandBuffer);
			}
			target.SetVector(HayCenterRadiusId, new Vector4(activeLayout.center.x, activeLayout.center.y, activeLayout.center.z, activeLayout.radius));
			target.SetFloat(HayHeightId, activeLayout.height);
			target.SetInt(HaySeedId, activeLayout.seed);
			target.SetInt("_HayDistributionVersion", activeLayout.distributionVersion);
			target.SetVector(HayCellGridId, new Vector4(activeLayout.cellGrid.x, activeLayout.cellGrid.y, activeLayout.cellGrid.z, GetCellCount(activeLayout.cellGrid)));
			target.SetVector(HayStrandSizeId, new Vector4(minimumStrandLength, maximumStrandLength, strandWidth, 0f));
			target.SetFloat(HayTriangleModeId, useTriangularStrands ? 1f : 0f);
			target.SetVector("_HayQuadTipRange", Vector4.zero);
			target.SetInt(HayLogicalStrandCountId, activeLayout.strandCount);
			target.SetInt(HayRenderedStrandCountId, renderedStrandCount);
			target.SetColor(HayBaseColorId, baseColor);
			target.SetColor(HayTipColorId, tipColor);
			target.SetColor(HayDarkColorId, darkColor);
			target.SetVector(HayDensityStyleId, new Vector4(minimumScreenHalfWidthPixels, buriedStrandWidthMultiplier, buriedBrightness, 0f));
			target.SetFloat(HayInteriorComfortId, interiorComfort01);
			target.SetVector(HayRarityThresholdsId, ResolveRarityShaderThresholds(rarityTuning));
			target.SetColor(HayGoldColorId, goldRarityColor);
			target.SetColor(HayLapisColorId, lapisRarityColor);
			target.SetColor(HayDiamondColorId, diamondRarityColor);
			target.SetInt(HayNeedleLogicalIndexId, needleLogicalIndex);
			target.SetInt(HayGuaranteedGoldLogicalIndexId, guaranteedGoldLogicalIndex);
			target.SetInt(HayGuaranteedLapisLogicalIndexId, guaranteedLapisLogicalIndex);
			target.SetInt(HayGuaranteedDiamondLogicalIndexId, guaranteedDiamondLogicalIndex);
			target.SetBuffer(HayCellRemainingId, cellRemainingBuffer);
			target.SetBuffer(HayCellVerticalOccupancyId, cellVerticalOccupancyBuffer);
			target.SetBuffer(HayHiddenStrandsId, hiddenStrandBuffer);
			BindFiniteRarity(target);
			EnsureRareSamples();
			rareSamples.Upload();
			target.SetBuffer("_HayRareSampleOverrides", rareSamples.Buffer);
			target.SetInt("_HayRareSampleStride", rareSamples.Stride);
		}

		private void AllocateCellState(int count)
		{
			count = Mathf.Max(1, count);
			currentCellRemaining = new float[count];
			targetCellRemaining = new float[count];
			transitioningCells = new bool[count];
			activeCellTransitions.Clear();
			Array.Fill(currentCellRemaining, 1f);
			Array.Fill(targetCellRemaining, 1f);
			exteriorRemainingGuardNeeded = false;
			resourcesDirty = true;
			UploadCellState();
		}

		private void UploadCellState()
		{
			if (cellRemainingBuffer != null && cellRemainingBuffer.IsValid() && currentCellRemaining != null && cellRemainingBuffer.count == currentCellRemaining.Length)
			{
				cellRemainingBuffer.SetData(currentCellRemaining);
				cellRemainingUploadDirty = false;
			}
			else
			{
				cellRemainingUploadDirty = true;
			}
			MeshPileStateVersion++;
		}

		private void AllocateVerticalOccupancyState(int count)
		{
			cellVerticalOccupancy = new uint[Mathf.Max(1, count)];
			Array.Fill(cellVerticalOccupancy, 65535u);
			exteriorOccupancyGuardNeeded = false;
			resourcesDirty = true;
			UploadVerticalOccupancyState();
		}

		private void UploadVerticalOccupancyState()
		{
			if (cellVerticalOccupancyBuffer != null && cellVerticalOccupancyBuffer.IsValid() && cellVerticalOccupancy != null && cellVerticalOccupancyBuffer.count == cellVerticalOccupancy.Length)
			{
				cellVerticalOccupancyBuffer.SetData(OccupancyForGpu());
				verticalOccupancyUploadDirty = false;
			}
			else
			{
				verticalOccupancyUploadDirty = true;
			}
			MeshPileStateVersion++;
		}

		private void EnsureHiddenStrandState()
		{
			int hiddenWordCount = GetHiddenWordCount((activeLayout.strandCount > 0) ? Mathf.Clamp(activeLayout.strandCount, 1, AbsoluteMaximumStrandCount) : 3000000);
			if (hiddenStrandWords == null || hiddenStrandWords.Length != hiddenWordCount)
			{
				AllocateHiddenStrandState(hiddenWordCount);
			}
		}

		private void AllocateHiddenStrandState(int wordCount)
		{
			hiddenStrandWords = new uint[Mathf.Max(1, wordCount)];
			resourcesDirty = true;
			UploadHiddenStrandState();
		}

		private void UploadHiddenStrandState(bool changedWordsOnly = false)
		{
			if (hiddenStrandBuffer != null && hiddenStrandBuffer.IsValid() && hiddenStrandWords != null && hiddenStrandBuffer.count == hiddenStrandWords.Length)
			{
				if (changedWordsOnly && lastDirtyHiddenWord >= firstDirtyHiddenWord)
				{
					hiddenStrandBuffer.SetData(hiddenStrandWords, firstDirtyHiddenWord, firstDirtyHiddenWord, lastDirtyHiddenWord - firstDirtyHiddenWord + 1);
				}
				else
				{
					hiddenStrandBuffer.SetData(hiddenStrandWords);
				}
				hiddenStrandUploadDirty = false;
				firstDirtyHiddenWord = int.MaxValue;
				lastDirtyHiddenWord = -1;
			}
			else
			{
				hiddenStrandUploadDirty = true;
				if (!changedWordsOnly && hiddenStrandWords != null)
				{
					firstDirtyHiddenWord = 0;
					lastDirtyHiddenWord = hiddenStrandWords.Length - 1;
				}
			}
			MeshPileStateVersion++;
		}

		private void UpdateBounds()
		{
			HayDomeLayout valid = activeLayout.Validated();
			float num = Mathf.Max(maximumStrandLength, 0.5f);
			worldBounds = new Bounds(valid.center + Vector3.up * (valid.height * 0.5f), new Vector3(valid.radius * 2f + num * 2f, valid.height + num * 2f, valid.radius * 2f + num * 2f));
			if (valid.HasMultiplePiles)
			{
				worldBounds = valid.CombinedBounds();
				worldBounds.Expand(num * 2f);
			}
			if (shadowProxyObject != null)
			{
				EnsureShadowProxy(valid);
			}
			if (interiorDensityProxyObject != null)
			{
				EnsureInteriorDensityProxy(valid);
			}
		}

		private void EnsureShadowProxy(HayDomeLayout valid)
		{
			if (!Application.isPlaying && (!base.gameObject.scene.IsValid() || !base.gameObject.scene.isLoaded))
			{
				return;
			}
			if (shadowProxyObject == null)
			{
				shadowProxyObject = new GameObject("Hay Dome Shadow Proxy")
				{
					hideFlags = HideFlags.HideAndDontSave,
					layer = base.gameObject.layer
				};
				shadowProxyObject.transform.SetPositionAndRotation(valid.center, Quaternion.identity);
				MeshFilter meshFilter = shadowProxyObject.AddComponent<MeshFilter>();
				shadowProxyRenderer = shadowProxyObject.AddComponent<MeshRenderer>();
				shadowProxyRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
				shadowProxyRenderer.receiveShadows = false;
				shadowProxyRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
				shadowProxyRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
				shadowProxyRenderer.lightProbeUsage = LightProbeUsage.Off;
				shadowProxyRenderer.allowOcclusionWhenDynamic = true;
				Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
				if (shader != null)
				{
					shadowProxyMaterial = new Material(shader)
					{
						name = "Hay Dome Shadow Only (Runtime)",
						hideFlags = HideFlags.HideAndDontSave
					};
					if (shadowProxyMaterial.HasProperty("_Cull"))
					{
						shadowProxyMaterial.SetFloat("_Cull", 0f);
					}
					shadowProxyRenderer.sharedMaterial = shadowProxyMaterial;
				}
				meshFilter.sharedMesh = shadowProxyMesh;
			}
			shadowProxyObject.layer = base.gameObject.layer;
			shadowProxyObject.transform.SetPositionAndRotation(valid.center, Quaternion.identity);
			shadowProxyRenderer.enabled = base.isActiveAndEnabled;
			if (!(shadowProxyMesh != null) || !Mathf.Approximately(shadowProxyRadius, valid.radius) || !Mathf.Approximately(shadowProxyHeight, valid.height))
			{
				if (shadowProxyMesh != null)
				{
					DestroyRuntimeObject(shadowProxyMesh);
				}
				shadowProxyMesh = CreateShadowProxyMesh(valid.radius, valid.height);
				shadowContentVersion = uint.MaxValue;
				nextShadowContentUpdate = 0f;
				shadowMeshExcavated = false;
				shadowProxyRadius = valid.radius;
				shadowProxyHeight = valid.height;
				shadowProxyObject.GetComponent<MeshFilter>().sharedMesh = shadowProxyMesh;
			}
		}

		private static Mesh CreateShadowProxyMesh(float radius, float height)
		{
			Vector3[] array = new Vector3[168 + 2];
			int num = 168;
			int num2 = 168 + 1;
			for (int i = 0; i < 7; i++)
			{
				float f = (float)i / 7f * MathF.PI * 0.5f;
				float num3 = radius * Mathf.Cos(f);
				float y = height * Mathf.Sin(f);
				for (int j = 0; j < 24; j++)
				{
					float f2 = (float)j / 24f * MathF.PI * 2f;
					array[i * 24 + j] = new Vector3(Mathf.Cos(f2) * num3, y, Mathf.Sin(f2) * num3);
				}
			}
			array[num] = Vector3.up * height;
			array[num2] = Vector3.zero;
			int[] array2 = new int[864 + 144];
			int num4 = 0;
			for (int k = 0; k < 6; k++)
			{
				int num5 = k + 1;
				for (int l = 0; l < 24; l++)
				{
					int num6 = (l + 1) % 24;
					int num7 = k * 24 + l;
					int num8 = k * 24 + num6;
					int num9 = num5 * 24 + l;
					int num10 = num5 * 24 + num6;
					array2[num4++] = num7;
					array2[num4++] = num9;
					array2[num4++] = num10;
					array2[num4++] = num7;
					array2[num4++] = num10;
					array2[num4++] = num8;
				}
			}
			int num11 = 144;
			for (int m = 0; m < 24; m++)
			{
				int num12 = (m + 1) % 24;
				array2[num4++] = num11 + m;
				array2[num4++] = num;
				array2[num4++] = num11 + num12;
				array2[num4++] = num2;
				array2[num4++] = num12;
				array2[num4++] = m;
			}
			Mesh mesh = new Mesh();
			mesh.name = "Runtime Hay Dome Shadow Proxy";
			mesh.hideFlags = HideFlags.HideAndDontSave;
			mesh.vertices = array;
			mesh.triangles = array2;
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}

		private void EnsureInteriorDensityProxy(HayDomeLayout valid)
		{
			if (!Application.isPlaying && (!base.gameObject.scene.IsValid() || !base.gameObject.scene.isLoaded))
			{
				return;
			}
			if (interiorDensityProxyObject == null)
			{
				interiorDensityProxyObject = new GameObject("Hay Dome Interior Density Proxy")
				{
					hideFlags = HideFlags.HideAndDontSave,
					layer = base.gameObject.layer
				};
				interiorDensityProxyObject.transform.SetPositionAndRotation(valid.center, Quaternion.identity);
				MeshFilter meshFilter = interiorDensityProxyObject.AddComponent<MeshFilter>();
				interiorDensityProxyRenderer = interiorDensityProxyObject.AddComponent<MeshRenderer>();
				interiorDensityProxyRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
				interiorDensityProxyRenderer.receiveShadows = false;
				interiorDensityProxyRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
				interiorDensityProxyRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
				interiorDensityProxyRenderer.lightProbeUsage = LightProbeUsage.Off;
				interiorDensityProxyRenderer.allowOcclusionWhenDynamic = true;
				Shader shader = Shader.Find("Needle in a Haystack/Hay Dome Interior Density");
				if (shader != null)
				{
					interiorDensityProxyMaterial = new Material(shader)
					{
						name = "Hay Dome Interior Density (Runtime)",
						hideFlags = HideFlags.HideAndDontSave
					};
					interiorDensityProxyRenderer.sharedMaterial = interiorDensityProxyMaterial;
				}
				meshFilter.sharedMesh = interiorDensityProxyMesh;
			}
			interiorDensityProxyObject.layer = base.gameObject.layer;
			interiorDensityProxyObject.transform.SetPositionAndRotation(valid.center, Quaternion.identity);
			interiorDensityProxyRenderer.enabled = base.isActiveAndEnabled && !activeLayout.HasMultiplePiles && interiorDensityProxyMaterial != null;
			if (!(interiorDensityProxyMesh != null) || !Mathf.Approximately(interiorDensityProxyRadius, valid.radius) || !Mathf.Approximately(interiorDensityProxyHeight, valid.height))
			{
				if (interiorDensityProxyMesh != null)
				{
					DestroyRuntimeObject(interiorDensityProxyMesh);
				}
				interiorDensityProxyMesh = CreateInteriorDensityProxyMesh(valid.radius, valid.height);
				interiorDensityProxyRadius = valid.radius;
				interiorDensityProxyHeight = valid.height;
				interiorDensityProxyObject.GetComponent<MeshFilter>().sharedMesh = interiorDensityProxyMesh;
			}
		}

		private static Mesh CreateInteriorDensityProxyMesh(float radius, float height)
		{
			radius = Mathf.Max(0.01f, radius * 0.988f);
			height = Mathf.Max(0.01f, height * 0.988f);
			Vector3[] array = new Vector3[1152 + 1];
			int num = 1152;
			for (int i = 0; i < 18; i++)
			{
				float f = (float)i / 18f * MathF.PI * 0.5f;
				float num2 = radius * Mathf.Cos(f);
				float y = height * Mathf.Sin(f);
				for (int j = 0; j < 64; j++)
				{
					float f2 = (float)j / 64f * MathF.PI * 2f;
					array[i * 64 + j] = new Vector3(Mathf.Cos(f2) * num2, y, Mathf.Sin(f2) * num2);
				}
			}
			array[num] = Vector3.up * height;
			int[] array2 = new int[6528 + 192];
			int num3 = 0;
			for (int k = 0; k < 17; k++)
			{
				int num4 = k + 1;
				for (int l = 0; l < 64; l++)
				{
					int num5 = (l + 1) % 64;
					int num6 = k * 64 + l;
					int num7 = k * 64 + num5;
					int num8 = num4 * 64 + l;
					int num9 = num4 * 64 + num5;
					array2[num3++] = num6;
					array2[num3++] = num8;
					array2[num3++] = num9;
					array2[num3++] = num6;
					array2[num3++] = num9;
					array2[num3++] = num7;
				}
			}
			int num10 = 1088;
			for (int m = 0; m < 64; m++)
			{
				int num11 = (m + 1) % 64;
				array2[num3++] = num10 + m;
				array2[num3++] = num;
				array2[num3++] = num10 + num11;
			}
			Mesh mesh = new Mesh();
			mesh.name = "Runtime Hay Dome Interior Density Proxy";
			mesh.hideFlags = HideFlags.HideAndDontSave;
			mesh.vertices = array;
			mesh.triangles = array2;
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}

		private void ReleaseShadowProxy()
		{
			if (shadowProxyObject != null)
			{
				DestroyRuntimeObject(shadowProxyObject);
			}
			if (shadowProxyMesh != null)
			{
				DestroyRuntimeObject(shadowProxyMesh);
			}
			if (shadowProxyMaterial != null)
			{
				DestroyRuntimeObject(shadowProxyMaterial);
			}
			shadowProxyObject = null;
			shadowProxyRenderer = null;
			shadowProxyMesh = null;
			shadowProxyMaterial = null;
			shadowProxyRadius = -1f;
			shadowProxyHeight = -1f;
		}

		private void ReleaseInteriorDensityProxy()
		{
			if (interiorDensityProxyObject != null)
			{
				DestroyRuntimeObject(interiorDensityProxyObject);
			}
			if (interiorDensityProxyMesh != null)
			{
				DestroyRuntimeObject(interiorDensityProxyMesh);
			}
			if (interiorDensityProxyMaterial != null)
			{
				DestroyRuntimeObject(interiorDensityProxyMaterial);
			}
			interiorDensityProxyObject = null;
			interiorDensityProxyRenderer = null;
			interiorDensityProxyMesh = null;
			interiorDensityProxyMaterial = null;
			interiorDensityProxyRadius = -1f;
			interiorDensityProxyHeight = -1f;
		}

		private static void DestroyRuntimeObject(UnityEngine.Object value)
		{
			if (!(value == null))
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(value);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(value);
				}
			}
		}

		private int GetHardwareStrandLimit()
		{
			if (!SupportsProceduralRendering())
			{
				if (!RoyaleSession.IsDedicatedServer)
				{
					return 0;
				}
				return 5000000;
			}
			int graphicsMemorySize = SystemInfo.graphicsMemorySize;
			if (graphicsMemorySize <= 0)
			{
				return 1000000;
			}
			if (graphicsMemorySize < 2048)
			{
				return 750000;
			}
			if (graphicsMemorySize < 4096)
			{
				return 2000000;
			}
			return 5000000;
		}

        private int CalculateRenderedStrandCount(int logicalCount)
	{
		int num = Mathf.Min(Mathf.Max(0, logicalCount), Mathf.RoundToInt((float)GetHardwareStrandLimit() * sourceSurfaceMultiplier));
		if (sourceBudget > 0)
		{
			num = Mathf.Min(num, sourceBudget);
		}
		if (num > 0)
		{
			return Mathf.Clamp(Mathf.RoundToInt((float)num * renderDensity), 1, num);
		}
		return 0;
	}

		private static bool SupportsProceduralRendering()
		{
			if (SystemInfo.supportsInstancing && SystemInfo.graphicsShaderLevel >= 45)
			{
				return SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
			}
			return false;
		}

		private static int GetCellCount(Vector3Int grid)
		{
			return (int)Math.Min((long)Mathf.Max(1, grid.x) * (long)Mathf.Max(1, grid.y) * Mathf.Max(1, grid.z), 262144L);
		}

		private static int GetHiddenWordCount(int logicalStrandCount)
		{
			// Visibility uses one bit per logical strand, including indices above 50 million.
			int count = Mathf.Clamp(logicalStrandCount, 1, AbsoluteMaximumStrandCount);
			return (count + 31) / 32;
		}

		private void ReleaseGpuResources()
		{
			scorchBuffer?.Dispose();
			scorchBuffer = null;
			finiteRarityBuffer?.Dispose();
			finiteRarityBuffer = null;
			rareSamples.Dispose();
			visibilityFilter?.Dispose();
			visibilityFilter = null;
			visibilityFilterFailed = false;
			cachedStrandBuffer?.Dispose();
			cachedStrandBuffer = null;
			strandCacheFailed = false;
			strandIndexBuffer?.Dispose();
			strandIndexBuffer = null;
			cellRemainingBuffer?.Dispose();
			cellRemainingBuffer = null;
			cellVerticalOccupancyBuffer?.Dispose();
			cellVerticalOccupancyBuffer = null;
			hiddenStrandBuffer?.Dispose();
			hiddenStrandBuffer = null;
			if (runtimeMaterial != null)
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(runtimeMaterial);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(runtimeMaterial);
				}
				runtimeMaterial = null;
			}
			propertyBlock = null;
			resourcesDirty = true;
		}
	}
}
