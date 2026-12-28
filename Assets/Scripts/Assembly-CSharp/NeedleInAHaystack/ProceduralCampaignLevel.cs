using System;
using System.Collections.Generic;
using System.Diagnostics;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-20000)]
	[DisallowMultipleComponent]
	public sealed class ProceduralCampaignLevel : MonoBehaviour
	{
		private struct PathHeap
		{
			private int[] nodes;

			private float[] scores;

			private int count;

			public PathHeap(int capacity)
			{
				nodes = new int[capacity * 2];
				scores = new float[capacity * 2];
				count = 0;
			}

			public void Push(int node, float score)
			{
				if (count == nodes.Length)
				{
					Array.Resize(ref nodes, count * 2);
					Array.Resize(ref scores, count * 2);
				}
				nodes[count] = node;
				scores[count] = score;
				int num = count++;
				while (num > 0)
				{
					int num2 = num - 1 >> 1;
					if (Beats(num, num2))
					{
						Swap(num, num2);
						num = num2;
						continue;
					}
					break;
				}
			}

			public bool TryPop(out int node)
			{
				if (count == 0)
				{
					node = -1;
					return false;
				}
				node = nodes[0];
				count--;
				nodes[0] = nodes[count];
				scores[0] = scores[count];
				int num = 0;
				while (true)
				{
					int num2 = num * 2 + 1;
					if (num2 >= count)
					{
						break;
					}
					int num3 = num2 + 1;
					int num4 = ((num3 < count && Beats(num3, num2)) ? num3 : num2);
					if (!Beats(num4, num))
					{
						break;
					}
					Swap(num4, num);
					num = num4;
				}
				return true;
			}

			private bool Beats(int a, int b)
			{
				if (scores[a] != scores[b])
				{
					return scores[a] < scores[b];
				}
				return nodes[a] < nodes[b];
			}

			private void Swap(int a, int b)
			{
				ref int reference = ref nodes[a];
				ref int reference2 = ref nodes[b];
				int num = nodes[b];
				int num2 = nodes[a];
				reference = num;
				reference2 = num2;
				ref float reference3 = ref scores[a];
				ref float reference4 = ref scores[b];
				float num3 = scores[b];
				float num4 = scores[a];
				reference3 = num3;
				reference4 = num4;
			}
		}

		public const string BakedAuthoringRootName = "Baked Procedural World (Generated)";

		public const string ManualAuthoringRootName = "Manual Level Props (Preserved)";

		public const float FootprintSize = 224f;

		public const float TerrainBaseY = -8f;

		public const float TerrainVerticalSize = 32f;

		public const float TowerClearingRadius = 14f;

		public const float VanClearingRadius = 37f;

		public const float TowerShelfHeight = 2.4f;

		private const int HeightmapResolution = 513;

		private const int AlphamapResolution = 512;

		[Header("Level Authoring")]
		[Tooltip("Authored Scene preserves the terrain, van, tower, scenery and prop positions saved in this Unity scene.")]
		[SerializeField]
		private CampaignLevelLayoutMode layoutMode;

		[Tooltip("Weather, ambience and biome-aware gameplay use this identity without regenerating the scene.")]
		[SerializeField]
		private ProceduralBiomeId authoredBiome;

		[Tooltip("Use the campaign's level order for biome identity: Meadow, Birch, Desert, Pine, Lakeside, Arctic, Storm, Alpine.")]
		[SerializeField]
		private bool useCampaignOrderBiome = true;

		[Tooltip("Preferred direction for dynamic wind in an authored scene. It does not force wind to occur.")]
		[SerializeField]
		private Vector2 authoredWindDirection = Vector2.right;

		[SerializeField]
		[Range(0f, 7f)]
		private int levelIndex;

		[Tooltip("Menu scenes (the lobby) generate from this fixed seed instead of campaign state.")]
		[SerializeField]
		private bool useFixedLocalSeed;

		[SerializeField]
		private int fixedLocalSeed;

		[SerializeField]
		private Terrain terrain;

		[SerializeField]
		private TerrainCollider terrainCollider;

		[SerializeField]
		private Transform[] authoredNatureRoots = Array.Empty<Transform>();

		[SerializeField]
		private Transform towerSiteRoot;

		[SerializeField]
		private Vector3 authoredTowerSitePosition;

		[SerializeField]
		private Transform vanRoot;

		[SerializeField]
		private Vector3 authoredVanPosition;

		[Tooltip("Edit this shared asset to control every generation setting and exact biome asset list.")]
		[SerializeField]
		private ProceduralCampaignSettings generationSettings;

		[SerializeField]
		private AudioSource ambientSource;

		private AudioSource backgroundMusic;

		[SerializeField]
		private OutdoorWindField windField;

		private const float ClearWeatherAmbienceVolume = 0.33264002f;

		private const float StormAmbienceFloor = 0.02f;

		private const float RainAmbienceVolume = 0.18f;

		private const float HurricaneAmbienceVolume = 0.12f;

		private const float VanInteriorAmbienceMultiplier = 0.22f;

		private const float VanInteriorAmbienceTransitionSeconds = 0.55f;

		private const float AmbienceFadeOutSeconds = 1.15f;

		private const float AmbienceFadeInSeconds = 2.35f;

		private AudioSource rainAmbientSource;

		private AudioSource hurricaneAmbientSource;

		private Transform ambienceListener;

		private float nextAmbienceListenerRefreshAt;

		private float vanInteriorAmbienceMix = 1f;

		private bool hasSampledVanInteriorAmbience;

		private const string NightAmbienceResourcePath = "Audio/Ambience/NightAmbienceLoop";

		private const float NightAmbienceGain = 1f;

		private const float NightAmbienceBlendSeconds = 4f;

		private AudioSource nightAmbientSource;

		private float ambienceNightMix;

		private TerrainData runtimeTerrainData;

		[Tooltip("Sand texture appended to every runtime terrain as its LAST layer; sandbag pours paint their mounds into it regardless of biome.")]
		[SerializeField]
		private TerrainLayer sandPourLayer;

		private TerrainLayer[] runtimeTerrainLayers = Array.Empty<TerrainLayer>();

		private int sandPourLayerIndex = -1;

		private int paintedRockLayerIndex = -1;

		private int dryGrassLayerIndex = -1;

		private Vector3 antNestSpot;

		private bool hasAntNestSpot;

		private GameObject runtimeNatureRoot;

		private GameObject runtimeGrassRoot;

		private TerrainData authoredTerrainTemplate;

		private GameObject horizonMountainsRoot;

		private int appliedRunSeed;

		private bool hasGeneratedLevel;

		private CampaignSessionDirector subscribedDirector;

		private float nextDirectorPollTime;

		private readonly DomeTerrainFootprint domeFootprint = new DomeTerrainFootprint();

		private Vector2 dropZoneMarkCenter;

		private bool hasDropZoneMark;

		private static uint siteTargetCacheSeed = uint.MaxValue;

		private static Vector2 siteTargetCacheTower;

		private static Vector2 siteTargetCacheVan;

		private static float siteTargetCacheTowerHeight;

		private static float siteTargetCacheVanHeight;

		private const float TowerRingRadius = 11.5f;

		private const int PathGridSize = 64;

		private const float PathGridCell = 3.5f;

		private const float NatureSandClearance = 3.4f;

		private const float GrassSandClearance = 1.7f;

		private const float CampfireNatureClearance = 7.5f;

		private const float VanTowerCorridorHalfWidth = 7f;

		private const float ShedNatureClearance = 10f;

		private const float ShedGrassClearance = 5.5f;

		private bool hasCampfireClearing;

		private Vector2 campfireClearingCenter;

		private readonly List<Vector2> shedClearings = new List<Vector2>();

		private GameObject worldEdgeRoot;

		public static float NightDebugOverride = -1f;

		internal static readonly Color NightFogColor = new Color(0.13f, 0.21f, 0.33f);

		internal static readonly Color NightAmbientSky = new Color(0.32f, 0.4f, 0.6f);

		internal static readonly Color NightAmbientHorizon = new Color(0.3f, 0.36f, 0.52f);

		internal const float NightAmbientMultiplier = 0.6f;

		internal const float CloudFadeNight = 0.12f;

		internal const float CloudFadeSeconds = 8f;

		public ProceduralLevelRecipe ActiveRecipe { get; private set; }

		public ProceduralBiomeProfile ActiveBiome { get; private set; }

		public float NatureDrawDistance
		{
			get
			{
				if (!(generationSettings != null))
				{
					return 175f;
				}
				return generationSettings.NatureDrawDistance;
			}
		}

		public float GrassDrawDistance
		{
			get
			{
				if (!(generationSettings != null))
				{
					return 125f;
				}
				return generationSettings.GrassDrawDistance;
			}
		}

		public int ZeroBasedLevelIndex => levelIndex;

		public CampaignLevelLayoutMode LayoutMode => layoutMode;

		public bool UsesAuthoredSceneLayout => layoutMode == CampaignLevelLayoutMode.AuthoredScene;

		public ProceduralBiomeId AuthoredBiome
		{
			get
			{
				if (!useCampaignOrderBiome)
				{
					return authoredBiome;
				}
				return (ProceduralBiomeId)Mathf.Clamp(levelIndex, 0, 7);
			}
		}

		public static float CurrentNightAmount { get; internal set; }

		internal Transform WorldEdgeRoot
		{
			get
			{
				if (worldEdgeRoot != null)
				{
					return worldEdgeRoot.transform;
				}
				Transform transform = base.transform.Find("World Edge");
				if (transform != null)
				{
					return transform;
				}
				return base.transform.Find("Baked Procedural World (Generated)/World Edge");
			}
		}

		internal bool OwnsRuntimeTerrainData(TerrainData data)
		{
			if (data != null)
			{
				return data == runtimeTerrainData;
			}
			return false;
		}

		public static ProceduralCampaignLevel FindForScene(Component context)
		{
			if (context == null || !context.gameObject.scene.IsValid())
			{
				return null;
			}
			int num = context.gameObject.scene.handle;
			ProceduralCampaignLevel[] array = UnityEngine.Object.FindObjectsByType<ProceduralCampaignLevel>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			foreach (ProceduralCampaignLevel proceduralCampaignLevel in array)
			{
				if (proceduralCampaignLevel != null && proceduralCampaignLevel.gameObject.scene.handle == num)
				{
					return proceduralCampaignLevel;
				}
			}
			return null;
		}

		public bool TrySampleTerrainSurface(Vector3 worldPosition, out float surfaceY)
		{
			surfaceY = 0f;
			if (terrain == null || terrain.terrainData == null)
			{
				return false;
			}
			surfaceY = terrain.SampleHeight(worldPosition) + terrain.transform.position.y;
			return float.IsFinite(surfaceY);
		}

		private void Awake()
		{
			ApplySelectedLayout();
			TrySubscribeToDirector();
		}

		private void OnEnable()
		{
			TrySubscribeToDirector();
		}

		private void OnDisable()
		{
			UnsubscribeFromDirector();
			if (backgroundMusic != null)
			{
				backgroundMusic.Stop();
			}
		}

		private void Update()
		{
			if (Application.isPlaying && global::RecoveryArt.Ready && gameObject.scene.name != "NeedleInAHaystack")
			{
				if (backgroundMusic == null)
				{
					var musicObject = new GameObject("Farm background music");
					musicObject.transform.SetParent(transform, false);
					backgroundMusic = musicObject.AddComponent<AudioSource>();
					backgroundMusic.playOnAwake = false;
					backgroundMusic.loop = true;
					backgroundMusic.ignoreListenerPause = true;
					backgroundMusic.clip = global::RecoveryAudio.MenuTrack();
				}

				backgroundMusic.volume = MusicVolumePlayback.ResolveSourceVolume(0.55f);
				if (backgroundMusic.clip != null)
				{
					StartLoopOnce(backgroundMusic);
				}
			}
			TickAmbientWeatherCrossfade();
			if (Application.isPlaying && HaystackDirector.TryFindActiveForScene(base.gameObject.scene, out var director))
			{
				domeFootprint.Tick(terrain, runtimeTerrainData, director.DomeCenterWorld, director.DomeRadius);
			}
			if (!useFixedLocalSeed && !(subscribedDirector != null) && !(Time.unscaledTime < nextDirectorPollTime))
			{
				nextDirectorPollTime = Time.unscaledTime + 1f;
				TrySubscribeToDirector();
			}
		}

		private void OnDestroy()
		{
			domeFootprint.Dispose();
			UnsubscribeFromDirector();
			if (runtimeTerrainData != null)
			{
				DestroyRuntimeObject(runtimeTerrainData);
			}
			for (int i = 0; i < runtimeTerrainLayers.Length; i++)
			{
				if (runtimeTerrainLayers[i] != null)
				{
					DestroyRuntimeObject(runtimeTerrainLayers[i]);
				}
			}
		}

		private void TrySubscribeToDirector()
		{
			if (!useFixedLocalSeed && !(subscribedDirector != null))
			{
				CampaignSessionDirector instance = CampaignSessionDirector.Instance;
				if (!(instance == null))
				{
					subscribedDirector = instance;
					subscribedDirector.Changed += HandleDirectorChanged;
					HandleDirectorChanged();
				}
			}
		}

		private void UnsubscribeFromDirector()
		{
			if (!(subscribedDirector == null))
			{
				subscribedDirector.Changed -= HandleDirectorChanged;
				subscribedDirector = null;
			}
		}

		private void HandleDirectorChanged()
		{
			if (!useFixedLocalSeed && hasGeneratedLevel && ResolveRunSeed() != appliedRunSeed)
			{
				TearDownGeneratedLevel();
				ApplySelectedLayout();
			}
		}

		private void TearDownGeneratedLevel()
		{
			domeFootprint.Dispose();
			hasGeneratedLevel = false;
			DestroyGeneratedRoot(ref runtimeNatureRoot);
			DestroyGeneratedRoot(ref runtimeGrassRoot);
			DestroyGeneratedRoot(ref worldEdgeRoot);
			DestroyGeneratedRoot(ref horizonMountainsRoot);
			if (runtimeTerrainData != null)
			{
				DestroyRuntimeObject(runtimeTerrainData);
				runtimeTerrainData = null;
			}
			for (int i = 0; i < runtimeTerrainLayers.Length; i++)
			{
				if (runtimeTerrainLayers[i] != null)
				{
					DestroyRuntimeObject(runtimeTerrainLayers[i]);
				}
			}
			runtimeTerrainLayers = Array.Empty<TerrainLayer>();
			sandPourLayerIndex = -1;
			paintedRockLayerIndex = -1;
			dryGrassLayerIndex = -1;
			hasDropZoneMark = false;
		}

		private static void DestroyGeneratedRoot(ref GameObject root)
		{
			if (root == null)
			{
				return;
			}
			root.transform.SetParent(null, worldPositionStays: false);
			root.SetActive(value: false);
			MeshFilter[] componentsInChildren = root.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				if (componentsInChildren[i].sharedMesh != null)
				{
					DestroyRuntimeObject(componentsInChildren[i].sharedMesh);
				}
			}
			MeshRenderer[] componentsInChildren2 = root.GetComponentsInChildren<MeshRenderer>(includeInactive: true);
			for (int j = 0; j < componentsInChildren2.Length; j++)
			{
				if (componentsInChildren2[j].sharedMaterial != null)
				{
					DestroyRuntimeObject(componentsInChildren2[j].sharedMaterial);
				}
			}
			DestroyRuntimeObject(root);
			root = null;
		}

		private static void DestroyRuntimeObject(UnityEngine.Object target)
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

		public void Configure(int configuredLevelIndex, Terrain configuredTerrain, TerrainCollider configuredTerrainCollider, Transform[] configuredAuthoredNatureRoots, Transform configuredTowerSiteRoot, Vector3 configuredAuthoredTowerSitePosition, Transform configuredVanRoot, Vector3 configuredAuthoredVanPosition, ProceduralCampaignSettings configuredGenerationSettings, AudioSource configuredAmbientSource, OutdoorWindField configuredWindField)
		{
			levelIndex = Mathf.Clamp(configuredLevelIndex, 0, 7);
			terrain = configuredTerrain;
			authoredTerrainTemplate = null;
			terrainCollider = configuredTerrainCollider;
			authoredNatureRoots = configuredAuthoredNatureRoots ?? Array.Empty<Transform>();
			towerSiteRoot = configuredTowerSiteRoot;
			authoredTowerSitePosition = configuredAuthoredTowerSitePosition;
			vanRoot = configuredVanRoot;
			authoredVanPosition = configuredAuthoredVanPosition;
			generationSettings = configuredGenerationSettings;
			ambientSource = configuredAmbientSource;
			windField = configuredWindField;
		}

		public static ProceduralLevelRecipe GenerateRecipe(int runSeed, int zeroBasedLevelIndex)
		{
			return GenerateRecipe(runSeed, zeroBasedLevelIndex, null);
		}

		public static ProceduralLevelRecipe GenerateRecipe(int runSeed, int zeroBasedLevelIndex, ProceduralCampaignSettings settings)
		{
			int num = Mathf.Clamp(zeroBasedLevelIndex, 0, 7);
			uint state = Mix((uint)(runSeed ^ ((num + 1) * -1640531527) ^ -1556008596));
			uint roll = NextUInt(ref state);
			ProceduralBiomeId biome = ((settings != null) ? settings.SelectBiome(num, roll) : SelectBiome(num, roll));
			float f = Next01(ref state) * MathF.PI * 2f;
			float num2 = Mathf.Sqrt(Next01(ref state)) * ((settings != null) ? settings.TowerPositionRadius : 20f);
			Vector2 vector = new Vector2(Mathf.Cos(f), Mathf.Sin(f)) * num2;
			float num3 = 112f - ((settings != null) ? settings.VanTerrainFlattenRadius : 37f) - 1f;
			float num4 = ((settings != null) ? settings.VanDistanceMin : 22f);
			float num5 = ((settings != null) ? settings.VanDistanceMax : 40f);
			Vector2 vanPosition = Vector2.zero;
			bool flag = false;
			for (int i = 0; i < 16; i++)
			{
				Vector2 vector2 = new Vector2(Mathf.Lerp(0f - num3, num3, Next01(ref state)), Mathf.Lerp(0f - num3, num3, Next01(ref state)));
				float num6 = Vector2.Distance(vector2, vector);
				if (!(num6 < num4) && !(num6 > num5))
				{
					vanPosition = vector2;
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				float f2 = Next01(ref state) * MathF.PI * 2f;
				float num7 = Mathf.Clamp(Mathf.Lerp(num4, num5, Next01(ref state)), num4, num3 * 1.4f);
				vanPosition = vector + new Vector2(Mathf.Cos(f2), Mathf.Sin(f2)) * num7;
				vanPosition.x = Mathf.Clamp(vanPosition.x, 0f - num3, num3);
				vanPosition.y = Mathf.Clamp(vanPosition.y, 0f - num3, num3);
			}
			float vanYaw = Next01(ref state) * 360f;
			float num8 = ((num <= 2) ? 0f : (num switch
			{
				3 => 0.08f, 
				4 => 0.18f, 
				5 => 0.3f, 
				6 => 0.45f, 
				_ => 0.6f, 
			}));
			float num9 = num8;
			bool flag2 = Next01(ref state) < num9;
			float f3 = Next01(ref state) * MathF.PI * 2f;
			Vector2 windDirection = new Vector2(Mathf.Cos(f3), Mathf.Sin(f3));
			float windAcceleration = (flag2 ? Mathf.Lerp(0.55f, 1.45f, (float)num / 7f) : 0f);
			return new ProceduralLevelRecipe(state, biome, vector, vanPosition, vanYaw, flag2, windDirection, windAcceleration);
		}

		public ProceduralBiomeId PredictBiomeForRunSeed(int candidateRunSeed)
		{
			if (UsesAuthoredSceneLayout)
			{
				return AuthoredBiome;
			}
			return GenerateRecipe(candidateRunSeed, levelIndex, generationSettings).Biome;
		}

		private void ApplySelectedLayout()
		{
			if (UsesAuthoredSceneLayout)
			{
				ApplyAuthoredSceneLayout();
			}
			else
			{
				ApplyProceduralRecipe();
			}
		}

		private void ApplyAuthoredSceneLayout()
		{
			if (terrain == null || vanRoot == null)
			{
				UnityEngine.Debug.LogError("[CampaignLevel] Authored Scene mode needs terrain and van references.", this);
				return;
			}
			if (terrainCollider == null)
			{
				terrainCollider = terrain.GetComponent<TerrainCollider>();
			}
			if (terrainCollider == null || terrain.terrainData == null)
			{
				UnityEngine.Debug.LogError("[CampaignLevel] Authored Scene mode needs a TerrainCollider using the level terrain.", this);
				return;
			}
			int runSeed = ResolveRunSeed();
			ProceduralLevelRecipe proceduralLevelRecipe = GenerateRecipe(runSeed, levelIndex, generationSettings);
			Vector2 windDirection = ((authoredWindDirection.sqrMagnitude > 0.0001f) ? authoredWindDirection.normalized : Vector2.right);
			Vector3 vector = ((towerSiteRoot != null) ? towerSiteRoot.position : authoredTowerSitePosition);
			Vector3 position = vanRoot.position;
			ActiveRecipe = new ProceduralLevelRecipe(proceduralLevelRecipe.ContentSeed, AuthoredBiome, new Vector2(vector.x, vector.z), new Vector2(position.x, position.z), vanRoot.eulerAngles.y, hasWind: false, windDirection, 0f);
			ActiveBiome = ResolveBiome(AuthoredBiome);
			appliedRunSeed = runSeed;
			hasGeneratedLevel = true;
			hasAntNestSpot = false;
			hasDropZoneMark = false;
			BuildAuthoredRuntimeTerrainCopy();
			ConfigureAuthoredFoliageDrawDistances();
			ApplyAmbience();
			ApplyCalmWindGlobals();
			ConfigureFarmSky();
			ConfigureAuthoredWorldEdgePresentation();
			DistantFarmScenery.Add(terrain);
			if (windField != null)
			{
				windField.ConfigureRuntime(enabled: false, new Vector3(windDirection.x, 0f, windDirection.y), 0f, new Vector3(224f, 48f, 224f));
			}
			UnityEngine.Debug.Log("[CampaignLevel] " + base.gameObject.scene.name + " loaded as an authored scene. Saved terrain, scenery and gameplay transforms were preserved.", this);
		}

		private void BuildAuthoredRuntimeTerrainCopy()
		{
			if (authoredTerrainTemplate == null)
			{
				authoredTerrainTemplate = terrain.terrainData;
			}
			TerrainData terrainData = authoredTerrainTemplate;
			if (terrainData == null)
			{
				return;
			}
			if (runtimeTerrainData != null)
			{
				DestroyRuntimeObject(runtimeTerrainData);
			}
			for (int i = 0; i < runtimeTerrainLayers.Length; i++)
			{
				if (runtimeTerrainLayers[i] != null)
				{
					DestroyRuntimeObject(runtimeTerrainLayers[i]);
				}
			}
			runtimeTerrainLayers = Array.Empty<TerrainLayer>();
			runtimeTerrainData = UnityEngine.Object.Instantiate(terrainData);
			runtimeTerrainData.name = "Runtime_Authored_" + base.gameObject.scene.name;
			TerrainLayer[] array = runtimeTerrainData.terrainLayers ?? Array.Empty<TerrainLayer>();
			sandPourLayerIndex = FindEquivalentTerrainLayer(array, sandPourLayer);
			if (sandPourLayer != null && sandPourLayerIndex < 0)
			{
				int alphamapWidth = runtimeTerrainData.alphamapWidth;
				int alphamapHeight = runtimeTerrainData.alphamapHeight;
				// The replacement winter path regenerates all layer weights. Avoid holding both
				// the original and expanded full-resolution maps through the scene transition.
				bool repaint = Application.isPlaying && RecoveryLandscape.RepaintsWinterGround(terrain);
				float[,,] array2 = array.Length != 0 && !repaint
					? runtimeTerrainData.GetAlphamaps(0, 0, alphamapWidth, alphamapHeight) : null;
				TerrainLayer[] array3 = new TerrainLayer[array.Length + 1];
				Array.Copy(array, array3, array.Length);
				TerrainLayer terrainLayer = UnityEngine.Object.Instantiate(sandPourLayer);
				terrainLayer.name = sandPourLayer.name + " (Runtime Poured Sand)";
				sandPourLayerIndex = array.Length;
				array3[sandPourLayerIndex] = terrainLayer;
				runtimeTerrainLayers = new TerrainLayer[1] { terrainLayer };
				runtimeTerrainData.terrainLayers = array3;
				if (array2 != null)
				{
					float[,,] map = AppendZeroWeightTerrainLayer(array2);
					runtimeTerrainData.SetAlphamaps(0, 0, map);
				}
			}
			paintedRockLayerIndex = -1;
			dryGrassLayerIndex = -1;
			terrain.terrainData = runtimeTerrainData;
			terrainCollider.terrainData = runtimeTerrainData;
			if (RecoveryWinter.Applies(terrain.gameObject.scene)) RecoveryWinter.ApplyGround(terrain);
			ConfigureTerrainFoliageDrawDistances(terrain);
			terrain.Flush();
		}

		private void ConfigureAuthoredFoliageDrawDistances()
		{
			for (int i = 0; i < authoredNatureRoots.Length; i++)
			{
				Transform transform = authoredNatureRoots[i];
				if (!(transform == null))
				{
					ProceduralNatureRenderer[] componentsInChildren = transform.GetComponentsInChildren<ProceduralNatureRenderer>(includeInactive: true);
					foreach (ProceduralNatureRenderer obj in componentsInChildren)
					{
						obj.ConfigureMaximumDrawDistance(obj.RepresentsGrass ? GrassDrawDistance : NatureDrawDistance);
					}
				}
			}
		}

		internal void ConfigureTerrainFoliageDrawDistances(Terrain target)
		{
			if (!(target == null))
			{
				target.treeDistance = NatureDrawDistance;
				target.detailObjectDistance = GrassDrawDistance;
			}
		}

		private static int FindEquivalentTerrainLayer(TerrainLayer[] layers, TerrainLayer target)
		{
			if (layers == null || target == null)
			{
				return -1;
			}
			for (int num = layers.Length - 1; num >= 0; num--)
			{
				if ((object)layers[num] == target)
				{
					return num;
				}
			}
			Texture2D diffuseTexture = target.diffuseTexture;
			if (diffuseTexture == null)
			{
				return -1;
			}
			for (int num2 = layers.Length - 1; num2 >= 0; num2--)
			{
				TerrainLayer terrainLayer = layers[num2];
				if (!(terrainLayer == null) && !(terrainLayer.diffuseTexture != diffuseTexture) && (!(target.normalMapTexture != null) || !(terrainLayer.normalMapTexture != target.normalMapTexture)) && (!(target.maskMapTexture != null) || !(terrainLayer.maskMapTexture != target.maskMapTexture)))
				{
					return num2;
				}
			}
			return -1;
		}

		private static float[,,] AppendZeroWeightTerrainLayer(float[,,] source)
		{
			if (source == null)
			{
				return null;
			}
			int length = source.GetLength(0);
			int length2 = source.GetLength(1);
			int length3 = source.GetLength(2);
			float[,,] array = new float[length, length2, length3 + 1];
			for (int i = 0; i < length; i++)
			{
				for (int j = 0; j < length2; j++)
				{
					for (int k = 0; k < length3; k++)
					{
						array[i, j, k] = source[i, j, k];
					}
				}
			}
			return array;
		}

		public static ProceduralBiomeId SelectBiome(int zeroBasedLevelIndex, uint roll)
		{
			int[] array = Mathf.Clamp(zeroBasedLevelIndex, 0, 7) switch
			{
				0 => new int[8] { 48, 25, 0, 22, 5, 0, 0, 0 }, 
				1 => new int[8] { 32, 25, 5, 25, 10, 0, 3, 0 }, 
				2 => new int[8] { 22, 18, 20, 20, 12, 0, 5, 3 }, 
				3 => new int[8] { 18, 15, 15, 23, 12, 5, 7, 5 }, 
				4 => new int[8] { 14, 12, 16, 18, 18, 7, 8, 7 }, 
				5 => new int[8] { 10, 10, 14, 14, 14, 18, 10, 10 }, 
				6 => new int[8] { 8, 8, 12, 12, 12, 14, 20, 14 }, 
				_ => new int[8] { 7, 7, 10, 10, 10, 16, 22, 18 }, 
			};
			int num = 0;
			for (int i = 0; i < array.Length; i++)
			{
				num += array[i];
			}
			int num2 = (int)(roll % (uint)num);
			for (int j = 0; j < array.Length; j++)
			{
				if (num2 < array[j])
				{
					return (ProceduralBiomeId)j;
				}
				num2 -= array[j];
			}
			return ProceduralBiomeId.Meadow;
		}

		public static float EvaluateHeight(uint contentSeed, Vector2 towerPosition, Vector2 vanPosition, float worldX, float worldZ)
		{
			return EvaluateHeight(contentSeed, towerPosition, vanPosition, worldX, worldZ, null);
		}

		public static float EvaluateHeight(uint contentSeed, Vector2 towerPosition, Vector2 vanPosition, float worldX, float worldZ, ProceduralCampaignSettings settings)
		{
			float num = (float)(contentSeed & 0xFFFF) * 0.00137f + 17.1f;
			float num2 = (float)((contentSeed >> 16) & 0xFFFF) * 0.00191f + 31.7f;
			float source = EvaluateRawHeight(contentSeed, towerPosition, worldX, worldZ, settings);
			float radius = ((settings != null) ? settings.TowerTerrainFlattenRadius : 14f) * Mathf.Lerp(1f, 1.12f, Mathf.PerlinNoise(num * 0.31f + worldX * 0.09f, num2 * 0.29f + worldZ * 0.09f));
			return Mathf.Clamp(FlattenTo(FlattenTo(source, worldX, worldZ, towerPosition, radius, (settings != null) ? settings.TowerTerrainFeather : 6f, EvaluateSiteGroundTarget(contentSeed, towerPosition, vanPosition, settings, vanSite: false)), worldX, worldZ, vanPosition, (settings != null) ? settings.VanTerrainFlattenRadius : 37f, (settings != null) ? settings.VanTerrainFeather : 7f, EvaluateSiteGroundTarget(contentSeed, towerPosition, vanPosition, settings, vanSite: true)), -7.75f, 23.75f);
		}

		private static float EvaluateRawHeight(uint contentSeed, Vector2 towerPosition, float worldX, float worldZ, ProceduralCampaignSettings settings)
		{
			float num = (float)(contentSeed & 0xFFFF) * 0.00137f + 17.1f;
			float num2 = (float)((contentSeed >> 16) & 0xFFFF) * 0.00191f + 31.7f;
			float num3 = ((settings != null) ? settings.BroadNoiseFrequency : 0.013f);
			float num4 = ((settings != null) ? settings.DetailNoiseFrequency : 0.041f);
			float num5 = Mathf.PerlinNoise(num + worldX * num3, num2 + worldZ * num3) - 0.5f;
			float num6 = Mathf.PerlinNoise(num2 + worldX * num4, num + worldZ * num4) - 0.5f;
			float num7 = Mathf.Abs(Mathf.PerlinNoise(num * 0.4f + worldX * 0.025f, num2 * 0.4f + worldZ * 0.025f) - 0.5f);
			float num8 = num5 * ((settings != null) ? settings.BroadNoiseAmplitude : 5.2f) + num6 * ((settings != null) ? settings.DetailNoiseAmplitude : 1.25f) + num7 * 1.1f;
			float halfExtent = 112f;
			float configuredWidth = ((settings != null) ? settings.BoundaryWidth : 28f);
			float num9 = ((settings != null) ? settings.BoundaryHeight : 14f);
			float num10 = EvaluateNaturalBoundaryRidgeWeight(contentSeed, worldX, worldZ, configuredWidth);
			float t = Mathf.PerlinNoise(num * 0.63f + worldX * 0.011f, num2 * 0.57f + worldZ * 0.011f);
			float num11 = num8 + num10 * num9 * Mathf.Lerp(0.22f, 0.44f, t);
			Vector2 point = new Vector2(worldX, worldZ);
			Vector2 heroLandformDirection = GetHeroLandformDirection(contentSeed);
			return num11 + EvaluateLandformLobe(point, Rotate(heroLandformDirection, 27f), halfExtent, num9 * 1.7f, 30f, 52f) + EvaluateLandformLobe(point, Rotate(heroLandformDirection, -31f), halfExtent, num9 * 1.38f, 34f, 56f) + EvaluateLandformLobe(point, Rotate(-heroLandformDirection, 23f), halfExtent, num9 * 0.72f, 42f, 60f) - EvaluateLandformLobe(point, heroLandformDirection, halfExtent, num9 * 0.76f, 17f, 50f) + EvaluateNaturalRidgeShoulder(point, towerPosition, heroLandformDirection, 23f, 4.2f, contentSeed ^ 0x4F1BBCDC) + EvaluateNaturalRidgeShoulder(point, towerPosition, heroLandformDirection, -25f, 3.4f, contentSeed ^ 0x8D12E7A5u);
		}

		internal static float EvaluateNaturalBoundaryRidgeWeight(uint contentSeed, float worldX, float worldZ, float configuredWidth)
		{
			float num = Mathf.Max(18f, configuredWidth * 1.65f);
			float num2 = (float)(contentSeed & 0xFFFF) * 0.0041f + 13.7f;
			float num3 = (float)((contentSeed >> 16) & 0xFFFF) * 0.0047f + 47.3f;
			float num4 = Mathf.PerlinNoise(num2 + worldZ * 0.0105f, num3);
			float num5 = Mathf.PerlinNoise(num3 + worldX * 0.0095f, num2);
			float num6 = (num4 - 0.5f) * configuredWidth * 0.72f;
			float num7 = (num5 - 0.5f) * configuredWidth * 0.72f;
			float num8 = 112f - Mathf.Abs(worldX) + num6;
			float num9 = 112f - Mathf.Abs(worldZ) + num7;
			float num10 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(num8 / num));
			float num11 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(num9 / num));
			float value = Mathf.PerlinNoise(num3 + worldZ * 0.014f, num2 + ((worldX >= 0f) ? 19.1f : 71.9f));
			float value2 = Mathf.PerlinNoise(num2 + worldX * 0.013f, num3 + ((worldZ >= 0f) ? 37.7f : 89.3f));
			float num12 = Mathf.Lerp(0.08f, 1f, SmoothThreshold(value, 0.22f, 0.78f));
			float num13 = Mathf.Lerp(0.08f, 1f, SmoothThreshold(value2, 0.22f, 0.78f));
			return Mathf.Max(num10 * num12, num11 * num13);
		}

		public static float EvaluateSiteGroundTarget(uint contentSeed, Vector2 towerPosition, Vector2 vanPosition, ProceduralCampaignSettings settings, bool vanSite)
		{
			if (siteTargetCacheSeed != contentSeed || siteTargetCacheTower != towerPosition || siteTargetCacheVan != vanPosition)
			{
				siteTargetCacheSeed = contentSeed;
				siteTargetCacheTower = towerPosition;
				siteTargetCacheVan = vanPosition;
				siteTargetCacheTowerHeight = Mathf.Clamp(EvaluateRawHeight(contentSeed, towerPosition, towerPosition.x, towerPosition.y, settings), -7.75f, 16f);
				siteTargetCacheVanHeight = Mathf.Clamp(EvaluateRawHeight(contentSeed, towerPosition, vanPosition.x, vanPosition.y, settings), -7.75f, 16f);
			}
			if (!vanSite)
			{
				return siteTargetCacheTowerHeight;
			}
			return siteTargetCacheVanHeight;
		}

		public static Vector2 GetHeroLandformDirection(uint contentSeed)
		{
			float f = (float)((contentSeed >> 7) & 0xFFFF) / 65535f * MathF.PI * 2f;
			return new Vector2(Mathf.Cos(f), Mathf.Sin(f));
		}

		private void ApplyProceduralRecipe()
		{
			if (terrain == null || terrainCollider == null || towerSiteRoot == null || vanRoot == null)
			{
				UnityEngine.Debug.LogError("[ProceduralCampaignLevel] Missing authored terrain or site references.", this);
				return;
			}
			int num = (appliedRunSeed = ResolveRunSeed());
			hasGeneratedLevel = true;
			ActiveRecipe = GenerateRecipe(num, levelIndex, generationSettings);
			ActiveBiome = ResolveBiome(ActiveRecipe.Biome);
			float y = EvaluateSiteGroundTarget(ActiveRecipe.ContentSeed, ActiveRecipe.TowerPosition, ActiveRecipe.VanPosition, generationSettings, vanSite: false);
			float y2 = EvaluateSiteGroundTarget(ActiveRecipe.ContentSeed, ActiveRecipe.TowerPosition, ActiveRecipe.VanPosition, generationSettings, vanSite: true);
			towerSiteRoot.position = new Vector3(ActiveRecipe.TowerPosition.x, y, ActiveRecipe.TowerPosition.y);
			vanRoot.SetPositionAndRotation(new Vector3(ActiveRecipe.VanPosition.x, y2, ActiveRecipe.VanPosition.y), Quaternion.Euler(0f, ActiveRecipe.VanYaw, 0f));
			for (int i = 0; i < authoredNatureRoots.Length; i++)
			{
				if (authoredNatureRoots[i] != null)
				{
					authoredNatureRoots[i].gameObject.SetActive(value: false);
				}
			}
			CampaignVanHub component = vanRoot.GetComponent<CampaignVanHub>();
			Vector3? vector = ((component != null) ? component.OutdoorDeliveryOriginWorld : ((Vector3?)null));
			hasDropZoneMark = vector.HasValue;
			if (vector.HasValue)
			{
				dropZoneMarkCenter = new Vector2(vector.Value.x, vector.Value.z);
			}
			Stopwatch stopwatch = Stopwatch.StartNew();
			BuildRuntimeTerrain();
			long elapsedMilliseconds = stopwatch.ElapsedMilliseconds;
			SnapSiteRootToBuiltTerrain(towerSiteRoot, 0.07f);
			SnapSiteRootToBuiltTerrain(vanRoot);
			PaintCampsiteAndPath();
			CarveAntNestIntoTerrain(vanRoot);
			long num2 = stopwatch.ElapsedMilliseconds - elapsedMilliseconds;
			PopulateNature(runtimeTerrainData);
			long num3 = stopwatch.ElapsedMilliseconds - elapsedMilliseconds - num2;
			PopulateGrass(runtimeTerrainData);
			long num4 = stopwatch.ElapsedMilliseconds - elapsedMilliseconds - num2 - num3;
			if (component != null)
			{
				component.ConfigureProceduralFlightPath(ActiveRecipe.ContentSeed, 224f);
			}
			ApplyAtmosphere();
			BuildWorldEdge();
			RemoveLegacyHorizonMountains();
			ApplyAmbience();
			if (windField != null)
			{
				windField.ConfigureRuntime(ActiveRecipe.HasWind, new Vector3(ActiveRecipe.WindDirection.x, 0f, ActiveRecipe.WindDirection.y), ActiveRecipe.WindAcceleration, new Vector3(224f, 48f, 224f));
			}
			long num5 = stopwatch.ElapsedMilliseconds - elapsedMilliseconds - num2 - num3 - num4;
			UnityEngine.Debug.Log("[ProceduralCampaignLevel] " + base.gameObject.scene.name + " generated in " + $"{stopwatch.ElapsedMilliseconds} ms (terrain {elapsedMilliseconds}, paint {num2}, " + $"nature {num3}, grass {num4}, dressing {num5}; seed {num}).", this);
		}

		private void RemoveLegacyHorizonMountains()
		{
			DestroyGeneratedRoot(ref horizonMountainsRoot);
			Transform transform = base.transform.Find("Horizon Mountains");
			if (transform != null)
			{
				DestroyRuntimeObject(transform.gameObject);
			}
		}

		private void SnapSiteRootToBuiltTerrain(Transform siteRoot, float embedDepth = 0f)
		{
			if (!(siteRoot == null) && !(terrain == null) && !(terrain.terrainData == null))
			{
				Vector3 position = siteRoot.position;
				float num = terrain.SampleHeight(position) + terrain.transform.position.y;
				if (float.IsFinite(num))
				{
					siteRoot.position = new Vector3(position.x, num - embedDepth, position.z);
				}
			}
		}

		private void BuildHorizonMountains()
		{
			DestroyGeneratedRoot(ref horizonMountainsRoot);
			Transform transform = base.transform.Find("Horizon Mountains");
			if (transform != null)
			{
				DestroyRuntimeObject(transform.gameObject);
			}
			if (ActiveBiome != null)
			{
				GameObject gameObject = (horizonMountainsRoot = new GameObject("Horizon Mountains"));
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				gameObject.transform.position = Vector3.zero;
				Color fogColor = ActiveBiome.FogColor;
				Color skyColor = ActiveBiome.SkyColor;
				uint state = Mix(ActiveRecipe.ContentSeed ^ 0x51C0FFEE);
				float seedX = Next01(ref state) * 64f;
				float seedY = Next01(ref state) * 64f;
				float seedX2 = 128f + Next01(ref state) * 64f;
				float seedY2 = 128f + Next01(ref state) * 64f;
				Color tint = Desaturate(Color.Lerp(fogColor, skyColor, 0.1f) * 0.84f, 0.85f);
				if (RecoveryWinterPalette.Enabled) tint = Color.Lerp(tint, new Color(.36f, .50f, .60f), .45f);
				tint.a = 0.95f;
				Color tint2 = Desaturate(Color.Lerp(fogColor, skyColor, 0.28f) * 0.92f, 0.76f);
				if (RecoveryWinterPalette.Enabled) tint2 = Color.Lerp(tint2, new Color(.62f, .68f, .79f), .48f);
				tint2.a = 0.78f;
				BuildRidgeRing(gameObject.transform, "Near Ridge", 280f, 58f, 80f, seedX, seedY, tint);
				BuildRidgeRing(gameObject.transform, "Far Ridge", 400f, 88f, 108f, seedX2, seedY2, tint2);
			}
		}

		private static Color Desaturate(Color color, float amount)
		{
			float num = color.r * 0.2126f + color.g * 0.7152f + color.b * 0.0722f;
			return Color.Lerp(b: new Color(num, num, num, color.a), a: color, t: Mathf.Clamp01(amount));
		}

		private static void BuildRidgeRing(Transform parent, string name, float radius, float baseHeight, float amplitude, float seedX, float seedY, Color tint)
		{
			Vector3[] array = new Vector3[482];
			Color[] array2 = new Color[array.Length];
			int[] array3 = new int[1440];
			for (int i = 0; i <= 240; i++)
			{
				float f = (float)i / 240f * MathF.PI * 2f;
				float num = Mathf.Cos(f);
				float num2 = Mathf.Sin(f);
				float f2 = Mathf.PerlinNoise(seedX + num * 1.9f + 7.3f, seedY + num2 * 1.9f + 7.3f);
				float num3 = Mathf.PerlinNoise(seedX + num * 4.6f + 31.7f, seedY + num2 * 4.6f + 31.7f);
				float num4 = baseHeight + Mathf.Pow(f2, 1.35f) * amplitude + (num3 - 0.5f) * amplitude * 0.35f;
				Vector3 vector = new Vector3(num * radius, 0f, num2 * radius);
				array[i * 2] = vector + Vector3.down * 16f;
				array[i * 2 + 1] = vector + Vector3.up * num4;
				array2[i * 2] = tint;
				array2[i * 2 + 1] = tint;
			}
			for (int j = 0; j < 240; j++)
			{
				int num5 = j * 2;
				int num6 = j * 6;
				array3[num6] = num5;
				array3[num6 + 1] = num5 + 1;
				array3[num6 + 2] = num5 + 2;
				array3[num6 + 3] = num5 + 1;
				array3[num6 + 4] = num5 + 3;
				array3[num6 + 5] = num5 + 2;
			}
			Mesh mesh = new Mesh
			{
				name = name
			};
			mesh.vertices = array;
			mesh.triangles = array3;
			mesh.colors = array2;
			mesh.RecalculateBounds();
			GameObject obj = new GameObject(name);
			obj.transform.SetParent(parent, worldPositionStays: false);
			obj.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
			meshRenderer.sharedMaterial = new Material(Shader.Find("Sprites/Default"))
			{
				name = name + " Haze"
			};
			meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
			meshRenderer.receiveShadows = false;
			meshRenderer.lightProbeUsage = LightProbeUsage.Off;
			meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
		}

		public bool IsGeneratedForRunSeed(int runSeed)
		{
			if (hasGeneratedLevel)
			{
				return appliedRunSeed == runSeed;
			}
			return false;
		}

		private int ResolveRunSeed()
		{
			if (useFixedLocalSeed)
			{
				return fixedLocalSeed;
			}
			CampaignSessionDirector instance = CampaignSessionDirector.Instance;
			if (instance != null && instance.HasAuthoritativeRunSummary)
			{
				return instance.AuthoritativeRunSeed;
			}
			CampaignProgressService instance2 = CampaignProgressService.Instance;
			if (instance2 != null && instance2.SelectedSlotHasRun)
			{
				return instance2.ActiveRunSeed;
			}
			return 1327217884 + levelIndex * 7919;
		}

		private ProceduralBiomeProfile ResolveBiome(ProceduralBiomeId biome)
		{
			ProceduralBiomeProfile[] array = ((generationSettings != null) ? generationSettings.BiomeProfiles : Array.Empty<ProceduralBiomeProfile>());
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i] != null && array[i].Biome == biome)
				{
					return array[i];
				}
			}
			if (array.Length == 0)
			{
				return null;
			}
			return array[0];
		}

		private void BuildRuntimeTerrain()
		{
			if (authoredTerrainTemplate == null)
			{
				authoredTerrainTemplate = terrain.terrainData;
			}
			if (runtimeTerrainData != null)
			{
				DestroyRuntimeObject(runtimeTerrainData);
			}
			for (int i = 0; i < runtimeTerrainLayers.Length; i++)
			{
				if (runtimeTerrainLayers[i] != null)
				{
					DestroyRuntimeObject(runtimeTerrainLayers[i]);
				}
			}
			runtimeTerrainLayers = Array.Empty<TerrainLayer>();
			sandPourLayerIndex = -1;
			paintedRockLayerIndex = -1;
			dryGrassLayerIndex = -1;
			TerrainData terrainData = authoredTerrainTemplate;
			runtimeTerrainData = ((terrainData != null) ? UnityEngine.Object.Instantiate(terrainData) : new TerrainData());
			runtimeTerrainData.name = $"Runtime_{ActiveRecipe.Biome}_Seed_{ActiveRecipe.ContentSeed}";
			runtimeTerrainData.heightmapResolution = 513;
			runtimeTerrainData.alphamapResolution = 512;
			runtimeTerrainData.baseMapResolution = 512;
			runtimeTerrainData.size = new Vector3(224f, 32f, 224f);
			runtimeTerrainData.SetDetailResolution((generationSettings != null) ? generationSettings.GrassDetailResolution : 512, 16);
			if (ActiveBiome != null && ActiveBiome.TerrainLayers.Length != 0)
			{
				float textureScale = ((generationSettings != null) ? generationSettings.TerrainTextureScaleMultiplier : 1.35f);
				runtimeTerrainLayers = CreateStyledTerrainLayers(ActiveBiome, textureScale, sandPourLayer, out paintedRockLayerIndex, out dryGrassLayerIndex, out sandPourLayerIndex);
				runtimeTerrainData.terrainLayers = runtimeTerrainLayers;
			}
			float[,] array = new float[513, 513];
			for (int j = 0; j < 513; j++)
			{
				float worldZ = Mathf.Lerp(-112f, 112f, (float)j / 512f);
				for (int k = 0; k < 513; k++)
				{
					float worldX = Mathf.Lerp(-112f, 112f, (float)k / 512f);
					float num = EvaluateHeight(ActiveRecipe.ContentSeed, ActiveRecipe.TowerPosition, ActiveRecipe.VanPosition, worldX, worldZ, generationSettings);
					if (hasDropZoneMark)
					{
						num -= EvaluateDropMark(worldX, worldZ) * 0.08f;
					}
					array[j, k] = Mathf.InverseLerp(-8f, 24f, num);
				}
			}
			runtimeTerrainData.SetHeights(0, 0, array);
			PaintTerrain(runtimeTerrainData);
			terrain.transform.position = new Vector3(-112f, -8f, -112f);
			terrain.terrainData = runtimeTerrainData;
			terrainCollider.terrainData = runtimeTerrainData;
			if (RecoveryWinter.Applies(terrain.gameObject.scene)) RecoveryWinter.ApplyGround(terrain);
			terrain.treeDistance = NatureDrawDistance;
			terrain.treeBillboardDistance = 85f;
			terrain.treeCrossFadeLength = 18f;
			terrain.detailObjectDistance = GrassDrawDistance;
			terrain.detailObjectDensity = ((generationSettings != null) ? generationSettings.GrassGlobalDensity : 1f);
			terrain.Flush();
		}

		private static TerrainLayer[] CreateStyledTerrainLayers(ProceduralBiomeProfile biome, float textureScale, TerrainLayer pouredSandSource, out int paintedRockIndex, out int dryGrassIndex, out int pouredSandIndex)
		{
			paintedRockIndex = -1;
			dryGrassIndex = -1;
			pouredSandIndex = -1;
			TerrainLayer[] array = ((biome != null) ? biome.TerrainLayers : Array.Empty<TerrainLayer>());
			if (array.Length == 0)
			{
				return Array.Empty<TerrainLayer>();
			}
			bool flag = biome.GreenBiome && array.Length > 1 && array[1] != null;
			bool flag2 = biome.GreenBiome && array[0] != null;
			bool flag3 = pouredSandSource != null;
			TerrainLayer[] array2 = new TerrainLayer[array.Length + (flag ? 1 : 0) + (flag2 ? 1 : 0) + (flag3 ? 1 : 0)];
			for (int i = 0; i < array.Length; i++)
			{
				TerrainLayer terrainLayer = array[i];
				if (!(terrainLayer == null))
				{
					TerrainLayer terrainLayer2 = UnityEngine.Object.Instantiate(terrainLayer);
					terrainLayer2.name = terrainLayer.name + " (Runtime Stylized)";
					terrainLayer2.tileSize = new Vector2(Mathf.Max(1f, terrainLayer.tileSize.x * textureScale), Mathf.Max(1f, terrainLayer.tileSize.y * textureScale));
					terrainLayer2.normalScale = Mathf.Min(terrainLayer.normalScale, 0.75f);
					terrainLayer2.smoothness = Mathf.Min(terrainLayer.smoothness, 0.18f);
					terrainLayer2.metallic = 0f;
					if (biome.GreenBiome)
					{
						terrainLayer2.diffuseRemapMin = ((i == 0) ? new Vector4(0.12f, 0.17f, 0.12f, 0f) : new Vector4(0.2f, 0.13f, 0.09f, 0f));
						terrainLayer2.diffuseRemapMax = ((i == 0) ? new Vector4(0.88f, 0.97f, 0.78f, 1f) : new Vector4(0.9f, 0.74f, 0.55f, 1f));
					}
					array2[i] = terrainLayer2;
				}
			}
			int num = array.Length;
			if (flag)
			{
				TerrainLayer terrainLayer3 = array[1];
				TerrainLayer terrainLayer4 = UnityEngine.Object.Instantiate(terrainLayer3);
				terrainLayer4.name = terrainLayer3.name + " (Painted Slate Rock)";
				terrainLayer4.tileSize = new Vector2(Mathf.Max(1f, terrainLayer3.tileSize.x * textureScale * 1.35f), Mathf.Max(1f, terrainLayer3.tileSize.y * textureScale * 0.72f));
				terrainLayer4.normalScale = Mathf.Min(terrainLayer4.normalScale, 0.5f);
				terrainLayer4.smoothness = Mathf.Min(terrainLayer4.smoothness, 0.1f);
				terrainLayer4.metallic = 0f;
				terrainLayer4.diffuseRemapMin = new Vector4(0.27f, 0.31f, 0.31f, 0f);
				terrainLayer4.diffuseRemapMax = new Vector4(0.55f, 0.51f, 0.45f, 1f);
				paintedRockIndex = num;
				array2[num++] = terrainLayer4;
			}
			if (flag2)
			{
				TerrainLayer terrainLayer5 = array[0];
				TerrainLayer terrainLayer6 = UnityEngine.Object.Instantiate(terrainLayer5);
				terrainLayer6.name = terrainLayer5.name + " (Dry Tone)";
				terrainLayer6.tileSize = new Vector2(Mathf.Max(1f, terrainLayer5.tileSize.x * textureScale), Mathf.Max(1f, terrainLayer5.tileSize.y * textureScale));
				terrainLayer6.normalScale = Mathf.Min(terrainLayer5.normalScale, 0.75f);
				terrainLayer6.smoothness = 0.12f;
				terrainLayer6.metallic = 0f;
				terrainLayer6.diffuseRemapMin = new Vector4(0.22f, 0.24f, 0.13f, 0f);
				terrainLayer6.diffuseRemapMax = new Vector4(0.92f, 0.88f, 0.56f, 1f);
				dryGrassIndex = num;
				array2[num++] = terrainLayer6;
			}
			if (flag3)
			{
				TerrainLayer terrainLayer7 = UnityEngine.Object.Instantiate(pouredSandSource);
				terrainLayer7.name = pouredSandSource.name + " (Poured Sand)";
				terrainLayer7.tileSize = new Vector2(Mathf.Max(1f, pouredSandSource.tileSize.x * textureScale), Mathf.Max(1f, pouredSandSource.tileSize.y * textureScale));
				terrainLayer7.normalScale = Mathf.Min(pouredSandSource.normalScale, 0.48f);
				terrainLayer7.smoothness = Mathf.Min(pouredSandSource.smoothness, 0.18f);
				terrainLayer7.metallic = 0f;
				pouredSandIndex = num;
				array2[num] = terrainLayer7;
			}
			TerrainLayer[] array3 = array2;
			for (int j = 0; j < array3.Length; j++)
			{
				ConfigureMatteGroundLayer(array3[j]);
			}
			return array2;
		}

		public static void ConfigureMatteGroundLayer(TerrainLayer layer)
		{
			if (!(layer == null))
			{
				layer.smoothness = 0f;
				layer.metallic = 0f;
				Vector4 maskMapRemapMin = layer.maskMapRemapMin;
				Vector4 maskMapRemapMax = layer.maskMapRemapMax;
				maskMapRemapMin.x = (maskMapRemapMax.x = 0f);
				maskMapRemapMin.w = (maskMapRemapMax.w = 0f);
				layer.maskMapRemapMin = maskMapRemapMin;
				layer.maskMapRemapMax = maskMapRemapMax;
			}
		}

		public bool TryApplySandPour(Vector3 worldPoint, float radius, float height)
		{
			if (terrain == null || runtimeTerrainData == null || radius <= 0f)
			{
				return false;
			}
			Vector3 vector = worldPoint - terrain.transform.position;
			int heightmapResolution = runtimeTerrainData.heightmapResolution;
			Vector3 size = runtimeTerrainData.size;
			float num = (float)(heightmapResolution - 1) / Mathf.Max(0.01f, size.x);
			float num2 = (float)(heightmapResolution - 1) / Mathf.Max(0.01f, size.z);
			int num3 = Mathf.RoundToInt(vector.x * num);
			int num4 = Mathf.RoundToInt(vector.z * num2);
			int num5 = Mathf.CeilToInt(radius * num) + 1;
			int num6 = Mathf.CeilToInt(radius * num2) + 1;
			int num7 = Mathf.Clamp(num3 - num5, 0, heightmapResolution - 1);
			int num8 = Mathf.Clamp(num4 - num6, 0, heightmapResolution - 1);
			int num9 = Mathf.Clamp(num3 + num5, 0, heightmapResolution - 1);
			int num10 = Mathf.Clamp(num4 + num6, 0, heightmapResolution - 1);
			int num11 = num9 - num7 + 1;
			int num12 = num10 - num8 + 1;
			if (num11 <= 1 || num12 <= 1)
			{
				return false;
			}
			float num13 = size.x / (float)(heightmapResolution - 1);
			float num14 = size.z / (float)(heightmapResolution - 1);
			float[,] heights = runtimeTerrainData.GetHeights(num7, num8, num11, num12);
			for (int i = 0; i < num12; i++)
			{
				for (int j = 0; j < num11; j++)
				{
					float num15 = (float)(num7 + j - num3) * num13;
					float num16 = (float)(num8 + i - num4) * num14;
					float num17 = Mathf.Sqrt(num15 * num15 + num16 * num16);
					if (!(num17 >= radius))
					{
						float num18 = height * (0.5f + 0.5f * Mathf.Cos(MathF.PI * num17 / radius));
						heights[i, j] = Mathf.Clamp01(heights[i, j] + num18 / Mathf.Max(0.01f, size.y));
					}
				}
			}
			runtimeTerrainData.SetHeights(num7, num8, heights);
			PaintSandPour(worldPoint, radius * 1.15f);
			return true;
		}

		private void PaintSandPour(Vector3 worldPoint, float radius)
		{
			if (sandPourLayerIndex < 0 || terrain == null || runtimeTerrainData == null || radius <= 0f)
			{
				return;
			}
			Vector3 vector = worldPoint - terrain.transform.position;
			int alphamapResolution = runtimeTerrainData.alphamapResolution;
			Vector3 size = runtimeTerrainData.size;
			float num = (float)(alphamapResolution - 1) / Mathf.Max(0.01f, size.x);
			float num2 = (float)(alphamapResolution - 1) / Mathf.Max(0.01f, size.z);
			int num3 = Mathf.RoundToInt(vector.x * num);
			int num4 = Mathf.RoundToInt(vector.z * num2);
			int num5 = Mathf.CeilToInt(radius * num) + 1;
			int num6 = Mathf.CeilToInt(radius * num2) + 1;
			int num7 = Mathf.Clamp(num3 - num5, 0, alphamapResolution - 1);
			int num8 = Mathf.Clamp(num4 - num6, 0, alphamapResolution - 1);
			int num9 = Mathf.Clamp(num3 + num5, 0, alphamapResolution - 1);
			int num10 = Mathf.Clamp(num4 + num6, 0, alphamapResolution - 1);
			int num11 = num9 - num7 + 1;
			int num12 = num10 - num8 + 1;
			if (num11 <= 1 || num12 <= 1)
			{
				return;
			}
			float num13 = size.x / (float)(alphamapResolution - 1);
			float num14 = size.z / (float)(alphamapResolution - 1);
			float[,,] alphamaps = runtimeTerrainData.GetAlphamaps(num7, num8, num11, num12);
			int length = alphamaps.GetLength(2);
			if (sandPourLayerIndex >= length)
			{
				return;
			}
			for (int i = 0; i < num12; i++)
			{
				for (int j = 0; j < num11; j++)
				{
					float num15 = (float)(num7 + j - num3) * num13;
					float num16 = (float)(num8 + i - num4) * num14;
					float num17 = Mathf.Sqrt(num15 * num15 + num16 * num16);
					if (!(num17 >= radius))
					{
						float num18 = Mathf.Clamp01(1.2f * (0.5f + 0.5f * Mathf.Cos(MathF.PI * num17 / radius)));
						float num19 = 1f - num18;
						for (int k = 0; k < length; k++)
						{
							alphamaps[i, j, k] = ((k == sandPourLayerIndex) ? (alphamaps[i, j, k] * num19 + num18) : (alphamaps[i, j, k] * num19));
						}
					}
				}
			}
			runtimeTerrainData.SetAlphamaps(num7, num8, alphamaps);
		}

		public bool TryGetAntNestSpot(out Vector3 spot)
		{
			spot = antNestSpot;
			return hasAntNestSpot;
		}

		private void CarveAntNestIntoTerrain(Transform vanRoot)
		{
			hasAntNestSpot = false;
			if (terrain == null || runtimeTerrainData == null || vanRoot == null)
			{
				return;
			}
			Vector3 towerPosition = new Vector3(ActiveRecipe.TowerPosition.x, 0f, ActiveRecipe.TowerPosition.y);
			if (!AntColony.TryComputeNestSpot(ActiveRecipe.ContentSeed, vanRoot.position, vanRoot.rotation, towerPosition, terrain, sandPourLayerIndex, out var spot, levelIndex == 0))
			{
				return;
			}
			Vector3 vector = spot - terrain.transform.position;
			int heightmapResolution = runtimeTerrainData.heightmapResolution;
			float num = (float)(heightmapResolution - 1) / 224f;
			int num2 = Mathf.RoundToInt(vector.x * num);
			int num3 = Mathf.RoundToInt(vector.z * num);
			int num4 = Mathf.CeilToInt(2.7f * num) + 1;
			int num5 = Mathf.Clamp(num2 - num4, 0, heightmapResolution - 1);
			int num6 = Mathf.Clamp(num3 - num4, 0, heightmapResolution - 1);
			int num7 = Mathf.Clamp(num2 + num4, 0, heightmapResolution - 1);
			int num8 = Mathf.Clamp(num3 + num4, 0, heightmapResolution - 1);
			int num9 = num7 - num5 + 1;
			int num10 = num8 - num6 + 1;
			if (num9 <= 1 || num10 <= 1)
			{
				return;
			}
			float num11 = 224f / (float)(heightmapResolution - 1);
			float[,] heights = runtimeTerrainData.GetHeights(num5, num6, num9, num10);
			for (int i = 0; i < num10; i++)
			{
				for (int j = 0; j < num9; j++)
				{
					float num12 = (float)(num5 + j - num2) * num11;
					float num13 = (float)(num6 + i - num3) * num11;
					float num14 = Mathf.Sqrt(num12 * num12 + num13 * num13);
					if (!(num14 >= 2.7f))
					{
						float num15 = 0.55f * (0.5f + 0.5f * Mathf.Cos(MathF.PI * num14 / 2.7f));
						if (num14 < 0.55f)
						{
							num15 -= 0.65f * (0.5f + 0.5f * Mathf.Cos(MathF.PI * num14 / 0.55f));
						}
						heights[i, j] = Mathf.Clamp01(heights[i, j] + num15 / 32f);
					}
				}
			}
			runtimeTerrainData.SetHeights(num5, num6, heights);
			PaintSandPour(spot, 2.835f);
			antNestSpot = new Vector3(spot.x, terrain.SampleHeight(spot) + terrain.transform.position.y, spot.z);
			hasAntNestSpot = true;
		}

		private void PaintCampsiteAndPath()
		{
			if (terrain == null || runtimeTerrainData == null || sandPourLayerIndex < 0)
			{
				return;
			}
			Vector3 position = vanRoot.position;
			Quaternion rotation = vanRoot.rotation;
			bool flag = (hasCampfireClearing = CampfireAreaPlacer.TryComputeSpot(ActiveRecipe.ContentSeed, position, rotation, terrain, out var spot, out var yaw));
			campfireClearingCenter = new Vector2(spot.x, spot.z);
			int alphamapResolution = runtimeTerrainData.alphamapResolution;
			float[,,] alphamaps = runtimeTerrainData.GetAlphamaps(0, 0, alphamapResolution, alphamapResolution);
			if (sandPourLayerIndex >= alphamaps.GetLength(2))
			{
				return;
			}
			if (flag)
			{
				StampLayerCircle(alphamaps, alphamapResolution, spot, 6.4f, 0.42f, 1);
				StampSandCircle(alphamaps, alphamapResolution, spot, 4.6f, 0.94f);
			}
			Vector3 vector = new Vector3(ActiveRecipe.TowerPosition.x, 0f, ActiveRecipe.TowerPosition.y);
			shedClearings.Clear();
			SupplyShedPlacer[] array = UnityEngine.Object.FindObjectsByType<SupplyShedPlacer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			foreach (SupplyShedPlacer supplyShedPlacer in array)
			{
				if (!(supplyShedPlacer == null) && SupplyShedPlacer.TryComputeSpot(ActiveRecipe.ContentSeed, supplyShedPlacer.ShedIndex, supplyShedPlacer.ShedCount, position, rotation, vector, terrain, out var spot2, out yaw))
				{
					shedClearings.Add(new Vector2(spot2.x, spot2.z));
				}
			}
			Vector3 item = GatewayBeside(vector, position, 11.5f);
			Vector3 item2 = Flat(position + rotation * new Vector3(0f, 0f, -9.5f));
			List<Vector3> list = new List<Vector3> { item2 };
			if (flag)
			{
				list.Add(GatewayBeside(spot, position, 6.5f));
			}
			list.Add(item);
			for (int j = 0; j < shedClearings.Count; j++)
			{
				Vector3 landmark = new Vector3(shedClearings[j].x, 0f, shedClearings[j].y);
				list.Add(GatewayBeside(landmark, position, 5.5f));
			}
			SortWaypointsIntoLap(list);
			BuildPathRoutingGrid(position, vector, flag ? new Vector3?(spot) : ((Vector3?)null), out var cellCost, out var cellBlocked);
			List<Vector3> list2 = new List<Vector3>();
			for (int k = 0; k < list.Count; k++)
			{
				List<Vector3> list3 = RoutePathLeg(list[k], list[(k + 1) % list.Count], cellCost, cellBlocked);
				for (int l = ((list2.Count > 0) ? 1 : 0); l < list3.Count; l++)
				{
					list2.Add(list3[l]);
				}
			}
			if (list2.Count >= 3)
			{
				list2 = ChaikinSmoothOpen(ChaikinSmoothOpen(list2));
				float noiseSeed = (float)(ActiveRecipe.ContentSeed & 0x1FF) * 0.037f;
				StampTrailLine(alphamaps, alphamapResolution, list2, noiseSeed);
				runtimeTerrainData.SetAlphamaps(0, 0, alphamaps);
			}
		}

		private static void SortWaypointsIntoLap(List<Vector3> waypoints)
		{
			if (waypoints.Count < 4)
			{
				return;
			}
			Vector3 zero = Vector3.zero;
			for (int i = 0; i < waypoints.Count; i++)
			{
				zero += waypoints[i];
			}
			zero /= (float)waypoints.Count;
			float rampAngle = Mathf.Atan2(waypoints[0].z - zero.z, waypoints[0].x - zero.x);
			for (int j = 2; j < waypoints.Count; j++)
			{
				Vector3 vector = waypoints[j];
				float num = LapSweep(vector, zero, rampAngle);
				int num2 = j;
				while (num2 > 1 && LapSweep(waypoints[num2 - 1], zero, rampAngle) > num)
				{
					waypoints[num2] = waypoints[num2 - 1];
					num2--;
				}
				waypoints[num2] = vector;
			}
		}

		private static float LapSweep(Vector3 point, Vector3 centroid, float rampAngle)
		{
			float num;
			for (num = Mathf.Atan2(point.z - centroid.z, point.x - centroid.x) - rampAngle; num < 0f; num += MathF.PI * 2f)
			{
			}
			while (num >= MathF.PI * 2f)
			{
				num -= MathF.PI * 2f;
			}
			return num;
		}

		private void StampTrailLine(float[,,] maps, int resolution, List<Vector3> trail, float noiseSeed)
		{
			float num = 0f;
			for (int i = 0; i < trail.Count - 1; i++)
			{
				Vector3 vector = trail[i];
				Vector3 vector2 = trail[i + 1] - vector;
				float magnitude = vector2.magnitude;
				if (!(magnitude < 0.001f))
				{
					Vector3 vector3 = vector2 / magnitude;
					Vector3 vector4 = Vector3.Cross(Vector3.up, vector3);
					int num2 = Mathf.Clamp(Mathf.CeilToInt(magnitude / 0.55f), 1, 64);
					for (int j = 0; j < num2; j++)
					{
						float num3 = num + magnitude * (float)j / (float)num2;
						Vector3 vector5 = vector + vector3 * (magnitude * (float)j / (float)num2);
						float num4 = (Mathf.PerlinNoise(noiseSeed, num3 * 0.16f) - 0.5f) * 1.1f;
						float num5 = 2.05f + Mathf.PerlinNoise(noiseSeed + 71.3f, num3 * 0.055f) * 0.85f;
						StampLayerCircle(maps, resolution, vector5 + vector4 * num4, num5 + 1.7f, 0.38f, 1);
						StampSandCircle(maps, resolution, vector5 + vector4 * num4, num5, 0.85f);
					}
					num += magnitude;
				}
			}
		}

		private static Vector3 Flat(Vector3 point)
		{
			return new Vector3(point.x, 0f, point.z);
		}

		private static Vector3 GatewayBeside(Vector3 landmark, Vector3 reference, float standoff)
		{
			Vector3 vector = -Flat(landmark);
			if (vector.sqrMagnitude < 1f)
			{
				vector = Flat(reference) - Flat(landmark);
			}
			if (vector.sqrMagnitude < 1f)
			{
				vector = Vector3.forward;
			}
			return Flat(landmark) + vector.normalized * standoff;
		}

		private void BuildPathRoutingGrid(Vector3 vanPosition, Vector3 towerWorld, Vector3? campfireSpot, out float[] cellCost, out bool[] cellBlocked)
		{
			cellCost = new float[4096];
			cellBlocked = new bool[4096];
			float num = 100.799995f;
			for (int i = 0; i < 64; i++)
			{
				for (int j = 0; j < 64; j++)
				{
					int num2 = i * 64 + j;
					Vector3 a = PathCellToWorld(j, i);
					float x = (a.x + 112f) / 224f;
					float y = (a.z + 112f) / 224f;
					float steepness = runtimeTerrainData.GetSteepness(x, y);
					float num3 = steepness / 7f;
					cellCost[num2] = 1f + num3 * num3 * 2.2f;
					bool flag = Mathf.Abs(a.x) > num || Mathf.Abs(a.z) > num;
					bool flag2 = PlanarDistance(a, towerWorld) < 7.5f || PlanarDistance(a, vanPosition) < 8f || (campfireSpot.HasValue && PlanarDistance(a, campfireSpot.Value) < 5.6f);
					int num4 = 0;
					while (!flag2 && num4 < shedClearings.Count)
					{
						Vector2 vector = shedClearings[num4];
						flag2 = PlanarDistance(a, new Vector3(vector.x, 0f, vector.y)) < 4.5f;
						num4++;
					}
					cellBlocked[num2] = (flag | flag2) || steepness > 26f;
				}
			}
		}

		private static Vector3 PathCellToWorld(int x, int z)
		{
			return new Vector3(((float)x + 0.5f) * 3.5f - 112f, 0f, ((float)z + 0.5f) * 3.5f - 112f);
		}

		private static float PlanarDistance(Vector3 a, Vector3 b)
		{
			float num = a.x - b.x;
			float num2 = a.z - b.z;
			return Mathf.Sqrt(num * num + num2 * num2);
		}

		private static List<Vector3> RoutePathLeg(Vector3 from, Vector3 to, float[] cellCost, bool[] cellBlocked)
		{
			List<Vector3> result = new List<Vector3> { from, to };
			if (!TryFindFreeCell(from, cellBlocked, out var cellIndex) || !TryFindFreeCell(to, cellBlocked, out var cellIndex2))
			{
				return result;
			}
			if (cellIndex == cellIndex2)
			{
				return result;
			}
			int num = 4096;
			float[] array = new float[num];
			int[] array2 = new int[num];
			bool[] array3 = new bool[num];
			for (int i = 0; i < num; i++)
			{
				array[i] = float.PositiveInfinity;
				array2[i] = -1;
			}
			int goalX = cellIndex2 % 64;
			int goalZ = cellIndex2 / 64;
			PathHeap pathHeap = new PathHeap(num);
			array[cellIndex] = 0f;
			pathHeap.Push(cellIndex, PathHeuristic(cellIndex, goalX, goalZ));
			bool flag = false;
			int node;
			while (pathHeap.TryPop(out node))
			{
				if (array3[node])
				{
					continue;
				}
				array3[node] = true;
				if (node == cellIndex2)
				{
					flag = true;
					break;
				}
				int num2 = node % 64;
				int num3 = node / 64;
				for (int j = -1; j <= 1; j++)
				{
					for (int k = -1; k <= 1; k++)
					{
						if (k == 0 && j == 0)
						{
							continue;
						}
						int num4 = num2 + k;
						int num5 = num3 + j;
						if (num4 < 0 || num4 >= 64 || num5 < 0 || num5 >= 64)
						{
							continue;
						}
						int num6 = num5 * 64 + num4;
						if (!array3[num6] && !cellBlocked[num6])
						{
							float num7 = ((k != 0 && j != 0) ? 1.4142135f : 1f) * 3.5f * 0.5f * (cellCost[node] + cellCost[num6]);
							float num8 = array[node] + num7;
							if (!(num8 >= array[num6]))
							{
								array[num6] = num8;
								array2[num6] = node;
								pathHeap.Push(num6, num8 + PathHeuristic(num6, goalX, goalZ));
							}
						}
					}
				}
			}
			if (!flag)
			{
				return result;
			}
			List<Vector3> list = new List<Vector3>();
			for (int num9 = cellIndex2; num9 >= 0; num9 = array2[num9])
			{
				list.Add(PathCellToWorld(num9 % 64, num9 / 64));
			}
			list.Reverse();
			list[0] = Flat(from);
			list[list.Count - 1] = Flat(to);
			return list;
		}

		private static float PathHeuristic(int index, int goalX, int goalZ)
		{
			float num = Mathf.Abs(index % 64 - goalX);
			float num2 = Mathf.Abs(index / 64 - goalZ);
			float num3 = Mathf.Min(num, num2);
			return (num + num2 - num3 * 0.58578646f) * 3.5f;
		}

		private static bool TryFindFreeCell(Vector3 world, bool[] cellBlocked, out int cellIndex)
		{
			int num = Mathf.Clamp(Mathf.FloorToInt((world.x + 112f) / 3.5f), 0, 63);
			int num2 = Mathf.Clamp(Mathf.FloorToInt((world.z + 112f) / 3.5f), 0, 63);
			for (int i = 0; i <= 6; i++)
			{
				for (int j = num2 - i; j <= num2 + i; j++)
				{
					for (int k = num - i; k <= num + i; k++)
					{
						if (Mathf.Max(Mathf.Abs(k - num), Mathf.Abs(j - num2)) == i && k >= 0 && k < 64 && j >= 0 && j < 64)
						{
							int num3 = j * 64 + k;
							if (!cellBlocked[num3])
							{
								cellIndex = num3;
								return true;
							}
						}
					}
				}
			}
			cellIndex = -1;
			return false;
		}

		private static List<Vector3> ChaikinSmoothOpen(List<Vector3> points)
		{
			if (points.Count < 3)
			{
				return new List<Vector3>(points);
			}
			List<Vector3> list = new List<Vector3>(points.Count * 2) { points[0] };
			for (int i = 0; i < points.Count - 1; i++)
			{
				Vector3 a = points[i];
				Vector3 b = points[i + 1];
				list.Add(Vector3.Lerp(a, b, 0.25f));
				list.Add(Vector3.Lerp(a, b, 0.75f));
			}
			list.Add(points[points.Count - 1]);
			return list;
		}

		private void StampLayerCircle(float[,,] maps, int resolution, Vector3 worldPoint, float radius, float strength, int layerIndex)
		{
			if (layerIndex < 0 || layerIndex >= maps.GetLength(2))
			{
				return;
			}
			Vector3 vector = worldPoint - terrain.transform.position;
			float num = (float)(resolution - 1) / 224f;
			int num2 = Mathf.RoundToInt(vector.x * num);
			int num3 = Mathf.RoundToInt(vector.z * num);
			int num4 = Mathf.CeilToInt(radius * num) + 1;
			int length = maps.GetLength(2);
			float num5 = 224f / (float)(resolution - 1);
			for (int i = num3 - num4; i <= num3 + num4; i++)
			{
				if (i < 0 || i >= resolution)
				{
					continue;
				}
				for (int j = num2 - num4; j <= num2 + num4; j++)
				{
					if (j < 0 || j >= resolution)
					{
						continue;
					}
					float num6 = (float)(j - num2) * num5;
					float num7 = (float)(i - num3) * num5;
					float num8 = Mathf.Sqrt(num6 * num6 + num7 * num7);
					if (num8 >= radius)
					{
						continue;
					}
					float num9 = Mathf.Clamp01(strength * (0.5f + 0.5f * Mathf.Cos(MathF.PI * num8 / radius)));
					float num10 = maps[i, j, layerIndex];
					if (!(num9 <= num10))
					{
						float num11 = ((num10 < 0.999f) ? ((1f - num9) / (1f - num10)) : 0f);
						for (int k = 0; k < length; k++)
						{
							maps[i, j, k] = ((k == layerIndex) ? num9 : (maps[i, j, k] * num11));
						}
					}
				}
			}
		}

		private void StampSandCircle(float[,,] maps, int resolution, Vector3 worldPoint, float radius, float strength)
		{
			StampLayerCircle(maps, resolution, worldPoint, radius, strength, sandPourLayerIndex);
		}

		private void PaintTerrain(TerrainData data)
		{
			TerrainLayer[] terrainLayers = data.terrainLayers;
			int num = Mathf.Max(1, (terrainLayers != null) ? terrainLayers.Length : 0);
			float[,,] array = new float[512, 512, num];
			for (int i = 0; i < 512; i++)
			{
				for (int j = 0; j < 512; j++)
				{
					float num2 = (float)j / 511f;
					float num3 = (float)i / 511f;
					float num4 = Mathf.Lerp(-112f, 112f, num2);
					float num5 = Mathf.Lerp(-112f, 112f, num3);
					float num6 = (float)(ActiveRecipe.ContentSeed & 0x3FF) * 0.013f;
					float num7 = (float)((ActiveRecipe.ContentSeed >> 10) & 0x3FF) * 0.017f;
					float num8 = ((num > 1) ? Mathf.PerlinNoise(num6 + num4 * 0.045f, num7 + num5 * 0.045f) : 0f);
					float num9 = ((num > 1) ? Mathf.PerlinNoise(num7 + num4 * 0.14f, num6 + num5 * 0.14f) : 0.5f);
					float t = Mathf.Clamp01(num8 * 0.82f + num9 * 0.18f);
					float a = ((ActiveBiome != null && ActiveBiome.GreenBiome) ? 0.55f : 0.28f);
					float b = ((ActiveBiome != null && ActiveBiome.GreenBiome) ? 0.86f : 0.82f);
					float num10 = ((num > 1) ? Mathf.Lerp(a, b, t) : 1f);
					float num11 = 0f;
					if (num > 1 && ActiveBiome != null && ActiveBiome.GreenBiome)
					{
						float steepness = data.GetSteepness(num2, num3);
						float num12 = -8f + data.GetInterpolatedHeight(num2, num3);
						float t2 = Mathf.PerlinNoise(num6 * 0.7f + num4 * 0.075f, num7 * 0.7f + num12 * 0.34f);
						float a2 = SmoothThreshold(steepness, 22f, 34f);
						float b2 = SmoothThreshold(num12, 14f, 22f) * Mathf.Lerp(0.06f, 0.24f, t2);
						num11 = ((num > 2) ? (Mathf.Clamp01(Mathf.Max(a2, b2)) * 0.92f) : 0f);
						float value = DistanceToSegment(new Vector2(num4, num5), ActiveRecipe.VanPosition, ActiveRecipe.TowerPosition);
						float num13 = (num8 - 0.5f) * 2.4f;
						float num14 = 1f - SmoothThreshold(value, 3.2f + num13, 8.2f + num13);
						float b3 = Mathf.Lerp(0.27f, 0.42f, t);
						num10 = Mathf.Lerp(num10, b3, num14 * 0.84f);
					}
					float num15 = 1f - num11;
					float num16 = num10 * num15;
					float num17 = 0f;
					if (dryGrassLayerIndex >= 0 && dryGrassLayerIndex < num)
					{
						float num18 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.38f, 0.74f, num8));
						num17 = num16 * num18 * 0.82f;
						num16 -= num17;
					}
					array[i, j, 0] = num16;
					if (num > 1)
					{
						array[i, j, 1] = (1f - num10) * num15;
					}
					if (dryGrassLayerIndex >= 0 && dryGrassLayerIndex < num)
					{
						array[i, j, dryGrassLayerIndex] = num17;
					}
					if (paintedRockLayerIndex >= 0 && paintedRockLayerIndex < num)
					{
						array[i, j, paintedRockLayerIndex] = num11;
					}
					if (!hasDropZoneMark || num <= 1)
					{
						continue;
					}
					float num19 = EvaluateDropMark(num4, num5);
					if (num19 > 0.001f)
					{
						for (int k = 0; k < num; k++)
						{
							array[i, j, k] *= 1f - num19;
						}
						array[i, j, 1] += num19;
					}
				}
			}
			data.SetAlphamaps(0, 0, array);
		}

		private float EvaluateDropMark(float worldX, float worldZ)
		{
			Vector2 lhs = new Vector2(worldX - dropZoneMarkCenter.x, worldZ - dropZoneMarkCenter.y);
			if (lhs.sqrMagnitude > 16.81f)
			{
				return 0f;
			}
			float num = 0f;
			for (int i = 0; i < 2; i++)
			{
				Vector2 rhs = ((i == 0) ? new Vector2(0.7071f, 0.7071f) : new Vector2(0.7071f, -0.7071f));
				float f = Vector2.Dot(lhs, rhs);
				float num2 = Mathf.Abs(lhs.x * (0f - rhs.y) + lhs.y * rhs.x);
				if (!(Mathf.Abs(f) > 3.1f) && !(num2 > 0.62f))
				{
					float num3 = 1f - Mathf.SmoothStep(0.55f, 1f, num2 / 0.62f);
					float num4 = 1f - Mathf.SmoothStep(0.75f, 1f, Mathf.Abs(f) / 3.1f);
					num = Mathf.Max(num, num3 * num4);
				}
			}
			return num;
		}

		private void PopulateNature(TerrainData data)
		{
			GameObject[] array = ActiveBiome?.NaturePrefabs ?? Array.Empty<GameObject>();
			List<GameObject> list = new List<GameObject>(array.Length);
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i] != null && !list.Contains(array[i]))
				{
					list.Add(array[i]);
				}
			}
			if (list.Count == 0)
			{
				data.treePrototypes = Array.Empty<TreePrototype>();
				data.treeInstances = Array.Empty<TreeInstance>();
				return;
			}
			data.treePrototypes = Array.Empty<TreePrototype>();
			data.treeInstances = Array.Empty<TreeInstance>();
			List<int> list2 = new List<int>(list.Count);
			List<int> list3 = new List<int>(list.Count);
			List<int> list4 = new List<int>(list.Count);
			for (int j = 0; j < list.Count; j++)
			{
				GameObject gameObject = list[j];
				bool flag = MeasurePrefabHeight(gameObject) > 12f;
				bool flag2 = gameObject != null && NameContainsAny(gameObject.name, "Rock", "Stone", "Boulder", "Cliff");
				if (!(flag & flag2))
				{
					list4.Add(j);
					if (flag)
					{
						list3.Add(j);
					}
					else
					{
						list2.Add(j);
					}
				}
			}
			if (list4.Count == 0)
			{
				for (int k = 0; k < list.Count; k++)
				{
					list4.Add(k);
				}
			}
			if (list2.Count == 0)
			{
				list2.AddRange(list4);
			}
			float[,,] array2 = null;
			int num = 0;
			if (sandPourLayerIndex >= 0)
			{
				num = data.alphamapResolution;
				array2 = data.GetAlphamaps(0, 0, num, num);
				if (sandPourLayerIndex >= array2.GetLength(2))
				{
					array2 = null;
				}
			}
			int num2 = Mathf.RoundToInt((float)(ActiveBiome?.NatureInstanceCount ?? 600) * 2.7f);
			uint state = Mix(ActiveRecipe.ContentSeed ^ 0xC8013EA4u);
			List<ProceduralNaturePlacement> list5 = new List<ProceduralNaturePlacement>(num2);
			int num3 = num2 * 14;
			for (int l = 0; l < num3; l++)
			{
				if (list5.Count >= num2)
				{
					break;
				}
				float num4 = Next01(ref state);
				float num5 = Next01(ref state);
				float num6 = Mathf.Lerp(-112f, 112f, num4);
				float num7 = Mathf.Lerp(-112f, 112f, num5);
				if (IsNaturePositionAllowed(num6, num7, num4, num5, data) && !IsNatureBlockedBySand(array2, num, num4, num5))
				{
					float num8 = ((generationSettings != null) ? generationSettings.NatureClusterFrequency : 0.018f);
					float num9 = ((generationSettings != null) ? generationSettings.NatureClusterThreshold : 0.38f);
					float num10 = (float)(ActiveRecipe.ContentSeed & 0x7FF) * 0.019f;
					float num11 = (float)((ActiveRecipe.ContentSeed >> 11) & 0x7FF) * 0.023f;
					float num12 = Mathf.PerlinNoise(num10 + num6 * num8, num11 + num7 * num8);
					float num13 = Mathf.Clamp01((Mathf.Max(Mathf.Abs(num6), Mathf.Abs(num7)) - 64.96f) / 42.559998f);
					float num14 = ((generationSettings != null) ? generationSettings.BoundaryDensityBoost : 0.72f);
					if (!(num12 + num13 * num14 < num9 * 0.7f))
					{
						int prefabIndex = list2[(int)(NextUInt(ref state) % (uint)list2.Count)];
						float num15 = Mathf.Lerp(1f, 1.32f, num13);
						float num16 = Mathf.Lerp(0.72f, 1.28f, Next01(ref state)) * num15;
						float y = Mathf.Lerp(0.78f, 1.32f, Next01(ref state)) * num15;
						float y2 = -8f + data.GetInterpolatedHeight(num4, num5);
						list5.Add(new ProceduralNaturePlacement(prefabIndex, new Vector3(num6, y2, num7), Quaternion.Euler(0f, Next01(ref state) * 360f, 0f), new Vector3(num16, y, num16)));
					}
				}
			}
			float num17 = 112f;
			float a = 80.64f;
			int num18 = ((list3.Count > 0) ? Mathf.RoundToInt((float)num2 * 0.5f) : 0);
			int num19 = num18 * 10;
			int num20 = 0;
			for (int m = 0; m < num19; m++)
			{
				if (num20 >= num18)
				{
					break;
				}
				float num21 = Next01(ref state) * 2f - 1f;
				float num22 = Next01(ref state);
				float num23 = Mathf.Lerp(a, num17 - 2.5f, 1f - (1f - num22) * (1f - num22));
				uint num24 = NextUInt(ref state);
				float num25 = (((num24 & 2) == 0) ? (-1f) : 1f);
				float num26;
				float num27;
				if ((num24 & 1) == 0)
				{
					num26 = num21 * num17;
					num27 = num25 * num23;
				}
				else
				{
					num26 = num25 * num23;
					num27 = num21 * num17;
				}
				float num28 = Mathf.InverseLerp(0f - num17, num17, num26);
				float num29 = Mathf.InverseLerp(0f - num17, num17, num27);
				if (IsNaturePositionAllowed(num26, num27, num28, num29, data) && !IsNatureBlockedBySand(array2, num, num28, num29))
				{
					float t = Mathf.InverseLerp(a, num17, Mathf.Max(Mathf.Abs(num26), Mathf.Abs(num27)));
					float num30 = Mathf.Lerp(1.05f, 1.55f, t);
					int prefabIndex2 = list3[(int)(NextUInt(ref state) % (uint)list3.Count)];
					float num31 = Mathf.Lerp(0.8f, 1.3f, Next01(ref state)) * num30;
					float y3 = Mathf.Lerp(0.85f, 1.35f, Next01(ref state)) * num30;
					float y4 = -8f + data.GetInterpolatedHeight(num28, num29);
					list5.Add(new ProceduralNaturePlacement(prefabIndex2, new Vector3(num26, y4, num27), Quaternion.Euler(0f, Next01(ref state) * 360f, 0f), new Vector3(num31, y3, num31)));
					num20++;
				}
			}
			int num32 = ((list3.Count > 0) ? Mathf.RoundToInt((float)num2 * 0.95f) : 0);
			int num33 = num32 * 12;
			int num34 = 0;
			List<Vector4> list6 = new List<Vector4>(num32);
			for (int n = 0; n < num33; n++)
			{
				if (num34 >= num32)
				{
					break;
				}
				float num35 = Next01(ref state);
				float num36 = Next01(ref state);
				float num37 = Mathf.Lerp(0f - num17, num17, num35);
				float num38 = Mathf.Lerp(0f - num17, num17, num36);
				if (IsNaturePositionAllowed(num37, num38, num35, num36, data) && !IsNatureBlockedBySand(array2, num, num35, num36))
				{
					int prefabIndex3 = list3[(int)(NextUInt(ref state) % (uint)list3.Count)];
					float num39 = Mathf.Lerp(1.05f, 1.4f, Next01(ref state));
					float y5 = Mathf.Lerp(1.35f, 1.9f, Next01(ref state));
					float y6 = -8f + data.GetInterpolatedHeight(num35, num36);
					list5.Add(new ProceduralNaturePlacement(prefabIndex3, new Vector3(num37, y6, num38), Quaternion.Euler(0f, Next01(ref state) * 360f, 0f), new Vector3(num39, y5, num39)));
					list6.Add(new Vector4(num37, y6, num38, 2.2f * num39));
					num34++;
				}
			}
			if (array2 != null && list6.Count > 0)
			{
				for (int num40 = 0; num40 < list6.Count; num40++)
				{
					Vector4 vector = list6[num40];
					StampLayerCircle(array2, num, new Vector3(vector.x, 0f, vector.z), vector.w, 0.45f, 1);
				}
				data.SetAlphamaps(0, 0, array2);
			}
			DestroyGeneratedRoot(ref runtimeNatureRoot);
			runtimeNatureRoot = new GameObject("Runtime Nature Instances");
			runtimeNatureRoot.transform.SetParent(base.transform, worldPositionStays: false);
			ProceduralNatureRenderer proceduralNatureRenderer = runtimeNatureRoot.AddComponent<ProceduralNatureRenderer>();
			proceduralNatureRenderer.ConfigureMaximumDrawDistance(NatureDrawDistance);
			proceduralNatureRenderer.Configure(list, list5, 224f, 32f, ActiveBiome, grass: false);
			CreateNatureColliders(list, list5, runtimeNatureRoot.transform);
		}

		private static void CreateNatureColliders(List<GameObject> prefabs, List<ProceduralNaturePlacement> placements, Transform parent)
		{
			int count = prefabs.Count;
			float[] array = new float[count];
			float[] array2 = new float[count];
			int[] array3 = new int[count];
			Bounds[] array4 = new Bounds[count];
			bool[] array5 = new bool[count];
			for (int i = 0; i < count; i++)
			{
				GameObject gameObject = prefabs[i];
				array[i] = MeasurePrefabHeight(gameObject);
				array2[i] = MeasurePrefabWidth(gameObject);
				array5[i] = TryMeasurePrefabTrunkBounds(gameObject, out array4[i]);
				string value = ((gameObject != null) ? gameObject.name : string.Empty);
				bool flag = NameContainsAny(value, "Bush", "Shrub", "Fern", "Grass", "Flower", "Ivy", "Weed");
				bool flag2 = NameContainsAny(value, "Rock", "Stone", "Boulder", "Cliff");
				if (flag)
				{
					array3[i] = 0;
				}
				else if (flag2)
				{
					array3[i] = ((array[i] > 12f) ? 3 : 2);
				}
				else if (array[i] > 3.5f)
				{
					array3[i] = 1;
				}
			}
			Transform transform = new GameObject("Nature Colliders").transform;
			transform.SetParent(parent, worldPositionStays: false);
			List<Collider> list = new List<Collider>();
			for (int j = 0; j < placements.Count; j++)
			{
				ProceduralNaturePlacement proceduralNaturePlacement = placements[j];
				int num = array3[proceduralNaturePlacement.PrefabIndex];
				if (num == 0)
				{
					continue;
				}
				float num2 = array[proceduralNaturePlacement.PrefabIndex] * proceduralNaturePlacement.Scale.y;
				float num3 = array2[proceduralNaturePlacement.PrefabIndex] * Mathf.Max(proceduralNaturePlacement.Scale.x, proceduralNaturePlacement.Scale.z);
				GameObject gameObject2 = new GameObject("Nature Collider");
				gameObject2.transform.SetParent(transform, worldPositionStays: false);
				gameObject2.transform.SetPositionAndRotation(proceduralNaturePlacement.Position, proceduralNaturePlacement.Rotation);
				if (num == 1)
				{
					CapsuleCollider capsuleCollider = gameObject2.AddComponent<CapsuleCollider>();
					capsuleCollider.direction = 1;
					if (array5[proceduralNaturePlacement.PrefabIndex])
					{
						Bounds bounds = array4[proceduralNaturePlacement.PrefabIndex];
						capsuleCollider.radius = Mathf.Clamp(Mathf.Max(bounds.size.x * Mathf.Abs(proceduralNaturePlacement.Scale.x), bounds.size.z * Mathf.Abs(proceduralNaturePlacement.Scale.z)) * 0.46f, 0.12f, 0.78f);
						capsuleCollider.height = Mathf.Max(capsuleCollider.radius * 2f, bounds.size.y * Mathf.Abs(proceduralNaturePlacement.Scale.y));
						capsuleCollider.center = Vector3.Scale(bounds.center, proceduralNaturePlacement.Scale);
					}
					else
					{
						capsuleCollider.radius = Mathf.Clamp(num3 * 0.045f, 0.14f, 0.55f);
						capsuleCollider.height = Mathf.Min(num2 * 0.78f, 16f);
						capsuleCollider.center = new Vector3(0f, capsuleCollider.height * 0.5f, 0f);
					}
					list.Add(capsuleCollider);
				}
				else
				{
					BoxCollider boxCollider = gameObject2.AddComponent<BoxCollider>();
					float num4 = Mathf.Max(0.3f, num3 * ((num == 3) ? 0.62f : 0.78f));
					float num5 = Mathf.Max(0.3f, num2 * ((num == 3) ? 0.96f : 0.88f));
					boxCollider.size = new Vector3(num4, num5, num4);
					boxCollider.center = new Vector3(0f, num5 * 0.5f, 0f);
					list.Add(boxCollider);
				}
			}
			transform.gameObject.AddComponent<ProceduralNatureColliderCuller>().Configure(list);
		}

		private static bool TryMeasurePrefabTrunkBounds(GameObject prefab, out Bounds bounds)
		{
			bounds = default;
			if (prefab == null)
			{
				return false;
			}
			bool flag = false;
			MeshRenderer[] componentsInChildren = prefab.GetComponentsInChildren<MeshRenderer>(includeInactive: true);
			foreach (MeshRenderer meshRenderer in componentsInChildren)
			{
				bool flag2 = NameContainsAny(meshRenderer.name, "Trunk", "Bark", "Stem", "Wood");
				Material[] sharedMaterials = meshRenderer.sharedMaterials;
				int num = 0;
				while (!flag2 && num < sharedMaterials.Length)
				{
					flag2 = sharedMaterials[num] != null && NameContainsAny(sharedMaterials[num].name, "Trunk", "Bark", "Stem", "Wood");
					num++;
				}
				if (!flag2)
				{
					continue;
				}
				MeshFilter component = meshRenderer.GetComponent<MeshFilter>();
				if (component == null || component.sharedMesh == null)
				{
					continue;
				}
				Matrix4x4 matrix4x = prefab.transform.worldToLocalMatrix * meshRenderer.transform.localToWorldMatrix;
				Bounds bounds2 = component.sharedMesh.bounds;
				Vector3 min = bounds2.min;
				Vector3 max = bounds2.max;
				for (int j = 0; j < 8; j++)
				{
					Vector3 vector = matrix4x.MultiplyPoint3x4(new Vector3(((j & 1) == 0) ? min.x : max.x, ((j & 2) == 0) ? min.y : max.y, ((j & 4) == 0) ? min.z : max.z));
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
			if (flag)
			{
				return bounds.size.y > 0.2f;
			}
			return false;
		}

		private static bool NameContainsAny(string value, params string[] tokens)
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

		private static float MeasurePrefabWidth(GameObject prefab)
		{
			if (prefab == null)
			{
				return 0f;
			}
			float num = 0f;
			MeshFilter[] componentsInChildren = prefab.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			foreach (MeshFilter meshFilter in componentsInChildren)
			{
				if (!(meshFilter == null) && !(meshFilter.sharedMesh == null))
				{
					Vector3 size = meshFilter.sharedMesh.bounds.size;
					Vector3 lossyScale = meshFilter.transform.lossyScale;
					float num2 = Mathf.Max(size.x * Mathf.Abs(lossyScale.x), size.z * Mathf.Abs(lossyScale.z));
					if (num2 > num)
					{
						num = num2;
					}
				}
			}
			return num;
		}

		private static float MeasurePrefabHeight(GameObject prefab)
		{
			if (prefab == null)
			{
				return 0f;
			}
			float num = 0f;
			MeshFilter[] componentsInChildren = prefab.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			foreach (MeshFilter meshFilter in componentsInChildren)
			{
				if (!(meshFilter == null) && !(meshFilter.sharedMesh == null))
				{
					float num2 = meshFilter.sharedMesh.bounds.size.y * meshFilter.transform.lossyScale.y;
					if (num2 > num)
					{
						num = num2;
					}
				}
			}
			return num;
		}

		private void PopulateGrass(TerrainData data)
		{
			GameObject[] array = ActiveBiome?.GrassPrefabs ?? Array.Empty<GameObject>();
			List<GameObject> list = new List<GameObject>(array.Length);
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i] != null && !list.Contains(array[i]))
				{
					list.Add(array[i]);
				}
			}
			data.detailPrototypes = Array.Empty<DetailPrototype>();
			if (list.Count == 0 || ActiveBiome == null || ActiveBiome.GrassCoverage <= 0f)
			{
				return;
			}
			uint state = Mix(ActiveRecipe.ContentSeed ^ 0x71B34A19);
			float b = ((generationSettings != null) ? generationSettings.GrassGlobalDensity : 1f);
			int num = Mathf.Clamp(Mathf.RoundToInt((float)((generationSettings != null) ? generationSettings.GrassDetailResolution : 512) * 0.34f * Mathf.Lerp(0.45f, 1f, Mathf.Max(ActiveBiome.GrassDensity, 0.55f)) * Mathf.Sqrt(Mathf.Max(0.1f, b))), 32, 288);
			float num2 = Mathf.Clamp01(Mathf.Max(ActiveBiome.GrassCoverage, 0.45f) * 1.35f + 0.1f);
			float num3 = 224f / (float)num;
			float[,,] array2 = null;
			int num4 = 0;
			if (sandPourLayerIndex >= 0)
			{
				num4 = data.alphamapResolution;
				array2 = data.GetAlphamaps(0, 0, num4, num4);
				if (sandPourLayerIndex >= array2.GetLength(2))
				{
					array2 = null;
				}
			}
			float[] array3 = new float[list.Count];
			for (int j = 0; j < list.Count; j++)
			{
				float num5 = MeasurePlantedHeight(list[j]);
				array3[j] = ((num5 > 0.05f) ? Mathf.Clamp(0.34f / num5, 0.25f, 1.4f) : 1f);
			}
			List<ProceduralNaturePlacement> list2 = new List<ProceduralNaturePlacement>(num * num);
			for (int k = 0; k < num; k++)
			{
				for (int l = 0; l < num; l++)
				{
					float num6 = (Next01(ref state) - 0.5f) * num3 * 0.8f;
					float num7 = (Next01(ref state) - 0.5f) * num3 * 0.8f;
					float num8 = -112f + ((float)l + 0.5f) * num3 + num6;
					float num9 = -112f + ((float)k + 0.5f) * num3 + num7;
					float num10 = Mathf.InverseLerp(-112f, 112f, num8);
					float num11 = Mathf.InverseLerp(-112f, 112f, num9);
					if (IsGrassPositionAllowed(num8, num9, num10, num11, data) && !(Next01(ref state) > num2) && !IsNatureBlockedBySand(array2, num4, num10, num11, 1.7f))
					{
						int num12 = (int)(NextUInt(ref state) % (uint)list.Count);
						float num13 = array3[num12] * Mathf.Lerp(0.85f, 1.25f, Next01(ref state));
						float yawDegrees = Next01(ref state) * 360f;
						list2.Add(new ProceduralNaturePlacement(num12, new Vector3(num8, -8f + data.GetInterpolatedHeight(num10, num11), num9), GetGrassSurfaceRotation(data, num10, num11, yawDegrees), new Vector3(num13 * 1.35f, num13, num13 * 1.35f)));
					}
				}
			}
			DestroyGeneratedRoot(ref runtimeGrassRoot);
			runtimeGrassRoot = new GameObject("Runtime PureNature Mountains Grass");
			runtimeGrassRoot.transform.SetParent(base.transform, worldPositionStays: false);
			ProceduralNatureRenderer proceduralNatureRenderer = runtimeGrassRoot.AddComponent<ProceduralNatureRenderer>();
			proceduralNatureRenderer.ConfigureMaximumDrawDistance(GrassDrawDistance);
			proceduralNatureRenderer.Configure(list, list2, 224f, 32f, ActiveBiome, grass: true);
		}

		private static Quaternion GetGrassSurfaceRotation(TerrainData data, float u, float v, float yawDegrees)
		{
			Quaternion quaternion = Quaternion.AngleAxis(yawDegrees, Vector3.up);
			if (data == null)
			{
				return quaternion;
			}
			Vector3 interpolatedNormal = data.GetInterpolatedNormal(Mathf.Clamp01(u), Mathf.Clamp01(v));
			if (interpolatedNormal.sqrMagnitude < 1E-06f || !float.IsFinite(interpolatedNormal.x) || !float.IsFinite(interpolatedNormal.y) || !float.IsFinite(interpolatedNormal.z))
			{
				return quaternion;
			}
			interpolatedNormal.Normalize();
			return Quaternion.FromToRotation(Vector3.up, interpolatedNormal) * quaternion;
		}

		internal static float MeasurePlantedHeight(GameObject prefab)
		{
			if (prefab == null)
			{
				return 0f;
			}
			float num = 0f;
			MeshFilter[] componentsInChildren = prefab.GetComponentsInChildren<MeshFilter>(includeInactive: true);
			foreach (MeshFilter meshFilter in componentsInChildren)
			{
				Mesh mesh = ((meshFilter != null) ? meshFilter.sharedMesh : null);
				if (!(mesh == null))
				{
					Matrix4x4 matrix4x = prefab.transform.worldToLocalMatrix * meshFilter.transform.localToWorldMatrix;
					Bounds bounds = mesh.bounds;
					for (int j = 0; j < 8; j++)
					{
						Vector3 point = new Vector3(((j & 1) == 0) ? bounds.min.x : bounds.max.x, ((j & 2) == 0) ? bounds.min.y : bounds.max.y, ((j & 4) == 0) ? bounds.min.z : bounds.max.z);
						num = Mathf.Max(num, matrix4x.MultiplyPoint3x4(point).y);
					}
				}
			}
			return num;
		}

		private bool IsNaturePositionAllowed(float worldX, float worldZ, float u, float v, TerrainData data)
		{
			Vector2 vector = new Vector2(worldX, worldZ);
			float num = ((generationSettings != null) ? generationSettings.TowerNatureClearingRadius : 16f);
			float num2 = ((generationSettings != null) ? generationSettings.VanNatureClearingRadius : 40f);
			float num3 = Mathf.Lerp(0.86f, 1.08f, Mathf.PerlinNoise(worldX * 0.055f + 11.7f, worldZ * 0.055f + 4.3f));
			if (Vector2.Distance(vector, ActiveRecipe.TowerPosition) < num * num3)
			{
				return false;
			}
			if (Vector2.Distance(vector, ActiveRecipe.VanPosition) < num2)
			{
				return false;
			}
			if (hasCampfireClearing && Vector2.Distance(vector, campfireClearingCenter) < 7.5f)
			{
				return false;
			}
			for (int i = 0; i < shedClearings.Count; i++)
			{
				if (Vector2.Distance(vector, shedClearings[i]) < 10f)
				{
					return false;
				}
			}
			if (IsInsideDeliveryZone(vector, 6f))
			{
				return false;
			}
			Vector2 heroLandformDirection = GetHeroLandformDirection(ActiveRecipe.ContentSeed);
			Vector2 start = ActiveRecipe.TowerPosition - heroLandformDirection * 58f;
			Vector2 end = ActiveRecipe.TowerPosition + heroLandformDirection * 52f;
			if (DistanceToSegment(vector, start, end) < 4.2f)
			{
				return false;
			}
			Vector2 vector2 = new Vector2(0f - heroLandformDirection.y, heroLandformDirection.x);
			Vector2 start2 = ActiveRecipe.TowerPosition - heroLandformDirection * 52f + vector2 * 7f;
			if (DistanceToSegment(vector, start2, ActiveRecipe.TowerPosition) < 3.8f)
			{
				return false;
			}
			Vector2 vector3 = ActiveRecipe.TowerPosition - ActiveRecipe.VanPosition;
			if (vector3.sqrMagnitude > 4f)
			{
				if (DistanceToSegment(vector, ActiveRecipe.VanPosition, ActiveRecipe.TowerPosition) < 7f)
				{
					return false;
				}
				vector3.Normalize();
				Vector2 vector4 = new Vector2(0f - vector3.y, vector3.x);
				Vector2 start3 = Vector2.Lerp(ActiveRecipe.VanPosition, ActiveRecipe.TowerPosition, 0.52f) + vector3 * -3f + vector4 * 40f;
				if (DistanceToSegment(vector, start3, ActiveRecipe.TowerPosition) < 6f)
				{
					return false;
				}
			}
			if (112f - Mathf.Max(Mathf.Abs(worldX), Mathf.Abs(worldZ)) < 3f)
			{
				return false;
			}
			return data.GetSteepness(u, v) < 42f;
		}

		private bool IsNatureBlockedBySand(float[,,] paintedMaps, int paintedResolution, float u, float v, float clearance = 3.4f)
		{
			if (paintedMaps == null)
			{
				return false;
			}
			if (IsSandPaintedAt(paintedMaps, paintedResolution, u, v, 0.12f))
			{
				return true;
			}
			float num = clearance / 224f;
			float num2 = num * 0.55f;
			for (int i = 0; i < 8; i++)
			{
				float f = (float)i * (MathF.PI / 4f);
				float num3 = Mathf.Cos(f);
				float num4 = Mathf.Sin(f);
				if (IsSandPaintedAt(paintedMaps, paintedResolution, u + num3 * num, v + num4 * num, 0.12f))
				{
					return true;
				}
				if (IsSandPaintedAt(paintedMaps, paintedResolution, u + num3 * num2, v + num4 * num2, 0.12f))
				{
					return true;
				}
			}
			return false;
		}

		private bool IsSandPaintedAt(float[,,] paintedMaps, int paintedResolution, float u, float v, float threshold)
		{
			int num = Mathf.Clamp(Mathf.RoundToInt(u * (float)(paintedResolution - 1)), 0, paintedResolution - 1);
			int num2 = Mathf.Clamp(Mathf.RoundToInt(v * (float)(paintedResolution - 1)), 0, paintedResolution - 1);
			return paintedMaps[num2, num, sandPourLayerIndex] > threshold;
		}

		private bool IsGrassPositionAllowed(float worldX, float worldZ, float u, float v, TerrainData data)
		{
			Vector2 a = new Vector2(worldX, worldZ);
			float num = ((generationSettings != null) ? generationSettings.TowerGrassClearingRadius : 7f);
			float num2 = ((generationSettings != null) ? generationSettings.VanGrassClearingRadius : 8f);
			if (Vector2.Distance(a, ActiveRecipe.TowerPosition) < num)
			{
				return false;
			}
			if (Vector2.Distance(a, ActiveRecipe.VanPosition) < num2)
			{
				return false;
			}
			for (int i = 0; i < shedClearings.Count; i++)
			{
				if (Vector2.Distance(a, shedClearings[i]) < 5.5f)
				{
					return false;
				}
			}
			if (hasDropZoneMark && EvaluateDropMark(worldX, worldZ) > 0.22f)
			{
				return false;
			}
			if (112f - Mathf.Max(Mathf.Abs(worldX), Mathf.Abs(worldZ)) >= 2f)
			{
				return data.GetSteepness(u, v) < 24f;
			}
			return false;
		}

		private bool IsInsideDeliveryZone(Vector2 worldPoint, float margin)
		{
			Vector2 zoneCenter = (hasDropZoneMark ? dropZoneMarkCenter : (ActiveRecipe.VanPosition + RotateVanLocalXZ(new Vector2(18f, 0f), ActiveRecipe.VanYaw)));
			return IsInsideDeliveryZone(worldPoint, zoneCenter, ActiveRecipe.VanYaw, margin);
		}

		public static bool IsInsideDeliveryZone(Vector2 worldPoint, Vector2 zoneCenter, float vanYaw, float margin)
		{
			Vector2 vector = worldPoint - zoneCenter;
			float f = vanYaw * (MathF.PI / 180f);
			float num = Mathf.Cos(f);
			float num2 = Mathf.Sin(f);
			Vector2 vector2 = new Vector2(vector.x * num - vector.y * num2, vector.x * num2 + vector.y * num);
			float num3 = 15f + Mathf.Max(0f, margin);
			if (Mathf.Abs(vector2.x) < num3)
			{
				return Mathf.Abs(vector2.y) < num3;
			}
			return false;
		}

		private static Vector2 RotateVanLocalXZ(Vector2 local, float vanYaw)
		{
			Vector3 vector = Quaternion.Euler(0f, vanYaw, 0f) * new Vector3(local.x, 0f, local.y);
			return new Vector2(vector.x, vector.z);
		}

		private void ApplyAtmosphere()
		{
			if (ActiveBiome == null)
			{
				return;
			}
			ApplyAtmosphereLighting(ActiveBiome, generationSettings);
			ApplyCalmWindGlobals();
			Light[] array = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				if (!(array[i] == null) && array[i].type == LightType.Directional && !(array[i].gameObject.scene.handle != base.gameObject.scene.handle))
				{
					array[i].color = ((generationSettings != null) ? generationSettings.SunlightColor : new Color(1f, 0.79f, 0.61f));
					array[i].intensity = ((generationSettings != null) ? generationSettings.SunlightIntensity : 1.86f);
					array[i].shadows = LightShadows.Soft;
					array[i].shadowStrength = ((generationSettings != null) ? generationSettings.SunlightShadowStrength : 0.58f);
					break;
				}
			}
			ConfigureFarmSky();
			ApplyPaintedMaterialOverrides();
		}

		private static void ApplyAtmosphereLighting(ProceduralBiomeProfile ActiveBiome, ProceduralCampaignSettings generationSettings)
		{
			RenderSettings.ambientMode = AmbientMode.Trilight;
			RenderSettings.ambientSkyColor = ActiveBiome.SkyColor;
			RenderSettings.ambientEquatorColor = ActiveBiome.HorizonColor;
			RenderSettings.ambientGroundColor = ActiveBiome.GroundColor;
			RenderSettings.ambientIntensity = ((generationSettings != null) ? generationSettings.AmbientIntensity : 0.84f);
			RenderSettings.reflectionIntensity = ((generationSettings != null) ? generationSettings.ReflectionIntensity : 0.38f);
			RenderSettings.fog = true;
			RenderSettings.fogMode = FogMode.Linear;
			RenderSettings.fogColor = ActiveBiome.FogColor;
			RenderSettings.fogStartDistance = ((generationSettings != null) ? generationSettings.FogStartDistance : 78f);
			RenderSettings.fogEndDistance = ((generationSettings != null) ? generationSettings.FogEndDistance : 270f);
		}

		private void ConfigureFarmSky()
		{
			IndependentFarmSky.Configure(gameObject, ActiveBiome);
		}
		private void ApplyCalmWindGlobals()
		{
			float t = (ActiveRecipe.HasWind ? Mathf.Clamp01(Mathf.InverseLerp(0.55f, 1.45f, ActiveRecipe.WindAcceleration)) : 0f);
			Shader.SetGlobalFloat("WindSpeed", Mathf.Lerp(0.55f, 0.95f, t));
			Shader.SetGlobalFloat("WindPower", Mathf.Lerp(0.35f, 0.58f, t));
			Shader.SetGlobalFloat("WindBurstsSpeed", Mathf.Lerp(2.5f, 3.4f, t));
			Shader.SetGlobalFloat("WindBurstsScale", 8f);
			Shader.SetGlobalFloat("WindBurstsPower", Mathf.Lerp(0.12f, 0.23f, t));
			Shader.SetGlobalFloat("MicroSpeed", Mathf.Lerp(0.7f, 0.95f, t));
			Shader.SetGlobalFloat("MicroPower", Mathf.Lerp(0.05f, 0.08f, t));
			Shader.SetGlobalFloat("MicroFrequency", 2.5f);
		}

		internal static float DayCloudAmount(float night)
		{
			return 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(night / 0.12f));
		}

		private void BuildWorldEdge()
		{
			DestroyGeneratedRoot(ref worldEdgeRoot);
			worldEdgeRoot = new GameObject("World Edge");
			worldEdgeRoot.transform.SetParent(base.transform, worldPositionStays: false);
			worldEdgeRoot.transform.position = Vector3.zero;
			worldEdgeRoot.transform.rotation = Quaternion.identity;
			float num = 112f - 12f;
			float num2 = 72f;
			float y = -8f + num2 * 0.5f;
			float num3 = 232f;
			CreateEdgeWall("Edge Wall +X", new Vector3(num + 2f, y, 0f), new Vector3(4f, num2, num3));
			CreateEdgeWall("Edge Wall -X", new Vector3(0f - num - 2f, y, 0f), new Vector3(4f, num2, num3));
			CreateEdgeWall("Edge Wall +Z", new Vector3(0f, y, num + 2f), new Vector3(num3, num2, 4f));
			CreateEdgeWall("Edge Wall -Z", new Vector3(0f, y, 0f - num - 2f), new Vector3(num3, num2, 4f));
			ConfigureDistanceFog(num);
		}

		private void CreateEdgeWall(string wallName, Vector3 center, Vector3 size)
		{
			GameObject obj = new GameObject(wallName);
			obj.transform.SetParent(worldEdgeRoot.transform, worldPositionStays: false);
			obj.transform.localPosition = center;
			obj.AddComponent<BoxCollider>().size = size;
		}

		private void ConfigureAuthoredWorldEdgePresentation()
		{
			Transform transform = WorldEdgeRoot;
			if (transform == null)
			{
				return;
			}
			AuthoredFenceBoundary.RetireInteriorWalls(transform);
			float num = float.PositiveInfinity;
			Transform[] componentsInChildren = transform.GetComponentsInChildren<Transform>(includeInactive: true);
			foreach (Transform transform2 in componentsInChildren)
			{
				if (transform2 == null)
				{
					continue;
				}
				if (transform2.name.StartsWith("Fog Curtain", StringComparison.Ordinal))
				{
					Renderer component = transform2.GetComponent<Renderer>();
					if (component != null)
					{
						component.enabled = false;
					}
				}
				else if (transform2.name.StartsWith("Edge Wall", StringComparison.Ordinal))
				{
					Vector3 position = transform2.position;
					num = Mathf.Min(num, Mathf.Max(Mathf.Abs(position.x), Mathf.Abs(position.z)));
				}
			}
			if (!float.IsFinite(num))
			{
				num = 102f;
			}
			ConfigureDistanceFog(num);
		}

		private void ConfigureDistanceFog(float wallDistance)
		{
			RenderSettings.fog = true;
			RenderSettings.fogMode = FogMode.Linear;
			if (ActiveBiome != null)
			{
				RenderSettings.fogColor = ActiveBiome.FogColor;
			}
			RenderSettings.fogStartDistance = Mathf.Max(20f, wallDistance - 34f);
			RenderSettings.fogEndDistance = wallDistance + 18f;
		}

		private void ApplyPaintedMaterialOverrides()
		{
			Renderer[] array = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			MaterialPropertyBlock materialPropertyBlock = new MaterialPropertyBlock();
			foreach (Renderer renderer in array)
			{
				if (renderer == null || renderer.gameObject.scene != base.gameObject.scene)
				{
					continue;
				}
				Material[] sharedMaterials = renderer.sharedMaterials;
				bool flag = false;
				bool flag2 = false;
				bool flag3 = false;
				bool flag4 = false;
				bool flag5 = false;
				foreach (Material material in sharedMaterials)
				{
					if (material != null && material.shader != null && string.Equals(material.shader.name, "Needle in a Haystack/Stylized PBR Lit", StringComparison.Ordinal))
					{
						flag = true;
						flag2 |= material.name.IndexOf("TowerSteel", StringComparison.OrdinalIgnoreCase) >= 0;
						flag3 |= material.name.IndexOf("Environment_Building", StringComparison.OrdinalIgnoreCase) >= 0;
						flag4 |= material.name.IndexOf("Environment_DarkMetal", StringComparison.OrdinalIgnoreCase) >= 0;
						flag5 |= material.name.IndexOf("Environment_Hazard", StringComparison.OrdinalIgnoreCase) >= 0;
					}
				}
				if (flag)
				{
					renderer.GetPropertyBlock(materialPropertyBlock);
					materialPropertyBlock.SetFloat("_BandThreshold", 0.42f);
					materialPropertyBlock.SetFloat("_BandSoftness", 0.12f);
					materialPropertyBlock.SetColor("_ShadowTint", new Color(0.48f, 0.68f, 0.76f, 1f));
					materialPropertyBlock.SetColor("_HighlightTint", new Color(1.12f, 0.94f, 0.72f, 1f));
					materialPropertyBlock.SetFloat("_IndirectFloor", (flag2 | flag4) ? 0.42f : 0.32f);
					materialPropertyBlock.SetColor("_UpwardTint", new Color(0.82f, 0.94f, 1.04f, 1f));
					materialPropertyBlock.SetFloat("_UpwardStrength", 0.1f);
					materialPropertyBlock.SetFloat("_WorldVariationScale", flag3 ? 0.07f : 0.11f);
					materialPropertyBlock.SetFloat("_WorldVariationStrength", flag3 ? 0.26f : 0.16f);
					if (flag2)
					{
						string text = renderer.gameObject.name;
						Color value = ((text.IndexOf("Platform", StringComparison.OrdinalIgnoreCase) >= 0) ? new Color(0.6f, 0.55f, 0.45f, 1f) : ((text.IndexOf("Antenna", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("Front Brace 2A", StringComparison.OrdinalIgnoreCase) >= 0) ? new Color(0.76f, 0.58f, 0.26f, 1f) : ((text.IndexOf("Brace", StringComparison.OrdinalIgnoreCase) >= 0) ? new Color(0.37f, 0.47f, 0.54f, 1f) : new Color(0.46f, 0.54f, 0.6f, 1f))));
						materialPropertyBlock.SetColor("_BaseColor", value);
						materialPropertyBlock.SetFloat("_Metallic", 0.14f);
						materialPropertyBlock.SetFloat("_Smoothness", 0.26f);
					}
					else if (flag3)
					{
						materialPropertyBlock.SetColor("_BaseColor", new Color(0.78f, 0.72f, 0.6f, 1f));
						materialPropertyBlock.SetFloat("_Metallic", 0.02f);
						materialPropertyBlock.SetFloat("_Smoothness", 0.22f);
					}
					else if (flag4)
					{
						materialPropertyBlock.SetColor("_BaseColor", new Color(0.34f, 0.41f, 0.46f, 1f));
						materialPropertyBlock.SetFloat("_Metallic", 0.12f);
						materialPropertyBlock.SetFloat("_Smoothness", 0.24f);
					}
					else if (flag5)
					{
						materialPropertyBlock.SetColor("_BaseColor", new Color(0.88f, 0.58f, 0.18f, 1f));
						materialPropertyBlock.SetFloat("_Metallic", 0.04f);
						materialPropertyBlock.SetFloat("_Smoothness", 0.3f);
					}
					renderer.SetPropertyBlock(materialPropertyBlock);
					materialPropertyBlock.Clear();
				}
			}
		}

		private void ApplyAmbience()
		{
			if (!(ambientSource == null))
			{
				AudioClip audioClip = ActiveBiome?.AmbientClip;
				if (ambientSource.clip != audioClip)
				{
					ambientSource.Stop();
					ambientSource.clip = global::RecoveryAudio.Resolve(audioClip);
				}
				ambientSource.loop = true;
				ambientSource.playOnAwake = false;
				ambientSource.spatialBlend = 0f;
				ambientSource.panStereo = 0f;
				ambientSource.dopplerLevel = 0f;
				ambientSource.spatialize = false;
				ambientSource.spatializePostEffects = false;
				ambientSource.priority = 40;
				ambientSource.volume = 0.33264002f * Mathf.Cos(ambienceNightMix * (MathF.PI / 2f));
				if (audioClip != null && Application.isPlaying)
				{
					StartLoopOnce(ambientSource);
				}
				if (Application.isPlaying)
				{
					rainAmbientSource = EnsureWeatherAmbienceSource(rainAmbientSource, "Rain Ambience", (generationSettings != null) ? generationSettings.RainAmbience : null);
					hurricaneAmbientSource = EnsureWeatherAmbienceSource(hurricaneAmbientSource, "Hurricane Ambience", (generationSettings != null) ? generationSettings.HurricaneAmbience : null);
					nightAmbientSource = EnsureNightAmbienceSource(nightAmbientSource, (audioClip != null) ? Resources.Load<AudioClip>("Audio/Ambience/NightAmbienceLoop") : null);
				}
			}
		}

		private void TickAmbientWeatherCrossfade()
		{
			if (ambientSource == null || ambientSource.clip == null || !Application.isPlaying)
			{
				return;
			}
			float target = (IsAmbienceListenerInsideVan() ? 0.22f : 1f);
			if (!hasSampledVanInteriorAmbience)
			{
				vanInteriorAmbienceMix = target;
				hasSampledVanInteriorAmbience = true;
			}
			else
			{
				float num = 0.78f / Mathf.Max(0.05f, 0.55f);
				vanInteriorAmbienceMix = Mathf.MoveTowards(vanInteriorAmbienceMix, target, num * Time.unscaledDeltaTime);
			}
			WeatherHazardDirector active = WeatherHazardDirector.Active;
			float num2 = 0f;
			float num3 = 0f;
			float num4 = 0f;
			if (active != null)
			{
				num3 = Mathf.Max(num3, active.CurrentRainStrength);
				num2 = Mathf.Max(num2, num3);
				if (active.CombinedStormWarningActive)
				{
					float combinedStormWarningProgress = active.CombinedStormWarningProgress01;
					num3 = Mathf.Max(num3, combinedStormWarningProgress * 0.72f);
					num4 = Mathf.Max(num4, combinedStormWarningProgress * 0.58f);
					num2 = Mathf.Max(num2, combinedStormWarningProgress * 0.72f);
				}
				if (active.CombinedStormActive)
				{
					float num5 = WeatherHazardDirector.NormalizeWindForPresentation(active.CurrentWindStrength);
					num3 = Mathf.Max(num3, active.CurrentRainStrength);
					num4 = Mathf.Max(num4, num5);
					num2 = Mathf.Max(num2, Mathf.Max(num5, active.CurrentRainStrength));
				}
			}
			TornadoAgent activeTornado = TornadoAgent.ActiveTornado;
			if (activeTornado != null && activeTornado.isActiveAndEnabled)
			{
				num2 = Mathf.Max(num2, activeTornado.PresentationStrength01);
				num3 = Mathf.Max(num3, activeTornado.PresentationStrength01);
				num4 = Mathf.Max(num4, activeTornado.PresentationStrength01);
			}
			float num6 = Mathf.Lerp(0.33264002f, 0.02f, Mathf.Clamp01(num2)) * vanInteriorAmbienceMix;
			float f = TickAmbienceNightMix() * (MathF.PI / 2f);
			float num7 = num6 * Mathf.Cos(f);
			float b = ((num7 < ambientSource.volume) ? 1.15f : 2.35f);
			float num8 = 0.33264002f / Mathf.Max(0.05f, b);
			ambientSource.volume = Mathf.MoveTowards(ambientSource.volume, num7, num8 * Time.unscaledDeltaTime);
			if (nightAmbientSource != null && nightAmbientSource.clip != null)
			{
				float num9 = num6 * 1f * Mathf.Sin(f);
				float b2 = ((num9 < nightAmbientSource.volume) ? 1.15f : 2.35f);
				nightAmbientSource.volume = Mathf.MoveTowards(nightAmbientSource.volume, num9, 0.33264002f / Mathf.Max(0.05f, b2) * Time.unscaledDeltaTime);
			}
			TickWeatherAmbienceSource(rainAmbientSource, 0.18f * Mathf.Clamp01(num3) * vanInteriorAmbienceMix);
			TickWeatherAmbienceSource(hurricaneAmbientSource, 0.12f * Mathf.Clamp01(num4) * vanInteriorAmbienceMix);
		}

		private bool IsAmbienceListenerInsideVan()
		{
			if (ambienceListener == null || !ambienceListener.gameObject.activeInHierarchy || Time.unscaledTime >= nextAmbienceListenerRefreshAt)
			{
				ambienceListener = null;
				AudioListener[] array = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
				foreach (AudioListener audioListener in array)
				{
					if (!(audioListener == null) && audioListener.isActiveAndEnabled)
					{
						ambienceListener = audioListener.transform;
						break;
					}
				}
				if (ambienceListener == null && Camera.main != null)
				{
					ambienceListener = Camera.main.transform;
				}
				nextAmbienceListenerRefreshAt = Time.unscaledTime + 0.75f;
			}
			Transform vanTransform = ((CampaignVanHub.Active != null) ? CampaignVanHub.Active.transform : vanRoot);
			if (ambienceListener != null)
			{
				return WorldAtmospherePolish.IsInsideVan(vanTransform, ambienceListener.position);
			}
			return false;
		}

		private AudioSource EnsureWeatherAmbienceSource(AudioSource source, string sourceName, AudioClip clip)
		{
			if (clip == null)
			{
				return source;
			}
			if (source == null)
			{
				Transform transform = base.transform.Find(sourceName);
				if (transform != null)
				{
					source = transform.GetComponent<AudioSource>();
				}
			}
			if (source == null)
			{
				GameObject obj = new GameObject(sourceName);
				obj.transform.SetParent(base.transform, worldPositionStays: false);
				source = obj.AddComponent<AudioSource>();
			}
			source.clip = global::RecoveryAudio.Resolve(clip);
			source.loop = true;
			source.playOnAwake = false;
			source.spatialBlend = 0f;
			source.panStereo = 0f;
			source.spread = 0f;
			source.dopplerLevel = 0f;
			source.spatialize = false;
			source.spatializePostEffects = false;
			source.priority = 32;
			GameplaySfxLibrary gameplaySfxLibrary = GameplaySfxLibrary.ResolveActiveLibrary();
			if (gameplaySfxLibrary != null)
			{
				source.outputAudioMixerGroup = gameplaySfxLibrary.AmbienceOutput;
			}
			source.volume = 0f;
			StartLoopOnce(source);
			return source;
		}

		private AudioSource EnsureNightAmbienceSource(AudioSource source, AudioClip clip)
		{
			if (source == null)
			{
				Transform transform = base.transform.Find("Night Ambience");
				if (transform != null)
				{
					source = transform.GetComponent<AudioSource>();
				}
			}
			if (clip == null)
			{
				if (source != null)
				{
					source.Stop();
					source.clip = global::RecoveryAudio.Resolve(null);
				}
				return source;
			}
			if (source == null)
			{
				GameObject obj = new GameObject("Night Ambience");
				obj.transform.SetParent(base.transform, worldPositionStays: false);
				source = obj.AddComponent<AudioSource>();
			}
			if (source.clip != clip)
			{
				source.Stop();
				source.clip = global::RecoveryAudio.Resolve(clip);
				source.volume = 0f;
			}
			source.loop = true;
			source.playOnAwake = false;
			source.spatialBlend = 0f;
			source.panStereo = 0f;
			source.dopplerLevel = 0f;
			source.spatialize = false;
			source.spatializePostEffects = false;
			source.priority = ambientSource.priority;
			source.outputAudioMixerGroup = ambientSource.outputAudioMixerGroup;
			StartLoopOnce(source);
			return source;
		}

		private float TickAmbienceNightMix()
		{
			float target = ((nightAmbientSource != null && nightAmbientSource.clip != null) ? Mathf.Clamp01(CurrentNightAmount) : 0f);
			ambienceNightMix = Mathf.MoveTowards(ambienceNightMix, target, Time.unscaledDeltaTime / 4f);
			return ambienceNightMix;
		}

		private static void StartLoopOnce(AudioSource ambientSource)
		{
			if (!ambientSource.isPlaying)
			{
				ambientSource.Play();
			}
		}

		private static void TickWeatherAmbienceSource(AudioSource source, float targetVolume)
		{
			if (!(source == null) && !(source.clip == null))
			{
				float num = GameplaySfxPlayback.ResolveSfxVolume(targetVolume);
				float b = ((num > source.volume) ? 2.35f : 1.15f);
				float num2 = Mathf.Max(0.18f, 0.12f);
				source.volume = Mathf.MoveTowards(source.volume, num, num2 / Mathf.Max(0.05f, b) * Time.unscaledDeltaTime);
			}
		}

		private static float Flatten(float source, float x, float z, Vector2 center, float radius, float feather)
		{
			float num = Vector2.Distance(new Vector2(x, z), center);
			if (num <= radius)
			{
				return 0f;
			}
			if (num >= radius + feather)
			{
				return source;
			}
			float t = Mathf.SmoothStep(0f, 1f, (num - radius) / feather);
			return Mathf.Lerp(0f, source, t);
		}

		private static float FlattenTo(float source, float x, float z, Vector2 center, float radius, float feather, float target)
		{
			float num = Vector2.Distance(new Vector2(x, z), center);
			if (num <= radius)
			{
				return target;
			}
			if (num >= radius + feather)
			{
				return source;
			}
			float t = Mathf.SmoothStep(0f, 1f, (num - radius) / feather);
			return Mathf.Lerp(target, source, t);
		}

		private static Vector2 Rotate(Vector2 direction, float degrees)
		{
			float f = degrees * (MathF.PI / 180f);
			float num = Mathf.Cos(f);
			float num2 = Mathf.Sin(f);
			return new Vector2(direction.x * num - direction.y * num2, direction.x * num2 + direction.y * num);
		}

		private static float EvaluateLandformLobe(Vector2 point, Vector2 direction, float halfExtent, float amplitude, float tangentRadius, float depthRadius)
		{
			Vector2 vector = direction * (halfExtent + 8f);
			Vector2 lhs = point - vector;
			Vector2 rhs = new Vector2(0f - direction.y, direction.x);
			float num = Vector2.Dot(lhs, rhs) / tangentRadius;
			float num2 = Vector2.Dot(lhs, direction) / depthRadius;
			return amplitude * Mathf.Exp(-0.5f * (num * num + num2 * num2));
		}

		private static float EvaluateNaturalRidgeShoulder(Vector2 point, Vector2 towerPosition, Vector2 heroDirection, float lateralOffset, float amplitude, uint variationSeed)
		{
			Vector2 lhs = point - towerPosition;
			Vector2 rhs = new Vector2(0f - heroDirection.y, heroDirection.x);
			float num = (Vector2.Dot(lhs, heroDirection) - 43f) / 31f;
			float num2 = (Vector2.Dot(lhs, rhs) - lateralOffset) / 23f;
			float num3 = Mathf.Exp(-0.5f * (num * num + num2 * num2));
			float num4 = (float)(variationSeed & 0xFFFF) * 0.0037f + 5.3f;
			float num5 = (float)((variationSeed >> 16) & 0xFFFF) * 0.0043f + 29.9f;
			float t = Mathf.PerlinNoise(num4 + point.x * 0.018f, num5 + point.y * 0.018f);
			return amplitude * num3 * Mathf.Lerp(0.76f, 1.08f, t);
		}

		private static float SmoothThreshold(float value, float minimum, float maximum)
		{
			return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(minimum, maximum, value));
		}

		private static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
		{
			Vector2 vector = end - start;
			float sqrMagnitude = vector.sqrMagnitude;
			if (sqrMagnitude <= 0.0001f)
			{
				return Vector2.Distance(point, start);
			}
			float num = Mathf.Clamp01(Vector2.Dot(point - start, vector) / sqrMagnitude);
			return Vector2.Distance(point, start + vector * num);
		}

		private static uint NextUInt(ref uint state)
		{
			state ^= state << 13;
			state ^= state >> 17;
			state ^= state << 5;
			if (state == 0)
			{
				state = 1831565813u;
			}
			return state;
		}

		private static float Next01(ref uint state)
		{
			return (float)(NextUInt(ref state) & 0xFFFFFF) / 16777215f;
		}

		private static uint Mix(uint value)
		{
			value ^= value >> 16;
			value *= 2146121005;
			value ^= value >> 15;
			value *= 2221713035u;
			value ^= value >> 16;
			if (value != 0)
			{
				return value;
			}
			return 2738958700u;
		}
	}
}

