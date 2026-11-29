using System;
using System.Collections;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	public sealed class RadioItem : HandheldItem
	{
		internal static readonly string[] RoyaleCalmTracks = new string[2] { "06_田間的和風", "07_Warm_Felt_Piano" };

		private static bool royaleOn = true;

		private static int royaleTrack = -1;

		private static int royaleSerial = 1;

		private static RadioItem royaleSpeaker;

		private bool royaleHeard;

		private float royaleGain;

		private bool royaleSilencedByMatch = true;

		private bool royalePlaced;

		[SerializeField]
		private AudioClip[] tracks = Array.Empty<AudioClip>();

		[SerializeField]
		private AudioSource speaker;

		[SerializeField]
		[Range(0f, 1f)]
		private float speakerVolume = 0.6f;

		[SerializeField]
		[Min(0.5f)]
		private float interactRange = 4.5f;

		[Header("Power feedback")]
		[SerializeField]
		private Transform powerKnob;

		[SerializeField]
		private Renderer powerLed;

		[SerializeField]
		[Range(0.001f, 0.03f)]
		private float knobDepression = 0.008f;

		[SerializeField]
		[Range(0.1f, 0.2f)]
		private float playbackFadeSeconds = 0.15f;

		[SerializeField]
		private Color poweredLedColor = new Color(0.16f, 1f, 0.22f, 1f);

		[SerializeField]
		private Color unpoweredLedColor = new Color(0.025f, 0.055f, 0.03f, 1f);

		[Header("Charged throw")]
		[Tooltip("RMB taps shorter than this change track; a deliberate hold starts charging a throw.")]
		[SerializeField]
		[Min(0.1f)]
		private float throwHoldThreshold = 0.32f;

		[SerializeField]
		[Min(0.1f)]
		private float fullThrowChargeSeconds = 1.05f;

		[SerializeField]
		[Min(0f)]
		private float minimumThrowImpulse = 3.5f;

		[SerializeField]
		[Min(0.1f)]
		private float maximumThrowImpulse = 11f;

		[SerializeField]
		[Min(0f)]
		private float upwardAimBias = 0.08f;

		[SerializeField]
		[Min(0f)]
		private float throwSpinImpulse = 1.15f;

		[SerializeField]
		[Min(0f)]
		private float throwerCollisionGraceSeconds = 0.2f;

		private readonly NetworkVariable<bool> networkPowered = new NetworkVariable<bool>(value: false);

		private readonly NetworkVariable<int> networkTrackIndex = new NetworkVariable<int>(0);

		private readonly NetworkVariable<double> networkTrackStartedAt = new NetworkVariable<double>(0.0);

		private readonly NetworkVariable<int> networkPlaySerial = new NetworkVariable<int>(0);

		private double serverTrackEndsAt = double.PositiveInfinity;

		private double nextWorldToggleAt;

		private double nextWorldCycleAt;

		private int appliedPlaySerial = -1;

		private bool preparedPowered;

		private bool presentationInitialized;

		private float targetSpeakerVolume;

		private AudioClip pendingTrack;

		private int pendingPlaySerial = -1;

		private float knobPress01;

		private Vector3 knobRestLocalPosition;

		private Coroutine presentationRoutine;

		private MaterialPropertyBlock ledProperties;

		private bool playbackAnticipated;

		private bool playbackAwaitingAck;

		private bool anticipatedPower;

		private int anticipatedTrack;

		private int anticipatedSerial;

		private double anticipatedStartedAt;

		private uint playbackSequence;

		private float playbackRequestAt;

		internal const float NonDirectionalSpread = 180f;

		public override bool IsAvailableAsHandheld => !RoyaleSession.IsActive;

		private bool InRoyaleWorld
		{
			get
			{
				if (RoyaleSession.IsActive)
				{
					return base.Mode == HandheldItemMode.World;
				}
				return false;
			}
		}

		internal bool AcceptsWorldButtons
		{
			get
			{
				if (!base.IsWorldPickup)
				{
					return InRoyaleWorld;
				}
				return true;
			}
		}

		private bool IsRoyaleSpeaker
		{
			get
			{
				if (royaleSpeaker == null || !royaleSpeaker.IsSpawned)
				{
					royaleSpeaker = this;
				}
				return royaleSpeaker == this;
			}
		}

		private int RoyaleTrackIndex
		{
			get
			{
				if (royaleTrack < 0 || royaleTrack >= TrackCount || IsRoyaleCalmTrack(tracks[royaleTrack]))
				{
					royaleTrack = NextRoyaleTrack(tracks, (TrackCount > 0) ? (UnityEngine.Random.Range(0, TrackCount) - 1) : (-1));
				}
				return royaleTrack;
			}
		}

		private bool RoyalePower
		{
			get
			{
				if (royaleOn && IsRoyaleSpeaker)
				{
					return RoyaleTrackIndex >= 0;
				}
				return false;
			}
		}

		private float PlaybackVolume => RadioEventDuck.Volume(speakerVolume) * (RoyaleSession.IsActive ? royaleGain : 1f);

		internal AudioClip[] AuthoredTracks => tracks;

		private bool PresentedPower
		{
			get
			{
				if (!RoyaleSession.IsActive)
				{
					if (!playbackAnticipated)
					{
						return networkPowered.Value;
					}
					return anticipatedPower;
				}
				return RoyalePower;
			}
		}

		private int PresentedTrack
		{
			get
			{
				if (!RoyaleSession.IsActive)
				{
					if (!playbackAnticipated)
					{
						return networkTrackIndex.Value;
					}
					return anticipatedTrack;
				}
				return Mathf.Max(0, RoyaleTrackIndex);
			}
		}

		private int PresentedSerial
		{
			get
			{
				if (!RoyaleSession.IsActive)
				{
					if (!playbackAnticipated)
					{
						return networkPlaySerial.Value;
					}
					return anticipatedSerial;
				}
				return royaleSerial;
			}
		}

		private double PresentedStartedAt
		{
			get
			{
				if (!RoyaleSession.IsActive)
				{
					if (!playbackAnticipated)
					{
						return networkTrackStartedAt.Value;
					}
					return anticipatedStartedAt;
				}
				return 0.0;
			}
		}

		public bool IsPowered => PresentedPower;

		public int TrackCount
		{
			get
			{
				AudioClip[] array = tracks;
				if (array == null)
				{
					return 0;
				}
				return array.Length;
			}
		}

		public override bool AllowsWorldInteract
		{
			get
			{
				if (!base.IsWorldPickup && !base.IsDeployed)
				{
					return InRoyaleWorld;
				}
				return true;
			}
		}

		internal float FullThrowChargeSeconds => Mathf.Max(0.1f, fullThrowChargeSeconds);

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetRoyaleRadio()
		{
			royaleOn = true;
			royaleTrack = -1;
			royaleSerial = 1;
			royaleSpeaker = null;
		}

		internal static bool IsRoyaleCalmTrack(AudioClip clip)
		{
			if (clip != null)
			{
				return Array.IndexOf(RoyaleCalmTracks, clip.name) >= 0;
			}
			return false;
		}

		internal static int NextRoyaleTrack(AudioClip[] playlist, int from)
		{
			int num = ((playlist != null) ? playlist.Length : 0);
			for (int i = 1; i <= num; i++)
			{
				int num2 = (((from < 0) ? (-1) : from) + i) % num;
				if (playlist[num2] != null && !IsRoyaleCalmTrack(playlist[num2]))
				{
					return num2;
				}
			}
			return -1;
		}

		private static float RoyaleMatchGain()
		{
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			if (activeLocalDirector == null || !activeLocalDirector.IsRoyaleMatch)
			{
				return 0f;
			}
			RoyaleMatchState royaleMatch = activeLocalDirector.RoyaleMatch;
			return RoyaleRules.MusicGain(royaleMatch.PhaseValue, royaleMatch.PhaseEndsAt, activeLocalDirector.RoyaleNow, royaleMatch.MusicFadeInSeconds);
		}

		private string RoyaleContextPrompt()
		{
			if (TrackCount != 0)
			{
				return "LMB  " + (IsPowered ? "Turn off" : "Turn on") + "    RMB  Next track    " + (IsPowered ? CurrentTrackName() : "Off");
			}
			return "LMB  " + (IsPowered ? "Turn off" : "Turn on") + "    RMB  Next track    No tapes loaded";
		}

		private void RoyaleLocalCommand(bool cycle)
		{
			bool royalePower = RoyalePower;
			if (cycle)
			{
				royaleOn = true;
				royaleTrack = NextRoyaleTrack(tracks, RoyaleTrackIndex);
			}
			else
			{
				royaleOn = !royaleOn;
			}
			royaleSerial++;
			royaleHeard = false;
			PlaySwitchFeedback(RadioSwitchFeedback.Resolve(royalePower, RoyalePower, cycle));
			ApplyLedState(PresentedPower);
			ApplyPlayback();
		}

		internal void PlaceForRoyaleServer(Pose pose)
		{
			if (base.IsServer && base.IsSpawned && base.Mode == HandheldItemMode.World)
			{
				royalePlaced = true;
				SetServerPose(pose.position, pose.rotation, dynamic: false);
				if (base.Body != null)
				{
					base.Body.constraints = RigidbodyConstraints.FreezeAll;
				}
			}
		}

		internal bool TryMeasureUpright(Quaternion upright, out float footDepth, out Vector3 centreOffset, out Vector3 halfSize)
		{
			footDepth = 0f;
			centreOffset = (halfSize = Vector3.zero);
			Quaternion rotation = base.transform.rotation;
			base.transform.rotation = upright;
			Physics.SyncTransforms();
			Bounds? bounds = null;
			Collider[] componentsInChildren = GetComponentsInChildren<Collider>(includeInactive: false);
			foreach (Collider collider in componentsInChildren)
			{
				if (collider != null && collider.enabled && !collider.isTrigger)
				{
					Bounds value;
					if (bounds.HasValue)
					{
						Bounds valueOrDefault = bounds.GetValueOrDefault();
						value = Grow(valueOrDefault, collider.bounds);
					}
					else
					{
						value = collider.bounds;
					}
					bounds = value;
				}
			}
			base.transform.rotation = rotation;
			Physics.SyncTransforms();
			if (bounds.HasValue)
			{
				Bounds valueOrDefault2 = bounds.GetValueOrDefault();
				footDepth = base.transform.position.y - valueOrDefault2.min.y;
				centreOffset = valueOrDefault2.center - base.transform.position;
				halfSize = valueOrDefault2.extents;
				return true;
			}
			return false;
			static Bounds Grow(Bounds b, Bounds add)
			{
				b.Encapsulate(add);
				return b;
			}
		}

		private void TickRoyaleRadio()
		{
			if (!RoyaleSession.IsActive)
			{
				return;
			}
			if (base.IsServer && base.Body != null && base.Body.constraints != RigidbodyConstraints.FreezeAll)
			{
				base.Body.constraints = RigidbodyConstraints.FreezeAll;
			}
			if (base.IsServer && royalePlaced && base.Body != null && !base.Body.isKinematic)
			{
				base.Body.isKinematic = true;
			}
			if (speaker == null || !base.IsSpawned)
			{
				return;
			}
			if (speaker.spatialBlend != 0f)
			{
				speaker.spatialBlend = 0f;
			}
			royaleGain = RoyaleMatchGain();
			if (!RoyalePower)
			{
				royaleHeard = false;
			}
			else if (royaleGain <= 0f)
			{
				royaleSilencedByMatch = true;
				royaleHeard = false;
				if (speaker.isPlaying && speaker.volume <= 0.001f)
				{
					speaker.Stop();
				}
			}
			else if (royaleSilencedByMatch)
			{
				royaleSilencedByMatch = false;
				royaleHeard = false;
				if (speaker.isPlaying)
				{
					speaker.Stop();
				}
				royaleTrack = NextRoyaleTrack(tracks, RoyaleTrackIndex);
				royaleSerial++;
				ApplyPlayback();
			}
			else if (speaker.isPlaying)
			{
				royaleHeard = true;
			}
			else if (royaleHeard && pendingTrack == null && appliedPlaySerial == royaleSerial)
			{
				royaleHeard = false;
				royaleTrack = NextRoyaleTrack(tracks, RoyaleTrackIndex);
				royaleSerial++;
				ApplyPlayback();
			}
			else if (!royaleHeard && pendingTrack == null && appliedPlaySerial != royaleSerial)
			{
				ApplyPlayback();
			}
		}

		protected override void Awake()
		{
			base.Awake();
			AccurateNeedleItemColliders.Rebuild(base.gameObject, base.PickupCollider, base.VisualRoot);
			HayHeldPresentationProfile hayHeldPresentationProfile = HayHeldPresentationProfiles.ForTool(HayTool.Radio);
			ConfigureHeldPresentationRuntime(base.VisualRoot, HandSide.Right, configuredOccupiesBothHands: true, hayHeldPresentationProfile.OwnerPosition, hayHeldPresentationProfile.OwnerEuler, hayHeldPresentationProfile.OwnerRightGripLocalPosition, hayHeldPresentationProfile.OwnerLeftGripLocalPosition, Vector3.zero, hayHeldPresentationProfile.OwnerScale, hayHeldPresentationProfile.ObserverScale, default, configuredHeldVisualScaleIsWorldSpace: false, hayHeldPresentationProfile.OwnerItemOffsetPosition, hayHeldPresentationProfile.OwnerItemOffsetEuler, hayHeldPresentationProfile.ObserverItemOffsetPosition, hayHeldPresentationProfile.ObserverItemOffsetEuler, hayHeldPresentationProfile.OwnerItemOffsetScale, hayHeldPresentationProfile.ObserverItemOffsetScale);
			ConfigureObserverHeldGripsRuntime(hayHeldPresentationProfile.ObserverRightGripLocalPosition, hayHeldPresentationProfile.ObserverLeftGripLocalPosition);
			ConfigureObserverHeldPoseRuntime(hayHeldPresentationProfile.ObserverPosition, hayHeldPresentationProfile.ObserverEuler, hayHeldPresentationProfile.ObserverItemOffsetPosition, hayHeldPresentationProfile.ObserverItemOffsetEuler, hayHeldPresentationProfile.ObserverItemOffsetScale);
			ConfigureWorldSpeaker();
			ResolveFeedbackReferences();
		}

		public override void OnNetworkSpawn()
		{
			base.OnNetworkSpawn();
			RadioCarryPlaybackHost radioCarryPlaybackHost = RadioCarryPlaybackHost.Ensure();
			NetworkVariable<bool> networkVariable = networkPowered;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Combine(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandlePlaybackStateChanged));
			NetworkVariable<int> networkVariable2 = networkPlaySerial;
			networkVariable2.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Combine(networkVariable2.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandlePlaybackStateChanged));
			if (base.IsServer && preparedPowered && (radioCarryPlaybackHost == null || !radioCarryPlaybackHost.HasAuthoritativeCarryPlayback))
			{
				networkPowered.Value = true;
				StartTrackServer(networkTrackIndex.Value);
			}
			ApplyLedState(networkPowered.Value);
			ApplyPlayback();
			presentationInitialized = true;
			presentationRoutine = StartCoroutine(PresentationRoutine());
		}

		public void PreparePowerServer(bool powered)
		{
			preparedPowered = powered;
		}

		public override void OnNetworkDespawn()
		{
			NetworkVariable<bool> networkVariable = networkPowered;
			networkVariable.OnValueChanged = (NetworkVariable<bool>.OnValueChangedDelegate)Delegate.Remove(networkVariable.OnValueChanged, new NetworkVariable<bool>.OnValueChangedDelegate(HandlePlaybackStateChanged));
			NetworkVariable<int> networkVariable2 = networkPlaySerial;
			networkVariable2.OnValueChanged = (NetworkVariable<int>.OnValueChangedDelegate)Delegate.Remove(networkVariable2.OnValueChanged, new NetworkVariable<int>.OnValueChangedDelegate(HandlePlaybackStateChanged));
			presentationInitialized = false;
			playbackAnticipated = (playbackAwaitingAck = false);
			if (presentationRoutine != null)
			{
				StopCoroutine(presentationRoutine);
				presentationRoutine = null;
			}
			if (speaker != null)
			{
				speaker.Stop();
			}
			base.OnNetworkDespawn();
		}

		internal void PrepareInventoryPickupTransitionServer()
		{
			if (base.IsServer && base.IsSpawned)
			{
				PrepareInventoryPickupTransitionClientRpc();
			}
		}

		[ClientRpc]
		private void PrepareInventoryPickupTransitionClientRpc()
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				ClientRpcParams clientRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendClientRpc(3343269146u, clientRpcParams, RpcDelivery.Reliable);
				__endSendClientRpc(ref bufferWriter, 3343269146u, clientRpcParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				RadioCarryPlaybackHost.Ensure()?.BeginPickupTransition(this);
			}
		}

		public override bool TryPrimaryUseOwner(HandheldItemController holder)
		{
			if (holder == null || !holder.IsOwner || !IsHeldBy(holder.OwnerClientId, base.PickupHand))
			{
				return false;
			}
			RequestPlaybackOwner(holder, cycle: false, world: false);
			return true;
		}

		public bool TryCycleTrackOwner(HandheldItemController holder)
		{
			if (holder == null || !holder.IsOwner || !IsHeldBy(holder.OwnerClientId, base.PickupHand))
			{
				return false;
			}
			RequestPlaybackOwner(holder, cycle: true, world: false);
			return true;
		}

		public static bool TryToggleHeldRadioOwner(PhysicsPlayerController player)
		{
			return RadioCarryPlaybackHost.Ensure()?.TrySendOwnerCommand(player, cycleTrack: false) ?? false;
		}

		public static bool IsHeldRadioOwner(PhysicsPlayerController player)
		{
			return RadioCarryPlaybackHost.Ensure()?.IsCarriedByOwner(player) ?? false;
		}

		public static bool TryCycleHeldRadioOwner(PhysicsPlayerController player)
		{
			return RadioCarryPlaybackHost.Ensure()?.TrySendOwnerCommand(player, cycleTrack: true) ?? false;
		}

		public static bool BeginHeldRadioSecondaryOwner(PhysicsPlayerController player)
		{
			return RadioCarryPlaybackHost.Ensure()?.BeginSecondaryOwner(player) ?? false;
		}

		public static void RefreshHeldRadioSecondaryOwner(PhysicsPlayerController player)
		{
			RadioCarryPlaybackHost.Instance?.RefreshSecondaryOwner(player);
		}

		public static bool ReleaseHeldRadioSecondaryOwner(PhysicsPlayerController player)
		{
			return RadioCarryPlaybackHost.Instance?.ReleaseSecondaryOwner(player) ?? false;
		}

		internal static void CancelHeldRadioSecondaryForEquipmentChangeOwner(PhysicsPlayerController player)
		{
			RadioCarryPlaybackHost.Instance?.CancelSecondaryForEquipmentChangeOwner(player);
		}

		internal static bool TryGetCarryPowerServer(ulong ownerClientId, out bool powered)
		{
			powered = false;
			RadioCarryPlaybackHost instance = RadioCarryPlaybackHost.Instance;
			if (instance != null)
			{
				return instance.TryGetCarryPowerServer(ownerClientId, out powered);
			}
			return false;
		}

		public bool TryToggleWorldPowerOwner(HandheldItemController holder)
		{
			if (holder == null || !holder.IsOwner || (!base.IsWorldPickup && !InRoyaleWorld))
			{
				return false;
			}
			RequestPlaybackOwner(holder, cycle: false, world: true);
			return true;
		}

		public bool TryCycleWorldTrackOwner(HandheldItemController holder)
		{
			if (holder == null || !holder.IsOwner || (!base.IsWorldPickup && !InRoyaleWorld))
			{
				return false;
			}
			RequestPlaybackOwner(holder, cycle: true, world: true);
			return true;
		}

		public override bool TryInteractOwner(HandheldItemController holder)
		{
			if (holder == null || !holder.IsOwner || !AllowsWorldInteract)
			{
				return false;
			}
			if (Vector3.Distance(holder.transform.position, base.transform.position) > interactRange)
			{
				return false;
			}
			RequestPlaybackOwner(holder, cycle: true, world: true);
			return true;
		}

		public override string GetContextPromptOwner(HandheldItemController holder)
		{
			if (holder != null && IsHeldBy(holder.OwnerClientId, base.PickupHand))
			{
				string text = (IsPowered ? "Turn off" : "Turn on");
				if (TrackCount != 0)
				{
					return "LEFT CLICK  " + text + "    RIGHT CLICK  Next track    G  Drop    " + CurrentTrackName();
				}
				return "LEFT CLICK  " + text + "    RIGHT CLICK  Next track    G  Drop    No tapes loaded";
			}
			if (InRoyaleWorld)
			{
				return RoyaleContextPrompt();
			}
			if (AllowsWorldInteract)
			{
				if (TrackCount != 0)
				{
					return "E  Pick up    LMB  " + (IsPowered ? "Turn off" : "Turn on") + "    RMB  Next track    " + (IsPowered ? CurrentTrackName() : "Off");
				}
				return "E  Pick up    LMB  " + (IsPowered ? "Turn off" : "Turn on") + "    RMB  Next track    No tapes loaded";
			}
			return base.GetContextPromptOwner(holder);
		}

		protected override void OnServerFixedUpdate()
		{
			base.OnServerFixedUpdate();
			if (networkPowered.Value && TrackCount != 0 && !(base.NetworkManager == null) && !(base.NetworkManager.ServerTime.Time < serverTrackEndsAt))
			{
				StartTrackServer((networkTrackIndex.Value + 1) % TrackCount);
			}
		}

		private void Update()
		{
			TickRoyaleRadio();
			TickPlaybackPrediction();
			if (base.IsSpawned && base.IsServer)
			{
				RadioCarryPlaybackHost.Instance?.TryHandoffToWorld(this);
			}
		}

		internal void AdoptOwnerCarryPlaybackServer(ulong owner)
		{
			RadioCarryPlaybackHost instance = RadioCarryPlaybackHost.Instance;
			if (base.IsServer && instance != null && instance.TryGetCarryPowerServer(owner, out var _))
			{
				instance.HandoffThrownRadioToWorldServer(this);
			}
		}

		private void RequestPlaybackOwner(HandheldItemController holder, bool cycle, bool world)
		{
			if (RoyaleSession.IsActive)
			{
				RoyaleLocalCommand(cycle);
				return;
			}
			bool power = cycle || !PresentedPower;
			int track = ((cycle && TrackCount > 0) ? ((PresentedTrack + 1) % TrackCount) : PresentedTrack);
			uint sequence = ++playbackSequence;
			if (!base.IsServer)
			{
				BeginPlaybackPrediction(sequence, power, track, cycle);
			}
			NetworkObjectReference holder2 = new NetworkObjectReference(holder.NetworkObject);
			if (cycle)
			{
				CycleWorldTrackServerRpc(holder2, world, sequence, power, track);
			}
			else
			{
				ToggleWorldPowerServerRpc(holder2, world, sequence, power, track);
			}
		}

		private void BeginPlaybackPrediction(uint sequence, bool power, int track, bool cycle)
		{
			RadioSwitchCue cue = RadioSwitchFeedback.Resolve(PresentedPower, power, cycle);
			playbackSequence = sequence;
			playbackAnticipated = (playbackAwaitingAck = true);
			playbackRequestAt = Time.unscaledTime;
			anticipatedPower = power;
			anticipatedTrack = ((TrackCount != 0) ? Mathf.Clamp(track, 0, TrackCount - 1) : 0);
			anticipatedSerial = -2 - (int)(sequence % 1000000);
			anticipatedStartedAt = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.timeAsDouble);
			PlaySwitchFeedback(cue);
			ApplyLedState(power);
			ApplyPlayback();
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void ToggleWorldPowerServerRpc(NetworkObjectReference holder, bool world, uint sequence, bool power, int track, RpcParams rpc = default(RpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcParams rpcParams = rpc;
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Everyone
				};
				FastBufferWriter bufferWriter = __beginSendRpc(2085647307u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in holder, default(FastBufferWriter.ForNetworkSerializable));
				bufferWriter.WriteValueSafe(in world, default(FastBufferWriter.ForPrimitives));
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				bufferWriter.WriteValueSafe(in power, default(FastBufferWriter.ForPrimitives));
				BytePacker.WriteValueBitPacked(bufferWriter, track);
				__endSendRpc(ref bufferWriter, 2085647307u, rpc, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ApplyPlaybackCommandServer(holder, world, cycle: false, sequence, power, track, rpc.Receive.SenderClientId);
			}
		}

		[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
		private void CycleWorldTrackServerRpc(NetworkObjectReference holder, bool world, uint sequence, bool power, int track, RpcParams rpc = default(RpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcParams rpcParams = rpc;
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Everyone
				};
				FastBufferWriter bufferWriter = __beginSendRpc(1135613477u, rpcParams, attributeParams, SendTo.Server, RpcDelivery.Reliable);
				bufferWriter.WriteValueSafe(in holder, default(FastBufferWriter.ForNetworkSerializable));
				bufferWriter.WriteValueSafe(in world, default(FastBufferWriter.ForPrimitives));
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				bufferWriter.WriteValueSafe(in power, default(FastBufferWriter.ForPrimitives));
				BytePacker.WriteValueBitPacked(bufferWriter, track);
				__endSendRpc(ref bufferWriter, 1135613477u, rpc, attributeParams, SendTo.Server, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ApplyPlaybackCommandServer(holder, world, cycle: true, sequence, power, track, rpc.Receive.SenderClientId);
			}
		}

		private void ApplyPlaybackCommandServer(NetworkObjectReference reference, bool world, bool cycle, uint sequence, bool power, int track, ulong sender)
		{
			if (!base.IsServer)
			{
				return;
			}
			bool num = reference.TryGet(out var networkObject) && networkObject != null && networkObject.OwnerClientId == sender && networkObject.TryGetComponent<HandheldItemController>(out var component) && ((!world) ? IsHeldBy(sender, base.PickupHand) : (AllowsWorldInteract && component.ValidateWorldItemInteractServer(this, interactRange)));
			double num2 = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.timeAsDouble);
			if (num && (!world || num2 >= (cycle ? nextWorldCycleAt : nextWorldToggleAt)))
			{
				if (cycle)
				{
					nextWorldCycleAt = num2 + 0.2;
				}
				else
				{
					nextWorldToggleAt = num2 + 0.32;
				}
				bool value = networkPowered.Value;
				networkPowered.Value = power;
				if (power)
				{
					StartTrackServer(track);
				}
				else
				{
					serverTrackEndsAt = double.PositiveInfinity;
				}
				if (RadioSwitchFeedback.Resolve(value, power, cycle) == RadioSwitchCue.Channel)
				{
					AnnounceChannelSwitchServer(sender);
				}
			}
			AcknowledgePlaybackOwnerRpc(sequence, networkPowered.Value, networkTrackIndex.Value, networkPlaySerial.Value, networkTrackStartedAt.Value, base.RpcTarget.Single(sender, RpcTargetUse.Temp));
		}

		private void AnnounceChannelSwitchServer(ulong sender)
		{
			if (base.IsClient && sender == base.NetworkManager.LocalClientId)
			{
				PlaySwitchFeedback(RadioSwitchCue.Channel);
			}
			ChannelSwitchFeedbackRpc(base.RpcTarget.Not(sender, RpcTargetUse.Temp));
		}

		[Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
		private void ChannelSwitchFeedbackRpc(RpcParams target = default(RpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Server
				};
				FastBufferWriter bufferWriter = __beginSendRpc(1549435804u, target, attributeParams, SendTo.SpecifiedInParams, RpcDelivery.Reliable);
				__endSendRpc(ref bufferWriter, 1549435804u, target, attributeParams, SendTo.SpecifiedInParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (base.IsClient)
				{
					PlaySwitchFeedback(RadioSwitchCue.Channel);
				}
			}
		}

		[Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
		private void AcknowledgePlaybackOwnerRpc(uint sequence, bool power, int track, int serial, double startedAt, RpcParams target = default(RpcParams))
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute)
			{
				RpcAttribute.RpcAttributeParams attributeParams = new RpcAttribute.RpcAttributeParams
				{
					InvokePermission = RpcInvokePermission.Server
				};
				FastBufferWriter bufferWriter = __beginSendRpc(3486678009u, target, attributeParams, SendTo.SpecifiedInParams, RpcDelivery.Reliable);
				BytePacker.WriteValueBitPacked(bufferWriter, sequence);
				bufferWriter.WriteValueSafe(in power, default(FastBufferWriter.ForPrimitives));
				BytePacker.WriteValueBitPacked(bufferWriter, track);
				BytePacker.WriteValueBitPacked(bufferWriter, serial);
				bufferWriter.WriteValueSafe(in startedAt, default(FastBufferWriter.ForPrimitives));
				__endSendRpc(ref bufferWriter, 3486678009u, target, attributeParams, SendTo.SpecifiedInParams, RpcDelivery.Reliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute)
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				if (!base.IsServer)
				{
					ResolvePlaybackPrediction(sequence, power, track, serial, startedAt);
				}
			}
		}

		private void ResolvePlaybackPrediction(uint sequence, bool power, int track, int serial, double startedAt)
		{
			if (!playbackAnticipated || sequence != playbackSequence)
			{
				return;
			}
			if (anticipatedPower == power && anticipatedTrack == track)
			{
				if (appliedPlaySerial == anticipatedSerial)
				{
					appliedPlaySerial = serial;
				}
				if (pendingPlaySerial == anticipatedSerial)
				{
					pendingPlaySerial = serial;
				}
			}
			anticipatedPower = power;
			anticipatedTrack = track;
			anticipatedSerial = serial;
			anticipatedStartedAt = startedAt;
			playbackAwaitingAck = false;
			ApplyLedState(power);
			ApplyPlayback();
		}

		private void TickPlaybackPrediction()
		{
			if (playbackAnticipated && ((!playbackAwaitingAck && networkPowered.Value == anticipatedPower && networkTrackIndex.Value == anticipatedTrack && networkPlaySerial.Value >= anticipatedSerial) || !(Time.unscaledTime - playbackRequestAt < 5f)))
			{
				playbackAnticipated = (playbackAwaitingAck = false);
				ApplyLedState(networkPowered.Value);
				ApplyPlayback();
			}
		}

		private void StartTrackServer(int trackIndex)
		{
			networkTrackIndex.Value = ((TrackCount != 0) ? Mathf.Clamp(trackIndex, 0, TrackCount - 1) : 0);
			networkTrackStartedAt.Value = ((base.NetworkManager != null) ? base.NetworkManager.ServerTime.Time : Time.timeAsDouble);
			networkPlaySerial.Value++;
			AudioClip audioClip = ((TrackCount > 0) ? tracks[networkTrackIndex.Value] : null);
			serverTrackEndsAt = ((audioClip != null && base.NetworkManager != null) ? (networkTrackStartedAt.Value + (double)audioClip.length) : double.PositiveInfinity);
		}

		internal void AdoptCarryPlaybackServer(bool powered, int trackIndex, double startedAt)
		{
			if (base.IsServer)
			{
				networkTrackIndex.Value = ((TrackCount != 0) ? Mathf.Clamp(trackIndex, 0, TrackCount - 1) : 0);
				networkTrackStartedAt.Value = startedAt;
				networkPlaySerial.Value++;
				networkPowered.Value = powered;
				AudioClip audioClip = ((TrackCount > 0) ? tracks[networkTrackIndex.Value] : null);
				serverTrackEndsAt = ((powered && audioClip != null) ? (startedAt + (double)audioClip.length) : double.PositiveInfinity);
				ApplyPlayback();
			}
		}

		internal void GetCarryPlaybackSnapshot(out AudioClip[] playlist, out AudioSource sourceTemplate, out float volume, out bool powered, out int trackIndex, out double startedAt, out float holdThreshold, out float chargeSeconds)
		{
			playlist = tracks;
			sourceTemplate = speaker;
			volume = speakerVolume;
			powered = networkPowered.Value;
			trackIndex = networkTrackIndex.Value;
			startedAt = networkTrackStartedAt.Value;
			holdThreshold = Mathf.Max(0.1f, throwHoldThreshold);
			chargeSeconds = Mathf.Max(0.1f, fullThrowChargeSeconds);
		}

		internal bool TryLaunchFromHotbarServer(HandheldItemController previousHolder, Vector3 requestedDirection, float charge01)
		{
			if (!base.IsServer || previousHolder == null || base.Body == null || requestedDirection.sqrMagnitude < 0.01f)
			{
				return false;
			}
			float num = Mathf.Clamp01(charge01);
			float t = num * num * (3f - 2f * num);
			float num2 = Mathf.Lerp(minimumThrowImpulse, maximumThrowImpulse, t);
			Vector3 normalized = (requestedDirection.normalized + Vector3.up * upwardAimBias).normalized;
			Collider[] componentsInChildren = previousHolder.GetComponentsInChildren<Collider>(includeInactive: true);
			Collider[] componentsInChildren2 = GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider collider in componentsInChildren2)
			{
				if (collider == null)
				{
					continue;
				}
				foreach (Collider collider2 in componentsInChildren)
				{
					if (collider2 != null)
					{
						Physics.IgnoreCollision(collider, collider2, ignore: true);
					}
				}
			}
			base.Body.isKinematic = false;
			base.Body.useGravity = true;
			base.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
			base.Body.linearVelocity = Vector3.zero;
			base.Body.angularVelocity = Vector3.zero;
			RadioCarryPlaybackHost.Instance?.HandoffThrownRadioToWorldServer(this);
			base.Body.linearVelocity = normalized * num2;
			Vector3 vector = Vector3.Cross(Vector3.up, normalized);
			if (vector.sqrMagnitude < 0.01f)
			{
				vector = Vector3.right;
			}
			base.Body.angularVelocity = vector.normalized * throwSpinImpulse;
			StartCoroutine(RestoreThrowerCollisionsAfterDelay(componentsInChildren2, componentsInChildren));
			ThrownFeedbackClientRpc(base.transform.position, num);
			return true;
		}

		private IEnumerator RestoreThrowerCollisionsAfterDelay(Collider[] radioColliders, Collider[] holderColliders)
		{
			yield return new WaitForSecondsRealtime(Mathf.Max(0f, throwerCollisionGraceSeconds));
			foreach (Collider collider in radioColliders)
			{
				if (collider == null)
				{
					continue;
				}
				foreach (Collider collider2 in holderColliders)
				{
					if (collider2 != null)
					{
						Physics.IgnoreCollision(collider, collider2, ignore: false);
					}
				}
			}
		}

		[ClientRpc(Delivery = RpcDelivery.Unreliable)]
		private void ThrownFeedbackClientRpc(Vector3 worldPosition, float charge01)
		{
			NetworkManager networkManager = base.NetworkManager;
			if ((object)networkManager == null || !networkManager.IsListening)
			{
				Debug.LogError("Rpc methods can only be invoked after starting the NetworkManager!");
				return;
			}
			if (__rpc_exec_stage != __RpcExecStage.Execute && (networkManager.IsServer || networkManager.IsHost))
			{
				ClientRpcParams clientRpcParams = default;
				FastBufferWriter bufferWriter = __beginSendClientRpc(3014878074u, clientRpcParams, RpcDelivery.Unreliable);
				bufferWriter.WriteValueSafe(in worldPosition);
				bufferWriter.WriteValueSafe(in charge01, default(FastBufferWriter.ForPrimitives));
				__endSendClientRpc(ref bufferWriter, 3014878074u, clientRpcParams, RpcDelivery.Unreliable);
			}
			if (__rpc_exec_stage == __RpcExecStage.Execute && (networkManager.IsClient || networkManager.IsHost))
			{
				__rpc_exec_stage = __RpcExecStage.Send;
				ChargedThrowAudioPresentation.PlayReleaseWhoosh(base.transform, Mathf.Lerp(0.98f, 1.04f, charge01), Mathf.Lerp(0.4f, 0.72f, charge01));
				GameplayVfxRouter.Play(GameplayVfxEvent.ThrowChargePulse, worldPosition, base.transform.forward, Mathf.Lerp(0.32f, 0.74f, charge01));
			}
		}

		private void HandlePlaybackStateChanged(bool previous, bool current)
		{
			if (!playbackAnticipated)
			{
				if (presentationInitialized && previous != current)
				{
					PlaySwitchFeedback(RadioSwitchFeedback.Resolve(previous, current, channelCommand: false));
				}
				ApplyLedState(current);
				ApplyPlayback();
			}
		}

		private void PlaySwitchFeedback(RadioSwitchCue cue)
		{
			if (cue != RadioSwitchCue.None)
			{
				knobPress01 = 1f;
				RadioSwitchFeedback.Play(cue, base.transform);
			}
		}

		private void HandlePlaybackStateChanged(int _, int __)
		{
			ApplyPlayback();
		}

		private void ApplyPlayback()
		{
			if (speaker == null)
			{
				return;
			}
			if (!PresentedPower || TrackCount == 0)
			{
				pendingTrack = null;
				pendingPlaySerial = -1;
				appliedPlaySerial = PresentedSerial;
				targetSpeakerVolume = 0f;
				return;
			}
			if (appliedPlaySerial == PresentedSerial && speaker.isPlaying)
			{
				targetSpeakerVolume = PlaybackVolume;
				return;
			}
			pendingTrack = tracks[Mathf.Clamp(PresentedTrack, 0, TrackCount - 1)];
			pendingPlaySerial = PresentedSerial;
			targetSpeakerVolume = 0f;
			if (!speaker.isPlaying || speaker.volume <= 0.001f)
			{
				StartPendingTrack();
			}
		}

		private IEnumerator PresentationRoutine()
		{
			while (true)
			{
				if (speaker != null)
				{
					if (pendingTrack == null && PresentedPower && speaker.isPlaying)
					{
						targetSpeakerVolume = PlaybackVolume;
					}
					float num = Mathf.Max(0.01f, speakerVolume) / Mathf.Max(0.1f, playbackFadeSeconds);
					speaker.volume = Mathf.MoveTowards(speaker.volume, targetSpeakerVolume, num * Time.unscaledDeltaTime);
					if (pendingTrack != null && speaker.volume <= 0.001f)
					{
						StartPendingTrack();
					}
					else if (!PresentedPower && pendingTrack == null && speaker.volume <= 0.001f && speaker.isPlaying)
					{
						speaker.Stop();
					}
				}
				if (powerKnob != null)
				{
					float num2 = 1f - Mathf.Pow(1f - Mathf.Clamp01(knobPress01), 2f);
					powerKnob.localPosition = knobRestLocalPosition + Vector3.down * (knobDepression * num2);
					knobPress01 = Mathf.MoveTowards(knobPress01, 0f, Time.unscaledDeltaTime / 0.16f);
				}
				yield return null;
			}
		}

		private void StartPendingTrack()
		{
			if (!(speaker == null) && !(pendingTrack == null) && PresentedPower)
			{
				speaker.Stop();
				speaker.clip = global::RecoveryAudio.Resolve(pendingTrack);
				speaker.loop = false;
				speaker.volume = 0f;
				appliedPlaySerial = pendingPlaySerial;
				pendingTrack = null;
				pendingPlaySerial = -1;
				speaker.Play();
				SeekSpeakerToNetworkPlayhead(speaker, PresentedStartedAt);
				targetSpeakerVolume = PlaybackVolume;
			}
		}

		private static void SeekSpeakerToNetworkPlayhead(AudioSource source, double startedAt)
		{
			if (!(source == null) && !(source.clip == null) && !(startedAt <= 0.0))
			{
				NetworkManager singleton = NetworkManager.Singleton;
				float num = Mathf.Clamp((float)(((singleton != null && singleton.IsListening) ? singleton.ServerTime.Time : Time.timeAsDouble) - startedAt), 0f, Mathf.Max(0f, source.clip.length - 0.02f));
				if (num > 0f)
				{
					source.time = num;
				}
			}
		}

		private void ResolveFeedbackReferences()
		{
			if ((object)powerKnob == null)
			{
				powerKnob = FindNamedDescendant(base.transform, "Power Knob", "PowerKnob", "Knob", "Switch");
			}
			if (powerLed == null)
			{
				Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					string text = componentsInChildren[i].name;
					if (text.IndexOf("Lamp", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("LED", StringComparison.OrdinalIgnoreCase) >= 0)
					{
						powerLed = componentsInChildren[i];
						break;
					}
				}
			}
			if ((object)powerKnob == null)
			{
				powerKnob = ((powerLed != null) ? powerLed.transform : null);
			}
			if (powerKnob != null)
			{
				knobRestLocalPosition = powerKnob.localPosition;
			}
			ApplyLedState(powered: false);
		}

		private void ConfigureWorldSpeaker()
		{
			if ((object)speaker == null)
			{
				speaker = GetComponent<AudioSource>();
			}
			if (!(speaker == null))
			{
				speaker.playOnAwake = false;
				speaker.loop = false;
				speaker.spatialBlend = 1f;
				speaker.spatialize = false;
				speaker.spatializePostEffects = false;
				speaker.dopplerLevel = 0f;
				speaker.panStereo = 0f;
				speaker.spread = 180f;
				speaker.reverbZoneMix = 0f;
				speaker.rolloffMode = AudioRolloffMode.Logarithmic;
			}
		}

		private void ApplyLedState(bool powered)
		{
			if (!(powerLed == null))
			{
				if (ledProperties == null)
				{
					ledProperties = new MaterialPropertyBlock();
				}
				powerLed.GetPropertyBlock(ledProperties);
				Color value = (powered ? poweredLedColor : unpoweredLedColor);
				ledProperties.SetColor("_BaseColor", value);
				ledProperties.SetColor("_Color", value);
				ledProperties.SetColor("_EmissionColor", powered ? (poweredLedColor * 1.6f) : Color.black);
				powerLed.SetPropertyBlock(ledProperties);
			}
		}

		private static Transform FindNamedDescendant(Transform root, params string[] names)
		{
			if (root == null)
			{
				return null;
			}
			Transform[] componentsInChildren = root.GetComponentsInChildren<Transform>(includeInactive: true);
			for (int i = 0; i < names.Length; i++)
			{
				for (int j = 0; j < componentsInChildren.Length; j++)
				{
					if (string.Equals(componentsInChildren[j].name, names[i], StringComparison.OrdinalIgnoreCase))
					{
						return componentsInChildren[j];
					}
				}
			}
			return null;
		}

		private string CurrentTrackName()
		{
			if (TrackCount == 0)
			{
				return GameLocalization.Text("No tapes loaded");
			}
			AudioClip audioClip = tracks[Mathf.Clamp(PresentedTrack, 0, TrackCount - 1)];
			string value = ((audioClip != null) ? audioClip.name.Replace('_', ' ') : GameLocalization.Text("Unknown"));
			return GameLocalization.Format("Track {0}/{1}: {2}", PresentedTrack + 1, TrackCount, GameLocalization.PlayerText(value));
		}

		protected override void __initializeVariables()
		{
			if (networkPowered == null)
			{
				throw new Exception("RadioItem.networkPowered cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkPowered.Initialize(this);
			__nameNetworkVariable(networkPowered, "networkPowered");
			NetworkVariableFields.Add(networkPowered);
			if (networkTrackIndex == null)
			{
				throw new Exception("RadioItem.networkTrackIndex cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkTrackIndex.Initialize(this);
			__nameNetworkVariable(networkTrackIndex, "networkTrackIndex");
			NetworkVariableFields.Add(networkTrackIndex);
			if (networkTrackStartedAt == null)
			{
				throw new Exception("RadioItem.networkTrackStartedAt cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkTrackStartedAt.Initialize(this);
			__nameNetworkVariable(networkTrackStartedAt, "networkTrackStartedAt");
			NetworkVariableFields.Add(networkTrackStartedAt);
			if (networkPlaySerial == null)
			{
				throw new Exception("RadioItem.networkPlaySerial cannot be null. All NetworkVariableBase instances must be initialized.");
			}
			networkPlaySerial.Initialize(this);
			__nameNetworkVariable(networkPlaySerial, "networkPlaySerial");
			NetworkVariableFields.Add(networkPlaySerial);
			base.__initializeVariables();
		}

		protected override void __initializeRpcs()
		{
			__registerRpc(3343269146u, __rpc_handler_3343269146, "PrepareInventoryPickupTransitionClientRpc", RpcInvokePermission.Server);
			__registerRpc(2085647307u, __rpc_handler_2085647307, "ToggleWorldPowerServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(1135613477u, __rpc_handler_1135613477, "CycleWorldTrackServerRpc", RpcInvokePermission.Everyone);
			__registerRpc(1549435804u, __rpc_handler_1549435804, "ChannelSwitchFeedbackRpc", RpcInvokePermission.Server);
			__registerRpc(3486678009u, __rpc_handler_3486678009, "AcknowledgePlaybackOwnerRpc", RpcInvokePermission.Server);
			__registerRpc(3014878074u, __rpc_handler_3014878074, "ThrownFeedbackClientRpc", RpcInvokePermission.Server);
			base.__initializeRpcs();
		}

		private static void __rpc_handler_3343269146(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				((RadioItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((RadioItem)target).PrepareInventoryPickupTransitionClientRpc();
				((RadioItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_2085647307(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
				ByteUnpacker.ReadValueBitPacked(reader, out uint value3);
				reader.ReadValueSafe(out bool value4, default(FastBufferWriter.ForPrimitives));
				ByteUnpacker.ReadValueBitPacked(reader, out int value5);
				RpcParams ext = rpcParams.Ext;
				((RadioItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((RadioItem)target).ToggleWorldPowerServerRpc(value, value2, value3, value4, value5, ext);
				((RadioItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1135613477(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out NetworkObjectReference value, default(FastBufferWriter.ForNetworkSerializable));
				reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
				ByteUnpacker.ReadValueBitPacked(reader, out uint value3);
				reader.ReadValueSafe(out bool value4, default(FastBufferWriter.ForPrimitives));
				ByteUnpacker.ReadValueBitPacked(reader, out int value5);
				RpcParams ext = rpcParams.Ext;
				((RadioItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((RadioItem)target).CycleWorldTrackServerRpc(value, value2, value3, value4, value5, ext);
				((RadioItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_1549435804(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				RpcParams ext = rpcParams.Ext;
				((RadioItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((RadioItem)target).ChannelSwitchFeedbackRpc(ext);
				((RadioItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3486678009(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				ByteUnpacker.ReadValueBitPacked(reader, out uint value);
				reader.ReadValueSafe(out bool value2, default(FastBufferWriter.ForPrimitives));
				ByteUnpacker.ReadValueBitPacked(reader, out int value3);
				ByteUnpacker.ReadValueBitPacked(reader, out int value4);
				reader.ReadValueSafe(out double value5, default(FastBufferWriter.ForPrimitives));
				RpcParams ext = rpcParams.Ext;
				((RadioItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((RadioItem)target).AcknowledgePlaybackOwnerRpc(value, value2, value3, value4, value5, ext);
				((RadioItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		private static void __rpc_handler_3014878074(NetworkBehaviour target, FastBufferReader reader, __RpcParams rpcParams)
		{
			NetworkManager networkManager = target.NetworkManager;
			if ((object)networkManager != null && networkManager.IsListening)
			{
				reader.ReadValueSafe(out Vector3 value);
				reader.ReadValueSafe(out float value2, default(FastBufferWriter.ForPrimitives));
				((RadioItem)target).__rpc_exec_stage = __RpcExecStage.Execute;
				((RadioItem)target).ThrownFeedbackClientRpc(value, value2);
				((RadioItem)target).__rpc_exec_stage = __RpcExecStage.Send;
			}
		}

		protected override string __getTypeName()
		{
			return "RadioItem";
		}
	}
}
