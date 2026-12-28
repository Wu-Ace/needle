using System;
using UnityEngine;

namespace NeedleInAHaystack
{
    internal static class LiveStartupPolicy
    {
        internal static bool LiveLaunch { get; private set; }
        internal static bool LowMemory { get; private set; }
        internal static bool SmokeTest { get; private set; }

        // WDDM can report shared system memory as the adapter budget on integrated GPUs.
        // Do not apply the UHD workaround to Intel Arc cards based on the vendor ID alone.
        internal static bool UseConservativeGraphics(string adapter, int vendorId, int memoryMB, bool live, bool forced)
        {
            if (forced || (live && memoryMB > 0 && memoryMB <= 2048)) return true;
            if (string.IsNullOrEmpty(adapter)) return false;
            bool intel = vendorId == 0x8086 || adapter.IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0;
            return intel && (adapter.IndexOf("UHD", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             adapter.IndexOf("HD Graphics", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Initialize()
        {
            string[] args = Environment.GetCommandLineArgs();
            LiveLaunch = Array.Exists(args, s => s == "--ws-port" || s.StartsWith("--ws-port=", StringComparison.Ordinal));
            SmokeTest = Array.IndexOf(args, "-tiktok-recovery-smoke") >= 0 ||
                        Array.IndexOf(args, "-tiktok-recovery-classic-smoke") >= 0;
            int memory = SystemInfo.graphicsMemorySize;
            string gpu = SystemInfo.graphicsDeviceName;
            LowMemory = UseConservativeGraphics(gpu, SystemInfo.graphicsDeviceVendorID, memory, LiveLaunch,
                Array.IndexOf(args, "-needle-low-vram") >= 0);
            // Select the texture limit before the first art bundles enter memory.
            if (LowMemory && QualitySettings.globalTextureMipmapLimit < 1)
                QualitySettings.globalTextureMipmapLimit = 1;
            if (LiveLaunch || LowMemory)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = 60;
                Debug.Log($"[Startup] live={LiveLaunch} version={Application.version} graphicsMB={memory} lowMemory={LowMemory} api={SystemInfo.graphicsDeviceType} threads={SystemInfo.renderingThreadingMode} cap=60 gpu={gpu} build={Application.buildGUID}");
            }
        }

        internal static void UseFallback()
        {
            LowMemory = true;
            LocalPauseSettingsService.Instance?.ReapplySettings();
        }
    }
}
