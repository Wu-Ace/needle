using UnityEngine;
using UnityEngine.InputSystem;

namespace NeedleInAHaystack
{
	public static class GameplayHaptics
	{
		private static GameplayHapticsHost host;

		private static bool enabled = true;

		private static float strength = 0.75f;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			host = null;
			enabled = true;
			strength = 0.75f;
		}

		public static void Configure(bool isEnabled, float configuredStrength)
		{
			enabled = isEnabled;
			strength = Mathf.Clamp01(configuredStrength);
			if ((!enabled || strength <= 0f) && host != null)
			{
				host.StopImmediately();
			}
		}

		public static void Play(GameplaySfxEvent eventType, Vector3 worldPosition)
		{
			if (Application.isPlaying && enabled && !(strength <= 0f) && Gamepad.current != null && TryGetPulse(eventType, out var low, out var high, out var duration))
			{
				AudioListener audioListener = Object.FindFirstObjectByType<AudioListener>();
				if (!(audioListener != null) || !((audioListener.transform.position - worldPosition).sqrMagnitude > 324f))
				{
					EnsureHost().Play(low * strength, high * strength, duration);
				}
			}
		}

		internal static bool TryGetPulse(GameplaySfxEvent eventType, out float low, out float high, out float duration)
		{
			switch (eventType)
			{
			case GameplaySfxEvent.PurchaseAccepted:
				low = 0.18f;
				high = 0.34f;
				duration = 0.1f;
				return true;
			case GameplaySfxEvent.Upgrade:
				low = 0.34f;
				high = 0.55f;
				duration = 0.16f;
				return true;
			case GameplaySfxEvent.ToolFull:
				low = 0.28f;
				high = 0.48f;
				duration = 0.18f;
				return true;
			case GameplaySfxEvent.GambleResult:
				low = 0.3f;
				high = 0.56f;
				duration = 0.18f;
				return true;
			case GameplaySfxEvent.PlungerStick:
				low = 0.12f;
				high = 0.36f;
				duration = 0.11f;
				return true;
			case GameplaySfxEvent.BowlingImpact:
				low = 0.46f;
				high = 0.24f;
				duration = 0.14f;
				return true;
			case GameplaySfxEvent.WindLiftOff:
				low = 0.42f;
				high = 0.68f;
				duration = 0.24f;
				return true;
			case GameplaySfxEvent.Revive:
				low = 0.2f;
				high = 0.34f;
				duration = 0.14f;
				return true;
			default:
				low = (high = (duration = 0f));
				return false;
			}
		}

		private static GameplayHapticsHost EnsureHost()
		{
			if (host != null)
			{
				return host;
			}
			GameObject gameObject = new GameObject("Gameplay Haptics");
			Object.DontDestroyOnLoad(gameObject);
			host = gameObject.AddComponent<GameplayHapticsHost>();
			return host;
		}
	}
}
