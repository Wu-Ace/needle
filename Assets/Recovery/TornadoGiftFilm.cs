using System.IO;
using NeedleInAHaystack;
using UnityEngine;
using UnityEngine.Video;

[DefaultExecutionOrder(12000)]
public sealed class TornadoGiftFilm : MonoBehaviour
{
    static TornadoGiftFilm current;
    PhysicsPlayerController actor;
    CrewRagdoll rig;
    PlayerVitals vitals;
    VideoPlayer movie;
        Texture2D last,first;
    UnityEngine.UI.RawImage screen;
    GameObject overlay;
    Material windMaterial;
    readonly LineRenderer[] currents=new LineRenderer[5];
    void BuildOverlay(string directory){
        overlay=new GameObject("Tornado movie overlay",typeof(RectTransform),typeof(Canvas));
        var canvas=overlay.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32767;
        var face=new GameObject("Wind curtain",typeof(RectTransform),typeof(UnityEngine.UI.RawImage));
        face.transform.SetParent(overlay.transform,false);screen=face.GetComponent<UnityEngine.UI.RawImage>();
        screen.raycastTarget=false;var rt=screen.rectTransform;rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;rt.offsetMin=rt.offsetMax=Vector2.zero;
        var path=Path.Combine(directory,"first.jpg");
        if(File.Exists(path)){first=new Texture2D(2,2);first.LoadImage(File.ReadAllBytes(path));screen.texture=first;}
    }
    void DrawCurrents(float time){
        if(!windMaterial)windMaterial=new Material(Shader.Find("Sprites/Default"));
        for(int i=0;i<currents.Length;i++){
            var line=currents[i];
            if(!line){
                var obj=new GameObject("Gift spiral wind");obj.transform.SetParent(transform,false);
                line=currents[i]=obj.AddComponent<LineRenderer>();line.sharedMaterial=windMaterial;
                line.positionCount=24;line.startWidth=.025f;line.endWidth=.15f;
                line.startColor=new Color(.77f,.92f,1,0);line.endColor=new Color(1,1,1,.63f);
            }
            for(int j=0;j<24;j++){
                float u=j/23f, angle=time*5+i*2.4f+u*2.65f;
                float y=2+i*1.65f+u*1.1f, radius=1.35f+y*.24f;
                line.SetPosition(j,transform.position+new Vector3(Mathf.Cos(angle)*radius,y,Mathf.Sin(angle)*radius));
            }
        }
    }
    float start, lifted = -1, reveal = -1;
    bool finished;
    Vector3 cameraSide;
    internal static bool CoversHud => current && current.screen;
    public bool HoldingCentre => lifted >= 0;
    public bool Controls(PhysicsPlayerController p) => p && p.IsOwner && !finished;
    public static bool Spinning(PhysicsPlayerController p) => current && current.actor == p && current.HoldingCentre;
    void Start()
    {
        current=this;
        start=Time.unscaledTime;
        foreach(var p in FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None))
            if(p.IsOwner){actor=p;break;}
        if(!actor){Destroy(this);return;}
        rig=actor.GetComponent<CrewRagdoll>();
        vitals=actor.GetComponent<PlayerVitals>();
        string directory=Path.Combine(Application.streamingAssetsPath,"Tornado");
        BuildOverlay(directory);
        if(File.Exists(Path.Combine(directory,"last.jpg"))){
            last=new Texture2D(2,2);last.LoadImage(File.ReadAllBytes(Path.Combine(directory,"last.jpg")));
        }
        movie=gameObject.AddComponent<VideoPlayer>();
        movie.playOnAwake=false;movie.renderMode=VideoRenderMode.APIOnly;
        movie.audioOutputMode=VideoAudioOutputMode.AudioSource;
        audioTrack=gameObject.AddComponent<AudioSource>();audioTrack.spatialBlend=0;
        movie.SetTargetAudioSource(0,audioTrack);
        movie.url=Path.Combine(directory,"intro.mp4");
        movie.loopPointReached+=Ended;movie.errorReceived+=Failed;GameplayBackgroundMusic.PlayVideo(movie);
    }
    AudioSource audioTrack;
    internal void ResetLift(PhysicsPlayerController player){if(player==actor)lifted=-1;}
    void Lift(){
        if(lifted>=0 || !actor || !vitals || vitals.IsDead || vitals.IsDowned || !rig)return;
        var p=actor.transform.position;
        transform.position=new Vector3(p.x+2,p.y,p.z);
        cameraSide=Vector3.ProjectOnPlane(-actor.ViewCamera.transform.forward,Vector3.up).normalized;
        if(cameraSide.sqrMagnitude<.1f)cameraSide=Vector3.back;
        if(!actor.IsRagdollActive && !vitals.TryTornadoTossServer(8,Vector3.up*11))return;
        actor.ServerCommandTornadoRagdollView(true);
        lifted=Time.time;
    }
    void Ended(VideoPlayer ignored){Lift();reveal=Time.unscaledTime;}
    void Failed(VideoPlayer ignored,string error){Debug.LogWarning(error);Ended(ignored);}
    void Update(){
        if(!actor){Destroy(this);return;}
        if(lifted<0 && movie && movie.length>0 && movie.time>=movie.length-1.35) Lift();
        if(reveal<0 && Time.unscaledTime-start>14)Ended(movie);
        if(reveal>=0 && lifted<0)Lift();
        if(reveal>=0 && Time.unscaledTime-reveal>5.8f){finished=true;Destroy(this);}
    }
    void FixedUpdate(){
        if(!vitals || vitals.IsDead || vitals.IsDowned){lifted=-1;return;}
        if(lifted<0 || !rig || !rig.HipsBody || rig.HipsBody.isKinematic)return;
        float t=Time.time-lifted, a=t*4.9f;
        var radial=new Vector3(-Mathf.Cos(a),0,Mathf.Sin(a));
        var tangent=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
        float height=2f+Mathf.Min(t*2,6)+.35f*Mathf.Sin(a);
        var goal=transform.position+radial*2.15f+Vector3.up*height;
        rig.HipsBody.linearVelocity=Vector3.ClampMagnitude((goal-rig.HipsBody.position)*10+tangent*10.5f,23);
    }
    void LateUpdate(){
                if(screen){
            if(reveal<0){if(movie && movie.texture && movie.frame>=0)screen.texture=movie.texture;}
            else {
                float t=Mathf.Clamp01((Time.unscaledTime-reveal)/.8f);
                screen.texture=last;screen.color=new Color(1,1,1,1-Mathf.SmoothStep(0,1,t));
                screen.rectTransform.localScale=Vector3.one*(1+t*.55f);
                if(t>=1){Destroy(overlay);screen=null;}
            }
        }
        if(!actor || lifted<0 || !rig || !rig.HipsBody)return;
        DrawCurrents(Time.time-lifted);
        var cam=actor.ViewCamera;
        var focus=rig.HipsBody.position+Vector3.up*.35f;
        var pos=Vector3.Lerp(focus, new Vector3(transform.position.x,focus.y,transform.position.z),.55f)+cameraSide*9.5f+Vector3.up*1.5f;
        cam.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(focus-pos));
    }
    void OnDestroy(){
        if(current==this)current=null;
        if(movie){movie.loopPointReached-=Ended;movie.errorReceived-=Failed;GameplayBackgroundMusic.StopVideo(movie);Destroy(movie);}
        if(audioTrack)Destroy(audioTrack);
        if(last)Destroy(last);
        if(first)Destroy(first);
        if(overlay)Destroy(overlay);
        foreach(var line in currents)if(line)Destroy(line.gameObject);
        if(windMaterial)Destroy(windMaterial);
    }
}
