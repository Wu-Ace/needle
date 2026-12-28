using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using NeedleInAHaystack;
using UnityEngine;
using UnityEngine.Rendering;

// Rigged toon hand by marmouille, CC BY 3.0; credit distributed with runtime.
public static class RecoveryToonHands
{
 [Serializable] class Data {public Vector3[] vertices;public int[] triangles;public Weight[] weights;public Bone[] bones;}
 [Serializable] class Weight {public string[] bones;public float[] values;}
 [Serializable] class Bone {public string name,parent;public Vector3 head,tail;}
 static Data data;static Material glove,cuff,welt;
 static readonly HashSet<FirstPersonArmsRig> seated=new HashSet<FirstPersonArmsRig>();
 internal sealed class SweepModel
 {
  internal Transform Root;
  internal Mesh Mesh;
  internal Renderer Renderer;
  internal Transform[] Fingers;
  internal Quaternion[] Rest;
 }

 internal static SweepModel CreateSweepModel(Transform parent, int layer, bool left)
 {
  if(data==null)
  {
   var path=Path.Combine(RecoveryArt.PayloadPath,"Hands/toon-hand.json");
   if(!File.Exists(path))return null;
   data=JsonUtility.FromJson<Data>(File.ReadAllText(path));
  }
  if(!glove)
  {
   var shader=Shader.Find("Universal Render Pipeline/Lit");
   if(!shader)return null;
   glove=new Material(shader){name="Rapid Sweep glove"};
   glove.SetColor("_BaseColor",new Color(.78f,.65f,.37f));
   cuff=new Material(shader){name="Toon dark cuff"};
   cuff.SetColor("_BaseColor",new Color(.025f,.10f,.12f));
  }
  var authoredHand=Array.Find(data.bones,b=>b.name=="Hand");
  var middle=Array.Find(data.bones,b=>b.name=="F3A");
  Vector3 palm=Vector3.Cross(Array.Find(data.bones,b=>b.name=="F2A").head-Array.Find(data.bones,b=>b.name=="F5A").head,middle.head-authoredHand.head);
  Quaternion frame=Quaternion.Inverse(Quaternion.LookRotation(palm, middle.head-authoredHand.head));
  Vector3 Fit(Vector3 point)
  {
   Vector3 fitted=frame*(point-authoredHand.head)*.0155f;
   if(left)fitted.x=-fitted.x;
   return fitted;
  }

  var root=new GameObject("Rapid Sweep 3D glove"){layer=layer}.transform;
  root.SetParent(parent,false);
  var bones=new List<Transform>{root};
  var indices=new Dictionary<string,int>{{"Hand",0}};
  foreach(var source in data.bones)
  {
   if(source.name=="Hand"||source.name.StartsWith("CTRL"))continue;
   var joint=new GameObject(source.name){layer=layer}.transform;
   joint.SetParent(root,false);
   joint.localPosition=Fit(source.head);
   joint.localRotation=Quaternion.LookRotation(Fit(source.tail)-Fit(source.head),Vector3.forward);
   indices.Add(source.name,bones.Count);
   bones.Add(joint);
  }
  foreach(var source in data.bones)
   if(indices.TryGetValue(source.name,out int index)&&index>0&&source.parent!=null&&indices.TryGetValue(source.parent,out int parentIndex))
    bones[index].SetParent(bones[parentIndex],true);

  var vertices=Array.ConvertAll(data.vertices,v=>Fit(v));
  var weights=new BoneWeight[vertices.Length];
  for(int v=0;v<vertices.Length;v++)
  {
   var source=data.weights[v];
   var ids=new int[4];
   var amounts=new float[4];
   float sum=0f;
   for(int j=0;j<Math.Min(4,source.bones.Length);j++)
   {
    ids[j]=indices.TryGetValue(source.bones[j],out int index)?index:0;
    sum+=amounts[j]=source.values[j];
   }
   if(sum<=0f)sum=amounts[0]=1f;
   weights[v]=new BoneWeight{boneIndex0=ids[0],boneIndex1=ids[1],boneIndex2=ids[2],boneIndex3=ids[3],
    weight0=amounts[0]/sum,weight1=amounts[1]/sum,weight2=amounts[2]/sum,weight3=amounts[3]/sum};
  }
  var triangles=(int[])data.triangles.Clone();
  if(left)
   for(int i=0;i<triangles.Length;i+=3)
    (triangles[i+1],triangles[i+2])=(triangles[i+2],triangles[i+1]);
  var bind=bones.ConvertAll(b=>b.worldToLocalMatrix*root.localToWorldMatrix);
  var mesh=new Mesh{name="Rapid Sweep rigged glove",vertices=vertices,triangles=triangles,boneWeights=weights,bindposes=bind.ToArray()};
  mesh.RecalculateNormals();
  mesh.RecalculateBounds();
  var skin=root.gameObject.AddComponent<SkinnedMeshRenderer>();
  skin.sharedMesh=mesh;
  skin.sharedMaterial=glove;
  skin.bones=bones.ToArray();
  skin.rootBone=root;
  skin.localBounds=new Bounds(Vector3.up*.12f,Vector3.one*.65f);
  skin.shadowCastingMode=ShadowCastingMode.Off;
  skin.receiveShadows=false;
  bones.RemoveAt(0);
  return new SweepModel{Root=root,Mesh=mesh,Renderer=skin,Fingers=bones.ToArray(),Rest=bones.ConvertAll(b=>b.localRotation).ToArray()};
 }

 static Data smoothHand;
 // One Loop subdivision of the closed authored surface. Both faces of an edge
 // share one midpoint and one set of skin weights, including during swelling.
 static Data SubdivideHand(Data source)
 {
  var points=new List<Vector3>(source.vertices);
  var weights=new List<Weight>(source.weights);
  var neighbors=new HashSet<int>[points.Count];
  for(int i=0;i<neighbors.Length;i++)neighbors[i]=new HashSet<int>();
  var mids=new Dictionary<(int,int),int>();
  var faces=new List<int>(source.triangles.Length*4);
  int Edge(int a,int b,int opposite)
  {
   neighbors[a].Add(b);neighbors[b].Add(a);
   var key=(Math.Min(a,b),Math.Max(a,b));
   if(mids.TryGetValue(key,out int index)){points[index]+=source.vertices[opposite]/8f;return index;}
   index=points.Count;mids[key]=index;
   points.Add((source.vertices[a]+source.vertices[b])*.375f+source.vertices[opposite]/8f);
   var mix=new Dictionary<string,float>();
   foreach(int vertex in new[]{a,b})
   {
    var w=source.weights[vertex];
    for(int k=0;k<w.bones.Length;k++){mix.TryGetValue(w.bones[k],out float prior);mix[w.bones[k]]=prior+w.values[k];}
   }
   var sorted=new List<KeyValuePair<string,float>>(mix);sorted.Sort((x,y)=>y.Value.CompareTo(x.Value));
   int count=Math.Min(4,sorted.Count);var merged=new Weight{bones=new string[count],values=new float[count]};
   for(int k=0;k<count;k++){merged.bones[k]=sorted[k].Key;merged.values[k]=sorted[k].Value;}
   weights.Add(merged);return index;
  }
  var t=source.triangles;
  for(int i=0;i<t.Length;i+=3)
  {
   int a=t[i],b=t[i+1],c=t[i+2],ab=Edge(a,b,c),bc=Edge(b,c,a),ca=Edge(c,a,b);
   faces.AddRange(new[]{a,ab,ca,ab,b,bc,ca,bc,c,ab,bc,ca});
  }
  for(int i=0;i<neighbors.Length;i++)
  {
   int n=neighbors[i].Count;if(n==0)continue;
   float beta=n==3?3f/16:3f/(8*n);
   Vector3 sum=Vector3.zero;foreach(int j in neighbors[i])sum+=source.vertices[j];
   points[i]=source.vertices[i]*(1-n*beta)+sum*beta;
  }
  return new Data{bones=source.bones,vertices=points.ToArray(),weights=weights.ToArray(),triangles=faces.ToArray()};
 }
 internal static SkinnedMeshRenderer PreparedHands { get; private set; }
 public static bool Replace(SkinnedMeshRenderer target)
 {
  using var build = BuildHands(target);
  while (build.MoveNext()) if (build.Current) return true;
  return false;
 }

 // A true result is emitted only after the complete skin is installed.
 internal static IEnumerator<bool> BuildHands(SkinnedMeshRenderer target)
 {
  var path=Path.Combine(RecoveryArt.PayloadPath,"Hands/toon-hand.json");if(!File.Exists(path))yield break;
  if(data==null)data=JsonUtility.FromJson<Data>(File.ReadAllText(path));
  var handData=smoothHand ?? (smoothHand=SubdivideHand(data));
  // Both hands use the same five bind-space finger segments for every vertex.
  var fingerStarts = new Bone[5];
  var fingerEnds = new Bone[5];
  for (int digit = 0; digit < fingerStarts.Length; digit++)
  {
   string prefix = "F" + (digit + 1);
   string startName = prefix + "A", endName = prefix + "B";
   fingerStarts[digit] = Array.Find(handData.bones, bone => bone.name == startName);
   fingerEnds[digit] = Array.Find(handData.bones, bone => bone.name == endName);
  }
  var animator=Array.Find(target.transform.root.GetComponentsInChildren<Animator>(true),a=>a.isHuman);if(!animator)yield break;
  double sliceStart = Time.realtimeSinceStartupAsDouble;
  var old=target.bones;var bind=target.sharedMesh.bindposes;if(bind.Length!=old.Length)yield break;
  var bones=new List<Transform>(old);var binds=new List<Matrix4x4>(bind);var weltNormals=new Dictionary<int,Vector3>();var weltTriangles=new List<int>();var swollenOffsets=new List<Vector3>();var extras=new Dictionary<int,Vector3>[36];for(int k=0;k<extras.Length;k++)extras[k]=new Dictionary<int,Vector3>();var verts=new List<Vector3>();var weights=new List<BoneWeight>();var tris=new List<int>();var sleeves=new List<int>();
  var driver=target.gameObject.AddComponent<RecoveryToonFingerPose>();driver.enabled=false;driver.rig=target.GetComponentInParent<FirstPersonArmsRig>();
  if(driver.rig&&seated.Add(driver.rig))
  {var field=typeof(FirstPersonArmsRig).GetField("handRest",BindingFlags.NonPublic|BindingFlags.Instance);if(field!=null){var position=(Vector3)field.GetValue(driver.rig);position.x*=.85f;position.y+=.18f;field.SetValue(driver.rig,position);}}
  foreach(bool left in new[]{true,false})
  {
   var hand=animator.GetBoneTransform(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);var lower=animator.GetBoneTransform(left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm);
   int hi=Array.FindIndex(old,b=>b&&hand&&b.name==hand.name),li=Array.FindIndex(old,b=>b&&lower&&b.name==lower.name);if(hi<0||li<0)yield break;hand=old[hi];
   var hr=bind[hi].inverse;Vector3 wrist=hr.MultiplyPoint3x4(Vector3.zero),forward=wrist-bind[li].inverse.MultiplyPoint3x4(Vector3.zero);
   Vector3 normal=Vector3.ProjectOnPlane(hr.MultiplyVector(Vector3.forward),forward).normalized;if(normal.sqrMagnitude<.1f)normal=Vector3.ProjectOnPlane(Vector3.up,forward).normalized;
   var sh=Array.Find(handData.bones,b=>b.name=="Hand");var middle=Array.Find(handData.bones,b=>b.name=="F3A");Func<Vector3,Vector3> mirror=p=>new Vector3(left?p.x:-p.x,p.y,p.z);
   Vector3 sourceForward=middle.head-sh.head;
   Vector3 sourcePalm=Vector3.Cross(Array.Find(handData.bones,b=>b.name=="F2A").head-Array.Find(handData.bones,b=>b.name=="F5A").head,sourceForward).normalized;
   // Reflect the authored palm normal together with the mesh. A cross product
   // recomputed after reflection reverses it, accidentally showing the hand's back.
   Vector3 sf=mirror(sourceForward),sn=mirror(sourcePalm);
   Quaternion align=Quaternion.LookRotation(forward,normal)*Quaternion.Inverse(Quaternion.LookRotation(sf,sn));const float scale=.0155f;Func<Vector3,Vector3> fit=p=>wrist+align*mirror(p-sh.head)*scale;
   float chirality=Vector3.Dot(Vector3.Cross(fit(Array.Find(handData.bones,b=>b.name=="F2A").head)-wrist,fit(Array.Find(handData.bones,b=>b.name=="F5A").head)-wrist),fit(Array.Find(handData.bones,b=>b.name=="F1C").tail)-wrist);
   driver.auditHands.Add(new RecoveryToonFingerPose.AuditHand{left=left,wrist=hand,restScale=hand.localScale,forwardLocal=bind[hi].MultiplyVector(align*sf).normalized,palmLocal=bind[hi].MultiplyVector(align*mirror(sourcePalm)).normalized,frameLocal=bind[hi].MultiplyVector(normal).normalized,chirality=chirality});
   var lookup=new Dictionary<string,int>{{"Hand",hi}};var created=new Dictionary<string,Transform>();
   foreach(var sb in handData.bones)
   {
    if(sb.name=="Hand"||sb.name.StartsWith("CTRL"))continue;
    var t=new GameObject("Toon "+(left?"L ":"R ")+sb.name).transform;t.SetParent(hand,false);
    var rest=Matrix4x4.TRS(fit(sb.head),align*Quaternion.LookRotation(mirror(sb.tail-sb.head),sn),Vector3.one);
    t.localPosition=bind[hi].MultiplyPoint3x4(fit(sb.head));t.localRotation=Quaternion.Inverse(hr.rotation)*rest.rotation;
    lookup[sb.name]=bones.Count;bones.Add(t);binds.Add(rest.inverse);created[sb.name]=t;
   }
   foreach(var sb in handData.bones)if(created.TryGetValue(sb.name,out var t))
   {if(sb.parent!=null&&created.TryGetValue(sb.parent,out var parent))t.SetParent(parent,true);driver.Add(t,sb.name,left);}
   int start=verts.Count; var ii=new int[4]; var ww=new float[4];
   for(int v=0;v<handData.vertices.Length;v++)
   {
    if ((v & 63) == 0 && Time.realtimeSinceStartupAsDouble - sliceStart >= .0015)
    {
     yield return false;
     if (!target || !animator) yield break;
     sliceStart = Time.realtimeSinceStartupAsDouble;
    }
    verts.Add(fit(handData.vertices[v]));var w=handData.weights[v];Array.Clear(ii,0,4);Array.Clear(ww,0,4);float sum=0;
    for(int j=0;j<Math.Min(4,w.bones.Length);j++){ii[j]=lookup.TryGetValue(w.bones[j],out var b)?b:hi;ww[j]=w.values[j];sum+=ww[j];}
    if(sum<=0){ii[0]=hi;ww[0]=1;sum=1;}
    Vector3 point=handData.vertices[v];
    // Evaluate swelling in bind space so adjoining vertices share a continuous surface at the knuckles.
    float palm=Mathf.Exp(-.045f*(point.y+1f)*(point.y+1f));
    Vector3 swollen=point+new Vector3(point.x*.12f,0,point.z*.35f)*palm;
    swollenOffsets.Add(fit(swollen)-fit(point));
    for(int digit=0;digit<5;digit++)
    {
     var first=fingerStarts[digit];
     var last=fingerEnds[digit];
     if(first==null||last==null)continue;
     Vector3 axis=last.tail-first.head;
     float t=Mathf.Clamp01(Vector3.Dot(point-first.head,axis)/axis.sqrMagnitude);
     Vector3 radial=point-(first.head+t*axis);
     float influence=Mathf.Exp(-radial.sqrMagnitude*.22f)*Mathf.SmoothStep(0,1,t*4f);
     float digitWeight=0;
     for(int j=0;j<Math.Min(4,w.bones.Length);j++)
      if(w.bones[j].Length>=2 && w.bones[j][0]=='F' && w.bones[j][1]=='1'+digit)digitWeight+=ww[j]/sum;
     Vector3 stretch=axis*(t*digitWeight);
     extras[26+(left?0:5)+digit][start+v]=fit(point+stretch)-fit(point);
     extras[(left?0:5)+digit][start+v]=fit(point+radial*influence)-fit(point);
    }
    weights.Add(new BoneWeight{boneIndex0=ii[0],boneIndex1=ii[1],boneIndex2=ii[2],boneIndex3=ii[3],weight0=ww[0]/sum,weight1=ww[1]/sum,weight2=ww[2]/sum,weight3=ww[3]/sum});
   }
   for(int i=0;i<handData.triangles.Length;i+=3){tris.Add(start+handData.triangles[i]);tris.Add(start+handData.triangles[i+(left?1:2)]);tris.Add(start+handData.triangles[i+(left?2:1)]);}
   // Each welt follows the same skinning weights and swollen surface as its attachment vertex.
   Vector3[] sites={new Vector3(-3,5,3),new Vector3(-1,8,3),new Vector3(2,1,3),new Vector3(-2,-3,3),new Vector3(3,5,3),new Vector3(1,7,3),new Vector3(-4,1,3),new Vector3(0,-1,3)};
   for(int slot=0;slot<sites.Length;slot++)
   {
    var site=sites[slot]+new Vector3(UnityEngine.Random.Range(-.65f,.65f),UnityEngine.Random.Range(-.8f,.8f),0);
    int nearest=0;
    for(int v=1;v<handData.vertices.Length;v++)
     if((handData.vertices[v]-site).sqrMagnitude<(handData.vertices[nearest]-site).sqrMagnitude)nearest=v;
    int anchor=start+nearest, first=verts.Count;
    for(int ring=0;ring<=8;ring++)
     for(int segment=0;segment<=12;segment++)
     {
      float lat=Mathf.PI*ring/8,lon=2*Mathf.PI*segment/12;
      Vector3 sphere=new Vector3(Mathf.Sin(lat)*Mathf.Cos(lon),Mathf.Cos(lat),Mathf.Sin(lat)*Mathf.Sin(lon));
      weltNormals[verts.Count]=sphere;verts.Add(verts[anchor]);weights.Add(weights[anchor]);
      swollenOffsets.Add(swollenOffsets[anchor]);
      for(int finger=left?0:5;finger<(left?5:10);finger++)
       {
        if(extras[finger].TryGetValue(anchor,out var fingerOffset))extras[finger][verts.Count-1]=fingerOffset;
        if(extras[26+finger].TryGetValue(anchor,out var stretch))extras[26+finger][verts.Count-1]=stretch;
       }
      extras[10+(left?0:8)+slot][verts.Count-1]=sphere*.026f;
      if(ring==0 || segment==0)continue;
      int n=verts.Count-1;
      weltTriangles.AddRange(new[]{n-14,n-13,n,n-14,n,n-1});
     }
   }


  }
  if(!glove){var worker=RecoveryArt.Bundle.LoadAsset<GameObject>("assets/built/worker.prefab");var shader=worker.GetComponentInChildren<Renderer>().sharedMaterial.shader;glove=new Material(shader){name="marmouille toon glove"};glove.SetColor("_BaseColor",new Color(.78f,.65f,.37f));cuff=new Material(shader){name="Toon dark cuff"};cuff.SetColor("_BaseColor",new Color(.025f,.10f,.12f));}
  var mesh=new Mesh{name="Original replacement marmouille toon gloves",indexFormat=IndexFormat.UInt32};mesh.SetVertices(verts);mesh.subMeshCount=3;mesh.SetTriangles(tris,0);mesh.SetTriangles(sleeves,1);mesh.SetTriangles(weltTriangles,2);mesh.SetUVs(0,new Vector2[verts.Count]);mesh.boneWeights=weights.ToArray();mesh.bindposes=binds.ToArray();mesh.RecalculateNormals();var normals=mesh.normals;foreach(var entry in weltNormals)normals[entry.Key]=entry.Value;mesh.normals=normals;mesh.RecalculateBounds();mesh.AddBlendShapeFrame("Bee sting",100,swollenOffsets.ToArray(),null,null);var delta=new Vector3[verts.Count];for(int k=0;k<extras.Length;k++){
   if (Time.realtimeSinceStartupAsDouble - sliceStart >= .0015)
   {
    yield return false;
    if (!target) { UnityEngine.Object.Destroy(mesh); yield break; }
    sliceStart = Time.realtimeSinceStartupAsDouble;
   }
   Array.Clear(delta,0,delta.Length);foreach(var pair in extras[k])delta[pair.Key]=pair.Value;mesh.AddBlendShapeFrame("Sting detail "+k,100,delta,null,null);}target.bones=bones.ToArray();target.sharedMesh=mesh;if(!welt){welt=new Material(glove);welt.SetColor("_BaseColor",new Color(.98f,.045f,.09f));}target.sharedMaterials=new[]{glove,cuff,welt};target.localBounds=new Bounds(mesh.bounds.center,mesh.bounds.size+Vector3.one*.3f);
  driver.enabled=true;
  if(driver.rig && driver.rig.GetComponentInParent<PhysicsPlayerController>()?.IsOwner == true) PreparedHands=target;
  Debug.Log("[ToonHands] marmouille CC BY 3.0; vertices="+verts.Count+"; new finger joints="+(bones.Count-old.Length));yield return true;
 }
}
[DefaultExecutionOrder(170)]
public sealed class RecoveryToonFingerPose:MonoBehaviour
{
 public FirstPersonArmsRig rig;
 public float TestGrip=-1;
 public float TestLeftGrip=-1,TestRightGrip=-1;
 public class AuditHand {public bool left;public Transform wrist;public Vector3 restScale;public Vector3 palmLocal,frameLocal,forwardLocal;public float chirality;}
 public readonly List<AuditHand> auditHands=new List<AuditHand>();
 float expires, onset;
 readonly float[] details=new float[36];
 void Pick(int start,int count,int selected,float low,float high)
 {
  while(selected>0)
  {
   int i=start+UnityEngine.Random.Range(0,count);
   if(details[i]!=0)continue;
   details[i]=UnityEngine.Random.Range(low,high);
   selected--;
  }
 }
 SkinnedMeshRenderer swollenGloves;
 MaterialPropertyBlock stingColor;
 public static void StingPlayer(GameObject player,float seconds=2.7f)
 {
  if(!player)return;
  player.GetComponent<NeedleInAHaystack.FarmBroadcastView>()?.Sting(seconds);
  foreach(var rig in player.GetComponentsInChildren<FirstPersonArmsRig>(true))
   if(rig.ViewmodelRenderer)rig.ViewmodelRenderer.GetComponent<RecoveryToonFingerPose>()?.Sting();
 }
 public void BindViewCopy(FirstPersonArmsRig owner,RecoveryToonFingerPose source,Dictionary<Transform,Transform> bones)
 {
  rig=owner;
  foreach(var h in source.auditHands)
   if(bones.TryGetValue(h.wrist,out var wrist))
    auditHands.Add(new AuditHand{left=h.left,wrist=wrist,restScale=h.restScale,palmLocal=h.palmLocal,frameLocal=h.frameLocal,forwardLocal=h.forwardLocal,chirality=h.chirality});
  foreach(var j in source.joints)
   if(bones.TryGetValue(j.bone,out var bone))
    joints.Add(new Joint{bone=bone,name=j.name,left=j.left,rotation=j.rotation});
  Debug.Log("[BeeHands] bound visible hand copy: "+auditHands.Count);
 }
 public void Sting()
 {
  if(!swollenGloves)swollenGloves=GetComponent<SkinnedMeshRenderer>();
  if(Time.time>=expires)
  {
   onset=Time.time;
   Array.Clear(details,0,details.Length);
   for(int side=0;side<2;side++)
   {
    Pick(26+side*5,5,2,.42f,.62f);
    Pick(26+side*5,5,2,-.35f,-.22f);
    Pick(side*5,5,UnityEngine.Random.Range(2,4),.85f,1.2f);
    Pick(10+side*8,8,UnityEngine.Random.Range(3,6),.65f,1.35f);
   }
  }
  expires=Time.time+3f;
 }
 void UpdateSting()
 {
  if(!swollenGloves||expires==0)return;
  float weight=Mathf.SmoothStep(0,1,(Time.time-onset)/.14f)*Mathf.SmoothStep(0,1,(expires-Time.time)/.35f);
  foreach(var hand in auditHands)hand.wrist.localScale=hand.restScale*Mathf.Lerp(1f,8f,weight);
  swollenGloves.SetBlendShapeWeight(0,weight*100);
  for(int k=0;k<details.Length;k++)swollenGloves.SetBlendShapeWeight(k+1,weight*100*details[k]);
  var gloveMaterial = swollenGloves.sharedMaterial;
   if (!gloveMaterial) return;
   stingColor ??= new MaterialPropertyBlock();
  swollenGloves.GetPropertyBlock(stingColor,0);
  stingColor.SetColor("_BaseColor",Color.Lerp(gloveMaterial.GetColor("_BaseColor"),new Color(.97f,.70f,.48f),weight));
  swollenGloves.SetPropertyBlock(stingColor,0);
  if(swollenGloves.sharedMaterials.Length>2){
   swollenGloves.GetPropertyBlock(stingColor,2);
   stingColor.SetColor("_BaseColor",new Color(.98f,.045f,.09f));
   swollenGloves.SetPropertyBlock(stingColor,2);
  }
  if(Time.time>=expires)expires=0;
 }
 void OnEnable(){UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering+=BeforeCamera;}
 void OnDisable(){UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering-=BeforeCamera;}
 void BeforeCamera(UnityEngine.Rendering.ScriptableRenderContext context,Camera camera){if(camera==Camera.main)LateUpdate();}
 class Joint {public Transform bone;public string name;public bool left;public Quaternion rotation;}
 readonly List<Joint> joints=new List<Joint>();
 static readonly FieldInfo lf=typeof(FirstPersonArmsRig).GetField("leftHand",BindingFlags.NonPublic|BindingFlags.Instance),rf=typeof(FirstPersonArmsRig).GetField("rightHand",BindingFlags.NonPublic|BindingFlags.Instance);
 public void Add(Transform t,string n,bool l){joints.Add(new Joint{bone=t,name=n,left=l,rotation=t.localRotation});}
 float Blend(bool l){if(!rig)return 0;var state=(l?lf:rf)?.GetValue(rig);return state != null && state.GetType().GetField("GrabBlend")?.GetValue(state) is float blend ? blend : 0f;}
 void LateUpdate(){UpdateSting();float l=TestLeftGrip>=0?TestLeftGrip:TestGrip>=0?TestGrip:Blend(true),r=TestRightGrip>=0?TestRightGrip:TestGrip>=0?TestGrip:Blend(false);var camera=Camera.main;if(camera&&rig)foreach(var hand in auditHands){if(!hand.wrist)continue;float grip=hand.left?l:r;float idleSting=swollenGloves ? swollenGloves.GetBlendShapeWeight(0)*(1f-rig.ActionBlend(hand.left)) : 0f;var desired=Quaternion.LookRotation(camera.transform.forward+camera.transform.up*(idleSting*.015f),Vector3.Lerp(camera.transform.right*(hand.left?1:-1),camera.transform.forward,idleSting*.009f))*Quaternion.Inverse(Quaternion.LookRotation(hand.forwardLocal,hand.palmLocal));hand.wrist.rotation=Quaternion.Slerp(hand.wrist.rotation,desired,1-Mathf.Clamp01(grip));}foreach(var j in joints){if(!j.bone || string.IsNullOrEmpty(j.name))continue;float angle=j.name.Length!=3?0:j.name.StartsWith("F1")?35:55;j.bone.localRotation=j.rotation*Quaternion.AngleAxis(-(j.left?l:r)*angle,Vector3.right);}}
}
