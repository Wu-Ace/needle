using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
// User-requested derivative of recovered body; not an independent original asset.
public static class RecoveryOriginalBodyEdit
{
 [Serializable] class Data {public Vector3[] vertices;public int[] triangles;}
 static Data data;
 public static bool Replace(SkinnedMeshRenderer target)
 {
  string path=Path.Combine(RecoveryArt.PayloadPath,"Characters/edited-body.json");if(!File.Exists(path))return false;
  if(data==null)data=JsonUtility.FromJson<Data>(File.ReadAllText(path));
  var original=target.sharedMesh;if(original.vertexCount!=data.vertices.Length)throw new InvalidOperationException("Edited body vertex order mismatch");
  var body=UnityEngine.Object.Instantiate(original);body.name="Edited original continuous body";body.vertices=data.vertices;body.triangles=data.triangles;body.RecalculateNormals();body.RecalculateBounds();
  var go=new GameObject("Existing gloves fitted to full body");go.transform.SetParent(target.transform,false);
  var hands=go.AddComponent<SkinnedMeshRenderer>();hands.bones=target.bones;hands.rootBone=target.rootBone;hands.sharedMesh=original;hands.sharedMaterials=target.sharedMaterials;
  if(!RecoveryToonHands.Replace(hands)){UnityEngine.Object.Destroy(go);UnityEngine.Object.Destroy(body);return false;}
  var handMesh=hands.sharedMesh;var materials=new List<Material>();
  foreach(var color in new[]{new Color(.93f,.64f,.29f),new Color(.10f,.42f,.40f),new Color(.08f,.15f,.22f),new Color(.055f,.065f,.075f)})
  {var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.name="Simple worker palette";mat.color=color;mat.SetFloat("_Smoothness",.15f);materials.Add(mat);}
  materials.AddRange(hands.sharedMaterials);
  var faceMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));faceMaterial.name="Independent simple face";faceMaterial.color=new Color(.025f,.02f,.02f);materials.Add(faceMaterial);
  var mesh=new Mesh{indexFormat=UnityEngine.Rendering.IndexFormat.UInt32,name="Original replacement edited continuous body and gloves"};
  var vertices=new List<Vector3>(body.vertices);vertices.AddRange(handMesh.vertices);mesh.SetVertices(vertices);
  var normals=new List<Vector3>(body.normals);normals.AddRange(handMesh.normals);mesh.SetNormals(normals);
  var uv=new List<Vector2>(body.uv);uv.AddRange(handMesh.uv);if(uv.Count==vertices.Count)mesh.SetUVs(0,uv);
  var colors=new List<Color32>(body.colors32);while(colors.Count<body.vertexCount)colors.Add(new Color32(255,255,255,255));var hc=handMesh.colors32;for(int i=0;i<handMesh.vertexCount;i++)colors.Add(hc.Length==handMesh.vertexCount?hc[i]:new Color32(255,255,255,255));mesh.SetColors(colors);
  var groups=new List<int>[materials.Count];for(int i=0;i<groups.Length;i++)groups[i]=new List<int>();
  var sourceWeights=body.boneWeights;var bodyVertices=body.vertices;var sourceTriangles=body.triangles;
  for(int i=0;i<sourceTriangles.Length;i+=3){int a=sourceTriangles[i],b=sourceTriangles[i+1],c=sourceTriangles[i+2];float y=(bodyVertices[a].y+bodyVertices[b].y+bodyVertices[c].y)/3;int material=y<.18f?3:y<1.02f?2:1;var weight=sourceWeights[b];string boneName=target.bones[weight.boneIndex0].name;if(boneName.Contains("ForeArm")||boneName=="Head"||boneName=="head_end"||boneName=="headfront"||boneName=="neck")material=0;groups[material].Add(a);groups[material].Add(b);groups[material].Add(c);}
  for(int i=0;i<handMesh.subMeshCount;i++){var indices=handMesh.GetTriangles(i);for(int k=0;k<indices.Length;k++)indices[k]+=body.vertexCount;groups[4+i].AddRange(indices);}
  var weights=new List<BoneWeight>(sourceWeights);weights.AddRange(handMesh.boneWeights);
  int headIndex=Array.FindIndex(target.bones,b=>b&&b.name=="Head");
  if(headIndex>=0){
   Bounds bounds=new Bounds();bool first=true;for(int i=0;i<bodyVertices.Length;i++){var w=sourceWeights[i];if(w.boneIndex0==headIndex&&w.weight0>.6f){if(first){bounds=new Bounds(bodyVertices[i],Vector3.zero);first=false;}else bounds.Encapsulate(bodyVertices[i]);}}
   int frontIndex=Array.FindIndex(target.bones,b=>b&&b.name=="headfront");var headPoint=body.bindposes[headIndex].inverse.MultiplyPoint3x4(Vector3.zero);Vector3 front=frontIndex>=0?body.bindposes[frontIndex].inverse.MultiplyPoint3x4(Vector3.zero)-headPoint:Vector3.forward;front.y=0;front.Normalize();Vector3 right=Vector3.Cross(Vector3.up,front).normalized;
   Vector3 center=bounds.center+front*(Mathf.Abs(front.x)*bounds.extents.x+Mathf.Abs(front.z)*bounds.extents.z+.004f);
   foreach(float side in new[]{-1f,1f})AddOval(center+right*(side*.052f)+Vector3.up*.031f,right,front,new Vector3(.013f,.025f,.007f),headIndex,vertices,normals,uv,colors,weights,groups[groups.Length-1]);
   for(int i=0;i<11;i++){float x=-.038f+.076f*i/10;AddOval(center+right*x+Vector3.up*(-.039f+.018f*Mathf.Pow(x/.038f,2)),right,front,new Vector3(.005f,.005f,.006f),headIndex,vertices,normals,uv,colors,weights,groups[groups.Length-1]);}
  }
  mesh.Clear();mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetColors(colors);mesh.subMeshCount=groups.Length;for(int i=0;i<groups.Length;i++)mesh.SetTriangles(groups[i],i);
  mesh.boneWeights=weights.ToArray();mesh.bindposes=handMesh.bindposes;mesh.RecalculateBounds();target.sharedMesh=mesh;target.bones=hands.bones;target.sharedMaterials=materials.ToArray();target.SetPropertyBlock(null);target.localBounds=new Bounds(body.bounds.center,Vector3.one*5);target.updateWhenOffscreen=true;
  // Keep the new finger bones, but remove the helper renderer/pose driver.
  hands.enabled=false;var driver=go.GetComponent<RecoveryToonFingerPose>();if(driver)UnityEngine.Object.Destroy(driver);
  Debug.Log("[OriginalBodyEdit] Continuous original skin + existing toon gloves; vertices="+mesh.vertexCount);return true;
 }
 static void AddOval(Vector3 center,Vector3 right,Vector3 front,Vector3 size,int bone,List<Vector3>v,List<Vector3>n,List<Vector2>uv,List<Color32>colors,List<BoneWeight>w,List<int>t)
 {int start=v.Count;for(int r=0;r<=8;r++)for(int k=0;k<=12;k++){float p=Mathf.PI*r/8,a=2*Mathf.PI*k/12;var normal=right*(Mathf.Sin(p)*Mathf.Cos(a))+Vector3.up*Mathf.Cos(p)+front*(Mathf.Sin(p)*Mathf.Sin(a));v.Add(center+right*(Mathf.Sin(p)*Mathf.Cos(a)*size.x)+Vector3.up*(Mathf.Cos(p)*size.y)+front*(Mathf.Sin(p)*Mathf.Sin(a)*size.z));n.Add(normal);uv.Add(Vector2.zero);colors.Add(new Color32(255,255,255,255));w.Add(new BoneWeight{boneIndex0=bone,weight0=1});}for(int r=0;r<8;r++)for(int k=0;k<12;k++){int i=start+r*13+k;t.Add(i);t.Add(i+1);t.Add(i+13);t.Add(i+1);t.Add(i+14);t.Add(i+13);}}
}
