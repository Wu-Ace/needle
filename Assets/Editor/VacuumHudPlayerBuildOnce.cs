using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
[InitializeOnLoad]
internal static class VacuumHudPlayerBuildOnce
{
    const string Root = @"E:\TT Gaming\needle haystack\Builds\UnityRelease-1.1.20";
    static VacuumHudPlayerBuildOnce() { EditorApplication.update += Run; }
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer || File.Exists(Root + "/started")) return;
        File.WriteAllText(Root + "/started", System.DateTime.Now.ToString("O"));
        try {
            PlayerSettings.bundleVersion = "1.1.20";
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var result = BuildPipeline.BuildPlayer(scenes, Root + "/Windows/Find That Needle!.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
            File.WriteAllText(Root + "/result", result.summary.result + " errors=" + result.summary.totalErrors);
        } catch (System.Exception error) { File.WriteAllText(Root + "/result", error.ToString()); }
    }
}
