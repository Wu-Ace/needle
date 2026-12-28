using UnityEditor;
using UnityEngine;
using System.IO;
using UnityEngine.SceneManagement;
[InitializeOnLoad]
static class GiftFilmCaptureProbe
{
    const string root="Temp/RecoveryEditorProbe/";
    static bool host,sent;
    static int count,frame;
    static GiftFilmCaptureProbe(){EditorApplication.update+=Tick;}
    static void Tick(){
        if(!File.Exists(root+"film.run") || EditorApplication.isCompiling || EditorApplication.isUpdating)return;
        if(!EditorApplication.isPlayingOrWillChangePlaymode){UnityEditor.SceneManagement.EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/NeedleInAHaystack/Scenes/Bootstrap.unity");EditorApplication.isPlaying=true;return;}
        if(!EditorApplication.isPlaying || frame==Time.frameCount)return;
        frame=Time.frameCount;
        var panel=Object.FindFirstObjectByType<RecoveryGiftPanel>();
        if(frame%20==0) File.WriteAllText(root+"film.state",SceneManager.GetActiveScene().name+" "+host+" "+sent+" "+count+" "+(panel?typeof(RecoveryGiftPanel).GetField("status",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)?.GetValue(panel):"no panel")); if(!panel)return;
        if(SceneManager.GetActiveScene().name=="Lobby"){if(!host){host=true;panel.StartCoroutine("StartRun");}return;}
        if(!sent){if(Time.timeSinceLevelLoad<8 || !(bool)typeof(RecoveryGiftPanel).GetMethod("HasLocalPlayer",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static).Invoke(null,null))return;sent=panel.Trigger(File.ReadAllText(root+"film.run").Trim(),"{\"viewer_name\":\"Film UI Check\"}");return;}
        if(!GameObject.Find("Hay Rain full screen"))return; if(++count==12 || count==35 || count==70 || count==100)ScreenCapture.CaptureScreenshot(Path.GetFullPath(root+"film-"+count+".png"));
        if(count>=110){File.Delete(root+"film.run");EditorApplication.isPlaying=false;}
    }
}
