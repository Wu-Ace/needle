using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

// CC0 geometry from eugeneloza, OpenGameArt Cage [OpenDungeons].
// Keep the existing collision, confinement and release animation transforms.
public static class RecoveryLicensedCage
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    public const int DefaultSeconds = 10;
    [Serializable] public class Data { public Vector3[] vertices; public int[] triangles; }
    static Mesh mesh, door; static Material material; static object module;
    static FieldInfo[] cageFields;
    static readonly System.Collections.Generic.Dictionary<Type, FieldInfo[]> rootsByType = new();

    public static void Refresh(object mod)
    {
        if(mod==null)return;
        if(!ReferenceEquals(mod,module)) {
            module=mod;
            remainingMethod=mod.GetType().GetMethod("E",Flags);
            cageFields=mod.GetType().GetFields(Flags).Where(f=>f.FieldType.Name=="T").ToArray();
            rootsByType.Clear();
            remainingFrame=-1;
        }
        if(!mesh) {
            var path=Path.Combine(RecoveryArt.PayloadPath,"LicensedCage/cage.json");
            if(!File.Exists(path))return;
            var d=JsonUtility.FromJson<Data>(File.ReadAllText(path));
            var bodyFaces=new System.Collections.Generic.List<int>();
            var doorFaces=new System.Collections.Generic.List<int>();
            for(int i=0;i<d.triangles.Length;i+=3) {
                bool moving=true;
                for(int j=i;j<i+3;j++) {
                    var vertex=d.vertices[d.triangles[j]];
                    moving &= vertex.z>1.1f && Mathf.Abs(vertex.x)<0.55f;
                }
                var faces=moving?doorFaces:bodyFaces;
                for(int j=i;j<i+3;j++)faces.Add(d.triangles[j]);
            }
            mesh=MakeMesh("CC0 cage frame",d.vertices,bodyFaces.ToArray());
            door=MakeMesh("CC0 cage door bars",d.vertices,doorFaces.ToArray());
            material=RecoveryArt.MachineMaterial("Working",new Color(1.25f,1.18f,1.10f));
        }
        foreach(var f in cageFields) {
            var cage=f.GetValue(mod);if(cage==null)continue;
            var type=cage.GetType();
            if(!rootsByType.TryGetValue(type,out var roots))
                rootsByType[type]=roots=type.GetFields(Flags).Where(g=>g.FieldType==typeof(GameObject)).ToArray();
            foreach(var g in roots) {
                var root=g.GetValue(cage) as GameObject;
                if(!root)continue;
                bool installed=root.TryGetComponent<RecoveryCageVisual>(out _);
                if(!installed && !root.GetComponentInChildren<MeshRenderer>(true))continue;
                if(RecoveryGiftPanel.OriginalGift is "Jail" or "ReleaseJail")RecoveryGiftPanel.OriginalSender.Model=root.transform;
                if(!installed)root.AddComponent<RecoveryCageVisual>().Setup(mesh,door,material);
            }
        }
        // Original image resources are retired at build time by PatchCage.
    }
    static Mesh MakeMesh(string name,Vector3[] vertices,int[] triangles) {
        var result=new Mesh{name=name,vertices=vertices,triangles=triangles};
        result.RecalculateNormals();result.RecalculateBounds();return result;
    }
    internal static string AdPath => Path.Combine(RecoveryArt.PayloadPath,"LicensedCage/jail-ad.mp4");
    internal static bool AdAvailable => File.Exists(AdPath);
    static MethodInfo remainingMethod;
    static int remainingFrame = -1;
    static float remainingSeconds;
    public static float Remaining {
        get {
            if(remainingFrame==Time.frameCount)return remainingSeconds;
            remainingFrame=Time.frameCount;
            try {remainingSeconds=remainingMethod==null?0:Convert.ToSingle(remainingMethod.Invoke(module,null));}
            catch {remainingSeconds=0;}
            return remainingSeconds;
        }
    }
}
public sealed class RecoveryCageVisual:MonoBehaviour
{
    internal static RecoveryCageVisual Current { get; private set; }
    JailGiftModel giftModel;
    internal Bounds FrameBounds => giftModel ? new Bounds(transform.TransformPoint(Vector3.up*1.53f), Vector3.Scale(new Vector3(2.9f,3.06f,2.9f),transform.lossyScale)) : own ? own.bounds : new Bounds(transform.position + Vector3.up * 1.4f,new Vector3(3f,3f,3f));
    void OnEnable() => Current = this;
    void OnDisable() { if (Current == this) Current = null; }
    MeshRenderer own;
    UnityEngine.Video.VideoPlayer ad;
    CageAdDisplay display;
    readonly System.Collections.Generic.List<Transform> visibleParts=new();
    internal CageAdDisplay AdDisplay => display;
    internal Bounds ShotBounds {
        get {var b=FrameBounds;if(display)b.Encapsulate(display.FramingPoint);return b;}
    }
    float lastProgress;
    long lastFrame;
    void BeginAd()
    {
        if (!RecoveryLicensedCage.AdAvailable || Current != this) return;
        display=CageAdDisplay.Create(transform,FrameBounds);
        ad = gameObject.AddComponent<UnityEngine.Video.VideoPlayer>();
        ad.playOnAwake = false;
        ad.renderMode = UnityEngine.Video.VideoRenderMode.APIOnly;
        ad.url = new Uri(RecoveryLicensedCage.AdPath).AbsoluteUri;
        ad.audioOutputMode = UnityEngine.Video.VideoAudioOutputMode.Direct;
        ad.loopPointReached += FinishAd;
        ad.errorReceived += (player, message) => { Debug.LogWarning("[JailAd] "+message); FinishAd(player); };
        lastFrame = -1;
        lastProgress = Time.realtimeSinceStartup;
        ad.Play();
    }
    void FinishAd(UnityEngine.Video.VideoPlayer player)
    {
        if (!ad || player != ad) return;
        ad = null;
        player.Stop();
        Destroy(player);
    }
    bool confined;
    void Update()
    {
        bool locked = RecoveryLicensedCage.Remaining > 0;

        if (ad && display && ad.frame >= 0 && ad.frame != lastFrame && ad.texture) {
            display.ShowFrame(ad.texture,ad.frame);
            lastFrame = ad.frame; lastProgress = Time.realtimeSinceStartup;
        }
        if (ad && Time.realtimeSinceStartup - lastProgress > 15) FinishAd(ad);
        if(giftModel)giftModel.Playback(ad?(float)ad.time:0, ad && ad.length>0?(float)ad.length:10, locked && ad && ad.isPlaying);
        if (locked == confined) return;
        if (locked) BeginAd();
        else {
            if (ad) FinishAd(ad);
            if (giftModel) giftModel.Release();
            if (display) {
                display.Leave(visibleParts, ShotBounds);
                display = null;
            }
        }
        confined = locked;
        RecoveryGiftSound.Play(locked ? "jail-close" : "jail-open", transform.position);
    }
    public Transform DoorHinge {get; private set;}
    public void Setup(Mesh mesh,Mesh door,Material mat) {
        // The animated gift rig places the hinge in this closed-pose local position.
        foreach(Transform child in transform)
            if((child.localPosition-new Vector3(-.45f,0,1.25f)).sqrMagnitude<.0001f)DoorHinge=child;
        foreach(var renderer in GetComponentsInChildren<Renderer>(true))renderer.enabled=false;
        giftModel=JailGiftModel.Create(transform,DoorHinge);
        if(giftModel){visibleParts.Add(giftModel.transform);gameObject.AddComponent<CageLandingHay>();return;}
        own=AddMesh(transform,mesh,mat,Vector3.zero);visibleParts.Add(own.transform);
        gameObject.AddComponent<CageLandingHay>();
        var rearBars = AddMesh(transform, door, mat, Vector3.zero);
        visibleParts.Add(rearBars.transform);
        rearBars.gameObject.name = "Rear cage bars";
        rearBars.transform.localRotation = Quaternion.Euler(0, 180, 0);
        if(!DoorHinge){Debug.LogError("[LicensedCage] Door hinge missing");return;}
        visibleParts.Add(AddMesh(DoorHinge,door,mat,-DoorHinge.localPosition).transform);
        foreach(float height in new[]{.31f,1.02f,2.70f})
            AddBlock("Door rail",DoorHinge,new Vector3(.45f,height,-.09f),new Vector3(1.06f,.085f,.10f),mat);
        foreach(Transform child in DoorHinge)
            if((child.localPosition-new Vector3(.93f,1.02f,.07f)).sqrMagnitude<.0001f)
                AddBlock("Falling latch",child,new Vector3(0,0,-.14f),new Vector3(.16f,.21f,.10f),mat);
    }
    static MeshRenderer AddMesh(Transform parent,Mesh mesh,Material mat,Vector3 offset) {
        var part=new GameObject(mesh.name);
        part.transform.SetParent(parent,false);part.transform.localPosition=offset;
        part.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=part.AddComponent<MeshRenderer>();renderer.sharedMaterial=mat;return renderer;
    }
    void AddBlock(string name,Transform parent,Vector3 position,Vector3 scale,Material mat) {
        var part=GameObject.CreatePrimitive(PrimitiveType.Cube);part.name=name;
        var collider=part.GetComponent<Collider>();collider.enabled=false;Destroy(collider);
        part.transform.SetParent(parent,false);part.transform.localPosition=position;part.transform.localScale=scale;
        part.GetComponent<MeshRenderer>().sharedMaterial=mat;visibleParts.Add(part.transform);
    }
    void OnGUI(){
        using var sahurUi = SahurImpactFeedback.OffsetGui();if(!own||!own.enabled||!gameObject.activeInHierarchy)return;float left=RecoveryLicensedCage.Remaining;if(left<=0)return;
        if(ad || !own.transform.IsChildOf(transform))return;
        float w=330,h=96;var rect=new Rect((Screen.width-w)/2,Screen.height-h-100,w,h);
        var previous=GUI.backgroundColor;GUI.backgroundColor=new Color(.32f,.20f,.10f);GUI.Box(rect,GUIContent.none);GUI.backgroundColor=previous;
        var style=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=26,fontStyle=FontStyle.Bold};style.normal.textColor=new Color(1,.84f,.51f);
        int seconds = Mathf.CeilToInt(left);
        GUI.Label(rect, $"JAILED\n{seconds / 60:00}:{seconds % 60:00}", style);
    }
}




public sealed class CageAdDisplay : MonoBehaviour
{
    Transform screen;
    Material surface;
    Texture shown;
    float departure;
    bool leaving;
    Vector3 initial;
    // Frame around the enlarged screen center to preserve the cage shot distance.
    internal Vector2 ScreenSize => screen.lossyScale;
    internal Vector3 FramingPoint=>screen.position;
    internal static CageAdDisplay Departing {get;private set;}
    internal float ReturnToPlayer => Mathf.SmoothStep(0,1,Mathf.InverseLerp(.24f,1.34f,Time.unscaledTime-departure));
    internal Vector3 CameraSide {get; private set;}
    internal Bounds Framing {get;private set;}
    internal static CageAdDisplay Create(Transform cage,Bounds bounds){
        var root=new GameObject("Jail overhead display");
        root.transform.SetParent(cage,false);
        var display=root.AddComponent<CageAdDisplay>();
        display.CameraSide=cage.TransformDirection(new Vector3(.72f,0,1).normalized);
        var panel=GameObject.CreatePrimitive(PrimitiveType.Quad);
        panel.name="Jail video screen";
        var collider=panel.GetComponent<Collider>();collider.enabled=false;Destroy(collider);
        display.screen=panel.transform;
        display.screen.SetParent(root.transform,false);
        float width=2f*Mathf.Clamp(bounds.size.x*1.18f,2.8f,4f);
        display.screen.localScale=new Vector3(width,width*9/16,1);
        display.screen.position=bounds.center+Vector3.up*(bounds.extents.y+.65f+display.screen.lossyScale.y*.5f);
        display.surface=new Material(Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Unlit/Texture"));
        panel.GetComponent<MeshRenderer>().enabled=false;
        panel.GetComponent<MeshRenderer>().sharedMaterial=display.surface;
        return display;
    }
    internal void Show(Texture t){
        if(shown==t)return;
        shown=t;surface.mainTexture=t;
        screen.GetComponent<MeshRenderer>().enabled=true;
        if(surface.HasProperty("_BaseMap"))surface.SetTexture("_BaseMap",t);
    }
    RenderTexture frameBuffer;
    Texture2D sheet;
    int page = -1, tile;
    bool missingSheet;
    Rect projection;
    internal void ShowFrame(Texture video, long frame){
        captionFrame = (int)frame;
        if (!missingSheet) {
            int current = Mathf.Clamp((int)frame,0,240);
            int next = current / 24;
            if (page != next) {
                string path = Path.Combine(Path.GetDirectoryName(RecoveryLicensedCage.AdPath),"Playback",$"frame-{next:00}.jpg");
                if (File.Exists(path)) {
                    if (!sheet) sheet = new Texture2D(2,2,TextureFormat.RGB24,false);
                    missingSheet = !sheet.LoadImage(File.ReadAllBytes(path));
                } else missingSheet = true;
                page = next;
            }
            tile = current % 24;
            if (!missingSheet) return;
        }
        if(!frameBuffer)frameBuffer=new RenderTexture(960,540,0,RenderTextureFormat.ARGB32);
        Graphics.Blit(video,frameBuffer);
        Show(frameBuffer);
    }
    internal void Leave(System.Collections.Generic.List<Transform> parts,Bounds frame){
        // Keep the final decoded frame visible as the cage rises.
        transform.SetParent(null,true);
        foreach(var part in parts)if(part)part.SetParent(transform,true);
        initial=transform.position;Framing=frame;Departing=this;
        departure=Time.unscaledTime;leaving=true;
    }
    void OnEnable()=>UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering+=Face;
    void OnDisable(){
        UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering-=Face;
        if(Departing==this)Departing=null;
    }
    void Face(UnityEngine.Rendering.ScriptableRenderContext ctx,Camera camera){
        if(!screen)return;
        Vector3 away=screen.position-camera.transform.position;
        if(away.sqrMagnitude>.001f)screen.rotation=Quaternion.LookRotation(away,Vector3.up);
        if (camera.cameraType == CameraType.Game && camera.targetTexture == null) {
            Vector3 a = camera.WorldToScreenPoint(screen.TransformPoint(new Vector3(-.5f,.5f,0)));
            Vector3 b = camera.WorldToScreenPoint(screen.TransformPoint(new Vector3(.5f,-.5f,0)));
            projection = a.z > 0 && b.z > 0 ? Rect.MinMaxRect(Mathf.Min(a.x,b.x),Screen.height-Mathf.Max(a.y,b.y),
                Mathf.Max(a.x,b.x),Screen.height-Mathf.Min(a.y,b.y)) : default;
        }
    }
    void OnGUI(){
        using var sahurUi = SahurImpactFeedback.OffsetGui();
        if (projection.width <= 0 || Event.current.type != EventType.Repaint) return;
        if (sheet && !missingSheet)
            GUI.DrawTextureWithTexCoords(projection,sheet,new Rect((tile%6)/6f,(3-tile/6)/4f,1f/6,1f/4));
        else if (!shown) return;
        DrawCaption();
    }
    GUIStyle captionStyle;
    string captionCode;
    string[] captions;
    int captionFrame;
    static readonly System.Collections.Generic.Dictionary<string, Font> captionFonts = new();
    void DrawCaption(){
        string code = NeedleInAHaystack.GameLocalization.CurrentCode;
        if (captionCode != code || captionStyle == null) {
            captionCode = code;
            captions = code switch {
            "en" => new[] { "Running out of hay?!", "Hay Premium Plus!", "Get more hay every second!", "Cancellation unavailable." },
            "zh-Hans" => new[] { "干草快用光了？！", "干草超级会员！", "每秒都有更多干草！", "无法取消订阅。" },
            "zh-Hant" => new[] { "乾草快用光了？！", "乾草超級會員！", "每秒都有更多乾草！", "無法取消訂閱。" },
            "ru" => new[] { "Сено кончается?!", "Сено Премиум Плюс!", "Больше сена каждую секунду!", "Отмена недоступна." },
            "es" or "es-419" => new[] { "¿Te quedas sin heno?", "¡Heno Prémium Plus!", "¡Más heno cada segundo!", "No se puede cancelar." },
            "pt-BR" or "pt-PT" => new[] { "O feno está acabando?!", "Feno Premium Plus!", "Mais feno a cada segundo!", "Não é possível cancelar." },
            "de" => new[] { "Das Heu wird knapp?!", "Heu Premium Plus!", "Jede Sekunde mehr Heu!", "Kündigung ausgeschlossen." },
            "ja" => new[] { "干し草が足りない？！", "干し草プレミアムプラス！", "毎秒もっと干し草が届く！", "解約できません。" },
            "fr" => new[] { "À court de foin ?!", "Foin Premium Plus !", "Plus de foin chaque seconde !", "Annulation impossible." },
            "pl" => new[] { "Kończy ci się siano?!", "Siano Premium Plus!", "Więcej siana co sekundę!", "Nie można anulować." },
            "ko" => new[] { "건초가 떨어졌다고요?!", "건초 프리미엄 플러스!", "매초 더 많은 건초를 받으세요!", "해지할 수 없습니다." },
            "tr" => new[] { "Saman bitiyor mu?!", "Saman Premium Plus!", "Her saniye daha fazla saman!", "İptal edilemez." },
            "uk" => new[] { "Сіно закінчується?!", "Сіно Преміум Плюс!", "Більше сіна щосекунди!", "Скасування недоступне." },
            "it" => new[] { "Stai finendo il fieno?!", "Fieno Premium Plus!", "Più fieno ogni secondo!", "Impossibile annullare." },
            "th" => new[] { "หญ้าแห้งใกล้หมดแล้วเหรอ?!", "หญ้าแห้งพรีเมียมพลัส!", "รับหญ้าแห้งเพิ่มทุกวินาที!", "ยกเลิกไม่ได้" },
            "cs" => new[] { "Dochází ti seno?!", "Seno Premium Plus!", "Více sena každou sekundu!", "Nelze zrušit." },
            "hu" => new[] { "Fogytán a széna?!", "Széna Prémium Plusz!", "Több széna minden másodpercben!", "Lemondás nem lehetséges." },
            "nl" => new[] { "Bijna door je hooi heen?!", "Hooi Premium Plus!", "Elke seconde meer hooi!", "Opzeggen is onmogelijk." },
            "vi" => new[] { "Sắp hết cỏ khô rồi sao?!", "Cỏ Khô Cao Cấp Plus!", "Nhận thêm cỏ khô mỗi giây!", "Không thể hủy." },
            "da" => new[] { "Ved at løbe tør for hø?!", "Hø Premium Plus!", "Mere hø hvert sekund!", "Kan ikke opsiges." },
            "no" => new[] { "Snart tom for høy?!", "Høy Premium Plus!", "Mer høy hvert sekund!", "Kan ikke sies opp." },
            "sv" => new[] { "Börjar höet ta slut?!", "Hö Premium Plus!", "Mer hö varje sekund!", "Går inte att säga upp." },
            "fi" => new[] { "Loppuuko heinä?!", "Heinä Premium Plus!", "Lisää heinää joka sekunti!", "Ei voi peruuttaa." },
            "ro" => new[] { "Rămâi fără fân?!", "Fân Premium Plus!", "Mai mult fân în fiecare secundă!", "Anularea nu este posibilă." },
            "bg" => new[] { "Сеното свършва?!", "Сено Премиум Плюс!", "Повече сено всяка секунда!", "Отказът е невъзможен." },
            "el" => new[] { "Τελειώνει το σανό;!", "Σανό Premium Plus!", "Περισσότερο σανό κάθε δευτερόλεπτο!", "Δεν γίνεται ακύρωση." },
            "id" => new[] { "Kehabisan jerami?!", "Jerami Premium Plus!", "Dapatkan lebih banyak jerami setiap detik!", "Tidak bisa dibatalkan." },
            "ms" => new[] { "Kehabisan jerami?!", "Jerami Premium Plus!", "Dapatkan lebih banyak jerami setiap saat!", "Tidak boleh dibatalkan." },
            "ar" => new[] { "هل أوشك التبن على النفاد؟!", "تبن بريميوم بلس!", "احصل على المزيد من التبن كل ثانية!", "لا يمكن الإلغاء." },
            "az" => new[] { "Otunuz tükənir?!", "Ot Premium Plus!", "Hər saniyə daha çox ot alın!", "Ləğv etmək mümkün deyil." },
            "my" => new[] { "မြက်ခြောက် ကုန်တော့မှာလား။", "မြက်ခြောက် ပရီမီယမ် ပလပ်စ်။", "စက္ကန့်တိုင်း မြက်ခြောက် ပိုရယူပါ။", "ပယ်ဖျက်၍ မရပါ။" },
            "he" => new[] { "החציר עומד להיגמר?!", "חציר פרימיום פלוס!", "עוד חציר בכל שנייה!", "אין אפשרות לבטל." },
            "hr" => new[] { "Ponestaje sijena?!", "Sijeno Premium Plus!", "Više sijena svake sekunde!", "Otkazivanje nije moguće." },
                _ => new[] { "Running out of hay?!", "Hay Premium Plus!", "Get more hay every second!", "Cancellation unavailable." }
            };
            for (int i = 0; i < captions.Length; i++)
                captions[i] = NeedleInAHaystack.GameLocalizationSupplement.ForDisplay(captions[i], code);
            string family = code switch {
                "zh-Hans" => "Microsoft YaHei",
                "zh-Hant" => "Microsoft JhengHei",
                "ja" => "Yu Gothic UI",
                "ko" => "Malgun Gothic",
                "th" => "Leelawadee UI",
                _ => NeedleInAHaystack.GameLocalizationSupplement.OsFontName(code)
            };
            Font font = GUI.skin.label.font;
            if (family != null && !captionFonts.TryGetValue(family, out font))
                captionFonts[family] = font = Font.CreateDynamicFontFromOSFont(family, 24);
            captionStyle = new GUIStyle(GUI.skin.label) { font = font, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            captionStyle.normal.textColor = Color.white;
        }
        string line;
        if (captionFrame < 44) line = captions[0];
        else if (captionFrame < 93) line = captions[1];
        else if (captionFrame >= 188) line = captions[2] + "\n" + captions[3];
        else return;
        captionStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(projection.width * .042f), 10, 48);
        float height = captionStyle.CalcHeight(new GUIContent(line), projection.width) + 4;
        var band = new Rect(projection.x, projection.yMax - height, projection.width, height);
        var color = GUI.color;
        GUI.color = new Color(.09f,.06f,.04f,.98f);
        GUI.DrawTexture(band, Texture2D.whiteTexture);
        GUI.color = color;
        GUI.Label(band, line, captionStyle);
    }
    void Update(){
        if(!leaving)return;
        float t=Mathf.Clamp01((Time.unscaledTime-departure-.24f)/1.1f);
        transform.position=initial+Vector3.up*(14f*t*t);
        if(t>=1)Destroy(gameObject);
    }
    void OnDestroy(){if(sheet)Destroy(sheet);if(surface)Destroy(surface);if(frameBuffer){frameBuffer.Release();Destroy(frameBuffer);}}
}

internal sealed class CageLandingHay : MonoBehaviour
{
    readonly Transform[] piles = new Transform[6];
    readonly Vector3[] offsets = new Vector3[6];
    static Mesh cluster;
    static Material gold;
    float previousY, impactTime;
    bool descending, landed;

    void Start()
    {
        if (!cluster)
        {
            var tuft = RecoveryDroneSuction.BuildHandful();
            var tufts = new CombineInstance[24];
            for (int i=0;i<tufts.Length;i++)
            {
                var yaw = Quaternion.Euler(0,i*137.5f,0);
                float radius = Mathf.Sqrt(i/24f);
                var center = yaw * Vector3.forward * (.46f*radius) + Vector3.up * (.20f-.12f*radius);
                tufts[i] = new CombineInstance { mesh=tuft, transform=Matrix4x4.TRS(center,yaw*Quaternion.Euler(56f+17f*radius,0,0),Vector3.one*.84f) };
            }
            cluster = new Mesh { name="Loose cage hay pile" };
            cluster.CombineMeshes(tufts);
            Destroy(tuft);
            gold = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            gold.color = new Color(.94f,.62f,.17f);
        }
        previousY=transform.position.y;
        for (int i=0;i<piles.Length;i++)
        {
            var pile=new GameObject("Jail landing hay").transform;
            piles[i]=pile;
            pile.SetParent(transform,false);
            var direction=Quaternion.Euler(0,35f+i*60f,0)*Vector3.forward;
            offsets[i]=direction*1.45f;
            pile.localPosition=offsets[i]+Vector3.up*.14f;
            pile.localRotation=Quaternion.Euler(0,97f*i,0);
            pile.localScale=Vector3.one*(.84f+.12f*(i%3));
            pile.gameObject.AddComponent<MeshFilter>().sharedMesh=cluster;
            pile.gameObject.AddComponent<MeshRenderer>().sharedMaterial=gold;
        }
    }

    void LateUpdate()
    {
        float y=transform.position.y;
        if (!landed)
        {
            if (y<previousY-.0001f) descending=true;
            else if (descending) { landed=true; impactTime=Time.unscaledTime; }
            previousY=y;
            return;
        }
        float t=Mathf.Clamp01((Time.unscaledTime-impactTime)/.42f);
        for (int i=0;i<piles.Length;i++)
        {
            float travel=(.28f+.09f*(i%3))*t*(2f-t);
            float lift=.14f+.32f*4f*t*(1f-t);
            piles[i].localPosition=offsets[i]+offsets[i].normalized*travel+Vector3.up*lift;
        }
        if(t>=1f)enabled=false;
    }
}
