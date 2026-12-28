using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class LocalPauseSettingsService : MonoBehaviour, INetworkUpdateSystem
	{
		[SerializeField]
		private string settingsFileName = "local-settings.json";

		[SerializeField]
		private bool persistAcrossScenes = true;

		[SerializeField]
		private bool pauseOfflineSimulation = true;

		private readonly Dictionary<GameBindingAction, InputAction> bindingActions = new Dictionary<GameBindingAction, InputAction>();

		private string settingsPath;

		private float timeScaleBeforePause = 1f;

		private bool listenerPausedBeforePause;

		private bool appliedSimulationPause;

		private LocalGameSettings previewSettings;

		private RenderPipelineAsset originalQualityPipeline;

		private UniversalRenderPipelineAsset runtimePipeline;

		private RenderPipelineAsset runtimePipelineSource;

		private float authoredShadowDistance = 50f;

		private float authoredLodBias = -1f;

		private float authoredAmbientIntensity = 1f;

		private int authoredAmbientSceneHandle = int.MinValue;

		private Vector2 previousPadMove;

		private Vector2 previousPadLook;

		private Vector2 previousPadDpad;

		private bool platformLanguageResolved;

		private float nextPlatformLanguageCheckAt;

		private SteamLobbySessionAdapter platformLanguageSource;

		public static LocalPauseSettingsService Instance { get; private set; }

		public PauseSettingsModel Model { get; private set; }

		public LocalGameSettings Settings => Model?.Settings;

		public LocalGameSettings EffectiveSettings => previewSettings ?? Settings;

		public bool IsPauseMenuOpen
		{
			get
			{
				if (Model != null)
				{
					return Model.IsPauseMenuOpen;
				}
				return false;
			}
		}

		public bool IsSimulationPaused
		{
			get
			{
				if (Model != null)
				{
					return Model.IsSimulationPaused;
				}
				return false;
			}
		}

		public bool HasSettingsPreview => previewSettings != null;

		public bool LastInputWasGamepad { get; private set; }

		public string LastPersistenceError { get; private set; } = string.Empty;

		public float EffectiveMusicVolume
		{
			get
			{
				if (EffectiveSettings != null)
				{
					return EffectiveSettings.masterVolume * EffectiveSettings.musicVolume;
				}
				return 1f;
			}
		}

		public float EffectiveSfxVolume
		{
			get
			{
				if (EffectiveSettings != null)
				{
					return EffectiveSettings.masterVolume * EffectiveSettings.sfxVolume;
				}
				return 1f;
			}
		}

		public float EffectiveVoiceVolume
		{
			get
			{
				if (EffectiveSettings != null)
				{
					return EffectiveSettings.masterVolume * EffectiveSettings.voiceVolume;
				}
				return 1f;
			}
		}

		public event Action Changed;

		public event Action SettingsChanged;

		public event Action<LocalGameSettings> SettingsApplied;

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
			string text = (string.IsNullOrWhiteSpace(settingsFileName) ? "local-settings.json" : Path.GetFileName(settingsFileName.Trim()));
			LegacyProductDataMigration.ImportFileIfNeeded(text);
			settingsPath = Path.Combine(global::RecoveryIsolation.PersistentDataPath, text);
			LocalGameSettings initialSettings = LoadSettings();
			string launchLanguage = GameLocalizationSupplement.LaunchLanguage();
			if (launchLanguage != null)
			{
				initialSettings.languageCode = launchLanguage;
				initialSettings.languageChosen = true;
				Debug.Log("[TikTok] Session language: " + launchLanguage);
			}
			Model = new PauseSettingsModel(initialSettings);
			Model.Changed += HandleModelChanged;
			Model.SettingsChanged += HandleSettingsChanged;
			SceneManager.sceneLoaded += HandleSceneLoaded;
			SceneManager.activeSceneChanged += HandleActiveSceneChanged;
			CaptureAuthoredAmbientIntensity(SceneManager.GetActiveScene());
			ApplyRuntimeSettings(Model.Settings);
			this.RegisterNetworkUpdate(NetworkUpdateStage.EarlyUpdate);
		}

		private void OnDestroy()
		{
			SceneManager.sceneLoaded -= HandleSceneLoaded;
			SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
			if (Model != null)
			{
				Model.Changed -= HandleModelChanged;
				Model.SettingsChanged -= HandleSettingsChanged;
			}
			this.UnregisterAllNetworkUpdates();
			DisposeBindingActions();
			ReleaseRuntimePipeline();
			RestoreSimulationTime();
			if (Instance == this)
			{
				Instance = null;
			}
		}

		private void Update()
		{
			if (!platformLanguageResolved)
			{
				ResolvePlatformLanguage();
			}
			TrackLastInputDevice();
			InputGlyphText.RefreshBindings();
			if (Model != null && Model.IsSimulationPaused && !CanPauseSimulation(NetworkManager.Singleton))
			{
				Model.SetPauseMenuOpen(Model.IsPauseMenuOpen, allowSimulationPause: false);
			}
		}

		private void LateUpdate()
		{
			if (LastInputWasGamepad && Cursor.lockState != CursorLockMode.Locked)
			{
				ControllerMenuFocus.EnsureSelection();
			}
		}

		private void TrackLastInputDevice()
		{
			Gamepad current = Gamepad.current;
			float deadzone = Mathf.Max(0.15f, EffectiveSettings?.gamepadDeadzone ?? 0.15f);
			Vector2 current2 = current?.leftStick.ReadValue() ?? Vector2.zero;
			Vector2 current3 = current?.rightStick.ReadValue() ?? Vector2.zero;
			Vector2 vector = current?.dpad.ReadValue() ?? Vector2.zero;
			bool flag = MeaningfulStickChange(current2, previousPadMove, deadzone) || MeaningfulStickChange(current3, previousPadLook, deadzone) || ((vector - previousPadDpad).sqrMagnitude > 0.1f && vector.sqrMagnitude > 0.1f);
			previousPadMove = current2;
			previousPadLook = current3;
			previousPadDpad = vector;
			bool num = current != null && (flag || current.buttonSouth.wasPressedThisFrame || current.buttonEast.wasPressedThisFrame || current.buttonWest.wasPressedThisFrame || current.buttonNorth.wasPressedThisFrame || current.leftShoulder.wasPressedThisFrame || current.rightShoulder.wasPressedThisFrame || current.leftTrigger.wasPressedThisFrame || current.rightTrigger.wasPressedThisFrame || current.leftStickButton.wasPressedThisFrame || current.rightStickButton.wasPressedThisFrame || current.startButton.wasPressedThisFrame || current.selectButton.wasPressedThisFrame);
			Keyboard current4 = Keyboard.current;
			Mouse current5 = Mouse.current;
			bool flag2 = current5 != null && (current5.leftButton.wasPressedThisFrame || current5.rightButton.wasPressedThisFrame || current5.middleButton.wasPressedThisFrame || current5.delta.ReadValue().sqrMagnitude > 1f || current5.scroll.ReadValue().sqrMagnitude > 0.01f);
			if (!num)
			{
				SteamInputRuntime instance = SteamInputRuntime.Instance;
				if ((object)instance == null || !instance.HadInputThisFrame)
				{
					if ((current4?.anyKey.wasPressedThisFrame ?? false) | flag2)
					{
						LastInputWasGamepad = false;
					}
					return;
				}
			}
			LastInputWasGamepad = true;
		}

		private static bool MeaningfulStickChange(Vector2 current, Vector2 previous, float deadzone)
		{
			if (current.sqrMagnitude > deadzone * deadzone)
			{
				return (current - previous).sqrMagnitude > 0.0025f;
			}
			return false;
		}

		public void SetPauseMenuOpen(bool open)
		{
			bool allowSimulationPause = pauseOfflineSimulation && CanPauseSimulation(NetworkManager.Singleton);
			Model.SetPauseMenuOpen(open, allowSimulationPause);
		}

		internal static bool CanPauseSimulation(NetworkManager networkManager)
		{
			if (networkManager == null || !networkManager.IsListening)
			{
				return true;
			}
			if (!networkManager.IsHost || networkManager.ConnectedClientsIds.Count > 1)
			{
				return false;
			}
			GameNetworkSession component = networkManager.GetComponent<GameNetworkSession>();
			if (component != null)
			{
				return component.ConnectionMode == NetworkConnectionMode.DirectHost;
			}
			return false;
		}

		public void NetworkUpdate(NetworkUpdateStage updateStage)
		{
			if (appliedSimulationPause && updateStage == NetworkUpdateStage.EarlyUpdate)
			{
				NetworkManager singleton = NetworkManager.Singleton;
				if (!(singleton == null) && singleton.IsListening && singleton.IsServer && singleton.NetworkTimeSystem != null)
				{
					singleton.NetworkTimeSystem.Advance(0f - Time.unscaledDeltaTime);
				}
			}
		}

		public void TogglePauseMenu()
		{
			SetPauseMenuOpen(!IsPauseMenuOpen);
		}

		public bool TrySetLanguage(string code, out string error)
		{
			LocalGameSettings localGameSettings = CreateSettingsDraft();
			localGameSettings.languageCode = GameLocalization.NormalizeCode(code);
			localGameSettings.languageChosen = true;
			return TryCommitSettings(localGameSettings, out error);
		}

		private void ResolvePlatformLanguage()
		{
			if (Settings == null || Settings.languageChosen)
			{
				platformLanguageResolved = true;
			}
			else
			{
				if (Time.unscaledTime < nextPlatformLanguageCheckAt)
				{
					return;
				}
				nextPlatformLanguageCheckAt = Time.unscaledTime + 1f;
				if (platformLanguageSource == null)
				{
					platformLanguageSource = UnityEngine.Object.FindFirstObjectByType<SteamLobbySessionAdapter>();
				}
				string text = SteamGameLanguage.Current(platformLanguageSource);
				if (text == null)
				{
					if (Time.unscaledTime > 180f)
					{
						platformLanguageResolved = true;
					}
					return;
				}
				platformLanguageResolved = true;
				if (!(text == Settings.languageCode))
				{
					LocalGameSettings localGameSettings = CreateSettingsDraft();
					localGameSettings.languageCode = text;
					if (!TryCommitSettings(localGameSettings, out var error))
					{
						Debug.LogWarning("[LocalPauseSettingsService] Steam language " + text + " was not applied: " + error, this);
					}
				}
			}
		}

		public LocalGameSettings CreateSettingsDraft()
		{
			return Settings?.Clone() ?? new LocalGameSettings();
		}

		public bool TrySetHideNametags(bool hidden, out string error)
		{
			LocalGameSettings localGameSettings = CreateSettingsDraft();
			localGameSettings.hideNametags = hidden;
			return TryCommitSettings(localGameSettings, out error);
		}

		public bool TryPreviewSettings(LocalGameSettings draft, out string error)
		{
			if (!TryValidate(draft, out var normalized, out error))
			{
				return false;
			}
			previewSettings = normalized;
			ApplyRuntimeSettings(previewSettings);
			return true;
		}

		public void PreviewAudioSettings(LocalGameSettings draft)
		{
			previewSettings ??= Settings.Clone();
			previewSettings.masterVolume = Mathf.Clamp01(draft.masterVolume);
			previewSettings.musicVolume = Mathf.Clamp01(draft.musicVolume);
			previewSettings.sfxVolume = Mathf.Clamp01(draft.sfxVolume);
			AudioListener.volume = previewSettings.masterVolume;
		}

		public void RevertSettingsPreview()
		{
			previewSettings = null;
			ApplyRuntimeSettings(Settings);
		}

		public bool TryCommitSettings(LocalGameSettings draft, out string error)
		{
			if (!TryValidate(draft, out var normalized, out error))
			{
				return false;
			}
			if (!normalized.languageChosen && Settings != null && Settings.languageChosen && normalized.languageCode == Settings.languageCode)
			{
				normalized.languageChosen = true;
			}
			normalized.wheelGifterGoal = Mathf.Clamp(normalized.wheelGifterGoal <= 0 ? LocalGameSettings.DefaultWheelGifterGoal : normalized.wheelGifterGoal,1,100);
            var previous=Settings;
            if(previous != null)
            {
                bool changed = previous.wheelUsesLikes != normalized.wheelUsesLikes ||
                    (normalized.wheelUsesLikes && previous.WheelLikes != normalized.WheelLikes) ||
                    (!normalized.wheelUsesLikes && previous.wheelGifterGoal != normalized.wheelGifterGoal);
                normalized.wheelRuleRevision = changed ? System.DateTime.UtcNow.Ticks : previous.wheelRuleRevision;
            }
            previewSettings = null;
            Model.ReplaceSettings(normalized);
			error = LastPersistenceError;
			return string.IsNullOrEmpty(error);
		}

		public void UpdateSettings(Action<LocalGameSettings> mutation)
		{
			if (mutation == null)
			{
				throw new ArgumentNullException("mutation");
			}
			LocalGameSettings localGameSettings = CreateSettingsDraft();
			mutation(localGameSettings);
			if (!TryCommitSettings(localGameSettings, out var error))
			{
				Debug.LogWarning("[LocalPauseSettingsService] Settings update rejected: " + error, this);
			}
		}

		public void ResetSettings()
		{
			TryCommitSettings(new LocalGameSettings(), out var _);
		}

		public string GetBindingPath(GameBindingAction action)
		{
			return EffectiveSettings?.keyBindings?.Get(action) ?? LocalGameKeyBindings.CreateDefaults().Get(action);
		}

		public string GetGamepadBindingPath(GameBindingAction action)
		{
			return EffectiveSettings?.gamepadBindings?.Get(action) ?? LocalGamepadBindings.CreateDefaults().Get(action);
		}

		public Vector2 ReadMovementVector()
		{
			Vector2 vector = new Vector2(ReadBindingValue(GameBindingAction.MoveRight) - ReadBindingValue(GameBindingAction.MoveLeft), ReadBindingValue(GameBindingAction.MoveForward) - ReadBindingValue(GameBindingAction.MoveBackward));
			Vector2 vector2 = ((Gamepad.current != null) ? Gamepad.current.leftStick.ReadValue() : Vector2.zero);
			Vector2 vector3 = ((SteamInputRuntime.Instance != null && SteamInputRuntime.Instance.HasController) ? SteamInputRuntime.Instance.Move : Vector2.zero);
			Vector2 vector4 = vector;
			if (vector2.sqrMagnitude > vector4.sqrMagnitude)
			{
				vector4 = vector2;
			}
			if (vector3.sqrMagnitude > vector4.sqrMagnitude)
			{
				vector4 = vector3;
			}
			return ApplyRadialDeadzone(Vector2.ClampMagnitude(vector4, 1f), EffectiveSettings?.gamepadDeadzone ?? 0.15f);
		}

		public Vector2 ReadGamepadLook()
		{
			SteamInputRuntime instance = SteamInputRuntime.Instance;
			if (instance != null && instance.HasController && instance.HasActiveCameraAction)
			{
				return Vector2.zero;
			}
			Gamepad current = Gamepad.current;
			if (current == null)
			{
				return Vector2.zero;
			}
			return ApplyRadialDeadzone(current.rightStick.ReadValue(), EffectiveSettings?.gamepadDeadzone ?? 0.15f);
		}

		public Vector2 ReadSteamCameraDelta()
		{
			SteamInputRuntime instance = SteamInputRuntime.Instance;
			if (!(instance != null) || !instance.HasController || !instance.HasActiveCameraAction)
			{
				return Vector2.zero;
			}
			return instance.CameraDelta;
		}

		public bool IsBindingPressed(GameBindingAction action)
		{
			if (!GameBindingAvailability.IsCurrent(action))
			{
				return false;
			}
			if (!bindingActions.TryGetValue(action, out var value) || !value.IsPressed())
			{
				if (SteamInputRuntime.Instance != null)
				{
					return SteamInputRuntime.Instance.IsActionPressed(action);
				}
				return false;
			}
			return true;
		}

		public bool WasBindingPressedThisFrame(GameBindingAction action)
		{
			if (!GameBindingAvailability.IsCurrent(action))
			{
				return false;
			}
			if (!bindingActions.TryGetValue(action, out var value) || !value.WasPressedThisFrame())
			{
				if (SteamInputRuntime.Instance != null)
				{
					return SteamInputRuntime.Instance.WasActionPressedThisFrame(action);
				}
				return false;
			}
			return true;
		}

		public bool WasBindingReleasedThisFrame(GameBindingAction action)
		{
			if (!GameBindingAvailability.IsCurrent(action))
			{
				return false;
			}
			if (!bindingActions.TryGetValue(action, out var value) || !value.WasReleasedThisFrame())
			{
				if (SteamInputRuntime.Instance != null)
				{
					return SteamInputRuntime.Instance.WasActionReleasedThisFrame(action);
				}
				return false;
			}
			return true;
		}

		public void ReapplySettings()
		{
			ApplyRuntimeSettings(EffectiveSettings);
		}

		public void ApplySettingsToCamera(Camera camera)
		{
			if (!(camera == null) && EffectiveSettings != null)
			{
				var settings = EffectiveSettings;
				if (LiveStartupPolicy.LowMemory)
				{
					settings = settings.Clone();
					GraphicsQualityPresets.Apply(settings, 0);
				}
				ApplyCameraSettings(camera, settings);
			}
		}

		private void HandleModelChanged()
		{
			ApplyPauseState();
			Changed?.Invoke();
		}

		private void HandleSettingsChanged()
		{
			ApplyRuntimeSettings(Model.Settings);
			SaveSettings(Model.Settings);
			SettingsChanged?.Invoke();
		}

		private void HandleSceneLoaded(Scene scene, LoadSceneMode _)
		{
			if (scene == SceneManager.GetActiveScene())
			{
				CaptureAuthoredAmbientIntensity(scene);
			}
			ApplyRuntimeSettings(EffectiveSettings);
		}

		private void HandleActiveSceneChanged(Scene _, Scene activeScene)
		{
			CaptureAuthoredAmbientIntensity(activeScene);
			ApplyRuntimeSettings(EffectiveSettings);
		}

		private void CaptureAuthoredAmbientIntensity(Scene scene)
		{
			if (!scene.IsValid() || !(scene.handle == authoredAmbientSceneHandle))
			{
				authoredAmbientIntensity = Mathf.Max(0f, RenderSettings.ambientIntensity);
				authoredAmbientSceneHandle = (scene.IsValid() ? ((int)scene.handle) : int.MinValue);
			}
		}

		private void ApplyPauseState()
		{
			if (Model.IsSimulationPaused && !appliedSimulationPause)
			{
				timeScaleBeforePause = ((Time.timeScale > 0f) ? Time.timeScale : 1f);
				Time.timeScale = 0f;
				listenerPausedBeforePause = AudioListener.pause;
				AudioListener.pause = true;
				appliedSimulationPause = true;
			}
			else if (!Model.IsSimulationPaused)
			{
				RestoreSimulationTime();
			}
		}

		private void RestoreSimulationTime()
		{
			if (appliedSimulationPause)
			{
				Time.timeScale = timeScaleBeforePause;
				AudioListener.pause = listenerPausedBeforePause;
				appliedSimulationPause = false;
			}
		}

		private void ApplyRuntimeSettings(LocalGameSettings settings)
		{
			if (settings != null)
			{
				settings = PauseSettingsModel.Normalize(settings.Clone());
				// Only override the runtime copy. Keep the user's desktop preferences intact.
				if (LiveStartupPolicy.LowMemory)
					GraphicsQualityPresets.Apply(settings, 0);
				GameLocalization.SetLanguage(settings.languageCode);
				ApplyQualitySettings(settings);
				ApplyVideoSettings(settings);
				ApplyPostProcessing(settings);
				ApplyCameraSettings(settings);
				AudioListener.volume = settings.masterVolume;
				GameplayPresentationSettings.ReducedMotion = settings.reducedMotion;
				GameplayVfxRouter.ReducedParticles = settings.reducedParticles;
				GameplayHaptics.Configure(settings.controllerRumble, settings.controllerRumbleStrength);
				RebuildBindingActions(settings);
				SettingsApplied?.Invoke(settings.Clone());
			}
		}

		private void ApplyQualitySettings(LocalGameSettings settings)
		{
			string[] names = QualitySettings.names;
			if (names != null && names.Length != 0)
			{
				int num = Array.FindIndex(names, (string name) => name == "PC" || name == "High");
				if (num < 0)
				{
					num = QualitySettings.GetQualityLevel();
				}
				if (QualitySettings.GetQualityLevel() != num)
				{
					ReleaseRuntimePipeline();
					QualitySettings.SetQualityLevel(num, applyExpensiveChanges: true);
				}
			}
			if (authoredLodBias < 0f)
			{
				authoredLodBias = QualitySettings.lodBias;
			}
			QualitySettings.lodBias = authoredLodBias * GraphicsQualityPresets.LodBiasScale(settings.qualityPreset);
			QualitySettings.shadows = (settings.shadowsEnabled ? UnityEngine.ShadowQuality.All : UnityEngine.ShadowQuality.Disable);
			QualitySettings.shadowResolution = (UnityEngine.ShadowResolution)Mathf.Clamp(settings.shadowResolution, 0, 3);
			if (QualitySettings.globalTextureMipmapLimit != settings.textureQuality)
				QualitySettings.globalTextureMipmapLimit = settings.textureQuality;
			int b = (QualitySettings.antiAliasing = ((!settings.postProcessing && settings.antiAliasing != 0) ? settings.antiAliasing : 0));
			QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
			UniversalRenderPipelineAsset universalRenderPipelineAsset = EnsureRuntimePipeline();
			if (universalRenderPipelineAsset != null)
			{
				universalRenderPipelineAsset.renderScale = Mathf.Clamp(settings.renderScale, 0.5f, 1f);
				universalRenderPipelineAsset.msaaSampleCount = Mathf.Max(1, b);
				universalRenderPipelineAsset.shadowDistance = (settings.shadowsEnabled ? (authoredShadowDistance * GraphicsQualityPresets.ShadowDistanceScale(settings.qualityPreset)) : 0f);
				int b2 = (universalRenderPipelineAsset.mainLightShadowmapResolution = 512 << Mathf.Clamp(settings.shadowResolution, 0, 3));
				universalRenderPipelineAsset.additionalLightsShadowmapResolution = Mathf.Min(2048, b2);
			}
		}

		private UniversalRenderPipelineAsset EnsureRuntimePipeline()
		{
			if (runtimePipeline != null && QualitySettings.renderPipeline == runtimePipeline)
			{
				return runtimePipeline;
			}
			ReleaseRuntimePipeline();
			RenderPipelineAsset renderPipelineAsset = QualitySettings.renderPipeline ?? GraphicsSettings.defaultRenderPipeline;
			if (!(renderPipelineAsset is UniversalRenderPipelineAsset universalRenderPipelineAsset))
			{
				return null;
			}
			originalQualityPipeline = QualitySettings.renderPipeline;
			runtimePipelineSource = renderPipelineAsset;
			runtimePipeline = UnityEngine.Object.Instantiate(universalRenderPipelineAsset);
			runtimePipeline.name = universalRenderPipelineAsset.name + " (Runtime Settings)";
			runtimePipeline.hideFlags = HideFlags.DontSave;
			authoredShadowDistance = runtimePipeline.shadowDistance;
			QualitySettings.renderPipeline = runtimePipeline;
			return runtimePipeline;
		}

		private void ReleaseRuntimePipeline()
		{
			if (!(runtimePipeline == null))
			{
				if (QualitySettings.renderPipeline == runtimePipeline)
				{
					QualitySettings.renderPipeline = originalQualityPipeline;
				}
				UnityEngine.Object.Destroy(runtimePipeline);
				runtimePipeline = null;
				runtimePipelineSource = null;
				originalQualityPipeline = null;
			}
		}

		internal void ReapplyFrameRateLimits()
		{
			LocalGameSettings effectiveSettings = EffectiveSettings;
			if (effectiveSettings != null)
			{
				ApplyFrameRateLimits(effectiveSettings);
			}
		}

		private static void ApplyFrameRateLimits(LocalGameSettings settings)
		{
			MenuFrameRatePolicy.Resolve(settings.vSyncCount, settings.targetFrameRate, MenuFrameRatePolicy.MenuActive, Screen.currentResolution.refreshRateRatio.value, out var effectiveVSyncCount, out var effectiveTargetFrameRate);
			if (QualitySettings.vSyncCount != effectiveVSyncCount)
			{
				QualitySettings.vSyncCount = effectiveVSyncCount;
			}
			if (Application.targetFrameRate != effectiveTargetFrameRate)
			{
				Application.targetFrameRate = effectiveTargetFrameRate;
			}
		}

		private static void ApplyVideoSettings(LocalGameSettings settings)
		{
			ApplyFrameRateLimits(settings);
			if (!Application.isBatchMode)
			{
				FullScreenMode fullScreenMode = (FullScreenMode)Mathf.Clamp(settings.windowMode, 0, 3);
				if (Screen.width != settings.resolutionWidth || Screen.height != settings.resolutionHeight || Screen.fullScreenMode != fullScreenMode)
				{
					Screen.SetResolution(settings.resolutionWidth, settings.resolutionHeight, fullScreenMode);
				}
			}
		}

		private void ApplyPostProcessing(LocalGameSettings settings)
		{
			RenderSettings.ambientIntensity = ResolveAmbientIntensity(authoredAmbientIntensity, settings.brightness, settings.postProcessing);
			Volume[] array = UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			foreach (Volume volume in array)
			{
				if (volume == null)
				{
					continue;
				}
				PillsPresentation componentInParent = volume.GetComponentInParent<PillsPresentation>();
				if (componentInParent != null && componentInParent.OwnsVolume(volume))
				{
					continue;
				}
				volume.enabled = settings.postProcessing;
				VolumeProfile profile = volume.profile;
				if (profile == null)
				{
					continue;
				}
				if (profile.TryGet<Bloom>(out var component))
				{
					component.active = settings.bloom;
				}
				if (profile.TryGet<MotionBlur>(out var component2))
				{
					component2.active = settings.motionBlur && !settings.reducedMotion;
				}
				if (profile.TryGet<ColorAdjustments>(out var component3))
				{
					float authoredExposure = 0f;
					if (volume.sharedProfile != null && volume.sharedProfile.TryGet<ColorAdjustments>(out var component4))
					{
						authoredExposure = component4.postExposure.value;
					}
					component3.postExposure.Override(ResolvePostExposure(authoredExposure, settings.brightness));
				}
			}
		}

		private static float ResolveAmbientIntensity(float authoredIntensity, float brightness, bool postProcessing)
		{
			return Mathf.Max(0f, authoredIntensity) * (postProcessing ? 1f : Mathf.Max(0f, brightness));
		}

		private static float ResolvePostExposure(float authoredExposure, float brightness)
		{
			return authoredExposure + Mathf.Log(Mathf.Max(0.0001f, brightness), 2f);
		}

		private static void ApplyCameraSettings(LocalGameSettings settings)
		{
			Camera[] array = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			for (int i = 0; i < array.Length; i++)
			{
				ApplyCameraSettings(array[i], settings);
			}
		}

		private static void ApplyCameraSettings(Camera camera, LocalGameSettings settings)
		{
			if (!(camera == null) && settings != null && camera.TryGetComponent<UniversalAdditionalCameraData>(out var component))
			{
				component.renderPostProcessing = settings.postProcessing || PillsPresentation.RequiresPostProcessing(camera);
				bool flag = settings.postProcessing && settings.antiAliasing > 0;
				component.antialiasing = (flag ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None);
				component.antialiasingQuality = ((settings.antiAliasing >= 8) ? AntialiasingQuality.High : ((settings.antiAliasing >= 4) ? AntialiasingQuality.Medium : AntialiasingQuality.Low));
			}
		}

		private void RebuildBindingActions(LocalGameSettings settings)
		{
			DisposeBindingActions();
			LocalGameKeyBindings localGameKeyBindings = settings?.keyBindings ?? LocalGameKeyBindings.CreateDefaults();
			LocalGamepadBindings localGamepadBindings = settings?.gamepadBindings ?? LocalGamepadBindings.CreateDefaults();
			foreach (GameBindingAction value in Enum.GetValues(typeof(GameBindingAction)))
			{
				if (GameBindingAvailability.IsCurrent(value))
				{
					bool flag = value == GameBindingAction.MoveForward || value == GameBindingAction.MoveBackward || value == GameBindingAction.MoveLeft || value == GameBindingAction.MoveRight;
					InputAction inputAction = new InputAction(value.ToString(), (!flag) ? InputActionType.Button : InputActionType.Value, null, null, null, flag ? "Axis" : "Button");
					inputAction.AddBinding(localGameKeyBindings.Get(value));
					inputAction.AddBinding(localGamepadBindings.Get(value));
					inputAction.Enable();
					bindingActions.Add(value, inputAction);
				}
			}
		}

		private float ReadBindingValue(GameBindingAction action)
		{
			if (!bindingActions.TryGetValue(action, out var value))
			{
				return 0f;
			}
			return Mathf.Clamp01(value.ReadValue<float>());
		}

		internal static Vector2 ApplyRadialDeadzone(Vector2 value, float deadzone)
		{
			float magnitude = value.magnitude;
			deadzone = Mathf.Clamp(deadzone, 0f, 0.95f);
			if (magnitude <= deadzone)
			{
				return Vector2.zero;
			}
			float num = Mathf.Clamp01((magnitude - deadzone) / (1f - deadzone));
			return value / Mathf.Max(0.0001f, magnitude) * num;
		}

		private void DisposeBindingActions()
		{
			foreach (InputAction value in bindingActions.Values)
			{
				value.Disable();
				value.Dispose();
			}
			bindingActions.Clear();
		}

		private static bool TryValidate(LocalGameSettings settings, out LocalGameSettings normalized, out string error)
		{
			normalized = PauseSettingsModel.Normalize(settings?.Clone() ?? new LocalGameSettings());
			if (normalized.keyBindings.TryFindDuplicate(out var first, out var second))
			{
				error = $"{first} and {second} cannot use the same binding.";
				return false;
			}
			if (normalized.gamepadBindings.TryFindDuplicate(out first, out second))
			{
				error = $"Controller actions {first} and {second} cannot use the same binding.";
				return false;
			}
			error = string.Empty;
			return true;
		}

		private LocalGameSettings LoadSettings()
		{
			if (!File.Exists(settingsPath))
            {
                var defaults = new LocalGameSettings();
                bool lowMemory = (SystemInfo.graphicsMemorySize > 0 && SystemInfo.graphicsMemorySize <= 4096) ||
                    (SystemInfo.systemMemorySize > 0 && SystemInfo.systemMemorySize <= 8192);
                GraphicsQualityPresets.Apply(defaults, lowMemory ? 0 : 1);
                defaults.vSyncCount = 0;
                defaults.targetFrameRate = 60;
                return defaults;
			}
			try
			{
				string text = File.ReadAllText(settingsPath, Encoding.UTF8);
				LocalGameSettings localGameSettings = JsonUtility.FromJson<LocalGameSettings>(text);
				if (localGameSettings != null && text.IndexOf("\"schemaVersion\"", StringComparison.Ordinal) < 0)
				{
					localGameSettings.schemaVersion = 0;
				}
				if (localGameSettings != null && text.IndexOf("\"languageChosen\"", StringComparison.Ordinal) < 0)
				{
					localGameSettings.languageChosen = true;
				}
				LastPersistenceError = string.Empty;
				return PauseSettingsModel.Normalize(localGameSettings ?? new LocalGameSettings());
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
			{
				LastPersistenceError = "Could not load local settings: " + ex.Message;
				Debug.LogWarning("[LocalPauseSettingsService] " + LastPersistenceError, this);
				return new LocalGameSettings();
			}
		}

		private void SaveSettings(LocalGameSettings settings)
		{
			try
			{
				string directoryName = Path.GetDirectoryName(settingsPath);
				if (!string.IsNullOrEmpty(directoryName))
				{
					Directory.CreateDirectory(directoryName);
				}
				string text = settingsPath + ".tmp";
				File.WriteAllText(text, JsonUtility.ToJson(settings, prettyPrint: true), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
				File.Copy(text, settingsPath, overwrite: true);
				File.Delete(text);
				LastPersistenceError = string.Empty;
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
			{
				LastPersistenceError = "Could not save local settings: " + ex.Message;
				Debug.LogWarning("[LocalPauseSettingsService] " + LastPersistenceError, this);
			}
		}
	}
}
