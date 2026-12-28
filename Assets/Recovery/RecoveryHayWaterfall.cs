using System;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

// Original gift handler owns all gameplay. This reverses the drone's presentation curve.
public sealed class RecoveryHayWaterfall : MonoBehaviour
{
    readonly HayVisualBudget.Flights visualFlights = new();
    const int GatherCapacity=1280, RainCapacity=1400;
    struct Flight {public Vector3 Source,Intake;public float Angle,Radius,Offset,Life,Size,Tilt;public Color Color;}
    Flight[] flights=null;
    ParticleSystem.Particle[] particles=null;
    ParticleSystem system;
    Material material;
    Mesh straw;
    float started, nextRefresh;
    int surfaceSlice;
    HaystackDirector rainPile;
    RecoveryWorldHayRain worldRain;
    public float Duration {get;private set;}
    public Vector3 Focus {get;private set;}
    internal bool FinishedPresentation => !gathering && Time.time - started >= Duration + 1f &&
        (!worldRain || worldRain.FinishedLanding) && !RiftMouth.Current;
    public int LiveParticles => system?system.particleCount:0;
    internal static void CancelRain(HaystackDirector pile)
    {
        foreach (var rain in FindObjectsByType<RecoveryHayWaterfall>(FindObjectsSortMode.None))
        {
            if (rain.gathering || rain.rainPile != pile) continue;
            rain.gameObject.SetActive(false);
            Destroy(rain.gameObject);
        }
    }

    static Material rainInk;
    static Mesh rainBlades;
    static Material RainInk => rainInk?rainInk:rainInk=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")??Shader.Find("Sprites/Default")){enableInstancing=true};
    static Mesh RainBlades => rainBlades?rainBlades:rainBlades=RecoveryDroneSuction.BuildScatteredBundle(tuftCount: 6);
    internal static void WarmGraphics(Vector3 eye,Vector3 targetPoint){
        if (NeedleInAHaystack.LiveStartupPolicy.LowMemory) return;
        // Exercise the actual mesh-particle variant while the level cover is still up.
        // Only the off-screen camera can see this isolated preview.
        var preview=new GameObject("Hay Rain GPU warmup");preview.transform.position=eye;preview.transform.LookAt(targetPoint);
        var camera=preview.AddComponent<Camera>();if(Camera.main)camera.CopyFrom(Camera.main);camera.enabled=false;camera.nearClipPlane=.1f;
        camera.rect=new Rect(0,0,1,1);
        var node=new GameObject("Warm instanced straw");node.transform.SetParent(preview.transform,false);
        var ps=node.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=ps.main;main.simulationSpace=ParticleSystemSimulationSpace.Local;main.maxParticles=4;main.startRotation3D=true;
        var emission=ps.emission;emission.enabled=false;
        var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.renderMode=ParticleSystemRenderMode.Mesh;renderer.mesh=RainBlades;
        renderer.enableGPUInstancing=true;renderer.sharedMaterial=RainInk;renderer.shadowCastingMode=ShadowCastingMode.Off;
        ps.Play();ps.Emit(new ParticleSystem.EmitParams{position=Vector3.forward*2,startLifetime=2,startSize=1,startColor=Color.white},1);ps.Pause();
        var target=RenderTexture.GetTemporary(160,90,24,camera.allowHDR?RenderTextureFormat.DefaultHDR:RenderTextureFormat.Default);var previous=RenderTexture.active;
        try{camera.targetTexture=target;camera.Render();}
        finally{camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);Destroy(preview);}
    }

    Transform portalMount;
    System.Collections.IEnumerator preparation;
    int generation;

    internal static RecoveryHayWaterfall PrepareRain(HaystackDirector d,string payload,Transform owner)
    {
        var root=new GameObject("Hay Rain - golden handful waterfall");
        root.SetActive(false);
        root.transform.SetParent(owner,false);
        var effect=root.AddComponent<RecoveryHayWaterfall>();
        effect.rainPile=d;
        effect.generation=d.GiftPileGeneration;
        effect.Duration=10;
        try {var value=(string)Newtonsoft.Json.Linq.JObject.Parse(payload)["duration"];if(float.TryParse(value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var seconds)&&seconds>0)effect.Duration=Mathf.Clamp(seconds,3,60);}catch{}
        effect.Focus=d.DomeCenterWorld;
        root.transform.position=effect.Focus;
        effect.preparation=effect.PrepareVisuals(Mathf.Clamp(d.DomeRadius,7,18));
        return effect;
    }

    internal void PrepareWeather(){if(worldRain)worldRain.PrepareDrops();}

    internal bool PrepareStep()
    {
        if(preparation==null)return false;
        if(preparation.MoveNext())return true;
        preparation=null;
        return false;
    }

    public static RecoveryHayWaterfall Play(string payload)
    {
        var pile=HaystackDirector.ActiveLocalDirector;if(!pile)return null;
        var old=FindFirstObjectByType<RecoveryHayWaterfall>();if(old && !old.gathering){old.gameObject.SetActive(false);Destroy(old.gameObject);}
        var effect=HayRainIntro.TakePreparedRain();
        if(effect && (effect.rainPile!=pile || effect.generation!=pile.GiftPileGeneration)){
            Destroy(effect.gameObject);effect=null;
        }
        if(!effect)effect=PrepareRain(pile,payload,null);
        while(effect.PrepareStep()){}
        effect.transform.SetParent(null,true);
        effect.filmStorm=HayRainIntro.Matching;
        effect.gameObject.SetActive(true);
        RiftMouth.Open(effect.portalMount,Mathf.Clamp(pile.DomeRadius,7,18)*1.25f,effect.Duration);
        effect.worldRain.StartRain();
        effect.StartParticles();
        return effect;
    }
    bool gathering, filmStorm;

    public static RecoveryHayWaterfall Gather(HaystackDirector director)
    {
        var effect = new GameObject("Reset hay rain").AddComponent<RecoveryHayWaterfall>();
        effect.gathering = true;
        effect.Duration = float.PositiveInfinity;
        effect.Focus = director.DomeCenterWorld;
        effect.BuildParticles();
        effect.SeedGather(Mathf.Max(3f, director.DomeRadius));
        effect.StartParticles();
        return effect;
    }

    void SeedGather(float radius)
    {
        var random = new System.Random(818);
        float Sample() => (float)random.NextDouble();
        var terrains = Terrain.activeTerrains;
        var camera = Camera.main;
        Vector3 viewer = camera ? camera.transform.position : Focus;
        var director = HaystackDirector.ActiveLocalDirector;
        for (int i = 0; i < GatherCapacity; i++)
        {
            float angle = Sample() * Mathf.PI * 2;
            Vector3 outward = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            Vector3 source = i < GatherCapacity * 7 / 12 ? viewer + outward * (6f + 46f * Sample())
                                      : Focus + outward * radius * (1.2f + 5f * Sample());
            if (i >= GatherCapacity * 3 / 4 && terrains.Length > 0)
            {
                var terrain = terrains[i % terrains.Length];
                var size = terrain.terrainData.size;
                source = terrain.transform.position + new Vector3(Sample() * size.x, 0, Sample() * size.z);
            }
            source.y = Focus.y;
            foreach (var terrain in terrains)
            {
                var local = source - terrain.transform.position;
                var size = terrain.terrainData.size;
                if (local.x < 0 || local.z < 0 || local.x > size.x || local.z > size.z) continue;
                source.y = terrain.transform.position.y + terrain.SampleHeight(source);
                break;
            }
            source.y += i % 3 == 0 ? .5f + 2f * Sample() : 3f + 45f * Sample();
            float life = 1.2f + .8f * Sample();
            flights[i] = new Flight {
                Source = source, Intake = Focus + outward * radius * .4f + Vector3.up * director.DomeHeight * .75f,
                Angle = angle, Radius = 3f * Sample(), Offset = Sample() * life, Life = life,
                Size = 1.5f + 1.2f * Sample(), Tilt = Sample() * 360f,
                Color = Color.Lerp(new Color(.66f,.40f,.12f), new Color(1,.87f,.51f), Sample())
            };
        }
    }

    void BuildParticles()
    {
        int capacity=gathering?GatherCapacity:RainCapacity; flights=new Flight[capacity];particles=new ParticleSystem.Particle[capacity]; system=gameObject.AddComponent<ParticleSystem>();system.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=system.main;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=gathering ? GatherCapacity : RainCapacity;main.startRotation3D=true;
        var emission=system.emission;emission.enabled=false;
        // Exact same mesh and vertex-colored material as the drone suction, not substitute sticks.
        straw=gathering?RecoveryDroneSuction.BuildHandful():RainBlades;
        material=gathering?new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")??Shader.Find("Sprites/Default")):RainInk;
        var renderer=system.GetComponent<ParticleSystemRenderer>();renderer.renderMode=ParticleSystemRenderMode.Mesh;renderer.mesh=straw;renderer.enableGPUInstancing=!gathering;renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.alignment=ParticleSystemRenderSpace.World;
    }
    System.Collections.IEnumerator PrepareVisuals(float radius)
    {
        BuildParticles();
        yield return null;
        var rift=new GameObject("Cosmic hay portal").transform;rift.SetParent(transform,false);
        float summit = Mathf.Max(Focus.y + rainPile.DomeHeight, rainPile.PhysicsHay?.SurfaceHeight(Focus) ?? Focus.y);
        rift.position = new Vector3(Focus.x, summit + Mathf.Max(28f, radius * 2.7f), Focus.z);
        var portalPosition=rift.position;
        portalMount=rift;
        var random=new System.Random(8169);
        for(int i=0;i<RainCapacity;i++)
        {
            float angle=(float)random.NextDouble()*Mathf.PI*2;
            if(i>0 && i%128==0)yield return null;
            float size=i%13==0?3.1f:1.1f+(float)random.NextDouble()*1.25f;
            int stream=i%4;
            Vector3 anchor=Focus+Vector3.right*((stream-1)*radius*.45f);
            bool broad=stream==3;if(broad)anchor=Focus;
            float life=1.25f+(float)random.NextDouble()*1.05f;
            Vector3 jitter=new Vector3((float)random.NextDouble()-.5f,0,(float)random.NextDouble()-.5f)*radius*.85f;
            Vector3 source = anchor + jitter;
            // Sample the surface as each flight enters the storm.
            flights[i]=new Flight {Source=source,Intake=portalPosition+(anchor+jitter-Focus)*1.08f,Angle=angle,Radius=radius*(broad?.8f:.4f)*Mathf.Sqrt((float)random.NextDouble()),Offset=-(float)random.NextDouble()*.7f-.25f,Life=life,Size=size,Tilt=(float)random.NextDouble()*360,Color=Color.Lerp(new Color(.69f,.44f,.10f),new Color(1,.83f,.33f),(float)random.NextDouble())};
        }
        var bed = RecoverySettledHayRain.Get(rainPile);
        var weather=new GameObject("Worldwide golden hay rain");weather.transform.SetParent(transform);weather.transform.position=portalPosition;
        worldRain = weather.AddComponent<RecoveryWorldHayRain>();
        worldRain.Initialize(straw,material,Duration,Focus,bed);
    }
    void StartParticles()
    {
        started=Time.time;system.Play();system.Pause();
        Debug.Log("[HayWaterfall] duration="+Duration);
        UpdateParticles();
    }
    internal static float NextRainRefresh(float scheduled)
    {
        const float interval = 1f / 30f;
        float now = Time.time;
        // Keep a steady cadence without replaying missed snapshots after a slow frame.
        return Mathf.Max(scheduled + interval, now + interval * .5f);
    }

    void LateUpdate()
    {
        if (gathering || Time.time >= nextRefresh) UpdateParticles();
    }
    void UpdateParticles()
    {
        if(!system)return;
        if (!gathering) nextRefresh = NextRainRefresh(nextRefresh);
        float elapsed=Time.time-started;if(elapsed>Duration+4.6f && (!worldRain || worldRain.FinishedLanding)){Destroy(gameObject);return;}
        int live=0;
        var lift=(!gathering && RiftMouth.Current)?RiftMouth.Current.Lift:Vector3.zero;
        int refreshSlice=surfaceSlice;
        surfaceSlice=(surfaceSlice+1)%17;
        int activeCapacity=gathering?GatherCapacity:elapsed>=Duration-1.55f?0:Mathf.Clamp(1+Mathf.FloorToInt(RainCapacity*Mathf.Lerp(.025f,1,Mathf.Pow(Mathf.Clamp01((elapsed+(filmStorm?Duration*.67f:0))/(Duration*.78f)),1.65f))),0,RainCapacity);
        visualFlights.Begin(this);
        for(int i=0;i<activeCapacity;i++)
        {
            ref var f=ref flights[i];float age=elapsed+f.Offset+(filmStorm?2.4f:0);if(age<0)continue;float cycle=Mathf.Floor(age/f.Life);
            if(cycle*f.Life-f.Offset-(filmStorm?2.4f:0)>=Duration)continue;
            if (!visualFlights.Show(i, (int)cycle)) continue;
            float t=(age-cycle*f.Life)/f.Life;
            Vector3 position;
            if (gathering)
                position = RecoveryDroneSuction.FlightPosition(f.Source, f.Intake, t, f.Angle, f.Radius);
            else
            {
                float fall = t * (.48f + .52f * t);
                var landing = f.Source;
                if(rainPile && rainPile.PhysicsHay!=null && (i%17)==refreshSlice){landing.y=rainPile.PhysicsHay.SurfaceHeight(landing);f.Source.y=landing.y;}
                // Cache the initial surface for the visual descent.
                position = Vector3.Lerp(f.Intake+lift, landing, fall);
                position.x += Mathf.Sin(t * 5f + f.Angle) * .8f;
            }
            ref var p=ref particles[live++];p.randomSeed=(uint)i+1;p.position=position;
            p.startSize=f.Size*(gathering ? 1f : .69f)*Mathf.Min(1,(1-t)*10);p.rotation3D=new Vector3(f.Tilt+t*180,f.Angle*Mathf.Rad2Deg-t*320,f.Tilt-t*240);
            p.startColor=f.Color;p.startLifetime=f.Life;p.remainingLifetime=f.Life*(1-t);
        }
        visualFlights.End();
        system.SetParticles(particles,live);
    }
    Texture2D rainTexture;
    static Mesh BuildRainStrand()
    {
        var mesh = new Mesh { name = "Crossed straw cluster" };
        var vertices = new Vector3[8];
        var uv = new Vector2[8];
        var triangles = new int[12];
        for(int face=0;face<2;face++)
        {
            Vector3 side = (face==0 ? Vector3.right : Vector3.forward) * .15f;
            int v=face*4, t=face*6;
            vertices[v]=-side-Vector3.up*.17f; vertices[v+1]=side-Vector3.up*.17f;
            vertices[v+2]=side+Vector3.up*.17f; vertices[v+3]=-side+Vector3.up*.17f;
            uv[v]=Vector2.zero; uv[v+1]=Vector2.right; uv[v+2]=Vector2.one; uv[v+3]=Vector2.up;
            triangles[t]=v; triangles[t+1]=v+1; triangles[t+2]=v+2;
            triangles[t+3]=v; triangles[t+4]=v+2; triangles[t+5]=v+3;
        }
        mesh.vertices=vertices; mesh.uv=uv; mesh.triangles=triangles; mesh.RecalculateBounds(); mesh.RecalculateNormals();
        return mesh;
    }
    void ConfigureRainMaterial()
    {
        const int size=64;
        var pixels=new Color32[size*size];
        var random=new System.Random(517);
        for(int blade=0;blade<24;blade++)
        {
            int x0=random.Next(5,59), y0=random.Next(1,15), y1=random.Next(40,63);
            float lean=random.Next(-18,19);
            byte shade=(byte)random.Next(175,255);
            for(int y=y0;y<=y1;y++)
            {
                float t=(float)(y-y0)/(y1-y0);
                int x=Mathf.RoundToInt(x0+lean*t+2f*Mathf.Sin(t*Mathf.PI));
                for(int dx=0;dx<(t>.85f?2:4);dx++)
                    if(x+dx>=0 && x+dx<size) pixels[y*size+x+dx]=new Color32(shade,(byte)(shade*.86f),(byte)(shade*.49f),255);
            }
        }
        rainTexture=new Texture2D(size,size,TextureFormat.RGBA32,true);
        rainTexture.wrapMode=TextureWrapMode.Clamp;
        rainTexture.SetPixels32(pixels); rainTexture.Apply(true,true);
        material.mainTexture=rainTexture;
        material.SetTexture("_BaseMap",rainTexture);
        material.SetFloat("_AlphaClip",1f); material.SetFloat("_Cutoff",.22f);
        material.SetFloat("_Cull",0f); material.EnableKeyword("_ALPHATEST_ON");
        material.renderQueue=2450;
    }
    void OnDestroy(){if(rainTexture)Destroy(rainTexture);if(gathering && material)Destroy(material);if(gathering && straw)Destroy(straw);}
}

internal sealed class HayRainIntro : MonoBehaviour
{
    UnityEngine.Video.VideoPlayer movie;
    HaystackDirector pile;
    Action dispatch;
    RenderTexture screen;
    UnityEngine.UI.RawImage image,foreground;
    static Texture2D tail,stream;
    internal static void PrepareStills(){
        if(!tail)tail=ReadStill("last-frame.jpg");
        if(!stream)stream=ReadStill("handoff-stream.png");
    }
    internal static void ReleaseStills(){
        decoderOwner=null;
        Destroy(tail);Destroy(stream);
        if(preparedMovie)Destroy(preparedMovie.gameObject);
        if(preparedScreen){preparedScreen.Release();Destroy(preparedScreen);}
    }
    static UnityEngine.Video.VideoPlayer preparedMovie;
    static RenderTexture preparedScreen;
    static Transform decoderOwner;
    internal static void PrepareMovie(Transform session){
        decoderOwner=session;
        if(preparedMovie)return;
        string path=System.IO.Path.Combine(Application.streamingAssetsPath,"HayRain","intro.mp4");
        if(!System.IO.File.Exists(path))return;
        var holder=new GameObject("Hay Rain video decoder");
        holder.transform.SetParent(session,false);
        preparedScreen=new RenderTexture(1280,720,0,RenderTextureFormat.ARGB32);
        preparedScreen.Create();
        preparedMovie=holder.AddComponent<UnityEngine.Video.VideoPlayer>();
        ConfigureMovie(preparedMovie,preparedScreen,path);
        preparedMovie.Prepare();
    }
    static void ConfigureMovie(UnityEngine.Video.VideoPlayer player,RenderTexture target,string path){
        player.playOnAwake=false;
        player.renderMode=UnityEngine.Video.VideoRenderMode.RenderTexture;player.targetTexture=target;
        player.audioOutputMode=UnityEngine.Video.VideoAudioOutputMode.Direct;player.isLooping=false;
        player.skipOnDrop=true;player.waitForFirstFrame=true;player.url=new Uri(path).AbsoluteUri;
    }
    static HayRainIntro visibleIntro;
    internal static bool CoversHud => visibleIntro && visibleIntro.hadFrame && (!visibleIntro.finished || Time.time-visibleIntro.fadeStart<.8f);
    static Texture2D ReadStill(string name){
        string path=System.IO.Path.Combine(Application.streamingAssetsPath,"HayRain",name);
        if(!System.IO.File.Exists(path))return null;
        var tex=new Texture2D(2,2,TextureFormat.RGBA32,false);tex.wrapMode=TextureWrapMode.Clamp;
        if(tex.LoadImage(System.IO.File.ReadAllBytes(path),true))return tex;
        Destroy(tex);return null;
    }
    float deadline,fadeStart;
    AudioSource decay;
    static AudioClip decayClip;
    bool decayStarted;
    const float SoundOverlap = .72f;
    internal static System.Collections.IEnumerator FadeInRain(AudioSource source){
        float volume=source.volume, start=Time.time;
        while(source && Time.time-start < SoundOverlap){
            source.volume=volume*Mathf.SmoothStep(0f,1f,(Time.time-start)/SoundOverlap);
            yield return null;
        }
        if(source)source.volume=volume;
    }
    void BlendMovieAudio(){
        if (!movie.isPlaying || !decayClip || movie.length<=0) return;
        double overlapStart=movie.length-SoundOverlap;
        if(movie.time<overlapStart)return;
        PlayDecay(movie.time-overlapStart);
        float t=Mathf.SmoothStep(0,1,(float)((movie.time-overlapStart)/SoundOverlap));
        movie.SetDirectAudioVolume(0,.85f*Mathf.Cos(t*Mathf.PI*.5f));
        decay.volume=.85f*Mathf.Sin(t*Mathf.PI*.5f);
    }
    System.Collections.IEnumerator LoadDecay(){
        string path=System.IO.Path.Combine(Application.streamingAssetsPath,"HayRain","portal-decay.wav");
        if(!System.IO.File.Exists(path))yield break;
        using(var request=UnityEngine.Networking.UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri,AudioType.WAV)){
            yield return request.SendWebRequest();
            if(request.result==UnityEngine.Networking.UnityWebRequest.Result.Success)
                decayClip=UnityEngine.Networking.DownloadHandlerAudioClip.GetContent(request);
        }
    }
    void PlayDecay(double clipTime){
        if(decayStarted || !decayClip)return;
        decayStarted=true;decay.clip=decayClip;
        decay.time=Mathf.Clamp((float)clipTime,0,Mathf.Max(0f,decayClip.length-.05f));decay.volume=0f;decay.Play();
        Debug.Log("[HayRainIntro] sound tail at "+clipTime.ToString("F3"));
    }
    long lastFrame=-1;
    bool started,finished,hadFrame;
    internal static bool Matching {get;private set;}
    Func<bool> readyForGameplay;
    string pendingFinish;
    RecoveryHayWaterfall stagedRain;
    static HayRainIntro dispatching;
    internal static RecoveryHayWaterfall TakePreparedRain(){
        if(!dispatching)return null;
        var result=dispatching.stagedRain;dispatching.stagedRain=null;
        return result;
    }
    internal void Begin(HaystackDirector owner,string payload,Func<bool> ready,Action next){
        readyForGameplay=ready;
        pile=owner;dispatch=next;
        stagedRain=RecoveryHayWaterfall.PrepareRain(owner,payload,transform);
        decay=gameObject.AddComponent<AudioSource>();decay.playOnAwake=false;decay.spatialBlend=0;decay.volume=.85f;
        if(!decayClip)StartCoroutine(LoadDecay());
        string path=System.IO.Path.Combine(Application.streamingAssetsPath,"HayRain","intro.mp4");
        if(!System.IO.File.Exists(path)){Finish("missing");return;}
        if(preparedMovie){
            movie=preparedMovie; screen=preparedScreen;
            preparedMovie=null; preparedScreen=null;
            movie.transform.SetParent(transform,false);
        } else {
            screen=new RenderTexture(1280,720,0,RenderTextureFormat.ARGB32);screen.Create();
        }
        var overlay=new GameObject("Hay Rain full screen",typeof(RectTransform),typeof(Canvas));
        overlay.transform.SetParent(transform,false);
        var canvas=overlay.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32760;
        var imageRoot=new GameObject("Film",typeof(RectTransform),typeof(UnityEngine.UI.RawImage));imageRoot.transform.SetParent(overlay.transform,false);
        image=imageRoot.GetComponent<UnityEngine.UI.RawImage>();image.texture=screen;image.raycastTarget=false;image.enabled=false;
        var rect=image.rectTransform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
        visibleIntro=this;PrepareStills();
        var carry=new GameObject("Outgoing straw",typeof(RectTransform),typeof(UnityEngine.UI.RawImage));carry.transform.SetParent(overlay.transform,false);
        foreground=carry.GetComponent<UnityEngine.UI.RawImage>();foreground.texture=stream;foreground.raycastTarget=false;foreground.enabled=false;
        foreground.rectTransform.anchorMin=Vector2.zero;foreground.rectTransform.anchorMax=Vector2.one;
        foreground.rectTransform.offsetMin=foreground.rectTransform.offsetMax=Vector2.zero;foreground.rectTransform.pivot=new Vector2(.5f,.72f);
        if(!movie){
            var holder=new GameObject("Hay Rain video decoder");holder.transform.SetParent(transform,false);
            movie=holder.AddComponent<UnityEngine.Video.VideoPlayer>();
            ConfigureMovie(movie,screen,path);
        }
        movie.prepareCompleted+=Ready;movie.loopPointReached+=Ended;movie.errorReceived+=Failed;
        deadline=Time.realtimeSinceStartup+5;if(movie.isPrepared)Ready(movie);else movie.Prepare();
    }
    void Ready(UnityEngine.Video.VideoPlayer video){
        if(finished)return;started=true;deadline=Time.realtimeSinceStartup+10;
        video.SetDirectAudioVolume(0,.85f);GameplayBackgroundMusic.PlayVideo(video);Debug.Log("[HayRainIntro] playing");
    }
    void Ended(UnityEngine.Video.VideoPlayer video){if(!finished && !decayStarted){PlayDecay(0);decay.volume=.85f;}Finish("ended");}
    void Failed(UnityEngine.Video.VideoPlayer video,string error){Finish(error);}
    void Finish(string reason){
        if(finished)return;
        if (!readyForGameplay()) { pendingFinish=reason; return; }
        pendingFinish=null; finished=true;fadeStart=Time.time;
        Debug.Log($"[HayRainIntro] handoff={reason} frame={lastFrame}");
        var next=dispatch;dispatch=null;Matching=hadFrame;
        double begin=Time.realtimeSinceStartupAsDouble;
        dispatching=this;
        try{next?.Invoke();}finally{dispatching=null;Matching=false;Debug.Log($"[HayRainIntro] scene setup ms={(Time.realtimeSinceStartupAsDouble-begin)*1000:F1}");}
    }
    void Update(){
        if(!pile || pile!=HaystackDirector.ActiveLocalDirector || pile.IsVictory){dispatch=null;Destroy(gameObject);return;}
        if(!finished && stagedRain && !stagedRain.PrepareStep())stagedRain.PrepareWeather();
        if(pendingFinish!=null){Finish(pendingFinish);return;}
        if(finished){if(Time.time-fadeStart>1.2f && !decay.isPlaying){ReleaseDecoder(true);Destroy(gameObject);}return;}
        if(started && movie && movie.isPlaying && movie.time>=5.8)
            RiftMouth.SprayBehindFilm(transform,pile);
        if(started && movie && movie.frame>=0 && lastFrame!=movie.frame){
            BlendMovieAudio();
            lastFrame=movie.frame;hadFrame=true;deadline=Time.realtimeSinceStartup+10;
        }
        if(Time.realtimeSinceStartup>=deadline)Finish("playback timeout");
    }
    void LateUpdate(){
        if(!image || !hadFrame)return;
        float t=Time.time-fadeStart;
        if(finished && tail)image.texture=tail;
        foreground.enabled=finished && stream && t<1.2f;
        if(foreground.enabled){
            float ease=Mathf.SmoothStep(0,1,t/1.2f);
            foreground.rectTransform.localScale=Vector3.one*Mathf.Lerp(1,1.08f,ease);
            foreground.color=new Color(1,1,1,1-ease);
        }
        image.enabled=true;float alpha=finished?1-Mathf.SmoothStep(0,1,(Time.time-fadeStart)/.4f):1;
        image.color=new Color(1,1,1,alpha);
        float ratio=Screen.width/(float)Mathf.Max(1,Screen.height)/(16f/9f);
        float w=Mathf.Min(1,ratio),h=Mathf.Min(1,1/ratio);
        image.uvRect=new Rect((1-w)*.5f,(1-h)*.5f,w,h);
    }    void OnDestroy(){
        RiftMouth.CancelFilmSpray(transform);
        if(visibleIntro==this)visibleIntro=null;
        ReleaseDecoder(false);
    }
    void ReleaseDecoder(bool recycle){
        if(movie){movie.prepareCompleted-=Ready;movie.loopPointReached-=Ended;movie.errorReceived-=Failed;GameplayBackgroundMusic.StopVideo(movie);
            if(recycle && decoderOwner && !preparedMovie){
                movie.transform.SetParent(decoderOwner,false);
                preparedMovie=movie;preparedScreen=screen;screen=null;
                movie.Prepare();
            }else movie.targetTexture=null;
            movie=null;
        }
        if(screen){screen.Release();Destroy(screen);screen=null;}
    }
}
