using System;
using System.Collections.Generic;
using UnityEngine;

// Independent analytic particle masks; preserves weather behaviour and emission.
public static class RecoveryWeatherArt
{
 static readonly Dictionary<string,Material> materials=new Dictionary<string,Material>();
 public static void Replace(ParticleSystemRenderer renderer,string path)
 {
  if(path!="Weather/Snow" && path.IndexOf("COZY",StringComparison.OrdinalIgnoreCase)<0)return;
  if(path.IndexOf("Cloud",StringComparison.OrdinalIgnoreCase)>=0){renderer.enabled=false;return;}
  string kind=path.IndexOf("Snow",StringComparison.OrdinalIgnoreCase)>=0?"Snow":path.IndexOf("Ripple",StringComparison.OrdinalIgnoreCase)>=0?"Ripple":path.IndexOf("Rain",StringComparison.OrdinalIgnoreCase)>=0?"Rain":"Mist";
  if(!materials.TryGetValue(kind,out var mat) || !mat || !mat.shader || !mat.shader.isSupported || mat.shader.name == "Hidden/InternalErrorShader")
  {
   bool dedicatedSnow = kind == "Snow";
   var shader = dedicatedSnow ? Resources.Load<Shader>("RecoverySnowParticle") : Shader.Find("Universal Render Pipeline/Particles/Unlit");
   bool ui = false;
   if (!shader || !shader.isSupported)
   {
    shader = Shader.Find("UI/Default");
    ui = true;
   }
   if (!shader || !shader.isSupported) { renderer.enabled = false; return; }
   var texture=new Texture2D(64,64,TextureFormat.RGBA32,false);texture.name="Original analytic weather "+kind;texture.wrapMode=TextureWrapMode.Clamp;var pixels=new Color[4096];
   for(int y=0;y<64;y++)for(int x=0;x<64;x++){float u=(x+.5f)/32-1,v=(y+.5f)/32-1,r=Mathf.Sqrt(u*u+v*v);float a=kind=="Rain"?Mathf.Clamp01((1-Mathf.Abs(u)*10)*(1-Mathf.Abs(v))):kind=="Ripple"?Mathf.Clamp01(1-Mathf.Abs(r-.7f)*12):kind=="Snow"?1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.28f,.9f,r)):Mathf.Pow(Mathf.Clamp01(1-r),3);pixels[y*64+x]=new Color(kind=="Snow"?.96f:.85f,kind=="Snow"?.98f:.92f,1,a);}
   texture.SetPixels(pixels);texture.Apply();mat=new Material(shader);mat.name="Original analytic weather material "+kind;mat.mainTexture=texture;if(!ui && !dedicatedSnow){mat.SetTexture("_BaseMap",texture);mat.SetColor("_BaseColor",Color.white);mat.SetFloat("_Surface",1);mat.SetFloat("_Blend",0);mat.SetFloat("_SrcBlend",5);mat.SetFloat("_DstBlend",10);mat.SetFloat("_ZWrite",0);mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");mat.renderQueue=3000;}
   materials[kind]=mat;
  }
  if(path=="Weather/Snow"){renderer.sharedMaterial=mat;return;}
  var slots=renderer.sharedMaterials;for(int i=0;i<slots.Length;i++)slots[i]=mat;renderer.sharedMaterials=slots;
 }
}
