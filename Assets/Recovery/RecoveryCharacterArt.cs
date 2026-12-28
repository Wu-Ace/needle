using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

// Independent body geometry uses the existing functional skeleton and animation.
// Hands may use the licensed marmouille asset; see ThirdPartyNotices-ToonHand.md.
public static class RecoveryCharacterArt
{
 internal static void ApplyBodyPalette(SkinnedMeshRenderer renderer)
 {
  var materials = renderer.sharedMaterials;
  var properties = new MaterialPropertyBlock();
  int baseColor = Shader.PropertyToID("_BaseColor");
  for (int slot = 0; slot < materials.Length; slot++)
  {
   var material = materials[slot];
   if (!material || !material.HasProperty(baseColor)) continue;
   properties.Clear();
   renderer.GetPropertyBlock(properties, slot);
   // A renderer-wide crew tint must not replace the individual outfit colors.
   properties.SetColor(baseColor, material.GetColor(baseColor));
   renderer.SetPropertyBlock(properties, slot);
  }
 }
 public static bool HasReplacementBody(Renderer renderer) =>
  renderer is SkinnedMeshRenderer skin && skin.sharedMesh &&
  (skin.sharedMesh.name.StartsWith("Original replacement streamer ") ||
   skin.sharedMesh.name.StartsWith("Original replacement edited continuous body"));

 public static bool Replace(SkinnedMeshRenderer target)
 {
  if(!target.sharedMesh||target.sharedMesh.name.StartsWith("Original replacement"))return false;
  string name=target.sharedMesh.name;
  // The player rig ships separately and is already available when the player spawns.
  if(name.StartsWith("CrewMember_Styled") && RecoveryStreamerAvatar.Replace(target))
  {
   ApplyBodyPalette(target);
   return true;
  }
  if(!RecoveryArt.Ready)return false;
  if(name.StartsWith("CrewMember_Arms"))return RecoveryToonHands.Replace(target)||ReplaceArms(target);
  if(name.Contains("Shoes Only"))return ReplaceArms(target,true);
  if(!name.StartsWith("CrewMember_Styled"))return false;
  if (!RecoveryOriginalBodyEdit.Replace(target)) return false;
  ApplyBodyPalette(target);
  return true;
 }
 internal static bool ReplaceArms(SkinnedMeshRenderer target,bool shoes=false)
 {
  var animator=Array.Find(target.transform.root.GetComponentsInChildren<Animator>(true),a=>a.isHuman);
  if(!animator)return false;
  var vertices=new List<Vector3>();var weights=new List<BoneWeight>();var submeshes=new List<int[]>();var materials=new List<Material>();
  var bones=target.bones;
  foreach(bool left in new[]{true,false})
  {
   var hand=animator.GetBoneTransform(shoes?(left?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot):(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand));var forearm=animator.GetBoneTransform(shoes?(left?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg):(left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm));
   if(!hand||!forearm)return false;int bone=Array.IndexOf(bones,hand);if(bone<0)bone=Array.FindIndex(bones,b=>b&&b.name==hand.name);if(bone<0)return false;
   hand=bones[bone];var matchedForearm=Array.Find(bones,b=>b&&b.name==forearm.name);if(matchedForearm)forearm=matchedForearm;
   var source=RecoveryArt.Bundle.LoadAsset<GameObject>("assets/built/"+(shoes?"worker":left?"gloveleft":"gloveright")+".prefab");if(!source)return false;
   var filters=source.GetComponentsInChildren<MeshFilter>(true);if(shoes)filters=filters.Where(f=>f.name.StartsWith("Boot")).Take(1).ToArray();var localVertices=new List<Vector3>();
   foreach(var filter in filters){var matrix=source.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;foreach(var v in filter.sharedMesh.vertices)localVertices.Add(matrix.MultiplyPoint3x4(v));}
   if(localVertices.Count==0)return false;var bound=new Bounds(localVertices[0],Vector3.zero);foreach(var v in localVertices)bound.Encapsulate(v);
   Vector3 direction=(hand.position-forearm.position).normalized;Quaternion rotation=Quaternion.FromToRotation(Vector3.up,direction);float scale=.25f/Mathf.Max(.01f,bound.size.y);Vector3 center=hand.position+direction*.035f;
   if(shoes){rotation=Quaternion.LookRotation(animator.transform.forward,animator.transform.up);scale=.32f/Mathf.Max(.01f,bound.size.z);center=hand.position+animator.transform.forward*.055f;}
   foreach(var filter in filters)
   {
    var matrix=source.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;var mesh=filter.sharedMesh;int start=vertices.Count;
    foreach(var v in mesh.vertices){var world=center+rotation*((matrix.MultiplyPoint3x4(v)-bound.center)*scale);vertices.Add(target.transform.InverseTransformPoint(world));weights.Add(new BoneWeight{boneIndex0=bone,weight0=1});}
    var mats=filter.GetComponent<Renderer>().sharedMaterials;for(int s=0;s<mesh.subMeshCount;s++){var indices=mesh.GetTriangles(s);for(int j=0;j<indices.Length;j++)indices[j]+=start;submeshes.Add(indices);materials.Add(mats[Mathf.Min(s,mats.Length-1)]);}
   }
  }
  var result=new Mesh{name=shoes?"Original replacement Blender boots":"Original replacement Blender gloves",indexFormat=IndexFormat.UInt32};result.SetVertices(vertices);result.subMeshCount=submeshes.Count;
  for(int i=0;i<submeshes.Count;i++)result.SetTriangles(submeshes[i],i);result.boneWeights=weights.ToArray();var bindposes=new Matrix4x4[bones.Length];
  for(int i=0;i<bones.Length;i++)bindposes[i]=bones[i]?bones[i].worldToLocalMatrix*target.transform.localToWorldMatrix:Matrix4x4.identity;
  result.bindposes=bindposes;result.RecalculateNormals();result.RecalculateBounds();target.sharedMesh=result;target.sharedMaterials=materials.ToArray();target.localBounds=result.bounds;
  Debug.Log("[ReplacementArt] Replaced "+(shoes?"first-person boots":"first/third-person gloves")+" using independent Blender art; vertices="+vertices.Count);return true;
 }
}

