using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// CC0 base by interglactic. Source/license and derivative recipe travel with payload.
public static class RecoverySimpleCharacter
{
 [Serializable] class Data { public Part[] parts; }
 [Serializable] class Part { public string id; public Vector3[] vertices; public int[] triangles; }
 static Data data;
 public static bool Replace(SkinnedMeshRenderer target)
 {
  string path=Path.Combine(RecoveryArt.PayloadPath,"Characters/simple-character.json");
  if(!File.Exists(path))return false;
  var animator=target.GetComponentInParent<Animator>();if(!animator||!animator.isHuman)return false;
  if(data==null)data=JsonUtility.FromJson<Data>(File.ReadAllText(path));
  var bones=target.bones;var vertices=new List<Vector3>();var weights=new List<BoneWeight>();
  var triangles=new[]{new List<int>(),new List<int>(),new List<int>()};
  var root=animator.transform;Vector3 right=root.right,up=root.up,forward=root.forward;
  var head=animator.GetBoneTransform(HumanBodyBones.Head);var hips=animator.GetBoneTransform(HumanBodyBones.Hips);var neck=animator.GetBoneTransform(HumanBodyBones.Neck);
  if(!head||!hips||!neck)return false;
  foreach(var part in data.parts)
  {
   int offset=vertices.Count;int material=part.id.StartsWith("eye")?2:part.id=="torso"?1:0;
   foreach(var source in part.vertices)
   {
    Vector3 world;Transform bone;float t;
    if(part.id=="head"||part.id.StartsWith("eye"))
    {
     Vector3 local;
     if(part.id=="head"){
      var n=new Vector3(source.x/.566f,(source.y-2.969f)/.418f,(source.z-.0734f)/.566f).normalized;
      local=new Vector3(n.x*.225f,n.y*.245f,-n.z*.205f);
     }else{
      // Follow the new curved forehead rather than leaving eyes on the old cube.
      float x=source.x*.38f,y=(source.y-2.969f)*.50f;
      float z=.205f*Mathf.Sqrt(Mathf.Max(.1f,1-x*x/(.225f*.225f)-y*y/(.245f*.245f)))+(-source.z-.44f)*.25f+.008f;
      local=new Vector3(x,y,z);
     }
     world=head.position+up*.12f+right*local.x+up*local.y+forward*local.z;bone=head;
    }
    else if(part.id=="torso")
    {
     t=Mathf.Clamp01((source.y-.706f)/(2.255f-.706f));
     float radius=Mathf.Sqrt(source.x*source.x+source.z*source.z);
     float width=Mathf.Lerp(.215f,.255f,Mathf.Sin(t*Mathf.PI));
     // Narrow the neckline after removing the tall flared collar.
     if(t>.84f)width=Mathf.Lerp(width,.105f,Mathf.InverseLerp(.84f,1,t));
     world=Vector3.Lerp(hips.position-up*.10f,neck.position-up*.035f,t);
     if(radius>.001f)world+=right*(source.x/radius*width)+forward*(-source.z/radius*width*.64f);
     bone=t<.32f?hips:animator.GetBoneTransform(HumanBodyBones.Spine);if(!bone)bone=hips;
    }
    else
    {
     bool left=part.id.EndsWith("L"),arm=part.id.StartsWith("arm");
     var upper=animator.GetBoneTransform(arm?(left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm):(left?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg));
     var lower=animator.GetBoneTransform(arm?(left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm):(left?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg));
     var end=animator.GetBoneTransform(arm?(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand):(left?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot));
     if(!upper||!lower||!end)return false;
     t=arm?Mathf.Clamp01((Mathf.Abs(source.x)-.516f)/(.865f)):1-Mathf.Clamp01((source.y+.011f)/1.241f);
     float split=Vector3.Distance(upper.position,lower.position)/Mathf.Max(.01f,Vector3.Distance(upper.position,lower.position)+Vector3.Distance(lower.position,end.position));
     bool proximal=t<split;float u=proximal?t/split:(t-split)/(1-split);
     Vector3 a=proximal?upper.position:lower.position,b=proximal?lower.position:end.position;
     Vector3 axis=(b-a).normalized;
     Vector3 side=Vector3.Cross(forward,axis).normalized;if(side.sqrMagnitude<.1f)side=right;
     Vector3 depth=Vector3.Cross(axis,side).normalized;
     float radial=arm?(source.y-1.951f)*.36f:(source.x-(left?-.3875f:.3875f))*.33f;
     float z=-source.z*(arm?.44f:.33f);
     world=Vector3.Lerp(a,b,u)+side*radial+depth*z;
     bone=proximal?upper:lower;
    }
    int index=Array.IndexOf(bones,bone);if(index<0)return false;
    vertices.Add(target.transform.InverseTransformPoint(world));weights.Add(new BoneWeight{boneIndex0=index,weight0=1});
   }
   // glTF is right handed. The deformation reverses the forward axis.
   for(int i=0;i<part.triangles.Length;i+=3){triangles[material].Add(offset+part.triangles[i]);triangles[material].Add(offset+part.triangles[i+2]);triangles[material].Add(offset+part.triangles[i+1]);}
  }
  var mesh=new Mesh{name="Original replacement CC0 simple character",indexFormat=IndexFormat.UInt32};
  mesh.SetVertices(vertices);mesh.subMeshCount=3;for(int i=0;i<3;i++)mesh.SetTriangles(triangles[i],i);
  mesh.boneWeights=weights.ToArray();var bind=new Matrix4x4[bones.Length];for(int i=0;i<bones.Length;i++)bind[i]=bones[i]?bones[i].worldToLocalMatrix*target.transform.localToWorldMatrix:Matrix4x4.identity;
  mesh.bindposes=bind;mesh.RecalculateNormals();mesh.RecalculateBounds();target.sharedMesh=mesh;target.localBounds=new Bounds(mesh.bounds.center,Vector3.one*5);target.updateWhenOffscreen=true;target.SetPropertyBlock(null);
  var colors=new[]{new Color(.95f,.66f,.27f),new Color(.12f,.46f,.48f),new Color(.025f,.018f,.025f)};
  var materials=new Material[3];for(int i=0;i<3;i++){materials[i]=new Material(Shader.Find("Universal Render Pipeline/Lit"));materials[i].name="CC0 simple character / "+i;materials[i].color=colors[i];materials[i].SetFloat("_Smoothness",.15f);materials[i].SetFloat("_Cull",0);}
  target.sharedMaterials=materials;Debug.Log("[SimpleCharacter] Loaded modified interglactic CC0 base: "+vertices.Count+" vertices; no hat/belt/collar; explicit elbow/knee binding");return true;
 }
}
