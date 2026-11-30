using UnityEngine;

namespace NeedleInAHaystack.Gameplay
{
	internal static class ChargedThrowAudioPresentation
	{
		private static ChargedThrowAudioHost host;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			host = null;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void Bootstrap()
		{
			if (Application.isPlaying && !(host != null))
			{
				GameObject gameObject = new GameObject("Charged Throw Audio");
				Object.DontDestroyOnLoad(gameObject);
				host = gameObject.AddComponent<ChargedThrowAudioHost>();
			}
		}

		public static void BeginCharge(Object owner, Transform anchor, float fullChargeSeconds)
		{
			if (Application.isPlaying && !(owner == null) && !(anchor == null))
			{
				EnsureHost().BeginCharge(owner, anchor, fullChargeSeconds);
			}
		}

		public static void RefreshCharge(Object owner, Transform anchor)
		{
			if (Application.isPlaying && !(host == null) && !(owner == null))
			{
				host.RefreshCharge(owner, anchor);
			}
		}

		public static void ResetForPlayerLifecycle()
		{
			host?.ResetForPlayerLifecycle();
		}

		public static void EndCharge(Object owner)
		{
			if (Application.isPlaying && !(host == null) && !(owner == null))
			{
				host.EndCharge(owner);
			}
		}

		public static bool TryGetActiveCharge01(out float charge01)
		{
			charge01 = 0f;
			if (Application.isPlaying && host != null)
			{
				return host.TryGetActiveCharge01(out charge01);
			}
			return false;
		}

		public static void PlayReleaseWhoosh(Transform movingOwner, float pitchScale = 1f, float volumeScale = 1f)
		{
			if (!(movingOwner == null))
			{
				GameplayEventSfx.PlayAttached(GameplaySfxEvent.ThrowReleaseWhoosh, movingOwner, pitchScale, volumeScale);
			}
		}

		private static ChargedThrowAudioHost EnsureHost()
		{
			if (host != null)
			{
				return host;
			}
			host = Object.FindFirstObjectByType<ChargedThrowAudioHost>(FindObjectsInactive.Include);
			if (host != null)
			{
				return host;
			}
			GameObject gameObject = new GameObject("Charged Throw Audio");
			Object.DontDestroyOnLoad(gameObject);
			host = gameObject.AddComponent<ChargedThrowAudioHost>();
			return host;
		}
	}
}
