using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Weather presentation: distant rain spans authored terrain, near rain follows the view
// using world-anchored wrapping, keeping density steady wherever the player travels.
public sealed class RecoveryWorldHayRain : MonoBehaviour
{
    const int NearCapacity=3400, FarCapacity=800;
    struct Drop {public Vector3 Seed, Landing;public bool HasLanding;public int LandingCycle;public float Life,Phase,Size,Tilt;public Color Color;}
    const float NearSpan = 48f;
    const int NearStride = 3, FarStride = 4;
    const int NearVisuals = (NearCapacity + NearStride - 1) / NearStride, FarVisuals = (FarCapacity + FarStride - 1) / FarStride;
    readonly List<Drop> visible = new List<Drop>(NearVisuals + FarVisuals);
    readonly ParticleSystem.Particle[] nearParticles = new ParticleSystem.Particle[NearVisuals];
    readonly ParticleSystem.Particle[] farParticles = new ParticleSystem.Particle[FarVisuals];
    struct Landing { public Vector3 Point,Normal; public float Tilt; public Color Color; }
    List<Landing>[] arrivals;
    int nextBucket, seeded;
    readonly System.Random random = new System.Random(719);
    Terrain[] terrains;
    Bounds[] terrainBounds;
    ParticleSystem system, farSystem;
    float started,duration;
    float RainEnd => duration-1.55f;
    Vector3 fallback;
    RecoverySettledHayRain bed;
    Vector3 portal, playerStart;float radius;
    float nextRefresh;
    public Transform ViewAnchorOverride {get;set;}
    public Vector3 NearCenter {get;private set;}
    public Bounds WorldBounds {get;private set;}
    public int NearCount {get;private set;}
    public int FarCount {get;private set;}
    public void Initialize(Mesh straw,Material material,float seconds,Vector3 focus,RecoverySettledHayRain settled)
    {
        var pile=NeedleInAHaystack.Gameplay.HaystackDirector.ActiveLocalDirector;
        radius=pile?Mathf.Clamp(pile.DomeRadius,7,18):12;
        portal=transform.position;var mole=FindFirstObjectByType<NativeMolePlayer>();playerStart=mole?mole.transform.position:focus;
        fallback=focus;duration=seconds;bed=settled;terrains=Terrain.activeTerrains;
        var bounds=new Bounds(focus,new Vector3(400,80,400));bool found=false;
        terrainBounds = new Bounds[terrains.Length];
        for (int tile = 0; tile < terrains.Length; tile++)
        {
            var terrain = terrains[tile];
            var size = terrain.terrainData.size;
            var b = terrainBounds[tile] = new Bounds(terrain.transform.position + size * .5f, size);
            if(!found){bounds=b;found=true;}else bounds.Encapsulate(b);
        }
        WorldBounds=bounds;
        system = CreateParticles(gameObject, straw, material, NearVisuals);
        var distant = new GameObject("Distant straw clusters");
        distant.transform.SetParent(transform, false);
        farSystem = CreateParticles(distant, straw, material, FarVisuals);
        arrivals = new List<Landing>[Mathf.Max(1,Mathf.FloorToInt(RainEnd * 30f))];
    }
    internal void StartRain()
    {
        system.Play();system.Pause();
        farSystem.Play();farSystem.Pause();
        started = Time.unscaledTime;
        Refresh();
    }
    static ParticleSystem CreateParticles(GameObject owner, Mesh mesh, Material material, int capacity)
    {
        var ps = owner.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = capacity;
        main.startRotation3D = true;
        var emission = ps.emission;
        emission.enabled = false;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = mesh;
        renderer.sharedMaterial = material;
        renderer.enableGPUInstancing = true;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.alignment = ParticleSystemRenderSpace.World;
        main.playOnAwake=false;
        return ps;
    }
    internal static Mesh MakeCluster()
    {
        // Three separated double-sided blades share one trajectory at a distance.
        var vertices = new Vector3[12];
        var indices = new int[36];
        int[] quad = {0,1,2,0,2,3,2,1,0,3,2,0};
        for (int k = 0; k < 3; k++)
        {
            var center = new Vector3((k-1)*.20f, k==1 ? .14f : -.04f, k*.06f);
            var half = new Vector3((k-1)*.04f,.14f,.03f);
            var width = new Vector3(.013f,0,.005f);
            vertices[k*4]=center-half-width; vertices[k*4+1]=center-half+width;
            vertices[k*4+2]=center+half+width; vertices[k*4+3]=center+half-width;
            for(int j=0;j<quad.Length;j++) indices[k*12+j]=k*4+quad[j];
        }
        var mesh=new Mesh { name="Distant three-straw cluster", vertices=vertices, triangles=indices };
        mesh.RecalculateNormals();
        return mesh;
    }
    internal void PrepareDrops()
    {
        int end = Mathf.Min(seeded + 256, NearCapacity + FarCapacity);
        double deadline=Time.realtimeSinceStartupAsDouble+.00065;
        for (; seeded < end; seeded++)
        {
            int i = seeded;
            bool near=i<NearCapacity;
            float x=(float)random.NextDouble(),z=(float)random.NextDouble();
            float angle=x*2*Mathf.PI;
            var seed=fallback+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius*Mathf.Sqrt(z)*(near?1f:1.65f);
            // The main waterfall stays over the pile. Wind carries the outer showers across the farm.
            if(i%4==0 && terrainBounds.Length>0){
                var tile=terrainBounds[(i/4)%terrainBounds.Length];
                seed=new Vector3(Mathf.Lerp(tile.min.x,tile.max.x,x),0,Mathf.Lerp(tile.min.z,tile.max.z,z));
            }else if(i%4==1){
                seed=playerStart+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*28f*Mathf.Sqrt(z);
            }else if(i%4==2){
                seed=fallback+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*Mathf.Max(95f,radius*5)*Mathf.Sqrt(z);
            }
            bool draw = near ? i % NearStride == 0 : (i - NearCapacity) % FarStride == 0;
            if (!near && draw) TrySampleTerrain(ref seed, terrains, terrainBounds);
            float life=3.5f+(float)random.NextDouble();
            var drop=new Drop {Seed=seed,Life=life,Phase=-.28f-(float)random.NextDouble()*life,Size=(near?2.3f:4f)+(float)random.NextDouble()*(near?1.2f:2),Tilt=(float)random.NextDouble()*360,Color=Color.Lerp(new Color(.69f,.44f,.10f),new Color(1,.83f,.33f),(float)random.NextDouble())};
            if (bed)
            {
                var landing = seed;
                if (!near) landing.x += Mathf.Sin(4f + drop.Tilt) * 2f;
                drop.LandingCycle = Mathf.FloorToInt((i % 97) / 97f * Mathf.Ceil((duration + drop.Phase) / life));
                if (TrySampleTerrain(ref landing, terrains, terrainBounds,out int tile) && !NeedleInAHaystack.Gameplay.DuckLake.ContainsFootContact(landing))
                {
                    drop.HasLanding = true;
                    drop.Landing = landing;
                    // Wind-blown strands settle throughout the visible shower, before the portal pauses.
                    float when = Mathf.Lerp(.05f,RainEnd-.1f,(i+.5f)/(NearCapacity+FarCapacity));
                    int bucket = Mathf.Clamp(Mathf.CeilToInt(when * 30f), nextBucket, arrivals.Length-1);
                    (arrivals[bucket] ??= new List<Landing>()).Add(new Landing {Point=landing, Normal=terrains[tile].terrainData.GetInterpolatedNormal((landing.x-terrainBounds[tile].min.x)/terrainBounds[tile].size.x,(landing.z-terrainBounds[tile].min.z)/terrainBounds[tile].size.z), Tilt=drop.Tilt, Color=drop.Color});
                }
            }
            if (draw) visible.Add(drop);
            if((seeded & 7)==7 && Time.realtimeSinceStartupAsDouble>=deadline){seeded++;break;}
        }
    }
    internal bool FinishedLanding => nextBucket == arrivals.Length;
    static bool TrySampleTerrain(ref Vector3 point, Terrain[] terrains, Bounds[] bounds) => TrySampleTerrain(ref point,terrains,bounds,out _);
    static bool TrySampleTerrain(ref Vector3 point, Terrain[] terrains, Bounds[] bounds,out int tile)
    {
        for (int i = 0; i < terrains.Length; i++)
        {
            var min = bounds[i].min;
            var max = bounds[i].max;
            if (point.x < min.x || point.x > max.x || point.z < min.z || point.z > max.z) continue;
            tile=i;point.y = terrains[i].SampleHeight(point) + min.y;
            return true;
        }
        tile=-1;return false;
    }

    readonly HayVisualBudget.Flights visualFlights = new();
    void LateUpdate()
    {
        if (seeded < NearCapacity + FarCapacity && Time.unscaledTime-started<RainEnd) PrepareDrops();
        if (Time.unscaledTime >= nextRefresh) Refresh();
    }
    public void Refresh()
    {
        if(!system)return;
        nextRefresh = RecoveryHayWaterfall.NextRainRefresh(nextRefresh);
        var camera = ViewAnchorOverride ? null : Camera.main;
        var view = ViewAnchorOverride ? ViewAnchorOverride : camera ? camera.transform : null;
        NearCenter=view?view.position:fallback;
        float elapsed=Time.unscaledTime-started;
        if(elapsed>=RainEnd) nextBucket=arrivals.Length;
        int lastAvailable = arrivals.Length-1;
        int due = Mathf.Min(lastAvailable, Mathf.FloorToInt(elapsed*30f));
        while(nextBucket <= due)
        {
            var entries=arrivals[nextBucket];
            if(entries != null && bed)
                foreach(var landing in entries) bed.Land(landing.Point,landing.Tilt,landing.Color,landing.Normal);
            arrivals[nextBucket++] = null;
        }
        visualFlights.Begin(this);
        NearCount=FarCount=0;
        var mouth=portal+(RiftMouth.Current?RiftMouth.Current.Lift:Vector3.zero);
        float visibleFraction=Mathf.Lerp(2,100,Mathf.Pow(Mathf.Clamp01(elapsed/(duration*.78f)),1.65f));
        int count=elapsed>=duration-1.55f?0:visible.Count;
        for(int i=0;i<count;i++)
        {
            if(i%100>visibleFraction)continue; var d=visible[i];float age=elapsed+d.Phase;if(age<0)continue;float cycle=Mathf.Floor(age/d.Life);
            int landingCycle = d.LandingCycle;
            if (cycle * d.Life - d.Phase >= duration) continue;
            if (!visualFlights.Show(i, (int)cycle)) continue;
            float t=(age-cycle*d.Life)/d.Life;bool near=i<NearVisuals;
            var landing=d.HasLanding?d.Landing:d.Seed;
            var offset=Vector3.ProjectOnPlane(d.Seed-fallback,Vector3.up);
            var from=offset.sqrMagnitude>radius*radius*2.8f?landing+Vector3.up*(12+d.Size)+Vector3.left*4:mouth+offset*.72f;
            Vector3 position=Vector3.Lerp(from,landing,t*t);
            position.x+=Mathf.Sin(d.Tilt+t*5)*t*(1-t)*1.4f;
            if(near)NearCount++;else FarCount++;
            var buffer=near ? nearParticles : farParticles;
            ref var p=ref buffer[(near ? NearCount : FarCount)-1];p.randomSeed=(uint)i+1;p.position=position;
            p.startSize=d.Size*.58f*Mathf.Min(1,(1-t)*12);p.rotation3D=new Vector3(d.Tilt+t*200,d.Tilt-t*180,t*240);
            p.startColor=d.Color;p.startLifetime=d.Life;p.remainingLifetime=d.Life*(1-t);
        }
        visualFlights.End();
        system.SetParticles(nearParticles,NearCount);
        farSystem.SetParticles(farParticles,FarCount);
    }
}
