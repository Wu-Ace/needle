using System.Collections;
using System.Linq;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

internal sealed class RecoveryRapidSweepGorilla : MonoBehaviour
{
    internal const float Duration = 8f;
    private const int ClearBatch = 24000;
    private const int HayBudgetPerHit = 200000;
    private static readonly float[] ShotSides = { -.74f, .86f, -.48f, .65f, -.93f, .25f };
    private static readonly float[] ShotHeights = { 1.5f, .75f, 3.55f, 1f, 2.3f, 5.1f };
    private readonly Vector2[,] glassPoints = new Vector2[17, 5];

    private struct PendingCut
    {
        internal Vector3 Start, End;
        internal float Radius;
        internal int Remaining;
        internal int StartFrame;
    }
    internal bool Playing { get; private set; }
    internal int HitsCleared { get; private set; }
    private System.Action restore;
    void OnDisable() => restore?.Invoke();

    internal IEnumerator Play(PhysicsPlayerController player, HaystackDirector pile, RecoveryViewerGifts.Sender sender)
    {
        var view = player.ViewCamera;
        Vector3 center = pile.DomeCenterWorld;
        float radius = pile.DomeRadius;
        Vector3 outward = Vector3.ProjectOnPlane(player.transform.position - center, Vector3.up).normalized;
        if (outward.sqrMagnitude < .5f) outward = Vector3.back;
        Vector3 inward = -outward;
        Vector3 right = Vector3.Cross(Vector3.up,inward);
        Vector3 foot = Ground(center + outward * (radius + 2f));
        float testHeight = 2.3f;
        Ray impactRay = new Ray(foot + outward * 5f + Vector3.up * testHeight, inward);
        Vector3 surface = pile.PhysicsHay.Raycast(impactRay, 32f, out var surfaceHit) ? surfaceHit : center + outward * (radius * .9f);
        Vector3 landing = Ground(surface + outward * .65f);
        float apeScale = Mathf.Clamp(radius * .26f, 2.8f, 5.2f);
        var ape = new GameObject("White-gold gorilla stand-in").transform;
        var cream = Tone(new Color(.86f,.79f,.60f));
        var silver = Tone(new Color(.93f,.89f,.78f));
        var shadow = Tone(new Color(.36f,.30f,.22f));
        var charcoal = Tone(new Color(.10f,.07f,.035f));
        Part(ape, "Torso", new Vector3(0,.95f,0),new Vector3(1.05f,1.40f,.77f), cream);
        Part(ape, "Shoulders", new Vector3(0,1.34f,.01f),new Vector3(1.45f,.78f,.84f), silver);
        Part(ape, "Chest", new Vector3(0,1.22f,.26f),new Vector3(1.06f,.82f,.48f), shadow);
        var head = Part(ape, "Head", new Vector3(0,1.66f,.29f),new Vector3(.61f,.67f,.60f), silver);
        Part(ape,"Muzzle",new Vector3(0,1.59f,.55f),new Vector3(.46f,.34f,.25f),shadow);
        Part(ape,"Brow",new Vector3(0,1.75f,.53f),new Vector3(.50f,.14f,.22f),shadow);
        foreach (int side in new[] { -1, 1 })
        {
            Part(ape,"Eye",new Vector3(side*.125f,1.73f,.628f),new Vector3(.060f,.055f,.035f),charcoal);
        }
        var arms = new Transform[2,3];
        for(int side=0;side<2;side++)
        {
            arms[side,0]=Part(ape,"Upper arm",Vector3.zero,Vector3.one,silver);
            arms[side,1]=Part(ape,"Forearm",Vector3.zero,Vector3.one,cream);
            arms[side,2]=Part(ape,"Fist",Vector3.zero,new Vector3(.43f,.40f,.42f),shadow);
        }

        Vector3 chestMark=Ground(landing + outward*(apeScale*.90f) - right*(apeScale*1.65f));
        Vector3 hopMark=Ground(landing + outward*(apeScale*.68f) - right*(apeScale*.78f));
        Vector3 launchMark=Ground(landing + outward*(apeScale*.48f));
        Vector3 finalEye=Ground(landing + outward*(apeScale*4.25f) + right*(apeScale*.72f)) + Vector3.up*(apeScale*.84f);
        Vector3 punchDirection=Vector3.ProjectOnPlane(finalEye-landing,Vector3.up).normalized;
        Vector3 stop=Ground(finalEye - punchDirection*(apeScale*1.17f));

        var fountain = StrawFountain();
        Vector3 eye = default, focus = default;
        var broadcast = player.GetComponent<FarmBroadcastView>();
        bool broadcastWasEnabled = broadcast && broadcast.enabled;
        if (broadcastWasEnabled) broadcast.enabled = false;
        var playerParts = player.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .Where(renderer => renderer.GetComponent<NativeMolePlayer>() != null).ToArray();
        var actors = playerParts.Select(part => part.GetComponent<NativeMolePlayer>()).Distinct().ToArray();
        var hero = actors.FirstOrDefault(a => a.WearingSamurai);
        var giant = hero ? hero.SamuraiDouble(ape) : null;
        foreach (var actor in actors) actor.BeginGiftBody();
        Pose savedPose = default;
        float savedLens = 0, savedNear = 0;
        bool shotApplied = false;
        bool returned = false;
        void RestoreView()
        {
            if (!shotApplied || !view) return;
            shotApplied = false;
            view.transform.SetPositionAndRotation(savedPose.position, savedPose.rotation);
            view.fieldOfView = savedLens;
            view.nearClipPlane = savedNear;
        }
        void SetShot(ScriptableRenderContext context, Camera camera)
        {
            if (camera != view || (focus-eye).sqrMagnitude < .01f) return;
            savedPose = new Pose(view.transform.position, view.transform.rotation);
            savedLens = view.fieldOfView;
            savedNear = view.nearClipPlane;
            shotApplied = true;
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus-eye));
            view.fieldOfView = 42f;
            view.nearClipPlane = .12f;
        }
        void EndShot(ScriptableRenderContext context, Camera camera)
        {
            if (camera == view) RestoreView();
        }
        RenderPipelineManager.beginCameraRendering += SetShot;
        RenderPipelineManager.endCameraRendering += EndShot;
        var aura = RapidSweepAura.Spawn(ape, view, true);
        void RestoreShot()
        {
            RestoreView();
            RenderPipelineManager.beginCameraRendering -= SetShot;
            RenderPipelineManager.endCameraRendering -= EndShot;
            if (broadcastWasEnabled && broadcast) broadcast.enabled = true;
            foreach (var actor in actors)
                if (actor) actor.EndGiftBody();
            if (ape) Destroy(ape.gameObject);
            if (aura) Destroy(aura.gameObject);
        }
        restore = () =>
        {
            if (!returned) RestoreShot();
            if (fountain)
            {
                Destroy(fountain.GetComponent<ParticleSystemRenderer>().sharedMaterial);
                Destroy(fountain.gameObject);
            }
            Destroy(cream);
            Destroy(silver);
            Destroy(shadow);
            Destroy(charcoal);
            blackGlassAge = -1f;
            Playing = false;
            restore = null;
        };
        int generation = pile.GiftPileGeneration;
        var cuts = new System.Collections.Generic.Queue<PendingCut>(6);
        int prevFrame = -1;
        int lastShotFrame = -1;
        float started = Time.time;
        HitsCleared = 0;
        Playing = true;
        int[] hits={64,107,150,193,236,279};
        var marks=new Vector3[hits.Length];
        for(int i=0;i<marks.Length;i++)
        {
            float angle=i<5 ? i*72f : 360f;
            Vector3 radial=Quaternion.AngleAxis(angle,Vector3.up)*outward;
            float depth=i<5 ? 2.15f : 6.1f;
            marks[i]=Ground(center+radial*(radius-depth));
        }
        int lastHit=0;
        var legs=new Transform[2,3];
        for(int i=0;i<2;i++)
        {
            string side=i==0?"Left":"Right";
            legs[i,0]=Part(ape,side+" thigh",Vector3.zero,Vector3.one,cream);
            legs[i,1]=Part(ape,side+" shin",Vector3.zero,Vector3.one,silver);
            legs[i,2]=Part(ape,side+" foot",Vector3.zero,new Vector3(.39f,.27f,.62f),shadow);
        }

        try
        {
            if (giant)
            {
                foreach (var part in ape.GetComponentsInChildren<MeshRenderer>())
                    if (part.transform.parent == ape) part.enabled = false;
                giant["Cut"].speed = 3.5f;
                giant["Run"].speed = 2f;
                giant.Play("Idle");
            }
            while (player && view && pile && pile == HaystackDirector.ActiveLocalDirector &&
                generation == pile.GiftPileGeneration && !pile.IsPileResetting && !pile.IsVictory &&
                !player.IsRagdollActive && !player.IsOnRescueRope)
            {
                int shotFrame = Mathf.Min(191, Mathf.FloorToInt((Time.time-started)*24f));
                int timelineFrame = shotFrame < 156 ? Mathf.FloorToInt(shotFrame * 380f / 156f) :
                    shotFrame < 169 ? 380 + shotFrame - 156 : 393 + Mathf.FloorToInt((shotFrame-169)*21f/23f);
                bool cameraCutThisFrame = prevFrame < 0 ||
                    (prevFrame < 50 && timelineFrame >= 50) ||
                    (prevFrame < 301 && timelineFrame >= 301) ||
                    (prevFrame < 335 && timelineFrame >= 335) ||
                    (prevFrame < 380 && timelineFrame >= 380) ||
                    (prevFrame < 393 && timelineFrame >= 393);
                foreach (int impactFrame in hits)
                    cameraCutThisFrame |= prevFrame < impactFrame && timelineFrame >= impactFrame;
                if (!cameraCutThisFrame && cuts.Count != 0 && Time.frameCount >= cuts.Peek().StartFrame)
                {
                    var cut = cuts.Dequeue();
                    int budget = Mathf.Min(ClearBatch, cut.Remaining);
                    int count = pile.ClearRapidSweepGorillaHay(cut.Start, cut.End, cut.Radius, budget);
                    sender.Removed += count;
                    cut.Remaining -= count;
                    if (count == budget && cut.Remaining > 0) cuts.Enqueue(cut);
                }
                if (shotFrame == lastShotFrame)
                {
                    if (Time.time-started >= Duration) break;
                    yield return null;
                    continue;
                }
                lastShotFrame = shotFrame;
                int frame = timelineFrame;
                float t=frame/24f;
                bool intro=frame<50;
                bool work=frame>=50 && frame<301;
                bool reveal=frame>=301 && frame<335;
                bool punch=frame>=335 && frame<380;
                blackGlassAge=frame>=380 && frame<393 ? (frame-380)/24f : -1f;
                if (shotFrame >= 169 && !returned) { returned = true; RestoreShot(); }
                if(frame<380)
                {
                    float turn=0f, lean=0f, step=0f, crush=0f, load=0f;
                    int activeHand=-1, style=0;
                    Vector3 position=chestMark, direction=outward;
                    eye=Ground(center+outward*(radius+apeScale*5.1f)-right*(apeScale*1.9f))+Vector3.up*(apeScale*.77f);
                    focus=chestMark+Vector3.up*(apeScale*1.17f);
                    if(intro)
                    {
                        crush=.14f*HitPulse(frame,24)+.16f*HitPulse(frame,36);
                        position+=Vector3.up*(.09f*Mathf.Sin(t*5.1f)*apeScale);
                        turn=4f*Mathf.Sin(t*6f);
                    }
                    if(work)
                    {
                        while(lastHit+1<hits.Length && frame>=hits[lastHit+1])lastHit++;
                        int next=frame<hits[0]?0:Mathf.Min(lastHit+1,hits.Length-1);
                        style=next%3;
                        int fromIndex=frame<hits[0]?-1:lastHit;
                        int fromFrame=fromIndex<0?50:hits[fromIndex];
                        Vector3 from=fromIndex<0?chestMark:marks[fromIndex];
                        int span=Mathf.Max(1,hits[next]-fromFrame);
                        float phase=Mathf.Clamp01((frame-fromFrame)/(float)span);
                        position=AroundPile(center,from,marks[next],Mathf.SmoothStep(0f,1f,phase));
                        float hop=next==0 || next==4 || next==5 || next==10 || next==11 ? 1.32f : .36f;
                        step=Mathf.Sin(phase*Mathf.PI);
                        position+=Vector3.up*(step*hop*apeScale);
                        float leftHit=0f,rightHit=0f;
                        for(int i=0;i<hits.Length;i++)
                        {
                            float weight=HitPulse(frame,hits[i]);
                            if(i%2==0)leftHit=Mathf.Max(leftHit,weight);else rightHit=Mathf.Max(rightHit,weight);
                        }
                        crush=Mathf.Max(leftHit,rightHit);
                        activeHand=leftHit>=rightHit?0:1;
                        load=Beat(frame,hits[next]-10,13);
                        turn=19f*(rightHit-leftHit)+10f*load*(next%2==0?1:-1);
                        lean=-11f*load+(next%3==0?40f:next%3==1?16f:28f)*crush+10f*step;
                        Vector3 radial=Vector3.ProjectOnPlane(position-center,Vector3.up).normalized;
                        direction=Vector3.Slerp(Vector3.Cross(Vector3.up,radial),-radial,.53f+.38f*crush);
                        float cameraSide=ShotSides[lastHit];
                        float cameraAltitude=ShotHeights[lastHit];
                        Vector3 shot=Quaternion.AngleAxis(cameraSide*35f,Vector3.up)*radial;
                        eye=Ground(center+shot*(radius+apeScale*(frame<113?5.45f:frame<177?3.55f:4.6f)))+Vector3.up*(apeScale*cameraAltitude);
                        focus=position+Vector3.up*(apeScale*1.05f);
                    }
                    if(reveal)
                    {
                        float phase=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(300,322,frame));
                        Vector3 lookout=Ground(landing+right*apeScale*1.20f+outward*apeScale*.34f);
                        position=Vector3.Lerp(marks[marks.Length-1],lookout,phase);
                        position+=Vector3.up*(Mathf.Sin(phase*Mathf.PI)*apeScale*.42f);
                        direction=Vector3.Slerp(inward,outward,phase);
                        crush=.25f*(1-phase);
                        eye=Ground(center+(outward-right*.32f).normalized*(radius+apeScale*4.8f))+Vector3.up*(apeScale*1.25f);
                        focus=landing+right*apeScale*.44f+Vector3.up*(apeScale*.93f);
                    }
                    if(punch)
                    {
                        float phase=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(335f,375f,frame));
                        position=Vector3.Lerp(Ground(landing+right*apeScale*1.20f+outward*apeScale*.34f),stop,phase);
                        position+=Vector3.up*(Mathf.Sin(phase*Mathf.PI)*apeScale*.82f);
                        eye=finalEye;
                        focus=position + Vector3.up*(apeScale*1.65f) + punchDirection*(apeScale*.35f);
                        direction=punchDirection;
                        step=Mathf.Sin(phase*Mathf.PI);
                        crush=.85f*HitPulse(frame,369);
                        lean=13f*step+11f*HitPulse(frame,377);
                    }
                    if (giant)
                    {
                        string motion = work || crush > .01f || load > .01f ? "Cut" : step > .01f ? "Run" : "Idle";
                        if (!giant.IsPlaying(motion)) giant.CrossFade(motion,.07f);
                    }
                    ape.position=position;
                    ape.rotation=Quaternion.LookRotation(direction)*Quaternion.Euler(lean,turn,Mathf.Sin(t*7f)*step*6f);
                    ape.localScale=new Vector3(apeScale*(1f+.045f*crush),apeScale*(1f-.13f*crush-.07f*load),apeScale);
                    for(int i=0;i<2;i++)
                    {
                        float side=i==0?-1f:1f;
                        float stride=Mathf.Sin(t*11f+Mathf.PI*i)*step;
                        Vector3 hip=new Vector3(side*.33f,.74f,-.06f);
                        Vector3 knee=new Vector3(side*(.43f+crush*.10f),.42f+Mathf.Max(0,stride)*.17f,.19f+stride*.32f);
                        Vector3 ankle=new Vector3(side*(.43f+crush*.11f),.16f+Mathf.Max(0,stride)*.23f,.09f+stride*.48f);
                        Limb(legs[i,0],hip,knee,.41f);
                        Limb(legs[i,1],knee,ankle,.33f);
                        legs[i,2].localPosition=ankle+Vector3.forward*.13f;
                        legs[i,2].localRotation=Quaternion.Euler(stride*22f,side*8f,0f);
                        Vector3 shoulder=new Vector3(side*.59f,1.37f,.03f);
                        Vector3 elbow=new Vector3(side*.83f, .86f + step*.11f,.18f-stride*.24f);
                        Vector3 fist=new Vector3(side*.69f,.24f+step*.26f,.42f-stride*.51f);
                        if(intro)
                        {
                            float hit=Mathf.Max(Beat(frame,i==0?24:26,6),Beat(frame,i==0?38:36,6));
                            elbow=new Vector3(side*.91f,1.03f,.30f);
                            fist=Vector3.Lerp(new Vector3(side*.81f,.89f,.61f),new Vector3(side*.24f,1.28f,.54f),hit);
                        }
                        if(work)
                        {
                            float loadArm=load*(nextHands(frame,hits,i)?1f:.40f);
                            elbow=Vector3.Lerp(elbow,new Vector3(side*.92f,1.56f,-.19f),loadArm);
                            fist=Vector3.Lerp(fist,new Vector3(side*.74f,1.96f,.28f),loadArm);
                            float hit=crush*(style==0?1f:activeHand==i?1f:.30f);
                            elbow=Vector3.Lerp(elbow,new Vector3(side*.76f,.83f,.55f),hit);
                            fist=Vector3.Lerp(fist,new Vector3(side*(style==1?1.04f:.33f),style==1?.92f:.35f,1.14f),hit);
                        }
                        if(punch && i==1)
                        {
                            float throwing=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(375f,379f,frame));
                            Vector3 target=ape.InverseTransformPoint(finalEye+(focus-finalEye).normalized*(apeScale*.53f)+right*(apeScale*.05f));
                            fist=Vector3.Lerp(Vector3.Lerp(fist,new Vector3(.78f,1.25f,-.41f),Beat(frame,370,7)),target,throwing);
                            elbow=Vector3.Lerp(elbow,Vector3.Lerp(shoulder,fist,.54f)+Vector3.right*.12f,throwing);
                        }
                        Limb(arms[i,0],shoulder,elbow,.45f);
                        Limb(arms[i,1],elbow,fist,.49f);
                        arms[i,2].localPosition=fist;
                    }
                    if(Vector3.ProjectOnPlane(eye-center,Vector3.up).magnitude < radius+1f) eye = center + Vector3.ProjectOnPlane(eye-center,Vector3.up).normalized*(radius+2f) + Vector3.up*(eye.y-center.y);
                }
                if((prevFrame<24 && frame>=24) || (prevFrame<36 && frame>=36))
                    Spray(fountain,Ground(ape.position)+Vector3.up*.2f,right,outward,apeScale*.38f,1);
                for(int i=0;i<hits.Length;i++)
                {
                    int age=frame-hits[i];
                    bool crossed = prevFrame < hits[i] && frame >= hits[i]; if (!crossed && (age < 0 || age >= 6)) continue;
                    bool inside=i==hits.Length-1;
                    Vector3 mark=marks[i];
                    Vector3 localOut=Vector3.ProjectOnPlane(mark-center,Vector3.up).normalized;
                    Vector3 cut=mark-localOut*(inside?.9f:1.05f);
                    if (crossed)
                    {
                        float cutRadius = apeScale * (inside ? .78f : .61f);
                        cuts.Enqueue(new PendingCut
                        {
                            Start = cut + Vector3.up * (inside ? apeScale * 3.8f : apeScale * 2.5f),
                            End = cut - Vector3.up,
                            Radius = cutRadius,
                            Remaining = HayBudgetPerHit,
                            StartFrame = Time.frameCount + 2
                        });
                        HitsCleared++;
                        RecoveryGiftSound.Play("rapid-sweep", mark, volume: .70f);
                    }
                    Vector3 sprayAt=mark+localOut*.80f+Vector3.up*(inside?apeScale*.78f:apeScale*.43f);
                                        if(prevFrame<hits[i]) ImpactRing(fountain,sprayAt,apeScale,i);
                    Spray(fountain,sprayAt,Vector3.Cross(Vector3.up,localOut),localOut,apeScale*(inside?1.65f:1.45f),age);
                }

                prevFrame = frame;
                yield return null;
            }
        }
        finally
        {
            restore?.Invoke();
        }
    }
    float blackGlassAge=-1f;

    static void ImpactRing(ParticleSystem system,Vector3 point,float scale,int seed)
    {
        int count=HayVisualBudget.Reserve(system,38,true);
        for(int i=0;i<count;i++)
        {
            float angle=i*6.283185f/Mathf.Max(1,count)+seed*.29f;
            Vector3 ring=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            system.Emit(new ParticleSystem.EmitParams {
                position=point+ring*scale*.34f,
                velocity=(ring*(i%3==0?4.5f:3.6f)+Vector3.up*(i%3==0?3.5f:1.6f))*scale,
                startSize3D=new Vector3(.15f,.62f,.15f)*scale,
                startLifetime=i%3==0?.48f:.33f,
                rotation3D=new Vector3(0,angle*Mathf.Rad2Deg,65f),
                startColor=i%3==0?new Color(1f,.96f,.67f):new Color(1f,.57f,.06f)
            },1);
        }
    }

    static Vector3 AroundPile(Vector3 center, Vector3 from, Vector3 to, float phase)
    {
        Vector3 a=Vector3.ProjectOnPlane(from-center,Vector3.up);
        Vector3 b=Vector3.ProjectOnPlane(to-center,Vector3.up);
        var radial=Vector3.Slerp(a.normalized,b.normalized,phase);
        var point=center+radial*Mathf.Lerp(a.magnitude,b.magnitude,phase);
        point.y=Mathf.Lerp(from.y,to.y,phase);
        return point;
    }

    static float HitPulse(int frame,int impact)
    {
        if(frame<impact) return Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(impact-7,impact,frame));
        return 1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(impact,impact+16,frame));
    }

    static bool nextHands(int frame,int[] hits,int hand)
    {
        for(int i=0;i<hits.Length;i++) if(hits[i]>=frame) return i%2==hand;
        return false;
    }

    static float Beat(int frame,int center,int width) => Mathf.Clamp01(1f-Mathf.Abs(frame-center)/(float)width);

    void OnGUI()
    {
        if (blackGlassAge < 0 || Event.current.type!=EventType.Repaint) return;
        int oldDepth=GUI.depth;
        var oldColor=GUI.color;
        var oldMatrix=GUI.matrix;
        GUI.depth=-10000;
        GUI.color=Color.black;
        GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
        float dim=1f-Mathf.SmoothStep(.06f,1f,blackGlassAge/.54f);
        Vector2 origin=new Vector2(Screen.width*.53f,Screen.height*.48f);
        var points=glassPoints;
        for(int spoke=0;spoke<17;spoke++)
        {
            float angle=(spoke+.22f*Mathf.Sin(spoke*21.2f))*Mathf.PI*2f/17f;
            points[spoke,0]=origin;
            for(int ring=1;ring<5;ring++)
            {
                float distance=Screen.height*(.035f+ring*ring*.039f)*(1f+.24f*Mathf.Sin(spoke*7.8f));
                float bent=angle+.075f*Mathf.Sin(ring*7.1f+spoke);
                points[spoke,ring]=origin+new Vector2(Mathf.Cos(bent),Mathf.Sin(bent))*distance;
                GlassLine(points[spoke,ring-1],points[spoke,ring],ring==1?2.5f:1.5f,dim,oldMatrix);
            }
        }
        for(int spoke=0;spoke<17;spoke++)
            for(int ring=1;ring<4;ring++)
                if((spoke+ring*3)%5!=0)
                    GlassLine(points[spoke,ring],points[(spoke+1)%17,ring],1.15f,dim*.77f,oldMatrix);
        for(int shard=0;shard<9;shard++)
        {
            float angle=shard*2.39996f;
            Vector2 drift=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            Vector2 start=origin+drift*Screen.height*(.14f+(shard%4)*.092f+blackGlassAge*.24f);
            Vector2 side=new Vector2(-drift.y,drift.x)*Screen.height*.018f;
            Vector2 tip=start+drift*Screen.height*.049f;
            GlassLine(start+side,tip,1.8f,dim*.86f,oldMatrix);
            GlassLine(tip,start-side,1.2f,dim*.57f,oldMatrix);
            GlassLine(start-side,start+side,1f,dim*.45f,oldMatrix);
        }
        GUI.matrix=oldMatrix;
        GUI.color=oldColor;
        GUI.depth=oldDepth;
    }

    static void GlassLine(Vector2 a,Vector2 b,float width,float alpha,Matrix4x4 matrix)
    {
        var delta=b-a;
        GUI.matrix=matrix;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,a);
        GUI.color=new Color(.87f,.94f,1f,alpha);
        GUI.DrawTexture(new Rect(a.x,a.y-width*.5f,delta.magnitude,width),Texture2D.whiteTexture);
    }


    static Vector3 Ground(Vector3 point)
    {
        if(TerrainSandService.TryGetTerrainHeight(point,out float height)) point.y=height;
        return point;
    }

    static Material Tone(Color color)
    {
        var mat = new Material(RecoveryArt.ToonSurfaceShader);
        mat.SetColor("_BaseColor",color);
        return mat;
    }

    static Transform Part(Transform root,string label,Vector3 position,Vector3 scale,Material material)
    {
        var obj=GameObject.CreatePrimitive(PrimitiveType.Sphere);
        obj.name=label;
        Destroy(obj.GetComponent<Collider>());
        obj.transform.SetParent(root,false);
        obj.transform.localPosition=position;
        obj.transform.localScale=scale;
        obj.GetComponent<Renderer>().sharedMaterial=material;
        return obj.transform;
    }

    static void Limb(Transform limb,Vector3 a,Vector3 b,float girth)
    {
        limb.localPosition=(a+b)*.5f;
        limb.localRotation=Quaternion.FromToRotation(Vector3.up,b-a);
        limb.localScale=new Vector3(girth,Vector3.Distance(a,b)+girth*.54f,girth);
    }

    static ParticleSystem StrawFountain()
    {
        var obj=new GameObject("Gorilla impact straw column");
        var system=obj.AddComponent<ParticleSystem>();
        var main=system.main;
        main.simulationSpace=ParticleSystemSimulationSpace.World;
        main.maxParticles=1100;
        main.gravityModifier=.94f;
        var emission=system.emission;
        emission.enabled=false;
        var tile=GameObject.CreatePrimitive(PrimitiveType.Cube);
        var renderer=system.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode=ParticleSystemRenderMode.Mesh;
        renderer.mesh=tile.GetComponent<MeshFilter>().sharedMesh;
        var material=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        renderer.sharedMaterial=material;
        Destroy(tile);
        system.Play();
        return system;
    }

    static void Spray(ParticleSystem system,Vector3 point,Vector3 right,Vector3 outward,float scale,int batch)
    {
        int count=HayVisualBudget.Reserve(system,batch==0?128:94,true);
        for(int i=0;i<count;i++)
        {
            float side=i%2==0?-1f:1f;
            bool pillar=i%4<2;
            var velocity=(Vector3.up*(pillar?UnityEngine.Random.Range(3.4f,5.2f):UnityEngine.Random.Range(1.0f,2.3f))
                + right*side*(pillar?UnityEngine.Random.Range(.05f,.57f):UnityEngine.Random.Range(1.5f,3.5f))
                + outward*UnityEngine.Random.Range(.6f,1.4f))*scale;
            var size=UnityEngine.Random.Range(.055f,.19f)*scale;
            system.Emit(new ParticleSystem.EmitParams {
                position=point+right*side*UnityEngine.Random.Range(.05f,.24f)*scale,velocity=velocity,
                startLifetime=UnityEngine.Random.Range(.7f,1.4f), startSize3D=new Vector3(size*.16f,size,size*.12f),
                rotation3D=UnityEngine.Random.insideUnitSphere*180f,
                angularVelocity3D=UnityEngine.Random.insideUnitSphere*170f,
                startColor=Color.Lerp(new Color(.75f,.38f,.055f),new Color(1f,.83f,.29f),UnityEngine.Random.value)
            },1);
        }
    }
}
