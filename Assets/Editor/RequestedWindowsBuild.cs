using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

[InitializeOnLoad]
internal static class RequestedWindowsBuild
{
    static RequestedWindowsBuild() => EditorApplication.update += Check;

    private static void Check()
    {
        string request = Path.Combine(Root, "build.request");
        if (!File.Exists(request) || EditorApplication.isCompiling || EditorApplication.isUpdating ||
            EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
        File.Move(request, Path.Combine(Root, "build.started"));
        try { Run(); }
        catch (Exception error) { File.WriteAllText(Path.Combine(Root, "build-result.txt"), error.ToString()); }
    }

    public static void Run()
    {
        string root = Root;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
            locationPathName = Path.Combine(root, "Windows", "Find That Needle!.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        File.WriteAllText(Path.Combine(root, "build-result.txt"),
            $"Result={report.summary.result}, Errors={report.summary.totalErrors}, Warnings={report.summary.totalWarnings}, Bytes={report.summary.totalSize}");

    }
    private const string Root = @"E:\TT Gaming\needle haystack\Builds\UnityRelease-1.1.22-20261202-220528";
}

