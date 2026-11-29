using System;
using System.IO;
using System.Collections;
using System.Linq;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class RecoveryToonHandCheck:MonoBehaviour
{
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
 public static void Install(){if(Array.IndexOf(Environment.GetCommandLineArgs(),"-recovery-hand-test")<0||FindFirstObjectByType<RecoveryToonHandCheck>())return;var go=new GameObject("Isolated toon hand verification");DontDestroyOnLoad(go);go.AddComponent<RecoveryToonHandCheck>();}
 IEnumerator Start()
 {
  string dir=Path.Combine(RecoveryArt.EvidencePath,"ThumbUp-Final-20261119");Directory.CreateDirectory(dir);
  float deadline=Time.realtimeSinceStartup+240;
  while(!FindFirstObjectByType<RecoveryGiftPanel>()&&Time.realtimeSinceStartup<deadline)yield return null;
  while((UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Lobby"||!NeedleInAHaystack.ShaderWarmupGate.IsReady)&&Time.realtimeSinceStartup<deadline)yield return null;
  yield return new WaitForSecondsRealtime(3);
  // A user may be playing the preview on its normal port during verification.
  var network=FindFirstObjectByType<NeedleInAHaystack.GameNetworkSession>();
  if(network)typeof(NeedleInAHaystack.GameNetworkSession).GetField("directPort",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)?.SetValue(network,Array.IndexOf(Environment.GetCommandLineArgs(),"-recovery-face-test")>=0?17843:17779);
  FindFirstObjectByType<RecoveryGiftPanel>().StartCoroutine("StartRun");
  while(!HaystackDirector.ActiveLocalDirector&&Time.realtimeSinceStartup<deadline)yield return null;
  yield return new WaitForSecondsRealtime(20);
  float revealDeadline=Time.realtimeSinceStartup+90;
  while(Time.realtimeSinceStartup<revealDeadline)
  {var view=FindFirstObjectByType<NeedleInAHaystack.ProductionCanvasView>();if(NeedleInAHaystack.ShaderWarmupGate.IsReady&&(!view||view.LoadingCoverAlpha<.01f))break;yield return null;}
  yield return new WaitForSecondsRealtime(2);
  float playerDeadline=Time.realtimeSinceStartup+150;
  while((!Camera.main||!FindObjectsByType<NeedleInAHaystack.PhysicsPlayerController>(FindObjectsSortMode.None).Any(p=>p.IsOwner&&p.IsSpawned)||FindObjectsByType<RecoveryToonFingerPose>(FindObjectsSortMode.None).Length==0)&&Time.realtimeSinceStartup<playerDeadline)yield return null;
  yield return new WaitForSecondsRealtime(2);
  var poses=FindObjectsByType<RecoveryToonFingerPose>(FindObjectsSortMode.None);
  var worldCamera=Camera.main;
  if(worldCamera)
  {
   var oldPosition=worldCamera.transform.position;var oldRotation=worldCamera.transform.rotation;float oldFov=worldCamera.fieldOfView;
   try
   {
    foreach(var target in FindObjectsByType<Transform>(FindObjectsSortMode.None))
    {
     if(!target.name.StartsWith("Independent replacement ")||target.name.Contains("Fence")||target.name.Contains("Mountain"))continue;
     var renderers=target.GetComponentsInChildren<Renderer>();if(renderers.Length==0)continue;var bounds=renderers[0].bounds;foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
     float size=Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);worldCamera.fieldOfView=65;worldCamera.transform.position=bounds.center+new Vector3(size*1.1f,size*.65f,-size*1.4f);worldCamera.transform.LookAt(bounds.center);
     CaptureView(Path.Combine(dir,target.name.Replace(' ','_')+".png"));
    }
   }
   finally{worldCamera.transform.position=oldPosition;worldCamera.transform.rotation=oldRotation;worldCamera.fieldOfView=oldFov;}
  }
  string report="Save="+RecoveryIsolation.PersistentDataPath+"\nPoseDrivers="+poses.Length+"\nBoundArms="+poses.Count(p=>p.rig)+"\n";
  foreach(string effect in new[]{"ExplosionSmoke","FuseSparks"}){
   var prefab=Resources.Load<NeedleInAHaystack.AuthoredParticleBurst>("VFX/Gameplay/"+effect);
   if(!prefab){report+="FAIL missing effect "+effect+"\n";continue;}
   var burst=Instantiate(prefab);burst.Play(Camera.main.transform.position+Camera.main.transform.forward*2,Vector3.up,1,1);
   yield return new WaitForSecondsRealtime(.35f);
   var official=burst.transform.Find("Official Quick Effects");
   bool ok=official&&official.GetComponentsInChildren<ParticleSystemRenderer>().All(r=>r.sharedMaterials.All(m=>m&&m.shader&&m.shader.isSupported));
   report+=(ok?"PASS ":"FAIL ")+"Quick pool materials "+effect+"; particles="+(official?official.GetComponentsInChildren<ParticleSystem>().Sum(p=>p.particleCount):0)+"\n";
   CaptureView(Path.Combine(dir,"quick-"+effect+".png"));Destroy(burst.gameObject);
  }
  int farmVisible=0,experimental=0;
  foreach(string fixtureName in new[]{"Piano","Mattress verification"}){
   var fixture=GameObject.CreatePrimitive(PrimitiveType.Cube);fixture.name=fixtureName;fixture.transform.position=Camera.main.transform.position+Camera.main.transform.forward*3;fixture.transform.localScale=new Vector3(1.6f,1.2f,.7f);
   RecoveryUnclearedProps.Refresh();var cleared=fixture.transform.Find("Cleared primitive replacement");
   report+=(cleared&&!fixture.GetComponent<Renderer>().enabled?"PASS ":"FAIL ")+"uncleared prop replacement fixture="+fixtureName+"\n";
   var gallery=Camera.main;var gp=gallery.transform.position;var gr=gallery.transform.rotation;gallery.transform.position=fixture.transform.position+new Vector3(1.5f,.8f,-3);gallery.transform.LookAt(fixture.transform.position);CaptureView(Path.Combine(dir,"cleared-"+fixtureName.Split(' ')[0]+".png"));gallery.transform.SetPositionAndRotation(gp,gr);Destroy(fixture);yield return null;
  }
  foreach(var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
  {if(t.name.StartsWith("Independent replacement "))experimental++;if(t.name=="Farm Building Set")foreach(var r in t.GetComponentsInChildren<Renderer>())if(r.enabled&&!r.forceRenderingOff&&r.gameObject.activeInHierarchy)farmVisible++;}
  report+=(farmVisible>0&&experimental==0?"PASS ":"INFO ")+"normal retained-farm renderers="+farmVisible+"; experimental building roots="+experimental+"\n";
  yield return new WaitForSecondsRealtime(2);
  report+=(CaptureView(Path.Combine(dir,"normal-idle.png"))?"PASS ":"FAIL ")+"normal idle camera capture before forced hand poses\n";
  foreach(var p in poses){var renderer=p.GetComponent<SkinnedMeshRenderer>();report+="Mesh="+renderer.sharedMesh.name+"; vertices="+renderer.sharedMesh.vertexCount+"; bones="+renderer.bones.Length+"\n";}
  // Exercise normal hay harvesting input, not unrelated legacy prop carrying.
  var owner=FindObjectsByType<NeedleInAHaystack.PhysicsPlayerController>(FindObjectsSortMode.None).FirstOrDefault(p=>p.IsOwner);
  var director=HaystackDirector.ActiveLocalDirector;var mouse=UnityEngine.InputSystem.Mouse.current;
  if(owner&&director&&mouse!=null){
   var home=owner.transform.position;float yaw=owner.transform.eulerAngles.y;
   owner.ServerCommandTeleport(director.DomeCenterWorld+new Vector3(0,1,-director.DomeRadius-.5f),0);
   yield return new WaitForSecondsRealtime(2);
   var items=owner.GetComponent<NeedleInAHaystack.HandheldItemController>();
   UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState().WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
   yield return new WaitForSecondsRealtime(1);
   report+=(items&&items.HasAnyHeldItem?"PASS ":"FAIL ")+"normal mouse hay pickup; acceptsInput="+owner.AcceptGameplayInput+"; camera="+owner.ViewCamera.transform.position+"; dome="+director.DomeCenterWorld+"; radius="+director.DomeRadius+"\n";
   CaptureView(Path.Combine(dir,"input-pickup.png"));
   UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState());
   owner.ServerCommandTeleport(owner.transform.position,180);
   yield return new WaitForSecondsRealtime(.5f);
   UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState().WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
   yield return new WaitForSecondsRealtime(.7f);
   UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState());
   report+=(items&&!items.HasAnyHeldItem?"PASS ":"FAIL ")+"normal mouse hay release\n";
   CaptureView(Path.Combine(dir,"input-release.png"));
   owner.ServerCommandTeleport(home,yaw);yield return new WaitForSecondsRealtime(1);
  }else report+="FAIL hay input prerequisites\n";
  foreach(var p in poses)p.TestGrip=0; yield return new WaitForSecondsRealtime(.5f);
  foreach(var p in poses)foreach(var h in p.auditHands)
  {
   var camera=Camera.main;
   float dot=Vector3.Dot(h.palmLocal,h.frameLocal);
   if(camera&&p.rig){
    var inward=camera.transform.right*(h.left?1:-1);
    float palmIn=Vector3.Dot(h.wrist.TransformDirection(h.palmLocal),inward);
    var thumb=p.GetComponent<SkinnedMeshRenderer>().bones.FirstOrDefault(t=>t&&t.name=="Toon "+(h.left?"L ":"R ")+"F1C");
    float thumbUp=thumb?Vector3.Dot(thumb.position-h.wrist.position,camera.transform.up):-1;
    report+=(palmIn>.95f&&thumbUp>0?"PASS ":"FAIL ")+(h.left?"LEFT":"RIGHT")+" palms inward / thumb up: inward="+palmIn.ToString("F3")+" thumbHeight="+thumbUp.ToString("F3")+"\n";
   }
   report+=(dot>.99f?"PASS ":"FAIL ")+(h.left?"LEFT":"RIGHT")+" palm/frameDot="+dot.ToString("F3")+"; palmCameraDot="+(camera?Vector3.Dot(h.wrist.TransformDirection(h.palmLocal),camera.transform.forward):0).ToString("F3")+"; chirality="+h.chirality.ToString("G6")+"\n";
  }
  foreach(var p in poses){var a=p.auditHands.Find(h=>h.left);var b=p.auditHands.Find(h=>!h.left);report+=(a!=null&&b!=null&&a.chirality*b.chirality<0?"PASS ":"FAIL ")+"opposite geometric handedness\n";}
  yield return new WaitForSecondsRealtime(2);bool capturesOk=CaptureView(Path.Combine(dir,"open.png"));yield return new WaitForEndOfFrame();
  // A wider audit lens reveals thumbs below the normal first-person frame.
  // Restore the player's actual lens immediately; gameplay framing is unchanged.
  var auditCamera=Camera.main;
  if(auditCamera){float fov=auditCamera.fieldOfView;try{auditCamera.fieldOfView=105;capturesOk&=CaptureView(Path.Combine(dir,"orientation-audit-wide.png"));}finally{auditCamera.fieldOfView=fov;}}
  var leftBone=poses.SelectMany(p=>p.GetComponent<SkinnedMeshRenderer>().bones).FirstOrDefault(t=>t&&t.name=="Toon L F2A");
  var rightBone=poses.SelectMany(p=>p.GetComponent<SkinnedMeshRenderer>().bones).FirstOrDefault(t=>t&&t.name=="Toon R F2A");
  var leftRest=leftBone?leftBone.localRotation:Quaternion.identity;var rightRest=rightBone?rightBone.localRotation:Quaternion.identity;
  foreach(var p in poses){p.TestLeftGrip=1;p.TestRightGrip=0;}
  yield return new WaitForSecondsRealtime(1);capturesOk&=CaptureView(Path.Combine(dir,"left-only.png"));yield return new WaitForEndOfFrame();
  float ld=leftBone?Quaternion.Angle(leftRest,leftBone.localRotation):0,rd=rightBone?Quaternion.Angle(rightRest,rightBone.localRotation):0;
  report+=(ld>20&&rd<.5f?"PASS ":"FAIL ")+"left-only grip: left="+ld+"; right="+rd+"\n";
  foreach(var p in poses){p.TestLeftGrip=0;p.TestRightGrip=1;}
  yield return new WaitForSecondsRealtime(1);capturesOk&=CaptureView(Path.Combine(dir,"right-only.png"));yield return new WaitForEndOfFrame();
  ld=leftBone?Quaternion.Angle(leftRest,leftBone.localRotation):0;rd=rightBone?Quaternion.Angle(rightRest,rightBone.localRotation):0;
  report+=(rd>20&&ld<.5f?"PASS ":"FAIL ")+"right-only grip: left="+ld+"; right="+rd+"\n";
  foreach(var p in poses){p.TestLeftGrip=-1;p.TestRightGrip=-1;}
  var bone=poses.SelectMany(p=>p.GetComponent<SkinnedMeshRenderer>().bones).FirstOrDefault(t=>t&&t.name.Contains("Toon")&&t.name.EndsWith("F2A"));
  var before=bone?bone.localRotation:Quaternion.identity;
  foreach(var p in poses)p.TestGrip=1;
  yield return new WaitForSecondsRealtime(2);capturesOk&=CaptureView(Path.Combine(dir,"grip.png"));yield return new WaitForEndOfFrame();
  float rotation=bone?Quaternion.Angle(before,bone.localRotation):0;report+=(poses.Length>0&&poses.Any(p=>p.rig)&&rotation>20?"PASS ":"FAIL ")+"source finger joints follow grip pose; rotation="+rotation+"\n";
  foreach(var p in poses)p.TestGrip=-1;
  report+=(capturesOk?"PASS ":"FAIL ")+"non-black actual camera render captures (SRP render request, overlay UI excluded)\n";
  File.WriteAllText(Path.Combine(dir,"checks.txt"),report+"Scope: real mouse hay pickup/drop, runtime effects, replacement fixtures and forced poses; legacy prop carrying not covered.\n");
  var player=FindObjectsByType<NeedleInAHaystack.PhysicsPlayerController>(FindObjectsSortMode.None).FirstOrDefault(p=>p.IsOwner);
  if(player){
   player.transform.position += player.transform.forward*10f+Vector3.up*2f; var rootBody=player.GetComponent<Rigidbody>();if(rootBody)rootBody.position=player.transform.position;
   yield return new WaitForSecondsRealtime(3);
   var standing=player.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r=>r.sharedMesh&&r.sharedMesh.name=="Original replacement edited continuous body and gloves");
   if(standing){var cam=Camera.main;var oldPos=cam.transform.position;var oldRot=cam.transform.rotation;float oldFov=cam.fieldOfView;var shadow=standing.shadowCastingMode;standing.shadowCastingMode=ShadowCastingMode.On;var center=player.transform.position+Vector3.up*1.05f;cam.transform.position=center+player.transform.forward*2.6f+Vector3.up*.2f;cam.transform.LookAt(center);cam.fieldOfView=45;CaptureView(Path.Combine(dir,"simple-character-standing.png"));standing.shadowCastingMode=shadow;cam.transform.SetPositionAndRotation(oldPos,oldRot);cam.fieldOfView=oldFov;}
   
   yield return new WaitForSecondsRealtime(2);player.ServerCommandCannonRagdollView();player.ServerSetCollapsed(true);yield return new WaitForSecondsRealtime(7);
   var rag=player.GetComponent<NeedleInAHaystack.CrewRagdoll>();
   var body=player.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r=>r.sharedMesh&&r.sharedMesh.name=="Original replacement edited continuous body and gloves");
   report+="Collapsed="+player.IsCollapsed+"; Ragdoll="+(rag&&rag.IsRagdolling)+"; AnatomicalBody="+(body!=null)+"\n";
   CaptureView(Path.Combine(dir,"collapsed-player-camera.png"));
   if(body){
    var c=Camera.main;var pos=c.transform.position;var rot=c.transform.rotation;float fov=c.fieldOfView;
    var center=body.bounds.center;c.transform.position=center+new Vector3(1.8f,1.7f,-2.2f);c.transform.LookAt(center);c.fieldOfView=48;
    CaptureView(Path.Combine(dir,"collapsed-body-audit.png"));c.transform.SetPositionAndRotation(pos,rot);c.fieldOfView=fov;
    report+="BodyBounds="+body.bounds+"\n";
    foreach(var auditBone in body.bones)if(auditBone)report+="Bone="+auditBone.name+"; pos="+auditBone.position+"; collider="+(auditBone.GetComponent<Collider>()?auditBone.GetComponent<Collider>().bounds.ToString():"none")+"\n";
   }
   player.ServerSetCollapsed(false);yield return new WaitForSecondsRealtime(3);CaptureView(Path.Combine(dir,"recovered-player-camera.png"));report+="Recovered="+(!player.IsCollapsed)+"\n";
  }
  File.WriteAllText(Path.Combine(dir,"checks.txt"),report+"Scope: real mouse hay pickup/drop and collapse/recovery; gallery/audit captures use separate framing.\n");
  yield return new WaitForSecondsRealtime(2);Application.Quit();
 }
 public static bool CaptureView(string path)
 {
  var camera=Camera.main;if(!camera)return false;
  var target=RenderTexture.GetTemporary(1280,720,24,RenderTextureFormat.ARGB32);
  var previous=RenderTexture.active;Texture2D image=null;
  try
  {
   // Read the actual game camera stack, even when a background window has no swap-chain frame.
   RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=target});
   RenderTexture.active=target;image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();
   bool visible=image.GetPixels32().Any(p=>p.r+p.g+p.b>24);File.WriteAllBytes(path,image.EncodeToPNG());return visible;
  }
  finally{RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);if(image)Destroy(image);}
 }
}

