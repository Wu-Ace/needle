using UnityEngine;
using UnityEngine.Video;
using UnityEngine.UI;
using System.IO;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;

[DefaultExecutionOrder(30000)]
public sealed class SharkPaperRelay : MonoBehaviour
{
    readonly RecoveryViewerGiftActor[] crew=new RecoveryViewerGiftActor[3];
    readonly Transform[] models=new Transform[3];
    readonly Transform[][] legs=new Transform[3][];
    readonly Vector3[] last=new Vector3[3];
    readonly float[] stride=new float[3];
    readonly float[] beats={2.0f,4.05f,5.38f,6.58f,7.66f,8.64f,9.54f,10.85f};
    readonly Vector3[] posts={new Vector3(-3.1f,0,.45f),new Vector3(3.1f,0,-.55f),new Vector3(.15f,0,2.9f)};
    PhysicsPlayerController player;
    SkinnedMeshRenderer skin;
    Transform mole;
    Mesh mesh;
    Vector3[] rest,vertices;
    Camera cam;
    Vector3 center,right,back;
    float born,groundLevel,shake,nextDust;
    int sounded=-1;
    bool running,originalHidden,originalEnabled;
    public bool Done {get;private set;}
    public void Register(RecoveryViewerGiftActor actor,PhysicsPlayerController target,Transform model,Transform[] hinges){
        int i=actor.Index;crew[i]=actor;models[i]=model;legs[i]=hinges;player=target;
    }
    Vector3 World(Vector3 p)=>center+right*p.x+back*p.z+Vector3.up*p.y;
    Vector3 Post(int n)=>n==0||n==7?Vector3.zero:posts[(n-1)%3];
    Vector3 Lane(int i)=>new Vector3((i-1)*1.13f,0,i==1?-.85f:-.32f);
    float Level(Vector3 p){
        var d=crew[0].Group.Director;
        foreach(var terrain in Terrain.activeTerrains){
            Vector3 local=p-terrain.transform.position,size=terrain.terrainData.size;
            if(local.x>=0&&local.z>=0&&local.x<size.x&&local.z<size.z)return terrain.SampleHeight(p)+terrain.transform.position.y;
        }
        return d.DomeCenterWorld.y;
    }
    void Begin(){
        cam=player.ViewCamera;
        var native=player.GetComponentInChildren<NativeMolePlayer>(true);
        skin=native ? native.GiftSkin : null;
        if(!cam||!skin){Done=true;return;}
        var d=crew[0].Group.Director;
        back=Vector3.ProjectOnPlane(player.transform.position-d.DomeCenterWorld,Vector3.up).normalized;
        if(back.sqrMagnitude<.5f)back=Vector3.forward;
        back=Quaternion.Euler(0,62,0)*back;right=Vector3.Cross(Vector3.up,back);
        center=player.transform.position;
        // Reserve room for all three stations, the sharks' bodies and their run-in.
        const float clearance=9f;
        if(!d.OutsideHayFootprints(center,clearance)){
            Vector3 near=d.NearestPointOutsideHayFootprints(center,clearance+2f);
            if(!player.TryFindNearbyRecoveryPositionServer(near,Mathf.Max(center.y,Level(near))+4f,true,out var clear) ||
                !d.OutsideHayFootprints(clear,clearance)){
                bool found=false;
                for(int i=0;i<16 && !found;i++){
                    Vector3 candidate=d.DomeCenterWorld+Quaternion.AngleAxis(i*22.5f,Vector3.up)*back*(d.DomeRadius+clearance+4f);
                    found=player.TryFindNearbyRecoveryPositionServer(candidate,Level(candidate)+5f,true,out clear) && d.OutsideHayFootprints(clear,clearance);
                }
                if(!found){Debug.LogWarning("[SharkRelay] No clear stage");Done=true;return;}
            }
            center=clear;
            player.ServerCommandTeleport(clear,player.ReplicatedViewYaw);
        }
        groundLevel=center.y;
        Debug.Log("[SharkRelay] Stage clear="+d.OutsideHayFootprints(center,clearance));
        mole=new GameObject("Paper mole").transform;
        bool samurai=native.WearingSamurai;
        mesh=Instantiate(skin.sharedMesh);
        if(samurai){
            skin.BakeMesh(mesh);
            var points=mesh.vertices;
            var rotation=Quaternion.Inverse(player.transform.rotation)*skin.transform.rotation;
            for(int i=0;i<points.Length;i++)points[i]=rotation*points[i];
            mesh.vertices=points;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }
        mesh.MarkDynamic();
        rest=mesh.vertices;vertices=new Vector3[rest.Length];
        var bounds=mesh.bounds;
        var extent=new Bounds(rest[0],Vector3.zero);foreach(var v in rest)extent.Encapsulate(v);
        for(int i=0;i<rest.Length;i++)rest[i]=(rest[i]-extent.center)*(2.15f/extent.size.y);
        spread=new Vector3[rest.Length];var weights=mesh.boneWeights;var joints=skin.bones;
        for(int i=0;!samurai && i<rest.Length;i++){string joint=joints[weights[i].boneIndex0].name;float side=Mathf.Sign(rest[i].x);
            if(joint.StartsWith("Hand_"))spread[i]=new Vector3(side*.45f,.22f,0);
            else if(joint.StartsWith("Arm_"))spread[i]=new Vector3(side*.23f,.14f,0);
            else if(joint.StartsWith("Leg_"))spread[i]=new Vector3(side*.22f,-.1f,0);}
        MakeFlash();
        mole.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        mole.gameObject.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
        originalEnabled=skin.enabled;skin.enabled=false;originalHidden=skin.forceRenderingOff;skin.forceRenderingOff=true;
        player.SetTransitionInputMode(true);
        for(int i=0;i<3;i++){
            models[i].gameObject.SetActive(true);
            Bounds b=new Bounds();bool first=true;
            foreach(var rend in models[i].GetComponentsInChildren<MeshRenderer>()){if(first){b=rend.bounds;first=false;}else b.Encapsulate(rend.bounds);}
            models[i].localScale*=3.1f/Mathf.Max(.1f,b.size.x,b.size.z);
            var dust=new GameObject("Kicked grass").transform;dust.SetParent(models[i],false);
            grass[i]=dust.gameObject.AddComponent<ParticleSystem>();grass[i].Stop();
            var main=grass[i].main;main.startColor=new ParticleSystem.MinMaxGradient(new Color(.26f,.52f,.11f),new Color(.56f,.7f,.18f));main.startSize=.10f;main.startLifetime=.48f;main.startSpeed=2.8f;main.gravityModifier=.75f;main.simulationSpace=ParticleSystemSimulationSpace.World;
            var emission=grass[i].emission;emission.enabled=false;var shape=grass[i].shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.radius=.28f;shape.angle=52;dust.localRotation=Quaternion.Euler(-115,0,0);grass[i].GetComponent<ParticleSystemRenderer>().sharedMaterial=TrailInk();
            var trail=models[i].gameObject.AddComponent<TrailRenderer>();trail.time=.15f;trail.startWidth=.22f;trail.endWidth=0;
            trail.sharedMaterial=TrailInk();trail.startColor=new Color(1,1,1,.55f);trail.endColor=Color.clear;trail.emitting=false;
        }
        var wake=mole.gameObject.AddComponent<TrailRenderer>();wake.time=.19f;wake.startWidth=.13f;wake.endWidth=.015f;
        wake.sharedMaterial=TrailInk();wake.startColor=new Color(1,.88f,.53f,.65f);wake.endColor=Color.clear;
        born=Time.time;running=true;
    }
    readonly ParticleSystem[] grass=new ParticleSystem[3];
    Mesh flashMesh;
    Transform flash;
    Vector3[] spread;
    Material ink;
    void MakeFlash(){
        flash=new GameObject("Lemon impact flash").transform;
        flashMesh=new Mesh();var points=new Vector3[23];var triangles=new int[66];var colors=new Color[23];
        colors[0]=Color.white;
        for(int j=0;j<22;j++){float a=j*Mathf.PI/11,r=j%2==0?1.0f:.40f;
            points[j+1]=new Vector3(Mathf.Cos(a)*r,Mathf.Sin(a)*r,0);
            colors[j+1]=new Color(1,.74f,.018f);triangles[j*3]=0;triangles[j*3+1]=1+j;triangles[j*3+2]=1+(j+1)%22;}
        flashMesh.vertices=points;flashMesh.triangles=triangles;flashMesh.colors=colors;
        flash.gameObject.AddComponent<MeshFilter>().sharedMesh=flashMesh;flash.gameObject.AddComponent<MeshRenderer>().sharedMaterial=TrailInk();flash.gameObject.SetActive(false);
    }
    Material TrailInk(){if(!ink)ink=new Material(Shader.Find("Sprites/Default"));return ink;}
    Vector3 SharkAt(int i,float t){
        Vector3 lane=Lane(i),station=posts[i],outward=station.normalized;
        if(t<=2.62f)return lane+Vector3.back*11*(1-Mathf.SmoothStep(0,1,Mathf.Min(1,t/2)));
        if(t>=beats[7])return lane+new Vector3((i-1)*.9f,0,1)*(t-beats[7])*6;
        Vector3 hold=station+outward*2.35f;
        Vector3 point=Vector3.Lerp(lane,hold,Mathf.SmoothStep(0,1,(t-2.62f)/.80f));
        for(int k=i+1;k<=6;k+=3){
            float delta=t-beats[k];if(delta<-.64f)break;
            float thrust=delta<0?Mathf.SmoothStep(0,1,(delta+.64f)/.64f):1-Mathf.SmoothStep(0,1,delta/.64f);
            point=hold-outward*1.18f*thrust+Vector3.Cross(outward,Vector3.up)*Mathf.Sin(Mathf.Clamp01(delta/.64f)*Mathf.PI)*1.4f;
        }
        return Vector3.Lerp(point,lane,Mathf.SmoothStep(0,1,(t-9.70f)/1.15f));
    }
    static SharkPaperRelay introOwner;
    internal static bool CoversHud => introOwner && introOwner.filmFace && introOwner.filmFace.enabled;
    VideoPlayer film;
    AudioSource filmAudio;
    RawImage filmFace;
    bool introStarted, introFinished;
    float introDeadline, revealStart = -1;
    void StartIntro(){
        introStarted=true;
        string path=Path.Combine(Application.streamingAssetsPath,"SharkRelay","intro.mp4");
        if(!File.Exists(path)){introFinished=true;return;}
        var layer=new GameObject("Shark opening",typeof(RectTransform),typeof(Canvas));
        layer.transform.SetParent(transform,false);
        var canvas=layer.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32767;
        var face=new GameObject("Shark film frame",typeof(RectTransform),typeof(RawImage));
        face.transform.SetParent(layer.transform,false);
        filmFace=face.GetComponent<RawImage>();filmFace.enabled=false;filmFace.raycastTarget=false;
        var rect=filmFace.rectTransform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
        filmAudio=layer.AddComponent<AudioSource>();filmAudio.playOnAwake=false;filmAudio.spatialBlend=0;
        film=layer.AddComponent<VideoPlayer>();film.playOnAwake=false;film.renderMode=VideoRenderMode.APIOnly;
        film.audioOutputMode=VideoAudioOutputMode.AudioSource;film.SetTargetAudioSource(0,filmAudio);
        film.url=path;film.loopPointReached+=EndIntro;film.errorReceived+=IntroError;
        introOwner=this;introDeadline=Time.time+10;GameplayBackgroundMusic.PlayVideo(film);
    }
    void EndIntro(VideoPlayer source){ introFinished=true; }
    void IntroError(VideoPlayer source,string error){ Debug.LogWarning("[SharkRelay] "+error);introFinished=true; }
    bool UpdateIntro(){
        if(!introStarted)StartIntro();
        if(!film)return true;
        if(film.texture && film.frame>=0){filmFace.texture=film.texture;filmFace.enabled=true;}
        if(revealStart<0 && (introFinished || Time.time>=introDeadline || (film.length>0 && film.time>=film.length-.32))){
            revealStart=Time.time;
        }
        if(revealStart<0)return false;
        float u=Mathf.SmoothStep(0,1,(Time.time-revealStart)/.32f);
        filmFace.color=new Color(1,1,1,1-u);filmAudio.volume=1-u;
        if(u>=1){GameplayBackgroundMusic.StopVideo(film);filmFace.enabled=false;Destroy(film.gameObject);film=null;introFinished=true;}
        return true;
    }
    void LateUpdate(){
        if(Done||!player||!crew[2]||Time.time<crew[0].Group.Started)return;
        if(!UpdateIntro())return;
        if(!running){Begin();if(!running)return;}
        if(mole.gameObject.activeSelf)skin.forceRenderingOff=true;
        float t=1.65f+(Time.time-born)*1.8f;
        Vector3 p=Vector3.zero;float flat=0,roll=0,flip=0,bend=0;
        int k=-1;while(k+1<beats.Length && t>=beats[k+1])k++;
        if(k>=0){
            flat=Mathf.SmoothStep(0,1,(t-2)/.20f);
            if(k<7){
                float u=Mathf.InverseLerp(beats[k]+(k==0?.62f:.10f),beats[k+1],t);
                float arc=Mathf.Sin(Mathf.PI*u);
                p=Vector3.Lerp(Post(k),Post(k+1),u)+Vector3.up*(arc*(k==0?2.9f:2.2f));
                roll=48*arc*(Post(k+1).x>=Post(k).x?-1:1);
                flip=arc*42;
                if(k==0){
                    float peel=Mathf.SmoothStep(0,1,u/.45f);
                    flip-=82*flat*(1-peel);
                    p.y-=.98f*flat*(1-peel);
                }
                bend=arc;
            }else{
                float u=Mathf.Clamp01((t-beats[7])/1.32f);
                p=Vector3.up*Mathf.Sin(Mathf.PI*u)*4+Vector3.forward*Mathf.Sin(Mathf.PI*u)*1.8f;
                roll=720*u;flip=120*Mathf.Sin(Mathf.PI*u);bend=Mathf.Sin(u*12)*(1-u);
                float inflate=Mathf.Max(0,t-11.76f);
                flat=inflate==0?1:Mathf.Exp(-7*inflate)*Mathf.Cos(inflate*16);
                if(!inflated&&inflate>0){inflated=true;Tone(true);}
            }
        }
        Vector3 position=World(p)+Vector3.up*1.12f;
        float handoff=Mathf.SmoothStep(0,1,Mathf.InverseLerp(11.78f,12.55f,t));
        position=Vector3.Lerp(position,skin.bounds.center,handoff);
        mole.SetPositionAndRotation(position,Quaternion.Slerp(Quaternion.LookRotation(back)*Quaternion.Euler(flip,flat*35f*Mathf.Sin(t*4f),roll),player.transform.rotation,handoff));
        mole.localScale=Vector3.one*Mathf.Lerp(1,skin.bounds.size.y/2.15f,handoff);
        if(handoff>=1 && mole.gameObject.activeSelf){
            mole.gameObject.SetActive(false);
            RestoreBody();
            Debug.Log("[SharkRelay] Landed at player, separation="+Vector3.Distance(mole.position,skin.bounds.center));
        }
        for(int i=0;i<rest.Length;i++){
            var v=rest[i]+spread[i]*flat;
            float edge=Mathf.Clamp01(Mathf.Abs(v.y)*.72f+Mathf.Abs(v.x)*.65f);
            float flutter=Mathf.Sin(t*13f-v.x*2.8f+v.y*2.1f);
            float curl=(.15f*flutter+.08f*Mathf.Sin(t*8f+v.y*4f))*edge*edge*bend;
            float x=v.x*(1+.42f*flat);
            vertices[i]=new Vector3(x+.13f*bend*edge*Mathf.Sin(t*10-v.y*3),v.y*(1-.12f*bend*edge),v.z*(1-.982f*flat)+flat*(curl+.04f*v.x*v.x));
        }
        mesh.vertices=vertices;mesh.RecalculateBounds();
        for(int i=0;i<3;i++){
            var actor=crew[i].transform;Vector3 q=World(SharkAt(i,t));q.y=Level(q);
            var delta=q-last[i];delta.y=0;float distance=delta.magnitude;
            if(t<.08f)actor.rotation=Quaternion.LookRotation(back);
            else if(distance>.001f)actor.rotation=Quaternion.RotateTowards(actor.rotation,Quaternion.LookRotation(delta),Time.deltaTime*720);
            var heap=crew[i].Group.Director.PhysicsHay;
            if(heap!=null){
                // Check both ends and sides when a shark crosses the edge of a full pile.
                for(int along=-1;along<=1;along++){
                    for(int across=-1;across<=1;across++){
                        Vector3 probe=q+actor.forward*(along*1.5f)+actor.right*(across*.65f);
                        if(heap.TryCellAt(probe,out _,out _) && heap.HayDepth(probe)>0f)
                            q.y=Mathf.Max(q.y,heap.SurfaceHeight(probe)+.12f);
                    }
                }
            }
            actor.position=q;last[i]=q;if(distance<5)stride[i]+=distance*6;
            float speed=Mathf.Clamp01(distance/Mathf.Max(.001f,Time.deltaTime)/5);
            models[i].localRotation=Quaternion.Euler(12*speed,0,0);
            float leap=Mathf.Sin(Mathf.PI*Mathf.InverseLerp(1.43f,2.02f,t))*1.28f;
            models[i].localPosition=Vector3.up*(leap+.09f*Mathf.Abs(Mathf.Sin(stride[i]))*speed);
            for(int j=0;j<legs[i].Length;j++)if(legs[i][j])legs[i][j].localRotation=Quaternion.Euler(42*Mathf.Sin(stride[i]+(j==0||j==3?0:Mathf.PI))*speed,0,0);
            models[i].GetComponent<TrailRenderer>().emitting=speed>.4f;
            if(speed>.55f && t>=nextDust){int count = HayVisualBudget.Reserve(grass[i], 8); if (count > 0) grass[i].Emit(count);GameplayVfxRouter.Play(GameplayVfxEvent.ContactPuff,q,Vector3.up,.45f);}
        }
        if(t>=nextDust)nextDust=t+.23f;
        if(k>sounded){sounded=k;shake=Time.time;if(k!=0)SharkImpactArt.Play(mole,position,k==7?2:0);else GameplayVfxRouter.Play(GameplayVfxEvent.ContactPuff,World(Vector3.zero),Vector3.up,.85f);Tone(false);Debug.Log("[SharkRelay] beat "+k);}
        float since=Time.time-shake;
        if(k>=0 && since<.2f){
            flash.gameObject.SetActive(true);flash.position=World(Post(k))+Vector3.up*(k==0?.28f:1.08f)-back*.60f;
            flash.rotation=Quaternion.LookRotation(-back);flash.localScale=Vector3.one*(k==7?1.4f:.72f)*Mathf.Sin((.12f+.88f*since/.2f)*Mathf.PI);
        }else flash.gameObject.SetActive(false);
        float close=Mathf.SmoothStep(0,1,(t-.75f)/.96f);
        float wide=Mathf.SmoothStep(0,1,(t-2.66f)/.85f);
        Vector3 closeEye=Vector3.Lerp(new Vector3(2.7f,2.25f,5.7f),new Vector3(.75f,3.25f,5.45f),close);
        Vector3 aim=World(new Vector3(0,Mathf.Lerp(1,.86f,close)+.57f*wide,Mathf.Lerp(-4.5f,-.25f,close)+.8f*wide));
        Vector3 eye=World(Vector3.Lerp(closeEye,new Vector3(.3f,5.8f,10.8f),wide));
        float pulse=Mathf.Clamp01(1-(Time.time-shake)/.17f);
        eye+=right*Mathf.Sin(t*100)*pulse*.19f;
        float blend=Mathf.SmoothStep(0,1,t/.32f)*(1-Mathf.SmoothStep(0,1,(t-11.96f)/1.20f));
        var look=player.ReadOrbitDelta(true);
        orbitYaw=Mathf.Repeat(orbitYaw+look.x,360f);
        Vector3 offset=eye-aim;
        float basePitch=Mathf.Asin(Mathf.Clamp(offset.normalized.y,-1f,1f))*Mathf.Rad2Deg;
        float pitch=Mathf.Clamp(basePitch+orbitPitch+look.y,-85f,90f);
        orbitPitch=pitch-basePitch;
        float yaw=Mathf.Atan2(-offset.x,-offset.z)*Mathf.Rad2Deg+orbitYaw;
        targetFacing=Quaternion.Euler(pitch,yaw,0f);
        targetEye=aim-targetFacing*Vector3.forward*offset.magnitude;
        float floor=Level(targetEye)+.35f;
        if(targetEye.y<floor){
            targetEye.y=floor;
            targetFacing=Quaternion.LookRotation(aim-targetEye);
        }
        cameraWeight=blend;
        if(t>=13.16f){Done=true;Release();}
    }
    float orbitYaw,orbitPitch;
    Vector3 targetEye; Quaternion targetFacing; float cameraWeight;
    Pose previousCamera; bool applied;
    void OnEnable(){
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering+=BeforeRender;
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering+=AfterRender;
    }
    void BeforeRender(UnityEngine.Rendering.ScriptableRenderContext context,Camera view){
        if(!running||view!=cam)return;
        if(mole && mole.gameObject.activeSelf){skin.enabled=false;skin.forceRenderingOff=true;}
        previousCamera=new Pose(view.transform.position,view.transform.rotation);applied=true;
        view.transform.SetPositionAndRotation(Vector3.Lerp(previousCamera.position,targetEye,cameraWeight),Quaternion.Slerp(previousCamera.rotation,targetFacing,cameraWeight));
    }
    void AfterRender(UnityEngine.Rendering.ScriptableRenderContext context,Camera view){
        if(applied&&view==cam){view.transform.SetPositionAndRotation(previousCamera.position,previousCamera.rotation);applied=false;}
    }
    void OnDisable(){
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering-=BeforeRender;
        UnityEngine.Rendering.RenderPipelineManager.endCameraRendering-=AfterRender;
    }
    bool inflated;
    void Tone(bool pump){
        float length=pump?.55f:.23f;int count=(int)(22050*length);
        var samples=new float[count];float phase=0;
        for(int i=0;i<count;i++){float u=(float)i/count;phase+=2*Mathf.PI*(pump?120+650*u:90+480*Mathf.Exp(-9*u))/22050;
            samples[i]=Mathf.Sin(phase+.45f*Mathf.Sin(phase*2))*Mathf.Sin(Mathf.PI*Mathf.Min(1,u*15)/2)*Mathf.Pow(1-u,2)*.65f;}
        var clip=AudioClip.Create("Rubber squeak",count,1,22050,false);clip.SetData(samples,0);
        var audio=mole.gameObject.AddComponent<AudioSource>();audio.spatialBlend=0;audio.PlayOneShot(clip);Destroy(audio,length+.1f);Destroy(clip,length+.15f);
    }
    void RestoreBody(){skin.enabled=originalEnabled;skin.forceRenderingOff=originalHidden;}
    void Release(){if(running){running=false;if(player)player.SetTransitionInputMode(false);if(skin)RestoreBody();}if(flash)Destroy(flash.gameObject);if(flashMesh)Destroy(flashMesh);if(mole)Destroy(mole.gameObject);if(mesh)Destroy(mesh);if(ink)Destroy(ink);}
    void OnDestroy()=>Release();
}



