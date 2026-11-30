using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

internal sealed class WindowsPlayerFiles : IPostprocessBuildWithReport
{
    public int callbackOrder => 100;
    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.StandaloneWindows64) return;
        string source = Directory.GetParent(Application.dataPath).FullName;
        string output = Path.GetDirectoryName(report.summary.outputPath);
        string[] files = {
            "ASSET_CREDITS.html", "cleared-shaders", "ClearingSettings.json", "hay-letter-tint", "hole-core",
            "independent-farm-sky", "live-audio", "OpenAssetCredits.cmd", "quick-effects", "replacement-art",
            "saturated-farm-sky", "Sketchfab-attributions.txt", "StartGame.cmd", "supplier-art",
            "THIRD_PARTY_NOTICES.md", "ThirdPartyNotices-ToonHand.md", "VERSION.txt"
        };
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
