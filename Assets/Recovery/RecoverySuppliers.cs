using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;
using NeedleInAHaystack;

// Supplier files come from archived official author packages. The source
// palette proven identical is retained; unverified scenery meshes are replaced.
public static class RecoverySuppliers
{
 public static AssetBundle Bundle{get;private set;}
 public static bool Ready=>Bundle!=null;
 static readonly Dictionary<string,Mesh> fitted=new Dictionary<string,Mesh>();
 static int natureCount;
 public static void Install()
 {
  string file=Path.Combine(RecoveryArt.RuntimeFolder,"supplier-art");if(File.Exists(file))Bundle=AssetBundle.LoadFromFile(file);
  if(Ready)Debug.Log("[SupplierArt] Official author packages loaded");
 }
 public static GameObject LoadModel(string path)
 {
  if(!Ready)return null;
  if(path=="Prefabs/_ VFX")return Bundle.LoadAsset<GameObject>("assets/supplierbuilt/vendorwind.prefab");
  return null;
 }
 public static void ReplaceNature(Renderer renderer)
 {
  if(!(renderer is MeshRenderer))return;var filter=renderer.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh)return;
  string name=filter.sharedMesh.name;if(name.StartsWith("Supplier "))return;
  if (Regex.IsMatch(name, @"^(Pine|Fir)\d+_LOD\d+$"))
  {
   if (RecoveryChristmas.Applies(renderer.gameObject))
    RecoveryChristmas.DressPlacedTree(filter.sharedMesh, renderer);
   if (RecoveryWinter.Applies(renderer.gameObject.scene))
   {
    var root = renderer.GetComponentInParent<LODGroup>();
    var position = root ? root.transform.position : renderer.transform.position;
    var treeMaterials = renderer.sharedMaterials;
    if (RecoveryWinterNature.TryReplace(filter.sharedMesh, out var covered, ref treeMaterials) ||
        RecoveryWinterTrees.TryCover(filter.sharedMesh, RecoveryWinterTrees.VariantAt(position), ref treeMaterials, out covered))
    {
     filter.sharedMesh = covered;
     renderer.sharedMaterials = treeMaterials;
    }
   }
   return;
  }
  var match=Regex.Match(name,@"^(Stone|Bush)(\d+)_LOD\d+$");if(!match.Success)return;
  string category=match.Groups[1].Value;
  if (category == "Stone" && RecoveryWinter.Applies(renderer.gameObject.scene))
  {
   var winterMaterials = renderer.sharedMaterials;
   if (RecoveryWinterNature.TryReplace(filter.sharedMesh, out var winterRock, ref winterMaterials))
   {
    filter.sharedMesh = winterRock;
    renderer.sharedMaterials = winterMaterials;
    return;
   }
  }
  if(!Ready)return;
  int variant=int.Parse(match.Groups[2].Value);string source=category=="Stone"?"Rock_"+((variant-1)%5+1).ToString("00"):"Bush_"+((variant-1)%3+1).ToString("00");
  var prefab=Bundle.LoadAsset<GameObject>("assets/supplierbuilt/nature_"+source.ToLowerInvariant()+".prefab");if(!prefab)return;
  var sourceMesh=prefab.GetComponent<MeshFilter>().sharedMesh;var original=filter.sharedMesh;string key=original.GetInstanceID()+"/"+source;
  if(!fitted.TryGetValue(key,out var replacement))
  {
   var a=original.bounds;var b=sourceMesh.bounds;float scale=category=="Stone"?Mathf.Max(a.size.x,Mathf.Max(a.size.y,a.size.z))/Mathf.Max(.001f,Mathf.Max(b.size.x,Mathf.Max(b.size.y,b.size.z))):a.size.y/Mathf.Max(.001f,b.size.y);
   replacement=UnityEngine.Object.Instantiate(sourceMesh);replacement.name="Supplier "+source+" fitted to "+name;var vertices=replacement.vertices;
   for(int i=0;i<vertices.Length;i++)vertices[i]=(vertices[i]-b.center)*scale+a.center;replacement.vertices=vertices;replacement.RecalculateBounds();fitted[key]=replacement;
  }
  var materials=prefab.GetComponent<Renderer>().sharedMaterials;
  filter.sharedMesh=replacement;renderer.sharedMaterials=materials;natureCount++;
  Directory.CreateDirectory(RecoveryArt.EvidencePath);File.AppendAllText(Path.Combine(RecoveryArt.EvidencePath,"supplier-replacements.tsv"),SceneManager.GetActiveScene().name+"\t"+name+"\t"+source+"\tOFFICIAL_SUPPLIER_REPLACEMENT; collider/LOD unchanged; uniform scale\n");
 }
 public static void InstallCampfire(Transform root)
 {
  if(!Ready||root.Find("Supplier Fire URP"))return;
  var path=Bundle.GetAllAssetNames().FirstOrDefault(p=>p.EndsWith("/vfx_fire_01_medium_smoke.prefab"));if(path==null)return;
  foreach(var ps in root.GetComponentsInChildren<ParticleSystem>(true))if(new[]{"Campfire Flames","Campfire Core","Campfire Embers","Campfire Smoke"}.Contains(ps.name))ps.gameObject.SetActive(false);
  var obj=UnityEngine.Object.Instantiate(Bundle.LoadAsset<GameObject>(path),root);obj.name="Supplier Fire URP";obj.transform.localPosition=Vector3.up*.18f;obj.transform.localRotation=Quaternion.identity;obj.transform.localScale=Vector3.one*.48f;
  Debug.Log("[SupplierArt] Campfire uses official Vefects URP Fire Medium Smoke");
 }
 public static IEnumerator Check(Camera observer)
 {
  string report=Path.Combine(RecoveryArt.EvidencePath,"supplier-checks.txt");File.WriteAllText(report,"Supplier package integration "+DateTime.UtcNow.ToString("O")+"\n");
  File.AppendAllText(report,(Ready?"PASS ":"FAIL ")+"supplier bundle loaded; nature renderer replacements="+natureCount+"; fitted shared meshes="+fitted.Count+"\n");if(!Ready)yield break;
  var camp=UnityEngine.Object.FindFirstObjectByType<CampfireEffects>();var fire=camp?camp.transform.Find("Supplier Fire URP"):null;
  File.AppendAllText(report,(fire?"PASS ":"FAIL ")+"official fire connected to real campfire\n");
  var wind=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None).FirstOrDefault(t=>t.name=="Vefects Wind VFX Runtime");File.AppendAllText(report,(wind?"PASS ":"FAIL ")+"original weather wind adapter exists\n");
  foreach(var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(r=>r.transform.GetComponentsInParent<Transform>(true).Any(t=>t.name=="Supplier Fire URP"||t.name=="Vefects Wind VFX Runtime")))
   CheckRenderer(report,r);
  if(fire){observer.transform.position=fire.position+new Vector3(2,1.6f,-2.5f);observer.transform.LookAt(fire.position+Vector3.up*.8f);yield return new WaitForSecondsRealtime(3);ScreenCapture.CaptureScreenshot(Path.Combine(RecoveryArt.EvidencePath,"supplier-fire-runtime.png"));yield return new WaitForSecondsRealtime(1);}
  var gallery=new GameObject("Supplier particle acceptance");gallery.transform.position=new Vector3(90,50,90);var staging=UnityEngine.Object.Instantiate(Bundle.LoadAsset<GameObject>("assets/supplierbuilt/vendorwind.prefab"),gallery.transform);staging.transform.localPosition=Vector3.zero;
  foreach(var ps in staging.GetComponentsInChildren<ParticleSystem>(true)){ps.gameObject.SetActive(true);ps.Play();ps.Simulate(4,true,true);ps.Play();}
  observer.transform.position=gallery.transform.position+new Vector3(4,3,-6);observer.transform.LookAt(gallery.transform.position+Vector3.up);yield return new WaitForSecondsRealtime(3);ScreenCapture.CaptureScreenshot(Path.Combine(RecoveryArt.EvidencePath,"supplier-wind-runtime.png"));yield return new WaitForSecondsRealtime(1);UnityEngine.Object.Destroy(gallery);
 }
 static void CheckRenderer(string report,Renderer r)
 {
  var psr=r as ParticleSystemRenderer;var ps=r.GetComponent<ParticleSystem>();
  bool body=psr==null||psr.renderMode!=ParticleSystemRenderMode.None;
  bool trails=ps&&ps.trails.enabled;
  var mats=r.sharedMaterials;
  bool bodyOk=!body||(mats.Length>0&&mats.All(m=>m&&m.shader&&m.shader.isSupported));
  var trail=psr?psr.trailMaterial:null;
  bool trailOk=!trails||(trail&&trail.shader&&trail.shader.isSupported);
  string detail=string.Join("|",mats.Select(m=>!m?"NULL":m.name+"/"+(m.shader?m.shader.name:"NO_SHADER")+"/supported="+(m.shader&&m.shader.isSupported)));
  File.AppendAllText(report,(!body&&!trails?"SKIP ":bodyOk&&trailOk?"PASS ":"FAIL ")+"runtime supplier material "+r.name+"; mode="+(psr?psr.renderMode.ToString():r.GetType().Name)+"; enabled="+r.enabled+"; active="+r.gameObject.activeInHierarchy+"; particles="+(ps?ps.particleCount:0)+"; materials="+detail+"; trails="+trails+"; trailMaterial="+(trail?trail.name:"NULL")+"\n");
 }}

