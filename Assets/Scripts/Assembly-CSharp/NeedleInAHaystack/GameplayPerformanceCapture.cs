using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NeedleInAHaystack
{
	[DefaultExecutionOrder(32000)]
	public sealed class GameplayPerformanceCapture : MonoBehaviour
	{
		private enum MetricKind
		{
			Count = 0,
			Bytes = 1,
			DurationNanoseconds = 2
		}

		private sealed class RecorderMetric : IDisposable
		{
			private readonly string metricName;

			private readonly MetricKind kind;

			private ProfilerRecorder recorder;

			private double total;

			private long maximum;

			private int samples;

			private int nonZeroSamples;

			public RecorderMetric(string metricName, MetricKind kind, ProfilerRecorder recorder)
			{
				this.metricName = metricName;
				this.kind = kind;
				this.recorder = recorder;
			}

			public void Sample()
			{
				if (recorder.Valid)
				{
					long num = Math.Max(0L, recorder.LastValue);
					total += num;
					maximum = Math.Max(maximum, num);
					samples++;
					if (num > 0)
					{
						nonZeroSamples++;
					}
				}
			}

			public MetricSummary BuildSummary()
			{
				double num = ((kind == MetricKind.DurationNanoseconds) ? 1E-06 : 1.0);
				return new MetricSummary
				{
					name = metricName,
					unit = ((kind == MetricKind.DurationNanoseconds) ? "milliseconds" : ((kind == MetricKind.Bytes) ? "bytes" : "count")),
					average = ((samples > 0) ? (total / (double)samples * num) : 0.0),
					maximum = (double)maximum * num,
					sampleCount = samples,
					nonZeroSampleCount = nonZeroSamples
				};
			}

			public void Dispose()
			{
				recorder.Dispose();
			}
		}

		[Serializable]
		private sealed class CaptureReport
		{
			public string unityVersion;

			public string gameVersion;

			public string scene;

			public string label;

			public string deviceModel;

			public string operatingSystem;

			public string processor;

			public int processorCount;

			public string graphicsDevice;

			public string graphicsApi;

			public int graphicsMemoryMB;

			public int systemMemoryMB;

			public string resolution;

			public string qualityLevel;

			public int targetFrameRate;

			public int vSyncCount;

			public float durationSeconds;

			public int frameCount;

			public DistributionSummary frameMilliseconds;

			public MetricSummary[] metrics;
		}

		[Serializable]
		private sealed class DistributionSummary
		{
			public double minimum;

			public double average;

			public double median;

			public double p95;

			public double p99;

			public double maximum;
		}

		[Serializable]
		private sealed class MetricSummary
		{
			public string name;

			public string unit;

			public double average;

			public double maximum;

			public int sampleCount;

			public int nonZeroSampleCount;
		}

		private const string EnableArgument = "-niah-perf";

		private const string DurationArgument = "-niah-perf-duration";

		private const string WarmupArgument = "-niah-perf-warmup";

		private const string DelayArgument = "-niah-perf-delay";

		private const string LabelArgument = "-niah-perf-label";

		private const string QuitArgument = "-niah-perf-quit";

		private const float DefaultDurationSeconds = 60f;

		private const float DefaultWarmupSeconds = 10f;

		private const int MaximumExpectedFramesPerSecond = 360;

		private readonly List<RecorderMetric> recorderMetrics = new List<RecorderMetric>(24);

		private float[] frameMilliseconds = Array.Empty<float>();

		private int recordedFrameCount;

		private float startDelaySeconds;

		private float warmupSeconds;

		private float durationSeconds;

		private float elapsedSeconds;

		private string label = "capture";

		private string sceneName = string.Empty;

		private bool quitWhenComplete;

		private bool recordingStarted;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void InstallFromCommandLine()
		{
			string[] commandLineArgs = Environment.GetCommandLineArgs();
			if (ContainsArgument(commandLineArgs, "-niah-perf") && !(UnityEngine.Object.FindFirstObjectByType<GameplayPerformanceCapture>() != null))
			{
				GameObject obj = new GameObject("Gameplay Performance Capture")
				{
					hideFlags = HideFlags.HideAndDontSave
				};
				UnityEngine.Object.DontDestroyOnLoad(obj);
				obj.AddComponent<GameplayPerformanceCapture>().Configure(commandLineArgs);
			}
		}

		private void Configure(string[] arguments)
		{
			durationSeconds = ReadFloatArgument(arguments, "-niah-perf-duration", 60f, 1f, 900f);
			warmupSeconds = ReadFloatArgument(arguments, "-niah-perf-warmup", 10f, 0f, 300f);
			startDelaySeconds = ReadFloatArgument(arguments, "-niah-perf-delay", 0f, 0f, 900f);
			label = SanitizeFileSegment(ReadStringArgument(arguments, "-niah-perf-label", "capture"));
			quitWhenComplete = ContainsArgument(arguments, "-niah-perf-quit");
			int num = Mathf.Clamp(Mathf.CeilToInt(durationSeconds * 360f), 360, 324000);
			frameMilliseconds = new float[num];
			Scene activeScene = SceneManager.GetActiveScene();
			sceneName = (string.IsNullOrWhiteSpace(activeScene.name) ? "UnknownScene" : activeScene.name);
			CreateRecorders();
			Debug.Log($"[Performance] Capture armed: label={label}, delay={startDelaySeconds:0.##}s, " + $"warmup={warmupSeconds:0.##}s, duration={durationSeconds:0.##}s.", this);
		}

		private void Update()
		{
			elapsedSeconds += Time.unscaledDeltaTime;
			if (elapsedSeconds < startDelaySeconds + warmupSeconds)
			{
				return;
			}
			if (!recordingStarted)
			{
				recordingStarted = true;
				Scene activeScene = SceneManager.GetActiveScene();
				sceneName = (string.IsNullOrWhiteSpace(activeScene.name) ? "UnknownScene" : activeScene.name);
				Debug.Log("[Performance] Recording " + label + " in " + sceneName + ".", this);
			}
			if (recordedFrameCount < frameMilliseconds.Length)
			{
				frameMilliseconds[recordedFrameCount++] = Time.unscaledDeltaTime * 1000f;
				for (int i = 0; i < recorderMetrics.Count; i++)
				{
					recorderMetrics[i].Sample();
				}
			}
			if (elapsedSeconds - startDelaySeconds - warmupSeconds >= durationSeconds || recordedFrameCount >= frameMilliseconds.Length)
			{
				CompleteCapture();
			}
		}

		private void OnDestroy()
		{
			DisposeRecorders();
		}

		private void CreateRecorders()
		{
			AddRecorder(ProfilerCategory.Internal, "Main Thread", MetricKind.DurationNanoseconds);
			AddRecorder(ProfilerCategory.Internal, "Render Thread", MetricKind.DurationNanoseconds);
			AddRecorder(ProfilerCategory.Render, "GPU Frame Time", MetricKind.DurationNanoseconds);
			AddRecorder(ProfilerCategory.Memory, "GC.Alloc", MetricKind.Bytes);
			AddRecorder(ProfilerCategory.Render, "Draw Calls Count", MetricKind.Count);
			AddRecorder(ProfilerCategory.Render, "SetPass Calls Count", MetricKind.Count);
			AddRecorder(ProfilerCategory.Render, "Batches Count", MetricKind.Count);
			AddRecorder(ProfilerCategory.Render, "Triangles Count", MetricKind.Count);
			AddRecorder(ProfilerCategory.Render, "Vertices Count", MetricKind.Count);
			AddRecorder(ProfilerCategory.Scripts, "Needle.Hay.DomeWindow", MetricKind.DurationNanoseconds);
			AddRecorder(ProfilerCategory.Scripts, "Needle.Hay.DomeDrawSubmit", MetricKind.DurationNanoseconds);
			AddRecorder(ProfilerCategory.Scripts, "Needle.Hay.ColliderRebuild", MetricKind.DurationNanoseconds);
			AddRecorder(ProfilerCategory.Scripts, "Needle.Hay.VacuumTick", MetricKind.DurationNanoseconds);
			AddRecorder(ProfilerCategory.Scripts, "Needle.Hay.VacuumAim", MetricKind.DurationNanoseconds);
			AddRecorder(ProfilerCategory.Scripts, "Needle.Hay.VacuumExcavation", MetricKind.DurationNanoseconds);
			AddRecorder(ProfilerCategory.Scripts, "Needle.Hay.VacuumStorage", MetricKind.DurationNanoseconds);
			AddRecorder(ProfilerCategory.Scripts, "Needle.Hay.PhysicalCollection", MetricKind.DurationNanoseconds);
			AddRecorder(ProfilerCategory.Scripts, "Needle.Hay.GpuStateUpload", MetricKind.DurationNanoseconds);
			AddRecorder(ProfilerCategory.Scripts, "Needle.Hay.VisibilitySubmit", MetricKind.DurationNanoseconds);
			AddRecorder(ProfilerCategory.Scripts, "Needle.Hay.VacuumUnload", MetricKind.DurationNanoseconds);
			AddRecorder(ProfilerCategory.Scripts, "Needle.Nature.GrassFootprints", MetricKind.DurationNanoseconds);
			AddRecorder(ProfilerCategory.Scripts, "Needle.Nature.CullAndSubmit", MetricKind.DurationNanoseconds);
			AddRecorder(ProfilerCategory.Scripts, "Needle.Physics.StackLoadSolve", MetricKind.DurationNanoseconds);
			AddRecorder(ProfilerCategory.Scripts, "Needle.Weather.TornadoForces", MetricKind.DurationNanoseconds);
			AddRecorder(ProfilerCategory.Scripts, "Needle.Weather.OutdoorWindPhysics", MetricKind.DurationNanoseconds);
			AddRecorder(ProfilerCategory.Scripts, "Needle.Weather.AtmospherePresentation", MetricKind.DurationNanoseconds);
		}

		private void AddRecorder(ProfilerCategory category, string markerName, MetricKind kind)
		{
			try
			{
				ProfilerRecorder recorder = ProfilerRecorder.StartNew(category, markerName);
				if (recorder.Valid)
				{
					recorderMetrics.Add(new RecorderMetric(markerName, kind, recorder));
				}
				else
				{
					recorder.Dispose();
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[Performance] Profiler marker '" + markerName + "' is unavailable: " + ex.Message, this);
			}
		}

		private void CompleteCapture()
		{
			base.enabled = false;
			CaptureReport captureReport = BuildReport();
			string text = Path.Combine(global::RecoveryIsolation.PersistentDataPath, "PerformanceCaptures");
			Directory.CreateDirectory(text);
			string text2 = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
			string path = text2 + "_" + SanitizeFileSegment(sceneName) + "_" + label + ".json";
			string text3 = Path.Combine(text, path);
			File.WriteAllText(text3, JsonUtility.ToJson(captureReport, prettyPrint: true));
			Debug.Log($"[Performance] Capture complete: {recordedFrameCount} frames, " + $"median {captureReport.frameMilliseconds.median:0.###} ms, " + $"p95 {captureReport.frameMilliseconds.p95:0.###} ms, " + $"p99 {captureReport.frameMilliseconds.p99:0.###} ms. Report: {text3}", this);
			DisposeRecorders();
			if (quitWhenComplete)
			{
				Application.Quit();
			}
			else
			{
				UnityEngine.Object.Destroy(base.gameObject);
			}
		}

		private CaptureReport BuildReport()
		{
			MetricSummary[] array = new MetricSummary[recorderMetrics.Count];
			for (int i = 0; i < recorderMetrics.Count; i++)
			{
				array[i] = recorderMetrics[i].BuildSummary();
			}
			return new CaptureReport
			{
				unityVersion = Application.unityVersion,
				gameVersion = Application.version,
				scene = sceneName,
				label = label,
				deviceModel = SystemInfo.deviceModel,
				operatingSystem = SystemInfo.operatingSystem,
				processor = SystemInfo.processorType,
				processorCount = SystemInfo.processorCount,
				graphicsDevice = SystemInfo.graphicsDeviceName,
				graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
				graphicsMemoryMB = SystemInfo.graphicsMemorySize,
				systemMemoryMB = SystemInfo.systemMemorySize,
				resolution = $"{Screen.width}x{Screen.height}",
				qualityLevel = QualitySettings.names[QualitySettings.GetQualityLevel()],
				targetFrameRate = Application.targetFrameRate,
				vSyncCount = QualitySettings.vSyncCount,
				durationSeconds = durationSeconds,
				frameCount = recordedFrameCount,
				frameMilliseconds = SummarizeFrames(),
				metrics = array
			};
		}

		private DistributionSummary SummarizeFrames()
		{
			if (recordedFrameCount <= 0)
			{
				return new DistributionSummary();
			}
			float[] array = new float[recordedFrameCount];
			Array.Copy(frameMilliseconds, array, recordedFrameCount);
			Array.Sort(array);
			double num = 0.0;
			for (int i = 0; i < array.Length; i++)
			{
				num += (double)array[i];
			}
			return new DistributionSummary
			{
				minimum = array[0],
				average = num / (double)array.Length,
				median = Percentile(array, 0.5f),
				p95 = Percentile(array, 0.95f),
				p99 = Percentile(array, 0.99f),
				maximum = array[^1]
			};
		}

		private static float Percentile(float[] sorted, float percentile)
		{
			if (sorted == null || sorted.Length == 0)
			{
				return 0f;
			}
			int num = Mathf.Clamp(Mathf.CeilToInt((float)sorted.Length * Mathf.Clamp01(percentile)) - 1, 0, sorted.Length - 1);
			return sorted[num];
		}

		private void DisposeRecorders()
		{
			for (int i = 0; i < recorderMetrics.Count; i++)
			{
				recorderMetrics[i].Dispose();
			}
			recorderMetrics.Clear();
		}

		private static bool ContainsArgument(string[] arguments, string wanted)
		{
			int num = 0;
			while (arguments != null && num < arguments.Length)
			{
				if (string.Equals(arguments[num], wanted, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
				num++;
			}
			return false;
		}

		private static string ReadStringArgument(string[] arguments, string key, string fallback)
		{
			int num = 0;
			while (arguments != null && num + 1 < arguments.Length)
			{
				if (string.Equals(arguments[num], key, StringComparison.OrdinalIgnoreCase))
				{
					if (!string.IsNullOrWhiteSpace(arguments[num + 1]))
					{
						return arguments[num + 1];
					}
					return fallback;
				}
				num++;
			}
			return fallback;
		}

		private static float ReadFloatArgument(string[] arguments, string key, float fallback, float minimum, float maximum)
		{
			if (!float.TryParse(ReadStringArgument(arguments, key, fallback.ToString(CultureInfo.InvariantCulture)), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
			{
				return fallback;
			}
			return Mathf.Clamp(result, minimum, maximum);
		}

		private static string SanitizeFileSegment(string value)
		{
			if (string.IsNullOrWhiteSpace(value))
			{
				return "capture";
			}
			char[] invalidFileNameChars = Path.GetInvalidFileNameChars();
			char[] array = value.Trim().ToCharArray();
			for (int i = 0; i < array.Length; i++)
			{
				for (int j = 0; j < invalidFileNameChars.Length; j++)
				{
					if (array[i] == invalidFileNameChars[j])
					{
						array[i] = '_';
						break;
					}
				}
			}
			return new string(array);
		}
	}
}
