using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Independently constructed farm geometry. Existing interaction/collision nodes remain.
public static class RecoveryStructures
{
 static readonly HashSet<int> seen=new HashSet<int>();
 static readonly Dictionary<string,Material> materials=new Dictionary<string,Material>();
 static readonly List<string> log=new List<string>{"scene\tobject\treplacement\told_renderers"};
 static Material Mat(string key,Color color){if(materials.TryGetValue(key,out var m))return m;var prefab=RecoveryArt.Bundle.LoadAsset<GameObject>("assets/built/worker.prefab");m=new Material(prefab.GetComponentInChildren<Renderer>().sharedMaterial.shader){name="Independent farm "+key};m.SetColor("_BaseColor",color);materials[key]=m;return m;}
 static void Part(Transform root,string name,Vector3 position,Vector3 size,Material material,PrimitiveType type=PrimitiveType.Cube,Vector3 rotation=default)
 {var go=GameObject.CreatePrimitive(type);go.name=name;go.transform.SetParent(root,false);go.transform.localPosition=position;go.transform.localScale=size;go.transform.localRotation=Quaternion.Euler(rotation);Object.Destroy(go.GetComponent<Collider>());go.GetComponent<Renderer>().sharedMaterial=material;}
 public static void Refresh()
 {
  if(!RecoveryArt.Ready)return;
  var wood=Mat("cedar",new Color(.34f,.17f,.075f));var teal=Mat("paint",new Color(.12f,.34f,.32f));var roof=Mat("slate",new Color(.14f,.19f,.23f));var cream=Mat("trim",new Color(.83f,.73f,.48f));var dark=Mat("opening",new Color(.045f,.07f,.07f));
  foreach(var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
  {
   string n=t.name;bool fence=n=="Fence Model",tank=n=="Raised Water Tank Model",barn=n=="Barn and Silos Model",coop=n=="Chicken Coop Model",shed=n=="Hay Store Model"||n=="Covered Livestock Pen Model",mountain=n.StartsWith("Distant Mountain ");
   if(!(fence||tank||barn||coop||shed||mountain)||seen.Contains(t.GetInstanceID()))continue;
   var old=System.Array.FindAll(t.GetComponentsInChildren<Renderer>(true),r=>r.enabled&&r.gameObject.activeInHierarchy&&!r.forceRenderingOff);if(old.Length==0)continue;var bounds=old[0].bounds;foreach(var r in old)bounds.Encapsulate(r.bounds);
   seen.Add(t.GetInstanceID());
   if(bounds.size.sqrMagnitude<.001f)continue;
      // Imported model groups contain scattered farm parts, so their aggregate bounds
   // are not a building footprint (up to 230m). Use authored metre dimensions at
   // the scene's placement anchor; never stretch architecture to that aggregate.
   var heading=Quaternion.identity;
   if(!fence&&!mountain)
   {
    var placement=t.parent?t.parent:t;
    var size=tank?new Vector3(4,6,4):barn?new Vector3(14,8,11):coop?new Vector3(5,4,5):n=="Hay Store Model"?new Vector3(8,4.5f,6):new Vector3(12,5.5f,9);
        var floor=placement.position;
    // Imported offsets also compensated the old mesh origin. Seat the new
    // bottom-centred building on the terrain rather than inheriting that offset.
    foreach(var terrain in Terrain.activeTerrains){if(!terrain.terrainData)continue;var origin=terrain.transform.position;var extent=terrain.terrainData.size;if(floor.x>=origin.x&&floor.x<=origin.x+extent.x&&floor.z>=origin.z&&floor.z<=origin.z+extent.z){floor.y=terrain.SampleHeight(floor)+origin.y;break;}}
    bounds=new Bounds(floor+Vector3.up*(size.y*.495f),size);
    heading=Quaternion.Euler(0,placement.eulerAngles.y,0);
   }
   foreach(var r in old){r.enabled=false;r.forceRenderingOff=true;}
   // FBX model parents can combine axis rotation with nonuniform scale. Build in
   // world units under the same scene instead of inheriting that distorted frame.
   var root=new GameObject("Independent replacement "+n).transform;UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root.gameObject,t.gameObject.scene);root.position=bounds.center;root.rotation=heading;root.localScale=Vector3.one;
   // Normalized design volume, fitted to the decorative object's existing footprint.
   var holder=new GameObject("Authored farm parts").transform;holder.SetParent(root,false);holder.localScale=new Vector3(bounds.size.x,bounds.size.y,bounds.size.z);
   if(fence)
   {
    Vector3 railAxis=bounds.size.x>=bounds.size.z?Vector3.right:Vector3.forward;float length=Mathf.Max(bounds.size.x,bounds.size.z);
    var filter=old[0].GetComponent<MeshFilter>();if(filter&&filter.sharedMesh){var s=filter.sharedMesh.bounds.size;float best=0;foreach(var v in new[]{Vector3.right*s.x,Vector3.up*s.y,Vector3.forward*s.z}){var axis=Vector3.ProjectOnPlane(filter.transform.TransformVector(v),Vector3.up);if(axis.magnitude>best){best=axis.magnitude;railAxis=axis.normalized;length=best;}}}
    holder.rotation=Quaternion.LookRotation(Vector3.Cross(railAxis,Vector3.up),Vector3.up);holder.localScale=new Vector3(length,bounds.size.y,.25f);
    for(int i=0;i<3;i++)Part(holder,"Squared post",new Vector3((i-1)*.44f,-.02f,0),new Vector3(.075f,.96f,.24f),wood);
    for(int i=0;i<2;i++)Part(holder,"Alternating rail",new Vector3(0,-.18f+i*.4f,0),new Vector3(.97f,.085f,.18f),cream);
   }
   else if(tank)
   {
    // Horizontal barrel on four braced legs, distinct from the original tall silo.
    for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)Part(holder,"Trestle leg",new Vector3(x*.31f,-.22f,z*.3f),new Vector3(.09f,.56f,.1f),wood);
    Part(holder,"Platform",new Vector3(0,.04f,0),new Vector3(.94f,.055f,.92f),cream);
    Part(holder,"Horizontal water barrel",new Vector3(0,.25f,0),new Vector3(.49f,.43f,.49f),teal,PrimitiveType.Cylinder,new Vector3(0,0,90));
    for(int i=-1;i<=1;i+=2)Part(holder,"Tank band",new Vector3(i*.27f,.25f,0),new Vector3(.52f,.024f,.52f),roof,PrimitiveType.Cylinder,new Vector3(0,0,90));
    Part(holder,"Inspection hatch",new Vector3(0,.49f,0),new Vector3(.17f,.025f,.15f),cream);
    Part(holder,"Front beam",new Vector3(0,-.21f,-.31f),new Vector3(.7f,.055f,.06f),cream,PrimitiveType.Cube,new Vector3(0,0,22));
   }
   else if(mountain)
   {
    var mesh=new Mesh{name="Independent ridgeline"};mesh.vertices=new[]{new Vector3(-.5f,-.5f,-.5f),new Vector3(.5f,-.5f,-.5f),new Vector3(.5f,-.5f,.5f),new Vector3(-.5f,-.5f,.5f),new Vector3(-.16f,.5f,-.06f),new Vector3(.24f,.15f,.1f)};mesh.triangles=new[]{0,4,1,1,4,5,1,5,2,2,5,3,3,5,4,3,4,0};mesh.RecalculateNormals();var go=new GameObject("Two peak ridge");go.transform.SetParent(holder,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=Mat("distant ridge",new Color(.31f,.46f,.48f));
   }
   else
   {
    Part(holder,"Footing",new Vector3(0,-.46f,0),new Vector3(.96f,.07f,.94f),roof);
    if(!shed)Part(holder,"Timber walls",new Vector3(0,-.1f,0),new Vector3(.82f,.68f,.83f),coop?cream:teal);
    for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)Part(holder,"Corner timber",new Vector3(x*.42f,-.08f,z*.43f),new Vector3(.05f,.78f,.05f),wood);
    for(int x=-1;x<=1;x+=2)Part(holder,"Pitched roof",new Vector3(x*.24f,.35f,0),new Vector3(.56f,.055f,1),roof,PrimitiveType.Cube,new Vector3(0,0,x*-25));
    if(!shed){Part(holder,"Recessed doorway",new Vector3(0,-.17f,-.425f),new Vector3(.3f,.54f,.025f),dark);for(int x=-1;x<=1;x+=2)Part(holder,"Shuttered window",new Vector3(x*.29f,-.03f,-.44f),new Vector3(.15f,.2f,.03f),cream);}
    for(int z=0;z<6;z++)Part(holder,"Roof seam",new Vector3(0,.45f,(z-2.5f)*.16f),new Vector3(.06f,.035f,.025f),cream);
   }
   log.Add(t.gameObject.scene.name+"\t"+n+"\t"+root.name+"\t"+old.Length);
   Directory.CreateDirectory(RecoveryArt.EvidencePath);File.WriteAllLines(Path.Combine(RecoveryArt.EvidencePath,"structure-replacements.tsv"),log);
   Debug.Log("[IndependentStructures] "+n+" replaced; old renderers="+old.Length+"; fittedCenter="+bounds.center+"; fittedSize="+bounds.size);
  }
 }
}



