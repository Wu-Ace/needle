using System;
using System.Threading;
using MetaVoiceChat;
using MetaVoiceChat.Input.Mic;
using MetaVoiceChat.Output.OnAudioFilterReadVcOutput;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(-32000)]
	[DisallowMultipleComponent]
	[RequireComponent(typeof(NetworkObject))]
	public sealed class ProximityVoiceChat : NetworkBehaviour
	{
		public const int VoiceSampleRate = 48000;

		public const int VoiceFrameMilliseconds = 20;

		public const int VoiceFrameSamples = 960;

		internal const int VoiceActivityHangoverFrames = 40;

		private const float PresentationVoiceReleaseSharpness = 8f;

		private const float CaptureFrameTimeoutSeconds = 0.12f;

		private const float ReceiveFrameTimeoutSeconds = 0.25f;

		private const float StatusRefreshIntervalSeconds = 0.25f;

		[Header("Capture")]
		internal const int VoicePlaybackPriority = 0;

		private const float MegaphoneFullVolumeDistance = 12.5f;

		private const float MegaphoneAudibleDistance = 144f;

		[SerializeField]
		private bool voiceEnabled = true;

		[SerializeField]
		private bool pushToTalkEnabled;

		[SerializeField]
		private Key pushToTalkKey = Key.T;

		[SerializeField]
		private bool microphoneMuted;

		[SerializeField]
		private string microphoneDevice = string.Empty;

		[SerializeField]
		[Range(0f, 2f)]
		private float inputGain = 1f;

		[SerializeField]
		[Range(0f, 0.1f)]
		private float voiceActivityThreshold = 0.0015f;

		[Header("Playback")]
		[SerializeField]
		private bool locallyMuted;

		[SerializeField]
		[Range(0f, 1f)]
		private float outputVolume = 0.9f;

		[SerializeField]
		[Min(0.1f)]
		private float conversationalDistance = 4f;

		[SerializeField]
		[Min(1f)]
		private float maximumAudibleDistance = 40f;

		[Header("MetaVoiceChat v4.3")]
		[SerializeField]
		private MetaVc metaVoiceChat;

		[SerializeField]
		private VcMicAudioInput microphoneInput;

		[SerializeField]
		private OnAudioFilterReadVcOutput metaVoiceOutput;

		[SerializeField]
		private SecureProximityMetaVoiceNetProvider networkProvider;

		[SerializeField]
		private MetaVoiceChatInputFilter inputFilter;

		[SerializeField]
		private MetaVoiceChatPresentationFilter presentationFilter;

		[SerializeField]
		private AudioSource playbackSource;

		[Header("Runtime status")]
		[SerializeField]
		private string statusMessage = "Voice idle";

		[SerializeField]
		private bool isTransmitting;

		[SerializeField]
		[Range(0f, 1f)]
		private float presentationVoiceLevel;

		[SerializeField]
		[Range(0f, 1f)]
		private float instantPresentationVoiceLevel;

		private bool externalPushToTalkPressed;

		private float lastCaptureFrameTime = float.NegativeInfinity;

		private float lastReceiveTime = float.NegativeInfinity;

		private float nextStatusRefreshAt;

		private LocalPauseSettingsService localSettingsService;

		private PhysicsPlayerController playerController;

		private bool megaphoneEquipped;

		private float queuedDecodedRms;

		private int decodedFramePending;

		public bool VoiceEnabled
		{
			get
			{
				return voiceEnabled;
			}
			set
			{
				if (voiceEnabled != value)
				{
					voiceEnabled = value;
					RefreshEnabledState();
				}
			}
		}

		public bool PushToTalkEnabled
		{
			get
			{
				return pushToTalkEnabled;
			}
			set
			{
				if (pushToTalkEnabled != value)
				{
					pushToTalkEnabled = value;
					RefreshStatus();
					RaiseStateChanged();
				}
			}
		}

		public Key PushToTalkKey
		{
			get
			{
				return pushToTalkKey;
			}
			set
			{
				if (pushToTalkKey != value)
				{
					pushToTalkKey = value;
					RaiseStateChanged();
				}
			}
		}

		public bool MicrophoneMuted
		{
			get
			{
				return microphoneMuted;
			}
			set
			{
				if (microphoneMuted != value)
				{
					microphoneMuted = value;
					RefreshEnabledState();
				}
			}
		}

		public bool LocallyMuted
		{
			get
			{
				return locallyMuted;
			}
			set
			{
				if (locallyMuted != value)
				{
					locallyMuted = value;
					ApplyPlaybackSettings();
					RefreshStatus();
					RaiseStateChanged();
				}
			}
		}

		public float InputGain
		{
			get
			{
				return inputGain;
			}
			set
			{
				float b = Mathf.Clamp(value, 0f, 2f);
				if (!Mathf.Approximately(inputGain, b))
				{
					inputGain = b;
					RaiseStateChanged();
				}
			}
		}

		public float OutputVolume
		{
			get
			{
				return outputVolume;
			}
			set
			{
				float b = Mathf.Clamp01(value);
				if (!Mathf.Approximately(outputVolume, b))
				{
					outputVolume = b;
					ApplyPlaybackSettings();
					RaiseStateChanged();
				}
			}
		}

		public string MicrophoneDevice
		{
			get
			{
				return microphoneDevice;
			}
			set
			{
				string b = value?.Trim() ?? string.Empty;
				if (!string.Equals(microphoneDevice, b, StringComparison.Ordinal))
				{
					microphoneDevice = b;
					ApplySelectedMicrophone();
					RefreshStatus();
					RaiseStateChanged();
				}
			}
		}

		public string StatusMessage => statusMessage;

		public bool IsTransmitting => isTransmitting;

		public bool IsReceiving
		{
			get
			{
				if (!base.IsOwner)
				{
					if (metaVoiceChat?.isSpeaking?.Value != true)
					{
						return Time.unscaledTime - lastReceiveTime < 0.25f;
					}
					return true;
				}
				return false;
			}
		}

		public float PresentationVoiceLevel => presentationVoiceLevel;

		public float InstantPresentationVoiceLevel => instantPresentationVoiceLevel;

		public bool IsSpeakingForPresentation => presentationVoiceLevel >= voiceActivityThreshold;

		internal static float LastRemoteSpeechTime { get; private set; } = float.NegativeInfinity;

		public ulong SpeakerClientId => base.OwnerClientId;

		internal float SoulOrbVoiceWeight
		{
			get
			{
				if (!(presentationFilter != null))
				{
					return 0f;
				}
				return presentationFilter.SoulOrbWeight;
			}
		}

		public static string[] AvailableMicrophones => Array.Empty<string>();

		internal float VoiceActivityThreshold => voiceActivityThreshold;

		internal float MaximumAudibleDistance => maximumAudibleDistance;

		private bool IsConfigured
		{
			get
			{
				if (metaVoiceChat != null && microphoneInput != null && metaVoiceOutput != null && networkProvider != null && inputFilter != null && presentationFilter != null)
				{
					return playbackSource != null;
				}
				return false;
			}
		}

		public event Action StateChanged;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetRemoteSpeech()
		{
			LastRemoteSpeechTime = float.NegativeInfinity;
		}

		internal float ServerRelayAudibleDistance()
		{
			if (base.IsSpawned)
			{
				HaystackDirector obj = HaystackDirector.ForClient(base.OwnerClientId, server: true) ?? HaystackDirector.ActiveLocalDirector;
				if ((object)obj != null && obj.GetEquippedTool(base.OwnerClientId) == HayTool.Megaphone)
				{
					return Mathf.Max(144f, maximumAudibleDistance);
				}
			}
			return maximumAudibleDistance;
		}

		private void Awake()
		{
            voiceEnabled = false;
            microphoneMuted = true;
            foreach (var component in GetComponentsInChildren<Behaviour>(true))
            {
                var ns = component.GetType().Namespace ?? "";
                if (ns.StartsWith("MetaVoiceChat", StringComparison.Ordinal) || component is SecureProximityMetaVoiceNetProvider)
                    component.enabled = false;
            }
            enabled = false;
		}

		private void OnValidate()
		{
			inputGain = Mathf.Clamp(inputGain, 0f, 2f);
			outputVolume = Mathf.Clamp01(outputVolume);
			voiceActivityThreshold = Mathf.Clamp(voiceActivityThreshold, 0f, 0.1f);
			conversationalDistance = Mathf.Max(0.1f, conversationalDistance);
			maximumAudibleDistance = Mathf.Max(conversationalDistance, maximumAudibleDistance);
			ResolveDependencies();
			ApplyPlaybackSettings();
		}

		public override void OnNetworkSpawn()
		{
            base.OnNetworkSpawn();
		}

		public override void OnNetworkDespawn()
		{
			UnbindLocalSettingsService();
			megaphoneEquipped = false;
			presentationFilter?.SetMegaphone(enabled: false);
			presentationFilter?.SetPills(enabled: false);
			Interlocked.Exchange(ref decodedFramePending, 0);
			presentationFilter?.SetSoulOrbWeight(0f);
			ApplyPlaybackSettings();
			SetTransmitting(value: false);
			presentationVoiceLevel = 0f;
			instantPresentationVoiceLevel = 0f;
			if (metaVoiceChat?.isInputMuted != null)
			{
				metaVoiceChat.isInputMuted.Value = true;
			}
			base.OnNetworkDespawn();
		}

		private void OnEnable()
		{
            voiceEnabled = false; enabled = false;
		}

		private void OnDisable()
		{
			megaphoneEquipped = false;
			presentationFilter?.SetMegaphone(enabled: false);
			presentationFilter?.SetPills(enabled: false);
			Interlocked.Exchange(ref decodedFramePending, 0);
			presentationFilter?.SetSoulOrbWeight(0f);
			SetTransmitting(value: false);
			presentationVoiceLevel = 0f;
			instantPresentationVoiceLevel = 0f;
			if (playbackSource != null)
			{
				playbackSource.mute = true;
			}
		}

		public override void OnDestroy()
		{
			try
			{
				UnbindLocalSettingsService();
				UnsubscribeFromMetaVoiceChat();
			}
			finally
			{
				base.OnDestroy();
			}
		}

		internal void QueueDecodedFrame(float rms)
		{
			Volatile.Write(ref queuedDecodedRms, rms);
			Interlocked.Exchange(ref decodedFramePending, 1);
		}

		private void RefreshMegaphone()
		{
			int num;
			if (base.IsSpawned && playerController != null && !playerController.IsCollapsed && !playerController.IsDeveloperSpectator)
			{
				HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
				num = (((object)activeLocalDirector != null && activeLocalDirector.GetEquippedTool(base.OwnerClientId) == HayTool.Megaphone) ? 1 : 0);
			}
			else
			{
				num = 0;
			}
			bool flag = (byte)num != 0;
			if (flag != megaphoneEquipped)
			{
				megaphoneEquipped = flag;
				presentationFilter?.SetMegaphone(flag);
				ApplyPlaybackSettings();
			}
		}

		private void Update()
		{
			if (Interlocked.Exchange(ref decodedFramePending, 0) != 0)
			{
				ReportDecodedFrame(Volatile.Read(ref queuedDecodedRms));
			}
			RefreshMegaphone();
			HaystackDirector haystackDirector = (base.IsSpawned ? HaystackDirector.ActiveLocalDirector : null);
			presentationFilter?.SetPillsWeight((haystackDirector == null) ? 0f : Mathf.Max(haystackDirector.PillPresentationWeight(base.OwnerClientId), (base.NetworkManager != null) ? haystackDirector.PillPresentationWeight(base.NetworkManager.LocalClientId) : 0f));
			presentationFilter?.SetSoulOrbWeight(SoulOrbPolicy.IsHeldInHand(haystackDirector, playerController) ? 1f : 0f);
			if (!base.IsOwner && IsSpeakingForPresentation && playbackSource != null && !playbackSource.mute)
			{
				LastRemoteSpeechTime = Time.unscaledTime;
			}
			presentationVoiceLevel *= Mathf.Exp(-8f * Time.unscaledDeltaTime);
			if (presentationVoiceLevel < 0.0001f)
			{
				presentationVoiceLevel = 0f;
			}
			if (!(base.IsOwner ? (Time.unscaledTime - lastCaptureFrameTime <= 0.12f) : (Time.unscaledTime - lastReceiveTime <= 0.25f)))
			{
				instantPresentationVoiceLevel = 0f;
			}
			if (localSettingsService == null)
			{
				BindLocalSettingsService();
			}
			if (base.IsOwner && Time.unscaledTime - lastCaptureFrameTime > 0.12f)
			{
				SetTransmitting(value: false);
			}
			if (Time.unscaledTime >= nextStatusRefreshAt)
			{
				nextStatusRefreshAt = Time.unscaledTime + 0.25f;
				ApplySelectedMicrophone();
				RefreshStatus();
			}
		}

		public void SetPushToTalkPressed(bool pressed)
		{
			externalPushToTalkPressed = pressed;
		}

		public void ToggleMicrophoneMute()
		{
			MicrophoneMuted = !MicrophoneMuted;
		}

		public void ToggleLocalMute()
		{
			LocallyMuted = !LocallyMuted;
		}

		internal bool ShouldCaptureVoice()
		{
			if (!base.IsSpawned || !base.IsOwner || !voiceEnabled || microphoneMuted || Application.isBatchMode || (playerController != null && playerController.IsDeveloperSpectator))
			{
				return false;
			}
			if (pushToTalkEnabled)
			{
				return IsPushToTalkPressed();
			}
			return true;
		}

		internal void ReportCapturedFrame(float rms, bool transmitting)
		{
			lastCaptureFrameTime = Time.unscaledTime;
			SetTransmitting(transmitting);
			if (ShouldCaptureVoice())
			{
				SetPresentationVoiceLevel(rms);
			}
		}

		internal void ReportDecodedFrame(float rms)
		{
			if (!base.IsOwner)
			{
				lastReceiveTime = Time.unscaledTime;
				SetPresentationVoiceLevel(rms);
			}
		}

		internal static float CalculateRms(float[] samples, int sampleCount)
		{
			if (samples == null || sampleCount <= 0)
			{
				return 0f;
			}
			int num = Mathf.Min(sampleCount, samples.Length);
			double num2 = 0.0;
			for (int i = 0; i < num; i++)
			{
				float num3 = Mathf.Clamp(samples[i], -1f, 1f);
				num2 += (double)(num3 * num3);
			}
			if (num <= 0)
			{
				return 0f;
			}
			return Mathf.Sqrt((float)(num2 / (double)num));
		}

		private void ResolveDependencies()
		{
			if (metaVoiceChat == null)
			{
				metaVoiceChat = GetComponent<MetaVc>();
			}
			if (microphoneInput == null)
			{
				microphoneInput = GetComponent<VcMicAudioInput>();
			}
			if (networkProvider == null)
			{
				networkProvider = GetComponent<SecureProximityMetaVoiceNetProvider>();
			}
			if (inputFilter == null)
			{
				inputFilter = GetComponent<MetaVoiceChatInputFilter>();
			}
			if (presentationFilter == null)
			{
				presentationFilter = GetComponent<MetaVoiceChatPresentationFilter>();
			}
			if (metaVoiceOutput == null)
			{
				metaVoiceOutput = GetComponentInChildren<OnAudioFilterReadVcOutput>(includeInactive: true);
			}
			if (playbackSource == null && metaVoiceOutput != null)
			{
				playbackSource = metaVoiceOutput.GetComponent<AudioSource>();
			}
		}

		private void SubscribeToMetaVoiceChat()
		{
			if (metaVoiceChat?.isSpeaking != null)
			{
				metaVoiceChat.isSpeaking.OnValueChanged += HandleSpeakingChanged;
			}
			if (microphoneInput != null)
			{
				microphoneInput.OnActiveDeviceChanged += HandleActiveMicrophoneChanged;
			}
		}

		private void UnsubscribeFromMetaVoiceChat()
		{
			if (metaVoiceChat?.isSpeaking != null)
			{
				metaVoiceChat.isSpeaking.OnValueChanged -= HandleSpeakingChanged;
			}
			if (microphoneInput != null)
			{
				microphoneInput.OnActiveDeviceChanged -= HandleActiveMicrophoneChanged;
			}
		}

		private void HandleSpeakingChanged(bool speaking)
		{
			if (base.IsOwner)
			{
				SetTransmitting(speaking);
			}
			else if (speaking)
			{
				lastReceiveTime = Time.unscaledTime;
			}
			RefreshStatus();
			RaiseStateChanged();
		}

		private void HandleActiveMicrophoneChanged(string _)
		{
			RefreshStatus();
			RaiseStateChanged();
		}

		private bool IsPushToTalkPressed()
		{
			if (externalPushToTalkPressed)
			{
				return true;
			}
			if (PhysicsPlayerController.TextEntryFocused())
			{
				return false;
			}
			if (localSettingsService != null)
			{
				return localSettingsService.IsBindingPressed(GameBindingAction.PushToTalk);
			}
			Keyboard current = Keyboard.current;
			if (current != null && pushToTalkKey != Key.None)
			{
				return current[pushToTalkKey].isPressed;
			}
			return false;
		}

		private void ApplyMetaVoiceState()
		{
            voiceEnabled = false;
            if (metaVoiceChat?.isInputMuted != null) metaVoiceChat.isInputMuted.Value = true;
            if (metaVoiceChat?.isDeafened != null) metaVoiceChat.isDeafened.Value = true;
		}

		private void ApplySelectedMicrophone()
		{
            // Single-player: no microphone device access.
		}

		private void ApplyPlaybackSettings()
		{
			if (!(playbackSource == null))
			{
				playbackSource.mute = !base.isActiveAndEnabled || !voiceEnabled || locallyMuted;
				playbackSource.volume = outputVolume;
				playbackSource.priority = 0;
				playbackSource.spatialBlend = 1f;
				playbackSource.rolloffMode = AudioRolloffMode.Custom;
				playbackSource.dopplerLevel = 0f;
				playbackSource.minDistance = (megaphoneEquipped ? Mathf.Max(12.5f, conversationalDistance) : conversationalDistance);
				playbackSource.maxDistance = (megaphoneEquipped ? Mathf.Max(144f, maximumAudibleDistance) : maximumAudibleDistance);
				playbackSource.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(new Keyframe(0f, 1f, 0f, 0f), new Keyframe(0.15f, 0.95f, -0.45f, -0.45f), new Keyframe(0.5f, 0.52f, -1.05f, -1.05f), new Keyframe(0.8f, 0.2f, -0.9f, -0.9f), new Keyframe(1f, 0f, -0.35f, 0f)));
			}
		}

		private void RefreshEnabledState()
		{
			if (!voiceEnabled || microphoneMuted)
			{
				SetTransmitting(value: false);
				presentationVoiceLevel = 0f;
				instantPresentationVoiceLevel = 0f;
			}
			ApplyMetaVoiceState();
			ApplyPlaybackSettings();
			RefreshStatus();
			RaiseStateChanged();
		}

		private void RefreshStatus()
		{
			if (!IsConfigured)
			{
				SetStatus("MetaVoiceChat v4.3 is not configured on this player prefab");
				return;
			}
			if (!base.IsSpawned)
			{
				SetStatus("Voice idle");
				return;
			}
			if (!voiceEnabled)
			{
				SetStatus("Voice disabled");
				return;
			}
			if (!base.IsOwner)
			{
				SetStatus(locallyMuted ? "Crew member muted" : (IsReceiving ? "Receiving voice" : "Voice ready"));
				return;
			}
			if (microphoneMuted)
			{
				SetStatus("Microphone muted");
				return;
			}
			string[] availableMicrophones = AvailableMicrophones;
			if (availableMicrophones.Length == 0)
			{
				SetStatus("No microphone detected");
			}
			else if (!string.IsNullOrWhiteSpace(microphoneDevice) && Array.IndexOf(availableMicrophones, microphoneDevice) < 0)
			{
				SetStatus("Microphone '" + microphoneDevice + "' is unavailable; using system default");
			}
			else if (isTransmitting)
			{
				SetStatus("Transmitting voice");
			}
			else
			{
				SetStatus(pushToTalkEnabled ? "Hold Push To Talk to speak" : "Open microphone");
			}
		}

		private void SetTransmitting(bool value)
		{
			if (isTransmitting != value)
			{
				isTransmitting = value;
				RaiseStateChanged();
			}
		}

		private void SetPresentationVoiceLevel(float value)
		{
			presentationVoiceLevel = Mathf.Max(b: instantPresentationVoiceLevel = Mathf.Clamp01(value), a: presentationVoiceLevel);
		}

		private void SetStatus(string message)
		{
			if (!string.Equals(statusMessage, message, StringComparison.Ordinal))
			{
				statusMessage = message;
				RaiseStateChanged();
			}
		}

		private void RaiseStateChanged()
		{
			StateChanged?.Invoke();
		}

		private void BindLocalSettingsService()
		{
			LocalPauseSettingsService instance = LocalPauseSettingsService.Instance;
			if (!(instance == localSettingsService))
			{
				UnbindLocalSettingsService();
				localSettingsService = instance;
				if (!(localSettingsService == null))
				{
					localSettingsService.SettingsChanged += ApplyLocalVoiceSettings;
					ApplyLocalVoiceSettings();
				}
			}
		}

		private void UnbindLocalSettingsService()
		{
			if (localSettingsService != null)
			{
				localSettingsService.SettingsChanged -= ApplyLocalVoiceSettings;
			}
			localSettingsService = null;
		}

		private void ApplyLocalVoiceSettings()
		{
			LocalGameSettings localGameSettings = localSettingsService?.Settings;
			if (localGameSettings != null)
			{
				VoiceEnabled = localGameSettings.voiceEnabled;
				OutputVolume = localGameSettings.outputVolume;
				if (base.IsOwner)
				{
					PushToTalkEnabled = localGameSettings.pushToTalk;
					MicrophoneMuted = localGameSettings.microphoneMuted;
					InputGain = localGameSettings.inputGain;
					MicrophoneDevice = localGameSettings.microphoneDevice;
				}
			}
		}

		protected override void __initializeVariables()
		{
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			base.__initializeRpcs();
		}

		protected override string __getTypeName()
		{
			return "ProximityVoiceChat";
		}
	}
}

