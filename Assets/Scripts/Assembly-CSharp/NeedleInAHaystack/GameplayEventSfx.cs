using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class GameplayEventSfx
	{
		internal enum UiSound : byte
		{
			Hover = 0,
			Pressed = 1,
			DragTick = 2,
			Denied = 3
		}

		private static GameplaySfxLibrary library;

		private static GameplayEventSfxHost host;

		private static GameplaySfxEvent lastEvent;

		private static float lastEventAt = float.NegativeInfinity;

		private static AudioPresentationSnapshot currentSnapshot = AudioPresentationSnapshot.Exterior;

		private static bool isShuttingDown;

		private static float nextDuckImpactAt;

		private static float nextDuckHandlingAt;

		public static GameplaySfxEvent LastEvent => lastEvent;

		public static float LastEventAt => lastEventAt;

		public static bool HasRecordedEvent => !float.IsNegativeInfinity(lastEventAt);

		public static AudioPresentationSnapshot CurrentSnapshot => currentSnapshot;

		internal static GameplaySfxLibrary Library => library;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Application.quitting -= BeginShutdown;
			library = null;
			host = null;
			lastEvent = GameplaySfxEvent.HayPickup;
			lastEventAt = float.NegativeInfinity;
			currentSnapshot = AudioPresentationSnapshot.Exterior;
			isShuttingDown = false;
			nextDuckImpactAt = (nextDuckHandlingAt = 0f);
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void PrepareHost()
		{
			Application.quitting -= BeginShutdown;
			Application.quitting += BeginShutdown;
			EnsureHost();
		}

		private static void BeginShutdown()
		{
			isShuttingDown = true;
		}

		public static void RegisterLibrary(GameplaySfxLibrary configuredLibrary)
		{
			if (!(configuredLibrary == null))
			{
				library = configuredLibrary;
				if (Application.isPlaying)
				{
					EnsureHost()?.Configure(configuredLibrary);
				}
			}
		}

		private static bool TryGateDuckCue(GameplaySfxEvent eventType)
		{
			float unscaledTime = Time.unscaledTime;
			switch (eventType)
			{
			case GameplaySfxEvent.DuckImpact:
				if (unscaledTime < nextDuckImpactAt)
				{
					return false;
				}
				nextDuckImpactAt = unscaledTime + 0.07f;
				break;
			case GameplaySfxEvent.DuckHandling:
				if (unscaledTime < nextDuckHandlingAt)
				{
					return false;
				}
				nextDuckHandlingAt = unscaledTime + 0.09f;
				break;
			}
			return true;
		}

		public static void PlayWorld(GameplaySfxEvent eventType, Vector3 worldPosition, float pitchScale = 1f, float volumeScale = 1f)
		{
			if (Application.isPlaying && TryGateDuckCue(eventType))
			{
				RecordEvent(eventType);
				GameplayHaptics.Play(eventType, worldPosition);
				if (ResolveLibrary())
				{
					EnsureHost()?.PlayWorld(eventType, worldPosition, pitchScale, volumeScale);
				}
			}
		}

		public static void PlayAttached(GameplaySfxEvent eventType, Transform owner, float pitchScale = 1f, float volumeScale = 1f, bool carriesFar = false)
		{
			if (Application.isPlaying && !(owner == null) && TryGateDuckCue(eventType))
			{
				RecordEvent(eventType);
				GameplayHaptics.Play(eventType, owner.position);
				if (ResolveLibrary())
				{
					EnsureHost()?.PlayAttached(eventType, owner, pitchScale, volumeScale, carriesFar);
				}
			}
		}

		public static void InterruptWorld(GameplaySfxEvent eventType)
		{
			if (Application.isPlaying && !(host == null))
			{
				host.InterruptWorld(eventType);
			}
		}

		public static void SetWorldLoop(GameplaySfxEvent eventType, Transform anchor, bool playing, float intensity = 1f)
		{
			if (playing && anchor && RecoveryAirdropTrail.Dispatching && eventType == GameplaySfxEvent.PlaneFlybyEngine)
				RecoveryAirdropTrail.Attach(anchor);
			if (Application.isPlaying && !(anchor == null) && ResolveLibrary())
			{
				if (playing)
				{
					RecordEvent(eventType);
				}
				EnsureHost()?.SetWorldLoop(eventType, anchor, playing, intensity);
			}
		}

		public static void TransitionSnapshot(AudioPresentationSnapshot state, float transitionSeconds = 0.35f)
		{
			if (Application.isPlaying && ResolveLibrary())
			{
				currentSnapshot = state;
				EnsureHost()?.TransitionSnapshot(state, transitionSeconds);
			}
		}

		public static void RestoreEnvironmentSnapshot(Vector3 listenerPosition, float transitionSeconds = 0.35f)
		{
			bool num = TornadoAgent.ActiveTornado != null || (WeatherHazardDirector.Active != null && WeatherHazardDirector.Active.CombinedStormActive);
			CampaignVanHub active = CampaignVanHub.Active;
			bool flag = active != null && WorldAtmospherePolish.IsInsideVan(active.transform, listenerPosition);
			TransitionSnapshot(num ? AudioPresentationSnapshot.Storm : (flag ? AudioPresentationSnapshot.VanInterior : AudioPresentationSnapshot.Exterior), transitionSeconds);
		}

		public static void PlayUiHover()
		{
			if (Application.isPlaying && ResolveLibrary())
			{
				EnsureHost()?.PlayUi(UiSound.Hover);
			}
		}

		public static void PlayUiPressed()
		{
			if (Application.isPlaying && ResolveLibrary())
			{
				EnsureHost()?.PlayUi(UiSound.Pressed);
			}
		}

		public static void PlayUiDragTick()
		{
			if (Application.isPlaying && ResolveLibrary())
			{
				EnsureHost()?.PlayUi(UiSound.DragTick);
			}
		}

		public static void PlayUiDenied()
		{
			if (Application.isPlaying && ResolveLibrary())
			{
				RecordEvent(GameplaySfxEvent.PurchaseDenied);
				EnsureHost()?.PlayUi(UiSound.Denied);
			}
		}

		public static void PlayLocalUiEvent(GameplaySfxEvent eventType, float pitchScale = 1f, float volumeScale = 1f)
		{
			if (Application.isPlaying && GameplaySfxLibrary.IsUiEvent(eventType) && ResolveLibrary())
			{
				RecordEvent(eventType);
				EnsureHost()?.PlayLocalEvent(eventType, pitchScale, volumeScale);
			}
		}

		private static void RecordEvent(GameplaySfxEvent eventType)
		{
			lastEvent = eventType;
			lastEventAt = Time.unscaledTime;
		}

		private static bool ResolveLibrary()
		{
			if (library != null)
			{
				return true;
			}
			library = GameplaySfxLibrary.ResolveActiveLibrary();
			return library != null;
		}

		private static GameplayEventSfxHost EnsureHost()
		{
			if (isShuttingDown)
			{
				return null;
			}
			if (host != null)
			{
				return host;
			}
			host = Object.FindFirstObjectByType<GameplayEventSfxHost>(FindObjectsInactive.Include);
			if (host != null)
			{
				return host;
			}
			GameObject gameObject = new GameObject("Gameplay Event Audio");
			Object.DontDestroyOnLoad(gameObject);
			host = gameObject.AddComponent<GameplayEventSfxHost>();
			host.Configure(library);
			return host;
		}

		internal static void NotifyHostDestroyed(GameplayEventSfxHost destroyedHost)
		{
			if ((object)host == destroyedHost)
			{
				host = null;
				isShuttingDown = true;
			}
		}
	}
}
