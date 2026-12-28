using System.Collections;
using System.Collections.Generic;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;

// Gift attribution reveals coloured regions on the existing pile geometry.
public sealed class RecoveryHayEngraving : MonoBehaviour
{
    UnityEngine.Video.VideoPlayer movie;
    bool ended;
    UnityEngine.UI.RawImage screen;
    Texture2D curtain;
    AudioSource soundtrack;
    float opening = -1;
    static RecoveryHayEngraving showing;
    internal static bool CoversHud => showing && showing.screen;
    void ClearScreen() {
        if (showing == this) showing = null;
        if (screen) { screen.enabled = false; screen.texture = null; }
        opening = -1;
    }
    void BuildScreen(string directory) {
        var layer = new GameObject("Engraving film",typeof(RectTransform),typeof(Canvas));
        layer.transform.SetParent(transform,false);
        var canvas = layer.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;
        var quad = new GameObject("Fire reveal",typeof(RectTransform),typeof(UnityEngine.UI.RawImage));
        quad.transform.SetParent(layer.transform,false);
        screen = quad.GetComponent<UnityEngine.UI.RawImage>();

        screen.enabled = false;
        screen.raycastTarget = false;
        var rect = screen.rectTransform;
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        string file = System.IO.Path.Combine(directory,"fire-reveal.png");
        if (System.IO.File.Exists(file)) {
            curtain = new Texture2D(2,2,TextureFormat.RGBA32,false);
            curtain.LoadImage(System.IO.File.ReadAllBytes(file),true);
        }
    }
    static RecoveryHayEngraving introOwner;
    internal static bool IntroBusy => introOwner;
    internal static bool OpaqueFilm => introOwner && introOwner.screen && introOwner.screen.enabled && introOwner.opening < 0;
    void EndMovie(UnityEngine.Video.VideoPlayer source) { ended = true; }
    void FailMovie(UnityEngine.Video.VideoPlayer source,string error) { Debug.LogWarning(error); ended = true; }
    void CloseMovie() {
        if (introOwner == this) introOwner = null;
        if (movie) GameplayBackgroundMusic.StopVideo(movie);
    }
    internal void PrepareFilm() {
        if (movie) {
            if (!movie.isPrepared && !movie.isPlaying) movie.Prepare();
            return;
        }
        string path = System.IO.Path.Combine(Application.streamingAssetsPath,"HayEngraving","intro.mp4");
        if (!System.IO.File.Exists(path)) return;
        BuildScreen(System.IO.Path.GetDirectoryName(path));
        movie = gameObject.AddComponent<UnityEngine.Video.VideoPlayer>();
        movie.playOnAwake = false;
        movie.renderMode = UnityEngine.Video.VideoRenderMode.APIOnly;
        movie.audioOutputMode = UnityEngine.Video.VideoAudioOutputMode.AudioSource;
        soundtrack = gameObject.AddComponent<AudioSource>();
        soundtrack.spatialBlend = 0;
        movie.SetTargetAudioSource(0,soundtrack);
        movie.url = new System.Uri(path).AbsoluteUri;
        movie.loopPointReached += EndMovie;
        movie.errorReceived += FailMovie;
        movie.Prepare();
    }
    IEnumerator Intro() {
        PrepareFilm();
        if (!movie) yield break;
        Debug.Log("[HayEngraving] prepared at trigger=" + movie.isPrepared);
        showing = this;
        introOwner = this;
        ended = false;
        GameplayBackgroundMusic.PlayVideo(movie);
        long frame = -1;
        float deadline = Time.realtimeSinceStartup + 8f;
        while (!ended && Time.realtimeSinceStartup < deadline) {
            if (movie.frame > frame) { frame = movie.frame; deadline = Time.realtimeSinceStartup + 4f; }
            yield return null;
        }
        Debug.Log("[HayEngraving] intro last frame=" + frame);
        if (frame >= 0 && curtain) opening = Time.time;
        else ClearScreen();
        CloseMovie();
    }
    void LateUpdate() {
        if (!screen || showing != this) return;
        float ratio = Screen.width / (float)Mathf.Max(1,Screen.height) / (16f/9f);
        float w = Mathf.Min(1,ratio), h = Mathf.Min(1,1/ratio);
        var uv = new Rect((1-w)*.5f,(1-h)*.5f,w,h);
        if (opening >= 0) {
            float t = (Time.time-opening)/1.05f;
            if (t >= 1) { ClearScreen(); PrepareFilm(); return; }
            int cell = Mathf.Clamp((int)(t*36),0,35);
            screen.texture = curtain;
            uv = new Rect((cell%6+uv.x)/6,(5-cell/6+uv.y)/6,uv.width/6,uv.height/6);
        } else if (movie && movie.frame >= 0 && movie.texture) screen.texture = movie.texture;
        screen.uvRect = uv;
        screen.enabled = screen.texture != null;
    }
    Font identityFont;
    string cachedName;
    Texture2D cachedMask;
    readonly System.Collections.Generic.HashSet<System.Action> pendingStarts = new();
    public static void Enqueue(string nickname, RecoveryViewerGifts viewers=null, RecoveryViewerGifts.Sender sender=null, System.Action interrupted=null)
    {
        var director = HaystackDirector.ActiveLocalDirector;
        if (!director || !director.IsServer) { interrupted?.Invoke(); return; }
        var effect = director.GetComponent<RecoveryHayEngraving>();
        if (!effect) effect = director.gameObject.AddComponent<RecoveryHayEngraving>();
        if(interrupted!=null)effect.pendingStarts.Add(interrupted);
        effect.StartCoroutine(effect.Carve(nickname,viewers,sender,interrupted));
    }
    void Update()
    {
        var director = GetComponent<HaystackDirector>();
        if (!director.IsPileResetting && !director.IsVictory) return;
        CancelEngraving();
    }

    internal void CancelEngraving()
    {
        RetryPendingStarts();
        StopAllCoroutines(); if (introOwner == this) CloseMovie(); ClearScreen();
        ClearMarks(includeScorch: true);
    }
    void ClearMarks(bool includeScorch)
    {
        foreach (var mark in GetComponentsInChildren<RecoveryEngravingMark>())
        {
            if (mark.Scorched && !includeScorch) continue;
            mark.gameObject.SetActive(false);
            Destroy(mark.gameObject);
        }
    }
    internal Texture2D LetterMask(string nickname)
    {
        if (cachedMask && cachedName == nickname) return cachedMask;
        if (cachedMask) Destroy(cachedMask);
        cachedMask = CreateLetterMask(nickname, FontStyle.Normal);
        cachedName = nickname;
        return cachedMask;
    }

    Font FallbackFont()
    {
        if (!identityFont)
            identityFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Microsoft YaHei", "Yu Gothic", "Malgun Gothic", "Leelawadee UI", "Arial" }, 96);
        return identityFont;
    }

    Font NicknameFont(string nickname)
    {
        var catalog = GameLocalization.Catalog;
        if (!catalog) return FallbackFont();

        var fonts = new[]
        {
            catalog.Source(GameLocalization.CurrentCode), catalog.latinSource,
            catalog.chineseSource, catalog.Source("zh-Hant"), catalog.japaneseSource,
            catalog.koreanSource, catalog.Source("th")
        };
        Font best = null;
        int fewestMissing = int.MaxValue;
        foreach (var font in fonts)
        {
            if (!font) continue;
            int missing = 0;
            foreach (char character in nickname)
                if (!char.IsWhiteSpace(character) && !font.HasCharacter(character)) missing++;
            if (missing == 0) return font;
            if (missing >= fewestMissing) continue;
            fewestMissing = missing;
            best = font;
        }
        var fallback = FallbackFont();
        if (!fallback) return best;
        int missingFallback = 0;
        foreach (char c in nickname)
            if (!char.IsWhiteSpace(c) && !fallback.HasCharacter(c)) missingFallback++;
        return missingFallback < fewestMissing ? fallback : best;
    }

    Texture2D CreateLetterMask(string nickname, FontStyle style)
    {
        Font font = NicknameFont(nickname);
        using (var generator = new TextGenerator())
        {
            var settings = new TextGenerationSettings { font=font, fontSize=96, fontStyle=style, richText=false, scaleFactor=1, lineSpacing=1, color=Color.white,
                textAnchor=TextAnchor.MiddleCenter, horizontalOverflow=HorizontalWrapMode.Overflow, verticalOverflow=VerticalWrapMode.Overflow,
                generationExtents=new Vector2(4096,256), generateOutOfBounds=true, alignByGeometry=true };
            generator.Populate(nickname, settings);
            var vertices = generator.verts;
            int count = vertices.Count;
            Vector2 low = new Vector2(float.MaxValue,float.MaxValue), high = new Vector2(float.MinValue,float.MinValue);
            for (int i=0;i+3<count;i+=4)
            {
                Vector2 origin=vertices[i].position;
                Vector2 edgeA=(Vector2)vertices[i+1].position-origin, edgeB=(Vector2)vertices[i+3].position-origin;
                if (edgeA.sqrMagnitude<.001f || edgeB.sqrMagnitude<.001f) continue;
                for (int corner=i;corner<i+4;corner++)
                {
                    low=Vector2.Min(low,vertices[corner].position);
                    high=Vector2.Max(high,vertices[corner].position);
                }
            }
            if (low.x>high.x) { low=Vector2.zero; high=Vector2.one; }
            Vector2 center=(low+high)*.5f;
            float height=Mathf.Max(1,Mathf.Max(high.y-low.y,(high.x-low.x)/4)*1.2f);
            float width=height*4;
            const int w = 512, h = 128;
            var target = RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = target;
                GL.Clear(false,true,Color.clear);
                GL.PushMatrix();
                try
                {
                    GL.LoadPixelMatrix(0,w,0,h);
                    font.material.SetPass(0);
                    GL.Begin(GL.QUADS);
                    GL.Color(Color.white);
                    for(int i=0;i<count-count%4;i++)
                    {
                        var vertex=vertices[i];
                        GL.TexCoord2(vertex.uv0.x,vertex.uv0.y);
                        GL.Vertex3(((vertex.position.x-center.x)/width+.5f)*w,
                            ((vertex.position.y-center.y)/height+.5f)*h,0);
                    }
                    GL.End();
                }
                finally { GL.PopMatrix(); }
                var mask=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
                mask.ReadPixels(new Rect(0,0,w,h),0,0,false);
                mask.Apply(false);
                return mask;
            }
            finally { RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target); }
        }
    }
    void RetryPendingStarts(){foreach(var retry in pendingStarts)retry();pendingStarts.Clear();}
    void OnDestroy() { RetryPendingStarts(); ClearScreen(); CloseMovie(); if (curtain) Destroy(curtain); if (screen && screen.canvas) Destroy(screen.canvas.gameObject); if (soundtrack) Destroy(soundtrack); if (movie) Destroy(movie); if(cachedMask)Destroy(cachedMask);if(identityFont)Destroy(identityFont); }
    IEnumerator Carve(string nickname, RecoveryViewerGifts viewers, RecoveryViewerGifts.Sender sender,System.Action interrupted)
    {
        var director=GetComponent<HaystackDirector>();
        yield return Intro();
        long target = director.RemainingPileHay / 2;
        long removed = director.ClearEngravingHayServer(target);
        if (sender != null) sender.Removed += removed;
        Debug.Log($"[HayEngraving] target={target} removed={removed}");
        var mask = CreateLetterMask(nickname, FontStyle.Bold);
        var host=FarmBroadcastView.LocalView;
        var view=host ? host.GetComponent<PhysicsPlayerController>()?.ViewCamera : Camera.main;
        Vector3 feet=host ? host.transform.position : director.DomeCenterWorld;
        Vector3 front=Vector3.ProjectOnPlane(feet-director.DomeCenterWorld,Vector3.up).normalized;
        if(front.sqrMagnitude<.1f)front=view ? -Vector3.ProjectOnPlane(view.transform.forward,Vector3.up).normalized : Vector3.back;
        if(front.sqrMagnitude<.1f)front=Vector3.back;
        Vector3 right=Vector3.Cross(front,Vector3.up).normalized;
        var capsule=host ? host.GetComponent<CapsuleCollider>() : null;
        float height=capsule ? Mathf.Max(1f,capsule.bounds.size.y) : 1.8f;
        float width=Mathf.Min(22f,Mathf.Min(director.DomeRadius*1.65f,director.DomeHeight*2.2f));
        var heap=director.UsesPhysicsPile ? director.PhysicsHay : null;
        Vector3 center=director.DomeCenterWorld;
        float summit=heap!=null ? heap.SurfaceHeight(center) : center.y+director.DomeHeight;
        float lowestCenter=center.y+width*.125f+.12f;
        center.y=Mathf.Clamp(feet.y+height*1.15f,lowestCenter,Mathf.Max(lowestCenter,summit-.5f));
        mask.wrapMode = TextureWrapMode.Clamp;
        mask.filterMode = FilterMode.Bilinear;

        bool useGround = director.RemainingPileHay < 100 ||
            (heap != null && summit - heap.GroundHeight(center) < .5f);
        if (useGround)
        {
            center = director.DomeCenterWorld;
            if (TerrainSandService.TryGetTerrainHeight(center, out float groundY)) center.y = groundY;
        }

        if (!useGround && heap != null && director.TryGetComponent<RecoveryBlindbox>(out var blindbox)
            && blindbox.TryBounds(out var modelBounds))
        {
            // Leave the full model width plus a margin clear from the current viewing direction.
            float modelHalfWidth = Vector3.Dot(modelBounds.extents,
                new Vector3(Mathf.Abs(right.x), 0f, Mathf.Abs(right.z)));
            float modelOffset = Vector3.Dot(modelBounds.center - center, right);
            float room = director.DomeRadius * .83f - modelHalfWidth - Mathf.Abs(modelOffset);
            width = Mathf.Min(width, Mathf.Max(.5f, room - .45f));
            float separation = modelHalfWidth + width * .5f + .45f;
            Vector3 first = center + right * (modelOffset + separation);
            Vector3 second = center + right * (modelOffset - separation);
            center = heap.SurfaceHeight(first) >= heap.SurfaceHeight(second) ? first : second;
            center.y = Mathf.Min(center.y, heap.SurfaceHeight(center) - width * .125f);
        }

        var markObject = new GameObject("Grass nickname colour · " + nickname);
        markObject.transform.SetParent(transform, false);
        var mark = markObject.AddComponent<RecoveryEngravingMark>();
        mark.OnGround = useGround;
        mark.Mask = mask;
        mark.Right = right;
        mark.Front = front;
        mark.ExpiresAt = Time.time + 10f;
        var names = RecoveryEngravingMark.Active.FindAll(entry =>
            entry && entry.Mask && !entry.Scorched && entry.OnGround == useGround && entry.transform.parent == transform);
        float band = width * .32f * names.Count;
        float spacing = band / names.Count;
        for (int i = 0; i < names.Count; i++)
        {
            var row = names[i];
            row.Height = Mathf.Min(width / 4f, spacing * .9f);
            row.Width = row.Height * 4f;
            row.Center = center + Vector3.up * (((names.Count - 1) * .5f - i) * spacing);
        }
        if(viewers && sender != null)
        {
            var pin = new GameObject("Engraving label").transform;
            pin.SetParent(markObject.transform,false);
            pin.position = useGround ? center : mark.Center + front * director.DomeRadius * .8f;
            viewers.Present("HayEngraving",sender,10f,pin);
        }
        mark.Radius = director.DomeRadius * 1.5f;
        Vector3 outside = mark.Center + front * (mark.Radius + 3f);
        mark.ViewCenter = useGround ? center : heap != null && heap.Raycast(new Ray(outside,-front),mark.Radius+3f,out Vector3 face)
            ? face : mark.Center + front * director.DomeRadius * .8f;
        foreach (var row in names) { row.BindProjection(); row.BindInk(heap); }
        pendingStarts.Remove(interrupted);
        mark.Progress = 1;
        mark.FlamePoint = mark.ViewCenter;
        mark.RevealUntil = useGround ? mark.ExpiresAt : Time.time + 5.1f;
        if (useGround)
        {
            RecoveryGiftSound.Play("engrave-end", center, volume: .65f);
            yield break;
        }
        var flames = markObject.AddComponent<RecoveryEngravingFlames>();
        flames.Initialize();
        flames.LightStrokes(mark,heap);
        RecoveryGiftSound.Play("engrave-end", mark.Center, volume: .65f);
        while (mark && Time.time < mark.RevealUntil) {
            for (int i = 0; i < 4; i++)
                flames.EmitAt(mark, heap, Random.Range(0,mask.width),0,mask.width);
            yield return new WaitForSecondsRealtime(.09f);
        }
        Debug.Log("[HayEngraving] nickname=" + nickname + " original-grass-material-colour");

    }
}

public sealed class RecoveryEngravingMark : MonoBehaviour
{
    public static readonly List<RecoveryEngravingMark> Active = new List<RecoveryEngravingMark>();
    public static int Revision { get; private set; }
    public bool Scorched;
    internal bool OnGround;
    public float ExpiresAt;
    public Texture2D Mask;
    public Vector3 Center, Right, Front;
    public float Width, Height, Radius, Progress;
    internal Vector3 FlamePoint;
    internal Vector3 ViewCenter;
    internal float RevealUntil;
    internal static bool CameraBusy
    {
        get
        {
            if (RecoveryHayEngraving.IntroBusy) return true;
            foreach (var mark in Active)
                if (mark && !mark.Scorched && mark.Mask && (mark.Progress < 1f || Time.time < mark.RevealUntil)) return true;
            return false;
        }
    }
    void OnEnable() { Active.Add(this); Revision++; }
    static readonly Vector4[] scars = new Vector4[4];
    float publishedRadius = -1;
    static void PublishScars()
    {
        int count = 0;
        for (int i=Active.Count-1;i>=0 && count<scars.Length;i--)
        {
            var mark=Active[i];
            if (!mark || !mark.Scorched) continue;
            scars[count++]=new Vector4(mark.Center.x,mark.Center.y,mark.Center.z,mark.Radius);
        }
        Shader.SetGlobalVectorArray("_HarvestScars",scars);
        Shader.SetGlobalInt("_HarvestScarCount",count);
    }
    void LateUpdate()
    {
        if (ExpiresAt > 0 && Time.time >= ExpiresAt)
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }
        if (inkMesh) UpdateInk();
        if (!Scorched || Radius == publishedRadius) return;
        publishedRadius = Radius;
        PublishScars();
    }
    void OnDisable() { Active.Remove(this); Revision++; if (Scorched) PublishScars(); }
    void OnDestroy() { if (Mask) Destroy(Mask); if (inkMesh) Destroy(inkMesh); if (inkMaterial) Destroy(inkMaterial); }
    UnityEngine.UI.RawImage groundInk;

    internal void FrameGroundInk(Camera camera)
    {
        if (!groundInk)
        {
            var layer = new GameObject("Ground engraving", typeof(RectTransform), typeof(Canvas));
            layer.transform.SetParent(transform, false);
            var canvas = layer.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var graphic = new GameObject("Nickname", typeof(RectTransform), typeof(UnityEngine.UI.RawImage));
            graphic.transform.SetParent(layer.transform, false);
            groundInk = graphic.GetComponent<UnityEngine.UI.RawImage>();
            groundInk.texture = Mask;
            groundInk.color = new Color(1f, .66f, .18f);
            groundInk.raycastTarget = false;
        }

        // Project the ground rectangle into the overhead shot. The canvas keeps stray hay
        // from obscuring the lettering without removing any additional hay from gameplay.
        Vector2 corner = camera.WorldToScreenPoint(ViewCenter - Right * (Width * .5f) + Front * (Height * .5f));
        Vector2 opposite = camera.WorldToScreenPoint(ViewCenter + Right * (Width * .5f) - Front * (Height * .5f));
        var rect = groundInk.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = corner;
        rect.sizeDelta = opposite - corner;
    }
    const int InkColumns = 24, InkRows = 8;
    Mesh inkMesh;
    Material inkMaterial;
    HayHeightfield inkHeap;
    Vector2[] inkUV;
    Vector3[] inkVertices;
    internal bool HasSurfaceInk => OnGround || inkMesh;
    internal void BindInk(HayHeightfield heap)
    {
        if (OnGround || heap == null || inkMesh) return;
        inkHeap = heap;
        inkMesh = new Mesh { name = "Surface lettering" };
        inkMesh.MarkDynamic();
        inkUV = new Vector2[(InkColumns+1)*(InkRows+1)];
        inkVertices = new Vector3[inkUV.Length];
        var triangles = new int[InkColumns*InkRows*6];
        int t = 0;
        for (int y=0;y<=InkRows;y++)
        for (int x=0;x<=InkColumns;x++)
        {
            int i=y*(InkColumns+1)+x;
            inkUV[i]=new Vector2((float)x/InkColumns,(float)y/InkRows);
            if (x==InkColumns || y==InkRows) continue;
            triangles[t++]=i; triangles[t++]=i+InkColumns+1; triangles[t++]=i+1;
            triangles[t++]=i+1; triangles[t++]=i+InkColumns+1; triangles[t++]=i+InkColumns+2;
        }
        UpdateInk();
        inkMesh.uv=inkUV;
        inkMesh.triangles=triangles;
        gameObject.AddComponent<MeshFilter>().sharedMesh=inkMesh;
        inkMaterial=new Material(Shader.Find("Sprites/Default")) { mainTexture=Mask, color=new Color(1f,.66f,.18f,1f) };
        var renderer=gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=inkMaterial;
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
    }
    float[] inkTravel;
    void UpdateInk()
    {
        // Fixed glyph UVs, with only depth changing as the hay slides beneath each sample.
        // Each vertex remembers where the surface was and only marches a short window.
        // A miss falls back to the full ray, so the mesh still sits on the same hay.
        if (inkTravel == null || inkTravel.Length != inkVertices.Length) inkTravel = new float[inkVertices.Length];
        float limit = projectionDistance + Radius;
        for (int i=0;i<inkVertices.Length;i++)
        {
            var uv=inkUV[i];
            var plane=projectionCenter+Right*((uv.x-.5f)*Width)+projectionUp*((uv.y-.5f)*Height);
            var ray=new Ray(projectionEye,plane-projectionEye);
            Vector3 hit = default;
            float travel = inkTravel[i];
            bool found = travel > 0f && SnapInk(ray, travel, limit, out hit, out travel);
            if (!found)
            {
                found = inkHeap.Raycast(ray, limit, out hit);
                if (found) travel = Vector3.Distance(ray.origin, hit);
            }
            if (!found) hit = plane;
            inkTravel[i] = found ? travel : 0f;
            inkVertices[i]=transform.InverseTransformPoint(hit-ray.direction*.65f);
        }
        inkMesh.vertices=inkVertices;
        inkMesh.RecalculateBounds();
    }
    bool SnapInk(Ray ray, float guess, float limit, out Vector3 hit, out float travel)
    {
        hit = default;
        travel = guess;
        Vector3 dir = ray.direction.normalized;
        float start = Mathf.Max(0f, guess - 0.5f);
        float end = Mathf.Min(limit, guess + 0.5f);
        bool wasInside = inkHeap.InHay(ray.origin + dir * start);
        for (float t = start + 0.1f; t <= end; t += 0.1f)
        {
            bool inside = inkHeap.InHay(ray.origin + dir * t);
            if (inside && !wasInside)
            {
                float lo = t - 0.1f, hi = t;
                for (int n = 0; n < 8; n++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (inkHeap.InHay(ray.origin + dir * mid)) hi = mid;
                    else lo = mid;
                }
                travel = hi;
                hit = ray.origin + dir * hi;
                return true;
            }
            wasInside = inside;
        }
        return false;
    }
    Vector3 projectionEye, projectionCenter, projectionUp, projectionForward;
    float projectionDistance;
    internal void BindProjection()
    {
        projectionCenter = ViewCenter == Vector3.zero ? Center + Front * Radius * .55f : ViewCenter;
        float fov = Camera.main ? Camera.main.fieldOfView : 60f;
        float aspect = Camera.main ? Camera.main.aspect : 16f / 9f;
        projectionDistance = Mathf.Max(8f, Width * .76f / (Mathf.Tan(fov * Mathf.Deg2Rad * .5f) * Mathf.Max(.2f, aspect)));
        projectionEye = projectionCenter + Front * projectionDistance + Vector3.up * (projectionDistance * .22f);
        projectionForward = (projectionCenter - projectionEye).normalized;
        projectionDistance = Vector3.Distance(projectionCenter, projectionEye);
        projectionUp = Vector3.Cross(projectionForward, Right).normalized;
    }
    internal Vector3 FitSurfaceShot(Camera camera, out Vector3 focus)
    {
        focus = projectionCenter;
        float distance = projectionDistance;
        float vertical = Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f) * .82f;
        float horizontal = vertical * camera.aspect;
        var bounds = inkMesh ? inkMesh.bounds : new Bounds();
        int pointCount = inkMesh ? 8 : 4;
        for (int i = 0; i < pointCount; i++)
        {
            float x = (i & 1) == 0 ? -1f : 1f;
            float y = (i & 2) == 0 ? -1f : 1f;
            float z = (i & 4) == 0 ? -1f : 1f;
            Vector3 point = inkMesh
                ? transform.TransformPoint(bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z)))
                : projectionCenter + Right * (x * Width * .5f) + projectionUp * (y * Height * .5f);
            Vector3 offset = point - projectionCenter;
            float depth = Vector3.Dot(offset, projectionForward);
            float fit = Mathf.Max(Mathf.Abs(Vector3.Dot(offset, Right)) / horizontal,
                Mathf.Abs(Vector3.Dot(offset, projectionUp)) / vertical);
            distance = Mathf.Max(distance, Mathf.Max(fit, camera.nearClipPlane + .1f) - depth);
        }
        return projectionCenter - projectionForward * distance;
    }
    internal bool SurfacePoint(HayHeightfield heap, float u, float v, out Vector3 hit)
    {
        Vector3 plane = projectionCenter + Right * ((u - .5f) * Width) + projectionUp * ((v - .5f) * Height);
        return heap.Raycast(new Ray(projectionEye, (plane - projectionEye).normalized), projectionDistance + Radius, out hit);
    }
    // Each engraving owns an immutable, repeating RGBA32 mask. A new name
    // can have the same dimensions, so key the snapshot by texture identity.
    Texture2D sampledMask;
    Color32[] maskPixels;
    int maskWidth, maskHeight;

    bool MaskLit(float x, float y)
    {
        if (!ReferenceEquals(sampledMask, Mask))
        {
            maskPixels = Mask.GetPixels32();
            maskWidth = Mask.width;
            maskHeight = Mask.height;
            sampledMask = Mask;
        }

        // Unity CPU sampling places texel zero at UV zero.
        float u = x * maskWidth;
        float v = y * maskHeight;
        int left = Mathf.FloorToInt(u), bottom = Mathf.FloorToInt(v);
        float tx = u - left, ty = v - bottom;
        if (left == maskWidth) left = 0;
        if (bottom == maskHeight) bottom = 0;
        int right = left + 1 == maskWidth ? 0 : left + 1;
        int top = bottom + 1 == maskHeight ? 0 : bottom + 1;
        bottom *= maskWidth;
        top *= maskWidth;
        float a = Mathf.LerpUnclamped(maskPixels[bottom + left].r, maskPixels[bottom + right].r, tx);
        float b = Mathf.LerpUnclamped(maskPixels[top + left].r, maskPixels[top + right].r, tx);
        return Mathf.LerpUnclamped(a, b, ty) > 102f; // 0.4 * 255
    }

    public bool Contains(Vector3 point)
    {
        if (Scorched)
        {
            Vector3 offset = point - Center;
            return offset.sqrMagnitude < Radius * Radius;
        }
        if (!Mask) return false;
        Vector3 delta = point - Center;
        float x = Vector3.Dot(delta, Right) / Width + .5f;
        float depth = Vector3.Dot(delta, Front);
        float y = delta.y / Height + .5f;
        if (projectionDistance > 0f)
        {
            Vector3 ray = point - projectionEye;
            float forward = Vector3.Dot(ray, projectionForward);
            if (forward <= .01f) return false;
            Vector3 plane = projectionEye + ray * (projectionDistance / forward) - projectionCenter;
            x = Vector3.Dot(plane, Right) / Width + .5f;
            y = Vector3.Dot(plane, projectionUp) / Height + .5f;
        }
        return x >= 0 && x <= Progress && x <= 1 && y >= 0 && y <= 1 && depth >= 0 && depth <= Radius && MaskLit(x, y);
    }

}



