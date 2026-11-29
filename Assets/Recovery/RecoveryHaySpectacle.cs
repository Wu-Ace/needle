using System.Collections;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

// Presentation only: original gift routes remain responsible for hay and rewards.
public sealed class RecoveryHaySpectacle : MonoBehaviour
{
 Material straw,accent; Transform[] pieces; LineRenderer ring; Vector3 center; float radius; bool rain; float started;
 public static void Play(bool adding)
 {
  var dome=FindFirstObjectByType<HayDomeRenderer>();if(!dome)return;
  var go=new GameObject("Gift spectacle: "+(adding?"Hay deluge":"Hay cyclone"));var active=go.AddComponent<RecoveryHaySpectacle>();
  active.rain=adding;active.center=dome.WorldBounds.center;active.radius=Mathf.Clamp(dome.WorldBounds.extents.magnitude,3,12);active.Begin();
 }
 void Begin()
 {
  var shader=Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Sprites/Default");
  straw=new Material(shader);straw.color=new Color(1,.71f,.16f);accent=new Material(shader);accent.color=rain?new Color(1,.42f,.08f):new Color(.25f,.85f,1);
  pieces=new Transform[180];
  for(int i=0;i<pieces.Length;i++)
  {
   var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.name="Flying hay";obj.transform.SetParent(transform);Destroy(obj.GetComponent<Collider>());obj.GetComponent<Renderer>().sharedMaterial=straw;
   obj.transform.localScale=rain&&i%12==0?new Vector3(.65f,.45f,.8f):new Vector3(.055f,.055f,.65f);pieces[i]=obj.transform;
  }
  ring=gameObject.AddComponent<LineRenderer>();ring.sharedMaterial=accent;ring.loop=true;ring.positionCount=80;ring.widthMultiplier=.12f;ring.useWorldSpace=true;
  started=Time.time;Debug.Log("[HaySpectacle] started "+(rain?"deluge":"cyclone"));
 }
 void Update()
 {
  float t=Time.time-started;if(t>4.5f){Destroy(gameObject);return;}
  float envelope=Mathf.Clamp01(t/.3f)*Mathf.Clamp01((4.5f-t)/.7f);
  for(int i=0;i<pieces.Length;i++)
  {
   float seed=i*.618034f;float phase=Mathf.Repeat(t*(rain?.62f:.38f)+seed,1);float angle=i*2.39996f+(rain?t*.35f:t*7+phase*5);
   float r=radius*(rain?Mathf.Sqrt(Mathf.Repeat(seed,1)):(1-phase)*.85f+.07f);
   float height=rain?Mathf.Lerp(radius*1.8f,-radius*.25f,phase*phase):Mathf.Lerp(-radius*.25f,radius*1.65f,phase);
   pieces[i].position=center+new Vector3(Mathf.Cos(angle)*r,height,Mathf.Sin(angle)*r);pieces[i].rotation=Quaternion.Euler(i*23+t*180,i*51+t*90,i*7+t*120);
   pieces[i].localScale=Vector3.Scale(rain&&i%12==0?new Vector3(.65f,.45f,.8f):new Vector3(.055f,.055f,.65f),Vector3.one*envelope);
  }
  float ringRadius=radius*(.65f+Mathf.Repeat(t*1.4f,1)*.55f);ring.widthMultiplier=.15f*envelope;
  for(int i=0;i<80;i++){float a=i*Mathf.PI*2/80;ring.SetPosition(i,center+new Vector3(Mathf.Cos(a)*ringRadius,-radius*.23f,Mathf.Sin(a)*ringRadius));}
 }
 void OnDestroy(){if(straw)Destroy(straw);if(accent)Destroy(accent);}
}
