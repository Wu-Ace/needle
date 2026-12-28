using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad] static class SentinelReactionBake {
 static SentinelReactionBake(){EditorApplication.update+=Poll;}
 static void Poll(){
 if(File.Exists("Temp/TestEnemyReactions")&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating){
 File.Delete("Temp/TestEnemyReactions");var g=new GameObject("Reaction verification");try{typeof(HayEnemies).GetMethod("VerifyReactions",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(g.AddComponent<HayEnemies>(),null);}catch(Exception ex){File.WriteAllText("Logs/EnemyReactionCheck.txt","FAIL "+ex);}finally{UnityEngine.Object.DestroyImmediate(g);}}
 const string request="Temp/BakeSentinelReactions";if(!File.Exists(request)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlaying)return;
 File.Delete(request);var s=UnityEngine.Object.Instantiate(Resources.Load<GameObject>("HaySkeletons/Skeleton_Minion"));var t=UnityEngine.Object.Instantiate(Resources.Load<GameObject>("StoneSentinel/Prefabs/StoneSentinel"));
 try{
 string[] src={"hips","spine","chest","head","upperarm.l","lowerarm.l","hand.l","upperarm.r","lowerarm.r","hand.r","upperleg.l","lowerleg.l","foot.l","upperleg.r","lowerleg.r","foot.r"};
 string[] dst={"Hips","Spine02","Spine","Head","LeftArm","LeftForeArm","LeftHand","RightArm","RightForeArm","RightHand","LeftUpLeg","LeftLeg","LeftFoot","RightUpLeg","RightLeg","RightFoot"};
 Transform[] Nodes(GameObject g,string[] names)=>names.Select(n=>g.GetComponentsInChildren<Transform>(true).First(b=>b.name==n)).ToArray();
 var a=Nodes(s,src);var b=Nodes(t,dst);var ar=a.Select(x=>x.rotation).ToArray();var br=b.Select(x=>x.rotation).ToArray();
 var hip=a[0].position;var rest=b[0].localPosition;float size=Vector3.Distance(b[3].position,b[0].position)/Vector3.Distance(a[3].position,hip);
 foreach(var c in Resources.LoadAll<AnimationClip>("HaySkeletons/Rig_Medium_General").Where(x=>new[]{"Hit_A","Hit_B","Death_A","Death_B"}.Contains(x.name))){
 var clip=new AnimationClip{legacy=true,name=c.name,frameRate=30};int count=Mathf.CeilToInt(c.length*30);var curves=new AnimationCurve[b.Length,4];var pos=new AnimationCurve[3];
 for(int j=0;j<3;j++)pos[j]=new AnimationCurve();
 for(int i=0;i<b.Length;i++)for(int j=0;j<4;j++)curves[i,j]=new AnimationCurve();
 for(int frame=0;frame<=count;frame++){float time=c.length*frame/count;c.SampleAnimation(s,time);
 var p=rest+b[0].parent.InverseTransformVector((a[0].position-hip)*size);for(int j=0;j<3;j++)pos[j].AddKey(time,p[j]);
 for(int i=0;i<b.Length;i++){b[i].rotation=a[i].rotation*Quaternion.Inverse(ar[i])*br[i];var q=b[i].localRotation;for(int j=0;j<4;j++)curves[i,j].AddKey(time,q[j]);}}
 for(int i=0;i<b.Length;i++){var path=AnimationUtility.CalculateTransformPath(b[i],t.transform);for(int j=0;j<4;j++)clip.SetCurve(path,typeof(Transform),"localRotation."+"xyzw"[j],curves[i,j]);if(i==0)for(int j=0;j<3;j++)clip.SetCurve(path,typeof(Transform),"localPosition."+"xyz"[j],pos[j]);}
 clip.EnsureQuaternionContinuity();var pathOut="Assets/Resources/StoneSentinel/Native/"+clip.name+".anim";var old=AssetDatabase.LoadAssetAtPath<AnimationClip>(pathOut);if(old){EditorUtility.CopySerialized(clip,old);EditorUtility.SetDirty(old);}else AssetDatabase.CreateAsset(clip,pathOut);
 }AssetDatabase.SaveAssets();File.WriteAllText("Logs/SentinelBake.txt","OK");
 }catch(Exception e){File.WriteAllText("Logs/SentinelBake.txt",e.ToString());}finally{UnityEngine.Object.DestroyImmediate(s);UnityEngine.Object.DestroyImmediate(t);}
 }
}
