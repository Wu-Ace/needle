using System.Collections.Generic;
using UnityEngine;
// Independently authored primitives; no source mesh or texture is copied.
public static class RecoveryUnclearedProps {
 static readonly HashSet<int> done=new HashSet<int>();
 static Material fabric,wood,white,black;
 static Material Mat(string name,Color color){var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};m.SetColor("_BaseColor",color);return m;}
 static void Box(Transform parent,string name,Vector3 pos,Vector3 size,Material mat){var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;Object.Destroy(go.GetComponent<Collider>());go.transform.SetParent(parent,false);go.transform.localPosition=pos;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=mat;}
 public static void Refresh(){foreach(var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None)) RefreshOne(t);}
 public static System.Collections.IEnumerator RefreshOverFrames(){
 double sliceStart=Time.realtimeSinceStartupAsDouble;
 foreach(var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
 if(Time.realtimeSinceStartupAsDouble-sliceStart>=.001){yield return null;sliceStart=Time.realtimeSinceStartupAsDouble;}
 if(t) RefreshOne(t);
 }
 }
 static void RefreshOne(Transform t){
 string n=t.name;bool piano=n.StartsWith("piano",System.StringComparison.OrdinalIgnoreCase);if(!piano&&n.IndexOf("mattress",System.StringComparison.OrdinalIgnoreCase)<0)return;
 bool nested=false;for(var p=t.parent;p;p=p.parent)if(p.name.ToLowerInvariant().Contains("mattress")||p.name.ToLowerInvariant().StartsWith("piano"))nested=true;
 if(nested||!done.Add(t.GetInstanceID()))return;var rs=t.GetComponentsInChildren<Renderer>(true);if(rs.Length==0)return;
 var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);if(b.size.sqrMagnitude<.001f)return;
 if(!fabric){fabric=Mat("Independent woven teal",new Color(.22f,.48f,.46f));wood=Mat("Independent dark timber",new Color(.18f,.08f,.04f));white=Mat("Independent ivory",new Color(.9f,.88f,.74f));black=Mat("Independent ebony",new Color(.025f,.025f,.025f));}
 var root=new GameObject("Cleared primitive replacement").transform;root.position=b.center;root.SetParent(t,true);
 // Work in world bounds, then retain relative motion with the original actor.
 var scale=root.lossyScale;root.localScale=new Vector3(root.localScale.x/scale.x,root.localScale.y/scale.y,root.localScale.z/scale.z);
 var s=b.size;
 if(piano){Box(root,"Cabinet",Vector3.up*s.y*.12f,new Vector3(s.x,s.y*.76f,s.z*.6f),wood);Box(root,"Keybed",new Vector3(0,-s.y*.06f,-s.z*.31f),new Vector3(s.x,s.y*.08f,s.z*.36f),wood);for(int k=0;k<28;k++){float x=(k/28f-.5f)*s.x*.92f;Box(root,"Ivory key",new Vector3(x,0,-s.z*.35f),new Vector3(s.x*.029f,s.y*.035f,s.z*.23f),white);if(k%7!=2&&k%7!=6)Box(root,"Ebony key",new Vector3(x+s.x*.016f,s.y*.025f,-s.z*.28f),new Vector3(s.x*.015f,s.y*.045f,s.z*.13f),black);}}
 else{Box(root,"Mattress",Vector3.zero,s*.97f,fabric);for(int i=0;i<7;i++)Box(root,"Woven seam",new Vector3(0,s.y*.49f,(i/6f-.5f)*s.z*.9f),new Vector3(s.x*.95f,s.y*.015f,s.z*.012f),white);}
 foreach(var r in rs)r.enabled=false;Debug.Log("[ClearedProps] Independent replacement: "+t.name);
 }
 }
