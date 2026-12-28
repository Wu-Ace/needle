using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

[InitializeOnLoad]
internal static class HotPotatoPreviewBuild
{
    const string Request = "Logs/hot-potato-panel.request";

    static HotPotatoPreviewBuild() => EditorApplication.update += Check;

    static void Check()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode ||
            BuildPipeline.isBuildingPlayer || !File.Exists(Request)) return;
        string output = File.ReadAllText(Request).Trim();
        File.Delete(Request);
        try { BuildTo(output); File.WriteAllText(Request + ".result", "Succeeded"); }
        catch (Exception error) { File.WriteAllText(Request + ".result", error.ToString()); }
    }

    public static void Build() => BuildTo(Environment.GetEnvironmentVariable("NEEDLE_COMBO_BUILD"));

    static void BuildTo(string output)
    {
        var report = NeedlePreviewBuild.Run(() => BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
            locationPathName = output,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
            extraScriptingDefines = new[] { "NEEDLE_GIFT_PANEL" }
        }));
        if (report.summary.result != BuildResult.Succeeded) throw new Exception(report.summary.result.ToString());
    }
}
