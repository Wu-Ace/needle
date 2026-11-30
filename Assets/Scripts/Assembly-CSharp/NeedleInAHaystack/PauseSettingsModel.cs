using System;

namespace NeedleInAHaystack
{
	public sealed class PauseSettingsModel
	{
		public LocalGameSettings Settings { get; private set; }

		public bool IsPauseMenuOpen { get; private set; }

		public bool IsSimulationPaused { get; private set; }

		public event Action Changed;

		public event Action SettingsChanged;

		public PauseSettingsModel(LocalGameSettings initialSettings)
		{
			Settings = Normalize(initialSettings?.Clone() ?? new LocalGameSettings());
		}

		public void SetPauseMenuOpen(bool open, bool allowSimulationPause)
		{
			bool flag = open & allowSimulationPause;
			if (IsPauseMenuOpen != open || IsSimulationPaused != flag)
			{
				IsPauseMenuOpen = open;
				IsSimulationPaused = flag;
				Changed?.Invoke();
			}
		}

		public void ReplaceSettings(LocalGameSettings settings)
		{
			Settings = Normalize(settings?.Clone() ?? new LocalGameSettings());
			SettingsChanged?.Invoke();
			Changed?.Invoke();
		}

		public void UpdateSettings(Action<LocalGameSettings> mutation)
		{
			if (mutation == null)
			{
				throw new ArgumentNullException("mutation");
			}
			LocalGameSettings localGameSettings = Settings.Clone();
			mutation(localGameSettings);
			ReplaceSettings(localGameSettings);
		}

		public static LocalGameSettings Normalize(LocalGameSettings settings)
		{
			if (settings == null)
			{
				settings = new LocalGameSettings();
			}
			settings.languageCode = GameLocalization.NormalizeCode(settings.languageCode);
			int schemaVersion = settings.schemaVersion;
			if (schemaVersion < 10)
			{
				settings.screenShake = true;
			}
			settings.schemaVersion = 10;
			settings.postProcessing = true;
			if (schemaVersion < 8)
			{
				settings.qualityPreset = 2;
			}
			settings.qualityPreset = Math.Max(0, Math.Min(settings.qualityPreset, 2));
			settings.renderScale = Clamp(settings.renderScale, 0.5f, 1f, 1f);
			settings.shadowResolution = Math.Max(0, Math.Min(settings.shadowResolution, 3));
			settings.textureQuality = Math.Max(0, Math.Min(settings.textureQuality, 3));
			settings.antiAliasing = NormalizeAntiAliasing(settings.antiAliasing);
			settings.resolutionWidth = Math.Max(640, Math.Min(settings.resolutionWidth, 16384));
			settings.resolutionHeight = Math.Max(480, Math.Min(settings.resolutionHeight, 16384));
			if (schemaVersion < 2)
			{
				settings.windowMode = (settings.fullscreen ? 1 : 3);
				settings.voiceVolume = Clamp(settings.outputVolume, 0f, 1f, 1f);
			}
			if (schemaVersion < 3)
			{
				settings.motionBlur = false;
			}
			if (schemaVersion < 4)
			{
				settings.gamepadLookSensitivity = 1f;
				settings.gamepadDeadzone = 0.15f;
				settings.invertGamepadLookY = false;
				settings.gamepadBindings = LocalGamepadBindings.CreateDefaults();
			}
			LocalGameSettings localGameSettings;
			if (schemaVersion < 5)
			{
				localGameSettings = settings;
				if (localGameSettings.keyBindings == null)
				{
					localGameSettings.keyBindings = new LocalGameKeyBindings();
				}
				if (string.Equals(settings.keyBindings.pushToTalk?.Trim(), "<Keyboard>/v", StringComparison.OrdinalIgnoreCase))
				{
					settings.keyBindings.pushToTalk = "<Keyboard>/t";
				}
			}
			if (schemaVersion < 6)
			{
				settings.vSyncCount = ((settings.vSyncCount > 0) ? 1 : 0);
			}
			if (schemaVersion < 7)
			{
				settings.controllerRumble = true;
				settings.controllerRumbleStrength = 0.75f;
				settings.reducedMotion = false;
				settings.reducedParticles = false;
			}
			settings.windowMode = ((settings.windowMode != 0 && settings.windowMode != 1 && settings.windowMode != 3) ? 1 : settings.windowMode);
			settings.fullscreen = settings.windowMode != 3;
			settings.vSyncCount = ((settings.vSyncCount > 0) ? 1 : 0);
			settings.targetFrameRate = ((settings.targetFrameRate <= 0) ? (-1) : Math.Max(30, Math.Min(settings.targetFrameRate, 360)));
			settings.brightness = Clamp(settings.brightness, 0.5f, 1.5f, 1f);
			settings.hudScale = Clamp(settings.hudScale, 0.6f, 1.5f, 1f);
			settings.fieldOfView = Clamp(settings.fieldOfView, 55f, 110f, 76f);
			settings.masterVolume = Clamp(settings.masterVolume, 0f, 1f, 1f);
			settings.musicVolume = Clamp(settings.musicVolume, 0f, 1f, 0.5f);
			settings.sfxVolume = Clamp(settings.sfxVolume, 0f, 1f, 1f);
			settings.outputVolume = Clamp(settings.outputVolume, 0f, 1f, 1f);
			settings.voiceVolume = settings.outputVolume;
			settings.mouseSensitivity = Clamp(settings.mouseSensitivity, 0.01f, 1f, 0.085f);
			settings.gamepadLookSensitivity = Clamp(settings.gamepadLookSensitivity, 0.1f, 4f, 1f);
			settings.gamepadDeadzone = Clamp(settings.gamepadDeadzone, 0f, 0.5f, 0.15f);
			settings.controllerRumbleStrength = Clamp(settings.controllerRumbleStrength, 0f, 1f, 0.75f);
			settings.inputGain = Clamp(settings.inputGain, 0f, 2f, 1f);
			settings.microphoneDevice = settings.microphoneDevice?.Trim() ?? string.Empty;
			localGameSettings = settings;
			if (localGameSettings.keyBindings == null)
			{
				localGameSettings.keyBindings = new LocalGameKeyBindings();
			}
			settings.keyBindings.Normalize();
			localGameSettings = settings;
			if (localGameSettings.gamepadBindings == null)
			{
				localGameSettings.gamepadBindings = new LocalGamepadBindings();
			}
			settings.gamepadBindings.Normalize();
			localGameSettings = settings;
			if (localGameSettings.streamerKeys == null)
			{
				localGameSettings.streamerKeys = new LocalStreamerKeyBindings();
			}
			settings.streamerKeys.Normalize(settings.keyBindings);
			localGameSettings = settings;
			if (localGameSettings.streamerEffects == null)
			{
				localGameSettings.streamerEffects = new LocalStreamerEffectSettings();
			}
			settings.streamerEffects.Normalize();
			localGameSettings = settings;
			if (localGameSettings.streamerWebhook == null)
			{
				localGameSettings.streamerWebhook = new LocalStreamerWebhookSettings();
			}
			settings.streamerWebhook.Normalize();
			return settings;
		}

		private static int NormalizeAntiAliasing(int value)
		{
			if (value != 2 && value != 4 && value != 8)
			{
				return 0;
			}
			return value;
		}

		private static float Clamp(float value, float minimum, float maximum, float fallback)
		{
			if (float.IsNaN(value) || float.IsInfinity(value))
			{
				return fallback;
			}
			return Math.Max(minimum, Math.Min(value, maximum));
		}
	}
}
