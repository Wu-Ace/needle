using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

[InitializeOnLoad]
internal static class SourceReleaseVerificationBuild
{
    static SourceReleaseVerificationBuild() => EditorApplication.update += Check;
    static void Check()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
            EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer) return;
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath,"../../../ChestMachineUI"));
        string trigger = Path.Combine(dir,"title.request");
        if (!File.Exists(trigger)) return;
        File.Move(trigger,Path.Combine(dir,"title.started"));
        try {
            PlayerSettings.productName = "Find That Needle!";
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            var icon=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/NeedleAppIcon.png");
            if(!icon)throw new Exception("Missing icon");
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown,new[]{icon});
            var sizes=PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Standalone);
            if(sizes.Length>0)PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Standalone,sizes.Select(_=>icon).ToArray());
            AssetDatabase.SaveAssets();
            File.WriteAllText(Path.Combine(dir,"settings.txt"),"splash="+PlayerSettings.SplashScreen.show+" unityLogo="+PlayerSettings.SplashScreen.showUnityLogo+" icon="+icon.name);
            var options = new BuildPlayerOptions {
                scenes = EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),
                locationPathName = @"D:\Needle QA\ChestMachineUI\Find That Needle!.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            var report = NeedlePreviewBuild.Run(() => BuildPipeline.BuildPlayer(options));
            File.WriteAllText(Path.Combine(dir,"title-result.txt"),report.summary.result+" options="+report.summary.options+" size="+report.summary.totalSize+" errors="+report.summary.totalErrors);
        } catch(Exception ex) { File.WriteAllText(Path.Combine(dir,"title-result.txt"),ex.ToString()); }
    }
}

