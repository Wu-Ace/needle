using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

[InitializeOnLoad]
internal static class HayRain30ReleaseOnce
{
    const string Output = @"E:\TT Gaming\needle haystack\Builds\HayRain30-Player-20261201-034514";
    static HayRain30ReleaseOnce() { EditorApplication.update += Run; }
    static void Run()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
        if (File.Exists(Output + "/started.txt")) return;
        EditorApplication.update -= Run;
        File.WriteAllText(Output + "/started.txt", System.DateTime.UtcNow.ToString("O"));
        try {
            var result = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(), Output + "/Windows/Find That Needle!.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
            File.WriteAllText(Output + "/build-result.txt", result.summary.result + " errors=" + result.summary.totalErrors);
        } catch (System.Exception ex) { File.WriteAllText(Output + "/build-result.txt",ex.ToString()); }
    }
}
