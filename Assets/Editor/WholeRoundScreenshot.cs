using System;
using System.IO;
using System.Reflection;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
[InitializeOnLoad] static class WholeRoundScreenshot {
 const BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 const string key="WholeRoundCapture", prefs="Blindbox.CompletedModels.v1";
 static int step; static double at;
 static WholeRoundScreenshot(){EditorApplication.update+=Tick; EditorApplication.update+=()=>{if(!File.Exists("Logs/whole-round-go"))return;if(EditorApplication.isPlaying){EditorApplication.isPlaying=false;return;}if(EditorApplication.isPlayingOrWillChangePlaymode)return;File.Delete("Logs/whole-round-go");Run();};}
 public static void Run(){ step=0; at=EditorApplication.timeSinceStartup;
 SessionState.SetBool(key,true);
 EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/NeedleInAHaystack/Scenes/Bootstrap.unity");
 EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
 EditorApplication.isPlaying=true;
 }
 static void Tick(){if(!SessionState.GetBool(key,false)||!EditorApplication.isPlaying)return;
 try{
 var now=EditorApplication.timeSinceStartup; if(Time.frameCount%120==0)System.IO.File.AppendAllText("Logs/whole-round-status.txt",step+" "+Time.frameCount+" "+UnityEngine.SceneManagement.SceneManager.GetActiveScene().name+"\n");
 if(step==0){var hud=UnityEngine.Object.FindFirstObjectByType<ProductionCanvasHud>(FindObjectsInactive.Include);if((!hud || !ShaderWarmupGate.IsReady) && now-at>20){at=now;UnityEngine.SceneManagement.SceneManager.LoadScene("Bootstrap");return;} if(!hud||!ShaderWarmupGate.IsReady||UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Lobby")return;
 typeof(ProductionCanvasHud).GetMethod((int)typeof(ProductionCanvasHud).GetMethod("FindContinueCampaignSlot",F).Invoke(hud,null)<0?"StartDefaultCampaignConfirmed":"ContinueDefaultCampaign",F).Invoke(hud,null);step++;at=now;return;}
 var d=HaystackDirector.ActiveLocalDirector;var p=UnityEngine.Object.FindFirstObjectByType<PhysicsPlayerController>();
 if(!d||!p||!d.IsSpawned||!d.GetComponent<RecoveryBlindbox>()||now-at<6)return;
 if(step==1){var t=d.GetType();SessionState.SetString(key+"lang",GameLocalization.CurrentCode);GameLocalization.SetLanguage("zh-Hans");
 SessionState.SetBool(key+"had",PlayerPrefs.HasKey(prefs));SessionState.SetString(key+"old",PlayerPrefs.GetString(prefs));
 t.GetField("farmChestNeedlesFound",F).SetValue(d,15);
 t.GetMethod("ShowClearingResult",F).Invoke(d,new object[]{p});
 Debug.Log("Capture result strip="+(GameObject.Find("Round blindbox")!=null));step++;at=now;return;}
 if(step==2){ScreenCapture.CaptureScreenshot(Path.GetFullPath("../../../design/SOURCEPUBLISH-整局结算-实机.png"));step++;at=now;return;}
 if(step==3){if(SessionState.GetBool(key+"had",false))PlayerPrefs.SetString(prefs,SessionState.GetString(key+"old",""));else PlayerPrefs.DeleteKey(prefs);
 PlayerPrefs.Save();GameLocalization.SetLanguage(SessionState.GetString(key+"lang","en"));SessionState.SetBool(key,false);EditorSceneManager.playModeStartScene=null;EditorApplication.isPlaying=false;}
 }catch(Exception e){Debug.LogException(e);SessionState.SetBool(key,false);EditorSceneManager.playModeStartScene=null;EditorApplication.isPlaying=false;}
 }
}
