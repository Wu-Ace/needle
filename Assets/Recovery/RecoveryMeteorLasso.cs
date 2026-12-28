using System.Collections.Generic;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Video;

[DefaultExecutionOrder(350)]
public sealed class RecoveryMeteorLasso : MonoBehaviour
{
    public const string GiftName = "MeteorLasso";
    const float SweepStart = .85f, SweepEnd = SweepStart + 5f;
    const float SweepDuration = SweepEnd + .25f;
    public const float IntroDuration = 10.08f;
    public const float Duration = IntroDuration + SweepDuration;
    const int SweepSamplesPerSecond = 60;
    const int PhysicsSamplesPerSecond = 30;
    const double CutBudgetSeconds = .0015;
    const int RingSegments = 24;
    public static RecoveryMeteorLasso Active { get; private set; }
    internal static bool CoversHud => Active && Active.movie;
    internal static bool BlocksInput(PhysicsPlayerController player) => CoversHud && Active.owner == player;
    internal static bool SuppressesSceneRendering => CoversHud && Active.lastFrame >= 0 && !Active.beamPositioned && !Active.paused;
    internal RecoveryViewerGifts.Sender GiftSender;
    internal Transform Meteor => target;
    internal int Removed => removed;
    internal bool Sweeping(HaystackDirector farm) => pile == farm && elapsed >= SweepStart;

    PhysicsPlayerController owner;
    HaystackDirector pile;
    Terrain[] terrainTiles;
    Transform target;
    Vector3 beamStart, beamEnd;
    float radius, craterRadius, elapsed;
    int cutIntervals, nextCut, cutBase, removed;
    // Discard the candidate lists with this gift. Restoring any hidden straw
    // invalidates them because an omitted ID can become available again.
    readonly Dictionary<int, List<int>> remainingByCell = new();
    int removalRevision;

    internal Dictionary<int, List<int>> RemainingCandidates(int revision)
    {
        if (revision != removalRevision) remainingByCell.Clear();
        removalRevision = revision;
        return remainingByCell;
    }

    readonly List<int> meteorCells = new List<int>(256);
    readonly HashSet<int> cutColumns = new HashSet<int>(), scorchedColumns = new HashSet<int>();
    IEnumerator<int> excavation;
    static readonly Unity.Profiling.ProfilerMarker CutMarker = new Unity.Profiling.ProfilerMarker("Starship.Cut");

    static Material beamMaterial;
    static AudioClip hum;
    // One billboard per scene. All bursts share the same texture and sprites.
    const float ImpactDuration = .38f, ImpactInterval = .44f;
    static Sprite[] impactFrames;
    static SpriteRenderer impact;
    float impactStarted = -10f;
    Vector3 impactPoint, cutPoint;
    float impactSize;
    LineRenderer halo, core, ring;
    AudioSource sound;
    bool paused;

    static VideoPlayer preparedIntro;

    internal static void PrepareIntro(Transform panel)
    {
        PreloadEffects();
        if (preparedIntro || !System.IO.File.Exists(IntroPath)) return;
        var standby = new GameObject("Starship intro standby");
        standby.transform.SetParent(panel, false);
        preparedIntro = CreatePlayer(standby);
        preparedIntro.Prepare();
    }

    static void PreloadEffects()
    {
        if (!beamMaterial)
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader) beamMaterial = new Material(shader) { name = "Starship light", hideFlags = HideFlags.DontSave };
        }
        PrepareImpact();
        if (hum) return;
        const int rate = 22050;
        var samples = new float[rate / 5];
        for (int i = 0; i < samples.Length; i++)
        {
            float phase = 2f * Mathf.PI * i / rate;
            samples[i] = .22f * Mathf.Sin(65f * phase) + .08f * Mathf.Sin(195f * phase);
        }
        hum = AudioClip.Create("Starship beam hum", samples.Length, 1, rate, false);
        hum.SetData(samples, 0);
        hum.hideFlags = HideFlags.DontSave;
    }

    static void PrepareImpact()
    {
        if (impactFrames == null || !impactFrames[0])
        {
            var sheet = Resources.Load<Texture2D>("StarshipImpact");
            if (!sheet) return;
            // Use the bright opening and early smoke of the 5 x 5 sheet.
            // Inset the sample rectangle to keep adjacent frames out.
            impactFrames = new Sprite[14];
            float tile = sheet.width / 5f;
            for (int i = 0; i < impactFrames.Length; i++)
            {
                var rect = new Rect(i % 5 * tile + 2, (4 - i / 5) * tile + 2, tile - 4, tile - 4);
                impactFrames[i] = Sprite.Create(sheet, rect, new Vector2(.5f,.5f),
                    tile - 4, 0, SpriteMeshType.FullRect);
            }
        }
        if (impact) return;
        impact = new GameObject("Starship impact").AddComponent<SpriteRenderer>();
        impact.enabled = false;
        impact.sprite = impactFrames[0];
        if (beamMaterial) impact.sharedMaterial = beamMaterial;
        impact.shadowCastingMode = ShadowCastingMode.Off;
        impact.receiveShadows = false;
        impact.lightProbeUsage = LightProbeUsage.Off;
        impact.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    void UpdateImpact(bool cleared)
    {
        if (!impact) return;
        var camera = owner.ViewCamera;
        if (!camera) { impact.enabled = false; return; }
        float age = elapsed - impactStarted;
        if (cleared && age >= ImpactInterval)
        {
            impactStarted = elapsed;
            age = 0f;
            // Leave each burst at the struck spot while the beam moves on.
            impactPoint = cutPoint;
            float distance = Vector3.Distance(camera.transform.position, impactPoint);
            impactSize = Mathf.Min(craterRadius * 1.25f, distance * .38f);
            impact.flipX = !impact.flipX;
        }
        if (age >= ImpactDuration)
        {
            if (impact.enabled) impact.enabled = false;
            return;
        }
        float t = age / ImpactDuration;
        impact.sprite = impactFrames[(int)(t * impactFrames.Length)];
        impact.color = new Color(1, 1, 1, 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.30f, 1f, t)));
        impact.transform.SetPositionAndRotation(impactPoint + Vector3.up * (impactSize * (.22f + .14f * t)),
            camera.transform.rotation);
        impact.transform.localScale = Vector3.one * impactSize;
        impact.enabled = true;
    }

    public void Begin(PhysicsPlayerController player, HaystackDirector director)
    {
        owner = player;
        pile = director;
        Active = this;
        int rate = pile.UsesPhysicsPile ? PhysicsSamplesPerSecond : SweepSamplesPerSecond;
        cutIntervals = Mathf.CeilToInt((SweepEnd - SweepStart) * rate);
        radius = Mathf.Max(3, pile.DomeRadius);
        craterRadius = Mathf.Clamp(radius * .27f, .9f, 12f);
        terrainTiles = Terrain.activeTerrains;
        PreloadEffects();
        movie = preparedIntro;
        preparedIntro = null;
        target = movie ? movie.transform : new GameObject().transform;
        target.SetParent(null, false);
        target.name = "Starship beam target";
        if (beamMaterial)
        {
            halo = Line("Blue shaft", 2, new Color(.04f,.57f,1f,.48f));
            core = Line("White core", 2, new Color(.82f,1f,1f,1f));
            ring = Line("Contact ring", RingSegments, new Color(.16f,.9f,1f,.94f));
            ring.loop = true;
            for (int i = 0; i < RingSegments; i++)
            {
                float angle = i * 2f * Mathf.PI / RingSegments;
                ring.SetPosition(i, new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle)));
            }
            ring.transform.localScale = Vector3.one * craterRadius * .55f;
            Vector3 top = Vector3.up * Mathf.Max(45f, radius * 2f);
            halo.SetPosition(1, top);
            core.SetPosition(1, top);
        }
        sound = target.gameObject.AddComponent<AudioSource>();
        sound.clip = hum;
        sound.loop = true;
        sound.volume = 0;
        Draw(pile.DomeCenterWorld, 0);
        StartIntro();
    }

    const float RevealLead = .75f;
    const float FadeSeconds = .36f;
    VideoPlayer movie;
    RenderTexture picture;
    Camera hiddenCamera;
    int savedMask;
    bool movieFinished, beamPositioned, resumeMovie;
    float movieDeadline, fadeRemaining = FadeSeconds;
    long lastFrame = -1;
    internal bool PlayedIntro { get; private set; }

    static string IntroPath => System.IO.Path.Combine(GiftCastArt.Folder, "Meteor-intro.mp4");

    static VideoPlayer CreatePlayer(GameObject host)
    {
        var player = host.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.isLooping = false;
        player.waitForFirstFrame = true;
        player.skipOnDrop = true;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.audioOutputMode = VideoAudioOutputMode.Direct;
        player.url = new System.Uri(IntroPath).AbsoluteUri;
        return player;
    }

    void StartIntro()
    {
        if (!System.IO.File.Exists(IntroPath))
        {
            Debug.LogError("[Starship] Missing intro: " + IntroPath);
            StartSweep();
            return;
        }

        picture = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32);
        picture.Create();
        if (!movie) movie = CreatePlayer(target.gameObject);
        movie.targetTexture = picture;
        movie.loopPointReached += OnMovieEnd;
        movie.errorReceived += OnMovieError;
        RenderPipelineManager.beginCameraRendering += HideCoveredCamera;
        RenderPipelineManager.endCameraRendering += RestoreCamera;
        movieDeadline = Time.realtimeSinceStartup + 10f;
        pile.StopHeldToolForIntro(owner);
        GameplayBackgroundMusic.PauseCurrent();
        movie.Play();
    }

    void OnMovieEnd(VideoPlayer player)
    {
        PlayedIntro = lastFrame >= 0;
        movieFinished = true;
    }

    void OnMovieError(VideoPlayer player, string message)
    {
        Debug.LogError("[Starship] Video playback failed: " + message);
        movieFinished = true;
    }

    void HideCoveredCamera(ScriptableRenderContext context, Camera camera)
    {
        if (!SuppressesSceneRendering || !owner || camera != owner.ViewCamera || hiddenCamera) return;
        hiddenCamera = camera;
        savedMask = camera.cullingMask;
        camera.cullingMask = 0;
    }

    void RestoreCamera(ScriptableRenderContext context, Camera camera)
    {
        if (hiddenCamera && camera == hiddenCamera)
        {
            camera.cullingMask = savedMask;
            hiddenCamera = null;
        }
    }

    void UpdateIntro()
    {
        float now = Time.realtimeSinceStartup;
        if (movie.frame >= 0 && movie.frame != lastFrame)
        {
            lastFrame = movie.frame;
            movieDeadline = now + 5f;
        }
        if (movieFinished || now >= movieDeadline)
        {
            if (!movieFinished)
                Debug.LogWarning("[Starship] Video stalled at frame " + lastFrame);
            StartSweep();
            return;
        }
        if (lastFrame < 0 || movie.length <= 0) return;

        // Resume the farm under the opaque movie before fading the moving image.
        float remaining = (float)(movie.length - movie.time);
        if (remaining <= RevealLead) PrepareBeam();
        if (remaining <= FadeSeconds)
        {
            fadeRemaining = Mathf.Clamp(Mathf.Min(remaining, fadeRemaining - Time.unscaledDeltaTime), 0, FadeSeconds);
            if (movie.audioTrackCount > 0)
                movie.SetDirectAudioVolume(0, fadeRemaining / FadeSeconds);
        }
    }

    void PrepareBeam()
    {
        if (beamPositioned) return;
        PositionBeam();
        Draw(beamStart, 0);
        beamPositioned = true;
    }

    void StartSweep()
    {
        PrepareBeam();
        ReleaseIntro();
        sound.Play();
    }

    void ReleaseIntro()
    {
        RenderPipelineManager.beginCameraRendering -= HideCoveredCamera;
        RenderPipelineManager.endCameraRendering -= RestoreCamera;
        RestoreCamera(default, hiddenCamera);
        if (movie)
        {
            movie.loopPointReached -= OnMovieEnd;
            movie.errorReceived -= OnMovieError;
            if (movie.isPlaying) movie.Pause();
            movie.targetTexture = null;
            // The decoder belongs to the target. Dispose it with the target after the sweep.
            movie = null;
        }
        if (picture) Destroy(picture);
        picture = null;
    }

    void OnGUI()
    {
        if (!movie || lastFrame < 0 || !picture || paused || Event.current.type != EventType.Repaint) return;
        int depth = GUI.depth;
        Color color = GUI.color;
        Matrix4x4 matrix = GUI.matrix;
        GUI.depth = -500;
        GUI.matrix = Matrix4x4.identity;
        GUI.color = new Color(1, 1, 1, Mathf.SmoothStep(0, 1, fadeRemaining / FadeSeconds));
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), picture, ScaleMode.ScaleAndCrop, true);
        GUI.matrix = matrix;
        GUI.color = color;
        GUI.depth = depth;
    }

    LineRenderer Line(string label, int count, Color color)
    {
        var line = new GameObject(label).AddComponent<LineRenderer>();
        line.transform.SetParent(target, false);
        line.useWorldSpace = false;
        line.sharedMaterial = beamMaterial;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.lightProbeUsage = LightProbeUsage.Off;
        line.reflectionProbeUsage = ReflectionProbeUsage.Off;
        line.positionCount = count;
        line.SetPosition(0, Vector3.zero);
        line.startColor = line.endColor = color;
        return line;
    }

    void Draw(Vector3 hit, float strength)
    {
        // The cut opens a trench below the original dome surface. Keep the shaft visible down to its floor.
        hit.y = Ground(hit) + .12f;
        target.position = hit;
        sound.volume = strength;
        if (!halo) return;
        float width = Mathf.Clamp(craterRadius * .36f, .65f, 3f) * strength;
        halo.widthMultiplier = width;
        core.widthMultiplier = width * .35f;
        ring.widthMultiplier = width * .09f;
    }

    Vector3 BeamPosition(float fraction)
    {
        // Ease only at the ends so the beam crosses the thick middle at a steady speed.
        const float ramp = .15f;
        float distance = fraction - ramp * .5f;
        if (fraction < ramp) distance = fraction * fraction / (2f * ramp);
        else if (fraction > 1f - ramp)
        {
            float remaining = 1f - fraction;
            distance = 1f - ramp - remaining * remaining / (2f * ramp);
        }
        return Vector3.Lerp(beamStart, beamEnd, distance / (1f - ramp));
    }

    void Update()
    {
        if (!target || !pile || pile.IsVictory || pile.IsPileResetting || !owner || !owner.IsSpawned)
        {
            Destroy(this);
            return;
        }
        if (LocalPauseSettingsService.Instance?.IsPauseMenuOpen == true)
        {
            if (!paused)
            {
                resumeMovie = movie && movie.isPlaying;
                if (resumeMovie) movie.Pause();
                sound.Pause();
            }
            if (movie && movie.isPlaying)
            {
                movie.Pause();
                resumeMovie = true;
            }
            movieDeadline = Time.realtimeSinceStartup + 10f;
            paused = true;
            return;
        }
        if (paused)
        {
            paused = false;
            if (movie && resumeMovie) movie.Play();
            else if (!movie) sound.UnPause();
        }
        if (movie)
        {
            UpdateIntro();
            return;
        }
#if UNITY_EDITOR
        bool cutting = (ProfileMode & 2) != 0;
#else
        bool cutting = true;
#endif
        if (Time.deltaTime > 0f) elapsed += Mathf.Min(Time.smoothDeltaTime, .05f);
        // The physics pile can consume only one cut per frame. Keep the light
        // within one sample of the actual cut even when a frame takes longer.
        if (cutting && pile.UsesPhysicsPile && nextCut <= cutIntervals)
            elapsed = Mathf.Min(elapsed, SweepStart + (nextCut + 1) * (SweepEnd - SweepStart) / cutIntervals);
        float progress = Mathf.InverseLerp(SweepStart, SweepEnd, elapsed);
        int beforeCut = removed;
        if (cutting && elapsed >= SweepStart) AdvanceCut(progress);
        UpdateImpact(removed > beforeCut);
        float strength = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.65f,elapsed));
        if (!cutting || (nextCut > cutIntervals && excavation == null))
            strength *= 1f - Mathf.SmoothStep(0,1,Mathf.InverseLerp(SweepEnd,SweepDuration,elapsed));
        Draw(BeamPosition(progress), strength);
        if (elapsed < SweepDuration || (cutting && (excavation != null || nextCut <= cutIntervals))) return;
#if UNITY_EDITOR
        LogCutProfile();
#endif
        Destroy(this);
    }

    void AdvanceCut(float progress)
    {
        if (excavation == null && nextCut > progress * cutIntervals) return;
        long stamp = System.Diagnostics.Stopwatch.GetTimestamp();
        long deadline = stamp + (long)(CutBudgetSeconds * System.Diagnostics.Stopwatch.Frequency);
        using var sample = CutMarker.Auto();
        // Several samples can fall in one rendered frame. Share a budget across them
        // and resume unfinished work next frame without leaving gaps in the trench.
        do
        {
            if (excavation == null)
            {
                if (nextCut > progress * cutIntervals) break;
                Vector3 hit = BeamPosition(nextCut / (float)cutIntervals);
                float ground = Ground(hit);
                hit.y = Mathf.Max(ground, Surface(hit));
                cutPoint = hit;
                excavation = pile.ExcavateMeteorCraterServer(hit + Vector3.up * craterRadius,
                    new Vector3(hit.x, ground, hit.z), craterRadius * .55f, cutColumns, scorchedColumns, meteorCells);
                cutBase = removed;
                nextCut++;
            }
            if (excavation.MoveNext())
            {
                removed = cutBase + excavation.Current;
                // A physics blast runs as one operation. Never stack two in a frame.
                if (pile.UsesPhysicsPile) break;
            }
            else
            {
                excavation.Dispose();
                excavation = null;
            }
        }
        while (System.Diagnostics.Stopwatch.GetTimestamp() < deadline);
        if (GiftSender != null) GiftSender.Removed = removed;
#if UNITY_EDITOR
        double cost = (System.Diagnostics.Stopwatch.GetTimestamp()-stamp)*1000.0/System.Diagnostics.Stopwatch.Frequency;
        totalCutMs += cost;
        maxCutMs = System.Math.Max(cost,maxCutMs);
        cutSteps++;
#endif
    }

    void OnDisable()
    {
        ReleaseIntro();
        excavation?.Dispose();
        excavation = null;
        if (Active == this)
        {
            if (impact) impact.enabled = false;
            Active = null;
        }
        if (target) Destroy(target.gameObject);
    }

    float Surface(Vector3 p)
    {
        if(pile.PhysicsHay!=null)return pile.PhysicsHay.SurfaceHeight(p);
        Vector3 c=pile.DomeCenterWorld;
        return c.y+pile.DomeHeight*Mathf.Sqrt(Mathf.Clamp01(1-Vector3.ProjectOnPlane(p-c,Vector3.up).sqrMagnitude/(radius*radius)));
    }
    float Ground(Vector3 p)
    {
        foreach(var terrain in terrainTiles){
            if(!terrain)continue;
            Vector3 d=p-terrain.transform.position, ext=terrain.terrainData.size;
            if(d.x>=0 && d.z>=0 && d.x<=ext.x && d.z<=ext.z)
                return terrain.SampleHeight(p)+terrain.transform.position.y;
        }
        return pile.DomeCenterWorld.y;
    }
    // Repeated gifts from the same spot otherwise retrace an already empty trench.
    static readonly float[] SweepAngles = { 0, 32, -32, 64, -64, 90, -90 };
    static int previousPile, nextAngle;
    static Vector3 previousStart;
    static long previousHay;

    void PositionBeam()
    {
        Vector3 center = pile.DomeCenterWorld;
        Vector3 position = owner.transform.position;
        Vector3 outward = Vector3.ProjectOnPlane(position - center, Vector3.up);
        Vector3 forward = Vector3.ProjectOnPlane(owner.ViewCamera.transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < .5f) forward = outward.sqrMagnitude > .01f ? -outward.normalized : Vector3.forward;
        if (outward.magnitude <= radius)
        {
            Vector3 side = outward.sqrMagnitude > .01f ? outward.normalized : -forward;
            position = center + side * (radius + 2.5f);
            position.y = Ground(position) + .35f;
            forward = -side;
            owner.ServerCommandTeleport(position, Quaternion.LookRotation(forward).eulerAngles.y);
        }
#if UNITY_EDITOR
        initialHay=pile.RemainingPileHay;
#endif
        beamStart = position + forward * 1.5f;
        Vector3 throughPile = Vector3.ProjectOnPlane(center - beamStart, Vector3.up);
        if (previousPile != pile.GetInstanceID() || pile.RemainingPileHay > previousHay ||
            (beamStart - previousStart).sqrMagnitude > craterRadius * craterRadius)
            nextAngle = 0;
        previousPile = pile.GetInstanceID();
        previousStart = beamStart;
        previousHay = pile.RemainingPileHay;
        Vector3 direction = Quaternion.AngleAxis(SweepAngles[nextAngle], Vector3.up) * throughPile.normalized;
        nextAngle = (nextAngle + 1) % SweepAngles.Length;
        beamEnd = center + direction * (radius + 1f);
    }
#if UNITY_EDITOR
    public static int ProfileMode = 3;
    public bool LaserVisible => elapsed >= SweepStart;
    public bool SweepWindow => elapsed >= SweepStart && elapsed < SweepEnd;
    long initialHay;
    int cutSteps;
    double totalCutMs, maxCutMs;
    void LogCutProfile(){
        if (!System.IO.File.Exists("Temp/RecoveryEditorProbe/starship.run"))return;
        System.IO.File.AppendAllText("Temp/RecoveryEditorProbe/starship-cuts.csv",
            $"{ProfileMode},{initialHay},{beamStart:F1},{beamEnd:F1},{removed},{cutSteps},{totalCutMs:F2},{maxCutMs:F2}\n");
    }
#endif
}
