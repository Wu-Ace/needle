using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;

namespace NeedleInAHaystack.Gameplay {
public sealed partial class HaystackDirector {
    internal double slingCharge;
    internal bool slingUsed;
    double lastSlingWork=double.NegativeInfinity;
    internal void RecordSlingWork(int removed){
        if(!RecoverySling.FeatureEnabled)return;
        if(removed<=0 || !ClearingFarm || RecoverySling.Active || IsVictory || IsPileResetting || slingCharge>=1)return;
        AdvanceSlingClock(Time.timeAsDouble,Time.deltaTime);
    }
    void AdvanceSlingClock(double now,float dt){
        double gap=now-lastSlingWork;
        lastSlingWork=now;
        double seconds=gap>=0 && gap<=1.5 ? gap : System.Math.Min(dt,.05f);
        slingCharge=System.Math.Min(1d,slingCharge+seconds/300d);
        if(slingCharge>1d-1e-10d)slingCharge=1d;
        if(seconds>0)MarkRunDirty();
    }
#if UNITY_EDITOR || NEEDLE_GIFT_PANEL
    internal bool PreviewSling(){
        if(!RecoverySling.FeatureEnabled)return false;
        if(!ClearingFarm || IsVictory || IsPileResetting || RecoverySling.Active || HasQueuedOrActivePrize || ShowingFarmNeedleReveal)return false;
        slingCharge=1;return true;
    }
#endif
    internal void StartSlingChargeCycle(){SyncClearedHay();slingCharge=0;lastSlingWork=double.NegativeInfinity;slingUsed=true;MarkRunDirty();}
    internal HayHeightfield SlingField => PhysicsHay;
    internal int SlingSweep(PhysicsPlayerController player,Vector3 a,Vector3 b,float radius){
        if(!ClearingFarm || IsVictory || IsPileResetting || PhysicsHay==null)return 0;
        int budget=int.MaxValue/64; int n;
        var field=PhysicsHay;
        field.exposedCuts.Clear();field.cuttingRoof=true;
        try { n=BlastPhysicsHayServer(a,b,radius,budget,false); }
        finally { field.cuttingRoof=false; }
        physicsHayRenderer?.ShowExposedCuts(field);
        if(n>0){
            TryList(buriedChests,false); TryList(farmNeedleChests,true);
        }
        return n;
        void TryList(List<BuriedLikeChest> list,bool objective){
            foreach(var c in list){
                if(!c.model||c.opening||c.descending)continue;
                var p=c.model.position;var d=b-a;var t=Mathf.Clamp01(Vector3.Dot(p-a,d)/Mathf.Max(.001f,d.sqrMagnitude));
                if((p-a-d*t).sqrMagnitude>(radius+1)*(radius+1))continue;
                if(!c.uncovered&&(objective||c.timedDig||FarmChestHasCover(p,c.tiltedCorner?1.08f:.91f)))continue;
                RecoverySling.Chest();c.opening=true;StartCoroutine(OpenBuriedChest(player,c));
            }
        }
    }
}
}

[DefaultExecutionOrder(26000)]
internal sealed class RecoverySling:MonoBehaviour {
    internal static readonly bool FeatureEnabled = false;
    static RecoverySling live;
    internal static bool Active=>live && live.running;
    internal static void Chest(){if(Active)live.chests++;}
    int chests,startNeedles,grade;
    bool record;
    float gradeTime, shownRank;
    Vector3 bonkPoint;
    int previousBest;
    bool crossed;
    float readyAt,insideDistance;
    static string BestKey {
        get {
#if UNITY_EDITOR
            if(UnityEditor.SessionState.GetBool("SlingCheckRunning",false))return "SlingTestBestHay";
#endif
            return "SlingChallengeBestHay";
        }
    }
    static int best=>PlayerPrefs.GetInt(BestKey,0);
    internal static bool Controls(PhysicsPlayerController p)=>live && live.owner==p && live.running;
    internal static bool TickOwner(PhysicsPlayerController p){
        if(!FeatureEnabled)return false;
        if(!p.IsOwner||!p.IsSpawned)return false;
        if(Controls(p))return true;
        if(!p.AcceptGameplayInput)return false;
        var f=HaystackDirector.ActiveLocalDirector;
        if(ProductionCanvasHud.CoveringFarm||!f||!f.ClearingFarm||f.slingCharge<1 || f.HasQueuedOrActivePrize || f.ShowingFarmNeedleReveal || f.IsVictory || f.IsPileResetting ||!p.Body||!p.ViewCamera)return false;
        live=p.gameObject.AddComponent<RecoverySling>();live.Begin(p,f);startCue(live);return true;
    }
    PhysicsPlayerController owner; HaystackDirector farm; Camera cam; GameObject scenery;
    Transform left,right,pouch; LineRenderer band;
    Vector3 home,pos,origin,center,vel,camPos; Quaternion homeRot,camRot;
    bool kin,running,charging; int phase,bounces,count,entry; float radius,yaw,pitch=9,power,age;

        NativeMolePlayer actor; int visualHit,treeCount,groundCount;float poseTime=1,poseSide;bool inHay;
    Transform shaking;Quaternion treeRest;float treeTime;
    void Impact(int k){visualHit=k;poseTime=0;poseSide=(treeCount+groundCount)%2==0?1:-1;}
    void ShakePine(Vector3 point){
        if(shaking)shaking.rotation=treeRest;shaking=null;float min=float.PositiveInfinity;
        foreach(Transform t in scenery.transform){if(t.name!="Boundary pine")continue;var d=Vector3.ProjectOnPlane(t.position-point,Vector3.up).sqrMagnitude;if(d<min){min=d;shaking=t;}}
        if(shaking){treeRest=shaking.rotation;treeTime=0;}
    }
    Vector2 drag,pointerOffset;float spin; ParticleSystem spray; Material mat;
    ParticleSystem straw;
    ParticleSystem dust, wind;
    ParticleSystem MakeSlingParticles(string name,string textureName){
        var go=new GameObject(name);
        go.transform.SetParent(scenery.transform);
        var particles=go.AddComponent<ParticleSystem>();
        particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=particles.main;
        main.simulationSpace=ParticleSystemSimulationSpace.World;
        main.maxParticles=96;
        main.emitterVelocityMode=ParticleSystemEmitterVelocityMode.Transform;
        var emission=particles.emission;
        emission.enabled=false;
        var shape=particles.shape;
        shape.enabled=false;
        var color=particles.colorOverLifetime;
        color.enabled=true;
        var fade=new Gradient();
        fade.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
            new[]{new GradientAlphaKey(.8f,0),new GradientAlphaKey(.55f,.3f),new GradientAlphaKey(0,1)});
        color.color=fade;
        var size=particles.sizeOverLifetime;
        size.enabled=true;
        size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.45f,1,1));
        var material=new Material(mat);
        material.mainTexture=Resources.Load<Texture2D>("SlingVfx/"+textureName);
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial=material;
        particles.Play();
        return particles;
    }
    void EmitPuff(ParticleSystem system,Vector3 point,Vector3 velocity,float size,float lifetime,Color tint){
        system.Emit(new ParticleSystem.EmitParams{
            position=point,velocity=velocity,startSize=size,startLifetime=lifetime,startColor=tint
        },1);
    }
    void LaunchWind(){
        var side=Quaternion.Euler(0,yaw,0)*Vector3.right;
        for(int i=-2;i<=2;i++)
            EmitPuff(wind,pos-Dir*.6f,side*i*2-Dir*4,.8f+.18f*Mathf.Abs(i),.24f,new Color(.94f,.96f,1,.72f));
    }
    TrailRenderer flightTrail;
    float launchHeading;
    void Burst(Vector3 normal,Vector3 outgoing,float speed){
        float strength=Mathf.Clamp(speed*.35f,3,16);
        for(int i=0;i<6;i++){
            float angle=i*2.39996f;
            var spread=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            var point=pos-normal*.45f+spread*.3f;
            EmitPuff(dust,point,(spread+normal*.24f)*strength*.4f,
                .8f+strength*.11f,.42f,new Color(.88f,.73f,.53f,.62f));
        }
        for(int i=0;i<16;i++){
            float angle=i*2.39996f;
            var radial=new Vector3(Mathf.Cos(angle),.35f+(i%5)*.22f,Mathf.Sin(angle));
            spray.Emit(new ParticleSystem.EmitParams{
                position=pos+radial*.4f,
                velocity=(radial+normal*.7f)*strength+outgoing.normalized*(i<9?strength:0),
                startSize3D=Vector3.one*(i<9?.52f:.30f),
                startColor=normal.y>.5f?new Color(1,.75f,.35f):new Color(1,.95f,.62f),
                startLifetime=.25f+(i%6)*.045f
            },1);
        }
    }
    readonly ParticleSystem.Particle[] blades=new ParticleSystem.Particle[1152];
    readonly float[] top=new float[1152];
    readonly Vector2[] sites=new Vector2[96];
    readonly float[] strawTime=new float[96];
    int bladeCount,siteCount;
    void HoldStraw(Vector3 p,float h){
        if(siteCount>=sites.Length)return;
        var xy=new Vector2(p.x,p.z);
        for(int i=0;i<siteCount;i++)if((sites[i]-xy).sqrMagnitude<1.5f)return;
        strawTime[siteCount]=age;sites[siteCount++]=xy;
        for(int j=0;j<12;j++){
            int k=bladeCount++;float ang=(j*2.4f+k*.063f),r=.69f*Mathf.Sqrt(j);
            var v=new Vector3(p.x+Mathf.Cos(ang)*r,h+.08f,p.z+Mathf.Sin(ang)*r);
            top[k]=v.y;
            blades[k]=new ParticleSystem.Particle{position=v,startLifetime=1000,remainingLifetime=1000,startSize3D=new Vector3(.14f,.53f,.14f),rotation=ang*57f,startColor=new Color(.86f,.7f+.08f*Mathf.Sin(ang),.33f)};
        }
        straw.SetParticles(blades,bladeCount);
    }
    void Collapse(){
        for(int i=0;i<siteCount;i++){
            var site=sites[i];float h=farm.ClearingSurface(new Vector3(site.x,center.y,site.y));
            float t=phase==2?1:Mathf.Clamp01((age-strawTime[i]-.24f)/.55f);
            for(int j=i*12;j<i*12+12;j++){var v=blades[j].position;v.y=Mathf.Lerp(top[j],Mathf.Min(top[j],h)-2f,t*t);blades[j].position=v;blades[j].remainingLifetime=t>=1?0:1000;}
        }
        straw.SetParticles(blades,bladeCount);
    }
    Vector3 Dir=>Quaternion.Euler(-pitch,yaw,0)*Vector3.forward;
    Vector3 eyeWorld,lookWorld,eyeSpeed,lookSpeed;Quaternion shotRot;float angularSpeed;bool rolling;

    AudioSource slingAudio;
    AudioClip launchSound,haySound,landSound;
    float launchSide,launchHeight,exitDistance,travelled;
    bool dropping;
    float dropAge;
    Vector3 exitView; HayHeightfield roofField;
    Renderer[] nearbyProps;
    readonly List<Renderer> hiddenProps=new List<Renderer>();
    void RestoreProps(){
        foreach(var r in hiddenProps)if(r)r.forceRenderingOff=false;
        hiddenProps.Clear();
    }
    readonly List<Renderer> aimProps=new List<Renderer>();
    bool aimCacheReady;
    void ClearAimView(){
        RestoreProps();
        if(!aimCacheReady){
            aimProps.Clear();
            var box=farm.GetComponent<RecoveryBlindbox>();
            var building=box?box.Exhibit:null;
            foreach(var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)){
                if(r.bounds.SqrDistance(origin)>45*45 || r.bounds.size.sqrMagnitude>2500 ||
                   r.transform.IsChildOf(owner.transform) || (slingFrame && r.transform.IsChildOf(slingFrame)) ||
                   (building && r.transform.IsChildOf(building)))continue;
                var t=r.transform;
                while(t){
                    var name=t.name.ToLowerInvariant();
                    if(name.Contains("pine") || name.Contains(" fir") || name.StartsWith("fir") || name.Contains("tree") ||
                       name.Contains("woodland") || name.Contains("spruce") || name.Contains("forest")){
                        aimProps.Add(r);break;
                    }
                    t=t.parent;
                }
            }
            aimCacheReady=true;
        }
        foreach(var r in aimProps){
            if(!r || !r.enabled || r.forceRenderingOff)continue;
            if(!Blocks(r.bounds,lookWorld,2.4f) && !Blocks(r.bounds,pos,1.1f))continue;
            r.forceRenderingOff=true;
            hiddenProps.Add(r);
        }
    }
    internal static bool CoversAim(Camera camera,Bounds bounds){
        return live && live.running && live.phase==0 && (!camera || camera.cameraType==CameraType.Game) &&
            (live.Blocks(bounds,live.lookWorld,2.4f) || live.Blocks(bounds,live.pos,1.1f));
    }
    bool Blocks(Bounds bounds,Vector3 end,float margin){
            bounds.Expand(margin*2);
            var delta=end-eyeWorld;
            return bounds.Contains(eyeWorld) || (bounds.IntersectRay(new Ray(eyeWorld,delta.normalized),out float distance) && distance<delta.magnitude);
    }
    void ClearCameraPath(){
        RestoreProps();
        if(nearbyProps==null)return;
        var ray=new Ray(eyeWorld,(pos-eyeWorld).normalized);
        foreach(var r in nearbyProps){
            if(!r || (exhibit && r.transform.IsChildOf(exhibit)) || !r.enabled || r.forceRenderingOff || r.transform.IsChildOf(owner.transform) ||
               r.transform.IsChildOf(scenery.transform))continue;
            var bounds=r.bounds;
            if(bounds.size.sqrMagnitude>900 || !bounds.IntersectRay(ray,out float distance) ||
               distance>Vector3.Distance(eyeWorld,pos)+1.2f)continue;
            r.forceRenderingOff=true;
            hiddenProps.Add(r);
        }
    }
    Vector3 shotDirection,firstDir,departure,impactNormal,routeStart;
    Transform exhibit;
    float bend,impactAge,recoil,hayPace=1f;
    float RetreatDuration=>recoil>.001f ? .065f+recoil*.026f : 0f;
    float RetreatOffset=>RetreatDuration>0 ? recoil*(1-Mathf.SmoothStep(0,1,impactAge/RetreatDuration)) : 0f;
    Vector3 ChaseRoute(float distance){
        // Round only the camera corner, staying inside the cleared corridor.
        const float span=1.35f;
        float u=Mathf.Clamp01((distance-bend+span)/(2*span));
        if(u<=0 || u>=1)return Route(distance);
        return Route(bend)-firstDir*(span*(1-u)*(1-u))+departure*(span*u*u);
    }
    bool turned;
    const float ReviewLead=.55f, ReviewFall=1.65f, ReviewHold=.85f;
    Vector3 Route(float t)=>routeStart+firstDir*Mathf.Min(t,bend)+departure*Mathf.Max(0,t-bend);
    void PlanExhibit(){
        firstDir=departure=shotDirection;routeStart=pos;turned=false;impactAge=10;hayPace=1f;
        recoil=0;bend=exitDistance+100;
        var box=farm.GetComponent<RecoveryBlindbox>();
        exhibit=box?box.Exhibit:null;
        if(!box || !box.PlanSlide(pos,firstDir,exitDistance,out float at,out recoil,out departure,out impactNormal))return;
        at-=recoil;bend=at;
        var offset=Vector3.ProjectOnPlane(Route(at)-center,Vector3.up);
        var flat=Vector3.ProjectOnPlane(departure,Vector3.up);
        float b=Vector3.Dot(offset,flat),a=flat.sqrMagnitude;
        exitDistance=at+(-b+Mathf.Sqrt(Mathf.Max(0,b*b-a*(offset.sqrMagnitude-Mathf.Pow(farm.DomeRadius+4,2)))))/a;
    }
    readonly List<Terrain> aimTerrains=new List<Terrain>();
    float dragPitch;
    bool aimAdjusted;
    void PlanShot(Vector3 start,out Vector3 marker,out float exit){
        // Resolve the horizontal chord first. Moving the mount sideways can
        // put even a legal drag outside the circle at the previous landing.
        Vector3 inward=Vector3.ProjectOnPlane(center-start,Vector3.up);
        float distance=inward.magnitude;
        float radiusLimit=farm.DomeRadius+4;
        float requestedYaw=yaw,requestedPitch=pitch;
        float aimRadius=Mathf.Max(1f,farm.DomeRadius-.6f);
        if(distance>aimRadius){
            float toward=Mathf.Atan2(inward.x,inward.z)*Mathf.Rad2Deg;
            float limit=Mathf.Asin(Mathf.Clamp01(aimRadius/distance))*Mathf.Rad2Deg;
            yaw=toward+Mathf.Clamp(Mathf.DeltaAngle(toward,yaw),-limit,limit);
        }
        Vector3 flat=Quaternion.Euler(0,yaw,0)*Vector3.forward;
        float along=Vector3.Dot(inward,flat);
        float run=along+Mathf.Sqrt(Mathf.Max(0,along*along+radiusLimit*radiusLimit-inward.sqrMagnitude));

        // Lift only as far as needed to clear the highest terrain on this ray.
        // Include the landing itself and resolve before drawing the preview.
        float slope=Mathf.Tan(pitch*Mathf.Deg2Rad);
        int samples=Mathf.Max(1,Mathf.CeilToInt(run/.3f));
        Terrain.GetActiveTerrains(aimTerrains);
        for(int i=1;i<=samples;i++){
            float x=run*i/samples;
            float clearance=i==samples?.74f:.62f;
            slope=Mathf.Max(slope,((TerrainSandService.TryGetTerrainHeight(start+flat*x,aimTerrains,out float h)?h:center.y)+clearance-start.y)/x);
        }
        pitch=Mathf.Atan(slope)*Mathf.Rad2Deg;
        aimAdjusted=Mathf.Abs(Mathf.DeltaAngle(requestedYaw,yaw))>.01f || pitch>requestedPitch+.01f;
        var direction=Dir;
        exit=run/Vector3.Dot(direction,flat);
        if(!farm.SlingField.Raycast(new Ray(start,direction),exit,out marker))marker=start+direction*exit;
    }
    RecoverySlingBore tunnel;
    internal static bool TunnelVisible=>live && live.running && live.tunnel!=null && live.tunnel.Length>0;
    bool gateVisible;
    internal static bool GateVisible=>live && live.running && live.gateVisible;
    void DrawGate(Vector3 point){
        gateVisible=true;
        aimPoint=point;
    }
    void HideGate(){
        if(!gateVisible)return;
        gateVisible=false;
        Shader.SetGlobalVector("_SlingGatePoint",Vector4.zero);
    }

    internal static void GetShot(out Vector3 eye,out Vector3 focus){eye=live.eyeWorld;focus=eye+live.shotRot*Vector3.forward;}
    Vector3 aimPoint,aimMount,renderedPoint,renderedScreen,renderedMount;
    float aimExit,renderedExit,renderedPitch,renderedYaw;int renderedFrame=-1;
    internal static void CaptureAimProjection(Camera camera){
        var s=live;if(!s || !s.running || s.phase!=0 || !s.gateVisible || camera!=s.cam)return;
        s.renderedPoint=s.aimPoint;s.renderedMount=s.aimMount;
        s.renderedPitch=s.pitch;s.renderedYaw=s.yaw;s.renderedExit=s.aimExit;
        s.renderedScreen=camera.WorldToScreenPoint(s.aimPoint);s.renderedFrame=Time.frameCount;
    }
    void FrameAim(float dt){
        var forward=Quaternion.Euler(0,yaw,0)*Vector3.forward;
        var target=gateVisible?aimPoint:aimMount+Dir*9f;
        float tan=Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f);
        float reach=Vector3.Dot(target-pos,forward);
        float fork=Vector3.Dot(aimMount-pos,forward);
        float best=float.PositiveInfinity;
        Vector3 desired=pos-forward*6+Vector3.up*4.5f;
        // Fit the circle below the records and above both the fork and the head.
        // Solve in the vertical plane so changing pitch never rolls the view.
        float ViewY(float angle,float tilt)=>.5f+Mathf.Tan(angle-tilt)/(2*tan);
        float Tilt(float x,float y){
            float radius=Mathf.Asin(Mathf.Clamp01(2.15f/Mathf.Max(2.16f,Mathf.Sqrt(x*x+y*y))));
            return Mathf.Atan2(y,x)+Mathf.Max(-Mathf.Atan(.10f*tan),radius-Mathf.Atan(.29f*tan));
        }
        void Test(float back,float up){
            float x=reach+back,y=target.y-pos.y-up;
            float tilt=Tilt(x,y);
            float bottom=Mathf.Atan2(y,x)-Mathf.Asin(Mathf.Clamp01(2.15f/Mathf.Sqrt(x*x+y*y)));
            float obstruction=Mathf.Max(Mathf.Atan2(aimMount.y+.93f-pos.y-up,fork+back),
                                        Mathf.Atan2(1.25f-up,back));
            float gap=ViewY(bottom,tilt)-ViewY(obstruction,tilt);
            float body=ViewY(Mathf.Atan2(.45f-up,back),tilt);
            float score=90*Mathf.Pow(Mathf.Max(0,.035f-gap),2)+18*Mathf.Pow(body-.255f,2)
                       +.002f*((back-6)*(back-6)+(up-4.5f)*(up-4.5f));
            if(score<best){best=score;desired=pos-forward*back+Vector3.up*up;}
        }
        for(float b=4;b<=14;b+=2)for(float u=2.4f;u<=13;u+=2)Test(b,u);
        float bestBack=Vector3.Dot(pos-desired,forward),bestUp=desired.y-pos.y;
        for(int i=-4;i<=4;i++)for(int j=-4;j<=4;j++)Test(Mathf.Clamp(bestBack+i*.4f,4,14),Mathf.Clamp(bestUp+j*.4f,2.4f,13));
        eyeWorld=Vector3.SmoothDamp(eyeWorld,desired,ref eyeSpeed,.1f,Mathf.Infinity,dt);
        eyeWorld.y=Mathf.Max(eyeWorld.y,Ground(eyeWorld)+1.5f);
        var delta=target-eyeWorld;
        var flat=Vector3.ProjectOnPlane(delta,Vector3.up);
        float angle=Tilt(flat.magnitude,delta.y);
        var rotation=Quaternion.LookRotation(flat.normalized*Mathf.Cos(angle)+Vector3.up*Mathf.Sin(angle),Vector3.up);
        shotRot=Quaternion.Slerp(shotRot,rotation,1-Mathf.Exp(-32*dt));
        lookWorld=target;lookSpeed=Vector3.zero;
        cam.transform.SetPositionAndRotation(eyeWorld,shotRot);
    }
    float strawShake;
    Vector3 strawOffset;
    void CameraStep(float dt){
        strawOffset=Vector3.zero;
        if(phase!=1)strawShake=0;
        if(phase==0){FrameAim(dt);return;}
        if((phase==1 && !dropping) || (dropping && phase==1 && dropAge<.22f)){
            // Keep the eye inside the open section of the tunnel behind the character.
            eyeWorld=ChaseRoute(travelled-4.6f)+Vector3.up*.78f;
            if(turned)eyeWorld+=firstDir*RetreatOffset;
            lookWorld=pos+Vector3.up*.52f;
            eyeSpeed=lookSpeed=Vector3.zero;
            shotRot=Quaternion.LookRotation(lookWorld-eyeWorld,Vector3.up);
            // Offset only the rebuilt chase position. Keep the horizon and heading steady.
            bool brushing=inHay && !dropping;
            strawShake=Mathf.MoveTowards(strawShake,brushing?1f:0f,dt/(brushing?.10f:.16f));
            if(strawShake>0f){
                float t=age*2f*Mathf.PI;
                float side=.022f*Mathf.Sin(2.7f*t)+.009f*Mathf.Sin(4.1f*t+.7f);
                float lift=.034f*Mathf.Sin(3.4f*t+.4f)+.012f*Mathf.Sin(4.7f*t);
                strawOffset=shotRot*new Vector3(side,lift,0)*Mathf.SmoothStep(0,1,strawShake);
                eyeWorld+=strawOffset;
            }
            cam.transform.SetPositionAndRotation(eyeWorld,shotRot);
            return;
        }
        if(phase==2){
            var side=Vector3.Cross(Vector3.up,shotDirection).normalized;
            float reveal=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.68f,2.14f,age));
            var eye=exitView+shotDirection*(7+5*reveal)+side*(2.3f+5*reveal)+Vector3.up*(2.2f+11*reveal);
            eye.y=Mathf.Max(eye.y,farm.ClearingSurface(eye)+1f);
            eyeWorld=Vector3.SmoothDamp(eyeWorld,eye,ref eyeSpeed,.15f,Mathf.Infinity,dt);
            var target=exitView-shotDirection*2+Vector3.up*(reveal*1.5f);
            shotRot=Quaternion.RotateTowards(shotRot,Quaternion.LookRotation(target-eyeWorld,Vector3.up),750*dt);
            cam.transform.SetPositionAndRotation(eyeWorld,shotRot);
            return;
        }
        bool chase=phase==1;
        var heading=chase?Vector3.ProjectOnPlane(shotDirection,Vector3.up).normalized:Quaternion.Euler(0,yaw,0)*Vector3.forward;
        Vector3 e=phase==0||chase?pos-heading*6+Vector3.up*(chase?6f:4.5f):pos-Dir*13f+Vector3.up*11f;
        Vector3 f=phase==0||chase?pos+heading*2.2f+Vector3.up*.65f:pos+Vector3.up*.45f;
        eyeWorld=Vector3.SmoothDamp(eyeWorld,e,ref eyeSpeed,chase?.045f:.08f,Mathf.Infinity,dt);
        lookWorld=Vector3.SmoothDamp(lookWorld,f,ref lookSpeed,chase?.045f:.07f,Mathf.Infinity,dt);
        if(chase)eyeWorld.y=Mathf.Max(eyeWorld.y,farm.ClearingSurface(eyeWorld)+2.5f);
        var d=lookWorld-eyeWorld;if(d.sqrMagnitude>.01f){var q=Quaternion.RotateTowards(shotRot,Quaternion.LookRotation(d,Vector3.up),(chase?310:650)*dt);shotRot=Quaternion.LookRotation(q*Vector3.forward,Vector3.up);}
        cam.transform.SetPositionAndRotation(eyeWorld,shotRot);
    }    void Begin(PhysicsPlayerController p,HaystackDirector f){
        readyAt=Time.unscaledTime;previousBest=best;SlingArt.Prepare();SahurImpactFeedback.PrepareBuildingHit();
        owner=p;actor=p.GetComponentInChildren<NativeMolePlayer>(true);farm=f;cam=p.ViewCamera;home=p.transform.position;homeRot=p.transform.rotation;
        camPos=cam.transform.localPosition;camRot=cam.transform.localRotation;
        kin=p.Body.isKinematic;p.Body.isKinematic=true;running=true;entry=Time.frameCount;
        center=f.DomeCenterWorld;radius=f.DomeRadius+9;var outward=Vector3.ProjectOnPlane(home-center,Vector3.up).normalized;if(outward.sqrMagnitude<.5f)outward=Vector3.back; origin=center+outward*(radius-3);launchHeading=yaw=Mathf.Atan2(-outward.x,-outward.z)*Mathf.Rad2Deg;origin.y=Ground(origin)+2;
        scenery=new GameObject("Launcher clearing");tunnel=new RecoverySlingBore(scenery.transform);mat=new Material(Shader.Find("Sprites/Default"));
        var fx=new GameObject("Suspended straw");fx.transform.SetParent(scenery.transform);straw=fx.AddComponent<ParticleSystem>();straw.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);var sm=straw.main;sm.simulationSpace=ParticleSystemSimulationSpace.World;sm.maxParticles=blades.Length;sm.startSize3D=true;var em=straw.emission;em.enabled=false;fx.GetComponent<ParticleSystemRenderer>().sharedMaterial=mat;
        var burst=new GameObject("Flying chaff");burst.transform.SetParent(scenery.transform);spray=burst.AddComponent<ParticleSystem>();spray.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);var bm=spray.main;bm.maxParticles=480;bm.simulationSpace=ParticleSystemSimulationSpace.World;bm.gravityModifier=2;bm.startSize3D=true;var be=spray.emission;be.enabled=false;burst.GetComponent<ParticleSystemRenderer>().sharedMaterial=mat;spray.Play();dust=MakeSlingParticles("Impact dust","Dust");wind=MakeSlingParticles("Launch air","Wind");
        var wake=new GameObject("Flight trail");wake.transform.SetParent(scenery.transform);
        flightTrail=wake.AddComponent<TrailRenderer>();flightTrail.sharedMaterial=mat;
        flightTrail.time=.13f;flightTrail.startWidth=.31f;flightTrail.endWidth=.04f;
        flightTrail.startColor=new Color(.92f,.97f,1,.48f);flightTrail.endColor=new Color(.58f,.84f,1,0);
        flightTrail.minVertexDistance=.15f;flightTrail.emitting=false;
        left=Pole(-1);right=Pole(1);pouch=Pole(0);pouch.localScale=Vector3.one*.5f;LoadFrame();
        slingAudio=scenery.AddComponent<AudioSource>();slingAudio.playOnAwake=false;
        launchSound=Resources.Load<AudioClip>("SlingAudio/Launch");
        haySound=Resources.Load<AudioClip>("SlingAudio/Hay");
        landSound=Resources.Load<AudioClip>("SlingAudio/Land");
        band=Line(Color.black,.14f);
        for(int i=0;i<48;i++){if(i>=22&&i<=26)continue;var model=RecoveryWinterNature.Load(true,1+i%5);if(!model.Mesh)continue;
            var t=new GameObject("Boundary pine").transform;t.SetParent(scenery.transform);var q=center+Quaternion.Euler(0,i*7.5f,0)*Vector3.forward*radius;q.y=Ground(q);t.position=q;t.localScale=Vector3.one*8/Mathf.Max(.1f,model.Mesh.bounds.size.y);t.position-=Vector3.up*model.Mesh.bounds.min.y*t.localScale.y;t.gameObject.AddComponent<MeshFilter>().sharedMesh=model.Mesh;t.gameObject.AddComponent<MeshRenderer>().sharedMaterials=model.Materials;}
        pos=origin;eyeWorld=origin+outward*6+Vector3.up*4.5f;lookWorld=origin-outward*2.2f+Vector3.up*.65f;shotRot=Quaternion.LookRotation(lookWorld-eyeWorld);
    }
    Transform slingFrame;
    Material slingFrameMaterial;
    MeshFilter frameFilter;
    Mesh flexibleFrame;
    Vector3[] restFrame,drawnFrame;
    float[] stretch;
    Vector3[] strapWidth;
    Vector3 lastPull;
    void PullFrame(Vector3 displacement){
        if(!flexibleFrame)return;
        var local=frameFilter.transform.InverseTransformVector(displacement);
        if((local-lastPull).sqrMagnitude<1e-10f)return;
        lastPull=local;
        // Turn the flat webbing toward the camera as it stretches. Translating
        // alone leaves the original vertical strip almost edge-on from behind.
        float twist=Mathf.Clamp01(displacement.magnitude/1.2f);
        for(int i=0;i<stretch.Length;i++)
            drawnFrame[i]=restFrame[i]+local*stretch[i]+strapWidth[i]*twist;
        flexibleFrame.vertices=drawnFrame;
        flexibleFrame.RecalculateBounds();
    }
    void LoadFrame(){
        var prefab=Resources.Load<GameObject>("SlingModel/Frame");
        if(!prefab)return;
        var pivot=new GameObject("Slingshot frame").transform;
        pivot.SetParent(scenery.transform,false);
        var model=Instantiate(prefab,pivot,false);
        var renderers=model.GetComponentsInChildren<MeshRenderer>();
        if(renderers.Length==0){Destroy(pivot.gameObject);return;}
        var bounds=renderers[0].bounds;
        foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
        if(bounds.size.y<.001f){Destroy(pivot.gameObject);return;}
        model.transform.position-=new Vector3(bounds.center.x,bounds.max.y,bounds.center.z);
        pivot.localScale=Vector3.one*(2.8f/bounds.size.y);
        slingFrameMaterial=new Material(Resources.Load<Shader>("SlingModel/SlingshotModel"));
        slingFrameMaterial.mainTexture=Resources.Load<Texture2D>("SlingModel/BaseColor");
        foreach(var renderer in renderers)renderer.sharedMaterial=slingFrameMaterial;
        frameFilter=renderers[0].GetComponent<MeshFilter>();
        flexibleFrame=frameFilter.mesh;
        flexibleFrame.MarkDynamic();
        restFrame=flexibleFrame.vertices;
        drawnFrame=new Vector3[restFrame.Length];
        stretch=new float[restFrame.Length];
        strapWidth=new Vector3[restFrame.Length];
        for(int i=0;i<stretch.Length;i++){
            var v=pivot.InverseTransformPoint(frameFilter.transform.TransformPoint(restFrame[i]));
            float x=Mathf.Abs(v.x)/bounds.extents.x;
            float y=-v.y/bounds.extents.x;
            if(y>.20f && y<.69f){
                stretch[i]=Mathf.InverseLerp(.72f,.31f,x);
                float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.26f,.35f,x))
                           *Mathf.SmoothStep(0,1,Mathf.InverseLerp(.78f,.68f,x));
                float height=(.45f-y)*bounds.extents.x;
                var twist=(Vector3.right*Mathf.Sign(v.x)*1.42f-Vector3.up*.8f)*height*blend;
                strapWidth[i]=frameFilter.transform.InverseTransformVector(pivot.TransformVector(twist));
            }
        }
        slingFrame=pivot;
        left.GetComponent<Renderer>().enabled=false;
        right.GetComponent<Renderer>().enabled=false;
        pouch.GetComponent<Renderer>().enabled=false;
    }
    float Ground(Vector3 q)=>TerrainSandService.TryGetTerrainHeight(q,out float h)?h:center.y;
    Transform Pole(int side){var g=GameObject.CreatePrimitive(PrimitiveType.Cylinder);Destroy(g.GetComponent<Collider>());g.transform.SetParent(scenery.transform);g.transform.position=origin+Vector3.right*side*.8f-Vector3.up*.4f;g.transform.localScale=new Vector3(.36f,1.45f,.36f);g.transform.rotation=Quaternion.Euler(0,0,-side*18);var r=g.GetComponent<Renderer>();r.material=mat;r.material.color=new Color(.43f,.23f,.1f);return g.transform;}
    LineRenderer Line(Color c,float w){var g=new GameObject("Trace");g.transform.SetParent(scenery.transform);var l=g.AddComponent<LineRenderer>();l.sharedMaterial=mat;l.startColor=l.endColor=c;l.widthMultiplier=w;l.positionCount=0;return l;}
    float resumeAfterReveal;
    static void startCue(RecoverySling s){s.startNeedles=s.farm.FarmFoundNeedleCount;s.Cue(660);}
    void LateUpdate(){
        if(farm && farm.ShowingFarmNeedleReveal){resumeAfterReveal=Time.unscaledTime+.35f;return;}
        if(!owner.AcceptGameplayInput && Time.unscaledTime<resumeAfterReveal)return;
        if(!farm||!farm.ClearingFarm||!owner.IsSpawned||!cam||!owner.AcceptGameplayInput){Finish();return;}
        var m=Mouse.current;if(m==null){Finish();return;} float dt=Mathf.Min(Time.deltaTime,.05f);age+=dt;
        poseTime+=dt/.34f;if(shaking){treeTime+=dt/.38f;shaking.rotation=Quaternion.AngleAxis(13*Mathf.Sin(treeTime*7)*(1-Mathf.Clamp01(treeTime)),Vector3.Cross(Vector3.up,(shaking.position-center).normalized))*treeRest;if(treeTime>=1){shaking.rotation=treeRest;shaking=null;}} if(phase==0){
            var aimKeys=Keyboard.current;
            float vertical=aimKeys==null?0:(aimKeys.wKey.isPressed?1:0)-(aimKeys.sKey.isPressed?1:0);
            if(!charging)pitch=Mathf.Clamp(pitch+m.scroll.y.ReadValue()*.025f+vertical*30*dt,-8,28);
            var delta=m.delta.ReadValue();float scale=Mathf.Max(1,Screen.height/700f);
            if(!charging){pointerOffset=Vector2.ClampMagnitude(pointerOffset+delta,Screen.height*.48f);
                var keys=Keyboard.current;
                if(keys!=null){
                    launchSide=Mathf.Clamp(launchSide+((keys.rightArrowKey.isPressed?1:0)-(keys.leftArrowKey.isPressed?1:0))*9*dt,-7,7);
                    launchHeight=Mathf.Clamp(launchHeight+((keys.upArrowKey.isPressed?1:0)-(keys.downArrowKey.isPressed?1:0))*6*dt,0,12);
                }}
            if(m.leftButton.wasPressedThisFrame){
                charging=true;
                power=1;
                dragPitch=pitch;
                drag=new Vector2(-Mathf.DeltaAngle(launchHeading,yaw)/.35f,0);
            }
            if(charging && !m.leftButton.wasPressedThisFrame){
                drag.x+=delta.x/scale;
                float blend=1f-Mathf.Exp(-Time.unscaledDeltaTime/.032f);
                yaw=Mathf.LerpAngle(yaw,launchHeading+Mathf.Clamp(-drag.x*.35f,-65,65),blend);
                dragPitch=Mathf.Clamp(dragPitch+m.scroll.y.ReadValue()*.025f+vertical*30*dt-delta.y/scale*.105f,-8,28);
                pitch=Mathf.Lerp(pitch,dragPitch,blend);
            }
            if(charging && m.rightButton.wasPressedThisFrame){
                charging=false;pointerOffset=Vector2.zero;power=0;
            }
            var offset=Quaternion.Euler(0,launchHeading,0)*Vector3.right*launchSide+Vector3.up*launchHeight;
            var mount=origin+offset;
            mount.y=Mathf.Max(mount.y,Ground(mount)+.72f);
            PlanShot(mount,out var target,out var plannedExit);
            pos=mount-Dir*(charging?power*3.8f:0);
            pos.y=Mathf.Max(pos.y,Ground(pos)+.65f);pouch.position=pos;
            var across=Quaternion.Euler(0,yaw,0)*Vector3.right;
            left.position=mount-across*.8f-Vector3.up*.4f;
            right.position=mount+across*.8f-Vector3.up*.4f;
            left.rotation=Quaternion.Euler(0,yaw,18);
            right.rotation=Quaternion.Euler(0,yaw,-18);
            if(slingFrame){
                slingFrame.SetPositionAndRotation(mount+Vector3.up*.84f,Quaternion.Euler(0,yaw,0));
                PullFrame(pos-mount);
                band.positionCount=0;
            }else{
                band.positionCount=3;
                band.SetPosition(0,left.position+left.up*1.3f);
                band.SetPosition(1,pos);
                band.SetPosition(2,right.position+right.up*1.3f);
            }
            if(charging && m.leftButton.wasReleasedThisFrame && renderedFrame>=0){
                mount=renderedMount;target=renderedPoint;plannedExit=renderedExit;
                yaw=renderedYaw;pitch=renderedPitch;
            }
            aimMount=mount;aimPoint=target;aimExit=plannedExit;
            DrawGate(target);
            if(charging && m.leftButton.wasReleasedThisFrame && aimAdjusted)
                Debug.Log($"Sling adjusted aim pitch={pitch:F2} yaw={yaw:F2} exit={plannedExit:F2}");
            if(charging&&m.leftButton.wasReleasedThisFrame){farm.StartSlingChargeCycle();pos=mount;charging=false;PullFrame(Vector3.zero);phase=1;strawShake=0;inHay=false;rolling=false;dropping=false;dropAge=0;travelled=0;exitDistance=plannedExit;shotDirection=Dir;PlanExhibit();if(launchSound)slingAudio.PlayOneShot(launchSound,.8f);angularSpeed=0;flightTrail.transform.position=pos;flightTrail.Clear();flightTrail.emitting=true;LaunchWind();nearbyProps=FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);roofField=farm.SlingField;roofField.roofOrigin=pos;roofField.roofAxis=shotDirection;exitView=pos+shotDirection*exitDistance;tunnel.Start(pos,shotDirection,exitDistance,farm,bend,departure);inHay=false;Impact(0);spin=-80;pointerOffset=Vector2.zero;age=0;bounces=count=treeCount=groundCount=0;vel=Dir*radius*3.75f;bladeCount=siteCount=0;straw.Clear();HideGate();}
        }else if(phase==1){
            var a=pos;
            bool hit=false;
            if(!dropping){
                // Probe beyond the cut before removing grass. Only travel runs at half speed.
                Vector3 ahead=Route(Mathf.Min(exitDistance,travelled+2.7f));
                bool throughHay=inHay || farm.ClearingSurface(ahead)>ahead.y;
                hayPace=throughHay ? .5f : Mathf.MoveTowards(hayPace,1f,dt*4f);
                float moveTime=dt;
                float previousImpact=impactAge;
                impactAge+=dt;
                if(turned){
                    // Recessed corners need room to exit. Resume on the crossing frame.
                    if(previousImpact<RetreatDuration){
                        moveTime=Mathf.Max(0,impactAge-RetreatDuration);
                        if(impactAge>=RetreatDuration)a=Route(bend);
                    }
                    moveTime*=Mathf.Lerp(.28f,1f,Mathf.SmoothStep(0,1,(impactAge-RetreatDuration)/.19f));
                }
                float step=Mathf.Min(vel.magnitude*hayPace*moveTime,exitDistance-travelled);
                if(!turned && travelled+step>=bend && bend<exitDistance){
                    step=bend-travelled;turned=true;impactAge=0;
                    pos=Route(bend)+firstDir*recoil;shotDirection=departure;
                    vel=departure*vel.magnitude;
                    bonkPoint=pos-impactNormal*.55f;Impact(1);poseSide=Vector3.Dot(Vector3.Cross(firstDir,departure),Vector3.up)>=0?1:-1;
                    for(int puff=0;puff<6;puff++){
                        var drift=Quaternion.AngleAxis(60*puff,firstDir)*Vector3.Cross(firstDir,Vector3.up);
                        EmitPuff(dust,pos+drift*.65f,drift*2+impactNormal,.46f,.28f,new Color(.95f,.79f,.5f,.55f));
                    }
                    if(landSound)slingAudio.PlayOneShot(landSound,.9f);
                    hit=true;
                    Debug.Log($"Exhibit slide {exhibit.name} at {bend:F1} direction {departure}");
                }
                travelled+=step;
                pos=Route(travelled);
                if(turned)pos+=firstDir*RetreatOffset;
                if(turned && impactAge>0){
                    roofField.roofAxis=departure;
                    roofField.roofOrigin=Route(bend)-departure*bend;
                }
                
                
                if(travelled>=exitDistance-.001f){
                    dropping=true;
                    vel=Vector3.zero;
                }
            }else if(!rolling){
                dropAge+=dt;vel+=Physics.gravity*dt;
                pos+=vel*dt;
                float floor=Ground(pos)+.65f;
                if(pos.y<=floor){
                    pos.y=floor;
                    Burst(Vector3.up,vel,-vel.y);
                    Impact(4);
                    if(landSound)slingAudio.PlayOneShot(landSound,.85f);
                    groundCount++;
                    vel=Vector3.zero;
                    rolling=true;
                    hit=true;
                }
            }
            if(!dropping && farm.ClearingSurface(pos)>pos.y)exitView=pos;
            float before=farm.ClearingSurface(pos);
            int removed=(turned && impactAge>0 && impactAge<RetreatDuration) || (pos-a).sqrMagnitude<.000001f?0:farm.SlingSweep(owner,a,pos,2.55f);if(!dropping && !(turned && impactAge>0 && impactAge<RetreatDuration) && (removed>0 || tunnel.Length>0))tunnel.Advance(Route(travelled),farm);if(removed>0)insideDistance+=Vector3.Distance(a,pos);if(!dropping && inHay && removed==0 && insideDistance>5.1f && !turned)crossed=true;count+=removed;int rank=SlingArt.Rank(count);
            float targetRank=SlingArt.RankProgress(count);
            shownRank=Mathf.MoveTowards(shownRank,targetRank,Time.unscaledDeltaTime*(rolling?5f:dropping?2.6f:1.15f));
            int nextGrade=Mathf.FloorToInt(shownRank);
            if(grade<nextGrade){grade=nextGrade;gradeTime=Time.unscaledTime;Cue(460+grade*85);}
            if(removed>0&&!inHay){if(count==removed && haySound)slingAudio.PlayOneShot(haySound,.9f);if(!hit&&poseTime>.6f)Impact(0);}inHay=removed>0;if(removed>0){HoldStraw(pos,before);var side=Vector3.Cross(Vector3.up,vel.normalized).normalized;for(int j=0;j<9;j++){float k=(j+1)/10f;var point=Vector3.Lerp(a,pos,k);point.y=Mathf.Min(point.y+1.4f,farm.ClearingSurface(point)+.2f);point+=side*(j%2==0?1:-1)*3.6f;var e=new ParticleSystem.EmitParams{position=point,velocity=side*(j%2==0?1:-1)*(3+j*.68f)+Vector3.up*(3+j%6),startSize3D=new Vector3(.09f,.38f+.43f*k,.09f),rotation=j*27,startColor=new Color(1,.78f,.29f),startLifetime=.48f+k*.3f};spray.Emit(e,1);}}
            
            flightTrail.transform.position=pos;
            flightTrail.emitting=!rolling && removed==0;
            
            
            Collapse();

            if(((rolling && vel.sqrMagnitude<1.2f)||age>18f) && (shownRank>=targetRank && (rank==0 || Time.unscaledTime-gradeTime>.42f) || age>19f)){grade=rank;record=count>best;if(record){PlayerPrefs.SetInt(BestKey,count);}phase=2;age=0;flightTrail.emitting=false;}
        }else if(age<ReviewLead+ReviewFall+ReviewHold){Collapse();
            float fall=Mathf.Clamp01((age-ReviewLead)/ReviewFall);
            roofField?.SettleRoof(fall,tunnel.Length);tunnel.Close(fall);}else{roofField?.SettleRoof(1,tunnel.Length);roofField=null;tunnel.Close(1);home=pos; Debug.Log($"Sling challenge complete: {count} hay, grade {grade}, {chests} chests");Finish();return;}
        owner.transform.rotation=phase==1?Quaternion.Euler(spin,turned?Mathf.LerpAngle(yaw,Mathf.Atan2(departure.x,departure.z)*Mathf.Rad2Deg,Mathf.SmoothStep(0,1,impactAge/.23f)):yaw,0):Quaternion.Euler(charging?-power*35:0,yaw,0);owner.Body.position=pos;owner.transform.position=pos;if(actor && phase!=0 && poseTime<1)actor.SlingImpactPose(visualHit,poseTime,poseSide);
        if(actor && actor.Skeleton && turned && impactAge<.38f){
            float squash=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.09f,.38f,impactAge));
            actor.Skeleton.localScale=2.15f*new Vector3(1+.38f*squash,1-.56f*squash,1+.23f*squash);
        }
        CameraStep(dt);
        if(phase==0)ClearAimView();
        else{
            aimCacheReady=false;
            if(phase==1 && !dropping)ClearCameraPath();else RestoreProps();
        }
    }
    void OnGUI(){
        if(running && phase==1 && turned && impactAge<1.2f){
            var head=actor ? actor.BeeHead : null;
            SahurImpactFeedback.DrawBuildingHit(cam,bonkPoint,head ? head.position+Vector3.up*.55f : pos+Vector3.up,impactAge);
        }
        if(!running)return;
        if(phase!=0){SlingArt.Score(count,phase==2,record,chests,Mathf.Max(0,farm.FarmFoundNeedleCount-startNeedles),Time.unscaledTime-gradeTime,previousBest,farm.FarmFoundNeedleCount>startNeedles?20:chests>1?21:crossed?22:count>0?23:24,grade,shownRank-grade);return;}
        if(gateVisible && cam && Event.current.type==EventType.Repaint){
            var screen=renderedFrame==Time.frameCount?renderedScreen:cam.WorldToScreenPoint(aimPoint);
            float size=2f*Mathf.Clamp(Screen.height*.038f,24,54);
            if(screen.z>0){var oldTint=GUI.color;GUI.color=new Color(1f,.12f,.16f,1f);SlingArt.Board(new Rect(screen.x-size*.5f,Screen.height-screen.y-size*.5f,size,size),"Crosshair");GUI.color=oldTint;}
        }
        if(Time.unscaledTime-readyAt<1.15f && !charging)SlingArt.Title();

    }
    static AudioClip[] notes=new AudioClip[8];
    void Cue(int hz){if(!slingAudio)return;int k=Mathf.Clamp((hz-460)/85,0,7);if(!notes[k]){var data=new float[4410];for(int i=0;i<data.Length;i++){float t=i/22050f;data[i]=Mathf.Sin(2*Mathf.PI*hz*t)*Mathf.Exp(-20*t)*.18f;}notes[k]=AudioClip.Create("Grade chime",data.Length,1,22050,false);notes[k].SetData(data,0);}slingAudio.PlayOneShot(notes[k]);}
    void Finish(){if(!running)return;RestoreProps();HideGate();running=false;roofField?.SettleRoof(1,0);roofField=null;tunnel?.Dispose();if(owner&&owner.Body){owner.Body.position=home;owner.transform.SetPositionAndRotation(home,homeRot);owner.Body.isKinematic=kin;}if(cam)cam.transform.SetLocalPositionAndRotation(camPos,camRot);if(dust)Destroy(dust.GetComponent<ParticleSystemRenderer>().sharedMaterial);if(wind)Destroy(wind.GetComponent<ParticleSystemRenderer>().sharedMaterial);if(scenery)Destroy(scenery);if(flexibleFrame)Destroy(flexibleFrame);if(slingFrameMaterial)Destroy(slingFrameMaterial);if(mat)Destroy(mat);Destroy(this);}
    void OnDisable(){Finish();}
}
