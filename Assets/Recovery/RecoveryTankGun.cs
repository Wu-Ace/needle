using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;

[DefaultExecutionOrder(15000)]
public sealed class RecoveryTankGun : MonoBehaviour {
    static AssetBundle bundle;
    internal static GameObject LoadBundle(){
        var path=Path.Combine(Application.streamingAssetsPath,"drive-tank");
        if(!bundle && File.Exists(path))bundle=AssetBundle.LoadFromFile(path);
        return bundle?bundle.LoadAsset<GameObject>("armor_tank_mbt_lod1"):null;
    }
    AudioClip report, impact; Transform turret,gun; Quaternion turretRest,gunRest; RecoveryViewerGiftActor ride;
        float next,yaw,pitch,barrel;
    internal float MuzzleReach => gun ? Vector3.Distance(transform.position,gun.position) + barrel : 0f;
    internal void Conceal(Transform occupant){GetComponent<RecoveryTankAppearance>()?.Conceal(occupant);}
    internal void Init(Transform model){
        report=Resources.Load<AudioClip>("audio/TankFire"); impact=Resources.Load<AudioClip>("audio/TankImpact"); ride=GetComponent<RecoveryViewerGiftActor>();
        foreach(var t in model.GetComponentsInChildren<Transform>()){
            if(t.name=="Turret")turret=t;
            if(t.name=="Gun")gun=t;
        }
        if(!turret || !gun){Debug.LogError("Missing tank articulation");return;}
                gameObject.AddComponent<RecoveryTankAppearance>().Apply(model,turret,gun,bundle?bundle.LoadAsset<Texture2D>("T_Chunky_Palette_BaseColor"):null);
        InitDust(model);
        turretRest=turret.localRotation;gunRest=gun.localRotation;
        var renderer=gun.GetComponentInChildren<Renderer>();
        barrel=renderer?Mathf.Max(renderer.bounds.size.x,renderer.bounds.size.z):2;
    }
    readonly ParticleSystem[] dust = new ParticleSystem[2];
    Vector3 previousTrackPosition;
    float dustSize;
    void InitDust(Transform model){
        var prefab = Resources.Load<GameObject>("vfx/gameplay/PlacementDust");
        if (!prefab) return;
        var source = prefab.GetComponentInChildren<ParticleSystemRenderer>();
        if (!source) return;
        var parts=model.GetComponentsInChildren<Transform>();
        for(int i=0;i<2;i++){
            var wheel=System.Array.Find(parts,t=>t.name==(i==0?"Wheel_W7L":"Wheel_W7R"));
            if(!wheel) continue;
            var node=new GameObject("Tank tread dust");
            node.transform.SetParent(transform,false);
            var mesh=wheel.GetComponentInChildren<Renderer>();
            var pos=wheel.position;
            if(mesh) pos.y=mesh.bounds.min.y;
            node.transform.position=pos;
            var ps=dust[i]=node.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main; main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startLifetime=new ParticleSystem.MinMaxCurve(.55f,1.15f);
            main.startSpeed=0; main.maxParticles=90;
            dustSize=Mathf.Clamp(.24f*ride.TankSizeFactor,.25f,2.5f);
            main.startSize=new ParticleSystem.MinMaxCurve(.6f*dustSize,1.3f*dustSize);
            main.startColor=new Color(.75f,.64f,.49f,.48f);
            var shape=ps.shape;shape.enabled=false;
            var emission=ps.emission;emission.rateOverTime=0;
            var fade=ps.colorOverLifetime;fade.enabled=true;
            var gradient=new Gradient(); gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.12f),new GradientAlphaKey(0,1)});fade.color=gradient;
            var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=source.sharedMaterial;
            ps.Play();
        }
        previousTrackPosition=transform.position;
    }
    float dustCarry;
    void TickDust(){
        var delta=Vector3.ProjectOnPlane(transform.position-previousTrackPosition,Vector3.up);
        previousTrackPosition=transform.position;
        float distance=delta.magnitude;
        if(distance<.001f || distance>Mathf.Max(2f,25f*Time.deltaTime))return;
        dustCarry+=distance/Mathf.Max(.12f,dustSize*.3f);
        int count=Mathf.Min(8,Mathf.FloorToInt(dustCarry));dustCarry-=Mathf.Floor(dustCarry);
        foreach(var ps in dust)if(ps)for(int i=0;i<count;i++){
            var puff=new ParticleSystem.EmitParams();
            puff.position=ps.transform.position-delta*Random.value+transform.right*Random.Range(-.25f,.25f)*dustSize;
            puff.velocity=Vector3.up*Random.Range(.6f,1.3f)*dustSize-delta.normalized*.55f;
            ps.Emit(puff,1);
        }
    }
    void LateUpdate(){
        TickDust();
        
        if(!gun || !turret || ride!=RecoveryViewerGiftActor.DrivenRover)return;
        yaw=Mathf.MoveTowardsAngle(yaw,ride.OrbitYaw,145*Time.deltaTime);
        pitch=Mathf.MoveTowards(pitch,Mathf.Clamp(ride.OrbitPitch,-30,12),85*Time.deltaTime);
        turret.rotation=Quaternion.AngleAxis(yaw,transform.up)*turret.parent.rotation*turretRest;
        var aim=transform.rotation*Quaternion.Euler(pitch,yaw,0);
        gun.rotation=Quaternion.AngleAxis(pitch,aim*Vector3.right)*gun.parent.rotation*gunRest;
        if(Mouse.current==null || !Mouse.current.leftButton.isPressed || Time.time<next)return;
        next=Time.time+.8f;
        var shell=GameObject.CreatePrimitive(PrimitiveType.Sphere);
        var col=shell.GetComponent<Collider>();col.enabled=false;Destroy(col);
        shell.transform.localScale=Vector3.one*.2f;
        shell.transform.position=gun.position+aim*Vector3.forward*barrel;
        TankShotFx.Fire(shell,aim*Vector3.forward,barrel);
        RecoveryGiftSound.TankSound(report,false,shell.transform.position); SahurImpactFeedback.TankShake(); shell.AddComponent<RecoveryTankShell>().Launch(aim*Vector3.forward*45f,ride.Group.Director,impact);
    }
}
internal sealed class RecoveryTankShell:MonoBehaviour {
    static GameObject flamePrefab; Vector3 speed;HaystackDirector farm;float life; AudioClip impact;
    void BurnCrater(Vector3 hit, Vector3 normal)
    {
        const float radius = 2.8f;
        var heap = farm.PhysicsHay;
        Vector3 Surface(Vector3 p)
        {
            if (heap != null && heap.TryCellAt(p,out _,out _))
                p.y = heap.SurfaceHeight(p);
            else if (Physics.Raycast(p + Vector3.up * radius, Vector3.down, out var ground, radius * 2f + 1f, ~0, QueryTriggerInteraction.Ignore))
                p.y = ground.point.y;
            return p + Vector3.up * .05f;
        }
        var center = Surface(hit);
        var patch = new GameObject("Tank crater scorch");
        patch.transform.SetParent(farm.transform,false);
        var scar = patch.AddComponent<RecoveryEngravingMark>();
        scar.Center = Vector3.Lerp(center,hit,.45f);
        scar.Radius = radius * 1.25f;
        scar.Scorched = true;
        Destroy(patch,90f);

        if (!flamePrefab) flamePrefab = Resources.Load<GameObject>("QuickEffects/vfx_Flames_01");
        if (!flamePrefab) return;
        var bed = new GameObject("Burning tank crater");
        bed.transform.SetParent(farm.transform,false);
        bed.transform.position = center;
        float phase = Mathf.Atan2(normal.z,normal.x);
        for (int i = 0; i < 12; i++)
        {
            float distance = radius * .92f * Mathf.Sqrt(i / 11f);
            float angle = phase + i * 2.399963f;
            var point = Surface(hit + new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*distance);
            var flame = Instantiate(flamePrefab,point,Quaternion.Euler(0,angle*Mathf.Rad2Deg,0),bed.transform);
            flame.transform.localScale *= Mathf.Lerp(1.65f,1.05f,distance/radius);
        }
        bed.AddComponent<RecoveryTankImpactFire>();
    }
    internal void Launch(Vector3 v,HaystackDirector f,AudioClip sound){impact=sound;speed=v;farm=f;life=4;}
    void Update(){
        life-=Time.deltaTime;
        if(!farm || !farm.IsServer || farm.IsVictory || farm.IsPileResetting || life<=0){Destroy(gameObject);return;}
        speed+=Physics.gravity*Time.deltaTime;var step=speed*Time.deltaTime;
        var hits=Physics.RaycastAll(transform.position,step.normalized,step.magnitude,~0,QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
        foreach(var h in hits){
            if(h.collider.GetComponentInParent<PhysicsPlayerController>())continue;
            var at=h.point;farm.RemoveHaySphereServer(at,2.8f,Unity.Netcode.NetworkManager.Singleton.LocalClientId);
            foreach(var c in Physics.OverlapSphere(at,2.8f)){
                var mob=(Unity.Netcode.NetworkBehaviour)c.GetComponentInParent<ScorpionAgent>() ?? c.GetComponentInParent<SnakeAgent>();
                if(mob && mob.IsSpawned)mob.NetworkObject.Despawn(true);
            }
            RecoveryGiftSound.TankSound(impact,true,at);
            ExplosionFlashPresentation.PlayAirstrikeAccent(at,25.2f);
            TankShotFx.Impact(at,h.normal,farm);
            BurnCrater(at, h.normal);
            Destroy(gameObject);return;
        }
        transform.position+=step;
    }
}


internal sealed class RecoveryTankImpactFire : MonoBehaviour
{
    System.Collections.IEnumerator Start()
    {
        var systems = GetComponentsInChildren<ParticleSystem>(true);
        var rates = new float[systems.Length];
        for (int i = 0; i < systems.Length; i++)
        {
            rates[i] = systems[i].emission.rateOverTimeMultiplier;
            var main = systems[i].main;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        }
        yield return new WaitForSeconds(3.5f);
        for (float elapsed = 0; elapsed < 1.5f; elapsed += Time.deltaTime)
        {
            float strength = 1f - Mathf.SmoothStep(0f, 1f, elapsed / 1.5f);
            for (int i = 0; i < systems.Length; i++)
            {
                var emission = systems[i].emission;
                emission.rateOverTimeMultiplier = rates[i] * strength;
            }
            yield return null;
        }
        foreach (var ps in systems)
            ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        foreach (var ps in systems)
            while (ps && ps.IsAlive(false)) yield return null;
        Destroy(gameObject);
    }
}

internal sealed class TankShotFx : MonoBehaviour
{
    static Material blurMaterial;
    static TankShotFx active;
    LineRenderer ring;
    Transform blur;
    MaterialPropertyBlock props;
    float age;
    internal static void Fire(GameObject shell,Vector3 dir,float barrel){
        var trail=shell.AddComponent<TrailRenderer>();
        trail.sharedMaterial=GiftCastArt.Ink;trail.time=.12f;trail.minVertexDistance=.12f;
        trail.startWidth=.19f;trail.endWidth=.01f;
        trail.startColor=new Color(1,.88f,.48f);trail.endColor=new Color(1,.45f,.12f,0);
        var muzzle=shell.transform.position;
        var particles=Burst("Tank muzzle flame",muzzle,14);
        float size=Mathf.Clamp(barrel*.22f,.65f,3f);
        for(int i=0;i<14;i++){
            float t=i/14f;
            var e=new ParticleSystem.EmitParams{position=muzzle+dir*size*t,velocity=(dir*(6+12*t)+Random.insideUnitSphere*3)*size,
                startSize=size*(1.1f-.75f*t),startLifetime=.055f+.09f*t,
                startColor=Color.Lerp(new Color(1,.95f,.6f),new Color(1,.33f,.04f),t)};
            particles.Emit(e,1);
        }
        Destroy(particles.gameObject,.22f);
    }
    static ParticleSystem Burst(string name,Vector3 at,int count){
        var node=new GameObject(name);node.transform.position=at;
        var ps=node.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=ps.main;main.maxParticles=count;main.loop=false;main.startSize3D=true;main.simulationSpace=ParticleSystemSimulationSpace.World;
        var em=ps.emission;em.enabled=false;var shape=ps.shape;shape.enabled=false;
        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=GiftCastArt.Ink;ps.Play();return ps;
    }
    internal static void Impact(Vector3 at,Vector3 normal,HaystackDirector farm){
        var hay=Burst("Tank impact straw",at,32);var main=hay.main;main.gravityModifier=1.4f;
        for(int i=0;i<32;i++){
            var outwards=Random.insideUnitCircle;
            var e=new ParticleSystem.EmitParams{position=at+new Vector3(outwards.x,0,outwards.y),velocity=new Vector3(outwards.x*7,Random.Range(3f,8f),outwards.y*7),
                startSize3D=new Vector3(.06f,Random.Range(.35f,.85f),.06f),rotation=Random.Range(0f,180f),startLifetime=Random.Range(.5f,1.1f),startColor=new Color(.94f,.72f,.28f)};
            hay.Emit(e,1);
        }
        Destroy(hay.gameObject,1.2f);
        if(active)Destroy(active.gameObject);
        var node=new GameObject("Tank ground ripple");node.transform.position=at;
        var fx=active=node.AddComponent<TankShotFx>();fx.farm=farm;
        fx.ring=node.AddComponent<LineRenderer>();fx.ring.loop=true;fx.ring.positionCount=33;fx.ring.sharedMaterial=GiftCastArt.Ink;
        if(LocalPauseSettingsService.Instance?.EffectiveSettings?.reducedMotion!=true){
            if(!blurMaterial){var shader=Resources.Load<Shader>("TankImpactRadialBlur");if(shader && shader.isSupported)blurMaterial=new Material(shader);}
            if(blurMaterial){var q=GameObject.CreatePrimitive(PrimitiveType.Quad);q.transform.SetParent(node.transform,false);q.transform.localScale=Vector3.one*10;
                var col=q.GetComponent<Collider>();col.enabled=false;Destroy(col);
                q.GetComponent<Renderer>().sharedMaterial=blurMaterial;fx.blur=q.transform;fx.props=new MaterialPropertyBlock();}
        }
        fx.Draw();
    }
    HaystackDirector farm;
    void Update(){age+=Time.deltaTime;if(age>=.38f){Destroy(gameObject);return;}Draw();}
    void Draw(){
        float t=age/.38f,r=Mathf.Lerp(.35f,7f,1-(1-t)*(1-t));
        ring.widthMultiplier=Mathf.Lerp(1.2f,.175f,t);
        ring.startColor=ring.endColor=new Color(.96f,.78f,.48f,.55f*(1-t));
        var heap=farm ? farm.PhysicsHay : null;
        for(int i=0;i<33;i++){float a=i*2*Mathf.PI/33;var p=transform.position+new Vector3(Mathf.Cos(a)*r,.08f,Mathf.Sin(a)*r);
            if(heap!=null && heap.TryCellAt(p,out _,out _))p.y=heap.SurfaceHeight(p)+.08f;
            else if(TerrainSandService.TryGetTerrainHeight(p,out float floor))p.y=floor+.08f;
            ring.SetPosition(i,p);}
        if(blur){if(age>=.12f){Destroy(blur.gameObject);blur=null;}else{props.SetFloat("_Strength",1-age/.12f);blur.GetComponent<Renderer>().SetPropertyBlock(props);}}
    }
}