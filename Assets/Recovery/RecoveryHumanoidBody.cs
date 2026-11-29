using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Independently constructed anatomy, bound explicitly to anatomical bones.
// No nearest-bone guessing or old mesh geometry is used.
public static class RecoveryHumanoidBody
{
 public static bool Replace(SkinnedMeshRenderer target)
 {
  var animator=target.GetComponentInParent<Animator>();
  if(!animator||!animator.isHuman)return false;
  var legTriangles=new List<int>();var bootTriangles=new List<int>();var gloveTriangles=new List<int>();var bones=target.bones;var vertices=new List<Vector3>();var normals=new List<Vector3>();var weights=new List<BoneWeight>();var triangles=new List<int>();
  Action<HumanBodyBones,HumanBodyBones,float,float> segment=(a,b,width,depth)=>{
   var start=animator.GetBoneTransform(a);var end=animator.GetBoneTransform(b);if(!start||!end)return;
   int index=Array.IndexOf(bones,start);if(index<0)return;
   Vector3 center=(start.position+end.position)*.5f;float length=Vector3.Distance(start.position,end.position);
   Quaternion rotation=Quaternion.FromToRotation(Vector3.up,(end.position-start.position).normalized);
   int offset=vertices.Count;const int rings=10,sides=12;
   for(int r=0;r<=rings;r++)for(int k=0;k<=sides;k++){
    float phi=Mathf.PI*r/rings,angle=2*Mathf.PI*k/sides;
    var v=new Vector3(Mathf.Sin(phi)*Mathf.Cos(angle)*width,Mathf.Cos(phi)*(length*.5f+width*.4f),Mathf.Sin(phi)*Mathf.Sin(angle)*depth);
    vertices.Add(target.transform.InverseTransformPoint(center+rotation*v));weights.Add(new BoneWeight{boneIndex0=index,weight0=1});
   }
   for(int r=0;r<rings;r++)for(int k=0;k<sides;k++){int i=offset+r*(sides+1)+k;triangles.Add(i);triangles.Add(i+1);triangles.Add(i+sides+1);triangles.Add(i+1);triangles.Add(i+sides+2);triangles.Add(i+sides+1);}
  };
  segment(HumanBodyBones.Hips,HumanBodyBones.Spine,.19f,.13f);
  segment(HumanBodyBones.Spine,HumanBodyBones.Neck,.23f,.14f);
  segment(HumanBodyBones.Neck,HumanBodyBones.Head,.10f,.10f);
  // Head extends above its pivot; use an independently sized ellipsoid.
  var head=animator.GetBoneTransform(HumanBodyBones.Head);
  int headStart=triangles.Count; if(head)AddHead(target,bones,head,vertices,weights,triangles); int headCount=triangles.Count-headStart;
  foreach(bool left in new[]{true,false}){
   var upper=left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm;var lower=left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm;var hand=left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand;
   segment(upper,lower,.065f,.065f);segment(lower,hand,.055f,.055f);
   int gloveStart=triangles.Count; var handBone=animator.GetBoneTransform(hand);if(handBone)AddEllipsoid(target,bones,handBone,new Vector3(0,.05f,0),new Vector3(.05f,.09f,.035f),vertices,weights,triangles);gloveTriangles.AddRange(triangles.GetRange(gloveStart,triangles.Count-gloveStart));triangles.RemoveRange(gloveStart,triangles.Count-gloveStart);
   var thigh=left?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg;var calf=left?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg;var foot=left?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot;
   int legStart=triangles.Count;segment(thigh,calf,.09f,.09f);segment(calf,foot,.065f,.065f);legTriangles.AddRange(triangles.GetRange(legStart,triangles.Count-legStart));triangles.RemoveRange(legStart,triangles.Count-legStart);
   int bootStart=triangles.Count;var footBone=animator.GetBoneTransform(foot);if(footBone)AddEllipsoid(target,bones,footBone,new Vector3(0,.025f,.07f),new Vector3(.075f,.075f,.15f),vertices,weights,triangles);bootTriangles.AddRange(triangles.GetRange(bootStart,triangles.Count-bootStart));triangles.RemoveRange(bootStart,triangles.Count-bootStart);
  }
  if(vertices.Count==0)return false;
  var mesh=new Mesh{name="Original replacement anatomical worker",indexFormat=IndexFormat.UInt32};mesh.SetVertices(vertices);var headTriangles=triangles.GetRange(headStart,headCount);triangles.RemoveRange(headStart,headCount);mesh.subMeshCount=5;mesh.SetTriangles(triangles,0);mesh.SetTriangles(headTriangles,1);mesh.SetTriangles(legTriangles,2);mesh.SetTriangles(bootTriangles,3);mesh.SetTriangles(gloveTriangles,4);mesh.boneWeights=weights.ToArray();
  var bind=new Matrix4x4[bones.Length];for(int i=0;i<bones.Length;i++)bind[i]=bones[i]?bones[i].worldToLocalMatrix*target.transform.localToWorldMatrix:Matrix4x4.identity;
  mesh.bindposes=bind;mesh.RecalculateNormals();mesh.RecalculateBounds();target.sharedMesh=mesh;target.localBounds=new Bounds(mesh.bounds.center,Vector3.one*5);target.updateWhenOffscreen=true;
  var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.name="Independent worker teal suit";mat.color=new Color(.08f,.52f,.48f);var skin=new Material(mat);skin.name="Independent warm skin";skin.color=new Color(.78f,.53f,.34f);var pants=new Material(mat);pants.color=new Color(.055f,.10f,.18f);var boots=new Material(mat);boots.color=new Color(.12f,.07f,.035f);var gloves=new Material(mat);gloves.color=new Color(.9f,.62f,.16f);target.SetPropertyBlock(null);target.sharedMaterials=new[]{mat,skin,pants,boots,gloves};return true;
 }
 static void AddEllipsoid(SkinnedMeshRenderer target,Transform[] bones,Transform bone,Vector3 center,Vector3 size,List<Vector3> v,List<BoneWeight>w,List<int>t){int index=Array.IndexOf(bones,bone);if(index<0)return;int start=v.Count;for(int r=0;r<=10;r++)for(int k=0;k<=12;k++){float p=Mathf.PI*r/10,a=2*Mathf.PI*k/12;var offset=new Vector3(Mathf.Sin(p)*Mathf.Cos(a)*size.x,Mathf.Cos(p)*size.y,Mathf.Sin(p)*Mathf.Sin(a)*size.z);v.Add(target.transform.InverseTransformPoint(bone.position+bone.rotation*(center+offset)));w.Add(new BoneWeight{boneIndex0=index,weight0=1});}for(int r=0;r<10;r++)for(int k=0;k<12;k++){int i=start+r*13+k;t.Add(i);t.Add(i+1);t.Add(i+13);t.Add(i+1);t.Add(i+14);t.Add(i+13);}}
 static void AddHead(SkinnedMeshRenderer target,Transform[] bones,Transform head,List<Vector3> v,List<BoneWeight>w,List<int>t){int bone=Array.IndexOf(bones,head);if(bone<0)return;int start=v.Count;for(int r=0;r<=10;r++)for(int k=0;k<=12;k++){float p=Mathf.PI*r/10,a=2*Mathf.PI*k/12;v.Add(target.transform.InverseTransformPoint(head.position+head.rotation*new Vector3(Mathf.Sin(p)*Mathf.Cos(a)*.115f,.11f+Mathf.Cos(p)*.145f,Mathf.Sin(p)*Mathf.Sin(a)*.12f)));w.Add(new BoneWeight{boneIndex0=bone,weight0=1});}for(int r=0;r<10;r++)for(int k=0;k<12;k++){int i=start+r*13+k;t.Add(i);t.Add(i+1);t.Add(i+13);t.Add(i+1);t.Add(i+14);t.Add(i+13);}}
}
