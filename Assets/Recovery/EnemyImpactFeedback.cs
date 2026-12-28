using UnityEngine;
using System.Collections;
internal sealed class EnemyImpactFeedback:MonoBehaviour {
 ParticleSystem fx;Material mat;Texture2D dot;AudioClip[] clips;AudioClip[] hits; AudioSource[] voices;int voice;
 float marked=-10;bool kill;
 ParticleSystem splat,mist;
 Material splatMat,mistMat;
 ParticleSystem Layer(string name,bool animated,out Material material){
    var go=new GameObject(name);go.transform.SetParent(transform,false);
    var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
    var main=ps.main;main.loop=false;main.playOnAwake=false;main.maxParticles=96;main.simulationSpace=ParticleSystemSimulationSpace.World;
    var emission=ps.emission;emission.enabled=false;var shape=ps.shape;shape.enabled=false;
    material=new Material(Shader.Find("Sprites/Default")){mainTexture=Resources.Load<Texture2D>("BloodFX/"+name)};
    var renderer=go.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;renderer.maxParticleSize=1f;renderer.sortingOrder=animated?2:1;
    if(animated){var sheet=ps.textureSheetAnimation;sheet.enabled=true;sheet.numTilesX=sheet.numTilesY=3;sheet.frameOverTime=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,0,1,.999f));}
    var fade=ps.colorOverLifetime;fade.enabled=true;var g=new Gradient();
    g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(1,.38f),new GradientAlphaKey(0,1)});fade.color=g;
    ps.Play();return ps;
 }
 void Spray(Vector3 p,Vector3 dir,bool fatal,int amount){
    float scale=2f*(fatal?1.45f:1f)*(1+.12f*(amount-1));
    var origin=p-dir.normalized*.24f;
    for(int i=0;i<(fatal?5:3);i++){
        float angle=360f*i/(fatal?5:3)+Random.Range(-22f,22f);
        splat.Emit(new ParticleSystem.EmitParams{position=origin,velocity=-dir*.45f+Vector3.up*.55f,rotation=angle,
          startColor=i%2==0?new Color(.83f,.014f,.032f):new Color(.44f,.005f,.018f),startSize=Random.Range(3.1f,4.1f)*scale,startLifetime=Random.Range(.29f,.43f)},1);
    }
    mist.Emit(new ParticleSystem.EmitParams{position=origin,velocity=Vector3.up*.85f,rotation=Random.Range(0,360),startColor=new Color(.72f,.015f,.03f,.46f),startSize=1.65f*scale,startLifetime=.32f},1);
 }
 const int MarkLimit=48;
 readonly SpriteRenderer[] stains=new SpriteRenderer[MarkLimit];
 readonly float[] born=new float[MarkLimit];
 readonly Sprite[] shapes=new Sprite[3];
 int cursor;
 internal void Stain(Vector3 point,Vector3 feet,Vector3 direction,bool fatal){
    var forward=Vector3.ProjectOnPlane(direction,Vector3.up).normalized;
    if(forward.sqrMagnitude<.01f)forward=Vector3.forward;
    var side=Vector3.Cross(Vector3.up,forward);
    PlaceStain(point-forward*.26f+side*Random.Range(-.18f,.18f),feet,fatal?4.6f:3.4f);
    PlaceStain(point+side*(Random.value<.5f?-.78f:.78f)+forward*.16f,feet,fatal?3.3f:2.1f);
 }
 void PlaceStain(Vector3 pos,Vector3 feet,float size){
    Vector3 normal=Vector3.up;
    pos.y=feet.y;
    if(Physics.Raycast(pos+Vector3.up*.8f,Vector3.down,out var floor,2f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&floor.normal.y>.45f&&!floor.rigidbody){
        normal=floor.normal;pos=floor.point;
    }
    int i=cursor++%MarkLimit;
    if(!stains[i]){
        var go=new GameObject("Ground blood");go.transform.SetParent(transform,false);
        stains[i]=go.AddComponent<SpriteRenderer>();
    }
    var r=stains[i];int variant=Random.Range(0,3);
    if(!shapes[variant]){
        var atlas=Resources.Load<Texture2D>("BloodFX/BloodSplat");int w=atlas.width/3;
        shapes[variant]=Sprite.Create(atlas,new Rect(variant*w,atlas.height-w,w,w),new Vector2(.5f,.5f),w,0,SpriteMeshType.FullRect);
    }
    r.sprite=shapes[variant];r.enabled=true;born[i]=Time.time;
    r.transform.SetPositionAndRotation(pos+normal*(.014f+i*.00008f),Quaternion.AngleAxis(Random.Range(0,360),normal)*Quaternion.FromToRotation(Vector3.back,normal));
    r.transform.localScale=Vector3.one*size*Random.Range(.85f,1.18f);
    r.color=new Color(.48f,.009f,.023f,.9f);
 }
 void Update(){
    for(int i=0;i<MarkLimit;i++){
        var r=stains[i];if(!r||!r.enabled)continue;
        float age=Time.time-born[i];if(age>=12){r.enabled=false;continue;}
        var c=r.color;c.a=.9f*Mathf.Clamp01((12-age)/3);r.color=c;
    }
 }
 void Init(){
 splat=Layer("BloodSplat",true,out splatMat);mist=Layer("Smoke",false,out mistMat);
 fx=gameObject.AddComponent<ParticleSystem>();fx.Stop();var main=fx.main;main.loop=false;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;main.gravityModifier=.9f;main.maxParticles=450;
 var emission=fx.emission;emission.enabled=false;
 dot=new Texture2D(32,32);for(int y=0;y<32;y++)for(int x=0;x<32;x++){float r=new Vector2((x-15.5f)/15f,(y-15.5f)/15f).magnitude;dot.SetPixel(x,y,new Color(1,1,1,1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.76f,1,r))));}dot.Apply();
 mat=new Material(Shader.Find("Sprites/Default"));mat.mainTexture=dot;fx.GetComponent<ParticleSystemRenderer>().sharedMaterial=mat;
 var shrink=fx.sizeOverLifetime;shrink.enabled=true;shrink.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,1,1,.12f));fx.Play();
 voices=new AudioSource[8];for(int i=0;i<voices.Length;i++){var obj=new GameObject("Impact voice");obj.transform.SetParent(transform,false);var a=voices[i]=obj.AddComponent<AudioSource>();a.spatialBlend=1;a.minDistance=2;a.maxDistance=40;a.playOnAwake=false;}
 hits=new AudioClip[]{Resources.Load<AudioClip>("EnemyHitAudio/522091__magnuswaker__pound-of-flesh-1"),Resources.Load<AudioClip>("EnemyHitAudio/528263__magnuswaker__pound-of-flesh-2"),Resources.Load<AudioClip>("EnemyHitAudio/530117__magnuswaker__pound-of-flesh-3")};
 clips=new AudioClip[4];for(int i=2;i<4;i++){int n=i<2?3400:6700;float[] data=new float[n];var rand=new System.Random(71+i);float freq=i%2==0?720:145;for(int k=0;k<n;k++){float t=k/22050f;data[k]=(.45f*Mathf.Sin(2*Mathf.PI*freq*t)+.38f*((float)rand.NextDouble()*2-1))*Mathf.Exp(-t*(i<2?35:16));}clips[i]=AudioClip.Create("Enemy impact "+i,n,1,22050,false);clips[i].SetData(data,0);}
 }
 void Sound(Vector3 p,AudioClip clip){if(!clip||!Application.isPlaying)return;var a=voices[voice++%voices.Length];a.transform.position=p;a.clip=clip;a.volume=.38f;a.Play();}
 internal void Land(Vector3 p,bool heavy,float wait)=>StartCoroutine(Landing(p,heavy,wait));
 IEnumerator Landing(Vector3 p,bool heavy,float wait){yield return new WaitForSeconds(wait);Sound(p,clips[heavy?3:2]);}
#if UNITY_EDITOR
 internal bool HitAudioReady=>hits!=null&&System.Array.TrueForAll(hits,c=>c&&c.samples>0);
#endif
 internal int Bursts{get;private set;}
 internal void Emit(Vector3 p,Vector3 dir,bool heavy,bool fatal,int amount,int id){
 if(!fx)Init();Bursts++;int slot=-1,amountShown=amount;
 for(int i=0;i<numbers.Length;i++)if(numbers[i].id==id&&Time.time-numbers[i].time<.38f){slot=i;break;}
 if(slot<0)slot=next++%numbers.Length;else amountShown+=numbers[slot].damage;
 numbers[slot]=(p,Time.time,amountShown,id);kill=fatal;marked=Time.unscaledTime;Sound(p,hits[Random.Range(0,hits.Length)]);
 int strength=Mathf.Clamp(Mathf.RoundToInt(amount/10f),1,3);Spray(p,dir,fatal,strength);int n=(fatal?48:27)+strength*2;
 for(int i=0;i<n;i++){bool blood=i%4!=0;var jitter=Random.insideUnitSphere;var v=dir*Random.Range(.45f,1.5f)+jitter*(fatal?5.4f:3.7f)+Vector3.up*.9f;
 var tint=blood?Color.Lerp(new Color(.37f,.012f,.027f),new Color(.91f,.045f,.065f),Random.value):heavy?new Color(.95f,.58f,.22f):new Color(.86f,.78f,.60f);
 fx.Emit(new ParticleSystem.EmitParams{position=p+jitter*.045f,velocity=v,startColor=tint,startSize=Random.Range(.045f,.135f)*(blood?2:1)*(fatal?1.25f:1),startLifetime=Random.Range(.18f,.42f)},1);}
 }
 readonly (Vector3 point,float time,int damage,int id)[] numbers=new (Vector3,float,int,int)[48];
 int next;
 GUIStyle label;
 internal static Matrix4x4 ViewProjection;
 void DrawNumbers(){
    if(label==null)label=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,clipping=TextClipping.Overflow};
    var old=GUI.color;
    for(int i=0;i<numbers.Length;i++){
        var n=numbers[i];float t=(Time.time-n.time)/.69f;if(n.damage<=0||t<0||t>=1)continue;
        var world=n.point+Vector3.up*.34f;
        var clip=ViewProjection*new Vector4(world.x,world.y,world.z,1);if(clip.w<=0)continue;
        var pos=new Vector2((1+clip.x/clip.w)*Screen.width*.5f,(1+clip.y/clip.w)*Screen.height*.5f);
        float scale=Mathf.Clamp(Screen.height/900f,.7f,1.8f);
        label.fontSize=Mathf.RoundToInt(scale*(22+4*Mathf.Sqrt(n.damage))*(1+.24f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(t*4))));
        var rect=new Rect(pos.x-65+(i%3-1)*27*scale,Screen.height-pos.y-38-85*scale*(1-(1-t)*(1-t)),130,76);
        string value="-"+n.damage;GUI.color=new Color(1,1,1,Mathf.Clamp01((1-t)*4));
        label.normal.textColor=new Color(.19f,.07f,.025f);
        for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)if(x!=0||y!=0){var r=rect;r.x+=2*x;r.y+=2*y;GUI.Label(r,value,label);}
        label.normal.textColor=new Color(1,.12f,.12f);GUI.Label(rect,value,label);
    }
    GUI.color=old;
 }
 void OnGUI(){DrawNumbers();float age=Time.unscaledTime-marked;if(age>(kill?.16f:.08f))return;var old=GUI.color;var m=GUI.matrix;var c=new Vector2(Screen.width*.5f,Screen.height*.5f);GUI.color=kill?new Color(1,.63f,.19f):Color.white;GUIUtility.RotateAroundPivot(45,c);
 for(int i=0;i<4;i++){GUI.DrawTexture(new Rect(c.x+6,c.y-1,kill?8:5,2),Texture2D.whiteTexture);GUIUtility.RotateAroundPivot(90,c);}GUI.matrix=m;GUI.color=old;}
 void OnDestroy(){foreach(var sprite in shapes)if(sprite)DestroyImmediate(sprite);if(splatMat)DestroyImmediate(splatMat);if(mistMat)DestroyImmediate(mistMat);if(mat)DestroyImmediate(mat);if(dot)DestroyImmediate(dot);if(clips!=null)foreach(var c in clips)if(c)DestroyImmediate(c);}
}

