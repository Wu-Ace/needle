using System;
using System.Globalization;
using MetaVoiceChat.Output.OnAudioFilterReadVcOutput;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class RoyaleServer
	{
		public const int DefaultFrameRate = 30;

		public static bool IsWorldReady { get; internal set; }

		public static int WorldGeneration { get; internal set; }

		internal static int FrameRate => IntArgument("-ctr-server-fps", 30, 5, 240);

		public static event Action WorldReady;

		internal static void RaiseWorldReady()
		{
			WorldReady?.Invoke();
		}

		public static bool RequestNewMatchWorld(string reason)
		{
			if (RoyaleServerHost.Instance != null)
			{
				return RoyaleServerHost.Instance.RequestNewWorld(reason);
			}
			return false;
		}

		internal static bool ResolveDedicatedServer(string[] arguments, bool serverBuild, bool releaseBuild)
		{
			if (serverBuild)
			{
				return !HasArgument(arguments, "-ctr-client");
			}
			if (!releaseBuild)
			{
				return HasArgument(arguments, "-ctr-dedicated");
			}
			return false;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void DetectDedicatedServer()
		{
			IsWorldReady = false;
			WorldGeneration = 0;
			WorldReady = null;
			string[] commandLineArgs = Environment.GetCommandLineArgs();
			PhysicsPlayerController.Spawned -= SilenceVoicePlayback;
			if (ResolveDedicatedServer(commandLineArgs, serverBuild: false, releaseBuild: true))
			{
				PhysicsPlayerController.Spawned += SilenceVoicePlayback;
			}
			if (ResolveDedicatedServer(commandLineArgs, serverBuild: false, releaseBuild: true))
			{
				DedicatedServerMode dedicatedServerMode = ParseMode(ArgumentFrom(commandLineArgs, "-ctr-server-mode"));
				RoyaleSession.MarkDedicatedServer(dedicatedServerMode);
				RoyaleSession.SetActive(dedicatedServerMode == DedicatedServerMode.Royale);
				Application.runInBackground = true;
				ApplyFrameRate();
				Debug.Log($"[RoyaleServer] Dedicated server, {dedicatedServerMode} (version {Application.version}, " + string.Format("{0}, graphics {1}).", "player", SystemInfo.graphicsDeviceType));
			}
		}

		private static void SilenceVoicePlayback(PhysicsPlayerController player)
		{
			if (!(player == null))
			{
				OnAudioFilterReadVcOutput[] componentsInChildren = player.GetComponentsInChildren<OnAudioFilterReadVcOutput>(includeInactive: true);
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].enabled = false;
				}
			}
		}

		internal static DedicatedServerMode ParseMode(string value)
		{
			if (!string.Equals(value?.Trim(), "endless", StringComparison.OrdinalIgnoreCase))
			{
				return DedicatedServerMode.Royale;
			}
			return DedicatedServerMode.Endless;
		}

		private static string ArgumentFrom(string[] arguments, string name)
		{
			for (int i = 0; i + 1 < arguments.Length; i++)
			{
				if (string.Equals(arguments[i], name, StringComparison.OrdinalIgnoreCase))
				{
					return arguments[i + 1];
				}
			}
			return null;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void InstallHost()
		{
			if (RoyaleSession.IsDedicatedServer && !(RoyaleServerHost.Instance != null))
			{
				GameObject gameObject = new GameObject("Royale dedicated server");
				UnityEngine.Object.DontDestroyOnLoad(gameObject);
				gameObject.AddComponent<RoyaleServerHost>();
			}
		}

		internal static void ApplyFrameRate()
		{
			QualitySettings.vSyncCount = 0;
			Application.targetFrameRate = FrameRate;
		}

		internal static string Argument(string name)
		{
			string[] commandLineArgs = Environment.GetCommandLineArgs();
			for (int i = 0; i < commandLineArgs.Length - 1; i++)
			{
				if (string.Equals(commandLineArgs[i], name, StringComparison.OrdinalIgnoreCase))
				{
					return commandLineArgs[i + 1];
				}
			}
			return null;
		}

		internal static int IntArgument(string name, int fallback, int minimum, int maximum)
		{
			if (!int.TryParse(Argument(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
			{
				return fallback;
			}
			return Mathf.Clamp(result, minimum, maximum);
		}

		internal static float FloatArgument(string name, float fallback)
		{
			if (!float.TryParse(Argument(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var result) || !float.IsFinite(result))
			{
				return fallback;
			}
			return result;
		}

		internal static bool HasArgument(string name)
		{
			return HasArgument(Environment.GetCommandLineArgs(), name);
		}

		internal static bool HasArgument(string[] arguments, string name)
		{
			if (arguments == null)
			{
				return false;
			}
			for (int i = 0; i < arguments.Length; i++)
			{
				if (string.Equals(arguments[i], name, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
			return false;
		}
	}
}
