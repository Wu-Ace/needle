using System.Collections.Generic;
using System.Linq;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack
{
	internal sealed class FrameStallLog : MonoBehaviour
	{
		internal const float StallSeconds = 1f;

		internal const float StallRepeatSeconds = 5f;

		internal const float LowFps = 15f;

		internal const float WindowSeconds = 10f;

		internal const float LowFpsRepeatSeconds = 60f;

		private static float lastAutosaveAt = float.NegativeInfinity;

		private static double lastAutosaveMilliseconds;

		private float windowSeconds;

		private float windowWorst;

		private float nextStallLog;

		private float nextLowFpsLog;

		private float lastSceneLoadAt;

		private int windowFrames;

		private int quietStalls;

		private bool capturedFarm;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			lastAutosaveAt = float.NegativeInfinity;
			lastAutosaveMilliseconds = 0.0;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (!Application.isEditor)
			{
				GameObject obj = new GameObject("Frame stall log");
				Object.DontDestroyOnLoad(obj);
				obj.hideFlags = HideFlags.HideInHierarchy;
				obj.AddComponent<FrameStallLog>();
			}
		}

		internal static void NoteAutosave(double milliseconds)
		{
			lastAutosaveAt = Time.realtimeSinceStartup;
			lastAutosaveMilliseconds = milliseconds;
			if (milliseconds >= 250.0)
			{
				Debug.LogWarning($"[Frame stall] The autosave took {milliseconds:N0} ms on the main thread.");
			}
		}

		private void OnEnable()
		{
			SceneManager.sceneLoaded += OnSceneLoaded;
		}

		private void OnDisable()
		{
			SceneManager.sceneLoaded -= OnSceneLoaded;
		}

		private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
		{
			lastSceneLoadAt = Time.realtimeSinceStartup;
		}

		private void Update()
		{
			float unscaledDeltaTime = Time.unscaledDeltaTime;
			float realtimeSinceStartup = Time.realtimeSinceStartup;
			if (unscaledDeltaTime >= 1f)
			{
				if (realtimeSinceStartup >= nextStallLog)
				{
					nextStallLog = realtimeSinceStartup + 5f;
					Debug.LogWarning($"[Frame stall] A frame took {unscaledDeltaTime * 1000f:N0} ms ({Describe(realtimeSinceStartup)})." + ((quietStalls > 0) ? $" {quietStalls} more since the last line." : string.Empty));
					quietStalls = 0;
				}
				else
				{
					quietStalls++;
				}
			}
			if (HaystackDirector.ActiveLocalDirector == null || (!Application.isFocused && !IsHosting()))
			{
				windowSeconds = (windowWorst = 0f);
				windowFrames = 0;
				return;
			}
			windowSeconds += unscaledDeltaTime;
			windowFrames++;
			windowWorst = Mathf.Max(windowWorst, unscaledDeltaTime);
			if (!(windowSeconds < 10f))
			{
				float num = (float)windowFrames / windowSeconds;
				if (LiveStartupPolicy.SmokeTest)
				{
					Debug.Log(System.FormattableString.Invariant($"[Live QA] seconds={windowSeconds:F3} frames={windowFrames} worstMs={windowWorst * 1000f:F2} cap={Application.targetFrameRate} vSync={QualitySettings.vSyncCount} mip={QualitySettings.globalTextureMipmapLimit} shadows={QualitySettings.shadows}"));
					if (!capturedFarm && RecoveryLandscape.PreparedFarm &&
						System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-needle-terrain-check") >= 0)
					{
						capturedFarm = true;
						ScreenCapture.CaptureScreenshot("farm-terrain.png");
					}
				}
				if (num < 15f && realtimeSinceStartup >= nextLowFpsLog)
				{
					nextLowFpsLog = realtimeSinceStartup + 60f;
					Debug.LogWarning($"[Frame stall] {windowSeconds:0} s at {num:0.0} fps, worst frame {windowWorst * 1000f:N0} ms ({Describe(realtimeSinceStartup)}). {DescribeWorld()}");
				}
				windowSeconds = (windowWorst = 0f);
				windowFrames = 0;
			}
		}

		private static bool IsHosting()
		{
			NetworkManager singleton = NetworkManager.Singleton;
			if (singleton != null && singleton.IsListening)
			{
				return singleton.IsServer;
			}
			return false;
		}

		private string Describe(float now)
		{
			NetworkManager singleton = NetworkManager.Singleton;
			string text = ((singleton == null || !singleton.IsListening) ? "offline" : (singleton.IsServer ? $"host of {singleton.ConnectedClientsIds.Count} player(s)" : "client")) + ", " + SceneManager.GetActiveScene().name;
			if (now - lastSceneLoadAt < 15f)
			{
				text += $", {now - lastSceneLoadAt:0.0} s after a scene load";
			}
			if (now - lastAutosaveAt < 3f)
			{
				text += $", {now - lastAutosaveAt:0.0} s after an autosave that took {lastAutosaveMilliseconds:N0} ms";
			}
			return text;
		}

		private static string DescribeWorld()
		{
			Dictionary<HayTool, int> dictionary = new Dictionary<HayTool, int>();
			int num = 0;
			foreach (HayInventoryWorldItem activeInstance in HayInventoryWorldItem.ActiveInstances)
			{
				if (!(activeInstance == null) && activeInstance.ToolActive)
				{
					num++;
					dictionary[activeInstance.Tool] = ((!dictionary.TryGetValue(activeInstance.Tool, out var value)) ? 1 : (value + 1));
				}
			}
			string text = string.Join(", ", from pair in dictionary.OrderByDescending((KeyValuePair<HayTool, int> pair) => pair.Value).Take(8)
				select $"{pair.Key} {pair.Value}");
			int num2 = 0;
			int num3 = 0;
			Rigidbody[] array = Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None);
			foreach (Rigidbody rigidbody in array)
			{
				num2++;
				if (!rigidbody.isKinematic && !rigidbody.IsSleeping())
				{
					num3++;
				}
			}
			int num5 = Object.FindObjectsByType<HayPiecePickup>(FindObjectsSortMode.None).Length;
			NetworkManager singleton = NetworkManager.Singleton;
			int num6 = ((singleton != null && singleton.SpawnManager != null) ? singleton.SpawnManager.SpawnedObjectsList.Count : 0);
			return $"World: {num} placed machines ({text}); {num2} rigidbodies, {num3} awake; {num5} loose hay; {num6} network objects.";
		}
	}
}
