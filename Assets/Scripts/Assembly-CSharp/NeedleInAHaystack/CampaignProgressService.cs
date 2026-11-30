using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using Unity.Profiling;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class CampaignProgressService : MonoBehaviour, ICampaignRunStateService
	{
		private sealed class NeedleAutosaveJob
		{
			public CampaignSaveSlotsData Snapshot;

			public ICampaignSaveSlotsStore Store;

			public long ReservedRevision;

			public int Epoch;
		}

		private readonly struct NeedleAutosaveResult
		{
			public NeedleAutosaveJob Job { get; }

			public bool Saved { get; }

			public bool Superseded { get; }

			public string Error { get; }

			public double ElapsedMilliseconds { get; }

			public NeedleAutosaveResult(NeedleAutosaveJob job, bool saved, bool superseded, string error, double elapsedMilliseconds)
			{
				Job = job;
				Saved = saved;
				Superseded = superseded;
				Error = error ?? string.Empty;
				ElapsedMilliseconds = elapsedMilliseconds;
			}
		}

		private sealed class UnavailableCampaignSaveSlotsStore : ICampaignSaveSlotsStore
		{
			private readonly Exception error;

			public UnavailableCampaignSaveSlotsStore(Exception error)
			{
				this.error = error;
			}

			public CampaignSaveSlotsData Load()
			{
				throw new IOException(error.Message, error);
			}

			public void Save(CampaignSaveSlotsData data)
			{
				throw new IOException(error.Message, error);
			}

			public void Delete()
			{
				throw new IOException(error.Message, error);
			}
		}

		private sealed class TransientCampaignSaveSlotsStore : ICampaignSaveSlotsStore
		{
			private CampaignSaveSlotsData snapshot;

			public CampaignSaveSlotsData Load()
			{
				return Clone(snapshot);
			}

			public void Save(CampaignSaveSlotsData data)
			{
				snapshot = Clone(data) ?? throw new ArgumentNullException("data");
			}

			public void Delete()
			{
				snapshot = null;
			}

			private static CampaignSaveSlotsData Clone(CampaignSaveSlotsData data)
			{
				return data?.CloneManaged();
			}
		}

		public const int SlotCount = 50;

		public const int NewSaveSlotCount = 50;

		public const int CurrentGenerationVersion = 1;

		[SerializeField]
		private CampaignDefinition campaign;

		[SerializeField]
		private string saveFileName = "campaign-save-slots.json";

		[SerializeField]
		private bool persistAcrossScenes = true;

		private ICampaignSaveSlotsStore saveStore;

		private CampaignSaveSlotsData slotsData;

		private CampaignSaveSlotsData lastDurableSlotsData;

		private bool isTransientSmokeRun;

		private bool diagnosticAutosaveToFile;

		private ICampaignSaveSlotsStore competitivePreviousStore;

		private CampaignSaveSlotsData competitivePreviousSlots;

		private CampaignSaveSlotsData competitivePreviousDurable;

		private bool persistenceAvailable = true;

		private int developerPreviewLevelIndex = -1;

		private int developerPreviewPreviousLevelIndex = -1;

		private readonly object saveIoGate = new object();

		private Task<NeedleAutosaveResult> needleAutosaveTask;

		private NeedleAutosaveJob coalescedNeedleAutosave;

		private long reservedPersistenceRevision;

		private long latestSynchronousPersistenceRevision;

		private int persistenceEpoch;

		private int queuedNeedleAutosaveCount;

		private int completedNeedleAutosaveCount;

		private int coalescedNeedleAutosaveCount;

		private double lastNeedleAutosaveMilliseconds;

		private int synchronousWritesInFlight;

		private bool transientDuckUnlocked;

		internal const string ServerSaveFileName = "server-farm.json";

		private float pendingPlaytimeSeconds;

		private float nextPlaytimeFlushAt;

		private static readonly ProfilerMarker DetachAutosaveMarker = new ProfilerMarker("Needle.Save.DetachClone");

		private string backupRestoreNoticePath;

		private string backupRestoreNoticeShownFor;

		private DateTime backupRestoreNoticeUtc;

		public EndlessRegrowSpeed ActiveEndlessRegrowSpeed => EndlessRegrowSpeeds.Normalize(ActiveSlot?.endlessRegrowSpeed ?? 0);

		public bool IsCompetitiveMemoryRun => competitivePreviousStore != null;

		public static CampaignProgressService Instance { get; private set; }

		public CampaignDefinition Campaign => campaign;

		public bool IsTransientSmokeRun => isTransientSmokeRun;

		public int SelectedSlotIndex => slotsData?.selectedSlotIndex ?? (-1);

		public bool HasSelectedSlot
		{
			get
			{
				if (SelectedSlotIndex >= 0)
				{
					return SelectedSlotIndex < 50;
				}
				return false;
			}
		}

		public bool SelectedSlotHasRun => ActiveSlot?.occupied ?? false;

		public bool SelectedStartsInFreePlay
		{
			get
			{
				if (NeedleFreePlayPolicy.Enabled)
				{
					return ActiveSlot?.startsInFreePlay ?? false;
				}
				return false;
			}
		}

		public bool SelectedPhysicsHaystack => ActiveSlot?.physicsHaystack ?? false;

		internal bool SelectedDelaysCampaignNeedle
		{
			get
			{
				CampaignSaveData activeSlot = ActiveSlot;
				if (activeSlot == null || !activeSlot.delayCampaignNeedle)
				{
					CampaignSaveData activeSlot2 = ActiveSlot;
					if (activeSlot2 == null)
					{
						return false;
					}
					return activeSlot2.needleRun?.needleSpawnAtRemovedPermille > 0;
				}
				return true;
			}
		}

		public bool IsImpossibleModeUnlocked
		{
			get
			{
				if (NeedleMapPolicy.FullGameOptions)
				{
					return HasPreviouslyCompletedCampaign();
				}
				return false;
			}
		}

		public bool IsSelectedSaveCompleted
		{
			get
			{
				CampaignSaveData activeSlot = ActiveSlot;
				if (activeSlot != null && activeSlot.occupied)
				{
					return ActiveSlot.completed;
				}
				return false;
			}
		}

		public bool IsDeveloperPreviewActive => developerPreviewLevelIndex >= 0;

		public int HighestUnlockedLevelIndex => ActiveSlot?.highestUnlockedLevelIndex ?? (-1);

		public int CurrentLevelIndex
		{
			get
			{
				if (developerPreviewLevelIndex < 0)
				{
					return ActiveSlot?.currentLevelIndex ?? (-1);
				}
				return developerPreviewLevelIndex;
			}
		}

		public int ResumeLevelIndex
		{
			get
			{
				if (ActiveSlot != null && (!ActiveSlot.completed || NeedleFreePlayPolicy.CanContinue(ActiveSlot)))
				{
					if (ActiveSlot.pendingDestinationLevelIndex < 0)
					{
						return ActiveSlot.currentLevelIndex;
					}
					return ActiveSlot.pendingDestinationLevelIndex;
				}
				return -1;
			}
		}

		public int Money => Math.Max(0, ActiveSlot?.money ?? 0);

		public int ActiveStreamerAvatar => ActiveSlot is { occupied: true } slot ? ResolveStreamerAvatar(slot) : 0;

		private static int ResolveStreamerAvatar(CampaignSaveData slot)
		{
            if (slot.streamerAvatar >= 1 && slot.streamerAvatar <= 8) return slot.streamerAvatar;
            uint seed = unchecked((uint)slot.runSeed);
            seed ^= seed >> 16;
            seed = unchecked(seed * 0x7feb352du);
            seed ^= seed >> 15;
            return slot.streamerAvatar = (int)(seed & 7) + 1;
        }

        internal int ActiveSkyPalette => ActiveSlot?.skyPalette ?? 0;
        public int ActiveRunSeed => ActiveSlot?.runSeed ?? 0;

		internal double ActiveWeatherTimelineStartSeconds => ActiveSlot?.weatherTimelineStartSeconds ?? 0.0;

		public int ActiveGenerationVersion => Math.Max(1, ActiveSlot?.generationVersion ?? 1);

		public SearchPileMode ActivePileMode => SearchPileModes.Normalize(ActiveSlot?.searchPileMode ?? 0);

		public bool ActiveNeedleStack
		{
			get
			{
				CampaignSaveData activeSlot = ActiveSlot;
				if (activeSlot != null)
				{
					return NeedleStackRules.IsNeedleStackSlot(activeSlot.searchPileMode, activeSlot.physicsHaystack);
				}
				return false;
			}
		}

		public SearchPileMode ActiveGameplayPileMode
		{
			get
			{
				if (!ActiveNeedleStack)
				{
					return ActivePileMode;
				}
				return SearchPileMode.NeedleInHay;
			}
		}

		public bool IsDuckLevelUnlocked
		{
			get
			{
				if (isTransientSmokeRun)
				{
					return transientDuckUnlocked;
				}
				if (SearchLevelUnlocks.DuckUnlocked)
				{
					return true;
				}
				if (slotsData?.slots != null)
				{
					foreach (CampaignSaveData slot in slotsData.slots)
					{
						if (slot != null && slot.occupied && slot.completed && slot.searchPileMode == 0)
						{
							SearchLevelUnlocks.UnlockDucks();
							return true;
						}
					}
				}
				return false;
			}
		}

		public NeedleRunDifficulty ActiveNeedleDifficulty => NeedleRunDifficultyCatalog.NormalizeAvailable(NeedleRunDifficultyCatalog.Normalize(ActiveSlot?.needleDifficulty ?? 0));

		public NeedleMap ActiveNeedleMap => (NeedleMap)(ActiveSlot?.needleMap ?? 0);

		public bool ActiveImpossibleMode => ActiveSlot?.impossibleMode ?? false;

		public bool ActiveChillMode => ActiveSlot?.chillMode ?? false;

		public bool ActiveEndlessHaystack => ActiveSlot?.endlessHaystack ?? false;

		public bool ActiveDayNightCycle
		{
			get
			{
				CampaignSaveData activeSlot = ActiveSlot;
				if (activeSlot == null)
				{
					return true;
				}
				return !activeSlot.dayNightCycleOff;
			}
		}

		public bool ActiveStreamerMode => ActiveSlot?.streamerMode ?? false;

		public bool ActiveStreamerSave
		{
			get
			{
				CampaignSaveData activeSlot = ActiveSlot;
				if (activeSlot != null)
				{
					return StreamerEffects.ExcludesRecords(activeSlot.streamerMode, activeSlot.streamerModeUsed);
				}
				return false;
			}
		}

		public int ActiveNeedleTargetPlayerCount => NeedleHaystackPlayerScale.NormalizeSaved(ActiveSlot?.needleTargetPlayerCount ?? 4);

		public bool IsCampaignComplete
		{
			get
			{
				if (ActiveSlot?.levels != null && ActiveSlot.levels.Count > 0)
				{
					return ActiveSlot.levels.TrueForAll((CampaignLevelSaveData level) => level?.completed ?? false);
				}
				return false;
			}
		}

		public string LastPersistenceError { get; private set; } = string.Empty;

		public bool NeedleAutosaveInFlight => needleAutosaveTask != null;

		public int QueuedNeedleAutosaveCount => queuedNeedleAutosaveCount;

		public int CompletedNeedleAutosaveCount => completedNeedleAutosaveCount;

		public int CoalescedNeedleAutosaveCount => coalescedNeedleAutosaveCount;

		public double LastNeedleAutosaveMilliseconds => lastNeedleAutosaveMilliseconds;

		public bool IsDiskWriteInFlight
		{
			get
			{
				if (Volatile.Read(ref synchronousWritesInFlight) <= 0)
				{
					return needleAutosaveTask != null;
				}
				return true;
			}
		}

		private CampaignSaveData ActiveSlot
		{
			get
			{
				if (!HasSelectedSlot || slotsData?.slots == null || SelectedSlotIndex >= slotsData.slots.Count)
				{
					return null;
				}
				return slotsData.slots[SelectedSlotIndex];
			}
		}

		internal static string ServerSavePath
		{
			get
			{
				string text = RoyaleServer.Argument("-ctr-server-save-dir");
				if (string.IsNullOrWhiteSpace(text))
				{
					text = global::RecoveryIsolation.PersistentDataPath;
				}
				return Path.Combine(text.Trim(), "server-farm.json");
			}
		}

		public bool SelectedIsCompetitive => ActiveSlot?.competitiveMode ?? false;

		public double SelectedRunClockSeconds
		{
			get
			{
				if (ActiveSlot == null || !ActiveSlot.occupied)
				{
					return 0.0;
				}
				return Math.Max(0.0, ActiveSlot.runClockSeconds);
			}
		}

		internal static bool IsBuildSmokeRun
		{
			get
			{
				string[] commandLineArgs = Environment.GetCommandLineArgs();
				foreach (string a in commandLineArgs)
				{
					if (string.Equals(a, "-needleFarmSmokeTest", StringComparison.OrdinalIgnoreCase) || string.Equals(a, "-needleSteamStartupSmokeTest", StringComparison.OrdinalIgnoreCase))
					{
						return true;
					}
				}
				return false;
			}
		}

		internal bool HasCloudSaveConflict
		{
			get
			{
				if (saveStore is CampaignCloudSaveStore campaignCloudSaveStore)
				{
					return campaignCloudSaveStore.HasConflict;
				}
				return false;
			}
		}

		public event Action ProgressChanged;

		public event Action<CampaignLevelResult> LevelRecorded;

		public EndlessRegrowSpeed SlotEndlessRegrowSpeed(int slotIndex)
		{
			return EndlessRegrowSpeeds.Normalize(SlotAt(slotIndex)?.endlessRegrowSpeed ?? 0);
		}

		public bool TrySetSlotEndlessRegrowSpeed(int slotIndex, EndlessRegrowSpeed speed)
		{
			CampaignSaveData campaignSaveData = SlotAt(slotIndex);
			if (!CanWriteCampaign() || campaignSaveData == null || !campaignSaveData.occupied)
			{
				return false;
			}
			int num = (int)EndlessRegrowSpeeds.Normalize((int)speed);
			if (campaignSaveData.endlessRegrowSpeed == num)
			{
				return true;
			}
			campaignSaveData.endlessRegrowSpeed = num;
			return SaveAndNotify();
		}

		public static bool CanCreateInSlot(int slotIndex)
		{
			if (slotIndex >= 0)
			{
				return slotIndex < 50;
			}
			return false;
		}

		public static bool ShowSaveSlot(int slotIndex, bool occupied)
		{
			if (occupied && slotIndex >= 0)
			{
				return slotIndex < 50;
			}
			return false;
		}

		private void BeginCompetitiveMemoryRun()
		{
			CompleteNeedleAutosaveForShutdown();
			Interlocked.Increment(ref persistenceEpoch);
			coalescedNeedleAutosave = null;
			competitivePreviousStore = saveStore;
			competitivePreviousSlots = slotsData;
			competitivePreviousDurable = lastDurableSlotsData;
			saveStore = new TransientCampaignSaveSlotsStore();
			slotsData = CampaignProgression.CreateEmptySlots(campaign.CampaignId, campaign.GetOrderedLevelIds());
			lastDurableSlotsData = CloneSlotsData(slotsData);
			pendingPlaytimeSeconds = 0f;
		}

		public void EndCompetitiveMemoryRun()
		{
			if (IsCompetitiveMemoryRun)
			{
				NetworkManager singleton = NetworkManager.Singleton;
				if ((object)singleton == null || !singleton.IsListening)
				{
					CompleteNeedleAutosaveForShutdown();
					Interlocked.Increment(ref persistenceEpoch);
					coalescedNeedleAutosave = null;
					saveStore = competitivePreviousStore;
					slotsData = competitivePreviousSlots;
					lastDurableSlotsData = competitivePreviousDurable;
					competitivePreviousStore = null;
					competitivePreviousSlots = (competitivePreviousDurable = null);
					pendingPlaytimeSeconds = 0f;
					ProgressChanged?.Invoke();
				}
			}
		}

		internal bool LoadDetachedCopyForDiagnostics(string path, int slotIndex, bool autosaveToFile = false)
		{
			if (string.IsNullOrEmpty(path) || !File.Exists(path) || !IsValidSlotIndex(slotIndex))
			{
				return false;
			}
			JsonCampaignSaveSlotsStore jsonCampaignSaveSlotsStore = new JsonCampaignSaveSlotsStore(path);
			CampaignSaveSlotsData campaignSaveSlotsData = jsonCampaignSaveSlotsStore.Load();
			if (campaignSaveSlotsData == null)
			{
				return false;
			}
			Interlocked.Increment(ref persistenceEpoch);
			coalescedNeedleAutosave = null;
			CompleteNeedleAutosaveForShutdown();
			if (autosaveToFile)
			{
				saveStore = jsonCampaignSaveSlotsStore;
			}
			else
			{
				TransientCampaignSaveSlotsStore transientCampaignSaveSlotsStore = new TransientCampaignSaveSlotsStore();
				transientCampaignSaveSlotsStore.Save(campaignSaveSlotsData);
				saveStore = transientCampaignSaveSlotsStore;
			}
			isTransientSmokeRun = true;
			diagnosticAutosaveToFile = autosaveToFile;
			Reload();
			persistenceAvailable = true;
			if (SelectSlot(slotIndex))
			{
				return ResumeSlot(slotIndex);
			}
			return false;
		}

		private bool HasPreviouslyCompletedCampaign()
		{
			if (SteamAchievementService.FindOrCreate().HasCompletedCampaign)
			{
				return true;
			}
			if (slotsData?.slots != null)
			{
				foreach (CampaignSaveData slot in slotsData.slots)
				{
					if (slot != null && slot.occupied && slot.completed && !slot.startsInFreePlay && !slot.impossibleMode && !slot.competitiveMode && (slot.searchPileMode == 0 || NeedleStackRules.IsNeedleStackSlot(slot.searchPileMode, slot.physicsHaystack)))
					{
						return true;
					}
				}
			}
			return false;
		}

		public void UnlockDuckLevelFromVictory()
		{
			if (isTransientSmokeRun)
			{
				transientDuckUnlocked = true;
			}
			else
			{
				SearchLevelUnlocks.UnlockDucks();
			}
		}

		public bool CanAccessSearchLevel(SearchPileMode mode)
		{
			return SearchPileModes.CanAccessLevel(mode, IsDuckLevelUnlocked, !isTransientSmokeRun && DeveloperAccessPolicy.AreDeveloperSettingsAvailable);
		}

		public bool SlotEndlessHaystack(int slotIndex)
		{
			return SlotAt(slotIndex)?.endlessHaystack ?? false;
		}

		public bool SlotDayNightCycle(int slotIndex)
		{
			if (IsValidSlotIndex(slotIndex) && slotsData?.slots != null && slotIndex < slotsData.slots.Count)
			{
				return !(slotsData.slots[slotIndex]?.dayNightCycleOff ?? false);
			}
			return true;
		}

		public bool TrySetSlotDayNightCycle(int slotIndex, bool on)
		{
			if (CanWriteCampaign() && IsValidSlotIndex(slotIndex) && slotsData?.slots != null && slotIndex < slotsData.slots.Count)
			{
				CampaignSaveData campaignSaveData = slotsData.slots[slotIndex];
				if (campaignSaveData != null && campaignSaveData.occupied)
				{
					CampaignSaveData campaignSaveData2 = slotsData.slots[slotIndex];
					if (campaignSaveData2.dayNightCycleOff == !on)
					{
						return true;
					}
					campaignSaveData2.dayNightCycleOff = !on;
					return SaveAndNotify();
				}
			}
			return false;
		}

		public bool SlotStreamerMode(int slotIndex)
		{
			return SlotAt(slotIndex)?.streamerMode ?? false;
		}

		public bool SlotStreamerSave(int slotIndex)
		{
			CampaignSaveData campaignSaveData = SlotAt(slotIndex);
			if (campaignSaveData != null)
			{
				return StreamerEffects.ExcludesRecords(campaignSaveData.streamerMode, campaignSaveData.streamerModeUsed);
			}
			return false;
		}

		private CampaignSaveData SlotAt(int slotIndex)
		{
			if (!IsValidSlotIndex(slotIndex) || slotsData?.slots == null || slotIndex >= slotsData.slots.Count)
			{
				return null;
			}
			return slotsData.slots[slotIndex];
		}

		public bool TrySetSlotStreamerMode(int slotIndex, bool on)
		{
			if (CanWriteCampaign())
			{
				CampaignSaveData campaignSaveData = SlotAt(slotIndex);
				if (campaignSaveData != null && campaignSaveData.occupied)
				{
					CampaignSaveData campaignSaveData2 = slotsData.slots[slotIndex];
					if (campaignSaveData2.streamerMode == on && (!on || campaignSaveData2.streamerModeUsed))
					{
						return true;
					}
					campaignSaveData2.streamerMode = on;
					if (on)
					{
						campaignSaveData2.streamerModeUsed = true;
					}
					return SaveAndNotify();
				}
			}
			return false;
		}

		private void Awake()
		{
			if (Instance != null && Instance != this)
			{
				UnityEngine.Object.Destroy(base.gameObject);
				return;
			}
			Instance = this;
			if (persistAcrossScenes)
			{
				UnityEngine.Object.DontDestroyOnLoad(base.gameObject);
			}
			InitializeStore();
			Reload();
		}

		private void OnDestroy()
		{
			FlushActiveRunState();
			CompleteNeedleAutosaveForShutdown();
			(saveStore as CampaignCloudSaveStore)?.FlushOnShutdown();
			if (Instance == this)
			{
				Instance = null;
			}
		}

		private void OnApplicationQuit()
		{
			FlushActiveRunState();
			CompleteNeedleAutosaveForShutdown();
			(saveStore as CampaignCloudSaveStore)?.FlushOnShutdown();
		}

		public CampaignSlotSummary GetSlotSummary(int slotIndex)
		{
			EnsureSlotsData();
			return CampaignProgression.GetSlotSummary(slotsData, slotIndex);
		}

		public bool SelectSlot(int slotIndex)
		{
			if (!CanWriteCampaign() || !IsValidSlotIndex(slotIndex))
			{
				return false;
			}
			EnsureSlotsData();
			developerPreviewLevelIndex = -1;
			slotsData.selectedSlotIndex = slotIndex;
			return SaveAndNotify();
		}

		public bool StartNewRun(int slotIndex)
		{
			int runSeed = (int)(DateTime.UtcNow.Ticks ^ ((long)(slotIndex + 1) * 486187739L));
			return StartNewRun(slotIndex, runSeed, 1);
		}

		public bool StartNewRun(int slotIndex, int runSeed, int generationVersion)
		{
			return StartNewRun(slotIndex, runSeed, generationVersion, 0, string.Empty, 0, NeedleRunDifficulty.Easy, 1);
		}

		public bool StartNewRun(int slotIndex, string sessionName, int sessionVisibility, int startLevelIndex)
		{
			return StartNewRun(slotIndex, sessionName, sessionVisibility, startLevelIndex, NeedleRunDifficulty.Easy, 1);
		}

		public bool StartNewRun(int slotIndex, string sessionName, int sessionVisibility, int startLevelIndex, NeedleRunDifficulty difficulty)
		{
			return StartNewRun(slotIndex, sessionName, sessionVisibility, startLevelIndex, difficulty, 1);
		}

		public bool StartNewRun(int slotIndex, string sessionName, int sessionVisibility, int startLevelIndex, NeedleRunDifficulty difficulty, int targetPlayerCount)
		{
			return StartNewRun(slotIndex, sessionName, sessionVisibility, startLevelIndex, difficulty, targetPlayerCount, SearchPileMode.NeedleInHay);
		}

		public bool StartNewRun(int slotIndex, string sessionName, int sessionVisibility, int startLevelIndex, NeedleRunDifficulty difficulty, int targetPlayerCount, SearchPileMode pileMode, bool freePlay = false, NeedleMap map = NeedleMap.Haystack, bool impossibleMode = false, bool competitive = false, bool chillMode = false, bool physicsHaystack = false, bool endless = false)
		{
			int runSeed = (int)(DateTime.UtcNow.Ticks ^ ((long)(slotIndex + 1) * 486187739L));
			return StartNewRun(slotIndex, runSeed, 1, startLevelIndex, sessionName, sessionVisibility, difficulty, targetPlayerCount, pileMode, freePlay, map, impossibleMode, competitive, chillMode, physicsHaystack, endless);
		}

		private bool StartNewRun(int slotIndex, int runSeed, int generationVersion, int startLevelIndex, string sessionName, int sessionVisibility, NeedleRunDifficulty difficulty, int targetPlayerCount, SearchPileMode pileMode = SearchPileMode.NeedleInHay, bool freePlay = false, NeedleMap map = NeedleMap.Haystack, bool impossibleMode = false, bool competitive = false, bool chillMode = false, bool physicsHaystack = false, bool endless = false)
		{
			EndCompetitiveMemoryRun();
			if (competitive && !CompetitiveReleasePolicy.Available)
			{
				return false;
			}
			SearchPileMode searchPileMode = ((!NeedleStackRules.CanStart(pileMode, physicsHaystack, map, impossibleMode, competitive)) ? pileMode : SearchPileMode.NeedleInHay);
			chillMode &= !impossibleMode && !competitive && searchPileMode == SearchPileMode.NeedleInHay;
			freePlay |= chillMode;
			endless &= !impossibleMode && !competitive && !chillMode && searchPileMode == SearchPileMode.NeedleInHay;
			freePlay |= endless;
			if (!NeedleMapPolicy.CanSelect(map, freePlay) || (impossibleMode && !NeedleMapPolicy.FullGameOptions))
			{
				return SetError("This option is available in the full game.");
			}
			if (impossibleMode && !IsImpossibleModeUnlocked)
			{
				return SetError("Beat the campaign to unlock.");
			}
			if (!DemoNewGamePolicy.Allows(demo: false, freePlay, impossibleMode, competitive))
			{
				return SetError("Available in the full game.");
			}
			if (!CanAccessSearchLevel(searchPileMode))
			{
				return SetError("Dig out the needle to unlock this search level.");
			}
			if (!CanWriteCampaign() || (!competitive && !CanCreateInSlot(slotIndex)) || !TryValidateCampaign())
			{
				return false;
			}
			EnsureSlotsData();
			if (competitive)
			{
				BeginCompetitiveMemoryRun();
				slotIndex = 0;
			}
			developerPreviewLevelIndex = -1;
			CampaignSaveData campaignSaveData = CampaignProgression.CreateFresh(campaign.CampaignId, campaign.GetOrderedLevelIds());
			campaignSaveData.currentLevelIndex = Mathf.Clamp(startLevelIndex, 0, Mathf.Max(0, campaign.LevelCount - 1));
			campaignSaveData.highestUnlockedLevelIndex = Mathf.Max(campaignSaveData.highestUnlockedLevelIndex, campaignSaveData.currentLevelIndex);
			campaignSaveData.pendingDestinationLevelIndex = -1;
			campaignSaveData.runSeed = runSeed;
            int count = IndependentFarmSky.PaletteCount;
            int previous = slotsData.lastSkyPalette;
            bool skip = previous >= 1 && previous <= count;
            int palette = 1 + (int)((uint)runSeed % (skip ? count - 1 : count));
            if (skip && palette >= previous) palette++;
            campaignSaveData.skyPalette = slotsData.lastSkyPalette = palette;
            ResolveStreamerAvatar(campaignSaveData);
			campaignSaveData.generationVersion = Math.Max(1, generationVersion);
			campaignSaveData.sessionName = (sessionName ?? string.Empty).Trim();
			campaignSaveData.sessionVisibility = Mathf.Clamp(sessionVisibility, 0, 3);
			campaignSaveData.searchPileMode = (int)SearchPileModes.Normalize((int)pileMode);
			campaignSaveData.startsInFreePlay = (NeedleFreePlayPolicy.Enabled & freePlay) && searchPileMode == SearchPileMode.NeedleInHay;
			campaignSaveData.delayCampaignNeedle = !competitive && !impossibleMode && !freePlay && searchPileMode == SearchPileMode.NeedleInHay && NeedleSpawnPolicy.DelayNewCampaign(freePlay, HasPreviouslyCompletedCampaign() || DemoPlayHistory.HasPlayedDemo);
			campaignSaveData.needleDifficulty = (int)NeedleRunDifficultyCatalog.NormalizeAvailable(difficulty);
			campaignSaveData.needleMap = (int)map;
			campaignSaveData.impossibleMode = impossibleMode && !freePlay && !competitive;
			campaignSaveData.chillMode = chillMode && !campaignSaveData.impossibleMode && !competitive;
			campaignSaveData.endlessHaystack = endless && !campaignSaveData.impossibleMode && !competitive;
			campaignSaveData.physicsHaystack = physicsHaystack && searchPileMode == SearchPileMode.NeedleInHay && (map == NeedleMap.Haystack || map == NeedleMap.MultiHaystacks) && !competitive;
			campaignSaveData.needleTargetPlayerCount = ((campaignSaveData.startsInFreePlay && !campaignSaveData.chillMode && !campaignSaveData.endlessHaystack) ? 6 : NeedleHaystackPlayerScale.Normalize(targetPlayerCount));
			if (campaignSaveData.endlessHaystack)
			{
				campaignSaveData.needleTargetPlayerCount = 7;
			}
			campaignSaveData.needleRun = new NeedleRunSaveData();
			if (!competitive)
			{
				foreach (CampaignSaveData slot in slotsData.slots)
				{
					if (slot != null && slot.occupied && !slot.competitiveMode && slot.needleRun != null)
					{
						NeedleCollectionPolicy.InheritDeposits(campaignSaveData.needleRun, slot.needleRun);
					}
				}
			}
			if (competitive)
			{
				campaignSaveData.competitiveMode = true;
				campaignSaveData.competitive = new CompetitiveRunSaveData
				{
					playerSlots = campaignSaveData.needleTargetPlayerCount,
					radialLayout = true
				};
				campaignSaveData.startsInFreePlay = false;
				campaignSaveData.delayCampaignNeedle = false;
			}
			campaignSaveData.playtimeSeconds = 0.0;
			StampLastPlayed(campaignSaveData);
			slotsData.slots[slotIndex] = campaignSaveData;
			slotsData.selectedSlotIndex = slotIndex;
			return SaveAndNotify();
		}

		public bool StartTransientSmokeRun(int requestedLevelIndex = 0, int slotIndex = 0, int runSeed = -945766178, int generationVersion = 1)
		{
			return StartTransientSearchModeRun(SearchPileMode.NeedleInHay, requestedLevelIndex, slotIndex, runSeed, generationVersion);
		}

		public bool StartTransientSearchModeRun(SearchPileMode pileMode, int requestedLevelIndex = 0, int slotIndex = 0, int runSeed = -945766178, int generationVersion = 1)
		{
			if (!HasWriteAuthority() || !IsValidSlotIndex(slotIndex) || !TryValidateCampaign())
			{
				return false;
			}
			if (requestedLevelIndex < 0 || requestedLevelIndex >= campaign.LevelCount)
			{
				return SetError($"Smoke campaign level {requestedLevelIndex} is not defined by this campaign.");
			}
			IReadOnlyList<string> orderedLevelIds = campaign.GetOrderedLevelIds();
			Interlocked.Increment(ref persistenceEpoch);
			coalescedNeedleAutosave = null;
			CompleteNeedleAutosaveForShutdown();
			saveStore = new TransientCampaignSaveSlotsStore();
			persistenceAvailable = true;
			LastPersistenceError = string.Empty;
			slotsData = CampaignProgression.CreateEmptySlots(campaign.CampaignId, orderedLevelIds);
			CampaignSaveData campaignSaveData = CampaignProgression.CreateTransientSmokeRun(campaign.CampaignId, orderedLevelIds, requestedLevelIndex);
			campaignSaveData.currentLevelIndex = 0;
			campaignSaveData.pendingDestinationLevelIndex = -1;
			campaignSaveData.runSeed = runSeed;
            ResolveStreamerAvatar(campaignSaveData);
			campaignSaveData.generationVersion = Math.Max(1, generationVersion);
			StampLastPlayed(campaignSaveData);
			slotsData.slots[slotIndex] = campaignSaveData;
			slotsData.selectedSlotIndex = slotIndex;
			campaignSaveData.searchPileMode = (int)SearchPileModes.Normalize((int)pileMode);
			transientDuckUnlocked = true;
			isTransientSmokeRun = true;
			diagnosticAutosaveToFile = false;
			return SaveAndNotify();
		}

		public bool StartTransientRoyaleRun(int runSeed)
		{
			if (!RoyaleSession.IsDedicatedServer)
			{
				return SetError("Only a dedicated server keeps a Royale run.");
			}
			if (!StartTransientSmokeRun(0, 0, runSeed))
			{
				return false;
			}
			CampaignSaveData activeSlot = ActiveSlot;
			if (activeSlot == null)
			{
				return SetError("The Royale run could not be created.");
			}
			activeSlot.needleMap = 0;
			activeSlot.searchPileMode = 0;
			activeSlot.physicsHaystack = true;
			activeSlot.needleTargetPlayerCount = 7;
			activeSlot.startsInFreePlay = NeedleFreePlayPolicy.Enabled;
			activeSlot.delayCampaignNeedle = false;
			activeSlot.sessionName = "Needle Royale";
			return SaveAndNotify();
		}

		public bool StartOrResumeServerEndlessRun(string sessionName, bool wipe, out bool resumed)
		{
			resumed = false;
			if (!RoyaleSession.IsEndlessServer)
			{
				return SetError("Only an Endless dedicated server keeps a server farm.");
			}
			EnsureSlotsData();
			CampaignSaveData campaignSaveData = ((slotsData.slots.Count > 0) ? slotsData.slots[0] : null);
			if (campaignSaveData != null && campaignSaveData.occupied && !wipe)
			{
				if (!campaignSaveData.endlessHaystack)
				{
					return SetError("The server's save holds a farm that is not Endless. Wipe it to start an Endless farm.");
				}
				resumed = true;
				return SelectSlot(0);
			}
			if (campaignSaveData != null && campaignSaveData.occupied && !DeleteSlot(0))
			{
				return false;
			}
			return StartNewRun(0, string.IsNullOrWhiteSpace(sessionName) ? "Endless" : sessionName.Trim(), 0, 0, NeedleRunDifficulty.Medium, 7, SearchPileMode.NeedleInHay, freePlay: true, NeedleMap.Haystack, impossibleMode: false, competitive: false, chillMode: false, physicsHaystack: true, endless: true);
		}

		private void Update()
		{
			PollNeedleAutosave();
			if (!isTransientSmokeRun && !IsDeveloperPreviewActive && saveStore is CampaignCloudSaveStore campaignCloudSaveStore && campaignCloudSaveStore.Tick(Time.unscaledTimeAsDouble) && (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening))
			{
				Reload();
			}
			if (isTransientSmokeRun || IsDeveloperPreviewActive || !SelectedSlotHasRun)
			{
				return;
			}
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.IsListening)
			{
				return;
			}
			LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
			if ((object)instance == null || !instance.IsSimulationPaused)
			{
				pendingPlaytimeSeconds += Time.unscaledDeltaTime;
			}
			if (pendingPlaytimeSeconds >= 1f && Time.unscaledTime >= nextPlaytimeFlushAt)
			{
				nextPlaytimeFlushAt = Time.unscaledTime + 45f;
				if (HaystackDirector.ActiveServerDirector == null)
				{
					FlushPendingPlaytime();
				}
			}
		}

		private void FlushPendingPlaytime()
		{
			if (!(pendingPlaytimeSeconds <= 0f))
			{
				FlushActiveRunState();
			}
		}

		private void DrainPendingPlaytimeIntoActiveSlot()
		{
			CampaignSaveData activeSlot = ActiveSlot;
			if (activeSlot != null && pendingPlaytimeSeconds > 0f)
			{
				activeSlot.playtimeSeconds += pendingPlaytimeSeconds;
			}
			pendingPlaytimeSeconds = 0f;
		}

		public bool FlushActiveRunState()
		{
			CampaignSaveData activeSlot = ActiveSlot;
			if (isTransientSmokeRun || IsDeveloperPreviewActive || activeSlot == null || !activeSlot.occupied || !CanWriteCampaign())
			{
				pendingPlaytimeSeconds = 0f;
				return false;
			}
			DrainPendingPlaytimeIntoActiveSlot();
			CaptureRunClock(activeSlot);
			StampLastPlayed(activeSlot);
			return SaveAndNotify();
		}

		private void CaptureRunClock(CampaignSaveData slot)
		{
			if (slot?.needleRun != null && slot.needleRun.initialized)
			{
				return;
			}
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton == null) && singleton.IsListening && singleton.IsServer)
			{
				NetworkLevelTimer networkLevelTimer = UnityEngine.Object.FindFirstObjectByType<NetworkLevelTimer>();
				if (networkLevelTimer != null && networkLevelTimer.IsSpawned && networkLevelTimer.IsRunning)
				{
					slot.runClockSeconds = networkLevelTimer.ElapsedSeconds;
				}
			}
		}

		public bool TryPersistRunClock(double elapsedSeconds)
		{
			if (double.IsNaN(elapsedSeconds) || double.IsInfinity(elapsedSeconds) || elapsedSeconds < 0.0 || !CanMutateDurableRun())
			{
				return false;
			}
			if (ActiveSlot.needleRun != null && ActiveSlot.needleRun.initialized)
			{
				return false;
			}
			ActiveSlot.runClockSeconds = elapsedSeconds;
			StampLastPlayed(ActiveSlot);
			return SaveAndNotify();
		}

		public bool ResumeSlotWithVisibility(int slotIndex, int sessionVisibility)
		{
			if (IsValidSlotIndex(slotIndex) && slotsData?.slots != null && slotIndex < slotsData.slots.Count && slotsData.slots[slotIndex] != null && slotsData.slots[slotIndex].occupied)
			{
				slotsData.slots[slotIndex].sessionVisibility = Mathf.Clamp(sessionVisibility, 0, 3);
			}
			return ResumeSlot(slotIndex);
		}

		public bool ResumeSlot(int slotIndex)
		{
			if (!CanWriteCampaign() || !IsValidSlotIndex(slotIndex))
			{
				return false;
			}
			EnsureSlotsData();
			developerPreviewLevelIndex = -1;
			CampaignSaveData campaignSaveData = slotsData.slots[slotIndex];
			if (NewerVersionSave.CannotOpen(campaignSaveData))
			{
				return SetError(GameLocalization.Text("This save's haystack comes from a newer version of the game (the beta), and this version can't build it. Your save is kept as it is: play it on the beta."));
			}
			if (!campaignSaveData.occupied)
			{
				return SetError($"Campaign slot {slotIndex + 1} is empty.");
			}
			if (campaignSaveData.completed && !NeedleFreePlayPolicy.CanContinue(campaignSaveData))
			{
				return SetError($"Campaign slot {slotIndex + 1} is completed and cannot be loaded again.");
			}
			if (!SearchPileModes.IsEnabled(SearchPileModes.Normalize(campaignSaveData.searchPileMode)))
			{
				return SetError("This level is temporarily disabled. Your save has been kept.");
			}
			if (campaignSaveData.competitiveMode && !CompetitiveReleasePolicy.Available)
			{
				return SetError("This level is temporarily disabled. Your save has been kept.");
			}
			if (!CampaignProgression.HasValidNeedleCollection(campaignSaveData))
			{
				var recovered = FindFarmCheckpoint(slotIndex, run =>
					run.totalHayPieces == campaignSaveData.needleRun.totalHayPieces &&
					run.layoutSeed == campaignSaveData.needleRun.layoutSeed &&
					run.freePlayResetCount == campaignSaveData.needleRun.freePlayResetCount);
				if (recovered == null) return SetError(ConnectionErrorText.FarmRestoreFailed);
				campaignSaveData.needleRun = recovered;
				campaignSaveData.runClockSeconds = recovered.elapsedSeconds;
			}
			if (campaignSaveData.competitiveMode && !IsCompetitiveMemoryRun)
			{
				CampaignSaveSlotsData campaignSaveSlotsData = CloneSlotsData(slotsData);
				BeginCompetitiveMemoryRun();
				slotsData = campaignSaveSlotsData;
				campaignSaveData = slotsData.slots[slotIndex];
			}
			slotsData.selectedSlotIndex = slotIndex;
			if (campaignSaveData.completed)
			{
				NeedleFreePlayPolicy.PreserveFirstClear(campaignSaveData, campaignSaveData.needleRun.elapsedSeconds);
			}
			StampLastPlayed(campaignSaveData);
			return SaveAndNotify();
		}

		public bool DeleteSlot(int slotIndex)
		{
			if (!CanWriteCampaign() || !IsValidSlotIndex(slotIndex) || !TryValidateCampaign())
			{
				return false;
			}
			EnsureSlotsData();
			CampaignSaveSlotsData campaignSaveSlotsData = CampaignProgression.CreateEmptySlots(campaign.CampaignId, campaign.GetOrderedLevelIds());
			slotsData.slots[slotIndex] = campaignSaveSlotsData.slots[slotIndex];
			if (slotsData.selectedSlotIndex == slotIndex)
			{
				slotsData.selectedSlotIndex = -1;
			}
			return SaveAndNotify();
		}

		public bool IsLevelUnlocked(int levelIndex)
		{
			return CampaignProgression.IsLevelUnlocked(ActiveSlot, levelIndex);
		}

		public bool TryGetBestTime(int levelIndex, out double seconds)
		{
			return CampaignProgression.TryGetBestTime(ActiveSlot, levelIndex, out seconds);
		}

		public bool IsLevelCompleted(int levelIndex)
		{
			double seconds;
			return CampaignProgression.TryGetBestTime(ActiveSlot, levelIndex, out seconds);
		}

		public bool TryGetRecordedCompletionSeconds(int levelIndex, out double seconds)
		{
			return CampaignProgression.TryGetBestTime(ActiveSlot, levelIndex, out seconds);
		}

		public bool TryGetRecordedCompletionValue(int levelIndex, out int preservedPropValue, out int maximumPropValue)
		{
			preservedPropValue = 0;
			maximumPropValue = 0;
			CampaignSaveData activeSlot = ActiveSlot;
			if (activeSlot?.levels != null && levelIndex >= 0 && levelIndex < activeSlot.levels.Count)
			{
				CampaignLevelSaveData campaignLevelSaveData = activeSlot.levels[levelIndex];
				if (campaignLevelSaveData != null && campaignLevelSaveData.completed)
				{
					CampaignLevelSaveData campaignLevelSaveData2 = activeSlot.levels[levelIndex];
					maximumPropValue = Math.Max(0, campaignLevelSaveData2.lastMaximumPropValue);
					preservedPropValue = Math.Clamp(campaignLevelSaveData2.lastPreservedPropValue, 0, maximumPropValue);
					return maximumPropValue > 0;
				}
			}
			return false;
		}

		public bool TryMarkActiveSaveCompleted()
		{
			return TryMarkActiveSaveCompletedWithTime((ActiveSlot?.needleRun?.elapsedSeconds).GetValueOrDefault());
		}

		public bool TryMarkActiveSaveCompletedWithTime(double completionSeconds)
		{
			if (!CanMutateDurableRun())
			{
				return false;
			}
			if (ActiveSlot.completed)
			{
				return ClearError();
			}
			ActiveSlot.completed = true;
			NeedleFreePlayPolicy.PreserveFirstClear(ActiveSlot, completionSeconds);
			ActiveSlot.pendingDestinationLevelIndex = -1;
			DrainPendingPlaytimeIntoActiveSlot();
			StampLastPlayed(ActiveSlot);
			if (!SaveAndNotify())
			{
				return false;
			}
			if (ActivePileMode == SearchPileMode.NeedleInHay)
			{
				UnlockDuckLevelFromVictory();
			}
			return true;
		}

		public bool TryRecordCompletion(int levelIndex, double completionSeconds, out CampaignLevelResult result)
		{
			return TryRecordCompletionWithValue(levelIndex, completionSeconds, 0, 0, out result);
		}

		public bool TryRecordCompletionWithValue(int levelIndex, double completionSeconds, int preservedPropValue, int maximumPropValue, out CampaignLevelResult result)
		{
			result = default;
			if (!CanMutateDurableRun() || !TryValidateCampaign())
			{
				return false;
			}
			try
			{
				result = CampaignProgression.RecordCompletionWithValue(ActiveSlot, campaign.CampaignId, campaign.GetOrderedLevelIds(), levelIndex, completionSeconds, preservedPropValue, maximumPropValue);
				StampLastPlayed(ActiveSlot);
				if (!SaveAndNotify())
				{
					return false;
				}
				NotifyLevelRecordedSafely(result);
				return true;
			}
			catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
			{
				return SetError(ex.Message);
			}
		}

		public bool TryBeginLevelTransition(int destinationLevelIndex)
		{
			if (!CanMutateDurableRun() || !IsUnlockedDestination(destinationLevelIndex))
			{
				return false;
			}
			ActiveSlot.pendingDestinationLevelIndex = destinationLevelIndex;
			StampLastPlayed(ActiveSlot);
			return SaveAndNotify();
		}

		public bool TryCommitLevelTransition(int loadedLevelIndex)
		{
			if (developerPreviewLevelIndex == loadedLevelIndex)
			{
				LastPersistenceError = string.Empty;
				return true;
			}
			if (!CanMutateDurableRun() || !IsUnlockedDestination(loadedLevelIndex))
			{
				return false;
			}
			bool num = ActiveSlot.currentLevelIndex != loadedLevelIndex;
			ActiveSlot.currentLevelIndex = loadedLevelIndex;
			developerPreviewLevelIndex = -1;
			ActiveSlot.pendingDestinationLevelIndex = -1;
			if (num)
			{
				ActiveSlot.runClockSeconds = 0.0;
				ActiveSlot.weatherTimelineStartSeconds = 0.0;
				if (ActiveSlot.needleRun != null)
				{
					ActiveSlot.needleRun.elapsedSeconds = 0.0;
				}
			}
			StampLastPlayed(ActiveSlot);
			return SaveAndNotify();
		}

		public bool TrySetCurrentLevelIndex(int levelIndex)
		{
			return TryCommitLevelTransition(levelIndex);
		}

		public bool TryClearPendingTransition()
		{
			if (IsDeveloperPreviewActive)
			{
				developerPreviewLevelIndex = developerPreviewPreviousLevelIndex;
				developerPreviewPreviousLevelIndex = -1;
				LastPersistenceError = string.Empty;
				NotifyProgressChangedSafely();
				return true;
			}
			if (!CanMutateDurableRun())
			{
				return false;
			}
			ActiveSlot.pendingDestinationLevelIndex = -1;
			developerPreviewLevelIndex = developerPreviewPreviousLevelIndex;
			developerPreviewPreviousLevelIndex = -1;
			StampLastPlayed(ActiveSlot);
			return SaveAndNotify();
		}

		public bool TryCreditMoney(int amount)
		{
			if (!CanMutateDurableRun() || amount < 0)
			{
				return false;
			}
			ActiveSlot.money = SaturatingAdd(ActiveSlot.money, amount);
			StampLastPlayed(ActiveSlot);
			return SaveAndNotify();
		}

		public bool TryApplyCompletionReward(string levelId, int completionOrdinal, int generationVersion, int amount, out bool applied)
		{
			applied = false;
			if (!CanMutateDurableRun() || amount < 0 || completionOrdinal < 1 || string.IsNullOrWhiteSpace(levelId))
			{
				return false;
			}
			string item = levelId.Trim() + "|" + completionOrdinal.ToString(CultureInfo.InvariantCulture) + "|" + Math.Max(1, generationVersion).ToString(CultureInfo.InvariantCulture);
			CampaignSaveData activeSlot = ActiveSlot;
			if (activeSlot.appliedRewardKeys == null)
			{
				activeSlot.appliedRewardKeys = new List<string>();
			}
			if (ActiveSlot.appliedRewardKeys.Contains(item))
			{
				LastPersistenceError = string.Empty;
				return true;
			}
			ActiveSlot.appliedRewardKeys.Add(item);
			ActiveSlot.money = SaturatingAdd(ActiveSlot.money, amount);
			StampLastPlayed(ActiveSlot);
			applied = true;
			if (SaveAndNotify())
			{
				return true;
			}
			applied = false;
			return false;
		}

		public bool TryAwardCompletionMoney(string rewardKey, int amount)
		{
			return TryAwardMoneyOnce(rewardKey, amount);
		}

		public bool HasAppliedReward(string rewardKey)
		{
			rewardKey = NormalizeRewardKey(rewardKey);
			if (rewardKey.Length > 0 && ActiveSlot?.appliedRewardKeys != null)
			{
				return ActiveSlot.appliedRewardKeys.Contains(rewardKey);
			}
			return false;
		}

		public bool TryAwardMoneyOnce(string rewardKey, int amount)
		{
			rewardKey = NormalizeRewardKey(rewardKey);
			if (!CanMutateDurableRun() || amount < 0 || rewardKey.Length == 0)
			{
				return false;
			}
			CampaignSaveData activeSlot = ActiveSlot;
			if (activeSlot.appliedRewardKeys == null)
			{
				activeSlot.appliedRewardKeys = new List<string>();
			}
			if (ActiveSlot.appliedRewardKeys.Contains(rewardKey))
			{
				LastPersistenceError = string.Empty;
				return false;
			}
			ActiveSlot.appliedRewardKeys.Add(rewardKey);
			ActiveSlot.money = SaturatingAdd(ActiveSlot.money, amount);
			StampLastPlayed(ActiveSlot);
			return SaveAndNotify();
		}

		private static string NormalizeRewardKey(string rewardKey)
		{
			rewardKey = rewardKey?.Trim() ?? string.Empty;
			if (rewardKey.Length <= 192)
			{
				return rewardKey;
			}
			return rewardKey.Substring(0, 192);
		}

		public bool TrySpendMoney(int amount)
		{
			if (!CanMutateDurableRun() || amount < 0 || amount > ActiveSlot.money)
			{
				return false;
			}
			ActiveSlot.money -= amount;
			StampLastPlayed(ActiveSlot);
			return SaveAndNotify();
		}

		public bool TryPurchasePersistentStock(string stockId, int count, int totalCost)
		{
			stockId = stockId?.Trim() ?? string.Empty;
			if (!CanMutateDurableRun() || stockId.Length == 0 || count <= 0 || totalCost < 0 || totalCost > ActiveSlot.money)
			{
				return false;
			}
			if (stockId.Length > 128)
			{
				stockId = stockId.Substring(0, 128);
			}
			CampaignSaveData activeSlot = ActiveSlot;
			if (activeSlot.purchasedStock == null)
			{
				activeSlot.purchasedStock = new List<CampaignPurchasedStockSaveData>();
			}
			CampaignPurchasedStockSaveData campaignPurchasedStockSaveData = ActiveSlot.purchasedStock.Find((CampaignPurchasedStockSaveData item) => item != null && string.Equals(item.stockId, stockId, StringComparison.Ordinal));
			if (campaignPurchasedStockSaveData == null)
			{
				campaignPurchasedStockSaveData = new CampaignPurchasedStockSaveData
				{
					stockId = stockId
				};
				ActiveSlot.purchasedStock.Add(campaignPurchasedStockSaveData);
			}
			ActiveSlot.money -= totalCost;
			campaignPurchasedStockSaveData.count = SaturatingAdd(campaignPurchasedStockSaveData.count, count);
			StampLastPlayed(ActiveSlot);
			return SaveAndNotify();
		}

		public bool TryPurchasePersistentStockBatch(IReadOnlyList<CampaignStockPurchase> purchases)
		{
			if (!CanMutateDurableRun() || purchases == null || purchases.Count == 0)
			{
				return false;
			}
			Dictionary<string, (int, int)> dictionary = new Dictionary<string, (int, int)>(StringComparer.Ordinal);
			long num = 0L;
			for (int i = 0; i < purchases.Count; i++)
			{
				CampaignStockPurchase campaignStockPurchase = purchases[i];
				string text = campaignStockPurchase.StockId?.Trim() ?? string.Empty;
				if (text.Length == 0 || campaignStockPurchase.Count <= 0 || campaignStockPurchase.UnitPrice < 0)
				{
					return SetError("The order contains invalid stock metadata.");
				}
				if (text.Length > 128)
				{
					text = text.Substring(0, 128);
				}
				if (dictionary.TryGetValue(text, out var value) && value.Item2 != campaignStockPurchase.UnitPrice)
				{
					return SetError("The order contains conflicting prices for '" + text + "'.");
				}
				int item = (dictionary.TryGetValue(text, out value) ? SaturatingAdd(value.Item1, campaignStockPurchase.Count) : campaignStockPurchase.Count);
				dictionary[text] = (item, campaignStockPurchase.UnitPrice);
				num += (long)campaignStockPurchase.Count * (long)campaignStockPurchase.UnitPrice;
				if (num > int.MaxValue || num > ActiveSlot.money)
				{
					return SetError("The crew bank cannot afford this order.");
				}
			}
			CampaignSaveData activeSlot = ActiveSlot;
			if (activeSlot.purchasedStock == null)
			{
				activeSlot.purchasedStock = new List<CampaignPurchasedStockSaveData>();
			}
			foreach (KeyValuePair<string, (int, int)> pair in dictionary)
			{
				CampaignPurchasedStockSaveData campaignPurchasedStockSaveData = ActiveSlot.purchasedStock.Find((CampaignPurchasedStockSaveData campaignPurchasedStockSaveData2) => campaignPurchasedStockSaveData2 != null && string.Equals(campaignPurchasedStockSaveData2.stockId, pair.Key, StringComparison.Ordinal));
				if (campaignPurchasedStockSaveData == null)
				{
					campaignPurchasedStockSaveData = new CampaignPurchasedStockSaveData
					{
						stockId = pair.Key
					};
					ActiveSlot.purchasedStock.Add(campaignPurchasedStockSaveData);
				}
				campaignPurchasedStockSaveData.count = SaturatingAdd(campaignPurchasedStockSaveData.count, pair.Value.Item1);
			}
			ActiveSlot.money -= (int)num;
			StampLastPlayed(ActiveSlot);
			return SaveAndNotify();
		}

		public bool TryBeginDeveloperLevelTransition(int destinationLevelIndex)
		{
			return SetError("Developer map switching is disabled in release builds.");
		}

		public void ClearDeveloperPreview()
		{
			if (IsDeveloperPreviewActive || developerPreviewPreviousLevelIndex >= 0)
			{
				developerPreviewLevelIndex = -1;
				developerPreviewPreviousLevelIndex = -1;
				LastPersistenceError = string.Empty;
				NotifyProgressChangedSafely();
			}
		}

		public int GetPersistentStockCount(string stockId)
		{
			stockId = stockId?.Trim() ?? string.Empty;
			if (stockId.Length == 0 || ActiveSlot?.purchasedStock == null)
			{
				return 0;
			}
			int num = 0;
			for (int i = 0; i < ActiveSlot.purchasedStock.Count; i++)
			{
				CampaignPurchasedStockSaveData campaignPurchasedStockSaveData = ActiveSlot.purchasedStock[i];
				if (campaignPurchasedStockSaveData != null && string.Equals(campaignPurchasedStockSaveData.stockId, stockId, StringComparison.Ordinal))
				{
					num = SaturatingAdd(num, Math.Max(0, campaignPurchasedStockSaveData.count));
				}
			}
			return num;
		}

		public bool TryGetNeedleRun(out NeedleRunSaveData snapshot)
		{
			snapshot = null;
			CampaignSaveData activeSlot = ActiveSlot;
			if (activeSlot == null || !activeSlot.occupied || ActiveSlot.needleRun == null)
			{
				return false;
			}
			snapshot = CloneNeedleRun(ActiveSlot.needleRun);
			return snapshot != null;
		}

		internal NeedleRunSaveData FindFarmCheckpoint(int slotIndex, Func<NeedleRunSaveData, bool> accepts)
		{
			var current = slotsData.slots[slotIndex];
			if (current?.needleRun == null || current.competitiveMode || IsDeveloperPreviewActive ||
			    current.needleRun.schemaVersion != 10 || current.formatVersion > CampaignSaveData.CurrentFormatVersion ||
			    NewerVersionSave.CannotOpen(current) || NewerVersionSave.IsNewer(current.lastPlayedVersion, NewerVersionSave.CurrentVersion))
				return null;
			var local = saveStore as JsonCampaignSaveSlotsStore;
			if (saveStore is CampaignCloudSaveStore cloud && !cloud.HasConflict)
				local = cloud.LocalCheckpoints;
			if (local == null) return null;
			try
			{
				lock (saveIoGate)
					return local.FindFarmCheckpoint(slotIndex, current, accepts, campaign.GetOrderedLevelIds());
			}
			catch (Exception error) when (IsPersistenceException(error))
			{
				UnityEngine.Debug.LogWarning("[NeedleSave] Could not access farm checkpoint: " + error.Message);
				return null;
			}
		}

		internal CompetitiveRunSaveData GetCompetitiveSnapshot()
		{
			if (!SelectedIsCompetitive)
			{
				return null;
			}
			return ActiveSlot.competitive?.CloneManaged();
		}

		internal bool TrySaveCompetitiveRun(CompetitiveRunSaveData snapshot, bool immediate)
		{
			if (!CanMutateDurableRun() || snapshot == null || !snapshot.IsValid(out var _) || !SelectedIsCompetitive)
			{
				return false;
			}
			ActiveSlot.competitive = snapshot.CloneManaged();
			ActiveSlot.runClockSeconds = snapshot.elapsedSeconds;
			ActiveSlot.needleRun = snapshot.racers.Find((CompetitiveRacerSaveData r) => r.slot == 0)?.pile?.CloneManaged() ?? ActiveSlot.needleRun;
			DrainPendingPlaytimeIntoActiveSlot();
			StampLastPlayed(ActiveSlot);
			if (!immediate)
			{
				return TryQueueNeedleRunAutosave(ActiveSlot.needleRun);
			}
			return SaveAndNotify();
		}

		public bool TrySaveNeedleRun(NeedleRunSaveData snapshot)
		{
			return TryCommitNeedleRun(snapshot, clearMoney: false);
		}

		internal bool TrySaveExpandedFreePlayRun(NeedleRunSaveData snapshot)
		{
			return TryCommitNeedleRun(snapshot, clearMoney: false);
		}

		internal bool TrySaveResizedFreePlayRun(NeedleRunSaveData snapshot, int haystackSize)
		{
			return TryCommitNeedleRun(snapshot, clearMoney: false, haystackSize);
		}

		internal bool TrySaveNeedleRunAfterCrewWipe(NeedleRunSaveData snapshot)
		{
			return TryCommitNeedleRun(snapshot, clearMoney: true);
		}

		private bool TryCommitNeedleRun(NeedleRunSaveData snapshot, bool clearMoney, int? targetPlayers = null)
		{
			if (snapshot == null || !CanMutateDurableRun())
			{
				return false;
			}
			NeedleRunSaveData needleRunSaveData = CloneNeedleRun(snapshot);
			if (needleRunSaveData == null)
			{
				return SetError("The needle run snapshot could not be serialized.");
			}
			ActiveSlot.needleRun = needleRunSaveData;
			if (targetPlayers.HasValue)
			{
				ActiveSlot.needleTargetPlayerCount = targetPlayers.Value;
			}
			if (clearMoney)
			{
				ActiveSlot.money = 0;
			}
			DrainPendingPlaytimeIntoActiveSlot();
			ActiveSlot.runClockSeconds = Math.Max(0.0, needleRunSaveData.elapsedSeconds);
			StampLastPlayed(ActiveSlot);
			return SaveAndNotify();
		}

		public bool TryQueueNeedleRunAutosave(NeedleRunSaveData snapshot)
		{
			if (snapshot == null || !CanMutateDurableRun())
			{
				return false;
			}
			NeedleCollectionRepair.Summary summary = NeedleCollectionRepair.Repair(snapshot);
			if (summary.Total > 0)
			{
				UnityEngine.Debug.LogWarning(string.Format("[{0}] Autosave repaired needle collection entries ({1}).", "CampaignProgressService", summary), this);
			}
			if (isTransientSmokeRun && !diagnosticAutosaveToFile)
			{
				return TrySaveNeedleRun(snapshot);
			}
			if (diagnosticAutosaveToFile)
			{
				UnityEngine.Debug.Log($"[Diagnostics] Autosave at {Time.realtimeSinceStartupAsDouble:0.00} s.");
			}
			ActiveSlot.needleRun = snapshot;
			DrainPendingPlaytimeIntoActiveSlot();
			ActiveSlot.runClockSeconds = Math.Max(0.0, snapshot.elapsedSeconds);
			StampLastPlayed(ActiveSlot);
			CampaignSaveSlotsData campaignSaveSlotsData;
			using (DetachAutosaveMarker.Auto())
			{
				campaignSaveSlotsData = CreateDetachedNeedleAutosaveSnapshot();
			}
			if (campaignSaveSlotsData == null)
			{
				return SetError("The campaign checkpoint could not be copied.");
			}
			long num = ReservePersistenceRevision();
			campaignSaveSlotsData.transactionRevision = PreviousRevision(num);
			NeedleAutosaveJob job = new NeedleAutosaveJob
			{
				Snapshot = campaignSaveSlotsData,
				Store = saveStore,
				ReservedRevision = num,
				Epoch = Volatile.Read(ref persistenceEpoch)
			};
			queuedNeedleAutosaveCount++;
			if (needleAutosaveTask != null)
			{
				coalescedNeedleAutosave = job;
				coalescedNeedleAutosaveCount++;
			}
			else
			{
				StartNeedleAutosave(job);
			}
			LastPersistenceError = string.Empty;
			return true;
		}

		public bool TryRerollRunSeedAfterWipe(int newRunSeed, double sessionElapsedSeconds)
		{
			if (!CanMutateDurableRun())
			{
				return false;
			}
			ResolveStreamerAvatar(ActiveSlot);
            ActiveSlot.runSeed = newRunSeed;
			RestartWorldWeatherClock(ActiveSlot, sessionElapsedSeconds);
			StampLastPlayed(ActiveSlot);
			return SaveAndNotify();
		}

		public bool TryHardResetRunAfterCrewWipe(int newRunSeed, double sessionElapsedSeconds)
		{
			return TryResetRunAfterLoss(newRunSeed, sessionElapsedSeconds, keepExcavation: false);
		}

		public bool TryRecoverRunAfterCrewWipe(int newRunSeed, double sessionElapsedSeconds)
		{
			return TryResetRunAfterLoss(newRunSeed, sessionElapsedSeconds, keepExcavation: true);
		}

		private bool TryResetRunAfterLoss(int newRunSeed, double sessionElapsedSeconds, bool keepExcavation)
		{
			if (!CanMutateDurableRun() || !TryValidateCampaign() || ActiveSlot == null)
			{
				return false;
			}
			Interlocked.Increment(ref persistenceEpoch);
			coalescedNeedleAutosave = null;
			CompleteNeedleAutosaveForShutdown();
			DrainPendingPlaytimeIntoActiveSlot();
			CampaignSaveData activeSlot = ActiveSlot;
			CampaignSaveData campaignSaveData = CampaignProgression.CreateFresh(campaign.CampaignId, campaign.GetOrderedLevelIds());
			campaignSaveData.currentLevelIndex = Mathf.Clamp(activeSlot.currentLevelIndex, 0, Mathf.Max(0, campaign.LevelCount - 1));
			campaignSaveData.highestUnlockedLevelIndex = Mathf.Max(campaignSaveData.highestUnlockedLevelIndex, campaignSaveData.currentLevelIndex);
			campaignSaveData.pendingDestinationLevelIndex = -1;
			int runSeed;
			if (keepExcavation)
			{
				NeedleRunSaveData needleRun = activeSlot.needleRun;
				if (needleRun != null && needleRun.initialized)
				{
					runSeed = activeSlot.runSeed;
					goto IL_00c0;
				}
			}
			runSeed = newRunSeed;
			goto IL_00c0;
			IL_00c0:
			campaignSaveData.runSeed = runSeed;
            campaignSaveData.skyPalette = activeSlot.skyPalette;
            campaignSaveData.streamerAvatar = ResolveStreamerAvatar(activeSlot);
			campaignSaveData.generationVersion = Math.Max(1, activeSlot.generationVersion);
			campaignSaveData.sessionName = activeSlot.sessionName;
			int delayCampaignNeedle;
			if (!activeSlot.delayCampaignNeedle)
			{
				NeedleRunSaveData needleRun2 = activeSlot.needleRun;
				delayCampaignNeedle = ((needleRun2 != null && needleRun2.needleSpawnAtRemovedPermille > 0) ? 1 : 0);
			}
			else
			{
				delayCampaignNeedle = 1;
			}
			campaignSaveData.delayCampaignNeedle = (byte)delayCampaignNeedle != 0;
			campaignSaveData.playtimeSeconds = Math.Max(0.0, activeSlot.playtimeSeconds);
			campaignSaveData.sessionVisibility = Mathf.Clamp(activeSlot.sessionVisibility, 0, 3);
			campaignSaveData.needleDifficulty = (int)NeedleRunDifficultyCatalog.NormalizeAvailable(NeedleRunDifficultyCatalog.Normalize(activeSlot.needleDifficulty));
			campaignSaveData.needleTargetPlayerCount = NeedleHaystackPlayerScale.NormalizeSaved(activeSlot.needleTargetPlayerCount);
			campaignSaveData.runClockSeconds = Math.Max(0.0, activeSlot.runClockSeconds);
			RestartWorldWeatherClock(campaignSaveData, sessionElapsedSeconds);
			campaignSaveData.money = 0;
			campaignSaveData.searchPileMode = activeSlot.searchPileMode;
			campaignSaveData.impossibleMode = activeSlot.impossibleMode;
			campaignSaveData.chillMode = activeSlot.chillMode;
			campaignSaveData.physicsHaystack = activeSlot.physicsHaystack;
			campaignSaveData.dayNightCycleOff = activeSlot.dayNightCycleOff;
			campaignSaveData.streamerMode = activeSlot.streamerMode;
			campaignSaveData.streamerModeUsed = activeSlot.streamerModeUsed || activeSlot.streamerMode;
			campaignSaveData.endlessHaystack = activeSlot.endlessHaystack;
			campaignSaveData.endlessRegrowSpeed = activeSlot.endlessRegrowSpeed;
			campaignSaveData.needleMap = activeSlot.needleMap;
			campaignSaveData.needleRun = (keepExcavation ? NeedleCrewRecovery.Create(activeSlot.needleRun) : new NeedleRunSaveData());
			campaignSaveData.needleRun.rareValueProgressionInitialized = true;
			campaignSaveData.needleRun.rareValuePurchasedMask = RareHayProgressionValue.RestorePurchases(activeSlot.needleRun);
			campaignSaveData.needleRun.factoryProgressionVersion = 1;
			NeedleRunSaveData needleRun3 = campaignSaveData.needleRun;
			NeedleRunSaveData needleRun4 = activeSlot.needleRun;
			long factoryPurchasedMask;
			if (needleRun4 == null || needleRun4.factoryProgressionVersion <= 0)
			{
				NeedleRunSaveData needleRun5 = activeSlot.needleRun;
				factoryPurchasedMask = ((needleRun5 != null && needleRun5.initialized) ? (-1) : 0);
			}
			else
			{
				factoryPurchasedMask = (long)activeSlot.needleRun.factoryPurchasedMask;
			}
			needleRun3.factoryPurchasedMask = (ulong)factoryPurchasedMask;
			NeedleRunSaveData needleRun6 = campaignSaveData.needleRun;
			NeedleRunSaveData needleRun7 = activeSlot.needleRun;
			long factoryPurchasedMaskHigh;
			if (needleRun7 == null || needleRun7.factoryProgressionVersion <= 0)
			{
				NeedleRunSaveData needleRun8 = activeSlot.needleRun;
				factoryPurchasedMaskHigh = ((needleRun8 != null && needleRun8.initialized) ? (-1) : 0);
			}
			else
			{
				factoryPurchasedMaskHigh = (long)activeSlot.needleRun.factoryPurchasedMaskHigh;
			}
			needleRun6.factoryPurchasedMaskHigh = (ulong)factoryPurchasedMaskHigh;
			NeedleFreePlayPolicy.PreserveAfterRecovery(activeSlot, campaignSaveData);
			campaignSaveData.purchasedStock = new List<CampaignPurchasedStockSaveData>();
			campaignSaveData.appliedRewardKeys = new List<string>();
			StampLastPlayed(campaignSaveData);
			slotsData.slots[SelectedSlotIndex] = campaignSaveData;
			return SaveAndNotify();
		}

		private static void RestartWorldWeatherClock(CampaignSaveData slot, double sessionElapsedSeconds)
		{
			if (double.IsFinite(sessionElapsedSeconds))
			{
				slot.runClockSeconds = Math.Max(slot.runClockSeconds, Math.Max(0.0, sessionElapsedSeconds));
			}
			slot.weatherTimelineStartSeconds = slot.runClockSeconds;
		}

		public void Reload()
		{
			Interlocked.Increment(ref persistenceEpoch);
			coalescedNeedleAutosave = null;
			CompleteNeedleAutosaveForShutdown();
			developerPreviewLevelIndex = -1;
			developerPreviewPreviousLevelIndex = -1;
			if (!TryValidateCampaign())
			{
				persistenceAvailable = false;
				NotifyProgressChangedSafely();
				return;
			}
			try
			{
				lock (saveIoGate)
				{
					slotsData = saveStore?.Load();
				}
				if (slotsData == null)
				{
					slotsData = CampaignProgression.CreateEmptySlots(campaign.CampaignId, campaign.GetOrderedLevelIds());
				}
				PreserveOriginalBeforeNeedleRepair(slotsData);
				CampaignProgression.NormalizeSlots(slotsData, campaign.CampaignId, campaign.GetOrderedLevelIds());
				lastDurableSlotsData = CloneSlotsData(slotsData);
				_ = IsDuckLevelUnlocked;
				reservedPersistenceRevision = Math.Max(0L, slotsData.transactionRevision);
				latestSynchronousPersistenceRevision = reservedPersistenceRevision;
				persistenceAvailable = true;
				LastPersistenceError = string.Empty;
				NoteRestoredBackup();
			}
			catch (Exception ex) when (IsPersistenceException(ex))
			{
				slotsData = CloneSlotsData(lastDurableSlotsData) ?? slotsData ?? CampaignProgression.CreateEmptySlots(campaign.CampaignId, campaign.GetOrderedLevelIds());
				persistenceAvailable = false;
				LastPersistenceError = "Could not load campaign slots: " + ex.Message;
				UnityEngine.Debug.LogWarning("[CampaignProgressService] " + LastPersistenceError, this);
			}
			NotifyProgressChangedSafely();
		}

		public void ResetLocalProgress()
		{
			if (HasSelectedSlot)
			{
				DeleteSlot(SelectedSlotIndex);
			}
		}

		private void InitializeStore()
		{
			if (IsBuildSmokeRun)
			{
				saveStore = new TransientCampaignSaveSlotsStore();
				return;
			}
			if (RoyaleSession.IsEndlessServer)
			{
				saveStore = new JsonCampaignSaveSlotsStore(ServerSavePath, keepBackups: true);
				return;
			}
			if (RoyaleSession.IsDedicatedServer)
			{
				saveStore = new TransientCampaignSaveSlotsStore();
				return;
			}
			string text = (string.IsNullOrWhiteSpace(saveFileName) ? "campaign-save-slots.json" : Path.GetFileName(saveFileName.Trim()));
			if (string.Equals(text, "campaign-progress.json", StringComparison.OrdinalIgnoreCase))
			{
				text = "campaign-save-slots.json";
			}
			LegacyProductDataMigration.ImportFileIfNeeded(text);
			string localPath = Path.Combine(global::RecoveryIsolation.PersistentDataPath, text);
			try
			{
				saveStore = SteamCampaignCloudStoreFactory.Create(localPath);
			}
			catch (Exception ex) when (IsPersistenceException(ex))
			{
				UnityEngine.Debug.LogWarning("Steam profile could not be opened; original saves retained: " + ex.Message, this);
				saveStore = new UnavailableCampaignSaveSlotsStore(ex);
			}
		}

		private void NoteRestoredBackup()
		{
			if (saveStore is ICampaignSaveBackupSource campaignSaveBackupSource && campaignSaveBackupSource.TryGetRestoredBackup(out var path, out var utc))
			{
				if (!string.Equals(path, backupRestoreNoticeShownFor, StringComparison.OrdinalIgnoreCase))
				{
					backupRestoreNoticePath = path;
					backupRestoreNoticeUtc = utc;
				}
			}
			else
			{
				backupRestoreNoticePath = null;
			}
		}

		internal bool TryTakeBackupRestoreNotice(out string notice)
		{
			notice = null;
			if (backupRestoreNoticePath == null)
			{
				return false;
			}
			backupRestoreNoticeShownFor = backupRestoreNoticePath;
			backupRestoreNoticePath = null;
			notice = GameLocalization.Format("Your save file could not be read, so it was restored from the backup of {0}. The damaged file was kept.", backupRestoreNoticeUtc.ToLocalTime().ToString("g", GameLocalization.Culture));
			return true;
		}

		internal string CloudSaveLastPlayed(bool remote)
		{
			return (saveStore as CampaignCloudSaveStore)?.LastPlayed(remote) ?? "—";
		}

		internal void ResolveCloudSaveConflict(bool useCloud)
		{
			if (!(NetworkManager.Singleton != null) || !NetworkManager.Singleton.IsListening)
			{
				CompleteNeedleAutosaveForShutdown();
				if (saveStore is CampaignCloudSaveStore campaignCloudSaveStore && campaignCloudSaveStore.ResolveConflict(useCloud))
				{
					Reload();
				}
			}
		}

		private bool TryValidateCampaign()
		{
			if (campaign == null)
			{
				return SetError("No campaign definition is assigned.");
			}
			if (!campaign.Validate(out var error))
			{
				return SetError(error);
			}
			return ClearError();
		}

		private void EnsureSlotsData()
		{
			if (slotsData == null)
			{
				slotsData = CampaignProgression.CreateEmptySlots(campaign?.CampaignId, campaign?.GetOrderedLevelIds());
			}
		}

		private bool CanMutateActiveRun()
		{
			if (!CanWriteCampaign())
			{
				return false;
			}
			EnsureSlotsData();
			CampaignSaveData activeSlot = ActiveSlot;
			if (activeSlot == null || !activeSlot.occupied)
			{
				return SetError("Select or create a campaign slot first.");
			}
			return true;
		}

		private bool CanMutateDurableRun()
		{
			if (IsDeveloperPreviewActive)
			{
				return SetError("Developer preview is read-only. Use DEV NEXT MAP to keep browsing without changing the selected save.");
			}
			return CanMutateActiveRun();
		}

		private bool CanWriteCampaign()
		{
			if (!HasWriteAuthority())
			{
				return SetError("Only the host can write shared campaign progress.");
			}
			if (!persistenceAvailable && !TryRestorePersistenceAvailability())
			{
				return false;
			}
			return ClearError();
		}

		private static bool HasWriteAuthority()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton == null) && singleton.IsListening)
			{
				return singleton.IsServer;
			}
			return true;
		}

		private void PreserveOriginalBeforeNeedleRepair(CampaignSaveSlotsData data)
		{
			if (!CampaignProgression.NeedsNeedleCollectionRepair(data))
			{
				return;
			}
			string text;
			try
			{
				lock (saveIoGate)
				{
					text = (saveStore as ICampaignSaveSlotsPreservation)?.PreserveCopy("needle-repair");
					(saveStore as ICampaignSaveBackupSource)?.BackupBeforeRewrite("needle repair");
				}
			}
			catch (Exception ex) when (IsPersistenceException(ex))
			{
				throw new InvalidDataException("Could not keep a copy of the save before repairing its needle collection; preserve the original save.", ex);
			}
			UnityEngine.Debug.LogWarning("[CampaignProgressService] Repairing needle data that no longer fits its runs (collection entries or a pending needle). Original kept at: " + (text ?? "(no file on disk)"), this);
		}

		private bool TryRestorePersistenceAvailability()
		{
			try
			{
				CampaignSaveSlotsData campaignSaveSlotsData;
				lock (saveIoGate)
				{
					campaignSaveSlotsData = saveStore?.Load();
				}
				if (campaignSaveSlotsData == null)
				{
					return SetError("Campaign storage is unavailable and contains no recoverable save snapshot.");
				}
				PreserveOriginalBeforeNeedleRepair(campaignSaveSlotsData);
				CampaignProgression.NormalizeSlots(campaignSaveSlotsData, campaign.CampaignId, campaign.GetOrderedLevelIds());
				slotsData = campaignSaveSlotsData;
				lastDurableSlotsData = CloneSlotsData(campaignSaveSlotsData);
				reservedPersistenceRevision = Math.Max(0L, campaignSaveSlotsData.transactionRevision);
				latestSynchronousPersistenceRevision = reservedPersistenceRevision;
				persistenceAvailable = true;
				NoteRestoredBackup();
				return ClearError();
			}
			catch (Exception ex) when (IsPersistenceException(ex))
			{
				persistenceAvailable = false;
				return SetError("Campaign storage is still unavailable: " + ex.Message);
			}
		}

		private bool IsUnlockedDestination(int levelIndex)
		{
			if (ActiveSlot == null || levelIndex < 0 || levelIndex > ActiveSlot.highestUnlockedLevelIndex || campaign == null || levelIndex >= campaign.LevelCount)
			{
				return SetError("The destination campaign job is not unlocked.");
			}
			return true;
		}

		private bool SaveAndNotify()
		{
			if (campaign == null || saveStore == null || slotsData == null)
			{
				persistenceAvailable = false;
				UnityEngine.Debug.LogWarning("Campaign save skipped because its existing context is unavailable; the original save was preserved.");
				return false;
			}
			bool result = false;
			long transactionRevision = slotsData?.transactionRevision ?? 0;
			FinishNeedleAutosaveBeforeSynchronousSave();
			Interlocked.Increment(ref synchronousWritesInFlight);
			try
			{
				CampaignProgression.NormalizeSlots(slotsData, campaign.CampaignId, campaign.GetOrderedLevelIds());
				lock (saveIoGate)
				{
					if (slotsData.transactionRevision < reservedPersistenceRevision)
					{
						slotsData.transactionRevision = reservedPersistenceRevision;
					}
					saveStore.Save(slotsData);
					reservedPersistenceRevision = Math.Max(reservedPersistenceRevision, slotsData.transactionRevision);
					latestSynchronousPersistenceRevision = Math.Max(latestSynchronousPersistenceRevision, slotsData.transactionRevision);
					lastDurableSlotsData = CloneSlotsData(slotsData);
				}
				persistenceAvailable = true;
				LastPersistenceError = string.Empty;
				result = true;
			}
			catch (Exception ex) when (IsPersistenceException(ex))
			{
				if (slotsData != null)
				{
					slotsData.transactionRevision = transactionRevision;
				}
				string text = "Could not save campaign slots: " + ex.Message;
				try
				{
					CampaignSaveSlotsData campaignSaveSlotsData;
					lock (saveIoGate)
					{
						campaignSaveSlotsData = saveStore?.Load();
					}
					if (campaignSaveSlotsData == null)
					{
						throw new InvalidDataException("The campaign store returned no durable snapshot after a failed save.");
					}
					slotsData = campaignSaveSlotsData;
					CampaignProgression.NormalizeSlots(slotsData, campaign.CampaignId, campaign.GetOrderedLevelIds());
					lastDurableSlotsData = CloneSlotsData(slotsData);
					reservedPersistenceRevision = Math.Max(reservedPersistenceRevision, slotsData.transactionRevision);
					latestSynchronousPersistenceRevision = Math.Max(latestSynchronousPersistenceRevision, slotsData.transactionRevision);
					persistenceAvailable = true;
				}
				catch (Exception ex2) when (IsPersistenceException(ex2))
				{
					slotsData = CloneSlotsData(lastDurableSlotsData) ?? slotsData;
					persistenceAvailable = false;
					text = text + " Recovery also failed: " + ex2.Message;
				}
				LastPersistenceError = text;
			}
			finally
			{
				Interlocked.Decrement(ref synchronousWritesInFlight);
			}
			NotifyProgressChangedSafely();
			return result;
		}

		private void NotifyProgressChangedSafely()
		{
			Delegate[] array = ProgressChanged?.GetInvocationList();
			if (array == null)
			{
				return;
			}
			for (int i = 0; i < array.Length; i++)
			{
				try
				{
					((Action)array[i])();
				}
				catch (Exception exception)
				{
					UnityEngine.Debug.LogException(exception, this);
				}
			}
		}

		private void NotifyLevelRecordedSafely(CampaignLevelResult result)
		{
			Delegate[] array = LevelRecorded?.GetInvocationList();
			if (array == null)
			{
				return;
			}
			for (int i = 0; i < array.Length; i++)
			{
				try
				{
					((Action<CampaignLevelResult>)array[i])(result);
				}
				catch (Exception exception)
				{
					UnityEngine.Debug.LogException(exception, this);
				}
			}
		}

		private void StartNeedleAutosave(NeedleAutosaveJob job)
		{
			if (job != null && needleAutosaveTask == null)
			{
				needleAutosaveTask = Task.Run(() => ExecuteNeedleAutosave(job));
			}
		}

		private NeedleAutosaveResult ExecuteNeedleAutosave(NeedleAutosaveJob job)
		{
			Stopwatch stopwatch = Stopwatch.StartNew();
			try
			{
				if (job == null || job.Snapshot == null || job.Store == null || job.Epoch != Volatile.Read(ref persistenceEpoch))
				{
					return new NeedleAutosaveResult(job, saved: false, superseded: true, string.Empty, 0.0);
				}
				lock (saveIoGate)
				{
					if (job.Epoch != Volatile.Read(ref persistenceEpoch) || Interlocked.Read(ref latestSynchronousPersistenceRevision) >= job.ReservedRevision)
					{
						stopwatch.Stop();
						return new NeedleAutosaveResult(job, saved: false, superseded: true, string.Empty, stopwatch.Elapsed.TotalMilliseconds);
					}
					job.Store.Save(job.Snapshot);
				}
				stopwatch.Stop();
				return new NeedleAutosaveResult(job, saved: true, superseded: false, string.Empty, stopwatch.Elapsed.TotalMilliseconds);
			}
			catch (Exception ex) when (IsPersistenceException(ex))
			{
				stopwatch.Stop();
				return new NeedleAutosaveResult(job, saved: false, superseded: false, ex.Message, stopwatch.Elapsed.TotalMilliseconds);
			}
		}

		private void PollNeedleAutosave()
		{
			if (needleAutosaveTask == null || !needleAutosaveTask.IsCompleted)
			{
				return;
			}
			NeedleAutosaveResult needleAutosaveResult;
			try
			{
				needleAutosaveResult = needleAutosaveTask.GetAwaiter().GetResult();
			}
			catch (Exception ex)
			{
				needleAutosaveResult = new NeedleAutosaveResult(null, saved: false, superseded: false, ex.Message, 0.0);
			}
			needleAutosaveTask = null;
			lastNeedleAutosaveMilliseconds = needleAutosaveResult.ElapsedMilliseconds;
			if (needleAutosaveResult.Saved && needleAutosaveResult.Job != null && needleAutosaveResult.Job.Epoch == Volatile.Read(ref persistenceEpoch) && needleAutosaveResult.Job.ReservedRevision >= latestSynchronousPersistenceRevision)
			{
				completedNeedleAutosaveCount++;
				reservedPersistenceRevision = Math.Max(reservedPersistenceRevision, needleAutosaveResult.Job.Snapshot.transactionRevision);
				if (slotsData != null && slotsData.transactionRevision < needleAutosaveResult.Job.Snapshot.transactionRevision)
				{
					slotsData.transactionRevision = needleAutosaveResult.Job.Snapshot.transactionRevision;
				}
				lastDurableSlotsData = needleAutosaveResult.Job.Snapshot;
				persistenceAvailable = true;
				LastPersistenceError = string.Empty;
			}
			else if (!needleAutosaveResult.Superseded && !string.IsNullOrWhiteSpace(needleAutosaveResult.Error))
			{
				LastPersistenceError = "Could not autosave the needle run: " + needleAutosaveResult.Error;
				UnityEngine.Debug.LogWarning("[CampaignProgressService] " + LastPersistenceError, this);
			}
			NeedleAutosaveJob needleAutosaveJob = coalescedNeedleAutosave;
			coalescedNeedleAutosave = null;
			if (needleAutosaveJob != null && needleAutosaveJob.Epoch == Volatile.Read(ref persistenceEpoch))
			{
				StartNeedleAutosave(needleAutosaveJob);
			}
		}

		private void FinishNeedleAutosaveBeforeSynchronousSave()
		{
			coalescedNeedleAutosave = null;
			Task<NeedleAutosaveResult> task = needleAutosaveTask;
			if (task != null)
			{
				try
				{
					task.Wait();
				}
				catch (AggregateException)
				{
				}
				PollNeedleAutosave();
			}
		}

		private void CompleteNeedleAutosaveForShutdown()
		{
			Task<NeedleAutosaveResult> task = needleAutosaveTask;
			needleAutosaveTask = null;
			coalescedNeedleAutosave = null;
			if (task == null)
			{
				return;
			}
			try
			{
				task.GetAwaiter().GetResult();
			}
			catch
			{
			}
		}

		private long ReservePersistenceRevision()
		{
			long num = Math.Max(Math.Max(0L, slotsData?.transactionRevision ?? 0), Math.Max(0L, reservedPersistenceRevision));
			long num2 = (reservedPersistenceRevision = ((num == long.MaxValue) ? long.MaxValue : (num + 1)));
			if (slotsData != null && slotsData.transactionRevision < num2)
			{
				slotsData.transactionRevision = num2;
			}
			return num2;
		}

		private CampaignSaveSlotsData CreateDetachedNeedleAutosaveSnapshot()
		{
			if (slotsData == null)
			{
				return null;
			}
			CampaignSaveSlotsData campaignSaveSlotsData = new CampaignSaveSlotsData
			{
				formatVersion = slotsData.formatVersion,
				transactionRevision = slotsData.transactionRevision,
				selectedSlotIndex = slotsData.selectedSlotIndex,
                lastSkyPalette = slotsData.lastSkyPalette,
				slots = new List<CampaignSaveData>(slotsData.slots?.Count ?? 0)
			};
			for (int i = 0; i < (slotsData.slots?.Count ?? 0); i++)
			{
				CampaignSaveData campaignSaveData = slotsData.slots[i];
				if (i == slotsData.selectedSlotIndex)
				{
					campaignSaveSlotsData.slots.Add(campaignSaveData?.CloneSharingRunLists());
					continue;
				}
				CampaignSaveData campaignSaveData2 = ((lastDurableSlotsData?.slots != null && i < lastDurableSlotsData.slots.Count) ? lastDurableSlotsData.slots[i] : null);
				campaignSaveSlotsData.slots.Add(campaignSaveData2 ?? campaignSaveData?.CloneManaged());
			}
			return campaignSaveSlotsData;
		}

		private static long PreviousRevision(long revision)
		{
			if (revision > 0 && revision != long.MaxValue)
			{
				return revision - 1;
			}
			return revision;
		}

		private static CampaignSaveSlotsData CloneSlotsData(CampaignSaveSlotsData data)
		{
			return data?.CloneManaged();
		}

		private static NeedleRunSaveData CloneNeedleRun(NeedleRunSaveData data)
		{
			return data?.CloneManaged();
		}

		private bool SetError(string message)
		{
			LastPersistenceError = message ?? string.Empty;
			return false;
		}

		private bool ClearError()
		{
			LastPersistenceError = string.Empty;
			return true;
		}

		private static bool IsValidSlotIndex(int slotIndex)
		{
			if (slotIndex >= 0)
			{
				return slotIndex < 50;
			}
			return false;
		}

		private static int SaturatingAdd(int current, int amount)
		{
			current = Math.Max(0, current);
			amount = Math.Max(0, amount);
			if (current <= int.MaxValue - amount)
			{
				return current + amount;
			}
			return int.MaxValue;
		}

		private static void StampLastPlayed(CampaignSaveData slot)
		{
			slot.lastPlayedUtc = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
			slot.lastPlayedVersion = NewerVersionSave.CurrentVersion;
		}

		public bool PreserveCopyBeforeNewerVersionSlot(int slotIndex)
		{
			if (!IsValidSlotIndex(slotIndex) || slotsData?.slots == null || slotIndex >= slotsData.slots.Count)
			{
				return false;
			}
			CampaignSaveData campaignSaveData = slotsData.slots[slotIndex];
			if (campaignSaveData == null || !NewerVersionSave.HasNewerContent(campaignSaveData) || string.Equals(campaignSaveData.lastPlayedVersion, NewerVersionSave.CurrentVersion, StringComparison.Ordinal))
			{
				return true;
			}
			try
			{
				string text;
				lock (saveIoGate)
				{
					text = (saveStore as ICampaignSaveSlotsPreservation)?.PreserveCopy("newer-version");
					(saveStore as ICampaignSaveBackupSource)?.BackupBeforeRewrite("newer-version save");
				}
				UnityEngine.Debug.Log(string.Format("[{0}] Save {1} was last played on a newer version; ", "CampaignProgressService", slotIndex + 1) + "original kept at: " + (text ?? "(no file on disk)"), this);
				return true;
			}
			catch (Exception ex) when (IsPersistenceException(ex))
			{
				SetError(GameLocalization.Text("Could not keep a copy of this save before opening it, so it was not opened. Nothing was changed."));
				UnityEngine.Debug.LogWarning("[CampaignProgressService] " + ex.Message, this);
				return false;
			}
		}

		private static bool IsPersistenceException(Exception exception)
		{
			if (!(exception is IOException) && !(exception is UnauthorizedAccessException) && !(exception is ArgumentException) && !(exception is InvalidOperationException))
			{
				return exception is InvalidDataException;
			}
			return true;
		}
	}
}



