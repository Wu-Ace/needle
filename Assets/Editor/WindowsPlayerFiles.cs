using System.IO;
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

internal sealed class WindowsPlayerFiles : IPreprocessBuildWithReport, IPostprocessBuildWithReport
{
    public int callbackOrder => 100;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.StandaloneWindows64) return;
        // Keep the editor tools installed without shipping their native bridges.
        foreach (var plugin in PluginImporter.GetAllImporters())
        {
            string path = plugin.assetPath;
            if (path.StartsWith("Packages/cn.tuanjie.codely.bridge/", StringComparison.OrdinalIgnoreCase))
                plugin.SetIncludeInBuildDelegate(_ => false);
#if APP_UI_EDITOR_ONLY
            // The managed App UI runtime is excluded by this define, but the native DLL is preloaded.
            if (path.StartsWith("Packages/com.unity.dt.app-ui/", StringComparison.OrdinalIgnoreCase) &&
                path.EndsWith("/AppUINativePlugin.dll", StringComparison.OrdinalIgnoreCase))
                plugin.SetIncludeInBuildDelegate(_ => false);
#endif
        }
    }

    // Batch build into a fresh directory so an old player cannot contribute stale plugins.
    public static void BuildRelease()
    {
        string output = Environment.GetEnvironmentVariable("NEEDLE_WINDOWS_OUTPUT");
        if (string.IsNullOrWhiteSpace(output) || !Path.IsPathRooted(output) || Directory.Exists(output))
            throw new BuildFailedException("NEEDLE_WINDOWS_OUTPUT must name a new absolute directory.");
        if (PlayerSettings.graphicsJobs ||
            PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64) ||
            !PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneWindows64)
                .SequenceEqual(new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 }))
            throw new BuildFailedException("The Windows release requires D3D11 with Graphics Jobs disabled.");
        Directory.CreateDirectory(output);
        var build = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            Path.Combine(output, "Find That Needle!.exe"), BuildTarget.StandaloneWindows64, BuildOptions.None);
        if (build.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException("Windows player build failed: " + build.summary.result);
    }

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.StandaloneWindows64) return;
        string source = Directory.GetParent(Application.dataPath).FullName;
        string output = Path.GetDirectoryName(report.summary.outputPath);
        string[] files = {
            "ASSET_CREDITS.html", "cleared-shaders", "ClearingSettings.json", "hay-letter-tint", "hole-core",
            "independent-farm-sky", "live-audio", "OpenAssetCredits.cmd", "quick-effects", "replacement-art",
            "saturated-farm-sky", "Sketchfab-attributions.txt", "StartGame.cmd", "supplier-art",
            "THIRD_PARTY_NOTICES.md", "ThirdPartyNotices-ToonHand.md"
        };
        File.WriteAllText(Path.Combine(output, "VERSION.txt"), PlayerSettings.bundleVersion + Environment.NewLine);
        string data = Path.Combine(output, Path.GetFileNameWithoutExtension(report.summary.outputPath) + "_Data");
        if (!PlayerSettings.graphicsJobs && (report.summary.options & BuildOptions.Development) == 0)
        {
            // 6000.3 can still emit SplitThreading (6) even with Graphics Jobs disabled.
            string boot = Path.Combine(data, "boot.config");
            var entries = File.ReadAllLines(boot).Where(line =>
                !line.StartsWith("gfx-threading-mode=", StringComparison.Ordinal) &&
                !line.StartsWith("gfx-enable-gfx-jobs=", StringComparison.Ordinal)).ToList();
            entries.Add("gfx-threading-mode=" + (int)UnityEngine.Rendering.RenderingThreadingMode.MultiThreaded);
            File.WriteAllLines(boot, entries);
        }
        // Unity Services auto-registers Vivox even without a configured voice endpoint.
        // The game's own audio input uses MetaVoiceChat and does not need that provider.
        foreach (string name in new[] { "datachannel.dll", "NativeWindowBridge.dll", "Unity.Services.Vivox.dll" })
            if (Directory.EnumerateFiles(data, name, SearchOption.AllDirectories).Any())
                throw new BuildFailedException("Excluded plugin found in player: " + name + ". Rebuild into an empty directory.");
        foreach (string file in files)
            File.Copy(Path.Combine(source, file), Path.Combine(output, file), true);
        foreach (string folder in new[] { "ReplacementPayload", "Tools" })
            foreach (string path in Directory.GetFiles(Path.Combine(source, folder), "*", SearchOption.AllDirectories))
            {
                string destination = Path.Combine(output, path.Substring(source.Length + 1));
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Copy(path, destination, true);
            }
    }
}
