using TMPro;
using System.Collections.Generic;
using UnityEngine;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;

internal static class RecoveryMarketFixtures
{
    internal static bool Sells(HayTool tool) =>
        tool == HayTool.Shovel || tool == HayTool.Pitchfork || tool == HayTool.Vacuum ||
        tool == HayTool.Blower || tool == HayTool.Dynamite || tool == HayTool.Bomb ||
        tool == HayTool.Bucket || tool == HayTool.Wheelbarrow || tool == HayTool.Fan;
    internal static Transform ReadyShop { get; private set; }
    internal const string SignName="Farm market waypost";
    internal const string SampleName="Merchandise";
    static readonly Dictionary<string,Material> finishes=new Dictionary<string,Material>();
    internal static Material Finish(string hex)
    {
        if(finishes.TryGetValue(hex,out var m)&&m)return m;
        m=new Material(Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard"));
        ColorUtility.TryParseHtmlString("#"+hex,out var color);
        if (RecoveryWinterPalette.RicherMaterials) color = RecoveryWinterPalette.Saturate(color, 1.48f);
        m.color=color;
        if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",color);
        if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",.12f);
        m.name="Market "+hex;return finishes[hex]=m;
    }
    static Transform Box(Transform parent,string name,Vector3 pos,Vector3 size,string tone,bool solid = false)
    {
        var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.name=name;
        if (!solid)
        {
            var collider=obj.GetComponent<Collider>();collider.enabled=false;Object.Destroy(collider);
        }
        obj.transform.SetParent(parent,false);obj.transform.localPosition=pos;obj.transform.localScale=size;
        obj.GetComponent<MeshRenderer>().sharedMaterial=Finish(tone);return obj.transform;
    }
    internal static Transform Lever, Drum, Beacon;
    internal static float Started = float.NegativeInfinity;
    static Transform Sphere(Transform root,string name,Vector3 pos,Vector3 scale,string hex)
    {
        var obj=GameObject.CreatePrimitive(PrimitiveType.Sphere);
        obj.name=name;
        obj.GetComponent<Collider>().enabled=false;
        obj.transform.SetParent(root,false);
        obj.transform.localPosition=pos;
        obj.transform.localScale=scale;
        obj.GetComponent<Renderer>().sharedMaterial=Finish(hex);
        return obj.transform;
    }
    internal static Vector3 DrawStand => Lever.parent.TransformPoint(Lever.localPosition+new Vector3(0,-1,-1.12f));
    internal static Vector3 WheelApproach(Vector3 player)
    {
        var counter = Lever.parent;
        var local = counter.InverseTransformPoint(player);
        var goal = counter.InverseTransformPoint(DrawStand);
        // Pass the side of the solid cabinet before turning across its front.
        if (local.z > -.9f)
        {
            float side = local.x < 0 ? -1f : 1f;
            if (Mathf.Abs(local.x) < 1.76f && local.z > .5f)
                return counter.TransformPoint(new Vector3(side * 2.05f,goal.y,Mathf.Max(local.z,.93f)));
            return counter.TransformPoint(new Vector3(side * 2.05f,goal.y,-1.12f));
        }
        return DrawStand;
    }
    static TextMeshPro prompt;
    static (bool near, long credits, int rental, bool automatic) lastPrompt;

    static void RefreshPromptLanguage()
    {
        foreach(var badge in prizeBadges){
            if(!badge)continue;
            var info=badge.GetComponentInChildren<TextMeshPro>();
            int index=System.Array.IndexOf(prizeBadges,badge);
            if(info)info.text=PrizeDescription(sectorPrize[index],GameLocalization.CurrentCode.StartsWith("zh"));
        }
        UpdatePrompt(lastPrompt.near, lastPrompt.credits, lastPrompt.rental, lastPrompt.automatic);
    }
    static readonly System.Collections.Generic.Dictionary<string,string[]> SpinPrompts = new(){
        {"en",new[]{"Spinning…","Press E to draw","Likes unlock draws","Draws"}},
        {"zh-Hans",new[]{"转盘抽奖中…","按 E 抽奖","点赞攒满可抽奖","待抽"}},
        {"zh-Hant",new[]{"轉盤抽獎中…","按 E 抽獎","集滿按讚數即可抽獎","待抽"}},
        {"ja",new[]{"抽選中…","Eで抽選","いいねを集めて抽選","抽選回数"}},
        {"ko",new[]{"추첨 중…","E 키로 추첨","좋아요를 모으면 추첨 가능","추첨 횟수"}},
        {"fr",new[]{"Tirage en cours…","Appuyez sur E pour tirer","Les mentions J’aime débloquent des tirages","Tirages"}},
        {"de",new[]{"Das Rad dreht sich…","Mit E drehen","Likes schalten Drehungen frei","Drehungen"}},
        {"es",new[]{"Girando…","Pulsa E para girar","Los «Me gusta» desbloquean giros","Giros"}},
        {"pt-BR",new[]{"Girando…","Pressione E para girar","Curtidas liberam giros","Giros"}},
        {"pt-PT",new[]{"A girar…","Prime E para girar","Os gostos desbloqueiam jogadas","Jogadas"}},
        {"it",new[]{"Ruota in movimento…","Premi E per girare","I Mi piace sbloccano i giri","Giri"}},
        {"nl",new[]{"Het rad draait…","Druk op E om te draaien","Met likes verdien je draaibeurten","Draaibeurten"}},
        {"ru",new[]{"Колесо вращается…","Нажмите E, чтобы крутить","Лайки дают попытки","Попытки"}},
        {"uk",new[]{"Колесо обертається…","Натисніть E, щоб крутити","Вподобайки дають спроби","Спроби"}},
        {"pl",new[]{"Losowanie…","Naciśnij E, aby losować","Polubienia odblokowują losowania","Losowania"}},
        {"cs",new[]{"Losování…","Stisknutím E losuj","Za lajky získáš losování","Losování"}},
        {"sv",new[]{"Hjulet snurrar…","Tryck på E för att snurra","Gilla-markeringar ger snurr","Snurr"}},
        {"no",new[]{"Hjulet snurrer…","Trykk E for å snurre","Likerklikk gir spinn","Spinn"}},
        {"da",new[]{"Hjulet drejer…","Tryk E for at dreje","Likes giver drej","Drej"}},
        {"fi",new[]{"Pyörii…","Pyöräytä painamalla E","Tykkäykset antavat pyöräytyksiä","Pyöräytyksiä"}},
        {"ro",new[]{"Roata se învârte…","Apasă E pentru a învârti roata","Aprecierile deblochează rotiri","Rotiri"}},
        {"bg",new[]{"Колелото се върти…","Натиснете E за завъртане","Харесванията дават завъртания","Завъртания"}},
        {"el",new[]{"Ο τροχός γυρίζει…","Πάτησε E για περιστροφή","Τα «Μου αρέσει» δίνουν περιστροφές","Περιστροφές"}},
        {"hu",new[]{"Pörög a kerék…","Pörgetés az E gombbal","A kedvelésekért pörgetés jár","Pörgetések"}},
        {"tr",new[]{"Çark dönüyor…","Çevirmek için E tuşuna bas","Beğeniler çevirme hakkı kazandırır","Çevirme hakkı"}},
        {"vi",new[]{"Đang quay…","Nhấn E để quay","Tích lượt thích để nhận lượt quay","Lượt quay"}},
        {"th",new[]{"กำลังหมุน…","กด E เพื่อหมุน","สะสมยอดถูกใจเพื่อรับสิทธิ์หมุน","สิทธิ์หมุน"}},
        {"id",new[]{"Roda berputar…","Tekan E untuk memutar","Kumpulkan suka untuk mendapat putaran","Putaran"}},
        {"ms",new[]{"Roda sedang berputar…","Tekan E untuk memutar","Kumpulkan tanda suka untuk mendapat putaran","Putaran"}},
        {"ar",new[]{"العجلة تدور…","اضغط على E لتدير العجلة","اجمع الإعجابات لتحصل على دورات","الدورات"}},
        {"az",new[]{"Çarx fırlanır…","Çarxı fırlatmaq üçün E düyməsinə bas","Bəyənmələr fırlatma haqqı qazandırır","Fırlatma sayı"}},
        {"my",new[]{"ဘီးလည်နေသည်…","ဘီးလှည့်ရန် E ကို နှိပ်ပါ","ဘီးလှည့်ခွင့်ရရန် လိုက်ခ်များ စုဆောင်းပါ","လှည့်ခွင့်"}},
        {"he",new[]{"הגלגל מסתובב…","לחצו על E כדי לסובב","לייקים מעניקים סיבובים","סיבובים"}},
        {"hr",new[]{"Kolo se vrti…","Pritisni E za vrtnju","Oznake sviđanja donose vrtnje","Vrtnje"}},
    };
    internal static void UpdatePrompt(bool near,long credits,int rental,bool automatic)
    {
        if(!prompt)return;
        lastPrompt = (near, credits, rental, automatic);
        var camera=Camera.main;
        if(camera)prompt.transform.rotation=camera.transform.rotation;
        bool zh=GameLocalization.CurrentCode.StartsWith("zh");
        float elapsed=Time.time-Started;
        string text;
        string code=GameLocalization.CurrentCode;
        if(!SpinPrompts.TryGetValue(code=="es-419"?"es":code,out var words))words=SpinPrompts["en"];
        if(elapsed<SpinSeconds)text=words[0];
        else if(near && credits==0 && HaystackDirector.ActiveLocalDirector)text=HaystackDirector.ActiveLocalDirector.WheelLockText(zh);
        else if(near && credits>0 && !automatic)text=(zh?"E · 转一次":"E · Spin");
        else if(rental!=0)text=RecoveryDrawPrize.Title(rental,zh);
        else if(credits==0 && HaystackDirector.ActiveLocalDirector)text=HaystackDirector.ActiveLocalDirector.WheelLockText(zh);
        else text=words[3]+" ×"+credits;
        if(prompt.text!=text)prompt.text=text;
    }
    internal const float SpinSeconds = 1.45f;
    internal const float NoticeSeconds = 1.2f;
    internal static Texture PrizeIcon(int id) => badgeArt.TryGetValue(id, out var badge) && badge ? badge.texture : null;
    internal static string PrizeDescription(int id,bool zh){
        if(id==2)return zh?"火车沿途清草":"Train clears hay along its track";
        if(id==4)return zh?"按住左键投弹清草，持续 10 秒":"Hold left click to bomb hay for 10s";
        return zh?"从空中投下一捆巨大干草":"A giant hay bale drops from above";
    }
    static readonly int[] sectorPrize = {2,4,5};
    static readonly int[] sectorPercent = {5,10,85};
    static float SectorDegrees(int i) => sectorPercent[i] * 3.6f;
    static int SectorAt(float angle)
    {
        float offset=Mathf.Repeat(angle-72f,360f);
        for(int i=0;i<sectorPercent.Length-1;i++){
            if(offset<SectorDegrees(i))return i;
            offset-=SectorDegrees(i);
        }
        return sectorPercent.Length-1;
    }
    internal static int RandomPrize() { int roll=Random.Range(0,100);for(int i=0;i<sectorPercent.Length-1;i++){ if(roll<sectorPercent[i])return sectorPrize[i]; roll-=sectorPercent[i]; } return sectorPrize[sectorPrize.Length-1]; }
    internal static int PointedPrize => sectorPrize[SectorAt(90f-Drum.localEulerAngles.z)];
    static readonly Transform[] prizeBadges = new Transform[sectorPrize.Length];
    static readonly Dictionary<int,Sprite> badgeArt = new Dictionary<int,Sprite>();
    internal static Texture BombBadge => badgeArt.TryGetValue(4, out var badge) && badge ? badge.texture : null;
    static void InstallPrizeBadges()
    {
        float edge=72f;
        for(int i=0;i<sectorPrize.Length;i++){
            int id=sectorPrize[i];
            Sprite sprite=null;
            if(!badgeArt.TryGetValue(id,out sprite)){
                var file=System.IO.Path.Combine(Application.streamingAssetsPath,"DrawPrizes","toy-icon-"+id+".png");
                var texture=new Texture2D(2,2,TextureFormat.RGBA32,true);
                if(id==5)file=System.IO.Path.Combine(Application.dataPath,"../ReplacementPayload/UI/HayBale.png");
                ImageConversion.LoadImage(texture,System.IO.File.ReadAllBytes(file));
                texture.wrapMode=TextureWrapMode.Clamp;
                texture.filterMode=FilterMode.Trilinear;
                sprite=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),Vector2.one*.5f,texture.width,0,SpriteMeshType.FullRect);
                badgeArt[id]=sprite;
            }
            var badge=new GameObject("Toy prize "+id).transform;
            badge.SetParent(Drum,false);
            float mid=(edge+SectorDegrees(i)*.5f)*Mathf.Deg2Rad;
            float radius=id==5?.95f:1.30f;
            badge.localPosition=new Vector3(radius*Mathf.Cos(mid),radius*Mathf.Sin(mid),-.188f);
            badge.localScale=Vector3.one*(id==2?.55f:id==4?.62f:.92f);
            if(sprite)badge.gameObject.AddComponent<SpriteRenderer>().sprite=sprite;
            var label=new GameObject("Prize caption").AddComponent<TextMesh>();
            label.transform.SetParent(badge,false);
            label.transform.localPosition=new Vector3(0,sprite?-.49f:0,-.025f);
            label.anchor=TextAnchor.MiddleCenter;
            label.alignment=TextAlignment.Center;
            label.fontSize=48;
            label.fontStyle=FontStyle.Bold;
            label.characterSize=id==2?.052f:id==4?.050f:.036f;
            label.text=(id==5?RecoveryDrawPrize.Title(id,GameLocalization.CurrentCode.StartsWith("zh"))+"\n":"")+(sectorPercent[i]+"%");
            var info=new GameObject("Prize effect").AddComponent<TextMeshPro>();
            info.transform.SetParent(badge,false);
            bool left=id==4;
            info.rectTransform.pivot=new Vector2(left?1:0,.5f);
            info.rectTransform.sizeDelta=new Vector2(2.6f,.52f);
            info.transform.localPosition=new Vector3(left?-.48f:.48f,0,-.045f);
            info.font=GameUiTypography.MainFont;
            GameUiTypography.Apply(info);
            info.fontSize=id==5?1.18f:1.65f;
            info.alignment=left?TextAlignmentOptions.Right:TextAlignmentOptions.Left;
            info.outlineWidth=.18f;
            info.outlineColor=Color.black;
            info.text=PrizeDescription(id,GameLocalization.CurrentCode.StartsWith("zh"));
            prizeBadges[i]=badge;
            edge+=SectorDegrees(i);
        }
    }
    static void BuildWheelFace()
    {
        string[] colors = {"297D79", "A84438", "CD963F"};
        float edge = 72f;
        for (int i = 0; i < sectorPercent.Length; i++)
        {
            float sweep = SectorDegrees(i);
            int steps = Mathf.CeilToInt(sweep / 3f);
            var vertices = new Vector3[steps + 2];
            var triangles = new int[steps * 3];
            vertices[0] = Vector3.back * .16f;
            for (int j = 0; j <= steps; j++)
            {
                float angle = (edge + .4f + (sweep - .8f) * j / steps) * Mathf.Deg2Rad;
                vertices[j + 1] = new Vector3(1.69f * Mathf.Cos(angle), 1.69f * Mathf.Sin(angle), -.16f);
                if (j == steps) break;
                triangles[j * 3 + 1] = j + 2;
                triangles[j * 3 + 2] = j + 1;
            }
            var segment = new GameObject("Prize sector " + sectorPrize[i]);
            segment.transform.SetParent(Drum, false);
            var mesh = new Mesh { vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            segment.AddComponent<MeshFilter>().sharedMesh = mesh;
            segment.AddComponent<MeshRenderer>().sharedMaterial = Finish(colors[i]);
            edge += sweep;
        }
    }
    static void InstallMachine(Transform shop)
    {
        var baseMesh=new GameObject("Lucky Spin pavilion");
        baseMesh.transform.SetParent(shop,false);
        RecoveryDrawPrize.Dress(baseMesh.transform,5);
        var solid=baseMesh.AddComponent<MeshCollider>();
        solid.sharedMesh=baseMesh.GetComponent<MeshFilter>().sharedMesh;
        Drum=new GameObject("Prize wheel").transform;
        Drum.SetParent(shop,false);
        Drum.localPosition=new Vector3(0,2.34f,1.2f);
        RecoveryDrawPrize.Dress(Drum,6);
        BuildWheelFace();
        InstallPrizeBadges();
        Lever=new GameObject("Draw interaction").transform;
        Lever.SetParent(shop,false);
        Lever.localPosition=new Vector3(0,1.16f,.1f);

        Beacon=Sphere(shop,"Draw ready",new Vector3(0,5.46f,-2.53f),Vector3.one*.2f,"FFB925");
        var sign=new GameObject("Draw prompt").transform;
        sign.SetParent(shop,false);
        sign.localPosition=new Vector3(0,5.96f,-2.5f);
        prompt=sign.gameObject.AddComponent<TextMeshPro>();
        prompt.font=GameUiTypography.MainFont;
        GameUiTypography.Apply(prompt);
        prompt.fontSize=3;prompt.rectTransform.sizeDelta=new Vector2(9,.7f);
        prompt.alignment=TextAlignmentOptions.Center;prompt.color=Color.white;
        prompt.outlineWidth=.2f;prompt.outlineColor=Color.black;
        Started=float.NegativeInfinity;startAngle=spinDegrees=0;
        GameLocalization.LanguageChanged -= RefreshPromptLanguage;
        GameLocalization.LanguageChanged += RefreshPromptLanguage;
        UpdatePrompt(false,0,0,false);
    }


    static float startAngle, spinDegrees;
    internal static void UpdateMachine(long credits)
    {
        if(!Drum)return;
        Beacon.gameObject.SetActive(credits>0);
        float t=Mathf.Clamp01((Time.time-Started)/SpinSeconds);
        // Continuous angular speed at the transition from cruise to braking.
        const float cruise=.23f;
        float rest=Mathf.Clamp01((1f-t)/(1f-cruise));
        float distance=t<cruise?t:cruise+(1f-cruise)*(1f-rest*rest*rest)/3f;
        Drum.localRotation=Quaternion.Euler(0,0,startAngle+spinDegrees*distance/(cruise+(1f-cruise)/3f));
        var upright=Quaternion.Inverse(Drum.localRotation);
        foreach(var badge in prizeBadges)badge.localRotation=upright;
    }
    internal static void StartSpin(int prize)
    {
        startAngle=Drum.localEulerAngles.z;
        int occurrence=0;
        float lower=72f;
        for(int i=0;i<sectorPrize.Length;i++){
            if(sectorPrize[i]==prize && occurrence--==0){
                // Leave the entire pointer tip clear of either divider.
                float offset=Random.Range(5f,SectorDegrees(i)-5f);
                float target=90f-lower-offset;
                spinDegrees=720f+Mathf.Repeat(target-startAngle,360f);
                break;
            }
            lower+=SectorDegrees(i);
        }
        Started=Time.time;
    }
    static void Lettering(Transform board)
    {
        var face = new GameObject("Localized market lettering");
        face.transform.SetParent(board, false);
        face.transform.localPosition = new Vector3(0, 0, -.103f);
        face.AddComponent<RecoveryMarketWaypostLabel>();
    }
        static Transform Board(Transform root,Vector3 position,Vector3 towards)
    {
        var b=new GameObject("Painted timber board").transform;b.SetParent(root,false);b.position=position;
        b.rotation=Quaternion.LookRotation(-towards,Vector3.up);
        Box(b,"Sawn plank",Vector3.zero,new Vector3(2.0f,.48f,.19f),"795039");Lettering(b);var reverse=new GameObject("Reverse face").transform;reverse.SetParent(b,false);reverse.localRotation=Quaternion.Euler(0,180,0);Lettering(reverse);return b;
    }
    internal static void PlaceByHay(Transform market,HaystackDirector director)
    {
        if(market.Find("Hayfield market placement") || !PlayerSpawnPoint.TryGetPose(0,market.gameObject.scene,out var spawn))return;
        var center=director.DomeCenterWorld;
        var approach=Vector3.ProjectOnPlane(center-spawn.position,Vector3.up).normalized;
        if(approach.sqrMagnitude<.9f || director.DomeRadius<1)return;
        var stations=market.GetComponentsInChildren<HayToolStationMarker>();
        Vector3 centroid=Vector3.zero;int count=0;
        foreach(var station in stations)if(station.IsPurchaseDisplay && station.InteractionCollider){
            centroid+=station.InteractionCollider.bounds.center;count++;
        }
        if(count==0)return;
        centroid/=count;
        var left=Vector3.Cross(approach,Vector3.up);
        var target=spawn.position+left*19f+approach*5f;
        var delta=Vector3.ProjectOnPlane(target-centroid,Vector3.up);
        market.position+=delta;
        Physics.SyncTransforms();
        var shelves = new List<Collider>();
        System.Array.Sort(stations, (a, b) => a.Tool.CompareTo(b.Tool));
        foreach (var station in stations)
            if (station.IsPurchaseDisplay && station.InteractionCollider) shelves.Add(station.InteractionCollider);
        foreach (var upgrade in market.GetComponentsInChildren<HayGloveUpgradeStationMarker>())
            if (upgrade.InteractionCollider) shelves.Add(upgrade.InteractionCollider);
        for (int i = 0; i < shelves.Count; i++)
        {
            var display = shelves[i];
            var station = display.GetComponentInParent<HayToolStationMarker>()?.transform ??
                display.GetComponentInParent<HayGloveUpgradeStationMarker>().transform;
            float side = i % 2 == 0 ? -1 : 1;
            var position = target + left * (side * 1.65f) +
                approach * ((i / 2 - (Mathf.CeilToInt(shelves.Count / 2f) - 1) * .5f) * 1.75f);
            station.position += Vector3.ProjectOnPlane(position - display.bounds.center, Vector3.up);
            Physics.SyncTransforms();
            GroundStation(station, display);
        }
        var placement = new GameObject("Hayfield market placement").transform;
        placement.SetParent(market, false);
        placement.SetPositionAndRotation(target, Quaternion.LookRotation(approach));
        RecoveryChristmas.DressFarmApproach(placement);
        Physics.SyncTransforms();
        Debug.Log("[MarketPlacement] old="+centroid+" new="+target+" hay="+center+" stations="+count);
    }
    static void GroundStation(Transform station,Collider interaction)
    {
        var bounds=interaction.bounds;
        foreach(var hit in Physics.RaycastAll(bounds.center+Vector3.up*60f,Vector3.down,140f,-1,QueryTriggerInteraction.Ignore))
            if(hit.collider is TerrainCollider){
                station.position+=Vector3.up*(hit.point.y+.75f-bounds.center.y);break;
            }
    }

    internal static void BuildShop(Transform market)
    {
        var placement = market.Find("Hayfield market placement");
        if (market.Find("Walk-in equipment shop") || !placement) return;

        var displays = new List<Collider>();
        foreach (var station in market.GetComponentsInChildren<HayToolStationMarker>())
            if (station.IsPurchaseDisplay && station.InteractionCollider) displays.Add(station.InteractionCollider);
        foreach (var station in market.GetComponentsInChildren<HayGloveUpgradeStationMarker>())
            if (station.InteractionCollider) displays.Add(station.InteractionCollider);
        if (displays.Count == 0) return;

        var bounds = displays[0].bounds;
        foreach (var display in displays) bounds.Encapsulate(display.bounds);
        var forward = placement.forward;
        var shop = new GameObject("Walk-in equipment shop").transform;
        shop.SetParent(market, true);
        shop.SetPositionAndRotation(new Vector3(placement.position.x, bounds.min.y, placement.position.z),
            placement.rotation);

        if(TerrainSandService.TryGetTerrainHeight(shop.position,out float floor))
            shop.position=new Vector3(shop.position.x,floor,shop.position.z);
        InstallMachine(shop);
        ReadyShop = shop;
        foreach (var station in market.GetComponentsInChildren<HayToolStationMarker>(true))
            if (station.IsPurchaseDisplay) station.gameObject.SetActive(false);
        foreach (var upgrade in market.GetComponentsInChildren<HayGloveUpgradeStationMarker>(true))
            upgrade.gameObject.SetActive(false);
        Debug.Log("[EquipmentShop] Walk-in shelter ready; existing market stations=" + displays.Count);
    }
    internal static void Sign(Transform market,HaystackDirector director)
    {
        if(market.Find(SignName)||!PlayerSpawnPoint.TryGetPose(0,market.gameObject.scene,out var spawn))return;
        Vector3 forward=Vector3.ProjectOnPlane(spawn.rotation*Vector3.forward,Vector3.up).normalized;

        var point=spawn.position+forward*4.6f;
        var eye=spawn.position+Vector3.up*1.55f;
        foreach(float angle in new[]{0f,-25f,25f,-48f,48f,-75f,75f,-105f,105f,180f}){
            var candidate=spawn.position+Quaternion.AngleAxis(angle,Vector3.up)*forward*4.6f;
            var delta=candidate+Vector3.up*1.9f-eye;
            if(Physics.Raycast(eye,delta.normalized,delta.magnitude,-1,QueryTriggerInteraction.Ignore))continue;
            point=candidate;break;
        }
        point = spawn.position + forward * 3f + Vector3.Cross(forward, Vector3.up) * 2.5f;
        foreach(var hit in Physics.RaycastAll(point+Vector3.up*35,Vector3.down,80,-1,QueryTriggerInteraction.Ignore))
            if(hit.collider is TerrainCollider){point.y=hit.point.y;break;}
        var s=new GameObject(SignName).transform;s.SetParent(market,true);s.position=point;
        Box(s,"Cedar post",new Vector3(0,1.06f,0),new Vector3(.19f,2.12f,.19f),"966943");
        Box(s,"Cedar crown",new Vector3(0,2.76f,0),new Vector3(.19f,.40f,.19f),"966943");
        Board(s,point+Vector3.up*2.34f,Vector3.ProjectOnPlane(spawn.position-point,Vector3.up).normalized);

        Vector3 toMarket=Vector3.ProjectOnPlane(market.position-point,Vector3.up).normalized;
        var arm=new GameObject("Market arrow").transform;arm.SetParent(s,false);arm.localPosition=Vector3.up*2.94f;
        arm.rotation=Quaternion.LookRotation(toMarket,Vector3.up);
        Box(arm,"Carved shaft",Vector3.forward*.12f,new Vector3(.18f,.15f,1.05f),"D8A24D");
        for(int i=-1;i<=1;i+=2){var wing=Box(arm,"Arrow wing",new Vector3(i*.15f,0,.59f),new Vector3(.14f,.15f,.53f),"D8A24D");wing.localRotation=Quaternion.Euler(0,-i*37,0);}
    }
    internal static void DressCounter(Transform counter)
    {
        var support=counter.GetComponent<MeshRenderer>();
        support.sharedMaterial=Finish("795039");
        support.forceRenderingOff=true;
        Box(counter, "Sage cabinet body", new Vector3(0,-.83f,0), new Vector3(2.62f,2.38f,1.74f), "556D5F", solid: true);
        Box(counter, "Oiled oak worktop", new Vector3(0,.44f,0), new Vector3(2.82f,.18f,1.95f), "B58A58", solid: true);
        Box(counter, "Recessed plinth", new Vector3(0,-2.08f,0), new Vector3(2.48f,.16f,1.58f), "48392D");
        foreach (int side in new[] { -1, 1 })
            foreach (int door in new[] { -1, 1 })
            {
                Box(counter, "Inset cabinet door", new Vector3(door * .64f,-.75f,side * .89f),
                    new Vector3(1.13f,1.65f,.12f), "718B77");
                Box(counter, "Brass pull", new Vector3(door * .28f,-.35f,side * .99f),
                    new Vector3(.24f,.10f,.10f), "D6AD65");
            }
    }
    internal static void Upgrade(Transform counter,bool backpack)
    {
        if(!counter||counter.Find(SampleName))return;
        var model=new GameObject(SampleName).transform;model.position=counter.GetComponent<Renderer>().bounds.center+Vector3.up*.17f;
        if(backpack){
            Box(model,"Canvas pack",new Vector3(0,.2f,0),new Vector3(.35f,.4f,.22f),"829278");
            Box(model,"Front pocket",new Vector3(0,.13f,-.13f),new Vector3(.28f,.17f,.07f),"AC845A");
        }else{
            Box(model,"Work glove palm",new Vector3(0,.18f,0),new Vector3(.27f,.23f,.1f),"B48651");
            for(int i=0;i<4;i++)Box(model,"Glove finger",new Vector3((i-1.5f)*.067f,.34f,0),new Vector3(.058f,.16f-.025f*Mathf.Abs(i-1),.09f),"CEAA72");
            Box(model,"Glove thumb",new Vector3(-.15f,.21f,0),new Vector3(.07f,.13f,.09f),"CEAA72").localRotation=Quaternion.Euler(0,0,30);
            Box(model,"Wrist",new Vector3(0,.05f,0),new Vector3(.23f,.10f,.12f),"769480");
        }
        model.SetParent(counter,true);
    }
    internal static void Display(Transform counter,HayTool tool,HaystackDirector director)
    {
        if(!counter||counter.Find(SampleName))return;
        var source = tool switch
        {
            HayTool.Bucket => HayBucketVisualResources.InstantiateVisual(),
            HayTool.Fan => PortableFanPresentation.CreateVisual(),
            _ => director.CreateMarketSample(tool)
        };
        if(!source)return;
        RecoveryFarmTools.Apply(source.transform,tool);
        var sample=new GameObject(SampleName).transform;
        foreach(var original in source.GetComponentsInChildren<MeshRenderer>()){
            var mf=original.GetComponent<MeshFilter>();
            if(!mf||!mf.sharedMesh||!original.enabled||original.forceRenderingOff||original.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly||original.GetComponent<TMPro.TMP_Text>())continue;
            var piece=new GameObject(original.name).transform;piece.SetParent(sample,false);
            piece.SetPositionAndRotation(original.transform.position,original.transform.rotation);piece.localScale=original.transform.lossyScale;
            piece.gameObject.AddComponent<MeshFilter>().sharedMesh=mf.sharedMesh;
            piece.gameObject.AddComponent<MeshRenderer>().sharedMaterials=original.sharedMaterials;
        }
        source.SetActive(false);Object.Destroy(source);
        var parts=sample.GetComponentsInChildren<MeshRenderer>();
        if(parts.Length==0){Object.Destroy(sample.gameObject);return;}
        var bounds=parts[0].bounds;foreach(var p in parts)bounds.Encapsulate(p.bounds);
        var scale=1.04f/Mathf.Max(.001f,Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z));
        var surface=counter.GetComponent<Renderer>().bounds;
        var anchor=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
        sample.localScale=Vector3.one*scale;
        sample.position=new Vector3(surface.center.x,surface.max.y+.02f,surface.center.z)-anchor*scale;
        sample.SetParent(counter,true);
        var aisle = counter.GetComponentInParent<HayToolStationMarker>();
        var market = aisle ? aisle.transform : null;
        while (market && market.name != "Tool Market") market = market.parent;
        var layout = market ? market.Find("Hayfield market placement") : null;
        if (!layout) return;
        var towardAisle = layout.right * -Mathf.Sign(layout.InverseTransformPoint(surface.center).x);
        var plaque = new GameObject("Equipment nameplate").transform;
        plaque.SetParent(counter, true);
        plaque.SetPositionAndRotation(surface.center + towardAisle * .69f - Vector3.up * .13f,
            Quaternion.LookRotation(-towardAisle));
        Box(plaque, "Nameplate backing", Vector3.zero, new Vector3(1.15f,.21f,.08f), "48392D");
        var name = new GameObject("Equipment name").AddComponent<TextMesh>();
        name.transform.SetParent(plaque, false);
        name.transform.localPosition = new Vector3(0,0,-.052f);
        name.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        name.GetComponent<MeshRenderer>().sharedMaterial = name.font.material;
        name.anchor = TextAnchor.MiddleCenter;
        name.fontSize = 48;
        name.characterSize = .025f;
        name.color = new Color(1f,.94f,.78f);
        name.text = tool.ToString().ToUpperInvariant();
    }
}

internal sealed class RecoveryMarketWaypostLabel : MonoBehaviour
{
    TextMeshPro label;
    string locale;

    void Awake()
    {
        label = gameObject.AddComponent<TextMeshPro>();
        label.rectTransform.sizeDelta = new Vector2(1.85f, .43f);
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 3;
        label.enableAutoSizing = true;
        label.fontSizeMin = 1.1f;
        label.fontSizeMax = 3;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.color = new Color(1f, .94f, .77f);
        Refresh();
    }

    void LateUpdate()
    {
        if (locale != GameLocalization.CurrentCode)
            Refresh();
    }

    void Refresh()
    {
        locale = GameLocalization.CurrentCode;
        label.text = FarmHudCopy.DrawSign;
        GameUiTypography.Apply(label);
    }
}
