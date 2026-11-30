using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Local repair control and evidence after the legacy dependency migration.
// Does not run without an explicit request file.
[InitializeOnLoad]
public static class RecoveryEditorProbe
{
    static double nextPoll, captureAt;
    static string Root=>Path.GetFullPath(Path.Combine(Application.dataPath,"../Temp/RecoveryEditorProbe"));
    static RecoveryEditorProbe(){EditorApplication.update+=Update;}
    static void Update()
    {
        if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        if(EditorApplication.timeSinceStartup<nextPoll)return;
        nextPoll=EditorApplication.timeSinceStartup+1;
        Directory.CreateDirectory(Root);
        string command=Path.Combine(Root,"editor-command.txt");
        if(File.Exists(command))
        {
            string request=File.ReadAllText(command).Trim();File.Delete(command);
            if(request=="play"){captureAt=EditorApplication.timeSinceStartup+25;EditorApplication.isPlaying=true;}
            if(request=="stop")EditorApplication.isPlaying=false;
            if(request=="refresh")AssetDatabase.Refresh();
            if(request=="close"&&!EditorApplication.isPlaying)EditorApplication.Exit(0);
            if(request=="host"&&EditorApplication.isPlaying)
            {
                var panel=UnityEngine.Object.FindFirstObjectByType<RecoveryGiftPanel>();
                if(panel)panel.StartCoroutine("StartRun");
                captureAt=EditorApplication.timeSinceStartup+35;
            }
            if(request=="capture")captureAt=EditorApplication.timeSinceStartup+1;
        }
        if(captureAt>0&&EditorApplication.timeSinceStartup>=captureAt&&EditorApplication.isPlaying)
        {
            captureAt=0;
            File.WriteAllText(Path.Combine(Root,"editor-play-state.txt"),DateTime.UtcNow.ToString("O")+"\nScene="+SceneManager.GetActiveScene().name+"\nCameras="+Camera.allCamerasCount+"\nCanvas="+UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Length+"\nArt="+RecoveryArt.AssetSummary()+"\nSavePath="+RecoveryIsolation.PersistentDataPath);
            ScreenCapture.CaptureScreenshot(Path.Combine(Root,"editor-play.png"));
        }
    }
}
