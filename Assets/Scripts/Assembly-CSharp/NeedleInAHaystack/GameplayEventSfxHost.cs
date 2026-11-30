using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeedleInAHaystack
{
	[DisallowMultipleComponent]
	internal sealed class GameplayEventSfxHost : MonoBehaviour
	{
		private readonly struct LoopKey : IEquatable<LoopKey>
		{
			private readonly GameplaySfxEvent eventType;

			private readonly int anchorId;

			public LoopKey(GameplaySfxEvent eventType, int anchorId)
			{
				this.eventType = eventType;
				this.anchorId = anchorId;
			}

			public bool Equals(LoopKey other)
			{
				if (eventType == other.eventType)
				{
					return anchorId == other.anchorId;
				}
				return false;
			}

			public override bool Equals(object obj)
			{
				if (obj is LoopKey other)
				{
					return Equals(other);
				}
				return false;
			}

			public override int GetHashCode()
			{
				return ((int)eventType * 397) ^ anchorId;
			}
		}

		private sealed class LoopVoice
		{
			public readonly AudioSource Source;

			public GameplaySfxEvent EventType;

			public Transform Anchor;

			public float TargetVolume;

			public float ClipVolumeScale = 1f;

			public bool KeepWarm;

			public bool HasStarted;

			public LoopVoice(AudioSource source, Transform anchor, GameplaySfxEvent eventType)
			{
				Source = source;
				Anchor = anchor;
				EventType = eventType;
			}
		}

		private sealed class AttachedOneShotVoice
		{
			public readonly AudioSource Source;

			public Transform Owner;

			public float EndAt;

			public AttachedOneShotVoice(AudioSource source)
			{
				Source = source;
			}
		}

		private sealed class ConveyorLoopCandidate
		{
			public Transform Anchor;

			public float Intensity;

			public ConveyorLoopCandidate(Transform anchor)
			{
				Anchor = anchor;
			}
		}

		private const float StormAmbienceFadeInSeconds = 2.4f;

		private const float StormAmbienceFadeOutSeconds = 3.2f;

		private const int InitialSpatialEmitterCount = 8;

		private const int MaximumSpatialEmitterCount = 16;

		private const int MaximumAttachedSpatialEmitterCount = 16;

		private const float GrinderHoldSeconds = 4f;

		private const float GrinderFadeInSeconds = 0.32f;

		private const float GrinderFadeOutSeconds = 0.58f;

		private const float GrinderAuthoredVolume = 0.58f;

		private const float CashPaidOutCooldownSeconds = 0.5f;

		private const int MaximumConveyorAmbientVoices = 1;

		private const float ConveyorAmbientRefreshSeconds = 0.25f;

		private const float ConveyorAmbientAudibleDistance = 18f;

		internal const float ShortRangeCueDistance = 14f;

		private const float ConveyorAmbientFadeSeconds = 0.9f;

		private const float ConveyorAmbientClusterDistance = 7.5f;

		private const float ListenerRefreshSeconds = 1f;

		private const float VacuumFadeInSeconds = 0.12f;

		private const float VacuumFadeOutSeconds = 0.16f;

		private const float ExplosiveFuseFadeInSeconds = 0.14f;

		private const float ExplosiveFuseFadeOutSeconds = 0.1f;

		private const float ExponentialFadeSettlingFactor = 4.60517f;

		private readonly List<AudioSource> spatialSources = new List<AudioSource>(8);

		private readonly List<AttachedOneShotVoice> attachedSpatialVoices = new List<AttachedOneShotVoice>(16);

		private readonly AudioShuffleBag[] worldBags = CreateWorldBags();

		private readonly Dictionary<LoopKey, LoopVoice> loopVoices = new Dictionary<LoopKey, LoopVoice>();

		private readonly List<LoopKey> loopsToRemove = new List<LoopKey>();

		private readonly Stack<LoopVoice> freeLoopVoices = new Stack<LoopVoice>();

		private readonly Dictionary<int, ConveyorLoopCandidate> conveyorCandidates = new Dictionary<int, ConveyorLoopCandidate>(32);

		private readonly List<int> conveyorCandidatesToRemove = new List<int>(8);

		private readonly LoopVoice[] conveyorVoices = new LoopVoice[1];

		private readonly Transform[] selectedConveyorAnchors = new Transform[1];

		private readonly float[] selectedConveyorIntensities = new float[1];

		private readonly int[] selectedConveyorGroupCounts = new int[1];

		private readonly Vector3[] selectedConveyorPositions = new Vector3[1];

		private readonly AudioShuffleBag hoverBag = new AudioShuffleBag(1905257105u);

		private readonly AudioShuffleBag pressedBag = new AudioShuffleBag(1272918055u);

		private readonly AudioShuffleBag dragBag = new AudioShuffleBag(3245301059u);

		private readonly AudioShuffleBag deniedBag = new AudioShuffleBag(2440845869u);

		private GameplaySfxLibrary library;

		private AudioSource uiSource;

		private AudioSource grinderSource;

		private AudioSource cashSource;

		private float grinderStopAt;

		private float grinderFullVolume;

		private float nextCashPaidOutAt;

		private float lastHarvestCueAt = float.NegativeInfinity;

		private float nextConveyorAmbientRefreshAt;

		private float nextListenerRefreshAt;

		private AudioListener cachedListener;

		public void Configure(GameplaySfxLibrary configuredLibrary)
		{
			if (configuredLibrary != null)
			{
				library = configuredLibrary;
			}
			EnsureSources();
			ApplyMixerRouting();
		}

		private float nextBlastSound;
        public void PlayWorld(GameplaySfxEvent eventType, Vector3 worldPosition, float pitchScale, float volumeScale)
		{
			if (library == null || !GameplaySfxLibrary.IsValidEvent(eventType) || GameplaySfxLibrary.IsSustainedEvent(eventType))
			{
				return;
			}
			if (eventType == GameplaySfxEvent.CashPaidOut)
			{
				if (Time.unscaledTime < nextCashPaidOutAt)
				{
					return;
				}
				nextCashPaidOutAt = Time.unscaledTime + 0.5f;
			}
			AudioClip[] eventBank = library.GetEventBank(eventType);
			AudioClip audioClip = worldBags[(uint)eventType].Next(eventBank);
			if (!(audioClip == null))
			{
				int variant = Array.IndexOf(eventBank, audioClip);
				float eventVolumeScale = OneShotMixScale(eventType, variant);
				if (eventVolumeScale <= 0f) return;
				bool flag = eventType == GameplaySfxEvent.Explosion;
                if(flag){
                    float now=Time.unscaledTime;
                    if(now<nextBlastSound)return;
                    nextBlastSound=now+.10f;
                }
				AudioSource audioSource;
				switch (eventType)
				{
				case GameplaySfxEvent.HayGrinder:
					PlayGrinder(audioClip, worldPosition, eventVolumeScale);
					return;
				case GameplaySfxEvent.CashPaidOut:
					EnsureSources();
					cashSource.Stop();
					audioSource = cashSource;
					break;
				default:
					audioSource = AcquireSpatialSource();
					break;
				}
				audioSource.transform.position = worldPosition;
				GameplaySfxPlayback.ConfigureSpatialSource(audioSource, flag ? 12f : 1.2f, flag ? 180f : 28f);
				if (flag)
				{
					audioSource.rolloffMode = AudioRolloffMode.Linear;
				}
				audioSource.loop = false;
				audioSource.clip = global::RecoveryAudio.Resolve(null);
				audioSource.pitch = Mathf.Clamp(pitchScale, 0.5f, 1.8f);
				GameplaySfxPlayback.PlayOneShot(audioSource, audioClip, eventType switch
				{
					GameplaySfxEvent.ClawCoinInsert => 0.8f, 
					GameplaySfxEvent.ClawButtonPress => 0.7f, 
					GameplaySfxEvent.ClawJoystickMove => 0.55f, 
					GameplaySfxEvent.DuckImpact => 0.72f, 
					GameplaySfxEvent.DuckHandling => 0.6f, 
					GameplaySfxEvent.HayPickup => 0.58f, 
					GameplaySfxEvent.ToolHayScoop => 0.58f, 
					GameplaySfxEvent.HayBalePickup => 0.44f, 
					GameplaySfxEvent.ConstructiblePlace => 0.82f, 
					GameplaySfxEvent.CashPaidOut => 0.84f, 
					GameplaySfxEvent.RadioSwitch => 0.52f, 
					GameplaySfxEvent.WheelbarrowCreak => 0.34f, 
					GameplaySfxEvent.WheelbarrowCreakLoaded => 0.44f, 
					GameplaySfxEvent.WheelbarrowCargoSettle => 0.38f, 
					GameplaySfxEvent.WheelbarrowTipRelease => 0.92f, 
					GameplaySfxEvent.VanLeverClunk => 0.82f, 
					GameplaySfxEvent.BodyImpact => 1f, 
					GameplaySfxEvent.FallDamage => 1f, 
					GameplaySfxEvent.Explosion => .65f, 
					GameplaySfxEvent.ExplosiveLight => 1f, 
					GameplaySfxEvent.PigDeath => 1f, 
					GameplaySfxEvent.SnakeAlert => 1f, 
					GameplaySfxEvent.SnakeAttack => 1f, 
					GameplaySfxEvent.SnakeDamage => 1f, 
					_ => 0.75f, 
				} * eventVolumeScale * Mathf.Clamp(volumeScale, 0f, 1.5f));
			}
		}

		public void PlayAttached(GameplaySfxEvent eventType, Transform owner, float pitchScale, float volumeScale, bool carriesFar = false)
		{
			if (library == null || owner == null || !GameplaySfxLibrary.IsValidEvent(eventType) || GameplaySfxLibrary.IsSustainedEvent(eventType))
			{
				return;
			}
			if (eventType == GameplaySfxEvent.HayGrinder || eventType == GameplaySfxEvent.CashPaidOut)
			{
				PlayWorld(eventType, owner.position, pitchScale, volumeScale);
				return;
			}
			AudioClip[] eventBank = library.GetEventBank(eventType);
			AudioClip audioClip = worldBags[(uint)eventType].Next(eventBank);
			if (!(audioClip == null))
			{
				int variant = Array.IndexOf(eventBank, audioClip);
				float eventVolumeScale = OneShotMixScale(eventType, variant);
				if (eventVolumeScale <= 0f) return;
				AttachedOneShotVoice attachedOneShotVoice = AcquireAttachedSpatialVoice();
				AudioSource source = attachedOneShotVoice.Source;
				attachedOneShotVoice.Owner = owner;
				source.transform.position = owner.position;
				bool flag = eventType == GameplaySfxEvent.BucketDeposit || eventType == GameplaySfxEvent.BucketEmpty;
				source.rolloffMode = (flag ? AudioRolloffMode.Linear : AudioRolloffMode.Logarithmic);
				source.minDistance = (flag ? 1f : 1.2f);
				source.maxDistance = (flag ? 14f : 28f);
				if (carriesFar)
				{
					source.rolloffMode = AudioRolloffMode.Linear;
					source.minDistance = 12f;
					source.maxDistance = 180f;
				}
				source.loop = false;
				source.clip = global::RecoveryAudio.Resolve(null);
				source.pitch = Mathf.Clamp(pitchScale, 0.5f, 1.8f);
				attachedOneShotVoice.EndAt = Time.unscaledTime + Mathf.Max(0.05f, audioClip.length / Mathf.Abs(source.pitch));
				GameplaySfxPlayback.PlayOneShot(source, audioClip, ResolveWorldOneShotVolume(eventType) * eventVolumeScale * Mathf.Clamp(volumeScale, 0f, 1.5f));
			}
		}

		public void InterruptWorld(GameplaySfxEvent eventType)
		{
			if (eventType == GameplaySfxEvent.CashPaidOut && !(cashSource == null))
			{
				cashSource.Stop();
				cashSource.clip = global::RecoveryAudio.Resolve(null);
			}
		}

		public void SetWorldLoop(GameplaySfxEvent eventType, Transform anchor, bool playing, float intensity)
		{
			if (library == null || anchor == null || !GameplaySfxLibrary.IsSustainedEvent(eventType))
			{
				return;
			}
			if (eventType == GameplaySfxEvent.ConveyorAmbience)
			{
				SetConveyorCandidate(anchor, playing, intensity);
				return;
			}
			LoopKey key = new LoopKey(eventType, (!ShouldKeepLoopVoiceWarm(eventType)) ? anchor.GetInstanceID() : 0);
			if (!loopVoices.TryGetValue(key, out var value))
			{
				if (!playing)
				{
					return;
				}
				AudioClip[] eventBank = library.GetEventBank(eventType);
				AudioClip audioClip = worldBags[(uint)eventType].Next(eventBank);
				if (audioClip == null)
				{
					return;
				}
				value = CreateLoopVoice(eventType, anchor, audioClip, library.GetEventVolumeScale(eventType, Array.IndexOf(eventBank, audioClip)));
				loopVoices.Add(key, value);
			}
			value.Anchor = anchor;
			value.TargetVolume = (playing ? (Mathf.Clamp01(intensity) * GetAuthoredVolume(eventType) * value.ClipVolumeScale) : 0f);
			if (playing && !value.HasStarted)
			{
				value.Source.Play();
				value.HasStarted = true;
			}
		}

		public void TransitionSnapshot(AudioPresentationSnapshot state, float transitionSeconds)
		{
			if (!(library == null))
			{
				library.GetSnapshot(state)?.TransitionTo(Mathf.Max(0f, transitionSeconds));
			}
		}

		public void PlayUi(GameplayEventSfx.UiSound sound)
		{
			if (!(library == null))
			{
				EnsureSources();
				AudioClip clip = sound switch
				{
					GameplayEventSfx.UiSound.Hover => hoverBag.Next(library.GetUiHoverBank()), 
					GameplayEventSfx.UiSound.Pressed => pressedBag.Next(library.GetUiPressedBank()), 
					GameplayEventSfx.UiSound.DragTick => dragBag.Next(library.GetUiDragBarTickBank()), 
					GameplayEventSfx.UiSound.Denied => deniedBag.Next(library.GetEventBank(GameplaySfxEvent.PurchaseDenied)), 
					_ => null, 
				};
				GameplaySfxPlayback.PlayOneShot(uiSource, clip, sound switch
				{
					GameplayEventSfx.UiSound.Hover => 0.232f, 
					GameplayEventSfx.UiSound.Pressed => 0.232f, 
					GameplayEventSfx.UiSound.DragTick => 0.136f, 
					GameplayEventSfx.UiSound.Denied => 0.095f, 
					_ => 0f, 
				});
			}
		}

		public void PlayLocalEvent(GameplaySfxEvent eventType, float pitchScale, float volumeScale)
		{
			if (!(library == null) && GameplaySfxLibrary.IsUiEvent(eventType))
			{
				EnsureSources();
				AudioClip[] eventBank = library.GetEventBank(eventType);
				AudioClip audioClip = worldBags[(uint)eventType].Next(eventBank);
				if (!(audioClip == null))
				{
					int variant = Array.IndexOf(eventBank, audioClip);
					uiSource.pitch = Mathf.Clamp(pitchScale, 0.5f, 1.8f);
					GameplaySfxPlayback.PlayOneShot(uiSource, audioClip, 0.22f * library.GetEventVolumeScale(eventType, variant) * Mathf.Clamp(volumeScale, 0f, 1.5f));
				}
			}
		}

		private void Update()
		{
			if (grinderSource != null && grinderSource.isPlaying)
			{
				bool num = Time.unscaledTime < grinderStopAt;
				float target = (num ? grinderFullVolume : 0f);
				float b = (num ? 0.32f : 0.58f);
				float num2 = Mathf.Max(0.001f, grinderFullVolume) / Mathf.Max(0.01f, b);
				grinderSource.volume = Mathf.MoveTowards(grinderSource.volume, target, num2 * Time.unscaledDeltaTime);
				if (!num && grinderSource.volume <= 0.001f)
				{
					grinderSource.Stop();
					grinderSource.clip = global::RecoveryAudio.Resolve(null);
					grinderSource.volume = 0f;
				}
			}
			UpdateWorldLoops();
			UpdateConveyorAmbientVoices();
		}

		private void LateUpdate()
		{
			UpdateAttachedOneShots();
		}

		private void PlayGrinder(AudioClip clip, Vector3 worldPosition, float authoredScale)
		{
			EnsureSources();
			grinderSource.transform.position = worldPosition;
			grinderStopAt = Mathf.Max(grinderStopAt, Time.unscaledTime + 4f);
			float volume = grinderSource.volume;
			GameplaySfxPlayback.ApplyLoopVolume(grinderSource, 0.58f * authoredScale);
			grinderFullVolume = grinderSource.volume;
			grinderSource.volume = volume;
			if (!grinderSource.isPlaying)
			{
				grinderSource.clip = global::RecoveryAudio.Resolve(clip);
				grinderSource.volume = 0f;
				grinderSource.Play();
			}
		}

		private void EnsureSources()
		{
			if (uiSource == null)
			{
				uiSource = base.gameObject.AddComponent<AudioSource>();
				uiSource.playOnAwake = false;
				uiSource.spatialBlend = 0f;
				uiSource.dopplerLevel = 0f;
				uiSource.ignoreListenerPause = true;
			}
			if (grinderSource == null)
			{
				GameObject gameObject = new GameObject("Hay Grinder Audio");
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				grinderSource = gameObject.AddComponent<AudioSource>();
				GameplaySfxPlayback.ConfigureSpatialLoopSource(grinderSource, 1.5f, 32f);
				GameplaySfxPlayback.ApplyLoopVolume(grinderSource, 0.58f);
				grinderFullVolume = grinderSource.volume;
				grinderSource.volume = 0f;
			}
			if (cashSource == null)
			{
				GameObject gameObject2 = new GameObject("Cash Payout Audio");
				gameObject2.transform.SetParent(base.transform, worldPositionStays: false);
				cashSource = gameObject2.AddComponent<AudioSource>();
				GameplaySfxPlayback.ConfigureSpatialSource(cashSource, 1.2f, 28f);
			}
			while (spatialSources.Count < 8)
			{
				spatialSources.Add(CreateSpatialSource(spatialSources.Count));
			}
		}

		private void ApplyMixerRouting()
		{
			if (library == null)
			{
				return;
			}
			if (uiSource != null)
			{
				uiSource.outputAudioMixerGroup = library.UiOutput;
			}
			if (grinderSource != null)
			{
				grinderSource.outputAudioMixerGroup = library.WorldOutput;
			}
			if (cashSource != null)
			{
				cashSource.outputAudioMixerGroup = library.WorldOutput;
			}
			for (int i = 0; i < spatialSources.Count; i++)
			{
				spatialSources[i].outputAudioMixerGroup = library.WorldOutput;
			}
			for (int j = 0; j < attachedSpatialVoices.Count; j++)
			{
				attachedSpatialVoices[j].Source.outputAudioMixerGroup = library.WorldOutput;
			}
			foreach (KeyValuePair<LoopKey, LoopVoice> loopVoice in loopVoices)
			{
				loopVoice.Value.Source.outputAudioMixerGroup = library.AmbienceOutput;
			}
			for (int k = 0; k < conveyorVoices.Length; k++)
			{
				if (conveyorVoices[k] != null)
				{
					conveyorVoices[k].Source.outputAudioMixerGroup = library.AmbienceOutput;
				}
			}
		}

		private void SetConveyorCandidate(Transform anchor, bool playing, float intensity)
		{
			int instanceID = anchor.GetInstanceID();
			if (!playing)
			{
				conveyorCandidates.Remove(instanceID);
				nextConveyorAmbientRefreshAt = 0f;
				return;
			}
			if (!conveyorCandidates.TryGetValue(instanceID, out var value))
			{
				value = new ConveyorLoopCandidate(anchor);
				conveyorCandidates.Add(instanceID, value);
			}
			value.Anchor = anchor;
			value.Intensity = Mathf.Clamp01(intensity);
			nextConveyorAmbientRefreshAt = Mathf.Min(nextConveyorAmbientRefreshAt, Time.unscaledTime);
		}

		private AudioSource AcquireSpatialSource()
		{
			EnsureSources();
			for (int i = 0; i < spatialSources.Count; i++)
			{
				if (!spatialSources[i].isPlaying)
				{
					return spatialSources[i];
				}
			}
			if (spatialSources.Count < 16)
			{
				AudioSource audioSource = CreateSpatialSource(spatialSources.Count);
				spatialSources.Add(audioSource);
				return audioSource;
			}
			return spatialSources[0];
		}

		private AudioSource CreateSpatialSource(int index)
		{
			GameObject obj = new GameObject($"World Event Emitter {index + 1:00}");
			obj.transform.SetParent(base.transform, worldPositionStays: false);
			AudioSource audioSource = obj.AddComponent<AudioSource>();
			GameplaySfxPlayback.ConfigureSpatialSource(audioSource, 1.2f, 28f);
			if (library != null)
			{
				audioSource.outputAudioMixerGroup = library.WorldOutput;
			}
			return audioSource;
		}

		private AttachedOneShotVoice AcquireAttachedSpatialVoice()
		{
			for (int i = 0; i < attachedSpatialVoices.Count; i++)
			{
				AttachedOneShotVoice attachedOneShotVoice = attachedSpatialVoices[i];
				if (!(Time.unscaledTime < attachedOneShotVoice.EndAt) && !attachedOneShotVoice.Source.isPlaying)
				{
					attachedOneShotVoice.Source.gameObject.SetActive(value: true);
					return attachedOneShotVoice;
				}
			}
			if (attachedSpatialVoices.Count < 16)
			{
				int count = attachedSpatialVoices.Count;
				GameObject obj = new GameObject($"Attached World Event Emitter {count + 1:00}");
				obj.transform.SetParent(base.transform, worldPositionStays: false);
				AudioSource audioSource = obj.AddComponent<AudioSource>();
				GameplaySfxPlayback.ConfigureSpatialSource(audioSource, 1.2f, 28f);
				if (library != null)
				{
					audioSource.outputAudioMixerGroup = library.WorldOutput;
				}
				AttachedOneShotVoice attachedOneShotVoice2 = new AttachedOneShotVoice(audioSource);
				attachedSpatialVoices.Add(attachedOneShotVoice2);
				return attachedOneShotVoice2;
			}
			AttachedOneShotVoice attachedOneShotVoice3 = attachedSpatialVoices[0];
			attachedOneShotVoice3.Source.Stop();
			attachedOneShotVoice3.Source.gameObject.SetActive(value: true);
			return attachedOneShotVoice3;
		}

		private void UpdateAttachedOneShots()
		{
			for (int i = 0; i < attachedSpatialVoices.Count; i++)
			{
				AttachedOneShotVoice attachedOneShotVoice = attachedSpatialVoices[i];
				if (Time.unscaledTime >= attachedOneShotVoice.EndAt && !attachedOneShotVoice.Source.isPlaying)
				{
					attachedOneShotVoice.Source.Stop();
					attachedOneShotVoice.Owner = null;
					attachedOneShotVoice.Source.gameObject.SetActive(value: false);
				}
				else if (!FollowAnchor(attachedOneShotVoice.Source, attachedOneShotVoice.Owner))
				{
					attachedOneShotVoice.Owner = null;
				}
			}
		}

		private static bool FollowAnchor(AudioSource source, Transform owner)
		{
			if (source == null || owner == null)
			{
				return false;
			}
			source.transform.position = owner.position;
			return true;
		}

		private float OneShotMixScale(GameplaySfxEvent eventType, int variant)
		{
			if (eventType == GameplaySfxEvent.HayPickup || eventType == GameplaySfxEvent.ToolHayScoop)
			{
				// The harvest variants share a replacement clip. Balance its repeated transients together.
				float now = Time.unscaledTime;
				float interval = now - lastHarvestCueAt;
				if (interval < 0.09f) return 0f;
				lastHarvestCueAt = now;
				return Mathf.Lerp(0.32f, 0.68f, Mathf.InverseLerp(0.22f, 0.65f, interval));
			}
			float scale = library.GetEventVolumeScale(eventType, variant);
			return eventType == GameplaySfxEvent.HayGrinder || eventType == GameplaySfxEvent.CashPaidOut ? scale * 0.65f : scale;
		}

		private static float ResolveWorldOneShotVolume(GameplaySfxEvent eventType)
		{
			return eventType switch
			{
				GameplaySfxEvent.DuckImpact => 0.72f, 
				GameplaySfxEvent.DuckHandling => 0.6f, 
				GameplaySfxEvent.HayPickup => 0.58f, 
				GameplaySfxEvent.ToolHayScoop => 0.58f, 
				GameplaySfxEvent.HayBalePickup => 0.44f, 
				GameplaySfxEvent.ConstructiblePlace => 0.82f, 
				GameplaySfxEvent.CashPaidOut => 0.84f, 
				GameplaySfxEvent.RadioSwitch => 0.52f, 
				GameplaySfxEvent.WheelbarrowCreak => 0.34f, 
				GameplaySfxEvent.WheelbarrowCreakLoaded => 0.44f, 
				GameplaySfxEvent.WheelbarrowCargoSettle => 0.38f, 
				GameplaySfxEvent.WheelbarrowTipRelease => 0.92f, 
				GameplaySfxEvent.VanLeverClunk => 0.82f, 
				GameplaySfxEvent.BodyImpact => 1f, 
				GameplaySfxEvent.FallDamage => 1f, 
				GameplaySfxEvent.Explosion => .65f, 
				GameplaySfxEvent.ExplosiveLight => 1f, 
				GameplaySfxEvent.PigDeath => 1f, 
				GameplaySfxEvent.SnakeAlert => 1f, 
				GameplaySfxEvent.SnakeAttack => 1f, 
				GameplaySfxEvent.SnakeDamage => 1f, 
				_ => 0.75f, 
			};
		}

		private LoopVoice CreateLoopVoice(GameplaySfxEvent eventType, Transform anchor, AudioClip clip, float clipVolumeScale = 1f)
		{
			LoopVoice loopVoice;
			AudioSource audioSource;
			if (freeLoopVoices.Count > 0)
			{
				loopVoice = freeLoopVoices.Pop();
				audioSource = loopVoice.Source;
				audioSource.gameObject.name = $"{eventType} Audio";
				audioSource.gameObject.SetActive(value: true);
			}
			else
			{
				GameObject obj = new GameObject($"{eventType} Audio");
				obj.transform.SetParent(base.transform, worldPositionStays: false);
				audioSource = obj.AddComponent<AudioSource>();
				loopVoice = new LoopVoice(audioSource, anchor, eventType);
			}
			ConfigureLoopSpatialPolicy(eventType, audioSource);
			audioSource.outputAudioMixerGroup = library.AmbienceOutput;
			audioSource.clip = global::RecoveryAudio.Resolve(clip);
			audioSource.volume = 0f;
			audioSource.transform.position = anchor.position;
			loopVoice.Anchor = anchor;
			loopVoice.EventType = eventType;
			loopVoice.TargetVolume = 0f;
			loopVoice.ClipVolumeScale = clipVolumeScale;
			loopVoice.KeepWarm = ShouldKeepLoopVoiceWarm(eventType);
			loopVoice.HasStarted = false;
			return loopVoice;
		}

		private void UpdateWorldLoops()
		{
			if (loopVoices.Count == 0)
			{
				return;
			}
			loopsToRemove.Clear();
			foreach (KeyValuePair<LoopKey, LoopVoice> loopVoice in loopVoices)
			{
				LoopVoice value = loopVoice.Value;
				if (value.Anchor == null)
				{
					value.TargetVolume = 0f;
				}
				else
				{
					value.Source.transform.position = value.Anchor.position;
				}
				float resolvedTarget = ResolveLoopVolume(value.TargetVolume);
				value.Source.volume = ResolveWorldLoopRamp(value, resolvedTarget, Time.unscaledDeltaTime);
				if (value.TargetVolume <= 0f && value.Source.volume <= 0.001f && !value.KeepWarm)
				{
					value.Source.Stop();
					value.Source.clip = global::RecoveryAudio.Resolve(null);
					value.Source.gameObject.SetActive(value: false);
					value.Anchor = null;
					value.HasStarted = false;
					freeLoopVoices.Push(value);
					loopsToRemove.Add(loopVoice.Key);
				}
			}
			for (int i = 0; i < loopsToRemove.Count; i++)
			{
				loopVoices.Remove(loopsToRemove[i]);
			}
		}

		private void UpdateConveyorAmbientVoices()
		{
			float unscaledTime = Time.unscaledTime;
			if (unscaledTime >= nextConveyorAmbientRefreshAt)
			{
				nextConveyorAmbientRefreshAt = unscaledTime + 0.25f;
				RefreshConveyorAmbientSelections(unscaledTime);
			}
			for (int i = 0; i < conveyorVoices.Length; i++)
			{
				LoopVoice loopVoice = conveyorVoices[i];
				if (loopVoice == null)
				{
					continue;
				}
				Transform transform = selectedConveyorAnchors[i];
				if (transform != null)
				{
					loopVoice.Anchor = transform;
					loopVoice.Source.transform.position = Vector3.Lerp(loopVoice.Source.transform.position, selectedConveyorPositions[i], 1f - Mathf.Exp((0f - Time.unscaledDeltaTime) * 6f));
				}
				float b = ResolveLoopVolume(loopVoice.TargetVolume);
				loopVoice.Source.volume = Mathf.Lerp(loopVoice.Source.volume, b, 1f - Mathf.Exp((0f - Time.unscaledDeltaTime) * 4.60517f / 0.9f));
				if (loopVoice.TargetVolume > 0f)
				{
					if (!loopVoice.Source.isPlaying)
					{
						loopVoice.Source.Play();
					}
				}
				else if (loopVoice.Source.volume <= 0.001f && loopVoice.Source.isPlaying)
				{
					loopVoice.Source.Stop();
				}
			}
		}

		private void RefreshConveyorAmbientSelections(float now)
		{
			ResolveListener(now);
			for (int i = 0; i < 1; i++)
			{
				selectedConveyorAnchors[i] = null;
				selectedConveyorIntensities[i] = 0f;
				selectedConveyorGroupCounts[i] = 0;
				selectedConveyorPositions[i] = Vector3.zero;
			}
			conveyorCandidatesToRemove.Clear();
			foreach (KeyValuePair<int, ConveyorLoopCandidate> conveyorCandidate in conveyorCandidates)
			{
				if (conveyorCandidate.Value.Anchor == null)
				{
					conveyorCandidatesToRemove.Add(conveyorCandidate.Key);
				}
			}
			for (int j = 0; j < conveyorCandidatesToRemove.Count; j++)
			{
				conveyorCandidates.Remove(conveyorCandidatesToRemove[j]);
			}
			if (cachedListener != null)
			{
				Vector3 position = cachedListener.transform.position;
				float num = 324f;
				float num2 = 56.25f;
				for (int k = 0; k < 1; k++)
				{
					ConveyorLoopCandidate conveyorLoopCandidate = null;
					float num3 = float.PositiveInfinity;
					foreach (KeyValuePair<int, ConveyorLoopCandidate> conveyorCandidate2 in conveyorCandidates)
					{
						ConveyorLoopCandidate value = conveyorCandidate2.Value;
						Vector3 position2 = value.Anchor.position;
						float sqrMagnitude = (position2 - position).sqrMagnitude;
						if (sqrMagnitude > num || sqrMagnitude >= num3)
						{
							continue;
						}
						bool flag = false;
						for (int l = 0; l < k; l++)
						{
							Transform transform = selectedConveyorAnchors[l];
							if (transform != null && (position2 - transform.position).sqrMagnitude <= num2)
							{
								flag = true;
								break;
							}
						}
						if (!flag)
						{
							conveyorLoopCandidate = value;
							num3 = sqrMagnitude;
						}
					}
					if (conveyorLoopCandidate == null)
					{
						break;
					}
					selectedConveyorAnchors[k] = conveyorLoopCandidate.Anchor;
					selectedConveyorIntensities[k] = conveyorLoopCandidate.Intensity;
				}
				foreach (KeyValuePair<int, ConveyorLoopCandidate> conveyorCandidate3 in conveyorCandidates)
				{
					ConveyorLoopCandidate value2 = conveyorCandidate3.Value;
					int num4 = -1;
					float num5 = num2;
					for (int m = 0; m < 1; m++)
					{
						Transform transform2 = selectedConveyorAnchors[m];
						if (transform2 == null)
						{
							break;
						}
						float sqrMagnitude2 = (value2.Anchor.position - transform2.position).sqrMagnitude;
						if (!(sqrMagnitude2 > num5))
						{
							num5 = sqrMagnitude2;
							num4 = m;
						}
					}
					if (num4 >= 0)
					{
						selectedConveyorGroupCounts[num4]++;
						selectedConveyorPositions[num4] += value2.Anchor.position;
						selectedConveyorIntensities[num4] = Mathf.Max(selectedConveyorIntensities[num4], value2.Intensity);
					}
				}
			}
			for (int n = 0; n < 1; n++)
			{
				Transform transform3 = selectedConveyorAnchors[n];
				LoopVoice loopVoice = conveyorVoices[n];
				if (transform3 == null)
				{
					if (loopVoice != null)
					{
						loopVoice.Anchor = null;
						loopVoice.TargetVolume = 0f;
					}
					continue;
				}
				if (loopVoice == null)
				{
					AudioClip[] eventBank = library.GetEventBank(GameplaySfxEvent.ConveyorAmbience);
					AudioClip audioClip = worldBags[31].Next(eventBank);
					if (audioClip == null)
					{
						continue;
					}
					loopVoice = CreateDedicatedConveyorVoice(n, transform3, audioClip, library.GetEventVolumeScale(GameplaySfxEvent.ConveyorAmbience, Array.IndexOf(eventBank, audioClip)));
					conveyorVoices[n] = loopVoice;
				}
				loopVoice.Anchor = transform3;
				selectedConveyorPositions[n] /= (float)Mathf.Max(1, selectedConveyorGroupCounts[n]);
				loopVoice.TargetVolume = Mathf.Clamp01(selectedConveyorIntensities[n]) * GetAuthoredVolume(GameplaySfxEvent.ConveyorAmbience) * loopVoice.ClipVolumeScale;
			}
		}

		private LoopVoice CreateDedicatedConveyorVoice(int slot, Transform anchor, AudioClip clip, float clipVolumeScale)
		{
			GameObject obj = new GameObject($"Conveyor Ambience Cluster {slot + 1:00}");
			obj.transform.SetParent(base.transform, worldPositionStays: false);
			AudioSource audioSource = obj.AddComponent<AudioSource>();
			GameplaySfxPlayback.ConfigureSpatialLoopSource(audioSource, 1.25f, 18f);
			audioSource.rolloffMode = AudioRolloffMode.Custom;
			audioSource.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.07f, 1f), new Keyframe(0.22f, 0.4f), new Keyframe(0.5f, 0.09f), new Keyframe(1f, 0f)));
			audioSource.outputAudioMixerGroup = library.AmbienceOutput;
			audioSource.clip = global::RecoveryAudio.Resolve(clip);
			audioSource.volume = 0f;
			audioSource.transform.position = anchor.position;
			return new LoopVoice(audioSource, anchor, GameplaySfxEvent.ConveyorAmbience)
			{
				ClipVolumeScale = clipVolumeScale
			};
		}

		private void ResolveListener(float now)
		{
			if ((cachedListener != null && cachedListener.enabled && cachedListener.gameObject.activeInHierarchy) || now < nextListenerRefreshAt)
			{
				return;
			}
			nextListenerRefreshAt = now + 1f;
			AudioListener[] array = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
			cachedListener = null;
			foreach (AudioListener audioListener in array)
			{
				if (!(audioListener == null) && audioListener.enabled && audioListener.gameObject.activeInHierarchy)
				{
					cachedListener = audioListener;
					if (!audioListener.TryGetComponent<GameMixPeakLimiter>(out _))
						audioListener.gameObject.AddComponent<GameMixPeakLimiter>();
					break;
				}
			}
		}

		private static float ResolveLoopVolume(float authoredVolume)
		{
			return GameplaySfxPlayback.ResolveSfxVolume(authoredVolume);
		}

		internal static bool ShouldKeepLoopVoiceWarm(GameplaySfxEvent eventType)
		{
			if (eventType != GameplaySfxEvent.StormRumble)
			{
				return eventType == GameplaySfxEvent.TornadoRumble;
			}
			return true;
		}

		private static float ResolveWorldLoopRamp(LoopVoice voice, float resolvedTarget, float unscaledDeltaTime)
		{
			bool flag = voice.EventType == GameplaySfxEvent.StormWind || voice.EventType == GameplaySfxEvent.StormRumble || voice.EventType == GameplaySfxEvent.TornadoRumble;
			if (!((voice.EventType == GameplaySfxEvent.VacuumRunning || voice.EventType == GameplaySfxEvent.TornadoAlarm || voice.EventType == GameplaySfxEvent.ExplosiveFuse) | flag))
			{
				return Mathf.MoveTowards(voice.Source.volume, resolvedTarget, unscaledDeltaTime * 2.5f);
			}
			bool flag2 = resolvedTarget > voice.Source.volume;
			float num = ((voice.EventType != GameplaySfxEvent.TornadoAlarm) ? ((!flag) ? ((voice.EventType != GameplaySfxEvent.ExplosiveFuse) ? (flag2 ? 0.12f : 0.16f) : (flag2 ? 0.14f : 0.1f)) : (flag2 ? 2.4f : 3.2f)) : (flag2 ? 0.65f : 1.2f));
			float t = 1f - Mathf.Exp(-4.60517f * unscaledDeltaTime / num);
			return Mathf.Lerp(voice.Source.volume, resolvedTarget, t);
		}

		private static float GetAuthoredVolume(GameplaySfxEvent eventType)
		{
			return eventType switch
			{
				GameplaySfxEvent.StormWind => 0.22f, 
				GameplaySfxEvent.StormRumble => 0.11f, 
				GameplaySfxEvent.TornadoRumble => 0.945f, 
				GameplaySfxEvent.TornadoAlarm => 0.32f, 
				GameplaySfxEvent.CampfireAmbience => 0.42f, 
				GameplaySfxEvent.VanAmbience => 0.34f, 
				GameplaySfxEvent.ConveyorAmbience => 0.32f, 
				GameplaySfxEvent.WheelbarrowRoll => 0.38f, 
				GameplaySfxEvent.PlaneFlybyEngine => 0.7f, 
				GameplaySfxEvent.VacuumRunning => 0.52f, 
				GameplaySfxEvent.ExplosiveFuse => 0.42f, 
				_ => 0.5f, 
			};
		}

		private static void ConfigureLoopSpatialPolicy(GameplaySfxEvent eventType, AudioSource source)
		{
			if (!(source == null))
			{
				switch (eventType)
				{
				case GameplaySfxEvent.GeneratorRunning:
					GameplaySfxPlayback.ConfigureSpatialLoopSource(source, 1.5f, 24f);
					break;
				case GameplaySfxEvent.TornadoAlarm:
					GameplaySfxPlayback.ConfigureSpatialLoopSource(source, 1f, 10f);
					source.spatialBlend = 0f;
					source.panStereo = 0f;
					source.priority = 20;
					break;
				case GameplaySfxEvent.CampfireAmbience:
					GameplaySfxPlayback.ConfigureSpatialLoopSource(source, 1.5f, 10f);
					source.rolloffMode = AudioRolloffMode.Custom;
					source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.15f, 1f), new Keyframe(0.35f, 0.45f), new Keyframe(0.65f, 0.08f), new Keyframe(1f, 0f)));
					break;
				case GameplaySfxEvent.PlaneFlybyEngine:
					GameplaySfxPlayback.ConfigureSpatialLoopSource(source, 8f, 140f);
					break;
				case GameplaySfxEvent.VacuumRunning:
					GameplaySfxPlayback.ConfigureSpatialLoopSource(source, 1.2f, 24f);
					break;
				case GameplaySfxEvent.ExplosiveFuse:
					GameplaySfxPlayback.ConfigureSpatialLoopSource(source, 1.1f, 22f);
					break;
				default:
					GameplaySfxPlayback.ConfigureSpatialLoopSource(source, 2f, 52f);
					break;
				case GameplaySfxEvent.StormWind:
				case GameplaySfxEvent.StormRumble:
				case GameplaySfxEvent.TornadoRumble:
					GameplaySfxPlayback.ConfigureSpatialLoopSource(source, 6f, 84f);
					source.spatialBlend = 0f;
					source.panStereo = 0f;
					source.spread = 0f;
					source.dopplerLevel = 0f;
					source.spatialize = false;
					source.spatializePostEffects = false;
					source.priority = 16;
					source.rolloffMode = AudioRolloffMode.Custom;
					source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.22f, 0.62f), new Keyframe(0.52f, 0.22f), new Keyframe(0.8f, 0.055f), new Keyframe(1f, 0f)));
					break;
				}
			}
		}

		private static AudioShuffleBag[] CreateWorldBags()
		{
			AudioShuffleBag[] array = new AudioShuffleBag[GameplaySfxLibrary.EventCount];
			uint[] array2 = new uint[4] { 406667937u, 2443633975u, 1388802061u, 3547038367u };
			uint num = 406667937u;
			for (int i = 0; i < array.Length; i++)
			{
				num = num * 1664525 + 1013904223;
				array[i] = new AudioShuffleBag((i < array2.Length) ? array2[i] : num);
			}
			return array;
		}

		private void OnDestroy()
		{
			GameplayEventSfx.NotifyHostDestroyed(this);
		}
	}
}
