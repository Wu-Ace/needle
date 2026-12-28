using System;
using System.Collections;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;

namespace NeedleInAHaystack
{
	public static class ShaderWarmupGate
	{
		private const string ResourceFolder = "ShaderWarmup";

		private static ShaderVariantCollection[] loadedCollections = Array.Empty<ShaderVariantCollection>();

		public static bool IsReady { get; private set; }

		public static bool IsWarming { get; private set; }

		public static bool HasFailed { get; private set; }

		public static bool IsRequired { get; private set; }

		public static bool ShouldBlockReveal
		{
			get
			{
				if (IsRequired)
				{
					return !IsReady;
				}
				return false;
			}
		}

		public static string FailureReason { get; private set; } = string.Empty;

		public static double LastWarmupMilliseconds { get; private set; }

		public static int LastWarmedShaderCount { get; private set; }

		public static int LastWarmedVariantCount { get; private set; }

		public static event Action StateChanged;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			IsReady = false;
			IsWarming = false;
			HasFailed = false;
			IsRequired = false;
			FailureReason = string.Empty;
			LastWarmupMilliseconds = 0.0;
			LastWarmedShaderCount = 0;
			LastWarmedVariantCount = 0;
			loadedCollections = Array.Empty<ShaderVariantCollection>();
			StateChanged = null;
		}

		public static void BeginBarrier()
		{
			if (!IsRequired)
			{
				IsRequired = true;
				StateChanged?.Invoke();
			}
		}

		public static IEnumerator WarmUpRequiredShaders()
		{
			if (IsReady)
			{
				yield break;
			}
			if (IsWarming)
			{
				while (IsWarming)
				{
					yield return null;
				}
				yield break;
			}
			BeginBarrier();
			if (LiveStartupPolicy.LowMemory)
			{
				// Leave shader creation to the renderer as each variant is first used.
				IsReady = true;
				UnityEngine.Debug.Log("[ShaderWarmupGate] Low memory mode: using on-demand shaders.");
				StateChanged?.Invoke();
				yield break;
			}
			IsWarming = true;
			HasFailed = false;
			FailureReason = string.Empty;
			LastWarmedShaderCount = 0;
			LastWarmedVariantCount = 0;
			StateChanged?.Invoke();
			Stopwatch timer = Stopwatch.StartNew();
			bool headless = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;
			Exception failure = null;
			try
			{
				loadedCollections = (headless ? Array.Empty<ShaderVariantCollection>() : Resources.LoadAll<ShaderVariantCollection>("ShaderWarmup"));
				if (loadedCollections.Length == 0 && !headless)
				{
					throw new InvalidOperationException("No project shader collection was found. Run the asset pass before play or build.");
				}
			}
			catch (Exception ex)
			{
				failure = ex;
			}
			int index = 0;
			while (failure == null && index < loadedCollections.Length)
			{
				ShaderVariantCollection collection = loadedCollections[index];
				if (!(collection == null) && collection.variantCount > 0)
				{
					LastWarmedShaderCount += collection.shaderCount;
					LastWarmedVariantCount += collection.variantCount;
					while (!collection.isWarmedUp)
					{
						try
						{
							if (LiveStartupPolicy.LiveLaunch && timer.ElapsedMilliseconds >= 8000)
							{
								failure = new TimeoutException("Shader warmup exceeded the live startup budget.");
								break;
							}
							collection.WarmUpProgressively(32);
						}
						catch (Exception ex2)
						{
							failure = ex2;
							break;
						}
						if (!collection.isWarmedUp)
						{
							yield return null;
						}
					}
				}
				index++;
			}
			if (failure == null && !headless && LastWarmedVariantCount <= 0)
			{
				failure = new InvalidOperationException("Project shader collections were present but contained no variants.");
			}
			if (failure == null && !headless)
			{
				try
				{
					GL.Flush();
				}
				catch (Exception ex3)
				{
					failure = ex3;
				}
			}
			timer.Stop();
			LastWarmupMilliseconds = timer.Elapsed.TotalMilliseconds;
			IsWarming = false;
			if (failure == null)
			{
				IsReady = true;
				UnityEngine.Debug.Log($"[ShaderWarmupGate] Warmed {LastWarmedVariantCount} project variants " + $"across {LastWarmedShaderCount} shaders in " + $"{LastWarmupMilliseconds:0} ms before scene reveal.");
			}
			else
			{
				HasFailed = true;
				FailureReason = failure.Message;
				if (LiveStartupPolicy.LiveLaunch)
				{
					loadedCollections = Array.Empty<ShaderVariantCollection>();
					IsReady = true;
					UnityEngine.Debug.LogWarning($"[ShaderWarmupGate] Using low quality and on-demand shaders: {FailureReason}");
					LiveStartupPolicy.UseFallback();
				}
				else
				{
					UnityEngine.Debug.LogError($"[ShaderWarmupGate] Startup shader preparation failed. {FailureReason}\n{failure}");
				}
			}
			StateChanged?.Invoke();
		}
	}
}
