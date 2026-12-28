using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;

[InitializeOnLoad] static class HayEnemyEditorProbe {
 const string Key="HayEnemyEditorProbe";
 static bool started,walk,heavy,feed,charge,recover;
 static int samples;
 static double since;
 static HayEnemyEditorProbe(){if(System.IO.File.Exists("Temp/HayEnemyProbe.restart")){SessionState.SetBool(Key,false);System.IO.File.Delete("Temp/HayEnemyProbe.restart");}EditorApplication.update+=Check;}
 public static void Run(){
 EditorSceneManager.OpenScene(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("Bootstrap t:Scene")[0]));
 SessionState.SetBool(Key,true); EditorApplication.isPlaying=true;
 }
 static void Check(){if(!SessionState.GetBool(Key,false)){if(System.IO.File.Exists("Temp/HayEnemyProbe.start") && !EditorApplication.isCompiling && !EditorApplication.isUpdating){System.IO.File.Delete("Temp/HayEnemyProbe.start");if(EditorApplication.isPlaying)SessionState.SetBool(Key,true);else Run();}return;}if(!EditorApplication.isPlaying)return;
 try{
 if(since==0)since=EditorApplication.timeSinceStartup;
 if(EditorApplication.timeSinceStartup-since>150)throw new Exception($"timeout samples={samples} walk={walk} heavy={heavy} feed={feed} charge={charge} recover={recover}");
 var hud=UnityEngine.Object.FindFirstObjectByType<ProductionCanvasHud>();
 if(!started&&hud&&ShaderWarmupGate.IsReady&&UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Lobby"){
 started=true;typeof(ProductionCanvasHud).GetMethod("StartDefaultCampaignConfirmed",(BindingFlags)36).Invoke(hud,null);}
 var sys=UnityEngine.Object.FindFirstObjectByType<HayEnemies>();if(!sys)return;
 var list=(IList)typeof(HayEnemies).GetField("enemies",(BindingFlags)36).GetValue(sys);
 if(list.Count!=60)return;
 var director=HaystackDirector.ActiveLocalDirector;if(!director)return;
 int h=-1,r=-1;for(int n=0;n<list.Count;n++){if((bool)list[n].GetType().GetField("large").GetValue(list[n]))h=n;else r=n;}
 if(h<0 || r<0)throw new Exception("Spawn roll did not include both types; rerun this probe.");
 foreach(int i in new[]{0,1}){var e=list[i==0?h:r];object F(string n)=>e.GetType().GetField(n).GetValue(e);
 var t=(Transform)F("root");var state=F("phase").ToString(); var track=(float[])F("walk");
 if(samples==0)Debug.Log($"HAYPROBE {t.name} walkDistance={track[track.Length-1]}");
 if(!(i==0?heavy:walk) && state=="Approach" && (float)F("gaitTime")>.02f && track[track.Length-1]>.01f){
 var c=director.DomeCenterWorld;t.position=c+(t.position-c).normalized*(director.DomeRadius+(i==0?3.175f:1)+.02f);
 if(i==0)heavy=true;else walk=true;}
 if(i==0&&state=="Feed")feed=true;
 if(i==1&&state=="Charge")charge=true;
 if(i==1&&state=="Recover")recover=true;
 }samples++;Time.timeScale=3;if(samples%30==1)System.IO.File.WriteAllText("Logs/HayEnemyProgress.txt",$"{samples} walk={walk} heavy={heavy} feed={feed} charge={charge} recover={recover}");
 if(heavy&&walk&&feed&&charge&&recover){Debug.Log("HAYPROBE PASS 60 enemies; both walked; heavy feeding; runner charged and recovered");SessionState.SetBool(Key,false);System.IO.File.WriteAllText("Logs/HayEnemyPlayResult.txt","PASS; both walk; heavy feed; runner charge and recover");EditorApplication.isPlaying=false;}
 }catch(Exception ex){Debug.LogError("HAYPROBE FAIL "+ex);SessionState.SetBool(Key,false);System.IO.File.WriteAllText("Logs/HayEnemyPlayResult.txt","FAIL "+ex);EditorApplication.isPlaying=false;}
 }
}




 

