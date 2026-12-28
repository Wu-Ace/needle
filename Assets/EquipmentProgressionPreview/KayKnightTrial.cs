#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Collections.Generic;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;

[DefaultExecutionOrder(390)]
internal sealed class KayKnightTrial : MonoBehaviour {
 const string Base="Assets/EquipmentProgressionPreview/KayKit/";
 internal const string Attack="Melee_2H_Attack_Slice",RunAttack="Melee_2H_Attack_Chop";
 internal static readonly string[] Combo={Attack,RunAttack,"Melee_2H_Attack_Stab","Melee_2H_Attack_Spin"};
 internal static readonly string MeleePath=Base+"Knight/Rig_Medium_CombatMelee.fbx";
 internal static AnimationClip Find(string path,string name)=>AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c=>!c.name.StartsWith("__preview__")&&c.name.EndsWith(name));
 PhysicsPlayerController owner; GameObject knight,sword; Material mat;
 sealed class Rig {public GameObject root; public (Transform src,Transform dst)[] bones; public AnimationClip[] clips;}
 readonly Dictionary<string,Rig> rigs=new Dictionary<string,Rig>();
 internal Transform Hand; Transform head; Quaternion forwardHead;
 float strideClock;
 Vector3 bladeLocal,prevTip,prevGrip; Transform bladeMesh; TrailRenderer trail; Material trailMat;
 bool sweeping; readonly HashSet<int> struck=new();
 internal Vector3 CameraMotion; Vector3 cameraVelocity;
 void PrepareBlade(){
    var mf=sword.GetComponentInChildren<MeshFilter>(); if(!mf)return;
    bladeMesh=mf.transform;float far=-1;
    var bounds=mf.sharedMesh.bounds;var e=bounds.extents;Vector3 axis=e.x>e.y&&e.x>e.z?Vector3.right*e.x:e.y>e.z?Vector3.up*e.y:Vector3.forward*e.z;foreach(var v in new[]{bounds.center+axis,bounds.center-axis}){float d=(bladeMesh.TransformPoint(v)-Hand.position).sqrMagnitude;if(d>far){far=d;bladeLocal=v;}}
    var tip=new GameObject("Blade edge");tip.transform.SetParent(bladeMesh,false);tip.transform.localPosition=bladeLocal;
    trail=tip.AddComponent<TrailRenderer>();trail.time=.085f;trail.startWidth=.18f;trail.endWidth=.008f;trail.minVertexDistance=.015f;
    trailMat=new Material(Shader.Find("Sprites/Default"));trail.sharedMaterial=trailMat;
    trail.startColor=new Color(1,.86f,.47f,.84f);trail.endColor=new Color(1,.95f,.7f,0);trail.emitting=false;
 }
 void BladeContact(float phase){
    if(!trail)return;
    var tip=trail.transform.position;var grip=Hand.position;
    bool active=phase>=.15f && phase<=.78f;
    if(!active){sweeping=false;struck.Clear();trail.emitting=false;}
    else{
       if(!sweeping){trail.Clear();trail.emitting=true;}
       int steps=Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(prevTip,tip)/.045f),1,48);
       for(int i=1;i<=steps;i++){float t=i/(float)steps;
          Vector3 a=Vector3.Lerp(prevGrip,grip,t), b=Vector3.Lerp(prevTip,tip,t),d=b-a;
          if(d.sqrMagnitude>.0001f)HayEnemies.Sweep(new Ray(a,d),2f*d.magnitude,struck);
       }
       sweeping=true;
    }
    prevGrip=grip;prevTip=tip;
 }

 internal string LastClip,LegClip;internal float GunSampleTime;
 internal static bool Visible(PhysicsPlayerController player)=>player && player.TryGetComponent<KayKnightTrial>(out var k)&&k.knight && k.knight.activeSelf &&
    (EquipmentFieldTrial.GunSelected || !HaystackDirector.ActiveLocalDirector || HaystackDirector.ActiveLocalDirector.GetEquippedTool(player.OwnerClientId)!=HayTool.Katana);
 static string Key(Transform t)=>t.name.Replace("_",".").ToLowerInvariant();
 void Awake(){
 owner=GetComponent<PhysicsPlayerController>();
 var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Base+"Knight/Knight.fbx"); if(!prefab)return;
 knight=Instantiate(prefab,transform,false);knight.name="KayKit Knight";
 foreach(var a in knight.GetComponentsInChildren<Animator>())a.enabled=false;
 var renderers=knight.GetComponentsInChildren<Renderer>();var b=renderers[0].bounds;
 foreach(var r in renderers)b.Encapsulate(r.bounds);
 var pivot=knight.transform;float scale=1.85f/Mathf.Max(.01f,b.size.y);
 pivot.position+=transform.position-new Vector3(b.center.x,b.min.y,b.center.z);
 pivot.localPosition*=scale;pivot.localScale*=scale;
 mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(Base+"Knight/knight_texture.png");
 foreach(var r in renderers)r.sharedMaterials=r.sharedMaterials.Select(_=>mat).ToArray();
 var bones=knight.GetComponentsInChildren<Transform>(true);head=bones.FirstOrDefault(t=>Key(t)=="head");if(head)forwardHead=Quaternion.Inverse(transform.rotation)*head.rotation;Hand=bones.FirstOrDefault(t=>Key(t)=="handslot.r");if(!Hand)return;
 var prop=AssetDatabase.LoadAssetAtPath<GameObject>(Base+"Knight/sword_2handed.fbx");sword=Instantiate(prop,Hand,false);sword.name="KayKit Greatsword";
 // The character hand slot is a bone. Cancel FBX scene-unit scaling.
 var st=sword.transform;float world=st.lossyScale.x; if(world>0)st.localScale/=world;
 var sr=sword.GetComponentsInChildren<Renderer>();foreach(var r in sr)r.sharedMaterials=r.sharedMaterials.Select(_=>mat).ToArray();
 var bb=sr[0].bounds;foreach(var r in sr)bb.Encapsulate(r.bounds);st.localScale*=2.5f/Mathf.Max(.01f,bb.size.magnitude);
 PrepareBlade();sword.SetActive(false);
 }
 void Sample(string path,string clip,float time,bool legsOnly=false){
 if(!rigs.TryGetValue(path,out var rig)){
 var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!prefab)return;
 var root=Instantiate(prefab,transform,false);root.hideFlags=HideFlags.HideAndDontSave;
 foreach(var r in root.GetComponentsInChildren<Renderer>(true))r.enabled=false;
 foreach(var a in root.GetComponentsInChildren<Animator>(true))a.enabled=false;
 var dst=knight.GetComponentsInChildren<Transform>(true).GroupBy(Key).ToDictionary(g=>g.Key,g=>g.First());
 var pairs=root.GetComponentsInChildren<Transform>(true).Where(t=>t!=root.transform && dst.ContainsKey(Key(t)) && (Key(t)=="root"|| t.parent && t.IsChildOf(root.transform) && !t.GetComponent<Renderer>())).Select(t=>(t,dst[Key(t)])).ToArray();
 rig=rigs[path]=new Rig{root=root,bones=pairs,clips=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__")).ToArray()};
 }
 var c=System.Array.Find(rig.clips,x=>x.name.EndsWith(clip));if(!c||c.length<=0)return;
 c.SampleAnimation(rig.root,Mathf.Repeat(time,c.length));
 foreach(var (a,b) in rig.bones){var joint=Key(b);if(legsOnly && !(joint=="root" || joint=="hips" || joint.StartsWith("upperleg.") || joint.StartsWith("lowerleg.") || joint.StartsWith("foot.") || joint.StartsWith("toes.")))continue;
 b.localRotation=a.localRotation;if(joint=="hips")b.localPosition=a.localPosition;}
 if(legsOnly)return;
 LastClip=c.name;EquipmentFieldTrial.FullBodyClip=EquipmentFieldTrial.SampledMotion=path+"#"+c.name;
 }
 void ApplyArmedSteps(float speed,Vector3 local){
    LegClip=null;
    if(speed>.12f && (owner.IsGrounded || !owner.TryGetComponent<Rigidbody>(out var groundBody) || Mathf.Abs(groundBody.linearVelocity.y)<.7f)){
       bool side=Mathf.Abs(local.x)>.65f*Mathf.Abs(local.z);
       LegClip=side?(local.x<0?"Running_Strafe_Left":"Running_Strafe_Right"):local.z<0?"Walking_Backwards":speed>3?"Running_A":"Walking_A";
       strideClock+=Time.deltaTime*Mathf.Clamp(speed/(side?3.6f:2.8f),.42f,1.55f);
       Sample(Base+"Knight/Rig_Medium_Movement"+(side||local.z<0?"Advanced":"Basic")+".fbx",LegClip,strideClock,true);
    }
 }
 Transform[] joints; Quaternion[] shown,from; Vector3[] positions,starts;string previousPose;float blend;
 void BlendPose(){
    string pose=LastClip+"/"+LegClip;
    if(joints==null){
        joints=knight.GetComponentsInChildren<Transform>(true).Where(t=>!t.IsChildOf(sword.transform)).ToArray();
        shown=joints.Select(t=>t.localRotation).ToArray();positions=joints.Select(t=>t.localPosition).ToArray();
        from=new Quaternion[joints.Length];starts=new Vector3[joints.Length];
    }
    if(previousPose!=pose){previousPose=pose;blend=0;System.Array.Copy(shown,from,shown.Length);System.Array.Copy(positions,starts,positions.Length);}
    blend=Mathf.Min(1,blend+Time.deltaTime/(LastClip!=null&&LastClip.Contains("Shoot")?.055f:.13f));
    float w=Mathf.SmoothStep(0,1,blend);
    for(int i=0;i<joints.Length;i++){
        var t=joints[i];shown[i]=Quaternion.Slerp(from[i],t.localRotation,w);positions[i]=Vector3.Lerp(starts[i],t.localPosition,w);
        t.SetLocalPositionAndRotation(positions[i],shown[i]);
    }
 }
 void LateUpdate(){
 if(!Hand||!owner||!owner.IsSpawned)return;var farm=HaystackDirector.ActiveLocalDirector;if(!farm)return;
 bool originalKatana=farm.GetEquippedTool(owner.OwnerClientId)==HayTool.Katana && !EquipmentFieldTrial.GunSelected;
 knight.SetActive(!originalKatana);
 if(originalKatana){BladeContact(-1);return;}
 var speed=owner.TryGetComponent<Rigidbody>(out var rb)?Vector3.ProjectOnPlane(rb.linearVelocity,Vector3.up).magnitude:0;
 var local=rb?owner.transform.InverseTransformDirection(Vector3.ProjectOnPlane(rb.linearVelocity,Vector3.up)):Vector3.zero;
 var desired=new Vector3(Mathf.Clamp(-local.x*.014f,-.08f,.08f),Mathf.Clamp(-(rb?rb.linearVelocity.y:0)*.038f,-.19f,.16f),-Mathf.Clamp(speed*.032f,0,.23f));
 CameraMotion=Vector3.SmoothDamp(CameraMotion,desired,ref cameraVelocity,.13f);
 if(EquipmentFieldTrial.KnightGun(owner,Hand,out var clip,out var time)){
    GunSampleTime=time;BladeContact(-1);
    sword.SetActive(false);Sample(Base+"Rig_Medium_CombatRanged.fbx",clip,time);
    ApplyArmedSteps(speed,local);BlendPose();if(head)head.rotation=transform.rotation*forwardHead;
    EquipmentFieldTrial.KnightGun(owner,Hand,out _,out _);return;
 }

 bool blade=farm.GetEquippedTool(owner.OwnerClientId)==HayTool.Katana;sword.SetActive(blade);
 if(blade){
    bool attacking=farm.KatanaComboPhase>=0;
    var attack=farm.KnightMove;
    Sample(MeleePath,attacking?attack:"Melee_2H_Idle",attacking?farm.KatanaComboPhase*farm.KnightAttackDuration:Time.time);
    bool spinning=attacking&&attack==Combo[3];
    if(spinning)LegClip=null;else ApplyArmedSteps(speed,local);
    BlendPose();if(head&&!spinning)head.rotation=transform.rotation*forwardHead;
    BladeContact(farm.KatanaComboPhase);
    return;
 }
 BladeContact(-1);if(speed>.25f)Sample(Base+"Knight/Rig_Medium_MovementBasic.fbx",speed>3?"Running_A":"Walking_A",Time.time);
 else Sample(MeleePath,"Melee_2H_Idle",Time.time);
 }
 void OnDestroy(){if(trailMat)Destroy(trailMat);if(mat)Destroy(mat);if(knight)Destroy(knight);foreach(var r in rigs.Values)if(r.root)Destroy(r.root);}
}
#endif
