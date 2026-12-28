using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

// Shared attribution for local gift events. Call RecoveryGiftPanel.Trigger(key, json)
// on the Unity thread; the LIVE transport remains a separate integration.
public sealed class RecoveryViewerGifts : MonoBehaviour
{
    public sealed class Sender
    {
        public string Id, Name, Avatar, Event;
        private long added, removed;
        private long creditedAdded, creditedRemoved;
        private RecoveryGiftLeaderboard.Round leaderboardRound;
        private RecoveryViewerGifts portraits;
        internal bool CountsForLeaderboard;
        public long Added
        {
            get => added;
            set
            {
                added = value;
                Credit(ref creditedAdded, value, true);
            }
        }
        public long Removed
        {
            get => removed;
            set
            {
                removed = value;
                Credit(ref creditedRemoved, value, false);
            }
        }

        internal void BindLeaderboard(HaystackDirector pile, RecoveryViewerGifts portraitSource)
        {
            if (!CountsForLeaderboard || leaderboardRound != null) return;
            leaderboardRound = RecoveryGiftLeaderboard.For(pile);
            portraits = portraitSource;
        }

        private void Credit(ref long credited, long value, bool addition)
        {
            if (value <= credited || leaderboardRound == null) return;
            leaderboardRound.Record(this, portraits, addition, value - credited);
            credited = value;
        }

        internal bool ProgressSampledByRound;
        internal void TrackLeaderboardMeasurement(bool addition, Func<long> sample, long target, Func<bool> stillActive)
        {
            ProgressSampledByRound = leaderboardRound?.TrackMeasurement(final =>
            {
                long measured = sample();
                if (addition) Added = Math.Max(Added, measured);
                else Removed = Math.Max(Removed, measured);
                if (!final && measured < target && stillActive()) return false;
                ProgressSampledByRound = false;
                if (ReferenceEquals(JobProgress, sample)) JobProgress = null;
                return true;
            }) == true;
        }
        internal long ShownAdded;
        public Transform Model;
        internal List<Transform> Models;
        internal Func<long> JobProgress;
        internal bool Waiting;
        internal RecoveryStreamerClones CloneSquad;
        internal float RapidDeadline;
        public static Sender Parse(JObject json)
        {
            var nested=json["sender"] as JObject;
            string name=Clean((string)(nested?["name"] ?? nested?["nickname"] ?? json["nickname"] ?? json["viewer_name"] ?? json["viewer"] ?? json["name"]) ?? "Viewer",96);
            if(string.IsNullOrWhiteSpace(name))name="Viewer";
            return new Sender {Id=Clean((string)(nested?["id"] ?? json["viewer_id"]) ?? name,128), Name=name,
                Avatar=(string)(nested?["avatar_url"] ?? json["avatar_url"]) ?? "", Event=(string)json["event_id"]};
        }
        static string Clean(string value,int max)
        {
            if(string.IsNullOrWhiteSpace(value))return "";
            var chars=new System.Text.StringBuilder();
            foreach(char c in value)if(!char.IsControl(c)&&c!='<'&&c!='>')chars.Append(c);
            string result=chars.ToString().Trim();
            int[] elements = StringInfo.ParseCombiningCharacters(result);
            return elements.Length > max ? result.Substring(0,elements[max]) : result;
        }
    }
    sealed class Notice { public string Key, Text; public Sender Sender; public float Until; public Transform Anchor; public float Lift; public Vector3? PopupPosition; public RecoveryHayCourier Courier; public int ComboCount; public Vector2? PlaneCardPosition; public bool PlaneCardOnLeft; }
    readonly List<Rect> cardPositions=new List<Rect>();
    readonly HashSet<string> visibleYeetViewers = new HashSet<string>();
    readonly List<Notice> notices=new List<Notice>();
    readonly Dictionary<string,Texture2D> portraits=new Dictionary<string,Texture2D>();
    readonly HashSet<string> loading=new HashSet<string>();
    readonly Queue<string> pendingPortraits = new Queue<string>();
    readonly HashSet<string> events=new HashSet<string>();
    readonly Queue<string> eventOrder=new Queue<string>();
    readonly List<RecoveryViewerGiftActor> actors=new List<RecoveryViewerGiftActor>();
    readonly Queue<Action> pending=new Queue<Action>();
    Texture2D fallback;
    GUIStyle label,small,courierSpeech;
    GUIStyle rapidPrompt;
    Font identityFont, myanmarFont;
    HaystackDirector lastDirector;
    internal Sender SenderFor(string key)=>notices.FindLast(n=>n.Key==key)?.Sender;
    internal bool HasAnchor(string key)=>notices.Exists(n=>n.Key==key && n.Anchor);
    public int NoticeCount=>notices.Count;
    internal bool UsesNoticeTimer(string key) =>
        key is not ("StrawSahur" or "HayRain" or "Jail" or "RapidSweep" or "HayVacuum" or
                    "HarvestFlamethrower" or "HayRover" or "PigParade" or "MeteorLasso" or "StrawAscension" or "Tornado")
        && notices.Exists(n => n.Key == key && n.Until > Time.time);
    internal bool HasRunningActors => actors.Count > 0;
    internal bool HasNativeEffectInProgress => notices.Exists(n => n.Until > Time.time &&
        n.Key is "Yeet" or "HotPotato" or "WhiteHole" or "BlackHole" or "PillTrip" or "BeeSwarm" or "Jail" or "ShrinkStreamer" or "HayCourier" or "Harvest" or "StreamerClones");
    public int ActiveActors=>actors.Count;
    public int PendingEntities=>pending.Count;
    public int AcceptedEvents {get;private set;}
    public int FinishedEntities {get;private set;}
    public int TotalCollected {get;private set;}
    public int TotalPaid {get;private set;}
    public static bool IsEntity(string key)=>key=="HayRover"||key=="PigParade"||key=="HayDrone";
    public bool Accept(Sender sender)
    {
        // Only upstream event IDs deduplicate. Repeat gifts without IDs are distinct sends.
        if(!string.IsNullOrEmpty(sender.Event))
        {
            if(!events.Add(sender.Event))return false;
            eventOrder.Enqueue(sender.Event);
            if(eventOrder.Count>4096)events.Remove(eventOrder.Dequeue());
        }
        AcceptedEvents++; return true;
    }
    public void Present(string key,Sender sender,float seconds,Transform anchor,string text=null,float lift=1.6f,int comboCount=1)
    {
        notices.RemoveAll(n=>n.Key==key && (n.Sender==sender || key==RecoveryHayBlower.GiftName && anchor && n.Anchor==anchor || key=="Tornado" && n.Sender.Id==sender.Id && n.Sender.Event==sender.Event));
        notices.Add(new Notice {Key=key,Sender=sender,Until=Time.time+Mathf.Max(5,seconds),Anchor=anchor,
            Lift=lift,Text=text??DisplayName(key),ComboCount=comboCount,
            Courier=key==RecoveryHayCourier.GiftName && anchor ? anchor.GetComponentInParent<RecoveryHayCourier>() : null});
        FetchPortrait(sender.Avatar);
    }
    public static string DisplayName(string key)=>RecoveryGiftCatalog.CommandName(key) ?? (key==RecoveryHayVacuum.GiftName?"Hay Vacuum":key==RecoveryHayCourier.GiftName?"Hay Courier":key==RecoveryRapidSweep.GiftName?"Rapid Sweep":key=="ResetGameNow"?"Reset Pile":key=="ReleaseJail"?"Jail Break":
        System.Text.RegularExpressions.Regex.Replace(key,"([a-z])([A-Z])","$1 $2"));
    private static string GiftCaption(Notice notice)
    {
        string locale = GameLocalization.CurrentCode;
        string caption = notice.Text == DisplayName(notice.Key)
            ? RecoveryGiftCatalog.LocalizedName(notice.Key) ?? GameLocalization.Text(notice.Text)
            : GameLocalization.Text(notice.Text);
        return GameLocalizationSupplement.ForDisplay(notice.ComboCount > 1 ? $"{caption} ×{notice.ComboCount}" : caption, locale);
    }

    internal void Dismiss(string key, Sender sender) => notices.RemoveAll(n => n.Key == key && n.Sender == sender);

    public static float AttributionSeconds(string key)
    {
        switch(key) {case "FlipScreen":return 15;case "PillTrip":return 40;case "Jail":return RecoveryLicensedCage.DefaultSeconds;case "Tornado":return 45;
            case "HotPotato":return 5;case "Yeet":return 6;case "BananaPeel":return 3;default:return 8;}
    }
    internal bool HasRoomFor(string key) => actors.Count+(key=="PigParade"?3:1)<=12 && (key!="PigParade" || !actors.Exists(a=>a && a.Group.Key==key));
    public void Spawn(string key,Sender sender,HaystackDirector director)
    {
        lastDirector=director;
        // Finite actor count; additional accepted sends wait and retain their sender.
        int count=1;
        long snapshot=director.RemainingPileHay;
        int budget=key=="PigParade"?0:(int)Math.Min(key=="HayRover"?180000:20000,
            Math.Floor(snapshot*(key=="HayRover"?.24:.20)));
        Action build=()=>Build(key,sender,director,count,budget);
        if(!HasRoomFor(key)) {pending.Enqueue(build);Present(key,sender,6,null,key == "PigParade" ? null : "Waiting for space · "+DisplayName(key));}
        else build();
    }
    void Build(string key,Sender sender,HaystackDirector director,int count,int budget)
    {
        if(!director||director!=HaystackDirector.ActiveLocalDirector)return;
        var group=new RecoveryViewerGiftGroup {Owner=this,Sender=sender,Key=key,Director=director,
            Started=Time.time+RecoveryGiftSpawnSmoke.LeadTime,Until=Time.time+(key=="PigParade"?15f:key=="HayRover"?10f:33f)+RecoveryGiftSpawnSmoke.LeadTime,Quota=budget,Remaining=count};
        Vector3 direction=Vector3.back;
        if(PlayerSpawnPoint.TryGetPose(0,director.gameObject.scene,out var spawn))direction=Vector3.ProjectOnPlane(spawn.position-director.DomeCenterWorld,Vector3.up).normalized;
        group.Angle=Mathf.Atan2(direction.z,direction.x)+actors.Count*.20f;
        for(int i=0;i<count;i++)
        {
            var go=new GameObject("Viewer "+key+" · "+sender.Name);
            SceneManager.MoveGameObjectToScene(go,director.gameObject.scene);
            var actor=go.AddComponent<RecoveryViewerGiftActor>();actors.Add(actor);actor.Build(group,i);
            if(count>1)(sender.Models??=new List<Transform>()).Add(go.transform.Find("Supplier model"));
        }
        if (group.Leader && key == "HayRover")
            RecoveryGiftSound.Play("rover", group.Leader.position, group.Leader, .57f);
        var badgeAnchor = group.Leader;
        if (key == "HayRover" && group.Leader)
        {
            var roof = new Bounds(group.Leader.position, Vector3.zero);
            foreach (var panel in group.Leader.Find("Supplier model").GetComponentsInChildren<MeshRenderer>())
                roof.Encapsulate(panel.bounds);
            badgeAnchor = new GameObject("Rover sender nameplate").transform;
            badgeAnchor.SetParent(group.Leader, false);
            badgeAnchor.position = new Vector3(roof.center.x, roof.max.y + .28f, roof.center.z);
        }
        Present(key,sender,33,badgeAnchor);
        Debug.Log("[ViewerGifts] Spawn "+key+" sender="+sender.Id+" quota="+budget+" actors="+count);
    }
    internal void End(RecoveryViewerGiftActor actor,RecoveryViewerGiftGroup group)
    {
        actors.Remove(actor);
        if(--group.Remaining!=0)return;
        group.Sender.Models=null;
        FinishedEntities++;TotalCollected+=group.Collected;TotalPaid+=group.Paid;
        if (group.Key == "PigParade") Dismiss(group.Key, group.Sender);
        else Present(group.Key, group.Sender, 8, null, "Finished");
        Debug.Log("[ViewerGifts] Finished "+group.Key+" sender="+group.Sender.Id+" hay="+group.Collected+" paid="+group.Paid+" quota="+group.Quota);
    }
    void Update()
    {
        while (activeDownloads < 3 && pendingPortraits.Count > 0)
            StartCoroutine(DownloadPortrait(pendingPortraits.Dequeue()));
        RecoveryGiftLeaderboard.Sample(HaystackDirector.ActiveLocalDirector);
        if(lastDirector&&lastDirector!=HaystackDirector.ActiveLocalDirector || !lastDirector&&actors.Count>0)ClearEntities();
        if(lastDirector&&(lastDirector.IsPileResetting||lastDirector.IsVictory))ClearEntities();
        if(actors.Count<=9&&pending.Count>0 && !actors.Exists(a=>a && a.Group.Key=="PigParade"))pending.Dequeue()();
        foreach(var notice in notices)
        {
            var sender=notice.Sender;
            if (notice.Key == "StrawSahur" && notice.ComboCount == 100 &&
                notice.Anchor && notice.Anchor.gameObject.activeInHierarchy)
                notice.Until = Mathf.Max(notice.Until, Time.time + 1.25f);
            if(notice.Anchor && notice.Anchor.gameObject.activeInHierarchy &&
                (notice.Key is RecoveryHayVacuum.GiftName or RecoveryHayBlower.GiftName or RecoveryHayCourier.GiftName or "HaystackDrop" or RecoveryHarvestGift.GiftName or RecoveryMeteorLasso.GiftName))
                notice.Until=Mathf.Max(notice.Until,Time.time+2);
            if(sender.JobProgress!=null && !sender.ProgressSampledByRound)
            {
                long done=sender.JobProgress();
                if(notice.Key=="WhiteHole" || notice.Key=="HayRain")sender.Added=done;
                else sender.Removed=done;
            }
            if (!AboveGrassChanges(notice)) ShowAddedHay(notice);
            if (IsHotPotatoCombo(notice) && notice.Anchor)
                notice.Until = Mathf.Max(notice.Until, Time.time + .2f);
            if(sender.Waiting || sender.Model && sender.Model.gameObject.activeInHierarchy && (sender.JobProgress!=null || notice.Key is "Airstrike" or "HotPotato"))
                notice.Until=Mathf.Max(notice.Until,Time.time+2);
        }
        notices.RemoveAll(n=>Time.time>=n.Until);
    }
    static void ShowAddedHay(Notice notice)
    {
        var anchor = notice.Sender.Model ? notice.Sender.Model : notice.Anchor;
        if (anchor)
            notice.PopupPosition = anchor.position + Vector3.up * Mathf.Max(1.3f, notice.Lift + .6f);
        long added = notice.Sender.Added;
        if (added <= notice.Sender.ShownAdded) return;

        Vector3? position = notice.PopupPosition;
        var pile = HaystackDirector.ActiveLocalDirector;
        if (!position.HasValue && pile)
            position = pile.DomeCenterWorld + Vector3.up * pile.DomeHeight;
        if (!position.HasValue) return;

        HaySalePopupPool.ShowHayAdded(position.Value, (int)Math.Min(int.MaxValue, added - notice.Sender.ShownAdded));
        notice.Sender.ShownAdded = added;
    }
    public void ClearEntities()
    {
        pending.Clear();
        foreach(var actor in actors.ToArray())if(actor)Destroy(actor.gameObject);
        actors.Clear(); lastDirector=null;
    }
    RecoveryHayCountHud hayCounter;
    void Awake()
    {
        hayCounter=GetComponent<RecoveryHayCountHud>();
        fallback=new Texture2D(40,40,TextureFormat.RGBA32,false);
        var pixels=new Color[1600];
        for(int y=0;y<40;y++)for(int x=0;x<40;x++)
        {float dx=x-19.5f,dy=y-19.5f;bool head=dx*dx+(dy-6)*(dy-6)<35;bool shoulders=dx*dx+(dy+13)*(dy+13)<150;
            pixels[y*40+x]=dx*dx+dy*dy>380?Color.clear:head||shoulders?new Color(.99f,.90f,.69f):new Color(.37f,.26f,.15f);}
        fallback.SetPixels(pixels);fallback.Apply();
    }
    const int PortraitLimit = 64;
    internal void FetchPortrait(string url)
    {
        if(string.IsNullOrEmpty(url)||loading.Contains(url)||portraits.ContainsKey(url))return;
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!="https")return;
        // Prefer recent cards under network pressure. This queue contains only image URLs.
        if (pendingPortraits.Count >= PortraitLimit) loading.Remove(pendingPortraits.Dequeue());
        loading.Add(url);
        pendingPortraits.Enqueue(url);
    }
    int activeDownloads;
    IEnumerator DownloadPortrait(string url)
    {
        activeDownloads++;
        try
        {
            using var request=UnityWebRequestTexture.GetTexture(url,true);
            request.timeout=8;
            request.redirectLimit=2;
            yield return request.SendWebRequest();
            if(request.result!=UnityWebRequest.Result.Success) yield break;
            var texture=DownloadHandlerTexture.GetContent(request);
            if(!texture) yield break;
            if(texture.width>2048 || texture.height>2048) { Destroy(texture); yield break; }
            // A count limit alone permits 64 large avatars to retain over a gigabyte.
            const long pixelBudget = 8L * 1024 * 1024;
            long pixels = (long)texture.width * texture.height;
            foreach (var cached in portraits.Values)
                if (cached) pixels += (long)cached.width * cached.height;
            while(portraits.Count>=PortraitLimit || pixels > pixelBudget)
            {
                string victim=null;
                foreach(var entry in portraits)
                {
                    if(victim==null) victim=entry.Key;
                    if(!notices.Exists(n=>n.Sender.Avatar==entry.Key)) { victim=entry.Key; break; }
                }
                var evicted = portraits[victim];
                if (evicted) pixels -= (long)evicted.width * evicted.height;
                Destroy(evicted);
                portraits.Remove(victim);
            }
            portraits[url]=texture;
        }
        finally
        {
            activeDownloads--;
            loading.Remove(url);
        }
    }
    public Texture Portrait(Sender sender)=>PortraitForUrl(sender.Avatar);
    internal Texture PortraitForUrl(string url)=>url != null && portraits.TryGetValue(url,out var tex)&&tex?tex:fallback;
    internal Texture DownloadedPortrait(Sender sender)=>portraits.TryGetValue(sender.Avatar,out var tex)?tex:null;
    void Styles()
    {
        if(label!=null){RefreshCaptionFont();return;}
        identityFont=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","Arial","Myanmar Text","Yu Gothic UI","Malgun Gothic","Microsoft JhengHei","Leelawadee UI"},16);
        label=new GUIStyle(GUI.skin.label){fontSize=26,fontStyle=FontStyle.Bold,richText=false,wordWrap=true};label.normal.textColor=Color.white;
        label.font=identityFont;
        small=new GUIStyle(label){fontSize=22,fontStyle=FontStyle.Normal};
        courierSpeech = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, wordWrap = true, padding = new RectOffset(12, 12, 4, 4) };
        RefreshCaptionFont();
    }
    private void RefreshCaptionFont()
    {
        if (GameLocalization.CurrentCode == "my")
        {
            if (!myanmarFont) myanmarFont = Font.CreateDynamicFontFromOSFont("Myanmar Text", 22);
            small.font = myanmarFont;
        }
        else
        {
            small.font = identityFont;
        }
    }
    float CardWidth(Notice notice, float limit)
    {
        float textWidth = Mathf.Max(label.CalcSize(new GUIContent(notice.Sender.Name)).x,
            small.CalcSize(new GUIContent(GiftCaption(notice))).x);
        return Mathf.Min(limit, Mathf.Max(150, Mathf.Ceil(textWidth) + 86));
    }

    float CardHeight(Notice notice, float width)
    {
        float textWidth = width - 82;
        return Mathf.Max(66, 22 + Mathf.Ceil(label.CalcHeight(new GUIContent(notice.Sender.Name), textWidth))
            + Mathf.Ceil(small.CalcHeight(new GUIContent(GiftCaption(notice)), textWidth)));
    }

    bool cardPrepared;
    void PrepareCard()
    {
        if (cardPrepared || !HaystackDirector.ActiveLocalDirector) return;
        cardPrepared = true;
        const string letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
        string caption = RecoveryGiftCatalog.LocalizedName("HayRain") ?? "Hay Rain";
        if(label.font) label.font.RequestCharactersInTexture(letters, label.fontSize, label.fontStyle);
        if(small.font) small.font.RequestCharactersInTexture(caption, small.fontSize, small.fontStyle);
        // Warm the two measurement styles before the first visible gift card.
        label.CalcSize(new GUIContent(letters));
        small.CalcSize(new GUIContent(caption));
        // Exercise the same legacy text draw during farm setup. Keep it behind the loading cover.
        var saved = GUI.color;
        GUI.color = new Color(1f,1f,1f,.001f);
        Card(new Rect(0,0,390,82),new Sender {Name="Viewer",Avatar=""},caption,true);
        GUI.color = saved;
    }
    void Card(Rect box, Sender sender, string text, bool plainBackground = false)
    {
        var tint = GUI.color;
        var background = new Color(.18f,.22f,.12f,.94f);
        if (plainBackground)
        {
            GUI.color = tint * background;
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = tint;
        }
        else GUI.DrawTexture(box, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, background, 0f, 12f);
        GUI.color = tint * new Color(.93f,.70f,.32f);
        GUI.DrawTexture(new Rect(box.x+7,box.center.y-26,52,52),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0f,Color.white,0f,26f);
        GUI.color = tint;
        GUI.DrawTexture(new Rect(box.x+10,box.center.y-23,46,46), Portrait(sender), ScaleMode.ScaleToFit,true);
        var name = new GUIContent(sender.Name);
        var action = new GUIContent(text);
        var row = new Rect(box.x+64,box.y+8,box.width-74,0);
        row.height = Mathf.Ceil(label.CalcHeight(name,row.width - 8));
        GUI.Label(row,name,label);
        row.y += row.height + 4;
        row.height = Mathf.Ceil(small.CalcHeight(action,row.width - 8));
        GUI.color = tint * new Color(1f,.88f,.61f,1f);
        GUI.Label(row,action,small);
        GUI.color = tint;
    }
    string departureTitle,departureDetail;
    Color departureColor;
    float departureUntil;
    GUIStyle departureHeading,departureCaption;
    public void ShowWorkerDeparture(string message)
    {
        if(string.IsNullOrEmpty(message))return;
        bool idle=message=="No helpers are working right now";
        departureTitle=idle?"NO WORKERS ON DUTY":"WORKER CLOCKED OFF";
        departureDetail=message;
        departureColor=idle?new Color(.9f,.73f,.35f):new Color(1f,.44f,.19f);
        departureUntil=Time.time+3.5f;
    }
    Texture2D cloneCardBackground;
    GUIContent cloneName,cloneCaption;
    float cloneLabelHeight,cloneWidth,cloneHeight,cloneLimit;
    void PrepareCloneCard(Notice n,float limit,string caption)
    {
        if(cloneCardBackground && cloneName.text==n.Sender.Name && cloneCaption.text==caption && limit==cloneLimit)return;
        cloneLimit=limit;
        cloneName=new GUIContent(n.Sender.Name);cloneCaption=new GUIContent(caption);
        cloneWidth=CardWidth(n,limit);cloneHeight=CardHeight(n,cloneWidth);
        cloneLabelHeight=Mathf.Ceil(label.CalcHeight(cloneName,cloneWidth-82));
        if(cloneCardBackground)Destroy(cloneCardBackground);
        int w=Mathf.CeilToInt(cloneWidth),h=Mathf.CeilToInt(cloneHeight);
        cloneCardBackground=new Texture2D(w,h,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
        var pixels=new Color32[w*h];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            float dx=Mathf.Max(0f,Mathf.Abs(x+.5f-w*.5f)-(w*.5f-12f));
            float dy=Mathf.Max(0f,Mathf.Abs(y+.5f-h*.5f)-(h*.5f-12f));
            pixels[y*w+x]=new Color(.18f,.22f,.12f,.89f*Mathf.Clamp01(12.5f-Mathf.Sqrt(dx*dx+dy*dy)));
        }
        cloneCardBackground.SetPixels32(pixels);cloneCardBackground.Apply(false,true);
    }
    bool DrawCloneCards(Notice notice,float width,float height)
    {
        var squad=notice.Sender.CloneSquad;
        if(!squad)return false;
        PrepareCloneCard(notice,Mathf.Min(width-32,390),GiftCaption(notice));
        var avatar=Portrait(notice.Sender);
        Rect safe=Screen.safeArea;
        const float size=.80f;
        float units=width/(size*safe.width);
        var original=GUI.matrix;
        float pixelScale=1f/units;
        int shown=0;
        var tint=GUI.color;
        for(int index=0;index<squad.ActiveCount;index++){
            if(!squad.CloneScreenPoint(index,notice.Sender,out var point,out float rowOffset))continue;
            float x=(point.x*Screen.width-safe.xMin)*units-cloneWidth*.5f;
            float y=(safe.yMax-point.y*Screen.height)*units-cloneHeight-4-rowOffset*(cloneHeight+3);
            // One physical-pixel origin for the whole badge. IMGUI text and textures
            // must not round their moving local coordinates independently.
            Vector2 origin=new Vector2(Mathf.Round(safe.xMin+x*pixelScale),
                Mathf.Round(Screen.height-safe.yMax+y*pixelScale));
            GUI.matrix=Matrix4x4.TRS(origin,Quaternion.identity,new Vector3(pixelScale,pixelScale,1));
            var box=new Rect(0,0,cloneWidth,cloneHeight);
            shown++;
            GUI.DrawTexture(box,cloneCardBackground);
            GUI.color = tint * new Color(.93f,.70f,.32f);
        GUI.DrawTexture(new Rect(box.x+7,box.center.y-26,52,52),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0f,Color.white,0f,26f);
        GUI.color = tint;
        GUI.DrawTexture(new Rect(box.x+10,box.center.y-23,46,46),avatar,ScaleMode.ScaleToFit);
            var line=new Rect(box.x+64,box.y+8,box.width-74,cloneLabelHeight);
            GUI.Label(line,cloneName,label);
            line.y+=cloneLabelHeight+4;line.height=box.yMax-line.y;
            GUI.color=tint*new Color(1f,.88f,.61f,1f);
            GUI.Label(line,cloneCaption,small);
            GUI.color=tint;
        }
        GUI.matrix=original;
        return shown>0;
    }
    void DrawWorkerDeparture(float width,float height)
    {
        float remaining=departureUntil-Time.time;
        if(remaining<=0 || departureTitle==null)return;
        if(departureHeading==null)
        {
            departureHeading=new GUIStyle(label){fontSize=30,alignment=TextAnchor.MiddleCenter};
            departureCaption=new GUIStyle(small){fontSize=23,alignment=TextAnchor.MiddleCenter};
        }
        float w = Mathf.Min(width-32,560);
        float titleHeight = departureHeading.CalcHeight(new GUIContent(departureTitle),w-24);
        float detailHeight = departureCaption.CalcHeight(new GUIContent(departureDetail),w-24);
        var box = new Rect((width-w)/2,height*.19f,w,titleHeight+detailHeight+26);
        cardPositions.Add(box);
        Color original=GUI.color;
        float alpha=Mathf.Clamp01(remaining/.45f)*original.a;
        GUI.color=new Color(.10f,.065f,.045f,.97f*alpha);
        GUI.DrawTexture(box,Texture2D.whiteTexture);
        GUI.color=new Color(departureColor.r,departureColor.g,departureColor.b,alpha);
        GUI.DrawTexture(new Rect(box.x,box.y,w,4),Texture2D.whiteTexture);
        GUI.Label(new Rect(box.x+12,box.y+8,w-24,titleHeight),departureTitle,departureHeading);
        GUI.color=new Color(1,1,1,alpha);
        GUI.Label(new Rect(box.x+12,box.y+14+titleHeight,w-24,detailHeight),departureDetail,departureCaption);
        GUI.color=original;
    }
    // Cinematics can temporarily move a camera only during rendering.
    static int broadcastFrame = -1;
    static Matrix4x4 broadcastProjection;
    static Vector3 broadcastRight;
    internal static void CaptureBroadcast(Camera camera)
    {
        broadcastProjection = camera.projectionMatrix * camera.worldToCameraMatrix;
        broadcastRight = camera.transform.right;
        broadcastFrame = Time.frameCount;
    }
    int viewFrame=-1;
    float viewDepth;
    Matrix4x4 worldToClip;
    void OnEnable()=>UnityEngine.Rendering.RenderPipelineManager.endCameraRendering+=RememberView;
    void OnDisable()=>UnityEngine.Rendering.RenderPipelineManager.endCameraRendering-=RememberView;
    void RememberView(UnityEngine.Rendering.ScriptableRenderContext context,Camera camera)
    {
        if(camera.cameraType!=CameraType.Game || camera.targetTexture || (camera.cullingMask & 1)==0 ||
            (viewFrame==Time.frameCount && camera.depth<viewDepth))return;
        viewFrame=Time.frameCount;
        viewDepth=camera.depth;
        worldToClip=camera.projectionMatrix*camera.worldToCameraMatrix;
    }
    bool DrawAt(Notice notice,Transform model,Camera camera,float width,float height,bool clustered)
    {
        if(!model || !model.gameObject.activeInHierarchy || !camera)return false;
        if (notice.Key == "Tornado")
        {
            // The funnel can fill the view while its ground-level origin is off-screen.
            for (float heightAboveGround = 30f; heightAboveGround >= 6f; heightAboveGround -= 6f)
            {
                if (DrawAtPosition(notice, model.position + Vector3.up * heightAboveGround, camera, width, height, clustered))
                    return true;
            }
        }
        return DrawAtPosition(notice, model.position + Vector3.up * notice.Lift, camera, width, height, clustered);
    }

    bool DrawAtPosition(Notice notice,Vector3 position,Camera camera,float width,float height,bool clustered)
    {
        if (!TryProject(position, camera, out var point)) return false;
        return DrawViewportCard(notice, point, width, height, clustered);
    }

    bool TryProject(Vector3 position, Camera camera, out Vector3 point, bool useBroadcast = false)
    {
        point = default;
        bool broadcast = useBroadcast && broadcastFrame >= 0 && broadcastFrame >= Time.frameCount - 1;
        if(broadcast || viewFrame>=0 && viewFrame>=Time.frameCount-1)
        {
            var clip=(broadcast ? broadcastProjection : worldToClip)*new Vector4(position.x,position.y,position.z,1);
            if(clip.w<=0)return false;
            point=new Vector3(.5f+.5f*clip.x/clip.w,.5f+.5f*clip.y/clip.w,clip.w);
        }
        else point=camera.WorldToViewportPoint(position);
        return point.z>0 && point.x>=0 && point.x<=1 && point.y>=0 && point.y<=1;
    }

    Rect DrawEdgePointer(Vector3 position, Camera camera, float width, float height, float w, float h)
    {
        var projection = broadcastFrame >= 0 && broadcastFrame >= Time.frameCount - 1 ? broadcastProjection :
            viewFrame >= 0 && viewFrame >= Time.frameCount - 1 ? worldToClip : camera.projectionMatrix * camera.worldToCameraMatrix;
        var clip = projection * new Vector4(position.x, position.y, position.z, 1);
        // Clip coordinates retain the target's left/right direction even behind the camera.
        var direction = new Vector2(clip.x * Screen.width, -clip.y * Screen.height).normalized;
        if (direction.sqrMagnitude < .01f) direction = Vector2.down;
        var center = new Vector2(width, height) * .5f;
        var limit = center - new Vector2(w, h) * .5f - Vector2.one * 28f;
        float travel = Mathf.Min(limit.x / Mathf.Max(.0001f, Mathf.Abs(direction.x)),
                                 limit.y / Mathf.Max(.0001f, Mathf.Abs(direction.y)));
        var boxCenter = center + direction * travel;
        float border = Mathf.Min(w * .5f / Mathf.Max(.0001f, Mathf.Abs(direction.x)),
                                 h * .5f / Mathf.Max(.0001f, Mathf.Abs(direction.y)));
        var tip = boxCenter + direction * (border + 18f);
        var matrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg, tip);
        GUIUtility.RotateAroundPivot(35f, tip);
        GUI.DrawTexture(new Rect(tip.x-14,tip.y-2,14,4), Texture2D.whiteTexture);
        GUIUtility.RotateAroundPivot(-70f, tip);
        GUI.DrawTexture(new Rect(tip.x-14,tip.y-2,14,4), Texture2D.whiteTexture);
        GUI.matrix = matrix;
        return new Rect(boxCenter.x-w*.5f, boxCenter.y-h*.5f, w, h);
    }
    bool DrawViewportCard(Notice notice, Vector2 point, float width, float height, bool clustered, bool centered = false, bool fixedPosition = false)
    {
        float cardWidth=CardWidth(notice, Mathf.Min(width - 32, 390));
        float cardHeight=CardHeight(notice,cardWidth);
        if (cardHeight > height - 185) return false;
        Rect safe = Screen.safeArea;
        float unitsPerPixel = width / safe.width;
        float x = (point.x * Screen.width - safe.xMin) * unitsPerPixel;
        float y = (safe.yMax - point.y * Screen.height) * unitsPerPixel;
        var rect = new Rect(centered ? (width-cardWidth)*.5f : Mathf.Clamp(x+8,16,width-cardWidth-16),
            Mathf.Clamp(y-cardHeight,165,height-cardHeight-20),cardWidth,cardHeight);
        if (fixedPosition)
        {
            cardPositions.Add(rect);
            Card(rect, notice.Sender, GiftCaption(notice));
            return true;
        }

        float preferred=rect.y;
        for(int step=0;step<=cardPositions.Count*2;step++)
        {
            rect.y=preferred+(step%2==0?-1:1)*((step+1)/2)*(cardHeight+8);
            if(rect.y<165 || rect.yMax>height-20)continue;
            bool overlap=false;
            foreach(var used in cardPositions)if(rect.Overlaps(used)){overlap=true;break;}
            if(overlap){if(clustered)return false;continue;}
            cardPositions.Add(rect);
            Card(rect,notice.Sender,GiftCaption(notice));
            return true;
        }
        return false;
    }
    internal int LastBombBadgeFrame { get; private set; } = -1;
    bool DrawAirstrike(Notice notice, Camera camera, float width, float height)
    {
        bool drewBomb = false;
        var bombs = notice.Sender.Models;
        if (bombs != null)
            foreach (var bomb in bombs)
                if (bomb && bomb.gameObject.activeInHierarchy && TryProject(bomb.position, camera, out var point))
                {
                    Rect safe = Screen.safeArea;
                    float scale = width / safe.width;
                    float x = (point.x * Screen.width - safe.xMin) * scale;
                    float y = (safe.yMax - point.y * Screen.height) * scale;
                    float w = CardWidth(notice, Mathf.Min(width - 32, 390));
                    float h = CardHeight(notice, w);
                    var box = new Rect(Mathf.Clamp(x - w * .5f, 0, width - w),
                        Mathf.Clamp(y - h - 4, 0, height - h), w, h);
                    Card(box, notice.Sender, GiftCaption(notice));
                    LastBombBadgeFrame = Time.frameCount;
                    drewBomb = true;
                }
        if (drewBomb) return true;
        if(AirstrikeGiftCamera.FramingPlane && DrawViewportCard(notice,new Vector2(.10f,.48f),width,height,false))return true;
        return DrawAt(notice, notice.Sender.Model, camera, width, height, false)
            || DrawViewportCard(notice, new Vector2(.5f, 1f), width, height, false, centered: true);
    }

    static bool AboveGrassChanges(Notice notice) =>
        notice.Sender.Added > 0 || notice.Sender.Removed > 0 || notice.Key is
            "HayRain" or "HayVacuum" or "HotPotato" or "RapidSweep" or "HayRover" or "StreamerClones" or
            "HarvestFlamethrower" or "Harvest" or "Airstrike" or "MeteorLasso" or "StrawAscension" or
            "StrawSahur" or "HaystackDrop" or "HayCourier" or "HayBlower" or "Airdrop" or "Tornado" or
            "HayDrone" or "BlackHole" or "WhiteHole" or "RemoveHay" or "AddHay" or "Helpers" or "ResetGameNow";
    static bool BelowComments(string key) => key is "HayRain" or "HayEngraving" or "Tornado"
        or RecoveryMeteorLasso.GiftName or "Airstrike" or RecoveryStrawAscension.GiftName;

    static bool IsHotPotatoCombo(Notice n) => n.Key == "HotPotato" && n.ComboCount > 1;

    static bool UsesCommentRow(Notice n)
    {
        if (n.Key is "Yeet" or "PigParade" || IsHotPotatoCombo(n)) return false;
        if (BelowComments(n.Key)) return true;
        if (n.Key == "StrawSahur" || n.Key == RecoveryHayVacuum.GiftName || !AboveGrassChanges(n)) return false;
        if (n.Text == DisplayName(n.Key) && n.Key is ("Airdrop" or "HayRover" or "HayCourier" or "HayBlower" or "HotPotato")) return false;
        var squad = n.Sender.CloneSquad;
        if (n.Key == RecoveryStreamerClones.GiftName && squad)
            for (int i = 0; i < squad.ActiveCount; i++)
                if (squad.CloneScreenPoint(i, n.Sender, out _, out _)) return false;
        return true;
    }

    GUIStyle senderName, senderGift;
    internal void DrawCommentSenders(float y, string film = null)
    {
        Styles();
        senderName ??= new GUIStyle(label) { fontSize = 26, wordWrap = false, clipping = TextClipping.Clip };
        senderGift ??= new GUIStyle(small) { fontSize = 15, wordWrap = false, clipping = TextClipping.Clip };
        // Convert the original sender-card units into the comment HUD coordinate system.
        Rect safe = Screen.safeArea;
        float oldScale = Mathf.Min(safe.height / 900f, safe.width / 1280f);
        float unit = oldScale / RecoveryAudienceEvents.HudCardScale;
        float avatarSize = 46f * unit;
        senderName.fontSize = Mathf.Max(1, Mathf.RoundToInt(label.fontSize * unit));
        senderGift.font = small.font;
        var original = GUI.color;
        float firstY = y, x = 0;
        for (int i = film == null ? notices.Count - 1 : 0; i >= 0; i--)
        {
            var n = film == null ? notices[i] : filmSenders[film];
            if (film == null && !UsesCommentRow(n)) continue;
            if (GUIUtility.GUIToScreenPoint(new Vector2(x,y+56)).y > Screen.height - 4)
            {
                x += 331;
                y = firstY;
                if (GUIUtility.GUIToScreenPoint(new Vector2(x+325,y)).x > Screen.width - 4) break;
            }
            var row = new Rect(x,y,325,56);
            GUI.DrawTexture(row, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(.17f,.20f,.12f,.95f), 0f, 8f);
            GUI.DrawTexture(new Rect(x+7,y+(56f-avatarSize)*.5f,avatarSize,avatarSize), Portrait(n.Sender), ScaleMode.ScaleToFit);
            GUI.Label(new Rect(x+64,y,255,36), n.Sender.Name, senderName);
            GUI.color = original * new Color(1f,.88f,.61f);
            GUI.Label(new Rect(x+64,y+33,255,22), GiftCaption(n), senderGift);
            GUI.color = original;
            y += 60;
        }
    }
    internal float GrassSenderHeight(float width)
    {
        Styles();
        float space = 0;
        foreach (var notice in notices)
            if (notice.Key != "StrawSahur" && !(HaystackDirector.ActiveLocalDirector?.FarmTasksActive == true && UsesCommentRow(notice)) && !((notice.Key == "Airdrop" || notice.Key == "Airstrike") && notice.Text == DisplayName(notice.Key)) && (notice.Key != "HotPotato" || IsHotPotatoCombo(notice)) && !((notice.Key == "HayRover" || notice.Key == RecoveryHayCourier.GiftName || notice.Key == RecoveryHayBlower.GiftName) && notice.Anchor) && AboveGrassChanges(notice))
                space += CardHeight(notice, CardWidth(notice, Mathf.Min(390, width - 32))) + 10;
        return space;
    }
    Rect PlaceSahurBadge(Rect ideal, Rect safe, float scale)
    {
        // Evaluate positions in screen pixels so the badge and HUD use the same coordinates.
        float top = Screen.height - safe.yMax;
        var desired = new Vector2(safe.xMin + ideal.x * scale, top + ideal.y * scale);
        var size = ideal.size * scale;
        float hud = RecoveryAudienceEvents.HudScale, card = RecoveryAudienceEvents.HudCardScale;
        Span<Rect> obstacles = stackalloc Rect[] {
            new Rect(24*hud, 110*hud-76*card, 396*card, 57*card),
            new Rect(24*hud, 110*hud-10*card, 325*card, 430*card),
            hayCounter ? new Rect(hayCounter.PanelRect.xMin, hayCounter.PanelRect.yMin, hayCounter.PanelRect.width, Mathf.Max(hayCounter.PanelRect.height, RecoveryHayCountHud.NeedleRowBottom-hayCounter.PanelRect.yMin)) : default,
            RecoveryYeetCannon.FirstRecordBounds, RecoveryYeetCannon.SecondRecordBounds
        };
        float gap = 5 * scale;
        Vector2 best = desired;
        float bestScore = float.PositiveInfinity;
        for (int i = -1; i < obstacles.Length*2; i++)
        for (int j = -1; j < obstacles.Length*2; j++)
        {
            float x = i < 0 ? desired.x : (i%2 == 0 ? obstacles[i/2].xMin-size.x-gap : obstacles[i/2].xMax+gap);
            float y = j < 0 ? desired.y : (j%2 == 0 ? obstacles[j/2].yMin-size.y-gap : obstacles[j/2].yMax+gap);
            var pos = new Vector2(Mathf.Clamp(x,safe.xMin+gap,safe.xMax-size.x-gap),
                Mathf.Clamp(y,top+gap,top+safe.height-size.y-gap));
            var candidate = new Rect(pos,size);
            float score = (pos-desired).sqrMagnitude;
            foreach (var obstacle in obstacles)
                if (obstacle.width > 0 && candidate.Overlaps(obstacle)) { score = float.PositiveInfinity; break; }
            if (score < bestScore) { bestScore = score; best = pos; }
        }
        ideal.position = (best-new Vector2(safe.xMin,top))/scale;
        return ideal;
    }
    readonly Dictionary<string, Notice> filmSenders = new Dictionary<string, Notice>();
    internal void RememberFilmSender(string key, Sender sender)
    {
        if (sender == null || !(key is "Tornado" or "Airstrike" or "HayRain" or "HayEngraving" or RecoveryStrawAscension.GiftName or RecoveryMeteorLasso.GiftName)) return;
        filmSenders[key] = new Notice { Key=key, Sender=sender, Text=DisplayName(key) };
        FetchPortrait(sender.Avatar);
    }

    void OnGUI()
    {
        string film = RecoveryMeteorLasso.CoversHud ? RecoveryMeteorLasso.GiftName :
            RecoveryStrawAscension.HudOpacity < 1 ? RecoveryStrawAscension.GiftName :
            RecoveryHayEngraving.CoversHud ? "HayEngraving" : AirstrikeIntro.CoversHud ? "Airstrike" :
            TornadoGiftFilm.CoversHud ? "Tornado" :
            HayRainIntro.CoversHud ? "HayRain" : null;
        if (film != null)
        {
            if (Event.current.type == EventType.Repaint && filmSenders.TryGetValue(film,out var notice))
            {
                var saved = GUI.matrix; int oldDepth=GUI.depth; GUI.depth=-32768;
                RecoveryGiftPanel.DrawFilmSender(this,film);
                GUI.matrix = saved; GUI.depth=oldDepth;
            }
            return;
        }
        using var spotlightFade = new RecoveryStrawAscension.HudFadeScope(GUI.color);
        using var sahurUi = SahurImpactFeedback.OffsetGui();
        if(Event.current.type!=EventType.Repaint)return;
        Styles();
        PrepareCard();
        var previous=GUI.matrix;
        Rect safe = Screen.safeArea;
        float scale = Mathf.Min(safe.height/900f,safe.width/1280f);
        if (scale <= 0) return;
        float width = safe.width/scale, height = safe.height/scale;
        var screenMatrix = Matrix4x4.TRS(new Vector3(safe.xMin,Screen.height-safe.yMax,0),
            Quaternion.identity,new Vector3(scale,scale,1));
        GUI.matrix = SahurImpactFeedback.Translation * screenMatrix;

        cardPositions.Clear();
        // Reserve the lower-center interaction HUD when placing world-anchored cards.
        cardPositions.Add(new Rect(width*.5f-300,height-372,600,220));
        var activeFarm = HaystackDirector.ActiveLocalDirector;
        if (activeFarm && activeFarm.FarmTasksActive && !activeFarm.IsVictory)
        {
            float hudScale = RecoveryAudienceEvents.HudScale;
            cardPositions.Add(new Rect(0, 0, (32 * hudScale + 325 * RecoveryAudienceEvents.HudCardScale) / scale, (118 * hudScale + 272 * RecoveryAudienceEvents.HudCardScale) / scale));
        }
        DrawWorkerDeparture(width,height);
        var camera=Camera.main;
        float meteorBottom=0;
        float senderTop = 130f;
        visibleYeetViewers.Clear();
        for(int i=notices.Count-1;i>=0;i--)
        {
            var n=notices[i];
            bool sahurFinisher = n.Key == "StrawSahur" && n.ComboCount == 100;
            if (n.Key == "StrawSahur" && n.ComboCount > 1 && !sahurFinisher) continue;
                if (n.Key == RecoveryRapidSweep.GiftName && n.Sender.RapidDeadline > Time.time)
                {
                    int seconds = Mathf.CeilToInt(n.Sender.RapidDeadline - Time.time);
                    rapidPrompt ??= new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
                    GUI.Box(new Rect(width * .5f - 300, height*.68f, 600, 78), GUIContent.none);
                    GUI.Label(new Rect(width * .5f - 300, height*.68f, 600, 36),
                        "Move closer and face the hay pile", rapidPrompt);
                    GUI.Label(new Rect(width * .5f - 40, height*.68f+36, 80, 36),
                        $"{seconds}s", rapidPrompt);
                }
            if (activeFarm && activeFarm.FarmTasksActive && !activeFarm.IsVictory && UsesCommentRow(n)) continue;
            if(n.Key==RecoveryStreamerClones.GiftName && DrawCloneCards(n,width,height))continue;
            if (n.Key == "Airdrop" && n.Text == DisplayName(n.Key))
            {
                var previousCardMatrix = GUI.matrix;
                GUI.matrix = screenMatrix;
                if (camera && n.Anchor && TryProject(n.Anchor.position, camera, out var plane, true))
                {
                    float w = CardWidth(n, Mathf.Min(width-32,390));
                    float h = CardHeight(n,w);
                    float x = (plane.x*Screen.width-safe.xMin)/scale;
                    float y = (safe.yMax-plane.y*Screen.height)/scale;
                    float separation = 22f;
                    bool broadcast = broadcastFrame >= 0 && broadcastFrame >= Time.frameCount - 1;
                    var right = broadcast ? broadcastRight : camera.transform.right;
                    var projection = broadcast ? broadcastProjection : viewFrame >= 0 && viewFrame >= Time.frameCount - 1
                        ? worldToClip : camera.projectionMatrix * camera.worldToCameraMatrix;
                    var tip = n.Anchor.position + right * RecoveryAirdropTrail.ArrivalRadius;
                    var clip = projection * new Vector4(tip.x, tip.y, tip.z, 1);
                    if (clip.w > .001f)
                        separation += .5f * Mathf.Abs(.5f + .5f * clip.x / clip.w - plane.x) * Screen.width / scale;
                    float rightRoom = width - 8 - x - separation - w;
                    float leftRoom = x - separation - w - 8;
                    if (rightRoom < 0 && leftRoom > 0) n.PlaneCardOnLeft = true;
                    else if (leftRoom < 0 && rightRoom > 0) n.PlaneCardOnLeft = false;
                    float left = n.PlaneCardOnLeft ? x-separation-w : x+separation;
                    var target = new Vector2(Mathf.Clamp(left,8,width-w-8), Mathf.Clamp(y-h*.5f,8,height-h-8));
                    var point = n.PlaneCardPosition.HasValue
                        ? Vector2.Lerp(n.PlaneCardPosition.Value, target, 1f - Mathf.Exp(-18f * Time.deltaTime))
                        : target;
                    n.PlaneCardPosition = point;
                    var rect = new Rect(point.x, point.y, w, h);
                    Card(rect,n.Sender,GiftCaption(n));
                    cardPositions.Add(rect);
                }
                else
                {
                    n.PlaneCardPosition = null;
                    DrawViewportCard(n, new Vector2(.5f, .25f), width, height, false, centered: true);
                }
                GUI.matrix = previousCardMatrix;
                continue;
            }
            if (n.Key == "PigParade" && n.Anchor)
            {
                if (camera && TryProject(n.Anchor.position + Vector3.up * .6f, camera, out var tank, true))
                {
                    float w = CardWidth(n, Mathf.Min(width-32,390));
                    float h = CardHeight(n,w);
                    float x = (tank.x * Screen.width - safe.xMin) / scale;
                    float y = (safe.yMax - tank.y * Screen.height) / scale;
                    float gap = width * .06f;
                    float side = x + gap + w <= width-8 ? x + gap : x-gap-w;
                    var badge = new Rect(Mathf.Clamp(side,8,width-w-8),Mathf.Clamp(y-h*.5f,8,height-h-8),w,h);
                    Card(badge,n.Sender,GiftCaption(n));
                    cardPositions.Add(badge);
                }
                continue;
            }
            bool overheadBadge = (n.Key == "HayRover" || n.Key == RecoveryHayCourier.GiftName || n.Key == RecoveryHayBlower.GiftName) && n.Text == DisplayName(n.Key);
            if (overheadBadge || n.Key == "HotPotato" && !IsHotPotatoCombo(n) && n.Text == DisplayName(n.Key))
            {
                var badgeAnchor = overheadBadge ? n.Anchor : n.Sender.Model;
                if (badgeAnchor && camera && badgeAnchor.gameObject.activeInHierarchy)
                {
                    bool tracked = n.Key != "HayRover";
                    bool visible = TryProject(badgeAnchor.position, camera, out var point, tracked);
                    if (!visible && !tracked) continue;
                    float w = CardWidth(n, Mathf.Min(width-32,390));
                    float h = CardHeight(n,w);
                    var rect = new Rect(Mathf.Clamp((point.x*Screen.width-safe.xMin)/scale-w*.5f,0,width-w),
                        Mathf.Clamp((safe.yMax-point.y*Screen.height)/scale-(overheadBadge ? h+3f : h*.5f),0,height-h),w,h);
                    if (!visible)
                        rect = DrawEdgePointer(badgeAnchor.position, camera, width, height, w, h);
                    Card(rect,n.Sender,GiftCaption(n));
                    if(visible && n.Courier && n.Courier.CanBeStruck)
                    {
                        string words=GameLocalization.CurrentCode.StartsWith("zh") ? "别打我！" : "Don’t hit me!";
                        courierSpeech.font = small.font;
                        var speech = new GUIContent(words);
                        float bubbleWidth = Mathf.Min(width - 8f, Mathf.Max(134f, Mathf.Ceil(courierSpeech.CalcSize(speech).x)));
                        float bubbleHeight = Mathf.Max(34f, Mathf.Ceil(courierSpeech.CalcHeight(speech, bubbleWidth)));
                        float bubbleX = Mathf.Clamp(rect.center.x - bubbleWidth * .5f, 4f, width - bubbleWidth - 4f);
                        float bubbleY = rect.y >= bubbleHeight + 4f ? rect.y - bubbleHeight - 4f : rect.yMax + 4f;
                        var bubble = new Rect(bubbleX, Mathf.Clamp(bubbleY, 0f, Mathf.Max(0f, height - bubbleHeight)), bubbleWidth, bubbleHeight);
                        var cream=new Color(1f,.92f,.72f);
                        GUI.DrawTexture(bubble,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0f,cream,0f,12f);
                        var oldColor=GUI.contentColor;
                        GUI.contentColor=new Color(.29f,.16f,.07f);
                        GUI.Label(bubble, speech, courierSpeech);
                        GUI.contentColor=oldColor;
                    }
                    cardPositions.Add(rect);
                }
                continue;
            }
            if (n.Key == "Airstrike" && camera && n.Text == DisplayName(n.Key)) {
                DrawAirstrike(n, camera, width, height);
                continue;
            }
            // Keep individual notices alive for queued flights, drawing only the newest per viewer.
            if (n.Key == "Yeet")
            {
                string viewer = string.IsNullOrWhiteSpace(n.Sender.Id) ? n.Sender.Name : n.Sender.Id;
                if (!string.IsNullOrWhiteSpace(viewer) && !visibleYeetViewers.Add(viewer)) continue;
            }
            bool belowRecords = sahurFinisher || IsHotPotatoCombo(n) || n.Key is "Yeet" or "PigParade" or "BeeSwarm" or RecoveryHayVacuum.GiftName;
            if (belowRecords || n.Key != "StrawSahur" && AboveGrassChanges(n)) {
                if (belowRecords)
                    senderTop = Mathf.Max(senderTop, (RecoveryYeetCannon.RecordRowsBottom(safe) - (Screen.height - safe.yMax)) / scale + 10f);
                float w = CardWidth(n, Mathf.Min(390, width - 32));
                float h = CardHeight(n, w);
                var badge = new Rect((width-w)*.5f, senderTop, w, h);
                cardPositions.Add(badge);
                var otherCardsMatrix = GUI.matrix;
                int previousDepth = GUI.depth;
                if (sahurFinisher || IsHotPotatoCombo(n) || n.Key is "BeeSwarm" or RecoveryHayVacuum.GiftName) GUI.matrix = screenMatrix;
                // Keep the sender readable over the full-screen finisher.
                if (sahurFinisher) GUI.depth = Mathf.Min(previousDepth, -1);
                try { Card(badge, n.Sender, GiftCaption(n), n.Key == "HayRain"); }
                finally
                {
                    GUI.depth = previousDepth;
                    GUI.matrix = otherCardsMatrix;
                }
                senderTop += h + 10;
                continue;
            }
            if(n.Key==RecoveryMeteorLasso.GiftName && hayCounter && hayCounter.PanelRect.width>0)
            {
                var counter=hayCounter.PanelRect;
                float x=(counter.xMax-safe.xMin)/scale+12;
                float w=CardWidth(n,Mathf.Min(390,width-x-12));
                float h=CardHeight(n,w);
                float centerY=(counter.center.y-(Screen.height-safe.yMax))/scale;
                var rect=new Rect(x,Mathf.Max(12,centerY-h*.5f,meteorBottom),w,h);
                meteorBottom=rect.yMax+8;
                cardPositions.Add(rect);
                Card(rect,n.Sender,GiftCaption(n));
                continue;
            }
            if(n.Key=="StrawSahur") {
                if(n.Anchor && camera && TryProject(n.Anchor.position,camera,out var head,true)) {
                    float x=(head.x*Screen.width-safe.xMin)/scale;
                    float y=(safe.yMax-head.y*Screen.height)/scale;
                    float w=CardWidth(n,Mathf.Min(width-32,390));
                    float h=CardHeight(n,w);
                    var badge=PlaceSahurBadge(new Rect(x-w*.5f,y-h-4,w,h),safe,scale);
                    Card(badge,n.Sender,GiftCaption(n));
                    cardPositions.Add(badge);
                }
                continue;
            }

            if (n.Key == "Jail")
            {
                var otherCardsMatrix = GUI.matrix;
                GUI.matrix = screenMatrix;
                try { DrawViewportCard(n, new Vector2(.67f, .64f), width, height, false, fixedPosition: true); }
                finally { GUI.matrix = otherCardsMatrix; }
                continue;
            }
            if (n.Key == RecoveryRapidSweep.GiftName)
            {
                DrawViewportCard(n, new Vector2(.5f, .64f), width, height, false, centered: true);
                continue;
            }
            if(n.Sender.Model)n.Anchor=n.Sender.Model;
            bool shown=false;
            if(n.Sender.Models!=null)
                foreach(var model in n.Sender.Models)
                {
                    if(model && model.gameObject.activeInHierarchy) shown=DrawAt(n,model,camera,width,height,shown) || shown;
                }
            else shown=DrawAt(n,n.Anchor,camera,width,height,false);
            if (shown) continue;
            if (n.Key == "Tornado")
            {
                // The funnel can fill the camera while all authored anchors are outside it.
                DrawViewportCard(n, new Vector2(.5f, .78f), width, height, false, centered: true);
                continue;
            }

            float cardWidth = CardWidth(n, Mathf.Min(390,width*.5f-322));
            var box = new Rect(16,165,cardWidth,CardHeight(n,cardWidth));
            foreach (var used in cardPositions)
            {
                if (!box.Overlaps(used)) continue;
                box.y = used.yMax + 8;
                // Recheck earlier rectangles after moving past an obstruction.
                while (cardPositions.Exists(r => box.Overlaps(r)))
                    box.y = cardPositions.Find(r => box.Overlaps(r)).yMax + 8;
                break;
            }
            if (box.yMax > height - 20) continue;
            cardPositions.Add(box);
            Card(box,n.Sender,GiftCaption(n));
        }
        // Render combo cards last and keep them in a fixed screen position.
        GUI.matrix = screenMatrix;
        float comboTop = 12f;
        for (int i = notices.Count-1; i >= 0; i--)
        {
            var combo = notices[i];
            if (combo.Key != "StrawSahur" || combo.ComboCount <= 1 || combo.ComboCount == 100) continue;
            float w = CardWidth(combo,Mathf.Min(width-32,390));
            float h = CardHeight(combo,w);
            float x = (width-w)*.5f;
            var badge = PlaceSahurBadge(new Rect(x,comboTop,w,h),safe,scale);
            while (cardPositions.Exists(used => badge.Overlaps(used)))
                badge.y = cardPositions.Find(used => badge.Overlaps(used)).yMax + 7f;
            if (badge.yMax > height-8f)
                badge = PlaceSahurBadge(new Rect(x,comboTop,w,h),safe,scale);
            Card(badge,combo.Sender,GiftCaption(combo));
            cardPositions.Add(badge);
            comboTop = badge.yMax + 7f;
        }
        GUI.matrix=previous;
    }
    void OnDestroy()
    {
        if(cloneCardBackground)Destroy(cloneCardBackground);
        ClearEntities();
        foreach(var tex in portraits.Values)if(tex)Destroy(tex);
        if(fallback)Destroy(fallback);
        if(identityFont)Destroy(identityFont);
        if(myanmarFont)Destroy(myanmarFont);
    }
}

public sealed class RecoveryViewerGiftGroup
{
    public RecoveryViewerGifts Owner;
    public RecoveryViewerGifts.Sender Sender;
    public HaystackDirector Director;
    public string Key;
    public float Started,Until,Angle;
    public int Quota,Collected,Paid,Remaining;
    public Transform Leader;
    public bool PigHitLanded;
    public SharkPaperRelay Relay; public int SharkTackles;
    public bool WaitingForSharkLanding;
    public float PigHitAt;
    int pigClockFrame = -1;
    public float PigElapsed { get; private set; }

    public void TickPigClock()
    {
        if (pigClockFrame == Time.frameCount) return;
        pigClockFrame = Time.frameCount;
        // A frame stall must not consume the player's dodge window.
        PigElapsed += Mathf.Min(Time.deltaTime, .05f);
    }
}

// Colliders intentionally absent: only the bounded explicit pig bump affects the player.
// Decorative geometry cannot trap the player or break shops, buttons or pickups.
public sealed class RecoveryViewerGiftActor : MonoBehaviour
{
    public RecoveryViewerGiftGroup Group {get;private set;}
    public int Index {get;private set;}
    readonly List<Material> materials=new List<Material>();
    readonly List<Transform> rotors=new List<Transform>();
    RecoveryDroneSuction suction;
    readonly System.Collections.Generic.Dictionary<int,int> roverFloors=new System.Collections.Generic.Dictionary<int,int>();
    PhysicsPlayerController pigTarget;
    internal static RecoveryViewerGiftActor DrivenRover { get; private set; }
    internal float OrbitYaw { get; private set; } = 58f;
    internal float OrbitPitch { get; private set; } = 31f;
    internal void RotateDriverView(Vector2 look)
    {
        OrbitYaw = Mathf.Repeat(OrbitYaw + look.x + 180f,360f) - 180f;
        OrbitPitch = Mathf.Clamp(OrbitPitch + look.y,-8f,55f);
    }
    internal float TankSizeFactor { get; private set; } = 1f;
    internal static bool IsTankDriver(PhysicsPlayerController player) => DrivenRover && DrivenRover.Group.Key == "PigParade" && DrivenRover.SeatFor(player);
    internal static bool Boosting => DrivenRover && DrivenRover.Group.Key=="HayRover" && DrivenRover.pigTarget && DrivenRover.pigTarget.ToyBoost;
    internal Transform SeatFor(PhysicsPlayerController player) => player == pigTarget && !ended && !player.IsRagdollActive ? seat : null;
    Transform seat;
    PlayerVitals sharkTargetVitals;
    CapsuleCollider targetCapsule;
    readonly List<MeshCollider> pigContacts = new List<MeshCollider>();
    Vector3 ApproachDirection => Quaternion.Euler(0,Group.Angle*Mathf.Rad2Deg+Index*120f,0)*Vector3.forward;
    bool seekDensePatch;
    float nextWork;
    const float PigAccelerationTime = .10f;
    internal const float PigSpawnDistance = 6.8f;
    const float PigBrakeStart = .51f;
    const float PigStopTime = .96f;
    const float PigStopHold = .20f;
    const float PigTopSpeed = 16f;
    float chargeDistance;
    bool chargeVisible;
    float dashExit;
    float chargeStarted;
    Transform pigModel;
    readonly Transform[] pigLegs = new Transform[4];
    bool ended;
    public int Bumps {get;private set;}
    public void Build(RecoveryViewerGiftGroup group,int index)
    {
        Group=group;Index=index;if(index==0)group.Leader=transform;
        if(group.Key=="PigParade")
        {
            var root=new GameObject("Supplier model").transform;
            root.SetParent(transform,false);
            var model=Resources.Load<GameObject>("DriveTank/Models/armor_tank_mbt/armor_tank_mbt_lod1");
            if(!model)model=RecoveryTankGun.LoadBundle();
            var owner=Unity.Netcode.NetworkManager.Singleton?.LocalClient?.PlayerObject;
            pigTarget=owner?owner.GetComponent<PhysicsPlayerController>():null;
            if(!model || !pigTarget){Debug.LogError("Tank gift missing model or driver");Finish();return;}
            var body=Instantiate(model,root,false);
            body.transform.localScale*=.64f;
            var parts = body.GetComponentsInChildren<MeshRenderer>();
            if (parts.Length > 0 && group.Director.DomeRadius > 0f)
            {
                var bounds = parts[0].bounds;
                foreach (var part in parts) bounds.Encapsulate(part.bounds);
                float span = Mathf.Max(bounds.size.x, bounds.size.z);
                if (span > .001f)
                {
                    TankSizeFactor = (2f * group.Director.DomeRadius / span) / 3f;
                    body.transform.localScale *= TankSizeFactor;
                }
            }
            seat=new GameObject("Driver seat").transform;seat.SetParent(transform,false);
            seat.localPosition=Vector3.up*.52f-BenchPolicy.HipJointLocal(1);
            DrivenRover=this; OrbitYaw=0;OrbitPitch=6;
            transform.SetPositionAndRotation(pigTarget.transform.position,pigTarget.transform.rotation);
            var cannon=gameObject.AddComponent<RecoveryTankGun>(); cannon.Init(body.transform);
            var center = group.Director.DomeCenterWorld;
            var outward = Vector3.ProjectOnPlane(pigTarget.transform.position-center,Vector3.up);
            float currentDistance = outward.magnitude;
            if (currentDistance < .01f) outward = Vector3.ProjectOnPlane(-pigTarget.transform.forward,Vector3.up);
            outward.Normalize();
            float clearance = Mathf.Max(6f,group.Director.DomeRadius*.35f);
            float range = Mathf.Max(currentDistance,group.Director.DomeRadius + cannon.MuzzleReach + clearance + .25f);
            var stand = center + outward*range;
            stand.y = PigGround(stand) + .12f;
            float heading = Quaternion.LookRotation(-outward,Vector3.up).eulerAngles.y;
            pigTarget.ServerCommandTeleport(stand,heading);
            Move(0f);
            cannon.Conceal(pigTarget.transform);
            return;
        }
        else RecoveryGiftSupplierModels.Load(group.Key,transform,materials,index);
        // Supplier geometry has baked vertex positions. Recenter each moving part
        // before animation so blades/wheels rotate about their own hubs.
        foreach(var filter in GetComponentsInChildren<MeshFilter>())
        {
            if(!filter.name.StartsWith("Rotor blade")&&!filter.name.StartsWith("wheel-"))continue;
            var mesh=filter.sharedMesh;Vector3 pivot=mesh.bounds.center;var vertices=mesh.vertices;
            for(int i=0;i<vertices.Length;i++)vertices[i]-=pivot;
            mesh.vertices=vertices;mesh.RecalculateBounds();filter.transform.localPosition+=pivot;rotors.Add(filter.transform);
        }
        if(group.Key=="HayDrone" || group.Key=="HayRover")
        {
            var intake = new GameObject(group.Key + " intake").transform;
            intake.SetParent(transform, false);
            intake.localPosition = group.Key == "HayRover" ? new Vector3(0, .45f, -1.2f) : Vector3.up * .23f;
            suction = intake.gameObject.AddComponent<RecoveryDroneSuction>();
            suction.RearIntake = group.Key == "HayRover";
        }
        if (group.Key=="HayRover")
        {
            var manager = Unity.Netcode.NetworkManager.Singleton;
            var owner = manager ? manager.LocalClient?.PlayerObject : null;
            pigTarget = owner ? owner.GetComponent<PhysicsPlayerController>() : null;
            if (pigTarget)
            {
                seat = new GameObject("Driver seat").transform;
                seat.SetParent(transform,false);
                seat.localPosition = new Vector3(0,.94f,-.5f) - BenchPolicy.HipJointLocal(1);
                DrivenRover = this;group.Director.PhysicsHay?.BeginRoverPass(roverFloors);gameObject.AddComponent<ToyRoverRide>();
            }
        }
        if(group.Key=="PigParade")
        {
            var manager=Unity.Netcode.NetworkManager.Singleton;
            var obj=manager && manager.IsServer ? manager.LocalClient?.PlayerObject : null;
            pigTarget=obj ? obj.GetComponent<PhysicsPlayerController>() : null;
            if(!pigTarget){Finish();return;}
            sharkTargetVitals=pigTarget.GetComponent<PlayerVitals>();
            targetCapsule=pigTarget.GetComponent<CapsuleCollider>();
            var model = pigModel = transform.Find("Supplier model");
            if (model)
            {
                model.localScale *= 3f * Mathf.Pow(2f, 1f / 3f);
                var parts = model.GetComponentsInChildren<MeshFilter>();
                foreach (var part in parts)
                {
                    if (part.name.StartsWith("Leg "))
                    {
                        AttachPigLeg(part);
                        continue;
                    }
                    if (!part.name.StartsWith("Contact ")) continue;
                    AddPigContact(part);
                }
                if (pigContacts.Count == 0 && parts.Length > 0) AddPigContact(parts[0]);
            }
            if(index==0) group.Relay=gameObject.AddComponent<SharkPaperRelay>(); group.Relay.Register(this,pigTarget,pigModel,pigLegs);
            Vector3 point=pigTarget.transform.position+ApproachDirection*PigSpawnDistance;
            point.y=PigGround(point);
            transform.SetPositionAndRotation(point,Quaternion.LookRotation(-ApproachDirection));
        }
        else Move(0);
        if(group.Key=="PigParade") pigModel.gameObject.SetActive(false);
        else RecoveryGiftSpawnSmoke.Play(transform, group.Key=="HayRover" ? 1.35f : 1f);
        nextWork=group.Started;
    }
    void AttachPigLeg(MeshFilter part)
    {
        bool front = part.name.StartsWith("Leg Front");
        bool left = part.name.EndsWith("Left");
        int index = (front ? 0 : 2) + (left ? 0 : 1);
        if (!pigLegs[index])
        {
            var hinge = new GameObject(part.name + " hinge").transform;
            hinge.SetParent(pigModel, false);
            Vector3 center = part.sharedMesh.bounds.center;
            hinge.localPosition = new Vector3(center.x, .28f, center.z);
            pigLegs[index] = hinge;
        }
        part.transform.SetParent(pigLegs[index], true);
    }

    void PosePig(float sprintTime)
    {
        if (!pigModel) return;
        // The baked shark's snout points along local +Z. Positive pitch dips the nose.
        float brace=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.58f,-.12f,sprintTime));
        float push=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.16f,sprintTime));
        float brake=Mathf.SmoothStep(0,1,Mathf.InverseLerp(PigBrakeStart,PigStopTime,sprintTime));
        float angle=Mathf.Lerp(30f*brace,9f,push)*(1-brake);
        float bob=.08f*Mathf.Abs(Mathf.Sin(chargeDistance*4f))*push*(1-brake);
        pigModel.localPosition=new Vector3(0,.12f*brace*(1-push)+bob,-.32f*brace*(1-push));
        pigModel.localRotation=Quaternion.Euler(angle,0,0);

    }

    static float PigSprintDistance(float seconds)
    {
        // Integrate the speed curve so range is stable at different frame rates.
        float ramp = Mathf.Min(seconds, PigAccelerationTime);
        float cruise = Mathf.Clamp(seconds - PigAccelerationTime, 0f, PigBrakeStart - PigAccelerationTime);
        float brakeDuration = PigStopTime - PigBrakeStart;
        float brake = Mathf.Clamp(seconds - PigBrakeStart, 0f, brakeDuration);
        const float startSpeed = 2f;
        return startSpeed * ramp + (PigTopSpeed - startSpeed) * ramp * ramp / (2f * PigAccelerationTime) +
            PigTopSpeed * (cruise + brake - brake * brake / (2f * brakeDuration));
    }
    void AddPigContact(MeshFilter part)
    {
        var contact = part.gameObject.AddComponent<MeshCollider>();
        contact.enabled = false;
        contact.convex = true;
        contact.sharedMesh = part.sharedMesh;
        pigContacts.Add(contact);
    }

    bool PigOverlapsPlayer(Vector3 offset)
    {
        foreach (var contact in pigContacts)
        {
            if (Physics.ComputePenetration(contact, contact.transform.position + offset, contact.transform.rotation,
                targetCapsule, targetCapsule.transform.position, targetCapsule.transform.rotation,
                out _, out _)) return true;
        }
        return false;
    }

    static float Ground(Vector3 point,float fallback)
    {
        foreach(var t in Terrain.activeTerrains){var p=t.transform.position;var s=t.terrainData.size;if(point.x>=p.x&&point.x<=p.x+s.x&&point.z>=p.z&&point.z<=p.z+s.z)return t.SampleHeight(point)+p.y;}
        return fallback;
    }
    float PigGround(Vector3 point)
    {
        float ground = Ground(point, Group.Director.DomeCenterWorld.y);
        var heap = Group.Director.PhysicsHay;
        return heap != null && heap.HayDepth(point) > .01f
            ? Mathf.Max(ground, heap.SurfaceHeight(point))
            : ground;
    }
    void Move(float elapsed)
    {
        var d=Group.Director;float angle=Group.Angle+elapsed*.055f-Index*.17f;
        // Orbit outside the heap; no path passes through the central shredder or controls.
        float radius=d.DomeRadius+1.3f;
        var point=d.DomeCenterWorld+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius;
        point.y=Ground(point,d.DomeCenterWorld.y);
        if(Group.Key=="HayDrone")
        {
            float radialFraction = .80f + .055f * Mathf.Sin(elapsed * .8f);
            point = d.DomeCenterWorld + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (d.DomeRadius * radialFraction);
            float surfaceY = d.DomeCenterWorld.y + d.DomeHeight * Mathf.Sqrt(1 - radialFraction * radialFraction);
            point.y = surfaceY + 5.5f + Mathf.Sin(elapsed * 2) * .18f;
        }
        else if (Group.Key == "HayRover" || Group.Key == "PigParade")
        {
            if (pigTarget && !pigTarget.IsRagdollActive)
            {
                var driver = pigTarget.transform;
                Vector3 chassis = driver.position + driver.forward * .25f;
                chassis.y = Ground(chassis,d.DomeCenterWorld.y);
                if (d.PhysicsHay != null)
                    foreach (float axle in RoverAxles)
                        for (int side = -1; side <= 1; side += 2)
                            chassis.y = Mathf.Max(chassis.y, d.PhysicsHay.SurfaceHeight(chassis + driver.forward * axle + driver.right * (.72f * side)));
                chassis.y += .05f;
                transform.SetPositionAndRotation(chassis,Quaternion.Euler(0,driver.eulerAngles.y,0));
                return;
            }
            var heap = d.PhysicsHay;
            Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 forward = new Vector3(-outward.z, 0f, outward.x);
            // Recent deposits can extend past the original dome radius. Check the
            // tractor's footprint and steer around low ridges at ground level.
            for (int step = 0; step <= 24; step++)
            {
                point = d.DomeCenterWorld + outward * (radius + step * .5f);
                float ground = Ground(point, d.DomeCenterWorld.y);
                float surface = ground;
                for (int side = -1; side <= 1; side++)
                for (int end = -1; end <= 1; end++)
                {
                    Vector3 sample = point + outward * (side * .8f) + forward * (end * 1.25f);
                    if (heap != null)
                    {
                        if (heap.HayDepth(sample) > .01f)
                            surface = Mathf.Max(surface, heap.SurfaceHeight(sample));
                    }
                    else
                    {
                        float rayTop = Mathf.Max(ground, d.DomeCenterWorld.y + d.DomeHeight) + 2f;
                        sample.y = rayTop;
                        if (d.TryGetNearestDomeRayHit(new Ray(sample, Vector3.down), rayTop - ground + 1f, out var hit))
                            surface = Mathf.Max(surface, hit.point.y);
                    }
                }
                point.y = surface;
                if (surface <= ground + .12f) break;
            }
        }

        transform.SetPositionAndRotation(point,Quaternion.Euler(0,-angle*Mathf.Rad2Deg,0));
    }
    void Update()
    {
        var d=Group?.Director;
        if(!d||!d.IsSpawned||d!=HaystackDirector.ActiveLocalDirector||d.IsPileResetting||d.IsVictory){Finish();return;}
        float now=Time.time,elapsed=now-Group.Started;
        if(Group.Key=="PigParade"){
            if(!pigTarget || !pigTarget.IsSpawned || pigTarget.IsRagdollActive || now>=Group.Until){Finish();return;}
            Move(elapsed);return;
        }
        bool canExpire = Group.Key != "PigParade" || Group.SharkTackles >= 3;
        if((now>=Group.Until && canExpire)||(Group.Key=="HayDrone"&&Group.Collected>=Group.Quota&&elapsed>=3)){Finish(withSmoke: Group.Key!="PigParade" || (pigModel && pigModel.gameObject.activeSelf));return;}
        if(elapsed<0) return;
        if(Group.Key!="PigParade") Move(elapsed);
        foreach(var rotor in rotors)if(rotor)rotor.Rotate(Group.Key=="HayDrone"?Vector3.up:Vector3.right,Time.deltaTime*(Group.Key=="HayDrone"?1200:180),Space.Self);
        if(Group.Key=="PigParade")
        {
            var player=pigTarget;
            if(!player || !player.IsSpawned || !sharkTargetVitals || sharkTargetVitals.IsDowned){Finish();return;}
            if (!Group.Relay) { Finish(); return; }
            if (Group.Relay.Done) Finish();
        }
        else if(now>=nextWork)
        {
            nextWork=now+(Group.Key=="HayRover" ? .12f : .5f);
            int request=Mathf.Min(Group.Quota-Group.Collected,Mathf.CeilToInt(Group.Quota/(Group.Key=="HayRover"?(Boosting?19f:82f):60f)));
            Vector3 near=d.DomeCenterWorld+Vector3.ProjectOnPlane(transform.position-d.DomeCenterWorld,Vector3.up).normalized*(d.DomeRadius*.82f);
            if (Group.Key == "HayRover") near = transform.position + transform.forward * 1.15f;
            else if (Group.Key == "HayDrone" && !seekDensePatch) near = transform.position;
            else if(d.TryGetDenseHayPresentationSource(near,(uint)(Time.frameCount+Index),out var surface,out _))near=surface;
            Vector3 intakePoint=near;
            int collected=d.CollectViewerGiftHayServer(intakePoint,request,out int paid,out var harvestPoint, Group.Key == "HayRover", Group.Key=="HayRover"?roverFloors:null);
            if(Group.Key=="HayRover" && DrivenRover==this) d.PloughRoverServer(near,transform.right,roverFloors);
            Group.Sender.Removed += collected;
            Group.Collected+=collected;Group.Paid+=paid;
            if (paid > 0)
                HaySalePopupPool.Show(transform.position + Vector3.up * 1.3f, paid);
            if (suction)
            {
                seekDensePatch = collected == 0;
                if (collected > 0) suction.Pull(harvestPoint, collected);
            }
        }
    }
    void Finish(bool withSmoke = false)
    {
        if (ended) return;
        ended = true;
        if (withSmoke) RecoveryGiftSpawnSmoke.Depart(transform, Group.Key == "HayRover" ? 1.35f : 1f);
        if (Group?.Owner) Group.Owner.End(this, Group);
        Destroy(gameObject);
    }
    static readonly float[] RoverAxles = { -.85f, .85f };
    void OnDestroy(){if (DrivenRover == this) DrivenRover = null; foreach(var material in materials)if(material)Destroy(material);}
}


public sealed class SharkImpactArt : MonoBehaviour
{
    Transform target;
    CrewRagdoll ragdoll;
    Material ink;
    Vector3 impact;
    LineRenderer[] rings, rays, stars, sparks;
    float born, power;
    static readonly Color Gold = new Color(1f,.78f,.08f);
    static readonly Color Foam = Color.white;

    public static void Play(Transform victim, Vector3 point, int hit)
    {
        var art = new GameObject("Shark impact and dizzy stars").AddComponent<SharkImpactArt>();
        art.target = victim;
        art.ragdoll = victim.GetComponent<CrewRagdoll>();
        art.impact = point;
        art.power = .95f + .25f*hit;
        art.born = Time.time;
        var shader = Shader.Find("Sprites/Default");
        if (!shader) { Destroy(art.gameObject); return; }
        art.ink = new Material(shader);
        art.rings = art.Lines(2, 40, true);
        art.rays = art.Lines(16+hit*2, 3, true);
        art.sparks = art.Lines(10+hit*3, 4, true);
        art.stars = art.Lines(5+hit, 10, true);
    }

    LineRenderer[] Lines(int count, int points, bool loop)
    {
        var lines = new LineRenderer[count];
        for (int i=0; i<count; i++)
        {
            var obj = new GameObject("Stroke");
            obj.transform.SetParent(transform, false);
            var line = obj.AddComponent<LineRenderer>();
            line.sharedMaterial = ink;
            line.positionCount = points;
            line.loop = loop;
            line.numCornerVertices = 2;
            lines[i] = line;
        }
        return lines;
    }

    static Vector3 Circle(float angle, Vector3 x, Vector3 y)
    {
        return Mathf.Cos(angle)*x + Mathf.Sin(angle)*y;
    }

    void LateUpdate()
    {
        float age = Time.time-born;
        if (!target || age >= 1.9f) { Destroy(gameObject); return; }
        var cam = Camera.main;
        if (!cam || !ink) return;
        Vector3 x = cam.transform.right, y = cam.transform.up;
        float t = Mathf.Clamp01(age/.48f);
        for (int i=0; i<rings.Length; i++)
        {
            var line = rings[i];
            line.enabled = t<1;
            if (!line.enabled) continue;
            line.startColor = line.endColor = i==0 ? Foam : Color.white;
            line.widthMultiplier = (.16f-.14f*t)*power;
            for (int j=0; j<40; j++)
                line.SetPosition(j, impact+Circle(j*Mathf.PI/20,x,i==0?y:Vector3.Cross(Vector3.up,x).normalized)*(.25f+2.6f*Mathf.Sqrt(t))*power);
        }
        for (int i=0; i<rays.Length; i++)
        {
            var line = rays[i];
            line.enabled = t<1;
            if (!line.enabled) continue;
            float a=i*Mathf.PI*2/rays.Length+.15f;
            Vector3 dir=Circle(a,x,y), side=Circle(a+Mathf.PI/2,x,y);
            Vector3 root=impact+dir*(.45f+1.7f*t)*power;
            line.startColor=line.endColor=i%2==0 ? Gold : Foam;
            line.widthMultiplier=.085f*power*(1-t);
            line.SetPosition(0, root+side*.13f*power);
            line.SetPosition(1, root+dir*(1.1f+.55f*(i%2))*power);
            line.SetPosition(2, root-side*.13f*power);
        }
        float spray = Mathf.Clamp01(age/1.05f);
        for (int i=0; i<sparks.Length; i++)
        {
            var line = sparks[i];
            line.enabled = spray<1;
            if (!line.enabled) continue;
            float angle = i*2.39996f;
            Vector3 axis = Circle(angle,Vector3.right,Vector3.forward);
            Vector3 center = impact + power*(axis*(1f+spray*(2+i%4))
                + Vector3.up*(spray*(8+i%3)-7*spray*spray));
            line.widthMultiplier=.07f*(1-spray);
            line.startColor=line.endColor=i%3==0 ? Color.white : i%3==1 ? Foam : Gold;
            for(int j=0;j<4;j++)
                line.SetPosition(j,center+Circle(j*Mathf.PI*.5f+age*5,x,y)*(.19f+.08f*(j%2))*power);
        }
        float fade=Mathf.Clamp01((1.9f-age)/.35f);
        Vector3 crown = ragdoll && ragdoll.IsRagdolling && ragdoll.HipsBody
            ? ragdoll.HipsBody.position + Vector3.up * 1.1f : target.position + Vector3.up * 2.15f;
        for (int i=0; i<stars.Length; i++)
        {
            float a=age*6+i*Mathf.PI*2/stars.Length;
            Vector3 center=crown+Vector3.up*(.17f*Mathf.Sin(2*a))+Circle(a,Vector3.right,Vector3.forward)*.95f*power;
            var line=stars[i];
            line.widthMultiplier=.08f*fade*power;
            line.startColor=line.endColor=i%2==0 ? Gold : new Color(1f,.47f,.09f);
            for(int j=0;j<10;j++)
                line.SetPosition(j,center+Circle(j*Mathf.PI/5+age*3,x,y)*(j%2==0?.36f:.15f)*fade*power);
        }
    }

    void OnDestroy() { if (ink) Destroy(ink); }
}

