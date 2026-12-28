using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using Unity.Netcode;
using System.Runtime.InteropServices;
using UnityEngine.Rendering;

// Presentation hooks only. Original constructors choose the core position and original
// Cleared/Filled callbacks supply the exact world positions of hay that actually moved.
public sealed class RecoveryHoleSphere : MonoBehaviour
{
    const int WhiteCapacity=12000;
    const int BlackCapacity=1800;
    const int BlackSpawnsPerFrame=96;
    static int blackHoleCount,blackFlights,blackSpawnFrame=-1,blackSpawnedThisFrame;
    int activeBlackFlights;
    bool registeredBlack;
    public const float MinimumCoreSpacing=4.2f;
    public Vector3 PreferredAnchor {get;private set;}
    const BindingFlags Fields=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;
    static AssetBundle whiteBundle;
    static Shader visibleWhiteShader,flyingStrawShader;
    static readonly Dictionary<object,RecoveryHoleSphere> effects=new Dictionary<object,RecoveryHoleSphere>();
    struct Flight {public Vector3 Surface,Hole,Arc;public float Start,Life,Length,Width;public Color Color;}
    [StructLayout(LayoutKind.Sequential)] struct Straw {public Vector4 rootLength,directionWidth,color;public uint cell,logical;public float height,ordinal;}
    Flight[] flights;
    Straw[] straws;
    readonly List<Vector3> surfaces=new List<Vector3>();
    object owner;
    Transform original,core;
    Material material,flyingMaterial;
    ComputeBuffer poseBuffer,remainingBuffer,occupancyBuffer,hiddenBuffer,scorchBuffer;
    MaterialPropertyBlock properties;
    HayDomeRenderer dome;
    public Material StrawMaterial=>RecoveryShaderMigration.ProceduralStrawMaterial;
    public Material FlyingMaterial=>flyingMaterial;
    public float MaximumExposedArc {get;private set;}
    public int Pulses {get;private set;}
    int previousPulse=-1;
    public int AppearanceSamples {get;private set;}
    int liveCount;
    int next,sequence;
    bool white;
    float closingAt=-1,closingSize,credit,clock;
    bool jobEnding;
    public bool White=>white;
    public bool AlwaysVisibleWhite=>white&&material&&material.shader.name=="Workspace/Always Visible White Hole"&&material.renderQueue==4000;
    public Transform OriginalCore=>original;
    public Transform VisibleCore=>core;
    public int SurfaceEvents {get;private set;}
    public int Emitted {get;private set;}
    public int LiveParticles=>liveCount;
    public Vector3 LastSurface {get;private set;}
    public static void Created(object __instance)
    {
        GameObject native=null;
        foreach(var field in __instance.GetType().GetFields(Fields))
        {
            if(field.FieldType==typeof(GameObject))native=field.GetValue(__instance) as GameObject;
            // Retire only this hole's old random straw spray; retain its light/audio/gameplay.
            if(field.FieldType.Name=="i")
            {
                var value=field.GetValue(__instance);if(value==null)continue;
                foreach(var member in value.GetType().GetFields(Fields))
                    if(member.GetValue(value) is ParticleSystem old)old.GetComponent<ParticleSystemRenderer>().enabled=false;
            }
        }
        if(!native)throw new InvalidOperationException("Original hole sphere was not found.");
        // Both colours use the original BLACK-hole anchor, including its aim/near-player fallback.
        // Black already has this position; move white's original host to the same authored anchor.
        if(__instance.GetType().Name=="m")
        {
            var args=new object[]{HaystackDirector.ActiveLocalDirector,Vector3.zero,Vector3.zero};
            __instance.GetType().DeclaringType.GetMethod("ResolveHayFocus",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,args);
            var focus=(Vector3)args[1];var inward=(Vector3)args[2];
            var local=NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<PhysicsPlayerController>();
            float distance=local.ViewCamera?Vector3.Distance(local.ViewCamera.transform.position,focus):4;
            native.transform.position=focus+inward*Mathf.Max(1.2f,4-distance);
        }
        var preferred=native.transform.position;
        native.transform.position=FindVacantAnchor(preferred);
        native.GetComponent<Renderer>().enabled=false;
        var go=new GameObject("Hole connected to actual hay");
        var effect=go.AddComponent<RecoveryHoleSphere>();
        effect.PreferredAnchor=preferred;effect.owner=__instance;effect.original=native.transform;effect.white=__instance.GetType().Name=="m";
        effects[__instance]=effect;effect.Build();
        Debug.Log("[HoleFlow] "+(effect.white?"white":"black")+" original="+native.name+" position="+native.transform.position);
    }
    static bool AnchorIsFree(Vector3 position)
    {
        foreach(var effect in effects.Values)
            if(effect && (effect.transform.position-position).sqrMagnitude<MinimumCoreSpacing*MinimumCoreSpacing)return false;
        return true;
    }
    static Vector3 FindVacantAnchor(Vector3 preferred)
    {
        if(AnchorIsFree(preferred))return preferred;
        var pile=HaystackDirector.ActiveLocalDirector;
        var center=pile?pile.DomeCenterWorld:preferred-Vector3.forward*8;
        var radial=Vector3.ProjectOnPlane(preferred-center,Vector3.up);
        float baseRadius=radial.magnitude;
        var direction=baseRadius>.001f?radial/baseRadius:Vector3.forward;
        // Prefer neighbouring positions along the same pile contour, alternating left/right.
        // A full contour expands outward; no fixed attempt cap can force an overlapping fallback.
        for(int ring=0;;ring++)
        {
            float radius=Mathf.Max(baseRadius,.01f)+ring*MinimumCoreSpacing;
            float minimumAngle=2*Mathf.Asin(Mathf.Min(1,MinimumCoreSpacing/(2*radius)));
            int slots=Mathf.Max(1,Mathf.FloorToInt(2*Mathf.PI/Mathf.Max(.001f,minimumAngle)));
            for(int ordinal=0;ordinal<slots;ordinal++)
            {
                int index=ordinal%2==1?(ordinal+1)/2:-(ordinal/2);
                var offset=Quaternion.AngleAxis(index*360f/slots,Vector3.up)*direction*radius;
                var candidate=new Vector3(center.x+offset.x,preferred.y,center.z+offset.z);
                if(AnchorIsFree(candidate))return candidate;
            }
        }
    }
    internal static Transform AnchorFor(object presentation) => presentation!=null && effects.TryGetValue(presentation,out var effect) && effect ? effect.VisibleCore : null;
    public static void Transferred(object owner,Vector3 point,int nth)
    {
        if(!effects.TryGetValue(owner,out var effect)||!effect)return;
        effect.LastSurface=point;effect.SurfaceEvents++;
        if(effect.surfaces.Count<128)effect.surfaces.Add(point);else effect.surfaces[effect.SurfaceEvents%128]=point;
        if(nth<=32)effect.Emit(point,30);
    }
    public static void Framed(object owner) { }
    public static void Lingering(object owner)
    {
        if(effects.TryGetValue(owner,out var effect)&&effect)effect.jobEnding=true;
    }
    void Build()
    {
        transform.position=original.position;
        int capacity=white?WhiteCapacity:BlackCapacity;
        flights=new Flight[capacity];
        straws=new Straw[capacity];
        if(!white){blackHoleCount++;registeredBlack=true;}
        var ball=GameObject.CreatePrimitive(PrimitiveType.Sphere);ball.name=white?"White hole core":"Black hole core";
        ball.GetComponent<Collider>().enabled=false;Destroy(ball.GetComponent<Collider>());
        core=ball.transform;core.SetParent(transform,false);
        var shader=Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Sprites/Default");
        if(!whiteBundle)whiteBundle=AssetBundle.LoadFromFile(System.IO.Path.Combine(RecoveryArt.RuntimeFolder,"hole-core"));
        if(white)
        {
            if(!visibleWhiteShader)
            {
                if(whiteBundle)visibleWhiteShader=whiteBundle.LoadAsset<Shader>("Assets/WhiteHoleVisible.shader");
            }
            if(!visibleWhiteShader)throw new InvalidOperationException("White hole visibility shader is missing.");
            shader=visibleWhiteShader;
        }
        material=new Material(shader);material.color=white?Color.white:Color.black;
        if(white)material.renderQueue=4000;
        if(material.HasProperty("_BaseColor"))material.SetColor("_BaseColor",material.color);
        ball.GetComponent<Renderer>().sharedMaterial=material;core.localScale=Vector3.zero;
        if(!flyingStrawShader&&whiteBundle)flyingStrawShader=whiteBundle.LoadAsset<Shader>("Assets/IndependentFlyingStraw.shader");
        if(!flyingStrawShader)throw new InvalidOperationException("Visible flying pile straw pass missing.");
        flyingMaterial=new Material(StrawMaterial){shader=flyingStrawShader,renderQueue=3990};
        dome=FindFirstObjectByType<HayDomeRenderer>();
        if(!dome||!StrawMaterial)throw new InvalidOperationException("Pile straw renderer is unavailable.");
        poseBuffer=new ComputeBuffer(capacity,64);remainingBuffer=new ComputeBuffer(1,4);remainingBuffer.SetData(new[]{1f});
        occupancyBuffer=new ComputeBuffer(1,4);occupancyBuffer.SetData(new uint[]{65535});
        hiddenBuffer=new ComputeBuffer((capacity+31)/32,4);hiddenBuffer.SetData(new uint[(capacity+31)/32]);
        scorchBuffer=new ComputeBuffer(1,4);scorchBuffer.SetData(new uint[]{0});
        properties=new MaterialPropertyBlock();properties.SetBuffer("_OriginalStraws",poseBuffer);
        properties.SetBuffer("_HayCellRemaining",remainingBuffer);properties.SetBuffer("_HayCellVerticalOccupancy",occupancyBuffer);
        properties.SetBuffer("_HayHiddenStrands",hiddenBuffer);properties.SetBuffer("_HayScorchedSlices",scorchBuffer);
        properties.SetFloat("_HayScorchEnabled",0);properties.SetFloat("_HaySettleEnabled",0);
        Debug.Log("[HoleFlow] exact pile shader="+StrawMaterial.shader.name+"; shared pose dimensions/colour; six-vertex pile blade geometry.");
    }
    void Emit(Vector3 surface,int count)
    {
        if(closingAt>=0)return;
        if(!white)
        {
            if(blackSpawnFrame!=Time.frameCount){blackSpawnFrame=Time.frameCount;blackSpawnedThisFrame=0;}
            int share=BlackCapacity/blackHoleCount;
            count=Mathf.Min(count,Mathf.Min(BlackSpawnsPerFrame-blackSpawnedThisFrame,
                Mathf.Min(share-activeBlackFlights,BlackCapacity-blackFlights)));
        }
        for(int i=0;i<count;i++)
        {
            float dist=Vector3.Distance(surface,transform.position);
            int logical=(next*7919)%Mathf.Max(1,dome.StrandCount);
            if(!dome.TryGetStrandGeometry(logical,out var geometry))continue;
            var pose=dome.PoseFromGeometry(in geometry);AppearanceSamples++;
            var hole=transform.position;
            var pile=HaystackDirector.ActiveLocalDirector;
            var outward=Vector3.ProjectOnPlane(hole-(pile?pile.DomeCenterWorld:surface),Vector3.up).normalized;
            var laneAngle=(next%12)*Mathf.PI/6;
            var lane=Vector3.Cross(Vector3.up,outward)*(Mathf.Cos(laneAngle)*5.5f)+Vector3.up*(1+Mathf.Sin(laneAngle)*2);
            var arc=(outward.sqrMagnitude<.01f?Vector3.forward:outward)*16.5f+Vector3.up*4.8f+lane*4f;
            flights[next]=new Flight{Surface=surface,Hole=transform.position,Start=clock+UnityEngine.Random.value*.08f,Life=Mathf.Clamp(dist/11,1.15f,2.1f),Arc=arc,Length=pose.Length,Width=pose.Width,Color=RecoveryGrass.StrandColor(dome,in geometry)};
            if(white)next=(next+1)%WhiteCapacity;
            else
            {
                activeBlackFlights++;
                next=activeBlackFlights;
                blackFlights++;
                blackSpawnedThisFrame++;
            }
            Emitted++;
        }
    }
    public static Vector3 FlightPoint(Vector3 surface,Vector3 hole,bool white,float t)
    {
        t=Mathf.Clamp01(t);
        // Both directions traverse the same exposed curve; endpoints remain the real transferred hay and native core.
        float u=white?t:1-Mathf.Pow(t,1.4f);
        var pile=HaystackDirector.ActiveLocalDirector;
        var outward=Vector3.ProjectOnPlane(hole-(pile?pile.DomeCenterWorld:surface),Vector3.up).normalized;
        if(outward.sqrMagnitude<.01f)outward=Vector3.forward;
        var a=hole+outward*5.5f+Vector3.up*1.6f;
        var b=surface+outward*5.5f+Vector3.up*2.2f;
        float v=1-u;
        return v*v*v*hole+3*v*v*u*a+3*v*u*u*b+u*u*u*surface;
    }
    // Cubic flight curve with its fixed lane offset folded into the control points.
    static Vector3 LanePoint(in Flight flight,float u)
    {
        return Vector3.LerpUnclamped(flight.Hole,flight.Surface,u*u*(3f-2f*u))
            +(flight.Arc+Vector3.up*(1.8f*u))*(u*(1f-u));
    }
    void LateUpdate()
    {
        float dt=Mathf.Min(Time.deltaTime,.08f);clock+=dt;float now=clock;
        if(original)transform.position=original.position;
        if(!original||!original.gameObject.activeInHierarchy)jobEnding=true;
        // A slow gameplay frame may complete a gift immediately. Preserve a readable
        // presentation clock and briefly replay only its real recorded transfer paths.
        if(jobEnding&&clock>=6&&closingAt<0){closingAt=now;closingSize=core.localScale.x;}
        if(closingAt<0&&surfaces.Count>0)
        {
            int pulse=Mathf.FloorToInt(clock/.9f);
            if(pulse!=previousPulse){previousPulse=pulse;Pulses++;}
            // Short dense packets separated by clear gaps reveal travel direction.
            float front=Mathf.Repeat(clock,.9f);
            credit=front<.20f?Mathf.Min(credit+dt*(white?18000:2400),white?1500:BlackSpawnsPerFrame):0;
            int count=(int)credit;credit-=count;
            for(int i=0;i<count;i++)Emit(surfaces[(sequence++)%surfaces.Count],1);
        }
        if(closingAt>=0)
        {
            float scale=closingSize*Mathf.SmoothStep(0,1,1-Mathf.Clamp01((now-closingAt)/1.2f));
            core.localScale=Vector3.one*scale;
            if(now-closingAt>2){Destroy(gameObject);return;}
        }
        else core.localScale=Vector3.one*(3*Mathf.SmoothStep(0,1,Mathf.Clamp01(clock/.45f)));
        int live=0;var bounds=new Bounds(transform.position,Vector3.one*4);
        float coreRadius=core.localScale.x*.47f;
        float coreRadiusSquared=coreRadius*coreRadius;
        int occupied=white?Mathf.Min(Emitted,WhiteCapacity):activeBlackFlights;
        for(int i=0;i<occupied;i++)
        {
            var flight=flights[i];float age=now-flight.Start;
            if(!white&&age>=flight.Life)
            {
                flights[i--]=flights[--occupied];
                next=--activeBlackFlights;
                blackFlights--;
                continue;
            }
            if(flight.Life<=0||age<0||age>=flight.Life)continue;
            float t=age/flight.Life;
            float previousTime=Mathf.Max(0,t-.025f);
            float u=white?t:1-Mathf.Pow(t,1.4f);
            float previousU=white?previousTime:1-Mathf.Pow(previousTime,1.4f);
            var p=LanePoint(in flight,u);
            var previous=LanePoint(in flight,previousU);
            MaximumExposedArc=Mathf.Max(MaximumExposedArc,Vector3.Distance(p,Vector3.Lerp(flight.Hole,flight.Surface,u)));
            if((p-flight.Hole).sqrMagnitude<coreRadiusSquared)continue;
            var direction=(p-previous).normalized;if(direction.sqrMagnitude<.001f)direction=Vector3.up;
            float fade=Mathf.Min(Mathf.Clamp01(t*14),Mathf.Clamp01((1-t)*14));
            straws[live]=new Straw{rootLength=new Vector4(p.x,p.y,p.z,flight.Length*fade),directionWidth=new Vector4(direction.x,direction.y,direction.z,flight.Width*fade),color=flight.Color,cell=0,logical=(uint)live,height=0,ordinal=0};
            bounds.Encapsulate(p);live++;
        }
        liveCount=live;
        if(live>0)
        {
            poseBuffer.SetData(straws,0,0,live);
            var draw=new RenderParams(flyingMaterial){worldBounds=bounds,matProps=properties,layer=gameObject.layer,shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false};
            Graphics.RenderPrimitives(draw,MeshTopology.Triangles,6,live);
        }
    }
    void OnDestroy()
    {
        if(registeredBlack){blackHoleCount--;blackFlights-=activeBlackFlights;}
        if(owner!=null)effects.Remove(owner);
        if(original){var renderer=original.GetComponent<Renderer>();if(renderer)renderer.enabled=true;}
        if(material)Destroy(material);if(flyingMaterial)Destroy(flyingMaterial);poseBuffer?.Release();remainingBuffer?.Release();occupancyBuffer?.Release();hiddenBuffer?.Release();scorchBuffer?.Release();
    }
}
