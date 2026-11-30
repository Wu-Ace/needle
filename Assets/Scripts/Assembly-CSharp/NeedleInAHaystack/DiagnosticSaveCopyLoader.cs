using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace NeedleInAHaystack
{
	internal sealed class DiagnosticSaveCopyLoader : MonoBehaviour
	{
		private const string PathArgument = "-niah-load-save-copy";

		private const string SlotArgument = "-niah-load-slot";

		private const string AutosaveArgument = "-niah-save-copy-autosave";

		private const float SlowFrameMilliseconds = 50f;

		private string path;

		private int slot;

		private bool autosaveToCopy;

		private bool logSlowFrames;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void InstallFromCommandLine()
		{
			string[] commandLineArgs = Environment.GetCommandLineArgs();
			string value = Read(commandLineArgs, "-niah-load-save-copy");
			if (!string.IsNullOrEmpty(value) && !(UnityEngine.Object.FindFirstObjectByType<DiagnosticSaveCopyLoader>() != null))
			{
				GameObject obj = new GameObject("Diagnostic save copy loader")
				{
					hideFlags = HideFlags.HideAndDontSave
				};
				UnityEngine.Object.DontDestroyOnLoad(obj);
				DiagnosticSaveCopyLoader diagnosticSaveCopyLoader = obj.AddComponent<DiagnosticSaveCopyLoader>();
				diagnosticSaveCopyLoader.path = value;
				diagnosticSaveCopyLoader.slot = (int.TryParse(Read(commandLineArgs, "-niah-load-slot"), out var result) ? result : 0);
				diagnosticSaveCopyLoader.autosaveToCopy = Array.FindIndex(commandLineArgs, (string argument) => string.Equals(argument, "-niah-save-copy-autosave", StringComparison.OrdinalIgnoreCase)) >= 0;
				diagnosticSaveCopyLoader.StartCoroutine(diagnosticSaveCopyLoader.Run());
			}
		}

		private static string Read(string[] arguments, string name)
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

		private IEnumerator Run()
		{
			CampaignProgressService progress = null;
			GameNetworkSession session = null;
			for (float waited = 0f; waited < 120f; waited += 0.5f)
			{
				progress = CampaignProgressService.Instance;
				session = UnityEngine.Object.FindFirstObjectByType<GameNetworkSession>();
				if (progress != null && session != null)
				{
					break;
				}
				yield return new WaitForSecondsRealtime(0.5f);
			}
			if (progress == null || session == null)
			{
				Debug.LogError("[Diagnostics] Bootstrap never became ready.");
				yield break;
			}
			for (float waited = 0f; waited < 60f; waited += 0.5f)
			{
				if (ProductionCanvasView.MainMenuShownThisLaunch)
				{
					break;
				}
				yield return new WaitForSecondsRealtime(0.5f);
			}
			yield return new WaitForSecondsRealtime(2f);
			string file = path;
			if (autosaveToCopy)
			{
				file = path + ".autosave-test.json";
				try
				{
					File.Copy(path, file, overwrite: true);
				}
				catch (Exception ex)
				{
					Debug.LogError("[Diagnostics] Could not copy " + path + ": " + ex.Message);
					yield break;
				}
			}
			if (!progress.LoadDetachedCopyForDiagnostics(file, slot, autosaveToCopy))
			{
				Debug.LogError("[Diagnostics] Could not load save copy " + file + " slot " + slot + ": " + progress.LastPersistenceError);
				yield break;
			}
			if (!session.StartLocalHost())
			{
				Debug.LogError("[Diagnostics] Local host failed: " + session.LastError);
				yield break;
			}
			for (float waited = 0f; waited < 60f; waited += 0.5f)
			{
				yield return new WaitForSecondsRealtime(0.5f);
				if (CampaignSessionDirector.Instance != null && CampaignSessionDirector.Instance.TryStartSelectedCampaign())
				{
					Debug.Log("[Diagnostics] Loaded save copy slot " + slot + (autosaveToCopy ? (" (autosaves to " + file + ").") : " (in memory only)."));
					logSlowFrames = autosaveToCopy;
					yield break;
				}
			}
			Debug.LogError("[Diagnostics] The level never started.");
		}

		private void Update()
		{
			if (logSlowFrames)
			{
				float num = Time.unscaledDeltaTime * 1000f;
				if (num >= 50f)
				{
					Debug.Log($"[Diagnostics] Frame {num:0} ms at {Time.realtimeSinceStartupAsDouble:0.00} s " + $"(collections {GC.CollectionCount(0)}).");
				}
			}
		}
	}
}
