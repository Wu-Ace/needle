#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

internal sealed class EquipmentFieldTrial : MonoBehaviour
{
    internal const string SessionKey = "Needle.EquipmentFieldTrial";
    private const string Root = "Assets/EquipmentProgressionPreview/Models/";
    private static readonly string[] Files = { "Pistol", "P90", "Shotgun", "Rifle", "G6_Rotary_Minigun/G6_Rotary_Minigun", "RPG" };
    internal static readonly string[] Names = { "手枪", "P90", "霰弹枪", "步枪", "加特林", "火箭炮" };
    private static readonly int[] Thresholds = { 0, 8, 24, 54, 110, 210 };
    private static readonly int[] Budgets = { 1200, 900, 5600, 3200, 3600, 24000 };
    private static readonly float[] Radii = { .8f, .72f, 1.65f, 1.05f, 1.3f, 3.5f };
    // Screen-space radii at 900p. The reticle and the random sample share this radius.
    static readonly float[] Rest={11,14,22,10,17,12}, Bloom={19,28,26,22,36,16};
    float heat,moveSpread;
    float HudScale=>Mathf.Max(.65f,Screen.height/900f);
    float Radius=>(Rest[equipped]+Bloom[equipped]*heat+9*moveSpread)*Mathf.Lerp(1,.38f,aimBlend)*HudScale;
    Ray Scatter(Ray center,Quaternion view){
        var offset=UnityEngine.Random.insideUnitCircle*Radius;
        float fov=renderedFov>0?renderedFov:player.ViewCamera.fieldOfView;
        float pixel=2*Mathf.Tan(.5f*fov*Mathf.Deg2Rad)/Mathf.Max(1,Screen.height);
        return new Ray(center.origin,center.direction+view*new Vector3(offset.x*pixel,offset.y*pixel,0));
    }
    private static readonly float[] Intervals = { .35f, .17f, .62f, .32f, .12f, 1.1f };

    private PhysicsPlayerController player;
    private HaystackDirector pile;
    private Transform mount;
    private GameObject model;
    private Material g6Material;
    private Texture2D finishTexture;
    private readonly System.Collections.Generic.List<Material> finishes = new System.Collections.Generic.List<Material>();
    private AnimationClip fire, spinUp, spinDown;
    private Transform rocket;
    Vector3 noseLocal;
    static Vector3 ProjectileAxis(Transform part){
        var mesh=part.GetComponentInChildren<MeshFilter>();if(!mesh||!mesh.sharedMesh.isReadable)return Vector3.forward;
        var pts=mesh.sharedMesh.vertices.Select(v=>part.InverseTransformPoint(mesh.transform.TransformPoint(v))).ToArray();
        var box=new Bounds(pts[0],Vector3.zero);foreach(var p in pts)box.Encapsulate(p);
        var e=box.extents;var axis=e.x>e.y&&e.x>e.z?Vector3.right:e.y>e.z?Vector3.up:Vector3.forward;
        float end=Vector3.Dot(axis,e); float hi=0,lo=0;
        foreach(var p in pts){var d=p-box.center;float t=Vector3.Dot(d,axis);float r=(d-axis*t).sqrMagnitude;if(t>end*.94f)hi=Mathf.Max(hi,r);if(t< -end*.94f)lo=Mathf.Max(lo,r);}
        return hi<lo?axis:-axis;
    }
    private Transform rotaryPivot;
    private float barrelSpeed, barrelAngle;
    private static readonly float[] ShotShake = { .65f,.42f,1.25f,.85f,.58f,1.65f };
    private Material effectMaterial;
    private static EquipmentFieldTrial current;
    private int equipped, cleared, lastRemoved;
    private int panelSelection = -1;
    private bool active = true;
    private float lastShot = -10f, triggerDownAt = -10f, triggerUpAt = -10f;
    private bool spinning;
    private float hitAt = -10f;
    private static readonly float[] Kick = { .044f, .025f, .093f, .058f, .021f, .13f };

    [InitializeOnLoadMethod]
    private static void RegisterEditorCleanup()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(SessionKey, false))
                return;
            SessionState.EraseBool(SessionKey);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(
                SessionState.GetString(SessionKey + ".PreviousScene", ""));
            SessionState.EraseString(SessionKey + ".PreviousScene");
        };
    }

    [MenuItem("Tools/Needle/进游戏试玩装备")]
    private static void StartTrial()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        SessionState.SetString(SessionKey + ".PreviousScene",
            AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
        SessionState.SetBool(SessionKey, true);
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(
            "Assets/NeedleInAHaystack/Scenes/Bootstrap.unity");
        EditorApplication.isPlaying = true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (!SessionState.GetBool(SessionKey, false))
            return;
        EnsureHost();
    }

    internal static void SelectFromGiftPanel(int index)
    {
        if (!Application.isPlaying || index < 0 || index >= Names.Length) return;
        EnsureHost();
        SessionState.SetInt(SessionKey + ".Selection", index);
        current.active = true;
        current.panelSelection = -1; current.waitRelease = true;
    }

    internal static bool TrialInstalled => current;
    internal static bool GunSelected => current && current.active;
    internal static void SelectFarmWeapon()
    {
        if (!current) return;
        current.active = false;
        current.panelSelection = SessionState.GetInt(SessionKey + ".Selection", 0);
        current.Holster();
    }

    private static void EnsureHost()
    {
        if (current) return;
        var host = new GameObject("Equipment Field Trial");
        DontDestroyOnLoad(host);
        current = host.AddComponent<EquipmentFieldTrial>();
    }

    private void Update()
    {
        var currentPile = HaystackDirector.ActiveLocalDirector;
        if (currentPile != pile)
        {
            Holster();
            pile = currentPile;
            player = null;
        }
        if (!pile || !pile.IsServer || !pile.IsSpawned)
            return;
        if (!player)
            player = FindObjectsByType<PhysicsPlayerController>(FindObjectsSortMode.None)
                .FirstOrDefault(candidate => candidate.IsOwner && candidate.IsSpawned);
        if(player && !player.GetComponent<KayKnightTrial>()) player.gameObject.AddComponent<KayKnightTrial>();
        bool usable=player && player.AcceptGameplayInput && active && model && !RecoveryGiftPanel.GridOpen && Cursor.lockState==CursorLockMode.Locked;
        float dt=Time.deltaTime;
        heat=Mathf.MoveTowards(heat,0,dt*.84f);
        var speed=player&&player.TryGetComponent<Rigidbody>(out var body)?body.linearVelocity.magnitude:0;
        moveSpread=Mathf.MoveTowards(moveSpread,Mathf.Clamp01(speed/9f),dt*5f);
        aimBlend=Mathf.MoveTowards(aimBlend,usable && Mouse.current?.rightButton.isPressed==true?1f:0f,dt*6f);
        muzzleLift=Mathf.SmoothDamp(muzzleLift,0f,ref liftVelocity,.15f,Mathf.Infinity,dt);
        var keyboard = Keyboard.current;
        if (!player || !player.ViewCamera || !player.AcceptGameplayInput || keyboard == null)
            return;

        if (keyboard.backquoteKey.wasPressedThisFrame)
        {
            active = !active;
            if (!active)
                Holster();
        }
        int direct = -1;
        int selected = Mathf.Clamp(SessionState.GetInt(SessionKey + ".Selection", 0), 0, Names.Length - 1);
        if (selected != panelSelection)
        {
            panelSelection = selected;
            direct = selected;
        }
        if (direct >= 0)
            active = true;
        if (!active)
            return;

        int available = Array.FindLastIndex(Thresholds, limit => limit <= cleared) + 1;
        int shift = (keyboard.rightBracketKey.wasPressedThisFrame ? 1 : 0) -
            (keyboard.leftBracketKey.wasPressedThisFrame ? 1 : 0);
        if (direct >= 0 || (shift != 0 && (available > 1 || equipped >= available)))
        {
            equipped = direct >= 0 ? direct : equipped >= available ? (shift > 0 ? 0 : available - 1) : (equipped + shift + available) % available;
            Holster();
            panelSelection = equipped;
            SessionState.SetInt(SessionKey + ".Selection", equipped);
            GameplayEventSfx.PlayWorld(GameplaySfxEvent.HotbarSwitch, player.ViewCamera.transform.position);
        }
        if (!mount)
            Equip();
        if (!model)
            return;

        var trigger = Mouse.current?.leftButton;
        if (trigger == null || RecoveryGiftPanel.GridOpen || Cursor.lockState != CursorLockMode.Locked) { waitRelease = true; burstHeld = false; return; }
        if (!trigger.isPressed) waitRelease = false;
        bool held = trigger.isPressed && !waitRelease;
        if (held && !burstHeld) burstStart=Time.time;
        burstHeld=held;
        float now = Time.time;
        if (equipped == 4 && held != spinning)
        {
            spinning = held;
            if (held)
                triggerDownAt = now;
            else
                triggerUpAt = now;
        }
        if (held && now >= lastShot + Intervals[equipped] && (equipped != 4 || now >= triggerDownAt + .3f))
            Shoot();
        Animate(now);
    }

    private void Equip()
    {
        LoadMotions();
        var mole = player.GetComponentInChildren<NativeMolePlayer>(true);
        if (!mole || !mole.TrialPaw) return;
        string assetPath = Root + Files[equipped] + ".fbx";
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (!asset)
            return;
        var clips = AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<AnimationClip>()
            .Where(clip => !clip.name.StartsWith("__preview__", StringComparison.Ordinal)).ToArray();
        fire = FindClip(clips, "fire");
        spinUp = FindClip(clips, "spinup");
        spinDown = FindClip(clips, "spindown");
        mount = new GameObject("Equipped " + Files[equipped]).transform;
        var knight=player.GetComponent<KayKnightTrial>();
        gripPaw = knight && knight.Hand ? knight.Hand : mole.TrialPaw;
        mount.SetParent(transform,false);
        mount.localPosition = Vector3.zero;
        model = FitModel(asset,mount,equipped);
        var renderers=model.GetComponentsInChildren<Renderer>();
        if (equipped == 4)
        {
            var cluster = renderers.FirstOrDefault(r => r.name.IndexOf("Barrel_Cluster",StringComparison.OrdinalIgnoreCase)>=0);
            if(cluster && !cluster.GetComponent<SkinnedMeshRenderer>()){
                rotaryPivot=new GameObject("Visible barrel rotation").transform;
                rotaryPivot.SetParent(cluster.transform.parent,false);
                rotaryPivot.rotation=mount.rotation;
                rotaryPivot.position=cluster.bounds.center;
                cluster.transform.SetParent(rotaryPivot,true);
            }
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader)
            {
                g6Material = new Material(shader);
                g6Material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(
                    Root + "G6_Rotary_Minigun/textures/gatling_minigun_baseColor.png");
                foreach (var renderer in renderers)
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => g6Material).ToArray();
            }
        }
        ApplyMissingTextures(renderers);
        rocket = equipped == 5 ? model.GetComponentsInChildren<Transform>().FirstOrDefault(
            part => part.name.Equals("RPG_Projetile", StringComparison.OrdinalIgnoreCase)) : null;
        if(rocket){
            noseLocal=ProjectileAxis(rocket);
            var shell=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            shell.color=new Color(.29f,.39f,.13f);shell.SetFloat("_Smoothness",.27f);finishes.Add(shell);
            foreach(var r in rocket.GetComponentsInChildren<Renderer>(true))r.sharedMaterials=r.sharedMaterials.Select(_=>shell).ToArray();
        }
        foreach (var collider in model.GetComponentsInChildren<Collider>())
            collider.enabled = false;
    }

    private void ApplyMissingTextures(Renderer[] renderers)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (!shader) return;
        foreach (var renderer in renderers)
        {
            var slots = renderer.sharedMaterials;
            for (int i = 0; i < slots.Length; ++i)
            {
                var source = slots[i];
                if (source && source.mainTexture) continue;
                if (!finishTexture)
                {
                    finishTexture = new Texture2D(64, 64, TextureFormat.RGBA32, true);
                    var rng = new System.Random(170 + equipped);
                    var pixels = new Color32[4096];
                    for (int j = 0; j < pixels.Length; ++j)
                    {
                        byte v = (byte)(185 + rng.Next(40) + ((j / 64) % 8 == 0 ? 14 : 0));
                        pixels[j] = new Color32(v, v, v, 255);
                    }
                    finishTexture.SetPixels32(pixels);
                    finishTexture.Apply(true, true);
                }
                var mat = new Material(shader);
                mat.mainTexture = finishTexture;
                var tint = source && source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") :
                    source && source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white;
                mat.color = tint.grayscale > .85f ? (equipped == 5 ? new Color(.32f,.37f,.21f) : new Color(.28f,.31f,.34f)) : tint;
                finishes.Add(mat);
                slots[i] = mat;
            }
            renderer.sharedMaterials = slots;
        }
    }

    private static AnimationClip FindClip(AnimationClip[] clips, string hint) =>
        clips.FirstOrDefault(clip => clip.name.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0);

    internal static bool TryGetGrip(PhysicsPlayerController owner, bool left, out Vector3 position)
    {
        position = default;
        return false;
    }

    private GameObject motionRig;
    private Transform srcRight, srcLeft, handRight, handLeft, hips;
    private AnimationClip[] kayClips;
    private float burstStart;
    private bool burstHeld;
    private const string MotionPath = "Assets/EquipmentProgressionPreview/KayKit/Rig_Medium_CombatRanged.fbx";
    private void LoadMotions()
    {
        if (motionRig) return;
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(MotionPath);
        if (!asset) return;
        motionRig = Instantiate(asset,transform,false);
        motionRig.hideFlags = HideFlags.HideAndDontSave;
        foreach(var renderer in motionRig.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
        foreach(var animator in motionRig.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
        var nodes = motionRig.GetComponentsInChildren<Transform>(true);
        Transform Bone(string name) => nodes.FirstOrDefault(t => t.name.Replace("_",".").Equals(name,StringComparison.OrdinalIgnoreCase));
        srcRight=Bone("upperarm.r"); srcLeft=Bone("upperarm.l");
        handRight=Bone("hand.r"); handLeft=Bone("hand.l"); hips=Bone("hips");
        string[] joints={"hips","chest","head","hand.l","hand.r","upperleg.l","foot.l","upperleg.r","foot.r","root"};
        drivers=joints.Select(Bone).ToArray();
        if(drivers.All(t=>t) && srcRight && srcLeft){
            var side=(srcRight.position-srcLeft.position).normalized;
            var up=(srcRight.position+srcLeft.position)*.5f-hips.position;
            calibration=Quaternion.Inverse(Quaternion.LookRotation(Vector3.Cross(side,up),up));
            bindRot=drivers.Select(t=>t.rotation).ToArray();
            bindPos=drivers.Select(t=>t.position).ToArray();
            hipHeight=Mathf.Max(.001f,Vector3.Distance(hips.position,(drivers[6].position+drivers[8].position)*.5f));
        }
        kayClips = AssetDatabase.LoadAllAssetsAtPath(MotionPath).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__")).ToArray();
    }

    internal static bool KayPose(out Vector3 right,out Vector3 left)
    {
        var c=current;
        right=left=default;
        if (!c.srcRight || !c.srcLeft || !c.handRight || !c.handLeft || !c.hips) return false;
        string prefix = c.equipped == 0 ? "Ranged_1H_" : "Ranged_2H_";
        bool auto = c.equipped == 1 || c.equipped == 3 || c.equipped == 4;
        AnimationClip Clip(string action) => c.kayClips.FirstOrDefault(k=>k.name.EndsWith(prefix+action,StringComparison.OrdinalIgnoreCase));
        var shot=Clip("Shoot");
        bool loop=auto && c.burstHeld && c.lastShot>=c.burstStart;
        float age=Time.time-c.lastShot;
        var clip=loop ? Clip("Shooting") : shot && age<shot.length ? shot : Clip("Aiming");
        if (!clip || clip.length<=0) return false;
        clip.SampleAnimation(c.motionRig,loop ? Mathf.Repeat(Time.time-c.burstStart,clip.length) : clip==shot ? Mathf.Clamp(age,0,clip.length) : 0f);
        var across = (c.srcRight.position-c.srcLeft.position).normalized;
        var up = (c.srcRight.position+c.srcLeft.position)*.5f-c.hips.position;
        var forward=Vector3.Cross(across,up).normalized;
        if (forward.sqrMagnitude<.5f) return false;
        var basis=Quaternion.Inverse(Quaternion.LookRotation(forward,Vector3.Cross(forward,across)));
        SampledMotion=AssetDatabase.GetAssetPath(clip)+"#"+clip.name;
        right=basis*(c.handRight.position-c.srcRight.position).normalized;
        left=basis*(c.handLeft.position-c.srcLeft.position).normalized;
        return true;
    }
    Transform[] drivers;
    Quaternion[] bindRot;
    Vector3[] bindPos;
    Quaternion calibration;
    float hipHeight;
    internal static string FullBodyClip;
    internal static bool DriveBody(Transform basis,Transform[] b,Vector3[] rest,bool preserveStride){
        var c=current;
        if(c.bindRot==null)return false;
        Quaternion Delta(int i)=>c.calibration*(c.drivers[i].rotation*Quaternion.Inverse(c.bindRot[i]))*Quaternion.Inverse(c.calibration);
        if(!preserveStride){
            b[0].localRotation=Delta(0);
            b[0].localPosition=rest[0]+c.calibration*(c.hips.position-c.bindPos[0])*(.28f/c.hipHeight);
        }
        b[1].rotation=basis.rotation*Delta(1);
        b[2].rotation=basis.rotation*Delta(2);
        void Leg(int upper,int foot,int bone){
            Vector3 src=c.calibration*(c.drivers[foot].position-c.drivers[upper].position);
            Vector3 bind=c.calibration*(c.bindPos[foot]-c.bindPos[upper]);
            var rot=Delta(upper);
            b[bone].rotation=basis.rotation*Quaternion.FromToRotation(rot*bind,src)*rot;
        }
        if(!preserveStride){Leg(5,6,8);Leg(7,8,9);}
        FullBodyClip=SampledMotion;
        return true;
    }
    internal static void DriveWrists(Transform basis,Transform[] b){
        var c=current;if(c.bindRot==null)return;
        for(int k=3;k<=4;k++)b[k==3?5:7].rotation=basis.rotation*c.calibration*(c.drivers[k].rotation*Quaternion.Inverse(c.bindRot[k]))*Quaternion.Inverse(c.calibration);
    }
    private bool waitRelease;
    private static readonly float[] Lengths = { .78f,1.08f,1.40f,1.50f,1.95f,2.00f };
    internal static bool Armed(PhysicsPlayerController owner) => current && current.active && current.player == owner && current.model;
    float aimBlend,muzzleLift,liftVelocity;
    internal static float AimBlend => current ? current.aimBlend : 0;
    internal static float Lift => current ? current.muzzleLift : 0;
    internal static Quaternion GunView(Quaternion baseView)=>baseView*Quaternion.Euler(-Lift,0,0);
    internal static Vector3 ShoulderEye(PhysicsPlayerController owner, Quaternion aim) => owner.CameraPivot.position + aim*(owner.TryGetComponent<KayKnightTrial>(out var k)?k.CameraMotion:Vector3.zero) + aim * Vector3.Lerp(new Vector3(1.05f,.32f,-2.75f),new Vector3(.72f,.24f,-1.85f),AimBlend);
    internal static float Recoil => current ? Mathf.Sin(Mathf.PI * Mathf.Clamp01((Time.time-current.lastShot)/.14f)) * Kick[current.equipped] : 0f;
    // Coordinates measured on the upright, centered Unity mesh at its fitted size.
    // RPG art faces local -Z. Offset its hand anchor to move the visible prop forward and up.
    static readonly Vector3[] Grip = {new(.24f,-.10f,0),new(0,-.10f,-.08f),new(0,-.055f,.24f),new(0,-.055f,.22f),new(.06f,.06f,.55f),new(.002f,-.185f,.14f)};
    static readonly Vector3[] Support = {new(.19f,-.15f,0),new(0,-.07f,-.28f),new(0,.025f,-.26f),new(0,.02f,-.21f),new(.06f,.24f,.17f),new(.002f,-.015f,-.34f)};
    static readonly Vector3[] Tip = {new(-.39f,.216f,0),new(.001f,.009f,-.54f),new(-.001f,.114f,-.70f),new(0,.094f,-.75f),new(.062f,.112f,-.975f),new(.002f,.042f,-.398f)};
    Transform gripPaw;
    internal static string SampledMotion;
    internal static float ShotAngle, GripError, FlashError;
    internal static Vector3 SupportPoint => current.mount.TransformPoint(Support[current.equipped]);
    Vector3 Bore => equipped==0 ? Vector3.left : Vector3.back;
    static Ray renderedCrosshair;static float renderedFov;static Quaternion renderedRotation;
    static int renderedFrame=-10;
    internal static void RecordCrosshair(Camera camera){
        renderedCrosshair=camera.ViewportPointToRay(new Vector3(.5f,.5f,0));
        renderedFrame=Time.frameCount;renderedFov=camera.fieldOfView;renderedRotation=camera.transform.rotation;
    }
    Vector3 Target(Quaternion aim)=>Target(new Ray(ShoulderEye(player,aim),aim*Vector3.forward));
    // The heightfield marches in fixed increments and must stop outside the farm.
    static float HayExtent(HaystackDirector farm,Ray ray){
        var hay=farm.PhysicsHay;
        return hay!=null?Vector3.Distance(ray.origin,hay.Center)+hay.Width*.4f+32f:Vector3.Distance(ray.origin,farm.DomeCenterWorld)+farm.DomeRadius*4+32;
    }
    Vector3 Target(Ray ray){
        float extent=HayExtent(pile,ray);Vector3 hit=default;
        bool hay=pile.PhysicsHay!=null&&pile.PhysicsHay.Raycast(ray,extent,out hit);
        if(HayEnemies.Sight(ray,hay?Vector3.Distance(ray.origin,hit):float.PositiveInfinity,out var enemy))return enemy;
        return hay?hit:ray.GetPoint(Mathf.Max(extent,player.ViewCamera.farClipPlane));
    }
    void Align(Vector3 hand,Quaternion aim,Vector3 target){
        var correction=Quaternion.Inverse(Quaternion.LookRotation(Bore,Vector3.up));
        var rot=aim*correction;
        for(int i=0;i<5;i++){
            var tip=hand+rot*(Tip[equipped]-Grip[equipped]);
            rot=Quaternion.LookRotation((target-tip).normalized,aim*Vector3.up)*correction;
        }
        mount.SetPositionAndRotation(hand-rot*Grip[equipped],rot);
    }
    internal static Vector3 GripPoint => current.mount.TransformPoint(Grip[current.equipped]);
    static readonly Vector3[] Seats={Grip[0],new(0,-.055f,.54f),new(0,-.054f,.70f),new(0,-.054f,.75f),Grip[4],new(0,-.015f,.18f)};
    static readonly Vector3[] Carry={new(.015f,-.06f,.36f),new(-.055f,.015f,.065f),new(-.055f,.02f,.06f),new(-.055f,.018f,.055f),new(.12f,-.30f,.12f),new(.045f,.11f,.055f)};
    internal static float SeatError, LeftError;
    internal static bool SideReview;
    internal static void PlaceAtShoulder(Vector3 shoulder,Vector3 other,Quaternion aim){
        var c=current;var rot=aim*Quaternion.Inverse(Quaternion.LookRotation(c.Bore,Vector3.up));
        var socket=Seats[c.equipped]; var desired=shoulder+aim*(Carry[c.equipped]-Vector3.forward*Recoil);
        var target=c.Target(aim);
        for(int k=0;k<4;k++){
            var dir=target-(desired+rot*(Tip[c.equipped]-socket));
            rot=Quaternion.LookRotation(dir,aim*Vector3.up)*Quaternion.Inverse(Quaternion.LookRotation(c.Bore,Vector3.up));
        }
        float recoilAge=Time.time-c.lastShot;
        if(recoilAge>=0f && recoilAge<.18f)
        {
            var recoilStrength=Kick[c.equipped]*Mathf.Lerp(1f,.58f,c.aimBlend)*Mathf.Pow(1f-recoilAge/.18f,2f)*Mathf.Clamp01(recoilAge/.02f);
            var recoilPhase=Time.time*35f;
            var recoilSway=Mathf.PerlinNoise(recoilPhase,13.4f)*2f-1f;
            var recoilRoll=Mathf.PerlinNoise(recoilPhase,47.6f)*2f-1f;
            desired+=aim*(new Vector3(.08f*recoilSway,.12f,0f)*recoilStrength);
            var recoilTilt=Quaternion.Euler(-recoilStrength*32f,12f*recoilSway*recoilStrength,16f*recoilRoll*recoilStrength);
            rot=aim*recoilTilt*Quaternion.Inverse(aim)*rot;
        }
        c.mount.SetPositionAndRotation(desired-rot*socket,rot);
        SeatError=Vector3.Distance(desired,c.mount.TransformPoint(socket));
    }

    internal static bool KnightGun(PhysicsPlayerController owner,Transform hand,out string name,out float sample){
        name=null;sample=0;if(!Armed(owner)||!hand)return false;
        var c=current;c.gripPaw=hand;
        var aim=GunView(owner.ViewCamera.transform.rotation);c.Align(hand.position,aim,c.Target(aim));
        var auto=c.equipped==1||c.equipped==3||c.equipped==4;
        var age=Time.time-c.lastShot;bool loop=auto&&c.burstHeld&&c.lastShot>=c.burstStart;
        if(c.equipped==4){
            // Keep the heavy prop on one carry pose instead of cycling the rifle raise.
            name="Ranged_2H_Aiming";sample=.5f;return true;
        }
        if(c.equipped==0){
            // KayKit 1H_Shooting contains four .4-second raised-pistol recoil cycles.
            bool firing=age>=0f && age<Intervals[0];
            name=firing?"Ranged_1H_Shooting":"Ranged_1H_Aiming";
            sample=firing?age*(.4f/Intervals[0]):.5f;
            return true;
        }
        var prefix=c.equipped==0?"Ranged_1H_":"Ranged_2H_";
        var shot=c.kayClips.FirstOrDefault(x=>x.name.EndsWith(prefix+"Shoot"));
        name=prefix+(loop?"Shooting":shot&&age<shot.length?"Shoot":"Aiming");
        sample=loop?Time.time-c.burstStart:name.EndsWith("Shoot")?age:.5f;
        return true;
    }
    ArcadeShotArt art;
    readonly RaycastHit[] scenery=new RaycastHit[48];
    bool Scenery(Ray ray,ref Vector3 end){
        float limit=Vector3.Distance(ray.origin,end);bool found=false;
        int count=Physics.RaycastNonAlloc(ray,scenery,limit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        for(int i=0;i<count;i++){
            var h=scenery[i];
            if(h.distance>=limit||h.rigidbody||h.transform.IsChildOf(player.transform)||h.transform.IsChildOf(transform))continue;
            limit=h.distance;end=h.point;found=true;
        }
        return found;
    }
    internal int ShotsFired {get;private set;}
    private void Shoot()
    {
        ShotsFired++;
        int weapon = equipped;
        lastShot = Time.time;
        Camera view = player.ViewCamera;
        var aim=GunView(view.transform.rotation);
        Ray ray=new Ray(ShoulderEye(player,aim),aim*Vector3.forward);
        bool rendered=!SideReview&&Time.frameCount-renderedFrame<=1;
        var sightRay=Scatter(rendered?renderedCrosshair:ray,rendered?renderedRotation:aim);
        heat=Mathf.Min(1,heat+.28f+Intervals[weapon]*.5f);
        Vector3 target=Target(sightRay);
        bool surface=Scenery(sightRay,ref target);
        Align(gripPaw.position,aim,target);
        Vector3 muzzle=mount.TransformPoint(Tip[weapon]);
        ShotAngle=Vector3.Angle(mount.rotation*Bore,target-muzzle);
        GripError=Vector3.Distance(gripPaw.position,mount.TransformPoint(Grip[weapon]));
        ray=new Ray(muzzle,(target-muzzle).normalized);

        muzzleLift=Mathf.Min(6f,muzzleLift+Kick[weapon]*24f*Mathf.Lerp(1f,.58f,aimBlend));
        liftVelocity=0;
        GameplayCameraShake.Gunshot(ShoulderEye(player,aim), 12f, ShotShake[weapon]*Mathf.Lerp(1f,.72f,aimBlend), weapon == 5 ? .24f : .12f);
        var gunshot=weapon<5?AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/EquipmentProgressionPreview/Audio/universfield-powerful-pistol-gunshot-636239.mp3"):null;
        if(gunshot){var obj=new GameObject("Gunshot");obj.transform.position=muzzle;var src=obj.AddComponent<AudioSource>();src.spatialBlend=.8f;src.minDistance=3f;src.pitch=new[]{1f,1.25f,.79f,.93f,1.18f}[weapon];src.PlayOneShot(gunshot,weapon==4?.23f:.55f);Destroy(obj,gunshot.length/src.pitch+.1f);}
        else GameplayEventSfx.PlayWorld(weapon == 5 ? GameplaySfxEvent.RocketLauncherFire : GameplaySfxEvent.ExplosiveLight,
            muzzle, pitchScale: weapon == 1 ? 1.42f : weapon == 2 ? .8f : weapon == 4 ? 1.15f : 1f,
            volumeScale: weapon == 5 ? .68f : weapon == 4 ? .25f : .42f);

        if(!art)art=gameObject.AddComponent<ArcadeShotArt>();
        art.Vent(muzzle,ray.direction,weapon);
        Flash(muzzle, weapon == 5 ? .22f : weapon == 2 ? .16f : .095f);
        if (weapon == 5)
        {
            StartCoroutine(FlyRocket(pile, sightRay, muzzle, target));
            return;
        }
        StartCoroutine(EjectCase(weapon,aim));
        var damage=HayEnemies.ReserveImpact(sightRay,Vector3.Distance(sightRay.origin,target),weapon==2?2:1);
        StartCoroutine(Travel(pile,sightRay,muzzle,target,weapon,surface,damage));
    }

    IEnumerator Travel(HaystackDirector farm,Ray ray,Vector3 start,Vector3 end,int slot,bool surface,Action damage){
        float distance=Vector3.Distance(start,end);
        var direction=(end-start).normalized;
        var trail=art.BeginTrail(start,slot);
        float speed=Mathf.Max(105f,distance/.65f);
        for(float d=0;d<distance;d+=Time.deltaTime*speed){
            if(!farm||pile!=farm){art.EndTrail(trail,trail.transform.position);yield break;}
            art.MoveTrail(trail,start+direction*d);
            yield return null;
        }
        art.EndTrail(trail,end);
        if(!farm||pile!=farm)yield break;
        if(damage!=null)damage();
        else if(Impact(farm,ray,slot,out var contact,Vector3.Distance(ray.origin,end)+.12f))end=contact;
        else if(!surface)yield break;
        art.Burst(end,direction,slot);
    }

    private IEnumerator EjectCase(int weapon,Quaternion aim)
    {
        var shell=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        shell.name="Spent case";
        shell.GetComponent<Collider>().enabled=false;
        Destroy(shell,1.65f);
        float size=weapon==2?.043f:.028f;
        shell.transform.localScale=new Vector3(size,size*.95f,size);
        Vector3 pos=mount.TransformPoint(Grip[weapon])+aim*new Vector3(.08f,.105f,.10f);
        shell.transform.SetPositionAndRotation(pos,aim);
        var tint=new MaterialPropertyBlock();
        var color=weapon==2?new Color(.84f,.13f,.08f):new Color(1f,.72f,.23f);
        tint.SetColor("_BaseColor",color);tint.SetColor("_Color",color);
        shell.GetComponent<Renderer>().SetPropertyBlock(tint);
        Vector3 v=aim*new Vector3(UnityEngine.Random.Range(1.3f,2.2f),1.55f,-.35f);
        bool settled=false,bounced=false;
        for(float age=0;age<1.6f && shell;age+=Time.deltaTime){
            float dt=Time.deltaTime;
            if(!settled){
                v+=Physics.gravity*dt;
                Vector3 delta=v*dt;
                if(v.y<0 && Physics.Raycast(pos,delta.normalized,out var hit,delta.magnitude+.012f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)){
                    pos=hit.point+hit.normal*.018f;
                    v=Vector3.Reflect(v,hit.normal)*.28f;
                    settled=bounced;bounced=true;
                }else pos+=delta;
                shell.transform.position=pos;
                shell.transform.Rotate(430f*dt,180f*dt,240f*dt);
            }
            yield return null;
        }
        if(shell)Destroy(shell);
    }

    private IEnumerator FlyRocket(HaystackDirector originalPile, Ray ray, Vector3 muzzle, Vector3 target)
    {
        GameObject projectile = rocket ? Instantiate(rocket.gameObject) : null;
        if (projectile)
        {
            projectile.transform.localScale = rocket.lossyScale;
            projectile.transform.rotation=Quaternion.FromToRotation(rocket.TransformDirection(noseLocal),(target-muzzle).normalized)*rocket.rotation;
            projectile.transform.position=muzzle;projectile.SetActive(true);
        }

        float duration = Mathf.Clamp(Vector3.Distance(muzzle, target) / 36f, .1f, .9f);
        float elapsed = 0f;
        Vector3 flightDirection=(target-muzzle).normalized;
        while (elapsed < duration && pile == originalPile)
        {

            elapsed += Time.deltaTime;
            Vector3 point = Vector3.Lerp(muzzle, target, elapsed / duration);
            if (projectile)
                projectile.transform.position = point;
            art.Flight(point-flightDirection*.16f,flightDirection,Vector3.Distance(point,muzzle),5);
            yield return null;
        }
        if (projectile)
            Destroy(projectile);
        if (pile != originalPile || !originalPile)
            yield break;
        HayEnemies.Blast(target,3.2f);
        Impact(originalPile,ray,5,out _,Vector3.Distance(ray.origin,target)+.1f);
        art.Burst(target,flightDirection,5);
        ExplosionFlashPresentation.PlayAirstrikeAccent(target, 3.3f);
        GameplayEventSfx.PlayWorld(GameplaySfxEvent.Explosion, target, volumeScale: .67f);
    }

    private bool Impact(HaystackDirector targetPile, Ray ray, int weapon, out Vector3 contact,float limit=float.PositiveInfinity)
    {
        lastRemoved = targetPile.BurnHarvestPatch(ray, Budgets[weapon], out contact, Radii[weapon],
            weapon == 5 ? 4.5f : 1.65f, Mathf.Min(limit,HayExtent(targetPile,ray)));
        if (lastRemoved <= 0)
            return false;
        cleared += Mathf.Max(1,Mathf.RoundToInt(lastRemoved/500f));
        hitAt = Time.time;
        RecoveryHayCountHud.RecordPlayerRemoval(targetPile, lastRemoved);
        HayPullFeel.RapidSpray(player,contact,1,weapon==5?10:6);
        HayPullFeel.RapidSpray(player,contact,-1,weapon==5?10:6);
        GameplayEventSfx.PlayWorld(GameplaySfxEvent.ToolHayContact, contact, volumeScale: .48f);
        return true;
    }

    static readonly string[] sheets={"muzzle_flash_rifle_loop","muzzle_flash_rifle_loop","muzzle_flash_shotgun","muzzle_flash_rifle_loop","minigun_fire_loop","muzzle_flash_cannon"};
    readonly System.Collections.Generic.Dictionary<string,Sprite[]> flames=new();
    IEnumerator Flame(Transform socket,int slot,float size){
        string sheet=sheets[slot];
        if(!flames.TryGetValue(sheet,out var frames)){
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/EquipmentProgressionPreview/"+sheet+"_sheet_2048.png");if(!tex)yield break;
            frames=flames[sheet]=new Sprite[64];int w=tex.width/8;
            for(int i=0;i<64;i++)frames[i]=Sprite.Create(tex,new Rect(i%8*w,(7-i/8)*w,w,w),new Vector2(.055f,.5f),w,0,SpriteMeshType.FullRect);
        }
        var go=new GameObject("Animated muzzle flame");var sr=go.AddComponent<SpriteRenderer>();
        float duration=slot==5||slot==2?.24f:.12f;Destroy(go,duration+.1f);
        go.transform.SetParent(socket,false);go.transform.localScale=Vector3.one*size*13.2f;
        Vector3 localTip=Tip[slot],axis=slot==0?Vector3.left:Vector3.back;
        for(float t=0;t<duration&&socket&&go;t+=Time.deltaTime){
            var x=socket.TransformDirection(axis);var eye=player.ViewCamera.transform;
            var side=Vector3.ProjectOnPlane(x,eye.forward);
            if(side.sqrMagnitude<.01f)side=eye.right*.1f;
            if(!SideReview)x=Vector3.Slerp(x,side.normalized,.42f);
            var y=Vector3.ProjectOnPlane(eye.up,x).normalized;
            go.transform.SetPositionAndRotation(socket.TransformPoint(localTip),Quaternion.LookRotation(Vector3.Cross(x,y),y));
            int frame=(int)(t/duration*(slot==5||slot==2?24:8));sr.sprite=frames[slot==2?Mathf.Max(1,frame):frame];yield return null;
        }
        if(go)Destroy(go);
    }
    private void Flash(Vector3 muzzle, float size)
    {
        StartCoroutine(Flame(mount,equipped,size));
        var lightObject = new GameObject("Weapon muzzle flash");
        lightObject.transform.position = muzzle;
        FlashError=Vector3.Distance(lightObject.transform.position,mount.TransformPoint(Tip[equipped]));
        var light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, .58f, .2f);
        light.intensity = size * 21f;
        light.range = 2f + size * 15f;
        Destroy(lightObject, .055f);
        Beam(muzzle,
            muzzle + mount.rotation*Bore * size, size, .05f, new Color(1, .62f, .14f));
    }

    private void Beam(Vector3 from, Vector3 to, float width, float seconds, Color color)
    {
        if (!effectMaterial)
        {
            var shader = Shader.Find("Sprites/Default");
            if (!shader)
                return;
            effectMaterial = new Material(shader);
        }
        var line = new GameObject("Weapon effect").AddComponent<LineRenderer>();
        line.sharedMaterial = effectMaterial;
        line.startColor = color;
        line.endColor = new Color(color.r, color.g, color.b, 0f);
        line.startWidth = width;
        line.endWidth = 0f;
        line.positionCount = 2;
        line.SetPosition(0, from);
        line.SetPosition(1, to);
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Destroy(line.gameObject, seconds);
    }

    private void Animate(float now)
    {
        float shotAge = now - lastShot;
        float spinAge = now - triggerDownAt;
        float stopAge = now - triggerUpAt;
        var clip = fire;
        float sample = shotAge < Intervals[equipped] ? shotAge : 0f;
        if (equipped == 4)
        {
            if (spinning && spinAge < .3f && spinUp)
            {
                clip = spinUp;
                sample = spinAge / .3f * clip.length;
            }
            else if (spinning && fire && fire.length > 0)
                sample = Mathf.Repeat(Mathf.Max(0f, spinAge - .3f), fire.length);
            else if (stopAge < .35f && spinDown)
            {
                clip = spinDown;
                sample = stopAge / .35f * clip.length;
            }
        }
        if (clip && equipped!=4)
            clip.SampleAnimation(model, Mathf.Clamp(sample, 0f, clip.length));
        if(rotaryPivot){
            barrelSpeed=Mathf.MoveTowards(barrelSpeed,spinning?750f:0f,Time.deltaTime*(spinning?2500f:1800f));
            barrelAngle=Mathf.Repeat(barrelAngle+barrelSpeed*Time.deltaTime,360f);
            rotaryPivot.rotation=mount.rotation*Quaternion.AngleAxis(barrelAngle,Bore);
        }
        if (rocket)
            rocket.gameObject.SetActive(shotAge >= .8f);
    }

    private static GameObject FitModel(GameObject asset, Transform mount,int equipped)
    {
        var fit = new GameObject("Weapon size and pivot").transform;
        fit.SetParent(mount, false);
        var model = Instantiate(asset, fit, false);
        if(equipped==4){
            var visible=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"G6_Rotary_Minigun/G6_visible.obj");
            if(visible){DestroyImmediate(model);model=Instantiate(visible,fit,false);}
        }
        foreach(var rr in model.GetComponentsInChildren<Renderer>(true)){
            for(var t=rr.transform;t!=fit && t;t=t.parent)t.gameObject.SetActive(true);
            rr.enabled=true;
        }
        var renderers = model.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
                bounds.Encapsulate(renderer.bounds);
            fit.position += mount.position - bounds.center;
            float scale = Lengths[equipped] / Mathf.Max(.001f, Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z));
            fit.localPosition *= scale;
            fit.localScale *= scale;
            // Imported props are posed independently of the camera mount.
            mount.localRotation = Quaternion.identity;
        }

        return model;
    }

    [InitializeOnLoadMethod]
    static void ScheduleSizeCheck() { EditorApplication.delayCall += VerifyRequested; EditorApplication.update += PollCheck; }
    static double nextPoll;
    static void PollCheck(){if(EditorApplication.timeSinceStartup<nextPoll)return;nextPoll=EditorApplication.timeSinceStartup+2;VerifyRequested();}
    static void VerifyRequested()
    {
        const string request="Temp/GunSlotCheck.request";
        if (!File.Exists(request)) return;
        File.Delete(request);
        var report=new System.Collections.Generic.List<string>();
        try {
          for(int i=0;i<Files.Length;i++) {
            var root=new GameObject("Hidden gun size check"){hideFlags=HideFlags.HideAndDontSave};
            try {
              var mesh=FitModel(AssetDatabase.LoadAssetAtPath<GameObject>(Root+Files[i]+".fbx"),root.transform,i);
              root.transform.rotation=Quaternion.identity;
              var verts=new System.Collections.Generic.List<string>(); foreach(var rend in mesh.GetComponentsInChildren<Renderer>()){var mf=rend.GetComponent<MeshFilter>();var sk=rend as SkinnedMeshRenderer;var m=mf?mf.sharedMesh:sk?sk.sharedMesh:null;if(!m)continue;using(var data=UnityEditor.MeshUtility.AcquireReadOnlyMeshData(m)){var arr=new Unity.Collections.NativeArray<Vector3>(m.vertexCount,Unity.Collections.Allocator.Temp);data[0].GetVertices(arr);for(int k=0;k<arr.Length;k++){var v=rend.transform.TransformPoint(arr[k]);verts.Add($"{v.x:R},{v.y:R},{v.z:R},{rend.name}");}arr.Dispose();}}File.WriteAllLines("Logs/WeaponAcceptance/mesh"+i+".csv",verts);
              var rr=mesh.GetComponentsInChildren<Renderer>(); var b=rr[0].bounds;
              foreach(var r in rr)b.Encapsulate(r.bounds);
              float size=Mathf.Max(b.size.x,b.size.y,b.size.z);
              if(Mathf.Abs(size-Lengths[i])>.015f) throw new Exception(Names[i]+" size "+size);
              report.Add(Names[i]+" measured "+size+" target "+Lengths[i]);
            } finally { DestroyImmediate(root); }
          }
        } catch(Exception e){report.Add("FAIL "+e);}
        File.WriteAllLines("Logs/GunSlotMeasured.txt",report);
    }

    private void Holster()
    {
        if (mount)
        { mount.gameObject.SetActive(false); Destroy(mount.gameObject); }
        if (g6Material)
            Destroy(g6Material);
        foreach (var mat in finishes) Destroy(mat);
        finishes.Clear();
        if (finishTexture) Destroy(finishTexture);
        finishTexture = null;
        mount = null;
        model = null;
        rocket = null;
        rotaryPivot=null; barrelSpeed=barrelAngle=0f;
        g6Material = null;
        heat=moveSpread=aimBlend=muzzleLift=liftVelocity=0;
        burstHeld = false;
        spinning = false;
        lastShot = triggerDownAt = triggerUpAt = -10f;
    }

    private void OnDestroy()
    {
        foreach(var frames in flames.Values)foreach(var sprite in frames)if(sprite)Destroy(sprite);
        Holster();
        if (effectMaterial)
            Destroy(effectMaterial);
        if (current == this)
            current = null;
    }

    private void OnGUI()
    {
        if (!player || !pile || !player.AcceptGameplayInput)
            return;
        int next = Array.FindIndex(Thresholds, limit => limit > cleared);
        string status = next < 0 ? "全部解锁" : $"下一件 {Names[next]} {cleared}/{Thresholds[next]}";
        if (active)
        {
            Color previous = GUI.color;
            GUI.color = Time.time - hitAt < .19f ? new Color(1f, .76f, .27f) : Color.white;
            Vector2 center = new Vector2(Screen.width * .5f, Screen.height * .5f);
            var tint=GUI.color;
            float gap=Radius,len=11*HudScale,w=Mathf.Max(2,2.5f*HudScale);
            void Mark(float x,float y,float width,float height){
                var r=new Rect(center.x+x,center.y+y,width,height);
                GUI.color=new Color(.04f,.03f,.02f,.8f);
                GUI.DrawTexture(new Rect(r.x-1,r.y-1,width+2,height+2),Texture2D.whiteTexture);
                GUI.color=tint;GUI.DrawTexture(r,Texture2D.whiteTexture);
            }
            Mark(-w*.6f,-w*.6f,w*1.2f,w*1.2f);
            Mark(gap,-w/2,len,w);Mark(-gap-len,-w/2,len,w);
            Mark(-w/2,gap,w,len);Mark(-w/2,-gap-len,w,len);
            GUI.color = previous;
        }
        GUI.Box(new Rect(16, Screen.height - 96, 420, 78), active
            ? $"装备试玩 · {Names[equipped]} · {status}\nF8 礼物面板选武器\n按住左键连射 · 按住右键瞄准  |  [ / ] 切换  |  ` 收起  |  上次清草 +{lastRemoved}"
            : "` 拿出试玩装备  |  F8 礼物面板选武器");
    }
}
#endif



