using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class BlindboxAcceptanceBuild
{
    public static void Run()
    {
        string original = PlayerSettings.productName;
        try
        {
            PlayerSettings.productName = "Needle Blindbox QA 20261204";
            var output = Path.GetFullPath("../../../Evidence/BlindboxAcceptance/Windows/Needle Blindbox QA.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var result = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(), output, BuildTarget.StandaloneWindows64, BuildOptions.None);
            if (result.summary.result != BuildResult.Succeeded) throw new Exception(result.summary.result.ToString());
        }
        finally { PlayerSettings.productName = original; }
    }
}
