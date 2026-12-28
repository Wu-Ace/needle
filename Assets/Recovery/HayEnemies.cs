using System.Collections.Generic;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class HayEnemies : MonoBehaviour
{
    const float HeavyLengthFactor = 1.587401f; // cube root of four
    const float HeavySpawnChance = .025f;
    const float HeavyWalkPlayback = .15f;
    enum Phase { Approach, Feed, Aim, Charge, Recover }
    sealed class Enemy
    {
        public Transform root, body;
        public WorldHealthBar health;
        public Animation motion;
        public float[] walk, run;
        public float gaitTime, chargeLeft;
        public bool large;
        public float reactionLeft,impactAt=-10; public Quaternion baseRotation; public Vector3 tiltAxis;public SkinnedMeshRenderer[] surfaces;
        public bool dying;
        public Vector3 pushRemaining;
        public float hopHeight,hopVelocity;
        public Renderer[] visuals;
        public Material[][] original, white;
        public MaterialPropertyBlock[] overrides;
        public int resumeFrame;
        public bool frozen;
        public string pending;
        public int hp;
        public int MaxHp => large ? 240 : 30;
        public Phase phase;
        public float timer;
        public Vector3 direction;
    }
    readonly List<Enemy> enemies = new List<Enemy>();
    HaystackDirector director;
    PhysicsPlayerController player;
    int generation;
    float cooldown;

    // Enemy encounters are paused. Restore the runtime initializer to enable them.
    static void StartSystem()
    {
        DontDestroyOnLoad(new GameObject(nameof(HayEnemies), typeof(HayEnemies)));
    }

    const string Art = "HaySkeletons/";
    static readonly string[] variants = { "Minion", "Warrior", "Mage", "Rogue" };
    static readonly string[] actions = { "Walking_A", "Interact", "Idle_A", "Running_A", "Idle_B" };
    readonly Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
    void LoadActions()
    {
        if (clips.Count != 0) return;
        foreach (var source in new[] { "Rig_Medium_General", "Rig_Medium_MovementBasic" })
            foreach (var clip in Resources.LoadAll<AnimationClip>(Art + source))
                clips[clip.name] = clip;
    }

    // The supplied cycles are in-place. Reconstruct a forward root track
    // from the support foot advancing backwards through each sampled pose.
    readonly Dictionary<string,float[]> tracks = new Dictionary<string,float[]>();
    float[] Track(GameObject model, AnimationClip clip, bool heavy)
    {
        string key = model.name + clip.name;
        if (tracks.TryGetValue(key, out var cached)) return cached;
        var bones = model.GetComponentsInChildren<Transform>();
        var left = System.Array.Find(bones, b => b.name == (heavy ? "LeftFoot" : "foot.l"));
        var right = System.Array.Find(bones, b => b.name == (heavy ? "RightFoot" : "foot.r"));
        int n = Mathf.Max(2, Mathf.CeilToInt(clip.length * 60));
        var curve = new float[n+1];
        Vector3 l = default, r = default;
        for (int i=0; i<=n; i++)
        {
            clip.SampleAnimation(model, Mathf.Min(clip.length * i/n, clip.length-.00001f));
            Vector3 a=left.position, b=right.position;
            if (i>0)
            {
                Vector3 change = a.y+l.y < b.y+r.y ? a-l : b-r;
                curve[i] = curve[i-1] + Vector3.ProjectOnPlane(change,Vector3.up).magnitude;
            }
            l=a; r=b;
        }
        clip.SampleAnimation(model,0);
        return tracks[key]=curve;
    }

    static float Distance(float[] curve, float phase)
    {
        float u = Mathf.Repeat(phase,1)*(curve.Length-1);
        int i=Mathf.Min((int)u,curve.Length-2);
        return Mathf.Floor(phase)*curve[curve.Length-1]+Mathf.Lerp(curve[i],curve[i+1],u-i);
    }

    static float Step(Enemy e, bool run, float dt)
    {
        var curve=run ? e.run : e.walk;
        string action = e.large ? "A030_Casual_Walk" : actions[run ? 3 : 0];
        var state=e.motion[action];
        float old=e.gaitTime;
        e.gaitTime+=dt*(e.large ? HeavyWalkPlayback : 1f)/state.length;
        state.speed=0;
        state.normalizedTime=Mathf.Repeat(e.gaitTime,1);
        return Distance(curve,e.gaitTime)-Distance(curve,old);
    }
    void DressRunner(Enemy enemy, int index)
    {
        enemy.body = new GameObject("HitCenter").transform;
        enemy.body.SetParent(enemy.root, false);
        enemy.body.localPosition = Vector3.up;
        var model = Instantiate(Resources.Load<GameObject>(enemy.large ? "StoneSentinel/Prefabs/StoneSentinel" : Art + "Skeleton_" + variants[index % variants.Length]), enemy.root, false);
        var renderers = model.GetComponentsInChildren<Renderer>();
        var bounds = renderers[0].bounds;
        var props = new MaterialPropertyBlock();
        var atlas = Resources.Load<Texture2D>(Art + "skeleton_texture");
        props.SetTexture("_MainTex", atlas);
        props.SetTexture("_BaseMap", atlas);
        foreach (var renderer in renderers)
        {
            bounds.Encapsulate(renderer.bounds);
            if (!enemy.large) renderer.SetPropertyBlock(props);
        }
        float scale = (enemy.large ? 2f * HeavyLengthFactor : 2f) / Mathf.Max(.01f, bounds.size.y);
        model.transform.localScale *= scale;
        model.transform.localPosition += Vector3.up * ((enemy.root.position.y - bounds.min.y) * scale / enemy.root.lossyScale.y);
        var motion = model.GetComponent<Animation>();
        if (!motion) motion = model.AddComponent<Animation>();
        enemy.surfaces=model.GetComponentsInChildren<SkinnedMeshRenderer>();enemy.baseRotation=model.transform.localRotation;
        enemy.motion = motion;
        enemy.visuals=renderers;
        foreach(var reaction in new[]{"Hit_A","Hit_B","Death_A","Death_B"}){
            var clip=enemy.large?Resources.Load<AnimationClip>("StoneSentinel/Native/"+reaction):clips[reaction];
            if(clip){motion.AddClip(clip,reaction);motion[reaction].wrapMode=WrapMode.ClampForever;}
        }
        motion.cullingType = AnimationCullingType.AlwaysAnimate;
        if (enemy.large)
        {
            var walk=Resources.Load<AnimationClip>("StoneSentinel/Native/A030_Casual_Walk");
            motion.AddClip(walk,walk.name);
            motion[walk.name].wrapMode=WrapMode.Loop;
            enemy.walk=Track(model,walk,true);
            motion.Play(walk.name);
            return;
        }
        foreach (var name in actions)
        {
            if (!clips.TryGetValue(name, out var clip)) { Debug.LogError("Missing skeleton action " + name); continue; }
            motion.AddClip(clip, name);
            motion[name].wrapMode = name == "Interact" ? WrapMode.ClampForever : WrapMode.Loop;
        }
        enemy.walk=Track(model,clips[actions[0]],false);
        enemy.run=Track(model,clips[actions[3]],false);
        motion.Play(actions[0]);
    }

    void Spawn(Vector3 center, float radius)
    {
        LoadActions();
        var frame = Resources.Load<Texture2D>("EnemyHealth/EnemyHealth_Frame");
        var fill = Resources.Load<Texture2D>("EnemyHealth/EnemyHealth_Fill");
        int runner = 0;
        for (int ring = 0; ring < 5; ring++)
        for (int slot = 0; slot < 12; slot++)
        {
            float angle = slot * Mathf.PI / 6 + ring * 0.43f;
            var radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            var enemy = new Enemy { large = Random.value < HeavySpawnChance };
            enemy.hp = enemy.MaxHp;
            enemy.root = new GameObject(enemy.large ? "Heavy" : "Runner").transform;
            enemy.root.SetParent(transform);
            enemy.root.position = center + radial * (radius + 35 + ring * 8);
            enemy.root.localScale = Vector3.one * (enemy.large ? 2.1f * HeavyLengthFactor : 1);
            DressRunner(enemy, enemy.large ? 0 : runner++);
            enemy.health = new WorldHealthBar(enemy.root, Vector3.up * 2.25f, 1f, frame, fill,true);
            enemy.health.SetFraction(1f);
            enemies.Add(enemy);
        }
    }

    void Update()
    {
        var active = HaystackDirector.ActiveLocalDirector;
        if (!active || active != director || active.IsVictory || active.IsPileResetting || generation != active.GiftPileGeneration)
        {
            foreach (var enemy in enemies) Destroy(enemy.root.gameObject);
            enemies.Clear();
            director = null;
            if (!active || active.IsVictory || active.IsPileResetting) return;
            director = active;
            generation = active.GiftPileGeneration;
            Spawn(active.DomeCenterWorld, active.DomeRadius);
        }
        if (!player) player = FindFirstObjectByType<PhysicsPlayerController>();
        if (!player || Time.deltaTime <= 0) return;
        cooldown -= Time.deltaTime;
        if (player.AcceptGameplayInput
#if UNITY_EDITOR
            && !EquipmentFieldTrial.Armed(player) && director.GetEquippedTool(player.OwnerClientId)!=HayTool.Katana
#endif
            && cooldown <= 0 && Mouse.current != null && Mouse.current.leftButton.isPressed) Hit();
        for(int i=enemies.Count-1;i>=0;i--){
            var e=enemies[i];
            if(Holding(e,Time.frameCount))continue;
            Push(e,Time.deltaTime);
            if(e.reactionLeft>0 || e.dying){
                e.reactionLeft-=Time.deltaTime;
                if(e.reactionLeft>0)continue;
                if(e.dying){enemies.RemoveAt(i);Destroy(e.root.gameObject);continue;}
                var resume=e.large?(e.phase==Phase.Approach?"A030_Casual_Walk":"A000_Idle"):actions[(int)e.phase];
                e.motion.CrossFade(resume,.08f);
            }
            Tick(e,Time.deltaTime);
        }
    }

    void LateUpdate()
    {
        var camera = player ? player.ViewCamera : null;
        if (!camera) return;
        foreach (var enemy in enemies){enemy.health.Face(camera);if(enemy.frozen)continue;float age=Time.time-enemy.impactAt;
            if(!enemy.dying)enemy.motion.transform.localRotation=Quaternion.AngleAxis(8f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(age/.16f)),enemy.tiltAxis)*enemy.baseRotation;
        }
    }

#if UNITY_EDITOR
    void CaptureImpact(Enemy e){
        var go=new GameObject("Impact review");var cam=go.AddComponent<Camera>();
        var old=RenderTexture.active;var rt=RenderTexture.GetTemporary(640,360,24);
        var tex=new Texture2D(640,360,TextureFormat.RGB24,false);
        try{
            foreach(var t in e.root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=30;
            foreach(var t in feedback.GetComponentsInChildren<Transform>(true))t.gameObject.layer=30;
            foreach(var ps in feedback.GetComponentsInChildren<ParticleSystem>()){
                ps.Simulate(.11f,false,false,false);
                if(ps.particleCount==0||!ps.GetComponent<ParticleSystemRenderer>().sharedMaterial.mainTexture)throw new System.Exception("Missing impact layer "+ps.name);
            }
            cam.cullingMask=1<<30;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.53f,.62f,.69f);
            cam.transform.position=new Vector3(0,3.2f,-5.5f);cam.transform.LookAt(Vector3.up);cam.targetTexture=rt;cam.Render();
            RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,640,360),0,0);tex.Apply();
            System.IO.File.WriteAllBytes("Logs/EnemyBloodPreview.png",tex.EncodeToPNG());
            foreach(var ps in feedback.GetComponentsInChildren<ParticleSystem>())ps.Clear(false);
            foreach(var r in e.visuals)r.enabled=false;
            cam.transform.position=new Vector3(1,4,-3);cam.transform.LookAt(e.root.position);
            cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,640,360),0,0);tex.Apply();
            System.IO.File.WriteAllBytes("Logs/GroundBloodPreview.png",tex.EncodeToPNG());
            foreach(var r in e.visuals)r.enabled=true;
        }finally{cam.targetTexture=null;RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);DestroyImmediate(tex);DestroyImmediate(go);}
    }
    internal void VerifyReactions(){
        var previous=live;live=this;
        try{RunChecks();}finally{live=previous;}
    }
    void RunChecks(){
        LoadActions();var report=new List<string>();for(int u=1;u<=3;u++){int min=999,max=0;for(int i=0;i<512;i++){int n=Roll(u);min=Mathf.Min(min,n);max=Mathf.Max(max,n);}if(min<8*u||max>12*u||min==max)throw new System.Exception("damage range");report.Add("damage "+min+".."+max);}
        foreach(bool large in new[]{false,true}){
            var e=new Enemy{large=large,hp=3,root=new GameObject("Reaction check").transform};
            try{
                DressRunner(e,0);
                e.health=new WorldHealthBar(e.root,Vector3.up,1f,Resources.Load<Texture2D>("EnemyHealth/EnemyHealth_Frame"),Resources.Load<Texture2D>("EnemyHealth/EnemyHealth_Fill"));
                int count=feedback?feedback.Bursts:0;
                enemies.Add(e);if(Strike(new Ray(e.root.position+Vector3.up*100,Vector3.up),7,1,out _))throw new System.Exception("miss triggered damage");enemies.Remove(e);
                void CheckFreeze(){
                    int start=e.resumeFrame-3;
                    for(int f=0;f<3;f++)
                        if(!Holding(e,start+f)||e.motion.enabled||e.visuals[0].sharedMaterial!=flash)
                            throw new System.Exception("missing white hold at "+f);
                    if(Holding(e,start+3)||!e.motion.enabled||e.visuals[0].sharedMaterial!=e.original[0][0])
                        throw new System.Exception("failed to restore on fourth frame");
                    var block=new MaterialPropertyBlock();e.visuals[0].GetPropertyBlock(block);
                    if(!large&&!block.GetTexture("_BaseMap"))throw new System.Exception("lost skeleton atlas");
                }
                enemies.Add(e);
                var bounds=e.surfaces[0].bounds;foreach(var r in e.surfaces)bounds.Encapsulate(r.bounds);
                bool solid=false,gap=false;
                for(int y=0;y<17&&!(solid&&gap);y++)for(int x=0;x<17&&!(solid&&gap);x++){
                    var origin=new Vector3(Mathf.Lerp(bounds.min.x,bounds.max.x,(x+.5f)/17),Mathf.Lerp(bounds.min.y,bounds.max.y,(y+.5f)/17),bounds.min.z-4);
                    var ray=new Ray(origin,Vector3.forward);
                    if(Sight(ray,20,out _))solid=true;
                    else if(System.Array.Exists(e.surfaces,r=>r.bounds.IntersectRay(ray))){
                        if(Strike(ray,20,1,out _))throw new System.Exception("gap caused damage");
                        gap=true;
                    }
                }
                var high=new Ray(bounds.center+Vector3.up*(bounds.extents.y+.1f)-Vector3.forward*5,Vector3.forward);
                if(!solid||!gap||Strike(high,20,1,out _)||e.hp!=3)throw new System.Exception("silhouette check failed solid="+solid+" gap="+gap);
                report.Add("surface hit confirmed, empty bounds and above-head miss confirmed");enemies.Remove(e);
                Damage(e);var initialPosition=e.root.position;Push(e,.1f);
                if(e.root.position!=initialPosition)throw new System.Exception("moved during freeze");
                if(!large)CaptureImpact(e);CheckFreeze();Push(e,.1f);
                float pushed=e.root.position.z-initialPosition.z;
                float rise=e.root.position.y-initialPosition.y;
                if(rise<=0)throw new System.Exception("missing hop");
                for(int f=0;f<60;f++)Push(e,1f/60);
                if(Mathf.Abs(e.root.position.y-initialPosition.y)>.001f)throw new System.Exception("hop failed to land");
                report.Add("hit hop rise="+rise+" landed");
                if(pushed<=0)throw new System.Exception("missing push");report.Add("push after freeze="+pushed);
                if(e.hp!=2||e.dying||e.reactionLeft<=0||!e.motion.IsPlaying("Hit_A"))throw new System.Exception("hit failed");
                Damage(e);Damage(e);Damage(e);CheckFreeze();
                if(!feedback.HitAudioReady)throw new System.Exception("Missing enemy hit WAV");report.Add("3 hit WAVs loaded");
                if(feedback.Bursts!=count+3)throw new System.Exception("unexpected hit bursts");
                var death=e.root.GetInstanceID()%2==0?"Death_A":"Death_B";
                if(!e.dying||e.hp!=0||!e.motion.IsPlaying(death)||e.reactionLeft<e.motion[death].length)throw new System.Exception("death failed");
                var head=System.Array.Find(e.motion.GetComponentsInChildren<Transform>(),t=>t.name==(large?"Head":"head"));
                var clip=e.motion.GetClip(death);clip.SampleAnimation(e.motion.gameObject,0);var initial=head.position;clip.SampleAnimation(e.motion.gameObject,clip.length*.95f);
                float travel=Vector3.Distance(initial,head.position);if(travel<.03f)throw new System.Exception("static death skeleton");
                report.Add((large?"Sentinel":"Skeleton")+" Hit_A -> "+death+" whiteHold=3 restored=true bursts=3 (3 damage, 1 miss and 1 post-death ignored) headTravel="+travel+" removalDelay="+e.reactionLeft);
            }finally{DestroyImmediate(e.root.gameObject);}
        }
        System.IO.File.WriteAllLines("Logs/EnemyReactionCheck.txt",report);
    }
#endif
    void Hit()
    {
        var camera = player.ViewCamera;
        if (!camera) return;
        if(Strike(new Ray(camera.transform.position,camera.transform.forward),7,1,out _))cooldown=.28f;
    }

    static HayEnemies live;
    void Awake(){live=this;}
    Material flash;
    void OnDestroy(){
        if(live==this)live=null;
        if(poseMesh){if(Application.isPlaying)Destroy(poseMesh);else DestroyImmediate(poseMesh);}
        if(flash){if(Application.isPlaying)Destroy(flash);else DestroyImmediate(flash);}
    }

    void Freeze(Enemy e,int frame){
        e.resumeFrame=frame+3;
        if(e.frozen)return;
        if(!flash)flash=new Material(Shader.Find("Universal Render Pipeline/Unlit")){name="Enemy hit white"};
        if(e.original==null){
            int n=e.visuals.Length;
            e.original=new Material[n][];e.white=new Material[n][];e.overrides=new MaterialPropertyBlock[n];
            for(int i=0;i<n;i++){
                var r=e.visuals[i];e.original[i]=r.sharedMaterials;
                e.white[i]=new Material[e.original[i].Length];
                for(int j=0;j<e.white[i].Length;j++)e.white[i][j]=flash;
                e.overrides[i]=new MaterialPropertyBlock();
            }
        }
        for(int i=0;i<e.visuals.Length;i++){
            var r=e.visuals[i];r.GetPropertyBlock(e.overrides[i]);
            r.SetPropertyBlock(null);r.sharedMaterials=e.white[i];
        }
        e.motion.enabled=false;e.frozen=true;
    }

    bool Holding(Enemy e,int frame){
        if(!e.frozen)return false;
        if(frame<e.resumeFrame)return true;
        for(int i=0;i<e.visuals.Length;i++){
            var r=e.visuals[i];r.sharedMaterials=e.original[i];
            r.SetPropertyBlock(e.overrides[i].isEmpty?null:e.overrides[i]);
        }
        e.frozen=false;e.motion.enabled=true;e.impactAt=Time.time;
        if(e.pending!=null){
            var reaction=e.pending;e.pending=null;
            if(e.dying)e.motion.transform.localRotation=e.baseRotation;
            var state=e.motion[reaction];
            if(state!=null){
                state.time=0;state.speed=1;e.motion.CrossFade(reaction,.06f);
                e.reactionLeft=state.length+(e.dying?.4f:0f);
                if(e.dying && Application.isPlaying)feedback.Land(e.root.position,e.large,state.length*.88f);
            }
        }
        return false;
    }
    Mesh poseMesh;
    readonly List<Vector3> vertices=new List<Vector3>();
    readonly List<int> indices=new List<int>();
    // Keep the local direction unnormalised so t remains a world-space distance.
    bool SurfaceHit(SkinnedMeshRenderer r,Ray ray,ref float limit){
        if(!poseMesh){poseMesh=new Mesh{name="Enemy pose query"};poseMesh.MarkDynamic();}
        r.BakeMesh(poseMesh,false);poseMesh.GetVertices(vertices);
        var inverse=r.transform.worldToLocalMatrix;
        var origin=inverse.MultiplyPoint3x4(ray.origin);var direction=inverse.MultiplyVector(ray.direction);
        bool found=false;
        for(int part=0;part<poseMesh.subMeshCount;part++){
            poseMesh.GetTriangles(indices,part);
            for(int i=0;i<indices.Count;i+=3){
                var a=vertices[indices[i]];var ab=vertices[indices[i+1]]-a;var ac=vertices[indices[i+2]]-a;
                var h=Vector3.Cross(direction,ac);float det=Vector3.Dot(ab,h);
                if(Mathf.Abs(det)<1e-10f)continue;
                var s=origin-a;float u=Vector3.Dot(s,h)/det;if(u<0||u>1)continue;
                var q=Vector3.Cross(s,ab);float v=Vector3.Dot(direction,q)/det;if(v<0||u+v>1)continue;
                float t=Vector3.Dot(ac,q)/det;if(t<0||t>=limit)continue;
                limit=t;found=true;
            }
        }
        return found;
    }
    internal static void Sweep(Ray ray,float reach,HashSet<int> struck){
        if(!live)return;
        while(true){
            var e=live.FindTarget(ray,reach,out var point,struck);
            if(e==null)return;
            struck.Add(e.root.GetInstanceID());
            live.Damage(e,point,ray.direction,Roll(1));
        }
    }
    Enemy FindTarget(Ray ray,float limit,out Vector3 point,HashSet<int> struck=null){
        Enemy nearest=null;point=default;
        foreach(var e in enemies){
            if(e.dying||(struck!=null&&struck.Contains(e.root.GetInstanceID())))continue;
            foreach(var r in e.surfaces){
                if(!r || !r.enabled)continue;
                var broad=r.bounds;broad.Expand(e.large?1.4f:1f);
                if(broad.IntersectRay(ray,out float d)&&d<limit&&SurfaceHit(r,ray,ref limit)){nearest=e;point=ray.GetPoint(limit);}
            }
        }
        return nearest;
    }
    public static bool Sight(Ray ray,float limit,out Vector3 point){
        point=default;return live && live.FindTarget(ray,limit,out point)!=null;
    }
    public static bool Strike(Ray ray,float limit,int amount,out Vector3 point){
        point=default;if(!live)return false;var e=live.FindTarget(ray,limit+.015f,out point);if(e==null)return false;
        live.Damage(e,point,ray.direction,Roll(amount));return true;
    }
    // Resolve the selected actor once. A delayed visual must never select a different actor.
    internal static System.Action ReserveImpact(Ray ray,float limit,int units){
        if(!live)return null;
        var host=live;var e=host.FindTarget(ray,limit+.015f,out var point);
        if(e==null)return null;
        var local=e.root.InverseTransformPoint(point);
        return ()=>{if(host&&e.root&&!e.dying)host.Damage(e,e.root.TransformPoint(local),ray.direction,Roll(units));};
    }
    public static void Blast(Vector3 center,float radius){
        if(!live)return;
        foreach(var e in live.enemies){if(e.dying)continue;float best=radius+.01f;Vector3 p=default;
            foreach(var r in e.surfaces){var q=r.bounds.ClosestPoint(center);var d=Vector3.Distance(q,center);if(d<best){best=d;p=q;}}
            if(best<=radius)live.Damage(e,p,(e.body.position-center).normalized,Roll(3));
        }
    }
    static int Roll(int units)=>Random.Range(8*units,12*units+1);
    EnemyImpactFeedback feedback;
    void Damage(Enemy target)=>Damage(target,target.body.position,Vector3.forward,1);
    void Damage(Enemy target,Vector3 point,Vector3 direction,int amount){
        if(target.dying)return;
        amount=Mathf.Min(amount,target.hp);if(amount<=0)return;
        target.hp-=amount;
        target.health.SetFraction((float)target.hp / target.MaxHp);
        target.dying=target.hp<=0;
        if(!feedback){var fx=new GameObject("Enemy impact effects");fx.transform.SetParent(transform,false);feedback=fx.AddComponent<EnemyImpactFeedback>();}
        feedback.Emit(point,direction,target.large,target.dying,amount,target.root.GetInstanceID());
        feedback.Stain(point,target.root.position-Vector3.up*target.hopHeight,direction,target.dying);
        target.tiltAxis=target.root.InverseTransformDirection(Vector3.Cross(Vector3.up,direction).normalized);target.impactAt=Time.time;
        if(target.dying || target.reactionLeft<=0)
            target.pending=(target.dying?"Death_":"Hit_")+((target.dying?target.root.GetInstanceID():target.hp)%2==0?"A":"B");
        var away=Vector3.ProjectOnPlane(direction,Vector3.up);
        if(away.sqrMagnitude<.001f&&player)away=Vector3.ProjectOnPlane(target.root.position-player.transform.position,Vector3.up);
        float distance=(.38f+.022f*amount)*(target.large?.38f:1f);
        target.pushRemaining=Vector3.ClampMagnitude(target.pushRemaining+away.normalized*distance,target.large?.55f:1.5f);
        float peak=(target.large?.16f:.38f)*Mathf.Lerp(.9f,1.2f,Mathf.Clamp01(amount/30f));
        if(target.hopHeight<=.001f)target.hopVelocity=Mathf.Sqrt(2*16f*peak);
        Freeze(target,Time.frameCount);
    }

    static void Push(Enemy e,float dt){
        if(e.frozen)return;
        if(e.hopVelocity!=0 || e.hopHeight>0){
            float y=Mathf.Max(0,e.hopHeight+e.hopVelocity*dt-8f*dt*dt);
            e.root.position+=Vector3.up*(y-e.hopHeight);
            e.hopHeight=y;e.hopVelocity=y>0?e.hopVelocity-16f*dt:0;
        }
        if(e.pushRemaining.sqrMagnitude<.000001f)return;
        var step=e.pushRemaining*(1-Mathf.Exp(-16*dt));
        e.root.position+=step;e.pushRemaining-=step;
    }
    void Tick(Enemy enemy, float delta)
    {
        var center = director.DomeCenterWorld;
        var inward = Vector3.ProjectOnPlane(center - enemy.root.position, Vector3.up);
        var towardPlayer = Vector3.ProjectOnPlane(player.transform.position - enemy.root.position, Vector3.up);
        var facing = inward.normalized;
        enemy.timer -= delta;
        float tilt = 0;
        var previous = enemy.phase;
        switch (enemy.phase)
        {
            case Phase.Approach:
                enemy.root.position += facing * Mathf.Min(Step(enemy,false,delta), Mathf.Max(0,inward.magnitude-director.DomeRadius-(enemy.large ? 2 * HeavyLengthFactor : 1)));
                tilt = 6 * Mathf.Sin(Time.time * 7);
                if (inward.magnitude <= director.DomeRadius + (enemy.large ? 2 * HeavyLengthFactor : 1) + .01f)
                {
                    enemy.phase = Phase.Feed;
                    enemy.timer = .65f;
                }
                break;
            case Phase.Feed:
                if(inward.magnitude>director.DomeRadius+(enemy.large?2*HeavyLengthFactor:1)+.32f){enemy.phase=Phase.Approach;break;}
                tilt = 24 * Mathf.Sin(Time.time * 4);
                if (enemy.timer > 0) break;
                director.AddGiftGroundHayServer(center - facing * director.DomeRadius * .8f, enemy.large ? 4 : 2, 0, out _);
                enemy.timer = enemy.large ? 3 : .75f;
                if (!enemy.large) enemy.phase = Phase.Aim;
                break;
            case Phase.Aim:
                facing = towardPlayer.normalized;
                tilt = -25;
                if (enemy.timer > 0) break;
                enemy.direction = facing;
                enemy.phase = Phase.Charge;
                enemy.chargeLeft = towardPlayer.magnitude + 1.25f;
                break;
            case Phase.Charge:
                facing = enemy.direction;
                tilt = 30;
                var step = facing * Mathf.Min(enemy.chargeLeft,Step(enemy,true,delta));
                enemy.chargeLeft -= step.magnitude;
                enemy.root.position += step;
                var closest = facing * Mathf.Clamp(Vector3.Dot(towardPlayer,facing),0,step.magnitude);
                bool contact = (towardPlayer - closest).magnitude < 1.25f && Mathf.Abs(player.transform.position.y - enemy.root.position.y) < 2;
                if (contact) player.ServerCommandRagdollLaunch(facing * 16 + Vector3.up * 11);
                if (contact || enemy.chargeLeft <= .001f)
                {
                    enemy.phase = Phase.Recover;
                    enemy.timer = 2;
                }
                break;
            case Phase.Recover:
                if (enemy.timer <= 0) { enemy.phase = Phase.Aim; enemy.timer = .75f; }
                break;
        }
        if (facing.sqrMagnitude > 0) enemy.root.forward = facing;
        if (previous != enemy.phase)
        {
            enemy.gaitTime=0;
            enemy.motion.CrossFade(enemy.large ? "A000_Idle" : actions[(int)enemy.phase], .1f);
            if (enemy.large) enemy.motion["A000_Idle"].wrapMode=WrapMode.Loop;
        }
        if (enemy.large) enemy.body.localRotation = Quaternion.Euler(tilt,0,0);
    }
}






