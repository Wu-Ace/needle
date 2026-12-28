#if UNITY_EDITOR
using UnityEngine;
using System.Collections.Generic;

// Shared world-space emitters keep old trails and smoke independent of the held prop.
internal sealed class ArcadeShotArt : MonoBehaviour {
    ParticleSystem glow, core, smoke, sparks;
    Texture2D radial;
    readonly List<Material> materials=new();
    static readonly Color[] hues={new(1,.51f,.05f),new(.04f,.88f,1),new(1,.31f,.03f),new(.1f,.73f,1),new(1,.55f,.03f),new(1,.26f,.03f)};
    static readonly Color hot=new(1,.99f,.8f);
    void Awake(){
        radial=new Texture2D(64,64,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
        for(int y=0;y<64;y++)for(int x=0;x<64;x++){
            float r=new Vector2(x-31.5f,y-31.5f).magnitude/32;
            radial.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-r*r),3)));
        }
        radial.Apply(false,true);
        glow=Layer("Light cores and trails",radial,3000,3);
        core=Layer("White hot centers",radial,2000,4);
        smoke=Layer("Drifting smoke",Resources.Load<Texture2D>("BloodFX/Smoke"),320,0);
        sparks=Layer("Impact sparks",radial,700,2);
        var renderer=sparks.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode=ParticleSystemRenderMode.Stretch;renderer.lengthScale=2;renderer.velocityScale=.037f;
        var main=sparks.main;main.gravityModifier=1.25f;
        var size=smoke.sizeOverLifetime;size.enabled=true;
        size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,.32f,1,1));
    }
    ParticleSystem Layer(string name,Texture texture,int limit,int order){
        var obj=new GameObject(name);obj.transform.SetParent(transform,false);
        var ps=obj.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var m=ps.main;m.loop=true;m.simulationSpace=ParticleSystemSimulationSpace.World;m.maxParticles=limit;m.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
        var emission=ps.emission;emission.enabled=false;var shape=ps.shape;shape.enabled=false;
        var mat=new Material(Shader.Find("Sprites/Default")){mainTexture=texture?texture:radial};materials.Add(mat);
        var r=obj.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=mat;r.sortingOrder=order;r.sortMode=ParticleSystemSortMode.YoungestInFront;
        var fade=ps.colorOverLifetime;fade.enabled=true;var gradient=new Gradient();
        gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.8f,.25f),new GradientAlphaKey(0,1)});fade.color=gradient;
        ps.Play();return ps;
    }
    static void Dot(ParticleSystem ps,Vector3 p,Vector3 v,float size,float life,Color color){
        ps.Emit(new ParticleSystem.EmitParams{position=p,velocity=v,startSize=size,startLifetime=life,startColor=color,rotation=Random.Range(0,360)},1);
    }
    public void Vent(Vector3 p,Vector3 direction,int slot){
        float scale=slot==5?1.8f:slot==2?1.4f:1;
        for(int i=0;i<3;i++)Dot(smoke,p+direction*(i*.045f),direction*(.35f+i*.24f)+Vector3.up*(.58f+i*.13f)+Random.insideUnitSphere*.18f,
            (.60f+i*.11f)*scale,.43f+i*.09f,new Color(.5f,.54f,.59f,slot==4||slot==1?.27f:.51f));
    }
    readonly Queue<TrailRenderer> idle=new();
    Material ribbon;
    public TrailRenderer BeginTrail(Vector3 start,int slot){
        TrailRenderer line;
        if(idle.Count>0)line=idle.Dequeue();
        else{
            line=new GameObject("Traveling tracer").AddComponent<TrailRenderer>();
            line.transform.SetParent(transform,false);
            if(!ribbon){ribbon=new Material(Shader.Find("Sprites/Default"));materials.Add(ribbon);}
            line.sharedMaterial=ribbon;line.minVertexDistance=.012f;line.numCapVertices=4;
            line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows=false;line.sortingOrder=3;
        }
        line.transform.position=start;line.gameObject.SetActive(true);line.Clear();
        line.time=.078f;line.startWidth=slot==2?.115f:.082f;line.endWidth=.004f;
        var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(hot,0),new GradientColorKey(new Color(1,.85f,.22f),.5f),new GradientColorKey(new Color(1,.35f,.04f),1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.95f,.55f),new GradientAlphaKey(0,1)});line.colorGradient=gradient;
        line.emitting=true;line.AddPosition(start);return line;
    }
    public void MoveTrail(TrailRenderer line,Vector3 point){
        line.transform.position=point;
        Dot(glow,point,Vector3.zero,.36f,.028f,new Color(1,.62f,.12f,.42f));
        Dot(core,point,Vector3.zero,.17f,.023f,hot);
    }
    public void EndTrail(TrailRenderer line,Vector3 point){
        line.AddPosition(point);line.emitting=false;StartCoroutine(Recycle(line));
    }
    System.Collections.IEnumerator Recycle(TrailRenderer line){
        yield return new WaitForSeconds(line.time+.035f);
        line.Clear();line.gameObject.SetActive(false);idle.Enqueue(line);
    }
    public void Flight(Vector3 p,Vector3 direction,float traveled,int slot){
        var tint=hues[slot];float w=(slot==5?.32f:slot==2?.29f:.23f)*Mathf.Clamp(1+traveled*.039f,1,2.6f);
        float length=Mathf.Min(traveled,slot==5?5.6f:4.5f);
        for(int i=32;i>=0;i--){
            float t=i/32f;var q=p-direction*(length*t);
            var c=tint;c.a=.82f*(1-t);
            Dot(glow,q,Vector3.zero,w*(1.85f-t),.077f,c);
            Dot(core,q,Vector3.zero,w*(.62f-.55f*t),.047f,Color.Lerp(Color.white,c,t));
        }
        Dot(glow,p,Vector3.zero,w*5,.065f,new Color(tint.r,tint.g,tint.b,.46f));
        Dot(core,p,Vector3.zero,w*1.55f,.049f,Color.white);
        if(slot==5)Dot(smoke,p,Vector3.up*.38f,.57f,.39f,new Color(.58f,.53f,.49f,.35f));
    }
    public void Burst(Vector3 p,Vector3 incoming,int slot){
        float k=slot==5?1.7f:slot==2?1.25f:1;
        p-=incoming*.055f;
        Dot(glow,p,Vector3.zero,2.1f*k,.16f,new Color(1,.45f,.04f,.86f));
        Dot(core,p,Vector3.zero,.85f*k,.11f,Color.white);
        for(int i=0;i<18*k;i++){
            var v=(Random.onUnitSphere-incoming*.45f+Vector3.up*.45f)*Random.Range(3f,8f)*k;
            Dot(sparks,p,v,Random.Range(.09f,.18f),Random.Range(.20f,.46f),Color.Lerp(hot,new Color(1,.39f,.015f),Random.value));
        }
        for(int i=0;i<5;i++)Dot(smoke,p,Random.insideUnitSphere*.8f+Vector3.up*.95f-incoming*.45f,Random.Range(.7f,1.35f)*k,.52f+i*.05f,new Color(.43f,.36f,.31f,.47f));
    }
    void OnDestroy(){foreach(var m in materials)if(m)Destroy(m);if(radial)Destroy(radial);}
}
#endif
