using System;

namespace NeedleInAHaystack
{
	[Serializable]
	public sealed class LocalGameSettings
	{
		public const int CurrentSchemaVersion = 10;

		public const float MinimumHudScale = 0.6f;

		public const float MaximumHudScale = 1.5f;

		public int schemaVersion = 10;

		public string languageCode = "en";

		public bool languageChosen;

		public bool manualHayClearing;
        public static bool AutoHayClearing => LocalPauseSettingsService.Instance?.Settings?.manualHayClearing != true;

        public bool wheelUsesLikes;
        public const int DefaultWheelGifterGoal = 20;
        public int wheelLikeGoal = 2000;
        public int WheelLikes => UnityEngine.Mathf.Clamp(wheelLikeGoal<=0 ? 2000 : wheelLikeGoal,100,10000);
        public int wheelGifterGoal = DefaultWheelGifterGoal;
        public long wheelRuleRevision;

        public bool hideNametags;

		public bool screenShake = true;

		public bool playerOutlines = true;

		public bool hayOutlines = true;

		public bool airstrikeSiren = true;

		public bool gameplayTips = true;

		public float hudScale = 1f;

		public bool autoSprint;

		public bool debugStats;

		public int qualityPreset = 2;

		public float renderScale = 1f;

		public bool shadowsEnabled = true;

		public int shadowResolution = 2;

		public int textureQuality;

		public int antiAliasing = 8;

		public bool postProcessing = true;

		public bool bloom = true;

		public bool motionBlur;

		public int resolutionWidth = 1920;

		public int resolutionHeight = 1080;

		public int windowMode = 1;

		public bool fullscreen = true;

		public int vSyncCount = 1;

		public int targetFrameRate = -1;

		public float brightness = 1f;

		public float fieldOfView = 76f;

		public float masterVolume = 1f;

		public float musicVolume = 0.5f;

		public float sfxVolume = 1f;

		public float voiceVolume = 1f;

		public bool voiceEnabled = true;

		public bool pushToTalk;

		public bool microphoneMuted;

		public float inputGain = 1f;

		public float outputVolume = 1f;

		public string microphoneDevice = string.Empty;

		public float mouseSensitivity = 0.085f;

		public bool invertLookY;

		public float gamepadLookSensitivity = 1f;

		public float gamepadDeadzone = 0.15f;

		public bool invertGamepadLookY;

		public bool controllerRumble = true;

		public float controllerRumbleStrength = 0.75f;

		public bool reducedMotion;

		public bool reducedParticles;

		public LocalGameKeyBindings keyBindings = new LocalGameKeyBindings();

		public LocalGamepadBindings gamepadBindings = new LocalGamepadBindings();

		public LocalStreamerKeyBindings streamerKeys = new LocalStreamerKeyBindings();

		public LocalStreamerEffectSettings streamerEffects = new LocalStreamerEffectSettings();

		public LocalStreamerWebhookSettings streamerWebhook = new LocalStreamerWebhookSettings();

		public LocalGameSettings Clone()
		{
			return new LocalGameSettings
			{
				schemaVersion = schemaVersion,
				languageCode = languageCode,
				languageChosen = languageChosen,
				manualHayClearing = manualHayClearing, wheelLikeGoal = WheelLikes, wheelUsesLikes = wheelUsesLikes, wheelGifterGoal = wheelGifterGoal, wheelRuleRevision = wheelRuleRevision,
                hideNametags = hideNametags,
				screenShake = screenShake,
				playerOutlines = playerOutlines,
				hayOutlines = hayOutlines,
				airstrikeSiren = airstrikeSiren,
				gameplayTips = gameplayTips,
				autoSprint = autoSprint,
				debugStats = debugStats,
				hudScale = hudScale,
				qualityPreset = qualityPreset,
				renderScale = renderScale,
				shadowsEnabled = shadowsEnabled,
				shadowResolution = shadowResolution,
				textureQuality = textureQuality,
				antiAliasing = antiAliasing,
				postProcessing = postProcessing,
				bloom = bloom,
				motionBlur = motionBlur,
				resolutionWidth = resolutionWidth,
				resolutionHeight = resolutionHeight,
				windowMode = windowMode,
				fullscreen = fullscreen,
				vSyncCount = vSyncCount,
				targetFrameRate = targetFrameRate,
				brightness = brightness,
				fieldOfView = fieldOfView,
				masterVolume = masterVolume,
				musicVolume = musicVolume,
				sfxVolume = sfxVolume,
				voiceVolume = voiceVolume,
				voiceEnabled = voiceEnabled,
				pushToTalk = pushToTalk,
				microphoneMuted = microphoneMuted,
				inputGain = inputGain,
				outputVolume = outputVolume,
				microphoneDevice = microphoneDevice,
				mouseSensitivity = mouseSensitivity,
				invertLookY = invertLookY,
				gamepadLookSensitivity = gamepadLookSensitivity,
				gamepadDeadzone = gamepadDeadzone,
				invertGamepadLookY = invertGamepadLookY,
				controllerRumble = controllerRumble,
				controllerRumbleStrength = controllerRumbleStrength,
				reducedMotion = reducedMotion,
				reducedParticles = reducedParticles,
				keyBindings = (keyBindings?.Clone() ?? new LocalGameKeyBindings()),
				gamepadBindings = (gamepadBindings?.Clone() ?? new LocalGamepadBindings()),
				streamerKeys = (streamerKeys?.Clone() ?? new LocalStreamerKeyBindings()),
				streamerEffects = (streamerEffects?.Clone() ?? new LocalStreamerEffectSettings()),
				streamerWebhook = (streamerWebhook?.Clone() ?? new LocalStreamerWebhookSettings())
			};
		}
	}
}
