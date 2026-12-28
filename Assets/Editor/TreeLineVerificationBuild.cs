using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
[InitializeOnLoad]
internal static class TreeLineVerificationBuild
{
    static TreeLineVerificationBuild() => EditorApplication.update += Check;
    static void Check()
    {
        if (!File.Exists("Logs/TreeLine.request") || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
        File.Delete("Logs/TreeLine.request");
        try {
            var result = NeedlePreviewBuild.Run(() => BuildPipeline.BuildPlayer(EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),
                "Logs/TreeLinePlayer/Find That Needle!.exe", BuildTarget.StandaloneWindows64, BuildOptions.None));
            File.WriteAllText("Logs/TreeLine.result",result.summary.result.ToString());
        } catch(System.Exception e) {File.WriteAllText("Logs/TreeLine.result",e.ToString());}
    }
}
