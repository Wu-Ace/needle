using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal static class RadioEventDuck
	{
		internal const float FadeSeconds = 1.5f;

		private static float level = 1f;

		private static int lastFrame = -1;

		internal static float Multiplier
		{
			get
			{
				if (lastFrame != Time.frameCount)
				{
					lastFrame = Time.frameCount;
					float target = (Silenced() ? 0f : 1f);
					level = Mathf.MoveTowards(level, target, Time.unscaledDeltaTime / 1.5f);
				}
				return level;
			}
		}

		internal static float Volume(float authoredVolume)
		{
			return MusicVolumePlayback.ResolveSourceVolume(authoredVolume) * Multiplier;
		}

		private static bool Silenced()
		{
			if (AirstrikeRemoteFindItem.AnyActive)
			{
				return true;
			}
			HaystackDirector activeLocalDirector = HaystackDirector.ActiveLocalDirector;
			NetworkManager networkManager = ((activeLocalDirector != null) ? activeLocalDirector.NetworkManager : null);
			if (networkManager != null && networkManager.IsListening)
			{
				return activeLocalDirector.HasPillEffect(networkManager.LocalClientId);
			}
			return false;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Reset()
		{
			level = 1f;
			lastFrame = -1;
		}
	}
}
