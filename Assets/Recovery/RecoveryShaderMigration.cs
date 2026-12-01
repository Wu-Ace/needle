using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Uses compiled shaders built exclusively from the installed official URP package.
// Special procedural/UI shaders deliberately remain explicit migration blockers.
public static class RecoveryShaderMigration
{
 static AssetBundle bundle;
 static readonly Dictionary<string,Shader> official=new Dictionary<string,Shader>();
 static readonly Dictionary<int,Material> replacements=new Dictionary<int,Material>();
 public static Material ProceduralStrawMaterial {get;private set;}
 public static void Install()
 {
  string path=Path.Combine(RecoveryArt.RuntimeFolder,"cleared-shaders");
  if(!File.Exists(path))return;
  bundle=AssetBundle.LoadFromFile(path);if(!bundle)return;
  foreach(var shader in bundle.LoadAllAssets<Shader>())official[shader.name]=shader;
  if(official.TryGetValue("Workspace/Independent Procedural Straw",out var straw))ProceduralStrawMaterial=new Material(straw);
  Debug.Log("[ShaderMigration] bundleShaders="+official.Count+"; independentStraw="+(ProceduralStrawMaterial!=null));
 }
 static Shader surfaceShader;
 public static Shader SurfaceShader
 {
  get
  {
   if (surfaceShader) return surfaceShader;
#if UNITY_EDITOR
   surfaceShader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.unity.render-pipelines.universal/Shaders/Lit.shader");
   if (surfaceShader && surfaceShader.isSupported) return surfaceShader;
#endif
   if (official.TryGetValue("Universal Render Pipeline/Lit", out surfaceShader) && surfaceShader && surfaceShader.isSupported)
    return surfaceShader;
   return surfaceShader = Shader.Find("Universal Render Pipeline/Lit");
  }
 }
 public static void Replace(Renderer renderer)
 {

  var materials=renderer.sharedMaterials;bool changed=false;
  for(int i=0;i<materials.Length;i++)
  {
   var old=materials[i];if(!old)continue;
   string name=old.shader ? old.shader.name : string.Empty;string target=null;
   if(name=="Recovered placeholder/Universal Render Pipeline/Lit" || name=="Needle in a Haystack/Stylized PBR Lit")target="Universal Render Pipeline/Lit";
   else if(name=="Needle in a Haystack/Handheld Preview Unlit")target="Universal Render Pipeline/Unlit";
   else if(name=="Needle in a Haystack/Interaction Outline")target="Workspace/Independent Interaction Outline";
   else if(name=="Needle in a Haystack/Toon Smoke"||name=="Needle in a Haystack/Rough Particles"||name=="Needle in a Haystack/Campfire Soft Puffs")target="Workspace/Independent Soft Particles";
   else if(name=="Universal Render Pipeline/Lit"||name=="Universal Render Pipeline/Unlit"||name=="Universal Render Pipeline/Particles/Unlit")target=name;
   bool broken = !old.shader || !old.shader.isSupported || name == "Hidden/InternalErrorShader";
   Shader shader = null;
   if (target != null)
   {
#if UNITY_EDITOR
    if (target.StartsWith("Universal Render Pipeline/")) shader = Shader.Find(target);
#endif
    if (target == "Universal Render Pipeline/Lit") shader = SurfaceShader;
    if (!shader || !shader.isSupported) official.TryGetValue(target, out shader);
   }
   if ((!shader || !shader.isSupported) && broken && !(renderer is ParticleSystemRenderer))
    shader = SurfaceShader;
   if (!shader || !shader.isSupported || old.shader == shader) continue;
   if(!replacements.TryGetValue(old.GetInstanceID(),out var material))
   {
    material=new Material(old){shader=shader,name=old.name+" [official URP]"};
    if(old.HasProperty("_BaseColor"))material.SetColor("_BaseColor",old.GetColor("_BaseColor"));
    else if(old.HasProperty("_Color"))material.SetColor("_BaseColor",old.GetColor("_Color"));
    if(old.HasProperty("_BaseMap"))material.SetTexture("_BaseMap",old.GetTexture("_BaseMap"));
    else if(old.HasProperty("_MainTex"))material.SetTexture("_BaseMap",old.GetTexture("_MainTex"));
    replacements[old.GetInstanceID()]=material;
   }
   materials[i]=material;changed=true;
  }
  if(changed)renderer.sharedMaterials=materials;
 }
}
