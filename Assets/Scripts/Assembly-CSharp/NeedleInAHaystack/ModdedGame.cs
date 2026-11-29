using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace NeedleInAHaystack
{
	public static class ModdedGame
	{
		private static volatile bool detected;

		private static string evidence = string.Empty;

		private static bool started;

		internal static readonly string[] LoaderAssemblies = new string[8] { "BepInEx", "MelonLoader", "0Harmony", "Doorstop", "UnityModManager", "MonoMod", "HypeMyStream", "UnityExplorer" };

		internal static readonly string[] ModFolders = new string[5] { "BepInEx", "MelonLoader", "Mods", "UserLibs", "Plugins/UnityModManager" };

		private static string gameRoot;

		public static bool Detected => detected;

		public static string Evidence => evidence;

		private static string GameRoot
		{
			get
			{
				if (gameRoot != null)
				{
					return gameRoot;
				}
				string text;
				try
				{
					text = typeof(ModdedGame).Assembly.Location;
				}
				catch (NotSupportedException)
				{
					text = string.Empty;
				}
				string text2 = (string.IsNullOrEmpty(text) ? null : Path.GetDirectoryName(text));
				string text3 = (string.IsNullOrEmpty(text2) ? null : Path.GetDirectoryName(text2));
				return gameRoot = (string.IsNullOrEmpty(text3) ? null : Path.GetDirectoryName(text3)) ?? string.Empty;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			detected = false;
			evidence = string.Empty;
			started = false;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void Start()
		{
			if (started)
			{
				return;
			}
			started = true;
			if (Array.IndexOf(Environment.GetCommandLineArgs(), "-niah-modded") >= 0)
			{
				Flag("command line");
			}
			else
			{
				if (Application.isEditor)
				{
					return;
				}
				try
				{
					AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoad;
					Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
					for (int i = 0; i < assemblies.Length; i++)
					{
						Inspect(assemblies[i]);
					}
				}
				catch (Exception ex)
				{
					Debug.LogWarning("[ModdedGame] The mod check could not run: " + ex.Message);
				}
			}
		}

		private static void OnAssemblyLoad(object sender, AssemblyLoadEventArgs args)
		{
			try
			{
				Inspect(args.LoadedAssembly);
			}
			catch (Exception)
			{
			}
		}

		private static void Inspect(Assembly assembly)
		{
			if (!detected && !(assembly == null) && !assembly.IsDynamic)
			{
				string text = assembly.GetName().Name ?? string.Empty;
				string location;
				try
				{
					location = assembly.Location;
				}
				catch (NotSupportedException)
				{
					location = string.Empty;
				}
				if (IsModCode(text, location, GameRoot))
				{
					Flag(text);
				}
			}
		}

		internal static bool IsModCode(string name, string location, string root)
		{
			string[] loaderAssemblies = LoaderAssemblies;
			foreach (string value in loaderAssemblies)
			{
				if ((name ?? string.Empty).StartsWith(value, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
			if (string.IsNullOrEmpty(location) || string.IsNullOrEmpty(root))
			{
				return false;
			}
			string text = Normalize(location);
			string text2 = Normalize(root) + "/";
			if (!text.StartsWith(text2, StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
			string text3 = text.Substring(text2.Length) + "/";
			loaderAssemblies = ModFolders;
			foreach (string text4 in loaderAssemblies)
			{
				if (text3.StartsWith(text4 + "/", StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
			return false;
		}

		private static string Normalize(string path)
		{
			return path.Replace('\\', '/').TrimEnd('/');
		}

		private static void Flag(string what)
		{
			if (!detected)
			{
				evidence = what;
				detected = true;
				Debug.Log("[ModdedGame] Mod code is loaded (" + what + "): the game logo shows on screen.");
			}
		}
	}
}
