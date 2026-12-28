using System;
using System.Collections.Generic;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(10000)]
public sealed class RecoveryStrawAscension : MonoBehaviour
{
    public const string GiftName = "StrawAscension";
    const float Duration = 6.5f;
    const float HoldDuration = 5f;
    const int Count = 12000;
    const int LiftLanes = 960;
    const float LiftFlight = .96f;
    const float EndTime = Duration + HoldDuration;
    const int PortraitCount = 6700;
    const int NameCount = 4800;
    sealed class Send
    {
        public System.Action Interrupted;
        public RecoveryViewerGifts Viewers;
        public RecoveryViewerGifts.Sender Sender;
        public HaystackDirector Pile;
        public PhysicsPlayerController Player;
    }
    struct Strand
    {
        public float Angle, Radius, Delay, Size, Spin;
        public Vector2 Portrait;
    }
    readonly Queue<Send> queue = new Queue<Send>();
    readonly Strand[] strands = new Strand[Count];
    readonly ParticleSystem.Particle[] particles = new ParticleSystem.Particle[Count + LiftLanes];
    readonly ParticleSystem.Particle[] formedStraw = new ParticleSystem.Particle[PortraitCount + NameCount];
    internal int VisibleLiftBundles { get; private set; }
    Send active;
    Camera shotCamera;
    Vector3 center, viewPosition, savedPosition;
    Quaternion viewRotation, savedRotation;
    float size, heading, time, lens, savedLens, savedNear, savedFar;
    float holdStarted;
    const float StillStart = 2.88f;
    const float NameReveal = 3.10f;
    const float ImpactTime = 3.31f;
    readonly Light[] sweepLights = new Light[8];
    AudioSource windSource, impactSource;
    AudioClip windClip, impactClip;
    internal bool ImpactPlayed { get; private set; }
    internal bool SweepActive { get; private set; }
    List<(int Cell, int Slice, float Order)> clearLayers;
    int nextClearLayer;
    long clearTarget;
    float lastClearProgress;
    long clearedHay;
    int savedMask, firstPersonMask;
    bool applied;
    bool portraitCameraLocked;
    Vector3 portraitEye;
    Quaternion portraitLook;


    internal static PhysicsPlayerController SkyViewer { get; private set; }
    ParticleSystem system;
    Mesh mesh, flyingMesh;
    Material material;
    Texture2D glow, ring, beam;
    readonly List<Vector2> namePixels = new List<Vector2>();
    Color32[] avatarPixels;
    readonly List<Vector2> avatarPoints = new List<Vector2>();
    Texture avatarSource;
    Texture2D avatarRelief;
    Sprite avatarSprite;
    SpriteRenderer relief;
    Light portraitLight, nameLight;
    const int AvatarResolution = 512;
    Vector3 sculptureCenter;
    Quaternion sculptureRotation;
    float sculptureRadius;
    internal bool HasPending => queue.Count > 0;
    public bool HasRoom => queue.Count < 8;
    internal bool Playing => active != null;
    internal float Elapsed => time;
    internal static bool CameraActive { get; private set; }
    internal static bool HideHud { get; private set; }
    internal static float SkyDaylight => 1f;
    internal bool Holding => Playing && time >= Duration;
    bool UsesCinematicCamera => Playing && (!intro || dissolveAt >= 0);

    public void Enqueue(RecoveryViewerGifts views, RecoveryViewerGifts.Sender sender, HaystackDirector pile, PhysicsPlayerController player,System.Action interrupted=null)
    {
        views.FetchPortrait(sender.Avatar);
        queue.Enqueue(new Send { Interrupted=interrupted, Viewers = views, Sender = sender, Pile = pile, Player = player });
    }

    UnityEngine.Video.VideoPlayer intro;
    UnityEngine.UI.RawImage filmImage;
    GameObject filmCanvas;
    Texture2D flashFrame;
    float filmDeadline, dissolveAt;
#if UNITY_EDITOR
    int sampledFrames, slowFrames;
    double longestFrame, longestStraw, longestClear;
#endif
    const float PortraitFormed = 4.85f;
    const float CleanPortraitSeconds = 1f;
    const float HudFadeSeconds = .8f;
    float portraitFormedAt = -1f;
    internal static float HudOpacity { get; private set; } = 1f;
    internal static Color HudTint => new Color(1, 1, 1, HudOpacity);
    internal struct HudFadeScope : IDisposable
    {
        readonly Color saved;
        public HudFadeScope(Color color) { saved = color; GUI.color = color * HudTint; }
        public void Dispose() { GUI.color = saved; }
    }

    internal static bool CoversHud { get; private set; }
    AudioSource filmAudio;

    Texture2D openingFrame;
    void BeginIntro()
    {
        string folder = System.IO.Path.Combine(Application.streamingAssetsPath, "StrawSpotlight");
        string path = System.IO.Path.Combine(folder, "intro.mp4");
        if (!System.IO.File.Exists(path)) return;
        intro = gameObject.AddComponent<UnityEngine.Video.VideoPlayer>();
        intro.playOnAwake = false;
        intro.renderMode = UnityEngine.Video.VideoRenderMode.APIOnly;
        intro.url = path;
        filmAudio = gameObject.AddComponent<AudioSource>();
        filmAudio.spatialBlend = 0;
        intro.audioOutputMode = UnityEngine.Video.VideoAudioOutputMode.AudioSource;
        intro.SetTargetAudioSource(0, filmAudio);
        intro.loopPointReached += BeginDissolve;
        intro.errorReceived += IntroFailed;
        filmCanvas = new GameObject("Spotlight opening", typeof(Canvas));
        var canvas = filmCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32767;
        filmImage = new GameObject("Spotlight film", typeof(UnityEngine.UI.RawImage)).GetComponent<UnityEngine.UI.RawImage>();
        filmImage.transform.SetParent(filmCanvas.transform, false);
        canvas.enabled = false;
        filmImage.raycastTarget = false;
        var rect = filmImage.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        filmImage.enabled = false;
        string opening = System.IO.Path.Combine(folder, "first.jpg");
        if (System.IO.File.Exists(opening)) {
            openingFrame = new Texture2D(2, 2);
            filmImage.enabled = openingFrame.LoadImage(System.IO.File.ReadAllBytes(opening));
            filmImage.texture = openingFrame;
        }
        string still = System.IO.Path.Combine(folder, "last.jpg");
        if (System.IO.File.Exists(still)) {
            flashFrame = new Texture2D(2,2);
            flashFrame.LoadImage(System.IO.File.ReadAllBytes(still));
        }
        dissolveAt = -1;
        filmDeadline = Time.time + 15;
        GameplayBackgroundMusic.PlayVideo(intro);
    }

    void IntroFailed(UnityEngine.Video.VideoPlayer player, string reason)
    {
        Debug.LogWarning("[StrawAscension] Intro unavailable: " + reason);
        CloseIntro();
    }

    void BeginDissolve(UnityEngine.Video.VideoPlayer player)
    {
        if (!intro || dissolveAt >= 0) return;
        Debug.Log("[StrawAscension] film handoff frame=" + player.frame);
        PlayRevealImpact();
        dissolveAt = Time.time;
        time = 2.45f;
        if (flashFrame) filmImage.texture = flashFrame;
    }

    bool WaitForIntro()
    {
        if (!intro) return false;
        if (dissolveAt < 0) {
            if (intro.texture && intro.frame >= 0) {
                if (intro.length > 0 && intro.time >= intro.length - .08) PlayRevealImpact();
                filmImage.texture = intro.texture;
                filmImage.enabled = true;
            }
            if (Time.time < filmDeadline) return true;
            BeginDissolve(intro);
        }
        if (!filmImage.enabled && !intro.isPlaying) return false;
        float blend = Mathf.Clamp01((Time.time - dissolveAt) / .78f);
        filmImage.color = new Color(1,1,1,1-Ease(blend));
        if (blend >= 1)
        {
            // Release the decoder in Finish, outside the visible transition.
            filmImage.enabled = false;
            if (intro.isPlaying) intro.Pause();
        }
        return false;
    }

    void CloseIntro()
    {
        if (intro) {
            intro.loopPointReached -= BeginDissolve;
            intro.errorReceived -= IntroFailed;
            GameplayBackgroundMusic.StopVideo(intro);
            Destroy(intro);
            intro = null;
        }
        if (filmAudio) Destroy(filmAudio);
        if (filmCanvas) Destroy(filmCanvas);
        if (flashFrame) Destroy(flashFrame);
        if (openingFrame) Destroy(openingFrame);
    }
    void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += BeginCamera;
        RenderPipelineManager.endCameraRendering += EndCamera;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeginCamera;
        RenderPipelineManager.endCameraRendering -= EndCamera;
        RenderPipelineManager.beginCameraRendering -= FacePortraitToCamera;
        queue.Clear();
        Finish();
    }

    void BeginCamera(ScriptableRenderContext context, Camera camera)
    {
        if (!UsesCinematicCamera || camera != shotCamera || applied) return;
        if (Holding && LocalPauseSettingsService.Instance?.IsPauseMenuOpen == true) return;
        camera.transform.GetPositionAndRotation(out savedPosition, out savedRotation);
        savedLens = camera.fieldOfView;
        savedNear = camera.nearClipPlane;
        savedFar = camera.farClipPlane;
        savedMask = camera.cullingMask;
        applied = true;
        camera.transform.SetPositionAndRotation(viewPosition, viewRotation);
        camera.fieldOfView = lens;
        camera.nearClipPlane = Mathf.Min(savedNear, .12f);
        camera.farClipPlane = Mathf.Max(savedFar,
            Mathf.Max(Vector3.Distance(viewPosition, center), Vector3.Distance(viewPosition, sculptureCenter)) + size * 5f);
        camera.cullingMask &= ~firstPersonMask;
    }

    void EndCamera(ScriptableRenderContext context, Camera camera)
    {
        if (camera == shotCamera) RestoreCamera();
    }

    void RestoreCamera()
    {
        if (!applied) return;
        applied = false;
        if (!shotCamera) return;
        shotCamera.transform.SetPositionAndRotation(savedPosition, savedRotation);
        shotCamera.fieldOfView = savedLens;
        shotCamera.nearClipPlane = savedNear;
        shotCamera.farClipPlane = savedFar;
        shotCamera.cullingMask = savedMask;
    }

    float dawnStarted = -1f;
    const float DawnDuration = 1.6f;

    void Finish(bool fadeDaylight = false)
    {
#if UNITY_EDITOR
        if (sampledFrames > 0)
            Debug.Log($"[StrawAscension] frames={sampledFrames} over50ms={slowFrames} worstFrameMs={longestFrame:F1} worstStrawMs={longestStraw:F1} worstClearMs={longestClear:F1}");
        sampledFrames = slowFrames = 0;
        longestFrame = longestStraw = longestClear = 0;
#endif
        RestoreCamera();
        CloseIntro();
        if(sunburst) sunburst.gameObject.SetActive(false);
        visualFlights.Clear();
        if (system) system.Clear();
        if (windSource) windSource.Stop();
        if (impactSource) impactSource.Stop();
        foreach (var lamp in sweepLights) if (lamp) lamp.enabled = false;
        SweepActive = false;
        VisibleLiftBundles = 0;
        if (relief) relief.enabled = false;
        if (portraitLight) portraitLight.enabled = false;
        if (nameLight) nameLight.enabled = false;
        if (fadeDaylight) dawnStarted = Time.realtimeSinceStartup;
        else RestoreDaylight();
        if (active != null && SkyViewer == active.Player) SkyViewer = null;
        HudOpacity = 1;
        CoversHud = false;
        if(active!=null && !ImpactPlayed && clearedHay==0)active.Interrupted?.Invoke();
        active = null;
        clearLayers = null;
        HideHud = false;
        CameraActive = false;
        shotCamera = null;
    }

    void RestoreDaylight()
    {
        dawnStarted = -1f;
    }

    static bool Valid(Send send) => send.Pile && send.Pile == HaystackDirector.ActiveLocalDirector
        && !send.Pile.IsPileResetting && !send.Pile.IsVictory;

    void LateUpdate()
    {
        RestoreCamera();
        if (dawnStarted >= 0f)
        {
            float dawnProgress = (Time.realtimeSinceStartup - dawnStarted) / DawnDuration;
            if (dawnProgress < 1f) return;
            RestoreDaylight();
        }
        var pause = LocalPauseSettingsService.Instance;
        if (pause != null && pause.IsPauseMenuOpen)
        {
            if (Playing && !Holding) Finish();
            return;
        }
        var camera = Camera.main;
        if (Playing && (!Valid(active) || !camera || UsesCinematicCamera && camera != shotCamera)) Finish();
        if (Holding && Time.time - holdStarted >= HoldDuration)
        {
            clearedHay += active.Pile.ClearAscensionLayersWithinLimit(clearLayers, ref nextClearLayer, clearTarget - clearedHay, clearTarget - clearedHay);
            clearedHay += active.Pile.ClearEngravingHayServer(clearTarget - clearedHay);
            active.Sender.Removed = clearedHay;
            Finish(fadeDaylight: true);
            Debug.Log("[StrawAscension] progressively cleared " + clearedHay + " hay");
            return;
        }
        while (!RecoveryMeteorLasso.Active && !Playing && camera && queue.Count > 0)
        {
            var next = queue.Dequeue();
            if (Valid(next)) StartShot(next, camera); else next.Interrupted?.Invoke();
        }
        if (!Playing) return;
        PrepareAvatar();
        if (WaitForIntro()) return;
        if (!Holding)
        {
            float next = Mathf.Min(Duration, time + Mathf.Min(Time.deltaTime, .10f));
            if (next >= PortraitFormed) {
                if (portraitFormedAt < 0)
                {
                    portraitFormedAt = Time.time;
                    if (active.Viewers) active.Viewers.Present(GiftName,active.Sender,EndTime+CleanPortraitSeconds+HudFadeSeconds,null);
                }
                float fadeAge = Time.time - portraitFormedAt - CleanPortraitSeconds;
                HudOpacity = Mathf.SmoothStep(0, 1, Mathf.Clamp01(fadeAge / HudFadeSeconds));
                CoversHud = fadeAge <= 0;
                if (fadeAge < HudFadeSeconds) next = PortraitFormed;
            }
            time = next;
            FrameSculpture();
            FrameCamera(camera);
            if (Holding)
            {
                holdStarted = Time.time;
                HideHud = false;
            }
        }
        float elapsed = Holding ? Duration + Time.time - holdStarted : time;
        if (portraitFormedAt >= 0 && active.Player)
        {
            float progress = Mathf.Clamp01((Time.time - portraitFormedAt - CleanPortraitSeconds) / 3f);
            if (progress > 0)
            {
                Vector3 eye = camera.transform.position;
                active.Player.FaceAscensionPortrait(sculptureCenter - eye);
                float blend = Mathf.SmoothStep(0f, 1f, progress);
                viewPosition = Vector3.Lerp(portraitEye, eye, blend);
                viewRotation = Quaternion.Slerp(portraitLook, Quaternion.LookRotation(sculptureCenter - viewPosition), blend);
                lens = Mathf.Lerp(52f, camera.fieldOfView, blend);
            }
        }
#if UNITY_EDITOR
        double frameMs = Time.deltaTime * 1000;
        sampledFrames++;
        if (frameMs > 50) slowFrames++;
        longestFrame = Math.Max(longestFrame, frameMs);
        double beforeStraw = Time.realtimeSinceStartupAsDouble;
#endif
        FrameStraw(elapsed);
#if UNITY_EDITOR
        double beforeClear = Time.realtimeSinceStartupAsDouble;
        longestStraw = Math.Max(longestStraw, (beforeClear - beforeStraw) * 1000);
#endif
        float clearProgress = PullbackProgress(elapsed);
        // Spread layer work across frames. Bulk-only updates still scan the whole heightfield.
        float clearStep = nextClearLayer < clearLayers.Count ? .002f : .012f;
        if (clearProgress - lastClearProgress >= clearStep)
        {
            long scheduled = (long)(clearTarget * (double)clearProgress);
            long removed = active.Pile.ClearAscensionLayersWithinLimit(clearLayers, ref nextClearLayer, scheduled - clearedHay, clearTarget - clearedHay);
            if (removed < scheduled - clearedHay && nextClearLayer >= clearLayers.Count)
                removed += active.Pile.ClearEngravingHayServer(scheduled - clearedHay - removed);
            clearedHay += removed;
            active.Sender.Removed = clearedHay;
            lastClearProgress = clearProgress;
        }
#if UNITY_EDITOR
        longestClear = Math.Max(longestClear, (Time.realtimeSinceStartupAsDouble - beforeClear) * 1000);
#endif
        FrameSound();
    }

    void FacePortraitToCamera(ScriptableRenderContext context, Camera camera)
    {
        if (!Playing || camera != shotCamera || (intro && dissolveAt < 0f)) return;
        float elapsed = Holding ? Duration + Time.time - holdStarted : time;
        sunburst.gameObject.SetActive(time > 3.5f);
        sunburst.localScale = Vector3.one * sculptureRadius * Ease((time-3.5f)/1.35f);
        sunburst.SetPositionAndRotation(sculptureCenter, sculptureRotation);
        FrameLighting(elapsed);

    }

    void StartShot(Send send, Camera camera)
    {
        Array.Clear(formedStraw, 0, formedStraw.Length);
        Build();
        active = send;
        CameraActive = true;
        // Register after both camera controllers so the sculpture uses the final rendered pose.
        RenderPipelineManager.beginCameraRendering -= FacePortraitToCamera;
        RenderPipelineManager.beginCameraRendering += FacePortraitToCamera;
        portraitFormedAt = -1;
        HudOpacity = 0;
        CoversHud = true;

        BeginIntro();
        ImpactPlayed = false;
        clearLayers = send.Pile.PlanAscensionClear(out clearTarget);
        nextClearLayer = 0;
        lastClearProgress = 0;
        clearedHay = 0;
        HideHud = true;
        portraitCameraLocked = false;

        shotCamera = camera;
        firstPersonMask = LayerMask.GetMask("OwnerFirstPerson", "OwnerFirstPersonFeet","OwnerViewmodel");
        center = send.Pile.DomeCenterWorld;
        size = Mathf.Max(4, send.Pile.DomeRadius);
        var offset = (send.Player ? send.Player.transform.position : camera.transform.position) - center;
        heading = Mathf.Atan2(offset.x, offset.z);
        sculptureRadius = size * .72f;
        viewingHeight = center.y + send.Pile.DomeHeight;
        if (send.Pile.PhysicsHay != null)
            viewingHeight = Mathf.Max(viewingHeight, send.Pile.PhysicsHay.HighestSurfaceHeight());
        var lettering = send.Pile.GetComponent<RecoveryHayEngraving>();
        if (!lettering) lettering = send.Pile.gameObject.AddComponent<RecoveryHayEngraving>();
        namePixels.Clear();
        Texture2D name = lettering.LetterMask(send.Sender.Name);
        var mask = name.GetPixels32();
        for (int y = 0; y < name.height; y++)
        for (int x = 0; x < name.width; x++)
            if (mask[y * name.width + x].r > 128)
                namePixels.Add(new Vector2((x + .5f) / name.width - .5f, (y + .5f) / name.height - .5f));
        if (!sunburst) BuildSunburst();
        var inscription = sunburst.Find("Woven inscription");
        if (!inscription)
        {
            inscription = new GameObject("Woven inscription").transform;
            inscription.SetParent(sunburst, false);
            inscription.gameObject.AddComponent<SpriteRenderer>();
        }
        var ink = inscription.GetComponent<SpriteRenderer>();
        if (ink.sprite) { Destroy(ink.sprite.texture); Destroy(ink.sprite); }
        for (int i = 0; i < mask.Length; i++)
            mask[i] = new Color32(109, 65, 22, mask[i].r);
        var weave = new Texture2D(name.width, name.height, TextureFormat.RGBA32, true);
        weave.wrapMode = TextureWrapMode.Clamp;
        weave.SetPixels32(mask);
        weave.Apply(true, true);

        ink.sprite = Sprite.Create(weave, new Rect(0,0,name.width,name.height), Vector2.one*.5f, name.width, 0, SpriteMeshType.FullRect);
        inscription.localScale = Vector3.one * 3.45f;
        inscription.localPosition = new Vector3(0,-1.45f,.016f);
        pendingPixels = null;
        avatarSource = null;
        avatarPixels = null;
        avatarPoints.Clear();
        time = 0;
        Debug.Log("[StrawAscension] cinematic started for " + send.Sender.Name);
    }

    static float Ease(float value) => Mathf.SmoothStep(0, 1, value);
    Vector3 Orbit(float angle, float distance, float height) =>
        center + new Vector3(Mathf.Sin(angle) * distance, height, Mathf.Cos(angle) * distance);

    Transform sunburst;
    void BuildSunburst(){
        sunburst=new GameObject("Harvest sun halo").transform;
        sunburst.SetParent(transform,false);
        for(int ring=0;ring<2;ring++){
            float radius=ring==0?1.18f:1.26f;
            var line=GiftCastArt.Line(sunburst,new Color(1,.83f,.38f),ring==0?.018f:.008f,80); line.loop=true;
            for(int i=0;i<80;i++){
                float a=i*Mathf.PI/40;
                line.SetPosition(i,new Vector3(Mathf.Cos(a)*radius,Mathf.Sin(a)*radius,.085f));
            }
        }
        for(int i=0;i<36;i++){
            float a=i*Mathf.PI/18;
            Vector3 dir=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
            var ray=GiftCastArt.Line(sunburst,new Color(1,.86f,.49f),.016f,2);
            ray.SetPosition(0,dir*1.31f);ray.SetPosition(1,dir*(i%3==0?1.65f:1.44f));
        }
    }
    float viewingHeight;
    void PrepareViewingPosition(Camera camera)
    {
        var player = active.Player;
        if (!player) return;
        var outward = new Vector3(Mathf.Sin(heading), 0, Mathf.Cos(heading));
        float tan = Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);
        float distance = Mathf.Max(size*1.55f, sculptureRadius*2.2f/(tan*Mathf.Min(1f,camera.aspect)));
        var eye = player.transform.position + Vector3.up*1.6f;
        if (Vector3.ProjectOnPlane(eye-center,Vector3.up).magnitude < distance ||
            PileBlocksView(eye, sculptureCenter-Vector3.up*sculptureRadius*1.88f, active.Pile.DomeHeight))
        {
            var stand = center + outward*distance;
            if (player.TryFindNearbyRecoveryPositionServer(stand,center.y+active.Pile.DomeHeight+12f,true,out var clear))
            {
                player.ServerCommandTeleport(clear,player.ReplicatedViewYaw);
                eye = clear + Vector3.up*1.6f;
            }
        }
        var heap=active.Pile.PhysicsHay;
        if(heap==null)return;
        for(int i=1;i<=48;i++)
        {
            float t=i/48f;
            Vector3 sample=Vector3.Lerp(eye,center,t);
            float needed=eye.y+(heap.SurfaceHeight(sample)+.6f-eye.y)/t;
            viewingHeight=Mathf.Max(viewingHeight,needed);
        }
    }
    void FrameSculpture()
    {
        if (portraitCameraLocked) return;
        Vector3 towardPlayer = new Vector3(Mathf.Sin(heading), 0, Mathf.Cos(heading));
        float height=Mathf.Max(3,active.Pile.DomeHeight);
        sculptureCenter=center;
        sculptureCenter.y=Mathf.Max(viewingHeight,center.y+height)+sculptureRadius*2.05f+2f;
        sculptureRotation=Quaternion.LookRotation(-towardPlayer,Vector3.up);
        if(!sunburst) BuildSunburst();
        sunburst.gameObject.SetActive(time>3.5f);
        sunburst.SetPositionAndRotation(sculptureCenter,sculptureRotation);
        sunburst.localScale=Vector3.one*sculptureRadius*Ease((time-3.5f)/1.35f);
    }

    void FrameCamera(Camera camera)
    {
        float height = Mathf.Max(3, active.Pile.DomeHeight);
        if (portraitCameraLocked) return;
        Vector3 target;
        float roll;
        if (time < .83f)
        {
            float p = Ease(time / .83f);
            height = Mathf.Max(height, viewingHeight - center.y);
            viewPosition = Orbit(heading - .48f + p * .42f, size * (1.40f - .21f * p), height + 4f + p * 1.6f);
            target = center + Vector3.up * (active.Pile.UsesPhysicsPile ? height : height * .57f);
            lens = Mathf.Lerp(63, 47, p);
            roll = Mathf.Lerp(-8, 4, p);
        }
        else if (time < 2.45f)
        {
            float p = Ease((time - .83f) / 1.62f);
            height = Mathf.Max(height, viewingHeight - center.y);
            viewPosition = Orbit(heading + .17f + p * .68f, size * (1.5f + p * .42f), height + size * (.22f + 1.37f * p));
            target = center + Vector3.up * (height + size * (.12f + p * .55f));
            lens = 48 + p * 5;
            roll = 13 - 23 * p;
        }
        else
        {
            // Center the face and lettering together.
            target = sculptureCenter - sculptureRotation * Vector3.up * (.40f * sculptureRadius);
            lens = 52f;
            float halfHeight = 1.52f * sculptureRadius;
            float halfWidth = 1.75f * sculptureRadius;
            float tangent = Mathf.Tan(lens * .5f * Mathf.Deg2Rad);
            float distance = Mathf.Max(halfHeight, halfWidth / camera.aspect) / (tangent * .96f);
            Vector3 eye = camera.transform.position;
            Vector3 outward = Vector3.ProjectOnPlane(eye - center, Vector3.up).normalized;
            if (outward.sqrMagnitude < .5f) outward = sculptureRotation * Vector3.back;
            float eyeHeight = Mathf.Max(eye.y, viewingHeight + 2f);
            float rise = target.y - eyeHeight;
            float setback = Mathf.Sqrt(Mathf.Max(0f, distance * distance - rise * rise));
            viewPosition = new Vector3(center.x, eyeHeight, center.z) + outward *
                Mathf.Max(setback, Mathf.Abs(rise) * 1.55f);
            roll = 0f;
        }
        // Keep the lens and its near plane clear of the hay surface, terrain and solid props.
        float floor = time < 2.45f ? height + center.y : viewPosition.y - 2f;
        if (TerrainSandService.TryGetTerrainHeight(viewPosition, out float terrain)) floor = Mathf.Max(floor, terrain);
        if (active.Pile.PhysicsHay != null) floor = Mathf.Max(floor, active.Pile.PhysicsHay.SurfaceHeight(viewPosition));
        viewPosition.y = Mathf.Max(viewPosition.y, floor + 2f);
        for (int step=0; step<32 && Physics.CheckSphere(viewPosition,.7f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore); step++)
            viewPosition.y += 1.5f;
        viewRotation = Quaternion.LookRotation(target - viewPosition, Vector3.up) * Quaternion.Euler(0, 0, roll);
        if (time >= 2.45f)
        {
            sculptureRotation = Quaternion.LookRotation(sculptureCenter - viewPosition, Vector3.up);
            target = sculptureCenter - sculptureRotation * Vector3.up * (.40f * sculptureRadius);
            viewRotation = Quaternion.LookRotation(target - viewPosition, Vector3.up);
            portraitCameraLocked = true;
            portraitEye = viewPosition;
            portraitLook = viewRotation;
        }
        
    }

    bool PileBlocksView(Vector3 cameraPosition, Vector3 target, float height)
    {
        // Test the sightline against the pile envelope, including a margin for loose straw.
        Vector3 scale = new Vector3(1f / (size * 1.1f), 1f / (height + 1f), 1f / (size * 1.1f));
        Vector3 start = Vector3.Scale(cameraPosition - center, scale);
        Vector3 end = Vector3.Scale(target - center, scale);
        Vector3 ray = end - start;
        float closest = Mathf.Clamp01(-Vector3.Dot(start, ray) / Mathf.Max(ray.sqrMagnitude, .0001f));
        return (start + ray * closest).sqrMagnitude <= 1f;
    }

    void Build()
    {
        if (system) return;
        var go = new GameObject("Straw Ascension • flying straw");
        go.transform.SetParent(transform, false);
        system = go.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = particles.Length;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.startRotation3D = true;
        var emission = system.emission;
        emission.enabled = false;
        system.Play(false);
        material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default"));
        bool twoSided = material.HasProperty("_Cull");
        if (twoSided) material.SetFloat("_Cull", (float)CullMode.Off);
        mesh = RecoveryDroneSuction.BuildHandful(includeBackFaces: !twoSided);
        var colors = new Color32[mesh.vertexCount];
        for (int i = 0; i < colors.Length; i++) colors[i] = new Color32(255,255,255,255);
        mesh.colors32 = colors;
        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        // Eight spaced tufts travel on each flight path. The settled portrait uses the original mesh.
        var tufts = new CombineInstance[8];
        for (int i = 0; i < tufts.Length; i++)
        {
            float angle = i * 137.5f;
            Vector3 offset = Quaternion.Euler(0, angle, 0) * Vector3.right * (.68f + .115f*i);
            offset.y = (i - 3.5f) * .235f;
            tufts[i] = new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(offset,Quaternion.Euler(i*13f,angle,i*19f),Vector3.one) };
        }
        flyingMesh = new Mesh { name = "Eight airborne straw tufts" };
        flyingMesh.CombineMeshes(tufts);
        renderer.SetMeshes(new[] { mesh, flyingMesh });
        renderer.sharedMaterial = material;
        renderer.alignment = ParticleSystemRenderSpace.World;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.maxParticleSize = .45f;
        portraitLight = CreateLight("Straw Ascension portrait light",new Color(1,.80f,.43f));
        nameLight = CreateLight("Straw Ascension name light",new Color(1,.64f,.24f));
        for (int i = 0; i < sweepLights.Length; i++)
            sweepLights[i] = CreateLight("Straw Ascension ground sweep",new Color(1,.76f,.38f));
        windClip = RecoveryArt.Ready ? RecoveryGiftSound.Clip("spotlight-rise") : BuildCue(true);
        impactClip = RecoveryArt.Ready ? RecoveryGiftSound.Clip("spotlight-reveal") : BuildCue(false);
        windSource = gameObject.AddComponent<AudioSource>();
        windSource.playOnAwake = false;
        windSource.clip = windClip;
        windSource.loop = true;
        windSource.volume = 0;
        impactSource = gameObject.AddComponent<AudioSource>();
        impactSource.playOnAwake = false;
        impactSource.volume = .95f;
        impactSource.priority = 48;
        var badge = new GameObject("Straw Ascension portrait relief");
        badge.transform.SetParent(transform,false);
        relief = badge.AddComponent<SpriteRenderer>();
        relief.enabled = false;
        var random = new System.Random(936917);
        float Next() => (float)random.NextDouble();
        for (int i = 0; i < Count; i++)
        {
            float angle = Next() * Mathf.PI * 2;
            float radius = Mathf.Sqrt(Next());
            float edge = i % 8 == 0 ? .98f : radius;
            strands[i] = new Strand { Angle = angle, Radius = radius, Delay = Next() * .63f,
                Size = .55f + Next() * 2.3f, Spin = Next(),
                Portrait = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * edge };
        }
    }

    Light CreateLight(string label, Color color)
    {
        var source = new GameObject(label);
        source.transform.SetParent(transform,false);
        var light = source.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.shadows = LightShadows.None;
        light.enabled = false;
        return light;
    }

    void FrameLighting(float elapsed)
    {
        float lit = Ease((time-2.35f)/.72f);
        portraitLight.enabled = nameLight.enabled = lit > .001f;
        portraitLight.transform.position = sculptureCenter - Vector3.up * sculptureRadius*.12f;
        nameLight.transform.position = sculptureCenter + sculptureRotation * Vector3.down * sculptureRadius*1.45f;
        portraitLight.range = size * 5.5f;
        nameLight.range = size * 3.8f;
        portraitLight.intensity = size * size * 3.4f * lit;
        nameLight.intensity = size * size * 1.4f * lit;
        float sweep = (time - ImpactTime) / 1.12f;
        SweepActive = sweep >= 0 && sweep < 1;
        for (int i = 0; i < sweepLights.Length; i++)
        {
            var lamp = sweepLights[i];
            lamp.enabled = SweepActive;
            if (!lamp.enabled) continue;
            float radius = size * Mathf.Lerp(.55f,4.8f,sweep);
            lamp.transform.position = Orbit(i * Mathf.PI * 2 / sweepLights.Length,radius,size*.32f);
            lamp.range = size * 1.65f;
            lamp.intensity = size * size * 1.3f * (1-sweep);
        }
        if (material.HasProperty("_BaseColor"))
        {
            float brightness = 1f;
            material.SetColor("_BaseColor", new Color(brightness,brightness,brightness,1f));
        }
        relief.enabled = avatarSprite && avatarPixels != null && time > 2.87f;
        if (!relief.enabled) return;
        relief.transform.SetPositionAndRotation(sculptureCenter + sculptureRotation * Vector3.forward * sculptureRadius*.07f, sculptureRotation);
        relief.transform.localScale = Vector3.one * (sculptureRadius*2);
        relief.color = new Color(1,1,1,.85f * Ease((time-2.87f)/.55f) * (1-Ease((elapsed-EndTime+1.03f)/.62f)));
    }

    static AudioClip BuildCue(bool wind)
    {
        const int rate = 24000;
        float seconds = wind ? 2f : 1.25f;
        var samples = new float[Mathf.RoundToInt(rate*seconds)];
        var random = new System.Random(wind ? 826 : 412);
        float filtered = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i/rate;
            float noise = (float)random.NextDouble()*2-1;
            filtered += (noise-filtered)*(wind ? .09f : .045f);
            samples[i] = wind
                ? filtered*.66f * Mathf.Min(1,Mathf.Min(t,seconds-t)*30f)
                : (Mathf.Sin(2*Mathf.PI*(43*t+24*(1-Mathf.Exp(-t*5))/5))*.65f
                    + filtered*.57f) * Mathf.Exp(-t*5.4f) * Mathf.Min(1,t*220f);
        }
        var clip = AudioClip.Create(wind ? "Ascension wind" : "Ascension impact",samples.Length,1,rate,false);
        clip.SetData(samples,0);
        return clip;
    }

    void FrameSound()
    {
        windSource.volume = .38f * Ease((time-.28f)/1.52f) * (1-Ease((time-StillStart+.11f)/.11f));
        if (time >= ImpactTime) PlayRevealImpact();
    }

    void PlayRevealImpact()
    {
        if (ImpactPlayed) return;
        ImpactPlayed = true;


        RecoveryLiveGiftAudioCheck.Observe(impactClip, impactClip);
        impactSource.PlayOneShot(impactClip, NeedleInAHaystack.GameplaySfxPlayback.ResolveSfxVolume(1f));
    }

    Color32[] pendingPixels;
    int nextAvatarRow;
    bool transparentAvatar;
    bool forceSyncAvatar;

    void PrepareAvatar()
    {
        const int n = AvatarResolution;
        if (pendingPixels != null)
        {
            int end = Mathf.Min(nextAvatarRow + 32, n);
            for (int y = nextAvatarRow; y < end; y++)
            for (int x = 0; x < n; x++)
            {
                var point = new Vector2((x+.5f)/n*2-1, (y+.5f)/n*2-1);
                int index = y*n+x;
                if (!transparentAvatar && point.sqrMagnitude > 1) pendingPixels[index].a = 0;
                if (pendingPixels[index].a >= 110) avatarPoints.Add(point);
            }
            nextAvatarRow = end;
            if (end < n) return;
            avatarPixels = pendingPixels;
            Array.Clear(formedStraw, 0, PortraitCount);
            pendingPixels = null;
            if (avatarSprite) Destroy(avatarSprite);
            if (avatarRelief) Destroy(avatarRelief);
            avatarRelief = new Texture2D(n,n,TextureFormat.RGBA32,true);
            avatarRelief.wrapMode = TextureWrapMode.Clamp;
            avatarRelief.SetPixels32(avatarPixels);
            avatarRelief.Apply(true,true);
            avatarSprite = Sprite.Create(avatarRelief,new Rect(0,0,n,n),Vector2.one*.5f,n,0,SpriteMeshType.FullRect);
            relief.sprite = avatarSprite;
            return;
        }
        var avatar = active.Viewers.Portrait(active.Sender);
        if (!avatar || avatar == avatarSource) return;
        avatarSource = avatar;
        var rt = RenderTexture.GetTemporary(n,n,0,RenderTextureFormat.ARGB32);
        var previous = RenderTexture.active;
        float aspect = (float)avatar.width/avatar.height;
        var crop = new Vector2(Mathf.Min(1,1/aspect),Mathf.Min(1,aspect));
        Graphics.Blit(avatar,rt,crop,(Vector2.one-crop)*.5f);
        RenderTexture.active = previous;
        if (SystemInfo.supportsAsyncGPUReadback && !forceSyncAvatar)
        {
            var send = active;
            AsyncGPUReadback.Request(rt,0,TextureFormat.RGBA32,request =>
            {
                try
                {
                    if (!this || active != send) return;
                    if (request.hasError) { forceSyncAvatar = true; avatarSource = null; return; }
                    BeginAvatarRows(request.GetData<Color32>().ToArray());
                }
                finally { RenderTexture.ReleaseTemporary(rt); }
            });
            return;
        }
        var copy = new Texture2D(n,n,TextureFormat.RGBA32,false);
        try
        {
            RenderTexture.active = rt;
            copy.ReadPixels(new Rect(0,0,n,n),0,0,false);
            BeginAvatarRows(copy.GetPixels32());
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(copy);
        }
    }

    void BeginAvatarRows(Color32[] pixels)
    {
        pendingPixels = pixels;
        nextAvatarRow = 0;
        avatarPoints.Clear();
        transparentAvatar = false;
        for (int i = 0; i < AvatarResolution; i++)
            if (pixels[i].a < 32 || pixels[i*AvatarResolution].a < 32) { transparentAvatar = true; break; }
    }
    readonly HayVisualBudget.Flights visualFlights = new();
    float PullbackProgress(float elapsed)
    {
        if (portraitFormedAt < 0) return 0;
        float pause = Mathf.Min(CleanPortraitSeconds + HudFadeSeconds, Time.time - portraitFormedAt);
        return Mathf.Clamp01((elapsed + pause - PortraitFormed - CleanPortraitSeconds) /
            (EndTime + HudFadeSeconds - PortraitFormed));
    }

    void FrameStraw(float elapsed)
    {
        float release = Ease((time - 4.98f) / 1.35f);
        float height = Mathf.Max(3, active.Pile.DomeHeight);

        var heap = active.Pile.PhysicsHay;
        visualFlights.Begin(this);
        int visible = 0;
        float pullback = PullbackProgress(elapsed);
        float motionTime = time;
        const int portraitStride = 1;
        for (int i = 0; i < Count; i = i < PortraitCount ? Mathf.Min(i + portraitStride, PortraitCount) : i + 10)
        {
            var s = strands[i];
            bool portrait = i < PortraitCount;
            bool letters = i >= PortraitCount && i < PortraitCount + NameCount && namePixels.Count > 0;
            if (time < .14f + s.Delay || (!portrait && !letters && release >= 1)) continue;
            bool settledPortrait = portrait && motionTime >= 2.97f + s.Delay * .64f;
            bool guaranteedFlight = portrait ? i % 24 == 0 : (i - PortraitCount) % 20 == 0;
            if (!settledPortrait && !guaranteedFlight && (portrait && i % 6 != 0 || !visualFlights.Show(i))) continue;
            float depart = Mathf.Clamp01((pullback - s.Spin * .9f) / .1f);
            if ((portrait || letters) && depart >= 1f) continue;
            if ((portrait || letters) && formedStraw[i].startLifetime > 0)
            {
                var formed = formedStraw[i];
                if (depart > 0)
                {
                    float drift = depart * depart * size;
                    formed.position += new Vector3(Mathf.Cos(s.Angle)*drift*.43f, drift*(.9f+s.Spin), Mathf.Sin(s.Angle)*drift*.43f);
                    formed.startSize *= 1-Ease((depart-.42f)/.58f);
                }
                particles[visible++] = formed;
                continue;
            }
            float lift = Ease((time - .14f - s.Delay) / 1.57f);
            float angle = s.Angle + lift * (4.6f + s.Spin * 4.2f) + motionTime * s.Spin * .55f;
            float R = Mathf.Lerp(size * s.Radius * .97f, size * (.22f + s.Radius * .74f), lift);
            float baseHeight = height * Mathf.Sqrt(1 - .94f * s.Radius * s.Radius);
            Vector3 spiral = Orbit(angle, R, baseHeight + lift * size * (.36f + s.Spin * 1.46f));
            if (heap != null && !settledPortrait && !(letters && time >= NameReveal))
                spiral.y = Mathf.Max(spiral.y, heap.SurfaceHeight(spiral) + .6f + lift * size * .75f);
            float bind = 0;
            Vector3 position = spiral;
            float particleSize = s.Size * (.52f + .22f * s.Spin);
            Color gold = Color.Lerp(new Color(.65f,.28f,.045f), new Color(1,.86f,.36f), s.Spin);
            Color color = gold;
            if (portrait || letters)
            {
                Vector2 point = s.Portrait;
                Color targetColor;
                if (letters)
                {
                    point = namePixels[(i * 7919) % namePixels.Count];
                    point = new Vector2(point.x * 3.45f, -1.45f + point.y * .86f);
                    targetColor = Color.Lerp(new Color(.09f,.043f,.021f), new Color(.22f,.105f,.048f),
                        Mathf.SmoothStep(.48f,1f,s.Spin*1.65f));
                }
                else if (avatarPixels != null && avatarPoints.Count > 0)
                {
                    const int n = AvatarResolution;
                    // Sample one cell per band of opaque pixels so neighbouring strands cover the whole face.
                    float sample = (i + s.Spin * Mathf.Min(portraitStride, PortraitCount - i)) / PortraitCount;
                    point = avatarPoints[Mathf.Clamp((int)(sample * avatarPoints.Count), 0, avatarPoints.Count - 1)];
                    int x = Mathf.Clamp((int)((point.x*.5f+.5f)*n),0,n-1);
                    int y = Mathf.Clamp((int)((point.y*.5f+.5f)*n),0,n-1);
                    targetColor = Color.Lerp(avatarPixels[y*n+x], Color.white, .08f);
                }
                else
                {
                    bool head = (point-new Vector2(0,.28f)).sqrMagnitude < .105f;
                    bool shoulders = (point-new Vector2(0,-.95f)).sqrMagnitude < .51f;
                    targetColor = head || shoulders ? new Color(1,.83f,.38f) : new Color(.24f,.31f,.45f);
                }
                bind = letters ? Ease((time-NameReveal-s.Delay*.09f)/.24f) :
                    Ease((motionTime-2.18f-s.Delay*.64f)/.79f);
                Vector3 final = sculptureCenter + sculptureRotation * new Vector3(point.x,point.y,(s.Spin-.5f)*(letters ? .024f : .08f)) * sculptureRadius;
                if (letters && time >= NameReveal)
                    spiral = final + sculptureRotation * new Vector3((i%2==0 ? -1 : 1)*sculptureRadius*(1.1f+s.Spin),0,0);
                position = Vector3.Lerp(spiral,final,bind);
                float packedSize = letters ? .028f + s.Spin*.012f : .042f + s.Spin*.032f;
                if (portrait && avatarPixels != null && avatarPoints.Count > 0) packedSize *= .82f;
                particleSize = Mathf.Lerp(particleSize, sculptureRadius * packedSize, bind);
                color = Color.Lerp(gold,targetColor,bind);
                float drift = depart * depart * size;
                position += new Vector3(Mathf.Cos(s.Angle)*drift*.43f, drift*(.9f+s.Spin), Mathf.Sin(s.Angle)*drift*.43f);
                particleSize *= 1-Ease((depart-.42f)/.58f);
            }
            else
            {
                Vector3 fall = Orbit(s.Angle + .55f, size * (.65f + s.Radius * 2.2f), height * .14f);
                position = Vector3.Lerp(spiral,fall,release);
                particleSize *= 1-release*.7f;
            }
            particles[visible++] = new ParticleSystem.Particle {
                position = position, startLifetime = 10, remainingLifetime = 10,
                startSize = particleSize,
                startColor = color,
                rotation3D = Vector3.Lerp(new Vector3(24 + motionTime*175, angle*Mathf.Rad2Deg, i*17f),
                    (sculptureRotation * Quaternion.Euler(0,0,s.Spin*360)).eulerAngles,bind)
            };
            particles[visible-1].SetMeshIndex(bind < .35f + .6f*s.Spin ? 1 : 0);
            if (bind >= 1f && depart == 0 && portraitCameraLocked)
                formedStraw[i] = particles[visible-1];
        }
        int baseCount = visible;
        const float liftStart = 2.45f;
        if (elapsed >= liftStart)
        {
            // Keep the airborne straw moving while the portrait timeline pauses for the HUD.
            const float portraitPause = CleanPortraitSeconds + HudFadeSeconds;
            float liftElapsed = elapsed + (portraitFormedAt < 0 ? 0 :
                Mathf.Min(portraitPause, Time.time - portraitFormedAt));
            float liftEnd = EndTime + portraitPause;
            float pullbackStart = PortraitFormed + CleanPortraitSeconds;
            for (int i = 0; i < LiftLanes; i++)
            {
                const float interval = LiftFlight;
                float phase = (i + .5f) / LiftLanes * interval;
                float clock = liftElapsed - liftStart + phase;
                int cycle = Mathf.FloorToInt(clock / interval);
                var straw = strands[(i + cycle * 2927) % Count];
                float birth = liftStart - phase + cycle*interval;
                // Spread the last flights across the pullback, independently of flight phase.
                float rank = ((i * 397) % LiftLanes) / (LiftLanes - 1f);
                float laneEnd = Mathf.Lerp(pullbackStart + LiftFlight, liftEnd, rank);
                if (liftElapsed >= laneEnd) continue;
                float flight = (liftElapsed - birth) / LiftFlight;
                float raise = (Mathf.Pow(flight,.72f) + flight) * .5f;
                float contraction = active.Pile.UsesPhysicsPile ? 1f : Mathf.Lerp(1f,.80f,lastClearProgress);
                float radius = size * (.12f + straw.Radius * .82f) * contraction;
                float surface = height * Mathf.Sqrt(1 - .91f * straw.Radius * straw.Radius) *
                    (1 - .31f * Mathf.Clamp01((birth-NameReveal)/(liftEnd-NameReveal)));
                Vector3 position = Orbit(straw.Angle + flight * (.26f + straw.Spin * .67f),
                    radius + raise * size * .35f, surface + raise * size * (.95f + straw.Spin * 1.04f));
                if (heap != null && flight < .48f)
                    position.y = Mathf.Max(position.y, heap.SurfaceHeight(position) + .6f + raise * size);
                // Carry the rising bundles into the portrait camera's framing before they fade.
                float side = Mathf.Cos(straw.Angle);
                Vector3 framed = sculptureCenter + sculptureRotation * new Vector3(
                    side * sculptureRadius * 1.12f,
                    Mathf.Lerp(-1.65f, .85f, flight) * sculptureRadius,
                    -.12f * sculptureRadius);
                position = Vector3.Lerp(position, framed, Ease(flight / .48f));
                float dissolve = 1 - Ease((flight - .62f) / .38f);
                dissolve *= Ease((laneEnd - liftElapsed) / LiftFlight);
                particles[visible++] = new ParticleSystem.Particle {
                    position = position, startLifetime = 10, remainingLifetime = 10,
                    startSize = Mathf.Max(.55f + straw.Size * .48f, sculptureRadius * .065f) * dissolve,
                    startColor = Color.Lerp(new Color(.87f,.48f,.10f),new Color(1,.85f,.47f),straw.Spin),
                    rotation3D = new Vector3(80 + straw.Spin * 55, straw.Angle * Mathf.Rad2Deg, flight * 220)
                };
                particles[visible-1].SetMeshIndex(1);
            }
        }
        VisibleLiftBundles = visible - baseCount;
        visualFlights.End();
        system.SetParticles(particles, visible);
    }

    static Texture2D LightTexture(Func<float, float, float> alpha)
    {
        const int resolution = 128;
        var result = new Texture2D(resolution,resolution,TextureFormat.RGBA32,false);
        result.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[resolution * resolution];
        for (int y = 0; y < resolution; y++)
        for (int x = 0; x < resolution; x++)
            pixels[y * resolution + x] = new Color32(255,255,255,(byte)(255 * Mathf.Clamp01(alpha(x / 127f * 2 - 1, y / 127f * 2 - 1))));
        result.SetPixels32(pixels);
        result.Apply(false,true);
        return result;
    }

    static void Draw(Texture texture, Vector2 at, float w, float h, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(new Rect(at.x-w/2,at.y-h/2,w,h),texture);
    }

    void OnGUI()
    {
        if (filmImage && filmImage.enabled && filmImage.texture && Event.current.type == EventType.Repaint) {
            var tint = GUI.color;
            int depthBefore = GUI.depth;
            GUI.depth = -32000;
            GUI.color = filmImage.color;
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),filmImage.texture,ScaleMode.ScaleAndCrop);
            GUI.color = tint;
            GUI.depth = depthBefore;
            return;
        }
        using var sahurUi = SahurImpactFeedback.OffsetGui();
        if (!Playing || time >= NameReveal || Event.current.type != EventType.Repaint) return;
        if (!glow)
        {
            glow = LightTexture((x,y) => Mathf.Pow(Mathf.Clamp01(1 - x*x - y*y), 3));
            ring = LightTexture((x,y) => Mathf.Exp(-Mathf.Pow((Mathf.Sqrt(x*x+y*y)-.87f)*47,2)));
            beam = LightTexture((x,y) => Mathf.Pow(1-Mathf.Abs(x),2) * Mathf.Sin((y+1)*Mathf.PI*.5f));
        }
        var originalColor = GUI.color;
        var matrix = GUI.matrix;
        int depth = GUI.depth;
        GUI.depth = -30;
        float unit = Mathf.Min(Screen.width, Screen.height);
        Camera liveCamera = Camera.main;
        if (!liveCamera) { GUI.depth = depth; return; }
        Vector3 local = !UsesCinematicCamera ? liveCamera.transform.InverseTransformPoint(sculptureCenter) :
            Quaternion.Inverse(viewRotation) * (sculptureCenter - viewPosition);
        float fieldOfView = UsesCinematicCamera ? lens : liveCamera.fieldOfView;
        float projection = Screen.height / (2 * Mathf.Tan(fieldOfView * Mathf.Deg2Rad * .5f) * Mathf.Max(.2f,local.z));
        var pivot = new Vector2(Screen.width*.5f + local.x*projection, Screen.height*.5f - local.y*projection);
        float flash = Mathf.Exp(-Mathf.Pow((time-ImpactTime)/.14f,2));
        float outro = Ease((time-5.12f)/.62f);
        float radiance = local.z > .2f ? Ease((time-2.62f)/.52f) * (Holding ? .42f : 1f-outro*.62f) : 0;
        float cut = Mathf.Max(Mathf.Exp(-Mathf.Pow((time-.83f)/.065f,2)),
            Mathf.Exp(-Mathf.Pow((time-2.45f)/.075f,2)));
        Vector3 ground = center + Vector3.up * (active.Pile.DomeHeight*.43f);
        Vector3 groundInView = !UsesCinematicCamera ? liveCamera.transform.InverseTransformPoint(ground) :
            Quaternion.Inverse(viewRotation) * (ground - viewPosition);
        if (groundInView.z > .2f && radiance > 0)
        {
            float groundScale = projection * Mathf.Max(.2f,local.z)/groundInView.z;
            var pool = new Vector2(Screen.width*.5f + groundInView.x*groundScale,
                Screen.height*.5f - groundInView.y*groundScale);
            Draw(glow,pool,unit*2.3f,unit*1.12f,new Color(1,.68f,.24f,(Holding ? .88f : .16f)*radiance));
        }
        Draw(glow,pivot,unit*1.46f,unit*1.42f,new Color(1,.92f,.70f,radiance*.09f));
        for (int i=0; i<18 && radiance>.001f; i++)
        {
            GUI.matrix = matrix;
            GUIUtility.RotateAroundPivot(i*20 + Mathf.Sin(i*4.7f)*8 + time*8,pivot);
            Draw(beam,pivot+Vector2.up*unit*.35f,unit*(.06f+i%4*.038f),unit*.88f,
                new Color(1,.78f,.35f,radiance*(.11f+(i%3)*.055f)));
        }
        GUI.matrix = matrix;
        Draw(beam,pivot,unit*.32f,Screen.height*1.28f,new Color(1,.94f,.76f,radiance*.10f));
        float impact = Ease((time-ImpactTime)/.72f);
        Draw(ring,pivot,unit*(.68f+impact*1.18f),unit*(.68f+impact*1.18f),new Color(1,.85f,.48f,Mathf.Sin(impact*Mathf.PI)));
        Draw(ring,pivot,unit*(.73f+outro*1.5f),unit*(.73f+outro*1.5f),new Color(1,.63f,.25f,Mathf.Sin(outro*Mathf.PI)));
        Draw(glow,pivot,unit*1.6f,unit*1.6f,new Color(1,.94f,.71f,flash*.83f+cut*.39f));
        GUI.color = originalColor;
        GUI.depth = depth;
    }

    void OnDestroy()
    {
        var ink = sunburst ? sunburst.Find("Woven inscription") : null;
        if (ink) { var sprite = ink.GetComponent<SpriteRenderer>().sprite; if (sprite) { Destroy(sprite.texture); Destroy(sprite); } }

        if (windClip && !RecoveryGiftSound.IsShared(windClip)) Destroy(windClip);
        if (impactClip && !RecoveryGiftSound.IsShared(impactClip)) Destroy(impactClip);
        if (mesh) Destroy(mesh);
        if (flyingMesh) Destroy(flyingMesh);
        if (material) Destroy(material);
        if (glow) Destroy(glow);
        if (ring) Destroy(ring);
        if (beam) Destroy(beam);
        if (avatarSprite) Destroy(avatarSprite);
        if (avatarRelief) Destroy(avatarRelief);
    }
}
