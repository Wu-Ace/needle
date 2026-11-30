using System.IO;
using UnityEngine;
public static class RecoveryQuickEffects {
 static AssetBundle bundle;
 public static GameObject LoadEffect(string effect){
   if(!bundle){string path=Path.Combine(RecoveryArt.RuntimeFolder,"quick-effects");if(File.Exists(path))bundle=AssetBundle.LoadFromFile(path);}
   return bundle ? bundle.LoadAsset<GameObject>("assets/gabrielaguiarproductions/freequickeffectsvol1/prefabs/"+effect+".prefab") : null;
 }
 public static void Prepare(GameObject host){
 string name=host.name.Replace("(Clone)","").Trim();
 string effect=name=="ExplosionSmoke"?"vfx_smoke_01":name=="FuseSparks"?"vfx_sparks_01":null;
 if(effect==null||host.transform.Find("Official Quick Effects"))return;
 var prefab=LoadEffect(effect);if(!prefab)return;
 foreach(var p in host.GetComponentsInChildren<ParticleSystem>(true)){p.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);var em=p.emission;em.enabled=false;var r=p.GetComponent<Renderer>();if(r)r.enabled=false;}
 var obj=Object.Instantiate(prefab,host.transform,false);obj.name="Official Quick Effects";
 foreach(var p in obj.GetComponentsInChildren<ParticleSystem>(true)){var main=p.main;if(name=="FuseSparks"){
     var shape=p.shape;shape.enabled=false;
     main.startSpeed=new ParticleSystem.MinMaxCurve(.45f,1.1f);
     main.startLifetime=new ParticleSystem.MinMaxCurve(.08f,.18f);
     main.startSize=new ParticleSystem.MinMaxCurve(.022f,.045f);
     main.gravityModifier=0f;
   }
   main.playOnAwake=false;main.loop=false;main.stopAction=ParticleSystemStopAction.None;p.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);}
 Debug.Log("[QuickEffects] pool integration "+name+" -> "+effect);
 }
}
