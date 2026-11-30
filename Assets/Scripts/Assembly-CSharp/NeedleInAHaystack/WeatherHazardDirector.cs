using System;
using NeedleInAHaystack.Gameplay;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-250)]
	[DisallowMultipleComponent]
	public sealed class WeatherHazardDirector : MonoBehaviour
	{
		public enum DebugWindMode : byte
		{
			Automatic = 0,
			ForcedOff = 1,
			ForcedOn = 2
		}

		public enum DebugWeatherScenario : byte
		{
			Automatic = 0,
			Clear = 1,
			WindOnly = 2,
			RainOnly = 3,
			CombinedStorm = 4
		}

		private const string StateMessageName = "CTRC.WeatherHazard.State.v3";

		private const float StateHeartbeatSeconds = 0.75f;

		private const float DependencyRefreshSeconds = 1f;

		private const float ElectricalRefreshSeconds = 2f;

		private const float WindRollIntervalSeconds = 45f;

		private const float RainRollIntervalSeconds = 70f;

		private const float WindWarningSeconds = 26f;

		private const float WindRampSeconds = 12f;

		private const float WindRampOutSeconds = 20f;

		private const float WindLeadInMinimumPower = 0.04f;

		private const float WindLeadInPeakPower = 0.12f;

		private const float RainRampInSeconds = 24f;

		private const float RainRampOutSeconds = 30f;

		private const float WindCooldownSeconds = 55f;

		private const float RainCooldownSeconds = 75f;

		public const float DefaultWindPower = 0.4f;

		private const float MinimumHeavyWindPower = 0.34f;

		private const float MaximumHeavyWindPower = 0.46f;

		public const float PresentationFullWindStrength = 0.7f;

		public const float DestructiveRainStrength = 0.08f;

		public const float CampfireExtinguishWindStrength = 0.3f;

		public const double NeedleStormWarningSeconds = 26.0;

		public const double NeedleFirstStormMinimumSeconds = 1080.0;

		public const double NeedleFirstStormMaximumSeconds = 1800.0;

		public const double NeedleStormMinimumDurationSeconds = 85.0;

		public const double NeedleStormMaximumDurationSeconds = 115.0;

		public const double NeedleStormHardCooldownSeconds = 3600.0;

		public const double NeedleStormRollIntervalSeconds = 600.0;

		public const int NeedleStormPityRollCount = 9;

		public const float NeedleStormRepeatRollChance = 0.08f;

		public const float GnomeTriggeredStormDelaySeconds = 10f;

		private const int GnomeTriggeredStormEventIndex = 1000000;

		public const int GnomeShredStormEventIndex = 1000001;

		public const float MartinStormDelaySeconds = 3f;

		public const int MartinStormEventBase = 3000000;

		private int martinStorms;

		private int gnomeStormEventIndex = 1000001;

		private static WeatherHazardDirector active;

		private static bool sceneHookInstalled;

		private NetworkManager boundNetworkManager;

		private bool networkCallbacksBound;

		private NetworkLevelTimer levelTimer;

		private NetworkLevelTimer subscribedLevelTimer;

		private GameLevelManager levelManager;

		private GameLevelManager subscribedLevelManager;

		private ProceduralCampaignLevel proceduralLevel;

		private OutdoorWindField windField;

		private WeatherPresentation presentation;

		private RainSurfaceWetness wetness;

		private System.Random serverRandom;

		private int revision;

		private bool serverRunInitialized;

		private double observedRunStartedAt = double.NaN;

		private double weatherTimelineStartSeconds;

		private double nextWindRollAt;

		private double nextRainRollAt;

		private double warningStartedAt;

		private double warningEndsAt;

		private double windStartedAt;

		private double windEndsAt;

		private double rainStartedAt;

		private double rainEndsAt;

		private double nextStateBroadcastAt;

		private float nextDependencyRefreshAt;

		private float nextElectricalRefreshAt;

		private bool windWarning;

		private bool heavyWindActive;

		private bool raining;

		private bool nightWindActive;

		private bool nightRainActive;

		private long activeNightIndex = long.MinValue;

		private int activeNeedleStormIndex = -1;

		private uint runWeatherSeed = 1u;

		private float nightWeatherAmount;

		private float windPower;

		private float currentWindStrength;

		private float currentRainStrength;

		private Vector3 windDirection = Vector3.right;

		private Vector3 currentWindDirection = Vector3.right;

		private DebugWindMode debugWindMode;

		private float debugWindPower = 0.4f;

		private bool debugRainOverride;

		private bool debugRainEnabled;

		private bool gnomeTriggeredStormConsumed;

		private bool gnomeTriggeredStormScheduled;

		private bool chatStormScheduled;

		private bool gnomeStormAngerAwarded;

		private double gnomeStormWarningStartElapsed = double.PositiveInfinity;

		private double gnomeStormActiveStartElapsed = double.PositiveInfinity;

		private double gnomeStormActiveEndElapsed = double.PositiveInfinity;

		private bool campfireExtinguished;

		public static WeatherHazardDirector Active => active;

		public bool WindWarningActive
		{
			get
			{
				if (windWarning)
				{
					return debugWindMode == DebugWindMode.Automatic;
				}
				return false;
			}
		}

		public bool HeavyWindActive
		{
			get
			{
				if (debugWindMode != DebugWindMode.ForcedOn)
				{
					if (debugWindMode == DebugWindMode.Automatic)
					{
						if (!heavyWindActive)
						{
							return nightWindActive;
						}
						return true;
					}
					return false;
				}
				return true;
			}
		}

		public bool IsRaining => false;

        public float CurrentWindStrength => currentWindStrength;

		public float CurrentRainStrength => currentRainStrength;

		public bool RainElectricalHazardActive => currentRainStrength >= 0.08f;

		public float TargetWindPower
		{
			get
			{
				if (debugWindMode != DebugWindMode.ForcedOn)
				{
					return windPower;
				}
				return debugWindPower;
			}
		}

		public Vector3 WindDirection => currentWindDirection;

		public bool IsGreenBiome
		{
			get
			{
				if (proceduralLevel != null && proceduralLevel.ActiveBiome != null)
				{
					return proceduralLevel.ActiveBiome.GreenBiome;
				}
				return false;
			}
		}

		public DebugWindMode WindDebugMode => debugWindMode;

		public bool HasRainDebugOverride => debugRainOverride;

		public bool CampfireExtinguished => campfireExtinguished;

		public bool GnomeTriggeredStormConsumed => gnomeTriggeredStormConsumed;

		public bool NightWeatherActive => nightWindActive;

		public bool NightRainScheduled => false;

		public long ActiveNightIndex => activeNightIndex;

		public bool CombinedStormActive
		{
			get
			{
				if (HeavyWindActive)
				{
					return IsRaining;
				}
				return false;
			}
		}

		public bool CombinedStormWarningActive
		{
			get
			{
				if (NeedleGameMode.ProjectEnabled)
				{
					return WindWarningActive;
				}
				return false;
			}
		}

		public float CombinedStormWarningProgress01
		{
			get
			{
				if (!CombinedStormWarningActive || warningEndsAt <= warningStartedAt)
				{
					return 0f;
				}
				return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp((float)warningStartedAt, (float)warningEndsAt, (float)GetSynchronizedTime()));
			}
		}

		public int ActiveNeedleStormIndex => activeNeedleStormIndex;

		public double NextNeedleStormActiveElapsed
		{
			get
			{
				double num = ((levelTimer != null && levelTimer.IsRunning) ? Math.Max(0.0, levelTimer.ElapsedSeconds) : 0.0);
				HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
				if (activeLocalDirector != null && activeLocalDirector.IsSpawned)
				{
					DailyQuotaState dailyQuota = activeLocalDirector.DailyQuota;
					if (!dailyQuota.Started || dailyQuota.Rate <= 0f || (dailyQuota.CanPay(activeLocalDirector.CrewCash) && !dailyQuota.Failed))
					{
						return double.PositiveInfinity;
					}
					double synchronizedTime = GetSynchronizedTime();
					activeLocalDirector.GetDailyQuotaWeather(synchronizedTime, out var _, out var _, out var _, out var activeStart, out var _);
					return num + Math.Max(0.0, activeStart - synchronizedTime);
				}
				return double.PositiveInfinity;
			}
		}

		public float WindWarningSecondsRemaining
		{
			get
			{
				if (!windWarning || debugWindMode != DebugWindMode.Automatic)
				{
					return 0f;
				}
				return Mathf.Max(0f, (float)(warningEndsAt - GetSynchronizedTime()));
			}
		}

		public bool ChatStormRunning
		{
			get
			{
				if (gnomeTriggeredStormScheduled)
				{
					return chatStormScheduled;
				}
				return false;
			}
		}

		public event Action StateChanged;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			active = null;
			if (sceneHookInstalled)
			{
				SceneManager.sceneLoaded -= HandleSceneLoaded;
			}
			sceneHookInstalled = false;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void InstallSceneHook()
		{
			_ = NeedleGameMode.ProjectEnabled;
			if (!sceneHookInstalled)
			{
				SceneManager.sceneLoaded += HandleSceneLoaded;
				sceneHookInstalled = true;
			}
		}

		private static void HandleSceneLoaded(Scene _, LoadSceneMode __)
		{
			EnsureInstalled();
		}

		public static WeatherHazardDirector EnsureInstalled()
		{
			_ = NeedleGameMode.ProjectEnabled;
			if (active != null)
			{
				return active;
			}
			WeatherHazardDirector weatherHazardDirector = UnityEngine.Object.FindFirstObjectByType<WeatherHazardDirector>();
			if (weatherHazardDirector != null)
			{
				active = weatherHazardDirector;
				return weatherHazardDirector;
			}
			NetworkLevelTimer networkLevelTimer = UnityEngine.Object.FindFirstObjectByType<NetworkLevelTimer>();
			ProceduralCampaignLevel proceduralCampaignLevel = ((networkLevelTimer != null) ? ProceduralCampaignLevel.FindForScene(networkLevelTimer) : null);
			if (networkLevelTimer == null && proceduralCampaignLevel == null)
			{
				return null;
			}
			return new GameObject("[Runtime] Weather Hazard Director").AddComponent<WeatherHazardDirector>();
		}

		private void Awake()
		{
			_ = NeedleGameMode.ProjectEnabled;
			if (active != null && active != this)
			{
				UnityEngine.Object.Destroy(base.gameObject);
				return;
			}
			active = this;
			presentation = base.gameObject.GetComponent<WeatherPresentation>();
			if (presentation == null)
			{
				presentation = base.gameObject.AddComponent<WeatherPresentation>();
			}
			wetness = base.gameObject.GetComponent<RainSurfaceWetness>();
			if (wetness == null)
			{
				wetness = base.gameObject.AddComponent<RainSurfaceWetness>();
			}
			RefreshDependencies(immediate: true);
		}

		private void OnEnable()
		{
			RefreshDependencies(immediate: true);
		}

		private void OnDisable()
		{
			BindLevelManager(null);
			BindLevelTimer(null);
			UnbindNetworkManager();
			if (windField != null)
			{
				windField.ConfigureRuntime(enabled: false, windDirection, 0f, new Vector3(224f, 48f, 224f));
			}
			wetness?.SetWetness(0f);
		}

		private void OnDestroy()
		{
			if (active == this)
			{
				active = null;
			}
			UnbindNetworkManager();
		}

		private void Update()
		{
			if (Time.unscaledTime >= nextDependencyRefreshAt)
			{
				RefreshDependencies(immediate: false);
				nextDependencyRefreshAt = Time.unscaledTime + 1f;
			}
			nightWeatherAmount = ResolveNightWeatherAmount();
			if (HasServerAuthority())
			{
				TickServerTimeline();
				if (Time.unscaledTimeAsDouble >= nextStateBroadcastAt)
				{
					BroadcastState();
					nextStateBroadcastAt = Time.unscaledTimeAsDouble + 0.75;
				}
			}
			else
			{
				currentWindStrength = ResolveCurrentWindStrength(GetSynchronizedTime());
				currentRainStrength = ResolveCurrentRainStrength(GetSynchronizedTime());
			}
			currentWindDirection = ComputeSynchronizedWindDirection(windDirection, GetSynchronizedTime());
			wetness?.SetWetness(currentRainStrength);
			presentation?.Apply(this);
			if (!NeedleGameMode.ProjectEnabled && Time.unscaledTime >= nextElectricalRefreshAt)
			{
				WeatherElectricalHazard.EnsureMissionHazardsInstalled();
				nextElectricalRefreshAt = Time.unscaledTime + 2f;
			}
		}

		private void FixedUpdate()
		{
			if (HasServerAuthority() && !(windField == null))
			{
				windField.ConfigureRuntime(currentWindStrength > 0.01f, currentWindDirection, currentWindStrength, new Vector3(224f, 48f, 224f), suppressNightWind: true);
			}
		}

		private void RefreshDependencies(bool immediate)
		{
			NetworkLevelTimer networkLevelTimer = ((levelTimer != null) ? levelTimer : UnityEngine.Object.FindFirstObjectByType<NetworkLevelTimer>());
			BindLevelTimer(networkLevelTimer);
			GameLevelManager manager = ((levelManager != null) ? levelManager : ((networkLevelTimer != null) ? networkLevelTimer.GetComponent<GameLevelManager>() : UnityEngine.Object.FindFirstObjectByType<GameLevelManager>()));
			BindLevelManager(manager);
			if (proceduralLevel == null)
			{
				proceduralLevel = ((networkLevelTimer != null) ? ProceduralCampaignLevel.FindForScene(networkLevelTimer) : ProceduralCampaignLevel.FindForScene(this));
			}
			if (windField == null)
			{
				windField = UnityEngine.Object.FindFirstObjectByType<OutdoorWindField>();
			}
			if (windField == null)
			{
				_ = NeedleGameMode.ProjectEnabled;
				windField = GetComponent<OutdoorWindField>();
				if (windField == null)
				{
					windField = base.gameObject.AddComponent<OutdoorWindField>();
				}
			}
			BindNetworkManager(NetworkManager.Singleton);
			if (immediate)
			{
				if (!NeedleGameMode.ProjectEnabled)
				{
					WeatherElectricalHazard.EnsureMissionHazardsInstalled();
				}
				presentation?.Apply(this);
			}
		}

		private void BindLevelTimer(NetworkLevelTimer timer)
		{
			if (subscribedLevelTimer == timer)
			{
				levelTimer = timer;
				return;
			}
			if (subscribedLevelTimer != null)
			{
				subscribedLevelTimer.Changed -= HandleLevelTimerChanged;
			}
			subscribedLevelTimer = timer;
			levelTimer = timer;
			if (subscribedLevelTimer != null)
			{
				subscribedLevelTimer.Changed += HandleLevelTimerChanged;
			}
		}

		private void BindLevelManager(GameLevelManager manager)
		{
			if (subscribedLevelManager == manager)
			{
				levelManager = manager;
				return;
			}
			if (subscribedLevelManager != null)
			{
				subscribedLevelManager.LevelReset -= HandleExplicitLevelReset;
			}
			subscribedLevelManager = manager;
			levelManager = manager;
			if (subscribedLevelManager != null)
			{
				subscribedLevelManager.LevelReset += HandleExplicitLevelReset;
			}
		}

		private void HandleExplicitLevelReset()
		{
			if (HasServerAuthority())
			{
				InitializeServerRun();
			}
			else
			{
				ResetLocalStateForFreshRun((levelTimer != null) ? levelTimer.StartedAtServerTime : 0.0);
			}
		}

		private void HandleLevelTimerChanged()
		{
			if (levelTimer == null || !levelTimer.IsRunning)
			{
				return;
			}
			double startedAtServerTime = levelTimer.StartedAtServerTime;
			if (!serverRunInitialized || !Approximately(observedRunStartedAt, startedAtServerTime))
			{
				if (HasServerAuthority())
				{
					InitializeServerRun();
				}
				else
				{
					ResetLocalStateForFreshRun(startedAtServerTime);
				}
			}
		}

		private void BindNetworkManager(NetworkManager manager)
		{
			if (boundNetworkManager != manager)
			{
				UnbindNetworkManager();
				boundNetworkManager = manager;
			}
			if (!networkCallbacksBound && !(boundNetworkManager == null) && boundNetworkManager.IsListening && boundNetworkManager.CustomMessagingManager != null)
			{
				boundNetworkManager.CustomMessagingManager.RegisterNamedMessageHandler("CTRC.WeatherHazard.State.v3", HandleStateMessage);
				boundNetworkManager.OnClientConnectedCallback += HandleClientConnected;
				networkCallbacksBound = true;
				if (boundNetworkManager.IsServer)
				{
					BroadcastState();
				}
			}
		}

		private void UnbindNetworkManager()
		{
			if (boundNetworkManager == null)
			{
				networkCallbacksBound = false;
				boundNetworkManager = null;
				return;
			}
			if (networkCallbacksBound && boundNetworkManager.CustomMessagingManager != null)
			{
				boundNetworkManager.CustomMessagingManager.UnregisterNamedMessageHandler("CTRC.WeatherHazard.State.v3");
			}
			if (networkCallbacksBound)
			{
				boundNetworkManager.OnClientConnectedCallback -= HandleClientConnected;
			}
			networkCallbacksBound = false;
			boundNetworkManager = null;
		}

		private void HandleClientConnected(ulong clientId)
		{
			if (!(boundNetworkManager == null) && boundNetworkManager.IsServer && clientId != 0L)
			{
				SendStateToClient(clientId);
			}
		}

		private void TickServerTimeline()
		{
			if (levelTimer == null || !levelTimer.IsRunning)
			{
				bool flag = false;
				if (windWarning || heavyWindActive || nightWindActive || windPower > 0.001f)
				{
					windWarning = false;
					heavyWindActive = false;
					nightWindActive = false;
					windPower = 0f;
					flag = true;
				}
				if (raining || nightRainActive)
				{
					raining = false;
					nightRainActive = false;
					flag = true;
				}
				activeNightIndex = long.MinValue;
				activeNeedleStormIndex = -1;
				nightWeatherAmount = 0f;
				currentRainStrength = 0f;
				SetCurrentWindStrength((debugWindMode == DebugWindMode.ForcedOn) ? (debugWindPower * ComputeSynchronizedGustMultiplier(GetSynchronizedTime())) : 0f);
				RefreshCampfireExtinguishedState();
				if (flag)
				{
					revision++;
					NotifyStateChanged(broadcast: true);
				}
			}
			else
			{
				if (!serverRunInitialized || !Approximately(observedRunStartedAt, levelTimer.StartedAtServerTime))
				{
					InitializeServerRun();
				}
				double elapsedSeconds = levelTimer.ElapsedSeconds;
				double synchronizedTime = GetSynchronizedTime();
				if (NeedleGameMode.ProjectEnabled)
				{
					nightWeatherAmount = 0f;
					TickNeedleStormTimeline(ResolveWeatherElapsed(elapsedSeconds, weatherTimelineStartSeconds), synchronizedTime);
				}
				else
				{
					nightWeatherAmount = RunClock.NightAmount(elapsedSeconds);
					TickNightWeather(elapsedSeconds);
				}
				float num = ResolveCurrentWindStrength(synchronizedTime);
				SetCurrentWindStrength(num);
				currentRainStrength = ResolveCurrentRainStrength(synchronizedTime);
				RefreshCampfireExtinguishedState();
			}
		}

		internal static double ResolveWeatherElapsed(double sessionElapsed, double worldStartedAt)
		{
			if (!double.IsFinite(sessionElapsed))
			{
				return 0.0;
			}
			if (!double.IsFinite(worldStartedAt))
			{
				worldStartedAt = 0.0;
			}
			return Math.Max(0.0, sessionElapsed - Math.Max(0.0, worldStartedAt));
		}

		private void InitializeServerRun()
		{
			serverRunInitialized = true;
			observedRunStartedAt = ((levelTimer != null) ? levelTimer.StartedAtServerTime : 0.0);
			weatherTimelineStartSeconds = CampaignProgressService.Instance?.ActiveWeatherTimelineStartSeconds ?? 0.0;
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			int num = ((activeServerDirector != null) ? activeServerDirector.LayoutSeed : 0);
			uint num2 = ((num != 0) ? ((uint)num) : ((proceduralLevel != null && proceduralLevel.ActiveRecipe.ContentSeed != 0) ? proceduralLevel.ActiveRecipe.ContentSeed : StableHash(base.gameObject.scene.name)));
			if (!NeedleGameMode.ProjectEnabled)
			{
				num2 ^= (uint)Mathf.RoundToInt((float)(observedRunStartedAt * 10.0));
			}
			runWeatherSeed = ((num2 == 0) ? 1u : num2);
			serverRandom = new System.Random((int)runWeatherSeed);
			windWarning = false;
			heavyWindActive = false;
			raining = false;
			nightWindActive = false;
			nightRainActive = false;
			activeNightIndex = long.MinValue;
			activeNeedleStormIndex = -1;
			nightWeatherAmount = 0f;
			windPower = 0f;
			currentWindStrength = 0f;
			currentRainStrength = 0f;
			debugWindMode = DebugWindMode.Automatic;
			debugWindPower = 0.4f;
			debugRainOverride = false;
			debugRainEnabled = false;
			campfireExtinguished = false;
			gnomeTriggeredStormConsumed = false;
			ClearGnomeTriggeredStormSchedule();
			warningStartedAt = (warningEndsAt = (windStartedAt = (windEndsAt = 0.0)));
			rainStartedAt = (rainEndsAt = 0.0);
			nextWindRollAt = 55.0 + serverRandom.NextDouble() * 20.0;
			nextRainRollAt = 95.0 + serverRandom.NextDouble() * 35.0;
			Vector2 vector = ((proceduralLevel != null) ? proceduralLevel.ActiveRecipe.WindDirection : Vector2.right);
			windDirection = NormalizeHorizontal(new Vector3(vector.x, 0f, vector.y));
			currentWindDirection = windDirection;
			if (windField != null)
			{
				windField.ConfigureRuntime(enabled: false, windDirection, 0f, new Vector3(224f, 48f, 224f), suppressNightWind: true);
				windField.ClearPlayerWindDriftServer();
			}
			wetness?.SetWetness(0f);
			presentation?.ResetForFreshRun();
			if (!NeedleGameMode.ProjectEnabled)
			{
				WeatherElectricalHazard.ResetAllPresentationsForFreshRun();
			}
			revision++;
			NotifyStateChanged(broadcast: true);
		}

		private void ResetLocalStateForFreshRun(double runStartedAt)
		{
			serverRunInitialized = true;
			observedRunStartedAt = runStartedAt;
			windWarning = false;
			heavyWindActive = false;
			raining = false;
			nightWindActive = false;
			nightRainActive = false;
			activeNightIndex = long.MinValue;
			activeNeedleStormIndex = -1;
			nightWeatherAmount = 0f;
			windPower = 0f;
			currentWindStrength = 0f;
			currentRainStrength = 0f;
			debugWindMode = DebugWindMode.Automatic;
			debugWindPower = 0.4f;
			debugRainOverride = false;
			debugRainEnabled = false;
			campfireExtinguished = false;
			gnomeTriggeredStormConsumed = false;
			ClearGnomeTriggeredStormSchedule();
			currentWindDirection = windDirection;
			warningStartedAt = (warningEndsAt = (windStartedAt = (windEndsAt = 0.0)));
			rainStartedAt = (rainEndsAt = 0.0);
			wetness?.SetWetness(0f);
			presentation?.ResetForFreshRun();
			if (!NeedleGameMode.ProjectEnabled)
			{
				WeatherElectricalHazard.ResetAllPresentationsForFreshRun();
			}
			StateChanged?.Invoke();
		}

		private void TickNightWeather(double elapsed)
		{
			if (RunClock.TryGetNightWindow(elapsed, out var nightIndex, out var _))
			{
				if (!nightWindActive || activeNightIndex != nightIndex)
				{
					activeNightIndex = nightIndex;
					nightWindActive = true;
					nightRainActive = ShouldRainAtNight(runWeatherSeed, nightIndex);
					windWarning = false;
					heavyWindActive = false;
					raining = false;
					windPower = 0f;
					warningStartedAt = (warningEndsAt = (windStartedAt = (windEndsAt = 0.0)));
					rainStartedAt = (rainEndsAt = 0.0);
					float f = Hash01(nightIndex, runWeatherSeed ^ 0x4CF5AD43) * MathF.PI * 2f;
					windDirection = new Vector3(Mathf.Sin(f), 0f, Mathf.Cos(f));
					currentWindDirection = windDirection;
					revision++;
					NotifyStateChanged(broadcast: true);
				}
			}
			else if (nightWindActive || nightRainActive || activeNightIndex != long.MinValue)
			{
				nightWindActive = false;
				nightRainActive = false;
				activeNightIndex = long.MinValue;
				nextWindRollAt = elapsed + 55.0;
				nextRainRollAt = elapsed + 75.0;
				revision++;
				NotifyStateChanged(broadcast: true);
			}
		}

		private float ResolveNightWeatherAmount()
		{
			if (NeedleGameMode.ProjectEnabled)
			{
				return 0f;
			}
			if (!(levelTimer != null) || !levelTimer.IsRunning)
			{
				return 0f;
			}
			return RunClock.NightAmount(levelTimer.ElapsedSeconds);
		}

		public static double ResolveNeedleFirstStormActiveStart(uint runSeed)
		{
			runSeed = ((runSeed == 0) ? 1u : runSeed);
			return LerpDouble(1080.0, 1800.0, Hash01(0L, runSeed ^ 0x5F356495));
		}

		public static double ResolveNeedleStormDuration(uint runSeed, int eventIndex)
		{
			runSeed = ((runSeed == 0) ? 1u : runSeed);
			eventIndex = Math.Max(0, eventIndex);
			return LerpDouble(85.0, 115.0, Hash01(eventIndex, runSeed ^ 0x94D049BBu));
		}

		public static void ResolveGnomeTriggeredStormWindow(uint runSeed, double scheduledAtElapsed, float delaySeconds, out double warningStart, out double activeStart, out double activeEnd)
		{
			double num = ((double.IsNaN(scheduledAtElapsed) || double.IsInfinity(scheduledAtElapsed)) ? 0.0 : Math.Max(0.0, scheduledAtElapsed));
			double num2 = Math.Max(0.1, float.IsFinite(delaySeconds) ? delaySeconds : 10f);
			warningStart = num + num2;
			activeStart = warningStart + 26.0;
			activeEnd = activeStart + ResolveNeedleStormDuration(runSeed, 1000000);
		}

		public static void ResolveImmediateStormWindow(uint runSeed, double scheduledAtElapsed, out double warningStart, out double activeStart, out double activeEnd)
		{
			double num = ((double.IsNaN(scheduledAtElapsed) || double.IsInfinity(scheduledAtElapsed)) ? 0.0 : Math.Max(0.0, scheduledAtElapsed));
			warningStart = (activeStart = num);
			activeEnd = activeStart + ResolveNeedleStormDuration(runSeed, 1000000);
		}

		public static double ResolveNeedleNextStormActiveStart(uint runSeed, int eventIndex, double previousStormEnd)
		{
			runSeed = ((runSeed == 0) ? 1u : runSeed);
			eventIndex = Math.Max(1, eventIndex);
			double num = Math.Max(0.0, previousStormEnd) + 3600.0;
			for (int i = 0; i < 9; i++)
			{
				if (Hash01((long)eventIndex * 1024L + i, runSeed ^ 0x369DEA0F) < 0.08f)
				{
					return num + 26.0 + (double)i * 600.0;
				}
			}
			return num + 26.0 + 5400.0;
		}

		public static bool TryResolveNeedleStormWindow(uint runSeed, double elapsedSeconds, out int eventIndex, out double warningStart, out double activeStart, out double activeEnd)
		{
			runSeed = ((runSeed == 0) ? 1u : runSeed);
			double num = ((double.IsNaN(elapsedSeconds) || double.IsInfinity(elapsedSeconds)) ? 0.0 : Math.Max(0.0, elapsedSeconds));
			activeStart = ResolveNeedleFirstStormActiveStart(runSeed);
			eventIndex = 0;
			while (eventIndex < 512)
			{
				activeEnd = activeStart + ResolveNeedleStormDuration(runSeed, eventIndex);
				warningStart = activeStart - 26.0;
				if (num < activeEnd)
				{
					return true;
				}
				activeStart = ResolveNeedleNextStormActiveStart(runSeed, eventIndex + 1, activeEnd);
				eventIndex++;
			}
			eventIndex = -1;
			warningStart = (activeStart = (activeEnd = double.PositiveInfinity));
			return false;
		}

		private void TickNeedleStormTimeline(double elapsed, double now)
		{
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			if (activeServerDirector != null && activeServerDirector.IsSpawned)
			{
				ApplyDailyQuotaWeather(activeServerDirector, now);
				return;
			}
			ClearGnomeTriggeredStormSchedule();
			SetNeedleStormPhase(warning: false, storm: false, -1, elapsed, now, 0.0, 0.0, 0.0);
		}

		public bool TryScheduleGnomeTriggeredStormServer(float delaySeconds = 3f, bool fromChat = false)
		{
			if (!BeginGnomeTriggeredStormServer(fromChat))
			{
				return false;
			}
			ResolveGnomeTriggeredStormWindow(runWeatherSeed, GetSynchronizedTime(), delaySeconds, out gnomeStormWarningStartElapsed, out gnomeStormActiveStartElapsed, out gnomeStormActiveEndElapsed);
			return true;
		}

		public bool TryStartStormNowServer(bool fromChat = false)
		{
			if (!BeginGnomeTriggeredStormServer(fromChat))
			{
				return false;
			}
			ResolveImmediateStormWindow(runWeatherSeed, GetSynchronizedTime(), out gnomeStormWarningStartElapsed, out gnomeStormActiveStartElapsed, out gnomeStormActiveEndElapsed);
			return true;
		}

		private bool BeginGnomeTriggeredStormServer(bool fromChat = false)
		{
			HaystackDirector activeServerDirector = HaystackDirector.ActiveServerDirector;
			if (DailyQuotaPolicy.Enabled || !HasServerAuthority() || !NeedleGameMode.ProjectEnabled || activeServerDirector == null || !activeServerDirector.IsSpawned || activeServerDirector.RescueActive || activeServerDirector.IsRoyaleMatch || (activeServerDirector.IsChill && !ChatWeatherAllowed(activeServerDirector, fromChat)) || activeServerDirector.IsCompetitive || gnomeTriggeredStormScheduled || windWarning || heavyWindActive || TornadoAgent.ActiveServerTornado != null)
			{
				return false;
			}
			gnomeTriggeredStormScheduled = true;
			chatStormScheduled = fromChat;
			gnomeStormAngerAwarded = false;
			gnomeStormEventIndex = 3000000 + martinStorms++;
			return true;
		}

		private static bool ChatWeatherAllowed(HaystackDirector owner, bool fromChat)
		{
			if (fromChat)
			{
				return owner.IsStreamerMode;
			}
			return false;
		}

		public bool CancelGnomeTriggeredStormServer()
		{
			if (!HasServerAuthority() || !gnomeTriggeredStormScheduled || GetSynchronizedTime() >= gnomeStormActiveStartElapsed)
			{
				return false;
			}
			ClearGnomeTriggeredStormSchedule();
			SetNeedleStormPhase(warning: false, storm: false, -1, 0.0, 0.0, 0.0, 0.0, 0.0);
			return true;
		}

		public bool TryScheduleShreddedGnomeStormServer()
		{
			return false;
		}

		private void ApplyDailyQuotaWeather(HaystackDirector owner, double now)
		{
			if (owner.RescueActive || (owner.IsChill && !ChatStormRunning) || (owner.IsFreePlay && DailyQuotaPolicy.Enabled) || owner.IsRoyaleMatch)
			{
				ClearGnomeTriggeredStormSchedule();
				SetNeedleStormPhase(warning: false, storm: false, -1, now, now, 0.0, 0.0, 0.0);
				return;
			}
			owner.GetDailyQuotaWeather(now, out var warning, out var storm, out var warningStart, out var activeStart, out var activeEnd);
			if (warning | storm)
			{
				ClearGnomeTriggeredStormSchedule();
			}
			else if (gnomeTriggeredStormScheduled)
			{
				if (now < gnomeStormActiveEndElapsed)
				{
					bool flag = now >= gnomeStormWarningStartElapsed;
					if (now >= gnomeStormActiveStartElapsed && !gnomeStormAngerAwarded)
					{
						gnomeStormAngerAwarded = true;
						owner.AwardCrewAchievementServer(NeedleAchievement.RideOutStorm);
					}
					SetNeedleStormPhase(flag && now < gnomeStormActiveStartElapsed, now >= gnomeStormActiveStartElapsed, flag ? gnomeStormEventIndex : (-1), now, now, gnomeStormWarningStartElapsed, gnomeStormActiveStartElapsed, gnomeStormActiveEndElapsed);
					return;
				}
				ClearGnomeTriggeredStormSchedule();
			}
			SetNeedleStormPhase(warning, storm, (warning | storm) ? (2000000 + owner.DailyQuota.Day) : (-1), now, now, warningStart, activeStart, activeEnd);
		}

		private void ClearGnomeTriggeredStormSchedule()
		{
			gnomeTriggeredStormScheduled = false;
			chatStormScheduled = false;
			gnomeStormWarningStartElapsed = double.PositiveInfinity;
			gnomeStormActiveStartElapsed = double.PositiveInfinity;
			gnomeStormActiveEndElapsed = double.PositiveInfinity;
		}

		internal void StopStormAfterCrewRecoveryServer()
		{
			if (!HasServerAuthority())
			{
				return;
			}
			TornadoDirector[] array = UnityEngine.Object.FindObjectsByType<TornadoDirector>(FindObjectsSortMode.None);
			foreach (TornadoDirector tornadoDirector in array)
			{
				if (tornadoDirector.gameObject.scene == base.gameObject.scene)
				{
					tornadoDirector.DespawnAfterCrewRecoveryServer();
				}
			}
			ClearGnomeTriggeredStormSchedule();
			SetNeedleStormPhase(warning: false, storm: false, -1, 0.0, 0.0, 0.0, 0.0, 0.0);
			windField?.ClearPlayerWindDriftServer();
		}

		internal void ResetCrewRecoveryPresentation()
		{
			windWarning = (heavyWindActive = (raining = (nightWindActive = (nightRainActive = false))));
			currentWindStrength = (currentRainStrength = 0f);
			presentation?.ResetAfterCrewRecovery();
		}

		private void SetNeedleStormPhase(bool warning, bool storm, int eventIndex, double elapsed, double now, double warningStartElapsed, double activeStartElapsed, double activeEndElapsed)
		{
			if (windWarning == warning && heavyWindActive == storm && raining == storm && activeNeedleStormIndex == eventIndex && !nightWindActive && !nightRainActive && activeNightIndex == long.MinValue && (!(warning | storm) || !(Math.Abs(warningEndsAt - (now + activeStartElapsed - elapsed)) > 0.1)))
			{
				return;
			}
			windWarning = warning;
			heavyWindActive = storm;
			raining = storm;
			nightWindActive = false;
			nightRainActive = false;
			activeNightIndex = long.MinValue;
			activeNeedleStormIndex = eventIndex;
			if (warning | storm)
			{
				warningStartedAt = now + warningStartElapsed - elapsed;
				warningEndsAt = now + activeStartElapsed - elapsed;
				windStartedAt = (rainStartedAt = warningEndsAt);
				windEndsAt = (rainEndsAt = now + activeEndElapsed - elapsed);
				windPower = Mathf.Lerp(0.34f, 0.46f, Hash01(eventIndex, runWeatherSeed ^ 0xDB4F0B91u));
				if (eventIndex == 1000001)
				{
					windPower *= 0.35f;
				}
				float f = Hash01(eventIndex, runWeatherSeed ^ 0x6C8E9CF5) * MathF.PI * 2f;
				windDirection = new Vector3(Mathf.Sin(f), 0f, Mathf.Cos(f));
				currentWindDirection = windDirection;
			}
			else
			{
				warningStartedAt = (warningEndsAt = (windStartedAt = (windEndsAt = 0.0)));
				rainStartedAt = (rainEndsAt = 0.0);
				windPower = 0f;
			}
			revision++;
			NotifyStateChanged(broadcast: true);
		}

		private static double LerpDouble(double from, double to, float amount)
		{
			return from + (to - from) * (double)Mathf.Clamp01(amount);
		}

		public static bool ShouldRainAtNight(uint runSeed, long nightIndex)
		{
			return Hash01(nightIndex, runSeed ^ 0xA24BAED5u) < 0.5f;
		}

		private void TickAutomaticWind(double elapsed, double now)
		{
			if (debugWindMode != DebugWindMode.Automatic || nightWindActive)
			{
				return;
			}
			if (windWarning && now >= warningEndsAt)
			{
				windWarning = false;
				heavyWindActive = true;
				windStartedAt = now;
				windEndsAt = now + (double)RandomRange(78f, 125f);
				revision++;
				NotifyStateChanged(broadcast: true);
			}
			if (heavyWindActive && now >= windEndsAt)
			{
				heavyWindActive = false;
				windPower = 0f;
				nextWindRollAt = elapsed + 55.0;
				revision++;
				NotifyStateChanged(broadcast: true);
			}
			if (!windWarning && !heavyWindActive && !(elapsed < nextWindRollAt))
			{
				float num = ((proceduralLevel != null && proceduralLevel.ActiveRecipe.HasWind) ? 0.16f : 0f);
				float num2 = Mathf.Clamp01(ComputeEscalatingChance(elapsed, 0.055f + num, 0.78f, 1200f));
				if (serverRandom.NextDouble() <= (double)num2)
				{
					BeginWindWarning(now);
				}
				else
				{
					nextWindRollAt = elapsed + 45.0;
				}
			}
		}

		private void BeginWindWarning(double now)
		{
			windWarning = true;
			heavyWindActive = false;
			warningStartedAt = now;
			warningEndsAt = now + 26.0;
			windPower = RandomRange(0.34f, 0.46f);
			float f = RandomRange(0f, 360f) * (MathF.PI / 180f);
			windDirection = new Vector3(Mathf.Sin(f), 0f, Mathf.Cos(f));
			currentWindDirection = windDirection;
			revision++;
			NotifyStateChanged(broadcast: true);
		}

		private void TickAutomaticRain(double elapsed, double now)
		{
			if (debugRainOverride || nightWindActive)
			{
				return;
			}
			if (raining && now >= rainEndsAt)
			{
				raining = false;
				nextRainRollAt = elapsed + 75.0;
				revision++;
				NotifyStateChanged(broadcast: true);
			}
			if (!raining && !(elapsed < nextRainRollAt))
			{
				float num = ((proceduralLevel != null && proceduralLevel.ActiveRecipe.Biome == ProceduralBiomeId.StormMoor) ? 0.22f : 0f);
				float num2 = Mathf.Clamp01(ComputeEscalatingChance(elapsed, 0.035f + num, 0.46f, 1320f));
				if (serverRandom.NextDouble() <= (double)num2)
				{
					raining = true;
					rainStartedAt = now;
					rainEndsAt = now + (double)RandomRange(95f, 170f);
					revision++;
					NotifyStateChanged(broadcast: true);
				}
				else
				{
					nextRainRollAt = elapsed + 70.0;
				}
			}
		}

		private float ResolveCurrentWindStrength(double now)
		{
			if (debugWindMode == DebugWindMode.ForcedOff)
			{
				return 0f;
			}
			float num = ComputeSynchronizedGustMultiplier(now);
			if (debugWindMode == DebugWindMode.ForcedOn)
			{
				return debugWindPower * num;
			}
			float a = 0f;
			if (windWarning)
			{
				float num2 = Mathf.InverseLerp((float)warningStartedAt, (float)warningEndsAt, (float)now);
				num2 = num2 * num2 * (3f - 2f * num2);
				a = Mathf.Lerp(0.04f, 0.12f, num2);
			}
			else if (heavyWindActive)
			{
				float num3 = Mathf.Clamp01((float)((now - windStartedAt) / 12.0));
				num3 = num3 * num3 * (3f - 2f * num3);
				float num4 = Mathf.Clamp01((float)((windEndsAt - now) / 20.0));
				num4 = num4 * num4 * (3f - 2f * num4);
				a = Mathf.Lerp(0.12f, windPower, num3) * num4;
			}
			float b = (nightWindActive ? (0.4f * Mathf.Clamp01(nightWeatherAmount)) : 0f);
			return Mathf.Max(a, b) * num;
		}

		public static float ComputeSynchronizedGustMultiplier(double synchronizedTime)
		{
			if (double.IsNaN(synchronizedTime) || double.IsInfinity(synchronizedTime))
			{
				return 1f;
			}
			double num = Math.Max(0.0, synchronizedTime);
			long num2 = (long)Math.Floor(num / 13.0);
			float num3 = (float)(num - (double)num2 * 13.0);
			float num4 = Mathf.Lerp(4.5f, 8.2f, Hash01(num2, 1757159915u));
			float num5 = Mathf.Lerp(1.25f, 2.35f, Hash01(num2, 2654435769u));
			float value = Mathf.Clamp01(Mathf.Abs(num3 - num4) / num5);
			float num6 = 1f - Smooth01(value);
			num6 *= num6;
			float num7 = Mathf.Lerp(0.88f, 1.38f, Hash01(num2, 2246822507u));
			float num8 = Mathf.Sin((float)num * 0.83f) * 0.025f;
			return Mathf.Clamp(0.32f + num8 + num6 * num7, 0.28f, 1.72f);
		}

		public static Vector3 ComputeSynchronizedWindDirection(Vector3 baseDirection, double synchronizedTime)
		{
			Vector3 vector = NormalizeHorizontal(baseDirection);
			if (double.IsNaN(synchronizedTime) || double.IsInfinity(synchronizedTime))
			{
				return vector;
			}
			double num = Math.Max(0.0, synchronizedTime);
			long num2 = (long)Math.Floor(num / 6.5);
			float value = (float)((num - (double)num2 * 6.5) / 6.5);
			value = Smooth01(value);
			float a = Mathf.Lerp(-105f, 105f, Hash01(num2, 3266489909u));
			float b = Mathf.Lerp(-105f, 105f, Hash01(num2 + 1, 3266489909u));
			float num3 = Mathf.Sin((float)num * 1.17f) * 9f;
			return Quaternion.AngleAxis(Mathf.LerpAngle(a, b, value) + num3, Vector3.up) * vector;
		}

		public static float NormalizeWindForPresentation(float windStrength)
		{
			if (!float.IsFinite(windStrength))
			{
				return 0f;
			}
			return Mathf.Clamp01(Mathf.Max(0f, windStrength) / 0.7f);
		}

		private static float Hash01(long value, uint salt)
		{
			int num = (int)value ^ (int)salt;
			uint num2 = ((uint)num ^ ((uint)num >> 16)) * 2146121005;
			int num3 = (int)(num2 ^ (num2 >> 15)) * -2073254261;
			return (float)(((uint)num3 ^ ((uint)num3 >> 16)) & 0xFFFFFF) / 16777215f;
		}

		private static float Smooth01(float value)
		{
			value = Mathf.Clamp01(value);
			return value * value * (3f - 2f * value);
		}

		private float ResolveCurrentRainStrength(double now) => 0f;

        public static float ComputeRainStrength(double now, double startedAt, double endsAt, float rampInSeconds, float rampOutSeconds)
		{
			if (double.IsNaN(now) || double.IsInfinity(now) || double.IsNaN(startedAt) || double.IsInfinity(startedAt) || double.IsNaN(endsAt) || double.IsInfinity(endsAt) || !float.IsFinite(rampInSeconds) || !float.IsFinite(rampOutSeconds) || rampInSeconds <= 0f || rampOutSeconds <= 0f || endsAt <= startedAt || now <= startedAt || now >= endsAt)
			{
				return 0f;
			}
			float num = Mathf.Clamp01((float)((now - startedAt) / (double)rampInSeconds));
			float num2 = Mathf.Clamp01((float)((endsAt - now) / (double)rampOutSeconds));
			num = num * num * (3f - 2f * num);
			num2 = num2 * num2 * (3f - 2f * num2);
			return Mathf.Min(num, num2);
		}

		private void RefreshCampfireExtinguishedState()
		{
			bool tornadoActive = TornadoAgent.ActiveServerTornado != null;
			bool flag = ShouldExtinguishCampfire(IsRaining, tornadoActive, currentWindStrength, currentRainStrength);
			if (campfireExtinguished != flag)
			{
				campfireExtinguished = flag;
				revision++;
				NotifyStateChanged(broadcast: true);
			}
		}

		internal static bool ShouldExtinguishCampfire(bool isRaining, bool tornadoActive, float windStrength, float rainStrength)
		{
			if (isRaining | tornadoActive)
			{
				return true;
			}
			float num = (float.IsFinite(windStrength) ? windStrength : 0f);
			float num2 = (float.IsFinite(rainStrength) ? rainStrength : 0f);
			if (!(num >= 0.3f))
			{
				return num2 >= 0.08f;
			}
			return true;
		}

		private void SetCurrentWindStrength(float value)
		{
			value = Mathf.Clamp(value, 0f, 3f);
			if (!(Mathf.Abs(currentWindStrength - value) <= 0.005f))
			{
				currentWindStrength = value;
				StateChanged?.Invoke();
			}
		}

		public bool SetWindDebugOverrideServer(DebugWindMode mode, float power)
		{
			if (!HasServerAuthority())
			{
				return false;
			}
			debugWindMode = mode;
			debugWindPower = Mathf.Clamp(power, 0.05f, 3f);
			currentWindStrength = mode switch
			{
				DebugWindMode.ForcedOff => 0f, 
				DebugWindMode.ForcedOn => debugWindPower * ComputeSynchronizedGustMultiplier(GetSynchronizedTime()), 
				_ => ResolveCurrentWindStrength(GetSynchronizedTime()), 
			};
			RefreshCampfireExtinguishedState();
			revision++;
			NotifyStateChanged(broadcast: true);
			return true;
		}

		public bool SetForcedWindServer(bool enabled, float power)
		{
			return SetWindDebugOverrideServer(enabled ? DebugWindMode.ForcedOn : DebugWindMode.Automatic, power);
		}

		public bool SetRainDebugOverrideServer(bool useOverride, bool rainEnabled)
		{
			if (!HasServerAuthority())
			{
				return false;
			}
			debugRainOverride = useOverride;
			debugRainEnabled = rainEnabled;
			currentRainStrength = ResolveCurrentRainStrength(GetSynchronizedTime());
			RefreshCampfireExtinguishedState();
			revision++;
			NotifyStateChanged(broadcast: true);
			return true;
		}

		public bool SetDebugWeatherScenarioServer(DebugWeatherScenario scenario, float windPower)
		{
			if (!HasServerAuthority() || !Enum.IsDefined(typeof(DebugWeatherScenario), scenario))
			{
				return false;
			}
			debugWindPower = Mathf.Clamp(windPower, 0.05f, 3f);
			switch (scenario)
			{
			case DebugWeatherScenario.Automatic:
				debugWindMode = DebugWindMode.Automatic;
				debugRainOverride = false;
				break;
			case DebugWeatherScenario.Clear:
				debugWindMode = DebugWindMode.ForcedOff;
				debugRainOverride = true;
				debugRainEnabled = false;
				break;
			case DebugWeatherScenario.WindOnly:
				debugWindMode = DebugWindMode.ForcedOn;
				debugRainOverride = true;
				debugRainEnabled = false;
				break;
			case DebugWeatherScenario.RainOnly:
				debugWindMode = DebugWindMode.ForcedOff;
				debugRainOverride = true;
				debugRainEnabled = true;
				break;
			case DebugWeatherScenario.CombinedStorm:
				debugWindMode = DebugWindMode.ForcedOn;
				debugRainOverride = true;
				debugRainEnabled = true;
				break;
			}
			double synchronizedTime = GetSynchronizedTime();
			currentWindStrength = ResolveCurrentWindStrength(synchronizedTime);
			currentRainStrength = ResolveCurrentRainStrength(synchronizedTime);
			RefreshCampfireExtinguishedState();
			revision++;
			NotifyStateChanged(broadcast: true);
			return true;
		}

		public static float ComputeEscalatingChance(double elapsedSeconds, float startingChance, float maximumChance, float secondsToMaximum)
		{
			if (double.IsNaN(elapsedSeconds) || double.IsInfinity(elapsedSeconds) || !float.IsFinite(startingChance) || !float.IsFinite(maximumChance) || !float.IsFinite(secondsToMaximum) || secondsToMaximum <= 0f)
			{
				return 0f;
			}
			float num = Mathf.Clamp01((float)(Math.Max(0.0, elapsedSeconds) / (double)secondsToMaximum));
			float t = num * num * (3f - 2f * num);
			return Mathf.Lerp(Mathf.Clamp01(startingChance), Mathf.Clamp01(maximumChance), t);
		}

		public static float ComputeAnemometerDegreesPerSecond(float windStrength)
		{
			float num = NormalizeWindForPresentation(windStrength);
			if (!(num <= 0.001f))
			{
				return Mathf.Lerp(45f, 980f, Mathf.Pow(num, 0.72f));
			}
			return 0f;
		}

		public static float ComputeTornadoAnemometerDegreesPerSecond(float windStrength, float tornadoStrength)
		{
			float a = ComputeAnemometerDegreesPerSecond(windStrength);
			float num = (float.IsFinite(tornadoStrength) ? Mathf.Clamp01(tornadoStrength) : 0f);
			float t = num * num * (3f - 2f * num);
			return Mathf.Lerp(a, 2880f, t);
		}

		private void NotifyStateChanged(bool broadcast)
		{
			StateChanged?.Invoke();
			if (broadcast)
			{
				BroadcastState();
			}
		}

		private void BroadcastState()
		{
			if (boundNetworkManager == null || !boundNetworkManager.IsListening || !boundNetworkManager.IsServer || boundNetworkManager.CustomMessagingManager == null)
			{
				return;
			}
			foreach (ulong connectedClientsId in boundNetworkManager.ConnectedClientsIds)
			{
				if (connectedClientsId != 0L)
				{
					SendStateToClient(connectedClientsId);
				}
			}
		}

		private void SendStateToClient(ulong clientId)
		{
			if (boundNetworkManager?.CustomMessagingManager == null)
			{
				return;
			}
			using FastBufferWriter messageStream = CreateStateWriter();
			boundNetworkManager.CustomMessagingManager.SendNamedMessage("CTRC.WeatherHazard.State.v3", clientId, messageStream);
		}

		private FastBufferWriter CreateStateWriter()
		{
			FastBufferWriter result = new FastBufferWriter(128, Allocator.Temp);
			int value = (windWarning ? 1 : 0) | (heavyWindActive ? 2 : 0) | (raining ? 4 : 0) | (debugRainOverride ? 8 : 0) | (debugRainEnabled ? 16 : 0) | (campfireExtinguished ? 32 : 0) | (nightWindActive ? 64 : 0) | (nightRainActive ? 128 : 0);
			result.WriteValueSafe(in revision, default(FastBufferWriter.ForPrimitives));
			result.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
			byte value2 = (byte)debugWindMode;
			result.WriteValueSafe(in value2, default(FastBufferWriter.ForPrimitives));
			result.WriteValueSafe(in debugWindPower, default(FastBufferWriter.ForPrimitives));
			result.WriteValueSafe(in windPower, default(FastBufferWriter.ForPrimitives));
			result.WriteValueSafe(in currentWindStrength, default(FastBufferWriter.ForPrimitives));
			result.WriteValueSafe(in currentRainStrength, default(FastBufferWriter.ForPrimitives));
			result.WriteValueSafe(in windDirection.x, default(FastBufferWriter.ForPrimitives));
			result.WriteValueSafe(in windDirection.z, default(FastBufferWriter.ForPrimitives));
			result.WriteValueSafe(in warningStartedAt, default(FastBufferWriter.ForPrimitives));
			result.WriteValueSafe(in warningEndsAt, default(FastBufferWriter.ForPrimitives));
			result.WriteValueSafe(in windStartedAt, default(FastBufferWriter.ForPrimitives));
			result.WriteValueSafe(in windEndsAt, default(FastBufferWriter.ForPrimitives));
			result.WriteValueSafe(in rainStartedAt, default(FastBufferWriter.ForPrimitives));
			result.WriteValueSafe(in rainEndsAt, default(FastBufferWriter.ForPrimitives));
			result.WriteValueSafe(in observedRunStartedAt, default(FastBufferWriter.ForPrimitives));
			result.WriteValueSafe(in activeNightIndex, default(FastBufferWriter.ForPrimitives));
			return result;
		}

		private void HandleStateMessage(ulong senderClientId, FastBufferReader reader)
		{
			if (!(boundNetworkManager == null) && senderClientId == 0L && !boundNetworkManager.IsServer)
			{
				reader.ReadValueSafe(out int value, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out int value2, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out byte value3, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out float value4, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out float value5, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out float value6, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out float value7, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out float value8, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out float value9, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out double value10, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out double value11, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out double value12, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out double value13, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out double value14, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out double value15, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out double value16, default(FastBufferWriter.ForPrimitives));
				reader.ReadValueSafe(out long value17, default(FastBufferWriter.ForPrimitives));
				if (!(levelTimer != null) || !levelTimer.IsRunning || !(value16 + 0.0001 < levelTimer.StartedAtServerTime))
				{
					revision = value;
					windWarning = (value2 & 1) != 0;
					heavyWindActive = (value2 & 2) != 0;
					raining = (value2 & 4) != 0;
					debugRainOverride = (value2 & 8) != 0;
					debugRainEnabled = (value2 & 0x10) != 0;
					campfireExtinguished = (value2 & 0x20) != 0;
					nightWindActive = (value2 & 0x40) != 0;
					nightRainActive = (value2 & 0x80) != 0;
					debugWindMode = (DebugWindMode)(Enum.IsDefined(typeof(DebugWindMode), value3) ? value3 : 0);
					debugWindPower = Mathf.Clamp(value4, 0.05f, 3f);
					windPower = Mathf.Clamp(value5, 0f, 3f);
					currentWindStrength = Mathf.Clamp(value6, 0f, 3f);
					currentRainStrength = 0f;
					windDirection = NormalizeHorizontal(new Vector3(value8, 0f, value9));
					currentWindDirection = ComputeSynchronizedWindDirection(windDirection, GetSynchronizedTime());
					warningStartedAt = value10;
					warningEndsAt = value11;
					windStartedAt = value12;
					windEndsAt = value13;
					rainStartedAt = value14;
					rainEndsAt = value15;
					observedRunStartedAt = value16;
					activeNightIndex = value17;
					serverRunInitialized = true;
					StateChanged?.Invoke();
				}
			}
		}

		private bool HasServerAuthority()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton == null) && singleton.IsListening)
			{
				return singleton.IsServer;
			}
			return true;
		}

		private double GetSynchronizedTime()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (!(singleton != null) || !singleton.IsListening)
			{
				return Time.unscaledTimeAsDouble;
			}
			return singleton.ServerTime.Time;
		}

		private float RandomRange(float minimum, float maximum)
		{
			if (serverRandom == null)
			{
				serverRandom = new System.Random(1);
			}
			return Mathf.Lerp(minimum, maximum, (float)serverRandom.NextDouble());
		}

		private static Vector3 NormalizeHorizontal(Vector3 value)
		{
			value.y = 0f;
			if (!(value.sqrMagnitude > 0.0001f))
			{
				return Vector3.right;
			}
			return value.normalized;
		}

		private static bool Approximately(double left, double right)
		{
			if (double.IsNaN(left) || double.IsNaN(right))
			{
				return false;
			}
			return Math.Abs(left - right) <= 0.0001;
		}

		private static uint StableHash(string value)
		{
			uint num = 2166136261u;
			string text = value ?? string.Empty;
			for (int i = 0; i < text.Length; i++)
			{
				num ^= text[i];
				num *= 16777619;
			}
			return num;
		}
	}
}
