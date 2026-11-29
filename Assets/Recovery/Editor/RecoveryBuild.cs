using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
public static class RecoveryBuild
{
    public static void Windows()
    {
        PlayerSettings.companyName="RecoveryWorkspace";
        PlayerSettings.productName="Needle Recovery Local";
        PlayerSettings.allowUnsafeCode=true;
        PlayerSettings.defaultScreenWidth=1280; PlayerSettings.defaultScreenHeight=720;
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        var settings=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
        var input=settings.FindProperty("activeInputHandler"); if(input!=null) {input.intValue=2;settings.ApplyModifiedPropertiesWithoutUndo();}
        AssetDatabase.SaveAssets();
        var scenes=new[]{"Assets/NeedleInAHaystack/Scenes/Bootstrap.unity","Assets/NeedleInAHaystack/Scenes/Lobby.unity","Assets/NeedleInAHaystack/Scenes/NeedleInAHaystack.unity"};
        var output=Path.GetFullPath("../../Builds/OriginalRecovered/NeedleRecovered.exe");
        var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=scenes,locationPathName=output,target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development});
        File.WriteAllText(Path.GetFullPath("../../Evidence/build-result.txt"),result.summary.result+"\nErrors: "+result.summary.totalErrors+"\nWarnings: "+result.summary.totalWarnings);
        EditorApplication.Exit(result.summary.result==BuildResult.Succeeded?0:1);
    }
}
