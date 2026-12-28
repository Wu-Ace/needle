using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
[InitializeOnLoad] static class SlingEditorCheck {
 const string dir="Logs/SlingCheck";static int stage,shot=1,frames;static double at,start;static PhysicsPlayerController host;static Component sling;static int hits,cut;static bool collapsed;static Vector3 home;
 static SlingEditorCheck(){EditorApplication.update+=Tick;}
 static void Note(string s){File.AppendAllText(dir+"/result.txt",s+"\n");}
 static object chest;static Transform chestModel;static bool pressed;static double clickAt;static bool settled;static float peakRoll;static Vector3 landing;static float minViewport=1,maxViewport=0;static int windPeak,dustPeak;static double lastInfo; static void Next(int n){stage=n;at=EditorApplication.timeSinceStartup;}
 static void End(string s){if(savedLang!=null){GameLocalization.SetLanguage(savedLang);savedLang=null;}Note(s);SessionState.SetBool("SlingCheckRunning",false);EditorApplication.isPlaying=false;}
 static void CaptureAim(string label){
 object Read(string name)=>sling.GetType().GetField(name,(BindingFlags)36).GetValue(sling);
 var camera=host.ViewCamera;
 var point=(Vector3)Read("aimPoint");
 Note($"Gate viewport={camera.WorldToViewportPoint(point)} visible={Read("gateVisible")} camera={camera.transform.position}");
 Note($"Aim {shot} {label} pitch={Read("pitch")} power={Read("power")}");
 ScreenCapture.CaptureScreenshot(Path.GetFullPath(dir+"/pull-"+shot+"-"+label+".png"));
 }
 static void AimEdge(){
 var farm=HaystackDirector.ActiveLocalDirector;
 var flags=(BindingFlags)36;
 FieldInfo F(string name)=>sling.GetType().GetField(name,flags);
 var surface=(Func<Vector3,float>)Delegate.CreateDelegate(typeof(Func<Vector3,float>),farm,typeof(HaystackDirector).GetMethod("ClearingSurface",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new[]{typeof(Vector3)},null));
 var origin=(Vector3)F("origin").GetValue(sling);
 float heading=(float)F("launchHeading").GetValue(sling);
 float best=-1e8f,bh=0,bp=10,by=28;
 if(shot<3)for(int height=0;height<=12;height+=3)
 for(int pitch=4;pitch<=28;pitch+=4)
 for(int yaw=0;yaw<=64;yaw+=4){
 var q=Quaternion.Euler(-pitch,heading+yaw,0);
 var side=q*Vector3.right*2.5f;
 float score=0;
 for(float t=4;t<66;t+=1){
 var v=origin+Vector3.up*height+q*Vector3.forward*t;
 float h=surface(v)-v.y,l=surface(v-side)-v.y,r=surface(v+side)-v.y;
 if(shot==1)score+=h>-.6f&&h<2.3f&&l>0&&r>0?4:h>2.5f?-2:0;
 else score+=Mathf.Min(l,r)<-1&&Mathf.Max(l,r)>3&&Mathf.Abs(h)<3?4:h>4?-2:0;
 }
 if(score>best){best=score;bh=height;bp=pitch;by=yaw;}
 }
 F("launchHeight").SetValue(sling,bh);F("pitch").SetValue(sling,bp);
 F("drag").SetValue(sling,new Vector2(-by/.35f,-155));
 Note($"Edge shot {shot} height={bh} pitch={bp} yaw={by} score={best}");
 }
 static float LaserTime()=>(float)typeof(HaystackDirector).GetField("LaserUntil",(BindingFlags)36).GetValue(HaystackDirector.ActiveLocalDirector);
 static bool LaserTest()=>File.Exists(dir+"/laser-input");
 static string savedLang;static int lastGrade=-1;
 static Vector3 airOrigin; static int sampleFrame,dragFrame=-1,dragN; static readonly float[] dragTimes=new float[96]; static float dragStartYaw,dragRange;
 static void Tick(){try{
 if(!EditorApplication.isPlaying){if(!EditorApplication.isPlayingOrWillChangePlaymode && File.Exists(dir+"/start")){peakRoll=0;minViewport=1;maxViewport=0;windPeak=dustPeak=0;settled=false;stage=hits=cut=frames=0;shot=1; collapsed=false;start=0;host=null;sling=null;File.Delete(dir+"/start");SessionState.SetBool("SlingCheckRunning",true);EditorApplication.isPlaying=true;}return;}
 if(!SessionState.GetBool("SlingCheckRunning",false))return;
 double now=EditorApplication.timeSinceStartup;
 if(start==0){InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;start=at=now;Note("Editor Play "+Application.unityVersion);}
 if(now-start>260){End("FAIL timeout stage "+stage);return;}
 if(stage==0){var hud=UnityEngine.Object.FindFirstObjectByType<ProductionCanvasHud>();if(!hud||!ShaderWarmupGate.IsReady||UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Lobby")return;
 typeof(ProductionCanvasHud).GetMethod("StartDefaultCampaignConfirmed",(BindingFlags)36).Invoke(hud,null);Next(1);return;}
 if(stage==1){host=UnityEngine.Object.FindFirstObjectByType<PhysicsPlayerController>();var fd=HaystackDirector.ActiveLocalDirector;if(fd && host && !host.AcceptGameplayInput && now-at>8){var type=typeof(HaystackDirector);type.GetMethod("CloseFarmOpening",(BindingFlags)36).Invoke(fd,null);var state=type.GetField("farmOpeningState",(BindingFlags)36);state.SetValue(fd,Enum.Parse(state.FieldType,"Dismissed"));}if(now-lastInfo>4){lastInfo=now;var vv=UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>();Note("scene="+UnityEngine.SceneManagement.SceneManager.GetActiveScene().name+" cover="+vv?.LoadingCoverAlpha+" input="+host?.AcceptGameplayInput+" cursor="+Cursor.lockState+" focus="+Application.isFocused);EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus(); }if(!host||!host.IsSpawned||!host.AcceptGameplayInput||!HaystackDirector.ActiveLocalDirector||now-at<6)return;
 var view=UnityEngine.Object.FindFirstObjectByType<ProductionCanvasView>(); if(view && view.LoadingCoverAlpha>.001f)return; Note("Camera "+host.ViewCamera.name+" enabled="+host.ViewCamera.enabled+" mask="+host.ViewCamera.cullingMask);home=host.transform.position;if(LaserTest())typeof(HaystackDirector).GetField("previewEquipmentTier",(BindingFlags)36).SetValue(fd,4);Next(2);return;}
 if(stage==2){sling=host.GetComponent("RecoverySling");if(!sling){if(now-at>1){
 var fd=HaystackDirector.ActiveLocalDirector;
 var flags=(BindingFlags)36;var type=typeof(HaystackDirector);
 var charge=type.GetField("slingCharge",flags);var last=type.GetField("lastSlingWork",flags);
 var tick=type.GetMethod("AdvanceSlingClock",flags);
 charge.SetValue(fd,0d);last.SetValue(fd,double.NegativeInfinity);
 for(int t=0;t<=299;t++)tick.Invoke(fd,new object[]{(double)t,0f});
 if(Math.Abs((double)charge.GetValue(fd)-299d/300)>.000001){End("FAIL charge at 299s");return;}
 tick.Invoke(fd,new object[]{600d,0f});tick.Invoke(fd,new object[]{601d,0f});
 if((double)charge.GetValue(fd)<.99999999){End("FAIL charge after idle");return;}
 charge.SetValue(fd,0d);last.SetValue(fd,double.NegativeInfinity);
 var panel=UnityEngine.Object.FindFirstObjectByType<RecoveryGiftPanel>();
 typeof(RecoveryGiftPanel).GetMethod("SetOpen",flags).Invoke(panel,new object[]{true});
 var button=GameObject.Find("PreviewSlingshot")?.GetComponent<UnityEngine.UI.Button>();
 if(!button){End("FAIL missing slingshot panel button");return;}
 button.onClick.Invoke();Note("Invoked F8 slingshot button; simulated charge boundary passed");
 at=now;
 }return;}if(File.Exists(dir+"/exhibit.txt")){
 var box=HaystackDirector.ActiveLocalDirector.GetComponent<RecoveryBlindbox>();
 typeof(RecoveryBlindbox).GetMethod("Show",(BindingFlags)36).Invoke(box,new object[]{File.ReadAllText(dir+"/exhibit.txt").Trim()});
 }
 if(File.Exists(dir+"/train-ground-check")){
 var box=HaystackDirector.ActiveLocalDirector.GetComponent<RecoveryBlindbox>();
 typeof(RecoveryBlindbox).GetMethod("Show",(BindingFlags)36).Invoke(box,new object[]{"low-poly-train"});
 var tr=box.transform.Find("Blindbox low-poly-train");if(!tr){End("FAIL missing train");return;}
 var rs=tr.GetComponentsInChildren<Renderer>();var bb=rs[0].bounds;foreach(var r in rs)bb.Encapsulate(r.bounds);
 float min=float.PositiveInfinity;for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++){
 var atGround=bb.center+new Vector3(x*bb.extents.x,0,z*bb.extents.z);
 if(TerrainSandService.TryGetTerrainHeight(atGround,out float h))min=Mathf.Min(min,h);}
 float gap=bb.min.y-min;End(Mathf.Abs(gap)<.05f?"PASS train base gap "+gap:"FAIL train base gap "+gap);return;} if(File.Exists(dir+"/grade-review")){
 savedLang??=GameLocalization.CurrentCode;GameLocalization.SetLanguage(shot==1?"zh-Hans":"de");PlayerPrefs.SetInt("SlingTestBestHay",0);lastGrade=-1;
 }
 Note("Entered launcher");InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());InputSystem.QueueStateEvent(Mouse.current,new MouseState{scroll=File.Exists(dir+"/ground")?new Vector2(0,-1000):Vector2.zero}.WithButton(MouseButton.Left));Next(3);return;}
 if(stage==3 && File.Exists(dir+"/air-sight") && now-at>.12){
 var f=sling.GetType().GetField("origin",(BindingFlags)36);airOrigin=(Vector3)f.GetValue(sling);f.SetValue(sling,airOrigin+Vector3.up*150);Next(83);return;}
 if(stage==83 && now-at>.8){
 var flags=(BindingFlags)36;object V(string key)=>sling.GetType().GetField(key,flags).GetValue(sling);
 var marker=(Vector3)V("aimPoint");var mount=(Vector3)V("aimMount");var vp=host.ViewCamera.WorldToViewportPoint(marker);
 bool visible=(bool)V("gateVisible") && Vector3.Distance(marker,mount)>1f && vp.z>0 && vp.x>0 && vp.x<1 && vp.y>0 && vp.y<1;
 Note("Empty sky crosshair visible="+visible+" viewport="+vp);
 sling.GetType().GetField("origin",flags).SetValue(sling,airOrigin);
 if(!visible){End("FAIL air crosshair");return;}Next(84);return;}
 if(stage==84 && now-at>.8){CaptureAim("back-on-hay");InputSystem.QueueStateEvent(Mouse.current,new MouseState());Next(4);return;}
 if(stage==3 && File.Exists(dir+"/measure-drag") && now-at>.15){
 if(dragFrame==Time.frameCount)return;dragFrame=Time.frameCount;
 float y=(float)sling.GetType().GetField("yaw",(BindingFlags)36).GetValue(sling);
 if(dragN==0){dragStartYaw=y;dragRange=0;}
 dragRange=Mathf.Max(dragRange,Mathf.Abs(Mathf.DeltaAngle(dragStartYaw,y)));
 if(dragN>0)dragTimes[dragN-1]=Time.unscaledDeltaTime*1000;
 if(dragN==dragTimes.Length){Array.Sort(dragTimes);Note($"Mouse drag frames=96 median={dragTimes[48]:F2}ms p95={dragTimes[91]:F2}ms yaw excursion={dragRange:F2}deg");dragN=0;End(dragRange>1?"PASS drag":"FAIL no drag");return;}
 int sign=(dragN/24)%2==0?1:-1;dragN++;
 InputSystem.QueueStateEvent(Mouse.current,new MouseState{delta=new Vector2(2*sign,-sign)}.WithButton(MouseButton.Left));return;}
 if(stage==3&&now-at>.23 && LaserTest()){
 var tier=typeof(HaystackDirector).GetField("grantedTier",(BindingFlags)36).GetValue(HaystackDirector.ActiveLocalDirector);
 if((int)tier!=4 || LaserTime()>0){End("FAIL laser held during aim, tier="+tier+" until="+LaserTime());return;}
 Note("Laser equipped; left held in aim, beam off");
 }
 if(stage==3&&now-at>.25 && File.Exists(dir+"/drag-check")){
 CaptureAim("held");
 float move=shot==1?-.21f:shot==2?.24f:0;
 InputSystem.QueueStateEvent(Mouse.current,new MouseState{delta=new Vector2(0,Screen.height*move)}.WithButton(MouseButton.Left));
 Next(30);return;
 }
 if(stage==3&&now-at>.25){InputSystem.QueueStateEvent(Mouse.current,new MouseState{delta=new Vector2(0,-Screen.height*(File.Exists(dir+"/ground")?.085f:.23f)),scroll=File.Exists(dir+"/ground")?new Vector2(0,-1000):Vector2.zero}.WithButton(MouseButton.Left));Next(30);return;}if(stage==30&&now-at>.6&&File.Exists(dir+"/drag-check")){CaptureAim("aim");Next(31);return;}if((stage==30||stage==31)&&now-at>.6){if(File.Exists(dir+"/edges"))AimEdge();
 if(File.Exists(dir+"/low-side")){
 var flags=(BindingFlags)36;
 sling.GetType().GetField("pitch",flags).SetValue(sling,-8f);
 sling.GetType().GetField("drag",flags).SetValue(sling,new Vector2(0,-145));
 if(shot==2){
 sling.GetType().GetField("launchSide",flags).SetValue(sling,7f);
 sling.GetType().GetField("drag",flags).SetValue(sling,new Vector2(-200,-145));
 }
 }InputSystem.QueueStateEvent(Mouse.current,new MouseState());Next(4);return;}
 if(stage==4){
 if(!host.GetComponent("RecoverySling")){
 Note("Returned to normal clearing after shot "+shot+" hay "+cut+" charge "+typeof(HaystackDirector).GetField("slingCharge",(BindingFlags)36).GetValue(HaystackDirector.ActiveLocalDirector));
 if(cut<=0 || !collapsed || !settled){End("FAIL incomplete shot");return;}
 if(shot==2 && LaserTest()){InputSystem.QueueStateEvent(Mouse.current,new MouseState().WithButton(MouseButton.Left));Next(72);return;}
 if(shot==2){End("PASS 2 charged shots and automatic returns");return;}
 shot++;frames=hits=cut=0;collapsed=false;Next(2);return;
 }

 var reveal=GameObject.Find("Continue searching");
 if(reveal && reveal.TryGetComponent<UnityEngine.UI.Button>(out var button) && button.IsInteractable()){
 Note("Continue searching after needle reveal");button.onClick.Invoke();return;
 }
 int Read(string f)=>(int)sling.GetType().GetField(f,(BindingFlags)36).GetValue(sling);int phase=Read("phase");
 if(phase==1 && cut==0 && frames==0){
 object V(string key)=>sling.GetType().GetField(key,(BindingFlags)36).GetValue(sling);
 var marker=(Vector3)V("renderedPoint");var origin=(Vector3)V("routeStart");var dir=(Vector3)V("firstDir");
 float miss=Vector3.Cross(marker-origin,dir).magnitude;
 if((int)V("renderedFrame")<0 || miss>.015f || Vector3.Dot(marker-origin,dir)<=0){End("FAIL crosshair ray "+miss);return;}
 Note("Rendered marker distance from launch ray "+miss+" m");
 }
 if(phase==1 && frames%6==0 && Time.frameCount!=sampleFrame){float shown=(float)sling.GetType().GetField("shownRank",(BindingFlags)36).GetValue(sling);Note("Grade meter "+shot+" "+shown.ToString("F3"));}
 if(File.Exists(dir+"/grade-review") && phase>0 && Read("grade")!=lastGrade){
 lastGrade=Read("grade");Note("Grade "+lastGrade+" phase "+phase+" dropping "+sling.GetType().GetField("dropping",(BindingFlags)36).GetValue(sling)+" landed "+sling.GetType().GetField("rolling",(BindingFlags)36).GetValue(sling));
 }
 if(phase==1 && File.Exists(dir+"/turn-check")){
 float Value(string name)=>(float)sling.GetType().GetField(name,(BindingFlags)36).GetValue(sling);
 File.AppendAllText(dir+"/turn.csv",FormattableString.Invariant($"{shot},{Time.frameCount},{Value("impactAge")},{Value("travelled")},{Value("hayPace")},{Value("recoil")},{Time.unscaledDeltaTime},{Read("count")}\n"));
 }
 if(File.Exists(dir+"/shake-check")){
 var offset=(Vector3)sling.GetType().GetField("strawOffset",(BindingFlags)36).GetValue(sling);
 File.AppendAllText(dir+"/shake.csv",FormattableString.Invariant($"{shot},{phase},{offset.magnitude:F5},{host.ViewCamera.transform.eulerAngles.z:F5}\n"));
 }
 if(File.Exists(dir+"/measure-ms")){
 if(Time.frameCount!=sampleFrame && phase>0){
 sampleFrame=Time.frameCount;
 File.AppendAllText(dir+"/timings.csv",FormattableString.Invariant($"{shot},{phase},{Time.unscaledDeltaTime*1000:F3},{Read("count")}\n"));
 }
 }else{
 if(phase==1 && ++frames<34)
 ScreenCapture.CaptureScreenshot(Path.GetFullPath(dir+"/two-"+shot+"-"+frames+".png"));
 if(phase==2 && ++frames%3==0)
 ScreenCapture.CaptureScreenshot(Path.GetFullPath(dir+"/two-"+shot+"-collapse-"+frames+".png"));
 }
 if(phase==1||phase==2){
 int Sample(string field){
 var ps=(ParticleSystem)sling.GetType().GetField(field,(BindingFlags)36).GetValue(sling);
 if(!ps.GetComponent<ParticleSystemRenderer>().sharedMaterial.mainTexture)throw new InvalidOperationException("Missing texture: "+field);
 return ps.particleCount;
 }
 windPeak=Math.Max(windPeak,Sample("wind"));dustPeak=Math.Max(dustPeak,Sample("dust"));
 }hits=Math.Max(hits,Read("groundCount"));cut=Math.Max(cut,Read("count"));if(phase==1 && hits==0 && cut>300 && !File.Exists(dir+"/tunnel.png"))ScreenCapture.CaptureScreenshot(Path.GetFullPath(dir+"/tunnel.png"));if(phase==1 && hits>0){var v=host.ViewCamera.WorldToViewportPoint(host.transform.position);minViewport=Mathf.Min(minViewport,v.y);maxViewport=Mathf.Max(maxViewport,v.y);}if(phase==1){var rendered=host.ViewCamera.transform;peakRoll=Mathf.Max(peakRoll,Mathf.Abs(Mathf.DeltaAngle(0,rendered.eulerAngles.z)));}if(phase==2){landing=host.transform.position;collapsed=true;settled=(bool)sling.GetType().GetField("rolling",(BindingFlags)36).GetValue(sling)&&((Vector3)sling.GetType().GetField("vel",(BindingFlags)36).GetValue(sling)).sqrMagnitude<1.2f;}if(phase==1&&hits>0&&hits<=4&&!File.Exists(dir+"/impact-"+hits+".png"))ScreenCapture.CaptureScreenshot(Path.GetFullPath(dir+"/impact-"+hits+".png"));
 if(phase==1&&!File.Exists(dir+"/flight.png")&&hits>0)ScreenCapture.CaptureScreenshot(Path.GetFullPath(dir+"/flight.png"));
 if(phase!=0||!collapsed)return;Note("Textured VFX wind peak="+windPeak+" dust peak="+dustPeak);Note("Next launch origin offset="+Vector3.Distance(landing,host.transform.position)+" rebound viewport y="+minViewport+".."+maxViewport);Note("Test chest opened="+(!chestModel || (bool)chest.GetType().GetField("opening").GetValue(chest)));Note("Settled at low ground speed="+settled+" peak camera roll degrees="+peakRoll);Note("Tree contacts="+Read("treeCount")+" ground contacts="+Read("groundCount"));Note("Landings="+hits+" removed="+cut+" collapse completed");ScreenCapture.CaptureScreenshot(Path.GetFullPath(dir+"/aim.png"));if(shot<(File.Exists(dir+"/edges")||File.Exists(dir+"/drag-check")?3:2)){shot++;frames=hits=cut=0;collapsed=false;Next(7);return;}
 Next(5);return;}
 if(stage==72 && now-at>.1 && LaserTime()>0){InputSystem.QueueStateEvent(Mouse.current,new MouseState());Note("Laser fired after landing");End("PASS laser input isolation, two shots");return;}
 if(stage==72 && now-at>4){End("FAIL laser did not resume");return;}
 if(stage==7&&now-at>.4){InputSystem.QueueStateEvent(Mouse.current,new MouseState().WithButton(MouseButton.Left));Next(3);return;}
 if(stage==5&&now-at>1){InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(Key.F4));Next(6);return;}
 if(stage==6&&now-at>.5){InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());End(!host.GetComponent("RecoverySling")&&Vector3.Distance(home,host.transform.position)<3&&hits==1&&cut>0&&windPeak>0&&dustPeak>0?"PASS "+shot+" consecutive shots":"FAIL return or removal");}
 }catch(Exception e){End("FAIL "+e);}}
}
