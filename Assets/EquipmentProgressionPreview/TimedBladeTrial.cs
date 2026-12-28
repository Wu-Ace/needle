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
[InitializeOnLoad] static class TimedBladeTrial {
 const string dir="Logs/TimedBladeTrial", flag="TimedBladeTrial.Run";
 static double debugAt,wall; static float first=-1,tick=0;
 static int holdStart, releaseCount;
 static int comboSeen;
 static bool movementChecked;
 static int stage,slot; static double at,start; static PhysicsPlayerController owner;
 static BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static TimedBladeTrial(){EditorApplication.update+=Update;}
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
 static void End(string msg){SessionState.EraseBool("Needle.KatanaCutProof");File.AppendAllText(dir+"/run.txt",msg+"\n");SessionState.EraseBool(flag);EditorApplication.isPlaying=false;}
 static void Update(){try{
 if(!EditorApplication.isPlaying){if(!EditorApplication.isPlayingOrWillChangePlaymode&&File.Exists(dir+"/start")){movementChecked=false;stage=0;slot=0;start=at=0;owner=null;File.Delete(dir+"/start");File.WriteAllText(dir+"/run.txt","Starting isolated gun trial\n");SessionState.SetBool(flag,true);EditorApplication.ExecuteMenuItem("Tools/Needle/进游戏试玩装备");}return;}
 if(!SessionState.GetBool(flag,false))return;
 double now=EditorApplication.timeSinceStartup;if(start==0){start=at=now;InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();}
 Application.runInBackground=true;if(EditorApplication.isPaused)EditorApplication.isPaused=false;if(Time.timeScale==0)Time.timeScale=1;
 if(now-at>120){End("FAIL timeout "+stage);return;}
 var farm=HaystackDirector.ActiveLocalDirector;
 if(stage==0){var hud=UnityEngine.Object.FindFirstObjectByType<ProductionCanvasHud>();if(!hud||!ShaderWarmupGate.IsReady||UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Lobby")return;typeof(ProductionCanvasHud).GetMethod("StartDefaultCampaignConfirmed",flags).Invoke(hud,null);Go(1);return;}
 if(!farm||!farm.IsSpawned)return;owner=UnityEngine.Object.FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None).FirstOrDefault(x=>x.IsSpawned && x.IsOwner);if(!owner||!owner.IsSpawned)return;
 if(now-debugAt>4){debugAt=now;File.AppendAllText(dir+"/run.txt",$"check {stage} frame={Time.frameCount} dt={Time.deltaTime} focus={Application.isFocused} input={owner.AcceptGameplayInput} selected={EquipmentFieldTrial.GunSelected} armed={EquipmentFieldTrial.Armed(owner)} tool={farm.GetEquippedTool(owner.OwnerClientId)} mole={owner.GetComponentInChildren<NativeMolePlayer>(true)} cam={owner.ViewCamera.enabled}/{owner.ViewCamera.cullingMask} cursor={Cursor.lockState} clip={owner.GetComponent<KayKnightTrial>()?.LastClip} phase={farm.KatanaComboPhase} arc={GameObject.Find("Katana Slash")?.GetComponent<ParticleSystem>()} mouse={Mouse.current.leftButton.isPressed} prefab={Resources.Load<GameObject>("MaykerSlash/Prefabs/Slash VFX")}\n");}
 if(stage==1){if(farm.IsFarmOpeningPlaying&&now-at>8){typeof(HaystackDirector).GetMethod("CloseFarmOpening",flags).Invoke(farm,null);var f=typeof(HaystackDirector).GetField("farmOpeningState",flags);f.SetValue(farm,Enum.Parse(f.FieldType,"Dismissed"));}var canvas=UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>();if(now-at<10 || (canvas && canvas.LoadingCoverAlpha>.001f))return;if(!farm.CanPickPreviewEquipment||!owner.AcceptGameplayInput)return;var trial=UnityEngine.Object.FindFirstObjectByType<EquipmentFieldTrial>();if(trial)UnityEngine.Object.DestroyImmediate(trial.gameObject);var oldKnight=owner.GetComponent<KayKnightTrial>();if(oldKnight)UnityEngine.Object.DestroyImmediate(oldKnight);
 if(owner.GetComponent<KayKnightTrial>()||EquipmentFieldTrial.TrialInstalled)throw new Exception("Sword-first setup failed");Panel();Click("EquipmentButton_8");Go(2);return;}
 if(stage==2){if(farm.GetEquippedTool(owner.OwnerClientId)!=HayTool.Katana||EquipmentFieldTrial.GunSelected)return;
 if(slot==0&&File.Exists(dir+"/cut-test")){
 File.Delete(dir+"/cut-test");File.WriteAllText("Logs/KatanaCutProof.txt","");SessionState.SetBool("Needle.KatanaCutProof",true);
 typeof(RecoveryGiftPanel).GetMethod("SetOpen",flags).Invoke(UnityEngine.Object.FindFirstObjectByType<RecoveryGiftPanel>(),new object[]{false});
 var center=farm.DomeCenterWorld;var y=owner.ServerEyePosition.y-owner.transform.position.y;
 var start=center+Vector3.back*(farm.DomeRadius+10)+Vector3.up*(3+y);
 if(!farm.PhysicsHay.Raycast(new Ray(start,Vector3.forward),farm.DomeRadius*2+20,out var surface))throw new Exception("No test surface");
 owner.ServerCommandTeleport(surface-Vector3.up*y-Vector3.forward*.85f,0f);Go(81);return;}
 if(slot==0){typeof(RecoveryGiftPanel).GetMethod("SetOpen",flags).Invoke(UnityEngine.Object.FindFirstObjectByType<RecoveryGiftPanel>(),new object[]{false});comboSeen=0;MouseState(true);Go(20);return;}Go(3);return;}
 if(stage==81){float t=Time.time;if(first<0){first=t; wall=now;}MouseState(true);
 if(t-first>=tick){File.AppendAllText(dir+"/samples.csv",$"{t-first:F2},{now-wall:F2},{farm.RemainingPileHay},{farm.GetEquippedTool(owner.OwnerClientId)}\n");tick+=1;
 float angle=tick*13*Mathf.Deg2Rad; Vector3 fw=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));float h=owner.ServerEyePosition.y-owner.transform.position.y;
 var o=farm.DomeCenterWorld-fw*(farm.DomeRadius+10)+Vector3.up*(3+h);if(farm.PhysicsHay.Raycast(new Ray(o,fw),farm.DomeRadius*2+20,out var pt))owner.ServerCommandTeleport(pt-Vector3.up*h-fw*.85f,angle*Mathf.Rad2Deg);}
 if(t-first>=21){MouseState(false);End("DONE blade");}return;} if(stage==20){if(now-at>25){File.AppendAllText(dir+"/run.txt","FAIL sword capture timeout\n");MouseState(false);End("FAIL sword");return;}MouseState(true);var arc=GameObject.Find("Katana Slash");if(!arc||!arc.GetComponent<ParticleSystem>())return;var k=owner.GetComponent<KayKnightTrial>();if(!k||k.LastClip!=KayKnightTrial.Combo[comboSeen]||farm.KatanaComboPhase<.50f)return;ScreenCapture.CaptureScreenshot(Path.GetFullPath(dir+"/combo-"+comboSeen+".png"));File.AppendAllText(dir+"/run.txt","Combo "+k.LastClip+"\n");if(++comboSeen<KayKnightTrial.Combo.Length)return;File.AppendAllText(dir+"/run.txt","Sword-first, no gun host: Knight sword sampled "+k.LastClip+"\n");MouseState(false);Go(21);return;}
 if(stage==21){if(now-at<.7)return;InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(Key.A));Go(22);return;}
 if(stage==22||stage==23){bool left=stage==22;var k=owner.GetComponent<KayKnightTrial>();var lateral=Vector3.Dot(owner.GetComponent<Rigidbody>().linearVelocity,owner.transform.right);if(!LegMoved(k)||now-at<.45 || k.LegClip!=(left?"Running_Strafe_Left":"Running_Strafe_Right") || (left?-lateral:lateral)<.3f)return;
 ScreenCapture.CaptureScreenshot(Path.GetFullPath(dir+"/sword-"+(left?"left":"right")+".png"));File.AppendAllText(dir+"/run.txt",$"PASS sword {k.LegClip} lateral={lateral:F2} legTravelDeg={legDelta:F1} upper={k.LastClip}\n");
 InputSystem.QueueStateEvent(Keyboard.current,left?new KeyboardState(Key.D):new KeyboardState(Key.S));Go(left?23:25);return;}
 if(stage==25){var k=owner.GetComponent<KayKnightTrial>();if(!LegMoved(k)||now-at<.4||k.LegClip!="Walking_Backwards")return;ScreenCapture.CaptureScreenshot(Path.GetFullPath(dir+"/sword-back.png"));File.AppendAllText(dir+"/run.txt",$"PASS sword backwards legTravelDeg={legDelta:F1}\n");InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());Go(24);return;}
 if(stage==24){var k=owner.GetComponent<KayKnightTrial>();if(now-at<.35||k.LegClip!=null)return;File.AppendAllText(dir+"/run.txt","PASS sword idle after release\n");Go(3);return;}
 if(stage==3){Panel();Click("TestWeapon_"+slot);MouseState(false);Go(4);return;}
 if(stage==4){if(now-at<1||!EquipmentFieldTrial.Armed(owner)||farm.GetEquippedTool(owner.OwnerClientId)==HayTool.Katana)return;ScreenCapture.CaptureScreenshot(Path.GetFullPath(dir+"/"+slot+"-held.png"));Go(5);return;}
 if(stage==5 && slot==0 && !movementChecked){if(now-at<.35)return;var k=owner.GetComponent<KayKnightTrial>();if(!k.LastClip.EndsWith("Aiming") || Mathf.Abs(k.GunSampleTime-.5f)>.001f)throw new Exception("Unstable gun rest");InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(Key.W,Key.LeftShift));Go(48);return;}
 if(stage==48){InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(Key.W,Key.LeftShift));var k=owner.GetComponent<KayKnightTrial>();if(k.LegClip!="Running_A")return;File.AppendAllText(dir+"/run.txt","PASS pistol locomotion: "+k.LastClip+" sample "+k.GunSampleTime+" lower "+k.LegClip+"\n");InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());movementChecked=true;MouseState(true);Go(44);return;}
 if(stage==44||stage==46){var k=owner.GetComponent<KayKnightTrial>();if(k.LastClip!="Ranged_1H_Shooting"||k.GunSampleTime<=0||k.GunSampleTime>=.4f)return;File.AppendAllText(dir+"/run.txt",$"PASS pistol tap {stage} raised recoil sample={k.GunSampleTime:F3}\n");MouseState(false);Go(stage==44?45:47);return;}
 if(stage==45){if(now-at<.39)return;MouseState(true);Go(46);return;}
 if(stage==47){if(now-at<.45)return;var k=owner.GetComponent<KayKnightTrial>();if(k.LastClip!="Ranged_1H_Aiming"||Mathf.Abs(k.GunSampleTime-.5f)>.001f)return;Go(5);return;}
 if(stage==5){if(now-at<.35)return;InputSystem.QueueStateEvent(Mouse.current,new MouseState().WithButton(MouseButton.Right));Go(49);return;}
 if(stage==49){InputSystem.QueueStateEvent(Mouse.current,new MouseState().WithButton(MouseButton.Right));if(EquipmentFieldTrial.AimBlend<.99f)return;ScreenCapture.CaptureScreenshot(Path.GetFullPath(dir+"/"+slot+"-ads.png"));Go(50);return;}
 if(stage==50){if(now-at<.12)return;EquipmentFieldTrial.SideReview=true;Time.timeScale=.22f;Go(51);return;}
 if(stage==51){if(now-at<.35)return;ScreenCapture.CaptureScreenshot(Path.GetFullPath(dir+"/"+slot+"-side-rest.png"));InputSystem.QueueStateEvent(Mouse.current,new MouseState().WithButton(MouseButton.Right).WithButton(MouseButton.Left));Go(6);return;}
 if(stage==6){InputSystem.QueueStateEvent(Mouse.current,new MouseState().WithButton(MouseButton.Right).WithButton(MouseButton.Left));var gun=UnityEngine.Object.FindFirstObjectByType<EquipmentFieldTrial>();if(Time.time-(float)typeof(EquipmentFieldTrial).GetField("lastShot",flags).GetValue(gun)>.12f)return;if(slot==4 && !(Transform)typeof(EquipmentFieldTrial).GetField("rotaryPivot",flags).GetValue(gun))throw new Exception("Missing rotary barrel");if(EquipmentFieldTrial.Lift<=0)throw new Exception("No shot lift");File.AppendAllText(dir+"/run.txt",$"ADS {slot} blend={EquipmentFieldTrial.AimBlend:F2} recoil={EquipmentFieldTrial.Lift:F3}\n");ScreenCapture.CaptureScreenshot(Path.GetFullPath(dir+"/"+slot+"-fire.png"));MouseState(false);Go(61);return;}
 if(stage==61){if(now-at<.27)return;ScreenCapture.CaptureScreenshot(Path.GetFullPath(dir+"/"+slot+"-side-kick.png"));Go(62);return;}
 if(stage==62){if(now-at<.50)return;ScreenCapture.CaptureScreenshot(Path.GetFullPath(dir+"/"+slot+"-side-return.png"));Go(63);return;}
 if(stage==63){if(now-at<.15)return;EquipmentFieldTrial.SideReview=false;Time.timeScale=1;Go(slot==3?70:7);return;}
 if(stage==70){if(now-at<.55)return;Time.timeScale=.2f;MouseState(true);Go(71);return;}
 if(stage==71){MouseState(true);var art=UnityEngine.Object.FindFirstObjectByType<ArcadeShotArt>();if(!art)return;
 var systems=art.GetComponentsInChildren<ParticleSystem>();bool flight=art.GetComponentsInChildren<TrailRenderer>().Any(x=>x.emitting&&x.positionCount>=2);
 if(!flight||now-at<.16)return;ScreenCapture.CaptureScreenshot(Path.GetFullPath(dir+"/flight.png"));MouseState(false);Go(72);return;}
 if(stage==72){if(now-at<1.23)return;Time.timeScale=1;var art=UnityEngine.Object.FindFirstObjectByType<ArcadeShotArt>();File.AppendAllText(dir+"/run.txt",string.Join(", ",art.GetComponentsInChildren<ParticleSystem>().Select(x=>x.name+"="+x.particleCount))+"\n");ScreenCapture.CaptureScreenshot(Path.GetFullPath(dir+"/impact.png"));Go(7);return;}
 if(stage==7){if(now-at<.12)return;
 var motion=EquipmentFieldTrial.SampledMotion??"missing";
 File.AppendAllText(dir+"/run.txt",$"weapon {slot} boreAngleDeg={EquipmentFieldTrial.ShotAngle:F4} gripError={EquipmentFieldTrial.GripError:F6} supportError={EquipmentFieldTrial.LeftError:F6} seatError={EquipmentFieldTrial.SeatError:F6} flashError={EquipmentFieldTrial.FlashError:F6} fullBody={EquipmentFieldTrial.FullBodyClip} motion={motion}\n");
 if(EquipmentFieldTrial.SeatError>.002f || EquipmentFieldTrial.LeftError>.002f || EquipmentFieldTrial.FullBodyClip!=motion || EquipmentFieldTrial.ShotAngle>.3f || EquipmentFieldTrial.GripError>.002f || EquipmentFieldTrial.FlashError>.002f || !motion.Contains("CombatRanged.fbx#") )throw new Exception("Weapon alignment or shot animation failed: "+slot+" "+motion);holdStart=UnityEngine.Object.FindFirstObjectByType<EquipmentFieldTrial>().ShotsFired;MouseState(true);Go(73);return;}
 if(stage==73){MouseState(true);var gun=UnityEngine.Object.FindFirstObjectByType<EquipmentFieldTrial>();if(gun.ShotsFired-holdStart<3)return;releaseCount=gun.ShotsFired;MouseState(false);Go(74);return;}
 if(stage==74){if(now-at<1.35)return;var gun=UnityEngine.Object.FindFirstObjectByType<EquipmentFieldTrial>();if(gun.ShotsFired!=releaseCount)throw new Exception("shot after release");File.AppendAllText(dir+"/run.txt","PASS hold/release slot="+slot+" shots="+(releaseCount-holdStart)+"\n");Panel();Click("EquipmentButton_8");Go(8);return;}
 if(stage==8){if(EquipmentFieldTrial.Lift>.001f || EquipmentFieldTrial.AimBlend>.001f)throw new Exception("Stale weapon camera");if(EquipmentFieldTrial.GunSelected||farm.GetEquippedTool(owner.OwnerClientId)!=HayTool.Katana)return;if(++slot==6){End("PASS six weapons, left click and katana return");return;}Go(3);}
 }catch(Exception e){End("FAIL "+e);}}
}
#endif


