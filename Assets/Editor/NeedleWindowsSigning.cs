using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

// Preview builds can use the retail name and BuildOptions.None. Mark them explicitly
// so the signing decision does not depend on the user's choice of output folder.
internal static class NeedlePreviewBuild
{
    public static bool Active { get; private set; }

    public static BuildReport Run(Func<BuildReport> build)
    {
        bool previous = Active;
        Active = true;
        try { return build(); }
        finally { Active = previous; }
    }
}

#if UNITY_EDITOR_WIN
internal sealed class NeedleWindowsSigning : IPostprocessBuildWithReport
{
    // Run after WindowsPlayerFiles, Burst and the rest of the player postprocessors.
    public int callbackOrder => int.MaxValue;

    public void OnPostprocessBuild(BuildReport report)
    {
        var build = report.summary;
        if (build.platform != BuildTarget.StandaloneWindows64 ||
            (build.options & BuildOptions.Development) != 0 ||
            !string.Equals(Path.GetFileName(build.outputPath), "Find That Needle!.exe", StringComparison.OrdinalIgnoreCase) ||
            PlayerSettings.companyName != "RecoveryWorkspace")
            return;

        var directory = Path.GetDirectoryName(Path.GetFullPath(build.outputPath));
        if (NeedlePreviewBuild.Active ||
            Array.IndexOf(Environment.GetCommandLineArgs(), "-needle-unsigned-test") >= 0)
        {
            Debug.Log("[NeedleSigning] Skipping test output " + directory);
            return;
        }
        Sign(directory, true);
    }

    [MenuItem("Tools/Find That Needle!/签名并验证已有 Windows 正式包")]
    private static void Retry()
    {
        var folder = EditorUtility.OpenFolderPanel("选择包含 Find That Needle!.exe 的正式包目录", "", "");
        if (!string.IsNullOrEmpty(folder)) Sign(Path.GetFullPath(folder), false);
    }

    private static void Sign(string directory, bool automatic)
    {
        var script = Path.GetFullPath(Path.Combine(Application.dataPath, "../BuildTools/SignWindows.ps1"));
        if (!File.Exists(script)) throw new BuildFailedException("找不到签名脚本 " + script);
        var start = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
            Arguments = $"-NoProfile -NonInteractive -File \"{script}\" -Directory \"{directory}\" -Sign"
                + (automatic ? " -SkipIfNoCertificate" : ""),
            WorkingDirectory = Path.GetDirectoryName(script),
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        // Unity can inherit PowerShell 7 module paths from a build shell. Load the
        // matching inbox security and certificate providers in Windows PowerShell.
        start.EnvironmentVariables["PSModulePath"] = Path.Combine(Path.GetDirectoryName(start.FileName), "Modules");
        using var process = Process.Start(start);
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(300000))
        {
            using var stop = Process.Start(new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, "taskkill.exe"),
                Arguments = $"/PID {process.Id} /T /F",
                UseShellExecute = false,
                CreateNoWindow = true
            });
            stop.WaitForExit(5000);
            throw new BuildFailedException("Windows 签名超时。请检查 SimplySign Desktop 后重新签名并验证。");
        }
        if (automatic && process.ExitCode == 42)
        {
            Debug.LogWarning("[NeedleSigning] 当前用户未连接 LORKULUP 证书，本次输出未签名。请登录 SimplySign Desktop 后从 Tools/Find That Needle! 补签。\n" + directory);
            return;
        }
        if (process.ExitCode != 0)
            throw new BuildFailedException("Windows 签名或验签失败，请勿发布。\n" + errors.Result + "\n" + output.Result);
        Debug.Log("[NeedleSigning] Windows 签名和时间戳验证通过。\n" + output.Result);
    }
}
#endif
