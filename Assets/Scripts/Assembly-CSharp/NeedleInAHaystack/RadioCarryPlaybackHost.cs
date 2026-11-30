using System;
using NeedleInAHaystack.Gameplay;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal sealed class RadioCarryPlaybackHost : MonoBehaviour
	{
		private const string CommandMessage = "Needle.RadioCarry.Command.v3";

		private const string StateMessage = "Needle.RadioCarry.State.v3";

		private const string StopMessage = "Needle.RadioCarry.Stop.v1";

		private const string StateRequestMessage = "Needle.RadioCarry.Request.v1";

		private static RadioCarryPlaybackHost instance;

		private AudioSource speaker;

		private AudioClip[] tracks = Array.Empty<AudioClip>();

		private float authoredVolume = 0.6f;

		private uint localCommandSequence;

		private uint pendingCommandSequence;

		private uint lastServerCommand;

		private float pendingCommandAt;

		private bool confirmedPower;

		private int confirmedTrack;

		private double confirmedStartedAt;

		private bool carrying;

		private bool powered;

		private ulong carryOwner = ulong.MaxValue;

		private int trackIndex;

		private double trackStartedAt;

		private float ownerResolveDeadline;

		private float throwHoldThreshold = 0.32f;

		private float fullThrowChargeSeconds = 1.05f;

		private bool secondaryHeld;

		private bool secondaryCharging;

		private float secondaryStartedAt;

		private ulong secondaryOwner = ulong.MaxValue;

		private NetworkManager registeredManager;

		private HaystackDirector cachedDirector;

		private RadioSwitchCue lastSwitchCue;

		private int switchCueCount;

		internal static RadioCarryPlaybackHost Instance => instance;

		internal bool HasAuthoritativeCarryPlayback
		{
			get
			{
				if (carrying && registeredManager != null)
				{
					return registeredManager.IsServer;
				}
				return false;
			}
		}

		internal static bool TryGetPresentationSource(out AudioSource source)
		{
			source = ((instance != null) ? instance.speaker : null);
			if (instance != null && instance.carrying && instance.powered && source != null)
			{
				return source.isPlaying;
			}
			return false;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			instance = null;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Boot()
		{
			Ensure();
		}

		internal static RadioCarryPlaybackHost Ensure()
		{
			if (instance != null)
			{
				return instance;
			}
			if (!Application.isPlaying)
			{
				return null;
			}
			GameObject obj = new GameObject("Crew Radio Carry Playback");
			UnityEngine.Object.DontDestroyOnLoad(obj);
			instance = obj.AddComponent<RadioCarryPlaybackHost>();
			return instance;
		}

		internal static void ResetForRunServer()
		{
			if (!(instance == null))
			{
				instance.EnsureMessagingRegistration();
				if (instance.registeredManager != null && instance.registeredManager.IsServer)
				{
					instance.BroadcastStopServer();
				}
				instance.StopCarryLocal();
			}
		}

		private void Awake()
		{
			if (instance != null && instance != this)
			{
				UnityEngine.Object.Destroy(base.gameObject);
				return;
			}
			instance = this;
			speaker = base.gameObject.AddComponent<AudioSource>();
			speaker.playOnAwake = false;
			speaker.loop = false;
			speaker.spatialBlend = 1f;
			speaker.dopplerLevel = 0f;
			speaker.spread = 180f;
			speaker.rolloffMode = AudioRolloffMode.Logarithmic;
			speaker.minDistance = 4f;
			speaker.maxDistance = 35f;
		}

		private void Update()
		{
			EnsureMessagingRegistration();
			if (speaker != null && speaker.isPlaying)
			{
				speaker.volume = RadioEventDuck.Volume(authoredVolume);
			}
			NetworkManager singleton = NetworkManager.Singleton;
			if (registeredManager != null && (singleton == null || singleton != registeredManager || !singleton.IsListening))
			{
				StopCarryLocal();
				UnregisterMessaging();
			}
			else
			{
				if (!carrying)
				{
					return;
				}
				if (pendingCommandSequence != 0 && Time.unscaledTime - pendingCommandAt > 5f)
				{
					pendingCommandSequence = 0u;
					powered = confirmedPower;
					trackIndex = confirmedTrack;
					trackStartedAt = confirmedStartedAt;
					ApplyPlaybackState();
				}
				if (!TryResolveOwnerPlayer(carryOwner, out var player))
				{
					if (carryOwner == ulong.MaxValue && Time.unscaledTime <= ownerResolveDeadline)
					{
						TryResolveOwnerFromInventory();
					}
					return;
				}
				HaystackDirector haystackDirector = ResolveDirector();
				if (registeredManager != null && registeredManager.IsServer && powered && OwnerHasRadioInInventory(carryOwner, haystackDirector) && !OwnerHasEquippedRadio(carryOwner, haystackDirector))
				{
					SetAuthoritativeState(nextPowered: false, trackIndex);
				}
				if (secondaryHeld)
				{
					if (secondaryOwner != carryOwner || !IsCarriedByOwner(player))
					{
						CancelSecondaryOwner(player);
					}
					else if (!secondaryCharging && Time.unscaledTime - secondaryStartedAt >= throwHoldThreshold)
					{
						secondaryCharging = HaystackDirector.TrySetEquippedRadioThrowChargeOwner(player, charging: true, fullThrowChargeSeconds);
					}
				}
				if (haystackDirector != null && haystackDirector.TryGetEquippedToolHandTarget(carryOwner, HandSide.Right, out var worldPoint))
				{
					base.transform.position = worldPoint;
				}
				else
				{
					base.transform.position = player.transform.position + Vector3.up * 1.15f;
				}
				if (registeredManager != null && registeredManager.IsServer && powered && tracks.Length != 0 && tracks[Mathf.Clamp(trackIndex, 0, tracks.Length - 1)] != null && registeredManager.ServerTime.Time >= trackStartedAt + (double)tracks[Mathf.Clamp(trackIndex, 0, tracks.Length - 1)].length)
				{
					SetAuthoritativeState(nextPowered: true, (trackIndex + 1) % tracks.Length);
				}
			}
		}

		internal void BeginPickupTransition(RadioItem radio)
		{
			if (!(radio == null) && !carrying)
			{
				radio.GetCarryPlaybackSnapshot(out tracks, out var sourceTemplate, out authoredVolume, out powered, out trackIndex, out trackStartedAt, out throwHoldThreshold, out fullThrowChargeSeconds);
				CopySourceSettings(sourceTemplate);
				carryOwner = ulong.MaxValue;
				carrying = true;
				ownerResolveDeadline = Time.unscaledTime + 1.5f;
				base.transform.position = radio.transform.position;
				ApplyPlaybackState();
				TryResolveOwnerFromInventory();
				if (registeredManager != null && registeredManager.IsServer && carryOwner != ulong.MaxValue)
				{
					BroadcastStateServer();
				}
			}
		}

		internal bool TrySendOwnerCommand(PhysicsPlayerController player, bool cycleTrack)
		{
			EnsureMessagingRegistration();
			if (!carrying || player == null || !player.IsOwner || player.OwnerClientId != carryOwner || !player.AcceptGameplayInput || !OwnerHasEquippedRadio(carryOwner, ResolveDirector()))
			{
				return false;
			}
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.IsListening || !singleton.IsClient)
			{
				return false;
			}
			uint value = ++localCommandSequence;
			if (value == 0)
			{
				value = ++localCommandSequence;
			}
			bool value2 = cycleTrack || !powered;
			int value3 = ((cycleTrack && tracks.Length != 0) ? ((trackIndex + 1) % tracks.Length) : trackIndex);
			if (!singleton.IsServer)
			{
				AnticipateCarryCommand(value, value2, value3, singleton.ServerTime.Time, cycleTrack);
			}
			using FastBufferWriter messageStream = new FastBufferWriter(16, Allocator.Temp);
			messageStream.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
			messageStream.WriteValueSafe(in value2, default(FastBufferWriter.ForPrimitives));
			messageStream.WriteValueSafe(in value3, default(FastBufferWriter.ForPrimitives));
			messageStream.WriteValueSafe(in cycleTrack, default(FastBufferWriter.ForPrimitives));
			singleton.CustomMessagingManager.SendNamedMessage("Needle.RadioCarry.Command.v3", 0uL, messageStream);
			return true;
		}

		internal bool IsCarriedByOwner(PhysicsPlayerController player)
		{
			if (carrying && player != null && player.IsOwner && player.OwnerClientId == carryOwner)
			{
				return OwnerHasEquippedRadio(carryOwner, ResolveDirector());
			}
			return false;
		}

		internal bool BeginSecondaryOwner(PhysicsPlayerController player)
		{
			if (!IsCarriedByOwner(player))
			{
				return false;
			}
			if (secondaryHeld && secondaryOwner == player.OwnerClientId)
			{
				return true;
			}
			if (secondaryHeld)
			{
				CancelSecondaryOwner(player);
			}
			secondaryHeld = true;
			secondaryCharging = false;
			secondaryStartedAt = Time.unscaledTime;
			secondaryOwner = player.OwnerClientId;
			return true;
		}

		internal void RefreshSecondaryOwner(PhysicsPlayerController player)
		{
			if (secondaryHeld)
			{
				if (!IsCarriedByOwner(player) || player.OwnerClientId != secondaryOwner)
				{
					CancelSecondaryOwner(player);
				}
				else if (!secondaryCharging && Time.unscaledTime - secondaryStartedAt >= throwHoldThreshold)
				{
					secondaryCharging = HaystackDirector.TrySetEquippedRadioThrowChargeOwner(player, charging: true, fullThrowChargeSeconds);
				}
			}
		}

		internal bool ReleaseSecondaryOwner(PhysicsPlayerController player)
		{
			if (!secondaryHeld || player == null || !player.IsOwner || player.OwnerClientId != secondaryOwner)
			{
				return false;
			}
			if (!secondaryCharging && IsCarriedByOwner(player) && Time.unscaledTime - secondaryStartedAt >= throwHoldThreshold)
			{
				secondaryCharging = HaystackDirector.TrySetEquippedRadioThrowChargeOwner(player, charging: true, fullThrowChargeSeconds);
			}
			bool num = secondaryCharging;
			secondaryHeld = false;
			secondaryCharging = false;
			secondaryOwner = ulong.MaxValue;
			if (num)
			{
				return HaystackDirector.TrySetEquippedRadioThrowChargeOwner(player, charging: false, fullThrowChargeSeconds);
			}
			return TrySendOwnerCommand(player, cycleTrack: true);
		}

		private void CancelSecondaryOwner(PhysicsPlayerController player)
		{
			bool num = secondaryCharging;
			secondaryHeld = false;
			secondaryCharging = false;
			secondaryOwner = ulong.MaxValue;
			if (num && player != null && player.IsOwner)
			{
				HaystackDirector.TrySetEquippedRadioThrowChargeOwner(player, charging: false, fullThrowChargeSeconds);
			}
			else
			{
				BuriedFindPolishPresentation.SetHotbarThrowCharge(charging: false, fullThrowChargeSeconds);
			}
		}

		internal void CancelSecondaryForEquipmentChangeOwner(PhysicsPlayerController player)
		{
			if (!(player == null) && player.IsOwner && (secondaryOwner == ulong.MaxValue || secondaryOwner == player.OwnerClientId))
			{
				secondaryHeld = false;
				secondaryCharging = false;
				secondaryOwner = ulong.MaxValue;
				BuriedFindPolishPresentation.SetHotbarThrowCharge(charging: false, fullThrowChargeSeconds);
			}
		}

		internal bool TryGetCarryPowerServer(ulong ownerClientId, out bool result)
		{
			result = powered;
			if (registeredManager != null && registeredManager.IsServer && carrying)
			{
				return carryOwner == ownerClientId;
			}
			return false;
		}

		internal void TryHandoffToWorld(RadioItem radio)
		{
			HandoffToWorldServer(radio, allowInventoryRadio: false);
		}

		internal void HandoffThrownRadioToWorldServer(RadioItem radio)
		{
			HandoffToWorldServer(radio, allowInventoryRadio: true);
		}

		private void HandoffToWorldServer(RadioItem radio, bool allowInventoryRadio)
		{
			if (carrying && !(radio == null) && !(registeredManager == null) && registeredManager.IsServer && (allowInventoryRadio || !OwnerHasRadioInInventory(carryOwner, ResolveDirector())))
			{
				bool flag = powered;
				int num = trackIndex;
				double startedAt = trackStartedAt;
				BroadcastStopServer();
				StopCarryLocal();
				radio.AdoptCarryPlaybackServer(flag, num, startedAt);
			}
		}

		private void TryResolveOwnerFromInventory()
		{
			if (!carrying || carryOwner != ulong.MaxValue)
			{
				return;
			}
			NetworkManager singleton = NetworkManager.Singleton;
			HaystackDirector haystackDirector = ResolveDirector();
			if (singleton == null || haystackDirector == null || singleton.SpawnManager == null)
			{
				return;
			}
			foreach (NetworkObject spawnedObjects in singleton.SpawnManager.SpawnedObjectsList)
			{
				if (!(spawnedObjects == null) && spawnedObjects.IsPlayerObject && OwnerHasRadioInInventory(spawnedObjects.OwnerClientId, haystackDirector))
				{
					carryOwner = spawnedObjects.OwnerClientId;
					if (singleton.IsServer)
					{
						BroadcastStateServer();
					}
					break;
				}
			}
		}

		private static bool TryResolveOwnerPlayer(ulong ownerClientId, out PhysicsPlayerController player)
		{
			player = null;
			if (ownerClientId == ulong.MaxValue)
			{
				return false;
			}
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton?.SpawnManager == null)
			{
				return false;
			}
			foreach (NetworkObject spawnedObjects in singleton.SpawnManager.SpawnedObjectsList)
			{
				if (!(spawnedObjects == null) && spawnedObjects.IsPlayerObject && spawnedObjects.OwnerClientId == ownerClientId)
				{
					player = spawnedObjects.GetComponent<PhysicsPlayerController>();
					return player != null;
				}
			}
			return false;
		}

		private HaystackDirector ResolveDirector()
		{
			if (cachedDirector == null || !cachedDirector.isActiveAndEnabled)
			{
				cachedDirector = UnityEngine.Object.FindFirstObjectByType<HaystackDirector>(FindObjectsInactive.Exclude);
			}
			return cachedDirector;
		}

		private static bool OwnerHasRadioInInventory(ulong ownerClientId, HaystackDirector director)
		{
			if (ownerClientId == ulong.MaxValue || director == null)
			{
				return false;
			}
			for (int i = 0; i < 7; i++)
			{
				if (director.GetHotbarTool(ownerClientId, i) == HayTool.Radio)
				{
					return true;
				}
			}
			return false;
		}

		private static bool OwnerHasEquippedRadio(ulong ownerClientId, HaystackDirector director)
		{
			if (director != null)
			{
				return director.GetEquippedTool(ownerClientId) == HayTool.Radio;
			}
			return false;
		}

		private void EnsureMessagingRegistration()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton == null || !singleton.IsListening || singleton.CustomMessagingManager == null || registeredManager == singleton)
			{
				return;
			}
			UnregisterMessaging();
			registeredManager = singleton;
			singleton.CustomMessagingManager.RegisterNamedMessageHandler("Needle.RadioCarry.Command.v3", HandleCommand);
			singleton.CustomMessagingManager.RegisterNamedMessageHandler("Needle.RadioCarry.State.v3", HandleState);
			singleton.CustomMessagingManager.RegisterNamedMessageHandler("Needle.RadioCarry.Stop.v1", HandleStop);
			singleton.CustomMessagingManager.RegisterNamedMessageHandler("Needle.RadioCarry.Request.v1", HandleStateRequest);
			if (!singleton.IsClient || singleton.IsServer)
			{
				return;
			}
			using FastBufferWriter messageStream = new FastBufferWriter(1, Allocator.Temp);
			singleton.CustomMessagingManager.SendNamedMessage("Needle.RadioCarry.Request.v1", 0uL, messageStream);
		}

		private void UnregisterMessaging()
		{
			if (registeredManager?.CustomMessagingManager != null)
			{
				registeredManager.CustomMessagingManager.UnregisterNamedMessageHandler("Needle.RadioCarry.Command.v3");
				registeredManager.CustomMessagingManager.UnregisterNamedMessageHandler("Needle.RadioCarry.State.v3");
				registeredManager.CustomMessagingManager.UnregisterNamedMessageHandler("Needle.RadioCarry.Stop.v1");
				registeredManager.CustomMessagingManager.UnregisterNamedMessageHandler("Needle.RadioCarry.Request.v1");
			}
			registeredManager = null;
		}

		private void AnticipateCarryCommand(uint sequence, bool nextPower, int nextTrack, double startedAt, bool cycleTrack)
		{
			if (pendingCommandSequence == 0)
			{
				confirmedPower = powered;
				confirmedTrack = trackIndex;
				confirmedStartedAt = trackStartedAt;
			}
			RadioSwitchCue cue = RadioSwitchFeedback.Resolve(powered, nextPower, cycleTrack);
			pendingCommandSequence = sequence;
			pendingCommandAt = Time.unscaledTime;
			powered = nextPower;
			trackIndex = nextTrack;
			trackStartedAt = startedAt;
			ApplyPlaybackState();
			PlayCarrySwitchFeedback(cue);
		}

		private void HandleCommand(ulong senderClientId, FastBufferReader reader)
		{
			if (registeredManager == null || !registeredManager.IsServer)
			{
				return;
			}
			reader.ReadValueSafe(out uint value, default(FastBufferWriter.ForPrimitives));
			reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
			reader.ReadValueSafe(out int value3, default(FastBufferWriter.ForPrimitives));
			reader.ReadValueSafe(out bool value4, default(FastBufferWriter.ForPrimitives));
			if (senderClientId != carryOwner || !OwnerHasEquippedRadio(senderClientId, ResolveDirector()))
			{
				if (!carrying)
				{
					using (FastBufferWriter messageStream = new FastBufferWriter(1, Allocator.Temp))
					{
						registeredManager.CustomMessagingManager.SendNamedMessage("Needle.RadioCarry.Stop.v1", senderClientId, messageStream);
						return;
					}
				}
				SendStateServer(senderClientId, value);
			}
			else
			{
				lastServerCommand = value;
				SetAuthoritativeState(value2, value3, value4);
			}
		}

		private void HandleStateRequest(ulong senderClientId, FastBufferReader _)
		{
			if (!(registeredManager == null) && registeredManager.IsServer && carrying)
			{
				SendStateServer(senderClientId);
			}
		}

		private void HandleState(ulong _, FastBufferReader reader)
		{
			reader.ReadValueSafe(out ulong value, default(FastBufferWriter.ForPrimitives));
			reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
			reader.ReadValueSafe(out int value3, default(FastBufferWriter.ForPrimitives));
			reader.ReadValueSafe(out double value4, default(FastBufferWriter.ForPrimitives));
			reader.ReadValueSafe(out uint value5, default(FastBufferWriter.ForPrimitives));
			reader.ReadValueSafe(out byte value6, default(FastBufferWriter.ForPrimitives));
			ApplyCarryAcknowledgement(value, value2, value3, value4, value5, (RadioSwitchCue)value6);
		}

		private void ApplyCarryAcknowledgement(ulong owner, bool nextPowered, int nextTrackIndex, double nextStartedAt, uint acknowledgedSequence, RadioSwitchCue announcedCue)
		{
			confirmedPower = nextPowered;
			confirmedTrack = nextTrackIndex;
			confirmedStartedAt = nextStartedAt;
			bool flag = pendingCommandSequence != 0 && owner == carryOwner;
			if (!flag || acknowledgedSequence >= pendingCommandSequence)
			{
				bool flag2 = flag && powered == nextPowered && trackIndex == nextTrackIndex;
				pendingCommandSequence = 0u;
				bool flag3 = carrying;
				bool num = carrying && powered != nextPowered;
				EnsureCatalogFromRegisteredPrefab();
				carrying = true;
				carryOwner = owner;
				powered = nextPowered;
				trackIndex = nextTrackIndex;
				trackStartedAt = nextStartedAt;
				if (!flag2)
				{
					ApplyPlaybackState();
				}
				if (num)
				{
					PlayCarrySwitchFeedback(nextPowered ? RadioSwitchCue.PowerOn : RadioSwitchCue.PowerOff);
				}
				else if (((announcedCue == RadioSwitchCue.Channel) & flag3 & nextPowered) && !flag && (registeredManager == null || !registeredManager.IsServer))
				{
					PlayCarrySwitchFeedback(RadioSwitchCue.Channel);
				}
			}
		}

		private void PlayCarrySwitchFeedback(RadioSwitchCue cue)
		{
			if (cue != RadioSwitchCue.None)
			{
				lastSwitchCue = cue;
				switchCueCount++;
				RadioSwitchFeedback.Play(cue, base.transform);
			}
		}

		private void HandleStop(ulong _, FastBufferReader __)
		{
			StopCarryLocal();
		}

		private void SetAuthoritativeState(bool nextPowered, int nextTrackIndex, bool channelCommand = false)
		{
			if (!(registeredManager == null) && registeredManager.IsServer)
			{
				RadioSwitchCue radioSwitchCue = RadioSwitchFeedback.Resolve(powered, nextPowered, channelCommand);
				powered = nextPowered;
				trackIndex = ((tracks.Length != 0) ? Mathf.Clamp(nextTrackIndex, 0, tracks.Length - 1) : 0);
				trackStartedAt = registeredManager.ServerTime.Time;
				ApplyPlaybackState();
				BroadcastStateServer((radioSwitchCue == RadioSwitchCue.Channel) ? radioSwitchCue : RadioSwitchCue.None);
				if (registeredManager.IsClient)
				{
					PlayCarrySwitchFeedback(radioSwitchCue);
				}
			}
		}

		private void BroadcastStateServer(RadioSwitchCue announcedCue = RadioSwitchCue.None)
		{
			if (registeredManager == null || !registeredManager.IsServer)
			{
				return;
			}
			foreach (ulong connectedClientsId in registeredManager.ConnectedClientsIds)
			{
				SendStateServer(connectedClientsId, null, announcedCue);
			}
		}

		private void SendStateServer(ulong clientId, uint? acknowledgedSequence = null, RadioSwitchCue announcedCue = RadioSwitchCue.None)
		{
			FastBufferWriter messageStream = new FastBufferWriter(32, Allocator.Temp);
			try
			{
				messageStream.WriteValueSafe(in carryOwner, default(FastBufferWriter.ForPrimitives));
				messageStream.WriteValueSafe(in powered, default(FastBufferWriter.ForPrimitives));
				messageStream.WriteValueSafe(in trackIndex, default(FastBufferWriter.ForPrimitives));
				messageStream.WriteValueSafe(in trackStartedAt, default(FastBufferWriter.ForPrimitives));
				messageStream.WriteValueSafe<uint>(acknowledgedSequence ?? lastServerCommand, default(FastBufferWriter.ForPrimitives));
				byte value = (byte)announcedCue;
				messageStream.WriteValueSafe(in value, default(FastBufferWriter.ForPrimitives));
				registeredManager.CustomMessagingManager.SendNamedMessage("Needle.RadioCarry.State.v3", clientId, messageStream);
			}
			finally
			{
				((IDisposable)messageStream/*cast due to constrained. prefix*/).Dispose();
			}
		}

		private void BroadcastStopServer()
		{
			if (registeredManager == null || !registeredManager.IsServer)
			{
				return;
			}
			using FastBufferWriter messageStream = new FastBufferWriter(1, Allocator.Temp);
			foreach (ulong connectedClientsId in registeredManager.ConnectedClientsIds)
			{
				registeredManager.CustomMessagingManager.SendNamedMessage("Needle.RadioCarry.Stop.v1", connectedClientsId, messageStream);
			}
		}

		private void ApplyPlaybackState()
		{
			if (speaker == null)
			{
				return;
			}
			if (!powered || tracks == null || tracks.Length == 0)
			{
				speaker.Stop();
				speaker.clip = global::RecoveryAudio.Resolve(null);
				return;
			}
			AudioClip audioClip = tracks[Mathf.Clamp(trackIndex, 0, tracks.Length - 1)];
			if (!(audioClip == null))
			{
				speaker.Stop();
				speaker.clip = global::RecoveryAudio.Resolve(audioClip);
				speaker.volume = RadioEventDuck.Volume(authoredVolume);
				speaker.Play();
				float num = Mathf.Clamp((float)(((registeredManager != null && registeredManager.IsListening) ? registeredManager.ServerTime.Time : Time.timeAsDouble) - trackStartedAt), 0f, Mathf.Max(0f, audioClip.length - 0.02f));
				if (num > 0f)
				{
					speaker.time = num;
				}
			}
		}

		private void CopySourceSettings(AudioSource sourceTemplate)
		{
			if (!(speaker == null) && !(sourceTemplate == null))
			{
				speaker.outputAudioMixerGroup = sourceTemplate.outputAudioMixerGroup;
				speaker.mute = sourceTemplate.mute;
				speaker.bypassEffects = sourceTemplate.bypassEffects;
				speaker.bypassListenerEffects = sourceTemplate.bypassListenerEffects;
				speaker.bypassReverbZones = sourceTemplate.bypassReverbZones;
				speaker.priority = sourceTemplate.priority;
				speaker.panStereo = sourceTemplate.panStereo;
				speaker.spatialBlend = sourceTemplate.spatialBlend;
				speaker.reverbZoneMix = sourceTemplate.reverbZoneMix;
				speaker.dopplerLevel = 0f;
				speaker.spread = 180f;
				speaker.rolloffMode = sourceTemplate.rolloffMode;
				speaker.minDistance = sourceTemplate.minDistance;
				speaker.maxDistance = sourceTemplate.maxDistance;
			}
		}

		private void EnsureCatalogFromRegisteredPrefab()
		{
			if (tracks != null && tracks.Length != 0)
			{
				return;
			}
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton?.NetworkConfig?.Prefabs == null)
			{
				return;
			}
			foreach (NetworkPrefab prefab in singleton.NetworkConfig.Prefabs.Prefabs)
			{
				RadioItem radioItem = ((prefab?.Prefab != null) ? prefab.Prefab.GetComponent<RadioItem>() : null);
				if (!(radioItem == null))
				{
					radioItem.GetCarryPlaybackSnapshot(out tracks, out var sourceTemplate, out authoredVolume, out var _, out var _, out var _, out throwHoldThreshold, out fullThrowChargeSeconds);
					CopySourceSettings(sourceTemplate);
					break;
				}
			}
		}

		private void StopCarryLocal()
		{
			pendingCommandSequence = (lastServerCommand = 0u);
			if (secondaryHeld)
			{
				BuriedFindPolishPresentation.SetHotbarThrowCharge(charging: false, fullThrowChargeSeconds);
			}
			secondaryHeld = false;
			secondaryCharging = false;
			secondaryOwner = ulong.MaxValue;
			carrying = false;
			powered = false;
			carryOwner = ulong.MaxValue;
			cachedDirector = null;
			if (speaker != null)
			{
				speaker.Stop();
				speaker.clip = global::RecoveryAudio.Resolve(null);
			}
		}

		private void OnDestroy()
		{
			UnregisterMessaging();
			if (instance == this)
			{
				instance = null;
			}
		}
	}
}
