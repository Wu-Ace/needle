#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine.UI;
[InitializeOnLoad] static class ClearTimingTrial {
 const string dir="Logs/ClearTimingTrial", flag="ClearTimingTrial.Run";
 static double debugAt;
 static int holdStart, releaseCount;
 static int comboSeen;
 static bool movementChecked;
 static int stage,slot; static double at,start; static PhysicsPlayerController owner;
 static BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static ClearTimingTrial(){EditorApplication.update+=Update;}
 static Quaternion firstLeg;static bool haveLeg;static float legDelta;
 static bool LegMoved(KayKnightTrial k){
 var leg=k.Hand.GetComponentsInParent<Transform>().First(t=>t.name=="KayKit Knight").GetComponentsInChildren<Transform>().First(t=>t.name.Replace("_",".").ToLowerInvariant()=="upperleg.l"&&t.IsChildOf(k.Hand.root)&&t.GetComponentInParent<KayKnightTrial>()==k);
 if(!haveLeg){firstLeg=leg.localRotation;haveLeg=true;}
 legDelta=Mathf.Max(legDelta,Quaternion.Angle(firstLeg,leg.localRotation));return legDelta>5;
 }
 static void Go(int s){haveLeg=false;legDelta=0;stage=s;at=EditorApplication.timeSinceStartup;File.AppendAllText(dir+"/run.txt","stage "+s+" slot "+slot+"\n");}
 static void Panel(){var panel=UnityEngine.Object.FindFirstObjectByType<RecoveryGiftPanel>();typeof(RecoveryGiftPanel).GetMethod("SetOpen",flags).Invoke(panel,new object[]{true});}
 static void Click(string name){var b=GameObject.Find(name)?.GetComponent<Button>();if(!b||!b.interactable)throw new Exception("Missing button "+name);b.onClick.Invoke();}
 static void MouseState(bool down){var m=new MouseState(); if(down)m=m.WithButton(MouseButton.Left); InputSystem.QueueStateEvent(Mouse.current,m);}
 static void End(string msg){File.AppendAllText(dir+"/run.txt",msg+"\n");SessionState.EraseBool(flag);EditorApplication.isPlaying=false;}
 static void Update(){try{
 if(!EditorApplication.isPlaying){if(!EditorApplication.isPlayingOrWillChangePlaymode&&File.Exists(dir+"/start")){movementChecked=false;stage=0;slot=0;start=at=0;owner=null;File.Delete(dir+"/start");File.WriteAllText(dir+"/run.txt","Starting isolated clear trial\n");SessionState.SetBool(flag,true);EditorApplication.ExecuteMenuItem("Tools/Needle/进游戏试玩装备");}return;}
 if(!SessionState.GetBool(flag,false))return;
 double now=EditorApplication.timeSinceStartup;if(start==0){start=at=now;InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();}
 Application.runInBackground=true;if(EditorApplication.isPaused)EditorApplication.isPaused=false;if(Time.timeScale==0)Time.timeScale=1;
 if(now-at>240){End("FAIL timeout "+stage);return;}
 var farm=HaystackDirector.ActiveLocalDirector;
 if(stage==0){var hud=UnityEngine.Object.FindFirstObjectByType<ProductionCanvasHud>();if(!hud||!ShaderWarmupGate.IsReady||UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Lobby")return;typeof(ProductionCanvasHud).GetMethod("StartDefaultCampaignConfirmed",flags).Invoke(hud,null);Go(1);return;}
 if(!farm||!farm.IsSpawned)return;owner=UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None).FirstOrDefault(x=>x.IsSpawned && x.IsOwner);if(!owner||!owner.IsSpawned)return;
 if(now-debugAt>4){debugAt=now;File.AppendAllText(dir+"/run.txt",$"check {stage} frame={Time.frameCount} dt={Time.deltaTime} focus={Application.isFocused} input={owner.AcceptGameplayInput} selected={EquipmentFieldTrial.GunSelected} armed={EquipmentFieldTrial.Armed(owner)} tool={farm.GetEquippedTool(owner.OwnerClientId)} mole={owner.GetComponentInChildren<NativeMolePlayer>(true)} cam={owner.ViewCamera.enabled}/{owner.ViewCamera.cullingMask} cursor={Cursor.lockState} clip={owner.GetComponent<KayKnightTrial>()?.LastClip} phase={farm.KatanaComboPhase} arc={GameObject.Find("Katana Slash")?.GetComponent<ParticleSystem>()} mouse={Mouse.current.leftButton.isPressed} prefab={Resources.Load<GameObject>("MaykerSlash/Prefabs/Slash VFX")}\n");}
 if(stage==1){if(farm.IsFarmOpeningPlaying && now-at>8){typeof(HaystackDirector).GetMethod("CloseFarmOpening",flags).Invoke(farm,null);var f=typeof(HaystackDirector).GetField("farmOpeningState",flags);f.SetValue(farm,Enum.Parse(f.FieldType,"Dismissed"));}if(now-at<10||!owner.AcceptGameplayInput||farm.PhysicsHay==null)return; EquipmentFieldTrial.SelectFarmWeapon(); var panel=UnityEngine.Object.FindFirstObjectByType<RecoveryGiftPanel>();if(panel)typeof(RecoveryGiftPanel).GetMethod("SetOpen",flags).Invoke(panel,new object[]{false}); Cursor.lockState=CursorLockMode.Locked; Go(2); baseHay=farm.RemainingPileHay; began=Time.time; wall=now; next=0; }
 if(stage==2){if(EquipmentFieldTrial.GunSelected)EquipmentFieldTrial.SelectFarmWeapon();owner.SetMenuInputMode(false);float t=Time.time-began; if(next==24 && t>=24){typeof(HaystackDirector).GetMethod("StartBurst",flags).Invoke(farm,null);} if(t>=next){File.AppendAllText(dir+"/samples.csv",$"{t:F2},{now-wall:F2},{farm.RemainingPileHay},{farm.GetEquippedTool(owner.OwnerClientId)}\n"); next+=2;
 var center=farm.DomeCenterWorld;float h=owner.ServerEyePosition.y-owner.transform.position.y;
 for(int i=0;i<24;i++){float angle=(next*9+i*15)*Mathf.Deg2Rad;Vector3 forward=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));var origin=center-forward*(farm.DomeRadius+25)+Vector3.up*(2+h);if(!farm.PhysicsHay.Raycast(new Ray(origin,forward),farm.DomeRadius*2+50,out var surface))continue; owner.ServerCommandTeleport(surface-Vector3.up*h-forward*.85f,Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg);break;}}
 Cursor.lockState=CursorLockMode.Locked; MouseState(true); if(t>=50||farm.RemainingPileHay<=0){MouseState(false);End("DONE baseline="+baseHay);}}
 }catch(Exception e){End("FAIL "+e);}}
 static long baseHay; static float began,next;static double wall;
}
#endif



